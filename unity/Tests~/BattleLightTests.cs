// Battle light and dark-hero readability (owner-approved screenshot review, stages D and F; Core/BattleLight): the key
// is warm and brighter with more contrast over the ambient, shadows reach the far enemies at #87's camera, the floor is
// lighter in battle, dark albedo is lifted while bright albedo stays, the edge light follows the mood (off at night), the
// shaders and the arena are wired to it, and the Sigil Forge floor and ruins props are the repainted ones.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class BattleLightTests
{
    public static void Run(Action<bool, string> check)
    {
        // key: warm (red over blue), brighter than before at a typical day sun, capped
        var w = BattleLight.KeyWarm;
        check(w[0] >= w[1] && w[1] > w[2] && w[2] >= 0.55, $"battle light: the key is a warm white ({w[0]}, {w[1]}, {w[2]})");
        check(BattleLight.Key(1.15) > BattleLight.KeyBefore(1.15) && BattleLight.Key(3) <= BattleLight.KeyMax, $"battle light: the key is brighter than before at a day sun ({BattleLight.Key(1.15):0.00} vs {BattleLight.KeyBefore(1.15):0.00}) and capped at {BattleLight.KeyMax}");
        // contrast: key over ambient grows, so shadows read (a typical day ambient 0.55 x 0.6 grey)
        double amb = 0.33;
        check(BattleLight.Contrast(1.15, amb) >= BattleLight.Contrast(1.15, amb, true) * 1.3, $"battle light: key/ambient contrast up >= 30% ({BattleLight.Contrast(1.15, amb, true):0.00} -> {BattleLight.Contrast(1.15, amb):0.00})");
        check(BattleLight.Ambient(0.9) <= 1 && BattleLight.Ambient(0.2) > 0.2, "battle light: the ambient still lifts and never passes 1");
        // shadows: reach the far enemies at #87's camera (about 20 m), none on Low
        check(BattleLight.ShadowDistance(1, 20) >= 28 && BattleLight.ShadowDistance(2, 20) >= 28 && BattleLight.ShadowDistance(0, 20) == 0 && BattleLight.ShadowDistance(3, 5) == 28,
              $"battle light: shadows reach the far enemies (Medium {BattleLight.ShadowDistance(1, 20)} m at a 20 m camera), Low keeps none");
        check(BattleLight.ShadowStrength > 0.6 && BattleLight.ShadowStrength <= 1, "battle light: shadow strength is real (0.6-1)");
        // floor: lighter, capped
        check(BattleLight.Floor(0.5) > 0.6 && BattleLight.Floor(1.5) <= BattleLight.FloorCap, $"battle light: the floor is lighter in battle (x{BattleLight.FloorLift}, cap {BattleLight.FloorCap})");
        // night (review A3): the floor lifts more than by day, capped; the moon pool brings the floor under the heroes from a
        // near-black sRGB ~0.19 to ~0.3 on every tier, the pool's middle stays under 0.42 and the field past it is untouched,
        // so heroes read while it still reads as night
        {
            double Srgb(double l) => l <= 0.0031308 ? l * 12.92 : 1.055 * Math.Pow(l, 1 / 2.4) - 0.055;
            double f = 0.03 * BattleLight.Gain(BattleLight.NightFloorLift) / BattleLight.Gain(BattleLight.FloorLift);   // a night floor at sRGB ~0.19 after the day lift (gamma colours, L387)
            double heroesHigh = Srgb(BattleLight.UnderPool(f, 0.26, 2)), heroesLow = Srgb(BattleLight.UnderPool(f, 0.26, 0)), mid = Srgb(BattleLight.UnderPool(f, 0, 2));
            check(BattleLight.Floor(0.5, true) > BattleLight.Floor(0.5) && BattleLight.Floor(1.5, true) <= BattleLight.NightFloorCap && BattleLight.Floor(0.5, false) == BattleLight.Floor(0.5),
                  $"night: the floor lifts more by night (x{BattleLight.NightFloorLift} vs x{BattleLight.FloorLift}), capped at {BattleLight.NightFloorCap}; day unchanged");
            check(heroesHigh >= 0.27 && heroesHigh <= 0.36 && heroesLow >= 0.22 && heroesLow < heroesHigh && BattleLight.UnderPool(f, 0, 0) == f && mid <= 0.42 && BattleLight.UnderPool(f, 1.0, 2) == f,
                  $"night: the moon pool lifts the floor under the heroes to sRGB {heroesHigh:0.00}, its middle {mid:0.00} (<= 0.42), nothing past its edge; Low has no pool, the floor lift alone gives {heroesLow:0.00}");
            var mc = BattleLight.MoonPoolColor;
            check(mc[2] > mc[1] && mc[1] > mc[0] && BattleLight.MoonPoolQuads(0) == 0 && BattleLight.MoonPoolQuads(1) == 2 && BattleLight.MoonPoolWide > BattleLight.MoonPoolCore && BattleLight.MoonPoolCore >= 1,
                  "night: the moon pool is cool, covers the battle rim, none on Low and two from Medium up");
            check(BattleLight.RevealFogK > 1 && BattleLight.RevealFogK <= 2 && BattleLight.RevealRimK > 1 && BattleLight.RevealRimK <= 3 && BattleLight.RevealRimRangeK >= 1 && BattleLight.RevealRimRangeK <= 1.6,
                  "night: the lair reveal pushes the fog back and raises the lair's own rim light, within limits");
            // the reveal by night: round 3 (x4.2 sky) looked like day; the sky and ridges now get at most x1.5, the key x2 and the
            // ambient (hue kept, capped) carry the lift. Expected from lair-reveal-2's round-2 halves (7.0 top, 37.9 bottom).
            var (rt, rb, rm) = BattleLight.RevealExpect(7.0, 37.9);
            check(BattleLight.RevealSkyK <= 1.5 && rt <= 15 && rb >= 50 && rb <= 70 && BattleLight.RevealKeyK <= 2.0
                  && BattleLight.RevealAmbScale(0.3) * 0.3 <= BattleLight.RevealAmbCap + 1e-9 && BattleLight.RevealAmbScale(0.9) == 1 && BattleLight.RevealAmbScale(0.1) == BattleLight.RevealAmbK,
                  $"night: expected lair-reveal-2 middle (0-255): sky/ridges/throne half {rt:0} (night-dark, was 92 at x4.2), ground and foes {rb:0}, mean {rm:0}; sky x{BattleLight.RevealSkyK}, key x{BattleLight.RevealKeyK}, ambient x{BattleLight.RevealAmbK} hue kept (brightest channel <= {BattleLight.RevealAmbCap})");
            // chapter 8 (amethyst badlands) is night by look at every stop; no other biome is
            int dark = 0; for (int t = 0; t < Biomes.Count; t++) if (Biomes.ByIndex(t).DarkSky) dark++;
            check(Biomes.Of(7).DarkSky && dark == 1 && BattleLight.NightLook(false, true) && BattleLight.NightLook(true, false) && !BattleLight.NightLook(false, false),
                  "night: chapter 8's amethyst badlands count as night by look (floor lift and moon pool at every stop), no other biome");
            // what the build-apk night tour should log (SBLIGHT floor= after/before, hero luma after/before)
            // Low adds nothing to a night stop (round 4: light-deep-low 124 renderers of 90): the same pool meshes (renderers and
            // draws) as main for every count of light sources, with the pool on or off; no light is added on any tier
            bool lowSame = true; for (int src = 0; src < 6; src++) foreach (bool on in new[] { false, true }) lowSame &= BattleLight.PoolMeshes(0, src, on) == BattleLight.PoolMeshesMain(src);
            bool upAtMostOne = true; for (int t = 1; t < 4; t++) for (int src = 0; src < 6; src++) upAtMostOne &= BattleLight.PoolMeshes(t, src, true) - BattleLight.PoolMeshesMain(src) <= 1 && BattleLight.PoolMeshes(t, src, false) == BattleLight.PoolMeshesMain(src);
            check(lowSame && upAtMostOne, "night cost: a Low night stage has exactly main's renderers and draws for the same stop (no moon pool, the floor lift is a material colour); Medium and up add at most one pool mesh, only on a stop with no light sources and only while a lit battle uses it");
            var (nlo, nm, nhi) = BattleLight.ExpectFloorRatio(true); var (dlo, dm, dhi) = BattleLight.ExpectFloorRatio(false); var (llo, lm, lhi) = BattleLight.ExpectFloorRatio(true, 0);
            check(nm > dhi && nlo > 1.4 && dm > 1.0 && dm < 1.45 && BattleLight.HeroLumaMin >= 0.9,
                  $"night tour expectations: light-night and light-deep floor= after/before x{nlo:0.00}-{nhi:0.00} (model {nm:0.00}) on High, x{llo:0.00}-{lhi:0.00} (model {lm:0.00}, floor lift only) on Low; light-day, -dusk, -forge x{dlo:0.00}-{dhi:0.00} (model {dm:0.00}, unchanged by A3); every hero's luma after/before >= {BattleLight.HeroLumaMin} (High and Low)");
        }
        // dark albedo lifted (near-black to a charcoal), bright kept, never darker, monotonic
        double black = BattleLight.Lifted(0.02);
        bool mono = true; double prev = -1; for (double l = 0; l <= 1.0; l += 0.01) { double v = BattleLight.Lifted(l); if (v < prev - 1e-9 || v < l - 1e-9) mono = false; prev = v; }
        check(black >= 0.05 && black <= 0.09 && BattleLight.Lifted(0.3) == 0.3 && BattleLight.Lifted(0.6) == 0.6 && mono,
              $"dark heroes: near-black albedo 0.02 lifts to {black:0.000} (a charcoal), 0.3 and up unchanged, never darker, monotonic");
        // edge light: by mood, strongest at dusk, at least as strong in dark lairs, none at night
        check(BattleLight.Edge(Mood.Night, true, 1) == 0 && BattleLight.Edge(Mood.Dusk, false, 1) > BattleLight.Edge(Mood.Day, false, 1) && BattleLight.Edge(Mood.Day, false, 0.6) >= 0.7 && BattleLight.Edge(Mood.Day, false, 1) > 0,
              "dark heroes: the edge light is on in every light but night, strongest at dusk and in dark lairs");
        // the tour's cost split (L374): play has the whole light; "before" neither half; part 1 only the light, part 2 only the shader terms
        {
            bool ok = BattleLight.LightOn && BattleLight.ShaderOn;
            BattleLight.Before = true; ok &= !BattleLight.LightOn && !BattleLight.ShaderOn;
            BattleLight.Before = false; BattleLight.TourPart = 1; ok &= BattleLight.LightOn && !BattleLight.ShaderOn;
            BattleLight.TourPart = 2; ok &= !BattleLight.LightOn && BattleLight.ShaderOn;
            BattleLight.TourPart = 0;
            check(ok && BattleLight.LightOn && BattleLight.ShaderOn, "battle light: play draws the whole light; the tour's cost split turns on one half at a time (L374)");
        }
        // Low (tier 0) has no shadows, so the battle light adds no shadow pass there
        check(BattleLight.ShadowDistance(0, 5) == 0 && BattleLight.ShadowDistance(0, 40) == 0, "battle light: no shadow distance on Low at any camera distance");
        // the Sigil Forge biome: the forge floor, lighter worn stone than its ground
        var b = Biomes.Of(Trials.Dungeon(DungeonKey.Forge).Chapter);
        double Lum(string hex) { int c = Convert.ToInt32(hex.TrimStart('#'), 16); return 0.2126 * (c >> 16 & 255) + 0.7152 * (c >> 8 & 255) + 0.0722 * (c & 255); }
        check(b.Forge && b.Name == "burning ruins" && Lum(b.Worn) > Lum(b.Grass) * 1.5, $"Sigil Forge arena: the forge floor on, worn stone {Lum(b.Worn):0} brighter than the ash ground {Lum(b.Grass):0}");
        check(Biomes.Count > 0 && Enumerable.Range(0, Biomes.Count).Count(i => Biomes.ByIndex(i).Forge) == 1, "Sigil Forge arena: only the burning ruins carry the forge floor");
        // the repainted ruins props are the detailed ones (SceneMeshes.Generated from props.bytes)
        check(SceneMeshes.Box("column0").Tris >= 600 && SceneMeshes.Box("wall0").Tris >= 800 && SceneMeshes.Box("arch").Tris >= 600 && SceneMeshes.Box("column0").Tris <= 1200 && SceneMeshes.Box("wall1").Tris <= 1600,
              $"ruins props: detailed columns, walls and arch within budget (column0 {SceneMeshes.Box("column0").Tris}, wall0 {SceneMeshes.Box("wall0").Tris}, arch {SceneMeshes.Box("arch").Tris} tris)");
        // tappable props: what flares, where the bowls stand, the pulse
        bool cr;
        check(TapPropRules.Tappable("brazier", out cr) && !cr && TapPropRules.Tappable("crystal1", out cr) && cr && !TapPropRules.Tappable("oak0", out cr) && !TapPropRules.Tappable("column0", out cr),
              "tap props: braziers, torches, lanterns and crystals flare; trees and ruins do not");
        var scenes = new[] { TapPropRules.Scene.Home, TapPropRules.Scene.Forge, TapPropRules.Scene.Titan };
        check(scenes.All(s => TapPropRules.Anchors(s).Count == 2 && TapPropRules.Anchors(s).All(p => p.x > 0.03f && p.x < 0.97f && p.y > 0.1f && p.y < 0.75f)) && TapPropRules.Anchors(TapPropRules.Scene.None).Count == 0,
              "tap props: two fire bowls each in Home, the Sigil Forge and the Titan arena, inside the screen");
        // the Titan's bowls stand on the column0 pillar (no floor on its camera): the mesh height matches, a sane height range
        check(Math.Abs(TapPropRules.PillarMeshHeight - SceneMeshes.Box("column0").Y1) < 0.05f && TapPropRules.PillarMin < TapPropRules.PillarMax && TapPropRules.PillarBeyond > 1,
              $"tap props: the Titan's bowls stand on column0 pillars ({SceneMeshes.Box("column0").Y1:0.00} m mesh) behind the heroes");
        bool pulse =TapPropRules.Pulse(0) == 0 && Math.Abs(TapPropRules.Pulse(0.18f) - 1) < 1e-4 && TapPropRules.Pulse(1) < 1e-4 && TapPropRules.Pulse(0.6f) < TapPropRules.Pulse(0.3f);
        check(pulse && TapPropRules.FlareSeconds <= 1.2f && TapPropRules.ReachDp >= 48, "tap props: the flare rises fast, fades within 1.2 s, and the tap reach is at least 48 dp");
        Sources(check);
    }

    static void Sources(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "battle light: client sources not found here (skipped)"); return; }
        root = Path.Combine(root, "Assets", "Sigilbound");
        string Read(string rel) { var p = Path.Combine(root, rel); return File.Exists(p) ? File.ReadAllText(p) : ""; }
        var ch = Read("Client/Shaders/SigilCharacter.shader"); var pa = Read("Client/Shaders/SigilCharacterPainted.shader");
        bool Wired(string s) => s.Contains("float _SigilEdge; float _SigilLift;") && s.Contains("_SigilLift * saturate(1.0 - lum / 0.25) * 0.25") && (s.Contains("_SigilEdge * 0.6 * smoothstep(0.45, 0.95, 1.0 - nv)") || s.Contains("_SigilEdge * 0.6 * smoothstep(0.45 + max(0.0, _RimFrom - 0.5), 0.95, 1.0 - nv)"));   // the painted shader starts it at _RimFrom (RimFromEdgeTests)
        check(Wired(ch) && Wired(pa) && pa.Contains("if (_Hollow < 0.5)"), "dark heroes: both character shaders draw the edge light and the midtone lift (Hollows keep their own look)");
        var arena = Read("Client/Arena.cs");
        check(arena.Contains("BattleLight.Edge(li.Mood, li.Night, li.WorldTint)") && arena.Contains("BattleLight.Key(_battleSun)") && arena.Contains("BattleLight.ShadowDistance(tier, camDist)") && arena.Contains("if (r.gameObject.name != \"Ground\") continue;") && arena.Contains("foreach (var m in r.sharedMaterials)") && arena.Contains("SetShadowDistance(_battleShadowDist)"),
              "battle light: the arena sets the edge, key, shadow distance and floor, and puts the shadow distance back after the battle");
        var sc = Read("Client/Scenery.cs");
        check(sc.Contains("new[] { _groundMat, _arenaFloorMat }") && sc.Contains("forge: th.Forge") && sc.Contains("CrystalMat(mote)"), "Sigil Forge arena: the sharp forge floor patch and shaded crystals are built");
        var tp = Read("Client/TapProps.cs"); var ui = Read("Client/Ui.cs");
        check(tp.Contains("if (Ui.OverUi(") && tp.Contains("> 14 * Ui.Scale") && ui.Contains("public static bool OverUi(") && ui.Contains("Solid(hitR);") && Read("Client/Skin.cs").Contains("Ui.Solid(r);"),
              "tap props: a tap on a button, panel or card, or a drag, never flares a prop");
        check(Read("Client/SceneryKit.cs").Contains("TapProps.Register(go.transform, name);") && Read("Client/BattleController.cs").Contains("TapProps.Battle = TapPropRules.Scene.None;") && arena.Contains("TapProps.Attach(a);"),
              "tap props: kit props register, the battle sets and clears its scene, the arena owns the component");
        var tour = Read("Client/ShotsMode.cs");
        check(tour.Contains("BattleLight.Before = before;") && tour.Contains("BattleLight.Before = false;") && tour.Contains("SBLIGHT {name} luma"), "battle light: the lighting tour shoots before/after, measures hero luma and puts the shipped light back");
        check(tour.Contains("BattleLight.TourPart = part;") && tour.Contains("BattleLight.TourPart = 0;") && tour.Contains("SBLIGHTPART {k.name} tier={tier} part={step}") && tour.Contains("(\"before2\", true, 0)"),
              "battle light: the lighting tour times each half of the light and \"before\" again after the budget pair, and puts play's light back (L374)");
        // L374: the floor lift is set on the ground's own material and put back, not by a MaterialPropertyBlock (which took the
        // biggest surface on screen out of the SRP Batcher every battle frame); the lift never stacks on a reused paint; Low drops
        // the sun's shadows (no shadow pass for the battle light to lengthen).
        var quality = Read("Client/Quality.cs");
        check(!arena.Contains("SetPropertyBlock(") && arena.Contains("_floorLifted.Exists(f => f.m == m)") && arena.Contains("RestoreFloor();    //") && arena.Contains("m.SetColor(id, new Color((float)BattleLight.Floor(c.r, night)")
              && arena.Contains("bool before = !BattleLight.LightOn;") && arena.Contains("bool lightOff = titan || !BattleLight.ShaderOn;")
              && quality.Contains("Sun.shadows = Tier == 0 ? LightShadows.None"),
              "battle light: the floor lift is on the ground material (no property block), put back after the battle and never applied twice; no sun shadows on Low (L374)");
        // review A3: the night floor lift rides the same set-and-restore, the moon pool sits in NightLights' pool mesh (no new
        // material or light) and is off outside a lit night battle, the lair reveal's night light is put back, the tour logs floor luma
        var nl = Read("Client/NightLights.cs"); var bc = Read("Client/BattleController.cs");
        check(arena.Contains("BattleLight.Floor(c.r, night)") && arena.Contains("NightLights.MoonPool = night ? 1f : 0f;") && arena.Split("NightLights.MoonPool = 0f;").Length - 1 == 2
              && arena.Contains("public void RevealLight(bool on)") && arena.Contains("_lairRim = l;")
              && arena.Contains("BattleLight.NightLook(Light.Night, Layout?.Biome?.DarkSky ?? false)") && arena.Contains("(float)BattleLight.RevealSkyK") && arena.IndexOf("RevealLight(false);   // first") < arena.IndexOf("RenderSettings.ambientLight = _battleAmb;")
              && nl.Contains("if (li != null && !li.Night && darkSky)") && nl.Contains("if (BattleLight.MoonPoolQuads(tier) == 0) return;") && nl.Contains("if (BattleLight.PoolMeshes(_tier, nh, false) == 0) return;") && nl.Contains("if (BattleLight.PoolMeshes(_tier, nh, true) == 0) return;")
              && arena.Contains("react.LightChanging();") && arena.Contains("react.Rebase();") && Read("Client/ArenaReact.cs").Contains("public void Rebase()")              && nl.Contains("BattleLight.MoonPoolQuads(_tier)") && nl.Contains("* MoonPool));") && nl.Split("AddComponent<Light>()").Length - 1 == 3
              && bc.Contains("arena.RevealLight(true);") && bc.Contains("arena.RevealLight(false);") && tour.Contains("parts.Add($\"floor="),
              "night (A3): the floor lift is the material set-and-restore, the moon pool rides the pool mesh and is off outside a night battle, the reveal light is put back, SBLIGHT logs floor luma");
        // L374: terms that are zero in battle sit behind uniform branches in the hero shader, and ShadeHero (called inside the
        // _SigilPreShade branch) takes no derivative of its own (L317)
        int sh0 = pa.IndexOf("float3 ShadeHero("), sh1 = pa.IndexOf("float3 HollowTint(");
        string shade = sh0 > 0 && sh1 > sh0 ? pa.Substring(sh0, sh1 - sh0) : "";
        check(shade.Length > 0 && !shade.Contains("ddx(") && !shade.Contains("ddy(") && !shade.Contains("fwidth(")
              && shade.Contains("if (_SigilNightRim > 0.0)") && shade.Contains("if (_SigilEdge > 0.0)") && shade.Split("if (studio > 0.0)").Length - 1 == 4
              && shade.Contains("col += _SigilKickColor.rgb * kickBody") && shade.IndexOf("if (studio > 0.0)", shade.IndexOf("// The studio kicker")) < shade.IndexOf("col += _SigilKickColor.rgb"),
              "hero shading: the studio light, fill, kicker and close-up light, the night rim and the key edge are skipped where they are zero (battle, day, night), with no derivative inside (L317, L374)");
    }
}
