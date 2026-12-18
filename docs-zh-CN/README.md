[한국어](../docs/README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](README.md)

> 本文档为韩语原版的翻译。

# SixtarGateMod 文档

Sixtar Gate: STARTRAIL（Unity IL2CPP）用 MelonLoader 模组 **SixtarGateMod** 的文档合集。
目录结构沿用了 Mono 时代模组 `sxtg2` 的文档组织方式（`sxtg2 自定义 README`）。

基准时间: 2026-12-17，Steam Build `26945073` (v2.13.0)，模组源码 `mod/`。

## 必读文档

| 文档 | 内容 |
| --- | --- |
| [01-user-guide/FAQ.md](01-user-guide/FAQ.md) | **常见问题**（All Perfect 灯光、难度、DLC 皮肤、结算界面 Shii、模组说明等） |
| [CURRENT_STATUS.md](CURRENT_STATUS.md) | 当前可用功能 / 实机验证状态 / 近期变更 |
| [00-overview/PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md) | 一览本模组的功能 |
| [01-user-guide/INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md) | 安装与 `hwa` 文件夹布局 |
| [01-user-guide/CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md) | `config.txt` 全部配置键 |
| [04-game-reference/MODE_SELECT.md](04-game-reference/MODE_SELECT.md) | 游戏模式选择界面说明 |
| [03-development/IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md) | 修改代码前必读的陷阱清单 |

## 文件夹结构

```text
docs-zh-CN/
├── README.md               ← 本文档（韩语原版位于 ../docs/README.md）
├── CURRENT_STATUS.md
├── 00-overview/            # 概述、架构、数据流、术语表
├── 01-user-guide/          # 常见问题、安装与目录布局、配置键、故障排查
├── 02-systems/             # 各功能工作原理（Hook 目标与原因）
├── 03-development/         # 代码结构、构建与部署、IL2CPP 陷阱、逆向分析方法、调试
└── 04-game-reference/      # 游戏本体信息（模式、结算演出、皮肤、DLC、难度、活动）
../docs/
├── handover/               # 从 AGENTS.md 拆分的构建、Hook、设计意图、失败记录与运维详情（韩语）
└── 90-archive/             # 早期分析笔记（非最新，韩语）
```

## 完整索引

**00-overview**
- [PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md): 目标、功能清单、游戏版本
- [ARCHITECTURE.md](00-overview/ARCHITECTURE.md): 模块构成与 Harmony 应用方式
- [DATA_FLOW.md](00-overview/DATA_FLOW.md): 从选曲到结算的流程图
- [GLOSSARY.md](00-overview/GLOSSARY.md): 术语表

**01-user-guide**
- [FAQ.md](01-user-guide/FAQ.md): 常见问题
- [INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md)
- [CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md)
- [TROUBLESHOOTING.md](01-user-guide/TROUBLESHOOTING.md)

**02-systems**
- [CUSTOM_TRACKS.md](02-systems/CUSTOM_TRACKS.md): CUSTOM 标签页、曲目数据克隆、选曲修正
- [BMS_CONVERSION.md](02-systems/BMS_CONVERSION.md): sxtg2 BMS → 游戏 BMS、3 位谱面
- [PLAY_PIPELINE.md](02-systems/PLAY_PIPELINE.md): 游玩场景进入、谱面注入、曲终时机
- [AUDIO_SYSTEM.md](02-systems/AUDIO_SYSTEM.md): FMOD Core 流、预览、音量
- [MEDIA_SYSTEM.md](02-systems/MEDIA_SYSTEM.md): 曲绘、列表缩略图、BGA
- [PLAY_ASSIST.md](02-systems/PLAY_ASSIST.md): 自动游玩、All Perfect、分数、成绩拦截
- [PLAY_OVERLAY.md](02-systems/PLAY_OVERLAY.md): 判定条、按键显示、隐藏暂停覆盖层
- [NOTE_EFFECTS_AND_SKINS.md](02-systems/NOTE_EFFECTS_AND_SKINS.md): 速度混沌、隐藏/渐隐、音符皮肤
- [OFFLINE_AND_UNLOCK.md](02-systems/OFFLINE_AND_UNLOCK.md): 服务器拦截、解锁、签到弹窗
- [HOOK_TABLE.md](02-systems/HOOK_TABLE.md): 全部 Hook 表（RVA、类型、文件）

