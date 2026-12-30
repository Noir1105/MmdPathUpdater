using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MmdPathUpdater.App;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.UiTests
{
    /// <summary>
    /// The end-to-end pass: the real windows, working on
    /// the real disk. Mock projects and a mock asset library are made in a throw-away
    /// folder in the Windows temporary folder; the library is reorganised; and then
    /// every step is taken with the buttons a person would press, in all three languages.
    /// Only the dialogs that need a person (which folder, which file, are you sure)
    /// are answered by the test, and the PC itself (running programs, what Windows
    /// remembers) is a pretend one. Nothing outside the throw-away folder is touched.
    /// </summary>
    public class EndToEndWindowTests : IDisposable
    {
        public EndToEndWindowTests()
        {
            Strings.Use(Strings.English);
        }

        public void Dispose() => Strings.Use(Strings.English);

        [Theory]
        [InlineData("en")]
        [InlineData("zh-TW")]
        [InlineData("ja")]
        public void A_reorganised_library_is_fixed_saved_and_undone_with_the_real_buttons(string language)
        {
            using (var tree = new FakeAssetTree())
            {
                // ---- A project, and the library as it was when the project was saved --------
                string miku = tree.Add(@"Old\モデル\ミク\miku.pmx");
                string stage = tree.Add(@"Stages\Stage\stage.pmx");                              // will not be moved
                string clut = tree.Add(@"Old\Effects\ikClut\ikClut.x");
                string diffusion = tree.Add(@"Old\Effects\Diffusion7\Diffusion.x");
                string shader = tree.Add(@"Old\Effects\Shader\full.fx");

                var pmm = new PmmBuilder();
                pmm.Models.Add(new PmmBuilder.Model { Name = "ミク", Path = miku });
                pmm.Models.Add(new PmmBuilder.Model { Name = "Stage", Path = stage });
                pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "ikClut.x", Path = clut });
                pmm.Accessories.Add(new PmmBuilder.Accessory { Name = "Diffusion.x", Path = diffusion });
                byte[] pmmBefore = pmm.Build();
                byte[] emmBefore = new EmmBuilder()
                    .Section("Info").Line("Version", "3")
                    .Section("Object").Line("Acs1", clut).Line("Acs2", diffusion).Line("Pmd3", miku).Line("Pmd4", stage)
                    .Section("Effect").Line("Default", "none").Line("Pmd3", shader)
                    .Build();
                string project = tree.Add(@"プロジェクト\dance.pmm", pmmBefore);
                string effects = tree.Add(@"プロジェクト\dance.emm", emmBefore);

                // ---- The user reorganises ---------------------------------------------------
                tree.Move(@"Old\Effects", @"New\Effects");
                tree.Move(@"Old\モデル\ミク", @"New\キャラクター\ミク");

                string data = tree.PathOf("ProgramData");
                string backups = tree.PathOf(@"プロジェクト\" + SafeWriter.BackupFolderName);
                var ops = new WindowsFileOps();
                new Settings { Language = language, CodePage = 932 }.Save(ops, data);         // not the first run: nothing is looked for
                IReadOnlyDictionary<string, string> words = Strings.Table(language);

                Windows.Run(() =>
                {
                    var workspace = new Workspace(ops, new FakeEnvironment(), data);
                    workspace.Start();
                    var prompts = new FakePrompts();

                    using (var form = new MainForm(workspace, prompts))
                    {
                        Windows.Show(form);
                        Windows.Settle(form);
                        FixPathsTab fix = form.Fix;
                        Assert.Equal(words["Tab.Fix"], form.Tabs.SelectedTab.Text);

                        // 1. Add the folder of projects.
                        prompts.Folders.Enqueue(tree.PathOf("プロジェクト"));
                        Windows.Press(fix.AddFolder);
                        Windows.Settle(form);
                        Assert.Equal(new[] { project, effects }, MainWindowTests.Column(fix.ProjectGrid, 0));
                        Assert.Equal(4, fix.FileGrid.RowCount);                                  // the four that are missing
                        Assert.False(fix.Apply.Enabled);

                        // 2. Locate one effect: its neighbours follow.
                        Assert.True(fix.SelectFile(clut));
                        prompts.Files.Enqueue(tree.PathOf(@"New\Effects\ikClut\ikClut.x"));
                        Windows.Press(fix.Locate);
                        Windows.Settle(form);
                        Assert.Equal(3, workspace.Session.Count(RowStatus.Fixed));
                        Assert.Equal(1, workspace.Session.Count(RowStatus.Missing));

                        // 3. The model's folder was renamed: a search by name finds it. The folder is kept for next time.
                        prompts.Folders.Enqueue(tree.PathOf("New"));
                        prompts.YesNo.Enqueue(true);
                        Windows.Press(fix.SearchOther);
                        Windows.Settle(form);
                        Assert.Equal(4, workspace.Session.Count(RowStatus.Fixed));
                        Assert.Equal(0, workspace.Session.Count(RowStatus.Missing));
                        Assert.Contains(tree.PathOf("New"), workspace.Settings.AssetFolders, StringComparer.OrdinalIgnoreCase);

                        // 4. The Folder rules tab shows what was learned on the way.
                        form.ShowScreen(form.Rules);
                        Assert.Equal(2, form.Rules.Grid.RowCount);
                        Assert.Equal(new[] { words["RuleSource.You"], words["RuleSource.Search"] },
                            MainWindowTests.Column(form.Rules.Grid, RulesTab.ColFrom));

                        // 5. Preview, then Apply. Nothing is on disk before Apply.
                        form.ShowScreen(form.Fix);
                        Windows.Press(fix.Preview);
                        Windows.Settle(form);
                        Assert.Equal(7, Preview.TotalLocations(prompts.Previews.Single()));
                        Assert.Equal(pmmBefore, File.ReadAllBytes(project));
                        Assert.False(Directory.Exists(backups));

                        Windows.Press(fix.Apply);
                        Windows.Settle(form);
                        ResultList results = prompts.Results.Single();
                        Assert.Equal(new[] { "dance.pmm", "dance.emm" }, results.Lines.Select(l => l.FileName));
                        Assert.All(results.Lines, line => Assert.Equal(Mark.Fixed, line.Mark));
                        Assert.All(results.Lines, line => Assert.Equal(words["ApplyOutcome.Updated"], line.Text));
                        Assert.Equal(0, fix.FileGrid.RowCount);                                  // nothing is missing any more

                        // 6. On the disk itself: every file the projects name is really there, and the originals are kept.
                        var fresh = new RelocationSession(new WindowsFileOps(), Encoding.GetEncoding(932));
                        fresh.AddProject(project);
                        fresh.AddProject(effects);
                        Assert.Equal(5, fresh.Rows.Count);
                        Assert.All(fresh.Rows, row => Assert.True(File.Exists(row.OriginalPath), row.OriginalPath));
                        string[] kept = Directory.GetFiles(backups, "dance.*", SearchOption.AllDirectories);
                        Assert.Equal(2, kept.Length);
                        Assert.Contains(kept, file => File.ReadAllBytes(file).SequenceEqual(pmmBefore));
                        Assert.Contains(kept, file => File.ReadAllBytes(file).SequenceEqual(emmBefore));

                        // 7. Settings: the backup folder can be opened (here only noted), and the update undone.
                        form.ShowScreen(form.Settings);
                        Windows.Press(form.Settings.OpenBackups);
                        Windows.Settle(form);
                        Assert.Equal(new[] { backups }, prompts.OpenedFolders);

                        prompts.Confirms.Enqueue(true);
                        Windows.Press(form.Settings.Undo);
                        Windows.Settle(form);
                        Assert.Equal(pmmBefore, File.ReadAllBytes(project));
                        Assert.Equal(emmBefore, File.ReadAllBytes(effects));
                        Assert.Equal(words["Settings.Undo.Done"], form.Status.Text);

                        // 8. Help is there too, in the same language.
                        form.ShowScreen(form.Help);
                        Assert.Contains(words["Help.QuickStart.Title"], form.Help.PageText);

                        form.Close();
                        Windows.Wait(() => form.IsDisposed || !form.Visible);
                    }
                });

                // ---- Afterwards ---------------------------------------------------------------
                // Closed properly, with nothing half-done, and nothing written where it should not be.
                var next = new Workspace(new WindowsFileOps(), new FakeEnvironment(), data);
                next.Start();
                Assert.False(next.WasInterrupted);
                Assert.Null(next.Unfinished());

                Assert.All(Directory.GetFiles(tree.PathOf("New"), "*", SearchOption.AllDirectories),
                    file => Assert.Equal(0, new FileInfo(file).Length));                         // the library was only looked at
                Assert.Equal(new[] { SafeWriter.BackupFolderName, "dance.emm", "dance.pmm" },
                    Directory.GetFileSystemEntries(tree.PathOf("プロジェクト")).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));
            }
        }
    }
}
