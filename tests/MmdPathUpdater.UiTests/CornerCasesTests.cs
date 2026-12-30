using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using static MmdPathUpdater.Tests.Mocks.Made;
using Item = MmdPathUpdater.Tests.Mocks.CreditProjectBuilder;
using List = MmdPathUpdater.Tests.Mocks.CreditListBuilder;

namespace MmdPathUpdater.UiTests
{
    /// <summary>The windows in less usual circumstances: long lists, lists that become shorter, numbers that have to follow.</summary>
    public class CornerCasesTests : IDisposable
    {
        public void Dispose() => Strings.Use(Strings.English);

        private static void Known(Settings settings) => settings.CreditManagerFolder = List.Folder;

        // ---- Questions with a list -------------------------------------------------------

        [Fact]
        public void Enter_answers_No_where_Yes_cannot_be_taken_back()
        {
            string[] lines = Enumerable.Range(1, 40).Select(i => "scene" + i + ".pmm").ToArray();
            Windows.Run(() =>
            {
                foreach (bool careful in new[] { true, false })
                {
                    using (var dialog = new MessageDialog("Before:\n\n" + DialogBase.ListHere + "\n\nAfter?", Severity.Info, true, lines, careful))
                    {
                        Windows.Show(dialog);
                        Assert.Same(careful ? dialog.No : dialog.Yes, dialog.AcceptButton);
                        Assert.Same(dialog.AcceptButton, dialog.ActiveControl);
                        Assert.Equal("Before:", dialog.Message.Text);
                        Assert.Equal(lines, dialog.List.Lines);
                        Assert.Equal(ScrollBars.Vertical, dialog.List.ScrollBars);
                        Assert.InRange(dialog.List.Height, 1, 10 * dialog.List.Font.Height);
                        Assert.Contains("After?", dialog.List.Parent.Controls.OfType<Label>().Select(l => l.Text));
                    }
                }
            });
        }

        // ---- Network locations (see NetworkPlaces) ----------------------------------------

        private const string Nas = @"\\nas\s\MMD";

        [Fact]
        public void A_network_location_is_refused_wherever_it_can_be_picked()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(DanceStory.Pmm, Pmm(@"C:\Old\a.pmx")).AddFile(Item.File, Items(@"C:\Old\Hall"))
                .AddFile(Nas + @"\a.pmx").AddFile(Nas + @"\b.pmm", Pmm()).AddFile(Nas + @"\c.mcmp", Items()).AddFile(Nas + @"\MikuMikuDance.exe").AddFile(Nas + @"\DataBase.xml", Entries())
                .AddFile(Nas + @"\Hall\hall.x");
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                void Refused(string place, Action action)
                {
                    prompts.Told.Clear();
                    prompts.LastList = null;
                    action();
                    Windows.Settle(form);
                    Assert.Equal(new[] { Strings.Get("Dialog.NetworkPlaces", DialogBase.ListHere) }, prompts.Told);
                    Assert.Equal(new[] { place }, prompts.LastList);
                }

                Refused(Nas + @"\b.pmm", () => form.Drop(new[] { Nas + @"\b.pmm" }));
                Refused(Nas + @"\c.mcmp", () => form.Drop(new[] { Nas + @"\c.mcmp" }));
                Refused(Nas, () => form.Drop(new[] { Nas, DanceStory.Pmm })); // the other one is added
                Assert.Single(workspace.Session.Projects);
                form.Drop(new[] { Item.File });
                Windows.Settle(form);

                prompts.Told.Clear();
                Assert.True(fix.SelectFile(@"C:\Old\a.pmx"));
                prompts.Files.Enqueue(Nas + @"\a.pmx");
                Windows.Press(fix.Locate);
                Windows.Settle(form);
                Assert.True(fix.SelectFile(@"C:\Old\Hall"));
                prompts.Folders.Enqueue(Nas + @"\Hall");
                Windows.Press(fix.Locate);
                Windows.Settle(form);
                Assert.Equal(2, prompts.Told.Count);
                Assert.All(prompts.Told, t => Assert.StartsWith(Strings.Get("Problem.NetworkPlace"), t));
                Assert.All(workspace.Rows, r => Assert.Equal(RowStatus.Missing, r.Status));

