using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// "Add a folder rule" and "Edit folder rule": the two folders of a rule.
    ///
    ///   Files used to be under:   [ C:\Old\Effects            v ]      (the list offers the folders
    ///   They are now under:       [ E:\MMD\Effects              ] [Browse...]   of files still missing)
    ///   Example:  C:\Old\Effects  is now  E:\MMD\Effects
    ///                                              [OK] [Cancel]
    ///
    /// OK does not close the dialog while a folder is empty or both are the same; it
    /// says what is wrong instead. Whether a rule like this already exists is decided
    /// by the caller, which knows the other rules.
    /// </summary>
    internal sealed class RuleDialog : DialogBase
    {
        private readonly TableLayoutPanel _problemRow;

        public RuleDialog(string title, string oldFolder, string newFolder, IList<string> knownOldFolders)
        {
            Text = title;
            int width = Ui.Px(460);

            TableLayoutPanel table = Ui.Table(2, 7);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 7; i++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            OldLabel = Paragraph(Strings.Get("RuleEdit.Old"));
            OldLabel.Margin = new Padding(0, 0, 0, Ui.Px(3));
            table.Controls.Add(OldLabel, 0, 0);

            Old = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDown,
                Width = width,
                MaxDropDownItems = 14,
                Margin = Padding.Empty,
                AccessibleName = Strings.Get("RuleEdit.Old")
            };
            int widest = width;
            foreach (string folder in knownOldFolders ?? new string[0])
            {
                if (string.IsNullOrWhiteSpace(folder)) continue;
                Old.Items.Add(folder);
                widest = Math.Max(widest, TextRenderer.MeasureText(folder, Ui.Font).Width + Ui.Px(28));
            }

            Old.DropDownWidth = Math.Min(widest, Ui.Px(900));
            Old.Text = oldFolder ?? "";
            table.Controls.Add(Old, 0, 1);

            NewLabel = Paragraph(Strings.Get("RuleEdit.New"));
            NewLabel.Margin = new Padding(0, Ui.Px(12), 0, Ui.Px(3));
            table.Controls.Add(NewLabel, 0, 2);

            New = new TextBox
            {
                Width = width,
                Margin = Padding.Empty,
                Anchor = AnchorStyles.Left,
                Text = newFolder ?? "",
                AccessibleName = Strings.Get("RuleEdit.New")
            };
            table.Controls.Add(New, 0, 3);

            Browse = Ui.Button(Icons.Browse);
            Browse.Text = Strings.Get("Common.Browse");
            Browse.Margin = new Padding(Ui.Gap, 0, 0, 0);
            Browse.Anchor = AnchorStyles.Left;
            Browse.Click += (s, e) => BrowseForNew();
            table.Controls.Add(Browse, 1, 3);

            Example = Ui.Label(quiet: true);
            Example.Text = Strings.Get("RuleEdit.Example");
            Example.Margin = new Padding(0, Ui.Px(10), 0, 0);
            table.Controls.Add(Example, 0, 4);
            table.SetColumnSpan(Example, 2);

            // What is wrong with what was typed; only there after OK was pressed on something unusable.
            Problem = Ui.Label();
            _problemRow = Marked(Mark.Problem, Problem, 16);
            _problemRow.Margin = new Padding(0, Ui.Px(10), 0, 0);
            _problemRow.Visible = false;
            table.Controls.Add(_problemRow, 0, 5);
            table.SetColumnSpan(_problemRow, 2);

            OK = DialogButton(Strings.Get("Common.OK"), DialogResult.OK, Icons.Accept);
            Cancel = DialogButton(Strings.Get("Common.Cancel"), DialogResult.Cancel);
            OK.Click += (s, e) =>
            {
                if (Usable) return;
                Problem.Text = OnServer ? ResultList.Sentence(MmdPathUpdater.Text.Problem.Error(ProblemCode.NetworkPlace, NewFolder)) : Strings.Get("RuleEdit.Invalid");
                _problemRow.Visible = true;
                DialogResult = DialogResult.None; // stays open
                (Tidy(Old.Text).Length == 0 ? (Control)Old : New).Select();
            };
            FlowLayoutPanel buttons = ButtonRow(OK, Cancel);
            table.Controls.Add(buttons, 0, 6);
            table.SetColumnSpan(buttons, 2);

            foreach (Control control in new Control[] { OldLabel, Old })
                Tips.SetToolTip(control, Ui.Wrap(Strings.Get("RuleEdit.OldTip")));
            foreach (Control control in new Control[] { NewLabel, New, Browse })
                Tips.SetToolTip(control, Ui.Wrap(Strings.Get("RuleEdit.NewTip")));

            AcceptButton = OK;
            CancelButton = Cancel;
            FitToContents(table);
        }

        /// <summary>How "Browse..." asks for a folder: given where to start, returns the folder or null.</summary>
        public Func<string, string> PickFolder { get; set; }

        /// <summary>The old folder as typed, without blanks around it.</summary>
        public string OldFolder => Old.Text.Trim(' ', '\t');

        public string NewFolder => New.Text.Trim(' ', '\t');

        internal Label OldLabel { get; }

        internal ComboBox Old { get; }

        internal Label NewLabel { get; }

        internal TextBox New { get; }

        internal Button Browse { get; }

        internal Label Example { get; }

        internal Label Problem { get; }

        internal bool ProblemShown => _problemRow.Visible;

        internal Button OK { get; }

        internal Button Cancel { get; }

        /// <summary>The new folder is on a server, which this program never opens. See <see cref="NetworkPlaces"/>.</summary>
        private bool OnServer => !NetworkPlaces.MayLookAt(NewFolder);

        /// <summary>True when both folders are filled in, they differ, and the new one can be used.</summary>
        internal bool Usable
        {
            get
            {
                string from = Tidy(Old.Text), to = Tidy(New.Text);
                return from.Length > 0 && to.Length > 0 && !OnServer && !PathText.Same(from, to);
            }
        }

        private static string Tidy(string typed) => PathText.Normalize(typed);

        private void BrowseForNew()
        {
            if (PickFolder == null) return;
            string picked = PickFolder(NewFolder.Length == 0 ? null : NewFolder);
            if (string.IsNullOrEmpty(picked)) return;
            New.Text = picked;
            New.Select();
            New.SelectionStart = New.TextLength;
        }
    }
}
