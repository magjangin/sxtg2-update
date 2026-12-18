[한국어](../../docs/02-systems/PLAY_PIPELINE.md) · [English](PLAY_PIPELINE.md) · [日本語](../../docs-ja/02-systems/PLAY_PIPELINE.md) · [简体中文](../../docs-zh-CN/02-systems/PLAY_PIPELINE.md)

> This is a translation of the Korean document.

# Play Entry and Song End

Code: `Core.cs`

## 0. Song Classification (`SixtarGlobal.GotoPlayScene` Prefix)

If category is `CUSTOM` or track ID is `CUSTOM_*`, it marks the song as custom and looks up the album. If an exception occurs during classification or config reload (v2.7.5), it falls back to official song state (so the previous song's custom state does not linger), logs a warning, and lets original `GotoPlayScene` proceed (previously an exception aborted starting the song). Marathon queue construction has been isolated separately since v2.6.1. Songs deleted from `hwa\` mid-marathon (missing album or vanished chart file) are skipped when advancing to the next song and subtracted from the total count (v2.10.8; previously it tried to load a missing chart or aborted the whole marathon on a single blank entry). If the check itself fails, it proceeds and lets the game decide.

## 1. Skipping Bank & SXGTBIN Lookup

Original flow for official songs:

```text
SixtarGlobal.GotoPlayScene
  → <>c__DisplayClass54_0.<GotoPlayScene>b__12(ISixtarAssetBundle ab)   (RVA 0x7EB2E0)
       ab.LoadAsset<TextAsset>(trackID)
  → b__13: RuntimeManager.LoadBank(ta), args.BankName = ta.name, look up "SXGTBIN_{pattern}"
  → b__14: args.Pattern = ta.text, stop BGM, MoveScene("Renewal_Play")
```

For custom songs, the bank TextAsset is `null`, causing an NRE in `LoadBank` and freezing on the loading screen.
→ In `b__12` Prefix, if custom, set only `args._BankName_k__BackingField = trackID`, call `b__14(new TextAsset(chart text))` directly, and `return false`.

## 2. Chart Injection

In the renewed play scene, `PatternConverter.Initialize` calls `MikazukiConverter.Parse(string)` (RVA `0x7F0F20`).
In Prefix, if custom:

```text
bmsContent = CustomTrackManager.LoadChartText(album)   (1-note fallback chart on failure)
__result = new BMSConverter().Parse(bmsContent)
return false
```

The fallback chart `#BPM 160 / #00211:01000000 / #08511:00000000` is 85 measures long (~128 seconds) with one note at measure 2. Placing it at measure 1 overlapped the start line, so it was moved to measure 2.

## 3. When a Song Ends

End condition (`FinishProcessor.UpdatePatternTime`, RVA `0x6401A0`):

```text
TrackEndOffset + TrackEndTiming + _finishOffset(3s) <= patternTime  →  OnFinished
```

Problems encountered:
1. A 1-note chart has `TrackEndTiming == 0`, so it transitioned to the result screen 3 seconds after hitting the note.
2. Even when increased in `Initialize` Postfix, right after play starts the game overwrites `TrackEndTiming = 0.3` (observed).
3. `set_TrackEndTiming` shares code (ICF) with 11 functions and must not be patched.
4. Songs whose audio is longer than the notes (e.g., 하얀 그리움: notes 237.5s, audio 257.8s) ended 3 seconds after the notes finished.

Solution:
- **Song length = max(`album.Duration`, Game channel stream length)** (`CustomSongLength`)
- `UpdatePatternTime` Prefix: if `offset + timing < song length`, set `TrackEndTiming = song length - offset`
- `SoundModuleForFMOD.GetGamePlayAudioLength` Postfix: return song length (originally 0 because there is no Game channel event)
- `FinishProcessor.Initialize` Postfix: set initial value to song length too (`LatestNoteTiming = length - 3`)

## 4. Legacy Paths

Previously, the legacy play scene (`ManagerPlayOld.Set`, `SXGTReader.ReadByTextAsset`) and a `BMSConverter.Parse` guard were also patched.
Custom songs only take the renewed path (the legacy play scene is absent from the observed scene list), and the guard did nothing, so they were removed on 2026-10-30.
