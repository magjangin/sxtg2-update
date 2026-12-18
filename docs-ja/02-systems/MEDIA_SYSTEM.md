[한국어](../../docs/02-systems/MEDIA_SYSTEM.md) · [English](../../docs-en/02-systems/MEDIA_SYSTEM.md) · [日本語](MEDIA_SYSTEM.md) · [简体中文](../../docs-zh-CN/02-systems/MEDIA_SYSTEM.md)

> このドキュメントは韓国語版の翻訳です。

# ジャケットと BGA

コード: `Managers/MediaOverrideManager.cs`、`Loaders/PngDecoder.cs`、`Features/CustomBga.cs`、`Features/CustomJackets.cs`

## ジャケットの読み込み

| 経路 | タイミング | 方式 |
| --- | --- | --- |
| `RequestAlbumSprite` | 選曲（中央、リスト行） | 非同期: ワーカースレッドで `PngDecoder` により RGBA デコード → メインスレッドで `TextureFromRgba` 1 回アップロード → コールバック |
| `PreloadAll` | CUSTOM タブ初回進入・`hwa\` 再スキャン | 全ジャケットを 1 枚ずつバックグラウンドロード（途中で再スキャンされたら完了後に新しいリストへ継続, v2.6.4） |
| `GetOrCreateAlbumSprite` | ローディング・一時停止・リザルト | キャッシュ参照（なければ同期 `LoadImage`） |

- 1080p PNG をメインスレッドで `ImageConversion.LoadImage` すると 50~100ms 止まります。そのため非同期化しました。
- Unity 自体の非同期経路 (`DownloadHandlerTexture`) はこのビルドではコンストラクタが削除されているため使えません。
- `PngDecoder` は非インターレース PNG の 8 ビット（カラー形式 0/2/3/4/6）、16 ビット（0/2/4/6、上位バイト）、1/2/4 ビット（グレースケール 0・パレット 3）に対応しています（16 ビット・低ビット深度は v2.6.3 から。以前はメインスレッド `LoadImage` でジャケットごとに 50~100ms カクついていました）。それ以外（JPG、インターレース、グレースケール/RGB `tRNS`、4,000 万ピクセル超 `MaxPixels`、破損した zlib）は `false` を返して `LoadImage` で代替します。v2.3.5 からはワーカースレッドが既に読み込んだバイト列をそのまま渡し、メインスレッドでファイルを読み直しません（ファイル I/O 失敗時もメインスレッドの同期再読み込みをスキップ, v2.4.8）。
- ジャケットファイルは共有モード (`TextDecoder.ReadAllBytesShared`) で読みます (v2.6.4)。以前は `File.ReadAllBytes` だったため画像エディタが書き込みで開いていたジャケットは読み込み失敗が記録に残り、次の `hwa\` 再スキャンまでデフォルトジャケットのままでした。
- `TryGetCachedSprite` により選曲・リスト行のキャッシュヒット時はラムダ割り当てと重複した `op_Equality` を省略します (v2.4.8)。
- RGBA（カラー形式 6）は行単位で一括コピーします（v2.3.5、1080p あたり `Buffer.BlockCopy` 207 万回 → 1,080 回）。
- キャッシュキー = 楽曲 ID + ジャケットファイルサイズ・更新日時 (`JacketStamp`, v2.3.4)。非同期デコード中に同期経路が先にキャッシュを埋めた場合はテクスチャを二重作成しません (v2.3.5)。

## ジャケットを差し替える場所

すべてゲームが `Track/{id}` バンドルからスプライトを非同期読み込みし、コールバックで代入する場所です。カスタム ID は null が入って白い四角/空欄になるため、その後ろで差し替えます。

| 画面 | フック |
| --- | --- |
| 選曲 中央の大きいジャケット | `TrackInfoViewer.Set` Postfix |
| 選曲 右側リスト行 | `TrackObject.SetTrack` + `TrackObject.__c__DisplayClass18_0._LoadThumbnail_b__1` Postfix |
| ローディング | `PlayLoadingManager.OnLoadResource_Travel` + `DisplayClass34_0._b__2/_b__4` Postfix |
| 一時停止 | `Play.Pause.TrackInfoViewerModule.Set` Postfix + 0.1/0.4/1.0 秒後に再適用 |
| リザルト | `Result.TrackInfoModule.DisplayClass13_0._Show_b__3/_b__4`、`TravelBackgroundModule.DisplayClass5_0._InitializeModule_b__1` |
| プレイ背景 | `BackgroundUIProcessor.Initialize` Postfix + 再適用コルーチン |

一時停止・プレイ背景はコールバックの代わりに再適用コルーチンを使います。そのコールバック (`_Set_b__3_1`、`<Initialize>b__1`) が他の複数の関数とコードを共有 (ICF) しており、パッチすると無関係な画面で実行されてしまうためです。

> リスト行ジャケット欄は**存在します。** 以前の記録に「リストプレハブにジャケット Image なし」と書かれていたため 2026-10-30 の整理時にフックを消したところ、実画面で空欄が出たためすぐ復旧しました。

### フック例外隔離 (v2.7.4)

ジャケット・BGA フック（選曲中央・リスト行・ローディング・一時停止・リザルト画面、`BackgroundUIProcessor` 初期化・動画コールバック・`IsVideoPlayable`）は例外をゲームメソッドへ漏らしません。初回のみ `[Jacket] 커스텀 자켓 적용 실패`/`[BGA] 커스텀 BGA 처리 실패` を警告し、その画面はゲームの基本動作へフォールバックします。以前はアップデートで UI フィールドが変わるとリスト行 (`TrackObject.SetTrack`) 例外がスクロールごとに漏れて曲一覧が壊れるおそれがありました。

## BGA (動画)

ゲーム本来の BGA 経路は VideoClip 専用です。

```text
BackgroundUIProcessor.Initialize → Track/{id} バンドル → <Initialize>b__2(VideoClip)
  bgaPlayer.clip = vc     ← カスタムは null。この代入が source を Clip に戻して URL が消える
  Prepare()
PlayBGA / PauseBGA / IsVideoPlayable: clip == null なら即 return
```

MOD:
- `Initialize` Postfix と `b__2` Postfix で `clip = null` → `source = Url` → `url = 絶対パス` の順に再設定 (`OverrideBGA`)
- `IsVideoPlayable` getter Postfix: true
- `PlayBGA` / `PauseBGA` Prefix: オリジナルロジック（開始予約、一時停止予約、遅延、ジャケット非表示）を clip チェックだけ省いてそのまま再現。遅延再生コルーチンは世代番号 (`_playSeq`) で無効化し、待機中に一時停止・再初期化された場合は起きても再生しない (v2.3.5)。

パスは必ず絶対パスです。相対パスだと VideoPlayer が `*_Data\hwa\…` から探して `WindowsMediaFoundation received empty file` を出します。
