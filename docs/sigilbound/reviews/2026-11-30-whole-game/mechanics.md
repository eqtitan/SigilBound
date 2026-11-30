# Mechanics and combat review (main 3e4a408, 2026-11-30)

Reviewer: character-mechanics agent. Read only: no repo file was edited, nothing was run in `unity/Tests~`.
Sources: `unity/Assets/Sigilbound/Core/Battle.cs`, `GameData.cs`, `SkillText.cs`, `Trials.cs`, `Relics.cs`, `Kit/Impact.cs`;
`Client/BattleController.cs`, `CharacterView.cs`, `SkillFx.cs`, `Sound.cs`; `docs/sigilbound/MECHANICS.md` (sections 1-14), `PLAN.md`
phase G; `unity/Tests~` (MechanicsTests, TitanMechanicsTests, RelicTests, IntentTests, ParityTests, PolishTests, ExtrasTests);
brain lessons L006, L015, L020, L038, L053, L055, L068. The lead's runs in this folder were read:
`tests-suite.txt` ends "All checks passed."; `tests-roles.txt` spread 6.8 pts (Attack 48.5 / Defense 50.1 / HP 47.3 / Support 54.1);
`tests-campaign60.txt` Act II L/S mid 86.3% / strong 95.6%, one Act II stage with mid under 50% (15-6).

No critical findings: the simulation is deterministic, the turn loop, Break, enrage, Revive, Execute and the Puzzle behave
as documented in every case I traced, and I found no crash or soft-lock path. Severity below is about players seeing wrong
information or the Titan reward being exploitable.

---

## High

### H1. Pull gets round the Titan's turn-meter immunity (Titan reward exploit, untested)
- **Evidence:** `Battle.cs:657` makes the Titan immune to `Stun` and `TmDrain` only. `Battle.cs:663-670` (`FxType.Pull`) takes
  turn meter from any target, the Titan included, and gives it to the attacker. Pull is a Unity-only mechanic (ROSTER.md 4),
  added after the web-era immunity rule, which was never extended to cover it. Heroes: `pike` (Hook Swing 15% at 50%, Reel In 30%, cooldown 3) and `jory`.
  MECHANICS.md 9.1: "the Titan is immune to Stun and TmDrain". The Titan fight ends after `TitanTurns` = 20 Titan turns
  (`Battle.cs:305,316`), so every point of meter taken from the Titan gives the team more turns, and so more reward damage.
- **Estimate (not measured):** Reel In takes about 0.3 of a Titan turn each time it lands. A Pike who keeps using it could
  add something like 10-25% more team turns over 20 Titan turns. Measure it with `-- titandmg` using a team that includes Pike.
- **Tests:** no test puts Pull, Stun, TmDrain or Break on a Titan unit. TitanMechanicsTests only checks clips, timing and goldens; MechanicsTests:74-81
  checks Pull on an ordinary unit only.
- **Fix:** in `ApplyFx`, add `FxType.Pull` to the Titan immunity ("Immune" text, no meter moved). Also decide on purpose
  whether Slow on the Titan should stay, since it has the same effect on turns. Add a test that applies Stun, TmDrain, Pull and a full
  Break meter to `Battle.TitanUnit(...)` and checks Tm, Effects and the "Immune" events. Re-run `titandmg`; the goldens in
  TitanMechanicsTests only change if a probe team holds Pike or Jory.

### H2. Skill text disagrees with the numbers (heals, shields, Last Light, and who gets the effect)
- **Evidence:** the `SkillText.cs` header says "generated from data, so always accurate". It is not accurate, for two reasons:
  1. **Pace and ShieldScale are left out.** `Fx()` prints `heals {Pct}% HP` and `Shield = {Pct}% of caster HP` (`SkillText.cs:31,38`), and `Passive()` prints
     Last Light's `heals all allies {FallHeal}%`. But `HealUnit` multiplies by `Pace` 1.6 (`Battle.cs:648`), and shields use
     `Pct × 0.8 × 1.6` (`Battle.cs:682`). Outside the Titan fight, Kindle's "heals 15% HP" really heals 24%, Aegis of Dawn's "Shield = 20%" really gives 25.6%,
     and Ember's Last Light "15%" really heals 24%. Only in the Titan fight (Pace 1) is the text right.
  2. **Effects aimed at allies read as aimed at enemies.** `who` is only ever `" on self"` (`SkillText.cs:29`). `FxTo.Allies`
     effects on damage skills print with no recipient. Brann's Ember Brawl, Kharra's Caldera Quake and Bastian's Brawl read
     "Hits all enemies … · ATK Up (2t)", Zephyrine's Gale Dance "· SPD Up (2t)", and Selene's Ebb and Flow "fills Turn Meter by 20%". In each case the buff goes to the
     hero's own team (`GameData.cs:171,172,192,196,213`). Talvo's self Turn Meter on Blazing Flourish is missing "on self"
     because the `Tm` case ignores `who` (`SkillText.cs:32`).
