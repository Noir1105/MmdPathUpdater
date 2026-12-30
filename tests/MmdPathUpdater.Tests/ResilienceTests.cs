using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MmdPathUpdater.Formats;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// The program must not fall over, whatever it is handed: text typed or pasted by
    /// the user, files that are cut off or damaged, and its own data files after someone
    /// edited them by hand. Every test here asks one thing: no crash, and a sensible answer.
    ///
    /// Random damage uses fixed starting numbers, so a failure can be repeated exactly.
    /// </summary>
    public class ResilienceTests
    {
        private static readonly Encoding Japanese = Encoding.GetEncoding(932);

        /// <summary>Awkward text a person, the clipboard, or a damaged data file can supply where a location is expected.</summary>
        private static readonly string[] OddText =
        {
            null, "", " ", "   ", "\t\r\n", ".", "..", "...", "\\", "\\\\", "\\\\\\\\", "\\\\server", "\\\\server\\", "/", "//",
            ":", "::", "C:", "C:\\", "c:/", "C", "1:\\x", "?", "*", "<>|", "\"", "\"\"", "\"C:\\quoted\\a.pmm\"",
            "CON", "NUL.pmm", "COM1.emm", "a\0b", "\0", "C:\\a\0b.pmm", "C:\\a|b.emm", "C:\\a<b>.pmm", "C:\\a?.pmm", "C:\\*.pmm",
            "C:\\folder\\", "C:\\folder \\ ", "C:\\folder\\\\\\file.pmm", "C:\\ spaces \\ file .pmm ", " C:\\lead.pmm", "C:\\dots...\\x.pmm.",
            "file:///C:/x.pmm", "http://example.com/x.pmm", "%TEMP%\\x.pmm", "~", "~\\x.emm", ".pmm", ".emm", "x.PMM", "x.Emm",
            "\uD800", "C:\\\uDC00.pmm", "😀.pmm", "名前.emm", "C:\\한국어\\모델.pmx", "C:/mixed\\slashes/x.PMM", "C:\\a;b#c.fx", "C:\\a=b.fx",
            "[Object]", "Pmd1 = x", "\r\n[Effect]\r\n",
        };

        private static IEnumerable<string> OddAndLongText()
        {
            foreach (string text in OddText) yield return text;
            yield return new string('a', 300);
            yield return new string('\\', 300);
            yield return "C:\\" + new string('x', 300) + ".pmm";
            yield return "C:\\" + string.Join("\\", Enumerable.Repeat("deep", 200)) + "\\x.emm";
            yield return "C:\\" + new string('y', 40000) + ".pmm";
        }

        private static FakeFileOps StoryDisk() => RelocationSessionTests.Disk();

        // ---- Text where a location is expected -----------------------------------------

        [Fact]
        public void Taking_a_location_apart_never_fails_whatever_the_text()
        {
            foreach (string a in OddAndLongText())
            {
                string tidy = PathText.Normalize(a);
                Assert.NotNull(tidy);
                Assert.Equal(tidy, PathText.Normalize(tidy)); // tidying twice changes nothing more

                Assert.NotNull(PathText.Split(a));
                Assert.NotNull(PathText.FileName(a));
                Assert.NotNull(PathText.Folder(a));
                Assert.NotNull(PathText.Extension(a));
                Assert.NotNull(PathText.Display(a));
                Assert.NotNull(PathText.Key(a));
                PathText.IsFull(a);
                Assert.True(PathText.Same(a, a));

                foreach (string b in OddText)
                {
                    PathText.Same(a, b);
                    Assert.NotNull(PathText.Join(a, b));
                    PathText.MatchingTrailingParts(PathText.Split(a), PathText.Split(b));
                }
            }
        }

        [Fact]
        public void A_folder_rule_can_be_learned_from_and_tried_on_any_text()
        {
            foreach (string a in OddAndLongText())
            {
                foreach (string b in OddText)
                {
                    MappingRule learned = MappingRule.Learn(a, b, RuleSource.You);
                    var typed = new MappingRule(a, b, false, RuleSource.Typed);
                    var oneFile = new MappingRule(a, b, true, RuleSource.Typed);

                    foreach (MappingRule rule in new[] { learned, typed, oneFile })
                    {
                        if (rule == null) continue;
                        Assert.NotNull(rule.ToString());
                        rule.SameAs(typed);
                        rule.SameAs(null);

                        foreach (string c in new[] { a, b, @"C:\Old\Effects\a.fx", null })
                        {
                            rule.Apply(c);
                            rule.Try(c, location => true);

                            // A rule never invents a location: nothing comes back unless a file is there.
                            Assert.Null(rule.Try(c, location => false));
                        }
                    }
                }
            }
        }

        [Fact]
        public void The_session_copes_with_any_text_where_a_file_or_folder_is_expected()
        {
            FakeFileOps disk = StoryDisk();
            RelocationSession session = RelocationSessionTests.Loaded(disk);
            int rows = session.Rows.Count;
            PathRow missing = session.Rows.First(r => r.Status == RowStatus.Missing);

            foreach (string text in OddAndLongText())
            {
                // Add files... / drag and drop
                session.AddProject(text);

                // Locate...
                Problem problem = session.Fix(missing, text, FixedBy.You);
                Assert.NotNull(problem);                               // none of these is a file that exists
                Assert.Equal(NetworkPlaces.MayLookAt(PathText.Normalize(text)) ? ProblemCode.NewFileMissing : ProblemCode.NetworkPlace, problem.Code);
                Assert.Equal(RowStatus.Problem, missing.Status);
                session.Clear(missing);
                Assert.Equal(RowStatus.Missing, missing.Status);

                // Search another folder... / Settings: where MMD is installed
                session.Search(new[] { text });
                session.SetMmdFolders(new[] { text });
                session.RowFor(text);

                // Add rule...
                session.AddRule(new MappingRule(text, @"E:\MMD", false, RuleSource.Typed));
                session.AddRule(new MappingRule(@"C:\Old", text, false, RuleSource.Typed));
            }

            session.Search(null);
            session.SetMmdFolders(null);
            session.AddRule(null);
            session.AutoFix();
            session.CheckAll();

            // Nonsense must not have invented or lost a file, or loaded something that is not a project.
            Assert.Equal(rows, session.Rows.Count);
            Assert.All(session.Projects, p => Assert.True(ProjectScanner.IsProject(p.FilePath)));
            Assert.Equal(2, session.Projects.Count(p => p.CanBeChanged));
            Assert.Empty(disk.Log);                                    // and nothing was written anywhere
        }

        [Fact]
        public void Typed_rules_that_make_no_sense_never_fix_a_file_that_is_not_there()
        {
            FakeFileOps disk = StoryDisk();
            RelocationSession session = RelocationSessionTests.Loaded(disk);

            for (int a = 0; a < OddText.Length; a++)
            {
                for (int b = a % 3; b < OddText.Length; b += 3)
                {
                    session.AddRule(new MappingRule(OddText[a], OddText[b], false, RuleSource.Typed));
                    session.AddRule(new MappingRule(OddText[a], OddText[b], true, RuleSource.Typed));
                }
            }

            Assert.Equal(0, session.Count(RowStatus.Fixed));

            // And with all that nonsense in the list, a rule that does make sense still works.
            session.AddRule(new MappingRule(@"D:\Models", @"E:\MMD\Characters", false, RuleSource.Typed));
            PathRow fixedRow = Assert.Single(session.Rows, r => r.Status == RowStatus.Fixed);
            Assert.True(disk.FileExists(fixedRow.NewPath));
        }

        [Fact]
        public void Looking_for_projects_copes_with_anything_dropped_on_the_window()
        {
            FakeFileOps disk = StoryDisk();

            // "C:\" is a real folder on the pretend disk, and dropping a whole drive is allowed.
            // Everything else in the list is nonsense and finds nothing.
            List<string> found = ProjectScanner.Scan(disk, OddAndLongText().Where(text => !PathText.Same(text, "C:")));
            Assert.Empty(found);

            Assert.Empty(ProjectScanner.Scan(disk, null));
            Assert.Empty(ProjectScanner.Scan(disk, new string[0]));
            foreach (string text in OddAndLongText()) ProjectScanner.IsProject(text);

            // Odd things mixed in with a real project do not hide it.
            found = ProjectScanner.Scan(disk, OddText.Concat(new[] { RelocationSessionTests.Pmm }));
            Assert.Equal(new[] { RelocationSessionTests.Pmm, RelocationSessionTests.Emm }, found);
        }

        [Fact]
        public void Nothing_that_is_not_a_project_file_is_ever_loaded_as_one()
        {
            var disk = new FakeFileOps();
            foreach (string text in OddAndLongText())
            {
                ProjectFile file = ProjectFile.Load(text, Japanese, disk);
                if (file == null) continue;

                // What does load as "a project" is only ever a .pmm or .emm that is not there.
                Assert.True(ProjectScanner.IsProject(file.FilePath), "loaded: " + text);
                Assert.False(file.CanBeChanged);
                Assert.Equal(ProblemCode.FileMissing, file.LoadProblem.Code);
                Assert.NotNull(file.FileName);
            }
        }

        [Fact]
        public void The_real_disk_answers_no_instead_of_failing_for_names_Windows_does_not_allow()
        {
            // Only names that cannot exist anywhere are tried, so no real folder is looked into.
            var real = new WindowsFileOps();
            string[] impossible =
            {
                null, "", "a\0b", "C:\\a\0b.pmm", "<>|", "C:\\a|b.emm", "C:\\a<b>.pmm", "\"", "C:\\a\"b",
                "C:\\MmdPathUpdater-no-such-folder-5f2c\\a?.pmm", "C:\\MmdPathUpdater-no-such-folder-5f2c\\*.emm",
                "C:\\MmdPathUpdater-no-such-folder-5f2c\\" + new string('z', 40000),
                "C:\\MmdPathUpdater-no-such-folder-5f2c\\x.pmm", "1:\\x", "::",
            };

            foreach (string name in impossible)
            {
                Assert.False(real.FileExists(name));
                Assert.False(real.FolderExists(name));
                if (name == null) continue;
                Assert.Empty(real.ListFiles(name));
                Assert.Empty(real.ListFolders(name));
                Assert.Null(ProjectFile.Load(name, Japanese, real)?.Fingerprint);
            }
        }

        // ---- Project files that are cut off or damaged -----------------------------------

        private static ProjectFile LoadBytes(string name, byte[] bytes)
        {
            var disk = new FakeFileOps().AddFile(@"C:\Projects\" + name, bytes);
            return ProjectFile.Load(@"C:\Projects\" + name, Japanese, disk);
        }

        /// <summary>Whatever was read, the answer must hang together.</summary>
        private static void AssertSensible(ProjectFile file, byte[] bytes, string what)
        {
            Assert.NotNull(file);
            if (!file.CanBeChanged)
            {
                Assert.True(file.Fields.Count == 0, what + ": a file that is refused must offer nothing to change");
                Assert.False(string.IsNullOrWhiteSpace(Strings.Table(Strings.English)["Problem." + file.LoadProblem.Code]), what);
                return;
            }

            foreach (PathField field in file.Fields)
            {
                Assert.True(field.Offset >= 0 && (long)field.Offset + field.Length <= bytes.Length, what + ": a slot lies outside the file");
                Assert.NotNull(field.Text);
            }

            // Preparing a change must not fail either; it answers with new contents or with problems.
            if (file.Fields.Count > 0)
            {
                var change = new Dictionary<PathField, string> { { file.Fields[0], @"E:\MMD\New\file.x" } };
                BuildResult built = file.BuildChanged(bytes, change);
                Assert.True(built.Ok ? built.Bytes != null : built.Problems.Count > 0, what);
                if (built.Ok && file.Type == ProjectType.Pmm) Assert.Equal(bytes.Length, built.Bytes.Length);
            }
        }

        [Fact]
        public void A_project_cut_off_at_any_point_is_refused_calmly()
        {
            byte[] whole = PmmBuilder.Typical().Build();
            int refused = 0;

            for (int length = 0; length < whole.Length; length++)
            {
                byte[] cut = new byte[length];
                Array.Copy(whole, cut, length);
                ProjectFile file = LoadBytes("cut.pmm", cut);
                AssertSensible(file, cut, "cut at " + length);
                if (!file.CanBeChanged) refused++;
            }

            // Only a cut that happens to fall exactly on the optional ending can still be a whole project.
            Assert.True(refused >= whole.Length - 2, "too many cut-off projects were accepted: " + (whole.Length - refused));
            Assert.True(LoadBytes("whole.pmm", whole).CanBeChanged);
        }

        [Fact]
        public void A_project_with_extra_data_at_the_end_is_refused()
        {
            byte[] whole = PmmBuilder.Typical().Build();
            foreach (int extra in new[] { 2, 3, 100, 4096 })
            {
                byte[] longer = new byte[whole.Length + extra];
                Array.Copy(whole, longer, whole.Length);
                for (int i = whole.Length; i < longer.Length; i++) longer[i] = 0x5A;

                ProjectFile file = LoadBytes("longer.pmm", longer);
                AssertSensible(file, longer, extra + " extra");
                Assert.False(file.CanBeChanged);
            }
        }

        [Fact]
        public void A_project_with_an_impossible_count_anywhere_is_refused_calmly()
        {
            // A count that claims two thousand million entries, or a negative number, written
            // over every position in turn. The reader must notice, not run off the end or hang.
            byte[] whole = PmmBuilder.Typical().Build();
            byte[][] counts =
            {
                new byte[] { 0xFF, 0xFF, 0xFF, 0x7F }, new byte[] { 0xFF, 0xFF, 0xFF, 0xFF },
                new byte[] { 0x00, 0x00, 0x00, 0x80 }, new byte[] { 0x00, 0x00, 0x01, 0x00 },
            };

            for (int at = 0; at + 4 <= whole.Length; at++)
            {
                byte[] damaged = (byte[])whole.Clone();
                byte[] count = counts[at % counts.Length];
                Array.Copy(count, 0, damaged, at, 4);
                AssertSensible(LoadBytes("count.pmm", damaged), damaged, "count at " + at);
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(20261227)]
        [InlineData(932)]
        public void A_project_with_random_damage_is_read_or_refused_but_never_crashes(int seed)
        {
            var random = new Random(seed);
            byte[] whole = PmmBuilder.Typical().Build();

            for (int round = 0; round < 1500; round++)
            {
                byte[] damaged = (byte[])whole.Clone();
                int hits = 1 + random.Next(8);
                for (int i = 0; i < hits; i++) damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
                AssertSensible(LoadBytes("damaged.pmm", damaged), damaged, "seed " + seed + " round " + round);
            }
        }

        [Theory]
        [InlineData(2)]
        [InlineData(20261228)]
        public void An_effect_file_with_random_damage_is_read_or_refused_but_never_crashes(int seed)
        {
            var random = new Random(seed);
            byte[] whole = EmmBuilder.Typical().Build();

            for (int length = 0; length <= whole.Length; length++)
            {
                byte[] cut = new byte[length];
                Array.Copy(whole, cut, length);
                AssertSensible(LoadBytes("cut.emm", cut), cut, "cut at " + length);
            }

            for (int round = 0; round < 1500; round++)
            {
                byte[] damaged = (byte[])whole.Clone();
                int hits = 1 + random.Next(8);
                for (int i = 0; i < hits; i++) damaged[random.Next(damaged.Length)] = (byte)random.Next(256);
                AssertSensible(LoadBytes("damaged.emm", damaged), damaged, "seed " + seed + " round " + round);
            }
        }

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public void A_file_of_rubbish_with_a_project_name_is_refused_calmly(int seed)
        {
            var random = new Random(seed);
            byte[] magic = Encoding.ASCII.GetBytes("Polygon Movie maker 0002");

            for (int round = 0; round < 400; round++)
            {
                byte[] rubbish = new byte[random.Next(6000)];
                random.NextBytes(rubbish);

                AssertSensible(LoadBytes("rubbish.emm", rubbish), rubbish, "emm round " + round);

                ProjectFile pmm = LoadBytes("rubbish.pmm", rubbish);
                AssertSensible(pmm, rubbish, "pmm round " + round);
                Assert.False(pmm.CanBeChanged);

                // The right first line followed by rubbish is still not a project.
                if (rubbish.Length > 64)
                {
                    Array.Copy(magic, rubbish, magic.Length);
                    for (int i = magic.Length; i < 30; i++) rubbish[i] = 0;
                    AssertSensible(LoadBytes("headed.pmm", rubbish), rubbish, "headed round " + round);
                }
            }
        }

        private static readonly string[] AwkwardEffectFiles =
            {
                "", "\r\n", "\n\n\n", "\r\r\r", "=", "====", "[", "]", "[]", "[[[[", "]]]]", "[Info", "Info]",
                "[Info]\r\nVersion = 3", "[Info]\r\nVersion = 3\r\n[Object]\r\n[Effect]\r\n",
                "[Info]\r\nVersion = \r\n", "[Info]\r\nVersion = 99999999999999999999\r\n", "[Info]\r\nVersion = three\r\n",
                "[Info]\r\nVersion = 3\r\n[Object]\r\nPmd = x\r\nPmd-1 = x\r\nPmd99999999999999999999 = x\r\nAcs1 = \r\n = x\r\n=\r\n",
                "[Info]\r\nVersion = 3\r\n[Object]\r\nPmd1 = a = b = c\r\n[Effect]\r\nDefault = none\r\nPmd1[ = x\r\nPmd1[] = x\r\nPmd1[-1] = x\r\nPmd1[1 = x\r\n",
                "[Info]\r\nVersion = 3\r\n[Effect@]\r\nOwner = \r\n[Effect@@@]\r\n[Effect@Name\r\nOwner = Pmd1@\r\n",
                "[Info]\r\n[Info]\r\n[Object]\r\n[Object]\r\n[Effect]\r\n[Effect]\r\n",
                "\uFEFF[Info]\r\nVersion = 3\r\n", "; comment\r\n# comment\r\n[Info]\r\nVersion = 3 ; trailing\r\n",
                "[Info]\rVersion = 3\r[Object]\rPmd1 = C:\\a.pmx\r", "[Info]\nVersion = 3\n[Object]\nPmd1 = C:\\a.pmx\n",
                "\0\0\0\0", "[Info]\0\r\nVersion\0 = 3\r\n",
                "[Info]\r\nVersion = 3\r\n[Object]\r\nPmd1 = " + new string('x', 5000) + "\r\n",
                new string('=', 100000), new string('[', 100000), string.Join("\r\n", Enumerable.Repeat("Pmd1 = C:\\a.pmx", 20000)),
            };

        [Fact]
        public void An_awkward_effect_file_is_read_or_refused_but_never_crashes()
        {
            for (int i = 0; i < AwkwardEffectFiles.Length; i++)
            {
                foreach (Encoding encoding in new[] { Japanese, Encoding.UTF8, Encoding.Unicode })
                {
                    byte[] bytes = encoding.GetBytes(AwkwardEffectFiles[i]);
                    string what = "awkward file " + i + " as " + encoding.WebName;
                    AssertSensible(LoadBytes("awkward.emm", bytes), bytes, what);
                    AssertSensible(LoadBytes("awkward.pmm", bytes), bytes, what + " (.pmm)");
                }
            }
        }

        // ---- The program's own data files ------------------------------------------------

        private static readonly string Data = @"C:\AppData\MmdPathUpdater";

        /// <summary>Real settings, session and update notes, as the program itself writes them.</summary>
        private static FakeFileOps DiskWithRealDataFiles()
        {
            FakeFileOps disk = StoryDisk();
            RelocationSession session = RelocationSessionTests.Loaded(disk);
            session.Search(new[] { @"E:\MMD" });

            var settings = new Settings { Language = "zh-TW", CodePage = 932, Window = new List<int> { 1, 2, 800, 600 } };
            settings.AssetFolders.Add(@"E:\MMD");
            settings.MmdFolders.Add(@"C:\MMD\MikuMikuDance_v932x64");
            settings.SetAsk(Questions.Undo, false);
            foreach (MappingRule rule in session.Rules) rule.Remember = true;
            settings.RememberRules(session.Rules);
            settings.Save(disk, Data);

            new SessionStore(disk, Data).Save(session);

            var writer = new SafeWriter(disk, Data, () => new DateTime(2026, 12, 27, 15, 30, 12));
            ApplyResult result = writer.Apply(session.ChangeList());
            Assert.True(result.Count(ApplyOutcome.Updated) == 2, "the story should save cleanly");
            return disk;
        }

        [Theory]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(7)]
        public void Damage_to_the_programs_own_data_files_never_stops_it_starting(int seed)
        {
            var random = new Random(seed);
            FakeFileOps good = DiskWithRealDataFiles();
            string[] dataFiles = good.AllFiles.Where(f => f.StartsWith(Data, StringComparison.OrdinalIgnoreCase)).ToArray();
            Assert.Equal(3, dataFiles.Length); // settings, session, last update

            for (int round = 0; round < 300; round++)
            {
                FakeFileOps disk = StoryDisk();
                foreach (string file in dataFiles)
                {
                    byte[] bytes = (byte[])good.Get(file).Clone();
                    switch (random.Next(4))
                    {
                        case 0: // cut off, as after a power cut on a disk that lies about writing
                            Array.Resize(ref bytes, random.Next(bytes.Length + 1));
                            break;
                        case 1: // a few characters changed
                            for (int i = 1 + random.Next(6); i > 0 && bytes.Length > 0; i--)
                                bytes[random.Next(bytes.Length)] = (byte)"{}[]\",:0123456789ntf\\ -"[random.Next(23)];
                            break;
                        case 2: // rubbish
                            bytes = new byte[random.Next(300)];
                            random.NextBytes(bytes);
                            break;
                        default: // a piece cut out of the middle
                            if (bytes.Length > 4)
                            {
                                int from = random.Next(bytes.Length - 2);
                                int count = 1 + random.Next(Math.Min(40, bytes.Length - from - 1));
                                bytes = bytes.Take(from).Concat(bytes.Skip(from + count)).ToArray();
                            }

                            break;
                    }

                    disk.AddFile(file, bytes);
                }

                StartUp(disk);
            }
        }

        /// <summary>What the program does with its data files when it starts. None of it may fail.</summary>
        private static void StartUp(FakeFileOps disk)
        {
            Settings settings = Settings.Load(disk, Data);
            Assert.NotNull(settings.Language);
            Assert.NotNull(settings.TextEncoding());
            Assert.All(settings.RememberedRules(), Assert.NotNull);
            Assert.All(Questions.All, question => settings.ShouldAsk(question));
            Strings.Resolve(settings.Language);

            var session = new RelocationSession(disk, Japanese, settings.MmdFolders);
            foreach (MappingRule rule in settings.RememberedRules()) session.AddRule(rule);

            var store = new SessionStore(disk, Data);
            SavedSession saved = store.Last();
            if (saved != null) store.Restore(saved, session);
            session.Search(settings.AssetFolders);

            var writer = new SafeWriter(disk, Data, () => new DateTime(2026, 12, 28, 9, 0, 0));
            foreach (ApplyJournal notes in new[] { writer.Unfinished(), writer.LastUpdate() })
            {
                if (notes == null) continue;
                Assert.All(notes.Look(disk), status => Assert.NotNull(status.Entry));
            }

            settings.Save(disk, Data);
            store.Save(session);
        }

        [Fact]
        public void Undo_with_damaged_notes_changes_no_project_it_cannot_vouch_for()
        {
            // The notes say which backup belongs to which project. If they have been tampered
            // with, putting back must refuse or report; it must never fail or guess.
            var random = new Random(8);
            FakeFileOps good = DiskWithRealDataFiles();
            string notesFile = good.AllFiles.Single(f => f.EndsWith("last-update.json", StringComparison.OrdinalIgnoreCase));
            string text = Encoding.UTF8.GetString(good.Get(notesFile));

            for (int round = 0; round < 200; round++)
            {
                FakeFileOps disk = DiskWithRealDataFiles();
                char[] changed = text.ToCharArray();
                for (int i = 1 + random.Next(3); i > 0; i--)
                {
                    int at = random.Next(changed.Length);
                    if (char.IsLetterOrDigit(changed[at])) changed[at] = (char)('a' + random.Next(26));
                }

                disk.AddFile(notesFile, Encoding.UTF8.GetBytes(new string(changed)));
                byte[] pmm = disk.Get(RelocationSessionTests.Pmm);
                byte[] emm = disk.Get(RelocationSessionTests.Emm);

                var writer = new SafeWriter(disk, Data, () => new DateTime(2026, 12, 28, 9, 0, 0));
                ApplyJournal notes = writer.LastUpdate();
                if (notes == null) continue;

                ApplyResult result = writer.PutBack(notes);
                Assert.NotNull(result);

                // Each project is now either exactly as it was (left alone) or exactly its original.
                AssertOneOf(disk.Get(RelocationSessionTests.Pmm), pmm, good, RelocationSessionTests.Pmm);
                AssertOneOf(disk.Get(RelocationSessionTests.Emm), emm, good, RelocationSessionTests.Emm);
            }
        }

        private static void AssertOneOf(byte[] now, byte[] updated, FakeFileOps disk, string project)
        {
            string backup = disk.AllFiles.Single(f => f.IndexOf(SafeWriter.BackupFolderName, StringComparison.OrdinalIgnoreCase) >= 0
                                                      && PathText.FileName(f) == PathText.FileName(project));
            byte[] original = disk.Get(backup);
            Assert.True(now.SequenceEqual(updated) || now.SequenceEqual(original),
                PathText.FileName(project) + " is neither the updated file nor its original");
        }
    }
}
