[한국어](../../docs/03-development/BUILD_AND_DEPLOY.md) · [English](../../docs-en/03-development/BUILD_AND_DEPLOY.md) · [日本語](../../docs-ja/03-development/BUILD_AND_DEPLOY.md) · [简体中文](BUILD_AND_DEPLOY.md)

> 本文档为韩语原版的翻译。

# 构建与部署

## 准备工作

- .NET SDK 6.0 或更高版本
- 在游戏中安装 MelonLoader 0.7.3 并运行一次（生成 `MelonLoader\Il2CppAssemblies`）

`mod/SixtarGateMod.csproj` 会引用 `$(GameDir)` 下的 MelonLoader 与 Interop DLL（默认值 `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`）。如果路径不同，请设置环境变量 `SIXTAR_GAME_DIR`，或在 `mod/Directory.Build.props.user`（已被 Git 忽略）中覆盖 `<GameDir>`。构建时 `ValidateGameDir` 目标会先检查 `$(MelonNet6Dir)`·`$(InteropDir)` 是否存在，并使用确定性构建 (`Deterministic`·`PathMap`、Release `DebugType=none`、`<LangVersion>12.0</LangVersion>`)。

```text
$(GameDir)\MelonLoader\net6\MelonLoader.dll, 0Harmony.dll, Il2CppInterop.*.dll
$(GameDir)\MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll 等
```

## 构建

```powershell
dotnet build mod/SixtarGateMod.csproj
```

产物：`mod\bin\Debug\net6.0\SixtarGateMod.dll`。0 警告 / 0 错误即为正常。

## 测试（无需游戏 DLL）

```powershell
dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
```

测试以与 MelonLoader .NET 运行时 (`MelonLoader\net6\MelonLoader.runtimeconfig.json`) 相同的**全球化不变模式** (`InvariantGlobalization`·`PredefinedCulturesOnly`) 运行 (v2.7.8)。由于游戏内 `CultureInfo.CurrentCulture`/`CurrentUICulture` 始终是不变区域性（名称 `""`），这是为了让测试能够捕获在普通运行时下可通过的区域性依赖代码（v2.7.7 语言 Bug 即因该差异而漏过）。缺少此设置时 `RuntimeParityTests` 会失败，`SourceHygieneTests.CurrentCultureIsOnlyAFallback` 禁止在 OS API 辅助值之外使用区域性。

## 模组本体编译检查（无需游戏 DLL，2026-11-23）

```powershell
dotnet run --project tools/bodycheck -c Release            # 检查
dotnet run --project tools/bodycheck -c Release -- --self-test   # 验证检查器能否捕获刻意植入的错误
dotnet run --project tools/bodycheck -c Release -- --interop "<游戏>\MelonLoader\Il2CppAssemblies"   # 本地全量检查
```

由于单元测试仅以 net8.0 编译纯模块，仅在模组本体 (net6.0) 中才会出现的错误（仅限 .NET 7+ 的 API、模组内部方法名拼写错误、语法错误）此前直到在装有游戏的电脑上构建时才看得到。`tools/bodycheck` 使用 Roslyn 以与 `SixtarGateMod.csproj` 相同的设置编译整个 `mod/**/*.cs`。引用来自 net6.0 引用程序集以及公开 NuGet 上的 MelonLoader 0.7.3·HarmonyX 2.10.2·Il2CppInterop 1.5.1。在 CI 中紧随单元测试之后运行，失败则返回退出码 1。

- 同时也会用 net8.0 引用编译同一批源码，把仅在 net6 报错的问题报告为 **.NET 7+ API**。
- 会过滤缺少游戏 Interop 引起的错误（找不到类型/命名空间、对缺失大写类型如 `SixtarGlobal.X` 的成员访问）以及包含未找到游戏类型的语句所引发的连带错误（截至 2026-11-23 分别为 844 条和 92 条），其余错误全部报告。
- **局限：** 无法检查游戏 API 的成员名与签名（由本地构建与 `tools/sigcheck` 负责）。包含游戏类型的语句中的其他错误也会被一并遮蔽，模组自身类型名的拼写错误会被归类为“找不到类型”而过滤。NuGet 的 MelonLoader/Il2CppInterop 与游戏文件夹中的构建可能不同。在游戏电脑上也已本地通过 `--interop` 全量检查（截至 2026-12-05 共 40 个源文件，0 错误）。

## 部署

若 `$(GameDir)\Mods` 文件夹存在，构建后会自动将 `SixtarGateMod.dll` 复制过去（游戏运行期间 DLL 被锁定时仅输出警告，构建仍成功）。若要跳过自动复制，请传入 `-p:SkipDeploy=true`。

## 发布 (`tools/release.ps1`)

