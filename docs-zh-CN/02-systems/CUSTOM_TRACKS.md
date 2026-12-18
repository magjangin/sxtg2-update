[한국어](../../docs/02-systems/CUSTOM_TRACKS.md) · [English](../../docs-en/02-systems/CUSTOM_TRACKS.md) · [日本語](../../docs-ja/02-systems/CUSTOM_TRACKS.md) · [简体中文](CUSTOM_TRACKS.md)

> 本文档为韩语原版的翻译。

# 自制曲目与 CUSTOM 标签页

代码：`Core.cs`、`Managers/CustomTrackManager.cs`、`Features/CustomMusicSelect.cs`

## 为什么单独设一个标签页

最初曾把自制曲目混入 `AllTrackSelector.GetList`，结果与官方曲目混在 ALL TRACKS 中很难查找。
因此在分类栏中单独增加了一个 **CUSTOM** 标签页，仅在选中该标签页时返回自制曲目列表。官方分类保持原样。

## 添加标签页

| Hook | 类型 | 作用 |
| --- | --- | --- |
| `CategorySelectController.LoadData` (RVA `0x605740`) | Postfix | 向静态列表 `Categories` 追加 `"CUSTOM"` |
| `RhythmGameUtils.GetSelectableCategoty` (RVA `0x6B72C0`) | Postfix | 在返回数组末尾追加 `"CUSTOM"` |

标签页名称的显示由游戏的 `CategorySelectViewer.GetCategoryDisplayName` 自动转为大写展示。

## 构建列表

`TrackSelectController.GetTracks(string category)` (RVA `0x617CF0`) Prefix：

```text
category == "CUSTOM" ?
  ├─ 否 → 执行原版 (return true)
  └─ 是 → 若无缓存：
            1. 从 GetAllTracks() 按 "Starting Point" (TrackData) → 第一个 TrackData → 第一首曲目 的顺序选择模板（回退时警告）
            2. CustomTrackManager.CreateCustomTrackList(template)
                 按专辑创建 new TrackLoader.TrackData { TrackID, DisplayName, Composer, Category="CUSTOM",
                   DisplayBPM, solarLevels/lunarLevels (= info.txt 难度), BGAOffset·VisibilityID·UnlockID·
                   UpdateData·ArtistInfos 从模板复制 }
            3. MediaOverrideManager.PreloadAll（后台解码封面）
          → 将缓存设为 __result，return false
```

