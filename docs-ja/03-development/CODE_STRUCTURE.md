[한국어](../../docs/03-development/CODE_STRUCTURE.md) · [English](../../docs-en/03-development/CODE_STRUCTURE.md) · [日本語](CODE_STRUCTURE.md) · [简体中文](../../docs-zh-CN/03-development/CODE_STRUCTURE.md)

> このドキュメントは韓国語版の翻訳です。

# コード構造

`mod/` 59 ファイル、15,774 行 (2026-12-17 v2.13.0 更新)。純粋モジュール単体テストは `tests/SixtarGateMod.Tests/`（テストファイル 29 個、674 件; テストスタブ `TestStubs.cs` 含め `.cs` 30 個）にあります。モジュール関係は [ARCHITECTURE.md](../00-overview/ARCHITECTURE.md)、フック一覧は [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md)。

| ファイル | 行数 | 役割 |
| --- | ---: | --- |
| `Core.cs` | 527 | エントリーポイント。`DebugLog` (`[InterpolatedStringHandler]`)、起動・シーンロード・`OnLateUpdate` モジュール別隔離、CUSTOM カテゴリ/曲一覧パッチ |
| `Managers/UpdateGuard.cs` | 476 | Steam ビルド確認（サイズ+PE `TimeDateStamp`、マニフェストを読めなければバイナリで判別）、`HasRequiredBinaryKeys` 信頼指紋比較、`Il2CppDataDirectory` 優先探索、パッチ点検要約 1 行、Unity 例外フォワーディング |
| `Loaders/BmsParser.cs` | 470 | `ReadOnlySpan<char>` ストリーミングパース、`#BPM0xx` 3 桁ヘッダ・0/極小・位置 0 BPM、変速 (03/08)・変拍子 (02 上限 1000)・ネイティブ `03`/`05` WAV キー反映、レーン別最終ノーツ時刻 |
| `Managers/LambdaTranslator.CacheAndReflection.cs` | 464 | ラムダ翻訳機: コルーチン状態マシン翻訳・キャッシュバインド/RVA 照合・リフレクション索引・JSON 辞書入出力 |
| `Managers/PatchResilience.cs` | 456 | アップデート耐性: パッチ適用調停 (`ApplyAllPatches`)、`IsDefined`・事前 JIT/シグネチャ/ICF 検査、対象解決・手動パッチ |
| `Managers/MediaOverrideManager.cs` | 443 | ジャケット非同期/キャッシュ (`TryGetCachedSprite`、I/O 失敗時は同期再読み込み省略、`LoadRawTextureData` `w*h*4`、一時 `Texture2D` `finally` 破棄)、BGA URL |
| `Features/OfflineBypass.cs` | 436 | 完全オフライン・サーバー終了迂回（共通ヘルパー・リニューアル BACKND Web/リクエスト/ユーザーデータサービス） |
| `Managers/PatchResilience.Accessors.cs` | 424 | アップデート耐性: ネイティブポインタ/空スタブガード、誤字許容メソッド・クロージャ・コルーチン解決、キャッシュ済み Expression アクセサ・複製機 |
| `Managers/ModConfig.cs` | 423 | 設定ファイル I/O (`FileShare.ReadWrite`、`AtomicFile`、`TextDecoder.InfoFallback`、`(LastWriteTimeUtc, Length)` 比較、`MaxScore` `double`)。純粋パース/マイグレーションは `ModConfigParser` へ委譲 |
| `Managers/X64Decoder.cs` | 415 | 最小 x64 命令長デコーダー + レジスタ書き込みマスク (`0F 38`/`0F 3A`/`F3 0F 7E`/上位バイト `AH..BH`・`blsr`/`mulx`・`REX.W`+`0x66`・`cmov`/`movzx`/`cmpxchg`) |
| `Features/Core.PlayPatches.cs` | 409 | `Core` 分割: プレイ進入 (`GotoPlayScene`・バンドルコールバック・復帰)、BMS 譜面注入 (`MikazukiConverter`)、楽曲終了延長 (`FinishProcessor`)、カスタムオーディオルーティング |
| `Features/OfflineBypass.RankingAndSession.cs` | 406 | オフライン迂回: リニューアルショップ/ランキング (`Travel` `[CriticalPatch]`)・モード選択バージョンチェック・UnitySession コネクタ隔離 |
| `Features/PlayAssist.cs` | 406 | 判定セッション（確定境界ポインタリセット、`EndPlay` モジュール別 `Cleanup` 隔離、曲ごとに判定幅デフォルト復元）、AutoPlay、AllPerfect、スコア (`UpdateScore`・カウントダウン・`Finalizer`)、カスタム/補助時は常に記録ブロック (`RecordAdventurePlayData` `[CriticalPatch]` 含む) |
| `Managers/HwaScan.cs` | 390 | hwa フォルダ純粋スキャン（曲フォルダ列挙・4 件以上並列読み込み、曲情報・BMS ヘッダ解釈、メディアファイル選択、曲 ID 衝突番号、指紋再利用）（純粋モジュール） |
| `Loaders/SxtgBmsConverter.cs` | 382 | sxtg2 → ゲーム BMS (`TryParseDataSpan` 空行除去、`#BPM0xx`・チャンネル `03` 3 桁正規化、時系列 02/03・04/05 ペア検証 + XOR トグル、`MaxResolution = 3072`) |
| `Loaders/GameBmsNormalizer.cs` | 373 | ゲーム `BMSConverter` が拒否または誤読する譜面をノーツ時刻そのままに書き直す（未知チャンネル・小節長・重複行・変速順・`#BPM` 行, v2.11.47; 空白・字下げ・遠い変速間の 32 ビット溢れ, v2.11.51）。引っかかるものがなければ原文のまま |
| `Loaders/PngDecoder.cs` | 362 | マネージドコード PNG デコーダー（8 ビット 0/2/3/4/6 + 16 ビット 0/2/4/6 + 1/2/4 ビットグレースケール・パレット、null/`tRNS <= 256`/`IHDR`/`PLTE`/`MaxPixels` 検証、単一 `IDAT` ゼロコピーストリーム、行単位アンフィルタ (`bpp`)・横/縦ボックス縮小） |
| `Features/CustomJackets.cs` | 356 | 選曲 (`TryGetCachedSprite`・リスト行 stale 防止)、ローディング (`IsApplied` 割り当てなしチェック・重複再適用省略)、一時停止、リザルト画面ジャケットオーバーライド |
| `Managers/LambdaTranslator.cs` | 354 | 二重ラッパーラムダ翻訳機コア: 指紋キャッシュ初期化・要約・クロージャメソッド翻訳エントリーポイント |
| `Features/NoteEffects.cs` | 353 | 速度カオス、ヒドゥン/フェード、`HeadPosition`/`NoteLength` 動的パッチ分離 (`SetNotePatches`・同一ノーツポインタキャッシュ・`renderRange` 復旧) |
| `Managers/CustomTrackManager.cs` | 347 | hwa スキャン調停（ワーカースレッド・アトミックスワップ、`IsFavorite` 除外複製、`RefreshIfChanged` 1 秒間隔、フォルダ削除時にメディア失敗記録初期化）、譜面テキストキャッシュ（サイズ含む） — 純粋スキャンは `HwaScan` へ委譲 |
| `Managers/PatchSignatureCheck.cs` | 342 | パッチ引数 ↔ フック対象シグネチャ照合（名前・値/構造体/ポインタ型・位置引数 `__0`・`__instance`・`CompareResult` `IsAssignableFrom`・同サイズ整数/列挙型戻り値・厳密大文字小文字 `FieldInfo`+`___0`）、`PickOverload`、`PickChangedSignature`、`SameNameMethods` |
| `Managers/LambdaTranslator.NativeScan.cs` | 341 | ラムダ翻訳機: x64 機械語照合 (`SafeReadableBytes`・`RtlLookupFunctionEntry`)・候補フィルタリング・コールバック/内部メソッド翻訳 |
| `Managers/ModConfigParser.cs` | 334 | `config.txt` 純粋パース・色正規化・v7~v14 大文字小文字無視マイグレーション・数値パース警告・初期化ヘルパー（ゲーム DLL 非依存純粋モジュール） |
| `Features/OfflineBypass.Legacy.cs` | 321 | オフライン迂回: レガシーパイプライン (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`) |
| `Managers/OfflineSaveStore.cs` | 315 | Steam 未起動時の Steam Cloud → `UserData\SixtarGateMod.OfflineSave\` ローカル保存先（名前展開・`..` 拒否・デバイス名・末尾ドット・180 文字ハッシュ、旧 `OfflineSave\` 補助読み取り、アトミック書き込み・同内容なら書き込み省略）、OS 言語 → Steam 言語名（純粋モジュール） |
| `Features/Overlay.cs` | 313 | uGUI イミディエイトモード描画、`Item.Go` キャッシュ・単調増加 `SiblingOrder`、`Box`/`Rgba`/`White`、`InvalidateSpriteCache`、`ForceRecheck`、フォント再解決プール伝播 |
| `Features/CustomNoteSkin.cs` | 312 | PNG ノーツスキン（ステージング読み込み失敗時は既存維持、ワーカースレッドデコード、完全 `.png` フィルタ、`HwaStamp.FoldFiles` リアルタイムホットリロード）+ スポーンフック (`GetNoteObejct`) |
| `Managers/PatchPreflight.cs` | 305 | パッチ適用前事前 JIT (`Check`・`ResolveSignatureTypes`・`InlineField` `.cctor`) および JIT なし IL トークン検査 (`CheckTokens`, `tools/sigcheck` 共用)・外部コルーチン `MoveNext()` 検査 |
| `Loaders/TextDecoder.cs` | 303 | テキストエンコーディング判別: BOM (UTF-32 キャッシュ LE/BE・UTF-8・UTF-16) → 厳格 UTF-8 → コードページ同時実行キャッシュ (`FileShare.ReadWrite \| Delete`) |
| `Managers/CustomAudioManager.cs` | 273 | FMOD Core ストリーム再生/停止/シーク (`LocalStream.LengthMs` キャッシュ・`getMasterChannelGroup` 結果確認・`ChangeVolume` 正確なシグネチャ・`ApplyVolumes` null ガード・`ForgetAll`) |
| `Loaders/TrackInfoParser.cs` | 270 | info.txt / trackinfo.txt (韓/英/中/日キー、`LevelKeys` 優先順位、最初の値採用)、`NormalizeMetadataText` Fast-Path (`:`/`-` 例外) |
| `Features/CustomMarathon.cs` | 263 | マラソン (`Queue.Count == 0` 完了バナー・`Loading` 維持・Pause→Exit・例外ガード、中断整理は `Abort()` 1 つ) |
| `Features/RandomNoteSkin.cs` | 251 | ランダムノーツスキン（遅延 `_getNoteRef`・プレハブ値 1 回読み取り・空キャッシュ固着防止、スポーンフックは CustomNoteSkin と共用） |
| `Features/OfflineBypass.Steam.cs` | 246 | オフライン迂回: Steam 未起動時の `ClientDataProvider` フォールバック・Steam Cloud 4 種ローカルリダイレクト・OS 言語・DLC/実績ガード |
| `Managers/IcfScanner.cs` | 236 | 実行時 ICF 検査: フック対象アドレス共有数（未スキャン `-1`、`_base == IntPtr.Zero` メモリスキャンフォールバック）、`[IcfShared]`、アトミックキャッシュ（インバリアントロケール） |
| `Managers/BuildFingerprint.cs` | 207 | 指紋（サイズ・PE リンク時刻・メタデータバージョン/ヘッダハッシュ）比較・`HasRequiredBinaryKeys`・`SameBuild`、`VerifiedPlayTracker` (`PlayLoading` 例外追跡含む) 純粋ロジック |
| `Features/JudgmentBar.cs` | 205 | 判定バー（インデックス進行・16 個一括整理、`maxMs <= 0` 防御、`-0.0f`・`0.0 ms (FAST)` 整理、`ShapeCache` `Reset` 一括整理） |
| `Managers/NativeLambdaScan.cs` | 193 | ラムダ x64 本文でクロージャ → 所有者 → 対象フィールドロードを命令単位でレジスタ追跡 (`DefaultScanBytes=256`、前方分岐 `i > maxBranchTarget`、単一 `0xCC` 停止) |
| `Features/CustomBga.cs` | 176 | ゲーム内 BGA URL オーバーライド (`BackgroundUIProcessor` 初期化・コールバック・例外ガード・`bgaPlayer` キャッシュ・`VideoSource.Url` 確認後に PlayBGA/PauseBGA/IsVideoPlayable 代替) |
| `Managers/SteamManifest.cs` | 164 | Steam `appmanifest` 読み取り: Steam 書き込み中も共有読み取り・再試行 (`ReadText`)、`buildid`（正確なキー・大文字小文字無視）、アップデート待機 (`TargetBuildID` 不一致・`StateFlags` アップデート必要ビット)、末尾区切り無視の `steamapps` パス（純粋モジュール） |
| `Managers/AtomicFile.cs` | 158 | 一時ファイル (`ProcessId`+`Guid`) → `File.Move` アトミック UTF-8/バイト書き込みユーティリティ、共有違反時の置換再試行（最大 4 回・150ms）、`durable` ならディスクフラッシュ (`UpdateGuard`・`LambdaTranslator`・`IcfScanner`・`ModConfig`・`OfflineSaveStore` 共用) |
| `Managers/LambdaNames.cs` | 155 | ラムダ・クロージャ・コルーチン状態マシン命名規則（ラムダ番号、Interop/Roslyn 接頭辞、`M_d__` まで受けるコルーチン名、メソッド別正規表現キャッシュ）と翻訳辞書 JSON エスケープ (`\uXXXX`・制御文字)（純粋モジュール） |
| `Features/PauseWatch.cs` | 153 | 一時停止状態追跡 (`_pauseTime`、`_processorObj` マネージド参照 + `CommonPauseProcessor.IsPaused` フォールバック) によるオーバーレイ非表示、`PlayStyle` 同期（5 フック） |
| `Features/KeyViewer.cs` | 143 | キービューア (`InputListenerForUnityNewInputSystem` 優先、`SixtarInputAction` `NoInlining` 隔離、`ResetBindings` `Array.Clear`) |
| `Features/KeyLabel.cs` | 130 | キービューアキー名短縮: 長い/短い表示名 (`Left Shift`/`LShift`) 両方、テンキー `N4`/`NENT`、マウス `LMB`、書記素単位 4 文字切り詰め（純粋モジュール） |
| `Features/AttendancePopup.cs` | 118 | 出席ウィンドウ省略 (`moveNext == null` 優先検査、`_setState != null`、`LambdaTranslator.LogWarning` および欠落 state 3 警告) |
| `Managers/HwaStamp.cs` | 111 | フォルダ変更検知指紋（ファイル名・サイズ・更新日時、ルート・サブフォルダ I/O 例外隔離）。`CustomTrackManager`・`CustomNoteSkin` 共用 |
| `Features/Unlock.cs` | 110 | 全曲・DLC・アイテム所持 (`GetItems`/`IsOwned`)・隠し曲 (`FindHideTracks`)・Steam (`ContentsCheckerForSteam.IsContentOwned`) アンロックオーバーライド（8 フック） |
| `Managers/ModLog.cs` | 95 | ワーカースレッドログバッファ (`DebugLog=0` 時メインロガー省略、`RunCaptured` 例外保持) |
| `Managers/AudioMath.cs` | 91 | カスタム音源対象解決 (`TryParseAudioName`・`SelectAudioPath`) およびストリーム位置計算 (`StartMs`・`TrySeekMs`)（純粋モジュール） |
| `Managers/IcfCacheFile.cs` | 89 | `IcfScanner` 結果キャッシュ形式 (`fingerprint=…`, `0xRVA=個数|名前`): 指紋比較、CRLF・BOM、破損行・個数 0/-2 以下破棄、新フック対象ならスキャンし直し (`Covers`)（純粋モジュール） |
| `Features/CustomMusicSelect.cs` | 77 | 一覧復帰位置 (`CUSTOM_` 接頭辞検証および離脱時 stale ID 整理) |
| `Managers/PatchOwners.cs` | 58 | 他 MOD が同じゲームメソッドを Harmony パッチしているか整理・警告文言（起動末尾 `OnLateInitializeMelon`, v2.11.53）（純粋モジュール） |
| `Features/NoteCoverMath.cs` | 57 | ノーツレーン隠し (Hidden/FadeIn/FadeOut) アルファ計算および 0 以下/非有限長 `NaN` 防御（純粋モジュール） |
| `Features/ShapeMask.cs` | 56 | 判定バー形状マスク（カプセル・ひし形、白色 RGBA・0.5px アンチエイリアシング）、形状有無判定（純粋モジュール） |
| `Managers/ScoreMath.cs` | 51 | `MaxScore` 範囲調整 (`< 1` デフォルト正規化、`double` オーバーロード) および int 飽和スコア換算 |
| `Managers/BootEnvironment.cs` | 42 | 起動ログ実行環境 1 行 (.NET ランタイム・MelonLoader バージョン・MOD DLL ファイル時刻・サイズ)、.NET メジャーバージョン 6 以外警告（純粋モジュール, v2.11.54） |
| `Models/CustomAlbumInfo.cs` | 38 | アルバム情報 |

## 純粋モジュールテスト (`tests/SixtarGateMod.Tests/`, 674 件)

| ファイル | 件数 | 対象 |
| --- | ---: | --- |
| `LambdaNamesTests.cs` | 48 | `LambdaNames` ラムダ番号・Interop/Roslyn 接頭辞・クロージャ/状態マシン型判定、コルーチン接頭辞 4 形式 (`M_d__` 含む)・正確な名前のみ、JSON エスケープ往復・`\u003C`・切れた `\u` |
| `PatchSignatureCheckTests.cs` | 27 | `PatchSignatureCheck` 正常通過・引数/値/構造体/ポインタ変更・位置引数 (`__0`)・`__instance`/`__result` (`CompareResult`、列挙型戻り値を同サイズ整数に)・厳密 `FieldInfo`+`___0`・インデクサ・`PickOverload`・`PickChangedSignature`・`SameNameMethods` |
| `PngDecoderTests.cs` | 32 | `PngDecoder` フィルタ 1・2・3・4・パレット+tRNS (長さガード)・16 ビット (0/2/4/6、`bpp` 8 バイト Sub)・1/2/4 ビットグレースケール・パレット・規格外深度組合せ拒否・ボックス縮小 (横/縦)・null 入力・`IHDR`/`PLTE`/`MaxPixels`/破損 zlib |
| `BmsParserTests.cs` | 27 | `BmsParser` BPM・`#BPM0xx`・0/極小・位置 0 BPM・変速・変拍子 (上限 1000)・ネイティブ `03`/`05` WAV キー・3 桁譜面 2 桁 BPM・ロングノーツ・`Span` |
| `GameBmsNormalizerTests.cs` | 43 | `GameBmsNormalizer`。逆アセンブルで確認したゲーム変換器ルールの模型 (`GameModel`) で読み直してノーツ時刻を照合（ランダム譜面含む） |
| `SxtgBmsConverterTests.cs` | 30 | `SxtgBmsConverter` フォーマット判別・チャンネルマッピング (17 除外)・空行除去・`#BPM0xx`/チャンネル `03` 3 桁正規化・時系列 02/03・04/05 ペア検証・`MaxResolution`/`Lcm` |
| `ModConfigParserTests.cs` | 42 | `ModConfigParser` 真偽値/整数/実数警告・色正規化・単一行適用・v7~v14 大文字小文字無視マイグレーション・チャレンジ別名初期化・行末コメント (`#`/`//`、色 `#` 保持、初期化時メモ維持) |
| `X64DecoderTests.cs` | 36 | `X64Decoder` ICF 空/定数スタブ判定 (`IsTrivialStub` 認識 12・拒否 8)・`MovLoad64`・`0F 38`/`0F 3A`/`F3 0F 7E`・上位バイト `AH..BH`・`blsr`/`mulx`・`REX.W`+`0x66`・`cdqe`/`cdq`/`leave`/`xchg`・`cmov`/`movzx`/`cmpxchg`・不正 VEX 拒否 |
| `IcfCacheFileTests.cs` | 16 | `IcfCacheFile` 往復・RVA ソート・名前改行、異なる指紋・空ファイル拒否、CRLF・BOM、破損行 7 種破棄、新フック対象検知 |
| `ShapeMaskTests.cs` | 16 | `ShapeMask` 形状なし (0・未知値・2px 未満) null、バッファサイズ・白色、中央不透明・角透明、カプセル直線部、左右・上下対称 |
| `NoteCoverMathTests.cs` | 13 | `NoteCoverMath` `Hidden` 境界/ソフトネス、`FadeIn`/`FadeOut`、長さ `0`/負数/`NaN` 無汚染 |
| `BuildFingerprintTests.cs` | 14 | `BuildFingerprint` 指紋比較・`HasRequiredBinaryKeys`・往復・PE タイムスタンプ・メタデータヘッダ・`loaderVersion`・`VerifiedPlayTracker` (`PlayLoading` 含む) |
| `NativeLambdaScanTests.cs` | 14 | `NativeLambdaScan` レジスタ追跡・`call`/`xor`/`lea`/即値偽装/`disp32`・前方分岐 `ret` 通過 (`i > maxBranchTarget`)・単一/二重 `int3`・緩いモード |
| `ScoreMathTests.cs` | 11 | `ScoreMath` `MaxScore` 範囲調整 (`< 1` 正規化)、`double` 精度、上限でのオーバーフローなし、ゲームと同じ切り捨て、`NaN`/`Infinity` `0` ガード |
| `AudioMathTests.cs` | 39 | `AudioMath` `Play` 開始割合 → ms (0 以下・NaN・1 以上・長さ 0・uint 終端付近)、`Resume(time)` 移動 ms (負数・長さ超過・長さ不明・非有限拒否) |
| `KeyLabelTests.cs` | 30 | `KeyLabel` 名前付きキー (長い/短い形式)・テンキー区別 (`Num Lock` 除外)・空値・最初のバインド・サロゲートペア保持切り詰め |
| `SourceHygieneTests.cs` | 11 | コード/フック衛生ルール: 理由のない空 `catch` 禁止、IL2CPP 禁止パターン (+ 補間文字列字句解析器)、`HarmonyDontPatchAll`、フック例外隔離 (`MediaHooksAreGuarded`, `BoolPrefixesAreGuarded`)、`HarmonyPatch` 属性 `try` 保護、`CultureInfo.Current*` 補助制限 |
| `SourceHygieneDocsTests.cs` | 14 | ドキュメント/バージョン/パッチルール: バージョン一致、`CODE_STRUCTURE.md` 行数・テスト件数一致 (`tools/docs_sync.py`)、相対マークダウンリンク、AGENTS.md ビルド ↔ `UpdateGuard`、CI 同時実行、`DefaultTemplate`、`[CriticalPatch]`、`SteamClient.IsValid` `try` 保護 |
| `TextDecoderTests.cs` | 46 | `TextDecoder` UTF-8/UTF-16/UTF-32 BOM・BOM なし・GBK/Big5/CP949/Shift-JIS 判別・短い CP949 ハングルの半角カタカナ誤読防止・本物の半角カタカナ維持・`ReadAllBytesShared` 共有読み取り・ANSI 重複省略・lossy フォールバック・キャッシュ一貫性 |
| `TrackInfoParserTests.cs` | 24 | `TrackInfoParser` 多言語キー・`LevelKeys` 優先順位・全角区切り文字・コメント/最初の値優先・短縮形 (`:`/`-` 例外)/通常クォート保持・Fast-Path |
| `HwaStampTests.cs` | 8 | スキャン・変更確認指紋一致、その場/同サイズ修正・新フォルダ/空ルート検知、サブフォルダ整列 |
| `PatchOwnersTests.cs` | 2 | 別所有者のみ選び名前順・重複除去、null・空所有者無視、警告文言メソッド個数上限 |
| `BootEnvironmentTests.cs` | 7 | 実行環境行不変カルチャ形式・未知値 "?"、ランタイムメジャーバージョン警告条件 |
| `ParserFuzzTests.cs` | 3 | 固定シード変異入力でファイルパーサー 12 種 (BMS・sxtg 変換・ゲーム正規化・info.txt・config・指紋・ICF キャッシュ・.acf・テキストデコーダー) と PNG デコーダーが例外を出さないか |
| `HwaScanTests.cs` | 23 | 空/欠損フォルダ、メタデータ・メディア優先順位 (`demo.*` 除外)、曲 ID 衝突番号、指紋再利用・変更再パース、12 フォルダ並列決定論 |
| `OfflineSaveStoreTests.cs` | 55 | `OfflineSaveStore` 名前展開・`..`/`.` 拒否・禁止文字・デバイス名・末尾ドット・長い名前ハッシュ・ルート外遮断・読み書き削除往復・旧フォルダ補助読み取り・同内容書き込み省略・バッファ境界比較・言語名 |
| `AtomicFileTests.cs` | 15 | `AtomicFile` 親フォルダ作成・`.tmp` 非残留・上書き・BOM なし・末尾改行、`durable` バイト、一時ロック対象再試行、恒久失敗例外・一時ファイル整理、一時失敗分類 |
| `SteamManifestTests.cs` | 25 | `SteamManifest` `buildid` (前に `TargetBuildID` があっても・大文字小文字・非数字拒否)、アップデート待機 (`TargetBuildID` 不一致・0・`StateFlags` 6/1026/4)、`steamapps` 末尾区切り、他ハンドルが書き込みで開いたファイル・BOM・存在しないファイル読み取り |
| `RuntimeParityTests.cs` | 3 | テストランタイムが MelonLoader と同じグローバル化固定モードか (カルチャ `""`、名前付きカルチャ生成不可)、固定モードでのカルチャ補助値デフォルト (英語・CJK なし)、CP949・932 解読可能 |

## コードルール

- **パッチクラス 1 つ = フック 1 つ。** `[HarmonyPatch(typeof(対象), nameof(メソッド))]` を付けた `public static class`。名前は `{対象}_{メソッド}_Patch`。
- **中核パッチには `[CriticalPatch("欠落時の影響")]` を表示。** 起動時に欠落すると `[UpdateGuard]` が即座に `문제 있음` と警告します（現在 23 個）。
- **オーバーロードが増え得る対象は引数型まで指定。** `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(int) })]`。引数型なしで名前だけ渡すとアップデートで同名オーバーロードが増えた際に `AmbiguousMatchException` が発生します（2026-11-20 からはパッチ引数一覧に合うオーバーロードが 1 つなら選んで付けますが、複数合えば外れる; 0-引数オーバーロード存在時も `SameNameMethods` 先行照会で遮断）。逆に引数型を指定した対象がアップデートで引数が増えたり型が変わったりして消えると、同名メソッドが 1 つだけでパッチ引数と合うときだけ選んで付けます（2026-11-23、`[Harmony/Resolve]` 警告 + `업데이트 점검 결과` が「正常」の代わりに実機確認を要請）。パッチ引数は対象と**同じ名前・同じ型**で受け取ります（起動時に `PatchSignatureCheck` が照合、値型が違えばスキップ）。
- **空の `catch` は理由なく書かない。** 例外フィルタで絞るか (`when (ex is IOException)`)、本体/行末に理由コメントを付けるか、`Core.DebugLog` で残します。`SourceHygieneTests` が CI で強制します。ワーカースレッド (`ModLog.RunCaptured` 外) ではログを直接呼べないため戻り値で失敗を伝えメインスレッドで報告します。
- **対象は `typeof` で。** `AccessTools.TypeByName` 禁止（黄色い警告）。
- **パッチ前に ICF を確認。** `script.json` でアドレス重複数を数えます ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md))。意図的に共有アドレスをパッチするなら `[IcfShared(n, "安全な理由")]` を付けます（なければ実行時検査がスキップ）。
- **毎フレームコードで Unity 値型ヘルパー禁止。** `Box`、`Overlay.Rgba`、`MathF` のみ。
- **毎フレーム・毎ノーツコードで Unity オブジェクト `== null`/`!= null` 禁止。** `UnityEngine.Object.op_Equality` も IL2CPP 呼び出しです。このプレイ・このセッションでこちらが握っているオブジェクトなら `is null`/`is not null`（マネージド比較）、破棄された可能性があるオブジェクトは境界（シーン遷移・N フレームごと）でのみ Unity 比較。
- **ワーカースレッドでは Unity/IL2CPP を呼ばずログは `ModLog` で。** `ModLog.RunCaptured` 内のログはメインスレッドで `Flush` するときに出力されます。
