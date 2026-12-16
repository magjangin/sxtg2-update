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
public static partial class OfflineBypass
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
            try
            {
                if (__instance == null) return false;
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
                try
                {
                    if (__instance != null)
                    {
                        __instance._init = true;
                        __instance.HasInitialized = true;
                        __instance.LicenseRecoveryState = LicenseRecoveryState.Ready;
                    }
                }
                catch (Exception ex2) { Core.DebugLog($"[OfflineBypass] 오프라인 완료 플래그 복구 실패: {ex2.Message}"); }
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
        private static bool _warned;
        public static bool Prefix(BackEndWebRequest __instance, Il2CppSystem.Action<Users> callback)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                var user = __instance != null ? EnsureOfflineUsers(__instance) : new Users();
                callback?.Invoke(user);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] LoadUserData 우회 실패", ex); }
            return false;
        }
    }

    // RVA 0x581A50, ICF=1
    [HarmonyPatch(typeof(BackEndWebRequest), nameof(BackEndWebRequest.UpdateUserData), new Type[] { typeof(Users), typeof(Il2CppSystem.Action) })]
    public static class BackEndWebRequest_UpdateUserData_Public_Patch
    {
        private static bool _warned;
        public static bool Prefix(BackEndWebRequest __instance, Users user, Il2CppSystem.Action completeCallback)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                if (__instance != null && user != null) __instance._userData = user;
                completeCallback?.Invoke();
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] UpdateUserData 우회 실패", ex); }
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
        private static bool _warned;
        public static bool Prefix(BackEndWebRequest __instance, Users profile, Il2CppSystem.Action<bool> complete)
        {
            if (!Core.BlockServerUpload) return true;
            try
            {
                if (__instance != null && profile != null) __instance._userData = profile;
                complete?.Invoke(true);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[OfflineBypass] SaveUserProfile 우회 실패", ex); }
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
}
