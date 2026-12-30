using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    public class PmmFileTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);
        private static readonly Encoding Chinese = Encoding.GetEncoding(936);

        private static PmmFile Read(byte[] bytes, Encoding encoding = null)
        {
            var file = (PmmFile)ProjectFile.Create(@"C:\MMD\Projects\test.pmm", encoding ?? Japanese);
            file.Parse(bytes);
            return file;
        }

        private static Dictionary<PathField, string> Change(PmmFile file, string from, string to)
        {
            return file.Fields.Where(f => f.Text == from).ToDictionary(f => f, f => to);
        }

        private static string[] Describe(IEnumerable<PathField> fields)
            => fields.Select(f => f.Kind + "@" + f.Offset + "=" + f.Text).ToArray();

        private static string[] Describe(IEnumerable<PmmBuilder.Slot> slots)
            => slots.Select(s => s.Kind + "@" + s.Offset + "=" + s.Text).ToArray();

        // ---- Reading -------------------------------------------------------------------

        [Fact]
        public void Finds_every_slot_at_the_expected_position()
        {
            PmmBuilder builder = PmmBuilder.Typical();
            PmmFile file = Read(builder.Build());

            Assert.True(file.CanBeChanged, file.LoadProblem?.ToString());
            Assert.Equal(2, file.ModelCount);
            Assert.Equal(2, file.AccessoryCount);
            Assert.Equal(Describe(builder.ExpectedSlots), Describe(file.Fields));
        }

        [Fact]
        public void Projects_of_many_shapes_are_all_read_correctly()
        {
            var shapes = new Dictionary<string, PmmBuilder>
            {
                ["empty project"] = new PmmBuilder(),
                ["models only"] = PmmBuilder.Typical().With(b => b.Accessories.Clear()),
                ["accessories only"] = PmmBuilder.Typical().With(b => b.Models.Clear()),
                ["model with nothing in it"] = new PmmBuilder().With(b => b.Models.Add(new PmmBuilder.Model
                {
                    Bones = 0, Morphs = 0, Ik = 0, OutsideParents = 0, BoneKeys = 0, MorphKeys = 0, SettingKeys = 0,
                })),
                ["large model with many keys"] = new PmmBuilder().With(b => b.Models.Add(new PmmBuilder.Model
                {
                    Bones = 400, Morphs = 140, Ik = 16, OutsideParents = 66, BoneKeys = 9000, MorphKeys = 1300, SettingKeys = 7,
                })),
                ["many models"] = new PmmBuilder().With(b =>
                {
                    for (int i = 0; i < 40; i++)
                        b.Models.Add(new PmmBuilder.Model { Path = @"C:\MMD\Models\m" + i + ".pmx", Bones = i, Morphs = 40 - i, Ik = i % 3, OutsideParents = i % 5 });
                }),
                ["no keys anywhere"] = PmmBuilder.Typical().With(b => { b.CameraKeys = 0; b.LightKeys = 0; b.GravityKeys = 0; b.ShadowKeys = 0; }),
                ["all media slots used"] = PmmBuilder.Typical().With(b =>
                {
                    b.VideoPath = @"C:\MMD\Video\back.avi"; b.VideoOn = true;
                    b.PicturePath = @"C:\MMD\Pictures\back.bmp"; b.PictureOn = true;
                }),
                ["ends with nothing (before MMD 9.24)"] = PmmBuilder.Typical().With(b => b.End = PmmBuilder.Ending.Nothing),
                ["ends with a zero flag"] = PmmBuilder.Typical().With(b => b.End = PmmBuilder.Ending.FlagOff),
                ["no leftover bytes"] = PmmBuilder.Typical().With(b => b.LeftoverBytes = false),
            };

            foreach (KeyValuePair<string, PmmBuilder> shape in shapes)
            {
                PmmFile file = Read(shape.Value.Build());

                Assert.True(file.CanBeChanged, shape.Key + ": " + file.LoadProblem);
                Assert.Equal(Describe(shape.Value.ExpectedSlots), Describe(file.Fields));
            }
        }

        [Fact]
        public void A_location_ends_at_its_end_marker_and_leftover_bytes_are_ignored()
        {
            PmmBuilder builder = PmmBuilder.Typical();
            builder.LeftoverBytes = true;
            byte[] bytes = builder.Build();

            // The builder fills the rest of each slot with non-zero junk, as real files have.
            int slot = builder.ExpectedSlots[0].Offset;
            int length = Japanese.GetByteCount(builder.ExpectedSlots[0].Text);
            Assert.NotEqual(0, bytes[slot + length + 1]);

            Assert.Equal(builder.ExpectedSlots[0].Text, Read(bytes).Fields[0].Text);
        }

        [Fact]
        public void Empty_slots_are_not_listed_but_are_still_known_as_slots()
        {
            PmmBuilder builder = PmmBuilder.Typical(); // no video or picture
            PmmFile file = Read(builder.Build());

            Assert.DoesNotContain(file.Fields, f => f.Kind == PathKind.Video || f.Kind == PathKind.Picture);
            Assert.Equal(2 + 2 + 3, file.SlotOffsets.Count); // models + accessories + sound, video, picture
        }

        [Fact]
        public void Media_that_is_switched_off_is_marked_as_not_in_use()
        {
            PmmBuilder builder = PmmBuilder.Typical().With(b =>
            {
                b.SoundOn = false;
                b.VideoPath = @"C:\MMD\Video\back.avi"; b.VideoOn = true;
                b.PicturePath = @"C:\MMD\Pictures\back.bmp"; b.PictureOn = false;
            });
            PmmFile file = Read(builder.Build());

            Assert.False(file.Fields.Single(f => f.Kind == PathKind.Sound).InUse);
            Assert.True(file.Fields.Single(f => f.Kind == PathKind.Video).InUse);
            Assert.False(file.Fields.Single(f => f.Kind == PathKind.Picture).InUse);
            Assert.All(file.Fields.Where(f => f.Kind == PathKind.Model || f.Kind == PathKind.Accessory), f => Assert.True(f.InUse));
        }

        [Fact]
        public void Slots_are_named_after_the_model_or_accessory_they_belong_to()
        {
            PmmFile file = Read(PmmBuilder.Typical().Build());

            Assert.Equal("Model 2: ステージ", file.Fields[1].Label);
            Assert.Equal("Accessory 2: AutoLuminous.x", file.Fields[3].Label);
            Assert.Equal("Sound", file.Fields[4].Label);
        }

        // ---- Files that must be left alone ---------------------------------------------

        [Fact]
        public void A_project_from_MMD_8_or_earlier_is_recognised_and_not_changed()
        {
            byte[] bytes = PmmBuilder.Typical().With(b => b.Magic = "Polygon Movie maker 0001").Build();
            PmmFile file = Read(bytes);

            Assert.False(file.CanBeChanged);
            Assert.Equal(ProblemCode.OldFormat, file.LoadProblem.Code);
            Assert.Empty(file.Fields);
        }

        [Fact]
        public void An_unknown_format_number_is_not_changed()
        {
            byte[] bytes = PmmBuilder.Typical().With(b => b.Magic = "Polygon Movie maker 0003").Build();

            Assert.Equal(ProblemCode.Unreadable, Read(bytes).LoadProblem.Code);
        }

        [Theory]
        [InlineData(new byte[0])]
        [InlineData(new byte[] { 1, 2, 3 })]
        [InlineData(new byte[] { 0x5B, 0x49, 0x6E, 0x66, 0x6F, 0x5D, 0x0D, 0x0A })]
        public void Something_that_is_not_a_project_is_not_changed(byte[] bytes)
        {
            PmmFile file = Read(bytes);

            Assert.False(file.CanBeChanged);
            Assert.Equal(ProblemCode.NotAProject, file.LoadProblem.Code);
        }

        [Fact]
        public void A_file_cut_short_anywhere_is_refused_without_crashing()
        {
            byte[] whole = PmmBuilder.Typical().With(b => b.End = PmmBuilder.Ending.Nothing).Build();
            Assert.True(Read(whole).CanBeChanged);

            for (int length = 24; length < whole.Length; length += 5)
            {
                var cut = new byte[length];
                Array.Copy(whole, cut, length);

                PmmFile file = Read(cut);

                Assert.False(file.CanBeChanged, "cut at " + length);
                Assert.Equal(ProblemCode.Unreadable, file.LoadProblem.Code);
                Assert.Empty(file.Fields);
            }
        }

        [Theory]
        [InlineData(PmmBuilder.Ending.Nothing, new byte[] { 7 })]
        [InlineData(PmmBuilder.Ending.Nothing, new byte[] { 0, 0, 0 })]
        [InlineData(PmmBuilder.Ending.FlagOff, new byte[] { 0 })]
        [InlineData(PmmBuilder.Ending.PerModel, new byte[] { 0 })]
        public void Unexpected_bytes_after_the_end_make_the_file_unreadable(PmmBuilder.Ending ending, byte[] extra)
        {
            byte[] bytes = PmmBuilder.Typical().With(b => b.End = ending).Build().Concat(extra).ToArray();

            Assert.Equal(ProblemCode.Unreadable, Read(bytes).LoadProblem?.Code);
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(int.MaxValue)]
        [InlineData(1000000)]
        public void A_nonsense_count_inside_the_file_makes_it_unreadable(int count)
        {
            PmmBuilder builder = PmmBuilder.Typical();
            byte[] bytes = builder.Build();
            int boneCount = builder.ExpectedSlots[0].Offset + PmmFile.SlotSize + 1; // first model's bone count
            Array.Copy(BitConverter.GetBytes(count), 0, bytes, boneCount, 4);

            PmmFile file = Read(bytes);

            Assert.False(file.CanBeChanged);
            Assert.Equal(ProblemCode.Unreadable, file.LoadProblem.Code);
        }

        // ---- Changing ------------------------------------------------------------------

        [Fact]
        public void Saving_without_changes_gives_identical_bytes()
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original, new Dictionary<PathField, string>());

            Assert.True(result.Ok);
            Assert.Equal(original, result.Bytes);
        }

        [Fact]
        public void A_change_keeps_the_size_and_touches_only_that_slot()
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);
            const string from = @"C:\MMD\Stages\ステージ\stage.pmx";
            const string to = @"E:\Assets\Stages\新しいステージ\stage.pmx";
            PathField slot = file.Fields.Single(f => f.Text == from);

            BuildResult result = file.BuildChanged(original, Change(file, from, to));

            Assert.True(result.Ok);
            Assert.Equal(original.Length, result.Bytes.Length);
            for (int i = 0; i < original.Length; i++)
            {
                bool insideSlot = i >= slot.Offset && i < slot.Offset + PmmFile.SlotSize;
                if (!insideSlot) Assert.True(original[i] == result.Bytes[i], "byte " + i + " changed outside the slot");
            }

            PmmFile reread = Read(result.Bytes);
            Assert.True(reread.CanBeChanged);
            Assert.Equal(file.Fields.Select(f => f.Text == from ? to : f.Text).ToArray(),
                         reread.Fields.Select(f => f.Text).ToArray());
        }

        [Fact]
        public void The_rest_of_a_changed_slot_is_cleared()
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);
            PathField slot = file.Fields[0];
            const string to = @"E:\m.pmx";

            byte[] changed = file.BuildChanged(original, new Dictionary<PathField, string> { [slot] = to }).Bytes;

            int length = Japanese.GetByteCount(to);
            for (int i = slot.Offset + length; i < slot.Offset + PmmFile.SlotSize; i++)
                Assert.Equal(0, changed[i]);
        }

        [Fact]
        public void Several_slots_can_be_changed_at_once()
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);
            Dictionary<PathField, string> changes = file.Fields.ToDictionary(f => f, f => @"E:\New\" + f.Kind + f.Offset + ".x");

            BuildResult result = file.BuildChanged(original, changes);

            Assert.True(result.Ok);
            Assert.Equal(changes.Values.OrderBy(v => v), Read(result.Bytes).Fields.Select(f => f.Text).OrderBy(v => v));
        }

        [Fact]
        public void A_project_saved_on_a_Chinese_PC_is_read_and_changed_in_Chinese()
        {
            PmmBuilder builder = new PmmBuilder { Encoding = Chinese };
            builder.Models.Add(new PmmBuilder.Model { Name = "模型", Path = @"C:\MMD\模型\测试.pmx" });
            byte[] original = builder.Build();
            PmmFile file = Read(original, Chinese);
            Assert.Equal(@"C:\MMD\模型\测试.pmx", file.Fields.Single().Text);

            BuildResult result = file.BuildChanged(original, Change(file, @"C:\MMD\模型\测试.pmx", @"D:\资源\测试.pmx"));

            Assert.True(result.Ok);
            Assert.Equal(@"D:\资源\测试.pmx", Read(result.Bytes, Chinese).Fields.Single().Text);
        }

        // ---- Changes that must be refused ----------------------------------------------

        [Fact]
        public void The_longest_location_MMD_can_store_is_accepted_and_one_byte_more_is_refused()
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);
            PathField slot = file.Fields[0];
            string fits = @"E:\" + new string('a', 255 - 3 - 4) + ".pmx";      // 255 bytes
            string tooLong = @"E:\" + new string('a', 256 - 3 - 4) + ".pmx";   // 256 bytes

            BuildResult ok = file.BuildChanged(original, new Dictionary<PathField, string> { [slot] = fits });
            BuildResult refused = file.BuildChanged(original, new Dictionary<PathField, string> { [slot] = tooLong });

            Assert.True(ok.Ok);
            Assert.Equal(fits, Read(ok.Bytes).Fields[0].Text);
            Assert.False(refused.Ok);
            Assert.Null(refused.Bytes);
            Assert.Equal(ProblemCode.PathTooLong, Assert.Single(refused.Problems).Code);
        }

        [Fact]
        public void Japanese_characters_count_double_towards_the_length_limit()
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);
            PathField slot = file.Fields[0];
            string fits = @"E:\" + new string('あ', 124) + ".pmx";     // 3 + 248 + 4 = 255 bytes
            string tooLong = @"E:\" + new string('あ', 125) + ".pmx";  // 257 bytes

            Assert.True(file.BuildChanged(original, new Dictionary<PathField, string> { [slot] = fits }).Ok);
            Assert.Equal(ProblemCode.PathTooLong,
                Assert.Single(file.BuildChanged(original, new Dictionary<PathField, string> { [slot] = tooLong }).Problems).Code);
        }

        [Fact]
        public void Characters_MMD_cannot_read_are_refused_and_nothing_is_produced()
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original,
                new Dictionary<PathField, string> { [file.Fields[0]] = "E:\\모델\\sample.pmx" });

            Assert.False(result.Ok);
            Assert.Null(result.Bytes);
            Assert.Equal(ProblemCode.UnsupportedCharacters, Assert.Single(result.Problems).Code);
        }

        [Theory]
        [InlineData("")]
        [InlineData("  ")]
        [InlineData("E:\\a\0b.pmx")]
        public void An_empty_location_is_refused(string location)
        {
            byte[] original = PmmBuilder.Typical().Build();
            PmmFile file = Read(original);

            BuildResult result = file.BuildChanged(original, new Dictionary<PathField, string> { [file.Fields[0]] = location });

            Assert.False(result.Ok);
            Assert.Null(result.Bytes);
        }

        [Fact]
        public void Slots_read_from_different_contents_are_refused()
        {
            PmmFile file = Read(PmmBuilder.Typical().Build());
            byte[] somethingElse = PmmBuilder.Typical().With(b => b.Models[0].Path = @"C:\Other\other.pmx").Build();

            BuildResult result = file.BuildChanged(somethingElse,
                new Dictionary<PathField, string> { [file.Fields[0]] = @"E:\sample.pmx" });

            Assert.False(result.Ok);
            Assert.Equal(ProblemCode.InternalCheck, Assert.Single(result.Problems).Code);
        }

        [Fact]
        public void The_comparison_helper_spots_a_change_outside_the_slots()
        {
            byte[] before = PmmBuilder.Typical().Build();
            PmmFile file = Read(before);
            int slot = file.Fields[0].Offset;

            byte[] insideOnly = (byte[])before.Clone();
            insideOnly[slot + 3] ^= 0xFF;
            byte[] outside = (byte[])before.Clone();
            outside[slot - 1] ^= 0xFF;
            byte[] shorter = before.Take(before.Length - 1).ToArray();

            Assert.Equal(-1, PmmFile.FirstDifferenceOutsideSlots(before, insideOnly, new[] { slot }));
            Assert.Equal(slot - 1, PmmFile.FirstDifferenceOutsideSlots(before, outside, new[] { slot }));
            Assert.Equal(slot + 3, PmmFile.FirstDifferenceOutsideSlots(before, insideOnly, new int[0]));
            Assert.NotEqual(-1, PmmFile.FirstDifferenceOutsideSlots(before, shorter, new[] { slot }));
        }
    }
}
