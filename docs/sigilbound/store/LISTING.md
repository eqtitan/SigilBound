# Store listing kit (Google Play)

_Refreshed 2026-12-05 for main 7b8c148f (v0.22.0). Rules: `docs/sigilbound/store/PLAY_SPECS.md` (with the store standard `standards/STORE_STANDARD.md`, PR #78) section 5.
Everything here needs the owner's OK before it goes into Play Console. Every claim must be true of the **store
build** (no Friends, no chat). Re-read the copy against the build before each upload: if Renown or the login
calendar land before launch, add a line for them; if a feature is cut, remove its line._

**App name:** Sigilbound (store name; the test build installs as "Sigilbound (Unity)")
**Category:** Games → Role Playing
**Tags:** hero collector, turn-based, fantasy, offline (pick from Play's tag list)
**Contains ads:** No · **In-app purchases:** No
**Contact email (public on the listing):** owner to choose (a support address, not a personal one)
**Website:** optional; the privacy policy page's site works

## Short description (80 characters max)
Summon 150+ heroes, master five elements and topple the colossal Titan.

_(71 characters. Alternative, 75: "Collect 150+ fantasy heroes, break foes with elements and topple the Titan.")_

## Full description (about 2,300 of 4,000 characters)
The Sigil has shattered. Gather a team of champions and fight to restore it.

- **More than 150 unique heroes**: knights, witches, archers, golems, spirits and beast-folk, each with their own look, portrait, weapons and signature effects. Four rarities to summon, and rare Mythical heroes you can only earn.
- **Five elements**: Flame, Gale, Tide, Light and Shadow, each strong against another. Build teams that hit where it hurts.
- **Tactical turn-based battles**: a live turn-order bar where speed decides who strikes first, skills that recharge, buffs and debuffs, stacking poison and burn, counters, revives and knock-downs. Hit a foe with the element that beats it to fill its **Break** bar and make it lose a turn. Play every turn yourself, or switch on Auto and 2x/3x speed.
- **The Titan**: a daily boss that towers over your team, with cinematic camera views: it knuckle-walks in, slams down its Bedrock Hammer, quakes the ground with Faultline Leap and breathes a fiery Heartfire Torrent. Practise against it as often as you like.
- **A story campaign**: two acts, 15 chapters and 90 stages, each chapter a journey through its own place (a drowned mill, a leaning bell tower, glass deserts, a storm coast) to the boss's lair. Every lair is revealed with a cinematic arrival and reacts to the fight: bells toll, pyres roar, lightning strikes the Hollow King's throne.
- **The Ember Orchard**: past the campaign, climb a secret grove stage by stage and gather Mythical Seeds to awaken a Mythical hero.
- **Beat your best**: every stage remembers your best time.
- **A living sky**: if you allow it, the sun and moon follow the real sky where you are (your rough location stays on your phone). Hard mode comes out at night.
- **Real battle sound and music**: armour that clangs like armour, stereo hits, a growling Titan, and battle, boss and coastal themes.
- **More to play**: Dungeons, Arena rivals, daily quests and achievements.
- **Made for every player**: colour-blind palettes, Reduce motion, adjustable text size and gentler flash effects.
- **Plays offline.** No ads. No purchases. Summon odds are shown in the game before every summon.

_(Settings names checked 12-05 in `Client/SettingsScreen.cs`: Colour-blind palette, Reduce motion, Text size, Flash effects.)_

## Graphics

### Icon (512x512)
`icon_512.png` passes Play's specs (512x512, 32-bit RGBA, 221 KB, full-bleed). **AAA note:** it is flat vector art (the
sigil and sword) that says nothing about the game, and a five-pointed star inside a ring can read as occult.
**Proposal for the owner:** a painted icon from game art: the Titan's glowing face, or the sigil held by a hero
from an approved portrait, on the purple ground, readable at 48 px. Not a blocker for internal testing.

### Feature graphic (1024x500)
`feature_1024x500.png` meets the size spec but is the same flat sigil with text. Play shows it above the listing
and as the trailer's cover, so it is the most-seen art. **Brief:** key art built from a real-GPU store-tour frame:
the Titan (left two-thirds, crown glowing) facing three approved heroes in the foreground, the SIGILBOUND
wordmark on the right third, no small text, nothing important within 15% of the edges. 24-bit PNG or JPEG, no alpha.
Owner approves.

### Phone screenshots: 8 at 1920x1080 landscape
**Source:** the store-frames tour, built 12-05: `powershell -File tools/store-shots.ps1 [-Team a,b,c,d] [-Hero id]` on the
laptop builds the store-look Windows player (`BuildScript.WindowsStoreLook`: `SB_STORE`, five-tab nav, no Friends,
named Sigilbound) and runs `-sbShotsStore` (`Client/ShotsMode.Store.cs`) on its GPU: a seeded late-game save (team of
four at 6★/level 60, Act II open, Hard mode, the Orchard, shards), hint text hidden, several frames per moment to pick
from, at 1920x1080 (phone UI scale) and 1920x1200 (tablet). Output in `store-shots/<date>/` (git-ignored).
Today's smoke tour (run 47474305681) is the composition reference only: it shows the tester nav with Friends, a
fresh save with 3 heroes and software-GL lighting at 1280x720, so none of its frames may be uploaded.

| # | Shot | Caption overlay (optional, short) | Smoke reference |
|---|---|---|---|
| 1 | The Titan towering over the team, crown and fissures glowing, a skill banner up | Topple the colossal Titan | 104-titan-3, 101-titan-intro |
| 2 | Mid-battle with a big elemental hit: CRIT number, WEAK tag, Break bar filling, the team of four | Break foes with the right element | 79-story-crown-6 |
| 3 | A lair reveal at golden hour: The Leaning Bell Tower title over the scene | 15 chapters, 15 lairs | 82-lair-reveal-1 |
| 4 | The summon altar with the odds visible (store nav, five tabs) | Summon from 150+ heroes | 07-summon |
| 5 | Hero page with a Legendary or Mythical hero (approved model only) and stats | Every hero has their own look | 1161-ashmira-hero, 10-hero |
| 6 | The painted world map, Act II with several chapters cleared | A story across two acts | 05-campaign, 17-campaign-act2 |
| 7 | A night battle (Hard mode) with skill VFX | Hard mode comes out at night | 81-story-light-6 |
| 8 | Victory screen with MVP, XP gains and "New best!" | Beat your best | 74-battle-result |

**Approved content only:** before the set goes to the owner, check every hero in every frame against the owner's
sheets (STAGES.md / the hero review sheets). Any hero with an open remodel or a NO-GO is swapped out of the team.
Ashmira's costume is approved (2026-12-02); using her in shot 5 is fine but ties the listing to the Teen rating.

### Tablet screenshots: 4 for 7-inch and 4 for 10-inch, 1920x1200 (16:10)
Same tour at 1920x1200 (the largest the laptop's display shows; Play accepts 16:10): shots 1, 2, 4 and 6 (the wide layouts that show the most on a tablet). Play needs these for
the game to be offered as tablet-ready and featured on tablets.

### Trailer: 30 seconds, YouTube (owner's channel, public or unlisted, ads off)
Captured from the same store-frames build on a real GPU at 1920x1080, 60 fps; edited only by cutting, no invented
scenes. Music: the game's own battle and boss themes (check their licences in CREDITS.md allow promotional use).

| Time | Shot | On-screen text |
|---|---|---|
| 0-3 s | Black, sigil shatters into the title (intro screen) | SIGILBOUND |
| 3-8 s | A lair reveal fly-in (Bell Tower) cutting to the team's arrival | The Sigil has shattered |
| 8-14 s | Three fast battle beats: element hit with WEAK, a Break, an ultimate with VFX | Master five elements |
| 14-17 s | Summon: shard flies, the reveal of a Legendary | Summon 150+ heroes |
| 17-25 s | The Titan: knuckle-walk entrance, Bedrock Hammer slam, Heartfire Torrent | Topple the Titan |
| 25-28 s | Victory screen with "New best!" | |
| 28-30 s | Logo card (no store badges or prices in the video) | SIGILBOUND · Play offline. No ads. |

Needs: a scripted camera path or the tour's existing cinematic moments, a capture tool on the laptop (OBS or
ffmpeg), and one editing pass. The owner uploads to YouTube and pastes the URL into Play Console.

## Content rating (IARC questionnaire answers)
- Violence: fantasy violence against fantasy characters, no blood or gore.
- Sexuality: **mild suggestive themes** (Ashmira's costume shows cleavage; no nudity). Expected rating:
  **PEGI 12 / ESRB Teen / IARC 12+** (was PEGI 7 before Ashmira).
- Users can't interact: the store build has no Friends or chat for v1 (owner decision 2026-11-28). Answer yes, with reporting and blocking, once Friends ships.
- No gambling with real money. Summoning uses in-game shards only (no purchases), odds shown in the game.
- No location sharing, no personal information requested. (The optional approximate location for the real-sun sky stays on the device.)
- Target audience: 13 and over (Families policy does not apply).

## Data safety form (matches PRIVACY.md)
- **No data collected or shared** in the store build (Friends and chat aren't in it for v1; READINESS.md item 8 has the full answers and what changes when Friends ships). Holds only once READINESS item 19 (Unity engine services off) is done.
- No location, contacts, photos, financial or health data collected. No ads ID. The game may ask for approximate location to place the real sun in the sky; it is used only on the device and never sent, so it is not "collected" under Play's definition (READINESS.md item 8).
