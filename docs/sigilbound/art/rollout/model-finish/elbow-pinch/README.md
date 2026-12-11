# Elbow pinch across the roster

92 of 159 heroes without twist bones fold an elbow to under 50% of its rest size (`elbow_sweep.mjs`; offline, so candidates only).

## Verdict at real size, 2026-12-11: no batch needed (corrects the section below)

The section below says "seen at normal size"; that was wrong. Its pictures show heroes about three times larger than the game does.
In a real 720p battle frame a hero is about 235 pixels tall, so about 350 on a 1080p phone.

- The other 82 heroes were looked at in Sword_Attack (Astrid: Spear_Thrust), three frames, both battle sides, at 720p size: Kharra shows it.
- Twelve at 1080p phone size (`phone_size_1.jpg`, `phone_size_2.jpg`), Clemence, Clover and Perrin among them as a control: only
  Kharra's arm breaks (his forearm collapses to a ribbon). On the others it is at most a slight narrowing.
- So: give every NEW rig twist bones, fix Kharra in his rebuild, and leave the rest alone unless a close-up camera is added.
- Not checked: the remaining heroes at 1080p size, and any of this in a real build. Offline renders only.
- Lesson: take "normal size" from a real frame, and put a known case in the sheet as a control.

## Looked at by eye, 2026-12-11 (ten heroes, offline)

`ten_heroes_before_twist.jpg` (normal size) and `elbow_closeups_before_twist.jpg`: before on the left, with twist bones on the right.

| Hero | Elbow folds | Seen at normal size | With twist bones |
|---|---|---|---|
| clemence, clover, perrin | yes | plainly | clean |
| kaito, dorian, imogen | yes | a little | clean |
| sienna, bastian | yes | no | clean |
| stormbearer, hask | yes | no | **elbow fixed, but the strapped bracer smears and flares** |

So the list is right about the fold, and it overstates what a player sees. Heroes in strapped bracers (the black kit forearm of
Hask and Stormbearer) need the bracer kept rigid before they get twist bones: look at each one.

Batch conditions (lead, 2026-12-11): after PR #207 and the open hero PRs; leave out heroes queued for a rebuild; by rarity, highest
first, each batch with a before/after of Sword_Attack for the owner's GO.

## Legendary (12)

| Hero | Thinnest | Clip | Arm |
|---|---|---|---|
| nocturne | 0.39 | Sword_Attack | r |
| aldric | 0.40 | Sword_Attack | r |
| stormbearer | 0.41 | Sword_Attack | r |
| ulfgar | 0.41 | Sword_Attack | r |
| pyrrhus | 0.41 | Sword_Attack | r |
| kharra | 0.41 | Sword_Attack | r |
| vaelith | 0.42 | Sword_Attack | r |
| ilsabet | 0.42 | Sword_Attack | r |
| azura | 0.44 | Sword_Attack | r |
| clemence | 0.45 | Sword_Attack | r |
| zephyrine | 0.46 | Sword_Attack | r |
| morwenna | 0.47 | Sword_Attack | r |

## Epic (29)

