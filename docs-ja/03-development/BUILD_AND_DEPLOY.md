[한국어](../../docs/03-development/BUILD_AND_DEPLOY.md) · [English](../../docs-en/03-development/BUILD_AND_DEPLOY.md) · [日本語](BUILD_AND_DEPLOY.md) · [简体中文](../../docs-zh-CN/03-development/BUILD_AND_DEPLOY.md)

> このドキュメントは韓国語版の翻訳です。

# ビルドとデプロイ

## 準備物

- .NET SDK 6.0 以上
- ゲームに MelonLoader 0.7.3 をインストールして 1 回起動 (`MelonLoader\Il2CppAssemblies` 生成)

`mod/SixtarGateMod.csproj` は `$(GameDir)` 配下から MelonLoader・Interop DLL を参照します（デフォルト `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`）。パスが異なる場合は環境変数 `SIXTAR_GAME_DIR` を設定するか、`mod/Directory.Build.props.user`（Git 無視）で `<GameDir>` を上書きしてください。ビルド時は `ValidateGameDir` ターゲットが先に `$(MelonNet6Dir)`・`$(InteropDir)` の存在を確認し、決定的ビルド (`Deterministic`・`PathMap`、Release `DebugType=none`、`<LangVersion>12.0</LangVersion>`) を使用します。

```text
$(GameDir)\MelonLoader\net6\MelonLoader.dll, 0Harmony.dll, Il2CppInterop.*.dll
$(GameDir)\MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll ほか
```

## ビルド

```powershell
dotnet build mod/SixtarGateMod.csproj
```

出力: `mod\bin\Debug\net6.0\SixtarGateMod.dll`。警告 0 / エラー 0 が正常です。

## テスト（ゲーム DLL 不要）

```powershell
dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
```

テストは MelonLoader .NET ランタイム (`MelonLoader\net6\MelonLoader.runtimeconfig.json`) と同じ**グローバル化固定モード** (`InvariantGlobalization`・`PredefinedCulturesOnly`) で回ります (v2.7.8)。ゲーム内では `CultureInfo.CurrentCulture`/`CurrentUICulture` が常にインバリアントカルチャ（名前 `""`）のため、通常ランタイムでしか通らないカルチャ依存コードをテストで捕捉するための措置です（v2.7.7 の言語バグはこの差で見逃していました）。`RuntimeParityTests` はこの設定が抜けると失敗し、`SourceHygieneTests.CurrentCultureIsOnlyAFallback` はカルチャを OS API の補助値以外で使えないよう防ぎます。

## MOD 本体コンパイル検査（ゲーム DLL 不要、2026-11-23）

```powershell
dotnet run --project tools/bodycheck -c Release            # 検査
dotnet run --project tools/bodycheck -c Release -- --self-test   # 検査器が意図的なエラーを捕捉するか確認
dotnet run --project tools/bodycheck -c Release -- --interop "<ゲーム>\MelonLoader\Il2CppAssemblies"   # ローカル全体検査
```

単体テストは純粋モジュールのみを net8.0 でコンパイルするため、MOD 本体 (net6.0) だけで壊れるエラー（.NET 7+ 専用 API、MOD 内部メソッド名誤字、構文エラー）はゲームがある PC でビルドするまで分かりませんでした。`tools/bodycheck` は Roslyn で `mod/**/*.cs` 全体を `SixtarGateMod.csproj` と同じ設定でコンパイルします。参照は net6.0 参照アセンブリと公開 NuGet の MelonLoader 0.7.3・HarmonyX 2.10.2・Il2CppInterop 1.5.1 です。CI で単体テストの次に回り、失敗すると終了コード 1 です。