- 使用模板的原因：`TrackData` 中有许多界面期望存在的字段，若直接创建空对象，部分界面会报 NRE。
- 难度数组长度沿用模板（通常为 4）。若 info.txt 的难度不足则使用模板值，仍缺失则填 `"10"`。
- 由于会复用同一列表，切换标签页没有额外开销。进入 `CUSTOM` 标签页时通过 `RefreshIfChanged()` 比对由 `hwa\` 根目录及直接曲目文件夹的文件列表、大小、修改时间（枚举结果属性，不逐个 stat）折叠计算出的指纹，仅在发生变化时重新扫描（每秒最多检查一次）。2026-11-20 之前只检查文件夹修改时间，导致原地保存 `info.txt` 无法生效。
- **增量重扫 (v2.3.4)：** 按文件夹指纹（文件名·大小·修改时间）与上次扫描相同的曲目不再重读 `info.txt` 与 BMS，直接复用专辑对象。自 v2.3.5 起，整体指纹也在同一次目录遍历中一并算出（此前启动需遍历 2 次、重扫需遍历 3 次）。
- **检测 `hwa\` 文件夹删除 (v2.10.2)：** 游戏运行期间删除或移动 `hwa\` 文件夹时，指纹变为 `0`（与空扫描结果相同），下次进入 CUSTOM 标签页时列表会被清空。此前将指纹计算异常视为“未变化”，导致已删除的曲目仍留在列表中。
- **诊断日志 (v2.11.46)：** 对每首新读取的曲目，将无音符、无音频、不支持的格式 (`HwaScan.FindProblem`) 记为一行 `확인 필요:` 警告，并将因缺少谱面而跳过的文件夹列成名称列表。未发生变化而复用的曲目不再重复提示。
- **内层文件夹 (v2.11.44)：** 若直接子文件夹中没有谱面，会向内再查一层 (`HwaStamp.InnerSongDirs`)。扫描与变更检测指纹使用同一函数，因此修改内层曲目也会触发重扫。会跳过 `__MACOSX`。
- **被锁定的文件 (v2.11.42)：** 若扫描瞬间编辑器或杀毒软件独占打开了谱面或曲目信息，会每隔 20·40ms 重试两次；仍失败则显示上次读到的值（首次则显示默认值）。此类曲目不会写入复用缓存，下次进入 CUSTOM 标签页时会重新读取（最多连续 5 次）。
- **替换封面 (v2.3.4)：** 封面缓存键 = 曲目 ID + 封面文件大小与修改时间 (`JacketStamp`)。即使使用同名图片替换，重新进入（重扫）CUSTOM 标签页后也会重新读取。

## 结算 → 返回列表时的光标位置

问题：`SelectTrack` (RVA `0x619510`) 将曲目 ID 写入 `"LastSelectedTrack"` 标志，而 `LoadData` (RVA `0x618500`) 会去**官方曲目列表 (AllTracks)** 中查找该 ID。由于找不到自制 ID，光标会回到列表第一首曲目。

解决 (`CustomMusicSelect.cs`)：
- `SelectTrack` Postfix / `GotoPlayScene` Prefix：记住最后一个自制曲目 ID（选中官方曲目时清除）
- `LoadData` Postfix：在 CUSTOM 列表中找到同 ID 的 `ITrack` 并填入 `SelectedTrack`

重启游戏后记忆清空，照常从第一首曲目开始。

## 多语言曲目信息与元数据

由 `Loaders/TrackInfoParser.cs`（曲目信息文本）、`Loaders/BmsParser.cs`（BMS 头部）、`Loaders/TextDecoder.cs`（编码）读取标题、曲师与难度。2026-11-09 审计中发现的问题已于当日修复 ([AUDIT_2026-11-09.md](../03-development/AUDIT_2026-11-09.md) 第 1 章，49 项离线测试全部通过)。

**曲名/曲师优先级：** 从曲目信息文本读取的值 → BMS `#TITLE`/`#ARTIST` → 文件夹名（曲师回退为 `Custom Artist`）。仅当**无法从文本中读出值时**才使用 BMS 值，因为大多数 sxtg2 谱面都带有模板值 `#TITLE test` (2026-11-08 PR #14)。

**曲目信息文本** (`{谱面名}.txt` → `trackinfo.txt` → `info.txt` → 第一个 `.txt`)：
- 每行 `键: 值`。分隔符取半角 `:` 和全角 `：` 中先出现的那一个（值内部包含的冒号保持不变）。
- 键先转为小写再比对。同一项目出现多次时取**第一次的值**。
  - 曲名：`곡 제목`, `곡제목`, `title`, `曲名`, `歌名`, `标题`, `標題`, `タイトル`（子串匹配），`제목`, `曲目`（精确匹配）
  - 曲师：`아티스트`, `artist`, `composer`, `艺术家`, `藝術家`, `曲师`, `曲師`, `작곡`, `作曲`, `作者`, `アーティスト`（子串匹配）
  - 难度：`난이도`, `difficulty`, `level`, `难度`, `難度`, `等级`, `等級`, `難易度`, `レベル`（子串匹配）
- 忽略的键：副标题·谱师（包含 `sub`, `副`, `부제`, `谱`, `譜`, `chart`, `채보`）、作词·编曲·视频/画师署名（包含 `作词`, `作詞`, `작사`, `lyric`, `编曲`, `編曲`, `편곡`, `arrange`, `bga`, `illust`, `イラスト`, `jacket` — 但若同时包含 `作曲`/`composer`/`작곡`（如 `作词/作曲`）则仍读取为曲师）。`BGA作者` 因命中 `作者` 而被误抓为曲师的问题已于 v2.3.5 解决。
- 难度分隔符：`,` `，` `、` `/` `／` `;` `；` 空格·制表符·全角空格。也可识别全角数字 `１０`。数字旁附加的文字会被忽略 (`9+`, `Lv.9`, `Comet 3 / Nova 6`)。无法读取的位置 (`-`, `0`, 负数, `없음`) 会**保留槽位**并采用模板曲目的值 (v2.11.41)。v2.3.5~v2.11.40 曾直接丢弃此类值，导致 `3, 6, 9+, 12` 中的 QUASAR 12 被挤到 SUPERNOVA 槽位。

