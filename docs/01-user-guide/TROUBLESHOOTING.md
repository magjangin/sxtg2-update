[한국어](TROUBLESHOOTING.md) · [English](../../docs-en/01-user-guide/TROUBLESHOOTING.md) · [日本語](../../docs-ja/01-user-guide/TROUBLESHOOTING.md) · [简体中文](../../docs-zh-CN/01-user-guide/TROUBLESHOOTING.md)

# 문제 해결

먼저 볼 로그 두 개:

| 로그 | 위치 | 들어 있는 것 |
| --- | --- | --- |
| MelonLoader | `{게임}\MelonLoader\Latest.log` | 모드 메시지(`[SixtarGateMod]`), 패치 적용 수 |
| Unity | `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log` | 게임 내부 예외(NRE), FMOD 오류, 서버 통신 (`Player-prev.log` = 이전 실행) |

시작할 때 `[Harmony] 패치 N개 모두 적용 완료`가 보이면 모드는 정상 로드된 것입니다.

## 증상별

### CUSTOM 탭이 없다
- `Latest.log`에 `[CustomCategory] 카테고리 목록에 'CUSTOM' 탭 추가 완료`가 있는지 확인.
- 패치 실패 줄(`[Harmony] 패치 '...' 실패`)이 있으면 게임이 업데이트되어 함수가 바뀐 것입니다. 시작 로그의 `[UpdateGuard] 검증되지 않은 게임 빌드`도 함께 보세요.
- `[Harmony/ICFGuard] '…' 건너뜀: 네이티브 주소 0x…를 메서드 N개가 공유함`은 게임 업데이트로 그 함수가 다른 함수와 같은 코드로 합쳐졌다는 뜻입니다. 모드가 엉뚱한 곳에서 실행되지 않게 일부러 뺀 것이라, 그 기능만 동작하지 않습니다.
- `[Harmony] 필수 패치 빠짐: … — (결과)`가 있으면 그 결과(오프라인 부팅 정지, 곡 시작 안 됨 등)가 실제로 일어납니다. 모드를 새 빌드에 맞게 고쳐야 합니다.
- `[UpdateGuard] 매니페스트는 빌드 …인데 GameAssembly가 기록(…바이트, PE …)과 다름`은 `.acf`를 고쳐 업데이트를 막았거나 게임 파일이 바뀐 경우입니다(크기가 같은 빌드 `26455233` vs `26945073`도 PE `TimeDateStamp`로 구별합니다).
- `[UpdateGuard] 업데이트 점검 결과:` 한 줄이 요약입니다. `정상 (검증된 빌드 …)` 또는 `정상 (이 PC에서 실기 플레이로 확인된 빌드: 날짜 곡)`이면 문제없습니다. 검증 안 된 빌드라고 나오면 커스텀 곡 1곡을 결과 화면까지 플레이해 보세요. 게임 내부 예외 없이 끝나면 모드가 그 빌드를 이 PC에 확인으로 기록합니다(`UserData\SixtarGateMod.BuildState.txt`의 `verifiedPlay=`). 이 파일을 지워도 안전합니다(다음 실행에 다시 기록). MelonLoader를 올린 뒤 첫 실행에서 `MelonLoader/Il2CppInterop 버전 A → B`가 나오는 것은 정상이며, 커스텀 곡 1곡을 다시 결과 화면까지 플레이하면 확인 기록이 새로 남습니다.

### "업데이트된 것 같다" — 무엇이 바뀌었는지 가르기
로그 위쪽 세 줄로 게임·런타임·모드 중 무엇이 바뀌었는지 가릅니다.