- 同じソースを net8.0 参照でもコンパイルし、net6 だけで出るエラーを **.NET 7+ API** として報告します。
- ゲームインターロップがないことによるエラー（型・名前空間が見つからない、`SixtarGlobal.X` のように見つからない大文字名のメンバーアクセス）と、見つからないゲーム型が混ざった文で起きる連鎖エラーは除外します（2026-11-23 時点でそれぞれ 844 件、92 件）。残りはすべて報告します。
- **限界:** ゲーム API のメンバー名・シグネチャは検査できません（ローカルビルドと `tools/sigcheck` の役割）。ゲーム型が混ざった文内の別のミスも一緒に隠れ、MOD 自身の型名の誤字は「型が見つからない」に分類され除外されます。NuGet の MelonLoader/Il2CppInterop はゲームフォルダのものとビルドが異なる場合があります。ゲーム PC では `--interop` 全体検査もローカルで合格確認済みです（2026-12-05 時点でソース 40 個、エラー 0）。

## デプロイ

`$(GameDir)\Mods` フォルダが存在すればビルド後に自動で `SixtarGateMod.dll` をコピーします（ゲーム実行中に DLL がロックされていれば警告のみ出力しビルドは成功）。自動コピーをスキップするには `-p:SkipDeploy=true` を渡してください。

## リリース (`tools/release.ps1`)

ゲーム DLL がないとビルドできないため GitHub Actions ではなくゲームがインストールされた PC で実行します。

```powershell
.\tools\release.ps1            # バージョン一致確認 → Release ビルド → 単体テスト → bodycheck → sigcheck → dist\SixtarGateMod.dll + ノート下書き
.\tools\release.ps1 -Publish   # 上記 + main = origin/main・クリーンなツリー確認 → タグ v<バージョン> プッシュ (local リモートには main+タグ) → gh release create
.\tools\release.ps1 -Deploy    # 検証済み DLL をゲーム Mods\ へ配置（ゲーム終了時のみ、既存 DLL は dist\Mods-backup\ へバックアップ, v2.11.55）。-Publish と併用可
```

