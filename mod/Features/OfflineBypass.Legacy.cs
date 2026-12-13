using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppInventory;
using Il2CppRhythmGame;
using Il2CppRhythmGame.LicenseTest;
using Il2CppRhythmGame.ModeSelect;
using Il2CppRhythmGame.SixtarServer;
using Il2CppSixtarGate;

namespace SixtarGateMod.Features;

public static partial class OfflineBypass
{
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