| 확인할 줄 | 바뀐 것 |
| --- | --- |
| `[UpdateGuard] 게임 빌드 N (…)` | **게임**. N이 `26945073`이 아니거나 "검증되지 않은 빌드"면 게임이 업데이트된 것입니다. `Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다`는 아직 적용 전. |
| `[Boot] 실행 환경: .NET …, MelonLoader …` (v2.11.54) | **런타임·로더**. .NET 주 버전은 6이어야 합니다. 맨 위 `Using HostFXR Path: …\fxr\11.0.1\…`처럼 호스트 번호만 바뀐 것은 새 .NET 설치일 뿐이고, 런타임은 MelonLoader 설정(`rollForward: LatestMinor`)대로 .NET 6에 머뭅니다. |
| 같은 줄의 `모드 파일 SixtarGateMod.dll (날짜, 크기)`와 배너의 `v…` | **모드**. 릴리즈 빌드(`tools/release.ps1`)는 게임 폴더에 복사하지 않으므로, `Mods\`의 DLL이 오래된 버전일 수 있습니다. |

### 다른 모드와 함께 쓸 때
- 부팅 끝에 `[Harmony/Owners] 다른 모드(…)도 이 모드가 패치한 게임 메서드 N개를 패치함 — 동작이 겹칠 수 있음: …`이 뜨면 `Mods\`에 같은 메서드를 고치는 다른 모드가 함께 들어 있는 것입니다(v2.11.53). 예: `SixtarGatePractice.dll`도 `SoundModuleForFMOD.Play`를 후킹합니다. 커스텀 음원·곡 종료 시점이 이상하면 다른 모드를 빼고 다시 확인하세요.
- Harmony를 쓰지 않는 방식(네이티브 후킹)으로 고치는 모드는 이 경고에 잡히지 않습니다.

### 곡이 목록에 안 나온다
- 폴더 안에 `.bms`/`.bme`/`.bml`이 있는지. 차트가 없는 폴더는 안쪽 폴더를 한 단계만 더 봅니다(`hwa\곡\곡\`은 되고 `hwa\모음\곡\차트\`는 안 됨, v2.11.44).
- 게임 켠 뒤에 `hwa\`에 곡 폴더를 추가했다면 다른 탭에 갔다가 `CUSTOM` 탭으로 다시 들어오면 자동 재스캔됩니다(안 보이면 재시작).
- 로그 `[CustomTrackManager] 검색 완료: 커스텀 곡 N곡 발견`의 숫자를 확인하세요.
- `[BmsParser] BMS 파일 해석 실패 '…': 파일이 너무 큽니다(…바이트, 텍스트 상한 33,554,432바이트)`는 확장자만 `.bms`인 큰 파일(이름을 잘못 붙인 음원·영상 등)입니다. 차트·`info.txt`·`config.txt`는 32MB까지만 읽습니다(v2.11.57). 실제 차트는 수 MB를 넘지 않습니다.
- `자켓 파일 읽기 실패 '…': 파일이 너무 큽니다(…바이트, 이미지 상한 67,108,864바이트)` 또는 `이미지 파일을 읽지 않음: …`은 64MB를 넘는 자켓·노트 스킨 이미지입니다(v2.12.20). 그 이미지만 기본 그림으로 두고 넘어갑니다. 이미지 편집기에서 크기를 줄여(예: 1024×1024 PNG/JPG) 다시 저장하세요.
- `차트(.bms/.bme/.bml)가 없어 건너뛴 폴더 N개: …`에 그 곡 폴더 이름이 있으면 차트 파일이 없거나 너무 깊은 곳에 있는 것입니다(v2.11.46).

### 곡 제목·아티스트·난이도가 이상하다 (`test`, 폴더 이름, 깨진 글자)
- 제목이 `test`: 곡 정보 파일에서 제목을 못 읽어 sxtg2 차트의 `#TITLE test`가 쓰인 것입니다. 키 이름과 `키: 값` 형식을 확인하세요.
- 글자가 깨지면 파일을 UTF-8로 다시 저장하세요. 다른 나라 PC에서 "ANSI"로 저장한 파일(예: 한국어 PC에서 GBK 파일)은 자동 판별이 틀릴 수 있습니다.
- 난이도가 틀 곡 값으로 나오면 숫자 사이 구분자를 확인하세요(`,` `，` `、` `/` `;` 공백만 인식). `-`나 `0`으로 적은 자리는 일부러 틀 곡 값을 씁니다.
- 같은 항목이 여러 번 있으면 처음 값을 씁니다. 상세는 [CUSTOM_TRACKS.md](../02-systems/CUSTOM_TRACKS.md).
- 폴더 이름이 `A B`와 `A_B`처럼 곡 ID가 겹치면 나중 폴더 ID에 `_2`가 붙고 `Latest.log`에 경고가 남습니다.

