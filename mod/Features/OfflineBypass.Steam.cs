using System;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSixtarGate;
using Il2CppSteamworks;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

public static partial class OfflineBypass
{
    // =========================================================================
    // 5b. Steam-Absent Offline Preservation (ClientDataProvider, Steamworks, Achievements)
    // =========================================================================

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
        private static bool _nullInstanceWarned;

        public static Exception? Finalizer(ClientDataProvider? __instance, Exception? __exception)
        {
            if (__exception == null) return null;
            try
            {
                if (__instance == null)
                {
                    Core.WarnOnce(ref _nullInstanceWarned, "[OfflineBypass] ClientDataProvider 인스턴스가 null이라 오프라인 프로필 대체를 건너뜀", __exception);
                    return null;
                }
                Melon<Core>.Logger.Warning($"[OfflineBypass] Steam 클라이언트 초기화 실패 ({__exception.Message}), 오프라인 기본 프로필로 대체");
                __instance.InitializeUnityEditor();
            }
            catch (Exception fallbackEx)
            {
                Melon<Core>.Logger.Error($"[OfflineBypass] 오프라인 프로필 대체 중 오류: {fallbackEx.Message}");
                try
                {
                    if (__instance != null) __instance.HasInitialized = true;
                }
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
        private static bool _warned;
        public static bool Prefix(FSForSteam? __instance)
        {
            if (IsSteamValid()) return true;
            try
            {
                if (__instance != null) __instance.isInitialized = true;
            }
            catch (Exception ex)
            {
                Core.WarnOnce(ref _warned, "[OfflineBypass] FSForSteam 초기화 플래그 설정 실패", ex);
            }
            Core.DebugLog("[OfflineBypass] Steam 미실행 — FSForSteam.InitializeSteamWorks 건너뜀");
            return false;
        }
    }

    // RVA 0x7995A0, ICF=1 — swallow Steamworks exceptions when Steam is closed
    [HarmonyPatch(typeof(AchievementModule), nameof(AchievementModule.InitializeModule))]
    public static class AchievementModule_InitializeModule_Patch
    {
        private static bool _flagWarned;
        private static bool _exWarned;
        public static Exception? Finalizer(AchievementModule? __instance, Exception? __exception)
        {
            if (__exception == null) return null;
            try
            {
                if (__instance != null) __instance.HasInitialized = true;
            }
            catch (Exception ex)
            {
                Core.WarnOnce(ref _flagWarned, "[OfflineBypass] AchievementModule 완료 플래그 설정 실패", ex);
            }
            if (IsSteamValid())
                Core.WarnOnce(ref _exWarned, "[OfflineBypass] AchievementModule 초기화 예외 삼킴", __exception);
            else
                Core.DebugLog($"[OfflineBypass] Steam 미실행 — AchievementModule 초기화 예외 삼킴: {__exception.GetType().Name}");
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
}
