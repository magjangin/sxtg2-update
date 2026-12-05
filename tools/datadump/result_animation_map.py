"""ResultAnimationMap entries (track ID -> result viewer) from the contents bundle.
Usage: python -I result_animation_map.py "{game}/.../StreamingAssets/aa/StandaloneWindows64/contents_assets_all_*.bundle"
Reads the game files with UnityPy; nothing from the game is stored in this repository.
"""
import struct, sys
import UnityPy

if len(sys.argv) < 2:
    print('Usage: python -I result_animation_map.py "{game}/.../StreamingAssets/aa/StandaloneWindows64/contents_assets_all_*.bundle"', file=sys.stderr)
    sys.exit(2)
env = UnityPy.load(sys.argv[1])
objs = {(o.assets_file.name, o.path_id): o for o in env.objects}

def find(pid, af):
    return objs.get((af, pid))

def go_name_of_component(o):
    raw = o.get_raw_data()
    if len(raw) < 12:
        return '?short'
    fid, gpid = struct.unpack_from('<iq', raw, 0)
    g = find(gpid, o.assets_file.name) if fid == 0 else None
    return g.read().m_Name if g is not None else f'?{fid}:{gpid}'

for o in env.objects:
    if o.type.name != 'MonoBehaviour':
        continue
    raw = o.get_raw_data()
    if len(raw) < 32:
        continue
    try:
        n = struct.unpack_from('<i', raw, 28)[0]
        if n < 0 or 32 + n > len(raw):
            continue
        name = raw[32:32 + n].decode('utf-8')
    except Exception:
        continue
    if not name.startswith('ResultAnimation') and 'Result' not in name:
        continue
    pos = (32 + n + 3) & ~3
    if pos + 4 > len(raw):
        continue
    count = struct.unpack_from('<i', raw, pos)[0]
    if not (0 < count < 500):
        continue
    pos += 4
    entries = []
    ok = True
    try:
        for _ in range(count):
            if pos + 4 > len(raw): ok = False; break
            ln = struct.unpack_from('<i', raw, pos)[0]
            if ln < 0 or ln > 200 or pos + 4 + ln > len(raw): ok = False; break
            sid = raw[pos + 4:pos + 4 + ln].decode('utf-8', 'replace')
            pos = (pos + 4 + ln + 3) & ~3
            if pos + 12 > len(raw): ok = False; break
            fid, pid = struct.unpack_from('<iq', raw, pos); pos += 12
            v = find(pid, o.assets_file.name) if fid == 0 else None
            vname = go_name_of_component(v) if v is not None else f'ext{fid}:{pid}'
            entries.append((sid, vname))
    except struct.error:
        ok = False
    if ok:
        print('==', name, count)
        for e in entries:
            print('   ', e)
