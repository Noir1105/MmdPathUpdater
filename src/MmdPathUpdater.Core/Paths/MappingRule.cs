using System;

namespace MmdPathUpdater.Paths
{
    /// <summary>Where a rule came from.</summary>
    public enum RuleSource
    {
        /// <summary>Learned from a file the user located by hand.</summary>
        You,

        /// <summary>Learned from a file found by searching the asset folders.</summary>
        Search,

        /// <summary>Typed in by the user on the Folder rules tab.</summary>
        Typed,

        /// <summary>Kept from an earlier version, which did not write down where a rule came from.</summary>
        Remembered
    }

    /// <summary>
    /// A folder rule: "everything that used to be under OldFolder is now under NewFolder".
    ///
    /// A rule is learned by comparing one file's old and new locations from the
    /// right-hand end: the parts that are the same are set aside, and what is left
    /// on each side is the rule.
    /// </summary>
    public sealed class MappingRule
    {
        public MappingRule(string oldFolder, string newFolder, bool singleFile, RuleSource learnedFrom)
        {
            OldFolder = PathText.Normalize(oldFolder);
            NewFolder = PathText.Normalize(newFolder);
            SingleFile = singleFile;
            LearnedFrom = learnedFrom;
            On = true;
            Remember = true;
        }

        /// <summary>The old beginning of a location. For a single-file rule: the whole old location.</summary>
        public string OldFolder { get; }

        /// <summary>The new beginning. For a single-file rule: the whole new location.</summary>
        public string NewFolder { get; }

        /// <summary>True when the file itself was renamed, so the rule covers just that one file.</summary>
        public bool SingleFile { get; }

        public RuleSource LearnedFrom { get; set; }

        /// <summary>True for a rule that was kept from an earlier run of the program.</summary>
        public bool FromBefore { get; set; }

        /// <summary>A rule that is switched off is kept but not used.</summary>
        public bool On { get; set; }

        /// <summary>Keep this rule for next time. On from the start: what the user showed once need not be shown again.</summary>
        public bool Remember { get; set; }

        /// <summary>How many files this rule has fixed in this session.</summary>
        public int FixedCount { get; set; }

        /// <summary>
        /// Works out a rule from one file's old and new location.
        /// Returns null when the two are the same (nothing to learn).
        /// </summary>
        public static MappingRule Learn(string oldLocation, string newLocation, RuleSource source)
        {
            if (PathText.Same(oldLocation, newLocation)) return null;

            // A location relative to the MMD folder has no fixed beginning to swap.
            if (!PathText.IsFull(oldLocation) || !PathText.IsFull(newLocation))
                return new MappingRule(oldLocation, newLocation, true, source);

            string[] oldParts = PathText.Split(oldLocation);
            string[] newParts = PathText.Split(newLocation);

            // Count matching parts from the right, always leaving at least one part on each side.
            int same = 0;
            while (same < oldParts.Length - 1 && same < newParts.Length - 1
                   && string.Equals(oldParts[oldParts.Length - 1 - same], newParts[newParts.Length - 1 - same],
                                    StringComparison.OrdinalIgnoreCase))
                same++;

            if (same == 0) return new MappingRule(oldLocation, newLocation, true, source); // the file was renamed

            return new MappingRule(
                string.Join("\\", oldParts, 0, oldParts.Length - same),
                string.Join("\\", newParts, 0, newParts.Length - same),
                false, source);
        }

        /// <summary>The same from a folder's old and new place. A folder that was renamed gives a rule for itself and all that is in it.</summary>
        public static MappingRule LearnFolder(string old, string now, RuleSource source)
        {
            MappingRule rule = Learn(old, now, source);
            return rule != null && rule.SingleFile ? new MappingRule(old, now, false, source) : rule;
        }

        /// <summary>
        /// Tries the rule on a location. Returns the new location only if the rule fits
        /// AND a file really exists there; otherwise null. A rule never invents a location.
        /// </summary>
        public string Try(string location, Func<string, bool> exists)
        {
            string candidate = Apply(location);
            return candidate != null && exists(candidate) ? candidate : null;
        }

        /// <summary>Where the rule says the file would be, without checking the disk. Null if the rule does not fit.</summary>
        public string Apply(string location)
        {
            string text = PathText.Normalize(location);
            if (SingleFile)
                return string.Equals(text, OldFolder, StringComparison.OrdinalIgnoreCase) ? NewFolder : null;

            // The old folder must match whole parts: a rule for "D:\Effects" must not touch "D:\Effects2".
            if (text.Length > OldFolder.Length + 1
                && text.StartsWith(OldFolder, StringComparison.OrdinalIgnoreCase)
                && text[OldFolder.Length] == '\\')
                return NewFolder + text.Substring(OldFolder.Length);

            return null;
        }

        /// <summary>The same for a folder, which may also be the rule's own old folder.</summary>
        public string ApplyToFolder(string folder)
            => !SingleFile && string.Equals(PathText.Normalize(folder), OldFolder, StringComparison.OrdinalIgnoreCase) ? NewFolder : Apply(folder);

        /// <summary>True when both rules say the same thing.</summary>
        public bool SameAs(MappingRule other)
        {
            return other != null && SingleFile == other.SingleFile
                   && string.Equals(OldFolder, other.OldFolder, StringComparison.OrdinalIgnoreCase)
                   && string.Equals(NewFolder, other.NewFolder, StringComparison.OrdinalIgnoreCase);
        }

        public override string ToString()
            => PathText.Display(OldFolder) + " -> " + PathText.Display(NewFolder) + (SingleFile ? " (one file)" : "");
    }
}
