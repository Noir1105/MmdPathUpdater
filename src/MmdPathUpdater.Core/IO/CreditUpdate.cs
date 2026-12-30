using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Xml;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>How MMD Credit Manager's database is brought up to date. Chosen in Settings.</summary>
    public enum CreditMode
    {
        /// <summary>New entries are added; nothing else changes.</summary>
        AddOnly,

        /// <summary>The old entries that the new ones replace are removed as well.</summary>
        Tidy
    }

    public enum CreditState
    {
        Ready,

        /// <summary>There is no list in the folder.</summary>
        NoList,

        /// <summary>It is there, but could not be read or is not of the known kind. It is left alone.</summary>
        CannotRead
    }

    /// <summary>One item of the list whose folder has moved.</summary>
    public sealed class CreditMove
    {
        internal CreditEntry Entry;

        /// <summary>The new folder as it goes into the list: relative when it is inside the MMD folder.</summary>
        public string NewPath { get; internal set; }

        /// <summary>To tell whether a change that was planned is still among those found later.</summary>
        internal string Key => PathText.Key(OldFolder) + "|" + PathText.Key(NewFolder);

        /// <summary>
        /// Changes that were planned but can no longer be made, although the folder still needs one: its
        /// new place has gone since, with its drive perhaps. Not those that somebody else has made, nor
        /// those of a folder that gets another new place now.
        /// </summary>
        /// <param name="made">The changes that are going to be made.</param>
        /// <param name="without">Folders that get no new place now, although they need one.</param>
        internal static HashSet<string> Lost(IEnumerable<string> planned, IEnumerable<CreditMove> made, IEnumerable<string> without)
        {
            var due = new HashSet<string>(without.Select(PathText.Key));
            due.ExceptWith(made.Select(m => PathText.Key(m.OldFolder)));
            return new HashSet<string>(planned.Where(p => due.Contains(OldIn(p))));
        }

        /// <summary>How many folders those are: one may have been planned for two places, one after the other.</summary>
        internal static int Folders(HashSet<string> lost) => lost.Select(OldIn).Distinct().Count();

        private static string OldIn(string key) => key.Substring(0, key.IndexOf('|'));

        /// <summary>How many of these folders are not among the lost ones, which are told apart.</summary>
        internal static int Others(IEnumerable<string> folders, HashSet<string> lost)
        {
            var old = new HashSet<string>(lost.Select(OldIn));
            return folders.Count(f => !old.Contains(PathText.Key(f)));
        }

        public string Name => Entry.Name.Length > 0 ? Entry.Name : PathText.FileName(Entry.Path);

        public string OldFolder { get; internal set; }

        public string NewFolder { get; internal set; }

        /// <summary>True when the list has no entry for the new folder yet.</summary>
        public bool Adds { get; internal set; }

        /// <summary>True when the old entry has become useless: its folder is gone, and all it says is kept in the new one.</summary>
        public bool Replaces { get; internal set; }
    }

    /// <summary>
    /// The list as it was read. It can have thousands of entries, so it is kept, and read again
    /// only when somebody has saved it since.
    /// </summary>
    internal sealed class CreditListFile
    {
        private string _stamp;

        public string File { get; private set; }

        public CreditState State { get; private set; }

        public CreditDatabase List { get; private set; }

        public string Fingerprint { get; private set; }

        public static CreditListFile Read(IFileOps ops, string folder)
        {
            var file = new CreditListFile { File = PathText.Join(folder, CreditPlan.ListName) };
            file._stamp = ops.Stamp(file.File); // before reading: saved in between, it is read once more
            file.State = ops.FileExists(file.File) ? CreditState.CannotRead : CreditState.NoList;
            if (file.State == CreditState.NoList) return file;
            try
            {
                byte[] bytes = ops.ReadAllBytes(file.File);
                file.Fingerprint = ProjectFile.FingerprintOf(bytes);
                file.List = CreditDatabase.Read(bytes);
                if (file.List != null) file.State = CreditState.Ready;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException)
            {
                // it stays "cannot be read"
            }

            return file;
        }

        /// <summary>False when it has to be read again: another folder, saved since, or it could not be read, which may pass.</summary>
        public bool IsCurrent(IFileOps ops, string folder)
            => State == CreditState.Ready && PathText.Same(File, PathText.Join(folder, CreditPlan.ListName)) && _stamp == ops.Stamp(File);
    }

    /// <summary>
    /// What would change in MMD Credit Manager's list.
    ///
    ///   for each entry:
    ///     where is its folder now? (see MovedFolders)
    ///       not in the list yet          --> a copy of the entry, for the new folder
    ///       old folder gone, and the new entry has the same author and ID --> the old one can go
    ///     gone, but nobody knows where to --> left alone: its author and ID may still be needed
    ///
    /// Making a plan changes nothing.
    /// </summary>
    public sealed class CreditPlan
    {
        public const string ListName = "DataBase.xml";
        private const string SetupName = "Setting.xml";

        public CreditState State { get; private set; } = CreditState.Ready;

        public string File { get; private set; }

        /// <summary>True when MMD Credit Manager is open, so that it could write its own list over this one.</summary>
        public bool ManagerRunning { get; set; }

        public List<CreditMove> Moves { get; } = new List<CreditMove>();

        /// <summary>Entries whose folder is gone without a known new place. They are left alone.</summary>
        public int NotFound => Gone.Count;

        internal List<string> Gone { get; } = new List<string>();

        /// <summary>Folders on a server, without a known copy on this PC. Their entries are left alone too.</summary>
        public List<string> NotChecked { get; } = new List<string>();

        public int ToAdd => Moves.Count(m => m.Adds);

        public int ToRemove => Moves.Count(m => m.Replaces);

        /// <summary>The changes that a way of updating would make: with "add only", entries that are just in the way stay.</summary>
        public List<CreditMove> MovesFor(CreditMode mode)
            => State != CreditState.Ready ? new List<CreditMove>() : Moves.Where(m => m.Adds || (mode == CreditMode.Tidy && m.Replaces)).ToList();

        internal CreditDatabase List { get; private set; }

        internal string Fingerprint { get; private set; }

        /// <param name="folder">The folder of MMD Credit Manager.</param>
        /// <param name="moved">Files that got a new location: old and new.</param>
        public static CreditPlan Make(IFileOps ops, string folder, IEnumerable<KeyValuePair<string, string>> moved, IEnumerable<MappingRule> rules)
        {
            string mmd = MmdFolderIn(ops, folder);
            return Make(CreditListFile.Read(ops, folder), new MovedFolders(() => mmd == null ? new string[0] : new[] { mmd }, moved, rules,
                                                                          () => new KeyValuePair<string, string>[0], new FolderFacts(ops), new FolderChoices(), () => mmd));
        }

        internal static CreditPlan Make(CreditListFile file, MovedFolders folders)
        {
            var plan = new CreditPlan { File = file.File, State = file.State, List = file.List, Fingerprint = file.Fingerprint };
            if (plan.State == CreditState.Ready) plan.Compare(folders);
            return plan;
        }

        private void Compare(MovedFolders folders)
        {
            var listed = new Dictionary<string, CreditEntry>();
            foreach (CreditEntry entry in List.Entries)
            {
                string folder = folders.Full(entry.Path);
                if (folder != null && !listed.ContainsKey(PathText.Key(folder))) listed[PathText.Key(folder)] = entry;
            }

            foreach (CreditEntry entry in List.Entries)
            {
                string old = folders.Full(entry.Path);
                if (old == null) continue;

                string now = folders.Find(old, out FolderState state);
                bool gone = state == FolderState.Gone;
                if (now == null)
                {
                    if (gone) Gone.Add(old);
                    else if (state == FolderState.NotChecked) NotChecked.Add(old);
                    continue;
                }

                string key = PathText.Key(now);
                bool adds = !listed.TryGetValue(key, out CreditEntry there);
                if (adds) listed[key] = there = entry; // what the new entry will say
                bool replaces = gone && Said(there.Author) == Said(entry.Author) && Said(there.Id) == Said(entry.Id);
                if (!adds && !replaces) continue;

                Moves.Add(new CreditMove
                {
                    Entry = entry,
                    OldFolder = PathText.Display(old),
                    NewFolder = PathText.Display(now),
                    NewPath = folders.Stored(now),
                    Adds = adds,
                    Replaces = replaces
                });
            }
        }

        private static string Said(string text) => (text ?? "").Trim();

        /// <summary>
        /// The "MikuMikuDance folder" set in MMD Credit Manager. Null when there is none. That program
        /// takes any folder, so whether MMD is really in it has to be looked at.
        /// </summary>
        internal static string MmdFolderIn(IFileOps ops, string folder)
        {
            string file = PathText.Join(folder, SetupName);
            if (!ops.FileExists(file)) return null;
            try
            {
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
                using (var bytes = new MemoryStream(ops.ReadAllBytes(file)))
                using (XmlReader reader = XmlReader.Create(bytes, settings))
                {
                    if (!reader.ReadToFollowing("FilePath")) return null;
                    string set = PathText.Normalize(reader.ReadElementContentAsString());
                    return PathText.IsFull(set) ? set : null;
                }
            }
            catch (Exception ex) when (ex is XmlException || ex is IOException || ex is UnauthorizedAccessException
                                       || ex is SecurityException || ex is InvalidOperationException || ex is ArgumentException)
            {
                return null;
            }
        }

        // ---- The new contents ------------------------------------------------------------

        private List<CreditEntry> Removed(CreditMode mode)
            => mode == CreditMode.Tidy ? Moves.Where(m => m.Replaces).Select(m => m.Entry).ToList() : new List<CreditEntry>();

        private List<string> Added() => Moves.Where(m => m.Adds).Select(m => List.Copy(m.Entry, m.NewPath)).ToList();

        public byte[] Build(CreditMode mode) => List.Build(Removed(mode), Added());

        /// <summary>What is wrong with the new contents; nothing when they are exactly what was planned.</summary>
        public List<string> Check(byte[] changed, CreditMode mode)
        {
            List<string> wrong = List.Check(changed, Removed(mode), Added());
            if (wrong.Count > 0) return wrong;

            // And read the way MMD Credit Manager will: each new entry says what it should.
            List<CreditMove> added = Moves.Where(m => m.Adds).ToList();
            List<CreditEntry> now = CreditDatabase.Read(changed).Entries;
            for (int i = 0; i < added.Count; i++)
            {
                CreditEntry entry = now[now.Count - added.Count + i];
                if (entry.Path != added[i].NewPath || entry.Author != added[i].Entry.Author || entry.Id != added[i].Entry.Id)
                    wrong.Add("the new entry for " + added[i].NewPath + " does not read back as intended");
            }

            return wrong;
        }
    }
}
