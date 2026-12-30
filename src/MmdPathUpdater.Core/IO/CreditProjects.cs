using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>
    /// One project file of MMD Credit Manager (.mcmp): the items of a video, each with its
    /// folder, author and ID. After a move only the folders have to change, in place.
    /// </summary>
    public sealed class CreditProject
    {
        public const string Extension = ".mcmp";

        private CreditDatabase _list;

        internal CreditProject(string file)
        {
            File = file;
        }

        public string File { get; }

        /// <summary>NoList when the file is not there.</summary>
        public CreditState State { get; private set; }

        /// <summary>How many items it lists.</summary>
        public int Items => _list == null ? 0 : _list.Entries.Count;

        /// <summary>The items that get a new folder when fixes are applied.</summary>
        public List<CreditMove> Moves { get; } = new List<CreditMove>();

        /// <summary>Folders that are gone without a known new place. They are left alone.</summary>
        public List<string> NotFound { get; } = new List<string>();

        /// <summary>Folders on a server, without a known copy on this PC. They are left alone.</summary>
        public List<string> NotChecked { get; } = new List<string>();

        /// <summary>True when the program found it beside a project, false when the user added it.</summary>
        public bool Found { get; internal set; }

        internal string Fingerprint { get; private set; }

        internal string Stamp { get; private set; }

        /// <summary>True when Windows did not let it be read just now, which may pass. Its stamp does not show that.</summary>
        internal bool Blocked { get; private set; }

        internal void Load(IFileOps ops)
        {
            _list = null;
            Fingerprint = null;
            Blocked = false;
            Moves.Clear();
            NotFound.Clear();
            NotChecked.Clear();
            Stamp = ops.Stamp(File);
            State = ops.FileExists(File) ? CreditState.CannotRead : CreditState.NoList;
            if (State == CreditState.NoList || ProjectFile.TooLarge(ops, File)) return;

            try
            {
                byte[] bytes = ops.ReadAllBytes(File);
                Fingerprint = ProjectFile.FingerprintOf(bytes);
                _list = CreditDatabase.ReadProject(bytes);
                if (_list != null) State = CreditState.Ready;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
            {
                Blocked = true; // it stays "cannot be read"
            }
            catch (OutOfMemoryException)
            {
                // so does this one, and trying again would not help
            }
        }

        internal void Compare(MovedFolders folders)
        {
            Moves.Clear();
            NotFound.Clear();
            NotChecked.Clear();
            if (_list == null) return;

            foreach (CreditEntry entry in _list.Entries)
            {
                string old = folders.Full(entry.Path);
                if (old == null) continue; // an item without a folder

                string now = folders.Find(old, out FolderState state);
                if (now != null)
                {
                    Moves.Add(new CreditMove
                    {
                        Entry = entry,
                        OldFolder = PathText.Display(old),
                        NewFolder = PathText.Display(now),
                        NewPath = PathText.IsFull(PathText.Normalize(entry.Path)) ? now : folders.Stored(now) // written the way it was
                    });
                }
                else if (state == FolderState.Gone) NotFound.Add(PathText.Display(old));
                else if (state == FolderState.NotChecked) NotChecked.Add(PathText.Display(old));
            }
        }

        /// <summary>What is going to change, in a form that can be compared after the file was read again.</summary>
        internal HashSet<string> Planned() => new HashSet<string>(Moves.Select(m => m.Key));

        /// <summary>What was planned and can no longer be done. To be asked before <see cref="KeepOnly"/>.</summary>
        internal HashSet<string> Lost(HashSet<string> planned)
            => CreditMove.Lost(planned, Moves.Where(m => planned.Contains(m.Key)), // the others are dropped by KeepOnly
                               NotFound.Concat(NotChecked).Concat(Moves.Where(m => !planned.Contains(m.Key)).Select(m => m.OldFolder)));

        /// <summary>Drops changes that the user has not been shown. They are offered the next time.</summary>
        internal void KeepOnly(HashSet<string> planned) => Moves.RemoveAll(m => !planned.Contains(m.Key));

        private Dictionary<CreditEntry, string> Changed() => Moves.ToDictionary(m => m.Entry, m => _list.Copy(m.Entry, m.NewPath));

        internal byte[] Build() => _list.Replace(Changed());

        /// <summary>What is wrong with the new contents; nothing when they are exactly what was planned.</summary>
        internal List<string> Check(byte[] changed)
        {
            List<string> wrong = _list.Check(changed, Changed());
            if (wrong.Count > 0) return wrong;

            // And read the way MMD Credit Manager will: each item says what it should.
            List<CreditEntry> now = CreditDatabase.ReadProject(changed).Entries;
            foreach (CreditMove move in Moves)
            {
                CreditEntry entry = now[_list.Entries.IndexOf(move.Entry)];
                if (entry.Path != move.NewPath || entry.Author != move.Entry.Author || entry.Id != move.Entry.Id)
                    wrong.Add("the item for " + move.NewPath + " does not read back as intended");
            }

            return wrong;
        }

        public static bool Is(string path) => PathText.Extension(path) == Extension;
    }

    /// <summary>
    /// The .mcmp files the user added. They may be anywhere, so the user says where: files,
    /// or folders to look through, as with projects. Looking changes nothing.
    /// </summary>
    public sealed class CreditProjects
    {
        private readonly IFileOps _ops;
        private readonly List<CreditProject> _files = new List<CreditProject>();
        private readonly List<string> _folders = new List<string>();
        private readonly List<string> _leftOut = new List<string>();
        private readonly HashSet<CreditProject> _changed = new HashSet<CreditProject>();

        internal CreditProjects(IFileOps ops)
        {
            _ops = ops;
            Facts = new FolderFacts(ops);
        }

        public IReadOnlyList<CreditProject> Files => _files;

        internal FolderChoices Choices { get; } = new FolderChoices();

        /// <summary>The folders the user added, for Reload.</summary>
        public IReadOnlyList<string> Folders => _folders;

        /// <summary>Files the user took off the list. The program does not add them again by itself.</summary>
        public IReadOnlyList<string> LeftOut => _leftOut;

        /// <summary>The files that applying fixes would change.</summary>
        public IEnumerable<CreditProject> ToUpdate => _files.Where(f => f.Moves.Count > 0);

        /// <summary>Adds files, and every .mcmp file in the folders given. Returns the new ones; null when there is no such file at all.</summary>
        internal List<CreditProject> Add(IEnumerable<string> filesOrFolders, CancellationToken cancel = default(CancellationToken))
        {
            List<string> places = (filesOrFolders ?? new string[0]).Where(p => !string.IsNullOrWhiteSpace(p) && NetworkPlaces.MayLookAt(p)).ToList();
            List<string> found = Scan(places, cancel);
            if (found.Count == 0) return null;

            List<CreditProject> added = Take(found);
            foreach (CreditProject file in _files.Where(f => f.Found && found.Exists(p => PathText.Same(p, f.File)))) file.Found = false; // wanted by the user now
            foreach (string folder in places.Where(p => _ops.FolderExists(p)))
                if (!_folders.Exists(f => PathText.Same(f, folder))) _folders.Add(folder);
            _leftOut.RemoveAll(l => found.Exists(f => PathText.Same(f, l)));
            return added;
        }

        /// <summary>Adds files met beside the projects, except those the user took off the list. Returns the new ones.</summary>
        internal List<CreditProject> AddFound(IEnumerable<string> files)
        {
            List<CreditProject> added = Take(files.Where(f => !_leftOut.Exists(l => PathText.Same(l, f))));
            foreach (CreditProject file in added) file.Found = true;
            return added;
        }

        /// <summary>The projects some files were found with have left the list, so those files leave it too.</summary>
        /// <param name="stays">True for a file that still has a project beside it.</param>
        internal void RemoveFound(Predicate<string> stays) => _files.RemoveAll(f => f.Found && !stays(f.File));

        private List<string> Scan(IEnumerable<string> places, CancellationToken cancel)
        {
            var found = new List<string>();
            var walk = new FolderWalk(_ops, f => string.Equals(PathText.FileName(f), SafeWriter.BackupFolderName, StringComparison.OrdinalIgnoreCase));
            foreach (string place in places)
            {
                if (_ops.FolderExists(place))
                {
                    foreach (string folder in walk.Folders(new[] { place }))
                    {
                        if (cancel.IsCancellationRequested) return found;
                        found.AddRange(_ops.ListFiles(folder).Where(CreditProject.Is).OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
                    }
                }
                else if (CreditProject.Is(place) && _ops.FileExists(place)) found.Add(place);
            }

            return found;
        }

        private List<CreditProject> Take(IEnumerable<string> files)
        {
            var added = new List<CreditProject>();
            foreach (string file in files)
            {
                if (!NetworkPlaces.MayLookAt(file) || _files.Exists(f => PathText.Same(f.File, file))) continue;
                var one = new CreditProject(file);
                one.Load(_ops);
                _files.Add(one);
                added.Add(one);
            }

            return added;
        }

        internal void Remove(IEnumerable<CreditProject> files)
        {
            foreach (CreditProject file in files.ToList())
                if (_files.Remove(file)) _leftOut.Add(file.File);
            _folders.RemoveAll(folder => !_files.Exists(f => PathText.IsInside(f.File, folder)));
        }

        /// <summary>Reads every file again and adds new ones in the folders that were added. Returns the new ones.</summary>
        internal List<CreditProject> Reload(CancellationToken cancel = default(CancellationToken))
        {
            List<CreditProject> added = Take(Scan(_folders, cancel).Where(f => !_leftOut.Exists(l => PathText.Same(l, f))));
            ReadAgain();
            return added;
        }

        /// <summary>Forgets which folders were there. The next comparison asks the disk again.</summary>
        internal void LookAgain() => Facts.Forget();

        /// <summary>For <see cref="DiskLook"/>: the files with their stamps. One that was blocked has a stamp that never fits, so it is tried again.</summary>
        internal IEnumerable<KeyValuePair<string, string>> SeenFiles()
            => _files.Select(f => new KeyValuePair<string, string>(f.File, f.Blocked ? "blocked" : f.Stamp));

        /// <summary>Which folders were there, so that a change of rules need not ask the disk again. The database shares it.</summary>
        internal FolderFacts Facts { get; }

        internal void ReadAgain()
        {
            LookAgain();
            foreach (CreditProject file in _files) LoadAgain(file);
        }

        /// <summary>The files found to be different when they were read again, until <see cref="ForgetChanges"/>.</summary>
        internal IEnumerable<CreditProject> Changed => _files.Where(_changed.Contains);

        internal void ForgetChanges() => _changed.Clear();

        private void LoadAgain(CreditProject file)
        {
            string before = file.Fingerprint;
            bool blocked = file.Blocked;
            file.Load(_ops);
            if (!blocked && !file.Blocked && file.Fingerprint != before) _changed.Add(file);
        }

        /// <summary>Reads the files again that another program saved in the meantime, and forgets which folders were there.</summary>
        internal void RefreshChanged()
        {
            LookAgain();
            foreach (CreditProject file in _files)
                if (file.Blocked || file.Stamp != _ops.Stamp(file.File)) LoadAgain(file);
        }

        /// <summary>Brings a remembered list back. A file that is gone stays in the list and says so.</summary>
        internal void Restore(SavedSession saved)
        {
            Take(Real(saved.Credits));
            Choices.Restore(saved.CreditFixes, saved.CreditsCleared);
            _folders.AddRange(Real(saved.CreditFolders).Where(NetworkPlaces.MayLookAt));
            _leftOut.AddRange(Real(saved.CreditsLeftOut));
            foreach (string file in Real(saved.CreditsFound))
            {
                CreditProject found = _files.Find(f => PathText.Same(f.File, file));
                if (found != null) found.Found = true;
            }
        }

        private static IEnumerable<string> Real(IEnumerable<string> places) => (places ?? new string[0]).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();

        /// <summary>Works out anew which folders have moved. Changes nothing on disk.</summary>
        internal void Compare(Func<IReadOnlyList<string>> mmdFolders, IEnumerable<KeyValuePair<string, string>> moved, IEnumerable<MappingRule> rules,
                              Func<IEnumerable<KeyValuePair<string, string>>> earlier, Func<string> shortUnder)
        {
            if (_files.Count == 0) return;
            var folders = new MovedFolders(mmdFolders, moved, rules, earlier, Facts, Choices, shortUnder);
            foreach (CreditProject file in _files) file.Compare(folders);
        }
    }
}
