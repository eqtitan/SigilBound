# Animation and combat feel standard (AAA studio practice, matched or exceeded)

Owner decision 2026-12-01. It builds on `docs/sigilbound/MECHANICS.md` (beats, timing tables, hit-stop) and the character-td
playbook. Measurable rules are marked **[test]**: they belong in `unity/Tests~` or the smoke tour's SBMOVE/SBPOSE lines. The
rest is judged frame by frame in the real build (L004, L008).

## 1. Every action has readable beats

- **Anticipation, contact, recovery** on every strike, cast, support and ultimate, with the MECHANICS.md timing per role and weight
  (anticipation 0.12-0.40 s, recovery longer for heavy weapons). The contact frame is the clip's `impact` event. **[test: every
  attacking clip has an impact event inside its anticipation and recovery window]**
- **Hit-stop** on every damaging contact: 0.04-0.14 s (crits and ultimates at the top), scaled with battle speed (`speed^-0.55`).
  Attacker and target both hold. **[test]**
- **Hit reactions** match the hit: a flinch on light hits, a stagger on heavy ones (crit or over 14% of max HP), a knock-back on
  ultimates; the reaction starts on the contact frame, never before.
- **VFX and sound sync** within one frame of the contact (60 fps): sparks, the number, the hit sound, screen shake. **[test: event times]**

## 2. Motion quality

- **No pops:** every clip-to-clip change blends over 0.10-0.25 s (idles 0.25, strike into recovery 0.10); no frame jumps more
  than a joint can move in a frame. **[test: SBPOSE joint speed]**
- **Planted feet:** in stance clips a planted foot drifts under 1 cm (SBMOVE "slide"); feet never sink under or float over the
  floor by more than 2 cm (ground clamp, L046). **[test]**
- **No interpenetration:** limbs never pass through the body, the head or the other leg by more than 1 cm with the standard
  colliders (SBMOVE "intersect"); props never pass through the head (headhit). **[test]**
- **Weight and personality:** each role has its own idle, fidget, victory and defeat (MECHANICS role table); heavy heroes move
  slower and land harder; casters gather before they release.
- **Secondary motion** on every loose part (MODEL_STANDARD 9), settling within 1 s after a stop, never jittering at rest.
- **Facial animation:** blinks on idle (every 3-6 s), a pained face on hits, a cheer on victory, closed eyes on death.

## 3. Coverage

- Every hero plays every battle state it can reach (idle, ready, move, strike, cast, support, ult, hit, big hit, death, defeat,
  victory, fidgets, block), each from its weapon family's clip set or an approved override. **[test: all-hero clip coverage]**
- The Titan and creatures follow the same beat rules with their own clips (MECHANICS 13).

## 4. Camera and presentation

- Camera beats: ultimate push-in, kill punch, boss arrival; camera shake has a total budget per second and follows the
  Reduce Motion and screen-shake settings.
- Turn order is always visible; whose turn it is reads in under half a second (the active unit highlight and the strip).
- Battle speed 1x/2x/3x keeps every beat readable (impacts, numbers, deaths).

## 5. Sign-off

- A clip or timing change ships with a matched before/after GIF at 1x and 0.5x, from the battle camera, plus the [test] lines
  green. One worse frame means not done (L008).
