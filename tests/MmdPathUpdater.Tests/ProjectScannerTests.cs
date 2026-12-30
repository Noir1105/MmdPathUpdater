using System.Collections.Generic;
using MmdPathUpdater.IO;
using MmdPathUpdater.Tests.Mocks;
using Xunit;

namespace MmdPathUpdater.Tests
{
    public class ProjectScannerTests
    {
        private static FakeFileOps Disk()
        {
            return new FakeFileOps().AddFiles(
                @"C:\Projects\dance.pmm",
                @"C:\Projects\dance.emm",
                @"C:\Projects\alone.pmm",
                @"C:\Projects\notes.txt",
                @"C:\Projects\Old\Deeper\first.emm",
                @"C:\Projects\Old\Deeper\first.pmm",
                @"C:\Projects\_MmdPathUpdater_backup\2026-12-27 15.30.12\dance.pmm",
                @"C:\Elsewhere\solo.emm");
        }

        private const string Copy1 = @"C:\Projects\Backup_dance\(MMBackup)_dance_20261221_002233";
        private const string Copy2 = @"C:\Projects\Backup_dance\(MMBackup)_dance_crash_20261222_034504";

        private static FakeFileOps DiskWithAutoBackups()
            => Disk().AddFiles(Copy1 + ".pmm", Copy1 + ".emm", Copy1 + ".camfov", Copy2 + ".pmm",
                               @"C:\Projects\Backup_dance\by-hand.pmm");

        [Theory]
        [InlineData(@"C:\Projects")]                 // a folder that has them somewhere inside
        [InlineData(@"C:\Projects\dance.pmm")]       // a project by itself: they are looked up
        public void Copies_made_by_MMBackup_are_set_apart(string input)
        {
            var copies = new List<string>();
            List<string> found = ProjectScanner.Scan(DiskWithAutoBackups(), new[] { input }, autoBackups: copies);

            Assert.Equal(new[] { Copy1 + ".pmm", Copy1 + ".emm", Copy2 + ".pmm" }, copies);
            Assert.Contains(@"C:\Projects\dance.pmm", found);
            Assert.DoesNotContain(found, ProjectScanner.IsAutoBackup);

            // A copy somebody made by hand is an ordinary project.
            Assert.Equal(input == @"C:\Projects", found.Contains(@"C:\Projects\Backup_dance\by-hand.pmm"));
        }

        [Fact]
        public void Copies_the_user_picked_themselves_are_what_they_meant()
        {
            FakeFileOps disk = DiskWithAutoBackups();
            var copies = new List<string>();

            Assert.Equal(new[] { Copy1 + ".pmm", Copy1 + ".emm" }, ProjectScanner.Scan(disk, new[] { Copy1 + ".pmm" }, autoBackups: copies));
            Assert.Empty(copies);

            // Picked together with an ordinary project: that one copy stays, the others are asked about.
            List<string> found = ProjectScanner.Scan(disk, new[] { Copy1 + ".pmm", @"C:\Projects\dance.pmm" }, autoBackups: copies);
            Assert.Equal(4, found.Count);
            Assert.Equal(new[] { Copy2 + ".pmm" }, copies);

            // A folder that holds nothing else.
            copies.Clear();
            var only = new FakeFileOps().AddFiles(Copy1 + ".pmm", Copy2 + ".pmm");
            Assert.Equal(2, ProjectScanner.Scan(only, new[] { @"C:\Projects\Backup_dance" }, autoBackups: copies).Count);
            Assert.Empty(copies);
        }

        [Fact]
        public void A_project_file_brings_its_partner_of_the_same_name()
        {
            List<string> found = ProjectScanner.Scan(Disk(), new[] { @"C:\Projects\dance.pmm" });

            Assert.Equal(new[] { @"C:\Projects\dance.pmm", @"C:\Projects\dance.emm" }, found);
        }

        [Fact]
        public void Picking_the_effect_file_also_brings_the_project_and_lists_the_project_first()
        {
            List<string> found = ProjectScanner.Scan(Disk(), new[] { @"C:\Projects\dance.emm" });

            Assert.Equal(new[] { @"C:\Projects\dance.pmm", @"C:\Projects\dance.emm" }, found);
        }

        [Fact]
        public void A_file_without_a_partner_comes_alone()
        {
            Assert.Equal(new[] { @"C:\Projects\alone.pmm" }, ProjectScanner.Scan(Disk(), new[] { @"C:\Projects\alone.pmm" }));
            Assert.Equal(new[] { @"C:\Elsewhere\solo.emm" }, ProjectScanner.Scan(Disk(), new[] { @"C:\Elsewhere\solo.emm" }));
        }

        [Fact]
        public void A_folder_gives_every_project_inside_it_at_any_depth_but_not_our_own_safe_copies()
        {
            List<string> found = ProjectScanner.Scan(Disk(), new[] { @"C:\Projects" });

            Assert.Equal(new[]
            {
                @"C:\Projects\alone.pmm",
                @"C:\Projects\dance.pmm",
                @"C:\Projects\dance.emm",
                @"C:\Projects\Old\Deeper\first.pmm",
                @"C:\Projects\Old\Deeper\first.emm",
            }, found);
        }

        [Fact]
        public void Nothing_is_listed_twice_when_a_file_and_its_folder_are_both_added()
        {
            List<string> found = ProjectScanner.Scan(Disk(), new[] { @"C:\Projects\Old", @"C:\projects\old\deeper\FIRST.PMM" });

            Assert.Equal(new[] { @"C:\Projects\Old\Deeper\first.pmm", @"C:\Projects\Old\Deeper\first.emm" }, found);
        }

        [Fact]
        public void Other_files_and_things_that_are_not_there_are_quietly_skipped()
        {
            List<string> found = ProjectScanner.Scan(Disk(), new[]
            {
                @"C:\Projects\notes.txt", @"C:\Projects\gone.pmm", @"C:\Nowhere", "", null,
            });

            Assert.Empty(found);
        }

        [Fact]
        public void A_folder_that_cannot_be_opened_is_skipped_and_the_rest_is_still_found()
        {
            FakeFileOps disk = Disk();
            disk.UnreadableFolders.Add(@"C:\Projects\Old\Deeper");

            List<string> found = ProjectScanner.Scan(disk, new[] { @"C:\Projects" });

            Assert.Equal(new[] { @"C:\Projects\alone.pmm", @"C:\Projects\dance.pmm", @"C:\Projects\dance.emm" }, found);
        }
    }
}
