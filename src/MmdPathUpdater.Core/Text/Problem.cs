namespace MmdPathUpdater.Text
{
    /// <summary>
    /// Everything that can go wrong, or that the user should be told about.
    /// The logic layer only reports a code; the Strings tables turn each code
    /// into a plain sentence plus "what to do".
    /// </summary>
    public enum ProblemCode
    {
        // Loading a project
        OldFormat,              // .pmm saved by MMD 8.x or earlier
        OldEffectFile,          // .emm of version 1 or 2
        NotAProject,            // not a .pmm / .emm at all
        Unreadable,             // damaged, or a form this program does not know
        FileMissing,            // the project file itself is gone

        // Choosing a new location
        NewFileMissing,         // the chosen file is not there
        PathTooLong,            // MMD cannot store a location this long
        UnsupportedCharacters,  // characters MMD cannot read on this PC
        CommentCharacters,      // ';' or '#', which MME may treat as a comment
        NetworkPlace,           // on a server, which is never opened (see NetworkPlaces)

        // Saving
        FileInUse,
        NotAllowed,
        DiskFull,
        BackupFailed,
        ChangedOutside,         // changed by another program after loading
        SaveCheckFailed,        // check after saving failed; original was put back
        InternalCheck,          // check before saving failed; nothing was saved
        SaveFailed,             // any other trouble while saving; the file was left alone
        PutBackFailed,          // the original could not be put back; the safe copy is named
        NotChecked,             // could not be read back or copied after saving, so it was left alone; the safe copy is named
        BackupMissing,          // the safe copy needed for putting back is gone
        NotPutBackOnServer,     // on a server, so the user has to put the original back; the safe copy is named

        // Things to be aware of
        MmdRunning,
        UnknownModelInEffects,  // .emm mentions an object the .pmm does not have
        StillMissing,

        Unexpected
    }

    public enum Severity
    {
        Error,
        Warning,
        Info
    }

    /// <summary>Data only: what went wrong, and what it is about.</summary>
    public sealed class Problem
    {
        public Problem(ProblemCode code, Severity severity, string subject, string detail = null,
                       params object[] values)
        {
            Code = code;
            Severity = severity;
            Subject = subject;
            Detail = detail;
            Values = values ?? new object[0];
        }

        public ProblemCode Code { get; }

        public Severity Severity { get; }

        /// <summary>The file or location this is about. Shown to the user.</summary>
        public string Subject { get; }

        /// <summary>Technical detail for the log file. Never shown in a dialog.</summary>
        public string Detail { get; }

        /// <summary>Values to fill into the message, e.g. the characters that cannot be stored.</summary>
        public object[] Values { get; }

        public static Problem Error(ProblemCode code, string subject, string detail = null, params object[] values)
            => new Problem(code, Severity.Error, subject, detail, values);

        public static Problem Warning(ProblemCode code, string subject, string detail = null, params object[] values)
            => new Problem(code, Severity.Warning, subject, detail, values);

        public static Problem Info(ProblemCode code, string subject, string detail = null, params object[] values)
            => new Problem(code, Severity.Info, subject, detail, values);

        public override string ToString() => Severity + " " + Code + ": " + Subject + (Detail == null ? "" : " (" + Detail + ")");
    }
}
