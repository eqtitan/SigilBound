#!/usr/bin/env bash
# Ashmira's fuller figure, bare hands and long hair, gray at the roots and golden blonde at the tips (owner, 2027-01-01), on her two finished models: runs after build_ashmira_rebuild.sh.
# She wears no cape (owner, 2027-01-01): hair_long.py --no-cape; her cloak is in the models before that commit.
#   bash build_ashmira_hair.sh      SB_PY = a python with numpy, scipy and pillow; about a minute, $0; then: node prepare-models.mjs
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; M="$HERE/../models"; PY="${SB_PY:-python3}"; L="$HERE/hand/ashmira/hair_long.py"; W="$(mktemp -d)"
cu="$M/heroes_cu/SB_Hero_ashmira_CU"; hd="$M/heroes_hd/SB_Hero_ashmira_HD"
# her fuller figure and bare hands first (owner, 2027-01-01): her front locks lie on her chest. figure.py marks the model and ends with 3 when it is already done
fig(){ local src="$1" pre="$2" out="$3" rc=0; shift 3; "$PY" "$HERE/hand/ashmira/figure.py" "$src" "$out" "$@" || rc=$?
  if [ $rc = 0 ]; then "$PY" "$HERE/hand/ashmira/figure.py" --paint "$pre" "$src"; elif [ $rc = 3 ]; then cp "$src" "$out"; else exit $rc; fi; }
fig "$cu.glb.gz" "$cu" "$W/cu0.glb.gz"; fig "$hd.glb" "$hd" "$W/hd0.glb" --battle
"$PY" "$L" "$W/cu0.glb.gz" "$W/cu.glb" --no-cape "$@"; "$PY" "$L" "$W/hd0.glb" "$W/hd.glb" --battle --no-cape "$@"
(cd "$M" && node quantize-glb.mjs "$W/cu.glb" "$cu.glb" 10 14 && node quantize-glb.mjs "$W/hd.glb" "$hd.glb" 10 13 && node zero-normals.mjs --fix "$cu.glb" "$hd.glb")
gzip -9 -n -f "$cu.glb"; "$PY" "$L" --paint "${cu}_albedo.jpg" 94; "$PY" "$L" --paint "${hd}_albedo.jpg" 88; rm -rf "$W"