- バージョン基準は csproj `<Version>`。`Core.cs` `MelonInfo`、`docs/00-overview/PROJECT_OVERVIEW.md`、`CHANGELOG.md` `## [<バージョン>]` のいずれか 1 つでも異なれば中断します（`SourceHygieneTests` も一致を強制）。
- **ゲームフォルダへのデプロイは別です。** リリースビルドは `-p:SkipDeploy=true` のため `Mods\` に触れません。そのため 2026-12-12 には v2.11.49 までリリースしたのにゲーム `Mods\` には v2.11.1 が残っていました。v2.11.55 から `release.ps1` は `Mods\SixtarGateMod.dll` のバージョンが今回のビルドと異なれば警告し、`-Deploy` を指定すると配置します（ゲーム実行中なら配置せず通知、配置後 SHA256 照合）。差し替え前の DLL は `dist\Mods-backup\SixtarGateMod-<バージョン>.dll` として残し最新 5 個のみ保持します（v2.11.61、公開バージョンは GitHub リリースにも存在）。ゲームフォルダは `-GameDir` → `SIXTAR_GAME_DIR` → `mod\Directory.Build.props.user` → デフォルトパスの順（csproj と同じ）。
- 既存のタグなら中断するため先にバージョンを上げます: `python -I tools/docs_sync.py --bump X.Y.Z` が csproj・`MelonInfo`・`PROJECT_OVERVIEW.md`・`docs/README.md` 基準時点・`CURRENT_STATUS.md` 1 行目を一度に変更し `CODE_STRUCTURE.md` 行数も合わせます (v2.6.1)。テスト件数（`CODE_STRUCTURE.md` テスト表・見出し、`AGENTS.md`）もテストファイルの `[Fact]`+`[InlineData]` 行数に合わせます (v2.6.9)。`CHANGELOG.md` `## [X.Y.Z]` 項目は直接書きます。`--check` は書き込まず差分のみ報告します（終了コード 1、`SourceHygieneTests` の `DocsVersionHeadersMatchCsproj`・`CodeStructureLineCountsMatchSources`・`TestCountsInDocsMatchSources` と同じ検査、CI でも実行）。v2.7.9 から `--bump` は現在の csproj バージョンより低いバージョンを拒否し（誤字防止、意図的に下げる場合のみ `--allow-downgrade`）、`--trx <結果.trx>` を渡すとドキュメント件数の根拠である静的集計 (`[Fact]`+`[InlineData]` 行数) を実際の xUnit 実行件数と照合します（CI と `release.ps1` が使用）。`[MemberData]`・`[ClassData]` が増えると静的集計不能と通知します。
- リリースノートの `릴리즈 스크립트 검증` には単体テスト合格件数、`bodycheck` 合格、`sigcheck` 要約 1 行、DLL SHA256 が入ります (v2.6.9)。合格件数は v2.7.9 からコンソール出力（韓国語 `통과:`/英語 `Passed:` ロケール依存）の代わりに TRX 結果ファイルから読み、同じ TRX で `docs_sync.py --check --trx` を回してドキュメント数値が違えば公開前に止めます（`python` がなければ警告のみ）。`local` リモート（ローカルミラー）があればタグと一緒に `main` も上げます（v2.6.8 まではタグのみ上がりミラーの `main` が遅れていた）。
- ノート下書きは `dist\notes-v<バージョン>.md` 1 つだけ残します: 新しい下書きを書いた後、前バージョンの下書きを消します（v2.10.9、公開済みノートは GitHub リリースにある）。タグ・`local` ミラープッシュは `git push -q` で正常進行メッセージを stderr に出しません（呼び出し側が `2>&1` で受けると 5.1 が `NativeCommandError` のように赤く表示していたもの、失敗メッセージはそのまま）。
- ネイティブコマンドは終了コードのみで判定します（Windows PowerShell 5.1 が正常な stderr を例外に変える問題, v2.3.3・v2.3.5）。`-Publish` なしで回すときはオフラインでも `git fetch` と `git ls-remote` の失敗をスキップします (v2.4.4)。
- `tools/sigcheck` は実行引数 (`args[1]`) → `SIXTAR_GAME_DIR` → ビルド時 `mod/Directory.Build.props.user` の `<GameDir>`（アセンブリメタデータ）→ デフォルト `H:\` の順でゲームフォルダを探します (v2.4.4)。

## 確認

1. ゲーム起動
2. `MelonLoader\Latest.log` で `[Harmony] 패치 N개 모두 적용 완료`
3. 変更した機能をゲーム内で直接確認
4. ゲーム内部エラーは `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log`

## リポジトリ作業フロー

- リモート: `https://github.com/magjangin/sxtg2-update`（公開）
- 機能ごとにブランチ → PR → merge → リモート・ローカルブランチ削除
- コミットしないもの (`.gitignore`): `mod/bin`, `mod/obj`, `mod/Directory.Build.props.user`, `tests/*/bin`, `tests/*/obj`, `tools/*/bin`, `tools/*/obj`, `il2cpp_dump/`, `cpp2il_out/`, `src_dummy/`, `slices/`, `logs/`, `input/`, `*.dll`, `.reatool/`, `dist/`, `.vs/`, `.idea/`, `*.pdb`, `caplens*.txt`, `*.user`

## ゲームバージョン固定

Steam Build `26218612` で作成し `26455233`・`26945073` (`Release 1 (1028)`) で実機検証しました。ゲームがアップデートされると関数アドレスと構造が変わり一部パッチが失敗することがあります。

