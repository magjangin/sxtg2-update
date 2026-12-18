[한국어](../../docs/01-user-guide/TROUBLESHOOTING.md) · [English](../../docs-en/01-user-guide/TROUBLESHOOTING.md) · [日本語](../../docs-ja/01-user-guide/TROUBLESHOOTING.md) · [简体中文](TROUBLESHOOTING.md)

> 本文档为韩语原版的翻译。

# 故障排查

首先查看以下两个日志：

| 日志 | 位置 | 内容 |
| --- | --- | --- |
| MelonLoader | `{游戏}\MelonLoader\Latest.log` | 模组消息 (`[SixtarGateMod]`)、补丁应用数量 |
| Unity | `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log` | 游戏内部异常 (NRE)、FMOD 错误、服务器通信 (`Player-prev.log` = 上次运行) |

启动时若看到 `[Harmony] 패치 N개 모두 적용 완료`，则说明模组已正常加载。

## 按症状排查

### 没有 CUSTOM 标签页
- 检查 `Latest.log` 中是否有 `[CustomCategory] 카테고리 목록에 'CUSTOM' 탭 추가 완료`。
- 如果出现补丁失败行 (`[Harmony] 패치 '...' 실패`)，说明游戏已更新、函数发生变化。请同时查看启动日志中的 `[UpdateGuard] 검증되지 않은 게임 빌드`。
- `[Harmony/ICFGuard] '…' 건너뜀: 네이티브 주소 0x…를 메서드 N개가 공유함` 表示游戏更新后该函数与其他函数被合并为同一段代码。模组为了避免在错误的位置执行而主动跳过，仅该功能会失效。
- 如果出现 `[Harmony] 필수 패치 빠짐: … — (后果)`，则该后果（离线启动卡死、曲目无法开始等）会实际发生，需要针对新构建修复模组。
- `[UpdateGuard] 매니페스트는 빌드 …인데 GameAssembly가 기록(…바이트, PE …)과 다름` 表示修改了 `.acf` 阻止更新或游戏文件已被替换（大小相同的构建 `26455233` vs `26945073` 也会通过 PE `TimeDateStamp` 区分）。
- `[UpdateGuard] 업데이트 점검 결과:` 这一行为汇总。若显示 `정상 (검증된 빌드 …)` 或 `정상 (이 PC에서 실기 플레이로 확인된 빌드: 日期 曲目)` 则正常。若提示未验证构建，请尝试完整游玩 1 首自制曲目直到结算界面。若过程中无游戏内部异常，模组会将该构建记录为在本机已验证 (`UserData\SixtarGateMod.BuildState.txt` 中的 `verifiedPlay=`)。删除该文件也安全（下次运行会重新记录）。升级 MelonLoader 后首次运行出现 `MelonLoader/Il2CppInterop 버전 A → B` 属正常现象，重新游玩 1 首自制曲目到结算界面即可重新写入验证记录。

### “好像更新了” — 区分是哪一部分变了
通过日志顶部的三行区分是游戏、运行时还是模组发生了变化：

| 要检查的行 | 发生变化的组件 |
| --- | --- |
| `[UpdateGuard] 게임 빌드 N (…)` | **游戏。** 若 N 不是 `26945073` 或提示“검증되지 않은 빌드”，则说明游戏已更新。`Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다` 表示尚待应用。 |
| `[Boot] 실행 환경: .NET …, MelonLoader …` (v2.11.54) | **运行时·加载器。** .NET 主版本必须为 6。最顶部仅像 `Using HostFXR Path: …\fxr\11.0.1\…` 那样主机版本号变化，只是安装了新版 .NET，运行时仍按 MelonLoader 配置 (`rollForward: LatestMinor`) 停留在 .NET 6。 |
| 同一行的 `모드 파일 SixtarGateMod.dll (日期, 大小)` 与横幅中的 `v…` | **模组。** 发布构建 (`tools/release.ps1`) 不会复制到游戏文件夹，因此 `Mods\` 中的 DLL 可能是旧版本。 |

### 与其他模组混用时
- 启动末尾若出现 `[Harmony/Owners] 다른 모드(…)도 이 모드가 패치한 게임 메서드 N개를 패치함 — 동작이 겹칠 수 있음: …`，说明 `Mods\` 中同时存在修改同一方法的其他模组 (v2.11.53)。例如 `SixtarGatePractice.dll` 也会 Hook `SoundModuleForFMOD.Play`。若自制音频或曲目结束时机异常，请先移除其他模组再确认。
- 不使用 Harmony（原生 Hook）修改的模组不会被此警告捕获。

### 列表中不显示曲目
- 检查文件夹内是否有 `.bms`/`.bme`/`.bml`。不含谱面的文件夹只会再向内查一层（`hwa\曲目\曲目\` 可以，`hwa\合集\曲目\谱面\` 不行，v2.11.44）。
- 如果是在启动游戏后才把曲目文件夹放入 `hwa\`，切换到其他标签页再重新进入 `CUSTOM` 标签页即可自动重新扫描（仍不显示则重启）。
- 检查日志 `[CustomTrackManager] 검색 완료: 커스텀 곡 N곡 발견` 中的数量。
- `[BmsParser] BMS 파일 해석 실패 '…': 파일이 너무 큽니다(…바이트, 텍스트 상한 33,554,432바이트)` 说明只是一个扩展名为 `.bms` 的大文件（误命名的音频·视频等）。谱面、`info.txt`、`config.txt` 上限均为 32MB (v2.11.57)。真实谱面不会超过数 MB。
- `자켓 파일 읽기 실패 '…': 파일이 너무 큽니다(…바이트, 이미지 상한 67,108,864바이트)` 或 `이미지 파일을 읽지 않음: …` 表示封面或音符皮肤图片超过 64MB (v2.12.20)。仅该图片会回退为默认图片并跳过。请用图片编辑器缩小尺寸（如 1024×1024 PNG/JPG）后重新保存。
- 若 `차트(.bms/.bme/.bml)가 없어 건너뛴 폴더 N개: …` 中包含该曲目文件夹名，说明缺少谱面文件或目录层级过深 (v2.11.46)。

### 曲名·曲师·难度显示异常（`test`、文件夹名、乱码）
- 标题为 `test`：未能从曲目信息文件读取标题，因而使用了 sxtg2 谱面的 `#TITLE test`。请检查键名和 `键: 值` 格式。
- 出现乱码请将文件重新保存为 UTF-8。在其他国家电脑上用“ANSI”保存的文件（例如在韩语电脑上的 GBK 文件）自动判别可能会误判。
- 难度显示为模板曲目的值时，请检查数字之间的分隔符（仅识别 `,` `，` `、` `/` `;` 空格）。写成 `-` 或 `0` 的位置会刻意沿用模板曲目的值。
- 同一项目出现多次时取第一次的值。详见 [CUSTOM_TRACKS.md](../02-systems/CUSTOM_TRACKS.md)。
- 若文件夹名在曲目 ID 上冲突（如 `A B` 与 `A_B`），后一个文件夹 ID 会加上 `_2`，并在 `Latest.log` 中留下警告。

