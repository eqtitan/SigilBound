// Battle visuals from the art review (M1-M3; PMO P2-9, P2-10): the line-up stays inside the rune circle for every
// team size and width (and the ring grows with it), damage numbers float above the head tags without piling up or
// leaving the screen, skill pillars stay translucent and short on their targets, cast circles match the caster,
// and the Hollow enemies' outline is a constant red line that reads on every biome.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class BattleVisualsTests
{
    public static void Run(Action<bool, string> check)
    {
        try { Layout(check); }
        finally { BattleLayout.Ring = 1; }
        Numbers(check);
        Effects(check);
        Hollow(check);
        Sources(check);
    }

    // ---------- M1: units inside the ring ----------
    static void Layout(Action<bool, string> check)
    {
        // Widths: normal heroes, the wide humanoids (Creatures.WideHeroes), creatures (SlotWidth) and a creature boss.
        var kinds = new[] { 1.0 }.Concat(Creatures.WideHeroes.Values).Concat(Creatures.Table.Values.Select(c => c.SlotWidth))
                    .Concat(Creatures.Table.Values.Select(c => c.SlotWidth * BattleLayout.BossWidth)).Concat(new[] { BattleLayout.BossWidth }).Distinct().ToList();
        double widest = kinds.Max();
        int cases = 0, bad = 0, squeezed = 0; string firstBad = null;
        double maxRing = 1;
        for (int na = 1; na <= 5; na++)
            for (int ne = 1; ne <= 5; ne++)
                foreach (var wa in kinds)
                    foreach (var we in kinds)
                        foreach (int mode in new[] { 0, 1, 2 }) // 0: everyone this width, 1: one in the middle, 2: alternating
                        {
                            List<double> Row(int n, double w) => Enumerable.Range(0, n).Select(i => mode == 0 ? w : mode == 1 ? (i == n / 2 ? w : 1.0) : (i % 2 == 0 ? w : 1.0)).ToList();
                            var allies = Row(na, wa); var foes = Row(ne, we);
                            double maxW = Math.Max(allies.Max(), foes.Max());
                            BattleLayout.Ring = BattleLayout.RingScale(allies, foes);
                            maxRing = Math.Max(maxRing, BattleLayout.Ring);
                            var pa = Enumerable.Range(0, na).Select(i => BattleLayout.Slot(true, i, allies, maxW)).ToList();
                            var pe = Enumerable.Range(0, ne).Select(i => BattleLayout.Slot(false, i, foes, maxW)).ToList();
                            cases++;
                            string why = null;
                            for (int i = 0; i < na && why == null; i++) if (!BattleLayout.InsideRim(pa[i], BattleLayout.FootR * allies[i])) why = $"ally {i} off the ring";
                            for (int i = 0; i < ne && why == null; i++) if (!BattleLayout.InsideRim(pe[i], BattleLayout.FootR * foes[i])) why = $"enemy {i} off the ring";
                            if (why == null && (pa.Any(p => p.Z >= BattleLayout.RimCz) || pe.Any(p => p.Z <= BattleLayout.RimCz))) why = "rows cross the middle";
                            // No two footprints overlap (within a row, or an ally and an enemy at the sides).
                            var all = pa.Select((p, i) => (p, r: BattleLayout.FootR * allies[i])).Concat(pe.Select((p, i) => (p, r: BattleLayout.FootR * foes[i]))).ToList();
                            for (int i = 0; i < all.Count && why == null; i++)
                                for (int j = i + 1; j < all.Count && why == null; j++)
                                    if ((all[i].p - all[j].p).Length < all[i].r + all[j].r) why = $"footprints {i} and {j} overlap";
                            // Rows centred.
                            if (why == null && (Math.Abs(pa.First().X + pa.Last().X) > 1e-6 && mode == 0)) why = "allies not centred";
                            if (why != null) { bad++; firstBad ??= $"{na}v{ne} widths {wa:0.##}/{we:0.##} mode {mode}: {why} (ring {BattleLayout.Ring:0.###})"; }
                            if (BattleLayout.Ring >= BattleLayout.MaxRing - 1e-9 && Math.Max(BattleLayout.RowLength(allies), BattleLayout.RowLength(foes)) > 0) squeezed++;
                        }
        check(bad == 0, $"line-up inside the rune circle: every footprint in, rows apart, no overlaps ({cases - bad}/{cases} team sizes 1-5 x widths {string.Join("/", kinds.Select(k => k.ToString("0.##")))}){(firstBad != null ? " first: " + firstBad : "")}");

        // The classic battle (4 heroes v 3 Hollow) grows the ring to hold a 2.8 m row (owner pick B, 2026-11-29: about
        // 1.33x); 3 v 3 needs less; a wide line-up grows it more; it never shrinks.
        BattleLayout.Ring = BattleLayout.RingScale(4, 3);
        double k3 = BattleLayout.RingScale(3, 3);
        check(BattleLayout.Ring > 1.2 && BattleLayout.Ring < BattleLayout.MaxRing && k3 < BattleLayout.Ring, $"4 v 3 normal heroes grow the ring to fit the 2.8 m row, under the cap (scale {BattleLayout.Ring:0.###}, 3 v 3 {k3:0.###})");
        var wide = new List<double> { Creatures.WideHeroes["vorgrim"], Creatures.WideHeroes["nyssa"], Creatures.WideHeroes["crusk"], Creatures.WideHeroes["hartwin"] };
        double kw = BattleLayout.RingScale(wide, new List<double> { 1, 1, 1 });
        check(kw > 1.0001 && kw <= BattleLayout.MaxRing, $"a wide line-up (Vorgrim, Nyssa, Crusk, Hartwin) grows the ring (scale {kw:0.###})");
        check(BattleLayout.RingScale(new List<double>(), new List<double>()) == 1 && maxRing <= BattleLayout.MaxRing + 1e-9, $"the ring never shrinks below the classic size or grows past {BattleLayout.MaxRing} (largest {maxRing:0.###})");

        // The ring is the camera's frame too: a bigger ring pulls the camera back so it still fits.
        BattleLayout.Ring = 1; var cam = BattleLayout.Camera(BattleLayout.DefaultCamera);
        double d1 = BattleLayout.FitDistance(cam, 2.17, false);
        BattleLayout.Ring = kw; double d2 = BattleLayout.FitDistance(cam, 2.17, false);
        var eye = BattleLayout.CameraPosition(cam, d2);
        bool inFrame = Enumerable.Range(0, 4).All(i =>
        {
            var p = BattleLayout.Slot(true, i, wide, wide.Max());
            var q = BattleLayout.Project(eye, BattleLayout.FovFor(2.17), 2.17, p + new V3(0, 2.0, 0), false, cam);
            return q != null && Math.Abs(q.Value.x) <= 0.95 && Math.Abs(q.Value.y) <= 0.84;
        });
        check(d2 > d1 && inFrame, $"the camera fits the grown ring ({d1:0.0} m -> {d2:0.0} m) with every hero's head in frame");
        BattleLayout.Ring = 1;
        // The Titan still stands behind the far rim.
        check(Math.Abs(BattleLayout.TitanSlot().Z - (BattleLayout.RimCz + BattleLayout.RimRz + BattleLayout.TitanBack)) < 1e-9, "the Titan stands behind the far rim, as before");
    }

    // ---------- M3: damage numbers ----------
    static void Numbers(Action<bool, string> check)
    {
        var rng = new Random(5);
        bool allOk = true; string bad = null; int cases = 0;
        foreach (var (w, h) in new[] { (2340.0, 1080.0), (1080.0, 2340.0), (1920.0, 1080.0) })
        {
            double ui = Math.Min(w, h) / 1080.0, numH = 34 * ui, top = h * 0.12;
            // Anchors: middle, the corners and the edges (a unit at the side of the screen, the far row near the top).
            var anchors = new[] { (w / 2, h / 2), (8.0, h / 2), (w - 4, h / 2), (w / 2, h - 10), (w / 2, 5.0), (w - 3, h - 3) };
            foreach (var (ax, ay) in anchors)
                foreach (int burst in new[] { 1, 3, 6 })
                    foreach (bool reduce in new[] { false, true })
                    {
                        double rise = reduce ? 0 : NumberLayout.Rise * numH;
                        var live = new List<NumBox>();
                        for (int k = 0; k < burst; k++)
                        {
                            string text = k % 2 == 0 ? "CRIT 12,463" : "2,463";
                            double hh = numH * (k % 2 == 0 ? 1.3 : 1) + (k % 3 == 0 ? Math.Max(numH * 0.62, 20 * ui) : 0); // some carry a WEAK! line
                            live.Add(NumberLayout.Place(ax, ay, NumberLayout.Width(text, hh), hh, live, w, h, top, rise, rng.NextDouble() * 2 - 1));
                        }
                        cases++;
                        if (!NumberLayout.Clear(live, w, h, top, rise)) { allOk = false; bad ??= $"{w}x{h} anchor ({ax:0},{ay:0}) x{burst} rise {rise:0}: " + string.Join(" ", live.Select(b => $"[{b.X:0},{b.Y:0} {b.W:0}x{b.H:0}]")); }
                    }
        }
        check(allOk, $"damage numbers: up to 6 at once never overlap and stay on screen for their whole rise ({cases} cases){(bad != null ? " first bad: " + bad : "")}");
        // Above the tag, not on the body: a lone number starts above its anchor (the tag point over the head).
        var one = NumberLayout.Place(1000, 500, 120, 34, null, 2340, 1080, 130, 37, 0);
        check(one.Y - one.H / 2 > 500 && Math.Abs(one.X - 1000) < 1e-9, $"a number starts above its unit's head tag (bottom edge {one.Y - one.H / 2:0} px > tag 500 px)");
        // A small random spread, so repeated hits don't print in one spot.
        var l = NumberLayout.Place(1000, 500, 120, 34, null, 2340, 1080, 130, 37, -1); var r = NumberLayout.Place(1000, 500, 120, 34, null, 2340, 1080, 130, 37, 1);
        check(r.X - l.X > 30 && r.X - l.X < 34 * NumberLayout.Spread * 2 + 1e-9, $"numbers spread a little sideways ({r.X - l.X:0} px across)");
        // Two numbers on one row keep a word gap sideways (stage 5 gates, build 500: Ground Pound printed "385" and "336" as "385336").
        var a1 = NumberLayout.Place(1000, 500, 120, 34, null, 2340, 1080, 130, 37, 0);
        var a2 = NumberLayout.Place(1130, 500, 120, 34, new List<NumBox> { a1 }, 2340, 1080, 130, 37, 0);
        double gx = Math.Abs(a2.X - a1.X) - (a1.W + a2.W) / 2, gy = Math.Abs(a2.Y - a1.Y) - (a1.H + a2.H) / 2;
        check(gx >= NumberLayout.GapX * 34 - 1e-9 || gy >= 0, $"numbers side by side keep a sideways gap of half their height or move to another row (gap {gx:0} px, rows {gy:0} px)");
        Plates(check);
    }

    // ---------- PLAN step 137: numbers off the plates, plates off each other, at the PHONE's UI scale (L083) ----------
    // Phones lay the HUD out 480 units tall (desktop 600), so the plate floor (HUD band + chip + tag, top + 192 units)
    // sits at 40% of the screen: the far row is pinned there and its plates used to stack (phone-landscape combat-ui,
    // run 46507457102). These cases rebuild that: phone screens, RefH 480, four plates whose heads project above the floor.
    static void Plates(Action<bool, string> check)
    {
        int bad = 0, cases = 0; string first = null;
        foreach (var (sw, sh) in new[] { (1600.0, 720.0), (2340.0, 1080.0), (720.0, 1600.0), (1920.0, 1080.0) })
        {
            bool landscape = sw > sh;
            float scale = (float)(landscape ? sh / 480 : sw / 390), W = (float)(sw / scale), floor = 192 - 30;   // units
            foreach (float nameW in new[] { 96f, 118f, 140f })   // "Hollow Kettle" at 12 units is ~105 + icon; Large text wider
                foreach (int n in new[] { 2, 3, 4 })
                    foreach (float spread in new[] { 40f, 70f, 100f })
                    {
                        cases++;
                        var plates = new List<PlateBox>();
                        float cx = W / 2 - spread * (n - 1) / 2;
                        for (int i = 0; i < n; i++) plates.Add(new PlateBox(cx + i * spread - nameW / 2, floor - 10 + (i % 2) * 6, nameW, 30));
                        PlateLayout.Resolve(plates, floor, 4, W - 4);
                        bool inside = plates.All(p => p.X >= 4 - 1e-3 && p.X + p.W <= W - 4 + 1e-3 && p.Y >= floor - 1e-3);
                        if (PlateLayout.Overlapping(plates) > 0 || !inside) { bad++; first ??= $"{sw}x{sh} {n} plates {nameW} wide {spread} apart: " + string.Join(" ", plates.Select(p => $"[{p.X:0},{p.Y:0} {p.W:0}]")); }
                    }
        }
        check(bad == 0, $"plates: at the phone UI scale, crowded far-row plates never overlap and stay on screen ({cases} cases){(first != null ? " first bad: " + first : "")}");

        // The old rule (move up 28 at most 8 times, then pin at the floor) left the pinned row overlapping.
        {
            var old = new List<PlateBox> { new PlateBox(500, 162, 118, 30), new PlateBox(560, 162, 118, 30) };
            var keep = new List<PlateBox>(old);
            for (int i = 1; i < old.Count; i++) { var p = old[i]; for (int g = 0; g < 8 && p.Overlaps(old[0]); g++) p.Y -= 28; p.Y = Math.Max(162, p.Y); old[i] = p; }
            PlateLayout.Resolve(keep, 162, 4, 1060);
            check(PlateLayout.Overlapping(old) == 1 && PlateLayout.Overlapping(keep) == 0 && keep[1].Y == 162,
                "plates: two plates pinned at the floor overlap under the old rule and sit side by side under the new one");
        }

        // Numbers never start on a plate: plates as obstacles, bursts of numbers anchored at each plate's head point.
        var rng = new Random(11); int nb = 0, nc = 0;
        foreach (var (sw, sh) in new[] { (1600.0, 720.0), (720.0, 1600.0), (2340.0, 1080.0) })
        {
            double scale = sw > sh ? sh / 480 : sw / 390, numH = 34 * scale * 0.7, top = sh * 0.12;
            var platesPx = new List<NumBox>();
            for (int i = 0; i < 4; i++)
            {
                double cx = sw * (0.3 + 0.13 * i), cyDown = sh * (0.42 + (i % 2) * 0.05);   // plate centre, y down
                platesPx.Add(new NumBox(cx, sh - cyDown, 120 * scale, 79 * scale));        // chip + tag + status row, y up
            }
            foreach (var pl in platesPx)
                foreach (int burst in new[] { 1, 3, 5 })
                {
                    nc++;
                    var live = new List<NumBox>();
                    for (int k = 0; k < burst; k++)
                        live.Add(NumberLayout.Place(pl.X, pl.Y + pl.H / 2 - 26 * scale, NumberLayout.Width("Regen", numH), numH, live, sw, sh, top, NumberLayout.Rise * numH, rng.NextDouble() * 2 - 1, platesPx));
                    if (NumberLayout.OnPlates(live, platesPx) > 0) nb++;
                }
        }
        check(nb == 0, $"numbers: never start on a name plate at phone scale ({nc} bursts, {nb} with a number on a plate)");
        var plain = NumberLayout.Place(800, 400, 100, 30, null, 1600, 720, 86, 30, 0);
        var onPlate = new List<NumBox> { new NumBox(plain.X, plain.Y, 160, 60) };
        var moved = NumberLayout.Place(800, 400, 100, 30, null, 1600, 720, 86, 30, 0, onPlate);
        check(plain.Overlaps(onPlate[0]) && !moved.Overlaps(onPlate[0]), "numbers: a number whose spot is on a plate moves off it (and without plates nothing changes)");
    }

    // ---------- M3: pillars and cast circles ----------
    static void Effects(Action<bool, string> check)
    {
        bool cap = Enumerable.Range(0, 4).All(t => BattleFx.PillarOpacity(t) >= 0.35 && BattleFx.PillarOpacity(t) <= 0.6);
        check(cap && BattleFx.PillarCore <= 0.2, $"skill pillars are translucent: edge at most 60% (Low..Ultra {string.Join("/", Enumerable.Range(0, 4).Select(t => BattleFx.PillarOpacity(t).ToString("0.00")))}), only {BattleFx.PillarCore:0.00} of that across the unit");
        check(BattleFx.LifeOnTarget(1.5) <= 0.75 && BattleFx.LifeOnTarget(0.4) == 0.4 && BattleFx.FadeTop >= 0.4, "pillars on a unit last at most 0.75 s and fade out over their top part");
        // A cast circle matches the caster's floor disc (1.1 m x scale x width), not a 2.6 m stamp.
        double foot = BattleFx.Footprint(1, 1), big = BattleFx.Footprint(BattleLayout.BossWidth, 1.35);
        check(Math.Abs(foot - BattleFx.AuraDiameter) < 1e-9 && BattleFx.CircleRune * foot <= 1.25 && BattleFx.CircleGlow * foot < 1.5 && big > foot * 1.5,
            $"cast circles fit the caster: {BattleFx.CircleRune * foot:0.00} m rune / {BattleFx.CircleGlow * foot:0.00} m glow for a hero (was 2.0 / 2.6 m), {BattleFx.CircleRune * big:0.00} m for a creature boss");
    }

    // ---------- M2: Hollow outline ----------
    static void Hollow(Action<bool, string> check)
    {
        bool widths = Enumerable.Range(0, 4).All(t => BattleFx.OutlinePx(t) >= 1.5 && BattleFx.OutlinePx(t) <= 3.5) && BattleFx.OutlinePx(0) <= BattleFx.OutlinePx(3);
        check(widths && Math.Abs(BattleFx.OutlineWidth(2, 2160) - 2 * BattleFx.OutlinePx(2)) < 1e-9, "Hollow outline: 1.5-3.5 px at 1080p on every tier (Low included), scaled with the screen");
        // The red line against every biome's ground (Scenery themes' grass x the ground albedo 0.46; sRGB -> linear).
        string[] grounds = { "#4f6a2a", "#c2a87e", "#94503a", "#3a5630", "#58652f", "#557636", "#a39c8c", "#5e4e6c", "#2c4846", "#665834",
                             "#8a8070", "#1e2a20", "#56584a", "#3a3230", "#4a5052", "#b8aa8a", "#5a6260", "#3a3436" };
        var fails = grounds.Where(hex => !BattleFx.RedReads(Lin(hex, 0.46))).ToList();
        check(fails.Count == 0, $"the Hollow red reads against all {grounds.Length} biome grounds{(fails.Count > 0 ? " (not: " + string.Join(", ", fails) + ")" : "")}");
        check(Enumerable.Range(0, 4).All(t => BattleFx.OutlineGain(t) * BattleFx.HollowRed[0] <= 1.0) && BattleFx.HollowRed[1] < 0.1 && BattleFx.OutlinePx(2) <= 2.6, "the outline is a plain deep red on every tier (no bloom: it washed the line to a pink wireframe at night) and at most 2.6 px on High");
        // Solid dark copies (store frames 2026-12-05: pale-armoured Hollows read as pink holograms). A white albedo
        // through the shader's _Hollow switch (half desaturated, halfway to #2e1f33) and the violet _Tint must end clearly
        // dark, and the red rim (which the night edge glow reuses) must stay dim; the outline carries the red.
        double G(double v) => Math.Pow(v, 2.2);
        var tint = Lin(BattleFx.HollowTintHex, 1).Select(c => G(1 - BattleFx.HollowTint + BattleFx.HollowTint * Math.Pow(c, 1 / 2.2))).ToArray();
        double[] violet = { 0.180, 0.122, 0.2 };
        var body = Enumerable.Range(0, 3).Select(i => G((1.0 + violet[i]) * 0.5) * tint[i]).ToArray();
        double luma = BattleFx.Luma(body[0], body[1], body[2]);
        check(luma < 0.12 && BattleFx.HollowRimGain <= 0.8 && BattleFx.HollowRimHex != "#ff3355", $"Hollow bodies are dark even on white armour (linear luma {luma:0.000}, under 0.12) with a cool grey-violet rim (x{BattleFx.HollowRimGain}), not red");
    }
    static double[] Lin(string hex, double k)
    {
        double C(int i) { double v = Convert.ToInt32(hex.Substring(1 + i * 2, 2), 16) / 255.0; return Math.Pow(v, 2.2) * k; }
        return new[] { C(0), C(1), C(2) };
    }

    // ---------- the shaders and their wiring ----------
    static void Sources(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "battle visuals: client sources not found here (skipped)"); return; }
        root = Path.Combine(root, "Assets", "Sigilbound");
        string Read(string rel) { var p = Path.Combine(root, rel); return File.Exists(p) ? File.ReadAllText(p) : ""; }
        var pillar = Read("Client/Shaders/SigilFxPillar.shader"); var outline = Read("Client/Shaders/SigilHollowOutline.shader");
        check(pillar.Contains("Blend One One") && pillar.Contains("ZWrite Off") && pillar.Contains("_Opacity") && pillar.Contains("pow(saturate(1.0 - facing)") && !pillar.Contains("multi_compile _"),
            "FxPillar shader: additive, no depth write, opacity cap and fresnel falloff, no keyword variants");
        check(outline.Contains("Cull Front") && outline.Contains("_ScreenParams") && !outline.Contains("TEXTURE2D"), "HollowOutline shader: inverted hull, constant pixel width, no textures");
        check(outline.Contains("* _Push") && outline.Contains("TransformWorldToHClip"), "HollowOutline shader: the hull is pushed back from the camera, so it outlines the silhouette only (inner creases drew a red wireframe at night)");
        var kit = Read("Client/KitAssembler.cs");
        check(kit.Contains("_hollow && m.Finish != KitFinish.Glow") && Read("Client/HeroModels.cs").Contains("rim, hollow);"), "Hollow gear (gowns, capes, shields) takes the same dark tint as the bodies (at a weaker mix they stayed mauve)");
        var urp = Read("Editor/UrpSetup.cs");
        check(urp.Contains("\"Sigilbound/FxPillar\"") && urp.Contains("\"Sigilbound/HollowOutline\""), "both shaders are in Always Included Shaders (found by name at runtime)");
        var hm = Read("Client/HeroModels.cs"); var rig = Read("Client/HeroRig.cs");
        check(hm.Contains("mat.SetColor(\"_Tint\", Color.Lerp(Color.white, Palette.Hex(BattleFx.HollowTintHex)") && hm.Contains("BattleFx.HollowRimGain") && rig.Contains("BattleFx.HollowTintHex") && rig.Contains("BattleFx.HollowRimGain"),
            "Hollow copies: high-detail and older models both get the dark violet tint and the dim rim");
        var painted = Read("Client/Shaders/SigilCharacterPainted.shader"); var hl = Read("Client/HollowLook.cs");
        check(painted.Contains("SV_IsFrontFace") && painted.Contains("if (_Hollow > 0.5 && (!front || dot(n0, GetWorldSpaceNormalizeViewDir(i.positionWS)) < 0)) n0 = -n0;") && hl.Contains("BattleFx.OutlineMinPx") && BattleFx.OutlineMinPx >= 2,
            "Hollow copies: back faces of two-sided capes shade with flipped normals (the rim lit them pale), and the outline is never under 2 render-target pixels (it broke into dots on Low)");
        var sc2 = Read("Client/Shaders/SigilCharacter.shader"); var cl = Read("Client/CharacterLook.cs");
        check(sc2.Contains("if (_BackFlip > 0.5 && (!front || dot(n, v) < 0)) n = -n;") && cl.Contains("m.SetFloat(\"_BackFlip\", 1f)") && hm.Contains("HollowBaked(id, bk.mat)"),
            "Hollow copies on the older and baked models: back faces of capes and shields shade with flipped normals (opt-in, heroes unchanged), and baked heroes get the dark tint too");
        check(kit.Contains("_hollow && m.Finish == KitFinish.Glow"), "Hollow kit glow pieces (wings, spectral cloth) are a dark violet sheet or a dim red glow, not the pale pink-lavender unlit sheet");
        check(sc2.Contains("* (1.0 - 0.7 * _BackFlip)") && painted.Contains("* (1.0 - 0.7 * step(0.5, _Hollow))"), "Hollow copies take a third of the night edge glow (at full strength it lit capes seen edge-on pale from top to bottom)");
        var fx = Read("Client/SkillFx.cs");
        check(!fx.Contains("Take(_walls, PrimitiveType.Cylinder, \"Wall\", _add)") && fx.Contains("LifeOnTarget"), "SkillFx walls use the open tube and FxPillar (no capped opaque cylinders) and short lives on targets");
        var vfx = Read("Client/Vfx.cs");
        check(vfx.Contains("NumberLayout.Place") && vfx.Contains("Access.ReduceMotion"), "Vfx numbers use NumberLayout and respect Reduce motion");
    }
}
