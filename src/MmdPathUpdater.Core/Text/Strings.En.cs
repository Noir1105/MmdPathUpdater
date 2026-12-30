using System;
using System.Collections.Generic;

namespace MmdPathUpdater.Text
{
    /// <summary>
    /// English. Wording rules: no technical terms, no
    /// error codes, always say whether the user's file was changed, and say what to do next.
    /// Write "software", not "program".
    /// </summary>
    public static partial class Strings
    {
        private static Dictionary<string, string> En()
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                // ---- Used everywhere ---------------------------------------------------
                ["Common.OK"] = "OK",
                ["Common.Cancel"] = "Cancel",
                ["Common.Close"] = "Close",
                ["Common.Yes"] = "Yes",
                ["Common.No"] = "No",
                ["Common.Browse"] = "Browse...",
                ["Common.Add"] = "Add...",
                ["Common.Remove"] = "Remove",
                ["Common.WhatToDo"] = "What to do: {0}",
                ["Common.CopyDetails"] = "Copy details",
                ["Common.DetailsCopied"] = "Copied. Paste it into your bug report.",
                ["Common.More"] = "... and {0} more",
                ["Common.OpenYourself"] = "This couldn't be opened. Please go there yourself:\n\n{0}",

                ["Tab.Fix"] = "Fix paths",
                ["Tab.Rules"] = "Folder rules",
                ["Tab.Settings"] = "Settings",
                ["Tab.Help"] = "Help",

                // ---- Fix paths tab -----------------------------------------------------
                ["Fix.Projects"] = "1. Project files",
                ["Fix.AddFiles"] = "Add files...",
                ["Fix.AddFolder"] = "Add folder...",
                ["Fix.Remove"] = "Remove",
                ["Fix.Reload"] = "Reload",
                ["Fix.Reopen"] = "Reopen last session",
                ["Fix.Col.File"] = "File",
                ["Fix.Col.Type"] = "Type",
                ["Fix.Col.Used"] = "Files used",
                ["Fix.Col.Missing"] = "Missing",
                ["Fix.Col.Status"] = "Status",
                ["Fix.DropTip"] = "Tip: you can drag files or folders onto this window.",
                ["Fix.Files"] = "2. Files these projects use",
                ["Fix.Show"] = "Show:",
                ["Fix.Show.Missing"] = "Missing only",
                ["Fix.Show.All"] = "All",
                ["Fix.Find"] = "Find:",
                ["Fix.Col.RowStatus"] = "Status",
                ["Fix.Col.Kind"] = "Kind",
                ["Fix.Col.Old"] = "Old location",
                ["Fix.Col.New"] = "New location",
                ["Fix.Col.UsedCount"] = "Used",
                ["Fix.Locate"] = "Locate...",
                ["Fix.SearchMine"] = "Search my asset folders",
                ["Fix.SearchOther"] = "Search another folder...",
                ["Fix.Clear"] = "Clear fix",
                ["Fix.Credits"] = "3. MMD Credit Manager files",
                ["Fix.Credits.Database"] = "Update the database",
                ["Fix.Credits.Database.Count"] = " ({0} {0|entry|entries})",
                ["Fix.Credits.Projects"] = "Update .mcmp files",
                ["Fix.Credits.Empty"] = ".mcmp files beside your projects are added automatically. You can add others too.",
                ["Fix.Credits.Off"] = "Turned off. .mcmp files won't be updated.",
                ["Fix.Preview"] = "Preview...",
                ["Fix.Apply"] = "Apply fixes",
                ["Fix.Log"] = "Log",
                ["Fix.Summary"] = "{0} {0|file|files} used   |   {1} {1|was|were} missing   |   {2} fixed   |   {3} still missing",
                ["Fix.Summary.Empty"] = "Add a project to begin.",
                ["Fix.Candidates"] = "({0} possible {0|file|files})",
                ["Fix.Candidates.Folder"] = "({0} possible {0|folder|folders})",
                ["Fix.Reopened"] = "Last session reopened: {0} {0|project|projects}, {1} {1|fix|fixes} restored.",
                ["Fix.Reopened.Waiting"] = "{0} {0|fix|fixes} not restored yet, because the new files can't be found. If they're on an external drive, plug it in and press Reload.",
                ["Fix.NoMatch"] = "No matching files.",
                ["Menu.CopyOld"] = "Copy old location",
                ["Menu.CopyNew"] = "Copy new location",

                ["Project.Ok"] = "Nothing missing",
                ["Project.Missing"] = "{0} missing",
                ["Project.Partly"] = "{0} fixed, {1} still missing",
                ["Project.Ready"] = "All fixed. Press Apply fixes.",
                ["Project.CannotRead"] = "Can't be read",
                ["Project.CannotRead.Old"] = "Can't be read (saved by an older MMD)",

                // ---- Names of things ---------------------------------------------------
                ["ProjectType.Pmm"] = "PMM",
                ["ProjectType.Emm"] = "EMM",

                ["PathKind.Model"] = "Model",
                ["PathKind.Accessory"] = "Accessory",
                ["PathKind.Effect"] = "Effect",
                ["PathKind.Sound"] = "Sound",
                ["PathKind.Video"] = "Video",
                ["PathKind.Picture"] = "Picture",
                ["PathKind.Folder"] = "Folder",

                ["RowStatus.Ok"] = "OK",
                ["RowStatus.Missing"] = "Missing",
                ["RowStatus.Fixed"] = "Fixed",
                ["RowStatus.NeedsChoice"] = "Choose one",
                ["RowStatus.Unknown"] = "Can't tell",
                ["RowStatus.Problem"] = "Problem",
                ["RowStatus.Ignored"] = "Switched off",

                ["FixedBy.None"] = "Fixed",
                ["FixedBy.You"] = "Fixed",
                ["FixedBy.Rule"] = "Fixed (rule)",
                ["FixedBy.Search"] = "Fixed (search)",

                ["RuleSource.You"] = "Your pick",
                ["RuleSource.Search"] = "Folder search",
                ["RuleSource.Typed"] = "Typed by you",
                ["RuleSource.Remembered"] = "Remembered",

