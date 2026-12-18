[한국어](../../docs/02-systems/PLAY_OVERLAY.md) · [English](../../docs-en/02-systems/PLAY_OVERLAY.md) · [日本語](PLAY_OVERLAY.md) · [简体中文](../../docs-zh-CN/02-systems/PLAY_OVERLAY.md)

> このドキュメントは韓国語版の翻訳です。

# 判定バーとキービューアオーバーレイ

コード: `Features/Overlay.cs`、`JudgmentBar.cs`、`KeyViewer.cs`、`PauseWatch.cs`、`CustomMarathon.Draw`

## なぜ uGUI なのか

このゲームビルドでは IMGUI 描画 (`GUI.DrawTexture`、`GUI.Label`、`GUIStyle(GUIStyle)`) が除外されており、毎フレーム `Method unstripping failed` が発生します。
そのため 1 つの `Canvas` (ScreenSpaceOverlay、sortingOrder 32000) に `Image`/`Text` をプールしてイミディエイトモードのように使います。

```text
Overlay.Begin()           キャンバス生存・画面サイズ・キャンバス倍率は 30 フレームごとにのみ読み取り (2026-11-23)
Overlay.Rect(Box, Color, Sprite?)
Overlay.Label(Box, text, Color, size, anchor, outline)
Overlay.End()             今回使わなかったプールオブジェクトを非表示、描画順序を整える
```

座標 `Box` は IMGUI と同じく左上原点、画面ピクセルです。

## パフォーマンス原則 (2026-10-30)

このインターロップビルドでは `new Rect(...)`、`rect.x`、`Mathf.Clamp01`、`new Color(r,g,b,a)`、`Color.white`、`Rect ==` のような **Unity 値型ヘルパーがすべてネイティブ呼び出し** (`il2cpp_runtime_invoke`) になり、結果をボックス化します。オーバーレイがこれをフレームごとに数百回行っていました。

| 変更内容 | 方法 |
| --- | --- |
| 座標計算 | マネージドコード `Box` record struct、`MathF` |
| 色生成 | `Overlay.Rgba(r,g,b,a)` = `new Color { r = … }`（フィールド初期化は純粋マネージドコード） |
| プールオブジェクト更新 | 各オブジェクトが位置・色・スプライト・文字・サイズ・整列・アウトライン・有効状態 (`Item.Go` キャッシュ) をマネージドコードで記憶し、変化時のみ IL2CPP 呼び出し |
| 描画順序 | `Item.SiblingOrder` 単調増加順のみ検査し、逆転した要素だけ `SetAsLastSibling`（ティック追加/期限切れごとに発生していた全体再整列・キャンバス再構築を除去, v2.4.5） |
| 判定バー形状テクスチャ | ピクセル単位の `SetPixel` の代わりに RGBA 配列を一括アップロード |
| 判定バー文字 | 描画時に 1 回遅延生成して再利用 (2026-11-23) |
| Unity オブジェクト null 比較 | Rect/Label ごとの `_root == null` (IL2CPP `op_Equality`) をマネージドフラグ `_ready` へ。30 フレームごとにキャンバス・破棄されたフォント（再解決時は既存 `Text` プールへ伝播）を確認し、`HideAll()` は毎フレーム経路ではなく破棄されたキャンバスを確認 (v2.3.5, v2.4.5, v2.4.8) |
| アウトライン | プールオブジェクトがアウトラインなし → ありへ再利用されるときも `effectColor` アルファを更新 (v2.3.5) |
| マラソンバナー文字 | 残り秒数が変わったときだけ作り直す |

**描画順序がなぜ重要か:** プールオブジェクトを呼び出し順に再利用すると兄弟順序（= 描画順序）と食い違い、後から作られた半透明のキー箱がキー文字を覆って文字が灰色↔白でちらつきました。また `Core.OnLateUpdate` で `KeyViewer.Draw()`（固定 35 個 `Image` プール）を `JudgmentBar.Draw(now)` より先に描画し、判定バーのティック追加/期限切れがキービューアプールインデックスとキャッシュを押し出さないようにします (v2.4.3)。

