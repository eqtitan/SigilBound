# Sigilbound lore bible

The single source for the world: regions, places, factions, peoples, elements and the timeline. Everything players
read (chapter lines, the Act II intro, dungeon and Orchard text, the Titan's moves) and every hero story in
`docs/sigilbound/concepts/` must agree with it. Tests~ `LoreTests` reads the **Names index** at the bottom and fails
when a chapter line or hero story names a place, faction or people that is not listed (a check since 2026-12-05; WARN
mode after the story audit of 2026-12-03). One page per region and faction: [lore/](lore/README.md). Open decisions,
ranked: [FIX_LIST.md](FIX_LIST.md).

Owner: the creative director. A new place, faction or people is added here **first**, in the same PR as the text that
names it. Open questions waiting on the owner are marked **(proposal)**; they are not canon until approved.
Audit and fixes: [CONSISTENCY_AUDIT.md](CONSISTENCY_AUDIT.md). Story hook for the Orchard and Mythical tier:
[ORCHARD_HOOK.md](ORCHARD_HOOK.md).

## 1. The premise in one paragraph

The **Sigil** is an ancient seal of five shards, one per element, that keeps **the Hollow** bound below the world.
On the night it cracked (the **Breaking**, the first line of the campaign) the Hollow came up out of the dark and down
Thornwick Road. Act I follows them east to west across the old heartland to **the Last Pyre**, where they mean to burn
what is left of the Sigil. They fail, but the Sigil does not mend: its five shards flee west on the storm to the harbour
city of **Saltreach** and the wild coast around it, and each chooses a **bearer**. Act II is the race to find the five
**Sigil Bearers** before the Hollow's **new king, the Usurper**, does. The heroes you collect are the people of these
places, plus a few Hollow who remembered their names and turned.

## 2. Elements

| Element | Beats | What it covers in this world | Shard and bearer (Act II) |
|---|---|---|---|
| Flame | Gale | fire, forges, charcoal, magma and living stone, candles, hearths, the ember trees | Flame shard: kept at Saltreach's old lighthouse hearth by Saint Wick (keeper); borne by **Pyrrhus Sunderflame** |
| Gale | Tide | wind, storms, lightning, and the wild green that the wind carries: woods, thorns, pastures | Gale shard: on the Storm Coast; its spirit is **Zephyrine**; borne by **Skarn Stormbearer** |
| Tide | Flame | sea, rivers, marsh, rain, and cold water's other faces: frost and ice | Tide shard: sings under the Wraithmoor barrows; borne by **Azura Deepstar** |
| Light | Shadow | sun, dawn, bells, lamps, glass and lenses, oaths and saints | Light shard: fell among the Ember Groves; borne by **Aurex Lightsworn** |
| Shadow | Light | night, moths and dreams, graves and the dead, mirrors, the Hollow-touched | Shadow shard: in the Black Fens; borne by **Kaelith Shadowborne**, the drowned thing that learned to walk |

Rules:
- The wheel is Flame > Gale > Tide > Flame, and Light and Shadow beat each other (the in-game tip says exactly this).
- **Shadow is not evil and Light is not good.** The Hollow use every element; Shadow heroes include gravediggers, nurses
  and night watchmen.
- Ice and frost are **Tide** (Velka, Drift, Kaija). Wood, thorn and growing things are **Gale** (Rowan, Briar, Sprig),
  except fire-born growth, which is **Flame** (the ember trees, Saskia, Ashmira).
- A **shard** is one fifth of the Sigil. A **bearer** is the one person a shard chooses. A **keeper** guards a shard's
  resting place but does not carry it (Wick, Solenne in the first war). A shard can have a keeper and a bearer at once.

## 3. Regions and places (campaign order)

### Act I · The Shattered Sigil: the old heartland
| # | Chapter | What it is | Other names that belong here |
|---|---|---|---|
| 1 | **Thornwick Road** | farm road, hedges and wheat fields; where the Breaking hit first | Thornwick (village, inn, archive, militia, warrens), the Thornwick old wood, Windward Hill, the waystones |
| 2 | **The Drowned Mill** | a mill swallowed when the river rose that night; its wheel still turns underwater | the mill pond (freezes in winter), the lock |
| 3 | **Ashgrave Pass** | a mountain pass under falling ash; mourners' graves; forge crews; the caldera above it is the **Titan's** bed | the forge pits, the drake-lords' halls under the pass, the charcoal burners |
| 4 | **Saltmarsh Reaches** | stilt-hut marsh folk, reed beds, smugglers | the Saltmarsh chapel, the reed beds |
| 5 | **Bellspire Ruins** | a living market **town** under a ruined bell abbey; the spire's bells fell silent a hundred years ago | the Bellspire abbey (monks, bees, the Bellspire order of lancers), the Black Gate (the abbey's sealed crypt gate), the old sundial, the bell-makers |
| 6 | **The Glass Wastes** | a desert burned to glass in the first Sigil war; singing spires; kilns and lens furnaces | the glass spires, the furnaces |
| 7 | **Stormcrown Heights** | storm-wrapped peaks and high pastures; the hill clans | the High Passes (Ulfgar's realm), the Stormcrown court (Ulfgar's hall), the clans (Faelan is a chieftain under Ulfgar), the foothills |
| 8 | **Hollow Deep** | a mining town in the badlands, above the violet cavern **where the Hollow are made** | the Deep's mines, its infirmary and clock house, the badlands |
| 9 | **Sunken Cathedral** | a cathedral that sank with its choir singing; its drowned congregation wakes | the rose window, the cathedral sisters, the drowned king's court below |
| 10 | **The Last Pyre** | the temple of the eternal flame, kept by the Pyre guard; the Act I finale | the eternal flame, the Pyre's gate |