                ["FileState.Updated"] = "already updated",
                ["FileState.Original"] = "not updated yet",
                ["FileState.Unexpected"] = "changed since then",

                ["ApplyOutcome.Updated"] = "Updated and checked. Safe to open in MMD.",
                ["ApplyOutcome.NotChanged"] = "Not changed.",
                ["ApplyOutcome.PutBack"] = "The original was restored.",
                ["ApplyOutcome.NeedsHelp"] = "Needs your attention.",

                ["Row.Unknown.Tip"] = "Set where MMD is installed in Settings.",
                ["Row.OnServer.Tip"] = "Network locations aren't opened. If there's a copy on this PC, locate it or search for it.",

                // ---- Choosing files and folders ----------------------------------------
                ["Dialog.AddFiles"] = "Choose MMD project files (Ctrl or Shift to pick several)",
                ["Dialog.AddFiles.Filter"] = "MMD projects (*.pmm;*.emm)|*.pmm;*.emm|All files (*.*)|*.*",
                ["Dialog.AddFolder"] = "Choose folders with MMD projects (Ctrl or Shift to pick several)",
                ["Dialog.Locate"] = "Where is {0} now?",
                ["Dialog.Locate.Filter"] = "This kind of file (*{0})|*{0}|All files (*.*)|*.*",
                ["Dialog.SearchFolder"] = "Choose a folder to search for the missing files",
                ["Dialog.RememberFolder"] = "Always search this folder?\n\n{0}\n\nIt will be added to \"My asset folders\" in Settings.",
                ["Dialog.AutoBackups"] = "Found {0} automatic {0|backup|backups} made by the MMBackup plugin.\n\nFix {0|it|them} too?",
                ["Dialog.NoProjects"] = "No MMD projects (.pmm or .emm) were found there.",
                ["Dialog.AddCredits"] = "Choose .mcmp files (Ctrl or Shift to pick several)",
                ["Dialog.AddCredits.Filter"] = "MMD Credit Manager projects (*.mcmp)|*.mcmp|All files (*.*)|*.*",
                ["Dialog.AddCreditFolder"] = "Choose folders with .mcmp files (Ctrl or Shift to pick several)",
                ["Dialog.NoCredits"] = "No .mcmp files were found there.",
                ["Dialog.NetworkPlaces"] = "Skipped, because network locations can't be used:\n\n{0}\n\nTo use one, give it a drive letter first: in File Explorer, choose Map network drive.",

                // ---- While working -----------------------------------------------------
                ["Progress.Cleanup"] = "Deleting backups...",
                ["Progress.Loading"] = "Reading projects...",
                ["Progress.Checking"] = "Checking files...",
                ["Progress.Searching"] = "Searching... {0} {0|file|files} checked",
                ["Progress.Saving"] = "Saving {0}...",
                ["Progress.Done"] = "Done.",

                ["Search.Found"] = "{0} found. {1} still missing.",
                ["Search.Nothing"] = "None of the missing files are there.",
                ["Search.NothingMissing"] = "Nothing is missing.",
                ["Search.NoFolders"] = "You haven't set up any asset folders yet.\n\nAdd one under \"My asset folders\" in Settings, or use \"Search another folder...\".",

                // ---- Activity log ------------------------------------------------------
                ["Log.Title"] = "Activity",
                ["Log.Copy"] = "Copy",
                ["Log.Clear"] = "Clear",
                ["Log.Started"] = "{0} {1} started.",
                ["Log.Loaded"] = "Read {0}: {1} {1|file|files} used, {2} missing.",
                ["Log.CannotRead"] = "Could not read {0}.",
                ["Log.ReloadedAll"] = "Reloaded. Nothing has changed.",
                ["Log.ReloadedNew"] = "Reloaded. New files: {0}. Changed files: {1}.",
                ["Log.Removed"] = "Removed {0} from the list.",
                ["Log.Reloaded"] = "{0} was changed. Reloaded.",
                ["Log.NetworkPlace"] = "Skipped a network location: {0}",
                ["Log.Located"] = "Located {0}.",
                ["Log.RuleLearned"] = "Rule learned: {0} → {1}",
                ["Log.RuleAdded"] = "Rule added: {0} → {1}",
                ["Log.RuleChanged"] = "Rule changed: {0} → {1}",
                ["Log.RuleDeleted"] = "Rule deleted: {0} → {1}",
                ["Log.FixedMore"] = "{0} more {0|file|files} fixed by folder rules.",
                ["Log.SearchStart"] = "Searching {0}",
                ["Log.SearchDone"] = "Search finished: {0} {0|file|files} checked, {1} found, {2} still missing.",
                ["Log.SearchCancelled"] = "Search canceled.",
                ["Log.BackupMade"] = "Backup of {0} kept in {1}",
                ["Log.Saved"] = "Saved and checked {0}: {1} {1|location|locations} changed.",
                ["Log.Undone"] = "Restored the original of {0}.",
                ["Log.MmdFound"] = "MMD found in {0}",
                ["Log.CreditsFound"] = "MMD Credit Manager found in {0}",
                ["Log.CreditsSaved"] = "MMD Credit Manager's database updated: {0} {0|entry|entries} added, {1} removed.",
                ["Log.CreditsAdded"] = "Read {0}: {1} {1|item|items}.",
                ["Log.SettingsNotSaved"] = "Your settings couldn't be saved. They will be lost when you close the software.",

                // ---- Preview -----------------------------------------------------------
                ["Preview.Title"] = "Preview: what will change",
                ["Preview.Intro"] = "Nothing has been saved yet.",
                ["Preview.Empty"] = "Nothing to change yet. Fix a missing file first.",
                ["Preview.Project"] = "{0}   -   {1} {1|location|locations}",
                ["Preview.Show"] = "Show:",
                ["Preview.PerFile"] = "One line per file",
                ["Preview.PerPlace"] = "Every place it is used",
                ["Preview.Col.Where"] = "Where in the project",
                ["Preview.Col.Old"] = "Old location",
                ["Preview.Col.New"] = "New location",
                ["Preview.Col.Places"] = "Places",
                ["Preview.Copy"] = "Copy list",
                ["Preview.Copied"] = "Copied.",
                ["Preview.Total"] = "{0} {0|location|locations} in {1} {1|file|files} will change.",

