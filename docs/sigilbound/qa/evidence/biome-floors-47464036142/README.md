# Biome floors, batch 1: before/after from a real build (PR #118, build 47464036142)

Build: run 47464036142 on 7c3212e9 (branch aaa/biome-floors). "Before" frames come from build 47457179711 (#111, the
same shots without the floors). Screen: the owner's S26+ size (2000x923) for the arena previews; the Forge pair is the
lighting tour's Forge battle on High.

## Sheets for the owner
1. `1-floors.jpg`: Saltreach Harbor (cobbled quay with planks and a kerb), Black Fens (moss, mud and dark pools), Ember
   Groves (grey ash plates with glowing cracks, so red heroes no longer stand on red ground), Storm Coast (wet shingle),
   and the Sigil Forge's floor edge (before: a hard straight edge; after: it ends stone by stone in the ground).
2. `2-harbor-props.jpg`: the harbor lighthouse stage with the quay floor, the new boarded crate and the roped pier posts
   that replace the grey blockout props.

Not in this build's shots: Stormcrown Heights' crag floor (the offline preview is in `../biome-floors-batch1/`).

## Found in this build and fixed before the next one (lesson L180)
- **Paint time.** Floored arenas painted in 1.5-2.1 s on CI (plain ones ~0.35 s; the Titan 1.16 s against 0.39 s). The
  ground now paints its rows on all CPU cores. The next build's SBPERF lines will show the new cost.
- **Titan arena.** A thin glowing ring round the whole floor (the crater wall's lava foot strip) read as the "horizon
  curve" the owner asked to lose. The strip is gone; the floor's lava seams run hot in a ragged band under the walls.
- **Heal.** The green heal discs are gone, but the shields that come with a team heal still drew a rune ring under every
  hero (and buffs a gold disc). Both are now glows facing the camera, with no disc on the ground.
- **Home at night.** The campfire stood under the nav bar (Home's camera is fitted to the team), and the night lights
  overwrote the camp's warm light, so the team read cool. The fire now stands just in front of the team and the camera
  frames it; the camp's firelight and back moon are applied last, with a subtler element glow.

The Titan, heal and Home day/dusk/night sheets therefore come from the next build.
