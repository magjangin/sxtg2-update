[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> このドキュメントは韓国語版の翻訳です。

# SixtarGateMod ドキュメント

Sixtar Gate: STARTRAIL（Unity IL2CPP）向け MelonLoader MOD **SixtarGateMod** のドキュメント集です。
Mono 時代の MOD `sxtg2` のドキュメント構成（`sxtg2 カスタム README`）に沿って整理しています。

基準時点: 2026-12-17、Steam Build `26945073` (v2.13.0)、MOD ソース `mod/`。

## 最初に読むドキュメント

| ドキュメント | 内容 |
| --- | --- |
| [01-user-guide/FAQ.ja.md](01-user-guide/FAQ.ja.md) | **よくある質問**（オールパーフェクトのライト、難易度、DLC スキン、リザルト画面のシイ、MOD の説明など） |
| [CURRENT_STATUS.ja.md](CURRENT_STATUS.ja.md) | 現在動作するもの / 実機確認の有無 / 最近の変更 |
| [00-overview/PROJECT_OVERVIEW.ja.md](00-overview/PROJECT_OVERVIEW.ja.md) | この MOD が行うことの全体像 |
| [01-user-guide/INSTALL_AND_LAYOUT.ja.md](01-user-guide/INSTALL_AND_LAYOUT.ja.md) | インストールと `hwa` フォルダ構成 |
| [01-user-guide/CONFIG_REFERENCE.ja.md](01-user-guide/CONFIG_REFERENCE.ja.md) | `config.txt` の全キー |
| [04-game-reference/MODE_SELECT.ja.md](04-game-reference/MODE_SELECT.ja.md) | ゲームのモード選択画面の説明 |
| [03-development/IL2CPP_PITFALLS.ja.md](03-development/IL2CPP_PITFALLS.ja.md) | コードを修正する前に必ず読むべき落とし穴一覧 |

## フォルダ構成

```text
docs/
├── README.md               ← 韓国語原文（日本語版は README.ja.md）
├── CURRENT_STATUS.md
├── 00-overview/            # 概要、構成、データフロー、用語
├── 01-user-guide/          # FAQ、インストール・フォルダ配置、設定キー、トラブルシューティング
├── 02-systems/             # 機能別の動作原理（フック対象、理由）
├── 03-development/         # コード構成、ビルド・配布、IL2CPP の落とし穴、解析方法、デバッグ
├── 04-game-reference/      # ゲーム自体の情報（モード、リザルト演出、スキン、DLC、難易度、イベント）
├── handover/               # AGENTS.md から分離したビルド・フック・設計意図・失敗履歴・運用詳細（韓国語）
└── 90-archive/             # 初期解析メモ（最新ではありません・韓国語）
```

## 全一覧

**00-overview**
- [PROJECT_OVERVIEW.ja.md](00-overview/PROJECT_OVERVIEW.ja.md): 目標、機能一覧、対象ゲームバージョン
- [ARCHITECTURE.ja.md](00-overview/ARCHITECTURE.ja.md): モジュール構成と Harmony 適用方式
- [DATA_FLOW.ja.md](00-overview/DATA_FLOW.ja.md): 曲選択からリザルトまでのフロー図
- [GLOSSARY.ja.md](00-overview/GLOSSARY.ja.md): 用語集

**01-user-guide**
- [FAQ.ja.md](01-user-guide/FAQ.ja.md): よくある質問
- [INSTALL_AND_LAYOUT.ja.md](01-user-guide/INSTALL_AND_LAYOUT.ja.md)
- [CONFIG_REFERENCE.ja.md](01-user-guide/CONFIG_REFERENCE.ja.md)
- [TROUBLESHOOTING.ja.md](01-user-guide/TROUBLESHOOTING.ja.md)

**02-systems**
- [CUSTOM_TRACKS.ja.md](02-systems/CUSTOM_TRACKS.ja.md): CUSTOM タブ、トラックデータ複製、曲選択補正
- [BMS_CONVERSION.ja.md](02-systems/BMS_CONVERSION.ja.md): sxtg2 BMS → ゲーム BMS、3 桁チャート
- [PLAY_PIPELINE.ja.md](02-systems/PLAY_PIPELINE.ja.md): プレイシーン遷移、チャート注入、曲終了タイミング
- [AUDIO_SYSTEM.ja.md](02-systems/AUDIO_SYSTEM.ja.md): FMOD Core ストリーム、プレビュー、音量
- [MEDIA_SYSTEM.ja.md](02-systems/MEDIA_SYSTEM.ja.md): ジャケット、一覧サムネイル、BGA
- [PLAY_ASSIST.ja.md](02-systems/PLAY_ASSIST.ja.md): オート、オールパーフェクト、スコア、記録ブロック
- [PLAY_OVERLAY.ja.md](02-systems/PLAY_OVERLAY.ja.md): 判定バー、キービューアー、一時停止の非表示
- [NOTE_EFFECTS_AND_SKINS.ja.md](02-systems/NOTE_EFFECTS_AND_SKINS.ja.md): 速度カオス、ヒドゥン/フェード、ノートスキン
- [OFFLINE_AND_UNLOCK.ja.md](02-systems/OFFLINE_AND_UNLOCK.ja.md): サーバー遮断、アンロック、出席ポップアップ
- [HOOK_TABLE.ja.md](02-systems/HOOK_TABLE.ja.md): フック全体表（RVA、種類、ファイル）

**03-development**
- [CODE_STRUCTURE.ja.md](03-development/CODE_STRUCTURE.ja.md)
- [BUILD_AND_DEPLOY.ja.md](03-development/BUILD_AND_DEPLOY.ja.md)
- [IL2CPP_PITFALLS.ja.md](03-development/IL2CPP_PITFALLS.ja.md)
- [REVERSE_ENGINEERING.ja.md](03-development/REVERSE_ENGINEERING.ja.md)
- [DEBUGGING_GUIDE.ja.md](03-development/DEBUGGING_GUIDE.ja.md)
- [HANDOVER_NOTES.ja.md](03-development/HANDOVER_NOTES.ja.md): 詳細な技術調査・オフセット・失敗履歴アーカイブ
- [PROGRESS.md](../PROGRESS.md)（韓国語）: 初期段階別の作業履歴（日付時点の状態のため現在の状態は `CURRENT_STATUS.ja.md`）
- [AUDIT_2026-11-09.ja.md](03-development/AUDIT_2026-11-09.ja.md): 監査記録 — 中国語メタデータの制約、アップデート耐性に残る穴、ドキュメント訂正一覧
- [REVIEW_2026-11-10.ja.md](03-development/REVIEW_2026-11-10.ja.md): コードレビュー — 実行時 ICF 検査（`IcfScanner`）、バグ 7 件、ボトルネック、実機検証結果
- [REVIEW_2026-11-12.ja.md](03-development/REVIEW_2026-11-12.ja.md): コードレビュー — ラムダ検索強化（外側型ラムダ、レジスタ追跡機械語照合 `NativeLambdaScan`、事前検証）、オフライン試験 `tools/lambdascan`、実機起動 3 回
- [REVIEW_2026-11-14.ja.md](03-development/REVIEW_2026-11-14.ja.md): コードレビュー — 起動ボトルネック実測、ラムダ機械語照合の命令単位化（`X64Decoder`、capstone 照合）、`FindMethodInType` の事前組み込み、事前 JIT 検査（`PatchPreflight`）、実機起動 2 回
- [REVIEW_2026-11-15.ja.md](03-development/REVIEW_2026-11-15.ja.md): コードレビュー — 起動メインスレッド負荷（モジュール列挙、`hwa` スキャン・ノートスキン復号のワーカースレッド化）、判定バー OFF 時プレイでの蓄積、レガシーフック静的呼び出し解析（`xrefs.py`、維持決定）
- [REVIEW_2026-11-16.ja.md](03-development/REVIEW_2026-11-16.ja.md): コードレビュー — アップデート指紋比較（メタデータ・UnityPlayer サイズ）、起動完了チェック結果の 1 行要約、`BuildFingerprint` オフライン試験
- [REVIEW_2026-11-18.ja.md](03-development/REVIEW_2026-11-18.ja.md): コードレビュー — 同一サイズ変更の検知（PE リンク時刻、メタデータバージョン・ヘッダハッシュ）、カスタム曲のリザルト画面到達時に実機確認を自動記録（`verifiedPlay`）
- [REVIEW_2026-11-19.ja.md](03-development/REVIEW_2026-11-19.ja.md): コードレビュー — パッチ引数 ↔ フック対象シグネチャ照合（`PatchSignatureCheck`）、オーバーロード追加への対応、オフライン照合ツール `tools/sigcheck`
- [REVIEW_2026-11-22.ja.md](03-development/REVIEW_2026-11-22.ja.md): 空 `catch` 12 箇所の整理、`PngDecoder` ピクセル上限、テスト 71 件（PNG・AtomicFile・ソース規則）、v2.3.1
- [REVIEW_2026-11-23.ja.md](03-development/REVIEW_2026-11-23.ja.md): 引数型指定フック対象のシグネチャ変更代替解決（`PickChangedSignature`）、代替解決時の点検結果警告、毎フレーム・毎ノートの Unity null 比較除去、テスト 74 件、v2.3.2 / 追加点検: ローダーバージョン指紋、CUSTOM 大文字・小文字無視比較、テスト 77 件、v2.3.3
- [REVIEW_2026-11-24.ja.md](03-development/REVIEW_2026-11-24.ja.md): `hwa\` 増分再スキャン、ジャケット差し替えの再起動なし反映、v2.3.4 / 第 2 回全ファイル深層監査（アップデート耐性・ボトルネック・バグ・ドキュメント最新化、テスト 94 件）、v2.3.5
- [REVIEW_2026-11-25.ja.md](03-development/REVIEW_2026-11-25.ja.md): 第 3 回全ファイル監査 — カスタム曲パスパッチが片側のみの場合は CUSTOM タブ非表示、ノート位置フックのラッパー割り当て除去、フェード中の音量呼び出し除去、テスト 95 件、v2.3.6 / 第 6 章第 2 次点検 — 判定バー形状失敗キャッシュ、ジャケット二重復号除去、ランダムノートスキン setter 縮小、寄贈曲選択耐性、v2.3.7
- [REVIEW_2026-11-26.ja.md](03-development/REVIEW_2026-11-26.ja.md): 管理者点検 — `hwa` フォルダ指紋不一致と `MaxScore` オーバーフロー修正、メタデータ正規化 Fast-Path、v2.3.8〜v2.3.9
- [REVIEW_2026-11-27.ja.md](03-development/REVIEW_2026-11-27.ja.md): 深層最適化 — 判定バーメモリコピー除去、BMS 最大解像度 3072 ガード、CJK エンコーディングキャッシュ、フィールド注入の大文字・小文字耐性、カスタムノートホットリロード、テスト 111 件、v2.4.0
- [REVIEW_2026-12-01.ja.md](03-development/REVIEW_2026-12-01.ja.md): 2026-12-01 全数監査 — パッチ基盤・静的ツール（v2.4.4）、ランタイムホットパス・ステートマシン（v2.4.5）、ローダー・ツール・ドキュメント整合性（v2.4.6）
- [REVIEW_2026-12-02.ja.md](03-development/REVIEW_2026-12-02.ja.md): 2026-12-02 5 回連続監査および改善（v2.4.7 〜 v2.5.1）
- [REVIEW_2026-12-05.ja.md](03-development/REVIEW_2026-12-05.ja.md): 2026-12-05 全数監査およびオフライン保存（Steam Cloud/DLC）・パッチ基盤・ツール・テスト（184 件）補強（v2.6.0）
- [REVIEW_2026-12-06.ja.md](03-development/REVIEW_2026-12-06.ja.md): 2026-12-06 10 回連続監査（v2.6.1 〜 v2.7.0） — 回次別の章
- [REVIEW_2026-12-06_2.ja.md](03-development/REVIEW_2026-12-06_2.ja.md): 2026-12-06〜07 第 2 回 10 回連続監査（v2.7.1 〜 v2.8.0） — 11〜20 章、末尾に総括
- [REVIEW_2026-12-07.ja.md](03-development/REVIEW_2026-12-07.ja.md): 2026-12-07 第 3 回 10 回連続監査（v2.8.1 〜 v2.9.0） — 21〜30 章、末尾に総括
- [REVIEW_2026-12-09.ja.md](03-development/REVIEW_2026-12-09.ja.md): 2026-12-09 第 4 回 10 回連続監査（v2.9.1 〜 v2.10.0） — 31〜40 章、末尾に総括
- [REVIEW_2026-12-10.ja.md](03-development/REVIEW_2026-12-10.ja.md): 2026-12-10 第 5 回 10 回連続監査（v2.10.1 〜 v2.11.0） — 41〜50 章、末尾に総括
- [REVIEW_2026-12-12.ja.md](03-development/REVIEW_2026-12-12.ja.md): 2026-12-12 15 回連続監査（v2.11.35 〜 v2.11.49）および後続（v2.11.50、100 回目 v2.11.51） — 85〜100 章、回次共通手順・候補探索方法（51〜84 回は CHANGELOG のみ）
- [REVIEW_2026-12-14.ja.md](03-development/REVIEW_2026-12-14.ja.md): 2026-12-14 15 回連続監査（v2.11.52 〜 v2.11.66） — 101〜115 章
- [REVIEW_2026-12-16.ja.md](03-development/REVIEW_2026-12-16.ja.md): 2026-12-16 20 回連続監査（v2.12.0 〜 v2.12.19） — 116〜135 章
- [REVIEW_2026-12-17.ja.md](03-development/REVIEW_2026-12-17.ja.md): 2026-12-17 フルコース 5 回反復（v2.12.19 → v2.12.20） — 136〜140 章

**handover**（韓国語）
- [game-and-decompile.md](handover/game-and-decompile.md): ゲームビルド・検証履歴、UpdateGuard、ダンプ・デコンパイル経路
- [hooks-summary.md](handover/hooks-summary.md): 主要フックターゲット・RVA・モジュール別動作要約
- [rationale.md](handover/rationale.md): 設計意図および迂回戦略（Rationale）
- [dead-ends.md](handover/dead-ends.md): 試して失敗したもの（Dead Ends）
- [build-release-ops.md](handover/build-release-ops.md): ビルド・CI・sigcheck・リリース・ログ・セーブバックアップ・配布規則

**04-game-reference**
- [MODE_SELECT.ja.md](04-game-reference/MODE_SELECT.ja.md): モード 7 種とテーマ 8 種
- [RESULT_ANIMATIONS.ja.md](04-game-reference/RESULT_ANIMATIONS.ja.md): リザルト画面のシイ（Shii）演出と特殊曲
- [SKINS.ja.md](04-game-reference/SKINS.ja.md): ギア / ノートスキンのペア
- [DLC.ja.md](04-game-reference/DLC.ja.md): DLC 11 種の構成
- [DIFFICULTIES.ja.md](04-game-reference/DIFFICULTIES.ja.md): 難易度 5 段階と Starlight
- [EVENTS.ja.md](04-game-reference/EVENTS.ja.md): エイプリルフールの痕跡、ゲーム内蔵のノート揺れ

**90-archive**（韓国語）
- [hooks_initial_candidates.md](90-archive/hooks_initial_candidates.md): プロジェクト初期のフック候補メモ

## ドキュメントの信頼度

- 技術引き継ぎの原本はリポジトリルートの [AGENTS.md](../AGENTS.md)（韓国語）です。このフォルダはその内容をトピック別に詳しく解説したものです。両者が異なる場合は `AGENTS.md` とコードを信頼してください。
- ゲームデータから読み取った値（スキン、モード、リザルト演出）は、`sharedassets0.assets`、`level5~12`、`contents_assets_all_*.bundle` を UnityPy で直接読み取って確認しました。読み取り方法は [REVERSE_ENGINEERING.ja.md](03-development/REVERSE_ENGINEERING.ja.md) にあります。
- 「実機未確認」の表示が付いた機能は、ビルド・配布のみ行っており、ゲーム内で直接確認していないものです。
