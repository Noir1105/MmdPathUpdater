using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using Item = MmdPathUpdater.Tests.Mocks.CreditProjectBuilder;
using List = MmdPathUpdater.Tests.Mocks.CreditListBuilder;

namespace MmdPathUpdater.UiTests
{
    /// <summary>MMD Credit Manager's database, as the user meets it: ticked on the Fix paths tab, or from the Settings screen; and its .mcmp files.</summary>
    public class CreditWindowTests : IDisposable
    {
        public void Dispose() => Strings.Use(Strings.English);

        private static string TextAt(FakeFileOps disk) => Encoding.UTF8.GetString(disk.Get(List.File));

        private static void Known(Settings settings) => settings.CreditManagerFolder = List.Folder;

        private static void FixAndApply(MainForm form, FakePrompts prompts)
        {
            MainWindowTests.AddDance(form, prompts);
            MainWindowTests.Locate(form, prompts, @"D:\Effects\ikClut\ikClut.x", @"E:\MMD\Effects\ikClut\ikClut.x");
            MainWindowTests.Locate(form, prompts, @"D:\Models\Miku\miku.pmx", @"E:\MMD\Characters\Miku\miku.pmx");
            Windows.Press(form.Fix.Apply);
            Windows.Settle(form);
        }

        [Theory]
        [InlineData(CreditMode.AddOnly, 8, 0)]
        [InlineData(CreditMode.Tidy, 5, 3)]
        public void With_the_box_ticked_the_database_follows_without_a_question(CreditMode mode, int entries, int removed)
        {
            FakeFileOps disk = List.Disk();
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                form.Settings.DatabaseMode.SelectedIndex = mode == CreditMode.Tidy ? 1 : 0;
                Windows.Settle(form);
                Assert.Equal(mode == CreditMode.Tidy, Settings.Load(disk, Start.Data).TidyDatabase);
                form.ShowScreen(form.Fix);
                Windows.Press(form.Fix.Database);
                Windows.Settle(form);
                Assert.Equal("Update the database", form.Fix.Database.Text);

                FixAndApply(form, prompts);
                Assert.Equal(new[] { "ConfirmApply", "ShowResults" }, prompts.Calls.Skip(prompts.Calls.Count - 2));
                Assert.Contains(prompts.Summaries.Single(), p => p.FileName == "DataBase.xml");
                Assert.Equal("Updated: 3 entries added, " + removed + " removed.", prompts.Results.Single().Lines.Last().Text);
                Assert.Equal(entries, TextAt(disk).Split(new[] { "<DataBase>" }, StringSplitOptions.None).Length - 1);

                // The same Undo as ever, for both.
                form.ShowScreen(form.Settings);
                prompts.Confirms.Enqueue(true);
                Windows.Press(form.Settings.Undo);
                Windows.Settle(form);
                Assert.Contains("DataBase.xml", prompts.ConfirmTexts.Last());
                Assert.Equal(List.Dance().Text(), TextAt(disk));
            }, setUp: Known);
        }

        [Fact]
        public void Without_the_tick_nothing_happens_to_the_database_and_Settings_can_still_do_it()
        {
            FakeFileOps disk = List.Disk();
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                Assert.False(form.Fix.Database.Checked);
                FixAndApply(form, prompts);
                Assert.Equal(List.Dance().Text(), TextAt(disk));

                form.ShowScreen(form.Settings);
                form.Settings.DatabaseMode.SelectedIndex = 1;
                Windows.Settle(form);
                prompts.CreditAnswers.Enqueue(CreditMode.Tidy);
                Windows.Press(form.Settings.UpdateCredits);
                Windows.Settle(form);
                Assert.Equal(CreditMode.Tidy, prompts.UsualCreditMode);
                Assert.DoesNotContain(@"D:\Models\Miku", TextAt(disk));

                // And once more: there is nothing left to do, and it says so.
                Windows.Press(form.Settings.UpdateCredits);
                Windows.Settle(form);
                Assert.Equal("The database doesn't need updating." + Environment.NewLine
                             + "1 other folder can't be found and won't be changed.", prompts.Told.Last());
            }, setUp: Known);
        }

        [Fact]
        public void Ticking_the_database_asks_once_where_it_is()
        {
            FakeFileOps disk = DiskWithCredits();
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                CheckBox box = form.Fix.Database;
                form.ShowScreen(form.Fix);
                form.Drop(new[] { Item.File });                         // the program itself is not known, but the user has a file of its
                Windows.Settle(form);
                prompts.Folders.Enqueue(null);                          // changed their mind
                Windows.Press(box);
                Windows.Settle(form);
                Assert.False(box.Checked);

                prompts.Folders.Enqueue(@"C:\MMD\Projects");            // the wrong folder
                Windows.Press(box);
                Windows.Settle(form);
                Assert.False(box.Checked);
                Assert.StartsWith("DataBase.xml isn't in that folder.", prompts.Told.Single());

                prompts.Folders.Enqueue(List.Folder);
                Windows.Press(box);
                Windows.Settle(form);
                Assert.True(box.Checked);
                Assert.True(Settings.Load(disk, Start.Data).UpdateDatabase);
                Assert.Equal(3, prompts.Calls.Count(c => c == "PickFolder"));

                Windows.Press(box);
                Windows.Press(box);                                     // perhaps too soon to count; but the box says what is in effect
                Windows.Settle(form);
                Assert.Equal(Settings.Load(disk, Start.Data).UpdateDatabase, box.Checked);
                if (!box.Checked) Windows.Press(box);
                Windows.Settle(form);
                Assert.True(box.Checked);
                Assert.Equal(3, prompts.Calls.Count(c => c == "PickFolder")); // known now
            });
        }

        [Fact]
        public void It_is_found_by_itself_when_Windows_remembers_it()
        {
            var pc = new FakeEnvironment();
            pc.RecentlyRun.Add(List.Exe);
            MainWindowTests.InWindow(List.Disk(), (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Fix);
                Windows.Press(form.Fix.Database);
                Windows.Settle(form);
                Assert.True(form.Fix.Database.Checked);
                Assert.Empty(prompts.Calls);
            }, pc);
        }

        [Fact]
        public void A_database_in_use_is_explained_and_can_be_tried_again()
        {
            FakeFileOps disk = List.Disk();
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                prompts.Afterwards.Enqueue(AfterResults.TryAgain);
                disk.FailWhen = (operation, file) => operation == "swap" && file == List.File ? FakeFileOps.InUse() : null;
                prompts.OnResults = results =>
                {
                    if (prompts.Results.Count > 1) return;
                    Assert.Equal("Not changed: the file is in use, or was just changed." + Environment.NewLine
                                 + "What to do: Close MMD Credit Manager, then press Try again.", results.Lines.Last().Text);
                    Assert.True(results.OfferTryAgain);
                    disk.FailWhen = null;                        // the user closes it, and presses Try again
                };
                FixAndApply(form, prompts);

                Assert.Equal(2, prompts.Results.Count);
                Assert.Contains(@"<Path>E:\MMD\Characters\Miku</Path>", TextAt(disk));
                Assert.False(form.Fix.Apply.Enabled);
            }, setUp: settings =>
            {
                Known(settings);
                settings.UpdateDatabase = true;
            });
        }

        // ---- The .mcmp files -------------------------------------------------------------

        private static FakeFileOps DiskWithCredits() => List.Disk().AddFile(Item.File, Item.Dance().Build());

        [Fact]
        public void Those_without_MMD_Credit_Manager_see_nothing_of_it()
        {
            MainWindowTests.InWindow(DiskWithCredits(), (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                MainWindowTests.AddDance(form, prompts);
                foreach (Control part in new Control[] { fix.Database, fix.CreditFiles, fix.CreditGrid, fix.AddCreditFiles }) Assert.False(part.Visible);
                Assert.True(fix.Apply.Visible);
                Windows.Shot(form, "63-without-manager");
                System.Drawing.Size usual = form.Size;
                form.Size = form.MinimumSize;
                Windows.Settle(form);
                Assert.False(fix.VerticalScroll.Visible);                 // everything fits, even in the smallest window
                form.Size = usual;

                // Until they turn out to have it after all.
                form.ShowScreen(form.Settings);
                prompts.Folders.Enqueue(List.Folder);
                Windows.Press(form.Settings.ChooseCredits);
                Windows.Settle(form);
                form.ShowScreen(fix);
                Assert.True(fix.CreditGrid.Visible && fix.CreditFiles.Checked);
            });
        }

        [Fact]
        public void Files_beside_the_projects_are_listed_by_themselves_and_without_the_tick_a_note_says_it_is_off()
        {
            FakeFileOps disk = List.Disk().AddFile(PathText.Folder(DanceStory.Pmm) + "\\dance.mcmp", Item.Dance().Build());
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                MainWindowTests.AddDance(form, prompts);
                Assert.True(fix.CreditFiles.Checked);
                Assert.False(fix.Database.Checked);
                Assert.Equal(1, fix.CreditGrid.RowCount);
                int height = fix.CreditGrid.Height;
                Windows.Shot(form, "64-discovered");

                Windows.Press(fix.CreditFiles);
                Windows.Settle(form);
                Assert.True(fix.CreditGrid.Visible);
                Assert.Equal(0, fix.CreditGrid.RowCount);
                Assert.False(fix.CreditGrid.ColumnHeadersVisible);
                Assert.False(fix.AddCreditFiles.Visible);
                Assert.True(fix.CreditGrid.Height < height / 2, "The empty list is not small: " + fix.CreditGrid.Height + " of " + height);
                Windows.Shot(form, "65-off");

                Windows.Press(fix.CreditFiles);
                Windows.Settle(form);
                Assert.Equal(1, fix.CreditGrid.RowCount);
                Assert.Equal(height, fix.CreditGrid.Height);
                Assert.True(fix.AddCreditFiles.Visible);
                Windows.Shot(form, "67-on-again");
                foreach (Control part in new Control[] { fix.CreditGrid, fix.AddCreditFiles, fix.AddCreditFolder, fix.RemoveCredit })
                {
                    // Nothing around it may cut it off: not the row it is in, nor anything further out.
                    for (Control around = part.Parent; around != fix.Parent; around = around.Parent)
                        Assert.True(around.RectangleToScreen(around.ClientRectangle).Contains(part.Parent.RectangleToScreen(part.Bounds)),
                                    (part.Text + part.Name) + " is cut off.");
                }
                Assert.Empty(prompts.Told);
            }, setUp: Known);
        }

        [Fact]
        public void Folders_that_cannot_be_found_are_shown_by_hand_without_any_project()
        {
            FakeFileOps disk = List.Disk().AddFile(@"E:\MMD\Stages\Hall\hall.pmx").AddFile(@"E:\MMD\Hats\Hat\hat.x")
                .AddFile(Item.File, new Item().Add(@"C:\Old\A\Hall", "Hall", "A", "a", "b").Add(@"C:\Old\B\Hat", "Hat", "B", "c", "d").Build());
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                Assert.False(fix.Locate.Enabled);
                prompts.ProjectFiles.Enqueue(new[] { Item.File });
                Windows.Press(fix.AddCreditFiles);
                Windows.Settle(form);
                Assert.Equal(2, fix.FileGrid.RowCount);                   // among the missing files, for the same buttons
                Assert.Equal("Folder", Windows.Cell(fix.FileGrid, 0, 1));
                Assert.True(fix.Locate.Enabled && fix.SearchMine.Enabled && fix.SearchOther.Enabled);
                Assert.False(fix.Apply.Enabled);
                Assert.Equal("2 files used   |   2 were missing   |   0 fixed   |   2 still missing", fix.Summary.Text);
                Windows.Shot(form, "69-locate-folder");

                prompts.Folders.Enqueue(@"E:\MMD\Hats\Hat");
                Assert.True(fix.SelectFile(@"C:\Old\B\Hat"));
                Windows.Press(fix.Locate);
                Windows.Settle(form);
                Assert.Equal("Where is Hat now?", prompts.LastTitle);
                Assert.True(fix.Apply.Enabled);
                Assert.True(fix.SelectFile(@"C:\Old\B\Hat") && fix.ClearFix.Enabled);
                Windows.Press(fix.ClearFix);
                Windows.Settle(form);
                Assert.False(fix.Apply.Enabled);

                prompts.Folders.Enqueue(@"E:\MMD");                        // "Search another folder...", and do not remember it
                prompts.YesNo.Enqueue(false);
                Windows.Press(fix.SearchOther);
                Windows.Settle(form);
                Assert.Single(workspace.Session.Credits.Files.Single().Moves);
                Assert.Equal(RowStatus.NeedsChoice, fix.ShownRows.Single(r => r.OriginalPath.EndsWith("Hat")).Status); // thrown out before: only offered
                prompts.PickCandidate = row => row.Candidates.Single();
                Assert.True(fix.SelectFile(@"C:\Old\B\Hat"));
                Windows.Press(fix.Locate);
                Windows.Settle(form);
                Assert.Equal(2, workspace.Session.Credits.Files.Single().Moves.Count);
                Assert.False(fix.SearchMine.Enabled);
                Assert.Empty(prompts.Told);
            }, setUp: Known);
        }

        [Theory]
        [InlineData(Strings.English, "Update the database (3 entries)")]
        [InlineData(Strings.TraditionalChinese, "更新資料庫（3 筆）")]
        [InlineData(Strings.Japanese, "データベースを更新（3 件）")]
        public void The_box_for_the_database_says_how_much_would_change(string language, string text)
        {
            MainWindowTests.InWindow(DiskWithCredits(), (form, prompts, workspace) =>
            {
                MainWindowTests.AddDance(form, prompts);
                foreach (PathRow row in workspace.Session.Rows.ToList())
                {
                    if (PathText.FileName(row.OriginalPath) == "ikClut.x") workspace.Locate(row, @"E:\MMD\Effects\ikClut\ikClut.x");
                    if (PathText.FileName(row.OriginalPath) == "miku.pmx") workspace.Locate(row, @"E:\MMD\Characters\Miku\miku.pmx");
                }

                form.Fix.CreditFiles.Checked = false;
                Windows.Settle(form);
                form.Fix.CreditFiles.Checked = true;
                Windows.Settle(form);
                Windows.Press(form.Fix.Database);
                Windows.Settle(form);
                Assert.Equal(text, form.Fix.Database.Text);
                Windows.Shot(form, "68-count-" + language);
                form.Size = form.MinimumSize;
                Windows.Settle(form);
                Assert.True(form.Fix.Database.Parent.ClientRectangle.Contains(form.Fix.Database.Bounds), "The count does not fit.");
                Assert.False(form.Fix.HorizontalScroll.Visible);
                Windows.Press(form.Fix.Database);
                Windows.Settle(form);
                Assert.Equal(Strings.Get("Fix.Credits.Database"), form.Fix.Database.Text);
            }, setUp: settings =>
            {
                settings.Language = language;
                Known(settings);
            });
        }

        [Fact]
        public void Typing_in_Find_only_draws_the_list_of_files_again()
        {
            MainWindowTests.InWindow(List.Disk(), (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                MainWindowTests.AddDance(form, prompts);
                int projects = 0, files = 0;
                fix.ProjectGrid.Invalidated += (s, e) => projects++;
                fix.FileGrid.Invalidated += (s, e) => files++;
                fix.Find.Text = "miku";
                Assert.Equal(1, fix.FileGrid.RowCount);
                Assert.True(files > 0);
                Assert.Equal(0, projects);
            });
        }

        [Fact]
        public void The_list_shows_with_the_tick_and_its_files_are_updated_with_the_rest()
        {
            FakeFileOps disk = DiskWithCredits();
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                FixPathsTab fix = form.Fix;
                form.ShowScreen(fix);
                Assert.True(fix.CreditGrid.Visible);
                Assert.False(fix.RemoveCredit.Enabled);

                prompts.ProjectFiles.Enqueue(new[] { Item.File });
                Windows.Press(fix.AddCreditFiles);
                Windows.Settle(form);
                Assert.Equal(1, fix.CreditGrid.RowCount);
                Assert.Equal("3 folders not found", fix.CreditGrid.Rows[0].Cells[1].Value);
                Assert.Contains(@"D:\Gone\Hat", fix.CreditTipAt(0, 1));

                FixAndApply(form, prompts);
                Assert.Equal("Updated: 2 folders.", prompts.Results.Single().Lines.Last().Text);
                Assert.Equal(Item.DanceAfterwards(), Encoding.UTF8.GetString(disk.Get(Item.File)));
                Assert.Equal("1 folder not found", fix.CreditGrid.Rows[0].Cells[1].Value);

                Windows.Press(fix.RemoveCredit);
                Windows.Settle(form);
                Assert.Equal(0, fix.CreditGrid.RowCount);
            }, setUp: Known);
        }

        [Fact]
        public void A_folder_can_be_added_and_files_can_be_dropped_on_the_window()
        {
            FakeFileOps disk = DiskWithCredits().AddFile(Item.Folder + @"\other.mcmp", new Item().Build());
            MainWindowTests.InWindow(disk, (form, prompts, workspace) =>
            {
                form.Drop(new[] { Item.File, DanceStory.Pmm });           // each into its own list
                Windows.Settle(form);
                Assert.True(form.Fix.CreditFiles.Checked);
                Assert.Equal(1, form.Fix.CreditGrid.RowCount);
                Assert.Equal(2, form.Fix.ProjectGrid.RowCount);

                prompts.Folders.Enqueue(Item.Folder);
                Windows.Press(form.Fix.AddCreditFolder);
                Windows.Settle(form);
                Assert.Equal(2, form.Fix.CreditGrid.RowCount);

                prompts.Folders.Enqueue(@"C:\MMD");
                Windows.Press(form.Fix.AddCreditFolder);
                Windows.Settle(form);
                Assert.Equal("No .mcmp files were found there.", prompts.Told.Single());
            });
        }

        [Fact]
        public void The_summary_comes_even_when_switched_off_while_MMD_Credit_Manager_is_open()
        {
            var pc = new FakeEnvironment();
            pc.Running.Add(List.Exe);
            MainWindowTests.InWindow(List.Disk(), (form, prompts, workspace) =>
            {
                FixAndApply(form, prompts);
                Assert.True(prompts.SummaryWarnedAboutManager);
                Assert.False(prompts.SummaryWarnedAboutMmd);
            }, pc, settings =>
            {
                Known(settings);
                settings.UpdateDatabase = true;
                settings.SetAsk(Questions.Apply, false);
            });
        }

        [Theory]
        [InlineData(Strings.English, "en")]
        [InlineData(Strings.TraditionalChinese, "zh")]
        [InlineData(Strings.Japanese, "ja")]
        public void Everything_fits_also_in_the_smallest_window(string language, string name)
        {
            MainWindowTests.InWindow(DiskWithCredits(), (form, prompts, workspace) =>
            {
                MainWindowTests.AddDance(form, prompts);
                form.Drop(new[] { Item.File });
                Windows.Settle(form);
                Windows.Shot(form, "61-mcmp-" + name);
                Assert.False(form.Fix.VerticalScroll.Visible);
                form.Size = form.MinimumSize;
                Windows.Settle(form);
                Windows.Shot(form, "62-mcmp-small-" + name);
                FixPathsTab fix = form.Fix;
                Assert.True(fix.VerticalScroll.Visible);                  // all of it can be reached
                Assert.False(fix.HorizontalScroll.Visible);
                foreach (Control control in new Control[] { fix.Database, fix.CreditFiles, fix.AddCreditFiles, fix.AddCreditFolder,
                                                            fix.RemoveCredit, fix.CreditGrid, fix.Apply })
                {
                    System.Drawing.Rectangle place = fix.RectangleToClient(control.Parent.RectangleToScreen(control.Bounds));
                    Assert.True(fix.DisplayRectangle.Contains(place), language + ": " + control.Text + " is cut off.");
                    Assert.True(control.Parent.ClientRectangle.Contains(control.Bounds), language + ": " + control.Text + " does not fit.");
                }

                Assert.True(fix.FileGrid.Height > 40, "No room is left for the files.");
                Assert.True(fix.ProjectGrid.Width < fix.ClientSize.Width && fix.FileGrid.Width < fix.ClientSize.Width);

                int height = fix.DisplayRectangle.Height;
                Windows.Press(fix.CreditFiles);                           // without the list there is far less to scroll
                Windows.Settle(form);
                Windows.Shot(form, "66-off-small-" + name);
                Assert.True(height - fix.DisplayRectangle.Height > Ui.Px(50), "Only " + (height - fix.DisplayRectangle.Height) + " less.");
            }, setUp: settings =>
            {
                settings.Language = language;
                Known(settings);
            });
        }

        [Fact]
        public void The_folder_is_chosen_in_Settings()
        {
            MainWindowTests.InWindow(List.Disk(), (form, prompts, workspace) =>
            {
                form.ShowScreen(form.Settings);
                SettingsTab s = form.Settings;
                Assert.Equal("(not set)", s.CreditsFolder);
                Assert.False(s.UpdateCredits.Enabled);

                prompts.Folders.Enqueue(@"C:\MMD\Projects");
                Windows.Press(s.ChooseCredits);
                Assert.StartsWith("DataBase.xml isn't in that folder.", prompts.Told.Single());
                Assert.Equal("(not set)", s.CreditsFolder);

                prompts.Folders.Enqueue(List.Folder);
                Windows.Press(s.ChooseCredits);
                Windows.Settle(form);
                Assert.Equal(List.Folder, s.CreditsFolder);
                Assert.True(s.UpdateCredits.Enabled);
            });
        }

        [Theory]
        [InlineData(Strings.English, "en")]
        [InlineData(Strings.TraditionalChinese, "zh")]
        [InlineData(Strings.Japanese, "ja")]
        public void The_question_shows_what_moved_and_what_each_choice_does(string language, string name)
        {
            Strings.Use(language);
            var rules = new[]
            {
                new MappingRule(@"D:\Effects", @"E:\MMD\Effects", false, RuleSource.You),
                new MappingRule(@"D:\Models", @"E:\MMD\Characters", false, RuleSource.You)
            };
            CreditPlan plan = CreditPlan.Make(List.Disk(), List.Folder, new KeyValuePair<string, string>[0], rules);
            plan.ManagerRunning = true;

            Windows.Run(() =>
            {
                using (var dialog = new CreditDialog(plan))
                {
                    Windows.Show(dialog);
                    Assert.True(dialog.AddOnly.Checked);                          // the careful way, unless the user says otherwise
                    Assert.Equal(CreditMode.AddOnly, dialog.Mode);
                    Assert.Equal(3, dialog.Items.Lines.Length);
                    Assert.Contains(@"E:\MMD\Characters\Miku", dialog.Items.Text);
                    Assert.NotNull(dialog.Warning);
                    Assert.NotNull(dialog.NotFound);
                    Assert.Same(dialog.Go, dialog.ActiveControl);
                    if (language == Strings.English)
                    {
                        Assert.Equal("Adds 3 entries. Old entries stay.", dialog.AddNote.Text);
                        Assert.Equal("Adds 3 entries, removes 3 old ones.", dialog.TidyNote.Text);
                    }

                    Windows.Shot(dialog, "60-credits-" + name);
                    Windows.Press(dialog.Tidy);
                    Assert.Equal(CreditMode.Tidy, dialog.Mode);
                    Assert.False(dialog.AddOnly.Checked);
                }
            });
        }
    }
}
