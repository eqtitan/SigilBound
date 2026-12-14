# Hero shading and the hero page: audit, upgrade, and the bigger-texture question

Technical artist, 2026-12-04. Owner goal: "I want players to look at the heroes and be amazed at the quality and
details." Benchmark: RAID-class painted, lit characters with clear material separation that read at phone size.
Scope: how heroes LOOK through shading and presentation. Models and rigs belong to other lanes.

Status: **built, waiting for a real build and the owner's before/after sheet.** Nothing here merges before that
(standing rule: art needs the owner's sheet). Branch `art/hero-shading-upgrade`.

## 1. Audit (main at 872d6aaf)

Read from `Shaders/SigilCharacterPainted.shader`, `HeroModels.HdMaterial` / `LoadKtx`, `Quality.cs`, the hero page
(`Screens.DrawHero`, `App.UpdateLineup`) and the maps on disk. Screens: the step-138 hero page sheet
(`qa/evidence/4b60cd1/sheet-hero-port.jpg`) and an offline preview (section 3).

| Area | What we have | Gap against the benchmark |
|---|---|---|
| Material separation | Mask R metal and A smoothness come from a `_mat.png` that **61 of 160 heroes** have (accessory metal maps). Everyone else: metal 0, smoothness 90/255 x 0.5 = 0.18 everywhere. No `HeroPainted` material template exists, so every hero runs on shader defaults. | Skin, leather, cloth and the kit heroes' steel and gold all get the same faint highlight. Gold trim reads as yellow paint. This is the biggest gap. |
| Normal maps | 146 heroes (kit: Blender bakes; i3d: derived). Correct frame since step 154. Off on Low. | Full strength at every distance: at battle range 3-8 albedo texels land in one pixel and the bumps sparkle in the rim and highlight. |
| AO | 130 heroes, own 256 px map (L094). Only multiplies ambient and fill. | Crevices vanish wherever the sun hits: under the key light the hero looks flatter than its maps are. |
| Detail maps | None. | Not worth APK bytes now; a mask-driven split (below) gives more per byte. |
| Specular | One Blinn-Phong lobe, metal adds a procedural studio reflection (`_EnvStrength` 2.2, off on Low). | Metal on dark armour gets a dark highlight (tinted by a near-black albedo), so black plate never catches the light. |
| Rim | Element rim 0.7 on the shading normal, everywhere including crevices. | Normal-map speckle along edges at battle range; rim inside folds reads as glow, not light. |
| Skin | Nothing skin-specific. | Faces look like painted plaster: no warm terminator, normal-map pores as hard as on leather. |
| Shadowing | URP main-light shadows (none on Low, hard on Medium, soft above). Shadow side = albedo x grey ambient. | Grey shadows wash out the painted colour; painted games keep shadow colour rich. |
| Texture filtering | KTX2 maps come up **bilinear, aniso 1** (KTX for Unity's default); full mips. | A visible mip band crosses a hero moving in depth; slanted shoulders and heads blur under the battle camera. |
| Outline AA | Hollow enemies' inverted hull (`SigilHollowOutline`), constant pixel width, no MSAA on Low. Art review M8: a broken dot pattern at 0.75 render scale. | Hull cracks at split normals (the 60 degree crease of the welded soups, kit UV seams) plus no AA on Low. Not changed here (section 5). |
| Hero page | Hero at 1.5x in a 230-unit strip under the **high menu camera** (7.2 m up, 42 deg FOV); lit by the arena's **real sky**, so the hero page is moonlit at night; no backdrop; drag to spin. | The hero is ~150 px tall and seen from above; at night it is a dark shape. RAID's hero screen is a lit, close, low-angle portrait. |

## 2. What this branch builds

All in one shader with no new keywords (one variant per pass, as before), no new textures, no APK cost.
About 45 extra ALU operations per hero pixel; heroes cover a small part of the battle screen. Low keeps everything
except what it already dropped (normal maps, metal reflection).

1. **Material reads from the maps we have** (`ShadeHero` in the shader)
   - painted metal (mask R): a broad, hard-edged painted highlight whose colour is lifted toward `sqrt(albedo)`, so
     black armour catches light;
   - gold guess: saturated bright yellow albedo (hue 40-58 deg) shines like metal where the hero's own metal map says
     nothing (the kit heroes' trim, crowns, buckles);
   - skin guess: red-orange hues of moderate saturation, not dark (dark leather stays out), get a warm subsurface
     terminator, a broader soft highlight and half-strength normal detail;
   - everything else keeps the old soft dielectric highlight.
2. **Painted shadows**: the shadow-side albedo keeps its colour (1.25x saturation) instead of greying.
3. **AO in direct light** (half strength) and **specular occlusion** (no highlight in crevices).
4. **Rim and night edge glow without specks** (must-fix audit 2026-12-04: Ulfgar green specks on his plate edges,
   Morwenna and Vex stair-stepped violet edges, worst at Medium 0.75x/2x MSAA and Low 0.6x/no MSAA; crop
   `model-finish-rim-night-tiers.jpg`, run 47384593350 night/ 10, 18, 26). Cause: the rim used the shading normal, and kit
   plates (Ulfgar 11% flat triangles) and low-density robes (Vex) have hard facets, each of which pops in or out of the
   rim band; at 0.6 scale they become dots. Fix: the rim normal is 35% normal map / 65% surface normal, then pulled 45%
   toward a smooth "body capsule" direction (out from the hero's vertical axis), and the band is widened by its own
   change across one pixel (`fwidth`) and faded where unstable: one soft line instead of a run of dots. Brighter on the
   lit side, never inside AO. The tour shoots the four dark heroes at New York 22:00 at High, Medium and Low.
5. **Normal detail fades** to 40% when an albedo texel is smaller than a pixel (battle range): no sparkle.
6. **Trilinear filtering** on every hero map, 2x anisotropic on the albedo (`HeroModels.LoadKtx`).
7. **Hero page** (`Client/App.HeroCamera.cs`):
   - camera: 7 deg pitch, 28 deg lens, fitted head-to-feet into the 3D strip of the page (`BattleLine.Fit`, like the
     Home team camera), following the page as it scrolls; the strip is at least 356 layout units tall (was 230; taller in portrait, B8), so the
     hero is about 40% bigger, and the fit stops 28 units above it so the feet stay clear of the hint;
   - studio light: warm key from upper left front, cool back kicker tinted by the hero's element, soft cool fill;
     independent of the sky (noon and midnight look the same), eased in and out;
   - backdrop: a studio card 4.2 m behind the hero (mid-value, element-tinted, opaque in the middle and fading at its
     edges and toward the ground, so it never ends in a wall edge, L326) so the forest falls away and dark heroes read against it, an element halo in front of it and a warm light
     pool at the feet; scenery within 7 m of the hero or in the camera's sight line is hidden while the page is open
     (`Arena.ClearStage`, own restore list), because the low camera otherwise looks straight into the menu forest
     (run 47457182556: a bush read as a lump behind Vex and Ulfgar; L325);
   - turntable: after 8 s untouched the hero turns at 12 deg/s; a touch stops it; off with Reduce motion.
   - close-up: the Close-up button (third in the Lock / Release row) frames head and shoulders. The stage then runs down
     to the bottom bar; the camera has a 20 deg lens, looks from just below eye level, follows the hero's Head bone (the
     HeadTop marker is fixed at standing height, so crouched heroes were framed with the head out of frame) and leaves
     room above it for hoods, plumes, halos and horns. A Gaussian depth of field starts 1.8 m behind the hero (full at 5.5 m, so a reaching sword
     stays sharp; High/Ultra, `PostFx.SetHeroFocus`). `_SigilClose` adds a faint front light on near-black paint so black
     helmets show their planes (`kCloseForm`). The smoke tours shoot it as `shade-<id>-page-close` and `clip-<id>-face`.
   - backdrop colours: the card is only 20% element-tinted and the halo 50% toward white, so a hero dressed in their
     element colour (Vex) separates from it; the gradients are 16-bit float textures and the camera dithers its output
     (Medium and up), so the soft falloff shows no rings (L327).
   - dark paint (all screens): near-black albedo is lifted toward linear 0.026 by a pure gain (at most x1.9, hue kept);
     dark pixels get a stronger element rim and a little more kicker, but only at true silhouette edges (`kDarkFloor`,
     `kDarkGainMax`, `kDarkLo`/`kDarkHi`, `kDarkRim`, `kDarkKick`; L327).
     Not a fault (lead decision 2026-12-13): a thin pale element-coloured line along a cape edge is often the rim on dark
     armour just behind it - Stormbearer's green Gale rim on his leg armour reads as a pale cyan cape edge (Run back,
     Hit_Kneel front, Ult_Overhead back). Check with the rim switched off before treating it as a cloth fault; tinting
     the rim by the cloth's hue was tried, missed it and tinted Aldric's black cape lilac (reverted).
   - edges (all screens): the rim normal leans on the body-capsule direction to stop facet speckle, but that direction
     lies sideways on any part held off the body axis (a club, a cloak train). Every edge term therefore takes its facing
     from the surface's own normal as well (`kEdgeTrue`), and the studio kicker lights a surface in its own colour
     (`kKickBody`, `kKickFloor`, `kKickCap`, `kKickTint`, `kKickBright`): as an added near-white light it turned dark
     props pale. The metal reflection keeps the metal's own colour (`kEnvLift`). The gold guess is 0.3 (`kGoldShine`):
     higher, saturated yellow cloth read as glossy metal (a metal map that marks the trim is the real fix).
   - white cloth on the hero page (`kWhiteEase`, `kWhiteLo`, `kWhiteHi`): very bright paint is eased by up to 30% under the
     studio light, because the key pushed it to full white and hid its folds (Seraphine's skirt, run 48719632335).
     Battle is unchanged.
   - texture blocks (all screens): the shipped textures hold one coarse colour per 4x4 block. Hue, lift and the skin and
     gold guesses read the albedo two mips blurrier (`kEvenLod`, one more texture fetch); only the brightness comes from
     the sharp read, so folds and weave stay and the squares do not show. The gold guess starts at hue 0.108 and is full
     at 0.135, above cloth yellow (Wendel; run 48789716151; L329).
   - black armour (all screens): paint under about 0.01 linear (Aldric, Ulfgar, Kasimir) cannot be raised by a gain. It is
     turned to neutral steel (`kNoHue`), keeps the edge light it had before the upgrade where that was stronger
     (`kOldRim`), and gets a plate light from the camera's side (`kFormPage`, `kFormBattle`; about half at night and less
     in the close-up, which has its own). PostFx comes after the shader (ACES, contrast, blue shadows) and takes 0.03 linear
     to black, so the light is 0.12; Low has no post-processing (`_SigilGraded` 0, set by PostFx.SetTier) and gets
     `kFormPlain` 0.022. Tune dark paint only in a preview that includes that chain (L329).
   - heroes whose dark cloth is patchy paint (all screens): `HeroModels.DarkLiftOf` sets `_DarkLift` per hero; 0 keeps
     that hero's dark paint as it was before the upgrade (no lift, steel look or plate light). Morwenna is at 0: lifted,
     her dress showed blotches that black had hidden (runs 48842637376, 48860429318; L330). Aurelia had a row too; the
     owner chose her lifted look, violet leggings included (2026-12-11).
   - baked AO: only ambient, fill, the direct share (`kAoDirect`) and the metal reflection use it. The highlights, rim,
     kicker, close-up form light and plate light do not: kit heroes' AO is unreliable on small parts and turned Aurelia's
     pauldrons flat black (runs 48871020695, 48928387090; L330).
   - dark coloured cloth that ETC1S turns into coloured squares: list the hero in `ALBEDO_HQ` (prepare-models.mjs); its
     albedo ships as UASTC (Vex and Kasimir, about +0.64 MB each; L330).
   - thin parts: edge light (rim, kicker, sheen, night rim, plate light) and highlights fade to a quarter where a part is
     under a pixel wide on screen: the normal turns fast across a pixel, or a flat face is seen edge-on (`kThin*`,
     `kEdgeOn*`, `kFlat*`). This dims thin wires that break into dashes; it does not cure them, the mesh must: Aurelia's pauldron "wires" were inside-out plates, now turned outward with a rolled edge (run 48939339101; L331, L332).

Tunables are named constants at the top of `ShadeHero` (`kAoDirect`, `kShadeSat`, `kRimNormalDetail`, `kRimCapsule`,
`kRimAAFade`, `kDetailFar`, `kSkinScatter`, `kGoldShine`, `kMetalSpec`, `kMetalLift`, `kRimGain`, and the ones named above).

## 3. Proof

- **Real build (the owner's sheet):** `ShotsMode.ShadeTour` runs after the maps tour. Two heroes per rarity -
  abel, odo (Common), dunstan, brega (Rare), aurelia, maelis (Epic), aldric, morwenna, ulfgar, vex (Legendary), ashmira (Mythical):
  hero page with UI front and back; close 3/4 front and back; battle distance front and back at High and front at Low;
  plus paused battles: a day team at High and Low, and Ulfgar, Morwenna, Vex and Azura at New York 22:00 at High, Medium and Low. Every frame twice in the same build: `before` = `_SigilPreShade` 1 (the
  old shader branch, untouched), the old hero page and bilinear maps; `after` = the new look. Files are
  `shade-<hero>-<view>-<before|after>.jpg` in the smoke artifact.
- **Offline preview** (an approximation in WebGL of both branches under a game-like light, NOT the game - L004):
  `art/shading/offline-preview-2026-12-04.jpg`. Columns: close old, close new, back old, back new, battle old, battle
  new, hero page new (studio). Rows: abel, odo, aldric, maelis, morwenna, ashmira. Odo is faceted there only because the
  preview does not weld (the game does, L085). What it shows: gold reads as metal, faces warmer, dark armour catches
  highlights under the studio key; at battle range the difference is small (the sparkle fix needs a real frame).

## 4. Bigger textures: Play Asset Delivery or downloads (owner decision)

The APK is 182.5 of the 190 MB gate. All hero sources are 1024 px (157 heroes; 3 wide atlases). 2048 px maps for the
~35 Legendary and Mythical heroes would cost about 4x their albedo and normal bytes: roughly **1 MB a hero, ~35 MB**,
which cannot fit in the APK. Two ways out:

**A. Play Asset Delivery (store build).** Google Play limits (developer.android.com, asset delivery): base module
200 MB download; each asset pack up to 1.5 GB; on-demand plus fast-follow packs up to 4 GB together; install-time packs
share 4 GB with the base; up to 100 packs; fast-follow and on-demand packs do not count toward the listed install size.
- Plan: move the hero GLBs, KTX2 maps and LOD files (about 130 MB) out of `StreamingAssets` into a **fast-follow
  pack** (downloads right after install, while the tutorial runs); the 2048 maps go in an **on-demand pack** fetched
  the first time a Legendary or Mythical hero page opens. The base APK would drop to about 55 MB, which also ends the
  per-hero APK budget fight for every lane.
- Work: build an AAB instead of an APK for the store build, Unity's Android asset-pack support (or Google's Play plugin)
  to package the packs, `HeroModels.ReadBytes` reading from the pack location with a fallback, and a "downloading
  heroes" state for the first minute after install. The CI size gate would check the base module and each pack.
- Catch: PAD only works for installs from Google Play. Testers who sideload the APK from the GitHub release (the
  in-game updater) get no packs, so the tester build either stays a fat APK (and keeps the 190 MB gate) or uses B.

**B. Our own download (tester build, or both).** The game already downloads updates (`Updater`). Hero data as a
versioned zip on the release, fetched on first launch and cached in persistent storage, hash-checked, with the 1024 px
set in the APK as the fallback. Works for sideloaded testers too; costs hosting bandwidth and a retry/resume path.

**Recommendation:** B first for the 2048 Legendary/Mythical maps (small, optional, tester-friendly; 1024 stays in the
APK as the fallback), and A for the store build before launch, when the AAB switch is needed anyway. Separately, 2048
maps need 2048 sources: today's 1024 albedos would have to be regenerated or re-baked (art pipeline lane); upscaling the
current maps adds bytes, not detail. **Decision for the owner:** (1) approve B for 2048 maps, (2) approve planning A for
the store build, (3) neither for now.

## 5. Follow-ups (not in this branch)

1. **Material-ID masks from the kit builder.** The kit heroes are assembled from known parts (steel, gold, leather,
   cloth, skin); the kit builder can bake a material ID into the mask's R/A when it bakes the atlas, replacing the
   albedo guesses with the truth. Encode one hero both ways first (L094: a soft field in the UASTC mask costs 8x; a
   piecewise-flat ID map should stay small). Kit pipeline lane.
2. **Hollow outline cracks** (art review M8): give the hull a direction blended toward the screen-space radial from the
   hero's centre where the normal splits, or bake a smoothed outline normal into an unused vertex channel at
   prepare-models time; check at Low (no MSAA) and High.
3. **Hero page lens shift for landscape**: the column layout puts the strip in the middle; a sideways fit could put
   the hero beside the panels as Home does.

## 6. Performance and tiers

| Tier | Before | After |
|---|---|---|
| Low (scale 0.6, no MSAA) | wrap + ramp, rim, sheen, Blinn | + material guesses, painted shadows, AO direct, smooth rim (no normal maps, no reflection, as before) |
| Medium / High / Ultra | + normal map, AO map, metal reflection | + all of the above, detail fade, trilinear + 2x aniso albedo |

Cost: one more uniform branch (coherent), about 45 ALU per hero pixel, no texture samples added. Judge on the phone with
the smoke tour's SBBUDGET and the perf overlay before the stage gate (PERF_QA_STANDARD).
