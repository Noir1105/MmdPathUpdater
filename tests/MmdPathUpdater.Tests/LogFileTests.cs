using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using MmdPathUpdater.IO;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The log file on the real disk, inside a throw-away folder in the Windows
    /// temporary folder. What matters: nothing is lost, the file never grows without
    /// end, and keeping it can never stop the program.
    /// </summary>
    public sealed class LogFileTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "MmdPathUpdaterTests-log-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            }
            catch (IOException)
            {
                // a throw-away folder that could not be thrown away is no reason to fail a test
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private string Log => Path.Combine(_folder, LogFile.FileName);

        private string Older => Path.Combine(_folder, LogFile.OlderName);

        /// <summary>Reads the file the way an editor would while the program still has it open.</summary>
        private static string[] Lines(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        [Fact]
        public void Nothing_is_written_until_there_is_something_to_say()
        {
            using (var log = new LogFile(_folder))
            {
                Assert.Equal(Log, log.Location);
                Assert.False(Directory.Exists(_folder));

                log.Write(null);
                Assert.False(File.Exists(Log));
            }
        }

        [Fact]
        public void Each_line_is_on_disk_at_once_and_can_be_read_while_the_program_runs()
        {
            using (var log = new LogFile(_folder))
            {
                log.Write("first");
                Assert.Equal(new[] { "first" }, Lines(Log));                    // not waiting in memory: a crash now loses nothing

                log.Write("模型 ミク.pmx");
                Assert.Equal(new[] { "first", "模型 ミク.pmx" }, Lines(Log));
            }

            // Marked so that any editor shows Chinese and Japanese names correctly.
            byte[] start = File.ReadAllBytes(Log).Take(3).ToArray();
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, start);
        }

        [Fact]
        public void The_next_run_adds_to_the_same_file()
        {
            using (var monday = new LogFile(_folder)) monday.Write("monday");
            using (var tuesday = new LogFile(_folder)) tuesday.Write("tuesday");

            Assert.Equal(new[] { "monday", "tuesday" }, Lines(Log));
            Assert.False(File.Exists(Older));
        }

        [Fact]
        public void A_file_that_has_grown_too_large_is_set_aside_once_and_a_new_one_started()
        {
            string longLine = new string('x', 300);

            using (var first = new LogFile(_folder, limitBytes: 200))
            {
                first.Write("run 1 " + longLine);
                first.Write("run 1 again");                                     // a run is never split over two files
            }

            Assert.False(File.Exists(Older));

            using (var second = new LogFile(_folder, limitBytes: 200)) second.Write("run 2 " + longLine);

            Assert.Equal(new[] { "run 1 " + longLine, "run 1 again" }, Lines(Older));
            Assert.Equal(new[] { "run 2 " + longLine }, Lines(Log));

            // Only one older file is kept, so the two together stay small.
            using (var third = new LogFile(_folder, limitBytes: 200)) third.Write("run 3");

            Assert.Equal(new[] { "run 2 " + longLine }, Lines(Older));
            Assert.Equal(new[] { "run 3" }, Lines(Log));
            Assert.Equal(2, Directory.GetFiles(_folder).Length);
        }

        [Fact]
        public void A_small_file_is_left_alone()
        {
            using (var first = new LogFile(_folder, limitBytes: 5000)) first.Write("short");
            using (var second = new LogFile(_folder, limitBytes: 5000)) second.Write("also short");

            Assert.False(File.Exists(Older));
            Assert.Equal(2, Lines(Log).Length);
        }

        [Fact]
        public void A_folder_that_cannot_be_used_is_given_up_on_quietly()
        {
            // A file stands where the folder should be.
            Directory.CreateDirectory(_folder);
            string inTheWay = Path.Combine(_folder, "in-the-way");
            File.WriteAllText(inTheWay, "not a folder");

            using (var log = new LogFile(Path.Combine(inTheWay, "logs")))
            {
                log.Write("one");
                log.Write("two");
                Assert.EndsWith(LogFile.FileName, log.Location);
            }

            Assert.Equal("not a folder", File.ReadAllText(inTheWay));

            // A name Windows does not accept at all, and no folder at all.
            using (var log = new LogFile("in<valid>|name"))
            {
                log.Write("one");
                Assert.EndsWith(LogFile.FileName, log.Location);
            }

            using (var log = new LogFile(null))
            {
                log.Write("one");
                Assert.Equal(LogFile.FileName, log.Location);
            }

            Assert.False(File.Exists(LogFile.FileName), "The log was written into the folder the tests run in.");
        }

        [Fact]
        public void A_file_that_cannot_be_opened_does_not_stop_anything()
        {
            Directory.CreateDirectory(_folder);
            using (new FileStream(Log, FileMode.Create, FileAccess.Write, FileShare.None))      // another program holds it
            using (var log = new LogFile(_folder))
            {
                log.Write("one");
                log.Write("two");
            }

            Assert.Empty(File.ReadAllBytes(Log));
        }

        [Fact]
        public void After_closing_nothing_more_is_written()
        {
            var log = new LogFile(_folder);
            log.Write("before");
            log.Dispose();
            log.Write("after");
            log.Dispose();                                                      // twice does no harm

            Assert.Equal(new[] { "before" }, Lines(Log));
        }

        [Fact]
        public void Lines_from_several_threads_all_arrive_whole()
        {
            const int Writers = 6, Each = 150;

            using (var log = new LogFile(_folder))
            {
                Thread[] threads = Enumerable.Range(0, Writers).Select(writer => new Thread(() =>
                {
                    for (int i = 0; i < Each; i++) log.Write("writer " + writer + " line " + i + " end");
                })).ToArray();

                foreach (Thread thread in threads) thread.Start();
                foreach (Thread thread in threads) thread.Join();
            }

            string[] lines = Lines(Log);
            Assert.Equal(Writers * Each, lines.Length);
            Assert.All(lines, line => Assert.Matches(@"^writer \d line \d+ end$", line));
            Assert.Equal(Writers * Each, lines.Distinct().Count());
        }
    }
}
