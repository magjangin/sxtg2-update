[한국어](../../docs/01-user-guide/INSTALL_AND_LAYOUT.md) · [English](../../docs-en/01-user-guide/INSTALL_AND_LAYOUT.md) · [日本語](../../docs-ja/01-user-guide/INSTALL_AND_LAYOUT.md) · [简体中文](INSTALL_AND_LAYOUT.md)

> 本文档为韩语原版的翻译。

# 安装与文件夹布局

## 安装

1. 在游戏文件夹中安装 **MelonLoader 0.7.3** 并运行一次游戏，生成 `MelonLoader\Il2CppAssemblies`。
2. 将 `SixtarGateMod.dll` 放入 `{游戏}\Mods\`。
3. 启动游戏后会生成以下文件夹和文件：

```text
{游戏}\
├── Mods\SixtarGateMod.dll
├── hwa\                      自制曲目
├── SaveCustomKey\config.txt  设置 (CONFIG_REFERENCE.md)
└── CustomNotes\              自定义音符皮肤 PNG
```

游戏运行期间 DLL 处于锁定状态无法替换，请关闭游戏后再替换。
如需卸载，只需删除 `Mods\SixtarGateMod.dll` 即可，不会改动游戏文件。

## hwa 文件夹

一首曲目一个文件夹。曲目 ID 为 `CUSTOM_` + 文件夹名（大写，空格替换为 `_`）。

```text
hwa\
└── 하얀 그리움\
    ├── hwa2.bms          谱面（按 *.bms → *.bme → *.bml 顺序取第一个文件）
    ├── info.txt          曲目信息（可选）
    ├── music.ogg         游戏内音频
    ├── demo.ogg          选曲试听（可选）
    ├── video.mp4         BGA（可选）
    └── thumbnail.png     封面（可选）
```

### 文件选择规则

| 用途 | 优先查找的名称 | 不存在时 |
| --- | --- | --- |
| 谱面 | — | 文件夹内第一个 `*.bms`，其次 `*.bme`、`*.bml` |
| 音频 | `music.ogg` / `.mp3` / `.wav` | 第一个音频文件（按 `.ogg`、`.mp3`、`.wav` 顺序） |
| 试听 | `demo.ogg` / `.mp3` / `.wav` | 与音频相同的文件 |
| 视频 | `bg.mp4`、`video.mp4` | 第一个 `.mp4` |
| 封面 | `thumbnail`、`thumb`、`jacket` (`.png` `.jpg` `.jpeg`) | 第一个图片 |
| 曲目信息 | `{谱面名}.txt`、`trackinfo.txt`、`info.txt` | 第一个 `.txt` |

即使像 `hwa\曲目\曲目\` 这样解压时多出一层文件夹，或者按 `hwa\合集\曲目们\` 归类存放也可以识别 (v2.11.44)。不含谱面的文件夹会向内**再查一层**，曲目 ID 使用内层（包含谱面的）文件夹名称。已包含谱面的文件夹不会继续向内查找。

从 Mac 通过 USB 拷贝时产生的 `._` 开头文件会被忽略 (v2.11.43)。

在 `hwa\` 文件夹中添加或删除曲目文件夹后，从其他标签页重新进入 `CUSTOM` 标签页时会自动检测变更并重新扫描 (`RefreshIfChanged`)。自 2026-11-20 起还会检查曲目文件夹内文件的大小和修改时间，因此原地修改并保存 `info.txt` 也能生效（每秒最多检查一次）。即使替换封面图片（包括同名覆盖），重新扫描后选中该曲目也会显示新图片 (v2.3.4)。重扫仅会重新读取发生变化的曲目文件夹。

### info.txt

```text
곡 제목: 하얀 그리움
아티스트: 화영왕
난이도: 3, 6, 9, 12
```

- 键名只要包含 `곡 제목`/`제목`/`title`、`아티스트`/`작곡가`/`artist`、`난이도`/`difficulty`/`level` 之一即可。也支持中文（`曲名`、`标题`、`艺术家`、`作曲`、`难度`、`等级` 等）与日文（`タイトル`、`アーティスト`、`難易度`）键名。完整列表见 [CUSTOM_TRACKS.md](../02-systems/CUSTOM_TRACKS.md)。
- 键和值之间使用半角 `:` 或全角 `：` 均可。
- 难度顺序为 COMET、NOVA、SUPERNOVA、QUASAR。用逗号 (`,` `，` `、`)、`/` 或空格分隔，也支持全角数字。附带文字如 `9+`、`Lv.9` 也可识别。空缺的难度写 `-` 或 `0` 即可保留位置（例如 `-, -, 9, 12`）。
- 同一项目出现两次时取第一次的值。`부제`/`副标题`/`subtitle`、`谱面作者`/`chart artist`、`作词`/`작사` 等键会被忽略。
- **建议使用 UTF-8 保存。** 如果不是 UTF-8，会从当前电脑的“ANSI”（韩语 Windows 为 CP949）开始依次尝试解码，因此在当前电脑记事本中用 ANSI 保存的文件可以读取，但在其他语言地区电脑上生成的文件可能会乱码。
- 若没有曲目信息文件或没有标题，则使用 BMS `#TITLE`，若仍为空则使用文件夹名。
- 以 `#`、`//` 开头的行会被忽略。

### 如果 hwa 文件夹中一首曲目也没有

CUSTOM 标签页中会出现一首测试曲目“Starting Point (Custom 1-Note)”，为单音符测试谱面。

## CustomNotes 文件夹

请查看 [NOTE_EFFECTS_AND_SKINS.md](../02-systems/NOTE_EFFECTS_AND_SKINS.md) 中的表格。
