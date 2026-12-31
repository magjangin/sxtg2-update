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
    // 영상이 노래보다 짧으면 먼저 끝난다. 그 뒤 일시정지를 풀면 게임이 PlayBGA를 다시 부르고, VideoPlayer.Play()는 끝난 영상을 처음부터
    // 다시 튼다. 재생을 시킨 플레이어와 일시정지 때 이미 끝나 있던 플레이어를 기억해 두고, 끝난 영상은 마지막 화면에 그대로 둔다(v2.13.3).
    // 다시 하기는 플레이 씬을 새로 읽어 Initialize부터 다시 오므로 거기서 지운다.
    private static IntPtr _startedPlayer;
    private static IntPtr _finishedPlayer;

    private static void StartPlayer(VideoPlayer player)
    {
        if (player == null || player.Pointer == IntPtr.Zero) return;
        _startedPlayer = player.Pointer;
        player.Play();
    }

    /// <summary>재생을 시켰고 준비도 끝났는데 멈춰 있다 = 되풀이하지 않는 영상이 스스로 끝났다(재생 버퍼 대기 중에는 isPlaying이 참으로 남는다).</summary>
    private static bool HasEnded(VideoPlayer player)
        => player != null && _startedPlayer != IntPtr.Zero && _startedPlayer == player.Pointer
            && player.isPrepared && !player.isLooping && !player.isPlaying;
    private static bool IsCustomBga(BackgroundUIProcessor p)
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
        private static bool _warned;
        public static void Postfix(BackgroundUIProcessor __instance)
        {
            try
            {
                if (__instance == null) return;
                _playSeq++;
                _startedPlayer = _finishedPlayer = IntPtr.Zero;
                CustomJackets.ApplyCurrentAlbumJacketDeferred(__instance.jacket, "Play.background jacket");
                if (IsCustomBga(__instance))
                    MediaOverrideManager.OverrideBGA(__instance.bgaPlayer, CustomTrackManager.CurrentSelectedAlbum!);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[BGA] Initialize 커스텀 BGA 처리 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch]
    public static class BackgroundUIProcessor_VideoCallback_Patch
    {
        private static bool _warned;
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
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[BGA] VideoCallback 커스텀 BGA 처리 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch(typeof(BackgroundUIProcessor), nameof(BackgroundUIProcessor.IsVideoPlayable), MethodType.Getter)]
    public static class BackgroundUIProcessor_IsVideoPlayable_Patch
    {
        private static bool _warned;
        public static void Postfix(BackgroundUIProcessor __instance, ref bool __result)
        {
            try
            {
                if (!__result && IsCustomBgaPlayable(__instance)) __result = true;
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[BGA] IsVideoPlayable 커스텀 BGA 처리 실패(게임 동작으로)", ex); }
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
                bool finished = _finishedPlayer != IntPtr.Zero && _finishedPlayer == player.Pointer;
                _finishedPlayer = IntPtr.Zero;
                if (finished)
                {
                    // 다음 일시정지에서도 '끝난 영상'으로 알아보도록 재생을 시킨 것으로 남겨 둔다
                    _startedPlayer = player.Pointer;
                    Core.DebugLog("[MediaOverride] 커스텀 BGA가 이미 끝나 있어 마지막 화면을 그대로 둠");
                    return false;
                }
                if (float.IsFinite(delay) && delay > 0f)
                {
                    __instance._reservedDelayTime = 0f;
                    MelonCoroutines.Start(PlayAfter(player, delay, seq));
                }
                else
                {
                    StartPlayer(player);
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

        private static bool _playAfterWarned;
        private static System.Collections.IEnumerator PlayAfter(VideoPlayer player, float delay, int seq)
        {
            yield return new WaitForSeconds(delay);
            if (seq != _playSeq || !Core.IsCustomTrackActive) yield break;
            try
            {
                if (player != null && player.isActiveAndEnabled)
                    StartPlayer(player);
            }
            catch (Exception ex) { Core.WarnOnce(ref _playAfterWarned, "[BGA] 커스텀 BGA 지연 재생 실패(게임 동작으로)", ex); }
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
                var player = __instance.bgaPlayer;
                if (player == null || player.Pointer == IntPtr.Zero) return true;
                _finishedPlayer = HasEnded(player) ? player.Pointer : IntPtr.Zero;
                _startedPlayer = IntPtr.Zero;
                player.Pause();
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