由于需要游戏 DLL 才能构建，因此在装有游戏的电脑上运行而非 GitHub Actions。

```powershell
.\tools\release.ps1            # 校验版本一致 → Release 构建 → 单元测试 → bodycheck → sigcheck → dist\SixtarGateMod.dll + 说明草稿
.\tools\release.ps1 -Publish   # 以上 + 检查 main = origin/main·工作树干净 → 推送标签 v<版本>（向 local 远端推 main+标签）→ gh release create
.\tools\release.ps1 -Deploy    # 将已验证的 DLL 放入游戏 Mods\（仅在游戏关闭时，原有 DLL 备份到 dist\Mods-backup\，v2.11.55）。可与 -Publish 合用
```

- 版本基准为 csproj `<Version>`。若 `Core.cs` `MelonInfo`、`docs/00-overview/PROJECT_OVERVIEW.md`、`CHANGELOG.md` `## [<版本>]` 任一不一致即中止（`SourceHygieneTests` 也强制一致）。
- **游戏文件夹部署是独立的。** 发布构建使用 `-p:SkipDeploy=true`，不会改动 `Mods\`。因此 2026-12-12 虽然已经发布到 v2.11.49，游戏 `Mods\` 里仍留着 v2.11.1。自 v2.11.55 起，若 `Mods\SixtarGateMod.dll` 版本与本次构建不同，`release.ps1` 会警告，传入 `-Deploy` 则会放入（游戏运行中时不放入并提示，放入后比对 SHA256）。替换前的 DLL 会备份为 `dist\Mods-backup\SixtarGateMod-<版本>.dll`，仅保留最新 5 个（v2.11.61，已发布版本在 GitHub Release 上也有）。游戏文件夹按 `-GameDir` → `SIXTAR_GAME_DIR` → `mod\Directory.Build.props.user` → 默认路径顺序查找（与 csproj 相同）。
- 若标签已存在会中止，因此请先升级版本：`python -I tools/docs_sync.py --bump X.Y.Z` 会一次性更新 csproj·`MelonInfo`·`PROJECT_OVERVIEW.md`·`docs/README.md` 基准时间·`CURRENT_STATUS.md` 首行，并同步 `CODE_STRUCTURE.md` 行数 (v2.6.1)。测试数量（`CODE_STRUCTURE.md` 测试表·标题、`AGENTS.md`）也会按测试文件中的 `[Fact]`+`[InlineData]` 行数同步 (v2.6.9)。`CHANGELOG.md` `## [X.Y.Z]` 条目需手动撰写。`--check` 不写入，仅报告差异（退出码 1，与 `SourceHygieneTests` 中的 `DocsVersionHeadersMatchCsproj`·`CodeStructureLineCountsMatchSources`·`TestCountsInDocsMatchSources` 相同，CI 也会运行）。自 v2.7.9 起 `--bump` 会拒绝低于当前 csproj 版本的版本号（防拼写错误，仅有意降级时加 `--allow-downgrade`），传入 `--trx <结果.trx>` 时还会将文档数量所依据的静态统计 (`[Fact]`+`[InlineData]` 行数) 与实际 xUnit 运行数量比对（供 CI 与 `release.ps1` 使用）。若出现 `[MemberData]`·`[ClassData]` 会提示无法静态统计。
- 发布说明的 `릴리즈 스크립트 검증` 部分包含单元测试通过数、`bodycheck` 通过、`sigcheck` 单行摘要、DLL SHA256 (v2.6.9)。通过数自 v2.7.9 起改从 TRX 结果文件读取而非控制台输出（受区域性影响的韩文 `통과:`/英文 `Passed:`），并用同一 TRX 运行 `docs_sync.py --check --trx`，若文档数值有误则在发布前中止（没有 `python` 时仅警告）。若存在 `local` 远端（本地镜像），会连同标签一起推送 `main`（截至 v2.6.8 只推标签导致镜像的 `main` 落后）。
- 说明草稿只保留 `dist\notes-v<版本>.md` 一份：写入新草稿后会删除上一版本草稿（v2.10.9，已发布的说明在 GitHub Release 上）。标签·`local` 镜像推送使用 `git push -q`，避免把正常进度输出到 stderr（调用方用 `2>&1` 捕获时 PowerShell 5.1 会标红成 `NativeCommandError`，失败消息仍保留）。
- 原生命令仅以退出码判定（解决 Windows PowerShell 5.1 把正常 stderr 当成异常的问题，v2.3.3·v2.3.5）。不带 `-Publish` 运行时，即使离线也会跳过 `git fetch` 与 `git ls-remote` 失败 (v2.4.4)。
- `tools/sigcheck` 按执行参数 (`args[1]`) → `SIXTAR_GAME_DIR` → 构建时 `mod/Directory.Build.props.user` 的 `<GameDir>`（程序集元数据）→ 默认 `H:\` 顺序查找游戏文件夹 (v2.4.4)。

## 验证

1. 启动游戏
2. 在 `MelonLoader\Latest.log` 中确认 `[Harmony] 패치 N개 모두 적용 완료`
3. 在游戏中直接验证修改的功能
4. 游戏内部错误查看 `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log`

## 仓库工作流

- 远端：`https://github.com/magjangin/sxtg2-update`（公开）
- 每个功能：分支 → PR → merge → 删除远端与本地分支
- 不提交的文件 (`.gitignore`)：`mod/bin`, `mod/obj`, `mod/Directory.Build.props.user`, `tests/*/bin`, `tests/*/obj`, `tools/*/bin`, `tools/*/obj`, `il2cpp_dump/`, `cpp2il_out/`, `src_dummy/`, `slices/`, `logs/`, `input/`, `*.dll`, `.reatool/`, `dist/`, `.vs/`, `.idea/`, `*.pdb`, `caplens*.txt`, `*.user`

