using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.IO
{
    /// <summary>One chosen fix: which stored location, and where the file is now.</summary>
    [DataContract]
    public sealed class SavedFix
    {
        [DataMember] public string OriginalPath { get; set; }

        /// <summary>Only for a location this PC cannot read as text, which its name alone does not identify. See PathRow.Id.</summary>
        [DataMember(EmitDefaultValue = false)] public string Id { get; set; }

        [DataMember] public string NewPath { get; set; }

        /// <summary>You, Rule or Search.</summary>
        [DataMember] public string By { get; set; }
    }

    /// <summary>The work in progress, in the form it is kept on disk.</summary>
    [DataContract]
    public sealed class SavedSession
    {
        [DataMember] public string SavedAt { get; set; }

        /// <summary>False while the program is running; true once it has closed normally.</summary>
        [DataMember] public bool ClosedProperly { get; set; }

        [DataMember] public List<string> Projects { get; set; }

        [DataMember] public List<SavedFix> Fixes { get; set; }

        [DataMember] public List<SavedRule> Rules { get; set; }

        /// <summary>New locations the user threw out with "Clear fix".</summary>
        [DataMember] public List<SavedFix> Cleared { get; set; }

        /// <summary>The folders that were added, where Reload looks for new projects. Missing in older notes.</summary>
        [DataMember(EmitDefaultValue = false)] public List<string> Folders { get; set; }

        /// <summary>Projects in those folders that the user took off the list.</summary>
        [DataMember(EmitDefaultValue = false)] public List<string> LeftOut { get; set; }

        /// <summary>The .mcmp files of MMD Credit Manager in the list, and as above the folders added and the files left out.</summary>
        [DataMember(EmitDefaultValue = false)] public List<string> Credits { get; set; }

        [DataMember(EmitDefaultValue = false)] public List<string> CreditFolders { get; set; }

        [DataMember(EmitDefaultValue = false)] public List<string> CreditsLeftOut { get; set; }

        /// <summary>Those of the .mcmp files in the list that the program found beside a project by itself.</summary>
        [DataMember(EmitDefaultValue = false)] public List<string> CreditsFound { get; set; }

        /// <summary>For the folders in those files: new places chosen, and new places thrown out with "Clear fix".</summary>
        [DataMember(EmitDefaultValue = false)] public List<SavedFix> CreditFixes { get; set; }

        [DataMember(EmitDefaultValue = false)] public List<SavedFix> CreditsCleared { get; set; }

        /// <summary>
        /// What in it is on a server. Earlier versions allowed that; now it is left out when the
        /// session is brought back. See <see cref="NetworkPlaces"/>.
        /// </summary>
        internal List<string> OnServers()
            => new IEnumerable<string>[]
                {
                    Projects, Folders, Credits, CreditFolders, Fixes?.Select(f => f.NewPath), CreditFixes?.Where(f => f != null).Select(f => f.NewPath),
                    Rules?.Select(r => r.NewFolder)
                }
                .Where(places => places != null).SelectMany(places => places).Where(p => !NetworkPlaces.MayLookAt(p)).ToList();
    }

    /// <summary>
    /// Remembers the work in progress (which projects are loaded, which fixes are
    /// chosen, which rules are in use), so it can be offered back if the program
    /// closes unexpectedly.
    ///
    /// Nothing in a project file changes until "Apply fixes" is pressed, so bringing a
    /// session back cannot harm anything: the projects are simply loaded again and
    /// the remembered choices are made again, each one only if its file is still there.
    /// </summary>
    public sealed class SessionStore
    {
        public const string FileName = "session.json";

        private readonly IFileOps _ops;
        private readonly string _path;

        public SessionStore(IFileOps ops, string dataFolder)
        {
            _ops = ops;
            _path = Path.Combine(dataFolder, FileName);
        }

        /// <summary>
        /// Writes the session down. Called a moment after every change. Never throws:
        /// failing to remember must not interrupt the user's work.
        /// </summary>
        public bool Save(RelocationSession session) => Write(session, false);

        /// <summary>Called when the program closes normally.</summary>
        public bool MarkClosed(RelocationSession session) => Write(session, true);

        /// <summary>
        /// Marks a remembered session as closed properly without changing what is in it.
        /// Used when the user was offered it back and said no, and when the program closes
        /// without anything having been loaded: it is then still there for "Reopen last
        /// session", but no longer counts as interrupted.
        /// </summary>
        public bool MarkClosed(SavedSession saved)
        {
            if (saved == null) return false;
            saved.ClosedProperly = true;
            return Write(saved);
        }

        /// <summary>
        /// The remembered session, however the last run ended, for "Reopen last session".
        /// Null when there is none, when it cannot be understood, or when nothing was loaded.
        /// </summary>
        public SavedSession Last()
        {
            SavedSession saved = JsonFile.Read<SavedSession>(_ops, _path);
            if (saved == null) return null;
            saved.Projects = (saved.Projects ?? new List<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
            saved.Fixes = (saved.Fixes ?? new List<SavedFix>()).Where(f => f != null).ToList();
            saved.Cleared = (saved.Cleared ?? new List<SavedFix>()).Where(f => f != null).ToList();
            saved.Rules = (saved.Rules ?? new List<SavedRule>()).Where(r => r != null).ToList();
            return saved.Projects.Count == 0 && (saved.Credits == null || saved.Credits.Count == 0) ? null : saved;
        }

        /// <summary>
        /// The session of a run that did not close properly, if there is one with
        /// something in it. Null otherwise.
        /// </summary>
        public SavedSession Interrupted()
        {
            SavedSession saved = Last();
            return saved == null || saved.ClosedProperly ? null : saved;
        }

        /// <summary>
        /// Brings a remembered session back into an empty one. Returns how many of the
        /// remembered fixes could be made again. One whose file is not there right now (its
        /// drive is not connected, say) is not lost: see RelocationSession.WaitingCount.
        /// </summary>
        public int Restore(SavedSession saved, RelocationSession session)
        {
            // Each chosen fix is made again exactly as it was chosen, if it still makes sense: the
            // project still mentions that location, it is still missing, and the chosen file is
            // there. The session is told first, so that no rule gets in before the user's choice.
            session.Expect(saved.Fixes, saved.Cleared ?? new List<SavedFix>());

            // The projects are read from disk again, so whatever was done to them in MMD
            // since then is what the user sees.
            session.AddProjects(saved.Projects);
            session.RememberFolders(saved.Folders);
            session.LeaveOut(saved.LeftOut);
            session.Credits.Restore(saved);

            // Then the rules, with their on/off state, so a rule that was switched off stays off.
            foreach (SavedRule savedRule in saved.Rules)
            {
                MappingRule rule = savedRule.ToRule();
                if (rule != null) session.AddRule(rule);
            }

            // So the rules list again shows how many files each rule fixed.
            foreach (MappingRule rule in session.Rules) rule.FixedCount = 0;
            foreach (PathRow row in session.Rows)
            {
                if (row.Status != RowStatus.Fixed || row.FixedBy != FixedBy.Rule) continue;
                MappingRule rule = session.Rules.FirstOrDefault(r => PathText.Same(r.Apply(row.OriginalPath), row.NewPath));
                if (rule != null) rule.FixedCount++;
            }

            return saved.Fixes.Count(f =>
            {
                PathRow row = string.IsNullOrEmpty(f.Id) ? session.RowFor(f.OriginalPath) : session.RowById(f.Id);
                return row != null && row.Status == RowStatus.Fixed && PathText.Same(row.NewPath, f.NewPath);
            });
        }

        /// <summary>Drops the remembered session.</summary>
        public void Forget()
        {
            try
            {
                _ops.DeleteFile(_path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }

        private bool Write(RelocationSession session, bool closedProperly) => Write(Snapshot(session, closedProperly));

        /// <summary>What would be written down for a session right now: its projects, fixes and rules.</summary>
        public static SavedSession Snapshot(RelocationSession session, bool closedProperly = false)
        {
            return new SavedSession
            {
                SavedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                ClosedProperly = closedProperly,
                Projects = session.Projects.Select(p => p.FilePath).ToList(),
                Fixes = session.Rows
                    .Where(r => r.Status == RowStatus.Fixed)
                    .Select(r => new SavedFix
                    {
                        OriginalPath = r.OriginalPath,
                        Id = r.Garbled ? r.Id : null,
                        NewPath = r.NewPath,
                        By = r.FixedBy.ToString()
                    })
                    .Concat(session.Waiting())
                    .ToList(),
                Cleared = session.Cleared(),
                Rules = session.Rules.Select(SavedRule.From).ToList(),
                Folders = session.Folders.ToList(),
                LeftOut = session.LeftOut.ToList(),
                Credits = session.Credits.Files.Select(f => f.File).ToList(),
                CreditFolders = session.Credits.Folders.ToList(),
                CreditsLeftOut = session.Credits.LeftOut.ToList(),
                CreditFixes = session.Credits.Choices.Chosen(),
                CreditsCleared = session.Credits.Choices.Refused(),
                CreditsFound = session.Credits.Files.Where(f => f.Found).Select(f => f.File).ToList(),
            };
        }

        private bool Write(SavedSession saved)
        {
            try
            {
                JsonFile.Write(_ops, _path, saved);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                                       || ex is NotSupportedException || ex is ArgumentException)
            {
                return false;
            }
        }
    }
}
