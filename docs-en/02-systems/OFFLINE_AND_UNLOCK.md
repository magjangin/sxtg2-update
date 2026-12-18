[한국어](../../docs/02-systems/OFFLINE_AND_UNLOCK.md) · [English](OFFLINE_AND_UNLOCK.md) · [日本語](../../docs-ja/02-systems/OFFLINE_AND_UNLOCK.md) · [简体中文](../../docs-zh-CN/02-systems/OFFLINE_AND_UNLOCK.md)

> This is a translation of the Korean document.

# Offline & Server Shutdown Bypass, Full Song Unlock, Attendance Popup

Code: `Features/OfflineBypass.cs`, `Features/Unlock.cs`, `Features/AttendancePopup.cs`

## 1. Full Offline / Server Shutdown Bypass (`Features/OfflineBypass.cs`)

Builds `26218612`/`26455233`/`26945073` contain two network layers side by side:
1. **Renewed + BACKND pipeline (`SixtarGate.Web.BackEnd*`, `SixtarGate`)** — the core path that actually drives boot, tables, mode select, and result screens in the current build.
2. **Legacy custom HTTP pipeline (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`)** — the older offline bypass path verified in `sxtg2 saver test`.

Previously, only maintenance popups and 4 score-upload methods were blocked, so **when BACKND or game servers were completely down or offline**, the boot coroutine (`DefaultBootLoader` → `SixtarGlobal.Initialize`) hung forever on `WaitUntil(() => Web.HasInitialized)` or exited the client via `BackEndWebRequest.Exit()`.
`Features/OfflineBypass.cs` uses 45 renewed hooks (including 6 for `UnitySession`/`BackEndChatServer.Connect*`) + 7 Steam/FSForSteam hooks (Steam Cloud local redirect, DLC, language) + 24 legacy hooks (ported from `sxtg2 saver test`) (76 total, all verified `ICF=1` unique addresses against `il2cpp_dump/script.json`) so the entire flow from boot → title → mode select → music select → play → result screen (including Arkk reward calculation) works even with servers and Steam online services completely off. (The 10 new v2.6.0 hooks and 3 `Unlock` hooks passed offline verification; **unverified live**.)

### 1-1. Renewed Boot & Table / Item Initialization Chain

```text
DefaultBootLoader.Start (Renewal_Boot)
  └─ SixtarGlobal.Initialize (WaitUntil HasInitialized)
       ├─ ClientDataProvider.InitializeModule (RVA 0x79B930)
       │    └─ If exception thrown when Steam is not running, Finalizer falls back to InitializeUnityEditor (RVA 0x79BDB0)
       ├─ BackEndWebRequest.InitializeModule (RVA 0x580210)
       │    └─ Prefix lazily creates Request/UserData/Shop/Ranking sub-services,
       │       injects local Users object, sets _init = true, HasInitialized = true,
       │       LicenseRecoveryState = Ready, and skips coroutine (BACKND login/maintenance/charts/Exit)
       ├─ TableLoader.InitializeModule (RVA 0x7E3690)
       │    ├─ Loads local cache first via LoadCachedTable()
       │    └─ BackEndRequestService.GetTableVersions (RVA 0x57D1D0) Prefix returns empty list
       │         → skips remote download → TableLoader.HasInitialized = true completes
       │         → subsequent LoadTable(name) calls fall back to built-in serialized assets (SXGT_TextAsset) if missing from cache
       ├─ TrackLoader & ItemProvideModule
       │    └─ BackEndUserDataService.GetUnlockData (RVA 0x57F450) Prefix invokes callback with empty list
       │         → loadedUnlockItems = true, ItemProvideModule.HasInitialized = true completes
       └─ AchievementModule.InitializeModule (RVA 0x7995A0)
            └─ Even when Steam is not running, Finalizer swallows exception and guarantees HasInitialized = true
```

### 1-2. Renewed `SixtarGate.Web` / Mode Select / Result Screen Hook Summary (45, all `ICF=1`)

| Category | Target Method | RVA | Summary |
| --- | --- | --- | --- |
| Boot / Maintenance | `BackEndWebRequest.InitializeModule` | `0x580210` | Creates sub-services and immediately completes `HasInitialized = true`, `LicenseRecoveryState = Ready` |
| Boot / Maintenance | `BackEndWebRequest.Exit` | `0x580050` | Blocks forced exit caused by BACKND errors |
| Boot / Maintenance | `BackEndWebRequest.ShowMaintenance` / `CheckMaintenanceStatus` | `0x581400` / `0x57FF10` | Blocks maintenance status checks and popups |
| Boot / Maintenance | `BackEndMaintenance.Enter` / `Observe` | `0x55EFA0` / `0x55F1D0` | Blocks maintenance entry and makes `Observe` return `false` |
| User DB | `BackEndWebRequest.LoadUserData` / `UpdateUserData` (2 overloads) / `SaveUserProfile` | `0x5808A0` / `0x581A50` / `0x581910` / `0x5811E0` | Immediate success callback with local `Users` instance |
| Tables / Login | `BackEndRequestService.GetTableVersions` | `0x57D1D0` | Returns empty version list → uses local cache / built-in `SXGT_TextAsset` tables |
| Tables / Login | `BackEndRequestService.FetchServer` / `GetAttendanceEventTable` / `Login` | `0x57CEC0` / `0x57CF80` / `0x57D6C0` | Immediate local completion callback without server query |
| User Data | `BackEndUserDataService.GetUnlockData` | `0x57F450` | Empty unlock list callback → unblocks `TrackLoader` & `ItemProvideModule` |
| User Data | `BackEndUserDataService.GetUserArkk` / `RefreshUserData` / `RequestItemUnlock` / `GetAttendanceReward` / `RequestStartLicenseTest` | `0x57F550` / `0x57F8D0` / `0x57F950` / `0x57F3D0` / `0x57FAB0` | Offline Arkk (`999999`) and immediate success callback |
| Result Rewards | `BackEndUserDataService.RequestTravelModeArkkRewards` | `0x57FAD0` | Computes local Arkk rewards via built-in `TravelArkkRewardProvider(resultArgs).GetRewards()` and invokes callback (guarantees `ArkkRewardModule.FinishInitialize()` completes) |
| Shop | `BackEndShopService.RequestItemPurchase` | `0x57EDB0` | `success(true)` callback |
| Ranking / License | `BackEndRankingService.GetHighScoreList` / `GetRankingList` / `TravelRankingReadRequest.Start` | `0x561390` / `0x561590` / `0x577840` | Immediately returns empty ranking result (`TravelRankingQueryStatus.Success`) |
| Ranking / License | `BackEndRankingService.PostHighScoreData` / `SubmitTravelHighScore` / `TravelHighScoreRequest.Start` | `0x5623E0` / `0x562730` / `0x585C50` | Blocks server score upload and invokes local rank 1 (`Confirmed`) callback |
| Ranking / License | `BackEndRankingService.GetUserLicenseLevel` / `PostClearLicense` | `0x561660` / `0x561C00` | Local `LicenseLevel` object and timestamp callback (guarantees `LicenseDataState.Ready`) |
| Mode Select / Popups | `UpdateCheckController.Initialize` / `UpdateCheckPopup.OpenPopup` | `0x53F1A0` / `0x49A830` | Sets `VersionCheckPass = true` without opening the server version check popup upon entering mode select |
| Mode Select / Popups | `ServerMaintenanceNotice.Show` | `0x491C10` | Blocks maintenance notice popup (→ exit) |
| Multi Session | `UnitySessionLegacyConnector.Connect` / `ReqeustSessionPlayingCount` | `0x579BA0` / `0x57A510` | Skips legacy multi-session server connection (`false`, `0` players) |
| Multi Session | `BackEndChatServer.Initialize` / `Connect` / `ConnectLobby` / `ConnectPlay` / `UnitySessionModule.get_IsConnect` / `UnitySessionProcessor.InitailizeViewItem` | `0x55C9D0` / `0x55C640` / `0x55C0F0` / `0x55C370` / `0x601820` / `0x622780` | Skips chat server init/connect attempts offline (`Connect*` ×3 added in v2.6.0, unverified live) and returns disconnected (`false`) so play/result transitions never stall |
| Steam Cloud / DLC / Language | `FSForSteam.InitializeSteamWorks` / `SteamApps.IsDlcInstalled` / `SteamUtils.get_SteamUILanguage` / `SteamRemoteStorage.(FileExists\|FileRead\|FileWrite\|FileDelete)` | `0x598A90` / `0x9556C0` / `0x95E920` / `0x95B4B0`·`0x95B570`·`0x95B830`·`0x95B3F0` | Steam-less / offline preservation: redirects Steam Cloud files to local files under `UserData\SixtarGateMod.OfflineSave\` (actually this path since v2.6.2; path/naming rules in 1-2a below), DLC owned `true`, UI language mapped from OS UI language to `"koreana"`/`"japanese"`/`"english"` (v2.6.0, **unverified live**) |
| Steam Fallback | `ClientDataProvider.InitializeModule` / `AchievementModule.InitializeModule`·`ContainsAchievement`·`UnlockReqeustAchievement` | `0x79B930` / `0x7995A0` / `0x798930` / `0x799870` | Finalizer falls back to `InitializeUnityEditor()` and ignores exceptions when Steam is not running |

> **Warning (ICF trap):** `NeedClientUpdatePopup.OpenPopup` and `ServerDisconnectedPopup.OpenPopup` are both folded into empty virtual method address `0x450BA0` (`ICF=5192`), so never patch them. Block them at their callers `UpdateCheckController.Initialize` (`0x53F1A0`) and `UpdateCheckPopup.OpenPopup` (`0x49A830`).

### 1-2a. Local Save Rules When Steam Is Not Running (`Managers/OfflineSaveStore.cs`, v2.6.2, Language v2.7.7)

- **When:** Only when `SteamClient.IsValid == false` (launched without Steam). If Steam is running, the original (Steam Cloud) is used untouched. On the first redirect to local, `Latest.log` logs one line: `[OfflineBypass] Steam 미실행: Steam Cloud 저장을 로컬 '…'로 돌림`.
- **Location:** `{game}\UserData\SixtarGateMod.OfflineSave\`. v2.6.0 accidentally wrote to `{game}\OfflineSave\`, so that folder is checked **only as a secondary fallback for reading, existence checks, and deletion** (new location takes priority; writes go only to the new location — non-destructive).
- **Stored separately from Steam Cloud:** Records played without Steam (`PlayRecordModule`, options, flags, tables, Travel rankings) accumulate only in the local folder, and next time you launch with Steam running, Steam Cloud data is used. The two are not merged.
- **Daily backups (v2.11.59):** Right before any write that changes content, each file's **state right before the day's first modification** is saved to `{game}\UserData\SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\` (subsequent modifications on the same day are skipped; writes with identical content are not backed up). Since v2.11.60, the same rule also runs **right before deletion** (from the old location if absent in the new one) — even if a "delete and rewrite" resets a file, the pre-deletion content is preserved. Only the latest 7 date folders are kept, and folders/files with other names are untouched. Atomic replacement only prevents corruption from interrupted writes; if the game cleanly writes bad values, there is no Steam Cloud offline to revert from, which is why this was added. **Restoring:** Close the game and copy files from the desired date folder into `SixtarGateMod.OfflineSave\`. Backup failures (disk/permissions) do not block save writes.
- **Naming rules:** Subpaths (`/` / `\`) are flattened to `_`, and `.` / `..` segments are rejected (cannot escape the save folder). Windows-forbidden characters become `_`, trailing dots/spaces become `_` (preventing Windows from stripping them so `a.` and `a` collide), device names like `CON` or `NUL.txt` are prefixed with `_`, and names over 180 chars use prefix + FNV-1a hash. Writes use `AtomicFile` (temp file → disk flush → replace, up to 4 retries on sharing violation, v2.6.8); reads use shared mode (`FileShare.ReadWrite | Delete`). If the new location **already has identical content, the write is skipped** (v2.8.2): the game's `FlagModule.Set` calls `FileWrite` for every flag without checking whether the value changed, causing temp-file writes, flushes, and replacements on the main thread during repeated saves like song confirmation or notice dismissal when Steam is absent. If identical content exists only in the old location, it is migrated to the new location.
- **Deletion (v2.10.6):** Deletes from both locations. On sharing violation or lock, retries at the same intervals as writes (25/50/75 ms, `AtomicFile.DeleteWithRetry`), and if one location ultimately fails, it **still deletes the other location** before reporting failure. Previously, an exception deleting the new location left the old location untouched, allowing deleted saves to resurrect via the old-location fallback read.
- **Language:** The game (`DefaultBootLoader.GetSystemLanguage` / `SetFirstUserOption`, `ManagerBoot.Start`) compares Steam UI language only against `"koreana"` and `"japanese"`, treating everything else as English (verified in build `26945073` machine code). So if the OS UI language is Korean it returns `"koreana"`, Japanese `"japanese"`, otherwise `"english"` (v2.6.0 always returned `"english"`, making first boot on Korean PCs start in English). OS UI language is read via Windows `GetUserDefaultUILanguage` (LANGID primary language `0x12` Korean, `0x11` Japanese). Because MelonLoader's .NET runtime sets `System.Globalization.Invariant=true` (`MelonLoader\net6\MelonLoader.runtimeconfig.json`), `CultureInfo.CurrentUICulture` is always the invariant culture (`""`), meaning v2.6.2~v2.7.6 which checked culture actually still returned `"english"` (fixed in v2.7.7). Culture name is only checked if LANGID cannot be read.
- **Not hooked:** The only `SteamRemoteStorage` members the game calls directly are the 4 above plus `FSForSteam`'s `Files`, `QuotaBytes`, and `QuotaRemainingBytes` (`DeleteAllCloudFiles`, quota query). Without Steam, those three throw in the original and delete nothing, so they are left alone.

### 1-3. Legacy `sxtg2 saver test` Ported Hook Summary (24, all `ICF=1`)

| Target Type | Method | RVA | Summary |
| --- | --- | --- | --- |
| `ManagerWebRequest` | `CommonErrorAction` | `0x59D560` | Hides error overlay and returns empty coroutine |
| `ManagerWebRequest` | `FetchServer` / `CheckServerConnection` / `GetRemoteVersion` | `0x59D5F0` / `0x59D430` / `0x59E060` | Immediate success callback for server connection / version (`207`) |
| `ManagerWebRequest` | `GetUnlockData` / `RefreshRequest` / `RequestItemUnlock` | `0x59E570` / `0x59EC40` / `0x59EF80` | Calls `ItemHelper.Instance.InitializeUnlockData(empty list)` and success callback |
| `ManagerWebRequest` | `GetUserArkk` / `RequestTravelModeArkkRewards` | `0x59E690` / `0x59F690` | Offline Arkk (`999999`) and empty reward list callback |
| `ManagerWebRequest` | `GetAttendanceEventTable` / `GetAttendanceReward` / `GetNewsList` | `0x59D770` / `0x59DA40` / `0x59DD80` | Empty attendance / news response callback |
| `ManagerWebRequest` | `GetUserLicenseLevel` / `GetUnityQuestProcess` / `GetUnityQuestServer` | `0x59E800` / `0x59E1A0` / `0x59E440` | Default license / Unity Quest dummy response callback |
| `ManagerWebRequest` | `PostHighScoreData` / `GetHighScoreList` | `0x59E970` / `0x59DC80` | Blocks legacy score upload (`onComplete(1)`) and returns empty `ScoreList` |
| `UpdateChecker` | `Check` | `0x70A1F0` | Sets `checkedFlag = true`, `isUpdateChecked = true`, deactivates object, and invokes `onLatestVersion` |
| `UserAccountModule` | `CheckTutorial` / `LoadFavorites` | `0x5B2440` / `0x5B3080` | Skips forced tutorial (`false`) and returns empty `SXGT_Favorites` on failure (Finalizer) |
| `ItemHelper` | `LoadUnlockCache` / `CheckItemsUnlock` / `CheckOwnedState` (2 overloads) | `0x59A390` / `0x5996D0` / `0x599CA0` / `0x599DD0` | Returns empty unlock cache and `true` for ownership checks |

---

## 2. Full Song & DLC Unlock (`Features/Unlock.cs` + `Features/OfflineBypass.cs`)

All song, DLC, and item unlock checks return `true` locally.

| Target | RVA | Original Check |
| --- | --- | --- |
| `ItemUnlockChecker.IsUnlocked(hash)` | `0x7A4EA0` | `true` if empty string; if `DLC` is present, `SteamApps.IsDlcInstalled`; otherwise `ItemProvider.IsOwned` |
| `ItemUnlockChecker.IsDLCUnlocked(hash)` | `0x7A4DE0` | Looks up Steam AppID in `DLCHashMap` and calls `IsDlcInstalled` |
| `ItemProvideModule.GetItems` | `0x7B6C10` | Renewed item list (sets `SixtarItemData.IsOwned = true` in bulk, v2.6.0 **unverified live**) |
| `ItemProvideModule.IsOwned(itemID)` | `0x7B7050` | Renewed owned items |
| `ContentsCheckerForSteam.IsContentOwned` | `0x595520` | Steam DLC / pack ownership (v2.6.0 **unverified live**) |
| `Il2Cpp.TrackData.IsOwned` | `0x45E650` | Legacy tracks |
| `TrackLoader.TrackData.IsOwned` (getter) | `0x7F56A0` | Renewed tracks |
| `TrackLoader.FindHideTracks` | `0x7F58A0` | Exposes conditionally hidden songs (v2.6.0 **unverified live**) |
| `ItemHelper.CheckOwnedState(string / ICollectable)` | `0x599CA0` / `0x599DD0` | Legacy inventory owned items |

The skin list in Standby also goes through this check (`MultipleOperationsOption.UseUnlockFilter` → `IItemChecker.IsUnlocked`), which is why WACCA and KALPA skins appear in the list even before purchase.

---

## 3. Attendance Reward Popup (`SkipAttendancePopup`, default 1)

- Even the diagnostic Postfix (checking whether the coroutine ended without passing through state 3) wraps state reads in `try` (v2.6.6). Previously, if an update shifted state field accessors, an exception could leak into the game's coroutine (`MoveNext`).

```text
AttendanceController.Initialize (RVA 0x527920) → <WaitUpdateCheck>d__6 coroutine
(States below are __1__state values when MoveNext resumes; re-verified via 2026-12-12 disassembly of MoveNext 0x53EC40)
  state 0: Wait for update check
  state 1: Request attendance table via IRequestService → WaitUntil(loadedTable) → state 2
  state 2: If _attendanceTableData(+0x30) is null, set _loadingAttendanceData = null and finish (state -1, no popup)
           Otherwise request today's reward via IUserDataService → WaitUntil(loadedAttendanceReward) → state 3
  state 3: _loadingAttendanceData = null
           If a reward can be claimed, Debug.Log("receivable attendance reward!!!")
           + PopupModule.OpenPopup<AttendanceRewardPopup>
```

In `MoveNext` (RVA `0x53EC40`, no ICF) Prefix, only when in state 3 does it clean up like the original (`state = -1`, `_loadingAttendanceData = null`) and exit.
- The data remains intact, so the game's `OpenAttendancePopup` (RVA `0x5279C0`) still works as normal.
- Nothing is sent to the server. The reward remains unclaimed.
- `<WaitUpdateCheck>b__7` shares its address with another function and is not patched.
- **When `BlockSave=1` (server blocked):** `OfflineBypass`'s `BackEndRequestService.GetAttendanceEventTable` patch passes `null` to the attendance table callback, so the game coroutine finishes at state 2 without a popup and the Prefix above (state 3) never runs. In that case, the log outputs `[Attendance] 출석표가 없어 게임이 출석 확인을 팝업 없이 끝냄 …` (normal message). From v2.6.0 to v2.11.49, this normal termination was mislogged as a warning `… state 3을 거치지 않고 종료 … 게임 업데이트로 상태 머신 번호가 바뀌었을 수 있음` (a false alarm on every boot). Since v2.11.50, that warning is only emitted if an attendance table was received yet state 3 was still bypassed.
- Live verified: log `[Attendance] 출석 보상 팝업 자동 표시를 건너뜀 (SkipAttendancePopup=1)` — appears only when an attendance table arrives (`BlockSave=0`).
