using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// The doorway to the disk. Everything goes through this, so tests can swap in a pretend
    /// disk and make any step fail on purpose. Only LogFile (the program's own log) and
    /// EnvironmentProbe (the header of MMD's exe) use the disk themselves.
    /// </summary>
    public interface IFileOps
    {
        bool FileExists(string path);

        bool FolderExists(string path);

        byte[] ReadAllBytes(string path);

        /// <summary>Creates or overwrites the file, and makes sure it has reached the disk.</summary>
        void WriteAllBytes(string path, byte[] bytes);

        /// <summary>Copies a file, overwriting the destination if it exists.</summary>
        void CopyFile(string from, string to);

        /// <summary>
        /// Replaces <paramref name="target"/> with <paramref name="tempFile"/> in one step,
        /// so the target is always whole: either the old contents or the new, never half.
        /// </summary>
        void SwapIn(string tempFile, string target);

        /// <summary>Deletes a file. Does nothing if it is not there.</summary>
        void DeleteFile(string path);

        /// <summary>
        /// A mark that changes whenever the file is written: its size and the time it was
        /// last changed. Null if the file is not there. Costs almost nothing, so it is used
        /// to notice that a project was saved by another program before reading it again.
        /// </summary>
        string Stamp(string path);

        void CreateFolder(string path);

        /// <summary>How many bytes a file holds. 0 if that cannot be told.</summary>
        long Size(string path);

        /// <summary>
        /// Deletes a file the way Explorer does: into the Recycle Bin, where the drive has one.
        /// Asks nothing. Throws when the file is still there afterwards.
        /// </summary>
        void Recycle(string path);

        /// <summary>Deletes a folder, but only if there is nothing in it. Otherwise, or if Windows refuses, it stays.</summary>
        void DeleteFolderIfEmpty(string folder);

        /// <summary>Files directly inside a folder. Empty if the folder cannot be read.</summary>
        IEnumerable<string> ListFiles(string folder);

        /// <summary>Folders directly inside a folder. Empty if the folder cannot be read.</summary>
        IEnumerable<string> ListFolders(string folder);

        /// <summary>True for a folder with nothing in it. False if that cannot be told.</summary>
        bool IsEmptyFolder(string folder);

        /// <summary>True for a folder that is only a link to another one (a junction or a symbolic link).</summary>
        bool IsFolderLink(string folder);

        /// <summary>Where a folder really is, with every link on the way followed. The folder itself if that cannot be told.</summary>
        string RealFolder(string folder);
    }

    /// <summary>
    /// The real disk. The last line of the ban on servers (see <see cref="NetworkPlaces"/>): those
    /// who ask are expected to have checked, and if one forgot, nothing is contacted. What only looks
    /// then says "not there"; what reads or changes something throws <see cref="NetworkPlaceException"/>.
    /// </summary>
    public sealed class WindowsFileOps : IFileOps
    {
        private readonly string _own;

        /// <param name="ownFolder">
        /// The program's own folder, for its settings and notes. It alone may be on a server: some
        /// companies and schools keep that part of Windows on one.
        /// </param>
        public WindowsFileOps(string ownFolder = null)
        {
            _own = PathText.Key(ownFolder);
        }

        /// <summary>Called before anything is asked of Windows about a location.</summary>
        private void Guard(string path)
        {
            if (IsOwn(path)) return;
            if (!NetworkPlaces.MayLookAt(path) || !NetworkPlaces.MayLookAt(WholePath(path))) throw new NetworkPlaceException(path);
        }

        private bool IsOwn(string path)
            => _own.Length > 0 && !NetworkPlaces.GoesUp(path) && (PathText.Key(path) == _own || PathText.Key(path).StartsWith(_own + "\\", StringComparison.Ordinal));

        /// <summary>A relative location starts from the folder the program was started in, which can be on a server.</summary>
        private static string WholePath(string path)
        {
            try
            {
                return string.IsNullOrWhiteSpace(path) ? "" : Path.GetFullPath(path);
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                return ""; // not a location at all: Windows says so itself
            }
        }

        public bool FileExists(string path)
        {
            try
            {
                Guard(path);
                return !string.IsNullOrEmpty(path) && File.Exists(path);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool FolderExists(string path)
        {
            try
            {
                Guard(path);
                return !string.IsNullOrEmpty(path) && Directory.Exists(path);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public byte[] ReadAllBytes(string path)
        {
            Guard(path);
            return File.ReadAllBytes(path);
        }

        public void WriteAllBytes(string path, byte[] bytes)
        {
            Guard(path);
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true); // through to the disk, not just to Windows' cache
            }
        }

        public void CopyFile(string from, string to)
        {
            Guard(from);
            Guard(to);
            File.Copy(from, to, true);
        }

        public void SwapIn(string tempFile, string target)
        {
            Guard(tempFile);
            Guard(target);
            try
            {
                // Keeps the target's attributes and permissions.
                File.Replace(tempFile, target, null, true);
                return;
            }
            catch (IOException ex) when (!IsInUse(ex) && File.Exists(tempFile))
            {
                // Some drives (network drives, memory cards) do not support Replace.
                // Fall through to a plain one-step rename.
            }
            catch (PlatformNotSupportedException)
            {
            }

            if (MoveFileEx(tempFile, target, MoveFileReplaceExisting | MoveFileWriteThrough)) return;

            // With Windows' own number for the reason, so that "in use" is recognised and tried again.
            int error = Marshal.GetLastWin32Error();
            string message = "Could not swap the new file in: " + new Win32Exception(error).Message;
            if (error == ErrorAccessDenied) throw new UnauthorizedAccessException(message);
            throw new IOException(message, unchecked((int)0x80070000) | error);
        }

        public void DeleteFile(string path)
        {
            Guard(path);
            if (File.Exists(path)) File.Delete(path);
        }

        public string Stamp(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path)) return null;
                Guard(path);
                var info = new FileInfo(path);
                return info.Exists ? info.Length + ":" + info.LastWriteTimeUtc.Ticks : null;
            }
            catch (Exception)
            {
                return null; // a name Windows does not allow, or no permission: as good as not there
            }
        }

        public void CreateFolder(string path)
        {
            Guard(path);
            Directory.CreateDirectory(path);
        }

        public long Size(string path)
        {
            try
            {
                Guard(path);
                return new FileInfo(path).Length;
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                return 0;
            }
        }

        public void Recycle(string path)
        {
            Guard(path);
            const uint delete = 3;
            const ushort toBinWithoutAsking = 0x40 | 0x10 | 0x4 | 0x400; // allow undo, no question, silent, no error window
            string list = Path.GetFullPath(path) + "\0\0"; // Windows takes a list of files, ended by an empty one

            int code;
            if (IntPtr.Size == 4)
            {
                var job = new FileJob32 { What = delete, From = list, How = toBinWithoutAsking };
                code = SHFileOperation32(ref job);
            }
            else
            {
                var job = new FileJob64 { What = delete, From = list, How = toBinWithoutAsking };
                code = SHFileOperation64(ref job);
            }

            if (File.Exists(path)) throw new IOException("Windows did not delete the file (" + code + "): " + path);
        }

        public void DeleteFolderIfEmpty(string folder)
        {
            try
            {
                Guard(folder);
                if (!Directory.EnumerateFileSystemEntries(folder).GetEnumerator().MoveNext()) Directory.Delete(folder, false);
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                // An empty folder left behind does no harm.
            }
        }

        public IEnumerable<string> ListFiles(string folder)
        {
            try
            {
                Guard(folder);
                return Directory.GetFiles(folder);
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                return new string[0];
            }
        }

        public IEnumerable<string> ListFolders(string folder)
        {
            try
            {
                Guard(folder);
                return Directory.GetDirectories(folder);
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                return new string[0];
            }
        }

        public bool IsEmptyFolder(string folder)
        {
            try
            {
                Guard(folder);
                return !Directory.EnumerateFileSystemEntries(folder).Any();
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                return false;
            }
        }

        public bool IsFolderLink(string folder)
        {
            try
            {
                Guard(folder);
                if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) == 0) return false;

                // OneDrive marks its ordinary folders in a similar way: only real links count.
                IntPtr found = FindFirstFile(folder.TrimEnd('\\'), out FindData data);
                if (found == InvalidHandle) return false;
                FindClose(found);
                return data.Reserved0 == TagJunction || data.Reserved0 == TagSymbolicLink;
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                return false;
            }
        }

        public string RealFolder(string folder)
        {
            try
            {
                Guard(folder);
                using (SafeFileHandle handle = CreateFile(folder, 0, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero,
                                                          FileMode.Open, OpenFolders, IntPtr.Zero))
                {
                    if (handle.IsInvalid) return folder;
                    var text = new StringBuilder(1024);
                    uint length = GetFinalPathNameByHandle(handle, text, (uint)text.Capacity, 0);
                    if (length >= text.Capacity)
                    {
                        text.Capacity = (int)length + 1;
                        length = GetFinalPathNameByHandle(handle, text, (uint)text.Capacity, 0);
                    }

                    if (length == 0 || length >= text.Capacity) return folder;
                    string real = text.ToString();
                    if (real.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + real.Substring(8);
                    return real.StartsWith(@"\\?\", StringComparison.Ordinal) ? real.Substring(4) : real;
                }
            }
            catch (Exception ex) when (IsSkippable(ex))
            {
                return folder;
            }
        }

        /// <summary>True when the error means "another program has this file open".</summary>
        public static bool IsInUse(Exception ex)
        {
            int code = ex.HResult & 0xFFFF;
            return ex is IOException && (code == 32 || code == 33); // sharing / lock violation
        }

        /// <summary>True when the error means "the disk is full".</summary>
        public static bool IsDiskFull(Exception ex)
        {
            int code = ex.HResult & 0xFFFF;
            return ex is IOException && (code == 112 || code == 39);
        }

        private static bool IsSkippable(Exception ex)
            => ex is UnauthorizedAccessException || ex is IOException || ex is ArgumentException
               || ex is NotSupportedException || ex is System.Security.SecurityException;

        private const int ErrorAccessDenied = 5;
        private const uint TagJunction = 0xA0000003;
        private const uint TagSymbolicLink = 0xA000000C;
        private const int OpenFolders = 0x02000000; // needed to open a folder rather than a file
        private static readonly IntPtr InvalidHandle = new IntPtr(-1);

        // The same order to Windows, laid out in memory as 32-bit and as 64-bit programs must.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        private struct FileJob32
        {
            public IntPtr Window;
            public uint What;
            public string From, To;
            public ushort How;
            [MarshalAs(UnmanagedType.Bool)] public bool Stopped;
            public IntPtr Names;
            public string Title;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileJob64
        {
            public IntPtr Window;
            public uint What;
            public string From, To;
            public ushort How;
            [MarshalAs(UnmanagedType.Bool)] public bool Stopped;
            public IntPtr Names;
            public string Title;
        }

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation32(ref FileJob32 job);

        [DllImport("shell32.dll", EntryPoint = "SHFileOperationW", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation64(ref FileJob64 job);

        private const int MoveFileReplaceExisting = 0x1;
        private const int MoveFileWriteThrough = 0x8;

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileEx(string existingFileName, string newFileName, int flags);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FindData
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint SizeHigh, SizeLow;
            public uint Reserved0; // for a link: what kind of link
            public uint Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr FindFirstFile(string name, out FindData data);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindClose(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string name, uint access, FileShare share, IntPtr security,
                                                        FileMode mode, int flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder path, uint size, uint flags);
    }
}
