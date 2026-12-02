#!/usr/bin/env bash
# Pass/fail check of a screenshot tour (tools/unity-shots.sh, or the CI smoke run in
# .github/workflows/sigilbound-unity.yml). Usage: tools/unity-smoke-check.sh DIR
# DIR holds the tour's shots.log and player.log. Passes when:
#   - shots.log has the "DONE <n>" line (the tour reached its end); SBSTALL watchdog lines, if any, are printed
#     (where a hung tour stopped),
#   - the battle-mid and titan-* SBBUDGET lines are there and each reports skinned>0
#     (hero models actually loaded and animated, not stand-ins); with the scene tour (-sbShotsScenes,
#     shots.log says "scenes on") also every scene-* line (47 stops: 15 chapters x 3, plus 2 Hard lairs),
#   - the Titan's pose is sane in every Titan shot (SBBOUNDS titan-*)
#   - every gallery hero's pose is sane: shots.log has SBBOUNDS lines and none says BAD (a body flung
#     into the sky or smeared into a sheet still counts as a "real model" with skinned>0; build 180),
#   - with the capes step (shots.log says "capes tour on"): SBCAPE lines, and every one says active=true (the spring
#     solver really ran between frames: High quality, not kinematic or over the battle budget),
#     and no cape node more than 5 cm under the floor (low=; run 221 hid every lying cape 0.5 m under it, L043),
#   - no skeleton-library move breaks a body (SBMOVE lines: joint range, stance foot sliding, limb through body),
#   - with the beat tour (SBBEAT-START): every contact's first hit cue within one frame at 60 steps per game second,
#   - player.log has no NullReferenceException / MissingReferenceException /
#     IndexOutOfRangeException whose message or stack trace is in Sigilbound code,
#   - the high-detail heroes' KTX2 maps loaded (SBPERF hd lines say "KTX2 maps", no
#     "KTX2 map not loaded" warning) and no LOD1 was refused by its mesh.
set -uo pipefail
DIR="${1:?usage: unity-smoke-check.sh DIR}"
SHOTS="$DIR/shots.log"; PLAYER="$DIR/player.log"
fail=0
bad() { echo "FAIL: $*"; fail=1; }

if [ ! -f "$SHOTS" ]; then
  bad "no shots.log (the tour never started)"
elif grep -q '^DONE ' "$SHOTS"; then
  echo "ok: $(grep '^DONE ' "$SHOTS" | tail -n 1)"
else
  bad "shots.log has no DONE line (the tour did not finish); last lines:"
  tail -n 15 "$SHOTS" | sed 's/^/    /'
fi
# Hang reports (ShotsMode watchdog, Core/StallWatch.cs, L045): "SBSTALL frames" = the main thread stopped (no new frame),
# "SBSTALL tour" = frames ran but the tour waited on something. They say where it stuck; a tour that still reached DONE
# only gets a warning (a long hitch on software GL), one that didn't already failed above.
if [ -f "$SHOTS" ] && grep -q '^SBSTALL ' "$SHOTS"; then
  echo "WARN: the tour stalled (watchdog lines from shots.log):"
  grep '^SBSTALL ' "$SHOTS" | head -n 10 | sed 's/^/    /'
  [ -s "$DIR/stacks.txt" ] && echo "    native thread stacks of the stalled player: $DIR/stacks.txt"
fi

if [ -f "$SHOTS" ]; then
  wants="battle titan"
  if grep -q '^scenes on' "$SHOTS"; then
    wants="$wants scene"
    n=$(grep -cE '^SBBUDGET scene-' "$SHOTS" || true)
    if [ "$n" -lt 47 ]; then bad "scene tour: only $n of 47 scene-* SBBUDGET lines"; else echo "ok: scene tour has $n stops"; fi
  fi
  for want in $wants; do
    lines=$(grep -E "^SBBUDGET ${want}-" "$SHOTS" || true)
    if [ -z "$lines" ]; then bad "no SBBUDGET ${want}-* line in shots.log"; continue; fi
    while IFS= read -r l; do
      n=$(sed -nE 's/.* skinned=([0-9]+).*/\1/p' <<<"$l")
      if [ -z "$n" ] || [ "$n" -le 0 ]; then bad "$l"; else echo "ok: $l"; fi
    done <<<"$lines"
  done
fi

