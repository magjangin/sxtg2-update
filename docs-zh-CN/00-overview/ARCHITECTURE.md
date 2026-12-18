[한국어](../../docs/00-overview/ARCHITECTURE.md) · [English](../../docs-en/00-overview/ARCHITECTURE.md) · [日本語](../../docs-ja/00-overview/ARCHITECTURE.md) · [简体中文](ARCHITECTURE.md)

> 本文档为韩语原版的翻译。

# 架构

## 模块组成

```text
mod/
├── Core.cs                   入口点 (MelonMod)。CUSTOM 标签页、谱面注入、音频连接、曲目结束时机
├── Features/
│   ├── OfflineBypass.cs      完全离线 / 服务器关闭绕过（翻新版 BACKND 45 个 + Steam/FSForSteam 7 个 + 旧版 24 个，共 76 个）
│   ├── Unlock.cs             全曲、DLC、物品拥有、隐藏曲目解锁覆写（8 个 Hook）
│   ├── CustomBga.cs          游戏内自定义 BGA URL 替换及播放/暂停（5 个 Hook）
│   ├── CustomJackets.cs      选曲/列表行/加载/暂停/结算封面的异步/延迟应用（10 个 Hook）
│   ├── PlayAssist.cs         判定管线：AutoPlay、AllPerfect、MaxScore、分数反转、记录拦截
│   ├── PauseWatch.cs         暂停状态 (_pauseTime) 追踪 → 隐藏覆盖层、DebugLog 诊断（5 个 Hook）
│   ├── Overlay.cs            uGUI 即时模式绘制（Box/Rgba、值缓存）
│   ├── JudgmentBar.cs        判定条
│   ├── KeyViewer.cs          按键显示
│   ├── NoteEffects.cs        速度混乱、下隐、渐显渐隐（仅在使用时打补丁）
│   ├── CustomNoteSkin.cs     CustomNotes\*.png 音符皮肤
│   ├── RandomNoteSkin.cs     游戏内音符皮肤随机应用
│   ├── CustomMarathon.cs     自制曲目连续游玩
│   ├── CustomMusicSelect.cs  从结算 → 列表返回时的光标位置
│   └── AttendancePopup.cs    关闭签到奖励窗口自动弹出
├── Managers/
│   ├── AtomicFile.cs         .tmp → File.Move 原子写入（失败时清理 .tmp）
│   ├── BuildFingerprint.cs   游戏文件指纹（大小、PE 时间戳、元数据头、加载器版本）比对及实机验证追踪（纯逻辑）
│   ├── CustomTrackManager.cs hwa 扫描（工作线程）·变更检测重扫、专辑信息、谱面文本（缓存）、TrackData 复制
│   ├── HwaStamp.cs           hwa/CustomNotes 文件夹变更检测指纹（文件名、大小、修改时间，纯逻辑）
│   ├── CustomAudioManager.cs FMOD Core 流播放/暂停/音量
│   ├── ScoreMath.cs          MaxScore 范围适配及 int 饱和分数换算（纯逻辑）
│   ├── MediaOverrideManager.cs 封面异步加载、BGA URL 替换
│   ├── ModConfig.cs          SaveCustomKey\config.txt 读取/迁移
│   ├── ModConfigParser.cs    config.txt 纯解析、颜色规范化、v7~v14 迁移辅助（纯逻辑）
│   ├── PatchResilience.cs    更新耐受（闭包/协程动态搜索、拼写错误双向解析、通过 ICF 防护跳过补丁）
│   ├── IcfScanner.cs         运行时 ICF 检查（共享 Hook 目标地址的 IL2CPP 方法数，按构建缓存）
│   ├── LambdaTranslator.cs   双层包装 Lambda 翻译器（Fast-Path 缓存 + x64 原生偏移智能翻译）
│   ├── NativeLambdaScan.cs   从 Lambda 机器码中查找所有者 → 目标字段加载（按指令级寄存器追踪，纯函数）
│   ├── X64Decoder.cs         最小 x64 指令长度解码器（供 NativeLambdaScan 使用，已与 capstone 对照测试）
│   ├── PatchPreflight.cs     补丁应用前预 JIT 检查（含外部辅助协程 MoveNext()，跳过缺失 Interop 成员的补丁）
│   ├── PatchSignatureCheck.cs 补丁参数 ↔ Hook 目标签名比对、重载/变更签名选择（纯反射）
│   ├── ModLog.cs             工作线程日志缓冲区（在主线程输出）
│   └── UpdateGuard.cs        Steam Build ID · PE 时间戳校验及 Unity 内部异常转发
├── Loaders/
│   ├── BmsParser.cs          BPM、最后一个音符结束时间、#TITLE/#ARTIST
│   ├── SxtgBmsConverter.cs   sxtg2 通道 → 游戏通道、3 位数值规范化
│   ├── PngDecoder.cs         托管代码 PNG 解码器（工作线程）
│   ├── TextDecoder.cs        非 UTF-8 编码判别（曲目信息、BMS）
│   └── TrackInfoParser.cs    info.txt / trackinfo.txt，曲名/曲师规范化
└── Models/CustomAlbumInfo.cs 单个专辑的路径与元数据
```

