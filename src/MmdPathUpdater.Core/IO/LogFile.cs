using System;
using System.IO;
using System.Text;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// The log file: every line of the activity log together with its technical
    /// detail, kept as "log.txt" in the program's own folder. It is what a bug report
    /// needs when the program itself can no longer show anything.
    ///
    ///   Write(line) --> not open yet? --> file larger than the limit? --> it becomes "log-older.txt"
    ///                                 --> open "log.txt" for adding to
    ///               --> add the line, and hand it to Windows at once (so a crash loses nothing)
    ///
    /// Keeping a record must never get in the way of the work: when the file cannot
    /// be written (disk full, folder not allowed) this quietly stops trying.
    /// Safe to call from any thread.
    /// </summary>
    public sealed class LogFile : IDisposable
    {
        public const string FileName = "log.txt";

        /// <summary>The previous log, kept once when "log.txt" has grown too large.</summary>
        public const string OlderName = "log-older.txt";

        private readonly object _lock = new object();
        private readonly string _folder;
        private readonly long _limit;
        private StreamWriter _writer;
        private bool _stopped;

        /// <param name="folder">The program's own folder.</param>
        /// <param name="limitBytes">How large the file may grow before a new one is started.</param>
        public LogFile(string folder, long limitBytes = 1024 * 1024)
        {
            _folder = folder ?? "";
            _limit = Math.Max(1, limitBytes);
        }

        /// <summary>Where the log is kept.</summary>
        public string Location
        {
            get
            {
                try
                {
                    return Path.Combine(_folder, FileName);
                }
                catch (ArgumentException)
                {
                    return FileName;
                }
            }
        }

        /// <summary>Adds one line. Never throws.</summary>
        public void Write(string line)
        {
            lock (_lock)
            {
                if (_stopped || line == null) return;
                try
                {
                    if (_writer == null) Open();
                    _writer.WriteLine(line);
                    _writer.Flush();
                }
                catch (Exception ex) when (IsDiskError(ex))
                {
                    Stop();
                }
            }
        }

        private void Open()
        {
            Directory.CreateDirectory(_folder);
            string path = Path.Combine(_folder, FileName);

            var now = new FileInfo(path);
            if (now.Exists && now.Length > _limit)
            {
                string older = Path.Combine(_folder, OlderName);
                if (File.Exists(older)) File.Delete(older);
                File.Move(path, older);
            }

            // Others may read the file while the program runs, e.g. to attach it to a bug report.
            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            _writer = new StreamWriter(stream, new UTF8Encoding(true)); // the mark at the start lets every editor show Chinese and Japanese names
        }

        private void Stop()
        {
            _stopped = true;
            try
            {
                _writer?.Dispose();
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                // nothing more can be done about it
            }

            _writer = null;
        }

        public void Dispose()
        {
            lock (_lock) Stop();
        }

        private static bool IsDiskError(Exception ex)
            => ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException
               || ex is ArgumentException || ex is System.Security.SecurityException || ex is ObjectDisposedException;
    }
}
