[한국어](../../docs/02-systems/PLAY_ASSIST.md) · [English](../../docs-en/02-systems/PLAY_ASSIST.md) · [日本語](PLAY_ASSIST.md) · [简体中文](../../docs-zh-CN/02-systems/PLAY_ASSIST.md)

> このドキュメントは韓国語版の翻訳です。

# プレイ補助

コード: `Features/PlayAssist.cs`

リニューアル判定パイプラインは `SixtarGate.Play.JudgeProcessor` です。

## セッション開始検知

`JudgeProcessor` コンストラクタパッチはこのビルドでは**一度も呼ばれません。**
そのため `Judge()` / `OnTickEvent` / `SetPressedState` のうち最初に呼ばれた箇所でインスタンスポインタが変わっていれば新しいプレイとみなして初期化します:
- 判定幅 `_range._timings` (ms) 読み取り → 判定バー目盛り
- `add_OnNoteJudged` 購読 → 判定バードット
- config 再読み込み、カスタムノーツスキン初期化

## 判定フロー (オリジナル)

```text
Judge()  (毎フレーム)
  ├─ IsAutoJudge ? ProcessAutoJudge(tick)           judgeID 0, delta 0
  └─ JudgeLongTick(tick)                            押していれば 0、そうでなければ 3 (REDSTAR)
     CheckMissBreak(tick)                           頭を逃したら 3
JudgeHeadTick(lane)  (キー入力)                      範囲内なら 0~3
  └─ すべて OnTickEvent(JudgeResult) を通過
       → JudgeData.TickJudgeList に積み、OnNoteJudged をブロードキャスト
         → コンボ、スコア、ライフ、リザルト、GearObject.PlayNoteEffect (レーンの光)
```

## AutoPlay

`Judge()` / `EnsureSession` で `IsAutoJudge = true`（セッションあたり 1 回適用）。ゲーム内蔵のオート経路をそのまま使います。
`set_IsAutoJudge` は 44 個の関数とコードを共有しているため**呼び出しのみ**行いパッチしません。

## AllPerfect

`OnTickEvent(JudgeResult)` Prefix で `result.judgeID = 0`。ヒット、オート、ミス (3) すべてこの関数を通るためコンボ・スコア・リザルトにすべて反映されます。`AutoPlay=1` が同時にオンの場合はレーンの光を消しません (v2.4.5)。

**レーンの光の問題 (2026-10-30 修正):** `NoteEffectObject.Play(judge)` は REDSTAR 用エフェクトがないと何も点灯しません。そのため元のゲームは押していないロングノーツ胴体ティックや逃した頭に光が出ません。
AllPerfect がこれを BLUESTAR に変えると BLUESTAR の光が点灯し、ロングノーツを押していなくてもティックごとにレーンが押されたように点滅しました。
→ `OnTickEvent` Prefix で元の値が 3 だったか記憶し（Finalizer で解除）、`GearObject.PlayNoteEffect` (RVA `0x6772E0`) Prefix でその場合だけスキップします。`OnNoteJudged` → ギアまでは同期呼び出しなのでフラグの範囲が一致します。

**2026-11-16 補強:** 「元々 3 だったときだけ消す」では足りず、押していないレーンでギアボタンとレーンの光が点灯する症状が続けて報告されました（Oriental ギアのスクリーンショット）。そのため条件を広げました: AllPerfect のとき **元々 3 だったか、そのティックのレーン (`result.tick.LaneIndex`) が `PlayAssist.LanePressed` (= `SetPressedState` のミラー) で押されていなければ**光を消します。本当に叩いたノーツは判定瞬間にレーンが押されています（`SetPressedState` が先に来て、ゲームが離すのを `DelayReleaseLane` で遅らせる）。実機: 3 曲プレイ、症状消失、クラッシュ・例外 0。どの判定が RedStar 条件をすり抜けたかは確認できませんでした（追跡フックがクラッシュを起こしたため、`AGENTS.md` 5 章）。

- 確認したこと: Oriental・default ギアの `GearObject.animationConnector` は `PressLane`/`ReleaseLane`（入力）15 個だけで `NoteJudged` アニメーションがありません (`tools/datadump/gear_animations.py`)。`PressLane` 通知は `StartrailPatternPlayer.<SetInputMap>b__0` からのみ、`NoteJudged` (`EJudge`) 通知は `<RegisterIngameDataNotifier>b__0` からのみ送られます。レーンバインドはキーボードのみ (`LL='D', L='F', R='J', RR='K', GATE='Space | H', LT='S', RT='L'`、キービューアがプレイ開始時に 1 回記録) — PC の仮想パッド (Flydigi) は原因ではありません。

## MaxScore

`ScoreProcessor.UpdateScore` は `floor(fraction / notes * 1000000.0)` をネイティブ定数で計算します（Transpiler 不可）。
→ Prefix で `OnScoreUpdate` / `OnReverseScoreUpdate` デリゲートを `ScoreMath` 倍率ラッパー（上限 10 億・int 飽和）に差し替え、`Finalizer` で元に戻します（v2.3.8、`IsMaxScoreCustom == false && ScoreInvertCountdown == false` または `OnReverseScoreUpdate == null` なら早期リターンして無コスト通過, v2.4.5/v2.4.8）。

スコア反転オプションの初期値: `GearObject.SubscribeObserver` (RVA `0x678FE0`) が `ReverseScoreObserver` を作り `targetNumber = 1000000f` で始めます。Postfix で MaxScore に差し替えます。

## スコア反転カウントダウン

ゲームのスコア反転値は `1000000 − 失ったスコア` です（実測: パーフェクトならずっと 1000000）。
`ScoreInvertCountdown=1` なら reverse デリゲートを空関数に差し替えておき、Postfix で元の reverse に `満点 − 今回のスコア` を渡します。獲得したスコア分だけ減って曲終了時に 0 になります。
（`UpdateScore` は reverse を score より先に呼ぶため Postfix で処理します。）

## 記録保存ブロック

`PlayRecordModule.RecordPlayData / RecordCoursePlayData / RecordLicensePlayData` Prefix でブロックします。
条件: **カスタム楽曲プレイ (`Core.IsCustomTrackActive`)**、`BlockSave`、AutoPlay、AllPerfect、MaxScore ≠ 1000000 のいずれかに該当 (v2.4.5)。

## 判定オフセット符号

`JudgeResult.deltaTime = inputTime − noteTime`（負数 = 早い）。sxtg2 と逆なので判定バーは符号を反転して + が FAST です。

## フック例外隔離 (v2.7.5)

`JudgeProcessor.Judge`・`OnTickEvent` Prefix、`SetPressedState`・`GearObject.SubscribeObserver` Postfix は例外をゲームメソッドへ漏らさず、初回のみ `[PlayAssist] 플레이 보조 훅 실패` 警告を残します。判定フックはノーツごとに呼ばれるため、アップデートで `JudgeResult` フィールドなどが変わったときに判定自体が止まったり `Player.log` がノーツごとに増えたりする危険がありました。失敗するとその判定はゲーム本来の動作になります（AutoPlay・AllPerfect 補助のみ抜ける）。記録ブロック `bool` Prefix はオリジナル実行可否を決めるためそのままにします。`SourceHygieneTests.MediaHooksAreGuarded` がこのファイルも検査します。
