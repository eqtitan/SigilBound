# Friends leaderboard: design spec (not built)

Status: **design only**, written 2026-12-04 for when Friends works. Nothing in the game sends or shows a board today.
Owner decision needed before building: the open questions in section 8.

## 1. What it is
A per-stage board of **best clear times among you and your friends**. It answers "who on my friends list beat this stage
fastest, and with what team?". It is not a global board: the server cannot check a time is real (section 6), and a small
board among friends keeps the stakes low enough that trusting the client is fine.

## 2. What we already have
- **Times**: `Core/BestTimes.cs` keeps one record per stage key in save version 2:
  `"best": { "stage:12": { "t": 571, "day": "2026-12-03", "power": 16187, "team": "ulfgar,morwenna,vex,azura" } }`.
  Keys: `stage:N`, `hard:N`, `orchard:K`, `dungeon:<key>:<floor>`. `t` is tenths of a second.
- **The fair clock** (B15, written in BestTimes.cs): game time, the same at 1x/2x/3x, pauses and the Retreat? dialog stop it,
  and manual thinking counts once in real seconds. A board needs nothing more from the clock.
- **Friends**: `Client/Online.cs` and `functions/api/sb` (Cloudflare Pages + D1). Players have an id, a name, a friend code
  and a `NetProfile` (cleared, power, titanBest, heroes) that the client already uploads. Blocking exists.
- **Store builds** (`SB_STORE`) leave Online out completely. The board only exists where Friends exists.

## 3. Player-facing design
- **Results screen**: under "Time 0:57 · Best 0:52 · New best!" a second line, only when signed in and at least one friend
  has a time for this key: "Friends: 2nd of 5". A tap opens the board.
- **Stage list and Orchard tiles**: the stage info sheet gets a "Friends board" button next to the best time.
- **The board sheet** (an info modal, UI_STANDARD rule 6): rows of rank, name (you highlighted), time, team power and the
  four team faces. At most 50 rows; you are always shown, pinned at the bottom if you are below row 50.
- **"Near my power" toggle**: only friends whose team power for that time was within ±20% of yours. It answers
  "is my team fast for its strength?" without a separate board per power bracket.
- **Empty states**: no friends: "Add friends to compare times." No friend has cleared it yet: "No friend has a time here yet.
  Yours is the one to beat."
- **No push notifications and no "you were beaten" alerts** in v1. That is a retention lever for the owner to decide (section 8).

## 4. Data and wire format
- **Upload**: a new best is sent as `POST /api/sb/best` with `{ key, t, day, power, team }`, the same fields as the save
  record. The first sign-in after the feature ships sends every record in `best` in one `POST /api/sb/bests` (batch, at most
  500 keys), so old bests count at once.
- **Offline**: unsent bests wait in their own PlayerPrefs queue (like the Friends credentials, never in the game save) and go
  on the next successful call. The save stays the source of truth: a lost queue is rebuilt from `best`.
- **Server table** (D1): `best(player_id, key, t, day, power, team, set_at, PRIMARY KEY (player_id, key))`. Upsert only
  when the new `t` is lower. An index on `key` serves the board.
- **Read**: `GET /api/sb/board?key=stage:12` returns `{ key, entries: [{ id, name, t, day, power, team }] }` for you and
  your accepted friends, minus anyone either side has blocked.
- **Order** (one rule, in Core so client and tests share it: `Core/Leaderboard.cs`, `Rank(entries)`): lower `t` first;
  ties go to the earlier `day`; then the lower `power` (the weaker team did it); then the name.

## 5. Rules for a fair board
- A time is only recorded for a **win** (already true).
- Times from **Auto Climb and Replay runs count**: they are real wins on the same clock.
- A **form 2 or relic** on the team is fine: the team string records it and players can see it.
- **Save rollback or a restored backup**: the server keeps the lower time. A player can't raise a time they set.
- **Renamed heroes** keep their ids, so team strings stay valid (C-03 Firth Lowwick kept the id `tallow`).

## 6. Cheating and checks
Clients are not trusted, but friends boards are low stakes. The server rejects:
- a `key` that is not a known stage key shape, or a stage the player's profile hasn't cleared (`cleared` in NetProfile);
- `t` below a floor per key (no stage can be won in under 5 s of game time; refine the floor from real data, e.g. the 1st
  percentile of the first month of times);
- a `team` with an unknown hero id, more than 4 heroes, or a `power` far above the player's profile power (more than 1.5x);
- more than 60 best uploads per hour per player.
A global board would need the server to re-run the battle from its seed and inputs. That is out of scope here.

## 7. Building it (when Friends is live)
1. Core `Leaderboard.Rank` and the server's key and floor checks, with Tests~ (order, ties, blocked friends, near-power filter).
2. Server: the `best` table, `POST best`, `POST bests`, `GET board`, with its checks. A migration in `functions/api/sb`.
3. Client: the upload queue in Online.cs (`#if !SB_STORE`), sent after `RecordTime` returns a new best.
4. UI: the Results line, the stage info button and the board sheet at all 13 display shapes, plus a ShotsMode shot with a
   fake board (no network in tours).
5. A What's New line ("new: Friends board: ...") and a tester checklist item.
Rough size: one client PR plus one server PR, about 2 days each.

## 8. Open questions for the owner
1. Which boards ship first: campaign stages only, or Hard, the Orchard and dungeon floors too? (The spec covers all keys.)
2. Should the Results screen say when a friend's time is beaten ("You beat Mira's 0:58")?
3. Should a friend get told when their time is beaten? (A notification is a retention lever; it needs a settings switch.)
4. Is ±20% the right "near my power" window?
