using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>One location that an update writes: which slot, and what goes into it.</summary>
    [DataContract]
    public sealed class JournalChange
    {
        /// <summary>Where the slot starts in the file as it was before the update.</summary>
        [DataMember] public int Offset { get; set; }

        [DataMember] public string NewLocation { get; set; }

        /// <summary>What the slot said before. Missing in the notes of older versions.</summary>
        [DataMember(EmitDefaultValue = false)] public string OldLocation { get; set; }
    }

    /// <summary>What an update does to one project file.</summary>
    [DataContract]
    public sealed class JournalEntry
    {
        /// <summary>The project file.</summary>
        [DataMember] public string File { get; set; }

        /// <summary>Where its safe copy is kept.</summary>
        [DataMember] public string Backup { get; set; }

        /// <summary>Fingerprint of the file before the update.</summary>
        [DataMember] public string Before { get; set; }

        /// <summary>Fingerprint of the file as the update leaves it.</summary>
        [DataMember] public string After { get; set; }

        [DataMember] public List<JournalChange> Changes { get; set; }

        /// <summary>Set once the update has finished: true if this file was updated by it.</summary>
        [DataMember] public bool Updated { get; set; }

        /// <summary>
        /// Set when saving went wrong and the original could not be put back: the fingerprint of
        /// what was left there, "" when no file was, or <see cref="NotKnown"/>. Null for every other file.
        /// Not the same as <see cref="Updated"/>, which also tells where assets have moved.
        /// </summary>
        [DataMember(EmitDefaultValue = false)] public string DamagedAs { get; set; }

        /// <summary>
        /// In <see cref="DamagedAs"/>: what was left there could not be read, or no copy of it could be
        /// made. It may be damaged, or work the user saved in MMD.
        /// </summary>
        internal const string NotKnown = "not known";

        /// <summary>More safe copies of this file that must stay as long as these notes do. Usually null.</summary>
        [DataMember(EmitDefaultValue = false)] public List<string> AlsoKeep { get; set; }

        /// <summary>The safe copy Undo works from, then any others that must stay.</summary>
        internal IEnumerable<string> Backups => new[] { Backup }.Concat((AlsoKeep ?? new List<string>()).Where(b => !string.IsNullOrEmpty(b)));

        /// <summary>True when there is something for Undo to put back.</summary>
        internal bool ForUndo => Updated || DamagedAs != null;

        /// <summary>True for a file on a server, from an earlier version: it is no longer opened. See <see cref="NetworkPlaces"/>.</summary>
        internal bool OnServer => !NetworkPlaces.MayLookAt(File) || !NetworkPlaces.MayLookAt(Backup);
    }

    /// <summary>What a project file looks like now, compared with what the notes say.</summary>
    public enum FileState
    {
        /// <summary>Exactly as the update left it.</summary>
        Updated,

        /// <summary>Exactly as it was before the update: not updated yet, or already put back.</summary>
        Original,

        /// <summary>Neither: missing, unreadable, or changed by something else since.</summary>
        Unexpected
    }

    public sealed class JournalStatus
    {
        public JournalEntry Entry { get; internal set; }

        public FileState State { get; internal set; }

        /// <summary>False when the project file itself is gone.</summary>
        public bool Exists { get; internal set; }

        /// <summary>
        /// Why the project file could not be read, when it is there but another program
        /// or Windows is in the way. Null when it could be read. Its state is then not known.
        /// </summary>
        public Exception Blocked { get; internal set; }

        /// <summary>
        /// True when the update left the file damaged and it is still like that, or gone. False
        /// once something else was put there: that may be the user's own work.
        /// </summary>
        public bool StillDamaged { get; internal set; }

        /// <summary>
        /// True for a file that is <see cref="StillDamaged"/>, and for one of which nobody knows whether it
        /// is. Both stay in the notes; the second may be the user's work, so Undo asks about it.
        /// </summary>
        internal bool Unsettled { get; set; }

        /// <summary>Fingerprint of the file as it is now. Null when it is gone or could not be read.</summary>
        internal string Now { get; set; }

        /// <summary>True when the safe copy is there and is exactly the original.</summary>
        public bool BackupUsable { get; internal set; }
    }

    /// <summary>
    /// Notes written before an update starts, so that the program knows what it was
    /// doing if it (or the PC) stops half-way.
    ///
    /// Because every project file is swapped in whole, a file is always either fully
    /// old or fully new. The notes hold a fingerprint of both, so one look at the file
    /// tells which it is; nothing has to be guessed.
    ///
    /// The same notes, once the update has finished, are kept as "the last update",
    /// which is what Undo works from.
    /// </summary>
    [DataContract]
    public sealed class ApplyJournal
    {
        /// <summary>When the update started; also the name of its backup folder.</summary>
        [DataMember] public string Started { get; set; }

        /// <summary>False while the update is under way.</summary>
        [DataMember] public bool Finished { get; set; }

        [DataMember] public List<JournalEntry> Entries { get; set; }

        /// <summary>The file these notes were read from. Not stored.</summary>
        public string StoredAt { get; private set; }

        /// <summary>Reads notes from disk. Null when there are none, or they cannot be understood.</summary>
        public static ApplyJournal Load(IFileOps ops, string path) => Load(ops, path, out _);

        /// <param name="state">Tells "there are none" from "they cannot be read".</param>
        public static ApplyJournal Load(IFileOps ops, string path, out JsonFile.ReadState state)
        {
            ApplyJournal journal = JsonFile.Read<ApplyJournal>(ops, path, out state);
            if (journal == null) return null;

            if (journal.Entries == null) journal.Entries = new List<JournalEntry>();
            journal.Entries.RemoveAll(e => e == null || string.IsNullOrEmpty(e.File) || string.IsNullOrEmpty(e.Backup)
                                           || string.IsNullOrEmpty(e.Before) || string.IsNullOrEmpty(e.After));
            foreach (JournalEntry entry in journal.Entries)
                if (entry.Changes == null) entry.Changes = new List<JournalChange>();

            journal.StoredAt = path;
            return journal;
        }

        public void Save(IFileOps ops, string path)
        {
            JsonFile.Write(ops, path, this);
            StoredAt = path;
        }

        /// <summary>Looks at every project file in the notes and says which state it is in. Changes nothing.</summary>
        public List<JournalStatus> Look(IFileOps ops)
        {
            var list = new List<JournalStatus>();
            foreach (JournalEntry entry in Entries)
            {
                if (entry.OnServer)
                {
                    list.Add(new JournalStatus { Entry = entry, State = FileState.Unexpected, Exists = true, Blocked = new NetworkPlaceException(entry.File) });
                    continue;
                }

                bool exists = ops.FileExists(entry.File);
                Exception blocked = null;
                string now = exists ? FingerprintAt(ops, entry.File, out blocked) : null;

                FileState state =
                    now == null ? FileState.Unexpected
                    : now == entry.After ? FileState.Updated
                    : now == entry.Before ? FileState.Original
                    : FileState.Unexpected;
                bool leftDamaged = entry.DamagedAs != null && state == FileState.Unexpected;

                list.Add(new JournalStatus
                {
                    Entry = entry,
                    State = state,
                    Exists = exists,
                    Blocked = blocked,
                    Now = now,
                    StillDamaged = leftDamaged && (now == null || now == entry.DamagedAs),
                    Unsettled = leftDamaged && (now == null || now == entry.DamagedAs || entry.DamagedAs == JournalEntry.NotKnown),
                    BackupUsable = ops.FileExists(entry.Backup) && FingerprintAt(ops, entry.Backup, out _) == entry.Before,
                });
            }

            return list;
        }

        private static string FingerprintAt(IFileOps ops, string path, out Exception blocked)
        {
            blocked = null;
            try
            {
                return ProjectFile.FingerprintOf(ops.ReadAllBytes(path));
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                blocked = ex;
                return null;
            }
        }
    }
}
