"""모드가 훅하는 함수의 ICF(동일 코드 접기) 개수를 새 빌드의 script.json으로 다시 센다.

실행 중 IcfScanner는 제네릭 인스턴스화 메서드를 세지 못하므로, 업데이트 직후에는
이 스크립트로 script.json 전체(제네릭 포함) 기준 ICF 변화를 한 번 더 확인한다.

사용:
  python -I icf_check.py <script.json> <HOOK_TABLE.md>
  (script.json = 새 GameAssembly.dll + global-metadata.dat로 Il2CppDumper를 다시 돌린 출력)

출력: 표에 적힌 ICF 개수(없으면 1)와 다른 대상, 이름으로 못 찾은 대상, RVA가 바뀐 대상.
종료 코드: ICF가 늘어난 대상이 있으면 1.
"""
import json
import re
import sys
from collections import Counter, defaultdict

ROW = re.compile(r"^\| `[^`]+` \| `([^`]+)` \| `([^`]+)` \| [^|]+\| `0x([0-9A-Fa-f]+)`(?: \(ICF×(\d+)\))? \|")


def il2cpp_type_name(interop: str) -> str:
    """Il2CppInterop 이름(__c__DisplayClass34_0, _WaitUpdateCheck_d__6, __c)을 Il2CppDumper 이름(<>c__…, <…>d__6, <>c)으로."""
    parts = []
    for p in interop.split("."):
        p = re.sub(r"^__c__DisplayClass", "<>c__DisplayClass", p)
        p = re.sub(r"^_(\w+?)_d__(\d+)$", r"<\1>d__\2", p)
        if p == "__c":
            p = "<>c"
        parts.append(p)
    return ".".join(parts)


def il2cpp_method_name(interop: str) -> str:
    """Il2CppInterop 람다 메서드명(_LoadThumbnail_b__1)을 Il2CppDumper 이름(<LoadThumbnail>b__1)으로."""
    return re.sub(r"^_(\w+?)_b__(.+)$", r"<\1>b__\2", interop)


def main() -> int:
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    with open(sys.argv[1], encoding="utf-8") as f:
        methods = json.load(f)["ScriptMethod"]
    by_address = Counter(m["Address"] for m in methods)
    by_bare_method = defaultdict(list)
    for m in methods:
        full_name = m["Name"]
        bare_method = full_name.rsplit("$$", 1)[-1]
        by_bare_method[bare_method].append((full_name, m["Address"]))

    rows = []
    with open(sys.argv[2], encoding="utf-8-sig") as f:
        for line in f:
            m = ROW.match(line.strip())
            if m:
                rows.append((m.group(1), m.group(2), int(m.group(3), 16), int(m.group(4) or 1)))

    if not rows:
        print("훅 표 행을 찾지 못함", file=sys.stderr)
        return 2

    worse = missing = regular_missing = moved = 0
    for type_name, method, old_rva, expected_icf in rows:
        bare = il2cpp_method_name(re.sub(r"\(.*\)$", "", method))  # 오버로드 표기 제거 + 람다명 변환
        suffix = f"{il2cpp_type_name(type_name)}$${bare}"
        dot_suffix = "." + suffix
        addrs = sorted({a for n, a in by_bare_method.get(bare, ()) if n == suffix or n.endswith(dot_suffix)})
        if bare != method and old_rva in addrs:
            addrs = [old_rva]  # 같은 빌드면 표의 RVA로 오버로드를 고름(새 빌드면 모든 오버로드를 함께 봄)
        label = f"{type_name}.{method}"
        if not addrs:
            missing += 1
            comp_gen = "__c" in type_name or "_d__" in type_name or "_b__" in method or "<" in type_name or "<" in method
            if comp_gen:
                print(f"[못 찾음(생성됨)] {label} (컴파일러 생성 이름 순번 변경 가능 — 모드는 실행 중 동적으로 찾음)")
            else:
                regular_missing += 1
                print(f"[못 찾음(일반)] {label} (메서드 이름/형식이 없어짐 — HOOK_TABLE/패치 확인 필요)")
            continue
        counts = [by_address[a] for a in addrs]
        if old_rva not in addrs:
            moved += 1
        if max(counts) > expected_icf:
            worse += 1
            print(f"[ICF 증가] {label}: " + ", ".join(f"0x{a:X} ICF×{c}" for a, c in zip(addrs, counts))
                  + f" (표: ICF×{expected_icf}) → 이 주소를 패치하면 다른 함수도 같이 걸림. 패치 대상을 바꿀 것")
        elif max(counts) < expected_icf:
            print(f"[ICF 감소] {label}: " + ", ".join(f"0x{a:X} ICF×{c}" for a, c in zip(addrs, counts))
                  + f" (표: ICF×{expected_icf}) — 표를 고칠 것")

    extra = f" (일반 {regular_missing})" if regular_missing else ""
    print(f"\n대상 {len(rows)}개: ICF 증가 {worse}, 이름 못 찾음 {missing}{extra}, RVA 바뀜 {moved}")
    return 1 if (worse or regular_missing) else 0


if __name__ == "__main__":
    sys.exit(main())
