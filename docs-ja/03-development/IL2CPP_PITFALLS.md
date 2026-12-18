[한국어](../../docs/03-development/IL2CPP_PITFALLS.md) · [English](../../docs-en/03-development/IL2CPP_PITFALLS.md) · [日本語](IL2CPP_PITFALLS.md) · [简体中文](../../docs-zh-CN/03-development/IL2CPP_PITFALLS.md)

> このドキュメントは韓国語版の翻訳です。

# IL2CPP 落とし穴一覧

コードを修正する前に読んでください。すべてこのプロジェクトで実際に踏んだものです。

## 1. 同一コード畳み込み (ICF)

内容が同じ関数が 1 つのネイティブアドレスを共有します。そのアドレスをパッチすると**共有するすべての関数**で Postfix が走り、無関係なクラスの `this` でフィールドを読んでクラッシュや誤動作が起きます。

確認法:

```python
import json, collections
d = json.load(open('il2cpp_dump/script.json', encoding='utf-8'))
c = collections.Counter(m['Address'] for m in d['ScriptMethod'])
print(c[0x6772E0])   # 1 なら安全
```

実例: `NoteObject.SetTickData` (102 個)、`JudgeProcessor.set_IsAutoJudge` (44 個)、`FinishProcessor.set_TrackEndTiming` (11 個)、`TrackInfoViewerModule._Set_b__3_1` (11 個)、`BackgroundUIProcessor.<Initialize>b__1`、`NoteJudgedObserver.Notify`（入力イベントと共有）。
小さな getter/setter、空関数、ラムダはほぼすべて共有されると見てよいです。一覧は [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md)。

**実行時自動検査 (2026-11-10, `Managers/IcfScanner.cs`):** 起動時に IL2CPP ランタイムの全メソッド（このビルドで 111,731 個、約 30ms）を走査し、
フック対象アドレスの共有数を数え、許容値（デフォルト 1）を超えるパッチをスキップします。意図的に共有する対象にはパッチクラスへ
`[IcfShared(n, "理由")]` を付けます。結果は `UserData/SixtarGateMod.IcfCounts.txt` に保存されるため、アップデート直後にこのファイルを開けば
対象別の共有数と共有メソッド名が見えます。ただしジェネリックインスタンスコードは数えないため、新しい対象を選ぶときは上記の script.json 確認も行ってください。

## 2. Unity 値型ヘルパーはネイティブ呼び出し

インターロップビルドでは `new Rect(...)`、`rect.x`、`rect.yMax`、`Rect ==`、`Mathf.Clamp01`、`Mathf.Lerp`、`new Color(r,g,b,a)`、`Color.white` がすべて `IL2CPP.il2cpp_runtime_invoke` + 結果ボックス化です (`ilspycmd -t UnityEngine.Rect` で確認)。
毎フレームコードで使うと IL2CPP ヒープにゴミが溜まります。

| 使わないもの | 代わり |
| --- | --- |
| `new Rect(x, y, w, h)`, `r.x` | `Box(X, Y, W, H)` (Overlay.cs) |
| `new Color(r, g, b, a)`, `Color.white` | `Overlay.Rgba(...)` = `new Color { r = … }` |
| `new Vector2(x, y)` | `new Vector2 { x = …, y = … }` |
| `Mathf.*` | `MathF.*`, `Math.*` |
| `unityObj == null`（ループ内） | マネージドコード側キャッシュ |

`Color`、`Vector2` の `r g b a`、`x y` は public フィールドなので直接アクセスは無料です。

**Unity オブジェクト null 比較もネイティブ呼び出しです。** `GameObject`、`Image`、`Sprite`、`NoteObject` のような `UnityEngine.Object` 派生型の `==`/`!=` はインターロップが作った `op_Equality` (→ `il2cpp_runtime_invoke`) であり、破棄済みかまで見る代わりに呼び出しごとにコストが掛かります。2026-11-23 の監査でオーバーレイ（`Overlay.Rect`/`Label` ごとに `_root == null`、キービューアをオンにするとフレームあたり約 50 回）、判定バー形状キャッシュ、ノーツスポーン Postfix、`RandomNoteSkin.Copy`、曲一覧行フックから見つかり、以下のルールへ変えました。

