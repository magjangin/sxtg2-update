[한국어](../../docs/00-overview/PROJECT_OVERVIEW.md) · [English](../../docs-en/00-overview/PROJECT_OVERVIEW.md) · [日本語](../../docs-ja/00-overview/PROJECT_OVERVIEW.md) · [简体中文](PROJECT_OVERVIEW.md)

> 本文档为韩语原版的翻译。

# 项目概述

## 模组功能简介

**SixtarGateMod** 是运行在 Sixtar Gate: STARTRAIL 当前 IL2CPP 构建上的 MelonLoader 模组。
它的起点是将 Mono 时期模组 `sxtg2` 所实现的功能重新移植到 IL2CPP。

核心分为以下三部分：

1. **自制曲目游玩**：在游戏内单独的 **CUSTOM** 标签页中游玩 `{游戏}\hwa\` 文件夹中的 BMS 谱面、音频、视频和封面。
2. **游玩辅助**：自动演奏、全 Perfect、分数上限、判定条、按键显示、音符速度混乱、下隐/渐显渐隐、自定义及随机音符皮肤、马拉松。
3. **离线保护**：防止游戏因服务器维护弹窗而退出，阻止分数上传至服务器，并不保存开启辅助功能后取得的记录。

## 目标版本

| 项目 | 值 |
| --- | --- |
| 游戏 | Sixtar Gate: STARTRAIL (Steam AppID `1802720`) |
| Steam Build | `26945073` (`Release 1 (1028)`, 2026-11-27。此前：`26455233`, `26218612`) |
| 引擎 | Unity `2022.3.50f1`, IL2CPP x64, 元数据 v31 |
| 模组加载器 | MelonLoader 0.7.3 (.NET 6) |
| 模组版本 | 2.13.0（`mod/Core.cs` 的 `MelonInfo`、`mod/SixtarGateMod.csproj` 的 `<Version>`） |

## 与 sxtg2 的差异

| 项目 | sxtg2 (Mono) | SixtarGateMod (IL2CPP) |
| --- | --- | --- |
| 代码访问 | 直接引用游戏 C# | Interop 程序集 (`Il2Cpp*`) + 原生函数分析 |
| 补丁方式 | Prefix / Postfix / Transpiler | 仅支持 Prefix / Postfix（不支持 Transpiler） |
| 游玩场景 | 旧版 `ManagerPlay` | 翻新版 `Renewal_Play` (`StartrailPatternPlayer`) |
| 音频 | 替换游戏 BGM 播放器 | 使用 FMOD Core 流直接播放 |
| 覆盖层 | IMGUI (`OnGUI`) | uGUI 画布（IMGUI 已从构建中移除） |
| 谱面 | 直接注入游戏音符数据 | 将 BMS 文本交给游戏的 `BMSConverter` |

## 仓库中不包含的内容

由于这是公开仓库，因此未上传从游戏提取的文件：`il2cpp_dump/`、`cpp2il_out/`、`src_dummy/`、`slices/`、`logs/`。
在本地生成的方法见 [REVERSE_ENGINEERING.md](../03-development/REVERSE_ENGINEERING.md)。
