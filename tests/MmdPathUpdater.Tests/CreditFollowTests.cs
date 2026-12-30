using System;
using System.Linq;
using System.Text;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using Item = MmdPathUpdater.Tests.Mocks.CreditProjectBuilder;
using List = MmdPathUpdater.Tests.Mocks.CreditListBuilder;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// How .mcmp files get into the list by themselves, and that nothing goes into them that is
    /// not certain: a wrong folder there means credit for the wrong author.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class CreditFollowTests : IDisposable
    {
        private const string Beside = @"C:\MMD\Projects\dance.mcmp";

        public void Dispose() => Strings.Use(Strings.English);

        private static FakeFileOps Disk() => List.Disk().AddFile(Item.File, Item.Dance().Build());

        private static FakeFileOps DiskWithNeighbour() => List.Disk().AddFile(Beside, Item.Dance().Build());

        private static void Known(Settings settings) => settings.CreditManagerFolder = List.Folder;

        private static string TextAt(FakeFileOps disk, string file = Item.File) => Encoding.UTF8.GetString(disk.Get(file));

        private static string[] Names(Workspace work) => work.Session.Credits.Files.Select(f => PathText.FileName(f.File)).ToArray();

        private static PathRow Row(Workspace work, string fileName)
            => work.Session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        private static void Fix(Workspace work)
        {
            work.Locate(Row(work, "ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x");
            work.Locate(Row(work, "miku.pmx"), @"E:\MMD\Characters\Miku\miku.pmx");
        }

        /// <summary>The dance project with its fixes chosen but not saved, and the .mcmp file in the list.</summary>
        private static Workspace Ready(FakeFileOps disk, Action<Settings> setUp = null)
        {
            Workspace work = WorkspaceTests.Started(disk, null, setUp);
            work.AddCreditProjects(new[] { Item.File });
            work.Add(new[] { DanceStory.Pmm });
            Fix(work);
            return work;
        }

        // ---- Found beside the projects ---------------------------------------------------

        [Theory]
        [InlineData(DanceStory.Pmm)]
        [InlineData(@"C:\MMD")]
        public void Files_beside_the_projects_come_along(string added)
        {
            Workspace work = WorkspaceTests.Started(DiskWithNeighbour(), null, Known);
            work.Add(new[] { added });
            Assert.Equal(new[] { "dance.mcmp" }, Names(work));
            Fix(work);
            Assert.Contains(work.Preview(), p => p.FilePath == Beside);

            work.Remove(work.Session.Projects.ToArray());                        // and leave with them
            Assert.Empty(Names(work));
        }

        [Fact]
        public void They_are_not_looked_for_without_MMD_Credit_Manager_or_without_the_tick()
        {
            Workspace work = WorkspaceTests.Started(DiskWithNeighbour());
            work.Add(new[] { DanceStory.Pmm });
            Assert.Empty(Names(work));
            Assert.False(work.UsesCreditManager);
            Assert.True(work.SetCreditManager(List.Folder));                     // chosen in Settings later
            work.LookForCredits();
            Assert.Single(Names(work));

            work = WorkspaceTests.Started(DiskWithNeighbour(), null, s =>
            {
                Known(s);
                s.UpdateCreditProjects = false;
            });
            work.Add(new[] { DanceStory.Pmm });
            Assert.Empty(Names(work));
            work.SetUpdateCreditProjects(true);
            Assert.Single(Names(work));
        }

        [Fact]
        public void One_taken_off_the_list_stays_off_and_one_the_user_added_stays_on()
        {
            FakeFileOps disk = DiskWithNeighbour().AddFile(@"C:\MMD\Projects\other.mcmp", new Item().Build());
            Workspace work = WorkspaceTests.Started(disk, null, Known);
            work.Add(new[] { DanceStory.Pmm });
            work.RemoveCreditProjects(work.Session.Credits.Files.Where(f => f.File.EndsWith("other.mcmp")));
            work.ReloadAll();
            Assert.Equal(new[] { "dance.mcmp" }, Names(work));
            work.Close();

            Workspace next = WorkspaceTests.Started(disk);
            disk.AddFile(@"C:\MMD\Projects\new.mcmp", new Item().Build());
            next.Reopen(next.LastSession);
            Assert.Equal(new[] { "dance.mcmp", "new.mcmp" }, Names(next));

            next.AddCreditProjects(new[] { Beside });                            // the user wants this one, projects or not
            next.Remove(next.Session.Projects.ToArray());
            Assert.Equal(new[] { "dance.mcmp" }, Names(next));
        }

        // ---- Projects that were fixed before --------------------------------------------

        /// <summary>The projects were fixed in an earlier run, when nobody thought of MMD Credit Manager. No rule was kept.</summary>
        private static FakeFileOps FixedBefore(bool undone = false)
        {
            FakeFileOps disk = Disk();
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { DanceStory.Pmm });
            Fix(work);
            Assert.True(work.Apply().AllSaved);
            if (undone) work.Undo();
            foreach (MappingRule rule in work.Session.Rules.ToList()) work.DeleteRule(rule);
            work.Close();
            return disk;
        }

        private static Workspace Later(FakeFileOps disk)
        {
            Workspace work = WorkspaceTests.Started(disk);
            Known(work.Settings);
            work.SetUpdateDatabase(true);
            work.Add(new[] { DanceStory.Pmm });
            work.AddCreditProjects(new[] { Item.File });
            Assert.Empty(work.Session.Rules);
            return work;
        }

        [Fact]
        public void The_backups_tell_where_things_went_in_earlier_updates()
        {
            FakeFileOps disk = FixedBefore();
            Workspace work = Later(disk);
            Assert.Equal(0, work.Session.Count(RowStatus.Missing));
            Assert.Equal(2, work.Session.Credits.Files.Single().Moves.Count);
            Assert.Equal(3, work.DatabaseChanges);
            Assert.True(work.CanApply);

            ApplyReport report = work.Apply();
            Assert.Equal(new[] { 2, 3 }, report.Credits.Select(c => c.Changed));
            Assert.Equal(Item.DanceAfterwards(), TextAt(disk));
            Assert.Equal(0, work.DatabaseChanges);
            Assert.False(work.CanApply);
            work.Undo();
            Assert.Equal(Item.Dance().Text(), TextAt(disk));
            Assert.Equal(List.Dance().Text(), TextAt(disk, List.File));
        }

        [Fact]
        public void The_database_alone_is_enough_for_Apply()
        {
            FakeFileOps disk = FixedBefore();
            Workspace work = WorkspaceTests.Started(disk);
            Known(work.Settings);
            work.Add(new[] { DanceStory.Pmm });
            Assert.False(work.CanApply);
            work.SetUpdateDatabase(true);
            Assert.True(work.CanApply);
            Assert.True(work.Apply().Credits.Single().Updated);
        }

        [Fact]
        public void An_update_that_was_undone_tells_nothing()
        {
            Workspace work = Later(FixedBefore(undone: true));
            Assert.Empty(work.Session.Credits.Files.Single().Moves);
            Assert.Equal(0, work.DatabaseChanges);
        }

        [Fact]
        public void A_project_rebuilt_since_its_backup_tells_nothing()
        {
            FakeFileOps disk = FixedBefore();
            disk.RemoveFile(DanceStory.Emm);
            var other = new PmmBuilder { SoundPath = @"E:\MMD\Music\song.wav", SoundOn = true };
            other.Models.Add(new PmmBuilder.Model { Name = "Other", Path = @"E:\MMD\Other\other.pmx" });
            other.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = @"E:\MMD\Characters\Miku\miku.pmx" });
            other.Accessories.Add(new PmmBuilder.Accessory { Name = "a.x", Path = @"E:\MMD\Effects\ikClut\ikClut.x" });
            other.Accessories.Add(new PmmBuilder.Accessory { Name = "b.x", Path = @"E:\MMD\Effects\Diffusion7\Diffusion.x" });
            disk.AddFile(DanceStory.Pmm, other.Build());
            Assert.Empty(Later(disk).Session.Credits.Files.Single().Moves);
        }

        [Fact]
        public void An_item_may_be_the_folder_above_the_one_with_the_model()
        {
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Name = "a", Path = @"C:\Old\Miku\pmx\a.pmx" });
            FakeFileOps disk = new FakeFileOps().AddFile(DanceStory.Pmm, pmm.Build()).AddFile(@"E:\New\Miku\pmx\a.pmx")
                .AddFile(Item.File, new Item().Add(@"C:\Old\Miku", "Miku", "Old", "a", "b").Build());
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { DanceStory.Pmm });
            work.Locate(Row(work, "a.pmx"), @"E:\New\Miku\pmx\a.pmx");
            foreach (MappingRule rule in work.Session.Rules.ToList()) work.SetRuleOn(rule, false);
            work.AddCreditProjects(new[] { Item.File });
            Assert.Equal(@"E:\New\Miku", work.Session.Credits.Files.Single().Moves.Single().NewFolder);
        }

        [Fact]
        public void A_ticked_database_with_nothing_to_change_is_in_the_results_too()
        {
            FakeFileOps disk = List.Disk().AddFile(List.File, new List().Build());
            Workspace work = Ready(disk, s =>
            {
                Known(s);
                s.UpdateDatabase = true;
            });
            CreditResult database = work.Apply().Credits.Single(c => c.IsDatabase);
            Assert.True(database.NothingToDo);
        }

        // ---- Folders the user shows by hand ----------------------------------------------

        /// <summary>No project says anything about these: two stages and a hat, all moved.</summary>
        private static FakeFileOps OnlyCredits()
            => List.Disk().AddFile(@"E:\MMD\Stages\Hall\hall.pmx").AddFile(@"E:\MMD\Stages\Room\room.pmx").AddFile(@"E:\MMD\Hats\Red hat\hat.x")
                .AddFile(Item.File, new Item().Add(@"C:\Old\Stages\Hall", "Hall", "Stages", "a", "b").Add(@"C:\Old\Stages\Room", "Room", "Stages", "c", "d")
                    .Add(@"C:\Old\Hats\Hat", "Hat", "Hats", "e", "f").Build());

        private static Workspace WithCredits(FakeFileOps disk, Action<Settings> setUp = null)
        {
            Workspace work = WorkspaceTests.Started(disk, null, setUp);
            work.AddCreditProjects(new[] { Item.File });
            return work;
        }

        private static PathRow Folder(Workspace work, string name) => work.CreditRows.Single(r => PathText.FileName(r.OriginalPath) == name);

        private static string[] Moved(Workspace work) => work.Session.Credits.Files.Single().Moves.Select(m => m.NewFolder).ToArray();

        [Theory]
        [InlineData(@"E:\MMD\Stages\Hall")]
        [InlineData(@"E:\MMD\Stages")]                                             // the folder it is in will do too
        public void A_folder_can_be_shown_by_hand_and_its_neighbours_follow(string picked)
        {
            FakeFileOps disk = OnlyCredits();
            Workspace work = WithCredits(disk);
            CreditProject file = work.Session.Credits.Files.Single();
            Assert.Equal(new[] { "Hall", "Room", "Hat" }, work.CreditRows.Select(r => PathText.FileName(r.OriginalPath)));
            Assert.All(work.CreditRows, r => Assert.Equal(RowStatus.Missing, r.Status));
            Assert.All(work.CreditRows, r => Assert.Equal(1, r.UsedCount));
            Assert.False(work.CanApply);

            Assert.Null(work.Locate(Folder(work, "Hall"), picked));
            Assert.Equal(FixedBy.You, Folder(work, "Hall").FixedBy);
            Assert.Equal(FixedBy.Rule, Folder(work, "Room").FixedBy);
            Assert.Equal(@"C:\Old\Hats\Hat", file.NotFound.Single());
            Assert.True(work.CanApply);                                          // no project needed

            work.Locate(Folder(work, "Hat"), @"E:\MMD\Hats\Red hat");            // has another name now
            Assert.Empty(file.NotFound);
            Assert.Equal(3, work.Apply().Credits.Single().Changed);
            Assert.Empty(work.CreditRows);
            string text = TextAt(disk);
            Assert.Contains(@"<Path>E:\MMD\Stages\Room</Path>", text);
            Assert.Contains(@"<Path>E:\MMD\Hats\Red hat</Path>", text);
            Assert.DoesNotContain(@"C:\Old", text);
        }

        [Fact]
        public void Asset_folders_are_searched_by_themselves()
        {
            Workspace work = WithCredits(OnlyCredits(), s => s.AssetFolders.Add(@"E:\MMD"));
            Assert.Equal(FixedBy.Search, Folder(work, "Hall").FixedBy);
            Assert.Equal(RowStatus.Fixed, Folder(work, "Room").Status);
            Assert.Equal(RowStatus.Missing, Folder(work, "Hat").Status);         // renamed: no search can know
            Assert.True(work.CanApply);

            // The same with the button, and in a folder that is not an asset folder.
            work = WithCredits(OnlyCredits());
            Assert.True(work.SearchMine().NoFolders);
            SearchOutcome outcome = work.Search(new[] { @"E:\MMD" });
            Assert.Equal(2, outcome.Found);
            Assert.Equal(1, outcome.StillMissing);
            Assert.False(outcome.NothingMissing);
        }

        [Fact]
        public void A_name_found_twice_is_left_to_the_user_but_a_folder_in_itself_is_not_twice()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, new Item().Add(@"C:\Old\Hall", "Hall", "Old", "a", "b").Add(@"C:\Old\Miku", "Miku", "Old", "c", "d").Build())
                .AddFile(@"E:\MMD\One\Hall\a.x").AddFile(@"E:\MMD\Two\Hall\a.x").AddFile(@"E:\MMD\Models\Miku\Miku\miku.pmx");
            Workspace work = WithCredits(disk, s => s.AssetFolders.Add(@"E:\MMD"));
            Assert.Equal(@"E:\MMD\Models\Miku", Folder(work, "Miku").NewPath);
            PathRow hall = Folder(work, "Hall");
            Assert.Equal(RowStatus.NeedsChoice, hall.Status);
            Assert.Equal(new[] { @"E:\MMD\One\Hall", @"E:\MMD\Two\Hall" }, hall.Candidates);
            Assert.Equal("(2 possible folders)", Describe.NewLocation(hall));
            work.Locate(hall, hall.Candidates[1]);
            Assert.Contains(@"E:\MMD\Two\Hall", Moved(work));
        }

        [Fact]
        public void A_fix_for_a_folder_can_be_cleared_changed_and_is_there_again_after_a_restart()
        {
            FakeFileOps disk = OnlyCredits().AddFile(@"E:\Other\Hall\hall.pmx");
            Workspace work = WithCredits(disk);
            work.Locate(Folder(work, "Hall"), @"E:\MMD\Stages\Hall");
            work.Locate(Folder(work, "Hall"), @"E:\Other\Hall");                 // a better idea, although the rule says otherwise
            Assert.Equal(@"E:\Other\Hall", Folder(work, "Hall").NewPath);
            work.Clear(Folder(work, "Room"));                                    // the rule was wrong about this one
            Assert.Equal(RowStatus.Missing, Folder(work, "Room").Status);
            work.Close();

            Workspace next = WorkspaceTests.Started(disk);
            next.Reopen(next.LastSession);
            Assert.Equal(@"E:\Other\Hall", Folder(next, "Hall").NewPath);
            Assert.Equal(FixedBy.You, Folder(next, "Hall").FixedBy);
            Assert.Equal(RowStatus.Missing, Folder(next, "Room").Status);

            next.TryAllRules();                                                  // the user asks for the rules
            Assert.Equal(@"E:\MMD\Stages\Room", Folder(next, "Room").NewPath);
        }

        [Fact]
        public void Showing_a_folder_again_switches_its_rule_back_on_and_a_wrong_pick_leaves_no_rule_behind()
        {
            Workspace work = WithCredits(OnlyCredits());
            Assert.NotNull(work.Locate(Folder(work, "Hall"), @"E:\Nowhere"));
            Assert.Empty(work.Session.Rules);
            work.Locate(Folder(work, "Hall"), @"E:\MMD\Stages\Hall");
            work.SetRuleOn(work.Session.Rules.Single(), false);
            Assert.Equal(RowStatus.Missing, Folder(work, "Room").Status);
            work.Locate(Folder(work, "Hall"), @"E:\MMD\Stages\Hall");
            Assert.Single(work.Session.Rules);
            Assert.Equal(RowStatus.Fixed, Folder(work, "Room").Status);

            work.Clear(Folder(work, "Room"));
            Assert.True(work.Session.Rules.Single().Remember);
            work.Clear(Folder(work, "Hall"));
            Assert.False(work.Session.Rules.Single().Remember);
            Assert.False(work.CanApply);
        }

        [Fact]
        public void A_folder_is_not_listed_when_a_file_in_the_list_stands_for_it()
        {
            Workspace work = WorkspaceTests.Started(Disk());
            work.AddCreditProjects(new[] { Item.File });
            work.Add(new[] { DanceStory.Pmm });
            Assert.Equal("Hat", PathText.FileName(work.CreditRows.Single().OriginalPath));
            Fix(work);
            Assert.Equal("Hat", PathText.FileName(work.CreditRows.Single().OriginalPath));

            work.SetUpdateCreditProjects(false);
            Assert.Empty(work.CreditRows);
        }

        // ---- MMD Credit Manager can go on working ----------------------------------------

        /// <summary>An entry the way MMD Credit Manager itself reads and writes it.</summary>
        public class DataBase
        {
            public string Path, Name, Type, Author;
            public bool Credit, Tree;
            public string ID, Other;
        }

        [Fact]
        public void Its_files_are_not_kept_open_and_new_entries_can_be_added_to_the_database()
        {
            using (var tree = new FakeAssetTree())
            {
                string old = System.IO.Path.Combine(tree.Root, "Old"), now = System.IO.Path.Combine(tree.Root, "New");
                tree.Add(@"New\Hall\hall.pmx", new byte[] { 1 });
                string database = tree.Add(@"Manager\DataBase.xml", new List().Add(old + @"\Hall", "Hall", "a", "b").Add(old + @"\Hat", "Hat", "c", "d").Build());
                string project = tree.Add(@"Videos\dance.mcmp", new Item().Add(old + @"\Hall", "Hall", "Old", "a", "b").Build());

                var ops = new WindowsFileOps();
                string data = System.IO.Path.Combine(tree.Root, "Data");
                new Settings { Language = Strings.English, CodePage = 932, CreditManagerFolder = System.IO.Path.GetDirectoryName(database), UpdateDatabase = true }.Save(ops, data);
                var work = new Workspace(ops, new FakeEnvironment(), data);
                work.Start();

                void NothingOpen()
                {
                    foreach (string file in new[] { database, project })
                        using (new System.IO.FileStream(file, System.IO.FileMode.Open, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None)) { }
                }

                NothingOpen();
                work.AddCreditProjects(new[] { project });
                NothingOpen();
                Assert.Null(work.Locate(work.CreditRows.Single(), now + @"\Hall"));
                work.Preview();
                NothingOpen();
                Assert.All(work.Apply().Credits, c => Assert.True(c.Updated));
                NothingOpen();

                // MMD Credit Manager reads all of it, adds a line and writes it back; and that is read here again.
                var format = new System.Xml.Serialization.XmlSerializer(typeof(System.Collections.Generic.List<DataBase>));
                System.Collections.Generic.List<DataBase> entries;
                using (var stream = System.IO.File.OpenRead(database)) entries = (System.Collections.Generic.List<DataBase>)format.Deserialize(stream);
                Assert.Equal(new[] { old + @"\Hall", old + @"\Hat", now + @"\Hall" }, entries.Select(e => e.Path));
                entries.Add(new DataBase { Path = now + @"\Clock", Name = "Clock", Type = "New", Author = "e", ID = "f", Other = "" });
                using (var stream = System.IO.File.Create(database)) format.Serialize(stream, entries);
                CreditPlan plan = work.PlanCredits();
                Assert.Equal(CreditState.Ready, plan.State);
                Assert.Equal(4, System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(database), "<Path>").Count);
            }
        }

        // ---- Nothing wrong gets written --------------------------------------------------

        [Fact]
        public void A_move_that_was_taken_back_is_forgotten()
        {
            FakeFileOps disk = Disk().AddFile(@"E:\Wrong\miku.pmx");
            Workspace work = WorkspaceTests.Started(disk, null, Known);
            work.Add(new[] { DanceStory.Pmm });
            work.Locate(Row(work, "miku.pmx"), @"E:\Wrong\miku.pmx");
            work.Apply();
            work.Undo();
            work.Clear(Row(work, "miku.pmx"));
            foreach (MappingRule rule in work.Session.Rules.ToList()) work.DeleteRule(rule);

            work.AddCreditProjects(new[] { Item.File });
            Assert.DoesNotContain(work.Session.Credits.Files.Single().Moves, m => m.Name == "Miku");
            Assert.DoesNotContain(work.PlanCredits().Moves, m => m.Name == "Miku");
        }

        [Theory]
        [InlineData(@"E:\Other\Hall\other.pmx", true)]
        [InlineData(@"E:\Other\Hall\gone.pmx", true)]                            // the same name, but the item's folder never moved
        [InlineData(@"E:\Other\Hall\other.pmx", false)]                          // the folder is gone, but this is someone else's file
        public void A_replacement_for_one_file_says_nothing_about_its_folder(string instead, bool folderThere)
        {
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = @"D:\Stages\Stage\gone.pmx" });
            FakeFileOps disk = new FakeFileOps().AddFile(DanceStory.Pmm, pmm.Build()).AddFile(instead).AddFile(Item.File, Item.Dance().Build());
            if (folderThere) disk.AddFile(@"D:\Stages\Stage\stage.pmx");
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.File });
            work.Add(new[] { DanceStory.Pmm });
            work.Locate(Row(work, "gone.pmx"), instead);
            Assert.Equal(RowStatus.Fixed, Row(work, "gone.pmx").Status);

            Assert.DoesNotContain(work.Session.Credits.Files.Single().Moves, m => m.Name == "Stage");
            work.Apply();
            Assert.Equal(Item.Dance().Text(), TextAt(disk));
        }

        [Fact]
        public void Apply_changes_nothing_that_the_preview_did_not_show()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            work.AddRule(@"D:\Gone", @"E:\MMD\Hats");
            Assert.Equal(2, work.Session.Credits.Files.Single().Moves.Count);
            work.Preview();

            disk.AddFolder(@"E:\MMD\Hats\Hat");                                  // turns up while the user reads the preview
            Assert.Equal(2, work.Apply().Credits.Single().Changed);
            Assert.Contains(@"<Path>D:\Gone\Hat</Path>", TextAt(disk));
            work.Preview();
            Assert.Equal("Hat", work.Session.Credits.Files.Single().Moves.Single().Name); // offered now
        }

        // ---- Nothing is passed over in silence --------------------------------------------

        [Fact]
        public void A_locked_file_is_reported_each_time_until_it_can_be_updated()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            disk.FailWhen = (operation, file) => operation == "read" && file == Item.File ? FakeFileOps.InUse() : null;
            Assert.False(work.Apply().Credits.Single().Updated);
            Assert.True(work.CanApply);
            Assert.Equal(CreditState.CannotRead, work.Apply().Credits.Single().State); // "Try again" while it is still locked
            disk.FailWhen = null;
            Assert.True(work.Apply().Credits.Single().Updated);
            Assert.Equal(Item.DanceAfterwards(), TextAt(disk));
            Assert.Equal(3, work.LastUpdate().Entries.Count);                    // one update, one Undo
            Assert.False(work.CanApply);
        }

        [Fact]
        public void Trying_again_after_it_was_done_by_hand_says_that_nothing_is_left_to_do()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            disk.FailWhen = (operation, file) => operation == "read" && file == Item.File ? FakeFileOps.InUse() : null;
            work.Apply();
            disk.FailWhen = null;
            disk.AddFile(Item.File, Encoding.UTF8.GetBytes(Item.DanceAfterwards()));
            Assert.True(work.Apply().Credits.Single().NothingToDo);
            Assert.False(work.CanApply);
        }

        [Fact]
        public void A_change_to_only_a_file_or_a_folder_is_noticed()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            CreditProject File() => work.Session.Credits.Files.Single();
            Assert.False(work.TakeLook().AnythingChanged());

            disk.AddFile(Item.File, new Item().Build());                         // saved in MMD Credit Manager
            Assert.True(work.TakeLook().AnythingChanged());
            work.RefreshChanged();
            Assert.Equal(0, File().Items);

            disk.AddFile(Item.File, Item.Dance().Build());
            work.RefreshChanged();
            Assert.False(work.TakeLook().AnythingChanged());
            Assert.Equal(2, File().Moves.Count);
            disk.MoveFolder(@"E:\MMD\Characters\Miku", @"E:\MMD\Elsewhere\Miku"); // moved on, in Explorer
            Assert.True(work.TakeLook().AnythingChanged());
            work.RefreshChanged();
            Assert.DoesNotContain(File().Moves, m => m.Name == "Miku");
        }

        [Fact]
        public void Items_inside_the_MMD_folder_follow_with_the_folder_from_Settings()
        {
            FakeFileOps disk = new FakeFileOps()
                .AddFile(Item.File, new Item().Add(@"UserFile\Model\Miku", "Miku", "Model", "a", "b").Build())
                .AddFile(@"C:\MMD\App\MikuMikuDance.exe").AddFolder(@"C:\MMD\App\UserFile\Characters\Miku");
            Workspace work = WorkspaceTests.Started(disk, null, s => s.MmdFolders.Add(@"C:\MMD\App"));
            work.AddRule(@"C:\MMD\App\UserFile\Model", @"C:\MMD\App\UserFile\Characters");
            work.AddCreditProjects(new[] { Item.File });
            Assert.False(work.KnowsCreditManager);
            Assert.True(work.Apply().Credits.Single().Updated);
            Assert.Contains(@"<Path>UserFile\Characters\Miku</Path>", TextAt(disk));
        }

        private sealed class PowerCut : Exception
        {
        }

        [Fact]
        public void Finishing_an_interrupted_update_includes_the_lists()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, s =>
            {
                Known(s);
                s.UpdateDatabase = true;
            });
            disk.FailWhen = (operation, file) => operation == "swap" && file == DanceStory.Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => work.Apply());

            Workspace next = WorkspaceTests.Started(disk);
            disk.FailWhen = (operation, file) => operation == "swap" && file == Item.File ? FakeFileOps.InUse() : null;
            ApplyReport report = next.FinishUpdate(next.Unfinished());
            Assert.True(report.AllSaved);
            Assert.Equal(new[] { false, true }, report.Credits.Select(c => c.Updated)); // the locked one is reported
            Assert.True(next.HasListsToFinish);

            disk.FailWhen = null;                                                // "Try again"
            Assert.True(next.FinishUpdate(null).Credits.First().Updated);
            Assert.False(next.HasListsToFinish);
            Assert.Equal(Item.DanceAfterwards(), TextAt(disk));
            Assert.Contains(@"<Path>E:\MMD\Characters\Miku</Path>", TextAt(disk, List.File));

            Assert.Equal(4, next.LastUpdate().Entries.Count);
            next.Undo();
            Assert.Equal(Item.Dance().Text(), TextAt(disk));
            Assert.Equal(List.Dance().Text(), TextAt(disk, List.File));
        }
    }
}
