[한국어](../../docs/03-development/HANDOVER_NOTES.md) · [English](../../docs-en/03-development/HANDOVER_NOTES.md) · [日本語](../../docs-ja/03-development/HANDOVER_NOTES.md) · [简体中文](HANDOVER_NOTES.md)

> 本文档为韩语原版的翻译。

# 详细技术笔记 & 调查归档

为保持 `AGENTS.md` 简洁而拆分出来的详细技术记录。

## 1. Steam Build 26455233 兼容性检查 (2026-11-07)

- `global-metadata.dat` 与 2026-10-28 保持一致，仅 `GameAssembly.dll` 与资源（`infinitia_assets_all_*`、banner/icon/select/session/thumbnail 资源包、`Previews.bank`、`catalog.json`）发生变化。
- 更新前 `cpp2il_out` 与新输出在类型、字段（含偏移）、方法签名、RVA 共 183,159 项上差异为 0，`slices/` 425 个函数字节完全一致。
- 构建 `26455233` 中 `AGENTS.md` 的 RVA 依然有效，以 `cpp2il_out` 作为公共基准。

## 2. UnitySession 连接器缺失原因及解决 (2026-11-07)

- 离线启动跳过 BACKND 初始化，导致 `Backend` 内部静态状态（字段 `0x30`）为 null → 在 `UnitySessionModule.<WaitInitialize>d__6` 中执行 `BackEndChatServer.Initialize` → `Backend.GetBackndChatSettings` 报 NRE (`Player.log`) → `UnitySessionModule.Initialize`（注册 `IConnector` 等提供者）中断，导致 `GetProvider<IConnector>()` 为 null。
- 结果在 `get_IsConnect` (RVA `0x601820`)、`Ingame.UnitySessionProcessor.InitailizeViewItem` (RVA `0x622780`)、结束回调 `SixtarGlobal.<>c.<GotoPlayScene>b__54_2` 处发生 NRE。
- **根本应对：** 在 `BackEndChatServer.Initialize` (RVA `0x55C9D0`) Prefix 中处于离线 (`BlockServerUpload`) 时跳过，即可让 `<WaitInitialize>` 正常推进到 `UnitySessionModule.Initialize` 完成提供者注册。
- **安全网：** `UnitySessionModule.get_IsConnect` Prefix（连接器为 null 则返回 false）、`Ingame.UnitySessionProcessor.InitailizeViewItem` Prefix（连接器为 null 则 `Destroy(gameObject)`）。

## 3. 皮肤构成 & 愚人节调查 (2026-10-30)

- **皮肤构成 (`sharedassets0.assets` UnityPy 分析)：**
  - 轨道 22 个、音符 11 个（`GearSkin`/`NoteSkin`、`MultipleOperationsOption`）。
  - 同名配对：`default`、`fkns`、`gothic`、`pianist`、`stellar`、`voyager`、`reincarnationOfKalpa`、`cosmicSymphony`。WACCA 轨道 4 个 (`WaccaLily`/`LilyR`/`Reverse`/`S`) ↔ 音符 `wacca`。
  - `button01_*` 不是隐藏音符皮肤，而是轨道两侧按键按钮的精灵图。
- **游戏内置 `NoteShake` 选项（未移植 NoteSway 的原因）：**
  - `NoteObject.GetPosX`/`set_HeadPosition` (RVA `0x67EC40`/`0x67F470`) 在 `NoteShake` 选项 (`0 = Enable / 1 = Disable`) 开启时会应用基于到判定线距离的正弦 x 偏移，无日期限制。
- **2023 愚人节活动（“拉米的叛乱”）：**
  - 当前构建中不存在涂鸦风格模式选择主题（ModeSelect 只有 Default/2021Xmas/CrossingDelta/FlowerAndDestiny/Touhou01/LuminousAndDarkness/Wacca/kalpa）。仅保留了活动曲目 `It's RAMIx` 资源包 (`itsramix_assets_all_*.bundle`)。

## 4. 保留 24 个旧版离线 Hook 的原因 (2026-11-15)

- `tools/version_diff/xrefs.py` 静态调用分析结果显示，虽然 `ManagerWebRequest` 主要由旧版管理器 (`RhythmGame.*.Manager*`) 调用，但 `UserAccountModule.SetFlag` 在翻新版 `StarlightUnlocker`·`ManagerPlay` 中也会调用，`ItemHelper.CheckOwnedState` 在全局 `TrackData.IsOwned/IsVisible` 中也会调用。
- 由于旧版与翻新版交织，无法在静态层面保证“不会被调用”，因此保留。

