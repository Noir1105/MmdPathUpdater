# MMD Path Updater — developer guide

This guide is for people who want to build, test or change the program. It assumes you can read C# and use a command line. If you only want to *use* the program, read the [user guide](USER-GUIDE.md) instead.

It covers how to get going, where things are, and the rules to keep. How each part works, often with a flow, is in the comment at the top of its source file.

**Contents:** [What you need](#what-you-need) · [Build and test](#build-and-test) · [Layout](#layout) · [How the pieces fit](#how-the-pieces-fit) · [Rules to keep](#rules-to-keep) · [Common changes](#common-changes) · [Trying it by hand](#trying-it-by-hand) · [Releasing](#releasing)

---

## What you need

| | |
|---|---|
| Windows | 10 or 11. The program is WinForms on .NET Framework 4.8, so it builds and runs on Windows only. |
| [.NET SDK](https://dotnet.microsoft.com/download) | Any current version (the program is developed with 11.0). Visual Studio is not required. |
| .NET Framework 4.8 Developer Pack | Gives the SDK the 4.8 reference assemblies. Needed only if the build says they are missing. |
| A POSIX shell | Git Bash is what the commands below are written for. |
| Internet, once | The first build downloads the test packages (xUnit) from nuget.org. The program itself uses no packages. |

MMD is not needed. No test touches MMD or the PC's settings. Real projects are only read, and only if you put them in `samples/` (see below).

---

## Build and test

```bash
dotnet build MmdPathUpdater.sln -c Release
dotnet test  MmdPathUpdater.sln -c Release
```

The program is built to `src/MmdPathUpdater.App/bin/Release/net48/MmdPathUpdater.exe`. It is a single file; nothing else is needed beside it.

There are two test projects:

| Project | What it checks | How |
|---|---|---|
| `tests/MmdPathUpdater.Tests` | The logic, without any window | On an in-memory pretend disk (`FakeFileOps`) and a pretend PC (`FakeEnvironment`). A few tests use a throw-away folder in the Windows temporary folder. |
| `tests/MmdPathUpdater.UiTests` | The real windows | Every window is created for real, shown off the screen without taking the keyboard, and used the way a person would use it. Dialogs that need an answer are answered by `FakePrompts`. |

Useful variations:

```bash
# one test class, or one test
dotnet test tests/MmdPathUpdater.Tests -c Release --filter "FullyQualifiedName~SafeWriterTests"

# a picture of every window and dialog, to look at the layout (the main ones in every language)
MMDPATHUPDATER_SHOTS=/c/Temp/shots dotnet test tests/MmdPathUpdater.UiTests -c Release
```

**The pictures in the user guides** come from the real main window with a pretend project in it, so they never show anyone's own files. When the window or its words change, take them again and look at them before committing:

```bash
MMDPATHUPDATER_SHOTS=/c/Temp/shots dotnet test tests/MmdPathUpdater.UiTests -c Release --filter "FullyQualifiedName~GuidePictureTests"
cp /c/Temp/shots/{main-window,credit-files,folder-rules,settings,help}{,.zh-TW,.ja}.png docs/images/
```

**The icon** is drawn by `AppIcon`. The exe file needs it as a file as well, `src/MmdPathUpdater.App/app.ico`. After changing the drawing, run the same command and copy `app.ico` from the pictures folder over it.

The numbers on the picture are set in `GuidePictureTests` and explained, in the same order, under "The main screen", "MMD Credit Manager", "Folder rules", "Settings" and "Help in the software" in each guide. A picture with a new name also has to be added to the list in `tools/Uninstall.cmd`.

`DialogGalleryTests` opens every dialog in every state, in each language, and fails when something is cut off or does not fit on a small screen. With `MMDPATHUPDATER_SHOTS` set it also makes a page of pictures per language, `dialogs/<language>/index.html`. Add new dialogs and new states there.

`--no-build` runs whatever was built last. After changing code, build first, or leave the flag out.

**Real sample files.** `samples/` is ignored by git. If you put a real `.pmm` and its `.emm` there, `SampleFilesTests` reads them (and only reads them) as an extra check. `CreditProjectTests` does the same with a real `.mcmp`. Without them those tests pass without doing anything. Never commit a real project: it contains its author's folder names.

**Tests on GitHub.** `.github/workflows/tests.yml` builds the program and runs every test on a clean Windows PC of GitHub's, after each push to `main` and for each pull request. A push that changes only the guides, the READMEs or the changelog is skipped. The results are on the **Actions** tab of the repository. When something fails, the run keeps the details for 7 days, under **Artifacts**. That PC is Windows Server and has no `samples/`, so it replaces neither a try on Windows 10 or 11 nor the check with real files.

---

## Layout

```text
Directory.Build.props        the version number, written once for every project
MmdPathUpdater.sln
src/MmdPathUpdater.Core/     the logic (class library; what the tests reference)
  Formats/                   reading .pmm, .emm and the files of MMD Credit Manager, and preparing changed bytes
  Paths/                     folder rules, search by name, the relocation session, preview
  IO/                        disk access, safe saving, notes for recovery, settings, Workspace
  Text/                      every word the program shows (English, Traditional Chinese, Japanese), messages, log
src/MmdPathUpdater.App/      the windows (WinForms). Compiles the Core sources into itself,
                             so the result is ONE exe.
tests/MmdPathUpdater.Tests/      logic tests, and Mocks/ (builders for pretend projects and disks)
tests/MmdPathUpdater.UiTests/    window tests
.github/workflows/tests.yml  runs every test on GitHub after a push
docs/                        this guide, the user guide and the terms of use in each language
docs/images/                 the pictures in the user guides (taken by GuidePictureTests)
tools/make-release.sh        builds, tests and packs a release
tools/Uninstall.cmd          shipped beside the exe; removes the program and its settings
```

---

## How the pieces fit

```text
 windows (App)  --->  Workspace  --->  RelocationSession  --->  ProjectFile (PmmFile, EmmFile)
   draw rows,          one call per       rows, rules,              read, and prepare changed bytes
   send choices        user action        search                         |
        |                   |                                            v
        |                   '------->  SafeWriter  -------------->  IFileOps  --->  the disk
        v                              backup, check, swap,          (the doorway to files)
     IPrompts                          notes for recovery
   (the only doorway
    to dialogs)
```

- **Screens hold no logic.** A screen asks `Workspace` to do something, then draws what the session looks like. That is why the whole journey can be tested without a window (`WorkspaceTests`, `EndToEndTests`).
- **Logic never shows anything.** It returns plain data or a `Problem`; `Strings` turns a `Problem` into a sentence and a "what to do".
- **Two doorways are replaceable in tests:** `IFileOps` (disk access) and `IPrompts` (every dialog, file picker, the clipboard, Explorer, the browser). A third, `IEnvironmentSource`, stands for the PC (running programs, registry). Only two classes use the disk without `IFileOps`: `LogFile` (the program's own log) and `EnvironmentProbe` (the header of MMD's exe). A test allows exactly those.
- **Long work runs in the background** through `Shell.Run`, one piece at a time, with progress and Cancel.

---

## Rules to keep

**Safety of the user's files**

1. A project file is never edited in place: the new version is written beside it and swapped in whole.
2. No swap without a backup that was checked to be identical to the original.
3. Everything is checked in memory before saving, and on disk afterwards; a failed check puts the original back.
4. The program writes only to: the projects being fixed, MMD Credit Manager's `.mcmp` files and `DataBase.xml` as far as the user has them updated, the backup folder beside each of these, and its own data folder. Asset folders are only looked at. Backups are deleted only when the user asks (`BackupCleanup`), into the Recycle Bin where the drive has one, and never one that Undo or an interrupted update needs.
5. Bytes that were not meant to change are never rewritten. `.pmm` and `.emm` are patched at byte level, because their text encoding is not recorded in the file.

**Words**

- Every word a person reads comes from the text tables: `Strings.En.cs`, `Strings.ZhTw.cs` and `Strings.Ja.cs`. No text in the screens.
- A sentence that stays on the screen is kept as its key and values, not as finished text, so that it follows when the language is changed: `Shell.Say(key, ...)` for the status line, `ActivityLog.Tell(key, ...)` for the log. A screen words everything else again in `ApplyTexts`.
- No technical terms in anything a person reads (a test enforces a list of banned words). Every problem says whether the file was changed and what to do next.
- A count is worded by the table itself: `{0|file|files}` picks the first word when value 0 is exactly one.
- The tests fail when a language is missing a key, has an empty text, or has different blanks to fill in.
- Help and the user guides are friendly but short: say what the reader wants to know first, reassure where something could worry them, and stop there. Names of buttons, columns and settings, and quoted messages, are exactly as the program shows them.
- Chinese is polite, concise application text, not casual speech: 「刪除後無法復原」, not 「刪了就救不回來」. Leave out connecting words (因為, 但, 還有, 並, 會) where the sentence stands without them: 「已儲存，2 個檔案找不到。」 Leave out 你 where the sentence works without it: 「會先詢問再還原」.
- English is friendly, plain and short; a rewrite that makes a line longer is not an improvement. Japanese is polite です・ます, not casual.
- Where two styles meet in one language, use the more formal, polite one.
- In Chinese, when one button does two things, separate them with ； or join them with 和, not with a comma: 「讀取有變動的專案檔；加入資料夾中新增的專案檔。」
- Every language is written, not translated sentence by sentence. For Traditional Chinese, follow the wording of software made in Taiwan. The fixed words (專案檔, 素材, 路徑, 搬移, 還原...) are listed at the top of `Strings.ZhTw.cs`; use the same ones in the guide and the README. For Japanese, follow Japanese freeware and MMD itself; its fixed words (素材, 場所, 移動ルール, 修正...) are at the top of `Strings.Ja.cs`.
- In the guides, the contents are a list with one line per section, and each question is a heading of its own.

**Screens**

- Sizes are written for a display at 100% and passed through `Ui.Px(...)`. Forms use `AutoScaleMode.None`. Never use a bare pixel number.
- Every button that does something on a tab has an icon *and* text. In dialogs, plain answers (Cancel, Close, Yes, No and the like) have text only. A tooltip only where there is more to say than the screen already says. One that repeats a label is left out. A location in a list gets a tooltip only when it is cut short.
- A status is never shown by colour alone: it has its own shape and its name beside it.
- New dialogs go through `IPrompts`, so that tests can answer them.

**Tests**

- No test may touch the real PC: no real MMD folder search (`EnvironmentProbe` with `WindowsEnvironment`), no network, no real clipboard, no Explorer or browser, no drive other than the temporary folder. Use the fakes.
- Invented locations in tests and documents are fictional (`C:\MMD\...`, `E:\MMD\...`).
- Window tests press buttons with `Windows.Press`, which fails if the button is hidden or greyed, exactly where a person would be stuck.

**Source files**

- Line endings are LF (`.gitattributes`); only the `.sln` and `.cmd` files are CRLF.
- The App project treats warnings as errors.
- The version number exists in one place: `Directory.Build.props`.

**Commit messages**

- Say what changed and why.
- Name AI tools in a `Generated-by:` or `Assisted-by:` trailer, not `Co-authored-by:`.

**Privacy**

- Nothing from the developer's own PC goes into the repository: no real project files, no local folder names, no account names. `samples/` stays ignored.
- The program sends nothing anywhere. The only network use is the update check. It asks one address for the newest version number, when its button is pressed, or at the start if the user has turned that on (it is off by default).

---

## Common changes

**Add a language** (Japanese, `Strings.Ja.cs`, is the example to follow)

1. Copy `Text/Strings.En.cs` to `Text/Strings.<Language>.cs` and write the values. Keep the keys and the `{0}` blanks.
2. In `Strings.cs`: add it to `Languages` and to `Tables`, give it its own name in `NameOf`, and decide in `Resolve` which Windows languages should pick it under "Follow Windows". The Settings tab then lists it by itself.
3. Run the tests: they tell you about every missing key, empty text and mismatched blank.
4. Look at the pictures (`MMDPATHUPDATER_SHOTS`) for text that no longer fits, and at the Help drawings, which need a font in which the columns still line up (`HelpTab.DrawingFont`).
5. Add the language to the tests that name them (`StringsTests`, and the `InlineData` lines in the window tests), and take its picture for the guide (`GuidePictureTests`).
6. Write the user guide and the README in it, link them from the others, and add the new files to `tools/make-release.sh` and `tools/Uninstall.cmd`, whose own messages also come in every language.

**Add a message for a new kind of failure**

1. Add a code to `ProblemCode` in `Problem.cs`.
2. Add `Problem.<Code>` and `Problem.<Code>.Do` to every language table.
3. Return the `Problem` from the logic; the screens show it without further work.
4. It appears in **Help → Messages and what to do** by itself.

**Add a setting**

1. Add the property to `Settings` (with a default that works), and a `Set...` method to `Workspace` that saves at once.
2. Add the control to `SettingsTab`, its label and tooltip to the language tables.
3. Test it in `WorkspaceScreensTests` (logic) and `ScreensTests` (window).

**Support another file format or MMD version**

Read `PmmFile.cs` and `EmmFile.cs` first. A reader must (a) refuse anything it does not fully understand, so that it is never changed, and (b) prove by reading to the exact end of the file that it understood all of it.

---

## Trying it by hand

Start the program with its settings in another folder, so that your real settings are left alone:

```bash
MMDPATHUPDATER_DATA=/c/Temp/mpu-data src/MmdPathUpdater.App/bin/Release/net48/MmdPathUpdater.exe
```

The first start with an empty data folder looks for MMD on the PC (running programs, what Windows remembers about `.pmm` files). To avoid that, put a `settings.json` there first; an empty `{}` is enough. MMD Credit Manager is still looked for at each start while its folder is not set (only in what Windows remembers of programs that were run), and MMD when a project needs its folder.

To get projects to try it on without touching real ones, let a test build them: `EndToEndTests` shows how (`PmmBuilder`, `EmmBuilder`, `FakeAssetTree`).

The program keeps a log in its data folder (`log.txt`), with the technical detail that the screens leave out.

---

## Releasing

1. Set the new number in `Directory.Build.props` (MAJOR.MINOR.PATCH).
2. Add an entry to `CHANGELOG.md`, written for users: what is new, what was fixed.
3. Commit. The program records the commit it is built from, so this comes before packing.
4. Run `tools/make-release.sh`. It builds, runs every test, and collects the exe with the user documents in `dist/MmdPathUpdater-<version>/` and a `.zip` beside it. `dist/` is ignored by git.
5. Tag the commit `v<version>`.
6. Make a release on GitHub from that tag, with the `.zip`, the changelog entry and the checksums the script printed. Its tag must be `v<version>`: the update check reads the number from it. From then on, the program tells users of older versions about it.

**The license** is MIT with the Commons Clause: say "source available", not "open source". Include `LICENSE` in every copy.
