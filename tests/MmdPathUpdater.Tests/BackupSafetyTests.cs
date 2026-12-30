using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Tests.Mocks;
using MmdPathUpdater.Text;
using Xunit;
using static MmdPathUpdater.Tests.Mocks.Made;
using Item = MmdPathUpdater.Tests.Mocks.CreditProjectBuilder;
using List = MmdPathUpdater.Tests.Mocks.CreditListBuilder;

namespace MmdPathUpdater.Tests
{
    /// <summary>
    /// Two things going wrong at once: a project that is in use and then saved, a save that fails
    /// and an Undo later on, a cleanup while the notes cannot be read. Whatever happens, a version
    /// of a project that exists nowhere else is never replaced or deleted.
    /// </summary>
    [Collection(LanguageCollection.Name)]
    public class BackupSafetyTests : IDisposable
    {
        private const string One = @"C:\Mine\one.pmm";
        private const string Two = @"C:\Mine\two.pmm";
        private const string Backups = @"C:\Mine\_MmdPathUpdater_backup\";
        private const string Notes = @"\last-update.json", Interrupted = @"\update-in-progress.json";

        private static readonly byte[] SavedInMmd = Pmm(@"C:\Old\a.pmx", @"C:\Old\new.pmx");

        public void Dispose() => Strings.Use(Strings.English);

        /// <summary>Two projects that use the same model, which has moved.</summary>
        private static FakeFileOps Disk() => new FakeFileOps().AddFile(One, Pmm(@"C:\Old\a.pmx")).AddFile(Two, Pmm(@"C:\Old\a.pmx", @"C:\Old\a.pmx")).AddFile(@"E:\New\a.pmx");

        /// <summary>These projects with their fixes chosen but not saved.</summary>
        private static Workspace Ready(FakeFileOps disk, params string[] projects)
        {
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(projects.Length == 0 ? new[] { One, Two } : projects);
            work.AddRule(@"C:\Old", @"E:\New");
            Assert.True(work.CanApply);
            return work;
        }

        private static Workspace Updated(FakeFileOps disk, params string[] projects)
        {
            Workspace work = Ready(disk, projects);
            Assert.True(work.Apply().AllSaved);
            return work;
        }

        private static ApplyItem Of(ApplyResult result, string file) => result.Items.Single(i => i.FilePath == file);

        private static bool Temps(FakeFileOps disk) => disk.AllFiles.Any(f => f.EndsWith(SafeWriter.TempSuffix, StringComparison.Ordinal));

        /// <summary>A disk that damages everything that is swapped in for this file, so that the original cannot be put back either.</summary>
        private static Func<string, string, byte[], byte[]> Damage(string file)
            => (step, path, bytes) => step == "swap" && path == file ? bytes.Take(50).ToArray() : bytes;

        /// <summary>Saving this project went wrong, and it is left damaged.</summary>
        private static Workspace LeftDamaged(FakeFileOps disk, params string[] projects)
        {
            Workspace work = Ready(disk, projects);
            disk.Tamper = Damage(One);
            Assert.Equal(ApplyOutcome.NeedsHelp, Of(work.Apply().Result, One).Outcome);
            disk.Tamper = null;
            return work;
        }

        // ---- Saved by MMD while it is being updated ----------------------------------------

        [Theory]
        [InlineData(1)]    // MMD is done after a moment: the next attempt would go through
        [InlineData(4)]    // it is only done after the last attempt
        public void What_MMD_saves_while_an_update_waits_for_the_file_is_left_alone(int savedAt)
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk);
            int attempt = 0;
            disk.FailWhen = (step, path) =>
            {
                if (step != "swap" || path != One || ++attempt > savedAt) return null;
                if (attempt == savedAt) disk.AddFile(One, SavedInMmd);
                return FakeFileOps.InUse();
            };

            ApplyResult result = work.Apply().Result;

