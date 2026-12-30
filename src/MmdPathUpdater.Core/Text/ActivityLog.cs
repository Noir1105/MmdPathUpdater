using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MmdPathUpdater.Text
{
    /// <summary>One thing the program did, or one thing that went wrong.</summary>
    public sealed class LogEntry
    {
        private readonly Func<string> _words;

        internal LogEntry(DateTime time, Severity level, Func<string> words, string detail)
        {
            Time = time;
            Level = level;
            _words = words;
            Detail = detail;
        }

        public DateTime Time { get; }

        public Severity Level { get; }

        /// <summary>
        /// A plain sentence. This is what the log panel shows. It is worded each time it is
        /// asked for, so when the language is changed, what was said before follows.
        /// </summary>
        public string Text => _words();

        /// <summary>Technical detail for bug reports. Only in the log file and in "Copy details".</summary>
        public string Detail { get; }
    }

    /// <summary>
    /// The list of what the program has done, shown in the log panel so the user can
    /// follow along: projects read, rules learned, files found, files saved.
    ///
    /// Safe to call from any thread, and it never throws: keeping a record must never
    /// get in the way of the work being recorded.
    /// </summary>
    public sealed class ActivityLog
    {
        /// <summary>Older entries are dropped from the panel beyond this many. The log file keeps everything.</summary>
        public const int MaxEntries = 2000;

        private readonly object _lock = new object();
        private readonly List<LogEntry> _entries = new List<LogEntry>();
        private readonly Func<DateTime> _clock;

        public ActivityLog(Func<DateTime> clock = null)
        {
            _clock = clock ?? (() => DateTime.Now);
        }

        /// <summary>Raised for every new entry, on the thread that added it.</summary>
        public event Action<LogEntry> Added;

        /// <summary>Receives each entry as one line of text, for the log file. May be null.</summary>
        public Action<string> FileSink { get; set; }

        public void Say(string text, string detail = null, Severity level = Severity.Info)
        {
            if (!string.IsNullOrEmpty(text)) Add(() => text, detail, level);
        }

        /// <summary>Records one of the program's own texts, by its key. See <see cref="Strings.Get"/>.</summary>
        public void Tell(string key, params object[] values) => Add(() => Strings.Get(key, values), null, Severity.Info);

        /// <summary>The same, for something the user should know about, with detail for the log file.</summary>
        public void Warn(string key, string detail, params object[] values)
            => Add(() => Strings.Get(key, values), detail, Severity.Warning);

        private void Add(Func<string> words, string detail, Severity level)
        {
            var entry = new LogEntry(_clock(), level, words, detail);

            lock (_lock)
            {
                _entries.Add(entry);
                if (_entries.Count > MaxEntries) _entries.RemoveRange(0, _entries.Count - MaxEntries);
            }

            try
            {
                FileSink?.Invoke(FileLine(entry));
            }
            catch (Exception)
            {
                // A full disk or a locked log file must not stop the program.
            }

            try
            {
                Added?.Invoke(entry);
            }
            catch (Exception)
            {
                // A screen that fails to show an entry must not stop the work either.
            }
        }

        /// <summary>Records a problem: the sentence and what to do for people, code and detail for the file.</summary>
        public void Say(Problem problem)
        {
            if (problem == null) return;
            Add(() => Words(problem),
                problem.Code + " | " + problem.Subject + (problem.Detail == null ? "" : " | " + problem.Detail), problem.Severity);
        }

        private static string Words(Problem problem)
        {
            string about = FileNameOf(problem.Subject);
            string text = (about.Length == 0 ? "" : about + ": ") + Strings.Say(problem);
            string action = Strings.WhatToDo(problem);
            return action.Length > 0 ? text + " " + action : text;
        }

        /// <summary>A copy of the entries so far, oldest first.</summary>
        public List<LogEntry> Entries()
        {
            lock (_lock) return new List<LogEntry>(_entries);
        }

        public void Clear()
        {
            lock (_lock) _entries.Clear();
        }

        /// <summary>
        /// Everything as text, for the Copy button. With detail, it is what a bug report
        /// needs, so the user's Windows name is taken out of it.
        /// </summary>
        public string AsText(bool withDetail)
        {
            var text = new StringBuilder();
            foreach (LogEntry entry in Entries())
            {
                if (withDetail)
                {
                    text.AppendLine(FileLine(entry));
                }
                else
                {
                    text.Append(entry.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append("  ").AppendLine(entry.Text);
                }
            }

            return withDetail ? Privacy.Clean(text.ToString()) : text.ToString();
        }

        public static string FileLine(LogEntry entry)
        {
            string line = entry.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                          + " [" + entry.Level + "] " + OneLine(entry.Text);
            return string.IsNullOrEmpty(entry.Detail) ? line : line + " | " + OneLine(entry.Detail);
        }

        private static string OneLine(string text) => text.Replace("\r", " ").Replace("\n", " ");

        private static string FileNameOf(string location)
        {
            if (string.IsNullOrEmpty(location)) return "";
            int slash = location.LastIndexOfAny(new[] { '\\', '/' });
            return slash >= 0 && slash < location.Length - 1 ? location.Substring(slash + 1) : location;
        }
    }
}