アップデート後の点検手順:
1. ゲームを 1 回起動します（MelonLoader が interop と Cpp2IL 出力を再生成）。アップデート前に起動した場合は `[UpdateGuard] Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다` 警告が先に出ます (`appmanifest` の `TargetBuildID`・`StateFlags`, v2.6.8)。起動ログの `[UpdateGuard]` が未検証ビルドだと警告し、`지난 실행과 달라진 것: … A → B` で `GameAssembly.dll`・`global-metadata.dat`・`UnityPlayer.dll` のサイズ・PE リンク時刻・メタデータバージョン/ヘッダ変化と MelonLoader/Il2CppInterop バージョン（`loaderVersion`, 2026-11-23~、古い記録になければ比較しない）変化を通知します（2026-11-18 から同サイズ再ビルドも捕捉。`UserData\SixtarGateMod.BuildState.txt` と比較。メタデータ・Unity ランタイム・MOD ローダーが変わればインターロップ型・フィールドオフセットが変わった可能性があるため 2~3 段階を特に念入りに）。パッチ適用後の `업데이트 점검 결과:` 1 行が正常/一部欠落/必須欠落/未検証を要約します。指紋はパッチがすべて付いたときのみ更新されます。
2. `powershell -ExecutionPolicy Bypass -File tools\version_diff\check_update.ps1` — 基準 `cpp2il_out` と新出力の型 (`T`)・フィールド (`F`)・メソッド (`M`) 差分（ソート済み線形比較）、そのうち MOD がフックする型に掛かる行、**[2b] 新ビルドのみにあるサーバー・Steam 依存型・メソッド**（`dumpdiff --offline-candidates`、RVA 変更のみの行・ラムダ・フィールド除外、あれば警告 — `OfflineBypass` がまだ覆っていない新 BACKND・Steam 呼び出し候補で、サーバー停止後のコールバック待機フリーズを防ぐには即時コールバックフックを追加, v2.8.2）、`slices/` 関数バイト比較を出力します（`SIXTAR_GAME_DIR` 未指定時は `mod/Directory.Build.props.user` の `<GameDir>` も自動探索）。Release ビルドされた MOD DLL があれば 5 段階で `tools/sigcheck` を回し、全パッチ（`NoteEffects` 動的フック 2 個含む計 139 個）の Prefix/Postfix/Finalizer 引数一致および `PatchPreflight.CheckTokens` IL トークン解決（ゲーム未起動状態で消えたインターロップメンバー検出）を**新しい** `Il2CppAssemblies` 基準で照合します（終了コード 1 = 起動時にスキップされるパッチあり、警告/失敗時は `check_update.ps1` も終了コード 1 を返し `-UpdateBaseline` をブロック — 強制差し替え時は `-Force`）。単独実行: `dotnet run --project tools\sigcheck -- [MOD DLL] [ゲームフォルダ]`。ビルド `26945073` (v2.6.0) 基準で合格 133・エラー 0・警告 0・ランタイム照合必要 6・オーバーロード選択 0・シグネチャ変更選択 0（以前 `26455233` 基準合格 114）。クロージャコールバック 6 個は IL2CPP ランタイムがないと対象を見つけられないため `런타임대조필요` と集計され、パラメータ・IL トークン検査はオフラインでも同様に実施されます。
3. MOD を再ビルドし（コンパイルエラー = シグネチャ変更）、ログの `[Harmony] 패치 '...' 실패`、`[Harmony/Preflight] … 건너뜀`（インターロップから消えたメンバー — コンパイルは旧 interop で行ったか名前が同じで型が変わった場合）、`[Harmony/Signature] … 건너뜀`（フック対象引数の名前・値/ポインタ型が変わった — Harmony は名前だけで結び付けるためそのまま付けると誤った値・クラッシュ）、`[Harmony/Signature] … 참조 형식 불일치`（警告のみ）、`[Harmony/Resolve]`（誤字対応メソッドを正確なシグネチャで見つけられず名前・個数で代替したか、プロパティ対象にオーバーロードが増えてパッチ引数で自動選択/保留したか、引数型を指定した対象が消えて同名 1 つだけのメソッドをパッチ引数で確認して選んだ — 1 つでも選ぶと `업데이트 점검 결과` が「正常」の代わりに実機確認を要請。sigcheck では `오버로드`/`시그니처변경` 行）、`[Harmony/ICFGuard] … 건너뜀`、`[Harmony] 필수 패치 빠짐` 行を確認します。`[ICFScan]` が新ビルドで共有数を数え直して `UserData/SixtarGateMod.IcfCounts.txt` に残します（対象別 `0xRVA=個数|共有メソッド`）。メタデータが変わっていれば `il2cpp_dump` も作り直します ([REVERSE_ENGINEERING.md](REVERSE_ENGINEERING.md))。
   - **ICF 個数再確認:** 新 `GameAssembly.dll` で Il2CppDumper を回して得た `script.json` を `check_update.ps1 -ScriptJson <パス>` に渡すと（または `python -I tools\version_diff\icf_check.py <script.json> docs\02-systems\HOOK_TABLE.md`）、静的パッチ 137 個 (+ 動的 2 個 = 139 個) のアドレス共有数を数え直します。`[ICF 증가]` が出た対象はアップデートで別関数と畳み込まれたためパッチすると誤った `this` で実行されます（実行時 `IcfScanner` も同じものを自動で捕捉してスキップしますが、ジェネリックインスタンスコードは数えないためこのスクリプトを補助に使用）。2026-12-05 ビルド `26945073` (v2.6.0) 基準 139 個の結果: 増加 0、未検出 0、RVA 変更 0。
   - **ラムダ翻訳:** ビルドが変わると `[LambdaTranslator] 게임 빌드 변경 감지 -> … 재번역` と `번역 완료: 새로 번역 10개` が出ます（2026-11-14 以前は 9 個）。`'…' 기계어 대조 실패`、`필드 '…'를 읽는 후보가 n개`、`유일한 후보 …의 본문에서 소유자는 읽지만` 警告があれば、そのラムダ（たいていジャケットコールバック）を `dis.py` で開いてどのフィールドを読んでいるか確認し、`config.txt` の `DebugLog=1` で `how=` 値を確認します。機械語照合コードを直した場合は `dotnet run --project tools\lambdascan -- "<ゲーム>\GameAssembly.dll"`（RVA はビルド `26455233` 基準なので新ビルドでは `dis.py` で見つけた RVA に差し替える必要あり）で確認します。新ビルドで `X64Decoder` が全命令を読めるかは `python -I tools\lambdascan\capstone_lengths.py <GameAssembly.dll> <新 script.json> caplens.txt` 後に lambdascan 第 2 引数へ `caplens.txt` を渡すと確認できます（`길이 다름 0, 미지원에서 멈춤 0` である必要があります）。
