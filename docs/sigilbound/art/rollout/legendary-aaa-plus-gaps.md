# Legendary heroes: AAA+ gaps (MODEL_STANDARD section 9) and the tooling they need

Measured 2026-12-01 on main 52d22d1 plus the Legendary PRs (#39, #42, #46, #51), for the 28 Legendaries (Aveline is in PR #22). Rules 1-8 were done per hero in those PRs. This page lists what the AAA+ targets still need, per hero, and proposes the shared tooling (lead request: build each tool once, for every rarity).

How it was measured (scratch script on the committed GLBs):
- **Triangles:** across all primitives.
- **Maps:** by file (`_normal.jpg`, `_ao.jpg`, `_mat.png`). `_glow.png` is emissive only.
- **Face rig:** morph targets, or face bones (jaw, eye, lid, brow, lip).
- **UV overlap:** texels covered twice in a 512 px raster of the main mesh UVs.
- **Degenerate UVs:** zero-area UV triangles.
- **Density spread:** p90/p10 of sqrt(UV area / 3D area).
- **Thin triangles:** longest edge more than 10x the height.
- **Loose parts:** physics_classify.py parts, compared with physics/overrides.json and the clip sweeps.

## Across all 28
- **Face rig: none.** No hero has morph targets or face bones.
- **LOD2: none** (step 134 isn't built). Every hero has LOD1 (prepare-models: 44% of the triangles on average).
- **AO: none.** All 18 kit heroes have normal maps; **none of the 10 image-to-3D heroes do.**
- **Triangle budget:** kit heroes sit at the 25,000 cap. Four image-to-3D heroes are under the 12,000 floor: nyssa 7,520, kharra 8,616, obrecht 8,908, aurex 11,919.
- **UVs:** kit UVs are clean (no overlap, density spread 1.2x); the image-to-3D atlases are not.
  - Morvoren 22.7% and Nyssa 13.2% of texels are shared by two triangles.
  - Gloam has 4.6% degenerate UV triangles and a 2.5x density spread.
  - Aurex has 2.0% degenerate UV triangles.
- **Topology:** most heroes have 1.5-4.6% thin triangles; Vaelith has 8.2% (feather cards). Joint edge loops can't be measured on triangle meshes (see tool 5).

## Per hero
| Hero | Route | LOD0 tris | Normal | AO | Mask | UV overlap / degenerate / density p90:p10 | Thin tris | Loose parts | Missing for AAA+ |
|---|---|---|---|---|---|---|---|---|---|
| leofric | kit | 24999 | yes | no | glow only | 0% / 0.1% / 1.2x | 3.2% | cape: chains (#39) | AO, metal/gloss mask, face rig, LOD2 |
| pyrrhus | kit | 24999 | yes | no | yes | 0% / 0.2% / 1.2x | 3.4% | cape: chains (#39) | AO, face rig, LOD2 |
| stormbearer | kit | 24999 | yes | no | yes | 0% / 0.1% / 1.2x | 4.5% | cape: chains (#39) | AO, face rig, LOD2 |
| vaelith | kit | 25000 | yes | no | yes | 0% / 0.2% / 1.2x | 8.2% | **wings + coat rigid** (springs: no gain in frozen frames) | AO, face rig, LOD2, thin triangles 8.2% |
| aldric | kit | 25000 | yes | no | yes | 0% / 0.1% / 1.2x | 3.2% | cape: chains | AO, face rig, LOD2 |
| aurex | i3d | 11919 | **no** | no | glow only | 0% / 2% / 1.2x | 4.5% | **fused cape/tabard** (i3d) | LOD0 11919 < 12k, normal map, AO, metal/gloss mask, face rig, LOD2, degenerate UVs 2% |
| azura | kit | 25000 | yes | no | glow only | 0% / 0.3% / 1.2x | 3.8% | gown back (L018) | AO, metal/gloss mask, face rig, LOD2 |
| gloam | i3d | 20165 | **no** | no | glow only | 0.6% / 4.6% / 2.5x | 3% | tabard: chains; Wisp on its own bones | normal map, AO, metal/gloss mask, face rig, LOD2, degenerate UVs 4.6%, texel density spread 2.5x |
| hartwin | i3d | 16395 | **no** | no | yes | 0% / 0% / 1.5x | 4% | **fused cape, tail, skirt** (i3d) | normal map, AO, face rig, LOD2, texel density spread 1.5x |
| nyssa | i3d | 7520 | **no** | no | glow only | 13.2% / 0% / 1.2x | 3.5% | wings: rig bones (flutter) OK; antennae rigid | LOD0 7520 < 12k, normal map, AO, metal/gloss mask, face rig, LOD2, UV overlap 13.2% |
| obrecht | i3d | 8908 | **no** | no | yes | 0.1% / 0% / 1.1x | 3.5% | fused cape (i3d) | LOD0 8908 < 12k, normal map, AO, face rig, LOD2 |
| ondessa | kit | 24999 | yes | no | yes | 0% / 0.3% / 1.2x | 3.2% | small flap rigid | AO, face rig, LOD2 |
| ulfgar | kit | 24999 | yes | no | yes | 0% / 0.4% / 1.2x | 4.5% | cape: chains (#46) | AO, face rig, LOD2 |
| vex | i3d | 15462 | **no** | no | glow only | 1.6% / 0% / 1.1x | 4.1% | **fused robe/cape** (i3d) | normal map, AO, metal/gloss mask, face rig, LOD2, UV overlap 1.6% |
| zephyrine | kit | 25000 | yes | no | yes | 0% / 0.4% / 1.2x | 2.2% | short hair lock + flap rigid | AO, face rig, LOD2 |
| aelira | kit | 25000 | yes | no | yes | 0% / 0.1% / 1.2x | 3.2% | gown back reverted (L040) | AO, face rig, LOD2 |
| clemence | kit | 25000 | yes | no | yes | 0% / 0.2% / 1.2x | 2.7% | cape: chains | AO, face rig, LOD2 |
| ilsabet | kit | 25000 | yes | no | glow only | 0% / 0.1% / 1.2x | 1.6% | cape: chains; 3 small flaps rigid | AO, metal/gloss mask, face rig, LOD2 |
| kharra | i3d | 8616 | **no** | no | glow only | 1.9% / 0% / 1.2x | 1.8% | fused loincloth (i3d) | LOD0 8616 < 12k, normal map, AO, metal/gloss mask, face rig, LOD2, UV overlap 1.9% |
| morvoren | i3d | 17403 | **no** | no | yes | 22.7% / 0% / 1.5x | 2.9% | **fused hair tentacles + gown** (i3d) | normal map, AO, face rig, LOD2, UV overlap 22.7%, texel density spread 1.5x |
| nocturne | kit | 24999 | yes | no | yes | 0% / 0.1% / 1.2x | 2.3% | cape: chains | AO, face rig, LOD2 |
| seraphine | kit | 24999 | yes | no | glow only | 0% / 0.4% / 1.2x | 3.3% | gown back (L018); halo bells rigid | AO, metal/gloss mask, face rig, LOD2 |
| solenne | kit | 24999 | yes | no | glow only | 0% / 0.2% / 1.2x | 4.6% | gown back (L018) | AO, metal/gloss mask, face rig, LOD2 |
| vessa | i3d | 17394 | **no** | no | glow only | 0% / 0% / 1.2x | 3.8% | spider: creature rig, no cloth | normal map, AO, metal/gloss mask, face rig, LOD2 |
| kaelith | kit | 25000 | yes | no | glow only | 0.1% / 0.6% / 1.2x | 4.5% | **bat wings rigid**; hood "hair" reverted (L040) | AO, metal/gloss mask, face rig, LOD2 |
| morwenna | kit | 24999 | yes | no | glow only | 0% / 0.2% / 1.2x | 4.4% | gown back (L018) | AO, metal/gloss mask, face rig, LOD2 |
| vorgrim | i3d | 17023 | **no** | no | glow only | 0% / 0.5% / 1.4x | 3% | tail: rig bones OK; half-cloak rigid (remodel shipped) | normal map, AO, metal/gloss mask, face rig, LOD2 |
| wick | kit | 24999 | yes | no | glow only | 0% / 0% / 1.2x | 1.5% | cape: chains | AO, metal/gloss mask, face rig, LOD2 |

## Proposed shared tooling (in the order that unblocks the most heroes)
1. **Normal and AO maps for every route: the tool exists.** `Tools~/models/bake-maps.mjs` (step 154 tool 1, PR #49).
   - Apply it in batches, with a matched before/after and a real build: normal + AO for the 10 image-to-3D Legendaries, AO for all 28.
   - Morvoren and Nyssa are blocked until their UVs stop overlapping (L094: slivers smear UV bakes), so they need tool 2 first.
2. **UV repack for image-to-3D atlases.**
   - Re-unwrap with xatlas (MIT; there is a wasm/node build).
   - Re-project the albedo from the old UVs onto the new ones, texel by texel, sampling the old atlas at the same surface point.
   - Drop degenerate triangles.
   - Add three [audit] metrics to `model_audit.mjs`: UV overlap %, degenerate UV %, density spread. The code is in this page's scratch script, ready to port.
3. **Face rig.** Every hero needs one, so build it once.
   - Kit heroes: add jaw and upper-lid bones in kit_rig (body.json already carries FaceSpec Brow/Mouth). Blink = lid geometry on the lid bones; smile/frown = two small morphs on the mouth corners.
   - Image-to-3D heroes: generate morphs inside the face_lock.json mask. Jaw open = rotate the lower face about a jaw pivot below the ears. Blink = a painted closed-eye decal swapped by UV offset, since TRELLIS eyes are texture only.
   - Runtime: one FaceRig component, skipped on Low (blink timer in idle, jaw on hit and victory, eyes closed on death). Tests for cost and the morph budget.
4. **LOD2.**
   - Extend prepare-models' LOD1 path (meshoptimizer simplify of the welded mesh, L074/L085) to a 15-25% LOD2.
   - Add a third LODGroup level for crowded battles.
   - Extend HeroTextureLodTests and the APK budget.
5. **Topology and joint deformation.**
   - Retopology of image-to-3D bodies only makes sense as part of a remodel (owner pick, art pipeline). The four heroes under 12k triangles should be regenerated at a higher face count there.
   - Measurable now, as an [audit] metric: a 90-degree bend test. Pose elbows, knees and spine to 90 degrees and measure volume loss and collapsed triangles per joint; that flags the joints that need edge loops.
6. **Springs on fused cloth and kit wings.**
   - Fused image-to-3D cloth (Vex's robe, Morvoren's hair and gown, Aurex's and Hartwin's capes, Kharra's loincloth) needs part splitting before it can take chains (L040, L047: the boxes/layer/rebind/cut path that worked on Gloam's tabard). Otherwise leave it rigid (L018).
   - Kit wings (Vaelith, Kaelith) need a **motion review tool**: the clip-check tour poses frozen frames, so springs show no difference there. A GIF tour (CapeTour frames at 30 fps, both sides, before/after side by side) would let the owner judge spring parts.
7. **The audit as a CI gate.** Fold tools 2 and 5 into `model_audit.mjs`, with an allowlist of today's exceptions (halos, bracers, kit arm holes; listed per hero in #39, #42, #46, #51, #55) that may only shrink.
