using System;
using System.Collections.Generic;

namespace MmdPathUpdater.Text
{
    /// <summary>
    /// 繁體中文。用詞原則與英文版相同：不用技術術語、不顯示錯誤代碼，
    /// 一定說明使用者的檔案有沒有被修改，以及接下來該怎麼做。
    ///
    /// 這不是英文版的逐句翻譯：請先想「台灣的軟體會怎麼說」，再下筆。
    /// 簡潔明瞭，省略多餘的連接詞（因為、但、還有、並、會）：寫「已儲存，2 個檔案找不到。」
    /// 一個按鈕有兩種功能時，用分號隔開或用「和」連接，不用逗號：「讀取有變動的專案檔；加入資料夾中新增的專案檔。」
    /// 固定用詞：專案檔（.pmm）、特效設定檔（.emm）、素材、路徑、搬移、還原、資料夾規則、軟體（不寫「程式」）。
    /// 按鈕用「按」，項目用「選取」，核取方塊用「勾選」。盡量不寫稱呼，需要時才用「你」。
    /// </summary>
    public static partial class Strings
    {
        private static Dictionary<string, string> ZhTw()
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                // ---- 共用 --------------------------------------------------------------
                ["Common.OK"] = "確定",
                ["Common.Cancel"] = "取消",
                ["Common.Close"] = "關閉",
                ["Common.Yes"] = "是",
                ["Common.No"] = "否",
                ["Common.Browse"] = "瀏覽…",
                ["Common.Add"] = "新增…",
                ["Common.Remove"] = "移除",
                ["Common.WhatToDo"] = "解決方法：{0}",
                ["Common.CopyDetails"] = "複製詳細資訊",
                ["Common.DetailsCopied"] = "已複製，可直接貼到問題回報。",
                ["Common.More"] = "…還有 {0} 個",
                ["Common.OpenYourself"] = "無法開啟，請自行前往：\n\n{0}",

                ["Tab.Fix"] = "修復路徑",
                ["Tab.Rules"] = "資料夾規則",
                ["Tab.Settings"] = "設定",
                ["Tab.Help"] = "說明",

                // ---- 「修復路徑」分頁 --------------------------------------------------
                ["Fix.Projects"] = "1. 專案檔",
                ["Fix.AddFiles"] = "加入檔案…",
                ["Fix.AddFolder"] = "加入資料夾…",
                ["Fix.Remove"] = "移除",
                ["Fix.Reload"] = "重新載入",
                ["Fix.Reopen"] = "開啟上次的專案",
                ["Fix.Col.File"] = "檔案",
                ["Fix.Col.Type"] = "類型",
                ["Fix.Col.Used"] = "使用檔案數",
                ["Fix.Col.Missing"] = "找不到",
                ["Fix.Col.Status"] = "狀態",
                ["Fix.DropTip"] = "提示：可將檔案或資料夾拖曳到這裡。",
                ["Fix.Files"] = "2. 專案使用的檔案",
                ["Fix.Show"] = "顯示：",
                ["Fix.Show.Missing"] = "僅找不到的檔案",
                ["Fix.Show.All"] = "全部",
                ["Fix.Find"] = "搜尋：",
                ["Fix.Col.RowStatus"] = "狀態",
                ["Fix.Col.Kind"] = "種類",
                ["Fix.Col.Old"] = "原路徑",
                ["Fix.Col.New"] = "新路徑",
                ["Fix.Col.UsedCount"] = "使用次數",
                ["Fix.Locate"] = "指定新路徑…",
                ["Fix.SearchMine"] = "搜尋素材資料夾",
                ["Fix.SearchOther"] = "搜尋其他資料夾…",
                ["Fix.Clear"] = "取消修正",
                ["Fix.Credits"] = "3. MMD Credit Manager 檔案",
                ["Fix.Credits.Database"] = "更新資料庫",
                ["Fix.Credits.Database.Count"] = "（{0} 筆）",
                ["Fix.Credits.Projects"] = "更新 .mcmp 檔",
                ["Fix.Credits.Empty"] = "專案檔旁的 .mcmp 檔會自動加入，也可自行加入其他檔案。",
                ["Fix.Credits.Off"] = "已停用，不會更新 .mcmp 檔。",
                ["Fix.Preview"] = "預覽…",
                ["Fix.Apply"] = "套用變更",
                ["Fix.Log"] = "紀錄",
                ["Fix.Summary"] = "檔案 {0}   |   找不到 {1}   |   已修正 {2}   |   未修正 {3}",
                ["Fix.Summary.Empty"] = "請先加入專案檔。",
                ["Fix.Candidates"] = "（找到 {0} 個同名檔案）",
                ["Fix.Candidates.Folder"] = "（找到 {0} 個同名資料夾）",
                ["Fix.Reopened"] = "已開啟上次的 {0} 個專案檔，恢復 {1} 項修正。",
                ["Fix.Reopened.Waiting"] = "{0} 項修正待恢復：找不到新路徑的檔案。若存放在外接硬碟，請接上後按「重新載入」。",
                ["Fix.NoMatch"] = "沒有符合的檔案。",
                ["Menu.CopyOld"] = "複製原路徑",
                ["Menu.CopyNew"] = "複製新路徑",

                ["Project.Ok"] = "所有檔案正常",
                ["Project.Missing"] = "找不到 {0} 個檔案",
                ["Project.Partly"] = "已修正 {0} 個，{1} 個找不到",
                ["Project.Ready"] = "已全部修正，請按「套用變更」。",
                ["Project.CannotRead"] = "無法讀取",
                ["Project.CannotRead.Old"] = "無法讀取（舊版 MMD 的專案檔）",

                // ---- 名稱 --------------------------------------------------------------
                ["ProjectType.Pmm"] = "PMM",
                ["ProjectType.Emm"] = "EMM",

                ["PathKind.Model"] = "模型",
                ["PathKind.Accessory"] = "配件",
                ["PathKind.Effect"] = "特效",
                ["PathKind.Sound"] = "音訊",
                ["PathKind.Video"] = "影片",
                ["PathKind.Picture"] = "圖片",
                ["PathKind.Folder"] = "資料夾",

                ["RowStatus.Ok"] = "正常",
                ["RowStatus.Missing"] = "找不到",
                ["RowStatus.Fixed"] = "已修正",
                ["RowStatus.NeedsChoice"] = "請選擇",
                ["RowStatus.Unknown"] = "無法確認",
                ["RowStatus.Problem"] = "無法套用",
                ["RowStatus.Ignored"] = "未啟用",