## 5. `[CriticalPatch]` (23 个) & `[IcfShared]` (2 个) 与统一缓存指纹 (2026-11-20)

- **统一二进制指纹 (`UpdateGuard.BinaryFingerprint`)：** 以 `"{buildId}|{gameAssemblySize}|{gameAssemblyStamp}|{metadataHeader}"` 格式统一了 `BuildState.txt`·`LambdaMap.json`·`IcfCounts.txt` 的缓存失效判定（去除 `mtime` 依赖、防止复制文件夹时无谓重扫、立即检测同大小重编/元数据替换）。
- **`[CriticalPatch]` 列表（23 个 — 缺失时 `[UpdateGuard]` 会报告 `문제 있음`）：**
  - `Core.cs` / `Features/Core.PlayPatches.cs` (8 个)：`CategorySelectController_LoadData_Patch`、`RhythmGameUtils_GetSelectableCategoty_Patch`、`TrackSelectController_GetTracks_Patch`、`SixtarGlobal_GotoPlayScene_Patch`、`SixtarGlobal_GotoPlayScene_LoadBundle_Patch`、`SixtarGlobal_GotoMusicSelect_Patch`、`MikazukiConverter_Parse_Patch`、`SoundModuleForFMOD_Play_Patch`
  - `Features/OfflineBypass*.cs` (10 个)：`BackEndWebRequest_InitializeModule_Patch`、`BackEndWebRequest_Exit_Patch`、`BackEndRequestService_GetTableVersions_Patch`、`BackEndUserDataService_GetUnlockData_Patch`、`BackEndUserDataService_RequestTravelModeArkkRewards_Patch`、`BackEndRankingService_SubmitTravelHighScore_Patch`、`BackEndRankingService_TravelHighScoreRequest_Start_Patch`、`UpdateCheckController_Initialize_Patch`、`BackEndChatServer_Initialize_Patch`、`ClientDataProvider_InitializeModule_Patch`
  - `Features/PlayAssist.cs` (4 个)：`PlayRecordModule_RecordPlayData_Patch`、`PlayRecordModule_RecordAdventurePlayData_Patch`、`PlayRecordModule_RecordCoursePlayData_Patch`、`PlayRecordModule_RecordLicensePlayData_Patch`
  - `Managers/CustomAudioManager.cs` (1 个)：`SoundModuleForFMOD_Stop_Patch`
- **`[IcfShared]` 列表（2 个）：**
  - `Features/CustomJackets.cs`：`PlayLoading_JacketCallback_Patch`、`PlayLoading_ThumbnailCallback_Patch`（`MaxShared=2`，与 Outer Space 版 `DisplayClass35_0` 的 `<>4__this` 偏移相同）

## 6. 实机验证现状 (2026-11-30, v2.4.3)

