<#
.SYNOPSIS
  SixtarGateMod 릴리즈: 버전 확인 → Release 빌드 → 단위 테스트 → 패치 시그니처 대조 → DLL 준비 → (선택) 태그·GitHub 릴리즈.

.DESCRIPTION
  버전은 mod\SixtarGateMod.csproj 의 <Version> 하나만 기준으로 삼고, 태그는 v<버전> 입니다.
  mod\Core.cs 의 MelonInfo 버전과 CHANGELOG.md 의 "## [<버전>]" 항목이 같은 버전인지도 확인합니다.

  기본 실행은 아무것도 게시하지 않습니다: 검증 후 dist\SixtarGateMod.dll 과 릴리즈 노트 초안만 만듭니다.
  -Publish 를 주면 main 이 origin/main 과 같고 작업 트리가 깨끗한지 확인한 뒤
  주석 태그를 만들어 origin 에 푸시하고(local 원격이 있으면 main 과 태그를 함께 동기화)
  gh 로 GitHub 릴리즈를 만들어 SixtarGateMod.dll 을 올립니다.

  모드 빌드에는 게임의 MelonLoader\net6 와 Il2CppAssemblies 가 필요해서 GitHub Actions 에서는 빌드할 수 없습니다.
  그래서 게임이 설치된 PC 에서 실행하는 로컬 스크립트입니다.

  GitHub 릴리즈에는 SixtarGateMod.dll 하나만 직접 올립니다(zip으로 묶지 않음). 게임 파일·덤프·디컴파일 코드는 넣지 않습니다.

.PARAMETER Publish
  태그 생성·푸시와 GitHub 릴리즈 생성까지 합니다. 없으면 검증과 dist\SixtarGateMod.dll 준비까지만.

.PARAMETER GameDir
  게임 폴더. 없으면 csproj 와 같은 순서(환경변수 SIXTAR_GAME_DIR → Directory.Build.props.user → 기본 H:\ 경로)를 따릅니다.

.PARAMETER Deploy
  검증한 dist\SixtarGateMod.dll 을 게임 폴더의 Mods\ 에 넣습니다(v2.11.55). 게임이 실행 중이거나 Mods\ 가 없으면 넣지 않고 알리기만 합니다.
  넣기 전 기존 DLL 은 dist\Mods-backup\ 에 버전 이름으로 백업합니다. -Deploy 가 없어도 Mods\ 의 DLL 버전이 이번 버전과 다르면 경고합니다
  (릴리즈 빌드는 -p:SkipDeploy=true 라 게임 폴더를 건드리지 않아, 2026-12-12 에는 Mods\ 에 v2.11.1 이 남아 있었음).

.PARAMETER SkipSigcheck
  tools\sigcheck 를 건너뜁니다. -Publish 와 함께 쓰면 릴리즈 노트에 "시그니처 대조 생략"이 적힙니다.

.EXAMPLE
  .\tools\release.ps1              # 검증 + dist\SixtarGateMod.dll
  .\tools\release.ps1 -Publish     # 위 + 태그 v2.5.0 푸시 + GitHub 릴리즈
#>
[CmdletBinding()]
param(
    [switch]$Publish,
    [string]$GameDir,
    [switch]$Deploy,
    [switch]$SkipSigcheck
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

function Step($msg) { Write-Host "`n== $msg" -ForegroundColor Cyan }
function Invoke-Native {
    param([string]$What, [string]$Exe, [string[]]$Arguments)
    # 성공 판정은 종료 코드로만 한다. git push 는 정상 진행 메시지("To https://...")를 stderr 로 내는데, 스크립트 출력을
    # 2>&1 로 받거나 파이프로 넘기면 Windows PowerShell 5.1 이 그 줄을 ErrorRecord 로 바꾸고 'Stop' 아래에서 예외로 만든다
    # (2026-11-23 v2.3.3 게시 때 태그는 올라갔는데 "푸시 실패"로 판단해 로컬 태그를 지웠음).
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        & $Exe @Arguments
        if ($LASTEXITCODE -ne 0) { throw "$What 실패 (종료 코드 $LASTEXITCODE)" }
    } finally {
        $ErrorActionPreference = $prev
    }
}
function Write-Utf8NoBom($path, $text) {
    # Windows PowerShell 5.1 의 Set-Content -Encoding utf8 은 BOM 을 붙여 gh 릴리즈 노트 첫 글자가 깨질 수 있음
    [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding($false)))
}

