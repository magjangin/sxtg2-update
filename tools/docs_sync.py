"""문서 수치·버전 표기를 소스와 맞춘다 (2026-12-06, v2.6.1).

사용:
  python -I tools/docs_sync.py                      # CODE_STRUCTURE.md 파일별 줄 수·합계, 테스트 건수(+AGENTS.md)만 갱신
  python -I tools/docs_sync.py --check              # 고칠 것이 있으면 목록을 찍고 종료 코드 1 (아무것도 쓰지 않음)
  python -I tools/docs_sync.py --bump 2.6.2         # 위 + 버전 표기 5곳(csproj·Core.cs MelonInfo·PROJECT_OVERVIEW·
                                                    #   docs/README 기준 시점·CURRENT_STATUS 첫 줄)을 새 버전으로
  python -I tools/docs_sync.py --bump 2.6.2 --date 2026-12-06
  python -I tools/docs_sync.py --check --trx TestResults/unit.trx   # + 실제 xUnit 실행 건수와 정적 집계 대조(CI)

CHANGELOG.md 항목과 REVIEW 문서는 사람이 쓴다(이 스크립트는 만들지 않음). 같은 검사는
tests/SixtarGateMod.Tests/SourceHygieneTests.cs 의 DocsVersionHeadersMatchCsproj·CodeStructureLineCountsMatchSources·
TestCountsInDocsMatchSources 가 CI에서 한다.

v2.6.9: 단위 테스트 건수(테스트 파일별 [Fact] + [InlineData] 줄 수, xUnit이 세는 값과 같음)도 맞춘다 —
CODE_STRUCTURE.md 테스트 표·머리·절 제목과 AGENTS.md 의 "N개 테스트 파일 M건". 전에는 회차마다 손으로 고쳤다.
파일은 UTF-8(BOM 없음)·원래 줄바꿈 그대로 다시 쓴다.

v2.7.9: (1) 정적 집계의 전제(`[MemberData]`·`[ClassData]` 없음)를 SourceHygieneTests처럼 직접 확인하고, `--trx`로 받은
실제 xUnit 실행 결과(TRX `Counters total`)와 대조한다 — 주석 처리한 `[InlineData]`, 테스트가 아닌 클래스의 `[Fact]` 등으로
정적 집계가 실제와 어긋나면 문서 건수가 조용히 틀렸다. (2) `--bump`가 지금 csproj 버전보다 낮은 버전이면 거부한다
(`2.7.10`을 `2.7.1`로 잘못 치면 버전 표기 5곳이 뒤로 갔다). 일부러 내릴 때만 `--allow-downgrade`.
"""
from __future__ import annotations

import argparse
import datetime as _dt
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
MOD = ROOT / "mod"
CODE_STRUCTURE = ROOT / "docs" / "03-development" / "CODE_STRUCTURE.md"
AGENTS = ROOT / "AGENTS.md"
BUILD_OPS = ROOT / "docs" / "handover" / "build-release-ops.md"
TESTS = ROOT / "tests" / "SixtarGateMod.Tests"
TEST_CASE = re.compile(r"(?m)^[ \t]*\[(?:Fact|InlineData)\b")
DYNAMIC_DATA = re.compile(r"\[(?:MemberData|ClassData)\b")
SEMVER = re.compile(r"^\d+\.\d+\.\d+$")
PATCH_ROLLOVER = 50
MANUAL = "[직접 수정] "


def read(path: pathlib.Path) -> str:
    data = path.read_bytes()
    if data.startswith(b"\xef\xbb\xbf"):
        data = data[3:]
    return data.decode("utf-8")


def write(path: pathlib.Path, text: str) -> None:
    path.write_bytes(text.encode("utf-8"))


def mod_sources() -> dict[str, int]:
    result: dict[str, int] = {}
    for f in sorted(MOD.rglob("*.cs")):
        rel = f.relative_to(MOD).as_posix()
        if rel.startswith(("bin/", "obj/")) or "/bin/" in rel or "/obj/" in rel:
            continue
        result[rel] = read(f).count("\n")
    return result


