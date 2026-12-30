using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// "Update database now...": shows which items in MMD Credit Manager's database have moved
    /// and asks how to update it: add only, or tidy up. Applying fixes does it without asking,
    /// when that is ticked.
    /// </summary>
    internal sealed class CreditDialog : DialogBase
    {
        private const int Width560 = 560;
        private const int Rows = 8; // more than this scroll

        /// <param name="usual">The way chosen in Settings: it is already picked, as far as there is something to do that way.</param>
        public CreditDialog(CreditPlan plan, CreditMode usual = CreditMode.AddOnly)
        {
            Text = Strings.Get("Settings.Credits");

            TableLayoutPanel table = Ui.Table(1, 0);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            Intro = Paragraph(Strings.Get("Credits.Intro", plan.Moves.Count), width: Width560);
            Add(table, Intro);

            Items = ScrollList(plan.Moves.Select(m => m.Name + "   \u2192   " + m.NewFolder).ToList(),
                               Strings.Get("Credits.Intro", plan.Moves.Count), Width560, Rows);
            Add(table, Items);

            AddOnly = Choice("Credits.Add");
            Add(table, AddOnly);
            AddNote = Under(Strings.Get("Credits.Add.Note", plan.ToAdd));
            Add(table, AddNote);
            Tidy = Choice("Credits.Tidy");
            Add(table, Tidy);
            TidyNote = Under(Strings.Get("Credits.Tidy.Note", plan.ToAdd, plan.ToRemove));
            Add(table, TidyNote);

            // With nothing to add, only tidying is left; and the other way round.
            AddOnly.Enabled = plan.ToAdd > 0;
            Tidy.Enabled = plan.ToRemove > 0;
            Tidy.Checked = Tidy.Enabled && (usual == CreditMode.Tidy || !AddOnly.Enabled);
            AddOnly.Checked = !Tidy.Checked;

            if (plan.NotFound > 0)
            {
                NotFound = Paragraph(Strings.Get("Credits.NotFound", plan.NotFound), width: Width560);
                Add(table, NotFound);
            }

            if (plan.NotChecked.Count > 0)
            {
                NotChecked = Paragraph(Strings.Get("Credits.NotChecked", plan.NotChecked.Count), width: Width560);
                Add(table, NotChecked);
            }

            Add(table, Paragraph(Strings.Get("Credits.Backup"), width: Width560));

            if (plan.ManagerRunning)
            {
                Warning = Paragraph(Strings.Get("Credits.Running"), width: 520);
                Add(table, Marked(Mark.Problem, Warning));
            }

            Go = DialogButton(Strings.Get("Credits.Go"), DialogResult.OK, Icons.Save);
            Later = DialogButton(Strings.Get("Credits.Later"), DialogResult.Cancel);
            Add(table, ButtonRow(Go, Later));

            AcceptButton = Go;
            CancelButton = Later;
            FitToContents(table);
        }

        public CreditMode Mode => Tidy.Checked ? CreditMode.Tidy : CreditMode.AddOnly;

        internal Label Intro { get; }

        internal TextBox Items { get; }

        internal RadioButton AddOnly { get; }

        internal Label AddNote { get; }

        internal RadioButton Tidy { get; }

        internal Label TidyNote { get; }

        /// <summary>How many entries are left alone because their folder cannot be found. Null when there are none.</summary>
        internal Label NotFound { get; }

        /// <summary>How many entries are left alone because they are on a server, which is never opened. Null when there are none.</summary>
        internal Label NotChecked { get; }

        /// <summary>The "MMD Credit Manager is open" warning. Null when it is not.</summary>
        internal Label Warning { get; }

        internal Button Go { get; }

        internal Button Later { get; }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Go.Select(); // not the list, which would show all its text as selected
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
        private static Label Under(string text)
        {
            Label label = Paragraph(text, width: Width560 - 20);
            label.Margin = new Padding(Ui.Px(18), 0, 0, Ui.Px(8));
            return label;
        }
    }
}