- **Tests:** MechanicsTests:274 checks key words only, not amounts or recipients.
- **Fix:** have SkillText take the battle multipliers (`Battle.Pace`, `Battle.ShieldScale`) and print the real share, or say
  "(×1.6 battle pace)" once in the legend. Add `" on allies"` and `" on enemies"` for `FxTo.Allies` and `FxTo.Enemies`, and use `who` in every case.
  Add a test: for every hero skill, the printed heal and shield percentage equals the value the engine applies on a
  1000-HP dummy at round 1, and every effect with a non-default recipient names that recipient.

---

## Medium

### M1. An Execute shows as a poison tick
- **Evidence:** `Battle.cs:501` makes the Execute blow `ApplyDamage(t, t.Hp, u, ev, false, 1, true)`, passing `dot = true` so that
  shields are ignored. The client branches on `e.Dot` (`BattleController.cs:806`): green number, poison smoke
  (`SkillFx.DebuffTick(..., "poison")`), no hit sound, no hit reaction and no hit-stop. Corwin, Nocturne and Ottavia's finishers
  therefore land as a green tick next to "Executed".
- **Fix:** add a separate flag (`BattleEvent.Execute`, or a `bypassShield` parameter on ApplyDamage that is not reported as `Dot`) and show the blow as a
  heavy hit (Hit_Big or Death, CRIT-style number). Add a MechanicsTests check that the Execute Damage event is not `Dot`.

### M2. Burn ticks look like Poison
- **Evidence:** DoT Damage events carry no effect type (`Battle.cs:289`, the `Dot` flag only). The client always calls
  `DebuffTick(pos, "poison")` (`BattleController.cs:806`), so Burn shows a green number and poison smoke. The `"burn"` branch of
  `SkillFx.DebuffTick` (`SkillFx.cs:751`) is never reached. MECHANICS.md 4.5 lists Poison and Burn ticks as separate feedback.
- **Fix:** set `Fx = e.Type` on the tick's Damage event in `TurnStart`. The client then passes `"burn"` and uses a flame-orange number.

### M3. The client applies "percent of the Titan's placeholder MaxHp" (L053 again, in presentation)
- **Evidence:** `BattleController.cs:818` uses `v.Hit(e.Crit || e.Amount / MaxHp > 0.14f)`, and `:820` uses `ArenaEvents.RaiseHit(..., e.Amount / MaxHp, ...)`.
  The Titan's MaxHp is 99,999,999, so `Titan_HitBig` only plays on crits, and the arena's reaction to hits on the Titan is about 0. MECHANICS.md
  13.1 says "a stagger and a braced fist on heavy ones (crit or over 14% of max HP)".
- **Fix:** for the Titan, use `Relics.TitanMaxHp` (220,000) as the denominator, or a share of `TitanSpec.Health`. Extend
  L053's Prevention to cover client thresholds as well as damage rules.

### M4. MECHANICS.md 4.5 and 3.1 feedback that was never built
- **Evidence:** `ShowEvents` (`BattleController.cs:838-864`) shows Taunt, Pull, Cleanse and Strip as floating text plus the generic
  buff or debuff pulse. Not implemented:
  - Taunt: chest beat and red ground ring.
  - Pull: 0.15 m lurch plus tether streak, and Knocked_Down "or Pull" (3.1).
  - Cleanse and Strip: glance and icon-colour burst.
  - Revive: light pillar (`ReviveRoutine`, `CharacterView.cs:593`, has no effect).
  - Poison and Burn: tick flinch.

  Stunned is spec'd to hold "until the skipped turn ends" (3.1), but `StunRoutine` returns to idle after a fixed 2.4 s (`CharacterView.cs:697`),
  so at 1x a stunned hero usually stands up before its lost turn. The Block trigger is spec'd as absorb ≥ 60% or DefUp; the code blocks 50% of
  non-big hits at random for Defense and shield heroes, even when HP is lost (`CharacterView.cs:581`).
- **Fix:** either implement these items (each one is small) or mark them "deferred" in MECHANICS.md 4.5 with a date. The
  stun fix: keep the loop while `Unit.Has(FxType.Stun)` and return to Idle on the "Stunned!" lost turn.

