#!/usr/bin/env bash
# Why did a game-ci Unity build step fail, and is one retry safe? Used by the android, linux-preview and windows jobs of
# .github/workflows/sigilbound-unity.yml right after a failed first build step (continue-on-error).
#   tools/ci/unity-build-why.sh <label>     writes retry=true|false to $GITHUB_OUTPUT (and sleeps before a retry)
# BuildScript writes the errors Unity logged during a failed build to unity/Builds/build-errors.txt, so:
# - that file names a Maven Central 429 (Gradle could not download the Android tools): retry after 3 minutes;
# - no file at all: Unity stopped before the build script ran. That is the Unity licence flake ("Unity processed the
#   activation request but assigned no seat", "did not grant a Personal seat"; Dec 2026, L153), or the editor image
#   pull or start-up (compile errors are caught first by the checks job's compile checks, which gate every build). Retry
#   once after 2 minutes, by which time the seat of the job before has been returned;
# - any other error in the file is a real build failure: no retry, print the first errors, fail the step.
# "[Licensing::Module] Error: Access token is unavailable" alone is not a failure: green runs print it too (L153).
set -uo pipefail
LABEL="${1:-Unity build}"
LOG=unity/Builds/build-errors.txt
OUT="${GITHUB_OUTPUT:-/dev/null}"
WAIT_429="${WAIT_429:-180}" WAIT_START="${WAIT_START:-120}"
if [ -f "$LOG" ] && grep -Eq "status code 429|Too Many Requests" "$LOG"; then
  echo "retry=true" >> "$OUT"
  echo "::warning::$LABEL hit a known flake ($(grep -Eom1 "status code 429|Too Many Requests" "$LOG" | head -n 1)); retrying once in $WAIT_429 s."
  sleep "$WAIT_429"
elif [ ! -f "$LOG" ]; then
  echo "retry=true" >> "$OUT"
  echo "::warning::$LABEL stopped before the build script ran (no $LOG): the Unity licence seat flake, or the editor image or start-up. Retrying once in $WAIT_START s (see the step log above for the activation lines)."
  # A restored Library (tools/ci/unity-library-cache.sh mark) that Unity wrote to before it died may be what killed it:
  # the retry gets an empty Library and imports from scratch (L164). The seat flake stops before Unity opens the project,
  # so the Library is untouched then and kept.
  MARK=unity/Library/.sb-restored
  if [ -f "$MARK" ] && [ -n "$(find unity/Library -newer "$MARK" -print -quit 2>/dev/null)" ]; then
    rm -rf unity/Library 2>/dev/null || sudo rm -rf unity/Library 2>/dev/null || true
    echo "::warning::Unity had opened the restored Library before it stopped: the retry starts with an empty Library (cold import)."
  fi
  sleep "$WAIT_START"
else
  echo "retry=false" >> "$OUT"
  echo "::error::$LABEL failed for another reason (no retry). First errors:"
  head -c 3000 "$LOG"
  exit 1
fi
