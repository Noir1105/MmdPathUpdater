using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    internal enum FolderState
    {
        There,
        Gone,

        /// <summary>On a server, where nobody looks: see <see cref="NetworkPlaces"/>.</summary>
        NotChecked
    }

    /// <summary>
    /// Where a folder is now, for the lists of MMD Credit Manager.
    ///
    ///   still there, with something in it? --> it has not moved
    ///   the place the user or a search chose for it (see FolderChoices)
    ///     chosen by the user, but not there now (a drive may be unplugged)? --> only what the user
    ///     does may replace it: the folder rules from a pick of theirs, or typed by them
    ///   files located, under the same name, that used to be in this folder or below it? --> where it is now
    ///   is the folder gone? --> the folder rules, the most exact one first
    ///   nothing so far? --> files fixed in earlier updates (see EarlierMoves), as for those located now
    ///   a new folder counts only if it is really there
    ///
    ///   on a server? --> nobody looks whether it is still there; a copy on this PC is looked for in
    ///   the same ways as if it were gone
    ///
    /// A file of another name is a replacement, and tells nothing about the folder: its new
    /// folder may well be someone else's work.
    /// </summary>
    internal sealed class MovedFolders
    {
        private readonly Lazy<string> _mmdFolder, _shortUnder;
        private readonly Dictionary<string, List<string>> _went;
        private readonly Lazy<Dictionary<string, List<string>>> _wentEarlier;
        private readonly List<MappingRule> _rules;
        private readonly FolderFacts _facts;
        private readonly FolderChoices _choices;

        /// <param name="mmdFolder">What locations that are not full ones start from; may give null. Only asked for when there is such a location.</param>
        /// <param name="moved">Files that got a new location: old and new.</param>
        /// <param name="earlier">The same for updates before this run. That means reading backups, so it is only asked for when nothing else helps.</param>
        /// <param name="facts">What is known about folders on the disk; added to on the way.</param>
        /// <param name="shortUnder">The folder that <see cref="Stored"/> leaves out, where that is not simply the MMD folder.</param>
        public MovedFolders(Func<string> mmdFolder, IEnumerable<KeyValuePair<string, string>> moved,
                            IEnumerable<MappingRule> rules, Func<IEnumerable<KeyValuePair<string, string>>> earlier, FolderFacts facts, FolderChoices choices,
                            Func<string> shortUnder = null)
        {
            _choices = choices;
            _mmdFolder = new Lazy<string>(mmdFolder);
            _shortUnder = shortUnder == null ? _mmdFolder : new Lazy<string>(shortUnder);
            _facts = facts;
            _rules = rules.Where(r => r.On && !r.SingleFile).OrderByDescending(r => r.OldFolder.Length).ToList();

            _went = Where(moved);
            _wentEarlier = new Lazy<Dictionary<string, List<string>>>(() => Where(earlier()));
        }

        /// <summary>Where the files of each folder went. When they went to different places, the one most of them went to comes first.</summary>
        private Dictionary<string, List<string>> Where(IEnumerable<KeyValuePair<string, string>> moved)
            => moved.SelectMany(Folders).GroupBy(m => PathText.Key(m.Key))
                    .ToDictionary(g => g.Key, g => g.GroupBy(m => PathText.Key(m.Value)).OrderByDescending(t => t.Count()).Select(t => t.First().Value).ToList());

        /// <summary>
        /// The folder of a file that moved, old and new, and those above it as long as they have
        /// the same names: an item is often the folder above the one with the model in it.
        /// </summary>
        private IEnumerable<KeyValuePair<string, string>> Folders(KeyValuePair<string, string> file)
        {
            string from = Full(file.Key), to = Full(file.Value);
            while (from != null && to != null && PathText.Same(PathText.FileName(from), PathText.FileName(to)))
            {
                from = PathText.Folder(from);
                to = PathText.Folder(to);
                if (PathText.Split(from).Length < 2 || PathText.Split(to).Length < 2 || PathText.Same(from, to)) yield break; // a whole drive is no item
                yield return new KeyValuePair<string, string>(from, to);
            }
        }

        /// <summary>The new place of a folder, or null when it has not moved or nobody knows where to.</summary>
        /// <param name="old">A location made by <see cref="Full"/>.</param>
        public string Find(string old, out FolderState state)
        {
            state = !NetworkPlaces.MayLookAt(old) ? FolderState.NotChecked : _facts.IsThere(old) ? FolderState.There : FolderState.Gone;
            if (state == FolderState.There && !_facts.IsEmpty(old)) return null;

            string chosen = _choices.ChosenFor(old);
            string place = chosen == null ? null : First(old, new[] { PathText.Normalize(chosen) });
            if (place != null) return place;
            bool byHand = chosen != null && _choices.ChosenBy(old) == FixedBy.You;

            if (!byHand) place = First(old, WentTo(_went, old));
            if (place == null && state != FolderState.There)
                place = First(old, _rules.Where(r => !byHand || r.LearnedFrom == RuleSource.You || r.LearnedFrom == RuleSource.Typed).Select(r => r.ApplyToFolder(old)));
            return place ?? (byHand ? null : First(old, WentTo(_wentEarlier.Value, old)));
        }

        private static IEnumerable<string> WentTo(Dictionary<string, List<string>> went, string old)
            => went.TryGetValue(PathText.Key(old), out List<string> places) ? places : Enumerable.Empty<string>();

        private string First(string old, IEnumerable<string> candidates) => candidates.FirstOrDefault(p => p != null && !PathText.Same(p, old) && IsUsable(old, p));

        /// <summary>A place that is there, not on a server, and was not thrown out by the user for this folder.</summary>
        public bool IsUsable(string old, string place) => IsUsable(_facts, _choices, old, place);

        internal static bool IsUsable(FolderFacts facts, FolderChoices choices, string old, string place)
            => !choices.IsRefused(old, place) && NetworkPlaces.MayLookAt(place) && facts.IsThere(place);

        /// <summary>The full location of a folder in a list. Null when it is relative and the MMD folder is not known.</summary>
        public string Full(string path)
        {
            string tidy = PathText.Normalize(path);
            if (tidy.Length == 0) return null;
            if (PathText.IsFull(tidy)) return tidy;
            return _mmdFolder.Value == null ? null : PathText.Join(_mmdFolder.Value, tidy);
        }

        /// <summary>As MMD Credit Manager writes it into its database: without the MMD folder in front, for what is inside that.</summary>
        public string Stored(string folder)
        {
            string mmd = _shortUnder.Value;
            bool inside = mmd != null && folder.StartsWith(mmd + "\\", StringComparison.OrdinalIgnoreCase);
            return inside ? folder.Substring(mmd.Length + 1) : folder;
        }
    }
}
