using System;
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
    /// Remembering the work in progress and bringing it back. Uses the same story as
    /// <see cref="RelocationSessionTests"/>: the project "dance" whose effects and music
    /// moved into E:\MMD and whose models moved into E:\MMD\Characters.
    /// </summary>
    public class SessionStoreTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        private const string Data = @"C:\AppData\MmdPathUpdater";
        private const string File = Data + @"\session.json";
        private const string Pmm = RelocationSessionTests.Pmm;
        private const string Emm = RelocationSessionTests.Emm;

        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";
        private const string OldMiku = @"D:\Models\Miku\miku.pmx";

        private static PathRow Row(RelocationSession session, string fileName)
            => session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        /// <summary>The user located one effect (which fixed its neighbours by rule) and the model.</summary>
        private static RelocationSession Worked(FakeFileOps disk)
        {
            RelocationSession session = RelocationSessionTests.Loaded(disk);
            session.Fix(Row(session, "ikClut.x"), NewClut, FixedBy.You);
            session.Fix(Row(session, "miku.pmx"), NewMiku, FixedBy.You);
            return session;
        }

        private static RelocationSession Empty(FakeFileOps disk) => new RelocationSession(disk, Japanese);

        private static string Picture(RelocationSession session)
            => string.Join("\n", session.Rows.Select(r => r.OriginalPath + " | " + r.Status + " | " + r.NewPath + " | " + r.FixedBy));

        // ---- Remembering ---------------------------------------------------------------

        [Fact]
        public void Work_in_progress_is_offered_back_after_the_program_closed_unexpectedly()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            RelocationSession before = Worked(disk);
            Assert.True(new SessionStore(disk, Data).Save(before));

            // The program stops here without closing properly. Next start:
            var store = new SessionStore(disk, Data);
            SavedSession saved = store.Interrupted();

            Assert.NotNull(saved);
            Assert.Equal(new[] { Pmm, Emm }, saved.Projects);
            Assert.Equal(before.Count(RowStatus.Fixed), saved.Fixes.Count);
            Assert.Equal(before.Rules.Count, saved.Rules.Count);

            RelocationSession after = Empty(disk);
            int madeAgain = store.Restore(saved, after);

            Assert.Equal(saved.Fixes.Count, madeAgain);
            Assert.Equal(Picture(before), Picture(after));
            Assert.Equal(before.Rules.Select(r => r.ToString()), after.Rules.Select(r => r.ToString()));
        }

        [Fact]
        public void A_normal_close_is_not_treated_as_a_crash_but_can_still_be_reopened()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            RelocationSession before = Worked(disk);

            Assert.True(store.MarkClosed(before));

            Assert.Null(store.Interrupted());            // no "the program closed unexpectedly" question
            SavedSession last = store.Last();            // but "Reopen last session" has it
            Assert.NotNull(last);
            Assert.True(last.ClosedProperly);

            RelocationSession after = Empty(disk);
            store.Restore(last, after);
            Assert.Equal(Picture(before), Picture(after));
        }

        [Fact]
        public void With_nothing_loaded_there_is_nothing_to_offer_back()
        {
            var disk = new FakeFileOps();
            var store = new SessionStore(disk, Data);

            Assert.Null(store.Last());                    // never saved
            store.Save(Empty(disk));
            Assert.Null(store.Interrupted());             // saved, but empty
            Assert.Null(store.Last());
        }

        [Fact]
        public void How_each_fix_was_made_is_remembered()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            RelocationSession before = RelocationSessionTests.Loaded(disk);
            before.Search(new[] { @"E:\MMD" });
            Assert.Contains(before.Rows, r => r.FixedBy == FixedBy.Search);
            Assert.Contains(before.Rows, r => r.FixedBy == FixedBy.Rule);
            store.Save(before);

            RelocationSession after = Empty(disk);
            store.Restore(store.Interrupted(), after);

            Assert.Equal(Picture(before), Picture(after));
        }

        [Fact]
        public void The_session_file_is_never_left_half_written()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            new SessionStore(disk, Data).Save(Worked(disk));

            Assert.Equal(new[] { "write " + File + ".tmp", "swap " + File }, disk.Log);
        }

        // ---- Bringing it back: the disk is the truth -----------------------------------

        [Fact]
        public void Projects_are_read_again_from_disk_so_changes_made_in_MMD_meanwhile_are_seen()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            store.MarkClosed(Worked(disk));

            // Between the two sessions the user opened the project in MMD, pointed it at the
            // model's new home, added an accessory, and saved.
            var edited = new PmmBuilder { SoundPath = @"D:\Music\song.wav", SoundOn = true };
            edited.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = NewMiku });
            edited.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = @"D:\Stages\Stage\stage.pmx" });
            edited.Accessories.Add(new PmmBuilder.Accessory { Name = "ikClut.x", Path = @"D:\Effects\ikClut\ikClut.x" });
            edited.Accessories.Add(new PmmBuilder.Accessory { Name = "glow.x", Path = @"C:\Downloads\glow\glow.x" });
            disk.AddFile(Pmm, edited.Build());

            RelocationSession after = Empty(disk);
            store.Restore(store.Last(), after);

            ProjectFile pmm = after.Projects.Single(p => p.Type == ProjectType.Pmm);
            Assert.Contains(pmm.Fields, f => f.Text == NewMiku);                        // what MMD saved is what is shown
            Assert.Equal(RowStatus.Ok, after.RowFor(NewMiku).Status);
            Assert.Equal(RowStatus.Missing, Row(after, "glow.x").Status);               // new since last time, and noticed
            Assert.DoesNotContain(pmm.Fields, f => f.Text.EndsWith("Diffusion.x"));     // removed in MMD: gone from the .pmm
            Assert.Equal(RowStatus.Fixed, Row(after, "ikClut.x").Status);               // still there, still missing: fix made again
            Assert.Equal(RowStatus.Fixed, after.RowFor(OldMiku).Status);                // the .emm still has the old location
            Assert.Equal(1, after.RowFor(OldMiku).UsedCount);                           // ...and only the .emm now
        }

        [Fact]
        public void A_remembered_fix_is_not_made_again_if_the_chosen_file_has_gone()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            store.Save(Worked(disk));
            SavedSession saved = store.Interrupted();

            disk.RemoveFile(NewMiku); // moved again, or deleted, while the program was closed

            RelocationSession after = Empty(disk);
            int madeAgain = store.Restore(saved, after);

            Assert.Equal(saved.Fixes.Count - 1, madeAgain);
            Assert.Equal(RowStatus.Missing, Row(after, "miku.pmx").Status);
            Assert.Null(Row(after, "miku.pmx").NewPath);
            Assert.Equal(RowStatus.Fixed, Row(after, "ikClut.x").Status);
        }

        [Fact]
        public void A_file_that_has_come_back_to_its_old_place_needs_no_fix_any_more()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            store.Save(Worked(disk));

            disk.AddFile(Row(Worked(disk), "miku.pmx").OriginalPath); // the user moved the model back

            RelocationSession after = Empty(disk);
            store.Restore(store.Interrupted(), after);

            Assert.Equal(RowStatus.Ok, Row(after, "miku.pmx").Status);
            Assert.Null(Row(after, "miku.pmx").NewPath);
        }

        [Fact]
        public void A_rule_that_was_switched_off_stays_off_and_a_cleared_fix_stays_cleared()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            RelocationSession before = Worked(disk);

            // The user did not want the music relinked, so they switched the rule off and cleared that fix.
            MappingRule effectsRule = before.Rules.First(r => !r.SingleFile && r.Apply(Row(before, "song.wav").OriginalPath) != null);
            effectsRule.On = false;
            before.Clear(Row(before, "song.wav"));
            Assert.Equal(RowStatus.Missing, Row(before, "song.wav").Status);
            store.Save(before);

            RelocationSession after = Empty(disk);
            store.Restore(store.Interrupted(), after);

            Assert.False(after.Rules.Single(r => r.SameAs(effectsRule)).On);
            Assert.Equal(RowStatus.Missing, Row(after, "song.wav").Status);
            Assert.Equal(Picture(before), Picture(after));
        }

        [Fact]
        public void A_rule_the_user_deleted_does_not_come_back()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            RelocationSession before = Worked(disk);
            foreach (MappingRule rule in before.Rules.ToList()) before.RemoveRule(rule);
            store.Save(before);

            RelocationSession after = Empty(disk);
            store.Restore(store.Interrupted(), after);

            Assert.Empty(after.Rules);                          // the fixes are back, the rules are not
            Assert.Equal(Picture(before), Picture(after));
        }

        [Fact]
        public void The_rules_list_again_shows_how_many_files_each_rule_fixed()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            RelocationSession before = Worked(disk);
            store.Save(before);

            RelocationSession after = Empty(disk);
            store.Restore(store.Interrupted(), after);

            Assert.Contains(before.Rules, r => r.FixedCount > 0);
            Assert.Equal(before.Rules.Select(r => r.FixedCount), after.Rules.Select(r => r.FixedCount));
        }

        [Fact]
        public void A_project_that_has_been_deleted_meanwhile_is_listed_with_a_plain_reason()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            store.Save(Worked(disk));
            disk.RemoveFile(Pmm);

            RelocationSession after = Empty(disk);
            store.Restore(store.Interrupted(), after);

            ProjectFile gone = after.Projects.Single(p => PathText.Same(p.FilePath, Pmm));
            Assert.Equal(ProblemCode.FileMissing, gone.LoadProblem.Code);
            Assert.Empty(gone.Fields);
            Assert.Equal(RowStatus.Fixed, Row(after, "ikClut.x").Status);   // the .emm is still worked on
        }

        [Fact]
        public void Bringing_a_session_back_changes_nothing_on_disk()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            store.Save(Worked(disk));
            byte[] pmmBefore = disk.Get(Pmm);
            byte[] emmBefore = disk.Get(Emm);
            disk.Log.Clear();

            store.Restore(store.Interrupted(), Empty(disk));

            Assert.Empty(disk.Log);
            Assert.Equal(pmmBefore, disk.Get(Pmm));
            Assert.Equal(emmBefore, disk.Get(Emm));
        }

        // ---- A session file that is damaged or edited by hand ----------------------------

        [Theory]
        [InlineData("")]
        [InlineData("garbage")]
        [InlineData("{ \"Projects\": [\"C:\\\\MMD\\\\Projects\\\\dance.pmm\"")]     // cut off
        [InlineData("{ \"Projects\": \"dance.pmm\" }")]                             // the wrong kind of value
        [InlineData("{ \"Projects\": [] }")]
        [InlineData("{ \"Projects\": [null, \"\", \"   \"] }")]
        [InlineData("{}")]
        [InlineData("null")]
        public void A_damaged_session_file_simply_means_there_is_nothing_to_bring_back(string json)
        {
            FakeFileOps disk = new FakeFileOps().AddFile(File, Encoding.UTF8.GetBytes(json));
            var store = new SessionStore(disk, Data);

            Assert.Null(store.Interrupted());
            Assert.Null(store.Last());
        }

        [Fact]
        public void Nonsense_inside_a_session_file_is_skipped_and_the_rest_is_used()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            string json = "{"
                + "\"Projects\": [\"???<>|*.pmm\", \"C:\\\\notes.txt\", \"relative.pmm\", \"" + Pmm.Replace("\\", "\\\\") + "\","
                + "               \"" + new string('x', 400) + ".pmm\", \"C:\\\\MMD\\\\Projects\"],"
                + "\"Fixes\": [null, {}, {\"OriginalPath\": \"nowhere.x\", \"NewPath\": \"E:\\\\x.x\"},"
                + "            {\"OriginalPath\": \"D:\\\\Effects\\\\ikClut\\\\ikClut.x\", \"NewPath\": \"<<<\", \"By\": \"You\"},"
                + "            {\"OriginalPath\": \"D:\\\\Models\\\\Miku\\\\miku.pmx\", \"NewPath\": \"E:\\\\MMD\\\\Characters\\\\Miku\\\\miku.pmx\", \"By\": \"Somebody\"}],"
                + "\"Rules\": [null, {}, {\"OldFolder\": \"\\\\\\\\\", \"NewFolder\": \"::\", \"On\": true}]"
                + "}";
            disk.AddFile(File, Encoding.UTF8.GetBytes(json));
            var store = new SessionStore(disk, Data);
            SavedSession saved = store.Interrupted();
            Assert.NotNull(saved);

            RelocationSession after = Empty(disk);
            int madeAgain = store.Restore(saved, after); // must not throw

            Assert.Contains(after.Projects, p => PathText.Same(p.FilePath, Pmm) && p.CanBeChanged);
            Assert.DoesNotContain(after.Projects, p => p.FilePath.EndsWith(".txt"));
            Assert.Equal(1, madeAgain);
            Assert.Equal(RowStatus.Fixed, Row(after, "miku.pmx").Status);
            Assert.Equal(FixedBy.You, Row(after, "miku.pmx").FixedBy);        // unknown "By": treated as the user's pick
            Assert.NotEqual(RowStatus.Fixed, Row(after, "ikClut.x").Status);  // "<<<" is not a file
        }

        // ---- Trouble while remembering --------------------------------------------------

        [Fact]
        public void Failing_to_remember_never_interrupts_the_work()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            RelocationSession session = Worked(disk);
            var store = new SessionStore(disk, Data);

            disk.FailWhen = (operation, path) => operation == "write" ? FakeFileOps.DiskFull() : null;
            Assert.False(store.Save(session));

            disk.FailWhen = (operation, path) => operation == "swap" ? FakeFileOps.InUse() : null;
            Assert.False(store.Save(session));

            disk.FailWhen = (operation, path) => operation == "createFolder" ? new UnauthorizedAccessException() : null;
            Assert.False(store.MarkClosed(session));

            disk.FailWhen = null;
            Assert.True(store.Save(session));
            Assert.NotNull(store.Interrupted());
        }

        [Fact]
        public void A_failed_save_keeps_the_previous_session_file_whole()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            RelocationSession session = Worked(disk);
            var store = new SessionStore(disk, Data);
            store.Save(session);
            byte[] good = disk.Get(File);

            session.Clear(Row(session, "miku.pmx"));
            disk.FailWhen = (operation, path) => operation == "swap" ? new IOException("the disk went away") : null;
            Assert.False(store.Save(session));

            Assert.Equal(good, disk.Get(File));
        }

        [Fact]
        public void A_session_can_be_forgotten()
        {
            FakeFileOps disk = RelocationSessionTests.Disk();
            var store = new SessionStore(disk, Data);
            store.Save(Worked(disk));

            store.Forget();
            Assert.Null(store.Last());
            Assert.False(disk.FileExists(File));

            store.Forget(); // nothing there: fine

            store.Save(Worked(disk));
            disk.FailWhen = (operation, path) => operation == "delete" ? FakeFileOps.InUse() : null;
            store.Forget(); // cannot delete right now: fine too
        }
    }
}
