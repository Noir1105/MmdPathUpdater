using System;
using System.Drawing;
using System.Windows.Forms;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The last thing the program shows when it has to close because of an error
    /// nobody foresaw: a calm message that says
    /// what this means for the user's files and what to do, and a button that copies
    /// the technical details for a bug report. The details themselves are not shown.
    /// </summary>
    internal sealed class CrashDialog : DialogBase
    {
        private readonly string _details;
        private readonly Func<string, bool> _copy;
        private readonly Label _copied;

        /// <param name="copy">Puts text on the clipboard; false when Windows would not take it.</param>
        public CrashDialog(string text, string details, Func<string, bool> copy)
        {
            _details = details ?? "";
            _copy = copy;

            // The main window may be gone or frozen: this one stands on its own.
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            ShowIcon = true;
            Icon = AppIcon.Get();

            TableLayoutPanel table = Ui.Table(2, 2);
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            table.Controls.Add(Picture(Mark.Problem), 0, 0);
            Message = Paragraph(text, width: 480);
            Message.MinimumSize = new Size(Ui.Px(320), Ui.Px(32));
            table.Controls.Add(Message, 1, 0);

            TableLayoutPanel bottom = Ui.Table(3, 1);
            bottom.AutoSize = true;
            bottom.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bottom.Dock = DockStyle.Fill;
            bottom.Margin = new Padding(0, Ui.Px(14), 0, 0);
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            CopyDetails = Ui.Button(Icons.Copy);
            CopyDetails.Text = Strings.Get("Common.CopyDetails");
            CopyDetails.Visible = _details.Length > 0 && _copy != null;
            CopyDetails.Click += (s, e) => _copied.Text = _copy(_details) ? Strings.Get("Preview.Copied") : "";
            bottom.Controls.Add(CopyDetails, 0, 0);

            _copied = Ui.Middle(Ui.Label(quiet: true));
            bottom.Controls.Add(_copied, 1, 0);

            CloseButton = DialogButton(Strings.Get("Common.Close"), DialogResult.Cancel);
            CloseButton.Margin = Padding.Empty;
            CloseButton.Anchor = AnchorStyles.Right;
            bottom.Controls.Add(CloseButton, 2, 0);

            table.Controls.Add(bottom, 0, 1);
            table.SetColumnSpan(bottom, 2);

            AcceptButton = CloseButton;
            CancelButton = CloseButton;
            FitToContents(table);
        }

        internal Label Message { get; }

        internal Button CopyDetails { get; }

        internal Button CloseButton { get; }

        /// <summary>What the line next to "Copy details" says: empty until the details were copied.</summary>
        internal string CopiedNote => _copied.Text;
    }
}