                ["FixedBy.None"] = "已修正",
                ["FixedBy.You"] = "已修正",
                ["FixedBy.Rule"] = "已修正（規則）",
                ["FixedBy.Search"] = "已修正（搜尋）",

                ["RuleSource.You"] = "手動指定",
                ["RuleSource.Search"] = "搜尋結果",
                ["RuleSource.Typed"] = "自行新增",
                ["RuleSource.Remembered"] = "先前保留",

                ["FileState.Updated"] = "已更新",
                ["FileState.Original"] = "尚未更新",
                ["FileState.Unexpected"] = "更新後有變動",

                ["ApplyOutcome.Updated"] = "更新完成，檢查無誤，可用 MMD 開啟。",
                ["ApplyOutcome.NotChanged"] = "未變更。",
                ["ApplyOutcome.PutBack"] = "已還原原檔。",
                ["ApplyOutcome.NeedsHelp"] = "需要手動處理。",

                ["Row.Unknown.Tip"] = "尚未設定 MMD 安裝位置，請到「設定」指定。",
                ["Row.OnServer.Tip"] = "位於網路位置，軟體不會開啟。若本機有相同的檔案，可指定新路徑或搜尋。",

                // ---- 選擇檔案與資料夾 --------------------------------------------------
                ["Dialog.AddFiles"] = "選擇 MMD 專案檔（按住 Ctrl 或 Shift 可多選）",
                ["Dialog.AddFiles.Filter"] = "MMD 專案檔 (*.pmm;*.emm)|*.pmm;*.emm|所有檔案 (*.*)|*.*",
                ["Dialog.AddFolder"] = "選擇存放 MMD 專案檔的資料夾（按住 Ctrl 或 Shift 可多選）",
                ["Dialog.Locate"] = "選擇 {0} 目前的位置",
                ["Dialog.Locate.Filter"] = "相同類型的檔案 (*{0})|*{0}|所有檔案 (*.*)|*.*",
                ["Dialog.SearchFolder"] = "選擇要搜尋的資料夾",
                ["Dialog.RememberFolder"] = "以後也自動搜尋這個資料夾？\n\n{0}\n\n選「是」即加入素材資料夾。",
                ["Dialog.AutoBackups"] = "找到 {0} 個 MMBackup 自動備份。\n\n一併修正？",
                ["Dialog.NoProjects"] = "這裡沒有 MMD 專案檔（.pmm 或 .emm）。",
                ["Dialog.AddCredits"] = "選擇 .mcmp 檔（按住 Ctrl 或 Shift 可多選）",
                ["Dialog.AddCredits.Filter"] = "MMD Credit Manager 專案檔 (*.mcmp)|*.mcmp|所有檔案 (*.*)|*.*",
                ["Dialog.AddCreditFolder"] = "選擇存放 .mcmp 檔的資料夾（按住 Ctrl 或 Shift 可多選）",
                ["Dialog.NoCredits"] = "這裡沒有 .mcmp 檔。",
                ["Dialog.NetworkPlaces"] = "不支援網路位置，已略過：\n\n{0}\n\n如需使用，請先在檔案總管選「連線網路磁碟機」，指定磁碟機代號。",

                // ---- 處理中 ------------------------------------------------------------
                ["Progress.Cleanup"] = "正在刪除備份…",
                ["Progress.Loading"] = "正在讀取專案檔…",
                ["Progress.Checking"] = "正在檢查檔案…",
                ["Progress.Searching"] = "搜尋中…已檢查 {0} 個檔案",
                ["Progress.Saving"] = "正在儲存 {0}…",
                ["Progress.Done"] = "完成。",

                ["Search.Found"] = "找到 {0} 個檔案，{1} 個找不到。",
                ["Search.Nothing"] = "這個資料夾沒有要找的檔案。",
                ["Search.NothingMissing"] = "所有檔案正常，無需搜尋。",
                ["Search.NoFolders"] = "尚未設定素材資料夾。\n\n請到「設定」新增，或使用「搜尋其他資料夾…」。",

                // ---- 活動紀錄 ----------------------------------------------------------
                ["Log.Title"] = "活動紀錄",
                ["Log.Copy"] = "複製",
                ["Log.Clear"] = "清除",
                ["Log.Started"] = "{0} {1} 已啟動。",
                ["Log.Loaded"] = "已讀取 {0}：共 {1} 個檔案，{2} 個找不到。",
                ["Log.CannotRead"] = "無法讀取 {0}。",
                ["Log.ReloadedAll"] = "已重新載入，沒有變動。",
                ["Log.ReloadedNew"] = "已重新載入，新增 {0} 個檔案，{1} 個有變動。",
                ["Log.Removed"] = "已從清單移除 {0}。",
                ["Log.Reloaded"] = "{0} 有變動，已重新讀取。",
                ["Log.NetworkPlace"] = "已略過網路位置：{0}",
                ["Log.Located"] = "已指定 {0} 的新路徑。",
                ["Log.RuleLearned"] = "已自動建立規則：{0} → {1}",
                ["Log.RuleAdded"] = "已新增規則：{0} → {1}",
                ["Log.RuleChanged"] = "已修改規則：{0} → {1}",
                ["Log.RuleDeleted"] = "已刪除規則：{0} → {1}",
                ["Log.FixedMore"] = "已依資料夾規則修正其他 {0} 個檔案。",
                ["Log.SearchStart"] = "正在搜尋 {0}",
                ["Log.SearchDone"] = "搜尋完成：檢查 {0} 個檔案，找到 {1} 個，{2} 個找不到。",
                ["Log.SearchCancelled"] = "已取消搜尋。",
                ["Log.BackupMade"] = "已將 {0} 備份到 {1}",
                ["Log.Saved"] = "已儲存 {0}，變更 {1} 個路徑，檢查無誤。",
                ["Log.Undone"] = "已還原 {0}。",
                ["Log.MmdFound"] = "找到 MMD：{0}",
                ["Log.CreditsFound"] = "找到 MMD Credit Manager：{0}",
                ["Log.CreditsSaved"] = "已更新 MMD Credit Manager 資料庫，新增 {0} 筆，刪除 {1} 筆。",
                ["Log.CreditsAdded"] = "已讀取 {0}，共 {1} 個素材。",
                ["Log.SettingsNotSaved"] = "無法儲存設定，關閉軟體後將失效。",

