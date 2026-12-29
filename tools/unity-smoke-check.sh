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
#   - every budget line is within its tier's limits (no SBOVER in any shots.log under DIR) and the main tour logged
#     its SBBUDGETS summary (Core/PerfBudgets.cs, docs/sigilbound/standards/PERF_BUDGETS.md)
#   - every gallery hero's pose is sane: shots.log has SBBOUNDS lines and none says BAD (a body flung
#     into the sky or smeared into a sheet still counts as a "real model" with skinned>0; build 180),
#   - with the capes step (shots.log says "capes tour on"): SBCAPE lines, and every one says active=true (the spring
#     solver really ran between frames: High quality, not kinematic or over the battle budget),
#     and no cape node more than 5 cm under the floor (low=; run 221 hid every lying cape 0.5 m under it, L043),
#   - no skeleton-library move breaks a body (SBMOVE lines: joint range, stance foot sliding, limb through body),
#     beyond the accepted cm in move_baseline.txt,
#   - with the clip check (shots.log says "clip check tour on"): no clip-check hero tears past its accepted line
#     (SBTEAR-HERO vs docs/sigilbound/art/tear_baseline.txt, PLAN step 136),
#   - with the beat tour (SBBEAT-START): every contact's first hit cue within one frame at 60 steps per game second, no
#     action over its hit-stop cap, and (with its later segments) basic strikes, a counter, Solenne and the Titan covered,
#   - player.log has no NullReferenceException / MissingReferenceException /
#     IndexOutOfRangeException whose message or stack trace is in Sigilbound code,
#   - the high-detail heroes' KTX2 maps loaded (SBPERF hd lines say "KTX2 maps", no
#     "KTX2 map not loaded" warning) and no LOD1 was refused by its mesh.
# A proof tour (-sbShotsProof, CI task=proof; shots.log says "proof tour on") is judged on what it shot: DONE, the
# battle-mid SBBUDGET line, the pose (SBBOUNDS) of the proof's heroes, their tear lines (SBTEAR-HERO), exceptions, KTX2 and
# LOD1, the pinned tier and magenta. It has no Titan fight, so the titan-* lines are not asked for. It is not the full
# smoke gate: a stage candidate and every main build run the whole tour.
# Half tours (-sbShotsHalf=screens|motion, shots.log says "SBHALF <half>"; CI runs them side by side, L235): the screens
# half is asked for what the whole tour's first part logs (battle and Titan SBBUDGET, gallery and Titan SBBOUNDS); the
# motion half is asked for its passes instead, and each must be there: the beat tour (SBBEAT-START), the move checks
# (SBMOVE-TOTAL), the capes (capes tour on) and the clip check (clip check tour on). A pass that silently did not run
# would otherwise look like a pass. Both halves: DONE, exceptions, KTX2 and LOD1, the pinned tier, magenta.
#   tools/unity-smoke-check.sh DIR layout: the battle layout tour (-sbShotsLayout, the owner's S26+ 2000x923, phone UI
#   scale; Core/BattleLine.cs LayoutRules) instead: DONE, at least 6 battle SBLAYOUT lines, and none says BROKEN (a bar on
#   a body or another bar, a unit at the sides or top, an orphan number, a number on a bar, a hero under 20% of the height).
set -uo pipefail
DIR="${1:?usage: unity-smoke-check.sh DIR [layout]}"
SHOTS="$DIR/shots.log"; PLAYER="$DIR/player.log"
fail=0
bad() { echo "FAIL: $*"; fail=1; }

