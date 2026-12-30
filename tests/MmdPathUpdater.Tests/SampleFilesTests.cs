using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using Xunit.Abstractions;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// Checks against real project files, if any have been placed in the "samples"
    /// folder at the top of the repository. That folder is never committed, so on
    /// a fresh copy these tests find nothing and simply pass.
    ///
    /// Only the project files themselves are read. The files they point to are
    /// never looked for.
    /// </summary>
    public class SampleFilesTests
    {
        private readonly ITestOutputHelper _output;

        public SampleFilesTests(ITestOutputHelper output)
        {
            _output = output;
        }

        /// <summary>The way MMD reads text on this PC.</summary>
        private static Encoding ThisPc => Encoding.Default;

        internal static IEnumerable<string> SampleFiles(string extension)
        {
            string folder = AppDomain.CurrentDomain.BaseDirectory;
            while (folder != null && !File.Exists(Path.Combine(folder, "MmdPathUpdater.sln")))
                folder = Path.GetDirectoryName(folder);
            if (folder == null) return new string[0];

            string samples = Path.Combine(folder, "samples");
            return Directory.Exists(samples)
                ? Directory.GetFiles(samples, "*" + extension, SearchOption.AllDirectories)
                : new string[0];
        }

        [Fact]
        public void Real_projects_are_read_to_the_exact_end_and_survive_a_change()
        {
            Encoding oneBytePerChar = Encoding.GetEncoding(28591);
            var fullLocation = new Regex(@"[A-Za-z]:\\[^\x00-\x1f]{2,}?\.(pmx|pmd|x|vac|wav|avi|bmp|png|jpg)\x00",
                                         RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            foreach (string path in SampleFiles(".pmm"))
            {
                byte[] original = File.ReadAllBytes(path);
                var file = (PmmFile)ProjectFile.Create(path, ThisPc);
                file.Parse(original);

                Assert.True(file.CanBeChanged, Path.GetFileName(path) + ": " + file.LoadProblem);
                Assert.NotEmpty(file.Fields);

                // An independent check that no location was missed: search the raw bytes for
                // anything that looks like a full location. Every hit must be inside a slot.
                int hits = 0;
                foreach (Match match in fullLocation.Matches(oneBytePerChar.GetString(original)))
                {
                    hits++;
                    Assert.Contains(file.SlotOffsets, o => match.Index >= o && match.Index < o + PmmFile.SlotSize);
                }

                BuildResult unchanged = file.BuildChanged(original, new Dictionary<PathField, string>());
                Assert.True(unchanged.Ok);
                Assert.Equal(original, unchanged.Bytes);

                PathField slot = file.Fields[0];
                const string to = @"C:\MmdPathUpdater test\changed.pmx";
                BuildResult changed = file.BuildChanged(original, new Dictionary<PathField, string> { [slot] = to });
                Assert.True(changed.Ok);
                Assert.Equal(original.Length, changed.Bytes.Length);
                Assert.Equal(-1, PmmFile.FirstDifferenceOutsideSlots(original, changed.Bytes, new[] { slot.Offset }));

                var reread = (PmmFile)ProjectFile.Create(path, ThisPc);
                reread.Parse(changed.Bytes);
                Assert.True(reread.CanBeChanged);
                Assert.Equal(file.Fields.Count, reread.Fields.Count);
                Assert.Equal(to, reread.Fields[0].Text);
                for (int i = 1; i < file.Fields.Count; i++)
                    Assert.Equal(file.Fields[i].Text, reread.Fields[i].Text);

                _output.WriteLine("{0}: {1} models, {2} accessories, {3} locations, {4} full locations found by search",
                    Path.GetFileName(path), file.ModelCount, file.AccessoryCount, file.Fields.Count, hits);
            }
        }

        [Fact]
        public void Real_effect_files_are_read_and_survive_a_change()
        {
            foreach (string path in SampleFiles(".emm"))
            {
                byte[] original = File.ReadAllBytes(path);
                ProjectFile file = ProjectFile.Create(path, ThisPc);
                file.Parse(original);

                Assert.True(file.CanBeChanged, Path.GetFileName(path) + ": " + file.LoadProblem);
                Assert.NotEmpty(file.Fields);
                Assert.All(file.Fields, f => Assert.False(string.IsNullOrWhiteSpace(f.Text)));

                // Saving with no changes must give back the very same bytes.
                BuildResult unchanged = file.BuildChanged(original, new Dictionary<PathField, string>());
                Assert.True(unchanged.Ok);
                Assert.Equal(original, unchanged.Bytes);

                // Change every use of one location, then read the result again.
                string from = file.Fields[0].Text;
                const string to = @"C:\MmdPathUpdater test\changed.x";
                Dictionary<PathField, string> changes = file.Fields.Where(f => f.Text == from).ToDictionary(f => f, f => to);
                BuildResult changed = file.BuildChanged(original, changes);
                Assert.True(changed.Ok);

                ProjectFile reread = ProjectFile.Create(path, ThisPc);
                reread.Parse(changed.Bytes);
                Assert.True(reread.CanBeChanged);
                Assert.Equal(file.Fields.Count, reread.Fields.Count);
                for (int i = 0; i < file.Fields.Count; i++)
                    Assert.Equal(file.Fields[i].Text == from ? to : file.Fields[i].Text, reread.Fields[i].Text);

                _output.WriteLine("{0}: {1} locations, {2} different files",
                    Path.GetFileName(path), file.Fields.Count, file.Fields.Select(f => f.Text).Distinct().Count());
            }
        }

        /// <summary>
        /// The whole saving path on a copy of the real files, in a temporary folder: every
        /// location is given a new beginning (as text only; nothing is looked for on any
        /// drive), saved with backup and checks, read back, and then undone.
        /// </summary>
        [Fact]
        public void A_copy_of_a_real_project_is_saved_checked_and_undone_with_every_location_changed()
        {
            List<string> samples = SampleFiles(".pmm").Concat(SampleFiles(".emm")).ToList();
            if (samples.Count == 0) return;

            using (var tree = new FakeAssetTree())
            {
                var ops = new WindowsFileOps();
                var originals = new Dictionary<string, byte[]>();
                var changes = new Dictionary<ProjectFile, Dictionary<PathField, string>>();
                foreach (string sample in samples)
                {
                    byte[] bytes = File.ReadAllBytes(sample);
                    // One folder for each folder of samples: backups of a project all have its name.
                    int folder = samples.FindIndex(s => Path.GetDirectoryName(s) == Path.GetDirectoryName(sample));
                    string copy = tree.Add(Path.Combine("Copy", folder.ToString(), Path.GetFileName(sample)), bytes);
                    originals[copy] = bytes;

                    ProjectFile file = ProjectFile.Load(copy, ThisPc, ops);
                    Assert.True(file.CanBeChanged, Path.GetFileName(copy) + ": " + file.LoadProblem);
                    changes[file] = file.Fields.ToDictionary(f => f, f => Moved(f.Text));
                }

                // Every model and accessory the effect file mentions is also in the project.
                Assert.Empty(ProjectValidator.CheckPairs(changes.Keys));

                var writer = new SafeWriter(ops, tree.PathOf("ProgramData"));
                ApplyResult result = writer.Apply(changes);

                Assert.False(result.StoppedBeforeSaving);
                Assert.All(result.Items, i => Assert.True(i.Outcome == ApplyOutcome.Updated,
                    i.FileName + ": " + string.Join(", ", i.Problems)));

                var reloaded = new List<ProjectFile>();
                foreach (ProjectFile before in changes.Keys)
                {
                    ProjectFile after = ProjectFile.Load(before.FilePath, ThisPc, ops);
                    reloaded.Add(after);
                    Assert.True(after.CanBeChanged);
                    if (after.Type == ProjectType.Pmm) Assert.Equal(before.Size, after.Size); // a .pmm never changes size
                    Assert.Equal(before.Fields.Count, after.Fields.Count);
                    for (int i = 0; i < before.Fields.Count; i++)
                        Assert.Equal(Moved(before.Fields[i].Text), after.Fields[i].Text);

                    _output.WriteLine("{0}: {1} locations changed, saved and checked", after.FileName, after.Fields.Count);
                }

                Assert.Empty(ProjectValidator.CheckPairs(reloaded));

                ApplyResult undone = writer.PutBack(writer.LastUpdate());
                Assert.Equal(originals.Count, undone.Count(ApplyOutcome.PutBack));
                foreach (KeyValuePair<string, byte[]> original in originals)
                    Assert.True(original.Value.SequenceEqual(File.ReadAllBytes(original.Key)), "not identical after undo: " + Path.GetFileName(original.Key));
            }
        }

        /// <summary>
        /// Files that MMD keeps in its own UserFile folder, in the way MMD and MikuMikuEffect really
        /// write them down: the whole project is loaded on a pretend disk that has those files only
        /// in a made-up MMD folder.
        /// </summary>
        [Fact]
        public void Files_in_MMDs_own_folder_are_found_from_where_MMD_is()
        {
            const string mmd = @"C:\MMD\MikuMikuDance";
            foreach (string path in SampleFiles(".pmm").Concat(SampleFiles(".emm")))
            {
                string project = @"C:\MMD\Projects\" + Path.GetFileName(path);
                FakeFileOps disk = new FakeFileOps().AddFile(project, File.ReadAllBytes(path));
                List<string> own = ProjectFile.Load(project, ThisPc, disk).Fields.Where(f => f.InUse && InUserFile(f.Text) != null)
                                              .Select(f => f.Text).Distinct().ToList();
                if (own.Count == 0) continue;

                // Where MMD is, is not known: a relative location can't be judged, a full one is missing.
                var unknown = new RelocationSession(disk, ThisPc);
                unknown.AddProjects(new[] { project });
                Assert.All(own, l => Assert.Equal(PathText.IsFull(l) ? RowStatus.Missing : RowStatus.Unknown, unknown.RowFor(l).Status));

                // Known, but the files are not there.
                var empty = new RelocationSession(disk, ThisPc, new[] { mmd });
                empty.AddProjects(new[] { project });
                Assert.All(own, l => Assert.Equal(RowStatus.Missing, empty.RowFor(l).Status));

                // Known, and there: nothing to fix, also for a full location in an MMD folder that has moved.
                foreach (string location in own) disk.AddFile(mmd + "\\" + InUserFile(location));
                var found = new RelocationSession(disk, ThisPc, new[] { mmd });
                found.AddProjects(new[] { project });
                Assert.All(own, l => Assert.Equal(RowStatus.Ok, found.RowFor(l).Status));

                _output.WriteLine("{0}: {1} in MMD's own folder, {2} of them relative",
                    Path.GetFileName(path), own.Count, own.Count(l => !PathText.IsFull(l)));
            }
        }

        /// <summary>The part of a location from "UserFile" on, or null when it is not in there.</summary>
        private static string InUserFile(string location)
        {
            int at = ("\\" + location).IndexOf(@"\UserFile\", StringComparison.OrdinalIgnoreCase);
            return at < 0 ? null : location.Substring(at);
        }

        /// <summary>The same location under a made-up new beginning: "D:\a\b.x" becomes "Q:\Moved\a\b.x".</summary>
        private static string Moved(string location)
        {
            bool hasDrive = location.Length > 2 && location[1] == ':';
            return @"Q:\Moved\" + (hasDrive ? location.Substring(3) : location).TrimStart('\\');
        }
    }
}
