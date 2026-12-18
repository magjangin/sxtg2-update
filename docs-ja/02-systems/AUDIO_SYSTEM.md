[한국어](../../docs/02-systems/AUDIO_SYSTEM.md) · [English](../../docs-en/02-systems/AUDIO_SYSTEM.md) · [日本語](AUDIO_SYSTEM.md) · [简体中文](../../docs-zh-CN/02-systems/AUDIO_SYSTEM.md)

> このドキュメントは韓国語版の翻訳です。

# オーディオ (FMOD Core ストリーム)

コード: `Managers/CustomAudioManager.cs`、`Core.SoundModuleForFMOD_Play_Patch`

## ゲームが音を鳴らす方式

| シーン | 呼び出し |
| --- | --- |
| 選曲プレビュー | `ISoundModule.Play("preview_" + trackID, BGM)` |
| プレイ | `ISoundModule.Play(trackID, Game)` |

`SoundModuleForFMOD.Play` (RVA `0x7E11E0`) は `event:/{audioName}` という FMOD Studio イベントを作成します。カスタム ID にはイベントがないため `EventNotFoundException` が発生し無音になります。

## MOD が行う処理

`Play` Prefix で名前が `CUSTOM_…`（または `preview_CUSTOM_…`）の場合:

```text
module.Stop(channel)                                    前のストリームを整理
RuntimeManager.CoreSystem.createStream(path, CREATESTREAM | (プレビュー ? LOOP_NORMAL : LOOP_OFF) | (本曲 .mp3/.mp2 ? ACCURATETIME : 0))
core.playSound(sound, masterGroup, paused: true)
channel.setVolume(module.GetVolume(ch) * CurrectionVolume(動的 getter))
position (曲長に対する割合) > 0 なら setPosition(AudioMath.StartMs: 長さ × position、末尾 1ms 手前まで)
プレビューなら channel.setLoopCount(-1)
channel.setPaused(false)
return false
```

プレビューファイル: `demo.*` → `music.*` → 最初のオーディオファイル。パスは `Path.GetFullPath`。

- `position` は秒数ではなく曲長に対する割合です。オリジナルも `EventDescription.getLength × position` を `setTimelinePosition` に渡しています (2026-12-06 逆アセンブル確認)。
- **プレビューはループします (v2.6.4、実機未確認)。** 選曲 `SoundController` は `Play` を 1 回呼んだ後、位置を見ずに FMOD イベントへ再生を任せます。以前はプレビューも `LOOP_OFF` だったため `demo.*`（通常 15~30 秒）が終わると曲を選び直すまで無音でした。本曲 (`Game` チャンネル) は曲長・終了判定 (`GetStreamLength`) のためループしません。
- **MP3 本曲は `ACCURATETIME` で開きます (v2.10.7、実機未確認)。** MPEG 音源をこのモードなしで開くと長さ (`Sound.getLength`) と位置移動 (`Channel.setPosition`) がビットレートからの推定値になり、可変ビットレート (VBR) ファイルでは曲終了判定 (`max(ノーツ末尾 + 3秒, ストリーム長)`) が早すぎたり遅すぎたりし、一時停止後の `Resume(time)`・開始位置が譜面とずれることがあります。開くときにファイルを 1 回走査するコストがあるため本曲（ループしないストリーム、ローディング画面）でのみ有効にし、選曲プレビューでは無効にしています。判定は `AudioMath.NeedsAccurateTime`（単体テスト）。`DebugLog=1` なら再生ログに `, 정확 시간` が付きます。

## 連動して動かす関数

このチャンネルはゲームの `_soundChannels`（Studio イベント辞書）の外にあるため、オリジナルが無視する場合でも一緒に動かす必要があります。オリジナル 5 つはすべて `ContainsKey` ガードがあり固有アドレス（ICF なし）です。

| オリジナル | MOD |
| --- | --- |
| `Stop(channel)` | Prefix: ストリーム停止・解放 |
| `Play` (公式曲) | Prefix: 既存のカスタムストリームが動いていれば漏れ・混線防止のため即座に `StopLocal(channel)` を呼び出し |
| `Pause(channel)` | Prefix: `setPaused(true)` |
| `Resume(channel)` | Prefix: `setPaused(false)` |
| `Resume(time, channel)` | Prefix: `AudioMath.TrySeekMs`（有限性・負値 0・長さ 1ms 手前まで）後に `setPosition` および再開 |
| `GetTimelinePosition(channel)` | Postfix: ストリーム位置を返す（再生完了時は `LengthSeconds` を維持, v2.4.6） |
| `GetGamePlayAudioLength` | Postfix: 曲長を返す ([PLAY_PIPELINE.md](PLAY_PIPELINE.md)) |

別途フックしないもの (2026-12-06 機械語確認): `StopAll()` はチャンネル列挙値ごとに `Stop(channel)` を直接呼ぶため上記の `Stop` フックを通ります。`SetTemporaryVolume(channel, volume)` はイベント音量を直接上書きしますが、呼び出し元がアドベンチャーセリフモジュール (`Adventure.Module.SoundModule`・`Dialogue.PlayBGM`) の 5 か所のみなのでカスタム楽曲とは無関係です。`PlayPreviewSound`・`SetPreviewVolume`・`StopPreviewSound` はオプション画面の音量スライダー専用です。

## 音量追従 & 終了処理

- シーン遷移: `SceneLoader.<FadeIn>` / `<FadeOut>` が毎フレーム `CurrectionVolume` を 1→0 / 0→1 に変更
- オプション変更: `ChangeVolume` (RVA `0x7DF860`)

どちらもオリジナルは Studio イベントにのみ `setVolume` します。`set_CurrectionVolume` (RVA `0x7E27B0`、誤字修正に備え `CorrectionVolume` フォールバック) と `ChangeVolume` の Postfix で、アクティブなカスタムストリームがあるときだけ (`Streams.Count > 0` 早期リターン, v2.3.6) `PatchResilience.CreateValueGetter` で読んだ `CurrectionVolume` を掛けて再適用します。
これがないと、選曲画面進入フェード中に始まったプレビューがその瞬間の音量で固定され小さく聞こえていました。
また、ゲーム終了 (`OnDeinitializeMelon`) 時は FMOD が既に整理中であるため、`Sound.release` を呼ばず管理リストだけ空にする `ForgetAll()` を呼び出して終了クラッシュを防ぎます (v2.4.2)。

## フック例外隔離 (v2.7.4)

上記の `Pause`・`Resume`・`Resume(time)`・`GetTimelinePosition`（プレイ中毎フレーム）・`set_CurrectionVolume`（シーン遷移フェード中毎フレーム）・`ChangeVolume` フックは例外をゲームメソッドへ漏らさず、初回のみ `[CustomAudio] 커스텀 음원 훅 실패` 警告を残します。ゲームアップデートで FMOD インターロップが変わっても一時停止・再開が止まったり `Player.log` が毎フレーム増えたりしません。音量はストリームごとに個別適用し、1 つ失敗しても残りは追従します。`Resume(time)` は時間が有限でなくシークできなくても再生を再開します（以前はカスタムストリームだけ一時停止のまま残っていた）。`SourceHygieneTests.MediaHooksAreGuarded` が新しいフックの隔離漏れを検出します。

## 失敗した方法

`SoundModuleForFMOD.PlayLocalSound` (programmer sound イベント) での再生: そのイベントのタイムラインが約 3 分固定だったため長い曲は途中から無音になり、その長さが `GetGamePlayAudioLength` に漏れて 186 秒でリザルトへ遷移してしまいました。
