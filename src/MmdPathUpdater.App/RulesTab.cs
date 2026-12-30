using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The Folder rules screen: the rules the program has
    /// learned or was given, and what can be done with them. It only shows things
    /// and passes the user's wishes on; what happens is decided in <see cref="Workspace"/>.
    ///
    ///   tick "On"            --> Workspace.SetRuleOn (background: switching on tries the rule at once)
    ///   tick "Remember"      --> Workspace.SetRuleRemembered
    ///   Add rule... / Edit...--> RuleDialog --> Workspace.AddRule / ChangeRule (background)
    ///   Delete               --> "are you sure?" (may be switched off) --> Workspace.DeleteRule
    ///   Try all rules again  --> Workspace.TryAllRules (background); the outcome is on the status line
    /// </summary>
    internal sealed class RulesTab : UserControl
    {
        internal const int ColOn = 0, ColOld = 1, ColNew = 2, ColFrom = 3, ColFixed = 4, ColRemember = 5;

        private readonly Shell _shell;
        private readonly ToolTip _tips = Ui.Tips();
        private List<MappingRule> _rules = new List<MappingRule>();
        private bool _redrawing;

        public RulesTab(Shell shell)
        {
            _shell = shell;
            Font = Ui.Font;
            Dock = DockStyle.Fill;
            Padding = new Padding(Ui.Edge, Ui.Edge, Ui.Edge, Ui.Px(6));

            Intro = Ui.Label();
            Intro.Margin = new Padding(0, 0, 0, Ui.Px(10));

            Grid = Grids.New("Rules");
            Grid.VirtualMode = true;
            Grids.Tick(Grid, "On", 48);
            Grids.Column(Grid, "Old", 200, fill: 50);
            Grids.Column(Grid, "New", 200, fill: 50);
            Grids.Column(Grid, "From", 170);
            Grids.Column(Grid, "Fixed", 64, number: true);
            Grids.Tick(Grid, "Remember", 84);
            Grid.CellValueNeeded += CellValue;
            Grid.CellFormatting += CellLook;
            Grid.CellPainting += PaintCell;
            Grid.CellToolTipTextNeeded += CellTip;
            Grid.SelectionChanged += (s, e) =>
            {
                if (!_redrawing) UpdateButtons();
            };
            Grid.CellMouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) Toggle(e.RowIndex, e.ColumnIndex);
            };
            Grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && !IsTick(e.ColumnIndex)) EditSelected();
            };
            Grid.KeyDown += GridKey;
            Grid.Paint += (s, e) => Grids.PaintHint(Grid, e, Strings.Get("Rules.Empty"));

            Add = Ui.Button(Icons.Add);
            Edit = Ui.Button(Icons.Edit);
            Delete = Ui.Button(Icons.Delete);
            TryAll = Ui.Button(Icons.Reload);
            TryAll.Margin = Padding.Empty;
            Add.Click += (s, e) => AddRule();
            Edit.Click += (s, e) => EditSelected();
            Delete.Click += (s, e) => DeleteSelected();
            TryAll.Click += (s, e) => TryAllAgain();

            FlowLayoutPanel actions = Ui.Row();
            actions.Margin = new Padding(0, Ui.Px(8), 0, 0);
            actions.Controls.AddRange(new Control[] { Add, Edit, Delete, TryAll });

            TableLayoutPanel root = Ui.Table(1, 3);
            root.Dock = DockStyle.Fill;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(Intro, 0, 0);
            root.Controls.Add(Grid, 0, 1);
            root.Controls.Add(actions, 0, 2);
            Controls.Add(root);

            _shell.Changed += Redraw;
            _shell.BusyChanged += UpdateButtons;

            ApplyTexts();
            Redraw();
        }

        // ---- For the main window and the tests ------------------------------------------

        internal Label Intro { get; }

        internal DataGridView Grid { get; }

        internal Button Add { get; }

        internal Button Edit { get; }

        internal Button Delete { get; }

        internal Button TryAll { get; }

        /// <summary>The rules in the list right now, in the order shown.</summary>
        internal IReadOnlyList<MappingRule> ShownRules => _rules;

        internal MappingRule SelectedRule
        {
            get
            {
                int index = Grids.Selected(Grid);
                return index >= 0 && index < _rules.Count ? _rules[index] : null;
            }
        }

        /// <summary>What the tooltip of a control on this screen says.</summary>
        internal string TipOf(Control control) => _tips.GetToolTip(control);

        private Workspace Work => _shell.Workspace;

        // ---- Words -----------------------------------------------------------------------

        /// <summary>Sets every word on this screen in the language now in use.</summary>
        internal void ApplyTexts()
        {
            Intro.Text = Strings.Get("Rules.Intro");

            Grid.AccessibleName = Strings.Get("Tab.Rules");
            Grids.Head(Grid.Columns[ColOn], Strings.Get("Rules.Col.On"), Strings.Get("Tip.Rules.On"));
            Grids.Head(Grid.Columns[ColOld], Strings.Get("Rules.Col.Old"), Strings.Get("Tip.Rules.Folders"));
            Grids.Head(Grid.Columns[ColNew], Strings.Get("Rules.Col.New"), Strings.Get("Tip.Rules.Folders"));
            Grids.Head(Grid.Columns[ColFrom], Strings.Get("Rules.Col.From"));
            Grids.Head(Grid.Columns[ColFixed], Strings.Get("Rules.Col.Fixed"), Strings.Get("Tip.Rules.Fixed"));
            Grids.Head(Grid.Columns[ColRemember], Strings.Get("Rules.Col.Remember"), Strings.Get("Tip.Rules.Remember"));

            Say(Add, "Rules.Add");
            Say(Edit, "Rules.Edit");
            Say(Delete, "Rules.Delete", "Tip.Rules.Delete");
            Say(TryAll, "Rules.TryAll", "Tip.Rules.TryAll");
            Grid.Invalidate();
        }

        private void Say(Button button, string text, string tip = null)
        {
            button.Text = Strings.Get(text);
            _tips.SetToolTip(button, tip == null ? null : Ui.Wrap(Strings.Get(tip)));
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            // The explanation wraps at the width of the screen instead of running off it.
            int room = Math.Max(Ui.Px(200), ClientSize.Width - Padding.Horizontal);
            if (Intro != null && Intro.MaximumSize.Width != room) Intro.MaximumSize = new Size(room, 0);
            base.OnLayout(e);
        }

        // ---- Drawing the list ------------------------------------------------------------

        /// <summary>Draws the list again from the session, keeping the user's place.</summary>
        internal void Redraw()
        {
            if (_shell.Busy) return; // the session is being worked on; it is drawn again when that ends

            MappingRule selected = SelectedRule;
            int index = Grids.Selected(Grid);
            _rules = Work.Session.Rules.ToList();

            _redrawing = true;
            try
            {
                Grid.RowCount = _rules.Count;
                int at = selected == null ? -1 : _rules.IndexOf(selected);
                if (at < 0) at = Math.Min(Math.Max(index, 0), _rules.Count - 1); // its row went away: stay at the same height
                Grids.Select(Grid, at);
            }
            finally
            {
                _redrawing = false;
            }

            Grid.Invalidate();
            UpdateButtons();
        }

        private static bool IsTick(int column) => column == ColOn || column == ColRemember;

        private MappingRule RuleAt(int row) => row >= 0 && row < _rules.Count ? _rules[row] : null;

        private void CellValue(object sender, DataGridViewCellValueEventArgs e)
        {
            MappingRule rule = RuleAt(e.RowIndex);
            if (rule == null) return;
            switch (e.ColumnIndex)
            {
                case ColOn: e.Value = rule.On; break;
                case ColOld: e.Value = PathText.Display(rule.OldFolder); break;
                case ColNew: e.Value = PathText.Display(rule.NewFolder); break;
                case ColFrom: e.Value = Source(rule); break;
                case ColFixed: e.Value = rule.FixedCount.ToString(); break;
                case ColRemember: e.Value = rule.Remember; break;
            }
        }

        /// <summary>Where the rule came from; a rule for one renamed file says so.</summary>
        internal static string Source(MappingRule rule)
            => Strings.Of(rule.LearnedFrom) + (rule.SingleFile ? " " + Strings.Get("Rules.OneFile") : "");

        /// <summary>A rule that is switched off is written in grey.</summary>
        private void CellLook(object sender, DataGridViewCellFormattingEventArgs e)
        {
            MappingRule rule = RuleAt(e.RowIndex);
            if (rule != null && !rule.On && !IsTick(e.ColumnIndex)) e.CellStyle.ForeColor = Ui.Quiet;
        }

        private void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            MappingRule rule = RuleAt(e.RowIndex);
            if (rule == null) return;
            if (e.ColumnIndex == ColOld) Grids.PaintLocation(e, PathText.Display(rule.OldFolder));
            else if (e.ColumnIndex == ColNew) Grids.PaintLocation(e, PathText.Display(rule.NewFolder));
        }

        private void CellTip(object sender, DataGridViewCellToolTipTextNeededEventArgs e)
        {
            string tip = TipAt(e.RowIndex, e.ColumnIndex);
            if (tip.Length > 0) e.ToolTipText = tip;
        }

        /// <summary>What the tooltip of a cell says: the whole folder, when it does not fit in the list.</summary>
        internal string TipAt(int row, int column)
        {
            MappingRule rule = RuleAt(row);
            if (rule == null) return "";
            if (column == ColOld) return Grids.IfCut(Grid, column, PathText.Display(rule.OldFolder));
            return column == ColNew ? Grids.IfCut(Grid, column, PathText.Display(rule.NewFolder)) : "";
        }

        // ---- Which buttons can be pressed ------------------------------------------------

        internal void UpdateButtons()
        {
            // While work runs in the background the session must not be looked at from here.
            if (_shell.Busy)
            {
                if (!_shell.LooksBusy) return;
                Add.Enabled = Edit.Enabled = Delete.Enabled = TryAll.Enabled = false;
                return;
            }

            bool selected = SelectedRule != null;
            Add.Enabled = true;
            Edit.Enabled = Delete.Enabled = selected;
            TryAll.Enabled = _rules.Any(r => r.On) && Work.Rows.Any(r => r.Status != RowStatus.NeedsChoice && Work.IsSought(r));
        }

        // ---- Keys and the mouse ----------------------------------------------------------

        internal void GridKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                // On a tick box the blank ticks it; anywhere else in the row it is "On", the one used most.
                e.Handled = e.SuppressKeyPress = true;
                int column = Grid.CurrentCell == null ? ColOn : Grid.CurrentCell.ColumnIndex;
                Toggle(Grids.Selected(Grid), IsTick(column) ? column : ColOn);
            }
            else if (e.KeyCode == Keys.Enter && !e.Control && !e.Alt)
            {
                e.Handled = e.SuppressKeyPress = true; // otherwise Enter moves down a row
                EditSelected();
            }
            else if (e.KeyCode == Keys.Delete)
            {
                e.Handled = true;
                DeleteSelected();
            }
        }

        /// <summary>A click on a tick box, or the blank key.</summary>
        internal void Toggle(int row, int column)
        {
            MappingRule rule = RuleAt(row);
            if (_shell.Busy || rule == null) return;

            if (column == ColOn)
            {
                bool on = !rule.On;
                _shell.Run((cancel, progress) => Work.SetRuleOn(rule, on));
            }
            else if (column == ColRemember)
            {
                bool remember = !rule.Remember;
                _shell.Run((cancel, progress) => Work.SetRuleRemembered(rule, remember));
            }
        }

        // ---- The buttons -----------------------------------------------------------------

        internal void AddRule()
        {
            if (_shell.Busy) return;
            AskFor(Strings.Get("RuleEdit.Add"), null, "", "");
        }

        internal void EditSelected()
        {
            MappingRule rule = SelectedRule;
            if (_shell.Busy || rule == null) return;
            AskFor(Strings.Get("RuleEdit.Edit"), rule, PathText.Display(rule.OldFolder), PathText.Display(rule.NewFolder));
        }

        /// <param name="editing">The rule being changed, or null for a new one.</param>
        private void AskFor(string title, MappingRule editing, string from, string to)
        {
            if (!_shell.Prompts.EditRule(_shell.Owner, title, Work.FoldersOfMissingFiles(), ref from, ref to)) return;
            if (_shell.Busy) return;

            _shell.Run((cancel, progress) => editing == null ? Work.AddRule(from, to) : Work.ChangeRule(editing, from, to), done =>
            {
                if (!done)
                {
                    _shell.Prompts.Tell(_shell.Owner, Strings.Get("RuleEdit.Duplicate"), Severity.Info);
                    return;
                }

                if (editing == null) Grids.Select(Grid, _rules.Count - 1); // a new rule goes to the end of the list
                UpdateButtons();
            });
        }

        internal void DeleteSelected()
        {
            MappingRule rule = SelectedRule;
            if (_shell.Busy || rule == null) return;

            string what = PathText.Display(rule.OldFolder) + Environment.NewLine
                          + "\u2192  " + PathText.Display(rule.NewFolder)
                          + Environment.NewLine + Environment.NewLine + Strings.Get("Confirm.DeleteRule.Text");
            if (!_shell.Ask(Questions.DeleteRule, Strings.Get("Confirm.DeleteRule.Title"), what, Strings.Get("Confirm.DeleteRule.Go")))
                return;
            if (_shell.Busy) return;

            _shell.Run((cancel, progress) => Work.DeleteRule(rule));
        }

        internal void TryAllAgain()
        {
            if (_shell.Busy) return;
            _shell.Run((cancel, progress) => Work.TryAllRules());
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _shell.Changed -= Redraw;
                _shell.BusyChanged -= UpdateButtons;
                _tips.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
