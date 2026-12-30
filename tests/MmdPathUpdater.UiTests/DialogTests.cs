using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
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
    /// <summary>The dialogs on their own: what they show, and what each button answers.</summary>
    public class DialogTests : IDisposable
    {
        private const string OldClut = @"D:\Effects\ikClut\ikClut.x";
        private const string NewClut = @"E:\MMD\Effects\ikClut\ikClut.x";
        private const string NewMiku = @"E:\MMD\Characters\Miku\miku.pmx";

        public DialogTests()
        {
            Strings.Use(Strings.English);
        }

        public void Dispose() => Strings.Use(Strings.English);

        private static RelocationSession Loaded(FakeFileOps disk)
        {
            var session = new RelocationSession(disk, Encoding.GetEncoding(932));
            session.AddProject(DanceStory.Pmm);
            session.AddProject(DanceStory.Emm);
            return session;
        }

        private static RelocationSession AllFixed()
        {
            RelocationSession session = Loaded(DanceStory.Disk());
            session.Fix(session.RowFor(OldClut), NewClut, FixedBy.You);
            session.Fix(session.RowFor(@"D:\Models\Miku\miku.pmx"), NewMiku, FixedBy.You);
            return session;
        }

        /// <summary>Presses a button of a dialog that is shown for the test, then closes it as Windows would.</summary>
        private static void Answer(Form dialog, Button button)
        {
            Windows.Press(button);
            dialog.Close();
            Application.DoEvents();
        }

        // ---- Messages and questions ------------------------------------------------------

        [Fact]
        public void A_message_has_one_button_and_a_question_has_two_in_the_programs_language()
        {
            Windows.Run(() =>
            {
                using (var message = new MessageDialog("No MMD projects (.pmm or .emm) were found there.", Severity.Info, yesNo: false))
                {
                    Windows.Show(message);
                    Assert.Equal("MMD Path Updater", message.Text);
                    Assert.Equal("OK", message.Yes.Text);
                    Assert.Null(message.No);
                    Assert.Same(message.Yes, message.AcceptButton);
                    Assert.Same(message.Yes, message.CancelButton);   // Esc closes it too
                    Windows.Shot(message, "20-message");
                    Answer(message, message.Yes);
                    Assert.Equal(DialogResult.OK, message.DialogResult);
                }

                Strings.Use(Strings.TraditionalChinese);
                using (var question = new MessageDialog(Strings.Get("Session.Restore"), Severity.Info, yesNo: true))
                {
                    Windows.Show(question);
                    Assert.Equal(Strings.Table(Strings.TraditionalChinese)["Common.Yes"], question.Yes.Text);
                    Assert.Equal(Strings.Table(Strings.TraditionalChinese)["Common.No"], question.No.Text);
                    Assert.Same(question.No, question.CancelButton);
                    Windows.Shot(question, "21-question-chinese");
                    Answer(question, question.No);
                    Assert.Equal(DialogResult.No, question.DialogResult);
                }
            });
        }

        [Fact]
        public void A_long_message_wraps_instead_of_growing_wider_than_the_screen()
        {
            Windows.Run(() =>
            {
                string text = string.Join(" ", Enumerable.Repeat("The location is too long for MMD to remember.", 12));
                using (var message = new MessageDialog(text, Severity.Error, yesNo: false))
                {
                    Windows.Show(message);
                    Assert.True(message.Width < Ui.Px(560), "The dialog is " + message.Width + " wide.");
                    Assert.True(message.Message.Height > message.Message.Font.Height * 3);
                    Assert.True(message.Yes.Bottom <= message.ClientSize.Height);
                }
            });
        }

        [Fact]
        public void The_confirmation_reports_the_answer_and_the_dont_ask_again_box()
        {
            Windows.Run(() =>
            {
                using (var dialog = new ConfirmDialog("Remove this project from the list?",
                           "dance.pmm\n\nThe fixes you chose for it will be forgotten.\nThe project file itself is not touched.", "Remove"))
                {
                    Windows.Show(dialog);
                    Assert.Equal("Remove", dialog.Go.Text);
                    Assert.Equal("Cancel", dialog.Cancel.Text);
                    Assert.Equal("Don't ask again", dialog.DontAsk.Text);
                    Assert.False(dialog.DontAskAgain);
                    Assert.True(dialog.Question.Font.Bold);
                    Windows.Shot(dialog, "22-confirm");

                    Windows.Press(dialog.DontAsk);
                    Answer(dialog, dialog.Go);
                    Assert.Equal(DialogResult.OK, dialog.DialogResult);
                    Assert.True(dialog.DontAskAgain);
                }

                using (var dialog = new ConfirmDialog("Delete this rule?", "Files already fixed stay fixed.", "Delete"))
                {
                    Windows.Show(dialog);
                    Answer(dialog, dialog.Cancel);
                    Assert.Equal(DialogResult.Cancel, dialog.DialogResult);
                }
            });
        }

        // ---- Which file is it? -----------------------------------------------------------

        [Fact]
        public void Candidates_are_marked_closest_only_when_that_says_something()
        {
            // Two fit better than the third: those two are marked.
            Assert.Equal(new[] { true, true, false }, CandidatesDialog.Closest(@"D:\Old\Shaders\full.fx", new[]
            {
                @"E:\MMD\Effects\Shaders\full.fx", @"E:\Copy\Shaders\full.fx", @"E:\MMD\Effects\ray\full.fx"
            }));

            // All fit equally well: a mark on every line would help nobody.
            Assert.Equal(new[] { false, false }, CandidatesDialog.Closest(@"D:\Old\full.fx", new[] { @"E:\A\full.fx", @"E:\B\full.fx" }));
            Assert.Equal(new[] { false }, CandidatesDialog.Closest(@"D:\Old\full.fx", new[] { @"E:\A\full.fx" }));
            Assert.Empty(CandidatesDialog.Closest(@"D:\Old\full.fx", new string[0]));
        }

        [Fact]
        public void The_list_of_candidates_answers_Use_Browse_or_Skip()
        {
            FakeFileOps disk = DanceStory.Disk();
            disk.RemoveFile(NewClut);
            disk.AddFiles(@"E:\Backup1\ikClut\ikClut.x", @"E:\Backup2\ikClut\ikClut.x", @"E:\Loose\ikClut.x");
            RelocationSession session = Loaded(disk);
            session.Search(new[] { @"E:\Backup1", @"E:\Backup2", @"E:\Loose" });
            PathRow row = session.RowFor(OldClut);
            Assert.Equal(RowStatus.NeedsChoice, row.Status);

            Windows.Run(() =>
            {
                using (var dialog = new CandidatesDialog(row))
                {
                    Windows.Show(dialog);
                    Assert.Equal("Which file is it?", dialog.Text);
                    Assert.Equal(OldClut, dialog.Old.Text);
                    Assert.Equal(3, dialog.List.Items.Count);
                    Assert.Equal(0, dialog.List.SelectedIndex);          // something sensible is already picked
                    Assert.Equal(2, dialog.List.Items.Cast<string>().Count(line => line.EndsWith("(closest match)")));
                    Assert.DoesNotContain("closest", dialog.List.Items.Cast<string>().Single(line => line.Contains("Loose")));
                    Windows.Shot(dialog, "23-candidates");

                    dialog.List.SelectedIndex = 1;
                    Answer(dialog, dialog.Use);
                    Assert.Equal(CandidateChoice.Use, dialog.Choice);
                    Assert.Equal(row.Candidates[1], dialog.ChosenFile);
                }

                using (var dialog = new CandidatesDialog(row))
                {
                    Windows.Show(dialog);
                    Answer(dialog, dialog.Browse);
                    Assert.Equal(CandidateChoice.Browse, dialog.Choice);
                    Assert.Null(dialog.ChosenFile);
                }

                using (var dialog = new CandidatesDialog(row))
                {
                    Windows.Show(dialog);
                    Answer(dialog, dialog.Skip);
                    Assert.Equal(CandidateChoice.Skip, dialog.Choice);
                }

                using (var dialog = new CandidatesDialog(row))
                {
                    Windows.Show(dialog);
                    dialog.Close();                                      // the X in the corner
                    Assert.Equal(CandidateChoice.Skip, dialog.Choice);
                }
            });
        }

        // ---- Preview ---------------------------------------------------------------------

        [Fact]
        public void The_preview_lists_every_change_under_its_project_in_two_levels_of_detail()
        {
            List<PreviewProject> preview = Preview.Build(AllFixed());
            var prompts = new FakePrompts();

            Windows.Run(() =>
            {
                using (var dialog = new PreviewDialog(preview, prompts))
                {
                    Windows.Show(dialog);
                    Assert.Equal("Preview: what will change", dialog.Text);
                    Assert.True(dialog.PerFile.Checked);

                    // One line per file: a heading for each project, then 4 and 6 different files.
                    Assert.Equal(2 + 4 + 6, dialog.Grid.Rows.Count);
                    Assert.Equal(@"C:\MMD\Projects\dance.pmm   -   4 locations", Windows.Cell(dialog.Grid, 0, 0));
                    Assert.Equal(new[] { "Model", @"D:\Models\Miku\miku.pmx", NewMiku, "1" },
                        Enumerable.Range(0, 4).Select(c => Windows.Cell(dialog.Grid, 1, c)));
                    Assert.Equal(@"C:\MMD\Projects\dance.emm   -   7 locations", Windows.Cell(dialog.Grid, 5, 0));
                    Assert.Contains("2", Enumerable.Range(6, 6).Select(r => Windows.Cell(dialog.Grid, r, 3)));   // full.fx, used twice
                    Assert.True(dialog.Grid.Columns["Places"].Visible);
                    Windows.Shot(dialog, "24-preview");

                    Windows.Press(dialog.CopyList);
                    Assert.Equal(Preview.AsText(preview, everyPlace: false), prompts.Clipboard);

                    // Every place: 4 and 7 lines, each named as MMD names it.
                    Windows.Press(dialog.PerPlace);
                    Assert.Equal(2 + 4 + 7, dialog.Grid.Rows.Count);
                    Assert.Equal("Model 1: Miku", Windows.Cell(dialog.Grid, 1, 0));
                    Assert.Contains("[Effect@LightMap] Pmd3", Enumerable.Range(6, 7).Select(r => Windows.Cell(dialog.Grid, r, 0)));
                    Assert.False(dialog.Grid.Columns["Places"].Visible);
                    Windows.Shot(dialog, "25-preview-every-place");

                    Windows.Press(dialog.CopyList);
                    Assert.Equal(Preview.AsText(preview, everyPlace: true), prompts.Clipboard);

                    Assert.Same(dialog.CloseButton, dialog.CancelButton);
                }
            });
        }

        [Fact]
        public void An_empty_preview_says_why_it_is_empty()
        {
            Windows.Run(() =>
            {
                using (var dialog = new PreviewDialog(new List<PreviewProject>(), new FakePrompts()))
                {
                    Windows.Show(dialog);
                    Assert.Equal(0, dialog.Grid.Rows.Count);
                    Assert.False(dialog.CopyList.Enabled);
                    Windows.Shot(dialog, "26-preview-empty");
                }
            });
        }

        // ---- Apply: the summary and the results ------------------------------------------

        [Fact]
        public void The_summary_names_the_projects_the_backup_folder_and_warns_when_MMD_is_running()
        {
            List<PreviewProject> preview = Preview.Build(AllFixed());
            var folders = new List<string> { @"C:\MMD\Projects\_MmdPathUpdater_backup" };

            Windows.Run(() =>
            {
                using (var dialog = new ApplyDialog(preview, folders, mmdRunning: false))
                {
                    Windows.Show(dialog);
                    Assert.Equal("Apply fixes", dialog.Text);
                    Assert.Equal("dance.pmm   -   4 locations to change" + Environment.NewLine
                                 + "dance.emm   -   7 locations to change", dialog.Projects.Text);
                    Assert.Equal(@"C:\MMD\Projects\_MmdPathUpdater_backup\", dialog.Backups.Text);
                    Assert.Equal(ScrollBars.None, dialog.Projects.ScrollBars);
                    Assert.Null(dialog.Warning);
                    Assert.Equal("Apply", dialog.Go.Text);
                    Windows.Shot(dialog, "27-apply-summary");

                    Windows.Press(dialog.DontAsk);
                    Answer(dialog, dialog.Go);
                    Assert.Equal(DialogResult.OK, dialog.DialogResult);
                    Assert.True(dialog.DontAskAgain);
                }

                using (var dialog = new ApplyDialog(preview, folders, mmdRunning: true))
                {
                    Windows.Show(dialog);
                    Assert.StartsWith("MMD is running.", dialog.Warning.Text);
                    Assert.EndsWith("Close MMD first.", dialog.Warning.Text);
                    Windows.Shot(dialog, "28-apply-summary-mmd-running");
                    Answer(dialog, dialog.Cancel);
                    Assert.Equal(DialogResult.Cancel, dialog.DialogResult);
                    Assert.False(dialog.DontAskAgain);
                }
            });
        }

        [Fact]
        public void A_summary_for_very_many_projects_stays_a_readable_size()
        {
            // Forty projects in forty folders.
            var disk = new FakeFileOps();
            var session = new RelocationSession(disk, Encoding.GetEncoding(932));
            for (int i = 0; i < 40; i++)
            {
                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Name = "Model", Path = @"D:\Models\model" + i + ".pmx" });
                disk.AddFile(@"C:\Projects\Scene" + i + @"\scene.pmm", pmm.Build());
                disk.AddFile(@"E:\Models\model" + i + ".pmx");
                session.AddProject(@"C:\Projects\Scene" + i + @"\scene.pmm");
            }

            session.Search(new[] { @"E:\Models" });
            List<PreviewProject> preview = Preview.Build(session);
            Assert.Equal(40, preview.Count);
            List<string> folders = preview.Select(p => SafeWriter.BackupRootFor(p.Project.FilePath)).ToList();

            Windows.Run(() =>
            {
                using (var dialog = new ApplyDialog(preview, folders, mmdRunning: true))
                {
                    Windows.Show(dialog);
                    Assert.Equal(40, dialog.Projects.Lines.Length);          // all of them, to scroll through
                    Assert.Equal(40, dialog.Backups.Lines.Length);
                    Assert.NotEqual(ScrollBars.None, dialog.Projects.ScrollBars & ScrollBars.Vertical);
                    Assert.True(dialog.Projects.ReadOnly && dialog.Backups.ReadOnly);
                    Assert.Same(dialog.Go, dialog.ActiveControl);            // so the list does not open with its text selected

                    // All forty are called scene.pmm, so each is shown with its folder; and one is "1 location".
                    Assert.StartsWith(@"C:\Projects\Scene0\scene.pmm   -   1 location to change" + Environment.NewLine, dialog.Projects.Text);
                    Assert.EndsWith(@"C:\Projects\Scene39\scene.pmm   -   1 location to change", dialog.Projects.Text);
                    Assert.True(dialog.Height < Ui.Px(680), "The summary is " + dialog.Height + " high.");
                    Windows.Shot(dialog, "29-apply-summary-many");
                }
            });
        }

        [Fact]
        public void The_results_offer_only_the_buttons_that_make_sense_and_report_which_was_pressed()
        {
            var results = new ResultList { Note = "Saved. 2 files still missing.", Details = "technical details" };
            results.Lines.Add(new ResultLine(Mark.Fixed, @"C:\MMD\Projects\dance.emm", "Updated and checked. Safe to open in MMD."));
            results.Lines.Add(new ResultLine(Mark.Missing, @"C:\MMD\Projects\dance.pmm",
                "Not changed: other software is using this file." + Environment.NewLine + "What to do: Close MMD, then press Try again."));
            results.OfferTryAgain = true;
            results.OfferUndo = true;
            var prompts = new FakePrompts();

            Windows.Run(() =>
            {
                using (var dialog = new ResultDialog(results, prompts))
                {
                    Windows.Show(dialog);
                    Assert.Equal("Results", dialog.Text);
                    // What did not work comes first, each kind under its own heading.
                    Assert.Equal(new[] { "Needs attention (1)", "dance.pmm", "No problems (1)", "dance.emm" },
                                 Enumerable.Range(0, dialog.Grid.RowCount).Select(r => Windows.Cell(dialog.Grid, r, 0)));
                    Assert.Equal(@"C:\MMD\Projects\dance.pmm", dialog.Grid[0, 1].ToolTipText);
                    Assert.Contains("What to do: Close MMD", Windows.Cell(dialog.Grid, 1, 1));
                    Assert.True(dialog.Grid.Rows[1].Height > dialog.Grid.Rows[3].Height);   // two lines of text are both shown
                    Assert.True(dialog.TryAgain.Visible && dialog.Undo.Visible && dialog.CopyDetails.Visible);
                    Assert.StartsWith("Saved. 2 files still missing.", dialog.Note.Text);
                    Assert.Null(dialog.Headline);
                    Windows.Shot(dialog, "30-results");

                    Windows.Press(dialog.CopyDetails);
                    Assert.Equal("technical details", prompts.Clipboard);

                    Answer(dialog, dialog.TryAgain);
                    Assert.Equal(AfterResults.TryAgain, dialog.Choice);
                }

                using (var dialog = new ResultDialog(results, prompts))
                {
                    Windows.Show(dialog);
                    Answer(dialog, dialog.Undo);
                    Assert.Equal(AfterResults.Undo, dialog.Choice);
                }

                // Everything went well: nothing to retry, nothing to report, just Close (and Undo).
                var fine = new ResultList { OfferUndo = true };
                fine.Lines.Add(new ResultLine(Mark.Fixed, @"C:\MMD\Projects\dance.pmm", "Updated and checked. Safe to open in MMD."));
                using (var dialog = new ResultDialog(fine, prompts))
                {
                    Windows.Show(dialog);
                    Assert.False(dialog.TryAgain.Visible);
                    Assert.False(dialog.CopyDetails.Visible);
                    Assert.True(dialog.Undo.Visible);
                    Assert.Null(dialog.Note);
                    Assert.Equal(1, dialog.Grid.RowCount);                                  // one kind only: no headings
                    Windows.Shot(dialog, "31-results-all-well");
                    Answer(dialog, dialog.CloseButton);
                    Assert.Equal(AfterResults.Close, dialog.Choice);
                }
            });
        }

        [Fact]
        public void Results_are_worded_from_what_saving_reported()
        {
            // Nothing saved because a problem was found while preparing.
            var stopped = new ApplyReport { Result = new ApplyResult { StoppedBeforeSaving = true } };
            var item = new ApplyItem(@"C:\MMD\Projects\dance.pmm", 4);
            item.Problems.Add(Problem.Error(ProblemCode.PathTooLong, @"E:\very\long\location.pmx"));
            stopped.Result.Items.Add(item);
            stopped.Result.Items.Add(new ApplyItem(@"C:\MMD\Projects\dance.emm", 7));

            ResultList list = ResultList.ForApply(stopped, new ActivityLog());

            Assert.Equal("Nothing was saved because of a problem.", list.Headline);
            Assert.Equal(Mark.Missing, list.Lines[0].Mark);
            Assert.StartsWith("This location is too long for MMD.", list.Lines[0].Text);
            Assert.Contains("What to do: Use shorter folder names", list.Lines[0].Text);
            Assert.Equal(Mark.Off, list.Lines[1].Mark);              // nothing wrong with it; it just was not saved
            Assert.Equal("Not changed.", list.Lines[1].Text);
            Assert.True(list.OfferTryAgain);
            Assert.False(list.OfferUndo);
            Assert.Null(list.Note);                                  // "Saved. ... still missing" would be untrue here
            Assert.NotNull(list.Details);
        }

        [Fact]
        public void A_project_updated_with_a_warning_counts_as_needing_attention()
        {
            var report = new ApplyReport { Result = new ApplyResult() };
            var fine = new ApplyItem(@"C:\MMD\Projects\dance.pmm", 4) { Outcome = ApplyOutcome.Updated };
            var warned = new ApplyItem(@"C:\MMD\Projects\dance.emm", 7) { Outcome = ApplyOutcome.Updated };
            warned.Problems.Add(Problem.Warning(ProblemCode.ChangedOutside, warned.FilePath));
            report.Result.Items.Add(fine);
            report.Result.Items.Add(warned);

            ResultList list = ResultList.ForApply(report, new ActivityLog());

            Assert.False(list.Lines[0].NeedsAttention);
            Assert.True(list.Lines[1].NeedsAttention);
        }

        // ---- The look --------------------------------------------------------------------

        [Fact]
        public void Every_mark_draws_something_and_no_two_look_alike()
        {
            var seen = new HashSet<string>();
            foreach (Mark mark in Enum.GetValues(typeof(Mark)))
            {
                if (mark == Mark.None) continue;
                Bitmap picture = Marks.Image(mark, 32);
                Assert.Equal(32, picture.Width);

                var ink = new StringBuilder();
                int painted = 0;
                for (int y = 0; y < 32; y += 2)
                    for (int x = 0; x < 32; x += 2)
                    {
                        Color pixel = picture.GetPixel(x, y);
                        if (pixel.A > 40) painted++;
                        ink.Append(pixel.A > 40 ? (char)('a' + (pixel.R / 64) + 4 * (pixel.G / 64)) : '.');
                    }

                Assert.True(painted > 8, mark + " is (nearly) empty.");
                Assert.True(seen.Add(ink.ToString()), mark + " looks like another mark.");
                Assert.Same(picture, Marks.Image(mark, 32));        // made once, then kept
            }
        }

        [Fact]
        public void Button_pictures_come_from_the_Windows_symbol_font_and_are_optional()
        {
            // On Windows 10 and 11 the font is there; on an older Windows the buttons show their words alone.
            if (Icons.FontName == null)
            {
                Assert.Null(Icons.Glyph(Icons.Save, Color.Black, 16));
                return;
            }

            using (Bitmap picture = Icons.Glyph(Icons.Save, Color.Black, 16))
            {
                int painted = 0;
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                        if (picture.GetPixel(x, y).A > 60) painted++;
                Assert.InRange(painted, 20, 230);                   // a drawing, not an empty or a filled square
            }

            // Every picture the program uses is drawn at every size a display setting can ask for.
            foreach (System.Reflection.FieldInfo field in typeof(Icons).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                if (!field.IsLiteral || field.FieldType != typeof(string)) continue;
                for (int size = 12; size <= 64; size++)
                {
                    using (Bitmap picture = Icons.Glyph((string)field.GetRawConstantValue(), Color.Black, size))
                    {
                        int painted = 0;
                        for (int y = 0; y < size; y++)
                            for (int x = 0; x < size; x++)
                                if (picture.GetPixel(x, y).A > 60) painted++;
                        Assert.True(painted >= size / 2 && painted < size * size * 9 / 10,
                            "The picture " + field.Name + " at size " + size + " has " + painted + " dots painted.");
                    }
                }
            }

            // On a button the picture carries empty room on its right, so the words do not touch it.
            using (Bitmap withGap = Icons.Glyph(Icons.Save, Color.Black, 16, 5))
            {
                Assert.Equal(new Size(21, 16), withGap.Size);
                for (int y = 0; y < 16; y++)
                    for (int x = 17; x < 21; x++)
                        Assert.Equal(0, withGap.GetPixel(x, y).A);
            }

            using (Button button = Ui.Button(Icons.Save))
                Assert.Equal(Ui.Px(16) + Ui.IconGap, button.Image.Width);

            Assert.Null(Icons.Glyph("", Color.Black, 16));
            Assert.Null(Icons.Glyph(Icons.Save, Color.Black, 0));
        }

        [Fact]
        public void Tooltips_are_wrapped_to_a_readable_width_in_both_scripts()
        {
            string english = Ui.Wrap(Strings.Table(Strings.English)["Tip.Files.Status"], 40);
            Assert.All(english.Split(new[] { Environment.NewLine }, StringSplitOptions.None), line => Assert.True(line.Length <= 40, line));
            Assert.Equal(Strings.Table(Strings.English)["Tip.Files.Status"], english.Replace(Environment.NewLine, " "));

            // Chinese has no blanks to break at, and each character is twice as wide.
            string chinese = Ui.Wrap(Strings.Table(Strings.TraditionalChinese)["Tip.Files.Status"], 40);
            Assert.All(chinese.Split(new[] { Environment.NewLine }, StringSplitOptions.None), line => Assert.True(line.Length <= 22, line));
            Assert.Equal(Strings.Table(Strings.TraditionalChinese)["Tip.Files.Status"].Replace(" ", ""),
                chinese.Replace(Environment.NewLine, "").Replace(" ", ""));   // nothing lost but the blanks at line ends

            Assert.Equal("", Ui.Wrap(null));
            Assert.Equal("a" + Environment.NewLine + "b", Ui.Wrap("a\nb"));
        }

        [Theory]
        [InlineData(Strings.English)]
        [InlineData(Strings.TraditionalChinese)]
        [InlineData(Strings.Japanese)]
        public void The_kinds_of_file_offered_in_a_file_dialog_are_written_the_way_Windows_wants(string language)
        {
            // Windows refuses a list of file kinds that is not in pairs of "words|pattern": better found here than by a user.
            Strings.Use(language);
            Windows.Run(() =>
            {
                using (var dialog = new OpenFileDialog())
                {
                    dialog.Filter = Strings.Get("Dialog.AddFiles.Filter");
                    Assert.Contains("*.pmm", dialog.Filter);
                    dialog.Filter = Strings.Get("Dialog.Locate.Filter", ".pmx");
                    Assert.EndsWith("|*.*", dialog.Filter);
                    Assert.Equal(4, dialog.Filter.Split('|').Length);
                }
            });
        }

        [Fact]
        public void The_folder_dialog_can_be_prepared_on_this_Windows()
        {
            // Shown only by a person; here it is created, set up and released, which is where it could fail.
            Windows.Run(() =>
            {
                object dialog = FolderPicker.Prepare("Choose a folder to search for the missing files", Path.GetTempPath());
                Assert.NotNull(dialog);
                Marshal.ReleaseComObject(dialog);

                // A starting folder that is gone, or is not even a possible name, is simply not used.
                // Several at once: the part of Windows' dialog that lists them answers "nothing chosen yet".
                object many = FolderPicker.Prepare("Choose folders", null, many: true);
                Assert.ThrowsAny<Exception>(() => FolderPicker.Chosen(many));
                System.Runtime.InteropServices.Marshal.ReleaseComObject(many);

                object nowhere = FolderPicker.Prepare("Title", Path.Combine(Path.GetTempPath(), "no-such-folder-" + Guid.NewGuid().ToString("N")));
                Assert.NotNull(nowhere);
                Marshal.ReleaseComObject(nowhere);
                nowhere = FolderPicker.Prepare("Title", Path.GetTempPath() + "not|a*name?");
                Assert.NotNull(nowhere);
                Marshal.ReleaseComObject(nowhere);
            });
        }
    }
}
