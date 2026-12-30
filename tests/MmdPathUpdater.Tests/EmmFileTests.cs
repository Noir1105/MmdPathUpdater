using System.Collections.Generic;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    public class EmmFileTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);
        private static readonly Encoding Chinese = Encoding.GetEncoding(936);

        private static EmmFile Read(byte[] bytes, Encoding encoding = null)
        {
            var file = (EmmFile)ProjectFile.Create(@"C:\MMD\Projects\test.emm", encoding ?? Japanese);
            file.Parse(bytes);
            return file;
        }

        private static Dictionary<PathField, string> Change(EmmFile file, string from, string to)
        {
            return file.Fields.Where(f => f.Text == from).ToDictionary(f => f, f => to);
        }

        // ---- Reading -------------------------------------------------------------------

        [Fact]
        public void Finds_every_location_and_nothing_else()
        {
            EmmFile file = Read(EmmBuilder.Typical().Build());

            Assert.True(file.CanBeChanged);
            Assert.Equal(
                new[]
                {
                    @"Accessory|C:\MMD\Effects\AutoLuminous\AutoLuminous.x",
                    @"Model|C:\MMD\Models\Sample\sample.pmx",
                    @"Effect|C:\MMD\Effects\Shader\full.fx",
                    @"Effect|C:\MMD\Effects\Shader\skin.fx",
                    @"Effect|C:\MMD\Effects\Shader\shadow.fxsub",
                },
                file.Fields.Select(f => f.Kind + "|" + f.Text).ToArray());
        }

        [Fact]
        public void Names_each_slot_by_its_key_and_section()
        {
            EmmFile file = Read(EmmBuilder.Typical().Build());

            Assert.Equal("Acs1 in [Object]", file.Fields[0].Label);
            Assert.Equal("Pmd2[0] in [Effect]", file.Fields[3].Label);
            Assert.Equal("Pmd2 in [Effect@LightMap]", file.Fields[4].Label);
        }

        [Fact]
        public void The_default_effect_counts_as_a_location_when_it_is_a_file()
        {
            byte[] bytes = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd1", @"C:\MMD\Models\a.pmx")
                .Section("Effect").Line("Default", @"C:\MMD\Effects\default.fx")
                .Build();

            Assert.Contains(Read(bytes).Fields, f => f.Text == @"C:\MMD\Effects\default.fx" && f.Kind == PathKind.Effect);
        }

        [Fact]
        public void Extra_tabs_with_numbered_names_and_nested_owners_are_read()
        {
            byte[] bytes = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd6", @"C:\MMD\Models\a.pmx").Line("Pmd7", @"C:\MMD\Models\b.pmx")
                .Section("Effect").Line("Default", "none")
                .Section("Effect@VolumetricMap").Line("Owner", "Pmd6@FogMap").Line("Pmd7", @"C:\MMD\Effects\v0.fx")
                .Section("Effect@VolumetricMap(1)").Line("Owner", "Pmd7@FogMap").Line("Pmd6", @"C:\MMD\Effects\v1.fx")
                .Build();

            EmmFile file = Read(bytes);

            Assert.True(file.CanBeChanged);
            Assert.Contains(file.Fields, f => f.Label == "Pmd7 in [Effect@VolumetricMap]");
            Assert.Contains(file.Fields, f => f.Label == "Pmd6 in [Effect@VolumetricMap(1)]");
        }

        [Fact]
        public void A_location_relative_to_the_MMD_folder_is_kept_as_written()
        {
            byte[] bytes = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd1", @"UserFile\Model\miku.pmx")
                .Section("Effect").Line("Default", "none")
                .Build();

            Assert.Equal(@"UserFile\Model\miku.pmx", Read(bytes).Fields.Single().Text);
        }

        [Fact]
        public void Japanese_characters_whose_second_byte_looks_like_a_backslash_are_read_whole()
        {
            // In the Japanese character set, ソ 表 能 each end in the same byte as "\".
            const string tricky = @"C:\MMD\Models\ソフト表示\能力.pmx";
            byte[] bytes = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd1", tricky)
                .Section("Effect").Line("Default", "none")
                .Build();

            Assert.Equal(tricky, Read(bytes).Fields.Single().Text);
        }

        [Fact]
        public void Unusual_spacing_around_the_equals_sign_is_accepted()
        {
            byte[] bytes = new EmmBuilder()
                .Section("Info").Raw("Version=3")
                .Section("Object").Raw(@"Pmd1   =   C:\MMD\Models\a.pmx  ")
                .Section("Effect").Raw("Default=none")
                .Build();

            Assert.Equal(@"C:\MMD\Models\a.pmx", Read(bytes).Fields.Single().Text);
        }

        // ---- Files that must be left alone ---------------------------------------------

        [Theory]
        [InlineData("1")]
        [InlineData("2")]
        public void An_older_effect_file_is_recognised_and_not_changed(string version)
        {
            byte[] bytes = new EmmBuilder()
                .Section("Info").Line("Version", version)
                .Section("Object").Line("Pmd1", @"C:\MMD\Models\a.pmx")
                .Section("Effect").Line("Default", "none")
                .Build();

            EmmFile file = Read(bytes);

            Assert.False(file.CanBeChanged);
            Assert.Equal(ProblemCode.OldEffectFile, file.LoadProblem.Code);
            Assert.Empty(file.Fields);
        }

        public static IEnumerable<object[]> BrokenFiles()
        {
            EmmBuilder Info() => new EmmBuilder().Section("Info").Line("Version", "3");

            yield return new object[] { "no [Effect]", Info().Section("Object").Line("Pmd1", "a.pmx").Build() };
            yield return new object[] { "no [Object]", Info().Section("Effect").Line("Default", "none").Build() };
            yield return new object[] { "no [Info]", new EmmBuilder().Section("Object").Line("Pmd1", "a.pmx").Section("Effect").Line("Default", "none").Build() };
            yield return new object[] { "unknown version", new EmmBuilder().Section("Info").Line("Version", "9").Section("Object").Line("Pmd1", "a.pmx").Section("Effect").Line("Default", "none").Build() };
            yield return new object[] { "Default not first", Info().Section("Object").Line("Pmd1", "a.pmx").Section("Effect").Line("Pmd1", "a.fx").Line("Default", "none").Build() };
            yield return new object[] { "Owner not first", Info().Section("Object").Line("Pmd1", "a.pmx").Section("Effect").Line("Default", "none").Section("Effect@Map").Line("Pmd1", "a.fx").Build() };
            yield return new object[] { "section twice", Info().Section("Object").Line("Pmd1", "a.pmx").Section("Effect").Line("Default", "none").Section("Object").Line("Pmd2", "b.pmx").Build() };
            yield return new object[] { "empty value", Info().Section("Object").Raw("Pmd1 = ").Section("Effect").Line("Default", "none").Build() };
            yield return new object[] { "section not closed", Info().Raw("[Object").Line("Pmd1", "a.pmx").Section("Effect").Line("Default", "none").Build() };
            yield return new object[] { "empty file", new byte[0] };
            yield return new object[] { "not text at all", new byte[] { 0x50, 0x6F, 0x6C, 0x79, 0x00, 0xFF, 0x10, 0x00 } };
        }

        [Theory]
        [MemberData(nameof(BrokenFiles))]
        public void A_file_MME_would_refuse_is_not_changed(string what, byte[] bytes)
        {
            EmmFile file = Read(bytes);

            Assert.False(file.CanBeChanged, what);
            Assert.Equal(ProblemCode.Unreadable, file.LoadProblem.Code);
            Assert.Empty(file.Fields);
        }

        // ---- Changing ------------------------------------------------------------------

        [Fact]
        public void Saving_without_changes_gives_identical_bytes()
        {
            byte[] original = EmmBuilder.Typical().Build();
            EmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original, new Dictionary<PathField, string>());

            Assert.True(result.Ok);
            Assert.Equal(original, result.Bytes);
        }

        [Fact]
        public void A_change_touches_only_the_intended_value()
        {
            EmmBuilder builder = EmmBuilder.Typical();
            byte[] original = builder.Build();
            EmmFile file = Read(original);
            const string from = @"C:\MMD\Effects\Shader\full.fx";
            const string to = @"E:\Assets\Effects\Shader\full.fx";

            BuildResult result = file.BuildChanged(original, Change(file, from, to));

            Assert.True(result.Ok);
            string expected = builder.BuildText().Replace("Pmd2 = " + from, "Pmd2 = " + to);
            Assert.Equal(expected, Japanese.GetString(result.Bytes));
        }

        [Fact]
        public void Several_changes_of_different_lengths_all_land_in_the_right_place()
        {
            EmmBuilder builder = EmmBuilder.Typical();
            byte[] original = builder.Build();
            EmmFile file = Read(original);
            var changes = new Dictionary<PathField, string>();
            foreach (PathField field in file.Fields)
            {
                if (field.Text.EndsWith("AutoLuminous.x")) changes[field] = @"E:\AL.x";                                   // shorter
                if (field.Text.EndsWith("sample.pmx")) changes[field] = @"E:\A much longer folder name\モデル\sample.pmx"; // longer
                if (field.Text.EndsWith("shadow.fxsub")) changes[field] = @"E:\Effects\shadow.fxsub";
            }

            BuildResult result = file.BuildChanged(original, changes);

            Assert.True(result.Ok);
            EmmFile reread = Read(result.Bytes);
            Assert.True(reread.CanBeChanged);
            Assert.Equal(
                new[]
                {
                    @"E:\AL.x",
                    @"E:\A much longer folder name\モデル\sample.pmx",
                    @"C:\MMD\Effects\Shader\full.fx",
                    @"C:\MMD\Effects\Shader\skin.fx",
                    @"E:\Effects\shadow.fxsub",
                },
                reread.Fields.Select(f => f.Text).ToArray());

            // Every line that was not changed is exactly as before.
            string[] before = builder.BuildText().Split('\n');
            string[] after = Japanese.GetString(result.Bytes).Split('\n');
            Assert.Equal(before.Length, after.Length);
            int different = Enumerable.Range(0, before.Length).Count(i => before[i] != after[i]);
            Assert.Equal(3, different);
        }

        [Fact]
        public void The_spacing_around_a_changed_value_is_kept()
        {
            byte[] original = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object").Raw(@"Pmd1   =   C:\MMD\Models\a.pmx  ")
                .Section("Effect").Line("Default", "none")
                .Build();
            EmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original, Change(file, @"C:\MMD\Models\a.pmx", @"E:\a.pmx"));

            Assert.Contains("Pmd1   =   E:\\a.pmx  \r\n", Japanese.GetString(result.Bytes));
        }

        [Fact]
        public void A_file_with_plain_line_breaks_keeps_them()
        {
            byte[] original = EmmBuilder.Typical().WithUnixLineBreaks().Build();
            EmmFile file = Read(original);
            Assert.Equal(5, file.Fields.Count);

            BuildResult result = file.BuildChanged(original, Change(file, @"C:\MMD\Models\Sample\sample.pmx", @"E:\sample.pmx"));

            Assert.True(result.Ok);
            Assert.DoesNotContain((byte)'\r', result.Bytes);
            Assert.Contains(Read(result.Bytes).Fields, f => f.Text == @"E:\sample.pmx");
        }

        [Fact]
        public void A_file_saved_on_a_Chinese_PC_is_read_and_changed_in_Chinese()
        {
            const string from = @"C:\MMD\模型\测试.pmx";
            const string to = @"D:\资源\测试.pmx";
            byte[] original = new EmmBuilder(Chinese)
                .Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd1", from)
                .Section("Effect").Line("Default", "none")
                .Build();
            EmmFile file = Read(original, Chinese);
            Assert.Equal(from, file.Fields.Single().Text);

            BuildResult result = file.BuildChanged(original, Change(file, from, to));

            Assert.True(result.Ok);
            Assert.Equal(to, Read(result.Bytes, Chinese).Fields.Single().Text);
        }

        // ---- Changes that must be refused ----------------------------------------------

        [Fact]
        public void Characters_MMD_cannot_read_are_refused_and_nothing_is_produced()
        {
            byte[] original = EmmBuilder.Typical().Build();
            EmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original,
                Change(file, @"C:\MMD\Models\Sample\sample.pmx", "E:\\모델\\sample.pmx"));

            Assert.False(result.Ok);
            Assert.Null(result.Bytes);
            Problem problem = Assert.Single(result.Problems);
            Assert.Equal(ProblemCode.UnsupportedCharacters, problem.Code);
            Assert.Contains("모", (string)problem.Values[0]);
        }

        [Fact]
        public void A_location_too_long_for_one_line_is_refused()
        {
            byte[] original = EmmBuilder.Typical().Build();
            EmmFile file = Read(original);
            string tooLong = @"E:\" + new string('a', 1100) + ".pmx";

            BuildResult result = file.BuildChanged(original, Change(file, @"C:\MMD\Models\Sample\sample.pmx", tooLong));

            Assert.False(result.Ok);
            Assert.Equal(ProblemCode.PathTooLong, Assert.Single(result.Problems).Code);
        }

        [Theory]
        [InlineData(@"E:\My;Effects\full.fx")]
        [InlineData(@"E:\Effects #2\full.fx")]
        public void A_semicolon_or_hash_gives_a_warning_but_is_still_saved(string location)
        {
            byte[] original = EmmBuilder.Typical().Build();
            EmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original, Change(file, @"C:\MMD\Effects\Shader\full.fx", location));

            Assert.True(result.Ok);
            Problem problem = Assert.Single(result.Problems);
            Assert.Equal(ProblemCode.CommentCharacters, problem.Code);
            Assert.Equal(Severity.Warning, problem.Severity);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("E:\\a\r\nPmd9 = evil.fx")]
        public void An_empty_or_multi_line_location_is_refused(string location)
        {
            byte[] original = EmmBuilder.Typical().Build();
            EmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original, Change(file, @"C:\MMD\Effects\Shader\full.fx", location));

            Assert.False(result.Ok);
            Assert.Null(result.Bytes);
        }

        [Fact]
        public void Slots_read_from_different_contents_are_refused()
        {
            EmmFile file = Read(EmmBuilder.Typical().Build());
            byte[] somethingElse = new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object").Line("Pmd1", @"C:\Other\other.pmx")
                .Section("Effect").Line("Default", "none")
                .Build();

            BuildResult result = file.BuildChanged(somethingElse,
                Change(file, @"C:\MMD\Models\Sample\sample.pmx", @"E:\sample.pmx"));

            Assert.False(result.Ok);
            Assert.Equal(ProblemCode.InternalCheck, Assert.Single(result.Problems).Code);
        }
    }
}
