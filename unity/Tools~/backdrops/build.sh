#!/bin/bash
# Bakes the painted backdrop's sheets (free tools, fixed seeds): bash build.sh [style...]. Needs Blender 4.2 and a python with torch and pillow.
# BLENDER and PY name them. Writes unity/Assets/Resources/Backdrops.
set -e; cd "$(dirname "$0")"; OUT=../../Assets/Resources/Backdrops; TMP=${TMP_DIR:-$(mktemp -d)}; mkdir -p $OUT
[ -n "$SKIP_CLOUDS" ] || "$PY" clouds.py $OUT/clouds.png 4096 512
for s in ${@:-forest}; do for l in 0 1 2; do
  "$BLENDER" -b -P hills.py -- $s $l "$TMP/$s$l" > "$TMP/$s$l.log" 2>&1
  "$PY" -c "
import sys; from PIL import Image
a=Image.open(sys.argv[1]+'.lit.png').convert('RGBA'); b=Image.open(sys.argv[1]+'.id.png').convert('RGBA')
Image.merge('RGBA',(a.getchannel(0),b.getchannel(0),Image.new('L',a.size,0),a.getchannel(3))).save(sys.argv[2],optimize=True)" "$TMP/$s$l" $OUT/$s$l.png
done; done; ls -la $OUT
