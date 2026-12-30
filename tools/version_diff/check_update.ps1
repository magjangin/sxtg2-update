<#
게임 업데이트 후 모드 영향 점검 (Windows PowerShell 5.1).

1. 기준 Cpp2IL 출력(repo cpp2il_out)과 MelonLoader가 새로 만든 Cpp2IL 출력을 비교
   → 형식·필드 오프셋·메서드 시그니처·RVA 차이 개수.
2. 차이 중 모드가 훅하는 형식(mod 소스의 typeof(...))에 걸린 줄만 따로 출력.
   2b. 새 빌드에만 있는 서버·Steam 의존 형식·메서드(오프라인 보존 점검 후보, dumpdiff --offline-candidates). 있으면 경고.
3. slices/에 남은 이전 바이너리 함수와 새 GameAssembly.dll 바이트 비교(python+pefile 있을 때).
4. -ScriptJson을 주면 훅 대상의 ICF(주소 공유) 개수를 새 빌드 기준으로 다시 셈(icf_check.py).
5. 빌드된 모드 DLL이 있으면 모든 패치의 인자를 새 인터롭 어셈블리의 훅 대상 시그니처와 대조(tools/sigcheck).

사용:
  powershell -ExecutionPolicy Bypass -File tools\version_diff\check_update.ps1
  ... -ScriptJson <새 빌드 Il2CppDumper 출력\script.json>
  ... -UpdateBaseline   # 검토가 끝난 뒤 새 출력을 기준(cpp2il_out)으로 교체
