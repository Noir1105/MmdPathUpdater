using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The main screen: the projects on top, the files they use
    /// below, and the buttons that fix them. It only shows things and passes the
    /// user's wishes on; what happens is decided in <see cref="Workspace"/>.
    ///
    ///   Add files / Add folder / drop --> Workspace.Add (background)       --> lists redrawn
    ///   Locate...                     --> pick a file --> Workspace.Locate --> next file needing attention
    ///   Search ...                    --> Workspace.Search (background, can be cancelled)
    ///   Clear fix                     --> Workspace.Clear
    ///   Preview...                    --> PreviewDialog
    ///   Apply fixes                   --> UpdateFlow.Apply
    /// </summary>
    internal sealed class FixPathsTab : UserControl
    {
        private const int ColStatus = 0, ColKind = 1, ColOld = 2, ColNew = 3, ColUsed = 4;
        private const int ProjFile = 0, ProjType = 1, ProjUsed = 2, ProjMissing = 3, ProjStatus = 4;

        private readonly Shell _shell;
        private readonly UpdateFlow _update;
        private readonly ToolTip _tips = Ui.Tips();
        private readonly SplitContainer _split;
        private readonly Label _projectsTitle, _filesTitle, _showLabel, _findLabel, _creditsTitle;
        private readonly TableLayoutPanel _creditHead, _creditList, _totals;
        private readonly FlowLayoutPanel _creditButtons;
        private readonly RowStyle _creditRow;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _menuLocate, _menuClear, _menuCopyOld, _menuCopyNew;

        private List<ProjectLine> _projects = new List<ProjectLine>();
        private List<PathRow> _rows = new List<PathRow>();
        private int _sortColumn = ColStatus; // what still needs the user is on top
        private bool _sortDescending;
        private List<CreditProject> _credits = new List<CreditProject>();
        private bool _redrawing;
        private bool _splitSet;
        private bool _creditsShown; // the part for MMD Credit Manager; Visible itself also says no while another tab is open
        private int _projectsRoom; // how high the project list is meant to be, room permitting

        /// <summary>What the project list shows for one project; worked out once per redraw.</summary>
        private sealed class ProjectLine
        {
            public ProjectFile Project;
            public string Used, Missing, Status, Tip;
            public Mark Mark;
        }

        public FixPathsTab(Shell shell, UpdateFlow update)
        {
            _shell = shell;
            _update = update;
            Font = Ui.Font;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            Padding = new Padding(Ui.Edge, Ui.Edge, Ui.Edge, Ui.Px(6));

            // ---- 1. Project files -------------------------------------------------------
            _projectsTitle = Ui.Middle(Ui.Label(bold: true));
            AddFiles = Ui.Button(Icons.AddFiles);
            AddFolder = Ui.Button(Icons.AddFolder);
            RemoveProject = Ui.Button(Icons.Remove);
            Reload = Ui.Button(Icons.Reload);
            Reopen = Ui.Button(Icons.History);
            Reload.Margin = Reopen.Margin = Padding.Empty;
            Reopen.Margin = new Padding(Ui.Gap, 0, 0, 0);

            ProjectGrid = Grids.New("Projects");
            ProjectGrid.VirtualMode = true;
            ProjectGrid.MultiSelect = true; // to remove several at once
            Grids.Column(ProjectGrid, "File", 300, fill: 100);
            Grids.Column(ProjectGrid, "Type", 60);
            Grids.Column(ProjectGrid, "Used", 86, number: true);
            Grids.Column(ProjectGrid, "Missing", 96, number: true);
            Grids.Column(ProjectGrid, "Status", 280);
            ProjectGrid.CellValueNeeded += ProjectValue;
            ProjectGrid.CellPainting += PaintProject;
            ProjectGrid.CellToolTipTextNeeded += ProjectTip;
            ProjectGrid.SelectionChanged += (s, e) => SelectionMoved();
            ProjectGrid.KeyDown += ProjectKey;
            ProjectGrid.Paint += (s, e) => Grids.PaintHint(ProjectGrid, e,
                Strings.Get("Fix.Summary.Empty") + Environment.NewLine + Strings.Get("Fix.DropTip"));

            TableLayoutPanel projectHead = HeaderRow(_projectsTitle, Flow(AddFiles, AddFolder, RemoveProject, Reload, Reopen));
            TableLayoutPanel top = Section(projectHead, ProjectGrid, null);

            // ---- 2. Files these projects use --------------------------------------------
            _filesTitle = Ui.Middle(Ui.Label(bold: true));
            _showLabel = Ui.Middle(Ui.Label());
            ShowMissing = Radio(true);
            ShowAll = Radio(false);
            _findLabel = Ui.Middle(Ui.Label());
            _findLabel.Margin = new Padding(Ui.Px(14), 0, Ui.Gap, 0);
            Find = new TextBox { Width = Ui.Px(170), Anchor = AnchorStyles.Left, Margin = Padding.Empty };

            FileGrid = Grids.New("Files");
            FileGrid.VirtualMode = true;
            foreach (DataGridViewColumn column in new DataGridViewColumn[]
                     {
                         Grids.Column(FileGrid, "Status", 132),
                         Grids.Column(FileGrid, "Kind", 86),
                         Grids.Column(FileGrid, "Old", 260, fill: 50),
                         Grids.Column(FileGrid, "New", 260, fill: 50),
                         Grids.Column(FileGrid, "Used", 56, number: true)
                     })
                column.SortMode = DataGridViewColumnSortMode.Programmatic;
            FileGrid.CellValueNeeded += FileValue;
            FileGrid.CellPainting += PaintFile;
            FileGrid.CellToolTipTextNeeded += FileTip;
            FileGrid.SelectionChanged += (s, e) => SelectionMoved();
            FileGrid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) LocateSelected();
            };
            FileGrid.CellMouseDown += FileMouseDown;
            FileGrid.ColumnHeaderMouseClick += (s, e) => SortBy(e.ColumnIndex);
            ShowSortArrow();
            FileGrid.KeyDown += FileKey;
            FileGrid.Paint += (s, e) => Grids.PaintHint(FileGrid, e, EmptyFilesHint());

            Locate = Ui.Button(Icons.Locate);
            SearchMine = Ui.Button(Icons.Search);
            SearchOther = Ui.Button(Icons.SearchFolder);
            ClearFix = Ui.Button(Icons.Clear);

            TableLayoutPanel fileHead = HeaderRow(_filesTitle, Flow(_showLabel, ShowMissing, ShowAll, _findLabel, Find));
            FlowLayoutPanel actions = Flow(Locate, SearchMine, SearchOther, ClearFix);
            actions.Margin = new Padding(0, Ui.Px(8), 0, 0);
            TableLayoutPanel bottom = Section(fileHead, FileGrid, actions);

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Orientation = Orientation.Horizontal,
                FixedPanel = FixedPanel.Panel1,
                SplitterWidth = Ui.Px(8),
                TabStop = false
            };
            _split.Panel1.Controls.Add(top);
            _split.Panel2.Controls.Add(bottom);
            _projectsRoom = Ui.Px(178);
            _split.SizeChanged += (s, e) => SetSplit();
            _split.MouseUp += (s, e) => _projectsRoom = _split.SplitterDistance; // the user moved the bar between the lists

            // ---- 3. MMD Credit Manager --------------------------------------------------
            // Not there at all for those who do not use it. With the box for .mcmp files unticked,
            // a low empty list says that they are left alone.
            _creditsTitle = Ui.Middle(Ui.Label(bold: true));
            Database = Tick();
            CreditFiles = Tick();
            CreditFiles.Margin = Padding.Empty;
            _creditHead = HeaderRow(_creditsTitle, Flow(Database, CreditFiles));
            _creditHead.Margin = new Padding(0, Ui.Px(10), 0, 0);

            CreditGrid = Grids.New("Credits");
            CreditGrid.VirtualMode = true;
            CreditGrid.MultiSelect = true;
            CreditGrid.AllowDrop = true;
            Grids.Column(CreditGrid, "File", 300, fill: 100);
            Grids.Column(CreditGrid, "Status", 280);
            CreditGrid.CellValueNeeded += CreditValue;
            CreditGrid.CellPainting += PaintCredit;
            CreditGrid.CellToolTipTextNeeded += (s, e) =>
            {
                string tip = CreditTipAt(e.RowIndex, e.ColumnIndex);
                if (tip.Length > 0) e.ToolTipText = tip;
            };
            CreditGrid.SelectionChanged += (s, e) => SelectionMoved();
            CreditGrid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) LocateInCredits();
            };
            CreditGrid.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = e.SuppressKeyPress = true;
                    LocateInCredits();
                }

                if (e.KeyCode != Keys.Delete) return;
                e.Handled = true;
                RemoveSelectedCredits();
            };
            CreditGrid.Paint += (s, e) => Grids.PaintHint(CreditGrid, e, Strings.Get(CreditFiles.Checked ? "Fix.Credits.Empty" : "Fix.Credits.Off"));
            CreditGrid.DragEnter += (s, e) =>
                e.Effect = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop) && !_shell.Busy && !_shell.Asking
                    ? DragDropEffects.Copy : DragDropEffects.None;
            CreditGrid.DragDrop += (s, e) =>
            {
                // Afterwards, not from inside the drop: Explorer waits for this to return.
                if (e.Data?.GetData(DataFormats.FileDrop) is string[] dropped) BeginInvoke((Action)(() => AddCredits(dropped)));
            };

            AddCreditFiles = Ui.Button(Icons.AddFiles);
            AddCreditFolder = Ui.Button(Icons.AddFolder);
            RemoveCredit = Ui.Button(Icons.Remove);
            _creditButtons = Flow(AddCreditFiles, AddCreditFolder, RemoveCredit);
            _creditButtons.FlowDirection = FlowDirection.TopDown;
            _creditButtons.Margin = new Padding(Ui.Gap, 0, 0, 0);
            foreach (Control button in _creditButtons.Controls)
            {
                button.Margin = new Padding(0, 0, 0, Ui.Px(3));
                button.Anchor = AnchorStyles.Left | AnchorStyles.Right; // all as wide as the widest
            }

            CreditGrid.Margin = new Padding(0, 0, 0, Ui.Px(3));
            _creditList = Ui.Table(2, 1);
            _creditList.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _creditList.Dock = DockStyle.Fill;
            _creditList.Margin = new Padding(0, Ui.Px(6), 0, 0);
            _creditList.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _creditList.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _creditList.Controls.Add(CreditGrid, 0, 0);
            _creditList.Controls.Add(_creditButtons, 1, 0);
            _creditHead.Visible = _creditList.Visible = false;

            // ---- totals and saving ------------------------------------------------------
            Summary = Ui.Middle(Ui.Label());
            Summary.AutoSize = false;
            Summary.AutoEllipsis = true;
            Summary.Dock = DockStyle.Fill;
            Summary.Margin = Padding.Empty;
            Preview = Ui.Button(Icons.Preview);
            Apply = Ui.Button(Icons.Save, important: true);
            Apply.Margin = Padding.Empty;

            _totals = Ui.Table(2, 1);
            _totals.AutoSize = true;
            _totals.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _totals.Dock = DockStyle.Fill;
            _totals.Margin = new Padding(0, Ui.Px(8), 0, 0);
            _totals.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            _totals.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _totals.Controls.Add(Summary, 0, 0);
            _totals.Controls.Add(Flow(Preview, Apply), 1, 0);

            TableLayoutPanel root = Ui.Table(1, 4);
            root.Dock = DockStyle.Fill;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _creditRow = new RowStyle(SizeType.Absolute, 0); // its height is set in Redraw: Windows Forms does not reliably notice when it changes
            root.RowStyles.Add(_creditRow);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(_split, 0, 0);
            root.Controls.Add(_creditHead, 0, 1);
            root.Controls.Add(_creditList, 0, 2);
            root.Controls.Add(_totals, 0, 3);
            Controls.Add(root);

            // ---- right-click on a file --------------------------------------------------
            _menuLocate = new ToolStripMenuItem();
            _menuClear = new ToolStripMenuItem();
            _menuCopyOld = new ToolStripMenuItem();
            _menuCopyNew = new ToolStripMenuItem();
            _menuLocate.Click += (s, e) => LocateSelected();
            _menuClear.Click += (s, e) => ClearSelected();
            _menuCopyOld.Click += (s, e) => CopyLocation(newOne: false);
            _menuCopyNew.Click += (s, e) => CopyLocation(newOne: true);
            _menu = new ContextMenuStrip { Font = Ui.Font };
            _menu.Items.AddRange(new ToolStripItem[] { _menuLocate, _menuClear, new ToolStripSeparator(), _menuCopyOld, _menuCopyNew });
            _menu.Opening += (s, e) =>
            {
                PathRow row = SelectedRow;
                e.Cancel = row == null || _shell.Busy;
                if (e.Cancel) return;
                _menuLocate.Enabled = CanLocate(row);
                _menuClear.Enabled = CanClear(row);
                _menuCopyNew.Enabled = row.Status == RowStatus.Fixed;
            };
            FileGrid.ContextMenuStrip = _menu;

            // ---- what the buttons do ----------------------------------------------------
            AddFiles.Click += (s, e) => AddPicked(folder: false);
            AddFolder.Click += (s, e) => AddPicked(folder: true);
            RemoveProject.Click += (s, e) => RemoveSelected();
            Reload.Click += (s, e) => ReloadAll();
            Reopen.Click += (s, e) => ReopenLast();
            Locate.Click += (s, e) => LocateSelected();
            SearchMine.Click += (s, e) => Search(null);
            SearchOther.Click += (s, e) => SearchPicked();
            ClearFix.Click += (s, e) => ClearSelected();
            Database.CheckedChanged += (s, e) => DatabaseTicked();
            CreditFiles.CheckedChanged += (s, e) => CreditFilesTicked();
            AddCreditFiles.Click += (s, e) => AddCredits(_shell.Busy ? null : _shell.Prompts.PickCreditFiles(_shell.Owner));
            AddCreditFolder.Click += (s, e) => AddCredits(_shell.Busy ? null : _shell.Prompts.PickCreditFolders(_shell.Owner));
            RemoveCredit.Click += (s, e) => RemoveSelectedCredits();
            Preview.Click += (s, e) => ShowPreview();
            Apply.Click += (s, e) => _update.Apply();
            ShowMissing.CheckedChanged += (s, e) =>
            {
                if (ShowMissing.Checked) RedrawFiles();
            };
            ShowAll.CheckedChanged += (s, e) =>
            {
                if (ShowAll.Checked) RedrawFiles();
            };
            Find.TextChanged += (s, e) => RedrawFiles();

            _shell.Changed += Redraw;
            _shell.BusyChanged += UpdateButtons;

            ApplyTexts();
        }

        // ---- For the main window and the tests ------------------------------------------

        internal DataGridView ProjectGrid { get; }

        internal DataGridView FileGrid { get; }

        internal Button AddFiles { get; }

        internal Button AddFolder { get; }

        internal Button RemoveProject { get; }

        internal Button Reload { get; }

        internal Button Reopen { get; }

        internal RadioButton ShowMissing { get; }

        internal RadioButton ShowAll { get; }

        internal TextBox Find { get; }

        internal Button Locate { get; }

        internal Button SearchMine { get; }

        internal Button SearchOther { get; }

        internal Button ClearFix { get; }

        /// <summary>"Update the database".</summary>
        internal CheckBox Database { get; }

        /// <summary>"Update .mcmp files".</summary>
        internal CheckBox CreditFiles { get; }

        /// <summary>The .mcmp files. Low and empty while <see cref="CreditFiles"/> is not ticked.</summary>
        internal DataGridView CreditGrid { get; }

        internal Button AddCreditFiles { get; }

        internal Button AddCreditFolder { get; }

        internal Button RemoveCredit { get; }

        internal Label Summary { get; }

        internal Button Preview { get; }

        internal Button Apply { get; }

        /// <summary>The files in the list right now, in the order shown.</summary>
        internal IReadOnlyList<PathRow> ShownRows => _rows;

        internal ProjectFile SelectedProject
        {
            get
            {
                int index = Grids.Selected(ProjectGrid);
                return index >= 0 && index < _projects.Count ? _projects[index].Project : null;
            }
        }

        /// <summary>Every project selected in the list, from top to bottom.</summary>
        internal List<ProjectFile> SelectedProjects
            => ProjectGrid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).Where(i => i >= 0 && i < _projects.Count)
                          .OrderBy(i => i).Select(i => _projects[i].Project).ToList();

        internal PathRow SelectedRow
        {
            get
            {
                int index = Grids.Selected(FileGrid);
                return index >= 0 && index < _rows.Count ? _rows[index] : null;
            }
        }

        /// <summary>Puts the user on the row for a file, if it is in the list. For keeping one's place.</summary>
        internal bool SelectFile(string originalPath) => SelectRow(r => PathText.Same(r.OriginalPath, originalPath));

        private bool SelectRow(Predicate<PathRow> which)
        {
            int index = _rows.FindIndex(which);
            if (index < 0) return false;
            Grids.Select(FileGrid, index);
            UpdateButtons();
            return true;
        }

        private Workspace Work => _shell.Workspace;

        // ---- Words -----------------------------------------------------------------------

        /// <summary>Sets every word on this screen in the language now in use.</summary>
        internal void ApplyTexts()
        {
            _projectsTitle.Text = Strings.Get("Fix.Projects");
            Say(AddFiles, "Fix.AddFiles", "Tip.Fix.AddFiles");
            Say(AddFolder, "Fix.AddFolder", "Tip.Fix.AddFolder");
            Say(RemoveProject, "Fix.Remove", "Tip.Fix.Remove");
            Say(Reload, "Fix.Reload", "Tip.Fix.Reload");
            Say(Reopen, "Fix.Reopen");

            ProjectGrid.AccessibleName = Strings.Get("Fix.Projects");
            Grids.Head(ProjectGrid.Columns[ProjFile], Strings.Get("Fix.Col.File"));
            Grids.Head(ProjectGrid.Columns[ProjType], Strings.Get("Fix.Col.Type"), Strings.Get("Tip.Projects.Type"));
            Grids.Head(ProjectGrid.Columns[ProjUsed], Strings.Get("Fix.Col.Used"));
            Grids.Head(ProjectGrid.Columns[ProjMissing], Strings.Get("Fix.Col.Missing"));
            Grids.Head(ProjectGrid.Columns[ProjStatus], Strings.Get("Fix.Col.Status"));

            _filesTitle.Text = Strings.Get("Fix.Files");
            _showLabel.Text = Strings.Get("Fix.Show");
            ShowMissing.Text = Strings.Get("Fix.Show.Missing");
            ShowAll.Text = Strings.Get("Fix.Show.All");
            _findLabel.Text = Strings.Get("Fix.Find");
            Find.AccessibleName = Strings.Get("Fix.Find");
            _tips.SetToolTip(_findLabel, Ui.Wrap(Strings.Get("Tip.Fix.Find")));
            _tips.SetToolTip(Find, Ui.Wrap(Strings.Get("Tip.Fix.Find")));

            FileGrid.AccessibleName = Strings.Get("Fix.Files");
            Grids.Head(FileGrid.Columns[ColStatus], Strings.Get("Fix.Col.RowStatus"), Strings.Get("Tip.Files.Status"));
            Grids.Head(FileGrid.Columns[ColKind], Strings.Get("Fix.Col.Kind"), Strings.Get("Tip.Files.Kind"));
            Grids.Head(FileGrid.Columns[ColOld], Strings.Get("Fix.Col.Old"), Strings.Get("Tip.Files.Old"));
            Grids.Head(FileGrid.Columns[ColNew], Strings.Get("Fix.Col.New"));
            Grids.Head(FileGrid.Columns[ColUsed], Strings.Get("Fix.Col.UsedCount"), Strings.Get("Tip.Files.Used"));

            Say(Locate, "Fix.Locate", "Tip.Fix.Locate");
            Say(SearchMine, "Fix.SearchMine", "Tip.Fix.SearchMine");
            Say(SearchOther, "Fix.SearchOther", "Tip.Fix.SearchOther");
            Say(ClearFix, "Fix.Clear", "Tip.Fix.Clear");
            _creditsTitle.Text = Strings.Get("Fix.Credits");
            Say(Database, "Fix.Credits.Database", "Tip.Fix.Credits.Database");
            Say(CreditFiles, "Fix.Credits.Projects", "Tip.Fix.Credits.Projects");
            _tips.SetToolTip(_creditsTitle, Ui.Wrap(Strings.Get("Tip.Settings.Credits")));
            CreditGrid.AccessibleName = Strings.Get("Fix.Credits");
            Grids.Head(CreditGrid.Columns[0], Strings.Get("Fix.Col.File"));
            Grids.Head(CreditGrid.Columns[1], Strings.Get("Fix.Col.Status"));
            Say(AddCreditFiles, "Fix.AddFiles", "Tip.Fix.Credits.AddFiles");
            Say(AddCreditFolder, "Fix.AddFolder", "Tip.Fix.Credits.AddFolder");
            Say(RemoveCredit, "Fix.Remove", "Tip.Fix.Credits.Remove");

            Say(Preview, "Fix.Preview", "Tip.Fix.Preview");
            Say(Apply, "Fix.Apply", "Tip.Fix.Apply");

            _menuLocate.Text = Strings.Get("Fix.Locate");
            _menuClear.Text = Strings.Get("Fix.Clear");
            _menuCopyOld.Text = Strings.Get("Menu.CopyOld");
            _menuCopyNew.Text = Strings.Get("Menu.CopyNew");

            Redraw(); // the totals, and what the lists say, are words too
        }

        /// <summary>The words on a button, and a tooltip where there is more to say than the button itself says.</summary>
        private void Say(ButtonBase button, string text, string tip = null)
        {
            button.Text = Strings.Get(text);
            _tips.SetToolTip(button, tip == null ? null : Ui.Wrap(Strings.Get(tip)));
        }

        // ---- Drawing the lists -----------------------------------------------------------

        /// <summary>Draws both lists again from the session, keeping the user's place.</summary>
        internal void Redraw()
        {
            if (_shell.Busy) return; // the session is being worked on; it is drawn again when that ends

            RelocationSession session = Work.Session;
            string project = SelectedProject?.FilePath;
            var together = new HashSet<string>(SelectedProjects.Select(p => PathText.Key(p.FilePath)));
            Dictionary<ProjectFile, ProjectTally> tally = session.Tally();
            _projects = MostUrgentFirst(session.Projects.Select(p => Line(p, tally[p])).ToList());
            CreditProject credit = SelectedCredits.FirstOrDefault();
            bool creditFiles = Work.Settings.UpdateCreditProjects;
            _credits = creditFiles ? session.Credits.Files.ToList() : new List<CreditProject>();

            _redrawing = true;
            try
            {
                ProjectGrid.RowCount = _projects.Count;
                int p = project == null ? -1 : _projects.FindIndex(l => PathText.Same(l.Project.FilePath, project));
                Grids.Select(ProjectGrid, p >= 0 ? p : Math.Min(_projects.Count - 1, 0));
                if (p >= 0 && together.Count > 1)
                {
                    for (int i = 0; i < _projects.Count; i++)
                        if (together.Contains(PathText.Key(_projects[i].Project.FilePath))) ProjectGrid.Rows[i].Selected = true;
                }

                Database.Checked = Work.Settings.UpdateDatabase && Work.KnowsCreditManager;
                CreditFiles.Checked = creditFiles;
                _creditsShown = Work.UsesCreditManager;
                _creditHead.Visible = _creditList.Visible = _creditsShown;
                _creditButtons.Visible = CreditGrid.ColumnHeadersVisible = creditFiles;
                // The headings and three files, more than that scroll; or, when off, just the note.
                int listHeight = creditFiles ? Math.Max(Ui.Px(115), _creditButtons.PreferredSize.Height) : Ui.Px(36);
                _creditRow.Height = _creditsShown ? listHeight + CreditGrid.Margin.Vertical + _creditList.Margin.Vertical : 0;
                Database.Text = Strings.Get("Fix.Credits.Database")
                                + (Work.DatabaseChanges > 0 ? Strings.Get("Fix.Credits.Database.Count", Work.DatabaseChanges) : "");
                KeepRoom();
                CreditGrid.RowCount = _credits.Count;
                int c = credit == null ? -1 : _credits.FindIndex(l => PathText.Same(l.File, credit.File));
                Grids.Select(CreditGrid, c >= 0 ? c : Math.Min(_credits.Count - 1, 0));
            }
            finally
            {
                _redrawing = false;
            }

            ProjectGrid.Invalidate();
            CreditGrid.Invalidate();
            Summary.Text = Describe.Summary(session, Work.CreditRows);
            RedrawFiles();
        }

        /// <summary>
        /// Draws only the list of files again: all that a click on "Show" or a heading, or a letter
        /// typed in "Find", can change.
        /// </summary>
        private void RedrawFiles()
        {
            if (_shell.Busy) return;

            string file = SelectedRow?.Id;
            int fileIndex = Grids.Selected(FileGrid);
            _rows = Sorted(Work.Rows.Where(Wanted)).ToList();

            _redrawing = true;
            try
            {
                FileGrid.RowCount = _rows.Count;
                int f = file == null ? -1 : _rows.FindIndex(r => r.Id == file);
                if (f < 0) f = Math.Min(Math.Max(fileIndex, 0), _rows.Count - 1); // its row went away: stay at the same height
                Grids.Select(FileGrid, f);
            }
            finally
            {
                _redrawing = false;
            }

            FileGrid.Invalidate();
            UpdateButtons();
        }

        /// <summary>
        /// Projects with something left to do on top, otherwise in the order they were added.
        /// A project and its effect file stay together: the more urgent of the two decides.
        /// </summary>
        private static List<ProjectLine> MostUrgentFirst(List<ProjectLine> lines)
        {
            Func<ProjectLine, string> pair = l => PathText.Key(System.IO.Path.ChangeExtension(l.Project.FilePath, null));
            Dictionary<string, int> urgency = lines.GroupBy(pair).ToDictionary(g => g.Key, g => g.Min(l => Urgency(l.Mark)));
            return lines.OrderBy(l => urgency[pair(l)]).ToList();
        }

        private static int Urgency(Mark mark)
        {
            switch (mark)
            {
                case Mark.Missing: return 0;
                case Mark.Problem: return 1; // cannot be read
                case Mark.Fixed: return 2;   // ready to be applied
                default: return 3;
            }
        }

        private static ProjectLine Line(ProjectFile project, ProjectTally tally)
        {
            return new ProjectLine
            {
                Project = project,
                Used = project.CanBeChanged ? tally.Used.ToString() : "-",
                Missing = project.CanBeChanged ? tally.Missing.ToString() : "-",
                Status = Describe.Project(project, tally),
                Tip = Describe.ProjectTip(project),
                Mark = Marks.For(project, tally)
            };
        }

        /// <summary>Does the "Show" choice and the "Find" box let this file into the list?</summary>
        private bool Wanted(PathRow row)
        {
            if (ShowMissing.Checked && !row.NeedsAttention && row.Status != RowStatus.Fixed) return false;

            string find = Find.Text.Trim();
            if (find.Length == 0) return true;
            return Holds(row.OriginalPath, find) || Holds(row.NewPath, find)
                   || Holds(Describe.Status(row), find) || Holds(Strings.Of(row.Kind), find);
        }

        private static bool Holds(string text, string part)
            => text != null && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        private IEnumerable<PathRow> Sorted(IEnumerable<PathRow> rows)
        {
            Func<PathRow, IComparable> key;
            switch (_sortColumn)
            {
                case ColStatus: key = r => Urgency(r); break;
                case ColKind: key = r => Strings.Of(r.Kind); break;
                case ColOld: key = r => r.OriginalPath.ToUpperInvariant(); break;
                case ColNew: key = r => Describe.NewLocation(r).ToUpperInvariant(); break;
                case ColUsed: key = r => r.UsedCount; break;
                default: return rows;
            }

            // Both keep rows with the same value in their original order.
            return _sortDescending ? rows.OrderByDescending(key) : rows.OrderBy(key);
        }

        /// <summary>Sorting by status puts what needs the user first.</summary>
        private static int Urgency(PathRow row)
        {
            switch (row.Status)
            {
                case RowStatus.Missing: return 0;
                case RowStatus.NeedsChoice: return 1;
                case RowStatus.Problem: return 2;
                case RowStatus.Unknown: return 3;
                case RowStatus.Fixed: return 4;
                case RowStatus.Ok: return 5;
                default: return 6;
            }
        }

        /// <summary>A click on a column heading: sort by it, then the other way round, then by status again.</summary>
        internal void SortBy(int column)
        {
            if (column < 0 || column >= FileGrid.ColumnCount) return;

            if (_sortColumn != column)
            {
                _sortColumn = column;
                _sortDescending = false;
            }
            else if (!_sortDescending)
            {
                _sortDescending = true;
            }
            else
            {
                _sortColumn = ColStatus;
                _sortDescending = false;
            }

            ShowSortArrow();
            RedrawFiles();
        }

        private void ShowSortArrow()
        {
            for (int i = 0; i < FileGrid.ColumnCount; i++)
            {
                FileGrid.Columns[i].HeaderCell.SortGlyphDirection =
                    i != _sortColumn ? SortOrder.None : _sortDescending ? SortOrder.Descending : SortOrder.Ascending;
            }
        }

        private string EmptyFilesHint()
        {
            if (_projects.Count == 0) return "";
            if (Find.Text.Trim().Length > 0) return Strings.Get("Fix.NoMatch");
            return ShowMissing.Checked ? Strings.Get("Search.NothingMissing") : "";
        }

        private void ProjectValue(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _projects.Count) return;
            ProjectLine line = _projects[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case ProjFile: e.Value = line.Project.FilePath; break;
                case ProjType: e.Value = Strings.Of(line.Project.Type); break;
                case ProjUsed: e.Value = line.Used; break;
                case ProjMissing: e.Value = line.Missing; break;
                case ProjStatus: e.Value = line.Status; break;
            }
        }

        private void PaintProject(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _projects.Count) return;
            ProjectLine line = _projects[e.RowIndex];
            if (e.ColumnIndex == ProjFile) Grids.PaintLocation(e, line.Project.FilePath);
            else if (e.ColumnIndex == ProjStatus) Grids.PaintMarked(e, line.Mark, line.Status);
        }

        private void ProjectTip(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            string tip = ProjectTipAt(e.RowIndex, e.ColumnIndex);
            if (tip.Length > 0) e.ToolTipText = tip;
        }

        /// <summary>What the tooltip of a cell in the project list says. Empty leaves it to the list itself.</summary>
        internal string ProjectTipAt(int row, int column)
        {
            if (row < 0 || row >= _projects.Count) return "";
            ProjectLine line = _projects[row];
            if (column == ProjFile) return Grids.IfCut(ProjectGrid, column, line.Project.FilePath);
            return column == ProjStatus && line.Tip.Length > 0 ? Ui.Wrap(line.Tip) : "";
        }

        private void FileValue(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rows.Count) return;
            PathRow row = _rows[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case ColStatus: e.Value = Describe.Status(row); break;
                case ColKind: e.Value = Strings.Of(row.Kind); break;
                case ColOld: e.Value = row.OriginalPath; break;
                case ColNew: e.Value = Describe.NewLocation(row); break;
                case ColUsed: e.Value = row.UsedCount.ToString(); break;
            }
        }

        private void PaintFile(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rows.Count) return;
            PathRow row = _rows[e.RowIndex];
            switch (e.ColumnIndex)
            {
                case ColStatus:
                    Grids.PaintMarked(e, Marks.For(row), Describe.Status(row));
                    break;
                case ColOld:
                    Grids.PaintLocation(e, row.OriginalPath);
                    break;
                case ColNew:
                    if (row.Status == RowStatus.Fixed) Grids.PaintLocation(e, row.NewPath);
                    else Grids.PaintLocation(e, Describe.NewLocation(row), Ui.Quiet); // a remark, not a location
                    break;
            }
        }

        private void FileTip(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            string tip = FileTipAt(e.RowIndex, e.ColumnIndex);
            if (tip.Length > 0) e.ToolTipText = tip;
        }

        /// <summary>
        /// What the tooltip of a cell in the file list says: a location that is cut short in the
        /// list, and for a file with a problem what is wrong and what to do. Empty leaves it to the list itself.
        /// </summary>
        internal string FileTipAt(int rowIndex, int column)
        {
            if (rowIndex < 0 || rowIndex >= _rows.Count) return "";
            PathRow row = _rows[rowIndex];
            string remark = Describe.Tip(row);

            if (column == ColOld) return Grids.IfCut(FileGrid, column, row.OriginalPath);
            if (column == ColNew && row.Status == RowStatus.Fixed)
            {
                string path = Grids.IfCut(FileGrid, column, row.NewPath);
                return path.Length == 0 || remark.Length == 0 ? path + Ui.Wrap(remark) : path + Environment.NewLine + Ui.Wrap(remark);
            }

            return (column == ColStatus || column == ColNew) && remark.Length > 0 ? Ui.Wrap(remark) : "";
        }

        // ---- Which buttons can be pressed ------------------------------------------------

        private void SelectionMoved()
        {
            if (!_redrawing) UpdateButtons();
        }

        private static bool CanLocate(PathRow row)
            => row != null && row.Status != RowStatus.Ok && row.Status != RowStatus.Ignored;

        private static bool CanClear(PathRow row)
            => row != null && (row.Status == RowStatus.Fixed || row.Status == RowStatus.Problem);

        internal void UpdateButtons()
        {
            // While work runs in the background the session must not be looked at from here.
            // The buttons are greyed only once the work has taken a moment (see Shell).
            if (_shell.Busy)
            {
                if (!_shell.LooksBusy) return;
                foreach (Control control in new Control[]
                         {
                             AddFiles, AddFolder, RemoveProject, Reload, Reopen, Locate, SearchMine, SearchOther,
                             ClearFix, Database, CreditFiles, AddCreditFiles, AddCreditFolder, RemoveCredit,
                             Preview, Apply
                         })
                    control.Enabled = false;
                return;
            }

            PathRow row = SelectedRow;
            bool somethingMissing = Work.Rows.Any(Work.IsSought);

            AddFiles.Enabled = AddFolder.Enabled = true;
            RemoveProject.Enabled = SelectedProject != null;
            Reload.Enabled = CanReload;
            Reopen.Visible = Work.CanReopen;
            Reopen.Enabled = true;
            Locate.Enabled = CanLocate(row);
            SearchMine.Enabled = SearchOther.Enabled = somethingMissing;
            ClearFix.Enabled = CanClear(row);
            Database.Enabled = CreditFiles.Enabled = AddCreditFiles.Enabled = AddCreditFolder.Enabled = true;
            RemoveCredit.Enabled = SelectedCredits.Count > 0;
            Preview.Enabled = Apply.Enabled = Work.CanApply;
        }

        private bool CanReload => Work.Session.Projects.Count + Work.Session.Credits.Files.Count > 0;

        // ---- Keys and the mouse ----------------------------------------------------------

        private void FileKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Control && !e.Alt)
            {
                e.Handled = e.SuppressKeyPress = true; // otherwise Enter moves down a row
                LocateSelected();
            }
            else if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                ClearSelected();
            }
        }

        private void ProjectKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                RemoveSelected();
            }
            else if (e.KeyCode == Keys.Enter)
            {
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        /// <summary>A right-click first moves to the row under the mouse, so the menu is about that row.</summary>
        private void FileMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.RowIndex < _rows.Count)
                Grids.Select(FileGrid, e.RowIndex);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                Find.Focus();
                Find.SelectAll();
                return true;
            }

            if (keyData == Keys.F5)
            {
                ReloadAll();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---- Projects --------------------------------------------------------------------

        private void AddPicked(bool folder)
        {
            if (_shell.Busy) return;

            Add(folder ? _shell.Prompts.PickProjectFolders(_shell.Owner) : _shell.Prompts.PickProjectFiles(_shell.Owner));
        }

        /// <summary>Adds project files, or every project in the folders given. Also used for things dropped on the window.</summary>
        internal void Add(IEnumerable<string> filesOrFolders)
        {
            if (_shell.Busy || filesOrFolders == null) return;
            List<string> inputs = filesOrFolders.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            if (inputs.Count == 0) return;

            _shell.Run((cancel, progress) => Work.Add(inputs, cancel, progress), outcome =>
            {
                if (outcome.NothingFound)
                {
                    if (!_shell.TellSkipped()) _shell.Prompts.Tell(_shell.Owner, Strings.Get("Dialog.NoProjects"), Severity.Info);
                    return;
                }

                // Show the newcomer, and the first of its files that needs the user.
                if (outcome.Added.Count > 0)
                {
                    int index = _projects.FindIndex(l => ReferenceEquals(l.Project, outcome.Added[0]));
                    if (index >= 0) Grids.Select(ProjectGrid, index);
                    SelectNextNeedingAttention(-1);
                }

                UpdateButtons();
                OfferAutoBackups(outcome);
            }, canCancel: true);
        }

        /// <summary>
        /// Copies made by the MMBackup plugin are not added without asking: there can be
        /// dozens for every project. If they are wanted, the user stays where they were in the list.
        /// </summary>
        private void OfferAutoBackups(AddOutcome outcome)
        {
            if (outcome.AutoBackups.Count == 0) return;
            if (!_shell.Prompts.AskYesNo(_shell.Owner, Strings.Get("Dialog.AutoBackups", outcome.AutoBackupCount))) return;
            _shell.Run((cancel, progress) => Work.Add(outcome.AutoBackups, cancel, progress), again => UpdateButtons(), canCancel: true);
        }

        private void RemoveSelected()
        {
            if (_shell.Busy) return;
            ProjectFile[] projects = SelectedProjects.ToArray();
            if (projects.Length == 0) return;

            // Only something that would be lost is worth a question, and one question is enough for all of them.
            if (projects.Any(p => Work.Session.FixedIn(p) > 0)
                && !_shell.Ask(Questions.RemoveProject, Strings.Get("Confirm.RemoveProject.Title"),
                               (projects.Length == 1 ? projects[0].FileName : Strings.Get("Confirm.RemoveProject.Many", projects.Length))
                               + Environment.NewLine + Environment.NewLine + Strings.Get("Confirm.RemoveProject.Text"),
                               Strings.Get("Confirm.RemoveProject.Go")))
                return;

            _shell.Run((cancel, progress) => Work.Remove(projects));
        }

        private void ReloadAll()
        {
            if (_shell.Busy || !CanReload) return;
            _shell.Run((cancel, progress) => Work.ReloadAll(cancel, progress), outcome => UpdateButtons(), canCancel: true);
        }

        private void ReopenLast()
        {
            if (_shell.Busy || !Work.CanReopen) return;
            SavedSession last = Work.LastSession;
            _shell.Run((cancel, progress) => Work.Reopen(last), again => SelectNextNeedingAttention(-1));
        }

        // ---- MMD Credit Manager ----------------------------------------------------------

        /// <summary>
        /// Things dropped on the window. A .mcmp file can only belong in its own list; all else is
        /// about projects. (A folder dropped on that list itself is looked through for .mcmp files.)
        /// </summary>
        internal void AddDropped(IEnumerable<string> filesOrFolders)
        {
            ILookup<bool, string> kinds = filesOrFolders.Where(p => !string.IsNullOrWhiteSpace(p)).ToLookup(CreditProject.Is);
            List<string> projects = kinds[false].ToList();
            if (kinds[true].Any()) AddCredits(kinds[true], () => Add(projects));
            else Add(projects);
        }

        internal void AddCredits(IEnumerable<string> filesOrFolders, Action then = null)
        {
            if (_shell.Busy || filesOrFolders == null) return;
            List<string> inputs = filesOrFolders.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            if (inputs.Count == 0) return;
            _shell.Run((cancel, progress) => Work.AddCreditProjects(inputs, cancel, progress), added =>
            {
                if (added > 0) SelectNextNeedingAttention(-1);
                if (added < 0 && !_shell.TellSkipped()) _shell.Prompts.Tell(_shell.Owner, Strings.Get("Dialog.NoCredits"), Severity.Info);
                then?.Invoke();
            }, canCancel: true);
        }

        private void RemoveSelectedCredits()
        {
            List<CreditProject> files = SelectedCredits;
            if (_shell.Busy || files.Count == 0) return;
            _shell.Run((cancel, progress) => Work.RemoveCreditProjects(files));
        }

        /// <summary>A double-click on a .mcmp file: goes to its first missing folder in the list of files (or else the first on a server), and asks for it.</summary>
        private void LocateInCredits()
        {
            CreditProject file = SelectedCredits.FirstOrDefault();
            if (_shell.Busy || file == null) return;

            // Where a missing file of a project is in such a folder, that file stands for it.
            if (file.NotFound.Concat(file.NotChecked).Any(folder => SelectRow(r => r.NeedsAttention && (PathText.Same(r.OriginalPath, folder) || PathText.IsInside(r.OriginalPath, folder)))))
                LocateSelected();
        }

        internal List<CreditProject> SelectedCredits
            => CreditGrid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).Where(i => i >= 0 && i < _credits.Count)
                         .OrderBy(i => i).Select(i => _credits[i]).ToList();

        /// <summary>The first time, the database has to be found; without it the tick goes away again.</summary>
        private void DatabaseTicked()
        {
            if (_redrawing || _shell.Busy) return;
            if (!Database.Checked)
            {
                _shell.Run((cancel, progress) => Work.SetUpdateDatabase(false));
                return;
            }

            // In the background: finding out what would change may mean reading backups.
            _update.NeedCreditManager(known => _shell.Run((cancel, progress) => Work.SetUpdateDatabase(known)));
        }

        private void CreditFilesTicked()
        {
            if (_redrawing || _shell.Busy) return;
            bool on = CreditFiles.Checked;
            _shell.Run((cancel, progress) => Work.SetUpdateCreditProjects(on, cancel, progress), canCancel: on);
        }

        private void CreditValue(object sender, DataGridViewCellValueEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _credits.Count) return;
            e.Value = e.ColumnIndex == 0 ? _credits[e.RowIndex].File : Describe.Credits(_credits[e.RowIndex]);
        }

        private void PaintCredit(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.RowIndex >= _credits.Count) return;
            CreditProject file = _credits[e.RowIndex];
            if (e.ColumnIndex == 0) Grids.PaintLocation(e, file.File);
            else Grids.PaintMarked(e, Marks.For(file), Describe.Credits(file));
        }

        internal string CreditTipAt(int row, int column)
        {
            if (row < 0 || row >= _credits.Count) return "";
            return column == 0 ? Grids.IfCut(CreditGrid, column, _credits[row].File) : Describe.CreditsTip(_credits[row]);
        }

        // ---- Fixing ----------------------------------------------------------------------

        /// <summary>"Locate...": for a file with several candidates the list of them comes first.</summary>
        internal void LocateSelected()
        {
            PathRow row = SelectedRow;
            if (_shell.Busy || !CanLocate(row)) return;
            string id = row.Id;
            int place = _rows.IndexOf(row);

            string file = null;
            if (row.Status == RowStatus.NeedsChoice && row.Candidates.Count > 0)
            {
                CandidateChoice choice = _shell.Prompts.Choose(_shell.Owner, row, out file);
                if (choice == CandidateChoice.Skip) return;
                if (choice == CandidateChoice.Browse) file = null;
            }

            if (file == null) file = Browse(row);
            if (string.IsNullOrEmpty(file)) return;

            // The projects may have been read again while the dialog was open: find the row anew.
            row = Work.RowById(id);
            if (row == null || _shell.Busy) return;

            _shell.Run((cancel, progress) => Work.Locate(row, file), problem =>
            {
                if (problem != null && problem.Severity == Severity.Error)
                    _shell.Prompts.Tell(_shell.Owner, ResultList.Sentence(problem), Severity.Error);

                PathRow now = Work.RowById(id);
                if (now != null && !now.NeedsAttention) SelectNextNeedingAttention(place - 1); // the fixed row moved down: go on from where it was
                else SelectRow(r => r.Id == id);
            });
        }

        private string Browse(PathRow row)
        {
            string name = PathText.FileName(row.OriginalPath);
            if (row.IsFolder) return _shell.Prompts.PickFolder(_shell.Owner, Strings.Get("Dialog.Locate", name), Work.WhereToStartLooking(row));
            string extension = PathText.Extension(row.OriginalPath);
            string filter = Strings.Get("Dialog.Locate.Filter", extension);
            if (extension.Length < 2 || extension.IndexOfAny(new[] { '|', ';', '*', '?' }) >= 0 || filter.Split('|').Length != 4)
            {
                // No usable extension: offer "All files" alone, which is the second half of the usual choice.
                string[] parts = Strings.Get("Dialog.Locate.Filter", ".x").Split('|');
                filter = parts.Length == 4 ? parts[2] + "|" + parts[3] : "*.*|*.*";
            }

            if (name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) name = "";
            return _shell.Prompts.PickFile(_shell.Owner, Strings.Get("Dialog.Locate", name), filter, Work.WhereToStartLooking(row), name);
        }

        /// <summary>Moves on to the next file that still needs the user, so they can work down the list.</summary>
        private void SelectNextNeedingAttention(int after)
        {
            // The list can have become shorter than that: locating a folder can settle others too.
            int next = _rows.FindIndex(Math.Min(Math.Max(0, after + 1), _rows.Count), r => r.NeedsAttention);
            if (next < 0) next = _rows.FindIndex(r => r.NeedsAttention);
            if (next >= 0) Grids.Select(FileGrid, next);
            UpdateButtons();
        }

        /// <summary>"Clear fix", or the Delete key.</summary>
        internal void ClearSelected()
        {
            PathRow row = SelectedRow;
            if (_shell.Busy || !CanClear(row)) return;
            _shell.Run((cancel, progress) => Work.Clear(row)); // in the background: it may mean reading backups
        }

        private void SearchPicked()
        {
            if (_shell.Busy) return;
            string folder = _shell.Prompts.PickFolder(_shell.Owner, Strings.Get("Dialog.SearchFolder"), Work.WhereToStartLooking(null));
            if (!string.IsNullOrEmpty(folder)) Search(folder);
        }

        /// <param name="folder">The folder to look in, or null for "My asset folders".</param>
        internal void Search(string folder)
        {
            if (_shell.Busy) return;

            _shell.Run((cancel, progress) => folder == null
                    ? Work.SearchMine(cancel, progress)
                    : Work.Search(new[] { folder }, cancel, progress),
                outcome =>
                {
                    if (outcome.NoFolders)
                    {
                        _shell.Prompts.Tell(_shell.Owner, Strings.Get("Search.NoFolders"), Severity.Info);
                        return;
                    }

                    if (outcome.NothingMissing)
                    {
                        _shell.Say("Search.NothingMissing");
                        return;
                    }

                    if (outcome.Cancelled || outcome.NowhereToLook) return;

                    if (Work.Settings.PlaySound) _shell.Prompts.Chime();
                    SelectNextNeedingAttention(-1);

                    // A folder that turned out to be useful is worth remembering; one that was not, is not.
                    if (folder != null && outcome.Found > 0
                        && !Work.Settings.AssetFolders.Any(f => PathText.Same(f, folder))
                        && _shell.Prompts.AskYesNo(_shell.Owner, Strings.Get("Dialog.RememberFolder", folder)))
                        Work.RememberAssetFolder(folder);
                }, canCancel: true);
        }

        private void ShowPreview()
        {
            if (_shell.Busy || !Work.CanApply) return;
            _shell.Run((cancel, progress) => Work.Preview(), preview => _shell.Prompts.ShowPreview(_shell.Owner, preview));
        }

        private void CopyLocation(bool newOne)
        {
            PathRow row = SelectedRow;
            if (row == null) return;
            string text = newOne ? row.NewPath : row.OriginalPath;
            if (!string.IsNullOrEmpty(text)) _shell.Prompts.Copy(text);
        }

        // ---- Layout helpers --------------------------------------------------------------

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            SetSplit();
        }

        private static int LeastProjects => Ui.Px(130);

        private static int LeastFiles => Ui.Px(172);

        /// <summary>
        /// In a window too low for all three lists the screen can be scrolled, instead of the
        /// lists being squeezed until there is nothing left of them.
        /// </summary>
        private void KeepRoom()
        {
            int height = Padding.Vertical + LeastProjects + LeastFiles + _split.SplitterWidth;
            if (_creditsShown) height += (int)_creditRow.Height;
            foreach (Control below in _creditsShown ? new Control[] { _creditHead, _totals } : new Control[] { _totals })
                height += below.PreferredSize.Height + below.Margin.Vertical;
            AutoScrollMinSize = new Size(0, height);
        }

        /// <summary>
        /// Gives the project list room for a few projects; the file list gets the rest.
        /// Done whenever the room changes, so that a list squeezed for a moment gets its room
        /// back. The two lists' smallest sizes are set as soon as the screen has its real size:
        /// they cannot be set on a control that is still smaller than they are (it refuses,
        /// and on a display set to 125% or more that used to stop the program from starting).
        /// </summary>
        private void SetSplit()
        {
            int least1 = LeastProjects, least2 = LeastFiles;
            int most = _split.Height - least2 - _split.SplitterWidth;
            if (most < least1) return; // not laid out yet, or too small to matter: tried again when the size changes

            try
            {
                int room = Math.Max(least1, Math.Min(_projectsRoom, most));
                if (_split.SplitterDistance != room) _split.SplitterDistance = room;
                if (_splitSet) return;
                _split.Panel1MinSize = least1;
                _split.Panel2MinSize = least2;
                _splitSet = true;
            }
            catch (InvalidOperationException)
            {
                // refused at this size: tried again when the size changes
            }
            catch (ArgumentOutOfRangeException)
            {
                // the same
            }
        }

        private static CheckBox Tick()
        {
            return new CheckBox
            {
                AutoSize = true,
                Margin = new Padding(0, 0, Ui.Px(14), 0),
                Anchor = AnchorStyles.Left,
                UseMnemonic = false
            };
        }

        private static RadioButton Radio(bool on)
        {
            return new RadioButton
            {
                AutoSize = true,
                Checked = on,
                Margin = new Padding(0, 0, Ui.Px(8), 0),
                Anchor = AnchorStyles.Left,
                UseMnemonic = false
            };
        }

        private static FlowLayoutPanel Flow(params Control[] controls)
        {
            FlowLayoutPanel row = Ui.Row();
            row.Controls.AddRange(controls);
            return row;
        }

        /// <summary>A heading on the left and controls on the right.</summary>
        private static TableLayoutPanel HeaderRow(Control title, Control right)
        {
            TableLayoutPanel row = Ui.Table(2, 1);
            row.AutoSize = true;
            row.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            row.Dock = DockStyle.Fill;
            row.Margin = new Padding(0, 0, 0, Ui.Px(6));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.Controls.Add(title, 0, 0);
            right.Anchor = AnchorStyles.Right;
            row.Controls.Add(right, 1, 0);
            return row;
        }

        /// <summary>A heading row, a list that takes the room, and optionally a row under it.</summary>
        private static TableLayoutPanel Section(Control head, Control list, Control foot)
        {
            TableLayoutPanel section = Ui.Table(1, 3);
            section.Dock = DockStyle.Fill;
            section.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            section.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            section.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            section.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            section.Controls.Add(head, 0, 0);
            section.Controls.Add(list, 0, 1);
            if (foot != null) section.Controls.Add(foot, 0, 2);
            return section;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _shell.Changed -= Redraw;
                _shell.BusyChanged -= UpdateButtons;
                _tips.Dispose();
                _menu.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
