using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.Tests.Mocks
{
    /// <summary>
    /// A pretend disk that lives in memory. Tests use it so that nothing on the real
    /// computer is read or written, and so that any step can be made to fail on purpose
    /// (file in use, disk full, the program stopping half-way).
    /// </summary>
    public sealed class FakeFileOps : IFileOps
    {
        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Folders that exist but cannot be opened, like a protected system folder.</summary>
        public readonly HashSet<string> UnreadableFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Called before every operation with its name ("read", "write", "backup", "copy", "swap",
        /// "name", "delete", "createFolder") and the file involved. "backup" is a write into a backup folder,
        /// and "name" gives a finished backup its own name. Return an exception to make
        /// that step fail; return null to let it happen.
        /// </summary>
        public Func<string, string, Exception> FailWhen;

        /// <summary>
        /// Called with the operation ("write", "backup", "copy", "swap"), the file, and the bytes about
        /// to land on the pretend disk. What it returns is stored instead. This plays a
        /// disk that damages what is written to it.
        /// </summary>
        public Func<string, string, byte[], byte[]> Tamper;

        /// <summary>Every operation that changed the disk, in order: "write C:\a.txt".</summary>
        public readonly List<string> Log = new List<string>();

        public IEnumerable<string> AllFiles => _files.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase);

        public FakeFileOps AddFile(string path, byte[] bytes = null)
        {
            string tidy = PathText.Normalize(path);
            lock (_files)
            {
                _files[tidy] = bytes ?? new byte[0];
                _written[tidy] = ++_clock; // every write gets a later "time of last change"
                AddFolder(PathText.Folder(tidy));
            }

            return this;
        }

        /// <summary>Every place that was looked at, read or written in any way: to prove that some were not.</summary>
        public readonly List<string> Asked = new List<string>();

        /// <summary>Those among them that are on a server, or written in another way that is not a drive letter.</summary>
        public List<string> AskedServers()
        {
            lock (_files) return Asked.Where(p => p.StartsWith("\\", StringComparison.Ordinal) || p.StartsWith("/", StringComparison.Ordinal)).ToList();
        }

        private void Note(string path)
        {
            lock (_files) Asked.Add(path ?? "");
        }

        /// <summary>Called before each look at a stamp or a folder, which may come from the background. Lets a test play a slow drive.</summary>
        public Action<string> OnLook;

        private void Look(string path)
        {
            OnLook?.Invoke(path);
            Note(path);
        }

        private readonly Dictionary<string, int> _written = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private int _clock;

        /// <summary>How many times <see cref="Stamp"/> was asked for, and how many files were read: to prove a check was cheap.</summary>
        public int StampsAsked;
        public int Reads;

        public string Stamp(string path)
        {
            Look(path);
            string tidy = PathText.Normalize(path);
            lock (_files) StampsAsked++;
            lock (_files) return _files.TryGetValue(tidy, out byte[] bytes) ? bytes.Length + ":" + _written[tidy] : null;
        }

        /// <summary>Plays a program that rewrites a file with the same contents (only the time changes).</summary>
        public void Touch(string path)
        {
            string tidy = PathText.Normalize(path);
            if (_files.ContainsKey(tidy)) _written[tidy] = ++_clock;
        }

        public FakeFileOps AddFiles(params string[] paths)
        {
            foreach (string path in paths) AddFile(path);
            return this;
        }

        public FakeFileOps AddFolder(string folder)
        {
            string[] parts = PathText.Split(folder);
            lock (_files) for (int i = 1; i <= parts.Length; i++) _folders.Add(string.Join("\\", parts, 0, i));
            return this;
        }

        /// <summary>
        /// Makes a folder that is only a link to another one, like a Windows junction. What is
        /// behind it can be listed, looked up and read through it.
        /// </summary>
        public FakeFileOps AddLink(string link, string target)
        {
            string tidy = PathText.Normalize(link);
            AddFolder(tidy);
            _links[tidy] = PathText.Normalize(target);
            return this;
        }

        private readonly Dictionary<string, string> _links = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public bool IsFolderLink(string folder)
        {
            Note(folder);
            return _links.ContainsKey(PathText.Normalize(folder));
        }

        public string RealFolder(string folder)
        {
            Note(folder);
            return Real(folder);
        }

        /// <summary>The location with every link in it followed.</summary>
        private string Real(string path)
        {
            string real = PathText.Normalize(path);
            for (int hop = 0; hop < 20 && _links.Count > 0; hop++)
            {
                string link = _links.Keys.FirstOrDefault(l => real.Equals(l, StringComparison.OrdinalIgnoreCase)
                                                              || real.StartsWith(l + "\\", StringComparison.OrdinalIgnoreCase));
                if (link == null) break;
                real = _links[link] + real.Substring(link.Length);
            }

            return real;
        }

        public void RemoveFile(string path)
        {
            lock (_files) _files.Remove(PathText.Normalize(path));
        }

        /// <summary>Moves a whole folder, as a user reorganising their assets would.</summary>
        public void MoveFolder(string from, string to)
        {
            string oldRoot = PathText.Normalize(from);
            string newRoot = PathText.Normalize(to);
            foreach (string file in _files.Keys.ToList())
            {
                if (!file.StartsWith(oldRoot + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                byte[] bytes = _files[file];
                _files.Remove(file);
                AddFile(newRoot + file.Substring(oldRoot.Length), bytes);
            }

            _folders.RemoveWhere(f => f.Equals(oldRoot, StringComparison.OrdinalIgnoreCase)
                                      || f.StartsWith(oldRoot + "\\", StringComparison.OrdinalIgnoreCase));
        }

        public byte[] Get(string path) => _files[PathText.Normalize(path)];

        public bool FileExists(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            Note(path);
            return _files.ContainsKey(Real(path));
        }

        public bool FolderExists(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            Look(path);
            lock (_files) return _folders.Contains(Real(path));
        }

        public byte[] ReadAllBytes(string path)
        {
            Reads++;
            Check("read", path);
            if (!_files.TryGetValue(Real(path), out byte[] bytes)) throw new FileNotFoundException("not found", path);
            return (byte[])bytes.Clone();
        }

        public void WriteAllBytes(string path, byte[] bytes)
        {
            string operation = IsBackup(path) ? "backup" : "write";
            Check(operation, path);
            AddFile(path, Landed(operation, path, (byte[])bytes.Clone()));
            Log.Add("write " + PathText.Normalize(path));
        }

        private static bool IsBackup(string path) => path.Contains("\\" + SafeWriter.BackupFolderName + "\\");

        public void CopyFile(string from, string to)
        {
            Note(from);
            Check("copy", to);
            if (!_files.TryGetValue(PathText.Normalize(from), out byte[] bytes)) throw new FileNotFoundException("not found", from);
            AddFile(to, Landed("copy", to, (byte[])bytes.Clone()));
            Log.Add("copy " + PathText.Normalize(from) + " -> " + PathText.Normalize(to));
        }

        public void SwapIn(string tempFile, string target)
        {
            Note(tempFile);
            string operation = IsBackup(target) ? "name" : "swap";
            Check(operation, target);
            string temp = PathText.Normalize(tempFile);
            if (!_files.TryGetValue(temp, out byte[] bytes)) throw new FileNotFoundException("not found", tempFile);
            lock (_files) _files.Remove(temp);
            AddFile(target, Landed(operation, target, bytes));
            Log.Add(operation + " " + PathText.Normalize(target));
        }

        public void DeleteFile(string path)
        {
            Check("delete", path);
            bool gone;
            lock (_files) gone = _files.Remove(PathText.Normalize(path));
            if (gone) Log.Add("delete " + PathText.Normalize(path));
        }

        /// <summary>Files that say they are larger than they are.</summary>
        public readonly Dictionary<string, long> PretendSizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        public long Size(string path)
        {
            Note(path);
            if (PretendSizes.TryGetValue(PathText.Normalize(path), out long size)) return size;
            return _files.TryGetValue(PathText.Normalize(path), out byte[] bytes) ? bytes.Length : 0;
        }

        /// <summary>What was put into the pretend Recycle Bin.</summary>
        public readonly List<string> Bin = new List<string>();

        public void Recycle(string path)
        {
            Check("recycle", path);
            if (_files.Remove(PathText.Normalize(path))) Bin.Add(PathText.Normalize(path));
        }

        public void DeleteFolderIfEmpty(string folder)
        {
            Note(folder);
            string tidy = PathText.Normalize(folder);
            if (Inside(_files.Keys, tidy).Count == 0 && Inside(_folders, tidy).Count == 0) _folders.Remove(tidy);
        }

        public void CreateFolder(string path)
        {
            Check("createFolder", path);
            AddFolder(path);
        }

        /// <summary>Called with each folder whose files are listed. Lets a test pause or watch a search.</summary>
        public Action<string> OnList;

        public IEnumerable<string> ListFiles(string folder)
        {
            string tidy = PathText.Normalize(folder);
            Note(folder);
            OnList?.Invoke(tidy);
            if (UnreadableFolders.Contains(tidy)) return new string[0];
            return Inside(_files.Keys, tidy);
        }

        public bool IsEmptyFolder(string folder)
            => FolderExists(folder) && !UnreadableFolders.Contains(PathText.Normalize(folder)) && !ListFiles(folder).Any() && !ListFolders(folder).Any();

        public IEnumerable<string> ListFolders(string folder)
        {
            Note(folder);
            string tidy = PathText.Normalize(folder);
            if (UnreadableFolders.Contains(tidy)) return new string[0];
            return Inside(_folders, tidy);
        }

        /// <summary>The names directly inside a folder, as seen from there (also when the folder is reached through a link).</summary>
        private List<string> Inside(IEnumerable<string> all, string folder)
        {
            string real = Real(folder);
            return all.Where(f => PathText.Folder(f).Equals(real, StringComparison.OrdinalIgnoreCase))
                      .Select(f => folder + f.Substring(real.Length)).ToList();
        }

        private byte[] Landed(string operation, string path, byte[] bytes)
            => Tamper == null ? bytes : Tamper(operation, PathText.Normalize(path), bytes);

        private void Check(string operation, string path)
        {
            Note(path);
            Exception failure = FailWhen?.Invoke(operation, PathText.Normalize(path));
            if (failure != null) throw failure;
        }

        /// <summary>The error Windows gives when another program has the file open.</summary>
        public static IOException InUse() => new IOException("The process cannot access the file.", unchecked((int)0x80070020));

        /// <summary>The error Windows gives when the disk is full.</summary>
        public static IOException DiskFull() => new IOException("There is not enough space on the disk.", unchecked((int)0x80070070));
    }
}