#>
param(
    [string]$Repo = (Resolve-Path "$PSScriptRoot\..\..").Path,
    [string]$Game = "",
    [string]$ScriptJson = "",
    [switch]$UpdateBaseline,
    [switch]$Force
)
$ErrorActionPreference = "Stop"
if (-not $Game) {
    if ($env:SIXTAR_GAME_DIR) { $Game = $env:SIXTAR_GAME_DIR }
    else {
        $propsUser = Join-Path $Repo "mod\Directory.Build.props.user"
        if (Test-Path $propsUser) {
            try {
                [xml]$pu = Get-Content $propsUser -Raw -Encoding UTF8
                $g = ($pu.Project.PropertyGroup | ForEach-Object { $_.GameDir } | Where-Object { $_ } | Select-Object -First 1)
                if ($g) { $Game = $g.Trim() }
            } catch { }
        }
    }
    if (-not $Game) { $Game = "H:\steam\steamapps\common\Sixtar Gate STARTRAIL" }
}
$Game = $Game.TrimEnd('\', '/')
$baseline = Join-Path $Repo "cpp2il_out"
$current  = Join-Path $Game "MelonLoader\Dependencies\Il2CppAssemblyGenerator\Cpp2IL\cpp2il_out"
$tool     = Join-Path $PSScriptRoot "bin\dumpdiff.exe"
$work     = Join-Path $env:TEMP "sgm_version_diff"
New-Item -ItemType Directory -Force $work | Out-Null

# MelonLoader 0.7.5는 인터롭을 만든 뒤 Cpp2IL 출력을 지운다. 없거나 게임보다 오래됐으면 같은 실행 파일·같은 옵션으로 여기서 다시 뽑는다(약 8초).
$cpp2il = Join-Path $Game "MelonLoader\Dependencies\Il2CppAssemblyGenerator\Cpp2IL\Cpp2IL.exe"
$gameAsm = Join-Path $Game "GameAssembly.dll"
$currentDll = Join-Path $current "Assembly-CSharp.dll"
$stale = -not (Test-Path $currentDll) -or ((Test-Path $gameAsm) -and (Get-Item $currentDll).LastWriteTimeUtc -lt (Get-Item $gameAsm).LastWriteTimeUtc)
if ($stale -and (Test-Path $cpp2il)) {
    $current = Join-Path $work "cpp2il_out"
    Remove-Item $current -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "Cpp2IL 출력을 새로 만드는 중: $current"
    $exeName = (Get-ChildItem $Game -Directory -Filter "*_Data" | Select-Object -First 1).Name -replace '_Data$', ''
    & $cpp2il --game-path $Game --exe-name $exeName --output-as dummydll --use-processor attributeanalyzer attributeinjector --output-to $current | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Cpp2IL 실패 (종료 코드 $LASTEXITCODE)" }
}
foreach ($p in @($baseline, $current)) { if (-not (Test-Path $p)) { throw "폴더 없음: $p (게임을 한 번 실행해 MelonLoader가 Cpp2IL 출력을 만들게 하세요)" } }

$acf = Join-Path (Split-Path (Split-Path $Game)) "appmanifest_1802720.acf"
if (Test-Path $acf) {
    $m = Select-String -Path $acf -Pattern '"buildid"\s+"(\d+)"' | Select-Object -First 1
    if ($m) { Write-Host "현재 Steam 빌드: $($m.Matches[0].Groups[1].Value)" }
    # 모드의 SteamManifest.PendingBuild와 같은 판정: TargetBuildID가 buildid와 다르면 아직 적용 전인 업데이트가 있음
    $t = Select-String -Path $acf -Pattern '"TargetBuildID"\s+"(\d+)"' | Select-Object -First 1
    $pending = $false
    if ($m -and $t) {
        $target = $t.Matches[0].Groups[1].Value
        if ($target -ne '0' -and $target -ne $m.Matches[0].Groups[1].Value) {
            $pending = $true
            Write-Warning "Steam이 빌드 $target 업데이트를 기다리는 중입니다: 이 점검은 아직 적용 전 파일 기준입니다."
        }
    }
    # StateFlags도 모드(Managers/SteamManifest.cs)와 같은 비트로 본다(v2.11.58): 업데이트 필요 2, 진행·일시 중지·내려받기·적용 중,
    # 파일 누락·손상 32·128(다음 실행·검증 때 최신 빌드로 바뀔 수 있음).
    $sf = Select-String -Path $acf -Pattern '"StateFlags"\s+"(\d+)"' | Select-Object -First 1
    if ($sf) {
        $flags = [long]$sf.Matches[0].Groups[1].Value
        $inProgress = 256 -bor 512 -bor 1024 -bor 1048576 -bor 2097152 -bor 4194304
        if (-not $pending -and (($flags -band 2) -ne 0 -or ($flags -band $inProgress) -ne 0)) {
            Write-Warning "Steam StateFlags=$flags : 업데이트가 필요하거나 진행 중입니다. 이 점검은 아직 적용 전 파일 기준일 수 있습니다."
        }
        if (($flags -band (32 -bor 128)) -ne 0) {
            Write-Warning "Steam StateFlags=$flags : 게임 파일이 누락·손상으로 표시돼 다음 실행·검증 때 최신 빌드로 바뀔 수 있습니다. 게임 폴더를 먼저 백업하세요."
        }
    }
}
Write-Host "GameAssembly.dll: $((Get-Item (Join-Path $Game 'GameAssembly.dll')).LastWriteTime)"
$metaFile = Get-ChildItem -Path $Game -Directory -Filter "*_Data" -ErrorAction SilentlyContinue |
    ForEach-Object { Join-Path $_.FullName "il2cpp_data\Metadata\global-metadata.dat" } |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if ($metaFile) { Write-Host "global-metadata.dat: $((Get-Item $metaFile).LastWriteTime)" }

$toolCsproj = Join-Path $PSScriptRoot "dumpdiff.csproj"
# 소스가 여러 파일(Program.cs, OfflineCandidates.cs)이라 폴더의 .cs 전부와 csproj 중 가장 새것을 본다(v2.8.2).
$newestToolSrc = @(Get-ChildItem $PSScriptRoot -Filter *.cs -File) + @(Get-Item $toolCsproj) |
    Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1
$needsBuild = -not (Test-Path $tool) -or ($newestToolSrc.LastWriteTimeUtc -gt (Get-Item $tool).LastWriteTimeUtc)
if ($needsBuild) {
    Write-Host "dumpdiff 빌드 중..."
    $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    if (-not $dotnet) { $dotnet = "C:\Program Files\dotnet\dotnet.EXE" }
    & $dotnet build $toolCsproj -o (Join-Path $PSScriptRoot "bin") -v q | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "dumpdiff 빌드 실패" }
}

$oldFile = Join-Path $work "old.txt"
$newFile = Join-Path $work "new.txt"
Remove-Item $oldFile, $newFile -Force -ErrorAction SilentlyContinue
& $tool $baseline $oldFile | Out-Null
if ($LASTEXITCODE -ne 0) { throw "dumpdiff baseline 실패 (종료 코드 $LASTEXITCODE)" }
& $tool $current $newFile | Out-Null
if ($LASTEXITCODE -ne 0) { throw "dumpdiff current 실패 (종료 코드 $LASTEXITCODE)" }
$old = [IO.File]::ReadAllLines($oldFile)
$new = [IO.File]::ReadAllLines($newFile)
$diff = [System.Collections.Generic.List[string]]::new()
$oi = 0; $ni = 0
while ($oi -lt $old.Length -and $ni -lt $new.Length) {
    $c = [string]::CompareOrdinal($old[$oi], $new[$ni])
    if ($c -eq 0) { $oi++; $ni++ }
    elseif ($c -lt 0) { $diff.Add("<= $($old[$oi])"); $oi++ }
    else { $diff.Add("=> $($new[$ni])"); $ni++ }
}
while ($oi -lt $old.Length) { $diff.Add("<= $($old[$oi])"); $oi++ }
while ($ni -lt $new.Length) { $diff.Add("=> $($new[$ni])"); $ni++ }
Write-Host ""
Write-Host "[1] 메타데이터 비교: 차이 $($diff.Count)줄 (<= 이전에만, => 새 빌드에만)"