                // ---- Apply -------------------------------------------------------------
                ["Apply.Title"] = "Apply fixes",
                ["Apply.Intro"] = "{0} {0|file|files} will be updated:",
                ["Apply.Line"] = "{0}   -   {1} {1|location|locations} to change",
                ["Apply.Backup"] = "Backups are made first, in:",
                ["Apply.Go"] = "Apply",
                ["Apply.DontAsk.Tip"] = "You can turn this back on in Settings. You'll still see it if MMD is open, or if MMD Credit Manager is open and its files will change.",
                ["Result.Title"] = "Results",
                ["Result.NothingSaved"] = "Nothing was saved because of a problem.",
                ["Result.TryAgain"] = "Try again",
                ["Result.Undo"] = "Undo this update",
                ["Result.Group.Attention"] = "Needs attention ({0})",
                ["Result.Group.Fine"] = "No problems ({0})",
                ["Result.Col.File"] = "File",
                ["Result.Col.What"] = "What happened",

                // ---- MMD Credit Manager's database -------------------------------------
                ["Credits.Intro"] = "{0} {0|item|items} in MMD Credit Manager's database {0|has|have} moved.\nUpdate {0|its location|their locations} too? Everything else stays the same.",
                ["Credits.Add"] = "Keep old entries",
                ["Credits.Add.Note"] = "Adds {0} {0|entry|entries}. Old entries stay.",
                ["Credits.Tidy"] = "Remove old entries",
                ["Credits.Tidy.Note"] = "Adds {0} {0|entry|entries}, removes {1} old {1|one|ones}.",
                ["Credits.NotFound"] = "{0} other {0|folder|folders} can't be found and won't be changed.",
                ["Credits.NotChecked"] = "{0} {0|folder|folders} on network locations won't be changed.",
                ["Credits.Backup"] = "A backup is made first. You can undo this in Settings.",
                ["Credits.Running"] = "MMD Credit Manager is open. Close it first, or it may overwrite the update.",
                ["Credits.Go"] = "Update",
                ["Credits.Later"] = "Not now",
                ["Credits.Nothing"] = "The database doesn't need updating.",
                ["Credits.NoList"] = "DataBase.xml isn't in that folder.\n\nChoose the folder with MMD Credit Manager. It creates this file the first time you save an item's details.",
                ["Credits.CannotRead"] = "Not changed: the file can't be read. Close MMD Credit Manager and try again.",
                ["Credits.Busy"] = "Not changed: the file is in use, or was just changed.",
                ["Credits.Busy.Do"] = "Close MMD Credit Manager, then press Try again.",
                ["Credits.Status.Ok"] = "Nothing to update",
                ["Credits.Status.Update"] = "{0} {0|folder|folders} to update",
                ["Credits.Status.Both"] = "{0} to update, {1} not found",
                ["Credits.Status.NotFound"] = "{0} {0|folder|folders} not found",
                ["Credits.Status.Gone"] = "File not found",
                ["Credits.Status.NotFound.Tip"] = "These folders can't be found:\n\n{0}\n\nTo update them, locate them in the list above.",
                ["Result.Credits.Project"] = "Updated: {0} {0|folder|folders}.",
                ["Result.Credits.Database"] = "Updated: {0} {0|entry|entries} added, {1} removed.",
                ["Result.Credits.Lost"] = "Not updated: {0} {0|folder|folders}. The new location can't be found.",
                ["Result.Credits.Lost.Do"] = "If it's on a removable or network drive, connect the drive and press Try again.",

                // ---- Questions asked before an action ----------------------------------
                ["Confirm.DontAsk"] = "Don't ask again",
                ["Confirm.RemoveProject.Title"] = "Remove from the list?",
                ["Confirm.RemoveProject.Text"] = "Fixes you haven't applied will be forgotten.\nProject files are not touched.",
                ["Confirm.RemoveProject.Many"] = "{0} projects are selected.",
                ["Confirm.RemoveProject.Go"] = "Remove",
                ["Confirm.DeleteRule.Title"] = "Delete this rule?",
                ["Confirm.DeleteRule.Text"] = "Files already fixed stay fixed.",
                ["Confirm.DeleteRule.Go"] = "Delete",
                ["Confirm.Undo.Title"] = "Undo the last update?",
                ["Confirm.Undo.Text"] = "These files will go back to how they were before the update of {0}:\n\n{1}",
                ["Confirm.Undo.Go"] = "Undo",

                ["Question.Apply"] = "Applying fixes (shows a summary)",
                ["Question.Undo"] = "Undoing the last update",
                ["Question.RemoveProject"] = "Removing a project from the list",
                ["Question.DeleteRule"] = "Deleting a folder rule",

                // ---- Several files with the same name ----------------------------------
                ["Choose.Title"] = "Which file is it?",
                ["Choose.Title.Folder"] = "Which folder is it?",
                ["Choose.Used"] = "The project used:",
                ["Choose.Several"] = "Several files have this name. Pick one:",
                ["Choose.Several.Folder"] = "Several folders have this name. Pick one:",
                ["Choose.Closest"] = "closest match",
                ["Choose.Use"] = "Use this file",
                ["Choose.Use.Folder"] = "Use this folder",
                ["Choose.Skip"] = "Skip",

