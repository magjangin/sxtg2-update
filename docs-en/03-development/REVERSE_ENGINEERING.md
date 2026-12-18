[한국어](../../docs/03-development/REVERSE_ENGINEERING.md) · [English](REVERSE_ENGINEERING.md) · [日本語](../../docs-ja/03-development/REVERSE_ENGINEERING.md) · [简体中文](../../docs-zh-CN/03-development/REVERSE_ENGINEERING.md)

> This is a translation of the Korean document.

# Reverse Engineering Guide

Game code lives natively inside `GameAssembly.dll` (~70 MB), and game data lives in Unity assets under `Sixtar Gate STARTRAIL_Data\`.
Because this repository is public, analysis artifacts (dumps, decompiled code, sliced PEs) are not uploaded. Generate them locally in the order below.

## 1. Metadata Dump (Names, Signatures, RVAs)

```powershell
Il2CppDumper "{game}\GameAssembly.dll" "{game}\Sixtar Gate STARTRAIL_Data\il2cpp_data\Metadata\global-metadata.dat" "il2cpp_dump"
```

Outputs: `il2cpp_dump\dump.cs` (32 MB, classes, field offsets, RVAs), `script.json` (99 MB, function names ↔ addresses, strings), `il2cpp.h`, `DummyDll\`.

- Find classes: search `public class Name` in `dump.cs`
- Function address: `// RVA: 0x...` above the declaration
- C# for checking signatures: `ilspycmd -p -o src_dummy il2cpp_dump\DummyDll\Assembly-CSharp.dll`
- Exact names used in the mod (Il2Cpp prefixes, `__c__DisplayClass`, `_Method_b__N`): inspect `MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll` via `ilspycmd -t TypeName`

When using Cpp2IL, it waits for Enter when done, so close stdin when running (`< NUL`).

## 2. Function Bodies (`pe_slice` + REA/Ghidra)

Opening the entire 70 MB DLL in Ghidra times out. Slice out only the needed functions into a small PE.

```bash
python -I pe_slice.py --dll "{game}/GameAssembly.dll" --script-json il2cpp_dump/script.json \
  --class "SixtarGate.Setting.MultipleOperationsOption" \
  --method "SixtarGate.Play.GearObject\$\$PlayNoteEffect" \
  --rva 53EC40 \
  --out slices/name.dll
```

- `--class` must include the full namespace (`SixtarGate.BMSConverter`). Short names won't match.
- Escape `$$` as `\$\$` in the shell.
- In REA `open_binary`, specify `provider_id: "ghidra"` (otherwise provider conflict occurs).
- The sliced PE exports names from `script.json`, so function and string names appear in the pseudocode.
- If Ghidra treats an allocator call as non-returning and truncates the rest, inspect the full function with the IL2CPP annotated disassembler (`il2cpp_asm.py --binary --dump --script-json --method`).

## 3. Game Data (`UnityPy`)

IL2CPP builds strip MonoBehaviour TypeTrees, so fields must be read directly. Serialization order matches `[SerializeField]`/public field order in `dump.cs`.

```text
Raw MonoBehaviour bytes
  m_GameObject  PPtr (int32 fileID + int64 pathID)   = 12 bytes
  m_Enabled     uint8 + 3-byte alignment
  m_Script      PPtr                                 = 12 bytes
  m_Name        int32 length + UTF-8 + 4-byte alignment
  … serialized fields of the class (starting from base class fields)
Always align to 4 bytes after strings and arrays
```

Scripts in `tools/datadump/`:

| Script | What It Reads | Target File |
| --- | --- | --- |
| `skin_packages.py` | `GearPackage` / `NotePackage` prefab names | `sharedassets0.assets` |
| `sprite_users.py` | GameObject paths using sprites | `sharedassets0.assets` |
| `mode_items.py` | Mode select items (mode name, target scene, under-development flag) | `globalgamemanagers` + `level5~12` |
| `result_animation_map.py` | Result animation map (song ID → animation) | `StreamingAssets\aa\StandaloneWindows64\contents_assets_all_*.bundle` |
| `prefab_tree.py` | Prefab hierarchy and referenced sprites | bundle / assets |
| `gear_animations.py` | Gear `GearObject.animationConnector` entries (state, animator path, animation name, lane, judgment) | `sharedassets0.assets` |
| `dlc_ids.py` | Files containing DLC AppIDs | `Sixtar Gate STARTRAIL_Data` |

Always run with `python -I` (prevents importing Python files from the current directory).

### Scene Numbers

`BuildSettings.scenes` order in `globalgamemanagers` = `level{number}` files:

```text
0 _BOOT · 1 Loading · 2 Warning · 3 Splash · 4 MainTitle
5 ModeSelect_Default · 6 ModeSelect_2021Xmas · 7 ModeSelect_CrossingDelta · 8 ModeSelect_FlowerAndDestiny
9 ModeSelect_Touhou01 · 10 ModeSelect_LuminousAndDarkness · 11 ModeSelect_Wacca · 12 ModeSelect_kalpa
13 LicenseTest · 14 PlayLoading · 15 UnityQuest_Lobby · 16 StaffRoll · 17 Renewal_Play · 18 Result
19 OuterSpace · 20 MusicSelect · 21 Adventure · 22 AdventureTitle · 23 Statistics
```

## 4. Public Info

- DLC list: `dlc` field in `https://store.steampowered.com/api/appdetails?appids=1802720`
- Public Build ID & depots: `https://api.steamcmd.net/v1/info/1802720`

## Rules to Follow During Analysis

- Never conclude "exists / doesn't exist" from name search alone; read the actual lists (packages, maps, scenes). Name search also hits sprites and textures.
- Always check ICF for any function you plan to patch ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md)).
