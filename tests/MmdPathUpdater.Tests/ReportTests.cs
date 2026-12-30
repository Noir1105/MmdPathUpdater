using System;
using System.IO;
using MmdPathUpdater.IO;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>What is copied for a problem report: enough to find the cause, and not the user's name.</summary>
    public class ReportTests
    {
        [Theory]
        [InlineData(@"kept in C:\Users\mika\Projects\a.pmm", @"kept in C:\Users\***\Projects\a.pmm")]
        [InlineData(@"E:\MMD\Mika\Models", @"E:\MMD\***\Models")]                                    // a folder called after the user
        [InlineData(@"E:\MMD\Mikasa\Models", @"E:\MMD\Mikasa\Models")]                               // only looks like it
        [InlineData(@"C:\Users\mika is now E:\MMD.", @"C:\Users\*** is now E:\MMD.")]
        [InlineData(@"c:\users\someone else\b.pmm", @"c:\users\***\b.pmm")]                          // a project from another PC
        [InlineData(@"C:\Users\Public\b.pmm", @"C:\Users\Public\b.pmm")]
        [InlineData("Read dance.pmm: 5 files used, 4 missing.", "Read dance.pmm: 5 files used, 4 missing.")]
        [InlineData("", "")]
        public void The_Windows_user_name_is_hidden(string text, string expected)
        {
            string cleaned = Privacy.Clean(text, "mika", "");
            Assert.Equal(expected, cleaned);
            Assert.Equal(expected, Privacy.Clean(cleaned, "mika", "")); // cleaning twice changes nothing more
        }

        [Fact]
        public void A_name_with_special_characters_is_hidden_too()
        {
            Assert.Equal(@"E:\***\x.pmx", Privacy.Clean(@"E:\a.b (c)\x.pmx", "a.b (c)"));
        }

        [Fact]
        public void The_log_as_copied_for_a_report_does_not_hold_the_name_of_this_PCs_user()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var log = new ActivityLog();
            log.Say("Backup kept in " + home + @"\Projects");
            Assert.DoesNotContain(@"\" + Path.GetFileName(home), log.AsText(true));
            Assert.Contains(@"\***\Projects", log.AsText(true));
        }

        [Fact]
        public void Version_info_has_versions_and_settings_but_no_locations()
        {
            var disk = new FakeFileOps();
            disk.AddFile(@"C:\MMD\MikuMikuDance.exe");
            disk.AddFile(@"C:\MMD\MMEffect.dll");
            var pc = new FakeEnvironment();
            pc.Versions["MikuMikuDance.exe"] = "9.3.2.0 (64-bit)";
            var settings = new Settings();
            settings.MmdFolders.Add(@"C:\MMD");

            string text = VersionReport.Build(disk, pc, settings, 130);

            Assert.StartsWith("MMD Path Updater " + AppInfo.Version, text);
            Assert.Contains("MikuMikuDance: 9.3.2.0 (64-bit)", text);
            Assert.Contains("MikuMikuEffect: found, version unknown", text);
            Assert.Contains("Windows ", text);
            Assert.EndsWith("Display: 130%", text);
            Assert.DoesNotContain(@"\", text);
        }

        [Fact]
        public void Version_info_copes_with_a_PC_that_does_not_answer()
        {
            var disk = new FakeFileOps();
            Assert.Contains("MikuMikuDance: not set", VersionReport.Build(disk, new FakeEnvironment(), new Settings(), 100));

            disk.AddFile(@"C:\MMD\MikuMikuDance.exe");
            var settings = new Settings();
            settings.MmdFolders.Add(@"C:\MMD");
            string text = VersionReport.Build(disk, new FakeEnvironment { Refuses = true }, settings, 100);
            Assert.Contains("MikuMikuDance: found, version unknown", text);
            Assert.Contains("MikuMikuEffect: not found", text);
        }

        [Theory]
        [InlineData("10.0.26300", "Windows 11, build 26300")]
        [InlineData("10.0.19045", "Windows 10, build 19045")]
        [InlineData("6.3.9600", "Windows 8.1, build 9600")]
        [InlineData("6.1.7601", "Windows 7, build 7601")]
        public void Windows_is_called_by_the_name_people_know(string version, string expected)
            => Assert.Equal(expected, VersionReport.WindowsName(new Version(version)));

        [Fact]
        public void The_version_of_a_real_program_can_be_read()
        {
            // The program's own library, as built: a file that is certain to be there.
            string version = new WindowsEnvironment().FileVersion(typeof(AppInfo).Assembly.Location);
            Assert.StartsWith(AppInfo.Version, version);
        }

        [Fact]
        public void The_report_form_is_a_secure_web_page()
            => Assert.StartsWith("https://docs.google.com/forms/", AppInfo.ReportForm);
    }
}