if [ -f "$SHOTS" ]; then
  nb=$(grep -c '^SBBOUNDS ' "$SHOTS" || true)
  badb=$(grep -E '^SBBOUNDS .* BAD' "$SHOTS" || true)
  if [ "${nb:-0}" -eq 0 ]; then bad "no SBBOUNDS lines in shots.log (gallery pose check did not run)"
  elif [ -n "$badb" ]; then bad "gallery heroes with broken poses:"; sed 's/^/    /' <<<"$badb"
  else echo "ok: $nb gallery heroes have sane poses (SBBOUNDS)"; fi
  # The Titan's pose in its shots (build 190: limbs stretched into sheets): one SBBOUNDS titan-* line per Titan shot.
  nt=$(grep -c '^SBBOUNDS titan-' "$SHOTS" || true)
  if [ "${nt:-0}" -eq 0 ]; then bad "no SBBOUNDS titan-* lines in shots.log (Titan pose check did not run)"
  else echo "ok: $nt Titan shots pose-checked (SBBOUNDS titan-*; any BAD fails above)"; fi
fi

if [ -f "$SHOTS" ] && grep -q '^capes tour on' "$SHOTS"; then
  nc=$(grep -c '^SBCAPE ' "$SHOTS" || true)
  dead=$(grep -E '^SBCAPE ' "$SHOTS" | grep -v ' active=true' || true)
  if [ "${nc:-0}" -eq 0 ]; then bad "capes step ran but logged no SBCAPE lines"
  elif [ -n "$dead" ]; then bad "cape frames without a live spring solver:"; sed 's/^/    /' <<<"$dead"
  else echo "ok: $nc cape frames with the spring solver live (SBCAPE)"; fi
  sunk=$(grep -E '^SBCAPE ' "$SHOTS" | awk '{for(i=1;i<=NF;i++) if($i ~ /^low=/){v=substr($i,5); if (v+0 < -0.05) print}}' || true)
  if [ -n "$sunk" ]; then bad "cape frames with the cape under the floor (low < -0.05 m):"; sed 's/^/    /' <<<"$sunk"
  elif grep -qE '^SBCAPE .* low=' "$SHOTS"; then echo "ok: no cape under the floor (SBCAPE low=)"; fi
fi

# Per-move checks of the skeleton-library heroes (ShotsMode.MoveChecks, SKELETON_LIBRARY.md 7.6): any SBMOVE ... BAD
# line fails, unless "<hero> <clip>" is accepted in docs/sigilbound/art/move_baseline.txt (one per line, # comments).
if [ -f "$SHOTS" ] && grep -q '^SBMOVE-TOTAL' "$SHOTS"; then
  BASE="$(dirname "$0")/../docs/sigilbound/art/move_baseline.txt"
  badm=$(grep -E '^SBMOVE .* BAD' "$SHOTS" | while read -r _ hero clip rest; do
    if [ -f "$BASE" ] && grep -qxF "$hero $clip" <(sed 's/#.*//; s/[[:space:]]*$//' "$BASE"); then continue; fi
    echo "SBMOVE $hero $clip $rest"; done)
  if [ -n "$badm" ]; then bad "moves that break a body (SBMOVE BAD, not in move_baseline.txt):"; sed 's/^/    /' <<<"$badm"
  else echo "ok: $(grep '^SBMOVE-TOTAL' "$SHOTS" | tail -n 1)"; fi
fi