def test_counts() -> tuple[dict[str, int], int]:
    """테스트 파일(*Tests.cs)별 케이스 수와 테스트 폴더의 .cs 파일 수(스텁 포함)."""
    files = sorted(f for f in TESTS.glob("*.cs"))
    counts = {f.name: len(TEST_CASE.findall(read(f))) for f in files if f.name.endswith("Tests.cs")}
    return counts, len(files)


def sync_tests(text: str, agents: str, problems: list[str]) -> tuple[str, str]:
    counts, cs_files = test_counts()
    total = sum(counts.values())
    for f in sorted(TESTS.glob("*.cs")):
        if DYNAMIC_DATA.search(read(f)):
            problems.append(f"{MANUAL}{f.name}: [MemberData]/[ClassData]는 정적으로 셀 수 없음(InlineData로 바꾸거나 집계 방식을 고칠 것)")
    row = re.compile(r"(?m)^(\|\s*`)([A-Za-z0-9_]+Tests\.cs)(`\s*\|\s*)(\d+)(\s*\|)")
    seen: set[str] = set()

    def fix_row(m: re.Match[str]) -> str:
        name = m.group(2)
        seen.add(name)
        if name not in counts:
            problems.append(f"{MANUAL}테스트 폴더에 없는 행(직접 지울 것): {name}")
            return m.group(0)
        if int(m.group(4)) != counts[name]:
            problems.append(f"테스트 {name}: {m.group(4)} -> {counts[name]}")
            return f"{m.group(1)}{name}{m.group(3)}{counts[name]}{m.group(5)}"
        return m.group(0)

    text = row.sub(fix_row, text)
    for name in counts:
        if name not in seen:
            problems.append(f"{MANUAL}테스트 표에 없는 파일(직접 행을 추가할 것): {name} ({counts[name]}건)")

    def sub(src: str, pattern: str, new: str, label: str) -> str:
        m = re.search(pattern, src)
        if not m:
            problems.append(f"{MANUAL}{label}를 찾지 못함")
            return src
        if m.group(0) != new:
            problems.append(f"{label}: {m.group(0)} -> {new}")
            src = src[: m.start()] + new + src[m.end():]
        return src

    text = sub(text, r"\(\d+개 테스트 파일, \d+건; 테스트 스텁 `TestStubs\.cs` 포함 `\.cs` \d+개\)",
               f"({len(counts)}개 테스트 파일, {total}건; 테스트 스텁 `TestStubs.cs` 포함 `.cs` {cs_files}개)", "CODE_STRUCTURE 머리 테스트 수")
    text = sub(text, r"## 순수 모듈 테스트 \(`tests/SixtarGateMod\.Tests/`, \d+건\)",
               f"## 순수 모듈 테스트 (`tests/SixtarGateMod.Tests/`, {total}건)", "CODE_STRUCTURE 테스트 절 제목")
    agents = sub(agents, r"\d+개 테스트 파일 \d+건", f"{len(counts)}개 테스트 파일 {total}건", "AGENTS.md 테스트 수")
    return text, agents


def sync_build_ops_tests(build_ops: str, problems: list[str]) -> str:
    counts, _ = test_counts()
    total = sum(counts.values())
    m = re.search(r"\d+개 테스트 파일 \d+건", build_ops)
    new = f"{len(counts)}개 테스트 파일 {total}건"
    if not m:
        problems.append(f"{MANUAL}build-release-ops.md 테스트 수를 찾지 못함")
        return build_ops
    if m.group(0) != new:
        problems.append(f"build-release-ops.md 테스트 수: {m.group(0)} -> {new}")
        return build_ops[: m.start()] + new + build_ops[m.end():]
    return build_ops


