# Google Play store frames on this Windows laptop's GPU (docs/sigilbound/store/LISTING.md, LAUNCH_PLAN C4).
# 1. Builds the store-look Windows player (BuildScript.WindowsStoreLook: SB_STORE, five-tab nav, no Friends) unless
#    -SkipBuild, with the installed Unity 6000.0.58f1.
# 2. Runs the store tour (-sbShotsStore, Client/ShotsMode.Store.cs) twice: phone 1920x1080 at the phone UI scale,
#    tablet 1920x1200 (16:10; the largest this laptop's display shows) at the desktop scale.
# Output: store-shots/<date>/phone and /tablet (PNG + shots.log). Pick frames from there; only approved heroes.
# 3. With -Trailer: the trailer clips instead (-sbShotsTrailer, Client/ShotsMode.Trailer.cs; storyboard in
#    docs/sigilbound/store/TRAILER.md): 1920x1080 JPEG sequences at 30 fps in <out>/trailer/clips/T2..T7, plus
#    animated previews (tools/trailer-preview.py). -Approved limits the summon clip's Legendary to approved heroes.
# Usage (repo root):  powershell -File tools/store-shots.ps1 [-SkipBuild] [-Team "aldric,aurelia,nyssa,solenne"] [-Hero ashmira] [-Trailer -Approved "a,b,c"]
param(
    [switch]$SkipBuild,
    [switch]$Trailer,
    [string]$Approved = "",
    [string]$Team = "",
    [string]$Hero = "",
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.58f1\Editor\Unity.exe",
    [string]$Out = ""
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$unityProj = Join-Path $repo "unity"
$exe = Join-Path $unityProj "Builds\StoreLook\Sigilbound.exe"
if (-not $Out) { $Out = Join-Path $repo ("store-shots\" + (Get-Date -Format "yyyy-MM-dd_HHmm")) }

if (-not $SkipBuild) {
    Write-Host "Preparing hero models (prepare-models)..."
    Push-Location (Join-Path $unityProj "Tools~\models")
    if (-not (Test-Path node_modules)) { npm ci --no-audit --no-fund | Out-Host }
    node prepare-models.mjs | Out-Host
    Pop-Location
    Write-Host "Building the store-look Windows player (this takes a while the first time)..."
    $log = Join-Path $unityProj "Builds\storelook-build.log"
    New-Item -ItemType Directory -Force (Split-Path $log) | Out-Null
    & $Unity -batchmode -quit -projectPath $unityProj -buildTarget StandaloneWindows64 `
        -executeMethod Sigilbound.EditorTools.BuildScript.WindowsStoreLook -logFile $log | Out-Host
    if (-not (Test-Path $exe)) { throw "Build failed: no $exe (see $log)" }
}
if (-not (Test-Path $exe)) { throw "No store-look player at $exe; run without -SkipBuild first" }

function Invoke-Tour([string]$name, [int]$w, [int]$h, [string[]]$extra) {
    $dir = Join-Path $Out $name
    New-Item -ItemType Directory -Force $dir | Out-Null
    $argList = @("-sbShots=$dir", "-screen-width", "$w", "-screen-height", "$h", "-logFile", (Join-Path $dir "player.log")) + $extra
    if ($Team) { $argList += "-sbStoreTeam=$Team" }
    if ($Hero) { $argList += "-sbStoreHero=$Hero" }
    if ($Approved) { $argList += "-sbStoreApproved=$Approved" }
    Write-Host "Store tour '$name' at ${w}x${h} -> $dir"
    $p = Start-Process -FilePath $exe -ArgumentList $argList -PassThru
    if (-not $p.WaitForExit(30 * 60 * 1000)) { $p.Kill(); throw "Store tour '$name' did not finish in 30 minutes (see $dir\shots.log)" }
    $done = Select-String -Path (Join-Path $dir "shots.log") -Pattern "^DONE" -Quiet
    if (-not $done) { throw "Store tour '$name' ended without DONE (see $dir\shots.log)" }
    $pngs = (Get-ChildItem $dir -Filter *.png).Count
    $clips = if (Test-Path (Join-Path $dir "clips")) { (Get-ChildItem (Join-Path $dir "clips") -Directory).Count } else { 0 }
    Write-Host "  $pngs screenshots, $clips clips"
}

if ($Trailer) {
    Invoke-Tour "trailer" 1920 1080 @("-sbShotsTrailer", "-screen-fullscreen", "0", "-popupwindow", "-sbMobileScale")
    py (Join-Path $PSScriptRoot "trailer-preview.py") (Join-Path $Out "trailer\clips") | Out-Host
} else {
    Invoke-Tour "phone" 1920 1080 @("-sbShotsStore", "-screen-fullscreen", "0", "-popupwindow", "-sbMobileScale")
    Invoke-Tour "tablet" 1920 1200 @("-sbShotsStore", "-screen-fullscreen", "1")
}
Write-Host "Done: $Out"
