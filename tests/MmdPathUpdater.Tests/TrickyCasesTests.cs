using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    /// Situations that are rare but would cost the user work, or an answer that is not
    /// true: a drive that is not connected, a file another program holds, a swap that
    /// fails half-way, folders that point in a circle. The story is again the one in
    /// <see cref="DanceStory"/>.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class TrickyCasesTests : IDisposable
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        private const string Data = @"C:\AppData\MmdPathUpdater";
        private const string Pmm = DanceStory.Pmm;
        private const string Emm = DanceStory.Emm;
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";

        public void Dispose() => Strings.Use(Strings.English);

        private static PathRow Row(RelocationSession session, string fileName)
            => session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        /// <summary>The project loaded, one effect and the model located: all 7 missing files are fixed.</summary>
        private static RelocationSession Worked(FakeFileOps disk)
        {
            RelocationSession session = RelocationSessionTests.Loaded(disk);
            session.Fix(Row(session, "ikClut.x"), NewClut, FixedBy.You);
            session.Fix(Row(session, "miku.pmx"), NewMiku, FixedBy.You);
            Assert.Equal(7, session.Count(RowStatus.Fixed));
            return session;
        }

        private static SafeWriter Writer(FakeFileOps disk)
            => new SafeWriter(disk, Data, () => new DateTime(2026, 12, 27, 15, 30, 12)) { RetryDelayMs = 0 };

        private static string Picture(RelocationSession session)
            => string.Join("\n", session.Rows.Select(r => r.OriginalPath + " | " + r.Status + " | " + r.NewPath + " | " + r.FixedBy));

        private static List<string> Said(Workspace workspace) => workspace.Log.Entries().Select(e => e.Text).ToList();

        // ---- A swap that fails half-way ---------------------------------------------------

        /// <summary>Windows gives up in the middle of a swap: the old file is gone and the new one is not there.</summary>
        private static Func<string, string, Exception> LoseDuringSwap(FakeFileOps disk, string file, bool forEver)
        {
            bool done = false;
            return (step, path) =>
            {
                if (step != "swap" || path != file || (done && !forEver)) return null;
                done = true;
                disk.RemoveFile(file);
                return new IOException("The replacement could not be renamed.", unchecked((int)0x80070498));
            };
        }

        [Fact]
        public void A_project_lost_during_a_failed_swap_is_brought_back_from_its_safe_copy()
        {
            FakeFileOps disk = DanceStory.Disk();
            byte[] before = disk.Get(Pmm);
            RelocationSession session = Worked(disk);
            disk.FailWhen = LoseDuringSwap(disk, Pmm, forEver: false);

            ApplyResult result = Writer(disk).Apply(session.ChangeList());

            ApplyItem item = result.Items.Single(i => i.FilePath == Pmm);
            Assert.Equal(ApplyOutcome.NotChanged, item.Outcome);
            Assert.Equal(ProblemCode.SaveFailed, item.Problems.Single().Code);
            Assert.Equal(before, disk.Get(Pmm));
            Assert.Equal(ApplyOutcome.Updated, result.Items.Single(i => i.FilePath == Emm).Outcome);
        }

        [Fact]
        public void If_a_lost_project_cannot_be_brought_back_the_user_is_told_where_its_safe_copy_is()
        {
            FakeFileOps disk = DanceStory.Disk();
            byte[] before = disk.Get(Pmm);
            RelocationSession session = Worked(disk);
            disk.FailWhen = LoseDuringSwap(disk, Pmm, forEver: true);

            ApplyItem item = Writer(disk).Apply(session.ChangeList()).Items.Single(i => i.FilePath == Pmm);

            Assert.Equal(ApplyOutcome.NeedsHelp, item.Outcome); // and not "Not changed", which would not be true
            Problem problem = item.Problems.Single();
            Assert.Equal(ProblemCode.PutBackFailed, problem.Code);
            Assert.Equal(before, disk.Get((string)problem.Values[0]));
        }

        // ---- Finishing an interrupted update ----------------------------------------------

        private sealed class PowerCut : Exception
        {
        }

        /// <summary>dance.pmm was updated, then the power went, before or after the safe copy of dance.emm.</summary>
        private static FakeFileOps AfterAPowerCut(string step)
        {
            FakeFileOps disk = DanceStory.Disk();
            RelocationSession session = Worked(disk);
            disk.FailWhen = (operation, path) => operation == step && path.Contains("dance.emm") ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => Writer(disk).Apply(session.ChangeList()));
            disk.FailWhen = null;
            return disk;
        }

        [Theory]
        [InlineData("read")]
        [InlineData("swap")]
        public void Finishing_can_be_tried_again_while_another_program_holds_a_project(string step)
        {
            FakeFileOps disk = AfterAPowerCut("swap");
            byte[] emm = disk.Get(Emm);
            SafeWriter writer = Writer(disk);
            disk.FailWhen = (operation, path) => operation == step && path == Emm ? FakeFileOps.InUse() : null;

            ApplyResult first = writer.Finish(writer.Unfinished(), Japanese);

            Assert.True(first.Unfinished);
            Assert.Equal(ProblemCode.FileInUse, first.Items.Single(i => i.FilePath == Emm).Problems.Single().Code);
            Assert.Equal(emm, disk.Get(Emm));
            Assert.NotNull(writer.Unfinished()); // the notes are still there

            disk.FailWhen = null;
            ApplyResult second = writer.Finish(writer.Unfinished(), Japanese);

            Assert.False(second.Unfinished);
            Assert.Equal(2, second.Count(ApplyOutcome.Updated));
            Assert.NotEqual(emm, disk.Get(Emm));
            Assert.Null(writer.Unfinished());
            Assert.NotNull(writer.LastUpdate()); // and the whole can be undone
        }

        [Fact]
        public void Putting_the_originals_back_leaves_a_project_alone_that_the_update_never_reached()
        {
            FakeFileOps disk = AfterAPowerCut("backup");
            byte[] edited = Japanese.GetBytes(Japanese.GetString(disk.Get(Emm)).Replace("Pmd3.show = true", "Pmd3.show = false"));
            disk.AddFile(Emm, edited); // the user worked on in MMD before starting this program again
            byte[] original = DanceStory.Disk().Get(Pmm);
            SafeWriter writer = Writer(disk);

            ApplyResult result = writer.PutBack(writer.Unfinished());

            Assert.Equal(original, disk.Get(Pmm));
            Assert.Equal(edited, disk.Get(Emm));
            Assert.All(result.Items, item => Assert.Empty(item.Problems)); // no "changed after that update": it was no part of it
            Assert.Null(writer.Unfinished());
        }

        // ---- Another program holds a project ----------------------------------------------

        [Fact]
        public void A_project_that_is_only_held_for_a_moment_keeps_its_place_and_its_fixes()
        {
            FakeFileOps disk = DanceStory.Disk();
            RelocationSession session = Worked(disk);
            string before = Picture(session);
            disk.Touch(Pmm);
            disk.FailWhen = (step, path) => step == "read" && path == Pmm ? FakeFileOps.InUse() : null;

            Assert.Empty(session.RefreshChanged());
            Assert.Equal(before, Picture(session));

            session.ReloadAll(); // the Reload button
            Assert.All(session.Projects, p => Assert.True(p.CanBeChanged));
            Assert.Equal(before, Picture(session));
        }

        // ---- Names this PC cannot read ----------------------------------------------------

        [Fact]
        public void Two_names_that_cannot_be_read_as_text_are_two_files()
        {
            // Saved on a PC with another text setting: read as Japanese, both names come out the same.
            Encoding bytes = Encoding.GetEncoding(28591);
            byte[] emm = EmmBuilder.Typical(bytes).Line("Pmd2[3]", "C:\\MMD\\Effects\\\u00811.fx").Line("Pmd2[4]", "C:\\MMD\\Effects\\\u00821.fx").Build();
            FakeFileOps disk = new FakeFileOps().AddFile(Emm, emm).AddFiles(@"C:\New\first.fx", @"C:\New\second.fx");
            var session = new RelocationSession(disk, Japanese);
            session.AddProject(Emm);

            List<PathRow> garbled = session.Rows.Where(r => r.Garbled).ToList();
            Assert.Equal(2, garbled.Count);
            Assert.Equal(garbled[0].OriginalPath, garbled[1].OriginalPath);

            session.Fix(garbled[0], @"C:\New\first.fx", FixedBy.You);
            Assert.Equal(RowStatus.Missing, garbled[1].Status);
            Assert.Empty(session.Rules); // nothing can be learned from a name that is not known
            session.Fix(garbled[1], @"C:\New\second.fx", FixedBy.You);

            // Both choices survive being remembered, and are saved in the right places.
            var store = new SessionStore(disk, Data);
            store.Save(session);
            var next = new RelocationSession(disk, Japanese);
            Assert.Equal(2, store.Restore(store.Interrupted(), next));
            Assert.Equal(1, Writer(disk).Apply(next.ChangeList()).Count(ApplyOutcome.Updated));
            string saved = Japanese.GetString(disk.Get(Emm));
            Assert.Contains(@"Pmd2[3] = C:\New\first.fx", saved);
            Assert.Contains(@"Pmd2[4] = C:\New\second.fx", saved);
        }

        // ---- A drive that is not connected ------------------------------------------------

        [Fact]
        public void Fixes_onto_a_drive_that_is_not_connected_wait_for_it()
        {
            FakeFileOps disk = DanceStory.Disk();
            var store = new SessionStore(disk, Data);
            RelocationSession before = Worked(disk);
            store.Save(before);
            List<string> onTheDrive = disk.AllFiles.Where(f => f.StartsWith(@"E:\")).ToList();
            foreach (string file in onTheDrive) disk.RemoveFile(file);

            // Two starts without the drive: nothing is fixed, and nothing is forgotten either.
            RelocationSession without = null;
            for (int start = 0; start < 2; start++)
            {
                without = new RelocationSession(disk, Japanese);
                Assert.Equal(0, store.Restore(store.Interrupted(), without));
                Assert.Equal(7, without.WaitingCount);
                Assert.Equal(7, without.Count(RowStatus.Missing));
                store.Save(without);
            }

            // The drive is connected and Reload pressed.
            disk.AddFiles(onTheDrive.ToArray());
            without.ReloadAll();

            Assert.Equal(0, without.WaitingCount);
            Assert.Equal(Picture(before), Picture(without));
        }

        [Fact]
        public void The_users_own_choice_comes_back_even_when_a_rule_would_have_chosen_another_file()
        {
            FakeFileOps disk = DanceStory.Disk().AddFile(@"F:\Better\full.fx");
            var store = new SessionStore(disk, Data);
            RelocationSession before = Worked(disk);
            before.Fix(Row(before, "full.fx"), @"F:\Better\full.fx", FixedBy.You);
            store.Save(before);

            // The rule is one marked Remember: it is there before the projects are.
            var after = new RelocationSession(disk, Japanese);
            after.AddRule(new MappingRule("D:", @"E:\MMD", false, RuleSource.Remembered));
            store.Restore(store.Interrupted(), after);

            Assert.Equal(@"F:\Better\full.fx", Row(after, "full.fx").NewPath);
            Assert.Equal(FixedBy.You, Row(after, "full.fx").FixedBy);

            // Nor does the rule step in while that file is out of reach.
            store.Save(after);
            disk.RemoveFile(@"F:\Better\full.fx");
            var without = new RelocationSession(disk, Japanese);
            store.Restore(store.Interrupted(), without);

            Assert.Equal(RowStatus.Missing, Row(without, "full.fx").Status);
            Assert.Equal(1, without.WaitingCount);
        }

        [Fact]
        public void The_log_says_that_fixes_are_waiting()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace first = WorkspaceTests.Started(disk);
            first.Add(new[] { Pmm });
            first.Locate(Row(first.Session, "miku.pmx"), NewMiku);
            first.Close();
            disk.RemoveFile(NewMiku);

            Workspace next = WorkspaceTests.Started(disk);
            next.Reopen(next.LastSession);

            Assert.Contains(Said(next), line => line.StartsWith("1 fix ") && line.Contains("Reload"));
        }

        // ---- Settings that cannot be read ---------------------------------------------------

        [Fact]
        public void Settings_that_cannot_be_read_right_now_are_not_written_over()
        {
            var disk = new FakeFileOps();
            var mine = new Settings { Language = Strings.TraditionalChinese };
            mine.Save(disk, Data);
            byte[] onDisk = disk.Get(Data + @"\settings.json");

            disk.FailWhen = (step, path) => step == "read" && path.EndsWith("settings.json") ? FakeFileOps.InUse() : null;
            Settings loaded = Settings.Load(disk, Data);
            disk.FailWhen = null;

            Assert.False(loaded.FirstRun); // it is not the first run: do not go looking for MMD
            Assert.Throws<IOException>(() => loaded.Save(disk, Data));
            Assert.Equal(onDisk, disk.Get(Data + @"\settings.json"));
            Assert.Equal(Strings.TraditionalChinese, Settings.Load(disk, Data).Language);
        }

        [Fact]
        public void Settings_held_for_a_moment_are_simply_read_a_moment_later()
        {
            var disk = new FakeFileOps();
            new Settings { Language = Strings.TraditionalChinese }.Save(disk, Data);
            int held = 2;
            disk.FailWhen = (step, path) => step == "read" && held-- > 0 ? FakeFileOps.InUse() : null;

            Assert.Equal(Strings.TraditionalChinese, Settings.Load(disk, Data).Language);
        }

        [Fact]
        public void Of_a_damaged_settings_file_a_copy_is_kept()
        {
            byte[] damaged = Encoding.UTF8.GetBytes("{ \"Language\": \"zh");
            FakeFileOps disk = new FakeFileOps().AddFile(Data + @"\settings.json", damaged);

            Settings.Load(disk, Data).Save(disk, Data);

            Assert.Equal(damaged, disk.Get(Data + @"\" + Settings.DamagedName));
        }

        // ---- Searching ----------------------------------------------------------------------

        [Fact]
        public void A_file_found_earlier_and_moved_since_is_no_longer_offered()
        {
            FakeFileOps disk = new FakeFileOps().AddFiles(@"E:\A\miku.pmx", @"E:\B\miku.pmx");
            var index = new FileIndex(disk);
            index.Build(new[] { @"E:\" }, new[] { "miku.pmx" });
            Assert.Equal(FindKind.Choose, index.Find(@"D:\Old\miku.pmx").Kind);

            disk.RemoveFile(@"E:\A\miku.pmx");
            Assert.Equal(@"E:\B\miku.pmx", index.Find(@"D:\Old\miku.pmx").Best);

            disk.RemoveFile(@"E:\B\miku.pmx");
            Assert.Equal(FindKind.NotFound, index.Find(@"D:\Old\miku.pmx").Kind);
        }

        [Fact]
        public void Folder_links_never_make_one_file_look_like_several()
        {
            FakeFileOps disk = new FakeFileOps()
                .AddFiles(@"E:\MMD\Models\Miku\miku.pmx", @"F:\More\rin.pmx")
                .AddLink(@"E:\MMD\A shortcut", @"E:\MMD\Models") // to a neighbour
                .AddLink(@"E:\MMD\Models\Up", @"E:\MMD")         // in a circle
                .AddLink(@"E:\MMD\More", @"F:\More");            // to the rest of the library
            var folders = new List<string>();
            disk.OnList = folders.Add;
            var index = new FileIndex(disk);

            index.Build(new[] { @"E:\MMD" }, new[] { "miku.pmx", "rin.pmx" });

            IndexResult miku = index.Find(@"D:\Old\miku.pmx");
            Assert.Equal(FindKind.Match, miku.Kind);
            Assert.Equal(@"E:\MMD\Models\Miku\miku.pmx", miku.Best);        // its real place, not one through a link
            Assert.Equal(@"E:\MMD\More\rin.pmx", index.Find(@"D:\Old\rin.pmx").Best);
            Assert.Equal(4, folders.Count);                                  // each real folder once
        }

        [Fact]
        public void A_project_reached_by_two_ways_is_added_once()
        {
            FakeFileOps disk = DanceStory.Disk().AddLink(@"C:\MMD\Again", @"C:\MMD\Projects");

            Assert.Equal(new[] { Pmm, Emm }, ProjectScanner.Scan(disk, new[] { @"C:\MMD" }));
        }

        [Fact]
        public void Real_folder_links_are_recognised_and_followed_to_where_they_lead()
        {
            using (var tree = new FakeAssetTree())
            {
                string file = tree.Add(@"Library\Models\miku.pmx");
                string link = tree.PathOf(@"Library\Models\Up");
                var ops = new WindowsFileOps();
                try
                {
                    // A junction: the kind of link that needs no special rights.
                    using (Process maker = Process.Start(new ProcessStartInfo(
                               Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\cmd.exe"),
                               "/c mklink /J \"" + link + "\" \"" + tree.PathOf("Library") + "\"")
                           { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                    {
                        maker.StandardOutput.ReadToEnd();
                        maker.WaitForExit();
                    }

                    Assert.True(ops.IsFolderLink(link));
                    Assert.False(ops.IsFolderLink(tree.PathOf("Library")));
                    Assert.Equal(ops.RealFolder(tree.PathOf("Library")), ops.RealFolder(link));

                    var index = new FileIndex(ops);
                    index.Build(new[] { tree.PathOf("Library") }, new[] { "miku.pmx" });
                    IndexResult found = index.Find(@"C:\Old\miku.pmx");
                    Assert.Equal(FindKind.Match, found.Kind);
                    Assert.Equal(file, found.Best);
                    Assert.Equal(1, index.FilesSeen);
                }
                finally
                {
                    if (Directory.Exists(link)) Directory.Delete(link); // the link itself, not what it leads to
                }
            }
        }

        // ---- What counts as "MMD finds it" --------------------------------------------------

        [Fact]
        public void MMDs_own_fallbacks_do_not_count_for_an_effect()
        {
            const string mmd = @"C:\MMD\MikuMikuDance_v932x64";
            FakeFileOps disk = new FakeFileOps().AddFiles(mmd + @"\UserFile\Accessory\light.x", mmd + @"\Effects\soft.fx");
            var resolver = new MmdPathResolver(disk, new[] { mmd });

            // MMD itself finds an accessory by its name alone; MikuMikuEffect loads an effect from where the file says.
            Assert.Equal(FindResult.Found, resolver.Check(@"D:\Old\light.x", true, @"C:\Projects", out _));
            Assert.Equal(FindResult.Missing, resolver.Check(@"D:\Old\light.x", true, @"C:\Projects", out _, isEffect: true));

            // Relative to MMD's folder is where MikuMikuEffect looks, too.
            Assert.Equal(FindResult.Found, resolver.Check(@"Effects\soft.fx", true, @"C:\Projects", out _, isEffect: true));
        }

        [Fact]
        public void A_full_width_space_at_the_end_of_a_folder_name_belongs_to_the_name()
        {
            Assert.Equal("E:\\MMD\\初音ミク\u3000", PathText.Normalize("  E:\\MMD\\初音ミク\u3000\\ "));

            MappingRule rule = new MappingRule(@"D:\Miku", "E:\\Miku\u3000", false, RuleSource.Typed);
            Assert.Equal("E:\\Miku\u3000\\miku.pmx", rule.Apply(@"D:\Miku\miku.pmx"));
        }

        // ---- Clear fix ------------------------------------------------------------------------

        [Fact]
        public void A_cleared_fix_is_not_made_again_by_the_rule_that_made_it()
        {
            FakeFileOps disk = DanceStory.Disk();
            RelocationSession session = Worked(disk);

            session.Clear(Row(session, "song.wav"));
            session.AutoFix();
            session.ReloadAll();
            Assert.Equal(RowStatus.Missing, Row(session, "song.wav").Status);

            // The other files the rule fixed stay fixed, and next time it is all still so.
            Assert.Equal(6, session.Count(RowStatus.Fixed));
            var store = new SessionStore(disk, Data);
            store.Save(session);
            var next = new RelocationSession(disk, Japanese);
            store.Restore(store.Interrupted(), next);
            Assert.Equal(Picture(session), Picture(next));
        }

        [Fact]
        public void What_was_cleared_is_only_offered_by_a_search_and_can_be_chosen_again()
        {
            FakeFileOps disk = DanceStory.Disk();
            RelocationSession session = Worked(disk);
            session.Clear(Row(session, "miku.pmx"));

            session.Search(new[] { @"E:\MMD" });

            PathRow miku = Row(session, "miku.pmx");
            Assert.Equal(RowStatus.NeedsChoice, miku.Status);
            Assert.Equal(new[] { NewMiku }, miku.Candidates);
            Assert.Equal("(1 possible file)", Describe.NewLocation(miku));

            session.Fix(miku, NewMiku, FixedBy.You);
            Assert.Equal(RowStatus.Fixed, miku.Status);
        }

        [Fact]
        public void Trying_all_rules_again_makes_a_cleared_fix_again_because_the_user_asks_for_it()
        {
            Workspace workspace = WorkspaceTests.Started(DanceStory.Disk());
            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace.Session, "ikClut.x"), NewClut);
            workspace.Clear(Row(workspace.Session, "song.wav"));
            Assert.Equal(RowStatus.Missing, Row(workspace.Session, "song.wav").Status);

            Assert.Equal(1, workspace.TryAllRules());

            Assert.Equal(RowStatus.Fixed, Row(workspace.Session, "song.wav").Status);
        }
    }
}
