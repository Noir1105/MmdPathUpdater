using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>What every dialog of the program has in common.</summary>
    internal class DialogBase : Form
    {
        protected readonly ToolTip Tips = Ui.Tips();

        protected DialogBase()
        {
            Font = Ui.Font;
            AutoScaleMode = AutoScaleMode.None;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowIcon = false;
            Padding = new Padding(Ui.Edge);
            Text = AppInfo.Name;
        }

        /// <summary>For the tests: show the dialog without taking the keyboard away from whoever has it.</summary>
        internal bool Quiet { get; set; }

        protected override bool ShowWithoutActivation => Quiet;

        /// <summary>Makes the dialog as large as its contents need, and no larger.</summary>
        protected void FitToContents(Control contents)
        {
            contents.Dock = DockStyle.Fill;
            Controls.Add(contents);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
        }

        /// <summary>The row of buttons at the bottom right, in the order given.</summary>
        protected static FlowLayoutPanel ButtonRow(params Control[] buttons)
        {
            FlowLayoutPanel row = Ui.Row();
            row.Anchor = AnchorStyles.Right;
            row.Margin = new Padding(0, Ui.Px(14), 0, 0);
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Margin = new Padding(i == 0 ? 0 : Ui.Gap, 0, 0, 0);
                row.Controls.Add(buttons[i]);
            }

            return row;
        }

        protected static Button DialogButton(string text, DialogResult result, string glyph = null)
        {
            Button button = Ui.Button(glyph);
            button.Text = text;
            button.DialogResult = result;
            button.MinimumSize = new Size(Ui.Px(88), Ui.Px(28));
            return button;
        }

        /// <summary>Text that wraps at a comfortable reading width.</summary>
        protected static Label Paragraph(string text, bool bold = false, int width = 440)
        {
            Label label = Ui.Label(bold);
            label.Text = text;
            label.MaximumSize = new Size(Ui.Px(width), 0);
            label.Margin = new Padding(0, 0, 0, Ui.Px(8));
            return label;
        }

        /// <summary>
        /// Lines of text in a box that is as high as they need, up to a number of rows, and
        /// scrolls beyond that. So everything can be read however much there is.
        /// </summary>
        protected static TextBox ScrollList(IList<string> lines, string name, int width, int rows)
        {
            var box = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                WordWrap = false,
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.WindowText,
                Font = Ui.Font,
                Width = Ui.Px(width),
                Margin = new Padding(0, 0, 0, Ui.Px(12)),
                AccessibleName = name,
                Text = string.Join(Environment.NewLine, lines)
            };

            bool tall = lines.Count > rows;
            int room = box.Width - Ui.Px(12) - (tall ? SystemInformation.VerticalScrollBarWidth : 0);
            bool wide = lines.Any(l => TextRenderer.MeasureText(l, box.Font).Width > room);
            box.ScrollBars = tall ? (wide ? ScrollBars.Both : ScrollBars.Vertical) : (wide ? ScrollBars.Horizontal : ScrollBars.None);
            box.Height = Math.Max(1, Math.Min(lines.Count, rows)) * box.Font.Height + Ui.Px(8)
                         + (wide ? SystemInformation.HorizontalScrollBarHeight : 0);
            return box;
        }

        /// <summary>Where in a text the list goes.</summary>
        internal const string ListHere = "\v";

        /// <summary>
        /// A text, with a list that scrolls in the place marked <see cref="ListHere"/>: however many
        /// lines there are, all of them can be read, and the dialog stays small.
        /// </summary>
        /// <param name="first">The words before the list, or all of them without one.</param>
        /// <param name="box">The list. Null without one.</param>
        protected static Control Story(string text, IList<string> list, out Label first, out TextBox box)
        {
            box = null;
            string[] parts = text.Split(new[] { ListHere }, StringSplitOptions.None);
            first = Paragraph(parts[0].Trim());
            if (list == null || parts.Length < 2) return first;

            TableLayoutPanel story = Ui.Table(1, 3);
            story.AutoSize = true;
            story.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            story.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 3; i++) story.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            story.Controls.Add(first, 0, 0);
            box = ScrollList(list, first.Text, 440, 8);
            story.Controls.Add(box, 0, 1);
            if (parts[1].Trim().Length > 0) story.Controls.Add(Paragraph(parts[1].Trim()), 0, 2);
            return story;
        }

        /// <summary>A mark with words beside it. The two are centred on each other, whether it is one line or several.</summary>
        protected static TableLayoutPanel Marked(Mark mark, Label text, int size = 24)
        {
            TableLayoutPanel row = Ui.Table(2, 1);
            row.AutoSize = true;
            row.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            row.Margin = new Padding(0, 0, 0, Ui.Px(8));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            PictureBox picture = Ui.Middle(Picture(mark, size));
            picture.Margin = new Padding(0, 0, Ui.Px(8), 0);
            Ui.Middle(text).Margin = Padding.Empty;
            row.Controls.Add(picture, 0, 0);
            row.Controls.Add(text, 1, 0);
            return row;
        }

        protected static PictureBox Picture(Mark mark, int size = 32)
        {
            return new PictureBox
            {
                Image = Marks.Image(mark, Ui.Px(size)),
                SizeMode = PictureBoxSizeMode.AutoSize,
                Margin = new Padding(0, 0, Ui.Px(12), 0)
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Tips.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A plain message, or a yes/no question. Used instead of Windows' own message
    /// box so that the buttons are in the program's language, not Windows'.
    /// </summary>
    internal sealed class MessageDialog : DialogBase
    {
        private readonly Button _usual; // what Enter does

        public MessageDialog(string text, Severity level, bool yesNo, IList<string> list = null, bool careful = false)
        {
            TableLayoutPanel table = Ui.Table(2, 2);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            table.Controls.Add(Picture(yesNo ? Mark.Choose : Marks.For(level)), 0, 0);
            Control story = Story(text, list, out Label message, out TextBox box);
            Message = message;
            Message.MinimumSize = new Size(Ui.Px(220), Ui.Px(32)); // as high as the picture, so that a single line is level with it
            List = box;
            table.Controls.Add(story, 1, 0);

            FlowLayoutPanel buttons;
            if (yesNo)
            {
                Yes = DialogButton(Strings.Get("Common.Yes"), DialogResult.Yes);
                No = DialogButton(Strings.Get("Common.No"), DialogResult.No);
                buttons = ButtonRow(Yes, No);
                _usual = careful ? No : Yes;
                CancelButton = No;
            }
            else
            {
                Yes = DialogButton(Strings.Get("Common.OK"), DialogResult.OK);
                buttons = ButtonRow(Yes);
                _usual = Yes;
                CancelButton = Yes;
            }

            AcceptButton = _usual;

            table.Controls.Add(buttons, 0, 1);
            table.SetColumnSpan(buttons, 2);
            FitToContents(table);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _usual.Select(); // Enter presses the button the user is on, whatever AcceptButton says
        }

        internal Label Message { get; }

        /// <summary>The list in the middle of the text. Null when there is none.</summary>
        internal TextBox List { get; }

        /// <summary>"Yes", or "OK" on a plain message.</summary>
        internal Button Yes { get; }

        internal Button No { get; }
    }

    /// <summary>
    /// "Are you sure?", asked before something that a slip of the mouse should not
    /// start. Ticking "Don't ask again" switches the question off; Settings can
    /// switch it back on.
    /// </summary>
    internal sealed class ConfirmDialog : DialogBase
    {
        public ConfirmDialog(string title, string text, string go, IList<string> list = null)
        {
            TableLayoutPanel table = Ui.Table(2, 4);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 4; i++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            PictureBox picture = Picture(Mark.Choose);
            table.Controls.Add(picture, 0, 0);
            table.SetRowSpan(picture, 2);

            Question = Paragraph(title, bold: true);
            Question.MinimumSize = new Size(Ui.Px(260), 0);
            table.Controls.Add(Question, 1, 0);

            table.Controls.Add(Story(text, list, out Label explanation, out TextBox box), 1, 1);
            Explanation = explanation;
            List = box;

            DontAsk = new CheckBox
            {
                Text = Strings.Get("Confirm.DontAsk"),
                AutoSize = true,
                Margin = new Padding(0, Ui.Px(6), 0, 0),
                UseMnemonic = false
            };
            table.Controls.Add(DontAsk, 1, 2);

            Go = DialogButton(go, DialogResult.OK);
            Cancel = DialogButton(Strings.Get("Common.Cancel"), DialogResult.Cancel);
            FlowLayoutPanel buttons = ButtonRow(Go, Cancel);
            table.Controls.Add(buttons, 0, 3);
            table.SetColumnSpan(buttons, 2);

            AcceptButton = Go;
            CancelButton = Cancel;
            FitToContents(table);
        }

        public bool DontAskAgain => DontAsk.Checked;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (List != null) Go.Select(); // not the list, which would show all its text as selected
        }

        /// <summary>The list in the middle of the text. Null when there is none.</summary>
        internal TextBox List { get; }

        internal Label Question { get; }

        internal Label Explanation { get; }

        internal CheckBox DontAsk { get; }

        internal Button Go { get; }

        internal Button Cancel { get; }
    }
}
