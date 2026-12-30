using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MmdPathUpdater.Text
{
    /// <summary>
    /// Every piece of text the user can read: labels, tooltips, Help, and the message
    /// for each problem. One table per language (Strings.En.cs, Strings.ZhTw.cs, Strings.Ja.cs).
    ///
    /// To add a language, write one more table and list it in <see cref="Languages"/>.
    /// A test fails if any table lacks a text that another one has.
    /// </summary>
    public static partial class Strings
    {
        public const string English = "en";
        public const string TraditionalChinese = "zh-TW";
        public const string Japanese = "ja";

        /// <summary>The setting that means "use the language of Windows".</summary>
        public const string FollowWindows = "auto";

        public static readonly string[] Languages = { English, TraditionalChinese, Japanese };

        /// <summary>The Help topics, in the order they are listed. Texts are "Help.&lt;topic&gt;.Title" and ".Text".</summary>
        public static readonly string[] HelpTopics =
        {
            "QuickStart", "Marks", "Rules", "Search", "Messages", "Backups", "Credits", "Limits", "Report", "About",
        };

        private static readonly Dictionary<string, Dictionary<string, string>> Tables =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                { English, En() },
                { TraditionalChinese, ZhTw() },
                { Japanese, Ja() },
            };

        private static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.Ordinal);
        private static Dictionary<string, string> _table = Tables[English];

        /// <summary>The language in use: "en", "zh-TW" or "ja".</summary>
        public static string Language { get; private set; } = English;

        /// <summary>Raised after the language has changed, so open screens can redraw their text.</summary>
        public static event Action Changed;

        /// <summary>
        /// Turns the language setting into a language. "auto" (or anything unknown) follows
        /// Windows: Traditional Chinese for any Chinese Windows, Japanese for a Japanese
        /// one, English otherwise.
        /// </summary>
        public static string Resolve(string setting, CultureInfo windows = null)
        {
            foreach (string language in Languages)
                if (string.Equals(language, setting, StringComparison.OrdinalIgnoreCase)) return language;

            string name = (windows ?? CultureInfo.CurrentUICulture).Name;
            if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return TraditionalChinese;
            return name.StartsWith("ja", StringComparison.OrdinalIgnoreCase) ? Japanese : English;
        }

        public static void Use(string setting, CultureInfo windows = null)
        {
            string language = Resolve(setting, windows);
            _table = Tables[language];
            Language = language;
            Changed?.Invoke();
        }

        /// <summary>The name of a language, written in that language.</summary>
        public static string NameOf(string language)
        {
            if (string.Equals(language, TraditionalChinese, StringComparison.OrdinalIgnoreCase)) return "繁體中文";
            return string.Equals(language, Japanese, StringComparison.OrdinalIgnoreCase) ? "日本語" : "English";
        }

        /// <summary>
        /// The text for a key, with values filled in. Falls back to English, and then to
        /// the key itself, so a missing text shows up on screen instead of crashing.
        /// </summary>
        public static string Get(string key, params object[] values)
        {
            if (!_table.TryGetValue(key, out string text) && !Tables[English].TryGetValue(key, out text))
            {
                lock (Missing) Missing.Add(key);
                return key;
            }

            return Fill(text, values);
        }

        /// <summary>
        /// Fills values into a text. {0}, {1}... are the values themselves. A language that
        /// has different words for one and for many writes {0|file|files}: the first word
        /// when value 0 is exactly one, the second otherwise ("1 file", "3 files").
        /// A text that cannot be filled in is shown as it is, never a crash.
        /// </summary>
        public static string Fill(string text, params object[] values)
        {
            if (string.IsNullOrEmpty(text) || values == null || values.Length == 0) return text ?? "";
            try
            {
                if (text.IndexOf('|') >= 0)
                {
                    text = OneOrMany.Replace(text, match =>
                    {
                        int index = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                        bool one = index < values.Length && IsOne(values[index]);
                        return match.Groups[one ? 2 : 3].Value;
                    });
                }

                return string.Format(CultureInfo.CurrentCulture, text, values);
            }
            catch (FormatException)
            {
                return text;
            }
            catch (OverflowException)
            {
                return text;
            }
        }

        private static readonly Regex OneOrMany = new Regex(@"\{(\d{1,3})\|([^{}|]*)\|([^{}|]*)\}", RegexOptions.CultureInvariant);

        private static bool IsOne(object value)
        {
            switch (value)
            {
                case int number: return number == 1;
                case long number: return number == 1;
                case short number: return number == 1;
                case byte number: return number == 1;
                default: return false;
            }
        }

        public static bool Has(string key) => _table.ContainsKey(key) || Tables[English].ContainsKey(key);

        /// <summary>The text for a value such as RowStatus.Missing or PathKind.Model.</summary>
        public static string Of(Enum value) => Get(value.GetType().Name + "." + value);

        /// <summary>What to tell the user about a problem: one plain sentence.</summary>
        public static string Say(Problem problem) => Get("Problem." + problem.Code, problem.Values);

        /// <summary>What the user can do about a problem.</summary>
        public static string WhatToDo(Problem problem) => Get("Problem." + problem.Code + ".Do", problem.Values);

        public static string HelpTitle(string topic) => Get("Help." + topic + ".Title");

        /// <summary>The text of a Help topic. Two topics are put together from other texts so nothing is written twice.</summary>
        public static string HelpText(string topic)
        {
            if (topic == "Messages") return MessagesHelp();
            if (topic == "About") return AboutHelp();
            return Get("Help." + topic + ".Text");
        }

        /// <summary>Keys that were asked for but exist in no table. Only read by a test.</summary>
        public static List<string> MissingKeys()
        {
            lock (Missing) return new List<string>(Missing);
        }

        /// <summary>A whole table, for tests.</summary>
        public static IReadOnlyDictionary<string, string> Table(string language) => Tables[language];

        /// <summary>"Messages and what to do": every message the program can show, from the same texts it uses.</summary>
        private static string MessagesHelp()
        {
            var text = new StringBuilder();
            text.AppendLine(Get("Help.Messages.Text"));
            foreach (ProblemCode code in Enum.GetValues(typeof(ProblemCode)))
            {
                text.AppendLine();
                text.AppendLine(Get("Problem." + code, "..."));
                text.AppendLine("    " + Get("Common.WhatToDo", Get("Problem." + code + ".Do", "...")));
            }

            return text.ToString();
        }

        private static string AboutHelp()
        {
            var text = new StringBuilder();
            text.AppendLine(Get("Help.About.Text", AppInfo.Name, AppInfo.Version,
                AppInfo.Author, AppInfo.AuthorOnGitHub, AppInfo.AuthorOnX));
            text.AppendLine();
            text.AppendLine(Get("About.Credits"));
            foreach (string credit in AppInfo.Credits) text.AppendLine("    " + credit);
            return text.ToString();
        }
    }
}