4. **カスタム楽曲を 1 曲リザルト画面までプレイ**し、`Latest.log` の `[UpdateGuard] 게임 내부 예외` 警告（本来 `Player.log` にのみ出ていた Unity 例外）を確認します。起動・選曲だけ見て終わってはいけません。リザルト画面までゲーム内部例外なく到達すれば MOD が `[UpdateGuard] … 이 PC에서 실기 확인된 지문으로 기록했습니다` を出力し `BuildState.txt` に `verifiedPlay=` を残します（次回起動からこの PC では「未検証」警告が消え、ゲームファイルが変わると自動破棄されます）。例外があった場合は `플레이 중 게임 내부 예외 N건` 警告が代わりに出ます。
5. 問題がなければ `mod/Managers/UpdateGuard.cs` の `VerifiedBuilds` にビルド ID を、`VerifiedGameAssemblies` にそのビルドの `GameAssembly.dll` サイズ（バイト）と PE `TimeDateStamp` を追加し（自動記録はこの PC にのみ残るため他環境用にソースにも記載）、`check_update.ps1 -UpdateBaseline` で基準を差し替えます。サイズ・PE タイムスタンプ記録は `.acf` を書き換えてアップデートを止めた場合やマニフェストなしでインストールした場合（および同サイズビルドの区別）でもビルドを正しく判別するために使います。

関数本体の確認は `python -I tools\version_diff\dis.py <GameAssembly.dll> il2cpp_dump\script.json <名前一部 または 0xRVA>`（call 対象名表示）で行えます。逆にどのクラスを誰が呼んでいるかは `python -I tools\version_diff\xrefs.py <GameAssembly.dll> il2cpp_dump\script.json <クラス完全名>`（直接 call/jmp + TypeInfo/MethodInfo 参照。仮想・インターフェース呼び出しとシーンの MonoBehaviour メッセージは見えない）。