                // ---- After an interruption ---------------------------------------------
                ["Recovery.Title"] = "Welcome back",
                ["Recovery.Intro"] = "The software closed in the middle of an update.\nNothing is lost: every file has a backup.",
                ["Recovery.OnServer"] = "on a network location, not checked",
                ["Recovery.Finish"] = "Finish updating",
                ["Recovery.PutBack"] = "Restore the originals",
                ["Recovery.Later"] = "Decide later",
                ["Recovery.Overwrite"] = "These files have changed since the update:\n\n{0}\n\nRestore the originals anyway? The current versions will be kept in the backup folder.",
                ["Recovery.MmdRunning"] = "{0}\n\nUpdate anyway?",
                ["Session.Restore"] = "The software didn't close properly last time.\n\nPick up where you left off?",
                ["Crash.WhileUpdating"] = "Something went wrong during the update. The software must close. Nothing is lost: every file has a backup. Next time, you can finish the update or restore the originals.",
                ["Crash.Noted"] = "Details are in:\n{0}",

                // ---- Folder rules tab --------------------------------------------------
                ["Rules.Intro"] = "A folder rule says: \"everything that was under A is now under B\".\nRules are made when you locate a file. You can also add your own. See Help for examples.",
                ["Rules.Col.On"] = "On",
                ["Rules.Col.Old"] = "Old folder",
                ["Rules.Col.New"] = "New folder",
                ["Rules.Col.From"] = "Learned from",
                ["Rules.Col.Fixed"] = "Fixed",
                ["Rules.Col.Remember"] = "Remember",
                ["Rules.Add"] = "Add rule...",
                ["Rules.Edit"] = "Edit...",
                ["Rules.Delete"] = "Delete",
                ["Rules.TryAll"] = "Try all rules again",
                ["Rules.OneFile"] = "(one file)",
                ["Rules.Empty"] = "No rules yet. Locate a file, and one is made for you.",
                ["Rules.Tried"] = "{0} more {0|file|files} fixed.",
                ["Rules.Tried.None"] = "No more files could be fixed.",
                ["RuleEdit.Add"] = "Add a folder rule",
                ["RuleEdit.Edit"] = "Edit folder rule",
                ["RuleEdit.Old"] = "Files used to be under:",
                ["RuleEdit.New"] = "They are now under:",
                ["RuleEdit.PickNew"] = "Choose the folder where the files are now",
                ["RuleEdit.Invalid"] = "Fill in two different folders.",
                ["RuleEdit.Duplicate"] = "This rule already exists.",
                ["RuleEdit.Example"] = "Example:   C:\\Old\\Effects   is now   E:\\MMD\\Effects",
                ["RuleEdit.OldTip"] = "The start of the old location, as saved in the projects. The drop-down list offers the folders your missing files were in.",
                ["RuleEdit.NewTip"] = "Where that folder is now. The rule is used only if the file is really there.",

                // ---- Settings tab ------------------------------------------------------
                ["Settings.Language"] = "Language",
                ["Settings.Language.Auto"] = "Follow Windows ({0})",
                ["Settings.Mmd"] = "Where MMD is installed",
                ["Settings.Mmd.Find"] = "Find automatically",
                ["Settings.Mmd.Found"] = "Found: {0}",
                ["Settings.Mmd.NothingNew"] = "Nothing new was found.",
                ["Settings.Mmd.NotFound"] = "MMD wasn't found.\n\nPress Add... and choose the folder with MikuMikuDance.exe.",
                ["Settings.Mmd.Pick"] = "Choose the folder with MikuMikuDance.exe",
                ["Settings.Mmd.NotThere"] = "MikuMikuDance.exe isn't in that folder.",
                ["Settings.Assets"] = "My asset folders",
                ["Settings.Assets.Note"] = "(searched automatically for missing files)",
                ["Settings.Assets.Pick"] = "Choose a folder where you keep assets (models, accessories, effects, sounds, videos, pictures)",
                ["Settings.Backups"] = "Backups",
                ["Settings.Backups.Note"] = "Kept in \"{0}\" next to each project",
                ["Settings.Backups.None"] = "No backups yet. The first one is made when you apply fixes.",
                ["Settings.Backups.NoProjects"] = "Add a project on the Fix paths tab first.",
                ["Settings.Undo"] = "Undo last update...",
                ["Settings.Undo.Nothing"] = "Nothing to undo.",
                ["Settings.Undo.Done"] = "The originals were restored.",
                ["Settings.Cleanup"] = "Clean up backups...",
                ["Cleanup.Title"] = "Clean up backups",
                ["Cleanup.Intro"] = "Which backups can go? Check first that your projects open fine in MMD.",
                ["Cleanup.Older"] = "Older backups",
                ["Cleanup.Older.Note"] = "Deletes {0} {0|file|files} ({1}). The newest backup of each project stays.",
                ["Cleanup.All"] = "All except the last update",
                ["Cleanup.All.Note"] = "Deletes {0} {0|file|files} ({1}). You can still undo the last update.",
                ["Cleanup.None"] = "There are no older backups.",
                ["Cleanup.Bin"] = "Deleted backups go to the Recycle Bin, except on network drives and USB sticks, where they're gone for good.",
                ["Cleanup.Go"] = "Delete",
                ["Cleanup.Nothing"] = "Nothing to clean up. Only the backups needed to undo the last update are left.",
                ["Cleanup.NotesUnreadable"] = "No backups were deleted. The record of the last update can't be read, so the software can't tell which backups Undo needs. Try again later, or after your next update.",
                ["Cleanup.NoProjects"] = "Add your projects on the Fix paths tab first. Backups are looked for in the same folder.",
                ["Log.Cleanup"] = "Deleted {0} old {0|backup|backups} ({1}).",
                ["Log.Cleanup.Failed"] = "{0} {0|backup|backups} couldn't be deleted. {0|It|They} may be open in other software.",
                ["Settings.OpenBackups"] = "Open backup folder",
                ["Settings.Credits"] = "MMD Credit Manager",
                ["Settings.Credits.None"] = "(not set)",
                ["Settings.Credits.Choose"] = "Choose folder...",
                ["Settings.Credits.Update"] = "Update database now...",
                ["Settings.Credits.Mode"] = "How to update the database:",
                ["Settings.Credits.Note"] = "\"{0}\" only removes replaced entries",
                ["Settings.Credits.Pick"] = "Choose the folder with MMD Credit Manager",
                ["Settings.Restore"] = "Offer to restore my work after an unexpected close",
                ["Settings.Sound"] = "Play a sound when a search or update finishes",
                ["Settings.CheckUpdates"] = "Check for a new version when the software starts",
                ["Settings.Questions"] = "Ask me before:",
                ["Settings.Advanced"] = "Advanced",
                ["Settings.CodePage"] = "Text MMD can read on this PC",
                ["Settings.CodePage.Auto"] = "Automatic ({0})",
                ["Settings.CodePage.Reload"] = "This changes how names in projects are read. Your projects will be reloaded.",
                ["CodePage.932"] = "Japanese",
                ["CodePage.936"] = "Simplified Chinese",
                ["CodePage.950"] = "Traditional Chinese",
                ["CodePage.949"] = "Korean",
                ["CodePage.1252"] = "Western European",
                ["CodePage.Other"] = "Code page {0}",

