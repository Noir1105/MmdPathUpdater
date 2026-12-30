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
    /// The same story as the other tests, but on the real disk, inside a throw-away
    /// folder in the Windows temporary folder. This proves the real disk access
    /// behaves like the pretend one the other tests use.
    /// </summary>
    public class RealDiskTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        [Fact]
        public void A_moved_folder_is_fixed_by_one_pick_and_search_finds_what_was_reorganised()
        {
            using (var tree = new FakeAssetTree())
            {
                // Assets as they were when the project was saved.
                string model = tree.Add(@"Old\Models\Miku\miku.pmx");
                string first = tree.Add(@"Old\Effects\A\a.x");
                string second = tree.Add(@"Old\Effects\B\b.x");

                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Path = model });
                pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "a.x", Path = first });
                pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "b.x", Path = second });
                string project = tree.Add(@"Projects\dance.pmm", pmm.Build());

                // The user reorganises.
                tree.Move(@"Old\Effects", @"New\Effects");
                tree.Move(@"Old\Models\Miku", @"New\Characters\Miku");

                var session = new RelocationSession(new WindowsFileOps(), Japanese);
                session.AddProject(project);
                Assert.Equal(3, session.Count(RowStatus.Missing));

                // One pick fixes both effects.
                PathRow picked = session.Rows.Single(r => r.OriginalPath.EndsWith("a.x"));
                Assert.Null(session.Fix(picked, tree.PathOf(@"New\Effects\A\a.x"), FixedBy.You));
                Assert.Equal(2, session.Count(RowStatus.Fixed));
                Assert.Equal(tree.PathOf(@"New\Effects\B\b.x"),
                             session.Rows.Single(r => r.OriginalPath.EndsWith("b.x")).NewPath);

                // The model's folder changed name, so it needs the search.
                session.Search(new[] { tree.PathOf("New") });
                Assert.Equal(0, session.Count(RowStatus.Missing));
                Assert.Equal(tree.PathOf(@"New\Characters\Miku\miku.pmx"),
                             session.Rows.Single(r => r.OriginalPath.EndsWith("miku.pmx")).NewPath);

                // Nothing in the project file has been touched so far.
                Assert.Equal(pmm.Build(), File.ReadAllBytes(project));
            }
        }

        [Fact]
        public void Fixes_are_saved_checked_and_undone_on_the_real_disk_including_japanese_names()
        {
            using (var tree = new FakeAssetTree())
            {
                string model = tree.Add(@"Old\モデル\ミク\miku.pmx");
                string effect = tree.Add(@"Old\Effects\AL\AutoLuminous.x");

                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Path = model });
                pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "AutoLuminous.x", Path = effect });
                byte[] pmmBefore = pmm.Build();
                byte[] emmBefore = new EmmBuilder()
                    .Section("Info").Line("Version", "3")
                    .Section("Object").Line("Acs1", effect).Line("Pmd2", model)
                    .Section("Effect").Line("Default", "none")
                    .Build();
                string project = tree.Add(@"プロジェクト\dance.pmm", pmmBefore);
                string effects = tree.Add(@"プロジェクト\dance.emm", emmBefore);

                tree.Move("Old", "New");

                var ops = new WindowsFileOps();
                var session = new RelocationSession(ops, Japanese);
                foreach (string file in ProjectScanner.Scan(ops, new[] { tree.PathOf("プロジェクト") })) session.AddProject(file);
                Assert.Equal(2, session.Projects.Count);
                Assert.Null(session.Fix(session.RowFor(model), tree.PathOf(@"New\モデル\ミク\miku.pmx"), FixedBy.You));
                Assert.Equal(2, session.Count(RowStatus.Fixed));

                var writer = new SafeWriter(ops, tree.PathOf("ProgramData"));
                ApplyResult result = writer.Apply(session.ChangeList());

                Assert.Equal(2, result.Count(ApplyOutcome.Updated));
                Assert.All(result.Items, i => Assert.Empty(i.Problems));
                Assert.All(result.Items, i => Assert.True(File.Exists(i.BackupPath)));
                Assert.Empty(Directory.GetFiles(tree.PathOf("プロジェクト"), "*" + SafeWriter.TempSuffix));
                Assert.NotEqual(pmmBefore, File.ReadAllBytes(project));

                session.ReloadAll();
                Assert.All(session.Rows, r => Assert.Equal(RowStatus.Ok, r.Status));

                // A second scan of the folder must not pick up the safe copies as projects.
                Assert.Equal(2, ProjectScanner.Scan(ops, new[] { tree.PathOf("プロジェクト") }).Count);

                // Undo, from notes that were written to and read from the real disk.
                ApplyResult undone = new SafeWriter(ops, tree.PathOf("ProgramData")).PutBack(writer.LastUpdate());
                Assert.Equal(2, undone.Count(ApplyOutcome.PutBack));
                Assert.Equal(pmmBefore, File.ReadAllBytes(project));
                Assert.Equal(emmBefore, File.ReadAllBytes(effects));
                Assert.Null(writer.LastUpdate());
            }
        }

        [Fact]
        public void A_read_only_project_is_reported_as_not_allowed_and_left_untouched()
        {
            using (var tree = new FakeAssetTree())
            {
                string model = tree.Add(@"Old\Models\miku.pmx");
                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Path = model });
                byte[] before = pmm.Build();
                string project = tree.Add(@"Projects\dance.pmm", before);
                tree.Move("Old", "New");
                File.SetAttributes(project, FileAttributes.ReadOnly);

                try
                {
                    var ops = new WindowsFileOps();
                    var session = new RelocationSession(ops, Japanese);
                    session.AddProject(project);
                    session.Fix(session.Rows.Single(), tree.PathOf(@"New\Models\miku.pmx"), FixedBy.You);

                    ApplyResult result = new SafeWriter(ops, tree.PathOf("ProgramData")) { RetryDelayMs = 0 }.Apply(session.ChangeList());

                    ApplyItem item = result.Items.Single();
                    Assert.Equal(ApplyOutcome.NotChanged, item.Outcome);
                    Assert.Equal(ProblemCode.NotAllowed, item.Problems.Single().Code);
                    Assert.Equal(before, File.ReadAllBytes(project));
                    Assert.Empty(Directory.GetFiles(tree.PathOf("Projects"), "*" + SafeWriter.TempSuffix));
                }
                finally
                {
                    File.SetAttributes(project, FileAttributes.Normal); // so the temporary folder can be removed
                }
            }
        }

        [Fact]
        public void A_file_is_written_whole_and_swapped_in_one_step()
        {
            using (var tree = new FakeAssetTree())
            {
                var ops = new WindowsFileOps();
                string target = tree.Add("project.pmm", new byte[] { 1, 2, 3 });
                string temp = target + ".mpu-tmp";

                ops.WriteAllBytes(temp, new byte[] { 9, 8, 7, 6 });
                ops.SwapIn(temp, target);

                Assert.Equal(new byte[] { 9, 8, 7, 6 }, File.ReadAllBytes(target));
                Assert.False(File.Exists(temp));
            }
        }

        [Fact]
        public void Listing_a_folder_that_does_not_exist_gives_nothing_instead_of_an_error()
        {
            var ops = new WindowsFileOps();
            string nowhere = Path.Combine(Path.GetTempPath(), "MmdPathUpdaterTests", "does-not-exist");

            Assert.Empty(ops.ListFiles(nowhere));
            Assert.Empty(ops.ListFolders(nowhere));
            Assert.False(ops.FolderExists(nowhere));
            Assert.False(ops.FileExists(Path.Combine(nowhere, "a.pmx")));
        }
    }
}
