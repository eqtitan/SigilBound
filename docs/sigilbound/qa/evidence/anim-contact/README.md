# Animation standard PR A: hits land on the contact frame (evidence, 2026-12-01)

Matched before/after from two real builds of the same beat tour (`ShotsMode.BeatTour`: one seeded auto battle, chapter 5,
team Bastian/Aurelia/Nyssa/Aldric, 60 fixed steps per game second). Cut with `unity/Tools~/models/beat_gif.mjs`
(`CROP=120,40,400,225`, pairs `181:181,420:407,606:552,774:699,931:834`).

- **Before:** run 46611912017, branch `feat/anim-contact-before` (the tour only, main's timing).
- **After:** run 46619467395, branch `feat/anim-contact`. The SBBEAT smoke gate passed on 5 of 5 contacts.

The GIFs show Aurelia's Sunfall (Ult_Overhead) on four targets. Left is before, right is after. A red bar marks the contact
frame and a yellow bar marks the frames where hit cues fire.
- `overhead-4-targets-1x.gif`: real time, every 3rd frame at 50 ms.
- `overhead-4-targets-0.5x.gif`: half speed.

What changes:
- **Before:** the numbers, sounds and sparks come one target at a time, at +11, +19, +27 and +35 frames after contact.
  The crit flash arrives with the last one, while the targets stand idle at the blow.
- **After:** every target's number, sound, sparks and reaction, plus the crit flash, land on the contact frame. The hold
  then keeps the hit poses.

Contact to first cue, in frames at 60 per second (beat tour, all five contacts):

| | Twin Flurry | Sunfall | Whirlwind | Sunfall | Ground Pound |
|---|---|---|---|---|---|
| before | 11 | 11 | 11 | 9 | 9 |
| after | 0 | 0 | 0 | 0 | 0 |

**Basic strikes.** Pairs from the first pair of runs: before 46596127243, after 46603108578. In those runs a leftover battle
loop also acted, which the tour fix removed, so their frames are not clean. The timing lines are still per action:

| Strike | Before (frames late) | After (frames late) |
|---|---|---|
| Bastian Sword_Attack (heavy) | 8 | 0 |
| Aldric Sword_Attack (blade) | 5 | 0 |
| Aurelia Punch_Cross (shield) | 6 | 0 |
| Nyssa Punch_Jab (daggers, crit) | 8 | 0 |
| Pell and Tamsin (ranged) | 4 | (not in the after run's 20 s) |

The heavy and blade strikes now also wait for the clip's real contact. The heavy blow lands 0.39 s into the swing, where
it used to land at 0.6 s (the WaitNormalized timeout); `AnimStandardTests` checks this from the clip file.

All ten GIFs (5 pairs × 1x/0.5x) are in the session notes folder, not in the repo.
