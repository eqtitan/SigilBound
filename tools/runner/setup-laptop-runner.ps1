<#
.SYNOPSIS
  Makes the owner's laptop a GitHub Actions runner for Sigilbound PROOF builds only. Run it yourself, in your own
  PowerShell window (not from a Claude session). Full guide: tools/runner/README.md.

.DESCRIPTION
  1. Checks WSL 2 is installed (if not, it tells you the one command to run, which needs a restart).
  2. Creates a separate WSL distro "SigilboundRunner" (Ubuntu 24.04). Your other WSL distros are not touched.
  3. Asks for the runner registration token (GitHub > Settings > Actions > Runners > New self-hosted runner) and passes
     it to tools/runner/runner-in-wsl.sh on stdin. The token is not saved anywhere and expires after an hour anyway.
  4. Adds a Windows scheduled task "Sigilbound proof runner" that starts the runner when you log on, hidden, on mains
     power only (it stops on battery; proofs then go to GitHub's runners). Then starts it.

  The runner has the label sigilbound-proof. Only proof dispatches can ask for it; releases and publishing always run on
  GitHub's runners. When the laptop is off, asleep, on battery or busy, proofs use GitHub's runners (with the
  RUNNER_STATUS_TOKEN secret; see the README).

.PARAMETER Status
  Shows the task, whether the distro is running and the runner's last log lines.
.PARAMETER Stop
  Stops the runner (until the next logon). Running proof jobs fail and are not retried on the laptop.
.PARAMETER Uninstall
  Removes the scheduled task. Then remove the runner on GitHub (Settings > Actions > Runners > laptop-proof > Remove).
  Add -RemoveDistro to also delete the SigilboundRunner distro and everything in it (asks first).

.EXAMPLE
  pwsh -File tools\runner\setup-laptop-runner.ps1
.EXAMPLE
  pwsh -File tools\runner\setup-laptop-runner.ps1 -Status
#>
param(
  [switch]$Status,
  [switch]$Stop,
  [switch]$Uninstall,
  [switch]$RemoveDistro,
  [string]$Distro = "SigilboundRunner",
  [string]$RunnerName = "laptop-proof"
)
$ErrorActionPreference = "Stop"
$TaskName = "Sigilbound proof runner"
$RunCmd = "/home/ghrunner/actions-runner/run.sh"

function Test-Distro { (wsl.exe --list --quiet 2>$null) -replace "`0", "" | Where-Object { $_.Trim() -eq $Distro } }

if ($Status) {
  Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue | Format-List TaskName, State
  wsl.exe --list --verbose
  if (Test-Distro) {
    wsl.exe -d $Distro -u root -- bash -c "ls -t /home/ghrunner/actions-runner/_diag/Runner_*.log 2>/dev/null | head -n 1 | xargs -r tail -n 8"
  }
  return
}
if ($Stop) {
  Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
  if (Test-Distro) { wsl.exe --terminate $Distro }
  "Runner stopped. It starts again at your next logon (or: Start-ScheduledTask '$TaskName')."
  return
}
if ($Uninstall) {
  Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
  Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue
  "Task removed. Now remove '$RunnerName' on GitHub: Settings > Actions > Runners > $RunnerName > Remove."
  if ($RemoveDistro -and (Test-Distro)) {
    $ok = Read-Host "Delete the WSL distro '$Distro' and everything in it (runner, Docker images, Library cache)? Type yes"
    if ($ok -eq "yes") { wsl.exe --unregister $Distro; "Distro deleted." }
  }
  return
}

# 1. WSL 2
$null = wsl.exe --status 2>$null
if ($LASTEXITCODE -ne 0) {
  "WSL is not installed. In an administrator PowerShell run:  wsl --install --no-distribution"
  "Restart the laptop, then run this script again."
  exit 1
}

# 2. The runner's own distro
if (-not (Test-Distro)) {
  "Creating the WSL distro '$Distro' (Ubuntu 24.04, a few minutes)..."
  wsl.exe --install Ubuntu-24.04 --name $Distro --no-launch
  if ($LASTEXITCODE -ne 0 -or -not (Test-Distro)) {
    "Could not create '$Distro'. Update WSL first (administrator PowerShell: wsl --update), then run this script again."
    exit 1
  }
  # A fresh distro made with --no-launch has only root; the setup script adds the runner user.
}

# 3. Runner inside the distro. The script travels on stdin (LF line endings), the token on stdin of the second call.
$script = (Get-Content -Raw (Join-Path $PSScriptRoot "runner-in-wsl.sh")).Replace("`r`n", "`n")
$script | wsl.exe -d $Distro -u root -- bash -c "cat > /root/runner-in-wsl.sh"
"Paste the runner registration token from GitHub (Settings > Actions > Runners > New self-hosted runner > Linux;"
"the value after --token). It is not shown or saved."
$sec = Read-Host -AsSecureString "Token"
$tok = [System.Net.NetworkCredential]::new("", $sec).Password
try {
  $tok | wsl.exe -d $Distro -u root -- env "RUNNER_NAME=$RunnerName" bash /root/runner-in-wsl.sh
  if ($LASTEXITCODE -ne 0) { throw "runner-in-wsl.sh failed (exit $LASTEXITCODE). Fix the error above and run this script again with a new token." }
} finally { $tok = $null }
wsl.exe -d $Distro -u root -- rm -f /root/runner-in-wsl.sh
wsl.exe --terminate $Distro   # applies wsl.conf: systemd (Docker) on, Windows drives off

# 4. Start-up task: hidden (conhost --headless), at logon, mains power only, restarted if it stops.
$action = New-ScheduledTaskAction -Execute "conhost.exe" -Argument "--headless wsl.exe -d $Distro -u ghrunner -- $RunCmd"
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1) `
  -MultipleInstances IgnoreNew -StartWhenAvailable
$settings.DisallowStartIfOnBatteries = $true
$settings.StopIfGoingOnBatteries = $true
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Settings $settings `
  -Description "GitHub Actions runner for Sigilbound proof builds (tools/runner/README.md)" -Force | Out-Null
Start-ScheduledTask -TaskName $TaskName
"Done. In a minute GitHub shows '$RunnerName' as Idle under Settings > Actions > Runners."
"Check any time with:  pwsh -File tools\runner\setup-laptop-runner.ps1 -Status"
