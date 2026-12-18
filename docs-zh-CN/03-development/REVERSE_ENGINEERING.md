[한국어](../../docs/03-development/REVERSE_ENGINEERING.md) · [English](../../docs-en/03-development/REVERSE_ENGINEERING.md) · [日本語](../../docs-ja/03-development/REVERSE_ENGINEERING.md) · [简体中文](REVERSE_ENGINEERING.md)

> 本文档为韩语原版的翻译。

# 游戏分析方法

游戏代码以原生形式保存在 `GameAssembly.dll`（约 70MB）中，游戏数据保存在 `Sixtar Gate STARTRAIL_Data\` 下的 Unity 资源中。
由于本仓库是公开的，不上传分析产物（转储、反编译、切片 PE），请在本地按以下顺序生成。

## 1. 元数据转储（名称、签名、RVA）

```powershell
Il2CppDumper "{游戏}\GameAssembly.dll" "{游戏}\Sixtar Gate STARTRAIL_Data\il2cpp_data\Metadata\global-metadata.dat" "il2cpp_dump"
```

产物：`il2cpp_dump\dump.cs`（32MB，类·字段偏移·RVA）、`script.json`（99MB，函数名↔地址、字符串）、`il2cpp.h`、`DummyDll\`。

- 查找类：在 `dump.cs` 中搜索 `public class 名称`
- 函数地址：声明上方的 `// RVA: 0x...`
- 用于查看签名的 C#：`ilspycmd -p -o src_dummy il2cpp_dump\DummyDll\Assembly-CSharp.dll`
- 模组实际使用的名称（Il2Cpp 前缀、`__c__DisplayClass`、`_Method_b__N`）通过 `ilspycmd -t 类型名` 查看 `MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll`

使用 Cpp2IL 时结束后会等待按回车，请关闭输入后执行 (`< NUL`)。

## 2. 函数体 (`pe_slice` + REA/Ghidra)

把整个 70MB 直接用 Ghidra 打开会超时。只切出需要的函数生成小型 PE。

```bash
python -I pe_slice.py --dll "{游戏}/GameAssembly.dll" --script-json il2cpp_dump/script.json \
  --class "SixtarGate.Setting.MultipleOperationsOption" \
  --method "SixtarGate.Play.GearObject\$\$PlayNoteEffect" \
  --rva 53EC40 \
  --out slices/名称.dll
```

- `--class` 必须写全命名空间 (`SixtarGate.BMSConverter`)，简写找不到。
- 在 Shell 中把 `$$` 写成 `\$\$`。
- REA `open_binary` 需显式指定 `provider_id: "ghidra"`（否则提供者冲突）。
- 切片 PE 中会以 export 形式写入 `script.json` 的名称，因此伪代码中能看到函数与字符串名称。
- 若 Ghidra 把分配函数之后判定为“不返回”而截断，请用 IL2CPP 带注释反汇编器 (`il2cpp_asm.py --binary --dump --script-json --method`) 查看完整内容。

## 3. 游戏数据 (`UnityPy`)

IL2CPP 构建没有 MonoBehaviour 类型树，必须直接读取字段。序列化顺序与 `dump.cs` 中的 `[SerializeField]`/public 字段顺序一致。

```text
MonoBehaviour 原始字节
  m_GameObject  PPtr (int32 fileID + int64 pathID)   = 12 字节
  m_Enabled     uint8 + 3 字节对齐
  m_Script      PPtr                                 = 12 字节
  m_Name        int32 长度 + UTF-8 + 4 字节对齐
  … 类的序列化字段（从父类字段开始）
字符串·数组之后始终 4 字节对齐
```

`tools/datadump/` 中的脚本：

| 脚本 | 读取内容 | 目标文件 |
| --- | --- | --- |
| `skin_packages.py` | `GearPackage` / `NotePackage` 预制体名称 | `sharedassets0.assets` |
| `sprite_users.py` | 使用精灵图的 GameObject 路径 | `sharedassets0.assets` |
| `mode_items.py` | 模式选择项（模式名、跳转场景、是否开发中） | `globalgamemanagers` + `level5~12` |
| `result_animation_map.py` | 结算演出映射（曲目 ID → 演出） | `StreamingAssets\aa\StandaloneWindows64\contents_assets_all_*.bundle` |
| `prefab_tree.py` | 预制体层级与引用精灵图 | 资源包 / assets |
| `gear_animations.py` | 轨道的 `GearObject.animationConnector` 项（状态·动画器路径·动画名·轨道·判定） | `sharedassets0.assets` |
| `dlc_ids.py` | 包含 DLC AppID 的文件 | `Sixtar Gate STARTRAIL_Data` |

运行时始终使用 `python -I`（防止加载当前文件夹中的 Python 文件）。

### 场景编号

`globalgamemanagers` 中 `BuildSettings.scenes` 的顺序 = `level{编号}` 文件：

```text
0 _BOOT · 1 Loading · 2 Warning · 3 Splash · 4 MainTitle
5 ModeSelect_Default · 6 ModeSelect_2021Xmas · 7 ModeSelect_CrossingDelta · 8 ModeSelect_FlowerAndDestiny
9 ModeSelect_Touhou01 · 10 ModeSelect_LuminousAndDarkness · 11 ModeSelect_Wacca · 12 ModeSelect_kalpa
13 LicenseTest · 14 PlayLoading · 15 UnityQuest_Lobby · 16 StaffRoll · 17 Renewal_Play · 18 Result
19 OuterSpace · 20 MusicSelect · 21 Adventure · 22 AdventureTitle · 23 Statistics
```

## 4. 公开信息

- DLC 列表：`https://store.steampowered.com/api/appdetails?appids=1802720` 中的 `dlc`
- 公开 Build ID·Depot：`https://api.steamcmd.net/v1/info/1802720`

## 分析时需遵守的原则

- 不要仅靠名称搜索就下“有/没有”的结论，应读取实际列表（包、映射、场景）确认。名称搜索连精灵图和纹理也会搜出来。
- 要打补丁的函数务必检查 ICF ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md))。
