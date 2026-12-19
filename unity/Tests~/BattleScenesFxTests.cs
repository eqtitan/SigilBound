// Battle scenes review, effects E1-E5 (branch claude/battle-effects). The look numbers live in Core BattleFx and
// NumberLayout so they are checked here; the client files that use them are read as source.
//   E1 Hollow bodies: pale albedo bends down before the violet pull (white dresses read as a light pink wash).
//   E2 ground circles: see-through middle, a soft band, soft edge (were solid plates with white-hot centres).
//   E3 dark effect smoke: a glowing element core, the dark only a faint rim (was a black smudge behind targets).
//   E4 the Titan: seams ramp ember -> element colour -> a paler middle (clipped to flat white), a chest core that keeps its hue,
//      a forked glowing storm bolt with a flash where it lands (was one thin grey line).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Sigilbound.Core;

static class BattleScenesFxTests
{
    public static void Run(Action<bool, string> check)
    {
        Pools(check);
        Murk(check);
        Seams(check);
        Hollow(check);
        Ground(check);
        Sources(check);
    }

    // Round 4: every additive decal laid on the ground is drawn through its grounded copy; each one's middle (inside
    // GroundInner of its radius) stays at most GroundCentreMax alpha, so none is a solid plate.
    static void Ground(Action<bool, string> check)
    {
        bool mask = true;
        for (double d = 0; d < BattleFx.GroundInner; d += 0.01) if (BattleFx.GroundMask(d) > BattleFx.GroundCentreMax) mask = false;
        check(mask && BattleFx.GroundMask(0.85) >= 0.999, "E2 ground mask: see-through middle (at most 0.25 inside 0.3 of the radius), full strength at the rim");
#if SB_FXTEX
        const int n = 64;
        var solid = new List<string>();
        foreach (var gs in Sigilbound.Client.FxTextures.GroundSet)
        {
            var px = Sigilbound.Client.FxTextures.Grounded(gs.Paint(n), n);
            double worst = 0;
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                double u = x / (n - 1.0) * 2 - 1, v = y / (n - 1.0) * 2 - 1;
                if (Math.Sqrt(u * u + v * v) < BattleFx.GroundInner) worst = Math.Max(worst, px[(y * n + x) * 4 + 3]);
            }
            if (worst > BattleFx.GroundCentreMax + 1e-6) solid.Add($"{gs.Name} {worst:0.00}");
        }
        check(solid.Count == 0 && Sigilbound.Client.FxTextures.GroundSet.Length >= 13,
            $"E2 ground decals: all {Sigilbound.Client.FxTextures.GroundSet.Length} ground textures have a middle at most {BattleFx.GroundCentreMax} alpha" + (solid.Count > 0 ? " - not: " + string.Join(", ", solid) : ""));
#endif
    }

    static void Pools(Action<bool, string> check)
    {
        double peak = 0, at = 0;
        for (double d = 0; d <= 1; d += 0.01) { double a = BattleFx.PoolAlpha(d); if (a > peak) { peak = a; at = d; } }
        double centre = BattleFx.PoolAlpha(0), rim = BattleFx.PoolAlpha(0.97);
        check(centre <= 0.2 * peak && at >= 0.55 && at <= 0.8 && rim < 0.05 * peak && BattleFx.PoolAlpha(1) == 0 && BattleFx.PoolGain <= 0.6,
            $"E2 ground circles: see-through middle ({centre:0.00} of a {peak:0.00} band at {at:0.00} of the radius), soft edge ({rim:0.000} at 0.97), gain {BattleFx.PoolGain}");
    }

    static void Murk(Action<bool, string> check)
    {
        check(BattleFx.MurkDarkAlpha <= 0.35 && BattleFx.MurkCore >= 0.45 && BattleFx.MurkCore <= 0.8 && BattleFx.MurkGlow > 0,
            $"E3 dark smoke: the dark puff at most {BattleFx.MurkDarkAlpha} opaque, a glowing core {BattleFx.MurkCore:0.00} of its size (only a rim shows dark)");
    }

    // titan.json seams (the shipped day colours), as sRGB 0-1.
    static readonly (string el, string hex)[] SeamHexes = { ("Flame", "#ff7a2a"), ("Gale", "#5cf0a0"), ("Tide", "#4ab8ff"), ("Light", "#ffd860"), ("Shadow", "#b070ff") };
    static double[] Hex(string h) => new[] { Convert.ToInt32(h.Substring(1, 2), 16) / 255.0, Convert.ToInt32(h.Substring(3, 2), 16) / 255.0, Convert.ToInt32(h.Substring(5, 2), 16) / 255.0 };
    static double[] Shown(double[] c) => c.Select(x => Math.Min(1, x)).ToArray();   // what an LDR target keeps
    static double Sat(double[] c) { double mx = c.Max(), mn = c.Min(); return mx <= 0 ? 0 : (mx - mn) / mx; }

    static void Seams(Action<bool, string> check)
    {
        double idle = 1.35, flare = 1.35 * 2.2 * 1.6;   // GlowGain; GlowGain x FlareGain x the hit pulse (TitanBody)
        // The proof (run 50239128089): the Titan's mask is nearly binary (m = 1 across whole cracks and the chest), so every
        // case is tried with the sharp mask m and the blurred mask mb (thin crack: mb low; wide area's middle: mb 1).
        var flat = new List<string>(); bool ramp = true, hotter = true, oldWhite = true;
        foreach (var (el, hex) in SeamHexes)
        {
            var c = Hex(hex).Select(x => Math.Pow(x, 2.2)).ToArray();   // the shader sees linear colour (PlayerSettings: Linear)
            foreach (var g in new[] { idle, flare })
            {
                foreach (var m in new[] { 0.6, 1.0 })
                    foreach (var mb in new[] { 0.0, 0.5, 1.0 })
                    {
                        var shown = Shown(BattleFx.TitanSeam(c[0] * g, c[1] * g, c[2] * g, m, Math.Min(m, mb)));
                        if (Sat(shown) < Sat(c) * 0.55 || shown.Min() > 0.8) flat.Add($"{el} x{g:0.0} m {m} mb {mb}: sat {Sat(shown):0.00} of {Sat(c):0.00}, min {shown.Min():0.00}");
                    }
                var edge = BattleFx.TitanSeam(c[0] * g, c[1] * g, c[2] * g, 0.12);
                if (edge.Max() > 0.35 * BattleFx.TitanSeam(c[0] * g, c[1] * g, c[2] * g, 0.6).Max()) ramp = false;
            }
            var mid = BattleFx.TitanSeam(c[0] * flare, c[1] * flare, c[2] * flare, 1, 1); var thin = BattleFx.TitanSeam(c[0] * flare, c[1] * flare, c[2] * flare, 1, 0);
            if (!(Sat(Shown(mid)) < Sat(Shown(thin)))) hotter = false;
            var old = Shown(new[] { c[0] * flare, c[1] * flare, c[2] * flare });   // the old add at the crack's middle (mask 1)
            if (el == "Shadow" && Sat(old) > Sat(c) * 0.5) oldWhite = false;   // the phone-portrait shot's Shadow day: purple-white
        }
        check(flat.Count == 0, "E4 Titan seams: no flat white anywhere - every seam colour, idle and flaring, thin crack or wide area, keeps its hue"
            + (flat.Count > 0 ? " - not: " + string.Join("; ", flat.Take(6)) : ""));
        check(ramp && hotter, $"E4 Titan seams: dark ember at the edge; the middle of a wide glow area a paler (hotter) element colour (ramp {ramp}, hotter {hotter})");
        // Round 3: the chest (a wide area: m = mb = 1) falls off from its middle (mc 1) to its edge (mc 0.3), the middle paler
        // and no channel of the edge clipped; a thin crack (mb 0) is unchanged by mc.
        bool falls = true;
        foreach (var (el, hex) in SeamHexes)
        {
            var c = Hex(hex).Select(x => Math.Pow(x, 2.2) * 1.35 * 2.2 * 1.6).ToArray();
            var centre = BattleFx.TitanSeam(c[0], c[1], c[2], 1, 1, 1); var rim = BattleFx.TitanSeam(c[0], c[1], c[2], 1, 1, 0.3);
            var crack = BattleFx.TitanSeam(c[0], c[1], c[2], 1, 0, 0); var crackOld = BattleFx.TitanSeam(c[0], c[1], c[2], 1, 0);
            if (!(rim.Max() < 0.6 * centre.Max() && rim.Max() < 1 && Sat(Shown(centre)) <= Sat(Shown(rim)) && crack.Zip(crackOld, (a, b) => Math.Abs(a - b)).Max() < 1e-9)) falls = false;
        }
        check(falls && BattleFx.SeamCoreBias > BattleFx.SeamBlurBias, "E4 Titan chest: a wide glow area falls off from a paler middle to a dimmer, unclipped edge; thin cracks unchanged");
        // Round 5: the chest's centre value comes from the distance to the core, so whatever the blob's size there is no plateau:
        // brightness falls at every step out from the core, the middle paler, back to the blurred mask past twice the reach.
        bool radial = true;
        foreach (var (el, hex) in SeamHexes)
        {
            var c = Hex(hex).Select(x => Math.Pow(x, 2.2) * 1.35 * 2.2 * 1.6).ToArray();
            double prev = double.MaxValue; double[] mid = null, edge = null;
            foreach (var dist in new[] { 0.0, 0.25, 0.5, 0.75, 0.95 })
            {
                var o = BattleFx.TitanSeam(c[0], c[1], c[2], 1, 1, BattleFx.CoreCentre(1, dist));
                if (!(o.Max() < prev * 0.97)) radial = false;
                prev = o.Max(); if (dist == 0) mid = o; edge = o;
            }
            if (!(Sat(Shown(mid)) < Sat(Shown(edge))) || Math.Abs(BattleFx.CoreCentre(0.7, 2.5) - 0.7) > 1e-9 || BattleFx.CoreCentre(0.7, -1) != 0.7) radial = false;
        }
        check(radial && BattleFx.CoreReach > 0.05, "E4 Titan chest: a radial falloff from a paler hot middle to dim orange at its reach, no flat plateau (any blob size)");
        check(oldWhite, "E4 Titan seams: the control - the old colour x gain add washes the flaring Shadow crack out to lavender-white (the bug this ramp fixes)");
        check(BattleFx.CoreHalo <= 0.6 && BattleFx.CoreHot < 0.3, "E4 chest core: the halo stays well under 1 (it adds onto the glowing chest), a small hot centre");
        check(BattleFx.BoltForks >= 2 && BattleFx.BoltWidthTop > 0.5, $"E4 storm bolt: {BattleFx.BoltForks} forks, a {BattleFx.BoltWidthTop} m glowing width at the top (was 0.5 m of grey)");
    }

    static void Hollow(Action<bool, string> check)
    {
        double[] Old(double r, double g, double b)
        {
            double l = r * 0.3 + g * 0.6 + b * 0.1;
            return new[] { ((r + l) * 0.5 + 0.180) * 0.5, ((g + l) * 0.5 + 0.122) * 0.5, ((b + l) * 0.5 + 0.2) * 0.5 };
        }
        double Luma(double[] c) => c[0] * 0.3 + c[1] * 0.6 + c[2] * 0.1;
        var white = BattleFx.HollowTint(1, 1, 1); var pale = BattleFx.HollowTint(0.95, 0.88, 0.82);
        var robe = BattleFx.HollowTint(0.22, 0.2, 0.3); var robeOld = Old(0.22, 0.2, 0.3);
        double midRobe = Luma(Old(0.45, 0.45, 0.45));
        check(Luma(Old(1, 1, 1)) > 0.55 && Luma(white) <= midRobe + 0.02 && Luma(pale) <= midRobe + 0.02,
            $"E1 Hollow body: a white dress comes out at {Luma(white):0.00} (gamma; was {Luma(Old(1, 1, 1)):0.00}, the pink wash), no lighter than a mid robe ({midRobe:0.00})");
        check(robe.Zip(robeOld, (a, b) => Math.Abs(a - b)).Max() < 1e-9 && white[2] >= white[1] && white[0] >= white[1],
            "E1 Hollow body: dark robes (the approved look) unchanged; white still reads violet (red and blue over green)");
        // Round 3, the lit result: on a bright biome (sun and sky about twice the dusk light) a white dress and a dark robe side by
        // side; linear luminance of the albedo x the light, then HollowLit.
        double Lin(double[] g) => Math.Pow(g[0], 2.2) * 0.2126 + Math.Pow(g[1], 2.2) * 0.7152 + Math.Pow(g[2], 2.2) * 0.0722;
        double dressSnow = Lin(white) * 2.2, robeSnow = Lin(robe) * 2.2, robeDusk = Lin(robe) * 1.0;
        // Round 7: the bend must not crush the lit range (pale dresses went near-black, folds lost): a fold 10% darker on the
        // snow-lit dress still shows at least a quarter of that step.
        double slope = (BattleFx.HollowLit(dressSnow * 1.1) - BattleFx.HollowLit(dressSnow)) / (dressSnow * 0.1);
        check(BattleFx.HollowLit(dressSnow) <= BattleFx.HollowLit(robeSnow) * 1.8 && dressSnow > robeSnow * 2 && Math.Abs(BattleFx.HollowLit(robeDusk) - robeDusk) < 1e-9 && slope >= 0.25 && BattleFx.HollowFloor > 0,
            $"E1 Hollow lit: on snow a white dress ends at {BattleFx.HollowLit(dressSnow):0.000} next to a robe at {BattleFx.HollowLit(robeSnow):0.000} (was {dressSnow:0.000}), folds keep {slope:0.00} of their step; a robe in normal light unchanged");
    }

    static readonly HashSet<string> GroundNames = new HashSet<string> { "dot", "ring", "crack", "burst", "rune", "glow", "shock", "rays", "flare", "caustic", "foam", "lava", "pool" };
    static void Sources(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "battle scenes fx: client sources not found here (skipped)"); return; }
        string C(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        var fx = C("SkillFx.cs"); var arena = C("ArenaReact.cs"); var shader = C(Path.Combine("Shaders", "SigilCharacterPainted.shader"));
        var models = C("HeroModels.cs"); var vfx = C("Vfx.cs"); var bars = C("BattleController.Bars.cs");
        check(!fx.Contains("GroundFx(_dot") && fx.Contains("_grounded.TryGetValue(tex, out var flat)") && fx.Contains("FxTextures.GroundSet")
              && Regex.Matches(fx, @"GroundFx\(_(\w+),").Cast<Match>().Select(m => m.Groups[1].Value).All(t => GroundNames.Contains(t)),
            "E2 ground decals: every texture GroundFx lays down has a grounded copy, used whenever it lies on the ground; no dot plates");
        var smoke = File.Exists(Path.Combine(root, "..", "tools", "unity-smoke-check.sh")) ? File.ReadAllText(Path.Combine(root, "..", "tools", "unity-smoke-check.sh")) : "";
        check(BattleFx.GroundPeak <= 0.5 && fx.Contains("BattleFx.GroundPeak") && fx.Contains("_buffGround") && BattleFx.FloorSolid(0.2, 0) && BattleFx.FloorSolid(0.8, 0.5) && !BattleFx.FloorSolid(0.8, 0.05)
              && C("ShotsMode.cs").Contains("SBFX floor fx-area-") && smoke.Contains("'^SBFX floor .* SOLID'"),
            "E2 ground decals in the real build: each adds at most GroundPeak to the floor; one buff ring per unit per instant; the layout tour fails a staged circle the floor can't be seen through (SBFX floor ... SOLID)");
        // Round 7: no dark smoke left outside Murk (dust, heat and mud puffs went grey-black over heroes), Murk's rim in the
        // element's colour; flashes over a body capped; every campaign scene shot checks the floor round each unit.
        check(!Regex.IsMatch(fx, @"\bSmoke\([^;\n]*(DUST|new Color\(0\.[0-3])") && !fx.Contains("INK") && fx.Contains("var edge = dark ?? Ldr(P.Main, 1, (float)BattleFx.MurkRim)") && !Regex.IsMatch(fx, @"Ldr\([A-Za-z]+\.Deep, [^)]*\)") && BattleFx.MurkRim >= 0.8
              && BattleFx.AirPeak <= 0.6 && fx.Contains("OnBody(P.Core, 0.6f * fl)") && fx.Contains("OnBody(P.Core, 0.8f * fl)") && BattleFx.DomeOpacity <= 0.3
              && C("ShotsMode.cs").Contains("yield return SceneFloor(tag);") && smoke.Contains("bad \"a ground effect hides the floor in a scene shot")
              && !fx.Contains("// splash crown") && BattleFx.FloorKept(0.17, 0.02, 0.05, 0.02) < BattleFx.FloorKeep && BattleFx.FloorKept(0.06, 0.03, 0.05, 0.02) >= BattleFx.FloorKeep,
            "E3/E2 round 7: smoke and dust tinted by their element (never grey-black), flashes over bodies capped, scene shots fail on a solid ground disc");
        // Round 8: the faulty skills staged in their own scenes and floor-checked; scene shots wait for every model; no contact
        // shadow without a body; the storm flash and the bolt's glow capped over bodies.
        var shotsSrc = C("ShotsMode.cs"); var cv = C("CharacterView.cs");
        check(shotsSrc.Contains("(\"morag\", 0, \"rake\", null)") && shotsSrc.Contains("(\"grimsby\", 1, \"crack-the-sigil\", null)") && shotsSrc.Contains("(\"grimsby\", 1, \"crack-the-sigil-gale\", Element.Gale)") && shotsSrc.Contains("(\"lumen\", 2, \"dawnbreak\", null)")
              && shotsSrc.Contains("yield return SceneFloor($\"fx-skill-{name}-staged\");") && bars.Contains("public bool StageSkill(string heroId, int idx, Element? el = null)")
              && shotsSrc.Contains("Battle.ModelsPending()") && cv.Contains("_shadow.gameObject.SetActive(!AwaitingModel)") && cv.Contains("AwaitingModel = false; ShadowFollowsBody();")
              && fx.Contains("OnBody(c, 1.3f * fl)") && fx.Contains("OnBody(P.Core, 1.0f), 1.0f, 0.2f"),
            "E2/E4 round 8: staged Rake, Crack the Sigil and Dawnbreak in their scenes with the floor check; models loaded before scene shots; no shadow without a body; storm flash capped");
        // Round 9: walls are soft veils (silhouette falloff, eased fade, lower strength); the crit starburst sits off the torso.
        var pillar = C(Path.Combine("Shaders", "SigilFxPillar.shader"));
        check(pillar.Contains("edge *= smoothstep(0.0, max(_RimSoft, 1e-3), facing);") && pillar.Contains("else vert *= vert;") && fx.Contains("_RimSoft\", (float)BattleFx.PillarRimSoft")
              && BattleFx.WallVeil <= 0.6 && BattleFx.PillarRimSoft >= 0.2 && fx.Contains("k * (float)BattleFx.WallVeil") && fx.Contains("var star = CritStarAt(pos);") && BattleFx.CritOffset >= 0.5 && BattleFx.CritScale <= 0.75,
            "E2/E3 round 9: walls fade at their sides and top (no glass box) at a lower strength; the crit starburst is beside the body, smaller");
        // Round 10: the Tide area is a rim-weighted pool, not a caustic plate; the floor gate keeps 0.6 of the contrast; the stagger
        // peak and main's Abyssal Spear bolt are staged.
        check(!fx.Contains("case Element.Tide: GroundFx(_caustic") && fx.Contains("case Element.Tide: GroundFx(_pool") && BattleFx.FloorKeep >= 0.6
              && shotsSrc.Contains("ShotNow(\"fx-titan-stagger-peak\")") && shotsSrc.Contains("ShotNow(\"fx-bolt-abyssal-spear-staged\")") && shotsSrc.Contains("Battle.StageSkillOnTitan(\"azura\", 2)"),
            "E2/E5 round 10: water areas see-through, floor gate at 0.6, stagger peak and Abyssal Spear bolt staged");
        check(BattleFx.DomeOpacity <= 0.5 && BattleFx.DomeCore <= 0.05 && fx.Contains("BattleFx.DomeOpacity") && !fx.Contains("Debris(pos, N(5), 2.4f"),
            "Shield dome and crit flash: a low fresnel rim, no dot over the hero, no dark rock chunks in the flash");
        check(BattleFx.BoltForks >= 3 && fx.Contains("BattleFx.FlashNear") && arena.Contains("RockMat()") && BattleFx.RockLift > 1 && BattleFx.RockGlow > 0,
            "E4 storm bolt: 3 forks, the flash drawn on the camera's side of the team; falling rocks lit (no black blobs)");
        check(!fx.Contains("GroundFx(_dot, pos,") && Regex.Matches(fx, @"GroundFx\(_pool,").Count >= 5 && fx.Contains("FxTextures.Pool("),
            "E2 ground circles: heal, buff, death, area and impact circles use the pool, no solid dot plate under a unit");
        check(!Regex.IsMatch(fx, @"Smoke\([^;\n]*\bINK\b") && !fx.Contains("GroundFxA(_glow, g, radius") && Regex.Matches(fx, @"\bMurk\(").Count >= 7 && fx.Contains("sortingFudge"),
            "E3 dark smoke: no ink puff or ink disc drawn plain; shadow, area, death, debuff, smoke and wisp puffs go through Murk");
        check(!fx.Contains("Hdr(seam, Mathf.Clamp(strength, 0, 2.5f))") && fx.Contains("BattleFx.CoreHalo"), "E4 chest core: no seam x 2.5 white blob");
        check(arena.Contains("\"_TintColor\"") && arena.Contains("BattleFx.BoltForks") && arena.Contains("SkyFlash("), "E4 storm bolt: its tint is set, it forks, it flashes where it lands");
        check(shader.Contains("float3 TitanSeam(") && shader.Contains($"kSeamCap = {BattleFx.SeamCap}") && shader.Contains($"kSeamKnee = {BattleFx.SeamKnee}")
              && shader.Contains($"kSeamEmber = {BattleFx.SeamEmber}") && shader.Contains($"kSeamWhite = {BattleFx.SeamWhite}") && shader.Contains("GlowOf(mask.b, i.uv, i.positionWS)") && shader.Contains("SAMPLE_TEXTURE2D_BIAS(_MaskMap")
              && models.Contains("SetFloat(\"_GlowRamp\", 1f)"),
            "E4 Titan seams: the shader's ramp has BattleFx's numbers and the Titan's material turns it on");
        check(shader.Contains($"kSeamCoreBias = {BattleFx.SeamCoreBias}, kSeamFall = {BattleFx.SeamFall}") && shader.Contains("TitanSeam(_GlowColor.rgb, m, mb, min(mb, CoreCentre(mc, posWS)))"),
            "E4 Titan chest: the shader's falloff has BattleFx's numbers");
        check(shader.Contains($"kHollowLitKnee = {BattleFx.HollowLitKnee}, kHollowLitBend = {BattleFx.HollowLitBend}") && Regex.Matches(shader, @"if \(_Hollow > 0\.5\) col = HollowLit\(col\) \+ albedo").Count == 2 && shader.Contains($"kHollowFloor = {BattleFx.HollowFloor}"),
            "E1 Hollow lit: both lighting paths bend the lit Hollow body with BattleFx's numbers");
        check(shader.Contains($"kHollowKnee = {BattleFx.HollowKnee}, kHollowBend = {BattleFx.HollowBend}") && shader.Contains("s = min(s, kHollowKnee) + over / (1.0 + over * kHollowBend);"),
            "E1 Hollow body: the shader's knee has BattleFx's numbers");
        var shots = C("ShotsMode.cs");
        check(new[] { "fx-numbers-busy-staged", "fx-area-{tag}-staged", "fx-bolt-staged", "fx-titan-stagger-{i}" }.All(shots.Contains) && shots.Contains("StageTitanStagger()")
              && !fx.Contains("Debris(pos, N(6), radius * 0.9f") && fx.Contains("GroundFx(_ring, g, 0.3f, radius * 1.7f"),
            "effects proof: the layout tour stages busy numbers, the frost and purple area circles and the storm bolt; the shockwave is a ring, not a plate");
        check(vfx.Contains("SBNUM") && !vfx.Contains("Plates, Bodies, out double riseUsed") && bars.Contains("vfx.Bodies.Add("), "numbers: placement is main's (E6 taken out, L404); bodies are measured only (SBNUM, no gate)");
    }
}