- v2.10.1~v2.11.0（2026-12-10，第 5 次 10 轮连续审计，[REVIEW_2026-12-10.md](REVIEW_2026-12-10.md) 总结）：`PngDecoder` 首次缩小合并、运行时检测 `hwa\` 删除、Steam 更新进行中·文件损坏警告、启动缓存共享读取·重试、统一自制曲目 ID 前缀、强化离线存档删除、MP3 正曲 `ACCURATETIME`、跳过马拉松中已删曲目、`release.ps1` 整理。离线验证（xUnit 530 项·`bodycheck`·`sigcheck` 133/0/0/6·`docs_sync --check --trx`）完成，**未实机验证** — 下次实机时按总结清单检查（VBR MP3 曲终·恢复位置、大尺寸封面、马拉松删曲、无更新警告）。
- v2.9.1~v2.10.0（2026-12-09，第 4 次 10 轮连续审计，[REVIEW_2026-12-09.md](REVIEW_2026-12-09.md) 总结）：`Loaders/` 无分配序数比较·缓冲区复用·PNG 降采样展开、`ModLog` `AsyncLocal` 并行工作线程捕获、`UpdateGuard` `BuildState.txt` 共享读取、`NativeLambdaScan` 缓冲区外尾调用 `jmp` 防御、`OfflineBypass` `IsSteamValid()` 7 处异常隔离·存档路径缓存、`Core`/`PauseWatch`/`PlayAssist`/`NoteEffects` `WasCollected`·Finalizer 隔离、`ShapeMask` 上限·`NaN` 防御、`AtomicFileTests` 消除 `xUnit1031` 警告、`SteamClientIsValidIsReadOnlyInsideTry` 卫生测试。xUnit 469→484 项，全部**未实机验证**（确认清单见 REVIEW 总结末尾）。
- v2.8.1~v2.9.0（2026-12-07，第 3 次 10 轮连续审计，[REVIEW_2026-12-07.md](REVIEW_2026-12-07.md) 总结）：`bool` Prefix 隔离·场景加载分阶段隔离、离线保存同内容跳过重写·新服务器/Steam 成员监控 (`dumpdiff --offline-candidates`)、基于 `IsDefined` 的补丁特性安全搜索·枚举返回核对、共享读取 Steam 清单、`HwaScan` 并行扫描、`AudioMath` 拆分·媒体防护、`NoteCoverMath` 拆分·`Overlay.Clamp01(NaN)`·分数 Hook 隔离、`LambdaNames`/`LambdaTranslator`/`IcfScanner` 防护、`sigcheck`·`release.ps1`·`CriticalPatch` 卫生检查。xUnit 426→469 项，全部**未实机验证**（确认清单见 REVIEW 总结末尾）。
- v2.7.1~v2.8.0（2026-12-06~07，第 2 次 10 轮连续审计，[REVIEW_2026-12-06_2.md](REVIEW_2026-12-06_2.md) 总结）：Lambda 翻译命名规则·ICF 缓存纯模块、基于系统区域设置 (`GetACP`) 的 CP949、封面·BGA·音频·判定·音符绘制·解锁·曲目开始 Hook 异常隔离、`Resume(time)` 残留暂停、判定条形状精灵失败缓存、未运行 Steam 时语言总是英文的问题（全球化不变模式）、将测试运行时改为与 MelonLoader 相同的不变模式、`docs_sync --trx`。xUnit 331→426 项，全部**未实机验证**（确认清单见 REVIEW 总结末尾）。
- v2.6.1~v2.7.0（2026-12-06，10 轮连续审计，[REVIEW_2026-12-06.md](REVIEW_2026-12-06.md) 总结）：游玩流程·曲目结束·分类·签到·启动阶段异常隔离、未运行 Steam 存档位置·等待更新警告 (`SteamManifest`)、CP949 短韩文·低位深 PNG、试听循环·封面共享读取、按音符速度混乱复用对象倍率·按键显示小键盘名称、配置行末备注、ICF 桩判定纯化、`AtomicFile` 重试·刷盘、CI Windows 测试·文档测试数自动化·`release.ps1` 镜像同步。xUnit 186→331 项，全部**未实机验证**（确认清单见 REVIEW 总结末尾）。
- v2.4.3 (2026-11-30)：`KeyViewer` 池优先绘制解决判定条缓存失效、`GotoPlayScene` Prefix 重载配置（`CustomMarathon=1` 立即生效）、`CustomNoteSkin` 重载销毁纹理·统一 `HwaStamp.FoldFiles`·启动时间戳快照、`CustomMarathon` 自动切换失败警告 1 次后中断、`PauseWatch` 托管引用保留 `_processorObj` 且 `[Pause]` 日志受 `DebugLog` 控制、`NoteEffects` `finally` 保证卸载补丁、`MediaOverrideManager` 观测 fault 异常、`JudgmentBar` `MakeSprite` 异常时销毁 `tex`、`SxtgBmsConverter.Lcm` 溢出时返回 `MaxResolution` (3072)、`UpdateGuard` PE `TimeDateStamp` 核对（`26455233` vs `26945073`）、5 处拼写容错显式指定 `paramTypes`、`PatchPreflight` 检查外部辅助协程 `MoveNext()`、`HOOK_TABLE.md` 125 个 (`icf_check.py` 125/125)。离线验证 xUnit 115 项·`bodycheck`·`sigcheck` 通过。
- v2.4.2 & 构建 `26945073`（`Release 1 (1028)`，2026-11-28~30）：`PauseWatch` 暂停期间隐藏覆盖层·自制曲目退出无崩溃 (`ForgetAll`)·构建 `26945073` 自制曲目 (`il vento d'oro`, `AutoPlay=True`) `Renewal_Play` → `Result` 0 异常实机完赛并登记到 `UpdateGuard.VerifiedBuilds`。
- v2.4.0~v2.4.1 (2026-11-27)：消除判定条内存拷贝瓶颈、BMS 最大分辨率 3072 上限·0/极小 BPM·稀疏小节防御、CJK 编码缓存、字段注入大小写容错、自定义音符实时热重载。
- v2.3.9 (2026-11-26 第 2 次)：元数据规范化 Fast-Path（简单曲名跳过 5 个正则）、`StopAll` 无分配清理、场景加载 null-safety (`sceneName ?? ""`)、字段注入 `_` 前缀变体容错、BMS MaxTime `float.IsFinite` 防护。
- v2.3.8 (2026-11-26 第 1 次)：统一 `hwa` 文件夹指纹 (`HwaStamp`，排除文件夹时间)·`MaxScore` 上限。实机时需确认修改 `info.txt` 后两次进入 CUSTOM 标签页是否只打印一次 `변경 감지` 日志。
- v2.3.7 (2026-11-25 第 2 次)：判定条形状失败缓存·去除封面双重解码·缩减随机音符皮肤 setter·模板曲目选择耐受。实机时需确认随机音符皮肤游玩时的音符形状（拉伸·比例）、刚选完曲立即开始的自制曲目加载界面封面、启动日志中**没有** `[CustomCategory] 기증 곡 … 대신 씀` 警告。
- v2.3.6 (2026-11-25)：自制曲目路径闸门·音符位置 Hook 优化。实机时需确认启动日志 `[CustomCategory] 커스텀 곡 플레이 경로 패치 모두 적용됨, CUSTOM 탭 사용 가능`，以及开启速度混乱（按音符）·下隐游玩自制曲目 → 结算界面。离线验证通过 xUnit 95 项·sigcheck 114·lambdascan。
- 2026-11-18~24 变更部分（v2.3.0~v2.3.5：文件拆分、`verifiedPlay`、签名比对·重载/变更签名自动选择、加载器指纹、增量重扫、第 2 次全文件审计）已完成离线验证：**Release/Debug 构建（0 警告/0 错误）、xUnit 94 项、`tools/bodycheck` 通过、`tools/sigcheck` 114 项通过·0 错误·0 替代解析、`lambdascan` `ALL PASS`**。
- 自 v2.3.5 起，即使是 `VerifiedBuilds` 中的构建，只要元数据·UnityPlayer·加载器发生变化，在实机游玩通过前都不会更新 `BuildState.txt`（此前从第 2 次启动起无需实机就会作为“已验证构建”通过）。
- v2.4.4 ~ v2.6.0（2026-12-01~05）变更部分已完成离线验证：**Release 构建（0 警告/0 错误）、xUnit 184 项、`tools/bodycheck` 通过（含 `--interop`）、`tools/sigcheck` 通过 133·错误 0·警告 0·需运行时核对 6（含 `CheckTokens`）、`lambdascan` `ALL PASS`、`icf_check.py` 139/139、`check_update.ps1` 差异 0**。下次实机会话中通过**游玩 1 首自制曲目 → `Result` → 返回 `MusicSelect`** 并确认 `Latest.log`（`패치 137개 모두 적용 완료`、`verifiedPlay=` 记录）/ `Player.log`（0 异常）即可一次性实机复验所有变更。

