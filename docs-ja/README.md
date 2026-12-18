[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](README.md) · [简体中文](../docs-zh-CN/README.md)

> このドキュメントは韓国語版の翻訳です。

# SixtarGateMod ドキュメント

Sixtar Gate: STARTRAIL（Unity IL2CPP）向け MelonLoader MOD **SixtarGateMod** のドキュメント集です。
Mono 時代の MOD `sxtg2` のドキュメント構成（`sxtg2 カスタム README`）に沿って整理しています。

基準時点: 2026-12-17、Steam Build `26945073` (v2.13.0)、MOD ソース `mod/`。

## 最初に読むドキュメント

| ドキュメント | 内容 |
| --- | --- |
| [01-user-guide/FAQ.md](01-user-guide/FAQ.md) | **よくある質問**（オールパーフェクトのライト、難易度、DLC スキン、リザルト画面のシイ、MOD の説明など） |
| [CURRENT_STATUS.md](CURRENT_STATUS.md) | 現在動作するもの / 実機確認の有無 / 最近の変更 |
| [00-overview/PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md) | この MOD が行うことの全体像 |
| [01-user-guide/INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md) | インストールと `hwa` フォルダ構成 |
| [01-user-guide/CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md) | `config.txt` の全キー |
| [04-game-reference/MODE_SELECT.md](04-game-reference/MODE_SELECT.md) | ゲームのモード選択画面の説明 |
| [03-development/IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md) | コードを修正する前に必ず読むべき落とし穴一覧 |

## フォルダ構成

```text
docs-ja/
├── README.md               ← このドキュメント（韓国語原文は ../docs/README.md）
├── CURRENT_STATUS.md
├── 00-overview/            # 概要、構成、データフロー、用語
├── 01-user-guide/          # FAQ、インストール・フォルダ配置、設定キー、トラブルシューティング
├── 02-systems/             # 機能別の動作原理（フック対象、理由）
├── 03-development/         # コード構成、ビルド・配布、IL2CPP の落とし穴、解析方法、デバッグ
└── 04-game-reference/      # ゲーム自体の情報（モード、リザルト演出、スキン、DLC、難易度、イベント）
../docs/
├── handover/               # AGENTS.md から分離したビルド・フック・設計意図・失敗履歴・運用詳細（韓国語）
└── 90-archive/             # 初期解析メモ（最新ではありません・韓国語）
```

## 全一覧

**00-overview**
- [PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md): 目標、機能一覧、対象ゲームバージョン
- [ARCHITECTURE.md](00-overview/ARCHITECTURE.md): モジュール構成と Harmony 適用方式
- [DATA_FLOW.md](00-overview/DATA_FLOW.md): 曲選択からリザルトまでのフロー図
- [GLOSSARY.md](00-overview/GLOSSARY.md): 用語集

**01-user-guide**
- [FAQ.md](01-user-guide/FAQ.md): よくある質問
- [INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md)
- [CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md)
- [TROUBLESHOOTING.md](01-user-guide/TROUBLESHOOTING.md)

**02-systems**
- [CUSTOM_TRACKS.md](02-systems/CUSTOM_TRACKS.md): CUSTOM タブ、トラックデータ複製、曲選択補正
- [BMS_CONVERSION.md](02-systems/BMS_CONVERSION.md): sxtg2 BMS → ゲーム BMS、3 桁チャート
- [PLAY_PIPELINE.md](02-systems/PLAY_PIPELINE.md): プレイシーン遷移、チャート注入、曲終了タイミング
- [AUDIO_SYSTEM.md](02-systems/AUDIO_SYSTEM.md): FMOD Core ストリーム、プレビュー、音量
- [MEDIA_SYSTEM.md](02-systems/MEDIA_SYSTEM.md): ジャケット、一覧サムネイル、BGA
- [PLAY_ASSIST.md](02-systems/PLAY_ASSIST.md): オート、オールパーフェクト、スコア、記録ブロック
- [PLAY_OVERLAY.md](02-systems/PLAY_OVERLAY.md): 判定バー、キービューアー、一時停止の非表示
- [NOTE_EFFECTS_AND_SKINS.md](02-systems/NOTE_EFFECTS_AND_SKINS.md): 速度カオス、ヒドゥン/フェード、ノートスキン
- [OFFLINE_AND_UNLOCK.md](02-systems/OFFLINE_AND_UNLOCK.md): サーバー遮断、アンロック、出席ポップアップ
- [HOOK_TABLE.md](02-systems/HOOK_TABLE.md): フック全体表（RVA、種類、ファイル）

