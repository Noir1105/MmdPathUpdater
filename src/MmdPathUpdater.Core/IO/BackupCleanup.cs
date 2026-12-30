using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>How much "Clean up backups" deletes.</summary>
    public enum CleanupMode
    {
        /// <summary>The newest backup of each project stays, and whatever Undo needs.</summary>
        OlderOnly,

        /// <summary>Only what Undo needs stays.</summary>
        AllButLastUpdate
    }

    /// <summary>One backup that could be deleted.</summary>
    public sealed class OldBackup
    {
        public string File { get; internal set; }

        public long Size { get; internal set; }

        /// <summary>True for the most recent backup of its project.</summary>
        public bool Newest { get; internal set; }
    }

    /// <summary>
    /// Works out which backups made by this program are no longer needed. It only looks;
    /// Workspace.CleanUpBackups deletes.
    ///
    ///   the notes for Undo, or of an interrupted update, cannot be read?  --yes--> nothing is offered
    ///   for each project and .mcmp file in the list (and MMD Credit Manager's database):
    ///     its backups: _MmdPathUpdater_backup \ (date and time) \ (the same file name)
    ///     needed by Undo, or by an interrupted update?  --yes--> never offered
    ///     is the project itself gone?                   --yes--> never offered: this may be all that is left of it
    ///     the most recent one?                          --yes--> offered only with AllButLastUpdate
    ///
    /// Anything else in those folders is not even looked at: files that are not this program's, a backup
    /// that was still being written, and versions kept in case they are the user's work ("... (after saving)").
    /// </summary>
    public sealed class BackupCleanup
    {
        /// <summary>How SafeWriter names the folder of an update: "2026-12-28 19.30.05", or "... (2)" for a second one in that second.</summary>
        private static readonly Regex StampName =
            new Regex(@"^(\d{4}-\d{2}-\d{2} \d{2}\.\d{2}\.\d{2})(?: \((\d{1,3})\))?$", RegexOptions.CultureInvariant);

        private readonly List<OldBackup> _backups = new List<OldBackup>();

        private BackupCleanup()
        {
        }

        /// <summary>
        /// True when the notes about the last update cannot be read. Nobody knows then which
        /// backups Undo needs, so none is offered.
        /// </summary>
        public bool NotesUnreadable { get; private set; }

        /// <summary>What this choice would delete.</summary>
        public List<OldBackup> Files(CleanupMode mode)
            => _backups.Where(b => mode == CleanupMode.AllButLastUpdate || !b.Newest).ToList();

        public int Count(CleanupMode mode) => Files(mode).Count;

        /// <summary>How much room that would free, in bytes.</summary>
        public long Size(CleanupMode mode) => Files(mode).Sum(b => b.Size);

        /// <summary>A size as people read it: "0.4 MB", "12 MB", "1.3 GB".</summary>
        public static string Megabytes(long size)
        {
            double mega = size / 1048576.0;
            if (mega >= 1024) return (mega / 1024).ToString("0.0") + " GB";
            return mega >= 10 ? mega.ToString("0") + " MB" : Math.Max(0.1, mega).ToString("0.0") + " MB";
        }

        /// <param name="projects">The files whose backups are looked at.</param>
        /// <param name="needed">
        /// Backups that must stay: those of the last update, and of one that was interrupted.
        /// Null when that is not known (see <see cref="NotesUnreadable"/>).
        /// </param>
        public static BackupCleanup Make(IFileOps ops, IEnumerable<string> projects, IEnumerable<string> needed)
        {
            var plan = new BackupCleanup { NotesUnreadable = needed == null };
            if (plan.NotesUnreadable) return plan;

            var keep = new HashSet<string>(needed.Select(PathText.Key), StringComparer.Ordinal);

            foreach (IGrouping<string, string> together in projects.Where(p => !string.IsNullOrWhiteSpace(p) && ops.FileExists(p))
                         .GroupBy(p => PathText.Key(SafeWriter.BackupRootFor(p))))
            {
                string root = SafeWriter.BackupRootFor(together.First());
                if (!ops.FolderExists(root) || ops.IsFolderLink(root)) continue;

                var names = new HashSet<string>(together.Select(PathText.FileName), StringComparer.OrdinalIgnoreCase);
                var newest = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // names whose most recent backup was met
                foreach (string folder in ops.ListFolders(root).Where(f => StampName.IsMatch(PathText.FileName(f)) && !ops.IsFolderLink(f))
                             .OrderByDescending(When, StringComparer.Ordinal))
                {
                    foreach (string file in ops.ListFiles(folder))
                    {
                        string name = PathText.FileName(file);
                        if (!names.Contains(name)) continue;
                        bool first = newest.Add(name);
                        if (keep.Contains(PathText.Key(file))) continue;
                        plan._backups.Add(new OldBackup { File = file, Size = ops.Size(file), Newest = first });
                    }
                }
            }

            return plan;
        }

        /// <summary>The name of an update's folder in a form that sorts by time, also "(10)" after "(2)".</summary>
        private static string When(string folder)
        {
            Match name = StampName.Match(PathText.FileName(folder));
            return name.Groups[1].Value + (name.Groups[2].Success ? name.Groups[2].Value : "1").PadLeft(4, '0');
        }
    }

    /// <summary>What came of "Clean up backups".</summary>
    public sealed class CleanupOutcome
    {
        public int Deleted { get; internal set; }

        public long Freed { get; internal set; }

        /// <summary>Backups that Windows would not delete, e.g. because they are open somewhere.</summary>
        public int NotDeleted { get; internal set; }

        /// <summary>See <see cref="BackupCleanup.NotesUnreadable"/>: nothing was deleted.</summary>
        public bool NotesUnreadable { get; internal set; }
    }
}
