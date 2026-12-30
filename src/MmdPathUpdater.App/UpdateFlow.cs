using System;
using System.Collections.Generic;
using System.Linq;
using MmdPathUpdater.IO;
using MmdPathUpdater.Paths;
using MmdPathUpdater.Text;

namespace MmdPathUpdater.App
{
    /// <summary>
    /// The steps around saving, as the user walks through them:
    ///
    ///   Apply fixes -> summary (may be switched off) -> save in the background
    ///               -> "Results" -> Try again | Undo this update | Close
    ///   What is ticked for MMD Credit Manager on the Fix paths tab is part of all of this.
    ///
    ///   Undo -> "are you sure?" (may be switched off) -> restore the originals
    ///        -> a line on the status bar, or a list if something could not be put back
    ///
    ///   At start, when the last update was interrupted:
    ///   "Welcome back" -> Finish updating      -> the rest is saved -> "Results" -> Try again | Undo | Close
    ///                  -> Restore the originals -> as Undo, without the question
    ///                  -> Decide later          -> nothing; asked again next time
    ///
    /// Used by the Fix paths tab, for Undo by the Settings tab, and by the main window at start.
    /// </summary>
    internal sealed class UpdateFlow
    {
        private readonly Shell _shell;

        public UpdateFlow(Shell shell)
        {
            _shell = shell;
        }

        private Workspace Work => _shell.Workspace;

        /// <summary>"Apply fixes".</summary>
        /// <param name="askFirst">False for "Try again", where the summary has just been seen.</param>
        public void Apply(bool askFirst = true)
        {
            if (_shell.Busy || !Work.CanApply) return;

            // The summary can be left out, but never while MMD is running: that warning matters.
            // Nor while MMD Credit Manager is, when a file of its would change.
            bool mmdRunning = Work.IsMmdRunning, managerRunning = Work.CreditManagerInTheWay;
            if (!mmdRunning && !managerRunning && !(askFirst && Work.Settings.ShouldAsk(Questions.Apply)))
            {
                Save();
                return;
            }

            _shell.Run((cancel, progress) => Work.Preview(), preview =>
            {
                bool go = _shell.Prompts.ConfirmApply(_shell.Owner, preview, Work.BackupFolders(preview), mmdRunning, managerRunning,
                                                      out bool dontAskAgain);
                if (!go) return;
                if (dontAskAgain)
                {
                    Work.Settings.SetAsk(Questions.Apply, false);
                    Work.SaveSettings();
                }

                Save();
            });
        }

        private void Save() => _shell.Run((cancel, progress) => Work.Apply(progress), AfterApply);

        private void AfterApply(ApplyReport report)
        {
            if (Work.Settings.PlaySound) _shell.Prompts.Chime();

            switch (_shell.Prompts.ShowResults(_shell.Owner, ResultList.ForApply(report, Work.Log)))
            {
                case AfterResults.TryAgain:
                    Apply(askFirst: false);
                    break;
                case AfterResults.Undo:
                    Undo();
                    break;
            }
        }

        /// <summary>
        /// "Update database now...": brings MMD Credit Manager's database up to date without
        /// applying fixes, after showing what would change and asking how.
        /// </summary>
        public void Credits()
        {
            if (_shell.Busy || !Work.KnowsCreditManager) return;
            _shell.Run((cancel, progress) => Work.PlanCredits(), AskCredits);
        }

        /// <summary>
        /// Makes sure it is known where MMD Credit Manager is: found by itself, or chosen by the
        /// user. Then calls <paramref name="then"/>; false when it is still not known.
        /// </summary>
        public void NeedCreditManager(Action<bool> then)
        {
            if (Work.KnowsCreditManager) then(true);
            else _shell.Run((cancel, progress) => Work.FindCreditManager(), found => then(found || ChooseCreditManager()));
        }

