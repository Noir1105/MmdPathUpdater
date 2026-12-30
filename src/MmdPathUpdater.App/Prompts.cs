using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Windows.Forms;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>What the user answered in "Which file is it?".</summary>
    internal enum CandidateChoice
    {
        Skip,
        Use,
        Browse
    }

    /// <summary>What the user wants after seeing the results of an update.</summary>
    internal enum AfterResults
    {
        Close,
        TryAgain,
        Undo
    }

    /// <summary>What the user wants done about an update that was interrupted.</summary>
    internal enum RecoveryChoice
    {
        Later,
        Finish,
        PutBack
    }

    /// <summary>
    /// Every question the program asks the user goes through here, so that the
    /// screens can be tested without a person answering: the tests put their own
    /// answers in its place.
    /// </summary>
    internal interface IPrompts
    {
        /// <summary>"Add files...": the project files chosen, or none.</summary>
        string[] PickProjectFiles(IWin32Window owner);

        /// <summary>"Add folder...": the folders chosen, or none.</summary>
        string[] PickProjectFolders(IWin32Window owner);

        /// <summary>The same two for the .mcmp files of MMD Credit Manager.</summary>
        string[] PickCreditFiles(IWin32Window owner);

        string[] PickCreditFolders(IWin32Window owner);

        /// <summary>A folder, or null when the user changed their mind.</summary>
        string PickFolder(IWin32Window owner, string title, string startAt);

        /// <summary>"Locate...": one file, or null.</summary>
        string PickFile(IWin32Window owner, string title, string filter, string startAt, string fileName);

        /// <summary>Tells the user something they must not miss.</summary>
        /// <param name="list">As for <see cref="AskYesNo"/>.</param>
        void Tell(IWin32Window owner, string text, Severity level, IList<string> list = null);

        /// <param name="list">Lines for a list that scrolls, shown where the text has <see cref="DialogBase.ListHere"/>.</param>
        /// <param name="careful">True when Yes cannot be taken back: then Enter means No.</param>
        bool AskYesNo(IWin32Window owner, string text, IList<string> list = null, bool careful = false);

        /// <summary>An "are you sure?" with a "Don't ask again" box.</summary>
        /// <param name="list">As for <see cref="AskYesNo"/>.</param>
        bool Confirm(IWin32Window owner, string title, string text, string go, out bool dontAskAgain, IList<string> list = null);

        /// <summary>"Which file is it?" for a file with several candidates.</summary>
        CandidateChoice Choose(IWin32Window owner, PathRow row, out string file);

        void ShowPreview(IWin32Window owner, List<PreviewProject> preview);

        /// <summary>The summary before saving. True to go ahead.</summary>
        /// <param name="managerRunning">MMD Credit Manager is open, and a file of its would change.</param>
        bool ConfirmApply(IWin32Window owner, List<PreviewProject> preview, List<string> backupFolders,
                          bool mmdRunning, bool managerRunning, out bool dontAskAgain);

        /// <summary>The list of what happened to each project.</summary>
        AfterResults ShowResults(IWin32Window owner, ResultList results);

        /// <summary>
        /// "Add rule..." and "Edit...": the two folders of a rule. True when the user
        /// pressed OK; the folders then come back as typed.
        /// </summary>
        /// <param name="knownOldFolders">Folders offered for the old one, so that it need not be typed.</param>
        bool EditRule(IWin32Window owner, string title, IList<string> knownOldFolders, ref string oldFolder, ref string newFolder);

        /// <summary>Whether, and how, MMD Credit Manager's database should follow the files. Null for "not now".</summary>
        /// <param name="usual">The way chosen in Settings, already picked.</param>
        CreditMode? AskCredits(IWin32Window owner, CreditPlan plan, CreditMode usual);

        /// <summary>Which backups to delete. Null for none.</summary>
        CleanupMode? AskCleanup(IWin32Window owner, BackupCleanup plan);

        /// <summary>"Welcome back": what to do about an update that was interrupted.</summary>
        RecoveryChoice ShowRecovery(IWin32Window owner, List<JournalStatus> states);

        /// <summary>The sound for "finished".</summary>
        void Chime();

        /// <summary>Puts text on the clipboard. False if Windows would not take it.</summary>
        bool Copy(string text);

        /// <summary>A menu under a button. Tells which line was chosen, counted from 0; nothing when the menu is just closed.</summary>
        void PickFromMenu(Control button, IList<string> lines, Action<int> chosen);

        /// <summary>Shows a folder in Windows' own file window. False if Windows would not.</summary>
        bool OpenFolder(string folder);

        /// <summary>Shows a web page in the user's browser. False if Windows would not.</summary>
        bool OpenLink(string address);
    }

    /// <summary>
    /// Passes every question on, and knows whether one is on the screen right now.
    /// While it is, the main window leaves the loaded projects alone (see MainForm).
    /// </summary>
    internal sealed class GuardedPrompts : IPrompts
    {
        private readonly IPrompts _inner;
        private int _open;

        public GuardedPrompts(IPrompts inner)
        {
            _inner = inner;
        }

        public bool Open => _open > 0;

        private T During<T>(Func<T> ask)
        {
            _open++;
            try
            {
                return ask();
            }
            finally
            {
                _open--;
            }
        }

        public string[] PickProjectFiles(IWin32Window owner) => During(() => _inner.PickProjectFiles(owner));

        public string[] PickProjectFolders(IWin32Window owner) => During(() => _inner.PickProjectFolders(owner));

        public string[] PickCreditFiles(IWin32Window owner) => During(() => _inner.PickCreditFiles(owner));

        public string[] PickCreditFolders(IWin32Window owner) => During(() => _inner.PickCreditFolders(owner));

        public string PickFolder(IWin32Window owner, string title, string startAt)
            => During(() => _inner.PickFolder(owner, title, startAt));

        public string PickFile(IWin32Window owner, string title, string filter, string startAt, string fileName)
            => During(() => _inner.PickFile(owner, title, filter, startAt, fileName));

        public void Tell(IWin32Window owner, string text, Severity level, IList<string> list = null)
        {
            During(() =>
            {
                _inner.Tell(owner, text, level, list);
                return true;
            });
        }

        public bool AskYesNo(IWin32Window owner, string text, IList<string> list = null, bool careful = false)
            => During(() => _inner.AskYesNo(owner, text, list, careful));

        public bool Confirm(IWin32Window owner, string title, string text, string go, out bool dontAskAgain, IList<string> list = null)
        {
            bool tick = false;
            bool yes = During(() => _inner.Confirm(owner, title, text, go, out tick, list));
            dontAskAgain = tick;
            return yes;
        }

        public CandidateChoice Choose(IWin32Window owner, PathRow row, out string file)
        {
            string chosen = null;
            CandidateChoice choice = During(() => _inner.Choose(owner, row, out chosen));
            file = chosen;
            return choice;
        }

        public void ShowPreview(IWin32Window owner, List<PreviewProject> preview)
        {
            During(() =>
            {
                _inner.ShowPreview(owner, preview);
                return true;
            });
        }

        public bool ConfirmApply(IWin32Window owner, List<PreviewProject> preview, List<string> backupFolders,
                                 bool mmdRunning, bool managerRunning, out bool dontAskAgain)
        {
            bool tick = false;
            bool yes = During(() => _inner.ConfirmApply(owner, preview, backupFolders, mmdRunning, managerRunning, out tick));
            dontAskAgain = tick;
            return yes;
        }

        public AfterResults ShowResults(IWin32Window owner, ResultList results) => During(() => _inner.ShowResults(owner, results));

        public bool EditRule(IWin32Window owner, string title, IList<string> knownOldFolders, ref string oldFolder, ref string newFolder)
        {
            string from = oldFolder, to = newFolder;
            bool ok = During(() => _inner.EditRule(owner, title, knownOldFolders, ref from, ref to));
            oldFolder = from;
            newFolder = to;
            return ok;
        }

        public CreditMode? AskCredits(IWin32Window owner, CreditPlan plan, CreditMode usual)
            => During(() => _inner.AskCredits(owner, plan, usual));

        public CleanupMode? AskCleanup(IWin32Window owner, BackupCleanup plan) => During(() => _inner.AskCleanup(owner, plan));

        public RecoveryChoice ShowRecovery(IWin32Window owner, List<JournalStatus> states)
            => During(() => _inner.ShowRecovery(owner, states));

        public void Chime() => _inner.Chime();

        public bool Copy(string text) => _inner.Copy(text);

        public void PickFromMenu(Control button, IList<string> lines, Action<int> chosen) => _inner.PickFromMenu(button, lines, chosen);

        public bool OpenFolder(string folder) => _inner.OpenFolder(folder);

        public bool OpenLink(string address) => _inner.OpenLink(address);
    }

    /// <summary>The real thing: Windows' own file dialogs and this program's dialogs.</summary>
    internal sealed class WindowsPrompts : IPrompts
    {
        public string[] PickProjectFiles(IWin32Window owner) => PickSeveral(owner, "Dialog.AddFiles", "Dialog.AddFiles.Filter");

        public string[] PickCreditFiles(IWin32Window owner) => PickSeveral(owner, "Dialog.AddCredits", "Dialog.AddCredits.Filter");

        public string[] PickCreditFolders(IWin32Window owner) => FolderPicker.ShowMany(owner, Strings.Get("Dialog.AddCreditFolder"));

        /// <summary>
        /// Windows' own window for choosing files. Left to itself it makes the folder it was used in
        /// the program's current one, and Windows looks for programs there: a downloaded folder could
        /// then slip one in. Hence RestoreDirectory.
        /// </summary>
        internal static OpenFileDialog NewFileDialog() => new OpenFileDialog { CheckFileExists = true, RestoreDirectory = true };

        private static string[] PickSeveral(IWin32Window owner, string title, string filter)
        {
            using (OpenFileDialog dialog = NewFileDialog())
            {
                dialog.Title = Strings.Get(title);
                dialog.Filter = Strings.Get(filter);
                dialog.Multiselect = true;
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileNames : new string[0];
            }
        }

        public string[] PickProjectFolders(IWin32Window owner) => FolderPicker.ShowMany(owner, Strings.Get("Dialog.AddFolder"));

        public string PickFolder(IWin32Window owner, string title, string startAt)
            => FolderPicker.Show(owner, title, startAt);

        public string PickFile(IWin32Window owner, string title, string filter, string startAt, string fileName)
        {
            using (OpenFileDialog dialog = NewFileDialog())
            {
                dialog.Title = title;
                dialog.Filter = filter;
                dialog.FileName = fileName ?? "";
                if (new WindowsFileOps().FolderExists(startAt)) dialog.InitialDirectory = startAt; // otherwise Windows opens it where it was last time
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
            }
        }

        public void Tell(IWin32Window owner, string text, Severity level, IList<string> list = null)
        {
            using (var dialog = new MessageDialog(text, level, yesNo: false, list: list)) dialog.ShowDialog(owner);
        }

        public bool AskYesNo(IWin32Window owner, string text, IList<string> list = null, bool careful = false)
        {
            using (var dialog = new MessageDialog(text, Severity.Info, yesNo: true, list: list, careful: careful))
                return dialog.ShowDialog(owner) == DialogResult.Yes;
        }

        public bool Confirm(IWin32Window owner, string title, string text, string go, out bool dontAskAgain, IList<string> list = null)
        {
            using (var dialog = new ConfirmDialog(title, text, go, list))
            {
                bool yes = dialog.ShowDialog(owner) == DialogResult.OK;
                dontAskAgain = yes && dialog.DontAskAgain;
                return yes;
            }
        }

        public CandidateChoice Choose(IWin32Window owner, PathRow row, out string file)
        {
            using (var dialog = new CandidatesDialog(row))
            {
                dialog.ShowDialog(owner);
                file = dialog.Choice == CandidateChoice.Use ? dialog.ChosenFile : null;
                return dialog.Choice;
            }
        }

        public void ShowPreview(IWin32Window owner, List<PreviewProject> preview)
        {
            using (var dialog = new PreviewDialog(preview, this)) dialog.ShowDialog(owner);
        }

        public bool ConfirmApply(IWin32Window owner, List<PreviewProject> preview, List<string> backupFolders,
                                 bool mmdRunning, bool managerRunning, out bool dontAskAgain)
        {
            using (var dialog = new ApplyDialog(preview, backupFolders, mmdRunning, managerRunning))
            {
                bool yes = dialog.ShowDialog(owner) == DialogResult.OK;
                dontAskAgain = yes && dialog.DontAskAgain;
                return yes;
            }
        }

        public AfterResults ShowResults(IWin32Window owner, ResultList results)
        {
            using (var dialog = new ResultDialog(results, this))
            {
                dialog.ShowDialog(owner);
                return dialog.Choice;
            }
        }

        public bool EditRule(IWin32Window owner, string title, IList<string> knownOldFolders, ref string oldFolder, ref string newFolder)
        {
            using (var dialog = new RuleDialog(title, oldFolder, newFolder, knownOldFolders))
            {
                dialog.PickFolder = startAt => PickFolder(dialog, Strings.Get("RuleEdit.PickNew"), startAt);
                if (dialog.ShowDialog(owner) != DialogResult.OK) return false;
                oldFolder = dialog.OldFolder;
                newFolder = dialog.NewFolder;
                return true;
            }
        }

        public CreditMode? AskCredits(IWin32Window owner, CreditPlan plan, CreditMode usual)
        {
            using (var dialog = new CreditDialog(plan, usual))
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Mode : (CreditMode?)null;
        }

        public CleanupMode? AskCleanup(IWin32Window owner, BackupCleanup plan)
        {
            using (var dialog = new CleanupDialog(plan))
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Mode : (CleanupMode?)null;
        }

        public RecoveryChoice ShowRecovery(IWin32Window owner, List<JournalStatus> states)
        {
            using (var dialog = new RecoveryDialog(states))
            {
                dialog.ShowDialog(owner);
                return dialog.Choice;
            }
        }

        public void Chime() => SystemSounds.Asterisk.Play();

        public bool Copy(string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text)) Clipboard.Clear();
                else Clipboard.SetText(text);
                return true;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                return false; // another program is holding the clipboard
            }
        }

        private ContextMenuStrip _menu;

        public void PickFromMenu(Control button, IList<string> lines, Action<int> chosen)
        {
            _menu?.Dispose(); // the one before: a menu cannot be thrown away while it is closing
            _menu = MenuOf(lines, chosen);
            _menu.Show(button, new System.Drawing.Point(0, button.Height));
        }

        internal static ContextMenuStrip MenuOf(IList<string> lines, Action<int> chosen)
        {
            var menu = new ContextMenuStrip { Font = Ui.Font, ShowImageMargin = false };
            for (int i = 0; i < lines.Count; i++)
            {
                int line = i;
                menu.Items.Add(lines[i].Replace("&", "&&"), null, (s, e) => chosen(line)); // a single & would only underline a letter
            }

            return menu;
        }

        public bool OpenFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder) || !new WindowsFileOps().FolderExists(folder)) return false; // also for one on a server

            // Handed to Windows as a folder, never as something to run.
            return Start(Explorer, "\"" + folder.TrimEnd('\\') + "\"");
        }

        /// <summary>
        /// Windows' file window, by its whole location. By its name alone Windows would first look in
        /// the current folder, where a downloaded project may have brought a program of that name.
        /// </summary>
        internal static string Explorer => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

        public bool OpenLink(string address)
        {
            // Only a web address is ever opened this way.
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri page) || page.Scheme != Uri.UriSchemeHttps) return false;
            return Start(page.AbsoluteUri, null);
        }

        private static bool Start(string what, string arguments)
        {
            try
            {
                var start = new System.Diagnostics.ProcessStartInfo(what) { UseShellExecute = true };
                if (arguments != null) start.Arguments = arguments;
                using (System.Diagnostics.Process.Start(start))
                {
                }

                return true;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException
                                       || ex is IOException || ex is ObjectDisposedException)
            {
                return false;
            }
        }
    }
}
