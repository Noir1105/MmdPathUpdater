using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// "Reload" also finds projects made since: in the folders that were added, and beside a
    /// loaded project. What the user took off the list, or never wanted, stays off.
    /// </summary>
    public class ReloadTests : IDisposable
    {
        private const string Data = @"C:\AppData\MmdPathUpdater";
        private const string Projects = @"C:\MMD\Projects";
        private const string NewPmm = @"C:\MMD\Projects\New\second.pmm";
        private const string NewEmm = @"C:\MMD\Projects\New\second.emm";

        public void Dispose() => Strings.Use(Strings.English);

        private static Workspace Started(FakeFileOps disk, Action<Settings> setUp = null)
        {
            if (!disk.FileExists(Data + @"\settings.json"))
            {
                var settings = new Settings { Language = Strings.English, CodePage = 932 };
                setUp?.Invoke(settings);
                settings.Save(disk, Data);
            }

            var workspace = new Workspace(disk, new FakeEnvironment(), Data);
            workspace.Start();
            return workspace;
        }

        private static List<string> Loaded(Workspace workspace)
            => workspace.Session.Projects.Select(p => p.FilePath).OrderBy(p => p, StringComparer.Ordinal).ToList();

        private static FakeFileOps SaveAnother(FakeFileOps disk, string pmm = NewPmm, string emm = NewEmm)
            => disk.AddFile(pmm, disk.Get(DanceStory.Pmm)).AddFile(emm, disk.Get(DanceStory.Emm));

        [Fact]
        public void A_project_made_in_an_added_folder_is_found()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Projects });
            Assert.Equal(new[] { DanceStory.Emm, DanceStory.Pmm }, Loaded(workspace));

            SaveAnother(disk);
            AddOutcome outcome = workspace.ReloadAll();

            Assert.Equal(new[] { NewPmm, NewEmm }, outcome.Added.Select(p => p.FilePath));
            Assert.Equal(new[] { NewEmm, NewPmm, DanceStory.Emm, DanceStory.Pmm }, Loaded(workspace));
            Assert.Equal("Reloaded. New files: 2. Changed files: 0.", workspace.Log.Entries().Last().Text);

            Assert.Empty(workspace.ReloadAll().Added);
            Assert.Equal("Reloaded. Nothing has changed.", workspace.Log.Entries().Last().Text);
        }

        [Fact]
        public void Missing_files_of_a_new_project_are_fixed_like_those_of_any_other()
        {
            FakeFileOps disk = DanceStory.Disk();
            var other = new PmmBuilder();
            other.Models.Add(new PmmBuilder.Model { Name = "Rin", Path = @"D:\Old\rin.pmx" });
            disk.AddFile(@"E:\MMD\Characters\Rin\rin.pmx");
            Workspace workspace = Started(disk, s => s.AssetFolders.Add(@"E:\MMD"));
            workspace.Add(new[] { Projects });

            disk.AddFile(NewPmm, other.Build());
            AddOutcome outcome = workspace.ReloadAll();

            Assert.NotNull(outcome.Search);
            Assert.Equal(@"E:\MMD\Characters\Rin\rin.pmx", workspace.Session.RowFor(@"D:\Old\rin.pmx").NewPath);
        }

        /// <summary>The project as MMD saves it after the user added a model to it.</summary>
        private static byte[] WithRin()
        {
            var edited = new PmmBuilder();
            edited.Models.Add(new PmmBuilder.Model { Name = "Rin", Path = @"C:\Old\rin.pmx" });
            return edited.Build();
        }

        [Fact]
        public void A_project_saved_since_is_read_again_and_reported()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Projects });

            disk.AddFile(DanceStory.Pmm, WithRin());
            AddOutcome outcome = workspace.ReloadAll();

            Assert.Empty(outcome.Added);
            Assert.Equal(1, outcome.Changed);
            Assert.NotNull(workspace.Session.RowFor(@"C:\Old\rin.pmx"));
            Assert.Contains("dance.pmm was changed. Reloaded.", workspace.Log.Entries().Select(e => e.Text));
            Assert.Equal("Reloaded. New files: 0. Changed files: 1.", workspace.Log.Entries().Last().Text);

            Assert.Equal(0, workspace.ReloadAll().Changed);              // told once
        }

        [Fact]
        public void Reload_also_tells_of_projects_that_were_read_again_when_the_window_came_back()
        {
            FakeFileOps disk = SaveAnother(DanceStory.Disk());
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Projects });

            disk.AddFile(DanceStory.Pmm, WithRin());
            Assert.Equal(1, workspace.RefreshChanged());
            disk.AddFile(NewPmm, WithRin());
            Assert.Equal(2, workspace.ReloadAll().Changed);
            Assert.Equal("Reloaded. New files: 0. Changed files: 2.", workspace.Log.Entries().Last().Text);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Missing_files_of_a_changed_project_are_searched_for(bool byReload)
        {
            FakeFileOps disk = DanceStory.Disk().AddFile(@"E:\MMD\Characters\Rin\rin.pmx");
            Workspace workspace = Started(disk, s => s.AssetFolders.Add(@"E:\MMD"));
            workspace.Add(new[] { Projects });

            disk.AddFile(DanceStory.Pmm, WithRin());
            if (byReload) workspace.ReloadAll();
            else workspace.RefreshChanged();

            Assert.Equal(@"E:\MMD\Characters\Rin\rin.pmx", workspace.Session.RowFor(@"C:\Old\rin.pmx").NewPath);
        }

        [Fact]
        public void Coming_back_does_not_search_again_for_what_was_missing_before()
        {
            FakeFileOps disk = DanceStory.Disk().AddFolder(@"C:\Empty");
            Workspace workspace = Started(disk, s => s.AssetFolders.Add(@"C:\Empty"));
            workspace.Add(new[] { Projects });
            int searches = workspace.Log.Entries().Count(e => e.Text.StartsWith("Searching "));

            disk.AddFile(DanceStory.Pmm, new PmmBuilder().Build());
            Assert.Equal(1, workspace.RefreshChanged());

            Assert.Equal(searches, workspace.Log.Entries().Count(e => e.Text.StartsWith("Searching ")));
        }

        [Fact]
        public void What_this_program_saved_itself_is_not_reported_as_changed()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk, s => s.AssetFolders.Add(@"E:\MMD"));
            workspace.Add(new[] { Projects });
            Assert.True(workspace.Apply().AllSaved);

            Assert.Equal(0, workspace.ReloadAll().Changed);
            workspace.Undo();
            Assert.Equal(0, workspace.ReloadAll().Changed);
        }

        [Fact]
        public void Projects_beside_one_that_was_added_by_itself_are_not_taken_in_but_its_effect_file_is()
        {
            FakeFileOps disk = DanceStory.Disk();
            byte[] effects = disk.Get(DanceStory.Emm);
            disk.RemoveFile(DanceStory.Emm);
            Workspace workspace = Started(disk);
            workspace.Add(new[] { DanceStory.Pmm });
            Assert.Equal(new[] { DanceStory.Pmm }, Loaded(workspace));

            disk.AddFile(DanceStory.Emm, effects);                       // MME saved it later
            disk.AddFile(@"C:\MMD\Projects\other.pmm", disk.Get(DanceStory.Pmm));
            workspace.ReloadAll();

            Assert.Equal(new[] { DanceStory.Emm, DanceStory.Pmm }, Loaded(workspace));
        }

        [Fact]
        public void A_project_taken_off_the_list_stays_off_until_it_is_added_again()
        {
            FakeFileOps disk = SaveAnother(DanceStory.Disk());
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Projects });
            workspace.Remove(workspace.Session.Projects.Where(p => p.FilePath == NewPmm || p.FilePath == NewEmm).ToArray());

            workspace.ReloadAll();
            Assert.Equal(new[] { DanceStory.Emm, DanceStory.Pmm }, Loaded(workspace));

            workspace.Add(new[] { NewPmm });
            Assert.Equal(4, workspace.Session.Projects.Count);
            Assert.Empty(workspace.Session.LeftOut);
        }

        [Fact]
        public void An_effect_file_taken_off_the_list_does_not_come_back_with_its_project()
        {
            Workspace workspace = Started(DanceStory.Disk());
            workspace.Add(new[] { DanceStory.Pmm });
            workspace.Remove(workspace.Session.Projects.Single(p => p.FilePath == DanceStory.Emm));

            workspace.ReloadAll();

            Assert.Equal(new[] { DanceStory.Pmm }, Loaded(workspace));
        }

        [Fact]
        public void A_folder_with_none_of_its_projects_left_in_the_list_is_forgotten()
        {
            FakeFileOps disk = DanceStory.Disk();
            disk.AddFile(@"C:\Elsewhere\solo.pmm", disk.Get(DanceStory.Pmm));
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Projects, @"C:\Elsewhere\solo.pmm" });
            Assert.Equal(new[] { Projects }, workspace.Session.Folders);

            workspace.Remove(workspace.Session.Projects.Where(p => p.FilePath != @"C:\Elsewhere\solo.pmm").ToArray());
            SaveAnother(disk);
            workspace.ReloadAll();

            Assert.Empty(workspace.Session.Folders);
            Assert.Empty(workspace.Session.LeftOut);
            Assert.Equal(new[] { @"C:\Elsewhere\solo.pmm" }, Loaded(workspace));
        }

        [Fact]
        public void Copies_made_by_MMBackup_are_passed_over()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Projects });

            disk.AddFile(@"C:\MMD\Projects\Backup_dance\(MMBackup)_dance_20261228_120000.pmm", disk.Get(DanceStory.Pmm));
            AddOutcome outcome = workspace.ReloadAll();

            Assert.Empty(outcome.Added);
            Assert.Empty(outcome.AutoBackups); // and nothing is asked about them
            Assert.Equal(2, workspace.Session.Projects.Count);
        }

        [Fact]
        public void The_folders_and_what_was_taken_off_are_remembered_with_the_session()
        {
            FakeFileOps disk = SaveAnother(DanceStory.Disk());
            Workspace first = Started(disk);
            first.Add(new[] { Projects });
            first.Remove(first.Session.Projects.Where(p => p.FilePath == NewPmm || p.FilePath == NewEmm).ToArray());
            first.Close();

            Workspace second = Started(disk);
            second.Reopen(second.LastSession);
            Assert.Equal(new[] { Projects }, second.Session.Folders);

            disk.AddFile(@"C:\MMD\Projects\third.pmm", disk.Get(DanceStory.Pmm));
            second.ReloadAll();
            Assert.Equal(new[] { DanceStory.Emm, DanceStory.Pmm, @"C:\MMD\Projects\third.pmm" }, Loaded(second));

            Assert.True(second.SetCodePage(936));     // starts a new session behind the scenes
            Assert.Equal(new[] { Projects }, second.Session.Folders);
            Assert.Equal(2, second.Session.LeftOut.Count);
        }

        [Fact]
        public void A_folder_that_is_not_there_right_now_is_kept_for_next_time()
        {
            FakeFileOps disk = DanceStory.Disk();
            Workspace workspace = Started(disk);
            workspace.Add(new[] { Projects });

            disk.MoveFolder(Projects, @"C:\MMD\Away");   // as when a drive is unplugged
            workspace.ReloadAll();
            disk.MoveFolder(@"C:\MMD\Away", Projects);
            SaveAnother(disk);
            workspace.ReloadAll();

            Assert.Equal(4, workspace.Session.Projects.Count);
            Assert.All(workspace.Session.Projects, p => Assert.True(p.CanBeChanged));
        }

        [Fact]
        public void What_was_not_reached_when_reading_was_stopped_is_read_by_the_next_reload()
        {
            FakeFileOps disk = SaveAnother(DanceStory.Disk());
            Workspace workspace = Started(disk);
            using (var cancel = new CancellationTokenSource())
                workspace.Add(new[] { Projects }, cancel.Token, step => { if (step.Done == 1) cancel.Cancel(); });
            Assert.InRange(workspace.Session.Projects.Count, 1, 3);

            workspace.ReloadAll();

            Assert.Equal(4, workspace.Session.Projects.Count);
        }
    }
}
