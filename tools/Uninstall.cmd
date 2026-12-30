@echo off
rem ---------------------------------------------------------------------------
rem  Removes MMD Path Updater from this PC. Double-click it to start.
rem
rem  It is shipped beside MmdPathUpdater.exe and removes, after asking:
rem    1. MmdPathUpdater.exe and the documents that came with it
rem    2. the program's own folder, "MmdPathUpdater" under %%APPDATA%%
rem  It never touches projects, assets or "_MmdPathUpdater_backup" folders.
rem
rem    program running? --yes--> say so, stop
rem    update left unfinished? --yes--> say so, stop (its notes are needed)
rem    show what will be removed --> [Y/N] --N--> stop
rem    remove the program --> remove its own folder --> remove this script
rem
rem  Files are removed by name, and a folder only when it is empty, so anything
rem  else kept in the same place stays.
rem
rem  This file must keep CR LF line endings. With LF alone, Windows starts reading
rem  in the middle of lines and runs pieces of them. make-release.sh checks this.
rem ---------------------------------------------------------------------------
setlocal EnableExtensions DisableDelayedExpansion
set "SYS=%SystemRoot%\System32"
set "HERE=%~dp0"
set "EXE=%HERE%MmdPathUpdater.exe"
set "DATA="
if defined APPDATA set "DATA=%APPDATA%\MmdPathUpdater"

rem  The documents have ordinary names (CHANGELOG.md), so they are removed only
rem  from a folder that is clearly the program's own.
set "OWNFOLDER="
for %%F in ("%HERE%.") do set "FOLDER=%%~nxF"
if /i "%FOLDER:~0,14%"=="MmdPathUpdater" set "OWNFOLDER=1"

call :pick_language
"%SYS%\chcp.com" 65001 >nul
title MMD Path Updater

echo.
call :say "Remove MMD Path Updater" "移除 MMD Path Updater" "MMD Path Updater の削除"
echo.

call :is_running
if not errorlevel 1 goto running
if defined DATA if exist "%DATA%\update-in-progress.json" goto unfinished

set "FOUND="
if exist "%EXE%" set "FOUND=1"
if defined DATA if exist "%DATA%\" set "FOUND=1"
if not defined FOUND goto nothing

call :say "This will be removed:" "將移除：" "次の項目を削除します："
echo.
if exist "%EXE%" call :say "  Software and its guides" "  軟體與說明文件" "  ソフトと説明書"
if exist "%EXE%" echo     "%EXE%"
if defined DATA if exist "%DATA%\" call :say "  Settings, folder rules and log" "  設定、資料夾規則與紀錄" "  設定、移動ルール、ログ"
if defined DATA if exist "%DATA%\" echo     "%DATA%"
echo.
call :say "Your projects, assets and backups (_MmdPathUpdater_backup) are kept." "專案檔、素材和備份（_MmdPathUpdater_backup）都會保留。" "プロジェクト、素材、バックアップ（_MmdPathUpdater_backup）は残ります。"
echo.
call :say "Remove it? Press Y for yes, N for no." "確定移除？按 Y 移除，按 N 取消。" "削除しますか？ 削除する場合は Y、やめる場合は N を押してください。"
"%SYS%\choice.exe" /c YN
if not errorlevel 1 goto cancelled
if errorlevel 2 goto cancelled
echo.

rem  It may have been started while the question was open.
call :is_running
if not errorlevel 1 goto running

if exist "%EXE%" del /q "%EXE%" >nul 2>nul
if exist "%EXE%" goto exe_failed
if defined DATA if exist "%DATA%\" rd /s /q "%DATA%" 2>nul
if defined DATA if exist "%DATA%\" goto data_failed

if not defined OWNFOLDER goto removed
for %%F in (USER-GUIDE.md USER-GUIDE.zh-TW.md USER-GUIDE.ja.md TERMS.md TERMS.zh-TW.md TERMS.ja.md CHANGELOG.md THIRD-PARTY-NOTICES.md LICENSE) do if exist "%HERE%%%F" del /q "%HERE%%%F" 2>nul
for %%F in (main-window.png main-window.zh-TW.png main-window.ja.png credit-files.png credit-files.zh-TW.png credit-files.ja.png folder-rules.png folder-rules.zh-TW.png folder-rules.ja.png settings.png settings.zh-TW.png settings.ja.png help.png help.zh-TW.png help.ja.png) do if exist "%HERE%images\%%F" del /q "%HERE%images\%%F" 2>nul
if exist "%HERE%images\" rd "%HERE%images" 2>nul

