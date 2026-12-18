[한국어](../../docs/00-overview/DATA_FLOW.md) · [English](../../docs-en/00-overview/DATA_FLOW.md) · [日本語](../../docs-ja/00-overview/DATA_FLOW.md) · [简体中文](DATA_FLOW.md)

> 本文档为韩语原版的翻译。

# 数据流

## 1. 游戏启动

```text
Core.OnInitializeMelon
  ├─ CustomTrackManager.Initialize      工作线程：为 hwa\ 下每个子文件夹执行 BuildAlbumInfo
  │    ├─ TrackInfoParser.ParseTrackInfo    曲名/曲师/难度
  │    ├─ BmsParser.ParseBmsFile            基础 BPM、最后一个音符结束时间
  │    └─ 音频/试听/视频/封面路径（仅限存在的文件）
  ├─ ModConfig.Initialize               生成/迁移 config.txt，将挑战开关重置为 0
  ├─ CustomNoteSkin.Initialize          工作线程：解码 CustomNotes\*.png + 时间戳快照
  ├─ 按类应用 Harmony                   + PatchPreflight / PatchSignatureCheck / IcfScanner
  └─ Core.CustomPlayReady               仅当 5 个必需补丁全部成功时启用 CUSTOM 标签页
```

## 2. 模式选择界面

```text
AttendanceController.Initialize → <WaitUpdateCheck>d__6 协程
  state 0~2: 检查更新，获取签到表与今日奖励
  state 3  : 若有可领取奖励则打开 AttendanceRewardPopup
             └─ 若 SkipAttendancePopup=1 则在此结束 (AttendancePopup.cs)
```

## 3. 选曲 (MusicSelect)

```text
CategorySelectController.LoadData (Postfix)      向 Categories 添加 "CUSTOM"
RhythmGameUtils.GetSelectableCategoty (Postfix)  同时添加到可选分类数组中
TrackSelectController.GetTracks("CUSTOM") (Prefix, return false)
  └─ 首次：以 Starting Point TrackData 为模板按专辑复制 → 缓存
           + MediaOverrideManager.PreloadAll（后台解码封面）
TrackObject.SetTrack / <LoadThumbnail>b__1 (Postfix)  列表行封面
TrackInfoViewer.Set (Postfix)                         中央大封面
SoundModuleForFMOD.Play("preview_" + id) (Prefix)     将试听路由到 FMOD Core 流
TrackSelectController.SelectTrack / LoadData          从结算返回时恢复光标
```

## 4. 进入游玩

```text
SixtarGlobal.GotoPlayScene (Prefix)
  ├─ ModConfig.ReloadIfChanged()               立即应用 config.txt 更改（包括 CustomMarathon）
  └─ 若为 CUSTOM 曲目，则设置 IsCustomTrackActive = true、CurrentSelectedAlbum
SixtarGlobal.<>c__DisplayClass54_0.<GotoPlayScene>b__12 (Prefix, return false)
  └─ 跳过 FMOD Bank 与 SXGTBIN 查询，直接调用 b__14(new TextAsset(谱面文本))
PlayLoadingManager 回调 (Postfix)                     加载界面封面
MikazukiConverter.Parse (Prefix, return false)
  └─ CustomTrackManager.LoadChartText（缓存）→ 游戏 BMSConverter.Parse → Pattern
```

## 5. 游玩过程中

```text
SoundModuleForFMOD.Play(trackID, Game)      音频流
BackgroundUIProcessor.Initialize / b__2      BGA URL、替换 PlayBGA/PauseBGA
JudgeProcessor.Judge                         会话检测、AutoPlay
JudgeProcessor.OnTickEvent                   AllPerfect（省略原本为 RedStar 的 tick 发光）
GearObject.PlayNoteEffect                    └─ 在此处执行省略
ScoreProcessor.UpdateScore                   MaxScore、分数反转倒计时
StartrailPatternRenderer.GetNoteObejct       自定义/随机音符皮肤
NoteObject.set_HeadPosition / set_NoteLength 速度混乱、下隐/渐显渐隐（仅动态挂载所需 setter）
CommonPauseProcessor.Initialize                保存暂停处理器指针 · 同步 PlayStyle
FinishProcessor.UpdatePatternTime            曲目结束 = max(最后音符+3秒, 音频长度)
Core.OnLateUpdate                            KeyViewer → JudgmentBar → CustomMarathon（暂停时隐藏）
```

## 6. 结算

```text
TrackInfoModule / TravelBackgroundModule 回调  结算封面
PlayRecordModule.Record*PlayData (Prefix)      满足记录保存拦截条件时阻止
ManagerWebRequest / BackEndRankingService      阻止分数上传
SixtarGlobal.GotoMusicSelect (Prefix)          若为马拉松模式则进入下一首
```