                // ---- 預覽 --------------------------------------------------------------
                ["Preview.Title"] = "預覽變更",
                ["Preview.Intro"] = "僅供預覽，不會變更檔案。",
                ["Preview.Empty"] = "沒有可套用的變更，請先修正檔案。",
                ["Preview.Project"] = "{0}   -   {1} 個路徑",
                ["Preview.Show"] = "顯示：",
                ["Preview.PerFile"] = "依檔案",
                ["Preview.PerPlace"] = "列出每個使用處",
                ["Preview.Col.Where"] = "使用處",
                ["Preview.Col.Old"] = "原路徑",
                ["Preview.Col.New"] = "新路徑",
                ["Preview.Col.Places"] = "數量",
                ["Preview.Copy"] = "複製清單",
                ["Preview.Copied"] = "已複製。",
                ["Preview.Total"] = "{1} 個檔案，共變更 {0} 個路徑。",

                // ---- 套用 --------------------------------------------------------------
                ["Apply.Title"] = "套用變更",
                ["Apply.Intro"] = "將更新以下 {0} 個檔案：",
                ["Apply.Line"] = "{0}   -   變更 {1} 個路徑",
                ["Apply.Backup"] = "備份位置：",
                ["Apply.Go"] = "套用",
                ["Apply.DontAsk.Tip"] = "可在「設定」重新開啟。MMD 執行中，或 MMD Credit Manager 執行中且需更新其檔案時，一律顯示。",
                ["Result.Title"] = "更新結果",
                ["Result.NothingSaved"] = "準備更新時發生問題，檔案均未變更。",
                ["Result.TryAgain"] = "再試一次",
                ["Result.Undo"] = "復原這次更新",
                ["Result.Group.Attention"] = "需要處理（{0}）",
                ["Result.Group.Fine"] = "沒有問題（{0}）",
                ["Result.Col.File"] = "檔案",
                ["Result.Col.What"] = "結果",

                // ---- MMD Credit Manager 資料庫 ------------------------------------------
                ["Credits.Intro"] = "MMD Credit Manager 資料庫中有 {0} 個素材已搬移。\n要一併更新路徑嗎？其他資料不變。",
                ["Credits.Add"] = "保留舊資料",
                ["Credits.Add.Note"] = "新增 {0} 筆，舊資料不變。",
                ["Credits.Tidy"] = "刪除舊資料",
                ["Credits.Tidy.Note"] = "新增 {0} 筆，刪除 {1} 筆舊資料。",
                ["Credits.NotFound"] = "另有 {0} 筆資料找不到資料夾，將保持不變。",
                ["Credits.NotChecked"] = "{0} 個資料夾位於網路位置，將保持不變。",
                ["Credits.Backup"] = "更新前會自動備份，可在「設定」復原。",
                ["Credits.Running"] = "MMD Credit Manager 執行中，請先關閉，以免蓋掉更新結果。",
                ["Credits.Go"] = "更新",
                ["Credits.Later"] = "暫不更新",
                ["Credits.Nothing"] = "資料庫無需更新。",
                ["Credits.NoList"] = "這個資料夾沒有 DataBase.xml。\n\n請選擇 MMD Credit Manager 所在的資料夾。首次儲存素材資料後，才會有這個檔案。",
                ["Credits.CannotRead"] = "無法讀取檔案，未變更。請關閉 MMD Credit Manager 後再試一次。",
                ["Credits.Busy"] = "檔案使用中或剛有變動，未變更。",
                ["Credits.Busy.Do"] = "請關閉 MMD Credit Manager，再按「再試一次」。",
                ["Credits.Status.Ok"] = "無需更新",
                ["Credits.Status.Update"] = "將更新 {0} 個資料夾",
                ["Credits.Status.Both"] = "將更新 {0} 個，{1} 個找不到",
                ["Credits.Status.NotFound"] = "找不到 {0} 個資料夾",
                ["Credits.Status.Gone"] = "找不到檔案",
                ["Credits.Status.NotFound.Tip"] = "找不到以下資料夾：\n\n{0}\n\n如需更新，請在上方清單指定新路徑。",
                ["Result.Credits.Project"] = "已更新 {0} 個資料夾。",
                ["Result.Credits.Database"] = "已更新，新增 {0} 筆，刪除 {1} 筆。",
                ["Result.Credits.Lost"] = "{0} 個資料夾未更新，找不到新路徑。",
                ["Result.Credits.Lost.Do"] = "如果位於外接硬碟或網路磁碟，請連接後按「再試一次」。",

                // ---- 執行前的確認 ------------------------------------------------------
                ["Confirm.DontAsk"] = "不再詢問",
                ["Confirm.RemoveProject.Title"] = "從清單移除選取的專案檔？",
                ["Confirm.RemoveProject.Text"] = "未套用的修正會一併清除，\n專案檔不受影響。",
                ["Confirm.RemoveProject.Many"] = "已選取 {0} 個專案檔。",
                ["Confirm.RemoveProject.Go"] = "移除",
                ["Confirm.DeleteRule.Title"] = "刪除這條規則？",
                ["Confirm.DeleteRule.Text"] = "已修正的檔案不受影響。",
                ["Confirm.DeleteRule.Go"] = "刪除",
                ["Confirm.Undo.Title"] = "復原上次更新？",
                ["Confirm.Undo.Text"] = "以下檔案將還原到 {0} 更新前的狀態：\n\n{1}",
                ["Confirm.Undo.Go"] = "復原",

                ["Question.Apply"] = "套用變更（顯示摘要）",
                ["Question.Undo"] = "復原上次更新",
                ["Question.RemoveProject"] = "從清單移除專案檔",
                ["Question.DeleteRule"] = "刪除資料夾規則",

                // ---- 同名檔案有好幾個 --------------------------------------------------
                ["Choose.Title"] = "選擇正確的檔案",
                ["Choose.Title.Folder"] = "選擇正確的資料夾",
                ["Choose.Used"] = "專案原本使用：",
                ["Choose.Several"] = "有多個同名檔案，請選擇：",
                ["Choose.Several.Folder"] = "有多個同名資料夾，請選擇：",
                ["Choose.Closest"] = "最相符",
                ["Choose.Use"] = "使用這個檔案",
                ["Choose.Use.Folder"] = "使用這個資料夾",
                ["Choose.Skip"] = "略過",

