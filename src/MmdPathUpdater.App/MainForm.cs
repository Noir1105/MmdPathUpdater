using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The main window: the tabs, and under them the things every tab shares - the
    /// status line (what the program is doing or has just done), the progress bar
    /// with Cancel while long work runs, and the activity log that can be opened.
    ///
    ///   +---------------------------------------------------------------+
    ///   | [ Fix paths ]  Folder rules   Settings   Help                 |
    ///   |   (the tab)                                                   |
    ///   +---------------------------------------------------------------+
    ///   | activity log (hidden until "Log" is pressed)    [Copy][Clear] |
    ///   +---------------------------------------------------------------+
    ///   | v  Read dance.pmm: 5 files used...   [=====   ] [Cancel] [Log]|
    ///   +---------------------------------------------------------------+
    ///
    /// It also takes files dropped on it, looks at the loaded projects again when
    /// the user comes back from another program (they may have saved in MMD), words
    /// every screen again when the language is changed, and at start settles what an
    /// interruption left behind:
    ///
    ///   shown for the first time
    ///     --> an update was interrupted?  --yes--> "Welcome back" (UpdateFlow.Recover)
    ///     --> the program did not close properly, and had work in progress?
    ///                                     --yes--> "Pick up where you left off?"
    /// </summary>
    internal sealed class MainForm : Form
    {
        private const int LogLinesKept = 2000;

        private readonly Shell _shell;
        private readonly UpdateFlow _update;
        private readonly Timer _tick;
        private readonly TabPage _fixPage, _rulesPage, _settingsPage, _helpPage;
        private readonly PictureBox _statusMark;
        private readonly TableLayoutPanel _logPanel;
        private readonly Label _logTitle;
        private bool _closeWhenIdle;
        private bool _shownOnce;
        private bool _settingsReady; // see SettingsTab.Prepare
        private bool _closed;
        private int _grewForLog;
        private Action _whenQuiet;

        public MainForm(Workspace workspace, IPrompts prompts)
        {
            _shell = new Shell(workspace, prompts) { Owner = this };
            _update = new UpdateFlow(_shell);

            Text = AppInfo.Name;
            Icon = AppIcon.Get();
            Font = Ui.Font;
            AutoScaleMode = AutoScaleMode.None;
            MinimumSize = new Size(Ui.Px(780), Ui.Px(550));
            AllowDrop = true;
            KeyPreview = true;
            PlaceWindow();

            // ---- the tabs ---------------------------------------------------------------
            Tabs = new TabControl { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Point(Ui.Px(12), Ui.Px(5)) };
            Fix = new FixPathsTab(_shell, _update);
            Rules = new RulesTab(_shell);
            Settings = new SettingsTab(_shell, _update);
            Help = new HelpTab(_shell);
            _fixPage = Page(Fix);
            _rulesPage = Page(Rules);
            _settingsPage = Page(Settings);
            _helpPage = Page(Help);
            Tabs.SelectedIndexChanged += (s, e) =>
            {
                // A screen that was out of sight shows things as they are now.
                if (Tabs.SelectedTab == _rulesPage) Rules.Redraw();
                else if (Tabs.SelectedTab == _settingsPage) Settings.Reload();
            };

            // ---- the activity log -------------------------------------------------------
            _logTitle = Ui.Middle(Ui.Label(bold: true));
            LogCopy = Ui.Button(Icons.Copy);
            LogClear = Ui.Button(Icons.Delete);
            LogClear.Margin = Padding.Empty;
            LogCopy.Click += (s, e) => CopyLog();
            LogClear.Click += (s, e) => ClearLog();

            LogText = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                WordWrap = true,
                BackColor = SystemColors.Window,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Font = Ui.Font
            };

            TableLayoutPanel logHead = Ui.Table(2, 1);
            logHead.AutoSize = true;
            logHead.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            logHead.Dock = DockStyle.Fill;
            logHead.Margin = new Padding(0, 0, 0, Ui.Px(4));
            logHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            logHead.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            logHead.Controls.Add(_logTitle, 0, 0);
            FlowLayoutPanel logButtons = Ui.Row();
            logButtons.Controls.Add(LogCopy);
            logButtons.Controls.Add(LogClear);
            logHead.Controls.Add(logButtons, 1, 0);

            _logPanel = Ui.Table(1, 2);
            _logPanel.Dock = DockStyle.Fill;
            _logPanel.Visible = false;
            _logPanel.Margin = new Padding(Ui.Edge, Ui.Px(6), Ui.Edge, 0);
            _logPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _logPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _logPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _logPanel.Controls.Add(logHead, 0, 0);
            _logPanel.Controls.Add(LogText, 0, 1);

            // ---- the status line --------------------------------------------------------
            _statusMark = new PictureBox
            {
                Size = new Size(Ui.Px(16), Ui.Px(16)),
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, Ui.Px(6), 0)
            };
            Status = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty,
                UseMnemonic = false
            };
            Bar = new ProgressBar
            {
                Size = new Size(Ui.Px(180), Ui.Px(16)),
                Anchor = AnchorStyles.None,
                Margin = new Padding(Ui.Px(8), 0, Ui.Px(8), 0),
                Visible = false
            };
            CancelWork = Ui.Button(Icons.Cancel);
            CancelWork.Visible = false;
            CancelWork.Click += (s, e) => _shell.Cancel();
            LogToggle = new CheckBox
            {
                Appearance = Appearance.Button,
                AutoSize = true,
                MinimumSize = new Size(Ui.Px(70), Ui.Px(28)),
                Padding = new Padding(Ui.Px(6), 0, Ui.Px(6), 0),
                TextImageRelation = TextImageRelation.ImageBeforeText,
                TextAlign = ContentAlignment.MiddleCenter,
                Image = Icons.Glyph(Icons.List, SystemColors.ControlText, Ui.Px(16), Ui.IconGap),
                Margin = Padding.Empty,
                UseMnemonic = false
            };
            LogToggle.CheckedChanged += (s, e) => ShowLog(LogToggle.Checked);

            TableLayoutPanel statusRow = Ui.Table(5, 1);
            statusRow.AutoSize = true;
            statusRow.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            statusRow.Dock = DockStyle.Fill;
            statusRow.Margin = new Padding(Ui.Edge, Ui.Px(6), Ui.Edge, Ui.Px(8));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statusRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            statusRow.Controls.Add(_statusMark, 0, 0);
            statusRow.Controls.Add(Status, 1, 0);
            statusRow.Controls.Add(Bar, 2, 0);
            statusRow.Controls.Add(CancelWork, 3, 0);
            statusRow.Controls.Add(LogToggle, 4, 0);

            Root = Ui.Table(1, 3);
            Root.Dock = DockStyle.Fill;
            Root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            Root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Root.Controls.Add(Tabs, 0, 0);
            Root.Controls.Add(_logPanel, 0, 1);
            Root.Controls.Add(statusRow, 0, 2);
            Controls.Add(Root);

            _shell.Said += AddToLog;
            _shell.MessageChanged += ShowStatus;
            _shell.BusyChanged += ShowBusy;
            _shell.Idle += WhenIdle;
            Strings.Changed += LanguageChanged;

            _tick = new Timer { Interval = 100 };
            _tick.Tick += (s, e) => Tick();
            _tick.Start();

            ApplyTexts();
            _shell.TakeLog();
        }

        // ---- For the tests ---------------------------------------------------------------

        internal Shell Shell => _shell;

        internal TabControl Tabs { get; }

        internal FixPathsTab Fix { get; }

        internal RulesTab Rules { get; }

        internal SettingsTab Settings { get; }

        internal HelpTab Help { get; }

        internal Label Status { get; }

        internal ProgressBar Bar { get; }

        internal Button CancelWork { get; }

        internal CheckBox LogToggle { get; }

        internal TextBox LogText { get; }

        internal Button LogCopy { get; }

        internal Button LogClear { get; }

        private TableLayoutPanel Root { get; }

        /// <summary>For the tests: how much of the screen is free under the window, instead of asking Windows.</summary>
        internal Func<int> RoomBelow { get; set; }

        /// <summary>For the tests: show the window without taking the keyboard away from whoever has it.</summary>
        internal bool Quiet { get; set; }

        protected override bool ShowWithoutActivation => Quiet;

        private Workspace Work => _shell.Workspace;

        // ---- Words -----------------------------------------------------------------------

        /// <summary>Sets every word in the window in the language now in use.</summary>
        internal void ApplyTexts()
        {
            _fixPage.Text = Strings.Get("Tab.Fix");
            _rulesPage.Text = Strings.Get("Tab.Rules");
            _settingsPage.Text = Strings.Get("Tab.Settings");
            _helpPage.Text = Strings.Get("Tab.Help");
            _logTitle.Text = Strings.Get("Log.Title");
            LogCopy.Text = Strings.Get("Log.Copy");
            LogClear.Text = Strings.Get("Log.Clear");
            CancelWork.Text = Strings.Get("Common.Cancel");
            LogToggle.Text = Strings.Get("Fix.Log");
            LogToggle.MinimumSize = new Size(Math.Max(Ui.Px(70), Ui.WidthFor(LogToggle)), Ui.Px(28));
            LogText.AccessibleName = Strings.Get("Log.Title");
            Fix.ApplyTexts();
            Rules.ApplyTexts();
            Settings.ApplyTexts();
            Help.ApplyTexts();
        }

        /// <summary>The language was changed in Settings: every screen is worded again, there and then.</summary>
        private void LanguageChanged()
        {
            if (_closed || IsDisposed) return;
            if (InvokeRequired) BeginInvoke((Action)Reword);
            else Reword();
        }

        /// <summary>The words that do not change, and then what the program has said so far: log and status line.</summary>
        private void Reword()
        {
            ApplyTexts();
            _shell.TakeLog();
            LogText.Clear();
            List<LogEntry> said = Work.Log.Entries();
            var lines = new StringBuilder();
            foreach (LogEntry entry in said.Skip(Math.Max(0, said.Count - LogLinesKept))) lines.Append(LogLine(entry));
            LogText.AppendText(lines.ToString());
            ShowStatus();
        }

        private TabPage Page(Control screen)
        {
            var page = new TabPage { UseVisualStyleBackColor = true, Padding = Padding.Empty };
            page.Controls.Add(screen);
            Tabs.TabPages.Add(page);
            return page;
        }

        /// <summary>Shows one of the screens, as a click on its tab would.</summary>
        internal void ShowScreen(Control screen)
        {
            foreach (TabPage page in Tabs.TabPages)
                if (page.Controls.Contains(screen)) Tabs.SelectedTab = page;
        }

        // ---- Status line, progress and log -----------------------------------------------

        private void Tick()
        {
            _shell.TakeLog();
            if (_shell.LooksBusy) ShowProgress();

            // Once the window is there and nothing else is going on.
            if (_shownOnce && !_settingsReady && !_shell.Busy)
            {
                _settingsReady = true;
                Settings.Prepare();
            }
        }

        private void ShowStatus()
        {
            if (_shell.LooksBusy) return; // the line is showing progress; the message comes back when the work ends
            Status.Text = OneLine(_shell.Message);
            ShowStatusMark(_shell.MessageLevel == Severity.Info || _shell.Message.Length == 0
                ? null
                : Marks.Image(Marks.For(_shell.MessageLevel), Ui.Px(16)));
        }

        /// <summary>The mark before the status line. Without one, the words start at the edge.</summary>
        private void ShowStatusMark(Image mark)
        {
            _statusMark.Image = mark;
            _statusMark.Visible = mark != null;
        }

        private void ShowBusy()
        {
            bool busy = _shell.LooksBusy;
            Bar.Visible = busy;
            CancelWork.Visible = busy && _shell.CanCancel;
            CancelWork.Enabled = true;
            UseWaitCursor = busy;

            if (busy)
            {
                ShowStatusMark(null);
                ShowProgress();
            }
            else
            {
                ShowStatus();
            }
        }

        private void ShowProgress()
        {
            WorkProgress progress = _shell.Progress;
            if (progress == null)
            {
                Bar.Style = ProgressBarStyle.Marquee;
                return;
            }

            Status.Text = OneLine(progress.Text);
            if (progress.Total > 0)
            {
                Bar.Style = ProgressBarStyle.Continuous;
                Bar.Maximum = progress.Total;
                Bar.Value = Math.Max(0, Math.Min(progress.Done, progress.Total));
            }
            else
            {
                Bar.Style = ProgressBarStyle.Marquee; // how much there is to do is not known, e.g. in a search
            }
        }

        private static string OneLine(string text)
            => string.IsNullOrEmpty(text) ? "" : text.Replace("\r", " ").Replace("\n", " ");

        private static string LogLine(LogEntry entry)
        {
            var line = new StringBuilder();
            line.Append(entry.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append("  ");
            if (entry.Level == Severity.Error) line.Append("[x] ");
            else if (entry.Level == Severity.Warning) line.Append("[!] ");
            return line.Append(entry.Text).Append(Environment.NewLine).ToString();
        }

        private void AddToLog(LogEntry entry)
        {
            // A very long session must not make the box slower and slower: the oldest lines go.
            if (LogText.Lines.Length > LogLinesKept)
            {
                string[] kept = LogText.Lines.Skip(LogLinesKept / 4).ToArray();
                LogText.Text = string.Join(Environment.NewLine, kept);
            }

            LogText.AppendText(LogLine(entry));
        }

        /// <summary>
        /// Opens or closes the activity log. Where the screen has room the window grows
        /// by the log's height (and shrinks back on closing), so the lists above keep
        /// their size; otherwise the log takes its room from the file list.
        /// </summary>
        private void ShowLog(bool show)
        {
            int height = Ui.Px(170);
            if (show)
            {
                if (WindowState == FormWindowState.Normal && _grewForLog == 0)
                {
                    int room = RoomBelow == null ? Screen.FromControl(this).WorkingArea.Bottom - Bottom : RoomBelow();
                    _grewForLog = Math.Max(0, Math.Min(height, room));
                    if (_grewForLog > 0) Height += _grewForLog;
                }

                Root.RowStyles[1] = new RowStyle(SizeType.Absolute, height);
                _logPanel.Visible = true;
                LogText.SelectionStart = LogText.TextLength;
                LogText.ScrollToCaret();
            }
            else
            {
                _logPanel.Visible = false;
                Root.RowStyles[1] = new RowStyle(SizeType.Absolute, 0);
                if (_grewForLog > 0 && WindowState == FormWindowState.Normal)
                    Height = Math.Max(MinimumSize.Height, Height - _grewForLog);
                _grewForLog = 0;
            }
        }

        private void CopyLog()
        {
            // With the details, so that what is pasted into a bug report is enough to find the cause.
            if (_shell.Prompts.Copy(Work.Log.AsText(true))) _shell.Say("Common.DetailsCopied");
        }

        private void ClearLog()
        {
            Work.Log.Clear();
            LogText.Clear();
        }

        // ---- Starting --------------------------------------------------------------------

        /// <summary>Puts the window where it was last time, if that place is still on a screen.</summary>
        private void PlaceWindow()
        {
            Size size = new Size(Ui.Px(1040), Ui.Px(700));
            List<int> saved = Work.Settings.Window;
            if (saved != null && saved.Count == 4 && saved[2] >= MinimumSize.Width && saved[3] >= MinimumSize.Height)
            {
                var wanted = new Rectangle(saved[0], saved[1], saved[2], saved[3]);
                foreach (Screen screen in Screen.AllScreens)
                {
                    Rectangle seen = Rectangle.Intersect(screen.WorkingArea, wanted);
                    if (seen.Width < Ui.Px(200) || seen.Height < Ui.Px(120)) continue;
                    StartPosition = FormStartPosition.Manual;
                    Bounds = wanted;
                    return;
                }
            }

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(size.Width, area.Width), Math.Min(size.Height, area.Height));
            StartPosition = FormStartPosition.CenterScreen;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_shownOnce) return;
            _shownOnce = true;

            // An update that was interrupted comes first: what is on disk is
            // settled before the work in progress is offered back.
            _update.Recover();
            if (_shell.Busy) _whenQuiet = OfferLastSession; // looking, finishing or putting back is under way
            else OfferLastSession();
            TellSkipped(); // the settings may have held some
            Help.LookForUpdateQuietly();
        }

        /// <summary>The program did not close properly last time: offers the work in progress back.</summary>
        private void OfferLastSession()
        {
            if (_closed || !Work.WasInterrupted) return;
            if (_shell.Prompts.AskYesNo(this, Strings.Get("Session.Restore")))
            {
                SavedSession last = Work.LastSession;
                _shell.Run((cancel, progress) => Work.Reopen(last));
            }
            else
            {
                Work.DeclineRestore();
            }
        }

        // ---- Coming back from another program --------------------------------------------

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);

            // Looked at a moment later, once whatever brought the window forward has finished.
            if (_shownOnce && IsHandleCreated && !_closed) BeginInvoke((Action)LookAtDiskAgain);
        }

        /// <summary>
        /// Brings the lists up to date if another program (typically MMD, MMD Credit Manager or
        /// Explorer) changed something in the meantime. The looking is done in the background and
        /// does not hold the user up: hundreds of files on a drive that is not connected can take
        /// minutes. Only one look at a time; one that comes too late is made up for by the next.
        /// </summary>
        internal async void LookAtDiskAgain()
        {
            if (_closed || Looking || _shell.Busy || _shell.Asking) return;

            DiskLook look = Work.TakeLook();
            Looking = true;
            bool changed;
            try
            {
                changed = await Task.Run(() => look.AnythingChanged());
            }
            finally
            {
                Looking = false;
            }

            if (!changed || _closed || _shell.Busy || _shell.Asking) return;
            _shell.Run((cancel, progress) => Work.RefreshChanged(cancel, progress), canCancel: true);
        }

        /// <summary>True while <see cref="LookAtDiskAgain"/> is comparing.</summary>
        internal bool Looking { get; private set; }

        // ---- Things dropped on the window ------------------------------------------------

        protected override void OnDragEnter(DragEventArgs e)
        {
            base.OnDragEnter(e);
            bool files = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effect = files && !_shell.Busy && !_shell.Asking ? DragDropEffects.Copy : DragDropEffects.None;
        }

        protected override void OnDragDrop(DragEventArgs e)
        {
            base.OnDragDrop(e);
            if (!(e.Data?.GetData(DataFormats.FileDrop) is string[] dropped) || dropped.Length == 0) return;

            // Afterwards, not from inside the drop: Explorer waits for this to return.
            BeginInvoke((Action)(() => Drop(dropped)));
        }

        internal void Drop(string[] filesOrFolders)
        {
            if (_closed) return;
            Tabs.SelectedTab = _fixPage;
            Fix.AddDropped(filesOrFolders);
        }

        // ---- Asked to come forward ---------------------------------------------------------

        /// <summary>
        /// The user started the program a second time. There is only ever one copy (two
        /// could not share the work in progress), so this one comes to the front instead.
        /// </summary>
        internal void ComeForward()
        {
            if (_closed || IsDisposed || !IsHandleCreated) return;
            if (WindowState == FormWindowState.Minimized) SingleInstance.Restore(Handle);
            Activate();
            SingleInstance.BringToFront(Handle);
        }

        // ---- Closing ---------------------------------------------------------------------

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Never in the middle of saving: wait for the work to end (a search is told to stop), then close.
            if (_shell.Busy && e.CloseReason != CloseReason.WindowsShutDown)
            {
                e.Cancel = true;
                _closeWhenIdle = true;
                _shell.Cancel();
                return;
            }

            base.OnFormClosing(e);
            if (e.Cancel) return;

            _closed = true;
            _tick.Stop();

            // Windows is shutting down and does not wait for the work going on in the background,
            // which is still changing the lists. The session was written down after the last change
            // that was complete, so that is what the next start offers back.
            if (_shell.Busy) return;

            RememberWindow();
            Work.Close();
        }

        private void WhenIdle()
        {
            if (_closeWhenIdle && !_shell.Busy && !_closed)
            {
                _closeWhenIdle = false;
                BeginInvoke((Action)Close);
                return;
            }

            // Something that had to wait for the work to end (see OnShown).
            if (_whenQuiet != null && !_shell.Busy && !_closed)
            {
                Action next = _whenQuiet;
                _whenQuiet = null;
                next();
            }

            TellSkipped();
        }

        private void TellSkipped()
        {
            if (!_closed && !_shell.Busy && !_shell.Asking) _shell.TellSkipped();
        }

        private void RememberWindow()
        {
            Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            bounds.Height -= _grewForLog; // next time the log starts closed
            if (bounds.Width < MinimumSize.Width || bounds.Height < MinimumSize.Height) return;
            Work.Settings.Window = new List<int> { bounds.X, bounds.Y, bounds.Width, bounds.Height };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _shell.Said -= AddToLog;
                _shell.MessageChanged -= ShowStatus;
                _shell.BusyChanged -= ShowBusy;
                _shell.Idle -= WhenIdle;
                Strings.Changed -= LanguageChanged;
                _tick.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
