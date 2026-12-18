[한국어](../../docs/00-overview/PROJECT_OVERVIEW.md) · [English](../../docs-en/00-overview/PROJECT_OVERVIEW.md) · [日本語](PROJECT_OVERVIEW.md) · [简体中文](../../docs-zh-CN/00-overview/PROJECT_OVERVIEW.md)

> このドキュメントは韓国語版の翻訳です。

# プロジェクト概要

## 何をする MOD か

**SixtarGateMod** は、Sixtar Gate: STARTRAIL の現在の IL2CPP ビルドで動作する MelonLoader MOD です。
Mono 時代の MOD `sxtg2` が行っていた処理を IL2CPP 向けに作り直したことが出発点です。

次の 3 つが中心です。

1. **マイ楽曲プレイ**: `{ゲーム}\hwa\` フォルダの BMS 譜面、音源、動画、ジャケットをゲーム内の独立した **CUSTOM** タブでプレイします。
2. **プレイ補助**: オートプレイ、オールパーフェクト、スコア上限、判定バー、キービューア、ノーツ速度カオス、ヒドゥン/フェード、カスタム・ランダムノーツスキン、マラソン。
3. **オフライン保護**: サーバーメンテナンスのポップアップで終了しないようにし、スコアがサーバーに送信されないようブロックし、補助機能を使って出した記録は保存しません。

## 対象バージョン

| 項目 | 値 |
| --- | --- |
| ゲーム | Sixtar Gate: STARTRAIL (Steam AppID `1802720`) |
| Steam Build | `26945073` (`Release 1 (1028)`, 2026-11-27。以前: `26455233`, `26218612`) |
| エンジン | Unity `2022.3.50f1`, IL2CPP x64, メタデータ v31 |
| MOD ローダー | MelonLoader 0.7.3 (.NET 6) |
| MOD バージョン | 2.13.0 (`mod/Core.cs` の `MelonInfo`、`mod/SixtarGateMod.csproj` の `<Version>`) |

## sxtg2 との違い

| 項目 | sxtg2 (Mono) | SixtarGateMod (IL2CPP) |
| --- | --- | --- |
| コードアクセス | ゲームの C# をそのまま参照 | インターロップアセンブリ (`Il2Cpp*`) + ネイティブ関数解析 |
| パッチ | Prefix / Postfix / Transpiler | Prefix / Postfix のみ（Transpiler 不可） |
| プレイシーン | 旧バージョン `ManagerPlay` | リニューアル版 `Renewal_Play` (`StartrailPatternPlayer`) |
| 音源 | ゲームの BGM プレイヤー差し替え | FMOD Core ストリームで直接再生 |
| オーバーレイ | IMGUI (`OnGUI`) | uGUI キャンバス（IMGUI はビルドから除外済み） |
| 譜面 | ゲームノーツデータの直接注入 | BMS テキストをゲームの `BMSConverter` に渡す |

## リポジトリに含まれないもの

公開リポジトリのため、ゲームから抽出したファイルはアップロードしていません: `il2cpp_dump/`、`cpp2il_out/`、`src_dummy/`、`slices/`、`logs/`。
ローカルで生成する方法は [REVERSE_ENGINEERING.md](../03-development/REVERSE_ENGINEERING.md) にあります。