## 7. 补丁参数签名核对 (2026-11-19, 11-20 强化)

- **问题：** Harmony 仅**按名称**把 Prefix/Postfix/Finalizer 参数绑定到目标参数。即使游戏更新改变了目标参数的类型（例如 `int` → `long`、`Il2CppSystem.Action<int>` → `Action<long>`），补丁仍会照常挂载并在首次调用时按错误大小读值。由于模组是用旧 Interop 编译的，既没有编译错误，`PatchPreflight` 也只看“消失的成员”、ICF 检查只看“共享地址”，此处曾存在漏洞。
- **解决：** `Managers/PatchSignatureCheck.cs`（纯反射）。在 `PatchResilience.ApplyAllPatches` 中紧随目标解析之后、ICF 扫描之前执行。判定标准：
  - 跳过（`[Harmony/Signature] … 건너뜀`，计入预检跳过数，若是 `[CriticalPatch]` 则报关键缺失）：目标上不存在的参数名 / 值·指针类型不匹配（同大小整数·枚举之间允许）/ 位置参数 (`__0` 等) 越界·类型不匹配 / 静态目标使用 `__instance` 或值↔引用不匹配 / void 目标使用 `__result`。
  - 仅警告：引用类型彼此不可赋值 / 未知 `__*` 特殊参数拼写错误。由于 Interop 包装器只包裹指针，不会立即崩溃，是否真出问题取决于补丁对该对象做什么，因此不跳过。
  - 忽略：`__state`、`__exception`、`__originalMethod`、`__runOriginal`、`__args`、按值接收的 `object` 参数。
  - v2.3.5 强化：用 `ref object` 接收值类型则报错；`bool`↔`byte`·`char`↔`short` 不再视为同大小整数；`___字段` 注入参数会核对目标类（含基类）是否存在该字段/属性且类型匹配。
