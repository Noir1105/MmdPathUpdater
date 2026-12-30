using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using MmdPathUpdater.Paths;

namespace MmdPathUpdater.Formats
{
    /// <summary>One item in MMD Credit Manager's list: a folder, and who made what is in it.</summary>
    public sealed class CreditEntry
    {
        internal int Start, End;             // the whole entry, from "<" to ">"
        internal int PathStart, PathEnd;     // what stands between <Path> and </Path>
        internal int NameStart = -1, NameEnd = -1;
        internal int TypeStart = -1, TypeEnd = -1;

        /// <summary>The folder, as it is written down: a full location, or one relative to the MMD folder.</summary>
        public string Path { get; internal set; } = "";

        public string Name { get; internal set; } = "";

        /// <summary>What kind of item it is. In a .mcmp file: the folder right above the item.</summary>
        public string Type { get; internal set; } = "";

        public string Author { get; internal set; } = "";

        public string Id { get; internal set; } = "";
    }

    /// <summary>
    /// The list of MMD Credit Manager (by もも), kept in "DataBase.xml" next to that program.
    /// The format was learned from its readme and from a file
    /// it had written; the readme allows changing the file by hand.
    ///
    ///   Read    contents --> plain UTF-8? --> root "ArrayOfDataBase" holding only "DataBase"? --> entries
    ///                        anything else --> null: the file is left alone
    ///   Copy    the entry's own text, with another folder (and, if need be, name) in it
    ///   Build   the original text, minus the entries to remove, plus the copies after the last one
    ///   Check   reads the result and compares it with the original, entry by entry
    ///
    /// Its project files (.mcmp) are built the same way, with other names for things, and one
    /// entry for each item of a video. There an entry does not get a copy: it is the item, so
    /// Replace puts the new folder into it.
    ///
    /// Entries are cut and copied as text, never written anew. So whatever this program does
    /// not know about stays, and what is not meant to change does not, down to the last blank.
    /// </summary>
    public sealed class CreditDatabase
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true); // refuses what is not UTF-8

        private string _text;
        private readonly bool _isProject; // a .mcmp file, not the database
        private readonly string _root, _item, _name;
        private bool _mark; // the file starts with the mark some programs put in front of UTF-8

        private CreditDatabase(bool isProject)
        {
            _isProject = isProject;
            _root = isProject ? "ArrayOfEMMData" : "ArrayOfDataBase";
            _item = isProject ? "EMMData" : "DataBase";
            _name = isProject ? "FileName" : "Name";
        }

        public List<CreditEntry> Entries { get; } = new List<CreditEntry>();

        /// <summary>Reads the database. Null when it is not exactly the kind of file that is expected.</summary>
        public static CreditDatabase Read(byte[] bytes) => Read(bytes, false);

        /// <summary>Reads a project file of MMD Credit Manager (.mcmp). Null when it is not one.</summary>
        public static CreditDatabase ReadProject(byte[] bytes) => Read(bytes, true);

        private static CreditDatabase Read(byte[] bytes, bool isProject)
        {
            if (bytes == null) return null;
            try
            {
                var list = new CreditDatabase(isProject) { _mark = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF };
                int skip = list._mark ? 3 : 0;
                list._text = Utf8.GetString(bytes, skip, bytes.Length - skip);
                return list.FindEntries() ? list : null;
            }
            catch (Exception ex) when (ex is XmlException || ex is ArgumentException || ex is OutOfMemoryException)
            {
                return null;
            }
        }

        private bool FindEntries()
        {
            List<int> lines = LineStarts(_text);
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using (var text = new StringReader(_text))
            using (XmlReader reader = XmlReader.Create(text, settings))
            {
                var place = (IXmlLineInfo)reader;
                int Here() => lines[place.LineNumber - 1] + place.LinePosition - 1;

                CreditEntry entry = null;
                string field = null;
                int fieldStart = 0;
                var value = new StringBuilder();
                var seen = new HashSet<string>();

                while (reader.Read())
                {
                    switch (reader.NodeType)
                    {
                        case XmlNodeType.XmlDeclaration:
                            string encoding = reader.GetAttribute("encoding");
                            if (encoding != null && !encoding.Equals("utf-8", StringComparison.OrdinalIgnoreCase)) return false;
                            break;

                        case XmlNodeType.Element:
                            int name = Here();
                            if (_text[name - 1] != '<' || string.CompareOrdinal(_text, name, reader.Name, 0, reader.Name.Length) != 0) return false;

                            if (reader.Depth == 0)
                            {
                                if (reader.Name != _root) return false;
                            }
                            else if (reader.Depth == 1)
                            {
                                if (reader.Name != _item || reader.IsEmptyElement) return false;
                                entry = new CreditEntry { Start = name - 1 };
                                seen.Clear();
                            }
                            else if (reader.Depth == 2)
                            {
                                field = reader.Name;
                                if (!seen.Add(field)) return false; // the same field twice: which one counts?
                                if (reader.IsEmptyElement)
                                {
                                    field = null;
                                    break;
                                }

                                if (reader.HasAttributes && (field == "Path" || field == _name || (_isProject && field == "Type"))) return false;
                                fieldStart = _text.IndexOf('>', name) + 1;
                                value.Clear();
                            }

                            break;

                        case XmlNodeType.Text:
                        case XmlNodeType.CDATA:
                        case XmlNodeType.Whitespace:
                        case XmlNodeType.SignificantWhitespace:
                            if (reader.Depth == 3) value.Append(reader.Value);
                            break;

                        case XmlNodeType.EndElement:
                            int end = Here();
                            if (_text[end - 1] != '/' || _text[end - 2] != '<') return false;
                            if (reader.Depth == 2 && field != null)
                            {
                                Keep(entry, field, value.ToString(), fieldStart, end - 2);
                                field = null;
                            }
                            else if (reader.Depth == 1)
                            {
                                entry.End = _text.IndexOf('>', end) + 1;
                                Entries.Add(entry);
                            }

                            break;
                    }
                }
            }

            return true;
        }

        private void Keep(CreditEntry entry, string field, string value, int start, int end)
        {
            if (field == _name)
            {
                entry.Name = value;
                entry.NameStart = start;
                entry.NameEnd = end;
                return;
            }

            switch (field)
            {
                case "Path":
                    entry.Path = value;
                    entry.PathStart = start;
                    entry.PathEnd = end;
                    break;
                case "Type":
                    entry.Type = value;
                    entry.TypeStart = start;
                    entry.TypeEnd = end;
                    break;
                case "Author":
                    entry.Author = value;
                    break;
                case "ID":
                    entry.Id = value;
                    break;
            }
        }

        private static List<int> LineStarts(string text)
        {
            var starts = new List<int> { 0 };
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n' || (text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n'))) starts.Add(i + 1);
            }

            return starts;
        }

        private string TextOf(CreditEntry entry) => _text.Substring(entry.Start, entry.End - entry.Start);

        /// <summary>
        /// The text of an entry for the same item in another folder: everything as it was, author
        /// and ID included. The name is the end of the location in this program's lists, so it is
        /// brought up to date when it no longer is; a name the user made up stays.
        /// </summary>
        public string Copy(CreditEntry entry, string newPath)
        {
            string name = NameFor(entry, newPath), type = TypeFor(entry, newPath);
            var puts = new List<Tuple<int, int, string>> { Tuple.Create(entry.PathStart, entry.PathEnd, newPath) };
            if (name != entry.Name && entry.NameStart >= 0) puts.Add(Tuple.Create(entry.NameStart, entry.NameEnd, name));
            if (type != entry.Type && entry.TypeStart >= 0) puts.Add(Tuple.Create(entry.TypeStart, entry.TypeEnd, type));

            // The last one first, so that the places of the others stay right.
            string text = TextOf(entry);
            foreach (Tuple<int, int, string> put in puts.OrderByDescending(p => p.Item1))
                text = text.Substring(0, put.Item1 - entry.Start) + Escape(put.Item3) + text.Substring(put.Item2 - entry.Start);
            return text;
        }

        private static string NameFor(CreditEntry entry, string newPath)
        {
            string[] name = PathText.Split(entry.Name);
            if (name.Length == 0) return entry.Name;

            string[] old = PathText.Split(entry.Path), now = PathText.Split(newPath);
            if (PathText.MatchingTrailingParts(name, old) < name.Length) return entry.Name; // the user's own name for it
            if (PathText.MatchingTrailingParts(name, now) == name.Length) return entry.Name; // still right
            return PathText.Join(now.Skip(Math.Max(0, now.Length - name.Length)));
        }

        /// <summary>In a .mcmp file the type is the folder right above the item, so it follows when that has another name now.</summary>
        private string TypeFor(CreditEntry entry, string newPath)
        {
            string[] name = PathText.Split(entry.Name), old = PathText.Split(entry.Path), now = PathText.Split(newPath);
            int above = old.Length - name.Length - 1, aboveNow = now.Length - name.Length - 1;
            if (!_isProject || name.Length == 0 || above < 1 || aboveNow < 1) return entry.Type;
            bool follows = PathText.MatchingTrailingParts(name, old) == name.Length
                           && string.Equals(old[above], entry.Type, StringComparison.OrdinalIgnoreCase)
                           && !string.Equals(now[aboveNow], entry.Type, StringComparison.OrdinalIgnoreCase);
            return follows ? now[aboveNow] : entry.Type;
        }

        private static string Escape(string value) => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

        /// <summary>The whole new file. Null when a location has characters such a file cannot hold.</summary>
        public byte[] Build(ICollection<CreditEntry> remove, IReadOnlyList<string> add)
        {
            if (Entries.Count == 0) return null;
            var text = new StringBuilder(_text.Length + 1024);
            int done = 0;
            string gap = "";
            foreach (CreditEntry entry in Entries)
            {
                int start = entry.Start;
                while (start > done && char.IsWhiteSpace(_text[start - 1])) start--; // an entry goes with the line break in front of it
                gap = _text.Substring(start, entry.Start - start);
                text.Append(_text, done, start - done);
                if (!remove.Contains(entry)) text.Append(_text, start, entry.End - start);
                done = entry.End;
            }

            foreach (string copy in add) text.Append(gap).Append(copy);
            text.Append(_text, done, _text.Length - done);
            return Bytes(text.ToString());
        }

        /// <summary>The whole new file, with other text in place of some entries. Null as for Build.</summary>
        public byte[] Replace(IDictionary<CreditEntry, string> changed)
        {
            var text = new StringBuilder(_text.Length + 1024);
            int done = 0;
            foreach (CreditEntry entry in Entries)
            {
                text.Append(_text, done, entry.Start - done);
                text.Append(changed.TryGetValue(entry, out string now) ? now : TextOf(entry));
                done = entry.End;
            }

            text.Append(_text, done, _text.Length - done);
            return Bytes(text.ToString());
        }

        private byte[] Bytes(string text)
        {
            try
            {
                byte[] body = Utf8.GetBytes(text);
                return _mark ? new byte[] { 0xEF, 0xBB, 0xBF }.Concat(body).ToArray() : body;
            }
            catch (EncoderFallbackException)
            {
                return null;
            }
        }

        /// <summary>
        /// Reads a new file and compares it with this one: the entries that stay are the same
        /// text in the same order, the new ones follow, and nothing around them has changed.
        /// Returns what is wrong; nothing when all is well.
        /// </summary>
        public List<string> Check(byte[] changed, ICollection<CreditEntry> remove, IReadOnlyList<string> add)
            => Check(changed, Entries.Where(e => !remove.Contains(e)).Select(TextOf).Concat(add).ToList());

        /// <summary>The same for a file made by <see cref="Replace"/>: only the entries meant to change have.</summary>
        public List<string> Check(byte[] changed, IDictionary<CreditEntry, string> replaced)
            => Check(changed, Entries.Select(e => replaced.TryGetValue(e, out string now) ? now : TextOf(e)).ToList());

        private List<string> Check(byte[] changed, List<string> expected)
        {
            var wrong = new List<string>();
            CreditDatabase now = Read(changed, _isProject);
            if (now == null)
            {
                wrong.Add("the list cannot be read back");
                return wrong;
            }

            List<string> found = now.Entries.Select(now.TextOf).ToList();
            if (expected.Count == 0) wrong.Add("no entry would be left");
            else if (!expected.SequenceEqual(found, StringComparer.Ordinal)) wrong.Add("the entries are not the intended ones");
            else if (Around(this) != Around(now) || now._mark != _mark) wrong.Add("something outside the entries changed");
            return wrong;
        }

        /// <summary>What stands before the first entry and after the last.</summary>
        private static string Around(CreditDatabase list)
            => list._text.Substring(0, list.Entries[0].Start).TrimEnd() + "|" + list._text.Substring(list.Entries[list.Entries.Count - 1].End);
    }
}
