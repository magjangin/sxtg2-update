[한국어](../../docs/00-overview/DATA_FLOW.md) · [English](../../docs-en/00-overview/DATA_FLOW.md) · [日本語](DATA_FLOW.md) · [简体中文](../../docs-zh-CN/00-overview/DATA_FLOW.md)

> このドキュメントは韓国語版の翻訳です。

# データフロー

## 1. ゲーム起動

```text
Core.OnInitializeMelon
  ├─ CustomTrackManager.Initialize      ワーカースレッド: hwa\ 配下のフォルダごとに BuildAlbumInfo
  │    ├─ TrackInfoParser.ParseTrackInfo    タイトル/アーティスト/難易度
  │    ├─ BmsParser.ParseBmsFile            基本 BPM、最終ノーツ終了時刻
  │    └─ 音源・プレビュー・動画・ジャケットのパス（存在するファイルのみ）
  ├─ ModConfig.Initialize               config.txt 生成/マイグレーション、チャレンジトグルを 0 に
  ├─ CustomNoteSkin.Initialize          ワーカースレッド: CustomNotes\*.png デコード + スタンプスナップショット
  ├─ Harmony クラス別適用              + PatchPreflight / PatchSignatureCheck / IcfScanner
  └─ Core.CustomPlayReady               必須 5 パッチすべて成功時のみ CUSTOM タブを有効化
```

## 2. モード選択画面

```text
AttendanceController.Initialize → <WaitUpdateCheck>d__6 コルーチン
  state 0~2: アップデート確認、出席表・本日の報酬を受け取る
  state 3  : 受け取る報酬があれば AttendanceRewardPopup を開く
             └─ SkipAttendancePopup=1 ならここで終了 (AttendancePopup.cs)
```

## 3. 選曲 (MusicSelect)

```text
CategorySelectController.LoadData (Postfix)      Categories に "CUSTOM" を追加
RhythmGameUtils.GetSelectableCategoty (Postfix)  選択可能カテゴリ配列にも追加
TrackSelectController.GetTracks("CUSTOM") (Prefix, return false)
  └─ 初回のみ: Starting Point TrackData を雛形としてアルバムごとに複製 → キャッシュ
               + MediaOverrideManager.PreloadAll（ジャケットのバックグラウンドデコード）
TrackObject.SetTrack / <LoadThumbnail>b__1 (Postfix)  リスト行ジャケット
TrackInfoViewer.Set (Postfix)                         中央の大きいジャケット
SoundModuleForFMOD.Play("preview_" + id) (Prefix)     プレビューを FMOD Core ストリームへ
TrackSelectController.SelectTrack / LoadData          リザルトから戻ったときのカーソル復帰
```

## 4. プレイ進入

```text
SixtarGlobal.GotoPlayScene (Prefix)
  ├─ ModConfig.ReloadIfChanged()               config.txt の変更を即時反映（CustomMarathon 含む）
  └─ CUSTOM 楽曲なら IsCustomTrackActive = true、CurrentSelectedAlbum を設定
SixtarGlobal.<>c__DisplayClass54_0.<GotoPlayScene>b__12 (Prefix, return false)
  └─ FMOD バンク・SXGTBIN 検索をスキップして b__14(new TextAsset(譜面テキスト)) を直接呼び出し
PlayLoadingManager コールバック (Postfix)            ローディング画面ジャケット
MikazukiConverter.Parse (Prefix, return false)
  └─ CustomTrackManager.LoadChartText（キャッシュ）→ ゲーム BMSConverter.Parse → Pattern
```

## 5. プレイ中

```text
SoundModuleForFMOD.Play(trackID, Game)      音源ストリーム
BackgroundUIProcessor.Initialize / b__2      BGA URL、PlayBGA/PauseBGA 差し替え
JudgeProcessor.Judge                         セッション検知、AutoPlay
JudgeProcessor.OnTickEvent                   AllPerfect（RedStar だったティックは発光を省略）
GearObject.PlayNoteEffect                    └─ その省略をここで実行
ScoreProcessor.UpdateScore                   MaxScore、スコア反転カウントダウン
StartrailPatternRenderer.GetNoteObejct       カスタム/ランダムノーツスキン
NoteObject.set_HeadPosition / set_NoteLength 速度カオス、ヒドゥン/フェード（必要な setter のみ動的アタッチ）
CommonPauseProcessor.Initialize                一時停止処理ポインタ保持 · PlayStyle 同期
FinishProcessor.UpdatePatternTime            楽曲終了 = max(最終ノーツ+3秒, 音源の長さ)
Core.OnLateUpdate                            KeyViewer → JudgmentBar → CustomMarathon（一時停止時は非表示）
```

## 6. リザルト

```text
TrackInfoModule / TravelBackgroundModule コールバック  リザルトジャケット
PlayRecordModule.Record*PlayData (Prefix)              記録保存ブロック条件に該当すればブロック
ManagerWebRequest / BackEndRankingService              スコアアップロードをブロック
SixtarGlobal.GotoMusicSelect (Prefix)                  マラソンなら次の楽曲へ
```
