[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文档为韩语原版的翻译。

# SixtarGateMod 文档

Sixtar Gate: STARTRAIL（Unity IL2CPP）用 MelonLoader 模组 **SixtarGateMod** 的文档合集。
目录结构沿用了 Mono 时代模组 `sxtg2` 的文档组织方式（`sxtg2 自定义 README`）。

基准时间: 2026-12-17，Steam Build `26945073` (v2.13.0)，模组源码 `mod/`。

## 必读文档

| 文档 | 内容 |
| --- | --- |
| [01-user-guide/FAQ.zh-CN.md](01-user-guide/FAQ.zh-CN.md) | **常见问题**（All Perfect 灯光、难度、DLC 皮肤、结算界面 Shii、模组说明等） |
| [CURRENT_STATUS.zh-CN.md](CURRENT_STATUS.zh-CN.md) | 当前可用功能 / 实机验证状态 / 近期变更 |
| [00-overview/PROJECT_OVERVIEW.zh-CN.md](00-overview/PROJECT_OVERVIEW.zh-CN.md) | 一览本模组的功能 |
| [01-user-guide/INSTALL_AND_LAYOUT.zh-CN.md](01-user-guide/INSTALL_AND_LAYOUT.zh-CN.md) | 安装与 `hwa` 文件夹布局 |
| [01-user-guide/CONFIG_REFERENCE.zh-CN.md](01-user-guide/CONFIG_REFERENCE.zh-CN.md) | `config.txt` 全部配置键 |
| [04-game-reference/MODE_SELECT.zh-CN.md](04-game-reference/MODE_SELECT.zh-CN.md) | 游戏模式选择界面说明 |
| [03-development/IL2CPP_PITFALLS.zh-CN.md](03-development/IL2CPP_PITFALLS.zh-CN.md) | 修改代码前必读的陷阱清单 |

## 文件夹结构

```text
docs/
├── README.md               ← 韩语原版（简体中文版为 README.zh-CN.md）
├── CURRENT_STATUS.md
├── 00-overview/            # 概述、架构、数据流、术语表
├── 01-user-guide/          # 常见问题、安装与目录布局、配置键、故障排查
├── 02-systems/             # 各功能工作原理（Hook 目标与原因）
├── 03-development/         # 代码结构、构建与部署、IL2CPP 陷阱、逆向分析方法、调试
├── 04-game-reference/      # 游戏本体信息（模式、结算演出、皮肤、DLC、难度、活动）
├── handover/               # 从 AGENTS.md 拆分的构建、Hook、设计意图、失败记录与运维详情（韩语）
└── 90-archive/             # 早期分析笔记（非最新，韩语）
```

## 完整索引

**00-overview**
- [PROJECT_OVERVIEW.zh-CN.md](00-overview/PROJECT_OVERVIEW.zh-CN.md): 目标、功能清单、游戏版本
- [ARCHITECTURE.zh-CN.md](00-overview/ARCHITECTURE.zh-CN.md): 模块构成与 Harmony 应用方式
- [DATA_FLOW.zh-CN.md](00-overview/DATA_FLOW.zh-CN.md): 从选曲到结算的流程图
- [GLOSSARY.zh-CN.md](00-overview/GLOSSARY.zh-CN.md): 术语表

**01-user-guide**
- [FAQ.zh-CN.md](01-user-guide/FAQ.zh-CN.md): 常见问题
- [INSTALL_AND_LAYOUT.zh-CN.md](01-user-guide/INSTALL_AND_LAYOUT.zh-CN.md)
- [CONFIG_REFERENCE.zh-CN.md](01-user-guide/CONFIG_REFERENCE.zh-CN.md)
- [TROUBLESHOOTING.zh-CN.md](01-user-guide/TROUBLESHOOTING.zh-CN.md)

**02-systems**
- [CUSTOM_TRACKS.zh-CN.md](02-systems/CUSTOM_TRACKS.zh-CN.md): CUSTOM 标签页、曲目数据克隆、选曲修正
- [BMS_CONVERSION.zh-CN.md](02-systems/BMS_CONVERSION.zh-CN.md): sxtg2 BMS → 游戏 BMS、3 位谱面
- [PLAY_PIPELINE.zh-CN.md](02-systems/PLAY_PIPELINE.zh-CN.md): 游玩场景进入、谱面注入、曲终时机
- [AUDIO_SYSTEM.zh-CN.md](02-systems/AUDIO_SYSTEM.zh-CN.md): FMOD Core 流、预览、音量
- [MEDIA_SYSTEM.zh-CN.md](02-systems/MEDIA_SYSTEM.zh-CN.md): 曲绘、列表缩略图、BGA
- [PLAY_ASSIST.zh-CN.md](02-systems/PLAY_ASSIST.zh-CN.md): 自动游玩、All Perfect、分数、成绩拦截
- [PLAY_OVERLAY.zh-CN.md](02-systems/PLAY_OVERLAY.zh-CN.md): 判定条、按键显示、隐藏暂停覆盖层
- [NOTE_EFFECTS_AND_SKINS.zh-CN.md](02-systems/NOTE_EFFECTS_AND_SKINS.zh-CN.md): 速度混沌、隐藏/渐隐、音符皮肤
- [OFFLINE_AND_UNLOCK.zh-CN.md](02-systems/OFFLINE_AND_UNLOCK.zh-CN.md): 服务器拦截、解锁、签到弹窗
- [HOOK_TABLE.zh-CN.md](02-systems/HOOK_TABLE.zh-CN.md): 全部 Hook 表（RVA、类型、文件）

**03-development**
- [CODE_STRUCTURE.zh-CN.md](03-development/CODE_STRUCTURE.zh-CN.md)
- [BUILD_AND_DEPLOY.zh-CN.md](03-development/BUILD_AND_DEPLOY.zh-CN.md)
- [IL2CPP_PITFALLS.zh-CN.md](03-development/IL2CPP_PITFALLS.zh-CN.md)
- [REVERSE_ENGINEERING.zh-CN.md](03-development/REVERSE_ENGINEERING.zh-CN.md)
- [DEBUGGING_GUIDE.zh-CN.md](03-development/DEBUGGING_GUIDE.zh-CN.md)
- [HANDOVER_NOTES.zh-CN.md](03-development/HANDOVER_NOTES.zh-CN.md): 详细技术调查、偏移与失败记录归档
- [PROGRESS.md](../PROGRESS.md)（韩语）: 早期分阶段工作记录（按日期记录状态，当前状态请见 `CURRENT_STATUS.zh-CN.md`）
- [AUDIT_2026-11-09.zh-CN.md](03-development/AUDIT_2026-11-09.zh-CN.md): 审计记录 — 中文元数据约束、更新耐受性剩余漏洞、文档勘误列表
- [REVIEW_2026-11-10.zh-CN.md](03-development/REVIEW_2026-11-10.zh-CN.md): 代码审查 — 运行时 ICF 检查（`IcfScanner`）、7 个 Bug、性能瓶颈、实机验证结果
- [REVIEW_2026-11-12.zh-CN.md](03-development/REVIEW_2026-11-12.zh-CN.md): 代码审查 — 强化 Lambda 查找（外层类型 Lambda、寄存器追踪机器码比对 `NativeLambdaScan`、预校验）、离线测试 `tools/lambdascan`、实机启动 3 次
- [REVIEW_2026-11-14.zh-CN.md](03-development/REVIEW_2026-11-14.zh-CN.md): 代码审查 — 启动瓶颈实测、按指令粒度进行 Lambda 机器码比对（`X64Decoder`、capstone 对照）、预先纳入 `FindMethodInType`、预 JIT 检查（`PatchPreflight`）、实机启动 2 次
- [REVIEW_2026-11-15.zh-CN.md](03-development/REVIEW_2026-11-15.zh-CN.md): 代码审查 — 启动主线程开销（模块枚举、`hwa` 扫描与音符皮肤解码移至工作线程）、关闭判定条游玩时的累积、旧版 Hook 静态调用分析（`xrefs.py`，决定保留）
- [REVIEW_2026-11-16.zh-CN.md](03-development/REVIEW_2026-11-16.zh-CN.md): 代码审查 — 更新指纹对比（元数据与 UnityPlayer 大小）、启动末单行自检结果、`BuildFingerprint` 离线测试
- [REVIEW_2026-11-18.zh-CN.md](03-development/REVIEW_2026-11-18.zh-CN.md): 代码审查 — 相同文件大小变更检测（PE 链接时间戳、元数据版本与头部哈希）、到达自定义曲结算界面时自动记录实机确认（`verifiedPlay`）
- [REVIEW_2026-11-19.zh-CN.md](03-development/REVIEW_2026-11-19.zh-CN.md): 代码审查 — 补丁参数 ↔ Hook 目标签名对照（`PatchSignatureCheck`）、新增重载应对、离线对照工具 `tools/sigcheck`
- [REVIEW_2026-11-22.zh-CN.md](03-development/REVIEW_2026-11-22.zh-CN.md): 清理 12 处空 `catch`、`PngDecoder` 像素上限、71 项测试（PNG·AtomicFile·源码规范）、v2.3.1
- [REVIEW_2026-11-23.zh-CN.md](03-development/REVIEW_2026-11-23.zh-CN.md): 指定参数类型的 Hook 目标签名变更回退解析（`PickChangedSignature`）、回退解析时自检结果警告、移除逐帧/逐音符 Unity null 比较、74 项测试、v2.3.2 / 追加检查: 加载器版本指纹、CUSTOM 忽略大小写比较、77 项测试、v2.3.3
- [REVIEW_2026-11-24.zh-CN.md](03-development/REVIEW_2026-11-24.zh-CN.md): `hwa\` 增量重扫、更换曲绘无需重启即可生效、v2.3.4 / 第 2 次全文件深度审计（更新耐受性、性能瓶颈、Bug、文档同步更新、94 项测试）、v2.3.5
- [REVIEW_2026-11-25.zh-CN.md](03-development/REVIEW_2026-11-25.zh-CN.md): 第 3 次全文件审计 — 自定义曲路径补丁仅生效一半时隐藏 CUSTOM 标签页、移除音符位置 Hook 包装器分配、移除淡入淡出期间的音量调用、95 项测试、v2.3.6 / 第 6 章二次检查 — 判定条形状失败缓存、移除曲绘重复解码、缩小随机音符皮肤 setter 范围、捐赠曲选择容错、v2.3.7
- [REVIEW_2026-11-26.zh-CN.md](03-development/REVIEW_2026-11-26.zh-CN.md): 维护者检查 — 修复 `hwa` 文件夹指纹不一致与 `MaxScore` 溢出、元数据规范化 Fast-Path、v2.3.8–v2.3.9
- [REVIEW_2026-11-27.zh-CN.md](03-development/REVIEW_2026-11-27.zh-CN.md): 深度优化 — 移除判定条内存复制、BMS 最大分辨率 3072 保护、CJK 编码缓存、字段注入大小写容错、自定义音符热重载、111 项测试、v2.4.0
- [REVIEW_2026-12-01.zh-CN.md](03-development/REVIEW_2026-12-01.zh-CN.md): 2026-12-01 全量审计 — 补丁基础设施与静态工具（v2.4.4）、运行时热路径与状态机（v2.4.5）、加载器/工具/文档一致性（v2.4.6）
- [REVIEW_2026-12-02.zh-CN.md](03-development/REVIEW_2026-12-02.zh-CN.md): 2026-12-02 连续 5 次审计与改进（v2.4.7 – v2.5.1）
- [REVIEW_2026-12-05.zh-CN.md](03-development/REVIEW_2026-12-05.zh-CN.md): 2026-12-05 全量审计与离线保存（Steam Cloud/DLC）、补丁基础设施、工具及测试（184 项）加固（v2.6.0）
- [REVIEW_2026-12-06.zh-CN.md](03-development/REVIEW_2026-12-06.zh-CN.md): 2026-12-06 连续 10 次审计（v2.6.1 – v2.7.0） — 按轮次分章
- [REVIEW_2026-12-06_2.zh-CN.md](03-development/REVIEW_2026-12-06_2.zh-CN.md): 2026-12-06–07 第 2 批连续 10 次审计（v2.7.1 – v2.8.0） — 第 11–20 章，末尾附总结
- [REVIEW_2026-12-07.zh-CN.md](03-development/REVIEW_2026-12-07.zh-CN.md): 2026-12-07 第 3 批连续 10 次审计（v2.8.1 – v2.9.0） — 第 21–30 章，末尾附总结
- [REVIEW_2026-12-09.zh-CN.md](03-development/REVIEW_2026-12-09.zh-CN.md): 2026-12-09 第 4 批连续 10 次审计（v2.9.1 – v2.10.0） — 第 31–40 章，末尾附总结
- [REVIEW_2026-12-10.zh-CN.md](03-development/REVIEW_2026-12-10.zh-CN.md): 2026-12-10 第 5 批连续 10 次审计（v2.10.1 – v2.11.0） — 第 41–50 章，末尾附总结
- [REVIEW_2026-12-12.zh-CN.md](03-development/REVIEW_2026-12-12.zh-CN.md): 2026-12-12 连续 15 次审计（v2.11.35 – v2.11.49）及后续（v2.11.50，第 100 次 v2.11.51） — 第 85–100 章、各轮通用流程与候选查找方法（第 51–84 次仅记于 CHANGELOG）
- [REVIEW_2026-12-14.zh-CN.md](03-development/REVIEW_2026-12-14.zh-CN.md): 2026-12-14 连续 15 次审计（v2.11.52 – v2.11.66） — 第 101–115 章
- [REVIEW_2026-12-16.zh-CN.md](03-development/REVIEW_2026-12-16.zh-CN.md): 2026-12-16 连续 20 次审计（v2.12.0 – v2.12.19） — 第 116–135 章
- [REVIEW_2026-12-17.zh-CN.md](03-development/REVIEW_2026-12-17.zh-CN.md): 2026-12-17 5 次完整流程迭代（v2.12.19 → v2.12.20） — 第 136–140 章

**handover**（韩语）
- [game-and-decompile.md](handover/game-and-decompile.md): 游戏构建与验证记录、UpdateGuard、转储与反编译路径
- [hooks-summary.md](handover/hooks-summary.md): 核心 Hook 目标、RVA 及各模块行为摘要
- [rationale.md](handover/rationale.md): 设计意图与绕过策略（Rationale）
- [dead-ends.md](handover/dead-ends.md): 尝试后失败的方案（Dead Ends）
- [build-release-ops.md](handover/build-release-ops.md): 构建、CI、sigcheck、发布、日志、存档备份与部署规则

**04-game-reference**
- [MODE_SELECT.zh-CN.md](04-game-reference/MODE_SELECT.zh-CN.md): 7 种模式与 8 种主题
- [RESULT_ANIMATIONS.zh-CN.md](04-game-reference/RESULT_ANIMATIONS.zh-CN.md): 结算界面 Shii 演出与特殊曲目
- [SKINS.zh-CN.md](04-game-reference/SKINS.zh-CN.md): 齿轮/音符皮肤配对
- [DLC.zh-CN.md](04-game-reference/DLC.zh-CN.md): 11 款 DLC 构成
- [DIFFICULTIES.zh-CN.md](04-game-reference/DIFFICULTIES.zh-CN.md): 5 个难度等级与 Starlight
- [EVENTS.zh-CN.md](04-game-reference/EVENTS.zh-CN.md): 愚人节残留痕迹、游戏内置音符抖动

**90-archive**（韩语）
- [hooks_initial_candidates.md](90-archive/hooks_initial_candidates.md): 项目早期 Hook 候选笔记

## 文档可信度

- 技术交接的原始文档是仓库根目录的 [AGENTS.md](../AGENTS.md)（韩语）。本文件夹按主题展开说明其内容；若两者存在差异，请以 `AGENTS.md` 和代码为准。
- 从游戏数据中读取的数值（皮肤、模式、结算演出）均已使用 UnityPy 直接读取 `sharedassets0.assets`、`level5~12` 和 `contents_assets_all_*.bundle` 加以确认。读取方法见 [REVERSE_ENGINEERING.zh-CN.md](03-development/REVERSE_ENGINEERING.zh-CN.md)。
- 标有“未实机验证”的功能仅完成了构建与部署，尚未在游戏中直接观测验证。
