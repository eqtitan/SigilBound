# APK size (Unity build)

**Owner ceiling (2026-12-05): the tester APK stays under 220 MB, and big content is delivered after install** (see the
post-install delivery plan). CI fails the Android build when the APK is over **220 MB**
(`android` job, step "APK size budget"), and the `checks` job estimates it before any build
(`Tests~/ModelPackTests.cs`: prepared `StreamingAssets/Models` as shipped + landmarks + 50 MB for everything else,
measured from build 278). Above **210 MB** the test prints a WARN line and the android job a `::warning::`. Art stages plan to a
**215 MB** ship line, 5 MB under the ceiling. Until 2026-12-05 the lines were 180 / 185 / 190 MB. Google Play's limits apply only to
the store AAB, whose models ship in an install-time asset pack (#140): base module 500 MB, each asset pack 1.5 GB, at most 100
packs, 4 GB for the base plus install-time packs, 30 GB for fast-follow and on-demand packs. Over 200 MB Play shows a
non-blocking "large app on mobile data" note at install; it is not a limit (support.google.com/googleplay/android-developer/
answer/9859372, checked 2026-12-05). The side-loaded tester APK has no Play limit; 220 MB is the owner's ceiling.

## Hero meshes in a tighter lossless packing (2026-12-26)

Measured from build 2618 (main a1261d85, **215,851,796 bytes**, 4.1 MB under the gate). `assets/Models` is 142.6 MB of it:

| Part of build 2618 | MB | Now |
|---|---|---|
| Hero and clip GLBs (`.glbz`) | 72.1 | **46.8** |
| LOD1 + LOD2 (`.sbl`) | 9.2 | **4.6** |
| Hero textures (`.ktx2`) | 60.9 | 60.9 (LZMA on top saves nothing: they are packed already) |
| `Resources` and engine data (menu and battle paintings, surfaces, landmarks, shaders) | 32 | same |
| Audio | 9.5 | same |
| Native code, dex | 28 | same |

- `Tools~/models/mesh-codec.mjs` writes, `Core/MeshCodec.cs` reads. It predicts each number from the mesh around it (the next triangle
  from the last edges, a position or UV from the neighbouring triangle, a normal from the faces, skin from the neighbour) and range-codes
  the miss. Every file carries the CRC-32 of the original; the packer unpacks each one to check, and what doesn't fit ships as gzip as
  before (today only Aelira, whose normals and UVs are floats).
- **Lossless.** All 989 prepared files compared before and after: the same bytes, but for 19,179 position and weight numbers in 145
  heroes that went from -0 to 0.
- **Cost:** unpacking takes about 30 ms a hero on a 4-core cloud machine (gzip: about 10), 0.6 s for Ashmira's close-up, on a worker thread.
  The game logs it per file ("SBMODEL read ... unpacked in N ms"). Not yet measured on a phone.
- Estimate: **186.0 MB** (ModelPackTests, recalibrated from build 2618; the old constant read 6.8 MB low).

## Measured: build 296 (step 133 branch, run 46545008011, 2026-12-01)

- Real APK: **176,738,397 bytes (176.7 MB)**, 13.3 MB under the gate and back under the 180 MB warning line. Main build 294
  (0802a97) was 183,296,641 bytes, so welding the 40 image-to-3D soups (PLAN step 133, L085) saved 6.6 MB: gzipped GLBs
  72.7 -> 65.2 MB offline, minus 1.2 MB for the 39 new LOD1 files (LOD1 6.8 -> 8.0 MB, 158 heroes).
- Offline estimate (ModelPackTests): 177.2 MB, 0.5 MB high.

## Measured: build 278 (main 3e4a408, 2026-11-30)

- Real APK: **183,248,085 bytes (183.2 MB)**, 6.8 MB under the gate. Build 271 (before KTX2 and LOD1) was 172.8 MB,
  so step 124 added 10.5 MB, not the 9.8 MB estimated below.
- Prepared `StreamingAssets/Models` 130.6 MB (glbz 76.2, KTX2 44.0, LOD1 about 7) + landmarks 3.1 MB. The rest of the APK
  (engine, IL2CPP, Resources, the KTX for Unity plugin) is therefore 49.5 MB, up from 46.3 MB in build 169.
- The offline estimate with the old 48 MB constant was 181.7 MB, 1.5 MB low; with the measured 50 MB it is 183.7 MB.
  The hand estimate below (175.8 MB) was 7.4 MB low because it counted 117.9 -> 127.8 MB of models on an older roster.
- Headroom: about 8 heroes at about 0.8 MB each (GLB 0.45 + KTX2 0.27 + LOD1 0.06). **Owner decision pending:** Play Asset
  Delivery for the store build (ROADMAP), or a smaller texture/mesh budget per hero.
- Recalibrate the 50 MB constant from the next real APK after any engine, plugin or format change (L080).

## Where the size is (build 169, 194.7 MB, measured from the released APK)

| Part | MB |
|---|---|
| High-detail hero GLBs (`heroes_hd/*.glbz`, gzipped) | 94.7 |
| Hero albedo JPEGs | 30.3 |
| Hero normal-map JPEGs | 12.7 |
| Hero glow PNGs | 1.2 |
| Other `StreamingAssets/Models` (base models, Unity-only bodies stored plain, clip file) | 9.2 |
| IL2CPP, engine, dex, Resources and the rest | 46.3 |

Unity stores StreamingAssets uncompressed in the APK, so whatever prepare-models writes there is what ships.

## What the build does now (PLAN step 101)

- `prepare-models.mjs` snaps the high-detail heroes' positions to about 1/16384 of the model's size and skin
  weights to 1/256 steps (summing to exactly 1). Both stay float32: glTFast left skinned heroes in their
  bind pose when POSITION / WEIGHTS_0 were quantized, so they never are.
- Every generated GLB is packed into an "SBZ1" container (`Core/ModelPack.cs`: vertex and index buffers
  byte-transposed, lossless) and then gzipped. `HeroModels.ReadBytes` unzips and unpacks to the exact GLB.
- The Unity-only bodies (`women_*.glb`, 4.9 MB) are packed and gzipped too.
- Result: generated GLBs 96 MB to 66 MB; `StreamingAssets/Models` 148 MB to 117 MB.
  **Estimated APK: about 164 MB** (from 195 MB).

## Hero textures as KTX2 and LOD1 meshes (PLAN step 124)

Prepared with the batch of 158 high-detail heroes on main (2026-11-28): `StreamingAssets/Models` 117.9 MB to
127.8 MB, **estimated APK 165.9 MB to 175.8 MB** (+9.8 MB; budget 190).

| Part (prepared, 158 heroes) | Before (MB) | After (MB) |
|---|---|---|
| Hero GLBs (`*_HD.glbz`) | 72.1 | 72.1 |
| Albedo: JPEG q82 -> KTX2 ETC1S (quality 160) | 29.3 | 31.1 |
| Normal maps: JPEG q88 -> KTX2 ETC1S normal-map mode (quality 192) | 10.0 | 10.7 |
| Glow + metal PNGs -> one prebuilt mask, KTX2 UASTC + zstd | 1.1 | 1.3 |
| LOD1 (`*_HD_LOD1.sbl`, 119 heroes) | 0 | 7.1 |

- **Textures.** `prepare-models.mjs` encodes every albedo, normal map and mask to KTX2 with the Basis Universal
  WASM encoder bundled in `ktx2-encoder` (MIT; Basis Universal is Apache-2.0), on all CPU threads (about 3.5 minutes
  for all 414 maps on 4 threads). Results are cached by a hash of the inputs and settings in
  `Tools~/models/.ktx-cache` (gitignored; CI restores it with `actions/cache`), so only new or changed maps are
  encoded. The JPEG/PNG sources stay in `heroes_hd` and do not ship. The game loads the maps with
  **KTX for Unity** (`com.unity.cloud.ktx` 3.7.1, Apache-2.0, native transcoder for Android, Windows, Linux),
  which transcodes on a worker thread: ETC1S to ETC2/ETC1 RGB on Android and BC1 on Windows (0.5 byte per pixel),
  UASTC to ASTC 4x4 / ETC2 RGBA / BC7 (1 byte per pixel). The mask is built at prepare time (`ktx-worker.mjs`
  `buildMask`, the same rule as `HeroModels.MaskFromGlow`). The Hollow tint is the shader's `_Hollow` switch.
- **GPU memory per hero's maps** (estimate from formats, with mips): albedo 1024 5.6 -> 0.70 MB, normal 768
  3.1 -> 0.39 MB, mask 512 1.4 -> 0.35 MB: **10.1 -> 1.44 MB** for a hero with all three (Low, no normal map:
  7.0 -> 1.05 MB). Averaged over all 158 heroes (some have no normal map or mask): 8.75 -> 1.24 MB.
- **LOD1.** meshoptimizer simplifies the shipped mesh to about 42% of the triangles (error at most 1% of the
  model's size; attribute seams kept). No vertex is moved, so the file is just the kept vertex ids and the new
  triangles (`Core/HdLod.cs`, gzipped, about 60 KB per hero); `HeroModels.BuildLodMesh` builds the Unity mesh from
  the full one at load (positions, normals, UVs and skin weights copied; bind poses and bones are the same file's)
  after checking the vertex and index counts and the first triangle. Result: 44% of the triangles and 57% of the
  vertices on average. Used on Low and Medium and for Hollow enemies on every tier; the LOD is part of the model
  cache key (`|l1`). A full second GLB per hero would have added about 45 MB. 38 image-to-3D heroes are flat-shaded
  triangle soups (every edge is a seam, so nothing can collapse without changing their look) and keep the full
  mesh; they are 6-17k triangles already. The Titan always uses its full mesh.

## Getting under 150 MB

Not reached with lossless or invisible changes alone. The options, roughly in order of cost:

1. **Play Asset Delivery for the store build** (owner decision D8, recommended). Not implemented yet. What it
   would take:
   - Move `StreamingAssets/Models/heroes_hd` into an install-time asset pack. In Unity 6 that is either
     `PlayerSettings.Android.splitApplicationBinary = true` (all StreamingAssets go to an install-time
     pack named `UnityStreamingAssetsPack`) or a custom asset pack folder (`*.androidpack`) next to the
     other StreamingAssets.
   - Install-time packs are installed with the app, so `UnityWebRequest` reads from them as today on
     Android; check on a device that `Application.streamingAssetsPath` still resolves the hero files
     (the split moves them out of the base APK's `assets/`).
   - The store build is an AAB already (`BuildScript.AndroidStore`). The side-loaded test APK cannot use
     asset packs, so it stays one file and keeps the APK gate (220 MB since 2026-12-05).
   - Later, unowned heroes could move to a fast-follow or on-demand pack (needs the Play Asset Delivery
     API to request and wait for the pack before a hero loads).
2. **Texture quality** (art decision): normal maps at 512 px instead of 768 px save about 7 MB; albedo
   re-encoded at JPEG quality 72 instead of 82 saves about 7 MB (a second JPEG generation, so it should be
   judged on a phone first).
3. **LOD1 only on low-end phones**: LOD1 now ships next to the full mesh (step 124). Shipping only LOD1 in a
   store build for low-memory devices would cut about 40 MB of mesh data, at a visible cost in the hero viewer.
