[한국어](../../docs/03-development/HANDOVER_NOTES.md) · [English](../../docs-en/03-development/HANDOVER_NOTES.md) · [日本語](HANDOVER_NOTES.md) · [简体中文](../../docs-zh-CN/03-development/HANDOVER_NOTES.md)

> このドキュメントは韓国語版の翻訳です。

# 詳細技術ノート & 調査アーカイブ

`AGENTS.md` を簡潔に保つため分離した詳細技術記録です。

## 1. Steam Build 26455233 互換性点検 (2026-11-07)

- `global-metadata.dat` は 2026-10-28 のままで、`GameAssembly.dll` とアセット (`infinitia_assets_all_*`、banner/icon/select/session/thumbnail バンドル、`Previews.bank`、`catalog.json`) のみ変更。
- アップデート前 `cpp2il_out` と新出力の型・フィールド（オフセット含む）・メソッドシグネチャ・RVA 183,159 項目の差分 0、`slices/` 425 個の関数バイト同一。
- ビルド `26455233` でも `AGENTS.md` の RVA がそのまま有効であり、`cpp2il_out` を共用基準として使用。

## 2. UnitySession コネクタ欠落原因および解決 (2026-11-07)

- オフライン起動は BACKND 初期化をスキップするため `Backend` 内部静的状態（フィールド `0x30`）が null → `UnitySessionModule.<WaitInitialize>d__6` で `BackEndChatServer.Initialize` → `Backend.GetBackndChatSettings` NRE (`Player.log`) → `UnitySessionModule.Initialize`（IConnector 等のプロバイダ登録）が中断され `GetProvider<IConnector>()` が null。
- 結果として `get_IsConnect` (RVA `0x601820`)、`Ingame.UnitySessionProcessor.InitailizeViewItem` (RVA `0x622780`)、終了コールバック `SixtarGlobal.<>c.<GotoPlayScene>b__54_2` で NRE 発生。
- **根本対応:** `BackEndChatServer.Initialize` (RVA `0x55C9D0`) Prefix でオフライン (`BlockServerUpload`) のときスキップすれば `<WaitInitialize>` が `UnitySessionModule.Initialize` まで正常進行しプロバイダが登録される。
- **安全網:** `UnitySessionModule.get_IsConnect` Prefix（コネクタが null なら false）、`Ingame.UnitySessionProcessor.InitailizeViewItem` Prefix（コネクタが null なら `Destroy(gameObject)`）。

## 3. スキン構成 & エイプリルフール調査 (2026-10-30)

- **スキン構成 (`sharedassets0.assets` UnityPy 解析):**
  - ギア 22 個、ノーツ 11 個 (`GearSkin`/`NoteSkin`、`MultipleOperationsOption`)。
  - 同名ペア: `default`, `fkns`, `gothic`, `pianist`, `stellar`, `voyager`, `reincarnationOfKalpa`, `cosmicSymphony`。WACCA ギア 4 個 (`WaccaLily`/`LilyR`/`Reverse`/`S`) ↔ ノーツ `wacca`。
  - `button01_*` は隠しノーツスキンではなくギア両側のキーボタンスプライト。
- **ゲーム内蔵 `NoteShake` オプション（NoteSway 未移植理由）:**
  - `NoteObject.GetPosX`/`set_HeadPosition` (RVA `0x67EC40`/`0x67F470`) が `NoteShake` オプション (`0 = Enable / 1 = Disable`) オン時に判定線距離ベースのサイン波 x オフセットを適用。日付制限なし。
- **2023 エイプリルフールイベント（「ラミの反乱」）:**
  - 現在のビルドには落書き風モードセレクトテーマが存在しない（ModeSelect は Default/2021Xmas/CrossingDelta/FlowerAndDestiny/Touhou01/LuminousAndDarkness/Wacca/kalpa のみ）。イベント曲 `It's RAMIx` バンドル (`itsramix_assets_all_*.bundle`) のみ残存。

## 4. レガシーオフラインフック 24 個を維持する理由 (2026-11-15)

- `tools/version_diff/xrefs.py` 静的呼び出し解析の結果、`ManagerWebRequest` は主に旧バージョンマネージャ (`RhythmGame.*.Manager*`) が呼ぶものの、`UserAccountModule.SetFlag` はリニューアル `StarlightUnlocker`・`ManagerPlay` からも、`ItemHelper.CheckOwnedState` はグローバル `TrackData.IsOwned/IsVisible` からも呼ばれる。
- レガシーとリニューアルが混在しており静的に「呼ばれない」と保証できないため維持。

