[한국어](../../docs/03-development/CODE_STRUCTURE.md) · [English](../../docs-en/03-development/CODE_STRUCTURE.md) · [日本語](../../docs-ja/03-development/CODE_STRUCTURE.md) · [简体中文](CODE_STRUCTURE.md)

> 本文档为韩语原版的翻译。

# 代码结构

`mod/` 共 59 个文件，15,774 行（2026-12-17 v2.13.0 更新）。纯模块单元测试位于 `tests/SixtarGateMod.Tests/`（29 个测试文件，674 项；含测试桩 `TestStubs.cs` 共 30 个 `.cs`）。模块关系见 [ARCHITECTURE.md](../00-overview/ARCHITECTURE.md)，Hook 列表见 [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md)。

| 文件 | 行数 | 职责 |
| --- | ---: | --- |
| `Core.cs` | 527 | 入口点。`DebugLog` (`[InterpolatedStringHandler]`)，启动·场景加载·`OnLateUpdate` 按模块隔离，CUSTOM 分类/曲目列表补丁 |
| `Managers/UpdateGuard.cs` | 476 | Steam 构建验证（大小+PE `TimeDateStamp`，无法读取清单时按二进制判别），`HasRequiredBinaryKeys` 可信指纹比对，`Il2CppDataDirectory` 优先搜索，补丁检查单行摘要，Unity 异常转发 |
| `Loaders/BmsParser.cs` | 470 | `ReadOnlySpan<char>` 流式解析，`#BPM0xx` 3 位头·0/极小·位置 0 BPM，反映变速 (03/08)·变拍 (02 上限 1000)·原生 `03`/`05` WAV 键，各轨道最后音符时间 |
| `Managers/LambdaTranslator.CacheAndReflection.cs` | 464 | Lambda 翻译器：协程状态机翻译·缓存绑定/RVA 比对·反射索引·JSON 映射读写 |
| `Managers/PatchResilience.cs` | 456 | 更新耐受：协调补丁应用 (`ApplyAllPatches`)，`IsDefined`·预 JIT/签名/ICF 检查，目标解析·手动打补丁 |
| `Managers/MediaOverrideManager.cs` | 443 | 封面异步/缓存（`TryGetCachedSprite`，I/O 失败时跳过同步重读，`LoadRawTextureData` `w*h*4`，`finally` 销毁临时 `Texture2D`），BGA URL |
| `Features/OfflineBypass.cs` | 436 | 完全离线·服务器关闭绕过（公共辅助·翻新版 BACKND Web/请求/用户数据服务） |
| `Managers/PatchResilience.Accessors.cs` | 424 | 更新耐受：原生指针/空桩防护，拼写容错方法·闭包·协程解析，缓存的 Expression 访问器·克隆器 |
| `Managers/ModConfig.cs` | 423 | 配置文件 I/O（`FileShare.ReadWrite`、`AtomicFile`、`TextDecoder.InfoFallback`、`(LastWriteTimeUtc, Length)` 比对、`MaxScore` `double`）。纯解析/迁移委托给 `ModConfigParser` |
| `Managers/X64Decoder.cs` | 415 | 最小 x64 指令长度解码器 + 寄存器写入掩码 (`0F 38`/`0F 3A`/`F3 0F 7E`/高字节 `AH..BH`·`blsr`/`mulx`·`REX.W`+`0x66`·`cmov`/`movzx`/`cmpxchg`) |
| `Features/Core.PlayPatches.cs` | 409 | `Core` 拆分：进入游玩 (`GotoPlayScene`·资源包回调·返回)，BMS 谱面注入 (`MikazukiConverter`)，曲目结束延长 (`FinishProcessor`)，自定义音频路由 |
| `Features/OfflineBypass.RankingAndSession.cs` | 406 | 离线绕过：翻新版商店/排行 (`Travel` `[CriticalPatch]`)·模式选择版本检查·UnitySession 连接器隔离 |
| `Features/PlayAssist.cs` | 406 | 判定会话（确认边界指针重置、`EndPlay` 按模块 `Cleanup` 隔离、每首恢复默认判定范围），AutoPlay，AllPerfect，分数 (`UpdateScore`·倒计时·`Finalizer`)，自制/辅助时始终拦截保存（含 `RecordAdventurePlayData` `[CriticalPatch]`） |
| `Managers/HwaScan.cs` | 390 | hwa 文件夹纯扫描（曲目文件夹枚举·4 个及以上并行读取，曲目信息·BMS 头解析，媒体文件选择，曲目 ID 冲突编号，指纹复用）（纯模块） |
| `Loaders/SxtgBmsConverter.cs` | 382 | sxtg2 → 游戏 BMS（`TryParseDataSpan` 去空行，`#BPM0xx`·通道 `03` 3 位规范化，按时间顺序 `02/03`·`04/05` 配对校验 + XOR 切换，`MaxResolution = 3072`） |
| `Loaders/GameBmsNormalizer.cs` | 373 | 将游戏 `BMSConverter` 拒绝或误读的谱面按音符时间原样重写（未知通道·小节长度·重复行·变速顺序·`#BPM` 行，v2.11.47；空格·缩进·远距离变速 32 位溢出，v2.11.51）。无问题则原样保留 |
| `Loaders/PngDecoder.cs` | 362 | 托管代码 PNG 解码器（8 位 0/2/3/4/6 + 16 位 0/2/4/6 + 1/2/4 位灰度·调色板，null/`tRNS <= 256`/`IHDR`/`PLTE`/`MaxPixels` 校验，单 `IDAT` 零拷贝流，按行去滤波 (`bpp`)·横/纵箱式缩放） |
| `Features/CustomJackets.cs` | 356 | 选曲（`TryGetCachedSprite`·防列表行陈旧），加载（`IsApplied` 无分配检查·跳过重复应用），暂停，结算界面封面覆写 |
| `Managers/LambdaTranslator.cs` | 354 | 双层包装 Lambda 翻译器核心：指纹缓存初始化·摘要·闭包方法翻译入口 |
| `Features/NoteEffects.cs` | 353 | 速度混乱、下隐/渐显渐隐、`HeadPosition`/`NoteLength` 动态补丁拆分（`SetNotePatches`·同音符指针缓存·`renderRange` 恢复） |
| `Managers/CustomTrackManager.cs` | 347 | hwa 扫描协调（工作线程·原子交换、排除 `IsFavorite` 复制、`RefreshIfChanged` 1 秒间隔、删除文件夹时重置媒体失败记录），谱面文本缓存（含大小） — 纯扫描委托给 `HwaScan` |
| `Managers/PatchSignatureCheck.cs` | 342 | 补丁参数 ↔ Hook 目标签名比对（名称·值/结构体/指针类型·位置参数 `__0`·`__instance`·`CompareResult` `IsAssignableFrom`·同大小整数/枚举返回·精确大小写 `FieldInfo`+`___0`），`PickOverload`，`PickChangedSignature`，`SameNameMethods` |
| `Managers/LambdaTranslator.NativeScan.cs` | 341 | Lambda 翻译器：x64 机器码比对 (`SafeReadableBytes`·`RtlLookupFunctionEntry`)·候选过滤·回调/内部方法翻译 |
| `Managers/ModConfigParser.cs` | 334 | `config.txt` 纯解析·颜色规范化·v7~v14 不区分大小写迁移·数字解析警告·初始化辅助（不依赖游戏 DLL 的纯模块） |
| `Features/OfflineBypass.Legacy.cs` | 321 | 离线绕过：旧版管线 (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`) |
| `Managers/OfflineSaveStore.cs` | 315 | 未运行 Steam 时 Steam Cloud → `UserData\SixtarGateMod.OfflineSave\` 本地存储（展平名称·拒绝 `..`·设备名·末尾点·180 字符哈希，旧 `OfflineSave\` 辅助读取，原子写入·内容相同则跳过写入），OS 语言 → Steam 语言名称（纯模块） |
| `Features/Overlay.cs` | 313 | uGUI 即时模式绘制，`Item.Go` 缓存·单调递增 `SiblingOrder`，`Box`/`Rgba`/`White`，`InvalidateSpriteCache`，`ForceRecheck`，字体重新解析后同步至池 |
| `Features/CustomNoteSkin.cs` | 312 | PNG 音符皮肤（暂存加载失败时保留旧皮肤、工作线程解码、精确 `.png` 过滤、`HwaStamp.FoldFiles` 实时热重载）+ 生成 Hook (`GetNoteObejct`) |
| `Managers/PatchPreflight.cs` | 305 | 补丁应用前预 JIT（`Check`·`ResolveSignatureTypes`·`InlineField` `.cctor`）及无 JIT 的 IL 标记检查（`CheckTokens`，与 `tools/sigcheck` 共用）·外部协程 `MoveNext()` 检查 |
| `Loaders/TextDecoder.cs` | 303 | 文本编码判别：BOM (UTF-32 缓存 LE/BE·UTF-8·UTF-16) → 严格 UTF-8 → 代码页并发缓存 (`FileShare.ReadWrite \| Delete`) |
| `Managers/CustomAudioManager.cs` | 273 | FMOD Core 流播放/停止/跳转（`LocalStream.LengthMs` 缓存·`getMasterChannelGroup` 结果检查·`ChangeVolume` 精确签名·`ApplyVolumes` null 防护·`ForgetAll`） |
| `Loaders/TrackInfoParser.cs` | 270 | info.txt / trackinfo.txt（韩/英/中/日键，`LevelKeys` 优先级，取首个值），`NormalizeMetadataText` Fast-Path（`:`/`-` 例外） |
| `Features/CustomMarathon.cs` | 263 | 马拉松（`Queue.Count == 0` 完成横幅·保持 `Loading`·Pause→Exit·异常防护，中断清理统一走 `Abort()`） |
| `Features/RandomNoteSkin.cs` | 251 | 随机音符皮肤（延迟 `_getNoteRef`·预制体值读取 1 次·防空缓存固化，生成 Hook 与 CustomNoteSkin 共用） |
| `Features/OfflineBypass.Steam.cs` | 246 | 离线绕过：未运行 Steam 时 `ClientDataProvider` 回退·Steam Cloud 4 种本地重定向·OS 语言·DLC/成就防护 |
| `Managers/IcfScanner.cs` | 236 | 运行时 ICF 检查：Hook 目标地址共享数（未扫描 `-1`，`_base == IntPtr.Zero` 内存扫描回退），`[IcfShared]`，原子缓存（不变区域性） |
| `Managers/BuildFingerprint.cs` | 207 | 指纹（大小·PE 链接时间·元数据版本/头部哈希）比对·`HasRequiredBinaryKeys`·`SameBuild`，`VerifiedPlayTracker`（含 `PlayLoading` 异常追踪）纯逻辑 |
| `Features/JudgmentBar.cs` | 205 | 判定条（索引推进·16 个批量清理，`maxMs <= 0` 防御，`-0.0f`·`0.0 ms (FAST)` 清理，`ShapeCache` `Reset` 批量清理） |
| `Managers/NativeLambdaScan.cs` | 193 | 在 Lambda x64 函数体中按指令追踪闭包 → 所有者 → 目标字段加载（`DefaultScanBytes=256`，前向分支 `i > maxBranchTarget`，单字节 `0xCC` 停止） |
| `Features/CustomBga.cs` | 176 | 游戏内 BGA URL 覆写（`BackgroundUIProcessor` 初始化·回调·异常防护·`bgaPlayer` 缓存·确认 `VideoSource.Url` 后替换 PlayBGA/PauseBGA/IsVideoPlayable） |
| `Managers/SteamManifest.cs` | 164 | 读取 Steam `appmanifest`：Steam 写入期间也可共享读取与重试 (`ReadText`)，`buildid`（精确键·不区分大小写），待更新（`TargetBuildID` 不匹配·`StateFlags` 需要更新位），忽略末尾分隔符的 `steamapps` 路径（纯模块） |
| `Managers/AtomicFile.cs` | 158 | 临时文件 (`ProcessId`+`Guid`) → `File.Move` 原子 UTF-8/字节写入工具，共享冲突时重试替换（最多 4 次·150ms），`durable` 时刷盘（供 `UpdateGuard`·`LambdaTranslator`·`IcfScanner`·`ModConfig`·`OfflineSaveStore` 共用） |
| `Managers/LambdaNames.cs` | 155 | Lambda·闭包·协程状态机命名规则（Lambda 编号、Interop/Roslyn 前缀、支持 `M_d__` 的协程名、按方法缓存正则）与翻译映射 JSON 转义（`\uXXXX`·控制字符）（纯模块） |
| `Features/PauseWatch.cs` | 153 | 暂停状态追踪（`_pauseTime`、`_processorObj` 托管引用 + `CommonPauseProcessor.IsPaused` 回退）以隐藏覆盖层，同步 `PlayStyle`（5 个 Hook） |
| `Features/KeyViewer.cs` | 143 | 按键显示（优先 `InputListenerForUnityNewInputSystem`，`SixtarInputAction` `NoInlining` 隔离，`ResetBindings` `Array.Clear`） |
| `Features/KeyLabel.cs` | 130 | 按键显示键名缩写：同时支持长/短显示名 (`Left Shift`/`LShift`)，小键盘 `N4`/`NENT`，鼠标 `LMB`，按文本元素截断 4 字符（纯模块） |
| `Features/AttendancePopup.cs` | 118 | 跳过签到弹窗（优先检查 `moveNext == null`，`_setState != null`，`LambdaTranslator.LogWarning` 及缺失 state 3 警告） |
| `Managers/HwaStamp.cs` | 111 | 文件夹变更检测指纹（文件名·大小·修改时间，隔离根/子文件夹 I/O 异常）。`CustomTrackManager`·`CustomNoteSkin` 共用 |
| `Features/Unlock.cs` | 110 | 全曲·DLC·物品拥有 (`GetItems`/`IsOwned`)·隐藏曲目 (`FindHideTracks`)·Steam (`ContentsCheckerForSteam.IsContentOwned`) 解锁覆写（8 个 Hook） |
| `Managers/ModLog.cs` | 95 | 工作线程日志缓冲区（`DebugLog=0` 时省略主日志器，保留 `RunCaptured` 异常） |
| `Managers/AudioMath.cs` | 91 | 自制音频目标解析（`TryParseAudioName`·`SelectAudioPath`）与流位置计算（`StartMs`·`TrySeekMs`）（纯模块） |
| `Managers/IcfCacheFile.cs` | 89 | `IcfScanner` 结果缓存格式 (`fingerprint=…`, `0xRVA=数量|名称`)：指纹比对、CRLF·BOM、丢弃损坏行与数量 0/-2 以下、遇新 Hook 目标重扫 (`Covers`)（纯模块） |
| `Features/CustomMusicSelect.cs` | 77 | 列表返回位置（校验 `CUSTOM_` 前缀并在离开时清理陈旧 ID） |
| `Managers/PatchOwners.cs` | 58 | 检查并整理其他模组是否也用 Harmony 对同一游戏方法打补丁与警告文本（启动末尾 `OnLateInitializeMelon`，v2.11.53）（纯模块） |
| `Features/NoteCoverMath.cs` | 57 | 音符轨道遮挡 (Hidden/FadeIn/FadeOut) 透明度计算及 `<= 0`/非有限长度 `NaN` 防御（纯模块） |
| `Features/ShapeMask.cs` | 56 | 判定条形状掩码（胶囊·菱形，白色 RGBA·0.5px 抗锯齿），形状判断（纯模块） |
| `Managers/ScoreMath.cs` | 51 | `MaxScore` 范围适配（`< 1` 默认值规范化，`double` 重载）与 int 饱和分数换算 |
| `Managers/BootEnvironment.cs` | 42 | 启动日志运行环境单行（.NET 运行时·MelonLoader 版本·模组 DLL 文件时间·大小），.NET 主版本非 6 警告（纯模块，v2.11.54） |
| `Models/CustomAlbumInfo.cs` | 38 | 专辑信息 |

## 纯模块单元测试 (`tests/SixtarGateMod.Tests/`, 674 项)

| 文件 | 数量 | 目标 |
| --- | ---: | --- |
| `LambdaNamesTests.cs` | 48 | `LambdaNames` Lambda 编号·Interop/Roslyn 前缀·闭包/状态机类型判定，协程前缀 4 种形式（含 `M_d__`）·仅限精确名称，JSON 转义往返·`\u003C`·截断 `\u` |
| `PatchSignatureCheckTests.cs` | 27 | `PatchSignatureCheck` 正常通过·参数/值/结构体/指针变更·位置参数 (`__0`)·`__instance`/`__result`（`CompareResult`，枚举返回视为同大小整数）·精确 `FieldInfo`+`___0`·索引器·`PickOverload`·`PickChangedSignature`·`SameNameMethods` |
| `PngDecoderTests.cs` | 32 | `PngDecoder` 滤波 1·2·3·4·调色板+tRNS（长度防护）·16 位（0/2/4/6，`bpp` 8 字节 Sub）·1/2/4 位灰度·调色板·拒绝超规格位深组合·箱式缩放（横/纵）·null 输入·`IHDR`/`PLTE`/`MaxPixels`/损坏 zlib |
| `BmsParserTests.cs` | 27 | `BmsParser` BPM·`#BPM0xx`·0/极小·位置 0 BPM·变速·变拍（上限 1000）·原生 `03`/`05` WAV 键·3 位谱面 2 位 BPM·长条音符·`Span` |
| `GameBmsNormalizerTests.cs` | 43 | `GameBmsNormalizer`。用反汇编确认的游戏转换器规则模型 (`GameModel`) 重新读取并核对音符时间（含随机谱面） |
| `SxtgBmsConverterTests.cs` | 30 | `SxtgBmsConverter` 格式判别·通道映射（排除 17）·去空行·`#BPM0xx`/通道 `03` 3 位规范化·按时间 02/03·04/05 配对校验·`MaxResolution`/`Lcm` |
| `ModConfigParserTests.cs` | 42 | `ModConfigParser` 布尔/整数/浮点数警告·颜色规范化·单行应用·v7~v14 不区分大小写迁移·挑战别名重置·行末注释（`#`/`//`，保留颜色 `#`，重置时保留备注） |
| `X64DecoderTests.cs` | 36 | `X64Decoder` ICF 空/常量桩判定（`IsTrivialStub` 识别 12·拒绝 8）·`MovLoad64`·`0F 38`/`0F 3A`/`F3 0F 7E`·高字节 `AH..BH`·`blsr`/`mulx`·`REX.W`+`0x66`·`cdqe`/`cdq`/`leave`/`xchg`·`cmov`/`movzx`/`cmpxchg`·拒绝非法 VEX |
| `IcfCacheFileTests.cs` | 16 | `IcfCacheFile` 往返·RVA 排序·名称换行，拒绝不同指纹/空文件，CRLF·BOM，丢弃 7 种损坏行，检测新 Hook 目标 |
| `ShapeMaskTests.cs` | 16 | `ShapeMask` 非形状（0·未知值·小于 2px）返回 null，缓冲区大小·白色，中心不透明·边角透明，胶囊直线部分，左右·上下对称 |
| `NoteCoverMathTests.cs` | 13 | `NoteCoverMath` `Hidden` 边界/柔和度，`FadeIn`/`FadeOut`，长度 `0`/负数/`NaN` 无污染 |
| `BuildFingerprintTests.cs` | 14 | `BuildFingerprint` 指纹比对·`HasRequiredBinaryKeys`·往返·PE 时间戳·元数据头·`loaderVersion`·`VerifiedPlayTracker`（含 `PlayLoading`） |
| `NativeLambdaScanTests.cs` | 14 | `NativeLambdaScan` 寄存器追踪·`call`/`xor`/`lea`/立即数伪装/`disp32`·跨过前向分支 `ret` (`i > maxBranchTarget`)·单/双 `int3`·宽松模式 |
| `ScoreMathTests.cs` | 11 | `ScoreMath` `MaxScore` 范围适配（`< 1` 规范化），`double` 精度，上限不溢出，与游戏相同的向下取整，`NaN`/`Infinity` `0` 防护 |
| `AudioMathTests.cs` | 39 | `AudioMath` `Play` 起始比例 → ms（≤0·NaN·≥1·长度 0·接近 uint 上限），`Resume(time)` 跳转 ms（负数·超长·未知长度·拒绝非有限值） |
| `KeyLabelTests.cs` | 30 | `KeyLabel` 具名按键（长/短格式）·小键盘区分（排除 `Num Lock`）·空值·首个绑定·保留代理对截断 |
| `SourceHygieneTests.cs` | 11 | 代码/Hook 卫生规则：禁止无故空 `catch`，禁止 IL2CPP 禁用模式（+ 插值字符串词法分析器），`HarmonyDontPatchAll`，Hook 异常隔离（`MediaHooksAreGuarded`, `BoolPrefixesAreGuarded`），`HarmonyPatch` 特性 `try` 保护，`CultureInfo.Current*` 辅助限制 |
| `SourceHygieneDocsTests.cs` | 14 | 文档/版本/补丁规则：版本一致，`CODE_STRUCTURE.md` 行数·测试数量一致 (`tools/docs_sync.py`)，相对 Markdown 链接，AGENTS.md 构建 ↔ `UpdateGuard`，CI 并发，`DefaultTemplate`，`[CriticalPatch]`，`SteamClient.IsValid` `try` 保护 |
| `TextDecoderTests.cs` | 46 | `TextDecoder` UTF-8/UTF-16/UTF-32 BOM·无 BOM·GBK/Big5/CP949/Shift-JIS 判别·防止短 CP949 韩文误判为半角片假名·保留真实半角片假名·`ReadAllBytesShared` 共享读取·省略重复 ANSI·lossy 回退·缓存一致性 |
| `TrackInfoParserTests.cs` | 24 | `TrackInfoParser` 多语言键·`LevelKeys` 优先级·全角分隔符·注释/首值优先·缩写（`:`/`-` 例外）/正常引号保留·Fast-Path |
| `HwaStampTests.cs` | 8 | 扫描·变更检测指纹一致，原地/同大小修改·新文件夹/空根目录检测，子文件夹排序 |
| `PatchOwnersTests.cs` | 2 | 仅挑出其他所有者按名称排序·去重，忽略 null·空所有者，警告文本方法数上限 |
| `BootEnvironmentTests.cs` | 7 | 运行环境行不变区域性格式·未知值 `"?"`，运行时主版本警告条件 |
| `ParserFuzzTests.cs` | 3 | 用固定种子变异输入验证 12 种文件解析器（BMS·sxtg 转换·游戏规范化·info.txt·config·指纹·ICF 缓存·.acf·文本解码器）与 PNG 解码器不会抛未处理异常 |
| `HwaScanTests.cs` | 23 | 空/缺失文件夹，元数据·媒体优先级（排除 `demo.*`），曲目 ID 冲突编号，指纹复用·变更重解析，12 文件夹并行确定性 |
| `OfflineSaveStoreTests.cs` | 55 | `OfflineSaveStore` 名称展平·拒绝 `..`/`.`·禁用字符·设备名·末尾点·长名称哈希·阻止越出根目录·读写删往返·旧文件夹辅助读取·跳过相同内容写入·缓冲区边界比较·语言名称 |
| `AtomicFileTests.cs` | 15 | `AtomicFile` 创建父目录·不残留 `.tmp`·覆盖·无 BOM·末尾换行，`durable` 字节，短暂锁定目标重试，永久失败异常·清理临时文件，瞬态失败分类 |
| `SteamManifestTests.cs` | 25 | `SteamManifest` `buildid`（即使前面有 `TargetBuildID`·大小写·拒绝非数字），待更新（`TargetBuildID` 不匹配·0·`StateFlags` 6/1026/4），`steamapps` 路径末尾分隔符，读取被其他句柄以写入模式打开的文件·BOM·缺失文件 |
| `RuntimeParityTests.cs` | 3 | 验证测试运行时是否与 MelonLoader 同为全球化不变模式（区域性 `""`、无法创建具名区域性），不变模式下区域性辅助值默认结果（英语·无 CJK），可解码 CP949·932 |

## 代码规则

- **一个补丁类 = 一个 Hook。** 带 `[HarmonyPatch(typeof(目标), nameof(方法))]` 的 `public static class`，命名为 `{目标}_{方法}_Patch`。
- **核心补丁标注 `[CriticalPatch("缺失时的影响")]`。** 启动时若缺失，`[UpdateGuard]` 会立即警告 `문제 있음`（当前 23 个）。
- **可能出现重载的目标需连参数类型一起指定。** `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(int) })]`。若不带参数类型只写名称，当更新新增同名重载时会触发 `AmbiguousMatchException`（自 2026-11-20 起若只有唯一重载匹配补丁参数列表则会选中挂载，但多个匹配时仍跳过；存在 0 参数重载时也会通过 `SameNameMethods` 预查询阻断陷阱）。反之，若指定了参数类型的目标因更新增加参数或改变类型而消失，仅当同名方法只有一个且与补丁参数匹配时才选中挂载（2026-11-23，`[Harmony/Resolve]` 警告 + `업데이트 점검 결과` 要求实机确认而非“正常”）。补丁参数需与目标**同名·同类型**接收（启动时由 `PatchSignatureCheck` 核对，值类型不匹配则跳过）。
- **不能无故写空 `catch`。** 用异常过滤器收窄 (`when (ex is IOException)`)、在块内/行末加原因注释，或用 `Core.DebugLog` 记录。`SourceHygieneTests` 在 CI 中强制执行。工作线程（`ModLog.RunCaptured` 之外）不能直接打日志，需通过返回值告知失败并在主线程报告。
- **目标用 `typeof`。** 禁止 `AccessTools.TypeByName`（黄色警告）。
- **打补丁前检查 ICF。** 在 `script.json` 中统计地址重复数 ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md))。若刻意对共享地址打补丁，需标注 `[IcfShared(n, "安全原因")]`（没有则运行时检查会跳过）。
- **每帧代码中禁止使用 Unity 值类型辅助方法。** 仅使用 `Box`、`Overlay.Rgba`、`MathF`。
- **每帧·每音符代码中禁止对 Unity 对象使用 `== null`/`!= null`。** `UnityEngine.Object.op_Equality` 也是 IL2CPP 调用。若是本次游玩·本会话中由我们持有的对象，使用 `is null`/`is not null`（托管比较）；可能已被销毁的对象仅在边界（场景切换·每隔 N 帧）做 Unity 比较。
- **工作线程中不调用 Unity/IL2CPP，日志通过 `ModLog` 记录。** `ModLog.RunCaptured` 内的日志会在主线程 `Flush` 时输出。
