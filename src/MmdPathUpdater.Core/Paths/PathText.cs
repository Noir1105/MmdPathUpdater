using System;
using System.Collections.Generic;

namespace MmdPathUpdater.Paths
{
    /// <summary>
    /// Small helpers for comparing and taking apart file locations as text.
    /// Nothing here looks at the disk. Windows ignores upper/lower case in
    /// locations, so every comparison here does too.
    /// </summary>
    public static class PathText
    {
        /// <summary>
        /// Only these are dropped around a location. Windows allows other blanks, such as the
        /// full-width space of Japanese and Chinese, at the end of a name: they belong to it.
        /// </summary>
        private static readonly char[] Blanks = { ' ', '\t', '\r', '\n' };

        /// <summary>Tidies a location: "/" becomes "\", no surrounding blanks, no trailing "\".</summary>
        public static string Normalize(string location)
        {
            if (string.IsNullOrWhiteSpace(location)) return "";
            string text = location.Trim(Blanks).Replace('/', '\\');
            while (text.Length > 1 && text.EndsWith("\\", StringComparison.Ordinal) && !text.EndsWith(":\\", StringComparison.Ordinal))
                text = text.Substring(0, text.Length - 1).TrimEnd(Blanks); // so that tidying twice changes nothing more
            if (text.Length == 3 && text[1] == ':' && text[2] == '\\') text = text.Substring(0, 2); // "D:\" -> "D:"
            return text;
        }

        /// <summary>
        /// Splits a location into its parts: "D:\Effects\a.fx" gives "D:", "Effects", "a.fx".
        /// A network location keeps its server as the first part: "\\server", "share", ...
        /// </summary>
        public static string[] Split(string location)
        {
            string text = Normalize(location);
            if (text.Length == 0) return new string[0];

            var parts = new List<string>();
            int start = 0;
            if (text.StartsWith("\\\\", StringComparison.Ordinal))
            {
                int end = text.IndexOf('\\', 2);
                if (end < 0) return new[] { text };
                parts.Add(text.Substring(0, end));
                start = end + 1;
            }

            foreach (string part in text.Substring(start).Split('\\'))
                if (part.Length > 0) parts.Add(part);
            return parts.ToArray();
        }

        public static string Join(IEnumerable<string> parts) => string.Join("\\", parts);

        public static string Join(string folder, string rest)
        {
            folder = Normalize(folder);
            rest = Normalize(rest).TrimStart('\\');
            if (folder.Length == 0) return rest;
            return rest.Length == 0 ? folder : folder + "\\" + rest;
        }

        public static bool Same(string a, string b)
            => string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>A form of the location that is equal for locations Windows treats as the same.</summary>
        public static string Key(string location) => Normalize(location).ToUpperInvariant();

        /// <summary>True for "D:\..." and "\\server\share\...". False for "UserFile\Model\a.pmx".</summary>
        public static bool IsFull(string location)
        {
            string text = Normalize(location);
            if (text.StartsWith("\\\\", StringComparison.Ordinal)) return true;
            return text.Length >= 2 && text[1] == ':' && char.IsLetter(text[0]);
        }

        /// <summary>
        /// The part from "UserFile" on, the folder in which MMD keeps files of its own:
        /// "UserFile\Model\a.pmx" for "C:\MMD\UserFile\Model\a.pmx". Null when it is not in there.
        /// </summary>
        public static string FromUserFile(string location)
        {
            string[] parts = Split(location);
            int at = Array.FindIndex(parts, p => string.Equals(p, "UserFile", StringComparison.OrdinalIgnoreCase));
            return at < 0 ? null : string.Join("\\", parts, at, parts.Length - at);
        }

        /// <summary>The last part: the file name with its extension.</summary>
        public static string FileName(string location)
        {
            string[] parts = Split(location);
            return parts.Length == 0 ? "" : parts[parts.Length - 1];
        }

        /// <summary>The extension in lower case, with its dot: ".pmx". Empty if there is none.</summary>
        public static string Extension(string location)
        {
            string name = FileName(location);
            int dot = name.LastIndexOf('.');
            return dot < 0 ? "" : name.Substring(dot).ToLowerInvariant();
        }

        /// <summary>The folder part: everything before the file name.</summary>
        public static string Folder(string location)
        {
            string[] parts = Split(location);
            if (parts.Length <= 1) return "";
            return string.Join("\\", parts, 0, parts.Length - 1);
        }

        /// <summary>True when a file is in this folder, at any depth.</summary>
        public static bool IsInside(string file, string folder)
        {
            string top = Key(folder);
            return top.Length > 0 && Key(file).StartsWith(top + "\\", StringComparison.Ordinal);
        }

        /// <summary>How a folder is shown to people: a bare drive gets its backslash back ("D:\").</summary>
        public static string Display(string folder)
        {
            string text = Normalize(folder);
            return text.Length == 2 && text[1] == ':' ? text + "\\" : text;
        }

        /// <summary>How many parts match, counting from the right-hand end.</summary>
        public static int MatchingTrailingParts(string[] a, string[] b)
        {
            int count = 0;
            while (count < a.Length && count < b.Length
                   && string.Equals(a[a.Length - 1 - count], b[b.Length - 1 - count], StringComparison.OrdinalIgnoreCase))
                count++;
            return count;
        }
    }
}
