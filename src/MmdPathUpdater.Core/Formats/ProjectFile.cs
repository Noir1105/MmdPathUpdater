using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.Formats
{
    public enum ProjectType
    {
        Pmm,
        Emm
    }

    /// <summary>The outcome of preparing changed file contents in memory.</summary>
    public sealed class BuildResult
    {
        /// <summary>The complete new file contents, or null when it could not be built.</summary>
        public byte[] Bytes { get; set; }

        public List<Problem> Problems { get; } = new List<Problem>();

        public bool Ok
        {
            get
            {
                if (Bytes == null) return false;
                foreach (var p in Problems)
                    if (p.Severity == Severity.Error) return false;
                return true;
            }
        }
    }

    /// <summary>
    /// A loaded project file (.pmm or .emm): where it is, the slots that hold
    /// file locations, and a fingerprint of the file as it was when loaded.
    /// The file's bytes are not kept in memory; they are read again when saving.
    /// </summary>
    public abstract class ProjectFile
    {
        /// <summary>MMD cannot store a location longer than this many bytes (256-byte slot, one for the end marker).</summary>
        public const int MaxPathBytes = 255;

        /// <summary>
        /// A larger file is not read at all: it would need more memory than the PC may have. Real
        /// ones, .mcmp files included, are far smaller.
        /// </summary>
        public const long MaxBytes = 500L * 1024 * 1024;

        internal static bool TooLarge(IFileOps ops, string path) => ops.Size(path) > MaxBytes;

        private readonly List<PathField> _fields = new List<PathField>();

        protected ProjectFile(string filePath, ProjectType type, Encoding encoding)
        {
            FilePath = filePath;
            Type = type;
            Encoding = encoding;
        }

        public string FilePath { get; }

        public string FileName => Path.GetFileName(FilePath);

        public string Folder => Path.GetDirectoryName(FilePath);

        public ProjectType Type { get; }

        /// <summary>How text is read and written, i.e. the way MMD does it on this PC.</summary>
        public Encoding Encoding { get; }

        /// <summary>Set when the file cannot be read. Such a file is never changed.</summary>
        public Problem LoadProblem { get; protected set; }

        public bool CanBeChanged => LoadProblem == null;

        public IReadOnlyList<PathField> Fields => _fields;

        public long Size { get; private set; }

        /// <summary>Identifies the exact contents of the file as loaded.</summary>
        public string Fingerprint { get; private set; }

        /// <summary>
        /// The file's size and time of last change when it was loaded (see IFileOps.Stamp).
        /// A cheap first test for "has another program saved this file since?".
        /// </summary>
        public string Stamp { get; internal set; }

        /// <summary>
        /// Loads a project file. Never throws for a bad file: the result then has
        /// <see cref="LoadProblem"/> set and no slots.
        /// </summary>
        public static ProjectFile Load(string path, Encoding encoding, IFileOps ops)
        {
            ProjectFile file = Create(path, encoding);
            if (file == null) return null;
            if (!NetworkPlaces.MayLookAt(path))
            {
                file.LoadProblem = Problem.Error(ProblemCode.NetworkPlace, path);
                return file;
            }

            // Taken before reading: if the file is written while it is being read, the mark
            // will differ next time, and the file is then simply read again.
            string stamp = ops.Stamp(path);

            if (TooLarge(ops, path))
            {
                file.LoadProblem = Problem.Error(ProblemCode.Unreadable, path, "larger than " + MaxBytes + " bytes");
                file.Stamp = stamp;
                return file;
            }

            byte[] bytes;
            try
            {
                bytes = ops.ReadAllBytes(path);
            }
            catch (Exception ex) when (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                file.LoadProblem = Problem.Error(ProblemCode.FileMissing, path, ex.Message);
                return file;
            }
            catch (Exception ex) when (WindowsFileOps.IsInUse(ex))
            {
                file.LoadProblem = Problem.Error(ProblemCode.FileInUse, path, ex.Message);
                return file;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException
                                       || ex is System.Security.SecurityException)
            {
                file.LoadProblem = Problem.Error(ProblemCode.NotAllowed, path, ex.Message);
                return file;
            }
            catch (OutOfMemoryException ex)
            {
                file.LoadProblem = Problem.Error(ProblemCode.Unreadable, path, ex.Message);
                file.Stamp = stamp; // it is not tried again until the file changes
                return file;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException)
            {
                // A name Windows does not allow, such as one with "?" in it: there is no such file.
                file.LoadProblem = Problem.Error(ProblemCode.FileMissing, path, ex.Message);
                return file;
            }

            file.Stamp = stamp;
            file.Size = bytes.Length;
            file.Fingerprint = FingerprintOf(bytes);
            file.Parse(bytes);
            return file;
        }

        /// <summary>Picks the reader for a file by its extension. Null when it is not a project file.</summary>
        public static ProjectFile Create(string path, Encoding encoding)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                Path.GetFullPath(path); // refuses text that cannot be a location at all
                switch ((Path.GetExtension(path) ?? "").ToLowerInvariant())
                {
                    case ".pmm": return new PmmFile(path, encoding);
                    case ".emm": return new EmmFile(path, encoding);
                    default: return null;
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException
                                       || ex is PathTooLongException || ex is System.Security.SecurityException)
            {
                return null; // e.g. a hand-edited session file with nonsense in it
            }
        }

        /// <summary>Reads the bytes again, replacing the slot list. Used by the checks after saving.</summary>
        public void Parse(byte[] bytes)
        {
            _fields.Clear();
            LoadProblem = null;
            try
            {
                Read(bytes, _fields);
            }
            catch (Exception ex)
            {
                // A reader must never bring the program down because of a strange file.
                _fields.Clear();
                LoadProblem = Problem.Error(ProblemCode.Unreadable, FilePath, ex.GetType().Name + ": " + ex.Message);
            }

            if (LoadProblem != null) _fields.Clear();
        }

        /// <summary>Finds every slot. Sets <see cref="LoadProblem"/> if the file cannot be read.</summary>
        protected abstract void Read(byte[] bytes, List<PathField> fields);

        /// <summary>
        /// Returns the complete new file contents with the given slots changed.
        /// Works in memory only; nothing is saved here.
        /// </summary>
        public abstract BuildResult BuildChanged(byte[] original, IReadOnlyDictionary<PathField, string> changes);

        public static string FingerprintOf(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var text = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) text.Append(b.ToString("x2"));
                return text.ToString();
            }
        }

        /// <summary>Turns stored bytes into text for display. Never fails; odd bytes become "?".</summary>
        public static string Decode(Encoding encoding, byte[] bytes, int index, int count)
            => encoding.GetString(bytes, index, count);

        /// <summary>
        /// Turns a location into bytes exactly as MMD would read them back.
        /// Fails (and reports which characters) if any character cannot be stored.
        /// </summary>
        public static bool TryEncode(Encoding encoding, string text, out byte[] bytes, out string badCharacters)
        {
            var strict = Encoding.GetEncoding(encoding.CodePage,
                                              EncoderFallback.ExceptionFallback,
                                              DecoderFallback.ReplacementFallback);
            badCharacters = null;
            try
            {
                bytes = strict.GetBytes(text);
                if (strict.GetString(bytes) == text) return true;
            }
            catch (EncoderFallbackException)
            {
            }

            bytes = null;
            badCharacters = FindBadCharacters(strict, text);
            return false;
        }

        private static string FindBadCharacters(Encoding strict, string text)
        {
            var bad = new List<string>();
            for (int i = 0; i < text.Length; i++)
            {
                string piece = char.IsHighSurrogate(text[i]) && i + 1 < text.Length
                    ? text.Substring(i++, 2)
                    : text[i].ToString();
                bool ok;
                try { ok = strict.GetString(strict.GetBytes(piece)) == piece; }
                catch (EncoderFallbackException) { ok = false; }
                if (!ok && !bad.Contains(piece)) bad.Add(piece);
            }

            return string.Join(" ", bad);
        }
    }
}
