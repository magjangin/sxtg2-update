[한국어](../../docs/04-game-reference/RESULT_ANIMATIONS.md) · [English](../../docs-en/04-game-reference/RESULT_ANIMATIONS.md) · [日本語](RESULT_ANIMATIONS.md) · [简体中文](../../docs-zh-CN/04-game-reference/RESULT_ANIMATIONS.md)

> このドキュメントは韓国語版の翻訳です。

# リザルト画面演出（シイ / 特殊楽曲）

## 結論

リザルト画面の 3D キャラクターは通常 **シイ (`ShiiDefault` モデル)** です。**2 曲のみ**別の演出に切り替わります。

| 楽曲 ID | 演出名 | 3D モデル | 動画 | リザルト BGM |
| --- | --- | --- | --- | --- |
| `zantetsuken` | `Zantetsuken` | **`Rath`** | `Result_zantetsuken` | `BGM_Result_Zantetsuken` |
| `lustroustravelremix` | `Christmas_2022` | **`Christmas_2022`** | `result_christmas_2022` | `BGM_Result_Christmas_2022` |
| （その他の全楽曲） | `Default` | `ShiiDefault` | — | `BGM_Result` |

- エイプリルフール・ハロウィン楽曲はこの一覧に含まれません。変わる楽曲は上の 2 曲のみで、そのうち 1 つは 2022 クリスマス演出です。
- `Zantetsuken` 演出には「Voyage Complete」の文字、閃光、楽曲ジャケット (`PlayJacket`) も含まれています。

## 条件 (`ResultAnimationController.TravelResultAnimation`)

```text
スコア > 700,000  かつ  ライフゲージ > 0 (クリア)
  ├─ はい   → ResultAnimationMap.Get(楽曲 ID)
  └─ いいえ → (なし)
なければ → Get("default")
```

つまり、その 2 曲を **70 万点を超えてクリア**しないと特殊演出は出ません。失敗するか 70 万点以下だとシイのデフォルト演出になります。

- **Travel モードのみ**対象です。Outer Space と License Test のマップには `default` の 1 つしかありません。
- License Test は合格/不合格で BGM のみが分岐します (`BGM_LicenseTestSuccess` / `BGM_LicenseTestFail`)。

## データの場所

- マップ: `StreamingAssets\aa\StandaloneWindows64\contents_assets_all_*.bundle` 内の `ResultAnimation/Travel`、`ResultAnimation/OuterSpace`、`ResultAnimation/LicenseTest` (`ResultAnimationMap`)
- 各演出は `ResultAnimationViewer` プレハブで、配下の `Commands` のアクションを順番に実行します:
  `PlayBGMAction`(BGMkey)、`PlayVideoAction`(videoKey)、`PlayModelAction`(modelKey)、`PlayJacketAction`、`PlayAnimAction`（クリア/失敗アニメーション）
- 読み取りスクリプト: `tools/datadump/result_animation_map.py`、`prefab_tree.py`

## カスタム楽曲は？

カスタム楽曲 ID (`CUSTOM_…`) はマップにないため、常にシイのデフォルト演出になります。
`ResultAnimationMap.Get` の Postfix でカスタム楽曲に特殊演出 ID を返せば別の演出を表示できます（未実装）。
