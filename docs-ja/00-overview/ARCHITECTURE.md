[한국어](../../docs/00-overview/ARCHITECTURE.md) · [English](../../docs-en/00-overview/ARCHITECTURE.md) · [日本語](ARCHITECTURE.md) · [简体中文](../../docs-zh-CN/00-overview/ARCHITECTURE.md)

> このドキュメントは韓国語版の翻訳です。

# アーキテクチャ

## モジュール構成

```text
mod/
├── Core.cs                   エントリーポイント (MelonMod)。CUSTOM タブ、譜面注入、オーディオ連携、楽曲終了時刻
├── Features/
│   ├── OfflineBypass.cs      完全オフライン / サーバー終了迂回（リニューアル BACKND 45個 + Steam/FSForSteam 7個 + レガシー 24個、計 76個）
│   ├── Unlock.cs             全曲・DLC・アイテム所持・隠し曲アンロックのオーバーライド（8フック）
│   ├── CustomBga.cs          ゲーム内カスタム BGA URL 差し替えおよび再生/一時停止（5フック）
│   ├── CustomJackets.cs      選曲/リスト行/ローディング/一時停止/リザルトジャケットの非同期・遅延適用（10フック）
│   ├── PlayAssist.cs         判定パイプライン: AutoPlay、AllPerfect、MaxScore、スコア反転、記録ブロック
│   ├── PauseWatch.cs         一時停止状態 (_pauseTime) 追跡 → オーバーレイ非表示、DebugLog 診断（5フック）
│   ├── Overlay.cs            uGUI イミディエイトモード描画（Box/Rgba、値キャッシュ）
│   ├── JudgmentBar.cs        判定バー
│   ├── KeyViewer.cs          キービューア
│   ├── NoteEffects.cs        速度カオス、ヒドゥン、フェード（使用時のみパッチ）
│   ├── CustomNoteSkin.cs     CustomNotes\*.png ノーツスキン
│   ├── RandomNoteSkin.cs     ゲーム内ノーツスキンのランダム適用
│   ├── CustomMarathon.cs     カスタム楽曲の連続プレイ
│   ├── CustomMusicSelect.cs  リザルト → 選曲リスト復帰時のカーソル位置
│   └── AttendancePopup.cs    出席報酬ウィンドウの自動表示オフ
├── Managers/
│   ├── AtomicFile.cs         .tmp → File.Move アトミック書き込み（失敗時は .tmp を整理）
│   ├── BuildFingerprint.cs   ゲームファイル指紋（サイズ・PE タイムスタンプ・メタデータヘッダ・ローダーバージョン）比較および実機確認追跡（純粋ロジック）
│   ├── CustomTrackManager.cs hwa スキャン（ワーカースレッド）・変更検知再スキャン、アルバム情報、譜面テキスト（キャッシュ）、TrackData 複製
│   ├── HwaStamp.cs           hwa/CustomNotes フォルダ変更検知指紋（ファイル名・サイズ・更新日時、純粋ロジック）
│   ├── CustomAudioManager.cs FMOD Core ストリーム再生/一時停止/音量
│   ├── ScoreMath.cs          MaxScore 範囲調整および int 飽和スコア換算（純粋ロジック）
│   ├── MediaOverrideManager.cs ジャケット非同期読み込み、BGA URL 差し替え
│   ├── ModConfig.cs          SaveCustomKey\config.txt 読み込み/マイグレーション
│   ├── ModConfigParser.cs    config.txt 純粋パース・色正規化・v7~v14 マイグレーションヘルパー（純粋ロジック）
│   ├── PatchResilience.cs    アップデート耐性（クロージャ・コルーチン動的探索、誤字双方向解決、ICF ガードによるパッチスキップ）
│   ├── IcfScanner.cs         実行時 ICF 検査（フック対象アドレスを共有する IL2CPP メソッド数、ビルド別キャッシュ）
│   ├── LambdaTranslator.cs   二重ラッパーラムダ翻訳機（Fast-Path キャッシュ + x64 ネイティブオフセットスマート翻訳）
│   ├── NativeLambdaScan.cs   ラムダ機械語から所有者 → 対象フィールドロードを検出（命令単位レジスタ追跡、純粋関数）
│   ├── X64Decoder.cs         最小 x64 命令長デコーダー（NativeLambdaScan 用、capstone 照合試験済み）
│   ├── PatchPreflight.cs     パッチ適用前事前 JIT 検査（外部ヘルパーコルーチン MoveNext() 含む、消失したインターロップメンバーのパッチをスキップ）
│   ├── PatchSignatureCheck.cs パッチ引数 ↔ フック対象シグネチャ照合、オーバーロード・変更シグネチャ選択（純粋リフレクション）
│   ├── ModLog.cs             ワーカースレッドログバッファ（メインスレッドで出力）
│   └── UpdateGuard.cs        Steam ビルド ID・PE タイムスタンプ検証および Unity 内部例外フォワーディング
├── Loaders/
│   ├── BmsParser.cs          BPM、最終ノーツ終了時刻、#TITLE/#ARTIST
│   ├── SxtgBmsConverter.cs   sxtg2 チャンネル → ゲームチャンネル、3桁値正規化
│   ├── PngDecoder.cs         マネージドコード PNG デコーダー（ワーカースレッド）
│   ├── TextDecoder.cs        UTF-8 以外のエンコーディング判別（楽曲情報、BMS）
│   └── TrackInfoParser.cs    info.txt / trackinfo.txt、タイトル・アーティスト正規化
└── Models/CustomAlbumInfo.cs アルバム1件のパスとメタデータ
```

