# Night battle lighting: survey and options (PLAN step 151)

Art director, 2026-12-01. **Shipped (owner's pick, 2026-12-01): option C + the subtle night edge glow, no ring light (section 8).**

## 1. What lights a night battle today

Evidence: smoke run 46549026344 (main, High tier pinned): `87-sky-ny-2200` (real sky, 22:00 New York, stage I-2)
and `76-story-light-6` (the old lighthouse, Hard night lair).

**Owner's "before" (build 299, Galaxy S26+, 2000x923 landscape, stage 10-6 "The Last Pyre" at night):** the allied
heroes are near-black silhouettes. Ulfgar, Morwenna and Vex read only by their element-coloured ground discs; Azura is
the only one clearly lit (her blue gown). The torches and braziers give the heroes no light. **The goal: heroes stay
readable at night on a phone.** Every option below is judged against this.

| Light | Where | Tiers | Reaches heroes? |
|---|---|---|---|
| Sun / moon (directional) | `Arena.cs`; by night the moon, cool, dimmed by `SkyLook` | all (shadows off on Low) | yes |
| Fill (2nd directional) | `Arena.cs`, from behind the camera under the real sky | all | no (scenery only); heroes get it through the `_SigilFill` shader globals |
| Lair rim (point, 18 m) | `Arena.LairRim`, night lairs only | all | no |
| Brazier lights (point, 5 m) | `ArenaReact`, boss stages only, flicker and flare on kills | High, Ultra | no |

**What the shots show**

- At 22:00 the arena is close to black. The moon stands in front of the camera (faces the equator, L058), so the
  heroes are back-lit and read as dark silhouettes. The night scene has no warm light anywhere.
- At the lighthouse the tower is a dark shape. Its lamp, a glowing ball with a glowing cone mesh that turns at
  40°/s, barely shows and lights nothing. The braziers are small orange dots with no pool of light on the ground.
- **The two character shaders read only the main light, ambient and `_SigilFill`.** No torch, brazier or lamp can
  light a hero today, however many real lights we add. Any option that wants heroes lit by fire needs shader work
  (or the `_SigilFill` trick below).

**Scenery that looks like it gives light (none of it lights anything)**

| Prop | Where it appears | Today |
|---|---|---|
| Lighthouse lamp (beam cone, 7 m) | Act II harbour stops (far copy) and the lighthouse lair | glow material, turns; no light |
| Lantern posts | harbour scatter (`Biomes.Lanterns`), Hard-mode night flank lanterns | `_fire` glow |
| Torch posts | story pieces | `_fire` glow |
| Braziers | boss stages | `_ember` glow + flame particles; real light High+ only |
| Spirit lanterns | Act II story pieces | glow |
| Lava (strips, caldera foot line, ember groves, burning ruins) | Titan, Act I/II fire biomes | emissive vein mask |
| Glowing caps, crystals, glow leaves | glow marsh, amethyst badlands, ember groves | `_glow` (theme mote colour) |
| Shard glows (drowned shrine, king's barrow, rose windows) | night lairs | landmark glow texels, pulse on crits |
| The rune ring | every battle | unlit gold lines at 30–55 % alpha |

Not lighting today but natural at night: the moon itself (only as a dim key), the heroes' element glows (glowing eyes,
staffs, orbs), skill VFX (fireballs light nothing).

**Budget facts.** URP Forward, created by `Editor/UrpSetup.cs` with Unity's defaults: up to 4 per-pixel additional
lights per object. The Fill is a second directional, so it already uses one of those slots. Each per-pixel light
adds a full light loop per fragment on every lit surface it touches, which is the costly part on phones; Low already
runs at render scale 0.6 and 30 fps. Step 149 (performance) is running in parallel, so any option must hold or
lower the light count on Low.

## 2. Options

All three share the cheap, everywhere layer: at night the glow materials (fire, ember, lantern, lava, caps) get
brighter, the rune ring glows a little more, and the moon key moves off the camera axis so heroes are lit from the
side, not from behind. They differ in what actually throws light.

### A. Painted light (no new real-time lights)

**Looks like:** every light-looking prop gets a soft additive pool of light on the ground under it (one shared
radial texture, tinted per source) and a faint halo sprite. The lighthouse gets a translucent turning beam cone plus
a bright ellipse that sweeps across the ground and the sea in step with it. Heroes standing near a fire pick up a
warm tint through the existing `_SigilFill` globals (one warm front fill toward the nearest bright source, so no
shader change). Scenery props do **not** shade toward the fire: a rock next to a brazier is lit only by its pool.

| Tier | Cost |
|---|---|
| Low | about 6–14 extra transparent quads, 1 draw call (one material, batched), small overdraw. 0 lights. |
| Medium–Ultra | same |

Pros: free on phones, identical on every tier, no shader risk. Cons: flat; a hero's lit side never changes as the
beam passes; looks like a decal from steep cameras.

### B. Hybrid: painted pools everywhere, a few real lights by tier (recommended)

**Looks like:** option A, plus the closest light sources to the ring become real point lights, so the ground, props,
landmark and **heroes** take warm light with the right shape and falloff. The lighthouse lamp becomes a real spot
light with a beam cookie that sweeps the arena; the cone mesh stays as the visible beam. The character shaders learn
URP additional lights (per vertex on Medium to keep them cheap, per pixel on High and Ultra), so a hero next to a
brazier glows warm on one side and the beam visibly passes over the line-up.

| Tier | Real lights added at night (closest to the ring win) | Hero shader |
|---|---|---|
| Low | 0 (painted pools only; the lair rim stays) | unchanged |
| Medium | 2 point (beam = painted sweep) | additional lights per vertex |
| High | 3 point + lighthouse spot with cookie | per pixel |
| Ultra | 5 point + spot | per pixel |

Cost: on High a scene stays within URP's 4 per-object slots (Fill, 2–3 points, spot), so no rendering-path change.
Expect roughly +1 to +2 ms GPU on an S26-class phone at High (to be measured on the real build; step 149 owns the
frame budget). Shader variant count grows by the additional-light keywords (build time and size, small). The lights
exist only at night and only where a source stands, so day battles cost nothing extra.

### C. Every source is a real light

**Looks like:** the richest version: every lantern, torch, brazier, lava strip and glowing cap is a real light;
glowing crystals tint nearby rocks; skill fireballs light the arena as they fly. Needs URP Forward+ (no per-object
light limit) or many lights culled per object.

| Tier | Cost |
|---|---|
| Low | still needs a fallback (option A) |
| Medium–Ultra | 8–20 lights per scene; Forward+ adds a clustering pass and higher bandwidth; large GPU cost on phones, risk to 60 fps on the S26+ and to 30 fps on the Note20 |

Not recommended now: it fights step 149 and the 60 fps goal, and most of these sources sit far from the camera where
a painted pool reads the same.

## 3. Recommendation

**B.** It is the only option where the owner's example works as asked: the lighthouse beam actually lights the scene
and the heroes, at the tiers that can afford it, while Low stays as cheap as today. A is the fallback that ships on
Low inside B anyway.

Proof plan after the pick: a real build (one workflow_dispatch after checking no main run is pending, L005) with the
smoke tour's night shots at High and Low (lighthouse lair, 22:00 real sky, a Hard night stop with lanterns, a boss
stage with braziers), plus the budget lines (`SBBUDGET lights=`) and frame times.