## Harmony 应用方式

```text
[assembly: HarmonyDontPatchAll]          ← 关闭 MelonLoader 自动 PatchAll（开启时所有 Hook 会执行两次）
Core.OnInitializeMelon
  ├─ CustomTrackManager.Initialize: 在工作线程启动 hwa 扫描（CustomNoteSkin PNG 解码也在工作线程进行）
  ├─ PatchResilience.ApplyAllPatches(HarmonyInstance, LoggerInstance, gameRoot)
       → 查找补丁类使用 IsDefined（不解析特性参数 typeof(游戏类型) — 即使类型消失其余补丁仍可挂载），按补丁分别 try 准备
       → PatchPreflight.Check: 预 JIT 补丁代码与调用图（若有缺失的 Interop 成员则跳过）
       → 解析目标 (TargetMethod / [HarmonyPatch]，重载与变更的签名根据补丁参数选择并放入 ManualTargets)
       → PatchSignatureCheck.Check: 补丁参数 ↔ 目标签名（值类型不匹配则跳过）
       → 收集原生地址 (+ NoteEffects 动态目标) → IcfScanner.Prepare（同一构建则使用 UserData 缓存）
       → 按目标判断是否为空桩 (1~3 字节 ret/xor/mov) 或共享数 > 允许值 ([IcfShared]，默认 1)，满足则跳过
       → 其余通过 CreateClassProcessor(type).Patch() 或 PatchManually 应用
       → 即使其中一个失败，其余也会继续应用，日志输出 "[Harmony] 패치 N개 모두 적용 완료"
       → UpdateGuard.ReportPatchSummary: 输出一行 "업데이트 점검 결과:" + 保存指纹
  ├─ Core.CustomPlayReady: 检查自制曲目路径的 5 个必需补丁是否全部挂载（缺一则不创建 CUSTOM 标签页，v2.3.6）
  └─ (finally) CustomTrackManager.CompleteScan: 在主线程接收扫描结果与日志
```

有两个例外：
- `NoteEffects` 的 `NoteObject.set_HeadPosition` / `set_NoteLength` 会每帧按音符调用，因此不加 `[HarmonyPatch]`，而是在游玩开始时按需 `HarmonyInstance.Patch`，否则 `Unpatch`。
- 补丁目标始终通过 `typeof(...)` 指定。`AccessTools.TypeByName` 会遍历所有程序集并产生黄色警告。

## 每帧代码

仅在 `Core.OnLateUpdate` 一处运行，且仅在游玩场景 (`Renewal_Play`) 或马拉松结算横幅显示期间执行（其他场景在入口处直接返回）。

```text
OnLateUpdate (仅在 Renewal_Play 或显示马拉松结算横幅时)
  ├─ NoteEffects.OnFrame()        读取 1 次渲染器滚动倍率（供下隐/渐显渐隐使用）
  ├─ CustomMarathon.Update(now)   结算界面 Esc / 自动推进（v2.3.5：无论覆盖层如何均优先执行）
  ├─ Overlay.Begin()              画布存活、屏幕尺寸、缩放倍率仅每 30 帧查询一次
  ├─ KeyViewer.Draw()             固定 35 Image 对象池（先绘制以避免判定条 tick 增减导致索引偏移）
  ├─ JudgmentBar.Draw(now)
  ├─ CustomMarathon.Draw(now)
  └─ Overlay.End()                隐藏未绘制的对象池元素，仅在顺序变化的帧重新排序
```

其他每帧 Hook：`JudgeProcessor.Judge` Prefix（会话检测、自动演奏）、`FinishProcessor.UpdatePatternTime` Prefix（曲目结束时机）。
这两处只做字典查询级别的操作。
