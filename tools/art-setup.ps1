<#
.SYNOPSIS
  Sigilbound art pipeline setup for this laptop: self-healing, safe to run again any time. Claude never sees your keys.

.DESCRIPTION
  The art pipeline (Gemini concept images -> fal.ai TRELLIS 3D -> Blender rigging) was built for the cloud
  environment, whose network proxy adds the API keys. This laptop needs a local setup (L130). Every step checks
  itself, fixes what it can automatically, checks again and moves on:
    1. Python 3.13: finds an existing install (PATH, py launcher, default folders); otherwise winget, winget's own
       source, a winget source reset, then the official python.org installer (signature checked). PATH is
       refreshed from the registry so a fresh install is used straight away.
    2. Node (prepare-models): winget if missing; Blender app noted (optional).
    3. unity\Tools~\blenderforge\bpyenv with bpy, numpy and Pillow: a broken or half-made venv is deleted and
       rebuilt; pip is upgraded; installs retry with a long timeout, without the cache, and with the next bpy
       versions that match the installed Python.
    4. Gemini and fal.ai keys: typed as hidden input, saved to %USERPROFILE%\.sigilbound\art-keys.env (your
       account only) and the user environment. Never in the repo, never printed, never logged.
    5. Smoke test: import bpy plus a free key check (no credit spent); a rejected key is asked for again when a
       console is available.
  Log (no keys in it): %USERPROFILE%\.sigilbound\art-setup.log

.PARAMETER Check
  Only report. Installs and changes nothing, never prompts.

.PARAMETER Unattended
  Fix everything it can, but never prompt (missing or rejected keys are reported, not asked for).

.PARAMETER ResetKeys
  Ask for both keys again even if they are already saved.

.EXAMPLE
  pwsh -File tools\art-setup.ps1
.EXAMPLE
  pwsh -File tools\art-setup.ps1 -Unattended
#>
param(
  [switch]$Check,
  [switch]$Unattended,
  [switch]$ResetKeys
)
$ErrorActionPreference = "Continue"
$Repo    = Split-Path -Parent $PSScriptRoot
$Tools   = Join-Path $Repo "unity\Tools~"
$Venv    = Join-Path $Tools "blenderforge\bpyenv"
$VenvPy  = Join-Path $Venv "Scripts\python.exe"
$KeyDir  = Join-Path $env:USERPROFILE ".sigilbound"
$KeyFile = Join-Path $KeyDir "art-keys.env"
$Log     = Join-Path $KeyDir "art-setup.log"
$PyUrl   = "https://www.python.org/ftp/python/3.13.5/python-3.13.5-amd64.exe"
$BpyTry  = @("bpy==5.2.4", "bpy==5.2.5", "bpy==5.3.0", "bpy")   # NO_PAID_PATH.md pins 5.2.4 (Python 3.13)
$Keys    = [ordered]@{ GEMINI_API_KEY = "Gemini (Google AI Studio)"; FAL_KEY = "fal.ai" }
$CanAsk  = -not $Check -and -not $Unattended -and [Environment]::UserInteractive -and -not [Console]::IsInputRedirected
$fails   = 0

New-Item -ItemType Directory -Force $KeyDir | Out-Null
function Log($t) { Add-Content -Path $Log -Value ("{0:u}  {1}" -f (Get-Date), $t) -Encoding utf8 }
function Write-Step($t) { Write-Host "`n== $t" -ForegroundColor Cyan; Log "== $t" }
function Pass($t) { Write-Host "PASS  $t" -ForegroundColor Green; Log "PASS  $t" }
function Fail($t) { Write-Host "FAIL  $t" -ForegroundColor Red; Log "FAIL  $t"; $script:fails++ }
function Fix($t)  { Write-Host "FIX   $t" -ForegroundColor Yellow; Log "FIX   $t" }
function Info($t) { Write-Host "      $t"; Log "      $t" }
function Run($exe, [string[]]$a) { Log "run: $exe $($a -join ' ')"; $o = & $exe @a 2>&1; $o | ForEach-Object { Log "  $_" }; return $LASTEXITCODE }

