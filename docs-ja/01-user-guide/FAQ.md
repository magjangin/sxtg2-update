[한국어](../../docs/01-user-guide/FAQ.md) · [English](../../docs-en/01-user-guide/FAQ.md) · [日本語](FAQ.md) · [简体中文](../../docs-zh-CN/01-user-guide/FAQ.md)

> このドキュメントは韓国語版の翻訳です。

# よくある質問

実際に寄せられた質問をまとめました (2026-10-30)。詳しい根拠は各回答のリンク先にあります。

## プレイ

### オールパーフェクトをオンにしたら、押していないロングノーツでレーンの光がずっと点灯したままになります
修正済みです (PR #1)。

- **原因:** 元々のゲームではミス (REDSTAR) 判定時にレーンの光を点灯しません。オールパーフェクトがミスを BLUESTAR に変えたことで、押していないロングノーツ胴体のティックごとに BLUESTAR の光が点灯していました。
- **現在:** 元々ミスだったティックはスコアとコンボのみ BLUESTAR として扱い、光は点灯しません。

→ [PLAY_ASSIST.md](../02-systems/PLAY_ASSIST.md)

### オリジナル楽曲の難易度は 4 つですか、5 つですか？
**基本は 4 つ (COMET, NOVA, SUPERNOVA, QUASAR) で、一部の楽曲のみ 5 つ目の STARLIGHT が追加されています。**

- STARLIGHT はソーラーとルナーを別々に判定します。
- アンロックも別々に行います。

→ [DIFFICULTIES.md](../04-game-reference/DIFFICULTIES.md)

### 毎日出席報酬ウィンドウが出てきます。出ないようにできますか？
`config.txt` の `SkipAttendancePopup=1`（デフォルト値）であれば自動では表示されません。

- その日の報酬 (ARKK) は受け取っていない状態のまま残ります。
- 受け取りたい日は `0` に変更してゲームを再起動してください。

→ [OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md)

## スキンと DLC

### DLC を買ったのにスタンバイに新しいスキンが出ません
MOD の不具合ではありません。

- **スキンが付属する DLC:** ギア/ノーツスキンが入っている DLC は **WACCA と KALPA の 2 つだけ**です。残りの DLC は楽曲やテーマです。
- **既に見えていたスキン:** MOD がアンロック確認を常に通過させるため、これらのスキンは**購入前から既に一覧に表示されていました。** そのため購入しても新しく増える枠がありません。
- **追加ダウンロード:** DLC の内容はすべて基本インストールファイルに含まれているため、別途ダウンロードするものもありません。

KALPA パックのスキンはギア `Reincarnation of Kalpa`、`Cosmic Symphony` とノーツ `Reincarnation of Kalpa`、`Cosmic Symphony` です。一覧の順番ではノーツ 9・10 番、ギア 11・12 番です。

→ [DLC.md](../04-game-reference/DLC.md), [SKINS.md](../04-game-reference/SKINS.md)

### ギアスキンは多いのに、対になるノーツスキンが少ない気がします
その通りです。**ギア 22 種、ノーツ 11 種**であり、両者は互いに紐づかない別個のオプションです。

| 区分 | スキン |
| --- | --- |
| ギア・ノーツ対 (8 ペア) | default, fkns, gothic, pianist, stellar, voyager, Reincarnation of Kalpa, Cosmic Symphony |
| WACCA | ギア 4 個 ↔ ノーツ 1 個 |
| ギアのみ | defaultna, Arch, Cat, Equalizer, HeartBeat, Oriental, Relic, Rose, StarBeat, Steampunk |
| ノーツのみ | voyagerorigin, snowflake |

→ [SKINS.md](../04-game-reference/SKINS.md)

### 隠しノーツスキン `button01` があると聞いたのですが？
**ありません。** かつて誤って案内されていた内容です。

- `button01_*` はノーツではなく、**ギア両側のキーボタン画像**です。
- 使用するギアは default, defaultna, gothic, stellar, pianist, voyager です。
- ノーツスキン一覧 (`NotePackage`) には 11 種類しかありません。
- そのためイースターエッグでもなく、スタンバイに出すものでもありません。

→ [SKINS.md](../04-game-reference/SKINS.md)

## リザルト画面

### ある楽曲ではリザルト画面でシイの代わりに別のものが表示されます。エイプリルフールやハロウィン楽曲ですか？
いいえ。切り替わる楽曲は **2 曲だけ**です。

| 楽曲 ID | リザルト画面 |
| --- | --- |
| （その他の全楽曲） | **シイ** (`ShiiDefault`) |
| `zantetsuken` | **`Rath`** モデル + 専用映像・音楽 + 「Voyage Complete」文字 |
| `lustroustravelremix` | **`Christmas_2022`** モデル・映像・音楽（2022 クリスマス） |

- **条件:** TRAVEL モードで **70 万点を超えてクリア**する必要があります。失敗するか 70 万点以下ならシイが出ます。
- **その他のモード:** OUTER SPACE、LICENSE TEST は常にシイのデフォルト演出です。
- **カスタム楽曲:** 楽曲 ID が一覧にないため常にシイです。

→ [RESULT_ANIMATIONS.md](../04-game-reference/RESULT_ANIMATIONS.md)

## モード選択画面

### モードがいくつもありますが、それぞれ何ですか？
| モード | 内容 |
| --- | --- |
| **TRAVEL MODE** | 通常プレイ。SOLAR (7 レーン) / LUNAR (5 レーン) を選んだあと楽曲を 1 曲ずつプレイします。CUSTOM タブもここにあります |
| **OUTER SPACE** | コースモード。決められた複数曲を続けてプレイします（WACCA テーマでは OrbitalTravel） |
| **LICENSE TEST** | 段位認定。試験コースに合格するとライセンスを受け取れます |
| **ADVENTURE** | ストーリーモード。エピソード、カットシーン、楽曲によるバトル、報酬 |
| **VOYAGE REPORT** | 統計。プレイ回数、クリア数、難易度別記録、よくプレイした曲 |
| **LESSON / TUTORIAL** | チュートリアル。**Default テーマでのみ**入れます |
| **UNITY QUEST** | 全テーマで「開発中」のため入れません |

「開発中」の項目を選ぶと効果音と開発中の案内だけが出て遷移しません。

選曲画面左側の **UNITY SESSION (F5)** は UNITY QUEST とは別の機能です。

### チュートリアルがロックされています
現在お使いのモード選択テーマが **2021 Xmas** だからです。チュートリアルは Default テーマでのみ開いています。

モード選択画面の見た目（テーマ）は装備したアイテムで変わり、8 種類（Default, 2021 Xmas, Crossing Delta, Flower & Destiny, 東方 01, Luminous & Darkness, WACCA, KALPA）があります。

→ [MODE_SELECT.md](../04-game-reference/MODE_SELECT.md)

## 画面・ログ

### 選曲画面右側リストのジャケットが消えました
コード整理中に誤って消してしまったもので、すぐ元に戻しました (PR #4)。現在は正常に表示されます。

→ [MEDIA_SYSTEM.md](../02-systems/MEDIA_SYSTEM.md)

### コンソールに黄色い行が出ます
- **MOD が原因だった 2 つ:** `AccessTools.GetTypesFromAssembly … LightProbesQueryDisposeJob` の警告ブロックは解消しました (PR #5)。
- **残る 1 行:** `[Il2CppInterop] Class::Init signatures have been exhausted` は MelonLoader が直接出しているメッセージです。MOD 側では消せず、動作への支障はありません。

→ [TROUBLESHOOTING.md](TROUBLESHOOTING.md)
