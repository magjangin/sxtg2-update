[한국어](../../docs/03-development/DEBUGGING_GUIDE.md) · [English](../../docs-en/03-development/DEBUGGING_GUIDE.md) · [日本語](DEBUGGING_GUIDE.md) · [简体中文](../../docs-zh-CN/03-development/DEBUGGING_GUIDE.md)

> このドキュメントは韓国語版の翻訳です。

# デバッグ

## 2 つのログ

| ログ | 見る場所 |
| --- | --- |
| `{ゲーム}\MelonLoader\Latest.log` | MOD ログ `[SixtarGateMod]`、パッチ数、マネージドコード例外 |
| `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log` | ゲーム内部 NRE、FMOD、サーバー通信 (`[BACKND]`)、`Debug.Log` |

ゲームの `Debug.Log` 文字列（例: `receivable attendance reward!!!`）は `script.json` の `ScriptString` から探せるため、ログ 1 行から該当コードへ逆引きできます。

## MOD ログ接頭辞

| 接頭辞 | 出所 |
| --- | --- |
| `[Boot]` | 起動段階失敗隔離、実行環境 1 行 (.NET ランタイム・MelonLoader・MOD DLL 時刻, v2.11.54) |
| `[Harmony]` | パッチ適用結果 (`[Harmony/Preflight]` 消失メンバー、`[Harmony/Signature]` 引数シグネチャ不一致、`[Harmony/Resolve]` 代替解決・オーバーロード、`[Harmony/ICFGuard]` 共有アドレス、`[Harmony/Owners]` 他 MOD と重複したパッチ (v2.11.53) を含む) |
| `[PropertyCloner]` | パッチ対象複製中のプロパティ複製失敗 (`DebugLog`) |
| `[UpdateGuard]` | Steam ビルド確認、ファイル指紋比較、Unity 例外伝達、実機確認記録 |
| `[LambdaTranslator]` | ラムダ/コルーチン翻訳辞書ヒットおよび機械語再翻訳 |
| `[ICFScan]` | 実行時 IL2CPP アドレス共有数スキャン |
| `[Scene]` | シーンロード |
| `[CustomCategory]`, `[CustomChart]` | CUSTOM タブ、譜面注入 |
| `[CustomTrackManager]` | hwa スキャン |
| `[BmsParser]`, `[TrackInfoParser]` | 譜面・`info.txt` 読み取り失敗（ファイルロック・サイズ超過等） |
| `[CustomAudio]` | FMOD ストリーム（一部は DebugLog） |
| `[MediaOverride]`, `[Jacket]`, `[MusicSelect]`, `[BGA]` | ジャケット・BGA（大部分は DebugLog） |
| `[FinishProcessor]` | 楽曲終了時刻 |
| `[PlayAssist]` | セッション開始、記録ブロック |
| `[Pause]` | 一時停止状態追跡、`DebugLog=1` 時に一時停止呼び出し・メニュー開放・ウィンドウフォーカスログ |
| `[Overlay]`, `[KeyViewer]`, `[JudgmentBar]` | オーバーレイ |
| `[NoteEffects]`, `[CustomNoteSkin]`, `[RandomNoteSkin]` | ノーツ |
| `[Marathon]`, `[CustomMarathon]` | マラソン |
| `[OfflineBypass]`, `[Unlock]` | サーバーブロック・ローカルセーブ、アンロック |
| `[Attendance]` | 出席ウィンドウ省略 |
| `[Config]` | 設定ファイル（値エラー・不明キー警告） |

`config.txt` の `DebugLog=1` なら選曲・ジャケット・音源のような頻繁に起こる処理も出力されます。コンソール出力もコストなので普段はオフにします。

## よく使う確認方法

- **フックが呼ばれているか:** Prefix 1 行目に `Core.DebugLog` を入れて `DebugLog=1`。
- **2 回呼ばれているか:** 同じタイムスタンプに同じ行が 2 回 → Harmony 二重適用 ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md) 5 番)。
- **おかしな画面で呼ばれているか:** ICF。`UserData/SixtarGateMod.IcfCounts.txt`（実行時検査結果）または `script.json` でアドレス重複を確認。
- **値が後で上書きされるか:** 非同期コールバック。コールバック Postfix または再適用コルーチン。
- **パフォーマンス:** 毎フレームフック内で Unity 値型ヘルパー、`GetComponent`、`FindObjectOfType`、文字列補間、`File.Exists` を探します。

## ゲームを固定状態でテストする

- モード選択進入時の出席ウィンドウ: `SkipAttendancePopup`
- サーバーメンテナンス中でも実行: オフラインガード
- 記録を汚さない: AutoPlay/AllPerfect/MaxScore をオンにすると保存が自動ブロックされます
