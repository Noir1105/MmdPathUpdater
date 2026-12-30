using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The summary shown before saving: which projects will be updated, where their
    /// safe copies go, and a warning if MMD (or MMD Credit Manager) is running.
    /// </summary>
    internal sealed class ApplyDialog : DialogBase
    {
        private const int ProjectRows = 10; // more than this scroll
        private const int BackupRows = 5;

        public ApplyDialog(List<PreviewProject> preview, List<string> backupFolders, bool mmdRunning, bool managerRunning = false)
        {
            Text = Strings.Get("Apply.Title");
            preview = preview ?? new List<PreviewProject>();
            backupFolders = backupFolders ?? new List<string>();

            TableLayoutPanel table = Ui.Table(1, 8);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 8; i++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            table.Controls.Add(Paragraph(Strings.Get("Apply.Intro", preview.Count), width: 560), 0, 0);

            Projects = ScrollList(preview.Select(p => Strings.Get("Apply.Line", NameFor(p, preview), p.Locations)).ToList(),
                                  Strings.Get("Apply.Intro", preview.Count), 560, ProjectRows);
            table.Controls.Add(Projects, 0, 1);

            table.Controls.Add(Paragraph(Strings.Get("Apply.Backup"), width: 560), 0, 2);

            Backups = ScrollList(backupFolders.Select(f => f.TrimEnd('\\') + "\\").ToList(), Strings.Get("Apply.Backup"), 560, BackupRows);
            table.Controls.Add(Backups, 0, 3);

            if (mmdRunning)
            {
                var running = Problem.Warning(ProblemCode.MmdRunning, "");
                Warning = Paragraph(Strings.Say(running) + Environment.NewLine + Strings.WhatToDo(running), width: 520);
                table.Controls.Add(Marked(Mark.Problem, Warning), 0, 4);
            }

            if (managerRunning)
            {
                ManagerWarning = Paragraph(Strings.Get("Credits.Running"), width: 520);
                table.Controls.Add(Marked(Mark.Problem, ManagerWarning), 0, 5);
            }

            DontAsk = new CheckBox
            {
                Text = Strings.Get("Confirm.DontAsk"),
                AutoSize = true,
                Margin = new Padding(0, Ui.Px(4), 0, 0),
                UseMnemonic = false
            };
            table.Controls.Add(DontAsk, 0, 6);
            Tips.SetToolTip(DontAsk, Ui.Wrap(Strings.Get("Apply.DontAsk.Tip")));

            Go = DialogButton(Strings.Get("Apply.Go"), DialogResult.OK, Icons.Save);
            Cancel = DialogButton(Strings.Get("Common.Cancel"), DialogResult.Cancel);
            table.Controls.Add(ButtonRow(Go, Cancel), 0, 7);

            AcceptButton = Go;
            CancelButton = Cancel;
            FitToContents(table);
        }

        public bool DontAskAgain => DontAsk.Checked;

        internal TextBox Projects { get; }

        internal TextBox Backups { get; }

        /// <summary>The "MMD is running" warning. Null when MMD is not running.</summary>
        internal Label Warning { get; }

        /// <summary>The "MMD Credit Manager is open" warning. Null when it is not, or does not matter.</summary>
        internal Label ManagerWarning { get; }

        internal CheckBox DontAsk { get; }

        internal Button Go { get; }

        internal Button Cancel { get; }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Go.Select(); // not the first list, which would show all its text as selected
        }

        /// <summary>A project's file name; its whole location when another project in the list has the same name.</summary>
        private static string NameFor(PreviewProject project, List<PreviewProject> all)
        {
            string name = project.FileName;
            bool shared = all.Count(p => string.Equals(p.FileName, name, StringComparison.OrdinalIgnoreCase)) > 1;
            return shared ? project.FilePath : name;
        }
    }

    /// <summary>One line of the results: a mark, what it is about, and what happened in plain words.</summary>
    internal sealed class ResultLine
    {
        public ResultLine(Mark mark, string path, string text)
        {
            Mark = mark;
            Path = path ?? "";
            Text = text ?? "";
        }

        public Mark Mark { get; }

        /// <summary>The project file the line is about.</summary>
        public string Path { get; }

        public string FileName => PathText.FileName(Path);

        public string Text { get; }

        /// <summary>False when all is well: updated, put back, or nothing had to be done.</summary>
        public bool NeedsAttention => Mark != Mark.Fixed && Mark != Mark.Ok && Mark != Mark.Off && Mark != Mark.Info;
    }

    /// <summary>What the results dialog shows. Built from what saving, or putting back, reported.</summary>
    internal sealed class ResultList
    {
        public string Title { get; set; } = Strings.Get("Result.Title");

        /// <summary>A sentence above the list. Null for none.</summary>
        public string Headline { get; set; }

        public List<ResultLine> Lines { get; } = new List<ResultLine>();

        /// <summary>A sentence under the list. Null for none.</summary>
        public string Note { get; set; }

        public bool OfferTryAgain { get; set; }

        public bool OfferUndo { get; set; }

        /// <summary>What "Copy details" copies, for a bug report. Null when nothing went wrong.</summary>
        public string Details { get; set; }

        /// <summary>The results of "Apply fixes".</summary>
        public static ResultList ForApply(ApplyReport report, ActivityLog log)
        {
            var list = new ResultList();
            ApplyResult result = report.Result;
            bool trouble = false;

            foreach (ApplyItem item in result.Items)
            {
                Mark mark;
                if (item.Outcome == ApplyOutcome.Updated) mark = MarkOfUpdated(item);
                else if (item.Outcome == ApplyOutcome.NotChanged) mark = item.Problems.Count == 0 ? Mark.Off : Mark.Missing;
                else mark = Mark.Problem;

                trouble |= item.Outcome != ApplyOutcome.Updated;
                list.Lines.Add(new ResultLine(mark, item.FilePath, Explain(item, item.Outcome == ApplyOutcome.Updated)));
            }

            trouble |= list.AddCredits(report);

            foreach (Problem problem in result.Problems.Concat(report.Warnings))
            {
                trouble |= problem.Severity != Severity.Info;
                list.Lines.Add(new ResultLine(Marks.For(problem.Severity), problem.Subject, Sentence(problem)));
            }

            if (result.StoppedBeforeSaving) list.Headline = Strings.Get("Result.NothingSaved");

            if (report.AnythingSaved && report.StillMissing > 0)
            {
                var still = Problem.Info(ProblemCode.StillMissing, "", null, report.StillMissing);
                list.Note = Sentence(still);
            }

            list.OfferTryAgain = result.StoppedBeforeSaving || result.Items.Any(i => i.Outcome == ApplyOutcome.NotChanged && i.Problems.Count > 0)
                                 || result.Items.Any(i => i.Outcome == ApplyOutcome.PutBack)
                                 || report.Credits.Any(CanTryAgain);
            list.OfferUndo = report.AnythingSaved;
            if (trouble && log != null) list.Details = log.AsText(true);
            return list;
        }

        /// <summary>The lists of MMD Credit Manager. True when one of them could not be updated.</summary>
        private bool AddCredits(ApplyReport report)
        {
            Lines.AddRange(report.Credits.Select(LineFor));
            return report.Credits.Any(c => c.Unfinished);
        }

        private static bool CanTryAgain(CreditResult credits)
            => credits.Unfinished && (credits.Item == null || credits.Item.Outcome != ApplyOutcome.NeedsHelp);

        /// <summary>The results of "Finish updating" after an interruption: what became of each file of that update.</summary>
        public static ResultList ForFinish(ApplyReport report, ActivityLog log)
        {
            ApplyResult result = report.Result;
            var list = new ResultList();
            bool trouble = false;
            foreach (ApplyItem item in result.Items)
            {
                bool updated = item.Outcome == ApplyOutcome.Updated;
                trouble |= !updated;
                list.Lines.Add(new ResultLine(updated ? MarkOfUpdated(item) : Mark.Problem, item.FilePath, Explain(item, updated)));
            }

            trouble |= list.AddCredits(report);

            foreach (Problem problem in result.Problems)
            {
                trouble |= problem.Severity != Severity.Info;
                list.Lines.Add(new ResultLine(Marks.For(problem.Severity), problem.Subject, Sentence(problem)));
            }

            // While something is left to do the update is not closed yet, so there is nothing to undo either.
            list.OfferTryAgain = result.Unfinished || report.Credits.Any(CanTryAgain);
            list.OfferUndo = !result.Unfinished && report.AnythingSaved;
            if (trouble && log != null) list.Details = log.AsText(true);
            return list;
        }

        /// <summary>The results of "Undo": shown only when some original could not be put back.</summary>
        public static ResultList ForUndo(ApplyResult result, ActivityLog log)
        {
            var list = new ResultList();
            foreach (ApplyItem item in result.Items)
            {
                bool back = item.Problems.Count == 0; // put back just now, or already the original
                Mark mark = back ? Mark.Fixed : item.Problems.Any(p => p.Severity == Severity.Error) ? Mark.Missing : Mark.Problem;
                list.Lines.Add(new ResultLine(mark, item.FilePath,
                    back ? Strings.Of(ApplyOutcome.PutBack) : Explain(item, false)));
            }

            list.OfferTryAgain = result.Items.Any(i => i.Problems.Count > 0 && i.Outcome != ApplyOutcome.NeedsHelp && !i.LeftOnServer && !i.Dropped);
            if (log != null) list.Details = log.AsText(true);
            return list;
        }

        private static ResultLine LineFor(CreditResult credits)
        {
            var notes = new List<string>(); // what was left alone, and why
            if (credits.Lost > 0)
            {
                notes.Add(Strings.Get("Result.Credits.Lost", credits.Lost));
                notes.Add(Strings.Get("Common.WhatToDo", Strings.Get("Result.Credits.Lost.Do")));
            }

            if (credits.NotFound > 0 && !(credits.IsDatabase && credits.Updated)) notes.Add(Strings.Get("Credits.NotFound", credits.NotFound));
            if (credits.NotChecked > 0) notes.Add(Strings.Get("Credits.NotChecked", credits.NotChecked));

            if (credits.NothingToDo)
                return new ResultLine(credits.NotChecked > 0 ? Mark.Info : Mark.Ok, credits.File,
                    string.Join(Environment.NewLine, new[] { Strings.Get("Credits.Status.Ok") }.Concat(notes)));
            if (credits.Item == null && credits.State == CreditState.Ready)
                return new ResultLine(Mark.Missing, credits.File, string.Join(Environment.NewLine, notes));
            if (credits.Item == null) // it could not even be read
                return new ResultLine(Mark.Missing, credits.File, Strings.Get(credits.State == CreditState.CannotRead ? "Credits.CannotRead"
                    : credits.IsDatabase ? "Credits.NoList" : "Credits.Status.Gone"));
            if (!credits.Updated) return LineFor(credits.Item);
            string text = Strings.Get(credits.IsDatabase ? "Result.Credits.Database" : "Result.Credits.Project", credits.Changed, credits.Removed);
            return new ResultLine(credits.Lost > 0 ? Mark.Problem : MarkOfUpdated(credits.Item), credits.File,
                string.Join(Environment.NewLine, new[] { text }.Concat(credits.Item.Problems.Select(Sentence)).Concat(notes)));
        }

        /// <summary>A list of MMD Credit Manager that could not be updated.</summary>
        private static ResultLine LineFor(ApplyItem item)
        {
            // Most often that program is open. The usual advice, "close MMD", would be of no help here.
            bool busy = item.Problems.Any(p => p.Code == ProblemCode.FileInUse || p.Code == ProblemCode.ChangedOutside);
            string text = busy
                ? Strings.Get("Credits.Busy") + Environment.NewLine + Strings.Get("Common.WhatToDo", Strings.Get("Credits.Busy.Do"))
                : Explain(item, false);
            return new ResultLine(item.Outcome == ApplyOutcome.NotChanged ? Mark.Missing : Mark.Problem, item.FilePath, text);
        }

        /// <summary>Shown only when "Update database now..." could not update it.</summary>
        public static ResultList ForCredits(ApplyItem item, ActivityLog log)
        {
            var list = new ResultList { OfferTryAgain = item.Outcome != ApplyOutcome.NeedsHelp };
            list.Lines.Add(LineFor(item));
            if (log != null) list.Details = log.AsText(true);
            return list;
        }

        /// <summary>Updated, but with a warning the user should read? Then it does not belong among the ones that are fine.</summary>
        private static Mark MarkOfUpdated(ApplyItem item)
            => item.Problems.Any(p => p.Severity != Severity.Info) ? Mark.Problem : Mark.Fixed;

        private static string Explain(ApplyItem item, bool sayOutcome)
        {
            var parts = new List<string>();
            if (sayOutcome || item.Problems.Count == 0) parts.Add(Strings.Of(item.Outcome));
            foreach (Problem problem in item.Problems) parts.Add(Sentence(problem));
            return string.Join(Environment.NewLine, parts);
        }

        /// <summary>A problem as the user reads it: what happened, then what to do.</summary>
        internal static string Sentence(Problem problem)
        {
            string action = Strings.WhatToDo(problem);
            return Strings.Say(problem) + (action.Length == 0 ? "" : Environment.NewLine + Strings.Get("Common.WhatToDo", action));
        }
    }

    /// <summary>"Results": what happened to each project, and what to do about anything that did not work.</summary>
    internal sealed class ResultDialog : DialogBase
    {
        private readonly ResultList _results;
        private readonly IPrompts _prompts;
        private readonly Label _copied;

        public ResultDialog(ResultList results, IPrompts prompts)
        {
            _results = results ?? new ResultList();
            _prompts = prompts;

            Text = _results.Title;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = new Size(Ui.Px(520), Ui.Px(260));

            TableLayoutPanel table = Ui.Table(1, 4);
            table.Dock = DockStyle.Fill;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            if (!string.IsNullOrEmpty(_results.Headline))
            {
                Headline = Paragraph(_results.Headline, bold: true, width: 700);
                table.Controls.Add(Headline, 0, 0);
            }

            // ---- one line per project ---------------------------------------------------
            Grid = Grids.New(_results.Title);
            Grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            Grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            Grid.DefaultCellStyle.SelectionBackColor = SystemColors.Window;   // a list to read, not to pick from
            Grid.DefaultCellStyle.SelectionForeColor = SystemColors.WindowText;
            Grid.DefaultCellStyle.Padding = new Padding(Ui.Px(2), Ui.Px(5), Ui.Px(2), Ui.Px(5));
            Grids.Head(Grids.Column(Grid, "File", 200), Strings.Get("Result.Col.File"), "");
            Grids.Head(Grids.Column(Grid, "What", 300, fill: 100), Strings.Get("Result.Col.What"), "");
            Grid.CellPainting += PaintCell;

            // What needs the user comes first. Headings only when there is something of both kinds.
            List<ResultLine> attention = _results.Lines.Where(l => l.NeedsAttention).ToList();
            List<ResultLine> fine = _results.Lines.Where(l => !l.NeedsAttention).ToList();
            bool headings = attention.Count > 0 && fine.Count > 0;
            AddGroup(headings ? "Result.Group.Attention" : null, attention);
            AddGroup(headings ? "Result.Group.Fine" : null, fine);

            table.Controls.Add(Grid, 0, 1);

            if (!string.IsNullOrEmpty(_results.Note))
            {
                Note = Paragraph(_results.Note, width: 640);
                TableLayoutPanel note = Marked(Mark.Info, Note, 20);
                note.Margin = new Padding(0, Ui.Px(10), 0, 0);
                table.Controls.Add(note, 0, 2);
            }

            // ---- buttons ----------------------------------------------------------------
            TableLayoutPanel bottom = Ui.Table(3, 1);
            bottom.AutoSize = true;
            bottom.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bottom.Dock = DockStyle.Fill;
            bottom.Margin = new Padding(0, Ui.Px(12), 0, 0);
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            CopyDetails = Ui.Button(Icons.Copy);
            CopyDetails.Text = Strings.Get("Common.CopyDetails");
            CopyDetails.Visible = !string.IsNullOrEmpty(_results.Details);
            CopyDetails.Click += (s, e) => Copy();
            bottom.Controls.Add(CopyDetails, 0, 0);

            _copied = Ui.Middle(Ui.Label(quiet: true));
            bottom.Controls.Add(_copied, 1, 0);

            TryAgain = DialogButton(Strings.Get("Result.TryAgain"), DialogResult.Retry, Icons.Reload);
            TryAgain.Visible = _results.OfferTryAgain;
            Undo = DialogButton(Strings.Get("Result.Undo"), DialogResult.Abort, Icons.Undo);
            Undo.Visible = _results.OfferUndo;
            CloseButton = DialogButton(Strings.Get("Common.Close"), DialogResult.Cancel);
            FlowLayoutPanel buttons = ButtonRow(TryAgain, Undo, CloseButton);
            buttons.Margin = Padding.Empty;
            bottom.Controls.Add(buttons, 2, 0);
            table.Controls.Add(bottom, 0, 3);

            Controls.Add(table);
            AcceptButton = CloseButton;
            CancelButton = CloseButton;

            // Tall enough for a handful of projects without scrolling; the user can make it larger.
            int lines = _results.Lines.Sum(l => 1 + l.Text.Count(c => c == '\n')) + (headings ? 2 : 0);
            int height = Ui.Px(170) + Math.Min(Math.Max(lines, 3), 14) * (Ui.Font.Height + Ui.Px(8))
                         + (Headline == null ? 0 : Ui.Px(30)) + (Note == null ? 0 : Ui.Px(56));
            ClientSize = new Size(Ui.Px(760), height);
        }

        /// <summary>What the user asked for when closing the dialog.</summary>
        public AfterResults Choice { get; private set; } = AfterResults.Close;

        internal DataGridView Grid { get; }

        internal Label Headline { get; }

        internal Label Note { get; }

        internal Button CopyDetails { get; }

        internal Button TryAgain { get; }

        internal Button Undo { get; }

        internal Button CloseButton { get; }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Grid.ClearSelection();
            CloseButton.Select();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Choice = DialogResult == DialogResult.Retry ? AfterResults.TryAgain
                   : DialogResult == DialogResult.Abort ? AfterResults.Undo
                   : AfterResults.Close;
            base.OnFormClosing(e);
        }

        private void AddGroup(string heading, List<ResultLine> lines)
        {
            if (heading != null)
            {
                DataGridViewRow row = Grid.Rows[Grid.Rows.Add(Strings.Get(heading, lines.Count), "")];
                row.DefaultCellStyle.Font = Ui.Bold;
                row.DefaultCellStyle.BackColor = SystemColors.Control;
                row.DefaultCellStyle.SelectionBackColor = SystemColors.Control;
            }

            foreach (ResultLine line in lines)
            {
                DataGridViewRow row = Grid.Rows[Grid.Rows.Add(line.FileName, line.Text)];
                row.Tag = line;
                row.Cells[0].ToolTipText = line.Path;
            }
        }

        private void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
            if (Grid.Rows[e.RowIndex].Tag is ResultLine line) Grids.PaintMarked(e, line.Mark, line.FileName, Ui.Bold);
        }

        private void Copy()
        {
            bool done = _prompts != null && _prompts.Copy(_results.Details);
            _copied.Text = done ? Strings.Get("Common.DetailsCopied") : "";
        }
    }
}