## 5. `[CriticalPatch]` (23 個) & `[IcfShared]` (2 個) および統合キャッシュ指紋 (2026-11-20)

- **統合バイナリ指紋 (`UpdateGuard.BinaryFingerprint`):** `"{buildId}|{gameAssemblySize}|{gameAssemblyStamp}|{metadataHeader}"` 形式で `BuildState.txt`・`LambdaMap.json`・`IcfCounts.txt` のキャッシュ無効化を統一（`mtime` 依存除去、フォルダコピー時の不要再スキャン防止、同サイズ再ビルド/メタデータ差し替え即時検知）。
- **`[CriticalPatch]` 一覧 (23 個 — 欠落時 `[UpdateGuard]` が `문제 있음` と報告):**
  - `Core.cs` / `Features/Core.PlayPatches.cs` (8 個): `CategorySelectController_LoadData_Patch`, `RhythmGameUtils_GetSelectableCategoty_Patch`, `TrackSelectController_GetTracks_Patch`, `SixtarGlobal_GotoPlayScene_Patch`, `SixtarGlobal_GotoPlayScene_LoadBundle_Patch`, `SixtarGlobal_GotoMusicSelect_Patch`, `MikazukiConverter_Parse_Patch`, `SoundModuleForFMOD_Play_Patch`
  - `Features/OfflineBypass*.cs` (10 個): `BackEndWebRequest_InitializeModule_Patch`, `BackEndWebRequest_Exit_Patch`, `BackEndRequestService_GetTableVersions_Patch`, `BackEndUserDataService_GetUnlockData_Patch`, `BackEndUserDataService_RequestTravelModeArkkRewards_Patch`, `BackEndRankingService_SubmitTravelHighScore_Patch`, `BackEndRankingService_TravelHighScoreRequest_Start_Patch`, `UpdateCheckController_Initialize_Patch`, `BackEndChatServer_Initialize_Patch`, `ClientDataProvider_InitializeModule_Patch`
  - `Features/PlayAssist.cs` (4 個): `PlayRecordModule_RecordPlayData_Patch`, `PlayRecordModule_RecordAdventurePlayData_Patch`, `PlayRecordModule_RecordCoursePlayData_Patch`, `PlayRecordModule_RecordLicensePlayData_Patch`
  - `Managers/CustomAudioManager.cs` (1 個): `SoundModuleForFMOD_Stop_Patch`
- **`[IcfShared]` 一覧 (2 個):**
  - `Features/CustomJackets.cs`: `PlayLoading_JacketCallback_Patch`, `PlayLoading_ThumbnailCallback_Patch` (`MaxShared=2`、Outer Space 版 `DisplayClass35_0` と `<>4__this` オフセット同一)

## 6. 実機検証状況 (2026-11-30, v2.4.3)