| 状況 | 使う比較 |
| --- | --- |
| 今回のプレイ/セッション中にこちらが作ったか受け取ったオブジェクト（プールノーツ Image、`DontUnloadUnusedAsset` スプライト、Harmony が渡した `__result`） | `is null` / `is not null`（マネージド比較、無料） |
| シーン遷移などで破棄された可能性があるオブジェクト | 境界で 1 回（シーンロード、N フレームごと）`== null` したあとマネージドフラグで記憶 |
| 破棄されたオブジェクトへ誤ってアクセス | インターロップが例外を投げるため呼び出し側 `try/catch`（オーバーレイは `Core.OnLateUpdate` が 1 回だけ警告） |

## 3. パッチしても呼ばれない関数

- `JudgeProcessor` コンストラクタ: 適用エラーはないのに一度も呼ばれない → インスタンスメソッドでポインタが変わったら遅延初期化
- `TrackObject.LoadThumbnail`: `SetTrack` にインライン化 → `SetTrack` と非同期コールバックをパッチ

## 4. ビルドから外された Unity 機能

- IMGUI 描画 (`GUI.DrawTexture`, `GUI.Label`) → `Method unstripping failed`。uGUI キャンバスで
- `DownloadHandlerTexture` コンストラクタ → 「Method not found」。自作 PNG デコーダーで

## 5. Harmony 二重適用

`HarmonyInstance.PatchAll` を直接呼びつつ MelonLoader 自動パッチもオンにすると全フックが 2 回回ります。
`return false` Prefix が 2 回回ってシーン移動が 2 回起きローディングが止まりました。→ `[assembly: HarmonyDontPatchAll]`。

## 6. `AccessTools.TypeByName`

全アセンブリを走査する途中で `UnityEngine.CoreModule` の壊れた型 (`LightProbesQueryDisposeJob`) で例外が出て黄色い `[WARNING]` ブロックが出ます。→ `typeof(...)`。

## 7. Transpiler 不可

ネイティブコードなので IL がありません。関数内に埋め込まれた定数（例: `UpdateScore` の 1000000.0）は Prefix/Postfix で入出力やデリゲートを差し替えて迂回します。

## 8. 非同期コールバックが後で上書き

バンドルからスプライト・VideoClip を非同期で読んでコールバックで代入する箇所が多くあります。`Initialize` Postfix で書き換えてもコールバックが後で null を入れます。
→ コールバック自体を Postfix（ICF 確認後）、駄目なら 0.1/0.4/1.0 秒再適用コルーチン。

## 9. ドキュメントを信じてコードを消さないこと

2026-10-30 に「リスト行にジャケット欄なし」という古い記録を信じてフックを消したところリストジャケットが消えました。同日「NotePackage に button01 あり」という記録も誤りだと判明しました。
消したり「ある/ない」を言ったりする前にゲームデータや実機画面で確認してください。

## 10. 相対パス

