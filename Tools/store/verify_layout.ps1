# 곤돌라 네 줄 개편(12-14, Docs/PLAN_STORE_REBRAND.md 9절) 뒤 Unity 에서 할 일을 한 번에 한다.
#   1) 브랜치 받기  2) 장면 다시 짓기(RenderSetup.Run)  3) 발자국 재질 되돌리기  4) 순찰 검사(PatrolCheck.Run)
#   5) 결과(스냅샷·순찰 사진·로그 요약)를 Logs/layout_1214 폴더와 zip 하나로 모은다.
# 쓰는 법 (Unity 에디터를 닫고, 저장소 뿌리에서 PowerShell):
#   powershell -ExecutionPolicy Bypass -File Tools/store/verify_layout.ps1
#   Unity 가 다른 곳에 있으면: ... -Unity "D:\Unity\6000.6.5f1\Editor\Unity.exe"
#   브랜치를 이미 받았으면: ... -SkipPull
param(
    [string]$Unity = "",
    [string]$Branch = "claude/ecstatic-maxwell-vg9ob3",
    [switch]$SkipPull
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
Set-Location $root

# Unity 찾기: ProjectVersion.txt 의 판 → Unity Hub 기본 자리
if (-not $Unity) {
    $ver = (Select-String -Path "ProjectSettings\ProjectVersion.txt" -Pattern "m_EditorVersion: (\S+)").Matches[0].Groups[1].Value
    foreach ($base in @("$env:ProgramFiles\Unity\Hub\Editor", "C:\Program Files\Unity\Hub\Editor", "D:\Unity\Hub\Editor", "D:\Program Files\Unity\Hub\Editor")) {
        $p = Join-Path $base "$ver\Editor\Unity.exe"
        if (Test-Path $p) { $Unity = $p; break }
    }
    if (-not $Unity) { throw "Unity $ver 를 찾지 못했다. -Unity 로 Unity.exe 경로를 준다." }
}
Write-Host "Unity: $Unity"

if (Get-Process -Name Unity -ErrorAction SilentlyContinue) { throw "Unity 에디터가 열려 있다. 닫고 다시 돌린다." }

function Git-Ok([string]$what) { if ($LASTEXITCODE -ne 0) { throw "git $what 실패. 바뀐 파일이 막으면 'git status' 로 보고 정리한 뒤 -SkipPull 로 다시 돌린다." } }
if (-not $SkipPull) {
    git fetch origin $Branch; Git-Ok "fetch"
    git checkout $Branch; Git-Ok "checkout"
    git pull --ff-only origin $Branch; Git-Ok "pull"
}
if (-not (Select-String -Path "Assets\Scripts\World\StoreLayout.cs" -Pattern "Shelf_C3" -Quiet)) { throw "StoreLayout.cs 에 Shelf_C3 가 없다: 곤돌라 네 줄 커밋을 받지 못했다." }

$out = Join-Path $root "Logs\layout_1214"
New-Item -ItemType Directory -Force -Path $out | Out-Null

function Run-Unity([string]$method, [bool]$quit, [string]$log) {
    $uargs = @("-batchmode", "-projectPath", "`"$root`"", "-executeMethod", $method, "-logFile", "`"$log`"")
    if ($quit) { $uargs += "-quit" }
    Write-Host "== $method (로그: $log)"
    $p = Start-Process -FilePath $Unity -ArgumentList $uargs -Wait -PassThru -NoNewWindow
    Write-Host "   끝 (exit $($p.ExitCode))"
    return $p.ExitCode
}

# 2) 장면 다시 짓기
$buildLog = Join-Path $out "rebuild.log"
$code = Run-Unity "RenderSetup.Run" $true $buildLog
if ($code -ne 0 -or (Select-String -Path $buildLog -Pattern "error CS\d+" -Quiet)) {
    Select-String -Path $buildLog -Pattern "error CS\d+" | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line -ForegroundColor Red }
    throw "장면 짓기 실패 (컴파일 오류면 위에 나온다). $buildLog 를 보낸다."
}

# 3) 발자국 재질 되돌리기 (PLAN_SCENE)
git checkout -- "Assets/Resources/Footprints/*.mat"; Git-Ok "checkout Footprints"

# 4) 순찰 검사 (-quit 없이: 스스로 플레이 모드에 들어갔다가 끝나면 닫는다)
$patrolLog = Join-Path $out "patrolcheck.log"
Run-Unity "PatrolCheck.Run" $false $patrolLog | Out-Null

# 5) 모으기
Copy-Item -Force "Logs\snapshot*.png" $out -ErrorAction SilentlyContinue
Copy-Item -Force "Logs\patrol_*.png", "Logs\return_*.png" $out -ErrorAction SilentlyContinue
$sum = Join-Path $out "summary.txt"
"== 장면 짓기" | Out-File $sum -Encoding utf8
Select-String -Path $buildLog -Pattern "error|Exception|warning CS" | Select-Object -First 40 | ForEach-Object { $_.Line } | Out-File $sum -Append -Encoding utf8
"== 순찰 검사" | Out-File $sum -Append -Encoding utf8
Select-String -Path $patrolLog -Pattern "PATROLCHECK (summary|FAIL)|NOT REPORTABLE|Exception" | ForEach-Object { $_.Line } | Out-File $sum -Append -Encoding utf8
$zip = Join-Path $root "Logs\layout_1214.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$out\*" -DestinationPath $zip
Get-Content $sum
Write-Host ""
Write-Host "결과: $zip  (이 파일을 Claude 에게 올리면 사진과 로그를 함께 본다)" -ForegroundColor Green
