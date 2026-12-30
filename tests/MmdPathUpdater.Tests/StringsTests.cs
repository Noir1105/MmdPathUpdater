using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The language in use is one setting for the whole program. Tests that change it,
    /// or that read text in "the current language", take turns instead of running side by side.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public class LanguageCollection
    {
        public const string Name = "Language";
    }

    /// <summary>
    /// The text tables: every language says everything, every problem has a sentence
    /// and a "what to do", and nothing a person reads has a gap or a technical word in it.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class StringsTests : IDisposable
    {
        /// <summary>A blank to fill in, such as {0}; or a word that depends on a value, such as {0|file|files}.</summary>
        private static readonly Regex Blank = new Regex(@"\{(\d+)(?:[,:][^{}]*)?\}|\{(\d+)\|[^{}|]*\|[^{}|]*\}");

        /// <summary>Words that belong in a log file, not in front of a person.</summary>
        private static readonly Regex TechnicalWord = new Regex(
            @"exception|stack trace|\bbytes?\b|\bhash|checksum|fingerprint|journal|encoding|0x[0-9a-f]|\bnull\b|binary|registry|\bANSI\b|Shift.?JIS|\bJSON\b",
            RegexOptions.IgnoreCase);

        private static readonly string[] TechnicalWordsInChinese =
        {
            "位元組", "例外", "編碼", "雜湊", "登錄檔", "二進位", "堆疊",
        };

        private static readonly string[] TechnicalWordsInJapanese =
        {
            "バイト", "例外", "エンコード", "文字コード", "ハッシュ", "レジストリ", "バイナリ", "スタック", "ジャーナル",
        };

        /// <summary>The problems whose sentence has a blank, and what goes in it.</summary>
        private static readonly Dictionary<ProblemCode, object> BlankValues = new Dictionary<ProblemCode, object>
        {
            { ProblemCode.UnsupportedCharacters, "한" },
            { ProblemCode.NotPutBackOnServer, @"\\nas\MMD\_MmdPathUpdater_backup\2026-12-27 15.30.12\dance.pmm" },
            { ProblemCode.PutBackFailed, @"C:\Projects\_MmdPathUpdater_backup\2026-12-27 15.30.12\dance.pmm" },
            { ProblemCode.NotChecked, @"C:\Projects\_MmdPathUpdater_backup\2026-12-27 15.30.12\dance.pmm" },
            { ProblemCode.StillMissing, 3 },
        };

        public void Dispose() => Strings.Use(Strings.English);

        public static IEnumerable<object[]> Languages() => Strings.Languages.Select(l => new object[] { l });

        private static SortedSet<int> BlanksIn(string text)
            => new SortedSet<int>(Blank.Matches(text).Cast<Match>()
                .Select(m => int.Parse(m.Groups[m.Groups[1].Success ? 1 : 2].Value)));

        // ---- The tables ----------------------------------------------------------------

        [Fact]
        public void Every_language_has_every_text()
        {
            var english = new SortedSet<string>(Strings.Table(Strings.English).Keys, StringComparer.Ordinal);
            Assert.NotEmpty(english);

            foreach (string language in Strings.Languages)
            {
                var keys = new SortedSet<string>(Strings.Table(language).Keys, StringComparer.Ordinal);
                Assert.True(english.SetEquals(keys),
                    language + " lacks: " + string.Join(", ", english.Except(keys))
                    + " | has extra: " + string.Join(", ", keys.Except(english)));
            }
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void No_text_is_empty(string language)
        {
            foreach (KeyValuePair<string, string> text in Strings.Table(language))
                Assert.False(string.IsNullOrWhiteSpace(text.Value), language + ": " + text.Key + " is empty");
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void Every_text_has_the_same_blanks_as_the_English_one_and_no_stray_braces(string language)
        {
            IReadOnlyDictionary<string, string> english = Strings.Table(Strings.English);

            foreach (KeyValuePair<string, string> text in Strings.Table(language))
            {
                // A text is often shown without filling anything in, so a stray brace would be seen as it is.
                string withoutBlanks = Blank.Replace(text.Value, "");
                Assert.False(withoutBlanks.Contains("{") || withoutBlanks.Contains("}"),
                    language + ": " + text.Key + " has a brace that is not a blank");

                SortedSet<int> blanks = BlanksIn(text.Value);
                Assert.True(blanks.SetEquals(BlanksIn(english[text.Key])),
                    language + ": " + text.Key + " does not fill in the same values as English");

                // Blanks are numbered from 0 without gaps, so filling them in can never fail.
                Assert.True(blanks.Count == 0 || blanks.Max == blanks.Count - 1, language + ": " + text.Key + " skips a number");
                object[] values = Enumerable.Range(0, blanks.Count).Select(i => (object)("v" + i)).ToArray();
                string filled = Strings.Fill(text.Value, values);
                Assert.DoesNotContain("{", filled);
                if (blanks.Count > 0) Assert.Contains("v0", filled);   // really filled in, not handed back as it was
            }
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void Every_language_is_really_translated_and_English_is_really_English(string language)
        {
            var cjk = new Regex("[\u3400-\u9fff]");
            var japanese = new Regex("[\u3040-\u30ff\u3400-\u9fff]");
            var kana = new Regex("[\u3040-\u30ff]");
            foreach (KeyValuePair<string, string> text in Strings.Table(language))
            {
                if (text.Value == "MMD Credit Manager") continue; // the name of a program

                if (language == Strings.TraditionalChinese)
                {
                    // "PMM" and "EMM" are names and stay as they are.
                    if (text.Key.StartsWith("ProjectType.", StringComparison.Ordinal)) continue;
                    Assert.True(cjk.IsMatch(text.Value), text.Key + " is not translated");
                    Assert.False(kana.IsMatch(text.Value), text.Key + " has Japanese text in the Chinese table");
                }
                else if (language == Strings.Japanese)
                {
                    if (text.Key.StartsWith("ProjectType.", StringComparison.Ordinal) || text.Key == "Common.OK") continue;
                    Assert.True(japanese.IsMatch(text.Value), text.Key + " is not translated");
                }
                else if (text.Key != "Help.About.Text")
                {
                    // The About text names two Japanese authors as they write their own names.
                    Assert.False(cjk.IsMatch(text.Value), text.Key + " has Chinese or Japanese text in the English table");
                }
            }
        }

        [Fact]
        public void Nothing_a_person_reads_uses_a_technical_word()
        {
            foreach (KeyValuePair<string, string> text in Strings.Table(Strings.English))
            {
                Match word = TechnicalWord.Match(text.Value);
                Assert.False(word.Success, text.Key + " says \"" + word.Value + "\"");
            }

            foreach (KeyValuePair<string, string> text in Strings.Table(Strings.TraditionalChinese))
            {
                foreach (string word in TechnicalWordsInChinese)
                    Assert.False(text.Value.Contains(word), text.Key + " says \"" + word + "\"");
            }

            foreach (KeyValuePair<string, string> text in Strings.Table(Strings.Japanese))
            {
                foreach (string word in TechnicalWordsInJapanese)
                    Assert.False(text.Value.Contains(word), text.Key + " says \"" + word + "\"");
            }
        }

        /// <summary>Buttons, tabs and settings that a text sends the reader to, in 「 」, must be called that on the screen (here, on the form, or in Explorer).</summary>
        [Fact]
        public void The_Japanese_texts_call_every_button_by_its_name()
        {
            IReadOnlyDictionary<string, string> table = Strings.Table(Strings.Japanese);
            var names = new HashSet<string>(table.Values.Select(v => v.TrimEnd('.')));
            names.UnionWith(new[] { "移動ルール", "_MmdPathUpdater_backup", "バージョン", "ログ", "ネットワーク ドライブの割り当て", "{0}", "{1}", "素材フォルダ" });
            names.Add(table["Settings.Language.Auto"].Replace("（{0}）", ""));
            names.Add(table["Settings.CodePage.Auto"].Replace("（{0}）", ""));

            foreach (KeyValuePair<string, string> text in table)
                foreach (Match quoted in Regex.Matches(text.Value, "「([^」]+)」"))
                    Assert.True(names.Contains(quoted.Groups[1].Value.TrimEnd('.')), text.Key + " mentions " + quoted.Value + ", which is nowhere on the screen");
        }

        // ---- Problems ------------------------------------------------------------------

        [Theory]
        [MemberData(nameof(Languages))]
        public void Every_problem_has_a_sentence_and_what_to_do(string language)
        {
            Strings.Use(language);

            foreach (ProblemCode code in Enum.GetValues(typeof(ProblemCode)))
            {
                var values = BlankValues.TryGetValue(code, out object value) ? new[] { value } : new object[0];
                var problem = new Problem(code, Severity.Error, @"C:\Projects\dance.pmm", "technical detail", values);

                string sentence = Strings.Say(problem);
                string action = Strings.WhatToDo(problem);

                Assert.False(string.IsNullOrWhiteSpace(sentence), code + " has no sentence");
                Assert.False(string.IsNullOrWhiteSpace(action), code + " has no what-to-do");
                Assert.False(sentence.StartsWith("Problem.", StringComparison.Ordinal), code + " has no sentence in " + language);
                Assert.False(action.StartsWith("Problem.", StringComparison.Ordinal), code + " has no what-to-do in " + language);

                // Nothing left to fill in, no code name, no technical detail.
                Assert.DoesNotContain("{", sentence + action);
                Assert.DoesNotContain("technical detail", sentence + action);
                Assert.DoesNotContain(code.ToString(), sentence + action);

                if (values.Length == 1) Assert.Contains(Convert.ToString(values[0], CultureInfo.CurrentCulture), sentence + action);
            }
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void Only_the_problems_that_carry_a_value_have_a_blank(string language)
        {
            // Everywhere else a problem is raised without values, so a blank would be shown as "{0}".
            foreach (ProblemCode code in Enum.GetValues(typeof(ProblemCode)))
            {
                string both = Strings.Table(language)["Problem." + code] + Strings.Table(language)["Problem." + code + ".Do"];
                int expected = BlankValues.ContainsKey(code) ? 1 : 0;
                Assert.True(BlanksIn(both).Count == expected, language + ": Problem." + code + " should have " + expected + " blank(s)");
            }
        }

        [Fact]
        public void A_problem_raised_without_its_value_is_still_shown_not_a_crash()
        {
            var problem = Problem.Error(ProblemCode.UnsupportedCharacters, @"C:\a.pmx"); // the value was forgotten
            Assert.False(string.IsNullOrWhiteSpace(Strings.Say(problem)));
        }

        // ---- Names for values, questions and Help ---------------------------------------

        [Theory]
        [MemberData(nameof(Languages))]
        public void Everything_shown_in_a_list_has_a_name(string language)
        {
            Type[] shown =
            {
                typeof(ProjectType), typeof(PathKind), typeof(RowStatus), typeof(FixedBy),
                typeof(RuleSource), typeof(FileState), typeof(ApplyOutcome),
            };

            Strings.Use(language);
            foreach (Type type in shown)
            {
                foreach (Enum value in Enum.GetValues(type))
                {
                    Assert.True(Strings.Table(language).ContainsKey(type.Name + "." + value), language + " has no name for " + type.Name + "." + value);
                    Assert.False(Strings.Of(value).StartsWith(type.Name + ".", StringComparison.Ordinal));
                }
            }
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void Every_question_that_can_be_switched_off_has_a_name_in_Settings(string language)
        {
            foreach (string question in Questions.All)
                Assert.True(Strings.Table(language).ContainsKey("Question." + question), language + " has no name for the question " + question);

            // The three questions asked in a box of their own also have a title, a text and a button.
            foreach (string question in new[] { Questions.Undo, Questions.RemoveProject, Questions.DeleteRule })
            {
                foreach (string part in new[] { ".Title", ".Text", ".Go" })
                    Assert.True(Strings.Table(language).ContainsKey("Confirm." + question + part), language + " lacks Confirm." + question + part);
            }
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void Every_Help_topic_has_a_title_and_text(string language)
        {
            Strings.Use(language);

            foreach (string topic in Strings.HelpTopics)
            {
                Assert.True(Strings.Table(language).ContainsKey("Help." + topic + ".Title"), topic);
                Assert.True(Strings.Table(language).ContainsKey("Help." + topic + ".Text"), topic);

                string text = Strings.HelpText(topic);
                Assert.True(text.Trim().Length > 40, language + ": Help topic " + topic + " is too short to help");
                Assert.DoesNotContain("{", text);
                Assert.False(Strings.HelpTitle(topic).StartsWith("Help.", StringComparison.Ordinal));
            }
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void Help_lists_every_message_the_program_can_show(string language)
        {
            Strings.Use(language);
            string help = Strings.HelpText("Messages");

            foreach (ProblemCode code in Enum.GetValues(typeof(ProblemCode)))
            {
                Assert.Contains(Strings.Get("Problem." + code, "..."), help);
                Assert.Contains(Strings.Get("Problem." + code + ".Do", "..."), help);
            }
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void Help_on_folder_rules_gives_worked_examples(string language)
        {
            string text = Strings.Table(language)["Help.Rules.Text"];
            string word = language == Strings.English ? "EXAMPLE" : language == Strings.Japanese ? "【例" : "範例";

            Assert.True(Regex.Matches(text, word).Count >= 5, language + ": the folder rules topic should have five worked examples");
            Assert.Contains(@"E:\MMD", text); // examples show real-looking locations, the same in every language
        }

        [Theory]
        [MemberData(nameof(Languages))]
        public void About_names_the_program_its_version_and_everyone_credited(string language)
        {
            Strings.Use(language);
            string about = Strings.HelpText("About");

            Assert.Contains(AppInfo.Name, about);
            Assert.Contains(AppInfo.Version, about);
            Assert.Contains(AppInfo.Author, about);
            Assert.Contains(AppInfo.AuthorOnGitHub, about);
            Assert.Contains(AppInfo.AuthorOnX, about);
            foreach (string credit in AppInfo.Credits) Assert.Contains(credit, about);
        }

        // ---- Choosing the language -----------------------------------------------------

        [Theory]
        [InlineData("zh-TW", Strings.TraditionalChinese)]
        [InlineData("zh-HK", Strings.TraditionalChinese)]
        [InlineData("zh-CN", Strings.TraditionalChinese)]   // any Chinese Windows
        [InlineData("en-US", Strings.English)]
        [InlineData("ja-JP", Strings.Japanese)]
        [InlineData("ja", Strings.Japanese)]
        [InlineData("fr-FR", Strings.English)]
        public void Follow_Windows_picks_the_closest_language(string windows, string expected)
        {
            var culture = new CultureInfo(windows);
            Assert.Equal(expected, Strings.Resolve(Strings.FollowWindows, culture));
            Assert.Equal(expected, Strings.Resolve(null, culture));
            Assert.Equal(expected, Strings.Resolve("klingon", culture)); // a setting this version does not know
        }

        [Fact]
        public void A_language_chosen_in_Settings_wins_over_Windows()
        {
            Assert.Equal(Strings.English, Strings.Resolve("en", new CultureInfo("zh-TW")));
            Assert.Equal(Strings.TraditionalChinese, Strings.Resolve("zh-tw", new CultureInfo("en-US")));
        }

        [Fact]
        public void The_two_follow_Windows_settings_are_the_same_word()
        {
            Assert.Equal(Settings.FollowWindows, Strings.FollowWindows);
            Assert.Equal(Strings.FollowWindows, new Settings().Language);
        }

        [Fact]
        public void Changing_the_language_changes_the_text_at_once_and_tells_the_screens()
        {
            int told = 0;
            Action listener = () => told++;
            Strings.Changed += listener;
            try
            {
                Strings.Use(Strings.English);
                string english = Strings.Get("Fix.Apply");

                Strings.Use(Strings.TraditionalChinese);
                Assert.Equal(Strings.TraditionalChinese, Strings.Language);
                Assert.NotEqual(english, Strings.Get("Fix.Apply"));
                Assert.Equal(2, told);
            }
            finally
            {
                Strings.Changed -= listener;
            }
        }

        [Fact]
        public void Each_language_is_named_in_its_own_words()
        {
            Assert.Equal("English", Strings.NameOf(Strings.English));
            Assert.Equal("繁體中文", Strings.NameOf(Strings.TraditionalChinese));
            Assert.Equal("日本語", Strings.NameOf(Strings.Japanese));
        }

        // ---- Never crash over a text ---------------------------------------------------

        [Fact]
        public void A_text_that_does_not_exist_shows_its_key_and_is_noted()
        {
            Assert.Equal("No.Such.Text", Strings.Get("No.Such.Text"));
            Assert.Equal("No.Such.Text", Strings.Get("No.Such.Text", 1, "two"));
            Assert.False(Strings.Has("No.Such.Text"));
            Assert.Contains("No.Such.Text", Strings.MissingKeys());
        }

        [Fact]
        public void One_and_many_are_worded_differently_where_the_language_does_so()
        {
            Assert.Equal("dance.pmm   -   1 location to change", Strings.Get("Apply.Line", "dance.pmm", 1));
            Assert.Equal("dance.pmm   -   4 locations to change", Strings.Get("Apply.Line", "dance.pmm", 4));
            Assert.Equal("dance.pmm   -   0 locations to change", Strings.Get("Apply.Line", "dance.pmm", 0));
            Assert.Equal("1 file used   |   1 was missing   |   0 fixed   |   1 still missing", Strings.Get("Fix.Summary", 1, 1, 0, 1));
            Assert.Equal("8 files used   |   7 were missing   |   6 fixed   |   1 still missing", Strings.Get("Fix.Summary", 8, 7, 6, 1));
            Assert.Equal("1 location in 1 file will change.", Strings.Get("Preview.Total", 1, 1));
            Assert.Equal("11 locations in 2 files will change.", Strings.Get("Preview.Total", 11, 2));

            // Chinese counts with the same words for one and for many.
            Strings.Use(Strings.TraditionalChinese);
            Assert.Equal(Strings.Get("Apply.Line", "dance.pmm", 4).Replace("4", "1"), Strings.Get("Apply.Line", "dance.pmm", 1));
            Strings.Use(Strings.English);

            // The form itself: only a whole number that is exactly one takes the first word.
            Assert.Equal("1 file", Strings.Fill("{0} {0|file|files}", 1));
            Assert.Equal("1 file", Strings.Fill("{0} {0|file|files}", 1L));
            Assert.Equal("one files", Strings.Fill("{0} {0|file|files}", "one"));
            Assert.Equal("a files", Strings.Fill("{0} {1|file|files}", "a"));          // no such value: said as many
            Assert.Equal("this | that 3", Strings.Fill("this | that {0}", 3));          // a bar by itself is just a bar
            Assert.Equal("{0} {0|file|files}", Strings.Fill("{0} {0|file|files}"));     // nothing given: shown as it is
            Assert.Equal("", Strings.Fill(null, 1));
        }

        [Fact]
        public void Too_few_or_too_many_values_never_crash()
        {
            Assert.Equal("What to do: {0}", Strings.Get("Common.WhatToDo"));              // none given
            Assert.Equal("What to do: close MMD", Strings.Get("Common.WhatToDo", "close MMD", "extra"));
            Assert.Contains("{1}", Strings.Get("Confirm.Undo.Text", "only one"));         // one of two given
            Assert.Equal("OK", Strings.Get("Common.OK", (object[])null));
        }
    }
}
