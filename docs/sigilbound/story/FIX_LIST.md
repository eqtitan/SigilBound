# Story fix list, ranked (2026-12-05)

The narrative lead's ranking of every open item in [CONSISTENCY_AUDIT.md](CONSISTENCY_AUDIT.md) (PR #90), plus five new
items (K-01 to K-05) from checking the login calendar's milestone heroes, the Titan and the Mythical tier against
[LORE_BIBLE.md](LORE_BIBLE.md). Nothing here is in the game until the owner approves it; approved lines go in as
player-facing text with a What's New `fix:` or `change:` line.

**How it is ranked:** first what players see often and what misleads them, then contradictions in the story itself,
then naming clashes, then wording polish. Cost is a tie-breaker. Each row has a proposed fix; "keep" means the
recommendation is to change nothing.

Already fixed in PR #90 (owner decisions 2026-12-03): short names skip titles (C-01), Vex is the deposed Hollow King
(C-02), Tallow Firth is Firth Lowwick (C-03), the Act II intro matches chapters 12-15 (C-04), the cooldown tip (M-01),
the Codex header (M-02), and the hero-story clashes C-05 and C-06.

## Decided and done (2026-12-05)
New rule from the lead: agents decide fixes that fit the existing story, and the owner gives one GO / NO-GO on the final
text before it ships. Done in this PR, with What's New lines in "Story fixes":
- **HOOK, K-02:** hook A, all five beats (14-6 pop-up, Orchard header, ten grove names and lines, the awakening line,
  Ashmira's story in ROSTER.md). Canon is in LORE_BIBLE.md section 8.
- **M-07, P-03, M-08 (text):** the Titan's moves read from the player's side (`SkillText.DescribeFoe`). The Titan screen
  explains its daily element ("its heart-fire drinks whichever shard-wind blows that day"). Heartfire Torrent pours
  "molten fire and choking fumes", so Poison fits. Whether Poison should become Burn stays with the mechanics owner.
- **C-07, C-08, C-16, C-17:** Roadwarden, End of Act I ("Clear Act I (chapter 10)"), "Discover 24 heroes", Titan Breaker.
  Ids, goals and rewards are unchanged. The web text is kept in `Game.AchievementWebText`, so the parity test still checks every other field.
- **N-04, N-01:** Skarn Stormbearer and Vesper Nightrook (ids unchanged, so saves are safe).
- **N-02:** Crusk "Tidal Drag", Jory "Haul Aboard", Hartwin "Hoofstrike". "Breakwater Drag" was dropped because Perrin
  already has "Breakwater", and "Antler Toll" because four skills already use "Toll". Corvan and Pike keep theirs:
  Corvan is one of the 24 heroes pinned to the web game.
- **C-11, C-12, C-13, C-14, C-15, T-01, M-04, M-05, N-06, P-01:** done as proposed, in every copy of each story.
- **Kept on purpose:** M-03 Nyx's "Vanish" (Nyx is pinned to the web game; the skill text explains it), O-02 "Skill
  Tome" (a big rename across shop, quests and calendar; revisit before the store launch), O-03 "Black Gate", P-02 (the
  Usurper stays unnamed until the Storm Coast boss has a face).
- **Still open:** K-01, milestone banner lines (after retention R2 merges); K-03, Gloam's story into the concept data.

## Tier 1: players see it often, or it misleads them

| Rank | Id | What's wrong | Where players see it | Proposed fix | Cost |
|---|---|---|---|---|---|
| 1 | M-07 | The Titan's move lines say "Hits all enemies" when the targets are your heroes. | The Titan screen, every day | Write the Titan's moves from the player's side: "Hits your team for 100% ATK · 50% Poison". Display only. | small client PR |
| 2 | C-07 | The achievement "Sigil Restored: Clear the whole campaign" is unlocked at the end of Act I, but Act II opens with "the Sigil did not mend". | Achievements | "End of Act I: Clear Act I (chapter 10)". The web game's copy (or the parity test) must change with it. | small, plus web parity |
| 3 | HOOK | The Orchard and the Mythical tier have no story: why is it secret, who is Ashmira, why can't she be summoned? | The 14-6 pop-up, the Orchard screen, Ashmira's hero page | Pick hook A, B or C in [ORCHARD_HOOK.md](ORCHARD_HOOK.md). The decision also settles K-02 and P-01. | text only |
| 4 | N-04 | "Gale Stormbearer": a Sigil Bearer whose first name is an element, so his card reads "Gale · Gale". | Cards, battle, Codex | Rename him **Skarn Stormbearer** (short name Skarn). The id `stormbearer` stays, so saves don't change. | small |
| 5 | N-01 | Two Shadow heroes share "Gloam": Vesper Gloam (Rare) and Gloam Barrowgate (Legendary, the dedicated hero). | Codex, hero pages | Rename **Vesper Nightrook**. The short name Vesper doesn't change. | small |
| 6 | N-02 | Duplicate skill names: "Undertow" (Corvan, Crusk) and "Reel In" (Pike, Jory). "Sun Hammer" and "Sunhammer" are near-duplicates. | Skill bar, hero pages | Crusk: **Breakwater Drag**. Jory: **Haul Aboard**. Hartwin: **Antler Toll**. | small |
| 7 | C-08 | "Discover all 24 heroes": the Codex has 159. | Achievements | "Discover 24 heroes" (same web parity note as C-07). | small, plus web parity |

## Tier 2: the story contradicts itself