# 모드가 훅하는 형식 이름 수집 (typeof(X) / typeof(A.B.X) → 마지막 이름, 공용 기본형·모드 내부명 제외)
$ignoreLeaves = [System.Collections.Generic.HashSet[string]]::new([string[]]@(
    'Core', 'PlayAssist', 'NoteEffects', 'CustomNoteSkin', 'CustomJackets', 'CustomBga',
    'Action', 'Func', 'Type', 'Object', 'String', 'Boolean', 'Byte', 'Int32', 'Int64',
    'Single', 'Double', 'IntPtr', 'Exception', 'Delegate', 'Il2CppObjectBase'
), [System.StringComparer]::Ordinal)
$hooked = New-Object System.Collections.Generic.HashSet[string]
$modCsFiles = Get-ChildItem (Join-Path $Repo "mod") -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' }
$newestSrcUtc = [datetime]::MinValue
foreach ($csf in $modCsFiles) {
    if ($csf.LastWriteTimeUtc -gt $newestSrcUtc) { $newestSrcUtc = $csf.LastWriteTimeUtc }
    foreach ($mm in [regex]::Matches((Get-Content $csf.FullName -Raw), 'typeof\(([\w\.]+)\)')) {
        $leafName = ($mm.Groups[1].Value -split '\.')[-1]
        if (-not $ignoreLeaves.Contains($leafName)) { [void]$hooked.Add($leafName) }
    }
}
$hits = [System.Collections.Generic.List[string]]::new()
foreach ($dline in $diff) {
    $line = $dline.Substring(3)
    $t = (($line -split '\s+', 3)[1] -split '::')[0]
    $leaf = (($t -split '\|')[-1] -split '[\./]')
    foreach ($part in $leaf) {
        if ($hooked.Contains($part)) { $hits.Add($dline); break }
    }
}
Write-Host "[2] 그중 모드가 훅하는 형식($($hooked.Count)종)에 걸린 줄: $($hits.Count)"
$hits | Select-Object -First 80 | ForEach-Object { Write-Host "    $_" }
if ($diff.Count -gt 0) {
    [IO.File]::WriteAllLines((Join-Path $work "diff.txt"), $diff, (New-Object Text.UTF8Encoding($false)))
    Write-Host "    전체 차이: $(Join-Path $work 'diff.txt')"
}

$stepWarn = @()
# [2b] 오프라인 보존: 모드가 아직 훅하지 않는 새 서버·Steam 의존 형식·메서드(v2.8.2). [2]는 이미 훅한 형식의 차이만 보므로,
# 업데이트가 BACKND 호출을 새 서비스·새 메서드로 옮기면 서버 종료 뒤 콜백 대기 멈춤을 여기서만 미리 알 수 있다.
Write-Host ""
Write-Host "[2b] 오프라인 보존 점검 후보 (새로 생긴 서버·Steam 의존 멤버, RVA 이동·람다 제외):"
& $tool --offline-candidates $oldFile $newFile
if ($LASTEXITCODE -eq 1) {
    $stepWarn += "새 서버·Steam 의존 멤버 있음([2b])"
    Write-Host "    위 멤버가 BACKND·Steam을 부르는지 확인하고, 부르면 Features/OfflineBypass.cs에 콜백 즉시 호출 훅을 추가하세요(docs/02-systems/OFFLINE_AND_UNLOCK.md)."
} elseif ($LASTEXITCODE -ne 0) {
    $stepWarn += "오프라인 후보 검사 실패($LASTEXITCODE)"
}

$py = Get-Command python -ErrorAction SilentlyContinue
$slices = Join-Path $Repo "slices"
if ($py -and (Test-Path $slices)) {
    Write-Host ""
    Write-Host "[3] slices/ 함수 바이트 비교:"
    $prevEap = $ErrorActionPreference; $ErrorActionPreference = "Continue"
    try { & python -I -B (Join-Path $PSScriptRoot "slicecmp.py") $slices (Join-Path $Game "GameAssembly.dll") }
    finally { $ErrorActionPreference = $prevEap }
    if ($LASTEXITCODE -ne 0) { $stepWarn += "slices 비교 실패($LASTEXITCODE)" }
}

