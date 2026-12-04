# Story consistency audit (2026-12-03)

Creative director pass over everything players read, against the new single source,
[LORE_BIBLE.md](LORE_BIBLE.md). Candidate inspected: `main` at `67603590` (Ashmira and the Ember Orchard merged).

**Scope read:** all 159 hero names, titles and skill names (`Core/GameData.cs`); the 162 hero stories in
`docs/sigilbound/concepts/` (`concepts.json`, `new_heroes.json`, `new_heroes_6.json`) and their copies in `ROSTER.md`,
`CONCEPTS.md` and `NEW_HEROES.md`; the 15 chapter lines, act titles and the Act II intro; dungeon names and blurbs
(`Core/Trials.cs`); the Titan's name and move lines; tips (`Core/Tips.cs`); achievements (`Core/Extras.cs`); the
Codex, Orchard and battle strings (`Client/`); `ART_BIBLE.md` section 11 and `ART_DIRECTION.md`.

**Key fact:** heroes have **no bio in the game**. Players see a hero's name, title-less short name, rarity, element and
skill names (Codex, hero page, battle). The hero "bios" are the design stories in `docs/sigilbound/concepts/`, which
the art pipeline and future hero pages draw on, so they are audited as canon.

**Severity:** S1 the story breaks or a rule is misstated where players see it · S2 a clear contradiction players can
see, or a canon conflict between two hero stories · S3 an inconsistency a careful reader notices · S4 polish.
**Status:** FIXED (in this PR) · OWNER (decided by the owner on 2026-12-03, done here) · PROPOSAL (needs the owner).

## 1. Summary

| Severity | Found | Fixed here | Proposals |
|---|---|---|---|
| S1 | 0 | 0 | 0 |
| S2 | 12 | 8 | 4 |
| S3 | 18 | 0 | 18 |
| S4 | 11 | 0 | 11 |

