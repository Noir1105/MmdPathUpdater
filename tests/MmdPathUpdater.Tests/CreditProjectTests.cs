using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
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
    /// The .mcmp files of MMD Credit Manager, and what "Apply fixes" does for that program:
    /// one update, one Undo, and nothing changed but the folders. All made up and in memory.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class CreditProjectTests : IDisposable
    {
        public void Dispose() => Strings.Use(Strings.English);

        private static FakeFileOps Disk() => List.Disk().AddFile(Item.File, Item.Dance().Build());

        private static string TextAt(FakeFileOps disk, string file = Item.File) => Encoding.UTF8.GetString(disk.Get(file));

        private static PathRow Row(Workspace work, string fileName)
            => work.Session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        /// <summary>The dance project with its fixes chosen but not saved, and the .mcmp file in the list.</summary>
        private static Workspace Ready(FakeFileOps disk, Action<Settings> setUp = null, FakeEnvironment pc = null)
        {
            Workspace work = WorkspaceTests.Started(disk, pc, setUp);
            Assert.Equal(1, work.AddCreditProjects(new[] { Item.File }));
            work.Add(new[] { DanceStory.Pmm });
            Fix(work);
            return work;
        }

        private static void Fix(Workspace work)
        {
            work.Locate(Row(work, "ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x");
            work.Locate(Row(work, "miku.pmx"), @"E:\MMD\Characters\Miku\miku.pmx");
        }

        // ---- The file ------------------------------------------------------------------

        [Fact]
        public void One_kind_of_file_is_not_taken_for_the_other()
        {
            Assert.Equal(5, CreditDatabase.ReadProject(Item.Dance().Build()).Entries.Count);
            Assert.Null(CreditDatabase.Read(Item.Dance().Build()));
            Assert.Null(CreditDatabase.ReadProject(List.Dance().Build()));
        }

        [Fact]
        public void The_name_and_the_type_follow_only_where_the_folders_have_other_names()
        {
            string Moved(string path, string name, string type, string to)
            {
                CreditDatabase list = CreditDatabase.ReadProject(new Item().Add(path, name, type, "a", "b").Build());
                return list.Copy(list.Entries[0], to);
            }

            string text = Moved(@"D:\Stages\Big\Hall", @"Big\Hall", "Stages", @"E:\MMD\Stages\Big\Hall");
            Assert.Contains(@"<Path>E:\MMD\Stages\Big\Hall</Path>", text);
            Assert.Contains(@"<FileName>Big\Hall</FileName>", text);
            Assert.Contains("<Type>Stages</Type>", text);

            text = Moved(@"D:\Stages\Big\Hall", @"Big\Hall", "Stages", @"E:\Scenes & more\Large\Hall");
            Assert.Contains(@"<Path>E:\Scenes &amp; more\Large\Hall</Path>", text);
            Assert.Contains(@"<FileName>Large\Hall</FileName>", text);
            Assert.Contains("<Type>Scenes &amp; more</Type>", text);

            // A type the user made up, and a folder right on the drive, which has nothing above it.
            Assert.Contains("<Type>Mine</Type>", Moved(@"D:\Stages\Hall", "Hall", "Mine", @"E:\Scenes\Hall"));
            Assert.Contains("<Type>Stages</Type>", Moved(@"D:\Stages\Hall", "Hall", "Stages", @"E:\Hall"));
        }

        // ---- The list ------------------------------------------------------------------

        [Fact]
        public void Files_and_folders_are_added_and_the_tick_goes_on()
        {
            FakeFileOps disk = Disk().AddFile(Item.Folder + @"\2026\other.mcmp", new Item().Build())
                                     .AddFile(Item.Folder + @"\_MmdPathUpdater_backup\x\dance.mcmp", new Item().Build());
            Assert.True(new Settings().UpdateCreditProjects);                     // on from the start
            Workspace work = WorkspaceTests.Started(disk, null, s => s.UpdateCreditProjects = false);
            Assert.Equal(-1, work.AddCreditProjects(new[] { @"C:\MMD" }));
            Assert.False(work.Settings.UpdateCreditProjects);

            Assert.Equal(2, work.AddCreditProjects(new[] { Item.Folder }));       // not the backup
            Assert.True(Settings.Load(disk, WorkspaceTests.Data).UpdateCreditProjects);
            Assert.Equal(0, work.AddCreditProjects(new[] { Item.File }));
            Assert.Equal(2, work.Session.Credits.Files.Count);
        }

        [Fact]
        public void Reload_finds_new_files_but_not_the_ones_taken_off()
        {
            FakeFileOps disk = Disk().AddFile(Item.Folder + @"\other.mcmp", new Item().Build());
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.Folder });
            work.RemoveCreditProjects(work.Session.Credits.Files.Where(f => f.File.EndsWith("other.mcmp")));
            disk.AddFile(Item.Folder + @"\new.mcmp", new Item().Build());

            work.ReloadAll();
            Assert.Equal(new[] { "dance.mcmp", "new.mcmp" }, work.Session.Credits.Files.Select(f => PathText.FileName(f.File)));

            // And all of that is still so the next time.
            work.Close();
            Workspace next = WorkspaceTests.Started(disk);
            Assert.True(next.CanReopen);
            next.Reopen(next.LastSession);
            next.ReloadAll();
            Assert.Equal(2, next.Session.Credits.Files.Count);
            Assert.False(next.CanReopen);
        }

        [Fact]
        public void What_would_change_is_known_as_soon_as_a_fix_is_chosen()
        {
            Workspace work = WorkspaceTests.Started(Disk());
            work.AddCreditProjects(new[] { Item.File });
            CreditProject File() => work.Session.Credits.Files.Single();
            Assert.Equal("3 folders not found", Describe.Credits(File()));
            Assert.Contains(@"D:\Gone\Hat", Describe.CreditsTip(File()));
            Assert.False(work.CanApply);

            work.Add(new[] { DanceStory.Pmm });
            Fix(work);
            Assert.Equal("2 to update, 1 not found", Describe.Credits(File()));

            work.Clear(Row(work, "miku.pmx"));
            foreach (MappingRule rule in work.Session.Rules.ToList()) work.DeleteRule(rule);
            Assert.DoesNotContain(File().Moves, m => m.Name == "Miku");
            Assert.Single(work.Preview(), p => p.FileName == "dance.mcmp");

            work.SetUpdateCreditProjects(false);
            Assert.DoesNotContain(work.Preview(), p => p.FileName == "dance.mcmp");
        }

        [Fact]
        public void A_file_that_is_gone_or_something_else_says_so_and_is_left_alone()
        {
            FakeFileOps disk = Disk().AddFile(Item.Folder + @"\odd.mcmp", Encoding.UTF8.GetBytes("<html/>"));
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.Folder });
            Assert.Equal("Can't be read", Describe.Credits(work.Session.Credits.Files[1]));

            disk.DeleteFile(Item.File);
            work.RefreshChanged();
            Assert.Equal("File not found", Describe.Credits(work.Session.Credits.Files[0]));
            Assert.False(work.CanApply);
        }

        // ---- Apply and Undo -------------------------------------------------------------

        [Fact]
        public void Apply_updates_projects_mcmp_files_and_database_as_one_and_so_does_Undo()
        {
            FakeFileOps disk = Disk();
            byte[] pmm = disk.Get(DanceStory.Pmm);
            Workspace work = Ready(disk, s =>
            {
                s.CreditManagerFolder = List.Folder;
                s.UpdateDatabase = true;
            });
            Assert.Equal(new[] { "dance.pmm", "dance.emm", "dance.mcmp", "DataBase.xml" }, work.Preview().Select(p => p.FileName));
            Assert.Equal(3, work.BackupFolders().Count);

            ApplyReport report = work.Apply();
            Assert.Equal(new[] { 2, 3 }, report.Credits.Select(c => c.Changed));
            Assert.All(report.Credits, c => Assert.True(c.Updated));
            Assert.Equal(Item.DanceAfterwards(), TextAt(disk));                 // not one letter more
            Assert.Contains(@"<Path>E:\MMD\Characters\Miku</Path>", TextAt(disk, List.File));
            Assert.Contains(@"<Path>D:\Models\Miku</Path>", TextAt(disk, List.File)); // only added to
            Assert.False(work.CanApply);
            Assert.Equal("1 folder not found", Describe.Credits(work.Session.Credits.Files.Single()));

            Assert.Equal(4, work.LastUpdate().Entries.Count);
            Assert.All(work.Undo().Items, i => Assert.Equal(ApplyOutcome.PutBack, i.Outcome));
            Assert.Equal(pmm, disk.Get(DanceStory.Pmm));
            Assert.Equal(Item.Dance().Text(), TextAt(disk));
            Assert.Equal(List.Dance().Text(), TextAt(disk, List.File));
        }

        [Fact]
        public void The_database_is_tidied_when_Settings_says_so_and_left_alone_without_the_tick()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, s => s.CreditManagerFolder = List.Folder);
            Assert.False(work.Settings.UpdateDatabase);
            work.Apply();
            Assert.Equal(List.Dance().Text(), TextAt(disk, List.File));

            disk = Disk();
            work = Ready(disk, s =>
            {
                s.CreditManagerFolder = List.Folder;
                s.UpdateDatabase = s.TidyDatabase = true;
            });
            Assert.Equal(3, work.Apply().Credits.Last().Removed);
            Assert.DoesNotContain(@"D:\Models\Miku", TextAt(disk, List.File));
        }

        [Fact]
        public void A_file_added_after_the_fixes_were_saved_can_still_be_updated_as_an_update_of_its_own()
        {
            FakeFileOps disk = Disk();
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { DanceStory.Pmm });
            Fix(work);
            work.Apply();
            byte[] fixedPmm = disk.Get(DanceStory.Pmm);

            work.AddCreditProjects(new[] { Item.File });
            Assert.True(work.CanApply);
            ApplyReport report = work.Apply();
            Assert.Empty(report.Result.Items);
            Assert.True(report.AnythingSaved);
            Assert.Equal(Item.DanceAfterwards(), TextAt(disk));

            Assert.Equal(Item.File, work.LastUpdate().Entries.Single().File);
            work.Undo();
            Assert.Equal(Item.Dance().Text(), TextAt(disk));
            Assert.Equal(fixedPmm, disk.Get(DanceStory.Pmm));
        }

        [Fact]
        public void When_a_file_is_in_use_the_projects_are_saved_and_trying_again_finishes_the_same_update()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, s =>
            {
                s.CreditManagerFolder = List.Folder;
                s.UpdateDatabase = true;
            });
            disk.FailWhen = (operation, file) => operation == "swap" && (file == List.File || file == Item.File) ? FakeFileOps.InUse() : null;
            ApplyReport report = work.Apply();
            disk.FailWhen = null;
            Assert.True(report.AllSaved);
            Assert.All(report.Credits, c => Assert.Equal(ApplyOutcome.NotChanged, c.Item.Outcome));
            Assert.Equal(Item.Dance().Text(), TextAt(disk));

            Assert.True(work.CanApply);
            Assert.All(work.Apply().Credits, c => Assert.True(c.Updated));
            Assert.Equal(4, work.LastUpdate().Entries.Count);
            Assert.False(work.CanApply);
        }

        [Fact]
        public void A_file_that_cannot_be_read_any_more_when_saving_is_reported()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            disk.FailWhen = (operation, file) => operation == "read" && file == Item.File ? FakeFileOps.InUse() : null;
            CreditResult result = work.Apply().Credits.Single();
            disk.FailWhen = null;
            Assert.Equal(CreditState.CannotRead, result.State);
            Assert.False(result.Updated);
            work.RefreshChanged();                                              // closed over there: it can be read again
            Assert.True(work.CanApply);
        }

        [Fact]
        public void What_MMD_Credit_Manager_saved_in_the_meantime_is_kept()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            disk.AddFile(Item.File, Encoding.UTF8.GetBytes(Item.Dance().Text().Replace("作者D", "作者X")));
            work.Apply();
            Assert.Equal(Item.DanceAfterwards().Replace("作者D", "作者X"), TextAt(disk));
        }

        [Fact]
        public void The_warning_about_MMD_Credit_Manager_only_comes_when_a_file_of_its_would_change()
        {
            var pc = new FakeEnvironment();
            pc.Running.Add(List.Exe);
            Workspace work = Ready(Disk(), s => s.CreditManagerFolder = List.Folder, pc);
            Assert.True(work.CreditManagerInTheWay);
            work.SetUpdateCreditProjects(false);
            Assert.False(work.CreditManagerInTheWay);
            work.SetUpdateDatabase(true);
            Assert.True(work.CreditManagerInTheWay);
        }

        [Fact]
        public void Its_old_backups_can_be_cleaned_up_too()
        {
            FakeFileOps disk = Disk().AddFile(SafeWriter.BackupRootFor(Item.File) + @"\2026-01-01 10.00.00\dance.mcmp", new byte[10]);
            Workspace work = WorkspaceTests.Started(disk);
            work.AddCreditProjects(new[] { Item.File });
            Assert.Equal(1, work.PlanCleanup().Count(CleanupMode.AllButLastUpdate));
        }

        // ---- Real ones, if there are some in samples --------------------------------------

        /// <summary>
        /// Items in MMD's own folder, with the settings MMD Credit Manager really has. Everything is
        /// where the file says, so nothing may look moved, although a stage in the asset folders has
        /// a UserFile folder as well.
        /// </summary>
        [Fact]
        public void Items_of_real_files_in_MMDs_own_folder_have_not_moved()
        {
            const string mmd = @"C:\MMD\MikuMikuDance";
            string setup = SampleFilesTests.SampleFiles("Setting.xml").FirstOrDefault();
            foreach (string path in SampleFilesTests.SampleFiles(".mcmp"))
            {
                FakeFileOps disk = new FakeFileOps().AddFile(Item.File, File.ReadAllBytes(path)).AddFile(mmd + @"\MikuMikuDance.exe").AddFile(List.File, Made.Entries());
                if (setup != null) disk.AddFile(List.Folder + @"\Setting.xml", File.ReadAllBytes(setup));
                foreach (string place in CreditDatabase.ReadProject(File.ReadAllBytes(path)).Entries.Select(e => PathText.Normalize(e.Path)).Where(p => p.Length > 0))
                {
                    disk.AddFile((PathText.IsFull(place) ? place : mmd + "\\" + place) + @"\a.x");
                    if (!PathText.IsFull(place)) disk.AddFile(@"Q:\Assets\Stage\" + place + @"\b.x");
                }

                Workspace work = WorkspaceTests.Started(disk, null, s =>
                {
                    s.CreditManagerFolder = List.Folder;
                    s.MmdFolders.Add(mmd);
                    s.AssetFolders.Add(@"Q:\Assets");
                });
                work.AddCreditProjects(new[] { Item.File });
                Assert.True(work.CreditRows.Count == 0, "Items of a sample look moved.");
            }
        }

        /// <summary>Only reads. Nothing about the contents is written into the test's output.</summary>
        [Fact]
        public void Real_files_survive_a_move_with_only_the_folders_changed()
        {
            foreach (string path in SampleFilesTests.SampleFiles(".mcmp"))
            {
                byte[] original = File.ReadAllBytes(path);
                CreditDatabase before = CreditDatabase.ReadProject(original);
                Assert.True(before != null && before.Entries.Count > 0, "A sample .mcmp file was not understood.");
                Assert.True(before.Replace(new Dictionary<CreditEntry, string>()).SequenceEqual(original), "Not the same bytes.");

                // Pretend everything moved into a folder on another drive, and that all of it is there.
                FakeFileOps disk = new FakeFileOps().AddFile(Item.File, original);
                List<CreditEntry> withFolder = before.Entries.Where(e => PathText.IsFull(PathText.Normalize(e.Path))).ToList();
                foreach (CreditEntry entry in withFolder) disk.AddFolder(@"Q:\New" + entry.Path.Substring(2));

                Workspace work = WorkspaceTests.Started(disk);
                foreach (string drive in withFolder.Select(e => e.Path.Substring(0, 2)).Distinct(StringComparer.OrdinalIgnoreCase))
                    work.AddRule(drive, @"Q:\New");
                work.AddCreditProjects(new[] { Item.File });
                Assert.True(work.Apply().Credits.Single().Updated, "The changed copy did not pass the check.");

                CreditDatabase after = CreditDatabase.ReadProject(disk.Get(Item.File));
                for (int i = 0; i < before.Entries.Count; i++)
                {
                    CreditEntry was = before.Entries[i], now = after.Entries[i];
                    Assert.True(now.Path == (withFolder.Contains(was) ? @"Q:\New" + was.Path.Substring(2) : was.Path)
                                && now.Name == was.Name && now.Type == was.Type && now.Author == was.Author && now.Id == was.Id,
                                "Item " + i + " of a sample is not as intended.");
                }
            }
        }
    }
}
