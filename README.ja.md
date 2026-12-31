[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> この文書は韓国語 README の翻訳です。

# SixtarGateMod — Sixtar Gate: STARTRAIL カスタム楽曲 & プレイ補助 MOD

**Sixtar Gate: STARTRAIL**（Steam、Unity IL2CPP）用の [MelonLoader](https://github.com/LavaGang/MelonLoader) MOD です。
Mono 時代の MOD **sxtg2** の機能を、現在の IL2CPP ビルドに移植しました。自分のコンピューターにある BMS 譜面、音源、動画、ジャケットを、ゲーム内でそのままプレイできます。

> 個人が制作した非公式ファンメイド MOD であり、Lyrebird Studio とは関係ありません。ゲームファイル、ダンプ、逆コンパイルしたコードはこのリポジトリには含まれていません。

## 主な機能

**カスタム楽曲**
- 選曲画面に専用の **CUSTOM** タブが追加されます。公式カテゴリ（ALL TRACKS など）にはカスタム楽曲が混ざりません。
- `hwa\` フォルダの楽曲を自動で読み込みます。譜面、音源（プレビューを含む）、背景動画（BGA）、ジャケットを使えます。
- sxtg2 形式の BMS（レーンチャンネル 16/11/12/13/14/15/18、3 桁の `#WAV001` を使う譜面を含む）をゲームの形式に自動変換します。
- `#RANDOM`/`#IF`・`#SWITCH` の分岐がある BMS は 1 番の分岐（`#SETRANDOM n`・`#SETSWITCH n` なら n 番）だけを読みます。毎回同じ譜面になります。
- 楽曲の長さは、最後のノーツと音源の長さのうち長い方に合わせます。ノーツが終わっても、音楽が終わるまでプレイが続きます。
- ロード画面、一時停止画面、リザルト画面にもカスタムジャケットが表示されます。
- **マラソン**: カスタム楽曲を 1 曲始めると、残りのカスタム楽曲がランダムな順番で続けて流れます。

**プレイ補助**（`SaveCustomKey\config.txt`）
- オートプレイ、オールパーフェクト、スコア上限（MaxScore）の変更、スコア反転カウントダウン
- リアルタイム判定バー（横／縦、形状を選択可能）とキービューア
- ノーツ速度カオス、ヒドゥン、フェードイン／アウト
- カスタムノーツスキン（PNG）、ランダムノーツスキン（ゲーム内のスキンをノーツごとにランダムで）

**記録の保護**
- カスタム楽曲をプレイしたり、オートプレイ・オールパーフェクト・スコア上限の変更をオンにしたりすると、ローカル記録の保存（アドベンチャーを含む）が常にブロックされます（`BlockSave`）。
- スコアはランキングサーバーに送信しません。サーバーメンテナンスのポップアップによってゲームが終了することはなく、Steam のオフライン環境では Steam Cloud のセーブも `UserData\SixtarGateMod.OfflineSave\` へローカルで迂回します。

## 必要環境

| 項目 | バージョン |
| --- | --- |
| ゲーム | Sixtar Gate: STARTRAIL（Steam AppID `1802720`、Build ID `26218612`、`26455233`、`26945073`、`27780741` で確認済み） |
| MOD ローダー | MelonLoader **0.7.5** または 0.7.3（.NET 6） |
| ビルド時 | .NET SDK 8.0 以降（MOD 本体は `net6.0` ターゲット、単体テスト・ツールは `net8.0`） |

ゲームがアップデートされると関数のアドレスや構造が変わるため、MOD が動作しなくなることがあります。

## インストール

1. ゲームフォルダに MelonLoader 0.7.5 をインストールし、ゲームを一度起動します。`MelonLoader\Il2CppAssemblies` が作成されます。
2. `SixtarGateMod.dll` を `{ゲームフォルダ}\Mods\` に入れます。自分でビルドする方法は下に記載しています。
3. ゲームを起動すると、次のフォルダとファイルが自動で作成されます。
   - `{ゲームフォルダ}\hwa\` — カスタム楽曲フォルダ
   - `{ゲームフォルダ}\SaveCustomKey\config.txt` — 設定ファイル
   - `{ゲームフォルダ}\CustomNotes\` — カスタムノーツスキンフォルダ

> ゲームの実行中は `Mods\SixtarGateMod.dll` がロックされているため、上書きできません。ゲームを終了してから差し替えてください。

## カスタム楽曲の追加

楽曲 1 曲につき、`hwa\` の下にフォルダを 1 つ作ります。フォルダ名がその楽曲の ID になります。

```
{ゲームフォルダ}\hwa\
└── 하얀 그리움\
    ├── chart.bms         ← 譜面（.bms / .bme / .bml、フォルダ内の最初のファイル）
    ├── info.txt          ← 楽曲情報（任意）
    ├── music.ogg         ← ゲーム内音源（.ogg / .mp3 / .wav）
    ├── demo.ogg          ← 選曲画面のプレビュー（任意、なければ music を使用）
    ├── video.mp4         ← 背景動画（bg.mp4 でも可、任意）
    └── thumbnail.png     ← ジャケット（thumb / jacket の .png .jpg でも可、任意）
```

ファイル名が決められた名前と異なる場合は、フォルダ内にある同じ種類の最初のファイルを使います。

`info.txt`（または `trackinfo.txt`、`{譜面名}.txt`）の例:

```
곡 제목: 하얀 그리움
아티스트: 누군가
난이도: 3, 6, 9, 12
```

`title` / `artist` / `level` のような英語のキーも使えます。難易度は COMET、NOVA、SUPERNOVA、QUASAR の順です。

## 設定（`SaveCustomKey\config.txt`）

ファイルを保存すると、**次の楽曲から**適用されます。ゲームを再起動する必要はありません。オン／オフの値は `1/0`、`true/false`、`켜짐/꺼짐`（韓国語のオン／オフ）、`on/off` のいずれも受け付けます。ファイル内に項目ごとの説明があります。

| キー | デフォルト値 | 説明 |
| --- | --- | --- |
| `AutoPlay` | 0 | オートプレイ |
| `AllPerfect` | 0 | すべての判定を BLUESTAR に |
| `BlockSave` | 1 | ローカル記録の保存をブロック（補助機能をオンにすると常にブロック） |
| `MaxScore` | 1000000 | 満点の基準値 |
| `ScoreInvertCountdown` | 1 | ゲームの「スコア反転」をオンにしたとき、獲得したスコアの分だけ減っていき 0 で終わる |
| `EnableJudgmentBar` | 1 | 判定バー（`JudgmentBarVertical`、`JudgmentBarShape`、`JudgmentBarSide` …） |
| `EnableKeyViewer` | 1 | キービューア（`KeyViewerPressedColor` など、`#RRGGBB` または色名） |
| `CustomNotes` / `RandomNoteSkin` | 1 / 0 | カスタムノーツスキン／ランダムノーツスキン |
| `NoteSpeedChaos` | 0 | ノーツごとに異なる落下速度（`…Min`、`…Max`、`…PerLane`） |
| `Hidden`, `FadeIn`, `FadeOut` | 0 | レーンを隠す。ゲームを起動するたびに 0 に戻ります |
| `CustomMarathon` | 0 | カスタム楽曲マラソン（`CustomMarathonAutoNext` 秒後に自動で進行） |
| `SkipAttendancePopup` | 1 | モード選択画面の出席報酬ウィンドウを自動で表示しない（報酬は受け取っていない状態のまま残ります） |
| `DebugLog` | 0 | 詳細なログ |

ノーツの揺れとサドゥンはゲームのオプション（「ノーツの揺れ設定」「シーリングダウン」）に既にあるため、MOD では扱いません。

## カスタムノーツスキン（`CustomNotes\`）

| ファイル | 適用先 |
| --- | --- |
| `Blue.png` | LL / L / R / RR ノーツの頭 |
| `Red.png` | LT / RT ノーツの頭 |
| `Gate.png` | GATE ノーツの頭（なければ Blue） |
| `Hold.png`, `BlueHold.png`, `RedHold.png` | ロングノーツの胴体 |
| `Tail.png`, `BlueTail.png`, `RedTail.png` | ロングノーツの終端 |

## 自分でビルドする

`mod\SixtarGateMod.csproj` は `$(GameDir)` の下にある MelonLoader・Interop の DLL を参照します（デフォルト `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`）。ゲームのパスが異なる場合は、環境変数 `SIXTAR_GAME_DIR` を設定するか、`mod\Directory.Build.props.user` で `<GameDir>` を上書きしてください。

```powershell
dotnet build mod\SixtarGateMod.csproj
```

`$(GameDir)\Mods` フォルダがあれば、ビルド後に `SixtarGateMod.dll` を自動でコピーします（スキップするには `-p:SkipDeploy=true`）。

純粋モジュールの単体テスト（ゲームの DLL は不要）:

```powershell
dotnet test tests\SixtarGateMod.Tests\SixtarGateMod.Tests.csproj
```

ログは `{ゲームフォルダ}\MelonLoader\Latest.log` に記録されます。起動時に `[Harmony] 패치 N개 모두 적용 완료`（「N 個のパッチをすべて適用完了」）が表示されれば正常です。

## プロジェクト構成

```
mod/
├── Core.cs                 エントリーポイント、CUSTOM タブ、プレイ開始、譜面の注入、楽曲の終了、プレビュー
├── Features/               プレイ補助、オフライン迂回、アンロック、ジャケット/BGA、判定バー、キービューア、一時停止の検出、オーバーレイ、ノーツ効果、スキン、マラソン
├── Managers/               カスタム楽曲のスキャン、オーディオ（FMOD Core ストリーム）、ジャケット/動画、設定ファイル、アップデート耐性
├── Loaders/                BMS の長さ/BPM の読み取り、sxtg2 → ゲーム BMS 変換、PNG デコーダー、楽曲情報
└── Models/
tests/SixtarGateMod.Tests/  純粋モジュールの xUnit 単体テスト（CI 連携）
AGENTS.md                   技術引き継ぎドキュメント（フック一覧、設計理由、失敗した試み）
docs/                       トピック別ドキュメント（docs/README.md から）
tools/datadump/             ゲームデータ確認用の UnityPy スクリプト
tools/version_diff/         ゲームアップデート後の変更点チェック（check_update.ps1, icf_check.py, dis.py, xrefs.py）
tools/bodycheck/            ゲームの DLL なしで MOD 本体の net6 コンパイルを検査（CI 連携）
tools/playtest/             実機の自動チェック: テスト曲を自動演奏しノート時刻を照合（`run.py`）
tools/sigcheck/             パッチ引数 ↔ 新しいインターロップのシグネチャ + IL トークン（`CheckTokens`）のオフライン照合
tools/lambdascan/           ラムダの機械語照合のオフラインテスト
tools/release.ps1           バージョン確認・ビルド・テスト・sigcheck・DLL の準備・GitHub リリースの公開
```

わからないことがあれば、まず[よくある質問](docs-ja/01-user-guide/FAQ.md)を確認してください。より詳しいドキュメントは [docs-ja/](docs-ja/README.md) にあります。設定キーの全一覧、機能ごとの動作原理、フック表、IL2CPP の落とし穴、ゲーム自体の情報（モード選択、リザルト画面の演出、スキン、DLC）をトピック別に分けています。技術引き継ぎの原本は [AGENTS.md](AGENTS.md)（韓国語）です。

## 注意

- ゲームファイルを変更せず、実行中にのみ動作します。`Mods\SixtarGateMod.dll` を削除すれば元の状態に戻ります。
- 補助機能で出したスコアは、保存やサーバーへの送信がされないようブロックされています。この動作を変更してランキングに載せないでください。
- カスタム楽曲の音源、動画、画像の著作権はそれぞれの権利者にあります。自分が権利を持つファイルのみを使用してください。