        /// <summary>"Choose folder...": true when a folder with the database was chosen.</summary>
        public bool ChooseCreditManager()
        {
            if (_shell.Busy) return false;
            string start = Work.KnowsCreditManager ? Work.Settings.CreditManagerFolder : null;
            string folder = _shell.Prompts.PickFolder(_shell.Owner, Strings.Get("Settings.Credits.Pick"), start);
            if (string.IsNullOrEmpty(folder) || _shell.Busy) return false;
            if (Work.SetCreditManager(folder)) return true;
            if (!_shell.TellSkipped()) _shell.Prompts.Tell(_shell.Owner, Strings.Get("Credits.NoList"), Severity.Warning);
            return false;
        }

        private void AskCredits(CreditPlan plan)
        {
            if (plan.State != CreditState.Ready || plan.Moves.Count == 0)
            {
                string why = plan.State == CreditState.NoList ? Strings.Get("Credits.NoList")
                    : plan.State == CreditState.CannotRead ? Strings.Get("Credits.CannotRead")
                    : Strings.Get("Credits.Nothing") + (plan.NotFound == 0 ? "" : Environment.NewLine + Strings.Get("Credits.NotFound", plan.NotFound))
                                                     + (plan.NotChecked.Count == 0 ? "" : Environment.NewLine + Strings.Get("Credits.NotChecked", plan.NotChecked.Count));
                _shell.Prompts.Tell(_shell.Owner, why, plan.State == CreditState.Ready ? Severity.Info : Severity.Warning);
                return;
            }

            CreditMode? mode = _shell.Prompts.AskCredits(_shell.Owner, plan, Work.DatabaseMode);
            if (mode == null) return;
            _shell.Run((cancel, progress) => Work.UpdateCredits(plan, mode.Value), item =>
            {
                if (item.Outcome == ApplyOutcome.Updated) return; // the status line says so
                if (_shell.Prompts.ShowResults(_shell.Owner, ResultList.ForCredits(item, Work.Log)) == AfterResults.TryAgain) Credits();
            });
        }

        /// <summary>"Clean up backups...": looks for backups no longer needed, asks which to delete, deletes them.</summary>
        public void CleanUp()
        {
            if (_shell.Busy) return;
            _shell.Run((cancel, progress) => Work.PlanCleanup(), plan =>
            {
                if (plan.NotesUnreadable)
                {
                    _shell.Prompts.Tell(_shell.Owner, Strings.Get("Cleanup.NotesUnreadable"), Severity.Warning);
                    return;
                }

                if (plan.Count(CleanupMode.AllButLastUpdate) == 0)
                {
                    string why = Work.Session.Projects.Count == 0 ? "Cleanup.NoProjects" : "Cleanup.Nothing";
                    _shell.Prompts.Tell(_shell.Owner, Strings.Get(why), Severity.Info);
                    return;
                }

                CleanupMode? mode = _shell.Prompts.AskCleanup(_shell.Owner, plan);
                if (mode == null) return;
                _shell.Run((cancel, progress) => Work.CleanUpBackups(plan, mode.Value, cancel, progress), outcome =>
                {
                    if (outcome.NotesUnreadable)
                        _shell.Prompts.Tell(_shell.Owner, Strings.Get("Cleanup.NotesUnreadable"), Severity.Warning);
                    else if (outcome.NotDeleted > 0)
                        _shell.Prompts.Tell(_shell.Owner, Strings.Get("Log.Cleanup.Failed", outcome.NotDeleted), Severity.Warning);
                }, canCancel: true);
            });
        }

        /// <summary>"Undo this update" and "Undo last update...".</summary>
        public void Undo()
        {
            if (_shell.Busy) return;

            ApplyJournal last = Work.LastUpdate();
            if (last == null)
            {
                _shell.Prompts.Tell(_shell.Owner, Strings.Get("Settings.Undo.Nothing"), Severity.Info);
                return;
            }

            // Files on a server are not restored, so they are not in the question. When there are no
            // others nothing will change, and there is nothing to ask: the results say where the backups are.
            List<string> files = last.Entries.Where(e => e.ForUndo && !e.OnServer).Select(e => PathText.FileName(e.File)).ToList();
            string text = Strings.Get("Confirm.Undo.Text", last.Started, DialogBase.ListHere);
            if (files.Count > 0 && !_shell.Ask(Questions.Undo, Strings.Get("Confirm.Undo.Title"), text, Strings.Get("Confirm.Undo.Go"), files)) return;

            PutBack(null, evenIfChangedSince: false);
        }

