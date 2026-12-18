[한국어](../../docs/02-systems/CUSTOM_TRACKS.md) · [English](../../docs-en/02-systems/CUSTOM_TRACKS.md) · [日本語](CUSTOM_TRACKS.md) · [简体中文](../../docs-zh-CN/02-systems/CUSTOM_TRACKS.md)

> このドキュメントは韓国語版の翻訳です。

# カスタム楽曲と CUSTOM タブ

コード: `Core.cs`、`Managers/CustomTrackManager.cs`、`Features/CustomMusicSelect.cs`

## なぜ独立したタブなのか

最初は `AllTrackSelector.GetList` にカスタム楽曲を混ぜていました。ALL TRACKS に公式曲と混ざってしまい見つけにくかったためです。
そこでカテゴリ行に **CUSTOM** タブを 1 つ追加し、そのタブを選んだときだけカスタム楽曲一覧を返すようにしました。公式カテゴリはそのままです。

## タブの追加

| フック | 種類 | 行うこと |
| --- | --- | --- |
| `CategorySelectController.LoadData` (RVA `0x605740`) | Postfix | 静的リスト `Categories` に `"CUSTOM"` を追加 |
| `RhythmGameUtils.GetSelectableCategoty` (RVA `0x6B72C0`) | Postfix | 返却配列の末尾に `"CUSTOM"` を追加 |

タブ名の表示はゲームの `CategorySelectViewer.GetCategoryDisplayName` が自動で先頭大文字・大文字化して表示します。

## 一覧の構築

`TrackSelectController.GetTracks(string category)` (RVA `0x617CF0`) Prefix:

```text
category == "CUSTOM" ?
  ├─ いいえ → オリジナル実行 (return true)
  └─ はい → キャッシュがなければ
            1. GetAllTracks() から "Starting Point"(TrackData) → 最初の TrackData → 最初の曲の順で雛形 (template) を選択（フォールバック時は警告）
            2. CustomTrackManager.CreateCustomTrackList(template)
                 アルバムごとに new TrackLoader.TrackData { TrackID, DisplayName, Composer, Category="CUSTOM",
                   DisplayBPM, solarLevels/lunarLevels (= info.txt 難易度), BGAOffset·VisibilityID·UnlockID·
                   UpdateData·ArtistInfos は雛形からコピー }
            3. MediaOverrideManager.PreloadAll (ジャケットバックグラウンドデコード)
          → キャッシュを __result に、return false
```

