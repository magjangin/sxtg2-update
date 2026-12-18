[한국어](../../docs/02-systems/HOOK_TABLE.md) · [English](../../docs-en/02-systems/HOOK_TABLE.md) · [日本語](HOOK_TABLE.md) · [简体中文](../../docs-zh-CN/02-systems/HOOK_TABLE.md)

> このドキュメントは韓国語版の翻訳です。

# フック全一覧表

`mod/` ソースの `[HarmonyPatch]` を読んで作成した表です（2026-10-31、2026-11-07・2026-11-14・2026-11-19・2026-11-30・2026-12-05 更新: 静的パッチクラス 137 個 + `NoteEffects.cs` 動的フック 2 個 = 計 139 個。12-05 に Unlock 3 個・RecordAdventurePlayData 1 個・OfflineBypass 10 個を追加）。ビルド `26455233`・`26945073` でも RVA 同一を確認。RVA は `il2cpp_dump/script.json` 基準です。
`ICF×n` はそのアドレスを n 個の関数が共有していることを意味します ([IL2CPP_PITFALLS.md](../03-development/IL2CPP_PITFALLS.md))。

## 1. コア・カスタム楽曲・オーディオ・プレイ補助・オーバーレイ (61 個 + 動的 2 個)

| ファイル | 対象型 | メソッド | 種類 | RVA |
| --- | --- | --- | --- | --- |
| `Features/CustomBga.cs` | `BackgroundUIProcessor` | `Initialize` | Postfix | `0x63CD80` |
| `Features/CustomBga.cs` | `BackgroundUIProcessor` | `PauseBGA` | Prefix | `0x63D090` |
| `Features/CustomBga.cs` | `BackgroundUIProcessor` | `PlayBGA` | Prefix | `0x63D140` |
| `Features/CustomBga.cs` | `BackgroundUIProcessor` | `get_IsVideoPlayable` | Postfix | `0x63D460` |
| `Features/CustomBga.cs` | `BackgroundUIProcessor.__c__DisplayClass11_0` | `<Initialize>b__2` | Postfix | `0x654C40` |
| `Core.cs` | `CategorySelectController` | `LoadData` | Postfix | `0x605740` |
| `Features/Unlock.cs` | `ContentsCheckerForSteam` | `IsContentOwned` | Prefix | `0x595520` |
| `Core.cs` | `FinishProcessor` | `Initialize` | Postfix | `0x63FE10` |
| `Core.cs` | `FinishProcessor` | `UpdatePatternTime` | Prefix | `0x6401A0` |
| `Features/Unlock.cs` | `ItemProvideModule` | `GetItems` | Postfix | `0x7B6C10` |
| `Features/Unlock.cs` | `ItemProvideModule` | `IsOwned` | Prefix | `0x7B7050` |
| `Features/Unlock.cs` | `ItemUnlockChecker` | `IsDLCUnlocked` | Prefix | `0x7A4DE0` |
| `Features/Unlock.cs` | `ItemUnlockChecker` | `IsUnlocked` | Prefix | `0x7A4EA0` |
| `Core.cs` | `MikazukiConverter` | `Parse` | Prefix | `0x7F0F20` |
| `Features/CustomJackets.cs` | `Play.Pause.TrackInfoViewerModule` | `Set` | Postfix | `0x6A6120` |
| `Features/CustomJackets.cs` | `PlayLoading.PlayLoadingManager` | `OnLoadResource_Travel` | Postfix | `0x51D650` |
| `Features/CustomJackets.cs` | `PlayLoading.PlayLoadingManager.__c__DisplayClass34_0` | `<OnLoadResource_Travel>b__2` | Postfix | `0x525420` (ICF×2) |
| `Features/CustomJackets.cs` | `PlayLoading.PlayLoadingManager.__c__DisplayClass34_0` | `<OnLoadResource_Travel>b__4` | Postfix | `0x5254A0` (ICF×2) |
| `Features/CustomJackets.cs` | `Result.TrackInfoModule.__c__DisplayClass13_0` | `<Show>b__3` | Postfix | `0x509200` |
| `Features/CustomJackets.cs` | `Result.TrackInfoModule.__c__DisplayClass13_0` | `<Show>b__4` | Postfix | `0x509230` |
| `Features/CustomJackets.cs` | `Result.TravelBackgroundModule.__c__DisplayClass5_0` | `<InitializeModule>b__1` | Postfix | `0x509B70` |
| `Core.cs` | `RhythmGameUtils` | `GetSelectableCategoty` | Postfix | `0x6B72C0` |
| `Core.cs` | `SixtarGlobal` | `GotoMusicSelect` | Prefix/Postfix | `0x7DBC40` |
| `Core.cs` | `SixtarGlobal` | `GotoPlayScene` | Prefix | `0x7DBD20` |
| `Core.cs` | `SixtarGlobal.__c__DisplayClass54_0` | `<GotoPlayScene>b__12` | Prefix | `0x7EB2E0` |
| `Core.cs` | `SoundModuleForFMOD` | `GetGamePlayAudioLength` | Postfix | `0x7E0160` |
| `Core.cs` | `SoundModuleForFMOD` | `Play` | Prefix | `0x7E11E0` |
| `Features/Unlock.cs` | `TrackData` | `IsOwned` | Prefix | `0x45E650` |
| `Features/CustomJackets.cs` | `TrackInfoViewer` | `Set` | Postfix | `0x634CB0` |
| `Features/Unlock.cs` | `TrackLoader` | `FindHideTracks` | Prefix | `0x7F58A0` |
| `Features/Unlock.cs` | `TrackLoader.TrackData` | `get_IsOwned` | Prefix | `0x7F56A0` |
| `Features/CustomJackets.cs` | `TrackObject` | `SetTrack` | Postfix | `0x636620` |
| `Features/CustomJackets.cs` | `TrackObject.__c__DisplayClass18_0` | `<LoadThumbnail>b__1` | Postfix | `0x63B4D0` |
| `Core.cs` | `TrackSelectController` | `GetTracks` | Prefix | `0x617CF0` |
| `Features/AttendancePopup.cs` | `AttendanceController._WaitUpdateCheck_d__6` | `MoveNext` | Prefix | `0x53EC40` |
| `Features/CustomMusicSelect.cs` | `TrackSelectController` | `LoadData` | Postfix | `0x618500` |
| `Features/CustomMusicSelect.cs` | `TrackSelectController` | `SelectTrack` | Postfix | `0x619510` |
| `Features/CustomNoteSkin.cs` | `StartrailPatternRenderer` | `GetNoteObejct` | Postfix | `0x688120` |
| `Features/NoteEffects.cs` | `NoteObject` | `set_HeadPosition` | Prefix (動的) | `0x67F470` |
| `Features/NoteEffects.cs` | `NoteObject` | `set_NoteLength` | Prefix (動的) | `0x67F5F0` |
| `Features/NoteEffects.cs` | `StartrailPatternRenderer` | `Register` | Postfix | `0x6898A0` |
| `Features/PauseWatch.cs` | `CommonPauseProcessor` | `Initialize` | Postfix | `0x63E7C0` |
| `Features/PauseWatch.cs` | `CommonPauseProcessor` | `Pause()` | Prefix | `0x63E950` |
| `Features/PauseWatch.cs` | `CommonPauseProcessor` | `Pause(bool)` | Prefix | `0x63EA40` |
| `Features/PauseWatch.cs` | `Play.Pause.PausePopup` | `Open` | Prefix | `0x682450` |
| `Features/PauseWatch.cs` | `StartrailPatternPlayer` | `OnApplicationFocus` | Prefix | `0x664030` |
| `Features/PlayAssist.cs` | `GearObject` | `PlayNoteEffect` | Prefix | `0x6772E0` |
| `Features/PlayAssist.cs` | `GearObject` | `SubscribeObserver` | Postfix | `0x678FE0` |
| `Features/PlayAssist.cs` | `JudgeProcessor` | `Judge` | Prefix | `0x6420E0` |
| `Features/PlayAssist.cs` | `JudgeProcessor` | `OnTickEvent` | Prefix/Finalizer | `0x642370` |
| `Features/PlayAssist.cs` | `JudgeProcessor` | `SetPressedState` | Postfix | `0x6426E0` |
| `Features/PlayAssist.cs` | `PlayRecordModule` | `RecordAdventurePlayData` | Prefix | `0x7C1360` |
| `Features/PlayAssist.cs` | `PlayRecordModule` | `RecordCoursePlayData` | Prefix | `0x7C1570` |
| `Features/PlayAssist.cs` | `PlayRecordModule` | `RecordLicensePlayData` | Prefix | `0x7C1900` |
| `Features/PlayAssist.cs` | `PlayRecordModule` | `RecordPlayData` | Prefix | `0x7C2E10` |
| `Features/PlayAssist.cs` | `ScoreProcessor` | `UpdateScore` | Prefix/Postfix/Finalizer | `0x65F980` |
| `Managers/CustomAudioManager.cs` | `SoundModuleForFMOD` | `ChangeVolume` | Postfix | `0x7DF860` |
| `Managers/CustomAudioManager.cs` | `SoundModuleForFMOD` | `GetTimelinePosition` | Postfix | `0x7E05F0` |
| `Managers/CustomAudioManager.cs` | `SoundModuleForFMOD` | `Pause` | Prefix | `0x7E0E40` |
| `Managers/CustomAudioManager.cs` | `SoundModuleForFMOD` | `Resume(SoundChannel)` | Prefix | `0x7E1920` |
| `Managers/CustomAudioManager.cs` | `SoundModuleForFMOD` | `Resume(float, SoundChannel)` | Prefix | `0x7E19D0` |
| `Managers/CustomAudioManager.cs` | `SoundModuleForFMOD` | `Stop` | Prefix | `0x7E2190` |
| `Managers/CustomAudioManager.cs` | `SoundModuleForFMOD` | `set_CurrectionVolume` | Postfix | `0x7E27B0` |