def sync_code_structure(text: str, version: str | None, date: str | None, problems: list[str]) -> str:
    actual = mod_sources()
    row = re.compile(r"(?m)^(\|\s*`)([^`]+\.cs)(`\s*\|\s*)(\d+)(\s*\|)")

    seen: set[str] = set()

    def fix_row(m: re.Match[str]) -> str:
        path = m.group(2)
        if "/" not in path and path != "Core.cs":
            return m.group(0)  # 테스트 표(파일명만)는 건드리지 않음
        seen.add(path)
        if path not in actual:
            problems.append(f"{MANUAL}소스에 없는 행(직접 지울 것): {path}")
            return m.group(0)
        if int(m.group(4)) != actual[path]:
            problems.append(f"{path}: {m.group(4)} -> {actual[path]}")
            return f"{m.group(1)}{path}{m.group(3)}{actual[path]}{m.group(5)}"
        return m.group(0)

    text = row.sub(fix_row, text)
    for path in actual:
        if path not in seen:
            problems.append(f"{MANUAL}표에 없는 파일(직접 행을 추가할 것): {path} ({actual[path]}줄)")

    # 소스 표는 줄 수 내림차순(같으면 원래 순서)으로 유지한다: 줄 수가 바뀌거나 새 행을 넣으면 자리를 다시 잡는다.
    lines = text.splitlines(keepends=True)
    i = 0
    while i < len(lines):
        m0 = row.match(lines[i])
        if not m0 or ("/" not in m0.group(2) and m0.group(2) != "Core.cs"):
            i += 1
            continue
        j = i
        while j < len(lines) and (mj := row.match(lines[j])) and ("/" in mj.group(2) or mj.group(2) == "Core.cs"):
            j += 1
        block = lines[i:j]
        ordered = sorted(block, key=lambda ln: -int(row.match(ln).group(4)))
        if ordered != block:
            problems.append("소스 표 행을 줄 수 내림차순으로 다시 정렬")
            lines[i:j] = ordered
        i = j
    text = "".join(lines)

    total = sum(actual.values())
    header = re.compile(r"`mod/` (\d+)개 파일, ([\d,]+)줄 \((\d{4}-\d{2}-\d{2}) v(\d+\.\d+\.\d+) 갱신\)")
    m = header.search(text)
    if not m:
        problems.append(f"{MANUAL}CODE_STRUCTURE.md 머리 '`mod/` N개 파일, X줄 (날짜 vX.Y.Z 갱신)'을 찾지 못함")
        return text
    files_ok = int(m.group(1)) == len(actual)
    total_ok = int(m.group(2).replace(",", "")) == total
    new_ver = version or m.group(4)
    new_date = date if (version or not (files_ok and total_ok)) and date else m.group(3)
    new_header = f"`mod/` {len(actual)}개 파일, {total:,}줄 ({new_date} v{new_ver} 갱신)"
    if m.group(0) != new_header:
        problems.append(f"머리: {m.group(0)} -> {new_header}")
        text = text[: m.start()] + new_header + text[m.end():]
    return text


def sub_once(path: pathlib.Path, pattern: str, repl, problems: list[str], label: str, dry: bool) -> None:
    text = read(path)
    new, n = re.subn(pattern, repl, text, count=1, flags=re.M)
    if n == 0:
        raise SystemExit(f"오류: {path.relative_to(ROOT)} 에서 {label} 를 찾지 못함")
    if new != text:
        problems.append(f"{path.relative_to(ROOT).as_posix()}: {label}")
        if not dry:
            write(path, new)


def current_version() -> str | None:
    m = re.search(r"<Version>([^<]+)</Version>", read(MOD / "SixtarGateMod.csproj"))
    return m.group(1).strip() if m else None


def semver_key(v: str) -> tuple[int, ...]:
    return tuple(int(x) for x in v.split("."))


def next_version(cur: str) -> str:
    """패치 번호가 PATCH_ROLLOVER(50) 이상이 되면 마이너 버전을 올린다(예: 2.11.66 -> 2.12.0)."""
    major, minor, patch = semver_key(cur)
    if patch + 1 >= PATCH_ROLLOVER:
        return f"{major}.{minor + 1}.0"
    return f"{major}.{minor}.{patch + 1}"