### 플레이가 로딩 화면에서 멈춘다
- `Player.log`에서 `NullReferenceException`과 `LoadBank`를 찾으세요. 커스텀 곡인데 뱅크 조회를 건너뛰지 못한 경우입니다.
- `Latest.log`에 `[CustomChart] '…'의 FMOD 뱅크/SXGTBIN 조회를 건너뛰고 로컬 BMS(…자)로 Renewal_Play 진입`이 있어야 합니다.
- 오프라인에서 플레이 직후 멈추면 `Player.log`의 `UnitySessionModule`/`get_IsConnect` NRE를 보세요([OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md)).

### 노트가 이상하다 / 하나도 없다
- sxtg2 형식인지 게임 형식인지 자동 판별합니다([BMS_CONVERSION.md](../02-systems/BMS_CONVERSION.md)). 채널 16이나 값 02/03/04/05가 있고 19, 5x 채널에 값이 없으면 sxtg2로 봅니다. 채널 16을 쓰는 sxtg2 차트에 실수로 찍힌 19·5x 줄은 무시합니다(v2.11.48).
- 롱노트 하나가 안 나오면 로그에서 `짝 없는 롱노트 표시`를 찾아보세요(v2.11.49). 시작(`02`)이나 끝(`03`)만 찍힌 마디와 채널이 적혀 있습니다.
- 노트가 **하나만** 나오면 게임이 차트를 거부해 1노트로 대체한 것입니다(`[CustomChart] 게임 BMS 해석기가 차트를 거부함`). v2.11.47부터는 BGM·BGA 줄, 변박(채널 02), 탭으로 띄운 `#BPM` 등을 자동으로 정리하므로 모드를 최신으로 올려 보세요.
- `[CustomTrackManager] '…' 확인 필요: 'x.bms'에서 노트를 찾지 못함`이 있으면 차트가 지원하지 않는 채널만 씁니다(v2.11.46).
- `DebugLog=1`로 켜면 변환한 마커 수가 나옵니다.

### 음악이 안 나온다 / 중간에 끊긴다
- 음원 파일 이름 규칙([INSTALL_AND_LAYOUT.md](INSTALL_AND_LAYOUT.md))을 확인.
- `[CustomTrackManager] '…' 확인 필요: 음원 없음`이면 폴더에 쓸 수 있는 음원(`.ogg`, `.mp3`, `.wav`)이 없습니다. `.flac`·`.m4a` 등은 변환해야 합니다(v2.11.46).
- `Latest.log`의 `[CustomAudio] createStream 실패 (...)`는 FMOD가 파일을 못 연 것입니다. 다른 형식(.ogg 권장)으로 바꿔 보세요.

### 영상이 안 나온다
- `Player.log`에 `WindowsMediaFoundation received empty file`이 있으면 경로 문제입니다.
- H.264 MP4가 가장 무난합니다. `.webm`·`.avi`·`.mkv` 등만 있으면 `확인 필요: 영상은 .mp4만 지원` 경고가 남습니다(v2.11.46).

### 곡이 너무 일찍 끝난다
- 곡 길이 = max(마지막 노트 + 3초, 음원 길이). 음원이 안 열렸으면 노트 기준으로 끝납니다.

### 오른쪽 목록 MAX COMBO가 `---`
- 알려진 한계입니다. 커스텀 곡은 번들 차트가 없어 게임이 계산하지 못합니다.

### 판정바/키뷰어가 안 보인다
- `EnableJudgmentBar`, `EnableKeyViewer` 확인.
- 일시정지 메뉴가 열려 있는 동안에는 메뉴를 가리지 않도록 자동으로 숨겨집니다(`PauseWatch`).
- `Latest.log`에 `[Overlay] 그리기 오류`나 `[Overlay] 오버레이 캔버스 생성 실패`가 있는지 확인. 그리기 오류는 처음 한 번만 찍힙니다.

### 콘솔에 노란 줄이 있다
- `[Il2CppInterop] Class::Init signatures have been exhausted`는 MelonLoader 자체 메시지라 무시해도 됩니다.
- 그 외 `[WARNING]`은 모드 문제일 수 있으니 로그를 남겨 주세요.

### 게임 실행 중에 DLL을 바꿀 수 없다
- 정상입니다. 게임을 끄고 바꾸세요 (`Device or resource busy`).
