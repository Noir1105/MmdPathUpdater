using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using List = MmdPathUpdater.Tests.Mocks.CreditListBuilder;

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// Opens every dialog of the program in every state it can be in, in each language, and
    /// checks that nothing in it is cut off and that it fits on a small screen.
    ///
    /// With MMDPATHUPDATER_SHOTS set to a folder it also leaves a picture of each there, under
    /// "dialogs", with a page (index.html) per language that shows them all with when they appear.
    /// Everything in the pictures is made up. Windows' own "choose a file" and "choose a folder"
    /// dialogs are not among them: they belong to Windows.
    /// </summary>
    public class DialogGalleryTests : IDisposable
    {
        private const string LongFolder =
            @"E:\MMD\Assets\2026\Downloads\Models and accessories from several authors\初音ミク\Winter collection 2026\Version 2.10 (fixed)\Stage and props";

        private readonly StringBuilder _page = new StringBuilder();
        private string _language;
        private int _number;

        public DialogGalleryTests()
        {
            Strings.Use(Strings.English);
        }

        public void Dispose() => Strings.Use(Strings.English);

        [Theory]
        [InlineData(Strings.English, "en")]
        [InlineData(Strings.TraditionalChinese, "zh-TW")]
        [InlineData(Strings.Japanese, "ja")]
        public void Every_dialog_shows_everything_it_has_to_say(string language, string name)
        {
            Strings.Use(language);
            _language = name;
            Windows.Run(() =>
            {
                Messages();
                Questions();
                Confirmations();
                Candidates();
                Previews();
                Summaries();
                Results();
                RuleDialogs();
                Credits();
                CleanUps();
                Recoveries();
                Closing();
                BackupMenu();
            });
            SavePage();
            Assert.True(_number > 80, "Only " + _number + " dialogs were shown.");
        }

        // ---- Messages with one button ----------------------------------------------------

        private void Messages()
        {
            Chapter("Messages");
            Tell("Dialog.NoProjects", "Added a folder or files without any project");
            Tell("Dialog.NoCredits", "Added a folder or files without any .mcmp file");
            Tell("Search.NoFolders", "Pressed Search my asset folders before adding any in Settings");
            Tell("RuleEdit.Duplicate", "Added a folder rule that is there already");
            Tell("Settings.Mmd.NotFound", "Find automatically found no MMD");
            Tell("Settings.Mmd.NotThere", "Chose a folder without MikuMikuDance.exe", Severity.Warning);
            Tell("Settings.Backups.NoProjects", "Open backup folder, with no project in the list");
            Tell("Settings.Backups.None", "Open backup folder, before the first backup");
            Tell("Settings.Undo.Nothing", "Undo last update, with nothing to undo");
            Tell("Cleanup.NoProjects", "Clean up backups, with no project in the list");
            Tell("Cleanup.Nothing", "Clean up backups, with nothing left to delete");
            Tell("Cleanup.NotesUnreadable", "Clean up backups, while the record of the last update can't be read", Severity.Warning);
            Tell(Strings.Get("Log.Cleanup.Failed", 1), "One backup could not be deleted", Severity.Warning);
            Tell(Strings.Get("Log.Cleanup.Failed", 12), "Several backups could not be deleted", Severity.Warning);
            Tell("Credits.NoList", "Chose a folder without a database of MMD Credit Manager", Severity.Warning);
            Tell("Credits.CannotRead", "The database could not be read", Severity.Warning);
            Tell("Credits.Nothing", "Update database now, with nothing to update");
            Tell(Strings.Get("Credits.Nothing") + Environment.NewLine + Strings.Get("Credits.NotFound", 3),
                "The same, while some folders can't be found");
            Tell(Strings.Get("Credits.Nothing") + Environment.NewLine + Strings.Get("Credits.NotChecked", 2),
                "The same, while some folders are on network locations");
            Tell("About.UpToDate", "Check for updates: this is the newest version");
            Tell("About.CheckFailed", "Check for updates: no connection", Severity.Warning);
            Tell(Strings.Get("Dialog.NetworkPlaces", DialogBase.ListHere), "A folder on a network location was added", list: new[] { @"\\NAS\MMD\Effects" });
            Tell(Strings.Get("Dialog.NetworkPlaces", DialogBase.ListHere), "12 network locations saved by an earlier version", list: Many(12, i => @"\\server-" + i + @"\MMD"));
            Tell(Strings.Get("Common.OpenYourself", LongFolder), "Windows could not open a folder or a web page");

            Chapter("Messages after choosing a file with Locate");
            Tell(ResultList.Sentence(Problem.Error(ProblemCode.NewFileMissing, LongFolder)), "The chosen file is gone", Severity.Error);
            Tell(ResultList.Sentence(Problem.Error(ProblemCode.NetworkPlace, LongFolder)), "The chosen file is on a network location", Severity.Error);
            Tell(ResultList.Sentence(Problem.Error(ProblemCode.PathTooLong, LongFolder)), "The location is too long for MMD", Severity.Error);
            Tell(ResultList.Sentence(Problem.Error(ProblemCode.UnsupportedCharacters, LongFolder, null, "한")), "The location has characters MMD can't read", Severity.Error);
        }

        // ---- Questions with Yes and No ---------------------------------------------------

        private void Questions()
        {
            Chapter("Questions");
            Ask(Strings.Get("Dialog.AutoBackups", 1), "A folder also holds one automatic backup made by MMBackup");
            Ask(Strings.Get("Dialog.AutoBackups", 48), "A folder also holds many automatic backups made by MMBackup");
            Ask(Strings.Get("Dialog.RememberFolder", @"E:\MMD\Effects"), "After searching another folder");
            Ask(Strings.Get("Dialog.RememberFolder", LongFolder), "The same, with a very long location");
            Ask(Strings.Get("Session.Restore"), "The program closed unexpectedly last time");
            Problem running = Problem.Warning(ProblemCode.MmdRunning, "");
            Ask(Strings.Get("Recovery.MmdRunning", Strings.Say(running) + " " + Strings.WhatToDo(running)), "Finish updating, while MMD is running");
            Ask(Strings.Get("Recovery.MmdRunning", Strings.Get("Credits.Running")), "Finish updating, while MMD Credit Manager is open");
            Ask(Strings.Get("Recovery.Overwrite", DialogBase.ListHere), "Undo, but one file was changed since", new[] { "dance.pmm" }, careful: true);
            Ask(Strings.Get("Recovery.Overwrite", DialogBase.ListHere), "Undo, but 20 files were changed since", Many(20, i => "scene" + i + ".pmm"), careful: true);
            Ask(Strings.Get("About.NewVersion", "1.0.0"), "Check for updates: there is a newer version");
        }

        // ---- "Are you sure?" -------------------------------------------------------------

        private void Confirmations()
        {
            string gap = Environment.NewLine + Environment.NewLine;
            Chapter("Confirmations");
            Confirm("Confirm.RemoveProject", "dance.pmm" + gap + Strings.Get("Confirm.RemoveProject.Text"), "Remove one project that has fixes");
            Confirm("Confirm.RemoveProject", Strings.Get("Confirm.RemoveProject.Many", 25) + gap + Strings.Get("Confirm.RemoveProject.Text"), "Remove several projects");
            Confirm("Confirm.DeleteRule", @"C:\Old\Effects" + Environment.NewLine + "\u2192  " + @"E:\MMD\Effects" + gap + Strings.Get("Confirm.DeleteRule.Text"), "Delete a folder rule");
            Confirm("Confirm.DeleteRule", LongFolder + Environment.NewLine + "\u2192  " + LongFolder.Replace("2026", "2027") + gap + Strings.Get("Confirm.DeleteRule.Text"), "The same, with very long locations");
            string undo = Strings.Get("Confirm.Undo.Text", "2026-12-28 19:30:05", DialogBase.ListHere);
            Confirm("Confirm.Undo", undo, "Undo last update", new[] { "dance.pmm", "dance.emm" });
            Confirm("Confirm.Undo", undo, "Undo an update of 40 files", Many(40, i => "scene" + i + ".pmm"));
        }

        // ---- Several files with the same name --------------------------------------------

        private void Candidates()
        {
            Chapter("Several files have the same name");
            Choose(PathKind.Effect, @"C:\Old\Shaders\full.fx", "Three files, one of them the closest match",
                @"E:\MMD\Effects\Shaders\full.fx", @"E:\MMD\Effects\ray\full.fx", @"E:\Backup\full.fx");
            Choose(PathKind.Effect, @"C:\Old\full.fx", "Two files that match equally well", @"E:\A\full.fx", @"E:\B\full.fx");
            Choose(PathKind.Model, LongFolder.Replace("E:", "C:") + @"\stage.pmx", "Thirty files with very long locations",
                Enumerable.Range(1, 30).Select(i => LongFolder + @"\Copy " + i + @"\stage.pmx").ToArray());
            Choose(PathKind.Folder, @"C:\Old\Models\Miku", "Folders, for a .mcmp file", @"E:\MMD\Models\Miku", @"E:\Backup\Miku");
        }

        private void Choose(PathKind kind, string old, string when, params string[] found)
        {
            var row = new PathRow("1", old, kind, false) { Status = RowStatus.NeedsChoice, Candidates = found };
            Picture(new CandidatesDialog(row), when);
        }

        // ---- Preview ---------------------------------------------------------------------

        private void Previews()
        {
            Chapter("Preview");
            List<PreviewProject> dance = Preview.Build(Dance());
            Picture(new PreviewDialog(dance, new FakePrompts()), "One line per file");
            Picture(new PreviewDialog(dance, new FakePrompts()), "One line per place", d => Windows.Press(d.PerPlace));
            Picture(new PreviewDialog(Preview.Build(Many(40)), new FakePrompts()), "40 projects");
            Picture(new PreviewDialog(new List<PreviewProject>(), new FakePrompts()), "Nothing to show");
        }

        // ---- The summary before an update ------------------------------------------------

        private void Summaries()
        {
            Chapter("Apply fixes: the summary");
            List<PreviewProject> dance = Preview.Build(Dance());
            var folder = new List<string> { @"C:\MMD\Projects\_MmdPathUpdater_backup" };
            Picture(new ApplyDialog(dance, folder, false), "Two files");
            Picture(new ApplyDialog(dance, folder, true), "MMD is running");
            Picture(new ApplyDialog(dance, folder, false, true), "MMD Credit Manager is open");
            Picture(new ApplyDialog(dance, folder, true, true), "Both are open");

            List<PreviewProject> many = Preview.Build(Many(40));
            Picture(new ApplyDialog(many, many.Select(p => SafeWriter.BackupRootFor(p.Project.FilePath)).ToList(), true, true),
                "40 projects in 40 folders, both programs open");
        }

        // ---- The results -----------------------------------------------------------------

        private void Results()
        {
            Chapter("Apply fixes: the results");
            Show(ResultList.ForApply(Report(0, Saved("dance.pmm"), Saved("dance.emm")), Log()), "Everything went well");
            Show(ResultList.ForApply(Report(3, Saved("dance.pmm"), Saved("dance.emm")), Log()), "Some files are still missing");
            Show(ResultList.ForApply(Report(1, Saved("dance.pmm"), Failed("stage.pmm", ApplyOutcome.NotChanged, ProblemCode.FileInUse)), Log()),
                "One project is in use");

            Show(ResultList.ForApply(Report(0,
                    Failed("a.pmm", ApplyOutcome.NotChanged, ProblemCode.FileInUse),
                    Failed("b.pmm", ApplyOutcome.NotChanged, ProblemCode.NotAllowed),
                    Failed("c.pmm", ApplyOutcome.NotChanged, ProblemCode.DiskFull),
                    Failed("d.pmm", ApplyOutcome.NotChanged, ProblemCode.BackupFailed),
                    Failed("e.pmm", ApplyOutcome.NotChanged, ProblemCode.ChangedOutside)), Log()),
                "What can stop a file from being saved (1)");
            Show(ResultList.ForApply(Report(0,
                    Failed("f.pmm", ApplyOutcome.NotChanged, ProblemCode.SaveFailed),
                    Failed("g.pmm", ApplyOutcome.PutBack, ProblemCode.SaveCheckFailed),
                    Failed("h.pmm", ApplyOutcome.NeedsHelp, ProblemCode.PutBackFailed, @"C:\MMD\Projects\_MmdPathUpdater_backup\2026-12-28 19.30.05\h.pmm"),
                    Failed("i.pmm", ApplyOutcome.NeedsHelp, ProblemCode.NotChecked, @"C:\MMD\Projects\_MmdPathUpdater_backup\2026-12-28 19.30.05\i.pmm")),
                    Log()),
                "What can stop a file from being saved (2)");

            ApplyReport stopped = Report(0, Failed("dance.pmm", ApplyOutcome.NotChanged, ProblemCode.InternalCheck), new ApplyItem(@"C:\MMD\Projects\dance.emm", 7));
            stopped.Result.StoppedBeforeSaving = true;
            Show(ResultList.ForApply(stopped, Log()), "A problem was found before anything was saved");

            ApplyItem commented = Saved("dance.emm");
            commented.Problems.Add(Problem.Warning(ProblemCode.CommentCharacters, @"E:\MMD\Effects #2\full.fx"));
            ApplyReport warned = Report(0, Saved("dance.pmm"), commented);
            warned.Warnings.Add(Problem.Warning(ProblemCode.UnknownModelInEffects, @"C:\MMD\Projects\dance.emm"));
            Show(ResultList.ForApply(warned, Log()), "Saved, with warnings about effects");

            ApplyReport credits = Report(0, Saved("dance.pmm"), Saved("dance.emm"));
            credits.Credits.Add(new CreditResult { File = List.File, IsDatabase = true, Item = Saved("DataBase.xml"), Changed = 3, Removed = 3 });
            credits.Credits.Add(new CreditResult { File = @"C:\MMD\Projects\dance.mcmp", Item = Saved("dance.mcmp"), Changed = 4 });
            Show(ResultList.ForApply(credits, Log()), "The files of MMD Credit Manager were updated too");

            ApplyReport trouble = Report(0, Saved("dance.pmm"));
            trouble.Credits.Add(new CreditResult { File = List.File, IsDatabase = true, Item = Failed("DataBase.xml", ApplyOutcome.NotChanged, ProblemCode.FileInUse) });
            trouble.Credits.Add(new CreditResult { File = @"C:\MMD\Projects\broken.mcmp", State = CreditState.CannotRead });
            trouble.Credits.Add(new CreditResult { File = @"C:\MMD\Projects\gone.mcmp", State = CreditState.NoList });
            Show(ResultList.ForApply(trouble, Log()), "The files of MMD Credit Manager could not be updated");

            ApplyReport nothing = Report(0, Saved("dance.pmm"));
            nothing.Credits.Add(new CreditResult { File = List.File, IsDatabase = true, NotFound = 2 });
            Show(ResultList.ForApply(nothing, Log()), "The database had nothing to update, and two folders can't be found");

            ApplyReport unplugged = Report(0, Saved("dance.pmm"));
            unplugged.Credits.Add(new CreditResult { File = @"C:\MMD\Projects\dance.mcmp", Item = Saved("dance.mcmp"), Changed = 4, Lost = 1, NotChecked = 2 });
            unplugged.Credits.Add(new CreditResult { File = List.File, IsDatabase = true, Lost = 3 });
            Show(ResultList.ForApply(unplugged, Log()), "A drive was disconnected during the update");

            Show(ResultList.ForApply(Report(12, Enumerable.Range(1, 40)
                    .Select(i => i % 9 == 0 ? Failed("scene" + i + ".pmm", ApplyOutcome.NotChanged, ProblemCode.FileInUse) : Saved("scene" + i + ".pmm")).ToArray()),
                    Log()), "40 projects");

            Chapter("Other results");
            ApplyReport finish = Report(0, Saved("dance.pmm"), Failed("dance.emm", ApplyOutcome.NotChanged, ProblemCode.FileInUse));
            finish.Result.Unfinished = true;
            Show(ResultList.ForFinish(finish, Log()), "Finish updating: one file is still in use");
            Show(ResultList.ForCredits(Failed("DataBase.xml", ApplyOutcome.NotChanged, ProblemCode.ChangedOutside), Log()),
                "Update database now: MMD Credit Manager is using it");
            var undone = new ApplyResult();
            undone.Items.Add(new ApplyItem(@"C:\MMD\Projects\dance.pmm", 4) { Outcome = ApplyOutcome.PutBack });
            undone.Items.Add(Failed("dance.emm", ApplyOutcome.NotChanged, ProblemCode.BackupMissing));
            Show(ResultList.ForUndo(undone, Log()), "Undo: a backup is gone");
            var server = new ApplyResult();
            server.Items.Add(new ApplyItem(@"C:\MMD\Projects\dance.pmm", 4) { Outcome = ApplyOutcome.PutBack });
            var left = new ApplyItem(@"\\NAS\MMD\Projects\stage.pmm", 4);
            left.Problems.Add(Problem.Warning(ProblemCode.NotPutBackOnServer, left.FilePath, null, @"\\NAS\MMD\Projects\_MmdPathUpdater_backup\2026-12-28 19.30.05\stage.pmm"));
            server.Items.Add(left);
            Show(ResultList.ForUndo(server, Log()), "Undo: a file is on a network location");
        }

        private void Show(ResultList results, string when) => Picture(new ResultDialog(results, new FakePrompts()), when, dialog =>
        {
            // The text of each row is all there, down to the last line.
            foreach (DataGridViewRow row in dialog.Grid.Rows)
            {
                if (row.Cells.Count < 2 || row.Height == 0) continue;
                int lines = Windows.Cell(dialog.Grid, row.Index, 1).Split('\n').Length;
                Assert.True(row.Height >= lines * dialog.Grid.Font.Height, "\"" + Windows.Cell(dialog.Grid, row.Index, 1) + "\" is cut off.");
            }
        });

        /// <summary>A log with something in it: "Copy details" is only offered when there is something to copy.</summary>
        private static ActivityLog Log()
        {
            var log = new ActivityLog();
            log.Tell("Result.Title");
            return log;
        }

        private static ApplyReport Report(int stillMissing, params ApplyItem[] items)
        {
            var report = new ApplyReport { Result = new ApplyResult(), StillMissing = stillMissing };
            report.Result.Items.AddRange(items);
            return report;
        }

        private static ApplyItem Saved(string name)
            => new ApplyItem(@"C:\MMD\Projects\" + name, 4) { Outcome = ApplyOutcome.Updated };

        private static ApplyItem Failed(string name, ApplyOutcome outcome, ProblemCode code, params object[] values)
        {
            var item = new ApplyItem(@"C:\MMD\Projects\" + name, 4) { Outcome = outcome };
            item.Problems.Add(Problem.Error(code, item.FilePath, null, values));
            return item;
        }

        // ---- Folder rules ----------------------------------------------------------------

        private void RuleDialogs()
        {
            Chapter("Folder rules");
            var offered = new[] { @"C:\Old\Effects", @"C:\Old\Models", @"C:\Old\Music" };
            Picture(new RuleDialog(Strings.Get("RuleEdit.Add"), "", "", offered), "Add a rule");
            Picture(new RuleDialog(Strings.Get("RuleEdit.Add"), @"C:\Old\Effects", "", offered), "The new folder is not filled in", d => Windows.Press(d.OK));
            Picture(new RuleDialog(Strings.Get("RuleEdit.Add"), @"C:\Old\Effects", @"\\NAS\MMD\Effects", offered), "The new folder is on a network location", d => Windows.Press(d.OK));
            Picture(new RuleDialog(Strings.Get("RuleEdit.Edit"), @"C:\Old\Models", @"E:\MMD\Characters", offered), "Edit a rule");
            Picture(new RuleDialog(Strings.Get("RuleEdit.Edit"), LongFolder.Replace("E:", "C:"), LongFolder, null), "Very long locations");
        }

        // ---- MMD Credit Manager ----------------------------------------------------------

        private void Credits()
        {
            Chapter("MMD Credit Manager: Update database now");
            Picture(new CreditDialog(Plan(Entries(3))), "Three items have moved");
            Picture(new CreditDialog(Plan(Entries(3)), CreditMode.Tidy), "The same, with Remove old entries chosen in Settings");
            Picture(new CreditDialog(Plan(Entries(1))), "One item has moved");
            CreditPlan open = Plan(Entries(3).Add(@"C:\Gone\Hat", "Hat", "作者E", "im00004", "Accessory"));
            open.ManagerRunning = true;
            Assert.Equal(1, open.NotFound);
            Picture(new CreditDialog(open), "MMD Credit Manager is open, and one folder can't be found");
            Picture(new CreditDialog(Plan(Entries(60))), "60 items have moved");
        }

        private static CreditListBuilder Entries(int count)
        {
            var list = new CreditListBuilder();
            for (int i = 1; i <= count; i++) list.Add(@"C:\Old\Model" + i, "Model " + i, "作者" + i, "td0000" + i);
            return list;
        }

        private static CreditPlan Plan(CreditListBuilder list)
        {
            var disk = new FakeFileOps();
            disk.AddFile(List.File, list.Build()).AddFile(List.Exe);
            for (int i = 1; i <= 60; i++) disk.AddFile(@"E:\MMD\Model" + i + @"\model.pmx");
            var rules = new[] { new MappingRule(@"C:\Old", @"E:\MMD", false, RuleSource.You) };
            CreditPlan plan = CreditPlan.Make(disk, List.Folder, new KeyValuePair<string, string>[0], rules);
            Assert.Equal(CreditState.Ready, plan.State);
            return plan;
        }

        // ---- Clean up backups ------------------------------------------------------------

        private void CleanUps()
        {
            Chapter("Clean up backups");
            Picture(new CleanupDialog(Backups(3)), "Three backups");
            Picture(new CleanupDialog(Backups(3)), "The second choice", d => Windows.Press(d.All));
            Picture(new CleanupDialog(Backups(1)), "Only the newest backup is left: nothing older");
        }

        private static BackupCleanup Backups(int count)
        {
            FakeFileOps disk = DanceStory.Disk();
            for (int i = 1; i <= count; i++)
                disk.AddFile(@"C:\MMD\Projects\_MmdPathUpdater_backup\2026-12-0" + i + @" 10.00.00\dance.pmm", new byte[7 * 1048576]);
            return BackupCleanup.Make(disk, new[] { DanceStory.Pmm }, new string[0]);
        }

        // ---- After an interruption -------------------------------------------------------

        private void Recoveries()
        {
            Chapter("The last update was interrupted");
            Picture(new RecoveryDialog(new List<JournalStatus>
            {
                State("dance.pmm", FileState.Updated), State("dance.emm", FileState.Original), State("stage.pmm", FileState.Unexpected)
            }), "Three files, each in another state");
            JournalStatus server = State("stage.pmm", FileState.Unexpected);
            server.Entry.File = @"\\NAS\MMD\Projects\stage.pmm";
            Picture(new RecoveryDialog(new List<JournalStatus> { State("dance.pmm", FileState.Updated), server }), "One file is on a network location");
            Picture(new RecoveryDialog(Enumerable.Range(1, 40)
                .Select(i => State("scene" + i + ".pmm", i % 2 == 0 ? FileState.Updated : FileState.Original)).ToList()), "40 files");
        }

        private static JournalStatus State(string name, FileState state)
            => new JournalStatus { Entry = new JournalEntry { File = @"C:\MMD\Projects\" + name }, State = state, Exists = true, BackupUsable = true };

        // ---- When the program has to close -----------------------------------------------

        private void Closing()
        {
            Chapter("The program has to close");
            const string log = @"C:\Users\***\AppData\Roaming\MmdPathUpdater\log.txt";
            string end = Environment.NewLine + Environment.NewLine + Strings.Get("Common.WhatToDo", Strings.Get("Problem.Unexpected.Do"));
            string noted = Environment.NewLine + Environment.NewLine + Strings.Get("Crash.Noted", log);
            Picture(new CrashDialog(Strings.Get("Problem.Unexpected") + end + noted, "details", d => true), "Something unexpected happened");
            Picture(new CrashDialog(Strings.Get("Problem.Unexpected") + end + noted, "details", d => true), "After Copy details", d => Windows.Press(d.CopyDetails));
            Picture(new CrashDialog(Strings.Get("Crash.WhileUpdating") + end + noted, "details", d => true), "The same, during an update");
            Picture(new CrashDialog(Strings.Get("Problem.Unexpected") + end, "", null), "The log could not be written");
        }

        // ---- The menu of backup folders --------------------------------------------------

        private void BackupMenu()
        {
            Chapter("Open backup folder: the menu");
            using (ContextMenuStrip menu = WindowsPrompts.MenuOf(new[] { @"C:\MMD\Projects", @"C:\MMD\Projects\Live", @"C:\MMD\Rock & Roll" }, i => { }))
            {
                menu.PerformLayout();
                menu.Size = menu.PreferredSize;
                Save(menu, "Projects in several folders");
            }
        }

        // ---- Projects to show ------------------------------------------------------------

        private static RelocationSession Dance()
        {
            var session = new RelocationSession(DanceStory.Disk(), Encoding.GetEncoding(932));
            session.AddProject(DanceStory.Pmm);
            session.AddProject(DanceStory.Emm);
            session.Search(new[] { @"E:\MMD" });
            return session;
        }

        /// <summary>Projects that all have the same name, each in a folder of its own.</summary>
        private static RelocationSession Many(int count)
        {
            var disk = new FakeFileOps();
            var session = new RelocationSession(disk, Encoding.GetEncoding(932));
            for (int i = 1; i <= count; i++)
            {
                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Name = "Model", Path = @"C:\Old\model" + i + ".pmx" });
                string file = @"C:\MMD\Projects\Scene" + i + @"\scene.pmm";
                disk.AddFile(file, pmm.Build());
                disk.AddFile(@"E:\MMD\Models\model" + i + ".pmx");
                session.AddProject(file);
            }

            session.Search(new[] { @"E:\MMD" });
            return session;
        }

        private static string[] Many(int count, Func<int, string> name) => Enumerable.Range(1, count).Select(name).ToArray();

        // ---- Showing, checking and picturing one dialog ----------------------------------

        private void Tell(string keyOrText, string when, Severity level = Severity.Info, string[] list = null)
        {
            string text = Strings.Table(Strings.English).ContainsKey(keyOrText) ? Strings.Get(keyOrText) : keyOrText;
            Picture(new MessageDialog(text, level, yesNo: false, list: list), when, d => Assert.Equal(list, d.List?.Lines));
        }

        private void Ask(string text, string when, string[] list = null, bool careful = false)
            => Picture(new MessageDialog(text, Severity.Info, yesNo: true, list: list, careful: careful), when, d =>
            {
                Assert.Same(careful ? d.No : d.Yes, d.AcceptButton);
                Assert.Same(d.AcceptButton, d.ActiveControl);                      // Enter presses the one the user is on
                Assert.Equal(list, d.List?.Lines);
            });

        private void Confirm(string question, string text, string when, string[] list = null)
            => Picture(new ConfirmDialog(Strings.Get(question + ".Title"), text, Strings.Get(question + ".Go"), list), when, d => Assert.Equal(list, d.List?.Lines));

        private void Picture<T>(T dialog, string when, Action<T> first = null) where T : DialogBase
        {
            using (dialog)
            {
                Windows.Show(dialog);
                first?.Invoke(dialog);
                Application.DoEvents();

                Assert.True(dialog.Width <= Ui.Px(1100) && dialog.Height <= Ui.Px(720),
                    when + ": the dialog is " + dialog.Width + " x " + dialog.Height + ", too large for a small screen.");
                Fits(dialog, when);
                Save(dialog, when);
                dialog.Close();
                Application.DoEvents();
            }
        }

        /// <summary>Everything lies inside what holds it, and no words are cut off.</summary>
        private static void Fits(Control holder, string when)
        {
            foreach (Control control in holder.Controls)
            {
                if (!control.Visible || control is ScrollBar) continue;
                if (!(holder is ListControl) && !(holder is DataGridView))
                    Assert.True(control.Right <= holder.ClientSize.Width + 1 && control.Bottom <= holder.ClientSize.Height + 1,
                        when + ": \"" + control.Text + "\" sticks out of its place.");

                if (control is Label label && !label.AutoEllipsis && label.Text.Length > 0)
                {
                    Size needed = label.GetPreferredSize(new Size(label.Width, 0));
                    Assert.True(needed.Height <= label.Height + 1, when + ": \"" + label.Text + "\" is cut off.");
                }

                if (control is ButtonBase button)
                {
                    int words = TextRenderer.MeasureText(button.Text, button.Font).Width + (button.Image == null ? 0 : button.Image.Width);
                    Assert.True(button.Width >= words, when + ": the button \"" + button.Text + "\" is too narrow.");
                }

                Fits(control, when);
            }
        }

        private void Save(Control window, string when)
        {
            _number++;
            string name = _number.ToString("00");
            Windows.Shot(window, Path.Combine("dialogs", _language, name));
            _page.Append("<figure><figcaption><b>").Append(name).Append("</b> ").Append(WebUtility.HtmlEncode(when))
                 .Append("</figcaption><img src=\"").Append(name).Append(".png\" alt=\"").Append(WebUtility.HtmlEncode(when)).Append("\"></figure>\n");
        }

        private void Chapter(string title) => _page.Append("<h2>").Append(WebUtility.HtmlEncode(title)).Append("</h2>\n");

        /// <summary>The page that shows all pictures of one language.</summary>
        private void SavePage()
        {
            string folder = Environment.GetEnvironmentVariable("MMDPATHUPDATER_SHOTS");
            if (string.IsNullOrWhiteSpace(folder)) return;

            string head = "<!DOCTYPE html><html lang=\"" + _language + "\"><head><meta charset=\"utf-8\"><title>MMD Path Updater " + AppInfo.Version
                + ": dialogs</title><style>body{font:15px 'Segoe UI','Microsoft JhengHei UI',sans-serif;margin:24px;background:#dfe3e8;color:#222}"
                + "figure{display:inline-block;vertical-align:top;margin:0 20px 28px 0}figcaption{margin-bottom:6px}img{max-width:100%;box-shadow:0 2px 8px #0005}"
                + "h2{margin:28px 0 14px;border-bottom:1px solid #aab}</style></head><body>\n<h1>MMD Path Updater " + AppInfo.Version + ": dialogs</h1>\n"
                + "<p><a href=\"../zh-TW/index.html\">繁體中文</a> | <a href=\"../en/index.html\">English</a> | <a href=\"../ja/index.html\">日本語</a></p>\n";
            File.WriteAllText(Path.Combine(folder, "dialogs", _language, "index.html"), head + _page + "</body></html>\n", new UTF8Encoding(false));
        }
    }
}
