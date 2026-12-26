# Hair fade - data and runtime contract

Owner 2026-12-05 approved the fine fade ("Keep now i like it the best"): a 4 mm close-cropped hair layer drawn with ONE
shared tile of short hairs, tinted per hero; darker roots; hairs thinning to the hairline and every edge of the layer.
Character TD makes the data (hair branches); the hero-shading session owns the loader and the shader (this branch).

## Model data (per hero GLB, single primitive)
- The layer is its own triangles: `models/hair_cap.mjs` appends them; no vertex is shared with the scalp.
- `TEXCOORD_1` float2 (plain float, not quantized): tiled hair UV, 1.0 = one tile = 8 cm of scalp (was 2 cm until 2026-12-05: too fine to show at game distances, L168). u runs round the
  head (cylindrical about the layer's axis; the seam is at the front of the crown, under the hair shell), v runs down
  the head (the tile's hairs point down). Written by `models/hair_fade_uv.mjs`.
- `TEXCOORD_2` unorm16 x2: x = 0 off the layer; on it 0.25 + 0.75 x local fade (fade 0 at the hairline and at the front edge
  of the layer, 1 from 15 mm above the line / 12 mm in from the edge); y = 0. Until 2026-12-26 this was COLOR_0, but main's
  shader uses vertex colour for face shadow, dark cloth and calm cloth, so the hair data moved (nothing else reads UV2).
- Heroes without a layer carry neither attribute: absent = no hair. The layer is skinned like the scalp; face-rig
  morph targets copy the source vertex's deltas (TEXCOORD_1 / TEXCOORD_2 are not in the targets).
- Heroes (13): kasimir corwin nocturne kaito; lumen emeric abel vaelith wick oswin amber merrit aurelia. Faelan,
  Ansel and Bastian were remodelled with hair of their own before this landed, so they have no layer.
  Ivo is left out: his cap sits so low at the nape that only a patchy strip of the layer shows (real build 51997816043).
  Lumen, Emeric, Abel and Wick also get `models/brow_fill.mjs`: the forehead continues up under the hair, no gap to look through; then `models/hair_tuck.mjs`: the layer goes under the hair shell instead of poking through it behind the ears. Hobb stays bald; Mabon is balding by design; Pell is remodelled in wave 1.

## Shared assets (this branch)
- `unity/Assets/Resources/HairFadeTile.bytes`: a 256x256 RGBA PNG under a .bytes name, so Unity does not import it as an sRGB colour texture; Client/HairFade.cs decodes it linear, wrap Repeat, mips on (no .meta needed).
  R = coverage (0 gap, 1 hair), G = the hair's threshold (constant along one hair), B = position along the hair
  (0 root, 1 tip), A = 0. Made by `blenderforge/hair_fade_tile.py` (hair branches).
- `unity/Assets/Resources/HairTint.txt`: `<heroId> <hex sRGB> [ao]` per line, `#` lines are comments. The optional `ao` (0..1) is the
  occlusion the layer is lit with instead of its own AO texels: give the AO measured under the hair shell (the scalp's
  baked AO is dark where the shell covers it, so the layer drew about 40% darker than the hair above on the short-hair heads).

## Shader (on pixels with the layer flag, TEXCOORD_2.x > 0.125; fade = (x - 0.25) / 0.75)
```
t      = tex2D(HairFadeTile, uv1 * 1.8);                              // linear; 4.4 cm a tile on screen
under  = 0.8 * smoothstep(0.05, 0.85, fade);                           // the scalp between the hairs darkens to roots
strand = smoothstep(0.15, 0.6, t.r) * smoothstep(0, 0.45, fade - 0.75 * t.g);   // hairs thin out toward the hairline / edges
albedo = lerp(lerp(scalp, tint * 0.55, under), tint * (0.55 + 0.6 * t.b), strand);
```
`scalp` is the layer's own albedo (it carries the scalp's UVs). Nothing is cut out since 2026-12-26: run 51989533354 showed the
cut-out hairs as straw on light hair, and a bright hole at Lumen's and Emeric's temple, where the layer has no scalp under it.
The occlusion, the mean colour and a cut of the edge light to a quarter follow the same hair share.
The rest of the lighting is the hero shader's own. The offline previews (hair-fade/fade_1-6.jpg on the hair branches)
use exactly this rule.

## APK
One tile (~25-45 KB as KTX2) plus TEXCOORD_1 (8 B) and TEXCOORD_2 (4 B) per vertex on the 13 heroes, mostly zeros that
gzip away; measured on the first build.