- v2.10.1~v2.11.0 (2026-12-10, 5 次 10 回連続監査, [REVIEW_2026-12-10.md](REVIEW_2026-12-10.md) 総括): `PngDecoder` 初回縮小統合、実行中 `hwa\` 削除検知、Steam アップデート進行・ファイル破損警告、起動キャッシュ共有読み取り・再試行、カスタム曲 ID 接頭辞統一、オフラインセーブ削除補強、MP3 本曲 `ACCURATETIME`、マラソン削除曲スキップ、`release.ps1` 整理。オフライン検証 (xUnit 530 件・`bodycheck`・`sigcheck` 133/0/0/6・`docs_sync --check --trx`) 完了、**実機未確認** — 次回実機時に総括のチェックリスト（VBR MP3 曲終了・再開位置、大きいジャケット、マラソン曲削除、アップデート警告なし）を確認。
- v2.9.1~v2.10.0 (2026-12-09, 4 次 10 回連続監査, [REVIEW_2026-12-09.md](REVIEW_2026-12-09.md) 総括): `Loaders/` 無割当序数比較・バッファ再利用・PNG ダウンスケール展開、`ModLog` `AsyncLocal` 並列ワーカー捕捉、`UpdateGuard` `BuildState.txt` 共有読み取り、`NativeLambdaScan` バッファ外 tail-call `jmp` 防御、`OfflineBypass` `IsSteamValid()` 7 か所例外隔離・セーブパスキャッシュ、`Core`/`PauseWatch`/`PlayAssist`/`NoteEffects` `WasCollected`・Finalizer 隔離、`ShapeMask` 上限・`NaN` 防御、`AtomicFileTests` `xUnit1031` 警告除去、`SteamClientIsValidIsReadOnlyInsideTry` 衛生テスト。xUnit 469→484 件、すべて**実機未確認**（確認一覧は REVIEW 総括末尾）。
- v2.8.1~v2.9.0 (2026-12-07, 3 次 10 回連続監査, [REVIEW_2026-12-07.md](REVIEW_2026-12-07.md) 総括): `bool` Prefix 隔離・シーンロード段階別隔離、オフライン保存同内容再保存省略・新サーバー/Steam メンバー監視 (`dumpdiff --offline-candidates`)、`IsDefined` ベースパッチ属性安全探索・列挙型戻り値照合、Steam マニフェスト共有読み取り、`HwaScan` 並列スキャン、`AudioMath` 分離・メディアガード、`NoteCoverMath` 分離・`Overlay.Clamp01(NaN)`・スコアフック隔離、`LambdaNames`/`LambdaTranslator`/`IcfScanner` ガード、`sigcheck`・`release.ps1`・`CriticalPatch` 衛生検査。xUnit 426→469 件、すべて**実機未確認**（確認一覧は REVIEW 総括末尾）。
- v2.7.1~v2.8.0 (2026-12-06~07, 2 次 10 回連続監査, [REVIEW_2026-12-06_2.md](REVIEW_2026-12-06_2.md) 総括): ラムダ翻訳命名規則・ICF キャッシュ純粋モジュール、システムロケール (`GetACP`) 基準 CP949、ジャケット・BGA・音源・判定・ノーツ描画・アンロック・曲開始フック例外隔離、`Resume(time)` 一時停止残留、判定バー形状スプライト失敗キャッシュ、Steam 未起動時の言語常時英語問題（グローバル化固定モード）、テストランタイムを MelonLoader と同じ固定モードへ、`docs_sync --trx`。xUnit 331→426 件、すべて**実機未確認**（確認一覧は REVIEW 総括末尾）。
- v2.6.1~v2.7.0 (2026-12-06, 10 回連続監査, [REVIEW_2026-12-06.md](REVIEW_2026-12-06.md) 総括): プレイ流れ・曲終了・カテゴリ・出席・起動段階例外隔離、Steam 未起動保存場所・アップデート待機警告 (`SteamManifest`)、CP949 短いハングル・低ビット PNG、プレビュー反復・ジャケット共有読み取り、ノーツ別速度カオス再利用オブジェクト倍率・キービューアテンキー名、設定行末メモ、ICF スタブ判定純粋化、`AtomicFile` 再試行・フラッシュ、CI Windows テスト・テスト件数ドキュメント自動化・`release.ps1` ミラー同期。xUnit 186→331 件、すべて**実機未確認**（確認一覧は REVIEW 総括末尾）。
- v2.4.3 (2026-11-30): `KeyViewer` プール先行描画で判定バーキャッシュ無効化解消、`GotoPlayScene` Prefix 設定リロード (`CustomMarathon=1` 即時反映)、`CustomNoteSkin` リロードテクスチャ破棄・`HwaStamp.FoldFiles` 統一・起動スタンプスナップショット、`CustomMarathon` 自動遷移失敗 1 回警告後中断、`PauseWatch` `_processorObj` マネージド参照保持および `[Pause]` ログ `DebugLog` ゲート、`NoteEffects` `finally` アンパッチ保証、`MediaOverrideManager` fault 例外観測、`JudgmentBar` `MakeSprite` 例外時 `tex` 破棄、`SxtgBmsConverter.Lcm` オーバーフロー時 `MaxResolution` (3072) 返却、`UpdateGuard` PE `TimeDateStamp` 照合 (`26455233` vs `26945073`)、誤字許容 5 か所 `paramTypes` 明示、`PatchPreflight` 外部ヘルパーコルーチン `MoveNext()` 検査、`HOOK_TABLE.md` 125 個 (`icf_check.py` 125/125)。オフライン検証 xUnit 115 件・`bodycheck`・`sigcheck` 合格。
- v2.4.2 & ビルド `26945073` (`Release 1 (1028)`, 2026-11-28~30): `PauseWatch` 一時停止中オーバーレイ非表示・カスタム曲終了無クラッシュ (`ForgetAll`)・ビルド `26945073` カスタム曲 (`il vento d'oro`, `AutoPlay=True`) `Renewal_Play` → `Result` 例外 0 件実機完走および `UpdateGuard.VerifiedBuilds` 登録完了。
- v2.4.0~v2.4.1 (2026-11-27): 判定バーメモリ移動ボトルネック解消、BMS 最大解像度 3072 上限・0/極小 BPM・疎な小節防御、CJK エンコーディングキャッシュ、フィールド注入大文字小文字耐性、カスタムノーツリアルタイムホットリロード。
- v2.3.9 (2026-11-26 2 次): メタデータ正規化 Fast-Path（単純曲名 5 正規表現省略）、`StopAll` 無割当整理、シーンロード null-safety (`sceneName ?? ""`)、フィールド注入 `_` 接頭辞変形耐性、BMS MaxTime `float.IsFinite` ガード。
- v2.3.8 (2026-11-26 1 次): hwa フォルダ指紋統一 (`HwaStamp`、フォルダ時刻除外)・`MaxScore` 上限。実機時に `info.txt` 修正後 CUSTOM タブへ 2 回入り `변경 감지` ログが 1 回だけ出るか確認。
- v2.3.7 (2026-11-25 2 次): 判定バー形状失敗キャッシュ・ジャケット二重デコード除去・ランダムノーツスキン setter 縮小・雛形曲選択耐性。実機時にランダムノーツスキンプレイのノーツ形状（引き伸ばし・比率）、選曲直後に開始したカスタム曲のローディング画面ジャケット、起動ログに `[CustomCategory] 기증 곡 … 대신 씀` 警告が**ないか**確認。
- v2.3.6 (2026-11-25): カスタム曲経路ゲート・ノーツ位置フック最適化。実機時に起動ログ `[CustomCategory] 커스텀 곡 플레이 경로 패치 모두 적용됨, CUSTOM 탭 사용 가능`、速度カオス（ノーツ別）・ヒドゥンをオンにしたカスタム曲プレイ → リザルト画面確認必要。オフライン検証は xUnit 95 件・sigcheck 114・lambdascan 合格。
- 2026-11-18~24 変更分（v2.3.0~v2.3.5: ファイル分離、`verifiedPlay`、シグネチャ照合・オーバーロード/変更シグネチャ自動選択、ローダー指紋、差分再スキャン、2 次全ファイル監査）は **Release/Debug ビルド（警告/エラー 0）、xUnit 94 件、`tools/bodycheck` 合格、`tools/sigcheck` 114 個合格・エラー 0・代替解決 0、`lambdascan` `ALL PASS`** までオフライン検証完了状態。
- v2.3.5 からは `VerifiedBuilds` ビルドであってもメタデータ・UnityPlayer・ローダーが変わると実機プレイを通過するまで `BuildState.txt` を更新しません（以前は 2 回目の起動から実機なしで「検証済みビルド」として通過）。
- v2.4.4 ~ v2.6.0 (2026-12-01~05) 変更分は **Release ビルド（警告/エラー 0）、xUnit 184 件、`tools/bodycheck` 合格 (`--interop` 含む)、`tools/sigcheck` 合格 133・エラー 0・警告 0・ランタイム照合必要 6 (`CheckTokens` 含む)、`lambdascan` `ALL PASS`、`icf_check.py` 139/139、`check_update.ps1` 差分 0** までオフライン検証完了状態です。次回実機セッションで**カスタム楽曲 1 曲プレイ → `Result` → `MusicSelect` 復帰**および `Latest.log` (`패치 137개 모두 적용 완료`, `verifiedPlay=` 記録) / `Player.log` (例外 0) 確認により変更分をまとめて実機再確認します。

