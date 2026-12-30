using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The Help screen: topics on the left, the chosen topic on
    /// the right. The words come from the same text tables as the rest of the program
    /// (<see cref="Strings.HelpText"/>), so Help is always in the language in use and
    /// never says something different from the screens it explains.
    ///
    /// A topic is plain text. It is laid out line by line:
    ///
    ///   a line in capitals, or in 【 】          --> a heading (bold)
    ///   lines indented, with columns of blanks  --> a small drawing: letters of equal width, never wrapped
    ///                                               (indented lines right under it belong to it)
    ///   other indented lines                    --> ordinary text, set in from the left
    ///   in "What the marks mean" and "Messages":
    ///   a line followed by an indented one      --> the thing being explained (bold; with its mark, if it has one)
    ///   an empty line                           --> some room
    ///
    /// The About topic shows, under the name, version and author, the licence and
    /// buttons to open the project page and to check for a newer version. "Report a problem" has, under its first lines, the buttons
    /// that open the report form and copy what is worth pasting into it.
    /// </summary>
    internal sealed class HelpTab : UserControl
    {
        private const string MarksTopic = "Marks", MessagesTopic = "Messages", ReportTopic = "Report", AboutTopic = "About";

        private readonly Shell _shell;
        private readonly ToolTip _tips = Ui.Tips();
        private readonly Label _topicsTitle;
        private readonly ScrollPage _page;
        private readonly FlowLayoutPanel _flow;
        private readonly Font _titleFont;
        private readonly List<KeyValuePair<Label, int>> _wrapped = new List<KeyValuePair<Label, int>>(); // text that wraps, and how far it is set in
        private Font _drawingFont;
        private string _drawingFontFor;
        private bool _filling;

        public HelpTab(Shell shell)
        {
            _shell = shell;
            Font = Ui.Font;
            Dock = DockStyle.Fill;
            Padding = new Padding(Ui.Edge);
            _titleFont = new Font(Ui.Font.FontFamily, Ui.Font.SizeInPoints + 4f, FontStyle.Bold);

            _topicsTitle = Ui.Label(bold: true);
            _topicsTitle.Margin = new Padding(0, 0, 0, Ui.Px(6));

            Topics = new ListBox
            {
                IntegralHeight = false,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ItemHeight = Ui.Font.Height + Ui.Px(8),
                DrawMode = DrawMode.OwnerDrawFixed // only to give the lines some air
            };
            Topics.DrawItem += DrawTopic;
            Topics.SelectedIndexChanged += (s, e) =>
            {
                if (!_filling && Topics.SelectedIndex >= 0) ShowTopic(Strings.HelpTopics[Topics.SelectedIndex]);
            };

            _flow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Location = Point.Empty,
                Margin = Padding.Empty,
                Padding = new Padding(Ui.Px(18), Ui.Px(14), Ui.Px(18), Ui.Px(18)),
                BackColor = SystemColors.Window
            };
            _flow.Click += (s, e) => _page.Select();

            _page = new ScrollPage
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(Ui.Px(10), 0, 0, 0),
                TabStop = true
            };
            _page.Controls.Add(_flow);
            _page.SizeChanged += (s, e) => Fit();

            TableLayoutPanel left = Ui.Table(1, 2);
            left.Dock = DockStyle.Fill;
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.Controls.Add(_topicsTitle, 0, 0);
            left.Controls.Add(Topics, 0, 1);

            TableLayoutPanel root = Ui.Table(2, 1);
            root.Dock = DockStyle.Fill;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.Px(230)));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(left, 0, 0);
            root.Controls.Add(_page, 1, 0);
            Controls.Add(root);

            _shell.BusyChanged += UpdateButtons;
            ApplyTexts();
        }

        // ---- For the main window and the tests ------------------------------------------

        internal ListBox Topics { get; }

        /// <summary>The topic on the right: one of <see cref="Strings.HelpTopics"/>.</summary>
        internal string Topic { get; private set; } = Strings.HelpTopics[0];

        /// <summary>The page: everything shown for the topic, from top to bottom.</summary>
        internal Control Page => _flow;

        /// <summary>The panel the page scrolls in.</summary>
        internal Control PageWindow => _page;

        /// <summary>"Project page" on the About topic. Null on other topics and while there is no such page.</summary>
        internal Button ProjectPageButton { get; private set; }

        /// <summary>"Check for updates" on the About topic. Null on other topics and while there is nowhere to ask.</summary>
        internal Button CheckUpdates { get; private set; }

        /// <summary>The buttons of "Report a problem". Null on other topics.</summary>
        internal Button OpenForm { get; private set; }

        internal Button CopyVersions { get; private set; }

        internal Button CopyLog { get; private set; }

        /// <summary>The public project page. Empty: no button for it.</summary>
        internal string ProjectPage { get; set; } = AppInfo.ProjectPage;

        /// <summary>Where the newest release is asked for. Empty: no button for it, and nothing is asked.</summary>
        internal string ReleaseAddress { get; set; } = AppInfo.LatestReleaseAddress;

        internal string Licence { get; set; } = AppInfo.Licence;

        /// <summary>How the update check gets the text at an address. Replaced in tests, so no test uses the network.</summary>
        internal Func<string, string> Fetch { get; set; } = UpdateCheck.Download;

        /// <summary>Everything the page says, a line per piece of text, for the tests.</summary>
        internal string PageText
        {
            get
            {
                var text = new StringBuilder();
                Collect(_flow, text);
                return text.ToString();
            }
        }

        /// <summary>How many marks the page shows next to its words.</summary>
        internal int PicturesShown => _flow.Controls.OfType<FlowLayoutPanel>().Sum(row => row.Controls.OfType<PictureBox>().Count());

        private static void Collect(Control parent, StringBuilder text)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is Label || control is Button) text.AppendLine(control.Text);
                else Collect(control, text);
            }
        }

        // ---- Words -----------------------------------------------------------------------

        /// <summary>Sets every word on this screen in the language now in use.</summary>
        internal void ApplyTexts()
        {
            _topicsTitle.Text = Strings.Get("Help.Topics");
            Topics.AccessibleName = Strings.Get("Help.Topics");

            _filling = true;
            try
            {
                Topics.BeginUpdate();
                Topics.Items.Clear();
                foreach (string topic in Strings.HelpTopics) Topics.Items.Add(Strings.HelpTitle(topic));
                Topics.SelectedIndex = Math.Max(0, Array.IndexOf(Strings.HelpTopics, Topic));
                Topics.EndUpdate();
            }
            finally
            {
                _filling = false;
            }

            ShowTopic(Topic);
        }

        private void DrawTopic(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0 || e.Index >= Topics.Items.Count) return;

            Rectangle room = e.Bounds;
            room.X += Ui.Px(6);
            room.Width -= Ui.Px(8);
            TextRenderer.DrawText(e.Graphics, Convert.ToString(Topics.Items[e.Index]), e.Font, room, e.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        }

        // ---- The page --------------------------------------------------------------------

        /// <summary>Shows a topic, by its name in <see cref="Strings.HelpTopics"/>.</summary>
        internal void ShowTopic(string topic)
        {
            if (Array.IndexOf(Strings.HelpTopics, topic) < 0) topic = Strings.HelpTopics[0];
            Topic = topic;

            int index = Array.IndexOf(Strings.HelpTopics, topic);
            if (Topics.SelectedIndex != index)
            {
                _filling = true;
                Topics.SelectedIndex = index;
                _filling = false;
            }

            _flow.SuspendLayout();
            foreach (Control old in _flow.Controls.Cast<Control>().ToList())
            {
                _flow.Controls.Remove(old);
                old.Dispose();
            }

            _wrapped.Clear();
            ProjectPageButton = null;
            CheckUpdates = null;
            OpenForm = CopyVersions = CopyLog = null;

            Label title = Words(Strings.HelpTitle(topic), _titleFont, 0);
            title.Margin = new Padding(0, 0, 0, Ui.Px(12));

            string[] lines = Strings.HelpText(topic).Replace("\r\n", "\n").TrimEnd('\n', ' ').Split('\n');
            bool terms = topic == MarksTopic || topic == MessagesTopic;
            int gap = 0; // room to leave above the next piece, after an empty line
            bool extras = topic != AboutTopic && topic != ReportTopic; // these two have buttons right under their first lines

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd();
                if (line.Length == 0)
                {
                    if (!extras)
                    {
                        AddExtras(topic);
                        extras = true;
                    }

                    gap = Ui.Px(10);
                    continue;
                }

                Control piece;
                if (IsDrawing(line))
                {
                    // A drawing is kept together: its lines line up only as one piece.
                    var drawing = new StringBuilder(line);
                    while (i + 1 < lines.Length && ContinuesDrawing(lines[i + 1]))
                        drawing.Append(Environment.NewLine).Append(lines[++i].TrimEnd());
                    piece = Drawing(drawing.ToString());
                }
                else if (Indent(line) > 0)
                {
                    piece = Words(line.Trim(), Ui.Font, Ui.Px(6) * Indent(line));
                }
                else if (IsHeading(line))
                {
                    piece = Words(line, Ui.Bold, 0);
                    gap = Math.Max(gap, Ui.Px(14));
                }
                else if (terms && i + 1 < lines.Length && Indent(lines[i + 1]) > 0 && !IsDrawing(lines[i + 1].TrimEnd()))
                {
                    piece = Term(line, topic == MarksTopic ? MarkFor(line) : Mark.None);
                }
                else
                {
                    piece = Words(line, Ui.Font, 0);
                }

                Padding margin = piece.Margin;
                piece.Margin = new Padding(margin.Left, gap, margin.Right, Ui.Px(3));
                gap = 0;
            }

            if (!extras) AddExtras(topic);

            Fit();
            _flow.ResumeLayout(true);
            _page.AutoScrollPosition = Point.Empty;
            UpdateButtons();
        }

        /// <summary>True for a line that starts a part of the topic: all in capitals, or in 【 】.</summary>
        internal static bool IsHeading(string line)
        {
            if (line.Length < 3 || line[0] == ' ') return false;
            if (line[0] == '\u3010' && line[line.Length - 1] == '\u3011') return true;

            int letters = 0;
            foreach (char c in line)
            {
                if (c > 0x2E7F || char.IsLower(c)) return false; // Chinese and Japanese have no capitals; they mark headings with brackets
                if (char.IsUpper(c)) letters++;
            }

            return letters >= 3;
        }

        /// <summary>True for a line of a small drawing: set in by four blanks, with blanks used to make columns.</summary>
        internal static bool IsDrawing(string line)
            => line.StartsWith("    ", StringComparison.Ordinal) && line.TrimStart(' ').Contains("  ");

        /// <summary>True for a line right under a drawing line that is set in as far: it is part of the same drawing.</summary>
        internal static bool ContinuesDrawing(string line)
            => line.TrimEnd().Length > 0 && line.StartsWith("    ", StringComparison.Ordinal);

        private static int Indent(string line)
        {
            int blanks = 0;
            while (blanks < line.Length && line[blanks] == ' ') blanks++;
            return blanks == line.Length ? 0 : blanks;
        }

        /// <summary>The mark a line of "What the marks mean" is about. None when it is about none.</summary>
        internal static Mark MarkFor(string term)
        {
            if (term == Strings.Of(RowStatus.Missing)) return Mark.Missing;
            if (term == Strings.Of(FixedBy.You) || term == Strings.Of(FixedBy.Rule) || term == Strings.Of(FixedBy.Search)) return Mark.Fixed;
            if (term == Strings.Of(RowStatus.NeedsChoice)) return Mark.Choose;
            if (term == Strings.Of(RowStatus.Problem)) return Mark.Problem;
            if (term == Strings.Of(RowStatus.Unknown)) return Mark.Unknown;
            if (term == Strings.Of(RowStatus.Ignored)) return Mark.Off;
            return term == Strings.Of(RowStatus.Ok) ? Mark.Ok : Mark.None;
        }

        /// <summary>A piece of text that wraps at the width of the page.</summary>
        private Label Words(string text, Font font, int indent)
        {
            Label label = Plain(text, font);
            label.Margin = new Padding(indent, 0, 0, 0);
            _wrapped.Add(new KeyValuePair<Label, int>(label, indent));
            _flow.Controls.Add(label);
            return label;
        }

        private Label Plain(string text, Font font)
        {
            var label = new Label
            {
                AutoSize = true,
                Text = text,
                Font = font,
                ForeColor = SystemColors.WindowText,
                BackColor = SystemColors.Window,
                Margin = Padding.Empty,
                UseMnemonic = false
            };
            label.Click += (s, e) => _page.Select();
            return label;
        }

        /// <summary>The thing a few lines explain, with its mark in front when it has one.</summary>
        private Control Term(string text, Mark mark)
        {
            if (mark == Mark.None) return Words(text, Ui.Bold, 0);

            FlowLayoutPanel row = Ui.Row();
            row.BackColor = SystemColors.Window;
            row.Controls.Add(new PictureBox
            {
                Image = Marks.Image(mark, Ui.Px(16)),
                SizeMode = PictureBoxSizeMode.AutoSize,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, Ui.Px(8), 0)
            });
            Label label = Plain(text, Ui.Bold);
            label.Anchor = AnchorStyles.Left;
            row.Controls.Add(label);
            _flow.Controls.Add(row);
            return row;
        }

        /// <summary>A small drawing made of letters. Not wrapped: a line that broke would no longer line up.</summary>
        private Label Drawing(string text)
        {
            Font font = DrawingFont();
            var label = new DrawingBox(text, font, Math.Max(font.Height, Ui.Font.Height))
            {
                ForeColor = SystemColors.WindowText,
                BackColor = SystemColors.Window,
                Margin = new Padding(Ui.Px(4), 0, 0, 0)
            };
            label.Click += (s, e) => _page.Select();
            _flow.Controls.Add(label);
            return label;
        }

        /// <summary>
        /// A font whose letters all have the same width, so that the columns of a drawing
        /// line up. For Chinese and Japanese, one in which their characters are exactly as wide as
        /// two plain letters, where this PC has such a font.
        /// </summary>
        private Font DrawingFont()
        {
            if (_drawingFont != null && _drawingFontFor == Strings.Language) return _drawingFont;
            _drawingFont?.Dispose();

            string[] wanted = { "Consolas", "Courier New" };
            if (Strings.Language == Strings.TraditionalChinese)
                wanted = new[] { "MingLiU", "NSimSun", "MS Gothic", "Consolas", "Courier New" };
            else if (Strings.Language == Strings.Japanese)
                wanted = new[] { "MS Gothic", "BIZ UDGothic", "MingLiU", "NSimSun", "Consolas", "Courier New" };

            _drawingFont = null;
            foreach (string name in wanted)
            {
                try
                {
                    using (var family = new FontFamily(name)) // refuses a font this PC does not have
                    {
                        _drawingFont = new Font(family, Ui.Font.SizeInPoints);
                        break;
                    }
                }
                catch (ArgumentException)
                {
                    // not on this PC: try the next
                }
            }

            if (_drawingFont == null) _drawingFont = new Font(FontFamily.GenericMonospace, Ui.Font.SizeInPoints);
            _drawingFontFor = Strings.Language;
            return _drawingFont;
        }

        /// <summary>Makes the text as wide as the page, up to a comfortable reading width.</summary>
        private void Fit()
        {
            int room = _page.Width - SystemInformation.VerticalScrollBarWidth - _flow.Padding.Horizontal - Ui.Px(4);
            room = Math.Max(Ui.Px(240), Math.Min(room, Ui.Px(780)));
            foreach (KeyValuePair<Label, int> text in _wrapped)
            {
                var wanted = new Size(Math.Max(Ui.Px(120), room - text.Value), 0);
                if (text.Key.MaximumSize != wanted) text.Key.MaximumSize = wanted;
            }
        }

        private void AddExtras(string topic)
        {
            if (topic == AboutTopic) AddAboutExtras();
            else AddReportButtons();
        }

        /// <summary>A row of buttons between the words of a topic.</summary>
        private static FlowLayoutPanel ButtonsOnPage()
        {
            FlowLayoutPanel buttons = Ui.Row();
            buttons.BackColor = SystemColors.Window;
            buttons.Margin = new Padding(0, Ui.Px(8), 0, Ui.Px(4));
            return buttons;
        }

        // ---- Report a problem ------------------------------------------------------------

        private void AddReportButtons()
        {
            OpenForm = Ui.Button(Icons.Web);
            OpenForm.Click += (s, e) => Open(AppInfo.ReportForm);
            CopyVersions = Ui.Button(Icons.Copy);
            CopyVersions.Click += (s, e) => CopyForReport(_shell.Workspace.VersionInfo(Ui.Px(100)), "Report.VersionsCopied");
            CopyLog = Ui.Button(Icons.Copy);
            CopyLog.Click += (s, e) => CopyForReport(_shell.Workspace.Log.AsText(true), "Report.LogCopied");

            FlowLayoutPanel buttons = ButtonsOnPage();
            foreach (KeyValuePair<Button, string> button in new[]
                     {
                         new KeyValuePair<Button, string>(OpenForm, "Report.OpenForm"),
                         new KeyValuePair<Button, string>(CopyVersions, "Report.CopyVersions"),
                         new KeyValuePair<Button, string>(CopyLog, "Report.CopyLog")
                     })
            {
                button.Key.Text = Strings.Get(button.Value);
                _tips.SetToolTip(button.Key, Ui.Wrap(Strings.Get("Tip." + button.Value)));
                buttons.Controls.Add(button.Key);
            }

            _flow.Controls.Add(buttons);
        }

        /// <summary>Copies, and says on the status line where it is meant to be pasted.</summary>
        private void CopyForReport(string text, string done)
        {
            if (_shell.Prompts.Copy(text)) _shell.Say(done);
            else _shell.Say(Severity.Warning, "Report.NotCopied");
        }

        /// <summary>Opens a page in the browser. If Windows will not, the address is at least shown, so it can be typed.</summary>
        private void Open(string address)
        {
            if (!_shell.Prompts.OpenLink(address)) _shell.Prompts.Tell(_shell.Owner, Strings.Get("Common.OpenYourself", address), Severity.Info);
        }

        // ---- About -----------------------------------------------------------------------

        private void AddAboutExtras()
        {
            if (!string.IsNullOrEmpty(Licence))
            {
                Label licence = Words(Strings.Get("About.Licence", Licence), Ui.Font, 0);
                licence.Margin = new Padding(0, 0, 0, Ui.Px(3));
            }

            bool page = !string.IsNullOrEmpty(ProjectPage);
            bool updates = !string.IsNullOrEmpty(ReleaseAddress);
            if (!page && !updates) return;

            FlowLayoutPanel buttons = ButtonsOnPage();

            if (page)
            {
                ProjectPageButton = Ui.Button(Icons.Web);
                ProjectPageButton.Text = Strings.Get("About.ProjectPage");
                ProjectPageButton.Click += (s, e) => OpenProjectPage();
                _tips.SetToolTip(ProjectPageButton, ProjectPage);
                buttons.Controls.Add(ProjectPageButton);
            }

            if (updates)
            {
                CheckUpdates = Ui.Button(Icons.Update);
                CheckUpdates.Text = Strings.Get("About.CheckUpdates");
                CheckUpdates.Click += (s, e) => CheckForUpdates();
                _tips.SetToolTip(CheckUpdates, Ui.Wrap(Strings.Get("Tip.About.CheckUpdates")));
                buttons.Controls.Add(CheckUpdates);
            }

            _flow.Controls.Add(buttons);
        }

        private void UpdateButtons()
        {
            if (CheckUpdates != null && !CheckUpdates.IsDisposed) CheckUpdates.Enabled = !_shell.LooksBusy;
        }

        internal void OpenProjectPage()
        {
            if (!string.IsNullOrEmpty(ProjectPage)) Open(ProjectPage);
        }

        /// <summary>
        /// The same question at the start of the program, for a user who turned that on in
        /// Settings. It holds nothing up and opens no dialog: only news is worth a line in
        /// the log and on the status line, and no connection is not news.
        /// </summary>
        internal async void LookForUpdateQuietly()
        {
            if (!_shell.Workspace.Settings.CheckForUpdates || string.IsNullOrEmpty(ReleaseAddress)) return;
            string address = ReleaseAddress;
            Func<string, string> fetch = Fetch;

            string newest = null;
            UpdateAnswer answer = await Task.Run(() => UpdateCheck.Look(address, AppInfo.Version, fetch, out newest));
            if (!IsDisposed && answer == UpdateAnswer.Newer) _shell.Workspace.Log.Tell("About.NewVersion.Note", newest);
        }

        /// <summary>"Check for updates": asks the project page which version is the newest.</summary>
        internal void CheckForUpdates()
        {
            if (_shell.Busy || string.IsNullOrEmpty(ReleaseAddress)) return;
            string address = ReleaseAddress;
            Func<string, string> fetch = Fetch;

            _shell.Run((cancel, progress) =>
            {
                progress(new WorkProgress(Strings.Get("About.CheckUpdates")));
                UpdateAnswer answer = UpdateCheck.Look(address, AppInfo.Version, fetch, out string newest);
                return new KeyValuePair<UpdateAnswer, string>(answer, newest);
            }, found =>
            {
                switch (found.Key)
                {
                    case UpdateAnswer.UpToDate:
                        _shell.Prompts.Tell(_shell.Owner, Strings.Get("About.UpToDate"), Severity.Info);
                        break;
                    case UpdateAnswer.Newer:
                        if (_shell.Prompts.AskYesNo(_shell.Owner, Strings.Get("About.NewVersion", found.Value))) OpenProjectPage();
                        break;
                    default:
                        _shell.Prompts.Tell(_shell.Owner, Strings.Get("About.CheckFailed"), Severity.Warning);
                        break;
                }
            });
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _shell.BusyChanged -= UpdateButtons;
                _tips.Dispose();
                _titleFont.Dispose();
                _drawingFont?.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// A drawing made of letters. It paints its lines itself, so that they are as
        /// far apart as ordinary lines whatever font is used (the fonts that make
        /// Chinese line up put their lines very close together), and never wrap.
        /// </summary>
        private sealed class DrawingBox : Label
        {
            private const TextFormatFlags How = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            private readonly string[] _lines;
            private readonly int _lineHeight;

            public DrawingBox(string text, Font font, int lineHeight)
            {
                _lines = text.Split(new[] { Environment.NewLine }, StringSplitOptions.None);
                _lineHeight = lineHeight;
                AutoSize = false;
                UseMnemonic = false;
                Font = font;
                Text = text;

                int width = 0;
                foreach (string line in _lines)
                    width = Math.Max(width, TextRenderer.MeasureText(line, font, new Size(int.MaxValue, int.MaxValue), How).Width);
                Size = new Size(width + Ui.Px(2), _lineHeight * _lines.Length);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                int down = Math.Max(0, (_lineHeight - Font.Height) / 2);
                for (int i = 0; i < _lines.Length; i++)
                    TextRenderer.DrawText(e.Graphics, _lines[i], Font, new Point(0, i * _lineHeight + down), ForeColor, How);
            }
        }

        /// <summary>
        /// A panel that scrolls its contents, and can be scrolled from the keyboard as
        /// well as with the mouse wheel.
        /// </summary>
        private sealed class ScrollPage : Panel
        {
            public ScrollPage()
            {
                SetStyle(ControlStyles.Selectable, true);
            }

            protected override bool IsInputKey(Keys keyData)
            {
                switch (keyData & Keys.KeyCode)
                {
                    case Keys.Up:
                    case Keys.Down:
                    case Keys.PageUp:
                    case Keys.PageDown:
                    case Keys.Home:
                    case Keys.End:
                        return true;
                    default:
                        return base.IsInputKey(keyData);
                }
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                int line = Ui.Font.Height * 2, page = Math.Max(line, ClientSize.Height - line);
                int now = -AutoScrollPosition.Y;
                switch (e.KeyCode)
                {
                    case Keys.Up: now -= line; break;
                    case Keys.Down: now += line; break;
                    case Keys.PageUp: now -= page; break;
                    case Keys.PageDown: now += page; break;
                    case Keys.Home: now = 0; break;
                    case Keys.End: now = int.MaxValue / 2; break;
                    default:
                        base.OnKeyDown(e);
                        return;
                }

                AutoScrollPosition = new Point(0, Math.Max(0, now));
                e.Handled = true;
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                Select();
                base.OnMouseDown(e);
            }

            // Scrolling something into view by itself (as a panel does when it gets the keyboard) would
            // make the page jump; it stays where the reader left it.
            protected override Point ScrollToControl(Control activeControl) => DisplayRectangle.Location;
        }
    }
}
