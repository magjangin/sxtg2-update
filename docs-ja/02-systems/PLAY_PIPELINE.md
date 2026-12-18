[한국어](../../docs/02-systems/PLAY_PIPELINE.md) · [English](../../docs-en/02-systems/PLAY_PIPELINE.md) · [日本語](PLAY_PIPELINE.md) · [简体中文](../../docs-zh-CN/02-systems/PLAY_PIPELINE.md)

> このドキュメントは韓国語版の翻訳です。

# プレイ進入と楽曲終了

コード: `Core.cs`

## 0. 楽曲分類 (`SixtarGlobal.GotoPlayScene` Prefix)

カテゴリ `CUSTOM` またはトラック ID `CUSTOM_*` ならカスタム楽曲と印を付けアルバムを探します。分類・設定リロードで例外が出たら (v2.7.5) 前の曲のカスタム状態が残らないよう公式曲として扱い、警告だけ出してオリジナルの `GotoPlayScene` をそのまま進めます（以前は例外が楽曲開始自体を止めていた）。マラソン待機列の構成は v2.6.1 から別途隔離されています。マラソン途中で `hwa\` から削除された曲（アルバムがないか譜面ファイルが消失）は次の曲へ移る際にスキップし、総曲数から差し引きます（v2.10.8、以前は譜面のない曲でローディングするか空項目 1 つでマラソン全体を中断していた）。確認自体が失敗したらそのまま開始してゲーム側の判断に任せます。

## 1. バンク・SXGTBIN 照会スキップ

公式曲の元の流れ:

```text
SixtarGlobal.GotoPlayScene
  → <>c__DisplayClass54_0.<GotoPlayScene>b__12(ISixtarAssetBundle ab)   (RVA 0x7EB2E0)
       ab.LoadAsset<TextAsset>(trackID)
  → b__13: RuntimeManager.LoadBank(ta), args.BankName = ta.name, "SXGTBIN_{pattern}" 照会
  → b__14: args.Pattern = ta.text, BGM 停止, MoveScene("Renewal_Play")
```

カスタム楽曲はバンク TextAsset が null のため `LoadBank` で NRE が発生しローディング画面で止まります。
→ `b__12` Prefix でカスタムなら `args._BankName_k__BackingField = trackID` だけ入れ、`b__14(new TextAsset(譜面テキスト))` を直接呼んでから `return false`。

## 2. 譜面注入

リニューアルプレイシーンでは `PatternConverter.Initialize` が `MikazukiConverter.Parse(string)` (RVA `0x7F0F20`) を呼びます。
Prefix でカスタムなら:

```text
bmsContent = CustomTrackManager.LoadChartText(album)   (失敗時は 1 ノーツ基本譜面)
__result = new BMSConverter().Parse(bmsContent)
return false
```

基本譜面 `#BPM 160 / #00211:01000000 / #08511:00000000` は 85 小節（約 128 秒）の長さで 2 小節目にノーツ 1 つです。1 小節目に置くと開始線と重なるため 2 小節目に移しました。

## 3. 曲が終わるタイミング

終了条件 (`FinishProcessor.UpdatePatternTime`, RVA `0x6401A0`):

```text
TrackEndOffset + TrackEndTiming + _finishOffset(3秒) <= patternTime  →  OnFinished
```

遭遇した問題:
1. ノーツ 1 つだけの譜面は `TrackEndTiming` が 0 のためノーツを叩いて 3 秒でリザルトへ遷移した
2. `Initialize` Postfix で延ばしても、プレイ開始直後にゲームが `TrackEndTiming = 0.3` に書き戻した（実測）
3. `set_TrackEndTiming` は 11 個の関数とコードを共有 (ICF) しているためパッチしてはいけない
4. ノーツより音源が長い曲（하얀 그리움: ノーツ 237.5 秒、音源 257.8 秒）はノーツが終わって 3 秒後に終了した

解決:
- **曲長 = max(`album.Duration`, Game チャンネルストリーム長)** (`CustomSongLength`)
- `UpdatePatternTime` Prefix: `offset + timing < 曲長` なら `TrackEndTiming = 曲長 - offset`
- `SoundModuleForFMOD.GetGamePlayAudioLength` Postfix: 曲長を返す（元々は Game チャンネルイベントがなく 0）
- `FinishProcessor.Initialize` Postfix: 初期値も曲長に (`LatestNoteTiming = 長さ - 3`)

## 4. レガシー経路

以前は旧版プレイシーン (`ManagerPlayOld.Set`, `SXGTReader.ReadByTextAsset`) と `BMSConverter.Parse` ガードもパッチしていました。
カスタム楽曲はリニューアル経路しか通らず（実測シーン一覧に旧版プレイシーンなし）、ガードは何も変えていなかったため 2026-10-30 に削除しました。