## 2. オフライン・サーバー終了迂回 (`Features/OfflineBypass.cs`、76 個 — すべて `ICF=1`)

| ファイル | 対象型 | メソッド | 種類 | RVA |
| --- | --- | --- | --- | --- |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `InitializeModule` | Prefix | `0x580210` |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `ShowMaintenance` | Prefix | `0x581400` |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `CheckMaintenanceStatus` | Prefix | `0x57FF10` |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `Exit` | Prefix | `0x580050` |
| `Features/OfflineBypass.cs` | `Web.BackEndMaintenance` | `Enter` | Prefix | `0x55EFA0` |
| `Features/OfflineBypass.cs` | `Web.BackEndMaintenance` | `Observe` | Prefix | `0x55F1D0` |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `LoadUserData` | Prefix | `0x5808A0` |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `UpdateUserData(Users, Action)` | Prefix | `0x581A50` |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `UpdateUserData(Action<bool>)` | Prefix | `0x581910` |
| `Features/OfflineBypass.cs` | `Web.BackEndWebRequest` | `SaveUserProfile` | Prefix | `0x5811E0` |
| `Features/OfflineBypass.cs` | `Web.BackEndRequestService` | `GetTableVersions` | Prefix | `0x57D1D0` |
| `Features/OfflineBypass.cs` | `Web.BackEndRequestService` | `FetchServer` | Prefix | `0x57CEC0` |
| `Features/OfflineBypass.cs` | `Web.BackEndRequestService` | `GetAttendanceEventTable` | Prefix | `0x57CF80` |
| `Features/OfflineBypass.cs` | `Web.BackEndRequestService` | `Login` | Prefix | `0x57D6C0` |
| `Features/OfflineBypass.cs` | `Web.BackEndUserDataService` | `GetUnlockData` | Prefix | `0x57F450` |
| `Features/OfflineBypass.cs` | `Web.BackEndUserDataService` | `GetUserArkk` | Prefix | `0x57F550` |
| `Features/OfflineBypass.cs` | `Web.BackEndUserDataService` | `RefreshUserData` | Prefix | `0x57F8D0` |
| `Features/OfflineBypass.cs` | `Web.BackEndUserDataService` | `RequestItemUnlock` | Prefix | `0x57F950` |
| `Features/OfflineBypass.cs` | `Web.BackEndUserDataService` | `GetAttendanceReward` | Prefix | `0x57F3D0` |
| `Features/OfflineBypass.cs` | `Web.BackEndUserDataService` | `RequestTravelModeArkkRewards` | Prefix | `0x57FAD0` |
| `Features/OfflineBypass.cs` | `Web.BackEndUserDataService` | `RequestStartLicenseTest` | Prefix | `0x57FAB0` |
| `Features/OfflineBypass.cs` | `Web.BackEndShopService` | `RequestItemPurchase` | Prefix | `0x57EDB0` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService` | `GetHighScoreList` | Prefix | `0x561390` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService` | `GetRankingList` | Prefix | `0x561590` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService.TravelRankingReadRequest` | `Start` | Prefix | `0x577840` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService` | `PostHighScoreData` | Prefix | `0x5623E0` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService` | `SubmitTravelHighScore` | Prefix | `0x562730` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService.TravelHighScoreRequest` | `Start` | Prefix | `0x585C50` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService` | `GetUserLicenseLevel` | Prefix | `0x561660` |
| `Features/OfflineBypass.cs` | `Web.BackEndRankingService` | `PostClearLicense` | Prefix | `0x561C00` |
| `Features/OfflineBypass.cs` | `ModeSelect.UpdateCheckController` | `Initialize` | Prefix | `0x53F1A0` |
| `Features/OfflineBypass.cs` | `UpdateCheckPopup` | `OpenPopup` | Prefix | `0x49A830` |
| `Features/OfflineBypass.cs` | `ServerMaintenanceNotice` | `Show` | Prefix | `0x491C10` |
| `Features/OfflineBypass.cs` | `Session.UnitySessionLegacyConnector` | `Connect` | Prefix | `0x579BA0` |
| `Features/OfflineBypass.cs` | `Session.UnitySessionLegacyConnector` | `ReqeustSessionPlayingCount` | Prefix | `0x57A510` |
| `Features/OfflineBypass.cs` | `Web.BackEndChatServer` | `Connect` | Prefix | `0x55C640` |
| `Features/OfflineBypass.cs` | `Web.BackEndChatServer` | `ConnectLobby` | Prefix | `0x55C0F0` |
| `Features/OfflineBypass.cs` | `Web.BackEndChatServer` | `ConnectPlay` | Prefix | `0x55C370` |
| `Features/OfflineBypass.cs` | `Web.BackEndChatServer` | `Initialize` | Prefix | `0x55C9D0` |
| `Features/OfflineBypass.cs` | `UnitySession.UnitySessionModule` | `get_IsConnect` | Prefix | `0x601820` |
| `Features/OfflineBypass.cs` | `UnitySession.Ingame.UnitySessionProcessor` | `InitailizeViewItem` | Prefix | `0x622780` |
| `Features/OfflineBypass.cs` | `ClientDataProvider` | `InitializeModule` | Finalizer | `0x79B930` |
| `Features/OfflineBypass.cs` | `AchievementModule` | `InitializeModule` | Finalizer | `0x7995A0` |
| `Features/OfflineBypass.cs` | `AchievementModule` | `ContainsAchievement` | Finalizer | `0x798930` |
| `Features/OfflineBypass.cs` | `AchievementModule` | `UnlockReqeustAchievement` | Finalizer | `0x799870` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `CommonErrorAction` | Prefix | `0x59D560` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `FetchServer` | Prefix | `0x59D5F0` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetUnlockData` | Prefix | `0x59E570` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `RefreshRequest` | Prefix | `0x59EC40` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `RequestItemUnlock` | Prefix | `0x59EF80` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetUserArkk` | Prefix | `0x59E690` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `CheckServerConnection` | Prefix | `0x59D430` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetRemoteVersion` | Prefix | `0x59E060` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetAttendanceEventTable` | Prefix | `0x59D770` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetAttendanceReward` | Prefix | `0x59DA40` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetNewsList` | Prefix | `0x59DD80` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetUserLicenseLevel` | Prefix | `0x59E800` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetUnityQuestProcess` | Prefix | `0x59E1A0` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetUnityQuestServer` | Prefix | `0x59E440` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `RequestTravelModeArkkRewards` | Prefix | `0x59F690` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `PostHighScoreData` | Prefix | `0x59E970` |
| `Features/OfflineBypass.cs` | `ManagerWebRequest` | `GetHighScoreList` | Prefix | `0x59DC80` |
| `Features/OfflineBypass.cs` | `RhythmGame.ModeSelect.UpdateChecker` | `Check` | Prefix | `0x70A1F0` |
| `Features/OfflineBypass.cs` | `UserAccountModule` | `CheckTutorial` | Prefix | `0x5B2440` |
| `Features/OfflineBypass.cs` | `UserAccountModule` | `LoadFavorites` | Finalizer | `0x5B3080` |
| `Features/OfflineBypass.cs` | `ItemHelper` | `LoadUnlockCache` | Prefix | `0x59A390` |
| `Features/OfflineBypass.cs` | `ItemHelper` | `CheckItemsUnlock` | Prefix | `0x5996D0` |
| `Features/OfflineBypass.cs` | `ItemHelper` | `CheckOwnedState(string)` | Prefix | `0x599CA0` |
| `Features/OfflineBypass.cs` | `ItemHelper` | `CheckOwnedState(ICollectable)` | Prefix | `0x599DD0` |
| `Features/OfflineBypass.cs` | `FSForSteam` | `InitializeSteamWorks` | Prefix | `0x598A90` |
| `Features/OfflineBypass.cs` | `Steamworks.SteamApps` | `IsDlcInstalled` | Prefix | `0x9556C0` |
| `Features/OfflineBypass.cs` | `Steamworks.SteamRemoteStorage` | `FileExists` | Prefix | `0x95B4B0` |
| `Features/OfflineBypass.cs` | `Steamworks.SteamRemoteStorage` | `FileRead` | Prefix | `0x95B570` |
| `Features/OfflineBypass.cs` | `Steamworks.SteamRemoteStorage` | `FileWrite` | Prefix | `0x95B830` |
| `Features/OfflineBypass.cs` | `Steamworks.SteamRemoteStorage` | `FileDelete` | Prefix | `0x95B3F0` |
| `Features/OfflineBypass.cs` | `Steamworks.SteamUtils` | `get_SteamUILanguage` | Prefix | `0x95E920` |

