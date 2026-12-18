[한국어](OFFLINE_AND_UNLOCK.md) · [English](../../docs-en/02-systems/OFFLINE_AND_UNLOCK.md) · [日本語](../../docs-ja/02-systems/OFFLINE_AND_UNLOCK.md) · [简体中文](../../docs-zh-CN/02-systems/OFFLINE_AND_UNLOCK.md)

# 오프라인·서버 종료 우회, 전곡 해금, 출석 창

코드: `Features/OfflineBypass.cs`, `Features/Unlock.cs`, `Features/AttendancePopup.cs`

## 1. 완전 오프라인 / 서버 종료 우회 (`Features/OfflineBypass.cs`)

빌드 `26218612`/`26455233`/`26945073`은 두 갈래의 네트워크 계층을 동시에 갖고 있습니다.
1. **리뉴얼 + 뒤끝(BACKND) 파이프라인 (`SixtarGate.Web.BackEnd*`, `SixtarGate`)** — 현재 빌드에서 실제로 부팅·테이블·모드 선택·결과 화면을 구동하는 핵심 경로.
2. **레거시 자체 HTTP 파이프라인 (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`)** — `sxtg2 saver test`에서 검증된 구버전 오프라인 우회 경로.

기존에는 점검 팝업과 점수 업로드 4개만 막고 있어서, **뒤끝(BACKND) 서버나 게임 서버가 완전히 내려가거나 오프라인인 상태**에서는 부팅 코루틴(`DefaultBootLoader` → `SixtarGlobal.Initialize`)이 `WaitUntil(() => Web.HasInitialized)`에서 무한 대기하거나 `BackEndWebRequest.Exit()`로 클라이언트를 종료시켰습니다.
`Features/OfflineBypass.cs`는 리뉴얼 45개 훅(`UnitySession`/`BackEndChatServer.Connect*` 6개 포함) + Steam/FSForSteam 7개 훅(Steam Cloud 로컬 리다이렉트·DLC·언어) + 레거시(`sxtg2 saver test` 이식) 24개 훅(총 76개, 전부 `il2cpp_dump/script.json` 기준 `ICF=1` 고유 주소 검증 완료)으로 서버와 Steam 온라인 서비스가 완전히 꺼진 상태에서도 부팅 → 타이틀 → 모드 선택 → 곡 선택 → 플레이 → 결과창(Arkk 보상 계산 포함) 전 구간이 동작하도록 우회합니다. (v2.6.0 신규 10개 훅 및 `Unlock` 3개 훅은 오프라인 검증 완료, **실기 미확인**.)

### 1-1. 리뉴얼 부팅 & 테이블·아이템 초기화 체인

```text
DefaultBootLoader.Start (Renewal_Boot)
  └─ SixtarGlobal.Initialize (WaitUntil HasInitialized)
       ├─ ClientDataProvider.InitializeModule (RVA 0x79B930)
       │    └─ Steam 미실행 예외 발생 시 Finalizer가 InitializeUnityEditor (RVA 0x79BDB0) 폴백 호출
       ├─ BackEndWebRequest.InitializeModule (RVA 0x580210)
       │    └─ Prefix에서 Request/UserData/Shop/Ranking 서브서비스 지연 생성,
       │       로컬 Users 객체 주입, _init = true, HasInitialized = true,
       │       LicenseRecoveryState = Ready 설정 후 코루틴(BACKND 로그인/점검/차트/Exit) 스킵
       ├─ TableLoader.InitializeModule (RVA 0x7E3690)
       │    ├─ LoadCachedTable()로 로컬 캐시 먼저 로드
       │    └─ BackEndRequestService.GetTableVersions (RVA 0x57D1D0) Prefix가 빈 리스트 반환
       │         → 원격 다운로드 스킵 → TableLoader.HasInitialized = true 완료
       │         → 이후 LoadTable(name) 호출 시 캐시에 없으면 빌트인 직렬화 에셋(SXGT_TextAsset) 폴백 사용
       ├─ TrackLoader & ItemProvideModule
       │    └─ BackEndUserDataService.GetUnlockData (RVA 0x57F450) Prefix가 빈 리스트 콜백 호출
       │         → loadedUnlockItems = true, ItemProvideModule.HasInitialized = true 완료
       └─ AchievementModule.InitializeModule (RVA 0x7995A0)
            └─ Steam 미실행 시에도 Finalizer가 예외를 삼키고 HasInitialized = true 보장
```

### 1-2. 리뉴얼 `SixtarGate.Web` / 모드 선택 / 결과 화면 훅 요약 (45개, 모두 `ICF=1`)

| 분류 | 대상 메서드 | RVA | 동작 요약 |
| --- | --- | --- | --- |
| 부팅·점검 | `BackEndWebRequest.InitializeModule` | `0x580210` | 서브서비스 생성 후 `HasInitialized = true`, `LicenseRecoveryState = Ready` 즉시 완료 |
| 부팅·점검 | `BackEndWebRequest.Exit` | `0x580050` | BACKND 오류로 인한 강제 종료 차단 |
| 부팅·점검 | `BackEndWebRequest.ShowMaintenance` / `CheckMaintenanceStatus` | `0x581400` / `0x57FF10` | 점검 상태 확인 및 팝업 차단 |
| 부팅·점검 | `BackEndMaintenance.Enter` / `Observe` | `0x55EFA0` / `0x55F1D0` | 점검 진입 차단 및 `Observe` `false` 반환 |
| 유저 DB | `BackEndWebRequest.LoadUserData` / `UpdateUserData`(2종) / `SaveUserProfile` | `0x5808A0` / `0x581A50` / `0x581910` / `0x5811E0` | 로컬 `Users` 인스턴스로 즉시 성공 콜백 |
| 테이블·로그인 | `BackEndRequestService.GetTableVersions` | `0x57D1D0` | 빈 버전 목록 반환 → 로컬 캐시 / 내장 `SXGT_TextAsset` 테이블 사용 |
| 테이블·로그인 | `BackEndRequestService.FetchServer` / `GetAttendanceEventTable` / `Login` | `0x57CEC0` / `0x57CF80` / `0x57D6C0` | 서버 조회 없이 즉시 로컬 완료 콜백 |
| 유저 데이터 | `BackEndUserDataService.GetUnlockData` | `0x57F450` | 빈 해금 목록 콜백 → `TrackLoader`·`ItemProvideModule` 대기 해제 |
| 유저 데이터 | `BackEndUserDataService.GetUserArkk` / `RefreshUserData` / `RequestItemUnlock` / `GetAttendanceReward` / `RequestStartLicenseTest` | `0x57F550` / `0x57F8D0` / `0x57F950` / `0x57F3D0` / `0x57FAB0` | 오프라인 Arkk(`999999`) 및 즉시 성공 콜백 |
| 결과창 보상 | `BackEndUserDataService.RequestTravelModeArkkRewards` | `0x57FAD0` | 내장 `TravelArkkRewardProvider(resultArgs).GetRewards()`로 로컬 Arkk 보상을 계산해 콜백 전달 (`ArkkRewardModule.FinishInitialize()` 완료 보장) |
| 상점 | `BackEndShopService.RequestItemPurchase` | `0x57EDB0` | `success(true)` 콜백 |
| 랭킹·라이선스 | `BackEndRankingService.GetHighScoreList` / `GetRankingList` / `TravelRankingReadRequest.Start` | `0x561390` / `0x561590` / `0x577840` | 빈 랭킹 결과 즉시 반환 (`TravelRankingQueryStatus.Success`) |
| 랭킹·라이선스 | `BackEndRankingService.PostHighScoreData` / `SubmitTravelHighScore` / `TravelHighScoreRequest.Start` | `0x5623E0` / `0x562730` / `0x585C50` | 서버 점수 업로드 차단 및 로컬 1위(`Confirmed`) 콜백 |
| 랭킹·라이선스 | `BackEndRankingService.GetUserLicenseLevel` / `PostClearLicense` | `0x561660` / `0x561C00` | 로컬 `LicenseLevel` 객체 및 타임스탬프 콜백 (`LicenseDataState.Ready` 보장) |
| 모드 선택·팝업 | `UpdateCheckController.Initialize` / `UpdateCheckPopup.OpenPopup` | `0x53F1A0` / `0x49A830` | 모드 선택 진입 시 서버 버전 체크 팝업을 띄우지 않고 `VersionCheckPass = true` 설정 |
| 모드 선택·팝업 | `ServerMaintenanceNotice.Show` | `0x491C10` | 점검 공지 팝업(→ 종료) 차단 |
| 멀티 세션 | `UnitySessionLegacyConnector.Connect` / `ReqeustSessionPlayingCount` | `0x579BA0` / `0x57A510` | 레거시 멀티 세션 서버 연결 스킵(`false`, `0`명) |
| 멀티 세션 | `BackEndChatServer.Initialize` / `Connect` / `ConnectLobby` / `ConnectPlay` / `UnitySessionModule.get_IsConnect` / `UnitySessionProcessor.InitailizeViewItem` | `0x55C9D0` / `0x55C640` / `0x55C0F0` / `0x55C370` / `0x601820` / `0x622780` | 오프라인 시 채팅 서버 초기화·연결 시도(`Connect*` 3종은 v2.6.0, 실기 미확인) 및 세션 미연결 반환(`false`)으로 플레이·결과 진입 보장 |
| Steam Cloud·DLC·언어 | `FSForSteam.InitializeSteamWorks` / `SteamApps.IsDlcInstalled` / `SteamUtils.get_SteamUILanguage` / `SteamRemoteStorage.(FileExists\|FileRead\|FileWrite\|FileDelete)` | `0x598A90` / `0x9556C0` / `0x95E920` / `0x95B4B0`·`0x95B570`·`0x95B830`·`0x95B3F0` | Steam 미실행·오프라인 보존: Steam Cloud 파일을 `UserData\SixtarGateMod.OfflineSave\` 아래 로컬 파일로 리다이렉트(v2.6.2부터 실제로 이 위치, 경로·이름 규칙은 아래 1-2a), DLC 보유 `true`, UI 언어는 OS UI 언어로 `"koreana"`/`"japanese"`/`"english"`(v2.6.0, **실기 미확인**) |
| Steam 폴백 | `ClientDataProvider.InitializeModule` / `AchievementModule.InitializeModule`·`ContainsAchievement`·`UnlockReqeustAchievement` | `0x79B930` / `0x7995A0` / `0x798930` / `0x799870` | Finalizer로 Steam 미실행 시 `InitializeUnityEditor()` 폴백 및 예외 무시 |

> **주의 (ICF 함정):** `NeedClientUpdatePopup.OpenPopup`과 `ServerDisconnectedPopup.OpenPopup`은 둘 다 빈 가상 메서드 주소 `0x450BA0`(`ICF=5192`)으로 접혀 있으므로 절대 패치하지 않습니다. 상위 호출자인 `UpdateCheckController.Initialize`(`0x53F1A0`)와 `UpdateCheckPopup.OpenPopup`(`0x49A830`)에서 차단합니다.

### 1-2a. Steam 미실행 시 로컬 세이브 규칙 (`Managers/OfflineSaveStore.cs`, v2.6.2, 언어 v2.7.7)

- **언제:** `SteamClient.IsValid == false`(Steam을 켜지 않고 실행)일 때만. Steam이 켜져 있으면 원본(Steam Cloud)을 그대로 씁니다. 처음 로컬로 돌릴 때 `Latest.log`에 `[OfflineBypass] Steam 미실행: Steam Cloud 저장을 로컬 '…'로 돌림` 한 줄을 남깁니다.
- **위치:** `{게임}\UserData\SixtarGateMod.OfflineSave\`. v2.6.0은 코드가 실수로 `{게임}\OfflineSave\`에 썼으므로, 그 폴더는 **읽기·존재 확인·삭제에서만** 보조로 봅니다(새 위치가 우선, 쓰기는 새 위치에만 — 비파괴).
- **Steam Cloud와 따로 저장됨:** Steam 없이 플레이한 기록(`PlayRecordModule`·옵션·플래그·테이블·Travel 랭킹)은 로컬 폴더에만 쌓이고, 다음에 Steam을 켜고 실행하면 Steam Cloud 쪽 데이터를 씁니다. 둘을 합치지 않습니다.
- **날짜별 백업(v2.11.59):** 내용이 바뀌는 쓰기 직전, 파일마다 **그날 첫 변경 직전 상태**를 `{게임}\UserData\SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\`에 남깁니다(같은 날 두 번째 변경부터는 건너뜀, 같은 내용 쓰기는 백업도 안 함). v2.11.60부터 **삭제 직전**에도 같은 규칙으로 남깁니다(새 위치에 없으면 옛 위치 파일) — "지우고 새로 쓰기"로 초기화돼도 지우기 전 내용이 남습니다. 날짜 폴더는 최신 7개만 남고 다른 이름의 폴더·파일은 건드리지 않습니다. 원자적 교체는 쓰다 끊겨도 깨지지 않게 할 뿐, 게임이 잘못된 값을 정상적으로 써 버리면 오프라인에서는 되돌릴 곳(Steam Cloud)이 없어서 넣었습니다. **되돌리기:** 게임을 끄고 원하는 날짜 폴더의 파일을 `SixtarGateMod.OfflineSave\`로 복사합니다. 백업 실패(디스크·권한)는 세이브 쓰기를 막지 않습니다.
- **이름 규칙:** 하위 경로(`/`·`\`)는 `_`로 펼치고 `.`/`..` 구간이 있으면 거부(저장 폴더 밖으로 나가지 않음). Windows 금지 문자는 `_`, 끝의 점·공백은 `_`(Windows가 지워 `a.`와 `a`가 같은 파일이 되는 것 방지), `CON`·`NUL.txt` 같은 장치 이름은 앞에 `_`, 180자를 넘으면 앞부분 + FNV-1a 해시. 쓰기는 `AtomicFile`(임시 파일 → 디스크 플러시 → 교체, 공유 위반이면 최대 4번 재시도, v2.6.8), 읽기는 공유 모드(`FileShare.ReadWrite | Delete`). 새 위치에 **같은 내용이 이미 있으면 쓰지 않습니다**(v2.8.2): 게임 `FlagModule.Set`은 값이 같은지 보지 않고 플래그마다 `FileWrite`를 불러, Steam이 없으면 곡 확정·안내 확인 같은 반복 저장마다 메인 스레드에서 임시 파일 쓰기·플러시·교체가 일어났습니다. 옛 위치에만 같은 내용이 있으면 새 위치로 옮겨 씁니다.
- **삭제(v2.10.6):** 두 위치를 모두 지웁니다. 공유 위반·잠금이면 쓰기와 같은 간격(25·50·75ms)으로 다시 시도하고(`AtomicFile.DeleteWithRetry`), 한 위치가 끝내 실패해도 **나머지 위치는 마저 지운 뒤** 실패를 알립니다. 전에는 새 위치 삭제가 예외로 끝나면 옛 위치를 건드리지 않아, 지운 세이브가 옛 위치 보조 읽기로 되살아날 수 있었습니다.
- **언어:** 게임(`DefaultBootLoader.GetSystemLanguage`·`SetFirstUserOption`, `ManagerBoot.Start`)은 Steam UI 언어를 `"koreana"`·`"japanese"`와만 비교하고 나머지는 영어로 처리합니다(빌드 `26945073` 기계어 확인). 그래서 OS UI 언어가 한국어면 `"koreana"`, 일본어면 `"japanese"`, 그 밖은 `"english"`를 돌려줍니다(v2.6.0은 늘 `"english"`라 한국어 PC 첫 부팅 언어가 영어였음). OS UI 언어는 Windows `GetUserDefaultUILanguage`(LANGID의 주 언어 `0x12` 한국어·`0x11` 일본어)로 읽습니다. MelonLoader의 .NET 런타임은 `System.Globalization.Invariant=true`(`MelonLoader\net6\MelonLoader.runtimeconfig.json`)라 `CultureInfo.CurrentUICulture`가 늘 고정 문화권(이름 `""`)이어서, 문화권만 보던 v2.6.2~v2.7.6은 실제로는 여전히 늘 `"english"`였습니다(v2.7.7 수정). LANGID를 못 읽을 때만 문화권 이름을 봅니다.
- **훅하지 않은 것:** 게임이 직접 부르는 `SteamRemoteStorage` 멤버는 위 4개와 `FSForSteam`의 `Files`·`QuotaBytes`·`QuotaRemainingBytes`(`DeleteAllCloudFiles`·저장 용량 조회)뿐입니다. Steam이 없으면 이 셋은 원본에서 예외로 끝나 아무것도 지우지 않으므로 그대로 둡니다.

### 1-3. 레거시 `sxtg2 saver test` 이식 훅 요약 (24개, 모두 `ICF=1`)

| 대상 형식 | 메서드 | RVA | 동작 요약 |
| --- | --- | --- | --- |
| `ManagerWebRequest` | `CommonErrorAction` | `0x59D560` | 에러 오버레이 숨김 및 빈 코루틴 반환 |
| `ManagerWebRequest` | `FetchServer` / `CheckServerConnection` / `GetRemoteVersion` | `0x59D5F0` / `0x59D430` / `0x59E060` | 서버 연결·버전(`207`) 즉시 성공 콜백 |
| `ManagerWebRequest` | `GetUnlockData` / `RefreshRequest` / `RequestItemUnlock` | `0x59E570` / `0x59EC40` / `0x59EF80` | `ItemHelper.Instance.InitializeUnlockData(빈 리스트)` 호출 및 성공 콜백 |
| `ManagerWebRequest` | `GetUserArkk` / `RequestTravelModeArkkRewards` | `0x59E690` / `0x59F690` | 오프라인 Arkk(`999999`) 및 빈 보상 리스트 콜백 |
| `ManagerWebRequest` | `GetAttendanceEventTable` / `GetAttendanceReward` / `GetNewsList` | `0x59D770` / `0x59DA40` / `0x59DD80` | 출석·뉴스 빈 응답 콜백 |
| `ManagerWebRequest` | `GetUserLicenseLevel` / `GetUnityQuestProcess` / `GetUnityQuestServer` | `0x59E800` / `0x59E1A0` / `0x59E440` | 기본 라이선스·유니티 퀘스트 더미 응답 콜백 |
| `ManagerWebRequest` | `PostHighScoreData` / `GetHighScoreList` | `0x59E970` / `0x59DC80` | 레거시 점수 전송 차단(`onComplete(1)`) 및 빈 `ScoreList` 반환 |
| `UpdateChecker` | `Check` | `0x70A1F0` | `checkedFlag = true`, `isUpdateChecked = true`, 오브젝트 비활성화 후 `onLatestVersion` 호출 |
| `UserAccountModule` | `CheckTutorial` / `LoadFavorites` | `0x5B2440` / `0x5B3080` | 튜토리얼 강제 진입 스킵(`false`) 및 즐겨찾기 로드 실패 시 빈 `SXGT_Favorites` 반환(Finalizer) |
| `ItemHelper` | `LoadUnlockCache` / `CheckItemsUnlock` / `CheckOwnedState`(2종) | `0x59A390` / `0x5996D0` / `0x599CA0` / `0x599DD0` | 빈 해금 캐시 반환 및 보유 확인 `true` 반환 |

---

## 2. 전곡 & DLC 해금 (`Features/Unlock.cs` + `Features/OfflineBypass.cs`)

곡·DLC·아이템 해금 확인은 모두 로컬에서 `true`를 돌려줍니다.

| 대상 | RVA | 원래 확인 |
| --- | --- | --- |
| `ItemUnlockChecker.IsUnlocked(hash)` | `0x7A4EA0` | 빈 문자열이면 true, `DLC`가 들어가면 `SteamApps.IsDlcInstalled`, 아니면 `ItemProvider.IsOwned` |
| `ItemUnlockChecker.IsDLCUnlocked(hash)` | `0x7A4DE0` | `DLCHashMap`에서 Steam AppID 찾아 `IsDlcInstalled` |
| `ItemProvideModule.GetItems` | `0x7B6C10` | 리뉴얼 아이템 목록(`SixtarItemData.IsOwned = true` 일괄 설정, v2.6.0 **실기 미확인**) |
| `ItemProvideModule.IsOwned(itemID)` | `0x7B7050` | 리뉴얼 보유 아이템 |
| `ContentsCheckerForSteam.IsContentOwned` | `0x595520` | 스팀 DLC·팩 보유 여부 (v2.6.0 **실기 미확인**) |
| `Il2Cpp.TrackData.IsOwned` | `0x45E650` | 구버전 트랙 |
| `TrackLoader.TrackData.IsOwned` (getter) | `0x7F56A0` | 리뉴얼 트랙 |
| `TrackLoader.FindHideTracks` | `0x7F58A0` | 조건부 숨김 곡 노출 (v2.6.0 **실기 미확인**) |
| `ItemHelper.CheckOwnedState(string / ICollectable)` | `0x599CA0` / `0x599DD0` | 레거시 인벤토리 보유 아이템 |

스탠바이의 스킨 목록도 이 확인을 거칩니다(`MultipleOperationsOption.UseUnlockFilter` → `IItemChecker.IsUnlocked`). 그래서 WACCA·KALPA 스킨은 구매 전에도 목록에 보입니다.

---

## 3. 출석 보상 창 (`SkipAttendancePopup`, 기본 1)

- 진단용 Postfix(코루틴이 state 3을 거치지 않고 끝났는지 확인)도 상태 읽기를 `try`로 감쌉니다(v2.6.6). 전엔 업데이트로 상태 필드 접근자가 어긋나면 예외가 게임 코루틴(`MoveNext`)으로 샐 수 있었습니다.

```text
AttendanceController.Initialize (RVA 0x527920) → <WaitUpdateCheck>d__6 코루틴
(아래 state는 MoveNext가 이어받을 때의 __1__state 값, 2026-12-12 MoveNext 0x53EC40 역어셈블로 다시 확인)
  state 0: 업데이트 확인 대기
  state 1: IRequestService로 출석표 요청 → WaitUntil(loadedTable) → state 2
  state 2: _attendanceTableData(+0x30)가 null이면 _loadingAttendanceData = null 후 종료(state −1, 팝업 없음)
           아니면 IUserDataService로 오늘 보상 요청 → WaitUntil(loadedAttendanceReward) → state 3
  state 3: _loadingAttendanceData = null
           보상을 받을 수 있으면 Debug.Log("receivable attendance reward!!!")
           + PopupModule.OpenPopup<AttendanceRewardPopup>
```

`MoveNext`(RVA `0x53EC40`, ICF 없음) Prefix에서 state 3일 때만 원본처럼 정리(state = −1, `_loadingAttendanceData = null`)하고 끝냅니다.
- 데이터는 남아 있어 게임의 `OpenAttendancePopup`(RVA `0x5279C0`)은 그대로 동작합니다.
- 서버로 아무것도 보내지 않습니다. 보상은 받지 않은 상태로 남습니다.
- `<WaitUpdateCheck>b__7`은 다른 함수와 주소를 공유하므로 패치하지 않습니다.
- **`BlockSave=1`(서버 차단)일 때:** `OfflineBypass`의 `BackEndRequestService.GetAttendanceEventTable` 패치가 출석표 콜백에 null을 넘기므로, 게임 코루틴이 state 2에서 팝업 없이 끝나고 위 Prefix(state 3)는 실행되지 않습니다. 이때 로그는 `[Attendance] 출석표가 없어 게임이 출석 확인을 팝업 없이 끝냄 …`(일반 메시지)입니다. v2.6.0~v2.11.49는 이 정상 종료를 `… state 3을 거치지 않고 종료 … 게임 업데이트로 상태 머신 번호가 바뀌었을 수 있음` **경고로 잘못 찍었습니다**(게임을 켤 때마다, 오경보). v2.11.50부터 이 경고는 출석표를 받고도 state 3을 거치지 않았을 때만 뜹니다.
- 실기 확인: 로그 `[Attendance] 출석 보상 팝업 자동 표시를 건너뜀 (SkipAttendancePopup=1)` — 출석표가 오는 경우(`BlockSave=0`)에만 나옵니다.
