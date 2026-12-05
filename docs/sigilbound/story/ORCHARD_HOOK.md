# The Ember Orchard and the Mythical tier: story hook (proposal for the owner)

Status: **hook A chosen and built 2026-12-05** (the lead's rule: agents decide, the owner gives one GO / NO-GO before it ships). Was a proposal on 2026-12-03. Nothing here is in the game yet. It answers two questions the game leaves open: why
the Orchard is secret, and who Ashmira is. It also gives the Mythical tier a meaning that is Sigilbound's own (owner
decision 2026-12-03: keep the tier name and the two forms, and own them through the story; audit O-01).
Canon it builds on: [LORE_BIBLE.md](LORE_BIBLE.md) sections 2, 4 and 6.

## What the game already says
- Chapter 14: "The ember groves never stop burning. A Light shard fell among the trees, and the fire answered it."
- Winning 14-6 opens "a secret path": "Past the Ember Groves the fire has made an orchard of its own."
- 100 stages in ten groves; each first win gives a **Mythical Seed**; 100 Seeds awaken **Ashmira Emberseed**, Flame,
  with two forms: **Orchard Warden** (heals, Pomegranate Grace) and **Ember Queen** (seed-blade, Heart of the Pyre),
  switched by her ultimate, **Ripen**. She has horns, a tail and an ember-orbit aura.
- The Hollow are people **emptied of their names**; a Hollow who remembers its name can turn (bible section 4).

## Recommended hook (A): the Orchard keeps the names the Hollow took

**Who she is.** Ashmira was the Orchard's warden in the first Sigil war. The ember trees burn without consuming:
their slow fire ripens fruit instead of ash, and a pomegranate of the Orchard holds one thing the fire would not let
go of, a name. Each time the Hollow emptied someone, the Orchard caught the name as it fell and kept it as a seed.
When the Hollow came for the Orchard itself, Ashmira gave up the only name she could spare, her own, to hide it. The
fire closed over her and the trees, and the world forgot both.

**Why it is secret.** The Hollow can't see anything that still has its name, and the Orchard is made of names. It has
been hiding in plain sight inside the groves for centuries; the dawn watch (Ottavia) has guarded it for three hundred
years without knowing what it guards, and Saskia's oldest ember tree is its gate. When the Light shard fell and the
groves blazed (chapter 14), the fire's wall thinned. Beating 14-6 breaks the Hollow siege at its gate, and the path
opens, to you only.

**Why 100 Seeds.** Every first win frees a seed the Orchard has been keeping. Gather a hundred and there is enough
remembered to grow back the one who gave her name away. That is what **Mythical** means in Sigilbound: a hero no shard
can summon because they are not out there to be called. They have to be **grown** back from what the world kept of them.

**Her two forms.** Orchard Warden is the ember tree's slow fire: it heals and cleanses (Pomegranate Grace). **Ripen**
is the fruit splitting open: the Revive she lays is a name held for an ally, and for three turns she is the **Ember
Queen**, the same fire as open blaze. She can't stay that way: a blaze consumes, and the Orchard's fire is the kind
that keeps.

**Why the Orchard's enemies are Flame.** Half of them are the Orchard's own fire testing whoever walks in; the rest
are Hollow drawn to the opening. After she awakens, the Orchard "stays open for gold and XP" because the fire knows you.

**Threads it opens (later content, not promised):** the seeds of named heroes (a Hollow hero who finds their seed
here, such as Malachar or Nocturne); the Usurper wanting the Orchard, since a king of the Hollow would pay anything for
a store of names; the next Mythical hero grown from another kept place.

**Why this hook:** it reuses rules the world already has (the Hollow take names, the ember trees always burn, the Light
shard fell in the groves), it explains every mechanic (secret path, Seeds, never summoned, two forms, Revive) without
new systems, and the idea of a fire that keeps instead of consuming is ours.

## Alternative hook (B): the Titan's lost ember
Ashmira is the spark that flew from Kharvok's heart when the Titan first erupted (the same eruption Cinder Vale and
Ilsabet survived). It landed far west among the ember trees, took root and grew into the Orchard, with Ashmira asleep
at its heart; the horns and tail are the Titan's mark. The Orchard is secret because the Titan is searching for it.
**Pros:** ties the daily Titan to the story. **Cons:** makes the Titan a villain with a purpose (today it is a force
of nature), and the Seeds and "never summoned" are less clearly explained.


