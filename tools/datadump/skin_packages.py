"""GearPackage / NotePackage prefab names.
Usage: python -I skin_packages.py "{game}/Sixtar Gate STARTRAIL_Data/sharedassets0.assets"
Reads the game files with UnityPy; nothing from the game is stored in this repository.
"""
import struct, sys
import UnityPy

if len(sys.argv) < 2:
    print('Usage: python -I skin_packages.py "{game}/Sixtar Gate STARTRAIL_Data/sharedassets0.assets"', file=sys.stderr)
    sys.exit(2)
env = UnityPy.load(sys.argv[1])
objs = {o.path_id: o for o in env.objects}

def go_name(pid, seen=None):
    if seen is None:
        seen = set()
    if pid in seen:
        return None
    seen.add(pid)
    o = objs.get(pid)
    if o is None: return None
    if o.type.name == 'GameObject':
        return o.read().m_Name
    if o.type.name == 'MonoBehaviour':
        raw = o.get_raw_data()
        if len(raw) < 12: return None
        fid, gpid = struct.unpack_from('<iq', raw, 0)  # m_GameObject PPtr
        return go_name(gpid, seen) if fid == 0 else None
    return None

for o in env.objects:
    if o.type.name != 'MonoBehaviour': continue
    raw = o.get_raw_data()
    if len(raw) < 32: continue
    # MonoBehaviour: m_GameObject(12) m_Enabled(1+3 pad) m_Script(12) m_Name(string)
    try:
        n = struct.unpack_from('<i', raw, 28)[0]
        if n < 0 or 32 + n > len(raw): continue
        name = raw[32:32 + n].decode('utf-8')
    except Exception:
        continue
    if name not in ('NotePackage', 'GearPackage'): continue
    pos = (32 + n + 3) & ~3
    if pos + 4 > len(raw): continue
    count = struct.unpack_from('<i', raw, pos)[0]; pos += 4
    if count < 0 or count > 10000 or pos + count * 12 > len(raw): continue
    names = []
    for _ in range(count):
        fid, pid = struct.unpack_from('<iq', raw, pos); pos += 12
        names.append(go_name(pid) if fid == 0 else f'<ext {fid}:{pid}>')
    print(name, count, names)
