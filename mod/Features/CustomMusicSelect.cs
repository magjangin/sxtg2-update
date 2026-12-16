using System;
using HarmonyLib;
using Il2CppSixtarGate;
using Il2CppSixtarGate.MusicSelect;
using MelonLoader;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// Music select fix for CUSTOM tracks: returning from the result screen lands on the played song.
/// </summary>
public static class CustomMusicSelect
{
    /// <summary>Track the player last confirmed in the CUSTOM tab (null after confirming an official track).</summary>
    public static string? LastCustomTrackId { get; set; }

    // SelectTrack stores the confirmed track in the "LastSelectedTrack" flag; LoadData later looks that ID up in
    // AllTracks (official tracks only), so a custom ID is never found and the list opens on its first song.
    [HarmonyPatch(typeof(TrackSelectController), nameof(TrackSelectController.SelectTrack))]
    public static class TrackSelectController_SelectTrack_Patch
    {
        private static bool _warned;
        public static void Postfix(TrackSelectController __instance)
        {
            try
            {
                if (__instance == null) return;
                var track = __instance.SelectedTrack;
                if (track == null) return;
                string? id = track.TrackID;
                bool isCustom = HwaScan.IsCustomTrackId(id) || CustomTrackManager.FindAlbum(id) != null;
                LastCustomTrackId = isCustom ? id : null;
            }
            catch (Exception ex)
            {
                Core.WarnOnce(ref _warned, "[MusicSelect] 커스텀 곡 선택 기록 실패", ex);
            }
        }
    }

    [HarmonyPatch(typeof(TrackSelectController), nameof(TrackSelectController.LoadData))]
    public static class TrackSelectController_LoadData_Patch
    {
        private static bool _warned;
        public static void Postfix(TrackSelectController __instance)
        {
            try
            {
                if (!Core.CustomPlayReady) return;
                string? id = LastCustomTrackId;
                if (string.IsNullOrEmpty(id) || __instance == null) return;

                var current = __instance.SelectedTrack;
                if (current != null && string.Equals(current.TrackID, id, StringComparison.OrdinalIgnoreCase)) return;

                var tracks = __instance.GetTracks(Core.CUSTOM_CATEGORY_NAME);
                if (tracks == null) return;
                int count = tracks.Count;
                for (int i = 0; i < count; i++)
                {
                    var t = tracks[i];
                    if (t == null || !string.Equals(t.TrackID, id, StringComparison.OrdinalIgnoreCase)) continue;
                    __instance.SelectedTrack = t;
                    if (ModConfig.DebugLog)
                        Core.DebugLog($"[MusicSelect] 마지막 커스텀 곡 위치 복원: '{t.DisplayName}'");
                    return;
                }
                LastCustomTrackId = null;
            }
            catch (Exception ex)
            {
                Core.WarnOnce(ref _warned, "[MusicSelect] 마지막 커스텀 곡 위치 복원 실패", ex);
            }
        }
    }
}