function Update-PathFromRegistry {
  $env:Path = ([Environment]::GetEnvironmentVariable("Path", "Machine"), [Environment]::GetEnvironmentVariable("Path", "User") | Where-Object { $_ }) -join ";"
}

function Find-Python {
  # A real Python 3.13, never the WindowsApps store alias.
  $cands = @()
  $launchers = @((Get-Command py -ErrorAction SilentlyContinue).Source, (Join-Path $env:LOCALAPPDATA "Programs\Python\Launcher\py.exe"), "C:\Windows\py.exe") | Where-Object { $_ -and (Test-Path $_) }
  foreach ($l in $launchers) {
    $p = (& $l -3.13 -c "import sys; print(sys.executable)" 2>$null)
    if ($LASTEXITCODE -eq 0 -and $p) { $cands += $p.Trim(); break }
  }
  $cands += (Join-Path $env:LOCALAPPDATA "Programs\Python\Python313\python.exe"), "C:\Program Files\Python313\python.exe"
  $onPath = Get-Command python -All -ErrorAction SilentlyContinue | Where-Object { $_.Source -notmatch 'WindowsApps' } | ForEach-Object Source
  $cands += $onPath
  foreach ($c in $cands) {
    if ($c -and (Test-Path $c) -and ($c -notmatch 'WindowsApps')) {
      $v = (& $c -c "import sys; print('%d.%d' % sys.version_info[:2])" 2>$null)
      if ($v -eq "3.13") { return $c }
    }
  }
  return $null
}

function Install-PythonOrg {
  $exe = Join-Path $env:TEMP "python-3.13-amd64.exe"
  try {
    Fix "downloading the official installer from python.org"
    Invoke-WebRequest $PyUrl -OutFile $exe -UseBasicParsing -TimeoutSec 600
    $sig = Get-AuthenticodeSignature $exe
    if ($sig.Status -ne "Valid" -or $sig.SignerCertificate.Subject -notmatch "Python Software Foundation") { Info "installer signature isn't the Python Software Foundation's ($($sig.Status)); not running it"; return }
    Fix "installing Python 3.13 quietly for this account"
    $p = Start-Process $exe -ArgumentList "/quiet InstallAllUsers=0 PrependPath=1 Include_launcher=1 InstallLauncherAllUsers=0 Include_test=0" -Wait -PassThru
    Log "python.org installer exit $($p.ExitCode)"
  } catch { Info "python.org install failed: $($_.Exception.Message)" }
  finally { Remove-Item $exe -ErrorAction SilentlyContinue }
}

function Test-Venv {
  if (-not (Test-Path $VenvPy)) { return "missing" }
  $v = (& $VenvPy -c "import sys; print('%d.%d' % sys.version_info[:2])" 2>$null)
  if ($LASTEXITCODE -ne 0 -or $v -ne "3.13") { return "broken" }
  & $VenvPy -m pip --version *> $null
  if ($LASTEXITCODE -ne 0) { return "broken" }
  return "ok"
}

function Test-Packages {
  $v = (& $VenvPy -c "import bpy, numpy, PIL, truststore; print(bpy.app.version_string)" 2>$null)
  if ($LASTEXITCODE -eq 0 -and $v) { return $v.Trim() } else { return $null }
}

function Read-KeyFile {
  $h = @{}
  if (Test-Path $KeyFile) { foreach ($l in Get-Content $KeyFile) { $i = $l.IndexOf("="); if ($i -gt 0) { $h[$l.Substring(0, $i)] = $l.Substring($i + 1) } } }
  return $h
}

function Save-Keys($h) {
  $lines = foreach ($k in $Keys.Keys) { if ($h[$k]) { "$k=$($h[$k])" } }
  Set-Content -Path $KeyFile -Value $lines -Encoding utf8
  & icacls $KeyFile /inheritance:r /grant:r "$($env:USERNAME):(R,W)" *> $null
  foreach ($k in $Keys.Keys) { if ($h[$k]) { [Environment]::SetEnvironmentVariable($k, $h[$k], "User") } }
}

