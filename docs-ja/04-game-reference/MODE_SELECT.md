[한국어](../../docs/04-game-reference/MODE_SELECT.md) · [English](../../docs-en/04-game-reference/MODE_SELECT.md) · [日本語](MODE_SELECT.md) · [简体中文](../../docs-zh-CN/04-game-reference/MODE_SELECT.md)

> このドキュメントは韓国語版の翻訳です。

# モード選択画面

ゲームデータ (`level5~12` の `ModeItemController`) とコード (`ModeItemController.Confirm/OnConfirm/OnDevelop`) を直接読んで整理しました。

## 選ぶと何が起こるか

```text
ModeItemController.Confirm
  ├─ isDevelop = 1 → OnDevelop: 効果音 + 「開発中」パネル (ModeDevelopViewer)。進入不可
  └─ isDevelop = 0 → OnConfirm
        フラグ "LastSelectedModeName" = モード名（次回カーソルがここに来る）
        移動先シーン = targetSceneName（空ならモード名）
        PlayLoadingController があればそちらで、なければ SceneLoader で移動
TRAVEL MODE (MusicSelectItemController / Kalpa は PlayStyleSelectItemController)
  └─ 先に SOLAR / LUNAR を選択 → 選曲
```

## モード 7 種

| モード (`modeName`) | 画面名 | 移動先シーン | 内容 |
| --- | --- | --- | --- |
| `TravelMode` | TRAVEL MODE | `MusicSelect` | **通常プレイ。** Solar (7 レーン) / Lunar (5 レーン) を選んだ後、楽曲と難易度を選んで 1 曲ずつプレイ。MOD の CUSTOM タブもここにある。リザルト画面にシイが出る ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md)) |
| `OuterSpace` | OUTER SPACE (WACCA テーマ: OrbitalTravel) | `OuterSpace` | **コースモード。** 決められた複数曲を続けて叩くコースを選ぶ。コース並び替え（名前、スコア、更新順）、コース別最高スコア、DLC 表示 |
| `LicenseTest` | LICENSE TEST | `LicenseTest` | **段位認定（ライセンス試験）。** 試験コースに合格するとライセンスを獲得。一部楽曲は候補から選択。判定条件、進行度、最近の記録、マイライセンス閲覧 |
| `Adventure` | ADVENTURE (MODE) | `AdventureTitle` → `Adventure` | **ストーリーモード。** エピソード進行、カットシーン・セリフ・キャラ演出、バトル（楽曲プレイ）、難易度選択、報酬 |
| `VoyageReport` | VOYAGE REPORT | `Statistics` | **統計。** プレイ回数、クリア数、難易度別ランプバー、よくプレイした曲、順位、ライセンス・Outer Space 記録 |
| `Lesson` | LESSON MODE / TUTORIAL | （プレイローディング） | **チュートリアル。** レッスン用プレイ (`PlaySceneMode.Lesson`)。テーマによっては「開発中」でブロック |
| `UnityQuest` | UNITY QUEST | — | **全テーマで「開発中」**のため進入不可。シーン `UnityQuest_Lobby` はゲーム内に含まれている |

> 選曲画面左側の **UNITY SESSION** (F5) はこれとは別の機能です。選曲中に使うオンラインセッション表示です。

## テーマ 8 種と項目の違い

モード選択画面の見た目は装備した**テーマ**（アイテム）で変わります (`ThemeChangeController`)。テーマごとに別シーンです。

| テーマ (シーン) | TRAVEL | OUTER SPACE | LICENSE | ADVENTURE | VOYAGE REPORT | LESSON | UNITY QUEST |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Default (`level5`) | ○ | ○ | ○ | ○ | ○ | **○ 進入可** | 開発中 |
| 2021 Xmas (`level6`) | ○ | ○ | ○ | ○ | ○ | 開発中 (TUTORIAL) | 開発中 |
| Crossing Delta (`level7`) | ○ | ○ | ○ | ○ | ○ | 開発中 | 開発中 |
| Flower & Destiny (`level8`) | ○ | ○ | ○ | ○ | ○ | 開発中 | 開発中 |
| 東方 Project 01 (`level9`) | ○ | ○ | ○ | ○ | ○ | 開発中 | なし |
| Luminous & Darkness (`level10`) | ○ | ○ | ○ | ○ | ○ | 開発中 | 開発中 |
| WACCA (`level11`) | ○ | ○ (OrbitalTravel) | ○ | ○ | ○ | 開発中 | 開発中 |
| KALPA (`level12`) | ○ | ○ | ○ | ○ | ○ | なし | なし |

- 現在ご使用中のテーマはログ上 **2021 Xmas** (`ModeSelect_2021Xmas`) です。このテーマではチュートリアルがブロックされています。
- KALPA テーマは TRAVEL での Solar/Lunar 選択を専用画面 (`KalpaPlayStyleSelectViewer`, `KalpaPreviewGear`) で行います。
- Flower & Destiny、WACCA テーマはモード切替・プレイローディング演出も専用のものを使います。
- テーマ装備はアイテムであり、日付によって変わりません ([EVENTS.md](EVENTS.md))。

## モードとプレイシーン

プレイはすべて同じ `Renewal_Play` シーンで行い、進入経路が `PlaySceneMode` で区別されます。

| `PlaySceneMode` | 経路 |
| --- | --- |
| `Default` | Travel、Outer Space、Adventure |
| `Lesson` | チュートリアル |
| `LicenseTest` | ライセンス試験 |
| `MultiPlay` | マルチプレイ |
| `ContentTest` | 開発用 |

リザルト画面も経路ごとに異なります。Travel には楽曲別の特殊演出があり、Outer Space と License Test は常にデフォルト演出です ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md))。
