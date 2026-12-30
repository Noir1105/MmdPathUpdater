using System.Collections.Generic;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The story used throughout: a project "dance" was made while everything lived on D:.
    /// Since then the user moved D:\Effects and D:\Music into E:\MMD (same inner layout),
    /// moved the models into E:\MMD\Characters (different folder name), and left the
    /// stage where it was.
    /// </summary>
    public class RelocationSessionTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        internal const string Pmm = DanceStory.Pmm;
        internal const string Emm = DanceStory.Emm;

        internal static FakeFileOps Disk() => DanceStory.Disk();

        internal static RelocationSession Loaded(FakeFileOps disk)
        {
            var session = new RelocationSession(disk, Japanese);
            session.AddProject(Pmm);
            session.AddProject(Emm);
            return session;
        }

        private static PathRow Row(RelocationSession session, string fileName)
            => session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        // ---- Loading -------------------------------------------------------------------

        [Fact]
        public void Each_file_gets_one_row_however_many_places_mention_it()
        {
            RelocationSession session = Loaded(Disk());

            Assert.Equal(8, session.Rows.Count);
            Assert.Equal(2, Row(session, "miku.pmx").UsedCount);   // .pmm model + .emm [Object]
            Assert.Equal(2, Row(session, "full.fx").UsedCount);    // main effect + LightMap tab
            Assert.Equal(1, Row(session, "song.wav").UsedCount);
            Assert.True(Row(session, "miku.pmx").UsedByProjectFile);
            Assert.True(Row(session, "miku.pmx").UsedByEffectFile);
            Assert.False(Row(session, "full.fx").UsedByProjectFile);
        }

        [Fact]
        public void Files_that_are_where_the_project_says_are_ok_and_the_rest_are_missing()
        {
            RelocationSession session = Loaded(Disk());

            Assert.Equal(RowStatus.Ok, Row(session, "stage.pmx").Status);
            Assert.False(Row(session, "stage.pmx").WasMissing);
            Assert.Equal(7, session.Count(RowStatus.Missing));
            Assert.All(session.Rows.Where(r => r.Status == RowStatus.Missing), r => Assert.True(r.WasMissing));
        }

        [Fact]
        public void Per_project_counts_are_available_for_the_project_list()
        {
            RelocationSession session = Loaded(Disk());
            ProjectFile pmm = session.Projects.Single(p => p.Type == ProjectType.Pmm);
            ProjectFile emm = session.Projects.Single(p => p.Type == ProjectType.Emm);

            Assert.Equal(5, session.FilesUsedBy(pmm));
            Assert.Equal(4, session.MissingIn(pmm));
            Assert.Equal(7, session.FilesUsedBy(emm));
            Assert.Equal(6, session.MissingIn(emm));
        }

        [Fact]
        public void Adding_the_same_project_twice_changes_nothing_and_other_files_are_ignored()
        {
            FakeFileOps disk = Disk().AddFile(@"C:\MMD\Projects\notes.txt");
            RelocationSession session = Loaded(disk);

            Assert.Same(session.Projects[0], session.AddProject(@"c:\mmd\projects\DANCE.PMM"));
            Assert.Null(session.AddProject(@"C:\MMD\Projects\notes.txt"));
            Assert.Equal(2, session.Projects.Count);
        }

        [Fact]
        public void A_project_that_cannot_be_read_is_listed_but_contributes_nothing()
        {
            FakeFileOps disk = Disk().AddFile(@"C:\MMD\Projects\broken.pmm", new byte[] { 1, 2, 3 });
            RelocationSession session = Loaded(disk);

            ProjectFile broken = session.AddProject(@"C:\MMD\Projects\broken.pmm");

            Assert.False(broken.CanBeChanged);
            Assert.Equal(3, session.Projects.Count);
            Assert.Equal(8, session.Rows.Count);
        }

        // ---- Folder rules --------------------------------------------------------------

        [Fact]
        public void Fixing_one_file_fixes_its_neighbours_through_the_rule_that_is_learned()
        {
            RelocationSession session = Loaded(Disk());

            Problem problem = session.Fix(Row(session, "ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x", FixedBy.You);

            Assert.Null(problem);
            MappingRule rule = Assert.Single(session.Rules);
            Assert.Equal("D:", rule.OldFolder);
            Assert.Equal(@"E:\MMD", rule.NewFolder);
            Assert.Equal(RuleSource.You, rule.LearnedFrom);

            Assert.Equal(FixedBy.You, Row(session, "ikClut.x").FixedBy);
            foreach (string name in new[] { "Diffusion.x", "full.fx", "skin.fx", "SvSSAO.fx", "song.wav" })
            {
                Assert.Equal(RowStatus.Fixed, Row(session, name).Status);
                Assert.Equal(FixedBy.Rule, Row(session, name).FixedBy);
            }

            Assert.Equal(@"E:\MMD\Music\song.wav", Row(session, "song.wav").NewPath);
            Assert.Equal(5, rule.FixedCount);

            // The models' folder was renamed, so the rule finds nothing there and leaves it alone.
            Assert.Equal(RowStatus.Missing, Row(session, "miku.pmx").Status);
        }

        [Fact]
        public void A_rule_never_touches_a_file_that_is_not_missing()
        {
            FakeFileOps disk = Disk().AddFile(@"E:\MMD\Stages\Stage\stage.pmx"); // a copy also exists at the "new" place
            RelocationSession session = Loaded(disk);

            session.Fix(Row(session, "ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x", FixedBy.You);

            Assert.Equal(RowStatus.Ok, Row(session, "stage.pmx").Status);
            Assert.Null(Row(session, "stage.pmx").NewPath);
        }

        [Fact]
        public void A_typed_rule_is_applied_at_once_and_a_duplicate_is_not_added()
        {
            RelocationSession session = Loaded(Disk());

            Assert.True(session.AddRule(new MappingRule(@"D:\Models", @"E:\MMD\Characters", false, RuleSource.Typed)));
            Assert.False(session.AddRule(new MappingRule(@"d:\models\", @"E:\MMD\Characters", false, RuleSource.Typed)));

            Assert.Equal(RowStatus.Fixed, Row(session, "miku.pmx").Status);
            Assert.Equal(@"E:\MMD\Characters\Miku\miku.pmx", Row(session, "miku.pmx").NewPath);
            Assert.Single(session.Rules);
        }

        [Fact]
        public void A_rule_that_is_switched_off_is_not_used()
        {
            RelocationSession session = Loaded(Disk());
            var rule = new MappingRule("D:", @"E:\MMD", false, RuleSource.Remembered) { On = false };

            session.AddRule(rule);
            Assert.Equal(7, session.Count(RowStatus.Missing));

            rule.On = true;
            session.AutoFix();
            Assert.Equal(1, session.Count(RowStatus.Missing));
        }

        [Fact]
        public void Rules_known_beforehand_fix_a_project_as_soon_as_it_is_loaded()
        {
            var session = new RelocationSession(Disk(), Japanese);
            session.AddRule(new MappingRule("D:", @"E:\MMD", false, RuleSource.Remembered));

            session.AddProject(Pmm);
            session.AddProject(Emm);

            Assert.Equal(6, session.Count(RowStatus.Fixed));
            Assert.True(Row(session, "ikClut.x").WasMissing); // still counted as "was missing"
        }

        // ---- Searching the asset folders -----------------------------------------------

        [Fact]
        public void Searching_finds_reorganised_files_by_name_and_learns_from_them()
        {
            RelocationSession session = Loaded(Disk());

            session.Search(new[] { @"E:\MMD" });

            Assert.Equal(0, session.Count(RowStatus.Missing));
            Assert.Equal(7, session.Count(RowStatus.Fixed));
            Assert.Equal(@"E:\MMD\Characters\Miku\miku.pmx", Row(session, "miku.pmx").NewPath);
            Assert.Contains(session.Rules, r => r.LearnedFrom == RuleSource.Search);
        }

        [Fact]
        public void When_several_files_fit_equally_the_user_is_asked_and_their_choice_is_used()
        {
            // Both copies sit in a folder called "Miku", so neither looks more like the old location.
            FakeFileOps disk = Disk().AddFile(@"E:\Backup\Miku\miku.pmx");
            RelocationSession session = Loaded(disk);

            session.Search(new[] { @"E:\MMD", @"E:\Backup" });

            PathRow row = Row(session, "miku.pmx");
            Assert.Equal(RowStatus.NeedsChoice, row.Status);
            Assert.Equal(new[] { @"E:\Backup\Miku\miku.pmx", @"E:\MMD\Characters\Miku\miku.pmx" }, row.Candidates.ToArray());

            session.Fix(row, row.Candidates[1], FixedBy.You);

            Assert.Equal(RowStatus.Fixed, row.Status);
            Assert.Empty(row.Candidates);
        }

        [Fact]
        public void Searching_a_folder_without_the_files_leaves_them_missing()
        {
            RelocationSession session = Loaded(Disk());

            session.Search(new[] { @"D:\Stages" });

            Assert.Equal(7, session.Count(RowStatus.Missing));
        }

        // ---- New locations that cannot be used -----------------------------------------

        [Fact]
        public void A_new_location_with_no_file_there_is_refused()
        {
            RelocationSession session = Loaded(Disk());
            PathRow row = Row(session, "miku.pmx");

            Problem problem = session.Fix(row, @"E:\Nowhere\miku.pmx", FixedBy.You);

            Assert.Equal(ProblemCode.NewFileMissing, problem.Code);
            Assert.Equal(RowStatus.Problem, row.Status);
            Assert.Null(row.NewPath);
            Assert.Empty(session.Rules);
        }

        [Fact]
        public void A_new_location_MMD_cannot_read_is_refused_with_the_offending_characters()
        {
            FakeFileOps disk = Disk().AddFile("E:\\모델\\miku.pmx");
            RelocationSession session = Loaded(disk);
            PathRow row = Row(session, "miku.pmx");

            Problem problem = session.Fix(row, "E:\\모델\\miku.pmx", FixedBy.You);

            Assert.Equal(ProblemCode.UnsupportedCharacters, problem.Code);
            Assert.Contains("모", (string)problem.Values[0]);
            Assert.Equal(RowStatus.Problem, row.Status);
        }

        [Fact]
        public void A_location_too_long_for_a_project_file_is_refused_but_an_effect_only_file_gets_a_little_more_room()
        {
            string folder = @"E:\" + new string('a', 240);
            string model = folder + @"\miku.pmx";   // 3 + 240 + 9 = 252 ... made longer below
            string longModel = @"E:\" + new string('a', 245) + @"\miku.pmx";  // 257 bytes
            string longEffect = @"E:\" + new string('a', 245) + @"\full.fx";  // 256 bytes
            FakeFileOps disk = Disk().AddFiles(model, longModel, longEffect);
            RelocationSession session = Loaded(disk);

            Assert.Equal(ProblemCode.PathTooLong, session.Fix(Row(session, "miku.pmx"), longModel, FixedBy.You).Code);
            Assert.Null(session.Fix(Row(session, "full.fx"), longEffect, FixedBy.You)); // only in the .emm
            Assert.Null(session.Fix(Row(session, "miku.pmx"), model, FixedBy.You));
        }

        [Fact]
        public void A_semicolon_in_an_effect_location_is_a_warning_and_the_fix_still_counts()
        {
            FakeFileOps disk = Disk().AddFile(@"E:\My;Effects\full.fx");
            RelocationSession session = Loaded(disk);
            PathRow row = Row(session, "full.fx");

            Problem problem = session.Fix(row, @"E:\My;Effects\full.fx", FixedBy.You);

            Assert.Equal(Severity.Warning, problem.Severity);
            Assert.Equal(ProblemCode.CommentCharacters, problem.Code);
            Assert.Equal(RowStatus.Fixed, row.Status);
            Assert.Same(problem, row.Problem);
        }

        // ---- Undoing and re-checking ---------------------------------------------------

        [Fact]
        public void Clearing_a_fix_makes_the_file_missing_again()
        {
            RelocationSession session = Loaded(Disk());
            PathRow row = Row(session, "ikClut.x");
            session.Fix(row, @"E:\MMD\Effects\ikClut\ikClut.x", FixedBy.You);

            session.Clear(row);

            Assert.Equal(RowStatus.Missing, row.Status);
            Assert.Null(row.NewPath);
            Assert.Equal(FixedBy.None, row.FixedBy);
        }

        [Fact]
        public void A_problem_can_be_put_right_by_choosing_again()
        {
            RelocationSession session = Loaded(Disk());
            PathRow row = Row(session, "miku.pmx");
            session.Fix(row, @"E:\Nowhere\miku.pmx", FixedBy.You);

            session.Fix(row, @"E:\MMD\Characters\Miku\miku.pmx", FixedBy.You);

            Assert.Equal(RowStatus.Fixed, row.Status);
            Assert.Null(row.Problem);
        }

        [Fact]
        public void If_a_chosen_file_disappears_again_the_row_goes_back_to_missing()
        {
            FakeFileOps disk = Disk();
            RelocationSession session = Loaded(disk);
            PathRow row = Row(session, "miku.pmx");
            session.Fix(row, @"E:\MMD\Characters\Miku\miku.pmx", FixedBy.You);

            disk.RemoveFile(@"E:\MMD\Characters\Miku\miku.pmx");
            session.CheckAll();

            Assert.Equal(RowStatus.Missing, row.Status);
            Assert.Null(row.NewPath);
        }

        [Fact]
        public void If_a_missing_file_comes_back_the_row_becomes_ok()
        {
            FakeFileOps disk = Disk();
            RelocationSession session = Loaded(disk);

            disk.AddFile(@"D:\Models\Miku\miku.pmx");
            session.CheckAll();

            Assert.Equal(RowStatus.Ok, Row(session, "miku.pmx").Status);
        }

        [Fact]
        public void Removing_a_project_removes_its_rows_and_keeps_the_fixes_of_the_others()
        {
            RelocationSession session = Loaded(Disk());
            session.Fix(Row(session, "ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x", FixedBy.You);

            session.RemoveProject(session.Projects.Single(p => p.Type == ProjectType.Emm));

            Assert.Equal(5, session.Rows.Count); // only what the .pmm uses
            Assert.DoesNotContain(session.Rows, r => PathText.FileName(r.OriginalPath) == "full.fx");
            Assert.Equal(RowStatus.Fixed, Row(session, "ikClut.x").Status);
            Assert.Equal(1, Row(session, "ikClut.x").UsedCount);
        }

        // ---- Special kinds of rows -----------------------------------------------------

        [Fact]
        public void Sound_that_is_switched_off_is_ignored_and_not_counted_as_missing()
        {
            var pmm = new PmmBuilder { SoundPath = @"D:\Music\song.wav", SoundOn = false };
            FakeFileOps disk = new FakeFileOps().AddFile(Pmm, pmm.Build());
            var session = new RelocationSession(disk, Japanese);

            session.AddProject(Pmm);

            PathRow row = Assert.Single(session.Rows);
            Assert.Equal(RowStatus.Ignored, row.Status);
            Assert.False(row.NeedsAttention);
            Assert.False(row.WasMissing);
        }

        [Fact]
        public void A_location_relative_to_MMD_is_unknown_until_the_MMD_folder_is_given()
        {
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Path = @"UserFile\Model\miku.pmx" });
            pmm.Models.Add(new PmmBuilder.Model { Path = @"UserFile\Model\rin.pmx" });
            FakeFileOps disk = new FakeFileOps().AddFile(Pmm, pmm.Build()).AddFile(@"C:\Tools\MMD\UserFile\Model\miku.pmx");
            var session = new RelocationSession(disk, Japanese);
            session.AddProject(Pmm);
            Assert.Equal(2, session.Count(RowStatus.Unknown));

            session.SetMmdFolders(new[] { @"C:\Tools\MMD" });

            Assert.Equal(RowStatus.Ok, Row(session, "miku.pmx").Status);
            Assert.Equal(RowStatus.Missing, Row(session, "rin.pmx").Status);
        }

        // ---- Handing over to saving ----------------------------------------------------

        [Fact]
        public void The_change_list_covers_every_place_in_every_project()
        {
            RelocationSession session = Loaded(Disk());
            session.Search(new[] { @"E:\MMD" });

            Dictionary<ProjectFile, Dictionary<PathField, string>> changes = session.ChangeList();

            ProjectFile pmm = session.Projects.Single(p => p.Type == ProjectType.Pmm);
            ProjectFile emm = session.Projects.Single(p => p.Type == ProjectType.Emm);
            Assert.Equal(4, changes[pmm].Count); // miku, ikClut, Diffusion, song (stage is fine)
            Assert.Equal(7, changes[emm].Count); // 3 objects + full.fx twice + skin.fx + SvSSAO.fx
            Assert.All(changes[pmm], c => Assert.StartsWith(@"E:\MMD\", c.Value));
        }

        [Fact]
        public void After_the_changes_are_saved_a_fresh_look_finds_everything()
        {
            FakeFileOps disk = Disk();
            RelocationSession session = Loaded(disk);
            session.Search(new[] { @"E:\MMD" });

            foreach (KeyValuePair<ProjectFile, Dictionary<PathField, string>> change in session.ChangeList())
            {
                BuildResult built = change.Key.BuildChanged(disk.Get(change.Key.FilePath), change.Value);
                Assert.True(built.Ok);
                disk.AddFile(change.Key.FilePath, built.Bytes);
            }

            RelocationSession afterwards = Loaded(disk);
            Assert.Equal(8, afterwards.Rows.Count);
            Assert.All(afterwards.Rows, r => Assert.Equal(RowStatus.Ok, r.Status));

            session.ReloadAll();
            Assert.All(session.Rows, r => Assert.Equal(RowStatus.Ok, r.Status));
        }

        [Fact]
        public void Nothing_is_written_to_disk_by_the_session_itself()
        {
            FakeFileOps disk = Disk();
            RelocationSession session = Loaded(disk);
            session.Search(new[] { @"E:\MMD" });
            session.ChangeList();

            Assert.Empty(disk.Log);
        }
    }
}
