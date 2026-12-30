# MMD Path Updater user guide

English | [繁體中文](USER-GUIDE.zh-TW.md) | [日本語](USER-GUIDE.ja.md)

Moved your models or effects, and now MMD can't find them? MMD Path Updater fixes the locations in your projects, so you don't have to point MMD at every file again.

## Contents

- [What it does](#what-it-does)
- [Before you start](#before-you-start)
- [Quick start](#quick-start)
- [The main screen](#the-main-screen)
- [Folder rules](#folder-rules)
- [Searching your asset folders](#searching-your-asset-folders)
- [Preview and apply](#preview-and-apply)
- [Backups and undo](#backups-and-undo)
- [MMD Credit Manager](#mmd-credit-manager)
- [Settings](#settings)
- [Help in the software](#help-in-the-software)
- [Troubleshooting](#troubleshooting)
- [Limits](#limits)
- [Questions and answers](#questions-and-answers)

---

## What it does

An MMD project saves the full location of every file it uses. Move a file, and MMD still looks in the old place:

| | The project says | In MMD |
|---|---|---|
| Before the move | `C:\Old\Effects\AL\AL.x` | Works |
| After the move | `C:\Old\Effects\AL\AL.x` | File not found |
| After the fix | `E:\MMD\Effects\AL\AL.x` | Works |

MMD Path Updater lists the missing files and helps you update their locations. Only the project (`.pmm`) and its effect file (`.emm`) are changed, never your models, accessories or effects. If you use MMD Credit Manager, its files can be updated too.

---

## Before you start

- **What you need:** Windows 10 or 11. Nothing to install: double-click `MmdPathUpdater.exe`. Windows 7 and 8.1 need .NET Framework 4.8 first.
- **Close MMD first.** Saving the project there later would overwrite your fixes.
- **Keep the backup** until you've checked that the project opens fine in MMD. Every update makes one for you.

---

## Quick start

**First time? It's best to set up two basics on the Settings tab first:**

- **Where MMD is installed:** usually found for you. If the list is empty, press **Find automatically** or **Add...**.
- **My asset folders:** press **Add...** and choose where you keep your assets (models, accessories, effects, sounds, videos, pictures). From then on, MMD Path Updater looks there for missing files.

**Then fix your project:**

1. On the **Fix paths** tab, press **Add files...** and choose your project (`.pmm`). Its effect file (`.emm`) is added too.
2. If any files are still missing, or were fixed automatically with the wrong location, select one in the lower list, press **Locate...**, and choose where it is now. Or press **Search my asset folders** to look for missing ones by name.
3. Files that moved with it are fixed automatically.
4. Press **Apply fixes**, then open the project in MMD. That's it!

> **Tip:** Many projects? Hold Ctrl or Shift to pick several files or folders at once, or drag them onto the window.

---

## The main screen

![The main window of MMD Path Updater, with its parts numbered](images/main-window.png)

1. **Add projects:**
   - **Add files...** and **Add folder...:** add the projects you choose, or every project in a folder.
   - **Remove:** take projects off the list. To remove several, select them with Ctrl or Shift, or press Ctrl+A for all.
   - **Reload:** read changed projects again, and add new ones from the folders you added. If files are missing, your asset folders are searched again. Projects you removed stay off the list, and MMBackup copies are skipped.
2. **Your projects:** how many files each one uses, how many are missing, and its progress.
3. **Show and find:** choose "All" to see more than the missing files, or type a name to find one.
4. **Files in your projects:** each file's status, old location and new location. A file is listed once, and one fix updates it everywhere. Files that need fixing are at the top.
5. **Fix a file:**
   - **Locate...:** choose where the file is now.
   - **Search my asset folders:** look for missing files by name in the folders you set up.
   - **Search another folder...:** look in a folder you choose.
   - **Clear fix:** undo the fix for the selected file.
6. **MMD Credit Manager files:** select what to update together with your projects. Only shown if you have MMD Credit Manager. See [MMD Credit Manager](#mmd-credit-manager).
7. **Progress:** how many files are fixed or still missing.
8. **Preview and apply:** check the changes, then save them.
9. **Log:** what the software has done.

> **Tip:** Hover over a button or column to see what it does.

### What the marks mean

| Mark | Meaning |
|---|---|
| ✕ **Missing** | Not where the project looks. Needs a new location. |
| ✓ **Fixed** | New location set. Press Apply fixes to save it. |
| ✓ **Fixed (rule)** | Fixed automatically by a folder rule. |
| ✓ **Fixed (search)** | Found by name in your asset folders. |
| ? **Choose one** | Several files have this name. Double-click to pick one. |
| ! **Problem** | The new location can't be used. Hover over the row to see why, and how to fix it. |
| ? **Can't tell** | Set where MMD is installed in Settings. Files on network locations aren't opened. See [Can I use a network folder?](#can-i-use-a-network-folder) |
| – **Switched off** | A sound, video or picture turned off in the project. Nothing to do. |
| ✓ **OK** | The file is in the right place. Nothing to do. |

### Keyboard shortcuts

| Key | What it does |
|---|---|
| Enter or double-click | Locate |
| Delete | Clear fix, or Remove in the project list |
| F5 | Reload |

---

## Folder rules

When you move a folder, everything in it moves too. Locate one file, and the software can work out where the others went. That is a folder rule. Rules are usually made for you. You can also add your own on the **Folder rules** tab.

### An example

Say you moved your `Effects` folder from `C:\Old` to `E:\MMD`, and located `ikClut.x`:

| | The part that differs | The part that matches |
|---|---|---|
| Old location | `C:\Old` | `\Effects\ikClut\ikClut.x` |
| New location | `E:\MMD` | `\Effects\ikClut\ikClut.x` |

The rule is **`C:\Old` → `E:\MMD`**. It is tried on the other missing files:

| Old location | New location by the rule | Result |
|---|---|---|
| `C:\Old\Effects\SvSSAO\SvSSAO.x` | `E:\MMD\Effects\SvSSAO\SvSSAO.x` | The file is there: fixed |
| `C:\Old\Models\Miku\miku.pmx` | `E:\MMD\Models\Miku\miku.pmx` | Not there: left alone |

Only missing files are fixed, and only if the new file is really there.

### Managing rules

![The Folder rules tab, with its parts numbered](images/folder-rules.png)

1. **On:** uncheck to pause a rule.
2. **Old folder** and **New folder:** where the files were, and where they are now.
3. **Remember:** rules are kept for next time. Uncheck to use a rule only this time.
4. **Add rule...**, **Edit...**, **Delete:** manage rules yourself. Files already fixed stay fixed.
5. **Try all rules again:** check again after moving more files.

For more examples, see **Help → Folder rules, with examples** in the software.

---

## Searching your asset folders

Don't want to locate files one by one? In **Settings**, add the folders where you keep your assets under **My asset folders**. From then on, whenever you add a project, MMD Path Updater looks there for its missing files by name. To search again, press **Search my asset folders**.

A large collection can take a while, and you can cancel at any time.

### What if several files have the same name?

The software picks the one with the best matching folders. If it can't tell, you'll see **Choose one**; double-click to pick the right file.

---

## Preview and apply

1. Press **Preview...** to see every location that will change. Nothing is saved yet.
2. Press **Apply fixes**. A short summary appears first.
3. When you see "Updated and checked. Safe to open in MMD.", you're done. Projects that need attention are listed first.

Each project is backed up first and checked afterward. If anything looks wrong, the original is restored.

---

## Backups and undo

**To go back,** press **Undo last update...** in **Settings**. If you've saved a project in MMD since the update, you'll be asked first, and that newer version is kept in the backup folder.

**To find your backups,** press **Open backup folder** in Settings. One is made before every update, in the `_MmdPathUpdater_backup` folder next to your project, sorted by date and time.

**To free up space,** check that your projects open fine in MMD, add them to the list, then press **Clean up backups...** in **Settings**. Backups are never deleted automatically.

- **Older backups:** keeps the newest one for each project.
- **All except the last update:** keeps only what **Undo last update...** needs.

Deleted backups go to the Recycle Bin, except on network drives and USB sticks, where they're gone for good. Only backups of the files in your lists are deleted, plus those of the MMD Credit Manager database if you've set it up.

---

## MMD Credit Manager

[MMD Credit Manager](https://seiga.nicovideo.jp/seiga/im10632365), by もも, knows each item by its folder. Once the folder moves, it no longer finds the details you entered, such as the author and source. MMD Path Updater can update its files together with your projects. Only the locations change. Everything else stays the same.

This part shows by itself if you have MMD Credit Manager. Not there? Choose its folder in **Settings**, or drop a `.mcmp` file onto the window.

![The MMD Credit Manager part of the Fix paths tab, with its parts numbered](images/credit-files.png)

1. **Update the database:** covers all the items you've saved. Set the MMD Credit Manager folder first. When it's checked, you see how many entries will change.
2. **Update .mcmp files:** the projects you saved in MMD Credit Manager. On by default; uncheck it to leave them alone.
3. **The list:** how many folders will be updated in each file, and how many can't be found.
4. **Add files...**, **Add folder...**, **Remove:** `.mcmp` files beside your projects are listed automatically. Add others here, wherever they are; drag and drop works too.

Folders that can't be found are listed with the missing files, marked **Folder**. Your asset folders are searched for them too, and **Locate...**, the search buttons and **Clear fix** work the same way. No project is needed.

Select what you need, close MMD Credit Manager, then press **Apply fixes** as usual. Your choices are remembered.

### Keep or remove old entries?

Choose in **Settings**. Both add an entry for the new folder. Its other details stay the same:

- **Keep old entries:** old entries stay.
- **Remove old entries:** replaced entries are removed. Entries whose folder can't be found always stay.

### Projects fixed, but not MMD Credit Manager?

If the boxes weren't checked when you applied your fixes, its files still have the old locations. You can update them later:

- Database: press **Update database now...** in **Settings**.
- `.mcmp` files: select **Update .mcmp files**, add them, then press **Apply fixes**.

The backups of your projects tell the software where the files went. Keep them until you're done.

### A folder can't be found?

Its entry stays as it is. Nothing is lost. To update it, choose it in the list of missing files and press **Locate...**.

Many folders not found in the database? Check the MikuMikuDance folder set in MMD Credit Manager. It should be the one with `MikuMikuDance.exe`.

### A new item isn't in the database?

This software only updates items that are already there. To add one, save it in MMD Credit Manager. Folder, name, type, author and ID (where the item is from, such as a number starting with sm, im or td) must all be filled in, or it won't be saved. If there is nothing to enter, type N/A.

### Changed your mind?

**Undo last update...** restores the projects, the database and the `.mcmp` files together.

---

## Settings

![The Settings tab, with its parts numbered](images/settings.png)

1. **Language:** English, Traditional Chinese or Japanese.
2. **Where MMD is installed:** needed for files kept in MMD's own folder. Usually found automatically.
3. **My asset folders:** where you keep models, accessories, effects, sounds, videos and pictures. Missing files are looked for here.
4. **Backups:**
   - **Undo last update...:** restores the projects from before the last update.
   - **Open backup folder:** opens the backups of your projects. If they are in several folders, choose one from the menu.
   - **Clean up backups...:** deletes backups you no longer need. See [Backups and undo](#backups-and-undo).
5. **MMD Credit Manager:**
   - **Choose folder...:** where MMD Credit Manager is.
   - **Update database now...:** shows what has moved, then updates the database without applying fixes.
   - **How to update the database:** **Keep old entries** or **Remove old entries**. See [MMD Credit Manager](#mmd-credit-manager).
6. **Restore, sound and new versions:** pick up where you left off after an unexpected close, play a sound when a search or update finishes, and check for a new version when the software starts (off at first).
7. **Ask me before:** turns questions back on after "Don't ask again".
8. **Text MMD can read on this PC:** leave this on Automatic unless you start MMD with a tool such as Locale Emulator.

Changes are saved right away.

---

## Help in the software

![The Help tab, with its parts numbered](images/help.png)

1. **Topics:** pick what you want to know about.
2. **The answer:** steps, examples, and what each message means. **Report a problem** has a link to the report form.

---

## Troubleshooting

Each message tells you whether your file was changed, and what to do.

| Message | What to do |
|---|---|
| This project was saved by an older MMD and can't be read. | Save it again in MMD 9, then add it here. |
| This file is damaged or of an unknown kind. | Save it again in MMD. |
| Not changed: other software is using this file. | Close MMD, then press Try again. |
| Not changed: Windows didn't allow this file to be saved. | Check that the file isn't read-only and that you can save files in this folder. |
| This location is too long for MMD. | Use shorter folder names or fewer levels, then press Locate and choose it again. |
| This location has characters MMD can't read on this PC. | Rename the folder or file, then press Locate and choose it again. |
| Not overwritten: this project has changed since you loaded it. | Press Reload, then try again. |
| Something went wrong while saving. The original was restored. | Press Try again. |

For the full list, see **Help → Messages and what to do** in the software.

### Windows says "Windows protected your PC"

This can appear the first time, because the software has no digital signature. If you downloaded it from the [project page](https://github.com/Noir1105/MmdPathUpdater), press **More info**, then **Run anyway**.

### The software closed unexpectedly. What now?

Start it again.

- **Before you applied:** your projects haven't changed, and the software offers to restore your work.
- **During an update:** don't worry, every file has a backup. Choose **Finish updating**, **Restore the originals** or **Decide later**.

If your files are on an external drive, connect it before you start. If you forgot, connect it and press **Reload**.

### How do I report a problem?

Fill in the [report form](https://docs.google.com/forms/d/e/1FAIpQLScwcBpN-e92fh8-AaAwT_3qrxjZmqna8MCzoIvkFiKW04sKyw/viewform). It takes about 2 minutes, with no sign-in, and your report is not public. Suggestions are welcome too.

To help us find the cause faster, open **Help → Report a problem** in the software:

- **Copy version info**, and paste it under "Versions" in the form.
- **Copy log**, and paste it under "Log".

> **Note:** Your Windows user name is replaced with `***`, but the log still shows the names and locations of your projects. Take a look before you send it.

If the software doesn't start, the log is in `log.txt`: press Windows + R, type `%AppData%\MmdPathUpdater` and press Enter. Your user name is not replaced in this file.

---

## Limits

- Only projects from MikuMikuDance (MMD) are supported. Similar software, such as MikuMikuMoving (MMM) and nanoem, isn't supported at the moment.
- Projects from MMD 8 or earlier aren't supported. Save them again in MMD 9 first.
- Effect files (`.emm`) must be saved by a current MikuMikuEffect.
- Only locations in the project and effect file are updated, not those inside a model or effect (such as textures).
- A location can have up to 255 plain letters, or about 127 Japanese or Chinese characters.
- A location can't have characters MMD can't read, such as Korean on a PC set up for Japanese.
- Effects can't load from a location with `;` or `#` in it.
- Network locations (starting with `\\`) aren't opened. See [Can I use a network folder?](#can-i-use-a-network-folder)
- The software can't test a project in MMD for you.
- Warnings MMD showed before may still appear after the fix.

---

## Questions and answers

### Will it touch my models and effects?

No. It only checks whether they are there.

### Do I have to fix every file before I apply?

No. Apply what you have so far, and MMD will ask about the rest.

### I changed the project in MMD. Do I need to add it again?

No. The software reads the latest version when you come back to it, and keeps the fixes that still apply.

### How do I update to a new version?

1. Close MMD Path Updater.
2. Download the [latest version](https://github.com/Noir1105/MmdPathUpdater/releases/latest) and extract it.
3. Replace the old files with the new ones.

Your rules and settings are kept.

To see whether there is a new version, open **Help → About** and press **Check for updates**.

### Can I use it on a PC without MMD?

Yes. It only needs to know where MMD is for files kept in MMD's own folder.

### Can I open two windows at once?

No. Starting it again brings the open window to the front.

### Does it fix the copies made by MMBackup?

Only if you want it to. When a project has automatic backups made by the MMBackup plugin, the software asks whether to fix them too. To change your mind later, add the project again, or add its `Backup_...` folder.

Each copy you fix is backed up first, so many copies need a lot of disk space.

### Can I use a network folder?

Yes, through a drive letter such as `Z:`. In File Explorer, right-click **This PC**, choose **Map network drive**, then pick the folder from that drive.

Locations starting with `\\` aren't opened. A project from someone else can name any server, and Windows may send your sign-in details there.

- **MMD Credit Manager uses an MMD folder starting with `\\`?** In **Settings**, under **Where MMD is installed**, add the same folder from its drive letter.
- **Undoing an update of projects on `\\`?** **Undo last update...** can't restore them, but shows where the backup is. Copy it over the project yourself.

### Does it need the internet?

No, except to check for a new version. It only does that when you press **Check for updates**, or at each start if you turn that on in **Settings**. It asks GitHub for the newest version number, nothing else.

Your files and personal details are never sent anywhere.

### How do I remove it completely?

1. Close MMD Path Updater.
2. Double-click `Uninstall.cmd`, next to `MmdPathUpdater.exe`.
3. Check the list, then press **Y**.

This removes the software, its guides and its settings. Your projects, assets and backups stay. You can't use "Undo last update" afterward, so do that first if you need it.

**No `Uninstall.cmd`?** Delete these two by hand:

- `MmdPathUpdater.exe`
- Its settings folder: press Windows + R, type `%AppData%`, press Enter, and delete the `MmdPathUpdater` folder.

---

MMD Path Updater is made by Noirノワール. GitHub: [Noir1105](https://github.com/Noir1105). X (Twitter): [@noir__1105](https://x.com/noir__1105).

MikuMikuDance is by 樋口優 (Yu Higuchi). MikuMikuEffect is by 舞力介入P. This is an unofficial tool, not affiliated with either.

Please read the [terms of use](TERMS.md). Code, architecture, visual design, documents and translations were generated by AI tools, and directed, reviewed, tested and released by Noirノワール.
