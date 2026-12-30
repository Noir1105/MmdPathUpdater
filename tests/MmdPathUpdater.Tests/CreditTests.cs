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
using List = MmdPathUpdater.Tests.Mocks.CreditListBuilder;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// MMD Credit Manager's database: read it, work out which items moved, and add or tidy
    /// without disturbing anything else. Everything here is made up and in memory.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class CreditTests : IDisposable
    {
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";
        private static readonly string[] Nothing = new string[0];

        public void Dispose() => Strings.Use(Strings.English);

        private static string TextAt(FakeFileOps disk) => Encoding.UTF8.GetString(disk.Get(List.File));

        private static PathRow Row(Workspace work, string fileName)
            => work.Session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        /// <summary>The dance project is fixed and saved, on a PC with MMD Credit Manager.</summary>
        private static Workspace Applied(FakeFileOps disk, FakeEnvironment pc = null)
        {
            Workspace work = WorkspaceTests.Started(disk, pc, s => s.CreditManagerFolder = List.Folder);
            work.Add(new[] { DanceStory.Pmm });
            work.Locate(Row(work, "ikClut.x"), NewClut);
            work.Locate(Row(work, "miku.pmx"), NewMiku);
            Assert.True(work.Apply().AllSaved);
            return work;
        }

        private static CreditPlan Plan(FakeFileOps disk, params string[] rule)
        {
            var rules = new List<MappingRule>();
            for (int i = 0; i < rule.Length; i += 2) rules.Add(new MappingRule(rule[i], rule[i + 1], false, RuleSource.You));
            return CreditPlan.Make(disk, List.Folder, new KeyValuePair<string, string>[0], rules);
        }

        // ---- The file ------------------------------------------------------------------

        [Fact]
        public void The_database_is_read_field_by_field()
        {
            CreditDatabase list = CreditDatabase.Read(new List().Add(@"D:\R &amp; B\Hat", "Hat", "A &lt;b&gt;", "im1").Add("UserFile\\Model\\x", "x", "", "なし").Build());
            Assert.Equal(new[] { @"D:\R & B\Hat", @"UserFile\Model\x" }, list.Entries.Select(e => e.Path));
            Assert.Equal(new[] { "A <b>", "" }, list.Entries.Select(e => e.Author));
            Assert.Equal(new[] { "im1", "なし" }, list.Entries.Select(e => e.Id));
        }

        [Fact]
        public void Anything_unexpected_is_refused()
        {
            string good = new List().Add(@"D:\A\B", "B", "x", "y").Text();
            Assert.NotNull(CreditDatabase.Read(Encoding.UTF8.GetBytes(good)));

            foreach (string bad in new[]
                     {
                         "", "not a list", good.Substring(0, good.Length - 5),                    // cut off
                         good.Replace("ArrayOfDataBase", "ArrayOfThings"),
                         good.Replace("DataBase>", "Thing>"),
                         good.Replace("<Name>B</Name>", "<Path>other</Path>"),                    // two paths
                         good.Replace("utf-8", "shift_jis"),
                         good.Replace("<ArrayOf", "<!DOCTYPE a [<!ENTITY b \"c\">]>\r\n<ArrayOf")
                     })
                Assert.Null(CreditDatabase.Read(Encoding.UTF8.GetBytes(bad)));

            Assert.Null(CreditDatabase.Read(Encoding.GetEncoding(932).GetBytes(good.Replace("<Author>x", "<Author>作者"))));
            Assert.Null(CreditDatabase.Read(null));
        }

        [Fact]
        public void An_unchanged_list_comes_out_byte_for_byte_the_same_also_with_other_line_breaks_or_a_mark()
        {
            foreach (string text in new[] { List.Dance().Text(), List.Dance().Text().Replace("\r\n", "\n"), List.Dance().Text().Replace("\r\n", "") })
            {
                foreach (byte[] mark in new[] { new byte[0], new byte[] { 0xEF, 0xBB, 0xBF } })
                {
                    byte[] bytes = mark.Concat(Encoding.UTF8.GetBytes(text)).ToArray();
                    CreditDatabase list = CreditDatabase.Read(bytes);
                    Assert.Equal(5, list.Entries.Count);
                    Assert.Equal(bytes, list.Build(new CreditEntry[0], Nothing));
                }
            }
        }

        [Fact]
        public void The_check_notices_every_kind_of_difference()
        {
            CreditDatabase list = CreditDatabase.Read(List.Dance().Build());
            string text = List.Dance().Text();
            List<string> Look(string changed) => list.Check(Encoding.UTF8.GetBytes(changed), new CreditEntry[0], Nothing);

            Assert.Empty(Look(text));
            Assert.NotEmpty(Look(text.Replace("sm00002", "sm00003")));
            Assert.NotEmpty(Look(text.Replace("XMLSchema\"", "XMLSchema2\"")));
            Assert.NotEmpty(Look(text + "\r\n"));
            Assert.NotEmpty(Look("rubbish"));
            Assert.NotEmpty(list.Check(Encoding.UTF8.GetBytes(text), new[] { list.Entries[0] }, Nothing));
        }

        // ---- What moved ----------------------------------------------------------------

        [Fact]
        public void The_plan_follows_the_files_that_were_fixed_and_leaves_the_rest()
        {
            FakeFileOps disk = List.Disk();
            Workspace work = Applied(disk);
            CreditPlan plan = work.PlanCredits();

            Assert.Equal(CreditState.Ready, plan.State);
            Assert.Equal(new[]
            {
                @"Miku: D:\Models\Miku -> E:\MMD\Characters\Miku",
                @"ikClut: D:\Effects\ikClut -> E:\MMD\Effects\ikClut",
                @"SvSSAO: D:\Effects\SvSSAO -> E:\MMD\Effects\SvSSAO"
            }, plan.Moves.Select(m => m.Name + ": " + m.OldFolder + " -> " + m.NewFolder));
            Assert.Equal(3, plan.ToAdd);
            Assert.Equal(3, plan.ToRemove);
            Assert.Equal(1, plan.NotFound);   // the hat
            Assert.False(plan.ManagerRunning);
        }

        [Fact]
        public void A_rule_also_finds_items_no_loaded_project_uses_but_only_where_the_folder_really_is()
        {
            var disk = new FakeFileOps()
                .AddFile(List.File, new List().Add(@"D:\Models\A", "A", "x", "1").Add(@"D:\Models\B", "B", "y", "2").Add(@"D:\Models", "Models", "z", "3").Build())
                .AddFolder(@"E:\M\A").AddFolder(@"E:\Special\A");

            CreditPlan plan = Plan(disk, @"D:\Models", @"E:\M");
            Assert.Equal(new[] { @"E:\M\A", @"E:\M" }, plan.Moves.Select(m => m.NewFolder)); // B is not there: not invented
            Assert.Equal(1, plan.NotFound);

            Assert.Equal(@"E:\Special\A", Plan(disk, "D:", @"E:\Wrong", @"D:\Models", @"E:\M", @"D:\Models\A", @"E:\Special\A").Moves[0].NewFolder);

            disk.AddFolder(@"D:\Models\A");
            Assert.DoesNotContain(Plan(disk, @"D:\Models", @"E:\M").Moves, m => m.Name == "A");  // still where it was: a rule does not touch it
        }

        [Fact]
        public void A_folder_that_still_holds_something_has_not_moved()
        {
            FakeFileOps disk = List.Disk();
            disk.AddFile(@"D:\Models\Miku\readme.txt");         // the folder stayed, only the model is elsewhere
            CreditPlan plan = Applied(disk).PlanCredits();

            Assert.DoesNotContain(plan.Moves, m => m.Name == "Miku");
        }

        [Fact]
        public void An_empty_folder_left_behind_does_not_hide_that_its_files_moved()
        {
            FakeFileOps disk = List.Disk().AddFolder(@"D:\Models\Miku");
            CreditMove miku = Applied(disk).PlanCredits().Moves.Single(m => m.Name == "Miku");
            Assert.True(miku.Adds);
            Assert.False(miku.Replaces);                        // the old folder is there, so its entry stays
        }

        [Fact]
        public void An_entry_the_user_already_made_for_the_new_folder_is_respected()
        {
            var disk = new FakeFileOps()
                .AddFile(List.File, new List()
                    .Add(@"D:\M\Same", "Same", "x", "1").Add(@"E:\M\Same", "Same", "x", "1")
                    .Add(@"D:\M\Other", "Other", "x", "1").Add(@"E:\M\Other", "Other", "somebody else", "1").Build())
                .AddFolder(@"E:\M\Same").AddFolder(@"E:\M\Other");

            CreditPlan plan = Plan(disk, @"D:\M", @"E:\M");
            Assert.Equal(0, plan.ToAdd);
            Assert.Equal("Same", plan.Moves.Single().Name);     // says the same twice: the old one can go
            Assert.Equal(1, plan.ToRemove);                     // "Other" says something else: both stay
        }

        [Fact]
        public void Locations_inside_the_MMD_folder_are_read_and_written_the_short_way()
        {
            var disk = new FakeFileOps()
                .AddFile(List.File, new List().Add(@"UserFile\Model\Old\Miku", "Miku", "x", "1").Add(@"D:\M\Hat", "Hat", "y", "2").Build())
                .AddFile(List.Folder + @"\Setting.xml", Encoding.UTF8.GetBytes(
                    "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<UserFile>\r\n  <FilePath>C:\\MMD\\</FilePath>\r\n</UserFile>"))
                .AddFolder(@"E:\M\Miku").AddFolder(@"C:\MMD\UserFile\Model\Hat");

            string[] rules = { @"C:\MMD\UserFile\Model\Old", @"E:\M", @"D:\M", @"C:\MMD\UserFile\Model" };
            CreditPlan plan = Plan(disk, rules);
            Assert.Equal(new[] { @"E:\M\Miku", @"UserFile\Model\Hat" }, plan.Moves.Select(m => m.NewPath));

            disk.RemoveFile(List.Folder + @"\Setting.xml");      // where MMD is, is not known: the short one is left alone
            Assert.Equal(new[] { @"C:\MMD\UserFile\Model\Hat" }, Plan(disk, rules).Moves.Select(m => m.NewPath));
        }

        // ---- Keep or remove old entries ------------------------------------------------

        [Fact]
        public void Add_only_puts_copies_at_the_end_and_changes_nothing_else()
        {
            FakeFileOps disk = List.Disk();
            Workspace work = Applied(disk);
            ApplyItem item = work.UpdateCredits(work.PlanCredits(), CreditMode.AddOnly);

            Assert.Equal(ApplyOutcome.Updated, item.Outcome);
            Assert.Equal(List.Dance()
                .Add(@"E:\MMD\Characters\Miku", "Miku", "作者A / Author B", "td00001")
                .Add(@"E:\MMD\Effects\ikClut", "ikClut", "作者C", "sm00002", "Effects", "借用")
                .Add(@"E:\MMD\Effects\SvSSAO", "SvSSAO", "作者C", "なし", "Effects").Text(), TextAt(disk));
            Assert.Equal("MMD Credit Manager's database updated: 3 entries added, 0 removed.", work.Log.Entries().Last().Text);

            // Done again: nothing to add, and the old ones could now be tidied away.
            CreditPlan again = work.PlanCredits();
            Assert.Equal(0, again.ToAdd);
            Assert.Equal(3, again.ToRemove);
        }

        [Fact]
        public void Tidy_also_removes_what_was_replaced_but_never_what_is_merely_not_found()
        {
            FakeFileOps disk = List.Disk();
            Workspace work = Applied(disk);
            Assert.Equal(ApplyOutcome.Updated, work.UpdateCredits(work.PlanCredits(), CreditMode.Tidy).Outcome);

            Assert.Equal(new List()
                .Add(@"D:\Stages\Stage", "Stage", "作者D", "nc00003", "Stages")
                .Add(@"D:\Gone\Hat", "Hat", "作者E", "im00004", "Accessory")
                .Add(@"E:\MMD\Characters\Miku", "Miku", "作者A / Author B", "td00001")
                .Add(@"E:\MMD\Effects\ikClut", "ikClut", "作者C", "sm00002", "Effects", "借用")
                .Add(@"E:\MMD\Effects\SvSSAO", "SvSSAO", "作者C", "なし", "Effects").Text(), TextAt(disk));
            Assert.Empty(work.PlanCredits().Moves);
        }

        [Fact]
        public void The_name_follows_a_renamed_folder_unless_the_user_chose_it()
        {
            var disk = new FakeFileOps().AddFile(List.File, new List()
                    .Add(@"D:\M\Miku\v1", @"Miku\v1", "x", "1").Add(@"D:\M\Hat", "My favourite hat", "y", "2").Build())
                .AddFolder(@"E:\R &amp D\Miku\v2").AddFolder(@"E:\M\Hat2");
            CreditPlan plan = Plan(disk, @"D:\M\Miku\v1", @"E:\R &amp D\Miku\v2", @"D:\M\Hat", @"E:\M\Hat2");

            CreditDatabase now = CreditDatabase.Read(plan.Build(CreditMode.Tidy));
            Assert.Empty(plan.Check(plan.Build(CreditMode.Tidy), CreditMode.Tidy));
            Assert.Equal(new[] { @"E:\R &amp D\Miku\v2", @"E:\M\Hat2" }, now.Entries.Select(e => e.Path)); // odd signs survive
            Assert.Equal(new[] { @"Miku\v2", "My favourite hat" }, now.Entries.Select(e => e.Name));
        }

        [Fact]
        public void Fields_this_program_does_not_know_are_copied_too()
        {
            string entry = CreditListBuilder.Entry(@"D:\M\A", "A", "x", "1").Replace("    <Other />", "    <Later kind=\"a>b\"><Deep>1</Deep></Later>\r\n    <!-- note -->\r\n    <Other />");
            var disk = new FakeFileOps().AddFile(List.File, new List().AddText(entry).Build()).AddFolder(@"E:\M\A");
            CreditPlan plan = Plan(disk, @"D:\M", @"E:\M");
            Assert.Equal(new List().AddText(entry.Replace(@"D:\M\A", @"E:\M\A")).Text(), Encoding.UTF8.GetString(plan.Build(CreditMode.Tidy)));
        }

        // ---- As careful as with a project ----------------------------------------------

        [Fact]
        public void One_undo_puts_back_the_projects_and_the_database()
        {
            FakeFileOps disk = List.Disk();
            byte[] pmm = disk.Get(DanceStory.Pmm), list = disk.Get(List.File);
            Workspace work = Applied(disk);
            ApplyItem item = work.UpdateCredits(work.PlanCredits(), CreditMode.AddOnly);
            Assert.StartsWith(List.Folder + @"\_MmdPathUpdater_backup\", item.BackupPath);
            Assert.Equal(list, disk.Get(item.BackupPath));

            // Tidied a moment later: still one update, with one way back.
            Assert.Equal(ApplyOutcome.Updated, work.UpdateCredits(work.PlanCredits(), CreditMode.Tidy).Outcome);
            Assert.Equal(3, work.LastUpdate().Entries.Count);

            Assert.All(work.Undo().Items, i => Assert.Equal(ApplyOutcome.PutBack, i.Outcome));
            Assert.Equal(pmm, disk.Get(DanceStory.Pmm));
            Assert.Equal(list, disk.Get(List.File));
            Assert.Null(work.LastUpdate());
        }

        [Fact]
        public void An_update_of_another_day_is_not_mixed_with_the_database()
        {
            FakeFileOps disk = List.Disk();
            Workspace work = Applied(disk);
            work.SetRuleRemembered(work.Session.Rules.First(r => !r.SingleFile), true);
            work.Close();

            Workspace next = WorkspaceTests.Started(disk);
            CreditPlan plan = next.PlanCredits();                                   // from the remembered rule alone
            Assert.True(plan.ToAdd > 0);
            byte[] fixedPmm = disk.Get(DanceStory.Pmm);
            Assert.Equal(ApplyOutcome.Updated, next.UpdateCredits(plan, CreditMode.AddOnly).Outcome);
            Assert.Equal(List.File, next.LastUpdate().Entries.Single().File);

            next.Undo();
            Assert.Equal(fixedPmm, disk.Get(DanceStory.Pmm));
            Assert.Equal(List.Dance().Text(), TextAt(disk));
        }

        [Theory]
        [InlineData("backup")]
        [InlineData("write")]
        [InlineData("swap")]
        public void When_a_step_fails_the_database_is_as_it_was_and_the_projects_can_still_be_undone(string step)
        {
            FakeFileOps disk = List.Disk();
            Workspace work = Applied(disk);
            CreditPlan plan = work.PlanCredits();
            disk.FailWhen = (operation, file) => operation == step && file.IndexOf("DataBase", StringComparison.Ordinal) >= 0 ? FakeFileOps.InUse() : null;

            ApplyItem item = work.UpdateCredits(plan, CreditMode.Tidy);
            disk.FailWhen = null;

            Assert.Equal(ApplyOutcome.NotChanged, item.Outcome);
            Assert.Equal(ProblemCode.FileInUse, item.Problems.Single().Code);
            Assert.Equal(List.Dance().Text(), TextAt(disk));
            Assert.DoesNotContain(disk.AllFiles, f => f.EndsWith(SafeWriter.TempSuffix, StringComparison.Ordinal));
            Assert.Equal(new[] { DanceStory.Pmm, DanceStory.Emm }.OrderBy(f => f), work.LastUpdate().Entries.Select(e => e.File).OrderBy(f => f));
        }

        [Fact]
        public void A_disk_that_damages_the_new_list_is_noticed_and_the_original_comes_back()
        {
            FakeFileOps disk = List.Disk();
            Workspace work = Applied(disk);
            CreditPlan plan = work.PlanCredits();
            int swaps = 0;
            disk.Tamper = (operation, file, bytes) => operation == "swap" && file == List.File && swaps++ == 0 ? bytes.Take(50).ToArray() : bytes;

            Assert.Equal(ApplyOutcome.PutBack, work.UpdateCredits(plan, CreditMode.AddOnly).Outcome);
            Assert.Equal(List.Dance().Text(), TextAt(disk));
        }

        [Fact]
        public void A_database_changed_since_the_question_was_asked_is_left_alone()
        {
            FakeFileOps disk = List.Disk();
            Workspace work = Applied(disk);
            CreditPlan plan = work.PlanCredits();
            byte[] newer = List.Dance().Add(@"C:\New", "New", "a", "b").Build();
            disk.AddFile(List.File, newer);

            Assert.Equal(ProblemCode.ChangedOutside, work.UpdateCredits(plan, CreditMode.AddOnly).Problems.Single().Code);
            Assert.Equal(newer, disk.Get(List.File));
        }

        [Fact]
        public void A_missing_or_unreadable_database_is_said_not_a_crash()
        {
            var disk = new FakeFileOps();
            Assert.Equal(CreditState.NoList, Plan(disk).State);
            disk.AddFile(List.File, Encoding.UTF8.GetBytes("<html/>"));
            Assert.Equal(CreditState.CannotRead, Plan(disk).State);
            disk.FailWhen = (operation, file) => operation == "read" ? FakeFileOps.InUse() : null;
            Assert.Equal(CreditState.CannotRead, Plan(disk).State);
            disk.FailWhen = null;
            disk.AddFile(List.File, new List().Build());         // no entries yet
            Assert.Equal(CreditState.Ready, Plan(disk).State);
            Assert.Empty(Plan(disk).Moves);
        }

        // ---- Finding the program -------------------------------------------------------

        [Fact]
        public void MMD_Credit_Manager_is_found_at_start_among_the_programs_run_before()
        {
            FakeFileOps disk = List.Disk();
            var pc = new FakeEnvironment();
            pc.RecentlyRun.Add(@"C:\Other\MMDCreditManager.exe");   // its database is not there
            pc.RecentlyRun.Add(List.Exe);
            Workspace work = WorkspaceTests.Started(disk, pc);
            work.Add(new[] { DanceStory.Pmm });
            work.Locate(Row(work, "ikClut.x"), NewClut);
            work.Apply();
            Assert.True(work.UsesCreditManager);
            Assert.Equal(List.Folder, work.Settings.CreditManagerFolder);
            Assert.Equal(List.Folder, Settings.Load(disk, WorkspaceTests.Data).CreditManagerFolder);

            pc.Running.Add(List.Exe);
            Assert.True(work.PlanCredits().ManagerRunning);         // whatever its exe is called
        }

        [Fact]
        public void Only_a_folder_that_holds_the_database_is_accepted()
        {
            Workspace work = WorkspaceTests.Started(List.Disk());
            Assert.False(work.SetCreditManager(@"C:\MMD"));
            Assert.False(work.SetCreditManager(null));
            Assert.True(work.SetCreditManager(List.Folder + "\\"));
            Assert.Equal(List.Folder, work.Settings.CreditManagerFolder);
        }

        // ---- A real one, if there is one in samples --------------------------------------

        /// <summary>Only reads. Nothing about the contents is written into the test's output.</summary>
        [Fact]
        public void A_real_database_survives_adding_and_tidying()
        {
            foreach (string path in SampleFilesTests.SampleFiles(".xml").Where(f => Path.GetFileName(f) == CreditPlan.ListName))
            {
                byte[] original = File.ReadAllBytes(path);
                CreditDatabase list = CreditDatabase.Read(original);
                Assert.True(list != null && list.Entries.Count > 0, "The sample database was not understood.");
                Assert.True(list.Build(new CreditEntry[0], Nothing).SequenceEqual(original), "Not the same bytes.");

                // Pretend everything moved to another drive, and that all of it is there.
                var disk = new FakeFileOps().AddFile(List.File, original);
                var rules = new List<string>();
                foreach (string drive in list.Entries.Select(e => PathText.Split(e.Path)[0]).Distinct(StringComparer.OrdinalIgnoreCase))
                    rules.AddRange(new[] { drive, @"Q:\New" + rules.Count });
                foreach (CreditEntry entry in list.Entries)
                    disk.AddFolder(rules[rules.FindIndex(r => PathText.Same(r, PathText.Split(entry.Path)[0])) + 1] + entry.Path.Substring(2));

                CreditPlan plan = Plan(disk, rules.ToArray());
                Assert.Equal(list.Entries.Count, plan.ToAdd);
                foreach (CreditMode mode in new[] { CreditMode.AddOnly, CreditMode.Tidy })
                    Assert.True(plan.Check(plan.Build(mode), mode).Count == 0, "The changed copy did not pass the check.");
            }
        }
    }
}
