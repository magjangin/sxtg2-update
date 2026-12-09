using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2Cpp;
using Il2CppInventory;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppRhythmGame;
using Il2CppRhythmGame.LicenseTest;
using Il2CppRhythmGame.ModeSelect;
using Il2CppRhythmGame.SixtarServer;
using Il2CppSixtarGate;
using Il2CppSixtarGate.ModeSelect;
using Il2CppSixtarGate.Play;
using Il2CppSixtarGate.Session;
using Il2CppSixtarGate.Web;
using Il2CppSteamworks;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// Full offline / server-shutdown bypass for Sixtar Gate: STARTRAIL (Build 26218612, RVAs unchanged in 26455233/26945073).
///
/// Covers both:
/// 1. The active Renewal + BACKND pipeline (SixtarGate.Web.BackEnd*, TableLoader, TrackLoader,
///    ItemProvideModule, ClientDataProvider, UpdateCheckController, ArkkRewardModule, UnitySession).
/// 2. Steam-absent offline preservation (SteamRemoteStorage local file redirection, SteamUtils language,
///    SteamApps DLC guard, FSForSteam init quit bypass).
/// 3. The legacy HTTP &amp; data pipeline ported from sxtg2 saver test (ManagerWebRequest, UpdateChecker,
///    UserAccountModule, ItemHelper, ManagerPopup).
///
/// Every target method below has been verified in il2cpp_dump/script.json to have a unique
/// native address (ICF=1). Do not patch NeedClientUpdatePopup.OpenPopup or
/// ServerDisconnectedPopup.OpenPopup (both fold into 0x450BA0, ICF=5192).
/// </summary>
public static class OfflineBypass
{
    private const int DefaultOfflineArkk = 999999;
    private const int DefaultLicenseLevel = 10;

    private static string? _offlineSaveDir;
    private static string? _legacyOfflineSaveDir;

