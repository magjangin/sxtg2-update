using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppSixtarGate.Play;
using MelonLoader;
using SixtarGateMod.Managers;
using UnityEngine;
using UnityEngine.Video;

namespace SixtarGateMod.Features;

/// <summary>
/// In-game BGA URL override. The game's BackgroundUIProcessor only supports VideoClip assets from
/// Track/{id} bundles and bails out of PlayBGA/PauseBGA/IsVideoPlayable whenever clip == null.
/// </summary>
public static class CustomBga
{
    // 지연 재생 코루틴(PlayAfter)이 일시정지/재초기화/재재생 뒤에도 깨어나 강제 재생하지 않도록 세대 번호로 무효화한다.
    private static int _playSeq;
    // 훅 예외는 게임 메서드로 새지 않게 가두고 첫 번만 경고(v2.7.4). 업데이트로 UI 필드·인터롭이 바뀌어도
    // 곡 선택 목록·플레이 화면이 끊기지 않고 게임 원래 동작으로 간다.
    private static bool _hookErrorLogged;

    internal static bool IsCustomBga(BackgroundUIProcessor p)
    {
        var album = CustomTrackManager.CurrentSelectedAlbum;
        return Core.IsCustomTrackActive && album != null && album.HasCustomBga && p != null && p.bgaPlayer != null;
    }

    private static bool IsCustomBgaPlayable(BackgroundUIProcessor p)
    {
        var album = CustomTrackManager.CurrentSelectedAlbum;
        if (!Core.IsCustomTrackActive || album == null || !album.HasCustomBga || p == null) return false;
        var player = p.bgaPlayer;
        return player != null && player.source == VideoSource.Url && !string.IsNullOrEmpty(player.url);
    }

    [HarmonyPatch(typeof(BackgroundUIProcessor), nameof(BackgroundUIProcessor.Initialize))]
    public static class BackgroundUIProcessor_Initialize_Patch
    {
        public static void Postfix(BackgroundUIProcessor __instance)
        {
            try
            {
                if (__instance == null) return;
                _playSeq++;
                CustomJackets.ApplyCurrentAlbumJacketDeferred(__instance.jacket, "Play.background jacket");
                if (IsCustomBga(__instance))
                    MediaOverrideManager.OverrideBGA(__instance.bgaPlayer, CustomTrackManager.CurrentSelectedAlbum!);
            }
            catch (Exception ex) { Core.WarnOnce(ref _hookErrorLogged, "[BGA] 커스텀 BGA 처리 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch]
    public static class BackgroundUIProcessor_VideoCallback_Patch
    {
        private static Func<Il2CppObjectBase, BackgroundUIProcessor?>? _getOwner;

        public static MethodBase? TargetMethod()
            => PatchResilience.FindClosureCallback(
                typeof(BackgroundUIProcessor), "_Initialize_b__", typeof(VideoClip), out _getOwner,
                accessedOwnerFieldName: "bgaPlayer");

        public static void Postfix(Il2CppObjectBase __instance)
        {
            try
            {
                var p = _getOwner?.Invoke(__instance);
                if (p != null && IsCustomBga(p))
                    MediaOverrideManager.OverrideBGA(p.bgaPlayer, CustomTrackManager.CurrentSelectedAlbum!);
            }
            catch (Exception ex) { Core.WarnOnce(ref _hookErrorLogged, "[BGA] 커스텀 BGA 처리 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch(typeof(BackgroundUIProcessor), nameof(BackgroundUIProcessor.IsVideoPlayable), MethodType.Getter)]
    public static class BackgroundUIProcessor_IsVideoPlayable_Patch
    {
        public static void Postfix(BackgroundUIProcessor __instance, ref bool __result)
        {
            try
            {
                if (!__result && IsCustomBgaPlayable(__instance)) __result = true;
            }
            catch (Exception ex) { Core.WarnOnce(ref _hookErrorLogged, "[BGA] 커스텀 BGA 처리 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch(typeof(BackgroundUIProcessor), nameof(BackgroundUIProcessor.PlayBGA))]
    public static class BackgroundUIProcessor_PlayBGA_Patch
    {
        public static bool Prefix(BackgroundUIProcessor __instance)
        {
            if (!Core.IsCustomTrackActive) return true;
            try
            {
                // 재생 가능 판정(bgaPlayer·source·url 읽기)도 IL2CPP 호출이라 try 안에서(v2.8.1).
                if (!IsCustomBgaPlayable(__instance)) return true;
                // Same as the original body minus the clip == null early return.
                __instance._isPlayStarted = true;
                if (__instance._isReservedPause)
                {
                    __instance._isReservedPause = false;
                    __instance._reservedDelayTime = Time.time - __instance._reservedPauseTime;
                    return false;
                }

                if (__instance.jacket != null)
                    __instance.jacket.gameObject.SetActive(false);

                float delay = __instance._reservedDelayTime;
                var player = __instance.bgaPlayer;
                int seq = ++_playSeq;
                if (float.IsFinite(delay) && delay > 0f)
                {
                    __instance._reservedDelayTime = 0f;
                    MelonCoroutines.Start(PlayAfter(player, delay, seq));
                }
                else
                {
                    player.Play();
                }
                if (ModConfig.DebugLog)
                    Core.DebugLog(string.Create(CultureInfo.InvariantCulture, $"[MediaOverride] 커스텀 BGA 재생: 준비됨={player.isPrepared}, 지연={delay:F2}초"));
                return false;
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Warning($"[MediaOverride] 커스텀 BGA 재생 실패(원본 실행으로 폴백): {ex.Message}");
                return true;
            }
        }

        private static System.Collections.IEnumerator PlayAfter(VideoPlayer player, float delay, int seq)
        {
            yield return new WaitForSeconds(delay);
            if (seq != _playSeq || !Core.IsCustomTrackActive) yield break;
            try
            {
                if (player != null && player.isActiveAndEnabled)
                    player.Play();
            }
            catch (Exception ex) { Core.WarnOnce(ref _hookErrorLogged, "[BGA] 커스텀 BGA 지연 재생 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch(typeof(BackgroundUIProcessor), nameof(BackgroundUIProcessor.PauseBGA))]
    public static class BackgroundUIProcessor_PauseBGA_Patch
    {
        public static bool Prefix(BackgroundUIProcessor __instance)
        {
            if (!Core.IsCustomTrackActive) return true;
            try
            {
                if (!IsCustomBgaPlayable(__instance)) return true;
                _playSeq++;
                if (!__instance._isPlayStarted)
                {
                    __instance._isReservedPause = true;
                    __instance._reservedPauseTime = Time.time;
                    return false;
                }
                __instance.bgaPlayer.Pause();
                return false;
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Warning($"[MediaOverride] 커스텀 BGA 일시정지 실패(원본 실행으로 폴백): {ex.Message}");
                return true;
            }
        }
    }
}
