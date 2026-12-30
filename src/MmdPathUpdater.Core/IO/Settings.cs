using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.IO
{
    /// <summary>A folder rule in the form it is kept on disk.</summary>
    [DataContract]
    public sealed class SavedRule
    {
        [DataMember] public string OldFolder { get; set; }

        [DataMember] public string NewFolder { get; set; }

        [DataMember] public bool SingleFile { get; set; }

        [DataMember] public bool On { get; set; }

        [DataMember] public bool Remember { get; set; }

        /// <summary>You, Search, Typed or Remembered.</summary>
        [DataMember] public string LearnedFrom { get; set; }

        public static SavedRule From(MappingRule rule)
        {
            return new SavedRule
            {
                OldFolder = rule.OldFolder,
                NewFolder = rule.NewFolder,
                SingleFile = rule.SingleFile,
                On = rule.On,
                Remember = rule.Remember,
                LearnedFrom = rule.LearnedFrom.ToString(),
            };
        }

        /// <summary>Null when the saved rule is incomplete.</summary>
        public MappingRule ToRule()
        {
            if (string.IsNullOrWhiteSpace(OldFolder) || string.IsNullOrWhiteSpace(NewFolder)) return null;
            if (!Enum.TryParse(LearnedFrom, out RuleSource source) || !Enum.IsDefined(typeof(RuleSource), source))
                source = RuleSource.Remembered;
            return new MappingRule(OldFolder, NewFolder, SingleFile, source) { On = On, Remember = Remember };
        }
    }

    /// <summary>
    /// The questions the program asks before an action that would cost something if it
    /// was a slip. Each can be switched off with "Don't ask again", and back on in Settings.
    /// </summary>
    public static class Questions
    {
        public const string Apply = "Apply";
        public const string Undo = "Undo";
        public const string RemoveProject = "RemoveProject";
        public const string DeleteRule = "DeleteRule";

        public static readonly string[] All = { Apply, Undo, RemoveProject, DeleteRule };
    }

    /// <summary>
    /// What the user has set up, kept between runs in "settings.json" in the program's
    /// own folder. Every setting has a working default, so
    /// the program is usable without ever opening the Settings tab.
    /// </summary>
    [DataContract]
    public sealed class Settings
    {
        /// <summary>The language setting that means "use the language of Windows".</summary>
        public const string FollowWindows = "auto";

        public const string FileName = "settings.json";

        /// <summary>A copy of a settings file that made no sense, in case it can still be rescued by hand.</summary>
        public const string DamagedName = "settings-damaged.json";

        private bool _mayNotSave; // the real settings are on disk but could not be read: never write over them

        public Settings()
        {
            SetDefaults();
        }

        /// <summary>"auto", or one of <see cref="Text.Strings.Languages"/>.</summary>
        [DataMember] public string Language { get; set; }

        /// <summary>Folders that hold MikuMikuDance.exe.</summary>
        [DataMember] public List<string> MmdFolders { get; set; }

        /// <summary>Folders where the user keeps models and effects; searched for missing files.</summary>
        [DataMember] public List<string> AssetFolders { get; set; }

        /// <summary>The folder rules kept for next time.</summary>
        [DataMember] public List<SavedRule> Rules { get; set; }

        /// <summary>
        /// False in a file from before rules were kept without asking. Those of the last session
        /// are then taken over once: see Workspace.Start.
        /// </summary>
        [DataMember] public bool KeepsRules { get; set; }

        /// <summary>Offer to bring back the work in progress after the program closed unexpectedly.</summary>
        [DataMember] public bool RestoreSession { get; set; }

        /// <summary>How MMD reads text on this PC. 0 means "as Windows is set up", which is right for almost everyone.</summary>
        [DataMember] public int CodePage { get; set; }

        /// <summary>Questions the user has ticked "Don't ask again" for. See <see cref="Questions"/>.</summary>
        [DataMember] public List<string> QuestionsNotAsked { get; set; }

        /// <summary>Play the Windows sound when a search or an update finishes.</summary>
        [DataMember] public bool PlaySound { get; set; }

        /// <summary>Ask for the newest version number at each start. Off unless the user turns it on.</summary>
        [DataMember] public bool CheckForUpdates { get; set; }

        /// <summary>The folder of MMD Credit Manager, where it keeps its list. Empty when it is not used or not known.</summary>
        [DataMember] public string CreditManagerFolder { get; set; }

        /// <summary>Applying fixes also brings that database up to date. Off until the user ticks it: it is another program's file.</summary>
        [DataMember] public bool UpdateDatabase { get; set; }

        /// <summary>The database is not only added to: old entries that are no longer needed go.</summary>
        [DataMember] public bool TidyDatabase { get; set; }

        /// <summary>Applying fixes also brings the .mcmp files in the list up to date.</summary>
        [DataMember(Name = "UpdateMcmp")] public bool UpdateCreditProjects { get; set; }

        /// <summary>Where the window was when the program last closed: left, top, width, height. Empty until then.</summary>
        [DataMember] public List<int> Window { get; set; }

        /// <summary>True when no settings file existed yet. Not stored.</summary>
        public bool FirstRun { get; private set; }

        /// <summary>
        /// The program's own folder: %AppData%\MmdPathUpdater. Settings, the remembered
        /// session, the notes kept while updating, and logs live here; never project files.
        /// </summary>
        public static string DataFolder
        {
            get
            {
                // For trying the program out without touching the real settings.
                string other = Environment.GetEnvironmentVariable("MMDPATHUPDATER_DATA");
                if (!string.IsNullOrWhiteSpace(other)) return other;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MmdPathUpdater");
            }
        }

        /// <summary>
        /// Reads the settings. A missing or damaged file simply gives the defaults; of a
        /// damaged one a copy is kept. So does a file that cannot be read right now, but
        /// then this run does not save its settings, so that the real ones are not lost.
        /// </summary>
        public static Settings Load(IFileOps ops, string dataFolder)
        {
            string path = Path.Combine(dataFolder, FileName);
            Settings settings = JsonFile.Read<Settings>(ops, path, out JsonFile.ReadState state);
            if (settings == null)
            {
                bool blocked = state == JsonFile.ReadState.Blocked;
                settings = new Settings { FirstRun = !blocked, _mayNotSave = blocked };
                if (state == JsonFile.ReadState.Damaged) KeepDamaged(ops, path, Path.Combine(dataFolder, DamagedName));
            }

            settings.Tidy();
            return settings;
        }

        private static void KeepDamaged(IFileOps ops, string path, string copy)
        {
            try
            {
                ops.CopyFile(path, copy);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Only a courtesy: the program works without it.
            }
        }

        /// <summary>Writes the settings down. Throws the disk's own error if that is not possible.</summary>
        public void Save(IFileOps ops, string dataFolder)
        {
            if (_mayNotSave) throw new IOException("The settings file could not be read at the start, so it is not written over.");
            Tidy();
            JsonFile.Write(ops, Path.Combine(dataFolder, FileName), this);
            FirstRun = false;
        }

        /// <summary>The text encoding to read and write locations with.</summary>
        public Encoding TextEncoding()
        {
            // Not a setting this PC knows, or not one MMD could be using: fall back to Windows' own.
            return (CodePage > 0 ? UsableEncoding(CodePage) : null) ?? EnvironmentProbe.TextSetting();
        }

        /// <summary>
        /// The text setting with this number, if a project could be written with it. That
        /// needs plain letters, "\", "=" and line breaks to be stored one byte each, exactly as
        /// in English text; the file formats depend on it. Anything else (a setting this PC
        /// does not have, or one such as UTF-16) gives null, because using it would damage a project.
        /// </summary>
        public static Encoding UsableEncoding(int codePage)
        {
            const string probe = "C:\\MMD\\a=b.x;#[]@ \r\n";
            try
            {
                Encoding encoding = Encoding.GetEncoding(codePage);
                byte[] bytes = encoding.GetBytes(probe);
                if (bytes.Length != probe.Length) return null;
                for (int i = 0; i < probe.Length; i++)
                    if (bytes[i] != probe[i]) return null;
                return encoding;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
        }

        /// <summary>The remembered rules, ready to hand to a session.</summary>
        public List<MappingRule> RememberedRules()
        {
            var rules = new List<MappingRule>();
            foreach (SavedRule saved in Rules)
            {
                MappingRule rule = saved.ToRule();
                if (rule == null) continue;
                rule.FromBefore = true;
                rule.Remember = true;
                rules.Add(rule);
            }

            return rules;
        }

        /// <summary>
        /// Replaces the remembered rules with those in the session that have Remember ticked.
        /// True when that makes a difference, so that the settings need to be saved.
        /// </summary>
        public bool RememberRules(IEnumerable<MappingRule> sessionRules)
        {
            List<SavedRule> before = Rules;
            Rules = sessionRules.Where(r => r.Remember).Select(SavedRule.From).ToList();
            return !before.Select(What).SequenceEqual(Rules.Select(What));
        }

        private static string What(SavedRule rule) => string.Join("|", rule.OldFolder, rule.NewFolder, rule.SingleFile, rule.On);

        /// <summary>True when the question should be put to the user before that action.</summary>
        public bool ShouldAsk(string question) => !QuestionsNotAsked.Contains(question);

        /// <summary>Switches a question off ("Don't ask again") or back on.</summary>
        public void SetAsk(string question, bool ask)
        {
            QuestionsNotAsked.RemoveAll(q => q == question);
            if (!ask) QuestionsNotAsked.Add(question);
        }

        /// <summary>Adds a folder to a list unless it is already there. Returns true if it was added.</summary>
        public static bool AddFolder(List<string> folders, string folder)
        {
            string tidy = PathText.Normalize(folder);
            if (tidy.Length == 0 || folders.Any(f => PathText.Same(f, tidy))) return false;
            folders.Add(PathText.Display(tidy));
            return true;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            // Settings missing from an older file keep their defaults.
            SetDefaults();
        }

        private void SetDefaults()
        {
            Language = FollowWindows;
            MmdFolders = new List<string>();
            AssetFolders = new List<string>();
            Rules = new List<SavedRule>();
            KeepsRules = false;
            RestoreSession = true;
            CodePage = 0;
            QuestionsNotAsked = new List<string>();
            PlaySound = true;
            CheckForUpdates = false;
            CreditManagerFolder = "";
            UpdateDatabase = false;
            TidyDatabase = false;
            UpdateCreditProjects = true;
            Window = new List<int>();
        }

        /// <summary>Repairs anything odd in a hand-edited or older file.</summary>
        private void Tidy()
        {
            if (string.IsNullOrWhiteSpace(Language)) Language = FollowWindows;
            MmdFolders = TidyFolders(MmdFolders);
            AssetFolders = TidyFolders(AssetFolders);
            CreditManagerFolder = PathText.Display(CreditManagerFolder);
            Rules = (Rules ?? new List<SavedRule>()).Where(r => r != null && r.ToRule() != null).ToList();
            if (CodePage < 0 || (CodePage > 0 && UsableEncoding(CodePage) == null)) CodePage = 0;
            QuestionsNotAsked = (QuestionsNotAsked ?? new List<string>())
                .Where(q => Array.IndexOf(Questions.All, q) >= 0).Distinct().ToList();
            if (Window == null || Window.Count != 4 || Window[2] < 200 || Window[3] < 150) Window = new List<int>();
        }

        /// <summary>
        /// Takes out what is on a server: earlier versions allowed that, but such a place is never
        /// opened now (see <see cref="NetworkPlaces"/>). Returns what was taken out.
        /// </summary>
        internal List<string> DropServers()
        {
            var gone = new List<string>();
            foreach (List<string> folders in new[] { MmdFolders, AssetFolders })
            {
                gone.AddRange(folders.Where(f => !NetworkPlaces.MayLookAt(f)));
                folders.RemoveAll(f => !NetworkPlaces.MayLookAt(f));
            }

            if (!NetworkPlaces.MayLookAt(CreditManagerFolder))
            {
                gone.Add(CreditManagerFolder);
                CreditManagerFolder = "";
            }

            gone.AddRange(Rules.Select(r => r.NewFolder).Where(f => !NetworkPlaces.MayLookAt(f)));
            Rules.RemoveAll(r => !NetworkPlaces.MayLookAt(r.NewFolder));
            return gone;
        }

        private static List<string> TidyFolders(List<string> folders)
        {
            var tidy = new List<string>();
            foreach (string folder in folders ?? new List<string>()) AddFolder(tidy, folder);
            return tidy;
        }
    }
}
