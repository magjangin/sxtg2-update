[한국어](../../docs/02-systems/OFFLINE_AND_UNLOCK.md) · [English](../../docs-en/02-systems/OFFLINE_AND_UNLOCK.md) · [日本語](../../docs-ja/02-systems/OFFLINE_AND_UNLOCK.md) · [简体中文](OFFLINE_AND_UNLOCK.md)

> 本文档为韩语原版的翻译。

# 离线·服务器关闭绕过、全曲解锁、签到窗口

代码：`Features/OfflineBypass.cs`、`Features/Unlock.cs`、`Features/AttendancePopup.cs`

## 1. 完全离线 / 服务器关闭绕过 (`Features/OfflineBypass.cs`)

构建 `26218612`/`26455233`/`26945073` 同时包含两套网络层：
1. **翻新版 + BACKND 管线 (`SixtarGate.Web.BackEnd*`, `SixtarGate`)** — 在当前构建中实际驱动启动、数据表、模式选择与结算界面的核心路径。
2. **旧版自建 HTTP 管线 (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`)** — 已在 `sxtg2 saver test` 中验证的旧版离线绕过路径。

此前仅拦截了维护弹窗与 4 个上传分数接口，因此在 **BACKND 服务器或游戏服务器完全关闭或处于离线状态**时，启动协程 (`DefaultBootLoader` → `SixtarGlobal.Initialize`) 会在 `WaitUntil(() => Web.HasInitialized)` 无限等待，或通过 `BackEndWebRequest.Exit()` 退出客户端。
`Features/OfflineBypass.cs` 通过 45 个翻新版 Hook（含 `UnitySession`/`BackEndChatServer.Connect*` 6 个）+ 7 个 Steam/FSForSteam Hook（Steam Cloud 本地重定向·DLC·语言）+ 24 个旧版（移植自 `sxtg2 saver test`）Hook（共 76 个，全部按 `il2cpp_dump/script.json` 验证为 `ICF=1` 唯一地址），即使服务器和 Steam 在线服务完全关闭，也能让启动 → 标题 → 模式选择 → 选曲 → 游玩 → 结算界面（含 Arkk 奖励计算）全流程正常运行。（v2.6.0 新增的 10 个 Hook 及 `Unlock` 3 个 Hook 已完成离线验证，**未实机验证**。）

### 1-1. 翻新版启动 & 数据表·道具初始化链

```text
DefaultBootLoader.Start (Renewal_Boot)
  └─ SixtarGlobal.Initialize (WaitUntil HasInitialized)
       ├─ ClientDataProvider.InitializeModule (RVA 0x79B930)
       │    └─ 未启动 Steam 抛出异常时，Finalizer 回退调用 InitializeUnityEditor (RVA 0x79BDB0)
       ├─ BackEndWebRequest.InitializeModule (RVA 0x580210)
       │    └─ 在 Prefix 中延迟创建 Request/UserData/Shop/Ranking 子服务，
       │       注入本地 Users 对象，设置 _init = true、HasInitialized = true、
       │       LicenseRecoveryState = Ready 后跳过协程（BACKND 登录/维护/谱面/Exit）
       ├─ TableLoader.InitializeModule (RVA 0x7E3690)
       │    ├─ 先通过 LoadCachedTable() 加载本地缓存
       │    └─ BackEndRequestService.GetTableVersions (RVA 0x57D1D0) Prefix 返回空列表
       │         → 跳过远程下载 → TableLoader.HasInitialized = true 完成
       │         → 之后调用 LoadTable(name) 时若缓存中没有，则回退使用内置序列化资源 (SXGT_TextAsset)
       ├─ TrackLoader & ItemProvideModule
       │    └─ BackEndUserDataService.GetUnlockData (RVA 0x57F450) Prefix 触发空列表回调
       │         → loadedUnlockItems = true，ItemProvideModule.HasInitialized = true 完成
       └─ AchievementModule.InitializeModule (RVA 0x7995A0)
            └─ 即使未启动 Steam，Finalizer 也会吞掉异常并确保 HasInitialized = true
```

### 1-2. 翻新版 `SixtarGate.Web` / 模式选择 / 结算界面 Hook 摘要（45 个，全部 `ICF=1`）

| 分类 | 目标方法 | RVA | 行为摘要 |
| --- | --- | --- | --- |
| 启动·维护 | `BackEndWebRequest.InitializeModule` | `0x580210` | 创建子服务后立即完成 `HasInitialized = true`、`LicenseRecoveryState = Ready` |
| 启动·维护 | `BackEndWebRequest.Exit` | `0x580050` | 阻止因 BACKND 错误导致的强制退出 |
| 启动·维护 | `BackEndWebRequest.ShowMaintenance` / `CheckMaintenanceStatus` | `0x581400` / `0x57FF10` | 阻止维护状态检查与弹窗 |
| 启动·维护 | `BackEndMaintenance.Enter` / `Observe` | `0x55EFA0` / `0x55F1D0` | 阻止进入维护并让 `Observe` 返回 `false` |
| 用户 DB | `BackEndWebRequest.LoadUserData` / `UpdateUserData` (2 种) / `SaveUserProfile` | `0x5808A0` / `0x581A50` / `0x581910` / `0x5811E0` | 使用本地 `Users` 实例立即回调成功 |
| 数据表·登录 | `BackEndRequestService.GetTableVersions` | `0x57D1D0` | 返回空版本列表 → 使用本地缓存 / 内置 `SXGT_TextAsset` 表 |
| 数据表·登录 | `BackEndRequestService.FetchServer` / `GetAttendanceEventTable` / `Login` | `0x57CEC0` / `0x57CF80` / `0x57D6C0` | 不查询服务器直接本地回调完成 |
| 用户数据 | `BackEndUserDataService.GetUnlockData` | `0x57F450` | 空解锁列表回调 → 解除 `TrackLoader`·`ItemProvideModule` 等待 |
| 用户数据 | `BackEndUserDataService.GetUserArkk` / `RefreshUserData` / `RequestItemUnlock` / `GetAttendanceReward` / `RequestStartLicenseTest` | `0x57F550` / `0x57F8D0` / `0x57F950` / `0x57F3D0` / `0x57FAB0` | 离线 Arkk (`999999`) 及立即成功回调 |
| 结算奖励 | `BackEndUserDataService.RequestTravelModeArkkRewards` | `0x57FAD0` | 通过内置 `TravelArkkRewardProvider(resultArgs).GetRewards()` 计算本地 Arkk 奖励并传递回调（保证 `ArkkRewardModule.FinishInitialize()` 完成） |
| 商店 | `BackEndShopService.RequestItemPurchase` | `0x57EDB0` | `success(true)` 回调 |
| 排行·执照 | `BackEndRankingService.GetHighScoreList` / `GetRankingList` / `TravelRankingReadRequest.Start` | `0x561390` / `0x561590` / `0x577840` | 立即返回空排行结果 (`TravelRankingQueryStatus.Success`) |
| 排行·执照 | `BackEndRankingService.PostHighScoreData` / `SubmitTravelHighScore` / `TravelHighScoreRequest.Start` | `0x5623E0` / `0x562730` / `0x585C50` | 阻止分数上传至服务器并触发本地第 1 名 (`Confirmed`) 回调 |
| 排行·执照 | `BackEndRankingService.GetUserLicenseLevel` / `PostClearLicense` | `0x561660` / `0x561C00` | 本地 `LicenseLevel` 对象与时间戳回调（保证 `LicenseDataState.Ready`） |
| 模式选择·弹窗 | `UpdateCheckController.Initialize` / `UpdateCheckPopup.OpenPopup` | `0x53F1A0` / `0x49A830` | 进入模式选择时不弹出服务器版本检查弹窗并设置 `VersionCheckPass = true` |
| 模式选择·弹窗 | `ServerMaintenanceNotice.Show` | `0x491C10` | 拦截维护公告弹窗（→ 退出） |
| 多人会话 | `UnitySessionLegacyConnector.Connect` / `ReqeustSessionPlayingCount` | `0x579BA0` / `0x57A510` | 跳过旧版多人会话服务器连接 (`false`, `0` 人) |
| 多人会话 | `BackEndChatServer.Initialize` / `Connect` / `ConnectLobby` / `ConnectPlay` / `UnitySessionModule.get_IsConnect` / `UnitySessionProcessor.InitailizeViewItem` | `0x55C9D0` / `0x55C640` / `0x55C0F0` / `0x55C370` / `0x601820` / `0x622780` | 离线时跳过聊天服务器初始化/连接尝试（3 个 `Connect*` 为 v2.6.0 新增，未实机验证）并返回会话未连接 (`false`)，确保进入游玩与结算 |
| Steam Cloud·DLC·语言 | `FSForSteam.InitializeSteamWorks` / `SteamApps.IsDlcInstalled` / `SteamUtils.get_SteamUILanguage` / `SteamRemoteStorage.(FileExists\|FileRead\|FileWrite\|FileDelete)` | `0x598A90` / `0x9556C0` / `0x95E920` / `0x95B4B0`·`0x95B570`·`0x95B830`·`0x95B3F0` | 未运行 Steam·离线保存：将 Steam Cloud 文件重定向到 `UserData\SixtarGateMod.OfflineSave\` 下的本地文件（自 v2.6.2 起实际使用此位置，路径·命名规则见下 1-2a），DLC 拥有 `true`，UI 语言按系统 UI 语言返回 `"koreana"`/`"japanese"`/`"english"` (v2.6.0，**未实机验证**) |
| Steam 回退 | `ClientDataProvider.InitializeModule` / `AchievementModule.InitializeModule`·`ContainsAchievement`·`UnlockReqeustAchievement` | `0x79B930` / `0x7995A0` / `0x798930` / `0x799870` | 通过 Finalizer 在未运行 Steam 时回退到 `InitializeUnityEditor()` 并忽略异常 |

> **注意（ICF 陷阱）：** `NeedClientUpdatePopup.OpenPopup` 与 `ServerDisconnectedPopup.OpenPopup` 都已折叠到空虚方法地址 `0x450BA0` (`ICF=5192`)，因此绝对不能打补丁。而是在上层调用者 `UpdateCheckController.Initialize` (`0x53F1A0`) 与 `UpdateCheckPopup.OpenPopup` (`0x49A830`) 处拦截。

### 1-2a. 未运行 Steam 时的本地存档规则 (`Managers/OfflineSaveStore.cs`, v2.6.2, 语言 v2.7.7)

- **何时触发：** 仅当 `SteamClient.IsValid == false`（未启动 Steam 运行）时。若 Steam 正在运行则原样使用官方 (Steam Cloud)。首次切到本地时，`Latest.log` 会记录一行 `[OfflineBypass] Steam 미실행: Steam Cloud 저장을 로컬 '…'로 돌림`。
- **位置：** `{游戏}\UserData\SixtarGateMod.OfflineSave\`。v2.6.0 曾误写到 `{游戏}\OfflineSave\`，因此该文件夹**仅在读取、存在性检查、删除时**作为辅助回退查看（新位置优先，写入仅写入新位置 — 非破坏性）。
- **与 Steam Cloud 分开保存：** 无 Steam 时游玩的记录（`PlayRecordModule`·选项·标志·数据表·Travel 排行）仅保存在本地文件夹中；下次开着 Steam 运行时则使用 Steam Cloud 侧数据，两者不会合并。
- **按日期备份 (v2.11.59)：** 在每次内容发生变化的写入之前，将每个文件**当天首次修改前的状态**保存到 `{游戏}\UserData\SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\`（同一天从第二次修改起跳过，内容相同时也不备份）。自 v2.11.60 起在**删除前**也按同样规则备份（若新位置没有则备旧位置文件） — 即使因“删除再重写”被初始化，删除前的内容也会保留。日期文件夹只保留最新 7 个，其他名称的文件夹和文件一概不动。原子替换只能防止写入中断导致损坏，但若游戏正常写入了错误数据，离线时没有 Steam Cloud 可回退，因此加入了此机制。**恢复方法：** 关闭游戏后，将所需日期文件夹中的文件复制到 `SixtarGateMod.OfflineSave\`。备份失败（磁盘·权限）不会阻止存档写入。
- **命名规则：** 子路径 (`/`·`\`) 展平为 `_`，包含 `.`/`..` 段则拒绝（不会跳出存档目录）。Windows 禁用字符转为 `_`，末尾的点和空格转为 `_`（防止 Windows 删掉后 `a.` 与 `a` 变成同一个文件），`CON`·`NUL.txt` 等设备名前加 `_`，超过 180 个字符则取前段 + FNV-1a 哈希。写入使用 `AtomicFile`（临时文件 → 刷盘 → 替换，共享冲突时最多重试 4 次，v2.6.8），读取使用共享模式 (`FileShare.ReadWrite | Delete`)。若新位置**已有相同内容则跳过写入** (v2.8.2)：游戏 `FlagModule.Set` 不检查值是否相等就按标志逐个调用 `FileWrite`，导致无 Steam 时每次确认曲目、确认提示等重复保存都在主线程触发临时文件写入、刷盘和替换。若仅旧位置有相同内容，则会迁移写入到新位置。
- **删除 (v2.10.6)：** 同时删除两个位置。若遇到共享冲突或锁定，按与写入相同的间隔 (25·50·75ms) 重试 (`AtomicFile.DeleteWithRetry`)；即使某一个位置最终失败，也会**先把另一个位置删完**再报告失败。此前若删除新位置抛异常就不会动旧位置，导致删掉的存档可能通过旧位置辅助读取而复活。
- **语言：** 游戏（`DefaultBootLoader.GetSystemLanguage`·`SetFirstUserOption`、`ManagerBoot.Start`）仅把 Steam UI 语言与 `"koreana"`·`"japanese"` 比较，其余一律按英文处理（构建 `26945073` 机器码确认）。因此 OS UI 语言为韩文时返回 `"koreana"`、日文返回 `"japanese"`、其余返回 `"english"`（v2.6.0 总是返回 `"english"`，导致韩文电脑首次启动语言为英文）。OS UI 语言通过 Windows `GetUserDefaultUILanguage`（LANGID 主语言 `0x12` 韩文·`0x11` 日文）读取。由于 MelonLoader 的 .NET 运行时设置了 `System.Globalization.Invariant=true` (`MelonLoader\net6\MelonLoader.runtimeconfig.json`)，`CultureInfo.CurrentUICulture` 始终为固定区域性（名称 `""`），因此只看区域性的 v2.6.2~v2.7.6 实际上仍然总是返回 `"english"` (v2.7.7 修复)。仅在无法读取 LANGID 时才查看区域性名称。
- **未 Hook 的部分：** 游戏直接调用的 `SteamRemoteStorage` 成员只有上述 4 个以及 `FSForSteam` 的 `Files`·`QuotaBytes`·`QuotaRemainingBytes` (`DeleteAllCloudFiles`·存储配额查询)。没有 Steam 时这三者在原版中会以异常结束且不会删除任何内容，因此保持原样。

### 1-3. 旧版 `sxtg2 saver test` 移植 Hook 摘要（24 个，全部 `ICF=1`）

| 目标类型 | 方法 | RVA | 行为摘要 |
| --- | --- | --- | --- |
| `ManagerWebRequest` | `CommonErrorAction` | `0x59D560` | 隐藏错误覆盖层并返回空协程 |
| `ManagerWebRequest` | `FetchServer` / `CheckServerConnection` / `GetRemoteVersion` | `0x59D5F0` / `0x59D430` / `0x59E060` | 服务器连接·版本 (`207`) 立即成功回调 |
| `ManagerWebRequest` | `GetUnlockData` / `RefreshRequest` / `RequestItemUnlock` | `0x59E570` / `0x59EC40` / `0x59EF80` | 调用 `ItemHelper.Instance.InitializeUnlockData(空列表)` 并成功回调 |
| `ManagerWebRequest` | `GetUserArkk` / `RequestTravelModeArkkRewards` | `0x59E690` / `0x59F690` | 离线 Arkk (`999999`) 与空奖励列表回调 |
| `ManagerWebRequest` | `GetAttendanceEventTable` / `GetAttendanceReward` / `GetNewsList` | `0x59D770` / `0x59DA40` / `0x59DD80` | 签到·公告空响应回调 |
| `ManagerWebRequest` | `GetUserLicenseLevel` / `GetUnityQuestProcess` / `GetUnityQuestServer` | `0x59E800` / `0x59E1A0` / `0x59E440` | 默认执照·Unity Quest 占位响应回调 |
| `ManagerWebRequest` | `PostHighScoreData` / `GetHighScoreList` | `0x59E970` / `0x59DC80` | 阻止旧版分数发送 (`onComplete(1)`) 并返回空 `ScoreList` |
| `UpdateChecker` | `Check` | `0x70A1F0` | 设置 `checkedFlag = true`、`isUpdateChecked = true`，禁用对象后调用 `onLatestVersion` |
| `UserAccountModule` | `CheckTutorial` / `LoadFavorites` | `0x5B2440` / `0x5B3080` | 跳过强制进入教程 (`false`) 并在收藏加载失败时返回空 `SXGT_Favorites` (Finalizer) |
| `ItemHelper` | `LoadUnlockCache` / `CheckItemsUnlock` / `CheckOwnedState` (2 种) | `0x59A390` / `0x5996D0` / `0x599CA0` / `0x599DD0` | 返回空解锁缓存以及拥有检查返回 `true` |

---

## 2. 全曲 & DLC 解锁 (`Features/Unlock.cs` + `Features/OfflineBypass.cs`)

曲目·DLC·道具解锁检查全部在本地返回 `true`。

| 目标 | RVA | 原版检查 |
| --- | --- | --- |
| `ItemUnlockChecker.IsUnlocked(hash)` | `0x7A4EA0` | 空字符串返回 true，含 `DLC` 则查 `SteamApps.IsDlcInstalled`，否则 `ItemProvider.IsOwned` |
| `ItemUnlockChecker.IsDLCUnlocked(hash)` | `0x7A4DE0` | 在 `DLCHashMap` 中查找 Steam AppID 后调用 `IsDlcInstalled` |
| `ItemProvideModule.GetItems` | `0x7B6C10` | 翻新版道具列表（批量设置 `SixtarItemData.IsOwned = true`，v2.6.0 **未实机验证**） |
| `ItemProvideModule.IsOwned(itemID)` | `0x7B7050` | 翻新版已拥有道具 |
| `ContentsCheckerForSteam.IsContentOwned` | `0x595520` | Steam DLC·曲包拥有状态（v2.6.0 **未实机验证**） |
| `Il2Cpp.TrackData.IsOwned` | `0x45E650` | 旧版曲目 |
| `TrackLoader.TrackData.IsOwned` (getter) | `0x7F56A0` | 翻新版曲目 |
| `TrackLoader.FindHideTracks` | `0x7F58A0` | 暴露条件隐藏曲目（v2.6.0 **未实机验证**） |
| `ItemHelper.CheckOwnedState(string / ICollectable)` | `0x599CA0` / `0x599DD0` | 旧版背包已拥有道具 |

待机界面的皮肤列表也会经过此检查 (`MultipleOperationsOption.UseUnlockFilter` → `IItemChecker.IsUnlocked`)。因此 WACCA·KALPA 皮肤在购买前也会显示在列表中。

---

## 3. 签到奖励窗口 (`SkipAttendancePopup`, 默认 1)

- 诊断用 Postfix（检查协程是否未经过 state 3 就结束）也会用 `try` 包裹状态读取 (v2.6.6)。此前若更新导致状态字段访问器错位，异常可能会泄漏到游戏协程 (`MoveNext`) 中。

```text
AttendanceController.Initialize (RVA 0x527920) → <WaitUpdateCheck>d__6 协程
(下方 state 为 MoveNext 接续时的 __1__state 值，2026-12-12 通过 MoveNext 0x53EC40 反汇编再次确认)
  state 0: 等待检查更新
  state 1: 通过 IRequestService 请求签到表 → WaitUntil(loadedTable) → state 2
  state 2: 若 _attendanceTableData(+0x30) 为 null，则置 _loadingAttendanceData = null 后结束（state -1，无弹窗）
           否则通过 IUserDataService 请求今日奖励 → WaitUntil(loadedAttendanceReward) → state 3
  state 3: _loadingAttendanceData = null
           若可领取奖励则 Debug.Log("receivable attendance reward!!!")
           + PopupModule.OpenPopup<AttendanceRewardPopup>
```

在 `MoveNext` (RVA `0x53EC40`，无 ICF) Prefix 中仅当处于 state 3 时按原版方式清理 (`state = -1`, `_loadingAttendanceData = null`) 并结束。
- 数据仍然保留，因此游戏的 `OpenAttendancePopup` (RVA `0x5279C0`) 依然正常可用。
- 不会向服务器发送任何内容，奖励保持未领取状态。
- `<WaitUpdateCheck>b__7` 与其他函数共享地址，因此不打补丁。
- **当 `BlockSave=1`（拦截服务器）时：** `OfflineBypass` 的 `BackEndRequestService.GetAttendanceEventTable` 补丁会向签到表回调传入 null，因此游戏协程会在 state 2 无弹窗结束，上述 Prefix (state 3) 不会执行。此时日志输出 `[Attendance] 출석표가 없어 게임이 출석 확인을 팝업 없이 끝냄 …`（普通消息）。v2.6.0~v2.11.49 曾误将此正常结束打印为 `… state 3을 거치지 않고 종료 … 게임 업데이트로 상태 머신 번호가 바뀌었을 수 있음` **警告**（每次启动游戏都会误报）。自 v2.11.50 起仅在收到签到表却未经过 state 3 时才输出该警告。
- 实机验证：日志 `[Attendance] 출석 보상 팝업 자동 표시를 건너뜀 (SkipAttendancePopup=1)` — 仅在收到签到表时 (`BlockSave=0`) 出现。
