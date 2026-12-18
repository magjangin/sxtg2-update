[한국어](../../docs/03-development/REVERSE_ENGINEERING.md) · [English](../../docs-en/03-development/REVERSE_ENGINEERING.md) · [日本語](REVERSE_ENGINEERING.md) · [简体中文](../../docs-zh-CN/03-development/REVERSE_ENGINEERING.md)

> このドキュメントは韓国語版の翻訳です。

# ゲーム解析方法

ゲームコードは `GameAssembly.dll`（約 70MB）内にネイティブで、ゲームデータは `Sixtar Gate STARTRAIL_Data\` 配下に Unity アセットとして格納されています。
このリポジトリは公開のため解析成果物（ダンプ、逆コンパイル、スライス PE）はアップロードしません。以下の手順でローカル生成します。

## 1. メタデータダンプ（名前、シグネチャ、RVA）

```powershell
Il2CppDumper "{ゲーム}\GameAssembly.dll" "{ゲーム}\Sixtar Gate STARTRAIL_Data\il2cpp_data\Metadata\global-metadata.dat" "il2cpp_dump"
```

出力物: `il2cpp_dump\dump.cs`（32MB、クラス・フィールドオフセット・RVA）、`script.json`（99MB、関数名↔アドレス、文字列）、`il2cpp.h`、`DummyDll\`。

- クラス検索: `dump.cs` で `public class 名前` を検索
- 関数アドレス: 宣言上の `// RVA: 0x...`
- シグネチャ確認用 C#: `ilspycmd -p -o src_dummy il2cpp_dump\DummyDll\Assembly-CSharp.dll`
- MOD で実際に使う名前（Il2Cpp 接頭辞、`__c__DisplayClass`、`_Method_b__N`）は `MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll` を `ilspycmd -t 型名` で確認

Cpp2IL を使う場合は終了時に Enter を待つため、入力を閉じて実行します (`< NUL`)。

## 2. 関数本体 (`pe_slice` + REA/Ghidra)

70MB を丸ごと Ghidra で開くとタイムアウトします。必要な関数だけ切り出して小さな PE を作ります。

```bash
python -I pe_slice.py --dll "{ゲーム}/GameAssembly.dll" --script-json il2cpp_dump/script.json \
  --class "SixtarGate.Setting.MultipleOperationsOption" \
  --method "SixtarGate.Play.GearObject\$\$PlayNoteEffect" \
  --rva 53EC40 \
  --out slices/名前.dll
```

- `--class` は名前空間まですべて (`SixtarGate.BMSConverter`)。省略すると見つかりません。
- シェルでは `$$` を `\$\$` に。
- REA `open_binary` は `provider_id: "ghidra"` を明示（しないとプロバイダ競合）。
- スライス PE には `script.json` の名前が export として入るため、疑似コードに関数・文字列名が表示されます。
- Ghidra が割り当て関数以降を「戻らない」とみなして切り捨てた場合は、IL2CPP 注釈付き逆アセンブラ (`il2cpp_asm.py --binary --dump --script-json --method`) で全体を確認します。

## 3. ゲームデータ (`UnityPy`)

IL2CPP ビルドは MonoBehaviour タイプツリーがないためフィールドを直接読む必要があります。直列化順は `dump.cs` の `[SerializeField]`/public フィールド順と同じです。

```text
MonoBehaviour 生バイト列
  m_GameObject  PPtr (int32 fileID + int64 pathID)   = 12 バイト
  m_Enabled     uint8 + 3 バイト整列
  m_Script      PPtr                                 = 12 バイト
  m_Name        int32 長さ + UTF-8 + 4 バイト整列
  … クラスの直列化フィールド（親クラスフィールドから）
文字列・配列の後ろは常に 4 バイト整列
```

`tools/datadump/` のスクリプト:

| スクリプト | 読むもの | 対象ファイル |
| --- | --- | --- |
| `skin_packages.py` | `GearPackage` / `NotePackage` プレハブ名 | `sharedassets0.assets` |
| `sprite_users.py` | スプライトを使う GameObject パス | `sharedassets0.assets` |
| `mode_items.py` | モード選択項目（モード名、移動先シーン、開発中フラグ） | `globalgamemanagers` + `level5~12` |
| `result_animation_map.py` | リザルト演出マップ（曲 ID → 演出） | `StreamingAssets\aa\StandaloneWindows64\contents_assets_all_*.bundle` |
| `prefab_tree.py` | プレハブ階層と参照スプライト | バンドル / assets |
| `gear_animations.py` | ギアの `GearObject.animationConnector` 項目（状態・アニメータパス・アニメーション名・レーン・判定） | `sharedassets0.assets` |
| `dlc_ids.py` | DLC AppID が入っているファイル | `Sixtar Gate STARTRAIL_Data` |

実行は常に `python -I`（カレントフォルダの Python ファイルを読み込まないよう）。

### シーン番号

`globalgamemanagers` の `BuildSettings.scenes` 順 = `level{番号}` ファイル:

```text
0 _BOOT · 1 Loading · 2 Warning · 3 Splash · 4 MainTitle
5 ModeSelect_Default · 6 ModeSelect_2021Xmas · 7 ModeSelect_CrossingDelta · 8 ModeSelect_FlowerAndDestiny
9 ModeSelect_Touhou01 · 10 ModeSelect_LuminousAndDarkness · 11 ModeSelect_Wacca · 12 ModeSelect_kalpa
13 LicenseTest · 14 PlayLoading · 15 UnityQuest_Lobby · 16 StaffRoll · 17 Renewal_Play · 18 Result
19 OuterSpace · 20 MusicSelect · 21 Adventure · 22 AdventureTitle · 23 Statistics
```

## 4. 公開情報

- DLC 一覧: `https://store.steampowered.com/api/appdetails?appids=1802720` の `dlc`
- 公開ビルド番号・デポ: `https://api.steamcmd.net/v1/info/1802720`

## 解析時に守ること

- 「ある/ない」は名前検索だけで結論付けず、実際の一覧（パッケージ、マップ、シーン）を読んで確認します。名前検索はスプライト・テクスチャまで引っかかります。
- パッチする関数は必ず ICF を確認 ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md))。
