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
    sealed class Fig { public bool Ally, Boss; public V3 Feet; public double H, HalfW; public PlateBox Ground; }
    sealed class Laid
    {
        public List<Fig> Figs = new List<Fig>(); public List<PlateBox> Bodies = new List<PlateBox>(), Bars = new List<PlateBox>();
        public List<(double x, double y)> Heads = new List<(double, double)>(); public CamView View; public DisplayShape Shape; public LayoutReport R;
    }
    const float HudBottom = 6 + 48 + 4;
    static float HudOf(DisplayShape s) => s.Landscape ? HudBottom : HudBottom + 30;   // portrait: the banner's own row (DrawSlimHud)
    // A unit's height to its head top in the real build (HeadTop + 0.1 m: candidate 2 measured the portrait break with
    // ~2.0 m figures; the old 1.85 m boxes passed offline while the real build put a bar on a body).
    const double FigH = 2.0;   // the slim HUD's top row (BattleController.DrawSlimHud): safe top + 6, 48-unit buttons, 4 below

    static (double x, double y) Units(CamView v, DisplayShape s, V3 p)
    {
        var q = BattleLine.Ndc(v, s.PxW / (double)s.PxH, p).Value;
        return ((q.x + 1) / 2 * s.PxW / s.Scale, (1 - q.y) / 2 * s.PxH / s.Scale);
    }

    // tall: the figures measured this much taller than the nominal 2 m the camera fits (real models with hair and raised
    // weapons read taller: the bars must stay clear of them too, C1).
    static Laid Lay(DisplayShape s, IList<LineUnit> allies, IList<LineUnit> foes, double tall = 1)
    {
        var L = new Laid { Shape = s };
        double aspect = s.PxW / (double)s.PxH;
        L.View = BattleLine.View(allies, new List<IList<LineUnit>> { foes }, aspect);
        foreach (var (side, list) in new[] { (true, allies), (false, foes) })
        {
            var slots = BattleLine.SlotsAt(list, side, BattleLine.Centre, aspect);
            for (int i = 0; i < list.Count; i++)
                L.Figs.Add(new Fig { Ally = side, Boss = list[i].Boss, Feet = slots[i].pos, H = FigH * tall * (list[i].Boss ? BattleLayout.BossWidth : 1),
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
        UnitBar.Resolve(L.Bars, L.Bodies, blocks, L.Figs.Select(f => f.Boss).ToList(), HudOf(s), 4, s.UnitsW - 4);
        var r = new LayoutReport { Units = L.Figs.Count, MinHero = 1, MinAlly = 1, MinFoe = 1, MinHeroLimit = LayoutReport.MinHeroNominal };
        r.BarOnBody = LayoutRules.BarsOnBodies(L.Bars, L.Bodies, blocks);
        r.BarOnBar = LayoutRules.BarsOnBars(L.Bars);
        r.CountTeams = !s.Landscape;
        if (r.CountTeams) r.TeamOverlap = LayoutRules.TeamsOverlap(L.Bodies, L.Figs.Select(f => f.Ally).ToList());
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
    // ---------- framing per screen shape (battle-scenes review 2026-12-18, C1-C3) ----------
    static void Framing(Action<bool, string> check)
    {
        var land = DisplayShapes.Matrix.Where(x => x.Landscape).ToList();
        var port = DisplayShapes.Matrix.Where(x => !x.Landscape).ToList();
        string Pct(double v) => $"{v * 100:0.0}%";

        // C3: the boss fight's smallest hero sat on the 18% rule in real builds (17.9% in run 50226342264, 18.3% in build
        // 1894), the camera backed off 0.60 m there for a real model at an edge. Nominal boxes read ~5% under the real
        // models in that shot, so the boss framing must keep the nominal smallest hero >= BossNominal even backed off that
        // far, at every landscape phone shape: about 19% real. Ordinary fights keep the approved camera.
        const double BossNominal = 0.18, ProofPull = 0.6;
        double bossMin = 1; string bossWorst = null;
        foreach (var s in land.Where(x => x.Mobile && x.PxW / (double)x.PxH >= 1.7))
            foreach (var c in Cases.Where(c => c.foes.Any(f => f.Boss)))
            {
                var L = Lay(s, c.allies, c.foes);
                var P = new Laid { Shape = s, View = BattleLine.Pulled(L.View, ProofPull), Figs = L.Figs };
                Measure(P, null);
                if (P.R.MinHero < bossMin) { bossMin = P.R.MinHero; bossWorst = $"{s.Name} {c.name}"; }
            }
        check(bossMin >= BossNominal, $"C3 boss fights: the smallest hero clears the 18% landscape rule with margin, >= {Pct(BossNominal)} nominal with the camera backed off {ProofPull} m as in run 50226342264 (smallest {Pct(bossMin)}, {bossWorst}; it was 17.0%)");
        var plain = BattleLine.CameraFor(2000 / 923.0); var bossCam = BattleLine.CameraFor(2000 / 923.0, true);
        check(plain.pitch == 31 && plain.fov == 30 && bossCam.pitch == BattleLine.BossPitch && bossCam.fov == BattleLine.BossFov && LayoutReport.MinHeroRule == 0.18,
              "C3: ordinary fights keep the approved 31-degree / 30-degree camera, boss fights use the boss framing, and the 18% rule is unchanged");
        var waves = new List<IList<LineUnit>> { Team(3), Cases[4].foes };
        var wv = BattleLine.View(Team(4), waves, 2000 / 923.0);
        check(Math.Abs(wv.Fov - BattleLine.BossFov) < 1e-9, "C3: a fight with a boss in a later wave keeps the boss framing from the first wave (no camera jump)");

        // C2: tall phones in portrait (19.5:9, 20:9, 21:9). The rows are bound by the width; the old frame drew the smallest
        // hero 6.8-7.5% (nominal; about 9% real) with a fifth of the screen empty under the front row.
        var tall = port.Where(x => x.PxH / (double)x.PxW > 2.1).ToList();
        double tallMin = 1, tall4v3 = 1, floorGap = 0; string tallWorst = null;
        foreach (var s in tall)
            foreach (var c in Cases)
            {
                var L = Lay(s, c.allies, c.foes);
                if (L.R.MinHero < tallMin) { tallMin = L.R.MinHero; tallWorst = $"{s.Name} {c.name}"; }
                if (c.name == "4v3") tall4v3 = Math.Min(tall4v3, L.R.MinHero);
                floorGap = Math.Max(floorGap, (s.UnitsH - L.Figs.Max(f => f.Ground.Y + f.Ground.H)) / s.UnitsH);   // under the front row's hems and rings if (Environment.GetEnvironmentVariable("SB_LINE_DEBUG") == "2") Console.WriteLine($"  {s.Name} {c.name}: min {L.R.MinHero*100:0.0} under {(s.UnitsH - L.Bodies.Max(b => b.Y + b.H)) / s.UnitsH*100:0.0}% topbar {L.Bars.Min(b=>b.Y)/s.UnitsH*100:0.0}%");
            }
        check(tall.Count == 3 && tallMin >= 0.082 && tall4v3 >= 0.096, $"C2 tall phones in portrait: heroes about a quarter bigger, the smallest >= 8.2% nominal in any line-up (was 6.8%) and >= 9.6% in the tour's 4v3 (was 7.7%) (smallest {Pct(tallMin)}, {tallWorst}; 4v3 {Pct(tall4v3)})");
        check(floorGap <= 0.16, $"C2: the front row stands in the bottom of the room between the HUD and the bottom UI, not over a fifth of empty floor (largest gap under the front row {Pct(floorGap)})");

        // C1: 4:3 tablets. Portrait: the front row's feet stay above the bottom UI band (they stood on the bottom edge), the
        // heroes are at least as big as on a 16:9 phone in portrait, and the bars stay clear of bodies even for models 12%
        // taller than the nominal boxes (the real build put front-row bars on the row behind). Landscape: the same rules.
        var t43 = DisplayShapes.Find("tablet-4x3-port").Value; var p169 = DisplayShapes.Find("phone-16x9-port").Value; var l43 = DisplayShapes.Find("tablet-4x3-land").Value;
        double minBand = 1, smaller = 1, worst43 = 1, worst169 = 1; string bandWorst = null, smallWorst = null;
        foreach (var c in Cases)
        {
            var L = Lay(t43, c.allies, c.foes); var R = Lay(p169, c.allies, c.foes);
            double band = t43.UnitsH - L.Figs.Max(f => f.Ground.Y + f.Ground.H);   // the hem and turn ring (FootDepth toward the camera), not the foot point
            if (band < minBand * t43.UnitsH) { minBand = band / t43.UnitsH; bandWorst = c.name; }
            double ratio = L.R.MinHero / R.R.MinHero;
            if (c.allies.Length == 1) continue;   // a 1v1 fills both screens by height (27-30%), far over every rule
            worst43 = Math.Min(worst43, L.R.MinHero); worst169 = Math.Min(worst169, R.R.MinHero);
            if (ratio < smaller) { smaller = ratio; smallWorst = $"{c.name}: {Pct(L.R.MinHero)} vs {Pct(R.R.MinHero)}"; }
        }
        double b43 = BattleLine.BottomFor(aspectOf(t43));
        check(minBand * t43.UnitsH >= b43 - 4, $"C1 4:3 portrait: the front row's hems and rings stay above the skill panel and its margin ({b43} units; least {minBand * t43.UnitsH:0} units, {bandWorst})");
        // C1 round 3 (proof run 50250951421): the description box over the buttons covered the front row's legs on 4:3 and
        // 16:9 (footRoom 47 and 40). At every portrait shape, with figures 12% taller: no ally body box over the skill panel
        // (full width, PortraitSkillUnits + PortraitDescUnits over the bottom) and every hem at least the margin over it.
        {
            int over = 0; double hemLeast = double.MaxValue; string firstOver = null, hemWorst = null;
            foreach (var s in port) foreach (var c in Cases) foreach (double k in new[] { 1.0, 1.12 })
            {
                var L = Lay(s, c.allies, c.foes, k);
                float top = (float)(s.UnitsH - BattleLine.PanelUnits(aspectOf(s)));
                var panel = new PlateBox(8, top, (float)s.UnitsW - 16, (float)s.UnitsH - top);
                int n = LayoutRules.AlliesOver(L.Bodies, L.Figs.Select(f => f.Ally).ToList(), panel);
                if (n > 0) { over++; firstOver ??= $"{s.Name} {c.name} x{k}: {n} ally bodies"; }
                double hem = top - L.Figs.Where(f => f.Ally).Max(f => f.Ground.Y + f.Ground.H);
                if (hem < hemLeast) { hemLeast = hem; hemWorst = $"{s.Name} {c.name} x{k}"; }
            }
            check(over == 0 && hemLeast >= BattleLine.PortraitHemMargin - 5,   // the fit's 0.01 NDC tolerance is up to 4.6 units at 21:9
                  $"C1 round 3: at all {port.Count} portrait shapes no ally body over the skill panel and every front-row hem over it (least {hemLeast:0} units, {hemWorst}){(firstOver != null ? "; first: " + firstOver : "")}");
            check(LayoutRules.AlliesOver(new[] { new PlateBox(0, 0, 10, 10), new PlateBox(0, 0, 10, 10) }, new[] { true, false }, new PlateBox(5, 5, 10, 10)) == 1
                  && !new LayoutReport { CountSkills = true, BodyOnSkills = 1, MinHero = 1 }.Rules && new LayoutReport { CountSkills = false, BodyOnSkills = 1, MinHero = 1 }.Rules,
                  "skill panel rule: an ally body over the panel counts (foes never), and it fails the layout line while the panel shows");
            string bars = Src("unity/Assets/Sigilbound/Client/BattleController.Bars.cs"), hud = Src("unity/Assets/Sigilbound/Client/BattleController.cs");
            check(bars.Length == 0 || (bars.Contains("r.CountSkills = HudSkillPanel.width > 0;") && bars.Contains("LayoutRules.AlliesOver(_teamBodies, _teamAlly,") && bars.Contains("_viewBand + BattleLine.PortraitHemMargin + _lift")
                  && hud.IndexOf("if (portrait && !IsTitan) PortraitSkillBand(left, right, beside);") > 0 && hud.IndexOf("HudSkillPanel = dw > 120") < hud.IndexOf("try { UnitBars(cam, manual, targets, hudBottom); }")),
                  "C1 round 3 real build: the portrait frame keeps the real skill panel clear (the tallest description box, lifted while a real hem still reaches it), the panel is laid out before the bars are measured, and SBLAYOUT counts ally bodies over it");
        }
        // The 4:3 frame is bound by the height, the 16:9 one by the width. The skill panel takes a fixed band in layout units
        // (126 stacked, the whole bottom UI), so the short 4:3 screen can't keep up with the taller phones, which grew in C2:
        // the 4:3 smallest hero is held to main's 16:9 portrait smallest (fixtures/battle-line-main-portrait.txt, main
        // 6918ff19) and no line-up is more than 6% under today's 16:9 size. Nominal no-regression: at least main's own 4:3
        // smallest on nominal boxes (10.6%). This does NOT prove the real build: proof run 50266150329 drew the 4:3 heroes
        // 10.8-11.0% against main's real 11.7-12.8% (L377); compare the real SBLAYOUT smallest= with main's for that.
        var mainPort = File.Exists(Path.Combine(Repo(), "unity", "Tests~", "fixtures", "battle-line-main-portrait.txt"))
            ? File.ReadAllLines(Path.Combine(Repo(), "unity", "Tests~", "fixtures", "battle-line-main-portrait.txt")).Where(x => x.Length > 0 && x[0] != '#')
                  .Select(x => x.Split(' ')).ToDictionary(x => x[0], x => double.Parse(x[1], System.Globalization.CultureInfo.InvariantCulture))
            : new Dictionary<string, double>();
        bool pinnedOk = mainPort.TryGetValue("phone-16x9-port", out var main169) && mainPort.TryGetValue("tablet-4x3-port", out var main43);
        check(pinnedOk && worst43 >= main169 && smaller >= 0.94, $"C1 4:3 portrait: heroes at least as big as on main's 16:9 phone in portrait (smallest of any fight {Pct(worst43)} vs main {(pinnedOk ? Pct(main169) : "missing")}; today's 16:9 {Pct(worst169)}; least per line-up ratio {smaller:0.00}, {smallWorst})");
        check(pinnedOk && worst43 >= mainPort["tablet-4x3-port"], $"C1 4:3 portrait, nominal boxes offline only (not the real build, L377): no smaller than main's nominal (smallest of any fight {Pct(worst43)} vs main {(pinnedOk ? Pct(mainPort["tablet-4x3-port"]) : "missing")})");
        // The compact panel keeps the UI standard: buttons unchanged (56 units, 48 dp minimum; 10 apart), text 12 (UI_STANDARD
        // minimum sizes), only on the short portrait screen.
        {
            string hud = Src("unity/Assets/Sigilbound/Client/BattleController.cs");
            check(BattleLine.CompactSkillPanel(0.75) && !BattleLine.CompactSkillPanel(9 / 16.0) && !BattleLine.CompactSkillPanel(4 / 3.0) && BattleLine.PanelUnits(0.75) >= 8 + 56 && BattleLine.PanelUnits(0.75) < BattleLine.PanelUnits(9 / 16.0)
                  && (hud.Length == 0 || (hud.Contains("float d = Mathf.Max(56, Ui.Tap), g = 10, bottom = safe.yMax - 8") && hud.Contains("bool beside = !portrait || BattleLine.CompactSkillPanel(Ui.W / Ui.H);")
                      && hud.Contains("Ui.Label(12, null, FontStyle.Normal, TextAnchor.UpperLeft, true).CalcHeight(_gc, dw - 20)"))),
                  "C1 round 4: the compact skill panel (description beside the buttons) is the 4:3 portrait's only, with the buttons' size and gap and the 12-unit text unchanged");
        }
        foreach (var s in new[] { t43, l43 })
        {
            int bad = 0; string first = null;
            foreach (var c in Cases)
                foreach (double k in s.Landscape ? new[] { 1.0 } : new[] { 1.0, 1.12 })
                {
                    var L = Lay(s, c.allies, c.foes, k);
                    if (L.R.BarOnBody + L.R.BarOnBar + L.R.AtEdge > 0) { bad++; first ??= $"{c.name} x{k}: {L.R.Line}"; }
                }
            check(bad == 0, $"C1 {s.Name}: no bar on a body or a bar and nobody at an edge{(s.Landscape ? " (unchanged framing)" : ", with nominal figures and figures 12% taller")}{(first != null ? "; first: " + first : "")}");
        }
        // Every portrait shape: bars clear with the taller figures too (the depth between the ranks is what keeps them clear).
        {
            int bad = 0, teams = 0, smallBoss = 0; string first = null, firstTeam = null, firstBoss = null;
            foreach (var s in port) foreach (var c in Cases)
            {
                var L = Lay(s, c.allies, c.foes, 1.12);
                if (L.R.BarOnBody + L.R.BarOnBar + L.R.AtEdge > 0) { bad++; first ??= $"{s.Name} {c.name}: {L.R.Line}"; }
                // C2 (proof run 50239375737, 21:9): the two teams mixed on screen while no bar sat on a body.
                if (L.R.TeamOverlap > 0) { teams++; firstTeam ??= $"{s.Name} {c.name}: {L.R.TeamOverlap} ally/foe pairs overlap"; }
                // The boss reads as the boss: drawn at least as tall as the tallest regular foe (the logged size is divided
                // by its 1.35 scale, which is why a portrait boss can be the "smallest" unit in an SBLAYOUT line).
                int bi = L.Figs.FindIndex(f => f.Boss);
                if (bi >= 0)
                {
                    double regular = Enumerable.Range(0, L.Figs.Count).Where(i => !L.Figs[i].Ally && !L.Figs[i].Boss).Select(i => (double)L.Bodies[i].H).DefaultIfEmpty(0).Max();
                    if (L.Bodies[bi].H < regular) { smallBoss++; firstBoss ??= $"{s.Name} {c.name}: boss {L.Bodies[bi].H:0} vs {regular:0} units"; }
                }
            }
            check(bad == 0, $"portrait at all {port.Count} portrait shapes: bars clear of bodies and bars with figures 12% taller than nominal{(first != null ? "; first: " + first : "")}");
            check(teams == 0, $"C2 portrait at all {port.Count} portrait shapes: no ally body over a foe body on screen, figures 12% taller{(firstTeam != null ? "; first: " + firstTeam : "")}");
            check(smallBoss == 0, $"portrait: the boss is drawn at least as tall as every regular foe at all {port.Count} portrait shapes{(firstBoss != null ? "; first: " + firstBoss : "")}");
            check(LayoutRules.TeamsOverlap(new[] { new PlateBox(0, 0, 10, 10), new PlateBox(5, 5, 10, 10) }, new[] { true, false }) == 1 && LayoutRules.TeamsOverlap(new[] { new PlateBox(0, 0, 10, 10), new PlateBox(5, 5, 10, 10) }, new[] { true, true }) == 0
                  && !new LayoutReport { CountTeams = true, TeamOverlap = 1, MinHero = 1 }.Rules && new LayoutReport { CountTeams = false, TeamOverlap = 1, MinHero = 1 }.Rules,
                  "team overlap rule: an ally body over a foe body counts (team-mates never), and it fails the layout line where counted (portrait)");
        }
        // The proof shows the band: a portrait manual-turn shot (skill buttons up) after the boss shot, logging footRoom.
        {
            string shots = Src("unity/Assets/Sigilbound/Client/ShotsMode.cs"), bars = Src("unity/Assets/Sigilbound/Client/BattleController.Bars.cs");
            int boss = shots.IndexOf("yield return BossBarShot(n => Snap(n));"), manual = shots.IndexOf("yield return ManualTurnShot(n => Snap(n));");
            check(shots.Length == 0 || (boss > 0 && manual > boss && shots.Contains("G.S.settings.auto = false; G.S.settings.speed = 1;") && shots.Contains("BattleController.HudSkills.width <= 0")
                  && shots.Contains("snap(\"battle-manual\")") && bars.Contains("r.CountTeams = !Ui.Landscape && !IsTitan;") && bars.Contains("_footRoom = low > float.MinValue && !IsTitan ? Ui.H - low : -1;")),
                  "C1 proof: the matrix tour ends portrait shapes on a manual turn (skill buttons shown) and SBLAYOUT logs footRoom and counts team overlap in portrait");
        }
        // Portrait teams stand at least 2 x PortraitMinHalf apart, a boss stepping forward from the front rank included.
        {
            var foes = Cases[5].foes; var a = BattleLine.Slots(Team(4), true, BattleLine.Centre, true); var e = BattleLine.Slots(foes, false, BattleLine.Centre, true);
            double gap = double.MaxValue;
            foreach (var x in a) foreach (var y in e) gap = Math.Min(gap, (y.pos - x.pos).Dot(BattleLine.Axis));
            check(gap >= 2 * BattleLine.PortraitMinHalf - 1e-9, $"portrait ranks: the deeper stagger never brings the teams closer than {2 * BattleLine.PortraitMinHalf:0.0} m across the lane, a boss included ({gap:0.00} m)");
        }
        // The portrait fit box is the room between the HUD and the bottom UI, in layout units, and moves under a notch.
        {
            var (y0, y1) = BattleLine.PortraitBand(1080 / 2400.0); var (n0, n1) = BattleLine.PortraitBand(1080 / 2400.0, 30, 20);
            double h = 2400 / (1080 / DisplayShapes.ColumnW);
            check(Math.Abs((1 - y1) / 2 * h - BattleLine.PortraitTopUnits) < 1e-3 && Math.Abs((y0 + 1) / 2 * h - BattleLine.PortraitBottomUnits) < 1e-3 && n1 < y1 && n0 > y0,
                  $"portrait fit box: {BattleLine.PortraitTopUnits} units under the top (HUD and banner rows) and {BattleLine.PortraitBottomUnits} over the bottom (skill buttons, description box, hem margin), plus the safe-area insets");
            check(BattleLine.PortraitBottomUnits == BattleLine.PortraitSkillUnits + BattleLine.PortraitDescUnits + BattleLine.PortraitHemMargin && BattleLine.PortraitSkillUnits >= 8 + 56 + 8 && BattleLine.PortraitDescUnits >= 44,
                  "C1 round 3: the portrait bottom band is the whole skill panel (buttons 8 + 56 + 8, the description box at least its 44-unit minimum) plus the hem margin, not the buttons alone");
        }
    }

    // ---------- pinned to main (coordinator, proof run 50239375737) ----------
    // The battle-scenes framing items change portrait fights and the landscape boss camera only. Every landscape line-up,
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
        check(bars.Contains("var slots = IsTitan ? null : BattleLine.SlotsAt(") && bars.Contains("BattleLine.TitanView(CamKey, aspect, widths, _maxWidth)") && bars.Contains("Arena.ToUnity(BattleLine.TitanAlly(i, widths, _maxWidth))"),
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
        check(bars.Contains("BattleLine.SlotsAt(") && bars.Contains("BattleLine.View(") && bars.Contains("BattleLine.TitanView(") && bars.Contains("UnitBar.Resolve(") && bars.Contains("LayoutRules."),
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