`AppDomain.BaseDirectory` 基準の相対パスは VideoPlayer が `*_Data\` 配下から探します。メディアパスは `Path.GetFullPath` で絶対パス化。

## 11. アップデート耐性 (`Managers/PatchResilience.cs`)

ゲームがアップデートされると以下の 4 つが真っ先に壊れます:
1. **コンパイラ生成クロージャ・コルーチン連番変更:** メソッドやラムダが 1 つ追加・削除されるだけで `__c__DisplayClass54_0`、`_WaitUpdateCheck_d__6`、`_GotoPlayScene_b__12` の番号がずれます。コンパイル時にこれらの型を直接参照するとアップデート後に `TypeLoadException` が出たり別のクロージャにパッチが当たったりします。→ `PatchResilience.FindClosureMethod` / `FindClosureCallback` / `FindCoroutineMoveNext` で `(外側型, 親メソッド接頭辞, パラメータシグネチャ)` 基準で動的探索し、フィールドアクセスはパッチ時に `Expression.Lambda` で 1 回コンパイルしたデリゲート (`CreateGetter`/`CreateSetter`) を使います。
2. **ゲームコードの誤字修正:** `GetNoteObejct`、`GetSelectableCategoty`、`ReqeustSessionPlayingCount`、`UnlockReqeustAchievement`、`CurrectionVolume`、`GetNoteReferance` などオリジナルの誤字がアップデートで直ることがあります。→ `PatchResilience.ResolveMethod` / `ResolvePropertySetter` に誤字・正字を併記し両方へ自動対応します。
3. **アップデート後の空スタブ化による ICF 畳み込み:** パッチ対象関数が今後のアップデートで空関数 (`ret` / `rep ret` / `ret 0`) や定数返却 (`xor al,al; ret` / `xor eax,eax; ret` / `xor rax,rax; ret` / `mov al,1; ret` / `mov eax,1; ret` / `xorps`/`xorpd` 0 返却) に変わると数千個の関数とアドレスを共有します。→ `PatchResilience.ApplyAllPatches` がパッチ直前に `LambdaTranslator.SafeReadableBytes` で読み取り可能範囲を確認してから `Il2CppMethodInfo::methodPointer` の先頭バイト機械語を検査し、共有された自明なスタブなら自動でパッチをスキップして警告を残します。パターン判定は純粋関数 `X64Decoder.IsTrivialStub` で、`X64DecoderTests` が認識すべきスタブ 12 種と拒否すべきコード 8 種（`ret 8`、途切れたバイト、`mov rax,rcx; ret`、通常の関数先頭など）を固定しています (v2.6.7)。中身のある関数同士が畳み込まれた場合は `IcfScanner` が共有数で捕捉します（1 章）。
4. **フック対象引数の型変更 (2026-11-19 ~ 12-01):** Harmony は Prefix/Postfix 引数を**名前だけで**対象引数に結び付け、型は見ません。アップデートで `int lane` が `long lane` になったり `Action<int>` が `Action<long>` になったりしてもパッチは問題なく付き、初回呼び出しでサイズの違う値を読んでゴミ値・スタック破損・ネイティブクラッシュが起きます。コンパイルは旧インターロップで行っているためコンパイルエラーもなく、`PatchPreflight`（消えたメンバー）・ICF 検査でも捕まりません。→ `PatchSignatureCheck` が起動時にパッチ引数・位置引数 (`__0` 等)・フィールド注入 (`___field`、アンダースコア/大文字小文字変形含む)・`__instance`/`__result`/`ref object` 値型拒否 (`bool`↔`byte`・`char`↔`short` 別扱い)・ポインタ型を対象シグネチャと照合し、値/ポインタ型不一致・存在しない引数・静的対象 `__instance`・void 対象 `__result` ならスキップし、参照型不一致は警告します。ゲームを起動する前には `tools/sigcheck` で同じ判定をオフラインで確認します。同じ理由で `ResolveMethod` が正確なシグネチャで見つけられず名前・個数で代替したら `[Harmony/Resolve]` 警告を残し、アップデートで同名オーバーロードが増えたら（0-引数オーバーロード追加時に `AccessTools.Method(..., null)` が `AmbiguousMatchException` を飲み込む罠まで `SameNameMethods` 先行照会で遮断）適当に選ばずパッチ引数一覧に合うオーバーロードが**1 つだけのとき**選んで直接付けます。逆に引数型を指定した対象が消えたら `PickChangedSignature` が同名 1 つだけでパッチ引数と合うメソッドを選んで付けます。**新しいパッチを書く際、対象にオーバーロードが増える余地があるなら `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(...) })]` で引数型を指定してください。**
5. **フック対象型が消える (2026-12-07, v2.8.3):** `[HarmonyPatch(typeof(X), …)]` の `typeof(X)`（と引数型配列）は属性 blob に型名として入っており、`GetCustomAttributes(typeof(HarmonyPatch))` 時に解決されます。アップデートで `X` が消えたり名前が変わったりするとその場で `TypeLoadException` — v2.8.2 まではパッチクラスを探すループ内でこの例外が出て**パッチが 1 つも付きませんでした**（オフライン迂回含む、`tools/sigcheck` も落ちる）。`IsDefined(typeof(HarmonyPatch), false)` は属性型だけを見て引数を解決しないため（実験確認）、パッチ検索はそれで行い、属性読み取り・対象解決・事前検査はパッチごとの `try` 内で行います。そのパッチだけ「対象メソッドが見つからずスキップ」（必須パッチなら `[Harmony] 필수 패치 빠짐`）と残ります。`SourceHygieneTests.HarmonyPatchAttributesAreReadOnlyInsideTry` が `try` 外の属性読み取りを防ぎます。
