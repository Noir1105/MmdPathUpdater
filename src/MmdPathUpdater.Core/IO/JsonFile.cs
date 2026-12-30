using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// Reads and writes the program's own small data files (settings, the notes kept
    /// while updating, the remembered session). These are never the user's project files.
    ///
    /// Writing goes to a temporary file first and is then swapped in, so a data file
    /// is never left half-written, even if the PC loses power at that moment.
    /// </summary>
    public static class JsonFile
    {
        private const int Attempts = 5;
        private const int RetryDelayMs = 100;

        /// <summary>What came of reading a data file.</summary>
        public enum ReadState
        {
            Read,

            /// <summary>There is no such file.</summary>
            NotThere,

            /// <summary>It is there, but Windows would not let it be read: another program has it open, say.</summary>
            Blocked,

            /// <summary>It was read, but makes no sense.</summary>
            Damaged
        }

        /// <summary>Reads a data file. Returns null when it is not there or cannot be understood.</summary>
        public static T Read<T>(IFileOps ops, string path) where T : class => Read<T>(ops, path, out _);

        /// <summary>
        /// Reads a data file and says why if that did not work. A file that another program
        /// (a backup, a virus scanner) holds for a moment is tried again a few times.
        /// </summary>
        public static T Read<T>(IFileOps ops, string path, out ReadState state) where T : class
        {
            byte[] bytes;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    state = ReadState.NotThere;
                    if (!ops.FileExists(path)) return null;
                    bytes = ops.ReadAllBytes(path);
                    break;
                }
                catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
                {
                    state = ReadState.NotThere;
                    return null;
                }
                catch (IOException ex) when (WindowsFileOps.IsInUse(ex) && attempt < Attempts)
                {
                    Thread.Sleep(RetryDelayMs);
                }
                catch (Exception)
                {
                    state = ReadState.Blocked;
                    return null;
                }
            }

            try
            {
                using (var stream = new MemoryStream(bytes))
                {
                    var value = new DataContractJsonSerializer(typeof(T)).ReadObject(stream) as T;
                    state = value == null ? ReadState.Damaged : ReadState.Read;
                    return value;
                }
            }
            catch (Exception)
            {
                // A damaged data file must never stop the program; the caller falls back to defaults.
                state = ReadState.Damaged;
                return null;
            }
        }

        /// <summary>Writes a data file whole. Throws the disk's own error if that is not possible.</summary>
        public static void Write<T>(IFileOps ops, string path, T value) where T : class
        {
            byte[] bytes;
            using (var stream = new MemoryStream())
            {
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, new UTF8Encoding(false), false, true))
                    new DataContractJsonSerializer(typeof(T)).WriteObject(writer, value);
                bytes = stream.ToArray();
            }

            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) ops.CreateFolder(folder);

            string temp = path + ".tmp";
            ops.WriteAllBytes(temp, bytes);
            ops.SwapIn(temp, path);
        }
    }
}
