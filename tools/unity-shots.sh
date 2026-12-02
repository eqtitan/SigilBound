#!/usr/bin/env bash
# Screenshots of the Unity build's main screens, taken from the Linux preview build that CI
# publishes to the "unity-preview" release, run headless under xvfb with software OpenGL.
# Usage: tools/unity-shots.sh [out-dir] [width] [height]
#   out-dir defaults to ./unity-shots; size defaults to 1280x720 (landscape).
#   SB_SHOTS_SCENES=1 adds the campaign scene tour (-sbShotsScenes; several minutes more).
#   SB_SHOTS_MOCKUP=1 runs only the mockup tour instead (branch mockup/battle-layout-b; use 2000 923 for the S26+).
# Needs: curl, unzip, xvfb-run (and Mesa's software GL, which xvfb uses).
# Prints the PNG paths at the end. See docs/sigilbound/PLAN.md (step 3) and Client/ShotsMode.cs.
set -euo pipefail
OUT="$(realpath -m "${1:-unity-shots}")"
W="${2:-1280}"; H="${3:-720}"
URL="https://github.com/eqtitan/SigilBound/releases/download/unity-preview/Sigilbound-Linux.zip"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

echo "== downloading the Linux preview"
curl -fsSL -o "$WORK/preview.zip" "$URL"
unzip -q "$WORK/preview.zip" -d "$WORK"
BIN="$(find "$WORK" -name 'Sigilbound.x86_64' | head -n 1)"
[ -n "$BIN" ] || { echo "no Sigilbound.x86_64 in the zip"; exit 1; }
chmod +x "$BIN"

rm -rf "$OUT" && mkdir -p "$OUT"
LIMIT=2100; [ -n "${SB_SHOTS_SCENES:-}" ] && LIMIT=3000
echo "== running the screenshot mode (${W}x${H})"
# Software GL (llvmpipe) is slow but enough for screenshots. -force-glcore avoids Vulkan.
# unity-run-watched.sh: timeout LIMIT, but a hung player (SBSTALL) stops early with native stacks in $OUT/stacks.txt.
LIBGL_ALWAYS_SOFTWARE=1 bash "$(dirname "$0")/unity-run-watched.sh" "$LIMIT" "$OUT" -- xvfb-run -a -s "-screen 0 ${W}x${H}x24" \
  "$BIN" -screen-fullscreen 0 -screen-width "$W" -screen-height "$H" -force-glcore \
  -logFile "$OUT/player.log" -sbShots="$OUT" ${SB_SHOTS_SCENES:+-sbShotsScenes} ${SB_SHOTS_MOCKUP:+-sbShotsMockup -sbMockup -sbMobileScale} || true

if grep -q "^DONE" "$OUT/shots.log" 2>/dev/null; then
  echo "== done: $(grep '^DONE' "$OUT/shots.log")"
else
  echo "!! the screenshot mode did not finish; see $OUT/player.log"
  cat "$OUT/shots.log" 2>/dev/null || echo "(no shots.log: the tour never started)"
  grep -iE "error|exception" "$OUT/player.log" | grep -v ALSA | head -40 || true
fi
ls -1 "$OUT"/*.png 2>/dev/null || true
