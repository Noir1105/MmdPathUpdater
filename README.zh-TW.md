# MMD Path Updater

[English](README.md) | 繁體中文 | [日本語](README.ja.md)

搬移素材後，快速修復 MikuMikuDance（MMD）專案檔的路徑，解決「找不到檔案」的錯誤。支援模型、配件、特效、音訊、影片和圖片。

**[下載](https://github.com/Noir1105/MmdPathUpdater/releases/latest)** | [使用說明](docs/USER-GUIDE.zh-TW.md) | [更新內容](CHANGELOG.md)（英文）

## 功能

- 可載入單一專案（`.pmm` 和同名的 `.emm`）、一次選取多個專案，或載入整個資料夾。
- 列出專案使用的所有檔案，並標示找不到的檔案。
- 指定一個檔案的新路徑，一起搬移的其他檔案會自動修正。
- 更新前自動備份，更新後自動檢查。
- 可一併更新 MMD Credit Manager 的資料庫和 `.mcmp` 檔。只會變更路徑，其他資料不變。

## 使用方式

1. 關閉 MMD。
2. 執行 `MmdPathUpdater.exe`，免安裝。
3. 第一次使用時，先到「**設定**」確認 MMD 安裝位置，並加入素材資料夾，之後會自動搜尋找不到的檔案。
4. 按「**加入檔案…**」，選擇專案檔。
5. 還有找不到的檔案，或自動修正的新路徑不對時，選取其中一個，按「**指定新路徑…**」，選擇它目前的位置。不想逐一指定時，可按「**搜尋素材資料夾**」。
6. 按「**套用變更**」，再用 MMD 開啟專案。

如需還原，請到「**設定**」按「**復原上次更新…**」。

詳細說明請參閱 **[使用說明](docs/USER-GUIDE.zh-TW.md)**，或軟體中的「說明」分頁。

## 專案檔會損壞嗎？

- 每次更新前都會自動備份，軟體不會自動刪除備份，需要時可到「**設定**」按「**清理備份…**」。
- 更新後自動檢查，發現異常會立即還原。
- 即使更新時停電，專案檔也不會只存到一半。
- 不會修改、搬移或刪除素材。
- 不會傳送任何檔案或個人資料。

## 下載

1. 從[最新版本](https://github.com/Noir1105/MmdPathUpdater/releases/latest)下載 `MmdPathUpdater-<版本>.zip`。
2. 解壓縮到任意資料夾，執行 `MmdPathUpdater.exe`。

本軟體沒有數位簽章，Windows 可能顯示「Windows 已保護您的電腦」。從本頁下載的檔案，可按「**其他資訊**」，再按「**仍要執行**」。

## 支援環境

| | 支援範圍 | 備註 |
|---|---|---|
| Windows | 10（1903 以上）與 11，32 位元或 64 位元 | 免安裝。 |
| | 7 SP1、8.1 與較舊的 10 | 需先安裝 [.NET Framework 4.8](https://dotnet.microsoft.com/download/dotnet-framework/net48)。 |
| MMD 專案檔（`.pmm`） | MMD 9.00 至 9.32，32 位元或 64 位元，包含中文化等翻譯版本 | MMD 8 以前的專案檔，請先用 MMD 9 重新存檔。 |
| 特效設定檔（`.emm`） | 版本 3（新版 MikuMikuEffect 使用的格式） | |
| 檔名語系 | 日文、中文、韓文、西歐語系等，依 Windows 的「非 Unicode 程式的語言」而定 | 自動偵測。使用 Locale Emulator 等工具啟動 MMD 時，可在「設定」變更。 |
| 介面語言 | 英文、繁體中文、日文 | 預設跟隨 Windows，可在「設定」變更。 |

電腦無需安裝 MMD 也能使用。

目前不支援：MikuMikuMoving（MMM）、nanoem 等 MMD 相容軟體、macOS、Linux、`.emd` 檔，以及模型或特效**內部**的路徑（例如貼圖）。

## 測試環境

- **人工測試**：Windows 11（64 位元），非 Unicode 程式的語言為日文。已用 MMD 開啟更新後的專案檔，並用 MMD Credit Manager 開啟更新後的資料庫和 `.mcmp` 檔，內容皆正確。
- **自動化測試**：每個版本都會測試英文、繁體中文和日文的所有畫面、100% 至 300% 的顯示比例、各儲存步驟失敗時的處理，以及不完整或損毀的專案檔。測試不會變更真正的 MMD 檔案。
- 上表其他環境預期可正常運作，但尚未實際測試。

## 開發者資訊

需要 [.NET SDK](https://dotnet.microsoft.com/download)，無需 Visual Studio。

```bash
dotnet build MmdPathUpdater.sln -c Release
dotnet test MmdPathUpdater.sln -c Release
```

建置完成後，軟體位於 `src/MmdPathUpdater.App/bin/Release/net48/MmdPathUpdater.exe`。

- [開發者指南](docs/DEVELOPING.md)（英文）：建置、測試、程式架構、開發規範與發佈流程。

## 開發過程與 AI 標示

- **由 AI 工具生成：** 原始碼、架構、視覺設計、文件與翻譯。
- **由維護者 Noirノワール 負責：** 需求、方向、審查（包括部分原始碼）、意見回饋、測試與發佈決定。
- **檢查：** 自動化測試，以及用 MMD 和 MMD Credit Manager 人工測試。未經獨立安全稽核。文件與翻譯經過審查，但可能仍有錯誤。
- **責任：** 發佈、問題回報與安全性問題由維護者負責。[回報問題](docs/USER-GUIDE.zh-TW.md#如何回報問題)
- **著作權：** [授權條款](LICENSE)涵蓋可受著作權保護的人類貢獻，例如選擇、編排與修改。

## 作者

**Noirノワール**（GitHub：[Noir1105](https://github.com/Noir1105)，X（Twitter）：[@noir__1105](https://x.com/noir__1105)）

## 致謝

感謝其他 MMD 工具的作者公開分享研究成果，讓本軟體得以支援 MMD 的檔案格式。完整名單請參閱 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。本軟體未使用這些專案的程式碼。

MikuMikuDance 由樋口優開發，MikuMikuEffect 由舞力介入P 開發。本專案為非官方工具，與兩位作者無關。

## 使用規約

使用前請參閱[使用規約](docs/TERMS.zh-TW.md)。

## 授權

[MIT + Commons Clause](LICENSE)：可自由使用、修改和免費散布，禁止販售。Copyright (c) 2026 Noirノワール (Noir1105).
