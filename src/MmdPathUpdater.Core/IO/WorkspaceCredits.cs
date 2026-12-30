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
    /// <summary>The part of <see cref="Workspace"/> about MMD Credit Manager: its .mcmp files and its database.</summary>
    public sealed partial class Workspace
    {
        // ---- MMD Credit Manager's list -------------------------------------------------

        /// <summary>True when it is known where MMD Credit Manager keeps its list.</summary>
        public bool KnowsCreditManager => Settings.CreditManagerFolder.Length > 0;

        /// <summary>Finds MMD Credit Manager by itself, so that those who use it need not set anything up.</summary>
        public bool FindCreditManager()
        {
            if (KnowsCreditManager) return true;
            string folder = EnvironmentProbe.FindCreditManager(_pc, _ops);
            if (folder == null) return false;
            Settings.CreditManagerFolder = folder;
            Log.Tell("Log.CreditsFound", folder);
            SaveSettings();
            return true;
        }

        /// <summary>Sets where MMD Credit Manager is. False when its list is not in that folder, or that is on a server.</summary>
        public bool SetCreditManager(string folder)
        {
            string tidy = PathText.Normalize(folder);
            if (Refused(tidy) || tidy.Length == 0 || !_ops.FileExists(PathText.Join(tidy, CreditPlan.ListName))) return false;
            Settings.CreditManagerFolder = PathText.Display(tidy);
            SaveSettings();
            return true;
        }

        /// <summary>True for those who use MMD Credit Manager. Nobody else needs to see anything of it on the Fix paths tab.</summary>
        public bool UsesCreditManager => KnowsCreditManager || Session.Credits.Files.Count > 0;

        /// <summary>Whether .mcmp files beside the projects are added by themselves.</summary>
        private bool LooksForCredits => UsesCreditManager && Settings.UpdateCreditProjects;

        /// <summary>Adds the .mcmp files beside the projects in the list, and in the folders that were added.</summary>
        public void LookForCredits(CancellationToken cancel = default(CancellationToken), Action<WorkProgress> progress = null)
        {
            if (LooksForCredits) FindCreditsAt(Session.Folders.Concat(Session.Projects.Select(p => p.FilePath)), cancel);
            Remember();
            SearchForNewCredits(cancel, progress);
        }

        private void FindCreditsAt(IEnumerable<string> places, CancellationToken cancel = default(CancellationToken))
        {
            var found = new List<string>();
            ProjectScanner.Scan(_ops, places.ToList(), cancel, null, found);
            TakeCredits(found);
        }

        private void TakeCredits(List<string> found)
        {
            foreach (CreditProject file in Session.Credits.AddFound(found)) Log.Tell("Log.CreditsAdded", PathText.FileName(file.File), file.Items);
        }

        /// <summary>The tick for the database. It has no effect while nobody knows where the database is.</summary>
        public void SetUpdateDatabase(bool on)
        {
            Settings.UpdateDatabase = on;
            SaveSettings();
            CompareCredits();
        }

        /// <summary>How applying fixes changes the database: the choice made in Settings.</summary>
        public CreditMode DatabaseMode => Settings.TidyDatabase ? CreditMode.Tidy : CreditMode.AddOnly;

        public void SetDatabaseMode(CreditMode mode)
        {
            Settings.TidyDatabase = mode == CreditMode.Tidy;
            SaveSettings();
            CompareCredits();
        }

        /// <summary>The tick for the .mcmp files.</summary>
        public void SetUpdateCreditProjects(bool on, CancellationToken cancel = default(CancellationToken), Action<WorkProgress> progress = null)
        {
            Settings.UpdateCreditProjects = on;
            SaveSettings();
            Session.Credits.RefreshChanged(); // nobody looked while it was off
            LookForCredits(cancel, progress);
        }

        /// <summary>
        /// Adds .mcmp files: files, or folders to look through. Whoever adds one wants it updated,
        /// so the tick goes on. Returns how many are new, or -1 when there is no such file there.
        /// </summary>
        public int AddCreditProjects(IEnumerable<string> filesOrFolders, CancellationToken cancel = default(CancellationToken), Action<WorkProgress> progress = null)
        {
            List<CreditProject> added = Session.Credits.Add(WithoutServers(filesOrFolders), cancel);
            if (added == null) return -1;
            foreach (CreditProject file in added) Log.Tell("Log.CreditsAdded", PathText.FileName(file.File), file.Items);
            FindCreditManager(); // to be able to tell when it is open
            _touched = true;
            if (Settings.UpdateCreditProjects)
            {
                Remember();
                if (added.Count > 0) SearchForNewCredits(cancel, progress);
            }
            else SetUpdateCreditProjects(true, cancel, progress); // which does the same

            return added.Count;
        }

        /// <summary>Takes .mcmp files off the list. The files themselves are not touched.</summary>
        public void RemoveCreditProjects(IEnumerable<CreditProject> files)
        {
            List<CreditProject> gone = files.ToList();
            Session.Credits.Remove(gone);
            foreach (CreditProject file in gone) Log.Tell("Log.Removed", PathText.FileName(file.File));
            Remember();
        }

        // ---- The folders in the .mcmp files, shown among the files -----------------------

        /// <summary>The folders of the .mcmp files that moved or cannot be found, unless a file in the list stands for them. Empty while the tick is off.</summary>
        public IReadOnlyList<PathRow> CreditRows { get; private set; } = new PathRow[0];

        /// <summary>Everything in the list of files: what the projects use, and those folders.</summary>
        public IEnumerable<PathRow> Rows => Session.Rows.Concat(CreditRows);

        /// <summary>Finds a row again after the files were read anew. Null when it is no longer there.</summary>
        public PathRow RowById(string id) => Session.RowById(id) ?? CreditRows.FirstOrDefault(r => r.Id == id);

        private int Count(RowStatus status) => Rows.Count(r => r.Status == status);

        /// <summary>Compares the .mcmp files again, without the database.</summary>
        private void ShowCredits()
        {
            if (Settings.UpdateCreditProjects) Compare(Session.Credits);
            CreditRows = Settings.UpdateCreditProjects ? Session.Credits.Choices.Rows(Session.Credits.Files, Session.Rows, Session.Rules) : new List<PathRow>();
        }

        /// <summary>
        /// A folder's new place. It also becomes a folder rule, so whatever was moved along with it
        /// is found too, in every file and in the projects.
        /// </summary>
        private void Choose(string old, string place, FixedBy by)
        {
            Session.Credits.Choices.Choose(old, place, by);
            Session.Credits.Facts.Forget(place); // someone has just seen it, whatever was known before
            Session.Teach(MappingRule.LearnFolder(old, place, by == FixedBy.You ? RuleSource.You : RuleSource.Search), by);
        }

        private Problem LocateFolder(PathRow row, string picked)
        {
            string old = row.OriginalPath, now = PathText.Normalize(picked);
            if (!NetworkPlaces.MayLookAt(now)) return Problem.Error(ProblemCode.NetworkPlace, now);
            if (!PathText.IsFull(now) || !_ops.FolderExists(PathText.Display(now))) return Problem.Error(ProblemCode.NewFileMissing, now);

            // The folder it was put into is just as good an answer.
            if (!string.Equals(PathText.FileName(old), PathText.FileName(now), StringComparison.OrdinalIgnoreCase))
            {
                string inside = PathText.Join(now, PathText.FileName(old));
                if (_ops.FolderExists(PathText.Display(inside))) now = inside;
            }

            if (PathText.Same(old, now)) return null;
            int rulesBefore = Session.Rules.Count;
            if (!PathText.Same(now, row.NewPath)) Session.LetGoOfRule(row); // the last pick was a slip, and so was the rule from it
            Choose(old, now, FixedBy.You);
            LastPickFolder = PathText.Display(PathText.Folder(now));
            Log.Tell("Log.Located", PathText.FileName(old));
            SayNewRules(rulesBefore);
            Remember();
            return null;
        }

        private List<string> MissingFolders()
            => Settings.UpdateCreditProjects
                ? Session.Credits.Files.SelectMany(f => f.NotFound.Concat(f.NotChecked)).Distinct(StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();

        /// <summary>
        /// Uses what a search found for the folders. Each one found teaches a rule, which may settle
        /// others; but not a folder chosen by hand, which only follows the user's own rules (see
        /// MovedFolders): that one is given its place itself. A search nobody asked for leaves a
        /// folder chosen by hand alone: its drive may only be unplugged. One of MMD's standard folders
        /// is only offered, see MovedFolders.IsStandard. The files are not compared again here, as
        /// there can be hundreds of folders.
        /// </summary>
        private void UseFoundFolders(bool asked, CancellationToken cancel)
        {
            CreditProjects credits = Session.Credits;
            ShowCredits(); // files found just now may have settled some
            int known = Session.Rules.Count;
            foreach (string old in MissingFolders())
            {
                cancel.ThrowIfCancellationRequested();
                bool byHand = credits.Choices.ChosenBy(old) == FixedBy.You;
                if (!asked && byHand) continue;
                if (!byHand && Session.Rules.Skip(known).Select(r => r.On ? r.ApplyToFolder(old) : null)
                        .Any(p => p != null && MovedFolders.IsUsable(credits.Facts, credits.Choices, old, p))) continue;

                IndexResult found = Session.FindFolder(old);
                if (found.Kind == FindKind.NotFound) continue;
                if (found.Kind == FindKind.Match && !MovedFolders.IsStandard(old) && !credits.Choices.IsRefused(old, found.Best)) Choose(old, found.Best, FixedBy.Search);
                else credits.Choices.Offer(old, found.Candidates.Select(PathText.Display).ToList()); // the user picks
            }
        }

        /// <summary>The asset folders are searched without being asked when .mcmp files with missing folders were added, as for projects.</summary>
        private void SearchForNewCredits(CancellationToken cancel, Action<WorkProgress> progress)
        {
            if (Settings.AssetFolders.Count > 0 && CreditRows.Any(r => r.Status != RowStatus.NeedsChoice && IsSought(r)) && !cancel.IsCancellationRequested)
                Search(Settings.AssetFolders, cancel, progress, asked: false);
        }

        /// <summary>
        /// True when MMD Credit Manager is open although applying fixes would change a file of its:
        /// it could then write its own version over that.
        /// </summary>
        public bool CreditManagerInTheWay
            => (UpdatesDatabase || CreditProjectsToUpdate.Any()) && KnowsCreditManager
               && IsCreditManagerRunning;

        private bool IsCreditManagerRunning => EnvironmentProbe.IsCreditManagerRunning(_pc, _ops, Settings.CreditManagerFolder);

        /// <summary>The same for "Finish updating": files of MMD Credit Manager belong to that update, or follow it.</summary>
        /// <param name="notes">Null when only those files are left, see <see cref="HasListsToFinish"/>.</param>
        public bool CreditManagerInTheWayOf(ApplyJournal notes)
        {
            if (!KnowsCreditManager) return false;
            bool projects = notes == null ? _finishing != null && _finishing.Files.Count > 0 : LastSession?.Credits != null && LastSession.Credits.Count > 0;
            bool changes = UpdatesDatabase || (Settings.UpdateCreditProjects && projects)
                           || (notes != null && notes.Entries.Any(e => CreditProject.Is(e.File) || PathText.Same(PathText.FileName(e.File), CreditPlan.ListName)));
            return changes && IsCreditManagerRunning;
        }

        /// <summary>Files known to have moved: fixes chosen but not saved yet, and those saved in this run.</summary>
        private List<KeyValuePair<string, string>> KnownMoves()
            => Session.Rows.Where(r => r.Status == RowStatus.Fixed).Select(r => new KeyValuePair<string, string>(r.OriginalPath, r.NewPath))
                      .Concat(SavedMoves()).GroupBy(m => PathText.Key(m.Key) + "|" + PathText.Key(m.Value)).Select(g => g.First()).ToList();

        private IEnumerable<KeyValuePair<string, string>> SavedMoves() => _moved.Select(m => new KeyValuePair<string, string>(m.Old, m.New));

        private void CompareCredits()
        {
            ShowCredits();
            if (UpdatesDatabase && (_database == null || !_database.IsCurrent(_ops, Settings.CreditManagerFolder)))
                _database = CreditListFile.Read(_ops, Settings.CreditManagerFolder);
            CreditPlan plan = UpdatesDatabase ? PlanCredits(_database, KnownMoves(), Session.Credits, Session.Credits.Facts) : null;
            _databasePlanned = new HashSet<string>(plan == null ? new string[0] : plan.MovesFor(DatabaseMode).Select(m => m.Key));
            DatabaseChanges = plan == null ? 0 : plan.MovesFor(DatabaseMode).Count;
        }

        /// <summary>Moves from before this run. Reads backups the first time, so it is only asked for when a folder cannot be found.</summary>
        private List<KeyValuePair<string, string>> EarlierMoves()
            => _earlier.Of(Session.Projects, Session.Credits.Files.Select(f => PathText.Folder(f.File)), Session.Encoding);

        private void Compare(CreditProjects list)
        {
            Lazy<string> own = ManagersMmdFolder();
            list.Compare(() => StartsOfRelative(own.Value), KnownMoves(), RulesFor(list), EarlierMoves, () => own.Value ?? MmdFolderSetHere);
        }

        /// <summary>
        /// The MMD folder set in MMD Credit Manager. Null when it, or that program, is not known, and
        /// when MMD is not in it: people also choose the folder of a project there. One on a server
        /// cannot be looked at, so it is taken as it is.
        /// </summary>
        private Lazy<string> ManagersMmdFolder() => new Lazy<string>(() =>
        {
            string set = KnowsCreditManager ? CreditPlan.MmdFolderIn(_ops, Settings.CreditManagerFolder) : null;
            return set == null || !NetworkPlaces.MayLookAt(set) || _ops.FileExists(PathText.Join(set, EnvironmentProbe.MmdProgram)) ? set : null;
        });

        private string MmdFolderSetHere => Settings.MmdFolders.Select(PathText.Normalize).FirstOrDefault();

        /// <summary>
        /// Where relative locations in the lists of MMD Credit Manager may start: the MMD folder set there,
        /// then those set here. One on a server is never opened, but the user may well have given
        /// it a drive letter for this program, so then only those set here are used. Without one the
        /// server stays, and the items on it cannot be told.
        /// </summary>
        /// <param name="own">What is set in MMD Credit Manager, see <see cref="ManagersMmdFolder"/>.</param>
        private IReadOnlyList<string> StartsOfRelative(string own)
        {
            List<string> starts = Settings.MmdFolders.Select(PathText.Normalize).ToList();
            if (own != null && (starts.Count == 0 || NetworkPlaces.MayLookAt(own))) starts.Insert(0, own);
            return starts;
        }

        /// <summary>The folder rules in use. For an interrupted update, those that were in use then.</summary>
        private List<MappingRule> RulesFor(CreditProjects list)
        {
            IEnumerable<MappingRule> then = list == _finishing && LastSession != null
                ? LastSession.Rules.Select(r => r.ToRule()).Where(r => r != null && NetworkPlaces.MayLookAt(r.NewFolder)) : new MappingRule[0];
            return Session.Rules.Concat(then).ToList();
        }

        /// <summary>
        /// What would change in the database, going by the fixes saved in this run and the folder
        /// rules. Changes nothing.
        /// </summary>
        public CreditPlan PlanCredits()
        {
            CreditPlan plan = PlanCredits(SavedMoves().Distinct(), Session.Credits);
            plan.ManagerRunning = IsCreditManagerRunning;
            return plan;
        }

        /// <summary>The same with the disk looked at anew, as is right before something is saved or shown in full.</summary>
        /// <param name="list">Whose folder rules, and new places chosen or thrown out by the user, count.</param>
        private CreditPlan PlanCredits(IEnumerable<KeyValuePair<string, string>> moved, CreditProjects list)
            => PlanCredits(CreditListFile.Read(_ops, Settings.CreditManagerFolder), moved, list, new FolderFacts(_ops));

        private CreditPlan PlanCredits(CreditListFile file, IEnumerable<KeyValuePair<string, string>> moved, CreditProjects list, FolderFacts facts)
        {
            // Written the short way only under its own MMD folder: nobody knows whether another one is the same place.
            Lazy<string> own = ManagersMmdFolder();
            return CreditPlan.Make(file, new MovedFolders(() => StartsOfRelative(own.Value), moved, RulesFor(list), EarlierMoves, facts, list.Choices, () => own.Value));
        }

        /// <summary>Brings the list up to date, as the user chose. "Undo last update" puts it back too.</summary>
        public ApplyItem UpdateCredits(CreditPlan plan, CreditMode mode)
        {
            bool join = true;
            ApplyItem item = UpdateCredits(plan, mode, ref join);
            if (item.Outcome == ApplyOutcome.Updated)
            {
                _databaseAgain = false; // nothing left for "Try again"
                _databaseLost.Clear();
            }

            CompareCredits();
            return item;
        }

        private ApplyItem UpdateCredits(CreditPlan plan, CreditMode mode, ref bool join)
        {
            ApplyItem item = SaveCredits(last => Writer.SaveCredits(plan, mode, last), ref join);
            if (item.Outcome == ApplyOutcome.Updated) Log.Tell("Log.CreditsSaved", plan.ToAdd, mode == CreditMode.Tidy ? plan.ToRemove : 0);
            return item;
        }

        /// <param name="save">Saves one list; told whether it belongs to the last update.</param>
        /// <param name="join">Whether it should. True afterwards if it was saved: the next one belongs to the same update.</param>
        private ApplyItem SaveCredits(Func<bool, ApplyItem> save, ref bool join)
        {
            ApplyJournal last = LastUpdate();
            _saving = true;
            ApplyItem item = save(join && last != null && last.Started == _updateOfThisRun);
            _saving = false;

            if (item.Outcome == ApplyOutcome.Updated)
            {
                join = true;
                _updateOfThisRun = LastUpdate()?.Started;
                Log.Tell("Log.BackupMade", item.FileName, Path.GetDirectoryName(item.BackupPath));
            }

            SayKept(item);
            foreach (Problem problem in item.Problems) Log.Say(problem);
            return item;
        }

        // ---- Saving ---------------------------------------------------------------------

        private void NothingToTryAgain()
        {
            _creditsAgain.Clear();
            _databaseAgain = false;
            _databaseLost.Clear();
        }

        /// <summary>
        /// The second half of Apply: the .mcmp files, then the database. They join the update of
        /// the projects they follow. Without one they are an update of their own, unless this is
        /// "Try again" for that update.
        /// </summary>
        private void ApplyCredits(ApplyReport report, CreditProjects list, Action<WorkProgress> progress)
        {
            bool databaseAgain = _databaseAgain;
            bool join = report.ProjectsSaved || databaseAgain || _creditsAgain.Count > 0;
            _databaseAgain = false;

            if (Settings.UpdateCreditProjects && list.Files.Count > 0)
            {
                // Which files, and what in them, as the list and the preview showed it.
                var planned = new List<KeyValuePair<CreditProject, HashSet<string>>>();
                foreach (CreditProject file in list.Files)
                {
                    HashSet<string> changes = file.Planned();
                    if (_creditsAgain.TryGetValue(PathText.Key(file.File), out HashSet<string> again)) changes.UnionWith(again);

                    // The files of an interrupted update are not on the screen, so whatever is left out is told here.
                    else if (changes.Count == 0 && !(list == _finishing && file.NotFound.Count + file.NotChecked.Count > 0)) continue;
                    planned.Add(new KeyValuePair<CreditProject, HashSet<string>>(file, changes));
                }

                _creditsAgain.Clear();

                list.ReadAgain(); // MMD Credit Manager may have saved them since they were looked at
                Compare(list);
                foreach (KeyValuePair<CreditProject, HashSet<string>> each in planned)
                {
                    CreditProject file = each.Key;
                    HashSet<string> lost = file.Lost(each.Value);
                    var done = new CreditResult { File = file.File, State = file.State, Lost = CreditMove.Folders(lost) };
                    if (list == _finishing) // otherwise the list on the screen shows these
                    {
                        done.NotFound = CreditMove.Others(file.NotFound, lost);
                        done.NotChecked = CreditMove.Others(file.NotChecked, lost);
                    }

                    report.Credits.Add(done);
                    if (file.State != CreditState.Ready)
                    {
                        Log.Warn(file.State == CreditState.NoList ? "Credits.Status.Gone" : "Credits.CannotRead", file.File);
                    }
                    else
                    {
                        file.KeepOnly(each.Value);
                        if (lost.Count > 0) Log.Warn("Result.Credits.Lost", file.File, done.Lost);
                        if (file.Moves.Count > 0)
                        {
                            progress?.Invoke(new WorkProgress(Strings.Get("Progress.Saving", PathText.FileName(file.File))));
                            done.Changed = file.Moves.Count;
                            done.Item = SaveCredits(last => Writer.SaveCredits(file, last), ref join);
                            if (done.Updated) Log.Tell("Log.Saved", done.Item.FileName, done.Changed);
                        }
                    }

                    if (done.Unfinished) _creditsAgain[PathText.Key(file.File)] = done.Updated ? lost : each.Value;
                }

                list.ReadAgain();
            }

            if (UpdatesDatabase)
            {
                CreditPlan plan = PlanCredits(KnownMoves(), list);
                CreditMode mode = DatabaseMode;
                IEnumerable<string> planned = list == _finishing ? _databaseLost : _databasePlanned.Union(_databaseLost);
                HashSet<string> lost = plan.State == CreditState.Ready ? CreditMove.Lost(planned, plan.MovesFor(mode), plan.Gone.Concat(plan.NotChecked)) : _databaseLost;
                var done = new CreditResult
                {
                    File = plan.File, IsDatabase = true, State = plan.State, Lost = CreditMove.Folders(lost),
                    NotFound = CreditMove.Others(plan.Gone, lost), NotChecked = CreditMove.Others(plan.NotChecked, lost)
                };
                if (plan.State == CreditState.Ready && lost.Count > 0) Log.Warn("Result.Credits.Lost", plan.File, done.Lost);
                if (plan.State != CreditState.Ready)
                {
                    Log.Warn(plan.State == CreditState.NoList ? "Credits.NoList" : "Credits.CannotRead", null);
                    report.Credits.Add(done);
                }
                else if (plan.MovesFor(mode).Count > 0)
                {
                    progress?.Invoke(new WorkProgress(Strings.Get("Progress.Saving", CreditPlan.ListName)));
                    done.Changed = plan.ToAdd;
                    done.Removed = mode == CreditMode.Tidy ? plan.ToRemove : 0;
                    done.Item = UpdateCredits(plan, mode, ref join);
                    report.Credits.Add(done);
                }
                else
                {
                    report.Credits.Add(done); // so that whoever ticked it sees that it was looked at
                }

                _databaseAgain = done.Unfinished;
                _databaseLost = lost;
            }
        }
    }
}
