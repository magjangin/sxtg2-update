[한국어](INSTALL_AND_LAYOUT.md) · [English](../../docs-en/01-user-guide/INSTALL_AND_LAYOUT.md) · [日本語](../../docs-ja/01-user-guide/INSTALL_AND_LAYOUT.md) · [简体中文](../../docs-zh-CN/01-user-guide/INSTALL_AND_LAYOUT.md)

# 설치와 폴더 배치

## 설치

1. 게임 폴더에 **MelonLoader 0.7.3**을 설치하고 게임을 한 번 켭니다. `MelonLoader\Il2CppAssemblies`가 생깁니다.
2. `SixtarGateMod.dll`을 `{게임}\Mods\`에 넣습니다.
3. 게임을 켜면 아래 폴더와 파일이 생깁니다.

```text
{게임}\
├── Mods\SixtarGateMod.dll
├── hwa\                      커스텀 곡
├── SaveCustomKey\config.txt  설정 (CONFIG_REFERENCE.md)
└── CustomNotes\              커스텀 노트 스킨 PNG
```

게임이 켜져 있을 때는 DLL이 잠겨서 바꿀 수 없습니다. 끄고 바꾸세요.
빼려면 `Mods\SixtarGateMod.dll`만 지우면 됩니다. 게임 파일은 건드리지 않습니다.

## hwa 폴더

곡 하나에 폴더 하나입니다. 곡 ID는 `CUSTOM_` + 폴더 이름(대문자, 공백은 `_`)입니다.

```text
hwa\
└── 하얀 그리움\
    ├── hwa2.bms          차트 (*.bms → *.bme → *.bml 순서로 첫 파일)
    ├── info.txt          곡 정보 (선택)
    ├── music.ogg         인게임 음원
    ├── demo.ogg          곡 선택 프리뷰 (선택)
    ├── video.mp4         BGA (선택)
    └── thumbnail.png     자켓 (선택)
```

### 파일을 고르는 규칙

| 용도 | 먼저 찾는 이름 | 없으면 |
| --- | --- | --- |
| 차트 | — | 폴더의 첫 `*.bms`, 그다음 `*.bme`, `*.bml` |
| 음원 | `music.ogg` / `.mp3` / `.wav` | 첫 오디오 파일 (`.ogg`, `.mp3`, `.wav` 순) |
| 프리뷰 | `demo.ogg` / `.mp3` / `.wav` | 음원과 같은 파일 |
| 영상 | `bg.mp4`, `video.mp4` | 첫 `.mp4` |
| 자켓 | `thumbnail`, `thumb`, `jacket` (`.png` `.jpg` `.jpeg`) | 첫 이미지 |
| 곡 정보 | `{차트 이름}.txt`, `trackinfo.txt`, `info.txt` | 첫 `.txt` |

`hwa\곡\곡\`처럼 압축을 풀며 폴더가 한 번 더 생기거나 `hwa\모음\곡들\`로 묶어 둬도 됩니다(v2.11.44). 차트가 없는 폴더는 안쪽 폴더를 **한 단계만** 더 봅니다. 곡 ID는 안쪽(차트가 든) 폴더 이름으로 만듭니다. 차트가 있는 폴더의 안쪽은 보지 않습니다.

Mac에서 USB로 옮길 때 생기는 `._`로 시작하는 파일은 무시합니다(v2.11.43).

`hwa\` 폴더에 새 곡 폴더를 추가·삭제한 뒤 다른 탭에서 `CUSTOM` 탭으로 다시 진입하면 자동으로 변경을 감지해 재스캔합니다(`RefreshIfChanged`). 2026-11-20부터는 곡 폴더 안 파일의 크기·수정 시각도 보므로 `info.txt`를 제자리에서 고쳐 저장해도 반영됩니다(확인은 1초에 한 번). 자켓 그림을 바꿔도(같은 파일 이름 포함) 재스캔 뒤 그 곡을 고르면 새 그림이 나옵니다(v2.3.4). 재스캔은 바뀐 곡 폴더만 다시 읽습니다.

### info.txt

```text
곡 제목: 하얀 그리움
아티스트: 화영왕
난이도: 3, 6, 9, 12
```

- 키는 `곡 제목`/`제목`/`title`, `아티스트`/`작곡가`/`artist`, `난이도`/`difficulty`/`level` 중 하나가 들어 있으면 됩니다. 중국어(`曲名`, `标题`, `艺术家`, `作曲`, `难度`, `等级` 등)·일본어(`タイトル`, `アーティスト`, `難易度`) 키도 됩니다. 전체 목록은 [CUSTOM_TRACKS.md](../02-systems/CUSTOM_TRACKS.md).
- 키와 값 사이는 반각 `:`나 전각 `：` 모두 됩니다.
- 난이도는 COMET, NOVA, SUPERNOVA, QUASAR 순서. 쉼표(`,` `，` `、`), `/`, 공백으로 구분하고, 전각 숫자도 읽습니다. `9+`, `Lv.9`처럼 글자가 붙어도 됩니다. 없는 난이도는 `-`나 `0`으로 적으면 자리가 유지됩니다(예: `-, -, 9, 12`).
- 같은 항목이 두 번 나오면 처음 값을 씁니다. `부제`/`副标题`/`subtitle`, `谱面作者`/`chart artist`, `作词`/`작사` 같은 키는 무시합니다.
- **UTF-8 저장을 권장합니다.** UTF-8이 아니면 이 PC의 "ANSI"(한국어 Windows는 CP949)부터 차례로 시도하므로, 이 PC 메모장에서 ANSI로 저장한 파일은 읽히지만 다른 나라 PC에서 만든 파일은 깨질 수 있습니다.
- 곡 정보 파일이 없거나 제목이 없으면 BMS `#TITLE`, 그것도 없으면 폴더 이름을 씁니다.
- `#`, `//`로 시작하는 줄은 무시합니다.

### hwa 폴더에 곡이 하나도 없으면

CUSTOM 탭에 "Starting Point (Custom 1-Note)"가 하나 나옵니다. 노트 하나짜리 시험용 곡입니다.

## CustomNotes 폴더

[NOTE_EFFECTS_AND_SKINS.md](../02-systems/NOTE_EFFECTS_AND_SKINS.md)의 표를 보세요.