## 锁定游戏版本

基于 Steam Build `26218612` 开发，并在 `26455233`·`26945073` (`Release 1 (1028)`) 上实机验证。游戏更新后函数地址和结构会发生变化，部分补丁可能会失败。

更新后检查顺序：
1. 运行一次游戏（MelonLoader 会重新生成 Interop 与 Cpp2IL 输出）。若在更新前运行，会先看到 `[UpdateGuard] Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다` 警告 (`appmanifest` 中的 `TargetBuildID`·`StateFlags`, v2.6.8)。启动日志中的 `[UpdateGuard]` 会警告当前为未验证构建，并通过 `지난 실행과 달라진 것: … A → B` 报告 `GameAssembly.dll`·`global-metadata.dat`·`UnityPlayer.dll` 的大小·PE 链接时间·元数据版本/头部变化，以及 MelonLoader/Il2CppInterop 版本（`loaderVersion`, 2026-11-23~，旧记录中缺失则不比较）变化（自 2026-11-18 起同大小重编也会捕获。与 `UserData\SixtarGateMod.BuildState.txt` 对比。若元数据·Unity 运行时·模组加载器发生变化，Interop 类型与字段偏移可能改变，需格外仔细执行第 2~3 步）。打完补丁后的 `업데이트 점검 결과:` 单行汇总正常/部分缺失/关键缺失/未验证。仅当补丁全部挂载时才更新指纹。
2. `powershell -ExecutionPolicy Bypass -File tools\version_diff\check_update.ps1` — 输出基准 `cpp2il_out` 与新输出的类型 (`T`)·字段 (`F`)·方法 (`M`) 差异（排序线性比较）、其中涉及模组 Hook 类型的行、**[2b] 仅新构建中新增的服务器·Steam 依赖类型·方法**（`dumpdiff --offline-candidates`，排除仅改 RVA 的行·Lambda·字段，若有则警告 — 作为 `OfflineBypass` 尚未覆盖的新 BACKND·Steam 调用候选，为防服务器关闭后回调等待卡死可补充立即回调 Hook，v2.8.2）、`slices/` 函数字节比对（未指定 `SIXTAR_GAME_DIR` 时也会自动查找 `mod/Directory.Build.props.user` 的 `<GameDir>`）。若存在 Release 构建的模组 DLL，第 5 步会运行 `tools/sigcheck`，按**新版** `Il2CppAssemblies` 核对全部补丁（含 `NoteEffects` 2 个动态 Hook 共 139 个）的 Prefix/Postfix/Finalizer 参数匹配情况以及 `PatchPreflight.CheckTokens` IL 标记解析（在未运行游戏状态下检出消失的 Interop 成员）（退出码 1 = 启动时会有补丁被跳过，有警告/失败时 `check_update.ps1` 也返回退出码 1 并阻止 `-UpdateBaseline` — 强制替换需 `-Force`）。单独运行：`dotnet run --project tools\sigcheck -- [模组 DLL] [游戏文件夹]`。基于构建 `26945073` (v2.6.0) 结果：通过 133·错误 0·警告 0·需运行时核对 6·按重载挑选 0·按变更签名挑选 0（此前 `26455233` 为通过 114）。6 个闭包回调需借助 IL2CPP 运行时才能定位目标，因此在离线状态下计为 `런타임대조필요`，但参数与 IL 标记检查仍同样执行。
3. 重新构建模组（编译错误 = 签名变更），检查日志中的 `[Harmony] 패치 '...' 실패`、`[Harmony/Preflight] … 건너뜀`（Interop 中已消失的成员 — 用旧 Interop 编译或同名但类型已变）、`[Harmony/Signature] … 건너뜀`（Hook 目标参数的名称或值/指针类型改变 — Harmony 仅按名称绑定，强行挂载会读出错误值或崩溃）、`[Harmony/Signature] … 참조 형식 불일치`（仅警告）、`[Harmony/Resolve]`（拼写兼容方法未能按精确签名找到而改用名称·参数个数替代，或属性目标新增重载而按补丁参数自动选择/保留，或指定了参数类型的目标消失并按补丁参数确认唯一同名方法后选用 — 只要选用任一项，`업데이트 점검 결과` 就会要求实机确认而非“正常”。sigcheck 中为 `오버로드`/`시그니처변경` 行）、`[Harmony/ICFGuard] … 건너뜀`、`[Harmony] 필수 패치 빠짐` 行。`[ICFScan]` 会在新构建上重新统计共享数量并写入 `UserData/SixtarGateMod.IcfCounts.txt`（每目标 `0xRVA=数量|共享方法`）。若元数据发生变化，也请重新生成 `il2cpp_dump` ([REVERSE_ENGINEERING.md](REVERSE_ENGINEERING.md))。
   - **重新核对 ICF 数量：** 将用新 `GameAssembly.dll` 跑 Il2CppDumper 得到的 `script.json` 传给 `check_update.ps1 -ScriptJson <路径>`（或 `python -I tools\version_diff\icf_check.py <script.json> docs\02-systems\HOOK_TABLE.md`），会重新统计 137 个静态补丁 (+ 2 个动态 = 139 个) 的地址共享数。出现 `[ICF 증가]` 的目标说明更新后与其他函数折叠了，打补丁会以错误的 `this` 执行（运行时 `IcfScanner` 也会自动捕获并跳过相同情况，但它不统计泛型实例代码，因此保留此脚本辅助）。截至 2026-12-05 构建 `26945073` (v2.6.0) 139 个结果：增加 0、未找到 0、RVA 改变 0。
   - **Lambda 翻译：** 构建变更时会出现 `[LambdaTranslator] 게임 빌드 변경 감지 -> … 재번역` 与 `번역 완료: 새로 번역 10개`（2026-11-14 之前为 9 个）。若出现 `'…' 기계어 대조 실패`、`필드 '…'를 읽는 후보가 n개`、`유일한 후보 …의 본문에서 소유자는 읽지만` 警告，请用 `dis.py` 打开对应 Lambda（多为封面回调）查看它读取哪个字段，并用 `config.txt` 的 `DebugLog=1` 确认 `how=` 值。若修改了机器码比对代码，可用 `dotnet run --project tools\lambdascan -- "<游戏>\GameAssembly.dll"` 验证（RVA 为构建 `26455233` 基准，新构建中需替换为 `dis.py` 查到的 RVA）。要验证新构建下 `X64Decoder` 能否读取所有指令，可执行 `python -I tools\lambdascan\capstone_lengths.py <GameAssembly.dll> <新 script.json> caplens.txt` 后把 `caplens.txt` 作为第二个参数传给 lambdascan（必须满足 `길이 다름 0, 미지원에서 멈춤 0`）。