| Hero | Thinnest | Clip | Arm |
|---|---|---|---|
| talvo | 0.34 | Sword_Attack | r |
| astrid | 0.34 | Spear_Thrust | r |
| saskia | 0.37 | Sword_Attack | r |
| kaito | 0.39 | Sword_Attack | r |
| rowan | 0.40 | Sword_Attack | r |
| oswin | 0.40 | Sword_Attack | r |
| malachar | 0.40 | Sword_Attack | r |
| kasimir | 0.41 | Sword_Attack | r |
| bastian | 0.41 | Sword_Attack | r |
| gideon | 0.41 | Sword_Attack | r |
| hendrick | 0.41 | Sword_Attack | r |
| wendel | 0.42 | Sword_Attack | r |
| brann | 0.42 | Sword_Attack | r |
| cinder | 0.42 | Sword_Attack | r |
| lucan | 0.42 | Sword_Attack | r |
| thessaly | 0.42 | Sword_Attack | r |
| ottavia | 0.43 | Sword_Attack | r |
| kaija | 0.43 | Sword_Attack | r |
| aurelia | 0.44 | Sword_Attack | r |
| hilde | 0.44 | Sword_Attack | r |
| ambrose | 0.44 | Sword_Attack | r |
| liora | 0.44 | Sword_Attack | r |
| ysra | 0.44 | Sword_Attack | r |
| ysabeau | 0.45 | Sword_Attack | r |
| elowen | 0.46 | Sword_Attack | r |
| fabian | 0.46 | Sword_Attack | r |
| tindra | 0.46 | Sword_Attack | r |
| imogen | 0.46 | Sword_Attack | r |
| augustin | 0.47 | Sword_Attack | r |

## Rare (30)

| Hero | Thinnest | Clip | Arm |
|---|---|---|---|
| dorian | 0.39 | Sword_Attack | r |
| holt | 0.40 | Sword_Attack | r |
| silas | 0.40 | Sword_Attack | r |
| sorrel | 0.40 | Sword_Attack | r |
| hask | 0.40 | Sword_Attack | r |
| lumen | 0.40 | Sword_Attack | r |
| ivo | 0.40 | Sword_Attack | r |
| corwin | 0.40 | Sword_Attack | r |
| brega | 0.40 | Sword_Attack | r |
| emeric | 0.41 | Sword_Attack | r |
| dunstan | 0.41 | Sword_Attack | r |
| edric | 0.41 | Sword_Attack | r |
| pike | 0.42 | Sword_Attack | r |
| hale | 0.42 | Sword_Attack | r |
| rhea | 0.42 | Sword_Attack | r |
| wynn | 0.43 | Sword_Attack | r |
| mungo | 0.44 | Sword_Attack | r |
| kestrel | 0.44 | Sword_Attack | r |
| briar | 0.44 | Sword_Attack | r |
| vesper | 0.45 | Sword_Attack | r |
| nyx | 0.46 | Sword_Attack | r |
| marisol | 0.46 | Sword_Attack | r |
| saoirse | 0.46 | Sword_Attack | r |
| mabon | 0.46 | Sword_Attack | r |
| ansel | 0.46 | Sword_Attack | r |
| rhosyn | 0.46 | Sword_Attack | r |
| ysolde | 0.46 | Sword_Attack | r |
| linnet | 0.47 | Sword_Attack | r |
| sienna | 0.47 | Sword_Attack | r |
| juno | 0.48 | Sword_Attack | r |

## Common (21)

| Hero | Thinnest | Clip | Arm |
|---|---|---|---|
| barley | 0.36 | Sword_Attack | r |
| dace | 0.39 | Sword_Attack | r |
| perrin | 0.40 | Sword_Attack | r |
| merrit | 0.40 | Sword_Attack | r |
| hollis | 0.40 | Sword_Attack | r |
| abel | 0.41 | Sword_Attack | r |
| jory | 0.41 | Sword_Attack | r |
| tallow | 0.41 | Sword_Attack | r |
| cole | 0.41 | Sword_Attack | r |
| drift | 0.41 | Sword_Attack | r |
| morag | 0.41 | Sword_Attack | r |
| loam | 0.41 | Sword_Attack | r |
| hobb | 0.42 | Sword_Attack | r |
| ronan | 0.42 | Sword_Attack | r |
| bram | 0.42 | Sword_Attack | r |
| kettle | 0.42 | Sword_Attack | r |
| pernille | 0.43 | Sword_Attack | r |
| dulcie | 0.43 | Sword_Attack | r |
| mira | 0.44 | Sword_Attack | r |
| clover | 0.45 | Sword_Attack | r |
| hettie | 0.46 | Sword_Attack | r |