- **误报验证：** 用当前构建 `26945073` (v2.6.0) 的真实 `Il2CppAssemblies` 运行 `tools/sigcheck`，133 个通过，0 错误，0 警告。其余 6 个（`BackgroundUIProcessor_VideoCallback`、`PlayLoading_JacketCallback/ThumbnailCallback`、`ResultBackground_JacketCallback`、`ResultTrackInfo_Callback3/4`）需要 `LambdaTranslator` 查看原生机器码才能确定目标，因此在离线状态下计为 `런타임대조필요`，但参数与 IL 标记检查在离线状态下同样通过。
- **`ResolveMethod` 强化：** 不带参数类型仅按名称查找时，若更新新增重载，HarmonyX `AccessTools.Method` 会抛出 `AmbiguousMatchException`（或若存在 0 参数重载则吞掉 `AmbiguousMatchException` 返回 0 参数方法）。现在先用 `SameNameMethods` 统计候选并转入名称·数量比对，候选有多个时不挑选并报 `[Harmony/Resolve]` 警告；通过名称·数量替代找到时也发警告（此前静默替代 → 可能挂载到类型已变的目标上，现在后续会由 `PatchSignatureCheck` 核对类型）。
- **实机：** 基于构建 `26945073` 的实机启动确认 `[Harmony/Signature]`·`[Harmony/Resolve]` 行 **0 条** 且 `패치 123개 모두 적용 완료` (2026-11-30)。v2.4.4+ 变更需在下次实机启动时复验。

## 8. 重载自动选择 (2026-11-20)

- 在游戏的 HarmonyX (`MelonLoader/net6/0Harmony.dll`) 中，`AccessTools.Method(type, name)` 当同名方法有多个时不会返回 null 而是抛出 `AmbiguousMatchException`（在 scratchpad 控制台确认）。Harmony 类处理器也做相同解析，因此该补丁会整块失败。
- 当 `ResolveDeclaredTargets` 捕获此异常时（仅限普通方法且未指定参数类型时），会通过 `PatchSignatureCheck.PickOverload` 选出匹配补丁参数的重载，并将该补丁类放入 `ManualTargets` 以 `PatchManually` (`harmony.Patch(target, prefix, postfix, finalizer)`) 挂载。本模组不使用 Transpiler，故不处理。
- `TargetMethod()` 内的 `ResolveMethod`（拼写容错）不知晓补丁参数类型，因此不做挑选只留警告。新的拼写容错补丁请像 `ResolveMethod(type, new[] { typeof(...) }, ...)` 这样传入参数类型。
- **挑选变更的签名 (2026-11-23, v2.3.2)：** 若指定了参数类型的目标因更新消失，仅当同名方法**只有一个**且与补丁参数匹配时，`PatchSignatureCheck.PickChangedSignature` 才选中并通过 `PatchManually` 挂载。只要有任何一项走替代解析，`FallbackResolved` 就会增加且 `업데이트 점검 결과` 要求实机确认而非“正常”，自 v2.3.5 起该次运行也不会留下实机确认记录。
- **拼写容错属性在补丁外也要动态读取 (v2.3.5)：** 如果仅 Hook 动态查找拼写错误属性（`CurrectionVolume` 等）而在其他代码中编译期直接读取，在修正拼写的更新中 `PatchPreflight` 会连带跳过调用该代码的补丁。读取也请统一使用 `PatchResilience.CreateValueGetter`。
