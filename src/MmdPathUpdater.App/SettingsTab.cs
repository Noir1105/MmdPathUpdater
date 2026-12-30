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
    /// The Settings screen. Every setting takes effect
    /// the moment it is changed and is saved straight away; there is no OK button to forget.
    ///
    ///   Language                 --> Workspace.SetLanguage --> every screen is worded again
    ///   Where MMD is installed   --> Find automatically / Add... / Remove (background: files kept
    ///                                inside MMD's own folder are looked for again)
    ///   My asset folders         --> Add... / Remove
    ///   Backups                  --> Undo last update... (UpdateFlow.Undo) / Open backup folder / Clean up backups... (UpdateFlow.CleanUp)
    ///   MMD Credit Manager       --> Choose folder... / Update database now... (UpdateFlow.Credits)
    ///   the tick boxes           --> Workspace.SetRestoreSession / SetPlaySound / SetCheckForUpdates / SetAsk
    ///   Text MMD can read        --> Workspace.SetCodePage (background: projects are read again)
    /// </summary>
    internal sealed class SettingsTab : UserControl
    {
        private static readonly int[] CodePages = { 932, 936, 950, 949, 1252 };

        private readonly Shell _shell;
        private readonly UpdateFlow _update;
        private readonly ToolTip _tips = Ui.Tips();
        private readonly Label _languageLabel, _mmdLabel, _assetsLabel, _assetsNote, _backupsLabel, _backupsNote;
        private readonly Label _questionsLabel, _advanced, _codePageLabel, _codePageNote, _creditsLabel, _creditsFolder, _creditsNote, _creditsModeLabel;
        private readonly TableLayoutPanel _table;
        private readonly List<Control> _boxes = new List<Control>();
        private bool _loading;

        /// <summary>One line of a drop-down list: what it stands for, and what it says.</summary>
        internal sealed class Choice
        {
            public Choice(string value, string text)
            {
                Value = value;
                Text = text;
            }

            public string Value { get; }

            public string Text { get; }

            public override string ToString() => Text;
        }

        public SettingsTab(Shell shell, UpdateFlow update)
        {
            _shell = shell;
            _update = update;
            Font = Ui.Font;
            Dock = DockStyle.Fill;

            _table = Ui.Table(2, 0);
            _table.AutoSize = true;
            _table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _table.Dock = DockStyle.Top;
            _table.Padding = new Padding(Ui.Edge + Ui.Px(4), Ui.Edge + Ui.Px(4), Ui.Edge + Ui.Px(4), Ui.Edge);
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            // ---- Language ---------------------------------------------------------------
            _languageLabel = Heading();
            Language = Combo();
            Language.SelectedIndexChanged += (s, e) => LanguageChosen();
            Row(_languageLabel, Language);

            // ---- Where MMD is installed -------------------------------------------------
            _mmdLabel = Heading();
            MmdFolders = List(3);
            FindMmd = Ui.Button(Icons.Search);
            AddMmd = Ui.Button(Icons.AddFolder);
            RemoveMmd = Ui.Button(Icons.Remove);
            FindMmd.Click += (s, e) => FindMmdNow();
            AddMmd.Click += (s, e) => AddMmdFolder();
            RemoveMmd.Click += (s, e) => RemoveMmdFolder();
            MmdFolders.SelectedIndexChanged += (s, e) => UpdateButtons();
            Row(_mmdLabel, ListWithButtons(MmdFolders, FindMmd, AddMmd, RemoveMmd));

            // ---- My asset folders -------------------------------------------------------
            _assetsLabel = Heading();
            AssetFolders = List(3);
            AddAsset = Ui.Button(Icons.AddFolder);
            RemoveAsset = Ui.Button(Icons.Remove);
            AddAsset.Click += (s, e) => AddAssetFolder();
            RemoveAsset.Click += (s, e) => RemoveAssetFolder();
            AssetFolders.SelectedIndexChanged += (s, e) => UpdateButtons();
            _assetsNote = Note();
            Row(_assetsLabel, Stack(ListWithButtons(AssetFolders, AddAsset, RemoveAsset), _assetsNote));

            // ---- Backups ----------------------------------------------------------------
            _backupsLabel = Heading();
            _backupsNote = Ui.Label();
            _backupsNote.Margin = new Padding(0, Ui.Px(4), 0, Ui.Px(6));
            Undo = Ui.Button(Icons.Undo);
            OpenBackups = Ui.Button(Icons.SearchFolder);
            Undo.Click += (s, e) => _update.Undo();
            OpenBackups.Click += (s, e) => OpenBackupFolder();
            FlowLayoutPanel backupButtons = Ui.Row();
            backupButtons.Controls.Add(Undo);
            backupButtons.Controls.Add(OpenBackups);
            CleanUp = Ui.Button(Icons.Delete);
            CleanUp.Click += (s, e) => _update.CleanUp();
            backupButtons.Controls.Add(CleanUp);
            Row(_backupsLabel, Stack(_backupsNote, backupButtons));

            // ---- MMD Credit Manager -----------------------------------------------------
            _creditsLabel = Heading();
            _creditsFolder = Ui.Label();
            _creditsFolder.Margin = new Padding(0, Ui.Px(4), 0, Ui.Px(6));
            _creditsFolder.MaximumSize = new Size(Ui.Px(760), 0);
            ChooseCredits = Ui.Button(Icons.AddFolder);
            UpdateCredits = Ui.Button(Icons.Reload);
            ChooseCredits.Click += (s, e) => ChooseCreditManager();
            UpdateCredits.Click += (s, e) => _update.Credits();
            _creditsModeLabel = Ui.Middle(Ui.Label());
            DatabaseMode = Combo();
            DatabaseMode.Width = Ui.Px(150);
            DatabaseMode.Margin = new Padding(0, 0, Ui.Gap, Ui.Px(4)); // without room below it, its lower edge is cut off
            DatabaseMode.SelectedIndexChanged += (s, e) =>
            {
                CreditMode mode = DatabaseMode.SelectedIndex == 1 ? CreditMode.Tidy : CreditMode.AddOnly;
                Changed(() => _shell.Run((cancel, progress) => Work.SetDatabaseMode(mode))); // the Fix paths tab shows how much it would change
            };
            FlowLayoutPanel creditButtons = Ui.Row();
            creditButtons.Controls.Add(ChooseCredits);
            creditButtons.Controls.Add(UpdateCredits);
            _creditsNote = Note();
            _creditsNote.Anchor = AnchorStyles.Left | AnchorStyles.Right; // as wide as the tab: Windows measures a text with 「 or 」 in it too short, and would cut off its end
            FlowLayoutPanel creditMode = Ui.Row();
            creditMode.Margin = new Padding(0, Ui.Px(8), 0, 0);
            creditMode.Controls.Add(_creditsModeLabel);
            creditMode.Controls.Add(DatabaseMode);
            Row(_creditsLabel, Stack(_creditsFolder, creditButtons, creditMode, _creditsNote));

            // ---- Tick boxes -------------------------------------------------------------
            Restore = Tick();
            Sound = Tick();
            Restore.CheckedChanged += (s, e) => Changed(() => Work.SetRestoreSession(Restore.Checked));
            Sound.CheckedChanged += (s, e) => Changed(() => Work.SetPlaySound(Sound.Checked));
            Updates = Tick();
            Updates.CheckedChanged += (s, e) => Changed(() => Work.SetCheckForUpdates(Updates.Checked));
            Updates.Visible = AppInfo.CanCheckForUpdates; // pointless while there is nowhere to ask
            Row(null, Stack(Restore, Sound, Updates));

            _questionsLabel = Heading();
            var questions = new List<Control>();
            foreach (string question in IO.Questions.All)
            {
                CheckBox box = Tick();
                string asked = question;
                box.CheckedChanged += (s, e) => Changed(() => Work.SetAsk(asked, box.Checked));
                Questions[question] = box;
                questions.Add(box);
            }

            Row(_questionsLabel, Stack(questions.ToArray()));

            // ---- Advanced ---------------------------------------------------------------
            _advanced = Ui.Label(bold: true);
            _advanced.Margin = new Padding(0, Ui.Px(2), 0, Ui.Px(8));
            int row = _table.RowCount++;
            _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _table.Controls.Add(_advanced, 0, row);
            _table.SetColumnSpan(_advanced, 2);

            _codePageLabel = Heading();
            CodePage = Combo();
            CodePage.SelectedIndexChanged += (s, e) => CodePageChosen();
            _codePageNote = Note();
            Row(_codePageLabel, Stack(CodePage, _codePageNote));

            // In a small window the settings can be scrolled.
            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
            scroll.Controls.Add(_table);
            Controls.Add(scroll);
            FindBoxes(this);

            _shell.Changed += Reload;
            _shell.BusyChanged += UpdateButtons;

            ApplyTexts();
        }

        // ---- For the main window and the tests ------------------------------------------

        internal ComboBox Language { get; }

        internal ListBox MmdFolders { get; }

        internal Button FindMmd { get; }

        internal Button AddMmd { get; }

        internal Button RemoveMmd { get; }

        internal ListBox AssetFolders { get; }

        internal Button AddAsset { get; }

        internal Button RemoveAsset { get; }

        internal Button Undo { get; }

        internal Button OpenBackups { get; }

        internal Button CleanUp { get; }

        internal Button ChooseCredits { get; }

        internal Button UpdateCredits { get; }

        /// <summary>"Keep old entries" or "Remove old entries", for when applying fixes updates the database.</summary>
        internal ComboBox DatabaseMode { get; }

        /// <summary>Where MMD Credit Manager is, as shown.</summary>
        internal string CreditsFolder => _creditsFolder.Text;

        internal CheckBox Restore { get; }

        internal CheckBox Sound { get; }

        /// <summary>"Check for a new version when the program starts". Not shown while there is nowhere to ask.</summary>
        internal CheckBox Updates { get; }

        /// <summary>The "Ask me before:" boxes, by question (see <see cref="IO.Questions"/>).</summary>
        internal Dictionary<string, CheckBox> Questions { get; } = new Dictionary<string, CheckBox>();

        internal ComboBox CodePage { get; }

        /// <summary>Every piece of text on the screen that is not on a button or a box, for the tests.</summary>
        internal IEnumerable<Label> Labels => new[]
        {
            _languageLabel, _mmdLabel, _assetsLabel, _assetsNote, _backupsLabel, _backupsNote,
            _questionsLabel, _advanced, _codePageLabel, _codePageNote, _creditsLabel, _creditsFolder, _creditsNote, _creditsModeLabel
        };

        /// <summary>What the tooltip of a control on this screen says.</summary>
        internal string TipOf(Control control) => _tips.GetToolTip(control);

        private Workspace Work => _shell.Workspace;

        // ---- Words -----------------------------------------------------------------------

        /// <summary>Sets every word on this screen in the language now in use.</summary>
        internal void ApplyTexts()
        {
            _languageLabel.Text = Strings.Get("Settings.Language");
            Say(_mmdLabel, "Settings.Mmd", "Tip.Settings.Mmd", MmdFolders, FindMmd, AddMmd, RemoveMmd);
            Say(_assetsLabel, "Settings.Assets", "Tip.Settings.Assets", AssetFolders, AddAsset, RemoveAsset);
            _assetsNote.Text = Strings.Get("Settings.Assets.Note");

            _backupsLabel.Text = Strings.Get("Settings.Backups");
            _backupsNote.Text = Strings.Get("Settings.Backups.Note", SafeWriter.BackupFolderName);
            Undo.Text = Strings.Get("Settings.Undo");
            OpenBackups.Text = Strings.Get("Settings.OpenBackups");
            CleanUp.Text = Strings.Get("Settings.Cleanup");
            _tips.SetToolTip(CleanUp, Ui.Wrap(Strings.Get("Tip.Settings.Cleanup")));
            _tips.SetToolTip(OpenBackups, Ui.Wrap(Strings.Get("Tip.Settings.OpenBackups")));

            FindMmd.Text = Strings.Get("Settings.Mmd.Find");
            AddMmd.Text = AddAsset.Text = Strings.Get("Common.Add");
            RemoveMmd.Text = RemoveAsset.Text = Strings.Get("Common.Remove");
            SameWidth(FindMmd, AddMmd, RemoveMmd, AddAsset, RemoveAsset); // so that the lists end at the same place

            Say(_creditsLabel, "Settings.Credits", "Tip.Settings.Credits", _creditsFolder, ChooseCredits);
            ChooseCredits.Text = Strings.Get("Settings.Credits.Choose");
            UpdateCredits.Text = Strings.Get("Settings.Credits.Update");
            _creditsNote.Text = Strings.Get("Settings.Credits.Note", Strings.Get("Credits.Tidy"));
            _creditsModeLabel.Text = Strings.Get("Settings.Credits.Mode");
            DatabaseMode.AccessibleName = _creditsModeLabel.Text;
            _tips.SetToolTip(UpdateCredits, Ui.Wrap(Strings.Get("Tip.Settings.Credits.Update")));
            foreach (Control control in new Control[] { _creditsModeLabel, DatabaseMode, _creditsNote })
                _tips.SetToolTip(control, Ui.Wrap(Strings.Get("Tip.Settings.Credits.Mode", Strings.Get("Fix.Credits.Database"))));

            Restore.Text = Strings.Get("Settings.Restore");
            Sound.Text = Strings.Get("Settings.Sound");
            Updates.Text = Strings.Get("Settings.CheckUpdates");
            _tips.SetToolTip(Updates, Ui.Wrap(Strings.Get("Tip.Settings.CheckUpdates")));

            _questionsLabel.Text = Strings.Get("Settings.Questions");
            foreach (KeyValuePair<string, CheckBox> question in Questions)
                question.Value.Text = Strings.Get("Question." + question.Key);

            _advanced.Text = Strings.Get("Settings.Advanced");
            Say(_codePageLabel, "Settings.CodePage", "Tip.Settings.CodePage", CodePage);
            _codePageNote.Text = Strings.Get("Settings.CodePage.Reload");

            MmdFolders.AccessibleName = Strings.Get("Settings.Mmd");
            AssetFolders.AccessibleName = Strings.Get("Settings.Assets");
            Language.AccessibleName = Strings.Get("Settings.Language");
            CodePage.AccessibleName = Strings.Get("Settings.CodePage");

            Reload();
        }

        private void Say(Label label, string text, string tip, params Control[] controls)
        {
            label.Text = Strings.Get(text);
            string wrapped = Ui.Wrap(Strings.Get(tip));
            _tips.SetToolTip(label, wrapped);
            foreach (Control control in controls) _tips.SetToolTip(control, wrapped);
        }

        // ---- Showing the settings as they are --------------------------------------------

        /// <summary>Shows the settings as they are now. Changes nothing.</summary>
        internal void Reload()
        {
            if (_shell.Busy) return; // shown again when the work ends

            Settings settings = Work.Settings;
            _loading = true;
            try
            {
                // Language: "Follow Windows" says which language that turns out to be.
                var languages = new List<Choice>
                {
                    new Choice(Settings.FollowWindows,
                        Strings.Get("Settings.Language.Auto", Strings.NameOf(Strings.Resolve(Settings.FollowWindows))))
                };
                languages.AddRange(Strings.Languages.Select(l => new Choice(l, Strings.NameOf(l))));
                Fill(Language, languages,
                    languages.FindIndex(c => string.Equals(c.Value, settings.Language, StringComparison.OrdinalIgnoreCase)));

                Fill(MmdFolders, settings.MmdFolders);
                Fill(AssetFolders, settings.AssetFolders);

                _creditsFolder.Text = Work.KnowsCreditManager ? settings.CreditManagerFolder : Strings.Get("Settings.Credits.None");
                Fill(DatabaseMode, new List<Choice> { new Choice("add", Strings.Get("Credits.Add")), new Choice("tidy", Strings.Get("Credits.Tidy")) },
                    Work.DatabaseMode == CreditMode.Tidy ? 1 : 0);

                Restore.Checked = settings.RestoreSession;
                Sound.Checked = settings.PlaySound;
                Updates.Checked = settings.CheckForUpdates;
                foreach (KeyValuePair<string, CheckBox> question in Questions)
                    question.Value.Checked = settings.ShouldAsk(question.Key);

                // Text MMD can read: "Automatic" says what Windows is set to; then the settings this PC can use.
                var pages = new List<Choice>
                {
                    new Choice("0", Strings.Get("Settings.CodePage.Auto", NameOf(EnvironmentProbe.TextSetting().CodePage)))
                };
                foreach (int page in CodePages)
                    if (Settings.UsableEncoding(page) != null) pages.Add(new Choice(page.ToString(), NameOf(page)));
                string current = settings.CodePage.ToString();
                if (pages.All(c => c.Value != current)) pages.Add(new Choice(current, NameOf(settings.CodePage)));
                Fill(CodePage, pages, pages.FindIndex(c => c.Value == current));
            }
            finally
            {
                _loading = false;
            }

            UpdateButtons();
        }

        /// <summary>What a text setting is called: "Japanese", or its number when it has no name here.</summary>
        internal static string NameOf(int codePage)
        {
            string key = "CodePage." + codePage;
            return Strings.Has(key) ? Strings.Get(key) : Strings.Get("CodePage.Other", codePage);
        }

        private static void Fill(ComboBox combo, List<Choice> choices, int selected)
        {
            combo.BeginUpdate();
            combo.Items.Clear();
            int widest = combo.Width;
            foreach (Choice choice in choices)
            {
                combo.Items.Add(choice);
                widest = Math.Max(widest, TextRenderer.MeasureText(choice.Text, combo.Font).Width + Ui.Px(28));
            }

            combo.DropDownWidth = widest;
            combo.SelectedIndex = Math.Max(0, Math.Min(selected, choices.Count - 1));
            combo.EndUpdate();
        }

        private static void Fill(ListBox list, List<string> folders)
        {
            string selected = list.SelectedItem as string;
            list.BeginUpdate();
            list.Items.Clear();
            int widest = 0;
            foreach (string folder in folders)
            {
                list.Items.Add(folder);
                widest = Math.Max(widest, TextRenderer.MeasureText(folder, list.Font).Width);
            }

            list.HorizontalExtent = widest + Ui.Px(8);
            int index = selected == null ? -1 : folders.FindIndex(f => PathText.Same(f, selected));
            list.SelectedIndex = index;
            list.EndUpdate();
        }

        internal void UpdateButtons()
        {
            if (_shell.Busy)
            {
                if (!_shell.LooksBusy) return;
                foreach (Control control in Changeable) control.Enabled = false;
                return;
            }

            foreach (Control control in Changeable) control.Enabled = true;
            RemoveMmd.Enabled = MmdFolders.SelectedIndex >= 0;
            RemoveAsset.Enabled = AssetFolders.SelectedIndex >= 0;
            UpdateCredits.Enabled = Work.KnowsCreditManager;
        }

        private IEnumerable<Control> Changeable
            => new Control[] { Language, FindMmd, AddMmd, RemoveMmd, AddAsset, RemoveAsset, Undo, OpenBackups, CleanUp,
                               ChooseCredits, UpdateCredits, DatabaseMode, Restore, Sound, Updates, CodePage }
                .Concat(Questions.Values);

        // ---- What the controls do --------------------------------------------------------

        /// <summary>
        /// A setting changed by the user (not by <see cref="Reload"/>). While work runs in the
        /// background nothing may be changed under it, so the screen goes back to what is in effect.
        /// </summary>
        private void Changed(Action change)
        {
            if (_loading) return;
            if (_shell.Busy)
            {
                Later(Reload);
                return;
            }

            change();
        }

        /// <summary>Does something once the event that asked for it has run its course.</summary>
        private void Later(Action action)
        {
            if (IsHandleCreated) BeginInvoke(action);
            else action();
        }

        private void LanguageChosen()
        {
            if (_loading || !(Language.SelectedItem is Choice choice)) return;
            if (string.Equals(choice.Value, Work.Settings.Language, StringComparison.OrdinalIgnoreCase)) return;

            // A moment later, not from inside the list's own event: every screen, this list included, is worded again.
            Later(() => Changed(() => Work.SetLanguage(choice.Value)));
        }

        private void CodePageChosen()
        {
            if (_loading || !(CodePage.SelectedItem is Choice choice)) return;
            int page = int.Parse(choice.Value);
            if (page == Work.Settings.CodePage) return;

            if (_shell.Busy)
            {
                Later(Reload);
                return;
            }

            // The projects are read again with the new setting; that is work for the background.
            _shell.Run((cancel, progress) => Work.SetCodePage(page), done => Reload());
        }

        internal void FindMmdNow()
        {
            if (_shell.Busy) return;
            _shell.Run((cancel, progress) => Work.FindMmdNow(), found =>
            {
                Reload();
                if (found.Count > 0) _shell.Say("Settings.Mmd.Found", string.Join(", ", found));
                else if (Work.Settings.MmdFolders.Count > 0) _shell.Say("Settings.Mmd.NothingNew");
                else _shell.Prompts.Tell(_shell.Owner, Strings.Get("Settings.Mmd.NotFound"), Severity.Info);
            });
        }

        internal void AddMmdFolder()
        {
            if (_shell.Busy) return;
            string folder = _shell.Prompts.PickFolder(_shell.Owner, Strings.Get("Settings.Mmd.Pick"), null);
            if (string.IsNullOrEmpty(folder) || _shell.Busy) return;

            _shell.Run((cancel, progress) => Work.AddMmdFolder(folder), added =>
            {
                Reload();
                if (added) Select(MmdFolders, folder);
                else if (!_shell.TellSkipped()) _shell.Prompts.Tell(_shell.Owner, Strings.Get("Settings.Mmd.NotThere"), Severity.Warning);
            });
        }

        internal void RemoveMmdFolder()
        {
            if (_shell.Busy || !(MmdFolders.SelectedItem is string folder)) return;
            _shell.Run((cancel, progress) => Work.RemoveMmdFolder(folder), Reload);
        }

        internal void AddAssetFolder()
        {
            if (_shell.Busy) return;
            string start = Work.Settings.AssetFolders.LastOrDefault();
            string folder = _shell.Prompts.PickFolder(_shell.Owner, Strings.Get("Settings.Assets.Pick"), start);
            if (string.IsNullOrEmpty(folder) || _shell.Busy) return;

            Work.RememberAssetFolder(folder);
            _shell.TellSkipped();
            Reload();
            Select(AssetFolders, folder);
        }

        internal void RemoveAssetFolder()
        {
            if (_shell.Busy || !(AssetFolders.SelectedItem is string folder)) return;
            Work.RemoveAssetFolder(folder);
            Reload();
        }

        internal void ChooseCreditManager()
        {
            // From now on the Fix paths tab has a part for it, with the .mcmp files beside the projects.
            if (_update.ChooseCreditManager()) _shell.Run((cancel, progress) => Work.LookForCredits(cancel, progress), canCancel: true);
        }

        private void Select(ListBox list, string folder)
        {
            for (int i = 0; i < list.Items.Count; i++)
            {
                if (!PathText.Same(list.Items[i] as string, folder)) continue;
                list.SelectedIndex = i;
                break;
            }

            UpdateButtons();
        }

        /// <summary>
        /// "Open backup folder": opens it when there is one, and offers a menu under the button
        /// when there are several. The menu names the folders the projects are in.
        /// </summary>
        internal void OpenBackupFolder()
        {
            if (_shell.Busy) return;

            // In the background: a drive that is not connected can take long to say so.
            _shell.Run((cancel, progress) => Work.BackupFoldersToOpen(), folders =>
            {
                if (folders.Count == 0)
                {
                    string why = Work.Session.Projects.Count == 0 ? "Settings.Backups.NoProjects" : "Settings.Backups.None";
                    _shell.Prompts.Tell(_shell.Owner, Strings.Get(why), Severity.Info);
                }
                else if (folders.Count == 1) ShowFolder(folders[0]);
                else _shell.Prompts.PickFromMenu(OpenBackups, folders.Select(PathText.Folder).ToList(), i => ShowFolder(folders[i]));
            });
        }

        private void ShowFolder(string folder)
        {
            if (!_shell.Prompts.OpenFolder(folder)) _shell.Prompts.Tell(_shell.Owner, Strings.Get("Common.OpenYourself", folder), Severity.Info);
        }

        // ---- Layout helpers --------------------------------------------------------------

        /// <summary>Everything on this screen that arranges what is inside it, the innermost first.</summary>
        private void FindBoxes(Control box)
        {
            foreach (Control child in box.Controls)
                if (child is Panel) FindBoxes(child); // tables and rows of buttons are panels too
            _boxes.Add(box);
        }

        /// <summary>
        /// Windows shows the boxes on this screen one by one when its tab is chosen, and each
        /// one would have the whole screen arranged again: a wait the user can feel. This way
        /// it is arranged once, when all of them are there.
        /// </summary>
        protected override void OnVisibleChanged(EventArgs e) => ArrangeOnce(() => base.OnVisibleChanged(e));

        /// <summary>
        /// Makes the controls before the tab is first chosen. Otherwise Windows makes all of
        /// them at that moment, which is a wait too.
        /// </summary>
        internal void Prepare() => ArrangeOnce(() => MakeReady(this));

        private static void MakeReady(Control control)
        {
            IntPtr made = control.Handle; // asking for it makes it
            foreach (Control child in control.Controls) MakeReady(child);
        }

        private void ArrangeOnce(Action change)
        {
            foreach (Control box in _boxes) box.SuspendLayout();
            try
            {
                change();
            }
            finally
            {
                foreach (Control box in _boxes) box.ResumeLayout(true);
            }
        }

        private Label Heading()
        {
            Label label = Ui.Label();
            label.Margin = new Padding(0, Ui.Px(4), Ui.Px(18), 0);
            return label;
        }

        private static Label Note()
        {
            Label label = Ui.Label(quiet: true);
            label.Margin = new Padding(0, Ui.Px(4), 0, 0);
            return label;
        }

        private static ComboBox Combo()
        {
            return new ComboBox
            {
                Font = Ui.Font, // now, and not only when it is put on the screen: its height comes from this
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = Ui.Px(300),
                Margin = Padding.Empty,
                Anchor = AnchorStyles.Left
            };
        }

        private static ListBox List(int lines)
        {
            int height = lines * (Ui.Font.Height + Ui.Px(2)) + Ui.Px(8);
            return new ListBox
            {
                IntegralHeight = false,
                HorizontalScrollbar = true,
                Height = height,
                MinimumSize = new Size(Ui.Px(200), height), // an empty list still has room for a few folders
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };
        }

        private static CheckBox Tick()
        {
            return new CheckBox
            {
                AutoSize = true,
                Margin = new Padding(0, Ui.Px(2), 0, Ui.Px(2)),
                UseMnemonic = false
            };
        }

        /// <summary>Adds a line to the screen: what the setting is called on the left, the setting itself on the right.</summary>
        private void Row(Label heading, Control setting)
        {
            int row = _table.RowCount++;
            _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (heading != null) _table.Controls.Add(heading, 0, row);
            setting.Margin = new Padding(0, 0, 0, Ui.Px(12));
            _table.Controls.Add(setting, 1, row);
        }

        /// <summary>A list that takes the room, with its buttons in a column on its right.</summary>
        private static TableLayoutPanel ListWithButtons(ListBox list, params Button[] buttons)
        {
            TableLayoutPanel both = Ui.Table(2, 1);
            both.AutoSize = true;
            both.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            both.Dock = DockStyle.Fill;
            both.MaximumSize = new Size(Ui.Px(760), 0);
            both.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            both.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            both.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            both.Controls.Add(list, 0, 0);

            var column = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(Ui.Gap, 0, 0, 0),
                Padding = Padding.Empty
            };
            foreach (Button button in buttons)
            {
                button.Margin = new Padding(0, 0, 0, Ui.Px(4));
                column.Controls.Add(button);
            }

            both.Controls.Add(column, 1, 0);
            return both;
        }

        /// <summary>Controls one under the other.</summary>
        private static TableLayoutPanel Stack(params Control[] controls)
        {
            TableLayoutPanel stack = Ui.Table(1, controls.Length);
            stack.AutoSize = true;
            stack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            stack.Dock = DockStyle.Fill;
            stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < controls.Length; i++)
            {
                stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                stack.Controls.Add(controls[i], 0, i);
            }

            return stack;
        }

        /// <summary>Buttons in a column look tidier at one width: that of the widest.</summary>
        private static void SameWidth(params Button[] buttons)
        {
            foreach (Button button in buttons) button.MinimumSize = new Size(Ui.Px(80), Ui.Px(28));
            int widest = buttons.Max(b => Math.Max(Ui.WidthFor(b), b.GetPreferredSize(Size.Empty).Width));
            foreach (Button button in buttons) button.MinimumSize = new Size(widest, Ui.Px(28));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _shell.Changed -= Reload;
                _shell.BusyChanged -= UpdateButtons;
                _tips.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