                // ---- 中斷之後 ----------------------------------------------------------
                ["Recovery.Title"] = "歡迎回來",
                ["Recovery.Intro"] = "上次更新時軟體意外關閉。\n別擔心，所有檔案都有備份。",
                ["Recovery.OnServer"] = "位於網路位置，未檢查",
                ["Recovery.Finish"] = "繼續更新",
                ["Recovery.PutBack"] = "還原所有檔案",
                ["Recovery.Later"] = "稍後再說",
                ["Recovery.Overwrite"] = "以下檔案更新後有變動：\n\n{0}\n\n仍要還原？目前的版本會保留在備份資料夾。",
                ["Recovery.MmdRunning"] = "{0}\n\n仍要更新？",
                ["Session.Restore"] = "軟體上次未正常關閉。\n\n恢復上次的進度？",
                ["Crash.WhileUpdating"] = "更新時發生問題，軟體即將關閉。別擔心，所有檔案都有備份，下次啟動時可選擇繼續更新或還原。",
                ["Crash.Noted"] = "詳細紀錄：\n{0}",

                // ---- 「資料夾規則」分頁 ------------------------------------------------
                ["Rules.Intro"] = "記錄資料夾搬移前後的位置，自動修正同一批檔案。\n指定新路徑時自動建立，也可自行新增。範例請見「說明」。",
                ["Rules.Col.On"] = "啟用",
                ["Rules.Col.Old"] = "原資料夾",
                ["Rules.Col.New"] = "新資料夾",
                ["Rules.Col.From"] = "來源",
                ["Rules.Col.Fixed"] = "已修正",
                ["Rules.Col.Remember"] = "保留",
                ["Rules.Add"] = "新增規則…",
                ["Rules.Edit"] = "編輯…",
                ["Rules.Delete"] = "刪除",
                ["Rules.TryAll"] = "重新套用規則",
                ["Rules.OneFile"] = "（單一檔案）",
                ["Rules.Empty"] = "目前沒有規則，指定新路徑後會自動建立。",
                ["Rules.Tried"] = "已修正其他 {0} 個檔案。",
                ["Rules.Tried.None"] = "沒有其他符合規則的檔案。",
                ["RuleEdit.Add"] = "新增資料夾規則",
                ["RuleEdit.Edit"] = "編輯資料夾規則",
                ["RuleEdit.Old"] = "原資料夾：",
                ["RuleEdit.New"] = "新資料夾：",
                ["RuleEdit.PickNew"] = "選擇新資料夾",
                ["RuleEdit.Invalid"] = "請指定兩個不同的資料夾。",
                ["RuleEdit.Duplicate"] = "已有相同規則。",
                ["RuleEdit.Example"] = "例如：   C:\\Old\\Effects   →   E:\\MMD\\Effects",
                ["RuleEdit.OldTip"] = "搬移前的資料夾路徑。可從下拉選單選擇「找不到的檔案」原本所在的資料夾。",
                ["RuleEdit.NewTip"] = "搬移後的資料夾路徑。新路徑有檔案時才會套用。",

                // ---- 「設定」分頁 ------------------------------------------------------
                ["Settings.Language"] = "語言",
                ["Settings.Language.Auto"] = "跟隨 Windows（{0}）",
                ["Settings.Mmd"] = "MMD 安裝位置",
                ["Settings.Mmd.Find"] = "自動尋找",
                ["Settings.Mmd.Found"] = "找到：{0}",
                ["Settings.Mmd.NothingNew"] = "未找到其他安裝位置。",
                ["Settings.Mmd.NotFound"] = "找不到 MMD。\n\n請按「新增…」，選擇 MikuMikuDance.exe 所在的資料夾。",
                ["Settings.Mmd.Pick"] = "選擇 MikuMikuDance.exe 所在的資料夾",
                ["Settings.Mmd.NotThere"] = "這個資料夾沒有 MikuMikuDance.exe。",
                ["Settings.Assets"] = "素材資料夾",
                ["Settings.Assets.Note"] = "（自動搜尋找不到的檔案）",
                ["Settings.Assets.Pick"] = "選擇存放素材的資料夾（模型、配件、特效、音訊、影片、圖片）",
                ["Settings.Backups"] = "備份",
                ["Settings.Backups.Note"] = "存放在專案檔旁的「{0}」資料夾",
                ["Settings.Backups.None"] = "目前沒有備份，首次套用變更時自動建立。",
                ["Settings.Backups.NoProjects"] = "請先在「修復路徑」分頁加入專案檔。",
                ["Settings.Undo"] = "復原上次更新…",
                ["Settings.Undo.Nothing"] = "沒有可復原的更新。",
                ["Settings.Undo.Done"] = "已還原到更新前的狀態。",
                ["Settings.Cleanup"] = "清理備份…",
                ["Cleanup.Title"] = "清理備份",
                ["Cleanup.Intro"] = "要刪除哪些備份？請先用 MMD 確認專案沒問題。",
                ["Cleanup.Older"] = "較舊的備份",
                ["Cleanup.Older.Note"] = "刪除 {0} 個檔案（{1}），保留每個專案檔最新的備份。",
                ["Cleanup.All"] = "上次更新以外的所有備份",
                ["Cleanup.All.Note"] = "刪除 {0} 個檔案（{1}），仍可復原上次更新。",
                ["Cleanup.None"] = "沒有較舊的備份。",
                ["Cleanup.Bin"] = "刪除的備份會移到資源回收筒。網路磁碟和 USB 隨身碟沒有資源回收筒，刪除後無法復原。",
                ["Cleanup.Go"] = "刪除",
                ["Cleanup.Nothing"] = "沒有可清理的備份，只剩復原上次更新所需的備份。",
                ["Cleanup.NotesUnreadable"] = "未刪除任何備份。上次更新的紀錄無法讀取，無法判斷復原需要哪些備份。請稍後再試，或等下次更新後再清理。",
                ["Cleanup.NoProjects"] = "請先到「修復路徑」加入專案檔，才能尋找同一資料夾中的備份。",
                ["Log.Cleanup"] = "已刪除 {0} 個舊備份（{1}）。",
                ["Log.Cleanup.Failed"] = "{0} 個備份無法刪除，可能正由其他軟體使用。",
                ["Settings.OpenBackups"] = "開啟備份資料夾",
                ["Settings.Credits"] = "MMD Credit Manager",
                ["Settings.Credits.None"] = "（未設定）",
                ["Settings.Credits.Choose"] = "選擇資料夾…",
                ["Settings.Credits.Update"] = "立即更新資料庫…",
                ["Settings.Credits.Mode"] = "資料庫更新方式：",
                ["Settings.Credits.Note"] = "「{0}」僅刪除已被取代的資料",
                ["Settings.Credits.Pick"] = "選擇 MMD Credit Manager 所在的資料夾",
                ["Settings.Restore"] = "意外關閉後，詢問是否恢復進度",
                ["Settings.Sound"] = "搜尋或更新完成時播放音效",
                ["Settings.CheckUpdates"] = "啟動時檢查新版本",
                ["Settings.Questions"] = "執行前先詢問：",
                ["Settings.Advanced"] = "進階",
                ["Settings.CodePage"] = "MMD 使用的文字語系",
                ["Settings.CodePage.Auto"] = "自動（{0}）",
                ["Settings.CodePage.Reload"] = "變更後會重新讀取專案檔，檔名顯示可能改變。",
                ["CodePage.932"] = "日文",
                ["CodePage.936"] = "簡體中文",
                ["CodePage.950"] = "繁體中文",
                ["CodePage.949"] = "韓文",
                ["CodePage.1252"] = "西歐語系",
                ["CodePage.Other"] = "字碼頁 {0}",

