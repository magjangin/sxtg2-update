[한국어](../../docs/00-overview/GLOSSARY.md) · [English](../../docs-en/00-overview/GLOSSARY.md) · [日本語](../../docs-ja/00-overview/GLOSSARY.md) · [简体中文](GLOSSARY.md)

> 本文档为韩语原版的翻译。

# 术语表

| 术语 | 含义 |
| --- | --- |
| **IL2CPP** | Unity 将 C# 转换为 C++ 并原生编译的方式。游戏逻辑以机器码形式保存在 `GameAssembly.dll` 中 |
| **Interop 程序集** | MelonLoader 生成的 `Il2Cpp*` C# 封装 DLL。调用时实际会跳转到原生函数 (`MelonLoader\Il2CppAssemblies`) |
| **RVA** | `GameAssembly.dll` 内的函数地址（相对于映像基址）。记录在 `dump.cs` / `script.json` 中 |
| **ICF** | 相同代码折叠。内容相同的函数会共享同一个原生地址。对该地址打补丁会连带拦截其他函数 |
| **pe_slice** | 从 70MB 的 `GameAssembly.dll` 中仅切出所需函数生成小型 PE 的工具，可缩短 REA/Ghidra 分析时间 |
| **REA** | 逆向工程工具 MCP 服务器。使用 Ghidra 提取伪代码 |
| **Prefix / Postfix** | Harmony 补丁。插入在原函数前/后的代码。Prefix 返回 `false` 时跳过原函数 |
| **翻新游玩场景** | 当前游玩界面 `Renewal_Play` (`StartrailPatternPlayer`, `JudgeProcessor`)，与旧版 `ManagerPlayOld` 区分 |
| **Travel** | 普通选曲游玩模式（游戏内名称 TRAVEL MODE） |
| **Solar / Lunar** | 游玩风格。Solar = 7 轨道 (`EPlayStyle.STANDARD`)，Lunar = 5 轨道 (`EPlayStyle.LIGHT`) |
| **COMET / NOVA / SUPERNOVA / QUASAR / STARLIGHT** | 5 个难度等级。Starlight 仅部分曲目拥有 ([DIFFICULTIES.md](../04-game-reference/DIFFICULTIES.md)) |
| **BLUESTAR / WHITESTAR / YELLOWSTAR / REDSTAR** | 4 个判定等级 (`EJudge` 0~3)。REDSTAR 为 Miss |
| **Tick** | 将长条音符按固定间隔切分后的判定单位。长条主体也会按 tick 判定 |
| **SXGTBIN** | 游戏官方曲目的二进制谱面。自制曲目改用 BMS 文本 |
| **sxtg2 BMS** | sxtg2 模组使用的 BMS 格式。用通道 (16/11/12/13/14/15/18) 表示轨道，用数值 (01~05) 表示音符种类 |
| **hwa 文件夹** | `{游戏}\hwa\` 自制曲目文件夹。一个子文件夹 = 一首曲目 |
| **CUSTOM 标签页** | 模组在选曲分类栏中添加的标签页。仅包含自制曲目 |
| **ARKK** | 游戏内货币。通过签到奖励等获得 |
| **Shii** | 结算界面默认 3D 角色 (`ShiiDefault` 模型) |
| **BACKND** | 游戏使用的服务器 SDK。负责排行榜、签到等 |