def trx_total(path: pathlib.Path) -> int:
    """TRX(Visual Studio 테스트 결과)의 실행 건수. <Counters total="N" .../>."""
    m = re.search(r"<Counters\b[^>]*\btotal=\"(\d+)\"", read(path))
    if not m:
        raise SystemExit(f"오류: {path} 에서 <Counters total=...>를 찾지 못함")
    return int(m.group(1))


def check_version_consistency(version: str, problems: list[str]) -> None:
    """--check 단독 실행 때도 csproj 버전을 기준으로 5곳 버전 표기를 대조한다."""
    checks = [
        (MOD / "Core.cs", r'MelonInfo\(typeof\(SixtarGateMod\.Core\), "SixtarGateMod", "([^"]+)"', "MelonInfo 버전"),
        (ROOT / "docs" / "00-overview" / "PROJECT_OVERVIEW.md", r"\|\s*모드 버전\s*\|\s*(\d+\.\d+\.\d+)", "모드 버전"),
        (ROOT / "docs" / "README.md", r"기준 시점: \d{4}-\d{2}-\d{2}[^\r\n]*\(v(\d+\.\d+\.\d+)\)", "기준 시점"),
        (ROOT / "docs" / "CURRENT_STATUS.md", r"^# 현재 상태 \(\d{4}-\d{2}-\d{2}, v(\d+\.\d+\.\d+)\)", "첫 줄"),
        (CODE_STRUCTURE, r"`mod/` \d+개 파일, [\d,]+줄 \(\d{4}-\d{2}-\d{2} v(\d+\.\d+\.\d+) 갱신\)", "머리 버전"),
    ]
    for path, pattern, label in checks:
        m = re.search(pattern, read(path), flags=re.M)
        if not m:
            problems.append(f"{MANUAL}{path.relative_to(ROOT).as_posix()}: {label}를 찾지 못함")
        elif m.group(1) != version:
            problems.append(f"{path.relative_to(ROOT).as_posix()}: {label} {m.group(1)} != csproj {version}")


def bump(version: str, date: str, problems: list[str], dry: bool) -> None:
    sub_once(MOD / "SixtarGateMod.csproj", r"<Version>[^<]+</Version>", f"<Version>{version}</Version>", problems, "<Version>", dry)
    sub_once(MOD / "Core.cs", r'(MelonInfo\(typeof\(SixtarGateMod\.Core\), "SixtarGateMod", ")[^"]+(")',
             lambda m: f"{m.group(1)}{version}{m.group(2)}", problems, "MelonInfo 버전", dry)
    sub_once(ROOT / "docs" / "00-overview" / "PROJECT_OVERVIEW.md", r"(\|\s*모드 버전\s*\|\s*)\d+\.\d+\.\d+",
             lambda m: f"{m.group(1)}{version}", problems, "모드 버전", dry)
    sub_once(ROOT / "docs" / "README.md", r"(기준 시점: )\d{4}-\d{2}-\d{2}([^\r\n]*\(v)\d+\.\d+\.\d+(\))",
             lambda m: f"{m.group(1)}{date}{m.group(2)}{version}{m.group(3)}", problems, "기준 시점", dry)
    sub_once(ROOT / "docs" / "CURRENT_STATUS.md", r"^# 현재 상태 \(\d{4}-\d{2}-\d{2}, v\d+\.\d+\.\d+\)",
             f"# 현재 상태 ({date}, v{version})", problems, "첫 줄", dry)


