<#
.SYNOPSIS
  Sigilbound art pipeline setup wizard for this laptop. You run it in your own PowerShell; Claude never sees your keys.

.DESCRIPTION
  The art pipeline (Gemini concept images -> fal.ai TRELLIS 3D -> Blender rigging) was built for the cloud
  environment, whose network proxy adds the API keys. This laptop has no proxy, so it needs a local setup (L130):
    1. Python 3.13 (real install, not the Microsoft Store alias) - installed with winget if missing
    2. Node (prepare-models) and Blender (optional, for viewing) - checked
    3. The Blender-as-Python venv at unity\Tools~\blenderforge\bpyenv with bpy, numpy and Pillow
    4. Your Gemini and fal.ai keys, typed here (hidden input), saved to %USERPROFILE%\.sigilbound\art-keys.env
       (readable only by your Windows account) and as user environment variables. Never in the repo.
    5. Smoke test: import bpy, plus a free key check against both services (no credit spent)
  Each step prints PASS or FAIL. Run it again any time; finished steps are skipped.

.PARAMETER Check
  Only report. Installs nothing and doesn't ask for keys.

.PARAMETER ResetKeys
  Ask for both keys again even if they are already saved.

.EXAMPLE
  pwsh -File tools\art-setup.ps1
.EXAMPLE
  pwsh -File tools\art-setup.ps1 -Check
#>
param(
  [switch]$Check,
  [switch]$ResetKeys
)
$ErrorActionPreference = "Stop"
$Repo   = Split-Path -Parent $PSScriptRoot
$Tools  = Join-Path $Repo "unity\Tools~"
$Venv   = Join-Path $Tools "blenderforge\bpyenv"
$VenvPy = Join-Path $Venv "Scripts\python.exe"
$KeyDir = Join-Path $env:USERPROFILE ".sigilbound"
$KeyFile = Join-Path $KeyDir "art-keys.env"
$BpyPin = "bpy==5.2.4"     # docs/sigilbound/art/NO_PAID_PATH.md: Blender as a Python module, Python 3.13
$fails = 0

function Write-Step($t) { Write-Host "`n== $t" -ForegroundColor Cyan }
function Pass($t) { Write-Host "PASS  $t" -ForegroundColor Green }
function Fail($t) { Write-Host "FAIL  $t" -ForegroundColor Red; $script:fails++ }
function Info($t) { Write-Host "      $t" }

function Find-Python {
  # The real Python 3.13, never the WindowsApps store alias.
  $cands = @(
    (Join-Path $env:LOCALAPPDATA "Programs\Python\Python313\python.exe"),
    "C:\Program Files\Python313\python.exe"
  )
  # A fresh install isn't on this shell's PATH yet: look for the launcher where python.org puts it, too.
  $launchers = @((Get-Command py -ErrorAction SilentlyContinue).Source, (Join-Path $env:LOCALAPPDATA "Programs\Python\Launcher\py.exe"), "C:\Windows\py.exe") | Where-Object { $_ -and (Test-Path $_) }
  foreach ($l in $launchers) {
    try { $p = (& $l -3.13 -c "import sys; print(sys.executable)" 2>$null); if ($LASTEXITCODE -eq 0 -and $p) { $cands = @($p.Trim()) + $cands; break } } catch {}
  }
  foreach ($c in $cands) { if ($c -and (Test-Path $c) -and ($c -notmatch 'WindowsApps')) { return $c } }
  return $null
}

Write-Host "Sigilbound art setup  (repo: $Repo)$(if ($Check) { '  [check only]' })"

# --- 1. Python ---------------------------------------------------------------------------------------------------
Write-Step "1. Python 3.13"
$py = Find-Python
$PyUrl = "https://www.python.org/ftp/python/3.13.5/python-3.13.5-amd64.exe"
if (-not $py -and -not $Check) {
  if (Get-Command winget -ErrorAction SilentlyContinue) {
    Info "Installing Python 3.13 with winget (for your account only)..."
    winget install -e --id Python.Python.3.13 --scope user --silent --accept-package-agreements --accept-source-agreements | Out-Host
    $py = Find-Python
    if (-not $py) {
      # Seen 2026-12-02: the msstore source update failed with 0x80190193 Forbidden (403). Use only the winget source.
      Info "winget failed; retrying with the winget source only..."
      winget install -e --id Python.Python.3.13 --source winget --scope user --silent --accept-package-agreements --accept-source-agreements | Out-Host
      $py = Find-Python
      if (-not $py) { Info "Still failing. If winget keeps failing elsewhere too, an admin PowerShell can run: winget source reset --force" }
    }
  }
  if (-not $py) {
    # Fallback: the official installer straight from python.org, per-user, with the py launcher and PATH.
    Info "Downloading the official installer from python.org..."
    $exe = Join-Path $env:TEMP "python-3.13-amd64.exe"
    try {
      Invoke-WebRequest $PyUrl -OutFile $exe -UseBasicParsing
      $sig = Get-AuthenticodeSignature $exe
      if ($sig.Status -ne "Valid" -or $sig.SignerCertificate.Subject -notmatch "Python Software Foundation") { throw "installer signature isn't the Python Software Foundation's ($($sig.Status))" }
      Info "Installing (quiet, for your account only)..."
      Start-Process $exe -ArgumentList "/quiet InstallAllUsers=0 PrependPath=1 Include_launcher=1 Include_test=0" -Wait
      $py = Find-Python
    } catch { Info "python.org install failed: $($_.Exception.Message)" }
    finally { Remove-Item $exe -ErrorAction SilentlyContinue }
  }
  if (-not $py) { Info "Install Python 3.13 by hand from https://www.python.org/downloads/windows/ (tick 'Add python.exe to PATH'), then run this again." }
}
if ($py) { Pass "Python: $py ($(& $py --version 2>&1))" } elseif ($fails -eq 0) { Fail "Python 3.13 not found$(if ($Check) { ' (run without -Check to install)' })" }

