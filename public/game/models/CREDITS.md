# 3D model credits

All models in this folder are by **Quaternius** (https://quaternius.com), released under
**CC0 1.0** (public domain). Credit isn't required; we give it anyway.

| File | Original model page (lists Public Domain / CC0) |
|---|---|
| `hooded_adventurer.glb` | https://poly.pizza/m/y9KWOVG21R |
| `adventurer.glb` | https://poly.pizza/m/5EGWBMpuXq |
| `monarch.glb` | https://poly.pizza/m/I1gTjmuK2m |
| `yeti.glb` | https://poly.pizza/m/ceRHrn8HHE |

These copies are mesh-optimized (meshopt compression), taken from the CC0 npm package
`@netforge/asset-library-files` 0.2.0. Its NOTICE traces each file to the Quaternius
upload above. The game recolors the models in code for each hero.

CC0 1.0 legal code: https://creativecommons.org/publicdomain/zero/1.0/legalcode

## Animations: `anims_ual.json`

Seven clips (Spell_Simple_Enter / Shoot / Exit / Idle_Loop, Hit_Chest, Hit_Head, Death01) from
**Quaternius, Universal Animation Library (Standard / free tier)**, CC0 1.0.
Original pages: https://quaternius.com/packs/universalanimationlibrary.html and
https://quaternius.itch.io/universal-animation-library.

The source files came from a GitHub mirror that redistributes the free CC0 tier unmodified:
https://github.com/J-Ponzo/gltf-universal-animation-library (commit e24c23cf, 2025-06-10), with the
pack's CC0 LICENSE file. **Before a store release, re-download from quaternius.com or itch and
confirm the clips match.**

The clips are retargeted from the pack's Rigify (`DEF-*`) rig onto our character rig and baked to
JSON by `tools/anim-retarget` (rotations for 20 bones, plus hips and feet positions; 24 fps).

## Unity-only bodies: `women_medieval.glb`, `women_witch.glb`, `women_adventurer.glb`

The Medieval, Witch and Adventurer characters from **Quaternius, Ultimate Modular Women (April 2022)**,
CC0 1.0 (pack licence file: `godot/models/women_LICENSE.txt`). Original page: https://quaternius.com.
The source files came from a public GitHub repository that redistributes the pack unmodified with its
licence (github.com/flawlesshappiness/EmotionCreatures, `Assets/Quaternius/Ultimate Modular Women - April 2022`);
converted from glTF to GLB without other changes. The female heroes' baked models are built on them
(phase E, step 45).

## Unity-only clips for the high-detail rig: `ubc_anims.glb` (phase F/G)

The file holds 414 clips. 46 of them are all the clips of **Quaternius, Universal Animation Library (Standard / free tier)**, CC0 1.0, from the same GitHub mirror as above (github.com/J-Ponzo/gltf-universal-animation-library, `glTF/AnimationLibrary_Godot_Standard.gltf`, with the pack's CC0 LICENSE). Retargeted onto the Universal Base Characters 65-joint skeleton by `unity/Tools~/blenderforge/ual_retarget.py` (world-space rotation deltas per bone; hips translation scaled by leg length). **Before a store release, re-download from quaternius.com or itch and confirm the clips match.**

The other 22 clips are the project's own, keyed in Blender on the same skeleton by
`unity/Tools~/blenderforge/make_clips.py`: Defeat_Slump, Spear_Thrust, Hit_Kneel, Ult_LeapSlam, Ult_Whirlwind,
Ult_Overhead, Ult_DashStrike, Ult_Uppercut, Ult_GroundPound, Ult_Channel, Ult_Volley, Ult_Twirl, Ult_Blessing and
Ult_TwinFlurry (no motion capture or outside animation), and the gown copies Walk_Gown_Loop, Ult_Channel_Gown, Spear_Thrust_Gown, Death01_Gown, Spell_Simple_Shoot_Gown,
Hit_Chest_Gown, Hit_Head_Gown, Interact_Gown and Defeat_Slump_Gown (the same clips with the leg turns capped by `unity/Tools~/blenderforge/gown_clips.py`, so the feet
stay under a floor-length gown). `Tests~/CreditsTests.cs` checks that every clip in
`AnimStyle.HdClips` past the first 46 is named here.

Gloam Barrowgate's moves are the project's own, keyed on his own skeleton by `unity/Tools~/blenderforge/gloam_moves.py` and `gloam_set.py` (`gloam_anims.glb`; copies for the shared skeleton are in this file): Sig_Gloam_Idle, Sig_Gloam_Walk, Sig_Gloam_Run, Sig_Gloam_BarrowRake, Sig_Gloam_RisingClaw, Sig_Gloam_Roar, Sig_Gloam_LockTheDoors, Sig_Gloam_LanternFlare, Sig_Gloam_Hit, Sig_Gloam_BigHit, Sig_Gloam_HitHead, Sig_Gloam_Death, Sig_Gloam_Defeat, Sig_Gloam_Win, Sig_Gloam_Block, Sig_Gloam_Flourish, Sig_Gloam_Stun.

The heroes' own clips (hero action sets by rarity, `Core/Kit/HeroActions.cs`) are the project's own too, keyed in Blender on the same skeleton by `unity/Tools~/blenderforge/make_hero_clips.py` and merged into the file by `unity/Tools~/models/merge_clips.mjs` (no motion capture or outside animation): Sig_Kettle_Idle, Sig_Kettle_HookSlash, Sig_Aveline_ShuttleStrike, Sig_Aveline_WovenGale, Sig_Aveline_FourWinds, Sig_Aveline_Win, Sig_Aveline_Flourish, Sig_Aveline_Idle, Sig_Obrecht_PokerSlam, Sig_Obrecht_RakeOut, Sig_Obrecht_Hearthguard, Sig_Obrecht_FlueRoar, Sig_Obrecht_Win, Sig_Obrecht_Flourish, Sig_Obrecht_Idle, Sig_Nyssa_DuskSlash, Sig_Nyssa_WingCut, Sig_Nyssa_EyesInTheDark, Sig_Nyssa_DeathmothStrike, Sig_Nyssa_Win, Sig_Nyssa_Flourish, Sig_Nyssa_Idle, Sig_Wick_LampSpark, Sig_Wick_HearthRite, Sig_Wick_KindleAll, Sig_Wick_Win, Sig_Wick_Flourish, Sig_Wick_Idle, Sig_Pyrrhus_SunderBash, Sig_Pyrrhus_AnvilFall, Sig_Pyrrhus_FlameBulwark, Sig_Pyrrhus_SunderQuake, Sig_Pyrrhus_Win, Sig_Pyrrhus_Flourish, Sig_Pyrrhus_Idle, Sig_Leofric_TideThrust, Sig_Leofric_FlukeSlam, Sig_Leofric_SeaWall, Sig_Leofric_Breach, Sig_Leofric_Win, Sig_Leofric_Flourish, Sig_Leofric_Idle, Sig_Aldric_TwinStrike, Sig_Aldric_SecondCut, Sig_Aldric_SecondShadow, Sig_Aldric_EclipseWall, Sig_Aldric_Win, Sig_Aldric_Flourish, Sig_Aldric_Idle, Sig_Ondessa_MireGrasp, Sig_Ondessa_WispRing, Sig_Ondessa_DrownTheLight, Sig_Ondessa_Win, Sig_Ondessa_Flourish, Sig_Ondessa_Idle, Sig_Nocturne_NightEdge, Sig_Nocturne_Reap, Sig_Nocturne_EclipseStrike, Sig_Nocturne_HuntersEnd, Sig_Nocturne_Win, Sig_Nocturne_Flourish, Sig_Nocturne_Idle, Sig_Aelira_TidalGrace, Sig_Aelira_QueensTide, Sig_Aelira_SunkenCrown, Sig_Aelira_Win, Sig_Aelira_Flourish, Sig_Aelira_Idle, Sig_Morwenna_AbyssalTouch, Sig_Morwenna_DrownInDark, Sig_Morwenna_Win, Sig_Morwenna_Flourish, Sig_Morwenna_Idle, Sig_Ulfgar_WallBash, Sig_Ulfgar_AxeHew, Sig_Ulfgar_HoldLine, Sig_Ulfgar_Avalanche, Sig_Ulfgar_Win, Sig_Ulfgar_Flourish, Sig_Ulfgar_Idle, Sig_Azura_StarThrust, Sig_Azura_TidalCrash, Sig_Azura_AbyssalSpear, Sig_Azura_Win, Sig_Azura_Flourish, Sig_Azura_Idle, Sig_Vaelith_PyreBrand, Sig_Vaelith_Ashwake, Sig_Vaelith_CinderRain, Sig_Vaelith_LastPyre, Sig_Vaelith_Win, Sig_Vaelith_Flourish, Sig_Vaelith_Idle, Sig_Solenne_SunHammer, Sig_Solenne_DawnVigil, Sig_Solenne_SaintsLight, Sig_Solenne_Win, Sig_Solenne_Flourish, Sig_Solenne_Idle, Sig_Ashmira_WardenIdle, Sig_Ashmira_SeedToss, Sig_Ashmira_Grace, Sig_Ashmira_Win, Sig_Ashmira_Flourish, Sig_Ashmira_Ignite, Sig_Ashmira_QueenIdle, Sig_Ashmira_SeedBlade, Sig_Ashmira_RisingCut, Sig_Ashmira_Blaze, Sig_Ashmira_Ripen, Sig_Ashmira_Pyre, Sig_Ilsabet_CometLash, Sig_Ilsabet_Backswing, Sig_Ilsabet_MeteorRing, Sig_Ilsabet_Starfall, Sig_Ilsabet_Win, Sig_Zephyrine_WindEdge, Sig_Zephyrine_TwinCut, Sig_Zephyrine_GaleDance, Sig_Zephyrine_ThousandWinds, Sig_Zephyrine_Win, Sig_Zephyrine_Flourish, Sig_Zephyrine_Run, Sig_Seraphine_BellToll, Sig_Seraphine_SeventhBell, Sig_Seraphine_Requiem, Sig_Seraphine_Win, Sig_Seraphine_Flourish, Sig_Stormbearer_GaleBash, Sig_Stormbearer_StormThrust, Sig_Stormbearer_Aegis, Sig_Stormbearer_Tempest, Sig_Stormbearer_Win, Sig_Stormbearer_Flourish, Sig_Stormbearer_Block, Sig_Kaelith_ShadowOrb, Sig_Kaelith_Regalia, Sig_Kaelith_EclipseTide, Sig_Kaelith_Win, Sig_Kaelith_Flourish, Sig_Kaelith_DuskReach, Sig_Kaelith_Glide, Sig_Kaelith_Hit, Sig_Kaelith_BigHit, Sig_Kaelith_Defeat, Sig_Zephyrine_Idle, Sig_Seraphine_Idle, Sig_Stormbearer_Idle, Sig_Kaelith_Idle, Sig_Ilsabet_Flourish, Sig_Ilsabet_Idle, and her flail held in its guard through the shared walk, jog, hits, death and defeat (copies of those clips with her right arm re-posed: Sig_Ilsabet_Walk, Sig_Ilsabet_Run, Sig_Ilsabet_Hit, Sig_Ilsabet_BigHit, Sig_Ilsabet_HitHead, Sig_Ilsabet_Death, Sig_Ilsabet_Defeat, Sig_Ilsabet_Support, Sig_Ilsabet_Shoot).

Ansel's, Dorian's, Ysolde's, Ambrose's and Bastian's own clip sets (2026-12-18) are the project's own as well, keyed by the template `unity/Tools~/blenderforge/chain_set.py` (run inside make_hero_clips.py) on the same skeleton and merged by merge_clips.mjs; Idle, Strike, Strike2, Cast, Ult, Win and Flourish are authored, the rest are copies of the shared clips with the weapon arm re-posed into its carry. No motion capture or outside animation: Sig_Ansel_Idle, Sig_Ansel_Strike, Sig_Ansel_Strike2, Sig_Ansel_Cast, Sig_Ansel_Ult, Sig_Ansel_Win, Sig_Ansel_Flourish, Sig_Ansel_Walk, Sig_Ansel_Run, Sig_Ansel_Hit, Sig_Ansel_BigHit, Sig_Ansel_HitHead, Sig_Ansel_Death, Sig_Ansel_Defeat, Sig_Ansel_Support, Sig_Ansel_Shoot; Sig_Dorian_Idle, Sig_Dorian_Strike, Sig_Dorian_Strike2, Sig_Dorian_Cast, Sig_Dorian_Ult, Sig_Dorian_Win, Sig_Dorian_Flourish, Sig_Dorian_Walk, Sig_Dorian_Run, Sig_Dorian_Hit, Sig_Dorian_BigHit, Sig_Dorian_HitHead, Sig_Dorian_Death, Sig_Dorian_Defeat, Sig_Dorian_Support, Sig_Dorian_Shoot; Sig_Ysolde_Idle, Sig_Ysolde_Strike, Sig_Ysolde_Strike2, Sig_Ysolde_Cast, Sig_Ysolde_Ult, Sig_Ysolde_Win, Sig_Ysolde_Flourish, Sig_Ysolde_Walk, Sig_Ysolde_Run, Sig_Ysolde_Hit, Sig_Ysolde_BigHit, Sig_Ysolde_HitHead, Sig_Ysolde_Death, Sig_Ysolde_Defeat, Sig_Ysolde_Support, Sig_Ysolde_Shoot, Sig_Ambrose_Idle, Sig_Ambrose_Strike, Sig_Ambrose_Strike2, Sig_Ambrose_Cast, Sig_Ambrose_Ult, Sig_Ambrose_Win, Sig_Ambrose_Flourish, Sig_Ambrose_Walk, Sig_Ambrose_Run, Sig_Ambrose_Hit, Sig_Ambrose_BigHit, Sig_Ambrose_HitHead, Sig_Ambrose_Death, Sig_Ambrose_Defeat, Sig_Ambrose_Support, Sig_Ambrose_Shoot, Sig_Ambrose_Stun; Sig_Bastian_Idle, Sig_Bastian_Strike, Sig_Bastian_Strike2, Sig_Bastian_Cast, Sig_Bastian_Ult, Sig_Bastian_Win, Sig_Bastian_Flourish, Sig_Bastian_Walk, Sig_Bastian_Run, Sig_Bastian_Hit, Sig_Bastian_BigHit, Sig_Bastian_HitHead, Sig_Bastian_Death, Sig_Bastian_Defeat, Sig_Bastian_Support, Sig_Bastian_Shoot. Vorgrim's fall (Sig_Vorgrim_Death, 2026-12-22) joins two of the file's own clips with `unity/Tools~/blenderforge/arm_clips.py`.

Clemence Brightlens (2026-12-23) is built by hand at no cost, with no generator and no paid service: head and body are shaped from the CC0 base body above, and her armour, hair, sword, lens shield and all textures are the project's own work, made by the scripts in `unity/Tools~/blenderforge/hand/` (build_clemence.sh). Her clips are the shared CC0 clips with only her arms turned to keep blade and shield clear of her (hand/arm_clear.py): Sig_Clemence_Ready, Sig_Clemence_Walk, Sig_Clemence_Run, Sig_Clemence_Strike, Sig_Clemence_Cast, Sig_Clemence_Support, Sig_Clemence_Ult, Sig_Clemence_Hit, Sig_Clemence_BigHit, Sig_Clemence_HitHead, Sig_Clemence_Death, Sig_Clemence_Defeat, Sig_Clemence_Win, Sig_Clemence_Flourish, Sig_Clemence_Block.

Hobb Lanternjaw (2026-12-23) is built by hand at no cost, with no generator and no paid service: head, hands and body are shaped from the CC0 base body above, and his helm, beard, lantern, coat, plates, club, shield and all textures are the project's own work, made by the scripts in `unity/Tools~/blenderforge/hand/` (build_hobb.sh). His clips are the shared CC0 clips with only his arms, chin and shield fist turned (hand/arm_clear.py): Sig_Hobb_Ready, Sig_Hobb_Walk, Sig_Hobb_Run, Sig_Hobb_Strike, Sig_Hobb_Hit, Sig_Hobb_BigHit, Sig_Hobb_HitHead, Sig_Hobb_Death, Sig_Hobb_Defeat, Sig_Hobb_Block, Sig_Hobb_Stun, Sig_Hobb_Cast, Sig_Hobb_Support, Sig_Hobb_Win, Sig_Hobb_Flourish.

Gorrum Slagheart (2026-12-24) is built by hand at no cost, with no generator and no paid service: head, hands and body are shaped from the CC0 base body above, and his horned helm, beard, pauldron, belt, kilt, hammer, muscles and all textures are the project's own work, made by the scripts in `unity/Tools~/blenderforge/hand/` (build_gorrum.sh). His clips are the shared CC0 clips with only his arms and chin turned (hand/arm_clear.py): Sig_Gorrum_Ready, Sig_Gorrum_Walk, Sig_Gorrum_Run, Sig_Gorrum_Strike, Sig_Gorrum_Hit, Sig_Gorrum_BigHit, Sig_Gorrum_HitHead, Sig_Gorrum_Death, Sig_Gorrum_Defeat, Sig_Gorrum_Block, Sig_Gorrum_Stun, Sig_Gorrum_Cast, Sig_Gorrum_Support, Sig_Gorrum_Win, Sig_Gorrum_Flourish.

Silas Penumbra (2026-12-24) is built by hand at no cost, with no generator and no paid service: head, hands and body are shaped from the CC0 base body above, and his hair, cowl, mantle, cloak, tunic, boots, great key, moon shield and all textures are the project's own work, made by the scripts in `unity/Tools~/blenderforge/hand/` (build_silas.sh). His clips are the shared CC0 clips with only his arms, chin and shield fist turned (hand/arm_clear.py): Sig_Silas_Ready, Sig_Silas_Walk, Sig_Silas_Run, Sig_Silas_Strike, Sig_Silas_Hit, Sig_Silas_BigHit, Sig_Silas_HitHead, Sig_Silas_Death, Sig_Silas_Block, Sig_Silas_Stun, Sig_Silas_Cast, Sig_Silas_Support, Sig_Silas_Win, Sig_Silas_Flourish.

Faelan Galeheart (2026-12-24) is built by hand at no cost, with no generator and no paid service: head, hands and body are shaped from the CC0 base body above, and his hair, beard, feathers, war horn, straps, belt, kilt, boots, spear and all textures are the project's own work, made by the scripts in `unity/Tools~/blenderforge/hand/` (build_faelan.sh). His clips are the shared CC0 clips and the project's own Spear_Thrust, Hit_Kneel and Ult_Blessing with only his arms and chin turned (hand/arm_clear.py): Sig_Faelan_Ready, Sig_Faelan_Walk, Sig_Faelan_Run, Sig_Faelan_Strike, Sig_Faelan_Hit, Sig_Faelan_BigHit, Sig_Faelan_HitHead, Sig_Faelan_Death, Sig_Faelan_Block, Sig_Faelan_Stun, Sig_Faelan_Cast, Sig_Faelan_Support, Sig_Faelan_Ult, Sig_Faelan_Win, Sig_Faelan_Flourish.

Edda Ashoath (2026-12-25) is sculpted by script from the project owner's own 18 concept pictures, at no cost, with no 3D generator and no paid service: head and body are shaped from the CC0 base body above to match the pictures, the colours of her face come from those pictures, and her armour, braid, mace and all other textures are the project's own work, made by the scripts in `unity/Tools~/blenderforge/hand/edda/` (build_edda.sh). Her portrait is cut from the same pictures (hand/edda/portrait.py). Her clips are the shared CC0 clips and the project's own Hit_Kneel and Ult_GroundPound with only her arms and chin turned (hand/arm_clear.py): Sig_Edda_Ready, Sig_Edda_Walk, Sig_Edda_Run, Sig_Edda_Strike, Sig_Edda_Cast, Sig_Edda_Support, Sig_Edda_Ult, Sig_Edda_Hit, Sig_Edda_BigHit, Sig_Edda_HitHead, Sig_Edda_Death, Sig_Edda_Defeat, Sig_Edda_Win, Sig_Edda_Flourish, Sig_Edda_Block, Sig_Edda_Stun.

## High-detail heroes: kit parts (Universal Base Characters and Modular Character Outfits)

The high-detail heroes that are not image-to-3D meshes (below) are dressed from **Quaternius, Universal Base
Characters** and **Quaternius, Modular Character Outfits - Fantasy** (Source editions), **CC0 1.0**. Original pages:
https://quaternius.itch.io/universal-base-characters and https://quaternius.itch.io/modular-character-outfits-fantasy.
The pieces came from a public GitHub repository that redistributes the CC0 Source-edition exports with their licence
files and a SHA256SUMS list (github.com/slopwarefactory/terra, `art/characters/quaternius/`); every file matched
that list on download (`godot/models/ubc/README.md`, with each folder's `License_Source.txt`). The heroes are
assembled, recoloured and painted for the game by `unity/Tools~/blenderforge`; textures are scaled down for phones.
All high-detail heroes share the Universal Base Characters 65-joint skeleton.

Kit held items and carried props (weapons, shields, the figurehead shield, the hourglass, lanterns, horns) are built in
code by `unity/Tools~/blenderforge/kit_props.py` and `kit_acc.py` and painted by the game's own bakes; they are the
project's own work. `prop_swap.py` swaps one into a shipped hero in place (2026-12-13: Kaija, Hendrick, Dunstan,
Saoirse, Mabon, Merrit, Wren).

## Titan and creature clips (project-made)

The Titan's 11 clips (Titan_Idle, Titan_Walk, Titan_Slam, Titan_Sweep, Titan_Leap, Titan_Land, Titan_Breath,
Titan_Roar, Titan_Hit, Titan_HitBig, Titan_Collapse; `heroes_hd/titan_clips.json`) are keyed in code by
`unity/Tools~/blenderforge/titan_moves.py`. Vessa Silkmourne's creature clips are generated by
`unity/Tools~/blenderforge/creature.py` and `creature_gait.py` (a procedural gait). Both are the project's own work.

## Generated hero data (project-made)

`heroes_hd/index*.txt`, `body.json`, `titan.json` and the low-detail meshes `*_LOD1.sbl` and `*_LOD2.sbl` are written by
`unity/Tools~/models/prepare-models.mjs` (meshoptimizer simplification, MIT, as a build tool) from the heroes' own
meshes. They carry the licence of the hero they were made from.

## Image-to-3D hero meshes (new heroes, 2026-11-27)

Base meshes for Vorgrim Ashscale, Talvo Brassfang, Wystan Quillmere, Crusk Brineclaw and Hartwin
Sunhorn were generated by the owner from the owner's own concept art with **TRELLIS** (Microsoft,
MIT license; https://github.com/microsoft/TRELLIS) on the public Hugging Face Space
`trellis-community/TRELLIS` (free ZeroGPU tier). The concepts and the resulting meshes are the
project's own art; TRELLIS is a tool, not a content source. The meshes are cleaned, rigged to the
UBC skeleton and skinned in Blender (`unity/Tools~/blenderforge`). Any mesh made with another
generator (e.g. Hunyuan3D or Tripo) must have its tool, licence and any attribution added here
before it ships.

Later meshes (2026-11-27) for Crusk Brineclaw (regenerated), Nyssa Duskwing, Vessa Silkmourne,
Brannoc, Vex, Aurex, Odo and 27 more roster heroes (remodelled to match their portraits) and the Titan were generated from
front images the owner approved through fal.ai's hosted **`fal-ai/trellis`** endpoint, which runs the
same MIT-licensed TRELLIS model as a paid API call; the outputs are the project's own art on the same
terms as above.

Re-rig 2026-12-03: Nettle Quickfinch re-rigged from his existing fal.ai `fal-ai/trellis` mesh (no new generation): joints
re-measured on the generated pose, tail on a spring chain; same terms as above.

Regenerated 2026-12-05: Nettle Quickfinch from new front images (from his portrait) made with Google Gemini
(`gemini-2.5-flash-image`): a base body and his pack, dagger and tail each as its own image (after review the dagger made again with a broad blade, and the body twice more: closed fists, then the hood pushed back off his face), turned into meshes with
fal.ai `fal-ai/trellis` (MIT model); same terms. Sources in unity/Tools~/artgen/sources/nettle.

Remodels 2026-12-03: Brega Ironmoss, Barley Fleecewell and Odo Mudlark from new front images (owner picks
from their portraits) made with fal.ai `fal-ai/nano-banana` (Google Gemini image model, the portrait as reference): a base body and each
held item as its own image, turned into meshes with fal.ai `fal-ai/trellis` (MIT model); same terms. Sources in
unity/Tools~/artgen/sources/<id>.
Wenna Shellback (2026-12-05 to 2026-12-11): her body as its own image and mesh the same way (fal.ai `fal-ai/nano-banana`, her portrait
as reference; fal.ai `fal-ai/trellis`); same terms. Her coral club is modelled by the project (`unity/Tools~/blenderforge/wenna_club.py`), and
her colours are corrected by `card_finish_wenna.py`.

Kettle Gravejaw (2026-12-04 to 2026-12-11) the same way: his body, one right fist (the left is its mirror) and one grave hook each
their own image and mesh (fal.ai `fal-ai/nano-banana`, his portrait or body concept as reference; fal.ai `fal-ai/trellis`); same
terms. Colour corrections and the hidden inner thighs are the project's own (`unity/Tools~/blenderforge/card_finish_kettle.py`).

Magister Fabian Orrery (2026-12-05 to 2026-12-13): his body and his orrery as their own images and meshes the same way (fal.ai
`fal-ai/nano-banana`, his portrait as reference; fal.ai `fal-ai/trellis`); same terms. Eyes, colour corrections and the parted head are
the project's own (`unity/Tools~/blenderforge/build_fabian.sh`). Images, prompts and raw meshes: `unity/Tools~/artgen/sources/fabian/`.


Holt Ironpot's body again (2026-12-11), from his portrait card: concept images generated with Google Gemini, 3D model with fal.ai TRELLIS (MIT);
his fur is now part of the body, his cauldron and ladle are the 2026-12-04 ones.
Holt Ironpot (2026-12-04) the same way: a body without his fur mantle, the mantle, his cauldron and his ladle each their own
image and mesh (fal.ai `fal-ai/nano-banana`, the portrait concept as reference; fal.ai `fal-ai/trellis`); same terms.
Remodel wave R1 (repairs, 2026-12-04): Marrow Cinderhulk, Fennick Sootpaw, Astrid Windrider and Caspian Deepwell the same
way (concepts from their portraits with fal.ai `fal-ai/nano-banana`, owner picks; a base body and each separate part - Fennick's
rocket pack and pole, Marrow's pillar, Astrid's glider wings and spear, Caspian's trident - its own image and fal.ai `fal-ai/trellis`
mesh; Marrow's body was made again in a T-pose from his concept); same terms.

Vorgrim Ashscale full rebuild (2026-12-13, owner option B): a cape-less, tail-less, weaponless base body and his greatsword as
images made with Google Gemini (gemini-3-pro-image-preview), his cape alone as an image made with fal.ai `fal-ai/nano-banana`
(his concept sheet as the reference), and the body, sword and cape meshes made with fal.ai TRELLIS (MIT) from those images;
prompts, cut-outs and models in `unity/Tools~/artgen/sources/vorgrim/`. Rigged and assembled by
`unity/Tools~/blenderforge/build_vorgrim.sh`; the tail is procedural. Same terms; the model is the project's own art.

Vorgrim Ashscale body regenerated from his card (2026-12-21, owner decision): a new base-body concept made with Google Gemini
(gemini-3-pro-image-preview, edit of the 12-13 concept toward the portrait: curved horns, dragon face, the lava star and cracks on
the breastplate, a dragon-head pauldron on his left shoulder), background cleaned to flat grey, and one body mesh made with
fal.ai `fal-ai/trellis-2` (TRELLIS.2, MIT; 1024, 4096 texture, seed 21) from it. Remeshed to one closed skin and repainted from
the concept by `blenderforge/paint_vorgrim.py` (projection on the front, steel lifted for game light, glow and metal maps); the
12-13 greatsword and cape are reused and the tail is procedural. Prompts, concept, remeshed body and camera fits in
`unity/Tools~/artgen/sources/vorgrim/v3/`; built by `blenderforge/build_vorgrim.sh`. Same terms; the model is the project's own art.

Remodels 2026-11-28: Wystan Quillmere (tunic robe) and Vorgrim Ashscale (half-cloak) from new front images made
with Google Gemini (owner-approved prompts) and turned into meshes with fal.ai `fal-ai/trellis` (MIT model), same terms.

Remodel 2026-11-30: Aveline Skyloom from a new front image (owner's pick D of four) made with Google's Gemini image
model through fal.ai's hosted **`fal-ai/nano-banana`** endpoint (owner-approved prompt, her own portrait as the
reference), turned into a mesh with fal.ai `fal-ai/trellis` (MIT model), same terms. Wing, braid and gown-back texels
are repainted from that image (`unity/Tools~/blenderforge/i3d_aveline_fix.py`, SciPy and Pillow as tools); the image,
cut-out, prompt and raw mesh are in `unity/Tools~/artgen/sources/aveline/`. The model is the project's own art.

Rebuild 2026-12-11 (hero pipeline route (b), regen worker A): Ilsabet Cometheart, regenerated from her portrait: body generated (fal.ai nano-banana concept from the portrait, fal.ai TRELLIS mesh), the comet flail, shoulder rims and chest gem modelled in code (parts_ilsabet.py), the hip cloth and its texture made in code (cloth_ilsabet.py), face painted with fal.ai nano-banana over a render of her own head. Prompts, concepts and cut-outs are in `unity/Tools~/artgen/sources/ilsabet/`. The model is the project's own art, same terms.

## Juno Ashveil (regenerated from her portrait card, 2026-12-05)

Juno was rebuilt from a new front image made with Google Gemini (a project-written prompt from her portrait card) and
turned into a mesh with fal.ai `fal-ai/trellis` (MIT model), same terms as above; her face was given a detail pass from two
Gemini edits of close-up renders of her own model. Her skirt is built in code from a swatch made from her concept. Build:
`unity/Tools~/blenderforge/build_juno.sh`; prompts, cut-outs and raw meshes are in `unity/Tools~/artgen/sources/juno/`.

## Odo Mudlark (regenerated as a solid, 2026-12-05)

Odo was rebuilt from new front images made with Google Gemini (project-written prompts from his portrait card: the body
without a weapon, the club on its own) and turned into meshes with fal.ai `fal-ai/trellis` (MIT model), same terms as
above. Build: `unity/Tools~/blenderforge/build_odo.sh`; prompts, cut-outs and raw meshes are in
`unity/Tools~/artgen/sources/odo/`.

## Gale Stormbearer (regenerated from his portrait card, 2026-12-05)

Stormbearer was rebuilt from new front images made with Google Gemini (project-written prompts from his portrait card: the
body, the shield and the spear as separate images) and turned into meshes with fal.ai `fal-ai/trellis` (MIT model), same
terms as above; his face was given a detail pass from one Gemini edit of a close-up render of his own model. His cape is
built in code (`unity/Tools~/models/make_cape_sheet.mjs`) from a swatch made in code. Build:
`unity/Tools~/blenderforge/build_stormbearer.sh`; prompts, cut-outs and raw meshes are in `unity/Tools~/artgen/sources/stormbearer/`.

## Ashmira Emberseed (original hero, 2026-12-02)

Ashmira was designed from owner-supplied mood references, used as plain-word design notes only: no reference image went
into any generator. Her concept (owner pick D of four) was generated with Google Gemini from an owner-approved prompt.
Her body, cape, pomegranate and seed-blade images were generated with Google's Gemini image model through fal.ai's hosted
**`fal-ai/nano-banana`** endpoint, with her own concept as the reference, and turned into meshes with fal.ai
**`fal-ai/trellis`** (TRELLIS, Microsoft, **MIT licence**), same terms as above. Rigged and assembled in Blender
(`unity/Tools~/blenderforge/build_ashmira.sh`). The tail is built in code. Prompts are in
`docs/sigilbound/art/concepts_new/ashmira/`; cut-outs and raw meshes are in `unity/Tools~/artgen/sources/ashmira/`.
The model is the project's own art.
Close-up detail pass (2026-12-05): renders of her own model were repainted with Google's Gemini image model
(`gemini-2.5-flash-image`, her own portrait as the style reference) and projected back onto her shipped UVs with
`unity/Tools~/models/project_paint.mjs` (detail only; her palette comes from her shipped albedo). The prompts and the
2048 master are in `unity/Tools~/artgen/sources/ashmira/closeup/`. Her gold eyes are drawn in code (`paint_irises.py`) and projected the same way.
The cape's shoulder wrap and gold clasps and the closed sword hand are built in code from her own mesh
(`shoulder_cape.mjs`, `form_hands.mjs`, 2026-12-11; nothing generated).
Cape (2026-12-05): regenerated from her portrait with Google's Gemini image model and turned into a mesh with fal.ai
**`fal-ai/trellis`** (TRELLIS, Microsoft, **MIT licence**); sources in `unity/Tools~/artgen/sources/ashmira/cape2/`.
Rebuilt 2026-12-24 (PR of branch `claude/project-thread-m8uiqv`), nothing generated: body and face are the library base body, sculpted and painted in
code (Blender 4.2 and numpy, `unity/Tools~/blenderforge/hand/ashmira/`) after her own close-up painting above; horns, hair, cloak, clasps, boots, eyes and
teeth are built in code. Her pomegranate and seed-blade are still the 2026-12-02 meshes, re-placed in a hand that closes on them. The close-up
model (`unity/Tools~/models/heroes_cu/`) and the ordinary one come from the same scripts.

## Gloam Barrowgate (original hero, 2026-11-29)

**Gloam Barrowgate is dedicated to the memory of Sam Kieth.**

Gloam was resculpted on 2026-12-26 and again on 2027-01-01 at no cost, with no 3D generator and no paid service: his body, clothes, claws, paint
and all 17 of his moves are the project's own work, made by the scripts in `unity/Tools~/blenderforge/` (`gloam_body.py`,
`gloam_crown.py`, `gloam_paint.py`, `gloam_cloth.py`, `gloam_build.py`, `gloam_moves.py`). He is an original character; his big, inked, cartoon
shapes pay respect to Sam Kieth's way of drawing. The pictures the project owner gave as inspiration are not in the project
and nothing was traced or copied from them. His portrait is a picture of the model.

His companion Wisp is from the 2026-11-29 model: generated from a front image the owner approved (Google Gemini, owner's
prompt) through fal.ai's hosted **`fal-ai/trellis`** endpoint (TRELLIS, Microsoft, **MIT licence**), same terms as above.
The key ring is built in code. The tabard embroidery (the "Seal ring" monogram, "Sam Kieth" and "1963 – 2026")
and the R.I.P. heel are the project's own vector art (`unity/Tools~/artgen/sources/gloam/`), unchanged since that model;
the lettering uses glyph outlines of **Liberation Serif Bold** (SIL Open Font License 1.1;
only rendered into the texture, the font file is not shipped), read with **fontTools** (MIT).

## Spring bones (code)

Skirts, robes and coat tails on some high-detail heroes swing on spring-bone chains simulated at runtime by
`Core/SpringSolver.cs`. Its algorithm (Verlet tail, stiffness pull to the animated rest direction, drag, gravity,
length restore, sphere/capsule push-out, then rotate the bone onto the tail) follows **UniVRM**'s
`VRMSpringBone` (https://github.com/vrm-c/UniVRM), **MIT licence**, Copyright (c) 2020 VRM Consortium,
Copyright (c) 2018 Masataka SUMI for MToon. The C# here is our own re-implementation (no UniVRM source files are
included); the chains and weights are added to the meshes by `unity/Tools~/blenderforge/spring_rig.py`.
The physics standard (capes, hair, tails and other chains on every hero; `Core/Rig/RigChains.cs`,
`Client/SpringBones.cs`, `unity/Tools~/blenderforge/physics_classify.py` and `physics_rig.py`) also follows UniVRM
for its per-chain collider groups (VRMSpringBoneColliderGroup) and the sphere/capsule body colliders; the swing
limit, measured collider girth and dangling-part classifier are our own.

## Hero texture compression (code, 2026-11-28)

The high-detail heroes' textures ship as KTX2 (`*_HD_*.ktx2`), encoded at build time by `prepare-models.mjs`
with **ktx2-encoder** (https://github.com/gz65555/ktx2-encoder, **MIT licence**), which bundles a WebAssembly build
of **Basis Universal** (https://github.com/BinomialLLC/basis_universal, **Apache License 2.0**, Copyright (c)
2016-2026 Binomial LLC; "Basis Universal" is a trademark of Binomial LLC). The game transcodes them with
**KTX for Unity** (`com.unity.cloud.ktx`, **Apache License 2.0**, Copyright (c) 2023 Unity Technologies and the
KTX for Unity authors), which includes libktx and the Basis Universal transcoder (Apache License 2.0). The images
themselves are the heroes' own textures, on the same terms as above.

## Battlefield surfaces and leaf atlas (project-made, 2026-12-22)

The tiling ground, rock, stone, bark and wood textures and the leaf atlas in `unity/Assets/Resources/Surfaces/` are made in
code by the project (`unity/Tools~/scenery/surfaces.py`, numpy). No photo sources and no AI images.

## Ashmira's spell effect textures (project-made, 2026-12-24)

The fire, petal, leaf, seal, tree and ground textures in `unity/Assets/Resources/Fx/Ashmira/` are made in code by the project
(`unity/Tools~/artgen/ashmira_fx/`, a numpy fluid simulation and drawings). No photo sources and no AI images.

## Image-to-3D scenery landmarks (campaign scenes, 2026-11-28)

The 16 campaign landmarks in `unity/Assets/Resources/Scenery/Landmarks/` (drowned mill, cottage, wagon,
stilt hut, bell tower, Stormcrown crag, lighthouse, sea throne, sunken cathedral, king's barrow, toll
house, warehouse, chapel, shipwreck, gatehouse, cairn) were made from the project's own concept images
(Gemini, prompts describing the object only) through fal.ai's hosted **`fal-ai/trellis`** endpoint (the
MIT-licensed TRELLIS model). They are the project's own art; sources and prompts are in
`unity/Tools~/models/landmarks/`.

Five more in the same folder (glass spires, Hollow cavern, last pyre, drowned shrine, burning great tree) and the tree's
leaves are modelled and painted in code by the project (`unity/Tools~/scenery/sculpt_landmarks.py`). No AI images or models.

## Accessory: Hell's Puzzle (2026-11-29; ships in StreamingAssets/Models/accessories, 21 cm rebuild)

`unity/Tools~/models/accessories/hells_puzzle/SB_Acc_hells_puzzle.glb` is modelled procedurally in Blender
(`unity/Tools~/blenderforge/hells_puzzle/`) from the project's own concept: the closed-state reference image was made
with Google Gemini (owner-approved design A) and its glyphs repainted with our own; one reference mesh was made from it
with fal.ai's hosted **`fal-ai/trellis`** endpoint (the MIT-licensed TRELLIS model) and not used as geometry. Bone and
iron textures are projected from that image; the glyphs are the project's own. The glyph inpainting uses **OpenCV**
(Apache 2.0) and **Pillow** (MIT-CMU licence) as tools. The asset is the project's own art.

## Baked maps (`*_HD_ao.jpg`, derived `*_HD_normal.jpg`)

The ambient-occlusion maps and the normal maps of heroes without a Blender bake are made in this repository by
`unity/Tools~/models/bake-maps.mjs` from each hero's own mesh and albedo (PLAN step 154): no outside asset is used, and
they carry the licence of the hero they were made from.

## The home town (project-made, 2026-12-27)

The town on the Home page and its December dress (`unity/Assets/Resources/Town/`) are modelled, lit and painted in code by the
project (`unity/Tools~/scenery/town_*.py`), with Blender Cycles. No outside models, photos or AI images.
The treasure chest (`Skin/icons/chest.png`, 2026-12-31) is made the same way by `unity/Tools~/scenery/chest_icon.py`.

## Coverage (checked by `Tests~/CreditsTests.cs`)

Every file the game ships falls under a row of this table, of `unity/Assets/Resources/Audio/CREDITS.md` or of
`unity/Assets/Resources/CREDITS.md`. Files are paths under `unity/Assets/`; `*` matches any characters within one
folder name, and a `(code)` row credits code rather than a file. Section is a heading of the same file. Credit is the
line the in-game Settings > Credits > Licences page shows (`unity/Assets/Resources/Licences.txt`). The test fails when
a shipped file has no row, a file row matches nothing, a section is missing, or the page lacks a credit or the full
text of a licence a credit names. Add a row when you ship a new kind of file.

| Files | Section | Credit |
|---|---|---|
| `StreamingAssets/Models/hooded_adventurer.glbz` | 3D model credits | Quaternius, base characters (CC0 1.0) |
| `StreamingAssets/Models/adventurer.glbz` | 3D model credits | Quaternius, base characters (CC0 1.0) |
| `StreamingAssets/Models/monarch.glbz` | 3D model credits | Quaternius, base characters (CC0 1.0) |
| `StreamingAssets/Models/yeti.glbz` | 3D model credits | Quaternius, base characters (CC0 1.0) |
| `StreamingAssets/Models/anims_ual.json` | Animations: `anims_ual.json` | Quaternius, Universal Animation Library (CC0 1.0) |
| `StreamingAssets/Models/women_*.glb*` | Unity-only bodies: `women_medieval.glb`, `women_witch.glb`, `women_adventurer.glb` | Quaternius, Ultimate Modular Women (CC0 1.0) |
| `StreamingAssets/Models/ubc_anims.glb*` | Unity-only clips for the high-detail rig: `ubc_anims.glb` (phase F/G) | Quaternius, Universal Animation Library (CC0 1.0) |
| `StreamingAssets/Models/heroes_hd/SB_Hero_*.glb*` | High-detail heroes: kit parts (Universal Base Characters and Modular Character Outfits) | Quaternius, Universal Base Characters and Modular Character Outfits - Fantasy (CC0 1.0) |
| `StreamingAssets/Models/heroes_hd/SB_Hero_*.glb*` | Image-to-3D hero meshes (new heroes, 2026-11-27) | Hero and Titan meshes made with TRELLIS by Microsoft (MIT licence) from the project's own art |
| `StreamingAssets/Models/heroes_hd/SB_Hero_*.ktx2` | Hero texture compression (code, 2026-11-28) | KTX for Unity, libktx and Basis Universal (Apache License 2.0) |
| `StreamingAssets/Models/heroes_hd/*_LOD1.sbl` | Generated hero data (project-made) | Sigilbound (project art) |
| `StreamingAssets/Models/heroes_hd/*_LOD2.sbl` | Generated hero data (project-made) | Sigilbound (project art) |
| `Resources/TwoSided.txt` | Generated hero data (project-made) | Sigilbound (project art) |
| `StreamingAssets/Models/heroes_hd/index*.txt` | Generated hero data (project-made) | Sigilbound (project art) |
| `StreamingAssets/Models/heroes_hd/body.json` | Generated hero data (project-made) | Sigilbound (project art) |
| `Resources/HairFadeTile.bytes` | Fine hair fade (project-made, 2026-12-05) | Sigilbound (project art) |
| `Resources/HairTint.txt` | Fine hair fade (project-made, 2026-12-05) | Sigilbound (project art) |
| `Resources/GoldMapped.txt` | Generated hero data (project-made) | Sigilbound (project art) |
| `StreamingAssets/Models/heroes_hd/titan.json` | Generated hero data (project-made) | Sigilbound (project art) |
| `StreamingAssets/Models/heroes_hd/titan_clips.json` | Titan and creature clips (project-made) | Sigilbound (project art) |
| `StreamingAssets/Models/accessories/SB_Acc_hells_puzzle*` | Accessory: Hell's Puzzle (2026-11-29; ships in StreamingAssets/Models/accessories, 21 cm rebuild) | Sigilbound (project art) |
| `Resources/Surfaces/*.png` | Battlefield surfaces and leaf atlas (project-made, 2026-12-22) | Sigilbound (project art) |
| `Resources/Backdrops/*.png` | Battle backdrops (project-made, 2027-01-02) | Sigilbound (project art) |
| `Resources/Fx/Ashmira/*.png` | Ashmira's spell effect textures (project-made, 2026-12-24) | Sigilbound (project art) |
| `Resources/Town/*.bytes` | The home town (project-made, 2026-12-27) | Sigilbound (project art) |
| `Resources/Town/*.txt` | The home town (project-made, 2026-12-27) | Sigilbound (project art) |
| `Resources/Scenery/Landmarks/*.bytes` | Image-to-3D scenery landmarks (campaign scenes, 2026-11-28) | Hero and Titan meshes made with TRELLIS by Microsoft (MIT licence) from the project's own art |
| `(code) Core/SpringSolver.cs` | Spring bones (code) | Spring bones after UniVRM by the VRM Consortium (MIT licence) |

## Obrecht (rebuilt from his portrait card, 2026-12-11)

Obrecht was rebuilt from a new full-body image made with Google Gemini (project-written prompt from his portrait card) and an
image-to-3D mesh made with fal.ai TRELLIS. His brick chimney with its fire and his iron poker are built in code by the project
(`unity/Tools~/blenderforge/obr_parts.py`). Recipe: `unity/Tools~/blenderforge/build_obrecht.sh`; prompt, cut-out and raw mesh are in
`unity/Tools~/artgen/sources/obrecht/`.

## Morwenna Abyss-Crowned (rebuilt from her portrait card, 2026-12-11)

Morwenna was rebuilt from new front and face images made with Google Gemini (project-written prompts from her portrait card) and
an image-to-3D mesh made with fal.ai TRELLIS. Her thorn crown, star orb and feather skirt are built in code by the project
(`unity/Tools~/blenderforge/morw_parts.py`). Recipe: `unity/Tools~/blenderforge/build_morwenna.sh`; prompts, cut-out and raw mesh are in
`unity/Tools~/artgen/sources/morwenna/`.

## Dorian (rebuilt from his portrait card, 2026-12-18)

Rebuilt from an owner-picked concept made with Google's Gemini image model through fal.ai's hosted `fal-ai/nano-banana`
endpoint (project-written prompts, the portrait card as the reference): a base body without props, and his anchor as its own
image. The body was turned into a high-detail mesh with fal.ai `fal-ai/trellis-2` (TRELLIS-2 by Microsoft, MIT licence) and
the anchor with fal.ai `fal-ai/trellis` (MIT model), same terms as above. Remeshing, rigging, the chain links (procedural),
repaints and the normal and AO maps baked from the high-detail mesh were made in-project with the blenderforge tools. Prompts,
images and notes are in `unity/Tools~/artgen/sources/dorian/v2/`. The model is the project's own art.
## Ysolde and Ambrose (rebuilt from their portrait cards, 2026-12-18)

Rebuilt the same way as Dorian: owner-picked concepts made with Google's Gemini image model through fal.ai's hosted
`fal-ai/nano-banana` endpoint (project-written prompts, the portrait card as the reference), a base body without props and
each part as its own image (Ysolde's whip handle, Ambrose's key ring and hook). The bodies were turned into high-detail meshes
with fal.ai `fal-ai/trellis-2` (TRELLIS-2 by Microsoft, MIT licence) and the parts with fal.ai `fal-ai/trellis` (MIT model),
same terms as above. Remeshing, rigging, the chain links (procedural), repaints and the normal and AO maps baked from the
high-detail meshes were made in-project with the blenderforge tools. Prompts, images and notes are in
`unity/Tools~/artgen/sources/<id>/v2/`. The models are the project's own art.

## Ansel (rebuilt from his portrait card, 2026-12-18; long robe 2026-12-22)

Rebuilt the same way as Dorian: an owner-picked concept made with Google's Gemini image model through fal.ai's hosted
`fal-ai/nano-banana` endpoint (project-written prompts, the portrait card as the reference), a base body without props and his
censer as its own image. The body was turned into a high-detail mesh with fal.ai `fal-ai/trellis-2` (TRELLIS-2 by Microsoft, MIT
licence) and the censer with fal.ai `fal-ai/trellis` (MIT model), same terms as above. Remeshing, rigging, the chain links
(procedural), repaints and the normal and AO maps baked from the high-detail mesh were made in-project with the blenderforge
tools. His floor-length robe is procedural, made in-project by `unity/Tools~/blenderforge/robe_long_ansel.py` from his own model
and paint. Prompts, images and notes are in `unity/Tools~/artgen/sources/ansel/v2/`. The model is the project's own art.

## Menu paintings (2026-12-22)

The five battle mode cards (`unity/Assets/Resources/Skin/mode_campaign.jpg`, `mode_hard`, `mode_dungeons`, `mode_arena`, `mode_titan`) and the Titan page's backdrop (`bg_titan.jpg`) were
generated with Google's Gemini image model (Nano Banana 3) from project-written prompts, in the style of the project's own
menu paintings, and picked by the owner. Cropping, scaling and shading are done in code. What makes the cards move (`mode_*_live.png`,
`mode_*_sky.jpg`) was made in-project from those same paintings by `unity/Tools~/skin/living_masks.py`.

The Ember Orchard's tree (`Skin/mode_orchard.jpg`) and its fruits (`Skin/orchard_fruit.png`) are not from an image model: they
are grown and rendered in-project with Blender by `unity/Tools~/scenery/orchard_tree.py` and `orchard_fruit.py` (2026-12-28).

## Fine hair fade (project-made, 2026-12-05)

`unity/Assets/Resources/HairFadeTile.bytes` (a 256 px tile of short hairs, made procedurally by
`unity/Tools~/blenderforge/hair_fade_tile.py`) and `unity/Assets/Resources/HairTint.txt` (per-hero hair colours) are the
project's own work (docs/sigilbound/art/HAIR_FADE.md).

## Hartwin (rebuilt by hand, 2026-12-27)

Hartwin's generated mesh is no longer used. His armour is the Knight outfit of Quaternius' Modular Character Outfits - Fantasy
(CC0, the same pack as the other kit heroes), his cape and its chains are Lucan's, and his head, antlers, bells, halo, hammer,
hooves, belt and tabard are shapes made in code by `unity/Tools~/models/hero_build.mjs` with `builds/hartwin.mjs`. The paint is
worked out by the same script from the pack's own textures. No image or model generator was used.

## Saskia (rebuilt by hand, 2026-12-27)

Saskia's generated mesh is no longer used. Her body is the female base body of Quaternius' Universal Base Characters (CC0), and
her roots, crown, leaves, halberd and shield are shapes made in code by `unity/Tools~/models/hero_build.mjs` with
`builds/saskia.mjs`, which also works out all of her paint. No image or model generator was used.

## Battle backdrops (project-made, 2027-01-02)

The clouds and the 15 landscapes in `unity/Assets/Resources/Backdrops` are made from nothing by the scripts in
`unity/Tools~/backdrops`: the clouds are ray-marched noise, the landscapes are terrain, trees and landmarks built and lit in Blender. No image or
model generator, photograph or outside asset was used.