def main() -> int:
    ap = argparse.ArgumentParser(description="CODE_STRUCTURE.md 줄 수·테스트 건수 동기화 및 버전 표기 일괄 갱신")
    ap.add_argument("--check", action="store_true", help="쓰지 않고 차이만 보고(차이 있으면 종료 코드 1)")
    ap.add_argument("--bump", metavar="X.Y.Z", help="버전 표기 5곳을 이 버전으로")
    ap.add_argument("--next", action="store_true", help=f"현재 버전에서 다음 버전 자동 계산(패치 {PATCH_ROLLOVER} 이상이면 마이너 올림)")
    ap.add_argument("--date", metavar="YYYY-MM-DD", help="문서 날짜(기본: 오늘)")
    ap.add_argument("--allow-downgrade", action="store_true", help="--bump 가 지금 버전보다 낮아도 진행")
    ap.add_argument("--allow-high-patch", action="store_true", help=f"--bump 패치 번호가 {PATCH_ROLLOVER} 이상이어도 진행")
    ap.add_argument("--trx", metavar="PATH", help="dotnet test --logger trx 결과: 실제 실행 건수를 정적 집계와 대조")
    args = ap.parse_args()

    if args.next and args.bump:
        ap.error("--next 와 --bump 는 함께 쓸 수 없음")
    cur = current_version()
    if args.next:
        if not cur or not SEMVER.match(cur):
            ap.error(f"csproj 현재 버전을 읽지 못함: {cur}")
        args.bump = next_version(cur)

    if args.bump and not SEMVER.match(args.bump):
        ap.error(f"--bump 는 x.y.z 형식이어야 함: {args.bump}")
    date = args.date or _dt.date.today().isoformat()
    if not re.match(r"^\d{4}-\d{2}-\d{2}$", date):
        ap.error(f"--date 는 YYYY-MM-DD 형식이어야 함: {date}")

    problems: list[str] = []
    if args.bump:
        if not args.allow_downgrade and cur and SEMVER.match(cur) and semver_key(args.bump) < semver_key(cur):
            ap.error(f"--bump {args.bump} 이(가) 지금 버전 {cur} 보다 낮음(오타가 아니면 --allow-downgrade)")
        bmajor, bminor, bpatch = semver_key(args.bump)
        if not args.allow_high_patch and bpatch >= PATCH_ROLLOVER:
            ap.error(f"--bump {args.bump} 의 패치 번호가 {PATCH_ROLLOVER} 이상임 — 마이너를 올려 {bmajor}.{bminor + 1}.0 을 쓰세요(강제: --allow-high-patch)")
    if args.trx:
        ran = trx_total(pathlib.Path(args.trx))
        counted = sum(test_counts()[0].values())
        if ran != counted:
            problems.append(f"{MANUAL}xUnit 실제 실행 {ran}건 / 정적 집계 {counted}건: [Fact]·[InlineData] 줄 수 집계가 실제와 다름"
                            "(주석 처리한 특성, 테스트가 아닌 클래스의 [Fact] 등)")
        else:
            print(f"xUnit 실제 실행 건수 {ran}건 = 정적 집계")
    if args.bump:
        bump(args.bump, date, problems, args.check)
    elif args.check and cur and SEMVER.match(cur):
        check_version_consistency(cur, problems)

    text = read(CODE_STRUCTURE)
    agents = read(AGENTS)
    build_ops = read(BUILD_OPS)
    new = sync_code_structure(text, args.bump, date, problems)
    new, new_agents = sync_tests(new, agents, problems)
    new_build_ops = sync_build_ops_tests(build_ops, problems)
    if new != text and not args.check:
        write(CODE_STRUCTURE, new)
    if new_agents != agents and not args.check:
        write(AGENTS, new_agents)
    if new_build_ops != build_ops and not args.check:
        write(BUILD_OPS, new_build_ops)

    manual = [p for p in problems if p.startswith(MANUAL)]
    for p in problems:
        print(p if p.startswith(MANUAL) else ("차이: " if args.check else "갱신: ") + p)
    if not problems:
        print("문서 수치·버전 표기가 소스와 같음")
    return 1 if manual or (args.check and problems) else 0


if __name__ == "__main__":
    sys.exit(main())
