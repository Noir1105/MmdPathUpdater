using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The list of what the program has done, which the log panel shows so the user
    /// can follow a long search or update.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class ActivityLogTests : IDisposable
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 27, 15, 30, 12);

        public ActivityLogTests()
        {
            Strings.Use(Strings.English);
        }

        public void Dispose() => Strings.Use(Strings.English);

        private static ActivityLog Log() => new ActivityLog(() => Now);

        [Fact]
        public void What_the_program_does_is_listed_in_order_with_the_time()
        {
            ActivityLog log = Log();
            log.Say("Read dance.pmm: 76 files used, 12 missing.");
            log.Say("Rule learned: C:\\Old is now E:\\MMD.");

            List<LogEntry> entries = log.Entries();
            Assert.Equal(2, entries.Count);
            Assert.Equal("Read dance.pmm: 76 files used, 12 missing.", entries[0].Text);
            Assert.Equal(Now, entries[0].Time);
            Assert.Equal(Severity.Info, entries[0].Level);
            Assert.Equal("Rule learned: C:\\Old is now E:\\MMD.", entries[1].Text);
        }

        [Fact]
        public void The_log_panel_is_told_about_each_new_entry()
        {
            ActivityLog log = Log();
            var shown = new List<string>();
            log.Added += entry => shown.Add(entry.Text);

            log.Say("one");
            log.Say("two", level: Severity.Warning);

            Assert.Equal(new[] { "one", "two" }, shown);
        }

        [Fact]
        public void Each_entry_goes_to_the_log_file_as_one_line()
        {
            ActivityLog log = Log();
            var file = new List<string>();
            log.FileSink = file.Add;

            log.Say("Saved dance.pmm.");
            log.Say("Two\r\nlines", "detail on\nmore lines", Severity.Error);

            Assert.Equal(new[]
            {
                "2026-12-27 15:30:12 [Info] Saved dance.pmm.",
                "2026-12-27 15:30:12 [Error] Two  lines | detail on more lines",
            }, file);
        }

        [Fact]
        public void A_problem_is_recorded_as_a_plain_sentence_with_what_to_do()
        {
            ActivityLog log = Log();
            log.Say(Problem.Error(ProblemCode.FileInUse, @"C:\Projects\dance.pmm", "HRESULT 0x80070020"));

            LogEntry entry = log.Entries().Single();
            Assert.Equal(Severity.Error, entry.Level);
            Assert.StartsWith("dance.pmm: ", entry.Text);
            Assert.Contains(Strings.Get("Problem.FileInUse"), entry.Text);
            Assert.Contains(Strings.Get("Problem.FileInUse.Do"), entry.Text);

            // The technical part is kept for bug reports, out of the user's sight.
            Assert.DoesNotContain("HRESULT", entry.Text);
            Assert.DoesNotContain("FileInUse", entry.Text);
            Assert.Contains("FileInUse", entry.Detail);
            Assert.Contains("HRESULT 0x80070020", entry.Detail);
            Assert.Contains(@"C:\Projects\dance.pmm", entry.Detail);
        }

        [Fact]
        public void What_was_said_before_follows_when_the_language_is_changed()
        {
            ActivityLog log = Log();
            var problem = Problem.Info(ProblemCode.StillMissing, @"C:\Projects\dance.pmm", null, 2);

            var file = new List<string>();
            log.FileSink = file.Add;

            log.Say(problem);
            log.Tell("Log.Undone", "dance.pmm");
            log.Warn("Log.SettingsNotSaved", "the disk is full");
            log.Say("as it is");
            Assert.StartsWith("dance.pmm: Saved. 2 files still missing.", log.Entries()[0].Text);
            Assert.Equal("Restored the original of dance.pmm.", log.Entries()[1].Text);

            Strings.Use(Strings.TraditionalChinese);
            Assert.StartsWith("dance.pmm: 已儲存，2 個檔案找不到。", log.Entries()[0].Text);
            Assert.Equal("已還原 dance.pmm。", log.Entries()[1].Text);
            Assert.Equal(Severity.Warning, log.Entries()[2].Level);
            Assert.Equal("the disk is full", log.Entries()[2].Detail);
            Assert.Equal("as it is", log.Entries()[3].Text);

            // The log file is a record: what is written there stays as it was written.
            Assert.Contains("Restored the original of dance.pmm.", file[1]);
        }

        [Fact]
        public void A_problem_about_nothing_in_particular_has_no_empty_name_in_front()
        {
            ActivityLog log = Log();
            log.Say(Problem.Warning(ProblemCode.MmdRunning, null));
            log.Say(Problem.Warning(ProblemCode.MmdRunning, ""));

            Assert.All(log.Entries(), entry => Assert.Equal(Strings.Get("Problem.MmdRunning") + " " + Strings.Get("Problem.MmdRunning.Do"), entry.Text));
        }

        [Fact]
        public void Trouble_with_the_log_file_or_the_panel_never_stops_the_work()
        {
            ActivityLog log = Log();
            log.FileSink = line => throw new System.IO.IOException("the disk is full");
            log.Added += entry => throw new InvalidOperationException("the window has closed");

            log.Say("still recorded");
            log.Say(Problem.Error(ProblemCode.DiskFull, @"C:\Projects\dance.pmm"));

            Assert.Equal(2, log.Entries().Count);
        }

        [Fact]
        public void Nothing_and_nobody_are_not_recorded()
        {
            ActivityLog log = Log();
            log.Say((string)null);
            log.Say("");
            log.Say((Problem)null);

            Assert.Empty(log.Entries());
        }

        [Fact]
        public void Only_the_newest_entries_are_kept_for_the_panel_but_the_file_gets_everything()
        {
            ActivityLog log = Log();
            int written = 0;
            log.FileSink = line => written++;

            for (int i = 0; i < ActivityLog.MaxEntries + 50; i++) log.Say("entry " + i);

            List<LogEntry> entries = log.Entries();
            Assert.Equal(ActivityLog.MaxEntries, entries.Count);
            Assert.Equal("entry 50", entries[0].Text);
            Assert.Equal("entry " + (ActivityLog.MaxEntries + 49), entries[entries.Count - 1].Text);
            Assert.Equal(ActivityLog.MaxEntries + 50, written);
        }

        [Fact]
        public void The_log_can_be_copied_plain_or_with_the_detail_a_bug_report_needs()
        {
            ActivityLog log = Log();
            log.Say("Saved dance.pmm.", "12 slots, 3 ms");

            Assert.Equal("15:30:12  Saved dance.pmm." + Environment.NewLine, log.AsText(false));
            Assert.Equal("2026-12-27 15:30:12 [Info] Saved dance.pmm. | 12 slots, 3 ms" + Environment.NewLine, log.AsText(true));
        }

        [Fact]
        public void The_log_can_be_cleared()
        {
            ActivityLog log = Log();
            log.Say("one");
            log.Clear();

            Assert.Empty(log.Entries());
            Assert.Equal("", log.AsText(true));
        }

        [Fact]
        public void Background_work_can_all_write_to_the_log_at_once()
        {
            ActivityLog log = Log();
            int told = 0;
            log.Added += entry => System.Threading.Interlocked.Increment(ref told);

            Parallel.For(0, 8, worker =>
            {
                for (int i = 0; i < 200; i++)
                {
                    log.Say("worker " + worker + " step " + i);
                    if (i % 50 == 0) log.Entries(); // the panel reading while others write
                }
            });

            Assert.Equal(1600, log.Entries().Count);
            Assert.Equal(1600, told);
            Assert.Equal(1600, log.Entries().Select(e => e.Text).Distinct().Count());
        }
    }
}
