<#
.SYNOPSIS
  Sigilbound local merge gate, run from your own terminal (outside a Claude session).

.DESCRIPTION
  Since 2026-12-02 00:30 UTC, .NET runs started from inside a Claude session on this laptop are killed after a few
  seconds (exit -1, no error). The same run finishes normally from an ordinary terminal, so the laptop is fine:
  the limit comes from the session's command sandbox. Until that is changed, run the gate here and paste the last
  line (or the result file path) back into the session.

  The gate is the project rule (CLAUDE.md, L001):
    1. node prepare-models.mjs
    2. dotnet run -c Release in unity/Tests~ -> the LAST line must be "All checks passed."
    3. CompileCheck Editor and SB_STORE -> 0 errors each

.PARAMETER Ref
  Commit, branch or PR to test. Examples: origin/main, s4int, pr/74, 27a59a3b. Default: origin/main.
  "pr/<n>" fetches GitHub's pull/<n>/head.

.PARAMETER Repo
  The SigilBound checkout. Default: C:\Users\bstur\Documents\SigilBound

.PARAMETER Diagnose
  Only check whether long .NET runs survive in this shell (about 30 s). Run it once in a Claude session's terminal
  and once in your own terminal to see the difference.

.PARAMETER Keep
  Keep the temporary worktree afterwards (default: removed when the gate passes).

.EXAMPLE
  pwsh -File tools\run-gates.ps1 -Ref s4int
.EXAMPLE
  pwsh -File tools\run-gates.ps1 -Diagnose
#>
param(
  [string]$Ref = "origin/main",
  [string]$Repo = "C:\Users\bstur\Documents\SigilBound",
  [switch]$Diagnose,
  [switch]$Keep
)
$ErrorActionPreference = "Stop"
$Root = Join-Path $env:TEMP "sb-gates"
New-Item -ItemType Directory -Force (Join-Path $Root "results") | Out-Null

function Write-Step($t) { Write-Host "`n== $t" -ForegroundColor Cyan }

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "dotnet is not on PATH" }
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { throw "node is not on PATH" }

# Stale build servers jam parallel runs (seen 2026-12-02: dotnet build exited 127 after restore).
dotnet build-server shutdown *> $null

# --- resolve the commit -----------------------------------------------------------------------------------------
git -C $Repo fetch -q origin
if ($Ref -match '^pr/(\d+)$') {
  git -C $Repo fetch -q origin "pull/$($Matches[1])/head:refs/sb-gates/pr$($Matches[1])"
  $Ref = "refs/sb-gates/pr$($Matches[1])"
}
$sha = (git -C $Repo rev-parse --verify "$Ref^{commit}").Trim()
$short = $sha.Substring(0, 8)
$wt = Join-Path $Root $short

# --- worktree with node_modules ---------------------------------------------------------------------------------
if (-not (Test-Path $wt)) {
  Write-Step "worktree $short ($Ref)"
  git -C $Repo worktree add -q --detach $wt $sha
}
$models = Join-Path $wt "unity\Tools~\models"
$nm = Join-Path $models "node_modules"
if (-not (Test-Path $nm)) {
  $shared = Join-Path $Repo "unity\Tools~\models\node_modules"
  if (Test-Path $shared) { New-Item -ItemType Junction -Path $nm -Target $shared | Out-Null }
  else { Push-Location $models; npm ci --no-audit --no-fund; Pop-Location }
}

if ($Diagnose) {
  Write-Step "diagnose: a ~25 s .NET probe (roles 6000)"
  Push-Location (Join-Path $wt "unity\Tests~")
  dotnet build -c Release -nodeReuse:false -v:q | Out-Null
  $sw = [Diagnostics.Stopwatch]::StartNew()
  $out = & dotnet bin\Release\net8.0\CoreTests.dll roles 6000 2>&1
  $code = $LASTEXITCODE; $secs = [math]::Round($sw.Elapsed.TotalSeconds, 1)
  Pop-Location
  if ($code -eq 0 -and "$out" -match "ROLES") { Write-Host "OK: long .NET runs work in this shell ($secs s)." -ForegroundColor Green }
  else { Write-Host "KILLED after $secs s (exit $code): this shell cuts long .NET runs. Run the gate from an ordinary terminal." -ForegroundColor Red }
  exit $code
}

# --- the gate ---------------------------------------------------------------------------------------------------
$log = Join-Path $Root "results\$short"
Write-Step "1/3 prepare-models"
Push-Location $models
node prepare-models.mjs *> "$log-prepare.log"; $prep = $LASTEXITCODE
Pop-Location
if ($prep -ne 0) { Write-Host "prepare-models FAILED - see $log-prepare.log" -ForegroundColor Red; exit 1 }

Write-Step "2/3 tests (several minutes)"
Push-Location (Join-Path $wt "unity\Tests~")
dotnet run -c Release *> "$log-tests.log"; $testCode = $LASTEXITCODE
Pop-Location
$last = (Get-Content "$log-tests.log" -Tail 1)
$fails = @(Select-String -Path "$log-tests.log" -Pattern '^FAIL' | ForEach-Object { $_.Line })

Write-Step "3/3 compile checks"
Push-Location $wt
$ed = (dotnet build unity/Tests~/CompileCheck/Editor.csproj -nodeReuse:false 2>&1 | Select-String ' Error\(s\)' | Select-Object -Last 1).Line
$st = (dotnet build unity/Tests~/CompileCheck/Client.csproj -p:ExtraDefines=SB_STORE -o (Join-Path $Root "store-$short") -nodeReuse:false 2>&1 | Select-String ' Error\(s\)' | Select-Object -Last 1).Line
Pop-Location

$pass = ($last -eq "All checks passed.") -and ($ed -match '\b0 Error') -and ($st -match '\b0 Error')
$summary = @(
  "commit:   $sha ($Ref)",
  "tests:    $last (exit $testCode)",
  "editor:   $($ed.Trim())",
  "sb_store: $($st.Trim())",
  "verdict:  $(if ($pass) { 'PASS' } else { 'FAIL' })"
) + ($fails | Select-Object -First 20)
$summary | Set-Content "$log.txt"
Write-Host ""
$summary | ForEach-Object { Write-Host $_ }
Write-Host "`nResult file: $log.txt" -ForegroundColor Yellow
if ($pass -and -not $Keep) { git -C $Repo worktree remove --force $wt }
exit ([int](-not $pass))
