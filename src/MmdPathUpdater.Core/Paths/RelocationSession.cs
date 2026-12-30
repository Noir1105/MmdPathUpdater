using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.Paths
{
    public enum RowStatus
    {
        /// <summary>MMD will find the file. Nothing to do.</summary>
        Ok,

        /// <summary>MMD will not find the file.</summary>
        Missing,

        /// <summary>A new location has been chosen.</summary>
        Fixed,

        /// <summary>Several files fit equally well; the user has to pick one.</summary>
        NeedsChoice,

        /// <summary>Cannot tell without knowing where MMD is installed.</summary>
        Unknown,

        /// <summary>The chosen new location cannot be used. See <see cref="PathRow.Problem"/>.</summary>
        Problem,

        /// <summary>Sound, video or picture that is switched off in the project.</summary>
        Ignored
    }

    public enum FixedBy
    {
        None,
        You,
        Rule,
        Search
    }

    /// <summary>
    /// One file that the loaded projects refer to. The same file is usually mentioned
    /// in many places (a .pmm and its .emm, several tabs, several projects); they all
    /// share one row, so one fix updates every place.
    /// </summary>
    public sealed class PathRow
    {
        private static readonly string[] NoCandidates = new string[0];

        internal PathRow(string id, string originalPath, PathKind kind, bool garbled)
        {
            Id = id;
            OriginalPath = originalPath;
            Kind = kind;
            Garbled = garbled;
            Candidates = NoCandidates;
        }

        /// <summary>Tells this row from every other. Stays the same when the projects are read again.</summary>
        public string Id { get; }

        /// <summary>The location as stored in the projects. This is where MMD looks.</summary>
        public string OriginalPath { get; }

        /// <summary>
        /// True when the stored name cannot be read with this PC's text setting, so that
        /// <see cref="OriginalPath"/> has stand-in characters in it. Two different files can
        /// then look the same, so no rule is learned from such a row or tried on it.
        /// </summary>
        public bool Garbled { get; }

        public PathKind Kind { get; }

        public RowStatus Status { get; internal set; }

        /// <summary>True when it was not looked for, because it is on a server (see <see cref="NetworkPlaces"/>). The status is then Unknown.</summary>
        public bool OnServer { get; internal set; }

        /// <summary>Where the file is now. Null until fixed.</summary>
        public string NewPath { get; internal set; }

        public FixedBy FixedBy { get; internal set; }

        /// <summary>Possible files, best first, when the user has to choose.</summary>
        public IReadOnlyList<string> Candidates { get; internal set; }

        /// <summary>Why the new location cannot be used; or, on a fixed row, a warning about it.</summary>
        public Problem Problem { get; internal set; }

        /// <summary>Every slot, in every loaded project, that holds this location.</summary>
        public List<PathField> Fields { get; } = new List<PathField>();

        public int UsedCount => IsFolder ? Items : Fields.Count;

        /// <summary>True for the folder of an item in a .mcmp file. All others are files that projects use.</summary>
        public bool IsFolder => Kind == PathKind.Folder;

        /// <summary>For a folder: how many items have it.</summary>
        internal int Items;

        /// <summary>True if the file could not be found when the projects were loaded.</summary>
        public bool WasMissing { get; internal set; }

        public bool UsedByProjectFile => Fields.Any(f => f.Owner.Type == ProjectType.Pmm);

        public bool UsedByEffectFile => Fields.Any(f => f.Owner.Type == ProjectType.Emm);

        /// <summary>True while this row still needs the user's attention.</summary>
        public bool NeedsAttention
            => Status == RowStatus.Missing || Status == RowStatus.NeedsChoice
               || Status == RowStatus.Unknown || Status == RowStatus.Problem;

        internal void ClearCandidates() => Candidates = NoCandidates;
    }

    /// <summary>The numbers shown for one project.</summary>
    public sealed class ProjectTally
    {
        internal PathRow Last;

        /// <summary>How many different files it uses.</summary>
        public int Used { get; internal set; }

        /// <summary>How many of them still need attention.</summary>
        public int Missing { get; internal set; }

        /// <summary>How many of them have a new location chosen.</summary>
        public int Fixed { get; internal set; }
    }

    /// <summary>
    /// The brain of the program: holds the loaded projects, the table of unique files
    /// they use, and the folder rules; and decides how each missing file gets fixed.
    /// It never writes to a project file;
    /// saving is done by SafeWriter from the list this class hands over.
    /// </summary>
    public sealed class RelocationSession
    {
        /// <summary>Longest location Windows programs of MMD's kind can open (when not limited further by the .pmm slot).</summary>
        private const int MaxWindowsPathBytes = 259;

        private readonly IFileOps _ops;
        private readonly FileIndex _index;
        private readonly List<ProjectFile> _projects = new List<ProjectFile>();
        private readonly List<string> _folders = new List<string>();
        private readonly List<string> _leftOut = new List<string>();
        private readonly List<PathRow> _rows = new List<PathRow>();
        private readonly List<MappingRule> _rules = new List<MappingRule>();
        private readonly Encoding _strict; // refuses bytes that are not text, instead of putting "?" in their place
        private Dictionary<string, PathRow> _rowsByKey = new Dictionary<string, PathRow>(StringComparer.Ordinal);

        // By row Id. Fixes remembered from before that could not be made again yet, and the new
        // locations the user threw out with "Clear fix", which must not come back by themselves.
        private readonly Dictionary<string, SavedFix> _waiting = new Dictionary<string, SavedFix>(StringComparer.Ordinal);
        private readonly HashSet<MappingRule> _letGo = new HashSet<MappingRule>(); // rules not kept because the fix they came from was taken back
        private readonly Dictionary<string, List<string>> _rejected = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        public RelocationSession(IFileOps ops, Encoding encoding, IEnumerable<string> mmdFolders = null)
        {
            _ops = ops;
            Encoding = encoding;
            _strict = Encoding.GetEncoding(encoding.CodePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
            Resolver = new MmdPathResolver(ops, mmdFolders);
            _index = new FileIndex(ops);
            Credits = new CreditProjects(ops);
        }

        /// <summary>The .mcmp files of MMD Credit Manager that go with the projects.</summary>
        public CreditProjects Credits { get; }

        /// <summary>How MMD reads text on this PC.</summary>
        public Encoding Encoding { get; }

        public MmdPathResolver Resolver { get; }

        public IReadOnlyList<ProjectFile> Projects => _projects;

        /// <summary>One row per unique file, in the order first met.</summary>
        public IReadOnlyList<PathRow> Rows => _rows;

        public IReadOnlyList<MappingRule> Rules => _rules;

        // ---- Projects ------------------------------------------------------------------

        /// <summary>
        /// Loads a project and adds what it uses to the table. Loading the same file twice
        /// returns the one already loaded. Returns null for a file that is not a project, or on a server.
        /// </summary>
        public ProjectFile AddProject(string path)
        {
            if (!NetworkPlaces.MayLookAt(path)) return null;
            ProjectFile existing = _projects.Find(p => PathText.Same(p.FilePath, path));
            if (existing != null) return existing;

            ProjectFile file = ProjectFile.Load(path, Encoding, _ops);
            if (file == null) return null;

            _projects.Add(file);
            _leftOut.RemoveAll(f => PathText.Same(f, path));
            RebuildRows();
            return file;
        }

        /// <summary>
        /// Loads several projects and looks at the disk once at the end, which is much
        /// quicker for a folder full of projects than adding them one at a time.
        /// Files already loaded, files that are not projects, and files on a server are skipped.
        /// Returns the projects that were added (including those that could not be read).
        /// </summary>
        /// <param name="progress">Called before each file with: how many are done, how many in all, the file.</param>
        public List<ProjectFile> AddProjects(IEnumerable<string> paths, CancellationToken cancel = default(CancellationToken),
                                             Action<int, int, string> progress = null)
        {
            List<string> list = (paths ?? new string[0]).Where(p => !string.IsNullOrWhiteSpace(p) && NetworkPlaces.MayLookAt(p)).ToList();
            var added = new List<ProjectFile>();

            for (int i = 0; i < list.Count; i++)
            {
                if (cancel.IsCancellationRequested) break;
                progress?.Invoke(i, list.Count, list[i]);
                if (_projects.Exists(p => PathText.Same(p.FilePath, list[i]))) continue;

                ProjectFile file = ProjectFile.Load(list[i], Encoding, _ops);
                if (file == null) continue;
                _projects.Add(file);
                added.Add(file);
            }

            if (added.Count > 0)
            {
                var back = new HashSet<string>(added.Select(p => PathText.Key(p.FilePath)));
                _leftOut.RemoveAll(f => back.Contains(PathText.Key(f)));
                RebuildRows();
            }

            return added;
        }

        public void RemoveProject(ProjectFile project) => RemoveProjects(new[] { project });

        public void RemoveProjects(IEnumerable<ProjectFile> projects)
        {
            var gone = new HashSet<ProjectFile>(projects);
            if (_projects.RemoveAll(gone.Contains) == 0) return;
            LeaveOut(gone.Select(p => p.FilePath));
            RebuildRows();
        }

        // ---- Where new projects may turn up ----------------------------------------------

        /// <summary>
        /// The folders the user added, so that Reload can find projects made in them since.
        /// A folder is remembered for as long as a project in it is in the list.
        /// </summary>
        public IReadOnlyList<string> Folders => _folders;

        /// <summary>Projects the user took off the list although their folder is still in use: Reload leaves them out.</summary>
        public IReadOnlyList<string> LeftOut => _leftOut;

        public void RememberFolders(IEnumerable<string> folders)
        {
            foreach (string folder in folders ?? new string[0])
                if (!string.IsNullOrWhiteSpace(folder) && NetworkPlaces.MayLookAt(folder) && !_folders.Exists(f => PathText.Same(f, folder))) _folders.Add(folder);
            ForgetPlaces();
        }

        public void LeaveOut(IEnumerable<string> files)
        {
            foreach (string file in files ?? new string[0])
                if (!string.IsNullOrWhiteSpace(file) && !_leftOut.Exists(f => PathText.Same(f, file))) _leftOut.Add(file);
            ForgetPlaces();
        }

        /// <summary>Drops what no longer matters: folders without a project in the list, and files Reload would not meet anyway.</summary>
        private void ForgetPlaces()
        {
            _folders.RemoveAll(folder => !_projects.Exists(p => PathText.IsInside(p.FilePath, folder)));
            _leftOut.RemoveAll(file => !_folders.Exists(folder => PathText.IsInside(file, folder))
                                       && !_projects.Exists(p => PathText.Same(System.IO.Path.ChangeExtension(p.FilePath, null),
                                                                               System.IO.Path.ChangeExtension(file, null))));
        }

        /// <summary>
        /// The loaded projects whose file on disk is no longer what was loaded: saved by
        /// MMD in the meantime, deleted, or (for one that could not be read) readable now.
        /// Looks at each file's size and time first, and reads a file only if those changed.
        /// </summary>
        public List<ProjectFile> ChangedOnDisk()
        {
            var changed = new List<ProjectFile>();
            foreach (ProjectFile project in _projects)
            {
                string stamp = _ops.Stamp(project.FilePath);
                if (stamp == project.Stamp && (stamp != null || project.Fingerprint == null)) continue; // not written since

                string now = FingerprintOnDisk(project.FilePath, out bool blocked, out bool tooLarge);
                if (blocked) continue; // cannot be told right now: what was loaded stays, and it is looked at again next time
                bool same = tooLarge
                    ? project.LoadProblem?.Code == ProblemCode.Unreadable && project.Fingerprint == null // which is what the list says already
                    : now == project.Fingerprint;
                if (!same) changed.Add(project);
                else if (now != null || tooLarge) project.Stamp = stamp; // written again, but nothing new to show
            }

            return changed;
        }

        /// <summary>
        /// Reads again every project that changed on disk (see <see cref="ChangedOnDisk"/>),
        /// keeping the chosen fixes that still apply. Returns the projects as read again.
        /// </summary>
        public List<ProjectFile> RefreshChanged()
        {
            var fresh = new List<ProjectFile>();
            foreach (ProjectFile old in ChangedOnDisk())
            {
                ProjectFile again = ProjectFile.Load(old.FilePath, Encoding, _ops);
                if (again == null || OnlyBlocked(old, again)) continue;
                _projects[_projects.IndexOf(old)] = again;
                fresh.Add(again);
            }

            if (fresh.Count > 0) RebuildRows();
            return fresh;
        }

        /// <summary>
        /// True when a project that was read before is only held by another program at the
        /// moment. It is then kept as it was, with the fixes chosen for it.
        /// </summary>
        private static bool OnlyBlocked(ProjectFile old, ProjectFile again)
            => old.CanBeChanged && again.LoadProblem != null
               && (again.LoadProblem.Code == ProblemCode.FileInUse || again.LoadProblem.Code == ProblemCode.NotAllowed);

        /// <summary>
        /// Null when the file is not there, cannot be read right now (<paramref name="blocked"/>), or
        /// is more than this program or this PC has room for (<paramref name="tooLarge"/>).
        /// </summary>
        private string FingerprintOnDisk(string path, out bool blocked, out bool tooLarge)
        {
            blocked = false;
            tooLarge = false;
            try
            {
                tooLarge = ProjectFile.TooLarge(_ops, path);
                if (tooLarge) return null;
                return _ops.FileExists(path) ? ProjectFile.FingerprintOf(_ops.ReadAllBytes(path)) : null;
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException
                                       || ex is ArgumentException || ex is NotSupportedException
                                       || ex is System.Security.SecurityException)
            {
                blocked = _ops.FileExists(path);
                return null;
            }
            catch (OutOfMemoryException)
            {
                tooLarge = true;
                return null;
            }
        }

        /// <summary>
        /// Reads every project from disk again, e.g. after saving. Fixes whose old location is gone
        /// are dropped. Returns the projects whose contents are not what they were.
        /// </summary>
        public List<ProjectFile> ReloadAll()
        {
            var changed = new List<ProjectFile>();
            for (int i = 0; i < _projects.Count; i++)
            {
                ProjectFile again = ProjectFile.Load(_projects[i].FilePath, Encoding, _ops);
                if (again == null || OnlyBlocked(_projects[i], again)) continue;
                if (again.Fingerprint != _projects[i].Fingerprint) changed.Add(again);
                _projects[i] = again;
            }

            RebuildRows();
            return changed;
        }

        public void SetMmdFolders(IEnumerable<string> folders)
        {
            Resolver.SetMmdFolders(folders);
            CheckAll();
        }

        private void RebuildRows()
        {
            Dictionary<string, PathRow> previous = _rowsByKey;
            foreach (PathRow row in previous.Values) row.Fields.Clear();

            _rowsByKey = new Dictionary<string, PathRow>(StringComparer.Ordinal);
            _rows.Clear();
            var fresh = new List<PathRow>();

            foreach (ProjectFile project in _projects)
            {
                foreach (PathField field in project.Fields)
                {
                    string key = IdOf(field, out bool garbled);
                    if (!_rowsByKey.TryGetValue(key, out PathRow row))
                    {
                        if (!previous.TryGetValue(key, out row))
                        {
                            row = new PathRow(key, field.Text, field.Kind, garbled);
                            fresh.Add(row);
                        }

                        _rowsByKey[key] = row;
                        _rows.Add(row);
                    }

                    row.Fields.Add(field);
                }
            }

            foreach (PathRow row in _rows) Check(row);
            foreach (PathRow row in fresh) row.WasMissing = row.Status == RowStatus.Missing || row.Status == RowStatus.Unknown;
            MakeWaitingFixes(); // before the rules: what the user chose counts for more
            ApplyRules();
        }

        /// <summary>
        /// Slots with the same Id hold the same location. Where the stored bytes are not text
        /// in this PC's setting, different names turn into the same stand-in characters; the
        /// bytes themselves then tell them apart.
        /// </summary>
        private string IdOf(PathField field, out bool garbled)
        {
            garbled = false;
            if (field.RawBytes != null)
            {
                try { _strict.GetCharCount(field.RawBytes); }
                catch (DecoderFallbackException) { garbled = true; }
            }

            string key = PathText.Key(field.Text);
            return garbled ? key + "|" + BitConverter.ToString(field.RawBytes) : key; // "|" cannot be in a location
        }

        // ---- Fixes remembered from before ------------------------------------------------

        /// <summary>
        /// Hands over what was remembered of an earlier session, before its projects are added.
        /// Each fix is made as soon as its project is loaded and its file is there; until then
        /// it waits (the drive may not be connected) and is remembered again with the session.
        /// </summary>
        internal void Expect(IEnumerable<SavedFix> fixes, IEnumerable<SavedFix> cleared)
        {
            foreach (SavedFix fix in fixes)
                if (!string.IsNullOrWhiteSpace(fix.NewPath) && NetworkPlaces.MayLookAt(fix.NewPath)) _waiting[IdOf(fix)] = fix;
            foreach (SavedFix fix in cleared)
                if (!string.IsNullOrWhiteSpace(fix.NewPath)) Reject(IdOf(fix), PathText.Normalize(fix.NewPath));
        }

        private static string IdOf(SavedFix fix) => string.IsNullOrEmpty(fix.Id) ? PathText.Key(fix.OriginalPath) : fix.Id;

        /// <summary>Remembered fixes that still cannot be made because the chosen file is not there right now.</summary>
        internal List<SavedFix> Waiting()
        {
            bool someUnread = _projects.Any(p => !p.CanBeChanged); // its files are not in the table, but may be again
            return _waiting.Where(w => _rowsByKey.TryGetValue(w.Key, out PathRow row) ? row.NeedsAttention : someUnread)
                .Select(w => w.Value).ToList();
        }

        /// <summary>How many remembered fixes could not be made again yet.</summary>
        public int WaitingCount => Waiting().Count;

        /// <summary>The new locations the user threw out with "Clear fix", to be remembered with the session.</summary>
        internal List<SavedFix> Cleared()
            => _rejected.Where(r => _rowsByKey.ContainsKey(r.Key))
                .SelectMany(r => r.Value.Select(place => new SavedFix
                {
                    OriginalPath = _rowsByKey[r.Key].OriginalPath,
                    Id = _rowsByKey[r.Key].Garbled ? r.Key : null,
                    NewPath = place
                })).ToList();

        private void MakeWaitingFixes()
        {
            foreach (KeyValuePair<string, SavedFix> waiting in _waiting.ToList())
            {
                if (!_rowsByKey.TryGetValue(waiting.Key, out PathRow row)) continue;
                if (row.Status != RowStatus.Missing && row.Status != RowStatus.Unknown) continue; // no longer missing
                if (!_ops.FileExists(waiting.Value.NewPath)) continue;

                // Nothing is learned from these, so a rule the user deleted stays deleted.
                Problem problem = Fix(row, waiting.Value.NewPath, HowMade(waiting.Value), learnRule: false);
                if (problem != null && problem.Severity == Severity.Error) Clear(row); // cannot be used any more
                _waiting.Remove(waiting.Key);
            }
        }

        private static FixedBy HowMade(SavedFix fix)
            => Enum.TryParse(fix.By, out FixedBy by) && Enum.IsDefined(typeof(FixedBy), by) && by != FixedBy.None ? by : FixedBy.You;

        /// <summary>True while the user's own choice for this row waits for its file to be there again.</summary>
        private bool WaitsForOwnChoice(PathRow row)
            => _waiting.TryGetValue(row.Id, out SavedFix fix) && HowMade(fix) == FixedBy.You;

        // ---- Locations the user threw out -------------------------------------------------

        private void Reject(string id, string place)
        {
            if (!_rejected.TryGetValue(id, out List<string> places)) _rejected[id] = places = new List<string>();
            if (!places.Exists(p => PathText.Same(p, place))) places.Add(place);
        }

        private bool IsRejected(PathRow row, string place)
            => _rejected.TryGetValue(row.Id, out List<string> places) && places.Exists(p => PathText.Same(p, place));

        /// <summary>
        /// The user asks for a rule by name (types it, changes it, switches it on, or tries all
        /// rules again): it may again propose what was cleared before. Null for every rule.
        /// </summary>
        public void AllowAgain(MappingRule rule)
        {
            Credits.Choices.AllowAgain(_rules.Where(r => r.On && (rule == null || r.SameAs(rule))));
            foreach (PathRow row in _rows)
            {
                if (!_rejected.TryGetValue(row.Id, out List<string> places)) continue;
                foreach (MappingRule each in _rules)
                {
                    if (!each.On || (rule != null && !each.SameAs(rule))) continue;
                    string place = each.Apply(row.OriginalPath);
                    if (place != null) places.RemoveAll(p => PathText.Same(p, place));
                }
            }
        }

        // ---- Checking ------------------------------------------------------------------

        /// <summary>Looks at the disk again for every row.</summary>
        public void CheckAll()
        {
            foreach (PathRow row in _rows) Check(row);
        }

        /// <summary>
        /// True for a row that rules and searches try to find a place for: it is missing, or it is on
        /// a server, where nobody looks, while there may be a copy on this PC.
        /// </summary>
        public bool IsSought(PathRow row)
            => row.Status == RowStatus.Missing || row.Status == RowStatus.NeedsChoice || (row.Status == RowStatus.Unknown && row.OnServer);

        private void Check(PathRow row)
        {
            row.OnServer = false;
            if (row.Status == RowStatus.Fixed)
            {
                if (_ops.FileExists(row.NewPath)) return;
                ResetFix(row); // the chosen file has gone away since
            }

            // The answer can depend on which project's folder is used for relative locations.
            // Take the worst answer, so a row is only "Ok" if it is fine for every project.
            bool anyInUse = false;
            FindResult worst = FindResult.Ignored;
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PathField field in row.Fields)
            {
                if (!field.InUse) continue;
                anyInUse = true;
                bool effect = field.Kind == PathKind.Effect;
                if (!folders.Add((effect ? "effect|" : "") + field.Owner.Folder)) continue;
                FindResult result = Resolver.Check(row.OriginalPath, true, field.Owner.Folder, out _, effect);
                if (Rank(result) > Rank(worst)) worst = result;
            }

            if (!anyInUse)
            {
                row.Status = RowStatus.Ignored;
                return;
            }

            switch (worst)
            {
                case FindResult.Found:
                    row.Status = RowStatus.Ok;
                    row.Problem = null;
                    row.ClearCandidates();
                    break;
                case FindResult.Unknown:
                case FindResult.NotChecked:
                    row.OnServer = worst == FindResult.NotChecked;
                    if (row.Status != RowStatus.NeedsChoice && row.Status != RowStatus.Problem) row.Status = RowStatus.Unknown;
                    break;
                default:
                    if (row.Status != RowStatus.NeedsChoice && row.Status != RowStatus.Problem) row.Status = RowStatus.Missing;
                    break;
            }
        }

        private static int Rank(FindResult result)
        {
            switch (result)
            {
                case FindResult.Missing: return 4;
                case FindResult.NotChecked: return 3;
                case FindResult.Unknown: return 2;
                case FindResult.Found: return 1;
                default: return 0;
            }
        }

        // ---- Fixing --------------------------------------------------------------------

        /// <summary>
        /// Sets where a file is now. On success the row becomes Fixed, a folder rule is
        /// learned from it, and that rule is tried on every other missing file.
        /// Returns null on success, a warning that still allows saving, or an error
        /// (the row then shows as Problem).
        ///
        /// With <paramref name="learnRule"/> false nothing is learned: used when a remembered
        /// session is brought back, so that a rule the user deleted does not come back with it.
        /// </summary>
        public Problem Fix(PathRow row, string newLocation, FixedBy by, bool learnRule = true)
        {
            string target = PathText.Normalize(newLocation);

            // Picking the original location again means "there is nothing to fix".
            if (PathText.Same(target, row.OriginalPath))
            {
                Clear(row);
                return null;
            }

            Problem problem = Validate(row, target);
            if (problem != null && problem.Severity == Severity.Error)
            {
                ResetFix(row);
                row.Status = RowStatus.Problem;
                row.Problem = problem;
                return problem;
            }

            if (!PathText.Same(target, row.NewPath)) LetGoOfRule(row);
            row.Status = RowStatus.Fixed;
            row.OnServer = false;
            row.NewPath = target;
            row.FixedBy = by;
            row.Problem = problem; // null, or a warning
            row.ClearCandidates();
            _waiting.Remove(row.Id);
            if (_rejected.TryGetValue(row.Id, out List<string> thrownOut)) thrownOut.RemoveAll(p => PathText.Same(p, target));

            if (learnRule && by != FixedBy.Rule && !row.Garbled)
            {
                MappingRule rule = MappingRule.Learn(row.OriginalPath, target,
                    by == FixedBy.Search ? RuleSource.Search : RuleSource.You);
                MappingRule known = rule == null ? null : _rules.FirstOrDefault(r => r.SameAs(rule));
                if (known != null && _letGo.Remove(known)) known.Remember = true;
                if (rule != null && known == null)
                {
                    _rules.Add(rule);
                    ApplyRules();
                }
            }

            return problem;
        }

        /// <summary>
        /// Forgets the new location chosen for a row and checks it afresh. Neither a rule nor
        /// a search chooses that same location again, unless the user asks for it.
        /// </summary>
        public void Clear(PathRow row)
        {
            if (row.Status == RowStatus.Fixed && row.NewPath != null) Reject(row.Id, row.NewPath);
            LetGoOfRule(row);
            _waiting.Remove(row.Id);
            ResetFix(row);
            row.Status = RowStatus.Missing;
            Check(row);
        }

        /// <summary>
        /// A location that is taken back may have been a slip, and so may the rule learned from it.
        /// If that rule fixes nothing else, it is not kept for next time. One kept from an earlier run
        /// stays: what it fixed then is no longer in the list.
        /// </summary>
        internal void LetGoOfRule(PathRow row)
        {
            if (row.Status != RowStatus.Fixed || row.FixedBy == FixedBy.Rule || row.NewPath == null) return;
            MappingRule learned = row.IsFolder ? MappingRule.LearnFolder(row.OriginalPath, row.NewPath, RuleSource.You)
                                               : MappingRule.Learn(row.OriginalPath, row.NewPath, RuleSource.You);
            MappingRule rule = _rules.FirstOrDefault(r => r.Remember && !r.FromBefore && r.SameAs(learned)
                                                          && (r.LearnedFrom == RuleSource.You || r.LearnedFrom == RuleSource.Search));
            if (rule == null || Rows.Any(r => r != row && r.Status == RowStatus.Fixed && PathText.Same(rule.Apply(r.OriginalPath), r.NewPath))) return;
            if (Credits.Files.SelectMany(f => f.Moves).Any(m => !PathText.Same(m.OldFolder, row.OriginalPath) && !PathText.IsInside(row.OriginalPath, m.OldFolder)
                                                                && PathText.Same(rule.ApplyToFolder(m.OldFolder), m.NewFolder))) return;
            rule.Remember = false;
            _letGo.Add(rule);
        }

        private static void ResetFix(PathRow row)
        {
            row.NewPath = null;
            row.FixedBy = FixedBy.None;
            row.Problem = null;
            row.ClearCandidates();
            if (row.Status == RowStatus.Fixed || row.Status == RowStatus.Problem || row.Status == RowStatus.NeedsChoice)
                row.Status = RowStatus.Missing;
        }

        /// <summary>Can this location be stored in every project that uses the row?</summary>
        private Problem Validate(PathRow row, string target)
        {
            if (!NetworkPlaces.MayLookAt(target)) return Problem.Error(ProblemCode.NetworkPlace, target);
            if (!PathText.IsFull(target) || !_ops.FileExists(target))
                return Problem.Error(ProblemCode.NewFileMissing, target);

            if (!ProjectFile.TryEncode(Encoding, target, out byte[] encoded, out string bad))
                return Problem.Error(ProblemCode.UnsupportedCharacters, target, null, bad);

            int limit = row.UsedByProjectFile ? ProjectFile.MaxPathBytes : MaxWindowsPathBytes;
            if (encoded.Length > limit)
                return Problem.Error(ProblemCode.PathTooLong, target, encoded.Length + " bytes, limit " + limit);

            if (row.UsedByEffectFile && (target.IndexOf(';') >= 0 || target.IndexOf('#') >= 0))
                return Problem.Warning(ProblemCode.CommentCharacters, target);

            return null;
        }

        // ---- Rules ---------------------------------------------------------------------

        /// <summary>
        /// Adds a rule (typed by the user, or remembered from before) and tries it at once. False when
        /// it is there already, or leads to a server.
        /// </summary>
        public bool AddRule(MappingRule rule)
        {
            if (rule == null || !NetworkPlaces.MayLookAt(rule.NewFolder) || _rules.Any(r => r.SameAs(rule))) return false;
            _rules.Add(rule);
            ApplyRules();
            return true;
        }

        /// <summary>A rule learned from a folder in a .mcmp file.</summary>
        /// <param name="by">When the user showed the folder, a rule that says so is switched on again.</param>
        internal void Teach(MappingRule rule, FixedBy by)
        {
            if (rule == null || AddRule(rule)) return;
            MappingRule known = _rules.FirstOrDefault(r => r.SameAs(rule));
            if (known == null) return;
            if (_letGo.Remove(known)) known.Remember = true;
            if (by != FixedBy.You || known.On) return;
            known.On = true;
            AllowAgain(known);
            AutoFix();
        }

        public void RemoveRule(MappingRule rule) => _rules.Remove(rule);

        /// <summary>
        /// Puts another rule in a rule's place in the list (the user edited it), and
        /// tries the rules again. Files the old rule fixed stay fixed. False when the
        /// rule is not in the list or the new one says what another rule already says.
        /// </summary>
        public bool ReplaceRule(MappingRule rule, MappingRule with)
        {
            int at = _rules.IndexOf(rule);
            if (at < 0 || with == null || !NetworkPlaces.MayLookAt(with.NewFolder)) return false;
            if (_rules.Any(r => !ReferenceEquals(r, rule) && r.SameAs(with))) return false;
            _rules[at] = with;
            ApplyRules();
            return true;
        }

        /// <summary>Tries the known rules, then the phone book if one has been built.</summary>
        public void AutoFix()
        {
            ApplyRules();
            if (!_index.IsEmpty) ApplyIndex();
        }

        /// <summary>Tries every rule on every missing row, until a pass changes nothing.</summary>
        private void ApplyRules()
        {
            bool progress;
            do
            {
                progress = false;
                foreach (PathRow row in _rows)
                {
                    if (!IsSought(row) || row.Garbled || WaitsForOwnChoice(row)) continue;
                    foreach (MappingRule rule in _rules)
                    {
                        if (!rule.On) continue;
                        string hit = rule.Try(row.OriginalPath, f => NetworkPlaces.MayLookAt(f) && _ops.FileExists(f));
                        if (hit == null || IsRejected(row, hit)) continue;
                        Problem problem = Validate(row, hit);
                        if (problem != null && problem.Severity == Severity.Error) continue; // found, but cannot be stored

                        row.Status = RowStatus.Fixed;
                        row.OnServer = false;
                        row.NewPath = hit;
                        row.FixedBy = FixedBy.Rule;
                        row.Problem = problem;
                        row.ClearCandidates();
                        rule.FixedCount++;
                        progress = true;
                        break;
                    }
                }
            }
            while (progress);
        }

        // ---- Searching the asset folders -----------------------------------------------

        /// <summary>
        /// Walks the given folders looking for the missing files by name, then fixes what
        /// it can. Rows where several files fit equally well become NeedsChoice.
        /// </summary>
        /// <param name="asked">
        /// True when the user pressed a search button; false for the search that comes by itself
        /// with new projects, which leaves alone a row whose own choice is only out of reach.
        /// </param>
        /// <param name="wantedFolders">Folders to look for in the same walk. <see cref="FindFolder"/> then tells what was found.</param>
        public void Search(IEnumerable<string> folders, CancellationToken cancel = default(CancellationToken),
                           Action<int> progress = null, bool asked = true, IReadOnlyCollection<string> wantedFolders = null)
        {
            List<string> places = (folders ?? new string[0]).Where(NetworkPlaces.MayLookAt).ToList();
            ApplyRules();
            List<string> wanted = _rows.Where(IsSought).Select(r => r.OriginalPath).ToList();
            if (wanted.Count == 0 && (wantedFolders == null || wantedFolders.Count == 0)) return;

            try
            {
                _index.Build(places, wanted, cancel, progress, wantedFolders);
            }
            catch (OperationCanceledException)
            {
                // A walk that was stopped half-way has not seen every file, so a name that looks
                // unique so far may not be. Nothing from it is used.
                _index.Clear();
                LastSearchSaw = 0;
                throw;
            }

            LastSearchSaw = _index.FilesSeen;
            ApplyIndex(asked);
        }

        /// <summary>Where a folder was found by the searches so far.</summary>
        internal IndexResult FindFolder(string old) => _index.FindFolder(old);

        /// <summary>How many files the searches so far have looked at.</summary>
        public int LastSearchSaw { get; private set; }

        private void ApplyIndex(bool asked = false)
        {
            foreach (PathRow row in _rows.ToList())
            {
                // A fix earlier in this loop may already have fixed this row through a new rule.
                if (!IsSought(row) || (!asked && WaitsForOwnChoice(row))) continue;

                // Something the user threw out before is only offered, never chosen for them.
                IndexResult found = _index.Find(row.OriginalPath);
                if (found.Kind == FindKind.Match && !IsRejected(row, found.Best))
                {
                    Fix(row, found.Best, FixedBy.Search);
                }
                else if (found.Kind != FindKind.NotFound)
                {
                    row.Status = RowStatus.NeedsChoice;
                    row.Candidates = found.Candidates;
                }
            }
        }

        // ---- Handing over to saving ----------------------------------------------------

        /// <summary>For every project with fixes: which slots change, and to what.</summary>
        public Dictionary<ProjectFile, Dictionary<PathField, string>> ChangeList()
        {
            var changes = new Dictionary<ProjectFile, Dictionary<PathField, string>>();
            foreach (PathRow row in _rows)
            {
                if (row.Status != RowStatus.Fixed) continue;
                foreach (PathField field in row.Fields)
                {
                    if (!changes.TryGetValue(field.Owner, out Dictionary<PathField, string> forProject))
                        changes[field.Owner] = forProject = new Dictionary<PathField, string>();
                    forProject[field] = row.NewPath;
                }
            }

            return changes;
        }

        /// <summary>Finds the row for a stored location, or null.</summary>
        public PathRow RowFor(string originalPath) => RowById(PathText.Key(originalPath));

        /// <summary>Finds a row by its <see cref="PathRow.Id"/>, e.g. after the projects were read again. Null when it is gone.</summary>
        public PathRow RowById(string id) => id != null && _rowsByKey.TryGetValue(id, out PathRow row) ? row : null;

        public int Count(RowStatus status) => _rows.Count(r => r.Status == status);

        /// <summary>The numbers of every project, counted in one go: with hundreds of projects, one at a time takes long.</summary>
        public Dictionary<ProjectFile, ProjectTally> Tally()
        {
            Dictionary<ProjectFile, ProjectTally> all = _projects.ToDictionary(p => p, p => new ProjectTally());
            foreach (PathRow row in _rows)
            {
                foreach (PathField field in row.Fields)
                {
                    if (!all.TryGetValue(field.Owner, out ProjectTally tally) || ReferenceEquals(tally.Last, row)) continue;
                    tally.Last = row; // counted once, however often the project mentions it
                    tally.Used++;
                    if (row.NeedsAttention) tally.Missing++;
                    if (row.Status == RowStatus.Fixed) tally.Fixed++;
                }
            }

            return all;
        }

        /// <summary>How many of a project's files still need attention.</summary>
        public int MissingIn(ProjectFile project)
            => _rows.Count(r => r.NeedsAttention && r.Fields.Any(f => ReferenceEquals(f.Owner, project)));

        /// <summary>How many of a project's files have a new location chosen.</summary>
        public int FixedIn(ProjectFile project)
            => _rows.Count(r => r.Status == RowStatus.Fixed && r.Fields.Any(f => ReferenceEquals(f.Owner, project)));

        /// <summary>A note for the end of an update: how many of a project's files are still missing. Null when none are.</summary>
        public Problem StillMissingNote(ProjectFile project)
        {
            int count = MissingIn(project);
            return count == 0 ? null : Problem.Info(ProblemCode.StillMissing, project.FilePath, null, count);
        }

        /// <summary>How many different files a project uses.</summary>
        public int FilesUsedBy(ProjectFile project)
            => _rows.Count(r => r.Fields.Any(f => ReferenceEquals(f.Owner, project)));
    }
}
