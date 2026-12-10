using System;
using HarmonyLib;
using Il2Cpp;
using Il2CppSixtarGate;
using Il2CppSteamworks;

namespace SixtarGateMod.Features;

/// <summary>Client-side full track &amp; DLC unlock overrides.</summary>
public static class Unlock
{
    // GetItems Postfix 예외가 아이템 목록 구성으로 새지 않게(v2.7.5). 훅마다 따로 한 번씩 알린다(v2.10.6): 전에는 세 훅이
    // 한 플래그를 같이 써서, 업데이트로 둘 이상이 깨지면 먼저 실패한 것만 로그에 남고 나머지는 조용히 묻혔다.
    private static bool _getItemsErrorLogged;
    private static bool _hideTracksErrorLogged;
    private static bool _steamCheckErrorLogged;

    /// <summary>Shared prefix body: report "owned / unlocked" and skip the original check (also OfflineBypass's ItemHelper).</summary>
    internal static bool Unlocked(ref bool result)
    {
        if (!Core.UnlockAllTracks) return true;
        result = true;
        return false;
    }

    [HarmonyPatch(typeof(ItemUnlockChecker), nameof(ItemUnlockChecker.IsUnlocked), new Type[] { typeof(string) })]
    public static class ItemUnlockChecker_IsUnlocked_Patch { public static bool Prefix(ref bool __result) => Unlocked(ref __result); }

    // Skips the Steam DLC ownership check.
    [HarmonyPatch(typeof(ItemUnlockChecker), nameof(ItemUnlockChecker.IsDLCUnlocked), new Type[] { typeof(string) })]
    public static class ItemUnlockChecker_IsDLCUnlocked_Patch { public static bool Prefix(ref bool __result) => Unlocked(ref __result); }

    [HarmonyPatch(typeof(ItemProvideModule), nameof(ItemProvideModule.IsOwned), new Type[] { typeof(string) })]
    public static class ItemProvideModule_IsOwned_Patch { public static bool Prefix(ref bool __result) => Unlocked(ref __result); }

    // OfflineBypass가 빈 해금 목록을 주므로 "U" 외 CollectableType 아이템도 Owned 상태로 보정한다.
    // (SixtarItemData.get_IsOwned는 ICF=6이므로 패치 금지 — GetItems Postfix에서 직접 IsOwned 설정)
    // RVA 0x7B6C10, ICF=1
    [HarmonyPatch(typeof(ItemProvideModule), nameof(ItemProvideModule.GetItems), new Type[] { typeof(string) })]
    public static class ItemProvideModule_GetItems_Patch
    {
        public static void Postfix(Il2CppSystem.Collections.Generic.List<ISixtarItem>? __result)
        {
            try
            {
                if (!Core.UnlockAllTracks || __result == null) return;
                int count = __result.Count;
                for (int i = 0; i < count; i++)
                {
                    var data = __result[i]?.TryCast<ItemProvideModule.SixtarItemData>();
                    if (data != null && !data.IsOwned)
                        data.IsOwned = true;
                }
            }
            catch (Exception ex) { Core.WarnOnce(ref _getItemsErrorLogged, "[Unlock] 아이템 소유 보정 실패(게임 목록대로)", ex); }
        }
    }

    // RVA 0x7F58A0, ICF=1 — OfflineBypass 빈 해금 목록으로 숨김 곡이 전부 가려지는 것을 방지
    [HarmonyPatch(typeof(TrackLoader), nameof(TrackLoader.FindHideTracks), new Type[] { typeof(Il2CppSystem.Collections.Generic.List<string>) })]
    public static class TrackLoader_FindHideTracks_Patch
    {
        public static bool Prefix(TrackLoader? __instance)
        {
            if (!Core.UnlockAllTracks) return true;
            try
            {
                __instance?.HideTracks?.Clear();
                return false;
            }
            catch (Exception ex)
            {
                // 업데이트로 HideTracks를 못 비우면 게임 원래 숨김 판정대로(숨김 곡만 가려지고 나머지는 정상, v2.8.1).
                Core.WarnOnce(ref _hideTracksErrorLogged, "[Unlock] 숨김 곡 목록 비우기 실패(게임 숨김 판정대로)", ex);
                return true;
            }
        }
    }

    // RVA 0x595520, ICF=1 — Steam 미초기화 시 Util.RequestApplicationQuit() 호출 및 SteamApps 우회 방지
    [HarmonyPatch(typeof(ContentsCheckerForSteam), nameof(ContentsCheckerForSteam.IsContentOwned), new Type[] { typeof(int) })]
    public static class ContentsCheckerForSteam_IsContentOwned_Patch
    {
        public static bool Prefix(ref bool __result)
        {
            if (Core.UnlockAllTracks) { __result = true; return false; }
            try
            {
                if (!SteamClient.IsValid) { __result = false; return false; }
                return true;
            }
            catch (Exception ex)
            {
                // 여기서만은 원본으로 넘기지 않는다: 원본은 Steam이 준비되지 않으면 게임을 끈다(RequestApplicationQuit).
                // Steam 상태를 못 읽으면 "소유 안 함"으로 답해 게임은 계속 돈다(v2.8.1).
                Core.WarnOnce(ref _steamCheckErrorLogged, "[Unlock] Steam 상태 확인 실패(콘텐츠 미소유로 답함, 게임 종료 방지)", ex);
                __result = false;
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(Il2Cpp.TrackData), nameof(Il2Cpp.TrackData.IsOwned))]
    public static class Global_TrackData_IsOwned_Patch { public static bool Prefix(ref bool __result) => Unlocked(ref __result); }

    // Typed targets, not AccessTools.TypeByName: that scans every assembly and logs a yellow ReflectionTypeLoadException
    // warning for UnityEngine.CoreModule (LightProbesQueryDisposeJob) each time.
    [HarmonyPatch(typeof(TrackLoader.TrackData), nameof(TrackLoader.TrackData.IsOwned), MethodType.Getter)]
    public static class TrackLoader_TrackData_IsOwned_Patch { public static bool Prefix(ref bool __result) => Unlocked(ref __result); }
}
