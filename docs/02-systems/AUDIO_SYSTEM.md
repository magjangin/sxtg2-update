[한국어](AUDIO_SYSTEM.md) · [English](../../docs-en/02-systems/AUDIO_SYSTEM.md) · [日本語](../../docs-ja/02-systems/AUDIO_SYSTEM.md) · [简体中文](../../docs-zh-CN/02-systems/AUDIO_SYSTEM.md)

# 오디오 (FMOD Core 스트림)

코드: `Managers/CustomAudioManager.cs`, `Core.SoundModuleForFMOD_Play_Patch`

## 게임이 소리를 내는 방식

| 장면 | 호출 |
| --- | --- |
| 곡 선택 프리뷰 | `ISoundModule.Play("preview_" + trackID, BGM)` |
| 플레이 | `ISoundModule.Play(trackID, Game)` |

`SoundModuleForFMOD.Play`(RVA `0x7E11E0`)는 `event:/{audioName}` FMOD Studio 이벤트를 만듭니다. 커스텀 ID에는 이벤트가 없어 `EventNotFoundException`이 나고 무음입니다.

## 모드가 하는 일

`Play` Prefix에서 이름이 `CUSTOM_…`(또는 `preview_CUSTOM_…`)이면:

```text
module.Stop(channel)                                    이전 스트림 정리
RuntimeManager.CoreSystem.createStream(path, CREATESTREAM | (프리뷰 ? LOOP_NORMAL : LOOP_OFF) | (본곡 .mp3/.mp2 ? ACCURATETIME : 0))
core.playSound(sound, masterGroup, paused: true)
channel.setVolume(module.GetVolume(ch) * CurrectionVolume(동적 getter))
position(곡 길이 비율) > 0 이면 setPosition(AudioMath.StartMs: 길이 × position, 끝 1ms 앞까지)
프리뷰면 channel.setLoopCount(-1)
channel.setPaused(false)
return false
```

프리뷰 파일: `demo.*` → `music.*` → 첫 오디오 파일. 경로는 `Path.GetFullPath`.

- `position`은 초가 아니라 곡 길이에 대한 비율입니다. 원본도 `EventDescription.getLength × position`을 `setTimelinePosition`에 넣습니다(2026-12-06 역어셈블 확인).
- **프리뷰는 반복합니다(v2.6.4, 실기 미확인).** 곡 선택 `SoundController`는 `Play` 한 번 뒤 위치를 보지 않고 FMOD 이벤트에 재생을 맡깁니다. 전에는 프리뷰도 `LOOP_OFF`라 `demo.*`(보통 15~30초)가 끝나면 곡을 다시 고를 때까지 무음이었습니다. 본곡(`Game` 채널)은 곡 길이·종료 판정(`GetStreamLength`) 때문에 반복하지 않습니다.
- **MP3 본곡은 `ACCURATETIME`으로 엽니다(v2.10.7, 실기 미확인).** MPEG 음원은 이 모드 없이 열면 길이(`Sound.getLength`)와 위치 이동(`Channel.setPosition`)이 비트레이트로 추정한 값이라, 가변 비트레이트(VBR) 파일은 곡 끝 판정(`max(노트 끝 + 3초, 스트림 길이)`)이 늦거나 빨라지고 일시정지 뒤 `Resume(time)`·시작 위치가 채보와 어긋날 수 있습니다. 열 때 파일을 한 번 훑는 비용이 있어 본곡(반복하지 않는 스트림, 로딩 화면)에만 켜고, 곡 선택 프리뷰에는 켜지 않습니다. 판정은 `AudioMath.NeedsAccurateTime`(단위 테스트). `DebugLog=1`이면 재생 로그에 `, 정확 시간`이 붙습니다.

## 같이 구동하는 함수

이 채널은 게임의 `_soundChannels`(Studio 이벤트 사전) 밖에 있으므로, 원본이 무시하는 경우에도 같이 움직여야 합니다. 원본 다섯 개는 모두 `ContainsKey` 가드가 있고 고유 주소(ICF 없음)입니다.

