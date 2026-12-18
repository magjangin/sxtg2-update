[한국어](../../docs/01-user-guide/TROUBLESHOOTING.md) · [English](TROUBLESHOOTING.md) · [日本語](../../docs-ja/01-user-guide/TROUBLESHOOTING.md) · [简体中文](../../docs-zh-CN/01-user-guide/TROUBLESHOOTING.md)

> This is a translation of the Korean document.

# Troubleshooting

Two logs to check first:

| Log | Location | Contents |
| --- | --- | --- |
| MelonLoader | `{game}\MelonLoader\Latest.log` | Mod messages (`[SixtarGateMod]`), number of applied patches |
| Unity | `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log` | In-game exceptions (NRE), FMOD errors, server requests (`Player-prev.log` = previous run) |

If `[Harmony] 패치 N개 모두 적용 완료` ("all N patches applied") appears at startup, the mod loaded normally.

## By Symptom

### The CUSTOM tab is missing
- Check `Latest.log` for `[CustomCategory] 카테고리 목록에 'CUSTOM' 탭 추가 완료`.
- If there are patch failure lines (`[Harmony] 패치 '...' 실패`), the game updated and functions changed. Also check `[UpdateGuard] 검증되지 않은 게임 빌드` in the startup log.
- `[Harmony/ICFGuard] '…' 건너뜀: 네이티브 주소 0x…를 메서드 N개가 공유함` means a game update folded that function into the same code as another function. The mod skipped it intentionally so it won't execute in the wrong place; only that feature won't work.
- If `[Harmony] 필수 패치 빠짐: … — (consequence)` appears, that consequence (offline boot hang, song won't start, etc.) actually occurs. The mod needs to be updated for the new build.
- `[UpdateGuard] 매니페스트는 빌드 …인데 GameAssembly가 기록(…바이트, PE …)과 다름` occurs when `.acf` was edited to block updates or game files changed (even builds with identical sizes like `26455233` vs `26945073` are distinguished by PE `TimeDateStamp`).
- One line starting with `[UpdateGuard] 업데이트 점검 결과:` is the summary. If it says `정상 (검증된 빌드 …)` or `정상 (이 PC에서 실기 플레이로 확인된 빌드: date song)`, everything is fine. If it says unverified build, try playing 1 custom song through to the result screen. If it finishes without internal game exceptions, the mod records that build as verified on this PC (`verifiedPlay=` in `UserData\SixtarGateMod.BuildState.txt`). Deleting this file is safe (it will be rewritten on the next run). Seeing `MelonLoader/Il2CppInterop 버전 A → B` on the first launch after upgrading MelonLoader is normal; play 1 custom song to the result screen again to refresh the verification record.

### "It looks like something updated" — telling what changed
The top three lines of the log distinguish whether the game, runtime, or mod changed:

| Line to Check | What Changed |
| --- | --- |
| `[UpdateGuard] 게임 빌드 N (…)` | **Game.** If N is not `26945073` or it says "검증되지 않은 빌드" (unverified build), the game updated. `Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다` means it is queued, not yet applied. |
| `[Boot] 실행 환경: .NET …, MelonLoader …` (v2.11.54) | **Runtime / Loader.** The .NET major version must be 6. Only the host path changing at the very top like `Using HostFXR Path: …\fxr\11.0.1\…` simply means a newer .NET is installed; the runtime stays on .NET 6 per MelonLoader config (`rollForward: LatestMinor`). |
| `모드 파일 SixtarGateMod.dll (date, size)` on the same line and `v…` in the banner | **Mod.** Release builds (`tools/release.ps1`) do not copy into the game folder, so the DLL in `Mods\` may be an older version. |

### When using alongside other mods
- If `[Harmony/Owners] 다른 모드(…)도 이 모드가 패치한 게임 메서드 N개를 패치함 — 동작이 겹칠 수 있음: …` appears at the end of boot, another mod in `Mods\` is patching the same methods (v2.11.53). For example, `SixtarGatePractice.dll` also hooks `SoundModuleForFMOD.Play`. If custom audio or song end timing behaves oddly, remove the other mod and recheck.
- Mods that patch without Harmony (native hooking) are not caught by this warning.

### A song doesn't appear in the list
- Check whether `.bms`/`.bme`/`.bml` exists inside the folder. Folders without a chart check one folder level deeper (`hwa\song\song\` works, `hwa\pack\song\chart\` does not, v2.11.44).
- If you added a song folder to `hwa\` after launching the game, switch to another tab and enter `CUSTOM` again to trigger automatic rescan (if it still doesn't show, restart).
- Check the count in `[CustomTrackManager] 검색 완료: 커스텀 곡 N곡 발견` in the log.
- `[BmsParser] BMS 파일 해석 실패 '…': 파일이 너무 큽니다(…바이트, 텍스트 상한 33,554,432바이트)` means a large file (e.g., misnamed audio/video) merely has a `.bms` extension. Charts, `info.txt`, and `config.txt` are capped at 32 MB (v2.11.57). Real charts do not exceed a few MB.
- `자켓 파일 읽기 실패 '…': 파일이 너무 큽니다(…바이트, 이미지 상한 67,108,864바이트)` or `이미지 파일을 읽지 않음: …` refers to a jacket or note skin image over 64 MB (v2.12.20). Only that image is skipped and falls back to the default image. Resize it in an image editor (e.g., 1024×1024 PNG/JPG) and re-save.
- If the song folder name appears in `차트(.bms/.bme/.bml)가 없어 건너뛴 폴더 N개: …`, there is no chart file or it is nested too deep (v2.11.46).

### Title / artist / difficulty looks wrong (`test`, folder name, garbled text)
- Title is `test`: Failed to read the title from the song info file, so `#TITLE test` from the sxtg2 chart was used. Check key names and `key: value` formatting.
- Garbled text: Re-save the file as UTF-8. Files saved as "ANSI" on a PC with a different system locale (e.g., a GBK file on a Korean PC) can be misdetected automatically.
- Difficulties show the template song's values: Check the separator between numbers (only `,` `，` `、` `/` `;` and spaces are recognized). Slots written as `-` or `0` intentionally use the template song's values.
- If the same field appears multiple times, the first value is used. See [CUSTOM_TRACKS.md](../02-systems/CUSTOM_TRACKS.md) for details.
- If folder names collide on song ID like `A B` and `A_B`, the later folder gets `_2` appended and a warning is logged to `Latest.log`.

### Play freezes on the loading screen
- Search `Player.log` for `NullReferenceException` and `LoadBank`. This happens if it was a custom song and bank lookup failed to be skipped.
- `Latest.log` must have `[CustomChart] '…'의 FMOD 뱅크/SXGTBIN 조회를 건너뛰고 로컬 BMS(…자)로 Renewal_Play 진입`.
- If it freezes immediately after entering play offline, check `Player.log` for `UnitySessionModule`/`get_IsConnect` NRE ([OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md)).

### Notes look wrong / no notes appear at all
- sxtg2 vs game format is auto-detected ([BMS_CONVERSION.md](../02-systems/BMS_CONVERSION.md)). If channel 16 or values 02/03/04/05 exist and channels 19 / 5x have no values, it is treated as sxtg2. Accidental 19/5x lines in an sxtg2 chart that uses channel 16 are ignored (v2.11.48).
- If a single long note is missing, search the log for `짝 없는 롱노트 표시` (v2.11.49). It prints the measure and channel that only had a start (`02`) or end (`03`).
- If **only one** note appears, the game rejected the chart and replaced it with a 1-note fallback (`[CustomChart] 게임 BMS 해석기가 차트를 거부함`). Since v2.11.47, BGM/BGA lines, time signature changes (channel 02), tab-separated `#BPM`, etc. are cleaned up automatically, so try updating the mod.
- `[CustomTrackManager] '…' 확인 필요: 'x.bms'에서 노트를 찾지 못함` means the chart only uses unsupported channels (v2.11.46).
- Turning on `DebugLog=1` logs the number of converted markers.

### No music / cuts off mid-song
- Check the audio filename rules ([INSTALL_AND_LAYOUT.md](INSTALL_AND_LAYOUT.md)).
- `[CustomTrackManager] '…' 확인 필요: 음원 없음` means there is no usable audio (`.ogg`, `.mp3`, `.wav`) in the folder. Formats like `.flac` or `.m4a` must be converted (v2.11.46).
- `[CustomAudio] createStream 실패 (...)` in `Latest.log` means FMOD failed to open the file. Try converting to another format (`.ogg` recommended).

### Video doesn't play
- `WindowsMediaFoundation received empty file` in `Player.log` indicates a path issue.
- H.264 MP4 is the safest choice. If only `.webm`, `.avi`, `.mkv`, etc. exist, a `확인 필요: 영상은 .mp4만 지원` warning is logged (v2.11.46).

### Song ends too early
- Song length = max(last note + 3s, audio length). If the audio failed to open, it ends based on the notes.

### Right-hand list shows `---` for MAX COMBO
- Known limitation. Custom songs have no bundled chart, so the game cannot compute it.

### Judgment bar / key viewer is invisible
- Check `EnableJudgmentBar` and `EnableKeyViewer`.
- While the pause menu is open, they are automatically hidden so they don't cover the menu (`PauseWatch`).
- Check `Latest.log` for `[Overlay] 그리기 오류` or `[Overlay] 오버레이 캔버스 생성 실패`. Draw errors are logged only on the first occurrence.

### Yellow lines in console
- `[Il2CppInterop] Class::Init signatures have been exhausted` is a MelonLoader message itself and can be ignored.
- Any other `[WARNING]` may indicate a mod issue—please save the log.

### Can't replace DLL while the game is running
- Expected. Close the game before replacing (`Device or resource busy`).