if ($py -and $ScriptJson) {
    Write-Host ""
    Write-Host "[4] 훅 대상 ICF 개수 (새 script.json 기준):"
    $prevEap = $ErrorActionPreference; $ErrorActionPreference = "Continue"
    try { & python -I -B (Join-Path $PSScriptRoot "icf_check.py") $ScriptJson (Join-Path $Repo "docs\02-systems\HOOK_TABLE.md") }
    finally { $ErrorActionPreference = $prevEap }
    if ($LASTEXITCODE -ne 0) {
        $stepWarn += "ICF 증가 대상 있음"
        Write-Host "    ICF가 늘어난 대상이 있습니다. 그 패치는 다른 함수까지 건드리니 대상을 바꾸세요."
    }
} else {
    Write-Host ""
    Write-Host "[4] ICF 개수 점검 생략: 새 빌드로 Il2CppDumper를 돌린 뒤 -ScriptJson <script.json>을 주세요."
}

$modDll = Join-Path $Repo "mod\bin\Release\net6.0\SixtarGateMod.dll"
Write-Host ""
if (Test-Path $modDll) {
    if ($newestSrcUtc -gt (Get-Item $modDll).LastWriteTimeUtc) {
        Write-Warning "모드 소스가 Release DLL보다 최신입니다 — 최신 코드로 검사하려면 먼저 dotnet build mod/SixtarGateMod.csproj -c Release 하세요."
    }
    Write-Host "[5] 패치 인자 ↔ 새 인터롭 시그니처 대조 (tools/sigcheck):"
    $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    if (-not $dotnet) { $dotnet = "C:\Program Files\dotnet\dotnet.EXE" }
    $sigProj = Join-Path $Repo "tools\sigcheck\sigcheck.csproj"
    $prevEap = $ErrorActionPreference; $ErrorActionPreference = "Continue"
    try {
        $sigBuildOut = & $dotnet build $sigProj -c Release "-p:GameDir=$Game" -nologo 2>&1
        if ($LASTEXITCODE -ne 0) {
            $sigBuildOut | ForEach-Object { Write-Host $_ }
            $stepWarn += "sigcheck 빌드 실패($LASTEXITCODE)"
            Write-Host "    sigcheck 빌드 실패(종료 코드 $LASTEXITCODE)."
        } else {
            & $dotnet run --project $sigProj -c Release --no-build "-p:GameDir=$Game" -- $modDll $Game
            if ($LASTEXITCODE -eq 1) {
                $stepWarn += "시그니처 불일치(sigcheck 종료 1)"
                Write-Host "    시그니처가 바뀐 훅이 있습니다. 그 패치는 부팅 시 [Harmony/Signature]로 건너뛰어집니다. 패치 인자를 새 시그니처에 맞추세요."
            } elseif ($LASTEXITCODE -ne 0) {
                $stepWarn += "sigcheck 실행 실패($LASTEXITCODE)"
                Write-Host "    sigcheck 실행 실패(종료 코드 $LASTEXITCODE)."
            }
        }
    }
    finally { $ErrorActionPreference = $prevEap }
} else {
    Write-Host "[5] 시그니처 대조 생략: 먼저 dotnet build mod/SixtarGateMod.csproj -c Release"
    if ($UpdateBaseline) { Write-Warning "Release DLL이 없어 sigcheck를 건너뛰었습니다 — 기준 교체 전 빌드를 확인하세요." }
}

Write-Host ""
if ($stepWarn.Count -gt 0) { Write-Host "결론: 점검 경고/실패 있음 ($($stepWarn -join '; ')). 상세 출력을 확인하세요." }
elseif ($diff.Count -eq 0) { Write-Host "결론: 메타데이터 동일. 그래도 커스텀 곡 1곡을 결과 화면까지 플레이하고 Latest.log의 [UpdateGuard] 경고를 확인하세요." }
else { Write-Host "결론: 메타데이터가 바뀜. [2]의 줄과 docs/02-systems/HOOK_TABLE.md를 대조하세요." }

if ($UpdateBaseline) {
    if ($stepWarn.Count -gt 0 -and -not $Force) {
        Write-Warning "점검 경고/실패가 있어 -UpdateBaseline을 건너뜁니다. 강제 교체하려면 -Force를 함께 주세요."
    } else {
        $staging = "$baseline.staging"
        $oldBak = "$baseline.old"
        Remove-Item $staging, $oldBak -Recurse -Force -ErrorAction SilentlyContinue
        Copy-Item $current $staging -Recurse -Force
        try {
            if (Test-Path $baseline) { Move-Item $baseline $oldBak -Force }
            Move-Item $staging $baseline -Force
            Remove-Item $oldBak -Recurse -Force -ErrorAction SilentlyContinue
            Write-Host "기준 cpp2il_out을 새 출력으로 교체했습니다."
        } catch {
            if ((Test-Path $oldBak) -and -not (Test-Path $baseline)) {
                Move-Item $oldBak $baseline -Force -ErrorAction SilentlyContinue
            }
            throw
        }
    }
}
if ($stepWarn.Count -gt 0) { exit 1 }
