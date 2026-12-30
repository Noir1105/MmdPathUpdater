using System;
using System.Collections.Generic;
using System.Reflection;

namespace MmdPathUpdater.Text
{
    /// <summary>
    /// What the program is: its name, version and where it comes from. Shown on the
    /// About page and written at the top of the log file.
    ///
    /// The version number lives in one place only, Directory.Build.props.
    /// It is read back here from the built program.
    /// </summary>
    public static class AppInfo
    {
        public const string Name = "MMD Path Updater";

        /// <summary>The author, by the name to be credited with. The same in every language.</summary>
        public const string Author = "Noir\u30ce\u30ef\u30fc\u30eb"; // Noirノワール

        public const string AuthorOnGitHub = "Noir1105";

        public const string AuthorOnX = "@noir__1105";

        /// <summary>The licence the program is given out under. The text is in LICENSE.</summary>
        public static readonly string Licence = "MIT + Commons Clause";

        /// <summary>The public project page. When it is empty, About hides the link.</summary>
        public static readonly string ProjectPage = "https://github.com/Noir1105/MmdPathUpdater";

        /// <summary>The form for reporting a problem.</summary>
        public const string ReportForm =
            "https://docs.google.com/forms/d/e/1FAIpQLScwcBpN-e92fh8-AaAwT_3qrxjZmqna8MCzoIvkFiKW04sKyw/viewform";

        /// <summary>
        /// Where GitHub names the newest release of the project page. Drafts and pre-releases are not
        /// counted. When it is empty, nothing in the program offers to look for a new version.
        /// </summary>
        public static readonly string LatestReleaseAddress = "https://api.github.com/repos/Noir1105/MmdPathUpdater/releases/latest";

        public static string Version { get; } = ReadVersion();

        public static bool HasProjectPage => ProjectPage.Length > 0;

        public static bool CanCheckForUpdates => LatestReleaseAddress.Length > 0;

        /// <summary>
        /// The authors whose published work the file formats were learned from. Names are
        /// the same in every language. Details are in THIRD-PARTY-NOTICES.md.
        /// </summary>
        public static readonly string[] Credits =
        {
            "MikuMikuDance - 樋口優 (Yu Higuchi)",
            "MikuMikuEffect - 舞力介入P",
            "nanoem - hkrn",
            "Scallion - paralleltree",
            "pmm-editor, PmmFileManager - hatoghx",
            "mmd-anim - yohawing",
            "pmm_fixer - yryo-1969",
            "MikuDanceStudio - jstzwj",
            "MikuMikuMethods - Inwerwm",
            "mmd-mcp - BeamManP",
            "mmd-preflight - Elaistra",
            "CreditListGenerator - hyyisasleep",
            "ReplacePathPMM - MogMogEatingNow",
            "pmmConverter - 柊ゲオルク",
            "PmmSplitter - 極北P",
            "Pmm Path Manager - 派戸",
            "MMD Credit Helper - ぺんぎん",
            "PMMLookupper - LNSEAB",
            "MMD Credit Manager - もも",
        };

        /// <summary>
        /// True when <paramref name="candidate"/> is a later version than <paramref name="current"/>.
        /// Understands "1.2.3", "v1.2.3" and "1.2.3-beta"; anything it cannot read is "not newer".
        /// </summary>
        public static bool IsNewer(string candidate, string current)
        {
            int[] a = Numbers(candidate);
            int[] b = Numbers(current);
            if (a == null || b == null) return false;

            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                int left = i < a.Length ? a[i] : 0;
                int right = i < b.Length ? b[i] : 0;
                if (left != right) return left > right;
            }

            return false;
        }

        private static int[] Numbers(string version)
        {
            if (string.IsNullOrWhiteSpace(version)) return null;
            string text = version.Trim().TrimStart('v', 'V');
            int cut = text.IndexOfAny(new[] { '-', '+', ' ' });
            if (cut >= 0) text = text.Substring(0, cut);

            var numbers = new List<int>();
            foreach (string part in text.Split('.'))
            {
                if (!int.TryParse(part, out int number) || number < 0) return null;
                numbers.Add(number);
            }

            return numbers.Count == 0 ? null : numbers.ToArray();
        }

        private static string ReadVersion()
        {
            Assembly assembly = typeof(AppInfo).Assembly;
            string text = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                          ?? assembly.GetName().Version.ToString(3);

            // The build may add "+<revision>" after the number; that part is not for people.
            int plus = text.IndexOf('+');
            return plus >= 0 ? text.Substring(0, plus) : text;
        }
    }
}