## 4. Prototype comparison (real build, 2026-12-01)

Branch `claude/step-151-night-lights`, CI run 46571622234 (Linux build, software GL), night tour `-sbShotsNight` at
2000x923 with the phone UI scale: 10-6 The Last Pyre, the lighthouse lair, 10-2 the torch avenue and I-2 at 22:00 under
the real sky, each as before / A / B / C at High and before / A / B at Low (35 shots, `unity-smoke/night` in the run's
`sigilbound-unity-smoke` artifact). The comparison page with every shot is a private Claude artifact the owner can open:
https://claude.ai/artifact/JboL3jcWGbrS7sx5LpVhLg

Prototype switch: `Client/NightLights.cs` (`NightLights.Option`, 0 for players), the character shaders' additional-light
loop (`_SigilExtraLights`, 0 by default) and the tour in `ShotsMode.NightTour`.

**What the shots show**

- The allied heroes stay as dark as before in every option. The fires stand 6–8 m from the ring, so their light lands on
  the ground and props around them, not on the heroes. The shared warm fill and moon turn were too weak to show.
- B and C light the scenery clearly (C strongest: crystals, torches, the pyre and braziers throw warm light). The
  lighthouse beam sweeps a bright patch across the sea. A's painted pools barely read from the battle camera.
- Light counts (SBBUDGET, High): the Last Pyre already has 8 lights today (its flaring torches and braziers), so B
  adds none there; the lighthouse goes 5 → 7 (B) / 9 (C); the torch avenue 2 → 5 (B) / 14 (C). Low stays at 2–3.

**Conclusion for the pick:** prop lighting (A/B/C) and hero readability are separate decisions. Readable heroes need
light aimed at the ring itself (a soft moonlight key on the ring or a stronger night fill in the hero shaders), which
costs about the same on every tier and can sit on top of any option. Recommendation: B plus that ring light, proven in
one more build.

## 5. Round 2: the owner's pick, C + ring moonlight (2026-12-01)

