// Reads and writes saves in the web game's JSON layout (public/game/state.js and modes.js), and
// its "SB1." save codes: "SB1." + base64(UTF-8 JSON). Codes made by the web game load here, and
// codes made here load in the web game.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Core
{
    public static class SaveCodec
    {
        public const string Prefix = "SB1.";

        static readonly string[] SlotKeys = { "weapon", "helm", "chest", "boots" };          // GameData.Slot order
        static readonly string[] SetKeys = { "fury", "vigor", "bulwark", "haste", "keen" };   // GameData.GearSet order
        static readonly string[] QuestKeys = { "win", "summon", "upgrade", "titan", "all" };
        public static string SlotKey(Slot s) => SlotKeys[(int)s];
        public static string SetKey(GearSet s) => SetKeys[(int)s];
        public static int SetIndex(string key) { int i = Array.IndexOf(SetKeys, key); return i < 0 ? 0 : i; }

        static string StatKey(Stat s) => s switch
        {
            Stat.AtkPct => "atkPct", Stat.HpPct => "hpPct", Stat.DefPct => "defPct", Stat.SpdPct => "spdPct",
            Stat.Spd => "spd", Stat.Crit => "crit", Stat.Cdmg => "cdmg", Stat.Atk => "atk", Stat.Hp => "hp", _ => "def",
        };
        static Stat StatFrom(string k) => k switch
        {
            "atkPct" => Stat.AtkPct, "hpPct" => Stat.HpPct, "defPct" => Stat.DefPct, "spdPct" => Stat.SpdPct,
            "spd" => Stat.Spd, "crit" => Stat.Crit, "cdmg" => Stat.Cdmg, "atk" => Stat.Atk, "hp" => Stat.Hp, _ => Stat.Def,
        };

        // ---------- save codes ----------
        public static string ToCode(SaveData s) => Prefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(ToJson(s)));

        // Same checks as importSave(): the "SB1." prefix, whitespace anywhere is ignored, and the JSON
        // must have a heroes array and a numeric gold. Returns null if the code isn't valid.
        public static SaveData FromCode(string code)
        {
            if (code == null) return null;
            code = code.Trim();
            if (!code.StartsWith(Prefix, StringComparison.Ordinal)) return null;
            try
            {
                var b64 = new string(code.Substring(Prefix.Length).Where(c => !char.IsWhiteSpace(c)).ToArray());
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                return FromJson(json);
            }
            catch (FormatException) { return null; }
            catch (ArgumentException) { return null; }
        }

        // ---------- JSON -> SaveData ----------
        public static SaveData FromJson(string json)
        {
            var root = Json.Parse(json) as Dictionary<string, object>;
            if (root == null || Json.Arr(root, "heroes") == null || !(root.TryGetValue("gold", out var gold) && gold is double)) return null;
            var s = new SaveData { sourceJson = json };
            s.v = Json.Int(root, "v", 1);
            s.started = Json.Bool(root, "started");
            s.nextUid = Json.Int(root, "nextUid", 1);
            s.gold = Json.Int(root, "gold", 5000);
            s.essence = Json.Int(root, "essence");
            var sh = Json.Obj(root, "shards");
            if (sh != null) { s.shardCommon = Json.Int(sh, "common"); s.shardMystic = Json.Int(sh, "mystic"); s.shardRadiant = Json.Int(sh, "radiant"); }

            var keptGearUids = new HashSet<int>();
            var keptUids = new List<int>();
            foreach (var o in Json.Arr(root, "heroes"))
            {
                var id = Json.Str(o, "id");
                if (Hero(id) == null)
                {
                    // Unknown hero (a newer or branch build): kept as it is and written back, never dropped.
                    if (!(o is Dictionary<string, object>)) continue;
                    s.keptHeroes.Add(Json.Write(o));
                    keptUids.Add(Json.Int(o, "uid"));
                    var kg = Json.Obj(o, "gear");
                    if (kg != null) foreach (var kv in kg) if (kv.Value is double gu && gu != 0) keptGearUids.Add((int)gu);
                    continue;
                }
                var h = new HeroSave { uid = Json.Int(o, "uid"), id = id, level = Json.Int(o, "level", 1), xp = Json.Int(o, "xp"), stars = Json.Int(o, "stars", NaturalStars(Hero(id).Rarity)), locked = Json.Bool(o, "locked") };
                var g = Json.Obj(o, "gear");
                if (g != null) foreach (Slot sl in Enum.GetValues(typeof(Slot))) h.SetGear(sl, Json.Int(g, SlotKey(sl)));
                // skillLv: an array that can have holes ([null, null, 2]) when a later skill was upgraded first.
                h.skillLv = (Json.Arr(o, "skillLv") ?? new List<object>()).Select(x => x is double d ? Math.Max(0, Math.Min(4, (int)d)) : 0).ToList();
                s.heroes.Add(h);
            }
            foreach (var o in Json.Arr(root, "gear") ?? new List<object>())
            {
                // Gear worn by a kept (unknown) hero stays with it, out of this build's bag.
                if (o is Dictionary<string, object> && keptGearUids.Contains(Json.Int(o, "uid"))) { s.keptGear.Add(Json.Write(o)); keptUids.Add(Json.Int(o, "uid")); continue; }
                int slot = Array.IndexOf(SlotKeys, Json.Str(o, "slot"));
                if (slot < 0) continue;
                var g = new GearSave { uid = Json.Int(o, "uid"), slot = slot, rarity = Math.Max(1, Math.Min(5, Json.Int(o, "rarity", 1))), set = SetIndex(Json.Str(o, "set")), level = Json.Int(o, "level"), locked = Json.Bool(o, "locked") };
                foreach (var sub in Json.Arr(o, "subs") ?? new List<object>())
                    g.subs.Add(new SubStatSave { stat = (int)StatFrom(Json.Str(sub, "stat")), val = Json.Int(sub, "val") });
                s.gear.Add(g);
            }
            // Drop links to gear that isn't in the bag (keeps stats consistent).
            var gearUids = new HashSet<int>(s.gear.Select(g => g.uid));
            foreach (var h in s.heroes) foreach (Slot sl in Enum.GetValues(typeof(Slot))) if (h.GetGear(sl) != 0 && !gearUids.Contains(h.GetGear(sl))) h.SetGear(sl, 0);
            var heroUids = new HashSet<int>(s.heroes.Select(h => h.uid));
            s.team = (Json.Arr(root, "team") ?? new List<object>()).OfType<double>().Select(d => (int)d).Where(heroUids.Contains).Distinct().Take(4).ToList();
            int maxUid = s.heroes.Select(h => h.uid).Concat(s.gear.Select(g => g.uid)).Concat(keptUids).DefaultIfEmpty(0).Max();
            s.nextUid = Math.Max(s.nextUid, maxUid + 1);

            s.cleared = Math.Max(0, Math.Min(TotalStages, Json.Int(root, "cleared")));
            s.hardCleared = Math.Max(0, Math.Min(s.cleared, Json.Int(root, "hardCleared")));
            s.tomes = Math.Max(0, Json.Int(root, "tomes"));
            var ach = Json.Obj(root, "ach");
            if (ach != null) s.ach = ach.Where(kv => Json.Bool(ach, kv.Key)).Select(kv => kv.Key).ToList();
            foreach (var t in Json.Arr(root, "teams") ?? new List<object>())
                s.teams.Add(new TeamPreset { uids = (t as List<object> ?? new List<object>()).OfType<double>().Select(d => (int)d).ToList() });
            var pity = Json.Obj(root, "pity");
            s.pityMystic = Json.Int(pity, "mystic"); s.pityRadiant = Json.Int(pity, "radiant");
            var login = Json.Obj(root, "login");
            s.loginLast = Json.Str(login, "last"); s.loginDay = Math.Max(0, Math.Min(Calendar.MaxLoginDay, Json.Int(login, "day")));   // a damaged save can't wrap the next claim (QA r3 N9)
            // Core/LoginGuard.cs (stage 13 fixes): optional; a save without them has no guard yet.
            s.loginRecent = (Json.Arr(login, "recent") ?? new List<object>()).OfType<string>().Where(x => x.Length == 10).Distinct().Take(Game.LoginRecentKeep).ToList();
            var guard = Json.Obj(login, "guard");
            s.loginGuard = guard == null ? new LoginGuardSave() : new LoginGuardSave
            {
                boot = Json.Str(guard, "boot"), anchorUp = Json.Long(guard, "aUp"), anchorWall = Json.Long(guard, "aWall"),
                claimBoot = Json.Str(guard, "cBoot"), nextUp = Json.Long(guard, "nextUp"),
            };

            var d = Json.Obj(root, "daily");
            if (d != null)
            {
                var prog = Json.Obj(d, "progress"); var cl = Json.Obj(d, "claimed"); var runs = Json.Obj(d, "dRuns");
                s.daily = new DailySave
                {
                    date = Json.Str(d, "date"),
                    win = Json.Int(prog, "win"), summon = Json.Int(prog, "summon"), upgrade = Json.Int(prog, "upgrade"), titan = Json.Int(prog, "titan"),
                    cWin = Json.Bool(cl, "win"), cSummon = Json.Bool(cl, "summon"), cUpgrade = Json.Bool(cl, "upgrade"), cTitan = Json.Bool(cl, "titan"), cAll = Json.Bool(cl, "all"),
                    titanTries = Json.Int(d, "titanTries", 3), titanBest = Json.Long(d, "titanBest"),
                    runsVault = runs == null ? Trials.DungeonRuns : Json.Int(runs, "vault"),
                    runsTrial = runs == null ? Trials.DungeonRuns : Json.Int(runs, "trial"),
                    runsForge = runs == null ? Trials.DungeonRuns : Json.Int(runs, "forge"),
                    arenaTries = Json.Has(d, "arenaTries") ? Json.Int(d, "arenaTries") : Trials.ArenaTries,
                };
            }
            else s.daily = new DailySave(); // date "" = a fresh day on the next EnsureDaily

            var st = Json.Obj(root, "settings");
            if (st != null)
            {
                s.settings.speed = Math.Max(1, Math.Min(3, Json.Int(st, "speed", 1)));
                s.settings.auto = Json.Bool(st, "auto"); s.settings.autoReplay = Json.Bool(st, "autoReplay");
                s.settings.autoClimb = Json.Bool(st, "autoClimb") && !s.settings.autoReplay; // Replay and Climb never both on
                s.settings.cam = Json.Str(st, "cam", "angle");
                if (!Json.Bool(st, "camDefault2")) s.settings.cam = "angle"; // modes.js one-time switch to Three-quarter
                s.settings.fpsCap = Json.Int(st, "fpsCap", 60) == 30 ? 30 : 60;
                s.settings.quality = Json.Str(st, "quality", "auto");
                // audio.js: numeric volumes, or the older on/off switches.
                s.settings.sfxVol = Json.Has(st, "sfxVol") ? Json.Num(st, "sfxVol") : st.TryGetValue("sound", out var so) && so is bool sb && !sb ? 0 : 0.8;
                s.settings.musicVol = Json.Has(st, "musicVol") ? Json.Num(st, "musicVol") : st.TryGetValue("music", out var mo) && mo is bool mb && !mb ? 0 : 0.6;
            }

            var stats = Json.Obj(root, "stats");
            s.wins = Json.Int(stats, "wins"); s.summons = Json.Int(stats, "summons"); s.titanBestAllTime = Json.Long(stats, "titanBest");
            s.roster = RosterFrom(Json.Obj(root, "roster"));
            s.playerName = Json.Str(root, "playerName");
            s.gameVersion = Json.Str(root, "gameVersion");
            // Hell's Puzzle (Unity only, Core/Relics.cs): "relics": { "hells_puzzle": { "holder": uid, "thanked": true } }.
            // Anything malformed reads as not owned; a holder missing from the roster goes back to the slot.
            var pz = Json.Obj(Json.Obj(root, "relics"), Relics.PuzzleId);
            if (pz != null) { s.puzzleOwned = true; s.puzzleHolder = Json.Int(pz, "holder"); s.puzzleThanked = Json.Bool(pz, "thanked"); }
            // One-time back-pays (Unity only): "backpay": { "bossTomes": true }. Missing = not paid yet.
            s.bossTomesBackpaid = Json.Bool(Json.Obj(root, "backpay"), "bossTomes");
            Game.FixPuzzle(s);
            // The Ember Orchard (Unity only, Core/Orchard.cs): "orchard": { "cleared": n, "seeds": n, "built": true }. Missing = not started.
            var orc = Json.Obj(root, "orchard");
            s.orchard = new OrchardSave();
            if (orc != null)
            {
                s.orchard.cleared = Math.Max(0, Math.Min(Game.OrchardStages, Json.Int(orc, "cleared")));
                s.orchard.seeds = Math.Max(0, Json.Int(orc, "seeds"));
                s.orchard.built = Json.Bool(orc, "built");
            }

            // Best battle times (Core/BestTimes.cs): "best" from save version 2; a version 1 save simply has none yet.
            s.best = Game.BestFrom(Json.Obj(root, "best"));

            // Weekly and monthly quests (Unity only, Core/Retention.cs): "retention": { "weekly": { "week": "2026-11-30",
            // "n": { "win": 31 }, "claimed": ["w_gear15"] }, "monthly": { "month": "2026-12", ... } }. Missing or malformed
            // reads as empty; Game.EnsurePeriods starts the current week and month.
            var ret = Json.Obj(root, "retention");
            s.retention = new RetentionSave { weekly = PeriodFrom(Json.Obj(ret, "weekly"), "week"), monthly = PeriodFrom(Json.Obj(ret, "monthly"), "month") };
            // Stage R2 (Core/CalendarRenown.cs): "calendar": { "milestones": ["selene"] }, "renown": { "xp": 5120,
            // "claimed": [5, 10], "winsDay": "2026-12-01", "winsToday": 12 }. A missing block stays null so
            // Game.MigrateRetention fills it once from what the save proves; malformed values read as safe ones.
            var cal = Json.Obj(ret, "calendar");
            if (cal != null)
                s.retention.calendar = new CalendarSave { milestones = (Json.Arr(cal, "milestones") ?? new List<object>()).OfType<string>().Distinct().ToList() }; // ids a newer build knows are kept
            var ren = Json.Obj(ret, "renown");
            if (ren != null)
                s.retention.renown = new RenownSave
                {
                    xp = Math.Max(0, Json.Int(ren, "xp")),
                    claimed = (Json.Arr(ren, "claimed") ?? new List<object>()).OfType<double>().Where(v => v >= Renown.RewardEvery && v <= 100000 && v % Renown.RewardEvery == 0).Select(v => (int)v).Distinct().OrderBy(v => v).ToList(),
                    winsDay = Json.Str(ren, "winsDay"), winsToday = Clamp(Json.Int(ren, "winsToday"), 0, Renown.WinCapPerDay),
                };
            // Stage R4 (Core/Hunts.cs): "hunts": [{ id, started, logins, hero, understudy, heroDay, points, pointsDay, today,
            // track, sigils, tomes, closed }] and "huntClock": { launch, seen }. Malformed values read as safe ones.
            foreach (var o in (Json.Arr(ret, "hunts") ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                var id = Json.Str(o, "id");
                if (string.IsNullOrEmpty(id) || s.retention.hunts.Any(x => x.id == id)) continue;
                var h = new HuntSave
                {
                    id = id, started = DateOrEmpty(Json.Str(o, "started")),
                    logins = (Json.Arr(o, "logins") ?? new List<object>()).OfType<string>().Where(x => DateOrEmpty(x).Length > 0).Distinct().OrderBy(x => x, StringComparer.Ordinal).Take(Hunts.LoginsNeeded).ToList(),
                    hero = Json.Bool(o, "hero"), understudy = Json.Bool(o, "understudy"), heroDay = Clamp(Json.Int(o, "heroDay", -1), -1, Hunts.MusterDays),
                    points = Clamp(Json.Int(o, "points"), 0, 1000000), pointsDay = DateOrEmpty(Json.Str(o, "pointsDay")),
                    track = (Json.Arr(o, "track") ?? new List<object>()).OfType<double>().Select(v => (int)v).Where(v => Hunts.Track.Any(t => t.Points == v)).Distinct().ToList(),
                    sigils = Clamp(Json.Int(o, "sigils"), 0, 1000), tomes = Clamp(Json.Int(o, "tomes"), 0, 1000), closed = Json.Bool(o, "closed"),
                };
                var td = Json.Obj(o, "today");
                if (td != null) foreach (var kv in td) if (Enum.TryParse<HuntObjective>(kv.Key, out var ob)) { int v = Clamp(Json.Int(td, kv.Key), 0, Hunts.Objective(ob).DailyCap); if (v > 0) h.today.Add(new CounterSave { id = kv.Key, n = v }); }
                if (h.hero && h.heroDay < 0) h.heroDay = 0;
                s.retention.hunts.Add(h);
            }
            // Stage R3 (Core/Market.cs): "market": { board, rolls, bought, freeDay, freeUsed, paidDay, paid }.
            var mk = Json.Obj(ret, "market");
            if (mk != null)
                s.retention.market = new MarketSave
                {
                    board = Market.IsBoardKey(Json.Str(mk, "board")) ? Json.Str(mk, "board") : "", rolls = Clamp(Json.Int(mk, "rolls"), 0, 100000),
                    bought = (Json.Arr(mk, "bought") ?? new List<object>()).OfType<double>().Select(v => (int)v).Where(v => v >= 0 && v < Market.Slots).Distinct().ToList(),
                    freeDay = DateOrEmpty(Json.Str(mk, "freeDay")), freeUsed = Json.Bool(mk, "freeUsed"),
                    paidDay = DateOrEmpty(Json.Str(mk, "paidDay")), paid = Clamp(Json.Int(mk, "paid"), 0, 64),
                };
            // Live ops LO1 (Core/Events.cs): "events": [{ id, claims: [dates] }].
            foreach (var o in (Json.Arr(ret, "events") ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                var id = Json.Str(o, "id");
                if (string.IsNullOrEmpty(id) || s.retention.events.Any(x => x.id == id)) continue;
                s.retention.events.Add(new EventSave { id = id, claims = (Json.Arr(o, "claims") ?? new List<object>()).OfType<string>().Where(x => DateOrEmpty(x).Length > 0).Distinct().OrderBy(x => x, StringComparer.Ordinal).Take(64).ToList() });
            }
            var hc = Json.Obj(ret, "huntClock");
            if (hc != null) s.retention.huntClock = new HuntClockSave { launch = DateOrEmpty(Json.Str(hc, "launch")), seen = DateOrEmpty(Json.Str(hc, "seen")) };

            var m = Json.Obj(root, "modes");
            if (m != null)
            {
                var dg = Json.Obj(m, "dungeon");
                s.modes.floorsVault = Clamp(Json.Int(dg, "vault"), 0, Trials.DungeonFloors);
                s.modes.floorsTrial = Clamp(Json.Int(dg, "trial"), 0, Trials.DungeonFloors);
                s.modes.floorsForge = Clamp(Json.Int(dg, "forge"), 0, Trials.DungeonFloors);
                s.modes.forgeSet = SetIndex(Json.Str(m, "forgeSet", "fury"));
                var a = Json.Obj(m, "arena");
                if (a != null)
                {
                    s.modes.initialized = true;
                    s.modes.arena = new ArenaSave
                    {
                        points = Json.Int(a, "points", 1000), best = Json.Int(a, "best", 1000), wins = Json.Int(a, "wins"), losses = Json.Int(a, "losses"),
                        seed = Json.Int(a, "seed", 1), week = Json.Str(a, "week"), pendingTier = Json.Str(Json.Obj(a, "pending"), "tier"),
                    };
                }
                var tips = Json.Obj(m, "tips");
                if (tips != null) s.modes.tips = tips.Where(kv => Json.Bool(tips, kv.Key)).Select(kv => kv.Key).ToList();
                s.modes.codes = (Json.Arr(m, "codes") ?? new List<object>()).OfType<string>().ToList();
            }
            return s;
        }
        static int Clamp(int v, int lo, int hi) => Math.Max(lo, Math.Min(hi, v));
        static string DateOrEmpty(string d) => d != null && d.Length == 10 && d[4] == '-' && d[7] == '-' && char.IsDigit(d[0]) && char.IsDigit(d[9]) ? d : "";

        static PeriodSave PeriodFrom(Dictionary<string, object> o, string keyName)
        {
            var p = new PeriodSave();
            if (o == null) return p;
            p.key = Json.Str(o, keyName);
            var n = Json.Obj(o, "n");
            if (n != null) foreach (var kv in n) { int v = Json.Int(n, kv.Key); if (v > 0) p.n.Add(new CounterSave { id = kv.Key, n = v }); }
            p.claimed = (Json.Arr(o, "claimed") ?? new List<object>()).OfType<string>().Distinct().ToList();
            return p;
        }
        // Keys a newer build added inside a period object are kept (it starts from the source object).
        static Dictionary<string, object> PeriodJson(PeriodSave p, string keyName, Dictionary<string, object> src)
        {
            var o = src ?? new Dictionary<string, object>();
            o[keyName] = p.key;
            var n = new Dictionary<string, object>(); foreach (var c in p.n) if (c.n > 0) n[c.id] = c.n;
            o["n"] = n;
            o["claimed"] = p.claimed.Select(x => (object)x).ToList();
            return o;
        }

        // "roster": { presets: [{name, rarity, stars, element, role, minLv, maxLv, dupes, keep, protect}], active,
        // sort, rankTarget, rankTeamOnly }. Missing or bad values fall back to the safe defaults; every preset loads
        // with Locked, Team and the danger rules (Epic+, last copy) on.
        static RosterPrefs RosterFrom(Dictionary<string, object> o)
        {
            var r = new RosterPrefs();
            if (o == null) return r;
            var def = ReleaseFilter.SafeCleanup();
            foreach (var p in Json.Arr(o, "presets") ?? new List<object>())
            {
                if (!(p is Dictionary<string, object>)) continue;
                r.presets.Add(new ReleaseFilter
                {
                    name = Json.Str(p, "name", "My filter"), rarityMask = Json.Int(p, "rarity", def.rarityMask), starMask = Json.Int(p, "stars", def.starMask),
                    elementMask = Json.Int(p, "element"), roleMask = Json.Int(p, "role"), minLevel = Json.Int(p, "minLv", 1), maxLevel = Json.Int(p, "maxLv", ReleaseFilter.MaxLevelAll),
                    dupesOnly = Json.Bool(p, "dupes"), keepBest = Json.Int(p, "keep", def.keepBest), protect = Json.Int(p, "protect", def.protect),
                });
            }
            r.activePreset = Json.Int(o, "active", -1);
            r.heroSort = Json.Str(o, "sort", "power");
            r.rankAllTarget = Json.Int(o, "rankTarget");
            r.rankAllTeamOnly = Json.Bool(o, "rankTeamOnly", true);
            r.Clamp();
            return r;
        }

        // Keys a newer build added to "roster" are kept (it starts from the source save's object).
        static Dictionary<string, object> RosterJson(RosterPrefs r, Dictionary<string, object> src)
        {
            r.Clamp();
            var o = src ?? new Dictionary<string, object>();
            foreach (var kv in new Dictionary<string, object>
            {
                ["presets"] = r.presets.Select(p => (object)new Dictionary<string, object>
                {
                    ["name"] = p.name, ["rarity"] = p.rarityMask, ["stars"] = p.starMask, ["element"] = p.elementMask, ["role"] = p.roleMask,
                    ["minLv"] = p.minLevel, ["maxLv"] = p.maxLevel, ["dupes"] = p.dupesOnly, ["keep"] = p.keepBest, ["protect"] = p.protect,
                }).ToList(),
                ["active"] = r.activePreset, ["sort"] = r.heroSort, ["rankTarget"] = r.rankAllTarget, ["rankTeamOnly"] = r.rankAllTeamOnly,
            }) o[kv.Key] = kv.Value;
            return o;
        }

        // ---------- SaveData -> JSON ----------
        // Starts from the JSON the save came from (so web-only fields survive) and overwrites
        // everything the Unity app owns.
        public static string ToJson(SaveData s)
        {
            Dictionary<string, object> root = null;
            if (!string.IsNullOrEmpty(s.sourceJson)) { try { root = Json.Parse(s.sourceJson) as Dictionary<string, object>; } catch (FormatException) { } }
            root ??= new Dictionary<string, object>();

            root["v"] = s.v; root["started"] = s.started; root["nextUid"] = s.nextUid;
            root["gold"] = s.gold; root["essence"] = s.essence;
            root["shards"] = new Dictionary<string, object> { ["common"] = s.shardCommon, ["mystic"] = s.shardMystic, ["radiant"] = s.shardRadiant };
            root["heroes"] = s.heroes.Select(h =>
            {
                var gear = new Dictionary<string, object>();
                foreach (Slot sl in Enum.GetValues(typeof(Slot))) if (h.GetGear(sl) != 0) gear[SlotKey(sl)] = h.GetGear(sl);
                var o = new Dictionary<string, object> { ["uid"] = h.uid, ["id"] = h.id, ["level"] = h.level, ["xp"] = h.xp, ["stars"] = h.stars, ["gear"] = gear, ["locked"] = h.locked };
                if (h.skillLv.Count > 0) o["skillLv"] = h.skillLv.Select(x => (object)x).ToList();
                return (object)o;
            }).Concat(s.keptHeroes.Select(Json.Parse)).ToList();
            root["gear"] = s.gear.Select(g =>
            {
                var o = new Dictionary<string, object>
                {
                    ["uid"] = g.uid, ["slot"] = SlotKey(g.Slot), ["rarity"] = g.rarity, ["set"] = SetKey(g.Set), ["level"] = g.level,
                    ["subs"] = g.subs.Select(x => (object)new Dictionary<string, object> { ["stat"] = StatKey((Stat)x.stat), ["val"] = x.val }).ToList(),
                };
                if (g.locked) o["locked"] = true;
                return (object)o;
            }).Concat(s.keptGear.Select(Json.Parse)).ToList();
            root["team"] = s.team.Select(u => (object)u).ToList();
            // A newer build's campaign can be longer: keep its progress past this build's last stage.
            int srcCleared = Json.Int(root, "cleared"), srcHard = Json.Int(root, "hardCleared");
            root["cleared"] = s.cleared >= TotalStages && srcCleared > s.cleared ? srcCleared : s.cleared;
            // Fields added in web 0.20/0.21: written once they're used (or were in the source save).
            if (s.hardCleared > 0 || root.ContainsKey("hardCleared")) root["hardCleared"] = s.hardCleared >= TotalStages && srcHard > s.hardCleared ? srcHard : s.hardCleared;
            if (s.tomes > 0 || root.ContainsKey("tomes")) root["tomes"] = s.tomes;
            if (s.ach.Count > 0 || root.ContainsKey("ach")) { var a = new Dictionary<string, object>(); foreach (var id in s.ach) a[id] = 1; root["ach"] = a; }
            if (s.teams.Count > 0 || root.ContainsKey("teams")) root["teams"] = s.teams.Select(t => (object)t.uids.Select(u => (object)u).ToList()).ToList();
            root["pity"] = new Dictionary<string, object> { ["mystic"] = s.pityMystic, ["radiant"] = s.pityRadiant };
            var loginJ = new Dictionary<string, object> { ["last"] = s.loginLast, ["day"] = s.loginDay };
            if (s.loginRecent != null && s.loginRecent.Count > 0) loginJ["recent"] = s.loginRecent.Select(x => (object)x).ToList();
            if (s.loginGuard != null && !s.loginGuard.IsEmpty)
                loginJ["guard"] = new Dictionary<string, object>
                {
                    ["boot"] = s.loginGuard.boot ?? "", ["aUp"] = s.loginGuard.anchorUp, ["aWall"] = s.loginGuard.anchorWall,
                    ["cBoot"] = s.loginGuard.claimBoot ?? "", ["nextUp"] = s.loginGuard.nextUp,
                };
            root["login"] = loginJ;

            var d = s.daily;
            if (d == null || string.IsNullOrEmpty(d.date)) root["daily"] = null;
            else
            {
                var progress = new Dictionary<string, object>();
                if (d.win > 0) progress["win"] = d.win;
                if (d.summon > 0) progress["summon"] = d.summon;
                if (d.upgrade > 0) progress["upgrade"] = d.upgrade;
                if (d.titan > 0) progress["titan"] = d.titan;
                var claimed = new Dictionary<string, object>();
                bool[] flags = { d.cWin, d.cSummon, d.cUpgrade, d.cTitan, d.cAll };
                for (int i = 0; i < QuestKeys.Length; i++) if (flags[i]) claimed[QuestKeys[i]] = true;
                root["daily"] = new Dictionary<string, object>
                {
                    ["date"] = d.date, ["progress"] = progress, ["claimed"] = claimed, ["titanTries"] = d.titanTries, ["titanBest"] = d.titanBest,
                    ["dRuns"] = new Dictionary<string, object> { ["vault"] = d.runsVault, ["trial"] = d.runsTrial, ["forge"] = d.runsForge },
                    ["arenaTries"] = d.arenaTries,
                };
            }

            var st = Json.Obj(root, "settings") ?? new Dictionary<string, object>();
            st["speed"] = s.settings.speed; st["auto"] = s.settings.auto; st["autoReplay"] = s.settings.autoReplay;
            st["cam"] = s.settings.cam; st["camDefault2"] = 1; st["fpsCap"] = s.settings.fpsCap; st["quality"] = s.settings.quality;
            st["sfxVol"] = s.settings.sfxVol; st["musicVol"] = s.settings.musicVol;
            // Auto Climb (Unity only): written only when on, or kept (as off) when the source save had it, so
            // saves without it stay unchanged.
            if (s.settings.autoClimb || st.ContainsKey("autoClimb")) st["autoClimb"] = s.settings.autoClimb;
            root["settings"] = st;
            var stats = Json.Obj(root, "stats") ?? new Dictionary<string, object>();
            stats["wins"] = s.wins; stats["summons"] = s.summons; stats["titanBest"] = s.titanBestAllTime;
            root["stats"] = stats;
            // Roster tools (Unity only; the web game keeps the key and ignores it): written only once it differs
            // from the defaults, or when the source save had it.
            if (s.roster != null && (!s.roster.IsDefault || root.ContainsKey("roster"))) root["roster"] = RosterJson(s.roster, Json.Obj(root, "roster"));
            if (!string.IsNullOrEmpty(s.playerName)) root["playerName"] = s.playerName;
            // Hell's Puzzle: written only once owned (saves without it stay byte-for-byte as they were); other relic
            // keys a newer build added are kept.
            if (s.puzzleOwned)
            {
                var rel = Json.Obj(root, "relics") ?? new Dictionary<string, object>();
                var pz = new Dictionary<string, object>();
                if (s.puzzleHolder != 0) pz["holder"] = s.puzzleHolder;
                if (s.puzzleThanked) pz["thanked"] = true;
                rel[Relics.PuzzleId] = pz;
                root["relics"] = rel;
            }
            // Back-pays: written once set; other keys inside are kept.
            if (s.bossTomesBackpaid)
            {
                var bp = Json.Obj(root, "backpay") ?? new Dictionary<string, object>();
                bp["bossTomes"] = true;
                root["backpay"] = bp;
            }
            // The Ember Orchard: written only once started (saves without it stay as they were); other keys inside are kept.
            if (s.orchard != null && !s.orchard.IsDefault)
            {
                var orc = Json.Obj(root, "orchard") ?? new Dictionary<string, object>();
                orc["cleared"] = s.orchard.cleared; orc["seeds"] = s.orchard.seeds;
                if (s.orchard.built) orc["built"] = true; else orc.Remove("built");
                root["orchard"] = orc;
            }
            // Best times: written only once one is recorded, which also makes it a version 2 save.
            if (s.best != null && s.best.Count > 0) { root["best"] = Game.BestTo(s.best); root["v"] = Math.Max(s.v, BestTimes.SaveVersion); }
            if (!string.IsNullOrEmpty(s.gameVersion)) root["gameVersion"] = s.gameVersion;
            // Weekly and monthly quests: written once used, or when the source save had the key (saves without it stay
            // as they were); sub-keys a newer build added (calendar, renown, market, hunts) are kept.
            if (s.retention != null && (!s.retention.IsDefault || root.ContainsKey("retention")))
            {
                var ret = Json.Obj(root, "retention") ?? new Dictionary<string, object>();
                ret["weekly"] = PeriodJson(s.retention.weekly ?? new PeriodSave(), "week", Json.Obj(ret, "weekly"));
                ret["monthly"] = PeriodJson(s.retention.monthly ?? new PeriodSave(), "month", Json.Obj(ret, "monthly"));
                // Calendar and Renown (stage R2), written once migrated; unknown fields inside them are kept.
                if (s.retention.calendar != null)
                {
                    var c = Json.Obj(ret, "calendar") ?? new Dictionary<string, object>();
                    c["milestones"] = s.retention.calendar.milestones.Select(x => (object)x).ToList();
                    ret["calendar"] = c;
                }
                if (s.retention.renown != null)
                {
                    var rn = Json.Obj(ret, "renown") ?? new Dictionary<string, object>();
                    rn["xp"] = s.retention.renown.xp;
                    rn["claimed"] = s.retention.renown.claimed.Select(x => (object)x).ToList();
                    rn["winsDay"] = s.retention.renown.winsDay ?? "";
                    rn["winsToday"] = s.retention.renown.winsToday;
                    ret["renown"] = rn;
                }
                // Hunts (stage R4): written once there is one; fields a newer build added to a Hunt entry are kept.
                if (s.retention.hunts != null && (s.retention.hunts.Count > 0 || ret.ContainsKey("hunts")))
                {
                    var old = (Json.Arr(ret, "hunts") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
                    ret["hunts"] = s.retention.hunts.Select(h =>
                    {
                        var o = old.FirstOrDefault(x => Json.Str(x, "id") == h.id) ?? new Dictionary<string, object>();
                        o["id"] = h.id; o["started"] = h.started ?? ""; o["logins"] = h.logins.Select(x => (object)x).ToList();
                        o["hero"] = h.hero; o["understudy"] = h.understudy; o["heroDay"] = h.heroDay; o["points"] = h.points; o["pointsDay"] = h.pointsDay ?? "";
                        var td = new Dictionary<string, object>(); foreach (var c in h.today) if (c.n > 0) td[c.id] = c.n; o["today"] = td;
                        o["track"] = h.track.Select(x => (object)x).ToList(); o["sigils"] = h.sigils; o["tomes"] = h.tomes; o["closed"] = h.closed;
                        return (object)o;
                    }).ToList();
                }
                if (s.retention.events != null && (s.retention.events.Count > 0 || ret.ContainsKey("events")))
                {
                    var old = (Json.Arr(ret, "events") ?? new List<object>()).OfType<Dictionary<string, object>>().ToList();
                    ret["events"] = s.retention.events.Select(e =>
                    {
                        var o = old.FirstOrDefault(x => Json.Str(x, "id") == e.id) ?? new Dictionary<string, object>();
                        o["id"] = e.id; o["claims"] = e.claims.Select(x => (object)x).ToList();
                        return (object)o;
                    }).ToList();
                }
                if (s.retention.market != null)
                {
                    var m = s.retention.market; var mo = Json.Obj(ret, "market") ?? new Dictionary<string, object>();
                    mo["board"] = m.board ?? ""; mo["rolls"] = m.rolls; mo["bought"] = m.bought.Select(x => (object)x).ToList();
                    mo["freeDay"] = m.freeDay ?? ""; mo["freeUsed"] = m.freeUsed; mo["paidDay"] = m.paidDay ?? ""; mo["paid"] = m.paid;
                    ret["market"] = mo;
                }
                if (s.retention.huntClock != null)
                {
                    var hc = Json.Obj(ret, "huntClock") ?? new Dictionary<string, object>();
                    hc["launch"] = s.retention.huntClock.launch ?? ""; hc["seen"] = s.retention.huntClock.seen ?? "";
                    ret["huntClock"] = hc;
                }
                root["retention"] = ret;
            }

            if (s.modes != null && s.modes.initialized)
            {
                var m = Json.Obj(root, "modes") ?? new Dictionary<string, object>();
                m["dungeon"] = new Dictionary<string, object> { ["vault"] = s.modes.floorsVault, ["trial"] = s.modes.floorsTrial, ["forge"] = s.modes.floorsForge };
                m["forgeSet"] = SetKey((GearSet)s.modes.forgeSet);
                var a = s.modes.arena;
                m["arena"] = new Dictionary<string, object>
                {
                    ["points"] = a.points, ["best"] = a.best, ["wins"] = a.wins, ["losses"] = a.losses, ["week"] = a.week, ["seed"] = a.seed,
                    ["pending"] = string.IsNullOrEmpty(a.pendingTier) ? null : new Dictionary<string, object> { ["tier"] = a.pendingTier },
                };
                var tips = Json.Obj(m, "tips") ?? new Dictionary<string, object>();
                foreach (var t in s.modes.tips) tips[t] = 1;
                m["tips"] = tips;
                m["codes"] = s.modes.codes.Select(c => (object)c).ToList();
                root["modes"] = m;
            }
            return Json.Write(root);
        }
    }
}
