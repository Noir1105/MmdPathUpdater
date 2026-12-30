using System;
using System.Collections.Generic;

namespace MmdPathUpdater.Text
{
    /// <summary>
    /// 日本語。用語の方針は英語版と同じ：専門用語とエラーコードは使わない。
    /// ファイルが変更されたかどうかと、次に何をすればよいかを必ず伝える。
    ///
    /// 英語版の逐語訳ではなく、「日本のソフトならどう書くか」で書くこと。
    /// 用語：プロジェクト（.pmm）、エフェクト設定ファイル（.emm）、素材、場所、移動ルール、
    /// 修正、適用、元に戻す、バックアップ。「フォルダ」「アクセサリ」は MMD に合わせて長音なし。
    /// このソフト自身もほかのソフトも「ソフト」と呼び、「プログラム」とは書かない。
    /// ボタンは「押す」、一覧の項目は「選ぶ」、チェックボックスは「チェックを付ける／外す」。
    /// 説明文は「です・ます」。画面の短い語は体言止め。
    /// </summary>
    public static partial class Strings
    {
        private static Dictionary<string, string> Ja()
        {
            return new Dictionary<string, string>(StringComparer.Ordinal)
            {
                // ---- 共通 --------------------------------------------------------------
                ["Common.OK"] = "OK",
                ["Common.Cancel"] = "キャンセル",
                ["Common.Close"] = "閉じる",
                ["Common.Yes"] = "はい",
                ["Common.No"] = "いいえ",
                ["Common.Browse"] = "参照...",
                ["Common.Add"] = "追加...",
                ["Common.Remove"] = "削除",
                ["Common.WhatToDo"] = "対処方法：{0}",
                ["Common.CopyDetails"] = "詳細をコピー",
                ["Common.DetailsCopied"] = "コピーしました。不具合の報告に貼り付けてください。",
                ["Common.More"] = "...ほか {0} 件",
                ["Common.OpenYourself"] = "開けませんでした。次の場所を直接開いてください：\n\n{0}",

                ["Tab.Fix"] = "パスの修正",
                ["Tab.Rules"] = "移動ルール",
                ["Tab.Settings"] = "設定",
                ["Tab.Help"] = "ヘルプ",

                // ---- 「パスの修正」タブ ------------------------------------------------
                ["Fix.Projects"] = "1. プロジェクト",
                ["Fix.AddFiles"] = "ファイルを追加...",
                ["Fix.AddFolder"] = "フォルダを追加...",
                ["Fix.Remove"] = "一覧から外す",
                ["Fix.Reload"] = "再読み込み",
                ["Fix.Reopen"] = "前回の続きを開く",
                ["Fix.Col.File"] = "ファイル",
                ["Fix.Col.Type"] = "種類",
                ["Fix.Col.Used"] = "使用ファイル",
                ["Fix.Col.Missing"] = "見つからない",
                ["Fix.Col.Status"] = "状態",
                ["Fix.DropTip"] = "ファイルやフォルダをここにドロップしても追加できます。",
                ["Fix.Files"] = "2. 使用しているファイル",
                ["Fix.Show"] = "表示：",
                ["Fix.Show.Missing"] = "見つからないもののみ",
                ["Fix.Show.All"] = "すべて",
                ["Fix.Find"] = "検索：",
                ["Fix.Col.RowStatus"] = "状態",
                ["Fix.Col.Kind"] = "種類",
                ["Fix.Col.Old"] = "元の場所",
                ["Fix.Col.New"] = "新しい場所",
                ["Fix.Col.UsedCount"] = "使用箇所",
                ["Fix.Locate"] = "場所を指定...",
                ["Fix.SearchMine"] = "素材フォルダを検索",
                ["Fix.SearchOther"] = "別のフォルダを検索...",
                ["Fix.Clear"] = "修正を取り消す",
                ["Fix.Credits"] = "3. MMD Credit Manager のファイル",
                ["Fix.Credits.Database"] = "データベースを更新",
                ["Fix.Credits.Database.Count"] = "（{0} 件）",
                ["Fix.Credits.Projects"] = ".mcmp ファイルを更新",
                ["Fix.Credits.Empty"] = "プロジェクトと同じフォルダの .mcmp ファイルは自動で追加されます。ほかのファイルも追加できます。",
                ["Fix.Credits.Off"] = "オフになっています。.mcmp ファイルは更新されません。",
                ["Fix.Preview"] = "プレビュー...",
                ["Fix.Apply"] = "修正を適用",
                ["Fix.Log"] = "ログ",
                ["Fix.Summary"] = "使用ファイル {0}   |   見つからない {1}   |   修正済み {2}   |   未修正 {3}",
                ["Fix.Summary.Empty"] = "プロジェクトを追加してください。",
                ["Fix.Candidates"] = "（候補 {0} 件）",
                ["Fix.Candidates.Folder"] = "（候補のフォルダ {0} 件）",
                ["Fix.Reopened"] = "前回のプロジェクト {0} 件を開き、修正 {1} 件を復元しました。",
                ["Fix.Reopened.Waiting"] = "修正 {0} 件は保留中です。新しい場所のファイルが見つかりません。外付けドライブにある場合は、接続して「再読み込み」を押してください。",
                ["Fix.NoMatch"] = "該当するファイルはありません。",
                ["Menu.CopyOld"] = "元の場所をコピー",
                ["Menu.CopyNew"] = "新しい場所をコピー",

                ["Project.Ok"] = "問題なし",
                ["Project.Missing"] = "{0} 件見つからない",
                ["Project.Partly"] = "{0} 件修正済み、残り {1} 件",
                ["Project.Ready"] = "すべて修正済み。「修正を適用」を押してください。",
                ["Project.CannotRead"] = "読み込めません",
                ["Project.CannotRead.Old"] = "読み込めません（古い MMD で保存）",

                // ---- 名前 --------------------------------------------------------------
                ["ProjectType.Pmm"] = "PMM",
                ["ProjectType.Emm"] = "EMM",

                ["PathKind.Model"] = "モデル",
                ["PathKind.Accessory"] = "アクセサリ",
                ["PathKind.Effect"] = "エフェクト",
                ["PathKind.Sound"] = "音声",
                ["PathKind.Video"] = "動画",
                ["PathKind.Picture"] = "画像",
                ["PathKind.Folder"] = "フォルダ",

                ["RowStatus.Ok"] = "正常",
                ["RowStatus.Missing"] = "見つからない",
                ["RowStatus.Fixed"] = "修正済み",
                ["RowStatus.NeedsChoice"] = "要選択",
                ["RowStatus.Unknown"] = "確認不可",
                ["RowStatus.Problem"] = "適用不可",
                ["RowStatus.Ignored"] = "オフ",

                ["FixedBy.None"] = "修正済み",
                ["FixedBy.You"] = "修正済み",
                ["FixedBy.Rule"] = "ルールで修正",
                ["FixedBy.Search"] = "検索で修正",

                ["RuleSource.You"] = "場所の指定",
                ["RuleSource.Search"] = "フォルダ検索",
                ["RuleSource.Typed"] = "手動で追加",
                ["RuleSource.Remembered"] = "前回から引き継ぎ",

                ["FileState.Updated"] = "更新済み",
                ["FileState.Original"] = "未更新",
                ["FileState.Unexpected"] = "更新後に変更あり",

                ["ApplyOutcome.Updated"] = "更新と確認が完了しました。MMD で開けます。",
                ["ApplyOutcome.NotChanged"] = "変更していません。",
                ["ApplyOutcome.PutBack"] = "元のファイルに戻しました。",
                ["ApplyOutcome.NeedsHelp"] = "対処が必要です。",

                ["Row.Unknown.Tip"] = "「設定」で MMD の場所を指定してください。",
                ["Row.OnServer.Tip"] = "ネットワーク上の場所にあるため、開きません。このパソコンに同じファイルがあれば、場所を指定するか検索してください。",

                // ---- ファイルとフォルダの選択 ------------------------------------------
                ["Dialog.AddFiles"] = "MMD のプロジェクトを選択（Ctrl または Shift で複数選択）",
                ["Dialog.AddFiles.Filter"] = "MMD プロジェクト (*.pmm;*.emm)|*.pmm;*.emm|すべてのファイル (*.*)|*.*",
                ["Dialog.AddFolder"] = "プロジェクトのあるフォルダを選択（Ctrl または Shift で複数選択）",
                ["Dialog.Locate"] = "{0} の現在の場所を選択",
                ["Dialog.Locate.Filter"] = "同じ種類のファイル (*{0})|*{0}|すべてのファイル (*.*)|*.*",
                ["Dialog.SearchFolder"] = "検索するフォルダを選択",
                ["Dialog.RememberFolder"] = "今後もこのフォルダを検索しますか？\n\n{0}\n\n「はい」を選ぶと、設定の「素材フォルダ」に追加されます。",
                ["Dialog.AutoBackups"] = "MMBackup の自動バックアップが {0} 件見つかりました。\n\nこれらも修正しますか？",
                ["Dialog.NoProjects"] = "MMD のプロジェクト（.pmm、.emm）が見つかりませんでした。",
                ["Dialog.AddCredits"] = ".mcmp ファイルを選択（Ctrl または Shift で複数選択）",
                ["Dialog.AddCredits.Filter"] = "MMD Credit Manager プロジェクト (*.mcmp)|*.mcmp|すべてのファイル (*.*)|*.*",
                ["Dialog.AddCreditFolder"] = ".mcmp ファイルのあるフォルダを選択（Ctrl または Shift で複数選択）",
                ["Dialog.NoCredits"] = ".mcmp ファイルが見つかりませんでした。",
                ["Dialog.NetworkPlaces"] = "ネットワーク上の場所は使えないため、スキップしました：\n\n{0}\n\n使う場合は、先にエクスプローラーの「ネットワーク ドライブの割り当て」でドライブ文字を割り当ててください。",

                // ---- 処理中 ------------------------------------------------------------
                ["Progress.Cleanup"] = "バックアップを削除しています...",
                ["Progress.Loading"] = "プロジェクトを読み込んでいます...",
                ["Progress.Checking"] = "ファイルを確認しています...",
                ["Progress.Searching"] = "検索中... {0} 件のファイルを確認",
                ["Progress.Saving"] = "{0} を保存しています...",
                ["Progress.Done"] = "完了しました。",

                ["Search.Found"] = "{0} 件見つかりました。残り {1} 件です。",
                ["Search.Nothing"] = "このフォルダに該当するファイルはありませんでした。",
                ["Search.NothingMissing"] = "見つからないファイルはありません。",
                ["Search.NoFolders"] = "素材フォルダが設定されていません。\n\n「設定」で追加するか、「別のフォルダを検索...」を使ってください。",

                // ---- ログ --------------------------------------------------------------
                ["Log.Title"] = "ログ",
                ["Log.Copy"] = "コピー",
                ["Log.Clear"] = "クリア",
                ["Log.Started"] = "{0} {1} を起動しました。",
                ["Log.Loaded"] = "{0} を読み込みました：使用ファイル {1} 件、見つからない {2} 件。",
                ["Log.CannotRead"] = "{0} を読み込めませんでした。",
                ["Log.ReloadedAll"] = "再読み込みしました。変更はありません。",
                ["Log.ReloadedNew"] = "再読み込みしました。新しいファイル {0} 件、変更されたファイル {1} 件。",
                ["Log.Removed"] = "{0} を一覧から外しました。",
                ["Log.Reloaded"] = "{0} が変更されたため、読み込み直しました。",
                ["Log.NetworkPlace"] = "ネットワーク上の場所をスキップしました：{0}",
                ["Log.Located"] = "{0} の場所を指定しました。",
                ["Log.RuleLearned"] = "ルールを自動作成しました：{0} → {1}",
                ["Log.RuleAdded"] = "ルールを追加しました：{0} → {1}",
                ["Log.RuleChanged"] = "ルールを変更しました：{0} → {1}",
                ["Log.RuleDeleted"] = "ルールを削除しました：{0} → {1}",
                ["Log.FixedMore"] = "移動ルールで、ほかに {0} 件修正しました。",
                ["Log.SearchStart"] = "{0} を検索しています",
                ["Log.SearchDone"] = "検索が完了しました：{0} 件を確認、{1} 件を発見、残り {2} 件。",
                ["Log.SearchCancelled"] = "検索をキャンセルしました。",
                ["Log.BackupMade"] = "{0} のバックアップを {1} に保存しました",
                ["Log.Saved"] = "{0} を保存し、確認しました：{1} か所を変更。",
                ["Log.Undone"] = "{0} を元に戻しました。",
                ["Log.MmdFound"] = "MMD が見つかりました：{0}",
                ["Log.CreditsFound"] = "MMD Credit Manager が見つかりました：{0}",
                ["Log.CreditsSaved"] = "MMD Credit Manager のデータベースを更新しました：{0} 件を追加、{1} 件を削除。",
                ["Log.CreditsAdded"] = "{0} を読み込みました：素材 {1} 件。",
                ["Log.SettingsNotSaved"] = "設定を保存できませんでした。ソフトを閉じると失われます。",

                // ---- プレビュー --------------------------------------------------------
                ["Preview.Title"] = "変更内容のプレビュー",
                ["Preview.Intro"] = "まだ何も保存されていません。",
                ["Preview.Empty"] = "変更する内容がありません。先にファイルを修正してください。",
                ["Preview.Project"] = "{0}   -   {1} か所",
                ["Preview.Show"] = "表示：",
                ["Preview.PerFile"] = "ファイルごと",
                ["Preview.PerPlace"] = "使用箇所ごと",
                ["Preview.Col.Where"] = "使用箇所",
                ["Preview.Col.Old"] = "元の場所",
                ["Preview.Col.New"] = "新しい場所",
                ["Preview.Col.Places"] = "箇所数",
                ["Preview.Copy"] = "一覧をコピー",
                ["Preview.Copied"] = "コピーしました。",
                ["Preview.Total"] = "ファイル {1} 件、合計 {0} か所を変更します。",

                // ---- 適用 --------------------------------------------------------------
                ["Apply.Title"] = "修正を適用",
                ["Apply.Intro"] = "次のファイル {0} 件を更新します：",
                ["Apply.Line"] = "{0}   -   {1} か所を変更",
                ["Apply.Backup"] = "先にバックアップを作成します。保存先：",
                ["Apply.Go"] = "適用",
                ["Apply.DontAsk.Tip"] = "「設定」で再表示できます。MMD の起動中や、起動中の MMD Credit Manager のファイルを更新するときは、常に表示されます。",
                ["Result.Title"] = "更新結果",
                ["Result.NothingSaved"] = "問題が見つかったため、何も保存していません。",
                ["Result.TryAgain"] = "再試行",
                ["Result.Undo"] = "この更新を元に戻す",
                ["Result.Group.Attention"] = "対処が必要（{0}）",
                ["Result.Group.Fine"] = "問題なし（{0}）",
                ["Result.Col.File"] = "ファイル",
                ["Result.Col.What"] = "結果",

                // ---- MMD Credit Manager のデータベース ------------------------------------
                ["Credits.Intro"] = "MMD Credit Manager のデータベースにある素材 {0} 件が移動しています。\n場所も更新しますか？ほかの内容は変わりません。",
                ["Credits.Add"] = "古い項目を残す",
                ["Credits.Add.Note"] = "{0} 件を追加します。古い項目は残ります。",
                ["Credits.Tidy"] = "古い項目を削除",
                ["Credits.Tidy.Note"] = "{0} 件を追加し、古い {1} 件を削除します。",
                ["Credits.NotFound"] = "ほかに {0} 件のフォルダが見つかりません。これらは変更しません。",
                ["Credits.NotChecked"] = "ネットワーク上にある {0} 件のフォルダは変更しません。",
                ["Credits.Backup"] = "先にバックアップを作成します。「設定」から元に戻せます。",
                ["Credits.Running"] = "MMD Credit Manager が起動しています。更新が上書きされないように、先に閉じてください。",
                ["Credits.Go"] = "更新",
                ["Credits.Later"] = "今はしない",
                ["Credits.Nothing"] = "データベースの更新は必要ありません。",
                ["Credits.NoList"] = "このフォルダに DataBase.xml はありません。\n\nMMD Credit Manager のあるフォルダを選んでください。DataBase.xml は、素材の情報を初めて保存したときに作成されます。",
                ["Credits.CannotRead"] = "ファイルを読み込めないため、変更していません。MMD Credit Manager を閉じてから、もう一度お試しください。",
                ["Credits.Busy"] = "ファイルが使用中か、変更された直後のため、更新していません。",
                ["Credits.Busy.Do"] = "MMD Credit Manager を閉じてから、「再試行」を押してください。",
                ["Credits.Status.Ok"] = "更新の必要なし",
                ["Credits.Status.Update"] = "{0} 件のフォルダを更新",
                ["Credits.Status.Both"] = "{0} 件を更新、{1} 件は見つからない",
                ["Credits.Status.NotFound"] = "{0} 件のフォルダが見つからない",
                ["Credits.Status.Gone"] = "ファイルが見つからない",
                ["Credits.Status.NotFound.Tip"] = "次のフォルダが見つかりません：\n\n{0}\n\n更新するには、上の一覧で場所を指定してください。",
                ["Result.Credits.Project"] = "{0} 件のフォルダを更新しました。",
                ["Result.Credits.Database"] = "更新しました：{0} 件を追加、{1} 件を削除。",
                ["Result.Credits.Lost"] = "{0} 件のフォルダは、新しい場所が見つからないため更新していません。",
                ["Result.Credits.Lost.Do"] = "外付けドライブやネットワークドライブにある場合は、接続してから「再試行」を押してください。",

                // ---- 操作前の確認 ------------------------------------------------------
                ["Confirm.DontAsk"] = "次回から確認しない",
                ["Confirm.RemoveProject.Title"] = "一覧から外しますか？",
                ["Confirm.RemoveProject.Text"] = "まだ適用していない修正は失われます。\nプロジェクトのファイルは変更されません。",
                ["Confirm.RemoveProject.Many"] = "{0} 件のプロジェクトを選択しています。",
                ["Confirm.RemoveProject.Go"] = "外す",
                ["Confirm.DeleteRule.Title"] = "このルールを削除しますか？",
                ["Confirm.DeleteRule.Text"] = "修正済みのファイルはそのまま残ります。",
                ["Confirm.DeleteRule.Go"] = "削除",
                ["Confirm.Undo.Title"] = "前回の更新を元に戻しますか？",
                ["Confirm.Undo.Text"] = "次のファイルを、{0} の更新前の状態に戻します：\n\n{1}",
                ["Confirm.Undo.Go"] = "元に戻す",

                ["Question.Apply"] = "修正の適用（概要を表示）",
                ["Question.Undo"] = "前回の更新を元に戻す",
                ["Question.RemoveProject"] = "プロジェクトを一覧から外す",
                ["Question.DeleteRule"] = "移動ルールの削除",

                // ---- 同じ名前のファイルが複数 ------------------------------------------
                ["Choose.Title"] = "ファイルの選択",
                ["Choose.Title.Folder"] = "フォルダの選択",
                ["Choose.Used"] = "元の場所：",
                ["Choose.Several"] = "同じ名前のファイルが複数あります。正しいものを選んでください：",
                ["Choose.Several.Folder"] = "同じ名前のフォルダが複数あります。正しいものを選んでください：",
                ["Choose.Closest"] = "最も近い候補",
                ["Choose.Use"] = "このファイルを使う",
                ["Choose.Use.Folder"] = "このフォルダを使う",
                ["Choose.Skip"] = "スキップ",

                // ---- 中断のあと --------------------------------------------------------
                ["Recovery.Title"] = "おかえりなさい",
                ["Recovery.Intro"] = "前回、更新の途中でソフトが終了しました。\nご安心ください。すべてのファイルにバックアップがあります。",
                ["Recovery.OnServer"] = "ネットワーク上の場所（未確認）",
                ["Recovery.Finish"] = "更新を続ける",
                ["Recovery.PutBack"] = "すべて元に戻す",
                ["Recovery.Later"] = "あとで決める",
                ["Recovery.Overwrite"] = "次のファイルは、更新後に変更されています：\n\n{0}\n\nそれでも元に戻しますか？現在のファイルは、バックアップフォルダに残します。",
                ["Recovery.MmdRunning"] = "{0}\n\nこのまま更新しますか？",
                ["Session.Restore"] = "前回、ソフトが正常に終了しませんでした。\n\n作業の続きを復元しますか？",
                ["Crash.WhileUpdating"] = "更新中に問題が発生したため、ソフトを終了します。ご安心ください。すべてのファイルにバックアップがあります。次回の起動時に、更新を続けるか元に戻すかを選べます。",
                ["Crash.Noted"] = "詳細の保存先：\n{0}",

                // ---- 「移動ルール」タブ ------------------------------------------------
                ["Rules.Intro"] = "フォルダの移動前と移動後の場所を記録し、一緒に移動したファイルを自動で修正します。\n場所を指定すると自動で作成されます。手動でも追加できます。例は「ヘルプ」をご覧ください。",
                ["Rules.Col.On"] = "有効",
                ["Rules.Col.Old"] = "元のフォルダ",
                ["Rules.Col.New"] = "新しいフォルダ",
                ["Rules.Col.From"] = "作成元",
                ["Rules.Col.Fixed"] = "修正数",
                ["Rules.Col.Remember"] = "保存",
                ["Rules.Add"] = "ルールを追加...",
                ["Rules.Edit"] = "編集...",
                ["Rules.Delete"] = "削除",
                ["Rules.TryAll"] = "ルールを再適用",
                ["Rules.OneFile"] = "（このファイルのみ）",
                ["Rules.Empty"] = "ルールはまだありません。場所を指定すると自動で作成されます。",
                ["Rules.Tried"] = "ほかに {0} 件修正しました。",
                ["Rules.Tried.None"] = "ルールで修正できるファイルは、ほかにありませんでした。",
                ["RuleEdit.Add"] = "移動ルールの追加",
                ["RuleEdit.Edit"] = "移動ルールの編集",
                ["RuleEdit.Old"] = "元のフォルダ：",
                ["RuleEdit.New"] = "新しいフォルダ：",
                ["RuleEdit.PickNew"] = "新しいフォルダを選択",
                ["RuleEdit.Invalid"] = "異なる 2 つのフォルダを入力してください。",
                ["RuleEdit.Duplicate"] = "同じルールがすでにあります。",
                ["RuleEdit.Example"] = "例：   C:\\Old\\Effects   →   E:\\MMD\\Effects",
                ["RuleEdit.OldTip"] = "移動する前のフォルダの場所です。プルダウンから、見つからないファイルがあったフォルダを選べます。",
                ["RuleEdit.NewTip"] = "移動した後のフォルダの場所です。実際にファイルがある場合だけ適用されます。",

                // ---- 「設定」タブ ------------------------------------------------------
                ["Settings.Language"] = "言語",
                ["Settings.Language.Auto"] = "Windows に合わせる（{0}）",
                ["Settings.Mmd"] = "MMD の場所",
                ["Settings.Mmd.Find"] = "自動で探す",
                ["Settings.Mmd.Found"] = "見つかりました：{0}",
                ["Settings.Mmd.NothingNew"] = "新しい場所は見つかりませんでした。",
                ["Settings.Mmd.NotFound"] = "MMD が見つかりませんでした。\n\n「追加...」を押して、MikuMikuDance.exe のあるフォルダを選んでください。",
                ["Settings.Mmd.Pick"] = "MikuMikuDance.exe のあるフォルダを選択",
                ["Settings.Mmd.NotThere"] = "このフォルダに MikuMikuDance.exe はありません。",
                ["Settings.Assets"] = "素材フォルダ",
                ["Settings.Assets.Note"] = "（見つからないファイルを自動で検索します）",
                ["Settings.Assets.Pick"] = "素材のあるフォルダを選択（モデル、アクセサリ、エフェクト、音声、動画、画像）",
                ["Settings.Backups"] = "バックアップ",
                ["Settings.Backups.Note"] = "各プロジェクトと同じ場所の「{0}」フォルダに保存",
                ["Settings.Backups.None"] = "バックアップはまだありません。修正を適用すると自動で作成されます。",
                ["Settings.Backups.NoProjects"] = "先に「パスの修正」タブでプロジェクトを追加してください。",
                ["Settings.Undo"] = "前回の更新を元に戻す...",
                ["Settings.Undo.Nothing"] = "元に戻せる更新はありません。",
                ["Settings.Undo.Done"] = "更新前の状態に戻しました。",
                ["Settings.Cleanup"] = "バックアップを整理...",
                ["Cleanup.Title"] = "バックアップを整理",
                ["Cleanup.Intro"] = "どのバックアップを削除しますか？先に、MMD でプロジェクトが問題なく開けることを確認してください。",
                ["Cleanup.Older"] = "古いバックアップ",
                ["Cleanup.Older.Note"] = "{0} 件（{1}）を削除します。各プロジェクトの最新のバックアップは残します。",
                ["Cleanup.All"] = "前回の更新分を除くすべて",
                ["Cleanup.All.Note"] = "{0} 件（{1}）を削除します。前回の更新は元に戻せます。",
                ["Cleanup.None"] = "該当するものはありません。",
                ["Cleanup.Bin"] = "削除したバックアップはごみ箱に入ります。ネットワークドライブや USB メモリにはごみ箱がないため、完全に削除されます。",
                ["Cleanup.Go"] = "削除",
                ["Cleanup.Nothing"] = "整理できるバックアップはありません。残っているのは、前回の更新を元に戻すために必要なものだけです。",
                ["Cleanup.NotesUnreadable"] = "バックアップは削除していません。前回の更新の記録を読み取れず、元に戻すために必要なバックアップを判別できません。しばらくしてから、または次の更新後に、もう一度お試しください。",
                ["Cleanup.NoProjects"] = "先に「パスの修正」タブでプロジェクトを追加してください。同じフォルダにあるバックアップを探します。",
                ["Log.Cleanup"] = "古いバックアップを {0} 件削除しました（{1}）。",
                ["Log.Cleanup.Failed"] = "{0} 件のバックアップを削除できませんでした。ほかのソフトで使用中の可能性があります。",
                ["Settings.OpenBackups"] = "バックアップフォルダを開く",
                ["Settings.Credits"] = "MMD Credit Manager",
                ["Settings.Credits.None"] = "（未設定）",
                ["Settings.Credits.Choose"] = "フォルダを選択...",
                ["Settings.Credits.Update"] = "データベースを今すぐ更新...",
                ["Settings.Credits.Mode"] = "データベースの更新方法：",
                ["Settings.Credits.Note"] = "「{0}」は、置き換わった項目だけを削除します",
                ["Settings.Credits.Pick"] = "MMD Credit Manager のあるフォルダを選択",
                ["Settings.Restore"] = "予期せず終了したとき、次回の起動時に作業の復元を確認する",
                ["Settings.Sound"] = "検索や更新が終わったら音を鳴らす",
                ["Settings.CheckUpdates"] = "起動時に新しいバージョンを確認する",
                ["Settings.Questions"] = "操作の前に確認する：",
                ["Settings.Advanced"] = "詳細設定",
                ["Settings.CodePage"] = "MMD で使う文字",
                ["Settings.CodePage.Auto"] = "自動（{0}）",
                ["Settings.CodePage.Reload"] = "変更するとプロジェクトを読み込み直します。ファイル名の表示が変わることがあります。",
                ["CodePage.932"] = "日本語",
                ["CodePage.936"] = "中国語（簡体字）",
                ["CodePage.950"] = "中国語（繁体字）",
                ["CodePage.949"] = "韓国語",
                ["CodePage.1252"] = "西ヨーロッパ言語",
                ["CodePage.Other"] = "コードページ {0}",

                // ---- バージョン情報 ----------------------------------------------------
                ["About.Version"] = "バージョン {0}",
                ["About.Author"] = "作者：{0}",
                ["About.Licence"] = "ライセンス：{0}",
                ["About.ProjectPage"] = "プロジェクトページ",
                ["About.CheckUpdates"] = "更新を確認",
                ["About.UpToDate"] = "最新バージョンです。",
                ["About.NewVersion"] = "新しいバージョン {0} があります。ダウンロードページを開きますか？",
                ["About.NewVersion.Note"] = "新しいバージョン {0} があります。「ヘルプ」の「バージョン情報」からダウンロードできます。",
                ["About.CheckFailed"] = "更新を確認できませんでした。インターネット接続を確認して、もう一度お試しください。",
                ["About.Credits"] = "ファイル形式の理解にあたり、次の作者の方々が公開された成果を参考にしました。ありがとうございます。コードは使用していません。",

                // ---- 不具合の報告 ------------------------------------------------------
                ["Report.OpenForm"] = "報告フォームを開く",
                ["Report.CopyVersions"] = "バージョン情報をコピー",
                ["Report.CopyLog"] = "ログをコピー",
                ["Report.VersionsCopied"] = "バージョン情報をコピーしました。フォームの「バージョン」に貼り付けてください。",
                ["Report.LogCopied"] = "ログをコピーしました。フォームの「ログ」に貼り付けてください。",
                ["Report.NotCopied"] = "コピーできませんでした。もう一度お試しください。",
                ["Tip.Report.OpenForm"] = "ブラウザで開きます。",
                ["Tip.Report.CopyVersions"] = "このソフト、MMD、MikuMikuEffect、Windows のバージョンです。",
                ["Tip.Report.CopyLog"] = "起動してからの操作の記録です。",

                // ---- ツールチップ ------------------------------------------------------
                ["Tip.Projects.Type"] = "PMM は MMD のプロジェクト、EMM はそのエフェクト設定ファイルです。",
                ["Tip.Files.Status"] = "見つからない：元の場所にありません。修正済み：新しい場所を設定済みです。要選択：同じ名前のファイルが複数あります。適用不可：新しい場所を使えません。",
                ["Tip.Files.Kind"] = "モデル、アクセサリ、エフェクト、音声、動画、画像のいずれかです。フォルダは .mcmp ファイルで使われているものです。",
                ["Tip.Files.Old"] = "プロジェクトに保存されている場所です。",
                ["Tip.Files.Used"] = "このファイルを使っている箇所の数です。1 回の修正ですべて更新されます。",
                ["Tip.Fix.AddFiles"] = "プロジェクトを追加します。Ctrl または Shift で複数選択できます。同じ名前のエフェクト設定ファイルも追加されます。",
                ["Tip.Fix.AddFolder"] = "選んだフォルダとサブフォルダにあるプロジェクトをすべて追加します。",
                ["Tip.Fix.Remove"] = "選んだプロジェクトを一覧から外します。Ctrl または Shift で複数選択、Ctrl+A ですべて選択できます。ファイルは削除されません。",
                ["Tip.Fix.Reload"] = "変更されたプロジェクトを読み込み直し、追加したフォルダにある新しいプロジェクトも一覧に加えます。",
                ["Tip.Fix.Find"] = "ファイル名の一部を入力してください。",
                ["Tip.Fix.Locate"] = "選んだファイルやフォルダの現在の場所を指定します。",
                ["Tip.Fix.SearchMine"] = "見つからないファイルやフォルダを、素材フォルダから名前で探します。",
                ["Tip.Fix.SearchOther"] = "見つからないファイルやフォルダを、選んだフォルダから名前で探します。",
                ["Tip.Fix.Clear"] = "選んだファイルやフォルダの修正を取り消します。",
                ["Tip.Fix.Credits.Database"] = "修正の適用と一緒に、MMD Credit Manager のデータベースにある場所も更新します。ほかの内容は変わりません。更新するのは登録済みの素材だけです。更新方法は「設定」で選べます。",
                ["Tip.Fix.Credits.Projects"] = "修正の適用と一緒に、一覧の .mcmp ファイルにあるフォルダの場所も更新します。ほかの内容は変わりません。",
                ["Tip.Fix.Credits.AddFiles"] = ".mcmp ファイルを追加します。Ctrl または Shift で複数選択できます。",
                ["Tip.Fix.Credits.AddFolder"] = "選んだフォルダとサブフォルダにある .mcmp ファイルをすべて追加します。",
                ["Tip.Fix.Credits.Remove"] = "選んだファイルを一覧から外します。ファイルは削除されません。",
                ["Tip.Fix.Preview"] = "保存する前に、変更内容をすべて確認できます。",
                ["Tip.Fix.Apply"] = "新しい場所をプロジェクトに保存します。先にバックアップを作成します。",
                ["Tip.Rules.On"] = "チェックを外すと、このルールを一時的に止めます。",
                ["Tip.Rules.Folders"] = "元のフォルダにあったファイルを、新しいフォルダから探します。",
                ["Tip.Rules.Fixed"] = "今回、このルールで修正したファイルの数です。",
                ["Tip.Rules.Remember"] = "このルールを次回も使います。今回だけ使う場合は、チェックを外してください。",
                ["Tip.Rules.Delete"] = "選んだルールを削除します。修正済みのファイルはそのまま残ります。",
                ["Tip.Rules.TryAll"] = "まだ見つからないファイルに、有効なルールをもう一度試します。",
                ["Tip.Settings.Mmd"] = "MMD のフォルダ内にある素材を探すために使います。通常は自動で見つかります。",
                ["Tip.Settings.Assets"] = "モデル、アクセサリ、エフェクト、音声、動画、画像を置いているフォルダです。",
                ["Tip.Settings.Cleanup"] = "不要なバックアップを削除します。範囲を選べます。",
                ["Tip.Settings.OpenBackups"] = "バックアップフォルダが複数ある場合は、メニューから選べます。",
                ["Tip.Settings.Credits"] = "MMD Credit Manager は素材をフォルダの場所で区別します。移動後に場所を更新すると、入力済みの内容が引き続き表示されます。",
                ["Tip.Settings.Credits.Update"] = "先に更新内容を表示し、更新方法を選べます。確認するまで変更しません。",
                ["Tip.Settings.Credits.Mode"] = "「パスの修正」タブで「{0}」にチェックを付けたときに使われます。",
                ["Tip.Settings.CheckUpdates"] = "最新のバージョン番号だけを問い合わせます。個人情報やファイルの情報は送信しません。",
                ["Tip.Settings.CodePage"] = "通常は「自動」のままで問題ありません。Locale Emulator などで MMD を起動している場合だけ変更してください。",
                ["Tip.About.CheckUpdates"] = "最新のバージョン番号だけを問い合わせます。",

                // ---- ヘルプ ------------------------------------------------------------
                ["Help.Topics"] = "トピック",
                ["Help.QuickStart.Title"] = "はじめに",
                ["Help.QuickStart.Text"] =
                    "素材を移動したら、MMD でファイルが見つからなくなった？次の手順で直せます。\n" +
                    "\n" +
                    "1. 最初に「設定」で MMD の場所を確認し、素材フォルダを登録します。登録は一度だけで、見つからないファイルは自動で検索されます。\n" +
                    "2. 「ファイルを追加」を押して、プロジェクト（.pmm）を選びます。エフェクト設定ファイル（.emm）も一緒に追加されます。\n" +
                    "3. まだ見つからないファイルや、自動で修正された場所が正しくないファイルがあれば、選んで「場所を指定」を押して、現在の場所を選びます。1 つずつ指定したくないときは、「素材フォルダを検索」を押してください。\n" +
                    "4. 一緒に移動したファイルは、自動で修正されます。\n" +
                    "5. 「修正を適用」を押してから、MMD でプロジェクトを開けば完了です。\n" +
                    "\n" +
                    "【ヒント】\n" +
                    "  - 先に MMD を閉じてください。あとから MMD で保存すると、修正が上書きされます。\n" +
                    "  - 適用する前に「プレビュー」で変更内容を確認できます。\n" +
                    "  - バックアップは自動で作成されます。元に戻すには、「設定」の「前回の更新を元に戻す」を押します。",

                ["Help.Marks.Title"] = "マークの意味",
                ["Help.Marks.Text"] =
                    "見つからない\n    元の場所にありません。新しい場所の指定が必要です。\n\n" +
                    "修正済み\n    新しい場所を設定しました。「修正を適用」を押すと保存されます。\n\n" +
                    "ルールで修正\n    移動ルールで自動的に修正されました。\n\n" +
                    "検索で修正\n    素材フォルダから名前で見つかりました。\n\n" +
                    "要選択\n    同じ名前のファイルが複数あります。ダブルクリックして選んでください。\n\n" +
                    "適用不可\n    新しい場所を使えません。行にマウスを合わせると、理由と対処方法が表示されます。\n\n" +
                    "確認不可\n    先に「設定」で MMD の場所を指定してください。ネットワーク上の場所にあるファイルは開きません。\n\n" +
                    "オフ\n    プロジェクトでオフになっている音声、動画、画像です。対処は不要です。\n\n" +
                    "正常\n    ファイルは正しい場所にあります。対処は不要です。",

                ["Help.Rules.Title"] = "移動ルールと例",
                ["Help.Rules.Text"] =
                    "【移動ルールとは】\n" +
                    "フォルダを移動すると、中のファイルもすべて一緒に移動します。そのうち 1 つの場所を指定すれば、残りのファイルの場所もわかります。この対応関係が「移動ルール」です。通常は自動で作成されます。「移動ルール」タブで手動でも追加できます。\n" +
                    "\n" +
                    "【ルールのしくみ】\n" +
                    "元の場所と新しい場所を比べて、異なる部分がルールになります。\n" +
                    "\n" +
                    "    元の場所：    C:\\Old    \\Effects\\ikClut\\ikClut.x\n" +
                    "    新しい場所：  E:\\MMD    \\Effects\\ikClut\\ikClut.x\n" +
                    "                  異なる    同じ\n" +
                    "\n" +
                    "    ルール：      C:\\Old  →  E:\\MMD\n" +
                    "\n" +
                    "【違うファイルに変わることはない？】\n" +
                    "ありません。修正するのは見つからないファイルだけで、新しい場所に実際にファイルがある場合に限ります。\n" +
                    "\n" +
                    "【例 1：フォルダごと移動した】\n" +
                    "C:\\Old\\Effects を E:\\MMD\\Effects に移動。\n" +
                    "エフェクトの場所を 1 つ指定すれば、ほかも修正されます。\n" +
                    "\n" +
                    "【例 2：ドライブ文字が変わった】\n" +
                    "外付けドライブが F: から G: に変わった。\n" +
                    "ファイルの場所を 1 つ指定すれば、ドライブ内の素材がすべて修正されます。\n" +
                    "\n" +
                    "【例 3：上のフォルダの名前を変えた】\n" +
                    "C:\\Old\\Models\\Miku を E:\\MMD\\Characters\\Miku に移動。\n" +
                    "miku.pmx の場所を指定すると、次のルールができます。\n" +
                    "    C:\\Old\\Models  →  E:\\MMD\\Characters\n" +
                    "ほかのモデルも修正されます。C:\\Old\\Effects のエフェクトは対象外なので、そちらも 1 つ指定してください。\n" +
                    "\n" +
                    "【例 4：ファイル名を変えた】\n" +
                    "C:\\Old\\stage.x を E:\\MMD\\Stages\\stage_v2.x に変更。\n" +
                    "ルールはこのファイルだけに適用され、一覧には「（このファイルのみ）」と表示されます。\n" +
                    "\n" +
                    "【例 5：別々の場所に移動した】\n" +
                    "モデルとエフェクトを別の場所に移動した場合は、それぞれ 1 つずつ指定してください。ルールが 2 つできます。\n" +
                    "\n" +
                    "【まだ見つからないファイルがある？】\n" +
                    "別の場所に移動した可能性があります。もう 1 つ場所を指定するか、「素材フォルダを検索」を押してください。\n" +
                    "\n" +
                    "【ルールの停止、削除、保存】\n" +
                    "「移動ルール」タブで「有効」のチェックを外すと停止します。ルールは自動で保存され、次回も使えます。今回だけ使うルールは、「保存」のチェックを外してください。\n" +
                    "停止や削除をしても、修正済みのファイルはそのまま残ります。取り消すには「修正を取り消す」を押してください。",

                ["Help.Search.Title"] = "素材フォルダの検索",
                ["Help.Search.Text"] =
                    "1 つずつ指定するのが面倒なときは、「設定」で素材フォルダを追加してください。\n" +
                    "\n" +
                    "プロジェクトを追加したときや「素材フォルダを検索」を押したときに、見つからないファイルを名前で探します。素材が変更されることはありません。\n" +
                    "\n" +
                    "【同じ名前のファイルが複数あるときは？】\n" +
                    "フォルダ名が最も近いファイルを選びます。\n" +
                    "\n" +
                    "    元の場所    C:\\Old\\Shaders\\full.fx\n" +
                    "    候補        E:\\MMD\\Effects\\Shaders\\full.fx    こちらを選択：同じ Shaders フォルダ\n" +
                    "                E:\\MMD\\Effects\\ray\\full.fx\n" +
                    "\n" +
                    "判断できない場合は「要選択」と表示されます。ダブルクリックして選んでください。\n" +
                    "\n" +
                    "【検索でもルールができる】\n" +
                    "見つかったファイルからも移動ルールが作られ、一緒に移動したファイルが修正されます。\n" +
                    "\n" +
                    "【一度だけ検索したいときは】\n" +
                    "「別のフォルダを検索」を押し、今後も検索するか聞かれたら「いいえ」を選びます。\n" +
                    "\n" +
                    "素材が多いと時間がかかることがあります。いつでもキャンセルできます。",

                ["Help.Messages.Title"] = "メッセージと対処方法",
                ["Help.Messages.Text"] = "どのメッセージにも、ファイルが変更されたかどうかと対処方法が書かれています。",

                ["Help.Backups.Title"] = "バックアップと元に戻す方法",
                ["Help.Backups.Text"] =
                    "更新する前に、プロジェクトと同じ場所の「_MmdPathUpdater_backup」フォルダへ自動でコピーします。日時ごとに分かれています。\n" +
                    "\n" +
                    "【元に戻すには？】\n" +
                    "「設定」の「前回の更新を元に戻す」を押します。バックアップフォルダから自分でコピーしてもかまいません。\n" +
                    "\n" +
                    "【バックアップは削除してもいい？】\n" +
                    "MMD で問題なく開けることを確認したら、「設定」の「バックアップを整理」で削除できます。ソフトが自動で削除することはなく、前回の更新を元に戻すために必要なものは残ります。\n" +
                    "\n" +
                    "【更新中にパソコンが止まったら？】\n" +
                    "プロジェクトが途中まで保存された状態になることはありません。次回の起動時に、更新を続けるか元に戻すかを選べます。\n" +
                    "\n" +
                    "【ファイルが壊れていないか確認するには？】\n" +
                    "ファイルの場所以外が変わっていないことを、ソフトが自動で確認します。問題があれば元に戻します。",

                ["Help.Credits.Title"] = "MMD Credit Manager",
                ["Help.Credits.Text"] =
                    "MMD Credit Manager は素材をフォルダの場所で区別するため、フォルダを移動すると、入力した内容（作者、入手元など）が表示されなくなります。このソフトで、プロジェクトと一緒に更新できます。\n" +
                    "\n" +
                    "【更新するには？】\n" +
                    "「パスの修正」タブの下で、更新するものにチェックを付けます。以後、「修正を適用」を押すたびに一緒に更新されます。この部分は MMD Credit Manager を使っている場合だけ表示されます。表示されないときは、「設定」でフォルダを選んでください。\n" +
                    "- データベースを更新：すべての素材を登録したデータベースを更新します。先に MMD Credit Manager のフォルダを設定してください。\n" +
                    "- .mcmp ファイルを更新：最初からチェックが付いています。プロジェクトと同じフォルダの .mcmp ファイルは自動で追加されます。ほかのファイルも追加できます。\n" +
                    "変わるのは場所だけです。ほかの内容は変わりません。\n" +
                    "\n" +
                    "【「古い項目を残す」と「古い項目を削除」の違いは？】\n" +
                    "「設定」で選べます。どちらも新しい場所の項目を追加します。ほかの内容は変わりません。\n" +
                    "- 古い項目を残す：元の場所の項目も残します。\n" +
                    "- 古い項目を削除：置き換わった項目を削除します。\n" +
                    "フォルダが見つからない項目は削除しません。\n" +
                    "\n" +
                    "【プロジェクトは修正済みで、MMD Credit Manager が未更新の場合は？】\n" +
                    "修正を適用したときにチェックが付いていなかった場合、MMD Credit Manager のファイルは元の場所のままです。あとから更新できます。\n" +
                    "- データベース：「設定」の「データベースを今すぐ更新」を押します。\n" +
                    "- .mcmp ファイル：「.mcmp ファイルを更新」にチェックを付けてファイルを追加し、「修正を適用」を押します。\n" +
                    "プロジェクトのバックアップと比べて、移動先を調べます。終わるまでバックアップを残しておいてください。\n" +
                    "\n" +
                    "【フォルダが見つからない場合は？】\n" +
                    ".mcmp ファイルの見つからないフォルダは、見つからないファイルと一緒に表示されます。素材フォルダから自動で検索されます。場所の指定もできます。\n" +
                    "データベースに見つからないフォルダが多いときは、MMD Credit Manager で設定した MikuMikuDance フォルダを確認してください。MikuMikuDance.exe のあるフォルダが正しい設定です。\n" +
                    "\n" +
                    "【新しい素材がデータベースにない場合は？】\n" +
                    "このソフトが更新するのは、登録済みの素材だけです。新しい素材は MMD Credit Manager で登録してください。フォルダ、名前、種類、作者、ID（素材の入手元。sm、im、td で始まる番号など）のどれかが空欄だと登録できません。該当するものがない欄には、N/A などと入力してください。\n" +
                    "\n" +
                    "【元に戻すには？】\n" +
                    "「設定」の「前回の更新を元に戻す」を押します。その更新で変更したファイルが、一緒に元に戻ります。",

                ["Help.Limits.Title"] = "制限事項",
                ["Help.Limits.Text"] =
                    "- 対応しているのは MikuMikuDance（MMD）のプロジェクトだけです。MikuMikuMoving（MMM）や nanoem などの MMD 互換ソフトには、現在対応していません。\n" +
                    "- MMD 8 以前のプロジェクトには対応していません。先に MMD 9 で保存し直してください。\n" +
                    "- エフェクト設定ファイル（.emm）は、現行の MikuMikuEffect で保存したものに対応しています。\n" +
                    "- 更新するのはプロジェクトとエフェクト設定ファイル内の場所だけです。モデルやエフェクトの内部にある場所（テクスチャなど）は対象外です。\n" +
                    "- 場所の長さは、半角 255 文字、全角では約 127 文字までです。\n" +
                    "- MMD で読めない文字は使えません。たとえば、日本語環境でのハングルなどです。\n" +
                    "- 場所に ; または # が含まれていると、エフェクトを読み込めません。\n" +
                    "- ネットワーク上の場所（\\\\ で始まるもの）は、Windows がサインイン情報を送信することがあるため、開きません。使う場合は、先にドライブ文字を割り当ててください。\n" +
                    "- MMD での動作までは確認できません。MMD で開いて確かめるまで、バックアップを残しておいてください。\n" +
                    "- 以前から MMD に表示されていた警告は、修正後も表示されることがあります。",

                ["Help.Report.Title"] = "不具合の報告",
                ["Help.Report.Text"] =
                    "不具合やご要望は、報告フォームからお知らせください。2 分ほどで終わり、ログインは不要です。内容は公開されません。\n" +
                    "\n" +
                    "【原因を早く見つけるために（任意）】\n" +
                    "- バージョン情報をコピー：フォームの「バージョン」に貼り付けます。\n" +
                    "- ログをコピー：フォームの「ログ」に貼り付けます。プロジェクトの名前と場所が含まれます。\n" +
                    "\n" +
                    "【個人情報について】\n" +
                    "コピーした内容では、Windows のユーザー名が *** に置き換わります。ソフトが自動で送信することはありません。送信する前に内容を確認し、不要な部分は削除できます。",

                ["Help.About.Title"] = "バージョン情報",
                ["Help.About.Text"] =
                    "{0}\nバージョン {1}\n作者：{2}\nGitHub：{3}\nX（Twitter）：{4}\n" +
                    "\n" +
                    "素材を移動した後に、MMD プロジェクト内のファイルの場所を修正します。モデル、アクセサリ、エフェクト、音声、動画、画像に対応しています。\n" +
                    "\n" +
                    "MikuMikuDance は樋口優氏、MikuMikuEffect は舞力介入P 氏の作品です。本ソフトは非公式のツールで、両氏とは関係ありません。\n" +
                    "\n" +
                    "ソースコード、アーキテクチャ、画面デザイン、文書、翻訳は AI ツールが生成し、方針の決定、レビュー、テスト、リリースは {2} が担当しています。",

                // ---- 問題：1 文の説明と対処方法 ----------------------------------------
                ["Problem.OldFormat"] = "古い MMD で保存されたプロジェクトのため、読み込めません。",
                ["Problem.OldFormat.Do"] = "MMD 9 で保存し直してから、もう一度追加してください。",
                ["Problem.OldEffectFile"] = "古い MikuMikuEffect で保存されたエフェクト設定ファイルのため、読み込めません。",
                ["Problem.OldEffectFile.Do"] = "現行の MikuMikuEffect を入れた MMD でプロジェクトを保存し直してから、もう一度追加してください。",
                ["Problem.NotAProject"] = "MMD のプロジェクトでも、エフェクト設定ファイルでもありません。",
                ["Problem.NotAProject.Do"] = ".pmm または .emm のファイルを追加してください。",
                ["Problem.Unreadable"] = "ファイルが壊れているか、未対応の形式です。このファイルは変更しません。",
                ["Problem.Unreadable.Do"] = "MMD で保存し直してください。MMD で問題なく開ける場合は、ご報告ください。",
                ["Problem.FileMissing"] = "プロジェクトのファイルが移動または削除されています。",
                ["Problem.FileMissing.Do"] = "一覧から外して、現在の場所から追加し直してください。",

                ["Problem.NewFileMissing"] = "指定したファイルが見つからなくなりました。",
                ["Problem.NewFileMissing.Do"] = "もう一度、場所を指定してください。",
                ["Problem.PathTooLong"] = "場所が長すぎて、MMD で使えません。",
                ["Problem.PathTooLong.Do"] = "フォルダ名を短くするか階層を減らしてから、場所を指定し直してください。",
                ["Problem.UnsupportedCharacters"] = "このパソコンの MMD で読めない文字が含まれています：「{0}」",
                ["Problem.UnsupportedCharacters.Do"] = "フォルダ名かファイル名を変えてから、場所を指定し直してください。",
                ["Problem.CommentCharacters"] = "場所に ; または # が含まれているため、エフェクトを読み込めません。",
                ["Problem.CommentCharacters.Do"] = "フォルダ名かファイル名を変えてください。",

                ["Problem.NetworkPlace"] = "ネットワーク上の場所にあるため、開いていません。",
                ["Problem.NetworkPlace.Do"] = "先にエクスプローラーの「ネットワーク ドライブの割り当て」でドライブ文字を割り当て、そのドライブから選んでください。",

                ["Problem.FileInUse"] = "ほかのソフトが使用中のため、変更していません。",
                ["Problem.FileInUse.Do"] = "MMD を閉じてから、「再試行」を押してください。",
                ["Problem.NotAllowed"] = "保存が許可されていないため、変更していません。",
                ["Problem.NotAllowed.Do"] = "ファイルが読み取り専用でないことと、このフォルダに保存できることを確認してください。",
                ["Problem.DiskFull"] = "空き容量が足りないため、変更していません。",
                ["Problem.DiskFull.Do"] = "空き容量を増やしてから、「再試行」を押してください。",
                ["Problem.BackupFailed"] = "バックアップを作成できなかったため、変更していません。",
                ["Problem.BackupFailed.Do"] = "空き容量と、このフォルダに保存できることを確認してください。",
                ["Problem.ChangedOutside"] = "読み込んだ後にプロジェクトが変更されたため、上書きしていません。",
                ["Problem.ChangedOutside.Do"] = "「再読み込み」を押してから、もう一度お試しください。",
                ["Problem.SaveCheckFailed"] = "保存中に問題が発生したため、元のファイルに戻しました。",
                ["Problem.SaveCheckFailed.Do"] = "「再試行」を押してください。繰り返し発生する場合は、「詳細をコピー」を使ってご報告ください。",
                ["Problem.InternalCheck"] = "保存前の確認で異常が見つかったため、何も保存していません。",
                ["Problem.InternalCheck.Do"] = "「再読み込み」を押してから、もう一度お試しください。繰り返し発生する場合は、「詳細をコピー」を使ってご報告ください。",
                ["Problem.SaveFailed"] = "保存できなかったため、変更していません。",
                ["Problem.SaveFailed.Do"] = "ドライブが接続されていることを確認してから、「再試行」を押してください。",
                ["Problem.PutBackFailed"] = "保存中に問題が発生し、元のファイルに戻せませんでした。バックアップの場所：{0}",
                ["Problem.PutBackFailed.Do"] = "バックアップをプロジェクトの場所へコピーし、同じ名前で上書きしてください。",
                ["Problem.NotChecked"] = "保存後にファイルを確認できなかったため、そのままにしています。バックアップの場所：{0}",
                ["Problem.NotChecked.Do"] = "ファイルが開けるか確認してください。開けない場合は、バックアップを元のフォルダへコピーし、同じ名前で上書きしてください。",
                ["Problem.NotPutBackOnServer"] = "ネットワーク上の場所にあるため、元に戻していません。バックアップの場所：{0}",
                ["Problem.NotPutBackOnServer.Do"] = "バックアップを元のフォルダへコピーし、上書きしてください。",
                ["Problem.BackupMissing"] = "バックアップが見つからないため、変更していません。",
                ["Problem.BackupMissing.Do"] = "バックアップフォルダを移動した場合は、元の場所に戻してからもう一度お試しください。",

                ["Problem.MmdRunning"] = "MMD が起動しています。MMD でこのプロジェクトを保存すると、修正が上書きされます。",
                ["Problem.MmdRunning.Do"] = "先に MMD を閉じてください。",
                ["Problem.UnknownModelInEffects"] = "エフェクト設定ファイルに、プロジェクトにないモデルが含まれています。そのエフェクトは効かないことがあります。",
                ["Problem.UnknownModelInEffects.Do"] = "MMD でエフェクトを割り当て直してください。",
                ["Problem.StillMissing"] = "保存しました。見つからないファイルが {0} 件残っています。",
                ["Problem.StillMissing.Do"] = "ここで場所を指定するか、MMD で聞かれたときに選んでください。",

                ["Problem.Unexpected"] = "問題が発生したため、ソフトを終了します。プロジェクトは変更されていません。作業内容は次回のために保存しました。",
                ["Problem.Unexpected.Do"] = "ソフトをもう一度起動してください。",
            };
        }
    }
}
