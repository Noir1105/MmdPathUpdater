using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// The other three screens (Folder rules, Settings, Help) and what the main window
    /// does at start after an interruption, driven the way a user drives them. The
    /// story is again the one in <see cref="DanceStory"/>.
    /// </summary>
    public class ScreensTests : IDisposable
    {
        private const string OldClut = @"D:\Effects\ikClut\ikClut.x";
        private const string OldMiku = @"D:\Models\Miku\miku.pmx";
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";
        private const string MmdFolder = @"C:\MMD\MikuMikuDance_v932x64";
        private const string Backup = @"C:\MMD\Projects\_MmdPathUpdater_backup";

        public void Dispose()
        {
            Strings.Use(Strings.English);
            Ui.UseScale(0);
        }

        private static void InWindow(FakeFileOps disk, Action<MainForm, FakePrompts, Workspace> test,
                                     FakeEnvironment pc = null, Action<Settings> setUp = null, Action<FakePrompts> answers = null)
            => MainWindowTests.InWindow(disk, test, pc, setUp, answers);

        private static void AddDance(MainForm form, FakePrompts prompts) => MainWindowTests.AddDance(form, prompts);

        private static void Locate(MainForm form, FakePrompts prompts, string oldLocation, string whereItIsNow)
        {
            form.ShowScreen(form.Fix);
            MainWindowTests.Locate(form, prompts, oldLocation, whereItIsNow);
        }

        /// <summary>What one line of a list shows, column by column.</summary>
        private static string[] Row(DataGridView grid, int row)
            => Enumerable.Range(0, grid.ColumnCount).Select(column => Windows.Cell(grid, row, column)).ToArray();

        /// <summary>Types a rule into the rule dialog and presses the button that opens it.</summary>
        private static void TypeRule(MainForm form, FakePrompts prompts, Button button, string oldFolder, string newFolder)
        {
            form.ShowScreen(form.Rules);
            prompts.Rules.Enqueue(oldFolder == null ? null : new[] { oldFolder, newFolder });
            Windows.Press(button);
            Windows.Settle(form);
        }

        private static void Toggle(MainForm form, int row, int column)
        {
            form.Rules.Toggle(row, column);
            Windows.Settle(form);
        }

        /// <summary>No heading of a list is cut short, and every button has room for its picture and its words.</summary>
        private static void EverythingFits(DataGridView grid, params ButtonBase[] buttons)
        {
            if (grid != null)
            {
                foreach (DataGridViewColumn column in grid.Columns)
                {
                    int needed = TextRenderer.MeasureText(column.HeaderText, grid.Font).Width;
                    Assert.True(column.Width >= needed, "\"" + column.HeaderText + "\" needs " + needed + " but has " + column.Width);
                }
            }

            foreach (ButtonBase button in buttons)
            {
                int needed = TextRenderer.MeasureText(button.Text, button.Font).Width + (button.Image == null ? 0 : button.Image.Width);
                Assert.True(button.Width >= needed, "\"" + button.Text + "\" needs " + needed + " but has " + button.Width);
            }
        }

        private static ButtonBase[] RuleButtons(MainForm form)
            => new ButtonBase[] { form.Rules.Add, form.Rules.Edit, form.Rules.Delete, form.Rules.TryAll };

        private static ButtonBase[] SettingsButtons(MainForm form)
        {
            SettingsTab s = form.Settings;
            return new ButtonBase[] { s.FindMmd, s.AddMmd, s.RemoveMmd, s.AddAsset, s.RemoveAsset, s.Undo, s.OpenBackups, s.CleanUp, s.ChooseCredits, s.UpdateCredits };
        }

        // ---- The four screens ------------------------------------------------------------

        [Fact]
        public void The_window_has_four_screens_named_as_in_the_design()
        {
            InWindow(new FakeFileOps(), (form, prompts, workspace) =>
            {
                Assert.Equal(new[] { "Fix paths", "Folder rules", "Settings", "Help" },
                    form.Tabs.TabPages.Cast<TabPage>().Select(p => p.Text));
                Assert.Same(form.Fix, form.Tabs.SelectedTab.Controls[0]);     // the main screen is the one in front

                form.ShowScreen(form.Help);
                Assert.Same(form.Help, form.Tabs.SelectedTab.Controls[0]);
                form.Drop(new[] { @"C:\Nothing\here" });                      // something dropped belongs on the main screen
                Windows.Settle(form);
                Assert.Same(form.Fix, form.Tabs.SelectedTab.Controls[0]);
            });
        }

        // ---- Folder rules ----------------------------------------------------------------

        [Fact]
        public void The_rules_learned_on_the_way_are_listed_with_where_they_came_from()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Rules);
                RulesTab rules = form.Rules;
                Assert.Equal(0, rules.Grid.RowCount);
                Assert.StartsWith("A folder rule says:", rules.Intro.Text);
                Assert.True(rules.Add.Enabled);
                Assert.False(rules.Edit.Enabled || rules.Delete.Enabled || rules.TryAll.Enabled);
                Windows.Shot(form, "40-rules-empty");

                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                Locate(form, prompts, OldMiku, NewMiku);
                form.ShowScreen(form.Rules);

                Assert.Equal(2, rules.Grid.RowCount);
                Assert.Equal(new[] { "True", @"D:\", @"E:\MMD", "Your pick", "5", "True" }, Row(rules.Grid, 0));
                Assert.Equal(new[] { "True", @"D:\Models", @"E:\MMD\Characters", "Your pick", "0", "True" }, Row(rules.Grid, 1));
                Assert.Equal(new[] { "On", "Old folder", "New folder", "Learned from", "Fixed", "Remember" },
                    rules.Grid.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText));

                DataGridViewColumn target = rules.Grid.Columns[RulesTab.ColNew];
                DataGridViewAutoSizeColumnMode usual = target.AutoSizeMode;
                Assert.Equal("", rules.TipAt(1, RulesTab.ColNew));                    // it can all be read in the list
                target.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                target.MinimumWidth = 10;
                target.Width = 40;
                Assert.Equal(@"E:\MMD\Characters", rules.TipAt(1, RulesTab.ColNew));  // cut short: the tooltip has the whole folder
                target.AutoSizeMode = usual;

                Assert.True(rules.Edit.Enabled && rules.Delete.Enabled);
                Assert.False(rules.TryAll.Enabled);                           // nothing is missing any more
                EverythingFits(rules.Grid, RuleButtons(form));
                Windows.Shot(form, "41-rules");
            });
        }

        [Fact]
        public void Every_heading_and_button_of_the_rules_screen_has_words_and_no_tooltip_repeats_them()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Rules);
                foreach (DataGridViewColumn column in form.Rules.Grid.Columns)
                {
                    Assert.False(string.IsNullOrWhiteSpace(column.HeaderText), "A column has no heading.");
                    Assert.NotEqual(column.HeaderText, column.ToolTipText);
                }

                foreach (ButtonBase button in RuleButtons(form))
                {
                    Assert.False(string.IsNullOrWhiteSpace(button.Text), "A button has no words on it.");
                    Assert.NotEqual(button.Text, form.Rules.TipOf(button));
                }

                // The explanation wraps inside the screen instead of running off its edge.
                Assert.True(form.Rules.Intro.Right <= form.Rules.ClientSize.Width, "The explanation is cut off.");
            });
        }

        [Fact]
        public void A_rule_typed_by_hand_is_tried_at_once_and_the_dialog_offers_the_folders_of_missing_files()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                TypeRule(form, prompts, form.Rules.Add, @"  D:\Effects\ ", @"E:\MMD\Effects");

                Assert.Equal("Add a folder rule", prompts.RuleTitle);
                Assert.Equal("", prompts.RuleOldShown);
                Assert.Equal(                                                 // nothing to type: every folder a missing file is in
                    new[]
                    {
                        @"D:\", @"D:\Effects", @"D:\Effects\Diffusion7", @"D:\Effects\ikClut", @"D:\Effects\Shader",
                        @"D:\Effects\SvSSAO", @"D:\Models", @"D:\Models\Miku", @"D:\Music"
                    },
                    prompts.RuleFoldersOffered);

                Assert.Equal(new[] { "True", @"D:\Effects", @"E:\MMD\Effects", "Typed by you", "5", "True" }, Row(form.Rules.Grid, 0));
                Assert.Equal("8 files used   |   7 were missing   |   5 fixed   |   2 still missing", form.Fix.Summary.Text);
                Assert.Equal("5 more files fixed by folder rules.", form.Status.Text);
                Assert.Same(workspace.Session.Rules[0], form.Rules.SelectedRule);  // the newcomer is the one selected
                Assert.True(form.Rules.TryAll.Enabled);

                // Changing one's mind in the dialog changes nothing.
                TypeRule(form, prompts, form.Rules.Add, null, null);
                Assert.Equal(1, form.Rules.Grid.RowCount);

                // A rule that says what another already says is refused, in words.
                TypeRule(form, prompts, form.Rules.Add, @"d:\effects", @"E:\MMD\Effects\");
                Assert.Equal(1, form.Rules.Grid.RowCount);
                Assert.Equal("This rule already exists.", prompts.Told.Single());
            });
        }

        [Fact]
        public void A_rule_can_be_switched_off_and_on_again_and_kept_for_next_time()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                TypeRule(form, prompts, form.Rules.Add, @"D:\Effects", @"E:\MMD\Effects");
                MappingRule rule = workspace.Session.Rules.Single();

                Toggle(form, 0, RulesTab.ColOn);
                Assert.False(rule.On);
                Assert.Equal("False", Windows.Cell(form.Rules.Grid, 0, RulesTab.ColOn));
                Assert.False(form.Rules.TryAll.Enabled);                      // no rule is in use
                Windows.Shot(form, "42-rule-off");

                // Switched off, the rule leaves a file alone; switched on again, it is tried at once.
                form.ShowScreen(form.Fix);
                Assert.True(form.Fix.SelectFile(OldClut));
                Windows.Press(form.Fix.ClearFix);
                Windows.Settle(form);
                Assert.Equal(RowStatus.Missing, workspace.Session.RowFor(OldClut).Status);

                form.ShowScreen(form.Rules);
                Toggle(form, 0, RulesTab.ColOn);
                Assert.True(rule.On);
                Assert.Equal(RowStatus.Fixed, workspace.Session.RowFor(OldClut).Status);
                Assert.Equal("1 more file fixed by folder rules.", form.Status.Text);

                // "Remember" is ticked from the start, and a change of it is saved at once.
                Assert.Equal("True", Windows.Cell(form.Rules.Grid, 0, RulesTab.ColRemember));
                Toggle(form, 0, RulesTab.ColRemember);
                Assert.Empty(Settings.Load(disk, Start.Data).Rules);
                Toggle(form, 0, RulesTab.ColRemember);
                Assert.Equal("True", Windows.Cell(form.Rules.Grid, 0, RulesTab.ColRemember));
                Assert.Equal(@"D:\Effects", Settings.Load(disk, Start.Data).Rules.Single().OldFolder);
            });

            // Another day: the rule is there before any project is added.
            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Rules);
                Assert.Equal(new[] { "True", @"D:\Effects", @"E:\MMD\Effects", "Typed by you", "0", "True" }, Row(form.Rules.Grid, 0));

                Toggle(form, 0, RulesTab.ColRemember);                        // and can be let go of again
                Assert.Empty(Settings.Load(disk, Start.Data).Rules);
            });
        }

        [Fact]
        public void A_rule_can_be_edited_and_deleted_and_deleting_asks_first()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                TypeRule(form, prompts, form.Rules.Add, @"D:\Effects", @"E:\MMD\Effects");

                // Edit: the dialog opens with the rule's folders; the rule keeps its place and what it fixed.
                TypeRule(form, prompts, form.Rules.Edit, @"D:\", @"E:\MMD");
                Assert.Equal("Edit folder rule", prompts.RuleTitle);
                Assert.Equal(@"D:\Effects", prompts.RuleOldShown);
                Assert.Equal(@"E:\MMD\Effects", prompts.RuleNewShown);
                Assert.Equal(new[] { "True", @"D:\", @"E:\MMD", "Typed by you", "6", "True" }, Row(form.Rules.Grid, 0));
                Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", form.Fix.Summary.Text);

                // Delete: asked first, with the rule spelled out. "Cancel" keeps it.
                prompts.Confirms.Enqueue(false);
                Windows.Press(form.Rules.Delete);
                Assert.Equal("Delete this rule?", prompts.ConfirmTitles.Single());
                Assert.Contains(@"D:\", prompts.ConfirmTexts.Single());
                Assert.Contains(@"E:\MMD", prompts.ConfirmTexts.Single());
                Assert.Contains("Files already fixed stay fixed.", prompts.ConfirmTexts.Single());
                Assert.Equal(1, form.Rules.Grid.RowCount);

                prompts.Confirms.Enqueue(true);
                prompts.TickDontAskAgain = true;
                Windows.Press(form.Rules.Delete);
                Windows.Settle(form);
                Assert.Equal(0, form.Rules.Grid.RowCount);
                Assert.Empty(workspace.Session.Rules);
                Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", form.Fix.Summary.Text);
                Assert.False(form.Rules.Edit.Enabled || form.Rules.Delete.Enabled);

                // "Don't ask again" was ticked: the next rule goes without a question...
                TypeRule(form, prompts, form.Rules.Add, @"D:\Models", @"E:\MMD\Models");
                Windows.Press(form.Rules.Delete);
                Windows.Settle(form);
                Assert.Equal(0, form.Rules.Grid.RowCount);
                Assert.Equal(2, prompts.ConfirmTitles.Count);

                // ...until Settings switches the question back on.
                form.ShowScreen(form.Settings);
                Assert.False(form.Settings.Questions[Questions.DeleteRule].Checked);
                Windows.Press(form.Settings.Questions[Questions.DeleteRule]);
                Assert.True(workspace.Settings.ShouldAsk(Questions.DeleteRule));

                TypeRule(form, prompts, form.Rules.Add, @"D:\Models", @"E:\MMD\Models");
                prompts.Confirms.Enqueue(true);
                Windows.Press(form.Rules.Delete);
                Assert.Equal(3, prompts.ConfirmTitles.Count);
            });
        }

        [Fact]
        public void Trying_all_rules_again_says_what_came_of_it()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                TypeRule(form, prompts, form.Rules.Add, @"D:\Models", @"E:\MMD\Models");     // nothing is there yet
                Assert.Equal("0", Windows.Cell(form.Rules.Grid, 0, RulesTab.ColFixed));

                disk.AddFiles(@"E:\MMD\Models\Miku\miku.pmx");                               // the user copies the model over
                Windows.Press(form.Rules.TryAll);
                Windows.Settle(form);
                Assert.Equal("1 more file fixed.", form.Status.Text);
                Assert.Equal("1", Windows.Cell(form.Rules.Grid, 0, RulesTab.ColFixed));
                Assert.Equal(RowStatus.Fixed, workspace.Session.RowFor(OldMiku).Status);

                Windows.Press(form.Rules.TryAll);
                Windows.Settle(form);
                Assert.Equal("No more files could be fixed.", form.Status.Text);
            });
        }

        [Fact]
        public void The_rule_list_can_be_worked_from_the_keyboard()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                TypeRule(form, prompts, form.Rules.Add, @"D:\Effects", @"E:\MMD\Effects");
                MappingRule rule = workspace.Session.Rules.Single();

                form.Rules.GridKey(form.Rules.Grid, new KeyEventArgs(Keys.Space));           // the blank key ticks "On"
                Windows.Settle(form);
                Assert.False(rule.On);

                prompts.Rules.Enqueue(null);
                form.Rules.GridKey(form.Rules.Grid, new KeyEventArgs(Keys.Enter));           // Enter opens the rule
                Assert.Equal("Edit folder rule", prompts.RuleTitle);

                prompts.Confirms.Enqueue(true);
                form.Rules.GridKey(form.Rules.Grid, new KeyEventArgs(Keys.Delete));          // Delete deletes, after asking
                Windows.Settle(form);
                Assert.Empty(workspace.Session.Rules);
                Assert.Single(prompts.ConfirmTitles);
            });
        }

        // ---- Settings --------------------------------------------------------------------

        private const string Backups = @"C:\MMD\Projects\_MmdPathUpdater_backup";

        private static FakeFileOps DiskWithBackups()
        {
            FakeFileOps disk = DanceStory.Disk();
            foreach (string day in new[] { "01", "02", "03" })
                disk.AddFile(Backups + @"\2026-12-" + day + @" 10.00.00\dance.pmm", new byte[7 * 1048576]);
            return disk;
        }

        [Fact]
        public void With_several_backup_folders_the_user_picks_one_from_a_menu()
        {
            // A whole folder of projects was added; two of the folders in it have backups.
            FakeFileOps disk = DiskWithBackups();
            byte[] project = disk.Get(DanceStory.Pmm);
            disk.AddFile(@"C:\MMD\Projects\Live\live.pmm", project);
            disk.AddFile(@"C:\MMD\Projects\Live\_MmdPathUpdater_backup\2026-12-01 10.00.00\live.pmm", project);
            disk.AddFile(@"C:\MMD\Projects\New\new.pmm", project);
            InWindow(disk, (form, prompts, workspace) =>
            {
                workspace.Add(new[] { @"C:\MMD\Projects" });
                form.ShowScreen(form.Settings);

                prompts.MenuChoices.Enqueue(-1);                         // closed again without choosing
                Windows.Press(form.Settings.OpenBackups);
                Windows.Settle(form);
                Assert.Equal(new[] { @"C:\MMD\Projects", @"C:\MMD\Projects\Live" }, prompts.Menu);
                Assert.Empty(prompts.OpenedFolders);

                prompts.MenuChoices.Enqueue(1);
                Windows.Press(form.Settings.OpenBackups);
                Windows.Settle(form);
                Assert.Equal(new[] { @"C:\MMD\Projects\Live\_MmdPathUpdater_backup" }, prompts.OpenedFolders);
                Assert.Empty(prompts.Told);
            });
        }

        [Fact]
        public void The_menu_of_folders_tells_which_line_was_chosen()
        {
            Windows.Run(() =>
            {
                int chosen = -1;
                using (ContextMenuStrip menu = WindowsPrompts.MenuOf(new[] { @"C:\MMD\Projects", @"C:\MMD\Rock & Roll" }, i => chosen = i))
                {
                    Assert.Equal(2, menu.Items.Count);
                    Assert.Equal(@"C:\MMD\Rock && Roll", menu.Items[1].Text);     // shown as one &
                    menu.Items[1].PerformClick();
                    Assert.Equal(1, chosen);

                    menu.PerformLayout();
                    using (var picture = new System.Drawing.Bitmap(menu.PreferredSize.Width, menu.PreferredSize.Height))
                    {
                        menu.Size = menu.PreferredSize;
                        menu.DrawToBitmap(picture, new System.Drawing.Rectangle(System.Drawing.Point.Empty, picture.Size));
                        string shots = System.Environment.GetEnvironmentVariable("MMDPATHUPDATER_SHOTS");
                        if (!string.IsNullOrEmpty(shots)) picture.Save(System.IO.Path.Combine(shots, "62-backup-menu.png"));
                    }
                }
            });
        }

        [Fact]
        public void Old_backups_are_deleted_only_after_the_user_has_chosen_which()
        {
            FakeFileOps disk = DiskWithBackups();
            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                Windows.Press(form.Settings.CleanUp);                    // nothing in the list yet
                Windows.Settle(form);
                Assert.Contains("Add your projects", prompts.Told.Last());

                MainWindowTests.AddDance(form, prompts);
                form.ShowScreen(form.Settings);
                prompts.CleanupAnswers.Enqueue(null);                    // Cancel
                Windows.Press(form.Settings.CleanUp);
                Windows.Settle(form);
                Assert.Empty(disk.Bin);

                prompts.CleanupAnswers.Enqueue(CleanupMode.OlderOnly);
                Windows.Press(form.Settings.CleanUp);
                Windows.Settle(form);
                Assert.Equal(2, disk.Bin.Count);
                Assert.Equal("Deleted 2 old backups (14 MB).", form.Status.Text);

                prompts.CleanupAnswers.Enqueue(CleanupMode.AllButLastUpdate);
                Windows.Press(form.Settings.CleanUp);
                Windows.Settle(form);
                Assert.False(disk.FolderExists(Backups));

                Windows.Press(form.Settings.CleanUp);
                Windows.Settle(form);
                Assert.Contains("Nothing to clean up", prompts.Told.Last());
            });
        }

        [Theory]
        [InlineData(Strings.English, "en")]
        [InlineData(Strings.TraditionalChinese, "zh-TW")]
        [InlineData(Strings.Japanese, "ja")]
        public void The_cleanup_question_says_what_each_choice_deletes(string language, string name)
        {
            Strings.Use(language);
            BackupCleanup plan = BackupCleanup.Make(DiskWithBackups(), new[] { DanceStory.Pmm }, new string[0]);
            Windows.Run(() =>
            {
                using (var dialog = new CleanupDialog(plan))
                {
                    Windows.Show(dialog);
                    Assert.Equal(CleanupMode.OlderOnly, dialog.Mode);        // the careful way, unless the user says otherwise
                    Assert.Same(dialog.Stop, dialog.ActiveControl);          // Enter by accident deletes nothing
                    if (language == Strings.English)
                    {
                        Assert.Equal("Deletes 2 files (14 MB). The newest backup of each project stays.", dialog.OlderNote.Text);
                        Assert.Equal("Deletes 3 files (21 MB). You can still undo the last update.", dialog.AllNote.Text);
                    }

                    Windows.Shot(dialog, "61-cleanup-" + name);
                    Windows.Press(dialog.All);
                    Assert.Equal(CleanupMode.AllButLastUpdate, dialog.Mode);
                }
            });
        }

        [Fact]
        public void Choosing_the_settings_tab_arranges_the_screen_only_once()
        {
            // Windows shows the boxes on this screen one by one. When each of them had everything
            // arranged again, choosing the tab took a fifth of a second.
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                Windows.Wait(() => form.Settings.Language.IsHandleCreated);   // made ready before anybody asks for it

                int arranged = 0;
                Control table = form.Settings.Language.Parent;
                table.Layout += (s, e) => arranged++;
                form.ShowScreen(form.Settings);
                Assert.True(form.Settings.Language.Visible);
                Assert.InRange(arranged, 1, 4);

                arranged = 0;
                form.ShowScreen(form.Fix);
                form.ShowScreen(form.Settings);
                Assert.InRange(arranged, 0, 6);
            });
        }

        [Fact]
        public void Settings_show_what_is_in_effect_and_every_one_explains_itself()
        {
            InWindow(new FakeFileOps(), (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                SettingsTab s = form.Settings;

                string windows = Strings.NameOf(Strings.Resolve(Strings.FollowWindows));
                Assert.Equal(new[] { "Follow Windows (" + windows + ")", "English", "繁體中文", "日本語" },
                    s.Language.Items.Cast<object>().Select(i => i.ToString()));
                Assert.Equal("English", s.Language.Text);

                Assert.Equal(new[] { MmdFolder }, s.MmdFolders.Items.Cast<string>());
                Assert.Equal(new[] { @"E:\MMD\Effects", @"E:\MMD\Characters" }, s.AssetFolders.Items.Cast<string>());
                Assert.True(s.Restore.Checked);
                Assert.False(s.Sound.Checked);

                Assert.Equal(
                    new[]
                    {
                        "Applying fixes (shows a summary)", "Undoing the last update",
                        "Removing a project from the list", "Deleting a folder rule"
                    },
                    Questions.All.Select(q => s.Questions[q].Text));
                Assert.Equal(new[] { true, false, true, true }, Questions.All.Select(q => s.Questions[q].Checked));

                Assert.Equal("Automatic (" + SettingsTab.NameOf(Encoding.Default.CodePage) + ")", s.CodePage.Items[0].ToString());
                Assert.Equal("Japanese", s.CodePage.Text);
                Assert.Contains("Traditional Chinese", s.CodePage.Items.Cast<object>().Select(i => i.ToString()));

                // Nothing is selected in the lists yet, so there is nothing to remove.
                Assert.False(s.RemoveMmd.Enabled || s.RemoveAsset.Enabled);
                s.AssetFolders.SelectedIndex = 0;
                Assert.True(s.RemoveAsset.Enabled);

                foreach (Label label in s.Labels)
                    Assert.False(string.IsNullOrWhiteSpace(label.Text), "A piece of text on the Settings screen is empty.");
                Assert.Contains("_MmdPathUpdater_backup", string.Join(" ", s.Labels.Select(l => l.Text)));
                Assert.Contains("\"Remove old entries\" only removes replaced entries", s.Labels.Select(l => l.Text));

                // Only what the screen itself does not say gets a tooltip.
                foreach (Control control in new Control[] { s.MmdFolders, s.AssetFolders, s.CodePage, s.DatabaseMode, s.Updates, s.CleanUp, s.OpenBackups })
                    Assert.False(string.IsNullOrWhiteSpace(s.TipOf(control)), control.GetType().Name + " \"" + control.Text + "\" has no tooltip.");

                foreach (Control control in new Control[] { s.Language, s.Undo, s.Restore, s.Sound }.Concat(s.Questions.Values))
                    Assert.Equal("", s.TipOf(control));

                EverythingFits(null, SettingsButtons(form));
                Assert.Equal(s.AddMmd.Width, s.FindMmd.Width);                 // a tidy column of buttons
                Windows.Shot(form, "45-settings");
            }, setUp: settings =>
            {
                settings.MmdFolders.Add(MmdFolder);
                settings.AssetFolders.Add(@"E:\MMD\Effects");
                settings.AssetFolders.Add(@"E:\MMD\Characters");
                settings.PlaySound = false;
                settings.SetAsk(Questions.Undo, false);
            });
        }

        [Fact]
        public void Changing_the_language_rewords_every_screen_there_and_then()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                IReadOnlyDictionary<string, string> chinese = Strings.Table(Strings.TraditionalChinese);
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                form.ShowScreen(form.Settings);

                form.Settings.Language.SelectedIndex = 2;                     // 繁體中文
                Application.DoEvents();

                Assert.Equal(Strings.TraditionalChinese, Strings.Language);
                Assert.Equal(Strings.TraditionalChinese, Settings.Load(disk, Start.Data).Language);   // saved at once
                Assert.Equal(new[] { chinese["Tab.Fix"], chinese["Tab.Rules"], chinese["Tab.Settings"], chinese["Tab.Help"] },
                    form.Tabs.TabPages.Cast<TabPage>().Select(p => p.Text));
                Assert.Equal(chinese["Fix.Apply"], form.Fix.Apply.Text);
                Assert.Equal(chinese["Rules.Col.Old"], form.Rules.Grid.Columns[RulesTab.ColOld].HeaderText);
                Assert.Equal(chinese["RuleSource.You"], Windows.Cell(form.Rules.Grid, 0, RulesTab.ColFrom));
                Assert.Equal(chinese["Settings.Restore"], form.Settings.Restore.Text);
                Assert.Equal(chinese["Question.Apply"], form.Settings.Questions[Questions.Apply].Text);
                Assert.Equal(chinese["Help.QuickStart.Title"], form.Help.Topics.Items[0]);
                Assert.Equal(chinese["Fix.Log"], form.LogToggle.Text);

                // What was composed earlier follows too: the totals, the log, and the status line.
                Assert.Equal(Describe.Summary(workspace.Session), form.Fix.Summary.Text);
                Assert.Contains("找不到", form.Fix.Summary.Text);
                string started = Strings.Get("Log.Started", AppInfo.Name, AppInfo.Version);
                Assert.Contains(started, form.LogText.Text);
                Assert.DoesNotContain("started.", form.LogText.Text);
                Assert.Equal(workspace.Log.Entries().Count, form.LogText.Lines.Count(l => l.Length > 0));   // each once
                Assert.Equal(workspace.Log.Entries().Last().Text, form.Status.Text);
                Assert.Equal(2, form.Settings.Language.SelectedIndex);         // the list still shows the choice made
                Assert.StartsWith(chinese["Settings.CodePage.Auto"].Substring(0, 2), form.Settings.CodePage.Items[0].ToString());

                EverythingFits(null, SettingsButtons(form));
                Windows.Shot(form, "46-settings-chinese");
                form.ShowScreen(form.Rules);
                EverythingFits(form.Rules.Grid, RuleButtons(form));
                Windows.Shot(form, "43-rules-chinese");

                // And back: "Follow Windows" is a choice like any other.
                form.ShowScreen(form.Settings);
                form.Settings.Language.SelectedIndex = 1;
                Application.DoEvents();
                Assert.Equal("Settings", form.Tabs.SelectedTab.Text);
                Assert.Equal("Apply fixes", form.Fix.Apply.Text);
                Assert.Contains("still missing", form.Fix.Summary.Text);
                Assert.Equal(workspace.Log.Entries().Last().Text, form.Status.Text);
                Assert.Contains("started.", form.LogText.Text);

                form.Settings.Language.SelectedIndex = 0;
                Application.DoEvents();
                Assert.Equal(Settings.FollowWindows, workspace.Settings.Language);
                Assert.Equal(Strings.Resolve(Strings.FollowWindows), Strings.Language);

                // None of this touched the work in progress.
                Assert.Equal(6, workspace.Session.Count(RowStatus.Fixed));
            });
        }

        [Fact]
        public void MMD_can_be_found_automatically_added_by_hand_and_removed()
        {
            FakeFileOps disk = new FakeFileOps()
                .AddFile(MmdFolder + @"\MikuMikuDance.exe")
                .AddFile(@"C:\Tools\MMD_English\MikuMikuDance.exe")
                .AddFile(@"C:\Elsewhere\readme.txt");
            var pc = new FakeEnvironment();

            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                SettingsTab s = form.Settings;
                Assert.Empty(s.MmdFolders.Items);

                // Nothing on this PC gives MMD away: the program says how to tell it.
                Windows.Press(s.FindMmd);
                Windows.Settle(form);
                Assert.StartsWith("MMD wasn't found.", prompts.Told.Single());

                // Windows knows which program opens .pmm files.
                pc.OpenCommands.Add("\"" + MmdFolder + "\\MikuMikuDance.exe\" \"%1\"");
                Windows.Press(s.FindMmd);
                Windows.Settle(form);
                Assert.Equal(new[] { MmdFolder }, s.MmdFolders.Items.Cast<string>());
                Assert.Equal("Found: " + MmdFolder, form.Status.Text);
                Assert.Equal(new[] { MmdFolder }, Settings.Load(disk, Start.Data).MmdFolders);

                Windows.Press(s.FindMmd);
                Windows.Settle(form);
                Assert.Equal("Nothing new was found.", form.Status.Text);
                Assert.Single(prompts.Told);

                // By hand: a folder without MMD in it is refused, in words.
                prompts.Folders.Enqueue(@"C:\Elsewhere");
                Windows.Press(s.AddMmd);
                Windows.Settle(form);
                Assert.Equal("Choose the folder with MikuMikuDance.exe", prompts.LastTitle);
                Assert.Equal("MikuMikuDance.exe isn't in that folder.", prompts.Told.Last());
                Assert.Single(s.MmdFolders.Items);

                prompts.Folders.Enqueue(@"C:\Tools\MMD_English");
                Windows.Press(s.AddMmd);
                Windows.Settle(form);
                Assert.Equal(new[] { MmdFolder, @"C:\Tools\MMD_English" }, s.MmdFolders.Items.Cast<string>());
                Assert.Equal(@"C:\Tools\MMD_English", s.MmdFolders.SelectedItem);   // the newcomer is selected...

                Windows.Press(s.RemoveMmd);                                         // ...so it can be taken off again at once
                Windows.Settle(form);
                Assert.Equal(new[] { MmdFolder }, s.MmdFolders.Items.Cast<string>());
                Assert.Equal(new[] { MmdFolder }, Settings.Load(disk, Start.Data).MmdFolders);
                Assert.False(s.RemoveMmd.Enabled);

                prompts.Folders.Enqueue(null);                                      // the folder dialog is closed without choosing
                Windows.Press(s.AddMmd);
                Windows.Settle(form);
                Assert.Single(s.MmdFolders.Items);
            }, pc);
        }

        [Fact]
        public void Asset_folders_can_be_added_and_removed_and_are_then_searched()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                SettingsTab s = form.Settings;

                prompts.Folders.Enqueue(@"E:\MMD");
                Windows.Press(s.AddAsset);
                Assert.Equal("Choose a folder where you keep assets (models, accessories, effects, sounds, videos, pictures)", prompts.LastTitle);
                Assert.Equal(new[] { @"E:\MMD" }, s.AssetFolders.Items.Cast<string>());
                Assert.Equal(new[] { @"E:\MMD" }, Settings.Load(disk, Start.Data).AssetFolders);

                prompts.Folders.Enqueue(@"e:\mmd\");                            // the same folder again is not listed twice
                Windows.Press(s.AddAsset);
                Assert.Single(s.AssetFolders.Items);

                // From now on a project's missing files are looked for there without being asked.
                AddDance(form, prompts);
                Assert.Equal("8 files used   |   7 were missing   |   7 fixed   |   0 still missing", form.Fix.Summary.Text);

                form.ShowScreen(form.Settings);
                Assert.True(s.RemoveAsset.Enabled);                             // the folder just added is still selected
                Windows.Press(s.RemoveAsset);
                Assert.Empty(s.AssetFolders.Items);
                Assert.Empty(Settings.Load(disk, Start.Data).AssetFolders);
                Assert.False(s.RemoveAsset.Enabled);
            });
        }

        [Fact]
        public void The_tick_boxes_take_effect_and_are_saved_the_moment_they_are_changed()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                SettingsTab s = form.Settings;

                Windows.Press(s.Restore);
                Windows.Press(s.Sound);
                Windows.Press(s.Questions[Questions.Apply]);

                Settings saved = Settings.Load(disk, Start.Data);
                Assert.False(saved.RestoreSession);
                Assert.False(saved.PlaySound);
                Assert.False(saved.ShouldAsk(Questions.Apply));
                Assert.True(saved.ShouldAsk(Questions.Undo));

                // Applying now goes ahead without the summary, and without the sound.
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                Windows.Press(form.Fix.Apply);
                Windows.Settle(form);
                Assert.Equal(0, prompts.ApplySummaries);
                Assert.Equal(0, prompts.Chimes);
                Assert.Single(prompts.Results);

                form.ShowScreen(form.Settings);
                Windows.Press(s.Questions[Questions.Apply]);
                Assert.True(Settings.Load(disk, Start.Data).ShouldAsk(Questions.Apply));
            });
        }

        [Fact]
        public void The_last_update_can_be_undone_and_its_backup_folder_opened_from_Settings()
        {
            FakeFileOps disk = DanceStory.Disk();
            byte[] before = disk.Get(DanceStory.Pmm);

            InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                SettingsTab s = form.Settings;

                // Before anything was loaded or saved, both buttons say why there is nothing to do.
                Windows.Press(s.Undo);
                Assert.Equal("Nothing to undo.", prompts.Told.Last());
                Windows.Press(s.OpenBackups);
                Windows.Settle(form);
                Assert.StartsWith("Add a project on the Fix paths tab first.", prompts.Told.Last());

                AddDance(form, prompts);
                form.ShowScreen(form.Settings);
                Windows.Press(s.OpenBackups);
                Windows.Settle(form);
                Assert.StartsWith("No backups yet.", prompts.Told.Last());
                Assert.Empty(prompts.OpenedFolders);

                Locate(form, prompts, OldClut, NewClut);
                Windows.Press(form.Fix.Apply);
                Windows.Settle(form);
                Assert.NotEqual(before, disk.Get(DanceStory.Pmm));

                form.ShowScreen(form.Settings);
                Windows.Press(s.OpenBackups);
                Windows.Settle(form);
                Assert.Equal(new[] { Backup }, prompts.OpenedFolders);

                // If Windows will not open it, the user is at least told where it is.
                prompts.CanOpen = false;
                Windows.Press(s.OpenBackups);
                Windows.Settle(form);
                Assert.Equal("This couldn't be opened. Please go there yourself:\n\n" + Backup, prompts.Told.Last());

                prompts.Confirms.Enqueue(true);
                Windows.Press(s.Undo);
                Windows.Settle(form);
                Assert.Equal("Undo the last update?", prompts.ConfirmTitles.Single());
                Assert.Equal(before, disk.Get(DanceStory.Pmm));
                Assert.Equal("The originals were restored.", form.Status.Text);
            });
        }

        [Fact]
        public void Changing_the_text_setting_reads_the_projects_again_and_keeps_the_work()
        {
            FakeFileOps disk = DanceStory.Disk();
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                form.ShowScreen(form.Settings);
                ComboBox pages = form.Settings.CodePage;
                Assert.Equal("Japanese", pages.Text);

                pages.SelectedIndex = pages.FindStringExact("Traditional Chinese");
                Windows.Settle(form);
                Assert.Equal(950, workspace.Settings.CodePage);
                Assert.Equal(950, Settings.Load(disk, Start.Data).CodePage);
                Assert.Equal(950, workspace.Session.Encoding.CodePage);
                Assert.Equal("Traditional Chinese", pages.Text);
                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);                 // the projects are still loaded...
                Assert.Equal(6, workspace.Session.Count(RowStatus.Fixed));      // ...and so are the fixes

                pages.SelectedIndex = 0;                                        // Automatic
                Windows.Settle(form);
                Assert.Equal(0, workspace.Settings.CodePage);
                Assert.Equal(0, pages.SelectedIndex);
            });
        }

        [Fact]
        public void Everything_has_room_in_Japanese_too()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                form.ShowScreen(form.Rules);
                EverythingFits(form.Rules.Grid, RuleButtons(form));
                Windows.Shot(form, "48-rules-ja");
                form.ShowScreen(form.Settings);
                EverythingFits(null, SettingsButtons(form));
                Windows.Shot(form, "48-settings-ja");
            }, setUp: s => s.Language = Strings.Japanese);
        }

        [Fact]
        public void An_empty_window_changes_its_language_completely()
        {
            // As reported: started in Chinese without a project, then switched to English.
            InWindow(new FakeFileOps(), (form, prompts, workspace) =>
            {
                Assert.Equal("請先加入專案檔。", form.Fix.Summary.Text);
                Assert.EndsWith("已啟動。", form.Status.Text);

                workspace.SetLanguage(Strings.English);
                Assert.Equal("Add a project to begin.", form.Fix.Summary.Text);
                Assert.Equal(AppInfo.Name + " " + AppInfo.Version + " started.", form.Status.Text);

                workspace.SetLanguage(Strings.Japanese);
                Assert.Equal("プロジェクトを追加してください。", form.Fix.Summary.Text);
                Assert.EndsWith("を起動しました。", form.Status.Text);

                // A short message that is not in the log follows as well.
                form.Shell.Say("Settings.Undo.Done");
                workspace.SetLanguage(Strings.English);
                Assert.Equal("The originals were restored.", form.Status.Text);
            }, setUp: s => s.Language = Strings.TraditionalChinese);
        }

        [Fact]
        public void A_new_version_is_looked_for_at_the_start_only_when_that_is_turned_on()
        {
            var disk = new FakeFileOps();
            InWindow(disk, (form, prompts, workspace) =>
            {
                int asked = 0;
                form.Help.Fetch = address =>
                {
                    System.Threading.Interlocked.Increment(ref asked);
                    return "{ \"tag_name\": \"v99.1.0\" }";
                };

                // Offered, but off to begin with.
                Assert.False(workspace.Settings.CheckForUpdates);
                form.ShowScreen(form.Settings);
                Assert.True(form.Settings.Updates.Visible);
                Assert.False(form.Settings.Updates.Checked);
                form.Help.ReleaseAddress = "https://example.com/project/latest";
                form.Help.LookForUpdateQuietly();
                Windows.Settle(form);
                Assert.Equal(0, asked);

                form.Settings.Updates.Checked = true;
                Windows.Settle(form);
                Assert.True(Settings.Load(disk, Start.Data).CheckForUpdates);       // saved at once
                EverythingFits(null, SettingsButtons(form));

                // News is said on the status line. No dialog.
                form.Help.LookForUpdateQuietly();
                Windows.Wait(() => form.Status.Text.Contains("99.1.0"));
                Assert.Equal("Version 99.1.0 is available. You can get it from About, on the Help tab.", form.Status.Text);
                Assert.Equal(1, asked);
                Windows.Shot(form, "47-settings-updates");

                // No connection is not news.
                int said = workspace.Log.Entries().Count;
                form.Help.Fetch = address =>
                {
                    System.Threading.Interlocked.Increment(ref asked);
                    throw new System.Net.WebException("no connection");
                };
                form.Help.LookForUpdateQuietly();
                Windows.Wait(() => asked == 2);
                Windows.Settle(form);
                Assert.Equal(said, workspace.Log.Entries().Count);
                Assert.Empty(prompts.Told);
                Assert.Empty(prompts.Questions);
            });
        }

        // ---- Help ------------------------------------------------------------------------

        [Theory]
        [InlineData(Strings.English)]
        [InlineData(Strings.TraditionalChinese)]
        [InlineData(Strings.Japanese)]
        public void Help_lists_every_topic_and_shows_each_in_the_language_in_use(string language)
        {
            InWindow(new FakeFileOps(), (form, prompts, workspace) =>
            {
                IReadOnlyDictionary<string, string> table = Strings.Table(language);
                string tag = language == Strings.English ? "" : "-" + language;
                form.ShowScreen(form.Help);
                HelpTab help = form.Help;

                Assert.Equal(Strings.HelpTopics.Select(t => table["Help." + t + ".Title"]), help.Topics.Items.Cast<string>());
                Assert.Equal(0, help.Topics.SelectedIndex);                     // Quick start is what a newcomer sees
                Assert.Equal("QuickStart", help.Topic);

                for (int i = 0; i < Strings.HelpTopics.Length; i++)
                {
                    string topic = Strings.HelpTopics[i];
                    help.Topics.SelectedIndex = i;
                    Application.DoEvents();
                    Assert.Equal(topic, help.Topic);

                    string page = help.PageText;
                    Assert.StartsWith(table["Help." + topic + ".Title"], page);

                    // Every line of the topic is on the page.
                    foreach (string line in Strings.HelpText(topic).Split('\n'))
                        if (line.Trim().Length > 0) Assert.Contains(line.Trim(), page);

                    Assert.True(help.Page.Height > Ui.Px(60), topic + " is (nearly) empty.");
                    Windows.Shot(form, "5" + i + "-help-" + topic.ToLowerInvariant() + tag);
                }

                // "What the marks mean" shows each mark next to its name.
                help.ShowTopic("Marks");
                Assert.Equal(9, help.PicturesShown);

                // A drawing is one piece, so that its columns line up: here, three locations under each other.
                help.ShowTopic("Search");
                Label drawing = help.Page.Controls.OfType<Label>().Single(piece => piece.Text.Contains(@"ray\full.fx"));
                Assert.Equal(3, drawing.Text.Split('\n').Length);
                Assert.Contains(@"Shaders\full.fx", drawing.Text);
                Assert.True(drawing.Height >= 3 * Ui.Font.Height, "The lines of the drawing are squeezed together.");

                // "Messages" is made from the very sentences the program uses.
                help.ShowTopic("Messages");
                Assert.Contains(table["Problem.FileInUse"], help.PageText);
                Assert.Contains(table["Problem.FileInUse.Do"], help.PageText);

                // About: what the program is, where it comes from, and whether there is a newer one.
                help.ShowTopic("About");
                Assert.Contains(AppInfo.Version, help.PageText);
                Assert.Contains(AppInfo.Author, help.PageText);
                Assert.Contains("nanoem", help.PageText);                       // the credits
                Assert.Equal(table["About.ProjectPage"], help.ProjectPageButton.Text);
                Assert.Equal(table["About.CheckUpdates"], help.CheckUpdates.Text);

                // The text is never wider than the page it is on, so nothing is cut off at the right.
                help.ShowTopic("Limits");
                Application.DoEvents();
                foreach (Label label in help.Page.Controls.OfType<Label>())
                    Assert.True(label.Right <= help.PageWindow.ClientSize.Width, "\"" + label.Text.Substring(0, Math.Min(12, label.Text.Length)) + "...\" runs off the page.");
            }, setUp: settings => settings.Language = language);
        }

        [Fact]
        public void A_help_page_tells_headings_and_drawings_from_ordinary_lines()
        {
            Assert.True(HelpTab.IsHeading("THE IDEA"));
            Assert.True(HelpTab.IsHeading("EXAMPLE 1: A WHOLE FOLDER MOVED"));
            Assert.True(HelpTab.IsHeading("【基本概念】"));
            Assert.False(HelpTab.IsHeading("1. Add your project (.pmm), or a folder of projects."));
            Assert.False(HelpTab.IsHeading("OK"));                              // a status, not a heading
            Assert.False(HelpTab.IsHeading("    THE IDEA"));
            Assert.False(HelpTab.IsHeading("你不需要自己寫規則。"));

            Assert.True(HelpTab.IsDrawing(@"    old:   C:\Old    \Effects\ikClut\ikClut.x"));
            Assert.True(HelpTab.IsDrawing(@"    C:\Old\Models  is now  E:\MMD\Characters"));
            Assert.False(HelpTab.IsDrawing("    MMD will not find this file. It needs a new location."));
            Assert.False(HelpTab.IsDrawing("  - A rule never touches a file that is not missing."));
            Assert.False(HelpTab.IsDrawing("When you move a folder, everything inside it moves the same way."));

            // A line set in right under a drawing belongs to it, even when it has no columns of its own.
            Assert.True(HelpTab.ContinuesDrawing(@"                       E:\MMD\Effects\ray\full.fx"));
            Assert.False(HelpTab.ContinuesDrawing("If two fit equally well, it does not guess."));
            Assert.False(HelpTab.ContinuesDrawing(""));
            Assert.False(HelpTab.ContinuesDrawing("      "));

            // Every heading in the Help texts is recognised, in all three languages.
            foreach (string language in Strings.Languages)
            {
                string rules = Strings.Table(language)["Help.Rules.Text"];
                Assert.Equal(10, rules.Split('\n').Count(HelpTab.IsHeading));
                Assert.Equal(5, rules.Split('\n').Count(line => HelpTab.IsDrawing(line.TrimEnd())));
            }
        }

        [Fact]
        public void Report_a_problem_opens_the_form_and_copies_what_belongs_in_it()
        {
            InWindow(new FakeFileOps(), (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Help);
                HelpTab help = form.Help;
                Assert.Null(help.OpenForm);                                     // only on its own topic
                help.ShowTopic("Report");
                Windows.Shot(form, "59-help-report-buttons");
                Assert.True(help.CopyLog.Parent.Bottom < help.PageWindow.ClientSize.Height, "The buttons can only be reached by scrolling.");

                Windows.Press(help.CopyVersions);
                Assert.StartsWith("MMD Path Updater " + AppInfo.Version, prompts.Clipboard);
                Assert.Contains("Versions", form.Status.Text);

                Windows.Press(help.CopyLog);
                Assert.Contains("started.", prompts.Clipboard);
                Assert.StartsWith("Log copied.", form.Status.Text);
                Assert.Empty(prompts.OpenedLinks);                              // copying opens nothing

                Windows.Press(help.OpenForm);
                Assert.Equal(new[] { AppInfo.ReportForm }, prompts.OpenedLinks);

                prompts.CanOpen = false;                                        // no browser: the address is shown instead
                Windows.Press(help.OpenForm);
                Assert.Equal("This couldn't be opened. Please go there yourself:\n\n" + AppInfo.ReportForm, prompts.Told.Single());

                help.ShowTopic("About");
                Assert.Null(help.OpenForm);
            });
        }

        [Fact]
        public void About_links_to_the_project_page_and_can_check_for_a_newer_version()
        {
            InWindow(new FakeFileOps(), (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Help);
                HelpTab help = form.Help;
                var asked = new List<string>();

                // A copy without a page of its own offers neither.
                help.ProjectPage = "";
                help.ReleaseAddress = "";
                help.ShowTopic("About");
                Assert.Null(help.ProjectPageButton);
                Assert.Null(help.CheckUpdates);

                help.ProjectPage = "https://example.com/project";
                help.ReleaseAddress = "https://example.com/project/latest";
                help.Licence = "MIT";
                help.Fetch = address =>
                {
                    asked.Add(address);
                    return "{ \"tag_name\": \"v99.1.0\", \"name\": \"Next\" }";
                };
                help.ShowTopic("About");

                Assert.Contains("License: MIT", help.PageText);
                Assert.Equal("Project page", help.ProjectPageButton.Text);
                Assert.Equal("Check for updates", help.CheckUpdates.Text);
                Assert.True(help.CheckUpdates.Parent.Bottom < help.PageWindow.ClientSize.Height, "The buttons can only be reached by scrolling.");
                Assert.Empty(asked);                                           // nothing is asked until the button is pressed
                Windows.Shot(form, "58-help-about-public");

                Windows.Press(help.ProjectPageButton);
                Assert.Equal(new[] { "https://example.com/project" }, prompts.OpenedLinks);

                // A newer version: the user is asked before any page is opened.
                prompts.YesNo.Enqueue(false);
                Windows.Press(help.CheckUpdates);
                Windows.Settle(form);
                Assert.Equal(new[] { "https://example.com/project/latest" }, asked);
                Assert.Equal("Version 99.1.0 is available. Open the project page to get it?", prompts.Questions.Single());
                Assert.Single(prompts.OpenedLinks);

                prompts.YesNo.Enqueue(true);
                Windows.Press(help.CheckUpdates);
                Windows.Settle(form);
                Assert.Equal(2, prompts.OpenedLinks.Count);

                // This is the newest.
                help.Fetch = address => "{ \"tag_name\": \"v" + AppInfo.Version + "\" }";
                Windows.Press(help.CheckUpdates);
                Windows.Settle(form);
                Assert.Equal("You have the newest version.", prompts.Told.Last());

                // No connection.
                help.Fetch = address => throw new System.Net.WebException("no connection");
                Windows.Press(help.CheckUpdates);
                Windows.Settle(form);
                Assert.StartsWith("Couldn't check for updates.", prompts.Told.Last());
                Assert.Equal(Severity.Warning, prompts.ToldLevels.Last());

                // Windows will not open the page: the address is shown instead, so it can be typed.
                prompts.CanOpen = false;
                Windows.Press(help.ProjectPageButton);
                Assert.Equal("This couldn't be opened. Please go there yourself:\n\n" + "https://example.com/project", prompts.Told.Last());
            });
        }

        // ---- Any display size ------------------------------------------------------------

        [Theory]
        [InlineData(1f)]
        [InlineData(1.25f)]
        [InlineData(1.5f)]
        [InlineData(2f)]
        [InlineData(3f)]
        public void The_other_screens_work_whatever_size_the_display_is_set_to(float scale)
        {
            Ui.UseScale(0);
            if (scale < Ui.Scale) return; // see the same test of the main screen

            try
            {
                Ui.UseScale(scale);
                foreach (string language in Strings.Languages)
                {
                    InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
                    {
                        AddDance(form, prompts);
                        Locate(form, prompts, OldClut, NewClut);

                        foreach (bool smallest in new[] { false, true })
                        {
                            if (smallest) form.Size = form.MinimumSize;

                            form.ShowScreen(form.Rules);
                            Application.DoEvents();
                            EverythingFits(form.Rules.Grid, RuleButtons(form));
                            Assert.True(form.Rules.Grid.Height >= 3 * form.Rules.Grid.RowTemplate.Height,
                                "The rule list is only " + form.Rules.Grid.Height + " high.");

                            form.ShowScreen(form.Settings);
                            Application.DoEvents();
                            EverythingFits(null, SettingsButtons(form));

                            form.ShowScreen(form.Help);
                            Application.DoEvents();

                            // Windows makes no window larger than the screen. The PC that runs the tests on GitHub
                            // has a small one: at 300% not even the smallest window (see MainForm) fits on it, and
                            // nobody can use the program like that.
                            if (form.Width < Ui.Px(780) || form.Height < Ui.Px(550)) continue;
                            Assert.True(form.Help.PageWindow.Width > form.Help.Topics.Width, "The help page has no room.");
                            Assert.True(form.Help.Topics.Height >= Strings.HelpTopics.Length * form.Help.Topics.ItemHeight
                                        || smallest, "Not every topic can be seen.");
                        }
                    }, setUp: settings => settings.Language = language);
                }
            }
            finally
            {
                Ui.UseScale(0);
            }
        }

        // ---- At start, after an interruption ---------------------------------------------

        private sealed class PowerCut : Exception
        {
        }

        /// <summary>
        /// A run of the program that stopped while saving: dance.pmm was already updated,
        /// dance.emm was not. Leaves the disk as the next start finds it.
        /// </summary>
        private static FakeFileOps AfterAPowerCut(out byte[] pmmBefore, out byte[] emmBefore)
        {
            FakeFileOps disk = DanceStory.Disk();
            pmmBefore = disk.Get(DanceStory.Pmm);
            emmBefore = disk.Get(DanceStory.Emm);

            Workspace workspace = Start.Workspace(disk);
            workspace.Add(new[] { DanceStory.Pmm });
            workspace.Locate(workspace.Session.RowFor(OldClut), NewClut);
            workspace.Locate(workspace.Session.RowFor(OldMiku), NewMiku);

            disk.FailWhen = (step, path) => step == "swap" && path == DanceStory.Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => workspace.Apply());
            disk.FailWhen = null;

            Assert.NotEqual(pmmBefore, disk.Get(DanceStory.Pmm));
            Assert.Equal(emmBefore, disk.Get(DanceStory.Emm));
            return disk;
        }

        [Fact]
        public void After_an_interrupted_update_the_window_asks_first_and_can_finish_it()
        {
            FakeFileOps disk = AfterAPowerCut(out byte[] pmmBefore, out byte[] emmBefore);

            InWindow(disk, (form, prompts, workspace) =>
            {
                // "Welcome back" came before anything else, and listed both projects as they are.
                Assert.Equal(new[] { "ShowRecovery", "ShowResults", "AskYesNo" }, prompts.Calls.Take(3));
                List<JournalStatus> shown = prompts.RecoveriesShown.Single();
                Assert.Equal(FileState.Updated, shown.Single(s => s.Entry.File == DanceStory.Pmm).State);
                Assert.Equal(FileState.Original, shown.Single(s => s.Entry.File == DanceStory.Emm).State);

                // "Finish updating" did the project that was not reached, and said so.
                Assert.NotEqual(emmBefore, disk.Get(DanceStory.Emm));
                ResultList results = prompts.Results.Single();
                Assert.Equal(new[] { "dance.pmm", "dance.emm" }, results.Lines.Select(l => l.FileName));
                Assert.All(results.Lines, line => Assert.Equal(Mark.Fixed, line.Mark));
                Assert.True(results.OfferUndo);
                Assert.Null(workspace.Unfinished());
                Assert.NotNull(workspace.LastUpdate());                          // it can still be undone

                // Then the work in progress was offered back, and with it the projects, now with nothing missing.
                Assert.StartsWith("The software didn't close properly last time.", prompts.Questions.Single());
                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);
                Assert.DoesNotContain(workspace.Session.Rows, row => row.NeedsAttention);
            }, answers: prompts =>
            {
                prompts.Recoveries.Enqueue(RecoveryChoice.Finish);
                prompts.YesNo.Enqueue(true);
            });
        }

        [Fact]
        public void After_an_interrupted_update_the_originals_can_be_put_back()
        {
            FakeFileOps disk = AfterAPowerCut(out byte[] pmmBefore, out byte[] emmBefore);

            InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.Equal(new[] { "ShowRecovery", "AskYesNo" }, prompts.Calls.Take(2));
                Assert.Equal(pmmBefore, disk.Get(DanceStory.Pmm));
                Assert.Equal(emmBefore, disk.Get(DanceStory.Emm));
                Assert.Null(workspace.Unfinished());
                Assert.Empty(prompts.Results);                                   // all went well: a line is enough
                Assert.Contains("Restored the original of dance.pmm.", workspace.Log.Entries().Select(e => e.Text));

                // The work in progress came back as it was: everything fixed, ready to be applied again.
                Assert.Equal("8 files used   |   7 were missing   |   7 fixed   |   0 still missing", form.Fix.Summary.Text);
                Assert.True(form.Fix.Apply.Enabled);
            }, answers: prompts =>
            {
                prompts.Recoveries.Enqueue(RecoveryChoice.PutBack);
                prompts.YesNo.Enqueue(true);
            });
        }

        [Fact]
        public void Deciding_later_changes_nothing_and_the_question_comes_back_next_time()
        {
            FakeFileOps disk = AfterAPowerCut(out byte[] pmmBefore, out byte[] emmBefore);
            byte[] pmm = disk.Get(DanceStory.Pmm);

            for (int day = 0; day < 2; day++)
            {
                InWindow(disk, (form, prompts, workspace) =>
                {
                    Assert.Equal("ShowRecovery", prompts.Calls.First());
                    Assert.NotNull(workspace.Unfinished());
                    Assert.Equal(pmm, disk.Get(DanceStory.Pmm));
                    Assert.Equal(emmBefore, disk.Get(DanceStory.Emm));
                    Assert.Empty(prompts.Results);
                }, answers: prompts =>
                {
                    prompts.Recoveries.Enqueue(RecoveryChoice.Later);
                    prompts.YesNo.Enqueue(false);                               // nor the work in progress, the first day
                });
            }
        }

        [Fact]
        public void Finishing_that_did_not_work_can_be_tried_again_from_the_results()
        {
            FakeFileOps disk = AfterAPowerCut(out _, out byte[] emmBefore);
            disk.FailWhen = (step, path) => step == "swap" && path == DanceStory.Emm ? FakeFileOps.InUse() : null;

            InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.Equal(2, prompts.Results.Count);
                Assert.True(prompts.Results[0].OfferTryAgain);
                Assert.False(prompts.Results[0].OfferUndo);          // not while it is still half done
                Assert.False(prompts.Results[1].OfferTryAgain);
                Assert.True(prompts.Results[1].OfferUndo);
                Assert.NotEqual(emmBefore, disk.Get(DanceStory.Emm));
                Assert.Null(workspace.Unfinished());
            }, answers: prompts =>
            {
                prompts.Recoveries.Enqueue(RecoveryChoice.Finish);
                prompts.OnResults = results => disk.FailWhen = null;  // the user reads what is in the way, closes it...
                prompts.Afterwards.Enqueue(AfterResults.TryAgain);    // ...and presses Try again
                prompts.YesNo.Enqueue(false);
            });
        }

        [Fact]
        public void Finishing_while_MMD_is_running_asks_first_and_no_leaves_it_for_later()
        {
            FakeFileOps disk = AfterAPowerCut(out _, out byte[] emmBefore);
            var pc = new FakeEnvironment();
            pc.Running.Add(MmdFolder + @"\MikuMikuDance.exe");

            InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.StartsWith("MMD is running.", prompts.Questions.First());
                Assert.Equal(emmBefore, disk.Get(DanceStory.Emm));
                Assert.NotNull(workspace.Unfinished());
                Assert.Empty(prompts.Results);
            }, pc, answers: prompts =>
            {
                prompts.Recoveries.Enqueue(RecoveryChoice.Finish);
                prompts.YesNo.Enqueue(false);                         // "Update anyway?"
                prompts.YesNo.Enqueue(false);                         // nor the work in progress
            });
        }

        [Fact]
        public void Try_again_after_applying_warns_when_MMD_was_started_in_the_meantime()
        {
            FakeFileOps disk = DanceStory.Disk();
            var pc = new FakeEnvironment();

            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldClut, NewClut);
                disk.FailWhen = (step, path) => step == "swap" && path == DanceStory.Emm ? FakeFileOps.InUse() : null;
                prompts.OnResults = results =>
                {
                    disk.FailWhen = null;
                    pc.Running.Add(MmdFolder + @"\MikuMikuDance.exe");
                };
                prompts.Afterwards.Enqueue(AfterResults.TryAgain);

                Windows.Press(form.Fix.Apply);
                Windows.Settle(form);

                Assert.Equal(2, prompts.ApplySummaries);
                Assert.True(prompts.SummaryWarnedAboutMmd);
            }, pc);
        }

        [Fact]
        public void When_Windows_shuts_down_during_a_search_the_session_stays_as_it_was_last_written()
        {
            FakeFileOps disk = DanceStory.Disk().AddFile(@"E:\Library\some.x");
            InWindow(disk, (form, prompts, workspace) =>
            {
                AddDance(form, prompts);
                Locate(form, prompts, OldMiku, NewMiku);
                using (var slowDrive = new System.Threading.ManualResetEventSlim(false))
                {
                    disk.OnList = folder => slowDrive.Wait(TimeSpan.FromSeconds(30));
                    prompts.Folders.Enqueue(@"E:\Library");
                    Windows.Press(form.Fix.SearchOther);
                    Assert.True(form.Shell.Busy);

                    int written = disk.Log.Count;
                    Assert.Equal(1, (int)Windows.AskToEndSession(form));   // "yes, go on": it does not hold Windows up
                    Assert.Equal(written, disk.Log.Count);                 // and writes nothing while the lists are changing
                    slowDrive.Set();
                    Windows.Settle(form);
                }

                // The next start offers the work back, with the fix made before the search.
                SavedSession saved = new SessionStore(disk, Start.Data).Interrupted();
                Assert.Equal(NewMiku, saved.Fixes.Single(f => f.OriginalPath == OldMiku).NewPath);
            });
        }

        [Fact]
        public void Without_an_interruption_nothing_is_asked_at_start()
        {
            InWindow(DanceStory.Disk(), (form, prompts, workspace) =>
            {
                Assert.Empty(prompts.Calls);
                Assert.Empty(prompts.RecoveriesShown);
            });
        }
    }
}