# --- 2. Node and Blender -----------------------------------------------------------------------------------------
Write-Step "2. Node and Blender"
if (Get-Command node -ErrorAction SilentlyContinue) { Pass "Node $(node --version)" }
elseif ($Check) { Fail "Node not found" }
else {
  Info "Installing Node LTS with winget..."
  winget install -e --id OpenJS.NodeJS.LTS --silent --accept-package-agreements --accept-source-agreements | Out-Host
  if (Get-Command node -ErrorAction SilentlyContinue) { Pass "Node installed" } else { Fail "Node install didn't show up on PATH; open a new terminal and run again" }
}
$blender = Get-ChildItem "C:\Program Files\Blender Foundation" -Filter blender.exe -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
if ($blender) { Pass "Blender app: $($blender.FullName) (optional, for viewing models)" } else { Info "Blender app not found (optional; the pipeline uses the bpy module below)" }

# --- 3. venv with bpy --------------------------------------------------------------------------------------------
Write-Step "3. Blender Python venv ($Venv)"
if (-not (Test-Path $VenvPy) -and $py -and -not $Check) {
  Info "Creating the venv..."
  & $py -m venv $Venv
}
if (Test-Path $VenvPy) {
  $have = (& $VenvPy -c "import importlib.util as u; print(all(u.find_spec(m) for m in ('bpy','numpy','PIL')))" 2>$null)
  if ($have -ne "True" -and -not $Check) {
    Info "Installing $BpyPin, numpy and Pillow (bpy is large, about 400 MB; a few minutes)..."
    & $VenvPy -m pip install --upgrade pip -q
    & $VenvPy -m pip install $BpyPin numpy pillow
    if ($LASTEXITCODE -ne 0) {
      Info "$BpyPin isn't available for this Python; trying the newest bpy instead..."
      & $VenvPy -m pip install bpy numpy pillow
    }
  }
  $v = (& $VenvPy -c "import bpy, numpy, PIL; print(bpy.app.version_string)" 2>$null)
  if ($LASTEXITCODE -eq 0 -and $v) { Pass "import bpy works (Blender $v), numpy and Pillow present" } else { Fail "import bpy / numpy / Pillow failed in the venv" }
} else { Fail "venv missing$(if ($Check) { ' (run without -Check to create it)' })" }

# --- 4. Keys -----------------------------------------------------------------------------------------------------
Write-Step "4. API keys (hidden input; saved outside the repo)"
function Read-Saved($name) {
  if (Test-Path $KeyFile) { foreach ($l in Get-Content $KeyFile) { if ($l -like "$name=*") { return $l.Substring($name.Length + 1) } } }
  return $null
}
$keys = [ordered]@{
  GEMINI_API_KEY = "Gemini (Google AI Studio)"
  FAL_KEY        = "fal.ai"
}
$values = [ordered]@{}
foreach ($k in $keys.Keys) {
  $cur = Read-Saved $k
  if (-not $cur) { $cur = [Environment]::GetEnvironmentVariable($k, "User") }
  if ((-not $cur -or $ResetKeys) -and -not $Check) {
    $sec = Read-Host -AsSecureString "Paste your $($keys[$k]) key (input is hidden), then Enter"
    $plain = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec))
    if ($plain) { $cur = $plain.Trim() }
  }
  $values[$k] = $cur
  if ($cur) { Pass "$($keys[$k]) key present (not shown)" } else { Fail "$($keys[$k]) key missing" }
}
if (-not $Check -and ($values.Values | Where-Object { $_ })) {
  New-Item -ItemType Directory -Force $KeyDir | Out-Null
  $lines = foreach ($k in $values.Keys) { if ($values[$k]) { "$k=$($values[$k])" } }
  Set-Content -Path $KeyFile -Value $lines -Encoding utf8
  # Only your Windows account may read the file.
  icacls $KeyFile /inheritance:r /grant:r "$($env:USERNAME):(R,W)" | Out-Null
  foreach ($k in $values.Keys) { if ($values[$k]) { [Environment]::SetEnvironmentVariable($k, $values[$k], "User") } }
  Pass "Saved to $KeyFile (your account only) and your user environment"
}
$values = $null

# --- 5. Smoke test -----------------------------------------------------------------------------------------------
Write-Step "5. Smoke test (free: no images or models are made)"
if (Test-Path $VenvPy) {
  & $VenvPy (Join-Path $Tools "artgen\keycheck.py") | ForEach-Object {
    if ($_ -like "PASS*") { Write-Host $_ -ForegroundColor Green } else { Write-Host $_ -ForegroundColor Red; $script:fails++ }
  }
} else { Fail "skipped: no venv" }

Write-Host ""
if ($fails -eq 0) { Write-Host "ART SETUP PASSED" -ForegroundColor Green; exit 0 }
else { Write-Host "ART SETUP FAILED ($fails step(s)). Paste the FAIL lines into the session (they never contain keys)." -ForegroundColor Red; exit 1 }
