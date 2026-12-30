using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    /// A project made by someone else can name any server in the world. Merely asking Windows
    /// whether a file is there would contact it, so nothing on a server is ever asked about.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class NetworkPlacesTests : IDisposable
    {
        private const string Project = @"C:\Downloads\gift\gift.pmm";

        public void Dispose() => Strings.Use(Strings.English);

        [Theory]
        [InlineData(@"C:\MMD\a.pmx", null)]
        [InlineData(@"UserFile\Model\a.pmd", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        [InlineData(@"\\nas\mmd\a.pmx", "nas")]
        [InlineData(@"//nas/mmd/a.pmx", "nas")]
        [InlineData(@"\/nas\mmd\a.pmx", "nas")]
        [InlineData(@"  \\nas\mmd\a.pmx", "nas")]
        [InlineData(@"\\nas@8080\mmd\a.pmx", "nas@8080")]
        [InlineData(@"\\?\C:\MMD\a.pmx", null)]
        [InlineData(@"\\?\UNC\nas\mmd\a.pmx", "nas")]
        [InlineData(@"\\.\unc\nas\mmd\a.pmx", "nas")]
        [InlineData(@"\\?\GLOBALROOT\Device\Mup\nas\mmd", "?")]
        [InlineData(@"\\.\C:\MMD\a.pmx", null)]
        [InlineData(@"\\.\pipe\x", "?")]
        [InlineData(@"\\.\C:\..\UNC\nas\mmd\a.pmx", "?")]
        [InlineData(@"//./C:/MMD/../../UNC/nas/mmd/a.pmx", "?")]
        [InlineData(@"\\.\C:\.. \UNC\nas\mmd\a.pmx", "?")]
        [InlineData(@"\\?\UNC\nas\..\other\mmd\a.pmx", "?")]
        [InlineData(@"\\nas\..\other\a.pmx", "?")]
        [InlineData(@"\\..\nas\mmd\a.pmx", "?")]
        [InlineData(@"\??\UNC\nas\mmd\a.pmx", "?")]
        [InlineData(@"\??\C:\MMD\a.pmx", "?")]
        [InlineData(@"\\nas\mmd\Old\..\New\a.pmx", "nas")]
        public void The_server_is_recognised_however_it_is_written(string location, string server)
        {
            Assert.Equal(server, NetworkPlaces.ServerOf(location));
            Assert.Equal(server == null, NetworkPlaces.MayLookAt(location));
        }

        /// <summary>
        /// Windows tidies a location up before using it, so a location may end somewhere else than it
        /// seems to. Every way of writing one is tried here against what Windows makes of it
        /// (GetFullPath only works with the text: nothing is contacted).
        /// </summary>
        [Fact]
        public void No_way_of_writing_a_server_gets_past_the_ban()
        {
            string[] starts = { @"\\", @"\\.\", @"\\?\", @"//?/", @"//./", @"\/.\", @"\\.\\", @"\\.\C:\", @"\\?\C:\", @"//?/C:/", @"C:\", @"\??\C:\", @"\??\", @"\\nas\mmd\" };
            string[] middles = { "", @"..\", @"../", @"..\..\", @".\", @".. \", @"a\..\..\", @"...\", @"\" };
            string[] ends = { @"evil\share\a.pmx", @"UNC\evil\share\a.pmx", @"unc/evil/share/a.pmx", @"\evil\share\a.pmx", @"UNC\\evil\share\a.pmx" };
            int tried = 0;
            foreach (string location in from start in starts from middle in middles from end in ends select start + middle + end)
            {
                if (!NetworkPlaces.MayLookAt(location)) continue;
                string really;
                try
                {
                    really = Path.GetFullPath(location);
                }
                catch (Exception)
                {
                    continue; // nor can Windows use it
                }

                tried++;
                Assert.True(NetworkPlaces.ServerOf(really) == null, location + " is really " + really);
            }

            Assert.InRange(tried, 50, int.MaxValue);
        }

        /// <summary>A project from the internet that names strangers' servers in every kind of slot.</summary>
        private static FakeFileOps Gift()
        {
            var pmm = new PmmBuilder { SoundPath = @"\\stranger\s\song.wav", SoundOn = true };
            pmm.Models.Add(new PmmBuilder.Model { Name = "a", Path = @"\\stranger\s\a.pmx" });
            pmm.Models.Add(new PmmBuilder.Model { Name = "b", Path = @"\\?\UNC\other\s\b.pmx" });
            pmm.Models.Add(new PmmBuilder.Model { Name = "c", Path = @"\??\UNC\third\s\c.pmx" });
            pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "d.x", Path = @"\\stranger\s\d.x" });
            EmmBuilder emm = new EmmBuilder().Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd1", @"\\stranger\s\a.pmx")
                .Section("Effect").Line("Default", @"\\stranger\s\e.fx");
            return new FakeFileOps().AddFile(Project, pmm.Build()).AddFile(PathText.Folder(Project) + @"\gift.emm", emm.Build())
                .AddFile(PathText.Folder(Project) + @"\gift.mcmp", new Item().Add(@"\\stranger\s", "s", "x", "a", "b").Build())
                .AddFile(@"\\stranger\s\a.pmx").AddFile(@"E:\MMD\a.pmx").AddFile(@"C:\MMD\App\MikuMikuDance.exe");
        }

        private static PathRow Row(Workspace work, string location) => work.Session.Rows.Single(r => r.OriginalPath == location);

        [Fact]
        public void No_server_is_ever_contacted_whatever_is_done()
        {
            FakeFileOps disk = Gift().AddFile(@"C:\Here\mine.pmm", Pmm(@"C:\Old\x.pmx", @"\\stranger\s\a.pmx")).AddFile(@"E:\New\x.pmx")
                .AddFile(List.File, Entries(@"\\stranger\s", @"C:\Old")).AddFile(List.Exe);
            void Quiet(Workspace now, string after)
            {
                Assert.True(disk.AskedServers().Count == 0, after + ": " + string.Join(", ", disk.AskedServers()));
                foreach (PathRow row in now.Session.Rows.Where(r => r.OriginalPath.StartsWith(@"\") && r.NewPath == null))
                {
                    Assert.True(row.Status == RowStatus.Unknown && row.OnServer, after + ": " + row.OriginalPath + " is " + row.Status);
                    Assert.Equal(Strings.Get("Row.OnServer.Tip"), Describe.Tip(row));
                }
            }

            Workspace work = WorkspaceTests.Started(disk, null, s =>
            {
                WithDatabase(s);
                s.MmdFolders.Add(@"C:\MMD\App");
            });
            work.Add(new[] { Project, @"C:\Here\mine.pmm" });
            Assert.Equal(6, work.Session.Rows.Count(r => r.OnServer));
            Assert.Single(work.Session.Credits.Files);
            Quiet(work, "load");
            foreach (PathRow row in work.Rows) work.WhereToStartLooking(row);
            Quiet(work, "Locate");
            work.TakeLook().AnythingChanged();
            work.RefreshChanged();
            Quiet(work, "window activation");
            work.ReloadAll();
            Quiet(work, "Reload");
            work.AddRule(@"\\stranger\s", @"C:\Nowhere");
            work.TryAllRules();
            Quiet(work, "rules");
            work.Search(new[] { @"E:\MMD" });
            Assert.Equal(@"E:\MMD\a.pmx", Row(work, @"\\stranger\s\a.pmx").NewPath);
            Quiet(work, "search");
            work.Locate(Row(work, @"C:\Old\x.pmx"), @"E:\New\x.pmx");
            work.Preview();
            Assert.True(work.Apply().AllSaved);
            Quiet(work, "Apply");
            work.PlanCredits();
            work.PlanCleanup();
            work.BackupFoldersToOpen();
            work.VersionInfo(100);
            Quiet(work, "the rest");
            Assert.All(work.Undo().Items, i => Assert.Empty(i.Problems));
            Quiet(work, "Undo");
            work.Close();

            Workspace next = WorkspaceTests.Started(disk);
            next.Reopen(next.LastSession);
            next.SetCodePage(1252);
            Quiet(next, "restart");
            Assert.Empty(next.TakeSkipped());                                     // a project may name them: that is not news
        }

        // ---- Places the user picks -------------------------------------------------------

        [Theory]
        [InlineData(@"\\nas\mmd")]
        [InlineData(@"//nas/mmd")]
        [InlineData(@"\\?\UNC\nas\mmd")]
        [InlineData(@"\\.\C:\..\UNC\nas\mmd")]
        public void A_place_on_a_server_is_refused_and_named(string nas)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\a.pmx")).AddFile(Item.File, Items(@"C:\Old\Hall")).AddFile(nas + @"\a.pmx")
                .AddFile(nas + @"\b.pmm", Pmm()).AddFile(nas + @"\c.mcmp", Items()).AddFile(nas + @"\MikuMikuDance.exe").AddFile(nas + @"\DataBase.xml", Entries()).AddFile(nas + @"\Hall\a.x");
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { Project });
            work.AddCreditProjects(new[] { Item.File });

            void Refused(string place)
            {
                Assert.Equal(new[] { PathText.Display(place) }, work.TakeSkipped());
                Assert.Empty(work.TakeSkipped());                                 // told once
                Assert.Empty(disk.AskedServers());
            }

            Assert.True(work.Add(new[] { nas + @"\b.pmm" }).NothingFound);
            Refused(nas + @"\b.pmm");
            Assert.True(work.Add(new[] { nas }).NothingFound);
            Refused(nas);
            Assert.Equal(-1, work.AddCreditProjects(new[] { nas + @"\c.mcmp" }));
            Refused(nas + @"\c.mcmp");
            Assert.True(work.Search(new[] { nas }).NowhereToLook);
            Refused(nas);
            Assert.Equal(0, work.Search(new[] { nas, @"E:\MMD" }).Found);
            Refused(nas);
            Assert.False(work.RememberAssetFolder(nas));
            Refused(nas);
            Assert.False(work.AddMmdFolder(nas));
            Refused(nas);
            Assert.False(work.SetCreditManager(nas));
            Refused(nas);

            Assert.Equal(ProblemCode.NetworkPlace, work.Locate(work.Session.Rows.Single(), nas + @"\a.pmx").Code);
            Assert.Equal(ProblemCode.NetworkPlace, work.Locate(work.CreditRows.Single(), nas + @"\Hall").Code);
            Assert.All(work.Rows, r => Assert.Equal(RowStatus.Missing, r.Status));
            Assert.False(work.AddRule(@"C:\Old", nas));
            Assert.True(work.AddRule(@"C:\Old", @"E:\MMD"));
            Assert.False(work.ChangeRule(work.Session.Rules.Single(), @"C:\Old", nas));
            Assert.Equal(@"E:\MMD", work.Session.Rules.Single().NewFolder);
            Assert.Single(work.Session.Projects);
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void A_mapped_drive_works_as_any_other()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(@"Z:\Projects\show.pmm", Pmm(@"\\nas\mmd\a.pmx")).AddFile(@"Z:\MMD\a.pmx");
            Workspace work = WorkspaceTests.Started(disk);
            work.RememberAssetFolder(@"Z:\MMD");
            work.Add(new[] { @"Z:\Projects" });
            Assert.Equal(@"Z:\MMD\a.pmx", work.Session.Rows.Single().NewPath);
            Assert.True(work.Apply().AllSaved);
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void MMD_and_MMD_Credit_Manager_are_not_looked_for_on_a_server()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(@"\\nas\mmd\MikuMikuDance.exe").AddFile(@"\\nas\mcm\DataBase.xml", Entries());
            var pc = new FakeEnvironment();
            pc.Running.Add(@"\\nas\mmd\MikuMikuDance.exe");
            pc.RecentlyRun.Add(@"\\nas\mcm\MMDCreditManager.exe");
            Workspace work = WorkspaceTests.Started(disk, pc);
            Assert.Empty(work.FindMmdNow());
            Assert.False(work.FindCreditManager());
            Assert.Empty(disk.AskedServers());
        }

        // ---- What an earlier version had saved -------------------------------------------

        private const string Data = WorkspaceTests.Data;

        [Fact]
        public void Settings_that_name_servers_still_load_without_them()
        {
            const string old = @"{""Language"":""en"",""CodePage"":932,""PlaySound"":false,""Servers"":[""nas"",""other""],
                ""MmdFolders"":[""\\\\nas\\mmd"",""C:\\MMD""],""AssetFolders"":[""\\\\nas\\assets"",""E:\\MMD""],""CreditManagerFolder"":""\\\\nas\\mcm"",
                ""Rules"":[{""OldFolder"":""C:\\Old"",""NewFolder"":""\\\\nas\\assets"",""On"":true,""Remember"":true},{""OldFolder"":""\\\\nas\\assets"",""NewFolder"":""E:\\MMD"",""On"":true,""Remember"":true}]}";
            FakeFileOps disk = new FakeFileOps().AddFile(Data + @"\settings.json", Encoding.UTF8.GetBytes(old));
            Workspace work = WorkspaceTests.Started(disk);
            Assert.False(work.Settings.PlaySound);
            Assert.Equal(new[] { @"C:\MMD" }, work.Settings.MmdFolders);
            Assert.Equal(new[] { @"E:\MMD" }, work.Settings.AssetFolders);
            Assert.False(work.KnowsCreditManager);
            Assert.Equal(new[] { @"E:\MMD" }, work.Session.Rules.Select(r => r.NewFolder)); // away from a server is fine
            Assert.Equal(new[] { @"\\nas\assets", @"\\nas\mcm", @"\\nas\mmd" }, work.TakeSkipped().OrderBy(p => p, StringComparer.Ordinal));
            Assert.Contains(work.Log.Entries(), e => e.Text.Contains(@"\\nas\mcm"));
            work.Close();

            Assert.Empty(WorkspaceTests.Started(disk).TakeSkipped());
            Assert.DoesNotContain("Servers", Encoding.UTF8.GetString(disk.Get(Data + @"\settings.json")));
            Assert.Empty(disk.AskedServers());
        }

        [Fact]
        public void A_session_on_a_server_is_reopened_without_it()
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\a.pmx", @"C:\Old\b.pmx")).AddFile(@"C:\Nas\two.pmm", Pmm(@"C:\Old\a.pmx"))
                .AddFile(@"C:\Nas\two.mcmp", Items(@"C:\Old\Hall")).AddFile(Item.File, Items(@"C:\Old\Hall")).AddFile(@"C:\Nas\Hall\a.x").AddFile(@"C:\Nas\a.pmx").AddFile(@"E:\MMD\b.pmx");
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { Project, @"C:\Nas" });
            work.AddCreditProjects(new[] { Item.File, @"C:\Nas" });
            work.Locate(Row(work, @"C:\Old\a.pmx"), @"C:\Nas\a.pmx");
            work.Locate(Row(work, @"C:\Old\b.pmx"), @"E:\MMD\b.pmx");
            work.Locate(work.CreditRows.Single(), @"C:\Nas\Hall");
            work.Close();
            Rewrite(disk, Data + @"\session.json", @"C:\Nas", @"\\nas\s");
            Rewrite(disk, Data + @"\settings.json", @"C:\Nas", @"\\nas\s");

            Workspace next = WorkspaceTests.Started(disk);
            Assert.Equal(new[] { @"\\nas\s" }, next.TakeSkipped());               // the rule
            next.Reopen(next.LastSession);
            Assert.Equal(new[] { Project }, next.Session.Projects.Select(p => p.FilePath));
            Assert.Equal(new[] { Item.File }, next.Session.Credits.Files.Select(f => f.File));
            Assert.Equal(@"E:\MMD\b.pmx", Row(next, @"C:\Old\b.pmx").NewPath);
            Assert.Equal(RowStatus.Missing, Row(next, @"C:\Old\a.pmx").Status);
            Assert.DoesNotContain(next.Session.Rules, r => r.NewFolder.StartsWith(@"\"));
            Assert.Superset(new HashSet<string> { @"\\nas\s", @"\\nas\s\two.pmm", @"\\nas\s\two.mcmp", @"\\nas\s\a.pmx", @"\\nas\s\Hall" }, new HashSet<string>(next.TakeSkipped()));
            next.ReloadAll();
            next.Close();
            next = WorkspaceTests.Started(disk);
            next.Reopen(next.LastSession);
            Assert.Empty(next.TakeSkipped());                                     // told once
            Assert.Empty(disk.AskedServers());
        }

        private class PowerCut : Exception
        {
        }

        [Theory]
        [InlineData("finish")]
        [InlineData("put back")]
        [InlineData("undo")]
        public void An_update_on_a_server_is_left_alone_and_told(string how)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(Project, Pmm(@"C:\Old\a.pmx")).AddFile(@"C:\Nas\two.pmm", Pmm(@"C:\Old\a.pmx")).AddFile(@"E:\MMD\a.pmx");
            byte[] before = disk.Get(Project);
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { Project, @"C:\Nas" });
            work.Locate(work.Session.Rows.Single(), @"E:\MMD\a.pmx");
            if (how == "undo") Assert.True(work.Apply().AllSaved);
            else
            {
                int swaps = 0;
                disk.FailWhen = (operation, file) => operation == "swap" && file.EndsWith(".pmm") && ++swaps == 2 ? new PowerCut() : null;
                Assert.Throws<PowerCut>(() => work.Apply());
                disk.FailWhen = null;
            }

            Rewrite(disk, Data + (how == "undo" ? @"\last-update.json" : @"\update-in-progress.json"), @"C:\Nas", @"\\nas\s");
            Workspace next = WorkspaceTests.Started(disk);
            next.TakeSkipped();
            Assert.DoesNotContain(next.BackupFoldersToOpen(), f => f.StartsWith(@"\"));
            if (how != "undo") Assert.Equal(2, next.Look(next.Unfinished()).Count);
            ApplyResult result = how == "finish" ? next.FinishUpdate(next.Unfinished()).Result
                : how == "put back" ? next.PutBackUnfinished(next.Unfinished()) : next.Undo();

            Problem told = result.Items.Single(i => i.FilePath.StartsWith(@"\")).Problems.Single();
            Assert.Equal(how == "finish" ? ProblemCode.NetworkPlace : ProblemCode.NotPutBackOnServer, told.Code);
            if (how != "finish") Assert.Matches(@"\\\\nas\\s\\_MmdPathUpdater_backup\\.+\\two\.pmm$", Strings.Say(told)); // the user has to do it
            Assert.Empty(result.Items.Single(i => i.FilePath == Project).Problems);
            Assert.Equal(how == "finish", !disk.Get(Project).SequenceEqual(before));
            Assert.Null(next.Unfinished());                                       // it would be no different the next time
            if (how != "finish") Assert.Null(next.LastUpdate());
            Assert.Empty(disk.AskedServers());
        }

        // ---- The last line: the real disk -------------------------------------------------

        /// <summary>
        /// A folder on this PC, written in a way that Windows understands but that counts as "not a
        /// drive": so the ban can be seen at work without a server being contacted.
        /// </summary>
        [Fact]
        public void The_real_disk_refuses_what_is_not_on_a_drive_except_in_its_own_folder()
        {
            string real = Path.Combine(Path.GetTempPath(), "mpu-" + Guid.NewGuid().ToString("N"));
            string odd = @"\??\" + real, file = odd + @"\a.txt", own = odd + @"\own";
            Directory.CreateDirectory(real + @"\own");
            Directory.CreateDirectory(real + @"\empty");
            try
            {
                File.WriteAllText(real + @"\a.txt", "1234");
                File.WriteAllText(real + @"\own\b.txt", "1234");
                Assert.True(File.Exists(file) && Directory.Exists(odd), "Windows itself would find them");

                var ops = new WindowsFileOps(own);
                Assert.False(ops.FileExists(file));
                Assert.False(ops.FolderExists(odd));
                Assert.Null(ops.Stamp(file));
                Assert.Equal(0, ops.Size(file));
                Assert.Empty(ops.ListFiles(odd));
                Assert.Empty(ops.ListFolders(odd));
                Assert.False(ops.IsEmptyFolder(odd + @"\empty"));
                Assert.False(ops.IsFolderLink(odd));
                Assert.Equal(odd, ops.RealFolder(odd));
                ops.DeleteFolderIfEmpty(odd + @"\empty");
                Assert.True(Directory.Exists(real + @"\empty"));

                string here = real + @"\a.txt";
                foreach (Action touch in new Action[]
                         {
                             () => ops.ReadAllBytes(file), () => ops.WriteAllBytes(file, new byte[1]), () => ops.CopyFile(file, here), () => ops.CopyFile(here, file),
                             () => ops.SwapIn(file, here), () => ops.SwapIn(here, file), () => ops.DeleteFile(file), () => ops.CreateFolder(odd + @"\new"), () => ops.Recycle(file),
                             () => ops.ReadAllBytes(own + @"\..\a.txt"), () => ops.ReadAllBytes(own + "er\\a.txt")
                         })
                    Assert.Throws<NetworkPlaceException>(touch);
                Assert.Equal("1234", File.ReadAllText(here));
                Assert.False(Directory.Exists(real + @"\new"));

                Assert.True(ops.FileExists(own + @"\b.txt"));
                Assert.True(ops.FolderExists(own));
                Assert.Equal(4, ops.ReadAllBytes(own.ToUpperInvariant() + @"\b.txt").Length);
                ops.WriteAllBytes(own + @"\c.txt", new byte[2]);
                Assert.Equal(2, new FileInfo(real + @"\own\c.txt").Length);
                Assert.False(new WindowsFileOps().FileExists(own + @"\b.txt"));
                Assert.True(ops.FileExists(here));
            }
            finally
            {
                Directory.Delete(real, true);
            }
        }
    }
}