### Act II · The Sigil Bearers: the storm coast (west)
| # | Chapter | What it is | Other names that belong here |
|---|---|---|---|
| 11 | **Saltreach Harbor** | the harbour city; lamps, docks, rooftops full of chimney gnomes | the old lighthouse, the breakwater, the sea-wall, the tide pools, the bakehouse, the harbour steps |
| 12 | **The Black Fens** | black still fen beyond the city walls | fen barges, sinkholes and tussocks |
| 13 | **Wraithmoor Barrows** | humming barrows of dead kings; flooded halls below | the barrow gates, the flooded halls, the singing stones |
| 14 | **The Ember Groves** | groves of **ember trees** that always smoulder (charcoal country); since the Light shard fell they blaze | the charcoal village, the kilns, the fire-watch, the dawn watch |
| 15 | **The Storm Coast** | cliffs, a coast road, a wrecking sea; the Usurper's throne on the far headland | the coast road, the coast cliffs, the Hollow throne |
| ✦ | **The Ember Orchard** | the secret heart of the Ember Groves, opened by winning 14-6 (see ORCHARD_HOOK.md) | its ten groves |

### Places outside the campaign map
| Place | What it is | Where |
|---|---|---|
| **Gilded Vault** (dungeon) | the bell-makers' old treasury, guarded by hoard-guards | under the Bellspire abbey (fought in Bellspire scenery) |
| **Hall of Echoes** (dungeon) | a hall where the echoes of past champions train the living | in Ashgrave Pass, among the mourners' graves (Ashgrave scenery) |
| **Sigil Forge** (dungeon) | the Pyre guard's forge, where gear is struck with set marks | at the Last Pyre (Last Pyre scenery) |
| **The Arena** | a sparring ground for rival teams; no story place | (none) |
| **The Abyss** | the dark under the Hollow's cavern; Morwenna's realm | beneath Hollow Deep |

## 4. Factions and orders