                // ---- About -------------------------------------------------------------
                ["About.Version"] = "Version {0}",
                ["About.Author"] = "Author: {0}",
                ["About.Licence"] = "License: {0}",
                ["About.ProjectPage"] = "Project page",
                ["About.CheckUpdates"] = "Check for updates",
                ["About.UpToDate"] = "You have the newest version.",
                ["About.NewVersion"] = "Version {0} is available. Open the project page to get it?",
                ["About.NewVersion.Note"] = "Version {0} is available. You can get it from About, on the Help tab.",
                ["About.CheckFailed"] = "Couldn't check for updates. Check your internet connection.",
                ["About.Credits"] = "Thanks to the authors whose published work explained the file formats. None of their code is included.",

                // ---- Report a problem --------------------------------------------------
                ["Report.OpenForm"] = "Open report form",
                ["Report.CopyVersions"] = "Copy version info",
                ["Report.CopyLog"] = "Copy log",
                ["Report.VersionsCopied"] = "Version info copied. Paste it under \"Versions\" in the form.",
                ["Report.LogCopied"] = "Log copied. Paste it under \"Log\" in the form.",
                ["Report.NotCopied"] = "Couldn't copy. Please try again.",
                ["Tip.Report.OpenForm"] = "Opens in your browser.",
                ["Tip.Report.CopyVersions"] = "The versions of this software, MMD, MikuMikuEffect and Windows.",
                ["Tip.Report.CopyLog"] = "What the software has done since it started.",

                // ---- Tooltips ---------------------------
                ["Tip.Projects.Type"] = "PMM is the MMD project. EMM is its effect file.",
                ["Tip.Files.Status"] = "Missing: MMD can't find it. Fixed: a new location is set. Choose one: several files match. Problem: the new location can't be used.",
                ["Tip.Files.Kind"] = "Model, accessory, effect, sound, video or picture. Folder: used by a .mcmp file.",
                ["Tip.Files.Old"] = "The location saved in the project.",
                ["Tip.Files.Used"] = "How many places use this file. One fix updates them all.",
                ["Tip.Fix.AddFiles"] = "Add projects. Hold Ctrl or Shift to pick several. Effect files with the same name are added too.",
                ["Tip.Fix.AddFolder"] = "Add every project in the folders you choose, including subfolders.",
                ["Tip.Fix.Remove"] = "Take the selected projects off the list. Hold Ctrl or Shift to select several, or press Ctrl+A for all. The files themselves are not touched.",
                ["Tip.Fix.Reload"] = "Read changed projects again, and add new ones from the folders you added.",
                ["Tip.Fix.Find"] = "Type part of a file name.",
                ["Tip.Fix.Locate"] = "Choose where the selected file or folder is now.",
                ["Tip.Fix.SearchMine"] = "Look for missing files and folders by name in your asset folders.",
                ["Tip.Fix.SearchOther"] = "Look for missing files and folders by name in a folder you choose.",
                ["Tip.Fix.Clear"] = "Undo the fix for the selected file or folder.",
                ["Tip.Fix.Credits.Database"] = "When you apply fixes, the locations in MMD Credit Manager's database are updated too. Nothing else in it changes, and only items already there are updated. Choose how in Settings.",
                ["Tip.Fix.Credits.Projects"] = "Also update the folders in these .mcmp files when you apply fixes. Everything else stays the same.",
                ["Tip.Fix.Credits.AddFiles"] = "Add .mcmp files. Hold Ctrl or Shift to pick several.",
                ["Tip.Fix.Credits.AddFolder"] = "Add every .mcmp file in the folders you choose, including subfolders.",
                ["Tip.Fix.Credits.Remove"] = "Take the selected files off the list. The files themselves are not touched.",
                ["Tip.Fix.Preview"] = "See every change before it is saved.",
                ["Tip.Fix.Apply"] = "Save the new locations to your projects. Backups are made first.",
                ["Tip.Rules.On"] = "Uncheck to pause this rule.",
                ["Tip.Rules.Folders"] = "Files that were under the old folder are looked for under the new one.",
                ["Tip.Rules.Fixed"] = "How many files this rule has fixed this time.",
                ["Tip.Rules.Remember"] = "Keep this rule for next time. Uncheck to use it only this time.",
                ["Tip.Rules.Delete"] = "Delete the selected rule. Files already fixed stay fixed.",
                ["Tip.Rules.TryAll"] = "Try every active rule on the files still missing.",
                ["Tip.Settings.Mmd"] = "Needed for files kept in MMD's own folder. Usually found automatically.",
                ["Tip.Settings.Assets"] = "For models, accessories, effects, sounds, videos and pictures.",
                ["Tip.Settings.Cleanup"] = "Delete backups you no longer need. You choose which.",
                ["Tip.Settings.OpenBackups"] = "If there are several backup folders, choose one from the menu.",
                ["Tip.Settings.Credits"] = "MMD Credit Manager knows each item by its folder. Update the location after a move to keep the details you entered.",
                ["Tip.Settings.Credits.Update"] = "Shows what would change and lets you choose how to update. Nothing is saved until you agree.",
                ["Tip.Settings.Credits.Mode"] = "Used when \"{0}\" is checked on the Fix paths tab.",
                ["Tip.Settings.CheckUpdates"] = "Asks only for the newest version number. Nothing about you or your files is sent.",
                ["Tip.Settings.CodePage"] = "Leave this on Automatic unless you start MMD with a tool such as Locale Emulator.",
                ["Tip.About.CheckUpdates"] = "Asks only for the newest version number.",

