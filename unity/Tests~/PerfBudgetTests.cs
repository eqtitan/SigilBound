// Performance budgets (Core/PerfBudgets.cs, docs/sigilbound/standards/PERF_BUDGETS.md): the per-tier limits, the check the
// real build runs on every budget line (SBOVER lines fail the smoke gate), the frame-cost ratios for the features landing
// soon (night/battle lighting, arena life, depth of field, hair fade), the arena-life caps, the depth-of-field policy, the
// hair fade data format and the APK plan per art stage.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Sigilbound.Core;

static class PerfBudgetTests
{
    // Real lines from main build 848 (run 47474305681): the worst shot per tier and field.
    static readonly string[] Build848 =
    {
        "SBBUDGET boss tier=High unity=Ultra ui=phone renderers=109 tris=139225 skinned=7 particles=222 systems=4 lights=2 audio=16",
        "SBBUDGET story-light-6 tier=High unity=Ultra ui=desktop renderers=136 tris=119286 skinned=6 particles=414 systems=10 lights=9 audio=17",
        "SBBUDGET titan-1 tier=High unity=Ultra ui=desktop renderers=84 tris=88716 skinned=4 particles=498 systems=12 lights=4 audio=17",
        "SBBUDGET matrix-battle-10-6-mid tier=Medium unity=Ultra ui=phone renderers=104 tris=86545 skinned=7 particles=479 systems=15 lights=9 audio=16",
        "SBBUDGET lowtier-battle-mid tier=Low unity=Ultra ui=desktop renderers=38 tris=51029 skinned=5 particles=64 systems=1 lights=2 audio=17",
    };

    // The worst render-counter shots per tier of the first build that logged them (run 47498475808, #136's proof): the
    // first-guess SetPass lines failed on these, so the holding lines are checked against them (L207).
    static readonly string[] Run47498475808 =
    {
        "SBBUDGET night-pyre-high-final tier=High unity=Ultra ui=phone renderers=109 tris=147956 skinned=7 particles=229 systems=7 lights=20 audio=16 scenery=24952 draws=254 batches=235 setpass=153",
        "SBBUDGET matrix-battle-10-6-late tier=Medium unity=Ultra ui=phone renderers=93 tris=86701 skinned=7 particles=169 systems=9 lights=9 audio=16 scenery=15226 draws=214 batches=209 setpass=165",
        "SBBUDGET night-lighthouse-low-final tier=Low unity=Ultra ui=phone renderers=70 tris=81142 skinned=7 particles=71 systems=7 lights=3 audio=16 scenery=9052 draws=158 batches=147 setpass=126",
    };

