[한국어](../../docs/02-systems/OFFLINE_AND_UNLOCK.md) · [English](../../docs-en/02-systems/OFFLINE_AND_UNLOCK.md) · [日本語](OFFLINE_AND_UNLOCK.md) · [简体中文](../../docs-zh-CN/02-systems/OFFLINE_AND_UNLOCK.md)

> このドキュメントは韓国語版の翻訳です。

# オフライン・サーバー終了迂回、全曲アンロック、出席ウィンドウ

コード: `Features/OfflineBypass.cs`、`Features/Unlock.cs`、`Features/AttendancePopup.cs`

## 1. 完全オフライン / サーバー終了迂回 (`Features/OfflineBypass.cs`)

ビルド `26218612`/`26455233`/`26945073` は 2 系統のネットワーク層を同時に持っています。
1. **リニューアル + BACKND パイプライン (`SixtarGate.Web.BackEnd*`, `SixtarGate`)** — 現在のビルドで実際に起動・テーブル・モード選択・リザルト画面を駆動する中核経路。
2. **レガシー独自 HTTP パイプライン (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`)** — `sxtg2 saver test` で検証された旧バージョンのオフライン迂回経路。

以前はメンテナンスポップアップとスコアアップロード 4 個だけを止めていたため、**BACKND サーバーやゲームサーバーが完全に停止またはオフラインの状態**では起動コルーチン (`DefaultBootLoader` → `SixtarGlobal.Initialize`) が `WaitUntil(() => Web.HasInitialized)` で無限待機したり `BackEndWebRequest.Exit()` でクライアントを終了させたりしていました。
`Features/OfflineBypass.cs` はリニューアル 45 フック (`UnitySession`/`BackEndChatServer.Connect*` 6 個含む) + Steam/FSForSteam 7 フック（Steam Cloud ローカルリダイレクト・DLC・言語） + レガシー (`sxtg2 saver test` 移植) 24 フック（計 76 個、すべて `il2cpp_dump/script.json` 基準 `ICF=1` 固有アドレス検証済み）により、サーバーと Steam オンラインサービスが完全に止まった状態でも起動 → タイトル → モード選択 → 選曲 → プレイ → リザルト画面（Arkk 報酬計算含む）の全区間が動作するよう迂回します。（v2.6.0 新規 10 フックおよび `Unlock` 3 フックはオフライン検証完了、**実機未確認**。）

### 1-1. リニューアル起動 & テーブル・アイテム初期化チェーン

```text
DefaultBootLoader.Start (Renewal_Boot)
  └─ SixtarGlobal.Initialize (WaitUntil HasInitialized)
       ├─ ClientDataProvider.InitializeModule (RVA 0x79B930)
       │    └─ Steam 未起動例外発生時、Finalizer が InitializeUnityEditor (RVA 0x79BDB0) フォールバック呼び出し
       ├─ BackEndWebRequest.InitializeModule (RVA 0x580210)
       │    └─ Prefix で Request/UserData/Shop/Ranking サブサービスを遅延生成、
       │       ローカル Users オブジェクト注入、_init = true、HasInitialized = true、
       │       LicenseRecoveryState = Ready 設定後にコルーチン (BACKND ログイン/メンテ/譜面/Exit) スキップ
       ├─ TableLoader.InitializeModule (RVA 0x7E3690)
       │    ├─ LoadCachedTable() でローカルキャッシュを先にロード
       │    └─ BackEndRequestService.GetTableVersions (RVA 0x57D1D0) Prefix が空リストを返却
       │         → リモートダウンロードスキップ → TableLoader.HasInitialized = true 完了
       │         → 以後 LoadTable(name) 呼び出し時にキャッシュになければビルトイン直列化アセット (SXGT_TextAsset) フォールバックを使用
       ├─ TrackLoader & ItemProvideModule
       │    └─ BackEndUserDataService.GetUnlockData (RVA 0x57F450) Prefix が空リストコールバックを呼び出し
       │         → loadedUnlockItems = true、ItemProvideModule.HasInitialized = true 完了
       └─ AchievementModule.InitializeModule (RVA 0x7995A0)
            └─ Steam 未起動時でも Finalizer が例外を握りつぶし HasInitialized = true を保証
```

### 1-2. リニューアル `SixtarGate.Web` / モード選択 / リザルト画面フック要約 (45 個、すべて `ICF=1`)

| 分類 | 対象メソッド | RVA | 動作要約 |
| --- | --- | --- | --- |
| 起動・メンテ | `BackEndWebRequest.InitializeModule` | `0x580210` | サブサービス生成後に `HasInitialized = true`、`LicenseRecoveryState = Ready` 即時完了 |
| 起動・メンテ | `BackEndWebRequest.Exit` | `0x580050` | BACKND エラーによる強制終了をブロック |
| 起動・メンテ | `BackEndWebRequest.ShowMaintenance` / `CheckMaintenanceStatus` | `0x581400` / `0x57FF10` | メンテナンス状態確認およびポップアップをブロック |
| 起動・メンテ | `BackEndMaintenance.Enter` / `Observe` | `0x55EFA0` / `0x55F1D0` | メンテナンス突入をブロックし `Observe` は `false` を返却 |
| ユーザー DB | `BackEndWebRequest.LoadUserData` / `UpdateUserData` (2 種) / `SaveUserProfile` | `0x5808A0` / `0x581A50` / `0x581910` / `0x5811E0` | ローカル `Users` インスタンスで即時成功コールバック |
| テーブル・ログイン | `BackEndRequestService.GetTableVersions` | `0x57D1D0` | 空のバージョン一覧を返却 → ローカルキャッシュ / 内蔵 `SXGT_TextAsset` テーブルを使用 |
| テーブル・ログイン | `BackEndRequestService.FetchServer` / `GetAttendanceEventTable` / `Login` | `0x57CEC0` / `0x57CF80` / `0x57D6C0` | サーバー照会なしで即時ローカル完了コールバック |
| ユーザーデータ | `BackEndUserDataService.GetUnlockData` | `0x57F450` | 空のアンロック一覧コールバック → `TrackLoader`・`ItemProvideModule` 待機解除 |
| ユーザーデータ | `BackEndUserDataService.GetUserArkk` / `RefreshUserData` / `RequestItemUnlock` / `GetAttendanceReward` / `RequestStartLicenseTest` | `0x57F550` / `0x57F8D0` / `0x57F950` / `0x57F3D0` / `0x57FAB0` | オフライン Arkk (`999999`) および即時成功コールバック |
| リザルト報酬 | `BackEndUserDataService.RequestTravelModeArkkRewards` | `0x57FAD0` | 内蔵 `TravelArkkRewardProvider(resultArgs).GetRewards()` でローカル Arkk 報酬を計算してコールバック伝達 (`ArkkRewardModule.FinishInitialize()` 完了保証) |
| ショップ | `BackEndShopService.RequestItemPurchase` | `0x57EDB0` | `success(true)` コールバック |
| ランキング・ライセンス | `BackEndRankingService.GetHighScoreList` / `GetRankingList` / `TravelRankingReadRequest.Start` | `0x561390` / `0x561590` / `0x577840` | 空のランキング結果を即時返却 (`TravelRankingQueryStatus.Success`) |
| ランキング・ライセンス | `BackEndRankingService.PostHighScoreData` / `SubmitTravelHighScore` / `TravelHighScoreRequest.Start` | `0x5623E0` / `0x562730` / `0x585C50` | サーバースコアアップロードをブロックしローカル 1 位 (`Confirmed`) コールバック |
| ランキング・ライセンス | `BackEndRankingService.GetUserLicenseLevel` / `PostClearLicense` | `0x561660` / `0x561C00` | ローカル `LicenseLevel` オブジェクトおよびタイムスタンプコールバック (`LicenseDataState.Ready` 保証) |
| モード選択・ポップアップ | `UpdateCheckController.Initialize` / `UpdateCheckPopup.OpenPopup` | `0x53F1A0` / `0x49A830` | モード選択進入時にサーバーバージョンチェックポップアップを出さず `VersionCheckPass = true` を設定 |
| モード選択・ポップアップ | `ServerMaintenanceNotice.Show` | `0x491C10` | メンテナンス告知ポップアップ (→ 終了) をブロック |
| マルチセッション | `UnitySessionLegacyConnector.Connect` / `ReqeustSessionPlayingCount` | `0x579BA0` / `0x57A510` | レガシーマルチセッションサーバー接続をスキップ (`false`, `0` 名) |
| マルチセッション | `BackEndChatServer.Initialize` / `Connect` / `ConnectLobby` / `ConnectPlay` / `UnitySessionModule.get_IsConnect` / `UnitySessionProcessor.InitailizeViewItem` | `0x55C9D0` / `0x55C640` / `0x55C0F0` / `0x55C370` / `0x601820` / `0x622780` | オフライン時のチャットサーバー初期化・接続試行 (`Connect*` 3 種は v2.6.0、実機未確認) およびセッション未接続返却 (`false`) でプレイ・リザルト遷移を保証 |
| Steam Cloud・DLC・言語 | `FSForSteam.InitializeSteamWorks` / `SteamApps.IsDlcInstalled` / `SteamUtils.get_SteamUILanguage` / `SteamRemoteStorage.(FileExists\|FileRead\|FileWrite\|FileDelete)` | `0x598A90` / `0x9556C0` / `0x95E920` / `0x95B4B0`·`0x95B570`·`0x95B830`·`0x95B3F0` | Steam 未起動・オフライン保存: Steam Cloud ファイルを `UserData\SixtarGateMod.OfflineSave\` 配下のローカルファイルへリダイレクト（v2.6.2 から実際にこの場所、パス・命名規則は下記 1-2a）、DLC 所持 `true`、UI 言語は OS UI 言語から `"koreana"`/`"japanese"`/`"english"` (v2.6.0、**実機未確認**) |
| Steam フォールバック | `ClientDataProvider.InitializeModule` / `AchievementModule.InitializeModule`·`ContainsAchievement`·`UnlockReqeustAchievement` | `0x79B930` / `0x7995A0` / `0x798930` / `0x799870` | Finalizer により Steam 未起動時は `InitializeUnityEditor()` へフォールバックし例外を無視 |

> **注意 (ICF の罠):** `NeedClientUpdatePopup.OpenPopup` と `ServerDisconnectedPopup.OpenPopup` は両方とも空の仮想メソッドアドレス `0x450BA0` (`ICF=5192`) に畳み込まれているため、絶対にパッチしません。上位呼び出し元の `UpdateCheckController.Initialize` (`0x53F1A0`) と `UpdateCheckPopup.OpenPopup` (`0x49A830`) で遮断します。

### 1-2a. Steam 未起動時のローカルセーブ規則 (`Managers/OfflineSaveStore.cs`, v2.6.2, 言語 v2.7.7)

- **いつ:** `SteamClient.IsValid == false`（Steam を起動せずに実行）のときのみ。Steam が起動していればオリジナル (Steam Cloud) をそのまま使います。初めてローカルへ切り替える際、`Latest.log` に `[OfflineBypass] Steam 미실행: Steam Cloud 저장을 로컬 '…'로 돌림` の 1 行を残します。
- **場所:** `{ゲーム}\UserData\SixtarGateMod.OfflineSave\`。v2.6.0 ではコードが誤って `{ゲーム}\OfflineSave\` に書いていたため、そのフォルダは**読み取り・存在確認・削除でのみ**補助的に参照します（新しい場所が優先、書き込みは新しい場所のみ — 非破壊）。
- **Steam Cloud とは別に保存:** Steam なしでプレイした記録 (`PlayRecordModule`・オプション・フラグ・テーブル・Travel ランキング) はローカルフォルダにのみ蓄積され、次に Steam を起動して実行したときは Steam Cloud 側のデータを使います。両者は統合しません。
- **日付別バックアップ (v2.11.59):** 内容が変わる書き込みの直前、ファイルごとに**その日の最初の変更直前の状態**を `{ゲーム}\UserData\SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\` に残します（同日の 2 回目以降の変更はスキップ、同じ内容の書き込みはバックアップもしない）。v2.11.60 からは**削除直前**にも同じ規則で残します（新しい場所になければ古い場所のファイル） — 「消して書き直す」で初期化されても消す前の内容が残ります。日付フォルダは最新 7 個のみ保持し、別名のフォルダ・ファイルには触れません。アトミック置換は書き込み途中で切れても壊れないようにするだけで、ゲームが誤った値を正常に書き込んでしまうとオフラインでは戻す先 (Steam Cloud) がないため追加しました。**戻し方:** ゲームを終了し、望む日付フォルダのファイルを `SixtarGateMod.OfflineSave\` へコピーします。バックアップ失敗（ディスク・権限）がセーブ書き込みを止めることはありません。
- **命名規則:** サブパス (`/`・`\`) は `_` に展開し `.`/`..` 区間があれば拒否（保存フォルダ外に出ない）。Windows 禁止文字は `_`、末尾のドット・空白は `_`（Windows が削って `a.` と `a` が同一ファイルになるのを防止）、`CON`・`NUL.txt` のようなデバイス名は先頭に `_`、180 文字を超えると先頭部分 + FNV-1a ハッシュ。書き込みは `AtomicFile`（一時ファイル → ディスクフラッシュ → 置換、共有違反時は最大 4 回再試行, v2.6.8）、読み取りは共有モード (`FileShare.ReadWrite | Delete`)。新しい場所に**同じ内容が既にあれば書き込みません** (v2.8.2): ゲーム `FlagModule.Set` は値が同じか見ずにフラグごとに `FileWrite` を呼ぶため、Steam がないと曲確定・案内確認のような反復保存ごとにメインスレッドで一時ファイル書き込み・フラッシュ・置換が起きていました。古い場所にだけ同じ内容がある場合は新しい場所へ移して書きます。
- **削除 (v2.10.6):** 両方の場所を消します。共有違反・ロックなら書き込みと同じ間隔 (25・50・75ms) で再試行し (`AtomicFile.DeleteWithRetry`)、片方が最終的に失敗しても**もう片方は最後まで消してから**失敗を通知します。以前は新しい場所の削除が例外で終わると古い場所に触れなかったため、消したセーブが古い場所の補助読み取りで復活することがありました。
- **言語:** ゲーム (`DefaultBootLoader.GetSystemLanguage`・`SetFirstUserOption`, `ManagerBoot.Start`) は Steam UI 言語を `"koreana"`・`"japanese"` とのみ比較し、残りは英語として扱います（ビルド `26945073` 機械語確認）。そのため OS UI 言語が韓国語なら `"koreana"`、日本語なら `"japanese"`、それ以外は `"english"` を返します（v2.6.0 は常に `"english"` だったため韓国語 PC の初回起動言語が英語になっていた）。OS UI 言語は Windows `GetUserDefaultUILanguage`（LANGID の主言語 `0x12` 韓国語・`0x11` 日本語）で読みます。MelonLoader の .NET ランタイムは `System.Globalization.Invariant=true` (`MelonLoader\net6\MelonLoader.runtimeconfig.json`) のため `CultureInfo.CurrentUICulture` が常にインバリアントカルチャ（名前 `""`）となり、カルチャだけ見ていた v2.6.2~v2.7.6 は実際には依然として常に `"english"` でした (v2.7.7 修正)。LANGID が読めないときだけカルチャ名を見ます。
- **フックしていないもの:** ゲームが直接呼ぶ `SteamRemoteStorage` メンバーは上記 4 つと `FSForSteam` の `Files`・`QuotaBytes`・`QuotaRemainingBytes` (`DeleteAllCloudFiles`・保存容量照会) だけです。Steam がなければこの 3 つはオリジナルで例外終了して何も消さないためそのままにしています。

### 1-3. レガシー `sxtg2 saver test` 移植フック要約 (24 個、すべて `ICF=1`)

| 対象型 | メソッド | RVA | 動作要約 |
| --- | --- | --- | --- |
| `ManagerWebRequest` | `CommonErrorAction` | `0x59D560` | エラーオーバーレイ非表示および空コルーチン返却 |
| `ManagerWebRequest` | `FetchServer` / `CheckServerConnection` / `GetRemoteVersion` | `0x59D5F0` / `0x59D430` / `0x59E060` | サーバー接続・バージョン (`207`) 即時成功コールバック |
| `ManagerWebRequest` | `GetUnlockData` / `RefreshRequest` / `RequestItemUnlock` | `0x59E570` / `0x59EC40` / `0x59EF80` | `ItemHelper.Instance.InitializeUnlockData(空リスト)` 呼び出しおよび成功コールバック |
| `ManagerWebRequest` | `GetUserArkk` / `RequestTravelModeArkkRewards` | `0x59E690` / `0x59F690` | オフライン Arkk (`999999`) および空報酬リストコールバック |
| `ManagerWebRequest` | `GetAttendanceEventTable` / `GetAttendanceReward` / `GetNewsList` | `0x59D770` / `0x59DA40` / `0x59DD80` | 出席・ニュース空レスポンスコールバック |
| `ManagerWebRequest` | `GetUserLicenseLevel` / `GetUnityQuestProcess` / `GetUnityQuestServer` | `0x59E800` / `0x59E1A0` / `0x59E440` | 基本ライセンス・Unity Quest ダミーレスポンスコールバック |
| `ManagerWebRequest` | `PostHighScoreData` / `GetHighScoreList` | `0x59E970` / `0x59DC80` | レガシースコア送信ブロック (`onComplete(1)`) および空 `ScoreList` 返却 |
| `UpdateChecker` | `Check` | `0x70A1F0` | `checkedFlag = true`、`isUpdateChecked = true`、オブジェクト非アクティブ化後に `onLatestVersion` 呼び出し |
| `UserAccountModule` | `CheckTutorial` / `LoadFavorites` | `0x5B2440` / `0x5B3080` | チュートリアル強制進入スキップ (`false`) およびお気に入り読み込み失敗時に空 `SXGT_Favorites` 返却 (Finalizer) |
| `ItemHelper` | `LoadUnlockCache` / `CheckItemsUnlock` / `CheckOwnedState` (2 種) | `0x59A390` / `0x5996D0` / `0x599CA0` / `0x599DD0` | 空アンロックキャッシュ返却および所持確認 `true` 返却 |

---

## 2. 全曲 & DLC アンロック (`Features/Unlock.cs` + `Features/OfflineBypass.cs`)

楽曲・DLC・アイテムのアンロック確認はすべてローカルで `true` を返します。

| 対象 | RVA | 本来の確認 |
| --- | --- | --- |
| `ItemUnlockChecker.IsUnlocked(hash)` | `0x7A4EA0` | 空文字なら true、`DLC` が入れば `SteamApps.IsDlcInstalled`、それ以外は `ItemProvider.IsOwned` |
| `ItemUnlockChecker.IsDLCUnlocked(hash)` | `0x7A4DE0` | `DLCHashMap` から Steam AppID を探して `IsDlcInstalled` |
| `ItemProvideModule.GetItems` | `0x7B6C10` | リニューアルアイテム一覧 (`SixtarItemData.IsOwned = true` 一括設定、v2.6.0 **実機未確認**) |
| `ItemProvideModule.IsOwned(itemID)` | `0x7B7050` | リニューアル所持アイテム |
| `ContentsCheckerForSteam.IsContentOwned` | `0x595520` | Steam DLC・パック所持状況 (v2.6.0 **実機未確認**) |
| `Il2Cpp.TrackData.IsOwned` | `0x45E650` | 旧バージョントラック |
| `TrackLoader.TrackData.IsOwned` (getter) | `0x7F56A0` | リニューアルトラック |
| `TrackLoader.FindHideTracks` | `0x7F58A0` | 条件付き隠し曲の露出 (v2.6.0 **実機未確認**) |
| `ItemHelper.CheckOwnedState(string / ICollectable)` | `0x599CA0` / `0x599DD0` | レガシーインベントリ所持アイテム |

スタンバイのスキン一覧もこの確認を通ります (`MultipleOperationsOption.UseUnlockFilter` → `IItemChecker.IsUnlocked`)。そのため WACCA・KALPA スキンは購入前にも一覧に表示されます。

---

## 3. 出席報酬ウィンドウ (`SkipAttendancePopup`、デフォルト 1)

- 診断用 Postfix（コルーチンが state 3 を通らず終了したか確認）も状態読み取りを `try` で囲みます (v2.6.6)。以前はアップデートで状態フィールドアクセサがずれると例外がゲームコルーチン (`MoveNext`) へ漏れることがありました。

```text
AttendanceController.Initialize (RVA 0x527920) → <WaitUpdateCheck>d__6 コルーチン
(下の state は MoveNext が引き継ぐときの __1__state 値、2026-12-12 MoveNext 0x53EC40 逆アセンブルで再確認)
  state 0: アップデート確認待機
  state 1: IRequestService で出席表を要求 → WaitUntil(loadedTable) → state 2
  state 2: _attendanceTableData(+0x30) が null なら _loadingAttendanceData = null 後に終了 (state -1、ポップアップなし)
           そうでなければ IUserDataService で本日の報酬を要求 → WaitUntil(loadedAttendanceReward) → state 3
  state 3: _loadingAttendanceData = null
           報酬を受け取れるなら Debug.Log("receivable attendance reward!!!")
           + PopupModule.OpenPopup<AttendanceRewardPopup>
```

`MoveNext` (RVA `0x53EC40`、ICF なし) Prefix で state 3 のときだけオリジナル通りに整理 (`state = -1`, `_loadingAttendanceData = null`) して終了します。
- データは残っているためゲームの `OpenAttendancePopup` (RVA `0x5279C0`) はそのまま動作します。
- サーバーへは何も送りません。報酬は受け取っていない状態のまま残ります。
- `<WaitUpdateCheck>b__7` は別の関数とアドレスを共有しているためパッチしません。
- **`BlockSave=1` (サーバーブロック) のとき:** `OfflineBypass` の `BackEndRequestService.GetAttendanceEventTable` パッチが出席表コールバックに null を渡すため、ゲームコルーチンが state 2 でポップアップなしに終了し、上の Prefix (state 3) は実行されません。このときのログは `[Attendance] 출석표가 없어 게임이 출석 확인을 팝업 없이 끝냄 …`（通常メッセージ）です。v2.6.0~v2.11.49 はこの正常終了を `… state 3을 거치지 않고 종료 … 게임 업데이트로 상태 머신 번호가 바뀌었을 수 있음` **警告として誤出力していました**（ゲームを起動するたびの誤警報）。v2.11.50 からは出席表を受け取ったにもかかわらず state 3 を通らなかったときだけこの警告が出ます。
- 実機確認: ログ `[Attendance] 출석 보상 팝업 자동 표시를 건너뜀 (SkipAttendancePopup=1)` — 出席表が来る場合 (`BlockSave=0`) にのみ出力されます。
