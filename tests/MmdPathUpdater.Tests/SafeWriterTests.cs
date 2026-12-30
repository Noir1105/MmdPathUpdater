using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// Saving, on a pretend disk that can be told to fail, to damage what is written,
    /// or to "lose power" at any moment. The rule under test throughout: a project
    /// file is always either exactly the original or exactly the checked new version.
    /// </summary>
    public class SafeWriterTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        /// <summary>
        /// A project with its effect file, whose assets have all moved from C:\MMD to
        /// X:\New\MMD. One pick has been made, which fixes everything through a folder rule.
        /// </summary>
        private sealed class Scene
        {
            public const string Pmm = @"C:\Projects\dance.pmm";
            public const string Emm = @"C:\Projects\dance.emm";
            public const string Data = @"C:\AppData\MmdPathUpdater";
            public const string Backups = @"C:\Projects\_MmdPathUpdater_backup\2026-12-27 15.30.12";

            public readonly FakeFileOps Disk = new FakeFileOps();
            public readonly byte[] PmmBefore = PmmBuilder.Typical().Build();
            public readonly byte[] EmmBefore = EmmBuilder.Typical().Build();
            public readonly RelocationSession Session;
            public readonly SafeWriter Writer;

            public Scene()
            {
                Disk.AddFile(Pmm, PmmBefore).AddFile(Emm, EmmBefore);
                Disk.AddFiles(
                    @"X:\New\MMD\Models\Sample\sample.pmx",
                    @"X:\New\MMD\Stages\ステージ\stage.pmx",
                    @"X:\New\MMD\Accessories\Stage\stage.x",
                    @"X:\New\MMD\Effects\AutoLuminous\AutoLuminous.x",
                    @"X:\New\MMD\Music\song.wav",
                    @"X:\New\MMD\Effects\Shader\full.fx",
                    @"X:\New\MMD\Effects\Shader\skin.fx",
                    @"X:\New\MMD\Effects\Shader\shadow.fxsub");

                Session = new RelocationSession(Disk, Japanese);
                Session.AddProject(Pmm);
                Session.AddProject(Emm);
                Session.Fix(Session.RowFor(@"C:\MMD\Models\Sample\sample.pmx"),
                            @"X:\New\MMD\Models\Sample\sample.pmx", FixedBy.You);
                Assert.Equal(8, Session.Count(RowStatus.Fixed));

                Writer = NewWriter();
            }

            /// <summary>A writer as the program would create it when it starts again.</summary>
            public SafeWriter NewWriter()
                => new SafeWriter(Disk, Data, () => new DateTime(2026, 12, 27, 15, 30, 12)) { RetryDelayMs = 0 };

            public ApplyResult Apply() => Writer.Apply(Session.ChangeList());

            public byte[] PmmNow => Disk.Get(Pmm);

            public byte[] EmmNow => Disk.Get(Emm);

            public bool AnyTempFile => Disk.AllFiles.Any(f => f.EndsWith(SafeWriter.TempSuffix, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>What the two files look like after a clean, successful update.</summary>
        private static void Updated(out byte[] pmm, out byte[] emm)
        {
            var s = new Scene();
            s.Apply();
            pmm = s.PmmNow;
            emm = s.EmmNow;
        }

        private static ApplyItem Item(ApplyResult result, string file) => result.Items.Single(i => i.FilePath == file);

        private static byte[] Damaged(byte[] bytes)
        {
            var copy = (byte[])bytes.Clone();
            copy[copy.Length / 2] ^= 0x55;
            return copy;
        }

        // ---- the normal case -----------------------------------------------------------

        [Fact]
        public void Fixes_are_saved_into_both_files_and_a_safe_copy_of_each_is_kept()
        {
            var s = new Scene();

            ApplyResult result = s.Apply();

            Assert.False(result.StoppedBeforeSaving);
            Assert.Empty(result.Problems);
            Assert.Equal(2, result.Count(ApplyOutcome.Updated));
            Assert.All(result.Items, i => Assert.Empty(i.Problems));
            Assert.Equal(5, Item(result, Scene.Pmm).Locations);
            Assert.Equal(5, Item(result, Scene.Emm).Locations);

            // The safe copies are the originals, byte for byte.
            Assert.Equal(Scene.Backups + @"\dance.pmm", Item(result, Scene.Pmm).BackupPath);
            Assert.Equal(s.PmmBefore, s.Disk.Get(Scene.Backups + @"\dance.pmm"));
            Assert.Equal(s.EmmBefore, s.Disk.Get(Scene.Backups + @"\dance.emm"));

            // Loaded again, the projects point at the new places and nothing is missing.
            s.Session.ReloadAll();
            Assert.Equal(8, s.Session.Rows.Count);
            Assert.All(s.Session.Rows, r => Assert.Equal(RowStatus.Ok, r.Status));
            Assert.All(s.Session.Rows, r => Assert.StartsWith(@"X:\New\MMD\", r.OriginalPath));
            Assert.All(s.Session.Projects, p => Assert.Null(s.Session.StillMissingNote(p)));

            // Nothing is left lying around, and the update can be undone.
            Assert.False(s.AnyTempFile);
            Assert.Null(s.Writer.Unfinished());
            Assert.NotNull(s.Writer.LastUpdate());
        }

        [Fact]
        public void Only_the_projects_their_backup_folder_and_the_programs_own_folder_are_written_to()
        {
            var s = new Scene();
            List<string> assetsBefore = s.Disk.AllFiles.Where(f => f.StartsWith(@"X:\")).ToList();

            s.Apply();

            foreach (string line in s.Disk.Log)
            {
                // "write C:\a", "swap C:\a", "delete C:\a", "copy C:\a -> C:\b": the last location is what changed.
                int arrow = line.IndexOf(" -> ", StringComparison.Ordinal);
                string target = arrow >= 0 ? line.Substring(arrow + 4) : line.Substring(line.IndexOf(' ') + 1);
                Assert.True(target.StartsWith(@"C:\Projects\dance.")
                            || target.StartsWith(@"C:\Projects\_MmdPathUpdater_backup\")
                            || target.StartsWith(Scene.Data + @"\"),
                            "unexpected write: " + line);
            }

            Assert.Equal(assetsBefore, s.Disk.AllFiles.Where(f => f.StartsWith(@"X:\")).ToList());
        }

        [Fact]
        public void Only_the_locations_change_and_everything_else_in_the_files_stays_byte_for_byte()
        {
            var s = new Scene();
            s.Apply();

            // .pmm: same size, and identical outside the five changed slots.
            var pmm = (PmmFile)s.Session.Projects[0];
            Assert.Equal(s.PmmBefore.Length, s.PmmNow.Length);
            Assert.Equal(-1, PmmFile.FirstDifferenceOutsideSlots(s.PmmBefore, s.PmmNow, pmm.Fields.Select(f => f.Offset)));

            // .emm: the same text once the old folder is swapped for the new one.
            string before = Japanese.GetString(s.EmmBefore);
            string after = Japanese.GetString(s.EmmNow);
            Assert.Equal(before.Replace(@"C:\MMD\", @"X:\New\MMD\"), after);
        }

        // ---- trouble before anything is saved ------------------------------------------

        [Fact]
        public void A_project_changed_by_another_program_since_it_was_loaded_is_left_alone()
        {
            var s = new Scene();
            byte[] savedByMmd = PmmBuilder.Typical().With(b => b.SoundOn = false).Build();
            s.Disk.AddFile(Scene.Pmm, savedByMmd);

            ApplyResult result = s.Apply();

            Assert.Equal(ApplyOutcome.NotChanged, Item(result, Scene.Pmm).Outcome);
            Assert.Equal(ProblemCode.ChangedOutside, Item(result, Scene.Pmm).Problems.Single().Code);
            Assert.Equal(savedByMmd, s.PmmNow);
            Assert.Equal(ApplyOutcome.Updated, Item(result, Scene.Emm).Outcome);
        }

        [Fact]
        public void When_a_problem_shows_up_while_preparing_not_a_single_file_is_saved()
        {
            var s = new Scene();
            Dictionary<ProjectFile, Dictionary<PathField, string>> changes = s.Session.ChangeList();
            ProjectFile pmm = s.Session.Projects[0];
            changes[pmm][pmm.Fields[0]] = "X:\\New\\\uD55C\uAE00\\model.pmx"; // Korean letters: not storable as Japanese text

            ApplyResult result = s.Writer.Apply(changes);

            Assert.True(result.StoppedBeforeSaving);
            Assert.Equal(ProblemCode.UnsupportedCharacters, Item(result, Scene.Pmm).Problems.Single().Code);
            Assert.Equal(0, result.Count(ApplyOutcome.Updated));
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.Equal(s.EmmBefore, s.EmmNow);
            Assert.Empty(s.Disk.Log); // nothing at all was written, not even a safe copy
        }

        [Fact]
        public void If_the_notes_for_recovery_cannot_be_written_nothing_is_saved()
        {
            var s = new Scene();
            s.Disk.FailWhen = (step, path) => step == "write" && path.StartsWith(Scene.Data) ? FakeFileOps.DiskFull() : null;

            ApplyResult result = s.Apply();

            Assert.True(result.StoppedBeforeSaving);
            Assert.Equal(ProblemCode.DiskFull, result.Problems.Single().Code);
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.Equal(s.EmmBefore, s.EmmNow);
        }

        // ---- trouble while saving one file ---------------------------------------------

        private static Exception Trouble(string kind)
        {
            switch (kind)
            {
                case "in use": return FakeFileOps.InUse();
                case "disk full": return FakeFileOps.DiskFull();
                case "not allowed": return new UnauthorizedAccessException("Access is denied.");
                default: return new IOException("The device is not ready.");
            }
        }

        [Theory]
        [InlineData("read", "in use", ProblemCode.FileInUse)]
        [InlineData("backup", "in use", ProblemCode.FileInUse)]
        [InlineData("backup", "disk full", ProblemCode.DiskFull)]
        [InlineData("backup", "not allowed", ProblemCode.BackupFailed)]
        [InlineData("backup", "other", ProblemCode.BackupFailed)]
        [InlineData("name", "in use", ProblemCode.FileInUse)]
        [InlineData("name", "other", ProblemCode.BackupFailed)]
        [InlineData("createFolder", "not allowed", ProblemCode.BackupFailed)]
        [InlineData("write", "disk full", ProblemCode.DiskFull)]
        [InlineData("write", "not allowed", ProblemCode.NotAllowed)]
        [InlineData("swap", "in use", ProblemCode.FileInUse)]
        [InlineData("swap", "not allowed", ProblemCode.NotAllowed)]
        [InlineData("swap", "other", ProblemCode.SaveFailed)]
        public void When_a_step_fails_for_one_project_it_stays_exactly_as_it_was_and_the_other_is_still_updated(
            string step, string kind, ProblemCode expected)
        {
            var s = new Scene();
            Updated(out _, out byte[] emmUpdated);
            bool emmsTurn = false;
            s.Disk.FailWhen = (operation, path) =>
            {
                // Projects are saved one after the other. Once something has been written and
                // the .emm is read again, the .pmm's turn is over and nothing fails any more.
                if (operation == "read" && path == Scene.Emm && s.Disk.Log.Count > 0) emmsTurn = true;
                if (emmsTurn || operation != step) return null;
                bool forThePmm = path.Contains("dance.pmm") || (operation == "createFolder" && path.Contains("_backup"));
                return forThePmm ? Trouble(kind) : null;
            };

            ApplyResult result = s.Apply();

            ApplyItem pmm = Item(result, Scene.Pmm);
            Assert.Equal(ApplyOutcome.NotChanged, pmm.Outcome);
            Assert.Equal(expected, pmm.Problems.Single().Code);
            Assert.Equal(Severity.Error, pmm.Problems.Single().Severity);
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.False(s.AnyTempFile);

            Assert.Equal(ApplyOutcome.Updated, Item(result, Scene.Emm).Outcome);
            Assert.Equal(emmUpdated, s.EmmNow);

            // Undo afterwards only concerns the file that was really updated.
            s.Disk.FailWhen = null;
            ApplyResult undone = s.Writer.PutBack(s.Writer.LastUpdate());
            Assert.Equal(Scene.Emm, undone.Items.Single().FilePath);
            Assert.Equal(s.EmmBefore, s.EmmNow);
        }

        [Fact]
        public void A_step_that_is_only_blocked_for_a_moment_is_tried_again()
        {
            var s = new Scene();
            int blocked = 2; // e.g. a virus scanner looking at the new file
            s.Disk.FailWhen = (step, path) => step == "swap" && path == Scene.Pmm && blocked-- > 0 ? FakeFileOps.InUse() : null;

            ApplyResult result = s.Apply();

            Assert.Equal(2, result.Count(ApplyOutcome.Updated));
        }

        [Fact]
        public void If_the_safe_copy_is_not_identical_to_the_original_the_project_is_not_touched()
        {
            var s = new Scene();
            s.Disk.Tamper = (step, path, bytes) => step == "backup" && path.Contains("dance.pmm") ? Damaged(bytes) : bytes;

            ApplyResult result = s.Apply();

            Assert.Equal(ApplyOutcome.NotChanged, Item(result, Scene.Pmm).Outcome);
            Assert.Equal(ProblemCode.BackupFailed, Item(result, Scene.Pmm).Problems.Single().Code);
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.False(s.Disk.FileExists(Scene.Backups + @"\dance.pmm")); // a wrong "safe copy" is worse than none
        }

        [Fact]
        public void If_the_new_file_does_not_reach_the_disk_intact_the_project_is_not_touched()
        {
            var s = new Scene();
            s.Disk.Tamper = (step, path, bytes) => step == "write" && path.EndsWith("dance.pmm" + SafeWriter.TempSuffix) ? Damaged(bytes) : bytes;

            ApplyResult result = s.Apply();

            Assert.Equal(ApplyOutcome.NotChanged, Item(result, Scene.Pmm).Outcome);
            Assert.Equal(ProblemCode.SaveFailed, Item(result, Scene.Pmm).Problems.Single().Code);
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.False(s.AnyTempFile);
        }

        [Fact]
        public void If_the_saved_file_turns_out_wrong_the_original_is_put_back_automatically()
        {
            var s = new Scene();
            bool first = true;
            s.Disk.Tamper = (step, path, bytes) =>
            {
                if (step != "swap" || path != Scene.Pmm || !first) return bytes;
                first = false;
                return Damaged(bytes);
            };

            ApplyResult result = s.Apply();

            ApplyItem pmm = Item(result, Scene.Pmm);
            Assert.Equal(ApplyOutcome.PutBack, pmm.Outcome);
            Assert.Equal(ProblemCode.SaveCheckFailed, pmm.Problems.Single().Code);
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.False(s.AnyTempFile);
            Assert.Equal(ApplyOutcome.Updated, Item(result, Scene.Emm).Outcome);
        }

        [Fact]
        public void If_the_original_cannot_be_put_back_either_the_user_is_told_where_the_safe_copy_is()
        {
            var s = new Scene();
            s.Disk.Tamper = (step, path, bytes) => step == "swap" && path == Scene.Pmm ? Damaged(bytes) : bytes;

            ApplyResult result = s.Apply();

            ApplyItem pmm = Item(result, Scene.Pmm);
            Assert.Equal(ApplyOutcome.NeedsHelp, pmm.Outcome);
            Problem problem = pmm.Problems.Single();
            Assert.Equal(ProblemCode.PutBackFailed, problem.Code);
            Assert.Equal(Scene.Backups + @"\dance.pmm", problem.Values[0]);
            Assert.Equal(s.PmmBefore, s.Disk.Get(Scene.Backups + @"\dance.pmm")); // and that copy is good
        }

        // ---- the program or the PC stops half-way --------------------------------------

        private sealed class PowerCut : Exception
        {
        }

        [Fact]
        public void After_a_power_cut_the_program_can_tell_which_files_were_updated_and_finish_the_rest()
        {
            var s = new Scene();
            Updated(out byte[] pmmUpdated, out byte[] emmUpdated);
            s.Disk.FailWhen = (step, path) => step == "swap" && path == Scene.Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => s.Apply());
            s.Disk.FailWhen = null;

            // The program starts again.
            SafeWriter next = s.NewWriter();
            ApplyJournal notes = next.Unfinished();
            Assert.NotNull(notes);
            List<JournalStatus> look = notes.Look(s.Disk);
            Assert.Equal(FileState.Updated, look.Single(x => x.Entry.File == Scene.Pmm).State);
            Assert.Equal(FileState.Original, look.Single(x => x.Entry.File == Scene.Emm).State);
            Assert.True(s.AnyTempFile); // the half-finished step left its temporary file behind

            ApplyResult result = next.Finish(notes, Japanese);

            Assert.Equal(2, result.Count(ApplyOutcome.Updated));
            Assert.Equal(pmmUpdated, s.PmmNow);
            Assert.Equal(emmUpdated, s.EmmNow);
            Assert.False(s.AnyTempFile);
            Assert.Null(next.Unfinished());

            // The whole update, both halves, can still be undone in one go.
            next.PutBack(next.LastUpdate());
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.Equal(s.EmmBefore, s.EmmNow);
            Assert.Null(next.LastUpdate());
        }

        [Fact]
        public void After_a_power_cut_the_originals_can_be_put_back_instead()
        {
            var s = new Scene();
            s.Disk.FailWhen = (step, path) => step == "swap" && path == Scene.Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => s.Apply());
            s.Disk.FailWhen = null;

            SafeWriter next = s.NewWriter();
            ApplyResult result = next.PutBack(next.Unfinished());

            Assert.Equal(ApplyOutcome.PutBack, Item(result, Scene.Pmm).Outcome);
            Assert.Equal(ApplyOutcome.NotChanged, Item(result, Scene.Emm).Outcome); // it never got changed
            Assert.All(result.Items, i => Assert.Empty(i.Problems));
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.Equal(s.EmmBefore, s.EmmNow);
            Assert.False(s.AnyTempFile);
            Assert.Null(next.Unfinished());
        }

        [Fact]
        public void Deciding_later_changes_nothing_and_the_notes_are_still_there_next_time()
        {
            var s = new Scene();
            s.Disk.FailWhen = (step, path) => step == "swap" && path == Scene.Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => s.Apply());
            s.Disk.FailWhen = null;
            List<string> filesBefore = s.Disk.AllFiles.ToList();
            int writesBefore = s.Disk.Log.Count;

            ApplyJournal notes = s.NewWriter().Unfinished();
            notes.Look(s.Disk);

            Assert.Equal(filesBefore, s.Disk.AllFiles.ToList());
            Assert.Equal(writesBefore, s.Disk.Log.Count);
            Assert.NotNull(s.NewWriter().Unfinished());
        }

        [Fact]
        public void Finishing_leaves_alone_a_file_that_something_else_changed_in_the_meantime()
        {
            var s = new Scene();
            s.Disk.FailWhen = (step, path) => step == "backup" && path.Contains("dance.emm") ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => s.Apply());
            s.Disk.FailWhen = null;
            byte[] editedByHand = Japanese.GetBytes(Japanese.GetString(s.EmmBefore).Replace("Pmd2.show = true", "Pmd2.show = false"));
            s.Disk.AddFile(Scene.Emm, editedByHand);

            SafeWriter next = s.NewWriter();
            ApplyResult result = next.Finish(next.Unfinished(), Japanese);

            Assert.Equal(ApplyOutcome.Updated, Item(result, Scene.Pmm).Outcome);
            Assert.Equal(ApplyOutcome.NotChanged, Item(result, Scene.Emm).Outcome);
            Assert.Equal(ProblemCode.ChangedOutside, Item(result, Scene.Emm).Problems.Single().Code);
            Assert.Equal(editedByHand, s.EmmNow);
            Assert.Null(next.Unfinished());
        }

        [Fact]
        public void Wherever_the_power_is_cut_every_project_is_whole_and_both_ways_out_work()
        {
            Updated(out byte[] pmmUpdated, out byte[] emmUpdated);

            // Count the disk operations of one clean update, then cut the power at each in turn.
            var clean = new Scene();
            int operations = 0;
            clean.Disk.FailWhen = (step, path) => { operations++; return null; };
            clean.Apply();
            Assert.True(operations > 20);

            for (int cutAt = 1; cutAt <= operations; cutAt++)
            {
                foreach (bool finish in new[] { true, false })
                {
                    var s = new Scene();
                    int count = 0;
                    s.Disk.FailWhen = (step, path) => ++count == cutAt ? new PowerCut() : null;
                    Assert.Throws<PowerCut>(() => s.Apply());
                    s.Disk.FailWhen = null;
                    string where = "power cut at operation " + cutAt;

                    // Never anything in between.
                    Assert.True(s.PmmNow.SequenceEqual(s.PmmBefore) || s.PmmNow.SequenceEqual(pmmUpdated), where);
                    Assert.True(s.EmmNow.SequenceEqual(s.EmmBefore) || s.EmmNow.SequenceEqual(emmUpdated), where);

                    SafeWriter next = s.NewWriter();
                    ApplyJournal notes = next.Unfinished();
                    if (notes == null)
                    {
                        // The power went before the notes existed, so before any project was touched.
                        Assert.True(s.PmmNow.SequenceEqual(s.PmmBefore) && s.EmmNow.SequenceEqual(s.EmmBefore), where);
                        continue;
                    }

                    if (finish)
                    {
                        ApplyResult result = next.Finish(notes, Japanese);
                        Assert.True(result.Count(ApplyOutcome.Updated) == 2, where);
                        Assert.True(s.PmmNow.SequenceEqual(pmmUpdated) && s.EmmNow.SequenceEqual(emmUpdated), where);
                    }
                    else
                    {
                        next.PutBack(notes);
                        Assert.True(s.PmmNow.SequenceEqual(s.PmmBefore) && s.EmmNow.SequenceEqual(s.EmmBefore), where);
                    }

                    Assert.True(!s.AnyTempFile, where);
                    Assert.True(next.Unfinished() == null, where);
                }
            }
        }

        // ---- undo ----------------------------------------------------------------------

        [Fact]
        public void Undo_puts_both_files_back_exactly_as_they_were()
        {
            var s = new Scene();
            s.Apply();

            ApplyResult result = s.Writer.PutBack(s.Writer.LastUpdate());

            Assert.Equal(2, result.Count(ApplyOutcome.PutBack));
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.Equal(s.EmmBefore, s.EmmNow);
            Assert.Null(s.Writer.LastUpdate()); // nothing left to undo
            Assert.True(s.Disk.FileExists(Scene.Backups + @"\dance.pmm")); // safe copies are never deleted
        }

        [Fact]
        public void Undo_does_not_overwrite_a_file_changed_after_the_update_unless_told_to()
        {
            var s = new Scene();
            s.Apply();
            byte[] savedLater = PmmBuilder.Typical().With(b => b.SoundOn = false).Build();
            s.Disk.AddFile(Scene.Pmm, savedLater);

            ApplyResult careful = s.Writer.PutBack(s.Writer.LastUpdate());

            Assert.Equal(ApplyOutcome.NotChanged, Item(careful, Scene.Pmm).Outcome);
            Problem ask = Item(careful, Scene.Pmm).Problems.Single();
            Assert.Equal(ProblemCode.ChangedOutside, ask.Code);
            Assert.Equal(Severity.Warning, ask.Severity);
            Assert.Equal(savedLater, s.PmmNow);
            Assert.Equal(s.EmmBefore, s.EmmNow);
            Assert.NotNull(s.Writer.LastUpdate()); // still on offer

            ApplyResult afterAsking = s.Writer.PutBack(s.Writer.LastUpdate(), evenIfChangedSince: true);

            Assert.Equal(ApplyOutcome.PutBack, Item(afterAsking, Scene.Pmm).Outcome);
            Assert.Equal(s.PmmBefore, s.PmmNow);
            Assert.Null(s.Writer.LastUpdate());
        }

        [Fact]
        public void Undo_says_so_when_a_safe_copy_is_gone_and_leaves_that_file_as_it_is()
        {
            var s = new Scene();
            s.Apply();
            byte[] pmmUpdated = s.PmmNow;
            s.Disk.RemoveFile(Scene.Backups + @"\dance.pmm");

            ApplyResult result = s.Writer.PutBack(s.Writer.LastUpdate());

            Assert.Equal(ApplyOutcome.NotChanged, Item(result, Scene.Pmm).Outcome);
            Assert.Equal(ProblemCode.BackupMissing, Item(result, Scene.Pmm).Problems.Single().Code);
            Assert.Equal(pmmUpdated, s.PmmNow);
            Assert.Equal(ApplyOutcome.PutBack, Item(result, Scene.Emm).Outcome);
        }

        [Fact]
        public void Undo_that_is_blocked_leaves_the_updated_file_alone_and_can_be_tried_again()
        {
            var s = new Scene();
            s.Apply();
            byte[] pmmUpdated = s.PmmNow;
            s.Disk.FailWhen = (step, path) => step == "swap" && path == Scene.Pmm ? FakeFileOps.InUse() : null;

            ApplyResult blocked = s.Writer.PutBack(s.Writer.LastUpdate());

            Assert.Equal(ApplyOutcome.NotChanged, Item(blocked, Scene.Pmm).Outcome);
            Assert.Equal(ProblemCode.FileInUse, Item(blocked, Scene.Pmm).Problems.Single().Code);
            Assert.Equal(pmmUpdated, s.PmmNow);
            Assert.False(s.AnyTempFile);

            s.Disk.FailWhen = null;
            s.Writer.PutBack(s.Writer.LastUpdate());
            Assert.Equal(s.PmmBefore, s.PmmNow);
        }

        [Fact]
        public void Two_updates_in_the_same_second_keep_separate_safe_copies()
        {
            var s = new Scene();
            s.Apply();
            s.Writer.PutBack(s.Writer.LastUpdate());

            ApplyResult again = s.Apply(); // the files are the originals again, so the same fixes still apply

            Assert.Equal(2, again.Count(ApplyOutcome.Updated));
            Assert.Equal(Scene.Backups + @" (2)\dance.pmm", Item(again, Scene.Pmm).BackupPath);
            Assert.Equal(s.PmmBefore, s.Disk.Get(Scene.Backups + @"\dance.pmm"));
            Assert.Equal(s.PmmBefore, s.Disk.Get(Scene.Backups + @" (2)\dance.pmm"));
        }

        [Fact]
        public void Applying_again_right_after_an_update_changes_nothing_because_the_files_are_no_longer_as_loaded()
        {
            var s = new Scene();
            s.Apply();
            byte[] pmmUpdated = s.PmmNow;

            ApplyResult again = s.Apply(); // without reloading first

            Assert.All(again.Items, i => Assert.Equal(ApplyOutcome.NotChanged, i.Outcome));
            Assert.All(again.Items, i => Assert.Equal(ProblemCode.ChangedOutside, i.Problems.Single().Code));
            Assert.Equal(pmmUpdated, s.PmmNow);
        }

        // ---- the notes themselves ------------------------------------------------------

        [Fact]
        public void Notes_that_cannot_be_understood_are_treated_as_no_notes()
        {
            var s = new Scene();
            s.Disk.AddFile(Scene.Data + @"\update-in-progress.json", Encoding.UTF8.GetBytes("{ not json"));
            s.Disk.AddFile(Scene.Data + @"\last-update.json", new byte[0]);

            Assert.Null(s.Writer.Unfinished());
            Assert.Null(s.Writer.LastUpdate());
            Assert.Equal(2, s.Apply().Count(ApplyOutcome.Updated)); // and they do not get in the way
        }

        [Fact]
        public void Notes_keep_japanese_names_intact()
        {
            var disk = new FakeFileOps();
            var notes = new ApplyJournal
            {
                Started = "2026-12-27 15.30.12",
                Entries = new List<JournalEntry>
                {
                    new JournalEntry
                    {
                        File = @"C:\MMD\プロジェクト\ダンス.pmm", Backup = @"C:\MMD\プロジェクト\_MmdPathUpdater_backup\x\ダンス.pmm",
                        Before = "aa", After = "bb",
                        Changes = new List<JournalChange> { new JournalChange { Offset = 123, NewLocation = @"X:\モデル\ミク.pmx" } },
                    },
                },
            };

            notes.Save(disk, @"C:\Data\notes.json");
            ApplyJournal read = ApplyJournal.Load(disk, @"C:\Data\notes.json");

            Assert.Equal(@"C:\MMD\プロジェクト\ダンス.pmm", read.Entries[0].File);
            Assert.Equal(123, read.Entries[0].Changes[0].Offset);
            Assert.Equal(@"X:\モデル\ミク.pmx", read.Entries[0].Changes[0].NewLocation);
            Assert.False(read.Finished);
            Assert.Equal(@"C:\Data\notes.json", read.StoredAt);
        }
    }
}
