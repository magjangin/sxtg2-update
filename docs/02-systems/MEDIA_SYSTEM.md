[한국어](MEDIA_SYSTEM.md) · [English](../../docs-en/02-systems/MEDIA_SYSTEM.md) · [日本語](../../docs-ja/02-systems/MEDIA_SYSTEM.md) · [简体中文](../../docs-zh-CN/02-systems/MEDIA_SYSTEM.md)

# 자켓과 BGA

코드: `Managers/MediaOverrideManager.cs`, `Loaders/PngDecoder.cs`, `Features/CustomBga.cs`, `Features/CustomJackets.cs`

## 자켓 로딩

| 경로 | 언제 | 방식 |
| --- | --- | --- |
| `RequestAlbumSprite` | 곡 선택(가운데, 목록 행) | 비동기: 작업 스레드에서 `PngDecoder`로 RGBA 디코딩 → 메인 스레드에서 `TextureFromRgba` 한 번 업로드 → 콜백 |
| `PreloadAll` | CUSTOM 탭 첫 진입·`hwa\` 재스캔 | 모든 자켓을 하나씩 백그라운드 로드(진행 중에 재스캔되면 끝난 뒤 새 목록으로 이어서, v2.6.4) |
| `GetOrCreateAlbumSprite` | 로딩·일시정지·결과 | 캐시 조회 (없으면 동기 `LoadImage`) |

- 1080p PNG를 메인 스레드에서 `ImageConversion.LoadImage`하면 50~100ms 멈춥니다. 그래서 비동기로 바꿨습니다.
- Unity 자체 비동기 경로(`DownloadHandlerTexture`)는 이 빌드에서 생성자가 빠져 있어 못 씁니다.
- `PngDecoder`는 비인터레이스 PNG의 8비트(색 형식 0/2/3/4/6), 16비트(0/2/4/6, 상위 바이트), 1/2/4비트(회색조 0·팔레트 3)를 지원(16비트·저비트는 v2.6.3부터, 전엔 메인 스레드 `LoadImage`로 자켓마다 50~100ms 끊김). 그 밖(JPG, 인터레이스, 회색조/RGB `tRNS`, 4천만 픽셀 초과 `MaxPixels`, 손상된 zlib)은 `false`를 돌려주고 `LoadImage`로 대신합니다. v2.3.5부터 작업 스레드가 이미 읽은 바이트를 그대로 넘겨 메인 스레드에서 파일을 다시 읽지 않습니다(파일 I/O 실패 시에도 메인 스레드 동기 재읽기를 건너뜀, v2.4.8).
- 자켓 파일은 공유 모드(`TextDecoder.ReadAllBytesShared`)로 읽습니다(v2.6.4). 전엔 `File.ReadAllBytes`라 이미지 편집기가 쓰기로 열어 둔 자켓은 읽기 실패가 실패 기록에 남아 다음 `hwa\` 재스캔 전까지 기본 자켓이었습니다.
- `TryGetCachedSprite`로 곡 선택·목록 행 캐시 히트 시 람다 할당과 중복 `op_Equality`를 생략합니다(v2.4.8).
- RGBA(색 형식 6)는 행 단위 한 번 복사(v2.3.5, 1080p당 `Buffer.BlockCopy` 207만 회 → 1,080회).
- 캐시 키 = 곡 ID + 자켓 파일 크기·수정 시각(`JacketStamp`, v2.3.4). 비동기 해독 도중 동기 경로가 먼저 캐시를 채웠으면 텍스처를 또 만들지 않습니다(v2.3.5).

## 자켓을 붙이는 곳

모두 게임이 `Track/{id}` 번들에서 스프라이트를 비동기로 읽어 콜백에서 대입하는 곳입니다. 커스텀 ID는 null이 들어가 흰 박스/빈 칸이 되므로 그 뒤에 다시 붙입니다.

| 화면 | 훅 |
| --- | --- |
| 곡 선택 가운데 큰 자켓 | `TrackInfoViewer.Set` Postfix |
| 곡 선택 오른쪽 목록 행 | `TrackObject.SetTrack` + `TrackObject.__c__DisplayClass18_0._LoadThumbnail_b__1` Postfix |
| 로딩 | `PlayLoadingManager.OnLoadResource_Travel` + `DisplayClass34_0._b__2/_b__4` Postfix |
| 일시정지 | `Play.Pause.TrackInfoViewerModule.Set` Postfix + 0.1/0.4/1.0초 뒤 재적용 |
| 결과 | `Result.TrackInfoModule.DisplayClass13_0._Show_b__3/_b__4`, `TravelBackgroundModule.DisplayClass5_0._InitializeModule_b__1` |
| 플레이 배경 | `BackgroundUIProcessor.Initialize` Postfix + 재적용 코루틴 |

일시정지·플레이 배경은 콜백 대신 재적용 코루틴을 씁니다. 그 콜백(`_Set_b__3_1`, `<Initialize>b__1`)이 다른 함수 여러 개와 코드를 공유(ICF)해서 패치하면 엉뚱한 화면에서 실행되기 때문입니다.

> 목록 행 자켓 칸은 **있습니다.** 예전 기록에 "목록 프리팹에 자켓 Image 없음"이라 적혀 있어 2026-10-30 정리 때 훅을 지웠다가, 실제 화면에서 빈 칸이 나와 바로 복구했습니다.

### 훅 예외 격리 (v2.7.4)

자켓·BGA 훅(곡 선택 가운데·목록 행·로딩·일시정지·결과 화면, `BackgroundUIProcessor` 초기화·영상 콜백·`IsVideoPlayable`)은 예외를 게임 메서드로 내보내지 않습니다. 첫 번만 `[Jacket] 커스텀 자켓 적용 실패`/`[BGA] 커스텀 BGA 처리 실패`를 경고하고 그 화면은 게임 기본 동작으로 갑니다. 전에는 업데이트로 UI 필드가 바뀌면 목록 행(`TrackObject.SetTrack`) 예외가 스크롤마다 새어 곡 목록이 깨질 수 있었습니다.

## BGA (영상)

게임 원래 BGA 경로는 VideoClip 전용입니다.

```text
BackgroundUIProcessor.Initialize → Track/{id} 번들 → <Initialize>b__2(VideoClip)
  bgaPlayer.clip = vc     ← 커스텀은 null. 이 대입이 source를 Clip으로 되돌려 URL이 지워짐
  Prepare()
