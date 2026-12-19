[한국어](../../docs/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [English](../../docs-en/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [日本語](NOTE_EFFECTS_AND_SKINS.md) · [简体中文](../../docs-zh-CN/02-systems/NOTE_EFFECTS_AND_SKINS.md)

> このドキュメントは韓国語版の翻訳です。

# ノーツ効果とノーツスキン

コード: `Features/NoteEffects.cs`、`CustomNoteSkin.cs`、`RandomNoteSkin.cs`

## ノーツ位置計算 (オリジナル)

`StartrailPatternRenderer.PositioningNote` が毎フレーム・ノーツごとに実行されます:

```text
head = (headWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_HeadPosition
tail = (tailWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_NoteLength
headWeight <= weight + renderRange ならノーツを取り出す
```

head が判定線までの距離であるため、head と tail に同じ倍率を掛けるとノーツ速度が変わっても判定時刻には正確に 0 へ到達します。

## 速度カオス

- `set_HeadPosition`、`set_NoteLength` Prefix で値に倍率を掛けます。
- 倍率: レーン別 (`PerLane=1`、同じレーンは追い越しなし) またはノーツ別。ノーツ別はプール再利用のためノーツオブジェクトではなくティックポインタ (`Marshal.ReadIntPtr` で `_tickData` オフセットを 1 回読み取り, v2.3.6) 基準で記憶します。頭・長さ setter 連続呼び出し用の「直前値」もノーツ別モードではティックで比較します (v2.6.5; 以前はオブジェクトポインタだったためノーツが疎な区間で再利用されたプールオブジェクトが前のノーツの速度を引き継いでいた)。
- 遅いノーツが突然出現しないよう `renderRange` を `1 / 最小倍率` 分だけ広げます。

## ヒドゥン / フェード

- head を renderRange 高さの % に変換し（判定線 0、出現端 100）、ノーツの `CanvasGroup.alpha` を決めます。
- ロングノーツは落下中は頭基準で一緒に薄くなります。頭が判定線に届くとゲームは終わるまで頭を 0 に固定するため、以降はフェードインは頭、ヒドゥン・フェードアウトは尾の位置で計算します (v2.13.1)。

## フックを使うときだけ付ける理由

2 つの setter は画面上の全ノーツに対して毎フレーム呼ばれます。IL2CPP デツアーコスト + ラッパー割り当てがあるため、
`StartrailPatternRenderer.Register` Postfix（プレイごと）で**必要な setter だけ**（`set_HeadPosition` は速度カオス・ヒドゥン・フェードのいずれかがオンのとき、`set_NoteLength` は速度カオスがオンのときのみ, v2.4.5）不要なフックを先に解除してから `HarmonyInstance.Patch` を試行します。`renderRange` 拡張は両方のフックが付いたときのみ適用し、`EndPlay()` 時に元へ戻します (v2.4.8)。

2026-10-30 整理: レーン倍率はノーツポインタごとに 1 回だけ探し、スクロール倍率はフレームあたり 1 回 (`NoteEffects.OnFrame`)、alpha は値が変わったときだけ書き込みます。

## カスタムノーツスキン (`CustomNotes\*.png`)

| ファイル | 適用 |
| --- | --- |
| `Blue.png` | LL / L / R / RR 頭 |
| `Red.png` | LT / RT 頭 |
| `Gate.png` | GATE 頭（なければ Blue） |
| `Hold.png`, `BlueHold.png`, `RedHold.png` | ロングノーツ胴体 (`bodyImage`, `holdImage`) |
| `Tail.png`, `BlueTail.png`, `RedTail.png` | ロングノーツ終端 (`tailImage`) |

PNG は共有モードで読み取り、画像エディタが開いたままのファイルも読めます (v2.6.5)。

サンプル画像は [`docs/02-systems/note-skins/`](../../docs/02-systems/note-skins/) にあります。`blue.png`/`red.png` はデフォルト頭画像（`Blue.png`/`Red.png` にリネームして `CustomNotes\` に入れればよい）で、`눈송이`・`왓카`・`컬러풀` は完成スキン例（赤/青ペア）です。

- **リアルタイムホットリロード (v2.4.0~v2.4.8):** 起動時にワーカースレッドで `.png`（完全拡張子一致）をデコードしてスタンプ (`HwaStamp.FoldFiles`) をスナップショットしておき、毎プレイ `PrepareForPlay()` でスタンプが変わったかフォルダが削除されたら以前の `Sprite`/`Texture2D` を破棄して即座に読み込み直します（読み込み成功時のみスタンプを確定し、一時的な I/O エラー後の再試行を保証）。

フック: `StartrailPatternRenderer.GetNoteObejct(LaneIndex, Transform)` Postfix。ノーツプールがレーン別 (`Dictionary<LaneIndex, Queue<NoteObject>>`) なので lane 引数がそのままノーツのレーンです。
`NoteObject.SetTickData` は 102 個の関数とコードを共有しているため使ってはいけません。

## ランダムノーツスキン

- `IngameUIRenderer.notePackage.noteObjects` に全スキンのノーツプレハブが `{skin}`（青）、`{skin}_red`、`{skin}_gate` として入っています（11 種 + 基本エフェクター 3 個 = 36 個）。
- レーン別プレハブは `GetNoteReferance(lane)` が決めます。その接尾辞 (`""`/`_red`/`_gate`) と同じランダムスキンプレハブの head/body/hold/tail `Image` (sprite, type, color, material, preserveAspect) をコピーします。
- `GetNoteObejct` Postfix 1 つ（`CustomNoteSkin` のスポーンフック）をカスタム PNG と共用し、オンにすると CustomNotes はスキップします。プレハブ Image 値はプレイごとに一覧を作るときに 1 回読み込んでおきます (2026-11-14)。
- スキン一覧とレーン別接尾辞、`ui.Pointer` 確認はプレイあたり 1 回のみ実行します (v2.4.5)。

## フック例外隔離 (v2.7.5)

`StartrailPatternRenderer.Register` Postfix と `SetHeadPosition`・`SetNoteLength` Prefix（ノーツごと・フレームごと）は例外をゲームメソッドへ漏らさず、初回のみ `[NoteEffects] 노트 효과 훅 실패` 警告を残します。失敗するとそのノーツはゲーム本来の位置・長さで描画されます（速度カオス・ヒドゥンのみ抜けます）。

## ゲームに既にあるもの

- **ノーツの揺れ**: ゲームオプション `NoteShake` ([EVENTS.md](../04-game-reference/EVENTS.md))
- **サドゥン**: ゲームオプション「シーリングダウン」