                // ---- 回報問題 ----------------------------------------------------------
                ["Report.OpenForm"] = "開啟回報表單",
                ["Report.CopyVersions"] = "複製版本資訊",
                ["Report.CopyLog"] = "複製紀錄",
                ["Report.VersionsCopied"] = "已複製版本資訊，請貼到表單的「使用版本」。",
                ["Report.LogCopied"] = "已複製紀錄，請貼到表單的「活動紀錄」。",
                ["Report.NotCopied"] = "無法複製，請再試一次。",
                ["Tip.Report.OpenForm"] = "以瀏覽器開啟。",
                ["Tip.Report.CopyVersions"] = "本軟體、MMD、MikuMikuEffect 和 Windows 的版本。",
                ["Tip.Report.CopyLog"] = "軟體啟動後的活動紀錄。",

                // ---- 關於 --------------------------------------------------------------
                ["About.Version"] = "版本 {0}",
                ["About.Author"] = "作者：{0}",
                ["About.Licence"] = "授權：{0}",
                ["About.ProjectPage"] = "專案網頁",
                ["About.CheckUpdates"] = "檢查更新",
                ["About.UpToDate"] = "已是最新版本。",
                ["About.NewVersion"] = "有新版本 {0}，前往下載？",
                ["About.NewVersion.Note"] = "有新版本 {0}，可到「說明」的「關於」下載。",
                ["About.CheckFailed"] = "無法檢查更新，請確認網路連線。",
                ["About.Credits"] = "感謝以下作者公開研究成果，讓本軟體得以支援 MMD 檔案格式。本軟體未使用其程式碼。",

                // ---- 提示文字 ----------------------------------------------------------
                ["Tip.Projects.Type"] = "PMM 是 MMD 的專案檔，EMM 是同名的特效設定檔。",
                ["Tip.Files.Status"] = "找不到：檔案不在原路徑。已修正：已指定新路徑。請選擇：有多個同名檔案。無法套用：新路徑無法使用。",
                ["Tip.Files.Kind"] = "模型、配件、特效、音訊、影片或圖片。「資料夾」為 .mcmp 檔使用的資料夾。",
                ["Tip.Files.Old"] = "專案檔記錄的路徑，MMD 從這裡讀取檔案。",
                ["Tip.Files.Used"] = "檔案在專案中的使用次數。修正一次，全部更新。",
                ["Tip.Fix.AddFiles"] = "加入專案檔，按住 Ctrl 或 Shift 可多選。同名的特效設定檔會一併加入。",
                ["Tip.Fix.AddFolder"] = "加入資料夾內所有專案檔（含子資料夾），可一次選取多個資料夾。",
                ["Tip.Fix.Remove"] = "從清單移除選取的專案檔，不會刪除檔案。按住 Ctrl 或 Shift 可多選，Ctrl+A 可全選。",
                ["Tip.Fix.Reload"] = "讀取有變動的專案檔；加入資料夾中新增的專案檔。",
                ["Tip.Fix.Find"] = "輸入檔名或路徑篩選。",
                ["Tip.Fix.Locate"] = "選擇檔案或資料夾目前的位置。",
                ["Tip.Fix.SearchMine"] = "依名稱在素材資料夾中搜尋找不到的檔案和資料夾。",
                ["Tip.Fix.SearchOther"] = "搜尋其他資料夾，之後可加入素材資料夾。",
                ["Tip.Fix.Clear"] = "取消所選項目的修正，恢復原路徑。",
                ["Tip.Fix.Credits.Database"] = "套用變更時，一併更新 MMD Credit Manager 資料庫中的路徑，其他資料不變。僅更新資料庫已有的素材，更新方式可在「設定」選擇。",
                ["Tip.Fix.Credits.Projects"] = "套用變更時，一併更新清單中 .mcmp 檔的資料夾路徑，其他資料不變。",
                ["Tip.Fix.Credits.AddFiles"] = "加入 .mcmp 檔，按住 Ctrl 或 Shift 可多選。",
                ["Tip.Fix.Credits.AddFolder"] = "加入資料夾內所有 .mcmp 檔（含子資料夾）。",
                ["Tip.Fix.Credits.Remove"] = "從清單移除選取的檔案，不會刪除檔案。",
                ["Tip.Fix.Preview"] = "查看所有變更，不會儲存。",
                ["Tip.Fix.Apply"] = "將新路徑存入專案檔，存檔前自動備份。",
                ["Tip.Rules.On"] = "取消勾選可暫時停用這條規則。",
                ["Tip.Rules.Folders"] = "原資料夾的檔案，改到新資料夾尋找。",
                ["Tip.Rules.Fixed"] = "這條規則本次修正的檔案數。",
                ["Tip.Rules.Remember"] = "下次啟動仍保留這條規則。取消勾選則僅限這次使用。",
                ["Tip.Rules.Delete"] = "刪除選取的規則，已修正的檔案不受影響。",
                ["Tip.Rules.TryAll"] = "以啟用的規則重新檢查找不到的檔案。",
                ["Tip.Settings.Mmd"] = "用來尋找存放在 MMD 資料夾內的素材，通常會自動偵測。",
                ["Tip.Settings.Assets"] = "可存放模型、配件、特效、音訊、影片和圖片。",
                ["Tip.Settings.Cleanup"] = "刪除不再需要的備份，可選擇範圍。",
                ["Tip.Settings.OpenBackups"] = "有多個備份資料夾時，可從選單選擇。",
                ["Tip.Settings.Credits"] = "MMD Credit Manager 以資料夾路徑辨識素材。素材搬移後更新路徑，才能找到先前填寫的資料。",
                ["Tip.Settings.Credits.Update"] = "先列出需更新的項目並選擇更新方式，確認後才會變更。",
                ["Tip.Settings.Credits.Mode"] = "在「修復路徑」勾選「{0}」時使用。",
                ["Tip.Settings.CheckUpdates"] = "僅查詢最新版本號碼，不會傳送個人資料或檔案資訊。",
                ["Tip.Settings.CodePage"] = "一般選「自動」即可。使用 Locale Emulator 等工具啟動 MMD 時才需變更。",
                ["Tip.About.CheckUpdates"] = "僅查詢最新版本號碼。",