function Ask-Key($k) {
  $sec = Read-Host -AsSecureString "Paste your $($Keys[$k]) key (input is hidden), then Enter"
  $b = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
  try { return ([Runtime.InteropServices.Marshal]::PtrToStringBSTR($b)).Trim() } finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($b) }
}

Log "---- start (check=$Check unattended=$Unattended repo=$Repo)"
Write-Host "Sigilbound art setup  (repo: $Repo)$(if ($Check) { '  [check only]' } elseif ($Unattended) { '  [unattended]' })"
Write-Host "Log: $Log"

# --- 1. Python ---------------------------------------------------------------------------------------------------
Write-Step "1. Python 3.13"
$py = Find-Python
if (-not $py -and -not $Check) {
  $winget = (Get-Command winget -ErrorAction SilentlyContinue).Source
  $wargs = @("install", "-e", "--id", "Python.Python.3.13", "--scope", "user", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity")
  if ($winget) {
    Fix "installing Python 3.13 with winget"
    Run $winget $wargs | Out-Null; Update-PathFromRegistry; $py = Find-Python
    if (-not $py) {
      Fix "winget failed; retrying with winget's own source (skips the msstore source, 403 seen 2026-12-02)"
      Run $winget ($wargs + @("--source", "winget")) | Out-Null; Update-PathFromRegistry; $py = Find-Python
    }
    if (-not $py) {
      Fix "resetting winget's sources and retrying"
      Run $winget @("source", "reset", "--force", "--disable-interactivity") | Out-Null
      Run $winget @("source", "update", "--name", "winget", "--disable-interactivity") | Out-Null
      Run $winget ($wargs + @("--source", "winget")) | Out-Null; Update-PathFromRegistry; $py = Find-Python
    }
  }
  if (-not $py) { Install-PythonOrg; Update-PathFromRegistry; $py = Find-Python }
}
if ($py) { Pass "Python: $py ($(& $py --version 2>&1))" } else { Fail "Python 3.13 could not be installed (details in the log)" }

# --- 2. Node and Blender -----------------------------------------------------------------------------------------
Write-Step "2. Node and Blender"
if (-not (Get-Command node -ErrorAction SilentlyContinue) -and -not $Check -and (Get-Command winget -ErrorAction SilentlyContinue)) {
  Fix "installing Node LTS with winget"
  Run winget @("install", "-e", "--id", "OpenJS.NodeJS.LTS", "--source", "winget", "--silent", "--accept-package-agreements", "--accept-source-agreements", "--disable-interactivity") | Out-Null
  Update-PathFromRegistry
}
if (Get-Command node -ErrorAction SilentlyContinue) { Pass "Node $(node --version)" } else { Fail "Node not found" }
$blender = Get-ChildItem "C:\Program Files\Blender Foundation" -Filter blender.exe -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if ($blender) { Pass "Blender app: $($blender.FullName) (optional, for viewing models)" } else { Info "Blender app not found (optional; the pipeline uses the bpy module)" }

# --- 3. venv with bpy --------------------------------------------------------------------------------------------
Write-Step "3. Blender Python venv ($Venv)"
$state = Test-Venv
if ($state -ne "ok" -and $py -and -not $Check) {
  if ($state -eq "broken") { Fix "the venv is broken or half-made; deleting it"; Remove-Item -Recurse -Force $Venv -ErrorAction SilentlyContinue }
  Fix "creating the venv"
  Run $py @("-m", "venv", $Venv) | Out-Null
  $state = Test-Venv
  if ($state -ne "ok") {
    Fix "venv creation failed; deleting and retrying once with --clear"
    Remove-Item -Recurse -Force $Venv -ErrorAction SilentlyContinue
    Run $py @("-m", "venv", "--clear", $Venv) | Out-Null
    $state = Test-Venv
  }
}
$bv = if ($state -eq "ok") { Test-Packages } else { $null }
if ($state -eq "ok" -and -not $bv -and -not $Check) {
  Fix "upgrading pip"
  Run $VenvPy @("-m", "pip", "install", "--upgrade", "pip", "--disable-pip-version-check", "-q") | Out-Null
  $pipBase = @("-m", "pip", "install", "--disable-pip-version-check", "--timeout", "120", "--retries", "8", "--prefer-binary")
  foreach ($b in $BpyTry) {
    foreach ($extra in @(@(), @("--no-cache-dir"))) {
      Fix "installing $b, numpy and Pillow$(if ($extra) { ' (no cache)' }) - bpy is about 400 MB"
      Run $VenvPy ($pipBase + $extra + @($b, "numpy", "pillow", "truststore")) | Out-Null
      $bv = Test-Packages
      if ($bv) { break }
    }
    if ($bv) { break }
  }
}
if ($bv) { Pass "import bpy works (Blender $bv), numpy and Pillow present" }
elseif ($state -ne "ok") { Fail "venv $state" }
else { Fail "bpy / numpy / Pillow could not be installed (details in the log)" }

# --- 4. Keys -----------------------------------------------------------------------------------------------------
Write-Step "4. API keys (saved outside the repo; never shown or logged)"
$kv = Read-KeyFile
$changed = $false
foreach ($k in $Keys.Keys) {
  if (-not $kv[$k]) { $u = [Environment]::GetEnvironmentVariable($k, "User"); if ($u) { $kv[$k] = $u; $changed = $true } }
  if ((-not $kv[$k] -or $ResetKeys) -and $CanAsk) { $a = Ask-Key $k; if ($a) { $kv[$k] = $a; $changed = $true } }
  if ($kv[$k]) { Pass "$($Keys[$k]) key present (not shown)" } else { Fail "$($Keys[$k]) key missing$(if (-not $CanAsk) { ' (run without -Unattended in a console to enter it)' })" }
}
if ($changed -and -not $Check) { Save-Keys $kv; Pass "keys saved to $KeyFile (your account only) and your user environment" }

# --- 5. Smoke test -----------------------------------------------------------------------------------------------
Write-Step "5. Smoke test (free: no images or models are made)"
function Invoke-KeyCheck {
  $out = & $VenvPy (Join-Path $Tools "artgen\keycheck.py") 2>&1
  $out | ForEach-Object { Log "  $_" }
  return $out
}
if ($bv) {
  for ($round = 1; $round -le 3; $round++) {
    $res = Invoke-KeyCheck
    $bad = @()
    foreach ($line in $res) {
      if ($line -match '^FAIL  Gemini') { $bad += "GEMINI_API_KEY" }
      if ($line -match '^FAIL  fal')    { $bad += "FAL_KEY" }
    }
    $netDown = ($res -match 'no connection').Count -gt 0
    if (-not $bad) { $res | ForEach-Object { Pass ($_ -replace '^PASS  ', '') }; break }
    if ($netDown -and $round -lt 3) { Fix "no connection to the key check; waiting 20 s and retrying"; Start-Sleep 20; continue }
    if ($CanAsk -and $round -lt 3 -and -not $netDown) {
      foreach ($k in $bad) { Fix "$($Keys[$k]) key was rejected; enter it again"; $a = Ask-Key $k; if ($a) { $kv[$k] = $a } }
      Save-Keys $kv; continue
    }
    $res | Where-Object { $_ -like "FAIL*" } | ForEach-Object { Fail ($_ -replace '^FAIL  ', '') }
    break
  }
} else { Fail "smoke test skipped: bpy isn't working" }
$kv = $null

Write-Host ""
Log "---- end fails=$fails"
if ($fails -eq 0) { Write-Host "ART SETUP PASSED" -ForegroundColor Green; exit 0 }
else { Write-Host "ART SETUP FAILED ($fails step(s)). Details: $Log (no keys in it)" -ForegroundColor Red; exit 1 }
