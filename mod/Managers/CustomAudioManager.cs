using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using Il2CppFMOD;
using Il2CppFMODUnity;
using Il2CppRhythmGame;
using Il2CppSixtarGate;
using SixtarGateMod.Models;

namespace SixtarGateMod.Managers;

/// <summary>
/// Plays hwa album audio through FMOD Core as a stream (System.createStream + playSound on the master group).
///
/// v2.1 used SoundModuleForFMOD.PlayLocalSound (a programmer-sound Studio event that createSound()s the path), but
/// that event has a fixed ~3 min timeline: longer songs went silent mid-play and its length leaked into
/// GetGamePlayAudioLength (early finish). A Core channel has no such limit. The channel is kept outside
/// SoundModuleForFMOD._soundChannels, so its Pause / Resume / Stop / GetTimelinePosition (all ContainsKey-guarded,
/// all unique native bodies) are extended below to drive it, and so are set_CurrectionVolume / ChangeVolume.
/// </summary>
public static class CustomAudioManager
{
    private const string LOG_PREFIX = "[CustomAudio]";

    private sealed class LocalStream
    {
        public Sound Sound;
        public Channel Channel;
        public float LengthSeconds;
        public uint LengthMs;
    }

    /// <summary>Length of the local file streaming on a channel (0 when none), e.g. the song on the Game channel.</summary>
    public static float GetStreamLength(ISoundModule.SoundChannel channel)
        => Streams.TryGetValue(channel, out var s) ? s.LengthSeconds : 0f;

    private static readonly Dictionary<ISoundModule.SoundChannel, LocalStream> Streams = new();
    private static bool _volumeWarned;

    /// <summary>
    /// Resolves an ISoundModule audio name ("preview_{trackID}" or "{trackID}") to a custom album file.
    /// Returns false when the name does not belong to a custom album, so the original Play runs.
    /// </summary>
    public static bool TryResolve(string audioName, out CustomAlbumInfo? album, out string? filePath, out bool isPreview)
    {
        album = null;
        filePath = null;
        if (!AudioMath.TryParseAudioName(audioName, out string trackId, out isPreview))
            return false;

        album = CustomTrackManager.FindAlbum(trackId);
        if (album == null)
            return false;

        string? selected = AudioMath.SelectAudioPath(album, isPreview);
        filePath = selected != null ? Path.GetFullPath(selected) : null;
        return true;
    }

    private static readonly Func<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase, float>? _getCurrectionVolume =
        PatchResilience.CreateValueGetter<float>(typeof(SoundModuleForFMOD), "CurrectionVolume", "CorrectionVolume");

    private static float GetCorrectionVolume(SoundModuleForFMOD module)
    {
        float value = _getCurrectionVolume != null ? _getCurrectionVolume(module) : 1f;
        return float.IsFinite(value) ? value : 1f;
    }