            Assert.Equal(SavedInMmd, disk.Get(One));
            Assert.Equal(ApplyOutcome.NotChanged, Of(result, One).Outcome);
            Assert.Equal(ProblemCode.ChangedOutside, Of(result, One).Problems.Single().Code);
            Assert.Equal(ApplyOutcome.Updated, Of(result, Two).Outcome);
            Assert.False(Temps(disk));
        }

        [Fact]
        public void What_MMD_saves_while_Undo_waits_for_the_file_is_left_alone_and_asked_about()
        {
            FakeFileOps disk = Disk();
            Workspace work = Updated(disk);
            int blocked = 1;
            disk.FailWhen = (step, path) =>
            {
                if (step != "swap" || path != One || blocked-- <= 0) return null;
                disk.AddFile(One, SavedInMmd);
                return FakeFileOps.InUse();
            };

            ApplyResult result = work.Undo();

            Assert.Equal(SavedInMmd, disk.Get(One));
            Assert.Equal(ApplyOutcome.NotChanged, Of(result, One).Outcome);
            Assert.Equal(ProblemCode.ChangedOutside, Of(result, One).Problems.Single().Code);
            Assert.Equal(ApplyOutcome.PutBack, Of(result, Two).Outcome);
            Assert.NotNull(work.LastUpdate());
            Assert.False(Temps(disk));
        }

        [Fact]
        public void What_MMD_saves_right_after_the_swap_is_kept_as_a_copy()
        {
            FakeFileOps disk = Disk();
            byte[] before = disk.Get(One);
            Workspace work = Ready(disk);
            int swaps = 0;
            disk.Tamper = (step, path, bytes) => step == "swap" && path == One && swaps++ == 0 ? SavedInMmd : bytes;

            ApplyItem item = Of(work.Apply().Result, One);

            Assert.Equal(ApplyOutcome.PutBack, item.Outcome);
            Assert.Equal(before, disk.Get(One));
            Assert.Equal(SavedInMmd, disk.Get(item.KeptAs));
            Assert.Equal(before, disk.Get(item.BackupPath));
        }

        // ---- Saved, but it cannot be checked ------------------------------------------------

        /// <summary>From the moment the new version is in place, MMD holds the project: it cannot be read, this many times.</summary>
        private static void HeldAfterTheSwap(FakeFileOps disk, int reads, Action<string, string> alsoOn = null)
        {
            bool swapped = false;
            disk.FailWhen = (step, path) =>
            {
                alsoOn?.Invoke(swapped ? step : "", path);
                if (step == "swap" && path == One) swapped = true;
                return swapped && step == "read" && path == One && reads-- > 0 ? FakeFileOps.InUse() : null;
            };
        }

        [Theory]
        [InlineData(true)]   // MMD is done while the original is being fetched from the backup
        [InlineData(false)]  // MMD is done after the update
        public void What_MMD_saves_while_the_result_cannot_be_checked_is_never_replaced_unasked(bool during)
        {
            FakeFileOps disk = Disk();
            byte[] before = disk.Get(One);
            Workspace work = Ready(disk, One);
            HeldAfterTheSwap(disk, int.MaxValue, (step, path) =>
            {
                if (during && step == "read" && path.StartsWith(Backups, StringComparison.Ordinal)) disk.AddFile(One, SavedInMmd);
            });

            ApplyItem item = Of(work.Apply().Result, One);
            disk.FailWhen = null;
            disk.AddFile(One, SavedInMmd);
            Assert.DoesNotContain("swap " + One, disk.Log.Skip(disk.Log.IndexOf("swap " + One) + 1)); // only the update itself wrote there

            Assert.Equal(ApplyOutcome.NeedsHelp, item.Outcome);
            Assert.Equal(ProblemCode.NotChecked, item.Problems.Single().Code); // whose advice is not to copy the backup over it at once
            Assert.Equal(ProblemCode.ChangedOutside, Of(work.Undo(), One).Problems.Single().Code);
            Assert.Equal(SavedInMmd, disk.Get(One));

            ApplyItem undone = Of(work.Undo(evenIfChangedSince: true), One);
            Assert.Equal(before, disk.Get(One));
            Assert.Equal(SavedInMmd, disk.Get(undone.KeptAs));
        }

        [Fact]
        public void A_project_that_can_be_read_a_moment_later_was_saved_after_all()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, One);
            HeldAfterTheSwap(disk, 5);
            Assert.Equal(ApplyOutcome.Updated, Of(work.Apply().Result, One).Outcome);
        }

        [Fact]
        public void What_MMD_has_saved_by_then_is_kept_as_a_copy()
        {
            FakeFileOps disk = Disk();
            byte[] before = disk.Get(One);
            Workspace work = Ready(disk, One);
            int swaps = 0;
            disk.Tamper = (step, path, bytes) => step == "swap" && path == One && swaps++ == 0 ? SavedInMmd : bytes;
            HeldAfterTheSwap(disk, 5);

            ApplyItem item = Of(work.Apply().Result, One);

            Assert.Equal(ApplyOutcome.PutBack, item.Outcome);
            Assert.Equal(before, disk.Get(One));
            Assert.Equal(SavedInMmd, disk.Get(item.KeptAs));
        }

        [Fact]
        public void Without_room_for_a_copy_what_is_there_is_left_alone()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, One);
            bool swapped = false;
            disk.Tamper = (step, path, bytes) => step == "swap" && path == One ? SavedInMmd : bytes;
            disk.FailWhen = (step, path) =>
            {
                swapped |= step == "swap" && path == One;
                return swapped && step == "backup" ? FakeFileOps.DiskFull() : null;
            };

            ApplyItem item = Of(work.Apply().Result, One);

            Assert.Equal(SavedInMmd, disk.Get(One));
            Assert.Null(item.KeptAs);
            Assert.Equal(ProblemCode.NotChecked, item.Problems.Single().Code);
            disk.FailWhen = null;
            disk.Tamper = null;
            Assert.Equal(ProblemCode.ChangedOutside, Of(work.Undo(), One).Problems.Single().Code);
        }

        [Fact]
        public void What_MMD_saves_while_the_original_cannot_be_put_back_is_not_taken_for_damage()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, One);
            int swaps = 0;
            disk.Tamper = Damage(One);
            disk.FailWhen = (step, path) =>
            {
                if (step != "swap" || path != One || ++swaps == 1) return null;
                if (swaps == 5) disk.AddFile(One, SavedInMmd); // right after the last attempt
                return FakeFileOps.InUse();
            };
            Assert.Equal(ApplyOutcome.NeedsHelp, Of(work.Apply().Result, One).Outcome);
            disk.FailWhen = null;
            disk.Tamper = null;

            Assert.Equal(ProblemCode.ChangedOutside, Of(work.Undo(), One).Problems.Single().Code);
            Assert.Equal(SavedInMmd, disk.Get(One));
        }

        [Fact]
        public void A_damaged_project_that_was_locked_at_the_time_is_not_forgotten()
        {
            FakeFileOps disk = Disk();
            byte[] before = disk.Get(One);
            Workspace work = Ready(disk, One);
            disk.Tamper = Damage(One);
            HeldAfterTheSwap(disk, int.MaxValue);
            string backup = Of(work.Apply().Result, One).BackupPath;
            disk.FailWhen = null;
            disk.Tamper = null;
            byte[] damaged = disk.Get(One);
            work.Close();

            Workspace next = Updated(disk, Two);

            Assert.Contains(backup, next.Writer.NeededBackups());
            Assert.Equal(ProblemCode.ChangedOutside, Of(next.Undo(), One).Problems.Single().Code); // nobody knows that it is damaged, so: asked
            ApplyItem undone = Of(next.Undo(evenIfChangedSince: true), One);
            Assert.Equal(before, disk.Get(One));
            Assert.Equal(damaged, disk.Get(undone.KeptAs));
            Assert.NotEqual("one.pmm", PathText.FileName(undone.KeptAs)); // never taken for a backup of the project
        }

        [Fact]
        public void A_damaged_project_whose_drive_was_disconnected_at_the_time_is_not_forgotten()
        {
            const string other = @"E:\Other\three.pmm";
            FakeFileOps disk = Disk().AddFile(other, Pmm(@"C:\Old\a.pmx"));
            Workspace work = Ready(disk, One);
            disk.Tamper = Damage(One);
            bool swapped = false, gone = false;
            disk.FailWhen = (step, path) =>
            {
                if (step == "swap" && path == One) swapped = true;
                else if (swapped && !gone && path == One)
                {
                    gone = true;
                    disk.MoveFolder(@"C:\Mine", @"C:\Unplugged");
                }

                return null;
            };
            Assert.Equal(ApplyOutcome.NeedsHelp, Of(work.Apply().Result, One).Outcome);
            disk.FailWhen = null;
            disk.Tamper = null;
            work.Close();
            disk.MoveFolder(@"C:\Unplugged", @"C:\Mine");

            Assert.Contains(Updated(disk, other).LastUpdate().Entries, e => e.File == One);
        }

        // ---- The backup itself -------------------------------------------------------------

        private const string Good = Backups + @"2020-01-01 10.00.00\one.pmm"; // from an update long ago

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_half_written_backup_never_takes_the_place_of_a_good_one(bool powerCut)
        {
            FakeFileOps disk = Disk().AddFile(Good, Pmm(@"C:\Older\a.pmx"));
            Workspace work = Ready(disk, One);
            disk.FailWhen = (step, path) =>
            {
                if (step != "backup") return null;
                disk.AddFile(path, new byte[50]);
                return powerCut ? (Exception)new PowerCut() : FakeFileOps.DiskFull();
            };
            if (powerCut) Assert.Throws<PowerCut>(() => work.Apply());
            else Assert.Equal(ProblemCode.DiskFull, Of(work.Apply().Result, One).Problems.Single().Code);
            disk.FailWhen = null;

            Workspace next = WorkspaceTests.Started(disk);
            next.Add(new[] { One });
            Assert.Equal(0, next.PlanCleanup().Count(CleanupMode.OlderOnly));

            if (powerCut) next.PutBackUnfinished(next.Unfinished()); // which clears the leftovers away
            Assert.False(Temps(disk));
        }

        [Fact]
        public void A_damaged_version_that_was_kept_does_not_count_as_the_newest_backup()
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, One);
            int swaps = 0;
            disk.Tamper = (step, path, bytes) => step == "swap" && path == One && swaps++ == 0 ? bytes.Take(50).ToArray() : bytes;

            ApplyItem item = Of(work.Apply().Result, One);

            Assert.Equal(ApplyOutcome.PutBack, item.Outcome);
            Assert.Equal(50, disk.Get(item.KeptAs).Length);
            Assert.Equal(0, work.PlanCleanup().Count(CleanupMode.OlderOnly));
            Assert.Equal(item.BackupPath, work.PlanCleanup().Files(CleanupMode.AllButLastUpdate).Single().File);
            Assert.Contains(work.Log.Entries(), e => e.Text == "Backup of one (after saving).pmm kept in " + PathText.Folder(item.KeptAs));
        }

        [Fact]
        public void A_backup_is_written_through_to_the_disk_and_not_left_to_a_copy_by_Windows()
        {
            FakeFileOps disk = Disk();
            byte[] before = disk.Get(One);
            ApplyItem item = Of(Ready(disk).Apply().Result, One);

            Assert.Equal(before, disk.Get(item.BackupPath));
            Assert.DoesNotContain(disk.Log, line => line.StartsWith("copy ", StringComparison.Ordinal));
            int written = disk.Log.IndexOf("write " + item.BackupPath + SafeWriter.TempSuffix), named = disk.Log.IndexOf("name " + item.BackupPath);
            Assert.InRange(written, 0, named);
            Assert.InRange(named, written, disk.Log.IndexOf("swap " + One));
        }

        // ---- Left damaged, and Undo later ---------------------------------------------------

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Undo_puts_back_a_project_that_was_left_damaged(bool alone)
        {
            FakeFileOps disk = Disk();
            byte[] one = disk.Get(One), two = disk.Get(Two);
            Workspace work = LeftDamaged(disk, alone ? new[] { One } : new[] { One, Two });
            Assert.NotEqual(one, disk.Get(One));
            work.Close();

            Workspace next = WorkspaceTests.Started(disk);
            ApplyResult result = next.Undo();

            Assert.Equal(ApplyOutcome.PutBack, Of(result, One).Outcome); // without asking: nobody has worked on it since
            Assert.Equal(one, disk.Get(One));
            Assert.Equal(two, disk.Get(Two));
            Assert.Null(next.LastUpdate());
        }

        /// <summary>Windows gave up half-way through the swap: the old file is gone, the new one not there.</summary>
        private static Workspace Vanished(FakeFileOps disk)
        {
            Workspace work = Ready(disk);
            disk.FailWhen = (step, path) =>
            {
                if (step != "swap" || path != One) return null;
                disk.RemoveFile(One);
                return new IOException("The replacement could not be renamed.", unchecked((int)0x80070498));
            };
            Assert.Equal(ApplyOutcome.NeedsHelp, Of(work.Apply().Result, One).Outcome);
            disk.FailWhen = null;
            return work;
        }

        [Fact]
        public void Undo_puts_back_a_project_that_vanished_while_it_was_saved()
        {
            FakeFileOps disk = Disk();
            byte[] one = disk.Get(One);
            Workspace work = Vanished(disk);

            Assert.Equal(ApplyOutcome.PutBack, Of(work.Undo(), One).Outcome);
            Assert.Equal(one, disk.Get(One));
        }

        [Fact]
        public void When_Undo_cannot_put_it_back_either_it_says_so_and_can_be_tried_again()
        {
            FakeFileOps disk = Disk();
            byte[] one = disk.Get(One);
            Workspace work = LeftDamaged(disk);
            disk.FailWhen = (step, path) => step == "swap" && path == One ? FakeFileOps.InUse() : null;

            Assert.Equal(ProblemCode.FileInUse, Of(work.Undo(), One).Problems.Single().Code);
            disk.FailWhen = null;

            work.Undo();
            Assert.Equal(one, disk.Get(One));
            Assert.Null(work.LastUpdate());
        }

        [Fact]
        public void A_damaged_project_is_not_forgotten_when_another_one_is_updated()
        {
            FakeFileOps disk = Disk();
            byte[] one = disk.Get(One), two = disk.Get(Two);
            Workspace work = LeftDamaged(disk, One);
            string backup = work.LastUpdate().Entries.Single().Backup;
            work.Close();

            Workspace next = Updated(disk, Two);

            Assert.Contains(backup, next.Writer.NeededBackups()); // "Clean up backups" leaves it alone
            ApplyResult result = next.Undo();
            Assert.All(result.Items, i => Assert.Equal(ApplyOutcome.PutBack, i.Outcome));
            Assert.Equal(one, disk.Get(One));
            Assert.Equal(two, disk.Get(Two));
        }

        // ---- An update that only did damage ------------------------------------------------------

        [Theory]
        [InlineData(true)]   // a project
        [InlineData(false)]  // the database of MMD Credit Manager
        public void A_failed_update_does_not_take_away_Undo_for_the_last_good_one(bool project)
        {
            string failed = project ? One : List.File;
            FakeFileOps disk = Disk().AddFile(@"E:\New\Hall\hall.x").AddFile(List.File, Entries(@"C:\Old\Hall"));
            byte[] before = disk.Get(failed), two = disk.Get(Two);
            Workspace first = WorkspaceTests.Started(disk, null, s => s.CreditManagerFolder = List.Folder);
            first.Add(new[] { Two });
            first.AddRule(@"C:\Old", @"E:\New");
            string good = Of(first.Apply().Result, Two).BackupPath;
            first.Close();

            disk.Tamper = Damage(failed);
            Workspace next = project ? Ready(disk, One) : WorkspaceTests.Started(disk);
            ApplyItem item = project ? Of(next.Apply().Result, One) : next.UpdateCredits(next.PlanCredits(), CreditMode.AddOnly);
            disk.Tamper = null;
            Assert.Equal(ApplyOutcome.NeedsHelp, item.Outcome);

            Assert.Contains(good, next.Writer.NeededBackups());
            Assert.Contains(item.BackupPath, next.Writer.NeededBackups());
            ApplyResult result = next.Undo();
            Assert.Equal(2, result.Count(ApplyOutcome.PutBack));
            Assert.Equal(two, disk.Get(Two));
            Assert.Equal(before, disk.Get(failed));
            Assert.Null(next.LastUpdate());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_project_in_both_keeps_both_backups(bool workedOnBetween)
        {
            FakeFileOps disk = Disk();
            byte[] original = disk.Get(One), own = Pmm(@"E:\New\a.pmx", @"E:\New\a.pmx");
            Workspace first = Updated(disk);
            string good = first.LastUpdate().Entries.Single(e => e.File == One).Backup;
            first.Close();
            if (workedOnBetween) disk.AddFile(One, own);
            disk.MoveFolder(@"E:\New", @"E:\Newer");

            Workspace next = WorkspaceTests.Started(disk);
            next.Add(new[] { One });
            next.AddRule(@"E:\New", @"E:\Newer");
            disk.Tamper = Damage(One);
            ApplyItem item = Of(next.Apply().Result, One);
            disk.Tamper = null;
            Assert.Equal(ApplyOutcome.NeedsHelp, item.Outcome);

            Assert.Contains(good, next.Writer.NeededBackups());
            Assert.Contains(item.BackupPath, next.Writer.NeededBackups());
            Assert.Equal(2, next.Undo().Count(ApplyOutcome.PutBack));
            Assert.Equal(workedOnBetween ? own : original, disk.Get(One)); // never further back than the user's own work
        }

        [Fact]
        public void A_damaged_project_is_not_forgotten_when_only_the_database_is_updated()
        {
            FakeFileOps disk = Disk().AddFile(@"E:\New\Hall\hall.x").AddFile(List.File, Entries(@"C:\Old\Hall"));
            byte[] one = disk.Get(One), list = disk.Get(List.File);
            WorkspaceTests.Started(disk, null, s => s.CreditManagerFolder = List.Folder).Close();
            Workspace work = LeftDamaged(disk, One);
            string backup = work.LastUpdate().Entries.Single().Backup;
            work.Close();

            Workspace next = WorkspaceTests.Started(disk);
            next.Add(new[] { One });
            Assert.Equal(ApplyOutcome.Updated, next.UpdateCredits(next.PlanCredits(), CreditMode.AddOnly).Outcome);

            Assert.DoesNotContain(next.PlanCleanup().Files(CleanupMode.AllButLastUpdate), b => b.File == backup);
            Assert.Equal(2, next.Undo().Count(ApplyOutcome.PutBack));
            Assert.Equal(one, disk.Get(One));
            Assert.Equal(list, disk.Get(List.File));
        }

        // ---- Damaged, and then deleted by the user --------------------------------------------------

        private static void Delete(FakeFileOps disk, Workspace work)
        {
            disk.RemoveFile(work.LastUpdate().Entries.Single(e => e.File == One).Backup);
            disk.RemoveFile(One);
        }

        [Fact]
        public void A_damaged_project_the_user_has_deleted_does_not_come_back_with_the_next_update()
        {
            FakeFileOps disk = Disk();
            Workspace work = LeftDamaged(disk, One);
            Delete(disk, work);
            work.Close();

            Workspace next = Updated(disk, Two);

            Assert.Equal(Two, next.LastUpdate().Entries.Single().File);
            Assert.Equal(ApplyOutcome.PutBack, next.Undo().Items.Single().Outcome);
            Assert.Null(next.LastUpdate());
        }

        [Fact]
        public void Undo_mentions_a_deleted_project_once()
        {
            FakeFileOps disk = Disk();
            Workspace work = LeftDamaged(disk);
            Delete(disk, work);
            disk.FailWhen = (step, path) => step == "swap" && path == Two ? FakeFileOps.InUse() : null;

            ApplyItem gone = Of(work.Undo(), One);
            Assert.Equal(ProblemCode.FileMissing, gone.Problems.Single().Code);
            disk.FailWhen = null;

            Assert.Equal(Two, work.Undo().Items.Single().FilePath);
            Assert.Null(work.LastUpdate());
        }

        [Fact]
        public void A_damaged_project_on_a_disconnected_drive_is_not_forgotten()
        {
            const string other = @"E:\Other\three.pmm";
            FakeFileOps disk = Disk().AddFile(other, Pmm(@"C:\Old\a.pmx"));
            byte[] one = disk.Get(One);
            LeftDamaged(disk, One).Close();
            disk.MoveFolder(@"C:\Mine", @"C:\Unplugged");

            Workspace next = Updated(disk, other);
            Assert.Contains(next.LastUpdate().Entries, e => e.File == One);
            next.Undo();
            Assert.NotNull(next.LastUpdate());

            disk.MoveFolder(@"C:\Unplugged", @"C:\Mine");
            next.Undo();
            Assert.Equal(one, disk.Get(One));
            Assert.Null(next.LastUpdate());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void A_project_the_user_has_put_right_is_their_own_again(bool vanished)
        {
            FakeFileOps disk = Disk();
            Workspace work = vanished ? Vanished(disk) : LeftDamaged(disk);
            disk.AddFile(One, SavedInMmd); // copied back by hand, then worked on in MMD

            Assert.Equal(ProblemCode.ChangedOutside, Of(work.Undo(), One).Problems.Single().Code);
            Assert.Equal(SavedInMmd, disk.Get(One));
            work.Close();

            Assert.Equal(Two, Updated(disk, Two).LastUpdate().Entries.Single().File); // and later updates no longer mention it
        }

        [Fact]
        public void A_project_left_damaged_by_Finish_updating_can_be_undone_once_the_rest_is_finished()
        {
            FakeFileOps disk = Disk();
            byte[] one = disk.Get(One), two = disk.Get(Two);
            Workspace work = Ready(disk);
            disk.FailWhen = (step, path) => step == "swap" && path == One ? new PowerCut() : null;
            Assert.Throws<PowerCut>(() => work.Apply());

            Workspace next = WorkspaceTests.Started(disk);
            disk.Tamper = Damage(One);
            disk.FailWhen = (step, path) => step == "swap" && path == Two ? FakeFileOps.InUse() : null;
            ApplyResult first = next.FinishUpdate(next.Unfinished()).Result;
            Assert.True(first.Unfinished);
            Assert.Equal(ApplyOutcome.NeedsHelp, Of(first, One).Outcome);
            disk.Tamper = null;
            disk.FailWhen = null;

            ApplyResult second = next.FinishUpdate(next.Unfinished()).Result;
            Assert.Equal(ApplyOutcome.NeedsHelp, Of(second, One).Outcome);
            Assert.Equal(ApplyOutcome.Updated, Of(second, Two).Outcome);
            Assert.Null(next.Unfinished());

            next.Undo();
            Assert.Equal(one, disk.Get(One));
            Assert.Equal(two, disk.Get(Two));
        }

        private sealed class PowerCut : Exception
        {
        }

        [Theory]
        [InlineData(List.File)]
        [InlineData(Item.File)]
        public void Undo_puts_back_a_damaged_file_of_MMD_Credit_Manager_together_with_the_projects(string damaged)
        {
            FakeFileOps disk = Disk().AddFile(@"E:\New\Hall\hall.x").AddFile(List.File, Entries(@"C:\Old\Hall")).AddFile(Item.File, Items(@"C:\Old\Hall"));
            byte[] one = disk.Get(One), list = disk.Get(List.File), item = disk.Get(Item.File);
            Workspace work = WorkspaceTests.Started(disk, null, WithDatabase);
            work.Add(new[] { One });
            work.AddCreditProjects(new[] { Item.File });
            work.AddRule(@"C:\Old", @"E:\New");
            disk.Tamper = Damage(damaged);
            ApplyReport report = work.Apply();
            disk.Tamper = null;
            Assert.Equal(ApplyOutcome.NeedsHelp, report.Credits.Single(c => c.File == damaged).Item.Outcome);
            Assert.True(report.Credits.Single(c => c.File != damaged).Updated);

            ApplyResult result = work.Undo();

            Assert.Equal(3, result.Count(ApplyOutcome.PutBack));
            Assert.Equal(one, disk.Get(One));
            Assert.Equal(list, disk.Get(List.File));
            Assert.Equal(item, disk.Get(Item.File));
            Assert.Null(work.LastUpdate());
        }

        // ---- Restoring over newer work ------------------------------------------------------

        [Fact]
        public void Newer_work_is_kept_in_the_backup_folder_when_the_original_replaces_it()
        {
            FakeFileOps disk = Disk();
            byte[] one = disk.Get(One);
            Workspace work = Updated(disk);
            disk.AddFile(One, SavedInMmd);

            ApplyItem item = Of(work.Undo(evenIfChangedSince: true), One);

            Assert.Equal(one, disk.Get(One));
            Assert.StartsWith(Backups, item.KeptAs);
            Assert.NotEqual(item.BackupPath, item.KeptAs);
            Assert.Equal(SavedInMmd, disk.Get(item.KeptAs));
            Assert.Equal(one, disk.Get(item.BackupPath));
            Assert.Contains(work.Log.Entries(), e => e.Text == "Backup of one.pmm kept in " + PathText.Folder(item.KeptAs));
        }

        [Fact]
        public void Without_a_copy_of_the_newer_work_the_original_is_not_restored()
        {
            FakeFileOps disk = Disk();
            Workspace work = Updated(disk);
            disk.AddFile(One, SavedInMmd);
            disk.FailWhen = (step, path) => step == "backup" ? FakeFileOps.DiskFull() : null;

            ApplyResult result = work.Undo(evenIfChangedSince: true);

            Assert.Equal(SavedInMmd, disk.Get(One));
            Assert.Equal(ProblemCode.DiskFull, Of(result, One).Problems.Single().Code);
            Assert.NotNull(work.LastUpdate());
        }

        // ---- "Clean up backups" while the notes cannot be read --------------------------------

        [Theory]
        [InlineData(Notes, true)]
        [InlineData(Notes, false)]
        [InlineData(Interrupted, true)]
        [InlineData(Interrupted, false)]
        public void Nothing_is_deleted_while_nobody_knows_what_Undo_needs(string notes, bool blocked)
        {
            FakeFileOps disk = Disk();
            Workspace work = Updated(disk);
            BackupCleanup before = work.PlanCleanup();
            string file = disk.AllFiles.Single(f => f.EndsWith(Notes, StringComparison.Ordinal)).Replace(Notes, notes);
            if (blocked)
            {
                if (notes == Interrupted) disk.AddFile(file, new byte[1]);
                disk.FailWhen = (step, path) => step == "read" && path == file ? FakeFileOps.InUse() : null;
            }
            else disk.AddFile(file, new byte[] { 1, 2, 3 });

            BackupCleanup plan = work.PlanCleanup();
            Assert.True(plan.NotesUnreadable);
            Assert.Equal(0, plan.Count(CleanupMode.AllButLastUpdate));

            Assert.False(before.NotesUnreadable); // blocked only after the user was asked
            CleanupOutcome outcome = work.CleanUpBackups(before, CleanupMode.AllButLastUpdate);
            Assert.True(outcome.NotesUnreadable);
            Assert.Empty(disk.Bin);
        }

        // ---- Files too large to read ----------------------------------------------------------

        [Theory]
        [InlineData(@"C:\Mine\huge.pmm", true)]
        [InlineData(@"C:\Mine\huge.emm", true)]
        [InlineData(@"C:\Mine\huge.mcmp", true)]
        [InlineData(@"C:\Mine\huge.pmm", false)]  // smaller, but still more than this PC has room for
        [InlineData(@"C:\Mine\huge.mcmp", false)]
        public void A_huge_file_is_not_read_and_not_a_crash(string file, bool overTheLimit)
        {
            bool read = false;
            FakeFileOps disk = Disk().AddFile(file, file.EndsWith("mcmp") ? Items(@"C:\Old\Hall") : file.EndsWith("emm") ? EmmBuilder.Typical().Build() : Pmm());
            disk.PretendSizes[file] = (overTheLimit ? 1100L : 400L) * 1024 * 1024;
            disk.FailWhen = (step, path) =>
            {
                if (step != "read" || path != file) return null;
                read = true;
                return new OutOfMemoryException();
            };
            Workspace work = WorkspaceTests.Started(disk);

            if (file.EndsWith("mcmp"))
            {
                work.AddCreditProjects(new[] { file });
                Assert.Equal(CreditState.CannotRead, work.Session.Credits.Files.Single().State);
            }
            else
            {
                work.Add(new[] { file });
                Assert.Equal(ProblemCode.Unreadable, work.Session.Projects.Single().LoadProblem.Code);
            }

            Assert.Equal(!overTheLimit, read);
        }

        private static Exception NoRoomFor(string step, string path) => step == "read" && path == One ? new OutOfMemoryException() : null;

        [Fact]
        public void A_project_this_PC_has_no_room_for_is_not_read_again_until_it_changes()
        {
            FakeFileOps disk = Disk();
            int tries = 0;
            disk.FailWhen = (step, path) =>
            {
                if (step == "read" && path == One) tries++;
                return NoRoomFor(step, path);
            };
            Workspace work = WorkspaceTests.Started(disk);
            work.Add(new[] { One });
            tries = 0;

            Assert.Empty(work.Session.RefreshChanged()); // back from another window
            Assert.Equal(0, tries);

            disk.Touch(One);
            Assert.Empty(work.Session.RefreshChanged()); // no better
            Assert.Empty(work.Session.RefreshChanged());
            Assert.Equal(1, tries);

            disk.FailWhen = null;
            disk.Touch(One);
            Assert.True(work.Session.RefreshChanged().Single().CanBeChanged);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_loaded_project_that_has_become_too_large_is_shown_as_unreadable(bool overTheLimit)
        {
            FakeFileOps disk = Disk();
            Workspace work = Ready(disk, One);
            disk.Touch(One);
            bool read = false;
            if (overTheLimit) disk.PretendSizes[One] = 1100L * 1024 * 1024;
            disk.FailWhen = (step, path) =>
            {
                read |= step == "read" && path == One;
                return NoRoomFor(step, path);
            };

            Assert.Equal(ProblemCode.Unreadable, work.Session.RefreshChanged().Single().LoadProblem.Code);
            Assert.Equal(ProblemCode.Unreadable, work.Session.Projects.Single().LoadProblem.Code);
            Assert.False(work.CanApply);
            Assert.Equal(!overTheLimit, read);
        }
    }
}
