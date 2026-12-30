using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.IO
{
    /// <summary>How far a long task has got, for the progress bar and the line beside it.</summary>
    public sealed class WorkProgress
    {
        public WorkProgress(string text, int done = 0, int total = 0)
        {
            Text = text;
            Done = done;
            Total = total;
        }

        /// <summary>What is being done, in the user's language.</summary>
        public string Text { get; }

        public int Done { get; }

        /// <summary>0 when the end is not known, as in a search.</summary>
        public int Total { get; }
    }

    /// <summary>What came of "Add files", "Add folder" or a drop on the window.</summary>
    public sealed class AddOutcome
    {
        /// <summary>The projects that were added, including any that could not be read.</summary>
        public List<ProjectFile> Added { get; } = new List<ProjectFile>();

        /// <summary>True when the places given hold no project file at all.</summary>
        public bool NothingFound { get; internal set; }

        /// <summary>Projects among them that were already in the list.</summary>
        public int AlreadyLoaded { get; internal set; }

        /// <summary>
        /// Copies made by the MMBackup plugin that were met on the way and left out, for the
        /// user to decide about. To add them after all, give them to Add.
        /// </summary>
        public List<string> AutoBackups { get; } = new List<string>();

        /// <summary>How many copies those are: a project and its effect file count as one.</summary>
        public int AutoBackupCount => AutoBackups.Select(f => PathText.Key(System.IO.Path.ChangeExtension(f, null))).Distinct().Count();

        /// <summary>Missing files that the rules already known fixed straight away.</summary>
        public int FixedByRules { get; internal set; }

        /// <summary>
        /// What the automatic look through "My asset folders" found. Null when there was
        /// no need for one (nothing missing) or no such folder is set up.
        /// </summary>
        public SearchOutcome Search { get; internal set; }

        public int Unreadable => Added.Count(p => !p.CanBeChanged);

        /// <summary>For Reload: how many files in the lists have changed since the last time.</summary>
        public int Changed { get; internal set; }
    }

    /// <summary>What came of a search through asset folders.</summary>
    public sealed class SearchOutcome
    {
        /// <summary>True when there was nothing to look for.</summary>
        public bool NothingMissing { get; internal set; }

        /// <summary>True when "Search my asset folders" was asked for but Settings lists none.</summary>
        public bool NoFolders { get; internal set; }

        public bool Cancelled { get; internal set; }

        public int FilesSeen { get; internal set; }

        /// <summary>True when the only folders to look in are on a server.</summary>
        public bool NowhereToLook { get; internal set; }

        /// <summary>Files that got a new location, by name or through a rule learned on the way.</summary>
        public int Found { get; internal set; }

        /// <summary>Files for which several candidates fit equally well.</summary>
        public int NeedChoice { get; internal set; }

        public int StillMissing { get; internal set; }
    }

    /// <summary>What became of one list of MMD Credit Manager when fixes were applied.</summary>
    public sealed class CreditResult
    {
        public string File { get; internal set; }

        /// <summary>True for the database, false for a .mcmp file.</summary>
        public bool IsDatabase { get; internal set; }

        /// <summary>Ready when it could be read. Otherwise nothing was tried, and <see cref="Item"/> is null.</summary>
        public CreditState State { get; internal set; }

        public ApplyItem Item { get; internal set; }

        /// <summary>For the database: entries added and removed. For a .mcmp file: folders brought up to date, and 0.</summary>
        public int Changed { get; internal set; }

        public int Removed { get; internal set; }

        public bool Updated => Item != null && Item.Outcome == ApplyOutcome.Updated;

        /// <summary>Folders that are gone, nobody knows where to.</summary>
        public int NotFound { get; internal set; }

        /// <summary>Folders on a server, where nobody looks, without a known copy on this PC.</summary>
        public int NotChecked { get; internal set; }

        /// <summary>Changes that were planned but not made, because the new place was no longer there.</summary>
        public int Lost { get; internal set; }

        /// <summary>It was read, and nothing in it has to change.</summary>
        public bool NothingToDo => Item == null && State == CreditState.Ready && Lost == 0;

        /// <summary>Some of it, or all, is still to be done.</summary>
        public bool Unfinished => !NothingToDo && (!Updated || Lost > 0);
    }

    /// <summary>What "Apply fixes" did, ready to be shown as one list.</summary>
    public sealed class ApplyReport
    {
        /// <summary>The projects. Empty when only lists of MMD Credit Manager were brought up to date.</summary>
        public ApplyResult Result { get; internal set; }

        /// <summary>The lists of MMD Credit Manager, as far as something had to change in them or went wrong.</summary>
        public List<CreditResult> Credits { get; } = new List<CreditResult>();

        /// <summary>Things to be aware of that are not failures, e.g. an effect file naming a model the project lacks.</summary>
        public List<Problem> Warnings { get; } = new List<Problem>();

        /// <summary>How many files still need attention after the update.</summary>
        public int StillMissing { get; internal set; }

        public bool ProjectsSaved => Result != null && Result.Count(ApplyOutcome.Updated) > 0;

        public bool AnythingSaved => ProjectsSaved || Credits.Any(c => c.Updated);

        /// <summary>True when every project that had fixes was updated and checked.</summary>
        public bool AllSaved => Result != null && Result.Items.Count > 0 && Result.Items.All(i => i.Outcome == ApplyOutcome.Updated);
    }

    /// <summary>
    /// Everything the screens do, without the screens: add projects, locate a file,
    /// search, preview, apply, undo, and remember the work in progress. Each action
    /// writes plain sentences to the activity log and saves the session afterwards.
    ///
    /// The screens call one action at a time. Long ones (Add, Search, Apply, Undo,
    /// Reopen) may be run on a background thread, as long as nothing else is called
    /// until they return.
    ///
    /// What it does for MMD Credit Manager is in WorkspaceCredits.cs.
    /// </summary>
    public sealed partial class Workspace
    {
        private readonly IFileOps _ops;
        private readonly IEnvironmentSource _pc;
        private readonly string _dataFolder;
        private bool _touched; // something was loaded in this run, so its session replaces the remembered one
        private volatile bool _saving;
        private readonly List<SavedMove> _moved = new List<SavedMove>();
        private readonly EarlierMoves _earlier;

        // What the last update could not finish in the lists of MMD Credit Manager: "Try again" is
        // about these. For a .mcmp file: what was going to change in it.
        private readonly Dictionary<string, HashSet<string>> _creditsAgain = new Dictionary<string, HashSet<string>>();
        private bool _databaseAgain;
        private HashSet<string> _databaseLost = new HashSet<string>(); // what the last update could not change in the database, as its new place was gone
        private HashSet<string> _databasePlanned = new HashSet<string>(); // what would change in it, as last compared
        private CreditListFile _database; // as it was read last, for the number beside its tick
        private readonly HashSet<string> _changedSince = new HashSet<string>(); // projects read again since the last Reload, for it to tell
        private CreditProjects _finishing; // the .mcmp files of an interrupted update that is being finished
        private string _updateOfThisRun; // which of the updates "Undo" knows was made in this run

        /// <summary>One fix saved in this run: a file's old and new location, and where it was saved.</summary>
        private sealed class SavedMove
        {
            public string Old, New;
            public string Project; // the project it was saved into, as PathText.Key
            public string Update;  // that update: see ApplyJournal.Started
        }

        /// <param name="pc">How to ask Windows about running programs; replaced in tests.</param>
        /// <param name="dataFolder">The program's own folder: settings, session, notes.</param>
        /// <param name="clock">The current time; replaced in tests.</param>
        public Workspace(IFileOps ops, IEnvironmentSource pc, string dataFolder, Func<DateTime> clock = null)
        {
            _ops = ops;
            _earlier = new EarlierMoves(ops);
            _pc = pc;
            _dataFolder = dataFolder;
            Log = new ActivityLog(clock);
            Store = new SessionStore(ops, dataFolder);
            Writer = new SafeWriter(ops, dataFolder, clock);
            Settings = new Settings();
            Session = new RelocationSession(ops, Settings.TextEncoding());
        }

        public Settings Settings { get; private set; }

        public RelocationSession Session { get; private set; }

        public ActivityLog Log { get; }

        public SessionStore Store { get; }

        public SafeWriter Writer { get; }

        public string DataFolder => _dataFolder;

        /// <summary>The session remembered from the previous run, if it had anything in it.</summary>
        public SavedSession LastSession { get; private set; }

        /// <summary>True when the previous run did not close properly and the user wants to be offered their work back.</summary>
        public bool WasInterrupted => LastSession != null && !LastSession.ClosedProperly && Settings.RestoreSession;

        /// <summary>True when "Reopen last session" has something to reopen.</summary>
        public bool CanReopen => LastSession != null && Session.Projects.Count == 0 && Session.Credits.Files.Count == 0;

        public bool CanApply => Session.Count(RowStatus.Fixed) > 0 || CreditProjectsToUpdate.Any() || (UpdatesDatabase && (_databaseAgain || DatabaseChanges > 0));

        /// <summary>How many entries of the database applying fixes would add or remove. 0 while its box is not ticked.</summary>
        public int DatabaseChanges { get; private set; }

        /// <summary>The .mcmp files with something to change, and those the last update could not save.</summary>
        private IEnumerable<CreditProject> CreditProjectsToUpdate
            => Settings.UpdateCreditProjects ? Session.Credits.Files.Where(f => f.Moves.Count > 0 || ToTryAgain(f)) : new CreditProject[0];

        private bool ToTryAgain(CreditProject file) => _creditsAgain.ContainsKey(PathText.Key(file.File));

        private bool UpdatesDatabase => Settings.UpdateDatabase && KnowsCreditManager;

        /// <summary>
        /// True from the moment project files start being written until that has ended
        /// normally. If the program is stopped by an unexpected error it stays true, which
        /// tells the safety net that an update was under way.
        /// </summary>
        public bool WasSaving => _saving;

        /// <summary>True when MMD is running, so saving a project there could overwrite the fixes.</summary>
        public bool IsMmdRunning => EnvironmentProbe.IsMmdRunning(_pc);

        // ---- Starting and closing ------------------------------------------------------

        /// <summary>
        /// Reads the settings and gets ready. On the very first run, finds MMD by itself
        /// so the user does not have to set anything up.
        /// </summary>
        public void Start()
        {
            Settings = Settings.Load(_ops, _dataFolder);
            Strings.Use(Settings.Language);
            Log.Tell("Log.Started", AppInfo.Name, AppInfo.Version);

            bool firstRun = Settings.FirstRun; // no longer true once they are saved, which can happen at the next step
            LastSession = Store.Last(); // read before this run writes its own
            List<string> onServers = Settings.DropServers();
            Skipped(onServers);
            if (!Settings.KeepsRules) TakeOverRules();
            NewSession();

            if (firstRun)
            {
                FindMmd();
                SaveSettings();
            }
            else if (onServers.Count > 0) SaveSettings(); // told once, not at every start

            FindCreditManager(); // the Fix paths tab only has a part for it if it is there
        }

        /// <summary>
        /// Up to version 0.2.0 a rule was only kept if its Remember box was ticked, which few would
        /// think of. The rules of the last session are taken over, so that nobody loses theirs with an update.
        /// </summary>
        private void TakeOverRules()
        {
            List<MappingRule> rules = Settings.RememberedRules();
            if (LastSession != null) rules.AddRange(LastSession.Rules.Select(r => r.ToRule()).Where(r => r != null && NetworkPlaces.MayLookAt(r.NewFolder) && !rules.Any(k => k.SameAs(r))));
            foreach (MappingRule rule in rules) rule.Remember = true;
            Settings.RememberRules(rules);
            Settings.KeepsRules = true;
            if (rules.Count > 0) SaveSettings(); // otherwise there is no hurry: they are saved when the program closes
        }

        /// <summary>Called when the program closes normally.</summary>
        public void Close()
        {
            Settings.RememberRules(Session.Rules);
            SaveSettings();

            if (_touched) Store.MarkClosed(Session);
            else Store.MarkClosed(LastSession); // nothing was loaded: last time's session stays available
        }

        /// <summary>The user was offered their interrupted work back and said no.</summary>
        public void DeclineRestore() => Store.MarkClosed(LastSession);

        /// <summary>Saves the settings. Failing to do so is noted but never stops the work.</summary>
        public bool SaveSettings()
        {
            try
            {
                Settings.Save(_ops, _dataFolder);
                return true;
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                Log.Warn("Log.SettingsNotSaved", ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Looks for MikuMikuDance.exe (see EnvironmentProbe) and adds what it finds to
        /// the settings. Returns the folders that were new.
        /// </summary>
        public List<string> FindMmd()
        {
            var added = new List<string>();
            foreach (string folder in EnvironmentProbe.FindMmd(_pc, _ops, Session.Projects.Select(p => p.FilePath)))
            {
                if (!Settings.AddFolder(Settings.MmdFolders, folder)) continue;
                added.Add(folder);
                Log.Tell("Log.MmdFound", folder);
            }

            if (added.Count > 0) Session.SetMmdFolders(Settings.MmdFolders);
            return added;
        }

        private void NewSession()
        {
            Session = new RelocationSession(_ops, Settings.TextEncoding(), Settings.MmdFolders);
            _changedSince.Clear();
            foreach (MappingRule rule in Settings.RememberedRules()) Session.AddRule(rule);
        }

        // ---- Projects ------------------------------------------------------------------

        /// <summary>
        /// Adds projects: each input is a project file (its partner comes along) or a
        /// folder (every project inside it). Rules already known are tried at once.
        /// </summary>
        public AddOutcome Add(IEnumerable<string> inputs, CancellationToken cancel = default(CancellationToken),
                              Action<WorkProgress> progress = null)
        {
            var outcome = new AddOutcome();
            progress?.Invoke(new WorkProgress(Strings.Get("Progress.Loading")));

            List<string> places = WithoutServers(inputs);
            var copies = new List<string>();
            var credits = new List<string>();
            List<string> files = ProjectScanner.Scan(_ops, places, cancel, copies, LooksForCredits ? credits : null);
            var loaded = new HashSet<string>(Session.Projects.Select(p => PathText.Key(p.FilePath)));
            outcome.AutoBackups.AddRange(copies.Where(f => !loaded.Contains(PathText.Key(f))));
            if (files.Count == 0)
            {
                outcome.NothingFound = true;
                return outcome;
            }

            Load(files, credits, outcome, cancel, progress, () => Session.RememberFolders(places.Where(p => !string.IsNullOrWhiteSpace(p) && _ops.FolderExists(p))));
            return outcome;
        }

        /// <summary>The second half of Add and Reload: reads the files found, tries the rules, and searches the asset folders.</summary>
        /// <param name="credits">The .mcmp files met on the way.</param>
        /// <param name="loaded">Called when the files are in the list, before the session is written down.</param>
        private void Load(List<string> files, List<string> credits, AddOutcome outcome, CancellationToken cancel, Action<WorkProgress> progress, Action loaded = null)
        {
            string reading = Strings.Get("Progress.Loading");
            outcome.AlreadyLoaded = files.Count(f => Session.Projects.Any(p => PathText.Same(p.FilePath, f)));
            int fixedBefore = Session.Count(RowStatus.Fixed);

            outcome.Added.AddRange(Session.AddProjects(files, cancel,
                (done, total, file) => progress?.Invoke(new WorkProgress(reading, done, total))));
            if (cancel.IsCancellationRequested) outcome.AutoBackups.Clear(); // stopped by the user: no questions about more
            loaded?.Invoke();
            TakeCredits(credits);
            if (outcome.Added.Count == 0)
            {
                Remember(); // a folder may be new even when its projects are not
                SearchForNewCredits(cancel, progress);
                return;
            }

            _touched = true;

            // Locations kept relative to MMD's own folder cannot be checked without knowing
            // where MMD is. A project inside the MMD folder often gives that away.
            if (Settings.MmdFolders.Count == 0 && Session.Rows.Any(r => r.Status == RowStatus.Unknown && !r.OnServer) && FindMmd().Count > 0)
                SaveSettings();

            Dictionary<ProjectFile, ProjectTally> tally = Session.Tally();
            foreach (ProjectFile project in outcome.Added)
            {
                if (project.CanBeChanged)
                    Log.Tell("Log.Loaded", project.FileName, tally[project].Used, tally[project].Missing);
                else
                    Log.Say(project.LoadProblem);
            }

            outcome.FixedByRules = Math.Max(0, Session.Count(RowStatus.Fixed) - fixedBefore);
            if (outcome.FixedByRules > 0) Log.Tell("Log.FixedMore", outcome.FixedByRules);

            Remember();

            // "My asset folders" are searched without being asked.
            if (Settings.AssetFolders.Count > 0 && Missing() > 0 && !cancel.IsCancellationRequested)
                outcome.Search = Search(Settings.AssetFolders, cancel, progress, asked: false);
        }

        /// <summary>Takes projects off the list. The files themselves are not touched.</summary>
        public void Remove(params ProjectFile[] projects)
        {
            List<ProjectFile> gone = (projects ?? new ProjectFile[0]).Where(p => p != null && Session.Projects.Contains(p)).ToList();
            if (gone.Count == 0) return;
            Session.RemoveProjects(gone);
            var used = new HashSet<string>(Session.Projects.Select(p => PathText.Key(PathText.Folder(p.FilePath))));
            Session.Credits.RemoveFound(f => used.Contains(PathText.Key(PathText.Folder(f))) || Session.Folders.Any(folder => PathText.IsInside(f, folder)));
            foreach (ProjectFile project in gone) Log.Tell("Log.Removed", project.FileName);
            Remember();
        }

        /// <summary>"Copy version info", for a problem report.</summary>
        public string VersionInfo(int displayPercent) => VersionReport.Build(_ops, _pc, Settings, displayPercent);

        /// <summary>
        /// "Reload": reads every project from disk again, keeping the chosen fixes that still
        /// apply, searches the asset folders if files are missing, and says how many files are new
        /// and how many have changed since the last time (also those that were already read again
        /// when the window came back). New are projects in the folders that were added, or beside
        /// a loaded project (its effect file). Projects the user took off the list stay off, and
        /// copies made by the MMBackup plugin are passed over, as that makes new ones all the time.
        /// </summary>
        public AddOutcome ReloadAll(CancellationToken cancel = default(CancellationToken), Action<WorkProgress> progress = null)
        {
            var outcome = new AddOutcome();
            progress?.Invoke(new WorkProgress(Strings.Get("Progress.Loading")));
            NothingToTryAgain();
            int creditsBefore = Session.Credits.Files.Count;
            SayChanged(Session.ReloadAll());

            var credits = new List<string>();
            var known = new HashSet<string>(Session.Projects.Select(p => p.FilePath).Concat(Session.LeftOut).Select(PathText.Key));
            List<string> fresh = ProjectScanner.Scan(_ops, Session.Folders.Concat(Session.Projects.Select(p => p.FilePath)).ToList(), cancel, null,
                                                     LooksForCredits ? credits : null)
                .Where(f => !known.Contains(PathText.Key(f)) && !ProjectScanner.IsAutoBackup(f)).ToList();

            TakeCredits(credits);
            foreach (CreditProject file in Session.Credits.Reload(cancel)) Log.Tell("Log.CreditsAdded", PathText.FileName(file.File), file.Items);
            if (fresh.Count > 0)
            {
                Load(fresh, new List<string>(), outcome, cancel, progress); // which ends with the search
            }
            else
            {
                Remember();
                if (Settings.AssetFolders.Count > 0 && Missing() > 0 && !cancel.IsCancellationRequested)
                    outcome.Search = Search(Settings.AssetFolders, cancel, progress, asked: false);
            }

            // Last, so that it is what the status line says.
            int added = outcome.Added.Count + Math.Max(0, Session.Credits.Files.Count - creditsBefore);
            outcome.Changed = Session.Projects.Count(p => _changedSince.Contains(PathText.Key(p.FilePath)))
                              + (Settings.UpdateCreditProjects ? Session.Credits.Changed.Count() : 0);
            if (added + outcome.Changed > 0) Log.Tell("Log.ReloadedNew", added, outcome.Changed);
            else Log.Tell("Log.ReloadedAll");
            ForgetChanges();
            return outcome;
        }

        private void SayChanged(IEnumerable<ProjectFile> projects)
        {
            foreach (ProjectFile project in projects)
            {
                Log.Tell("Log.Reloaded", project.FileName);
                _changedSince.Add(PathText.Key(project.FilePath));
            }
        }

        /// <summary>After Reload has told them, and after this program wrote the files itself.</summary>
        private void ForgetChanges()
        {
            _changedSince.Clear();
            Session.Credits.ForgetChanges();
        }

        /// <summary>
        /// What the lists were made from, to find out in the background whether that is still so.
        /// If it is not, <see cref="RefreshChanged"/> brings them up to date.
        /// </summary>
        public DiskLook TakeLook()
        {
            IEnumerable<KeyValuePair<string, string>> files = Session.Projects.Select(p => new KeyValuePair<string, string>(p.FilePath, p.Stamp));
            bool credits = Settings.UpdateCreditProjects;
            return new DiskLook(_ops, credits ? files.Concat(Session.Credits.SeenFiles()) : files, Session.Credits.Facts);
        }

        /// <summary>
        /// Called when the window becomes active again and something is not as it was: reads again
        /// any project or .mcmp file that another program saved in the meantime (typically MMD),
        /// and looks again which folders have moved. If that brings up missing files that were not
        /// there before, the asset folders are searched, as when a project is added. Returns how
        /// many projects were read again.
        /// </summary>
        public int RefreshChanged(CancellationToken cancel = default(CancellationToken), Action<WorkProgress> progress = null)
        {
            HashSet<string> before = MissingNow();
            List<ProjectFile> fresh = Session.RefreshChanged();
            SayChanged(fresh);
            Session.Credits.RefreshChanged();
            Remember();
            SearchForNew(before, cancel, progress);
            return fresh.Count;
        }

        private HashSet<string> MissingNow() => new HashSet<string>(Rows.Where(IsSought).Select(r => r.Id));

        /// <summary>Searches the asset folders without being asked, if something is missing now that was not before.</summary>
        private void SearchForNew(HashSet<string> before, CancellationToken cancel, Action<WorkProgress> progress)
        {
            if (Settings.AssetFolders.Count > 0 && !cancel.IsCancellationRequested && MissingNow().Any(id => !before.Contains(id)))
                Search(Settings.AssetFolders, cancel, progress, asked: false);
        }

        /// <summary>True for a file or folder in the list that rules and searches try to find a place for.</summary>
        public bool IsSought(PathRow row) => Session.IsSought(row);

        // ---- Fixing --------------------------------------------------------------------

        /// <summary>
        /// "Locate..." and "Use this file": sets where a file is now. A rule is learned
        /// from it and tried on everything else that is missing. Returns null, a warning
        /// (the fix stands), or an error (the row shows as Problem).
        /// </summary>
        public Problem Locate(PathRow row, string file)
        {
            if (row == null) return null;
            if (row.IsFolder) return LocateFolder(row, file);
            if (!NetworkPlaces.MayLookAt(file)) return Problem.Error(ProblemCode.NetworkPlace, file); // the row stays as it is
            int fixedBefore = Session.Count(RowStatus.Fixed) - (row.Status == RowStatus.Fixed ? 1 : 0);
            int rulesBefore = Session.Rules.Count;

            Problem problem = Session.Fix(row, file, FixedBy.You);

            if (row.Status == RowStatus.Fixed)
            {
                LastPickFolder = PathText.Folder(row.NewPath);
                Log.Tell("Log.Located", PathText.FileName(row.OriginalPath));
                SayNewRules(rulesBefore);
                int more = Session.Count(RowStatus.Fixed) - fixedBefore - 1;
                if (more > 0) Log.Tell("Log.FixedMore", more);
            }

            if (problem != null) Log.Say(problem);
            Remember();
            return problem;
        }

        /// <summary>The folder of the file most recently located by hand. Null until then.</summary>
        public string LastPickFolder { get; private set; }

        /// <summary>
        /// The folder "Locate..." should open in, so that the user has as little clicking
        /// to do as possible. In order: where the folder rules say this file's folder (or
        /// the nearest folder above it) should be now; the nearest folder of the old
        /// location that still exists, unless that is only the drive; where the last file
        /// was picked; the first asset folder. Null when none of these exists.
        /// </summary>
        public string WhereToStartLooking(PathRow row) => WhereToStartLookingFor(row?.OriginalPath);

        /// <param name="location">The old location of a file, or of a folder.</param>
        private string WhereToStartLookingFor(string location)
        {
            if (location != null && PathText.IsFull(location))
            {
                string oldFolder = PathText.Folder(location);

                foreach (MappingRule rule in Session.Rules)
                {
                    if (!rule.On || rule.SingleFile) continue;
                    string[] top = PathText.Split(rule.NewFolder);
                    string moved = rule.Apply(PathText.Join(oldFolder, "x"));
                    if (moved == null) continue;

                    string[] parts = PathText.Split(PathText.Folder(moved));
                    for (int keep = parts.Length; keep >= top.Length && keep >= 1; keep--)
                    {
                        string folder = PathText.Display(PathText.Join(parts.Take(keep)));
                        if (NetworkPlaces.MayLookAt(folder) && _ops.FolderExists(folder)) return folder;
                    }
                }

                string[] old = PathText.Split(oldFolder);
                for (int keep = old.Length; keep >= 2; keep--)
                {
                    string folder = PathText.Join(old.Take(keep));
                    if (NetworkPlaces.MayLookAt(folder) && _ops.FolderExists(folder)) return folder;
                }
            }

            if (!string.IsNullOrEmpty(LastPickFolder) && _ops.FolderExists(LastPickFolder)) return LastPickFolder;
            return Settings.AssetFolders.FirstOrDefault(f => _ops.FolderExists(f));
        }

        /// <summary>"Clear fix": forgets the new location chosen for a file.</summary>
        public void Clear(PathRow row)
        {
            if (row == null) return;
            if (row.IsFolder && row.NewPath != null)
            {
                Session.LetGoOfRule(row);
                Session.Credits.Choices.Refuse(row.OriginalPath, row.NewPath);
            }
            else if (!row.IsFolder) Session.Clear(row);

            Remember();
        }

        /// <summary>"Search my asset folders": looks through the folders listed in Settings.</summary>
        public SearchOutcome SearchMine(CancellationToken cancel = default(CancellationToken), Action<WorkProgress> progress = null)
        {
            if (Settings.AssetFolders.Count == 0 && Missing() > 0) return new SearchOutcome { NoFolders = true };
            return Search(Settings.AssetFolders, cancel, progress);
        }

        /// <summary>
        /// Looks for the missing files by name under the given folders. A file found
        /// teaches a folder rule, which may fix more. Stopping half-way uses nothing of
        /// what was seen, because a name that looks unique so far may not be.
        /// </summary>
        /// <param name="asked">False for the search that comes by itself when projects are added.</param>
        public SearchOutcome Search(IEnumerable<string> folders, CancellationToken cancel = default(CancellationToken),
                                    Action<WorkProgress> progress = null, bool asked = true)
        {
            var outcome = new SearchOutcome();
            if (Missing() == 0)
            {
                outcome.NothingMissing = true;
                return outcome;
            }

            List<string> given = (folders ?? new string[0]).Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
            List<string> list = WithoutServers(given);
            if (list.Count == 0 && given.Count > 0)
            {
                outcome.NowhereToLook = true;
                return outcome;
            }

            foreach (string folder in list) Log.Tell("Log.SearchStart", folder);

            int fixedBefore = Count(RowStatus.Fixed);
            int rulesBefore = Session.Rules.Count;
            int seenBefore = Session.LastSearchSaw;
            int seen = 0;

            try
            {
                Session.Search(list, cancel, count =>
                {
                    seen = count;
                    progress?.Invoke(new WorkProgress(Strings.Get("Progress.Searching", count)));
                }, asked, MissingFolders());
                UseFoundFolders(asked, cancel);
                outcome.FilesSeen = Math.Max(0, Session.LastSearchSaw - seenBefore);
            }
            catch (OperationCanceledException)
            {
                outcome.Cancelled = true;
                outcome.FilesSeen = seen;
                Log.Tell("Log.SearchCancelled");
            }

            Remember(); // which also compares the .mcmp files anew, for the numbers below
            outcome.Found = Math.Max(0, Count(RowStatus.Fixed) - fixedBefore);
            outcome.NeedChoice = Count(RowStatus.NeedsChoice);
            outcome.StillMissing = Rows.Count(r => r.NeedsAttention);

            if (!outcome.Cancelled)
            {
                SayNewRules(rulesBefore);
                Log.Tell("Log.SearchDone", outcome.FilesSeen, outcome.Found, outcome.StillMissing);
            }

            return outcome;
        }

        /// <summary>Adds a folder to "My asset folders", so it is searched automatically from now on. False when it is there already, or on a server.</summary>
        public bool RememberAssetFolder(string folder)
        {
            if (Refused(folder) || !Settings.AddFolder(Settings.AssetFolders, folder)) return false;
            SaveSettings();
            return true;
        }

        private int Missing() => Rows.Count(IsSought);

        private void SayNewRules(int rulesBefore)
        {
            for (int i = rulesBefore; i < Session.Rules.Count; i++)
            {
                MappingRule rule = Session.Rules[i];
                Log.Tell("Log.RuleLearned", PathText.Display(rule.OldFolder), PathText.Display(rule.NewFolder));
            }
        }

        // ---- Previewing, saving, undoing -----------------------------------------------

        /// <summary>
        /// Everything "Apply fixes" would change: projects, then the lists of MMD Credit Manager, as
        /// they are on disk at this moment. Changes nothing.
        /// </summary>
        public List<PreviewProject> Preview()
        {
            if (Settings.UpdateCreditProjects)
            {
                Session.Credits.RefreshChanged();
                CompareCredits();
            }

            List<PreviewProject> preview = Paths.Preview.Build(Session);
            preview.AddRange(CreditProjectsToUpdate.Where(f => f.Moves.Count > 0).Select(f => Paths.Preview.Of(f.File, f.Moves)));
            if (UpdatesDatabase)
            {
                CreditPlan plan = PlanCredits(KnownMoves(), Session.Credits);
                List<CreditMove> moves = plan.MovesFor(DatabaseMode);
                if (moves.Count > 0) preview.Add(Paths.Preview.Of(plan.File, moves));
            }

            return preview;
        }

        /// <summary>The folders the safe copies will be put in: one next to each folder that holds a project to be updated.</summary>
        /// <param name="preview">What <see cref="Preview"/> gave, if that is at hand.</param>
        public List<string> BackupFolders(List<PreviewProject> preview = null)
        {
            var folders = new List<string>();
            foreach (PreviewProject project in preview ?? Preview())
            {
                string folder = SafeWriter.BackupRootFor(project.FilePath);
                if (!folders.Exists(f => PathText.Same(f, folder))) folders.Add(folder);
            }

            return folders;
        }

        /// <summary>
        /// "Apply fixes": saves the chosen locations into the projects (backup first,
        /// checked before and after; see SafeWriter), then reads every project again
        /// so the lists show what is on disk. The lists of MMD Credit Manager follow, if the
        /// user wants that; they become part of the same update, with the same way back.
        /// </summary>
        public ApplyReport Apply(Action<WorkProgress> progress = null)
        {
            var report = new ApplyReport();

            Writer.Progress = step => progress?.Invoke(new WorkProgress(
                step.FilePath == null ? Strings.Get("Progress.Done") : Strings.Get("Progress.Saving", Path.GetFileName(step.FilePath)),
                step.Done, step.Total));
            bool fixes = Session.Count(RowStatus.Fixed) > 0;
            _saving = true;
            try
            {
                report.Result = fixes ? Writer.Apply(Session.ChangeList()) : new ApplyResult();
            }
            finally
            {
                Writer.Progress = null;
            }

            _saving = false; // not in "finally": after an unexpected error it has to stay true

            if (report.ProjectsSaved)
            {
                _updateOfThisRun = LastUpdate()?.Started;
                var saved = new HashSet<string>(report.Result.Items.Where(i => i.Outcome == ApplyOutcome.Updated).Select(i => PathText.Key(i.FilePath)));
                foreach (PathRow row in Session.Rows.Where(r => r.Status == RowStatus.Fixed))
                    foreach (string project in row.Fields.Select(f => f.Owner).Distinct().Select(o => PathText.Key(o.FilePath)).Where(saved.Contains))
                        _moved.Add(new SavedMove { Old = row.OriginalPath, New = row.NewPath, Project = project, Update = _updateOfThisRun });
            }

            foreach (ApplyItem item in report.Result.Items)
            {
                if (item.Outcome == ApplyOutcome.Updated)
                {
                    // In the order it happened; and the last line, which stays in the status line, is the good news.
                    if (!string.IsNullOrEmpty(item.BackupPath))
                        Log.Tell("Log.BackupMade", item.FileName, Path.GetDirectoryName(item.BackupPath));
                    Log.Tell("Log.Saved", item.FileName, item.Locations);
                }

                SayKept(item);
                foreach (Problem problem in item.Problems) Log.Say(problem);
            }

            foreach (Problem problem in report.Result.Problems) Log.Say(problem);

            if (report.ProjectsSaved || !fixes || _databaseAgain || _creditsAgain.Count > 0) ApplyCredits(report, Session.Credits, progress);
            Session.ReloadAll();
            report.Warnings.AddRange(ProjectValidator.CheckPairs(Session.Projects));
            foreach (Problem warning in report.Warnings) Log.Say(warning);
            report.StillMissing = Session.Rows.Count(r => r.NeedsAttention);

            ForgetChanges();
            Remember();
            return report;
        }

        /// <summary>The most recent finished update, which "Undo" would put back. Null when there is none.</summary>
        public ApplyJournal LastUpdate() => Writer.LastUpdate();

        /// <summary>
        /// "Undo last update": puts the safe copies back. A project changed by something
        /// else since is left alone and reported, unless <paramref name="evenIfChangedSince"/>
        /// is true (the user has been asked). Returns null when there is nothing to undo.
        /// </summary>
        public ApplyResult Undo(bool evenIfChangedSince = false)
        {
            ApplyJournal last = Writer.LastUpdate();
            return last == null ? null : PutBack(last, evenIfChangedSince);
        }

        private ApplyResult PutBack(ApplyJournal notes, bool evenIfChangedSince)
        {
            _saving = true;
            NothingToTryAgain();
            ApplyResult result = Writer.PutBack(notes, evenIfChangedSince);
            _saving = false;

            // What was taken back is no longer known to have moved: it may have been the wrong place.
            var back = new HashSet<string>(result.Items.Where(i => i.Problems.Count == 0).Select(i => PathText.Key(i.FilePath)));
            _moved.RemoveAll(m => m.Update == notes.Started && back.Contains(m.Project));
            foreach (ApplyItem item in result.Items)
            {
                SayKept(item);
                if (item.Outcome == ApplyOutcome.PutBack) Log.Tell("Log.Undone", item.FileName);
                foreach (Problem problem in item.Problems) Log.Say(problem);
            }

            Session.ReloadAll();
            Session.Credits.ReadAgain();
            ForgetChanges();
            Remember();
            return result;
        }

        /// <summary>Says where a newer version went that the original has replaced.</summary>
        private void SayKept(ApplyItem item)
        {
            if (item.KeptAs != null) Log.Tell("Log.BackupMade", Path.GetFileName(item.KeptAs), Path.GetDirectoryName(item.KeptAs));
        }

        // ---- Backups no longer needed --------------------------------------------------

        /// <summary>
        /// Which backups could be deleted: those of the projects and .mcmp files in the list, and
        /// of MMD Credit Manager's database. What Undo or an interrupted update needs is never among them.
        /// Changes nothing.
        /// </summary>
        public BackupCleanup PlanCleanup()
        {
            IEnumerable<string> files = Session.Projects.Select(p => p.FilePath).Concat(Session.Credits.Files.Select(f => f.File));
            if (KnowsCreditManager) files = files.Concat(new[] { PathText.Join(Settings.CreditManagerFolder, CreditPlan.ListName) });
            BackupCleanup plan = BackupCleanup.Make(_ops, files.ToList(), Writer.NeededBackups());
            if (plan.NotesUnreadable) Log.Warn("Cleanup.NotesUnreadable", null);
            return plan;
        }

        /// <summary>Deletes the backups the user chose to do without, into the Recycle Bin, and the folders that are empty then.</summary>
        public CleanupOutcome CleanUpBackups(BackupCleanup plan, CleanupMode mode, CancellationToken cancel = default(CancellationToken),
                                             Action<WorkProgress> progress = null)
        {
            var outcome = new CleanupOutcome();
            string deleting = Strings.Get("Progress.Cleanup");
            List<string> keep = Writer.NeededBackups(); // asked again, to be certain
            if (keep == null)
            {
                outcome.NotesUnreadable = true;
                Log.Warn("Cleanup.NotesUnreadable", null);
                return outcome;
            }

            var needed = new HashSet<string>(keep.Select(PathText.Key), StringComparer.Ordinal);
            List<OldBackup> files = plan.Files(mode).Where(b => !needed.Contains(PathText.Key(b.File))).ToList();

            string why = null;
            for (int i = 0; i < files.Count && !cancel.IsCancellationRequested; i++)
            {
                progress?.Invoke(new WorkProgress(deleting, i, files.Count));
                try
                {
                    _ops.Recycle(files[i].File);
                    outcome.Deleted++;
                    outcome.Freed += files[i].Size;
                }
                catch (Exception ex) when (IsDiskError(ex))
                {
                    outcome.NotDeleted++;
                    why = ex.Message;
                }
            }

            foreach (string folder in files.Select(b => PathText.Folder(b.File)).Distinct(StringComparer.OrdinalIgnoreCase)) _ops.DeleteFolderIfEmpty(folder);
            foreach (string root in files.Select(b => PathText.Folder(PathText.Folder(b.File))).Distinct(StringComparer.OrdinalIgnoreCase))
                _ops.DeleteFolderIfEmpty(root);

            if (outcome.NotDeleted > 0) Log.Warn("Log.Cleanup.Failed", why, outcome.NotDeleted);
            if (outcome.Deleted > 0) Log.Tell("Log.Cleanup", outcome.Deleted, BackupCleanup.Megabytes(outcome.Freed));
            return outcome;
        }

        // ---- An update that was interrupted ---------------------

        /// <summary>
        /// The notes of an update that did not finish because the program or the PC
        /// stopped half-way. Null when there are none, which is nearly always.
        /// </summary>
        public ApplyJournal Unfinished() => Writer.Unfinished();

        /// <summary>What each project of an update looks like on disk now: updated, still the original, or neither.</summary>
        public List<JournalStatus> Look(ApplyJournal notes) => notes == null ? new List<JournalStatus>() : notes.Look(_ops);

        /// <summary>
        /// True when the projects of an interrupted update are done, but not all of the lists of MMD
        /// Credit Manager that belong to it. <see cref="FinishUpdate"/> without notes tries those again.
        /// </summary>
        public bool HasListsToFinish => _finishing != null;

        /// <summary>
        /// "Finish updating": does the projects the interrupted update did not reach. Once all are
        /// done, the lists of MMD Credit Manager follow, as they would have then.
        /// </summary>
        public ApplyReport FinishUpdate(ApplyJournal notes)
        {
            var report = new ApplyReport { Result = new ApplyResult() };
            if (notes != null)
            {
                _saving = true;
                report.Result = Writer.Finish(notes, Settings.TextEncoding());
                _saving = false;
                foreach (ApplyItem item in report.Result.Items)
                {
                    SayKept(item);
                    if (item.Outcome == ApplyOutcome.Updated) Log.Tell("Log.Saved", item.FileName, item.Locations);
                    foreach (Problem problem in item.Problems) Log.Say(problem);
                }

                if (!report.Result.Unfinished && report.ProjectsSaved)
                {
                    _updateOfThisRun = LastUpdate()?.Started;
                    foreach (JournalEntry entry in notes.Entries.Where(e => e.Updated))
                        foreach (JournalChange change in entry.Changes.Where(c => !string.IsNullOrEmpty(c.OldLocation) && !string.IsNullOrEmpty(c.NewLocation)))
                            _moved.Add(new SavedMove { Old = change.OldLocation, New = change.NewLocation, Project = PathText.Key(entry.File), Update = _updateOfThisRun });

                    // The session of that run is not open here: its .mcmp files come from what was remembered of it.
                    _finishing = new CreditProjects(_ops);
                    if (LastSession != null) _finishing.Restore(LastSession);
                    Compare(_finishing);
                }
            }

            if (_finishing != null)
            {
                ApplyCredits(report, _finishing, null);
                if (_creditsAgain.Count == 0 && !_databaseAgain) _finishing = null;
            }

            Session.ReloadAll();
            Session.Credits.ReadAgain();
            ForgetChanges();
            Remember();
            return report;
        }

        // ---- Network places (see NetworkPlaces) ----------------------------------------

        private readonly List<string> _skipped = new List<string>();

        /// <summary>
        /// Locations on a server that were skipped since this was last asked, so that the user can be
        /// told: those they picked, and those that an earlier version had saved.
        /// </summary>
        public List<string> TakeSkipped()
        {
            List<string> places = _skipped.ToList();
            _skipped.Clear();
            return places;
        }

        private void Skipped(IEnumerable<string> places)
        {
            foreach (string place in places)
            {
                string shown = PathText.Display(place);
                if (_skipped.Exists(p => PathText.Same(p, shown))) continue;
                _skipped.Add(shown);
                Log.Warn("Log.NetworkPlace", null, shown);
            }
        }

        /// <summary>True for a location on a server, which is then noted as skipped.</summary>
        private bool Refused(string place)
        {
            if (NetworkPlaces.MayLookAt(place)) return false;
            Skipped(new[] { place });
            return true;
        }

        private List<string> WithoutServers(IEnumerable<string> places) => (places ?? new string[0]).Where(p => !Refused(p)).ToList();

        /// <summary>"Restore the originals" after an interrupted update. See <see cref="Undo"/> for the parameter.</summary>
        public ApplyResult PutBackUnfinished(ApplyJournal notes, bool evenIfChangedSince = false)
            => notes == null ? new ApplyResult() : PutBack(notes, evenIfChangedSince);

        // ---- Folder rules (the Folder rules tab) ---------------------------------------

        /// <summary>
        /// "Add rule": a rule typed by the user. False when a folder is missing, both are
        /// the same, or a rule already says exactly this. The new rule is tried at once.
        /// </summary>
        public bool AddRule(string oldFolder, string newFolder)
        {
            MappingRule rule = Typed(oldFolder, newFolder, false);
            return rule != null && Use(rule);
        }

        /// <summary>A new rule is tried at once. False when another rule already says the same.</summary>
        private bool Use(MappingRule rule)
        {
            int before = Session.Count(RowStatus.Fixed);
            if (!Session.AddRule(rule)) return false;
            Session.AllowAgain(rule);
            Session.AutoFix();
            Log.Tell("Log.RuleAdded", PathText.Display(rule.OldFolder), PathText.Display(rule.NewFolder));
            SayFixedMore(before);
            Remember();
            return true;
        }

        /// <summary>
        /// "Edit": the rule says something else from now on. Files it already fixed stay
        /// fixed. False when the new folders are not usable or another rule already says the same.
        /// </summary>
        public bool ChangeRule(MappingRule rule, string oldFolder, string newFolder)
        {
            if (rule == null) return false;
            MappingRule changed = Typed(oldFolder, newFolder, rule.SingleFile);
            if (changed == null) return false;
            if (changed.SameAs(rule)) return true; // nothing was changed

            changed.On = rule.On;
            changed.Remember = rule.Remember;
            changed.FixedCount = rule.FixedCount; // it is still "this rule" to the user: what it fixed so far counts on
            int before = Session.Count(RowStatus.Fixed);
            if (!Session.ReplaceRule(rule, changed)) return false;
            Session.AllowAgain(changed);
            Session.AutoFix();

            Log.Tell("Log.RuleChanged", PathText.Display(changed.OldFolder), PathText.Display(changed.NewFolder));
            SayFixedMore(before);
            RulesChanged();
            return true;
        }

        /// <summary>"Delete": the rule is gone, also from the remembered ones. Files it fixed stay fixed.</summary>
        public void DeleteRule(MappingRule rule)
        {
            if (rule == null || !Session.Rules.Contains(rule)) return;
            Session.RemoveRule(rule);
            Log.Tell("Log.RuleDeleted", PathText.Display(rule.OldFolder), PathText.Display(rule.NewFolder));
            RulesChanged();
        }

        /// <summary>The "On" tick. Switching a rule on tries it at once; returns how many more files that fixed.</summary>
        public int SetRuleOn(MappingRule rule, bool on)
        {
            if (rule == null || rule.On == on) return 0;
            rule.On = on;

            int more = 0;
            if (on)
            {
                int before = Session.Count(RowStatus.Fixed);
                Session.AllowAgain(rule);
                Session.AutoFix();
                more = SayFixedMore(before);
            }

            RulesChanged();
            return more;
        }

        /// <summary>The "Remember" tick: keep this rule for next time, or stop keeping it.</summary>
        public void SetRuleRemembered(MappingRule rule, bool remember)
        {
            if (rule == null || rule.Remember == remember) return;
            rule.Remember = remember;
            RulesChanged();
        }

        /// <summary>"Try all rules again". Returns how many more files were fixed.</summary>
        public int TryAllRules()
        {
            int before = Session.Count(RowStatus.Fixed);
            Session.AllowAgain(null);
            Session.AutoFix();
            int more = Session.Count(RowStatus.Fixed) - before;
            Log.Tell(more > 0 ? "Rules.Tried" : "Rules.Tried.None", more);
            Remember();
            return more;
        }

        /// <summary>
        /// The folders that hold files still needing attention, and every folder above
        /// them: what the "old folder" of a rule typed by hand most likely is. Offered in
        /// the rule dialog so that nobody has to type a long location.
        /// </summary>
        public List<string> FoldersOfMissingFiles()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var folders = new List<string>();
            foreach (PathRow row in Session.Rows)
            {
                if (!row.NeedsAttention || !PathText.IsFull(row.OriginalPath)) continue;
                string[] parts = PathText.Split(PathText.Folder(row.OriginalPath));
                for (int keep = parts.Length; keep >= 1; keep--)
                {
                    string folder = PathText.Display(PathText.Join(parts.Take(keep)));
                    if (seen.Add(folder)) folders.Add(folder);
                }
            }

            folders.Sort(StringComparer.OrdinalIgnoreCase);
            return folders;
        }

        private static MappingRule Typed(string oldFolder, string newFolder, bool singleFile)
        {
            string from = PathText.Normalize(oldFolder), to = PathText.Normalize(newFolder);
            if (from.Length == 0 || to.Length == 0 || PathText.Same(from, to)) return null;
            return new MappingRule(from, to, singleFile, RuleSource.Typed);
        }

        private int SayFixedMore(int fixedBefore)
        {
            int more = Session.Count(RowStatus.Fixed) - fixedBefore;
            if (more > 0) Log.Tell("Log.FixedMore", more);
            return more;
        }

        /// <summary>The remembered rules follow the list straight away, not only when the program closes.</summary>
        private void RulesChanged()
        {
            Settings.RememberRules(Session.Rules);
            SaveSettings();
            Remember();
        }

        // ---- Settings (the Settings tab) -----------------------------------------------

        /// <summary>"auto" (follow Windows), or one of <see cref="Strings.Languages"/>. Takes effect at once.</summary>
        public void SetLanguage(string language)
        {
            Settings.Language = string.IsNullOrWhiteSpace(language) ? Settings.FollowWindows : language;
            Strings.Use(Settings.Language);
            SaveSettings();
        }

        /// <summary>Adds a folder that holds MikuMikuDance.exe. False when the program is not in that folder, or that is on a server.</summary>
        public bool AddMmdFolder(string folder)
        {
            string tidy = PathText.Normalize(folder);
            if (tidy.Length == 0 || Refused(tidy)) return false;
            try
            {
                if (!_ops.FileExists(PathText.Join(tidy, EnvironmentProbe.MmdProgram))) return false;
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                return false;
            }

            if (Settings.AddFolder(Settings.MmdFolders, tidy)) MmdFoldersChanged();
            return true;
        }

        public void RemoveMmdFolder(string folder)
        {
            if (Settings.MmdFolders.RemoveAll(f => PathText.Same(f, folder)) > 0) MmdFoldersChanged();
        }

        /// <summary>"Find automatically". Returns the folders that were new.</summary>
        public List<string> FindMmdNow()
        {
            List<string> added = FindMmd();
            if (added.Count > 0) SaveSettings();
            return added;
        }

        private void MmdFoldersChanged()
        {
            Session.SetMmdFolders(Settings.MmdFolders); // files kept inside MMD's own folder are looked for again
            SaveSettings();
            Remember();
        }

        /// <summary>
        /// The folders with safe copies that "Open backup folder" can show, each once: those of the
        /// last update first, then those of the other files in the lists and of MMD Credit Manager's
        /// database. Empty while there are none: they are made the first time fixes are applied.
        /// </summary>
        public List<string> BackupFoldersToOpen()
        {
            IEnumerable<string> files = Session.Projects.Select(p => p.FilePath).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)
                .Concat(Session.Credits.Files.Select(f => f.File));
            if (KnowsCreditManager) files = files.Concat(new[] { PathText.Join(Settings.CreditManagerFolder, CreditPlan.ListName) });
            ApplyJournal last = LastUpdate();
            if (last != null) files = last.Entries.Select(e => e.File).Concat(files);

            return files.Select(SafeWriter.BackupRootFor).Distinct(StringComparer.OrdinalIgnoreCase).Where(f => NetworkPlaces.MayLookAt(f) && IsThere(f)).ToList();
        }

        private bool IsThere(string folder)
        {
            try
            {
                return _ops.FolderExists(folder);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                return false;
            }
        }

        public void RemoveAssetFolder(string folder)
        {
            if (Settings.AssetFolders.RemoveAll(f => PathText.Same(f, folder)) > 0) SaveSettings();
        }

        public void SetRestoreSession(bool on)
        {
            Settings.RestoreSession = on;
            SaveSettings();
        }

        public void SetPlaySound(bool on)
        {
            Settings.PlaySound = on;
            SaveSettings();
        }

        public void SetCheckForUpdates(bool on)
        {
            Settings.CheckForUpdates = on;
            SaveSettings();
        }

        /// <summary>Switches one of the <see cref="Questions"/> back on, or off.</summary>
        public void SetAsk(string question, bool ask)
        {
            Settings.SetAsk(question, ask);
            SaveSettings();
        }

        /// <summary>
        /// "Text MMD can read on this PC": 0 for automatic. Names inside the projects are
        /// read differently afterwards, so every project is read again; the fixes and
        /// rules that still apply are kept. Returns false when this PC cannot use that setting.
        /// </summary>
        public bool SetCodePage(int codePage)
        {
            if (codePage < 0 || (codePage > 0 && Settings.UsableEncoding(codePage) == null)) return false;
            if (Settings.CodePage == codePage) return true;

            Settings.CodePage = codePage;
            Settings.RememberRules(Session.Rules);
            SaveSettings();

            SavedSession now = SessionStore.Snapshot(Session);
            NewSession();
            Store.Restore(now, Session);
            Remember();
            return true;
        }

        // ---- Remembering the work in progress ------------------------------------------

        /// <summary>
        /// "Reopen last session", and "bring back what I was doing" after a crash: loads
        /// the same projects again as they are on disk now, and makes the remembered fixes
        /// again where they still apply. Returns how many fixes came back.
        /// </summary>
        public int Reopen(SavedSession saved)
        {
            if (saved == null) return 0;

            NewSession();
            Skipped(saved.OnServers());
            int again = Store.Restore(saved, Session);
            _touched = true;
            if (LooksForCredits) FindCreditsAt(Session.Projects.Select(p => p.FilePath));

            Log.Tell("Fix.Reopened", Session.Projects.Count, again);
            foreach (ProjectFile project in Session.Projects)
                if (!project.CanBeChanged) Log.Say(project.LoadProblem);
            if (Session.WaitingCount > 0)
                Log.Warn("Fix.Reopened.Waiting", null, Session.WaitingCount);

            Remember();
            return again;
        }

        /// <summary>Writes the session down after a change. Nothing is written while nothing has been loaded.</summary>
        private void Remember()
        {
            CompareCredits(); // a new fix or rule may tell where more folders are
            if (Settings.RememberRules(Session.Rules)) SaveSettings(); // now, not only at the end: the PC may be switched off
            if (_touched) Store.Save(Session);
        }

        private static bool IsDiskError(Exception ex)
            => ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException
               || ex is ArgumentException || ex is System.Security.SecurityException;
    }
}
