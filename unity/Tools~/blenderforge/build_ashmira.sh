#!/usr/bin/env bash
# Rebuilds Ashmira Emberseed's shipped HD model from the raw TRELLIS parts (docs/sigilbound/art/concepts_new/ashmira).
#   bash build_ashmira.sh ../artgen/sources/ashmira   (that folder holds ashmira_body_hq.glb, ashmira_cape.glb, ashmira_pomegranate.glb,
#                                          ashmira_blade.glb; run from unity/Tools~/blenderforge)
# Steps: i3d_prep -> i3d_rig (BATCH["ashmira"]) -> accessory_attach (cape chain, pomegranate form1 + seed-blade form2 on
# swap bones, procedural tail chain) -> compress-hd -> compress-textures -> heroes_hd -> bake-maps -> face-rig.
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }   # Windows Python needs C:/ paths, not /c/
P="$(wp "$(cd "$1" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"
PY="$HERE/bpyenv/bin/python"; [ -x "$PY" ] || PY="$HERE/bpyenv/Scripts/python.exe"
W="$(wp "${2:-$(mktemp -d)}")"; rm -rf "$W"; mkdir -p "$W/prep" "$W/rig" "$W/acc"   # work dir outside the repo
"$PY" "$HERE/i3d_prep.py" -- "$P/ashmira_body_hq.glb" ashmira "$W/prep" | grep '^\[prep\]'
"$PY" "$HERE/i3d_rig.py" -- --hero ashmira --clean "$W/prep/ashmira_clean.blend" --out "$W/rig" | grep '^\[i3d\]'
"$PY" "$HERE/accessory_attach.py" -- "$W/rig/SB_Hero_ashmira_HD.glb" "$W/acc" ashmira \
  "$P/ashmira_cape.glb:back:chain" "$P/ashmira_pomegranate.glb:hand_r:form1" "$P/ashmira_blade.glb:hand_r:form2" \
  --size ashmira_pomegranate=0.14 --grip ashmira_pomegranate=0.5 --size ashmira_blade=0.62 --grip ashmira_blade=0.12 \
  --tris ashmira_pomegranate=1000 --tris ashmira_blade=1800 --hem 0.25 --tail 170,38,44 | grep '^\[acc\]'
cd "$HERE/../models"
node compress-hd.mjs "$W/acc" | tail -1
"$PY" "$HERE/lift_dark.py" "$W/acc/SB_Hero_ashmira_HD_albedo.jpg"   # L104: no near-black suit texels
"$PY" compress-textures.py "$W/acc" | tail -1
cp "$W/acc/SB_Hero_ashmira_HD.glb" "$W/acc/SB_Hero_ashmira_HD_albedo.jpg" heroes_hd/
rm -f heroes_hd/SB_Hero_ashmira_HD_normal.jpg heroes_hd/SB_Hero_ashmira_HD_ao.jpg
node bake-maps.mjs ashmira | tail -1
node face-rig.mjs ashmira | tail -1
"$PY" "$HERE/paint_glow_mask.py" -- "$HERE/../models/heroes_hd/SB_Hero_ashmira_HD.glb" "$HERE/../models/heroes_hd/SB_Hero_ashmira_HD_glow.png" | grep "^\[glow\]"   # form 2 horn + hem glow mask
