# Why-notes (raw)

Appended by the Studio Director at the end of each finished task (ORG.md §5). The weekly digest is written from here.

- 2026-12-02 · studio setup · **A gate that can't see the thing can't gate it.** The principal review turned the audio
  "director" into a designer with measured checks, because a reviewer that cannot hear would approve anything.
  Studios give each gate evidence it can actually judge.
- 2026-12-02 · stage 4 · **Two green PRs can still be a red build.** The credits test (#74) and the new LOD2 files (#58)
  each passed alone and failed together. That is why studios test the combined candidate, not each change in isolation.
- 2026-12-02 · test gate · **Fix the loop, not the symptom.** When local tests were cut off inside sessions, the answer
  was a script that runs the full gate outside the sandbox and CI as the gate inside it, not skipping the tests.
- 2026-12-03 · hero must-fixes · **Fix the binding, not the symptom.** Nettle's torn arms, Rook's floating spearhead and Bastian's
  floating studs were all pieces weighted to bones they do not sit on. Studios check what each piece is skinned to before touching
  weights by hand, and prove a rig against the shared animation library's own rest pose, because every clip is authored for it.
- 2026-12-04 · rollback · **Make the way back cheaper than the way forward.** Studios that ship daily keep the last good
  build one click away, tag every build that shipped, and let a robot undo a broken merge before a human is awake. The
  robot is only safe with hard limits (never undo an undo, never go past the last good build, one at a time), and it
  is only trusted after it has been replayed on real past failures.
- 2026-12-05 · analytics and playtests · **Measure the funnel, never the person.** Studios learn where players get stuck
  from a short, fixed list of events (stage start, win, quit) and group crashes by a fingerprint of the code, not the
  error text. A closed list and a validator mean a careless hook can't leak a name, and asking with two equal buttons
  keeps the yes honest. The playtest loop (a report button with a screenshot, a daily checklist, a Friday summary that
  ends in decisions) turns testers' notes into work.
- 2026-12-05 · gear physics · **Cloth has to feel the character's travel, not only its pose.** Studios run a cheap "secondary
  motion" layer on capes, hair and tails: spring chains with colliders, a swing limit and world inertia, capped per quality
  tier. Ours simulated inside the hero's own box, so a sprinting hero's cape hung still. And they only put free parts on
  chains: cloth fused to the body is separated or remodelled first, because a chain on fused cloth tears it.
- 2026-12-05 · UI style guide batch 1 · **One kit, written down, enforced in code.** AAA studios keep a UI style guide
  (tokens, type scale, components, motion) and build every screen from a small set of shared widgets, so a look is
  decided once and fixed once. Our audit found two card families and a header in the wrong face. Each one came from a
  component that quietly did something else from what its comment said, so the guide's rules are now tests.
- 2026-12-22 · full-width menus · **Use the whole canvas, and let the art carry the page.** Collector games show their roster as
  a wall of portraits because the art is the reward; text sits on a dark foot and stays small. A page earns its look from three
  layers: a dimmed painting behind, framed cards with pictures, then type in two matched faces. We already owned the paintings
  and portraits, so the gain came from layout, not new art.