:removed
call :say "Done. MMD Path Updater has been removed." "已移除 MMD Path Updater。" "MMD Path Updater を削除しました。"
echo.
pause
rem  Last step: this script removes itself, then its folder if nothing is left in
rem  it. It must stay on one line, because the file is gone after "del". "cd" comes
rem  after "(goto)": that ends the script, and Windows then goes back to the folder
rem  it was started in. A folder that is in use cannot be removed.
(goto) 2>nul & cd /d "%SystemRoot%" & del /q "%~f0" & if "%OWNFOLDER%"=="1" rd "%HERE%." 2>nul

:running
call :say "MMD Path Updater is still open. Close it, then run this again." "MMD Path Updater 執行中，請先關閉再重試。" "MMD Path Updater が起動しています。閉じてから、もう一度実行してください。"
goto stopped

:unfinished
call :say "The last update of your projects didn't finish." "上次更新尚未完成。" "前回の更新が完了していません。"
call :say "Start MMD Path Updater, finish the update or restore the originals, then run this again." "請先開啟 MMD Path Updater，選擇「繼續更新」或「還原所有檔案」，再執行移除。" "MMD Path Updater を起動し、「更新を続ける」か「すべて元に戻す」を選んでから、もう一度実行してください。"
goto stopped

:nothing
call :say "MMD Path Updater was not found, so there is nothing to remove." "找不到 MMD Path Updater，沒有需要移除的項目。" "MMD Path Updater が見つかりません。削除するものはありません。"
goto stopped

:cancelled
echo.
call :say "Canceled. Nothing was removed." "已取消，未移除任何項目。" "キャンセルしました。何も削除していません。"
goto stopped

:exe_failed
call :say "The software could not be removed, so everything was left as it was." "無法移除軟體，所有項目均未變更。" "ソフトを削除できなかったため、すべてそのまま残しました。"
call :say "Check that it is closed and not marked Read-only, then run this again." "請確認軟體已關閉，且檔案未設為「唯讀」，再重試。" "ソフトが閉じていることと、読み取り専用でないことを確認して、もう一度実行してください。"
goto stopped

:data_failed
call :say "The software was removed, but part of this folder could not be:" "軟體已移除，但以下資料夾無法完全移除：" "ソフトは削除しましたが、次のフォルダの一部を削除できませんでした："
echo     "%DATA%"
call :say "Close anything that has it open, then run this again." "請關閉使用中的檔案或資料夾，再重試。" "このフォルダを使用しているものを閉じてから、もう一度実行してください。"
goto stopped

:stopped
echo.
pause
exit /b 1

rem ---- helpers --------------------------------------------------------------

rem  say "English" "Chinese" "Japanese": prints the one in the user's language. No "if (...)"
rem  here: a bracket in the text would end it early.
:say
goto say_%TONGUE%
:say_en
echo(%~1
exit /b 0
:say_zh
echo(%~2
exit /b 0
:say_ja
echo(%~3
exit /b 0

rem  Success (0) when the program is open.
:is_running
"%SYS%\tasklist.exe" /nh /fi "imagename eq MmdPathUpdater.exe" 2>nul | "%SYS%\find.exe" /i "MmdPathUpdater.exe" >nul
exit /b %errorlevel%

rem  The language chosen in the program; otherwise the language of Windows.
:pick_language
set "TONGUE=en"
if not defined DATA goto windows_language
if not exist "%DATA%\settings.json" goto windows_language
"%SYS%\findstr.exe" /r /c:"Language. *: *.zh" "%DATA%\settings.json" >nul 2>nul && set "TONGUE=zh"
"%SYS%\findstr.exe" /r /c:"Language. *: *.ja" "%DATA%\settings.json" >nul 2>nul && set "TONGUE=ja"
if not "%TONGUE%"=="en" exit /b 0
"%SYS%\findstr.exe" /r /c:"Language. *: *.en" "%DATA%\settings.json" >nul 2>nul && exit /b 0
:windows_language
"%SYS%\reg.exe" query "HKCU\Control Panel\Desktop" /v PreferredUILanguages >nul 2>nul || goto windows_region
"%SYS%\reg.exe" query "HKCU\Control Panel\Desktop" /v PreferredUILanguages 2>nul | "%SYS%\findstr.exe" /r /i /c:"REG_MULTI_SZ *zh" >nul && set "TONGUE=zh"
"%SYS%\reg.exe" query "HKCU\Control Panel\Desktop" /v PreferredUILanguages 2>nul | "%SYS%\findstr.exe" /r /i /c:"REG_MULTI_SZ *ja" >nul && set "TONGUE=ja"
exit /b 0
:windows_region
"%SYS%\reg.exe" query "HKCU\Control Panel\International" /v LocaleName 2>nul | "%SYS%\findstr.exe" /r /i /c:"REG_SZ *zh" >nul && set "TONGUE=zh"
"%SYS%\reg.exe" query "HKCU\Control Panel\International" /v LocaleName 2>nul | "%SYS%\findstr.exe" /r /i /c:"REG_SZ *ja" >nul && set "TONGUE=ja"
exit /b 0