No S1: nothing breaks the story outright. The biggest problems were the **summonable villain** (Vex Hollowking was "the
Hollow King" while Act II hunts the Hollow King), **titles shown as names** in battle and the Codex, a tip describing a
"ready in" label the game no longer shows, and **two hero stories claiming the same creature** (the drowned thing of the
Black Fens).

## 2. Fixed in this PR (S2)

| Id | Location | Finding | Fix |
|---|---|---|---|
| C-01 | `HeroDef.ShortName` (`Core/GameData.cs`), shown on battle frames, skill bar, Codex cells, hero pages | Heroes with a title showed only the title: "Sister" (Wren), "Saint" (Wick), "Sir" (Aldric), "Lady" (Perpetua), "Captain" (Hendrick), "Mother" (Agathe), "Brother" (Ansel), "Magister" (Fabian). Three Codex cells read "S". | Owner approved: the short name is the first word that is not a title (`HeroDef.Titles`). LoreTests checks no short name is a title and none are shared. Saves keep ids, so nothing else moves. |
| C-02 | `Vex Hollowking`, hero (Legendary, summonable from the start) vs `Act2Intro` and chapter 15 | The Act II villain, "the Hollow King", is a hero you can own from day one, with the title "the Hollow King" and skills "King's Command" and "Crown of Ruin". | Owner decision: Vex is the **deposed** Hollow King. Act II intro now ends "before the **new** Hollow King does"; chapter 15 now reads "and so does **the usurper who wears the Hollow crown**". Vex's story (concepts, ROSTER) says the usurper threw him down. His name and skills stay. |
| C-03 | Tallow Firth (Common Flame) vs Ember Tallow (Rare Flame) | Two Flame fire-keepers sharing a name word; the clip tour already treated "Tallow" as shared and toured neither by it. | Owner decision: **Tallow Firth is now Firth Lowwick** (id `tallow` unchanged, so saves and models are untouched). |
| C-04 | `Act2Intro` | "Its five shards fled west ... to the harbour city of Saltreach", but chapters 12-15 find them in the fens, the barrows, the groves and on the coast. | Now "to the harbour city of Saltreach **and the wild coast around it**". |
| M-01 | Tip "How battles work" (`Core/Tips.cs`) | "Skills that say \"ready in\" need a few turns to recharge." The battle HUD shows "2 turns" (UxRulesTests forbids "ready in"). | "A skill that shows a number of turns is recharging and can be used again when it reaches zero." |
| M-02 | Codex header (`Client/ExtrasScreens.cs`) | "Undiscovered heroes can be summoned with shards": false for Ashmira (Mythical, never summoned). | "Summon undiscovered heroes with shards; Mythical heroes are earned." |
| C-05 | Kaelith Shadowborne vs Ondessa Mirebloom (hero stories) | Both are "the drowned thing of the Black Fens that learned to walk". | Kaelith keeps it (it ties to chapter 12's Shadow shard line). Ondessa now: "When the drowned thing learned to walk, the Black Fens woke too. They grew themselves into a woman of reeds and lilies..." |
| C-06 | Tindra Mirefang (hero story) | "Something walks in the Black Fens, and she has hunted it for ten years": the drowned thing only rose when the Sigil broke. | "Since the night the Sigil broke, something drowned has walked the Black Fens, and she has hunted it ever since. Ten years of fen-cats were good practice; the Hollow are better." |

## 3. Proposals: S2 (need the owner)

| Id | Location | Finding | Proposed fix (house style) |
|---|---|---|---|
| C-07 | Achievement `ch10` "Sigil Restored", "Clear the whole campaign" (`Core/Extras.cs`, mirrored from the web game) | Act II opens with "the Sigil did not mend", and the campaign has 90 stages, not 60. | Unity-only text: **"End of Act I"**, "Clear Act I (chapter 10)". ExtrasTests pins these strings to the web game's fixture, so the web copy or the parity check must change too. |
| C-08 | Achievement `codex24` "Discover all 24 heroes" | The Codex has 159 heroes; 24 is the web game's count (the goal counts any 24 distinct heroes). | "Discover 24 heroes" (same parity note as C-07). |
| M-07 | Titan screen, "Its moves" (`Client/Screens.cs`, the effect line under each move is `SkillText.Describe`) | Build 638 (owner screenshot): Heartfire Torrent reads "pours a torrent of molten fire across your team" and then "Hits all enemies for 100% ATK · 50% Poison". Faultline Leap reads the same way ("lands among your whole team", then "all enemies"). The effect line describes the move from the Titan's side, so "enemies" means your heroes. | Describe the Titan's moves from the player's side: a `SkillText.Describe` option (or a Titan-only wrapper) that writes "your team" / "one hero" for the Titan's targets. Result: "Hits your team for 100% ATK · 50% Poison". Display only; the numbers don't change. A small client PR with a What's New "fix:" line. |
| N-01 | Vesper Gloam (Rare Shadow) vs Gloam Barrowgate (Legendary Shadow, dedicated to Sam Kieth) | Two Shadow heroes share "Gloam"; the dedicated hero should own it. | Rename Vesper Gloam to **Vesper Nightrook** (short name Vesper is unchanged). |

## 4. Proposals: S3

| Id | Location | Finding | Proposed fix |
|---|---|---|---|
| M-08 | Titan's Heartfire Torrent (`GameData.Titan`, skill 3): Poison 2 turns at 50% and DEF Down 2 turns at 40% | Molten fire that poisons doesn't fit the element: Flame's own damage-over-time is Burn (Ysolde, Pell, Ashmira). | **For the economy designer and the mechanics owner, not a text change:** swap Poison for Burn (same turns and chance). Burn and Poison don't behave the same (stacking, BurnBonus, Spread), and Tests~ `titandmg` pins the Titan's effects, so it needs a titandmg run and a Titan-tier check before it ships. If the mechanics stay, the move line could say "a torrent of molten, choking fumes" so that Poison reads as fumes. |
| C-09 | Bellspire: chapter 5 ("has not rung in a hundred years", "Ruins") vs stories of a living town (Abel's bakery, Augustin's festival wrestling, Hale's smithy, the Bellspire order) | Ruin or town? | Canon (bible): a living market town under the ruined bell abbey. No text change needed; future text says "the abbey" for the ruin. |
| C-10 | Stormcrown: Ulfgar "King of the High Passes", Faelan "the Stormcrown Chieftain", Corwin "exiled from the Stormcrown court" | Three rulers of one region. | Canon (bible): Ulfgar is high king, Faelan a clan chieftain under him, the court is Ulfgar's hall. |
| C-11 | Chapter 14 "The ember groves never stop burning" vs Saskia "when a Light shard fell among the groves and set them alight" | Always burning, or since the shard? | Canon: ember trees always smoulder (hence the charcoal country); the shard turned the smoulder to open flame. Saskia's story: "...fell among the groves and set the smouldering trees ablaze". |
| C-12 | Act II intro "each has chosen a bearer" vs chapter 11 "the Flame shard sleeps in the old lighthouse" | Bearer or sleeping shard? | Leave chapter 11 as the urchin's belief (he is wrong in a nice way: Wick keeps the hearth, Pyrrhus bears the shard). Optional chapter 11: "A street urchin swears the Flame shard sleeps in the old lighthouse, and that someone guards it." |
| C-13 | Solenne "the sun-saint who kept the first Sigil shard" | There are five shards; none is "first". | "The sun-saint who kept the Light shard safe through the first Sigil war." |
| C-14 | Morwenna "wants the Sigil's dark half"; Silas "sworn to the dark side of the Sigil" | The Sigil has five shards, not halves. | Morwenna: "wants the Shadow shard for herself"; Silas: "sworn to keep the Shadow shard's secrets". |
| C-15 | Vaelith "the last keeper of the Pyre" vs Ignis, Ansel, Juno, Gideon, Ember Tallow, all living Pyre keepers | "Last" contradicts five other keepers. | Vaelith: "The Pyre's living flame, burned and reborn" (bible). Name and title unchanged. |
| C-16 | Achievement `ch1` "Sigil Bearer" | The Sigil Bearers are five Legendary heroes; clearing chapter 1 does not make the player one. | "Roadwarden" (web parity note as C-07). |
| C-17 | Achievement `titan` "Titan Slayer" | The Titan can't be killed (Relics: placeholder HP). | "Titan Breaker" (web parity note). |
| P-01 | Morwenna "Queen of the Abyss" | The Abyss is named nowhere else. | Bible proposal: the Abyss is the dark under the Hollow's cavern, beneath Hollow Deep. Confirm or rename. |
| P-02 | The Usurper | Act II's villain now has no name. | Name it when the Storm Coast boss gets a face (the creative director drafts three names for the owner). |
| P-03 | The Titan's element changes by weekday | No story reason. | "Its heart-fire drinks whichever shard-wind blows that day" on the Titan screen. |
| N-02 | Duplicate skill names: "Undertow" (Corvan, Crusk), "Reel In" (Pike, Jory); near: "Sun Hammer" (Solenne) and "Sunhammer" (Hartwin) | A skill name should belong to one hero (pillar 2). | Crusk "Undertow" to **"Breakwater Drag"**; Jory "Reel In" to **"Haul Aboard"**; Hartwin "Sunhammer" to **"Antler Toll"**. |
| N-03 | "Ember" in 4 hero surnames (Emberlash, Emberfist, Emberbark, Emberseed), Ember Tallow, the Ember Groves and the Ember Orchard, plus "Ember Flick", "Ember Brawl", "Ember Edge", "Ember Arrow", "Ember Lash", "Ember Cadence" | Owner kept Ember Tallow; the word still crowds Flame. | No new hero, skill or place gets "Ember" except Orchard content. |
| N-04 | "Gale Stormbearer": given name is an element | "Gale" reads as the element on cards ("Gale · Gale"). | Rename the bearer **Skarn Stormbearer** (short name Skarn). |
| M-03 | Nyx's "Vanish" | Implies stealth or untargetable; it is a big hit that strips buffs. | "Vanishing Cut". |
| O-01 | The Mythical tier: a tier above Legendary whose hero switches between two forms by a skill | Closely matches a recent feature of the genre's best-known hero collector (pillar 5). | Owner decision: keep the tier and forms; own them through the story (Mythical heroes are **grown, not summoned**; the forms are an ember tree's two fires). See ORCHARD_HOOK.md. Do not add a second Mythical that also switches forms by skill. |

## 5. Proposals: S4

| Id | Location | Finding | Proposed fix |
|---|---|---|---|
| T-01 | Perrin's story "a harbour guard of Saltreach, the new act's port city" | Meta language in a story. | "A harbour guard of Saltreach who has never once been late for a watch." |
| T-02 | Jasper's skill "Fifty-Two Pickup" | A real-world card prank name; a little modern. | Keep (it is wry and in character) or "Scatter the Deck". |
| T-03 | Kaito Stormrend | The only hero with a real-world given name of one living culture in a world of invented names. | Keep, or "Kaiden Stormrend" to match the naming register. |
| M-04 | Hall of Echoes blurb | The reward line says "Hero XP + Essence" but the blurb mentions only XP. | "...every hero on your team earns a large amount of XP, and you earn Essence." |
| M-05 | Seraphine's story "whose seventh bell, it is said, can wake the fallen" | Her kit heals and shields; it never revives. | "...can make the fallen stand once more" stays as legend, or "can make the weary stand again". |
| M-06 | Sable's "Mirror Veil" | Reads as reflection; it lowers ATK and DEF. | Keep; the story ("shows foes their weaknesses") explains it. |
| N-05 | Brannoc Spearhand / Brann Emberfist / Bram Wetherby | Three short names within one letter. | No change now; avoid "Bran-" in new heroes. |
| N-06 | Rhosyn "the Ember Grove Slinger" and Sienna "the Ember-Grove Archer" | Near-identical titles, same element. | Sienna: "the Fire-Watch Archer". |
| N-07 | Saoirse Wraithmoor | Surname equals the place. | Keep ("of Wraithmoor" by birth); note in the bible. |
| O-02 | "Skill Tome(s)" (`GameData.TomeName`) | The same item name as the genre leader's skill-upgrade item. | "Skill Scroll", or the world's own "Sigil Script". |
| O-03 | The cluster "the Hollow" + "Ashen" + "Cinder" + "Pyre" + "eternal flame" | Each word is generic; together they echo a famous dark-fantasy action-RPG series' vocabulary. Silas's "Black Gate" also echoes a famous fantasy novel. | Keep the Hollow (core identity, and ours: redeemed by remembering their names). Don't add more "Lord of Cinder / kindle the flame / Ashen One" style names; "Black Gate" to "Bell Crypt Gate" if the owner wants. |

## 6. To switch LoreTests from WARN to a check
1. The owner answers sections 3-5 (or marks them won't-fix).
2. The bible's proposals (P-01 to P-03) become canon or are dropped.
3. Set `LoreTests.WarnOnly = false`. Today the scan finds **0** unknown names in 184 texts (15 chapter lines, the Act II
   intro, 3 dungeon blurbs, 3 Titan move lines, 162 hero stories), so the switch is safe as soon as the owner wants it.

## 7. Why-note
One world needs one source: two stories may never claim the same creature, title or crown, because players and every
later writer will trust whichever they read first. The bible is that source, and the test keeps new text honest to it.
