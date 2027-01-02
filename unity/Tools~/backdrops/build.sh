#!/bin/bash
# Bakes the backdrops' sheets (free tools, fixed seeds): bash build.sh [land...]; no land = all. Needs Blender 4.2 (BLENDER) and a
# python with torch and pillow (PY). SKIP_CLOUDS=1 leaves the clouds. Writes unity/Assets/Resources/Backdrops.
set -e; cd "$(dirname "$0")"; OUT=../../Assets/Resources/Backdrops; TMP=${TMP_DIR:-$(mktemp -d)}; mkdir -p $OUT
[ -n "$SKIP_CLOUDS" ] || "$PY" clouds.py $OUT/clouds.png 4096 512
for s in ${@:-forest shore badlands marsh ruins glass crag amethyst glowmarsh pyre harbor fens barrows ember storm}; do for l in 0 1 2; do
  f=lands.py; [ $s = forest ] && f=hills.py
  "$BLENDER" -b -P $f -- $s $l "$TMP/$s$l" > "$TMP/$s$l.log" 2>&1
  if [ $s = forest ]; then "$PY" -c "
import sys; from PIL import Image
a=Image.open(sys.argv[1]+'.lit.png').convert('RGBA'); b=Image.open(sys.argv[1]+'.id.png').convert('RGBA')
Image.merge('RGBA',(a.getchannel(0),b.getchannel(0),Image.new('L',a.size,0),a.getchannel(3))).save(sys.argv[2],optimize=True)" "$TMP/$s$l" $OUT/$s$l.png
  else "$PY" pack.py "$TMP/$s$l" $OUT/$s$l.png; fi
done; done; ls -la $OUT
