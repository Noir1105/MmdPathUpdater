using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using static MmdPathUpdater.Tests.Mocks.Made;
using Item = MmdPathUpdater.Tests.Mocks.CreditProjectBuilder;
using List = MmdPathUpdater.Tests.Mocks.CreditListBuilder;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The files of MMD Credit Manager in less usual circumstances: a drive that is unplugged, a
    /// pick that was wrong, an update that was cut short, and lists so long that speed matters.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class CreditCornersTests : IDisposable
    {
        private const string Project = @"C:\MMD\Projects\show.pmm";

        public void Dispose() => Strings.Use(Strings.English);

        private static PathRow Folder(Workspace work, string name) => work.CreditRows.Single(r => PathText.FileName(r.OriginalPath) == name);

        private static string TextAt(FakeFileOps disk, string file) => Encoding.UTF8.GetString(disk.Get(file));

        // ---- A folder chosen by hand -----------------------------------------------------

        [Fact]
        public void A_search_that_comes_by_itself_leaves_a_folder_chosen_by_hand_alone_while_its_drive_is_away()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(@"C:\Old\Hats\Hat", @"C:\Old\Stages\Hall"))
                .AddFile(@"F:\Mine\Hat\hat.x").AddFile(@"E:\MMD\Hats\Hat\hat.x").AddFile(@"E:\MMD\Stages\Hall\hall.x");
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Folder(work, "Hat"), @"F:\Mine\Hat");
            work.RememberAssetFolder(@"E:\MMD");

            disk.MoveFolder(@"F:\Mine", @"X:\Unplugged");
            work.ReloadAll();                                                     // searches E:\MMD; what it finds for Hall teaches a rule that fits Hat too
            Assert.Equal(@"E:\MMD\Stages\Hall", Folder(work, "Hall").NewPath);
            Assert.Equal(RowStatus.Missing, Folder(work, "Hat").Status);

            disk.MoveFolder(@"X:\Unplugged", @"F:\Mine");
            work.RefreshChanged();
            Assert.Equal(@"F:\Mine\Hat", Folder(work, "Hat").NewPath);
            Assert.Equal(FixedBy.You, Folder(work, "Hat").FixedBy);

            disk.MoveFolder(@"F:\Mine", @"X:\Unplugged");
            work.RefreshChanged();
            work.SearchMine();                                                    // asked for by the user: that is something else
            Assert.Equal(@"E:\MMD\Hats\Hat", Folder(work, "Hat").NewPath);
        }

        [Fact]
        public void Correcting_a_wrong_folder_does_not_keep_the_wrong_rule_for_next_time()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(@"C:\Old\Hall")).AddFile(@"E:\Wrong\Hall\a.x").AddFile(@"E:\Right\Hall\a.x");
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Folder(work, "Hall"), @"E:\Wrong\Hall");
            work.Locate(Folder(work, "Hall"), @"E:\Right\Hall");
            work.Close();
            Assert.Equal(new[] { @"E:\Right" }, WorkspaceTests.Started(disk).Session.Rules.Select(r => r.NewFolder));
        }

        [Fact]
        public void A_typed_rule_still_counts_for_a_folder_chosen_by_hand_after_a_restart()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(@"C:\Old\Hall")).AddFile(@"F:\Mine\Hall\a.x");
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Folder(work, "Hall"), @"F:\Mine\Hall");
            disk.MoveFolder(@"F:\Mine", @"G:\Moved");
            work.RefreshChanged();
            Assert.Equal(RowStatus.Missing, Folder(work, "Hall").Status);
            work.AddRule(@"C:\Old", @"G:\Moved");
            Assert.Equal(@"G:\Moved\Hall", Folder(work, "Hall").NewPath);
            work.Close();

            Workspace next = WorkspaceTests.Started(disk);
            next.Reopen(next.LastSession);
            Assert.Equal(@"G:\Moved\Hall", Folder(next, "Hall").NewPath);
            Assert.Equal(new[] { RuleSource.You, RuleSource.Typed }, next.Session.Rules.Select(r => r.LearnedFrom));
        }

        [Fact]
        public void A_search_also_settles_a_folder_chosen_by_hand_when_a_rule_learned_on_the_way_fits_it()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(@"C:\Old\Hall", @"C:\Old\Hat")).AddFile(@"F:\Mine\Hat\hat.x")
                .AddFile(@"E:\MMD\Hall\hall.x").AddFile(@"E:\MMD\Hat\hat.x");
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Folder(work, "Hat"), @"F:\Mine\Hat");
            disk.MoveFolder(@"F:\Mine", @"X:\Unplugged");
            work.RefreshChanged();
            Assert.Equal(2, work.Search(new[] { @"E:\MMD" }).Found);
            Assert.Equal(@"E:\MMD\Hat", Folder(work, "Hat").NewPath);
            Assert.Equal(0, work.CreditRows.Count(r => r.Status == RowStatus.Missing));
        }

        // ---- Updates before this one -----------------------------------------------------

        private class PowerCut : Exception
        {
        }

        [Fact]
        public void Finish_updating_respects_what_was_cleared_before_the_interruption()
        {
            string[] folders = { @"C:\Old\Hall", @"C:\Old\Room" };
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\Hall\hall.pmx")).AddFile(@"E:\MMD\Hall\hall.pmx").AddFile(@"E:\MMD\Room\room.pmx")
                .AddFile(Item.File, Items(folders)).AddFile(List.File, Entries(folders)).AddFile(List.Exe);
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(work.Session.Rows.Single(), @"E:\MMD\Hall\hall.pmx");
            work.Clear(Folder(work, "Room"));                                     // the rule was wrong about this one
            Assert.Equal(1, work.DatabaseChanges);

            disk.FailWhen = (operation, file) => operation == "swap" && file == Project ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => work.Apply());
            disk.FailWhen = null;
            Workspace next = WorkspaceTests.Started(disk);
            Assert.True(next.FinishUpdate(next.Unfinished()).AllSaved);
            foreach (string file in new[] { Item.File, List.File })
            {
                Assert.Contains(@"<Path>E:\MMD\Hall</Path>", TextAt(disk, file));
                Assert.DoesNotContain(@"<Path>E:\MMD\Room</Path>", TextAt(disk, file));
            }
        }

        /// <summary>The project was fixed in an earlier run, without MMD Credit Manager, and no rule was kept.</summary>
        private static FakeFileOps FixedBefore(string old, string now)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(old + @"\a.pmx")).AddFile(now + @"\a.pmx")
                .AddFile(Item.File, Items(old)).AddFile(List.File, Entries(old)).AddFile(List.Exe);
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { Project });
            work.Locate(work.Session.Rows.Single(), now + @"\a.pmx");
            Assert.True(work.Apply().AllSaved);
            foreach (MappingRule rule in work.Session.Rules.ToList()) work.DeleteRule(rule);
            work.Close();
            return disk;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void An_item_moved_earlier_is_found_although_its_empty_folder_was_left_behind(bool stillInUse)
        {
            FakeFileOps disk = FixedBefore(@"C:\Old\Hall", @"E:\MMD\Hall").AddFolder(@"C:\Old\Hall");
            if (stillInUse) disk.AddFile(@"C:\Old\Hall\readme.txt");
            Workspace work = WorkspaceTests.Started(disk);
            work.SetCreditManager(List.Folder);
            work.SetUpdateDatabase(true);
            work.Add(new[] { Project });
            Assert.Equal(stillInUse ? 0 : 1, work.DatabaseChanges);
            work.AddCreditProjects(new[] { Item.File });
            Assert.Equal(stillInUse ? 0 : 1, work.Session.Credits.Files.Single().Moves.Count);
            Assert.Equal(stillInUse ? 0 : 1, work.PlanCredits().ToAdd);

            if (!stillInUse) return;
            disk.RemoveFile(@"C:\Old\Hall\readme.txt");                           // the last file leaves, the folder stays
            Assert.True(work.TakeLook().AnythingChanged());
            work.RefreshChanged();
            Assert.Single(work.Session.Credits.Files.Single().Moves);
        }

        [Fact]
        public void Correcting_the_text_setting_also_corrects_what_the_backups_tell()
        {
            FakeFileOps disk = FixedBefore(@"C:\Old\初音ミク", @"E:\MMD\初音ミク");
            Workspace work = WorkspaceTests.Started(disk);
            Assert.True(work.SetCodePage(1252));
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            Assert.Single(work.Session.Credits.Files.Single().NotFound);
            Assert.True(work.SetCodePage(932));
            Assert.Empty(work.Session.Credits.Files.Single().NotFound);
            Assert.Equal(@"E:\MMD\初音ミク", work.Session.Credits.Files.Single().Moves.Single().NewFolder);
        }

        [Fact]
        public void MMD_is_found_by_itself_when_the_settings_file_is_lost_but_the_last_session_had_rules()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\a.pmx")).AddFile(@"C:\Tools\MMD\MikuMikuDance.exe");
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { Project });
            work.AddRule(@"C:\Old", @"E:\MMD");
            work.Close();
            string settings = disk.AllFiles.Single(f => PathText.FileName(f) == "settings.json");
            disk.RemoveFile(settings);

            var pc = new FakeEnvironment();
            pc.Running.Add(@"C:\Tools\MMD\MikuMikuDance.exe");
            var next = new Workspace(disk, pc, PathText.Folder(settings));
            next.Start();
            Assert.Equal(new[] { @"C:\Tools\MMD" }, next.Settings.MmdFolders);
            Assert.Single(next.Session.Rules);
        }

        // ---- The numbers on the screen ---------------------------------------------------

        [Fact]
        public void Update_database_now_brings_the_number_beside_the_tick_up_to_date()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(List.File, Entries(@"C:\Old\Hall")).AddFile(List.Exe).AddFile(@"E:\MMD\Hall\a.x");
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.AddRule(@"C:\Old", @"E:\MMD");
            Assert.Equal(1, work.DatabaseChanges);
            Assert.True(work.CanApply);
            Assert.Equal(ApplyOutcome.Updated, work.UpdateCredits(work.PlanCredits(), CreditMode.AddOnly).Outcome);
            Assert.Equal(0, work.DatabaseChanges);
            Assert.False(work.CanApply);
        }

        // ---- Speed -----------------------------------------------------------------------

        /// <summary>Counts how often something happens to one place on the pretend disk.</summary>
        private static Func<int> CountLists(FakeFileOps disk, string folder)
        {
            int count = 0;
            disk.OnList = f => count += PathText.Same(f, folder) ? 1 : 0;
            return () => count;
        }

        [Fact]
        public void One_action_searches_the_asset_folders_once()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(@"C:\Old\Gone")).AddFile(@"E:\MMD\Hall\a.x")
                .AddFile(Project, Pmm(@"C:\Old\gone.pmx"));
            void Set(Settings s)
            {
                s.AssetFolders.Add(@"E:\MMD");
                s.UpdateCreditProjects = false;
            }

            Workspace work = WorkspaceTests.Started(disk, null, Set);
            Func<int> searches = CountLists(disk, @"E:\MMD");
            work.AddCreditProjects(new[] { Item.File });                          // the tick goes on with it
            Assert.True(work.Settings.UpdateCreditProjects);
            Assert.Equal(1, searches());

            work.Add(new[] { PathText.Folder(Project) });
            Assert.Equal(2, searches());
            disk.AddFile(@"C:\MMD\Projects\new.pmm", Pmm(@"C:\Old\other.pmx"));
            work.ReloadAll();
            Assert.Equal(3, searches());
            work.ReloadAll();
            Assert.Equal(4, searches());
        }

        [Fact]
        public void Small_actions_do_not_read_the_database_again_unless_it_was_saved_meanwhile()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(List.File, Entries(@"C:\Old\Hall", @"C:\Old\Gone")).AddFile(List.Exe).AddFile(@"E:\MMD\Hall\a.x")
                .AddFile(@"C:\Old\Room\a.x").AddFile(@"E:\MMD\Room\a.x");
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.AddRule(@"C:\Old", @"E:\MMD");
            int reads = 0;
            disk.FailWhen = (operation, file) =>
            {
                if (operation == "read" && file == List.File) reads++;
                return null;
            };
            work.SetRuleOn(work.Session.Rules.Single(), false);
            Assert.Equal(0, work.DatabaseChanges);
            work.SetRuleOn(work.Session.Rules.Single(), true);
            Assert.Equal(1, work.DatabaseChanges);
            Assert.Equal(0, reads);

            disk.AddFile(List.File, Entries(@"C:\Old\Hall", @"E:\MMD\Hall"));      // saved in MMD Credit Manager
            work.TryAllRules();
            Assert.Equal(0, work.DatabaseChanges);
            Assert.Equal(1, reads);
        }

        private const string Setup = List.Folder + @"\Setting.xml";

        private static byte[] SetTo(string mmdFolder) => Encoding.UTF8.GetBytes("<Setting><FilePath>" + mmdFolder + "</FilePath></Setting>");

        // ---- The MMD folder set in MMD Credit Manager ------------------------------------

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_server_as_its_MMD_folder_does_not_make_items_look_moved(bool withAssets)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Setup, SetTo(@"\\nas\MMD")).AddFile(@"Z:\MMD\UserFile\Model\Miku\miku.pmx")
                .AddFile(Item.File, Items(@"UserFile\Model\Miku")).AddFile(List.File, Entries(@"UserFile\Model\Miku"))
                .AddFile(Project, Pmm(@"C:\Old\a.pmx")).AddFile(@"E:\MMD\a.pmx");
            byte[] items = disk.Get(Item.File), entries = disk.Get(List.File);
            Workspace work = WorkspaceTests.Started(disk, null, s =>
            {
                WithDatabase(s);
                s.MmdFolders.Add(@"Z:\MMD");
                if (withAssets) s.AssetFolders.Add(@"Z:\MMD");
            });

            work.AddCreditProjects(new[] { Item.File });
            Assert.Empty(work.CreditRows);
            Assert.Equal(0, work.DatabaseChanges);
            Assert.Empty(work.PlanCredits().NotChecked);

            // Nor does an update that is about something else change them.
            work.Add(new[] { Project });
            Assert.Null(work.Locate(work.Session.Rows.Single(), @"E:\MMD\a.pmx"));
            Assert.True(work.Apply().AllSaved);
            Assert.Equal(items, disk.Get(Item.File));
            Assert.Equal(entries, disk.Get(List.File));
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void A_server_as_its_MMD_folder_cannot_be_told_until_one_is_set_here()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Setup, SetTo(@"\\nas\MMD")).AddFile(@"Z:\MMD\UserFile\Model\Miku\miku.pmx").AddFile(@"Z:\MMD\MikuMikuDance.exe")
                .AddFile(Item.File, Items(@"UserFile\Model\Miku")).AddFile(List.File, Entries(@"UserFile\Model\Miku"));
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.AddCreditProjects(new[] { Item.File });
            Assert.True(work.CreditRows.Single().OnServer);
            Assert.Single(work.PlanCredits().NotChecked);

            Assert.True(work.AddMmdFolder(@"Z:\MMD"));
            Assert.Empty(work.CreditRows);
            Assert.Empty(work.PlanCredits().NotChecked);
            Assert.Empty(disk.AskedServers());
        }

        private const string Pack = @"E:\MMD\Stages\Castle";

        /// <summary>A stage that came with a UserFile folder of its own, as some do, in the asset folders; and MMD itself.</summary>
        private static FakeFileOps DiskWithPack(string item) => new FakeFileOps()
            .AddFile(Item.File, Items(item)).AddFile(List.File, Entries(item))
            .AddFile(Pack + @"\UserFile\Model\castle.pmx").AddFile(Pack + @"\UserFile\Accessory\lamp.x")
            .AddFile(@"C:\MMD\MikuMikuDance.exe").AddFile(@"C:\MMD\UserFile\Model\miku.pmd").AddFile(@"C:\MMD\UserFile\Accessory\negi.x");

        private static Workspace WithPack(FakeFileOps disk, params string[] mmdFolders)
        {
            Workspace work = WorkspaceTests.Started(disk, null, s =>
            {
                WithDatabase(s);
                s.MmdFolders.AddRange(mmdFolders);
                s.AssetFolders.Add(@"E:\MMD");
            });
            work.AddCreditProjects(new[] { Item.File });
            return work;
        }

        [Theory]
        [InlineData(@"UserFile\Model")]
        [InlineData(@"UserFile\Accessory")]
        public void A_folder_without_MMD_in_it_is_not_where_MMDs_own_items_start(string item)
        {
            // As in a real setup: MMD Credit Manager was given the folder of a project as its MMD folder.
            FakeFileOps disk = DiskWithPack(item).AddFile(Setup, SetTo(@"C:\Projects\dance")).AddFolder(@"C:\Projects\dance");
            byte[] items = disk.Get(Item.File);
            Workspace work = WithPack(disk, @"C:\MMD");

            Assert.Empty(work.CreditRows);                       // it is in the MMD folder set here
            Assert.Empty(work.Session.Rules);                    // and nothing wrong was learned
            Assert.Equal(0, work.DatabaseChanges);
            Assert.False(work.CanApply);
            Assert.Equal(items, disk.Get(Item.File));

            // Without one set here either, nobody knows where it is: it is not made up.
            Assert.Empty(WithPack(DiskWithPack(item).AddFile(Setup, SetTo(@"C:\Projects\dance"))).CreditRows);
        }

        [Fact]
        public void With_several_MMDs_an_item_belongs_to_the_one_that_has_it()
        {
            FakeFileOps disk = DiskWithPack(@"UserFile\Model\Miku").AddFile(Setup, SetTo(@"C:\Older"))
                .AddFile(@"C:\Older\MikuMikuDance.exe").AddFile(@"C:\Older\UserFile\Model\rin.pmd").AddFile(@"C:\MMD\UserFile\Model\Miku\miku.pmx");
            Assert.Empty(WithPack(disk, @"C:\Older", @"C:\MMD").CreditRows);

            // Nowhere: it is looked for from MMD Credit Manager's own MMD folder, as before.
            disk.RemoveFile(@"C:\MMD\UserFile\Model\Miku\miku.pmx");
            disk.MoveFolder(@"C:\MMD\UserFile\Model\Miku", @"C:\Bin");
            PathRow row = WithPack(disk, @"C:\MMD").CreditRows.Single();
            Assert.Equal(@"C:\Older\UserFile\Model\Miku", row.OriginalPath);
            Assert.Equal(RowStatus.Missing, row.Status);
        }

        [Fact]
        public void An_item_of_another_MMD_is_looked_for_in_MMDs_own_folder_before_the_asset_folders()
        {
            FakeFileOps disk = DiskWithPack(@"X:\OldPc\MMD\UserFile\Model\Miku")
                .AddFile(@"C:\MMD\UserFile\Model\Miku\miku.pmx").AddFile(Pack + @"\UserFile\Model\Miku\other.pmx");
            PathRow row = WithPack(disk, @"C:\MMD").CreditRows.Single();
            Assert.Equal(RowStatus.Fixed, row.Status);
            Assert.Equal(@"C:\MMD\UserFile\Model\Miku", row.NewPath);
        }

        [Fact]
        public void MMDs_standard_folders_are_never_taken_from_a_search_without_asking()
        {
            Workspace work = WithPack(DiskWithPack(@"X:\OldPc\MMD\UserFile\Model"), @"C:\MMD");
            PathRow row = work.CreditRows.Single();
            Assert.Equal(RowStatus.NeedsChoice, row.Status);
            Assert.Contains(Pack + @"\UserFile\Model", row.Candidates);
            Assert.Empty(work.Session.Rules);

            Assert.Null(work.Locate(row, @"C:\MMD\UserFile\Model"));
            Assert.Equal(@"C:\MMD\UserFile\Model", work.CreditRows.Single().NewPath);
        }

        [Fact]
        public void A_pack_that_moved_with_its_own_UserFile_folder_follows_its_rule()
        {
            Workspace work = WithPack(DiskWithPack(@"C:\Old\Castle\UserFile\Model"), @"C:\MMD");
            Assert.True(work.AddRule(@"C:\Old", @"E:\MMD\Stages"));
            Assert.Equal(Pack + @"\UserFile\Model", work.CreditRows.Single().NewPath);
        }

        /// <summary>The MMD folder set here may be another one than MMD Credit Manager's. A short location would then point to the wrong place.</summary>
        [Theory]
        [InlineData(@"C:\MMD", @"UserFile\Model\Hat")]
        [InlineData(@"\\nas\MMD", @"C:\MMD\UserFile\Model\Hat")]
        [InlineData(null, @"C:\MMD\UserFile\Model\Hat")]
        [InlineData(@"C:\MMD\UserFile", @"C:\MMD\UserFile\Model\Hat")] // MMD itself is not in there
        public void The_database_gets_a_short_location_only_under_its_own_MMD_folder(string own, string written)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(List.File, Entries(@"C:\Old\Hat")).AddFile(@"C:\MMD\UserFile\Model\Hat\hat.x")
                .AddFile(@"C:\MMD\MikuMikuDance.exe");
            if (own != null) disk.AddFile(Setup, SetTo(own));
            Workspace work = WorkspaceTests.Started(disk, null, s =>
            {
                WithDatabase(s);
                s.MmdFolders.Add(@"C:\MMD");
            });
            Assert.True(work.AddRule(@"C:\Old", @"C:\MMD\UserFile\Model"));
            Assert.Equal(written, work.PlanCredits().Moves.Single().NewPath);
        }

        [Fact]
        public void The_end_of_a_search_can_be_stopped_and_does_not_look_again_and_again()
        {
            const int count = 300;
            string[] old = Enumerable.Range(1, count).Select(i => @"C:\Old\P" + i + @"\Item" + i).ToArray();
            // An item kept relative to the MMD folder: each time the file is compared, that folder is looked up.
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(old.Concat(new[] { @"UserFile\Hat" }).ToArray())).AddFile(List.File, Entries())
                .AddFile(Setup, Encoding.UTF8.GetBytes(@"<Setting><FilePath>C:\MMD</FilePath></Setting>")).AddFile(@"C:\MMD\UserFile\Hat\hat.x").AddFile(@"C:\MMD\MikuMikuDance.exe");
            for (int i = 1; i <= count; i++) disk.AddFile(@"E:\MMD\Q" + i + @"\Item" + i + @"\a.x");
            Workspace work = WorkspaceTests.Started(disk, null, s => s.CreditManagerFolder = List.Folder);
            work.AddCreditProjects(new[] { Item.File });

            using (var stop = new CancellationTokenSource())
            {
                // The walk through the folders is over when it says so for the last time.
                SearchOutcome stopped = work.Search(new[] { @"E:\MMD" }, stop.Token, step => stop.Cancel());
                Assert.True(stopped.Cancelled);
                Assert.Equal(count, work.CreditRows.Count(r => r.Status == RowStatus.Missing));
            }

            int compared = 0;
            disk.FailWhen = (operation, file) =>
            {
                if (operation == "read" && file == Setup) compared++;
                return null;
            };
            SearchOutcome outcome = work.Search(new[] { @"E:\MMD" });
            Assert.InRange(compared, 1, 5);                                       // not once for every folder
            Assert.Equal(count, outcome.Found);
            Assert.Equal(0, outcome.StillMissing);
        }
    }
}