        /// <summary>
        /// Looks for an update that was interrupted and, if there is one, asks what to do about
        /// it. Its files are looked at in the background: they may be many, or on a slow drive.
        /// </summary>
        public void Recover()
        {
            if (_shell.Busy) return;

            ApplyJournal notes = Work.Unfinished();
            if (notes == null) return;

            _shell.Run((cancel, progress) => Work.Look(notes), states =>
            {
                switch (_shell.Prompts.ShowRecovery(_shell.Owner, states))
                {
                    case RecoveryChoice.Finish:
                        Finish(notes);
                        break;
                    case RecoveryChoice.PutBack:
                        PutBack(notes, evenIfChangedSince: false);
                        break;
                }
            });
        }

        /// <summary>"Finish updating", also when tried again. Saying no while MMD or MMD Credit Manager is running leaves it for later.</summary>
        private void Finish(ApplyJournal notes)
        {
            if (notes == null && !Work.HasListsToFinish) return;
            var warnings = new List<string>();
            if (notes != null && Work.IsMmdRunning)
            {
                var running = Problem.Warning(ProblemCode.MmdRunning, "");
                warnings.Add(Strings.Say(running) + " " + Strings.WhatToDo(running));
            }

            if (Work.CreditManagerInTheWayOf(notes)) warnings.Add(Strings.Get("Credits.Running"));
            if (warnings.Count > 0 && !_shell.Prompts.AskYesNo(_shell.Owner, Strings.Get("Recovery.MmdRunning", string.Join("\n\n", warnings)))) return;

            _shell.Run((cancel, progress) => Work.FinishUpdate(notes), AfterFinish);
        }

        private void AfterFinish(ApplyReport report)
        {
            if (Work.Settings.PlaySound) _shell.Prompts.Chime();
            switch (_shell.Prompts.ShowResults(_shell.Owner, ResultList.ForFinish(report, Work.Log)))
            {
                case AfterResults.TryAgain:
                    Finish(Work.Unfinished());
                    break;
                case AfterResults.Undo:
                    Undo();
                    break;
            }
        }

        /// <param name="unfinished">The notes of an interrupted update, or null for the last finished one.</param>
        private void PutBack(ApplyJournal unfinished, bool evenIfChangedSince)
        {
            _shell.Run((cancel, progress) => unfinished == null
                    ? Work.Undo(evenIfChangedSince)
                    : Work.PutBackUnfinished(unfinished, evenIfChangedSince),
                result => AfterUndo(unfinished, result, evenIfChangedSince));
        }

        private void AfterUndo(ApplyJournal unfinished, ApplyResult result, bool forced)
        {
            if (result == null) return;

            if (result.Items.All(i => i.Problems.Count == 0))
            {
                _shell.Say("Settings.Undo.Done");
                return;
            }

            // A project saved by something else since (MMD, most likely) is not overwritten without asking.
            // Files left alone on a server have no part in that; they are told in the results afterwards.
            List<ApplyItem> notBack = result.Items.Where(i => i.Problems.Count > 0 && !i.LeftOnServer).ToList();
            List<ApplyItem> changedSince = notBack.Where(i => i.Problems.All(p => p.Code == ProblemCode.ChangedOutside)).ToList();
            if (!forced && changedSince.Count > 0 && changedSince.Count == notBack.Count)
            {
                string question = Strings.Get("Recovery.Overwrite", DialogBase.ListHere);
                if (_shell.Prompts.AskYesNo(_shell.Owner, question, changedSince.Select(i => i.FileName).ToList(), careful: true))
                {
                    PutBack(unfinished, evenIfChangedSince: true);
                    return;
                }

                result.Items.RemoveAll(i => !i.LeftOnServer); // about the others the user has just decided
                if (result.Items.Count == 0) return;
            }

            if (_shell.Prompts.ShowResults(_shell.Owner, ResultList.ForUndo(result, Work.Log)) == AfterResults.TryAgain)
                PutBack(unfinished, forced);
        }
    }
}
