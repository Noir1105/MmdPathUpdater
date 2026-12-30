using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The Preview list (what "Apply fixes" would change) and the wording of the main
    /// lists. Same story as <see cref="RelocationSessionTests"/>.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class PreviewAndDescribeTests : IDisposable
    {
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";

        public PreviewAndDescribeTests()
        {
            Strings.Use(Strings.English);
        }

        public void Dispose() => Strings.Use(Strings.English);

        private static PathRow Row(RelocationSession session, string fileName)
            => session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        private static RelocationSession Loaded() => RelocationSessionTests.Loaded(RelocationSessionTests.Disk());

        private static RelocationSession AllFixed()
        {
            RelocationSession session = Loaded();
            session.Fix(Row(session, "ikClut.x"), NewClut, FixedBy.You);
            session.Fix(Row(session, "miku.pmx"), NewMiku, FixedBy.You);
            return session;
        }

        // ---- Preview -------------------------------------------------------------------

        [Fact]
        public void With_nothing_fixed_there_is_nothing_to_preview()
        {
            Assert.Empty(Preview.Build(Loaded()));
            Assert.Equal("", Preview.AsText(Preview.Build(Loaded()), true));
        }

        [Fact]
        public void The_preview_lists_exactly_what_saving_would_change()
        {
            RelocationSession session = AllFixed();
            Dictionary<ProjectFile, Dictionary<PathField, string>> toSave = session.ChangeList();

            List<PreviewProject> preview = Preview.Build(session);

            Assert.Equal(new[] { "dance.pmm", "dance.emm" }, preview.Select(p => p.Project.FileName)); // as listed on screen
            Assert.Equal(new[] { 4, 7 }, preview.Select(p => p.Locations));
            Assert.Equal(11, Preview.TotalLocations(preview));

            foreach (PreviewProject project in preview)
            {
                Assert.Equal(toSave[project.Project].Count, project.PerPlace.Count);
                Assert.Equal(project.Locations, project.PerFile.Sum(line => line.Places));
                Assert.All(project.PerPlace, line =>
                {
                    Assert.Equal(1, line.Places);
                    Assert.NotEqual(line.Old, line.New);
                    Assert.Contains(toSave[project.Project], change => change.Key.Text == line.Old && change.Value == line.New);
                });
            }
        }

        [Fact]
        public void One_line_per_file_folds_repeats_and_every_place_shows_each_one()
        {
            List<PreviewProject> preview = Preview.Build(AllFixed());
            PreviewProject emm = preview.Single(p => p.Project.Type == ProjectType.Emm);

            // full.fx is the main effect and is also used on the LightMap tab: one file, two places.
            PreviewLine folded = emm.PerFile.Single(line => line.Old.EndsWith("full.fx"));
            Assert.Equal(2, folded.Places);
            Assert.Equal("Effect", folded.Where);
            Assert.Equal(@"E:\MMD\Effects\Shader\full.fx", folded.New);

            Assert.Equal(new[] { "[Effect] Pmd3", "[Effect@LightMap] Pmd3" },
                emm.PerPlace.Where(line => line.Old.EndsWith("full.fx")).Select(line => line.Where));
            Assert.Equal(6, emm.PerFile.Count);
            Assert.Equal(7, emm.PerPlace.Count);
        }

        [Fact]
        public void Places_in_a_project_are_named_as_MMD_names_them()
        {
            PreviewProject pmm = Preview.Build(AllFixed()).Single(p => p.Project.Type == ProjectType.Pmm);

            Assert.Equal(new[] { "Model 1: Miku", "Accessory 1: ikClut.x", "Accessory 2: Diffusion.x", "Sound" },
                pmm.PerPlace.Select(line => line.Where));
            Assert.Equal(new[] { "Model", "Accessory", "Accessory", "Sound" }, pmm.PerFile.Select(line => line.Where));
        }

        [Fact]
        public void The_preview_follows_the_language_in_use()
        {
            Strings.Use(Strings.TraditionalChinese);
            PreviewProject pmm = Preview.Build(AllFixed()).Single(p => p.Project.Type == ProjectType.Pmm);

            Assert.Equal(Strings.Of(PathKind.Model) + " 1: Miku", pmm.PerPlace[0].Where);
            Assert.DoesNotContain("Model", pmm.PerPlace[0].Where);
            Assert.Equal(Strings.Of(PathKind.Sound), pmm.PerPlace.Last().Where);
        }

        [Fact]
        public void The_list_can_be_copied_as_text()
        {
            List<PreviewProject> preview = Preview.Build(AllFixed());

            string everyPlace = Preview.AsText(preview, true);
            string perFile = Preview.AsText(preview, false);

            Assert.Contains(@"C:\MMD\Projects\dance.pmm   -   4 locations", everyPlace);
            Assert.Contains("  Model 1: Miku" + Environment.NewLine + "      " + Row(AllFixed(), "miku.pmx").OriginalPath
                            + Environment.NewLine + "   -> " + NewMiku, everyPlace);
            Assert.Contains("  Effect  x2", perFile);
            Assert.DoesNotContain("x2", everyPlace);
            Assert.True(perFile.Length < everyPlace.Length);
        }

        [Fact]
        public void A_project_with_no_fix_does_not_appear()
        {
            RelocationSession session = Loaded();
            session.Fix(Row(session, "SvSSAO.fx"), @"E:\MMD\Effects\SvSSAO\SvSSAO.fx", FixedBy.You, learnRule: false);

            PreviewProject only = Assert.Single(Preview.Build(session));
            Assert.Equal(ProjectType.Emm, only.Project.Type);
            Assert.Equal(1, only.Locations);
        }

        // ---- Wording of the rows -------------------------------------------------------

        [Fact]
        public void Each_row_says_its_status_and_how_it_was_fixed()
        {
            RelocationSession session = AllFixed();

            Assert.Equal("Fixed", Describe.Status(Row(session, "ikClut.x")));            // the user's own pick
            Assert.Equal("Fixed (rule)", Describe.Status(Row(session, "song.wav")));
            Assert.Equal("OK", Describe.Status(Row(session, "stage.pmx")));
            Assert.Equal("Missing", Describe.Status(Row(Loaded(), "miku.pmx")));

            RelocationSession searched = Loaded();
            searched.Search(new[] { @"E:\MMD" });
            Assert.Equal("Fixed (search)", Describe.Status(Row(searched, "miku.pmx")));
        }

        [Fact]
        public void The_new_location_column_says_what_is_useful_for_each_status()
        {
            RelocationSession session = AllFixed();
            Assert.Equal(NewMiku, Describe.NewLocation(Row(session, "miku.pmx")));
            Assert.Equal("", Describe.NewLocation(Row(session, "stage.pmx")));
            Assert.Equal("", Describe.NewLocation(Row(Loaded(), "miku.pmx")));

            // A file that cannot be used: the reason, in plain words.
            RelocationSession trouble = Loaded();
            trouble.Fix(Row(trouble, "miku.pmx"), @"E:\MMD\Nowhere\miku.pmx", FixedBy.You);
            Assert.Equal(Strings.Get("Problem.NewFileMissing"), Describe.NewLocation(Row(trouble, "miku.pmx")));
            Assert.Contains(Strings.Get("Problem.NewFileMissing.Do"), Describe.Tip(Row(trouble, "miku.pmx")));
        }

        [Fact]
        public void Several_files_with_the_same_name_are_counted_not_guessed()
        {
            // Two copies of ikClut.x whose folders fit the old location equally well.
            FakeFileOps disk = RelocationSessionTests.Disk();
            disk.RemoveFile(NewClut);
            disk.AddFiles(@"E:\Backup1\ikClut.x", @"E:\Backup2\ikClut.x");
            RelocationSession session = RelocationSessionTests.Loaded(disk);
            session.Search(new[] { @"E:\Backup1", @"E:\Backup2" });
            PathRow row = Row(session, "ikClut.x");

            Assert.Equal(RowStatus.NeedsChoice, row.Status);
            Assert.Equal("Choose one", Describe.Status(row));
            Assert.Equal("(2 possible files)", Describe.NewLocation(row));
        }

        [Fact]
        public void A_location_that_depends_on_where_MMD_is_says_so()
        {
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = @"UserFile\Model\miku.pmd" });
            var disk = new FakeFileOps().AddFile(@"C:\Projects\dance.pmm", pmm.Build());
            var session = new RelocationSession(disk, System.Text.Encoding.GetEncoding(932));
            session.AddProject(@"C:\Projects\dance.pmm");

            PathRow row = session.Rows.Single();
            Assert.Equal("Can't tell", Describe.Status(row));
            Assert.Equal(Strings.Get("Row.Unknown.Tip"), Describe.Tip(row));
            Assert.Equal("", Describe.Tip(Row(Loaded(), "miku.pmx"))); // a plain missing file needs no extra words
        }

        // ---- Wording of the projects and the totals -------------------------------------

        [Fact]
        public void A_project_says_how_much_is_left_to_do()
        {
            RelocationSession session = Loaded();
            ProjectFile pmm = session.Projects.Single(p => p.Type == ProjectType.Pmm);
            ProjectFile emm = session.Projects.Single(p => p.Type == ProjectType.Emm);

            Assert.Equal("4 missing", Describe.Project(session, pmm));
            Assert.Equal("6 missing", Describe.Project(session, emm));

            session.Fix(Row(session, "ikClut.x"), NewClut, FixedBy.You);
            Assert.Equal("3 fixed, 1 still missing", Describe.Project(session, pmm));
            Assert.Equal("5 fixed, 1 still missing", Describe.Project(session, emm));

            session.Fix(Row(session, "miku.pmx"), NewMiku, FixedBy.You);
            Assert.Equal("All fixed. Press Apply fixes.", Describe.Project(session, pmm));
            Assert.Equal("", Describe.ProjectTip(pmm));
        }

        [Fact]
        public void A_project_with_nothing_missing_says_so()
        {
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = @"E:\MMD\Stages\stage.pmx" });
            var disk = new FakeFileOps().AddFile(@"C:\Projects\fine.pmm", pmm.Build()).AddFile(@"E:\MMD\Stages\stage.pmx");
            var session = new RelocationSession(disk, System.Text.Encoding.GetEncoding(932));
            ProjectFile project = session.AddProject(@"C:\Projects\fine.pmm");

            Assert.Equal("Nothing missing", Describe.Project(session, project));
        }

        [Fact]
        public void A_project_that_cannot_be_read_says_why_and_what_to_do()
        {
            var disk = new FakeFileOps().AddFile(@"C:\Projects\old.pmm", new PmmBuilder { Magic = "Polygon Movie maker 0001" }.Build());
            var session = new RelocationSession(disk, System.Text.Encoding.GetEncoding(932));
            ProjectFile project = session.AddProject(@"C:\Projects\old.pmm");

            Assert.Equal("Can't be read (saved by an older MMD)", Describe.Project(session, project));   // a few words for the list
            Assert.Equal(Strings.Get("Problem.OldFormat") + Environment.NewLine + "What to do: " + Strings.Get("Problem.OldFormat.Do"),
                Describe.ProjectTip(project));                                                            // the whole explanation
        }

        [Fact]
        public void The_totals_line_counts_files_not_places()
        {
            var empty = new RelocationSession(new FakeFileOps(), System.Text.Encoding.GetEncoding(932));
            Assert.Equal("Add a project to begin.", Describe.Summary(empty));

            RelocationSession session = Loaded();
            Assert.Equal("8 files used   |   7 were missing   |   0 fixed   |   7 still missing", Describe.Summary(session));

            session.Fix(Row(session, "ikClut.x"), NewClut, FixedBy.You);
            Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", Describe.Summary(session));
        }

        // ---- Adding many projects at once ------------------------------------------------

        [Fact]
        public void Many_projects_are_added_with_one_look_at_the_disk_per_file_they_use()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var session = new RelocationSession(disk, System.Text.Encoding.GetEncoding(932));
            var steps = new List<string>();

            List<ProjectFile> added = session.AddProjects(
                new[] { RelocationSessionTests.Pmm, null, "  ", @"C:\notes.txt", RelocationSessionTests.Emm, RelocationSessionTests.Pmm },
                progress: (done, total, file) => steps.Add(done + "/" + total + " " + PathText.FileName(file)));

            Assert.Equal(2, added.Count);
            Assert.Equal(2, session.Projects.Count);
            Assert.Equal(8, session.Rows.Count);
            Assert.Equal(new[] { "0/4 dance.pmm", "1/4 notes.txt", "2/4 dance.emm", "3/4 dance.pmm" }, steps);
            Assert.Empty(session.AddProjects(null));
            Assert.Empty(session.AddProjects(new[] { RelocationSessionTests.Pmm })); // already there
        }
    }
}