if [ "${2:-}" = layout ]; then
  if [ ! -f "$SHOTS" ] || ! grep -q '^DONE ' "$SHOTS"; then
    bad "battle layout tour did not reach DONE; last lines:"; tail -n 15 "$SHOTS" 2>/dev/null | sed 's/^/    /'
  fi
  n=$(grep -c '^SBLAYOUT .* inProgress=True .*bars=' "$SHOTS" 2>/dev/null || true)
  grep '^SBLAYOUT ' "$SHOTS" 2>/dev/null | sed 's/^/    /'
  [ "${n:-0}" -ge 6 ] || bad "battle layout tour: only ${n:-0} battle SBLAYOUT lines (want 6+)"
  if grep -q '^SBLAYOUT .* inProgress=True .*BROKEN' "$SHOTS" 2>/dev/null; then
    bad "battle layout rules broken in a real build (BattleLineTests checks the same rules offline):"
    grep '^SBLAYOUT .* inProgress=True .*BROKEN' "$SHOTS" | sed 's/^/    /'
  fi
  # Effects round 5: a staged ground circle the floor can't be seen through (SBFX floor ... SOLID: ShotsMode FloorStats).
  if grep -q '^SBFX floor .* SOLID' "$SHOTS" 2>/dev/null; then
    bad "a staged ground effect hides the floor (a solid disc; Core BattleFx.FloorSolid):"; grep '^SBFX floor ' "$SHOTS" | sed 's/^/    /'
  fi
  if grep -E -q '(NullReferenceException|MissingReferenceException|IndexOutOfRangeException).*' "$PLAYER" 2>/dev/null && grep -E -A3 '(NullReferenceException|MissingReferenceException|IndexOutOfRangeException)' "$PLAYER" | grep -q 'Sigilbound'; then
    bad "an exception in Sigilbound code during the battle layout tour:"; grep -E -A3 '(NullReferenceException|MissingReferenceException|IndexOutOfRangeException)' "$PLAYER" | head -n 12 | sed 's/^/    /'
  fi
  [ $fail -eq 0 ] && echo "ok: battle layout tour ($n battle shots, no broken rule)"
  exit $fail
fi

proof=0
if [ -f "$SHOTS" ] && grep -q '^proof tour on' "$SHOTS"; then proof=1; echo "proof tour: judged on the short tour's own checks ($(grep -m 1 '^SBPROOF ' "$SHOTS"))"; fi

half=whole
if [ -f "$SHOTS" ]; then h=$(grep -m 1 '^SBHALF ' "$SHOTS" | awk '{print $2}'); case "$h" in screens|motion) half=$h; echo "half tour: $half";; esac; fi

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
  wants="battle titan"; [ "$proof" = 1 ] && wants="battle"; [ "$half" = motion ] && wants=""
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

# Performance budgets (Core/PerfBudgets.cs, docs/sigilbound/standards/PERF_BUDGETS.md): the tour checks every SBBUDGET,
# SBLIFE and SBFRAMECOST line against its game tier's limits and logs "SBOVER <why>" for each one broken. Any SBOVER in
# this tour or the sub-tours stored under it (phone, matrix, perf, night...) fails the build; the main tour must say how
# many lines it checked (SBBUDGETS), so the gate cannot vanish unnoticed.
if [ -f "$SHOTS" ]; then
  sum=$(grep -m 1 '^SBBUDGETS ' "$SHOTS" || true)
  if [ -z "$sum" ]; then bad "no SBBUDGETS line in shots.log (the performance budget check did not run)"
  else echo "ok: $sum"; fi
  over=$(find "$DIR" -name shots.log -exec grep -H '^SBOVER ' {} + 2>/dev/null || true)
  if [ -n "$over" ]; then bad "over the performance budget (PERF_BUDGETS.md):"; head -n 20 <<<"$over" | sed 's/^/    /'
  else echo "ok: no shot over its tier's performance budget (SBOVER)"; fi
fi

if [ "$half" = motion ]; then
  # The motion half has no gallery and no Titan fight; its passes must all have run. CI runs it as two parts side by side
  # (-sbMotionPart; shots.log says "SBMOTIONPART 1|2"): part 1 must have the beat tour and the move checks, part 2 the capes
  # and the clip check. Without a part (SBMOTIONPART 0, or an older build with no such line) all four.
  mpart=$(grep -m 1 '^SBMOTIONPART ' "$SHOTS" 2>/dev/null | awk '{print $2}'); mpart=${mpart:-0}
  echo "motion part: $mpart (0 = every pass)"; grep '^SBPASS ' "$SHOTS" 2>/dev/null | sed 's/^/info: /' || true
  for want in "SBBEAT-START:the beat tour" "SBMOVE-TOTAL:the move checks" "capes tour on:the cape tour" "clip check tour on:the clip check"; do
    case "$mpart:${want%%:*}" in 1:capes*|1:clip*|2:SBBEAT*|2:SBMOVE*) echo "ok: ${want#*:} is the other motion part's"; continue;; esac
    if grep -q "^${want%%:*}" "$SHOTS" 2>/dev/null; then echo "ok: ${want#*:} ran"; else bad "the motion half did not run ${want#*:} (no \"${want%%:*}\" line in shots.log)"; fi
  done
