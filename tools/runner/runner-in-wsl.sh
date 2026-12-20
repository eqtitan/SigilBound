#!/usr/bin/env bash
# Sets up the Sigilbound proof runner INSIDE its own WSL distro (run by tools/runner/setup-laptop-runner.ps1 as root; see
# tools/runner/README.md). Never run it on a shared machine or distro: it gives the runner user password-less sudo there,
# because the workflow's steps use sudo (apt-get for the smoke tour's xvfb, chown of the Unity container's root-owned files).
#
#   echo <registration token> | bash runner-in-wsl.sh      (the token is read from stdin, never stored or printed)
#
# What it does:
#   1. /etc/wsl.conf: systemd on (for Docker), Windows drives NOT mounted, no Windows programs or PATH: a job can't see or
#      touch the laptop's files.
#   2. Packages: Docker (game-ci builds inside the same unityci/editor image as GitHub's runners), git, zip, jq, and the
#      smoke tour's xvfb + Mesa software GL, so the workflow's apt-get step finds them installed.
#   3. User "ghrunner" (docker group, password-less sudo inside this distro only).
#   4. GitHub Actions runner (pinned below, checksum verified; it updates itself later), registered to the repo with the
#      label sigilbound-proof (plus the automatic self-hosted, Linux, X64). Only proof dispatches ask for that label.
set -euo pipefail
REPO_URL="${REPO_URL:-https://github.com/eqtitan/SigilBound}"
RUNNER_NAME="${RUNNER_NAME:-laptop-proof}"
RUNNER_VERSION="2.338.2"
RUNNER_SHA256="baebf204307bac6193480852732f0aba2ae97b6c5597c244f4d5558390147c40"   # actions-runner-linux-x64-2.338.2.tar.gz
USER_NAME=ghrunner
HOME_DIR="/home/$USER_NAME"

[ "$(id -u)" = 0 ] || { echo "Run as root (setup-laptop-runner.ps1 does: wsl -u root)."; exit 1; }
TOKEN="${RUNNER_TOKEN:-}"
[ -n "$TOKEN" ] || IFS= read -r TOKEN || true
TOKEN="${TOKEN//[$'\r\n ']/}"
[ -n "$TOKEN" ] || { echo "No registration token on stdin."; exit 1; }

echo "== 1/4 wsl.conf (systemd on, no Windows drives, no Windows programs)"
cat > /etc/wsl.conf <<EOF
[boot]
systemd=true
[automount]
enabled=false
mountFsTab=false
[interop]
enabled=false
appendWindowsPath=false
[user]
default=$USER_NAME
EOF

echo "== 2/4 packages (Docker, git, zip, jq, xvfb + Mesa)"
export DEBIAN_FRONTEND=noninteractive
apt-get update -q
apt-get install -y -q --no-install-recommends ca-certificates curl git zip unzip jq sudo docker.io \
  xvfb xauth libgl1 libglx-mesa0 libgl1-mesa-dri libegl1 libglu1-mesa libxrandr2 libxcursor1 libxi6 libxinerama1 libasound2t64 gdb
systemctl enable docker >/dev/null 2>&1 || true

echo "== 3/4 user $USER_NAME"
id "$USER_NAME" >/dev/null 2>&1 || useradd -m -s /bin/bash "$USER_NAME"
usermod -aG docker "$USER_NAME"
echo "$USER_NAME ALL=(ALL) NOPASSWD:ALL" > "/etc/sudoers.d/$USER_NAME"; chmod 440 "/etc/sudoers.d/$USER_NAME"
mkdir -p "$HOME_DIR/sigilbound-library"; chown "$USER_NAME:$USER_NAME" "$HOME_DIR/sigilbound-library"

echo "== 4/4 GitHub Actions runner $RUNNER_VERSION"
cd "$HOME_DIR"
if [ ! -x actions-runner/run.sh ]; then
  TGZ="actions-runner-linux-x64-$RUNNER_VERSION.tar.gz"
  curl -fsSL -o "/tmp/$TGZ" "https://github.com/actions/runner/releases/download/v$RUNNER_VERSION/$TGZ"
  echo "$RUNNER_SHA256  /tmp/$TGZ" | sha256sum -c -
  mkdir -p actions-runner && tar -xzf "/tmp/$TGZ" -C actions-runner && rm -f "/tmp/$TGZ"
  chown -R "$USER_NAME:$USER_NAME" actions-runner
  ./actions-runner/bin/installdependencies.sh >/dev/null
fi
cd actions-runner
sudo -u "$USER_NAME" ./config.sh --unattended --replace --url "$REPO_URL" --token "$TOKEN" \
  --name "$RUNNER_NAME" --labels sigilbound-proof --work _work
TOKEN=""
echo "Done. The runner starts from the Windows task 'Sigilbound proof runner' (setup-laptop-runner.ps1)."
