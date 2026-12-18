[한국어](CUSTOM_TRACKS.md) · [English](../../docs-en/02-systems/CUSTOM_TRACKS.md) · [日本語](../../docs-ja/02-systems/CUSTOM_TRACKS.md) · [简体中文](../../docs-zh-CN/02-systems/CUSTOM_TRACKS.md)

# 커스텀 곡과 CUSTOM 탭

코드: `Core.cs`, `Managers/CustomTrackManager.cs`, `Features/CustomMusicSelect.cs`

## 왜 별도 탭인가

처음에는 `AllTrackSelector.GetList`에 커스텀 곡을 섞어 넣었습니다. ALL TRACKS에 공식 곡과 뒤섞여서 찾기 어려웠습니다.
그래서 카테고리 줄에 **CUSTOM** 탭을 하나 더 만들고, 그 탭을 고를 때만 커스텀 곡 목록을 돌려줍니다. 공식 카테고리는 그대로입니다.

## 탭 추가

| 훅 | 종류 | 하는 일 |
| --- | --- | --- |
| `CategorySelectController.LoadData` (RVA `0x605740`) | Postfix | 정적 리스트 `Categories`에 `"CUSTOM"` 추가 |
| `RhythmGameUtils.GetSelectableCategoty` (RVA `0x6B72C0`) | Postfix | 반환 배열 끝에 `"CUSTOM"` 추가 |

탭 이름 표시는 게임의 `CategorySelectViewer.GetCategoryDisplayName`이 알아서 대문자로 보여 줍니다.

## 목록 만들기

`TrackSelectController.GetTracks(string category)` (RVA `0x617CF0`) Prefix:

```text
category == "CUSTOM" ?
  ├─ 아니오 → 원본 실행 (return true)
  └─ 예 → 캐시가 없으면
           1. GetAllTracks()에서 "Starting Point"(TrackData) → 첫 TrackData → 첫 곡 순으로 틀(template)을 고름 (대체 시 경고)
           2. CustomTrackManager.CreateCustomTrackList(template)
                앨범마다 new TrackLoader.TrackData { TrackID, DisplayName, Composer, Category="CUSTOM",
                  DisplayBPM, solarLevels/lunarLevels(=info.txt 난이도), BGAOffset·VisibilityID·UnlockID·
                  UpdateData·ArtistInfos는 틀에서 복사 }
           3. MediaOverrideManager.PreloadAll(자켓 백그라운드 디코딩)
         → 캐시를 __result로, return false
```

- 틀을 쓰는 이유: `TrackData`에는 화면이 기대하는 필드가 많습니다. 빈 객체로 만들면 일부 화면이 NRE를 냅니다.
- 난이도 배열 길이는 틀을 따릅니다(보통 4). info.txt 난이도가 모자라면 틀 값, 그것도 없으면 `"10"`.
- 같은 목록을 다시 쓰므로 탭을 오갈 때 비용이 없습니다. `CUSTOM` 탭 진입 시 `RefreshIfChanged()`로 `hwa\` 루트와 직계 곡 폴더의 파일 목록·크기·수정 시각(열거 결과 속성, 파일별 stat 없음)을 접은 값을 비교해 바뀌었을 때만 재스캔합니다(1초에 한 번만 확인). 2026-11-20 전에는 폴더 수정 시각만 봐서 `info.txt` 제자리 저장이 반영되지 않았습니다.
- **증분 재스캔 (v2.3.4):** 폴더별 지문(파일 이름·크기·수정 시각)이 지난 스캔과 같은 곡은 `info.txt`·BMS를 다시 읽지 않고 앨범을 재사용합니다. v2.3.5부터 전체 지문도 같은 한 번의 디렉터리 순회에서 계산합니다(전에는 부팅 2회·재스캔 3회 열거).
- **`hwa\` 폴더 삭제 감지 (v2.10.2):** 게임 실행 중 `hwa\` 폴더를 지우거나 옮기면 지문이 `0`(스캔의 빈 결과와 같은 값)이 되어 다음 CUSTOM 탭 진입 때 목록이 비워집니다. 전에는 지문 계산 예외를 "안 바뀜"으로 보아 사라진 곡이 남아 있었습니다.
- **진단 로그 (v2.11.46):** 새로 읽은 곡마다 노트 없음·음원 없음·지원하지 않는 형식(`HwaScan.FindProblem`)을 `확인 필요:` 경고 한 줄로, 차트가 없어 건너뛴 폴더는 이름 목록으로 남깁니다. 바뀌지 않아 재사용한 곡은 다시 알리지 않습니다.
- **안쪽 폴더 (v2.11.44):** 직계 하위 폴더에 차트가 없으면 그 안쪽 폴더를 한 단계 더 봅니다(`HwaStamp.InnerSongDirs`). 스캔과 변경 확인 지문이 같은 함수를 쓰므로 안쪽 곡을 고쳐도 재스캔됩니다. `__MACOSX`는 건너뜁니다.
- **잠긴 파일 (v2.11.42):** 스캔 순간 편집기·백신이 차트나 곡 정보를 독점으로 열고 있으면 20·40ms 간격으로 두 번 더 읽고, 그래도 안 되면 지난번에 읽은 값(처음이면 기본값)을 보여 줍니다. 이런 곡은 재사용 기록에 넣지 않고 다음 CUSTOM 탭 진입 때 다시 읽습니다(연달아 5번까지).
- **자켓 교체 (v2.3.4):** 자켓 캐시 키 = 곡 ID + 자켓 파일 크기·수정 시각(`JacketStamp`). 같은 이름 그림을 바꿔도 CUSTOM 탭 재진입(재스캔) 뒤 새로 읽습니다.

## 결과 → 목록 복귀 위치

문제: `SelectTrack`(RVA `0x619510`)이 `"LastSelectedTrack"` 플래그에 곡 ID를 저장하고, `LoadData`(RVA `0x618500`)가 그 ID를 **공식 곡 목록(AllTracks)**에서 찾습니다. 커스텀 ID는 못 찾아서 목록 첫 곡으로 돌아갔습니다.

해결 (`CustomMusicSelect.cs`):
- `SelectTrack` Postfix / `GotoPlayScene` Prefix: 마지막 커스텀 곡 ID를 기억 (공식 곡을 고르면 지움)
- `LoadData` Postfix: CUSTOM 목록에서 같은 ID의 `ITrack`을 찾아 `SelectedTrack`에 넣음

게임을 다시 켜면 기억이 없어 원래대로 첫 곡에서 시작합니다.

## 다국어 곡 정보 및 메타데이터

`Loaders/TrackInfoParser.cs`(곡 정보 텍스트), `Loaders/BmsParser.cs`(BMS 헤더), `Loaders/TextDecoder.cs`(인코딩)가 제목·아티스트·난이도를 읽습니다. 2026-11-09 감사에서 찾은 문제를 같은 날 고쳤습니다([AUDIT_2026-11-09.md](../03-development/AUDIT_2026-11-09.md) 1장, 오프라인 테스트 49개 통과).

**제목/아티스트 우선순위:** 곡 정보 텍스트에서 읽은 값 → BMS `#TITLE`/`#ARTIST` → 폴더 이름(아티스트는 `Custom Artist`). BMS 값은 텍스트에서 **값을 못 읽었을 때만** 씁니다. sxtg2 차트 대부분이 템플릿 값 `#TITLE test`를 갖고 있기 때문입니다(2026-11-08 PR #14).