elif [ -f "$SHOTS" ]; then
  nb=$(grep -c '^SBBOUNDS ' "$SHOTS" || true)
  badb=$(grep -E '^SBBOUNDS .* BAD' "$SHOTS" || true)
  if [ "${nb:-0}" -eq 0 ] && [ "$proof" = 1 ] && grep -q '^SBPROOF heroes=0:' "$SHOTS"; then echo "ok: the proof named no heroes, so no pose check"
  elif [ "${nb:-0}" -eq 0 ]; then bad "no SBBOUNDS lines in shots.log (gallery pose check did not run)"
  elif [ -n "$badb" ]; then bad "gallery heroes with broken poses:"; sed 's/^/    /' <<<"$badb"
  else echo "ok: $nb gallery heroes have sane poses (SBBOUNDS)"; fi
  # The Titan's pose in its shots (build 190: limbs stretched into sheets): one SBBOUNDS titan-* line per Titan shot.
  nt=$(grep -c '^SBBOUNDS titan-' "$SHOTS" || true)
  if [ "$proof" = 1 ]; then echo "ok: no Titan fight in a proof tour"
  elif [ "${nt:-0}" -eq 0 ]; then bad "no SBBOUNDS titan-* lines in shots.log (Titan pose check did not run)"
  else echo "ok: $nt Titan shots pose-checked (SBBOUNDS titan-*; any BAD fails above)"; fi
fi

# The same hero loaded six times stands at the same height (L377): SBHEIGHT root and pelvis within 2 mm over a hero's loads.
if [ -f "$SHOTS" ] && grep -q '^load heights on' "$SHOTS"; then
  hts=$(grep '^SBHEIGHT ' "$SHOTS" | awk '{n[$2]++; for(i=3;i<=NF;i++){split($i,a,"="); if(a[1]!="root"&&a[1]!="pelvis")continue; k=$2" "a[1]; v=a[2]+0
      if(!(k in lo)||v<lo[k])lo[k]=v; if(!(k in hi)||v>hi[k])hi[k]=v}}
    END{for(k in lo) if(hi[k]-lo[k]>0.002) printf "BAD %s from %.4f to %.4f m\n",k,lo[k],hi[k]; h=0; for(x in n){h++; if(n[x]<6) printf "BAD %s only %d loads\n",x,n[x]}; if(h<2) printf "BAD only %d heroes measured\n",h}' || true)
  if [ -n "$hts" ]; then bad "a hero loads at a different height from one load to the next (SBHEIGHT):"; sed 's/^/    /' <<<"$hts"
  else echo "ok: heroes load at the same height every time (SBHEIGHT)"; fi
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
# line fails, unless "<hero> <clip> <accepted cm>" is in docs/sigilbound/art/move_baseline.txt (# comments) and the
# failing measure (intersect= for "limb through body", slide= for "foot sliding") is within 0.3 cm of the accepted cm
# (R42: accepting a clip by name let a growing overlap pass).
if [ -f "$SHOTS" ] && grep -q '^SBMOVE-TOTAL' "$SHOTS"; then
  BASE="$(dirname "$0")/../docs/sigilbound/art/move_baseline.txt"
  badm=$(grep -E '^SBMOVE .* BAD' "$SHOTS" | while read -r _ hero clip rest; do
    acc=$( [ -f "$BASE" ] && sed 's/#.*//' "$BASE" | awk -v h="$hero" -v c="$clip" '$1==h && $2==c {print $3; exit}' )
    if [ -n "$acc" ]; then
      got=$(awk -v r="$rest" 'BEGIN{ m=0; n=split(r, f, " ");
        for (i=1;i<=n;i++) { if (f[i] ~ /^intersect=/ && r ~ /limb through body/) { v=substr(f[i],11)+0; if (v>m) m=v }
                             if (f[i] ~ /^slide=/ && r ~ /foot sliding/) { v=substr(f[i],7)+0; if (v>m) m=v } }
        print m }')
      if awk -v g="$got" -v a="$acc" 'BEGIN{ exit !(g <= a + 0.3) }'; then continue; fi
      echo "SBMOVE $hero $clip $rest (accepted ${acc} cm)"; continue
    fi
    echo "SBMOVE $hero $clip $rest"; done)
  if [ -n "$badm" ]; then bad "moves that break a body (SBMOVE BAD, not in move_baseline.txt or past its accepted cm):"; sed 's/^/    /' <<<"$badm"
  else echo "ok: $(grep '^SBMOVE-TOTAL' "$SHOTS" | tail -n 1)"; fi
fi

