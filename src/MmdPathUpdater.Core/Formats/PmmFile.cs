// The layout of .pmm files was learned from the work of others. No code was copied.
// With thanks to:
//   - MikuMikuDance, by 樋口優 (Yu Higuchi)
//   - hkrn/nanoem, nanoem/ext/document.c (MIT, nanoem component)
//   - paralleltree/Scallion, Scallion/Raw/Project.cs (MIT)
//   - hatoghx/pmm-editor, format documentation (MIT)
//   - yohawing/mmd-anim, pmm.rs (MIT): writing a path slot in place
// See THIRD-PARTY-NOTICES.md.

using System;
using System.Collections.Generic;
using System.Text;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.Formats
{
    /// <summary>
    /// An MMD project file (.pmm), format "0002" as written by MMD 9.00 and later.
    ///
    /// File locations sit in fixed 256-byte slots. Everything between the slots has a
    /// length that depends on counts stored earlier in the file, so the reader walks
    /// the whole file once, skipping what it does not need and noting where each slot is.
    /// Only sizes matter here; the animation data itself is never interpreted.
    ///
    /// Safety: a correct walk ends exactly at the end of the file. If it does not, the
    /// file is reported as unreadable and is never changed.
    /// </summary>
    public sealed class PmmFile : ProjectFile
    {
        /// <summary>The size of one location slot, including its end marker.</summary>
        public const int SlotSize = 256;

        private const string Magic = "Polygon Movie maker 0002";
        private const string OldMagic = "Polygon Movie maker 0001";
        private const string AnyMagic = "Polygon Movie maker";

        private readonly List<int> _slotOffsets = new List<int>();

        public PmmFile(string filePath, Encoding encoding) : base(filePath, ProjectType.Pmm, encoding)
        {
        }

        public int ModelCount { get; private set; }

        public int AccessoryCount { get; private set; }

        /// <summary>The start of every 256-byte slot in the file, including empty ones.</summary>
        public IReadOnlyList<int> SlotOffsets => _slotOffsets;

        protected override void Read(byte[] bytes, List<PathField> fields)
        {
            _slotOffsets.Clear();
            ModelCount = 0;
            AccessoryCount = 0;

            if (!StartsWith(bytes, Magic))
            {
                if (StartsWith(bytes, OldMagic)) Fail(ProblemCode.OldFormat, "format 0001");
                else if (StartsWith(bytes, AnyMagic)) Fail(ProblemCode.Unreadable, "unknown format number");
                else Fail(ProblemCode.NotAProject, "does not start like an MMD project");
                return;
            }

            var r = new Reader(bytes);
            try
            {
                Walk(r, bytes, fields);
            }
            catch (PastTheEndException ex)
            {
                Fail(ProblemCode.Unreadable, ex.Message);
                return;
            }

            // After the tail there is nothing, or (MMD 9.24+) one flag byte, followed by
            // five bytes per model when the flag is 1.
            long left = r.Remaining;
            bool endsCorrectly =
                left == 0
                || (left == 1 && bytes[r.Position] == 0)
                || (left == 1 + 5L * ModelCount && bytes[r.Position] == 1);
            if (!endsCorrectly)
                Fail(ProblemCode.Unreadable, left + " unexpected bytes after the end of the known layout");
        }

        private void Walk(Reader r, byte[] bytes, List<PathField> fields)
        {
            r.Skip(30);                 // magic
            r.Skip(16);                 // output size, timeline width, view angle
            r.Skip(7);                  // panel flags
            r.Skip(1);                  // selected model
            int models = r.Byte();
            ModelCount = models;

            for (int m = 0; m < models; m++)
            {
                r.Skip(1);                                  // number
                string name = r.ShortText(Encoding);        // name
                r.ShortText(Encoding);                      // English name
                AddSlot(r, bytes, fields, PathKind.Model, "Model " + (m + 1) + ": " + name, true);
                r.Skip(1);

                long bones = r.Count();
                for (long i = 0; i < bones; i++) r.ShortText(null);
                long morphs = r.Count();
                for (long i = 0; i < morphs; i++) r.ShortText(null);
                long ik = r.Count();
                r.Skip(4 * ik);
                long outsideParents = r.Count();
                r.Skip(4 * outsideParents);

                r.Skip(22);
                int frames = r.Byte();
                r.Skip(frames + 8);

                r.Skip(58 * bones);                         // first bone keys
                r.Skip(62 * r.Count());                     // further bone keys
                r.Skip(17 * morphs);                        // first morph keys
                r.Skip(21 * r.Count());                     // further morph keys
                long config = 14 + ik + 8 * outsideParents;
                r.Skip(config);                             // first model-setting key
                r.Skip((config + 4) * r.Count());           // further model-setting keys
                r.Skip(31 * bones + 4 * morphs + ik + 16 * outsideParents); // current state
                r.Skip(7);
            }

            r.Skip(78); r.Skip(82 * r.Count()); r.Skip(37); // camera
            r.Skip(37); r.Skip(41 * r.Count()); r.Skip(24); // light

            r.Skip(5);
            int accessories = r.Byte();
            AccessoryCount = accessories;
            r.Skip(100L * accessories);                     // list of names
            for (int a = 0; a < accessories; a++)
            {
                r.Skip(1);
                string name = r.FixedText(100, Encoding);
                AddSlot(r, bytes, fields, PathKind.Accessory, "Accessory " + (a + 1) + ": " + name, true);
                r.Skip(52);
                r.Skip(55 * r.Count());
                r.Skip(39);
            }

            r.Skip(28);
            bool soundOn = r.Byte() != 0;
            AddSlot(r, bytes, fields, PathKind.Sound, "Sound", soundOn);

            r.Skip(12);
            int videoSlot = r.Position;
            r.Skip(SlotSize);
            bool videoOn = r.Count(allowNegative: true) != 0;
            AddSlotAt(videoSlot, bytes, fields, PathKind.Video, "Background video", videoOn);

            r.Skip(12);
            int pictureSlot = r.Position;
            r.Skip(SlotSize);
            bool pictureOn = r.Byte() != 0;
            AddSlotAt(pictureSlot, bytes, fields, PathKind.Picture, "Background picture", pictureOn);

            // The tail holds no locations. It is walked only to prove the file was understood.
            r.Skip(21);
            r.Skip(21); r.Skip(34); r.Skip(38 * r.Count()); // gravity
            r.Skip(5); r.Skip(18); r.Skip(22 * r.Count());  // self-shadow
            r.Skip(92);
        }

        private void AddSlot(Reader r, byte[] bytes, List<PathField> fields, PathKind kind, string label, bool inUse)
        {
            int offset = r.Position;
            r.Skip(SlotSize);
            AddSlotAt(offset, bytes, fields, kind, label, inUse);
        }

        private void AddSlotAt(int offset, byte[] bytes, List<PathField> fields, PathKind kind, string label, bool inUse)
        {
            _slotOffsets.Add(offset);

            // A slot ends at its first zero byte. What follows is leftover and is ignored.
            int length = Array.IndexOf(bytes, (byte)0, offset, SlotSize) - offset;
            if (length < 0) length = SlotSize;
            if (length == 0) return; // empty slot: nothing to relocate

            var raw = new byte[length];
            Buffer.BlockCopy(bytes, offset, raw, 0, length);
            fields.Add(new PathField(this, kind, label, offset, SlotSize, -1, raw,
                                     Decode(Encoding, raw, 0, length), inUse));
        }

        public override BuildResult BuildChanged(byte[] original, IReadOnlyDictionary<PathField, string> changes)
        {
            var result = new BuildResult();
            var changed = (byte[])original.Clone();
            var touched = new List<int>();

            foreach (KeyValuePair<PathField, string> change in changes)
            {
                PathField field = change.Key;
                string location = change.Value;

                if (!ReferenceEquals(field.Owner, this) || !SlotMatches(original, field))
                {
                    result.Problems.Add(Problem.Error(ProblemCode.InternalCheck, FilePath,
                        "slot '" + field.Label + "' does not match the file contents"));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(location) || location.IndexOf('\0') >= 0)
                {
                    result.Problems.Add(Problem.Error(ProblemCode.InternalCheck, FilePath,
                        "empty location for '" + field.Label + "'"));
                    continue;
                }

                if (!TryEncode(Encoding, location, out byte[] encoded, out string bad))
                {
                    result.Problems.Add(Problem.Error(ProblemCode.UnsupportedCharacters, location, field.Label, bad));
                    continue;
                }

                if (encoded.Length > MaxPathBytes)
                {
                    result.Problems.Add(Problem.Error(ProblemCode.PathTooLong, location,
                        field.Label + ": " + encoded.Length + " bytes"));
                    continue;
                }

                Buffer.BlockCopy(encoded, 0, changed, field.Offset, encoded.Length);
                Array.Clear(changed, field.Offset + encoded.Length, SlotSize - encoded.Length); // zeros to the end of the slot
                touched.Add(field.Offset);
            }

            foreach (Problem problem in result.Problems)
                if (problem.Severity == Severity.Error) return result; // nothing is produced

            long strayByte = FirstDifferenceOutsideSlots(original, changed, touched);
            if (strayByte >= 0)
            {
                result.Problems.Add(Problem.Error(ProblemCode.InternalCheck, FilePath,
                    "a byte outside the changed slots differs, at position " + strayByte));
                return result;
            }

            result.Bytes = changed;
            return result;
        }

        /// <summary>
        /// Compares two versions of a file. Returns -1 when they have the same size and
        /// differ only inside the given 256-byte slots; otherwise the position of the
        /// first difference found elsewhere (or the shorter length, if the sizes differ).
        /// </summary>
        public static long FirstDifferenceOutsideSlots(byte[] before, byte[] after, IEnumerable<int> slotOffsets)
        {
            if (before.Length != after.Length) return Math.Min(before.Length, after.Length);

            var slots = new List<int>(new SortedSet<int>(slotOffsets));
            int next = 0;
            int position = 0;
            while (position < before.Length)
            {
                while (next < slots.Count && slots[next] < position) next++; // overlapping entry: already covered
                if (next < slots.Count && position == slots[next])
                {
                    position += SlotSize; // inside a changed slot: differences are expected
                    next++;
                    continue;
                }

                int until = next < slots.Count ? Math.Min(slots[next], before.Length) : before.Length;
                for (; position < until; position++)
                    if (before[position] != after[position]) return position;
            }

            return -1;
        }

        private static bool SlotMatches(byte[] file, PathField field)
        {
            if (field.Offset < 0 || field.Offset + SlotSize > file.Length || field.Length != SlotSize) return false;
            for (int i = 0; i < field.RawBytes.Length; i++)
                if (file[field.Offset + i] != field.RawBytes[i]) return false;
            return field.RawBytes.Length == SlotSize || file[field.Offset + field.RawBytes.Length] == 0;
        }

        private static bool StartsWith(byte[] bytes, string text)
        {
            if (bytes.Length < text.Length) return false;
            for (int i = 0; i < text.Length; i++)
                if (bytes[i] != (byte)text[i]) return false;
            return true;
        }

        private void Fail(ProblemCode code, string detail)
        {
            LoadProblem = Problem.Error(code, FilePath, detail);
        }

        private sealed class PastTheEndException : Exception
        {
            public PastTheEndException(string message) : base(message)
            {
            }
        }

        /// <summary>Moves through the bytes, refusing to go past the end or to accept a negative count.</summary>
        private sealed class Reader
        {
            private readonly byte[] _bytes;
            private long _position;

            public Reader(byte[] bytes)
            {
                _bytes = bytes;
            }

            public int Position => (int)_position;

            public long Remaining => _bytes.Length - _position;

            public void Skip(long count)
            {
                if (count < 0 || count > Remaining)
                    throw new PastTheEndException("the layout runs past the end of the file, at position " + _position);
                _position += count;
            }

            public int Byte()
            {
                Skip(1);
                return _bytes[_position - 1];
            }

            /// <summary>A 4-byte count. A negative count means the file is not what it seems.</summary>
            public long Count(bool allowNegative = false)
            {
                Skip(4);
                int value = BitConverter.ToInt32(_bytes, (int)_position - 4);
                if (value < 0 && !allowNegative)
                    throw new PastTheEndException("a negative count, at position " + (_position - 4));
                return value;
            }

            /// <summary>Text with a 1-byte length in front. Pass null to skip it without reading.</summary>
            public string ShortText(Encoding encoding)
            {
                int length = Byte();
                Skip(length);
                return encoding == null ? null : encoding.GetString(_bytes, (int)_position - length, length);
            }

            /// <summary>Text in a fixed-size field, ending at the first zero byte.</summary>
            public string FixedText(int size, Encoding encoding)
            {
                Skip(size);
                int start = (int)_position - size;
                int end = Array.IndexOf(_bytes, (byte)0, start, size);
                return encoding.GetString(_bytes, start, (end < 0 ? start + size : end) - start);
            }
        }
    }
}