## 7. パッチ引数シグネチャ照合 (2026-11-19, 11-20 補強)

- **問題:** Harmony は Prefix/Postfix/Finalizer 引数を対象引数へ**名前だけで**結び付ける。ゲームアップデートで対象引数の型が変わっても（例: `int` → `long`, `Il2CppSystem.Action<int>` → `Action<long>`）パッチはそのまま付き、初回呼び出しでサイズの異なる値を読む。MOD は旧インターロップでコンパイルされたためコンパイルエラーもなく、`PatchPreflight` は「消えたメンバー」だけ、ICF 検査は「共有アドレス」だけを見るためこのケースが抜け穴だった。
- **解決:** `Managers/PatchSignatureCheck.cs`（純粋リフレクション）。`PatchResilience.ApplyAllPatches` で対象解決直後、ICF スキャン前に実行する。判定基準:
  - スキップ（`[Harmony/Signature] … 건너뜀`、事前検査件数に合算、`[CriticalPatch]` なら必須欠落）: 対象にない引数名 / 値・ポインタ型不一致（同サイズ整数・列挙型同士は許容）/ 位置引数 (`__0` 等) 範囲超過・型不一致 / 静的対象の `__instance` または値↔参照不一致 / void 対象の `__result`。
  - 警告のみ: 参照型同士が代入不可 / 不明な `__*` 特殊引数誤字。インターロップラッパーはポインタしか包まないため即クラッシュではなく、実際に問題になるかはパッチがそのオブジェクトで何をするか次第なのでスキップしない。
  - 無視: `__state`, `__exception`, `__originalMethod`, `__runOriginal`, `__args`, 値渡しで受ける `object` 引数。
  - v2.3.5 補強: `ref object` で値型を受け取るとエラー、`bool`↔`byte`・`char`↔`short` はもはや同サイズ整数とみなさない、`___フィールド` 注入引数は対象クラス（基底型含む）にそのフィールド/プロパティがあり型が合うか照合。
