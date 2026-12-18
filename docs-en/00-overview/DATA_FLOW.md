[한국어](../../docs/00-overview/DATA_FLOW.md) · [English](DATA_FLOW.md) · [日本語](../../docs-ja/00-overview/DATA_FLOW.md) · [简体中文](../../docs-zh-CN/00-overview/DATA_FLOW.md)

> This is a translation of the Korean document.

# Data Flow

## 1. Game Startup

```text
Core.OnInitializeMelon
  ├─ CustomTrackManager.Initialize      Worker thread: BuildAlbumInfo for each subfolder under hwa\
  │    ├─ TrackInfoParser.ParseTrackInfo    Title / artist / difficulties
  │    ├─ BmsParser.ParseBmsFile            Base BPM, last note end time
  │    └─ Audio / preview / video / jacket paths (only files that exist)
  ├─ ModConfig.Initialize               Create/migrate config.txt, reset challenge toggles to 0
  ├─ CustomNoteSkin.Initialize          Worker thread: decode CustomNotes\*.png + stamp snapshot
  ├─ Apply Harmony per class            + PatchPreflight / PatchSignatureCheck / IcfScanner
  └─ Core.CustomPlayReady               Enable CUSTOM tab only if all 5 required patches succeed
```

## 2. Mode Select Screen

```text
AttendanceController.Initialize → <WaitUpdateCheck>d__6 coroutine
  state 0~2: Check for updates, fetch attendance table and today's reward
  state 3  : Open AttendanceRewardPopup if there is a reward to claim
             └─ If SkipAttendancePopup=1, terminate here (AttendancePopup.cs)
```

## 3. Music Select (`MusicSelect`)

```text
CategorySelectController.LoadData (Postfix)      Add "CUSTOM" to Categories
RhythmGameUtils.GetSelectableCategoty (Postfix)  Add to selectable categories array as well
TrackSelectController.GetTracks("CUSTOM") (Prefix, return false)
  └─ First time: clone Starting Point TrackData as template per album → cache
                 + MediaOverrideManager.PreloadAll (background jacket decoding)
TrackObject.SetTrack / <LoadThumbnail>b__1 (Postfix)  List row jacket
TrackInfoViewer.Set (Postfix)                         Large center jacket
SoundModuleForFMOD.Play("preview_" + id) (Prefix)     Route preview through FMOD Core stream
TrackSelectController.SelectTrack / LoadData          Restore cursor when returning from result
```

## 4. Entering Play

```text
SixtarGlobal.GotoPlayScene (Prefix)
  ├─ ModConfig.ReloadIfChanged()               Apply config.txt changes immediately (including CustomMarathon)
  └─ If CUSTOM song: set IsCustomTrackActive = true, CurrentSelectedAlbum
SixtarGlobal.<>c__DisplayClass54_0.<GotoPlayScene>b__12 (Prefix, return false)
  └─ Skip FMOD bank & SXGTBIN lookup and call b__14(new TextAsset(chart text)) directly
PlayLoadingManager callback (Postfix)                 Loading screen jacket
MikazukiConverter.Parse (Prefix, return false)
  └─ CustomTrackManager.LoadChartText (cached) → game BMSConverter.Parse → Pattern
```

## 5. During Play

```text
SoundModuleForFMOD.Play(trackID, Game)      Audio stream
BackgroundUIProcessor.Initialize / b__2      BGA URL, PlayBGA/PauseBGA replacement
JudgeProcessor.Judge                         Session detection, AutoPlay
JudgeProcessor.OnTickEvent                   AllPerfect (suppress flash for ticks that were RedStar)
GearObject.PlayNoteEffect                    └─ Suppression actually runs here
ScoreProcessor.UpdateScore                   MaxScore, score inversion countdown
StartrailPatternRenderer.GetNoteObejct       Custom / random note skins
NoteObject.set_HeadPosition / set_NoteLength Speed chaos, hidden/fade (dynamically attached only to needed setters)
CommonPauseProcessor.Initialize                Store pause processor pointer · sync PlayStyle
FinishProcessor.UpdatePatternTime            Song end = max(last note + 3s, audio length)
Core.OnLateUpdate                            KeyViewer → JudgmentBar → CustomMarathon (hidden when paused)
```

## 6. Result

```text
TrackInfoModule / TravelBackgroundModule callbacks  Result jacket
PlayRecordModule.Record*PlayData (Prefix)           Block if record-saving block condition holds
ManagerWebRequest / BackEndRankingService           Block score upload
SixtarGlobal.GotoMusicSelect (Prefix)               Advance to next song if in marathon
```