                prompts.Folders.Enqueue(Nas);
                Refused(Nas, () => Windows.Press(fix.SearchOther));
                form.ShowScreen(form.Settings);
                foreach (Button button in new[] { form.Settings.AddMmd, form.Settings.AddAsset, form.Settings.ChooseCredits })
                {
                    prompts.Folders.Enqueue(Nas);
                    Refused(Nas, () => Windows.Press(button));
                }

                Assert.Empty(workspace.Settings.MmdFolders.Concat(workspace.Settings.AssetFolders));
                Assert.False(workspace.KnowsCreditManager);
                Assert.Empty(disk.AskedServers());
            });
        }

        [Fact]
        public void What_an_earlier_version_had_saved_on_a_server_is_told_once()
        {
            FakeFileOps disk = new FakeFileOps();
            void Old(Settings settings) => settings.AssetFolders.AddRange(new[] { Nas, @"E:\MMD" });
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.Equal(new[] { Strings.Get("Dialog.NetworkPlaces", DialogBase.ListHere) }, prompts.Told);
                Assert.Equal(new[] { Nas }, prompts.LastList);
                Assert.Equal(new[] { @"E:\MMD" }, form.Settings.AssetFolders.Items.Cast<string>());
            }, setUp: Old);
            MainWindowTests.InWindow(disk, (form, prompts, workspace) => Assert.Empty(prompts.Told));
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void A_file_on_a_server_stays_Cannot_tell_without_a_question()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(DanceStory.Pmm, Pmm(@"\\stranger\s\a.pmx"));
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                MainWindowTests.AddDance(form, prompts);
                foreach (Action action in new Action[] { () => { }, form.LookAtDiskAgain, () => Windows.Press(form.Fix.Reload), () => Windows.Press(form.Fix.SearchMine) })
                {
                    action();
                    Windows.Settle(form);
                    Assert.Equal(RowStatus.Unknown, workspace.Session.Rows.Single().Status);
                }

                Assert.Equal(0, prompts.Calls.Count(c => c == "AskYesNo"));
                Assert.Empty(disk.AskedServers());
            });
        }

        [Fact]
        public void Update_database_now_leaves_folders_on_a_server_alone_and_says_so()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(List.File, Entries(@"\\nas\s\Hall", @"C:\Here\Hat")).AddFile(List.Exe).AddFile(@"C:\Here\Hat\a.x");
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                form.Tabs.SelectedIndex = 2;
                Windows.Press(form.Settings.UpdateCredits);
                Windows.Settle(form);
                Assert.Equal(new[] { Strings.Get("Credits.Nothing") + Environment.NewLine + Strings.Get("Credits.NotChecked", 1) }, prompts.Told);
                Assert.Empty(disk.AskedServers());
            }, setUp: Known);
        }

        [Fact]
        public void A_rule_to_a_server_is_refused_in_the_dialog()
        {
            Windows.Run(() =>
            {
                using (var dialog = new RuleDialog("Rule", @"C:\Old", Nas, new string[0]))
                {
                    Windows.Show(dialog);
                    Windows.Press(dialog.OK);
                    Assert.True(dialog.ProblemShown);
                    Assert.StartsWith(Strings.Get("Problem.NetworkPlace"), dialog.Problem.Text);
                    Assert.True(dialog.Visible);

                    dialog.New.Text = "";
                    Windows.Press(dialog.OK);
                    Assert.Equal(Strings.Get("RuleEdit.Invalid"), dialog.Problem.Text);
                    dialog.New.Text = @"E:\MMD";
                    dialog.Old.Text = Nas;                                    // from a server is fine
                    Assert.True(dialog.Usable);
                }
            });
        }

        /// <summary>
        /// The disk after an update of show.pmm, and of two.pmm on a server. Earlier versions opened
        /// servers and left such notes behind.
        /// </summary>
        private static FakeFileOps UpdatedWithAServer(out byte[] before, bool stopped = false, bool onlyTheServer = false)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Show, Pmm(@"C:\Old\a.pmx")).AddFile(@"C:\Nas\two.pmm", Pmm(@"C:\Old\a.pmx")).AddFile(@"E:\MMD\a.pmx");
            before = disk.Get(Show);
            Workspace work = Start.Workspace(disk);
            work.Add(onlyTheServer ? new[] { @"C:\Nas\two.pmm" } : new[] { Show, @"C:\Nas\two.pmm" });
            work.Locate(work.Session.Rows.Single(), @"E:\MMD\a.pmx");
            if (stopped)
            {
                disk.FailWhen = (step, path) => step == "swap" && path == @"C:\Nas\two.pmm" ? new PowerCut() : null;
                Assert.Throws<PowerCut>(() => work.Apply());
                disk.FailWhen = null;
            }
            else Assert.True(work.Apply().AllSaved);

            Rewrite(disk, Start.Data + (stopped ? @"\update-in-progress.json" : @"\last-update.json"), @"C:\Nas", Nas);
            disk.RemoveFile(Start.Data + @"\session.json");                    // this is not about the work in progress
            return disk;
        }

        private const string Show = @"C:\MMD\Projects\show.pmm";

        /// <summary>The results name the file on the server and its backup, and offer no "Try again", which could not do anything.</summary>
        private static void TellsWhereTheBackupIs(ResultList results, int lines)
        {
            Assert.Equal(lines, results.Lines.Count);
            ResultLine line = results.Lines.Single(l => l.FileName == "two.pmm");
            Assert.StartsWith("Not restored: this is on a network location. Backup: " + Nas + @"\_MmdPathUpdater_backup\", line.Text);
            Assert.Contains("What to do: Copy the backup over this file yourself.", line.Text);
            Assert.False(results.OfferTryAgain);
        }

        private static void PressUndo(MainForm form)
        {
            form.ShowScreen(form.Settings);
            Windows.Press(form.Settings.Undo);
            Windows.Settle(form);
        }

        [Fact]
        public void Undo_restores_the_files_on_this_PC_and_says_where_the_backup_of_the_others_is()
        {
            FakeFileOps disk = UpdatedWithAServer(out byte[] before);
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                prompts.Confirms.Enqueue(true);
                PressUndo(form);
                Assert.Equal(new[] { "Confirm", "ShowResults" }, prompts.Calls);
                Assert.Equal(new[] { "show.pmm" }, prompts.LastList);          // what will really go back
                Assert.Equal(before, disk.Get(Show));
                TellsWhereTheBackupIs(prompts.Results.Single(), 2);
                Assert.Null(workspace.LastUpdate());
                Assert.Empty(disk.AskedServers());
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Undo_asks_about_a_project_changed_since_also_when_another_is_on_a_server(bool anyway)
        {
            FakeFileOps disk = UpdatedWithAServer(out byte[] before);
            byte[] saved = Pmm(@"E:\MMD\a.pmx", @"E:\MMD\b.pmx");
            disk.AddFile(Show, saved);                                         // saved in MMD since
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                prompts.Confirms.Enqueue(true);
                prompts.YesNo.Enqueue(anyway);
                PressUndo(form);
                Assert.Equal(new[] { "Confirm", "AskYesNo", "ShowResults" }, prompts.Calls);
                Assert.Equal(new[] { "show.pmm" }, prompts.LastList);
                Assert.True(prompts.LastWasCareful);
                Assert.Equal(anyway ? before : saved, disk.Get(Show));
                TellsWhereTheBackupIs(prompts.Results.Single(), anyway ? 2 : 1); // the user knows about show.pmm: it was a No
                Assert.Equal(anyway, workspace.LastUpdate() == null);          // after a No it can still be undone
                Assert.Empty(disk.AskedServers());
            });
        }

        [Fact]
        public void Undo_of_files_on_a_server_only_does_not_ask_as_nothing_will_change()
        {
            MainWindowTests.InWindow(UpdatedWithAServer(out _, onlyTheServer: true), (form, prompts, workspace) =>
            {
                PressUndo(form);
                Assert.Equal(new[] { "ShowResults" }, prompts.Calls);
                TellsWhereTheBackupIs(prompts.Results.Single(), 1);
            });
        }

        [Theory]
        [InlineData("en", "on a network location, not checked")]
        [InlineData("zh-TW", "位於網路位置，未檢查")]
        [InlineData("ja", "ネットワーク上の場所（未確認）")]
        public void Welcome_back_claims_nothing_about_a_file_on_a_server(string language, string words)
        {
            FakeFileOps disk = UpdatedWithAServer(out _, stopped: true);
            List<JournalStatus> states = Start.Workspace(disk).Look(ApplyJournal.Load(disk, Start.Data + @"\update-in-progress.json"));
            Windows.Run(() =>
            {
                Strings.Use(language);
                using (var dialog = new RecoveryDialog(states))
                {
                    Windows.Show(dialog);
                    DataGridViewRow row = dialog.Files.Rows.Cast<DataGridViewRow>().Single(r => (string)r.Cells[0].Value == "two.pmm");
                    Assert.Equal(words, row.Cells[1].Value);
                    Assert.Equal(Mark.Unknown, row.Tag);
                    Assert.True(row.Cells[1].Size.Width >= TextRenderer.MeasureText(words, Ui.Font).Width, "The words are cut off.");
                }
            });
            Assert.Empty(disk.AskedServers());
        }

        [Theory]
        [InlineData("OnCellDoubleClick")]
        [InlineData("OnKeyDown")]
        public void A_double_click_or_Enter_on_a_mcmp_file_asks_for_a_folder_on_a_server_too(string how)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(Nas + @"\Hall", @"C:\Here\Hat")).AddFile(@"C:\Here\Hat\a.x").AddFile(@"E:\MMD\Hall\hall.x");
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                form.Fix.AddCredits(new[] { Item.File });
                Windows.Settle(form);
                prompts.Folders.Enqueue(@"E:\MMD\Hall");
                object pressed = how == "OnKeyDown" ? new KeyEventArgs(Keys.Enter) : (object)new DataGridViewCellEventArgs(0, 0);
                typeof(DataGridView).GetMethod(how, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form.Fix.CreditGrid, new[] { pressed });
                Windows.Settle(form);
                Assert.Equal("Where is Hall now?", prompts.LastTitle);
                Assert.Equal(RowStatus.Fixed, workspace.CreditRows.Single().Status);
                Assert.Empty(disk.AskedServers());
            }, setUp: Known);
        }

        private class PowerCut : Exception
        {
        }

        [Fact]
        public void Finishing_while_MMD_Credit_Manager_is_open_asks_first()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(DanceStory.Pmm, Pmm(@"C:\Old\a.pmx")).AddFile(@"E:\MMD\a.pmx").AddFile(Item.File, new Item().Add(@"C:\Old", "x", "A", "a", "b").Build())
                .AddFile(List.File, new List().Build()).AddFile(List.Exe);
            Workspace before = Start.Workspace(disk);
            before.SetCreditManager(List.Folder);
            before.Add(new[] { DanceStory.Pmm });
            before.AddCreditProjects(new[] { Item.File });
            before.Locate(before.Session.Rows.Single(), @"E:\MMD\a.pmx");
            disk.FailWhen = (step, path) => step == "swap" && path == DanceStory.Pmm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => before.Apply());
            disk.FailWhen = null;
            byte[] items = disk.Get(Item.File);

            var pc = new FakeEnvironment();
            pc.Running.Add(List.Exe);
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.StartsWith("MMD Credit Manager is open.", prompts.Questions.First());
                Assert.Equal(items, disk.Get(Item.File));
                Assert.NotNull(workspace.Unfinished());
                Assert.Empty(prompts.Results);
            }, pc, answers: prompts =>
            {
                prompts.Recoveries.Enqueue(RecoveryChoice.Finish);
                prompts.YesNo.Enqueue(false);                             // "Update anyway?"
                prompts.YesNo.Enqueue(false);                             // nor the work in progress
            });
        }

        // ---- Marks beside words ----------------------------------------------------------

        [Theory]
        [InlineData(Strings.English)]
        [InlineData(Strings.TraditionalChinese)]
        [InlineData(Strings.Japanese)]
        public void A_mark_is_level_with_the_words_beside_it(string language)
        {
            Strings.Use(language);
            Windows.Run(() =>
            {
                using (var dialog = new ApplyDialog(new List<PreviewProject>(), new List<string> { @"C:\MMD\Projects" }, true, true))
                {
                    Windows.Show(dialog);
                    Level(dialog.Warning);
                    Level(dialog.ManagerWarning);
                }

                using (var dialog = new MessageDialog("One line.", Severity.Warning, false))
                {
                    Windows.Show(dialog);
                    Assert.Equal(ContentAlignment.MiddleLeft, dialog.Message.TextAlign);
                    Level(dialog.Message);
                }

                var rules = new[] { new MappingRule(@"C:\Old", @"E:\MMD", false, RuleSource.You) };
                FakeFileOps disk = new FakeFileOps().AddFile(List.File, new List().Add(@"C:\Old\Hall", "Hall", "a", "b").Build()).AddFile(@"E:\MMD\Hall\a.x");
                CreditPlan plan = CreditPlan.Make(disk, List.Folder, new KeyValuePair<string, string>[0], rules);
                plan.ManagerRunning = true;
                using (var dialog = new CreditDialog(plan))
                {
                    Windows.Show(dialog);
                    Level(dialog.Warning);
                }
            });
        }

        private static void Level(Label words)
        {
            PictureBox mark = words.Parent.Controls.OfType<PictureBox>().Single();
            Assert.InRange(mark.Top + mark.Height / 2.0 - (words.Top + words.Height / 2.0), -1, 1);
        }

        // ---- The list of files -----------------------------------------------------------

        [Fact]
        public void Locating_the_last_folder_is_fine_when_it_settles_the_ones_before_it()
        {
            // The project's file was replaced by another one, which says nothing about where its folders
            // went. The rule learned from Room then settles all three, and they leave the list.
            string[] halls = { @"C:\Old\Hall", @"C:\Old\Hall\Sub", @"C:\Old\Hall\Sub\Deep" };
            var items = new Item();
            foreach (string folder in halls.Concat(new[] { @"C:\Old\Room" })) items.Add(folder, PathText.FileName(folder), "A", "a", "b");
            FakeFileOps disk = new FakeFileOps().AddFile(List.File, new List().Build()).AddFile(DanceStory.Pmm, Pmm(@"C:\Old\Hall\Sub\Deep\a.pmx")).AddFile(@"E:\Else\other.pmx")
                .AddFile(@"E:\MMD\Hall\Sub\Deep\b.x").AddFile(@"E:\MMD\Room\room.x").AddFile(Item.File, items.Build());
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                MainWindowTests.AddDance(form, prompts);
                MainWindowTests.Locate(form, prompts, @"C:\Old\Hall\Sub\Deep\a.pmx", @"E:\Else\other.pmx");
                prompts.ProjectFiles.Enqueue(new[] { Item.File });
                Windows.Press(fix.AddCreditFiles);
                Windows.Settle(form);
                Assert.Equal(halls.Concat(new[] { @"C:\Old\Room", @"C:\Old\Hall\Sub\Deep\a.pmx" }), fix.ShownRows.Select(r => r.OriginalPath));

                prompts.Folders.Enqueue(@"E:\MMD\Room");
                Assert.True(fix.SelectFile(@"C:\Old\Room"));
                Windows.Press(fix.Locate);
                Windows.Settle(form);
                Assert.Equal(2, fix.FileGrid.RowCount);
                Assert.Equal(4, workspace.Session.Credits.Files.Single().Moves.Count);
            }, setUp: Known);
        }

        // ---- The number beside the database ----------------------------------------------

        [Fact]
        public void The_number_and_the_button_follow_what_is_chosen_in_Settings()
        {
            byte[] entries = new List().Add(@"C:\Old\Hall", "Hall", "a", "b").Add(@"E:\MMD\Hall", "Hall", "a", "b").Build(); // added before: only tidying is left
            FakeFileOps disk = new FakeFileOps().AddFile(List.File, entries).AddFile(List.Exe).AddFile(@"E:\MMD\Hall\a.x");
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                workspace.AddRule(@"C:\Old", @"E:\MMD");
                form.Shell.RaiseChanged();
                string without = fix.Database.Text;
                Assert.False(fix.Apply.Enabled);

                form.ShowScreen(form.Settings);
                form.Settings.DatabaseMode.SelectedIndex = 1;
                Assert.True(form.Shell.Busy);                                  // not on the window's own time
                Windows.Settle(form);
                Assert.Equal(1, form.Settings.DatabaseMode.SelectedIndex);
                Assert.True(fix.Apply.Enabled);
                Assert.NotEqual(without, fix.Database.Text);

                prompts.CreditAnswers.Enqueue(CreditMode.Tidy);
                Windows.Press(form.Settings.UpdateCredits);
                Windows.Settle(form);
                Assert.False(fix.Apply.Enabled);
                Assert.Equal(without, fix.Database.Text);
            }, setUp: settings =>
            {
                Known(settings);
                settings.UpdateDatabase = true;
            });
        }

        [Fact]
        public void Small_actions_do_not_hold_up_the_window()
        {
            FakeFileOps disk = List.Disk().AddFile(@"E:\MMD\Hall\a.x").AddFile(Item.File, new Item().Add(@"C:\Old\Hall", "Hall", "A", "a", "b").Build());
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                workspace.AddRule(@"C:\Old", @"E:\MMD");
                prompts.ProjectFiles.Enqueue(new[] { Item.File });
                Windows.Press(fix.AddCreditFiles);
                Windows.Settle(form);

                int window = Thread.CurrentThread.ManagedThreadId;
                void InBackground(Action action)
                {
                    int here = 0, elsewhere = 0;
                    disk.FailWhen = (operation, file) =>
                    {
                        if (Thread.CurrentThread.ManagedThreadId == window) Interlocked.Increment(ref here);
                        else Interlocked.Increment(ref elsewhere);
                        return null;
                    };
                    action();
                    Windows.Settle(form);
                    disk.FailWhen = null;
                    Assert.True(elsewhere > 0 && here == 0, "The disk was used " + here + " times by the window itself, " + elsewhere + " times in the background.");
                }

                Assert.True(fix.SelectFile(@"C:\Old\Hall"));
                InBackground(() => Windows.Press(fix.ClearFix));
                InBackground(() => Windows.Press(fix.Database));
                InBackground(() => Windows.Press(fix.Database));
                form.ShowScreen(form.Rules);
                InBackground(() => form.Rules.Toggle(0, RulesTab.ColRemember));
                prompts.Confirms.Enqueue(true);
                InBackground(() => form.Rules.DeleteSelected());
                Assert.Empty(workspace.Session.Rules);
            }, setUp: Known);
        }
    }
}