| Faction | Who | Notes |
|---|---|---|
| **The Hollow** | the enemy: people and creatures emptied of their names | Made in the cavern under Hollow Deep. A Hollow who **remembers its name** can turn (Malachar, Umbra, Marrow, Nocturne, Bastian, Grimsby). That is why Hollow-touched heroes exist and why some skills carry the word "Hollow". |
| **The Usurper** | the Hollow's current king; Act II's villain | Threw down the true Hollow King, **Vex Hollowking**, who now fights beside you for his crown (owner decision 2026-12-03). Unnamed for now **(proposal: name)**. |
| **The Sigil Bearers** | Pyrrhus, Kaelith, Azura, Aurex, Skarn Stormbearer | One per shard. Merrit is their squire. |
| **The Pyre guard** | keepers of the Last Pyre | Gideon (commander), Ignis and Ansel (priests and censer monks), Juno (fire dancer), Ember Tallow (candle-warden), Kasimir (brander), Vaelith (the Pyre's living flame, burned and reborn). |
| **The dawn wardens** | Aurelia's shield order | first into every breach |
| **The light-guard** | road knights | Lumen Varro and his sister Rhea ("Lumen-Kin" is her guard name) |
| **The Bellspire order** | the abbey's monks and lancers | Oswin, Wendel; Silas keeps the Black Gate |
| **The cathedral sisters** | the Sunken Cathedral's order | Agathe, Nerys, Lucan (paladin); Aelira is the drowned queen, Caspian the drowned king's heir |
| **The roadwardens** | keepers of the waystone lamps | Hobb; Hale forged the lamps |
| **The Stormcrown clans** | the High Passes | Ulfgar is high king; Faelan a clan chieftain; Corwin was exiled from Ulfgar's court |
| **Saltreach's harbour guard** | the city watch | Perrin, Imogen (drummer), Dorian (harbourmaster), Leofric (sea-wall) |
| **The fire-watch and dawn watch** | the Ember Groves' watches | Emeric (fire-watch), Ottavia (dawn watch) |
| **The barrow-folk** | Wraithmoor's people | Saoirse, Ambrose (gate porter), Nyssa |

## 5. Peoples

Humans are most of the world. The others: **gnomes**, **elves**, **dryads** (ember dryad, fen dryad), **sylphs**,
**sprites** (petal sprites), **golems** (hearth, sandstone), **drake-folk**, **tidekin** (merfolk), **barrow wraiths**,
and the beast-folk: **bear-folk**, **hare-folk**, **goat-folk**, **turtle-folk**, **shark-folk**, **crab-folk**,
**lion-folk**, **stag-folk**, **raven-folk**, **cat-folk**, **fox-folk** and **owl-folk**. The **Titan** is none of these
(section 7).

## 6. Timeline

| When | What |
|---|---|
| Long ago | The Sigil is made (by whom is not told) and the Hollow are sealed below Hollow Deep. |
| The first Sigil war | The Hollow break out once; the Glass Wastes burn to glass; Solenne keeps the Light shard safe. The Sigil is resealed. |
| ~300 years before the Breaking | Ottavia begins her watch over the Ember Groves. |
| ~100 years before | Bellspire's bells fall silent; Vorgrim sleeps under Ashgrave; Morvoren drowns in Wraithmoor's flooded halls. |
| Within living memory | **Kharvok, the Ashen Titan, first erupts** out of the caldera above Ashgrave Pass (Cinder Vale and Ilsabet survive it; Kharra is born in its shadow). |
| The Breaking | The Sigil cracks; the Hollow come down Thornwick Road; the river drowns the mill (Act I begins). |
| Act I | Thornwick Road to the Last Pyre. The Hollow are stopped at the Pyre, but the Sigil does not mend. |
| Act II | The shards flee west and choose bearers; the Usurper hunts them; the race ends on the Storm Coast. |
| After 14-6 | The Ember Orchard opens; Ashmira can be awakened. |

## 7. The Titan

**Kharvok the Ashen Titan** is a hunched basalt colossus with an open molten heart, asleep in the caldera above
Ashgrave Pass. It is **not Hollow** and cannot be killed; each day heroes beat it back before it wakes fully, which is
why it is a daily boss with limited tries and damage tiers. Its element changes with the day: its
heart-fire drinks whichever shard-wind blows that day (the Titan screen says so). Heroes tied to it: Kharra Titanborn, Cinder Vale (Titan's Scar),
Ilsabet Cometheart, Vorgrim Ashscale.

Text rules for the Titan: it is "the Titan" or "Kharvok", never Hollow; it is beaten back, never slain (audit C-17);
its moves are described from the player's side, so its targets are "your team" or "one hero" (audit M-07).

## 8. The Mythical tier and Ashmira

Mythical heroes are **grown, not summoned**: no shard can call them; they ripen from Mythical Seeds in the Ember
Orchard. **Ashmira Emberseed** (Flame) is the first. Her two forms, Orchard Warden and Ember Queen, are the two faces of
an ember tree: the slow fire that ripens fruit and the open blaze. Owner decision 2026-12-03: keep the tier name and the
forms and make them ours through this story. Full hook: [ORCHARD_HOOK.md](ORCHARD_HOOK.md).

**Canon (hook A, 2026-12-05):** the Orchard keeps the names the Hollow took. Its ember trees burn without consuming, and each
fruit holds a name the fire caught as it fell. The Hollow cannot see anything that still has its name, so the Orchard
hides in plain sight inside the Ember Groves; the dawn watch has guarded its edge for three hundred years without
knowing. Ashmira, its warden in the first Sigil war, gave up her own name to hide it. Every Mythical Seed is a kept
name; a hundred of them grow her back. The Orchard's ten groves are, in order: The Gate, The Testing Trees, The Smoke
Edge, The Small Names, The Old Crowns, The Scratched Tree (her name, carved out), The Watch Wall, The Returning, The
Heart, The Warden. Their lines are `Game.GroveLore` (Core/Orchard.cs).

## 9. Login calendar milestone heroes

The login calendar (retention stage R2, `docs/sigilbound/design/RETENTION.md` decision D1) gives five heroes on fixed
logged-in days. They are ordinary roster heroes, so their canon is their own story; nothing about the calendar changes it.
Calendar text may call a milestone hero by name, rarity, element and role, plus at most the one-line identity below
(banner lines wait for retention R2, FIX_LIST.md K-01). Tests~ `LoreTests` checks this list against the
roster and, once R2 is merged, against `Calendar.Milestones`.

| Day | Hero | Identity (from their story) |
|---|---|---|
| 7 | Selene Tidewhisper | a moon-priestess of the tides |
| 30 | Lucan Brightshield | paladin of the Sunken Cathedral (the cathedral sisters) |
| 60 | Seraphine of the Seventh Bell | the bell-saint |
| 90 | Ulfgar Stormwall | high king of the Stormcrown clans |
| 120 | Azura Deepstar | bearer of the Tide shard (a Sigil Bearer) |

## 10. House style for story text

- Present tense for chapter lines; two short sentences, a third only for a call to action ("End it here.").
- Name places as listed here, with "the" where the chapter has it ("The Black Fens", "Saltreach Harbor").
  British spelling in prose (harbour), except the fixed chapter name **Saltreach Harbor**.
- Plain, warm, a little wry; no modern slang, no real-world brands or game references; no meta words ("the new act").
- Never name another game, studio or character (ART_BIBLE section 11), here or in prompts.

## Names index

Read by Tests~ `LoreTests`. One name per line, `- kind: Name`. A word of a listed name, a hero's name word or an
element word is known; anything else capitalized mid-sentence in a chapter line or hero story is reported.

- region: Thornwick Road
- region: The Drowned Mill
- region: Ashgrave Pass
- region: Saltmarsh Reaches
- region: Bellspire Ruins
- region: The Glass Wastes
- region: Stormcrown Heights
- region: Hollow Deep
- region: Sunken Cathedral
- region: The Last Pyre
- region: Saltreach Harbor
- region: The Black Fens
- region: Wraithmoor Barrows
- region: The Ember Groves
- region: The Storm Coast
- region: The Ember Orchard
- place: Thornwick
- place: Windward Hill
- place: Ashgrave
- place: Saltmarsh
- place: Bellspire
- place: Black Gate
- place: Glass Wastes
- place: Stormcrown
- place: High Passes
- place: Saltreach
- place: Wraithmoor
- place: Barrows
- place: Gilded Vault
- place: Hall of Echoes
- place: Sigil Forge
- place: Arena
- place: Abyss
- place: Coast Road
- place: Storm Coast
- place: Pyre
- faction: Hollow
- term: Hollow King
- faction: Usurper
- faction: Sigil Bearers
- faction: Pyre guard
- faction: dawn wardens
- faction: light-guard
- faction: Bellspire order
- faction: cathedral sisters
- faction: roadwardens
- faction: Stormcrown clans
- faction: harbour guard
- faction: fire-watch
- faction: dawn watch
- faction: barrow-folk
- milestone: 7 selene
- milestone: 30 lucan
- milestone: 60 seraphine
- milestone: 90 ulfgar
- milestone: 120 azura
- people: gnome
- people: elf
- people: dryad
- people: sylph
- people: sprite
- people: golem
- people: drake-folk
- people: tidekin
- people: barrow wraith
- people: bear-folk
- people: hare-folk
- people: goat-folk
- people: turtle-folk
- people: shark-folk
- people: crab-folk
- people: lion-folk
- people: stag-folk
- people: raven-folk
- people: cat-folk
- people: fox-folk
- people: owl-folk
- term: Sigil
- term: Breaking
- term: Titan
- term: Kharvok
- term: Mythical Seed
- term: Mythical Seeds
- term: Seeds
- term: Essence
- term: Mythical
- term: Act I
- term: Act II
- term: Light
- term: Shadow
- term: Flame
- term: Gale
- term: Tide