- 雛形を使う理由: `TrackData` には画面が期待するフィールドが多くあります。空オブジェクトで作ると一部の画面で NRE が出ます。
- 難易度配列長は雛形に従います（通常 4）。info.txt の難易度が足りなければ雛形の値、それもなければ `"10"`。
- 同じ一覧を再利用するためタブを行き来してもコストがありません。`CUSTOM` タブ進入時に `RefreshIfChanged()` で `hwa\` ルートと直下の曲フォルダのファイル一覧・サイズ・更新日時（列挙結果属性、ファイルごとの stat なし）を畳み込んだ値を比較し、変わったときだけ再スキャンします（1 秒に 1 回のみ確認）。2026-11-20 以前はフォルダ更新日時のみを見ていたため `info.txt` の上書き保存が反映されませんでした。
- **差分再スキャン (v2.3.4):** フォルダ別指紋（ファイル名・サイズ・更新日時）が前回スキャンと同じ曲は `info.txt`・BMS を読み直さずアルバムを再利用します。v2.3.5 からは全体の指紋も同じ 1 回のディレクトリ走査で計算します（以前は起動 2 回・再スキャン 3 回列挙）。
- **`hwa\` フォルダ削除検知 (v2.10.2):** ゲーム実行中に `hwa\` フォルダを削除または移動すると指紋が `0`（スキャンの空結果と同じ値）になり、次の CUSTOM タブ進入時に一覧が空になります。以前は指紋計算例外を「変化なし」とみなしていたため消えた曲が残り続けていました。
- **診断ログ (v2.11.46):** 新しく読んだ曲ごとにノーツなし・音源なし・非対応形式 (`HwaScan.FindProblem`) を `확인 필요:` 警告 1 行として、譜面がなくスキップしたフォルダを名前一覧として残します。変化がなく再利用した曲は再通知しません。
- **内側フォルダ (v2.11.44):** 直下サブフォルダに譜面がなければその内側のフォルダを 1 階層だけ見ます (`HwaStamp.InnerSongDirs`)。スキャンと変更確認指紋が同じ関数を使うため内側の曲を直しても再スキャンされます。`__MACOSX` はスキップします。
- **ロックされたファイル (v2.11.42):** スキャン瞬間にエディタやアンチウイルスが譜面や楽曲情報を排他オープンしていると 20・40ms 間隔で 2 回再試行し、それでも駄目なら前回読んだ値（初回ならデフォルト値）を表示します。こうした曲は再利用記録に入れず次の CUSTOM タブ進入時に読み直します（連続 5 回まで）。
- **ジャケット差し替え (v2.3.4):** ジャケットキャッシュキー = 楽曲 ID + ジャケットファイルサイズ・更新日時 (`JacketStamp`)。同名画像を差し替えても CUSTOM タブ再進入（再スキャン）後に読み直されます。

## リザルト → 一覧復帰位置

問題: `SelectTrack` (RVA `0x619510`) が `"LastSelectedTrack"` フラグに楽曲 ID を保存し、`LoadData` (RVA `0x618500`) がその ID を**公式曲一覧 (AllTracks)** から探します。カスタム ID は見つからず一覧の先頭の曲に戻っていました。

解決 (`CustomMusicSelect.cs`):
- `SelectTrack` Postfix / `GotoPlayScene` Prefix: 最後のカスタム楽曲 ID を記憶（公式曲を選ぶと消去）
- `LoadData` Postfix: CUSTOM 一覧から同じ ID の `ITrack` を探して `SelectedTrack` に設定

ゲームを再起動すると記憶がないため従来どおり先頭の曲から始まります。

## 多言語楽曲情報とメタデータ

`Loaders/TrackInfoParser.cs`（楽曲情報テキスト）、`Loaders/BmsParser.cs`（BMS ヘッダ）、`Loaders/TextDecoder.cs`（エンコーディング）がタイトル・アーティスト・難易度を読み取ります。2026-11-09 の監査で見つかった問題を同日修正しました ([AUDIT_2026-11-09.md](../03-development/AUDIT_2026-11-09.md) 1 章、オフラインテスト 49 件合格)。

**タイトル/アーティスト優先順位:** 楽曲情報テキストから読んだ値 → BMS `#TITLE`/`#ARTIST` → フォルダ名（アーティストは `Custom Artist`）。BMS の値はテキストから**値を読めなかったときだけ**使います。sxtg2 譜面の大部分がテンプレート値 `#TITLE test` を持っているためです (2026-11-08 PR #14)。

**楽曲情報テキスト** (`{譜面名}.txt` → `trackinfo.txt` → `info.txt` → 最初の `.txt`):
- 1 行に `キー: 値`。区切りは半角 `:` と全角 `：` のうち先に出たもの（値の中のコロンはそのまま残る）。
- キーは小文字にしてから比較。同じ項目が複数回出た場合は**最初の値**を使います。
  - 曲タイトル: `곡 제목`, `곡제목`, `title`, `曲名`, `歌名`, `标题`, `標題`, `タイトル`（部分一致）、`제목`, `曲目`（完全一致）
  - アーティスト: `아티스트`, `artist`, `composer`, `艺术家`, `藝術家`, `曲师`, `曲師`, `작곡`, `作曲`, `作者`, `アーティスト`（部分一致）
  - 難易度: `난이도`, `difficulty`, `level`, `难度`, `難度`, `等级`, `等級`, `難易度`, `レベル`（部分一致）
- 無視するキー: サブタイトル・譜面作者 (`sub`, `副`, `부제`, `谱`, `譜`, `chart`, `채보` を含む)、作詞・編曲・映像/イラストクレジット (`作词`, `作詞`, `작사`, `lyric`, `编曲`, `編曲`, `편곡`, `arrange`, `bga`, `illust`, `イラスト`, `jacket` を含む — ただし `作曲`/`composer`/`작곡` も入っていれば (`作词/作曲`) アーティストとして読み取る)。`BGA作者` が `作者` としてアーティストに拾われていた問題は v2.3.5 で解決。
- 難易度区切り: `,` `，` `、` `/` `／` `;` `；` 空白・タブ・全角空白。全角数字 `１０` も読めます。数字に付いた文字は無視 (`9+`, `Lv.9`, `Comet 3 / Nova 6`)。読めない位置 (`-`, `0`, 負数, `없음`) は**位置を保ったまま**雛形楽曲の値を使います (v2.11.41)。v2.3.5~v2.11.40 ではそのような値を捨てていたため `3, 6, 9+, 12` の QUASAR 12 が SUPERNOVA の位置へずれていました。