# ---------------------------------------------------------------- 1. 버전
Step '버전 확인'
$csprojPath = Join-Path $root 'mod\SixtarGateMod.csproj'
[xml]$csproj = Get-Content $csprojPath -Raw -Encoding UTF8
$version = ($csproj.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
if (-not $version) { throw "csproj 에 <Version> 이 없습니다: $csprojPath" }
$version = $version.Trim()
if ($version -notmatch '^(?<maj>\d+)\.(?<min>\d+)\.(?<pat>\d+)$') { throw "버전 형식이 x.y.z 가 아닙니다: $version" }
if ([int]$Matches['pat'] -ge 50) {
    Write-Warning "패치 번호($($Matches['pat']))가 50 이상입니다. 다음 버전은 마이너를 올려 $($Matches['maj']).$([int]$Matches['min'] + 1).0 으로 올리세요."
}
$tag = "v$version"

$core = Get-Content (Join-Path $root 'mod\Core.cs') -Raw -Encoding UTF8
if ($core -notmatch 'MelonInfo\(\s*typeof\(\s*SixtarGateMod\.Core\s*\)\s*,\s*"[^"]*"\s*,\s*"(?<v>[^"]+)"') {
    throw 'mod\Core.cs 에서 MelonInfo 버전을 찾지 못했습니다.'
}
if ($Matches['v'] -ne $version) { throw "버전 불일치: csproj $version / Core.cs MelonInfo $($Matches['v'])" }

$changelog = Get-Content (Join-Path $root 'CHANGELOG.md') -Raw -Encoding UTF8
$entryPattern = "(?ms)^## \[$([regex]::Escape($version))\][^\r\n]*\r?\n(?<body>.*?)(?=^## \[|\z)"
$changelogBody = if ($changelog -match $entryPattern) { $Matches['body'].Trim() } else { $null }

$overviewPath = Join-Path $root 'docs\00-overview\PROJECT_OVERVIEW.md'
$overview = Get-Content $overviewPath -Raw -Encoding UTF8
if ($overview -notmatch '\|\s*모드 버전\s*\|\s*(?<ov>\d+\.\d+\.\d+)\b') {
    throw 'docs\00-overview\PROJECT_OVERVIEW.md 에서 모드 버전을 찾지 못했습니다.'
}
if ($Matches['ov'] -ne $version) { throw "버전 불일치: csproj $version / PROJECT_OVERVIEW.md $($Matches['ov'])" }

if (-not $changelogBody) {
    if ($Publish) { throw "CHANGELOG.md 에 '## [$version]' 항목이 없습니다." }
    Write-Warning "CHANGELOG.md 에 '## [$version]' 항목이 없습니다 (-Publish 때는 중단됩니다)."
    Write-Host "버전 $version (태그 $tag), csproj·Core.cs·PROJECT_OVERVIEW.md 일치 (CHANGELOG 항목 없음)"
} else {
    Write-Host "버전 $version (태그 $tag), csproj·Core.cs·PROJECT_OVERVIEW.md·CHANGELOG 일치"
}

# ---------------------------------------------------------------- 2. git 상태 (게시할 때만 강제)
Step 'git 상태 확인'
if ($Publish) {
    Invoke-Native 'git fetch' git @('fetch', 'origin', '--tags', '--quiet')
} else {
    try { Invoke-Native 'git fetch' git @('fetch', 'origin', '--tags', '--quiet') }
    catch { Write-Warning "원격 fetch 건너뜀 (오프라인?): $_" }
}
$dirty = git status --porcelain
$branch = (git rev-parse --abbrev-ref HEAD).Trim()
$head = (git rev-parse HEAD).Trim()
if ($Publish) {
    $originMain = (git rev-parse origin/main).Trim()
    $remoteTag = git ls-remote --tags origin "refs/tags/$tag"
} else {
    $prevEap = $ErrorActionPreference; $ErrorActionPreference = 'Continue'
    try {
        $originMainOut = (& git rev-parse --verify --quiet origin/main 2>$null | Out-String).Trim()
        $originMain = if ($LASTEXITCODE -eq 0) { $originMainOut } else { $null }
        $remoteTag = git ls-remote --tags origin "refs/tags/$tag" 2>$null
        if ($LASTEXITCODE -ne 0) { $remoteTag = $null }
    } catch {
        $originMain = $null
        $remoteTag = $null
    } finally {
        $ErrorActionPreference = $prevEap
    }
}
$localTag = git tag --list $tag

$problems = @()
if ($dirty) { $problems += '작업 트리에 커밋하지 않은 변경이 있습니다.' }
if ($branch -ne 'main') { $problems += "현재 브랜치가 main 이 아닙니다($branch)." }
if (-not $originMain) { $problems += 'origin/main을 확인하지 못했습니다(원격 없음 또는 미fetch).' }
elseif ($head -ne $originMain) { $problems += 'HEAD 가 origin/main 과 다릅니다(푸시·머지 또는 pull 필요).' }
if ($localTag -or $remoteTag) { $problems += "태그 $tag 가 이미 있습니다. csproj·Core.cs·PROJECT_OVERVIEW.md·CHANGELOG 의 버전을 올리세요." }
if ($problems) {
    if ($Publish) { throw ("게시할 수 없습니다:`n - " + ($problems -join "`n - ")) }
    $problems | ForEach-Object { Write-Warning $_ }
} else { Write-Host "main = origin/main ($($head.Substring(0, 7))), 태그 $tag 없음" }

if ($Publish) {
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'gh(GitHub CLI)가 없습니다. https://cli.github.com 설치 후 gh auth login.' }
    Invoke-Native 'gh auth status' gh @('auth', 'status')
}

