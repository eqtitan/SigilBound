#!/usr/bin/env bash
# Runs the screenshot tour's player and stops it when it hangs, saving where it hung first (L045).
# Usage: tools/unity-run-watched.sh LIMIT OUT -- command...   (command = the xvfb-run ... Sigilbound.x86_64 line)
#   LIMIT  seconds before the player is stopped whatever it is doing (the old `timeout LIMIT`)
#   OUT    the tour folder (-sbShots=OUT): its shots.log is read for the ShotsMode watchdog's "SBSTALL frames" lines
# A player whose main thread has made no new frame for STALL_ABORT seconds (default 240) is stopped early instead of
# sitting out the whole limit (build 229 waited 25 minutes). Before a stuck player is stopped, every thread's native
# stack goes to OUT/stacks.txt (gdb, if installed): the only trace of a stall inside the engine or the GL driver.
# Exits with the player's status, or 124 when it was stopped (as timeout does).
set -uo pipefail
LIMIT="${1:?usage: unity-run-watched.sh LIMIT OUT -- command...}"; OUT="${2:?}"; shift 2
[ "${1:-}" = "--" ] && shift
STALL_ABORT="${STALL_ABORT:-240}"
TOUR_ABORT="${TOUR_ABORT:-600}"   # "SBSTALL tour": frames run but the tour has not moved (perf review H3)
mkdir -p "$OUT"
"$@" &
RUN=$!
START=$(date +%s); reason=""
while kill -0 "$RUN" 2>/dev/null; do
  sleep 5
  if [ $(( $(date +%s) - START )) -ge "$LIMIT" ]; then reason="time limit of ${LIMIT} s"; break; fi
  s=$(grep -oE '^SBSTALL frames: no new frame for [0-9]+' "$OUT/shots.log" 2>/dev/null | tail -n 1 | grep -oE '[0-9]+$' || true)
  if [ -n "$s" ] && [ "$s" -ge "$STALL_ABORT" ]; then reason="no new frame for ${s} s (SBSTALL)"; break; fi
  # Only while the tour's LAST line is a tour stall (an earlier stall the tour got past does not count).
  t=$(tail -n 1 "$OUT/shots.log" 2>/dev/null | grep -oE '^SBSTALL tour: no tour progress for [0-9]+' | grep -oE '[0-9]+$' || true)
  if [ -n "$t" ] && [ "$t" -ge "$TOUR_ABORT" ]; then reason="no tour progress for ${t} s (SBSTALL tour)"; break; fi
done
if [ -z "$reason" ]; then wait "$RUN"; exit $?; fi

echo "stopping the player: $reason"
PID=$(pgrep -n -x 'Sigilbound.x86_' || true)   # the player itself (comm is cut to 15 characters), not xvfb-run
if [ -n "$PID" ] && command -v gdb >/dev/null; then
  GDB=(gdb); [ "$(id -u)" != 0 ] && sudo -n true 2>/dev/null && GDB=(sudo -n gdb)
  { echo "# $reason; native stacks of pid $PID at $(date -u +%FT%TZ)"
    timeout 120 "${GDB[@]}" -batch -p "$PID" -ex "info threads" -ex "thread apply all bt 40" 2>&1; } > "$OUT/stacks.txt"
  echo "native stacks saved to $OUT/stacks.txt ($(grep -c '^Thread ' "$OUT/stacks.txt" || true) threads)"
fi
[ -n "$PID" ] && kill -TERM "$PID" 2>/dev/null
for _ in 1 2 3 4 5 6; do kill -0 "$RUN" 2>/dev/null || break; sleep 5; done
[ -n "$PID" ] && kill -KILL "$PID" 2>/dev/null
kill -TERM "$RUN" 2>/dev/null; wait "$RUN" 2>/dev/null
exit 124