    public static void Run(Action<bool, string> check)
    {
        var tiers = PerfBudgets.ByTier;
        // L412 round 7 (the Captain's rule): SBBUDGET keeps the worst CLEAN frame. A counter read on a frame that also rendered
        // off screen counts both (proof 50418346571: boss-staged at 2x186 draws on one size), so marked frames are left out;
        // a real spike in a clean frame is a hitch the player sees and fails the gate.
        {
            string Line(long d) => $"SBBUDGET matrix-battle-boss-staged tier=Medium unity=Ultra ui=phone renderers=73 tris=82831 skinned=7 particles=135 systems=4 lights=9 audio=15 scenery=10378 draws={d} batches={d} setpass=150";
            var frames = Enumerable.Range(100, 12).Select(f => (frame: f, value: 186L)).ToList();
            // (a) a real spike in a clean frame: kept, and the gate fails.
            var spiked = frames.Select(x => x.frame == 105 ? (x.frame, 372L) : x).ToList();
            var a = PerfBudgets.CleanWorst(spiked, new (int, int)[0]);
            check(a.worst == 372 && PerfBudgets.Check(Line(a.worst)).Any(o => o.Contains("draws")),
                $"perf budgets: a one-frame spike on a clean frame is kept (worst {a.worst} of {string.Join(",", a.used)}) and fails the draws gate");
            // (b) the same doubled frame marked off screen (a capture or SceneFloor pair, MarkOffscreen: from..from+2): left out.
            var b = PerfBudgets.CleanWorst(spiked, new[] { (105, 107) });
            check(b.worst == 186 && b.used.Count == PerfBudgets.BudgetWindow && !b.used.Contains(372) && !PerfBudgets.Check(Line(b.worst)).Any(o => o.Contains("draws")),
                $"perf budgets: a frame that also rendered off screen is left out (worst {b.worst} of {string.Join(",", b.used)}, window {PerfBudgets.BudgetWindow}) and the shot passes");
            // (c) round 8 (proof 50433533258: frames=366,183,177,...): a slow player draws fewer than 8 frames in the shot's
            // settle, so the window reached the frame the shot was set up in. The shot's window starts after its setup frame
            // plus one (from): the contaminated first frame is left out, and a spike inside the window still fails.
            var setupAt = 104; var contaminated = frames.Select(x => x.frame == setupAt ? (x.frame, 366L) : x).ToList();
            var old = PerfBudgets.CleanWorst(contaminated, new (int, int)[0]);
            var c = PerfBudgets.CleanWorst(contaminated, new (int, int)[0], PerfBudgets.BudgetWindow, setupAt + 2);
            var cSpike = PerfBudgets.CleanWorst(contaminated.Select(x => x.frame == 109 ? (x.frame, 372L) : x).ToList(), new (int, int)[0], PerfBudgets.BudgetWindow, setupAt + 2);
            check(old.worst == 366 && c.worst == 186 && !c.used.Contains(366) && c.used.Count == 6 && cSpike.worst == 372,
                $"perf budgets: the shot's setup frame is left out of its window (without: {old.worst}; with: {c.worst} of {string.Join(",", c.used)}), and a spike inside the window still counts ({cSpike.worst})");
            // (d) round 9: an extra render nobody marked. A frame whose camera renders are not "each screen camera once, nothing
            // off screen" names its cause (PerfBudgets.ExtraRender) and is left out (ShotsMode marks it); one clean render is null.
            {
                var clean1 = PerfBudgets.ExtraRender(new[] { ("ArenaCam", true) });
                var twice = PerfBudgets.ExtraRender(new[] { ("ArenaCam", true), ("ArenaCam", true) });
                var glow = PerfBudgets.ExtraRender(new[] { ("ArenaCam", true), ("BoxGlow", false) });
                var injected = frames.Select(x => x.frame == 107 ? (x.frame, 372L) : x).ToList();
                var dirtyFromSignal = new System.Collections.Generic.List<(int, int)>();
                foreach (var (f, v) in injected) if (PerfBudgets.ExtraRender(f == 107 ? new[] { ("ArenaCam", true), ("BoxGlow", false) } : new[] { ("ArenaCam", true) }) != null) dirtyFromSignal.Add((f, f + 2));
                var d = PerfBudgets.CleanWorst(injected, dirtyFromSignal);
                check(clean1 == null && twice == "ArenaCamx2" && glow == "BoxGlow(offscreen)" && d.worst == 186 && !d.used.Contains(372),
                    $"perf budgets: an unmarked extra render is named by its cause ({twice}; {glow}) and its frame left out (worst {d.worst} of {string.Join(",", d.used)})");
            }

            // (e) round 10 (proof on b4ab8ea2: titan-2 read 185, 0, 367 with one battle render per frame): two renders inside one
            // read interval. A read of 0 carries its render forward and the next value is divided by the renders it covers;
            // two renders counted in one interval are divided too; a one-render spike stays whole and still fails.
            {
                int carry = 0;
                var reads = new[] { (185L, 1), (0L, 1), (367L, 1), (182L, 1), (370L, 2), (372L, 1) };
                var got = reads.Select(r => PerfBudgets.PerRender(r.Item1, r.Item2, ref carry)).ToList();
                var series = got.Select((g, i) => (frame: 200 + i, value: g.value)).ToList();
                var w = PerfBudgets.CleanWorst(series.Take(5).ToList(), new (int, int)[0]);
                var spike = PerfBudgets.CleanWorst(series, new (int, int)[0]);
                check(got[1].value == 0 && got[2].value == 184 && got[2].renders == 2 && got[4].value == 185 && got[4].renders == 2 && w.worst == 185 && spike.worst == 372,
                    $"perf budgets: two renders in one read interval are divided, not counted as one frame (185,0,367 -> {string.Join(",", got.Select(g => g.value))}; worst {w.worst}); a one-render spike stays ({spike.worst})");
                check(PerfBudgets.BudgetMinClean >= 4, "perf budgets: a shot needs at least 4 clean render samples (it waits for them, and fewer fails loudly)");
            }
            var none = PerfBudgets.CleanWorst(frames, new[] { (0, 1000) });
            check(none.worst == -1 && none.used.Count == 0, "perf budgets: with no clean frame the counters read n/a, never a marked frame");
        }
        check(tiers.Length == 4 && PerfBudgets.TierNames.SequenceEqual(new[] { "Low", "Medium", "High", "Ultra" }), "perf budgets: one row per game tier, in Quality.Tiers order");
        bool mono = true;
        for (int t = 1; t < tiers.Length; t++)
        {
            var a = tiers[t - 1]; var b = tiers[t];
            mono &= b.Tris >= a.Tris && b.SceneryTris >= a.SceneryTris && b.Renderers >= a.Renderers && b.Skinned >= a.Skinned && b.Particles >= a.Particles
                    && b.Lights >= a.Lights && b.Audio >= a.Audio && b.Draws >= a.Draws && b.SetPass >= a.SetPass;
        }
        check(mono, "perf budgets: no limit shrinks from a lower tier to a higher one");
        // The particle budget is the effects pool's own cap (SkillFx.SetTier _over: 500/900/1500/2000), so the budget can be met.
        check(tiers.Select(x => x.Particles).SequenceEqual(new[] { 500, 900, 1500, 2000 }), "perf budgets: live particles match the effects pool's cap per tier");
        // 10 heroes on screen at Low (PLAN step 58) plus the Titan must fit.
        check(tiers[0].Skinned >= 11, "perf budgets: Low allows 10 heroes and the Titan (skinned)");

        // Today's real build passes with room to grow.
        var overs = Build848.SelectMany(PerfBudgets.Check).ToList();
        check(overs.Count == 0, "perf budgets: main build 848's worst shots are within budget" + (overs.Count > 0 ? ": " + string.Join("; ", overs) : ""));
        // The render counters: main's worst shots pass the holding lines with 15 % or more to spare (frame-to-frame noise is
        // about 3 %), and the lines sit above the targets the batching work aims for.
        var overs2 = Run47498475808.SelectMany(PerfBudgets.Check).ToList();
        check(overs2.Count == 0, "perf budgets: the first counted build's worst draws and SetPass are within the holding lines" + (overs2.Count > 0 ? ": " + string.Join("; ", overs2) : ""));
        foreach (var l in Run47498475808)
        {
            var f = PerfBudgets.Fields(l); int t = PerfBudgets.TierIndex(f["tier"]); var L = tiers[t];
            double sp = double.Parse(f["setpass"]) / L.SetPass, dr = double.Parse(f["draws"]) / L.Draws;
            check(sp <= 0.87 && dr <= 0.87 && L.SetPass > PerfBudgets.SetPassTarget[t], $"perf budgets: {l.Split(' ')[1]} uses {sp:P0} of {f["tier"]}'s SetPass line and {dr:P0} of its draws (target SetPass {PerfBudgets.SetPassTarget[t]})");
        }
        foreach (var l in Build848)
        {
            var f = PerfBudgets.Fields(l); var L = tiers[PerfBudgets.TierIndex(f["tier"])];
            double room = 1 - double.Parse(f["tris"]) / L.Tris;
            check(room >= 0.3, $"perf budgets: {l.Split(' ')[1]} leaves {room:P0} of its tier's triangles for the art landing next (30% or more)");
        }

        // Each limit fails on its own.
        string Hi(string extra) => "SBBUDGET shot tier=High renderers=10 tris=1000 skinned=1 particles=1 systems=1 lights=1 audio=1 " + extra;
        check(PerfBudgets.Check(Hi("")).Count == 0, "perf budgets: a small High shot passes");
        foreach (var (field, val) in new[] { ("tris", "300001"), ("scenery", "60001"), ("renderers", "201"), ("skinned", "25"), ("particles", "1501"), ("lights", "23"), ("audio", "33"), ("draws", "311"), ("setpass", "201") })
        {
            var o = PerfBudgets.Check(Hi($"{field}={val}").Replace($"{field}=1 ", "").Replace($"{field}=10 ", "").Replace($"{field}=1000 ", ""));
            check(o.Count == 1 && o[0].Contains(field + "=" + val) && o[0].Contains("(High)"), $"perf budgets: {field}={val} on High is one SBOVER ({(o.Count > 0 ? o[0] : "none")})");
        }
        check(PerfBudgets.Check("SBBUDGET shot tier=Low tris=130000 lights=5").Count == 2, "perf budgets: the same shot at Low breaks Low's triangle and light limits");
        check(PerfBudgets.Check(Hi("draws=n/a batches=n/a setpass=n/a")).Count == 0, "perf budgets: a player without render counters (draws=n/a) is not failed for them");
        check(PerfBudgets.Check("SBBUDGET shot tier=? tris=1").Count == 1, "perf budgets: a line without a known game tier fails (L076: never judge a shot whose tier is unknown)");
        check(PerfBudgets.Check("SBBUDGET-SPLIT battle-mid heroes=88299 scenery=16205 other=774").Count == 0 && PerfBudgets.Check("SBTIER High pinned").Count == 0,
              "perf budgets: other lines are not budget lines");

        // Arena life: creatures, plants, wind and one draw per plant kind.
        check(PerfBudgets.Check("SBLIFE battle-mid tier=High creatures=4 plants=192 animated=96 kinds=6 plantDraws=6").Count == 0, "perf budgets: arena life at High's caps passes");
        check(PerfBudgets.Check("SBLIFE battle-mid tier=Low creatures=1 plants=10 animated=0 kinds=2 plantDraws=2").Count == 1, "perf budgets: no animated creatures at Low");
        check(PerfBudgets.Check("SBLIFE battle-mid tier=Medium creatures=2 plants=40 animated=49 kinds=3 plantDraws=3").Count == 1, "perf budgets: Medium's wind-plant cap");
        check(PerfBudgets.Check("SBLIFE battle-mid tier=High creatures=2 plants=40 animated=10 kinds=3 plantDraws=40").Count == 1, "perf budgets: plants drawn one by one (not instanced or batched) fail");
        check(PerfBudgets.CreatureCap.Length == 4 && PerfBudgets.PlantCap.Length == 4 && PerfBudgets.AnimatedPlantCap.Length == 4 && PerfBudgets.CreatureCap[0] == 0 && PerfBudgets.AnimatedPlantCap[0] == 0,
              "perf budgets: arena-life caps per tier, nothing animated at Low");

        // Frame cost before/after in one build. Night lighting's shipped numbers (NIGHT_LIGHTING.md section 8) pass; a heavier one fails.
        string Cost(string feat, string tier, float b, float a) => PerfBudgets.FrameCostLine(feat, "case", tier, b, a);
        check(PerfBudgets.Check(Cost("night-lights", "High", 180, 205)).Count == 0 && PerfBudgets.Check(Cost("night-lights", "Medium", 100, 117)).Count == 0
              && PerfBudgets.Check(Cost("night-lights", "Low", 57, 59)).Count == 0, "perf budgets: night lighting as shipped (+14 % High, +17 % Medium, +3 % Low) passes");
        check(PerfBudgets.Check(Cost("night-lights", "High", 180, 220)).Count == 1 && PerfBudgets.Check(Cost("night-lights", "Low", 57, 62)).Count == 1,
              "perf budgets: night lighting over +20 % (High) or +5 % (Low) fails");
        check(PerfBudgets.Check(Cost("dof", "Medium", 100, 110)).Count == 1 && PerfBudgets.Check(Cost("dof", "High", 100, 114)).Count == 0, "perf budgets: depth of field costs nothing below High, up to 15 % on High");
        check(PerfBudgets.Check(Cost("hair-fade", "High", 100, 106)).Count == 1 && PerfBudgets.Check(Cost("arena-life", "Low", 100, 104)).Count == 1 && PerfBudgets.Check(Cost("battle-lighting", "High", 100, 110)).Count == 0,
              "perf budgets: hair fade over 5 %, arena life over 3 % at Low fail; battle lighting at 10 % passes");
        check(PerfBudgets.Check(Cost("new-thing", "High", 100, 101)).Count == 1, "perf budgets: a feature without a declared frame budget fails until it has one");
        check(new[] { "night-lights", "battle-lighting", "arena-life", "dof", "hair-fade", "arena-floor" }.All(x => PerfBudgets.Features.Contains(x)), "perf budgets: every feature landing soon has a frame budget");
        // The arena floor (review A2): its own row, almost free on Low; its draws, triangles and texture memory inside the review's budget.
        check(PerfBudgets.MaxCostRatio("arena-floor", 0) > 0 && PerfBudgets.MaxCostRatio("arena-floor", 0) <= 1.03f && Enumerable.Range(0, 4).All(t => PerfBudgets.MaxCostRatio("arena-floor", t) > 0 && PerfBudgets.MaxCostRatio("arena-floor", t) <= 1.06f)
              && PerfBudgets.Check(Cost("arena-floor", "Low", 100, 104)).Count == 1 && PerfBudgets.Check(Cost("arena-floor", "High", 100, 105)).Count == 0,
              "perf budgets: arena-floor has a frame-cost row (x1.03 Low, at most x1.06 above)");
        check(ArenaFloor.Draws(0) <= ArenaFloor.MaxDrawsLow && Enumerable.Range(1, 3).All(t => ArenaFloor.Draws(t) <= ArenaFloor.MaxDraws)
              && Enumerable.Range(0, 4).All(t => ArenaFloor.MaxAddedTris(t) <= ArenaFloor.MaxTris && ArenaFloor.TextureBytes(t) <= ArenaFloor.MaxTextureBytes)
              && ArenaFloor.ClutterCount[0] == 0 && ArenaFloor.Px[0] < ArenaFloor.Px[1],
              $"perf budgets: arena floor +{ArenaFloor.Draws(0)}/{ArenaFloor.Draws(2)} draws (Low/High), at most {ArenaFloor.MaxAddedTris(2)} triangles, {ArenaFloor.TextureBytes(2) / 1e6:0.00} MB texture; Low: a softer floor and no clutter");
        check(PerfBudgets.Check("SBFRAMECOST dof case tier=High").Count == 1, "perf budgets: a frame-cost line without its times fails");
        // Low's battle-effect cap (review A2 round 8, L436): 8 effect renderers alive at once on Low, none above; every spawn path
        // that makes an effect renderer asks FxBudget, and the budget log shows what it dropped.
        {
            string d = System.AppContext.BaseDirectory, fb = null, sk = null, vf = null, sh = null, ar = null, sc = null, cv = null;
            for (int i = 0; i < 8 && d != null && fb == null; i++, d = System.IO.Path.GetDirectoryName(d))
            {
                var c = System.IO.Path.Combine(d, "Assets", "Sigilbound", "Client");
                if (System.IO.File.Exists(System.IO.Path.Combine(c, "FxBudget.cs")))
                {
                    fb = System.IO.File.ReadAllText(System.IO.Path.Combine(c, "FxBudget.cs")); sk = System.IO.File.ReadAllText(System.IO.Path.Combine(c, "SkillFx.cs"));
                    vf = System.IO.File.ReadAllText(System.IO.Path.Combine(c, "Vfx.cs")); sh = System.IO.File.ReadAllText(System.IO.Path.Combine(c, "ShotsMode.cs")); ar = System.IO.File.ReadAllText(System.IO.Path.Combine(c, "Arena.cs")); sc = System.IO.File.ReadAllText(System.IO.Path.Combine(c, "Scenery.cs")); cv = System.IO.File.ReadAllText(System.IO.Path.Combine(c, "CharacterView.cs"));
                }
            }
            int Count(string t, string w) { int n = 0; for (int i = t.IndexOf(w); i >= 0; i = t.IndexOf(w, i + 1)) n++; return n; }
            check(PerfBudgets.LowFxRenderers == 8 && fb != null && fb.Contains("if (tier > 0) { r.enabled = true; return true; }") && fb.Contains("|| _live.Count < PerfBudgets.LowFxKeyRenderers;")
                  && Count(sk, "FxBudget.Admit(") == 4 && Count(vf, "FxBudget.Admit(") == 2 && sh.Contains("SBFXCAP {name} dropped={FxBudget.Dropped} kept={FxBudget.Kept} cap={PerfBudgets.LowFxRenderers}/{PerfBudgets.LowFxKeyRenderers} kept/dropped {FxBudget.Counts()}")
                  && fb.Contains("int i = _live.FindIndex(x => x.K == Kind.Extra);") && sk.Contains("tr.emitting = true; FxBudget.Admit(tr, FxBudget.Kind.Path);") && sk.Contains("lr.colorGradient = g; FxBudget.Admit(lr, FxBudget.Kind.Path);")
                  && sk.Contains("var kind = (tex == _rune || tex == _ring) && !alpha ? FxBudget.Kind.Ring : FxBudget.Kind.Extra;") && fb.Contains("extras < (keys ? PerfBudgets.LowFxExtrasWithKeys : PerfBudgets.LowFxRenderers)") && fb.Contains("while (extras > 0 && (extras > PerfBudgets.LowFxExtrasWithKeys || _live.Count >= PerfBudgets.LowFxKeyRenderers))") && PerfBudgets.LowFxKeyRenderers == 10 && PerfBudgets.LowFxExtrasWithKeys == 4 && !sk.Contains("d.R.enabled = true") && Count(sk, "FxBudget.Allowed(d.R)") == 3,
                  "perf budgets: Low caps battle-effect renderers at 8 alive (FxBudget: SkillFx decals, pillars, domes, trails, lines; Vfx bursts and slashes), Medium and up uncapped; trails, beams and lines and every cast, hit and ground ring are kept first (up to 10 alive, extras trimmed to 4 while they are, L448) and take the place of the oldest extra piece, L444, L447; SBFXCAP logged by kind");
            // Low's camera-hidden props are High's (review A2 round 17, L446): the hide passes skip the merged renderers and test every
            // piece by its own bounds, exactly as on High; a hidden piece is left out when the groups are rebuilt after each pass,
            // and the pieces stay readable (not static-batched) for that.
            check(sc.Contains("mr.forceRenderingOff = merge;") && sc.Contains("if (merge && mr.enabled)") && sc.Contains("old.gameObject.SetActive(false); Object.Destroy(old.gameObject);")
                  && Count(ar, "if (r.GetComponent<LowMergeParts>() != null) continue;") == 2 && Count(ar, "Remerge();") == 4 && ar.Contains("if (!_scenery || !_framedBattle) { Remerge(); return; }")
                  && ar.Contains("if (mr.GetComponentInParent<SceneryMerge>() != null || mr.GetComponent<LowMergeParts>() != null) continue;") && !ar.Contains("SplitMerged")
                  && sh.Contains("!r.isVisible || r.forceRenderingOff) continue;"),
                  "perf budgets: on Low the battle camera hides the same props as on High: each merged piece is tested alone, a hidden piece leaves its group when the group is rebuilt after every hide pass (L446)");
            // an unlit turn ring is switched off, not drawn at alpha 0 (L449): Low counts every drawn renderer
            check(cv.Contains("r.enabled = c.HasValue && c.Value.a > 0;") && cv.Contains("view.Ring.GetComponent<Renderer>().enabled = false;"),
                  "perf budgets: units' unlit turn rings are switched off, not drawn invisible (L449)");
            // a target's rings and shield dome are never dropped on Low (L450); the floor draws before the field (L451)
            check(fb.Contains("ok = kind == Kind.Ring || _live.Count < PerfBudgets.LowFxKeyRenderers;") && sk.Contains("Take(_domes, PrimitiveType.Sphere, \"Dome\", _pillar, FxBudget.Kind.Ring)")
                  && sc.Contains("_arenaFloorMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry - 1;") && ar.Contains("SBHIDE battle tier="),
                  "perf budgets: Low keeps every target's rings and shield domes, the arena floor draws before the field, and the battle camera's hidden props are logged (L450, L451)");
        }

        // Depth of field policy: hero page close-up only, High and up, never in a battle; Bokeh only on Ultra.
        check(!PerfBudgets.DofAllowed(1, true, false) && PerfBudgets.DofAllowed(2, true, false) && !PerfBudgets.DofAllowed(3, true, true) && !PerfBudgets.DofAllowed(3, false, false),
              "perf budgets: depth of field on the hero page at High/Ultra only, never in battle");
        check(!PerfBudgets.DofBokeh(2) && PerfBudgets.DofBokeh(3), "perf budgets: Bokeh depth of field only on Ultra (Gaussian on High)");

        // APK plan per art stage: every running total stays under the wall minus the safety margin.
        double run = 0, worst = 0; string worstAt = "";
        foreach (var (stage, mb) in PerfBudgets.ApkPlan) { run += mb; if (run > worst) { worst = run; worstAt = stage; } }
        // The plan's order is the release order: savings stages must land before the growth stages after them. If every growth
        // stage landed first, the APK would reach the figure in the message (why the order matters: PERF_BUDGETS.md section 2).
        double growthFirst = PerfBudgets.ApkPlan.Sum(s => Math.Max(0, s.mb));
        check(PerfBudgets.ApkPlan[0].mb > 150 && worst <= PerfBudgets.ApkWallMB - PerfBudgets.ApkSafetyMB,
              $"perf budgets: APK plan peaks at {worst:0.0} MB after \"{worstAt}\", ends at {run:0.0} MB (wall {PerfBudgets.ApkWallMB} - safety {PerfBudgets.ApkSafetyMB}); all growth before any saving would reach {growthFirst:0.0} MB");

        // Audio in the APK estimate (Core/AudioSize, L194): calibrated on build 848, and a new clip moves the estimate.
        {
            string adir = AppContext.BaseDirectory;
            for (int k = 0; k < 8 && adir != null && !Directory.Exists(Path.Combine(adir, "Assets", "Resources", "Audio")); k++) adir = Path.GetDirectoryName(adir);
            if (adir != null)
            {
                var clips = AudioSize.Scan(Path.Combine(adir, "Assets", "Resources", "Audio"));
                int oggs = Directory.GetFiles(Path.Combine(adir, "Assets", "Resources", "Audio"), "*.ogg").Length;
                long est = AudioSize.Estimate(Path.Combine(adir, "Assets", "Resources", "Audio"));
                check(clips.Count == oggs && clips.All(c => c.seconds > 0 && c.channels is 1 or 2), $"perf budgets: every clip's length and channels read from its Ogg headers ({clips.Count} of {oggs})");
                // Build 848's calibration +-25%, plus the approved audio growth since then (AudioSize.AudioAllowance) on the high side.
                check(est > 0.75 * AudioSize.MeasuredBuild848 && est < 1.25 * AudioSize.MeasuredBuild848 + AudioSize.AudioAllowance,
                      $"perf budgets: audio estimate {est / 1e6:0.00} MB for {clips.Count} clips, {clips.Sum(c => c.seconds):0} s (build 848's APK had {AudioSize.MeasuredBuild848 / 1e6:0.00} MB, plus a {AudioSize.AudioAllowance / 1e6:0.0} MB approved allowance; recalibrate AudioSize.Scale from the real APK when this drifts)");
            }
            // A 10 s stereo one-shot at quality 0.5 (a hit: Core/AudioQuality keeps hits at 0.5) adds about 90 KB; a mono 22 kHz voice line of 2 s about 9 KB.
            double add = AudioSize.RawBytes("sfx_hit_new.ogg", 10, 2) * AudioSize.Scale;
            check(add > 80_000 && add < 100_000, $"perf budgets: a 10 s stereo effect adds {add / 1000:0} KB to the APK estimate");
            var ogg = new byte[58]; // one Ogg page holding a Vorbis identification header: 2 channels, 22050 Hz, granule 44100
            Encoding.ASCII.GetBytes("OggS").CopyTo(ogg, 0); BitConverter.GetBytes(44100L).CopyTo(ogg, 6); ogg[26] = 1; ogg[27] = 30;
            ogg[28] = 1; Encoding.ASCII.GetBytes("vorbis").CopyTo(ogg, 29); ogg[39] = 2; BitConverter.GetBytes(22050u).CopyTo(ogg, 40);
            var pr = AudioSize.Probe(ogg);
            check(pr != null && Math.Abs(pr.Value.seconds - 2) < 1e-9 && pr.Value.channels == 2 && AudioSize.Probe(new byte[40]) == null, "perf budgets: the Ogg probe reads length and channels, and refuses a non-Ogg file");
        }

        // Source wiring: the real build checks its lines, the smoke gate fails on SBOVER, depth of field goes through the policy.
        string root = AppContext.BaseDirectory;
        for (int k = 0; k < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); k++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "perf budgets: client sources not found here (skipped)"); return; }
        string client = Path.Combine(root, "Assets", "Sigilbound", "Client");
        string shots = File.ReadAllText(Path.Combine(client, "ShotsMode.cs"));
        check(shots.Contains("PerfBudgets.FrameCostLine(\"arena-floor\""), "perf budgets: the lighting tour logs the arena floor's before/after frame cost (SBFRAMECOST arena-floor)");
        int lb = shots.IndexOf("void LogBudget(", StringComparison.Ordinal), bl = shots.IndexOf("void BudgetLog(", StringComparison.Ordinal);
        check(lb > 0 && bl > 0 && shots.IndexOf("BudgetLog($\"SBBUDGET {name}", lb, StringComparison.Ordinal) > lb
              && shots.IndexOf("PerfBudgets.Check(line)", bl, StringComparison.Ordinal) > bl && shots.Contains("ShotLog(\"SBOVER \" + o)"),
              "perf budgets: ShotsMode checks every SBBUDGET line and logs SBOVER for each broken limit");
        check(shots.Contains("draws={Rc(_bDraws)}") && shots.Contains("\"Draw Calls Count\"") && shots.Contains("scenery={scenery}"), "perf budgets: SBBUDGET carries scenery triangles and the render counters");
        check((shots.Contains("PerfBudgets.FrameCostLine(\"night-lights\"") || shots.Contains("PerfBudgets.FrameCostLine(\"battle-lighting\"")) && shots.Contains("SBBUDGETS checked="), "perf budgets: the night/lighting tour logs its frame cost (night-lights, or battle-lighting after #111), and every tour ends with an SBBUDGETS summary");
        {
            // Stage 16 candidate SBOVER (boss-heal-staged 214 renderers over High's 200): the staged heal was measured on top of
            // the hits' leftover numbers. It is now staged on a clear screen, so only what it stages is counted.
            int sh = shots.IndexOf("if (!healSeen && Battle.InProgress)", StringComparison.Ordinal), st = sh < 0 ? -1 : shots.IndexOf("Battle.StageHeals();", sh, StringComparison.Ordinal);
            int cl = sh < 0 ? -1 : shots.IndexOf("Vfx.I.ClearNumbers();", sh, StringComparison.Ordinal);
            check(sh > 0 && cl > sh && st > cl, "perf budgets: the boss-heal tour stages its heal only after the earlier numbers have cleared");
        }
        var repo = Path.GetDirectoryName(root);
        var smoke =Path.Combine(repo ?? "", "tools", "unity-smoke-check.sh");
        if (File.Exists(smoke))
        {
            var sh = File.ReadAllText(smoke);
            check(sh.Contains("'^SBOVER '") && sh.Contains("find \"$DIR\" -name shots.log") && sh.Contains("no SBBUDGETS line"), "perf budgets: the smoke gate fails on any SBOVER line under the tour and on a missing SBBUDGETS summary");
        }
        var dofUsers = Directory.GetFiles(client, "*.cs").Where(f => File.ReadAllText(f).Contains("DepthOfField")).ToList();
        check(dofUsers.All(f => File.ReadAllText(f).Contains("PerfBudgets.DofAllowed")),
              "perf budgets: any depth-of-field code asks PerfBudgets.DofAllowed" + (dofUsers.Count == 0 ? " (none yet)" : ": " + string.Join(", ", dofUsers.Select(Path.GetFileName))));

        // Fine hair fade data in the shipped models: TEXCOORD_2 unorm16 and within the bytes budget per hero and for the roster.
        var hd = Path.Combine(root, "Assets", "StreamingAssets", "Models", "heroes_hd");
        if (!Directory.Exists(hd)) { check(true, "perf budgets: StreamingAssets/Models not prepared here (hair data skipped)"); return; }
        long roster = 0; int withHair = 0; var badHair = new System.Collections.Generic.List<string>();
        foreach (var z in Directory.GetFiles(hd, "*_HD.glbz"))
        {
            byte[] glb;
            try { glb = ModelPack.Open(File.ReadAllBytes(z)); } catch (Exception) { continue; }
            var (has, unorm16, bytes) = HairData(glb);
            if (!has) continue;
            withHair++; roster += bytes;
            if (!unorm16) badHair.Add(Path.GetFileName(z) + " TEXCOORD_2 not unorm16");
            if (bytes > PerfBudgets.HairBytesPerHero) badHair.Add($"{Path.GetFileName(z)} {bytes / 1000} KB");
        }
        // every hero in HairTint.txt must be found, or this check has gone blind (it did when the data left COLOR_0)
        int tinted = File.ReadAllLines(Path.Combine(root, "Assets", "Resources", "HairTint.txt")).Count(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith("#"));
        check(withHair == tinted, $"perf budgets: the hair data check finds every hero in HairTint.txt ({withHair} of {tinted})");
        check(badHair.Count == 0 && roster <= PerfBudgets.HairBytesRoster,
              $"perf budgets: fine hair fade data on {withHair} heroes, {roster / 1e6:0.00} MB compressed (budget {PerfBudgets.HairBytesPerHero / 1000} KB a hero, {PerfBudgets.HairBytesRoster / 1e6:0.0} MB in all)" + (badHair.Count > 0 ? ": " + string.Join(", ", badHair.Take(5)) : ""));
    }


    // Whether a mesh carries the hair fade layer (TEXCOORD_1 and TEXCOORD_2 together), whether TEXCOORD_2 is normalized unsigned shorts,
    // and the gzipped size of those two attributes' bytes (what they add to the shipped file, roughly).
    static (bool has, bool unorm16, long bytes) HairData(byte[] glb)
    {
        int jsonLen = BitConverter.ToInt32(glb, 12), bin = 20 + jsonLen + 8;
        using var doc = System.Text.Json.JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, jsonLen));
        var r = doc.RootElement;
        if (!r.TryGetProperty("meshes", out var meshes)) return (false, true, 0);
        var accs = r.GetProperty("accessors"); var views = r.GetProperty("bufferViews");
        bool has = false, unorm16 = true; long bytes = 0;
        foreach (var m in meshes.EnumerateArray())
            foreach (var p in m.GetProperty("primitives").EnumerateArray())
            {
                var at = p.GetProperty("attributes");
                if (!at.TryGetProperty("TEXCOORD_1", out var uv1) || !at.TryGetProperty("TEXCOORD_2", out var col)) continue;
                has = true;
                var ca = accs[col.GetInt32()];
                unorm16 &= ca.GetProperty("componentType").GetInt32() == 5123 && ca.TryGetProperty("normalized", out var nz) && nz.GetBoolean();
                foreach (var ai in new[] { uv1.GetInt32(), col.GetInt32() })
                {
                    var a = accs[ai];
                    if (!a.TryGetProperty("bufferView", out var bvi)) continue;
                    var v = views[bvi.GetInt32()];
                    // attributes can share one interleaved view: take only this one's own bytes out of it
                    int Num(System.Text.Json.JsonElement e, string k, int d) => e.TryGetProperty(k, out var x) ? x.GetInt32() : d;
                    int size = 2 * (a.GetProperty("componentType").GetInt32() == 5126 ? 4 : 2), step = Num(v, "byteStride", size), n = a.GetProperty("count").GetInt32();
                    int off = bin + Num(v, "byteOffset", 0) + Num(a, "byteOffset", 0);
                    if (off + (n - 1) * step + size > glb.Length) continue;
                    using var ms = new MemoryStream();
                    using (var gz = new GZipStream(ms, CompressionLevel.SmallestSize, true)) for (int k = 0; k < n; k++) gz.Write(glb, off + k * step, size);
                    bytes += ms.Length;
                }
            }
        return (has, unorm16, bytes);
    }
}
