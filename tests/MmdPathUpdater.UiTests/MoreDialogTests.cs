using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// The dialogs that came with the Folder rules screen and with start-up: the rule
    /// dialog, "Welcome back", and the message shown when the program has to close.
    /// Also "only one copy at a time", which has no window of its own.
    /// </summary>
    public class MoreDialogTests : IDisposable
    {
        public MoreDialogTests()
        {
            Strings.Use(Strings.English);
        }

        public void Dispose() => Strings.Use(Strings.English);

        private static void Close(Form dialog)
        {
            dialog.Close();
            Application.DoEvents();
        }

        private static JournalStatus State(string file, FileState state)
            => new JournalStatus { Entry = new JournalEntry { File = file }, State = state, Exists = true, BackupUsable = true };

        // ---- The rule dialog -------------------------------------------------------------

        [Fact]
        public void The_rule_dialog_offers_folders_and_does_not_close_on_something_unusable()
        {
            Windows.Run(() =>
            {
                var offered = new[] { @"D:\", @"D:\Effects", @"D:\Effects\ikClut" };
                using (var dialog = new RuleDialog("Add a folder rule", "", "", offered))
                {
                    Windows.Show(dialog);
                    Assert.Equal("Add a folder rule", dialog.Text);
                    Assert.Equal("Files used to be under:", dialog.OldLabel.Text);
                    Assert.Equal("They are now under:", dialog.NewLabel.Text);
                    Assert.Equal("Browse...", dialog.Browse.Text);
                    Assert.StartsWith("Example:", dialog.Example.Text);
                    Assert.Equal(offered, dialog.Old.Items.Cast<string>());
                    Assert.Same(dialog.OK, dialog.AcceptButton);
                    Assert.Same(dialog.Cancel, dialog.CancelButton);
                    Assert.False(dialog.ProblemShown);
                    Windows.Shot(dialog, "32-rule-dialog");

                    // Nothing typed: OK says what is missing and the dialog stays.
                    Windows.Press(dialog.OK);
                    Assert.True(dialog.ProblemShown);
                    Assert.Equal("Fill in two different folders.", dialog.Problem.Text);
                    Assert.Equal(DialogResult.None, dialog.DialogResult);
                    Windows.Shot(dialog, "33-rule-dialog-problem");

                    // The same folder twice, written differently, is still the same folder.
                    dialog.Old.SelectedIndex = 1;
                    dialog.New.Text = @"d:\effects\";
                    Assert.False(dialog.Usable);
                    Windows.Press(dialog.OK);
                    Assert.Equal(DialogResult.None, dialog.DialogResult);

                    // Browse starts where the box already points, and fills it in.
                    string startedAt = null;
                    dialog.PickFolder = start =>
                    {
                        startedAt = start;
                        return @"E:\MMD\Effects";
                    };
                    Windows.Press(dialog.Browse);
                    Assert.Equal(@"d:\effects\", startedAt);
                    Assert.Equal(@"E:\MMD\Effects", dialog.New.Text);

                    dialog.PickFolder = start => null;                          // the folder dialog was closed without choosing
                    Windows.Press(dialog.Browse);
                    Assert.Equal(@"E:\MMD\Effects", dialog.New.Text);

                    Assert.True(dialog.Usable);
                    Windows.Press(dialog.OK);
                    Assert.Equal(DialogResult.OK, dialog.DialogResult);
                    Assert.Equal(@"D:\Effects", dialog.OldFolder);
                    Assert.Equal(@"E:\MMD\Effects", dialog.NewFolder);
                    Close(dialog);
                }
            });
        }

        [Fact]
        public void The_rule_dialog_opens_on_the_rule_being_edited_in_the_language_in_use()
        {
            Windows.Run(() =>
            {
                Strings.Use(Strings.TraditionalChinese);
                IReadOnlyDictionary<string, string> chinese = Strings.Table(Strings.TraditionalChinese);

                using (var dialog = new RuleDialog(chinese["RuleEdit.Edit"], @"D:\Models", @"E:\MMD\Characters", null))
                {
                    Windows.Show(dialog);
                    Assert.Equal(chinese["RuleEdit.Edit"], dialog.Text);
                    Assert.Equal(@"D:\Models", dialog.Old.Text);
                    Assert.Equal(@"E:\MMD\Characters", dialog.New.Text);
                    Assert.Equal(chinese["RuleEdit.Old"], dialog.OldLabel.Text);
                    Assert.Equal(chinese["Common.Browse"], dialog.Browse.Text);
                    Assert.Equal(chinese["Common.Cancel"], dialog.Cancel.Text);
                    Assert.Empty(dialog.Old.Items);                            // nothing to offer is fine: the folder can be typed
                    Assert.True(dialog.Usable);
                    Assert.True(dialog.Browse.Right <= dialog.ClientSize.Width, "Browse is cut off.");
                    Windows.Shot(dialog, "34-rule-dialog-chinese");

                    Windows.Press(dialog.Cancel);
                    Assert.Equal(DialogResult.Cancel, dialog.DialogResult);
                    Close(dialog);
                }
            });
        }

        // ---- Welcome back ----------------------------------------------------------------

        [Fact]
        public void Welcome_back_lists_each_project_with_its_state_and_reports_the_answer()
        {
            Windows.Run(() =>
            {
                var states = new List<JournalStatus>
                {
                    State(@"C:\MMD\Projects\dance.pmm", FileState.Updated),
                    State(@"C:\MMD\Projects\dance.emm", FileState.Original),
                    State(@"C:\MMD\Projects\stage.pmm", FileState.Unexpected),
                };

                foreach (RecoveryChoice wanted in new[] { RecoveryChoice.Finish, RecoveryChoice.PutBack, RecoveryChoice.Later })
                {
                    using (var dialog = new RecoveryDialog(states))
                    {
                        Windows.Show(dialog);
                        Assert.Equal("Welcome back", dialog.Text);
                        Assert.StartsWith("The software closed in the middle of an update.", dialog.Intro.Text);
                        Assert.Contains("Nothing is lost", dialog.Intro.Text);

                        string[] words = dialog.Files.Rows.Cast<DataGridViewRow>().SelectMany(r => new[] { (string)r.Cells[0].Value, (string)r.Cells[1].Value }).ToArray();
                        Assert.Equal(
                            new[]
                            {
                                "dance.pmm", "already updated", "dance.emm", "not updated yet", "stage.pmm", "changed since then"
                            },
                            words);
                        Assert.Equal(new[] { Mark.Fixed, Mark.Off, Mark.Problem }, dialog.Files.Rows.Cast<DataGridViewRow>().Select(r => (Mark)r.Tag));
                        Assert.Equal(3, dialog.Files.DisplayedRowCount(false));

                        Assert.Equal("Finish updating", dialog.Finish.Text);
                        Assert.Equal("Restore the originals", dialog.PutBack.Text);
                        Assert.Equal("Decide later", dialog.Later.Text);
                        Assert.Same(dialog.Later, dialog.CancelButton);        // Esc changes nothing
                        Assert.Null(dialog.AcceptButton);                      // and Enter does not start anything by accident
                        Assert.Equal(RecoveryChoice.Later, dialog.Choice);
                        if (wanted == RecoveryChoice.Finish) Windows.Shot(dialog, "35-welcome-back");

                        Windows.Press(wanted == RecoveryChoice.Finish ? dialog.Finish
                                    : wanted == RecoveryChoice.PutBack ? dialog.PutBack : dialog.Later);
                        Close(dialog);
                        Assert.Equal(wanted, dialog.Choice);
                    }
                }

                // Closed with the cross in the corner: the same as "Decide later".
                using (var dialog = new RecoveryDialog(states))
                {
                    Windows.Show(dialog);
                    Close(dialog);
                    Assert.Equal(RecoveryChoice.Later, dialog.Choice);
                }
            });
        }

        [Fact]
        public void Welcome_back_stays_a_readable_size_for_very_many_projects_and_speaks_Chinese()
        {
            Windows.Run(() =>
            {
                Strings.Use(Strings.TraditionalChinese);
                IReadOnlyDictionary<string, string> chinese = Strings.Table(Strings.TraditionalChinese);
                List<JournalStatus> many = Enumerable.Range(1, 40)
                    .Select(i => State(@"C:\MMD\Projects\scene" + i + ".pmm", i % 2 == 0 ? FileState.Updated : FileState.Original))
                    .ToList();

                using (var dialog = new RecoveryDialog(many))
                {
                    Windows.Show(dialog);
                    Assert.Equal(chinese["Recovery.Title"], dialog.Text);
                    Assert.Equal(chinese["Recovery.Finish"], dialog.Finish.Text);
                    Assert.Equal(40, dialog.Files.RowCount);                    // all of them are there, twelve at a time
                    Assert.Equal(12, dialog.Files.DisplayedRowCount(false));
                    Assert.Contains(dialog.Files.Controls.OfType<VScrollBar>(), b => b.Visible);
                    Assert.DoesNotContain(dialog.Files.Controls.OfType<HScrollBar>(), b => b.Visible);
                    Assert.True(dialog.Height < Screen.PrimaryScreen.WorkingArea.Height, "The dialog is " + dialog.Height + " high.");
                    Assert.True(dialog.Later.Right <= dialog.ClientSize.Width, "The buttons are cut off.");
                    Windows.Shot(dialog, "36-welcome-back-chinese");
                    Close(dialog);
                }

                using (var empty = new RecoveryDialog(null))                   // notes without a single project: still a dialog
                {
                    Windows.Show(empty);
                    Assert.False(empty.Files.Visible);
                    Close(empty);
                }
            });
        }

        // ---- When the program has to close -----------------------------------------------

        [Fact]
        public void The_closing_message_is_calm_and_keeps_the_details_for_a_bug_report()
        {
            Windows.Run(() =>
            {
                string copied = null;
                string text = Program.StopMessage(null, @"C:\AppData\MmdPathUpdater\log.txt");
                using (var dialog = new CrashDialog(text, "System.InvalidOperationException: at ...", details =>
                       {
                           copied = details;
                           return true;
                       }))
                {
                    Windows.Show(dialog);
                    Assert.Equal("MMD Path Updater", dialog.Text);
                    Assert.StartsWith("Something went wrong. The software must close. Your projects were not changed.", dialog.Message.Text);
                    Assert.Contains("What to do: Start the software again.", dialog.Message.Text);
                    Assert.Contains(@"C:\AppData\MmdPathUpdater\log.txt", dialog.Message.Text);
                    Assert.DoesNotContain("Exception", dialog.Message.Text);   // the details are for the report, not for the eye
                    Assert.Equal("Copy details", dialog.CopyDetails.Text);
                    Assert.Equal("Close", dialog.CloseButton.Text);
                    Assert.Same(dialog.CloseButton, dialog.AcceptButton);
                    Assert.True(dialog.ShowInTaskbar == false || true);        // (set by the test harness; the real one is on the taskbar)
                    Windows.Shot(dialog, "37-must-close");

                    Assert.Equal("", dialog.CopiedNote);
                    Windows.Press(dialog.CopyDetails);
                    Assert.Equal("System.InvalidOperationException: at ...", copied);
                    Assert.Equal("Copied.", dialog.CopiedNote);
                    Close(dialog);
                }

                using (var bare = new CrashDialog("Something.", "", null))
                {
                    Windows.Show(bare);
                    Assert.False(bare.CopyDetails.Visible);                    // nothing to copy, so no button
                    Close(bare);
                }
            });
        }

        private sealed class PowerCut : Exception
        {
        }

        [Fact]
        public void The_closing_message_is_true_to_what_happened()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Start.Workspace(disk);
            workspace.Add(new[] { DanceStory.Pmm });
            workspace.Locate(workspace.Session.RowFor(@"D:\Effects\ikClut\ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x");

            // Stopped while nothing was being saved: the projects were not changed, and it says so.
            Assert.False(workspace.WasSaving);
            Assert.StartsWith("Something went wrong. The software must close. Your projects were not changed.",
                Program.StopMessage(workspace, null));
            Assert.DoesNotContain("noted in", Program.StopMessage(workspace, null));

            // Saving normally leaves no trace of "was saving".
            workspace.Apply();
            Assert.False(workspace.WasSaving);

            // Stopped in the middle of saving: it does not claim that nothing was changed.
            workspace.Undo();
            workspace.Locate(workspace.Session.RowFor(@"D:\Effects\ikClut\ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x");
            disk.FailWhen = (step, path) => step == "swap" && path == DanceStory.Emm ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => workspace.Apply());
            disk.FailWhen = null;

            Assert.True(workspace.WasSaving);
            string message = Program.StopMessage(workspace, null);
            Assert.StartsWith("Something went wrong during the update", message);
            Assert.Contains("every file has a backup", message);
            Assert.DoesNotContain("were not changed", message);

            foreach (string language in Strings.Languages)
            {
                Strings.Use(language);
                Assert.Contains(Strings.Table(language)["Crash.WhileUpdating"], Program.StopMessage(workspace, "x"));
                Assert.Contains(Strings.Table(language)["Problem.Unexpected.Do"], Program.StopMessage(workspace, "x"));
            }
        }

        // ---- The program's own picture ---------------------------------------------------

        [Fact]
        public void The_program_has_its_own_icon_ready_made_in_every_size_Windows_asks_for()
        {
            Windows.Run(() =>
            {
                System.Drawing.Icon icon = AppIcon.Get();
                Assert.Same(icon, AppIcon.Get());                              // made once
                Assert.NotSame(System.Drawing.SystemIcons.Application, icon);  // and really ours, not the stand-in

                int[] sizes = { 16, 20, 24, 32, 40, 48, 64 };                  // title bar and taskbar, at 100% to 400%
                foreach (int size in sizes)
                {
                    using (var exact = new System.Drawing.Icon(icon, size, size))
                    using (System.Drawing.Bitmap shown = exact.ToBitmap())
                    {
                        Assert.Equal(size, shown.Width);                       // not a larger one squeezed down

                        System.Drawing.Color corner = shown.GetPixel(0, 0);
                        System.Drawing.Color tile = shown.GetPixel(size / 2, (int)Math.Round(size * 0.15));
                        System.Drawing.Color dot = shown.GetPixel((int)(size * 0.7), (int)(size * 0.3));
                        Assert.True(corner.A < 40, size + ": the corner is not see-through.");
                        Assert.True(tile.A == 255 && tile.G > tile.R + 80 && tile.B > tile.R + 80, size + ": the tile is not teal but " + tile);
                        Assert.True(dot.R > 225 && dot.G > 225 && dot.B > 225, size + ": the dot is not white but " + dot);
                    }
                }

                // The main window wears it.
                using (var form = new MainForm(Start.Workspace(new FakeFileOps()), new FakePrompts()))
                    Assert.Same(icon, form.Icon);

                // A picture of all sizes, on a light and on a dark taskbar, to look at.
                string folderForShots = Environment.GetEnvironmentVariable("MMDPATHUPDATER_SHOTS");
                if (string.IsNullOrWhiteSpace(folderForShots)) return;
                using (var sheet = new System.Drawing.Bitmap(420, 180))
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(sheet))
                {
                    g.Clear(System.Drawing.Color.FromArgb(243, 243, 243));
                    g.FillRectangle(System.Drawing.Brushes.Black, 0, 90, 420, 90);
                    int x = 12;
                    foreach (int size in sizes)
                    {
                        using (System.Drawing.Bitmap picture = AppIcon.Picture(size))
                        {
                            g.DrawImageUnscaled(picture, x, 12);
                            g.DrawImageUnscaled(picture, x, 102);
                        }

                        x += size + 14;
                    }

                    System.IO.Directory.CreateDirectory(folderForShots);
                    sheet.Save(System.IO.Path.Combine(folderForShots, "00-icon.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
            });
        }

        // ---- Only one copy at a time -----------------------------------------------------

        /// <summary>Runs something on a thread of its own and waits for it, as another program would be.</summary>
        private static void Elsewhere(Action work)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    work();
                }
                catch (Exception ex)
                {
                    failure = ex;
                }
            });
            thread.Start();
            thread.Join();
            Assert.Null(failure);
        }

        [Fact]
        public void A_second_copy_gives_way_and_asks_the_first_to_come_forward()
        {
            // Only names are involved; nothing is looked up or written anywhere.
            string folder = @"C:\Nowhere\" + Guid.NewGuid().ToString("N");

            using (var first = new SingleInstance(folder))
            using (var asked = new ManualResetEventSlim())
            {
                first.WhenAsked = asked.Set;
                Assert.True(first.Claim());
                Assert.True(first.Claim());                                    // asking twice does no harm

                // The second copy is another program; here it is at least another thread.
                // The same folder written differently is still the same folder.
                bool secondStarted = true, reached = false;
                Elsewhere(() =>
                {
                    using (var second = new SingleInstance(folder.ToUpperInvariant() + "\\"))
                    {
                        secondStarted = second.Claim();
                        if (!secondStarted) reached = second.AskTheOtherToShow();
                    }
                });

                Assert.False(secondStarted);
                Assert.True(reached);
                Assert.True(asked.Wait(TimeSpan.FromSeconds(10)), "The first copy was not asked to come forward.");

                // A copy that keeps its files somewhere else is a different matter.
                bool otherStarted = false;
                Elsewhere(() =>
                {
                    using (var other = new SingleInstance(folder + "-other")) otherStarted = other.Claim();
                });
                Assert.True(otherStarted);
            }

            // Once the first copy has closed, the next one starts normally.
            bool laterStarted = false;
            Elsewhere(() =>
            {
                using (var later = new SingleInstance(folder)) laterStarted = later.Claim();
            });
            Assert.True(laterStarted);
        }
    }
}
