using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using MmdPathUpdater.Formats;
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
    /// <summary>Folders and files on servers, which are never opened, and what happens when a drive or a folder cannot be read all of a sudden.</summary>
    [Collection(LanguageCollection.Name)]
    public class ServersAndDrivesTests : IDisposable
    {
        private const string Project = @"C:\MMD\Projects\show.pmm";

        public void Dispose() => Strings.Use(Strings.English);

        private static string TextAt(FakeFileOps disk, string file) => Encoding.UTF8.GetString(disk.Get(file));

        private static PathRow Row(Workspace work, string name) => work.Rows.Single(r => PathText.FileName(r.OriginalPath) == name);

        // ---- On a server -----------------------------------------------------------------

        [Fact]
        public void A_search_finds_the_copies_on_this_PC()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"\\stranger\s\Miku\miku.pmx", @"\\stranger\s\Rin\rin.pmx"))
                .AddFile(@"E:\MMD\Miku\miku.pmx").AddFile(@"E:\MMD\Rin\rin.pmx").AddFile(Item.File, Items(@"\\stranger\s\Hall")).AddFile(@"F:\Stages\Hall\hall.x");
            Workspace work = WorkspaceTests.Started(disk, null, s => s.AssetFolders.Add(@"F:\Stages"));
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });                          // which searches F:\Stages by itself
            Assert.Equal(@"F:\Stages\Hall", Row(work, "Hall").NewPath);
            Assert.Equal(RowStatus.Unknown, Row(work, "miku.pmx").Status);

            Assert.Equal(2, work.Search(new[] { @"E:\MMD" }).Found);
            Assert.Equal(@"E:\MMD\Miku\miku.pmx", Row(work, "miku.pmx").NewPath);
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void The_rules_are_tried()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"\\stranger\s\Miku\miku.pmx")).AddFile(@"E:\MMD\Miku\miku.pmx")
                .AddFile(Item.File, Items(@"\\stranger\s\Hall")).AddFile(@"E:\MMD\Hall\hall.x");
            Workspace work = WorkspaceTests.Started(disk);
            work.AddRule(@"\\stranger\s", @"E:\MMD");
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            Assert.Equal(@"E:\MMD\Miku\miku.pmx", Row(work, "miku.pmx").NewPath);
            Assert.Equal(@"E:\MMD\Hall", work.Session.Credits.Files.Single().Moves.Single().NewFolder);
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void A_file_kept_in_the_MMD_folder_is_still_found_there()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"\\nas\MMD\UserFile\Model\miku.pmx")).AddFile(@"C:\MMD\App\MikuMikuDance.exe")
                .AddFile(@"C:\MMD\App\UserFile\Model\miku.pmx");
            Workspace work = WorkspaceTests.Started(disk, null, s => s.MmdFolders.Add(@"C:\MMD\App"));
            work.Add(new[] { Project });
            Assert.Equal(RowStatus.Ok, Row(work, "miku.pmx").Status);
            work.RemoveMmdFolder(@"C:\MMD\App");
            Assert.Equal(RowStatus.Unknown, Row(work, "miku.pmx").Status);
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void What_is_left_out_of_the_database_is_told()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\Hall\hall.pmx")).AddFile(@"E:\MMD\Hall\hall.pmx")
                .AddFile(List.File, Entries(@"C:\Old\Hall", @"\\nas\s\Room", @"\\nas\s\Hat")).AddFile(List.Exe);
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.Add(new[] { Project });
            Assert.Equal(2, work.PlanCredits().NotChecked.Count);
            work.Locate(Row(work, "hall.pmx"), @"E:\MMD\Hall\hall.pmx");
            CreditResult done = work.Apply().Credits.Single();
            Assert.True(done.Updated);
            Assert.Equal(2, done.NotChecked);
            Assert.False(done.Unfinished);
            Assert.Empty(disk.AskedServers());
        }

        // ---- An interrupted update -------------------------------------------------------

        private class PowerCut : Exception
        {
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Finish_updating_follows_files_to_a_network_drive_and_tells_what_it_left_out(bool byRule)
        {
            string room = byRule ? @"C:\Old\Room" : @"\\stranger\s\Room";
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\Hall\hall.pmx")).AddFile(@"Z:\mmd\Hall\hall.pmx").AddFile(@"Y:\mmd\Room\room.x")
                .AddFile(Item.File, Items(@"C:\Old\Hall", room)).AddFile(List.File, Entries(@"C:\Old\Hall", room)).AddFile(List.Exe);
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Row(work, "hall.pmx"), @"Z:\mmd\Hall\hall.pmx");
            foreach (MappingRule rule in work.Session.Rules.ToList()) work.DeleteRule(rule);   // the file alone shows where its folder went
            if (byRule)
            {
                work.AddRule(@"C:\Old\Room", @"Y:\mmd\Room");
                work.SetRuleRemembered(work.Session.Rules.Single(), false);       // so that only that session knows it
            }

            disk.FailWhen = (operation, file) => operation == "swap" && file == Project ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => work.Apply());
            disk.FailWhen = null;

            Workspace next = WorkspaceTests.Started(disk);
            ApplyReport report = next.FinishUpdate(next.Unfinished());
            Assert.True(report.AllSaved);
            Assert.Equal(2, report.Credits.Count);
            foreach (CreditResult done in report.Credits)
            {
                Assert.True(done.Updated);
                Assert.Equal(byRule ? 2 : 1, done.Changed);
                Assert.Equal(byRule ? 0 : 1, done.NotChecked);
                Assert.Contains(@"<Path>Z:\mmd\Hall</Path>", TextAt(disk, done.File));
            }
        }

        [Fact]
        public void An_open_MMD_Credit_Manager_is_in_the_way_of_finishing_only_when_a_file_of_its_may_change()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\hall.pmx")).AddFile(@"E:\MMD\hall.pmx").AddFile(Item.File, Items(@"C:\Old"))
                .AddFile(List.File, Entries(@"C:\Old")).AddFile(List.Exe);
            var pc = new FakeEnvironment();
            Workspace work = WorkspaceTests.Started(disk, pc, s => s.CreditManagerFolder = List.Folder);
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Row(work, "hall.pmx"), @"E:\MMD\hall.pmx");
            disk.FailWhen = (operation, file) => operation == "swap" && file == Project ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => work.Apply());
            disk.FailWhen = null;

            Workspace next = WorkspaceTests.Started(disk, pc);
            Assert.False(next.CreditManagerInTheWayOf(next.Unfinished()));
            pc.Running.Add(List.Exe);
            Assert.True(next.CreditManagerInTheWayOf(next.Unfinished()));
            next.SetUpdateCreditProjects(false);
            Assert.False(next.CreditManagerInTheWayOf(next.Unfinished()));
            next.SetUpdateDatabase(true);
            Assert.True(next.CreditManagerInTheWayOf(next.Unfinished()));
        }

        // ---- A drive that goes away while fixes are applied ------------------------------

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_drive_that_goes_away_during_an_update_is_told_and_can_be_tried_again(bool all)
        {
            string hat = all ? @"F:\Mine\Hat" : @"E:\MMD\Hat";
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\Hall\hall.pmx")).AddFile(@"F:\Mine\Hall\hall.pmx").AddFile(hat + @"\hat.x")
                .AddFile(Item.File, Items(@"C:\Old\Hall", @"C:\Old\Hat", @"C:\Old\Gone"))
                .AddFile(List.File, Entries(@"C:\Old\Hall", @"C:\Old\Hat", @"C:\Old\Gone")).AddFile(List.Exe);
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Row(work, "hall.pmx"), @"F:\Mine\Hall\hall.pmx");
            if (!all) work.Locate(Row(work, "Hat"), hat);
            Assert.Equal(2, work.Session.Credits.Files.Single().Moves.Count);

            disk.FailWhen = (operation, file) =>
            {
                if (operation == "swap" && file == Project) disk.MoveFolder(@"F:\Mine", @"X:\Unplugged");
                return null;
            };
            ApplyReport report = work.Apply();
            disk.FailWhen = null;
            Assert.Equal(2, report.Credits.Count);
            foreach (CreditResult done in report.Credits)
            {
                Assert.Equal(all ? 2 : 1, done.Lost);
                Assert.Equal(done.IsDatabase ? 1 : 0, done.NotFound);             // Gone; for the .mcmp file it is in the list
                Assert.Equal(!all, done.Updated);
                Assert.True(done.Unfinished);
                Assert.False(done.NothingToDo);
            }

            Assert.True(work.CanApply);
            report = work.Apply();                                                // still unplugged
            Assert.All(report.Credits, done => Assert.True(done.Unfinished));

            disk.MoveFolder(@"X:\Unplugged", @"F:\Mine");
            report = work.Apply();
            Assert.Equal(2, report.Credits.Count);
            Assert.All(report.Credits, done => Assert.True(done.Updated && !done.Unfinished));
            foreach (string file in new[] { Item.File, List.File })
            {
                Assert.Contains(@"<Path>F:\Mine\Hall</Path>", TextAt(disk, file));
                Assert.Contains("<Path>" + hat + "</Path>", TextAt(disk, file));
            }

            Assert.False(work.CanApply);
        }

        [Fact]
        public void A_folder_that_got_another_new_place_does_not_count_as_lost()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\Hall\hall.pmx")).AddFile(@"F:\Mine\Hall\hall.pmx").AddFile(@"E:\Copy\Hall\hall.pmx")
                .AddFile(Item.File, Items(@"C:\Old\Hall")).AddFile(List.File, Entries(@"C:\Old\Hall")).AddFile(List.Exe);
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Row(work, "hall.pmx"), @"F:\Mine\Hall\hall.pmx");
            disk.FailWhen = (operation, file) =>
            {
                if (operation == "swap" && file == Project) disk.MoveFolder(@"F:\Mine", @"X:\Unplugged");
                return null;
            };
            Assert.All(work.Apply().Credits, done => Assert.Equal(1, done.Lost));
            disk.FailWhen = null;

            work.Locate(Row(work, "Hall"), @"E:\Copy\Hall");
            ApplyReport report = work.Apply();
            Assert.Equal(2, report.Credits.Count);
            foreach (CreditResult done in report.Credits)
            {
                Assert.True(done.Updated);
                Assert.Equal(0, done.Lost);
                Assert.False(done.Unfinished);
                Assert.Contains(@"<Path>E:\Copy\Hall</Path>", TextAt(disk, done.File));
            }
        }

        // ---- A folder Windows does not let us read ---------------------------------------

        [Fact]
        public void A_folder_that_cannot_be_read_does_not_count_as_empty()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Item.File, Items(@"C:\Old\Hall")).AddFile(@"C:\Old\Hall\a.x").AddFile(@"C:\Old\b.pmx")
                .AddFile(Project, Pmm(@"C:\Old\Hall\hall.pmx")).AddFile(@"E:\MMD\Hall\hall.pmx");
            disk.UnreadableFolders.Add(@"C:\Old\Hall");
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });
            work.Locate(Row(work, "hall.pmx"), @"E:\MMD\Hall\hall.pmx");
            Assert.Empty(work.Session.Credits.Files.Single().Moves);
        }

        [Fact]
        public void Nor_does_it_on_the_real_disk()
        {
            string folder = Path.Combine(Path.GetTempPath(), "mpu-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var ops = new WindowsFileOps();
            var info = new DirectoryInfo(folder);
            var no = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.ListDirectory, AccessControlType.Deny);
            try
            {
                Assert.True(ops.IsEmptyFolder(folder));
                DirectorySecurity rights = info.GetAccessControl();
                rights.AddAccessRule(no);
                info.SetAccessControl(rights);
                Assert.True(ops.FolderExists(folder));

                // An administrator may be let in all the same, as on the PC that runs the tests on GitHub.
                // Then the folder can be seen to be empty, and saying so is right.
                bool locked = false;
                try
                {
                    Directory.GetFiles(folder);
                }
                catch (UnauthorizedAccessException)
                {
                    locked = true;
                }

                Assert.Equal(!locked, ops.IsEmptyFolder(folder));
            }
            finally
            {
                DirectorySecurity rights = info.GetAccessControl();
                rights.RemoveAccessRule(no);
                info.SetAccessControl(rights);
                Directory.Delete(folder);
            }
        }
    }
}
