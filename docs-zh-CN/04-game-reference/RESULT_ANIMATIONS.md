[한국어](../../docs/04-game-reference/RESULT_ANIMATIONS.md) · [English](../../docs-en/04-game-reference/RESULT_ANIMATIONS.md) · [日本語](../../docs-ja/04-game-reference/RESULT_ANIMATIONS.md) · [简体中文](RESULT_ANIMATIONS.md)

> 本文档为韩语原版的翻译。

# 结算界面演出（Shii / 特殊曲目）

## 结论

结算界面的 3D 角色通常是 **Shii（`ShiiDefault` 模型）**。仅有**两首曲目**会切换为其他演出。

| 曲目 ID | 演出名称 | 3D 模型 | 视频 | 结算 BGM |
| --- | --- | --- | --- | --- |
| `zantetsuken` | `Zantetsuken` | **`Rath`** | `Result_zantetsuken` | `BGM_Result_Zantetsuken` |
| `lustroustravelremix` | `Christmas_2022` | **`Christmas_2022`** | `result_christmas_2022` | `BGM_Result_Christmas_2022` |
| （其余所有曲目） | `Default` | `ShiiDefault` | — | `BGM_Result` |

- 愚人节与万圣节曲目不在此列表中。会变化的只有上述两首曲目，其中一首是 2022 圣诞节演出。
- `Zantetsuken` 演出中还包含“Voyage Complete”文字、闪光以及曲目封面 (`PlayJacket`)。

## 条件 (`ResultAnimationController.TravelResultAnimation`)

```text
分数 > 700,000  且  生命槽 > 0 (通关)
  ├─ 是 → ResultAnimationMap.Get(曲目 ID)
  └─ 否 → (无)
若无 → Get("default")
```

也就是说，必须**以超过 70 万分的成绩通关**这两首曲目，才会出现特殊演出。失败或分数在 70 万分及以下时，会播放默认的 Shii 演出。

- **仅限 Travel 模式**。Outer Space 和 License Test 的映射表中只有 `default` 一项。
- License Test 仅根据是否合格切换 BGM (`BGM_LicenseTestSuccess` / `BGM_LicenseTestFail`)。

## 数据位置

- 映射表：`StreamingAssets\aa\StandaloneWindows64\contents_assets_all_*.bundle` 中的 `ResultAnimation/Travel`、`ResultAnimation/OuterSpace`、`ResultAnimation/LicenseTest` (`ResultAnimationMap`)
- 每个演出都是一个 `ResultAnimationViewer` 预制体，按顺序执行子级 `Commands` 中的动作：
  `PlayBGMAction`(BGMkey)、`PlayVideoAction`(videoKey)、`PlayModelAction`(modelKey)、`PlayJacketAction`、`PlayAnimAction`（通关/失败动画）
- 读取脚本：`tools/datadump/result_animation_map.py`、`prefab_tree.py`

## 自制曲目如何？

自制曲目 ID (`CUSTOM_…`) 不在映射表中，因此始终显示 Shii 默认演出。
通过 `ResultAnimationMap.Get` Postfix 为自制曲目返回特殊演出 ID 即可显示其他演出（尚未实现）。
