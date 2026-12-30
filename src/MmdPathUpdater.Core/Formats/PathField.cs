namespace MmdPathUpdater.Formats
{
    /// <summary>What kind of file a location points to.</summary>
    public enum PathKind
    {
        Model,
        Accessory,
        Effect,
        Sound,
        Video,
        Picture,

        /// <summary>Not in a project: the folder of an item in a .mcmp file of MMD Credit Manager.</summary>
        Folder
    }

    /// <summary>
    /// One place inside a project file that holds a file location ("slot").
    /// Data only: the readers create these, and nothing here changes a file.
    /// </summary>
    public sealed class PathField
    {
        public PathField(ProjectFile owner, PathKind kind, string label, int offset, int length,
                         int line, byte[] rawBytes, string text, bool inUse)
        {
            Owner = owner;
            Kind = kind;
            Label = label;
            Offset = offset;
            Length = length;
            Line = line;
            RawBytes = rawBytes;
            Text = text;
            InUse = inUse;
        }

        /// <summary>The project file this slot belongs to.</summary>
        public ProjectFile Owner { get; }

        public PathKind Kind { get; }

        /// <summary>A short name for logs, e.g. "Model 3" or "Pmd3[2] in [Effect]".</summary>
        public string Label { get; }

        /// <summary>
        /// Where the slot starts, in bytes from the start of the file.
        /// PMM: the start of the fixed 256-byte slot. EMM: the start of the value.
        /// </summary>
        public int Offset { get; }

        /// <summary>PMM: always 256. EMM: the byte length of the current value.</summary>
        public int Length { get; }

        /// <summary>EMM: the line number, counting from 0. PMM: -1.</summary>
        public int Line { get; }

        /// <summary>The location exactly as stored, before turning it into text.</summary>
        public byte[] RawBytes { get; }

        /// <summary>The location as text, read the way MMD reads it on this PC.</summary>
        public string Text { get; }

        /// <summary>False for a sound, video or picture slot that is switched off in the project.</summary>
        public bool InUse { get; }

        public override string ToString() => Label + " = " + Text;
    }
}