# ---------------------------------------------------------------- 3. 빌드·테스트·시그니처 대조
$gameArgs = @()
if ($GameDir) {
    $GameDir = $GameDir.TrimEnd('\', '/')
    if ($GameDir) { $gameArgs = @("-p:GameDir=$GameDir") }
}

Step 'Release 빌드 (게임 Mods 폴더로 복사하지 않음)'
Invoke-Native '빌드' dotnet (@('build', 'mod\SixtarGateMod.csproj', '-c', 'Release', '-p:SkipDeploy=true', '-nologo') + $gameArgs)
$dll = Join-Path $root 'mod\bin\Release\net6.0\SixtarGateMod.dll'
if (-not (Test-Path $dll)) { throw "DLL 없음: $dll" }
$fileVer = (Get-Item $dll).VersionInfo.ProductVersion
if ([string]::IsNullOrWhiteSpace($fileVer) -or $fileVer -notmatch "^$([regex]::Escape($version))(\.0)?(\+|$)") { throw "빌드된 DLL 버전($fileVer)이 $version 과 다릅니다." }

Step '단위 테스트'
# 출력을 받아 통과 건수를 릴리즈 노트에 적는다(v2.6.9). 성공 판정은 종료 코드로만.
$trxDir = Join-Path ([System.IO.Path]::GetTempPath()) "sxtg-release-trx-$PID"
if (Test-Path $trxDir) { Remove-Item -Recurse -Force $trxDir }
$testLine = '단위 테스트 통과'
try {
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        # TRX(결과 파일)도 남겨 건수를 로캘과 무관하게 읽고 문서 건수와 대조한다(v2.7.9).
        $testOut = & dotnet test 'tests\SixtarGateMod.Tests\SixtarGateMod.Tests.csproj' -c Release -nologo --logger 'trx;LogFileName=unit.trx' --results-directory $trxDir 2>&1 | ForEach-Object { "$_" }
        $testExit = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $prevEap
    }
    $testOut | ForEach-Object { Write-Host $_ }
    if ($testExit -ne 0) { throw "단위 테스트 실패 (종료 코드 $testExit)" }
    $trx = Join-Path $trxDir 'unit.trx'
    if (Test-Path $trx) {
        $passed = ([xml](Get-Content -Raw -Encoding UTF8 $trx)).TestRun.ResultSummary.Counters.passed
        if ($passed) { $testLine = "단위 테스트 ${passed}건 통과" }
        # 문서 수치·버전 표기 + 실제 실행 건수 대조. 파이썬이 없으면 건너뛴다(CI가 같은 검사를 함).
        $py = Get-Command python -ErrorAction SilentlyContinue
        if ($py) {
            Invoke-Native 'docs_sync 대조' $py.Source @('-I', 'tools\docs_sync.py', '--check', '--trx', $trx)
        } else {
            Write-Warning 'python이 없어 문서 수치 대조(tools\docs_sync.py --check --trx)를 건너뜁니다.'
        }
    } else {
        # TRX를 못 만들었으면 예전처럼 콘솔 출력에서 읽는다.
        $testSummary = $testOut | Where-Object { $_ -match '(?:통과|Passed):\s+(\d+)' } | Select-Object -Last 1
        if ($testSummary -and $testSummary -match '(?:통과|Passed):\s+(?<n>\d+)') { $testLine = "단위 테스트 $($Matches['n'])건 통과" }
    }
} finally {
    if (Test-Path $trxDir) { Remove-Item -Recurse -Force $trxDir }
}

