using System;
using System.Drawing;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// "Clean up backups...": which backups to delete. Says how many files and how much room
    /// each choice is about, and that Undo goes on working.
    /// </summary>
    internal sealed class CleanupDialog : DialogBase
    {
        private const int TextWidth = 480;

        public CleanupDialog(BackupCleanup plan)
        {
            Text = Strings.Get("Cleanup.Title");

            TableLayoutPanel table = Ui.Table(1, 0);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Intro = Paragraph(Strings.Get("Cleanup.Intro"), width: TextWidth);
            Add(table, Intro);

            Older = Choice("Cleanup.Older");
            Add(table, Older);
            OlderNote = Note(plan, CleanupMode.OlderOnly, "Cleanup.Older.Note");
            Add(table, OlderNote);
            All = Choice("Cleanup.All");
            Add(table, All);
            AllNote = Note(plan, CleanupMode.AllButLastUpdate, "Cleanup.All.Note");
            Add(table, AllNote);

            // The careful choice is the one already made, unless there is nothing older.
            Older.Enabled = plan.Count(CleanupMode.OlderOnly) > 0;
            Older.Checked = Older.Enabled;
            All.Checked = !Older.Enabled;

            Bin = Paragraph(Strings.Get("Cleanup.Bin"), width: TextWidth);
            Add(table, Bin);

            Go = DialogButton(Strings.Get("Cleanup.Go"), DialogResult.OK, Icons.Delete);
            Stop = DialogButton(Strings.Get("Common.Cancel"), DialogResult.Cancel);
            Add(table, ButtonRow(Go, Stop));

            CancelButton = Stop;
            FitToContents(table);
        }

        public CleanupMode Mode => All.Checked ? CleanupMode.AllButLastUpdate : CleanupMode.OlderOnly;

        internal Label Intro { get; }

        internal RadioButton Older { get; }

        internal Label OlderNote { get; }

        internal RadioButton All { get; }

        internal Label AllNote { get; }

        internal Label Bin { get; }

        internal Button Go { get; }

        internal Button Stop { get; }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Stop.Select(); // Enter pressed without reading deletes nothing
        }

        private static void Add(TableLayoutPanel table, Control control)
        {
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(control, 0, table.RowCount++);
        }

        private static RadioButton Choice(string key)
        {
            return new RadioButton
            {
                Text = Strings.Get(key),
                AutoSize = true,
                Font = Ui.Bold,
                Margin = Padding.Empty,
                UseMnemonic = false
            };
        }

        /// <summary>What a choice does, under it and level with its name.</summary>
        private static Label Note(BackupCleanup plan, CleanupMode mode, string key)
        {
            int count = plan.Count(mode);
            string text = count == 0 ? Strings.Get("Cleanup.None") : Strings.Get(key, count, BackupCleanup.Megabytes(plan.Size(mode)));
            Label label = Paragraph(text, width: TextWidth - 20);
            label.Margin = new Padding(Ui.Px(18), 0, 0, Ui.Px(8));
            return label;
        }
    }
}
