// Performance budgets per quality tier, and the check every budget line goes through (docs/sigilbound/standards/PERF_BUDGETS.md).
// Unity-free so Tests~ checks it (PerfBudgetTests) and the real build runs the same code: ShotsMode passes each SBBUDGET,
// SBLIFE and SBFRAMECOST line to Check and logs "SBOVER <why>" for every limit it breaks; tools/unity-smoke-check.sh fails
// the build on any SBOVER line. Counts (triangles, renderers, lights...) are exact on the CI runner; frame times are not
// (software GL, L096), so time budgets are ratios measured before/after in one build ("SBFRAMECOST").
// Changing a number here is a budget decision: say why in PERF_BUDGETS.md and in the PR.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Sigilbound.Core
{
    public static class PerfBudgets
    {
        public static readonly string[] TierNames = { "Low", "Medium", "High", "Ultra" };

        public sealed class Limits
        {
            public int Tris, SceneryTris, Renderers, Skinned, Particles, Lights, Audio, Draws, SetPass;
        }

        // Per game tier (Quality.Tiers order). Measured on main build 848 (run 47474305681), the worst shot per tier:
        // High tris 139k (boss), renderers 136, skinned 7, particles 498 (titan-1), lights 9 (main tour; 20 in the night tour's
        // pyre); Medium tris 87k, renderers 126, particles 479, lights 9; Low tris 51k, renderers 38, particles 64, lights 2.
        // Reference phones: High = Galaxy S26+ at 60 fps, Low = Note20-class at 30 fps (PERF_QA_STANDARD.md section 1).
        // Draws and SetPass are HOLDING lines, not targets: the first build that logged the render counters (run 47498475808)
        // measured draws 254 / 214 / 158 and SetPass 153 / 165 / 126 (High / Medium / Low, worst shot), and the first guesses
        // (SetPass 120 / 90 / 60) failed that build on today's main content (L207). The lines are the measured worst plus about
        // 20 %, so they stop growth without blocking main. SetPassTarget is where the batching work should bring them; lower
        // the lines as it lands, and re-set them from an S26+ phone check when one exists.
        public static readonly Limits[] ByTier =
        {
            new Limits { Tris = 120_000, SceneryTris = 30_000, Renderers = 90,  Skinned = 16, Particles = 500,  Lights = 4,  Audio = 24, Draws = 190, SetPass = 150 }, // Low
            new Limits { Tris = 200_000, SceneryTris = 45_000, Renderers = 160, Skinned = 20, Particles = 900,  Lights = 10, Audio = 24, Draws = 260, SetPass = 200 }, // Medium
            new Limits { Tris = 300_000, SceneryTris = 60_000, Renderers = 200, Skinned = 24, Particles = 1500, Lights = 22, Audio = 32, Draws = 310, SetPass = 200 }, // High
            new Limits { Tris = 400_000, SceneryTris = 80_000, Renderers = 260, Skinned = 28, Particles = 2000, Lights = 22, Audio = 32, Draws = 400, SetPass = 240 }, // Ultra
        };

        // Where SetPass should end up per tier once heroes share materials and the UI batches (follow-up, PERF_BUDGETS.md 3d).
        public static readonly int[] SetPassTarget = { 60, 90, 120, 150 };

        // Frame cost of one feature, measured before/after in the same build at the same shot: after/before median frame ms.
        // A feature without a row fails (declare its budget first). Low pays (almost) nothing for any optional feature.
        static readonly Dictionary<string, float[]> CostRatio = new Dictionary<string, float[]>
        {
            //                        Low    Medium High   Ultra
            ["night-lights"]     = new[] { 1.05f, 1.20f, 1.20f, 1.25f }, // step 151 C + edge glow: CI +14-16 % on fire stages
            ["battle-lighting"]  = new[] { 1.05f, 1.10f, 1.10f, 1.12f }, // PR #111 key light, shadow distance, flare props
            ["arena-life"]       = new[] { 1.03f, 1.08f, 1.10f, 1.12f }, // plants and creatures in the arena
            ["dof"]              = new[] { 1.02f, 1.02f, 1.15f, 1.25f }, // hero-page close-up depth of field (off below High)
            ["hair-fade"]        = new[] { 1.03f, 1.05f, 1.05f, 1.05f }, // fine hair fade (PR #129), hero close-up
            ["arena-floor"]      = new[] { 1.03f, 1.05f, 1.06f, 1.06f }, // sharp arena floor + one clutter mesh (review A2): +1 draw Low, +2 above
        };

        // The arena scenery's share of Low's 90 renderers (Core/SceneGen.SceneryRenderers, checked per stop in SceneGenTests).
        // light-deep-low (8-3) logged 111 renderers before PR #249 and 124 after it, with about 63 of them scenery; heroes,
        // their outlines and skill effects took the rest (about 60). Low merges small and far scenery (SceneGen.MergeGroup).
        public const int LowSceneryRenderers = 30;

        // Low only: battle-effect pieces with a renderer alive at once (Client/FxBudget, L448). Deep's mid-cast peak was 140 with
        // about 27 effect renderers; with Low scenery merged (about 24) and this cap the peak stays inside the 90 above.
        public const int LowFxRenderers = 8;
        // Low: the readable pieces (trails, beams and lines from caster to target, the cast's and each target's hit or ground
        // rings) may fill up to this many effect pieces alive at once; extras (sparks, puffs, domes, pillars, bursts) only up to
        // LowFxRenderers, and only LowFxExtrasWithKeys while a path or ring is alive, going first (Client/FxBudget, L459, L460).
        // Measured: at 16 the night tour's deep mid-cast logged 91 renderers (light-deep-low-before, build 50425333343, over
        // the 90); at 10, 84 before and 88 after (build 50433107027). Of the 88, 20 were unit quads: 7 contact shadows, 6 Hollow
        // eyes and 7 turn rings drawn at alpha 0 while unlit. Unlit turn rings are now switched off (CharacterView.SetHighlight,
        // L461), about 5-6 fewer: build 50440858082 then peaked at 75 on Low (render counters now per battle-camera render,
        // #272; renderer counts are unaffected). Rings and shield domes are no longer dropped (L462): 8 more at most there,
        // about 83 at the deep's peak, under the lead's 85.
        public const int LowFxKeyRenderers = 10, LowFxExtrasWithKeys = 4;

        // The campaign map's CPU time in its IMGUI Layout pass (no drawing in that pass, so not the software-GL noise of L096),
        // from the matrix tour's "SBMAPCOST <shot> tier=.. open=.. pass=.. passes=.." line (L370). open: the pass that lays the
        // labels out (once per screen size, act and progress); pass: the median of the passes that reuse them. Laying the labels
        // out on every pass cost 14-28 ms a pass on a desktop CPU (builds 1800-1873): MapPassMs fails that on any runner.
        // open is a re-layout after the cache is cleared, with the code already JIT-warm (not a first-launch open).
        // MapOpenMs is a generous holding line from the phone estimate (about 60-150 ms); tighten it from the first CI numbers.
        public const double MapPassMs = 8, MapOpenMs = 400;

        public static float MaxCostRatio(string feature, int tier) =>
            feature != null && CostRatio.TryGetValue(feature, out var r) && tier >= 0 && tier < r.Length ? r[tier] : 0f;
        public static IEnumerable<string> Features => CostRatio.Keys;

        // Arena life (plants and creatures): caps per tier. Plants are instanced or batched: one draw per plant kind.
        public static readonly int[] CreatureCap = { 0, 2, 4, 6 };       // animated (skinned or rigid-animated) creatures on screen
        public static readonly int[] PlantCap = { 32, 96, 192, 256 };    // plant instances in view
        public static readonly int[] AnimatedPlantCap = { 0, 48, 96, 128 }; // plants with wind motion (vertex shader only)

        // Depth of field: the hero page's close-up only, never in a battle; Gaussian at half resolution on High, Bokeh only on Ultra.
        public static bool DofAllowed(int tier, bool heroPage, bool battle) => heroPage && !battle && tier >= 2;
        public static bool DofBokeh(int tier) => tier >= 3;

        // Fine hair fade data (PR #129/#130): COLOR_0 unorm8, TEXCOORD_1 float2; shipped bytes per hero and for the roster.
        public const long HairBytesPerHero = 60_000, HairBytesRoster = 2_500_000;

        // APK: the hard wall (Play's base limit is 200 MB; ours is 190), the warning line, and the art reserve every stage plans in.
        public const double ApkWallMB = 190.0, ApkWarnMB = 180.0, ApkSafetyMB = 1.5;

        public static int TierIndex(string name) => Array.IndexOf(TierNames, name);

        // L412 round 7 (the Captain's rule): a render counter read on a frame that also did off-screen rendering (a screenshot
        // capture, a readback, a with/without floor measure) counts both, so SBBUDGET measures only clean frames and keeps the
        // worst one: a real one-frame spike is a hitch the player sees. samples are (frame, value) oldest first; dirty are
        // inclusive frame ranges; the last `window` clean samples with a value are used. worst -1: none clean.
        public const int BudgetWindow = 8;
        // L412 round 10 (proof on b4ab8ea2: titan-2 samples 185, 0, 367 while every frame rendered the battle camera once):
        // a recorder read is not one frame. A read can land before its frame's counters are in (it reads 0) and the next
        // read then holds two renders (367). So each read is paired with the battle-camera renders counted since the last
        // read: a read of 0 carries its renders forward, and a value is divided by the renders it covers. renders is that
        // count (1 = a clean single-render sample). A genuine one-render spike is kept whole.
        public const int BudgetMinClean = 4;
        public static (long value, int renders) PerRender(long raw, int renders, ref int carry)
        {
            if (raw <= 0) { carry += renders; return (0, 0); }
            int n = renders + carry; carry = 0;
            if (n <= 1) return (raw, n);   // n 0: a value with no counted render (logged r0)
            return ((raw + n / 2) / n, n);
        }
        // L412 round 9 (the Captain: an exclusion list built from the renders you know about misses the ones you don't): the
        // positive signal. Every camera render of a frame is recorded (name, to the screen or not); a clean frame renders
        // each screen camera at most once and nothing off screen. Returns the cause of an extra render, or null when clean.
        public static string ExtraRender(IReadOnlyList<(string cam, bool toScreen)> renders)
        {
            if (renders == null || renders.Count == 0) return null;
            var seen = new Dictionary<string, int>(); var why = new List<string>();
            foreach (var (cam, toScreen) in renders)
            {
                if (!toScreen) { why.Add(cam + "(offscreen)"); continue; }
                seen[cam] = seen.TryGetValue(cam, out var n) ? n + 1 : 1;
            }
            foreach (var kv in seen) if (kv.Value > 1) why.Add($"{kv.Key}x{kv.Value}");
            return why.Count > 0 ? string.Join("+", why) : null;
        }
        public static (long worst, List<long> used) CleanWorst(IReadOnlyList<(int frame, long value)> samples, IReadOnlyList<(int from, int to)> dirty, int window = BudgetWindow, int from = int.MinValue)
        {
            var used = new List<long>();
            for (int i = samples.Count - 1; i >= 0 && used.Count < window; i--)
            {
                var (f, v) = samples[i];
                if (v <= 0 || f < from) continue;   // round 8: only the shot's own settled frames (from), never its setup frame
                bool off = false;
                foreach (var (a, b) in dirty) if (f >= a && f <= b) { off = true; break; }
                if (!off) used.Insert(0, v);
            }
            long worst = -1; foreach (var v in used) worst = Math.Max(worst, v);
            return (worst, used);
        }

        // "key=value" fields of a log line (the first two words are the tag and the shot name).
        public static Dictionary<string, string> Fields(string line)
        {
            var d = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(line)) return d;
            foreach (var w in line.Split(' '))
            {
                int eq = w.IndexOf('=');
                if (eq > 0 && eq < w.Length - 1) d[w.Substring(0, eq)] = w.Substring(eq + 1);
            }
            return d;
        }

        static bool Num(Dictionary<string, string> f, string k, out double v)
        {
            v = 0;
            return f.TryGetValue(k, out var s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }

        // Every budget the line breaks, as "<shot> <what> <value> over <limit> (<tier>)". Lines this check does not know return none.
        // A missing field (draws=n/a on a player without render counters) is not checked.
        public static List<string> Check(string line)
        {
            var over = new List<string>();
            if (string.IsNullOrEmpty(line)) return over;
            var words = line.Split(' ');
            if (words.Length < 2) return over;
            string tag = words[0], shot = words[1];
            var f = Fields(line);
            f.TryGetValue("tier", out var tierName);
            int tier = TierIndex(tierName ?? "");
            if (tag == "SBBUDGET" || tag == "SBLIFE" || tag == "SBFRAMECOST" || tag == "SBMAPCOST")
                if (tier < 0) { over.Add($"{shot} has no known tier (tier={tierName ?? "missing"})"); return over; }

            void Max(string key, double limit)
            {
                if (Num(f, key, out var v) && v > limit) over.Add($"{shot} {key}={v.ToString(CultureInfo.InvariantCulture)} over {limit.ToString(CultureInfo.InvariantCulture)} ({TierNames[tier]})");
            }

            if (tag == "SBBUDGET")
            {
                var L = ByTier[tier];
                Max("tris", L.Tris); Max("scenery", L.SceneryTris); Max("renderers", L.Renderers); Max("skinned", L.Skinned);
                Max("particles", L.Particles); Max("lights", L.Lights); Max("audio", L.Audio); Max("draws", L.Draws); Max("setpass", L.SetPass);
            }
            else if (tag == "SBLIFE")
            {
                // "SBLIFE <shot> tier=High creatures=2 plants=120 animated=60 kinds=6 plantDraws=6"
                Max("creatures", CreatureCap[tier]); Max("plants", PlantCap[tier]); Max("animated", AnimatedPlantCap[tier]);
                if (Num(f, "kinds", out var kinds) && Num(f, "plantDraws", out var draws) && draws > kinds)
                    over.Add($"{shot} plantDraws={draws} over kinds={kinds}: plants must be instanced or batched, one draw per kind ({TierNames[tier]})");
            }
            else if (tag == "SBMAPCOST")
            {
                // "SBMAPCOST campaign-act1 tier=Medium open=35.2 pass=0.6 passes=30" (ms of CPU in the map's Layout pass)
                if (!Num(f, "passes", out var n) || n < 1 || !Num(f, "open", out var o) || o < 0 || !Num(f, "pass", out var p) || p < 0)
                    over.Add($"{shot} map cost not measured: no layout or no reusing pass (map not drawn, or its labels laid out on every pass)");
                else
                {
                    if (o > MapOpenMs) over.Add($"{shot} map open={o.ToString("0.0", CultureInfo.InvariantCulture)} ms over {MapOpenMs.ToString(CultureInfo.InvariantCulture)} (labels laid out)");
                    if (p > MapPassMs) over.Add($"{shot} map pass={p.ToString("0.0", CultureInfo.InvariantCulture)} ms over {MapPassMs.ToString(CultureInfo.InvariantCulture)} (per IMGUI pass: is something laid out every frame?)");
                }
            }
            else if (tag == "SBFRAMECOST")
            {
                // "SBFRAMECOST <feature> <shot> tier=High before=180.0 after=205.0" (median frame ms, same build, same shot)
                string feature = shot, where = words.Length > 2 ? words[2] : "";
                float max = MaxCostRatio(feature, tier);
                if (max <= 0) { over.Add($"{feature} {where} has no frame-cost budget (add it to PerfBudgets and PERF_BUDGETS.md)"); return over; }
                if (Num(f, "before", out var b) && Num(f, "after", out var a) && b > 0)
                {
                    double r = a / b;
                    if (r > max) over.Add($"{feature} {where} costs x{r.ToString("0.00", CultureInfo.InvariantCulture)} over x{max.ToString("0.00", CultureInfo.InvariantCulture)} ({TierNames[tier]})");
                }
                else over.Add($"{feature} {where} has no before/after frame times");
            }
            return over;
        }

        // The map cost line ShotsMode writes (one format for the tour and the tests).
        public static string MapCostLine(string shot, string tier, float openMs, float passMs, int passes) =>
            $"SBMAPCOST {shot} tier={tier} open={openMs.ToString("0.0", CultureInfo.InvariantCulture)} pass={passMs.ToString("0.0", CultureInfo.InvariantCulture)} passes={passes}";

        // The ratio line ShotsMode writes for a before/after pair (one format for every feature).
        public static string FrameCostLine(string feature, string shot, string tier, float beforeMs, float afterMs) =>
            $"SBFRAMECOST {feature} {shot} tier={tier} before={beforeMs.ToString("0.0", CultureInfo.InvariantCulture)} after={afterMs.ToString("0.0", CultureInfo.InvariantCulture)}";

        // The APK plan per art stage: measured base, then each stage's planned change (MB, negative = saved). Every running total
        // must stay under the wall minus the safety margin. Numbers and sources in PERF_BUDGETS.md section 2.
        public static readonly (string stage, double mb)[] ApkPlan =
        {
            ("main build 848 (measured APK)", 182.58),
            ("scene audio #122 + combat sfx #119", +1.5),
            ("rarity bands B1 #93 + B2 #98", -8.6),
            ("AAA audio: voices, stings, UI, fanfare, music layers, Titan (audio director)", +4.0),
            ("hair fade data #130 + batches A-E", +2.5),
            ("biome floors / arena life #118", +1.0),
            ("rarity bands B3 #102 + B4 #103", -10.5),
            ("remodel waves (R1, wave 1, 4): 13 heroes", +2.0),
            ("2048 maps (download, PR 1)", 0.0),
            ("IL2CPP size settings (one proof build)", -1.5),
        };
    }
}