| Rank | Id | What's wrong | Proposed fix | Cost |
|---|---|---|---|---|
| 8 | P-02 | After the C-02 fix, Act II's villain (the Usurper) has no name. | The creative director drafts three names for the owner, used once the Storm Coast boss has a face. | text |
| 9 | K-05 / C-17 / P-03 / M-08 | The Titan cluster. The achievement is "Titan **Slayer**", but the Titan can't be killed. Nothing explains why its element changes by weekday. Its molten fire inflicts Poison, but Flame's damage-over-time is Burn. | "Titan Breaker" (web parity). On the Titan screen: "Its heart-fire drinks whichever shard-wind blows that day." Poison to Burn is a **mechanics** call (titandmg run). If the mechanics stay, the move line says "molten, choking fumes". | small, plus a mechanics check |
| 10 | K-01 | **Lucan (day 30)** and the other milestone heroes show only "Lucan Brightshield, Epic Light Defense, a login calendar milestone hero". The banner gives no reason to want him. | Add one identity line per milestone hero, from bible section 9. Lucan: "A paladin of the Sunken Cathedral, risen from the water to stand with you." Selene, Seraphine, Ulfgar and Azura get matching lines. Do it after retention R2 (PR #79) merges. | small, after PR #79 |
| 11 | C-13, C-14, C-15 | Hero stories break the shard rules: a "first" shard (Solenne), the Sigil's "dark half" (Morwenna, Silas), and the "last" keeper of the Pyre when five keepers are alive (Vaelith). | Solenne: "kept the Light shard safe through the first Sigil war". Morwenna: "wants the Shadow shard for herself". Silas: "sworn to keep the Shadow shard's secrets". Vaelith: "the Pyre's living flame, burned and reborn". | docs only, one batch |
| 12 | C-11, C-12 | Do the ember groves "never stop burning", or did they start when the shard fell? Does the Flame shard "sleep" in the lighthouse, or does it have a bearer? | Saskia: "set the smouldering trees ablaze". Chapter 11 (optional): "...sleeps in the old lighthouse, and that someone guards it." | docs, plus one optional chapter line |
| 13 | P-01 | "The Abyss" (Morwenna's realm) is named nowhere else. | Confirm it is the dark under the Hollow's cavern, beneath Hollow Deep (already in the bible as a proposal). | decision only |
| 14 | K-02 | **Ashmira has no hero story**, the only hero without one. | Comes with the hook. Hook A's line: "The Orchard's warden gave her own name to hide it from the Hollow. A hundred kept seeds remember her back." | text, with HOOK |

## Tier 3: names and words that crowd or echo

| Rank | Id | What's wrong | Proposed fix |
|---|---|---|---|
| 15 | M-03 | Nyx's "Vanish" suggests stealth, but it's a big hit that strips buffs. | **Vanishing Cut** |
| 16 | O-02 | "Skill Tome" is the same item name the genre leader uses. | **Skill Scroll** or **Sigil Script**. This is a bigger change: the item, the shop, quests and the calendar all use it. |
| 17 | N-06 | Rhosyn "the Ember Grove Slinger" and Sienna "the Ember-Grove Archer" are near-identical. | Sienna: "the Fire-Watch Archer" |
| 18 | O-03 | "Hollow / Ashen / Cinder / Pyre" together echo a famous dark-fantasy series. Silas's "Black Gate" echoes a famous novel. | Keep the Hollow (it's ours: they are redeemed by remembering their names). Rule: no new "Lord of Cinder / kindle the flame" style names. Black Gate becomes Bell Crypt Gate if the owner wants. |
| 19 | N-03, N-05 | "Ember" is in many Flame names; Brannoc, Brann and Bram look alike. | Rules only: no new "Ember" names outside Orchard content, and no new "Bran-" names. |

## Tier 4: wording polish

| Rank | Id | Proposed fix |
|---|---|---|
| 20 | M-04 | Hall of Echoes blurb: "...every hero on your team earns a large amount of XP, and you earn Essence." |
| 21 | T-01 | Perrin: "A harbour guard of Saltreach who has never once been late for a watch." (drops the meta words "the new act") |
| 22 | M-05 | Seraphine: "can make the weary stand again" (her kit never revives). Or keep it as legend. |
| 23 | K-03 | Gloam's story is only in `ROSTER.md`, not in the concept data that the art pipeline and LoreTests read. Copy it into the concept data when Gloam's concept entry is made (LoreTests lists `gloam` as pending). |
| 24 | K-04 | Azura, a Sigil Bearer from Act II, is the day-120 calendar hero, so some players meet her before Act II. That's no contradiction (heroes are collected), but calendar text must call her the Tide shard's bearer and never say she was summoned (bible section 9). |
| keep | T-02, T-03, M-06, N-07, C-09, C-10 | Keep "Fifty-Two Pickup", Kaito, "Mirror Veil" and Saoirse Wraithmoor. Bellspire's town-vs-ruin and Stormcrown's three rulers are settled in the bible. |

## What the test now enforces (Tests~ `LoreTests`)
- A chapter line, the Act II intro, a dungeon blurb, a Titan move or any hero story that names a place, faction or
  people missing from the bible **fails** the suite (it was WARN; 0 unknown names in 185 texts today).
- One page per region and faction in [lore/](lore/README.md); every hero a page lists exists.
- Every hero has a story (pending: `ashmira` K-02, `gloam` K-03).
- The milestone heroes (Selene 7, **Lucan 30**, Seraphine 60, Ulfgar 90, Azura 120) match the bible and the roster, and
  `Calendar.Milestones` too, once retention R2 is merged.
- The Titan is named as the bible names it, and no story calls it Hollow or slain. Every Mythical hero is in the bible
  and on the Ember Orchard page.
