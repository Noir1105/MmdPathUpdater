using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// Turns what the user added (files, folders, or a mix) into the list of project
    /// files to load. It only looks; it changes nothing.
    /// </summary>
    public static class ProjectScanner
    {
        /// <summary>
        /// How the MMBackup plugin for MMD names the copies it makes by itself:
        /// Backup_dance\(MMBackup)_dance_20261125_120000.pmm, beside dance.pmm.
        /// </summary>
        private const string AutoBackupPrefix = "(MMBackup)_";
        private const string AutoBackupFolder = "Backup_";

        /// <summary>
        /// A file gives itself and, if present, its partner of the same name (.pmm with .emm).
        /// A folder gives every .pmm and .emm inside it, at any depth, except this program's
        /// own backup folders. Nothing is listed twice.
        /// </summary>
        /// <param name="autoBackups">
        /// When given, copies made by the MMBackup plugin are put here instead of in the
        /// result, so the user can be asked about them; those of a project that was added
        /// by itself are looked up too. A copy the user picked by hand, or a place that holds
        /// nothing but copies, is what they meant: then the copies are the result.
        /// </param>
        /// <param name="credits">When given: the project files of MMD Credit Manager (.mcmp) in those folders, and beside those files.</param>
        public static List<string> Scan(IFileOps ops, IEnumerable<string> inputs,
                                        CancellationToken cancel = default(CancellationToken),
                                        List<string> autoBackups = null, List<string> credits = null)
        {
            var found = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var walk = new FolderWalk(ops, IsBackupFolder);
            var beside = new HashSet<string>(StringComparer.Ordinal); // folders looked through for .mcmp files
            Action<string, IEnumerable<string>> takeCredits = (folder, files) =>
            {
                if (credits != null && beside.Add(PathText.Key(folder)))
                    credits.AddRange(files.Where(CreditProject.Is).OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
            };

            foreach (string input in inputs ?? new string[0])
            {
                if (cancel.IsCancellationRequested) break;
                if (string.IsNullOrWhiteSpace(input)) continue;

                if (ops.FolderExists(input))
                {
                    ScanFolder(ops, walk, input, found, seen, takeCredits, cancel);
                }
                else if (IsProject(input) && ops.FileExists(input))
                {
                    AddPair(ops, input, found, seen);
                    string folder = PathText.Folder(input);
                    if (credits != null && !beside.Contains(PathText.Key(folder))) takeCredits(folder, ops.ListFiles(PathText.Display(folder)));
                    if (autoBackups != null && !IsAutoBackup(input)) AddAutoBackupsOf(ops, input, found, seen);
                }
            }

            if (autoBackups != null && found.Any(f => !IsAutoBackup(f)))
            {
                var picked = new HashSet<string>(StringComparer.Ordinal);
                foreach (string input in inputs.Where(i => !string.IsNullOrWhiteSpace(i) && IsAutoBackup(i)))
                    picked.Add(PathText.Key(Path.ChangeExtension(input, null)));

                Predicate<string> leaveOut = f => IsAutoBackup(f) && !picked.Contains(PathText.Key(Path.ChangeExtension(f, null)));
                autoBackups.AddRange(found.FindAll(leaveOut));
                found.RemoveAll(leaveOut);
            }

            return found;
        }

        /// <summary>True for a copy that the MMBackup plugin made by itself.</summary>
        public static bool IsAutoBackup(string path)
            => IsProject(path) && PathText.FileName(path).StartsWith(AutoBackupPrefix, StringComparison.OrdinalIgnoreCase);

        private static void AddAutoBackupsOf(IFileOps ops, string project, List<string> found, HashSet<string> seen)
        {
            string folder = PathText.Join(PathText.Folder(project), AutoBackupFolder + Path.GetFileNameWithoutExtension(project));
            if (!ops.FolderExists(folder)) return;
            foreach (string file in InOrder(ops.ListFiles(folder).Where(IsAutoBackup))) Add(file, found, seen);
        }

        public static bool IsProject(string path)
        {
            string extension = PathText.Extension(path);
            return extension == ".pmm" || extension == ".emm";
        }

        /// <summary>Our own safe copies are not projects to fix.</summary>
        private static bool IsBackupFolder(string folder)
            => string.Equals(PathText.FileName(folder), SafeWriter.BackupFolderName, StringComparison.OrdinalIgnoreCase);

        private static void ScanFolder(IFileOps ops, FolderWalk walk, string root, List<string> found, HashSet<string> seen,
                                       Action<string, IEnumerable<string>> takeCredits, CancellationToken cancel)
        {
            foreach (string folder in walk.Folders(new[] { root }))
            {
                if (cancel.IsCancellationRequested) return;

                List<string> files = ops.ListFiles(folder).ToList();
                foreach (string file in InOrder(files.Where(IsProject))) Add(file, found, seen);
                takeCredits(folder, files);
            }
        }

        /// <summary>The project first, then its effect file; otherwise in name order.</summary>
        private static IEnumerable<string> InOrder(IEnumerable<string> files)
            => files.OrderBy(f => Path.GetFileNameWithoutExtension(f), StringComparer.OrdinalIgnoreCase)
                    .ThenByDescending(f => PathText.Extension(f), StringComparer.Ordinal);

        private static void AddPair(IFileOps ops, string file, List<string> found, HashSet<string> seen)
        {
            bool isProject = PathText.Extension(file) == ".pmm";
            string partner = Path.ChangeExtension(file, isProject ? ".emm" : ".pmm");
            bool hasPartner = ops.FileExists(partner);

            if (isProject)
            {
                Add(file, found, seen);
                if (hasPartner) Add(partner, found, seen);
            }
            else
            {
                if (hasPartner) Add(partner, found, seen);
                Add(file, found, seen);
            }
        }

        private static void Add(string file, List<string> found, HashSet<string> seen)
        {
            if (seen.Add(PathText.Key(file))) found.Add(file);
        }
    }
}