4. **将 1 首自制曲目完整游玩至结算界面**，并查看 `Latest.log` 中的 `[UpdateGuard] 게임 내부 예외` 警告（原本仅记录在 `Player.log` 的 Unity 异常）。不能只看启动和选曲。若无游戏内部异常到达结算界面，模组会打印 `[UpdateGuard] … 이 PC에서 실기 확인된 지문으로 기록했습니다` 并在 `BuildState.txt` 中写入 `verifiedPlay=`（下次启动起这台电脑上的“未验证”警告消失，游戏文件变化后自动作废）。若有异常则会改打 `플레이 중 게임 내부 예외 N건` 警告。
5. 确认无误后，在 `mod/Managers/UpdateGuard.cs` 的 `VerifiedBuilds` 中添加 Build ID、在 `VerifiedGameAssemblies` 中添加该构建的 `GameAssembly.dll` 大小（字节）与 PE `TimeDateStamp`（自动记录仅保存在本机，为其他环境也写入源码），再用 `check_update.ps1 -UpdateBaseline` 更新基准。记录大小与 PE 时间戳可在修改 `.acf` 阻止更新或无清单安装（以及区分相同大小的构建）时准确识别构建。

查看函数体可使用 `python -I tools\version_diff\dis.py <GameAssembly.dll> il2cpp_dump\script.json <部分名称 或 0xRVA>`（会显示 call 目标名称）。反之查看谁调用了某个类可使用 `python -I tools\version_diff\xrefs.py <GameAssembly.dll> il2cpp_dump\script.json <完整类名>`（直接 call/jmp + TypeInfo/MethodInfo 引用；虚函数·接口调用以及场景中的 MonoBehaviour 消息不可见）。