Owner pick: C for the scenery, a soft moonlight on the ring for the heroes, one more comparison build. Run 46579716974,
before / C / C+ring at High, before / C+ring at Medium and Low. Page: https://claude.ai/artifact/Adzaq8C5NPhAh7x6MdKSYD

- C real lights per tier: Low 0 (painted pools only), Medium 6, High 12, Ultra 12. Light counts (SBBUDGET): High pyre
  8 → 21, torches 2 → 15, lighthouse 5 → 10; Medium 2–3 → 9–10; Low 2–3 → 3–4 (the ring light only).
- Ring moonlight (`NightLights.Ring`): one cool spot from above and behind the camera onto the ring, every tier.
  Heroes take it but it is too weak: measured on the shots, Vex +15–20 %, Morwenna about +10 %; they still read dark.
  Low's grey look is Low without post-processing, not the ring light.
- Next suggested step: about 4x the ring intensity with a tighter cone (light on the heroes, not the scenery), one build.

## 6. Round 3: stronger ring light vs hero shader fill (2026-12-01)

Owner: "both, compared", heroes "clearly readable". Run 46588285725: before / C + ring (5.5 at the heroes, 46° cone)
/ C + hero shader fill (`NightLights.HeroFill`, cool fill 0.42/0.48/0.62 from the camera side) at High, Medium and Low.
Page: https://claude.ai/artifact/DqX5soEALTAkKUQNdxHWGn

- Neither makes Ulfgar, Morwenna or Vex read. The ring brightens the floor; the fill barely shows. Their outfits are
  near-black, and light times near-black stays near-black (lesson L104). Azura reads in every variant.
- Suggested next: an element-colour edge glow on heroes at night (the shaders' existing `_Rim`, turned up at night),
  with C for the scenery. No light cost, not a combat change.

## 7. Round 4: night edge glow on the heroes (2026-12-01)

Owner: "edge glow + ring", two strengths. Run 46734909185: before / C + edge glow 0.6 / C + edge glow 1.4 / the same two
with round 3's ring light, at High, Medium and Low (65 shots). Page: https://claude.ai/artifact/DdhqWim4q4zwC9q5eSAgMP

- The edge glow (`NightLights.EdgeGlow` -> `_SigilNightRim` in both character shaders: an extra element-colour rim all
  round the silhouette, `smoothstep(0.3, 0.9, 1 - n.v)`, no up-facing bias) makes Ulfgar, Morwenna and Vex read at every
  tier, Low included. No light cost; 0 by day. Enemies get it too, in their pink Hollow rim colour (matches their outline).
- The ring light adds little once the edge glow is on, and costs one light on every tier.
- Suggested final version: C for the scenery + edge glow, no ring. Strength is the owner's pick (0.6 subtle, 1.4 strong).

## 8. Shipped version (2026-12-01)

Owner pick: C for the scenery plus the subtle edge glow (0.6), no ring light. `NightLights.Option = 3` and
`NightLights.EdgeGlow = EdgeSubtle` are the defaults; the night tour (`-sbShotsNight`) now shoots before vs final at High,
Medium and Low and logs `SBNIGHTFRAME` (median and p90 frame ms, before vs final in the same build).

Proof build: run 46748559948 (all jobs green; main tour DONE 1270, night tour 26 shots, every battle started). The
main tour's own night shots (`87-sky-ny-2200`, `76-story-light-6`) now show the edge glow by default.

Frame cost, before vs final, same build (`SBNIGHTFRAME` median ms; CI software GL, so read the ratio, not the ms):

| Scene | High | Medium | Low |
|---|---|---|---|
| 10-6 The Last Pyre | 180 -> 205 (+14 %) | 107 -> 124 (+16 %) | 67 -> 68 (+2 %) |
| Lighthouse | 166 -> 181 (+10 %) | 100 -> 117 (+16 %) | 62 -> 61 (0 %) |
| 10-2 Torch avenue | 171 -> 192 (+12 %) | 103 -> 119 (+16 %) | 57 -> 59 (+3 %) |
| I-2 at 22:00 (no fire props) | 169 -> 159 (0 %) | 103 -> 104 (+2 %) | 54 -> 55 (+1 %) |

Light counts (SBBUDGET): High pyre 8 -> 20, torches 2 -> 14, lighthouse 5 -> 9; Medium 3 -> 9; Low unchanged (the edge
glow costs nothing). Low and plain night stops are free; Medium and High pay about 10-16 % on stages with fire props, on
the CPU renderer. **Not yet measured on the S26+:** the 60 fps check needs the phone (build with this branch, phone check
at High on 10-6 at night). If it misses 60, the first lever is CBudget (High 12 -> 6 lights).
