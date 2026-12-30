using System;
using System.Collections.Generic;
using System.Windows.Forms;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// Stands in for the person at the PC: every question the program asks is
    /// answered from what the test queued up beforehand, and written down so the
    /// test can check what was asked. A question nobody prepared an answer for
    /// fails the test instead of waiting for ever.
    /// </summary>
    internal sealed class FakePrompts : IPrompts
    {
        /// <summary>Everything that was asked or told, in order: "PickFile", "Tell", "Confirm"...</summary>
        public readonly List<string> Calls = new List<string>();

        // Answers, in the order the questions will come.
        public readonly Queue<string[]> ProjectFiles = new Queue<string[]>();
        public readonly Queue<string> Folders = new Queue<string>();
        public readonly Queue<string> Files = new Queue<string>();
        public readonly Queue<bool> YesNo = new Queue<bool>();
        public readonly Queue<bool> Confirms = new Queue<bool>();
        public readonly Queue<AfterResults> Afterwards = new Queue<AfterResults>();

        /// <summary>What is typed into the rule dialog: the old and the new folder, or null to press Cancel.</summary>
        public readonly Queue<string[]> Rules = new Queue<string[]>();

        /// <summary>What is answered to "Welcome back".</summary>
        public readonly Queue<RecoveryChoice> Recoveries = new Queue<RecoveryChoice>();

        /// <summary>What is answered to "update MMD Credit Manager's database?": a way of doing it, or null for "Not now".</summary>
        public readonly Queue<CreditMode?> CreditAnswers = new Queue<CreditMode?>();
        public readonly List<CreditPlan> CreditPlans = new List<CreditPlan>();

        /// <summary>Called when the results are shown, before the answer is given: "the user reads them, then...".</summary>
        public Action<ResultList> OnResults;

        public bool TickDontAskAgain;
        public bool SayYesToApply = true;
        public Func<PathRow, string> PickCandidate; // returns the file to use, "" for Browse, null for Skip

        // What was shown.
        public readonly List<string> Told = new List<string>();
        public readonly List<Severity> ToldLevels = new List<Severity>();
        public readonly List<string> Questions = new List<string>();
        public readonly List<string> ConfirmTitles = new List<string>();
        public readonly List<string> ConfirmTexts = new List<string>();
        public readonly List<List<PreviewProject>> Previews = new List<List<PreviewProject>>();
        public readonly List<ResultList> Results = new List<ResultList>();
        public readonly List<PathRow> Chosen = new List<PathRow>();
        public int ApplySummaries;
        public bool SummaryWarnedAboutMmd, SummaryWarnedAboutManager;
        public readonly List<List<PreviewProject>> Summaries = new List<List<PreviewProject>>();
        public List<string> SummaryBackupFolders;
        public int Chimes;
        public string Clipboard;

        // The rule dialog as it was last opened.
        public string RuleTitle, RuleOldShown, RuleNewShown;
        public IList<string> RuleFoldersOffered;

        /// <summary>What "Welcome back" listed, each time it was shown.</summary>
        public readonly List<List<JournalStatus>> RecoveriesShown = new List<List<JournalStatus>>();

        /// <summary>Folders and web pages the program asked Windows to show. Nothing is really opened.</summary>
        public readonly List<string> OpenedFolders = new List<string>();
        public readonly List<string> OpenedLinks = new List<string>();

        /// <summary>False makes "open this folder" and "open this page" fail, as when Windows refuses.</summary>
        public bool CanOpen = true;

        // How the last file or folder dialog was set up.
        public string LastTitle, LastFilter, LastStartAt, LastFileName;

        private T Next<T>(Queue<T> answers, string question)
        {
            Calls.Add(question);
            if (answers.Count == 0) throw new InvalidOperationException("The test did not expect to be asked: " + question);
            return answers.Dequeue();
        }

        public string[] PickProjectFiles(IWin32Window owner) => Next(ProjectFiles, "PickProjectFiles");

        /// <summary>"Add folder...": answered from <see cref="Folders"/> too; several are written with "|" between them.</summary>
        public string[] PickProjectFolders(IWin32Window owner) => Next(Folders, "PickFolder")?.Split('|') ?? new string[0];

        public string[] PickCreditFiles(IWin32Window owner) => Next(ProjectFiles, "PickCreditFiles");

        public string[] PickCreditFolders(IWin32Window owner) => Next(Folders, "PickCreditFolders")?.Split('|') ?? new string[0];

        public string PickFolder(IWin32Window owner, string title, string startAt)
        {
            LastTitle = title;
            LastStartAt = startAt;
            return Next(Folders, "PickFolder");
        }

        public string PickFile(IWin32Window owner, string title, string filter, string startAt, string fileName)
        {
            LastTitle = title;
            LastFilter = filter;
            LastStartAt = startAt;
            LastFileName = fileName;
            return Next(Files, "PickFile");
        }

        public void Tell(IWin32Window owner, string text, Severity level, IList<string> list = null)
        {
            Calls.Add("Tell");
            if (list != null) LastList = list;
            Told.Add(text);
            ToldLevels.Add(level);
        }

        /// <summary>For the last question, or message with a list: what was in it, and whether Enter means No.</summary>
        public IList<string> LastList;
        public bool LastWasCareful;

        /// <summary>The words as the user reads them, with the lines of the list in their place.</summary>
        private string Read(string text, IList<string> list)
        {
            LastList = list;
            return list == null ? text : text.Replace(DialogBase.ListHere, string.Join(Environment.NewLine, list));
        }

        public bool AskYesNo(IWin32Window owner, string text, IList<string> list = null, bool careful = false)
        {
            Questions.Add(Read(text, list));
            LastWasCareful = careful;
            return Next(YesNo, "AskYesNo");
        }

        public bool Confirm(IWin32Window owner, string title, string text, string go, out bool dontAskAgain, IList<string> list = null)
        {
            ConfirmTitles.Add(title);
            ConfirmTexts.Add(Read(text, list));
            bool yes = Next(Confirms, "Confirm");
            dontAskAgain = yes && TickDontAskAgain;
            return yes;
        }

        public CandidateChoice Choose(IWin32Window owner, PathRow row, out string file)
        {
            Calls.Add("Choose");
            Chosen.Add(row);
            if (PickCandidate == null) throw new InvalidOperationException("The test did not expect to be asked: Choose");

            file = PickCandidate(row);
            if (file == null) return CandidateChoice.Skip;
            if (file.Length == 0)
            {
                file = null;
                return CandidateChoice.Browse;
            }

            return CandidateChoice.Use;
        }

        public void ShowPreview(IWin32Window owner, List<PreviewProject> preview)
        {
            Calls.Add("ShowPreview");
            Previews.Add(preview);
        }

        public bool ConfirmApply(IWin32Window owner, List<PreviewProject> preview, List<string> backupFolders,
                                 bool mmdRunning, bool managerRunning, out bool dontAskAgain)
        {
            SummaryWarnedAboutManager = managerRunning;
            Summaries.Add(preview);
            Calls.Add("ConfirmApply");
            ApplySummaries++;
            SummaryWarnedAboutMmd = mmdRunning;
            SummaryBackupFolders = backupFolders;
            dontAskAgain = SayYesToApply && TickDontAskAgain;
            return SayYesToApply;
        }

        public AfterResults ShowResults(IWin32Window owner, ResultList results)
        {
            Calls.Add("ShowResults");
            Results.Add(results);
            OnResults?.Invoke(results);
            return Afterwards.Count > 0 ? Afterwards.Dequeue() : AfterResults.Close;
        }

        public bool EditRule(IWin32Window owner, string title, IList<string> knownOldFolders, ref string oldFolder, ref string newFolder)
        {
            RuleTitle = title;
            RuleFoldersOffered = knownOldFolders;
            RuleOldShown = oldFolder;
            RuleNewShown = newFolder;

            string[] typed = Next(Rules, "EditRule");
            if (typed == null) return false;
            oldFolder = typed[0];
            newFolder = typed[1];
            return true;
        }

        public CreditMode? AskCredits(IWin32Window owner, CreditPlan plan, CreditMode usual)
        {
            CreditPlans.Add(plan);
            UsualCreditMode = usual;
            return Next(CreditAnswers, "AskCredits");
        }

        public CreditMode UsualCreditMode;

        /// <summary>Answers to "Clean up backups": null for Cancel.</summary>
        public readonly Queue<CleanupMode?> CleanupAnswers = new Queue<CleanupMode?>();

        public CleanupMode? AskCleanup(IWin32Window owner, BackupCleanup plan) => Next(CleanupAnswers, "AskCleanup");

        public RecoveryChoice ShowRecovery(IWin32Window owner, List<JournalStatus> states)
        {
            RecoveriesShown.Add(states);
            return Next(Recoveries, "ShowRecovery");
        }

        /// <summary>The lines of the last menu, and which one to choose: -1 closes the menu.</summary>
        public List<string> Menu;
        public readonly Queue<int> MenuChoices = new Queue<int>();

        public void PickFromMenu(Control button, IList<string> lines, Action<int> chosen)
        {
            Menu = new List<string>(lines);
            int line = Next(MenuChoices, "PickFromMenu");
            if (line >= 0) chosen(line);
        }

        public bool OpenFolder(string folder)
        {
            Calls.Add("OpenFolder");
            OpenedFolders.Add(folder);
            return CanOpen;
        }

        public bool OpenLink(string address)
        {
            Calls.Add("OpenLink");
            OpenedLinks.Add(address);
            return CanOpen;
        }

        public void Chime() => Chimes++;

        public bool Copy(string text)
        {
            Clipboard = text;
            return true;
        }
    }
}
