# What's new

Each version of MMD Path Updater is listed here, newest first, with what changed for the people who use it.

## 1.0.0 — 2026-12-30

The first public version.

**Fixing projects**

- Add one project (`.pmm`, with its `.emm`), several at once, or whole folders of projects. Drag and drop works too.
- Every file the projects use is listed once, with a mark showing whether MMD will find it.
- **Locate** a missing file, and the files that moved with it are fixed for you (folder rules). Rules are kept for next time.
- **Search my asset folders** finds missing files by name. When several files share a name and it isn't clear which one is meant, you choose.
- **Preview** every change before anything is saved.
- **Reload** finds projects that are new or have changed in the folders you added.
- Automatic backups made by the MMBackup plugin are found, and you are asked whether to fix them too.

**MMD Credit Manager**

- Its database and `.mcmp` files can be updated together with your projects, so that authors and IDs are not lost. Only the locations change. This part only shows if you have MMD Credit Manager.

**Safety**

- A backup is made before any file is changed, and every file is checked before and after saving. If anything is not as expected, the original is restored automatically.
- **Undo last update** restores the originals, and **Clean up backups** deletes the backups you no longer need.
- If the software or the PC stops in the middle, the next start offers to finish the update or restore the originals, or gives you back your unfinished work.
- Models, accessories and effects are only looked at, never changed.
- Network locations (`\\server\...`) in a project are never opened, because Windows could send your sign-in details there. Your own network folders work through a drive letter.

**Good to know**

- In English, Traditional Chinese and Japanese. The language can be changed without a restart.
- Help is built in, and the user guide has a numbered picture of every tab.
- The software can check for a new version when it starts. This is off until you turn it on in Settings.
- `Uninstall.cmd` removes the software and its settings. Projects, assets and backups stay.

**Supported**

- Projects saved by MMD 9.00 to 9.32, and effect files written by current MikuMikuEffect.
- Windows 10 and 11 without installing anything; Windows 7 SP1 and 8.1 with .NET Framework 4.8.

**Known limits**

- Locations stored inside models and effects (such as textures) are not updated.
- Similar software, such as MikuMikuMoving (MMM) and nanoem, isn't supported at the moment.
- The software can't test a project in MMD for you. Keep the backup until you've opened the project there.
