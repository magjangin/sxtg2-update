[한국어](../../docs/02-systems/AUDIO_SYSTEM.md) · [English](AUDIO_SYSTEM.md) · [日本語](../../docs-ja/02-systems/AUDIO_SYSTEM.md) · [简体中文](../../docs-zh-CN/02-systems/AUDIO_SYSTEM.md)

> This is a translation of the Korean document.

# Audio (FMOD Core Stream)

Code: `Managers/CustomAudioManager.cs`, `Core.SoundModuleForFMOD_Play_Patch`

## How the Game Plays Sound

| Scene | Call |
| --- | --- |
| Music select preview | `ISoundModule.Play("preview_" + trackID, BGM)` |
| Play | `ISoundModule.Play(trackID, Game)` |

`SoundModuleForFMOD.Play` (RVA `0x7E11E0`) creates an FMOD Studio event `event:/{audioName}`. Custom IDs have no event, causing `EventNotFoundException` and silence.

## What the Mod Does

In the `Play` Prefix, if the name is `CUSTOM_…` (or `preview_CUSTOM_…`):

```text
module.Stop(channel)                                    Clean up previous stream
RuntimeManager.CoreSystem.createStream(path, CREATESTREAM | (preview ? LOOP_NORMAL : LOOP_OFF) | (main .mp3/.mp2 ? ACCURATETIME : 0))
core.playSound(sound, masterGroup, paused: true)
channel.setVolume(module.GetVolume(ch) * CurrectionVolume(dynamic getter))
If position (ratio of song length) > 0: setPosition(AudioMath.StartMs: length × position, up to 1ms before end)
If preview: channel.setLoopCount(-1)
channel.setPaused(false)
return false
```

Preview file: `demo.*` → `music.*` → first audio file. Paths use `Path.GetFullPath`.

- `position` is not seconds, but a ratio of song length. The original also passes `EventDescription.getLength × position` to `setTimelinePosition` (verified via disassembly 2026-12-06).
- **Previews loop (v2.6.4, unverified live).** The music select `SoundController` does not monitor position after calling `Play` once and leaves playback to the FMOD event. Previously, previews also used `LOOP_OFF`, so once `demo.*` (typically 15~30s) ended, it stayed silent until another song was selected. The main track (`Game` channel) does not loop because of song length and end detection (`GetStreamLength`).
- **MP3 main tracks open with `ACCURATETIME` (v2.10.7, unverified live).** Without this mode on MPEG audio, length (`Sound.getLength`) and seeking (`Channel.setPosition`) are estimated from bitrate, so variable bitrate (VBR) files can cause song end detection (`max(last note + 3s, stream length)`) to fire early or late, and post-pause `Resume(time)` / start positions can drift from the chart. Because opening scans the file once, it is enabled only for the main track (non-looping stream, loading screen) and not for music select previews. Decided by `AudioMath.NeedsAccurateTime` (unit tested). When `DebugLog=1`, `, 정확 시간` is appended to the playback log.

## Companion Functions Driven Together

Because this channel lives outside the game's `_soundChannels` (Studio event dictionary), it must also follow cases where the original ignores it. All five originals have a `ContainsKey` guard and unique addresses (no ICF).

| Original | Mod |
| --- | --- |
| `Stop(channel)` | Prefix: stop and release stream |
| `Play` (official song) | Prefix: if a custom stream is already running, immediately call `StopLocal(channel)` to prevent leaks/bleed |
| `Pause(channel)` | Prefix: `setPaused(true)` |
| `Resume(channel)` | Prefix: `setPaused(false)` |
| `Resume(time, channel)` | Prefix: `AudioMath.TrySeekMs` (finiteness, clamp negative to 0, up to 1ms before end), then `setPosition` and resume |
| `GetTimelinePosition(channel)` | Postfix: return stream position (holds `LengthSeconds` once playback completes, v2.4.6) |
| `GetGamePlayAudioLength` | Postfix: return song length ([PLAY_PIPELINE.md](PLAY_PIPELINE.md)) |

Functions intentionally not hooked (verified in machine code 2026-12-06): `StopAll()` directly calls `Stop(channel)` for each channel enum value, passing through the `Stop` hook above. `SetTemporaryVolume(channel, volume)` overwrites event volume directly, but its only 5 callers are in Adventure dialogue modules (`Adventure.Module.SoundModule` / `Dialogue.PlayBGM`), unrelated to custom songs. `PlayPreviewSound`, `SetPreviewVolume`, and `StopPreviewSound` are exclusively for the options screen volume slider.

## Following Volume Changes & Shutdown Handling

- Scene transition: `SceneLoader.<FadeIn>` / `<FadeOut>` changes `CurrectionVolume` 1→0 / 0→1 every frame
- Options change: `ChangeVolume` (RVA `0x7DF860`)

Both originally call `setVolume` only on Studio events. In `set_CurrectionVolume` (RVA `0x7E27B0`, with `CorrectionVolume` fallback in case the typo is fixed) and `ChangeVolume` Postfix, only when active custom streams exist (`Streams.Count > 0` early return, v2.3.6), volume is reapplied multiplied by `CurrectionVolume` read via `PatchResilience.CreateValueGetter`.
Without this, a preview started during the music select entry fade stayed locked at that moment's low volume.
Also, on game exit (`OnDeinitializeMelon`), FMOD is already shutting down, so `ForgetAll()` clears the managed list without calling `Sound.release` to prevent exit crashes (v2.4.2).

## Hook Exception Isolation (v2.7.4)

The `Pause`, `Resume`, `Resume(time)`, `GetTimelinePosition` (per-frame during play), `set_CurrectionVolume` (per-frame during scene fade), and `ChangeVolume` hooks do not propagate exceptions into game methods and log `[CustomAudio] 커스텀 음원 훅 실패` only on the first failure. Even if a game update changes FMOD interop, pause/resume won't break or flood `Player.log` every frame. Volume is applied per stream individually so one failure does not block the rest. `Resume(time)` still resumes playback even if a non-finite time prevents seeking (previously only the custom stream stayed paused). `SourceHygieneTests.MediaHooksAreGuarded` catches missing isolation on new hooks.

## Failed Approach

Playing via `SoundModuleForFMOD.PlayLocalSound` (programmer sound event): that event's timeline is fixed at roughly 3 minutes, so longer songs went silent partway through, and that length leaked through `GetGamePlayAudioLength`, ending play at 186 seconds.