### M5. Effects put on the attacker during its own turn lose a turn at once (Wisp's Flare)
- **Evidence:** `Battle.cs:532`: Flare's `ApplyFx(t, u, AtkDown 2t)` has `self = false`, so it is not `Fresh`. The attacker's own `EndTurn`
  (`Battle.cs:299`) then counts it down straight away, so "ATK Down (2 turns)" (Passive text, `SkillText.cs` Passive) lasts one of
  the attacker's turns. The Break rule already handles this case (`Battle.cs:600`: `Fresh = t == _current`), but ApplyFx does not.
- **Tests:** MechanicsTests:104 checks `a.Has(AtkDown)` right after `Act`, not after `EndTurn`.
- **Fix:** in `ApplyFx`, set `Fresh = self || r == _current` for new and refreshed effects. Test that Flare's ATK Down is still there
  after the attacker's EndTurn and after its next turn.

### M6. A self-cast shield that refreshes an existing one is not Fresh
- **Evidence:** `Battle.cs:684`: the refresh branch sets `Val` and `Turns = 2` but never sets `Fresh`, while a new self shield is Fresh
  (`:685`) and every other refreshed self effect is too (`:687`). Odo's Thick Hide, Gorrum's Molten Hide, Kharra's Stoneblood and Hask's Gale Wall (the caster's own copy)
  re-cast onto an existing shield last one of the holder's turns, not two. Inherited from web `battle.js:255`.
- **Fix:** add `if (self) existing.Fresh = true;`. This is a web-parity divergence, so mark it Unity-only in MECHANICS 9.1 and run `-- roles`
  and `-- campaign 60` (L020).

### M7. Projectile and beam head brightness depends on frame rate (breaks the time-based hard rule)
- **Evidence:** `SkillFx.cs:218` `Hold => max(0.06, dt × 1.6)`. The projectile head (`:588-591`), the charge glow (`:564`) and the beam
  muzzle and contact (`:692-693`) emit one additive particle each frame with that lifetime. The number overlapping is about 1.8 at
  30 fps, 3.6 at 60 and 7.2 at 120, so the heads are about 4x brighter at 120 than at 30. Trails already use `Rate(ref acc, n)` correctly.
- **Fix:** draw the head as one sprite that moves with the projectile (one particle, updated each frame), or set `Hold = 1.6 × dt` with no 0.06 floor
  and keep the 0.06 only for the first frame. Add a FrameRateTests check that live head particles are about 1-2 at 30, 60 and 120 fps.

---

## Low

- **L-1. Self effects land on a dead attacker.** `Battle.cs:536`: `FxTo.Self` recipients are `{ u }` with no `Alive` check. If a Counter kills
  the attacker (`:518-525`), Ilsabet's AtkUp, Nyssa's SpdUp or Talvo's Tm still apply. The result is a Status event and "ATK Up" over a corpse, plus
  effects on a dead unit. Fix: `u.Alive ? new List<Unit>{u} : empty`.
- **L-2. Results-screen damage is skewed.** `Battle.cs:617`: `DmgDealt += dmg` counts the shield-absorbed part and overkill. DoT ticks have
  `src = null` (`:289`), so Poison and Burn heroes get no credit. Fix: store the applier on `Effect.Source` and count `min(remaining, hp before)`.
- **L-3. Turn-meter overflow is discarded.** `BeginTurn` sets `Tm = 0` (`Battle.cs:266`), so TM+ on a unit already at or above 1000 is wasted.
  This is web parity, but it is undocumented. Add a line to MECHANICS 9.1 ("excess meter is lost").
- **L-4. Cleanse removes Broken (and Stun).** `IsBuff(Broken)` is false, so `Cleanse` (`Battle.cs:672`) wipes a Break while
  BreakGuard stays at 2. That is probably fine, but it is not in 9.3. Document it or exclude Broken.
- **L-5. A Counter is the basic's damage only.** `Battle.cs:523` calls `Hit` and never the basic's `Fx` (no Burn, Slow or Stun on counters).
  9.1 says "half-power basic". Say "damage only".
- **L-6. The AI self-Taunt rule misses SELF-target taunts.** `Battle.cs:345` only matches `f.To == FxTo.Self`. Odo, Hask, Gorrum and Kharra
  taunt through `FxTo.Target` on a `SELF` skill, so they can re-cast while still taunting (the `Useful` check only helps when the other effects are also up).
  Fix: treat `To == Target && sk.Target == Self` as self.
- **L-7. The two daily-element clocks disagree.** The Titan uses local `DayOfWeek % 5` (`GameData.cs:350`), so Flame and Gale come two days a
  week and Tide, Light and Shadow one. Dungeons use UTC days % 5 (`Trials.cs:63`). Both are web parity. Worth an owner note, because Titan rewards per element
  differ by up to 3.6% (L038 goldens: Gale 1,061,452 vs Shadow 1,105,628).
- **L-8. Heartfire Torrent lore vs effect.** "Pours a torrent of molten fire" (`GameData.cs:335`), but it applies Poison (green tick), not Burn
  (`:329`). Either change the lore wording or (Unity-only) switch it to Burn. The latter moves the Titan goldens and needs `titandmg`.
- **L-9. DoT tick pacing.** MECHANICS 1 says "up to 3 tick numbers per DoT, each a 0.12 s damage beat". The Dot branch `break`s without waiting
  (`BattleController.cs:806`), so all ticks fire in the same frame and stack.
- **L-10. Overlap rule not built.** MECHANICS 2 says the next actor's Ready may start 0.10 s before Return ends. `Loop` is strictly serial
  (`BattleController.cs:633-663`, plus a 0.25 s tail). Mark it as deferred in the doc.
- **L-11. Doc hygiene.**
  - The MECHANICS.md header says "Last updated 2026-11-28", but section 14 is dated 2026-11-29 and has no entry in the change log (section 8).
  - PLAN step 67 asked for `EvType.Revive`; it was never added. The game uses the "Revived!" Text event, and 3.1 still says "Add `EvType.Revive`".
  - The 9.7 table's 15-6 row (8% / 78%) is stale. The lead's run today gives 35% / 73% after the step 109 ease.
- **L-12. Enemies never celebrate.** The Victory state says "winners after the last wave". `Finish` (`BattleController.cs:939-940`) only calls
  `Celebrate(true)`. On a campaign or dungeon defeat the enemy survivors just idle.
- **L-13. Probe noise to watch.** In `tests-campaign60.txt` the strong team does worse than the mid team on 13-5 (88% vs 95%), 13-3 (97 vs 100) and
  3-6 (98 vs 100). This is within the noise of 60 runs, but 13-5 is the largest gap. Re-check it at 200 runs before any curve change.

## Untested branches (no direct check in `unity/Tests~`)
1. Titan immunity to Stun, TmDrain and Break, and Pull on the Titan (H1).
2. Wave change: allies' meter capped at 60%, the enrage clock and `_enrageShown` reset, and effects and Break meters carried across waves (`Battle.cs:319-323, 308`).
3. `Retreat()` result per mode (Titan gives Timeout, so it is still rewarded).
4. Effect durations after `EndTurn` for effects applied during another unit's turn (M5) and for self-shield refreshes (M6).
5. Execute on a Revive holder (it gives "Executed" and then "Revived!"); Execute's event flags (M1).
6. Self effects after the attacker dies to a Counter (L-1).
7. SkillText amounts and recipients against the engine's real values (H2).

## Worth a brain lesson
- **A Unity-only mechanic bypassed an immunity written for its web twin** (H1). Pull is TmDrain plus a gain, but the Titan
  check names TmDrain only. Prevention: a new FxType or SkillDef flag lists every exclusion that applies to its nearest kin
  (Titan Stun/TmDrain, boss Execute, DotCap, Break) and has a test on `Battle.TitanUnit` and on a boss. Systems: balance, titan, tests.
  Related: L053.
- **A reused event flag carried the wrong presentation** (M1, M2). `Dot = true` was borrowed to mean "ignore shields", and the
  client reads `Dot` as "poison tick". Burn and Poison also share the flag. Prevention: an event field the client branches on means one thing only.
  A new rule that needs a different engine path gets its own parameter. Systems: arena, tests.
- **L053 also applies to presentation thresholds** (M3). Hit_Big's 14% and the arena hit share divide by the Titan's placeholder
  MaxHp. Update L053's Prevention: "client thresholds too (grep `/ MaxHp` in Client)".
- **"Generated from data, so always accurate" was false** (H2). The text reads the skill data, but the engine multiplies the result
  (Pace 1.6, ShieldScale 0.8). Prevention: test the text against the engine's applied amount, not against the data. Systems: ui, balance.
- **Per-frame emission with a dt-based lifetime makes brightness depend on frame rate** (M7). Prevention: a frame-rate check counts live
  particles at 30, 60 and 120 fps for every per-frame emitter, not only the random spawns MECHANICS 4.6 listed. Systems: animation, tests.
