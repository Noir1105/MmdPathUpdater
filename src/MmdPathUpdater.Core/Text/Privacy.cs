using System;
using System.IO;
using System.Text.RegularExpressions;

namespace MmdPathUpdater.Text
{
    /// <summary>
    /// Takes the user's Windows name out of text that is meant for a problem report.
    /// The name is in every location under C:\Users, so it would otherwise be in most
    /// logs without the user noticing. Project and folder names stay: they are what a
    /// report is about, and Help says so.
    /// </summary>
    public static class Privacy
    {
        public const string Hidden = "***";

        // C:\Users\<somebody>: up to the next "\", or the first word when no "\" follows.
        private static readonly Regex UserFolder = new Regex(
            @"(?<=\b[a-z]:\\users\\)(?!public(?:\\|\b))(?:[^\\:*?""<>|\r\n]+(?=\\)|[^\\:*?""<>|\s]+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Clean(string text)
        {
            string folder = "";
            try
            {
                // Often not the same as the name: Windows shortens it, or it was changed later.
                folder = Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is PlatformNotSupportedException)
            {
                // the name alone will have to do
            }

            return Clean(text, Environment.UserName, folder);
        }

        /// <param name="names">Names to hide wherever a file or folder is called that.</param>
        public static string Clean(string text, params string[] names)
        {
            if (string.IsNullOrEmpty(text)) return "";

            foreach (string name in names)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                text = Regex.Replace(text, @"(?<=\\)" + Regex.Escape(name) + @"(?![\p{L}\p{N}])", Hidden,
                                     RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            }

            return UserFolder.Replace(text, Hidden);
        }
    }
}
