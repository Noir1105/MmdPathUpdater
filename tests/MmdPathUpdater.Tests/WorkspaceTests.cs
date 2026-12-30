using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// What the main screen does, tested without a screen. The story is the one from
    /// <see cref="RelocationSessionTests"/>: the project "dance", whose effects and music
    /// moved into E:\MMD and whose models moved into E:\MMD\Characters.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class WorkspaceTests : IDisposable
    {
        internal const string Data = @"C:\AppData\MmdPathUpdater";
        private const string Pmm = RelocationSessionTests.Pmm;
        private const string Emm = RelocationSessionTests.Emm;
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";
        private static readonly DateTime Now = new DateTime(2026, 12, 27, 15, 30, 12);

        public void Dispose() => Strings.Use(Strings.English);

        /// <summary>A workspace on a PC where the program has run before (so nothing is searched for at start).</summary>
        internal static Workspace Started(FakeFileOps disk, FakeEnvironment pc = null, Action<Settings> setUp = null)
        {
            if (!disk.FileExists(Data + @"\settings.json"))
            {
                var settings = new Settings { Language = Strings.English, CodePage = 932 };
                setUp?.Invoke(settings);
                settings.Save(disk, Data);
                disk.Log.Clear();
            }

            var workspace = new Workspace(disk, pc ?? new FakeEnvironment(), Data, () => Now);
            workspace.Writer.RetryDelayMs = 0;
            workspace.Start();
            return workspace;
        }

        private static PathRow Row(Workspace workspace, string fileName)
            => workspace.Session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        private static List<string> Said(Workspace workspace) => workspace.Log.Entries().Select(e => e.Text).ToList();

        private static string Picture(Workspace workspace)
            => string.Join("\n", workspace.Session.Rows.Select(r => r.OriginalPath + " | " + r.Status + " | " + r.NewPath + " | " + r.FixedBy));

        /// <summary>The user added the project and located one effect and the model: everything is fixed.</summary>
        private static Workspace Worked(FakeFileOps disk)
        {
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            workspace.Locate(Row(workspace, "miku.pmx"), NewMiku);
            return workspace;
        }

        // ---- Starting ------------------------------------------------------------------

        [Fact]
        public void The_very_first_run_finds_MMD_by_itself_and_later_runs_do_not_look_again()
        {
            var disk = new FakeFileOps().AddFile(@"C:\MMD\MikuMikuDance_v932x64\MikuMikuDance.exe");
            var pc = new FakeEnvironment();
            pc.OpenCommands.Add("\"C:\\MMD\\MikuMikuDance_v932x64\\MikuMikuDance.exe\" \"%1\"");

            var first = new Workspace(disk, pc, Data, () => Now);
            first.Start();

            Assert.Equal(new[] { @"C:\MMD\MikuMikuDance_v932x64" }, first.Settings.MmdFolders);
            Assert.Equal(new[] { @"C:\MMD\MikuMikuDance_v932x64" }, first.Session.Resolver.MmdFolders);
            Assert.True(disk.FileExists(Data + @"\settings.json"));        // so the next run knows
            Assert.Contains(Said(first), line => line.Contains(@"C:\MMD\MikuMikuDance_v932x64"));

            pc.AskedAbout.Clear();
            var second = new Workspace(disk, pc, Data, () => Now);
            second.Start();

            Assert.Empty(pc.AskedAbout);
            Assert.Equal(new[] { @"C:\MMD\MikuMikuDance_v932x64" }, second.Settings.MmdFolders);
        }

        [Fact]
        public void A_first_run_on_a_PC_without_MMD_simply_starts()
        {
            var workspace = new Workspace(new FakeFileOps(), new FakeEnvironment { Refuses = true }, Data, () => Now);
            workspace.Start();

            Assert.Empty(workspace.Settings.MmdFolders);
            Assert.False(workspace.CanApply);
            Assert.False(workspace.CanReopen);
            Assert.False(workspace.WasInterrupted);
        }

        [Fact]
        public void The_language_chosen_in_Settings_is_in_use_from_the_start()
        {
            var disk = new FakeFileOps();
            Started(disk, setUp: s => s.Language = Strings.TraditionalChinese);

            Assert.Equal(Strings.TraditionalChinese, Strings.Language);
        }

        [Fact]
        public void Starting_says_which_version_is_running()
        {
            Workspace workspace = Started(new FakeFileOps());
            Assert.Equal(new[] { AppInfo.Name + " " + AppInfo.Version + " started." }, Said(workspace));
        }

        // ---- Adding projects -----------------------------------------------------------

        [Fact]
        public void Adding_a_project_brings_its_effect_file_and_says_what_was_found()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);
            var progress = new List<WorkProgress>();

            AddOutcome outcome = workspace.Add(new[] { Pmm }, progress: progress.Add);

            Assert.Equal(new[] { Pmm, Emm }, outcome.Added.Select(p => p.FilePath));
            Assert.False(outcome.NothingFound);
            Assert.Equal(0, outcome.Unreadable);
            Assert.Equal(8, workspace.Session.Rows.Count);
            Assert.Contains("Read dance.pmm: 5 files used, 4 missing.", Said(workspace));
            Assert.Contains("Read dance.emm: 7 files used, 6 missing.", Said(workspace));

            Assert.All(progress, step => Assert.Equal("Reading projects...", step.Text));
            Assert.Contains(progress, step => step.Total == 2);
            Assert.True(disk.FileExists(Data + @"\session.json"));          // remembered straight away
        }

        [Fact]
        public void Adding_a_folder_takes_every_project_inside_it()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);

            AddOutcome outcome = workspace.Add(new[] { @"C:\MMD" });

            Assert.Equal(2, outcome.Added.Count);
            Assert.Equal(2, workspace.Session.Projects.Count);
        }

        [Fact]
        public void A_place_without_projects_adds_nothing_and_remembers_nothing()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);

            AddOutcome outcome = workspace.Add(new[] { @"E:\MMD\Effects", @"C:\nowhere\x.pmm", "nonsense", null });

            Assert.True(outcome.NothingFound);
            Assert.Empty(outcome.Added);
            Assert.Empty(workspace.Session.Projects);
            Assert.False(disk.FileExists(Data + @"\session.json"));
            Assert.Empty(disk.Log);
        }

        [Fact]
        public void A_project_already_in_the_list_is_not_added_twice()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });

            AddOutcome again = workspace.Add(new[] { Emm, Pmm });

            Assert.Empty(again.Added);
            Assert.Equal(2, again.AlreadyLoaded);
            Assert.False(again.NothingFound);
            Assert.Equal(2, workspace.Session.Projects.Count);
        }

        [Fact]
        public void A_project_that_cannot_be_read_is_listed_with_a_plain_reason()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            disk.AddFile(@"C:\MMD\Projects\old.pmm", new PmmBuilder { Magic = "Polygon Movie maker 0001" }.Build());
            Workspace workspace = Started(disk);

            AddOutcome outcome = workspace.Add(new[] { @"C:\MMD\Projects" });

            Assert.Equal(3, outcome.Added.Count);
            Assert.Equal(1, outcome.Unreadable);
            ProjectFile old = workspace.Session.Projects.Single(p => p.FileName == "old.pmm");
            Assert.Equal(ProblemCode.OldFormat, old.LoadProblem.Code);
            Assert.Contains(Said(workspace), line => line.StartsWith("old.pmm: ") && line.Contains(Strings.Get("Problem.OldFormat")));
        }

        [Fact]
        public void Reading_many_projects_can_be_stopped()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                AddOutcome outcome = workspace.Add(new[] { @"C:\MMD" }, cancel.Token);

                Assert.Empty(outcome.Added); // stopped before anything was read; and no failure
            }
        }

        [Fact]
        public void A_project_inside_the_MMD_folder_tells_the_program_where_MMD_is()
        {
            const string mmd = @"C:\Tools\MikuMikuDance_v932x64";
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = @"UserFile\Model\miku.pmd" });
            FakeFileOps disk = new FakeFileOps()
                .AddFile(mmd + @"\MikuMikuDance.exe")
                .AddFile(mmd + @"\UserFile\Model\miku.pmd")
                .AddFile(mmd + @"\UserFile\Projects\dance.pmm", pmm.Build());
            Workspace workspace = Started(disk);
            Assert.Empty(workspace.Settings.MmdFolders);

            workspace.Add(new[] { mmd + @"\UserFile\Projects\dance.pmm" });

            Assert.Equal(new[] { mmd }, workspace.Settings.MmdFolders);
            Assert.Equal(RowStatus.Ok, workspace.Session.Rows.Single().Status);   // no longer "Can't tell"
            Assert.Equal(new[] { mmd }, Settings.Load(disk, Data).MmdFolders);     // and remembered
        }

        [Fact]
        public void Removing_a_project_takes_it_off_the_list_without_touching_the_file()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            byte[] before = disk.Get(Emm);

            workspace.Remove(workspace.Session.Projects.Single(p => p.Type == ProjectType.Emm));
            workspace.Remove(null);

            Assert.Equal(new[] { Pmm }, workspace.Session.Projects.Select(p => p.FilePath));
            Assert.Equal(5, workspace.Session.Rows.Count);
            Assert.Equal(before, disk.Get(Emm));
            Assert.Contains("Removed dance.emm from the list.", Said(workspace));
        }

        // ---- Fixing --------------------------------------------------------------------

        [Fact]
        public void Locating_one_file_fixes_its_neighbours_and_the_log_says_how()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });

            Problem problem = workspace.Locate(Row(workspace, "ikClut.x"), NewClut);

            Assert.Null(problem);
            Assert.Equal(6, workspace.Session.Count(RowStatus.Fixed));
            List<string> said = Said(workspace);
            Assert.Contains("Located ikClut.x.", said);
            Assert.Contains(@"Rule learned: D:\ → E:\MMD", said);
            Assert.Contains("5 more files fixed by folder rules.", said);
            Assert.True(workspace.CanApply);
        }

        [Fact]
        public void A_located_file_that_is_not_there_becomes_a_Problem_row_and_is_explained()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });
            PathRow row = Row(workspace, "miku.pmx");

            Problem problem = workspace.Locate(row, @"E:\MMD\Nowhere\miku.pmx");

            Assert.Equal(ProblemCode.NewFileMissing, problem.Code);
            Assert.Equal(RowStatus.Problem, row.Status);
            Assert.Contains(Said(workspace), line => line.Contains(Strings.Get("Problem.NewFileMissing")));
            Assert.False(workspace.CanApply);
        }

        [Fact]
        public void A_fix_can_be_cleared_and_made_again()
        {
            Workspace workspace = Worked(RelocationSessionTests.Disk());
            PathRow row = Row(workspace, "miku.pmx");

            workspace.Clear(row);
            Assert.Equal(RowStatus.Missing, row.Status);

            workspace.Locate(row, NewMiku);
            Assert.Equal(RowStatus.Fixed, row.Status);
            workspace.Clear(null); // nothing selected: nothing happens
        }

        // ---- Searching -----------------------------------------------------------------

        [Fact]
        public void Searching_my_asset_folders_needs_a_folder_in_Settings()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });

            SearchOutcome outcome = workspace.SearchMine();

            Assert.True(outcome.NoFolders);
            Assert.Equal(0, workspace.Session.Count(RowStatus.Fixed));
        }

        [Fact]
        public void Searching_finds_the_missing_files_by_name_and_says_how_it_went()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });
            workspace.Settings.AssetFolders.Add(@"E:\MMD");   // set up after the project was added
            var progress = new List<WorkProgress>();

            SearchOutcome outcome = workspace.SearchMine(progress: progress.Add);

            Assert.False(outcome.NoFolders || outcome.NothingMissing || outcome.Cancelled);
            Assert.Equal(7, outcome.Found);
            Assert.Equal(0, outcome.StillMissing);
            Assert.Equal(7, outcome.FilesSeen);
            Assert.Contains(@"Searching E:\MMD", Said(workspace));
            Assert.Contains("Search finished: 7 files checked, 7 found, 0 still missing.", Said(workspace));
            Assert.Contains(Said(workspace), line => line.StartsWith("Rule learned: "));
            Assert.Equal("Searching... 7 files checked", progress.Last().Text);
            Assert.Equal(0, progress.Last().Total); // the end is not known beforehand
        }

        [Fact]
        public void Adding_a_project_searches_my_asset_folders_without_being_asked()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk(), setUp: s => s.AssetFolders.Add(@"E:\MMD"));

            AddOutcome outcome = workspace.Add(new[] { Pmm });

            Assert.NotNull(outcome.Search);
            Assert.Equal(7, outcome.Search.Found);
            Assert.Equal(0, outcome.Search.StillMissing);
            Assert.Equal(7, workspace.Session.Count(RowStatus.Fixed));
            Assert.Contains(@"Searching E:\MMD", Said(workspace));

            // Nothing left to look for: adding the same project again searches nothing.
            int lines = Said(workspace).Count;
            Assert.Null(workspace.Add(new[] { Pmm }).Search);
            Assert.Equal(lines, Said(workspace).Count);
        }

        [Fact]
        public void Without_asset_folders_adding_a_project_searches_nothing()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());

            AddOutcome outcome = workspace.Add(new[] { Pmm });

            Assert.Null(outcome.Search);
            Assert.Equal(7, workspace.Session.Count(RowStatus.Missing));
            Assert.DoesNotContain(Said(workspace), line => line.StartsWith("Searching"));
        }

        [Fact]
        public void Stopping_while_projects_are_added_keeps_what_was_read_and_searches_nothing()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk(), setUp: s => s.AssetFolders.Add(@"E:\MMD"));
            using (var cancel = new CancellationTokenSource())
            {
                AddOutcome outcome = workspace.Add(new[] { Pmm }, cancel.Token, step =>
                {
                    if (step.Total > 0) cancel.Cancel(); // the user presses Cancel while the first project is read
                });

                Assert.Single(outcome.Added);
                Assert.Null(outcome.Search);
                Assert.Equal(0, workspace.Session.Count(RowStatus.Fixed));
            }
        }

        [Fact]
        public void Locate_opens_where_the_file_most_likely_is()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });

            // Nothing is known yet, and of the old location only the drive is left: no suggestion.
            Assert.Null(workspace.WhereToStartLooking(Row(workspace, "miku.pmx")));
            Assert.Null(workspace.WhereToStartLooking(null));

            // The stage never moved, so a file that used to be beside it is looked for there.
            Assert.Equal(@"D:\Stages\Stage", workspace.WhereToStartLooking(Row(workspace, "stage.pmx")));

            // After one pick, the rule learned from it says where the other folders went ...
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            Assert.Equal(@"E:\MMD\Effects\ikClut", workspace.LastPickFolder);

            // ... the models are not under E:\MMD\Models (renamed), so the nearest folder above that exists is offered.
            Assert.Equal(@"E:\MMD", workspace.WhereToStartLooking(Row(workspace, "miku.pmx")));

            // With no file in mind, the last pick is the best guess.
            Assert.Equal(@"E:\MMD\Effects\ikClut", workspace.WhereToStartLooking(null));
        }

        [Fact]
        public void Locate_falls_back_on_the_first_asset_folder_that_exists()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });
            workspace.Settings.AssetFolders.Add(@"E:\Gone");
            workspace.Settings.AssetFolders.Add(@"E:\MMD\Characters");

            Assert.Equal(@"E:\MMD\Characters", workspace.WhereToStartLooking(Row(workspace, "miku.pmx")));
        }

        [Fact]
        public void With_nothing_missing_a_search_does_not_even_start()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);
            int lines = Said(workspace).Count;

            SearchOutcome outcome = workspace.Search(new[] { @"E:\MMD" });

            Assert.True(outcome.NothingMissing);
            Assert.Equal(lines, Said(workspace).Count);
            Assert.True(workspace.SearchMine().NothingMissing); // and no complaint about missing folders either
        }

        [Fact]
        public void A_search_that_is_stopped_uses_nothing_it_saw()
        {
            Workspace workspace = Started(RelocationSessionTests.Disk());
            workspace.Add(new[] { Pmm });
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                SearchOutcome outcome = workspace.Search(new[] { @"E:\MMD" }, cancel.Token);

                Assert.True(outcome.Cancelled);
                Assert.Equal(0, outcome.Found);
                Assert.Equal(0, workspace.Session.Count(RowStatus.Fixed));
                Assert.Contains("Search canceled.", Said(workspace));
            }

            // Searching again afterwards works as if the first attempt never happened.
            SearchOutcome second = workspace.Search(new[] { @"E:\MMD" });
            Assert.Equal(7, second.Found);
            Assert.Equal(7, second.FilesSeen);
        }

        [Fact]
        public void A_folder_can_be_remembered_for_next_time()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);

            Assert.True(workspace.RememberAssetFolder(@"E:\MMD"));
            Assert.False(workspace.RememberAssetFolder(@"e:\mmd\"));   // already there

            Assert.Equal(new[] { @"E:\MMD" }, Settings.Load(disk, Data).AssetFolders);
        }

        // ---- Preview and Apply ---------------------------------------------------------

        [Fact]
        public void Applying_saves_checks_reads_again_and_reports()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);
            Assert.Equal(new[] { @"C:\MMD\Projects\_MmdPathUpdater_backup" }, workspace.BackupFolders());
            var progress = new List<WorkProgress>();

            ApplyReport report = workspace.Apply(progress.Add);

            Assert.True(report.AllSaved);
            Assert.True(report.AnythingSaved);
            Assert.Equal(new[] { "dance.pmm", "dance.emm" }, report.Result.Items.Select(i => i.FileName));
            Assert.Equal(new[] { 4, 7 }, report.Result.Items.Select(i => i.Locations));
            Assert.Equal(0, report.StillMissing);
            Assert.Empty(report.Warnings);

            // The lists now show what is on disk: nothing missing, nothing left to apply.
            Assert.All(workspace.Session.Rows, row => Assert.Equal(RowStatus.Ok, row.Status));
            Assert.Contains(workspace.Session.Rows, row => row.OriginalPath == NewMiku);
            Assert.False(workspace.CanApply);

            Assert.Equal(new[] { "Saving dance.pmm...", "Saving dance.emm...", "Done." }, progress.Select(p => p.Text));
            Assert.Equal(new[] { 0, 1, 2 }, progress.Select(p => p.Done));
            Assert.All(progress, step => Assert.Equal(2, step.Total));

            List<string> said = Said(workspace);
            Assert.Contains("Saved and checked dance.pmm: 4 locations changed.", said);
            Assert.Contains("Saved and checked dance.emm: 7 locations changed.", said);
            Assert.Contains(@"Backup of dance.pmm kept in C:\MMD\Projects\_MmdPathUpdater_backup\2026-12-27 15.30.12", said);
        }

        [Fact]
        public void A_project_that_could_not_be_saved_keeps_its_fixes_so_trying_again_works()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);
            byte[] pmmBefore = disk.Get(Pmm);

            disk.FailWhen = (operation, path) => operation == "swap" && path == Pmm ? FakeFileOps.InUse() : null; // MMD has it open
            ApplyReport report = workspace.Apply();

            Assert.False(report.AllSaved);
            Assert.True(report.AnythingSaved);
            ApplyItem pmm = report.Result.Items.Single(i => i.FileName == "dance.pmm");
            Assert.Equal(ApplyOutcome.NotChanged, pmm.Outcome);
            Assert.Equal(ProblemCode.FileInUse, pmm.Problems.Single().Code);
            Assert.Equal(pmmBefore, disk.Get(Pmm));
            Assert.Contains(Said(workspace), line => line.StartsWith("dance.pmm: ") && line.Contains(Strings.Get("Problem.FileInUse")));
            Assert.True(workspace.CanApply);                                   // the .pmm's fixes are still chosen
            Assert.Equal(0, report.StillMissing);
            Assert.Equal(4, workspace.Preview().Single().Locations);           // exactly what is left to save

            disk.FailWhen = null;                                              // MMD was closed
            ApplyReport second = workspace.Apply();

            Assert.True(second.AllSaved);
            Assert.Equal(new[] { "dance.pmm" }, second.Result.Items.Select(i => i.FileName));
            Assert.All(workspace.Session.Rows, row => Assert.Equal(RowStatus.Ok, row.Status));
        }

        [Fact]
        public void With_nothing_fixed_applying_changes_nothing()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            disk.Log.Clear();

            ApplyReport report = workspace.Apply();

            Assert.Empty(report.Result.Items);
            Assert.False(report.AnythingSaved);
            Assert.False(report.AllSaved);
            Assert.Equal(7, report.StillMissing);
            Assert.DoesNotContain(disk.Log, line => line.Contains("dance."));
            Assert.Empty(workspace.BackupFolders());
        }

        [Fact]
        public void An_effect_file_naming_a_model_the_project_lacks_is_pointed_out_after_saving()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            EmmBuilder emm = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd1", @"C:\Elsewhere\ghost.pmx").Line("Acs2", @"D:\Effects\ikClut\ikClut.x")
                .Section("Effect").Line("Default", "none");
            disk.AddFile(Emm, emm.Build());
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);

            ApplyReport report = workspace.Apply();

            Assert.True(report.AllSaved);
            Assert.Equal(ProblemCode.UnknownModelInEffects, report.Warnings.Single().Code);
            Assert.Equal(Severity.Warning, report.Warnings.Single().Severity);
            Assert.Equal(2, report.StillMissing); // ghost.pmx and miku.pmx
        }

        // ---- Undo ----------------------------------------------------------------------

        [Fact]
        public void Undo_puts_the_originals_back_and_the_lists_follow()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            byte[] pmmOriginal = disk.Get(Pmm);
            byte[] emmOriginal = disk.Get(Emm);
            Workspace workspace = Worked(disk);
            workspace.Apply();
            Assert.NotEqual(pmmOriginal, disk.Get(Pmm));
            Assert.NotNull(workspace.LastUpdate());

            ApplyResult undone = workspace.Undo();

            Assert.Equal(2, undone.Count(ApplyOutcome.PutBack));
            Assert.Equal(pmmOriginal, disk.Get(Pmm));
            Assert.Equal(emmOriginal, disk.Get(Emm));
            Assert.Contains("Restored the original of dance.pmm.", Said(workspace));
            Assert.Contains("Restored the original of dance.emm.", Said(workspace));

            // The projects point at the old places again. The rules are still known, so the
            // same fixes are offered again at once, ready to apply or to clear.
            Assert.Equal(7, workspace.Session.Count(RowStatus.Fixed));
            Assert.Null(workspace.LastUpdate());
            Assert.Null(workspace.Undo()); // nothing more to undo
        }

        [Fact]
        public void Undo_leaves_a_project_alone_that_was_changed_since_unless_the_user_agrees()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            byte[] pmmOriginal = disk.Get(Pmm);
            Workspace workspace = Worked(disk);
            workspace.Apply();

            byte[] savedInMmd = new PmmBuilder { SoundPath = @"E:\MMD\Music\song.wav", SoundOn = true }.Build();
            disk.AddFile(Pmm, savedInMmd); // the user went on working in MMD and saved

            ApplyResult careful = workspace.Undo();
            ApplyItem pmm = careful.Items.Single(i => i.FileName == "dance.pmm");
            Assert.Equal(ProblemCode.ChangedOutside, pmm.Problems.Single().Code);
            Assert.Equal(savedInMmd, disk.Get(Pmm));

            ApplyResult agreed = workspace.Undo(evenIfChangedSince: true);
            Assert.Equal(ApplyOutcome.PutBack, agreed.Items.Single(i => i.FileName == "dance.pmm").Outcome);
            Assert.Equal(pmmOriginal, disk.Get(Pmm));
        }

        // ---- Noticing that MMD saved a project meanwhile --------------------------------

        [Fact]
        public void Coming_back_to_the_window_costs_nothing_when_no_project_changed()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);
            int reads = disk.Reads;
            disk.Log.Clear();

            Assert.False(workspace.TakeLook().AnythingChanged());
            Assert.False(workspace.TakeLook().AnythingChanged());

            Assert.Equal(reads, disk.Reads);       // only each file's size and time were looked at
            Assert.Empty(disk.Log);                // and nothing was written, not even the session
        }

        [Fact]
        public void A_project_saved_in_MMD_meanwhile_is_read_again_and_fixes_that_still_apply_are_kept()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);

            // In MMD the user removed the Diffusion accessory, added a new one, and saved.
            var edited = new PmmBuilder { SoundPath = Row(workspace, "song.wav").OriginalPath, SoundOn = true };
            edited.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = Row(workspace, "miku.pmx").OriginalPath });
            edited.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = Row(workspace, "stage.pmx").OriginalPath });
            edited.Accessories.Add(new PmmBuilder.Accessory { Name = "ikClut.x", Path = Row(workspace, "ikClut.x").OriginalPath });
            edited.Accessories.Add(new PmmBuilder.Accessory { Name = "glow.x", Path = @"C:\Downloads\glow\glow.x" });
            disk.AddFile(Pmm, edited.Build());

            Assert.Equal(1, workspace.RefreshChanged());

            Assert.Contains("dance.pmm was changed. Reloaded.", Said(workspace));
            Assert.Equal(RowStatus.Missing, Row(workspace, "glow.x").Status);          // new, and noticed
            Assert.Equal(RowStatus.Fixed, Row(workspace, "miku.pmx").Status);          // the pick is kept
            Assert.Equal(NewMiku, Row(workspace, "miku.pmx").NewPath);
            Assert.Equal(1, Row(workspace, "Diffusion.x").UsedCount);                  // now only in the .emm
            Assert.Equal(0, workspace.RefreshChanged());                               // once is enough

            // Saving afterwards works on the file as MMD left it.
            ApplyReport report = workspace.Apply();
            Assert.True(report.AllSaved);
            Assert.Equal(1, report.StillMissing);
        }

        [Fact]
        public void A_project_written_again_with_the_same_contents_is_looked_at_once_and_left_alone()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);
            string before = Picture(workspace);
            disk.Touch(Pmm);
            int reads = disk.Reads;

            Assert.Equal(0, workspace.RefreshChanged());
            Assert.Equal(reads + 1, disk.Reads);       // read once to compare...
            Assert.Equal(0, workspace.RefreshChanged());
            Assert.Equal(reads + 1, disk.Reads);       // ...and not again
            Assert.Equal(before, Picture(workspace));
        }

        [Fact]
        public void A_project_deleted_meanwhile_is_shown_as_missing_and_one_that_comes_back_is_read()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);
            byte[] pmm = disk.Get(Pmm);

            disk.RemoveFile(Pmm);
            Assert.Equal(1, workspace.RefreshChanged());
            Assert.Equal(ProblemCode.FileMissing, workspace.Session.Projects.Single(p => p.Type == ProjectType.Pmm).LoadProblem.Code);
            Assert.Equal(0, workspace.RefreshChanged());

            disk.AddFile(Pmm, pmm);
            Assert.Equal(1, workspace.RefreshChanged());
            Assert.True(workspace.Session.Projects.Single(p => p.Type == ProjectType.Pmm).CanBeChanged);
            Assert.Equal(7, workspace.Session.Count(RowStatus.Fixed));   // the fixes were kept throughout
        }

        [Fact]
        public void A_project_that_was_in_use_is_tried_again_each_time_the_window_comes_back()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);
            disk.FailWhen = (operation, path) => operation == "read" && path == Pmm ? FakeFileOps.InUse() : null;
            workspace.Add(new[] { Pmm });
            Assert.Equal(ProblemCode.FileInUse, workspace.Session.Projects.Single(p => p.Type == ProjectType.Pmm).LoadProblem.Code);

            Assert.Equal(0, workspace.RefreshChanged());   // still in use: no change, no fuss

            disk.FailWhen = null;                          // the other program let go
            Assert.Equal(1, workspace.RefreshChanged());
            Assert.True(workspace.Session.Projects.All(p => p.CanBeChanged));
            Assert.Equal(8, workspace.Session.Rows.Count);
        }

        [Fact]
        public void Reload_reads_everything_again_whatever_the_marks_say()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Worked(disk);
            int reads = disk.Reads;

            workspace.ReloadAll();

            Assert.Equal(reads + 2, disk.Reads);
            Assert.Equal(7, workspace.Session.Count(RowStatus.Fixed));
        }

        // ---- From one run to the next --------------------------------------------------

        [Fact]
        public void After_a_normal_close_the_last_session_can_be_reopened_but_is_not_pushed_on_the_user()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace first = Worked(disk);
            string before = Picture(first);
            first.Close();

            Workspace second = Started(disk);

            Assert.False(second.WasInterrupted);
            Assert.True(second.CanReopen);
            Assert.Empty(second.Session.Projects);

            int broughtBack = second.Reopen(second.LastSession);

            Assert.Equal(7, broughtBack);
            Assert.Equal(before, Picture(second));
            Assert.False(second.CanReopen);       // it is open now
            Assert.Contains("Last session reopened: 2 projects, 7 fixes restored.", Said(second));
        }

        [Fact]
        public void After_a_crash_the_work_is_offered_back_and_declining_is_remembered()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Worked(disk); // ...and the program stops without closing

            Workspace second = Started(disk);
            Assert.True(second.WasInterrupted);

            second.DeclineRestore();
            second.Close();

            Workspace third = Started(disk);
            Assert.False(third.WasInterrupted);   // not asked a second time
            Assert.True(third.CanReopen);         // but still there if wanted
        }

        [Fact]
        public void The_offer_after_a_crash_can_be_switched_off_in_Settings()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace first = Started(disk, setUp: s => s.RestoreSession = false);
            first.Add(new[] { Pmm });

            Workspace second = Started(disk);

            Assert.False(second.WasInterrupted);
            Assert.True(second.CanReopen);
        }

        [Fact]
        public void A_run_in_which_nothing_was_loaded_does_not_wipe_the_last_session()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Worked(disk).Close();

            Workspace idle = Started(disk);
            idle.RefreshChanged();
            idle.Search(new[] { @"E:\MMD" });
            idle.Close();

            Workspace next = Started(disk);
            Assert.True(next.CanReopen);
            Assert.Equal(7, next.Reopen(next.LastSession));
        }

        [Fact]
        public void Rules_are_there_next_time_and_fix_a_newly_added_project_at_once()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace first = Worked(disk);
            first.Close();

            Workspace second = Started(disk);
            Assert.Equal(2, second.Session.Rules.Count);
            Assert.All(second.Session.Rules, rule => Assert.True(rule.FromBefore && rule.LearnedFrom == RuleSource.You));

            AddOutcome outcome = second.Add(new[] { Pmm });

            Assert.Equal(7, outcome.FixedByRules);
            Assert.Contains("7 more files fixed by folder rules.", Said(second));
            Assert.Contains("Read dance.pmm: 5 files used, 0 missing.", Said(second));
        }

        [Fact]
        public void Rules_not_marked_Remember_are_gone_next_time()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace work = Worked(disk);
            foreach (MappingRule rule in work.Session.Rules.ToList()) work.SetRuleRemembered(rule, false);
            work.Close();

            Assert.Empty(Started(disk).Session.Rules);
        }

        [Fact]
        public void A_rule_is_kept_the_moment_it_is_learned()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            int rules = Worked(disk).Session.Rules.Count;                        // and then the PC is switched off
            Assert.Equal(rules, Settings.Load(disk, Data).Rules.Count);
        }

        [Fact]
        public void Rules_from_before_they_were_kept_by_themselves_survive_the_update_of_the_program()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace old = Worked(disk);
            foreach (MappingRule rule in old.Session.Rules) rule.Remember = false; // as an older version left them
            old.Close();
            Settings settings = Settings.Load(disk, Data);
            settings.KeepsRules = false;
            settings.Save(disk, Data);
            Assert.Empty(settings.Rules);

            Workspace updated = Started(disk);
            Assert.Equal(2, updated.Session.Rules.Count);
            Assert.All(updated.Session.Rules, rule => Assert.True(rule.Remember));
            Assert.Equal(7, updated.Add(new[] { Pmm }).FixedByRules);            // a new list, not "Reopen last session"

            // Only that once: what the user lets go of from now on stays gone.
            foreach (MappingRule rule in updated.Session.Rules.ToList()) updated.SetRuleRemembered(rule, false);
            updated.Close();
            Assert.Empty(Started(disk).Session.Rules);
        }

        [Fact]
        public void The_rule_from_a_wrong_pick_is_not_kept_unless_it_turns_out_right()
        {
            FakeFileOps disk = RelocationSessionTests.Disk().AddFile(@"E:\Wrong\ikClut.x");
            Workspace work = Started(disk);
            work.Add(new[] { Pmm });
            PathRow row = work.Session.Rows.Single(r => PathText.FileName(r.OriginalPath) == "ikClut.x");
            work.Locate(row, @"E:\Wrong\ikClut.x");
            Assert.Single(Settings.Load(disk, Data).Rules);
            work.Clear(row);
            Assert.Empty(Settings.Load(disk, Data).Rules);
            work.Locate(row, @"E:\Wrong\ikClut.x");                              // it was right after all
            Assert.Single(Settings.Load(disk, Data).Rules);
        }

        // ---- Trouble that must not stop the work ----------------------------------------

        [Fact]
        public void Not_being_able_to_save_settings_or_the_session_never_stops_the_work()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk);
            disk.FailWhen = (operation, path) => path.StartsWith(Data, StringComparison.OrdinalIgnoreCase) && operation != "read"
                ? new UnauthorizedAccessException("the folder is read-only") : null;

            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            workspace.RememberAssetFolder(@"E:\MMD");
            Assert.False(workspace.SaveSettings());
            workspace.Close();

            Assert.Equal(6, workspace.Session.Count(RowStatus.Fixed));
            Assert.Contains(Strings.Get("Log.SettingsNotSaved"), Said(workspace));
            Assert.Equal(Severity.Warning, workspace.Log.Entries().First(e => e.Text == Strings.Get("Log.SettingsNotSaved")).Level);
        }

        [Fact]
        public void The_program_can_tell_the_screen_that_MMD_is_running()
        {
            var pc = new FakeEnvironment();
            Workspace workspace = Started(new FakeFileOps(), pc);
            Assert.False(workspace.IsMmdRunning);

            pc.Running.Add(@"C:\MMD\MikuMikuDance.exe");
            Assert.True(workspace.IsMmdRunning);
        }

        [Fact]
        public void Everything_is_said_in_the_language_in_use()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            Workspace workspace = Started(disk, setUp: s => s.Language = Strings.TraditionalChinese);

            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);

            Assert.All(Said(workspace), line => Assert.Matches("[\u3400-\u9fff]", line));
        }
    }
}
