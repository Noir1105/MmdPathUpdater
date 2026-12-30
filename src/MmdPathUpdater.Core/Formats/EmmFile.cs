// How .emm files are laid out, and how MikuMikuEffect reads them, was learned from
// the work of others. No code was copied. With thanks to:
//   - MikuMikuEffect and its readme, by 舞力介入P
//   - hatoghx/pmm-editor (documentation, MIT)
//   - jstzwj/MikuDanceStudio, third_party/mmeffect (MIT)
//   - Inwerwm/MikuMikuMethods (MIT)
//   - BeamManP/mmd-mcp, effects.py (MIT-0): the idea of changing only the value bytes
// See THIRD-PARTY-NOTICES.md.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.Formats
{
    /// <summary>
    /// A MikuMikuEffect settings file (.emm): plain text, one "key = value" per line,
    /// in sections such as [Object] and [Effect].
    ///
    /// The file does not say which text encoding it uses, and it cannot be guessed
    /// reliably. So this reader works on bytes: it finds where each value starts and
    /// ends, and saving replaces exactly those bytes and nothing else.
    /// </summary>
    public sealed class EmmFile : ProjectFile
    {
        /// <summary>MME reads at most this many bytes of a line.</summary>
        public const int MaxLineBytes = 1023;

        private static readonly Regex ObjectKey =
            new Regex(@"^(Pmd|Acs)\d+$", RegexOptions.CultureInvariant);

        private static readonly Regex EffectKey =
            new Regex(@"^(Default|(Pmd|Acs)\d+(\[\d+\])?)$", RegexOptions.CultureInvariant);

        /// <summary>Values that mean "no effect" rather than a file.</summary>
        private static readonly string[] NotALocation = { "none", "hide", "main_default" };

        public EmmFile(string filePath, Encoding encoding) : base(filePath, ProjectType.Emm, encoding)
        {
        }

        /// <summary>Where one line sits in the file. End does not include the line break.</summary>
        internal struct LineSpan
        {
            public int Start;
            public int End;
        }

        protected override void Read(byte[] bytes, List<PathField> fields)
        {
            List<LineSpan> lines = SplitLines(bytes);
            var seenSections = new HashSet<string>(StringComparer.Ordinal);
            string section = null;
            int keyLinesInSection = 0;
            int version = -1;

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                int start = lines[lineIndex].Start;
                int end = lines[lineIndex].End;
                TrimBlanks(bytes, ref start, ref end);
                if (start == end) continue;                                   // empty line
                if (bytes[start] == (byte)';' || bytes[start] == (byte)'#') continue; // comment

                if (bytes[start] == (byte)'[')
                {
                    if (bytes[end - 1] != (byte)']')
                    {
                        Fail(ProblemCode.Unreadable, "line " + (lineIndex + 1) + ": section name is not closed");
                        return;
                    }

                    section = Encoding.ASCII.GetString(bytes, start + 1, end - start - 2);
                    if (!seenSections.Add(section))
                    {
                        Fail(ProblemCode.Unreadable, "section [" + section + "] appears twice");
                        return;
                    }

                    keyLinesInSection = 0;
                    continue;
                }

                // '=' can never be the second half of a two-byte Japanese or Chinese
                // character, so the first one found is the real separator.
                int equals = Array.IndexOf(bytes, (byte)'=', start, end - start);
                if (equals < 0 || section == null) continue; // not a "key = value" line; left untouched

                int keyEnd = equals;
                TrimBlanks(bytes, ref start, ref keyEnd);
                string key = Encoding.ASCII.GetString(bytes, start, keyEnd - start);

                int valueStart = equals + 1;
                int valueEnd = end;
                TrimBlanks(bytes, ref valueStart, ref valueEnd);
                if (valueStart == valueEnd)
                {
                    Fail(ProblemCode.Unreadable, "line " + (lineIndex + 1) + ": '" + key + "' has no value");
                    return;
                }

                keyLinesInSection++;
                bool isEffectSection = section == "Effect" || section.StartsWith("Effect@", StringComparison.Ordinal);

                if (keyLinesInSection == 1)
                {
                    if (section == "Effect" && key != "Default")
                    {
                        Fail(ProblemCode.Unreadable, "[Effect] does not start with Default");
                        return;
                    }

                    if (section.StartsWith("Effect@", StringComparison.Ordinal) && key != "Owner")
                    {
                        Fail(ProblemCode.Unreadable, "[" + section + "] does not start with Owner");
                        return;
                    }
                }

                if (section == "Info" && key == "Version")
                {
                    string number = Encoding.ASCII.GetString(bytes, valueStart, valueEnd - valueStart);
                    if (!int.TryParse(number, out version)) version = 0;
                    continue;
                }

                PathKind kind;
                if (section == "Object" && ObjectKey.IsMatch(key))
                {
                    kind = key.StartsWith("Pmd", StringComparison.Ordinal) ? PathKind.Model : PathKind.Accessory;
                }
                else if (isEffectSection && EffectKey.IsMatch(key))
                {
                    kind = PathKind.Effect;
                }
                else
                {
                    continue; // Owner, ".show" lines and anything unknown: never a location
                }

                string text = Decode(Encoding, bytes, valueStart, valueEnd - valueStart);
                if (kind == PathKind.Effect && Array.IndexOf(NotALocation, text.ToLowerInvariant()) >= 0) continue;

                var raw = new byte[valueEnd - valueStart];
                Buffer.BlockCopy(bytes, valueStart, raw, 0, raw.Length);
                fields.Add(new PathField(this, kind, key + " in [" + section + "]",
                                         valueStart, raw.Length, lineIndex, raw, text, true));
            }

            // What MikuMikuEffect itself insists on. A file that fails here would be
            // refused by MME too, so it is safer not to touch it.
            if (!seenSections.Contains("Info") || !seenSections.Contains("Object") || !seenSections.Contains("Effect"))
            {
                Fail(ProblemCode.Unreadable, "a required section ([Info], [Object] or [Effect]) is missing");
                return;
            }

            if (version == 1 || version == 2)
            {
                Fail(ProblemCode.OldEffectFile, "Version = " + version);
                return;
            }

            if (version != 3)
            {
                Fail(ProblemCode.Unreadable, "unknown Version");
            }
        }

        public override BuildResult BuildChanged(byte[] original, IReadOnlyDictionary<PathField, string> changes)
        {
            var result = new BuildResult();
            List<LineSpan> lines = SplitLines(original);
            var replacements = new List<KeyValuePair<PathField, byte[]>>();

            foreach (KeyValuePair<PathField, string> change in changes)
            {
                PathField field = change.Key;
                string location = change.Value;

                if (!ReferenceEquals(field.Owner, this) || field.Line < 0 || field.Line >= lines.Count
                    || !SameBytes(original, field.Offset, field.RawBytes))
                {
                    result.Problems.Add(Problem.Error(ProblemCode.InternalCheck, FilePath,
                        "slot '" + field.Label + "' does not match the file contents"));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(location) || location.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                {
                    result.Problems.Add(Problem.Error(ProblemCode.InternalCheck, FilePath,
                        "empty or multi-line location for '" + field.Label + "'"));
                    continue;
                }

                if (!TryEncode(Encoding, location, out byte[] encoded, out string bad))
                {
                    result.Problems.Add(Problem.Error(ProblemCode.UnsupportedCharacters, location, field.Label, bad));
                    continue;
                }

                LineSpan line = lines[field.Line];
                if (line.End - line.Start - field.Length + encoded.Length > MaxLineBytes)
                {
                    result.Problems.Add(Problem.Error(ProblemCode.PathTooLong, location, field.Label));
                    continue;
                }

                if (location.IndexOf(';') >= 0 || location.IndexOf('#') >= 0)
                    result.Problems.Add(Problem.Warning(ProblemCode.CommentCharacters, location, field.Label));

                replacements.Add(new KeyValuePair<PathField, byte[]>(field, encoded));
            }

            foreach (Problem problem in result.Problems)
                if (problem.Severity == Severity.Error) return result; // nothing is produced

            replacements.Sort((a, b) => a.Key.Offset.CompareTo(b.Key.Offset));
            using (var output = new MemoryStream(original.Length + 256))
            {
                int position = 0;
                foreach (KeyValuePair<PathField, byte[]> replacement in replacements)
                {
                    PathField field = replacement.Key;
                    output.Write(original, position, field.Offset - position); // everything before: untouched
                    output.Write(replacement.Value, 0, replacement.Value.Length);
                    position = field.Offset + field.Length;
                }

                output.Write(original, position, original.Length - position);
                result.Bytes = output.ToArray();
            }

            return result;
        }

        /// <summary>
        /// Splits at line breaks. Windows line breaks (CR LF) are what MME writes; a bare LF
        /// is accepted too. Neither byte can be part of a Japanese or Chinese character.
        /// </summary>
        internal static List<LineSpan> SplitLines(byte[] bytes)
        {
            var lines = new List<LineSpan>();
            int start = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] != (byte)'\n') continue;
                int end = i > start && bytes[i - 1] == (byte)'\r' ? i - 1 : i;
                lines.Add(new LineSpan { Start = start, End = end });
                start = i + 1;
            }

            if (start < bytes.Length) lines.Add(new LineSpan { Start = start, End = bytes.Length });
            return lines;
        }

        private static void TrimBlanks(byte[] bytes, ref int start, ref int end)
        {
            while (start < end && (bytes[start] == (byte)' ' || bytes[start] == (byte)'\t')) start++;
            while (end > start && (bytes[end - 1] == (byte)' ' || bytes[end - 1] == (byte)'\t' || bytes[end - 1] == (byte)'\r')) end--;
        }

        private static bool SameBytes(byte[] file, int offset, byte[] expected)
        {
            if (offset < 0 || offset + expected.Length > file.Length) return false;
            for (int i = 0; i < expected.Length; i++)
                if (file[offset + i] != expected[i]) return false;
            return true;
        }

        private void Fail(ProblemCode code, string detail)
        {
            LoadProblem = Problem.Error(code, FilePath, detail);
        }
    }
}