## Option C: keep it light
No backstory. Today's text stays, with one fix: "awaken" becomes "grow" so the Mythical rule (grown, not summoned) reads
the same everywhere. **Pros:** no new canon to keep consistent. **Cons:** Ashmira stays a hero without a story (K-02 in
FIX_LIST.md), and the hundred stages after the campaign tell no story at all.

## Written into the campaign after 14-6 (hook A)
The hook is told in five beats, in the order a player meets them. Each line is short and in house style: present tense,
plain and warm. Every name in them is already in the bible, so LoreTests passes as they are. The grove lines need a
small client change: a name on each grove card ("Grove 4 · The Small Names") and one line in the open grove panel.
Everything else replaces existing text.

| Beat | Where (today's code) | Text (player-facing) |
|---|---|---|
| 1. The path opens | The "A secret path opens" pop-up after winning 14-6 (`OrchardScreen.cs`) | "Past the Ember Groves, a fire that never consumes has hidden an orchard. Win its 100 stages: each first win frees a Mythical Seed, and 100 Seeds grow back a hero no shard can summon." |
| 2. The Orchard | Orchard header (`OrchardScreen.cs`) | "The Orchard keeps the names the Hollow took. Each stage's first win frees a Mythical Seed; 100 Seeds awaken Ashmira Emberseed, its lost warden." |
| 3. Ten groves | Grove card name, plus a line in the open grove (new) | the ten lines below |
| 4. The awakening | The awaken pop-up (`AwakenMythical`) | "Ashmira Emberseed wakes in the Orchard she hid. She gave her name to keep it safe; a hundred kept seeds gave it back." |
| 5. Her story | Ashmira's story (concept data, the hero page) | "The Orchard's warden gave her own name to hide it from the Hollow. A hundred kept seeds remember her back." |

The ten groves reveal the hook slowly. Nothing is explained up front, and the player learns her name in the last grove:

| Grove | Name | Line |
|---|---|---|
| 1 | The Gate | The fire parts for you and closes behind. Red fruit hangs in the smoke, warm as a held hand. |
| 2 | The Testing Trees | The Orchard's own fire tries every stranger. Win, and a seed splits open with a whisper, like a name said in sleep. |
| 3 | The Smoke Edge | Hollow scratch at the edge of the trees, drawn by the opening. They cannot see the Orchard; they only smell what it keeps. |
| 4 | The Small Names | Here the seeds are tiny: a child's name, a shepherd's, a dog's. The Orchard keeps them all the same. |
| 5 | The Old Crowns | Older trees, older names. Some of them were crowned once, before the Hollow emptied them. |
| 6 | The Scratched Tree | One tree has no fruit at all. A single word was carved in its bark, then carved out again. |
| 7 | The Watch Wall | The dawn watch stands just outside these trees and has never once looked in. Three hundred years is a long time to guard a door you cannot see. |
| 8 | The Returning | A few seeds glow brighter than the rest. Their names were remembered, and their owners came back for them. |
| 9 | The Heart | The trees lean inward, toward a gap in the fire shaped like a woman. It has been waiting a long time. |
| 10 | The Warden's Grove | The last seeds are hers. Win them, and the Orchard can say her name again: Ashmira. |

Grove 6 points to beat 5: the word carved out is her name. Grove 8 leaves room for later content (a Hollow-turned hero
finding their own seed) without promising it.

**Hook B instead:** the same five beats, using the Titan. Beat 1 becomes "a spark from the Titan's heart took root past
the Ember Groves". The groves follow the spark from Ashgrave to the west. Beat 4 is "the Titan's lost ember wakes". Lines
are drafted only if the owner picks B.

## What the hook fixes, and what it doesn't change
- It answers "why secret" (the Hollow can't see named things), "why Seeds" (each one is a kept name), "why never
  summoned" (she isn't out there to call), and "why two forms" (slow fire and open blaze).
- Lucan (day-30 calendar hero), the other milestone heroes and the Titan are untouched. The hook names none of them, and
  hook A keeps the Titan a force of nature. The bible's rules still hold, and LoreTests checks them.
- The Mythical rule for later: every Mythical hero is grown from a place that kept them, never summoned (owner decision 3).

## Decided (2026-12-05)
1. Hook A, all five beats, in `Core/Orchard.cs` (`OrchardRevealText`, `OrchardIntroText`, `GroveNames`, `GroveLore`,
   `AwakenText`) and drawn by `Client/OrchardScreen.cs`. Ashmira's story line is in ROSTER.md.
2. Every later Mythical hero is grown from a place that kept them, never summoned.
3. The owner sees the final text once for GO / NO-GO before the build.