**03-development**
- [CODE_STRUCTURE.md](03-development/CODE_STRUCTURE.md)
- [BUILD_AND_DEPLOY.md](03-development/BUILD_AND_DEPLOY.md)
- [IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md)
- [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md)
- [DEBUGGING_GUIDE.md](03-development/DEBUGGING_GUIDE.md)
- [HANDOVER_NOTES.md](03-development/HANDOVER_NOTES.md): 详细技术调查、偏移与失败记录归档
- [PROGRESS.md](../PROGRESS.md)（韩语）: 早期分阶段工作记录（按日期记录状态，当前状态请见 `CURRENT_STATUS.md`）
- [AUDIT_2026-11-09.md](03-development/AUDIT_2026-11-09.md): 审计记录 — 中文元数据约束、更新耐受性剩余漏洞、文档勘误列表
- [REVIEW_2026-11-10.md](03-development/REVIEW_2026-11-10.md): 代码审查 — 运行时 ICF 检查（`IcfScanner`）、7 个 Bug、性能瓶颈、实机验证结果
- [REVIEW_2026-11-12.md](03-development/REVIEW_2026-11-12.md): 代码审查 — 强化 Lambda 查找（外层类型 Lambda、寄存器追踪机器码比对 `NativeLambdaScan`、预校验）、离线测试 `tools/lambdascan`、实机启动 3 次
- [REVIEW_2026-11-14.md](03-development/REVIEW_2026-11-14.md): 代码审查 — 启动瓶颈实测、按指令粒度进行 Lambda 机器码比对（`X64Decoder`、capstone 对照）、预先纳入 `FindMethodInType`、预 JIT 检查（`PatchPreflight`）、实机启动 2 次
- [REVIEW_2026-11-15.md](03-development/REVIEW_2026-11-15.md): 代码审查 — 启动主线程开销（模块枚举、`hwa` 扫描与音符皮肤解码移至工作线程）、关闭判定条游玩时的累积、旧版 Hook 静态调用分析（`xrefs.py`，决定保留）
- [REVIEW_2026-11-16.md](03-development/REVIEW_2026-11-16.md): 代码审查 — 更新指纹对比（元数据与 UnityPlayer 大小）、启动末单行自检结果、`BuildFingerprint` 离线测试
- [REVIEW_2026-11-18.md](03-development/REVIEW_2026-11-18.md): 代码审查 — 相同文件大小变更检测（PE 链接时间戳、元数据版本与头部哈希）、到达自定义曲结算界面时自动记录实机确认（`verifiedPlay`）
- [REVIEW_2026-11-19.md](03-development/REVIEW_2026-11-19.md): 代码审查 — 补丁参数 ↔ Hook 目标签名对照（`PatchSignatureCheck`）、新增重载应对、离线对照工具 `tools/sigcheck`
- [REVIEW_2026-11-22.md](03-development/REVIEW_2026-11-22.md): 清理 12 处空 `catch`、`PngDecoder` 像素上限、71 项测试（PNG·AtomicFile·源码规范）、v2.3.1
- [REVIEW_2026-11-23.md](03-development/REVIEW_2026-11-23.md): 指定参数类型的 Hook 目标签名变更回退解析（`PickChangedSignature`）、回退解析时自检结果警告、移除逐帧/逐音符 Unity null 比较、74 项测试、v2.3.2 / 追加检查: 加载器版本指纹、CUSTOM 忽略大小写比较、77 项测试、v2.3.3
- [REVIEW_2026-11-24.md](03-development/REVIEW_2026-11-24.md): `hwa\` 增量重扫、更换曲绘无需重启即可生效、v2.3.4 / 第 2 次全文件深度审计（更新耐受性、性能瓶颈、Bug、文档同步更新、94 项测试）、v2.3.5
- [REVIEW_2026-11-25.md](03-development/REVIEW_2026-11-25.md): 第 3 次全文件审计 — 自定义曲路径补丁仅生效一半时隐藏 CUSTOM 标签页、移除音符位置 Hook 包装器分配、移除淡入淡出期间的音量调用、95 项测试、v2.3.6 / 第 6 章二次检查 — 判定条形状失败缓存、移除曲绘重复解码、缩小随机音符皮肤 setter 范围、捐赠曲选择容错、v2.3.7
- [REVIEW_2026-11-26.md](03-development/REVIEW_2026-11-26.md): 维护者检查 — 修复 `hwa` 文件夹指纹不一致与 `MaxScore` 溢出、元数据规范化 Fast-Path、v2.3.8–v2.3.9
- [REVIEW_2026-11-27.md](03-development/REVIEW_2026-11-27.md): 深度优化 — 移除判定条内存复制、BMS 最大分辨率 3072 保护、CJK 编码缓存、字段注入大小写容错、自定义音符热重载、111 项测试、v2.4.0
- [REVIEW_2026-12-01.md](03-development/REVIEW_2026-12-01.md): 2026-12-01 全量审计 — 补丁基础设施与静态工具（v2.4.4）、运行时热路径与状态机（v2.4.5）、加载器/工具/文档一致性（v2.4.6）
- [REVIEW_2026-12-02.md](03-development/REVIEW_2026-12-02.md): 2026-12-02 连续 5 次审计与改进（v2.4.7 – v2.5.1）
- [REVIEW_2026-12-05.md](03-development/REVIEW_2026-12-05.md): 2026-12-05 全量审计与离线保存（Steam Cloud/DLC）、补丁基础设施、工具及测试（184 项）加固（v2.6.0）
- [REVIEW_2026-12-06.md](03-development/REVIEW_2026-12-06.md): 2026-12-06 连续 10 次审计（v2.6.1 – v2.7.0） — 按轮次分章
- [REVIEW_2026-12-06_2.md](03-development/REVIEW_2026-12-06_2.md): 2026-12-06–07 第 2 批连续 10 次审计（v2.7.1 – v2.8.0） — 第 11–20 章，末尾附总结
- [REVIEW_2026-12-07.md](03-development/REVIEW_2026-12-07.md): 2026-12-07 第 3 批连续 10 次审计（v2.8.1 – v2.9.0） — 第 21–30 章，末尾附总结
- [REVIEW_2026-12-09.md](03-development/REVIEW_2026-12-09.md): 2026-12-09 第 4 批连续 10 次审计（v2.9.1 – v2.10.0） — 第 31–40 章，末尾附总结
- [REVIEW_2026-12-10.md](03-development/REVIEW_2026-12-10.md): 2026-12-10 第 5 批连续 10 次审计（v2.10.1 – v2.11.0） — 第 41–50 章，末尾附总结
- [REVIEW_2026-12-12.md](03-development/REVIEW_2026-12-12.md): 2026-12-12 连续 15 次审计（v2.11.35 – v2.11.49）及后续（v2.11.50，第 100 次 v2.11.51） — 第 85–100 章、各轮通用流程与候选查找方法（第 51–84 次仅记于 CHANGELOG）
- [REVIEW_2026-12-14.md](03-development/REVIEW_2026-12-14.md): 2026-12-14 连续 15 次审计（v2.11.52 – v2.11.66） — 第 101–115 章
- [REVIEW_2026-12-16.md](03-development/REVIEW_2026-12-16.md): 2026-12-16 连续 20 次审计（v2.12.0 – v2.12.19） — 第 116–135 章
- [REVIEW_2026-12-17.md](03-development/REVIEW_2026-12-17.md): 2026-12-17 5 次完整流程迭代（v2.12.19 → v2.12.20） — 第 136–140 章

**handover**（韩语）
- [game-and-decompile.md](../docs/handover/game-and-decompile.md): 游戏构建与验证记录、UpdateGuard、转储与反编译路径
- [hooks-summary.md](../docs/handover/hooks-summary.md): 核心 Hook 目标、RVA 及各模块行为摘要
- [rationale.md](../docs/handover/rationale.md): 设计意图与绕过策略（Rationale）
- [dead-ends.md](../docs/handover/dead-ends.md): 尝试后失败的方案（Dead Ends）
- [build-release-ops.md](../docs/handover/build-release-ops.md): 构建、CI、sigcheck、发布、日志、存档备份与部署规则

**04-game-reference**
- [MODE_SELECT.md](04-game-reference/MODE_SELECT.md): 7 种模式与 8 种主题
- [RESULT_ANIMATIONS.md](04-game-reference/RESULT_ANIMATIONS.md): 结算界面 Shii 演出与特殊曲目
- [SKINS.md](04-game-reference/SKINS.md): 齿轮/音符皮肤配对
- [DLC.md](04-game-reference/DLC.md): 11 款 DLC 构成
- [DIFFICULTIES.md](04-game-reference/DIFFICULTIES.md): 5 个难度等级与 Starlight
- [EVENTS.md](04-game-reference/EVENTS.md): 愚人节残留痕迹、游戏内置音符抖动

**90-archive**（韩语）
- [hooks_initial_candidates.md](../docs/90-archive/hooks_initial_candidates.md): 项目早期 Hook 候选笔记

## 文档可信度

- 技术交接的原始文档是仓库根目录的 [AGENTS.md](../AGENTS.md)（韩语）。本文件夹按主题展开说明其内容；若两者存在差异，请以 `AGENTS.md` 和代码为准。
- 从游戏数据中读取的数值（皮肤、模式、结算演出）均已使用 UnityPy 直接读取 `sharedassets0.assets`、`level5~12` 和 `contents_assets_all_*.bundle` 加以确认。读取方法见 [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md)。
- 标有“未实机验证”的功能仅完成了构建与部署，尚未在游戏中直接观测验证。
