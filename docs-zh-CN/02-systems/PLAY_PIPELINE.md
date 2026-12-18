[한국어](../../docs/02-systems/PLAY_PIPELINE.md) · [English](../../docs-en/02-systems/PLAY_PIPELINE.md) · [日本語](../../docs-ja/02-systems/PLAY_PIPELINE.md) · [简体中文](PLAY_PIPELINE.md)

> 本文档为韩语原版的翻译。

# 进入游玩与曲目结束

代码：`Core.cs`

## 0. 曲目分类 (`SixtarGlobal.GotoPlayScene` Prefix)

若分类为 `CUSTOM` 或曲目 ID 为 `CUSTOM_*`，则标记为自制曲目并查找专辑。若分类或配置重载时抛出异常 (v2.7.5)，为避免残留上一首曲目的自制状态，会置为官方曲目、仅记录警告并继续执行原版 `GotoPlayScene`（此前异常会直接中断曲目启动）。马拉松队列构建自 v2.6.1 起已单独隔离。马拉松途中从 `hwa\` 删除的曲目（专辑缺失或谱面文件消失）会在进入下一首时跳过并从总曲数中扣除（v2.10.8，此前会以无谱面曲目加载或因一个空项中止整场马拉松）。若检查本身失败则直接启动交由游戏判断。

## 1. 跳过音色库·SXGTBIN 查询

官方曲目的原版流程：

```text
SixtarGlobal.GotoPlayScene
  → <>c__DisplayClass54_0.<GotoPlayScene>b__12(ISixtarAssetBundle ab)   (RVA 0x7EB2E0)
       ab.LoadAsset<TextAsset>(trackID)
  → b__13: RuntimeManager.LoadBank(ta), args.BankName = ta.name, 查询 "SXGTBIN_{pattern}"
  → b__14: args.Pattern = ta.text, 停止 BGM, MoveScene("Renewal_Play")
```

自制曲目的音色库 TextAsset 为 null，会在 `LoadBank` 处抛出 NRE 并卡在加载界面。
→ 在 `b__12` Prefix 中若为自制曲目，则只填入 `args._BankName_k__BackingField = trackID`，直接调用 `b__14(new TextAsset(谱面文本))` 后 `return false`。

## 2. 谱面注入

在翻新游玩场景中，`PatternConverter.Initialize` 会调用 `MikazukiConverter.Parse(string)` (RVA `0x7F0F20`)。
在 Prefix 中若为自制曲目：

```text
bmsContent = CustomTrackManager.LoadChartText(album)   (失败时回退为 1 音符基础谱面)
__result = new BMSConverter().Parse(bmsContent)
return false
```

基础谱面 `#BPM 160 / #00211:01000000 / #08511:00000000` 长 85 小节（约 128 秒），在第 2 小节有一个音符。放在第 1 小节会与起始线重叠，因此移到了第 2 小节。

## 3. 曲目结束时机

结束条件 (`FinishProcessor.UpdatePatternTime`, RVA `0x6401A0`)：

```text
TrackEndOffset + TrackEndTiming + _finishOffset(3秒) <= patternTime  →  OnFinished
```

曾遇到的问题：
1. 只有一个音符的谱面 `TrackEndTiming` 为 0，击打音符 3 秒后就跳转到了结算
2. 即使在 `Initialize` Postfix 中拉长，游玩刚一开始游戏就会重新写入 `TrackEndTiming = 0.3`（实测）
3. `set_TrackEndTiming` 与 11 个函数共享代码 (ICF)，不能打补丁
4. 音频比音符更长的曲目（하얀 그리움：音符 237.5 秒，音频 257.8 秒）会在音符结束 3 秒后提前结束

解决方法：
- **曲长 = max(`album.Duration`, Game 通道流长度)** (`CustomSongLength`)
- `UpdatePatternTime` Prefix：若 `offset + timing < 曲长`，则设 `TrackEndTiming = 曲长 - offset`
- `SoundModuleForFMOD.GetGamePlayAudioLength` Postfix：返回曲长（原版因没有 Game 通道事件而返回 0）
- `FinishProcessor.Initialize` Postfix：初始值也设为曲长 (`LatestNoteTiming = 长度 - 3`)

## 4. 旧版路径

以前还对旧版游玩场景 (`ManagerPlayOld.Set`, `SXGTReader.ReadByTextAsset`) 与 `BMSConverter.Parse` 防护打过补丁。
自制曲目只走翻新路径（实测场景列表中已无旧版游玩场景），且该防护未产生任何改变，因此已于 2026-10-30 删除。