**03-development**
- [CODE_STRUCTURE.md](03-development/CODE_STRUCTURE.md)
- [BUILD_AND_DEPLOY.md](03-development/BUILD_AND_DEPLOY.md)
- [IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md)
- [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md)
- [DEBUGGING_GUIDE.md](03-development/DEBUGGING_GUIDE.md)
- [HANDOVER_NOTES.md](03-development/HANDOVER_NOTES.md): 詳細な技術調査・オフセット・失敗履歴アーカイブ
- [PROGRESS.md](../PROGRESS.md)（韓国語）: 初期段階別の作業履歴（日付時点の状態のため現在の状態は `CURRENT_STATUS.md`）
- [AUDIT_2026-11-09.md](03-development/AUDIT_2026-11-09.md): 監査記録 — 中国語メタデータの制約、アップデート耐性に残る穴、ドキュメント訂正一覧
- [REVIEW_2026-11-10.md](03-development/REVIEW_2026-11-10.md): コードレビュー — 実行時 ICF 検査（`IcfScanner`）、バグ 7 件、ボトルネック、実機検証結果
- [REVIEW_2026-11-12.md](03-development/REVIEW_2026-11-12.md): コードレビュー — ラムダ検索強化（外側型ラムダ、レジスタ追跡機械語照合 `NativeLambdaScan`、事前検証）、オフライン試験 `tools/lambdascan`、実機起動 3 回
- [REVIEW_2026-11-14.md](03-development/REVIEW_2026-11-14.md): コードレビュー — 起動ボトルネック実測、ラムダ機械語照合の命令単位化（`X64Decoder`、capstone 照合）、`FindMethodInType` の事前組み込み、事前 JIT 検査（`PatchPreflight`）、実機起動 2 回
- [REVIEW_2026-11-15.md](03-development/REVIEW_2026-11-15.md): コードレビュー — 起動メインスレッド負荷（モジュール列挙、`hwa` スキャン・ノートスキン復号のワーカースレッド化）、判定バー OFF 時プレイでの蓄積、レガシーフック静的呼び出し解析（`xrefs.py`、維持決定）
- [REVIEW_2026-11-16.md](03-development/REVIEW_2026-11-16.md): コードレビュー — アップデート指紋比較（メタデータ・UnityPlayer サイズ）、起動完了チェック結果の 1 行要約、`BuildFingerprint` オフライン試験
- [REVIEW_2026-11-18.md](03-development/REVIEW_2026-11-18.md): コードレビュー — 同一サイズ変更の検知（PE リンク時刻、メタデータバージョン・ヘッダハッシュ）、カスタム曲のリザルト画面到達時に実機確認を自動記録（`verifiedPlay`）
- [REVIEW_2026-11-19.md](03-development/REVIEW_2026-11-19.md): コードレビュー — パッチ引数 ↔ フック対象シグネチャ照合（`PatchSignatureCheck`）、オーバーロード追加への対応、オフライン照合ツール `tools/sigcheck`
- [REVIEW_2026-11-22.md](03-development/REVIEW_2026-11-22.md): 空 `catch` 12 箇所の整理、`PngDecoder` ピクセル上限、テスト 71 件（PNG・AtomicFile・ソース規則）、v2.3.1
- [REVIEW_2026-11-23.md](03-development/REVIEW_2026-11-23.md): 引数型指定フック対象のシグネチャ変更代替解決（`PickChangedSignature`）、代替解決時の点検結果警告、毎フレーム・毎ノートの Unity null 比較除去、テスト 74 件、v2.3.2 / 追加点検: ローダーバージョン指紋、CUSTOM 大文字・小文字無視比較、テスト 77 件、v2.3.3
- [REVIEW_2026-11-24.md](03-development/REVIEW_2026-11-24.md): `hwa\` 増分再スキャン、ジャケット差し替えの再起動なし反映、v2.3.4 / 第 2 回全ファイル深層監査（アップデート耐性・ボトルネック・バグ・ドキュメント最新化、テスト 94 件）、v2.3.5
- [REVIEW_2026-11-25.md](03-development/REVIEW_2026-11-25.md): 第 3 回全ファイル監査 — カスタム曲パスパッチが片側のみの場合は CUSTOM タブ非表示、ノート位置フックのラッパー割り当て除去、フェード中の音量呼び出し除去、テスト 95 件、v2.3.6 / 第 6 章第 2 次点検 — 判定バー形状失敗キャッシュ、ジャケット二重復号除去、ランダムノートスキン setter 縮小、寄贈曲選択耐性、v2.3.7
- [REVIEW_2026-11-26.md](03-development/REVIEW_2026-11-26.md): 管理者点検 — `hwa` フォルダ指紋不一致と `MaxScore` オーバーフロー修正、メタデータ正規化 Fast-Path、v2.3.8〜v2.3.9
- [REVIEW_2026-11-27.md](03-development/REVIEW_2026-11-27.md): 深層最適化 — 判定バーメモリコピー除去、BMS 最大解像度 3072 ガード、CJK エンコーディングキャッシュ、フィールド注入の大文字・小文字耐性、カスタムノートホットリロード、テスト 111 件、v2.4.0
- [REVIEW_2026-12-01.md](03-development/REVIEW_2026-12-01.md): 2026-12-01 全数監査 — パッチ基盤・静的ツール（v2.4.4）、ランタイムホットパス・ステートマシン（v2.4.5）、ローダー・ツール・ドキュメント整合性（v2.4.6）
- [REVIEW_2026-12-02.md](03-development/REVIEW_2026-12-02.md): 2026-12-02 5 回連続監査および改善（v2.4.7 〜 v2.5.1）
- [REVIEW_2026-12-05.md](03-development/REVIEW_2026-12-05.md): 2026-12-05 全数監査およびオフライン保存（Steam Cloud/DLC）・パッチ基盤・ツール・テスト（184 件）補強（v2.6.0）
- [REVIEW_2026-12-06.md](03-development/REVIEW_2026-12-06.md): 2026-12-06 10 回連続監査（v2.6.1 〜 v2.7.0） — 回次別の章
- [REVIEW_2026-12-06_2.md](03-development/REVIEW_2026-12-06_2.md): 2026-12-06〜07 第 2 回 10 回連続監査（v2.7.1 〜 v2.8.0） — 11〜20 章、末尾に総括
- [REVIEW_2026-12-07.md](03-development/REVIEW_2026-12-07.md): 2026-12-07 第 3 回 10 回連続監査（v2.8.1 〜 v2.9.0） — 21〜30 章、末尾に総括
- [REVIEW_2026-12-09.md](03-development/REVIEW_2026-12-09.md): 2026-12-09 第 4 回 10 回連続監査（v2.9.1 〜 v2.10.0） — 31〜40 章、末尾に総括
- [REVIEW_2026-12-10.md](03-development/REVIEW_2026-12-10.md): 2026-12-10 第 5 回 10 回連続監査（v2.10.1 〜 v2.11.0） — 41〜50 章、末尾に総括
- [REVIEW_2026-12-12.md](03-development/REVIEW_2026-12-12.md): 2026-12-12 15 回連続監査（v2.11.35 〜 v2.11.49）および後続（v2.11.50、100 回目 v2.11.51） — 85〜100 章、回次共通手順・候補探索方法（51〜84 回は CHANGELOG のみ）
- [REVIEW_2026-12-14.md](03-development/REVIEW_2026-12-14.md): 2026-12-14 15 回連続監査（v2.11.52 〜 v2.11.66） — 101〜115 章
- [REVIEW_2026-12-16.md](03-development/REVIEW_2026-12-16.md): 2026-12-16 20 回連続監査（v2.12.0 〜 v2.12.19） — 116〜135 章
- [REVIEW_2026-12-17.md](03-development/REVIEW_2026-12-17.md): 2026-12-17 フルコース 5 回反復（v2.12.19 → v2.12.20） — 136〜140 章

**handover**（韓国語）
- [game-and-decompile.md](../docs/handover/game-and-decompile.md): ゲームビルド・検証履歴、UpdateGuard、ダンプ・デコンパイル経路
- [hooks-summary.md](../docs/handover/hooks-summary.md): 主要フックターゲット・RVA・モジュール別動作要約
- [rationale.md](../docs/handover/rationale.md): 設計意図および迂回戦略（Rationale）
- [dead-ends.md](../docs/handover/dead-ends.md): 試して失敗したもの（Dead Ends）
- [build-release-ops.md](../docs/handover/build-release-ops.md): ビルド・CI・sigcheck・リリース・ログ・セーブバックアップ・配布規則

**04-game-reference**
- [MODE_SELECT.md](04-game-reference/MODE_SELECT.md): モード 7 種とテーマ 8 種
- [RESULT_ANIMATIONS.md](04-game-reference/RESULT_ANIMATIONS.md): リザルト画面のシイ（Shii）演出と特殊曲
- [SKINS.md](04-game-reference/SKINS.md): ギア / ノートスキンのペア
- [DLC.md](04-game-reference/DLC.md): DLC 11 種の構成
- [DIFFICULTIES.md](04-game-reference/DIFFICULTIES.md): 難易度 5 段階と Starlight
- [EVENTS.md](04-game-reference/EVENTS.md): エイプリルフールの痕跡、ゲーム内蔵のノート揺れ

**90-archive**（韓国語）
- [hooks_initial_candidates.md](../docs/90-archive/hooks_initial_candidates.md): プロジェクト初期のフック候補メモ

## ドキュメントの信頼度

- 技術引き継ぎの原本はリポジトリルートの [AGENTS.md](../AGENTS.md)（韓国語）です。このフォルダはその内容をトピック別に詳しく解説したものです。両者が異なる場合は `AGENTS.md` とコードを信頼してください。
- ゲームデータから読み取った値（スキン、モード、リザルト演出）は、`sharedassets0.assets`、`level5~12`、`contents_assets_all_*.bundle` を UnityPy で直接読み取って確認しました。読み取り方法は [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md) にあります。
- 「実機未確認」の表示が付いた機能は、ビルド・配布のみ行っており、ゲーム内で直接確認していないものです。