## ICF があるがパッチした場所

`PlayLoadingManager.<>c__DisplayClass34_0.<OnLoadResource_Travel>b__2 / b__4` は Outer Space 版 (`DisplayClass35_0`) とコードを共有しています。
両クラスのフィールド配置が同じ (`<>4__this` の位置が同一) なので Postfix がどちらの `this` で実行されても安全です。
2 つのパッチクラスには `[IcfShared(2, …)]` が付いており、実行時 ICF 検査 (`IcfScanner`) が 3 個以上に増えたことを確認するとスキップします。
残りの対象はすべて許容値 1 です（2026-11-10 の実行時検査結果がこの表の `ICF×n` とすべて一致）。

## 意図的にパッチしない場所

| 関数 | 理由 | 代替 |
| --- | --- | --- |
| `NeedClientUpdatePopup.OpenPopup` / `ServerDisconnectedPopup.OpenPopup` | `0x450BA0` (5192 個と ICF) | `UpdateCheckController.Initialize` + `UpdateCheckPopup.OpenPopup` Prefix |
| `JudgeProcessor.set_IsAutoJudge` | 44 個と ICF | 呼び出しのみ |
| `FinishProcessor.set_TrackEndTiming` | 11 個と ICF | `UpdatePatternTime` Prefix |
| `NoteObject.SetTickData` | 102 個と ICF | `GetNoteObejct` Postfix |
| `TrackInfoViewerModule._Set_b__3_1` | 11 個と ICF | `Set` Postfix + 再適用コルーチン |
| `BackgroundUIProcessor.<Initialize>b__1` | インベントリサムネイルコールバックと ICF | 再適用コルーチン |
| `GearObject.NoteJudgedObserver.Notify` | `InputEventArgs.Invoke` と ICF | `PlayNoteEffect` Prefix |
| `AttendanceController.<>c__DisplayClass6_0.<WaitUpdateCheck>b__7` | 2 個と ICF | `MoveNext` Prefix |
| `ViewItemBase.InitailizeViewItem` | `0x450BA0` (5192 個と ICF) | コネクタが登録されるよう `BackEndChatServer.Initialize` Prefix |
| `ScoreObserver` / `ReverseScoreObserver` コンストラクタ | 同一アドレス共有 | `SubscribeObserver` Postfix |
| `JudgeProcessor` コンストラクタ | パッチしても一度も呼ばれない | インスタンスメソッドで遅延初期化 |
| `TrackObject.LoadThumbnail` | `SetTrack` にインライン化 | `SetTrack` + コールバック Postfix |