Step '본체 컴파일 검사 (tools\bodycheck)'
Invoke-Native 'bodycheck' dotnet @('run', '--project', 'tools\bodycheck', '-c', 'Release')

$sigcheckLine = '생략(-SkipSigcheck)'
if (-not $SkipSigcheck) {
    Step '패치 시그니처 대조 (tools\sigcheck)'
    Invoke-Native 'sigcheck 빌드' dotnet (@('build', 'tools\sigcheck\sigcheck.csproj', '-c', 'Release', '-nologo') + $gameArgs)
    $sigArgs = @('run', '--project', 'tools\sigcheck', '-c', 'Release', '--no-build') + $gameArgs + @('--', $dll)
    if ($GameDir) { $sigArgs += $GameDir }
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $sigOut = & dotnet @sigArgs 2>&1 | ForEach-Object { "$_" }
        $sigExit = $LASTEXITCODE
    } finally {
        $ErrorActionPreference = $prevEap
    }
    $sigOut | ForEach-Object { Write-Host $_ }
    if ($sigExit -eq 1) { throw '시그니처 대조: 부팅 때 건너뛰어질 패치가 있습니다(종료 코드 1).' }
    if ($sigExit -ne 0) { throw "시그니처 대조를 실행하지 못했습니다(종료 코드 $sigExit). 게임 폴더·인터롭을 확인하거나 -SkipSigcheck." }
    $summary = $sigOut | Where-Object { $_ -like '패치 시그니처 대조:*' } | Select-Object -Last 1
    $sigcheckLine = if ($summary) { $summary.Trim() } else { '통과' }
}