# Beat tour (ShotsMode.BeatTour, ANIMATION_STANDARD.md 1): the real game at a fixed 60 steps per game second. Every
# contact's first hit cue (sound, sparks, number, reaction) fires within one frame of the contact (2026-12-01: they
# waited out the hit-stop, 3-11 frames late in run 46596127243). A contact is paired with the first cue from the same
# attacker before its next contact; a contact with no cue (a hit fully absorbed by a shield) is skipped, but at least two
# contacts must pair. Pairs never cross a segment (SBBEAT-START). Since 2026-12-04 (motion audit):
#   - no action holds more hit-stop than its cap (SBBEAT action stop=<s> cap=<s>; MECHANICS.md 4.1, 0.25 s at 1x);
#   - when the tour has its later segments: beats-basics shows at least two basic strikes, a counter and Solenne's strike,
#     and beats-titan at least one of the Titan's blows (any contact by a unit outside the segment's team).
if [ -f "$SHOTS" ] && grep -q '^SBBEAT-START' "$SHOTS"; then
  pairs=$(awk '$1=="SBBEAT-START" { delete open; next }
               $1=="SBBEAT" && $3=="contact" { who=$4; open[who]=$2; next }
               $1=="SBBEAT" && $3=="cue" { split($5, f, "="); w=f[2]; if (w in open) { print w, open[w], $2 - open[w]; delete open[w] } }' "$SHOTS")
  npair=$(grep -c . <<<"$pairs" || true)
  late=$(awk '$3 > 1 || $3 < 0 { print "cue " $3 " frames after " $1 "'"'"'s contact at frame " $2 }' <<<"$pairs")
  if [ -z "$pairs" ] || [ "${npair:-0}" -lt 2 ]; then bad "beat tour paired ${npair:-0} contacts with their cues (need 2 or more)"
  elif [ -n "$late" ]; then bad "hit cues late against their contact (SBBEAT, 60 frames per game second):"; sed 's/^/    /' <<<"$late"
  else echo "ok: $npair contacts, every hit cue within one frame (SBBEAT)"; fi
  over=$(awk '$1=="SBBEAT" && $3=="action" { split($5, a, "="); split($6, c, "="); if (a[2] + 0 > c[2] + 0.0005) print $4 " held " a[2] " s, cap " c[2] " s (frame " $2 ")" }' "$SHOTS")
  nact=$(grep -c '^SBBEAT [0-9]* action ' "$SHOTS" || true)
  if [ -n "$over" ]; then bad "actions over the hit-stop cap (SBBEAT action):"; sed 's/^/    /' <<<"$over"
  else echo "ok: ${nact:-0} actions within the hit-stop cap (SBBEAT action)"; fi
  if grep -q '^SBBEAT-START beats-basics' "$SHOTS"; then
    cov=$(awk '$1=="SBBEAT-START" { seg=$2; split($5, t, "="); delete team; n=split(t[2], m, ","); for (i=1;i<=n;i++) team[m[i]]=1; next }
               $1=="SBBEAT" && $3=="contact" && seg=="beats-basics" { if ($5=="clip=counter") ctr++; else if ($7=="ult=0") basic++; if ($4=="solenne") sol++ }
               $1=="SBBEAT" && $3=="contact" && seg=="beats-titan" && !($4 in team) { tit++ }
               END { printf "%d %d %d %d", basic, ctr, sol, tit }' "$SHOTS")
    read -r nbasic nctr nsol ntit <<<"$cov"
    if [ "${nbasic:-0}" -lt 2 ] || [ "${nctr:-0}" -lt 1 ] || [ "${nsol:-0}" -lt 1 ] || [ "${ntit:-0}" -lt 1 ]; then
      bad "beat tour coverage: basic strikes ${nbasic:-0} (need 2), counters ${nctr:-0} (1), Solenne ${nsol:-0} (1), Titan blows ${ntit:-0} (1)"
    else echo "ok: beat tour covers $nbasic basic strikes, $nctr counters, Solenne ($nsol) and $ntit Titan blows"; fi
  fi
fi

# Tear detector (PLAN step 136, Core/Rig/TearCheck.cs): each clip-check hero's SBTEAR-HERO line (the worst frame of each
# measure) against its accepted line in docs/sigilbound/art/tear_baseline.txt (no line = zeros), with TearCheck.Over's
# margins: area x1.25 + 50 cm2, loose/still/float + 8 vertices, sunk + 25 % (was 10: build-to-build noise, L218), holes x1.1 + 20 cm. A hero whose model did
# not load or had no readable mesh logs "- BAD" and fails too.
if [ -f "$SHOTS" ] && grep -q '^clip check tour on' "$SHOTS"; then
  TB="$(dirname "$0")/../docs/sigilbound/art/tear_baseline.txt"
  nt=$(grep -c '^SBTEAR-HERO ' "$SHOTS" || true)
  if [ "${nt:-0}" -eq 0 ]; then
    if grep -qE '^clipcheck [a-z_]+: [0-9]+ clips' "$SHOTS"; then bad "the clip check measured heroes but logged no SBTEAR-HERO lines"
    else echo "ok: clip check had no heroes to measure ($(grep '^SBCLIPTOUR' "$SHOTS" | tail -n 1))"; fi
  else
    overs=$(grep '^SBTEAR-HERO ' "$SHOTS" | awk -v tb="$TB" '
      BEGIN { while ((getline line < tb) > 0) { sub(/#.*/, "", line); n = split(line, f, " "); if (n < 2) continue;
                for (i = 2; i <= n; i++) { split(f[i], kv, "="); B[f[1], kv[1]] = kv[2] + 0 } } }
      $3 == "-" { print; next }
      { id = $2; delete M; for (i = 3; i <= NF; i++) { split($i, kv, "="); M[kv[1]] = kv[2] + 0 }
        why = ""
        if (M["area"]  > B[id, "area"] * 1.25 + 50)  why = why sprintf(" area %d>%d", M["area"], B[id, "area"])
        if (M["loose"] > B[id, "loose"] + 8)         why = why sprintf(" loose %d>%d", M["loose"], B[id, "loose"])
        if (M["still"] > B[id, "still"] + 8)         why = why sprintf(" still %d>%d", M["still"], B[id, "still"])
        if (M["sunk"]  > B[id, "sunk"] + 25)         why = why sprintf(" sunk %d>%d", M["sunk"], B[id, "sunk"])
        if (M["float"] > B[id, "float"] + 8)         why = why sprintf(" float %d>%d", M["float"], B[id, "float"])
        if (M["holes"] > B[id, "holes"] * 1.1 + 20)  why = why sprintf(" holes %d>%d", M["holes"], B[id, "holes"])
        if (why != "") print $0 " OVER" why }')
    if [ -n "$overs" ]; then bad "heroes past their accepted tear line (SBTEAR-HERO vs tear_baseline.txt; look at the frames, fix or accept):"; sed 's/^/    /' <<<"$overs"
    else echo "ok: $nt clip-check heroes within their accepted tear lines (SBTEAR-HERO)"; fi
  fi
  # Laid props (Client/PropDropLayer.cs): SBPROP compares the hand as the rule laid it with the hand as drawn. MOVED means a later
  # layer moved the body, so every other number on the line describes a pose nobody sees (Brega's hammer logged flat on the floor
  # while the ground clamp drew it 0.35 m up, proof 47982472676).
  moved=$(grep '^SBPROP ' "$SHOTS" | grep 'MOVED=' || true)
  if [ -n "$moved" ]; then bad "a laid prop was moved after the prop rule (SBPROP MOVED=, logged pose is not the drawn one):"; head -n 6 <<<"$moved" | sed 's/^/    /'
  fi
  # only the last two frames of a clip (4 and 5): in frame 3 the hero is still coming down and the weapon with them (Fennick)
  off=$(grep -E '^SBPROP [^ ]+ [^ ]+ [45] ' "$SHOTS" | grep 'OFFFLOOR' || true)
  if [ -n "$off" ]; then bad "a lying hero's prop hangs off the floor (SBPROP OFFFLOOR, propLow= is the drawn prop's lowest point in metres):"; head -n 6 <<<"$off" | sed 's/^/    /'; fi
  if [ -z "$moved$off" ] && grep -q '^SBPROP ' "$SHOTS"; then echo "ok: laid props are drawn where the rule put them, on the floor (SBPROP)"; fi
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

# Effects round 7: a ground effect that hides the floor round a unit in a campaign scene shot (SBFX floor <scene> ... SOLID:
# ShotsMode SceneFloor, the same frame with and without the flat decals).
if [ -f "$SHOTS" ] && grep -q '^SBFX floor .* SOLID' "$SHOTS"; then
  bad "a ground effect hides the floor in a scene shot (a solid disc; Core BattleFx.FloorSolid):"; grep '^SBFX floor .* SOLID' "$SHOTS" | sed 's/^/    /'
fi

# L412: a staged ground effect whose rim does not stand out from the floor next to it (SBFX floor fx-skill-*-staged
# ... rimDelta=<v> rings=<n>: ShotsMode RingRim, per ring drawn, under Core BattleFx.RimMin). Printed (FAINT?) while
# BattleFx.RimGate is off; a FAINT line (gate on) fails.
if [ -f "$SHOTS" ] && grep -q '^SBFX floor .* FAINT$' "$SHOTS"; then
  bad "a staged ground effect is too faint to read (rimDelta under BattleFx.RimMin):"; grep '^SBFX floor .* FAINT$' "$SHOTS" | sed 's/^/    /'
fi
if [ -f "$SHOTS" ] && grep -q '^SBFX floor .* FAINT?$' "$SHOTS"; then grep '^SBFX floor .* FAINT?$' "$SHOTS" | sed "s/^/info: /"; fi

# Name plates (PLAN step 137, L068/L083): printed, not a gate yet.
if [ -f "$SHOTS" ] && grep -q "^SBPLATES " "$SHOTS"; then grep "^SBPLATES " "$SHOTS" | sed "s/^/info: /"; fi

# Missing-material magenta (L101): run 46666532958 passed with 1530 of 1544 shots showing a magenta ground and sky.
# A shot over 25% magenta fails; without jpeg-js/pngjs (NODE_PATH or unity/Tools~/models/node_modules) it is skipped.
if command -v node > /dev/null; then
  mag=$(node tools/shot-magenta.mjs "$DIR" 2>&1); rc=$?
  echo "$mag" | grep "^bad: [^0-9]" | sed "s/^/  /" || true
  if [ "$rc" -eq 1 ]; then bad "$(echo "$mag" | tail -n 1 | sed "s/^bad: //") - a missing or destroyed material (L101), or a shader writing infinite light (L538)"
  else echo "$mag" | tail -n 1; fi
fi

# The arena floor against the field in the real frame (review A2, L431): ShotsMode.FloorSeam reads the screen just inside and
# just outside the floor's ragged outline in three pictures of one frame: floor on, floor on again (the A/A noise) and floor
# hidden (the baseline: main's ground under the same camera and lights, L433, L435), and logs "SBFLOOR <shot> ... base dL= dHue= gap dL= dHue= n=", BROKEN when the floor moves
# the edge's luma ratio by more than 6% or its chromaticity by more than 3 points beyond the baseline ("exempt forge": the A1
# forge floor differs by design; UNRELIABLE when the A/A noise reaches half a threshold, listed below, never passed silently).
# Each side is the mean of its middle half (a median jumped between the dark colour steps, L441); outside points that a
# pebble or its shadow covers are skipped (skip=), and more than a third of them skipped is BROKEN too.
# Any BROKEN line fails the proof and the smoke gate.
floorseam=$(find "$DIR" -name shots.log -exec grep -h '^SBFLOOR .* dL=' {} + 2>/dev/null || true)
if [ -n "$floorseam" ]; then
  if echo "$floorseam" | grep -q ' BROKEN$'; then bad "the arena floor reads as a disc against the field (SBFLOOR BROKEN):"; echo "$floorseam" | grep ' BROKEN$' | sed 's/^/    /'
  else echo "ok: arena floor matches the field at its edge in $(echo "$floorseam" | wc -l | tr -d ' ') shots (SBFLOOR)"; fi
  if echo "$floorseam" | grep -q ' UNRELIABLE$'; then echo "note: arena floor seam not measurable (A/A noise at or over half the threshold; neither passed nor failed, L435):"; echo "$floorseam" | grep ' UNRELIABLE$' | sed 's/^/    /'; fi
fi

# Scene-stop budgets must come from a fully visible frame: SBFLOOR hides the units for its three renders, and a budget line
# taken in that window logs skinned=0 and the extra renders' draws (L443).
nounits=$(find "$DIR" -name shots.log -exec grep -h '^SBBUDGET scene-[0-9]' {} + 2>/dev/null | grep ' skinned=0 ' || true)
if [ -n "$nounits" ]; then bad "scene budget lines with no units on screen (measured inside the SBFLOOR renders?):"; echo "$nounits" | sed 's/^/    /'; fi

if [ "$proof" = 1 ]; then echo "(proof tour: the short tour, not the full smoke gate)"; fi
if [ "$fail" -eq 0 ]; then echo "SMOKE PASSED"; else echo "SMOKE FAILED"; fi
exit "$fail"
