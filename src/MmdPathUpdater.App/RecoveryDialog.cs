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
    /// "Welcome back": shown at start when the program (or the PC) stopped while it
    /// was updating projects.
    ///
    ///   (i)  The software closed in the middle of an update.
    ///        Nothing is lost: every file has a backup.
    ///
    ///        v  dance.pmm    already updated
    ///        -  dance.emm    not updated yet
    ///
    ///        [Finish updating]  [Restore the originals]  [Decide later]
    ///
    /// Closing the dialog any other way means "Decide later": nothing is changed and
    /// the question comes back next time.
    /// </summary>
    internal sealed class RecoveryDialog : DialogBase
    {
        private const int Rows = 12;

        public RecoveryDialog(List<JournalStatus> states)
        {
            Text = Strings.Get("Recovery.Title");
            states = states ?? new List<JournalStatus>();

            TableLayoutPanel table = Ui.Table(2, 3);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 3; i++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            table.Controls.Add(Picture(Mark.Info), 0, 0);
            Intro = Paragraph(Strings.Get("Recovery.Intro"), width: 520);
            Intro.MinimumSize = new Size(Ui.Px(380), 0);
            table.Controls.Add(Intro, 1, 0);

            // ---- one line per project ---------------------------------------------------
            Files = Grids.New(Intro.Text);
            Files.ColumnHeadersVisible = false;
            Files.Dock = DockStyle.None;
            Files.CellBorderStyle = DataGridViewCellBorderStyle.None;
            Files.Margin = new Padding(0, Ui.Px(6), 0, 0);
            DataGridViewColumn name = Grids.Column(Files, "file", 120), state = Grids.Column(Files, "state", 120);
            foreach (JournalStatus status in states)
            {
                DataGridViewRow row = Files.Rows[Files.Rows.Add(PathText.FileName(status.Entry.File), Say(status))];
                row.Tag = status.Entry.OnServer ? Mark.Unknown : MarkFor(status.State);
                row.Cells[0].ToolTipText = status.Entry.File;
            }

            Files.CellPainting += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex == 0) Grids.PaintMarked(e, (Mark)Files.Rows[e.RowIndex].Tag, (string)e.Value, Ui.Bold);
            };

            // As large as the files need, up to a number of rows; beyond that it scrolls.
            name.Width = Math.Min(Ui.Px(300), Widest(states.Select(s => PathText.FileName(s.Entry.File)), Ui.Bold) + Ui.Px(50));
            state.Width = Widest(states.Select(Say), Ui.Font) + Ui.Px(24);
            int scrollBar = states.Count > Rows ? SystemInformation.VerticalScrollBarWidth : 0;
            int width = Math.Max(Ui.Px(380), name.Width + state.Width + scrollBar + 2);
            state.Width = width - name.Width - scrollBar - 2;
            Files.Size = new Size(width, Math.Min(states.Count, Rows) * Files.RowTemplate.Height + 2);
            Files.Visible = states.Count > 0;
            table.Controls.Add(Files, 1, 1);

            // ---- buttons ----------------------------------------------------------------
            Finish = DialogButton(Strings.Get("Recovery.Finish"), DialogResult.Yes, Icons.Save);
            PutBack = DialogButton(Strings.Get("Recovery.PutBack"), DialogResult.No, Icons.Undo);
            Later = DialogButton(Strings.Get("Recovery.Later"), DialogResult.Cancel);
            FlowLayoutPanel buttons = ButtonRow(Finish, PutBack, Later);
            buttons.Margin = new Padding(0, Ui.Px(18), 0, 0);
            table.Controls.Add(buttons, 0, 2);
            table.SetColumnSpan(buttons, 2);

            // Enter and Esc both mean "Decide later": neither may change a file by accident.
            CancelButton = Later;
            FitToContents(table);
        }

        /// <summary>What the user decided. Later until the dialog is closed with another answer.</summary>
        public RecoveryChoice Choice { get; private set; } = RecoveryChoice.Later;

        internal Label Intro { get; }

        /// <summary>The list: a mark with the file's name, and its state per row.</summary>
        internal DataGridView Files { get; }

        internal Button Finish { get; }

        internal Button PutBack { get; }

        internal Button Later { get; }

        /// <summary>The state in words. Nobody looked at a file on a server, so nothing is claimed about it.</summary>
        private static string Say(JournalStatus status) => status.Entry.OnServer ? Strings.Get("Recovery.OnServer") : Strings.Of(status.State);

        internal static Mark MarkFor(FileState state)
        {
            switch (state)
            {
                case FileState.Updated: return Mark.Fixed;
                case FileState.Original: return Mark.Off;
                default: return Mark.Problem;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Files.ClearSelection();
            Later.Select();
        }

        private static int Widest(IEnumerable<string> texts, Font font)
            => texts.Select(t => TextRenderer.MeasureText(t, font).Width).DefaultIfEmpty(0).Max();

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Choice = DialogResult == DialogResult.Yes ? RecoveryChoice.Finish
                   : DialogResult == DialogResult.No ? RecoveryChoice.PutBack
                   : RecoveryChoice.Later;
            base.OnFormClosing(e);
        }
    }
}
