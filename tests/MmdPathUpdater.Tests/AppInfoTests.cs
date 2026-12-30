using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>What the About page shows, and the version comparison behind "Check for updates".</summary>
    public class AppInfoTests
    {
        /// <summary>The top folder of the repository: the one holding the solution file.</summary>
        private static string RepositoryFolder()
        {
            string folder = AppDomain.CurrentDomain.BaseDirectory;
            while (folder != null && !File.Exists(Path.Combine(folder, "MmdPathUpdater.sln")))
                folder = Path.GetDirectoryName(folder);
            Assert.True(folder != null, "the solution file was not found above the test folder");
            return folder;
        }

        /// <summary>
        /// All the rest goes through IFileOps, which never touches a server (see NetworkPlaces). LogFile
        /// writes into the program's own folder; EnvironmentProbe reads the header of MMD's program.
        /// </summary>
        [Fact]
        public void Only_FileOps_uses_the_disk_directly()
        {
            var direct = new Regex(@"(?<![\w.])((System\.)?IO\.)?((File|Directory)\.(?!Extension)[A-Z]\w+\(|new (System\.IO\.)?(FileStream|FileInfo|DirectoryInfo)\()");
            var found = new System.Collections.Generic.List<string>();
            foreach (string file in Directory.GetFiles(Path.Combine(RepositoryFolder(), "src"), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains(@"\bin\") || file.Contains(@"\obj\")) continue;
                if (direct.IsMatch(File.ReadAllText(file))) found.Add(Path.GetFileName(file));
            }

            found.Sort(StringComparer.Ordinal);
            Assert.Equal(new[] { "EnvironmentProbe.cs", "FileOps.cs", "LogFile.cs" }, found);
        }

        // ---- The version number --------------------------------------------------------

        [Fact]
        public void The_version_is_written_in_one_place_and_the_program_reports_exactly_that()
        {
            string props = File.ReadAllText(Path.Combine(RepositoryFolder(), "Directory.Build.props"));
            Match written = Regex.Match(props, @"<Version>([^<]+)</Version>");

            Assert.True(written.Success, "Directory.Build.props should hold the version number");
            Assert.Equal(written.Groups[1].Value.Trim(), AppInfo.Version);
            Assert.Matches(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$", AppInfo.Version);
        }

        [Fact]
        public void No_project_file_sets_a_version_of_its_own()
        {
            foreach (string project in Directory.GetFiles(RepositoryFolder(), "*.csproj", SearchOption.AllDirectories))
            {
                if (project.Contains(@"\bin\") || project.Contains(@"\obj\")) continue;
                Assert.False(Regex.IsMatch(File.ReadAllText(project), @"<(Version|AssemblyVersion|FileVersion|InformationalVersion)>"),
                    Path.GetFileName(project) + " sets its own version; the number belongs in Directory.Build.props only");
            }
        }

        [Theory]
        [InlineData("0.2.0", "0.1.0", true)]
        [InlineData("0.1.1", "0.1.0", true)]
        [InlineData("1.0.0", "0.9.9", true)]
        [InlineData("0.10.0", "0.9.0", true)]      // ten is more than nine: numbers, not letters
        [InlineData("v0.2.0", "0.1.0", true)]      // as release tags are written
        [InlineData("V1.0", "0.9.9", true)]
        [InlineData("1.0.0.1", "1.0.0", true)]
        [InlineData("1.0", "1.0.0", false)]        // the same version, written shorter
        [InlineData("0.1.0", "0.1.0", false)]
        [InlineData("0.1.0", "0.2.0", false)]
        [InlineData("0.1.0-beta", "0.1.0", false)]
        [InlineData("0.2.0-beta", "0.1.0", true)]
        [InlineData("0.2.0+abc123", "0.1.0", true)]
        [InlineData(" 0.2.0 ", "0.1.0", true)]
        public void A_later_version_is_recognised(string candidate, string current, bool newer)
        {
            Assert.Equal(newer, AppInfo.IsNewer(candidate, current));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("latest")]
        [InlineData("1.x")]
        [InlineData("1..2")]
        [InlineData("-1.0")]
        [InlineData("1.-2.0")]
        [InlineData("99999999999999999999.0")]
        [InlineData("<html>Not Found</html>")]
        [InlineData("v")]
        public void An_answer_that_is_not_a_version_never_claims_to_be_newer(string candidate)
        {
            Assert.False(AppInfo.IsNewer(candidate, "0.1.0"));
            Assert.False(AppInfo.IsNewer("0.2.0", candidate));
        }

        // ---- What About shows ----------------------------------------------------------

        [Fact]
        public void The_program_has_a_name_and_an_author()
        {
            Assert.False(string.IsNullOrWhiteSpace(AppInfo.Name));
            Assert.False(string.IsNullOrWhiteSpace(AppInfo.Author));
        }

        [Fact]
        public void The_newest_version_is_asked_for_at_the_project_page_the_program_links_to()
        {
            const string site = "https://github.com/";
            Assert.True(AppInfo.HasProjectPage);
            Assert.True(AppInfo.CanCheckForUpdates);
            Assert.StartsWith(site + AppInfo.AuthorOnGitHub + "/", AppInfo.ProjectPage);
            Assert.Equal("https://api.github.com/repos/" + AppInfo.ProjectPage.Substring(site.Length) + "/releases/latest", AppInfo.LatestReleaseAddress);
        }

        [Fact]
        public void Everyone_credited_in_the_program_is_also_in_the_notices_file()
        {
            string notices = File.ReadAllText(Path.Combine(RepositoryFolder(), "THIRD-PARTY-NOTICES.md"));

            Assert.NotEmpty(AppInfo.Credits);
            Assert.Equal(AppInfo.Credits.Length, AppInfo.Credits.Distinct().Count());

            foreach (string credit in AppInfo.Credits)
            {
                // "pmm-editor, PmmFileManager - hatoghx": the part before " - " names the projects.
                string projects = credit.Contains(" - ") ? credit.Substring(0, credit.IndexOf(" - ", StringComparison.Ordinal)) : credit;
                foreach (string project in projects.Split(','))
                    Assert.True(notices.Contains(project.Trim()), "THIRD-PARTY-NOTICES.md does not mention " + project.Trim());
            }
        }
    }
}