- **誤検出検証:** 現ビルド `26945073` (v2.6.0) の実 `Il2CppAssemblies` で `tools/sigcheck` を回して 133 個合格、エラー 0、警告 0。残り 6 個 (`BackgroundUIProcessor_VideoCallback`, `PlayLoading_JacketCallback/ThumbnailCallback`, `ResultBackground_JacketCallback`, `ResultTrackInfo_Callback3/4`) は `LambdaTranslator` がネイティブ機械語を見ないと対象が決まらないためオフラインでは `런타임대조필요` と集計されるが、引数および IL トークン検査はオフラインでも同様に合格する。
- **`ResolveMethod` 補強:** 引数型なしで名前で探していた際にアップデートでオーバーロードが増えると、HarmonyX `AccessTools.Method` が `AmbiguousMatchException` を投げるか（0-引数オーバーロードがあれば `AmbiguousMatchException` を飲み込んで 0-引数メソッドを返す）問題が起きていた。今は `SameNameMethods` で候補を先に数えて名前・個数照合へ回し、候補が複数なら選ばず `[Harmony/Resolve]` 警告。名前・個数代替で見つけた場合も警告（以前は静かに代替 → 型が変わった対象にパッチが付く恐れがあったが、今は `PatchSignatureCheck` が続いて型を照合）。
- **実機:** ビルド `26945073` 基準の実機起動で `[Harmony/Signature]`・`[Harmony/Resolve]` 行 **0 個**および `패치 123개 모두 적용 완료` を確認 (2026-11-30)。v2.4.4+ 変更分は次回実機起動で再確認すること。

## 8. オーバーロード自動選択 (2026-11-20)

- ゲームの HarmonyX (`MelonLoader/net6/0Harmony.dll`) で `AccessTools.Method(type, name)` は同名が複数あると null ではなく `AmbiguousMatchException` を投げる（scratchpad コンソールで確認）。Harmony クラスプロセッサも同じ解決をするためそのパッチは丸ごと失敗する。
- `ResolveDeclaredTargets` がこの例外を捕捉すると（通常メソッド・引数型未指定のときのみ）、`PatchSignatureCheck.PickOverload` でパッチ引数に合うオーバーロードを選び、そのパッチクラスを `ManualTargets` に入れて `PatchManually` (`harmony.Patch(target, prefix, postfix, finalizer)`) で付ける。Transpiler はこの MOD にないため扱わない。
- `TargetMethod()` 内の `ResolveMethod`（誤字対応）はパッチ型を知らないため選ばず警告のみ残す。新しい誤字対応パッチは `ResolveMethod(type, new[] { typeof(...) }, ...)` のように引数型を渡すこと。
- **変わったシグネチャの選択 (2026-11-23, v2.3.2):** 引数型を指定した対象がアップデートで消えると、`PatchSignatureCheck.PickChangedSignature` が同名メソッドが**1 つだけ**でパッチ引数と合うときのみ選んで `PatchManually` で付ける。1 つでも代替解決すると `FallbackResolved` が増え `업데이트 점검 결과` が「正常」の代わりに実機確認を要請し、v2.3.5 からはその実行では実機確認記録も残さない。
- **誤字対応プロパティはパッチ外でも動的に (v2.3.5):** 誤字プロパティ (`CurrectionVolume` など) をフックだけ動的に探して他コードでコンパイル時に直接読むと、誤字が直ったアップデートで `PatchPreflight` がそのコードを呼ぶパッチまでスキップする。読み取りも `PatchResilience.CreateValueGetter` で行うこと。