## 判定バー

- 判定は `JudgeProcessor.OnNoteJudged` 購読で受け取ります。ロングノーツは頭ティック (`TickJudgeList.Count == 1`) のみ使います。
- 判定幅はセッション開始時に `JudgeRange._timings` から読みます（デフォルト 36/85/136/187ms）。
- ドットは 1.5 秒かけて徐々に消えます。期限切れティックは有効インデックスを進め、16 個以上溜まったら一括整理して `Array.Copy` を最小化します。`ShapeCache` 整理は `Reset()` 時に `Overlay.InvalidateSpriteCache()` とともに実行し、`Overlay.MakeSprite(tex)` 失敗時は `Texture2D` を即座に破棄します。`-0.0f` の符号ビットを除去し AutoPlay 0 ms でも `"+0.0 ms"` と表示します (v2.4.8)。

## キービューア

- 押下状態: `JudgeProcessor.SetPressedState(int lane, bool)` Postfix。レーン順 LL, L, R, RR, Gate, LT, RT。
- 表示順: Solar `LT LL L GATE R RR RT`、Lunar `LL L GATE R RR`。
- キー名: リニューアル入力モジュール `InputListenerForUnityNewInputSystem._sixtarInputAction` の `PlayAction` バインド。なければ旧版 `InputListener`、それもなければ約 2 秒再試行後にレーン名。
  - 再試行は 10 フレームごと（`FindObjectOfType` が重いため）。
- マス名短縮 (`KeyLabel`, v2.6.5): 最初のバインドのみ、4 文字（書記素単位）。`GetBindingDisplayString` オプション 0 は短い表示名があればそれを返すため、`Left Shift`・`LShift` どちらも `LSFT`。テンキーは `Numpad 4`/`Num 4` → `N4`、`Numpad Enter` → `NENT`（以前はすべて `NUMP` で区別不可）、`Enter` → `ENT`、`Page Down` → `PGDN`、マウス `Left Button` → `LMB`。実機ログで確認された形式は基本キー (`D F J K SPC S L`) のみのため残りの形式は実機未確認。
- リニューアルプレイシーンには旧版 `InputListener` がありません（実測）。

## 非表示

`OnSceneWasLoaded` でシーンが `Renewal_Play` でなければ `PlayAssist.EndPlay()` → `Overlay.HideAll()` でプールオブジェクトを即座に非アクティブ化し、マラソンリザルトバナーもないときは `OnLateUpdate` の冒頭で即リターンして非プレイシーンで IL2CPP 呼び出しが起きないようにします。マラソンリザルト画面で Esc を押して中断するときも `Overlay.HideAll()` を呼びバナーを即座に下げます。一時停止メニューが開いている間 (`PauseWatch.IsPaused`, `CommonPauseProcessor._pauseTime >= 0`) も判定バー・キービューアを隠してメニューを遮らないようにします（`_processorObj` のマネージド参照保持により早期 GC を防止）。

## 判定バー形状スプライト失敗 (v2.7.6)

カプセル・ひし形 (`JudgmentBarShape`・`JudgmentBarRangeShape` 1・2) は純粋モジュール `Features/ShapeMask.cs` が白色 RGBA マスクを作り (`ShapeMaskTests`)、生アップロード (`MediaOverrideManager.TextureFromRgba`) でスプライトを生成します。あるサイズでアップロード・`Sprite.Create` が失敗すると、そのサイズは今回のプレイ中は四角形で描画し（`ShapeFailed`、プレイごとにクリア）再試行しません。以前は失敗を記憶しなかったため毎フレーム形状ごとに `w*h*4` バイト（300×24 なら 28KB）のバッファを作り直してアップロードを再試行し警告を出し、`Sprite.Create` 例外で判定バー全体が描画できなくなっていました。