                // ---- Help --------------------------------------------------------------
                ["Help.Topics"] = "Topics",
                ["Help.QuickStart.Title"] = "Quick start",
                ["Help.QuickStart.Text"] =
                    "Moved your files, and now MMD can't find them? Here's how to fix it:\n" +
                    "\n" +
                    "1. In Settings, check where MMD is installed and add your asset folders. You only do this once. Missing files are then searched for automatically.\n" +
                    "2. Press Add files and choose your project (.pmm). Its effect file (.emm) is added too.\n" +
                    "3. If any files are still missing, or were fixed automatically with the wrong location, select one, press Locate, and choose where it is now. Rather not do it one by one? Press Search my asset folders.\n" +
                    "4. Files that moved with it are fixed automatically.\n" +
                    "5. Press Apply fixes, then open the project in MMD. That's it!\n" +
                    "\n" +
                    "GOOD TO KNOW\n" +
                    "  - Close MMD first. Saving there later would overwrite your fixes.\n" +
                    "  - Press Preview to see the changes before you apply them.\n" +
                    "  - Backups are automatic. To go back, press Undo last update in Settings.",

                ["Help.Marks.Title"] = "What the marks mean",
                ["Help.Marks.Text"] =
                    "Missing\n" +
                    "    Not where the project looks. Needs a new location.\n" +
                    "\n" +
                    "Fixed\n" +
                    "    New location set. Press Apply fixes to save it.\n" +
                    "\n" +
                    "Fixed (rule)\n" +
                    "    Fixed automatically by a folder rule.\n" +
                    "\n" +
                    "Fixed (search)\n" +
                    "    Found by name in your asset folders.\n" +
                    "\n" +
                    "Choose one\n" +
                    "    Several files have this name. Double-click to pick one.\n" +
                    "\n" +
                    "Problem\n" +
                    "    The new location can't be used. Point at the row to see why and what to do.\n" +
                    "\n" +
                    "Can't tell\n" +
                    "    Set where MMD is installed in Settings. Files on network locations aren't opened.\n" +
                    "\n" +
                    "Switched off\n" +
                    "    A sound, video or picture turned off in the project. Nothing to do.\n" +
                    "\n" +
                    "OK\n" +
                    "    The file is in the right place. Nothing to do.",

                ["Help.Rules.Title"] = "Folder rules, with examples",
                ["Help.Rules.Text"] =
                    "WHAT IS A FOLDER RULE?\n" +
                    "When you move a folder, everything in it moves too. Locate one file, and the software can work out where the others went. That is a folder rule. Rules are usually made for you. You can also add your own on the Folder rules tab.\n" +
                    "\n" +
                    "HOW A RULE IS MADE\n" +
                    "The software compares the old and new locations. The part that differs becomes the rule:\n" +
                    "\n" +
                    "    old:   C:\\Old    \\Effects\\ikClut\\ikClut.x\n" +
                    "    new:   E:\\MMD    \\Effects\\ikClut\\ikClut.x\n" +
                    "           differs   the same\n" +
                    "\n" +
                    "    rule:  C:\\Old  is now  E:\\MMD\n" +
                    "\n" +
                    "COULD IT CHANGE THE WRONG FILE?\n" +
                    "No. Only missing files are fixed, and only if the new file is really there.\n" +
                    "\n" +
                    "EXAMPLE 1: YOU MOVED A WHOLE FOLDER\n" +
                    "C:\\Old\\Effects is now E:\\MMD\\Effects.\n" +
                    "Locate one effect, and the others are fixed too.\n" +
                    "\n" +
                    "EXAMPLE 2: THE DRIVE LETTER CHANGED\n" +
                    "Your external drive was F: and is now G:.\n" +
                    "Locate one file, and everything on the drive is fixed.\n" +
                    "\n" +
                    "EXAMPLE 3: A PARENT FOLDER WAS RENAMED\n" +
                    "C:\\Old\\Models\\Miku is now E:\\MMD\\Characters\\Miku.\n" +
                    "Locate miku.pmx, and you get this rule:\n" +
                    "    C:\\Old\\Models  is now  E:\\MMD\\Characters\n" +
                    "Other models are fixed too. Effects in C:\\Old\\Effects aren't covered, so locate one of them as well.\n" +
                    "\n" +
                    "EXAMPLE 4: THE FILE ITSELF WAS RENAMED\n" +
                    "C:\\Old\\stage.x is now E:\\MMD\\Stages\\stage_v2.x.\n" +
                    "The rule covers this file only, and is listed as \"(one file)\".\n" +
                    "\n" +
                    "EXAMPLE 5: FOLDERS WENT TO DIFFERENT PLACES\n" +
                    "Models went one way and effects another? Locate one of each to get two rules.\n" +
                    "\n" +
                    "STILL SOME FILES MISSING?\n" +
                    "They may have moved somewhere else. Locate one more, or press Search my asset folders.\n" +
                    "\n" +
                    "TURNING OFF, DELETING OR KEEPING A RULE\n" +
                    "On the Folder rules tab, uncheck On to pause a rule. Rules are kept for next time; uncheck Remember to use one only this time.\n" +
                    "If you pause or delete a rule, files already fixed stay fixed. To undo one, use Clear fix.",

