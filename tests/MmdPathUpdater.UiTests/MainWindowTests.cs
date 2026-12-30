using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.UiTests
{
    /// <summary>Starts the program's logic on the in-memory disk, as on a PC where it has run before.</summary>
    internal static class Start
    {
        public const string Data = @"C:\AppData\MmdPathUpdater";
        public static readonly DateTime Now = new DateTime(2026, 12, 27, 15, 30, 12);

        public static Workspace Workspace(FakeFileOps disk, FakeEnvironment pc = null, Action<Settings> setUp = null)
        {
            if (!disk.FileExists(Data + @"\settings.json"))
            {
                var settings = new Settings { Language = Strings.English, CodePage = 932 };
                setUp?.Invoke(settings);
                settings.Save(disk, Data);
            }

            var workspace = new Workspace(disk, pc ?? new FakeEnvironment(), Data, () => Now);
            workspace.Writer.RetryDelayMs = 0;
            workspace.Start();
            return workspace;
        }
    }

    /// <summary>
    /// The main window, driven the way a user drives it: buttons are pressed, lists
    /// are read. The story is the one in <see cref="DanceStory"/>: a project whose
    /// effects and music moved to E:\MMD and whose models moved to a renamed folder.
    /// </summary>
    public class MainWindowTests : IDisposable
    {
        private const string OldClut = @"D:\Effects\ikClut\ikClut.x";
        private const string OldMiku = @"D:\Models\Miku\miku.pmx";
        private const string OldDiffusion = @"D:\Effects\Diffusion7\Diffusion.x";
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";
        private const string Backup = @"C:\MMD\Projects\_MmdPathUpdater_backup";
        private const string AllFixed = "8 files used   |   7 were missing   |   7 fixed   |   0 still missing";

        public void Dispose() => Strings.Use(Strings.English);

        /// <summary>Opens the main window on the given disk, runs the test, and closes the window as a user would.</summary>
        internal static void InWindow(FakeFileOps disk, Action<MainForm, FakePrompts, Workspace> test,
                                     FakeEnvironment pc = null, Action<Settings> setUp = null, Action<FakePrompts> answers = null)
        {
            Windows.Run(() =>
            {
                Workspace workspace = Start.Workspace(disk, pc, setUp);
                var prompts = new FakePrompts();
                answers?.Invoke(prompts);

                using (var form = new MainForm(workspace, prompts))
                {
                    Windows.Show(form);
                    Windows.Settle(form);
                    test(form, prompts, workspace);

                    if (!form.IsDisposed)
                    {
                        form.Close();
                        Windows.Wait(() => form.IsDisposed || !form.Visible);
                    }
                }
            });
        }

        internal static void AddDance(MainForm form, FakePrompts prompts)
        {
            form.ShowScreen(form.Fix);
            prompts.ProjectFiles.Enqueue(new[] { DanceStory.Pmm });
            Windows.Press(form.Fix.AddFiles);
            Windows.Settle(form);
        }

        internal static void Locate(MainForm form, FakePrompts prompts, string oldLocation, string whereItIsNow)
        {
            form.ShowScreen(form.Fix);
            Assert.True(form.Fix.SelectFile(oldLocation), "Not in the list: " + oldLocation);
            prompts.Files.Enqueue(whereItIsNow);
            Windows.Press(form.Fix.Locate);
            Windows.Settle(form);
        }

        private static void FixEverything(MainForm form, FakePrompts prompts)
        {
            AddDance(form, prompts);
            Locate(form, prompts, OldClut, NewClut);
            Locate(form, prompts, OldMiku, NewMiku);
            Assert.Equal(AllFixed, form.Fix.Summary.Text);
        }

        internal static List<string> Column(DataGridView grid, int column)
            => Enumerable.Range(0, grid.RowCount).Select(row => Windows.Cell(grid, row, column)).ToList();

        // ---- The whole journey -----------------------------------------------------------

        [Fact]
        public void An_empty_window_says_how_to_begin_and_offers_only_what_makes_sense()
        {
            InWindow(new FakeFileOps(), (form, prompts, workspace) =>
            {
                Assert.Equal("MMD Path Updater", form.Text);
                Assert.Equal("Fix paths", form.Tabs.TabPages[0].Text);
                Assert.Equal(0, form.Fix.ProjectGrid.RowCount);
                Assert.Equal(0, form.Fix.FileGrid.RowCount);
                Assert.Equal("Add a project to begin.", form.Fix.Summary.Text);

                Assert.True(form.Fix.AddFiles.Enabled && form.Fix.AddFolder.Enabled);
                foreach (Button button in new[]
                         {
                             form.Fix.RemoveProject, form.Fix.Reload, form.Fix.Locate, form.Fix.SearchMine,
                             form.Fix.SearchOther, form.Fix.ClearFix, form.Fix.Preview, form.Fix.Apply
                         })
                    Assert.False(button.Enabled, button.Text + " should be switched off while there is nothing to use it on.");

                Assert.False(form.Fix.Reopen.Visible);     // nothing to reopen on a first visit
                Assert.False(form.Bar.Visible);
                Assert.False(form.CancelWork.Visible);
                Assert.StartsWith("MMD Path Updater ", form.Status.Text); // "... started."
                Windows.Shot(form, "01-empty");
            });
        }

        [Fact]
        public void A_project_is_fixed_from_start_to_finish_in_the_window()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;

                // 1. Add the project. Its effect file comes along.
                AddDance(form, prompts);
                Assert.Equal(new[] { DanceStory.Pmm, DanceStory.Emm }, Column(fix.ProjectGrid, 0));
                Assert.Equal(new[] { "PMM", "EMM" }, Column(fix.ProjectGrid, 1));
                Assert.Equal(new[] { "5", "7" }, Column(fix.ProjectGrid, 2));
                Assert.Equal(new[] { "4", "6" }, Column(fix.ProjectGrid, 3));
                Assert.Equal(new[] { "4 missing", "6 missing" }, Column(fix.ProjectGrid, 4));

                Assert.Equal(7, fix.FileGrid.RowCount);                       // "Missing only": the stage is fine
                Assert.All(Column(fix.FileGrid, 0), status => Assert.Equal("Missing", status));
                Assert.Equal(new[] { "Missing", "Model", OldMiku, "", "2" },
                    Enumerable.Range(0, 5).Select(c => Windows.Cell(fix.FileGrid, 0, c)));
                Assert.Equal("8 files used   |   7 were missing   |   0 fixed   |   7 still missing", fix.Summary.Text);
                Assert.Equal(OldMiku, fix.SelectedRow.OriginalPath);          // the first file that needs the user
                Assert.True(fix.Locate.Enabled && fix.SearchMine.Enabled && fix.SearchOther.Enabled);
                Assert.False(fix.Apply.Enabled || fix.Preview.Enabled || fix.ClearFix.Enabled);
                Assert.Equal("Read dance.emm: 7 files used, 6 missing.", form.Status.Text);
                Windows.Shot(form, "02-project-added");

                // 2. Locate one effect. The dialog is set up for that file; its neighbours follow.
                Locate(form, prompts, OldClut, NewClut);
                Assert.Equal("Where is ikClut.x now?", prompts.LastTitle);
                Assert.Equal("This kind of file (*.x)|*.x|All files (*.*)|*.*", prompts.LastFilter);
                Assert.Equal("ikClut.x", prompts.LastFileName);
                Assert.Null(prompts.LastStartAt);

                Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", fix.Summary.Text);
                Assert.Equal("5 more files fixed by folder rules.", form.Status.Text);
                Assert.Equal(new[] { "3 fixed, 1 still missing", "5 fixed, 1 still missing" }, Column(fix.ProjectGrid, 4));
                Assert.Equal(new[] { "Missing", "Fixed", "Fixed (rule)", "Fixed (rule)", "Fixed (rule)", "Fixed (rule)", "Fixed (rule)" },
                    Column(fix.FileGrid, 0));
                Assert.Equal(NewClut, Windows.Cell(fix.FileGrid, 1, 3));
                Assert.Equal(OldMiku, fix.SelectedRow.OriginalPath);          // moved on to what is still missing
                Windows.Shot(form, "03-one-located");

                // 3. The model's folder was renamed, so it needs a pick of its own. The dialog opens near it.
                Locate(form, prompts, OldMiku, NewMiku);
                Assert.Equal(@"E:\MMD", prompts.LastStartAt);
                Assert.Equal(AllFixed, fix.Summary.Text);
                Assert.Equal(new[] { "All fixed. Press Apply fixes.", "All fixed. Press Apply fixes." }, Column(fix.ProjectGrid, 4));
                Assert.True(fix.Apply.Enabled && fix.Preview.Enabled);
                Assert.False(fix.SearchMine.Enabled);                         // nothing left to look for
                Windows.Shot(form, "04-all-fixed");

                // 4. Preview shows what saving would change. Nothing is saved yet.
                Windows.Press(fix.Preview);
                Windows.Settle(form);
                Assert.Equal(11, Preview.TotalLocations(prompts.Previews.Single()));
                Assert.DoesNotContain(disk.AllFiles, f => f.StartsWith(Backup, StringComparison.OrdinalIgnoreCase));

                // 5. Apply: the summary first, then the update, then the list of results.
                Windows.Press(fix.Apply);
                Windows.Settle(form);
                Assert.Equal(1, prompts.ApplySummaries);
                Assert.False(prompts.SummaryWarnedAboutMmd);
                Assert.Equal(new[] { Backup }, prompts.SummaryBackupFolders);

                ResultList results = prompts.Results.Single();
                Assert.Equal(new[] { "dance.pmm", "dance.emm" }, results.Lines.Select(l => l.FileName));
                Assert.All(results.Lines, line =>
                {
                    Assert.Equal(Mark.Fixed, line.Mark);
                    Assert.Equal("Updated and checked. Safe to open in MMD.", line.Text);
                });
                Assert.Null(results.Headline);
                Assert.Null(results.Note);
                Assert.Null(results.Details);
                Assert.True(results.OfferUndo);
                Assert.False(results.OfferTryAgain);
                Assert.Equal(1, prompts.Chimes);
                Assert.Equal("Saved and checked dance.emm: 7 locations changed.", form.Status.Text);

                // 6. The window now shows the projects as they are on disk: nothing missing.
                Assert.Equal(0, fix.FileGrid.RowCount);
                Assert.Equal(new[] { "Nothing missing", "Nothing missing" }, Column(fix.ProjectGrid, 4));
                Assert.False(fix.Apply.Enabled);
                Windows.Press(fix.ShowAll);
                Assert.Equal(8, fix.FileGrid.RowCount);
                Assert.All(Column(fix.FileGrid, 0), status => Assert.Equal("OK", status));
                Assert.Contains(NewMiku, Column(fix.FileGrid, 2));
                Windows.Shot(form, "05-after-apply");

                // And so does a fresh look at the files themselves; the originals are kept beside them.
                var check = new RelocationSession(disk, Encoding.GetEncoding(932));
                check.AddProject(DanceStory.Pmm);
                check.AddProject(DanceStory.Emm);
                Assert.All(check.Rows, row => Assert.Equal(RowStatus.Ok, row.Status));
                Assert.True(disk.FileExists(Backup + @"\2026-12-27 15.30.12\dance.pmm"));
                Assert.True(disk.FileExists(Backup + @"\2026-12-27 15.30.12\dance.emm"));
            });
        }

        [Fact]
        public void Undo_from_the_results_puts_the_originals_back_and_keeps_the_fixes_ready()
        {
            FakeFileOps disk = DanceStory.Disk();
            byte[] original = disk.Get(DanceStory.Pmm);

            InWindow(disk, (form, prompts, workspace) =>
            {
                FixEverything(form, prompts);

                prompts.Afterwards.Enqueue(AfterResults.Undo);   // "Undo this update" in the results
                prompts.Confirms.Enqueue(true);                  // "Undo the last update?" - Put back
                Windows.Press(form.Fix.Apply);
                Windows.Settle(form);

                Assert.Equal("Undo the last update?", prompts.ConfirmTitles.Single());
                Assert.Contains("2026-12-27 15.30.12", prompts.ConfirmTexts.Single());
                Assert.Contains("dance.pmm", prompts.ConfirmTexts.Single());
                Assert.Equal(original, disk.Get(DanceStory.Pmm));
                Assert.Equal("The originals were restored.", form.Status.Text);

                // The choices made are not lost: one press of Apply does it again.
                Assert.Equal(AllFixed, form.Fix.Summary.Text);
                Assert.True(form.Fix.Apply.Enabled);
                Assert.Single(prompts.Results);                  // putting back went well: no second list
            });
        }

        [Fact]
        public void A_project_that_cannot_be_saved_is_reported_and_can_be_tried_again()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                FixEverything(form, prompts);

                // MMD has the project open. The user closes it when told, then presses "Try again".
                disk.FailWhen = (operation, path) => operation == "swap" && path == DanceStory.Pmm ? FakeFileOps.InUse() : null;
                prompts.Afterwards.Enqueue(AfterResults.TryAgain);
                prompts.OnResults = shown => disk.FailWhen = null;

                Windows.Press(form.Fix.Apply);
                Windows.Settle(form);

                Assert.Equal(2, prompts.Results.Count);
                ResultList first = prompts.Results[0];
                ResultLine pmm = first.Lines.Single(l => l.FileName == "dance.pmm");
                Assert.Equal(Mark.Missing, pmm.Mark);
                Assert.Equal("Not changed: other software is using this file." + Environment.NewLine
                             + "What to do: Close MMD, then press Try again.", pmm.Text);
                Assert.Equal(Mark.Fixed, first.Lines.Single(l => l.FileName == "dance.emm").Mark);
                Assert.True(first.OfferTryAgain);
                Assert.True(first.OfferUndo);                    // the effect file was saved
                Assert.NotNull(first.Details);                   // something for "Copy details"

                ResultList second = prompts.Results[1];
                Assert.Equal("dance.pmm", second.Lines.Single().FileName);
                Assert.Equal(Mark.Fixed, second.Lines.Single().Mark);
                Assert.Equal(1, prompts.ApplySummaries);         // "Try again" does not ask the same question twice
                Assert.Equal(0, form.Fix.FileGrid.RowCount);
            });
        }

        // ---- Searching -------------------------------------------------------------------

        [Fact]
        public void Asset_folders_from_Settings_are_searched_as_soon_as_a_project_is_added()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);

                Assert.Equal(AllFixed, form.Fix.Summary.Text);
                Assert.Contains("Fixed (search)", Column(form.Fix.FileGrid, 0));
                Assert.Equal("Search finished: 7 files checked, 7 found, 0 still missing.", form.Status.Text);
                Assert.Empty(prompts.Told);                      // no dialog in the way
                Assert.True(form.Fix.Apply.Enabled);
            }, setUp: s => s.AssetFolders.Add(@"E:\MMD"));
        }

        [Fact]
        public void Searching_another_folder_offers_to_remember_it_when_it_was_useful()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);

                prompts.Folders.Enqueue(@"C:\MMD");              // nothing of use there
                Windows.Press(form.Fix.SearchOther);
                Windows.Settle(form);
                Assert.Equal("Choose a folder to search for the missing files", prompts.LastTitle);
                Assert.Empty(prompts.Questions);                 // not worth remembering
                Assert.EndsWith("0 found, 7 still missing.", form.Status.Text);

                prompts.Folders.Enqueue(@"E:\MMD");
                prompts.YesNo.Enqueue(true);                     // "Search this folder automatically from now on?"
                Windows.Press(form.Fix.SearchOther);
                Windows.Settle(form);

                Assert.Contains(@"E:\MMD", prompts.Questions.Single());
                Assert.Equal(AllFixed, form.Fix.Summary.Text);
                Assert.Equal(new[] { @"E:\MMD" }, Settings.Load(disk, Start.Data).AssetFolders);
                Assert.Equal(2, prompts.Chimes);                 // each search that ran to its end says so
            }, setUp: s => s.PlaySound = true);
        }

        [Fact]
        public void Search_my_asset_folders_explains_itself_when_no_folder_is_set_up()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Windows.Press(form.Fix.SearchMine);
                Windows.Settle(form);

                Assert.Contains("My asset folders", prompts.Told.Single());
                Assert.Equal(Severity.Info, prompts.ToldLevels.Single());
                Assert.Equal(0, workspace.Session.Count(RowStatus.Fixed));
            });
        }

        [Fact]
        public void A_file_found_in_several_places_is_chosen_by_the_user()
        {
            FakeFileOps disk = DanceStory.Disk();
            disk.RemoveFile(NewClut);
            disk.AddFiles(@"E:\Backup1\ikClut.x", @"E:\Backup2\ikClut.x");

            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                prompts.Folders.Enqueue(@"E:\");
                prompts.YesNo.Enqueue(false);                    // do not remember the whole drive
                Windows.Press(form.Fix.SearchOther);
                Windows.Settle(form);

                // The program does not guess between the two copies; it moves to that file and waits.
                Assert.Equal(OldClut, form.Fix.SelectedRow.OriginalPath);
                int row = form.Fix.FileGrid.SelectedRows[0].Index;
                Assert.Equal("Choose one", Windows.Cell(form.Fix.FileGrid, row, 0));
                Assert.Equal("(2 possible files)", Windows.Cell(form.Fix.FileGrid, row, 3));
                Windows.Shot(form, "06-choose-one");

                prompts.PickCandidate = asked => asked.Candidates.Single(c => c.Contains("Backup2"));
                Windows.Press(form.Fix.Locate);
                Windows.Settle(form);

                Assert.Equal(OldClut, prompts.Chosen.Single().OriginalPath);
                Assert.Equal(@"E:\Backup2\ikClut.x", workspace.Session.RowFor(OldClut).NewPath);
                Assert.DoesNotContain("PickFile", prompts.Calls); // chosen from the list, no file dialog needed
            });
        }

        [Fact]
        public void Browse_in_the_list_of_candidates_leads_to_the_file_dialog_and_Skip_changes_nothing()
        {
            FakeFileOps disk = DanceStory.Disk();
            disk.AddFiles(@"E:\Backups\One\ikClut.x", @"E:\Backups\Two\ikClut.x");

            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                prompts.Folders.Enqueue(@"E:\Backups");          // holds two copies, and neither is the right one
                Windows.Press(form.Fix.SearchOther);
                Windows.Settle(form);

                Assert.Equal(RowStatus.NeedsChoice, workspace.Session.RowFor(OldClut).Status);
                Assert.Empty(prompts.Questions);                 // nothing was fixed, so the folder is not worth remembering
                Assert.True(form.Fix.SelectFile(OldClut));

                prompts.PickCandidate = asked => null;           // Skip
                Windows.Press(form.Fix.Locate);
                Windows.Settle(form);
                Assert.Equal(RowStatus.NeedsChoice, workspace.Session.RowFor(OldClut).Status);

                prompts.PickCandidate = asked => "";             // Browse...
                prompts.Files.Enqueue(NewClut);
                Windows.Press(form.Fix.Locate);
                Windows.Settle(form);
                Assert.Equal(NewClut, workspace.Session.RowFor(OldClut).NewPath);
            });
        }

        // ---- Changing one's mind ---------------------------------------------------------

        [Fact]
        public void Clear_fix_forgets_one_choice_and_Delete_does_the_same()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                FixEverything(form, prompts);

                Assert.True(form.Fix.SelectFile(OldMiku));
                Assert.True(form.Fix.ClearFix.Enabled);
                Windows.Press(form.Fix.ClearFix);
                Windows.Settle(form);

                Assert.Equal(RowStatus.Missing, workspace.Session.RowFor(OldMiku).Status);
                Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", form.Fix.Summary.Text);
                Assert.False(form.Fix.ClearFix.Enabled);         // nothing left to clear on this row
                Assert.True(form.Fix.Locate.Enabled);

                // A fix made by a rule can be cleared too; the rule does not put it straight back.
                Assert.True(form.Fix.SelectFile(OldDiffusion));
                form.Fix.ClearSelected();                        // what the Delete key does
                Windows.Settle(form);
                Assert.Equal(RowStatus.Missing, workspace.Session.RowFor(OldDiffusion).Status);
                Assert.Equal("8 files used   |   7 were missing   |   5 fixed   |   2 still missing", form.Fix.Summary.Text);
            });
        }

        [Fact]
        public void A_file_that_cannot_be_used_is_explained_once_and_marked_in_the_list()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldMiku, @"E:\MMD\Characters\Miku\gone.pmx"); // deleted while the dialog was open

                Assert.Equal("The file you chose isn't there anymore." + Environment.NewLine
                             + "What to do: Locate it again.", prompts.Told.Single());
                Assert.Equal(Severity.Error, prompts.ToldLevels.Single());

                Assert.Equal(OldMiku, form.Fix.SelectedRow.OriginalPath);   // stays on the row that needs another try
                int row = form.Fix.FileGrid.SelectedRows[0].Index;
                Assert.Equal("Problem", Windows.Cell(form.Fix.FileGrid, row, 0));
                Assert.Equal("The file you chose isn't there anymore.", Windows.Cell(form.Fix.FileGrid, row, 3));
                Assert.Contains("What to do: Locate it again.", OneLine(form.Fix.FileTipAt(row, 3)));
                DataGridViewColumn old = form.Fix.FileGrid.Columns[2];
                old.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                old.Width = Ui.Px(600);
                Assert.Equal("", form.Fix.FileTipAt(row, 2));                // it can all be read in the list
                old.MinimumWidth = 10;
                old.Width = 60;
                Assert.Equal(OldMiku, form.Fix.FileTipAt(row, 2));           // cut short: the tooltip has the whole location
                Assert.True(form.Fix.ClearFix.Enabled);
            });
        }

        /// <summary>A tooltip without the line breaks that were put in to keep it narrow.</summary>
        private static string OneLine(string text) => string.Join(" ", text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));

        [Fact]
        public void Removing_a_project_asks_only_when_choices_would_be_lost_and_can_stop_asking()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);

                // Nothing chosen yet: nothing to lose, so no question.
                Grids.Select(form.Fix.ProjectGrid, 1);
                Windows.Press(form.Fix.RemoveProject);
                Windows.Settle(form);
                Assert.Empty(prompts.ConfirmTitles);
                Assert.Equal(new[] { DanceStory.Pmm }, Column(form.Fix.ProjectGrid, 0));

                // With a fix chosen, the user is asked; "Cancel" keeps the project.
                Locate(form, prompts, OldClut, NewClut);
                Grids.Select(form.Fix.ProjectGrid, 0);
                prompts.Confirms.Enqueue(false);
                Windows.Press(form.Fix.RemoveProject);
                Windows.Settle(form);
                Assert.Equal("Remove from the list?", prompts.ConfirmTitles.Single());
                Assert.StartsWith("dance.pmm", prompts.ConfirmTexts.Single());
                Assert.Equal(1, form.Fix.ProjectGrid.RowCount);

                // "Remove" with "Don't ask again" ticked: gone, and remembered.
                prompts.Confirms.Enqueue(true);
                prompts.TickDontAskAgain = true;
                Windows.Press(form.Fix.RemoveProject);
                Windows.Settle(form);
                Assert.Equal(0, form.Fix.ProjectGrid.RowCount);
                Assert.Equal(0, form.Fix.FileGrid.RowCount);
                Assert.False(Settings.Load(disk, Start.Data).ShouldAsk(Questions.RemoveProject));
                Assert.True(disk.FileExists(DanceStory.Pmm));    // only taken off the list
            });
        }

        // ---- Looking through the list ----------------------------------------------------

        [Fact]
        public void Automatic_backups_are_added_only_after_asking_and_get_the_same_fixes()
        {
            FakeFileOps disk = DanceStory.Disk();
            foreach (string time in new[] { "20261221_002233", "20261221_002739" })
            {
                string copy = @"C:\MMD\Projects\Backup_dance\(MMBackup)_dance_" + time;
                disk.AddFile(copy + ".pmm", disk.ReadAllBytes(DanceStory.Pmm));
                disk.AddFile(copy + ".emm", disk.ReadAllBytes(DanceStory.Emm));
            }

            InWindow(disk, (form, prompts, workspace) =>
            {
                prompts.YesNo.Enqueue(false);
                AddDance(form, prompts);
                Assert.Equal("Found 2 automatic backups made by the MMBackup plugin.\n\nFix them too?", prompts.Questions.Single());
                Assert.Equal(2, workspace.Session.Projects.Count);
                Locate(form, prompts, OldClut, NewClut);

                prompts.YesNo.Enqueue(true);                                    // asked again when added again; this time: yes
                AddDance(form, prompts);
                Assert.Equal(6, workspace.Session.Projects.Count);
                Assert.Equal(2, prompts.Questions.Count);
                Assert.All(workspace.Session.Projects, p => Assert.True(workspace.Session.FixedIn(p) > 0));

                AddDance(form, prompts);                                        // all of them are in the list: nothing to ask
                Assert.Equal(2, prompts.Questions.Count);
            });
        }

        [Fact]
        public void Several_projects_are_removed_in_one_go_with_one_question()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);

                fix.ProjectGrid.SelectAll();                                    // Ctrl+A
                Assert.Equal(new[] { DanceStory.Pmm, DanceStory.Emm }, fix.SelectedProjects.Select(p => p.FilePath));

                fix.Redraw();                                                   // drawing the list again keeps them selected
                Assert.Equal(2, fix.SelectedProjects.Count);

                prompts.Confirms.Enqueue(true);
                Windows.Press(fix.RemoveProject);
                Windows.Settle(form);
                Assert.Equal("Remove from the list?", Assert.Single(prompts.ConfirmTitles));
                Assert.StartsWith("2 projects are selected.", prompts.ConfirmTexts[0]);
                Assert.Contains("Fixes you haven't applied will be forgotten.", prompts.ConfirmTexts[0]);
                Assert.Equal(0, fix.ProjectGrid.RowCount);
                Assert.Empty(workspace.Session.Projects);
            });
        }

        [Fact]
        public void Several_folders_can_be_added_at_once()
        {
            var disk = new FakeFileOps();
            foreach (string name in new[] { "one", "two", "three" })
                disk.AddFile(@"C:\Projects\" + name + @"\" + name + ".pmm", new PmmBuilder().Build());

            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Fix);
                prompts.Folders.Enqueue(@"C:\Projects\one|C:\Projects\three");
                Windows.Press(form.Fix.AddFolder);
                Windows.Settle(form);
                Assert.Equal(new[] { "one.pmm", "three.pmm" }, workspace.Session.Projects.Select(p => p.FileName));
            });
        }

        [Fact]
        public void Projects_with_something_missing_are_listed_first()
        {
            var disk = new FakeFileOps();
            disk.AddFile(@"E:\Models\here.pmx");
            foreach (string name in new[] { "a-fine", "b-missing", "c-fine", "d-missing" })
            {
                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Name = "Model", Path = name.EndsWith("fine") ? @"E:\Models\here.pmx" : @"E:\Old\gone.pmx" });
                disk.AddFile(@"C:\Projects\" + name + ".pmm", pmm.Build());
            }

            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Fix);
                prompts.ProjectFiles.Enqueue(new[] { "a-fine", "b-missing", "c-fine", "d-missing" }.Select(n => @"C:\Projects\" + n + ".pmm").ToArray());
                Windows.Press(form.Fix.AddFiles);
                Windows.Settle(form);

                Assert.Equal(new[] { "b-missing.pmm", "d-missing.pmm", "a-fine.pmm", "c-fine.pmm" },
                             Column(form.Fix.ProjectGrid, 0).Select(System.IO.Path.GetFileName));
            });
        }

        [Fact]
        public void Show_All_Find_and_sorting_shape_the_list_without_changing_anything()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);

                Windows.Press(fix.ShowAll);
                Assert.Equal(8, fix.FileGrid.RowCount);
                Assert.Contains("OK", Column(fix.FileGrid, 0));

                // What needs the user is on top from the start.
                List<string> atFirst = Column(fix.FileGrid, 2);
                Assert.Equal("Missing", Column(fix.FileGrid, 0).First());
                Assert.Equal("OK", Column(fix.FileGrid, 0).Last());
                Assert.Equal(SortOrder.Ascending, fix.FileGrid.Columns[0].HeaderCell.SortGlyphDirection);
                fix.SortBy(0);
                Assert.Equal("OK", Column(fix.FileGrid, 0).First());
                fix.SortBy(0);
                Assert.Equal(atFirst, Column(fix.FileGrid, 2));

                // Another column: up, down, and a third click goes back to sorting by status.
                fix.SortBy(2);
                List<string> up = Column(fix.FileGrid, 2);
                Assert.Equal(SortOrder.None, fix.FileGrid.Columns[0].HeaderCell.SortGlyphDirection);
                fix.SortBy(2);
                Assert.Equal(Enumerable.Reverse(up), Column(fix.FileGrid, 2));
                fix.SortBy(2);
                Assert.Equal(atFirst, Column(fix.FileGrid, 2));
                Assert.Equal(SortOrder.Ascending, fix.FileGrid.Columns[0].HeaderCell.SortGlyphDirection);

                // Find looks in the old and new locations, the kind and the status.
                fix.Find.Text = "shader";
                Assert.Equal(new[] { @"D:\Effects\Shader\full.fx", @"D:\Effects\Shader\skin.fx" }, Column(fix.FileGrid, 2));
                fix.Find.Text = "CHARACTERS";
                Assert.Equal(0, fix.FileGrid.RowCount);          // the model is not fixed yet, so no new location mentions it
                fix.Find.Text = "sound";
                Assert.Equal(new[] { @"D:\Music\song.wav" }, Column(fix.FileGrid, 2));
                fix.Find.Text = "no such thing";
                Assert.Equal(0, fix.FileGrid.RowCount);
                Windows.Shot(form, "07-find-nothing");
                fix.Find.Text = "";
                Assert.Equal(8, fix.FileGrid.RowCount);

                Assert.Equal(1, workspace.Session.Count(RowStatus.Missing)); // none of this touched the work
            });
        }

        [Fact]
        public void Every_heading_and_button_has_words_and_no_tooltip_repeats_them()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                foreach (DataGridView grid in new[] { form.Fix.ProjectGrid, form.Fix.FileGrid })
                    foreach (DataGridViewColumn column in grid.Columns)
                    {
                        Assert.False(string.IsNullOrWhiteSpace(column.HeaderText), "A column has no heading.");
                        Assert.NotEqual(column.HeaderText, column.ToolTipText);
                    }

                // Only what the heading itself does not say gets a tooltip.
                Assert.Equal("", form.Fix.ProjectGrid.Columns[0].ToolTipText);
                Assert.StartsWith("PMM is the MMD project.", form.Fix.ProjectGrid.Columns[1].ToolTipText);

                HeadingsFit(form);

                foreach (Button button in new[]
                         {
                             form.Fix.AddFiles, form.Fix.AddFolder, form.Fix.RemoveProject, form.Fix.Reload, form.Fix.Reopen,
                             form.Fix.Locate, form.Fix.SearchMine, form.Fix.SearchOther, form.Fix.ClearFix, form.Fix.Preview,
                             form.Fix.Apply, form.CancelWork, form.LogCopy, form.LogClear
                         })
                    Assert.False(string.IsNullOrWhiteSpace(button.Text), "A button has no words on it.");
                WordsFit(form);
            });
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(1.25f)]
        [InlineData(1.5f)]
        [InlineData(1.75f)]
        [InlineData(2f)]
        [InlineData(2.5f)]
        [InlineData(3f)]
        public void The_window_works_whatever_size_the_display_is_set_to(float scale)
        {
            // Text is as large as this PC's display really makes it, so only this PC's setting and
            // larger ones can be tried here; a smaller one would squeeze real-size text into a window
            // measured for small text, which no user ever sees.
            Ui.UseScale(0);
            if (scale < Ui.Scale) return;

            try
            {
                Ui.UseScale(scale);
                InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
                {
                    Assert.Equal(scale, Ui.Scale);
                    AddDance(form, prompts);
                    Locate(form, prompts, OldClut, NewClut);
                    Assert.Equal(2, form.Fix.ProjectGrid.RowCount);
                    Assert.Equal(7, form.Fix.FileGrid.RowCount);

                    // Both lists have room for a few rows, at the size the window starts with and at its smallest.
                    foreach (bool smallest in new[] { false, true })
                    {
                        if (smallest) form.Size = form.MinimumSize;
                        Application.DoEvents();
                        int row = form.Fix.FileGrid.RowTemplate.Height;
                        Assert.True(form.Fix.ProjectGrid.Height >= 3 * row, "The project list is only " + form.Fix.ProjectGrid.Height + " high.");
                        Assert.True(form.Fix.FileGrid.Height >= 3 * row, "The file list is only " + form.Fix.FileGrid.Height + " high.");
                        WordsFit(form);
                    }

                    // The log on a screen with no room to grow into: the lists give way, nothing breaks.
                    form.RoomBelow = () => 0;
                    int height = form.Height;
                    Windows.Press(form.LogToggle);
                    Assert.Equal(height, form.Height);
                    Assert.True(form.LogText.Visible && form.LogText.Height > 0);
                    Windows.Press(form.LogToggle);
                    Assert.Equal(height, form.Height);
                });
            }
            finally
            {
                Ui.UseScale(0);
            }
        }

        /// <summary>Every button is wide enough for its picture and its words on one line.</summary>
        private static void WordsFit(MainForm form)
        {
            foreach (ButtonBase button in new ButtonBase[]
                     {
                         form.Fix.AddFiles, form.Fix.AddFolder, form.Fix.RemoveProject, form.Fix.Reload, form.Fix.Reopen,
                         form.Fix.Locate, form.Fix.SearchMine, form.Fix.SearchOther, form.Fix.ClearFix, form.Fix.Preview,
                         form.Fix.Apply, form.CancelWork, form.LogCopy, form.LogClear, form.LogToggle
                     })
            {
                int needed = TextRenderer.MeasureText(button.Text, button.Font).Width + (button.Image == null ? 0 : button.Image.Width);
                Assert.True(button.Width >= needed, "\"" + button.Text + "\" needs " + needed + " but has " + button.Width);
            }
        }

        /// <summary>No column heading is cut short, and none lights up as if it were selected.</summary>
        private static void HeadingsFit(MainForm form)
        {
            foreach (DataGridView grid in new[] { form.Fix.ProjectGrid, form.Fix.FileGrid })
            {
                Assert.Equal(grid.ColumnHeadersDefaultCellStyle.BackColor, grid.ColumnHeadersDefaultCellStyle.SelectionBackColor);
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    int needed = TextRenderer.MeasureText(column.HeaderText, grid.Font).Width;
                    Assert.True(column.Width >= needed, "\"" + column.HeaderText + "\" needs " + needed + " but has " + column.Width);
                }
            }
        }

        // ---- Folders, drops, and other ways in -------------------------------------------

        [Fact]
        public void Reload_adds_the_projects_made_in_an_added_folder_since()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                form.Fix.Add(new[] { @"C:\MMD\Projects" });
                Windows.Settle(form);
                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);

                disk.AddFile(@"C:\MMD\Projects\second.pmm", disk.Get(DanceStory.Pmm));
                Windows.Press(form.Fix.Reload);
                Windows.Settle(form);

                Assert.Contains(@"C:\MMD\Projects\second.pmm", Column(form.Fix.ProjectGrid, 0));
                Assert.Equal("Reloaded. New files: 1. Changed files: 0.", form.Status.Text);

                Windows.Press(form.Fix.Reload);
                Windows.Settle(form);
                Assert.Equal(3, form.Fix.ProjectGrid.RowCount);
                Assert.Equal("Reloaded. Nothing has changed.", form.Status.Text);
            });
        }

        [Fact]
        public void A_folder_can_be_added_or_dropped_and_a_place_without_projects_says_so()
        {
            FakeFileOps disk = DanceStory.Disk().AddFile(@"C:\Elsewhere\readme.txt");
            InWindow(disk, (form, prompts, workspace) =>
            {
                prompts.Folders.Enqueue(@"C:\Elsewhere");
                Windows.Press(form.Fix.AddFolder);
                Windows.Settle(form);
                Assert.Equal("No MMD projects (.pmm or .emm) were found there.", prompts.Told.Single());
                Assert.Equal(0, form.Fix.ProjectGrid.RowCount);

                form.Drop(new[] { @"C:\MMD" });                 // a folder dragged onto the window
                Windows.Settle(form);
                Assert.Equal(new[] { DanceStory.Emm, DanceStory.Pmm }, Column(form.Fix.ProjectGrid, 0).OrderBy(p => p));

                form.Drop(new[] { DanceStory.Emm });            // dropping it again changes nothing and says nothing
                Windows.Settle(form);
                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);
                Assert.Single(prompts.Told);

                prompts.ProjectFiles.Enqueue(new string[0]);     // the user closes the dialog without choosing
                Windows.Press(form.Fix.AddFiles);
                Windows.Settle(form);
                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);
            });
        }

        [Fact]
        public void A_project_that_cannot_be_read_is_listed_with_the_reason_and_left_alone()
        {
            FakeFileOps disk = DanceStory.Disk()
                .AddFile(@"C:\MMD\Projects\old.pmm", new PmmBuilder { Magic = "Polygon Movie maker 0001" }.Build());

            InWindow(disk, (form, prompts, workspace) =>
            {
                form.Drop(new[] { @"C:\MMD\Projects" });
                Windows.Settle(form);

                int row = Column(form.Fix.ProjectGrid, 0).IndexOf(@"C:\MMD\Projects\old.pmm");
                Assert.True(row >= 0);
                Assert.Equal("-", Windows.Cell(form.Fix.ProjectGrid, row, 2));
                Assert.Equal("Can't be read (saved by an older MMD)", Windows.Cell(form.Fix.ProjectGrid, row, 4));   // short, for a list
                string tip = OneLine(form.Fix.ProjectTipAt(row, 4));                                              // the whole story
                Assert.Contains("This project was saved by an older MMD and can't be read.", tip);
                Assert.Contains("What to do: Save it again in MMD 9, then add it here.", tip);
                Assert.Contains("old.pmm: This project was saved by an older MMD", form.Status.Text);              // and said once when added
                Assert.Empty(prompts.Told);                      // said in the list, not in a dialog on top of it
                Windows.Shot(form, "08-unreadable-project");
            });
        }

        // ---- MMD in the picture ----------------------------------------------------------

        [Fact]
        public void While_MMD_is_running_the_summary_is_always_shown_even_if_it_was_switched_off()
        {
            var pc = new FakeEnvironment();
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                FixEverything(form, prompts);

                Windows.Press(form.Fix.Apply);                   // MMD not running, summary switched off: straight to work
                Windows.Settle(form);
                Assert.Equal(0, prompts.ApplySummaries);
                Assert.Single(prompts.Results);

                // Undo, so there is something to apply again; then MMD is started.
                prompts.Confirms.Enqueue(true);
                new UpdateFlow(form.Shell).Undo();
                Windows.Settle(form);
                Assert.True(form.Fix.Apply.Enabled);

                pc.Running.Add(@"C:\MMD\MikuMikuDance_v932x64\MikuMikuDance.exe");
                prompts.SayYesToApply = false;                   // the user reads the warning and cancels
                Windows.Press(form.Fix.Apply);
                Windows.Settle(form);

                Assert.Equal(1, prompts.ApplySummaries);
                Assert.True(prompts.SummaryWarnedAboutMmd);
                Assert.Single(prompts.Results);                  // nothing was saved this time
                Assert.True(form.Fix.Apply.Enabled);
            }, pc, s => s.SetAsk(Questions.Apply, false));
        }

        [Fact]
        public void Coming_back_after_saving_in_MMD_reads_the_project_again()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                int reads = disk.Reads;

                form.LookAtDiskAgain();                          // the window comes to the front; nothing was saved meanwhile
                Windows.Settle(form);
                Assert.Equal(reads, disk.Reads);                 // costs a look at the file's date, no more

                // In MMD the user removed everything but the stage, and saved.
                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = @"D:\Stages\Stage\stage.pmx" });
                disk.AddFile(DanceStory.Pmm, pmm.Build());

                form.LookAtDiskAgain();
                Windows.Settle(form);

                Assert.Equal("dance.pmm was changed. Reloaded.", form.Status.Text);
                Assert.Equal("1", Windows.Cell(form.Fix.ProjectGrid, 0, 2));
                Assert.Equal("Nothing missing", Windows.Cell(form.Fix.ProjectGrid, 0, 4));
                Assert.Equal(RowStatus.Fixed, workspace.Session.RowFor(OldClut).Status); // still used by the effect file, fix kept

                Windows.Press(form.Fix.Reload);                  // already read, but whoever presses it wants to hear about it
                Windows.Settle(form);
                Assert.Equal("Reloaded. New files: 0. Changed files: 1.", form.Status.Text);
            });
        }

        [Fact]
        public void A_drive_that_does_not_answer_does_not_hold_up_the_window()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                using (var answer = new System.Threading.ManualResetEvent(false))
                {
                    int window = System.Threading.Thread.CurrentThread.ManagedThreadId;
                    bool heldUp = false;
                    disk.OnLook = path =>
                    {
                        if (System.Threading.Thread.CurrentThread.ManagedThreadId == window) heldUp = true;
                        else answer.WaitOne(20000);
                    };
                    form.LookAtDiskAgain();
                    Assert.True(form.Looking);
                    Assert.False(form.Shell.Busy);
                    form.LookAtDiskAgain();                      // coming back a second time does not start another look
                    form.Fix.Find.Text = "miku";
                    Assert.Equal(1, form.Fix.FileGrid.RowCount); // the user goes on working meanwhile
                    Assert.True(form.Looking);
                    Assert.False(heldUp);
                    disk.OnLook = null;
                    answer.Set();
                    Windows.Settle(form);
                    Assert.False(form.Looking);
                }
            });
        }

        // ---- The log, the language, and closing ------------------------------------------

        [Fact]
        public void The_log_can_be_opened_copied_and_cleared()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);

                // Opening the log makes the window taller instead of squeezing the lists.
                form.Height = form.MinimumSize.Height;           // so that there is room for the log, however small this PC's screen is
                form.RoomBelow = () => 1000;
                int height = form.Height, list = form.Fix.FileGrid.Height;
                Assert.False(form.LogText.Visible);
                Windows.Press(form.LogToggle);
                Assert.True(form.LogText.Visible);
                Assert.True(form.Height > height, "The window did not grow for the log.");
                Assert.Equal(list, form.Fix.FileGrid.Height);
                Assert.Contains("15:30:12  Read dance.pmm: 5 files used, 4 missing.", form.LogText.Text);
                Assert.Contains(@"Rule learned: D:\ → E:\MMD", form.LogText.Text);
                Windows.Shot(form, "09-log-open");

                Windows.Press(form.LogCopy);
                Assert.Contains("2026-12-27 15:30:12 [Info] Located ikClut.x.", prompts.Clipboard);
                Assert.Equal("Copied. Paste it into your bug report.", form.Status.Text);

                Windows.Press(form.LogClear);
                Assert.Equal("", form.LogText.Text);
                Assert.Empty(workspace.Log.Entries());

                Windows.Press(form.LogToggle);
                Assert.False(form.LogText.Visible);
                Assert.Equal(height, form.Height);
                Assert.Equal(list, form.Fix.FileGrid.Height);
            });
        }

        [Theory]
        [InlineData(Strings.TraditionalChinese)]
        [InlineData(Strings.Japanese)]
        public void In_another_language_the_whole_window_speaks_it(string language)
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                IReadOnlyDictionary<string, string> words = Strings.Table(language);
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);

                Assert.Equal(words["Tab.Fix"], form.Tabs.TabPages[0].Text);
                Assert.Equal(words["Fix.AddFiles"], form.Fix.AddFiles.Text);
                Assert.Equal(words["Fix.Apply"], form.Fix.Apply.Text);
                Assert.Equal(words["Fix.Col.Old"], form.Fix.FileGrid.Columns[2].HeaderText);
                Assert.Equal(words["RowStatus.Missing"], Windows.Cell(form.Fix.FileGrid, 0, 0));
                Assert.Equal(words["PathKind.Model"], Windows.Cell(form.Fix.FileGrid, 0, 1));
                Assert.Equal(string.Format(words["Fix.Summary"], 8, 7, 6, 1), form.Fix.Summary.Text);
                Assert.Equal(string.Format(words["Dialog.Locate"], "ikClut.x"), prompts.LastTitle);
                Assert.DoesNotContain("Missing", string.Join(" ", Column(form.Fix.FileGrid, 0)));
                HeadingsFit(form);                               // these headings need more room than the English ones
                WordsFit(form);
                Windows.Shot(form, "10-main-" + language);
            }, setUp: s => s.Language = language);
        }

        [Fact]
        public void Closing_remembers_the_window_and_the_work_and_next_time_it_can_be_reopened()
        {
            FakeFileOps disk = DanceStory.Disk();
            var size = new System.Drawing.Size(0, 0);

            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                size = new System.Drawing.Size(form.MinimumSize.Width + 130, form.MinimumSize.Height + 70);
                form.Size = size;
            });

            Assert.Equal(new[] { size.Width, size.Height }, Settings.Load(disk, Start.Data).Window.Skip(2));
            SavedSession saved = new SessionStore(disk, Start.Data).Last();
            Assert.True(saved.ClosedProperly);
            Assert.Equal(2, saved.Projects.Count);

            // Next day: the window starts empty, with one button to get yesterday's work back.
            InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.Empty(prompts.Questions);                 // closed properly: no "bring back?" question
                Assert.Equal(0, form.Fix.ProjectGrid.RowCount);
                Assert.True(form.Fix.Reopen.Visible);

                Windows.Press(form.Fix.Reopen);
                Windows.Settle(form);

                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);
                Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", form.Fix.Summary.Text);
                Assert.Equal(OldMiku, form.Fix.SelectedRow.OriginalPath);
                Assert.False(form.Fix.Reopen.Visible);           // done its job
            });
        }

        [Fact]
        public void After_the_program_closed_unexpectedly_the_work_is_offered_back()
        {
            FakeFileOps disk = DanceStory.Disk();

            // Yesterday: work in progress, then the PC lost power (the window never closed).
            Workspace before = Start.Workspace(disk);
            before.Add(new[] { DanceStory.Pmm });
            before.Locate(before.Session.RowFor(OldClut), NewClut);

            InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.Contains("didn't close properly", prompts.Questions.Single());
                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);
                Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", form.Fix.Summary.Text);
            }, answers: prompts => prompts.YesNo.Enqueue(true));
        }

        [Fact]
        public void Declining_the_offer_starts_empty_and_does_not_ask_again()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace before = Start.Workspace(disk);
            before.Add(new[] { DanceStory.Pmm });

            InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.Single(prompts.Questions);
                Assert.Equal(0, form.Fix.ProjectGrid.RowCount);
                Assert.True(form.Fix.Reopen.Visible);            // still there if they change their mind
            }, answers: prompts => prompts.YesNo.Enqueue(false));

            InWindow(disk, (form, prompts, workspace) => Assert.Empty(prompts.Questions));
        }

        [Fact]
        public void Closing_during_a_search_stops_the_search_and_then_closes()
        {
            FakeFileOps disk = DanceStory.Disk();
            for (int i = 0; i < 300; i++) disk.AddFile(@"E:\Library\Pack" + (i / 10) + @"\file" + i + ".x");

            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);

                // A big library on a slow drive: the search is still in its first folder when the user gives up.
                using (var slowDrive = new System.Threading.ManualResetEventSlim(false))
                {
                    disk.OnList = folder => slowDrive.Wait(TimeSpan.FromSeconds(30));
                    prompts.Folders.Enqueue(@"E:\Library");
                    Windows.Press(form.Fix.SearchOther);
                    Assert.True(form.Shell.Busy);

                    Windows.Wait(() => form.Bar.Visible);        // after a moment the window shows it is working
                    Assert.True(form.CancelWork.Visible);
                    Assert.False(form.Fix.Apply.Enabled || form.Fix.AddFiles.Enabled || form.Fix.Locate.Enabled);
                    Windows.Shot(form, "11-searching");

                    form.Close();                                // the user presses the X while it is searching
                    Application.DoEvents();
                    Assert.True(form.Visible);                   // not yet: the search is told to stop first
                    slowDrive.Set();
                    Windows.Wait(() => form.IsDisposed || !form.Visible);
                }

                disk.OnList = null;
                Assert.False(form.Shell.Busy);
                Assert.Equal(0, workspace.Session.Count(RowStatus.Fixed));   // a stopped search uses nothing it saw
                Assert.True(new SessionStore(disk, Start.Data).Last().ClosedProperly);
            });
        }
    }
}
