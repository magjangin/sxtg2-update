[한국어](../../docs/03-development/DEBUGGING_GUIDE.md) · [English](../../docs-en/03-development/DEBUGGING_GUIDE.md) · [日本語](../../docs-ja/03-development/DEBUGGING_GUIDE.md) · [简体中文](DEBUGGING_GUIDE.md)

> 本文档为韩语原版的翻译。

# 调试指南

## 两个日志

| 日志 | 查看内容 |
| --- | --- |
| `{游戏}\MelonLoader\Latest.log` | 模组日志 `[SixtarGateMod]`、补丁数量、托管代码异常 |
| `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log` | 游戏内部 NRE、FMOD、服务器通信 (`[BACKND]`)、`Debug.Log` |

游戏的 `Debug.Log` 字符串（例如 `receivable attendance reward!!!`）可以在 `script.json` 的 `ScriptString` 中搜到，因此可以通过一行日志反查到对应代码。

## 模组日志前缀

| 前缀 | 来源 |
| --- | --- |
| `[Boot]` | 启动阶段失败隔离、运行环境单行（.NET 运行时·MelonLoader·模组 DLL 时间，v2.11.54） |
| `[Harmony]` | 补丁应用结果（含 `[Harmony/Preflight]` 消失的成员、`[Harmony/Signature]` 参数签名不匹配、`[Harmony/Resolve]` 替代解析·重载、`[Harmony/ICFGuard]` 共享地址、`[Harmony/Owners]` 与其他模组重叠的补丁 (v2.11.53)） |
| `[PropertyCloner]` | 复制补丁目标时属性复制失败 (`DebugLog`) |
| `[UpdateGuard]` | Steam 构建验证、文件指纹比对、Unity 异常转发、实机验证记录 |
| `[LambdaTranslator]` | Lambda/协程翻译映射命中及机器码重新翻译 |
| `[ICFScan]` | 运行时 IL2CPP 地址共享数扫描 |
| `[Scene]` | 场景加载 |
| `[CustomCategory]`, `[CustomChart]` | CUSTOM 标签页、谱面注入 |
| `[CustomTrackManager]` | hwa 扫描 |
| `[BmsParser]`, `[TrackInfoParser]` | 谱面·`info.txt` 读取失败（文件锁定·过大等） |
| `[CustomAudio]` | FMOD 流（部分需开启 DebugLog） |
| `[MediaOverride]`, `[Jacket]`, `[MusicSelect]`, `[BGA]` | 封面·BGA（大部分需开启 DebugLog） |
| `[FinishProcessor]` | 曲目结束时机 |
| `[PlayAssist]` | 会话开始、拦截保存 |
| `[Pause]` | 暂停状态追踪，开启 `DebugLog=1` 时记录暂停调用·打开菜单·窗口焦点日志 |
| `[Overlay]`, `[KeyViewer]`, `[JudgmentBar]` | 覆盖层 |
| `[NoteEffects]`, `[CustomNoteSkin]`, `[RandomNoteSkin]` | 音符 |
| `[Marathon]`, `[CustomMarathon]` | 马拉松 |
| `[OfflineBypass]`, `[Unlock]` | 服务器拦截·本地存档、解锁 |
| `[Attendance]` | 跳过签到窗口 |
| `[Config]` | 配置文件（值错误·未知键警告） |

在 `config.txt` 中开启 `DebugLog=1` 后，选曲·封面·音频等高频事件也会打印日志。控制台输出也有开销，平时保持关闭。

## 常用排查手段

- **Hook 是否被调用：** 在 Prefix 第一行加上 `Core.DebugLog` 并开启 `DebugLog=1`。
- **是否被调用两次：** 同一时间戳出现两次相同日志行 → Harmony 重复应用 ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md) 第 5 条)。
- **是否在错误界面被调用：** ICF。查看 `UserData/SixtarGateMod.IcfCounts.txt`（运行时检查结果）或 `script.json` 检查地址重复。
- **值是否被后续覆盖：** 异步回调。使用回调 Postfix 或重新应用协程。
- **性能：** 在每帧 Hook 中排查 Unity 值类型辅助方法、`GetComponent`、`FindObjectOfType`、字符串插值、`File.Exists`。

## 在固定状态下测试游戏

- 进入模式选择时的签到弹窗：`SkipAttendancePopup`
- 服务器维护期间照常运行：离线防护
- 不污染记录：开启 AutoPlay/AllPerfect/MaxScore 会自动拦截保存
