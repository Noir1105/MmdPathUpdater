using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using static MmdPathUpdater.Tests.Mocks.Made;

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// What a downloaded folder or a slow drive must not be able to do to the windows, and what
    /// the user is asked and told when backups are concerned.
    /// </summary>
    public class BackupSafetyWindowTests : IDisposable
    {
        private const string One = @"C:\Mine\one.pmm";
        private const string Two = @"C:\Mine\two.pmm";
        private const string Backups = @"C:\Mine\_MmdPathUpdater_backup";

        public void Dispose() => Strings.Use(Strings.English);

        private static FakeFileOps Disk() => new FakeFileOps().AddFile(One, Pmm(@"C:\Old\a.pmx")).AddFile(Two, Pmm(@"C:\Old\a.pmx")).AddFile(@"E:\New\a.pmx");

        private static Workspace Ready(FakeFileOps disk)
        {
            Workspace work = Start.Workspace(disk);
            work.Add(new[] { One, Two });
            work.AddRule(@"C:\Old", @"E:\New");
            return work;
        }

        private sealed class PowerCut : Exception
        {
        }

        // ---- Programs in downloaded folders --------------------------------------------------

        [Fact]
        public void Windows_file_window_is_started_from_the_Windows_folder_and_nowhere_else()
        {
            Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.Windows), Path.GetDirectoryName(WindowsPrompts.Explorer), ignoreCase: true);
            Assert.True(File.Exists(WindowsPrompts.Explorer));
        }

        [Fact]
        public void Choosing_files_does_not_change_the_current_folder()
        {
            Windows.Run(() =>
            {
                using (OpenFileDialog dialog = WindowsPrompts.NewFileDialog()) Assert.True(dialog.RestoreDirectory);
            });
        }

        // ---- Very long locations -------------------------------------------------------------

        [Fact]
        public void A_very_long_folder_does_not_freeze_the_lists()
        {
            string old = @"C:\" + new string('a', 10000) + @"\x.fx";
            byte[] emm = new EmmBuilder().Section("Info").Line("Version", "3").Section("Object").Line("Pmd1", old).Section("Effect").Line("Default", "none").Build();
            string longName = @"C:\" + new string('b', 10000) + @"\dance.emm";
            Windows.Run(() =>
            {
                Workspace work = Start.Workspace(new FakeFileOps().AddFile(@"C:\Mine\a.emm", emm));
                using (var form = new MainForm(work, new FakePrompts()))
                {
                    Windows.Show(form);
                    form.Drop(new[] { @"C:\Mine\a.emm" });
                    Windows.Settle(form);
                    Assert.Equal(old, work.Session.Rows.Single().OriginalPath);
                    Quick(form.Fix.FileGrid);
                }

                var project = new PreviewProject(longName);
                project.PerFile.Add(new PreviewLine("Effect", old, @"E:\x.fx", 1));
                using (var dialog = new PreviewDialog(new List<PreviewProject> { project }, new FakePrompts()))
                {
                    Windows.Show(dialog);
                    Quick(dialog.Grid);
                }
            });
        }

        private static void Quick(DataGridView grid)
        {
            Stopwatch watch = Stopwatch.StartNew();
            using (var picture = new Bitmap(grid.Width, grid.Height)) grid.DrawToBitmap(picture, new Rectangle(0, 0, grid.Width, grid.Height));
            Assert.True(watch.ElapsedMilliseconds < 1000, "Drawing the list took " + watch.ElapsedMilliseconds + " ms.");
        }

        [Fact]
        public void A_long_text_keeps_both_ends_and_never_half_a_character()
        {
            Assert.Null(Grids.Shorten(null));
            string fits = new string('a', 301);
            Assert.Same(fits, Grids.Shorten(fits));
            Assert.Equal(new string('a', 150) + "\u2026" + new string('b', 150), Grids.Shorten(new string('a', 5000) + new string('b', 5000)));

            const string pair = "\U00020BB7"; // one character, two units
            string cut = Grids.Shorten(new string('a', 149) + pair + new string('a', 400) + pair + new string('b', 149));
            Assert.Equal(new string('a', 149) + "\u2026" + new string('b', 149), cut);
        }

        // ---- Not on the window's own time -----------------------------------------------------

        [Fact]
        public void Projects_and_backups_are_looked_at_in_the_background_when_the_program_starts()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            disk.FailWhen = (step, path) => step == "swap" && path == Two ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => work.Apply());

            var threads = new HashSet<int>();
            disk.FailWhen = (step, path) =>
            {
                if (step == "read" && path.StartsWith(@"C:\Mine\", StringComparison.Ordinal)) lock (threads) threads.Add(Thread.CurrentThread.ManagedThreadId);
                return null;
            };
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.Equal(new[] { "ShowRecovery", "AskYesNo" }, prompts.Calls); // still in this order
                Assert.Equal(2, prompts.RecoveriesShown.Single().Count);
                Assert.NotEmpty(threads);
                Assert.DoesNotContain(Thread.CurrentThread.ManagedThreadId, threads);
            }, answers: prompts =>
            {
                prompts.Recoveries.Enqueue(RecoveryChoice.Later);
                prompts.YesNo.Enqueue(false);
            });
        }

        [Fact]
        public void Backup_folders_are_looked_for_in_the_background()
        {
            FakeFileOps disk = Disk().AddFile(Backups + @"\2026-12-01 10.00.00\one.pmm");
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                workspace.Add(new[] { One });
                form.ShowScreen(form.Settings);
                Windows.Settle(form);
                int window = Thread.CurrentThread.ManagedThreadId, here = 0, elsewhere = 0;
                disk.OnLook = path =>
                {
                    if (path != Backups) return;
                    if (Thread.CurrentThread.ManagedThreadId == window) here++;
                    else Interlocked.Increment(ref elsewhere);
                };
                Windows.Press(form.Settings.OpenBackups);
                Windows.Settle(form);
                Assert.Equal(new[] { Backups }, prompts.OpenedFolders);
                Assert.Equal(0, here);
                Assert.True(elsewhere > 0);
            });
        }

        // ---- What the user is asked and told ---------------------------------------------------

        [Fact]
        public void Undo_names_a_damaged_project_in_its_question_and_restores_it()
        {
            FakeFileOps disk = Disk();
            byte[] one = disk.Get(One);
            disk.Tamper = (step, path, bytes) => step == "swap" && path == One ? bytes.Take(50).ToArray() : bytes;
            Workspace work = Ready(disk);
            work.Apply();
            work.Close();
            disk.Tamper = null;

            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                prompts.Confirms.Enqueue(true);
                Windows.Press(form.Settings.Undo);
                Windows.Settle(form);
                Assert.Equal(new[] { "one.pmm", "two.pmm" }, prompts.LastList);
                Assert.Equal(new[] { "Confirm" }, prompts.Calls);
                Assert.Equal(one, disk.Get(One));
                Assert.Equal("The originals were restored.", form.Status.Text);
            });
        }

        [Theory]
        [InlineData("en", "The current versions will be kept in the backup folder.")]
        [InlineData("zh-TW", "目前的版本會保留在備份資料夾。")]
        [InlineData("ja", "現在のファイルは、バックアップフォルダに残します。")]
        public void Before_restoring_over_newer_work_the_user_reads_that_it_is_kept(string language, string words)
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            work.Apply();
            work.Close();
            byte[] newer = Pmm(@"C:\Old\a.pmx", @"C:\Old\b.pmx");
            disk.AddFile(One, newer);

            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                workspace.SetLanguage(language);
                form.ShowScreen(form.Settings);
                prompts.Confirms.Enqueue(true);
                prompts.YesNo.Enqueue(true);
                Windows.Press(form.Settings.Undo);
                Windows.Settle(form);
                Assert.EndsWith(words, prompts.Questions.Single());
                Assert.Contains(disk.AllFiles, f => f.StartsWith(Backups, StringComparison.Ordinal) && disk.Get(f).SequenceEqual(newer));
            });
        }

        [Fact]
        public void Try_again_is_not_offered_for_a_project_that_has_been_deleted()
        {
            FakeFileOps disk = Disk();
            Workspace work = Start.Workspace(disk);
            work.Add(new[] { One });
            work.AddRule(@"C:\Old", @"E:\New");
            disk.Tamper = (step, path, bytes) => step == "swap" && path == One ? bytes.Take(50).ToArray() : bytes;
            string backup = work.Apply().Result.Items.Single().BackupPath;
            disk.RemoveFile(One);
            disk.RemoveFile(backup);

            ResultList told = ResultList.ForUndo(work.Undo(), null);

            Assert.Contains(Strings.Get("Problem.FileMissing"), told.Lines.Single().Text);
            Assert.False(told.OfferTryAgain);
            Assert.Null(work.LastUpdate());
        }

        [Fact]
        public void Clean_up_says_why_it_deletes_nothing_when_the_notes_cannot_be_read()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            work.Apply();
            work.Close();
            disk.FailWhen = (step, path) => step == "read" && path == Start.Data + @"\last-update.json" ? FakeFileOps.InUse() : null;

            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                workspace.Add(new[] { One });
                form.ShowScreen(form.Settings);
                Windows.Press(form.Settings.CleanUp);
                Windows.Settle(form);
                Assert.Equal(new[] { Strings.Get("Cleanup.NotesUnreadable") }, prompts.Told);
                Assert.Empty(disk.Bin);
            });
        }
    }
}