**编码 (`TextDecoder`)：** 若有 BOM (UTF-32/UTF-8/UTF-16) 则按 BOM 解码，否则严格按 UTF-8。非 UTF-8 时依次尝试各候选编码，使用首个无错误解码成功的编码。
- “系统 ANSI”指与记事本 ANSI 相同的 Windows 系统区域设置（控制面板“非 Unicode 程序的语言”，`GetACP`）。直到 v2.7.2 为止一直使用了 .NET 显示语言的代码页，因此在显示语言为英文、系统区域设置为韩文的电脑上，CP949 文件会先被当成 GBK 解码从而乱码成汉字（v2.7.3 修复）。若系统区域设置不是 CJK 则取显示语言值，若仍不是则从候选中剔除。
- 曲目信息：系统 ANSI（韩文 Windows = CP949、中文 = GBK；仅限 CJK 双字节代码页）→ GBK(936) → Big5(950) → Shift-JIS(932) → CP949。
- BMS：Shift-JIS(932，BMS 惯例) → 系统 ANSI → CP949 → GBK。若 `#TITLE`/`#ARTIST` 中仍残留乱码字符 (U+FFFD)，则丢弃该值改用文件夹名。
- 半角片假名延后机制 (v2.6.3)：若某个候选解码结果中只有半角片假名 (`ｱ`~`ﾟ`) 而没有任何全角假名或汉字，可能是将 CP949 韩文（例如 `봄날` → `ｺｽｳｯ`）误按 Shift-JIS 解码所致，因此先延后。若后续候选中出现韩文占比 ≥ ⅔ 的结果则选用后者，否则使用延后保存的结果。自 v2.11.40 起，即使 Shift-JIS 结果中混有汉字，只要原始字节中完全没有 `0x81~0x9F` 也会同样延后（解决诸如 `사랑했지만` → `ｻ邯鉎ﾟﾁｸ` 因混入生僻汉字而漏判的情况；用 28 首韩文曲名重测，乱码从 5 个降至 0 个）。
- 局限：CJK 双字节编码之间字节范围重叠，仅靠“无错误解码”无法区分。在韩文电脑上 GBK 文件会被按 CP949 解成毫无意义的韩文。他人发来的文件请保存为 UTF-8。
- 由于游戏本身仅支持韩文、日文和英文，简体中文特有字符可能会显示为 □（未实机验证）。

**`NormalizeMetadataText`（应用于曲名、曲师、文件夹名）：**
- 全角空格 `　` → 半角空格，连续空格合并为一个，去除首尾空格。不改变韩文、汉字、假名。
- 去除缩写词中间的空格：`you'  re` → `you're`，`don ' t` → `don't`，`it ' s` → `it's`，`I ’ m` → `I'm`，`rock '  n '  roll`/`Rock ‘n’ Roll` → `rock 'n' roll`，`3 o ' clock` → `3 o'clock`，`D ' Arc` → `D'Arc`。
- 引号字符 `'` `’` `‘` `` ` `` `＇` `′` 仅在命中上述模式时才会规范化为 `'`（模式之外的引号保持原样）。
- 不做改动的示例（防误判，实测）：`Guns N' Roses`（引号前无空格则不视为前缀）、`Mister 'T'`、`the 'S' Club`、`M 'Hello'`（引号括起的词）、`Livin' On A Prayer`、`L'Arc~en~Ciel`。

## 判别自制曲目

在 `SixtarGlobal.GotoPlayScene` Prefix 中满足以下任一条件即为自制曲目：
- `track.Category` 为 `"CUSTOM"`（不区分大小写，v2.3.3~）
- `track.TrackID` 以 `CUSTOM_` 开头（不区分大小写）。判别统一由 `HwaScan.IsCustomTrackId` 完成，曲目 ID 生成 (`HwaScan.TrackIdFor`)、选曲光标恢复 (`CustomMusicSelect`)、音频名称解析 (`AudioMath.TryParseAudioName`) 共用同一前缀常量 `HwaScan.TrackIdPrefix` (v2.10.5)。
- 空 hwa 文件夹测试曲目 (`Starting Point (Custom 1-Note)`) 的 ID 为 `CUSTOM_1NOTE_DEFAULT`，因此也会按上述前缀规则识别（不看显示名称）。

判别通过后设置 `Core.IsCustomTrackActive = true`，`CustomTrackManager.CurrentSelectedAlbum` = 该专辑。
由于 `GotoPlayScene` Prefix 会在 `CustomMarathon.OnPlayStarting` 之前紧接着调用 `ModConfig.ReloadIfChanged()`，`config.txt` 中 `CustomMarathon` 的更改会从下一首曲目起立即生效。
`GotoMusicSelect` Postfix 中会同时解除这两项（马拉松模式下进入下一首时保持）。
