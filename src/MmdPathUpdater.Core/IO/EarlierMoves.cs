using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// Where files went in updates made before this run, for the lists of MMD Credit Manager.
    /// A project that was fixed no longer says where its files used
    /// to be, but the backup made at that time does: the same slot, the old location there, the
    /// new one here. An update that was undone leaves no trace, as both say the same then.
    ///
    /// Only looks. Nothing is concluded from a backup whose project was rebuilt since: it has to
    /// have the same slots with the same file names, or one file could be taken for another.
    /// </summary>
    internal sealed class EarlierMoves
    {
        /// <summary>How much is read at most. Backups of hundreds of projects can be many gigabytes.</summary>
        internal const long MostBytes = 200L * 1024 * 1024;

        private readonly IFileOps _ops;
        private readonly Dictionary<string, List<KeyValuePair<string, string>>> _compared = new Dictionary<string, List<KeyValuePair<string, string>>>();
        private string _of;
        private List<KeyValuePair<string, string>> _moves;

        public EarlierMoves(IFileOps ops)
        {
            _ops = ops;
        }

        /// <param name="projects">The projects as they are now.</param>
        /// <param name="first">Folders whose projects matter most: those with a .mcmp file.</param>
        public List<KeyValuePair<string, string>> Of(IEnumerable<ProjectFile> projects, IEnumerable<string> first, Encoding encoding)
        {
            List<ProjectFile> usable = projects.Where(p => p.CanBeChanged).ToList();
            var folders = new HashSet<string>(first.Select(PathText.Key));
            string of = encoding.CodePage + "|" + string.Join("|", usable.Select(Now).Concat(folders)); // read another way, the names differ
            if (of == _of) return _moves;

            Dictionary<string, ProjectFile> byPlace = usable.GroupBy(p => PathText.Key(p.FilePath)).ToDictionary(g => g.Key, g => g.First());
            var moves = new List<KeyValuePair<string, string>>();
            long read = 0;
            foreach (OldBackup backup in BackupCleanup.Make(_ops, usable.Select(p => p.FilePath), new string[0]).Files(CleanupMode.AllButLastUpdate)
                         .OrderByDescending(b => folders.Contains(PathText.Key(FolderOf(b)))).ThenByDescending(b => b.File, StringComparer.OrdinalIgnoreCase))
            {
                if (!byPlace.TryGetValue(PathText.Key(PathText.Join(FolderOf(backup), PathText.FileName(backup.File))), out ProjectFile project)) continue;
                string pair = encoding.CodePage + "|" + PathText.Key(backup.File) + "|" + Now(project);
                if (!_compared.TryGetValue(pair, out List<KeyValuePair<string, string>> found))
                {
                    read += backup.Size;
                    if (read > MostBytes) break;
                    _compared[pair] = found = Compare(ProjectFile.Load(backup.File, encoding, _ops), project);
                }

                moves.AddRange(found);
            }

            _of = of;
            return _moves = moves;
        }

        private static string Now(ProjectFile project) => PathText.Key(project.FilePath) + "*" + project.Stamp;

        /// <summary>The folder of the project a backup is of: ...\(backups)\(date and time)\name.</summary>
        private static string FolderOf(OldBackup backup) => PathText.Folder(PathText.Folder(PathText.Folder(backup.File)));

        private static List<KeyValuePair<string, string>> Compare(ProjectFile then, ProjectFile now)
        {
            var moves = new List<KeyValuePair<string, string>>();
            if (then == null || !then.CanBeChanged || then.Fields.Count != now.Fields.Count) return moves;
            for (int i = 0; i < then.Fields.Count; i++)
            {
                PathField old = then.Fields[i], current = now.Fields[i];
                if (old.Kind != current.Kind || !PathText.Same(PathText.FileName(old.Text), PathText.FileName(current.Text)))
                    return new List<KeyValuePair<string, string>>();
                if (!PathText.Same(old.Text, current.Text)) moves.Add(new KeyValuePair<string, string>(old.Text, current.Text));
            }

            return moves;
        }
    }
}
