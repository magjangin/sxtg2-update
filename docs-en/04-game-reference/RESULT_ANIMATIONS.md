[한국어](../../docs/04-game-reference/RESULT_ANIMATIONS.md) · [English](RESULT_ANIMATIONS.md) · [日本語](../../docs-ja/04-game-reference/RESULT_ANIMATIONS.md) · [简体中文](../../docs-zh-CN/04-game-reference/RESULT_ANIMATIONS.md)

> This is a translation of the Korean document.

# Result Screen Animations (Shii / Special Songs)

## Summary

The 3D character on the result screen is normally **Shii (`ShiiDefault` model)**. Only **two songs** switch to a different animation.

| Song ID | Animation Name | 3D Model | Video | Result BGM |
| --- | --- | --- | --- | --- |
| `zantetsuken` | `Zantetsuken` | **`Rath`** | `Result_zantetsuken` | `BGM_Result_Zantetsuken` |
| `lustroustravelremix` | `Christmas_2022` | **`Christmas_2022`** | `result_christmas_2022` | `BGM_Result_Christmas_2022` |
| (All other songs) | `Default` | `ShiiDefault` | — | `BGM_Result` |

- April Fools' and Halloween songs are not in this list. Only those two songs change; one is the 2022 Christmas animation.
- The `Zantetsuken` animation also includes "Voyage Complete" text, flash effects, and the song jacket (`PlayJacket`).

## Condition (`ResultAnimationController.TravelResultAnimation`)

```text
score > 700,000  AND  life gauge > 0 (clear)
  ├─ Yes → ResultAnimationMap.Get(song ID)
  └─ No  → (none)
If none → Get("default")
```

In other words, you must **clear those two songs with over 700,000 points** to see the special animation. If you fail or score 700,000 or less, the default Shii animation plays.

- Applies to **Travel mode only**. The maps for Outer Space and License Test contain only `default`.
- License Test only switches BGM based on pass/fail (`BGM_LicenseTestSuccess` / `BGM_LicenseTestFail`).

## Data Location

- Maps: `ResultAnimation/Travel`, `ResultAnimation/OuterSpace`, `ResultAnimation/LicenseTest` (`ResultAnimationMap`) inside `StreamingAssets\aa\StandaloneWindows64\contents_assets_all_*.bundle`
- Each animation is a `ResultAnimationViewer` prefab that executes child `Commands` actions in order:
  `PlayBGMAction` (BGMkey), `PlayVideoAction` (videoKey), `PlayModelAction` (modelKey), `PlayJacketAction`, `PlayAnimAction` (clear/fail animation)
- Reader scripts: `tools/datadump/result_animation_map.py`, `prefab_tree.py`

## What About Custom Songs?

Custom song IDs (`CUSTOM_…`) are not in the map, so they always get the default Shii animation.
Returning a special animation ID for custom songs in a `ResultAnimationMap.Get` Postfix could trigger a different animation (not implemented).
