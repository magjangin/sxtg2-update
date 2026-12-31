[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> 本文是韩文 README 的翻译。

# SixtarGateMod — Sixtar Gate: STARTRAIL 自制曲目 & 游玩辅助模组

这是一个用于 **Sixtar Gate: STARTRAIL**（Steam，Unity IL2CPP）的 [MelonLoader](https://github.com/LavaGang/MelonLoader) 模组。
它将 Mono 时期的模组 **sxtg2** 的功能移植到了当前的 IL2CPP 构建。你可以在游戏中直接游玩自己电脑上的 BMS 谱面、音频、视频和封面。

> 本模组是个人制作的非官方同人模组，与 Lyrebird Studio 无关。本仓库不包含游戏文件、转储或反编译的代码。

## 主要功能

**自制曲目**
- 选曲界面中会单独出现一个 **CUSTOM** 标签页。官方分类（ALL TRACKS 等）中不会混入自制曲目。
- 自动读取 `hwa\` 文件夹中的曲目。可以使用谱面、音频（包括试听）、背景视频（BGA）和封面。
- 将 sxtg2 格式的 BMS（轨道通道 16/11/12/13/14/15/18，包括使用 3 位 `#WAV001` 的谱面）自动转换为游戏格式。
- 对于含有 `#RANDOM`/`#IF`、`#SWITCH` 分支的 BMS，只读取第 1 个分支（`#SETRANDOM n`、`#SETSWITCH n` 时为第 n 个），因此每次都是同一份谱面。
- 曲目长度取最后一个音符与音频长度中较长的一方。即使音符结束，游玩也会持续到音乐结束。
- 加载、暂停和结算界面中也会显示自定义封面。
- **马拉松**：开始一首自制曲目后，其余自制曲目会以随机顺序接续播放。

**游玩辅助**（`SaveCustomKey\config.txt`）
- 自动演奏、全 Perfect、修改分数上限（MaxScore）、分数反转倒计时
- 实时判定条（横向/纵向，可选形状）和按键显示
- 音符速度混乱、下隐、渐入/渐出
- 自定义音符皮肤（PNG）、随机音符皮肤（为每个音符随机使用游戏内皮肤）

**记录保护**
- 游玩自制曲目，或开启自动演奏、全 Perfect、修改分数上限时，本地记录保存（包括冒险模式）会始终被拦截（`BlockSave`）。
- 分数不会发送到排行榜服务器。游戏不会因服务器维护弹窗而退出；在 Steam 离线环境下，Steam Cloud 存档也会在本地改存到 `UserData\SixtarGateMod.OfflineSave\`。

## 环境要求

| 项目 | 版本 |
| --- | --- |
| 游戏 | Sixtar Gate: STARTRAIL（Steam AppID `1802720`，已在 Build ID `26218612`、`26455233`、`26945073`、`27780741` 上确认） |
| 模组加载器 | MelonLoader **0.7.5** 或 0.7.3（.NET 6） |
| 构建时 | .NET SDK 8.0 或更高版本（模组本体以 `net6.0` 为目标，单元测试和工具为 `net8.0`） |

游戏更新后，函数地址和结构可能发生变化，导致模组无法运行。

## 安装

1. 在游戏文件夹中安装 MelonLoader 0.7.5，并运行一次游戏。此时会生成 `MelonLoader\Il2CppAssemblies`。
2. 将 `SixtarGateMod.dll` 放入 `{游戏文件夹}\Mods\`。自行构建的方法见下文。
3. 运行游戏后，会自动生成以下文件夹和文件。
   - `{游戏文件夹}\hwa\` — 自制曲目文件夹
   - `{游戏文件夹}\SaveCustomKey\config.txt` — 设置文件
   - `{游戏文件夹}\CustomNotes\` — 自定义音符皮肤文件夹

> 游戏运行期间 `Mods\SixtarGateMod.dll` 处于锁定状态，无法覆盖。请先关闭游戏再替换。

## 添加自制曲目

每首曲目在 `hwa\` 下创建一个文件夹。文件夹名即为曲目 ID。

```
{游戏文件夹}\hwa\
└── 하얀 그리움\
    ├── chart.bms         ← 谱面（.bms / .bme / .bml，文件夹中的第一个文件）
    ├── info.txt          ← 曲目信息（可选）
    ├── music.ogg         ← 游戏内音频（.ogg / .mp3 / .wav）
    ├── demo.ogg          ← 选曲试听（可选，没有则使用 music）
    ├── video.mp4         ← 背景视频（也可用 bg.mp4，可选）
    └── thumbnail.png     ← 封面（也可用 thumb / jacket 的 .png .jpg，可选）
```

如果文件名与规定名称不同，则使用文件夹中第一个同类型的文件。

`info.txt`（或 `trackinfo.txt`、`{谱面名}.txt`）示例：

```
곡 제목: 하얀 그리움
아티스트: 누군가
난이도: 3, 6, 9, 12
```

也可以使用 `title` / `artist` / `level` 等英文键。难度顺序为 COMET、NOVA、SUPERNOVA、QUASAR。

## 设置（`SaveCustomKey\config.txt`）

保存文件后，设置会**从下一首曲目开始**生效，无需重启游戏。开关值接受 `1/0`、`true/false`、`켜짐/꺼짐`（韩文的开/关）和 `on/off`。文件中每个项目都附有说明。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `AutoPlay` | 0 | 自动演奏 |
| `AllPerfect` | 0 | 将所有判定设为 BLUESTAR |
| `BlockSave` | 1 | 拦截本地记录保存（开启辅助功能时始终拦截） |
| `MaxScore` | 1000000 | 满分基准值 |
| `ScoreInvertCountdown` | 1 | 开启游戏的“分数反转”时，分数按获得的分值递减，最终归 0 |
| `EnableJudgmentBar` | 1 | 判定条（`JudgmentBarVertical`、`JudgmentBarShape`、`JudgmentBarSide` …） |
| `EnableKeyViewer` | 1 | 按键显示（`KeyViewerPressedColor` 等，`#RRGGBB` 或颜色名称） |
| `CustomNotes` / `RandomNoteSkin` | 1 / 0 | 自定义音符皮肤 / 随机音符皮肤 |
| `NoteSpeedChaos` | 0 | 每个音符使用不同的下落速度（`…Min`、`…Max`、`…PerLane`） |
| `Hidden`, `FadeIn`, `FadeOut` | 0 | 遮挡轨道。每次启动游戏时都会重置为 0 |
| `CustomMarathon` | 0 | 自制曲目马拉松（`CustomMarathonAutoNext` 秒后自动进入下一首） |
| `SkipAttendancePopup` | 1 | 不在模式选择界面自动弹出签到奖励窗口（奖励保持未领取状态） |
| `DebugLog` | 0 | 详细日志 |

音符抖动和上隐在游戏选项（“音符抖动设置”“Ceiling Down”）中已经存在，因此模组不做处理。

## 自定义音符皮肤（`CustomNotes\`）

| 文件 | 应用位置 |
| --- | --- |
| `Blue.png` | LL / L / R / RR 音符头部 |
| `Red.png` | LT / RT 音符头部 |
| `Gate.png` | GATE 音符头部（没有则使用 Blue） |
| `Hold.png`, `BlueHold.png`, `RedHold.png` | 长条主体 |
| `Tail.png`, `BlueTail.png`, `RedTail.png` | 长条尾部 |

## 自行构建

`mod\SixtarGateMod.csproj` 引用 `$(GameDir)` 下的 MelonLoader 和 Interop DLL（默认值为 `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`）。如果游戏路径不同，请设置环境变量 `SIXTAR_GAME_DIR`，或在 `mod\Directory.Build.props.user` 中覆盖 `<GameDir>`。

```powershell
dotnet build mod\SixtarGateMod.csproj
```

如果存在 `$(GameDir)\Mods` 文件夹，构建后会自动复制 `SixtarGateMod.dll`（要跳过此步骤，请使用 `-p:SkipDeploy=true`）。

纯模块单元测试（无需游戏 DLL）：

```powershell
dotnet test tests\SixtarGateMod.Tests\SixtarGateMod.Tests.csproj
```

日志保存在 `{游戏文件夹}\MelonLoader\Latest.log`。启动时如果看到 `[Harmony] 패치 N개 모두 적용 완료`（“N 个补丁已全部应用完成”），即表示运行正常。

## 项目结构

```
mod/
├── Core.cs                 入口点、CUSTOM 标签页、进入游玩、谱面注入、曲目结束、试听
├── Features/               游玩辅助、离线绕过、解锁、封面/BGA、判定条、按键显示、暂停检测、覆盖层、音符效果、皮肤、马拉松
├── Managers/               自制曲目扫描、音频（FMOD Core 流）、封面/视频、设置文件、更新耐受
├── Loaders/                BMS 长度/BPM 读取、sxtg2 → 游戏 BMS 转换、PNG 解码器、曲目信息
└── Models/
tests/SixtarGateMod.Tests/  纯模块 xUnit 单元测试（已接入 CI）
AGENTS.md                   技术交接文档（Hook 列表、设计理由、失败的尝试）
docs/                       按主题划分的文档（从 docs/README.md 开始）
tools/datadump/             用于查看游戏数据的 UnityPy 脚本
tools/version_diff/         游戏更新后的变更检查（check_update.ps1, icf_check.py, dis.py, xrefs.py）
tools/bodycheck/            无需游戏 DLL 的模组本体 net6 编译检查（已接入 CI）
tools/playtest/             实机自动检查：自动演奏测试曲并比对音符时间（`run.py`）
tools/sigcheck/             补丁参数 ↔ 新 Interop 签名 + IL 标记（`CheckTokens`）的离线比对
tools/lambdascan/           Lambda 机器码比对的离线测试
tools/release.ps1           版本确认、构建、测试、sigcheck、DLL 准备、发布 GitHub Release
```

有疑问时，请先查看[常见问题](docs-zh-CN/01-user-guide/FAQ.md)。更详细的文档位于 [docs-zh-CN/](docs-zh-CN/README.md)，按主题整理了全部设置键、各功能的工作原理、Hook 表、IL2CPP 陷阱，以及游戏本身的信息（模式选择、结算界面演出、皮肤、DLC）。技术交接的原始文档是 [AGENTS.md](AGENTS.md)（韩文）。

## 注意

- 本模组不修改游戏文件，只在运行时生效。删除 `Mods\SixtarGateMod.dll` 即可恢复原状。
- 使用辅助功能取得的分数已被拦截，不会被保存或发送到服务器。请不要修改此行为来将分数上传到排行榜。
- 自制曲目中的音频、视频和图片的版权归各自的权利人所有。请只使用你拥有权利的文件。
