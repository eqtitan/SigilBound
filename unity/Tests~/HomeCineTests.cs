// Owner review of build 715 (2026-12-04): the Home team and the Titan's cinematics.
//   - Home: the team stands in one row with room between neighbours (HomeLayout.TeamSpots), weapons at rest point up or down
//     (WeaponRest: the generated axis table matches the models, a lowered blade's tip stays off the ground), the living-idle
//     component is Home-only and gives the cached model its battle idle back.
//   - Titan: every shot kind (TitanShots) keeps the whole Titan and the heroes in frame, never shows the ground's far end or
//     the sky (frame top within FieldSee metres), keeps clear of the Titan's body, and the heroes read (screen height).
//     The battle code uses TitanShots for every cinematic camera and no longer looks up from the ground.
// `dotnet run -c Release -- homecine` runs only these and prints the shot table.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class HomeCineTests
{
    static readonly double[] Aspects = { 16.0 / 9, 2.17, 0.46 };

    public static void Run(Action<bool, string> check, bool print = false)
    {
        // v8's side-on frames (logged eyes from run 47558585865) looked past the end of the painted ridges: bare flat ground to a
        // hazy horizon and the cut end of the nearest ridge card, though every border ray met a wall. They are the edge now.
        {
            V3 E(double x, double y, double z) => new V3(x, y, z);
            var walk = new CamView { Eye = E(-25, 9.3, -4.3), Target = E(-25, 9.3, -4.3) + E(0.97, -0.17, 0.18) * 20, Fov = 30 };
            var slam = new CamView { Eye = E(22.2, 8.1, -2.2), Target = E(22.2, 8.1, -2.2) + E(-0.95, -0.2, 0.25) * 20, Fov = 30 };
            check(!TitanShots.BackdropClear(walk, 16.0 / 9) && !TitanShots.BackdropClear(slam, 16.0 / 9), "titan shots: a side-on frame that sees past the ridges' end (v8 walk home, hammer) is the arena's edge");
            var duel = new CamView { Eye = E(-4, 3.5, -10), Target = E(0, 4, 14), Fov = 48 };
            check(TitanShots.BackdropClear(duel, 16.0 / 9), "titan shots: a low shot from behind the team toward the far wall stays clear");
        }
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        Spots(check);
        Rest(check, root);
        Shots(check, print);
        Paths(check, print);
        Sources(check, root);
    }

    static void Spots(Action<bool, string> check)
    {
        var team = new[] { "ulfgar", "azura", "morwenna", "vaelith" };
        var s = HomeLayout.TeamSpots(team);
        double minGap = 9; for (int i = 1; i < s.Length; i++) minGap = Math.Min(minGap, s[i].x - s[i - 1].x);
        check(minGap >= 1.25, $"home team: neighbours at least 1.25 m apart (was 0.84 m in two staggered rows): {minGap:0.00} m");
        check(s.All(p => p.z >= HomeLayout.TeamFrontZ - 1e-9 && p.z <= HomeLayout.TeamFrontZ + HomeLayout.ArcBack + 1e-9), "home team: one row on a shallow arc (no hero stands behind another)");
        var wide = HomeLayout.TeamSpots(new[] { "nyssa", "gloam", "vorgrim", "crusk", "talvo" });
        check(wide.Last().x - wide.First().x <= Creatures.MaxLineupSpan + 1e-9, "home team: the row stays within the menu span");
        check(HomeLayout.TeamSpots(new[] { "aldric" })[0].x == 0, "home team: one hero stands in the middle");
    }

    static void Rest(Action<bool, string> check, string root)
    {
        // the generated table covers every HD model and matches its file (rerun weapon_rest.mjs after a model changes)
        string hd = root == null ? null : Path.Combine(root, "Tools~", "models", "heroes_hd");
        if (hd == null || !Directory.Exists(hd)) { bool ci = Environment.GetEnvironmentVariable("CI") == "true"; check(!ci, "weapon rest: heroes_hd not found here" + (ci ? "" : " (skipped)")); }
        else
        {
            var stale = new List<string>(); int n = 0;
            foreach (var f in Directory.GetFiles(hd, "SB_Hero_*_HD.glb"))
            {
                string id = Path.GetFileName(f).Substring(8); id = id.Substring(0, id.Length - 7); n++;
                if (!WeaponRest.Table.TryGetValue(id, out var e) || e.Bytes != new FileInfo(f).Length) stale.Add(id);
            }
            check(n > 0 && stale.Count == 0, $"weapon rest: WeaponRest.Generated.cs matches all {n} HD models (stale or missing: {string.Join(",", stale.Take(8))}; run node unity/Tools~/models/weapon_rest.mjs)");
        }
        bool unit = WeaponRest.Table.Values.All(e => e.Side == '-' || Math.Abs(Math.Sqrt(e.X * e.X + e.Y * e.Y + e.Z * e.Z) - 1) < 0.01);
        check(unit, "weapon rest: every axis is a unit vector");
        foreach (var id in new[] { "ulfgar", "azura", "aldric", "vaelith" })
            check(WeaponRest.TryGet(id, out var e) && e.Reach > 0.8, $"weapon rest: {id} has its long weapon measured");
        check(WeaponRest.Upright("azura", 1.69) && WeaponRest.Upright("ulfgar", 0.88), "weapon rest: Azura's spear and Ulfgar's axe stand upright");
        check(!WeaponRest.Upright("aldric", 1.14) && !WeaponRest.Upright("vaelith", 1.19), "weapon rest: blades are held low");
        // lowered tips stay off the ground for any reach and grip height
        double worst = 9;
        for (double reach = 0.4; reach <= 1.9; reach += 0.1)
            for (double hy = 0.6; hy <= 1.1; hy += 0.05)
            {
                var t = WeaponRest.Target(false, true, reach, hy);
                worst = Math.Min(worst, hy + reach * t.Y);
                check(Math.Abs(t.Length - 1) < 1e-9, "weapon rest: targets are unit vectors");
            }
        check(worst >= WeaponRest.TipClear - 1e-6, $"weapon rest: a lowered blade's tip stays {WeaponRest.TipClear} m off the ground (lowest {worst:0.000} m)");
        var up = WeaponRest.Target(true, true, 1.2, 0.9);
        check(up.Y > 0.98 && up.X > 0 && WeaponRest.Target(true, false, 1.2, 0.9).X < 0, "weapon rest: upright is near vertical, leaning out on the holding hand's side");
        var low = WeaponRest.Target(false, true, 0.7, 0.9);
        check(low.Y < -0.8 && low.Z > 0.3, "weapon rest: a short blade hangs down, tip a little forward");
    }

    static void Shots(Action<bool, string> check, bool print)
    {
        var titan = BattleLayout.TitanSlot(); double H = BattleLayout.TitanHead;
        var heroes = Enumerable.Range(0, 4).Select(i => BattleLayout.Slot(true, i, 4)).ToList();
        // the moves move the Titan: its place, at the team (leap landing), in front of a hero (hammer)
        var scenes = new List<(string name, V3 t)>
        {
            ("home", titan), ("landed", BattleLayout.TeamCentre), ("hammer", heroes[1] + (titan - heroes[1]).Normalized * TitanSpec.Current.Reach),
        };
        foreach (var asp in Aspects)
            foreach (var (name, t) in scenes)
                foreach (ShotKind k in Enum.GetValues(typeof(ShotKind)))
                    foreach (int side in new[] { 1, -1 })
                    {
                        var hs = k == ShotKind.Over ? new List<V3> { heroes[1] } : heroes;
                        var v = TitanShots.Solve(k, t, H, hs, asp, side);
                        var tp = TitanShots.TitanPoints(t, H);
                        var hp = (k == ShotKind.Close ? hs.OrderBy(h => (h - t).Length).Take(2) : hs).SelectMany(TitanShots.HeroPoints).ToList();
                        string tag = $"{k}{(side > 0 ? "+" : "-")} {name} {asp:0.00}";
                        check(TitanShots.Fits(v.Eye, v.Target, v.Fov, asp, tp.Concat(hp)), $"titan shots: {tag} keeps the Titan and the heroes in frame");
                        check(TitanShots.EdgeClear(v, asp), $"titan shots: {tag} never looks out of the arena (border rays leaving: {TitanShots.EdgeRays(v, asp)}, eye {v.Eye.Y:0.0} m)");
                        double elev = -BattleLayout.PitchOf(v.Eye, v.Target);
                        check(elev <= TitanShots.MaxElevation + 1e-6, $"titan shots: {tag} is no top-down view (looks down {elev:0.0} deg)");
                        double th = TitanShots.ScreenHeight(v, asp, tp), hh = hs.Select(h => TitanShots.ScreenHeight(v, asp, TitanShots.HeroPoints(h))).Average();
                        bool land = asp > 1;
                        if (land && k != ShotKind.Close) check(hh >= 0.10, $"titan shots: {tag} heroes read ({hh:0.000} of the screen height each)");
                        if (land) check(th >= 0.45, $"titan shots: {tag} the Titan fills {th:0.00} of the screen height");
                        if (name == "home") check(BattleLayout.TitanGap(v.Eye) >= BattleLayout.TitanClear, $"titan shots: {tag} keeps {BattleLayout.TitanClear} m clear of the Titan's body");
                        if (print) Console.WriteLine($"  {tag,-26} eye {v.Eye} fov {v.Fov:0} down {elev:0.0} titanH {th:0.00} heroH {hh:0.000}");
                    }
    }

    // Stage 15's art gate (2026-12-04): on Gale days the old Faultline Leap camera sat inside the Titan's arm (main's builds
    // ran on Flame days, so it never showed). The moves are the same for every element; what changes with the element is who
    // the Titan goes for. So each move's camera path is walked here as BattleController plays it, the Titan moving, for every
    // hero it can target and every screen shape, and the eye must stay TitanClear outside its body all the way.
    static double Ease(double x) { x = Math.Max(0, Math.Min(1, x)); return x * x * (3 - 2 * x); }
    static V3 Lerp(V3 a, V3 b, double k) => a + (b - a) * k;

    // the move paths at the classic ring and at the widest (a line-up of wide heroes grows it to MaxRing; the Titan fight in build
    // 69d6019b landed the leap 2.6 m nearer the camera than the classic ring put it)
    static void Paths(Action<bool, string> check, bool print)
    {
        double keep = BattleLayout.Ring;
        try { foreach (var ring in new[] { 1.0, BattleLayout.MaxRing }) { BattleLayout.Ring = ring; if (print) Console.WriteLine($"  ring {ring:0.0}"); PathsAt(check, print); } }
        finally { BattleLayout.Ring = keep; }
    }

    static void PathsAt(Action<bool, string> check, bool print)
    {
        var T0 = BattleLayout.TitanSlot(); double H = BattleLayout.TitanHead, clear = BattleLayout.TitanClear;
        var heroes = Enumerable.Range(0, 4).Select(i => BattleLayout.Slot(true, i, 4)).ToList();
        var team = BattleLayout.TeamCentre; team = new V3(team.X, T0.Y, team.Z);
        foreach (var asp in Aspects)
        {
            CamView S(ShotKind k, V3 t, int side, IList<V3> hs = null) => TitanShots.Solve(k, t, H, hs ?? heroes, asp, side);
            var worst = new Dictionary<string, double>();
            void At(string move, V3 eye, V3 feet) { double g = TitanShots.BodyGap(eye, feet, H); worst[move] = worst.TryGetValue(move, out var w) ? Math.Min(w, g) : g; }
            const int N = 40;
            // arrival: Duel -> Close at its place; Earthsplitter: Close(-1) -> Duel(-1); torrent: Duel(+1) -> Side(+1) -> Duel(-1)
            void Blend(string move, CamView a, CamView b, V3 feet) { for (int i = 0; i <= N; i++) At(move, Lerp(a.Eye, b.Eye, Ease(i / (double)N)), feet); }
            Blend("intro", S(ShotKind.Duel, T0, 1), S(ShotKind.Close, T0, 1), T0);
            Blend("finale", S(ShotKind.Close, T0, -1), S(ShotKind.Duel, T0, -1), T0);
            Blend("torrent", S(ShotKind.Duel, T0, 1), S(ShotKind.Side, T0, 1), T0);
            Blend("torrent", S(ShotKind.Side, T0, 1), S(ShotKind.Duel, T0, -1), T0);
            // Faultline Leap: Side(start) while it crouches and rises to the apex, then eased to Side(landing) as it falls
            const double apex = 12;
            V3 Arc(double k) => Lerp(T0, team, k) + new V3(0, 4 * apex * k * (1 - k), 0);
            // the eye is solved for the ground scene and stays; the aim follows the Titan up the arc and back (BattleController Aim)
            var lv = TitanShots.Solve(ShotKind.Side, T0, H, heroes, asp, 1, TitanShots.LeapRoom(T0, team, H), null, 1, TitanShots.LeapAims(T0, team, H, apex, heroes));
            var land = TitanShots.LandLook(team, H, heroes);
            V3 Aim(V3 p, double k) => TitanShots.LeapAim(lv.Target, land, p, T0.Y, H, apex, k);
            bool leapIn = true, leapEdge = true;
            for (int i = 0; i <= N; i++)
            {
                var p = Arc(i / (double)N); At("leap", lv.Eye, p);
                var aim = Aim(p, i / (double)N); var view = new CamView { Eye = lv.Eye, Target = aim, Fov = lv.Fov };
                var room = TitanShots.TitanPoints(p, H);   // the real-size body (calibrated from the build's bounds)
                leapIn &= room.All(q => { var s = BattleLayout.ProjectTo(view.Eye, view.Target, view.Fov, asp, q); return s != null && Math.Abs(s.Value.x) <= 1 && Math.Abs(s.Value.y) <= 1; });
                leapEdge &= TitanShots.EdgeClear(view, asp);
            }
            for (int i = 0; i <= N; i++) { double k = Ease(i / (double)N); At("leap", lv.Eye, Lerp(team, T0, k) + new V3(0, Math.Sin(k * Math.PI) * 3, 0)); }
            check(leapIn, $"titan paths: the leap at {asp:0.00} keeps the whole Titan in frame from take-off to landing (the aim follows it)");
            check(leapEdge, $"titan paths: the leap's following aim at {asp:0.00} never looks out of the arena");
            {
                // after touchdown the shot holds the landing: the landed Titan near the frame's middle, not at its edge (v8 frame 365)
                double lfov = TitanShots.LandFov(lv.Eye, land, team, H, heroes, asp, lv.Fov);
                var lview = new CamView { Eye = lv.Eye, Target = land, Fov = lfov };
                bool allHeroes = heroes.Select(hh => { var d = new V3(hh.X - team.X, 0, hh.Z - team.Z); return d.Length > 1e-6 ? hh + d * (TitanShots.LandShove / d.Length) : hh; }).All(hh => TitanShots.HeroPoints(hh).All(q => { var s4 = BattleLayout.ProjectTo(lview.Eye, lview.Target, lview.Fov, asp, q); return s4 != null && Math.Abs(s4.Value.x) <= 1 && Math.Abs(s4.Value.y) <= 1; }));
                check(allHeroes && TitanShots.EdgeClear(lview, asp), $"titan paths: the leap's landing at {asp:0.00} shows the Titan and all {heroes.Count} heroes (lens {lv.Fov:0} -> {lfov:0}) inside the arena (v11 showed 2 of 4)");
                var xs = TitanShots.TitanPoints(team, H).Select(q => BattleLayout.ProjectTo(lview.Eye, lview.Target, lview.Fov, asp, q)).ToList();
                bool inF = xs.All(q => q != null && Math.Abs(q.Value.x) <= 1 && Math.Abs(q.Value.y) <= 1);
                double cx = inF ? (xs.Min(q => q.Value.x) + xs.Max(q => q.Value.x)) / 2 : 9;
                check(inF && Math.Abs(cx) <= 0.35 && TitanShots.EdgeClear(lview, asp), $"titan paths: the leap's landing at {asp:0.00} holds the landed Titan whole near the frame's middle (centre x {cx:0.00}) inside the arena");
                // the hop home (TitanHopHome): the aim eases from the landing look back to the take-off look; whole Titan, inside the arena
                bool hopIn = true, hopEdge = true;
                for (int i = 0; i <= N; i++)
                {
                    double k = Ease(i / (double)N); var p = Lerp(team, T0, k) + new V3(0, Math.Sin(k * Math.PI) * 3, 0);
                    var hv = new CamView { Eye = lv.Eye, Target = Lerp(land, lv.Target, k) + new V3(0, Math.Sin(k * Math.PI) * TitanShots.HopUp * TitanShots.HopFollow, 0), Fov = lfov };
                    hopIn &= TitanShots.TitanPoints(p, H).All(q => { var s3 = BattleLayout.ProjectTo(hv.Eye, hv.Target, hv.Fov, asp, q); return s3 != null && Math.Abs(s3.Value.x) <= 1 && Math.Abs(s3.Value.y) <= 1; });
                    hopEdge &= TitanShots.EdgeClear(hv, asp);
                }
                check(hopIn && hopEdge, $"titan paths: the hop home after the leap at {asp:0.00} keeps the whole Titan in frame inside the arena (v10 held the landing look and lost it at the right edge)");
            }
            double lth = TitanShots.ScreenHeight(lv, asp, TitanShots.TitanPoints(T0, H)), lhh = heroes.Select(h => TitanShots.ScreenHeight(lv, asp, TitanShots.HeroPoints(h))).Average();
            if (asp > 1) check(lth >= 0.35 && lhh >= 0.10, $"titan paths: the leap's ground shot at {asp:0.00} reads (Titan {lth:0.00}, heroes {lhh:0.000} of the screen height)");
            if (print) Console.WriteLine($"  leap shot {asp:0.00} eye {lv.Eye} titanH {lth:0.00} heroH {lhh:0.000}");
            // Bedrock Hammer, at each hero: the walk (Side start -> Side stop, the Titan between), Over that hero, then Duel
            foreach (var tp in heroes)
            {
                var dir = new V3(T0.X - tp.X, 0, T0.Z - tp.Z).Normalized; var dest = tp + dir * TitanSpec.Current.Reach;
                var wA = TitanShots.Solve(ShotKind.Side, T0, H, heroes, asp, 1, new List<V3> { dest });   // one held shot over the whole walk
                bool walkClear = TitanShots.EdgeClear(wA, asp), walkWhole = true;
                for (int i = 0; i <= N; i++)
                {
                    double k = Ease(i / (double)N); var p = Lerp(T0, dest, k); At("fists", wA.Eye, p);
                    walkWhole &= TitanShots.TitanPoints(p, H).All(q => { var s2 = BattleLayout.ProjectTo(wA.Eye, wA.Target, wA.Fov, asp, q); return s2 != null && Math.Abs(s2.Value.x) <= 1 && Math.Abs(s2.Value.y) <= 1; });
                }
                check(walkClear && walkWhole, $"titan paths: the knuckle-walk at {asp:0.00} is one held side-on shot inside the arena with the whole Titan in frame (v9's eased pair swung past the ridges)");
                var side = new V3(0, 1, 0).Cross(dir).Normalized;
                int outward = side.Dot(tp - BattleLayout.TeamCentre) >= 0 ? 1 : -1;
                // the slam, side-on, holding the Titan bent toward its target (SlamLean)
                var lean = dest - dir * (H * TitanShots.SlamLean);
                var slam = TitanShots.Solve(ShotKind.Side, dest, H, new List<V3> { tp }, asp, outward, new List<V3> { lean, TitanShots.FistsTop(dest, H) });
                Blend("fists", slam, slam, dest);   // the aftermath holds the slam shot
                // the walk home under the held shot easing to a Duel of the Titan at home (same side), the whole Titan in frame
                var duelHome = S(ShotKind.Duel, T0, outward); bool walkIn = true;
                for (int i = 0; i <= N; i++)
                {
                    double k = Ease(i / (double)N); var p = Lerp(dest, T0, k);
                    var view = new CamView { Eye = Lerp(slam.Eye, duelHome.Eye, k), Target = Lerp(slam.Target, duelHome.Target, k), Fov = slam.Fov + (duelHome.Fov - slam.Fov) * k };
                    At("fists", view.Eye, p);
                    walkIn &= TitanShots.TitanPoints(p, H).All(q => { var s2 = BattleLayout.ProjectTo(view.Eye, view.Target, view.Fov, asp, q); return s2 != null && Math.Abs(s2.Value.x) <= 1 && Math.Abs(s2.Value.y) <= 1; });
                }
                check(walkIn, $"titan paths: the walk home after the slam at {asp:0.00} keeps the whole Titan in frame (the held shot eases to a Duel of its home)");
                At("fists", slam.Eye, lean);
                { var ed = slam.Eye - dest; ed = new V3(ed.X, 0, ed.Z).Normalized; double side_on = Math.Acos(Math.Abs(ed.Dot(dir))) * 180 / Math.PI;
                  check(side_on >= 45, $"titan paths: the slam at {asp:0.00} stays side-on to the blow ({side_on:0} degrees off its line; from behind the victim the Titan bends into the lens)");
                  if (print) Console.WriteLine($"  slam {asp:0.00} side-on {side_on:0} deg, looks down {-BattleLayout.PitchOf(slam.Eye, slam.Target):0}"); }
                check(TitanShots.EdgeClear(slam, asp), $"titan paths: the slam shot at {asp:0.00} never looks out of the arena");
            }
            // the walk home after the hammer (TitanWalkHome) under the battle camera: every Titan-fight view, from in front of
            // each hero to its place (the leap's hop home stays under the leap's own shot)
            foreach (var c in BattleLayout.TitanCycle)
            {
                var v = BattleLayout.View(c.Key, asp, true);
                // the battle views keep their own rule for the Titan at home (BattleLayout.TitanGap): the walk never comes closer
                double atHome = Math.Min(clear, TitanShots.BodyGap(v.Eye, T0, H)), walk = 99;
                foreach (var tp in heroes)
                {
                    var d = tp + new V3(T0.X - tp.X, 0, T0.Z - tp.Z).Normalized * TitanSpec.Current.Reach;
                    for (int i = 0; i <= N; i++) walk = Math.Min(walk, TitanShots.BodyGap(v.Eye, Lerp(d, T0, i / (double)N), H));
                }
                check(walk >= atHome - 1e-6, $"titan paths: the walk home at {asp:0.00} under the {c.Key} view never comes closer than {atHome:0.00} m (closest {walk:0.00} m)");
            }
            foreach (var kv in worst)
            {
                check(kv.Value >= clear, $"titan paths: {kv.Key} at {asp:0.00} keeps the camera {clear} m outside the Titan's body all the way (closest {kv.Value:0.00} m)");
                if (print) Console.WriteLine($"  path {kv.Key,-8} {asp:0.00} closest {kv.Value:0.00} m");
            }
        }
    }

    static void Sources(Action<bool, string> check, string root)
    {
        if (root == null) { check(false, "home/cine sources: Assets not found"); return; }
        string Read(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string app = Read("App.cs"), life = Read("HomeLife.cs"), bc = Read("BattleController.cs"), cam = Read("App.TeamCamera.cs");
        check(app.Contains("if (team && Screen == ScreenId.Home) HomeLife.Attach(v);"), "home life: attached to the Home team only (battle views never get it)");
        check(life.Contains("void OnDestroy() { if (_m != null) _m.IdleOverride = null; }"), "home life: the cached model gets its battle idle back when the Home view goes");
        check(cam.Contains("HomeLayout.TeamSpots(ids)"), "home team: the lineup stands on TeamSpots");
        check(cam.Contains("public bool HomeTap(int i)") && cam.Contains("life.ShowOff()"), "home team: a tap shows the hero off");
        // every Titan cinematic camera comes from TitanShots: no hand-placed low eyes left
        foreach (var m in new[] { "IEnumerator TitanIntro()", "IEnumerator Earthsplitter(", "IEnumerator FaultlineLeap(", "IEnumerator BedrockHammer(", "IEnumerator HeartfireTorrent(" })
        {
            int a = bc.IndexOf(m); int b = a < 0 ? -1 : bc.IndexOf("\n        IEnumerator ", a + m.Length);
            string body = a < 0 ? "" : bc.Substring(a, (b < 0 ? bc.Length : b) - a);
            check(body.Contains("Shot(ShotKind.") || body.Contains("LeapShot("), $"titan shots: {m.Replace("IEnumerator ", "").Replace("(", "")} frames with TitanShots");
            check(!body.Contains("72f") && !body.Contains("TitanIntroKeys"), $"titan shots: {m.Replace("IEnumerator ", "").Replace("(", "")} has no low wide-lens or crane eye left");
        }
    }
}
