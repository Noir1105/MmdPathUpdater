using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using Xunit;

namespace MmdPathUpdater.Tests
{
    public class PathTextTests
    {
        [Theory]
        [InlineData(@"D:\Effects\a.fx", new[] { "D:", "Effects", "a.fx" })]
        [InlineData(@"D:/Effects/a.fx", new[] { "D:", "Effects", "a.fx" })]
        [InlineData(@"D:\", new[] { "D:" })]
        [InlineData(@"UserFile\Model\a.pmx", new[] { "UserFile", "Model", "a.pmx" })]
        [InlineData(@"\\server\share\a.pmx", new[] { @"\\server", "share", "a.pmx" })]
        [InlineData("", new string[0])]
        public void Splits_a_location_into_its_parts(string location, string[] expected)
        {
            Assert.Equal(expected, PathText.Split(location));
        }

        [Fact]
        public void Tidies_locations_and_compares_them_ignoring_case()
        {
            Assert.Equal(@"D:\Effects", PathText.Normalize(@"  D:/Effects\ "));
            Assert.Equal("D:", PathText.Normalize(@"D:\"));
            Assert.Equal(@"D:\", PathText.Display("D:"));
            Assert.True(PathText.Same(@"d:\effects\A.FX", @"D:\Effects\a.fx"));
            Assert.True(PathText.IsFull(@"D:\a.fx"));
            Assert.True(PathText.IsFull(@"\\server\share\a.fx"));
            Assert.False(PathText.IsFull(@"UserFile\Model\a.pmx"));
            Assert.Equal("a.fx", PathText.FileName(@"D:\Effects\a.fx"));
            Assert.Equal(".fx", PathText.Extension(@"D:\Effects\A.FX"));
            Assert.Equal(@"D:\Effects", PathText.Folder(@"D:\Effects\a.fx"));
            Assert.Equal(@"D:\Effects\a.fx", PathText.Join(@"D:\Effects\", @"\a.fx"));
        }
    }

    public class MappingRuleTests
    {
        private static Func<string, bool> Existing(params string[] files)
        {
            var set = new HashSet<string>(files, StringComparer.OrdinalIgnoreCase);
            return set.Contains;
        }

        [Fact]
        public void The_worked_example_from_the_design_document()
        {
            // You moved D:\Effects into E:\MMD and located one file by hand.
            MappingRule rule = MappingRule.Learn(
                @"D:\Effects\ikClut\ikClut.x", @"E:\MMD\Effects\ikClut\ikClut.x", RuleSource.You);

            Assert.False(rule.SingleFile);
            Assert.Equal("D:", rule.OldFolder);
            Assert.Equal(@"E:\MMD", rule.NewFolder);

            Func<string, bool> exists = Existing(
                @"E:\MMD\Effects\Diffusion7\Diffusion.x",
                @"E:\MMD\Effects\SvSSAO\SvSSAO.x");

            Assert.Equal(@"E:\MMD\Effects\Diffusion7\Diffusion.x", rule.Try(@"D:\Effects\Diffusion7\Diffusion.x", exists));
            Assert.Equal(@"E:\MMD\Effects\SvSSAO\SvSSAO.x", rule.Try(@"D:\Effects\SvSSAO\SvSSAO.x", exists));
            Assert.Null(rule.Try(@"D:\Models\Miku\miku.pmx", exists)); // nothing there: left alone
        }

        [Fact]
        public void Only_the_part_that_differs_becomes_the_rule()
        {
            MappingRule rule = MappingRule.Learn(@"D:\MMD\Old\Shaders\full.fx", @"D:\MMD\New\Shaders\full.fx", RuleSource.You);

            Assert.Equal(@"D:\MMD\Old", rule.OldFolder);
            Assert.Equal(@"D:\MMD\New", rule.NewFolder);
        }

        [Fact]
        public void A_renamed_file_gives_a_rule_for_that_one_file_only()
        {
            MappingRule rule = MappingRule.Learn(@"D:\Models\miku.pmx", @"D:\Models\miku_v2.pmx", RuleSource.You);

            Assert.True(rule.SingleFile);
            Assert.Equal(@"D:\Models\miku_v2.pmx", rule.Try(@"d:\models\MIKU.pmx", _ => true));
            Assert.Null(rule.Try(@"D:\Models\rin.pmx", _ => true));
        }

        [Fact]
        public void Nothing_is_learned_when_old_and_new_are_the_same()
        {
            Assert.Null(MappingRule.Learn(@"D:\Models\miku.pmx", @"d:\models\MIKU.PMX", RuleSource.You));
        }

        [Fact]
        public void A_location_relative_to_the_MMD_folder_gives_a_single_file_rule()
        {
            MappingRule rule = MappingRule.Learn(@"UserFile\Model\miku.pmx", @"E:\MMD\Models\miku.pmx", RuleSource.You);

            Assert.True(rule.SingleFile);
            Assert.Equal(@"E:\MMD\Models\miku.pmx", rule.Try(@"UserFile\Model\miku.pmx", _ => true));
        }

        [Fact]
        public void A_rule_matches_whole_folder_names_only()
        {
            var rule = new MappingRule(@"D:\Effects", @"E:\Effects", false, RuleSource.Typed);

            Assert.Equal(@"E:\Effects\a.fx", rule.Try(@"D:\Effects\a.fx", _ => true));
            Assert.Equal(@"E:\Effects\Sub\a.fx", rule.Try(@"d:\effects\Sub\a.fx", _ => true));
            Assert.Null(rule.Try(@"D:\Effects2\a.fx", _ => true));
            Assert.Null(rule.Try(@"D:\Effects", _ => true));
            Assert.Null(rule.Try(@"C:\Effects\a.fx", _ => true));
        }

        [Fact]
        public void A_rule_never_invents_a_location()
        {
            var rule = new MappingRule(@"D:\Effects", @"E:\Effects", false, RuleSource.Typed);

            Assert.Null(rule.Try(@"D:\Effects\a.fx", _ => false));
            Assert.Equal(@"E:\Effects\a.fx", rule.Apply(@"D:\Effects\a.fx")); // "would be here", unchecked
        }

        [Fact]
        public void Rules_that_say_the_same_thing_are_recognised_as_the_same()
        {
            var a = new MappingRule(@"D:\Effects\", @"E:\effects", false, RuleSource.You);
            var b = new MappingRule(@"d:\effects", @"E:\Effects", false, RuleSource.Typed);
            var c = new MappingRule(@"D:\Effects", @"F:\Effects", false, RuleSource.Typed);

            Assert.True(a.SameAs(b));
            Assert.False(a.SameAs(c));
        }
    }

    public class FileIndexTests
    {
        private static FakeFileOps Library()
        {
            return new FakeFileOps().AddFiles(
                @"E:\MMD\Effects\ikClut\ikClut.x",
                @"E:\MMD\Characters\Miku\miku.pmx",
                @"E:\MMD\Effects\Shaders\full.fx",
                @"E:\MMD\Effects\ray\full.fx",
                @"E:\MMD\Effects\A\main.fx",
                @"E:\MMD\Effects\B\main.fx",
                @"E:\MMD\readme.txt");
        }

        private static FileIndex Built(FakeFileOps disk, params string[] wanted)
        {
            var index = new FileIndex(disk);
            index.Build(new[] { @"E:\MMD" }, wanted);
            return index;
        }

        [Fact]
        public void A_name_that_exists_once_is_a_match()
        {
            IndexResult result = Built(Library(), @"D:\Models\Miku\miku.pmx").Find(@"D:\Models\Miku\miku.pmx");

            Assert.Equal(FindKind.Match, result.Kind);
            Assert.Equal(@"E:\MMD\Characters\Miku\miku.pmx", result.Best);
        }

        [Fact]
        public void A_name_that_is_nowhere_is_not_found()
        {
            IndexResult result = Built(Library(), @"D:\Models\rin.pmx").Find(@"D:\Models\rin.pmx");

            Assert.Equal(FindKind.NotFound, result.Kind);
            Assert.Null(result.Best);
        }

        [Fact]
        public void Among_several_the_one_whose_folders_look_most_like_the_old_location_wins()
        {
            IndexResult result = Built(Library(), @"D:\Old\Shaders\full.fx").Find(@"D:\Old\Shaders\full.fx");

            Assert.Equal(FindKind.Match, result.Kind);
            Assert.Equal(@"E:\MMD\Effects\Shaders\full.fx", result.Best);
            Assert.Equal(2, result.Candidates.Count);
        }

        [Fact]
        public void An_exact_tie_is_left_to_the_user()
        {
            IndexResult result = Built(Library(), @"D:\Somewhere\main.fx").Find(@"D:\Somewhere\main.fx");

            Assert.Equal(FindKind.Choose, result.Kind);
            Assert.Equal(new[] { @"E:\MMD\Effects\A\main.fx", @"E:\MMD\Effects\B\main.fx" }, result.Candidates.ToArray());
        }

        [Fact]
        public void Names_are_matched_ignoring_case()
        {
            Assert.Equal(FindKind.Match, Built(Library(), @"D:\x\IKCLUT.X").Find(@"D:\x\IKCLUT.X").Kind);
        }

        [Fact]
        public void Only_names_that_are_wanted_are_remembered()
        {
            FileIndex index = Built(Library(), @"D:\Models\Miku\miku.pmx");

            Assert.Equal(7, index.FilesSeen);
            Assert.Equal(FindKind.NotFound, index.Find(@"D:\x\ikClut.x").Kind); // present on disk, but was not asked for
        }

        [Fact]
        public void A_folder_that_cannot_be_opened_is_skipped_and_the_rest_is_still_searched()
        {
            FakeFileOps disk = Library();
            disk.UnreadableFolders.Add(@"E:\MMD\Characters");

            FileIndex index = Built(disk, @"D:\Models\Miku\miku.pmx", @"D:\x\ikClut.x");

            Assert.Equal(FindKind.NotFound, index.Find(@"D:\Models\Miku\miku.pmx").Kind);
            Assert.Equal(FindKind.Match, index.Find(@"D:\x\ikClut.x").Kind);
        }

        [Fact]
        public void A_folder_that_does_not_exist_is_ignored()
        {
            var index = new FileIndex(Library());
            index.Build(new[] { @"Q:\Nowhere", @"E:\MMD" }, new[] { @"D:\x\ikClut.x" });

            Assert.Equal(FindKind.Match, index.Find(@"D:\x\ikClut.x").Kind);
        }

        [Fact]
        public void Searching_more_folders_adds_to_what_is_known()
        {
            FakeFileOps disk = Library().AddFile(@"F:\More\rin.pmx");
            var index = new FileIndex(disk);
            index.Build(new[] { @"E:\MMD" }, new[] { @"D:\m\miku.pmx", @"D:\m\rin.pmx" });
            Assert.Equal(FindKind.NotFound, index.Find(@"D:\m\rin.pmx").Kind);

            index.Build(new[] { @"F:\More", @"E:\MMD" }, new[] { @"D:\m\miku.pmx", @"D:\m\rin.pmx" });

            Assert.Equal(FindKind.Match, index.Find(@"D:\m\rin.pmx").Kind);
            Assert.Single(index.Find(@"D:\m\miku.pmx").Candidates); // not listed twice
        }

        [Fact]
        public void A_long_search_can_be_stopped()
        {
            var cancel = new CancellationTokenSource();
            cancel.Cancel();

            Assert.Throws<OperationCanceledException>(() =>
                new FileIndex(Library()).Build(new[] { @"E:\MMD" }, new[] { @"D:\x\ikClut.x" }, cancel.Token));
        }
    }

    public class MmdPathResolverTests
    {
        private const string Mmd = @"C:\MMD";
        private const string Project = @"C:\Projects\Dance";

        private static FindResult Check(FakeFileOps disk, string location, bool mmdKnown, out string foundAt, bool inUse = true)
        {
            var resolver = new MmdPathResolver(disk, mmdKnown ? new[] { Mmd } : null);
            return resolver.Check(location, inUse, Project, out foundAt);
        }

        [Fact]
        public void A_full_location_that_exists_is_found()
        {
            var disk = new FakeFileOps().AddFile(@"D:\Models\miku.pmx");

            Assert.Equal(FindResult.Found, Check(disk, @"D:\Models\miku.pmx", false, out string at));
            Assert.Equal(@"D:\Models\miku.pmx", at);
        }

        [Fact]
        public void A_full_location_that_does_not_exist_is_missing()
        {
            Assert.Equal(FindResult.Missing, Check(new FakeFileOps(), @"D:\Models\miku.pmx", true, out _));
        }

        [Fact]
        public void An_empty_slot_or_switched_off_media_is_ignored()
        {
            var disk = new FakeFileOps();

            Assert.Equal(FindResult.Ignored, Check(disk, "", true, out _));
            Assert.Equal(FindResult.Ignored, Check(disk, @"D:\Music\song.wav", true, out _, inUse: false));
        }

        [Fact]
        public void A_relative_location_is_looked_for_under_the_MMD_folder()
        {
            var disk = new FakeFileOps().AddFile(@"C:\MMD\UserFile\Model\miku.pmx");

            Assert.Equal(FindResult.Found, Check(disk, @"UserFile\Model\miku.pmx", true, out string at));
            Assert.Equal(@"C:\MMD\UserFile\Model\miku.pmx", at);
        }

        [Fact]
        public void A_relative_location_is_also_looked_for_beside_the_project()
        {
            var disk = new FakeFileOps().AddFile(@"C:\Projects\Dance\Assets\stage.x");

            Assert.Equal(FindResult.Found, Check(disk, @"Assets\stage.x", true, out _));
            Assert.Equal(FindResult.Found, Check(disk, @"Assets\stage.x", false, out _));
        }

        [Fact]
        public void A_relative_location_cannot_be_judged_until_the_MMD_folder_is_known()
        {
            var disk = new FakeFileOps();

            Assert.Equal(FindResult.Unknown, Check(disk, @"UserFile\Model\miku.pmx", false, out _));
            Assert.Equal(FindResult.Missing, Check(disk, @"UserFile\Model\miku.pmx", true, out _));
        }

        [Fact]
        public void A_full_location_that_mentions_UserFile_is_also_tried_under_this_PCs_MMD_folder()
        {
            // The project came from another PC where MMD lived somewhere else.
            var disk = new FakeFileOps().AddFile(@"C:\MMD\UserFile\Stage\stage.pmx");

            Assert.Equal(FindResult.Found, Check(disk, @"X:\Other PC\MMD\UserFile\Stage\stage.pmx", true, out string at));
            Assert.Equal(@"C:\MMD\UserFile\Stage\stage.pmx", at);
        }

        [Theory]
        [InlineData(@"D:\Gone\old.pmd", @"C:\MMD\UserFile\Model\old.pmd")]
        [InlineData(@"D:\Gone\stage.x", @"C:\MMD\UserFile\Accessory\stage.x")]
        [InlineData(@"D:\Gone\thing.vac", @"C:\MMD\UserFile\Accessory\thing.vac")]
        [InlineData(@"D:\Gone\song.wav", @"C:\MMD\UserFile\Wave\song.wav")]
        public void Old_style_files_fall_back_to_MMDs_standard_folders(string location, string standardPlace)
        {
            var disk = new FakeFileOps().AddFile(standardPlace);

            Assert.Equal(FindResult.Found, Check(disk, location, true, out string at));
            Assert.Equal(standardPlace, at);
        }

        [Fact]
        public void Newer_model_files_do_not_get_that_fallback()
        {
            var disk = new FakeFileOps().AddFile(@"C:\MMD\UserFile\Model\miku.pmx");

            Assert.Equal(FindResult.Missing, Check(disk, @"D:\Gone\miku.pmx", true, out _));
        }
    }
}
