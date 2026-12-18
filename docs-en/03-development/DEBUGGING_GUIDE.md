[한국어](../../docs/03-development/DEBUGGING_GUIDE.md) · [English](DEBUGGING_GUIDE.md) · [日本語](../../docs-ja/03-development/DEBUGGING_GUIDE.md) · [简体中文](../../docs-zh-CN/03-development/DEBUGGING_GUIDE.md)

> This is a translation of the Korean document.

# Debugging

## Two Logs

| Log | What to Check |
| --- | --- |
| `{game}\MelonLoader\Latest.log` | Mod logs `[SixtarGateMod]`, patch count, managed exceptions |
| `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log` | In-game NREs, FMOD, server requests (`[BACKND]`), `Debug.Log` |

Game `Debug.Log` strings (e.g., `receivable attendance reward!!!`) can be found in `ScriptString` in `script.json`, so a single log line lets you trace straight back to the code.

## Mod Log Prefixes

| Prefix | Source |
| --- | --- |
| `[Boot]` | Boot-stage failure isolation, one-line runtime environment (.NET runtime, MelonLoader, mod DLL timestamp, v2.11.54) |
| `[Harmony]` | Patch results (including `[Harmony/Preflight]` missing members, `[Harmony/Signature]` argument signature mismatch, `[Harmony/Resolve]` fallback resolution / overloads, `[Harmony/ICFGuard]` shared addresses, `[Harmony/Owners]` patches overlapping other mods v2.11.53) |
| `[PropertyCloner]` | Property copy failure while cloning patch targets (`DebugLog`) |
| `[UpdateGuard]` | Steam build check, file fingerprint comparison, Unity exception forwarding, live-verification record |
| `[LambdaTranslator]` | Lambda/coroutine translation map hits and machine-code re-translation |
| `[ICFScan]` | Runtime IL2CPP address share count scan |
| `[Scene]` | Scene load |
| `[CustomCategory]`, `[CustomChart]` | CUSTOM tab, chart injection |
| `[CustomTrackManager]` | `hwa` scan |
| `[BmsParser]`, `[TrackInfoParser]` | Chart / `info.txt` read failures (locked file, too large, etc.) |
| `[CustomAudio]` | FMOD streams (some require `DebugLog`) |
| `[MediaOverride]`, `[Jacket]`, `[MusicSelect]`, `[BGA]` | Jackets & BGA (mostly `DebugLog`) |
| `[FinishProcessor]` | Song end timing |
| `[PlayAssist]` | Session start, save blocking |
| `[Pause]` | Pause state tracking; pause calls, menu open, and window focus logs when `DebugLog=1` |
| `[Overlay]`, `[KeyViewer]`, `[JudgmentBar]` | Overlay |
| `[NoteEffects]`, `[CustomNoteSkin]`, `[RandomNoteSkin]` | Notes |
| `[Marathon]`, `[CustomMarathon]` | Marathon |
| `[OfflineBypass]`, `[Unlock]` | Server blocking & local saves, unlocks |
| `[Attendance]` | Skipping attendance popup |
| `[Config]` | Configuration file (value errors, unknown key warnings) |

With `DebugLog=1` in `config.txt`, frequent events such as music select, jackets, and audio are also logged. Console output has overhead, so it is off by default.

## Common Diagnostic Techniques

- **Is the hook being called:** Put `Core.DebugLog` on the first line of the Prefix with `DebugLog=1`.
- **Is it called twice:** The same line twice at the same timestamp → double Harmony application ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md) #5).
- **Is it firing on the wrong screen:** ICF. Check `UserData/SixtarGateMod.IcfCounts.txt` (runtime scan result) or `script.json` for duplicate addresses.
- **Is a value getting overwritten later:** Async callback. Hook the callback Postfix or use a reapply coroutine.
- **Performance:** Look for Unity value-type helpers, `GetComponent`, `FindObjectOfType`, string interpolation, or `File.Exists` inside per-frame hooks.

## Testing the Game in a Fixed State

- Attendance popup on mode select entry: `SkipAttendancePopup`
- Running during server maintenance: offline guards
- Avoiding polluting records: turning on AutoPlay / AllPerfect / MaxScore automatically blocks saving
