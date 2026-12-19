// The battle layout (owner-approved mockup round 6, built for real 2026-12-03; Core/BattleLine.cs): the mockup's SBMOCK
// checks as rules. Each fight is laid out with the game's own maths (slots, camera fit, slim bars, numbers) and projected
// at the owner's S26+ (2000x923, phone UI scale) and the other display shapes; bodies are boxes from the feet to the head
// at the unit's nominal width. Fails when a bar sits on a body or on another bar, a unit touches the screen's sides or
// top, a number is far from its unit or on a bar, or a hero is shorter than LayoutReport.MinHeroRule of the screen.
// The battle layout tour (ShotsMode -sbShotsLayout) measures the same rules on the real models in a real build (SBLAYOUT)
// and tools/unity-smoke-check.sh fails the build on a BROKEN line.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class BattleLineTests
{
    public static void Run(Action<bool, string> check)
    {
        Formation(check);
        Fights(check);
        Framing(check);
        BossTablet(check);
        OpeningPhone(check);
        MidAction(check);
        BossLunge(check);
        Pinned(check);
        Titan(check);
        Numbers(check);
        NumbersDense(check);
        Sources(check);
    }

    static void Formation(Action<bool, string> check)
    {
        var four = Enumerable.Range(0, 4).Select(i => new LineUnit(i % 2 == 1, false, 1)).ToList();
        var a = BattleLine.Slots(four, true); var e = BattleLine.Slots(four, false);
        double gap = (a[1].pos - a[0].pos).Length;
        double lane = (e[0].pos - a[0].pos).Dot(BattleLine.Axis);   // unit 0 is melee on both sides: 6 m - 2 x 0.4
        double off = Math.Atan2(BattleLine.Perp.Z, BattleLine.Perp.X) * 180 / Math.PI;
        check(Math.Abs(gap - Math.Sqrt(1.75 * 1.75 + 0.4 * 0.4)) < 1e-6 && Math.Abs(lane - (6.0 - 0.8)) < 1e-6 && Math.Abs(off + 42) < 1e-6,
              $"battle line: one row per team, 1.75 m apart, melee 0.4 m toward a 6 m lane, rows 48 degrees off the view line (gap {gap:0.00} m, melee lane {lane:0.00} m)");
        var boss = BattleLine.Slots(new[] { new LineUnit(false, false, 1), new LineUnit(false, true, 1.35), new LineUnit(true, false, 1) }, false);
        check(Math.Abs(boss[1].yaw - (BattleLine.FaceYaw(false) - BattleLine.BossTurn)) < 1e-6 && Math.Abs(boss[0].yaw - BattleLine.FaceYaw(false)) < 1e-6,
              "battle line: a boss steps 0.8 m further forward and turns 35 degrees toward the camera; the rest face across the lane");
        check(BattleLine.CamPitch == 31 && BattleLine.CamFov == 30 && BattleLine.FitX == 0.94, "battle camera: 31 degrees down, a 30-degree lens, fitted to 94% of the width");
    }

    // ---------- a fight, projected ----------
    sealed class Fig { public bool Ally, Boss, Moving; public V3 Feet; public double H, HalfW; public PlateBox Ground; }
    sealed class Laid
    {
        public List<Fig> Figs = new List<Fig>(); public List<PlateBox> Bodies = new List<PlateBox>(), Bars = new List<PlateBox>();
        public List<(double x, double y)> Heads = new List<(double, double)>(); public CamView View; public DisplayShape Shape; public LayoutReport R; public bool NoMoving;
    }
    const float HudBottom = 6 + 48 + 4;
    // A unit's height to its head top in the real build (HeadTop + 0.1 m: candidate 2 measured the portrait break with
    // ~2.0 m figures; the old 1.85 m boxes passed offline while the real build put a bar on a body).
    const double FigH = 2.0;   // the slim HUD's top row (BattleController.DrawSlimHud): safe top + 6, 48-unit buttons, 4 below

    static (double x, double y) Units(CamView v, DisplayShape s, V3 p)
    {
        var q = BattleLine.Ndc(v, s.PxW / (double)s.PxH, p).Value;
        return ((q.x + 1) / 2 * s.PxW / s.Scale, (1 - q.y) / 2 * s.PxH / s.Scale);
    }

    static Laid Lay(DisplayShape s, IList<LineUnit> allies, IList<LineUnit> foes)
    {
        var L = new Laid { Shape = s };
        double aspect = s.PxW / (double)s.PxH;
        L.View = BattleLine.View(allies, new List<IList<LineUnit>> { foes }, aspect);
        foreach (var (side, list) in new[] { (true, allies), (false, foes) })
        {
            var slots = BattleLine.Slots(list, side, BattleLine.Centre, aspect < 1);
            for (int i = 0; i < list.Count; i++)
                L.Figs.Add(new Fig { Ally = side, Boss = list[i].Boss, Feet = slots[i].pos, H = FigH * (list[i].Boss ? BattleLayout.BossWidth : 1),
                                     HalfW = 0.42 * list[i].Width });
        }
        Measure(L, null);
        return L;
    }

    // Bodies, first-choice bars, then UnitBar.Resolve and the rules (the client's BattleController.Bars does the same with
    // the real models' heights and renderer tops).
    static void Measure(Laid L, Func<int, int, bool> blocks)
    {
        var s = L.Shape; var v = L.View;
        var right = new V3(0, 1, 0).Cross((v.Target - v.Eye).Normalized).Normalized;
        foreach (var f in L.Figs)
        {
            var pts = new[] { f.Feet - right * f.HalfW, f.Feet + right * f.HalfW, f.Feet - right * f.HalfW + new V3(0, f.H, 0), f.Feet + right * f.HalfW + new V3(0, f.H, 0) }.Select(p => Units(v, s, p)).ToList();
            float x0 = (float)pts.Min(p => p.x), x1 = (float)pts.Max(p => p.x), y0 = (float)pts.Min(p => p.y), y1 = (float)pts.Max(p => p.y);
            L.Bodies.Add(new PlateBox(x0, y0, x1 - x0, y1 - y0));
            // The footprint the client's edge check counts too (S3-1): the turn ring / hem FootDepth toward and away from the camera.
            var fwd = (v.Target - v.Eye); fwd = new V3(fwd.X, 0, fwd.Z).Normalized;
            var gp = new[] { f.Feet - fwd * BattleLine.FootDepth, f.Feet + fwd * BattleLine.FootDepth }.Select(p => Units(v, s, p)).ToList();
            float gy0 = (float)gp.Min(p => p.y), gy1 = (float)gp.Max(p => p.y);
            f.Ground = new PlateBox(x0, gy0, x1 - x0, gy1 - gy0);
            var head = Units(v, s, f.Feet + new V3(0, f.H + 0.04, 0));
            L.Heads.Add(head);
            L.Bars.Add(UnitBar.Above((float)head.x, (float)head.y, f.Boss, false, f.Boss && !f.Ally && s.Landscape, s.Scale, !s.Landscape));   // portrait: compact bars and no crown plate, as the client   // portrait: compact bars, as the client
        }
        blocks ??= (i, j) => true;
        UnitBar.Resolve(L.Bars, L.Bodies, blocks, L.Figs.Select(f => f.Boss).ToList(), HudBottom, 4, s.UnitsW - 4, L.NoMoving ? null : L.Figs.Select(f => f.Moving).ToList());
        var r = new LayoutReport { Units = L.Figs.Count, MinHero = 1, MinAlly = 1, MinFoe = 1, MinHeroLimit = LayoutReport.MinHeroNominal };
        r.BarOnBody = LayoutRules.BarsOnBodies(L.Bars, L.Bodies, blocks);
        r.BarOnBar = LayoutRules.BarsOnBars(L.Bars);
        r.BarFromOwner = LayoutRules.BarFromOwner(L.Bars, L.Heads.Select(h => (float)h.x).ToList(), s.UnitsW).frac;
        // Logged, not a rule offline: nominal boxes pack the 5-foe rows so foe bars slide 10-14% on main's own camera too
        // (real frames read <= ~6%); the real build counts it (SBLAYOUT), offline checks the boss fights' ally bars (C3).
        r.CountBarFromOwner = false;
        for (int i = 0; i < L.Figs.Count; i++)
        {
            var f = L.Figs[i];
            if (LayoutRules.AtEdge(L.Bodies[i], 0, s.UnitsW, s.UnitsH) || (s.Landscape && LayoutRules.AtEdge(f.Ground, 0, s.UnitsW, s.UnitsH))) r.AtEdge++;   // all four sides, the bottom included (B9), the turn ring and hem too (S3-1)
            double frac = L.Bodies[i].H / s.UnitsH / (f.Boss ? BattleLayout.BossWidth : 1);
            r.MinHero = Math.Min(r.MinHero, frac);
            if (f.Ally) r.MinAlly = Math.Min(r.MinAlly, frac); else r.MinFoe = Math.Min(r.MinFoe, frac);
        }
        L.R = r;
    }

    static readonly (string name, LineUnit[] allies, LineUnit[] foes)[] Cases =
    {
        ("4v3", Team(4), Team(3)),
        ("4v4", Team(4), Team(4)),
        ("4v5", Team(4), Team(5)),
        ("5v5", Team(5), Team(5)),
        ("4v3 boss", Team(4), new[] { new LineUnit(false, false, 1), new LineUnit(false, true, BattleLayout.BossWidth), new LineUnit(true, false, 1) }),
        ("4v5 boss", Team(4), new[] { new LineUnit(true, false, 1), new LineUnit(false, false, 1), new LineUnit(false, true, BattleLayout.BossWidth), new LineUnit(false, false, 1), new LineUnit(true, false, 1) }),
        ("4v3 wide boss", Team(4), new[] { new LineUnit(true, false, 1), new LineUnit(false, true, BattleLayout.BossWidth * 1.3), new LineUnit(false, false, 1.3) }),   // candidate 2: Hask with his tower shield between two Hollows
        ("4v3 creatures", Team(4), new[] { new LineUnit(false, false, 1.5), new LineUnit(false, false, 1.5), new LineUnit(false, false, 1.5) }),
        ("1v1", Team(1), Team(1)),
    };
    static LineUnit[] Team(int n) => Enumerable.Range(0, n).Select(i => new LineUnit(i % 2 == 1, false, 1)).ToArray();

    static void Fights(Action<bool, string> check)
    {
        var s26 = DisplayShapes.Find("phone-s26-land").Value;
        foreach (var c in Cases)
        {
            var L = Lay(s26, c.allies, c.foes);
            if (!L.R.Ok) Dump(L); check(L.R.Ok, $"battle layout at 2000x923, {c.name}: no bar on a body or a bar, nobody at the edges, heroes >= {LayoutReport.MinHeroNominal * 100:0}% tall (nominal boxes) ({L.R.Line})");
        }
        // Every display shape: the same rules (portrait keeps working: smaller figures, the same rules but the height, which is a rule on phones in landscape).
        int bad = 0; string first = null; double minLand = 1, minPort = 1;
        foreach (var s in DisplayShapes.Matrix)
            foreach (var c in Cases)
            {
                var L = Lay(s, c.allies, c.foes);
                if (s.Landscape) minLand = Math.Min(minLand, L.R.MinHero); else minPort = Math.Min(minPort, L.R.MinHero); if (Environment.GetEnvironmentVariable("SB_LINE_DEBUG") == "1") Console.WriteLine($"  {s.Name} {c.name}: {L.R.Line}");
                bool ok = L.R.BarOnBody == 0 && L.R.BarOnBar == 0 && L.R.AtEdge == 0 && L.R.MinHero >= LayoutReport.MinHeroFor(aspectOf(s)) * 0.85;   // nominal boxes read ~15-20% under the real models
                if (!ok) { bad++; first ??= $"{s.Name} {c.name}: {L.R.Line}"; if (bad == 1 && Environment.GetEnvironmentVariable("SB_LINE_DEBUG") == "1") Dump(L); }
            }
        check(bad == 0, $"battle layout at all {DisplayShapes.Matrix.Length} display shapes: no bar on a body or a bar, nobody at any edge (the bottom too), heroes at least the shape's rule (smallest hero: landscape {minLand * 100:0}%, portrait {minPort * 100:0}%){(first != null ? "; first: " + first : "")}");
        // The boss bar keeps a few units clear of its neighbours' bars.
        var bossFight = Lay(s26, Cases[5].allies, Cases[5].foes);
        int bi = bossFight.Figs.FindIndex(f => f.Boss);
        double clear = double.MaxValue;
        for (int i = 0; i < bossFight.Bars.Count; i++)
            if (i != bi) clear = Math.Min(clear, Gap(bossFight.Bars[bi], bossFight.Bars[i]));
        check(clear >= UnitBar.BossGap - 0.01, $"boss bar: at least {UnitBar.BossGap} units clear of every other bar (closest {clear:0.0})");
        // Candidate 3: Hask's bar (first choice already above the HUD floor) stayed 2 px into Corvan's head; it must move
        // sideways at its own height, keeping UnitBar.BodyGap, and the rule counts near-touching.
        var hb = new List<PlateBox> { new PlateBox(552, 55, 140, 47), new PlateBox(500, 70, 104, 27) };
        var hbodies = new List<PlateBox> { new PlateBox(600, 110, 90, 160), new PlateBox(539, 100, 46, 99) };
        var hres = UnitBar.Resolve(hb, hbodies, (i, j) => true, new[] { true, false }, 58, 4, 1036);
        check(hres.onBody == 0 && LayoutRules.BarsOnBodies(hb, hbodies, (i, j) => true) == 0 && !hb[0].Overlaps(UnitBar.Grow(hbodies[1], UnitBar.BodyGap)),
              $"bars: a boss bar already above the HUD floor still moves off the head below it, {UnitBar.BodyGap} units clear (now at {hb[0].X:0},{hb[0].Y:0})");
        check(LayoutRules.BarsOnBodies(new[] { new PlateBox(0, 0, 50, 99) }, new[] { new PlateBox(0, 0, 1, 1), new PlateBox(10, 100, 40, 40) }, (i, j) => true) == 1,
              "bars: a bar ending 1 unit above a head counts as on it (the 2-unit body gap)");        // Bars sit just above the heads: within the search's reach, never under the head line.
        var L0 = Lay(s26, Team(4), Team(4)); bool above = true; double maxLift = 0;
        for (int i = 0; i < L0.Bars.Count; i++) { double lift = L0.Heads[i].y - (L0.Bars[i].Y + L0.Bars[i].H); above &= lift > 0; maxLift = Math.Max(maxLift, lift); }
        check(above && maxLift < 120, $"slim bars sit above their own heads, never on them (largest lift {maxLift:0} units)");
    }
    // ---------- boss framing (battle-scenes review 2026-12-18, C3) ----------
    static void Framing(Action<bool, string> check)
    {
        var land = DisplayShapes.Matrix.Where(x => x.Landscape).ToList();
        string Pct(double v) => $"{v * 100:0.0}%";

        // C3: the boss fight's smallest hero sat on the 18% rule in real builds (17.9% in run 50226342264, 18.3% in build
        // 1894). The owner's rule is the REAL build's SBLAYOUT smallest >= 18% on the boss shots (the smoke / layout check,
        // unchanged). Nominal boxes cannot prove it: they read about 2 points under the real models (proof run 50338760254:
        // 17.9% nominal for the 28 / 24 camera at its worst pull, 19.8% real). So this is a no-regression check: backed off
        // the worst pull the real build logged (0.84 m, runs 50338760254 and before: 0.60-0.84), every boss shot's nominal
        // smallest hero is at least main's nominal for the same shot (main: the ordinary 31 / 30 camera), and the predicted
        // real value (nominal + RealOffset) is logged. The boss pitch (32) also keeps at least main's head room between the
        // front allies' heads and the foes' feet, so their bars stay over them (barFromOwner).
        const double WorstPull = 0.84, RealOffset = 0.019;
        double bossMin = 1, mainMin = 1, worstGain = double.MaxValue, roomLoss = double.MaxValue, allyFar = 0; string bossWorst = null, gainWorst = null, roomWorst = null;
        double Room(Laid P)   // the least head room: an ally's head top to the feet of a foe over its bar's span (units)
        {
            double g = double.MaxValue;
            for (int i = 0; i < P.Figs.Count; i++) if (P.Figs[i].Ally)
                for (int j = 0; j < P.Figs.Count; j++) if (!P.Figs[j].Ally)
                {
                    var fb = P.Bodies[j]; double hx = P.Heads[i].x;
                    if (fb.X < hx + UnitBar.BarW / 2 && fb.X + fb.W > hx - UnitBar.BarW / 2) g = Math.Min(g, P.Bodies[i].Y - (fb.Y + fb.H));
                }
            return g;
        }
        foreach (var s in land.Where(x => x.Mobile && x.PxW / (double)x.PxH >= 1.7))
            foreach (var c in Cases.Where(c => c.foes.Any(f => f.Boss)))
            {
                var L = Lay(s, c.allies, c.foes);
                var P = new Laid { Shape = s, View = BattleLine.Pulled(L.View, WorstPull), Figs = L.Figs };
                Measure(P, null);
                var M = new Laid { Shape = s, View = BattleLine.Pulled(BattleLine.View(c.allies, new List<IList<LineUnit>> { c.foes }, s.PxW / (double)s.PxH, false), WorstPull), Figs = L.Figs };
                Measure(M, null);
                if (P.R.MinHero < bossMin) { bossMin = P.R.MinHero; bossWorst = $"{s.Name} {c.name}"; }
                mainMin = Math.Min(mainMin, M.R.MinHero);
                if (P.R.MinHero - M.R.MinHero < worstGain) { worstGain = P.R.MinHero - M.R.MinHero; gainWorst = $"{s.Name} {c.name}: {Pct(P.R.MinHero)} vs main {Pct(M.R.MinHero)}"; }
                if (Room(P) - Room(M) < roomLoss) { roomLoss = Room(P) - Room(M); roomWorst = $"{s.Name} {c.name}: {Room(P):0} vs main {Room(M):0} units"; }
                var ally = Enumerable.Range(0, P.Figs.Count).Where(i => P.Figs[i].Ally).ToList();
                allyFar = Math.Max(allyFar, LayoutRules.BarFromOwner(P.Bars, P.Heads.Select(h => (float)h.x).ToList(), s.UnitsW, i => P.Figs[i].Ally).frac);
            }
        check(worstGain >= 0, $"C3 boss fights (nominal, no-regression): backed off {WorstPull} m, every boss shot's smallest hero >= main's nominal for the same shot (smallest {Pct(bossMin)} vs main {Pct(mainMin)}, {bossWorst}; least gain {gainWorst}); predicted real smallest {Pct(bossMin + RealOffset)}, the real gate is SBLAYOUT >= 18%");
        check(roomLoss >= 0 && allyFar <= LayoutReport.BarFromOwnerMax, $"C3 boss fights: at least main's head room under the foes' feet (least change {roomWorst}) and every ally bar over its own head (largest offset {Pct(allyFar)}, limit {Pct(LayoutReport.BarFromOwnerMax)})");
        check(LayoutRules.BarFromOwner(new[] { new PlateBox(400, 0, 104, 27) }, new[] { 100f }, 1000).frac > LayoutReport.BarFromOwnerMax
              && !new LayoutReport { CountBarFromOwner = true, BarFromOwner = 0.2, MinHero = 1 }.Rules && new LayoutReport { CountBarFromOwner = false, BarFromOwner = 0.2, MinHero = 1 }.Rules
              && Src("unity/Assets/Sigilbound/Client/BattleController.Bars.cs") is var bsrc && (bsrc.Length == 0 || bsrc.Contains("r.CountBarFromOwner = Ui.Landscape && !IsTitan;")),
              "barFromOwner: a bar far from its owner's head counts, fails the layout line where counted (landscape, not the Titan) and the real build logs it");
        var plain = BattleLine.CameraFor(2000 / 923.0); var bossCam = BattleLine.CameraFor(2000 / 923.0, true);
        check(plain.pitch == 31 && plain.fov == 30 && bossCam.pitch == BattleLine.BossPitch && bossCam.fov == BattleLine.BossFov && LayoutReport.MinHeroRule == 0.18,
              "C3: ordinary fights keep the approved 31-degree / 30-degree camera, boss fights use the boss framing, and the 18% rule is unchanged");
        var waves = new List<IList<LineUnit>> { Team(3), Cases[4].foes };
        var wv = BattleLine.View(Team(4), waves, 2000 / 923.0);
        check(Math.Abs(wv.Fov - BattleLine.BossFov) < 1e-9, "C3: a fight with a boss in a later wave keeps the boss framing from the first wave (no camera jump)");

    }

    // ---------- the opening frame of 10-6 on the owner's phone (main build 2029) ----------
    // matrix-battle-10-6-start at 2000x923 read barFromOwner 11.5% (Vex) on its opening frame, 2.9-3.8% on later frames and
    // other runs: on frame 1 the placer met units that had not settled. Here the opening wave (three foes; 10-6 has a boss,
    // so the boss camera from the first wave) is laid out over many frames: units up to 0.5 m from their spots, heads
    // +-8%, bodies 0.8-1.5x wide (poses mid-blend), the camera at 0-0.84 m of pull-back; every bar, Vex's (the second ally,
    // ranged) included, must stay within OpeningMax of its head.
    // ---------- 10-6 mid-action (proof 50407980811: barFromOwner 8.9% for Vex at 2340x1080, round 2) ----------
    // A foe lunging past (Grave Hook) filled the spot over Vex's head, so her bar slid aside. Over many frames of 10-6's
    // boss-camera fight at 2340x1080 and 2000x923: one unit lunges 1.5-3.5 m toward the other side (wider, crouched), its
    // target is knocked back 0.3-0.8 m, everyone else idles (+-0.15 m, heads +-8%, bodies 0.8-1.5x), the camera at 0-0.84 m of
    // pull-back. The rules as the client counts them (standing units only): every standing bar within MidActionMax of its
    // head, none on a standing body or bar. The same frames without `moving` (the old placer) are logged for comparison.
    const double MidActionMax = 0.06;
    static void MidAction(Action<bool, string> check)
    {
        var bossWave = new[] { new LineUnit(false, false, 1), new LineUnit(false, true, BattleLayout.BossWidth), new LineUnit(false, false, 1) };
        var rnd = new Random(50407980);
        double worst = 0, worstOld = 0; string worstAt = null; int frames = 0, faults = 0; string fault = null;
        foreach (var shape in new[] { "phone-19.5x9-land", "phone-s26-land" })
        {
            var s = DisplayShapes.Find(shape).Value; double aspect = s.PxW / (double)s.PxH;
            foreach (int n in new[] { 4, 5 })
            {
                var allies = Team(n); var foes = Team(3);
                var view = BattleLine.View(allies, new List<IList<LineUnit>> { foes, bossWave }, aspect);
                var baseFigs = new List<Fig>();
                foreach (var (side, list) in new[] { (true, (IList<LineUnit>)allies), (false, foes) })
                {
                    var slots = BattleLine.Slots(list, side, BattleLine.Centre, false);
                    for (int i = 0; i < list.Count; i++) baseFigs.Add(new Fig { Ally = side, Feet = slots[i].pos, H = FigH, HalfW = 0.42 * list[i].Width });
                }
                double allyX = baseFigs.Where(f => f.Ally).Average(f => f.Feet.X), foeX = baseFigs.Where(f => !f.Ally).Average(f => f.Feet.X);
                for (int fr = 0; fr < 300; fr++)
                {
                    int lunger = rnd.Next(baseFigs.Count);
                    var others = Enumerable.Range(0, baseFigs.Count).Where(i => baseFigs[i].Ally != baseFigs[lunger].Ally).ToList();
                    int target = others[rnd.Next(others.Count)];
                    double pull = rnd.NextDouble() * 0.84;
                    var figs = new List<Fig>();
                    for (int i = 0; i < baseFigs.Count; i++)
                    {
                        var g = baseFigs[i];
                        var f = new Fig { Ally = g.Ally, Boss = g.Boss, Feet = g.Feet + new V3((rnd.NextDouble() * 2 - 1) * 0.15, 0, (rnd.NextDouble() * 2 - 1) * 0.15),
                                          H = g.H * (0.92 + 0.16 * rnd.NextDouble()), HalfW = g.HalfW * (0.8 + 0.7 * rnd.NextDouble()) };
                        if (i == lunger)
                        {
                            double dir = Math.Sign((g.Ally ? foeX : allyX) - g.Feet.X), dz = baseFigs[target].Feet.Z - g.Feet.Z;
                            double reach = 1.5 + 2.0 * rnd.NextDouble();
                            f.Feet = g.Feet + new V3(dir * reach, 0, dz * (0.3 + 0.5 * rnd.NextDouble()));
                            f.HalfW = g.HalfW * (1.2 + 0.4 * rnd.NextDouble()); f.H = g.H * (0.85 + 0.1 * rnd.NextDouble()); f.Moving = true;
                        }
                        else if (i == target && rnd.NextDouble() < 0.6)
                        {
                            double dir = Math.Sign(g.Feet.X - (g.Ally ? foeX : allyX));
                            f.Feet = g.Feet + new V3(dir * (0.3 + 0.5 * rnd.NextDouble()), 0, 0); f.Moving = true;
                        }
                        figs.Add(f);
                    }
                    var cv = BattleLine.Pulled(view, pull);
                    var P = new Laid { Shape = s, View = cv, Figs = figs };
                    Func<int, int, bool> rule = (i, j) => !figs[i].Moving && !figs[j].Moving;
                    Measure(P, null);
                    frames++;
                    var still = Enumerable.Range(0, figs.Count).Where(i => !figs[i].Moving).Select(i => P.Bars[i]).ToList();
                    int onBody = LayoutRules.BarsOnBodies(P.Bars, P.Bodies, rule), onBar = LayoutRules.BarsOnBars(still);
                    if (onBody > 0 || onBar > 0) { faults++; fault ??= $"{shape} {n} allies frame {fr}: onBody {onBody} onBar {onBar}"; }
                    var heads = P.Heads.Select(h => (float)h.x).ToList();
                    var (far, fi) = LayoutRules.BarFromOwner(P.Bars, heads, s.UnitsW, i => !figs[i].Moving);
                    if (far > worst) { worst = far; worstAt = $"{shape}, {n} allies, {(figs[fi].Ally ? (fi == 1 ? "ally 1 (Vex)" : $"ally {fi}") : "foe")}, {(figs[lunger].Ally ? "an ally" : "a foe")} lunging, frame {fr}"; }
                    var O = new Laid { Shape = s, View = cv, Figs = figs, NoMoving = true };
                    Measure(O, null);
                    worstOld = Math.Max(worstOld, LayoutRules.BarFromOwner(O.Bars, O.Heads.Select(h => (float)h.x).ToList(), s.UnitsW, i => !figs[i].Moving).frac);
                }
            }
        }
        check(faults == 0 && worst <= MidActionMax,
              $"10-6 mid-action at 2340x1080 and 2000x923 (lunges 1.5-3.5 m, knockbacks, idle jitter, pull-back): over {frames} frames every standing unit's bar, Vex's included, stays within {MidActionMax * 100:0}% of its head (gate {LayoutReport.BarFromOwnerMax * 100:0}%), none on a standing body or bar (worst {worst * 100:0.0}%: {worstAt}; the old placer, moving units still obstacles: {worstOld * 100:0.0}%){(fault != null ? "; first fault: " + fault : "")}");
    }

    // ---------- a lunge at the boss (proof 50448214375: barFromOwner 8.4% for Hask in boss-heal-staged, main read 0.4-4.4%) ----------
    // The boss wave of the layout tour (a Hollow, Warlord Hask with his tower shield, a Hollow) against 4 or 5 allies at
    // 2000x923 and 2340x1080: an ally lunges onto the boss (or a foe next to him), or the boss lunges onto an ally, the rest
    // idle (nominal boxes 0.8-1.5x wide, so a crowded foe bar sits up to ~7.5% aside at rest), the camera at 0-0.84 m of
    // pull-back. A lunge moves no standing bar, the boss's crown plate stack included, further from its head than in the same
    // frame with no one lunging (LungeExcessMax), and none lands on a standing body or bar; a lunging boss's own bar stays
    // over its live head (within BossOwnMax), not up at its rest spot. The old placer read 9.6% (standing boss) and 22.8%.
    const double BossOwnMax = 0.08, LungeExcessMax = 0.005;
    static void BossLunge(Action<bool, string> check)
    {
        var rnd = new Random(50448214);
        double worst = 0, worstOwn = 0, worstRest = 0, worstExcess = 0; string worstAt = null, ownAt = null, excessAt = null; int frames = 0, faults = 0, bossFrames = 0; string fault = null;
        foreach (var shape in new[] { "phone-s26-land", "phone-19.5x9-land" })
        {
            var s = DisplayShapes.Find(shape).Value; double aspect = s.PxW / (double)s.PxH;
            foreach (var wide in new[] { false, true })
                foreach (int n in new[] { 4, 5 })
                {
                    var allies = Team(n);
                    var foes = wide ? new[] { new LineUnit(true, false, 1), new LineUnit(false, true, BattleLayout.BossWidth * 1.3), new LineUnit(false, false, 1.3) }
                                    : new[] { new LineUnit(false, false, 1), new LineUnit(false, true, BattleLayout.BossWidth), new LineUnit(true, false, 1) };
                    var view = BattleLine.View(allies, new List<IList<LineUnit>> { foes }, aspect);
                    var baseFigs = new List<Fig>();
                    foreach (var (side, list) in new[] { (true, (IList<LineUnit>)allies), (false, foes) })
                    {
                        var slots = BattleLine.Slots(list, side, BattleLine.Centre, false);
                        for (int i = 0; i < list.Count; i++)
                            baseFigs.Add(new Fig { Ally = side, Boss = list[i].Boss, Feet = slots[i].pos, H = FigH * (list[i].Boss ? BattleLayout.BossWidth : 1), HalfW = 0.42 * list[i].Width });
                    }
                    int boss = baseFigs.FindIndex(f => f.Boss);
                    var allyIdx = Enumerable.Range(0, baseFigs.Count).Where(i => baseFigs[i].Ally).ToList();
                    var foeIdx = Enumerable.Range(0, baseFigs.Count).Where(i => !baseFigs[i].Ally).ToList();
                    for (int fr = 0; fr < 200; fr++)
                    {
                        bool bossLunges = fr % 3 == 2;
                        int lunger = bossLunges ? boss : allyIdx[rnd.Next(allyIdx.Count)];
                        int target = bossLunges ? allyIdx[rnd.Next(allyIdx.Count)] : rnd.NextDouble() < 0.6 ? boss : foeIdx[rnd.Next(foeIdx.Count)];
                        double pull = rnd.NextDouble() * 0.84;
                        var figs = new List<Fig>(); var rest = new List<Fig>();
                        for (int i = 0; i < baseFigs.Count; i++)
                        {
                            var g = baseFigs[i];
                            var f = new Fig { Ally = g.Ally, Boss = g.Boss, Feet = g.Feet + new V3((rnd.NextDouble() * 2 - 1) * 0.15, 0, (rnd.NextDouble() * 2 - 1) * 0.15),
                                              H = g.H * (0.92 + 0.16 * rnd.NextDouble()), HalfW = g.HalfW * (0.8 + 0.7 * rnd.NextDouble()) };
                            rest.Add(new Fig { Ally = f.Ally, Boss = f.Boss, Feet = f.Feet, H = f.H, HalfW = f.HalfW });
                            if (i == lunger)
                            {
                                // Most of the way to the target, stopping at melee reach (the client's MeleeStop, 1.15 m and up).
                                var to = baseFigs[target].Feet - g.Feet; to = new V3(to.X, 0, to.Z);
                                double len = to.Length, go = Math.Max(0.3, len - 1.15 - 0.6 * rnd.NextDouble());
                                f.Feet = g.Feet + to * (go / Math.Max(0.01, len));
                                f.HalfW = g.HalfW * (1.2 + 0.4 * rnd.NextDouble()); f.H = g.H * (0.85 + 0.1 * rnd.NextDouble()); f.Moving = true;
                            }
                            figs.Add(f);
                        }
                        var P = new Laid { Shape = s, View = BattleLine.Pulled(view, pull), Figs = figs };
                        Measure(P, null);
                        frames++;
                        Func<int, int, bool> rule = (i, j) => !figs[i].Moving && !figs[j].Moving;
                        var still = Enumerable.Range(0, figs.Count).Where(i => !figs[i].Moving).Select(i => P.Bars[i]).ToList();
                        int onBody = LayoutRules.BarsOnBodies(P.Bars, P.Bodies, rule), onBar = LayoutRules.BarsOnBars(still);
                        string where = $"{shape}, {(wide ? "wide boss" : "boss")}, {n} allies, {(bossLunges ? "the boss lunging" : figs[target].Boss ? "an ally lunging at the boss" : "an ally lunging at a foe")}, frame {fr}";
                        if (onBody > 0 || onBar > 0) { faults++; fault ??= $"{where}: onBody {onBody} onBar {onBar}"; }
                        var heads = P.Heads.Select(h => (float)h.x).ToList();
                        var (far, fi) = LayoutRules.BarFromOwner(P.Bars, heads, s.UnitsW, i => !figs[i].Moving);
                        var R = new Laid { Shape = s, View = P.View, Figs = rest }; Measure(R, null);
                        double restFar = LayoutRules.BarFromOwner(R.Bars, R.Heads.Select(h => (float)h.x).ToList(), s.UnitsW, i => !figs[i].Moving).frac;
                        worstRest = Math.Max(worstRest, restFar);
                        if (far - restFar > worstExcess) { worstExcess = far - restFar; excessAt = where; }
                        if (far > worst) { worst = far; worstAt = $"{(figs[fi].Boss ? "the boss" : figs[fi].Ally ? "an ally" : "a foe")}, {where}"; }
                        if (bossLunges)
                        {
                            bossFrames++;
                            double own = LayoutRules.BarFromOwner(P.Bars, heads, s.UnitsW, i => i == boss).frac;
                            if (own > worstOwn) { worstOwn = own; ownAt = where; }
                        }
                    }
                }
        }
        check(faults == 0 && worstExcess <= LungeExcessMax && worst <= LayoutReport.BarFromOwnerMax && worstOwn <= BossOwnMax,
              $"boss wave mid-lunge at 2000x923 and 2340x1080 ({frames} frames, {bossFrames} with the boss lunging): a lunge moves no standing bar, the boss's crown plate stack included, more than {LungeExcessMax * 100:0.0}% further from its head than in the same frame with no one lunging (worst {worstExcess * 100:0.0}%{(excessAt != null ? ": " + excessAt : "")}), all within the {LayoutReport.BarFromOwnerMax * 100:0}% gate (worst {worst * 100:0.0}%: {worstAt}; at rest {worstRest * 100:0.0}%), none on a standing body or bar; a lunging boss's own bar follows its live head within {BossOwnMax * 100:0}% (worst {worstOwn * 100:0.0}%: {ownAt}){(fault != null ? "; first fault: " + fault : "")}");
    }

    const double OpeningMax = 0.065;
    static void OpeningPhone(Action<bool, string> check)
    {
        var s = DisplayShapes.Find("phone-s26-land").Value; double aspect = s.PxW / (double)s.PxH;
        var bossWave = new[] { new LineUnit(false, false, 1), new LineUnit(false, true, BattleLayout.BossWidth), new LineUnit(false, false, 1) };
        var rnd = new Random(2029);
        double worst = 0; string worstAt = null; int frames = 0, faults = 0; string fault = null;
        foreach (int n in new[] { 4, 5 })
        {
            var allies = Team(n); var opening = Team(3);
            var view = BattleLine.View(allies, new List<IList<LineUnit>> { opening, bossWave }, aspect);
            var baseL = new Laid { Shape = s, View = view };
            foreach (var (side, list) in new[] { (true, (IList<LineUnit>)allies), (false, opening) })
            {
                var slots = BattleLine.Slots(list, side, BattleLine.Centre, false);
                for (int i = 0; i < list.Count; i++) baseL.Figs.Add(new Fig { Ally = side, Feet = slots[i].pos, H = FigH, HalfW = 0.42 * list[i].Width });
            }
            for (int f = 0; f < 300; f++)
            {
                double settle = f < 100 ? 1 : 0;   // the first third: everyone still moving in
                var figs = baseL.Figs.Select(g => new Fig
                {
                    Ally = g.Ally, Boss = g.Boss,
                    Feet = g.Feet + new V3((rnd.NextDouble() * 2 - 1) * 0.5 * settle, 0, (rnd.NextDouble() * 2 - 1) * 0.5 * settle),
                    H = g.H * (0.92 + 0.16 * rnd.NextDouble()), HalfW = g.HalfW * (0.8 + 0.7 * rnd.NextDouble()),
                }).ToList();
                var P = new Laid { Shape = s, View = BattleLine.Pulled(view, rnd.NextDouble() * 0.84), Figs = figs };
                Measure(P, null);
                frames++;
                if (P.R.BarOnBody > 0 || P.R.BarOnBar > 0) { faults++; fault ??= $"{n} allies frame {f}: {P.R.Line}"; }
                var (far, fi) = LayoutRules.BarFromOwner(P.Bars, P.Heads.Select(h => (float)h.x).ToList(), s.UnitsW);
                if (far > worst) { worst = far; worstAt = $"{n} allies, {(P.Figs[fi].Ally ? (fi == 1 ? "ally 1 (Vex)" : $"ally {fi}") : "foe")}, frame {f}{(settle > 0 ? " (settling)" : "")}"; }
            }
        }
        check(faults == 0 && worst <= OpeningMax,
              $"10-6 opening at 2000x923 (boss camera, units settling, poses jittered): over {frames} frames every bar, Vex's included, stays within {OpeningMax * 100:0.0}% of its head (gate {LayoutReport.BarFromOwnerMax * 100:0}%), none on a body or a bar (worst {worst * 100:0.0}%: {worstAt}){(fault != null ? "; first fault: " + fault : "")}");
        // Frame 1 is deterministic: the same inputs give the same spots, whatever the placer laid out before.
        var A = new Laid { Shape = s, View = BattleLine.View(Team(4), new List<IList<LineUnit>> { Team(3), bossWave }, aspect), Figs = Lay(s, Team(4), Team(3)).Figs };
        Measure(A, null); var first = A.Bars.ToList();
        Measure(Lay(s, Team(5), Cases[5].foes), null);
        var B = new Laid { Shape = s, View = A.View, Figs = A.Figs }; Measure(B, null);
        var bsrc = Src("unity/Assets/Sigilbound/Client/BattleController.Bars.cs");
        check(first.Zip(B.Bars, (x, y) => x.X == y.X && x.Y == y.Y).All(b => b) && (bsrc.Length == 0 || bsrc.Contains("if (v == null || !Posed(v)) return 2.0f * s;")),
              "bars: the placer is deterministic (the same frame lays out the same, whatever came before), and before a model is posed its bar is seeded from the rest-pose head");
    }

    // ---------- the 4:3 boss shot (barFromOwner margin, L408) ----------
    // Real builds on tablet-4x3-land matrix-battle-boss-staged (2048x1536, stage 10-6's boss wave: Aurelia, Thrain the boss,
    // Kaito) read barFromOwner 10.9% (Aurelia's bar over the next hero) and 15.6% (Thrain), gate 8%: the boss camera (32 / 22)
    // packs the rows on 4:3, where a 104-unit bar is 16% of the width, and the placer slid bars sideways into gaps. Offline,
    // under the variance a real frame has (the 0-0.84 m pull-back, idle head bob +-4%, wider weapon boxes, Thrain's 1.12 lift),
    // every unit's bar must stay over its head with margin: at most BossTabletMax, well under the 8% gate.
    const double BossTabletMax = 0.065;
    static void BossTablet(Action<bool, string> check)
    {
        var s = DisplayShapes.Find("tablet-4x3-land").Value;
        double lift = BattleLayout.BossScale("thrain") / BattleLayout.BossWidth;
        var waves = new[]
        {
            ("10-6 boss wave", new[] { new LineUnit(false, false, 1), new LineUnit(false, true, BattleLayout.BossWidth), new LineUnit(false, false, 1) }, true),
            ("wide boss", new[] { new LineUnit(true, false, 1), new LineUnit(false, true, BattleLayout.BossWidth * 1.3), new LineUnit(false, false, 1.3) }, false),
        };
        double worst = 0; string worstAt = null; int moments = 0, faults = 0; string fault = null;
        foreach (int n in new[] { 4, 5 })
            foreach (var (wname, foes, thrain) in waves)
                foreach (double pull in new[] { 0.0, 0.12, 0.24, 0.36, 0.48, 0.6, 0.72, 0.84 })
                    foreach (int bob in new[] { 0, 1, 2 })
                        foreach (double wide in new[] { 1.0, 1.25 })
                        {
                            var L = Lay(s, Team(n), foes);
                            var figs = L.Figs.Select((f, i) => new Fig
                            {
                                Ally = f.Ally, Boss = f.Boss, Feet = f.Feet, HalfW = f.HalfW * wide,
                                // idle head bob: everyone up, everyone down, or alternate units up and down
                                H = f.H * (f.Boss && thrain ? lift : 1) * (bob == 0 ? 1.04 : bob == 1 ? 0.96 : i % 2 == 0 ? 1.04 : 0.96),
                            }).ToList();
                            var P = new Laid { Shape = s, View = BattleLine.Pulled(L.View, pull), Figs = figs };
                            Measure(P, null);
                            moments++;
                            if (P.R.BarOnBody > 0 || P.R.BarOnBar > 0) { faults++; fault ??= $"{n}v {wname} pull {pull} bob {bob} wide {wide}: {P.R.Line}"; }
                            var (far, fi) = LayoutRules.BarFromOwner(P.Bars, P.Heads.Select(h => (float)h.x).ToList(), s.UnitsW);
                            if (Environment.GetEnvironmentVariable("SB_LINE_DEBUG") == "1") Console.WriteLine($"  dbg {n}v {wname} pull {pull} bob {bob} wide {wide}: {far * 100:0.0}% unit {fi}");
                            if (far > worst) { worst = far; worstAt = $"{n}v {wname}, {(P.Figs[fi].Ally ? "ally" : P.Figs[fi].Boss ? "boss" : "foe")} {fi}, pull {pull} m, bob {bob}, width x{wide}"; }
                        }
        check(faults == 0 && worst <= BossTabletMax,
              $"4:3 boss shot (tablet-4x3-land, boss camera): over {moments} moments every unit's bar stays over its own head, at most {BossTabletMax * 100:0.0}% of the width (gate {LayoutReport.BarFromOwnerMax * 100:0}%), no bar on a body or a bar (worst {worst * 100:0.0}%: {worstAt}){(fault != null ? "; first fault: " + fault : "")}");
        // The placer prefers stacking up to sliding sideways: a bar blocked by its neighbour's bar goes over it.
        var sb = new List<PlateBox> { new PlateBox(100, 200, 104, 27), new PlateBox(140, 215, 104, 27) };
        var sbodies = new List<PlateBox> { new PlateBox(120, 232, 40, 100), new PlateBox(160, 247, 40, 100) };
        var first1 = sb[1];
        UnitBar.Resolve(sb, sbodies, (i, j) => true, new[] { false, false }, 58, 4, 1036);
        check(Math.Abs(sb[1].X - first1.X) <= UnitBar.NudgeK * 1032 + 0.01 && sb[1].Y + sb[1].H <= sb[0].Y && LayoutRules.BarsOnBars(sb) == 0,
              $"bars: a bar blocked by its neighbour's bar stacks above it rather than sliding sideways (moved {sb[1].X - first1.X:0} across, {first1.Y - sb[1].Y:0} up)");
        // Logged: the 5-foe boss row at 4:3 has no room above the back foes (HUD floor), nominal boxes only.
        var five = Lay(s, Team(4), Cases[5].foes);
        Console.WriteLine($"  info: 4:3 4v5 boss (nominal, logged): barFromOwner {LayoutRules.BarFromOwner(five.Bars, five.Heads.Select(h => (float)h.x).ToList(), s.UnitsW).frac * 100:0.0}%");
    }

    // ---------- pinned to main (coordinator, proof run 50239375737) ----------
    // The battle-scenes framing items change the landscape boss camera only (portrait was dropped: the game locks to landscape). Every landscape line-up,
    // the Titan fight's line-up and camera (at every shape) and the ordinary landscape cameras are pinned to main's values
    // (fixtures/battle-line-pinned.txt, written by main 6918ff19's code), so a later change can't leak into them unseen.
    static string F(V3 v) => $"{v.X:0.0000},{v.Y:0.0000},{v.Z:0.0000}";
    static List<string> PinLines()
    {
        var l = new List<string>();
        foreach (var ally in new[] { true, false })
            foreach (var c in Cases)
                l.Add($"PIN slots {(ally ? "A" : "F")} {c.name}: " + string.Join(" ", BattleLine.Slots(ally ? c.allies : c.foes, ally).Select(x => F(x.pos) + "@" + x.yaw.ToString("0.0000"))));
        var w = new List<double> { 1, 1.3, 1, 1 };
        l.Add("PIN titanAlly " + string.Join(" ", Enumerable.Range(0, 4).Select(i => F(BattleLine.TitanAlly(i, w, 1.3)))));
        foreach (var s in DisplayShapes.Matrix)
        {
            var (v, pulled) = BattleLine.TitanView(BattleLayout.DefaultTitanCamera, s.PxW / (double)s.PxH, w, 1.3);
            l.Add($"PIN titanView {s.Name}: {F(v.Eye)} {F(v.Target)} {v.Fov:0.0000} {pulled:0.00}");
        }
        foreach (var s in DisplayShapes.Matrix.Where(x => x.Landscape))
            foreach (var c in Cases.Where(c => !c.foes.Any(f => f.Boss)))
            {
                var v = BattleLine.View(c.allies, new List<IList<LineUnit>> { c.foes }, s.PxW / (double)s.PxH);
                l.Add($"PIN view {s.Name} {c.name}: {F(v.Eye)} {F(v.Target)} {v.Fov:0.0000}");
            }
        return l;
    }
    static void Pinned(Action<bool, string> check)
    {
        var path = Path.Combine(Repo(), "unity", "Tests~", "fixtures", "battle-line-pinned.txt");
        if (!File.Exists(path)) { check(false, "battle line pinned values: fixtures/battle-line-pinned.txt missing"); return; }
        var want = File.ReadAllLines(path).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        var got = PinLines();
        var diff = want.Zip(got, (a, b) => (a, b)).Where(p => p.a != p.b).ToList();
        check(want.Count == got.Count && diff.Count == 0,
              $"landscape line-ups, the Titan fight (line-up and camera at all {DisplayShapes.Matrix.Length} shapes) and the ordinary landscape cameras match main exactly ({got.Count} values){(diff.Count > 0 ? "; first change: " + diff[0].b : "")}");
        // The client builds the Titan fight from TitanAlly / TitanView only: never the line-up camera or the ranks.
        string bars = Src("unity/Assets/Sigilbound/Client/BattleController.Bars.cs");
        check(bars.Contains("var slots = IsTitan ? null : BattleLine.Slots(") && bars.Contains("BattleLine.TitanView(CamKey, aspect, widths, _maxWidth)") && bars.Contains("Arena.ToUnity(BattleLine.TitanAlly(i, widths, _maxWidth))"),
              "client: the Titan fight places its heroes with TitanAlly and its camera with TitanView, untouched by the line-up framing");
    }

    static void Dump(Laid L)
    {
        for (int i = 0; i < L.Figs.Count; i++)
            Console.WriteLine($"  {(L.Figs[i].Ally ? "ally" : "foe")}{(L.Figs[i].Boss ? " boss" : "")} body ({L.Bodies[i].X:0},{L.Bodies[i].Y:0} {L.Bodies[i].W:0}x{L.Bodies[i].H:0}) bar ({L.Bars[i].X:0},{L.Bars[i].Y:0} {L.Bars[i].W:0}x{L.Bars[i].H:0}) head ({L.Heads[i].x:0},{L.Heads[i].y:0})");
    }
    static double aspectOf(DisplayShape s) => s.PxW / (double)s.PxH;
    static double Gap(PlateBox a, PlateBox b)
    {
        double dx = Math.Max(0, Math.Max(a.X - (b.X + b.W), b.X - (a.X + a.W))), dy = Math.Max(0, Math.Max(a.Y - (b.Y + b.H), b.Y - (a.Y + a.H)));
        return Math.Max(dx, dy);
    }

    static void Titan(Action<bool, string> check)
    {
        foreach (var name in new[] { "phone-s26-land", "phone-16x9-land", "phone-21x9-land", "tablet-4x3-land" })
        {
            var s = DisplayShapes.Find(name).Value; double aspect = s.PxW / (double)s.PxH;
            var widths = Enumerable.Repeat(1.0, 4).ToList();
            var (v, pulled) = BattleLine.TitanView(BattleLayout.DefaultTitanCamera, aspect, widths, 1);
            var shipped = BattleLayout.View(BattleLayout.DefaultTitanCamera, aspect, true);
            var right = new V3(0, 1, 0).Cross((v.Target - v.Eye).Normalized).Normalized;
            bool sides = true;
            for (int i = 0; i < 4; i++)
            {
                var p = BattleLine.TitanAlly(i, widths, 1);
                // A held-out axe or a cape (TitanReach, build 715: Ulfgar's ran off the left), at mid height and head height.
                foreach (double k in new[] { -BattleLine.TitanReach, BattleLine.TitanReach })
                    foreach (double y in new[] { 1.0, 2.3 })
                    {
                        var q = BattleLine.Ndc(v, aspect, p + right * k + new V3(0, y, 0));
                        sides &= q != null && Math.Abs(q.Value.x) <= BattleLine.TitanEdge + 1e-6;
                    }
            }
            check(sides && pulled >= BattleLine.TitanBaseBack && pulled <= BattleLine.TitanBaseBack + BattleLine.TitanPullStep * BattleLine.TitanPullSteps && Math.Abs(v.Fov - shipped.Fov) < 1e-9 && (v.Target - shipped.Target).Length < 1e-9,
                  $"Titan at {name}: the shipped worm camera, backed off {pulled:0.00} m along its line of sight, no hero's weapon or cape within {1 - BattleLine.TitanEdge:0%} of the sides");
        }
    }

    // ---------- numbers ----------
    static void Numbers(Action<bool, string> check)
    {
        int orphans = 0, onBars = 0, total = 0; string firstBad = null;
        // Every landscape shape (candidate 3: a number landed on a bar at 21:9 2520x1080), the owner's S26+ first.
        foreach (var s in DisplayShapes.Matrix.Where(x => x.Landscape).OrderBy(x => x.Name == "phone-s26-land" ? 0 : 1))
        foreach (var c in Cases)
        {
            var L = Lay(s, c.allies, c.foes);
            double h = 34 * s.PxH / DisplayShapes.PhoneRefH;   // Vfx.NumPx at Ui.ShortScale
            double top = HudBottom * s.Scale;
            // The bars as obstacles for the whole rise, in pixels, y up (Vfx.Number: each bar blocks the band below it).
            var bars = L.Bars.Select(b => new NumBox((b.X + b.W / 2) * s.Scale, s.PxH - (b.Y + b.H / 2) * s.Scale, (b.W + 8) * s.Scale, (b.H + 6) * s.Scale)).ToList();
            
            // An area hit with WEAK tags on every foe, then a team heal at 65% on every ally, all at once.
            var live = new List<(NumBox box, double ax, double ay, double h, double rise)>();
            var rnd = new Random(7);
            for (int i = 0; i < L.Figs.Count; i++)
            {
                var f = L.Figs[i];
                double hh = f.Ally ? h * NumberLayout.HealSize : h;
                string text = f.Ally ? "+1,337" : "12,284";
                double w = (NumberLayout.Width(text, hh) + (f.Ally ? 0 : hh * 0.25 + NumberLayout.Width("WEAK", hh * 0.5))) * 1.08;
                var a = Units(L.View, s, f.Feet + new V3(0, f.H * 0.42, 0));
                double ax = a.x * s.Scale, ay = s.PxH - a.y * s.Scale;
                var box = NumberLayout.PlaceBattle(ax, ay, w, hh * 1.3, live.Select(x => x.box).ToList(), s.PxW, s.PxH, top, NumberLayout.Rise * hh, rnd.NextDouble() * 2 - 1, bars, out var riseUsed, out var shrink);
                live.Add((box, ax, ay, hh * 1.3 * shrink, riseUsed));
            }
            foreach (var n in live)
            {
                total++;
                // Check the start and the top of the rise.
                foreach (double up in new[] { 0.0, n.rise / 2, n.rise })
                {
                    var now = new NumBox(n.box.X, n.box.Y + up, n.box.W, n.box.H);
                    bool orphan = NumberLayout.Orphan(now, n.ax, n.ay, n.h), onBar = NumberLayout.OnPlates(new[] { now }, bars) > 0;
                    if (orphan) orphans++; if (onBar) onBars++;
                    if ((orphan || onBar) && firstBad == null) { firstBad = $"{s.Name} {c.name}: number at ({n.box.X:0},{n.box.Y + up:0} {n.box.W:0}x{n.box.H:0}) up {up:0} anchor ({n.ax:0},{n.ay:0}) {(orphan ? "orphan" : "on a bar")}"; if (Environment.GetEnvironmentVariable("SB_LINE_DEBUG") == "1") foreach (var p in bars) Console.WriteLine($"  bar px ({p.X:0},{p.Y:0} {p.W:0}x{p.H:0})"); }
                    if (orphan || onBar) break;
                }
            }
        }
        check(orphans == 0, $"numbers stay with their unit at every landscape shape: an area hit plus a team heal on every unit at once, {total} numbers, none far from its anchor{(firstBad != null ? "; first: " + firstBad : "")}");
        check(onBars == 0, $"numbers never on a bar, from their start to the top of their rise ({total} numbers)");
        // Orphan catches a number over nobody (the owner's "Turn Meter -15%" on the far left).
        check(NumberLayout.Orphan(new NumBox(100, 500, 200, 60), 900, 400, 60) && !NumberLayout.Orphan(new NumBox(900, 400 + NumberLayout.AboveTag * 60, 200, 60), 900, 400, 60),
              "numbers: a number 700 px from its unit is an orphan; one at its start is not");
        check(NumberLayout.IsWord("Turn Meter +25%", null) && !NumberLayout.IsWord("+1,200", null) && !NumberLayout.IsWord("CRIT 2,501", null) && !NumberLayout.IsWord("1,284", "WEAK") && NumberLayout.HealSize == 0.65,
              "numbers: identical status words in one instant merge into one line, numbers and CRITs never do; heals at 65% size");
    }

    // ---------- numbers: deterministic off the bars (stage 15 gate, run 47433832882, L163) ----------
    // The gate logged numbersOnBars=1 at 21:9 (2520x1080) and 4:3 (2048x1536) in one build and not in the next: the shrink
    // fallback returned the full-size spot ON a bar when every shrunk spot was taken, and a bar that moved after a number was
    // placed (the camera backing off at the start) landed on it; three more builds failed at 2400x1080 and 2000x923 too. Here: those four shapes, every line-up plus a dense 7-unit
    // one, three hits per unit at once (a multi-hit on every foe, a heal and a status word on every ally), 40 random
    // spreads each; then every bar moves (a camera pull-back) and each number is reflowed.
    static void NumbersDense(Action<bool, string> check)
    {
        var shapes = DisplayShapes.Matrix.Where(x => new[] { (2520, 1080), (2048, 1536), (2400, 1080), (2000, 923) }.Contains((x.PxW, x.PxH))).ToList();
        var cases = Cases.Concat(new[] { ("4v3 dense", Enumerable.Range(0, 4).Select(i => new LineUnit(i % 2 == 1, false, 1.5)).ToArray(),
                                                     Enumerable.Range(0, 3).Select(i => new LineUnit(i % 2 == 0, false, 1.5)).ToArray()) }).ToList();
        int total = 0, shown = 0, onBars = 0, orphans = 0, movedOn = 0, reflowed = 0, gone = 0, delayed = 0; string firstBad = null;
        foreach (var s in shapes)
        foreach (var c in cases)
        {
            var L = Lay(s, c.Item2, c.Item3);
            double h = 34 * s.PxH / DisplayShapes.PhoneRefH, top = HudBottom * s.Scale;
            List<NumBox> Px(IEnumerable<PlateBox> bs, double k, double dy) => bs.Select(b => new NumBox(
                s.PxW / 2.0 + ((b.X + b.W / 2) * s.Scale - s.PxW / 2.0) * k, s.PxH - (b.Y + b.H / 2) * s.Scale + dy, (b.W + 8) * s.Scale * k, (b.H + 6) * s.Scale * k)).ToList();
            var bars = Px(L.Bars, 1, 0);
            for (int seed = 0; seed < 40; seed++)
            {
                var rnd = new Random(seed);
                var live = new List<(NumBox box, double ax, double ay, double h, double rise)>();
                foreach (var f in L.Figs)
                {
                    var a = Units(L.View, s, f.Feet + new V3(0, f.H * 0.42, 0));
                    double ax = a.x * s.Scale, ay = s.PxH - a.y * s.Scale;
                    foreach (var text in f.Ally ? new[] { "+1,337", "Turn Meter +25%", "+204" } : new[] { "12,284", "9,871", "CRIT 15,002" })
                    {
                        double hh = text.StartsWith("+") ? h * NumberLayout.HealSize : h, w = NumberLayout.Width(text, hh) * 1.08;
                        var box = NumberLayout.PlaceBattle(ax, ay, w, hh * 1.3, live.Select(x => x.box).ToList(), s.PxW, s.PxH, top, NumberLayout.Rise * hh,
                                                           rnd.NextDouble() * 2 - 1, bars, out var riseUsed, out var shrink, out bool show);
                        total++;
                        if (!show) continue;
                        shown++;
                        live.Add((box, ax, ay, hh * 1.3 * shrink, riseUsed));
                    }
                }
                foreach (var n in live)
                    foreach (double up in new[] { 0.0, n.rise / 2, n.rise })
                    {
                        var now = new NumBox(n.box.X, n.box.Y + up, n.box.W, n.box.H);
                        bool onBar = NumberLayout.OnPlates(new[] { now }, bars) > 0, orphan = NumberLayout.Orphan(now, n.ax, n.ay, n.h);
                        if (onBar) onBars++; if (orphan) orphans++;
                        if ((onBar || orphan) && firstBad == null) firstBad = $"{s.Name} {c.Item1} seed {seed}: ({now.X:0},{now.Y:0} {now.W:0}x{now.H:0}) {(onBar ? "on a bar" : "orphan")}";
                        if (onBar || orphan) break;
                    }
                // The camera backs off a step a third of the way through every number's rise: bars shrink toward the centre
                // and drop a little. Each number its bar now covers is reflowed (Vfx.KeepOffBars); none may stay on a bar.
                var moved = Px(L.Bars, 0.93, -0.02 * s.PxH); const double k = 0.33;
                var held = new List<(double ax, double ay, double w, double h, double rise)>();
                for (int i = 0; i < live.Count; i++)
                {
                    var n = live[i];
                    var now = new NumBox(n.box.X, n.box.Y + n.rise * k, n.box.W, n.box.H);
                    if (!NumberLayout.OnBars(now, n.rise * (1 - k), moved)) continue;
                    movedOn++;
                    var box = n.box; double rise = n.rise;
                    double ax = s.PxW / 2.0 + (n.ax - s.PxW / 2.0) * 0.93, ay = n.ay - 0.02 * s.PxH;   // the anchor moves with the camera
                    var others = live.Where((_, j) => j != i).Select(x => new NumBox(x.box.X, x.box.Y + x.rise * k, x.box.W, x.box.H)).ToList();
                    if (!NumberLayout.Reflow(ref box, ref rise, k, ax, ay, others, s.PxW, s.PxH, top, moved)) { held.Add((ax, ay, n.box.W, n.box.H, n.rise)); live.RemoveAt(i--); continue; }
                    reflowed++;
                    live[i] = (box, ax, ay, n.h, rise);
                    foreach (double kk in new[] { k, (1 + k) / 2, 1.0 })
                    {
                        var at = new NumBox(box.X, box.Y + rise * kk, box.W, box.H);
                        if (NumberLayout.OnPlates(new[] { at }, moved) > 0) { onBars++; firstBad ??= $"{s.Name} {c.Item1} seed {seed}: reflowed number still on a moved bar"; break; }
                    }
                }
                // A number the reflow found no spot for is held back, not dropped (Vfx.KeepOffBars, S4-3): the crowd placed with
                // it has under HoldMax left, so it is placed afresh against the moved bars once that crowd is gone, among the
                // other held numbers. Placed, it is on no bar and still its unit's.
                var later = new List<NumBox>();
                foreach (var hn in held)
                {
                    var hb = NumberLayout.PlaceBattle(hn.ax, hn.ay, hn.w, hn.h, later, s.PxW, s.PxH, top, hn.rise, 0, moved, out var hr, out var hs, out bool hShow);
                    if (!hShow) { gone++; continue; }
                    delayed++;
                    later.Add(hb);
                    foreach (double kk in new[] { 0.0, 0.5, 1.0 })
                    {
                        var at = new NumBox(hb.X, hb.Y + hr * kk, hb.W, hb.H);
                        if (NumberLayout.OnPlates(new[] { at }, moved) > 0) { onBars++; firstBad ??= $"{s.Name} {c.Item1} seed {seed}: held number placed on a bar"; break; }
                        if (NumberLayout.Orphan(at, hn.ax, hn.ay, hn.h * hs)) { orphans++; firstBad ??= $"{s.Name} {c.Item1} seed {seed}: held number far from its unit"; break; }
                    }
                }
            }
        }
        check(gone == 0, $"numbers: one a moved bar leaves no spot is held back and placed when the crowd clears, never dropped ({delayed} delayed, {gone} gone)");
        check(onBars == 0, $"numbers never on a bar at 21:9, 20:9, the S26+ and 4:3, dense line-ups, 40 spreads, after the camera backs off too ({total} numbers, {shown} drawn, {movedOn} covered by a moved bar: {reflowed} reflowed, {delayed} delayed, {gone} gone){(firstBad != null ? "; first: " + firstBad : "")}");
        check(orphans == 0, $"numbers drawn at 21:9, 20:9, the S26+ and 4:3 stay with their unit ({shown} drawn)");
        check(shown >= total * 0.9, $"numbers: the off-the-bars rule drops at most 1 in 10 even three-deep on every unit ({shown} of {total} drawn)");
        // A number boxed in by bars on every side is not drawn on one: it goes above the bar row or is skipped.
        var cage = new List<NumBox> { new NumBox(500, 500, 400, 40), new NumBox(500, 560, 400, 40), new NumBox(500, 620, 400, 40), new NumBox(500, 680, 400, 40), new NumBox(500, 740, 400, 40), new NumBox(500, 800, 400, 40), new NumBox(500, 860, 400, 40) };
        var caged = NumberLayout.PlaceBattle(500, 480, 120, 40, new List<NumBox>(), 1000, 1000, 80, 40, 0, cage, out var cr, out _, out bool cShow);
        check(!cShow || (NumberLayout.OnPlates(new[] { caged, new NumBox(caged.X, caged.Y + cr, caged.W, caged.H) }, cage) == 0),
              "numbers: one with bars on every side is skipped or put above the bar row, never on a bar");
        // Status words in their own slot (build 715): WordRows above a number's start, clear of a number rising from the same
        // anchor for its whole rise, and still the unit's own (not an Orphan) at the top of its own rise.
        {
            double h = 44, rise = NumberLayout.Rise * h, ax = 1000, ay = 500;
            var num = NumberLayout.PlaceBattle(ax, ay, 120, h, new List<NumBox>(), 2000, 1000, 80, rise, 0, new List<NumBox>(), out var nr);
            var band = new List<NumBox> { NumberLayout.Swept(num, nr) };
            var word = NumberLayout.PlaceBattle(ax, ay + NumberLayout.WordLift(h), 300, h, band, 2000, 1000, 80, rise, 0, new List<NumBox>(), out var wr, out _, out bool ws);
            check(ws && !NumberLayout.OnBars(word, wr, band) && !NumberLayout.Orphan(new NumBox(word.X, word.Y + wr, word.W, word.H), ax, ay, h),
                  "numbers: a status word starts in its own slot above the numbers, never across one, and stays with its unit");
            // Several words on one unit stack up in the slot: each is its unit's measured from the slot it was placed from
            // (what Vfx.Orphans counts), though the higher ones are past NearUp from the bare anchor (#121 build, 2000x923).
            var words = new List<NumBox> { NumberLayout.Swept(num, nr) };
            int wordOrphans = 0, pastBare = 0, placed = 0;
            for (int i = 0; i < 5; i++)
            {
                var wb = NumberLayout.PlaceBattle(ax, ay + NumberLayout.WordLift(h), 300, h, words, 2000, 1000, 80, rise, 0, new List<NumBox>(), out var wbr, out _, out bool wShow);
                if (!wShow) continue;
                placed++;
                foreach (double t in new[] { 0.0, 0.5, 1.0 })
                {
                    var now = new NumBox(wb.X, wb.Y + wbr * t, wb.W, wb.H);
                    if (NumberLayout.Orphan(now, ax, ay + NumberLayout.WordLift(h), h)) wordOrphans++;
                    if (NumberLayout.Orphan(now, ax, ay, h)) pastBare++;
                }
                words.Add(NumberLayout.Swept(wb, wbr));
            }
            check(placed >= 3 && wordOrphans == 0, $"numbers: status words stacked in their slot stay with their unit, measured from the slot ({placed} placed)");
            check(pastBare > 0, $"numbers: the test stacks words past NearUp of the bare anchor, so measuring from it would flag them ({pastBare})");
        }
    }

    // ---------- the client uses the rules, and the build fails on them ----------
    static string Repo([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", ".."));
    static string Src(string rel) { var p = Path.Combine(Repo(), rel); return File.Exists(p) ? File.ReadAllText(p) : ""; }
    static void Sources(Action<bool, string> check)
    {
        string bc = Src("unity/Assets/Sigilbound/Client/BattleController.cs"), bars = Src("unity/Assets/Sigilbound/Client/BattleController.Bars.cs"),
               vfx = Src("unity/Assets/Sigilbound/Client/Vfx.cs"), shots = Src("unity/Assets/Sigilbound/Client/ShotsMode.cs"),
               smoke = Src("tools/unity-smoke-check.sh"), wf = Src(".github/workflows/sigilbound-unity.yml"), cv = Src("unity/Assets/Sigilbound/Client/CharacterView.cs");
        if (bc.Length == 0) { check(true, "battle layout sources: not in this checkout (skipped)"); return; }
        check(bars.Contains("BattleLine.Slots(") && bars.Contains("BattleLine.View(") && bars.Contains("BattleLine.TitanView(") && bars.Contains("UnitBar.Resolve(") && bars.Contains("LayoutRules."),
              "client: the battle places units, the camera and the bars from Core BattleLine / UnitBar and measures LayoutRules");
        check(bars.Contains("if (!IsTitan) Grow(ScreenBox(cam, feet + depth * near") && bars.Contains("BattleLine.FootDepth") && !bars.Contains("if (IsTitan && u.Ally && v.Model != null"),
              "client: the edge check (atEdge) uses every unit's real renderer bounds across and in depth, and the turn ring's footprint in landscape (stage 15 QA S3-1)");
        check(vfx.Contains("n.Held = true; n.Waited = 0;") && vfx.Contains("if (n.Waited > HoldMax) break;") && vfx.Contains("n.T != null && !n.Held && Core.NumberLayout.Orphan(")
              && vfx.Contains("if (n.T != null && !n.Held) live.Add(") && vfx.Contains("Place(n, n.H, n.Th);   // its own size"),
              "client: a number with no spot is held back (hidden, not counted) and placed when one frees, for at most HoldMax, not dropped (stage 15 QA S4-3)");
        check(vfx.Contains("n.AX, n.AY + n.Lift, n.Box.H, n.UnitPx)) k++;"), "client: Vfx.Orphans measures a status word from its own slot (AY + Lift), as it was placed");
        check(vfx.Contains("NumberLayout.Orphan(") && vfx.Contains("NumberLayout.PlaceBattle(") && vfx.Contains("NumberLayout.IsWord(") && bc.Contains("NumberLayout.HealSize")
              && vfx.Contains("if (!show && word) return;") && vfx.Contains("num.Held = !show;") && vfx.Contains("NumberLayout.Reflow(") && bars.Contains("vfx.KeepOffBars();"),
              "client: numbers are placed near their unit, orphans are counted, identical words merge, heals are 65%");
        check(!bc.Contains("DrawTurnBar(") && !bc.Contains("fx.CastCircle(") && cv.Contains("TurnRing") && !cv.Contains("view.Aura = Part("),
              "client: no turn strip, no rune disc under casters, no element discs; the soft turn ring is the only turn cue");
        check(shots.Contains("-sbShotsLayout") && shots.Contains("SBLAYOUT") && smoke.Contains("SBLAYOUT") && smoke.Contains("BROKEN") && wf.Contains("-sbShotsLayout") && wf.Contains("2000x923"),
              "smoke: the battle layout tour runs at 2000x923 and the smoke check fails the build on a BROKEN SBLAYOUT line");
        check(bars.Contains("Ui.Safe.yMax, !IsTitan)") && bars.Contains("_pull += (float)BattleLine.PullStep;") && !bars.Contains("IsTitan ? 0 : BattleLine.PullStep")
              && bars.Contains("!Ui.Landscape));") && bars.Contains("r.Detail = sb.ToString();"),
              "candidate 2: the Titan's worm view counts its sides and top (not the waist crop) and backs off for them; portrait bars are compact; a bar on a body names the pair");
        check(bars.Contains("step < BattleLine.PullStepsPerMeasure; step++)") && bars.Contains("if (edges) pullFor = EdgeCount(cam, side);") && bars.Contains("App.Arena.Reframe();") && bars.Contains("if (edges) r.AtEdge = pullFor;")
              && BattleLine.PullStepsPerMeasure * BattleLine.PullStep >= BattleLine.MaxPull - 1e-9,
            "stage 16 candidate: the camera steps back on the measuring frame until every unit at its spot is clear (re-measured each step, up to MaxPull), and atEdge counts what is left after it");
        // Stage 16 QA (d): portrait numbers far above small units counted as near. Orphan also holds the climb to UnitUp of the
        // unit's screen height, and the client caps a number's text at UnitShare of it.
        {
            double unit = 220, ax = 500, ay = 1000;
            double bigH = 0.36 * unit * 1.3, step = bigH * (1 + NumberLayout.Pad);   // as drawn before: text 0.36 of the unit, box 1.3x
            var row3 = new NumBox(ax, ay + NumberLayout.AboveTag * bigH + 3 * step, 120, bigH);
            double capH = NumberLayout.UnitShare * unit * 1.3, capStep = capH * (1 + NumberLayout.Pad);
            var capRow3 = new NumBox(ax, ay + NumberLayout.AboveTag * capH + 3 * capStep + NumberLayout.Rise * capH, 90, capH);   // its highest legal spot
            check(!NumberLayout.Orphan(row3, ax, ay, bigH) && NumberLayout.Orphan(row3, ax, ay, bigH, unit) && !NumberLayout.Orphan(capRow3, ax, ay, capH, unit),
                "stage 16 (d): a number three rows up counts as an orphan when it is big for its unit (portrait), and not once its text is capped at UnitShare of the unit");
            check(vfx.Contains("h = Mathf.Min(h, upx * (float)Core.NumberLayout.UnitShare * size);") && vfx.Contains("n.AX, n.AY + n.Lift, n.Box.H, n.UnitPx)) k++;") && bars.Contains("vfx.UnitPx = UnitPxAt;"),
                "stage 16 (d): the client caps number size by its unit's screen height and the orphan count uses the unit's height");
        }
        // Stage 16 QA (c): the camera eases to a new pull instead of hopping (the gate still measures at the target).
        check(bars.Contains("public const float PullEaseSeconds = 0.3f;") && bars.Contains("_pullAtTarget ? _pull : _pullShown") && bars.Contains("_pullShown = Mathf.MoveTowards(_pullShown, _pull,"),
            "stage 16 (c): the battle camera eases to a larger pull over about 0.3 s; the edge check measures with the camera at the target");
        check(shots.Contains("foreach (var a in storyCore.Allies) if (a.Alive && a.Hp < a.MaxHp) a.Hp = a.MaxHp;") && shots.Contains("G.S.settings.speed = 1;") && shots.Contains("SBSTORY {label} inProgress=")
              && vfx.Contains("Core.NumberLayout.PlacingUnitPx = upx;") && Src("unity/Assets/Sigilbound/Core/NumberLayout.cs").Contains("!Orphan(above.Value, ax, ay, h * s, PlacingUnitPx)"),
            "stage 16 candidate 2: story shots stay mid-battle at 1x (never the results screen over the scene); the number placer's own orphan checks use the unit's height");
        var titanBody = new PlateBox(100, 300, 80, 700);
        check(LayoutRules.AtEdge(titanBody, 0, 1040, 923) && !LayoutRules.AtEdge(titanBody, 0, 1040, 923, false) && LayoutRules.AtEdge(new PlateBox(-5, 300, 80, 200), 0, 1040, 923, false),
              "edge rule: the bottom counts except in the Titan's worm view; the sides always count");
        check(bars.Contains("boss && Ui.Landscape, s, !Ui.Landscape)") && bars.Contains("if (boss && Ui.Landscape)") && vfx.Contains("out double shrink") && Src("unity/Assets/Sigilbound/Core/BattleLine.cs").Contains("float floor = Math.Min(hudBottom, b0.Y);"),
              "candidate 3: portrait bosses drop the crown plate, a number with no clear spot shrinks, the placer starts from the bar's own height");
    }
}
