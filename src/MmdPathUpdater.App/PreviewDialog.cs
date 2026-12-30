using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// "Preview": every change that "Apply fixes" would make, project by project,
    /// to look over before anything is saved. Nothing can be changed from here.
    /// </summary>
    internal sealed class PreviewDialog : DialogBase
    {
        private readonly List<PreviewProject> _preview;
        private readonly IPrompts _prompts;
        private readonly Label _copied;

        public PreviewDialog(List<PreviewProject> preview, IPrompts prompts)
        {
            _preview = preview ?? new List<PreviewProject>();
            _prompts = prompts;

            Text = Strings.Get("Preview.Title");
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            ClientSize = new Size(Ui.Px(980), Ui.Px(540));
            MinimumSize = new Size(Ui.Px(620), Ui.Px(320));

            TableLayoutPanel table = Ui.Table(1, 3);
            table.Dock = DockStyle.Fill;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // ---- what is shown ----------------------------------------------------------
            TableLayoutPanel top = Ui.Table(2, 1);
            top.AutoSize = true;
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            top.Dock = DockStyle.Fill;
            top.Margin = new Padding(0, 0, 0, Ui.Px(8));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Label intro = Ui.Middle(Ui.Label());
            intro.Text = Strings.Get("Preview.Total", Preview.TotalLocations(_preview), _preview.Count)
                         + "  " + Strings.Get("Preview.Intro");
            top.Controls.Add(intro, 0, 0);

            FlowLayoutPanel show = Ui.Row();
            show.Anchor = AnchorStyles.Right;
            Label showLabel = Ui.Middle(Ui.Label());
            showLabel.Text = Strings.Get("Preview.Show");
            PerFile = Radio(Strings.Get("Preview.PerFile"), true);
            PerPlace = Radio(Strings.Get("Preview.PerPlace"), false);
            show.Controls.Add(showLabel);
            show.Controls.Add(PerFile);
            show.Controls.Add(PerPlace);
            top.Controls.Add(show, 1, 0);
            table.Controls.Add(top, 0, 0);

            // ---- the list ---------------------------------------------------------------
            Grid = Grids.New(Strings.Get("Preview.Title"));
            Grids.Head(Grids.Column(Grid, "Where", 190), Strings.Get("Preview.Col.Where"));
            Grids.Head(Grids.Column(Grid, "Old", 300, fill: 50), Strings.Get("Preview.Col.Old"), Strings.Get("Tip.Files.Old"));
            Grids.Head(Grids.Column(Grid, "New", 300, fill: 50), Strings.Get("Preview.Col.New"));
            Grids.Head(Grids.Column(Grid, "Places", 64, number: true), Strings.Get("Preview.Col.Places"), Strings.Get("Tip.Files.Used"));
            Grid.CellPainting += PaintCell;
            Grid.RowPostPaint += PaintHeading;
            Grid.Paint += (s, e) => Grids.PaintHint(Grid, e, Strings.Get("Preview.Empty"));
            table.Controls.Add(Grid, 0, 1);

            // ---- buttons ----------------------------------------------------------------
            TableLayoutPanel bottom = Ui.Table(3, 1);
            bottom.AutoSize = true;
            bottom.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bottom.Dock = DockStyle.Fill;
            bottom.Margin = new Padding(0, Ui.Px(10), 0, 0);
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            CopyList = Ui.Button(Icons.Copy);
            CopyList.Text = Strings.Get("Preview.Copy");
            CopyList.Enabled = _preview.Count > 0;
            CopyList.Click += (s, e) => Copy();
            bottom.Controls.Add(CopyList, 0, 0);

            _copied = Ui.Middle(Ui.Label(quiet: true));
            bottom.Controls.Add(_copied, 1, 0);

            CloseButton = DialogButton(Strings.Get("Common.Close"), DialogResult.Cancel);
            CloseButton.Margin = Padding.Empty;
            bottom.Controls.Add(CloseButton, 2, 0);
            table.Controls.Add(bottom, 0, 2);

            Controls.Add(table);
            AcceptButton = CloseButton;
            CancelButton = CloseButton;

            PerFile.CheckedChanged += (s, e) =>
            {
                if (PerFile.Checked) Fill();
            };
            PerPlace.CheckedChanged += (s, e) =>
            {
                if (PerPlace.Checked) Fill();
            };
            Fill();
        }

        internal DataGridView Grid { get; }

        internal RadioButton PerFile { get; }

        internal RadioButton PerPlace { get; }

        internal Button CopyList { get; }

        internal Button CloseButton { get; }

        /// <summary>The text the Copy button puts on the clipboard: the list as it is shown.</summary>
        internal string AsText() => Preview.AsText(_preview, PerPlace.Checked);

        private static RadioButton Radio(string text, bool on)
        {
            return new RadioButton
            {
                Text = text,
                AutoSize = true,
                Checked = on,
                Margin = new Padding(Ui.Px(4), 0, Ui.Px(6), 0),
                Anchor = AnchorStyles.Left,
                UseMnemonic = false
            };
        }

        private void Fill()
        {
            bool everyPlace = PerPlace.Checked;
            Grid.SuspendLayout();
            Grid.Rows.Clear();
            Grid.Columns["Places"].Visible = !everyPlace;

            foreach (PreviewProject project in _preview)
            {
                // A line for the project itself; the lines under it are its changes.
                int heading = Grid.Rows.Add(Strings.Get("Preview.Project", project.FilePath, project.Locations), "", "", "");
                Grid.Rows[heading].Tag = project;
                Grid.Rows[heading].DefaultCellStyle.BackColor = SystemColors.Control;
                Grid.Rows[heading].DefaultCellStyle.SelectionBackColor = SystemColors.Control;
                Grid.Rows[heading].DefaultCellStyle.SelectionForeColor = SystemColors.ControlText;

                foreach (PreviewLine line in everyPlace ? project.PerPlace : project.PerFile)
                    Grid.Rows.Add(line.Where, line.Old, line.New, line.Places);
            }

            Grid.ResumeLayout();
            Grid.ClearSelection();
            _copied.Text = "";
        }

        private void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            if (Grid.Rows[e.RowIndex].Tag is PreviewProject)
            {
                // The words are drawn across the whole row afterwards (see PaintHeading).
                e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);
                e.Handled = true;
                return;
            }

            if (e.ColumnIndex == 1 || e.ColumnIndex == 2) Grids.PaintLocation(e, e.Value as string);
        }

        private void PaintHeading(object sender, DataGridViewRowPostPaintEventArgs e)
        {
            if (!(Grid.Rows[e.RowIndex].Tag is PreviewProject)) return;

            Rectangle room = e.RowBounds;
            room.X += Ui.Px(6) - Grid.HorizontalScrollingOffset;
            room.Width = Math.Max(Grid.ClientSize.Width, Grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible)) - Ui.Px(12);
            room.Height -= 1;
            TextRenderer.DrawText(e.Graphics, Grids.Shorten(Grid.Rows[e.RowIndex].Cells[0].Value as string), Ui.Bold, room, SystemColors.ControlText,
                TextFormatFlags.PathEllipsis | TextFormatFlags.VerticalCenter | TextFormatFlags.Left
                | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        private void Copy()
        {
            bool done = _prompts != null && _prompts.Copy(AsText());
            _copied.Text = done ? Strings.Get("Preview.Copied") : "";
        }
    }
}