**エンコーディング (`TextDecoder`):** BOM (UTF-32/UTF-8/UTF-16) があればそのまま、なければ厳格な UTF-8。UTF-8 でなければ順に試してエラーなく展開できる最初のエンコーディングを使います。
- 「システム ANSI」はメモ帳の ANSI と同じ Windows システムロケール（コントロールパネルの「Unicode 対応でないプログラムの言語」、`GetACP`）です。v2.7.2 までは .NET 表示言語のコードページを使っていたため、表示言語が英語・システムロケールが韓国語の PC では CP949 ファイルが GBK で先に展開され中国語に文字化けしていました (v2.7.3 修正)。システムロケールが CJK でなければ表示言語の値、それも違えば候補から外します。
- 楽曲情報: システム ANSI（韓国語 Windows = CP949、中国語 = GBK; CJK 2 バイトコードページのときのみ）→ GBK(936) → Big5(950) → Shift-JIS(932) → CP949。
- BMS: Shift-JIS(932、BMS 慣例) → システム ANSI → CP949 → GBK。それでも `#TITLE`/`#ARTIST` に文字化け文字 (U+FFFD) が残る場合はその値を捨ててフォルダ名を使います。
- 半角カタカナ保留 (v2.6.3): ある候補の結果に半角カタカナ (`ｱ`~`ﾟ`) しかなく全角仮名・漢字が 1 つもない場合、CP949 ハングル（例: `봄날` → `ｺｽｳｯ`）を Shift-JIS と誤認して展開した可能性があるため保留します。後の候補からハングルが ⅔ 以上の結果が出ればそちらを、なければ保留した結果を使います。v2.11.40 からは Shift-JIS 結果に漢字が混ざっていても元バイト列に `0x81~0x9F` が 1 つもなければ同様に保留します（`사랑했지만` → `ｻ邯鉎ﾟﾁｸ` のように稀な漢字が混ざってすり抜けていたケース。韓国語曲タイトル 28 件で試すと 5 件が化けていたのが 0 件に改善）。
- 制限: CJK 2 バイトエンコーディング同士はバイト範囲が重なるため「エラーなく展開できる」だけでは区別できません。韓国語 PC では GBK ファイルが CP949 として展開され意味不明なハングルになります。人から受け取ったファイルは UTF-8 で保存してください。
- ゲーム言語が韓国語・日本語・英語のみのため、簡体字専用の文字は □ で表示される場合があります（実機未確認）。

**`NormalizeMetadataText`（タイトル・アーティスト・フォルダ名に適用）:**
- 全角空白 `　` → 半角空白、連続空白を 1 つに、前後空白を除去。ハングル・漢字・仮名は変えません。
- 短縮形内の空白を除去: `you'  re` → `you're`, `don ' t` → `don't`, `it ' s` → `it's`, `I ’ m` → `I'm`, `rock '  n '  roll`/`Rock ‘n’ Roll` → `rock 'n' roll`, `3 o ' clock` → `3 o'clock`, `D ' Arc` → `D'Arc`。
- クォート文字 `'` `’` `‘` `` ` `` `＇` `′` がこのパターンに一致するときのみ `'` に変換されます（パターン外のクォートはそのまま）。
- 変更しないもの（誤検出防止、実測）: `Guns N' Roses`（クォート前に空白がなければ接頭辞とみなさない）、`Mister 'T'`、`the 'S' Club`、`M 'Hello'`（クォートで囲まれた語）、`Livin' On A Prayer`、`L'Arc~en~Ciel`。

## カスタム楽曲の判別

`SixtarGlobal.GotoPlayScene` Prefix で以下のいずれかに該当すればカスタム楽曲です。
- `track.Category` が `"CUSTOM"`（大文字小文字無視, v2.3.3~）
- `track.TrackID` が `CUSTOM_` で始まる（大文字小文字無視）。判定は `HwaScan.IsCustomTrackId` の 1 か所にまとめられ、楽曲 ID 生成 (`HwaScan.TrackIdFor`)・選曲位置復元 (`CustomMusicSelect`)・音源名解釈 (`AudioMath.TryParseAudioName`) が同じ接頭辞定数 `HwaScan.TrackIdPrefix` を使います (v2.10.5)。
- 空の hwa フォルダ用テスト曲 (`Starting Point (Custom 1-Note)`) は ID が `CUSTOM_1NOTE_DEFAULT` なので上記接頭辞ルールで判別されます（表示名は見ません）。

判別されると `Core.IsCustomTrackActive = true`、`CustomTrackManager.CurrentSelectedAlbum` = そのアルバム。
`GotoPlayScene` Prefix で `CustomMarathon.OnPlayStarting` の直前に `ModConfig.ReloadIfChanged()` を呼ぶため、`config.txt` の `CustomMarathon` 変更が次の曲から即座に反映されます。
`GotoMusicSelect` Postfix で両方解除します（マラソンで次の曲へ移るときは維持）。