                // ---- 說明 --------------------------------------------------------------
                ["Help.Topics"] = "主題",
                ["Help.QuickStart.Title"] = "快速上手",
                ["Help.QuickStart.Text"] =
                    "素材搬了家，MMD 找不到檔案？幾個步驟就能修好：\n" +
                    "\n" +
                    "1. 先到「設定」確認 MMD 的位置，並加入素材資料夾。只需設定一次，之後會自動搜尋找不到的檔案。\n" +
                    "2. 按「加入檔案」，選擇專案檔（.pmm）。同名的特效設定檔（.emm）會一併加入。\n" +
                    "3. 還有找不到的檔案，或自動修正的新路徑不對時，選取其中一個，按「指定新路徑」，選擇它目前的位置。不想逐一指定時，可按「搜尋素材資料夾」。\n" +
                    "4. 一起搬移的其他檔案會自動修正。\n" +
                    "5. 按「套用變更」，再用 MMD 開啟專案，完成！\n" +
                    "\n" +
                    "【小提醒】\n" +
                    "  - 套用變更前請先關閉 MMD，以免存檔時蓋掉修正結果。\n" +
                    "  - 想先確認內容，請按「預覽」。\n" +
                    "  - 專案檔會自動備份。如需還原，請到「設定」按「復原上次更新」。",

                ["Help.Marks.Title"] = "狀態圖示說明",
                ["Help.Marks.Text"] =
                    "找不到\n    檔案不在原路徑，需要指定新路徑。\n\n" +
                    "已修正\n    已指定新路徑，按「套用變更」後儲存。\n\n" +
                    "已修正（規則）\n    依資料夾規則自動修正。\n\n" +
                    "已修正（搜尋）\n    在素材資料夾中找到同名檔案，已自動修正。\n\n" +
                    "請選擇\n    有多個同名檔案，按兩下選擇。\n\n" +
                    "無法套用\n    新路徑無法存入專案檔。將滑鼠移到該列，查看原因和解決方法。\n\n" +
                    "無法確認\n    尚未設定 MMD 安裝位置，請到「設定」指定；或檔案位於網路位置，軟體不會開啟。\n\n" +
                    "未啟用\n    專案中已關閉的音訊、影片或圖片，無需處理。\n\n" +
                    "正常\n    檔案位置正確，無需處理。",

                ["Help.Rules.Title"] = "資料夾規則與範例",
                ["Help.Rules.Text"] =
                    "【什麼是資料夾規則】\n" +
                    "搬移資料夾時，裡面的檔案會一起搬走。指定其中一個檔案的新路徑，軟體就能推算其他檔案的位置，自動修正。這個對應關係就是「資料夾規則」。\n" +
                    "\n" +
                    "規則通常會自動建立，也可到「資料夾規則」分頁自行新增。\n" +
                    "\n" +
                    "【規則如何建立】\n" +
                    "比對新舊路徑，去掉後半段相同的部分，剩下的就是規則：\n" +
                    "\n" +
                    "    原路徑：  C:\\Old    \\Effects\\ikClut\\ikClut.x\n" +
                    "    新路徑：  E:\\MMD    \\Effects\\ikClut\\ikClut.x\n" +
                    "              不同      相同\n" +
                    "\n" +
                    "    規則：    C:\\Old  →  E:\\MMD\n" +
                    "\n" +
                    "【會不會改錯？】\n" +
                    "  - 只會修正找不到的檔案，正常的檔案不受影響。\n" +
                    "  - 新路徑有檔案時才會套用。\n" +
                    "\n" +
                    "【範例 1：搬移整個資料夾】\n" +
                    "將 C:\\Old\\Effects 搬到 E:\\MMD\\Effects。\n" +
                    "指定其中一個特效後，會建立規則 C:\\Old → E:\\MMD，其他特效自動修正。\n" +
                    "\n" +
                    "【範例 2：磁碟代號改變】\n" +
                    "外接硬碟原本是 F:，現在變成 G:。\n" +
                    "指定其中一個檔案後，會建立規則 F: → G:，整顆硬碟的素材自動修正。\n" +
                    "\n" +
                    "【範例 3：上層資料夾改名】\n" +
                    "將 C:\\Old\\Models\\Miku 搬到 E:\\MMD\\Characters\\Miku。\n" +
                    "指定 miku.pmx 後，會建立規則：\n" +
                    "    C:\\Old\\Models  →  E:\\MMD\\Characters\n" +
                    "Models 裡的其他模型會自動修正。C:\\Old\\Effects 不在規則範圍內，需另外指定。\n" +
                    "\n" +
                    "【範例 4：檔案本身改名】\n" +
                    "C:\\Old\\stage.x 改名為 E:\\MMD\\Stages\\stage_v2.x。\n" +
                    "規則只適用於這個檔案，清單顯示「（單一檔案）」。\n" +
                    "\n" +
                    "【範例 5：搬到不同地方】\n" +
                    "模型和特效搬到不同資料夾時，各指定一個檔案即可。兩條規則互不影響。\n" +
                    "\n" +
                    "【還有檔案沒修正？】\n" +
                    "檔案分散到不同資料夾時，規則無法一次涵蓋。請再指定一個檔案，或使用「搜尋素材資料夾」。\n" +
                    "\n" +
                    "【停用、刪除或保留規則】\n" +
                    "在「資料夾規則」分頁取消勾選「啟用」即可停用，也可直接刪除。已修正的檔案不受影響；要取消個別檔案，請按「取消修正」。\n" +
                    "規則會自動保留，下次啟動仍可使用。僅限這次使用的規則，請取消勾選「保留」。",