# Beat tour (ShotsMode.BeatTour, ANIMATION_STANDARD.md 1): the real game at a fixed 60 steps per game second. Every
# contact's first hit cue (sound, sparks, number, reaction) fires within one frame of the contact (2026-12-01: they
# waited out the hit-stop, 3-11 frames late in run 46596127243). A contact is paired with the first cue from the same
# attacker before its next contact; a contact with no cue (a hit fully absorbed by a shield) is skipped, but at least two
# contacts must pair.
if [ -f "$SHOTS" ] && grep -q '^SBBEAT-START' "$SHOTS"; then
  pairs=$(awk '$1=="SBBEAT" && $3=="contact" { who=$4; open[who]=$2; next }
               $1=="SBBEAT" && $3=="cue" { split($5, f, "="); w=f[2]; if (w in open) { print w, open[w], $2 - open[w]; delete open[w] } }' "$SHOTS")
  npair=$(grep -c . <<<"$pairs" || true)
  late=$(awk '$3 > 1 { print "cue " $3 " frames after " $1 "'"'"'s contact at frame " $2 }' <<<"$pairs")
  if [ -z "$pairs" ] || [ "${npair:-0}" -lt 2 ]; then bad "beat tour paired ${npair:-0} contacts with their cues (need 2 or more)"
  elif [ -n "$late" ]; then bad "hit cues late against their contact (SBBEAT, 60 frames per game second):"; sed 's/^/    /' <<<"$late"
  else echo "ok: $npair contacts, every hit cue within one frame (SBBEAT)"; fi
fi

if [ ! -f "$PLAYER" ]; then
  bad "no player.log"
else
  # An exception block is the "XxxException: ..." line plus the stack trace under it, up to the
  # blank line Unity writes after each log entry (at most 40 lines).
  hits=$(awk '
    function flush() { if (blk != "" && blk ~ /Sigilbound/) { print blk; print "" } blk = ""; inblk = 0 }
    !/^[ \t]/ && /(NullReference|MissingReference|IndexOutOfRange)Exception/ { flush(); blk = $0; inblk = 1; n = 1; next }
    inblk && /^[ \t]*$/ { flush(); next }
    inblk && n < 40 { blk = blk "\n" $0; n++; next }
    inblk { flush() }
    END { flush() }' "$PLAYER")
  if [ -n "$hits" ]; then
    bad "exceptions from Sigilbound code in player.log ($(grep -E '(NullReference|MissingReference|IndexOutOfRange)Exception' <<<"$hits" | grep -cv '^[[:space:]]') blocks; first ones below)"
    head -n 40 <<<"$hits" | sed 's/^/    /'
  else
    echo "ok: no Null/MissingReference or IndexOutOfRange exceptions from Sigilbound code in player.log"
  fi
fi

if [ -f "$PLAYER" ]; then
  ktx=$(grep -c 'SBPERF hd .*KTX2 maps' "$PLAYER" || true)
  jpg=$(grep -c 'SBPERF hd .*JPEG maps' "$PLAYER" || true)
  nok=$(grep -cE 'Sigilbound: KTX2 (map not loaded|transcoding failed)' "$PLAYER" || true)
  lodbad=$(grep -cE "Sigilbound: LOD1 of .*(doesn't match|not built|unreadable|no bind poses)" "$PLAYER" || true)
  lod=$(grep -c 'SBPERF hd .*LOD1 ' "$PLAYER" || true)
  if [ "$nok" -gt 0 ] || { [ "$jpg" -gt 0 ] && [ "$ktx" -eq 0 ]; }; then
    bad "hero KTX2 maps: $ktx loaded as KTX2, $jpg as JPEG, $nok load warnings"; grep -m 3 -E 'Sigilbound: KTX2' "$PLAYER" | sed 's/^/    /'
  else echo "ok: $ktx high-detail loads used KTX2 maps ($jpg JPEG)"; fi
  if [ "$lodbad" -gt 0 ]; then bad "hero LOD1: $lodbad refused"; grep -m 3 -E 'Sigilbound: LOD1 of' "$PLAYER" | sed 's/^/    /'
  else echo "ok: $lod high-detail loads used a LOD1 mesh, none refused"; fi
fi

# The tour pins the game tier (L076): without it, Auto dropped the CI runner to Low while SBBUDGET said "Ultra".
if [ -f "$SHOTS" ]; then
  pin=$(grep -m 1 -E "^SBTIER [A-Za-z]+ pinned \(main tour" "$SHOTS" || true)
  if [ -z "$pin" ]; then bad "the main tour did not pin the game tier (no \"SBTIER <tier> pinned (main tour\" line)"
  else echo "ok: $pin"; grep -m 1 -E "^SBBUDGET battle-mid " "$SHOTS" | sed -E "s/^(SBBUDGET battle-mid tier=[A-Za-z?]+ unity=[A-Za-z]+ ui=[a-z]+).*/ok: \1/" || true; fi
fi

# Name plates (PLAN step 137, L068/L083): printed, not a gate yet.
if [ -f "$SHOTS" ] && grep -q "^SBPLATES " "$SHOTS"; then grep "^SBPLATES " "$SHOTS" | sed "s/^/info: /"; fi

# Missing-material magenta (L101): run 46666532958 passed with 1530 of 1544 shots showing a magenta ground and sky.
# A shot over 25% magenta fails; without jpeg-js/pngjs (NODE_PATH or unity/Tools~/models/node_modules) it is skipped.
if command -v node > /dev/null; then
  mag=$(node tools/shot-magenta.mjs "$DIR" 2>&1); rc=$?
  echo "$mag" | grep "^bad: [^0-9]" | sed "s/^/  /" || true
  if [ "$rc" -eq 1 ]; then bad "$(echo "$mag" | tail -n 1 | sed "s/^bad: //") - a missing or destroyed material (L101)"
  else echo "$mag" | tail -n 1; fi
fi

if [ "$fail" -eq 0 ]; then echo "SMOKE PASSED"; else echo "SMOKE FAILED"; fi
exit "$fail"
