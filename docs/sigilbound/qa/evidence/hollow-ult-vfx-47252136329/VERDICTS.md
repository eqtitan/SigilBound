# PR #91 visual verdicts: build 47252136329 (aaa/hollow-ult-vfx 613ea3a6)

Smoke tour at 1280x720, High tier, the pre-#87 battle camera. The UltTour played every case twice in this build: "before" (FxLook.Before) and "after".
Sheets: `sheet-<hero>.jpg` (before/after x start/contact/late). Close-ups: `hollow-zoom.jpg` (the Hollows), `azura-frames.jpg`.
Caveat: in this run the "before" pass came first for each hero, and its ultimate clip was not loaded yet (it played Spell_Simple_Idle_Loop). The before/after contact frames therefore differ for Morwenna, Ignis and Azura. The tour now runs two warm-up fights first.

## Per ultimate
| Ultimate (hero, element) | Before | After | Verdict |
|---|---|---|---|
| Dawnbreak (Lumen, Light) | gold area flood, white flash | gold burst and column on both targets at contact (frame 33 = contact) | PASS |
| Crown of Ruin (Vex, Shadow) | one pale pink-white burst | violet burst and column on both targets at contact (53 = 53) | PASS |
| Avalanche (Ulfgar, Gale) | faint white sparks, nearly nothing | clear green burst and column on both targets at contact (91 = 91) | PASS |
| Drown in Dark (Morwenna, Shadow) | white-violet blob; black smoke left on the floor | violet impact and column, no black ink (50 = 50) | PASS |
| Firestorm Rite (Ignis, Flame) | big gold-orange ground flood | orange bursts on both targets (50 = 50) | PASS |
| Abyssal Spear (Azura, Tide) | white streak | burst present on contact (28 = 28) but icy white, not blue | PARTIAL: fixed (flash and burst now use the element's main colour) |
| Requiem (Seraphine, Light, support) | nothing | nothing: the smoke gate failed | FAIL: fixed (cast alone, it reached only herself; a support ultimate now includes its caster, and turn-meter or cleanse lines count) |

## Per element
- Light: PASS (gold).
- Shadow: PASS (violet on both Shadow ultimates; no grey and no black ink).
- Gale: PASS (green, the biggest gain).
- Flame: PASS (orange).
- Tide: PARTIAL (read white). Fixed, not yet seen in a build.

## Hollows
- Outline: PASS. One crimson line round each figure; the inner piece and facet lines are gone (`hollow-zoom.jpg`).
- Body: PASS. A mid violet that still shows each hero's design (the white cloth, the hood).
- Eyes: WEAK. At most a faint red dot on a ~110 px figure. Now bigger (EyeSize 0.5), hotter (High 3.6, Low 2.0) and with a solid core.
- Death fade: NOT SHOWN. The "late" still (contact + 36 frames) comes before the fade (1.0 s + 0.9 s). The tour now adds a "gone" still at contact + 66 frames.

## Titan
- PASS on the look: the seams read white-hot with orange-red edges (before: flat yellow-orange stripes). The two shots came from different camera moments (real-time wait); the tour now shoots both at the same game frame.