                ["Help.Search.Title"] = "搜尋素材資料夾",
                ["Help.Search.Text"] =
                    "不想逐一指定？讓軟體自動搜尋。\n" +
                    "\n" +
                    "到「設定」新增素材資料夾後，每次加入專案檔都會依檔名自動搜尋，也可隨時按「搜尋素材資料夾」。搜尋不會變更素材。\n" +
                    "\n" +
                    "【有多個同名檔案怎麼辦？】\n" +
                    "軟體會優先選擇資料夾名稱最相符的檔案：\n" +
                    "\n" +
                    "    原路徑    C:\\Old\\Shaders\\full.fx\n" +
                    "    找到      E:\\MMD\\Effects\\Shaders\\full.fx    選這個：同樣在 Shaders 資料夾\n" +
                    "              E:\\MMD\\Effects\\ray\\full.fx\n" +
                    "\n" +
                    "無法判斷時會顯示「請選擇」，按兩下即可選擇。\n" +
                    "\n" +
                    "【搜尋後也會建立規則】\n" +
                    "找到檔案後會自動建立資料夾規則，一起搬移的檔案也會修正。\n" +
                    "\n" +
                    "【只想搜尋一次】\n" +
                    "按「搜尋其他資料夾」。搜尋後詢問是否加入素材資料夾時，選「否」即可。\n" +
                    "\n" +
                    "素材較多時需要一些時間，可隨時取消。",

                ["Help.Messages.Title"] = "訊息與解決方法",
                ["Help.Messages.Text"] = "看到訊息不用緊張，每則都附有解決方法：",

                ["Help.Backups.Title"] = "備份與還原",
                ["Help.Backups.Text"] =
                    "套用變更前會自動備份專案檔，存放在專案檔旁的「_MmdPathUpdater_backup」資料夾，依日期和時間分類。\n" +
                    "\n" +
                    "【如何還原？】\n" +
                    "到「設定」按「復原上次更新」，或開啟備份資料夾自行複製。\n" +
                    "\n" +
                    "【備份可以刪除嗎？】\n" +
                    "可以。確認專案沒問題後，到「設定」按「清理備份」。軟體不會自動刪除備份，清理時也會保留復原上次更新所需的備份。\n" +
                    "\n" +
                    "【更新到一半當機或停電怎麼辦？】\n" +
                    "別擔心，專案檔不會只存到一半。下次啟動時可選擇繼續更新或還原。\n" +
                    "\n" +
                    "【如何確認檔案沒問題？】\n" +
                    "儲存後會自動檢查，確認除了路徑以外都沒有變動。發現異常會立即還原。",

                ["Help.Credits.Title"] = "MMD Credit Manager",
                ["Help.Credits.Text"] =
                    "MMD Credit Manager 以資料夾路徑辨識素材，素材搬移後就找不到先前填寫的資料（作者、出處等）。本軟體可在修正專案檔時，一併更新它的檔案。\n" +
                    "\n" +
                    "【如何更新？】\n" +
                    "在「修復路徑」下方勾選要更新的項目，之後每次按「套用變更」都會一併更新。有使用 MMD Credit Manager 才會顯示此區域。沒有出現時，請到「設定」選擇它的資料夾。\n" +
                    "- 更新資料庫：更新記錄所有素材的資料庫。需先設定 MMD Credit Manager 資料夾位置。\n" +
                    "- 更新 .mcmp 檔：預設已勾選。專案檔旁的 .mcmp 檔會自動加入，也可自行加入其他檔案。\n" +
                    "只會變更路徑，其他資料不變。\n" +
                    "\n" +
                    "【「保留舊資料」和「刪除舊資料」有何不同？】\n" +
                    "可在「設定」選擇。兩種方式都會新增新路徑的資料，其他內容不變。\n" +
                    "- 保留舊資料：原路徑的資料不變。\n" +
                    "- 刪除舊資料：刪除已被取代的資料。\n" +
                    "找不到資料夾的資料不會刪除。\n" +
                    "\n" +
                    "【專案已修正，MMD Credit Manager 還沒更新？】\n" +
                    "先前套用變更時沒有勾選更新，MMD Credit Manager 的檔案仍是原路徑。可事後更新：\n" +
                    "- 資料庫：到「設定」按「立即更新資料庫」。\n" +
                    "- .mcmp 檔：勾選「更新 .mcmp 檔」、加入檔案，再按「套用變更」。\n" +
                    "軟體會比對專案檔的備份，找出素材搬到哪裡。完成前請保留備份。\n" +
                    "\n" +
                    "【有找不到的資料夾怎麼辦？】\n" +
                    ".mcmp 檔中找不到的資料夾，會和找不到的檔案一起列出。同樣會自動搜尋素材資料夾，也可自行指定新路徑。\n" +
                    "資料庫有很多找不到的資料夾？請檢查 MMD Credit Manager 設定的 MikuMikuDance 資料夾，應為 MikuMikuDance.exe 所在的資料夾。\n" +
                    "\n" +
                    "【資料庫沒有新素材？】\n" +
                    "本軟體僅更新資料庫已有的素材。新素材請在 MMD Credit Manager 存入資料庫，資料夾、名稱、種類、作者和 ID（素材出處，例如 sm、im、td 開頭的編號）都要填寫，有空白欄位就無法存入。沒有資料的欄位可填「無」。\n" +
                    "\n" +
                    "【如何還原？】\n" +
                    "到「設定」按「復原上次更新」，該次更新的檔案會一起還原。",

                ["Help.Limits.Title"] = "限制",
                ["Help.Limits.Text"] =
                    "- 僅支援 MikuMikuDance（MMD）的專案檔，目前不支援 MikuMikuMoving（MMM）、nanoem 等 MMD 相容軟體。\n" +
                    "- 不支援 MMD 8 以前的專案檔，請先用 MMD 9 重新存檔。\n" +
                    "- 特效設定檔（.emm）須由新版 MikuMikuEffect 儲存。\n" +
                    "- 僅更新專案檔和特效設定檔中的路徑，不包含模型或特效內部的路徑（例如貼圖）。\n" +
                    "- 路徑長度上限為 255 個半形字元，或約 127 個中文、日文字。\n" +
                    "- 路徑不能含有 MMD 不支援的文字，例如在日文環境下使用韓文。\n" +
                    "- 路徑含有 ; 或 # 時，特效無法載入。\n" +
                    "- 不支援網路位置（以 \\\\ 開頭的路徑），以免 Windows 將登入資訊傳送到該處。如需使用，請先指定磁碟機代號。\n" +
                    "- 軟體無法代替 MMD 測試專案，用 MMD 確認前建議保留備份。\n" +
                    "- MMD 原本就會出現的警告，修正路徑後可能仍會出現。",

                ["Help.Report.Title"] = "回報問題",
                ["Help.Report.Text"] =
                    "遇到問題或有建議？歡迎填寫回報表單，約 2 分鐘即可完成，無需登入，內容不會公開。\n" +
                    "\n" +
                    "【附上資訊，更快找出原因（選填）】\n" +
                    "- 複製版本資訊：貼到表單的「使用版本」。\n" +
                    "- 複製紀錄：貼到表單的「活動紀錄」，內含專案檔名稱和路徑。\n" +
                    "\n" +
                    "【個人資料】\n" +
                    "複製時，Windows 使用者名稱會換成 ***。軟體不會自動傳送任何資料，送出表單前可先檢查或刪改。",

