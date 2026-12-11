#!/usr/bin/env bash
# Magister Fabian Orrery, the steps after build_fabian.sh (regen worker A, 2026-12-11): ship the built hero into heroes_hd.
#   bash build_fabian_post.sh SOURCES_DIR WORK_DIR      (WORK_DIR = the one build_fabian.sh wrote)
# The orrery's ball is painted warm gold and glows, as in the portrait (the generator left it grey).
set -euo pipefail
wp() { cygpath -m "$1" 2>/dev/null || echo "$1"; }
W="$(wp "$(cd "$2" && pwd)")"; HERE="$(wp "$(cd "$(dirname "$0")" && pwd)")"; M="$HERE/../models"
PY="${SB_BPY:-$HERE/bpyenv/Scripts/python.exe}"; [ -x "$PY" ] || PY="$HERE/bpyenv/bin/python"
SYS_PY="${SYS_PY:-py}"; command -v "$SYS_PY" >/dev/null || SYS_PY=python3   # PIL + numpy
cd "$M"; G=heroes_hd/SB_Hero_fabian_HD; H=${G}_albedo.jpg
rm -rf "$W/ship"; mkdir -p "$W/ship"; cp "$W/final/SB_Hero_fabian_HD.glb" "$W/final/SB_Hero_fabian_HD_albedo.jpg" "$W/ship/"
"$PY" ../blenderforge/lift_dark.py "$W/ship/SB_Hero_fabian_HD_albedo.jpg" 2>&1 | tail -1
"$PY" compress-textures.py "$W/ship" 2>&1 | tail -1
rm -f ${G}*; cp "$W/ship/SB_Hero_fabian_HD.glb" "$W/ship/SB_Hero_fabian_HD_albedo.jpg" heroes_hd/
node bake-maps.mjs fabian 2>&1 | tail -1
"$PY" ../blenderforge/coat_flecks.py -- ${G}.glb "$H" "$H" --z 1.17,1.52 --near 0.07 --colour 60,74,100 2>&1 | grep flecks
# the ball: faces within 9 cm of the orrery's middle
C=$("$PY" - ${G}.glb <<'PYEOF' | grep '^BOX' | cut -d' ' -f2
import bpy, sys
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=sys.argv[-1])
o = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.polygons)); g = o.vertex_groups["acc_orrery"].index
P = [v.co for v in o.data.vertices if any(x.group == g and x.weight > .5 for x in v.groups)]
c = [(min(p[k] for p in P) + max(p[k] for p in P)) / 2 for k in range(3)]; c = (c[0], c[2], -c[1])
print("BOX " + ",".join("%.3f,%.3f" % (x - .09, x + .09) for x in c))
PYEOF
)
"$PY" ../blenderforge/hair_tone.py -- ${G}.glb "$H" "$H" "$C" --bones any --colour 255,206,104 --own-median 1 --lo 0.8 --hi 1.0 --mask "$W/ball.png" 2>&1 | grep hair_tone
"$SYS_PY" - "$W/ball.png" ${G}_glow.png <<'PYEOF'
import sys, numpy as np
from PIL import Image, ImageFilter
a = np.asarray(Image.open(sys.argv[1]).convert("RGB")).astype(int); m = (a[..., 0] > 250) & (a[..., 1] < 5) & (a[..., 2] > 250)
g = np.zeros(a.shape, np.uint8); g[m] = (255, 190, 80); im = Image.fromarray(g).filter(ImageFilter.MaxFilter(3)); im.resize((im.width // 2, im.height // 2), Image.BOX).save(sys.argv[2], optimize=True)
print("[glow] %d texels" % m.sum())
PYEOF
# eyes: the generator left a pale blur; modelled inlays with flat colours (the swatches are 16 texels wide, so the compressor after this leaves their middles alone)
"$PY" ../blenderforge/eye_inlay.py -- ${G}.glb "$H" "$W/eyes.glb" --eye=-0.0702,1.6005,0.030,0.0115 --eye=0.0765,1.5995,0.030,0.0115 --iris 150,106,48 --skin 190,122,92 > "$W/eyes.log" 2>&1
grep '^\[eyes\]' "$W/eyes.log"
node append_part.mjs ${G}.glb "$H" "$W/eyes.glb" ${G}.glb Head $(grep '^BANDS' "$W/eyes.log" | tr -d '\r' | cut -d' ' -f2-) | grep '^\[append\]'
"$PY" compress-textures.py heroes_hd 2>&1 | tail -1
node bake-maps.mjs fabian --force 2>&1 | tail -1
echo "shipped ${G}.glb"
