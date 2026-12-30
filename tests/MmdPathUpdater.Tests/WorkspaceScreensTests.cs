using System;
using System.Collections.Generic;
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
    /// What the Folder rules tab, the Settings tab and the "Welcome back" dialog do,
    /// tested without a screen. Same story as <see cref="WorkspaceTests"/>.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class WorkspaceScreensTests : IDisposable
    {
        private const string Data = WorkspaceTests.Data;
        private const string Pmm = DanceStory.Pmm;
        private const string Emm = DanceStory.Emm;
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";

        public void Dispose() => Strings.Use(Strings.English);

        private static Workspace Started(FakeFileOps disk, Action<Settings> setUp = null) => WorkspaceTests.Started(disk, null, setUp);

        private static PathRow Row(Workspace workspace, string fileName)
            => workspace.Session.Rows.Single(r => PathText.FileName(r.OriginalPath) == fileName);

        private static List<string> Said(Workspace workspace) => workspace.Log.Entries().Select(e => e.Text).ToList();

        private static int Fixed(Workspace workspace) => workspace.Session.Count(RowStatus.Fixed);

        private sealed class PowerCut : Exception
        {
        }

        // ---- Folder rules ------------------------------------------------------------

        [Fact]
        public void A_rule_typed_by_the_user_is_tried_at_once()
        {
            Workspace workspace = Started(DanceStory.Disk());
            workspace.Add(new[] { Pmm });

            Assert.True(workspace.AddRule(@"D:\", @"E:\MMD\"));

            MappingRule rule = workspace.Session.Rules.Single();
            Assert.Equal(RuleSource.Typed, rule.LearnedFrom);
            Assert.True(rule.On);
            Assert.True(rule.Remember);
            Assert.Equal(6, Fixed(workspace));                                  // everything but the model, whose folder was renamed
            Assert.Equal(RowStatus.Missing, Row(workspace, "miku.pmx").Status);
            Assert.Equal(RowStatus.Ok, Row(workspace, "stage.pmx").Status);     // never touched: it was not missing
            Assert.Contains(@"Rule added: D:\ → E:\MMD", Said(workspace));
            Assert.Contains("6 more files fixed by folder rules.", Said(workspace));
        }

        [Theory]
        [InlineData("", @"E:\MMD")]
        [InlineData(@"D:\Effects", "")]
        [InlineData("   ", "   ")]
        [InlineData(@"D:\Effects", @"d:\effects\")]      // the same folder, written differently
        [InlineData(null, null)]
        public void A_rule_that_says_nothing_is_not_added(string oldFolder, string newFolder)
        {
            Workspace workspace = Started(DanceStory.Disk());
            workspace.Add(new[] { Pmm });

            Assert.False(workspace.AddRule(oldFolder, newFolder));
            Assert.Empty(workspace.Session.Rules);
        }

        [Fact]
        public void The_same_rule_is_not_added_twice()
        {
            Workspace workspace = Started(DanceStory.Disk());
            Assert.True(workspace.AddRule(@"D:\Effects", @"E:\MMD\Effects"));
            Assert.False(workspace.AddRule(@"d:\effects\", @"E:\MMD\Effects"));
            Assert.Single(workspace.Session.Rules);
        }

        [Fact]
        public void An_edited_rule_keeps_its_place_and_its_ticks_and_is_tried_at_once()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            workspace.AddRule(@"D:\Effects", @"E:\Wrong\Effects");               // a slip of the keyboard: fixes nothing
            workspace.AddRule(@"D:\Music", @"E:\MMD\Music");
            MappingRule slip = workspace.Session.Rules[0];
            workspace.SetRuleRemembered(slip, true);
            Assert.Equal(1, Fixed(workspace));                                   // the song only

            Assert.True(workspace.ChangeRule(slip, @"D:\Effects", @"E:\MMD\Effects"));

            MappingRule corrected = workspace.Session.Rules[0];
            Assert.Equal(@"E:\MMD\Effects", corrected.NewFolder);
            Assert.True(corrected.Remember);
            Assert.True(corrected.On);
            Assert.Equal(2, workspace.Session.Rules.Count);
            Assert.Equal(6, Fixed(workspace));
            Assert.Contains(@"Rule changed: D:\Effects → E:\MMD\Effects", Said(workspace));

            // Remembered for next time as corrected, not as first typed.
            SavedRule remembered = Settings.Load(disk, Data).Rules[0];
            Assert.Equal(@"E:\MMD\Effects", remembered.NewFolder);

            // It cannot be turned into a copy of another rule, nor into nothing; saying the same again changes nothing.
            Assert.False(workspace.ChangeRule(corrected, @"D:\Music", @"E:\MMD\Music"));
            Assert.False(workspace.ChangeRule(corrected, @"D:\Effects", ""));
            Assert.True(workspace.ChangeRule(corrected, @"D:\Effects\", @"E:\MMD\Effects"));
            Assert.Same(corrected, workspace.Session.Rules[0]);
            Assert.False(workspace.ChangeRule(null, @"D:\A", @"E:\B"));
        }

        [Fact]
        public void A_deleted_rule_leaves_its_fixes_and_is_forgotten_for_next_time()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);                // learns the rule, which fixes five more
            MappingRule rule = workspace.Session.Rules.Single();
            workspace.SetRuleRemembered(rule, true);
            Assert.Single(Settings.Load(disk, Data).Rules);                       // kept at once, not only on closing

            workspace.DeleteRule(rule);

            Assert.Empty(workspace.Session.Rules);
            Assert.Equal(6, Fixed(workspace));                                    // what it fixed stays fixed
            Assert.Empty(Settings.Load(disk, Data).Rules);
            Assert.Contains(@"Rule deleted: D:\ → E:\MMD", Said(workspace));

            workspace.DeleteRule(rule);                                           // twice, or nothing at all: no harm
            workspace.DeleteRule(null);

            // Next time the rule really is gone: the project is all missing again until something is located.
            workspace.Close();
            Workspace next = Started(disk);
            Assert.Empty(next.Session.Rules);
        }

        [Fact]
        public void A_rule_switched_off_is_not_used_and_switching_it_on_tries_it_at_once()
        {
            Workspace workspace = Started(DanceStory.Disk());
            workspace.Add(new[] { Pmm });
            workspace.AddRule(@"D:\", @"E:\MMD");
            MappingRule rule = workspace.Session.Rules.Single();
            workspace.Clear(Row(workspace, "ikClut.x"));
            Assert.Equal(5, Fixed(workspace));

            Assert.Equal(0, workspace.SetRuleOn(rule, false));
            Assert.Equal(0, workspace.TryAllRules());
            Assert.Equal("No more files could be fixed.", Said(workspace).Last());
            Assert.Equal(RowStatus.Missing, Row(workspace, "ikClut.x").Status);

            Assert.Equal(1, workspace.SetRuleOn(rule, true));
            Assert.Equal(RowStatus.Fixed, Row(workspace, "ikClut.x").Status);
            Assert.Equal(FixedBy.Rule, Row(workspace, "ikClut.x").FixedBy);
            Assert.Equal(0, workspace.SetRuleOn(rule, true));                     // already on: nothing happens
            Assert.Equal(0, workspace.SetRuleOn(null, true));
        }

        [Fact]
        public void Try_all_rules_again_fixes_what_has_become_fixable_and_says_how_many()
        {
            FakeFileOps disk = DanceStory.Disk();
            disk.DeleteFile(@"E:\MMD\Music\song.wav");                            // not copied over yet
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            workspace.AddRule(@"D:\", @"E:\MMD");
            Assert.Equal(RowStatus.Missing, Row(workspace, "song.wav").Status);

            disk.AddFile(@"E:\MMD\Music\song.wav");                               // the user copies it, then comes back
            Assert.Equal(1, workspace.TryAllRules());

            Assert.Equal(RowStatus.Fixed, Row(workspace, "song.wav").Status);
            Assert.Equal("1 more file fixed.", Said(workspace).Last());
        }

        [Fact]
        public void The_Remember_tick_is_kept_the_moment_it_is_set_and_dropped_the_moment_it_is_cleared()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.AddRule(@"D:\Effects", @"E:\MMD\Effects");
            MappingRule rule = workspace.Session.Rules.Single();

            workspace.SetRuleRemembered(rule, true);
            Assert.Equal(@"D:\Effects", Settings.Load(disk, Data).Rules.Single().OldFolder);

            workspace.SetRuleRemembered(rule, false);
            Assert.Empty(Settings.Load(disk, Data).Rules);
            workspace.SetRuleRemembered(null, true);
        }

        // ---- Settings ----------------------------------------------------------------

        [Fact]
        public void A_language_chosen_in_Settings_is_used_at_once_and_next_time()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);

            workspace.SetLanguage(Strings.TraditionalChinese);
            Assert.Equal(Strings.TraditionalChinese, Strings.Language);
            Assert.Equal(Strings.TraditionalChinese, Settings.Load(disk, Data).Language);

            workspace.SetLanguage(Strings.English);
            Assert.Equal("Fix paths", Strings.Get("Tab.Fix"));

            workspace.SetLanguage(null);                                          // nothing chosen means: follow Windows
            Assert.Equal(Settings.FollowWindows, Settings.Load(disk, Data).Language);
        }

        [Fact]
        public void An_MMD_folder_is_accepted_only_when_MMD_is_in_it_and_files_kept_there_are_found()
        {
            const string mmd = @"C:\Tools\MikuMikuDance_v932x64";
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = @"UserFile\Model\miku.pmd" });
            FakeFileOps disk = new FakeFileOps()
                .AddFile(mmd + @"\MikuMikuDance.exe")
                .AddFile(mmd + @"\UserFile\Model\miku.pmd")
                .AddFile(@"C:\Projects\dance.pmm", pmm.Build());
            Workspace workspace = Started(disk);
            workspace.Add(new[] { @"C:\Projects\dance.pmm" });
            Assert.Equal(RowStatus.Unknown, workspace.Session.Rows.Single().Status);   // "Can't tell": MMD's folder is not known

            Assert.False(workspace.AddMmdFolder(@"C:\Tools"));                    // MikuMikuDance.exe is not in there
            Assert.False(workspace.AddMmdFolder(""));
            Assert.False(workspace.AddMmdFolder(null));
            Assert.False(workspace.AddMmdFolder("C:\\Tools\\<bad|name>?"));
            Assert.Empty(workspace.Settings.MmdFolders);

            Assert.True(workspace.AddMmdFolder(mmd + @"\"));
            Assert.Equal(new[] { mmd }, workspace.Settings.MmdFolders);
            Assert.Equal(new[] { mmd }, Settings.Load(disk, Data).MmdFolders);
            Assert.Equal(RowStatus.Ok, workspace.Session.Rows.Single().Status);

            Assert.True(workspace.AddMmdFolder(mmd));                              // already listed: fine, and listed once
            Assert.Single(workspace.Settings.MmdFolders);

            workspace.RemoveMmdFolder(mmd.ToUpperInvariant());
            Assert.Empty(Settings.Load(disk, Data).MmdFolders);
            Assert.Equal(RowStatus.Unknown, workspace.Session.Rows.Single().Status);
        }

        [Fact]
        public void Find_automatically_adds_what_it_finds_and_keeps_it()
        {
            const string mmd = @"C:\Tools\MikuMikuDance_v932x64";
            FakeFileOps disk = new FakeFileOps().AddFile(mmd + @"\MikuMikuDance.exe");
            var pc = new FakeEnvironment();
            Workspace workspace = WorkspaceTests.Started(disk, pc);
            Assert.Empty(workspace.FindMmdNow());                                  // Windows knows nothing about MMD yet

            pc.OpenCommands.Add("\"" + mmd + "\\MikuMikuDance.exe\" \"%1\"");
            Assert.Equal(new[] { mmd }, workspace.FindMmdNow());
            Assert.Equal(new[] { mmd }, Settings.Load(disk, Data).MmdFolders);
            Assert.Empty(workspace.FindMmdNow());                                  // nothing new the second time
        }

        [Fact]
        public void Asset_folders_and_switches_are_kept_the_moment_they_change()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);

            workspace.RememberAssetFolder(@"E:\MMD");
            workspace.RememberAssetFolder(@"E:\Library");
            workspace.RemoveAssetFolder(@"e:\mmd\");
            workspace.SetRestoreSession(false);
            workspace.SetPlaySound(false);
            workspace.SetAsk(Questions.Apply, false);
            workspace.SetAsk(Questions.Undo, false);
            workspace.SetAsk(Questions.Undo, true);

            Settings kept = Settings.Load(disk, Data);
            Assert.Equal(new[] { @"E:\Library" }, kept.AssetFolders);
            Assert.False(kept.RestoreSession);
            Assert.False(kept.PlaySound);
            Assert.False(kept.ShouldAsk(Questions.Apply));
            Assert.True(kept.ShouldAsk(Questions.Undo));
        }

        [Fact]
        public void Changing_the_text_setting_reads_the_projects_again_and_keeps_the_work()
        {
            // One model has a Japanese name. Read as Japanese it is "ミク"; read as Chinese it is something else.
            FakeFileOps disk = DanceStory.Disk();
            var pmm = new PmmBuilder();
            pmm.Models.Add(new PmmBuilder.Model { Name = "Miku", Path = @"D:\Models\ミク\miku.pmx" });
            pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "ikClut.x", Path = @"D:\Effects\ikClut\ikClut.x" });
            disk.AddFile(@"C:\MMD\Projects\japanese.pmm", pmm.Build());

            Workspace workspace = Started(disk);
            workspace.Add(new[] { @"C:\MMD\Projects\japanese.pmm" });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            workspace.SetRuleRemembered(workspace.Session.Rules.Single(), true);
            Assert.Contains(workspace.Session.Rows, r => r.OriginalPath == @"D:\Models\ミク\miku.pmx");

            Assert.True(workspace.SetCodePage(936));

            Assert.Equal(936, Settings.Load(disk, Data).CodePage);
            Assert.Single(workspace.Session.Projects);
            Assert.DoesNotContain(workspace.Session.Rows, r => r.OriginalPath == @"D:\Models\ミク\miku.pmx");   // read differently now
            Assert.Equal(RowStatus.Fixed, Row(workspace, "ikClut.x").Status);                                   // the work is kept
            Assert.Equal(NewClut, Row(workspace, "ikClut.x").NewPath);
            Assert.True(workspace.Session.Rules.Single().Remember);

            // A setting this PC cannot use for MMD is refused and changes nothing.
            Assert.False(workspace.SetCodePage(1200));
            Assert.False(workspace.SetCodePage(-1));
            Assert.Equal(936, workspace.Settings.CodePage);

            Assert.True(workspace.SetCodePage(932));
            Assert.Contains(workspace.Session.Rows, r => r.OriginalPath == @"D:\Models\ミク\miku.pmx");
            Assert.True(workspace.SetCodePage(932));                               // the same again: nothing to do
        }

        [Fact]
        public void Changing_the_text_setting_with_nothing_loaded_keeps_the_rules()
        {
            Workspace workspace = Started(DanceStory.Disk());
            workspace.AddRule(@"D:\Effects", @"E:\MMD\Effects");

            Assert.True(workspace.SetCodePage(950));

            Assert.Empty(workspace.Session.Projects);
            Assert.Equal(@"D:\Effects", workspace.Session.Rules.Single().OldFolder);
        }

        // ---- Small things the screens ask for ------------------------------------------

        [Fact]
        public void A_rule_being_edited_keeps_count_of_what_it_fixed()
        {
            Workspace workspace = Started(DanceStory.Disk());
            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);               // teaches "D:\ is now E:\MMD", which fixes five more

            MappingRule learned = workspace.Session.Rules.Single();
            Assert.Equal(5, learned.FixedCount);

            Assert.True(workspace.ChangeRule(learned, @"D:\Models", @"E:\MMD\Characters"));

            MappingRule changed = workspace.Session.Rules.Single();
            Assert.Equal(6, changed.FixedCount);                                 // the five it fixed before, and now the model
            Assert.Equal(7, Fixed(workspace));
        }

        [Fact]
        public void The_rule_dialog_is_offered_the_folders_of_what_is_still_missing()
        {
            Workspace workspace = Started(DanceStory.Disk());
            Assert.Empty(workspace.FoldersOfMissingFiles());                     // nothing loaded, nothing to offer

            workspace.Add(new[] { Pmm });
            Assert.Equal(
                new[]
                {
                    @"D:\", @"D:\Effects", @"D:\Effects\Diffusion7", @"D:\Effects\ikClut", @"D:\Effects\Shader",
                    @"D:\Effects\SvSSAO", @"D:\Models", @"D:\Models\Miku", @"D:\Music"
                },
                workspace.FoldersOfMissingFiles());                              // each folder once, parents included; never the stage's

            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            Assert.Equal(new[] { @"D:\", @"D:\Models", @"D:\Models\Miku" }, workspace.FoldersOfMissingFiles());

            workspace.Locate(Row(workspace, "miku.pmx"), NewMiku);
            Assert.Empty(workspace.FoldersOfMissingFiles());
        }

        [Fact]
        public void There_is_a_backup_folder_to_open_only_once_something_was_saved()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            Assert.Empty(workspace.BackupFoldersToOpen());

            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            workspace.Apply();

            // The .emm sits next to the .pmm, so they share one.
            string dance = @"C:\MMD\Projects\" + SafeWriter.BackupFolderName;
            Assert.Equal(new[] { dance }, workspace.BackupFoldersToOpen());

            // The last update comes first, also when other projects have backups and come first by name.
            disk.AddFile(@"C:\MMD\Early\a.pmm", disk.Get(Pmm));
            disk.AddFile(@"C:\MMD\Early\" + SafeWriter.BackupFolderName + @"\2026-12-01 10.00.00\a.pmm");
            workspace.Add(new[] { @"C:\MMD\Early\a.pmm" });
            Assert.Equal(new[] { dance, @"C:\MMD\Early\" + SafeWriter.BackupFolderName }, workspace.BackupFoldersToOpen());

            // It can be opened without adding its projects again.
            workspace.Remove(workspace.Session.Projects.ToArray());
            Assert.Equal(new[] { dance }, workspace.BackupFoldersToOpen());
        }

        [Fact]
        public void The_program_knows_whether_it_was_stopped_in_the_middle_of_saving()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            Assert.False(workspace.WasSaving);

            workspace.Apply();
            Assert.False(workspace.WasSaving);                                  // finished: nothing is under way

            workspace.Undo();
            Assert.False(workspace.WasSaving);

            // An ordinary failure is reported file by file; the saving itself still finished.
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            disk.FailWhen = (step, path) => step == "swap" && path == Emm ? new System.IO.IOException("in use") : null;
            workspace.Apply();
            Assert.False(workspace.WasSaving);

            // Something nobody planned for, in the middle: this is what the closing message must not gloss over.
            disk.FailWhen = (step, path) => step == "swap" && path == Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => workspace.Apply());
            Assert.True(workspace.WasSaving);
        }

        // ---- An update that was interrupted --------------------------------------------

        /// <summary>The power goes while the second of two projects is being swapped in. The program is then started again.</summary>
        private static Workspace AfterPowerCut(FakeFileOps disk)
        {
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Pmm });
            workspace.Locate(Row(workspace, "ikClut.x"), NewClut);
            workspace.Locate(Row(workspace, "miku.pmx"), NewMiku);

            disk.FailWhen = (step, path) => step == "swap" && path == Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => workspace.Apply());
            disk.FailWhen = null;

            return Started(disk);
        }

        [Fact]
        public void Normally_there_is_no_interrupted_update()
        {
            Workspace workspace = Started(DanceStory.Disk());
            Assert.Null(workspace.Unfinished());
            Assert.Empty(workspace.Look(null));
            Assert.Empty(workspace.PutBackUnfinished(null).Items);
        }

        [Fact]
        public void After_a_power_cut_the_program_knows_which_projects_were_reached_and_can_finish()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = AfterPowerCut(disk);

            ApplyJournal notes = workspace.Unfinished();
            Assert.NotNull(notes);
            List<JournalStatus> look = workspace.Look(notes);
            Assert.Equal(FileState.Updated, look.Single(s => s.Entry.File == Pmm).State);
            Assert.Equal(FileState.Original, look.Single(s => s.Entry.File == Emm).State);

            ApplyResult result = workspace.FinishUpdate(notes).Result;

            Assert.Equal(2, result.Count(ApplyOutcome.Updated));
            Assert.Null(workspace.Unfinished());
            Assert.NotNull(workspace.LastUpdate());                                // and it can still be undone
            Assert.Contains("Saved and checked dance.emm: 7 locations changed.", Said(workspace));

            // Read afresh, nothing in either project is missing.
            var check = new RelocationSession(disk, Encoding.GetEncoding(932));
            check.AddProject(Pmm);
            check.AddProject(Emm);
            Assert.All(check.Rows, row => Assert.Equal(RowStatus.Ok, row.Status));
        }

        [Fact]
        public void After_a_power_cut_the_originals_can_be_put_back_instead()
        {
            FakeFileOps disk = DanceStory.Disk();
            byte[] pmmBefore = disk.Get(Pmm), emmBefore = disk.Get(Emm);
            Workspace workspace = AfterPowerCut(disk);
            Assert.NotEqual(pmmBefore, disk.Get(Pmm));                             // the first project was already updated

            ApplyResult result = workspace.PutBackUnfinished(workspace.Unfinished());

            Assert.Equal(pmmBefore, disk.Get(Pmm));
            Assert.Equal(emmBefore, disk.Get(Emm));
            Assert.Null(workspace.Unfinished());
            Assert.All(result.Items, item => Assert.Empty(item.Problems));
            Assert.Contains("Restored the original of dance.pmm.", Said(workspace));
        }

        [Fact]
        public void Deciding_later_changes_nothing_and_the_question_comes_back()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = AfterPowerCut(disk);
            byte[] pmm = disk.Get(Pmm), emm = disk.Get(Emm);
            Assert.NotNull(workspace.Unfinished());
            workspace.Close();

            Workspace next = Started(disk);                                        // another day

            Assert.NotNull(next.Unfinished());
            Assert.Equal(pmm, disk.Get(Pmm));
            Assert.Equal(emm, disk.Get(Emm));
        }

        // ---- Checking for a newer version ----------------------------------------------

        private const string Address = "https://example.invalid/releases/latest";

        [Theory]
        [InlineData("{ \"tag_name\": \"v0.2.0\", \"name\": \"Second\" }", "0.1.0", UpdateAnswer.Newer, "0.2.0")]
        [InlineData("{\"tag_name\":\"0.1.0\"}", "0.1.0", UpdateAnswer.UpToDate, "0.1.0")]
        [InlineData("{\"tag_name\" : \"v0.1.0\"}", "0.3.0", UpdateAnswer.UpToDate, "0.1.0")]
        [InlineData("{\"tag_name\":\"V1.0.0-beta\"}", "0.9.0", UpdateAnswer.Newer, "1.0.0-beta")]
        [InlineData("{\"name\":\"no version here\"}", "0.1.0", UpdateAnswer.Failed, null)]
        [InlineData("<html>Not found</html>", "0.1.0", UpdateAnswer.Failed, null)]
        [InlineData("", "0.1.0", UpdateAnswer.Failed, null)]
        [InlineData(null, "0.1.0", UpdateAnswer.Failed, null)]
        public void The_newest_release_is_compared_with_this_version(string answer, string current, UpdateAnswer expected, string newest)
        {
            Assert.Equal(expected, UpdateCheck.Look(Address, current, address => answer, out string found));
            Assert.Equal(newest, found);
        }

        [Fact]
        public void A_page_that_cannot_be_reached_is_an_answer_too_never_a_crash()
        {
            Assert.Equal(UpdateAnswer.Failed, UpdateCheck.Look(Address, "0.1.0", a => throw new TimeoutException(), out string newest));
            Assert.Null(newest);
            Assert.Equal(UpdateAnswer.Failed, UpdateCheck.Look(Address, "0.1.0", null, out newest));

            // Without an address nothing is asked at all.
            bool asked = false;
            Assert.Equal(UpdateAnswer.Failed, UpdateCheck.Look("", "0.1.0", a => { asked = true; return "{}"; }, out newest));
            Assert.False(asked);
        }

        [Fact]
        public void Only_the_address_given_is_asked_and_only_once()
        {
            var asked = new List<string>();
            UpdateCheck.Look(Address, "0.1.0", a => { asked.Add(a); return "{\"tag_name\":\"v0.1.1\"}"; }, out _);
            Assert.Equal(new[] { Address }, asked);
        }
    }
}