    /// <summary>Steam 미실행 시 Steam Cloud 파일을 두는 곳: <c>{게임}\UserData\SixtarGateMod.OfflineSave\</c>.</summary>
    internal static string OfflineSaveDir =>
        _offlineSaveDir ??= Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, OfflineSaveStore.FolderName);

    /// <summary>v2.6.0이 실수로 쓰던 <c>{게임}\OfflineSave\</c>. 읽기·존재 확인·삭제에서만 보조로 본다.</summary>
    internal static string LegacyOfflineSaveDir =>
        _legacyOfflineSaveDir ??= Path.Combine(MelonLoader.Utils.MelonEnvironment.GameRootDirectory, OfflineSaveStore.LegacyFolderName);

    private static bool _offlineSaveAnnounced;
    private static bool _steamCheckErrorLogged;

    /// <summary>
    /// SteamClient.IsValid 조회를 격리한다(v2.9.6). Steam DLL 누락·초기화 실패·업데이트 변경으로 getter가 예외를
    /// 던져도 SteamRemoteStorage/SteamUtils/SteamApps/FSForSteam 훅이 깨지지 않고 오프라인(false)으로 안전하게 폴백한다.
    /// </summary>
    private static bool IsSteamValid()
    {
        try { return SteamClient.IsValid; }
        catch (Exception ex)
        {
            Core.WarnOnce(ref _steamCheckErrorLogged, "[OfflineBypass] SteamClient.IsValid 조회 실패(오프라인으로 처리)", ex);
            return false;
        }
    }

    /// <summary>Steam이 없어 로컬 저장으로 돌리는 첫 순간에 위치를 한 번 알린다(사용자가 세이브를 찾을 수 있게).</summary>
    private static void AnnounceOfflineSave()
    {
        if (_offlineSaveAnnounced) return;
        _offlineSaveAnnounced = true;
        Melon<Core>.Logger.Msg($"[OfflineBypass] Steam 미실행: Steam Cloud 저장을 로컬 '{OfflineSaveDir}'로 돌림 (Steam을 켜고 실행하면 다시 Steam Cloud 사용)");
    }

    private static Users EnsureOfflineUsers(BackEndWebRequest instance)
    {
        if (instance == null)
            throw new ArgumentNullException(nameof(instance));
        var user = instance._userData;
        if (user == null)
        {
            user = new Users
            {
                Nickname = "OfflinePlayer",
                Displayname = "OfflinePlayer",
                Iconid = "default",
                Bannerid = "default",
                LicenseSolar = DefaultLicenseLevel,
                LicenseLunar = DefaultLicenseLevel,
            };
            instance._userData = user;
        }
        return user;
    }

    // =========================================================================
    // 1. Renewal BACKND Web Module Boot & Maintenance Guards (SixtarGate.Web)
    // =========================================================================

    /// <summary>
    /// BackEndWebRequest.InitializeModule (RVA 0x580210, ICF=1):
    /// Original starts InitializeCoroutine, which calls Backend.InitializeAsyncByMultiProject,
    /// Request.Login, BackEndDataBase.InitializeDataBase, RequestStartupMaintenance, and
    /// BackEndChart.LoadChartInfoAsync. When offline or BACKND is shut down, InitializeCoroutine
    /// calls Exit() and never sets HasInitialized = true, hanging TableLoader, TrackLoader, and
    /// ItemProvideModule forever in WaitUntil(() => Web.HasInitialized).
    /// </summary>
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.InitializeModule))]
    [CriticalPatch("오프라인 부팅이 WaitUntil(Web.HasInitialized)에서 멈춤")]
    public static class BackEndWebRequest_InitializeModule_Patch
    {
        public static bool Prefix(BackEndWebRequest __instance)
        {
            if (!Core.BlockServerUpload) return true;
            if (__instance == null) return false;

            try
            {
                // Touch lazy sub-service getters so _requestService, _userDataService,
                // _shopService, and _rankingService are instantiated before modules query them.
                _ = __instance.Request;
                _ = __instance.UserData;
                _ = __instance.Shop;
                _ = __instance.Ranking;

                EnsureOfflineUsers(__instance);
                __instance._init = true;
                __instance.HasInitialized = true;
                __instance.LicenseRecoveryState = LicenseRecoveryState.Ready;

                Melon<Core>.Logger.Msg("[OfflineBypass] 오프라인 모드로 초기화 (BACKND 로그인·점검 확인 건너뜀)");
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Warning($"[OfflineBypass] 오프라인 초기화 경고: {ex.Message}");
                if (__instance != null) __instance.HasInitialized = true;
            }
            return false;
        }
    }

    // RVA 0x581400, ICF=1
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.ShowMaintenance))]
    public static class BackEndWebRequest_ShowMaintenance_Patch
    {
        public static bool Prefix() => !Core.SuppressMaintenancePopup;
    }

    // RVA 0x57FF10, ICF=1
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.CheckMaintenanceStatus))]
    public static class BackEndWebRequest_CheckMaintenanceStatus_Patch
    {
        public static bool Prefix() => !Core.SuppressMaintenancePopup;
    }

    // RVA 0x580050, ICF=1 — prevents BACKND failure from quitting the client
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.Exit))]
    [CriticalPatch("오프라인/BACKND 오류 시 클라이언트 강제 종료 차단")]
    public static class BackEndWebRequest_Exit_Patch
    {
        public static bool Prefix()
        {
            if (!Core.BlockServerUpload) return true;
            Melon<Core>.Logger.Msg("[OfflineBypass] 서버 오류로 인한 게임 종료 요청(BackEndWebRequest.Exit) 차단");
            return false;
        }
    }

    // RVA 0x55EFA0, ICF=1
    [HarmonyPatch(typeof(BackEndMaintenance), nameof(BackEndMaintenance.Enter))]
    public static class BackEndMaintenance_Enter_Patch
    {
        public static bool Prefix() => !Core.SuppressMaintenancePopup;
    }

    // RVA 0x55F1D0, ICF=1
    [HarmonyPatch(typeof(BackEndMaintenance), nameof(BackEndMaintenance.Observe))]
    public static class BackEndMaintenance_Observe_Patch
    {
        public static bool Prefix() => !Core.SuppressMaintenancePopup;
    }

    // RVA 0x5808A0, ICF=1
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.LoadUserData), new Type[] { typeof(Il2CppSystem.Action<Users>) })]
    public static class BackEndWebRequest_LoadUserData_Patch
    {
        public static bool Prefix(BackEndWebRequest __instance, Il2CppSystem.Action<Users> callback)
        {
            if (!Core.BlockServerUpload) return true;
            var user = __instance != null ? EnsureOfflineUsers(__instance) : new Users();
            callback?.Invoke(user);
            return false;
        }
    }

    // RVA 0x581A50, ICF=1
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.UpdateUserData), new Type[] { typeof(Users), typeof(Il2CppSystem.Action) })]
    public static class BackEndWebRequest_UpdateUserData_Public_Patch
    {
        public static bool Prefix(BackEndWebRequest __instance, Users user, Il2CppSystem.Action completeCallback)
        {
            if (!Core.BlockServerUpload) return true;
            if (__instance != null && user != null) __instance._userData = user;
            completeCallback?.Invoke();
            return false;
        }
    }

    // RVA 0x581910, ICF=1
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.UpdateUserData), new Type[] { typeof(Il2CppSystem.Action<bool>) })]
    public static class BackEndWebRequest_UpdateUserData_Private_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> complete)
        {
            if (!Core.BlockServerUpload) return true;
            complete?.Invoke(true);
            return false;
        }
    }

    // RVA 0x5811E0, ICF=1
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.SaveUserProfile), new Type[] { typeof(Users), typeof(Il2CppSystem.Action<bool>) })]
    public static class BackEndWebRequest_SaveUserProfile_Patch
    {
        public static bool Prefix(BackEndWebRequest __instance, Users profile, Il2CppSystem.Action<bool> complete)
        {
            if (!Core.BlockServerUpload) return true;
            if (__instance != null && profile != null) __instance._userData = profile;
            complete?.Invoke(true);
            return false;
        }
    }

    // =========================================================================
    // 2. Renewal BackEndRequestService (Tables, Server Version, Attendance, Login)
    // =========================================================================

    /// <summary>
    /// BackEndRequestService.GetTableVersions (RVA 0x57D1D0, ICF=1):
    /// TableLoader.LoadAsyncData waits for this callback. Returning an empty list causes
    /// TableLoader to skip remote chart downloads, mark TableLoader.HasInitialized = true,
    /// and use either cached tables on disk or the built-in serialized SXGT_TextAsset tables.
    /// </summary>
    [HarmonyPatch(typeof(BackEndRequestService), nameof(BackEndRequestService.GetTableVersions))]
    [CriticalPatch("오프라인 부팅 시 내장 테이블 폴백")]
    public static class BackEndRequestService_GetTableVersions_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<IRequestService.ITableVersion>> getTableVersions)
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] 테이블 버전 조회 -> 빈 목록 반환 (로컬/내장 테이블 사용)");
            getTableVersions?.Invoke(new Il2CppSystem.Collections.Generic.List<IRequestService.ITableVersion>());
            return false;
        }
    }

    // RVA 0x57CEC0, ICF=1
    [HarmonyPatch(typeof(BackEndRequestService), nameof(BackEndRequestService.FetchServer))]
    public static class BackEndRequestService_FetchServer_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<IRequestService.ISixtarServerURL?> getServerURL)
        {
            if (!Core.BlockServerUpload) return true;
            getServerURL?.Invoke(null);
            return false;
        }
    }

    // RVA 0x57CF80, ICF=1
    [HarmonyPatch(typeof(BackEndRequestService), nameof(BackEndRequestService.GetAttendanceEventTable))]
    public static class BackEndRequestService_GetAttendanceEventTable_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<IRequestService.IAttendanceTable?> getAttendanceTable)
        {
            if (!Core.BlockServerUpload) return true;
            getAttendanceTable?.Invoke(null);
            return false;
        }
    }

    // RVA 0x57D6C0, ICF=1
    [HarmonyPatch(typeof(BackEndRequestService), nameof(BackEndRequestService.Login))]
    public static class BackEndRequestService_Login_Patch
    {
        public static bool Prefix(string accountID, Il2CppSystem.Action<IRequestService.ISixtarUserData?, long> callback)
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog($"[OfflineBypass] 로그인('{accountID}') -> 오프라인 성공 처리");
            callback?.Invoke(null, 0L);
            return false;
        }
    }

    // =========================================================================
    // 3. Renewal BackEndUserDataService (Unlocks, Arkk, Rewards, License Test)
    // =========================================================================

    /// <summary>
    /// BackEndUserDataService.GetUnlockData (RVA 0x57F450, ICF=1):
    /// Both TrackLoader.LoadUnlockItems and ItemProvideModule.LoadItemData wait for this
    /// callback before setting HasInitialized = true.
    /// </summary>
    [HarmonyPatch(typeof(BackEndUserDataService), nameof(BackEndUserDataService.GetUnlockData))]
    [CriticalPatch("오프라인 부팅 시 해금 데이터 초기화")]
    public static class BackEndUserDataService_GetUnlockData_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<string>> getUnlockItemList)
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] 해금 목록 조회 -> 빈 목록 반환 (로컬에서 전부 해금)");
            getUnlockItemList?.Invoke(new Il2CppSystem.Collections.Generic.List<string>());
            return false;
        }
    }

    // RVA 0x57F550, ICF=1
    [HarmonyPatch(typeof(BackEndUserDataService), nameof(BackEndUserDataService.GetUserArkk))]
    public static class BackEndUserDataService_GetUserArkk_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<int> getArkk)
        {
            if (!Core.BlockServerUpload) return true;
            getArkk?.Invoke(DefaultOfflineArkk);
            return false;
        }
    }

    // RVA 0x57F8D0, ICF=1
    [HarmonyPatch(typeof(BackEndUserDataService), nameof(BackEndUserDataService.RefreshUserData))]
    public static class BackEndUserDataService_RefreshUserData_Patch
    {
        public static bool Prefix() => !Core.BlockServerUpload;
    }

    // RVA 0x57F950, ICF=1
    [HarmonyPatch(typeof(BackEndUserDataService), nameof(BackEndUserDataService.RequestItemUnlock))]
    public static class BackEndUserDataService_RequestItemUnlock_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> result)
        {
            if (!Core.BlockServerUpload) return true;
            result?.Invoke(true);
            return false;
        }
    }

    // RVA 0x57F3D0, ICF=1
    [HarmonyPatch(typeof(BackEndUserDataService), nameof(BackEndUserDataService.GetAttendanceReward))]
    public static class BackEndUserDataService_GetAttendanceReward_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<IUserDataService.IAttendanceReward?> getReward)
        {
            if (!Core.BlockServerUpload) return true;
            getReward?.Invoke(null);
            return false;
        }
    }

    /// <summary>
    /// BackEndUserDataService.RequestTravelModeArkkRewards (RVA 0x57FAD0, ICF=1):
    /// ArkkRewardModule on the Result screen waits for this callback before calling FinishInitialize().
    /// Computes local rewards via TravelArkkRewardProvider without touching BACKND DB.
    /// </summary>
    [HarmonyPatch(typeof(BackEndUserDataService), nameof(BackEndUserDataService.RequestTravelModeArkkRewards))]
    [CriticalPatch("오프라인 결과 화면 Arkk 보상 로컬 계산 및 FinishInitialize 완료 보장")]
    public static class BackEndUserDataService_RequestTravelModeArkkRewards_Patch
    {
        private static bool _rewardErrorLogged;

        public static bool Prefix(
            IPatternPlayer.IResultArgs? resultArgs,
            Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<IUserDataService.IArkkReward>> rewards)
        {
            if (!Core.BlockServerUpload) return true;
            Il2CppSystem.Collections.Generic.List<IUserDataService.IArkkReward>? list = null;
            try
            {
                if (resultArgs != null)
                {
                    var provider = new TravelArkkRewardProvider(resultArgs);
                    var enumerable = provider.GetRewards();
                    if (enumerable != null)
                        list = new Il2CppSystem.Collections.Generic.List<IUserDataService.IArkkReward>(enumerable);
                }
            }
            catch (Exception ex)
            {
                // Fall back to empty reward list if local reward provider fails on custom tracks.
                // 전에는 이유 없이 삼켜, 업데이트로 보상 계산기가 바뀌어 공식 곡 보상까지 0이 돼도 로그에 남지 않았다(v2.8.2).
                Core.WarnOnce(ref _rewardErrorLogged, "[OfflineBypass] 로컬 Arkk 보상 계산 실패(빈 보상으로 결과 화면 진행)", ex);
            }
            list ??= new Il2CppSystem.Collections.Generic.List<IUserDataService.IArkkReward>();
            rewards?.Invoke(list);
            return false;
        }
    }

    // RVA 0x57FAB0, ICF=1
    [HarmonyPatch(typeof(BackEndUserDataService), nameof(BackEndUserDataService.RequestStartLicenseTest))]
    public static class BackEndUserDataService_RequestStartLicenseTest_Patch
    {
        public static bool Prefix(Il2CppSystem.Action success)
        {
            if (!Core.BlockServerUpload) return true;
            success?.Invoke();
            return false;
        }
    }

    // =========================================================================
    // 4. Renewal BackEndShopService & BackEndRankingService
    // =========================================================================

    // RVA 0x57EDB0, ICF=1
    [HarmonyPatch(typeof(BackEndShopService), nameof(BackEndShopService.RequestItemPurchase))]
    public static class BackEndShopService_RequestItemPurchase_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> success)
        {
            if (!Core.BlockServerUpload) return true;
            success?.Invoke(true);
            return false;
        }
    }

    // RVA 0x561390, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.GetHighScoreList))]
    public static class BackEndRankingService_GetHighScoreList_Patch
    {
        public static bool Prefix(
            Il2CppSystem.Action<
                Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>,
                Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>> callback)
        {
            if (!Core.BlockServerUpload) return true;
            var empty1 = new Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>();
            var empty2 = new Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>();
            callback?.Invoke(empty1, empty2);
            return false;
        }
    }

    // RVA 0x561590, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.GetRankingList))]
    public static class BackEndRankingService_GetRankingList_Patch
    {
        public static bool Prefix(
            TravelRankingKey key,
            TravelRankingListKind kind,
            Il2CppSystem.Action<TravelRankingQueryResult> callback)
        {
            if (!Core.BlockServerUpload) return true;
            var empty = new Il2CppSystem.Collections.Generic.List<IRankingService.IRankingData>();
            var queryResult = new TravelRankingQueryResult(
                key,
                kind,
                TravelRankingQueryStatus.Success,
                empty,
                0,
                true,
                true,
                "offline");
            callback?.Invoke(queryResult);
            return false;
        }
    }

    // RVA 0x577840, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService.TravelRankingReadRequest), nameof(BackEndRankingService.TravelRankingReadRequest.Start))]
    public static class BackEndRankingService_TravelRankingReadRequest_Start_Patch
    {
        public static bool Prefix() => !Core.BlockServerUpload;
    }

    // RVA 0x5623E0, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.PostHighScoreData))]
    public static class BackEndRankingService_PostHighScoreData_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<int> getBestScore)
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] 최고 점수 업로드(PostHighScoreData) 차단 -> 1위로 처리");
            getBestScore?.Invoke(1);
            return false;
        }
    }

    // RVA 0x562730, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.SubmitTravelHighScore))]
    [CriticalPatch("리뉴얼 Travel 점수 BACKND 서버 업로드 차단")]
    public static class BackEndRankingService_SubmitTravelHighScore_Patch
    {
        public static bool Prefix(TravelRankingCandidate candidate, Il2CppSystem.Action<TravelRankingSubmitResult> callback)
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] Travel 최고 점수 제출(SubmitTravelHighScore) 차단 -> 로컬 성공 처리");
            int score = candidate != null ? candidate.Score : 0;
            callback?.Invoke(new TravelRankingSubmitResult(TravelRankingSubmitStatus.Confirmed, score, "offline"));
            return false;
        }
    }

    // RVA 0x585C50, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService.TravelHighScoreRequest), nameof(BackEndRankingService.TravelHighScoreRequest.Start))]
    [CriticalPatch("리뉴얼 TravelHighScoreRequest BACKND 서버 업로드 차단")]
    public static class BackEndRankingService_TravelHighScoreRequest_Start_Patch
    {
        public static bool Prefix()
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] TravelHighScoreRequest의 BACKND 서버 업로드 차단");
            return false;
        }
    }

    // RVA 0x561660, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.GetUserLicenseLevel))]
    public static class BackEndRankingService_GetUserLicenseLevel_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<IRankingService.ILicenseLevel> callback)
        {
            if (!Core.BlockServerUpload) return true;
            var level = new BackEndRankingService.LicenseLevel
            {
                SolarLevel = DefaultLicenseLevel,
                LunarLevel = DefaultLicenseLevel,
            };
            callback?.Invoke(level.Cast<IRankingService.ILicenseLevel>());
            return false;
        }
    }

    // RVA 0x561C00, ICF=1
    [HarmonyPatch(typeof(BackEndRankingService), nameof(BackEndRankingService.PostClearLicense))]
    public static class BackEndRankingService_PostClearLicense_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<long> getUpdatedTimeStamp)
        {
            if (!Core.BlockServerUpload) return true;
            getUpdatedTimeStamp?.Invoke(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            return false;
        }
    }

    // =========================================================================
    // 5. Renewal ModeSelect Version Check, Popups, UnitySession & Steam Guard
    // =========================================================================

    /// <summary>
    /// UpdateCheckController.Initialize (RVA 0x53F1A0, ICF=1):
    /// On ModeSelect entry, original sets VersionCheckPass = false and opens UpdateCheckPopup,
    /// which calls Web.Request.FetchServer and blocks ModeSelect with NeedClientUpdatePopup
    /// if the server is unreachable.
    /// </summary>
    [HarmonyPatch(typeof(UpdateCheckController), nameof(UpdateCheckController.Initialize))]
    [CriticalPatch("오프라인 모드 선택 진입 시 서버 버전 체크 팝업 차단")]
    public static class UpdateCheckController_Initialize_Patch
    {
        public static bool Prefix(UpdateCheckController __instance)
        {
            if (!Core.BlockServerUpload) return true;
            UpdateCheckController._firstCheck = true;
            UpdateCheckController._passed = true;
            if (__instance != null) __instance.VersionCheckPass = true;
            Core.DebugLog("[OfflineBypass] 모드 선택 화면 버전 확인 건너뜀 (VersionCheckPass=true)");
            return false;
        }
    }

    // RVA 0x49A830, ICF=1
    [HarmonyPatch(typeof(UpdateCheckPopup), nameof(UpdateCheckPopup.OpenPopup))]
    public static class UpdateCheckPopup_OpenPopup_Patch
    {
        public static bool Prefix(UpdateCheckPopup __instance)
        {
            if (!Core.BlockServerUpload) return true;
            UpdateCheckController._firstCheck = true;
            UpdateCheckController._passed = true;
            if (__instance != null)
            {
                __instance.OnNeedUpdate?.Invoke(false);
                __instance.Close();
            }
            return false;
        }
    }

    // RVA 0x491C10, ICF=1
    [HarmonyPatch(typeof(ServerMaintenanceNotice), nameof(ServerMaintenanceNotice.Show), new Type[] { typeof(string) })]
    public static class ServerMaintenanceNotice_Show_Patch
    {
        public static bool Prefix(string language)
        {
            if (!Core.SuppressMaintenancePopup) return true;
            Melon<Core>.Logger.Msg($"[OfflineBypass] 서버 점검 안내 팝업 숨김 (언어: {language})");
            return false;
        }
    }

    // RVA 0x579BA0, ICF=1
    [HarmonyPatch(typeof(UnitySessionLegacyConnector), nameof(UnitySessionLegacyConnector.Connect))]
    public static class UnitySessionLegacyConnector_Connect_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> resultCallback)
        {
            if (!Core.BlockServerUpload) return true;
            resultCallback?.Invoke(false);
            return false;
        }
    }

    // RVA 0x57A510, ICF=1 (typo-tolerant: ReqeustSessionPlayingCount / RequestSessionPlayingCount)
    [HarmonyPatch]
    public static class UnitySessionLegacyConnector_ReqeustSessionPlayingCount_Patch
    {
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolveMethod(typeof(UnitySessionLegacyConnector), new[] { typeof(Il2CppSystem.Action<int>) }, "ReqeustSessionPlayingCount", "RequestSessionPlayingCount");

        public static bool Prefix(Il2CppSystem.Action<int> callback)
        {
            if (!Core.BlockServerUpload) return true;
            callback?.Invoke(0);
            return false;
        }
    }

    // ── UnitySession (멀티 세션) 커넥터 없음 대응 ─────────────────────────────
    // 오프라인 부팅은 BACKND 초기화를 건너뛰므로 Backend 내부 정적 상태가 null이고,
    // UnitySessionModule.<WaitInitialize>에서 BackEndChatServer.Initialize →
    // Backend.GetBackndChatSettings가 NRE로 죽는다. 그 뒤의 UnitySessionModule.Initialize
    // (IConnector 등 제공자 등록)가 실행되지 않아 GetProvider<IConnector>()가 null.

    /// <summary>
    /// BackEndChatServer.Initialize (RVA 0x55C9D0, ICF=1): BACKND ChatClient를 만드는 함수.
    /// 오프라인에서는 건너뛰어 UnitySessionModule.<WaitInitialize>가 다음 단계인
    /// UnitySessionModule.Initialize까지 가게 한다. 거기서 chatServer 자신이 IConnector로,
    /// BackEnd.* 제공자/송신자(생성자는 chatServer 참조만 저장)가 등록됨.
    /// _client/_lobbySession/_playSession이 null로 남아도 안전함(디스어셈블 확인):
    /// get_IsConnect = _lobbySession != null &amp;&amp; _useUnitySession → false, Update는 _client null 검사,
    /// ExitSessionSender.Exit는 _playSession null이면 아무것도 안 함.
    /// 이게 없으면 곡 종료 콜백 SixtarGlobal.&lt;&gt;c.&lt;GotoPlayScene&gt;b__54_2가
    /// UnitySessionModule.Instance.ExitSender(null)에서 NRE → 결과 화면으로 안 넘어감.
    /// </summary>
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.Initialize))]
    [CriticalPatch("오프라인에서 곡이 시작되지 않거나 결과 화면으로 넘어가지 않음 (UnitySession 커넥터 없음)")]
    public static class BackEndChatServer_Initialize_Patch
    {
        public static bool Prefix()
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] BACKND 채팅 서버 초기화 건너뜀 (세션 모듈은 미연결 상태로 등록)");
            return false;
        }
    }

    // UnitySession 로비/플레이 입장 시 _client가 null이면 BackEndChatServer.Connect*가 NRE를 일으키므로 차단한다.

    // RVA 0x55C640, ICF=1
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.Connect))]
    public static class BackEndChatServer_Connect_Patch
    {
        public static bool Prefix(BackEndChatServer? __instance)
        {
            if (!Core.BlockServerUpload || (__instance != null && __instance._client != null)) return true;
            Core.DebugLog("[OfflineBypass] BackEndChatServer._client 없음 — Connect 건너뜀");
            return false;
        }
    }

    // RVA 0x55C0F0, ICF=1
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.ConnectLobby))]
    public static class BackEndChatServer_ConnectLobby_Patch
    {
        public static bool Prefix(BackEndChatServer? __instance)
        {
            if (!Core.BlockServerUpload || (__instance != null && __instance._client != null)) return true;
            Core.DebugLog("[OfflineBypass] BackEndChatServer._client 없음 — ConnectLobby 건너뜀");
            return false;
        }
    }

    // RVA 0x55C370, ICF=1
    [HarmonyPatch(typeof(BackEndChatServer), nameof(BackEndChatServer.ConnectPlay))]
    public static class BackEndChatServer_ConnectPlay_Patch
    {
        public static bool Prefix(BackEndChatServer? __instance)
        {
            if (!Core.BlockServerUpload || (__instance != null && __instance._client != null)) return true;
            Core.DebugLog("[OfflineBypass] BackEndChatServer._client 없음 — ConnectPlay 건너뜀");
            return false;
        }
    }

    // 아래 두 훅은 위 훅이 있으면 커넥터가 항상 있어 원본을 그대로 실행한다(안전망).

    /// <summary>
    /// UnitySessionModule.get_IsConnect (RVA 0x601820, ICF=1): 원본은
    /// <c>(_sessionConnector ??= GetProvider&lt;IConnector&gt;()).IsConnect</c>라 커넥터가 없으면 NRE.
    /// SixtarGlobal.GotoPlayScene과 TravelPatternPlayer.RegisterPlayModeProcessor(PlayManager.Start 안)가
    /// 이걸 불러서, 플레이 씬 초기화가 중간에 끊겨 곡이 시작되지 않았음. 커넥터가 없으면 false
    /// (= 원래 게임의 미연결 솔로 플레이 경로).
    /// </summary>
    [HarmonyPatch(typeof(Il2CppSixtarGate.UnitySession.UnitySessionModule), nameof(Il2CppSixtarGate.UnitySession.UnitySessionModule.IsConnect), MethodType.Getter)]
    public static class UnitySessionModule_IsConnect_Patch
    {
        private static bool _errorLogged;

        public static bool Prefix(Il2CppSixtarGate.UnitySession.UnitySessionModule __instance, ref bool __result)
        {
            try
            {
                if (__instance != null && __instance.Connector != null) return true;
            }
            catch (Exception ex)
            {
                // 커넥터 조회(GetProvider)가 던지면 원본도 같은 조회에서 던진다: 미연결 솔로 플레이로 답한다(v2.8.2).
                Core.WarnOnce(ref _errorLogged, "[OfflineBypass] 세션 커넥터 조회 실패(미연결로 처리)", ex);
            }
            __result = false;
            return false;
        }
    }

    /// <summary>
    /// Ingame.UnitySessionProcessor.InitailizeViewItem (RVA 0x622780, ICF=1): 원본은
    /// <c>if (module.Connector.IsConnect) { 세션 UI 구성 } else Destroy(gameObject)</c>.
    /// Renewal_Play 씬 로드 콜백에서 커넥터 null로 NRE → 커넥터가 없으면 미연결 분기와 같게 Destroy.
    /// </summary>
    [HarmonyPatch]
    public static class UnitySessionProcessor_InitailizeViewItem_Patch
    {
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolveMethod(typeof(Il2CppSixtarGate.UnitySession.Ingame.UnitySessionProcessor), new[] { typeof(Il2CppSixtarGate.UnitySession.UnitySessionModule) }, "InitailizeViewItem", "InitializeViewItem");

        private static bool _errorLogged;

        public static bool Prefix(Il2CppSixtarGate.UnitySession.Ingame.UnitySessionProcessor __instance, Il2CppSixtarGate.UnitySession.UnitySessionModule module)
        {
            try
            {
                if (module != null && module.Connector != null) return true;
                if (__instance != null) UnityEngine.Object.Destroy(__instance.gameObject);
                Core.DebugLog("[OfflineBypass] 세션 커넥터가 없어 인게임 세션 UI 제거 (솔로 플레이)");
            }
            catch (Exception ex)
            {
                // 원본은 커넥터가 없으면 NRE로 Renewal_Play 씬 로드 콜백을 끊는다: 예외가 나도 원본으로 넘기지 않는다(v2.8.2).
                Core.WarnOnce(ref _errorLogged, "[OfflineBypass] 인게임 세션 UI 정리 실패(솔로 플레이로 계속)", ex);
                // 커넥터 조회에서 던졌으면 미연결 분기처럼 UI를 지운다(남은 UI가 다음 프레임에 커넥터를 다시 찾지 않게).
                try { if (__instance != null) UnityEngine.Object.Destroy(__instance.gameObject); }
                catch (Exception destroyEx) { Core.DebugLog($"[OfflineBypass] 세션 UI 제거 재시도 실패: {destroyEx.Message}"); }
            }
            return false;
        }
    }

    /// <summary>
    /// ClientDataProvider.InitializeModule (RVA 0x79B930, ICF=1):
    /// If Steam is not running, SteamClient.Init(1802720, true) throws an exception before
    /// SixtarUser is registered and before HasInitialized is set to true. The finalizer
    /// catches that failure and falls back to InitializeUnityEditor() (RVA 0x79BDB0), which
    /// creates a local SixtarUser and sets HasInitialized = true.
    /// </summary>
    [HarmonyPatch(typeof(ClientDataProvider), nameof(ClientDataProvider.InitializeModule))]
    [CriticalPatch("Steam 미실행 시 오프라인 기본 프로필 폴백으로 부팅 정지 방지")]
    public static class ClientDataProvider_InitializeModule_Patch
    {
        public static Exception? Finalizer(ClientDataProvider? __instance, Exception? __exception)
        {
            if (__exception == null) return null;
            if (__instance == null) return null;
            try
            {
                Melon<Core>.Logger.Warning($"[OfflineBypass] Steam 클라이언트 초기화 실패 ({__exception.Message}), 오프라인 기본 프로필로 대체");
                __instance.InitializeUnityEditor();
            }
            catch (Exception fallbackEx)
            {
                Melon<Core>.Logger.Error($"[OfflineBypass] 오프라인 프로필 대체 중 오류: {fallbackEx.Message}");
                try { __instance.HasInitialized = true; }
                catch (Exception ex2) { Core.DebugLog($"[OfflineBypass] HasInitialized 설정 실패: {ex2.Message}"); }
            }
            return null;
        }
    }

    // Steam 미실행(SteamClient.IsValid == false) 시 Steamworks 클라우드/언어/DLC/종료 요청 방어
    // PlayRecordModule, OptionFileSystem, FlagFileSystem, TableFileSystem, SteamTravelRankingStorage가 SteamRemoteStorage.Internal
    // null 역참조로 크래시하지 않도록 {GameDir}\UserData\SixtarGateMod.OfflineSave\ 로컬 파일로 리디렉션한다(경로·이름 규칙은
    // Managers/OfflineSaveStore.cs). 게임이 직접 부르는 SteamRemoteStorage 멤버는 이 네 개와 FSForSteam의 Files·Quota*
    // (DeleteAllCloudFiles·저장 용량 표시, Steam 없으면 원본이 예외로 끝나 아무것도 지우지 않음)뿐이다(빌드 26945073 호출 검색).

    // RVA 0x95B4B0, ICF=1
    [HarmonyPatch(typeof(SteamRemoteStorage), nameof(SteamRemoteStorage.FileExists), new Type[] { typeof(string) })]
    public static class SteamRemoteStorage_FileExists_Patch
    {
        public static bool Prefix(string filename, ref bool __result)
        {
            if (IsSteamValid()) return true;
            AnnounceOfflineSave();
            try { __result = OfflineSaveStore.Exists(OfflineSaveDir, LegacyOfflineSaveDir, filename); }
            catch (Exception ex)
            {
                __result = false;
                Melon<Core>.Logger.Warning($"[OfflineBypass] 로컬 오프라인 세이브 확인 실패 ({filename}): {ex.Message}");
            }
            return false;
        }
    }

    // RVA 0x95B570, ICF=1
    [HarmonyPatch(typeof(SteamRemoteStorage), nameof(SteamRemoteStorage.FileRead), new Type[] { typeof(string) })]
    public static class SteamRemoteStorage_FileRead_Patch
    {
        public static bool Prefix(string filename, ref Il2CppStructArray<byte>? __result)
        {
            if (IsSteamValid()) return true;
            AnnounceOfflineSave();
            __result = null;
            try
            {
                byte[]? bytes = OfflineSaveStore.Read(OfflineSaveDir, LegacyOfflineSaveDir, filename);
                if (bytes != null) __result = new Il2CppStructArray<byte>(bytes);
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Warning($"[OfflineBypass] 로컬 오프라인 세이브 읽기 실패 ({filename}): {ex.Message}");
            }
            return false;
        }
    }

    // RVA 0x95B830, ICF=1
    [HarmonyPatch(typeof(SteamRemoteStorage), nameof(SteamRemoteStorage.FileWrite), new Type[] { typeof(string), typeof(Il2CppStructArray<byte>) })]
    public static class SteamRemoteStorage_FileWrite_Patch
    {
        public static bool Prefix(string filename, Il2CppStructArray<byte>? data, ref bool __result)
        {
            if (IsSteamValid()) return true;
            AnnounceOfflineSave();
            try
            {
                // 전에는 IL2CPP 배열을 인덱서로 한 바이트씩 읽었다(바이트마다 Span 생성·길이 조회). 한 번에 복사한다.
                byte[] bytes = data == null ? Array.Empty<byte>() : data.AsSpan().ToArray();
                __result = OfflineSaveStore.Write(OfflineSaveDir, filename, bytes);
                if (!__result)
                    Melon<Core>.Logger.Warning($"[OfflineBypass] 쓸 수 없는 Steam Cloud 파일 이름이라 로컬 저장 건너뜀: '{filename}'");
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Warning($"[OfflineBypass] 로컬 오프라인 세이브 쓰기 실패 ({filename}): {ex.Message}");
                __result = false;
            }
            return false;
        }
    }

    // RVA 0x95B3F0, ICF=1
    [HarmonyPatch(typeof(SteamRemoteStorage), nameof(SteamRemoteStorage.FileDelete), new Type[] { typeof(string) })]
    public static class SteamRemoteStorage_FileDelete_Patch
    {
        public static bool Prefix(string filename, ref bool __result)
        {
            if (IsSteamValid()) return true;
            AnnounceOfflineSave();
            try { __result = OfflineSaveStore.Delete(OfflineSaveDir, LegacyOfflineSaveDir, filename); }
            catch (Exception ex)
            {
                __result = false;
                Melon<Core>.Logger.Warning($"[OfflineBypass] 로컬 오프라인 세이브 삭제 실패 ({filename}): {ex.Message}");
            }
            return false;
        }
    }

    // RVA 0x95E920, ICF=1 — 게임(DefaultBootLoader.GetSystemLanguage·SetFirstUserOption, ManagerBoot.Start)은 이 값을
    // "koreana"/"japanese"와만 비교한다. 전에는 Steam이 없으면 늘 "english"라 한국어 PC의 첫 부팅 언어가 영어로 잡혔다(v2.6.2).
    [HarmonyPatch(typeof(SteamUtils), nameof(SteamUtils.SteamUILanguage), MethodType.Getter)]
    public static class SteamUtils_SteamUILanguage_Patch
    {
        public static bool Prefix(ref string __result)
        {
            if (IsSteamValid()) return true;
            int langId = 0;
            try { if (OperatingSystem.IsWindows()) langId = GetUserDefaultUILanguage(); }
            catch (Exception) { } // kernel32를 못 부르면 문화권 이름으로(MelonLoader에서는 고정 문화권이라 "english")
            __result = OfflineSaveStore.SteamLanguageFor(System.Globalization.CultureInfo.CurrentUICulture.Name, langId);
            return false;
        }

        // OS 표시 언어(LANGID). MelonLoader .NET은 세계화 고정 모드라 CultureInfo로는 알 수 없다(v2.7.7).
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern ushort GetUserDefaultUILanguage();
    }

    // RVA 0x9556C0, ICF=1
    [HarmonyPatch(typeof(SteamApps), nameof(SteamApps.IsDlcInstalled), new Type[] { typeof(AppId) })]
    public static class SteamApps_IsDlcInstalled_Patch
    {
        public static bool Prefix(ref bool __result)
        {
            if (Core.UnlockAllTracks) { __result = true; return false; }
            if (!IsSteamValid()) { __result = false; return false; }
            return true;
        }
    }

    // RVA 0x598A90, ICF=1 — Steam 미초기화 시 FSForSteam이 Util.RequestApplicationQuit()를 부르는 것을 방지
    [HarmonyPatch(typeof(FSForSteam), nameof(FSForSteam.InitializeSteamWorks))]
    public static class FSForSteam_InitializeSteamWorks_Patch
    {
        public static bool Prefix(FSForSteam? __instance)
        {
            if (!Core.BlockServerUpload || IsSteamValid()) return true;
            if (__instance != null) __instance.isInitialized = true;
            Core.DebugLog("[OfflineBypass] Steam 미실행 — FSForSteam.InitializeSteamWorks 건너뜀");
            return false;
        }
    }

    // RVA 0x7995A0, ICF=1 — swallow Steamworks exceptions when Steam is closed
    [HarmonyPatch(typeof(AchievementModule), nameof(AchievementModule.InitializeModule))]
    public static class AchievementModule_InitializeModule_Patch
    {
        public static Exception? Finalizer(AchievementModule? __instance, Exception? __exception)
        {
            if (__exception == null) return null;
            if (__instance != null) __instance.HasInitialized = true;
            return null;
        }
    }

    // RVA 0x798930, ICF=1
    [HarmonyPatch(typeof(AchievementModule), nameof(AchievementModule.ContainsAchievement))]
    public static class AchievementModule_ContainsAchievement_Patch
    {
        public static Exception? Finalizer(Exception? __exception, ref bool __result)
        {
            if (__exception == null) return null;
            __result = false;
            return null;
        }
    }

    // RVA 0x799870, ICF=1 (typo-tolerant: UnlockReqeustAchievement / UnlockRequestAchievement)
    [HarmonyPatch]
    public static class AchievementModule_UnlockReqeustAchievement_Patch
    {
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolveMethod(typeof(AchievementModule), new[] { typeof(string) }, "UnlockReqeustAchievement", "UnlockRequestAchievement");

        public static Exception? Finalizer(Exception? __exception) => null;
    }

    // =========================================================================
    // 6. Legacy Pipeline Ported from sxtg2 saver test
    //    (ManagerWebRequest, UpdateChecker, UserAccountModule, ItemHelper)
    // =========================================================================

    // RVA 0x59D560, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.CommonErrorAction))]
    public static class ManagerWebRequest_CommonErrorAction_Patch
    {
        public static bool Prefix(ref Il2CppSystem.Collections.IEnumerator __result)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                var popup = ManagerPopup.Instance;
                if (popup != null)
                {
                    popup.HidePopupOverlay();
                    popup.CloseAllPopup();
                }
            }
            catch (Exception ex) { Core.DebugLog($"[OfflineBypass] 팝업 정리 건너뜀: {ex.Message}"); }
            __result = new Il2CppSystem.Collections.ArrayList().GetEnumerator();
            return false;
        }
    }

    // RVA 0x59D5F0, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.FetchServer), new Type[] { typeof(Il2CppSystem.Action<bool>) })]
    public static class ManagerWebRequest_FetchServer_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(true);
            return false;
        }
    }

    // RVA 0x59E570, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetUnlockData))]
    public static class ManagerWebRequest_GetUnlockData_Patch
    {
        public static bool Prefix()
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                var helper = ItemHelper.Instance;
                if (helper != null)
                    helper.InitializeUnlockData(new Il2CppSystem.Collections.Generic.List<string>());
            }
            catch (Exception ex) { Core.DebugLog($"[OfflineBypass] 레거시 해금 초기화 건너뜀: {ex.Message}"); }
            return false;
        }
    }

    // RVA 0x59EC40, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.RefreshRequest))]
    public static class ManagerWebRequest_RefreshRequest_Patch
    {
        public static bool Prefix() => !Core.BlockServerUpload;
    }

    // RVA 0x59EF80, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.RequestItemUnlock), new Type[] { typeof(string), typeof(Il2CppSystem.Action<bool>) })]
    public static class ManagerWebRequest_RequestItemUnlock_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(true);
            return false;
        }
    }

    // RVA 0x59E690, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetUserArkk), new Type[] { typeof(Il2CppSystem.Action<int>) })]
    public static class ManagerWebRequest_GetUserArkk_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<int> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(DefaultOfflineArkk);
            return false;
        }
    }

    // RVA 0x59D430, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.CheckServerConnection), new Type[] { typeof(string), typeof(Il2CppSystem.Action<bool>) })]
    public static class ManagerWebRequest_CheckServerConnection_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<bool> onFinish)
        {
            if (!Core.BlockServerUpload) return true;
            onFinish?.Invoke(true);
            return false;
        }
    }

    // RVA 0x59E060, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetRemoteVersion), new Type[] { typeof(string), typeof(Il2CppSystem.Action<int>) })]
    public static class ManagerWebRequest_GetRemoteVersion_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<int> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(207);
            return false;
        }
    }

    // RVA 0x59D770, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetAttendanceEventTable), new Type[] { typeof(Il2CppSystem.Action) })]
    public static class ManagerWebRequest_GetAttendanceEventTable_Patch
    {
        public static bool Prefix(Il2CppSystem.Action _onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            _onComplete?.Invoke();
            return false;
        }
    }

    // RVA 0x59DA40, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetAttendanceReward), new Type[] { typeof(Il2CppSystem.Action<AttendanceReward>) })]
    public static class ManagerWebRequest_GetAttendanceReward_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<AttendanceReward> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(new AttendanceReward { gotReward = false, atdCount = 0, atdTime = 0 });
            return false;
        }
    }

    // RVA 0x59DD80, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetNewsList), new Type[] { typeof(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<NewsInfo>>), typeof(Il2CppSystem.Action) })]
    public static class ManagerWebRequest_GetNewsList_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<NewsInfo>> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(new Il2CppSystem.Collections.Generic.List<NewsInfo>());
            return false;
        }
    }

    // RVA 0x59E800, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetUserLicenseLevel), new Type[] { typeof(Il2CppSystem.Action<LicenseLevel>) })]
    public static class ManagerWebRequest_GetUserLicenseLevel_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<LicenseLevel> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(new LicenseLevel());
            return false;
        }
    }

    // RVA 0x59E1A0, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetUnityQuestProcess), new Type[] { typeof(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<NoticeInfo>>) })]
    public static class ManagerWebRequest_GetUnityQuestProcess_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<NoticeInfo>> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(new Il2CppSystem.Collections.Generic.List<NoticeInfo>());
            return false;
        }
    }

    // RVA 0x59E440, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetUnityQuestServer), new Type[] { typeof(Il2CppSystem.Action<URLPort>) })]
    public static class ManagerWebRequest_GetUnityQuestServer_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<URLPort> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(new URLPort { url = "127.0.0.1", port = 0 });
            return false;
        }
    }

    // RVA 0x59F690, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.RequestTravelModeArkkRewards), new Type[] { typeof(PlayResult), typeof(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<ArkkReward>>) })]
    public static class ManagerWebRequest_RequestTravelModeArkkRewards_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<Il2CppSystem.Collections.Generic.List<ArkkReward>> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            onComplete?.Invoke(new Il2CppSystem.Collections.Generic.List<ArkkReward>());
            return false;
        }
    }

    // RVA 0x59E970, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.PostHighScoreData), new Type[] { typeof(PlayResult), typeof(Il2CppSystem.Action<int>) })]
    public static class ManagerWebRequest_PostHighScoreData_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<int> onComplete)
        {
            if (!Core.BlockServerUpload) return true;
            Core.DebugLog("[OfflineBypass] 구버전 최고 점수 전송(ManagerWebRequest.PostHighScoreData) 차단");
            onComplete?.Invoke(1);
            return false;
        }
    }

    // RVA 0x59DC80, ICF=1
    [HarmonyPatch(typeof(ManagerWebRequest), nameof(ManagerWebRequest.GetHighScoreList), new Type[] { typeof(TrackWithLevel), typeof(Il2CppSystem.Action<ScoreList>) })]
    public static class ManagerWebRequest_GetHighScoreList_Patch
    {
        public static bool Prefix(Il2CppSystem.Action<ScoreList> callback)
        {
            if (!Core.BlockServerUpload) return true;
            callback?.Invoke(new ScoreList());
            return false;
        }
    }

    // RVA 0x70A1F0, ICF=1
    [HarmonyPatch(typeof(UpdateChecker), nameof(UpdateChecker.Check), new Type[] { typeof(Il2CppSystem.Action), typeof(Il2CppSystem.Action) })]
    public static class UpdateChecker_Check_Patch
    {
        public static bool Prefix(UpdateChecker __instance, Il2CppSystem.Action onLatestVersion)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                if (__instance != null)
                {
                    __instance.checkedFlag = true;
                    if (__instance.gameObject != null)
                        __instance.gameObject.SetActive(false);
                }
                var ua = UserAccountModule.Instance;
                if (ua != null)
                    ua.runtimeCheck = new RuntimeCheck { isUpdateChecked = true };
            }
            catch (Exception ex) { Core.DebugLog($"[OfflineBypass] 레거시 버전 확인 정리 건너뜀: {ex.Message}"); }
            onLatestVersion?.Invoke();
            return false;
        }
    }

    // RVA 0x5B2440, ICF=1
    [HarmonyPatch(typeof(UserAccountModule), nameof(UserAccountModule.CheckTutorial))]
    public static class UserAccountModule_CheckTutorial_Patch
    {
        public static bool Prefix(ref bool __result)
        {
            if (!Core.BlockServerUpload) return true;
            __result = false;
            return false;
        }
    }

    // RVA 0x5B3080, ICF=1 — ported from sxtg2 saver test DataPatches.LoadFavoritesPatch
    [HarmonyPatch(typeof(UserAccountModule), nameof(UserAccountModule.LoadFavorites))]
    public static class UserAccountModule_LoadFavorites_Patch
    {
        public static Exception? Finalizer(Exception? __exception, ref SXGT_Favorites __result)
        {
            if (__exception == null && __result != null) return null;
            try { __result = new SXGT_Favorites(); }
            catch (Exception ex) { Core.DebugLog($"[OfflineBypass] 기본 즐겨찾기 생성 실패: {ex.Message}"); }
            return null;
        }
    }

    // RVA 0x59A390, ICF=1 — ported from sxtg2 saver test DataPatches.LoadUnlockCachePatch
    [HarmonyPatch(typeof(ItemHelper), nameof(ItemHelper.LoadUnlockCache))]
    public static class ItemHelper_LoadUnlockCache_Patch
    {
        public static bool Prefix(ref SXGT_UnlockCache __result)
        {
            if (!Core.UnlockAllTracks) return true;
            __result = new SXGT_UnlockCache
            {
                cachedHashList = new Il2CppSystem.Collections.Generic.List<string>()
            };
            return false;
        }
    }

    // RVA 0x5996D0, ICF=1 — ported from sxtg2 saver test DataPatches.SaveUnlockCachePatch
    [HarmonyPatch(typeof(ItemHelper), nameof(ItemHelper.CheckItemsUnlock))]
    public static class ItemHelper_CheckItemsUnlock_Patch
    {
        public static bool Prefix() => !Core.UnlockAllTracks;
    }

    // RVA 0x599CA0, ICF=1 — legacy ItemHelper ownership check
    [HarmonyPatch(typeof(ItemHelper), nameof(ItemHelper.CheckOwnedState), new Type[] { typeof(string) })]
    public static class ItemHelper_CheckOwnedState_String_Patch
    {
        public static bool Prefix(ref bool __result) => Unlock.Unlocked(ref __result);
    }

    // RVA 0x599DD0, ICF=1 — legacy ItemHelper ownership check
    [HarmonyPatch(typeof(ItemHelper), nameof(ItemHelper.CheckOwnedState), new Type[] { typeof(ICollectable) })]
    public static class ItemHelper_CheckOwnedState_Collectable_Patch
    {
        public static bool Prefix(ref bool __result) => Unlock.Unlocked(ref __result);
    }
}
