[한국어](../../docs/00-overview/GLOSSARY.md) · [English](../../docs-en/00-overview/GLOSSARY.md) · [日本語](GLOSSARY.md) · [简体中文](../../docs-zh-CN/00-overview/GLOSSARY.md)

> このドキュメントは韓国語版の翻訳です。

# 用語集

| 用語 | 意味 |
| --- | --- |
| **IL2CPP** | Unity が C# を C++ に変換してネイティブコンパイルする方式。ゲームロジックは `GameAssembly.dll` 内に機械語として含まれる |
| **インターロップアセンブリ** | MelonLoader が生成する `Il2Cpp*` の C# ラッパー DLL。呼び出すと実際にはネイティブ関数へ渡される (`MelonLoader\Il2CppAssemblies`) |
| **RVA** | `GameAssembly.dll` 内の関数アドレス（イメージ基準）。`dump.cs` / `script.json` に記載されている |
| **ICF** | Identical Code Folding（同一コード畳み込み）。内容が同じ関数が 1 つのネイティブアドレスを共有する。そのアドレスをパッチすると他の関数もまとめてフックされる |
| **pe_slice** | 70MB の `GameAssembly.dll` から必要な関数だけを切り出して小さな PE を作るツール。REA/Ghidra 解析時間を短縮する |
| **REA** | 逆コンパイルツール MCP サーバー。Ghidra で疑似コードを生成する |
| **Prefix / Postfix** | Harmony パッチ。元関数の前後に割り込むコード。Prefix が `false` を返すと元関数をスキップする |
| **リニューアルプレイシーン** | 現在のプレイ画面 `Renewal_Play` (`StartrailPatternPlayer`, `JudgeProcessor`)。旧版 `ManagerPlayOld` と区別 |
| **Travel** | 通常の選曲プレイモード（ゲーム内名称 TRAVEL MODE） |
| **Solar / Lunar** | プレイスタイル。Solar = 7 レーン (`EPlayStyle.STANDARD`)、Lunar = 5 レーン (`EPlayStyle.LIGHT`) |
| **COMET / NOVA / SUPERNOVA / QUASAR / STARLIGHT** | 難易度 5 段階。Starlight は一部楽曲のみ ([DIFFICULTIES.md](../04-game-reference/DIFFICULTIES.md)) |
| **BLUESTAR / WHITESTAR / YELLOWSTAR / REDSTAR** | 判定 4 段階 (`EJudge` 0~3)。REDSTAR がミス |
| **ティック (Tick)** | ロングノーツを一定間隔で分割した判定単位。ロングノーツの胴体もティックごとに判定される |
| **SXGTBIN** | ゲーム公式楽曲のバイナリ譜面。カスタム楽曲はこの代わりに BMS テキストを使用する |
| **sxtg2 BMS** | sxtg2 MOD 用の BMS 形式。レーンをチャンネル (16/11/12/13/14/15/18) で、ノーツ種別を値 (01~05) で表現 |
| **hwa フォルダ** | `{ゲーム}\hwa\` カスタム楽曲フォルダ。サブフォルダ 1 つ = 1 曲 |
| **CUSTOM タブ** | 選曲カテゴリ行に MOD が追加するタブ。カスタム楽曲のみが入る |
| **ARKK** | ゲーム内通貨。出席報酬などで受け取る |
| **シイ (Shii)** | リザルト画面のデフォルト 3D キャラクター (`ShiiDefault` モデル) |
| **BACKND** | ゲームが使用しているサーバー SDK。ランキング、出席など |