| 원본 | 모드 |
| --- | --- |
| `Stop(channel)` | Prefix: 스트림 정지·해제 |
| `Play` (공식 곡) | Prefix: 기존 커스텀 스트림이 돌고 있으면 누수/혼선 방지를 위해 즉시 `StopLocal(channel)` 호출 |
| `Pause(channel)` | Prefix: `setPaused(true)` |
| `Resume(channel)` | Prefix: `setPaused(false)` |
| `Resume(time, channel)` | Prefix: `AudioMath.TrySeekMs`(유한성·음수 0·길이 1ms 앞까지) 후 `setPosition` 및 재개 |
| `GetTimelinePosition(channel)` | Postfix: 스트림 위치 반환 (재생 완료 시 `LengthSeconds` 유지, v2.4.6) |
| `GetGamePlayAudioLength` | Postfix: 곡 길이 반환 ([PLAY_PIPELINE.md](PLAY_PIPELINE.md)) |

따로 훅하지 않는 것(2026-12-06 기계어 확인): `StopAll()`은 채널 열거값마다 `Stop(channel)`을 직접 불러 위 `Stop` 훅을 지나갑니다. `SetTemporaryVolume(channel, volume)`은 이벤트 볼륨을 직접 덮어쓰지만 호출자가 어드벤처 대사 모듈(`Adventure.Module.SoundModule`·`Dialogue.PlayBGM`) 5곳뿐이라 커스텀 곡과 무관합니다. `PlayPreviewSound`·`SetPreviewVolume`·`StopPreviewSound`는 옵션 화면 볼륨 슬라이더 전용입니다.

## 볼륨 따라가기 & 종료 처리

- 씬 전환: `SceneLoader.<FadeIn>` / `<FadeOut>`이 매 프레임 `CurrectionVolume`을 1→0 / 0→1로 바꿈
- 옵션 변경: `ChangeVolume`(RVA `0x7DF860`)

둘 다 원본은 Studio 이벤트에만 `setVolume`합니다. `set_CurrectionVolume`(RVA `0x7E27B0`, 오타 수정 대비 `CorrectionVolume` 폴백)과 `ChangeVolume` Postfix에서 활성 커스텀 스트림이 있을 때만(`Streams.Count > 0` 조기 반환, v2.3.6) `PatchResilience.CreateValueGetter`로 읽은 `CurrectionVolume`을 곱해 다시 적용합니다.
이게 없으면 곡 선택 진입 페이드 중에 시작된 프리뷰가 그 순간 볼륨으로 굳어 작게 들렸습니다.
또한 게임 종료(`OnDeinitializeMelon`) 시에는 FMOD가 이미 정리 중이라 `Sound.release`를 부르지 않고 관리 목록만 비우는 `ForgetAll()`을 호출해 종료 크래시를 막습니다(v2.4.2).

## 훅 예외 격리 (v2.7.4)

위 `Pause`·`Resume`·`Resume(time)`·`GetTimelinePosition`(플레이 중 매 프레임)·`set_CurrectionVolume`(장면 전환 페이드 중 매 프레임)·`ChangeVolume` 훅은 예외를 게임 메서드로 내보내지 않고 첫 번만 `[CustomAudio] 커스텀 음원 훅 실패` 경고를 남깁니다. 게임 업데이트로 FMOD 인터롭이 바뀌어도 일시정지·재개가 끊기거나 `Player.log`가 프레임마다 쌓이지 않습니다. 볼륨은 스트림마다 따로 적용해 하나가 실패해도 나머지는 따라갑니다. `Resume(time)`은 시간이 유한하지 않아 위치를 옮길 수 없어도 다시 재생합니다(전에는 커스텀 스트림만 일시정지로 남음). `SourceHygieneTests.MediaHooksAreGuarded`가 새 훅의 격리 누락을 잡습니다.

## 실패했던 방법

`SoundModuleForFMOD.PlayLocalSound`(programmer sound 이벤트)로 재생: 그 이벤트 타임라인이 약 3분 고정이라 긴 곡은 중간부터 무음이었고, 그 길이가 `GetGamePlayAudioLength`로 새어 186초에 결과로 넘어갔습니다.
