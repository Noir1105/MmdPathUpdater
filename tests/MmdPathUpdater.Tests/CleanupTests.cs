using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.IO;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// "Clean up backups": only backups made by this program, only of projects in the list,
    /// and never one that Undo or an interrupted update still needs.
    /// </summary>
    public class CleanupTests : IDisposable
    {
        private const string Data = @"C:\AppData\MmdPathUpdater";
        private const string Root = @"C:\MMD\Projects\_MmdPathUpdater_backup";

        public void Dispose() => Strings.Use(Strings.English);

        private static string Copy(string when, string name = "dance.pmm") => Root + "\\" + when + "\\" + name;

        private static FakeFileOps Disk(params string[] backups)
        {
            FakeFileOps disk = DanceStory.Disk();
            foreach (string backup in backups) disk.AddFile(backup, new byte[1048576]);
            return disk;
        }

        private static Workspace Started(FakeFileOps disk, params string[] projects)
        {
            new Settings { Language = Strings.English, CodePage = 932 }.Save(disk, Data);
            var workspace = new Workspace(disk, new FakeEnvironment(), Data, () => new DateTime(2026, 12, 28, 20, 0, 0));
            workspace.Writer.RetryDelayMs = 0;
            workspace.Start();
            workspace.Add(projects.Length == 0 ? new[] { DanceStory.Pmm } : projects);
            return workspace;
        }

        private static List<string> Offered(BackupCleanup plan, CleanupMode mode)
            => plan.Files(mode).Select(b => b.File).OrderBy(f => f, StringComparer.Ordinal).ToList();

        [Fact]
        public void The_newest_backup_of_each_project_stays_unless_the_user_wants_more_gone()
        {
            FakeFileOps disk = Disk(Copy("2026-12-01 10.00.00"), Copy("2026-12-02 10.00.00"), Copy("2026-12-02 10.00.00", "dance.emm"),
                                    Copy("2026-12-03 10.00.00"));
            Workspace workspace = Started(disk);

            BackupCleanup plan = workspace.PlanCleanup();

            Assert.Equal(new[] { Copy("2026-12-01 10.00.00"), Copy("2026-12-02 10.00.00") }, Offered(plan, CleanupMode.OlderOnly));
            Assert.Equal(4, plan.Count(CleanupMode.AllButLastUpdate));
            Assert.Equal(2 * 1048576, plan.Size(CleanupMode.OlderOnly));
            Assert.Empty(disk.Bin); // looking changes nothing

            CleanupOutcome outcome = workspace.CleanUpBackups(plan, CleanupMode.OlderOnly);

            Assert.Equal(2, outcome.Deleted);
            Assert.Equal(new[] { Copy("2026-12-01 10.00.00"), Copy("2026-12-02 10.00.00") }, disk.Bin.OrderBy(f => f, StringComparer.Ordinal));
            Assert.False(disk.FolderExists(Root + @"\2026-12-01 10.00.00"));     // empty now
            Assert.True(disk.FileExists(Copy("2026-12-02 10.00.00", "dance.emm")));
            Assert.True(disk.FileExists(Copy("2026-12-03 10.00.00")));
            Assert.Equal("Deleted 2 old backups (2.0 MB).", workspace.Log.Entries().Last().Text);
        }

        [Fact]
        public void Several_updates_in_one_second_are_told_apart()
        {
            const string second = "2026-12-01 10.00.00";
            Workspace workspace = Started(Disk(Copy(second), Copy(second + " (2)"), Copy(second + " (10)")));

            Assert.Equal(new[] { Copy(second + " (2)"), Copy(second) }.OrderBy(f => f, StringComparer.Ordinal),
                         Offered(workspace.PlanCleanup(), CleanupMode.OlderOnly));
        }

        [Fact]
        public void The_last_update_can_still_be_undone_afterwards()
        {
            FakeFileOps disk = Disk(Copy("2026-12-01 10.00.00"), Copy("2026-12-01 10.00.00", "dance.emm"));
            byte[] pmm = disk.Get(DanceStory.Pmm), emm = disk.Get(DanceStory.Emm);
            Workspace workspace = Started(disk);
            workspace.Locate(workspace.Session.RowFor(@"D:\Effects\ikClut\ikClut.x"), @"E:\MMD\Effects\ikClut\ikClut.x");
            Assert.True(workspace.Apply().AllSaved);
            Assert.NotEqual(pmm, disk.Get(DanceStory.Pmm));

            BackupCleanup plan = workspace.PlanCleanup();
            Assert.Equal(2, plan.Count(CleanupMode.AllButLastUpdate));
            workspace.CleanUpBackups(plan, CleanupMode.AllButLastUpdate);
            Assert.Equal(0, workspace.PlanCleanup().Count(CleanupMode.AllButLastUpdate));

            workspace.Undo();
            Assert.Equal(pmm, disk.Get(DanceStory.Pmm));
            Assert.Equal(emm, disk.Get(DanceStory.Emm));
        }

        [Fact]
        public void What_an_interrupted_update_needs_is_not_offered()
        {
            string backup = Copy("2026-12-01 10.00.00");
            FakeFileOps disk = Disk(backup, Copy("2026-12-02 10.00.00"));
            Workspace workspace = Started(disk);
            var notes = new ApplyJournal
            {
                Started = "2026-12-01 10.00.00",
                Entries = new List<JournalEntry>
                {
                    new JournalEntry { File = DanceStory.Pmm, Backup = backup, Before = "a", After = "b", Changes = new List<JournalChange>() }
                }
            };
            notes.Save(disk, Data + @"\update-in-progress.json");

            Assert.Equal(new[] { Copy("2026-12-02 10.00.00") }, Offered(workspace.PlanCleanup(), CleanupMode.AllButLastUpdate));
        }

        [Fact]
        public void Nothing_else_in_those_folders_is_offered()
        {
            FakeFileOps disk = Disk(
                Copy("2026-12-01 10.00.00", "other.pmm"),                 // a project that is not in the list
                Copy("2026-12-01 10.00.00", "notes.txt"),                 // the user's own file
                Copy("my own copy"),                                      // the user's own folder
                Root + @"\dance.pmm",
                @"C:\MMD\Projects\2026-12-01 10.00.00\dance.pmm",         // not in a backup folder
                @"C:\MMD\Projects\Backup_dance\(MMBackup)_dance_20261201_100000.pmm");
            Workspace workspace = Started(disk);

            Assert.Equal(0, workspace.PlanCleanup().Count(CleanupMode.AllButLastUpdate));
        }

        [Fact]
        public void A_folder_that_is_a_link_to_somewhere_else_is_left_alone()
        {
            FakeFileOps disk = Disk(@"C:\Elsewhere\dance.pmm", Copy("2026-12-02 10.00.00"));
            disk.AddLink(Root + @"\2026-12-01 10.00.00", @"C:\Elsewhere");

            Assert.Equal(new[] { Copy("2026-12-02 10.00.00") }, Offered(Started(disk).PlanCleanup(), CleanupMode.AllButLastUpdate));
        }

        [Fact]
        public void Backups_of_a_project_that_is_gone_may_be_all_that_is_left_of_it()
        {
            FakeFileOps disk = Disk(Copy("2026-12-01 10.00.00"), Copy("2026-12-02 10.00.00"));
            Workspace workspace = Started(disk);
            disk.RemoveFile(DanceStory.Pmm);

            Assert.Equal(0, workspace.PlanCleanup().Count(CleanupMode.AllButLastUpdate));
        }

        [Fact]
        public void The_backups_of_the_credit_database_count_too()
        {
            const string manager = @"C:\Tools\MCM";
            string old = manager + @"\_MmdPathUpdater_backup\2026-12-01 10.00.00\DataBase.xml";
            FakeFileOps disk = Disk(old, manager + @"\_MmdPathUpdater_backup\2026-12-02 10.00.00\DataBase.xml", manager + @"\DataBase.xml");
            Workspace workspace = Started(disk);
            Assert.True(workspace.SetCreditManager(manager));

            Assert.Equal(new[] { old }, Offered(workspace.PlanCleanup(), CleanupMode.OlderOnly));
        }

        [Fact]
        public void A_backup_that_cannot_be_deleted_is_reported_and_the_others_go()
        {
            FakeFileOps disk = Disk(Copy("2026-12-01 10.00.00"), Copy("2026-12-02 10.00.00"), Copy("2026-12-03 10.00.00"));
            Workspace workspace = Started(disk);
            disk.FailWhen = (operation, path) => operation == "recycle" && path == Copy("2026-12-01 10.00.00") ? FakeFileOps.InUse() : null;

            CleanupOutcome outcome = workspace.CleanUpBackups(workspace.PlanCleanup(), CleanupMode.OlderOnly);

            Assert.Equal(1, outcome.Deleted);
            Assert.Equal(1, outcome.NotDeleted);
            Assert.True(disk.FileExists(Copy("2026-12-01 10.00.00")));
            Assert.Contains(workspace.Log.Entries(), e => e.Text == "1 backup couldn't be deleted. It may be open in other software.");
        }

        [Theory]
        [InlineData(1, "0.1 MB")]
        [InlineData(1048576 * 3 / 2, "1.5 MB")]
        [InlineData(1048576L * 34, "34 MB")]
        [InlineData(1048576L * 1536, "1.5 GB")]
        public void Sizes_are_said_the_way_people_read_them(long size, string text)
            => Assert.Equal(text.Replace(".", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator),
                            BackupCleanup.Megabytes(size));
    }
}