                ["Help.Search.Title"] = "Searching asset folders",
                ["Help.Search.Text"] =
                    "Don't want to locate files one by one? Add your asset folders in Settings.\n" +
                    "\n" +
                    "Missing files are then looked for by name whenever you add a project, or when you press Search my asset folders. Your assets are never changed.\n" +
                    "\n" +
                    "WHAT IF SEVERAL FILES HAVE THE SAME NAME?\n" +
                    "The software picks the one with the best matching folders:\n" +
                    "\n" +
                    "    old       C:\\Old\\Shaders\\full.fx\n" +
                    "    found     E:\\MMD\\Effects\\Shaders\\full.fx    this one: also in \"Shaders\"\n" +
                    "              E:\\MMD\\Effects\\ray\\full.fx\n" +
                    "\n" +
                    "If it can't tell, you'll see \"Choose one\". Double-click to pick the right file.\n" +
                    "\n" +
                    "A SEARCH MAKES RULES TOO\n" +
                    "Each file found also makes a folder rule, so files that moved with it are fixed as well.\n" +
                    "\n" +
                    "SEARCHING A FOLDER ONCE\n" +
                    "Press Search another folder. When asked whether to always search it, answer No.\n" +
                    "\n" +
                    "A large collection can take a while. You can cancel at any time.",

                ["Help.Messages.Title"] = "Messages and what to do",
                ["Help.Messages.Text"] = "Each message tells you whether your file was changed, and what to do.",

                ["Help.Backups.Title"] = "Backups and undo",
                ["Help.Backups.Text"] =
                    "Before each update, your project is copied to the \"_MmdPathUpdater_backup\" folder next to it, sorted by date and time.\n" +
                    "\n" +
                    "HOW DO I GO BACK?\n" +
                    "Press Undo last update in Settings, or copy a file back from the backup folder yourself.\n" +
                    "\n" +
                    "CAN I DELETE THE BACKUPS?\n" +
                    "Yes, once your projects work in MMD. Press Clean up backups in Settings. The software never deletes them by itself, and it keeps what Undo last update needs.\n" +
                    "\n" +
                    "WHAT IF THE PC STOPS HALFWAY?\n" +
                    "Don't worry, a project is never left half-saved. Next time you start the software, you can finish the update or restore the originals.\n" +
                    "\n" +
                    "HOW DO I KNOW THE FILE IS FINE?\n" +
                    "The software checks that only the locations have changed. If anything looks wrong, it restores the original.",

                ["Help.Credits.Title"] = "MMD Credit Manager",
                ["Help.Credits.Text"] =
                    "MMD Credit Manager knows each item by its folder. Once the folder moves, it no longer finds the details you entered, such as the author and source. This software can update its files together with your projects.\n" +
                    "\n" +
                    "HOW DO I UPDATE THEM?\n" +
                    "Select what to update at the bottom of the Fix paths tab. It is then updated each time you press Apply fixes. This part only shows if you have MMD Credit Manager. Not there? Choose its folder in Settings.\n" +
                    "- Update the database: covers all the items you've saved. Set the MMD Credit Manager folder first.\n" +
                    "- Update .mcmp files: on by default. .mcmp files beside your projects are added automatically. You can add others too.\n" +
                    "Only the locations change. Everything else stays the same.\n" +
                    "\n" +
                    "KEEP OR REMOVE OLD ENTRIES?\n" +
                    "Choose in Settings. Both add an entry for the new folder. Its other details stay the same.\n" +
                    "- Keep old entries: old entries stay.\n" +
                    "- Remove old entries: replaced entries are removed.\n" +
                    "Entries whose folder can't be found are never removed.\n" +
                    "\n" +
                    "PROJECTS FIXED, BUT NOT MMD CREDIT MANAGER?\n" +
                    "If the boxes weren't checked when you applied your fixes, MMD Credit Manager's files still have the old locations. You can update them later:\n" +
                    "- Database: press Update database now in Settings.\n" +
                    "- .mcmp files: select Update .mcmp files, add them, then press Apply fixes.\n" +
                    "The backups of your projects tell the software where the files went. Keep them until you're done.\n" +
                    "\n" +
                    "WHAT IF A FOLDER CAN'T BE FOUND?\n" +
                    "Missing folders of .mcmp files are listed with the missing files. They are searched for in your asset folders too, and you can locate them in the same way.\n" +
                    "Many folders not found in the database? Check the MikuMikuDance folder set in MMD Credit Manager. It should be the one with MikuMikuDance.exe.\n" +
                    "\n" +
                    "WHY ISN'T A NEW ITEM IN THE DATABASE?\n" +
                    "This software only updates items that are already there. To add one, save it in MMD Credit Manager. Folder, name, type, author and ID (where the item is from, such as a number starting with sm, im or td) must all be filled in, or it won't be saved. If there is nothing to enter, type N/A.\n" +
                    "\n" +
                    "HOW DO I GO BACK?\n" +
                    "Press Undo last update in Settings. Everything from that update is restored together.",

                ["Help.Limits.Title"] = "Limits",
                ["Help.Limits.Text"] =
                    "- Only projects from MikuMikuDance (MMD) are supported. Similar software, such as MikuMikuMoving (MMM) and nanoem, isn't supported at the moment.\n" +
                    "- Projects from MMD 8 or earlier aren't supported. Save them again in MMD 9 first.\n" +
                    "- Effect files (.emm) must be saved by a current MikuMikuEffect.\n" +
                    "- Only locations in the project and effect file are updated, not those inside a model or effect (such as textures).\n" +
                    "- A location can have up to 255 plain letters, or about 127 Japanese or Chinese characters.\n" +
                    "- A location can't have characters MMD can't read, such as Korean on a PC set up for Japanese.\n" +
                    "- Effects can't load from a location with ; or # in it.\n" +
                    "- Network locations (starting with \\\\) aren't opened, because Windows may send your sign-in details there. Give the network folder a drive letter first.\n" +
                    "- The software can't test a project in MMD for you. Keep the backup until you've opened it there.\n" +
                    "- Warnings MMD showed before may still appear after the fix.",

                ["Help.Report.Title"] = "Report a problem",
                ["Help.Report.Text"] =
                    "Found a problem, or have a suggestion? Tell us with the report form. It takes about 2 minutes, with no sign-in, and your report is not public.\n" +
                    "\n" +
                    "HELP US FIND THE CAUSE FASTER (OPTIONAL)\n" +
                    "- Copy version info: paste it under \"Versions\" in the form.\n" +
                    "- Copy log: paste it under \"Log\". It includes the names and locations of your projects.\n" +
                    "\n" +
                    "YOUR PRIVACY\n" +
                    "Your Windows user name is replaced with *** in what you copy. The software sends nothing by itself, so you can check the text and remove anything before you send the form.",