# ---------------------------------------------------------------- 4. DLL 준비
Step 'DLL 준비'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$distDll = Join-Path $dist 'SixtarGateMod.dll'
Copy-Item -Path $dll -Destination $distDll -Force
$dllHash = (Get-FileHash $distDll -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Host "생성: $distDll"
Write-Host "SHA256 dll $dllHash"

# 게임 기준 빌드는 AGENTS.md 1절에서 읽는다 (고정 빌드를 바꾸면 그 문서를 먼저 갱신)
$agents = Get-Content (Join-Path $root 'AGENTS.md') -Raw -Encoding UTF8
$gameBuild = if ($agents -match 'Steam Build ID:\*\*\s*`(?<b>\d+)`(?:[^\r\n]*?게임 내 표기 `(?<v>[^`]+)`)?') {
    if ($Matches['v']) { "``$($Matches['b'])`` ($($Matches['v']))" } else { "``$($Matches['b'])``" }
} else { '(AGENTS.md 확인)' }

$bt = [char]96
$notes = @"
$(if ($changelogBody) { $changelogBody } else { "$tag" })

## 설치
${bt}SixtarGateMod.dll${bt}을 ${bt}{게임 폴더}\Mods\${bt}에 넣습니다 (MelonLoader 0.7.5 필요). 게임 빌드 $gameBuild 기준이며, 게임 실행 중에는 DLL이 잠겨 있으니 종료 후 복사하세요.

## 릴리즈 스크립트 검증
- Release 빌드 성공, $testLine
- 본체 컴파일 검사(${bt}tools/bodycheck${bt}) 통과
- $sigcheckLine
- SHA256 (${bt}SixtarGateMod.dll${bt}): ${bt}$dllHash${bt}

자세한 내용은 [CHANGELOG.md](https://github.com/magjangin/sxtg2-update/blob/main/CHANGELOG.md).
"@
$notesFile = Join-Path $dist "notes-$tag.md"
Write-Utf8NoBom $notesFile $notes
Write-Host "릴리즈 노트 초안: $notesFile"
# 지난 버전의 노트 초안은 지운다(v2.10.9): 게시된 노트는 GitHub 릴리즈에 있고, dist\에 버전마다 쌓이기만 했다.
Get-ChildItem -Path $dist -Filter 'notes-v*.md' -File |
    Where-Object { $_.FullName -ne $notesFile } |
    ForEach-Object {
        try { Remove-Item -LiteralPath $_.FullName -Force; Write-Host "  지난 노트 초안 정리: $($_.Name)" }
        catch { Write-Warning "  지난 노트 초안 정리 실패(계속 진행): $($_.Name) — $_" }
    }

# ---------------------------------------------------------------- 4b. 게임 Mods 폴더 (v2.11.55)
Step '게임 Mods 폴더 DLL 확인'
function Resolve-GameDir {
    # csproj 와 같은 순서: -GameDir → 환경변수 SIXTAR_GAME_DIR → mod\Directory.Build.props.user 의 <GameDir> → 기본 경로
    if ($GameDir) { return $GameDir }
    if ($env:SIXTAR_GAME_DIR) { return $env:SIXTAR_GAME_DIR.TrimEnd('\', '/') }
    $userProps = Join-Path $root 'mod\Directory.Build.props.user'
    if (Test-Path $userProps) {
        try {
            [xml]$px = Get-Content $userProps -Raw -Encoding UTF8
            $gd = $px.Project.PropertyGroup | ForEach-Object { $_.GameDir } | Where-Object { $_ } | Select-Object -First 1
            if ($gd) { return $gd.Trim().TrimEnd('\', '/') }
        } catch { Write-Warning "Directory.Build.props.user 를 읽지 못함(기본 경로 사용): $_" }
    }
    return 'H:\steam\steamapps\common\Sixtar Gate STARTRAIL'
}
$modsDir = Join-Path (Resolve-GameDir) 'Mods'
$modsDll = Join-Path $modsDir 'SixtarGateMod.dll'
if (-not (Test-Path $modsDir)) {
    Write-Host "게임 Mods 폴더 없음($modsDir): 확인·배포 생략"
} else {
    $installedVer = if (Test-Path $modsDll) { ((Get-Item $modsDll).VersionInfo.ProductVersion -replace '\+.*$', '') } else { $null }
    $sameFile = (Test-Path $modsDll) -and ((Get-FileHash $modsDll -Algorithm SHA256).Hash.ToLowerInvariant() -eq $dllHash)
    if ($sameFile) {
        Write-Host "Mods\SixtarGateMod.dll 이 이번 빌드와 같습니다($version)."
    } elseif ($Deploy) {
        $running = Get-Process -Name 'Sixtar Gate STARTRAIL' -ErrorAction SilentlyContinue
        if ($running) {
            Write-Warning "게임이 실행 중이라 Mods 에 넣지 않았습니다(DLL 잠김). 게임을 끄고 -Deploy 로 다시 실행하세요."
        } else {
            if ($installedVer) {
                $backupDir = Join-Path $dist 'Mods-backup'
                New-Item -ItemType Directory -Force $backupDir | Out-Null
                $backup = Join-Path $backupDir "SixtarGateMod-$installedVer.dll"
                Copy-Item -LiteralPath $modsDll -Destination $backup -Force
                Write-Host "기존 Mods DLL($installedVer) 백업: $backup"
                # 배포할 때마다 하나씩 쌓이므로 최신 5개만 남긴다(v2.11.61). 게시한 버전은 GitHub 릴리즈에도 있다.
                Get-ChildItem -LiteralPath $backupDir -Filter 'SixtarGateMod-*.dll' -File |
                    Sort-Object LastWriteTimeUtc -Descending | Select-Object -Skip 5 |
                    ForEach-Object {
                        try { Remove-Item -LiteralPath $_.FullName -Force; Write-Host "  오래된 Mods 백업 정리: $($_.Name)" }
                        catch { Write-Warning "  오래된 Mods 백업 정리 실패(계속 진행): $($_.Name) — $_" }
                    }
            }
            Copy-Item -LiteralPath $distDll -Destination $modsDll -Force
            if ((Get-FileHash $modsDll -Algorithm SHA256).Hash.ToLowerInvariant() -ne $dllHash) { throw "Mods 에 넣은 DLL 의 SHA256 이 dist 와 다릅니다: $modsDll" }
            Write-Host "Mods 에 배포: $modsDll ($version, SHA256 일치)"
        }
    } else {
        $what = if ($installedVer) { "v$installedVer" } else { '없음' }
        Write-Warning "게임 Mods\SixtarGateMod.dll 은 $what 입니다(이번 빌드 $version). 게임에 넣으려면 -Deploy 를 붙이세요."
    }
}

if (-not $Publish) {
    Write-Host "`n게시하지 않았습니다. 태그·릴리즈까지 하려면: .\tools\release.ps1 -Publish" -ForegroundColor Yellow
    return
}

# ---------------------------------------------------------------- 5. 태그·릴리즈
Step "태그 $tag 생성·푸시"
Invoke-Native 'git tag' git @('tag', '-a', $tag, '-m', "SixtarGateMod $tag")
try {
    # -q: 정상 진행 메시지("To https://...")를 stderr로 내지 않는다(호출자가 2>&1로 받으면 PowerShell 5.1이 빨간 오류처럼 보임).
    # 실패 메시지는 그대로 나오고 성공 판정은 종료 코드로만 한다(Invoke-Native).
    Invoke-Native 'git push tag' git @('push', '-q', 'origin', "refs/tags/$tag")
} catch {
    git tag -d $tag | Out-Null
    throw "태그 푸시 실패, 로컬 태그를 지웠습니다: $_"
}

$hasLocalRemote = (git remote | Where-Object { $_.Trim() -eq 'local' })
if ($hasLocalRemote) {
    # 태그만 올리면 local 미러의 main 이 태그 커밋보다 뒤처진다(v2.6.4~v2.6.8 는 손으로 git push local main). main 도 함께.
    try { Invoke-Native 'git push local main+tag' git @('push', '-q', 'local', "refs/heads/main:refs/heads/main", "refs/tags/$tag") }
    catch { Write-Warning "local 원격 main·태그 동기화 실패(계속 진행): $_" }
}

Step 'GitHub 릴리즈 생성'
try {
    Invoke-Native 'gh release create' gh @('release', 'create', $tag, $distDll, '--verify-tag', '--title', $tag, '--notes-file', $notesFile)
} catch {
    Write-Warning "태그 $tag 는 푸시됐지만 릴리즈 생성이 실패했습니다. 원인을 고친 뒤 다음으로 다시 만드세요:"
    Write-Warning "  gh release create $tag `"$distDll`" --verify-tag --title $tag --notes-file `"$notesFile`""
    throw
}
Write-Host "`n릴리즈 게시 완료: https://github.com/magjangin/sxtg2-update/releases/tag/$tag" -ForegroundColor Green