### 游玩卡在加载界面
- 在 `Player.log` 中查找 `NullReferenceException` 和 `LoadBank`。这说明虽然是自制曲目，但未能跳过音色库查询。
- `Latest.log` 中必须存在 `[CustomChart] '…'의 FMOD 뱅크/SXGTBIN 조회를 건너뛰고 로컬 BMS(…자)로 Renewal_Play 진입`。
- 若在离线状态下刚进入游玩就卡死，请检查 `Player.log` 中的 `UnitySessionModule`/`get_IsConnect` NRE ([OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md))。

### 音符异常 / 完全没有音符
- 会自动判别是 sxtg2 格式还是游戏格式 ([BMS_CONVERSION.md](../02-systems/BMS_CONVERSION.md))。存在通道 16 或数值 02/03/04/05 且 19、5x 通道没有数值时视为 sxtg2。使用通道 16 的 sxtg2 谱面中误写入的 19·5x 行会被忽略 (v2.11.48)。
- 若漏掉一条长条音符，请在日志中查找 `짝 없는 롱노트 표시` (v2.11.49)，其中记录了仅写了起点 (`02`) 或终点 (`03`) 的小节与通道。
- 若**只出现一个**音符，说明游戏拒绝了该谱面并回退为 1 音符 (`[CustomChart] 게임 BMS 해석기가 차트를 거부함`)。自 v2.11.47 起会自动清理 BGM·BGA 行、变速/变拍 (通道 02)、带制表符的 `#BPM` 等，请尝试更新模组。
- 若出现 `[CustomTrackManager] '…' 확인 필요: 'x.bms'에서 노트를 찾지 못함`，说明谱面只使用了不受支持的通道 (v2.11.46)。
- 开启 `DebugLog=1` 后会输出转换的标记数量。

### 没有音乐 / 中途断音
- 检查音频文件名规则 ([INSTALL_AND_LAYOUT.md](INSTALL_AND_LAYOUT.md))。
- 若出现 `[CustomTrackManager] '…' 확인 필요: 음원 없음`，说明文件夹内没有可用音频（`.ogg`、`.mp3`、`.wav`）。`.flac`·`.m4a` 等格式需要转换 (v2.11.46)。
- `Latest.log` 中的 `[CustomAudio] createStream 실패 (...)` 表示 FMOD 无法打开该文件，请尝试转换为其他格式（推荐 `.ogg`）。

### 视频不显示
- 若 `Player.log` 中出现 `WindowsMediaFoundation received empty file`，说明是路径问题。
- H.264 MP4 最稳妥。若只有 `.webm`·`.avi`·`.mkv` 等文件，会留下 `확인 필요: 영상은 .mp4만 지원` 警告 (v2.11.46)。

### 曲目结束过早
- 曲目长度 = max(最后音符 + 3 秒, 音频长度)。如果音频未能打开，则会按音符基准结束。

### 右侧列表 MAX COMBO 显示 `---`
- 已知限制。自制曲目没有打包谱面，因此游戏无法计算。

### 判定条 / 按键显示不可见
- 检查 `EnableJudgmentBar`、`EnableKeyViewer`。
- 暂停菜单打开期间会自动隐藏，以免遮挡菜单 (`PauseWatch`)。
- 检查 `Latest.log` 中是否有 `[Overlay] 그리기 오류` 或 `[Overlay] 오버레이 캔버스 생성 실패`。绘制错误仅在第一次发生时输出。

### 控制台有黄色行
- `[Il2CppInterop] Class::Init signatures have been exhausted` 是 MelonLoader 自身的消息，可以忽略。
- 其他 `[WARNING]` 可能是模组问题，请保留日志。

### 游戏运行期间无法替换 DLL
- 正常现象。请关闭游戏后再替换 (`Device or resource busy`)。