**곡 정보 텍스트** (`{차트 이름}.txt` → `trackinfo.txt` → `info.txt` → 첫 `.txt`):
- 한 줄에 `키: 값`. 구분자는 반각 `:`와 전각 `：` 중 먼저 나오는 것(값 안의 콜론은 그대로 남음).
- 키는 소문자로 바꾼 뒤 비교. 같은 항목이 여러 번 나오면 **처음 값**을 씁니다.
  - 곡 제목: `곡 제목`, `곡제목`, `title`, `曲名`, `歌名`, `标题`, `標題`, `タイトル`(부분 일치), `제목`, `曲目`(정확 일치)
  - 아티스트: `아티스트`, `artist`, `composer`, `艺术家`, `藝術家`, `曲师`, `曲師`, `작곡`, `作曲`, `作者`, `アーティスト`(부분 일치)
  - 난이도: `난이도`, `difficulty`, `level`, `难度`, `難度`, `等级`, `等級`, `難易度`, `レベル`(부분 일치)
- 무시하는 키: 부제·채보자(`sub`, `副`, `부제`, `谱`, `譜`, `chart`, `채보` 포함), 작사·편곡·영상/그림 크레딧(`作词`, `作詞`, `작사`, `lyric`, `编曲`, `編曲`, `편곡`, `arrange`, `bga`, `illust`, `イラスト`, `jacket` 포함 — 단 `作曲`/`composer`/`작곡`도 들어 있으면(`作词/作曲`) 아티스트로 읽음). `BGA作者`가 `作者`로 아티스트에 잡히던 문제는 v2.3.5에서 해결.
- 난이도 구분자: `,` `，` `、` `/` `／` `;` `；` 공백·탭·전각 공백. 전각 숫자 `１０`도 읽음. 숫자에 붙은 글자는 무시(`9+`, `Lv.9`, `Comet 3 / Nova 6`). 읽을 수 없는 자리(`-`, `0`, 음수, `없음`)는 **자리를 유지한 채** 틀 곡 값을 씀(v2.11.41). v2.3.5~v2.11.40은 그런 값을 버려 `3, 6, 9+, 12`의 QUASAR 12가 SUPERNOVA 자리로 밀렸음.