PlayBGA / PauseBGA / IsVideoPlayable: clip == null 이면 바로 return
```

모드:
- `Initialize` Postfix와 `b__2` Postfix에서 `clip = null` → `source = Url` → `url = 절대경로` 순서로 다시 설정 (`OverrideBGA`)
- `IsVideoPlayable` getter Postfix: true
- `PlayBGA` / `PauseBGA` Prefix: 원본 로직(시작 예약, 일시정지 예약, 지연, 자켓 숨김)을 clip 검사만 빼고 그대로 재현. 지연 재생 코루틴은 세대 번호(`_playSeq`)로 무효화해, 대기 중 일시정지·재초기화되면 깨어나도 재생하지 않음(v2.3.5)
- 영상이 노래보다 짧아 먼저 끝난 뒤 일시정지했다가 풀면 마지막 화면을 그대로 둠(v2.13.3). 게임은 재개할 때도 `PlayBGA`를 부르는데, `VideoPlayer.Play()`는 끝난 영상을 처음부터 다시 틀기 때문. "재생을 시켰고 준비도 됐는데 `isPlaying`이 거짓"이면 끝난 것으로 보고, `Initialize`에서 기록을 지움

경로는 반드시 절대경로입니다. 상대경로면 VideoPlayer가 `*_Data\hwa\…`에서 찾고 `WindowsMediaFoundation received empty file`을 냅니다.
