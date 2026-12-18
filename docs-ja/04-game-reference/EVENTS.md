[한국어](../../docs/04-game-reference/EVENTS.md) · [English](../../docs-en/04-game-reference/EVENTS.md) · [日本語](EVENTS.md) · [简体中文](../../docs-zh-CN/04-game-reference/EVENTS.md)

> このドキュメントは韓国語版の翻訳です。

# イベントの痕跡とゲーム内蔵オプション

## エイプリルフール

このビルドに残っているエイプリルフールの痕跡は以下のみです。文字列リテラル、`dump.cs`、Addressables カタログ、一般データファイルをすべて調べました。

| 痕跡 | 内容 |
| --- | --- |
| Steam 実績 | `APRIL_FOOLS_START`、`APRIL_FOOLS_COMPLETE`。`TitleManager.Start` と `PlayManager.<Start>d__10` で日付が 4/1 の場合に付与 |
| ノーツ揺れオプション | `NoteShake`（下記） |
| プロフィールアイコン | `aprilfools2022_icon` |

- オプションを日付で隠すコードはありません（`DateTime.get_Month` の呼び出し箇所を全数確認）。
- 日付を 4/1 に偽装しても実績が解除されるだけです。Steam サーバーに送信されるため行わないでください。
- リザルト画面が変わる楽曲はエイプリルフール楽曲ではなく `zantetsuken` と `lustroustravelremix`（2022 クリスマス）です ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md))。

### 2023 エイプリルフール「ラミの反乱」 (EA 0.2.039)

当時はモード選択画面が落書き風に変わり、ラミを押すとイベント楽曲 `It's RAMIx` に入れました。
現在のビルドにはその落書きテーマはありません（モード選択シーンは 8 個のみ）。楽曲自体は残っています（`itsramix_assets_all_*.bundle`、バンク `itsramix.bytes`、SOLAR 04/07/11/14、LUNAR 03/06/11/14、プレビュー）。

## ノーツ揺れ (`NoteShake`)

ゲーム内蔵オプションです。MOD は sxtg2 の `NoteSway` を移植せず、こちらを使うよう案内しています。

```text
NoteObject.GetPosX / set_HeadPosition (RVA 0x67EC40 / 0x67F470)
  オプション "NoteShake" の値が "Disable" でなければ
  x オフセット = sin(head / 1000 * freq) * amp * sign
  ノーツごとに最初の一回: freq = Random(2.22, 6.66), amp = Random(20, 44), sign = ±1
  head が判定線までの距離なので、判定線で 0 に収束する
```

- オプション定義 (`sharedassets0.assets`): `NoteShake`、OnOff、0 = Enable / 1 = Disable、楽曲開始前オプションサムネイル `StandbyThumb_NoteShake`
- 保存先: `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\options` (`NoteShake=1` がオフ)

## 季節テーマ

モード選択テーマ（2021 Xmas など）は装備アイテムです。日付によって自動変化しません ([MODE_SELECT.md](MODE_SELECT.md))。

## 出席報酬

毎月 1 日午前 0 時 (KST/JST) に初期化される出席表です。ARKK を受け取れます。MOD はウィンドウの自動表示のみオフにできます ([OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md))。