                ["Help.About.Title"] = "關於",
                ["Help.About.Text"] =
                    "{0}\n版本 {1}\n作者：{2}\nGitHub：{3}\nX（Twitter）：{4}\n" +
                    "\n" +
                    "搬移素材後，快速修復 MMD 專案檔的路徑。支援模型、配件、特效、音訊、影片和圖片。\n" +
                    "\n" +
                    "MikuMikuDance 由樋口優開發，MikuMikuEffect 由舞力介入P 開發。本軟體為非官方工具，與兩位作者無關。\n" +
                    "\n" +
                    "原始碼、架構、視覺設計、文件與翻譯由 AI 工具生成；{2} 負責主導、審查、測試與發佈。",

                // ---- 問題：一句說明，加上解決方法 --------------------------------------
                ["Problem.OldFormat"] = "不支援舊版 MMD 的專案檔。",
                ["Problem.OldFormat.Do"] = "請用 MMD 9 重新存檔，再加入一次。",
                ["Problem.OldEffectFile"] = "不支援舊版 MikuMikuEffect 的特效設定檔。",
                ["Problem.OldEffectFile.Do"] = "請安裝新版 MikuMikuEffect，用 MMD 重新存檔，再加入一次。",
                ["Problem.NotAProject"] = "這不是 MMD 專案檔或特效設定檔。",
                ["Problem.NotAProject.Do"] = "請選擇 .pmm 或 .emm 檔案。",
                ["Problem.Unreadable"] = "無法讀取，檔案可能已損毀或格式不支援。檔案不會變更。",
                ["Problem.Unreadable.Do"] = "請用 MMD 重新存檔。若 MMD 可正常開啟，歡迎回報問題。",
                ["Problem.FileMissing"] = "找不到專案檔，可能已搬移或刪除。",
                ["Problem.FileMissing.Do"] = "請從清單移除，再重新加入。",

                ["Problem.NewFileMissing"] = "找不到指定的檔案，可能已搬移或刪除。",
                ["Problem.NewFileMissing.Do"] = "請按「指定新路徑」重新選擇。",
                ["Problem.PathTooLong"] = "路徑過長，MMD 無法使用。",
                ["Problem.PathTooLong.Do"] = "請縮短資料夾名稱或減少層數，再重新指定。",
                ["Problem.UnsupportedCharacters"] = "路徑含有 MMD 不支援的文字：「{0}」。",
                ["Problem.UnsupportedCharacters.Do"] = "請重新命名資料夾或檔案，再重新指定。",
                ["Problem.CommentCharacters"] = "路徑含有 ; 或 #，特效無法載入。",
                ["Problem.CommentCharacters.Do"] = "請重新命名，避免使用這些符號。",

                ["Problem.NetworkPlace"] = "不支援網路位置，未開啟。",
                ["Problem.NetworkPlace.Do"] = "請先在檔案總管選「連線網路磁碟機」，指定磁碟機代號，再從該磁碟機選取。",

                ["Problem.FileInUse"] = "檔案使用中，未變更。",
                ["Problem.FileInUse.Do"] = "請關閉 MMD，再按「再試一次」。",
                ["Problem.NotAllowed"] = "沒有寫入權限，檔案未變更。",
                ["Problem.NotAllowed.Do"] = "請確認檔案未設為「唯讀」，且資料夾可寫入。",
                ["Problem.DiskFull"] = "磁碟空間不足，檔案未變更。",
                ["Problem.DiskFull.Do"] = "請清出空間，再按「再試一次」。",
                ["Problem.BackupFailed"] = "無法建立備份，檔案未變更。",
                ["Problem.BackupFailed.Do"] = "請確認磁碟空間足夠，且資料夾可寫入。",
                ["Problem.ChangedOutside"] = "專案檔載入後有變動，未覆寫。",
                ["Problem.ChangedOutside.Do"] = "請按「重新載入」，再試一次。",
                ["Problem.SaveCheckFailed"] = "儲存時發生問題，已自動還原。",
                ["Problem.SaveCheckFailed.Do"] = "請按「再試一次」。若持續發生，請按「複製詳細資訊」回報。",
                ["Problem.InternalCheck"] = "儲存前檢查異常，檔案均未變更。",
                ["Problem.InternalCheck.Do"] = "請按「重新載入」，再試一次。若持續發生，請按「複製詳細資訊」回報。",
                ["Problem.SaveFailed"] = "無法儲存，檔案未變更。",
                ["Problem.SaveFailed.Do"] = "請確認磁碟連接正常，再按「再試一次」。",
                ["Problem.PutBackFailed"] = "儲存時發生問題，無法自動還原。備份位置：{0}",
                ["Problem.PutBackFailed.Do"] = "請將備份複製回專案資料夾，取代現有專案檔。",
                ["Problem.NotChecked"] = "儲存後無法檢查檔案，已保留現狀。備份位置：{0}",
                ["Problem.NotChecked.Do"] = "請確認檔案能正常開啟。若無法開啟，請將備份複製回原資料夾，取代該檔案。",
                ["Problem.NotPutBackOnServer"] = "位於網路位置，未還原。備份位置：{0}",
                ["Problem.NotPutBackOnServer.Do"] = "請自行將備份複製回原資料夾，取代現有檔案。",
                ["Problem.BackupMissing"] = "找不到備份，無法還原，檔案未變更。",
                ["Problem.BackupMissing.Do"] = "若搬移過備份資料夾，請移回原處再試一次。",

                ["Problem.MmdRunning"] = "MMD 執行中，若在 MMD 存檔會蓋掉修正結果。",
                ["Problem.MmdRunning.Do"] = "請先關閉 MMD。",
                ["Problem.UnknownModelInEffects"] = "特效設定檔含有專案沒有的模型，部分特效可能無法套用。",
                ["Problem.UnknownModelInEffects.Do"] = "請在 MMD 重新指定特效。",
                ["Problem.StillMissing"] = "已儲存，{0} 個檔案找不到。",
                ["Problem.StillMissing.Do"] = "可在這裡繼續指定，或等 MMD 詢問時選擇。",

                ["Problem.Unexpected"] = "軟體發生問題，即將關閉。專案檔未變更，進度已儲存。",
                ["Problem.Unexpected.Do"] = "重新啟動即可恢復進度。",
            };
        }
    }
}
