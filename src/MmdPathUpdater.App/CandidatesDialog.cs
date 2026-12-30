using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// "Which file is it?" Shown for a file whose name was found in several places
    /// that fit equally well, so the program will not guess.
    /// </summary>
    internal sealed class CandidatesDialog : DialogBase
    {
        private readonly List<string> _files;

        public CandidatesDialog(PathRow row)
        {
            string folder = row.IsFolder ? ".Folder" : "";
            Text = Strings.Get("Choose.Title" + folder);
            _files = row.Candidates.ToList();

            TableLayoutPanel table = Ui.Table(1, 5);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 5; i++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label used = Paragraph(Strings.Get("Choose.Used"), width: 640);
            used.Margin = new Padding(0, 0, 0, Ui.Px(2));
            table.Controls.Add(used, 0, 0);

            Old = Paragraph(row.OriginalPath, bold: true, width: 640);
            Old.Margin = new Padding(0, 0, 0, Ui.Px(12));
            table.Controls.Add(Old, 0, 1);

            table.Controls.Add(Paragraph(Strings.Get("Choose.Several" + folder), width: 640), 0, 2);

            List = new ListBox
            {
                IntegralHeight = false,
                HorizontalScrollbar = true,
                Width = Ui.Px(640),
                Height = (Math.Min(Math.Max(_files.Count, 3), 10) + 1) * (Ui.Font.Height + Ui.Px(3)),
                Margin = Padding.Empty,
                AccessibleName = Strings.Get("Choose.Several" + folder)
            };

            bool[] closest = Closest(row.OriginalPath, _files);
            int widest = 0;
            for (int i = 0; i < _files.Count; i++)
            {
                string line = _files[i] + (closest[i] ? "      (" + Strings.Get("Choose.Closest") + ")" : "");
                List.Items.Add(line);
                widest = Math.Max(widest, TextRenderer.MeasureText(line, Ui.Font).Width);
            }

            List.HorizontalExtent = widest + Ui.Px(8);
            if (List.Items.Count > 0) List.SelectedIndex = 0;
            List.DoubleClick += (s, e) =>
            {
                if (List.SelectedIndex >= 0) Use.PerformClick();
            };
            List.SelectedIndexChanged += (s, e) => Use.Enabled = List.SelectedIndex >= 0;
            table.Controls.Add(List, 0, 3);

            Use = DialogButton(Strings.Get("Choose.Use" + folder), DialogResult.OK, Icons.Accept);
            Browse = DialogButton(Strings.Get("Common.Browse"), DialogResult.Retry, Icons.Browse);
            Skip = DialogButton(Strings.Get("Choose.Skip"), DialogResult.Cancel);
            Use.Enabled = List.SelectedIndex >= 0;
            table.Controls.Add(ButtonRow(Use, Browse, Skip), 0, 4);

            AcceptButton = Use;
            CancelButton = Skip;
            FitToContents(table);
        }

        /// <summary>What the user decided. Skip until the dialog is closed with another answer.</summary>
        public CandidateChoice Choice { get; private set; } = CandidateChoice.Skip;

        /// <summary>The file picked from the list, when <see cref="Choice"/> is Use.</summary>
        public string ChosenFile { get; private set; }

        internal Label Old { get; }

        internal ListBox List { get; }

        internal Button Use { get; }

        internal Button Browse { get; }

        internal Button Skip { get; }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK && List.SelectedIndex >= 0)
            {
                Choice = CandidateChoice.Use;
                ChosenFile = _files[List.SelectedIndex];
            }
            else if (DialogResult == DialogResult.Retry)
            {
                Choice = CandidateChoice.Browse;
            }
            else
            {
                Choice = CandidateChoice.Skip;
            }

            base.OnFormClosing(e);
        }

        /// <summary>
        /// Marks the candidates whose folders look most like the old location. None is
        /// marked when they all fit equally well, because then the mark would say nothing.
        /// </summary>
        internal static bool[] Closest(string oldLocation, IList<string> candidates)
        {
            string[] old = PathText.Split(oldLocation);
            int[] score = candidates.Select(c => PathText.MatchingTrailingParts(old, PathText.Split(c))).ToArray();
            var marked = new bool[score.Length];
            if (score.Length < 2) return marked;

            int best = score.Max();
            if (score.All(s => s == best)) return marked;
            for (int i = 0; i < score.Length; i++) marked[i] = score[i] == best;
            return marked;
        }
    }
}