    /// <param name="loop">
    /// 곡 선택 프리뷰는 반복한다(v2.6.4). 전에는 본곡과 같이 LOOP_OFF라 프리뷰 파일(보통 15~30초)이 끝나면 곡을 다시
    /// 고를 때까지 무음이었다. 게임의 SoundController는 프리뷰 위치를 보지 않고 FMOD 이벤트에 재생을 맡기므로
    /// 반복은 스트림이 스스로 해야 한다. 본곡(Game 채널)은 곡 길이·종료 판정(GetStreamLength) 때문에 반복하지 않는다.
    /// </param>
    public static void PlayLocal(SoundModuleForFMOD module, string filePath, ISoundModule.SoundChannel channel, float position, bool loop = false)
    {
        if (string.IsNullOrEmpty(filePath) || module == null) return;
        StopLocal(channel);
        module.Stop(channel);

        var core = RuntimeManager.CoreSystem;
        var mode = MODE.CREATESTREAM | (loop ? MODE.LOOP_NORMAL : MODE.LOOP_OFF);
        // VBR MP3 본곡의 길이·위치 이동을 정확하게(곡 끝 판정·일시정지 후 재개 위치, v2.10.7). 프리뷰는 열기 비용 때문에 제외.
        bool accurate = AudioMath.NeedsAccurateTime(filePath, loop);
        if (accurate) mode |= MODE.ACCURATETIME;
        var result = core.createStream(filePath, mode, out Sound sound);
        if (result != RESULT.OK)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} createStream 실패 ({result}): '{filePath}'");
            return;
        }

        result = core.getMasterChannelGroup(out ChannelGroup master);
        if (result != RESULT.OK)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} getMasterChannelGroup 실패 ({result})");
            sound.release();
            return;
        }
        result = core.playSound(sound, master, true, out Channel ch);
        if (result != RESULT.OK)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} playSound 실패 ({result})");
            sound.release();
            return;
        }

        float volume;
        try
        {
            volume = AudioMath.ClampVolume(module.GetVolume(channel) * GetCorrectionVolume(module));
            ch.setVolume(volume);
            uint lengthMs = 0;
            if (sound.getLength(out uint len, TIMEUNIT.MS) == RESULT.OK) lengthMs = len;
            uint startMs = AudioMath.StartMs(position, lengthMs);
            if (startMs > 0)
                ch.setPosition(startMs, TIMEUNIT.MS);
            if (loop)
                ch.setLoopCount(-1);
            ch.setPaused(false);
            Streams[channel] = new LocalStream { Sound = sound, Channel = ch, LengthSeconds = lengthMs / 1000f, LengthMs = lengthMs };
        }
        catch
        {
            Streams.Remove(channel);
            // 재생 실패 뒤 정리: 핸들이 이미 무효일 수 있어 결과는 무시하고 원래 예외를 다시 던진다.
            try { ch.stop(); } catch (Exception) { /* 이미 무효인 핸들 */ }
            try { sound.release(); } catch (Exception) { /* 이미 해제됨 */ }
            throw;
        }
        if (ModConfig.DebugLog)
            Core.DebugLog(string.Create(CultureInfo.InvariantCulture,
                $"{LOG_PREFIX} 스트리밍 재생: '{Path.GetFileName(filePath)}', 채널 {channel}, 볼륨 {volume:F2}{(loop ? ", 반복" : "")}{(accurate ? ", 정확 시간" : "")}"));
    }

    private static void ApplyVolumes(SoundModuleForFMOD? module)
    {
        // 장면 전환 페이드는 CurrectionVolume setter를 매 프레임 부른다: 커스텀 스트림이 없으면(공식 곡·메뉴)
        // Unity null 비교·보정 볼륨 getter(IL2CPP 호출)를 아예 부르지 않도록 관리 조건을 먼저 본다.
        if (Streams.Count == 0 || module == null) return;
        float correction = GetCorrectionVolume(module);
        foreach (var pair in Streams)
        {
            try
            {
                float vol = AudioMath.ClampVolume(module.GetVolume(pair.Key) * correction);
                pair.Value.Channel.setVolume(vol);
            }
            catch (Exception ex) { Core.WarnOnce(ref _volumeWarned, $"[CustomAudio] 볼륨 적용 실패({pair.Key})", ex); }
        }
    }

    public static void StopLocal(ISoundModule.SoundChannel channel)
    {
        if (!Streams.Remove(channel, out var s)) return;
        try { s.Channel.stop(); }
        catch (Exception ex) { Core.DebugLog($"{LOG_PREFIX} 채널 정지 실패({channel}): {ex.Message}"); }
        finally
        {
            try { s.Sound.release(); }
            catch (Exception ex) { Core.DebugLog($"{LOG_PREFIX} 사운드 해제 실패({channel}): {ex.Message}"); }
        }
    }

    /// <summary>게임 종료 시: FMOD를 부르지 않고 관리 목록만 비운다(종료 중 FMOD 호출은 크래시, Core.OnDeinitializeMelon 참고).</summary>
    public static void ForgetAll() => Streams.Clear();

    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.Stop))]
    [CriticalPatch("커스텀 FMOD 스트림 정지 및 핸들 해제")]
    public static class SoundModuleForFMOD_Stop_Patch
    {
        public static void Prefix(ISoundModule.SoundChannel channel) => StopLocal(channel);
    }

    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.Pause))]
    public static class SoundModuleForFMOD_Pause_Patch
    {
        private static bool _warned;
        public static void Prefix(ISoundModule.SoundChannel channel)
        {
            try
            {
                if (Streams.TryGetValue(channel, out var s)) s.Channel.setPaused(true);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[CustomAudio] Pause 훅 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.Resume), new Type[] { typeof(ISoundModule.SoundChannel) })]
    public static class SoundModuleForFMOD_Resume_Patch
    {
        private static bool _warned;
        public static void Prefix(ISoundModule.SoundChannel channel)
        {
            try
            {
                if (Streams.TryGetValue(channel, out var s)) s.Channel.setPaused(false);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[CustomAudio] Resume 훅 실패(게임 동작으로)", ex); }
        }
    }

    // Resume(time, channel): the original seeks the event timeline to time*1000 ms before unpausing.
    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.Resume), new Type[] { typeof(float), typeof(ISoundModule.SoundChannel) })]
    public static class SoundModuleForFMOD_ResumeAt_Patch
    {
        private static bool _warned;
        public static void Prefix(float time, ISoundModule.SoundChannel channel)
        {
            try
            {
                if (!Streams.TryGetValue(channel, out var s)) return;
                // 시간이 유한하지 않아 옮길 수 없어도 다시 재생은 한다(v2.7.4). 전에는 그대로 return해 게임 이벤트는
                // 재개되는데 커스텀 스트림만 일시정지된 채 남았다.
                if (AudioMath.TrySeekMs(time, s.LengthMs, out uint posMs))
                    s.Channel.setPosition(posMs, TIMEUNIT.MS);
                s.Channel.setPaused(false);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[CustomAudio] ResumeAt 훅 실패(게임 동작으로)", ex); }
        }
    }

    // Scene transitions ramp CurrectionVolume (SceneLoader.FadeIn 1 -> 0, FadeOut 0 -> 1) and the volume options call
    // ChangeVolume; both re-apply volume only to the Studio events in _soundChannels. Without this, a preview started
    // during the music-select fade-out stayed at the partial volume it was started with.
    // Typo-tolerant: resolves "CurrectionVolume" or "CorrectionVolume" if fixed in a future update.
    [HarmonyPatch]
    public static class SoundModuleForFMOD_SetCurrectionVolume_Patch
    {
        private static bool _warned;
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolvePropertySetter(typeof(SoundModuleForFMOD), "CurrectionVolume", "CorrectionVolume");

        public static void Postfix(SoundModuleForFMOD __instance)
        {
            try
            {
                ApplyVolumes(__instance);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[CustomAudio] SetCurrectionVolume 훅 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.ChangeVolume), new Type[] { typeof(string), typeof(string) })]
    public static class SoundModuleForFMOD_ChangeVolume_Patch
    {
        private static bool _warned;
        public static void Postfix(SoundModuleForFMOD? __instance)
        {
            try
            {
                ApplyVolumes(__instance);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[CustomAudio] ChangeVolume 훅 실패(게임 동작으로)", ex); }
        }
    }

    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.GetTimelinePosition))]
    public static class SoundModuleForFMOD_GetTimelinePosition_Patch
    {
        private static bool _warned;
        public static void Postfix(ISoundModule.SoundChannel channel, ref float __result)
        {
            try
            {
                if (!Streams.TryGetValue(channel, out var s)) return;
                var res = s.Channel.getPosition(out uint ms, TIMEUNIT.MS);
                if (res == RESULT.OK)
                    __result = ms / 1000f;
                else if ((res == RESULT.ERR_INVALID_HANDLE || res == RESULT.ERR_CHANNEL_STOLEN) && s.LengthSeconds > 0f)
                    __result = s.LengthSeconds;
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[CustomAudio] GetTimelinePosition 훅 실패(게임 동작으로)", ex); }
        }
    }
}