                ["Help.About.Title"] = "About",
                ["Help.About.Text"] =
                    "{0}\nVersion {1}\nAuthor: {2}\nGitHub: {3}\nX (Twitter): {4}\n" +
                    "\n" +
                    "Fixes the file locations in MMD projects after you move your assets: models, accessories, effects, sounds, videos and pictures.\n" +
                    "\n" +
                    "MikuMikuDance is by Yu Higuchi (樋口優). MikuMikuEffect is by 舞力介入P. This software is not affiliated with either.\n" +
                    "\n" +
                    "Code, architecture, visual design, documents and translations were generated by AI tools, and directed, reviewed, tested and released by {2}.",

                // ---- Problems: one sentence, and what to do --------------
                ["Problem.OldFormat"] = "This project was saved by an older MMD and can't be read.",
                ["Problem.OldFormat.Do"] = "Save it again in MMD 9, then add it here.",
                ["Problem.OldEffectFile"] = "This effect file was saved by an older MikuMikuEffect and can't be read.",
                ["Problem.OldEffectFile.Do"] = "Save the project again in MMD with a current MikuMikuEffect, then add it here.",
                ["Problem.NotAProject"] = "This isn't an MMD project or effect file.",
                ["Problem.NotAProject.Do"] = "Add a .pmm or .emm file.",
                ["Problem.Unreadable"] = "This file is damaged or of an unknown kind. It will not be changed.",
                ["Problem.Unreadable.Do"] = "Save it again in MMD. If MMD opens it without trouble, please report it.",
                ["Problem.FileMissing"] = "This project file has been moved or deleted.",
                ["Problem.FileMissing.Do"] = "Remove it from the list, then add it from where it is now.",

                ["Problem.NewFileMissing"] = "The file you chose isn't there anymore.",
                ["Problem.NewFileMissing.Do"] = "Locate it again.",
                ["Problem.PathTooLong"] = "This location is too long for MMD.",
                ["Problem.PathTooLong.Do"] = "Use shorter folder names or fewer levels, then press Locate and choose it again.",
                ["Problem.UnsupportedCharacters"] = "This location has characters MMD can't read on this PC, such as \"{0}\".",
                ["Problem.UnsupportedCharacters.Do"] = "Rename the folder or file, then press Locate and choose it again.",
                ["Problem.CommentCharacters"] = "Effects can't load from a location with ; or # in it.",
                ["Problem.CommentCharacters.Do"] = "Rename the folder or file.",

                ["Problem.NetworkPlace"] = "Not opened: this is on a network location.",
                ["Problem.NetworkPlace.Do"] = "Give the network folder a drive letter first (Map network drive in File Explorer), then choose it from that drive.",

                ["Problem.FileInUse"] = "Not changed: other software is using this file.",
                ["Problem.FileInUse.Do"] = "Close MMD, then press Try again.",
                ["Problem.NotAllowed"] = "Not changed: Windows didn't allow this file to be saved.",
                ["Problem.NotAllowed.Do"] = "Check that the file isn't read-only and that you can save files in this folder.",
                ["Problem.DiskFull"] = "Not changed: there isn't enough free space.",
                ["Problem.DiskFull.Do"] = "Free some space, then press Try again.",
                ["Problem.BackupFailed"] = "Not changed: a backup couldn't be made.",
                ["Problem.BackupFailed.Do"] = "Check the free space, and that you can save files in this folder.",
                ["Problem.ChangedOutside"] = "Not overwritten: this project has changed since you loaded it.",
                ["Problem.ChangedOutside.Do"] = "Press Reload, then try again.",
                ["Problem.SaveCheckFailed"] = "Something went wrong while saving. The original was restored.",
                ["Problem.SaveCheckFailed.Do"] = "Press Try again. If it keeps happening, use Copy details and report it.",
                ["Problem.InternalCheck"] = "Nothing was saved: a check found a problem.",
                ["Problem.InternalCheck.Do"] = "Press Reload and try again. If it keeps happening, use Copy details and report it.",
                ["Problem.SaveFailed"] = "Not changed: the file couldn't be saved.",
                ["Problem.SaveFailed.Do"] = "Check that the drive is connected, then press Try again.",
                ["Problem.PutBackFailed"] = "Something went wrong while saving. The original couldn't be restored. Backup: {0}",
                ["Problem.PutBackFailed.Do"] = "Copy it over the project yourself, keeping the project's name.",
                ["Problem.NotChecked"] = "This file couldn't be checked after saving, so it was left as it is. Backup: {0}",
                ["Problem.NotChecked.Do"] = "Try opening it. If it won't open, copy the backup over it, keeping the same name.",
                ["Problem.NotPutBackOnServer"] = "Not restored: this is on a network location. Backup: {0}",
                ["Problem.NotPutBackOnServer.Do"] = "Copy the backup over this file yourself.",
                ["Problem.BackupMissing"] = "Not changed: the backup can't be found.",
                ["Problem.BackupMissing.Do"] = "If you moved the backup folder, move it back and try again.",

                ["Problem.MmdRunning"] = "MMD is running. Saving this project there would overwrite your fixes.",
                ["Problem.MmdRunning.Do"] = "Close MMD first.",
                ["Problem.UnknownModelInEffects"] = "The effect file mentions a model this project doesn't have. Its effects may not work.",
                ["Problem.UnknownModelInEffects.Do"] = "Assign the effect again in MMD.",
                ["Problem.StillMissing"] = "Saved. {0} {0|file|files} still missing.",
                ["Problem.StillMissing.Do"] = "Locate them here, or in MMD when it asks.",

                ["Problem.Unexpected"] = "Something went wrong. The software must close. Your projects were not changed. Your work is saved for next time.",
                ["Problem.Unexpected.Do"] = "Start the software again.",
            };
        }
    }
}
