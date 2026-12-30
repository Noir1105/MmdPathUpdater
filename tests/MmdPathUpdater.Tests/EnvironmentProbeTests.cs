using System.Collections.Generic;
using MmdPathUpdater.IO;
using MmdPathUpdater.Tests.Mocks;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// Finding MMD without being told where it is. A pretend PC and a pretend disk
    /// stand in for the real ones, so these tests never look at this computer.
    /// </summary>
    public class EnvironmentProbeTests
    {
        private const string Mmd = @"C:\MMD\MikuMikuDance_v932x64";
        private const string OtherMmd = @"E:\Tools\MMD_v931";

        private static FakeFileOps DiskWithMmdAt(params string[] folders)
        {
            var disk = new FakeFileOps();
            foreach (string folder in folders) disk.AddFile(folder + @"\MikuMikuDance.exe");
            return disk;
        }

        // ---- Each place it looks -------------------------------------------------------

        [Fact]
        public void MMD_running_right_now_is_found()
        {
            var pc = new FakeEnvironment();
            pc.Running.Add(Mmd + @"\MikuMikuDance.exe");

            Assert.Equal(new[] { Mmd }, EnvironmentProbe.FindMmd(pc, DiskWithMmdAt(Mmd)));
        }

        [Theory]
        [InlineData("\"C:\\MMD\\MikuMikuDance_v932x64\\MikuMikuDance.exe\" \"%1\"")]
        [InlineData("C:\\MMD\\MikuMikuDance_v932x64\\MikuMikuDance.exe %1")]
        [InlineData("  \"C:\\MMD\\MikuMikuDance_v932x64\\MIKUMIKUDANCE.EXE\"  ")]
        public void The_program_Windows_opens_projects_with_is_found(string command)
        {
            var pc = new FakeEnvironment();
            pc.OpenCommands.Add(command);

            Assert.Equal(new[] { Mmd }, EnvironmentProbe.FindMmd(pc, DiskWithMmdAt(Mmd)));
            Assert.Equal(new[] { ".pmm" }, pc.AskedAbout);
        }

        [Fact]
        public void A_copy_of_MMD_that_Windows_remembers_having_run_is_found()
        {
            var pc = new FakeEnvironment();
            pc.RecentlyRun.Add(OtherMmd + @"\MikuMikuDance.exe");
            pc.RecentlyRun.Add(@"C:\Windows\notepad.exe");

            Assert.Equal(new[] { OtherMmd }, EnvironmentProbe.FindMmd(pc, DiskWithMmdAt(OtherMmd)));
        }

        [Fact]
        public void A_project_kept_inside_the_MMD_folder_gives_it_away()
        {
            var pc = new FakeEnvironment();
            FakeFileOps disk = DiskWithMmdAt(Mmd);

            List<string> found = EnvironmentProbe.FindMmd(pc, disk, new[] { Mmd + @"\UserFile\Projects\Dance\dance.pmm" });

            Assert.Equal(new[] { Mmd }, found);
        }

        [Fact]
        public void A_project_kept_somewhere_else_finds_nothing_and_that_is_fine()
        {
            var found = EnvironmentProbe.FindMmd(new FakeEnvironment(), DiskWithMmdAt(Mmd), new[] { @"E:\Projects\dance.pmm" });
            Assert.Empty(found);
        }

        // ---- Being careful -------------------------------------------------------------

        [Fact]
        public void A_folder_is_only_reported_if_MMD_is_really_there()
        {
            var pc = new FakeEnvironment();
            pc.Running.Add(@"C:\Gone\MikuMikuDance.exe");                 // uninstalled since
            pc.OpenCommands.Add("\"C:\\AlsoGone\\MikuMikuDance.exe\" \"%1\"");
            pc.RecentlyRun.Add(OtherMmd + @"\MikuMikuDance.exe");

            Assert.Equal(new[] { OtherMmd }, EnvironmentProbe.FindMmd(pc, DiskWithMmdAt(OtherMmd)));
        }

        [Fact]
        public void Other_programs_that_open_projects_are_not_mistaken_for_MMD()
        {
            var pc = new FakeEnvironment();
            pc.OpenCommands.Add("\"C:\\Tools\\PmmViewer\\PmmViewer.exe\" \"%1\"");
            pc.RecentlyRun.Add(@"C:\Tools\MikuMikuMoving\MikuMikuMoving.exe");
            var disk = new FakeFileOps().AddFiles(@"C:\Tools\PmmViewer\PmmViewer.exe", @"C:\Tools\MikuMikuMoving\MikuMikuMoving.exe");

            Assert.Empty(EnvironmentProbe.FindMmd(pc, disk));
        }

        [Fact]
        public void Several_copies_are_all_listed_once_each_most_reliable_first()
        {
            var pc = new FakeEnvironment();
            pc.RecentlyRun.Add(OtherMmd + @"\MikuMikuDance.exe");
            pc.RecentlyRun.Add(Mmd.ToUpperInvariant() + @"\MIKUMIKUDANCE.EXE");  // the same copy, written differently
            pc.OpenCommands.Add("\"" + Mmd + "\\MikuMikuDance.exe\" \"%1\"");
            pc.Running.Add(Mmd + @"\MikuMikuDance.exe");

            List<string> found = EnvironmentProbe.FindMmd(pc, DiskWithMmdAt(Mmd, OtherMmd));

            Assert.Equal(new[] { Mmd, OtherMmd }, found);   // the running copy first
        }

        [Fact]
        public void Windows_refusing_to_answer_stops_nothing()
        {
            var pc = new FakeEnvironment { Refuses = true };
            FakeFileOps disk = DiskWithMmdAt(Mmd);

            // Every question fails, yet the project's own folder still gives the answer.
            List<string> found = EnvironmentProbe.FindMmd(pc, disk, new[] { Mmd + @"\UserFile\dance.pmm" });

            Assert.Equal(new[] { Mmd }, found);
            Assert.False(EnvironmentProbe.IsMmdRunning(pc));   // "cannot tell" must not get in the way
        }

        [Fact]
        public void Nonsense_from_Windows_is_ignored()
        {
            var pc = new FakeEnvironment();
            pc.OpenCommands.AddRange(new[] { null, "", "   ", "\"", "\"\"", "%1", "rundll32 shell32,OpenAs_RunDLL %1", "::::", "\"unclosed" });
            pc.RecentlyRun.AddRange(new[] { null, "", "MikuMikuDance.exe", @"\\", "C:" });

            Assert.Empty(EnvironmentProbe.FindMmd(pc, DiskWithMmdAt(Mmd)));
            Assert.Empty(EnvironmentProbe.FindMmd(pc, DiskWithMmdAt(Mmd), new[] { null, "", "dance.pmm", @"C:\" }));
        }

        [Fact]
        public void Looking_for_MMD_changes_nothing_on_disk()
        {
            var pc = new FakeEnvironment();
            pc.Running.Add(Mmd + @"\MikuMikuDance.exe");
            FakeFileOps disk = DiskWithMmdAt(Mmd);

            EnvironmentProbe.FindMmd(pc, disk, new[] { Mmd + @"\UserFile\dance.pmm" });

            Assert.Empty(disk.Log);
        }

        // ---- Is MMD running? -----------------------------------------------------------

        [Fact]
        public void The_program_can_tell_when_MMD_is_running()
        {
            var pc = new FakeEnvironment();
            Assert.False(EnvironmentProbe.IsMmdRunning(pc));

            pc.Running.Add(Mmd + @"\MikuMikuDance.exe");
            Assert.True(EnvironmentProbe.IsMmdRunning(pc));
        }

        // ---- Reading an "open with" command --------------------------------------------

        [Theory]
        [InlineData("\"C:\\Program Files\\MMD\\MikuMikuDance.exe\" \"%1\"", @"C:\Program Files\MMD\MikuMikuDance.exe")]
        [InlineData("C:\\MMD\\MikuMikuDance.exe \"%1\"", @"C:\MMD\MikuMikuDance.exe")]
        [InlineData("C:\\My Tools\\MMD\\MikuMikuDance.exe %1", @"C:\My Tools\MMD\MikuMikuDance.exe")]
        [InlineData("C:\\MMD\\MikuMikuDance.EXE", @"C:\MMD\MikuMikuDance.EXE")]
        [InlineData("notepad %1", "notepad")]
        [InlineData("", "")]
        [InlineData(null, "")]
        public void The_program_is_taken_out_of_an_open_with_command(string command, string expected)
        {
            Assert.Equal(expected, EnvironmentProbe.ProgramIn(command));
        }

        [Fact]
        public void The_text_setting_is_the_one_Windows_gives_to_older_programs()
        {
            Assert.Equal(System.Text.Encoding.Default.CodePage, EnvironmentProbe.TextSetting().CodePage);
        }
    }
}
