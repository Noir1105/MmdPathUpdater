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

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The whole journey, from "add a folder of projects"
    /// to "undo", on the real disk: mock projects and a mock asset library are made in
    /// a throw-away folder in the Windows temporary folder, the library is reorganised
    /// the way a user would, and the program is then used exactly as the screens use
    /// it. Nothing outside that folder is read or written, and the PC itself (running
    /// programs, what Windows remembers) is a pretend one.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public sealed class EndToEndTests : IDisposable
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        public void Dispose() => Strings.Use(Strings.English);

        private static Workspace Started(string dataFolder)
        {
            var ops = new WindowsFileOps();
            if (!File.Exists(Path.Combine(dataFolder, "settings.json")))
                new Settings { Language = Strings.English, CodePage = 932 }.Save(ops, dataFolder); // not the first run: nothing is looked for

            var workspace = new Workspace(ops, new FakeEnvironment(), dataFolder);
            workspace.Start();
            return workspace;
        }

        /// <summary>Every file under a folder with its size, to notice anything that was added, removed or written to.</summary>
        private static List<string> Listing(string folder)
            => Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                    .Select(file => file.Substring(folder.Length) + " " + new FileInfo(file).Length)
                    .OrderBy(line => line, StringComparer.Ordinal).ToList()
                : new List<string>();

        [Fact]
        public void A_reorganised_library_is_fixed_saved_checked_reopened_and_undone()
        {
            using (var tree = new FakeAssetTree())
            {
                // ---- The library as it was when the project was saved -----------------------
                string miku = tree.Add(@"Old\モデル\ミク\miku.pmx", new byte[] { 1, 2, 3 });
                string stage = tree.Add(@"Stages\Stage\stage.pmx", new byte[] { 4 });           // will not be moved
                string clut = tree.Add(@"Old\Effects\ikClut\ikClut.x", new byte[] { 5, 6 });
                string diffusion = tree.Add(@"Old\Effects\Diffusion7\Diffusion.x", new byte[] { 7 });
                string shader = tree.Add(@"Old\Effects\Shader\full.fx", new byte[] { 8, 9 });
                string song = tree.Add(@"Old\Music\song.wav", new byte[] { 10 });

                var pmm = new PmmBuilder { SoundPath = song, SoundOn = true };
                pmm.Models.Add(new PmmBuilder.Model { Name = "ミク", Path = miku });
                pmm.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = stage });
                pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "ikClut.x", Path = clut });
                pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "Diffusion.x", Path = diffusion });
                byte[] pmmBefore = pmm.Build();
                byte[] emmBefore = new EmmBuilder()
                    .Section("Info").Line("Version", "3")
                    .Section("Object").Line("Acs1", clut).Line("Acs2", diffusion).Line("Pmd3", miku).Line("Pmd4", stage)
                    .Section("Effect").Line("Default", "none").Line("Pmd3", shader).Line("Pmd3.show", "true")
                    .Build();
                string project = tree.Add(@"プロジェクト\dance.pmm", pmmBefore);
                string effects = tree.Add(@"プロジェクト\dance.emm", emmBefore);
                tree.Add(@"プロジェクト\notes.txt", new byte[] { 42 });                          // not a project: never touched

                // ---- The user reorganises ---------------------------------------------------
                tree.Move(@"Old\Effects", @"New\Effects");                                      // same layout inside
                tree.Move(@"Old\Music", @"New\Music");
                tree.Move(@"Old\モデル\ミク", @"New\キャラクター\ミク");                          // and a folder renamed on the way

                List<string> libraryBefore = Listing(tree.PathOf("New")).Concat(Listing(tree.PathOf("Stages"))).ToList();
                string data = tree.PathOf("ProgramData");

                // ---- Add the folder of projects ---------------------------------------------
                Workspace workspace = Started(data);
                AddOutcome added = workspace.Add(new[] { tree.PathOf("プロジェクト") });

                Assert.Equal(2, added.Added.Count);
                Assert.Equal(0, added.Unreadable);
                Assert.Equal(6, workspace.Session.Rows.Count);                                  // six different files, used in eleven places
                Assert.Equal(5, workspace.Session.Count(RowStatus.Missing));
                Assert.Equal(RowStatus.Ok, workspace.Session.RowFor(stage).Status);

                // ---- One pick; the rule fixes its neighbours --------------------------------
                Assert.Null(workspace.Locate(workspace.Session.RowFor(clut), tree.PathOf(@"New\Effects\ikClut\ikClut.x")));

                Assert.Equal(4, workspace.Session.Count(RowStatus.Fixed));
                Assert.Equal(RowStatus.Missing, workspace.Session.RowFor(miku).Status);         // its folder was renamed: no rule can know
                MappingRule rule = workspace.Session.Rules.Single();
                Assert.Equal(tree.PathOf("Old"), rule.OldFolder, ignoreCase: true);
                Assert.Equal(tree.PathOf("New"), rule.NewFolder, ignoreCase: true);

                // ---- A search by name finds the rest ----------------------------------------
                SearchOutcome search = workspace.Search(new[] { tree.PathOf("New") });

                Assert.Equal(1, search.Found);
                Assert.Equal(0, search.StillMissing);
                Assert.Equal(5, workspace.Session.Count(RowStatus.Fixed));
                Assert.Equal(tree.PathOf(@"New\キャラクター\ミク\miku.pmx"), workspace.Session.RowFor(miku).NewPath);

                // ---- Preview: everything that will change, and nothing saved yet ------------
                List<PreviewProject> preview = workspace.Preview();
                Assert.Equal(2, preview.Count);
                Assert.Equal(8, Preview.TotalLocations(preview));                               // 4 in the .pmm, 4 in the .emm
                Assert.Equal(pmmBefore, File.ReadAllBytes(project));
                Assert.Equal(emmBefore, File.ReadAllBytes(effects));
                Assert.False(Directory.Exists(tree.PathOf(@"プロジェクト\" + SafeWriter.BackupFolderName)));

                // ---- Apply ------------------------------------------------------------------
                ApplyReport report = workspace.Apply();

                Assert.True(report.AllSaved);
                Assert.Equal(2, report.Result.Count(ApplyOutcome.Updated));
                Assert.Equal(0, report.StillMissing);
                Assert.Empty(report.Warnings);
                Assert.All(report.Result.Items, item => Assert.Empty(item.Problems));

                // A backup of each, identical to the original, beside the projects.
                ApplyItem savedPmm = report.Result.Items.Single(i => i.FileName == "dance.pmm");
                ApplyItem savedEmm = report.Result.Items.Single(i => i.FileName == "dance.emm");
                Assert.Equal(pmmBefore, File.ReadAllBytes(savedPmm.BackupPath));
                Assert.Equal(emmBefore, File.ReadAllBytes(savedEmm.BackupPath));
                Assert.StartsWith(tree.PathOf(@"プロジェクト\" + SafeWriter.BackupFolderName), savedPmm.BackupPath);
                Assert.Equal(new[] { tree.PathOf(@"プロジェクト\" + SafeWriter.BackupFolderName) }, workspace.BackupFoldersToOpen());

                // The project is the same size, nothing was left lying around, and other files were not touched.
                Assert.Equal(pmmBefore.Length, new FileInfo(project).Length);
                Assert.NotEqual(pmmBefore, File.ReadAllBytes(project));
                Assert.Empty(Directory.GetFiles(tree.PathOf("プロジェクト"), "*" + SafeWriter.TempSuffix, SearchOption.AllDirectories));
                Assert.Equal(new byte[] { 42 }, File.ReadAllBytes(tree.PathOf(@"プロジェクト\notes.txt")));

                // Read with fresh eyes, as MMD would: every file the projects name is really there.
                var fresh = new RelocationSession(new WindowsFileOps(), Japanese);
                fresh.AddProject(project);
                fresh.AddProject(effects);
                Assert.Equal(6, fresh.Rows.Count);
                Assert.All(fresh.Rows, row => Assert.Equal(RowStatus.Ok, row.Status));
                Assert.All(fresh.Rows, row => Assert.True(File.Exists(row.OriginalPath), row.OriginalPath));
                Assert.Contains(fresh.Rows, row => row.OriginalPath == tree.PathOf(@"New\キャラクター\ミク\miku.pmx"));
                Assert.DoesNotContain(fresh.Rows, row => row.OriginalPath.StartsWith(tree.PathOf("Old"), StringComparison.OrdinalIgnoreCase));

                // The window shows the same: nothing left to do.
                Assert.Equal(0, workspace.Session.Count(RowStatus.Missing));
                Assert.False(workspace.CanApply);
                workspace.Close();

                // ---- Another day ------------------------------------------------------------
                Workspace later = Started(data);
                Assert.Null(later.Unfinished());                                                // the update was finished properly
                Assert.False(later.WasInterrupted);
                Assert.True(later.CanReopen);

                later.Reopen(later.LastSession);
                Assert.Equal(2, later.Session.Projects.Count);
                Assert.All(later.Session.Rows, row => Assert.Equal(RowStatus.Ok, row.Status));

                // ---- Undo, from what was noted on disk ---------------------------------------
                ApplyResult undone = later.Undo();

                Assert.Equal(2, undone.Count(ApplyOutcome.PutBack));
                Assert.Equal(pmmBefore, File.ReadAllBytes(project));
                Assert.Equal(emmBefore, File.ReadAllBytes(effects));
                Assert.Equal(5, later.Session.Count(RowStatus.Missing) + later.Session.Count(RowStatus.Fixed)); // back to needing the fixes
                later.Close();

                // ---- The program wrote only where it may -------------------------------------
                // (the projects, the backup folder beside them, its own folder)
                Assert.Equal(libraryBefore, Listing(tree.PathOf("New")).Concat(Listing(tree.PathOf("Stages"))).ToList());
                Assert.Empty(Listing(tree.PathOf("Old")));

                string[] top = Directory.GetFileSystemEntries(tree.Root).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
                Assert.Equal(new[] { "New", "Old", "ProgramData", "Stages", "プロジェクト" }, top);

                string[] besideProjects = Directory.GetFileSystemEntries(tree.PathOf("プロジェクト")).Select(Path.GetFileName)
                    .OrderBy(n => n, StringComparer.Ordinal).ToArray();
                Assert.Equal(new[] { SafeWriter.BackupFolderName, "dance.emm", "dance.pmm", "notes.txt" }, besideProjects);
            }
        }

        [Fact]
        public void A_whole_folder_of_projects_is_updated_in_one_go_and_an_unreadable_one_is_left_alone()
        {
            using (var tree = new FakeAssetTree())
            {
                string effect = tree.Add(@"Old\Effects\AL\AutoLuminous.x");
                string model = tree.Add(@"Old\Models\Miku\miku.pmx");

                var saved = new Dictionary<string, byte[]>();
                foreach (string name in new[] { @"A\one", @"A\two", @"B\Deep\three" })
                {
                    var pmm = new PmmBuilder();
                    pmm.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = model });
                    pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "AutoLuminous.x", Path = effect });
                    saved[tree.Add(@"Projects\" + name + ".pmm", pmm.Build())] = pmm.Build();
                }

                byte[] notAProject = Encoding.ASCII.GetBytes("this is not an MMD project at all");
                string broken = tree.Add(@"Projects\A\broken.pmm", notAProject);

                tree.Move("Old", "Moved");

                Workspace workspace = Started(tree.PathOf("ProgramData"));
                AddOutcome added = workspace.Add(new[] { tree.PathOf("Projects") });

                Assert.Equal(4, added.Added.Count);                                             // subfolders included
                Assert.Equal(1, added.Unreadable);
                Assert.Equal(2, workspace.Session.Rows.Count);                                  // three projects, the same two files

                Assert.Null(workspace.Locate(workspace.Session.RowFor(model), tree.PathOf(@"Moved\Models\Miku\miku.pmx")));
                Assert.Equal(2, workspace.Session.Count(RowStatus.Fixed));                      // one pick fixed both, in all three projects

                ApplyReport report = workspace.Apply();

                Assert.Equal(3, report.Result.Count(ApplyOutcome.Updated));
                Assert.Equal(notAProject, File.ReadAllBytes(broken));                           // never touched
                Assert.Equal(0, report.StillMissing);

                // Each folder that holds projects got its own backup folder.
                Assert.True(Directory.Exists(tree.PathOf(@"Projects\A\" + SafeWriter.BackupFolderName)));
                Assert.True(Directory.Exists(tree.PathOf(@"Projects\B\Deep\" + SafeWriter.BackupFolderName)));

                // Adding the same folder again finds the same projects, not their backups.
                Assert.Equal(4, ProjectScanner.Scan(new WindowsFileOps(), new[] { tree.PathOf("Projects") }).Count);

                ApplyResult undone = workspace.Undo();
                Assert.Equal(3, undone.Count(ApplyOutcome.PutBack));
                foreach (KeyValuePair<string, byte[]> original in saved)
                    Assert.Equal(original.Value, File.ReadAllBytes(original.Key));

                workspace.Close();
            }
        }
    }
}
