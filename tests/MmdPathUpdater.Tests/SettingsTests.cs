using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// What the program remembers between runs. Everything here runs on the pretend
    /// disk; the real settings folder is never touched.
    /// </summary>
    public class SettingsTests
    {
        private const string Data = @"C:\AppData\MmdPathUpdater";
        private const string File = Data + @"\settings.json";

        private static FakeFileOps DiskWith(string json)
            => new FakeFileOps().AddFile(File, Encoding.UTF8.GetBytes(json));

        // ---- Defaults ------------------------------------------------------------------

        [Fact]
        public void The_first_run_starts_with_working_defaults()
        {
            Settings settings = Settings.Load(new FakeFileOps(), Data);

            Assert.True(settings.FirstRun);
            Assert.Equal(Settings.FollowWindows, settings.Language);
            Assert.Empty(settings.MmdFolders);
            Assert.Empty(settings.AssetFolders);
            Assert.Empty(settings.Rules);
            Assert.True(settings.RestoreSession);
            Assert.True(settings.PlaySound);
            Assert.Equal(0, settings.CodePage);
            Assert.Empty(settings.Window);
            Assert.All(Questions.All, question => Assert.True(settings.ShouldAsk(question)));
        }

        [Fact]
        public void Loading_never_writes_anything()
        {
            var disk = new FakeFileOps();
            Settings.Load(disk, Data);
            Assert.Empty(disk.Log);
        }

        // ---- Keeping them --------------------------------------------------------------

        [Fact]
        public void What_is_saved_comes_back_the_same()
        {
            var disk = new FakeFileOps();
            var settings = Settings.Load(disk, Data);
            settings.Language = Strings.TraditionalChinese;
            settings.MmdFolders.Add(@"C:\MMD\MikuMikuDance_v932x64");
            settings.AssetFolders.Add(@"E:\MMD\Effects");
            settings.AssetFolders.Add(@"E:\MMD\キャラクター");          // names in any language survive
            settings.RestoreSession = false;
            settings.PlaySound = false;
            settings.CodePage = 950;
            settings.Window = new List<int> { 40, 60, 1100, 700 };
            settings.SetAsk(Questions.Apply, false);
            settings.RememberRules(new[]
            {
                new MappingRule(@"C:\Old", @"E:\MMD", false, RuleSource.You) { Remember = true },
            });

            settings.Save(disk, Data);
            Settings again = Settings.Load(disk, Data);

            Assert.False(again.FirstRun);
            Assert.Equal(Strings.TraditionalChinese, again.Language);
            Assert.Equal(new[] { @"C:\MMD\MikuMikuDance_v932x64" }, again.MmdFolders);
            Assert.Equal(new[] { @"E:\MMD\Effects", @"E:\MMD\キャラクター" }, again.AssetFolders);
            Assert.False(again.RestoreSession);
            Assert.False(again.PlaySound);
            Assert.Equal(950, again.CodePage);
            Assert.Equal(new[] { 40, 60, 1100, 700 }, again.Window);
            Assert.False(again.ShouldAsk(Questions.Apply));
            Assert.True(again.ShouldAsk(Questions.Undo));
            Assert.Single(again.Rules);
        }

        [Fact]
        public void Saving_never_leaves_a_half_written_file()
        {
            var disk = new FakeFileOps();
            new Settings().Save(disk, Data);

            // Written beside the real file first, then swapped in whole.
            Assert.Equal(new[] { "write " + File + ".tmp", "swap " + File }, disk.Log);
            Assert.Equal(new[] { File }, disk.AllFiles);
        }

        [Fact]
        public void A_first_save_ends_the_first_run()
        {
            var disk = new FakeFileOps();
            Settings settings = Settings.Load(disk, Data);
            settings.Save(disk, Data);

            Assert.False(settings.FirstRun);
            Assert.False(Settings.Load(disk, Data).FirstRun);
        }

        // ---- Files that are damaged, older, or edited by hand ---------------------------

        [Theory]
        [InlineData("")]
        [InlineData("not a settings file at all")]
        [InlineData("{ \"Language\": ")]                                  // cut off
        [InlineData("[1, 2, 3]")]
        [InlineData("{ \"MmdFolders\": 5 }")]                             // the wrong kind of value
        [InlineData("{ \"RestoreSession\": \"perhaps\" }")]
        [InlineData("null")]
        public void A_damaged_settings_file_gives_the_defaults_instead_of_an_error(string json)
        {
            Settings settings = Settings.Load(DiskWith(json), Data);

            Assert.Equal(Settings.FollowWindows, settings.Language);
            Assert.True(settings.RestoreSession);
            Assert.NotNull(settings.MmdFolders);
            Assert.NotNull(settings.AssetFolders);
            Assert.NotNull(settings.Rules);
            Assert.NotNull(settings.QuestionsNotAsked);
            Assert.NotNull(settings.Window);
        }

        [Fact]
        public void A_file_from_an_older_version_keeps_the_defaults_for_what_it_lacks()
        {
            // An older version knew only these two settings.
            Settings settings = Settings.Load(DiskWith("{ \"Language\": \"en\", \"AssetFolders\": [\"E:\\\\MMD\"] }"), Data);

            Assert.False(settings.FirstRun);
            Assert.Equal("en", settings.Language);
            Assert.Equal(new[] { @"E:\MMD" }, settings.AssetFolders);
            Assert.True(settings.RestoreSession);   // not in the file: the default, not "false"
            Assert.True(settings.PlaySound);
            Assert.Empty(settings.QuestionsNotAsked);
        }

        [Fact]
        public void Odd_things_in_a_hand_edited_file_are_tidied_away()
        {
            string json = "{"
                + "\"Language\": \"  \","
                + "\"MmdFolders\": null,"
                + "\"AssetFolders\": [\"E:\\\\MMD\\\\\", \"e:/mmd\", \"\", null, \"   \", \"E:\\\\Other\"],"
                + "\"Rules\": [null, {\"OldFolder\": \"\", \"NewFolder\": \"E:\\\\X\"}, {\"OldFolder\": \"C:\\\\Old\", \"NewFolder\": \"E:\\\\MMD\", \"On\": true, \"LearnedFrom\": \"Nobody\"}],"
                + "\"CodePage\": -7,"
                + "\"QuestionsNotAsked\": [\"Undo\", \"Undo\", \"FormatDisk\", null],"
                + "\"Window\": [10, 10, 5, 5]"
                + "}";

            Settings settings = Settings.Load(DiskWith(json), Data);

            Assert.Equal(Settings.FollowWindows, settings.Language);
            Assert.Empty(settings.MmdFolders);
            Assert.Equal(new[] { @"E:\MMD", @"E:\Other" }, settings.AssetFolders);   // same folder once; blanks gone
            Assert.Single(settings.Rules);
            Assert.Equal(RuleSource.Remembered, settings.Rules[0].ToRule().LearnedFrom); // unknown source: a safe one
            Assert.Equal(0, settings.CodePage);
            Assert.Equal(new[] { Questions.Undo }, settings.QuestionsNotAsked);        // once; unknown questions gone
            Assert.Empty(settings.Window);                                             // too small to be a window
        }

        // ---- Folders -------------------------------------------------------------------

        [Fact]
        public void The_same_folder_is_only_listed_once()
        {
            var folders = new List<string>();

            Assert.True(Settings.AddFolder(folders, @"E:\MMD\Effects"));
            Assert.False(Settings.AddFolder(folders, @"e:\mmd\effects\"));
            Assert.False(Settings.AddFolder(folders, "E:/MMD/Effects"));
            Assert.False(Settings.AddFolder(folders, "   "));
            Assert.False(Settings.AddFolder(folders, null));
            Assert.True(Settings.AddFolder(folders, @"E:\"));

            Assert.Equal(new[] { @"E:\MMD\Effects", @"E:\" }, folders);
        }

        // ---- Questions before an action -------------------------------------------------

        [Fact]
        public void Dont_ask_again_switches_one_question_off_and_Settings_can_switch_it_back_on()
        {
            var settings = new Settings();

            settings.SetAsk(Questions.RemoveProject, false);
            settings.SetAsk(Questions.RemoveProject, false); // ticking twice changes nothing

            Assert.False(settings.ShouldAsk(Questions.RemoveProject));
            Assert.True(settings.ShouldAsk(Questions.Apply));
            Assert.True(settings.ShouldAsk(Questions.Undo));
            Assert.Single(settings.QuestionsNotAsked);

            settings.SetAsk(Questions.RemoveProject, true);
            Assert.True(settings.ShouldAsk(Questions.RemoveProject));
            Assert.Empty(settings.QuestionsNotAsked);
        }

        // ---- Remembered rules ----------------------------------------------------------

        [Fact]
        public void Only_rules_marked_Remember_are_kept_for_next_time()
        {
            var settings = new Settings();
            var kept = new MappingRule(@"C:\Old", @"E:\MMD", false, RuleSource.You) { Remember = true, On = false };
            var notKept = new MappingRule(@"C:\Temp", @"E:\Inbox", false, RuleSource.Search) { Remember = false };
            var oneFile = new MappingRule(@"C:\Old\stage.x", @"E:\MMD\Stages\stage_v2.x", true, RuleSource.You) { Remember = true };

            settings.RememberRules(new[] { kept, notKept, oneFile });
            List<MappingRule> back = settings.RememberedRules();

            Assert.Equal(2, back.Count);
            Assert.True(back[0].SameAs(kept));
            Assert.False(back[0].On);                                   // a rule switched off stays switched off
            Assert.True(back[1].SameAs(oneFile));
            Assert.True(back[1].SingleFile);
            Assert.All(back, rule => Assert.Equal(RuleSource.You, rule.LearnedFrom)); // where it came from still counts
            Assert.All(back, rule => Assert.True(rule.FromBefore));
            Assert.All(back, rule => Assert.True(rule.Remember));
        }

        [Fact]
        public void Unticking_Remember_on_every_rule_forgets_them_all()
        {
            var settings = new Settings();
            settings.RememberRules(new[] { new MappingRule(@"C:\Old", @"E:\MMD", false, RuleSource.You) { Remember = true } });
            settings.RememberRules(new[] { new MappingRule(@"C:\Old", @"E:\MMD", false, RuleSource.You) { Remember = false } });

            Assert.Empty(settings.RememberedRules());
        }

        // ---- How MMD reads text --------------------------------------------------------

        [Fact]
        public void Automatic_uses_what_Windows_is_set_to_and_a_choice_in_Settings_wins()
        {
            var settings = new Settings();
            Assert.Equal(Encoding.Default.CodePage, settings.TextEncoding().CodePage);

            settings.CodePage = 950;
            Assert.Equal(950, settings.TextEncoding().CodePage);

            settings.CodePage = 932;
            Assert.Equal(932, settings.TextEncoding().CodePage);
        }

        [Theory]
        [InlineData(99999)]     // no such setting
        [InlineData(4)]
        [InlineData(1200)]      // UTF-16: every letter takes two bytes; writing it into a project would damage it
        [InlineData(12000)]     // UTF-32
        [InlineData(65000)]     // UTF-7
        [InlineData(37)]        // a mainframe setting where even "A" is stored differently
        public void A_text_setting_MMD_could_not_be_using_falls_back_to_automatic(int codePage)
        {
            var settings = new Settings { CodePage = codePage };
            Assert.Equal(Encoding.Default.CodePage, settings.TextEncoding().CodePage);
            Assert.Null(Settings.UsableEncoding(codePage));

            // ...and it does not survive in the settings file either.
            var disk = new FakeFileOps();
            settings.Save(disk, Data);
            Assert.Equal(0, Settings.Load(disk, Data).CodePage);
        }

        [Theory]
        [InlineData(932)]       // Japanese
        [InlineData(936)]       // Simplified Chinese
        [InlineData(950)]       // Traditional Chinese
        [InlineData(949)]       // Korean
        [InlineData(1252)]      // Western European
        [InlineData(65001)]     // UTF-8, which Windows can be set to use for older programs
        public void The_text_settings_offered_in_Settings_can_all_be_used(int codePage)
        {
            Assert.Equal(codePage, Settings.UsableEncoding(codePage).CodePage);
            Assert.Equal(codePage, new Settings { CodePage = codePage }.TextEncoding().CodePage);
        }

        // ---- Where the program keeps its own files --------------------------------------

        [Fact]
        public void The_programs_own_folder_is_under_AppData_and_can_be_pointed_elsewhere_for_trying_out()
        {
            string before = Environment.GetEnvironmentVariable("MMDPATHUPDATER_DATA");
            try
            {
                Environment.SetEnvironmentVariable("MMDPATHUPDATER_DATA", null);
                Assert.EndsWith(@"\MmdPathUpdater", Settings.DataFolder);
                Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Settings.DataFolder);

                Environment.SetEnvironmentVariable("MMDPATHUPDATER_DATA", @"C:\Somewhere\Else");
                Assert.Equal(@"C:\Somewhere\Else", Settings.DataFolder);
            }
            finally
            {
                Environment.SetEnvironmentVariable("MMDPATHUPDATER_DATA", before);
            }
        }

        [Fact]
        public void A_saved_rule_with_a_side_missing_is_not_a_rule()
        {
            Assert.Null(new SavedRule { OldFolder = @"C:\Old" }.ToRule());
            Assert.Null(new SavedRule { NewFolder = @"E:\MMD" }.ToRule());
            Assert.Null(new SavedRule { OldFolder = " ", NewFolder = " " }.ToRule());
            Assert.NotNull(new SavedRule { OldFolder = @"C:\Old", NewFolder = @"E:\MMD" }.ToRule());
        }
    }
}
