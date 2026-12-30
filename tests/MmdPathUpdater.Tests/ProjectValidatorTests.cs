using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// "Is this changed file safe to open?" Each test damages a correctly changed file
    /// in one particular way and expects the check to notice.
    /// </summary>
    public class ProjectValidatorTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);
        private const string NewModel = @"E:\Library\Models\Sample\sample.pmx";

        // ---- .pmm ----------------------------------------------------------------------

        private sealed class PmmCase
        {
            public PmmFile File;
            public byte[] Original;
            public byte[] Changed;
            public Dictionary<PathField, string> Changes;

            public PmmCase()
            {
                Original = PmmBuilder.Typical().Build();
                File = new PmmFile(@"C:\Projects\dance.pmm", Japanese);
                File.Parse(Original);
                Changes = new Dictionary<PathField, string> { [File.Fields[0]] = NewModel };
                Changed = File.BuildChanged(Original, Changes).Bytes;
            }

            public List<string> Check() => ProjectValidator.Check(File, Original, Changed, Changes);
        }

        [Fact]
        public void A_correctly_changed_project_passes_every_check()
        {
            Assert.Empty(new PmmCase().Check());
        }

        [Fact]
        public void A_byte_that_differs_outside_the_changed_slot_is_noticed()
        {
            var c = new PmmCase();
            c.Changed[40] ^= 0x01; // somewhere in the header, which the reader skips over

            Assert.Contains(c.Check(), f => f.Contains("outside the changed slots"));
        }

        [Fact]
        public void A_slot_that_was_not_meant_to_change_is_noticed()
        {
            var c = new PmmCase();
            c.Changed[c.File.Fields[1].Offset + 3] ^= 0x01;

            Assert.Contains(c.Check(), f => f.Contains("outside the changed slots"));
        }

        [Fact]
        public void A_slot_holding_something_other_than_intended_is_noticed()
        {
            var c = new PmmCase();
            c.Changed[c.File.Fields[0].Offset] = (byte)'Z';

            Assert.Contains(c.Check(), f => f.Contains("does not hold the intended location"));
        }

        [Fact]
        public void Old_bytes_left_behind_the_new_location_are_noticed()
        {
            var c = new PmmCase();
            c.Changed[c.File.Fields[0].Offset + 200] = 7;

            Assert.Contains(c.Check(), f => f.Contains("does not hold the intended location"));
        }

        [Fact]
        public void A_project_that_no_longer_reads_to_its_end_is_noticed()
        {
            var c = new PmmCase();
            c.Changed = c.Changed.Take(c.Changed.Length / 2).ToArray();

            Assert.Contains(c.Check(), f => f.Contains("does not read back"));
        }

        [Fact]
        public void A_project_that_grew_is_noticed()
        {
            var c = new PmmCase();
            c.Changed = c.Changed.Concat(new byte[] { 0 }).ToArray();

            Assert.NotEmpty(c.Check());
        }

        // ---- .emm ----------------------------------------------------------------------

        private sealed class EmmCase
        {
            public EmmFile File;
            public byte[] Original;
            public byte[] Changed;
            public Dictionary<PathField, string> Changes;
            public PathField Slot;

            public EmmCase()
            {
                Original = EmmBuilder.Typical().Build();
                File = new EmmFile(@"C:\Projects\dance.emm", Japanese);
                File.Parse(Original);
                Slot = File.Fields.Single(f => f.Label == "Pmd2 in [Object]");
                Changes = new Dictionary<PathField, string> { [Slot] = NewModel };
                Changed = File.BuildChanged(Original, Changes).Bytes;
            }

            public List<string> Check() => ProjectValidator.Check(File, Original, Changed, Changes);

            /// <summary>Replaces the first occurrence of some text in the changed file.</summary>
            public void Replace(string find, string with)
            {
                string text = Japanese.GetString(Changed);
                int at = text.IndexOf(find, StringComparison.Ordinal);
                Assert.True(at >= 0, "test text not found: " + find);
                Changed = Japanese.GetBytes(text.Substring(0, at) + with + text.Substring(at + find.Length));
            }
        }

        [Fact]
        public void A_correctly_changed_effect_file_passes_every_check()
        {
            Assert.Empty(new EmmCase().Check());
        }

        [Fact]
        public void A_line_that_changed_without_being_meant_to_is_noticed()
        {
            var c = new EmmCase();
            c.Replace("Pmd2.show = true", "Pmd2.show = TRUE");

            Assert.Contains(c.Check(), f => f.Contains("was not meant to"));
        }

        [Fact]
        public void A_line_that_went_missing_is_noticed()
        {
            var c = new EmmCase();
            c.Replace("Pmd2[1] = none\r\n", "");

            Assert.Contains(c.Check(), f => f.Contains("number of lines"));
        }

        [Fact]
        public void A_value_other_than_the_intended_one_is_noticed()
        {
            var c = new EmmCase();
            c.Replace(NewModel, @"E:\Library\Models\Sample\sample.pmd");

            Assert.Contains(c.Check(), f => f.Contains("does not hold the intended location"));
        }

        [Fact]
        public void A_changed_line_break_is_noticed()
        {
            var c = new EmmCase();
            c.Replace(NewModel + "\r\n", NewModel + "\n");

            Assert.Contains(c.Check(), f => f.Contains("does not hold the intended location"));
        }

        [Fact]
        public void An_emptied_value_is_noticed_because_the_effect_program_would_refuse_the_file()
        {
            var c = new EmmCase();
            c.Replace("Pmd2 = " + NewModel, "Pmd2 = ");

            Assert.Contains(c.Check(), f => f.Contains("does not read back"));
        }

        [Fact]
        public void A_line_longer_than_the_effect_program_reads_is_noticed()
        {
            var c = new EmmCase();
            string endless = @"E:\" + new string('a', 1100) + ".pmx";
            c.Changes[c.Slot] = endless;
            c.Changed = EmmBuilder.Typical().Build();
            c.Changed = Japanese.GetBytes(Japanese.GetString(c.Changed)
                .Replace(@"Pmd2 = C:\MMD\Models\Sample\sample.pmx", "Pmd2 = " + endless));

            Assert.Contains(c.Check(), f => f.Contains("longer than"));
        }

        // ---- a .pmm together with its .emm ---------------------------------------------

        private static ProjectFile Pmm(string path = @"C:\Projects\dance.pmm")
        {
            var file = new PmmFile(path, Japanese);
            file.Parse(PmmBuilder.Typical().Build());
            return file;
        }

        private static ProjectFile Emm(string modelLine, string path = @"C:\Projects\dance.emm")
        {
            var file = new EmmFile(path, Japanese);
            file.Parse(new EmmBuilder()
                .Section("Info").Line("Version", "3")
                .Section("Object")
                    .Line("Acs1", @"C:\MMD\Effects\AutoLuminous\AutoLuminous.x")
                    .Line("Pmd2", modelLine)
                .Section("Effect").Line("Default", "none")
                .Build());
            Assert.True(file.CanBeChanged);
            return file;
        }

        [Fact]
        public void An_effect_file_whose_models_are_all_in_the_project_gives_no_warning()
        {
            Assert.Null(ProjectValidator.CheckPair(Pmm(), Emm(@"C:\MMD\Models\Sample\sample.pmx")));
        }

        [Fact]
        public void A_model_stored_under_another_folder_still_counts_when_its_file_name_matches()
        {
            Assert.Null(ProjectValidator.CheckPair(Pmm(), Emm(@"Z:\Elsewhere\SAMPLE.PMX")));
        }

        [Fact]
        public void A_model_the_project_does_not_have_gives_a_warning_that_names_it()
        {
            Problem problem = ProjectValidator.CheckPair(Pmm(), Emm(@"C:\MMD\Models\Other\other.pmx"));

            Assert.NotNull(problem);
            Assert.Equal(ProblemCode.UnknownModelInEffects, problem.Code);
            Assert.Equal(Severity.Warning, problem.Severity);
            Assert.Equal(@"C:\Projects\dance.emm", problem.Subject);
            Assert.Contains("other.pmx", problem.Detail);
            Assert.Equal(1, problem.Values[0]);
        }

        [Fact]
        public void Files_are_paired_by_folder_and_name_and_a_lone_effect_file_is_not_checked()
        {
            string unknown = @"C:\MMD\Models\Other\other.pmx";
            var loaded = new List<ProjectFile>
            {
                Pmm(@"C:\Projects\dance.pmm"),
                Emm(unknown, @"C:\Projects\DANCE.emm"),   // belongs to dance.pmm: checked
                Emm(unknown, @"C:\Projects\alone.emm"),   // its .pmm is not loaded: not checked
                Emm(unknown, @"C:\Other\dance.emm"),      // same name, other folder: not checked
            };

            List<Problem> problems = ProjectValidator.CheckPairs(loaded);

            Assert.Single(problems);
            Assert.Equal(@"C:\Projects\DANCE.emm", problems[0].Subject);
        }
    }
}
