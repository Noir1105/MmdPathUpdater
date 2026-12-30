using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading;
using MmdPathUpdater.Formats;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.IO
{
    public enum ApplyOutcome
    {
        /// <summary>The file is exactly as it was before. See the item's problems for why.</summary>
        NotChanged,

        /// <summary>Saved, read back from disk and checked. Safe to open in MMD.</summary>
        Updated,

        /// <summary>The original was put back (after a failed check, or because the user asked for it).</summary>
        PutBack,

        /// <summary>The original could not be put back automatically. The safe copy is named in the problem.</summary>
        NeedsHelp
    }

    /// <summary>What happened to one project file.</summary>
    public sealed class ApplyItem
    {
        internal ApplyItem(string filePath, int locations)
        {
            FilePath = filePath;
            Locations = locations;
        }

        public string FilePath { get; }

        public string FileName => Path.GetFileName(FilePath);

        /// <summary>How many locations inside the file the update changes.</summary>
        public int Locations { get; }

        public ApplyOutcome Outcome { get; internal set; }

        /// <summary>Where the safe copy of the original is (or would have been) kept.</summary>
        public string BackupPath { get; internal set; }

        /// <summary>
        /// Where a version that something else had saved in the meantime was copied to before the
        /// original replaced it. Null when there was none.
        /// </summary>
        public string KeptAs { get; internal set; }

        /// <summary>True for a file that Undo no longer asks about: it is gone, and so is its safe copy.</summary>
        internal bool Dropped { get; set; }

        public List<Problem> Problems { get; } = new List<Problem>();

        /// <summary>
        /// True for a file that Undo left alone only because it is on a server (see <see cref="NetworkPlaces"/>).
        /// That is no different the next time, so it is told, but never a reason to try again.
        /// </summary>
        internal bool LeftOnServer => Problems.Count > 0 && Problems.All(p => p.Code == ProblemCode.NotPutBackOnServer);
    }

    /// <summary>How far an update has got, for a progress bar.</summary>
    public sealed class ApplyProgress
    {
        internal ApplyProgress(int done, int total, string filePath)
        {
            Done = done;
            Total = total;
            FilePath = filePath;
        }

        /// <summary>How many projects are finished.</summary>
        public int Done { get; }

        public int Total { get; }

        /// <summary>The project being worked on now. Null once everything is finished.</summary>
        public string FilePath { get; }
    }

    public sealed class ApplyResult
    {
        /// <summary>One entry per project file, in the order they were handled.</summary>
        public List<ApplyItem> Items { get; } = new List<ApplyItem>();

        /// <summary>Trouble that is not about one particular project file.</summary>
        public List<Problem> Problems { get; } = new List<Problem>();

        /// <summary>True when a problem was found while preparing, so that not a single file was saved.</summary>
        public bool StoppedBeforeSaving { get; internal set; }

        /// <summary>
        /// True after "Finish updating" when some project could not be saved for a reason that
        /// may pass (it is in use, the disk is full). The notes are kept, so it can be tried again,
        /// now or the next time the program starts.
        /// </summary>
        public bool Unfinished { get; internal set; }

        public int Count(ApplyOutcome outcome) => Items.Count(i => i.Outcome == outcome);
    }

    /// <summary>
    /// Saves fixes into project files without ever putting them at risk.
    ///
    /// The rules it keeps:
    ///   1. A project file is never edited in place. The new version is written beside
    ///      it and swapped in whole, so the file is always complete: old or new.
    ///   2. No swap without a safe copy that has been checked to be identical to the original,
    ///      nor when another program has saved the project since that copy was made.
    ///   3. Everything is checked in memory before anything is saved, and checked again
    ///      on disk afterwards.
    ///   4. If the check after saving fails, the original is put back automatically.
    ///   5. Notes are written first, so an interrupted update can be finished or undone
    ///      the next time the program starts.
    ///
    /// It writes only to: the projects being fixed, MMD Credit Manager's DataBase.xml and .mcmp
    /// files when they are updated too, the backup folder next to each of these, and the
    /// program's own data folder.
    /// </summary>
    public sealed class SafeWriter
    {
        /// <summary>The folder, next to each project, that holds the safe copies.</summary>
        public const string BackupFolderName = "_MmdPathUpdater_backup";

        /// <summary>Added to a project's name for the new version while it is being written.</summary>
        public const string TempSuffix = ".mpu-tmp";

        private const string JournalName = "update-in-progress.json";
        private const string LastUpdateName = "last-update.json";
        private const int Attempts = 4;

        private readonly IFileOps _ops;
        private readonly string _dataFolder;
        private readonly Func<DateTime> _clock;

        /// <param name="dataFolder">The program's own folder, where the notes are kept.</param>
        /// <param name="clock">The current time; replaced in tests.</param>
        public SafeWriter(IFileOps ops, string dataFolder, Func<DateTime> clock = null)
        {
            _ops = ops;
            _dataFolder = dataFolder;
            _clock = clock ?? (() => DateTime.Now);
        }

        /// <summary>
        /// Other programs (a virus scanner, a file indexer) often hold a file for a
        /// moment right after it is written. Such a step is tried again a few times,
        /// this many milliseconds apart, before it counts as "in use".
        /// </summary>
        public int RetryDelayMs { get; set; } = 200;

        /// <summary>
        /// Called as each project is started and once more at the end, on whichever
        /// thread the update runs on. The screen uses it for the progress bar.
        /// </summary>
        public Action<ApplyProgress> Progress { get; set; }

        private string JournalPath => Path.Combine(_dataFolder, JournalName);

        private string LastUpdatePath => Path.Combine(_dataFolder, LastUpdateName);

        /// <summary>The folder that holds every safe copy made for projects in the same folder as this one.</summary>
        public static string BackupRootFor(string projectFile)
            => Path.Combine(Path.GetDirectoryName(projectFile) ?? "", BackupFolderName);

        private static string BackupPathFor(string projectFile, string stamp)
            => Path.Combine(BackupRootFor(projectFile), stamp, Path.GetFileName(projectFile));

        /// <summary>
        /// Where a version goes that may be damaged. It has a name of its own, so that "Clean up
        /// backups" never takes it for a backup of the project (see <see cref="BackupCleanup"/>).
        /// </summary>
        private static string DoubtfulPathFor(string projectFile, string stamp)
            => Path.Combine(BackupRootFor(projectFile), stamp,
                            Path.GetFileNameWithoutExtension(projectFile) + " (after saving)" + Path.GetExtension(projectFile));

        // ---- Saving --------------------------------------------------------------------

        /// <summary>
        /// Saves the given changes. Never leaves a project half-written, and never throws
        /// for trouble with the disk: every project gets an outcome and, if it was not
        /// updated, the reason.
        /// </summary>
        public ApplyResult Apply(IReadOnlyDictionary<ProjectFile, Dictionary<PathField, string>> changes)
            => Run(changes, null);

        private sealed class Work
        {
            public ApplyItem Item;
            public string File;
            public Func<byte[], byte[]> Build;                 // the new contents from the old; null when that fails
            public Func<byte[], byte[], List<string>> Check;   // what is wrong with them; empty when nothing is
            public List<JournalChange> Changes;
            public string Before;
            public string After;
            public JournalEntry Entry;
        }

        private ApplyResult Run(IReadOnlyDictionary<ProjectFile, Dictionary<PathField, string>> changes,
                                ApplyJournal continuing)
        {
            var result = new ApplyResult();
            var works = new List<Work>();
            bool trouble = false;

            // 1. Prepare everything in memory. Nothing is saved in this step.
            foreach (KeyValuePair<ProjectFile, Dictionary<PathField, string>> pair in changes)
            {
                ProjectFile project = pair.Key;
                Dictionary<PathField, string> wanted = pair.Value;
                if (project == null || wanted == null || wanted.Count == 0) continue;

                var item = new ApplyItem(project.FilePath, wanted.Count);
                result.Items.Add(item);

                if (!project.CanBeChanged)
                {
                    item.Problems.Add(project.LoadProblem);
                    continue;
                }

                // Has anyone else changed the file since it was loaded? Then leave it alone.
                byte[] original;
                try
                {
                    original = Retry(() => _ops.ReadAllBytes(project.FilePath));
                }
                catch (Exception ex) when (IsDiskError(ex))
                {
                    item.Problems.Add(DiskProblem(ex, project.FilePath, ProblemCode.SaveFailed));
                    continue;
                }

                if (ProjectFile.FingerprintOf(original) != project.Fingerprint)
                {
                    item.Problems.Add(Problem.Error(ProblemCode.ChangedOutside, project.FilePath));
                    continue;
                }

                BuildResult built = project.BuildChanged(original, wanted);
                item.Problems.AddRange(built.Problems);
                if (!built.Ok)
                {
                    trouble = true;
                    continue;
                }

                List<string> failures = ProjectValidator.Check(project, original, built.Bytes, wanted);
                if (failures.Count > 0)
                {
                    item.Problems.Add(Problem.Error(ProblemCode.InternalCheck, project.FilePath, string.Join("; ", failures)));
                    trouble = true;
                    continue;
                }

                // Only the fingerprints are kept. The contents are built again, one project
                // at a time, when saving; so even many large projects need little memory.
                var work = new Work
                {
                    Item = item,
                    File = project.FilePath,
                    Build = old =>
                    {
                        BuildResult again = project.BuildChanged(old, wanted);
                        return again.Ok ? again.Bytes : null;
                    },
                    Check = (old, now) => ProjectValidator.Check(project, old, now, wanted),
                    Changes = wanted.Select(c => new JournalChange { Offset = c.Key.Offset, NewLocation = c.Value, OldLocation = c.Key.Text })
                        .OrderBy(c => c.Offset).ToList(),
                    Before = project.Fingerprint,
                    After = ProjectFile.FingerprintOf(built.Bytes),
                };
                if (work.After != work.Before) works.Add(work); // otherwise there is nothing to change
            }

            if (trouble)
            {
                result.StoppedBeforeSaving = true;
                return result;
            }

            if (works.Count == 0) return result;

            // 2. Write the notes: what is about to be done, and how to recognise each state.
            ApplyJournal journal = continuing;
            if (journal == null)
            {
                SettleUnfinished();
                journal = new ApplyJournal { Started = NewStamp(works.Select(w => w.File)), Entries = new List<JournalEntry>() };
            }

            foreach (Work work in works)
            {
                string file = work.File;
                JournalEntry entry = journal.Entries.Find(e => PathText.Same(e.File, file));
                if (entry == null)
                {
                    entry = new JournalEntry { File = file, Backup = BackupPathFor(file, journal.Started) };
                    journal.Entries.Add(entry);
                }

                entry.Before = work.Before;
                entry.After = work.After;
                entry.Updated = false;
                entry.DamagedAs = null;
                entry.Changes = work.Changes;
                work.Entry = entry;
                work.Item.BackupPath = entry.Backup;
            }

            try
            {
                journal.Finished = false;
                journal.Save(_ops, JournalPath);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                result.Problems.Add(DiskProblem(ex, _dataFolder, ProblemCode.SaveFailed));
                result.StoppedBeforeSaving = true;
                return result;
            }

            // 3. One project at a time: safe copy, write beside, swap in, check on disk.
            for (int i = 0; i < works.Count; i++)
            {
                Progress?.Invoke(new ApplyProgress(i, works.Count, works[i].File));
                SaveOne(works[i]);
            }

            Progress?.Invoke(new ApplyProgress(works.Count, works.Count, null));

            // 4. Close the notes. They are kept as "the last update", for Undo.
            //    When finishing an interrupted update, Finish decides whether they can be closed.
            foreach (Work work in works) work.Entry.Updated = work.Item.Outcome == ApplyOutcome.Updated;
            if (continuing == null) Close(journal);
            return result;
        }

        private void SaveOne(Work work)
        {
            ApplyItem item = work.Item;
            string file = work.File;
            string backup = work.Entry.Backup;
            string temp = file + TempSuffix;

            // Read the original once more and build the new contents from it. Both must
            // be exactly what was checked a moment ago.
            byte[] original;
            byte[] changed;
            try
            {
                original = Retry(() => _ops.ReadAllBytes(file));
                if (ProjectFile.FingerprintOf(original) != work.Before)
                {
                    item.Problems.Add(Problem.Error(ProblemCode.ChangedOutside, file));
                    return;
                }

                changed = work.Build(original);
                if (changed == null || ProjectFile.FingerprintOf(changed) != work.After)
                {
                    item.Problems.Add(Problem.Error(ProblemCode.InternalCheck, file, "the new contents came out differently the second time"));
                    return;
                }
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                item.Problems.Add(DiskProblem(ex, file, ProblemCode.SaveFailed));
                return;
            }

            // a. A safe copy first, checked to be identical to the original.
            Problem noCopy = MakeCopy(file, original, backup);
            if (noCopy != null)
            {
                item.Problems.Add(noCopy);
                return;
            }

            // b. The new version, written whole beside the project, and read back.
            try
            {
                Retry(() => _ops.WriteAllBytes(temp, changed));
                if (FingerprintAt(temp) != work.After)
                    throw new IOException("the new file did not reach the disk intact");
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                TryDelete(temp);
                item.Problems.Add(DiskProblem(ex, file, ProblemCode.SaveFailed));
                return;
            }

            // c. Swap it in, in one step.
            try
            {
                Swap(temp, file, work.Before);
            }
            catch (ChangedMeanwhileException)
            {
                TryDelete(temp);
                item.Problems.Add(Problem.Error(ProblemCode.ChangedOutside, file));
                return;
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                TryDelete(temp);

                // Windows can fail half-way through a swap, with the old file already gone.
                // The safe copy, checked a moment ago, then takes its place again.
                if (!_ops.FileExists(file))
                {
                    Problem lost = Restore(file, backup, work.Before, Nothing);
                    if (lost == null) item.Problems.Add(DiskProblem(ex, file, ProblemCode.SaveFailed));
                    else if (lost.Code == ProblemCode.ChangedOutside) item.Problems.Add(lost);
                    else LeftDamaged(work, Describe(ex) + " / " + lost.Detail, Nothing);
                    return;
                }

                // Otherwise a swap that fails leaves the project as it was. Only if the new version
                // is there after all does the check below take over. Anything else was saved by
                // another program, and is left alone.
                string now = TryFingerprintAt(file);
                if (now != work.After)
                {
                    item.Problems.Add(now == null || now == work.Before
                        ? DiskProblem(ex, file, ProblemCode.SaveFailed)
                        : Problem.Error(ProblemCode.ChangedOutside, file));
                    return;
                }
            }

            // d. Check what is on disk now. Whatever cannot be read, or copied, is not replaced either:
            //    MMD may be saving the project at this very moment.
            string wrong, seen = Nothing;
            byte[] onDisk = ReadBack(file, out string unread);
            if (onDisk != null)
            {
                seen = ProjectFile.FingerprintOf(onDisk);
                if (seen == work.After)
                {
                    List<string> failures = work.Check(original, onDisk);
                    if (failures.Count == 0)
                    {
                        item.Outcome = ApplyOutcome.Updated;
                        return;
                    }

                    wrong = string.Join("; ", failures);
                }
                else
                {
                    // Damaged on the way, most likely. But another program may have saved the project
                    // at just this moment, and nobody can tell the two apart: so a copy is kept.
                    wrong = "the file on disk is not what was written";
                    string copy = DoubtfulPathFor(file, NewStamp(new[] { file }));
                    Problem notKept = MakeCopy(file, onDisk, copy);
                    if (notKept != null)
                    {
                        LeftUnchecked(work, wrong + " / " + notKept.Detail);
                        return;
                    }

                    item.KeptAs = copy;
                }
            }
            else if (_ops.FileExists(file))
            {
                LeftUnchecked(work, unread);
                return;
            }
            else wrong = "the file is gone: " + unread;

            // e. Something is off: put the original back.
            Problem notRestored = Restore(file, backup, work.Before, seen);
            if (notRestored == null)
            {
                item.Outcome = ApplyOutcome.PutBack;
                item.Problems.Add(Problem.Error(ProblemCode.SaveCheckFailed, file, wrong));
            }
            else if (notRestored.Code == ProblemCode.ChangedOutside) item.Problems.Add(notRestored);
            else LeftDamaged(work, wrong + " / " + notRestored.Detail, seen);
        }

        /// <summary>
        /// Reads a project that was just swapped in. Null when it is gone or, also at a second look
        /// a moment later, cannot be read.
        /// </summary>
        private byte[] ReadBack(string file, out string unread)
        {
            unread = null;
            for (int look = 1; look <= 2; look++)
            {
                if (look > 1 && RetryDelayMs > 0) Thread.Sleep(RetryDelayMs);
                try
                {
                    return Retry(() => _ops.ReadAllBytes(file));
                }
                catch (Exception ex) when (IsDiskError(ex))
                {
                    unread = "the file could not be read back: " + Describe(ex);
                }
            }

            return null;
        }

        /// <summary>Saving went wrong and the original is not back: told to the user, and noted for Undo.</summary>
        /// <param name="seen">What was found there before, of which there is a copy; or <see cref="Nothing"/>.</param>
        private void LeftDamaged(Work work, string detail, string seen)
        {
            work.Item.Outcome = ApplyOutcome.NeedsHelp;
            work.Item.Problems.Add(Problem.Error(ProblemCode.PutBackFailed, work.File, detail, work.Entry.Backup));

            // Undo replaces what is noted here without asking. So that is only ever what was seen, never
            // something that turned up since: that may be the user's own work. And "no file there" is only
            // certain while its folder is: the drive may have been disconnected.
            bool same = _ops.FileExists(work.File) ? TryFingerprintAt(work.File) == seen
                : seen == Nothing && _ops.FolderExists(Path.GetDirectoryName(work.File));
            work.Entry.DamagedAs = same ? seen : JournalEntry.NotKnown;
        }

        /// <summary>Nobody knows whether the file is good, so it is left as it is. Undo asks before it replaces it.</summary>
        private static void LeftUnchecked(Work work, string detail)
        {
            work.Item.Outcome = ApplyOutcome.NeedsHelp;
            work.Item.Problems.Add(Problem.Error(ProblemCode.NotChecked, work.File, detail, work.Entry.Backup));
            work.Entry.DamagedAs = JournalEntry.NotKnown;
        }

        /// <summary>
        /// Writes a safe copy of a project from bytes that were just read, through to the disk, and
        /// checks it. Returns null when it is there and good. It only gets its name after that, so a
        /// half-written one never passes for a backup.
        /// </summary>
        private Problem MakeCopy(string file, byte[] bytes, string copy)
        {
            string temp = copy + TempSuffix;
            try
            {
                _ops.CreateFolder(Path.GetDirectoryName(copy));
                Retry(() => _ops.WriteAllBytes(temp, bytes));
                if (FingerprintAt(temp) != ProjectFile.FingerprintOf(bytes))
                {
                    TryDelete(temp); // a wrong copy is worse than none
                    return Problem.Error(ProblemCode.BackupFailed, file, "the safe copy is not identical to the original");
                }

                Retry(() => _ops.SwapIn(temp, copy));
                return null;
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                TryDelete(temp);
                ProblemCode code =
                    WindowsFileOps.IsInUse(ex) ? ProblemCode.FileInUse
                    : WindowsFileOps.IsDiskFull(ex) ? ProblemCode.DiskFull
                    : ProblemCode.BackupFailed;
                return Problem.Error(code, file, Describe(ex));
            }
        }

        /// <summary>Stands for "no file there" where a fingerprint is expected.</summary>
        private const string Nothing = "";

        /// <summary>Another program saved the file after it was last looked at.</summary>
        private sealed class ChangedMeanwhileException : Exception
        {
        }

        /// <summary>
        /// Swaps a new version in, but only over what is known to be there. That is looked at
        /// before every attempt: whoever held the file until now may just have saved it.
        /// </summary>
        /// <param name="seen">Fingerprint of what may be replaced, or <see cref="Nothing"/>.</param>
        private void Swap(string temp, string file, string seen)
        {
            Retry(() =>
            {
                if (_ops.FileExists(file) && ProjectFile.FingerprintOf(_ops.ReadAllBytes(file)) != seen)
                    throw new ChangedMeanwhileException();
                _ops.SwapIn(temp, file);
            });
        }

        /// <summary>
        /// Puts a safe copy back in place of a project file, whole, the same careful way
        /// a new version is saved. Returns null when the file is the original again.
        /// </summary>
        /// <param name="seen">See <see cref="Swap"/>.</param>
        private Problem Restore(string file, string backup, string before, string seen)
        {
            string temp = file + TempSuffix;
            try
            {
                byte[] bytes = Retry(() => _ops.ReadAllBytes(backup));
                if (ProjectFile.FingerprintOf(bytes) != before)
                    return Problem.Error(ProblemCode.BackupMissing, file, "the safe copy is not the original: " + backup);

                Retry(() => _ops.WriteAllBytes(temp, bytes));
                if (FingerprintAt(temp) != before) throw new IOException("the copy did not reach the disk intact");
                Swap(temp, file, seen);
                if (FingerprintAt(file) != before) throw new IOException("the file is still not the original");
                return null;
            }
            catch (ChangedMeanwhileException)
            {
                TryDelete(temp);
                return Problem.Warning(ProblemCode.ChangedOutside, file);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                TryDelete(temp);
                Problem problem = DiskProblem(ex, file, ProblemCode.PutBackFailed);

                // That message tells the user where the safe copy is, so it must carry the place.
                return problem.Code == ProblemCode.PutBackFailed
                    ? Problem.Error(ProblemCode.PutBackFailed, file, problem.Detail, backup)
                    : problem;
            }
        }

        // ---- MMD Credit Manager's list -------------------------------------------------

        /// <summary>
        /// Saves the planned changes into MMD Credit Manager's list, as carefully as a project:
        /// safe copy, new version beside it, swap, check.
        ///
        ///   notes first: the list is added to the notes of the last update, so that one Undo
        ///                puts back both; or gets notes of its own when that update was another day
        ///   not saved  : the notes are as they were, unless the list was left damaged
        /// </summary>
        /// <param name="withLastUpdate">True when the last update is the one the list is brought up to date for.</param>
        public ApplyItem SaveCredits(CreditPlan plan, CreditMode mode, bool withLastUpdate)
        {
            return SaveOther(plan.File, plan.ToAdd, plan.Fingerprint, plan.Build(mode), now => plan.Check(now, mode), withLastUpdate);
        }

        /// <summary>The same for one of its project files (.mcmp).</summary>
        public ApplyItem SaveCredits(CreditProject project, bool withLastUpdate)
            => SaveOther(project.File, project.Moves.Count, project.Fingerprint, project.Build(), project.Check, withLastUpdate);

        private ApplyItem SaveOther(string file, int locations, string before, byte[] changed, Func<byte[], List<string>> check, bool withLastUpdate)
        {
            var item = new ApplyItem(file, locations);
            List<string> failures = changed == null ? new List<string> { "the new list could not be made" } : check(changed);
            if (failures.Count > 0)
            {
                item.Problems.Add(Problem.Error(ProblemCode.InternalCheck, file, string.Join("; ", failures)));
                return item;
            }

            var work = new Work
            {
                Item = item,
                File = file,
                Build = old => changed,             // SaveOne has made sure that "old" is what this was made from
                Check = (old, now) => check(now),
                Changes = new List<JournalChange>(),
                Before = before,
                After = ProjectFile.FingerprintOf(changed)
            };

            string stamp = NewStamp(new[] { file });
            work.Entry = new JournalEntry
            {
                File = file, Backup = BackupPathFor(file, stamp), Before = work.Before, After = work.After, Changes = work.Changes, Updated = true
            };
            item.BackupPath = work.Entry.Backup;

            ApplyJournal earlier = LastUpdate();
            ApplyJournal notes = (withLastUpdate ? LastUpdate() : null)
                                 ?? new ApplyJournal { Started = stamp, Finished = true, Entries = new List<JournalEntry>() };
            JournalEntry earlierEntry = notes.Entries.Find(e => PathText.Same(e.File, file)), noted = work.Entry;
            if (earlierEntry != null)
            {
                notes.Entries.Remove(earlierEntry);
                if (earlierEntry.After == work.Before) // a second change on top of the first: Undo goes back to before both
                    noted = new JournalEntry
                    {
                        File = file, Backup = earlierEntry.Backup, Before = earlierEntry.Before, After = work.After, Changes = work.Changes, Updated = true
                    };
            }

            notes.Entries.Add(noted);

            try
            {
                KeepDamaged(earlier, notes);
                notes.Save(_ops, LastUpdatePath);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                item.Problems.Add(DiskProblem(ex, file, ProblemCode.SaveFailed));
                return item;
            }

            SaveOne(work);
            if (item.Outcome == ApplyOutcome.Updated) return item;

            try
            {
                if (item.Outcome == ApplyOutcome.NeedsHelp)
                {
                    work.Entry.Updated = false;
                    KeepAsLast(new ApplyJournal { Started = stamp, Finished = true, Entries = new List<JournalEntry> { work.Entry } }, earlier);
                }
                else if (earlier != null) earlier.Save(_ops, LastUpdatePath);
                else Forget(notes);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                // The notes then name a list that was not changed. Undo sees that and leaves it alone.
                // A damaged one it sees as changed since, and asks.
            }

            return item;
        }

        // ---- After an interruption, and Undo -------------------------------------------

        /// <summary>Notes of an update that did not finish (the program or the PC stopped half-way). Null when there are none.</summary>
        public ApplyJournal Unfinished() => ApplyJournal.Load(_ops, JournalPath);

        /// <summary>Notes of the most recent finished update, for Undo. Null when there is nothing to undo.</summary>
        public ApplyJournal LastUpdate() => ApplyJournal.Load(_ops, LastUpdatePath);

        /// <summary>
        /// The safe copies that Undo, or an interrupted update, still needs. Null when notes are
        /// there but cannot be read: then nobody knows, and no safe copy may be deleted.
        /// </summary>
        public List<string> NeededBackups()
        {
            var needed = new List<string>();
            foreach (string path in new[] { LastUpdatePath, JournalPath })
            {
                ApplyJournal notes = ApplyJournal.Load(_ops, path, out JsonFile.ReadState state);
                if (state == JsonFile.ReadState.Blocked || state == JsonFile.ReadState.Damaged) return null;
                if (notes != null) needed.AddRange(notes.Entries.SelectMany(e => e.Backups));
            }

            return needed;
        }

        /// <summary>
        /// "Finish updating": does the projects of an interrupted update that were not
        /// reached. Projects that were already updated are left as they are; projects
        /// that something else has changed since are left alone and reported.
        /// </summary>
        public ApplyResult Finish(ApplyJournal journal, Encoding encoding)
        {
            if (journal == null) return new ApplyResult();
            CleanTemps(journal);

            var earlier = new List<ApplyItem>();
            var remaining = new Dictionary<ProjectFile, Dictionary<PathField, string>>();

            foreach (JournalStatus status in journal.Look(_ops))
            {
                JournalEntry entry = status.Entry;
                var item = new ApplyItem(entry.File, entry.Changes.Count) { BackupPath = entry.Backup };

                if (!status.Unsettled) entry.DamagedAs = null;
                if (status.State == FileState.Updated)
                {
                    entry.Updated = true;
                    item.Outcome = ApplyOutcome.Updated;
                    earlier.Add(item);
                    continue;
                }

                entry.Updated = false;
                if (status.Blocked != null)
                {
                    item.Problems.Add(DiskProblem(status.Blocked, entry.File, ProblemCode.NotAllowed));
                    earlier.Add(item);
                    continue;
                }

                if (status.StillDamaged) // by an earlier try: Undo can put it back
                {
                    item.Outcome = ApplyOutcome.NeedsHelp;
                    item.Problems.Add(Problem.Error(ProblemCode.PutBackFailed, entry.File, null, entry.Backup));
                    earlier.Add(item);
                    continue;
                }

                if (status.State == FileState.Unexpected)
                {
                    item.Problems.Add(Problem.Error(status.Exists ? ProblemCode.ChangedOutside : ProblemCode.FileMissing, entry.File));
                    earlier.Add(item);
                    continue;
                }

                // Not updated yet: load it again and match the noted changes to its slots.
                ProjectFile project = ProjectFile.Load(entry.File, encoding, _ops);
                if (project == null || !project.CanBeChanged)
                {
                    item.Problems.Add(project?.LoadProblem ?? Problem.Error(ProblemCode.NotAProject, entry.File));
                    earlier.Add(item);
                    continue;
                }

                var slots = new Dictionary<int, PathField>();
                foreach (PathField field in project.Fields) slots[field.Offset] = field;

                var wanted = new Dictionary<PathField, string>();
                bool allFound = entry.Changes.Count > 0;
                foreach (JournalChange change in entry.Changes)
                {
                    if (slots.TryGetValue(change.Offset, out PathField field)) wanted[field] = change.NewLocation;
                    else allFound = false;
                }

                if (!allFound)
                {
                    item.Problems.Add(Problem.Error(ProblemCode.InternalCheck, entry.File, "the notes do not match the file"));
                    earlier.Add(item);
                    continue;
                }

                remaining[project] = wanted;
            }

            ApplyResult result = remaining.Count > 0 ? Run(remaining, journal) : new ApplyResult();
            result.Items.InsertRange(0, earlier);

            // While something can still be done, the notes stay: for "Try again", or for next time.
            result.Unfinished = result.StoppedBeforeSaving || result.Items.Any(CanTryAgain);
            if (!result.Unfinished) Close(journal);
            else if (journal.Entries.Any(e => e.DamagedAs != null)) KeepNotes(journal);
            return result;
        }

        /// <summary>Notes that stay for the next try also have to say what was left damaged, and what is gone for good.</summary>
        private void KeepNotes(ApplyJournal journal)
        {
            try
            {
                journal.Save(_ops, journal.StoredAt ?? JournalPath);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                // The notes from before are still there, and the user has been told where the safe copy is.
            }
        }

        /// <summary>True when a project was not saved for a reason that may have passed the next time.</summary>
        private static bool CanTryAgain(ApplyItem item)
        {
            if (item.Outcome == ApplyOutcome.PutBack) return true;
            return item.Outcome == ApplyOutcome.NotChanged && item.Problems.Any(p =>
                p.Code == ProblemCode.FileInUse || p.Code == ProblemCode.NotAllowed || p.Code == ProblemCode.DiskFull
                || p.Code == ProblemCode.SaveFailed || p.Code == ProblemCode.BackupFailed);
        }

        /// <summary>
        /// "Restore the originals" and "Undo last update": restores the safe copy of every
        /// project the update changed. A project that has been changed by something else
        /// since is skipped and reported, unless <paramref name="evenIfChangedSince"/> is
        /// true (the caller has asked the user first). A copy of the newer version is kept then.
        /// </summary>
        public ApplyResult PutBack(ApplyJournal journal, bool evenIfChangedSince = false)
        {
            var result = new ApplyResult();
            if (journal == null) return result;
            CleanTemps(journal);

            int notBack = 0;
            string stamp = null; // the folder for copies of newer versions, once there is one
            var dropped = new List<JournalEntry>();
            foreach (JournalStatus status in journal.Look(_ops))
            {
                JournalEntry entry = status.Entry;
                if (journal.Finished && !entry.ForUndo) continue; // that update never changed this file

                var item = new ApplyItem(entry.File, entry.Changes.Count) { BackupPath = entry.Backup };
                result.Items.Add(item);

                if (entry.OnServer)
                {
                    // No reason to keep the notes: it will be no different the next time. So this is
                    // the last chance to say where the safe copy is.
                    item.Problems.Add(Problem.Warning(ProblemCode.NotPutBackOnServer, entry.File, null, entry.Backup));
                    continue;
                }

                if (status.State == FileState.Original) continue; // already the original: nothing to do

                if (status.Blocked != null)
                {
                    item.Problems.Add(DiskProblem(status.Blocked, entry.File, ProblemCode.NotAllowed));
                    notBack++;
                    continue;
                }

                // A project is only changed once its safe copy is there. An interrupted update that
                // made no copy never reached this one: whatever happened to it since is the user's
                // own work. (Without its folder nothing can be told: the drive may be disconnected.)
                if (!journal.Finished && status.State == FileState.Unexpected && !_ops.FileExists(entry.Backup)
                    && _ops.FolderExists(Path.GetDirectoryName(entry.File)))
                    continue;

                if (Deleted(status))
                {
                    // Told this once; nothing can be done about it, so the notes need not stay for it.
                    item.Problems.Add(Problem.Error(ProblemCode.FileMissing, entry.File, "its safe copy is gone too: " + entry.Backup));
                    item.Dropped = true;
                    dropped.Add(entry);
                    continue;
                }

                // What the update itself left damaged is nobody's work: no need to ask about that.
                bool changedSince = status.State == FileState.Unexpected && !status.StillDamaged;
                if (changedSince && !evenIfChangedSince)
                {
                    item.Problems.Add(Problem.Warning(ProblemCode.ChangedOutside, entry.File));
                    notBack++;
                    continue;
                }

                if (!status.BackupUsable)
                {
                    item.Problems.Add(Problem.Error(ProblemCode.BackupMissing, entry.File, entry.Backup));
                    notBack++;
                    continue;
                }

                if (changedSince && status.Exists)
                {
                    stamp = stamp ?? NewStamp(journal.Entries.Where(e => !e.OnServer).Select(e => e.File));
                    Problem notKept = KeepNewer(item, status, status.Unsettled ? DoubtfulPathFor(entry.File, stamp) : BackupPathFor(entry.File, stamp));
                    if (notKept != null)
                    {
                        item.Problems.Add(notKept);
                        notBack++;
                        continue;
                    }
                }

                Problem notRestored = Restore(entry.File, entry.Backup, entry.Before, status.Now ?? Nothing);
                if (notRestored == null)
                {
                    item.Outcome = ApplyOutcome.PutBack;
                    continue;
                }

                if (notRestored.Code == ProblemCode.ChangedOutside)
                {
                    item.Problems.Add(notRestored);
                    notBack++;
                    continue;
                }

                string now = TryFingerprintAt(entry.File);
                if (now == entry.Before)
                {
                    item.Outcome = ApplyOutcome.PutBack; // it is the original after all
                    continue;
                }

                notBack++;
                bool vanished = status.Exists && !_ops.FileExists(entry.File); // see SaveOne: a swap that failed half-way
                if (!vanished && (now == null || now == entry.After || status.State == FileState.Unexpected))
                {
                    item.Problems.Add(notRestored); // untouched: still as it was before this attempt
                }
                else
                {
                    item.Outcome = ApplyOutcome.NeedsHelp;
                    item.Problems.Add(Problem.Error(ProblemCode.PutBackFailed, entry.File, notRestored.Detail, entry.Backup));
                }
            }

            // Once every file is the original again there is nothing left to finish or undo.
            if (notBack == 0) Forget(journal);
            else if (dropped.Count > 0)
            {
                journal.Entries.RemoveAll(dropped.Contains);
                KeepNotes(journal);
            }

            return result;
        }

        /// <summary>
        /// True when a file that was left damaged is gone, and its safe copies with it: the user has
        /// deleted it. If not even its folder is there, nobody can tell: the drive may be disconnected.
        /// </summary>
        private bool Deleted(JournalStatus status)
            => status.StillDamaged && !status.Exists && !status.Entry.Backups.Any(_ops.FileExists)
               && _ops.FolderExists(Path.GetDirectoryName(status.Entry.File));

        /// <summary>Copies what is about to be replaced. Returns null when the copy is there and good.</summary>
        private Problem KeepNewer(ApplyItem item, JournalStatus status, string copy)
        {
            byte[] newer;
            try
            {
                newer = Retry(() => _ops.ReadAllBytes(item.FilePath));
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                return DiskProblem(ex, item.FilePath, ProblemCode.BackupFailed);
            }

            Problem notKept = MakeCopy(item.FilePath, newer, copy);
            if (notKept != null) return notKept;
            item.KeptAs = copy;
            status.Now = ProjectFile.FingerprintOf(newer); // exactly this may be replaced, and nothing saved after it
            return null;
        }

        /// <summary>Drops the notes without touching any project file or safe copy.</summary>
        public void Forget(ApplyJournal journal)
        {
            if (journal == null || journal.StoredAt == null) return;
            TryDelete(journal.StoredAt);
        }

        /// <summary>
        /// If notes of an interrupted update are still lying around when a new update
        /// starts, they are closed first: whatever that update did finish stays undoable
        /// until the new one completes.
        /// </summary>
        private void SettleUnfinished()
        {
            ApplyJournal old = Unfinished();
            if (old == null) return;
            foreach (JournalStatus status in old.Look(_ops))
            {
                status.Entry.Updated = status.State == FileState.Updated;
                if (!status.Unsettled) status.Entry.DamagedAs = null;
            }

            Close(old);
        }

        /// <summary>
        /// Newer notes take the place of older ones. A file that the older update left damaged, and
        /// that still is, moves into the newer ones: only Undo can put it right, and its safe copy must stay.
        /// Unless the user has deleted both.
        /// </summary>
        private void KeepDamaged(ApplyJournal older, ApplyJournal newer)
        {
            if (older == null || older.Entries.All(e => e.DamagedAs == null)) return;
            foreach (JournalEntry entry in older.Look(_ops).Where(s => s.Unsettled && !Deleted(s)).Select(s => s.Entry))
            {
                JournalEntry same = newer.Entries.Find(e => PathText.Same(e.File, entry.File));
                if (same != null && same.ForUndo) continue;
                newer.Entries.Remove(same);
                newer.Entries.Add(entry);
            }
        }

        /// <summary>
        /// Keeps finished notes as "the last update". One that updated nothing, and only left something
        /// damaged, does not take the place of the last good one: it joins it, so that one can still be undone.
        /// </summary>
        private void KeepAsLast(ApplyJournal journal, ApplyJournal last)
        {
            if (last != null && last.Entries.Any(e => e.Updated) && !journal.Entries.Any(e => e.Updated))
            {
                foreach (JournalEntry entry in journal.Entries.Where(e => e.ForUndo)) Join(last, entry);
                journal = last;
            }
            else KeepDamaged(last, journal);

            journal.Save(_ops, LastUpdatePath);
        }

        /// <summary>
        /// Adds a damaged file to the notes of an earlier update. Is it in there already?
        ///   saved on top of that update --> Undo goes back to before both, as for all the others
        ///   changed by the user between --> Undo goes back to what they had made of it
        /// Either way both safe copies stay.
        /// </summary>
        private static void Join(ApplyJournal last, JournalEntry damaged)
        {
            JournalEntry same = last.Entries.Find(e => PathText.Same(e.File, damaged.File));
            if (same != null && same.Updated && same.After == damaged.Before)
            {
                same.DamagedAs = damaged.DamagedAs;
                same.AlsoKeep = same.Backups.Skip(1).Concat(damaged.Backups).ToList();
                return;
            }

            if (same != null)
            {
                damaged.AlsoKeep = damaged.Backups.Skip(1).Concat(same.Backups).ToList();
                last.Entries.Remove(same);
            }

            last.Entries.Add(damaged);
        }

        private void Close(ApplyJournal journal)
        {
            try
            {
                journal.Finished = true;
                if (journal.Entries.Any(e => e.ForUndo)) KeepAsLast(journal, LastUpdate());
                _ops.DeleteFile(JournalPath);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                // The projects themselves are done and checked. Only the notes could not be
                // tidied; they are looked at again the next time the program starts.
            }
        }

        private void CleanTemps(ApplyJournal journal)
        {
            foreach (JournalEntry entry in journal.Entries.Where(e => !e.OnServer))
            {
                TryDelete(entry.File + TempSuffix);
                TryDelete(entry.Backup + TempSuffix);
            }
        }

        // ---- Small helpers -------------------------------------------------------------

        /// <summary>A name for this update's backup folder that is not taken yet.</summary>
        private string NewStamp(IEnumerable<string> files)
        {
            string stamp = _clock().ToString("yyyy-MM-dd HH.mm.ss", CultureInfo.InvariantCulture);
            string candidate = stamp;
            List<string> roots = files.Select(BackupRootFor).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            for (int n = 2; n < 1000; n++)
            {
                string name = candidate;
                if (!roots.Any(r => _ops.FolderExists(Path.Combine(r, name)))) break;
                candidate = stamp + " (" + n + ")";
            }

            return candidate;
        }

        private string FingerprintAt(string path) => ProjectFile.FingerprintOf(Retry(() => _ops.ReadAllBytes(path)));

        private string TryFingerprintAt(string path)
        {
            try { return FingerprintAt(path); }
            catch (Exception ex) when (IsDiskError(ex)) { return null; }
        }

        private void TryDelete(string path)
        {
            try
            {
                if (_ops.FileExists(path)) _ops.DeleteFile(path);
            }
            catch (Exception ex) when (IsDiskError(ex))
            {
                // A leftover temporary file does no harm; it is removed on a later run.
            }
        }

        private T Retry<T>(Func<T> step)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return step();
                }
                catch (IOException ex) when (WindowsFileOps.IsInUse(ex) && attempt < Attempts)
                {
                    if (RetryDelayMs > 0) Thread.Sleep(RetryDelayMs);
                }
            }
        }

        private void Retry(Action step)
        {
            Retry<object>(() =>
            {
                step();
                return null;
            });
        }

        /// <summary>
        /// Errors that come from the disk or from Windows. Anything else is a mistake in
        /// the program itself and is deliberately not swallowed here: the notes stay in
        /// place, and recovery takes over at the next start.
        /// </summary>
        private static bool IsDiskError(Exception ex)
            => ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException
               || ex is NotSupportedException || ex is ArgumentException;

        private static Problem DiskProblem(Exception ex, string subject, ProblemCode otherwise)
        {
            ProblemCode code =
                ex is NetworkPlaceException ? ProblemCode.NetworkPlace
                : WindowsFileOps.IsInUse(ex) ? ProblemCode.FileInUse
                : WindowsFileOps.IsDiskFull(ex) ? ProblemCode.DiskFull
                : ex is UnauthorizedAccessException || ex is SecurityException ? ProblemCode.NotAllowed
                : ex is FileNotFoundException || ex is DirectoryNotFoundException ? ProblemCode.FileMissing
                : otherwise;
            return Problem.Error(code, subject, Describe(ex));
        }

        private static string Describe(Exception ex) => ex.GetType().Name + ": " + ex.Message;
    }
}