**인코딩 (`TextDecoder`):** BOM(UTF-32/UTF-8/UTF-16)이 있으면 그대로, 없으면 엄격한 UTF-8. UTF-8이 아니면 차례로 시도해 오류 없이 풀리는 첫 인코딩을 씀.
- "시스템 ANSI"는 메모장의 ANSI와 같은 Windows 시스템 로캘(제어판 "유니코드를 지원하지 않는 프로그램용 언어", `GetACP`)입니다. v2.7.2까지는 .NET 표시 언어의 코드 페이지를 써서, 표시 언어가 영어·시스템 로캘이 한국어인 PC에서는 CP949 파일이 GBK로 먼저 풀려 중국어 글자로 깨졌습니다(v2.7.3 수정). 시스템 로캘이 CJK가 아니면 표시 언어 값, 그것도 아니면 후보에서 뺍니다.
- 곡 정보: 시스템 ANSI(한국어 Windows = CP949, 중국어 = GBK; CJK 2바이트 코드 페이지일 때만) → GBK(936) → Big5(950) → Shift-JIS(932) → CP949.
- BMS: Shift-JIS(932, BMS 관례) → 시스템 ANSI → CP949 → GBK. 그래도 `#TITLE`/`#ARTIST`에 깨진 글자(U+FFFD)가 남으면 그 값은 버리고 폴더 이름을 씀.
- 반각 가타카나 보류(v2.6.3): 어느 후보의 결과에 반각 가타카나(`ｱ`~`ﾟ`)만 있고 전각 가나·한자가 하나도 없으면, CP949 한글(예: `봄날` → `ｺｽｳｯ`)을 Shift-JIS로 잘못 푼 것일 수 있어 보류합니다. 뒤 후보 중 한글이 ⅔ 이상인 결과가 나오면 그것을, 없으면 보류한 결과를 씁니다. v2.11.40부터는 Shift-JIS 결과에 한자가 섞여 있어도 원본 바이트에 `0x81~0x9F`가 하나도 없으면 똑같이 보류합니다(`사랑했지만` → `ｻ邯鉎ﾟﾁｸ`처럼 드문 한자가 섞여 빠져나가던 경우. 한국 곡 제목 28개로 재 보니 5개가 깨졌고 지금은 0개).
- 한계: CJK 2바이트 인코딩끼리는 바이트 범위가 겹쳐 "오류 없이 풀림"만으로 구분이 안 됩니다. 한국어 PC에서 GBK 파일은 CP949로 풀려 엉뚱한 한글이 됩니다. 남에게 받은 파일은 UTF-8로 저장하세요.
- 게임 언어가 한국어·일본어·영어뿐이라 간체 전용 글자는 □로 보일 수 있습니다(실기 미확인).

**`NormalizeMetadataText` (제목·아티스트·폴더 이름에 적용):**
- 전각 공백 `　` → 반각 공백, 연속 공백 하나로, 앞뒤 공백 제거. 한글·한자·가나는 바꾸지 않습니다.
- 축약형 사이 공백 제거: `you'  re` → `you're`, `don ' t` → `don't`, `it ' s` → `it's`, `I ’ m` → `I'm`, `rock '  n '  roll`/`Rock ‘n’ Roll` → `rock 'n' roll`, `3 o ' clock` → `3 o'clock`, `D ' Arc` → `D'Arc`.
- 따옴표 문자 `'` `’` `‘` `` ` `` `＇` `′`가 이 패턴에 걸릴 때만 `'`로 바뀝니다(패턴 밖의 따옴표는 그대로).
- 바꾸지 않는 것(오탐 방지, 실측): `Guns N' Roses`(따옴표 앞 공백이 없으면 접두사로 보지 않음), `Mister 'T'`, `the 'S' Club`, `M 'Hello'`(따옴표로 감싼 말), `Livin' On A Prayer`, `L'Arc~en~Ciel`.

## 커스텀 곡 판별

`SixtarGlobal.GotoPlayScene` Prefix에서 아래 중 하나면 커스텀 곡입니다.
- `track.Category`가 `"CUSTOM"` (대소문자 무시, v2.3.3~)
- `track.TrackID`가 `CUSTOM_`으로 시작 (대소문자 무시). 판정은 `HwaScan.IsCustomTrackId` 하나로, 곡 ID 생성(`HwaScan.TrackIdFor`)·곡 선택 위치 복원(`CustomMusicSelect`)·음원 이름 해석(`AudioMath.TryParseAudioName`)이 같은 접두어 상수 `HwaScan.TrackIdPrefix`를 쓴다(v2.10.5).
- 빈 hwa 폴더용 시험 곡(`Starting Point (Custom 1-Note)`)은 ID가 `CUSTOM_1NOTE_DEFAULT`라 위 접두어 규칙으로 판별된다(표시 이름은 보지 않음).

판별되면 `Core.IsCustomTrackActive = true`, `CustomTrackManager.CurrentSelectedAlbum` = 그 앨범.
`GotoPlayScene` Prefix에서 `CustomMarathon.OnPlayStarting` 직전에 `ModConfig.ReloadIfChanged()`를 호출하므로 `config.txt`의 `CustomMarathon` 변경이 다음 곡부터 즉시 반영됩니다.
`GotoMusicSelect` Postfix에서 둘 다 해제합니다(마라톤으로 다음 곡에 넘어갈 때는 유지).