## Harmony 適用方式

```text
[assembly: HarmonyDontPatchAll]          ← MelonLoader 自動 PatchAll を無効化（有効だと全フックが2回実行される）
Core.OnInitializeMelon
  ├─ CustomTrackManager.Initialize: hwa スキャンをワーカースレッドで開始（CustomNoteSkin PNG デコードもワーカースレッド）
  ├─ PatchResilience.ApplyAllPatches(HarmonyInstance, LoggerInstance, gameRoot)
       → パッチクラス検索は IsDefined（属性引数 typeof(ゲーム型) を解決しない — 型が消えても残りのパッチは適用）、準備はパッチごとに try
       → PatchPreflight.Check: パッチコード・コールグラフを事前 JIT（消えたインターロップメンバーがあればスキップ）
       → 対象解決 (TargetMethod / [HarmonyPatch]、オーバーロード・変更されたシグネチャはパッチ引数から選択して ManualTargets へ)
       → PatchSignatureCheck.Check: パッチ引数 ↔ 対象シグネチャ（値型不一致ならスキップ）
       → ネイティブアドレス収集 (+ NoteEffects 動的対象) → IcfScanner.Prepare（同一ビルドなら UserData キャッシュ）
       → 対象ごとに空スタブ (1~3バイト ret/xor/mov) または共有数 > 許容 ([IcfShared]、デフォルト 1) ならスキップ
       → 残りは CreateClassProcessor(type).Patch() または PatchManually
       → 1つが失敗しても残りは適用、ログ "[Harmony] 패치 N개 모두 적용 완료"
       → UpdateGuard.ReportPatchSummary: "업데이트 점검 결과:" 1行 + 指紋保存
  ├─ Core.CustomPlayReady: カスタム楽曲経路の必須パッチ5個がすべて適用されたか（1つでも欠ければ CUSTOM タブを作らない、v2.3.6）
  └─ (finally) CustomTrackManager.CompleteScan: スキャン結果・ログをメインスレッドで受け取る
```

例外が 2 つあります。
- `NoteEffects` の `NoteObject.set_HeadPosition` / `set_NoteLength` は毎フレーム・ノーツごとに呼ばれるため `[HarmonyPatch]` を付けず、プレイ開始時に必要なら `HarmonyInstance.Patch`、不要なら `Unpatch` します。
- パッチ対象は常に `typeof(...)` で指定します。`AccessTools.TypeByName` は全アセンブリを走査して黄色い警告を出します。

## 毎フレームコード

`Core.OnLateUpdate` の 1 か所のみで回り、プレイシーン (`Renewal_Play`) であるか、マラソンリザルトバナーが表示中の場合のみ実行されます（それ以外のシーンでは冒頭で即座に return）。

```text
OnLateUpdate (Renewal_Play またはマラソンリザルトバナー表示中のみ)
  ├─ NoteEffects.OnFrame()        レンダラースクロール倍率を 1 回読み取り（ヒドゥン/フェード用）
  ├─ CustomMarathon.Update(now)   リザルト画面 Esc / 自動進行（v2.3.5: オーバーレイに関係なく先に実行）
  ├─ Overlay.Begin()              キャンバス生存・画面サイズ・倍率は 30 フレームごとにのみ照会
  ├─ KeyViewer.Draw()             固定 35 Image プール（先行描画により判定バーティック増減によるインデックス移動を防止）
  ├─ JudgmentBar.Draw(now)
  ├─ CustomMarathon.Draw(now)
  └─ Overlay.End()                描画しなかったプールオブジェクトを非表示、順序が変わったフレームのみ再整列
```

その他の毎フレームフック: `JudgeProcessor.Judge` Prefix（セッション検知・オート）、`FinishProcessor.UpdatePatternTime` Prefix（楽曲終了時刻）。
この 2 か所は辞書参照レベルのことしか行いません。
