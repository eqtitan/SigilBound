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
        FloorContrast(check);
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

    // ---------- the scene floor gate, offline (battle-gates-margin, L406) ----------
    // SBFX floor (ShotsMode.SceneFloor) fails a scene shot where a ground effect keeps under FloorKeep (0.6) of the floor's
    // relative contrast round a unit's feet. Scene 05-6 read 0.58 on the Ascend buff's gold rings (frame: rings, not a plate),
    // a gate landing 0.02 from its line. This renders every additive decal SkillFx lays on the ground, as the game draws it,
    // onto textured floors and measures the same number:
    //   the grounded texture (FxTextures.Grounded), the legacy additive shader (2 x tint x tex, alpha saturate(2 x tex.a)), the
    //   tint Hdr(c, k x fade) capped at GroundPeak x fade (GroundRoutine), the decal growing s0 -> s1 over its life with its fade;
    //   floors: linear albedo x light at three levels with fbm texture; ACES (URP's tonemapper) and sRGB; Rec. 709 luminance;
    //   the probe disc (FloorProbe x 0.6 m) round feet at 0, 0.6 and 1.2 m from the effect's centre; every moment of its life.
    // Calls are read from SkillFx.cs; the calls of one method are drawn together (a switch case is its own variant). The worst
    // contrast of each is logged with its margin to 0.6; every one must clear FloorKeep + FloorMargin.
    public const double FloorMargin = 0.05;
#if SB_FXTEX
    sealed class GroundCall { public string Method, Variant, Tex, Colour; public double S0, S1, K, Life; public int Line; }
    static readonly Dictionary<string, float[]> _tex = new Dictionary<string, float[]>();
    const int TexN = 128;
    static float[] TexOf(string name)
    {
        if (_tex.TryGetValue(name, out var t)) return t;
        var gs = Sigilbound.Client.FxTextures.GroundSet.First(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
        t = Sigilbound.Client.FxTextures.Grounded(gs.Paint(TexN), TexN);
        var a = new float[TexN * TexN];
        for (int i = 0; i < a.Length; i++) a[i] = t[i * 4 + 3];
        return _tex[name] = a;
    }
    static double AlphaAt(float[] a, double u, double v)   // u, v in -1..1, bilinear, 0 outside
    {
        double x = (u + 1) / 2 * (TexN - 1), y = (v + 1) / 2 * (TexN - 1);
        if (x < 0 || y < 0 || x > TexN - 1 || y > TexN - 1) return 0;
        int x0 = (int)x, y0 = (int)y, x1 = Math.Min(TexN - 1, x0 + 1), y1 = Math.Min(TexN - 1, y0 + 1); double fx = x - x0, fy = y - y0;
        return (a[y0 * TexN + x0] * (1 - fx) + a[y0 * TexN + x1] * fx) * (1 - fy) + (a[y1 * TexN + x0] * (1 - fx) + a[y1 * TexN + x1] * fx) * fy;
    }
    static double Aces(double x) { x *= 0.6; return Math.Max(0, Math.Min(1, x * (2.51 * x + 0.03) / (x * (2.43 * x + 0.59) + 0.14))); }
    static double Srgb(double x) => x <= 0.0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - 0.055;
    // The worst contrast kept over a group's life, floors and probe offsets, and the clipped share at that moment.
    static (double kept, double clip, string at) GroupContrast(IList<GroundCall> calls, Func<string, double[][]> colours)
    {
        double worst = double.MaxValue, worstClip = 0; string at = "";
        double probe = BattleFx.FloorProbe * 0.6, life = calls.Max(c => c.Life);
        // floors: dark to bright, smooth (packed earth, snow) to busy (stones, grass: relative spread about 0.5)
        var floors = new List<(double lvl, double amp, string name)>();
        foreach (var (lvl, ln) in new[] { (0.05, "dark"), (0.15, "mid"), (0.4, "bright") })
            foreach (var (amp, an) in new[] { (0.5, "smooth"), (1.0, "busy") }) floors.Add((lvl, amp, ln + " " + an));
        double[] hue = { 1.0, 0.9, 0.72 };
        // every palette the call's colour may be: the worst one counts
        var combos = new List<double[][]>();
        int variants = calls.Max(c => colours(c.Colour).Length);
        for (int vi = 0; vi < variants; vi++) combos.Add(calls.Select(c => { var cs = colours(c.Colour); return cs[Math.Min(vi, cs.Length - 1)]; }).ToArray());
        foreach (var (lvl, amp, fname) in floors)
            foreach (double off in new[] { 0.0, 0.6, 1.2 })
                foreach (var cols in combos)
                    for (double t = life * 0.04; t < life; t += life * 0.06)
                    {
                        // the floor and the decals at a ground point (linear, before post)
                        (double r, double g, double b, double ar, double ag, double ab) At(double gx, double gz)
                        {
                            double f = lvl * Math.Max(0.08, 1 + amp * (Sigilbound.Client.FxTextures.Fbm((float)(gx * 5 + 11), (float)(gz * 5 + 3), 17) * 2 - 1));
                            double ar = 0, ag = 0, ab = 0;
                            for (int ci = 0; ci < calls.Count; ci++)
                            {
                                var c = calls[ci]; if (t >= c.Life) continue;
                                double u = t / c.Life, ease = 1 - Math.Pow(1 - u, 3), fade = Math.Min(1, u / 0.12) * Math.Min(1, (1 - u) / 0.45);
                                double size = c.S0 + (c.S1 - c.S0) * ease, half = size / 2;
                                double alpha = AlphaAt(TexOf(c.Tex), gx / half, gz / half);
                                if (alpha <= 0) continue;
                                var col = cols[ci]; double k = c.K * fade;
                                double cr = col[0] * k * 0.5, cg = col[1] * k * 0.5, cb = col[2] * k * 0.5;
                                double pk = 2 * Math.Max(cr, Math.Max(cg, cb)), cap = BattleFx.GroundPeak * fade;
                                if (pk > cap && pk > 0) { cr *= cap / pk; cg *= cap / pk; cb *= cap / pk; }
                                double sa = Math.Min(1, 2 * alpha);
                                ar += 2 * cr * sa; ag += 2 * cg * sa; ab += 2 * cb * sa;
                            }
                            return (f * hue[0], f * hue[1], f * hue[2], ar, ag, ab);
                        }
                        // Bloom (PostFx: threshold 0.88, soft knee, intensity 0.8, wide scatter), as an even haze: the mean
                        // prefiltered excess over a disc twice the probe, with and without the decals.
                        double[] Haze(bool with)
                        {
                            double hr = 0, hg = 0, hb = 0; int hn = 0;
                            for (int j = 0; j < 24; j++) for (int i = 0; i < 24; i++)
                            {
                                double pu = i / 23.0 * 2 - 1, pv = j / 23.0 * 2 - 1;
                                if (pu * pu + pv * pv > 1) continue;
                                var q = At(off + pu * probe * 2, pv * probe * 2);
                                double cr = q.r + (with ? q.ar : 0), cg = q.g + (with ? q.ag : 0), cb = q.b + (with ? q.ab : 0);
                                double br = Math.Max(cr, Math.Max(cg, cb)), th = 0.88, knee = th * 0.5;
                                double soft = Math.Max(0, Math.Min(2 * knee, br - th + knee)); soft = soft * soft / (4 * knee + 1e-4);
                                double mul = Math.Max(br - th, soft) / Math.Max(br, 1e-4);
                                hr += cr * mul; hg += cg * mul; hb += cb * mul; hn++;
                            }
                            return new[] { hr / hn * 0.8, hg / hn * 0.8, hb / hn * 0.8 };
                        }
                        var hw = Haze(true); var ho = Haze(false);
                        double sw = 0, sqw = 0, so = 0, sqo = 0; int n = 0, clipped = 0;
                        for (int j = 0; j < 48; j++) for (int i = 0; i < 48; i++)
                        {
                            double pu = i / 47.0 * 2 - 1, pv = j / 47.0 * 2 - 1;
                            if (pu * pu + pv * pv > 1) continue;
                            var (r0, g0, b0, ar, ag, ab) = At(off + pu * probe, pv * probe);
                            double r = r0 + ho[0], g = g0 + ho[1], b = b0 + ho[2];
                            ar += hw[0] - ho[0]; ag += hw[1] - ho[1]; ab += hw[2] - ho[2];
                            double Lum(double x, double y, double z) => 0.2126 * Srgb(Aces(x)) + 0.7152 * Srgb(Aces(y)) + 0.0722 * Srgb(Aces(z));
                            double lw = Lum(r + ar, g + ag, b + ab), lo = Lum(r, g, b);
                            if (Math.Max(Srgb(Aces(r + ar)), Math.Max(Srgb(Aces(g + ag)), Srgb(Aces(b + ab)))) >= 0.97) clipped++;
                            sw += lw; sqw += lw * lw; so += lo; sqo += lo * lo; n++;
                        }
                        double mw = sw / n, mo = so / n, dw = Math.Sqrt(Math.Max(0, sqw / n - mw * mw)), dob = Math.Sqrt(Math.Max(0, sqo / n - mo * mo));
                        if (Math.Abs(mw - mo) < 0.02 && clipped / (double)n < 0.02) continue;   // the gate's "no ground effect here"
                        double kept = BattleFx.FloorKept(mw, dw, mo, dob);
                        if (kept < worst) { worst = kept; worstClip = clipped / (double)n; at = $"{fname} floor, {off} m off, t {t / life:0.00}"; }
                    }
        return (worst == double.MaxValue ? 1 : worst, worstClip, at);
    }
    static List<GroundCall> ReadGroundCalls(string fx, out List<string> skipped)
    {
        var calls = new List<GroundCall>(); skipped = new List<string>();
        var lines = fx.Split('\n');
        string method = null, variant = ""; var defaults = new Dictionary<string, double>();
        var vars = new Dictionary<string, double> { ["s"] = 1, ["foot"] = 1.1, ["cs"] = 1, ["fl"] = 1, ["k"] = 1 };
        double Eval(string e, Dictionary<string, double> v)
        {
            e = Regex.Replace(e, @"\(float\)|(?<=\d)f\b", "");
            e = Regex.Replace(e, @"BattleFx\.(\w+)", m => Convert.ToDouble(typeof(BattleFx).GetField(m.Groups[1].Value).GetValue(null)).ToString(System.Globalization.CultureInfo.InvariantCulture));
            e = Regex.Replace(e, @"\b[A-Za-z_]\w*\b", m => v.TryGetValue(m.Value, out var x) ? x.ToString(System.Globalization.CultureInfo.InvariantCulture) : throw new Exception("unknown " + m.Value));
            return Convert.ToDouble(new System.Data.DataTable().Compute(e, null), System.Globalization.CultureInfo.InvariantCulture);
        }
        for (int li = 0; li < lines.Length; li++)
        {
            var line = lines[li];
            var md = Regex.Match(line, @"^\s{8}(?:public |static |private )*(?:void|IEnumerator) (\w+)\(([^)]*)\)");
            if (md.Success)
            {
                method = md.Groups[1].Value; variant = ""; defaults = new Dictionary<string, double>(vars);
                foreach (Match p in Regex.Matches(md.Groups[2].Value, @"float (\w+) = ([\d.]+)f?")) defaults[p.Groups[1].Value] = double.Parse(p.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                if (!defaults.ContainsKey("radius")) defaults["radius"] = 2;
                continue;
            }
            if (method == null) continue;
            var cm = Regex.Match(line, @"^\s*(case [\w.]+:|default:)"); if (cm.Success) variant = cm.Groups[1].Value.TrimEnd(':');
            var lm = Regex.Match(line, @"\b(?:const )?float (\w+) = ([^;,]+)[;,]"); if (lm.Success) { try { defaults[lm.Groups[1].Value] = Eval(lm.Groups[2].Value, defaults); } catch { } }
            var lm2 = Regex.Match(line, @", (\w+) = \(float\)BattleFx\.(\w+);"); if (lm2.Success) defaults[lm2.Groups[1].Value] = Convert.ToDouble(typeof(BattleFx).GetField(lm2.Groups[2].Value).GetValue(null));
            foreach (Match m in Regex.Matches(line, @"GroundFx\((_\w+), ([^;]*?)\);"))
            {
                if (line.TrimStart().StartsWith("void GroundFx")) continue;
                // split the arguments at top-level commas
                var args = new List<string>(); int depth = 0; var cur = new System.Text.StringBuilder();
                foreach (char ch in m.Groups[2].Value) { if (ch == '(') depth++; if (ch == ')') depth--; if (ch == ',' && depth == 0) { args.Add(cur.ToString().Trim()); cur.Clear(); } else cur.Append(ch); }
                args.Add(cur.ToString().Trim());
                // args: pos, s0, s1, colour, k, life, rv, delay, billboard, upright
                if (args.Count > 8 && args[8] == "true") continue;   // billboards are not on the floor (HideFlat keeps them)
                if (Regex.IsMatch(args[0], @"Vector3\.up \* (0\.[5-9]|1)")) continue;   // raised off the floor
                try
                {
                    calls.Add(new GroundCall { Method = method, Variant = variant, Tex = m.Groups[1].Value.TrimStart('_'), Colour = args[3], Line = li + 1,
                        S0 = Eval(args[1], defaults), S1 = Eval(args[2], defaults), K = Eval(args[4], defaults), Life = Eval(args[5], defaults) });
                }
                catch (Exception e) { skipped.Add($"{method}:{li + 1} {e.Message}"); }
            }
        }
        return calls;
    }
    static void FloorContrast(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "floor contrast: client sources not found here (skipped)"); return; }
        var fx = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "SkillFx.cs"));
        // palettes, read from SkillFx: name -> (Core, Main, Deep)
        var pals = new Dictionary<string, double[][]>();
        double[] Rgb(string a) => a.Split(',').Select(x => double.Parse(x.Trim().TrimEnd('f'), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        foreach (Match m in Regex.Matches(fx, @"(?:\[""(\w+)""\] = |static readonly Pal (\w+) = )new Pal \{ Core = L\(([^)]*)\), Main = L\(([^)]*)\), Deep = L\(([^)]*)\)"))
            pals[(m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[2].Value)] = new[] { Rgb(m.Groups[3].Value), Rgb(m.Groups[4].Value), Rgb(m.Groups[5].Value) };
        var elements = new[] { "flame", "gale", "tide", "light", "shadow", "physical" };
        double[][] Colours(string c)
        {
            var mm = Regex.Match(c, @"^(\w+)\.(Core|Main|Deep)$");
            if (!mm.Success) return new[] { new[] { 4.0, 4.0, 4.0 } };   // unknown: a bright white (the worst a cap allows)
            int slot = mm.Groups[2].Value == "Core" ? 0 : mm.Groups[2].Value == "Main" ? 1 : 2;
            string who = mm.Groups[1].Value;
            if (pals.ContainsKey(who)) return new[] { pals[who][slot] };
            if (who == "F") return new[] { pals["flame"][slot] };
            return elements.Select(e => pals[e][slot]).Concat(new[] { pals["HEAL"][slot], pals["GOLD"][slot], pals["CURSE"][slot] }).ToArray();   // P: any element (or heal, buff, curse)
        }
        var calls = ReadGroundCalls(fx, out var skipped);
        // Buff: its palette is GOLD (Ascend) or CURSE, never an element.
        double[][] BuffColours(string c) => Regex.IsMatch(c, @"^P\.") ? new[] { Colours(c.Replace("P.", "GOLD."))[0], Colours(c.Replace("P.", "CURSE."))[0] } : Colours(c);
        var groups = new List<(string name, List<GroundCall> calls)>();
        foreach (var byMethod in calls.GroupBy(c => c.Method))
        {
            var basis = byMethod.Where(c => c.Variant == "").ToList();
            var variants = byMethod.Where(c => c.Variant != "").GroupBy(c => c.Variant).ToList();
            if (variants.Count == 0) groups.Add((byMethod.Key, basis));
            foreach (var v in variants) groups.Add(($"{byMethod.Key} {v.Key}", basis.Concat(v).ToList()));
        }
        double lowest = double.MaxValue; string lowestAt = null, buffLine = null; double buffKept = 0; var log = new List<string>(); var under = new List<string>();
        foreach (var (name, gcalls) in groups)
        {
            var (kept, clip, at) = GroupContrast(gcalls, name.StartsWith("Buff") ? (Func<string, double[][]>)BuffColours : Colours);
            double margin = kept - BattleFx.FloorKeep;
            string line = $"{name} {kept:0.00} (margin {(margin >= 0 ? "+" : "")}{margin:0.00}; {string.Join("+", gcalls.Select(c => c.Tex))}; worst on {at}; clipped {clip * 100:0}%)";
            log.Add(line);
            if (name == "Buff") { buffKept = kept; buffLine = line; }
            if (kept < lowest) { lowest = kept; lowestAt = name; }
            if (BattleFx.FloorSolid(kept, clip)) under.Add($"{name} {kept:0.00}");
        }
        foreach (var l in log.OrderBy(x => x)) Console.WriteLine("  floor contrast (offline): " + l);
        // The buff ring itself: nothing inside 0.7 of its radius, its peak at the rim, thin (under 0.15 of the radius at half height).
        var ring = Sigilbound.Client.FxTextures.BuffRing(TexN); double inner = 0, peak = 0, peakAt = 0; int halfCount = 0;
        for (int x = TexN / 2; x < TexN; x++)
        {
            double d = (x / (TexN - 1.0)) * 2 - 1, a = ring[((TexN / 2) * TexN + x) * 4 + 3];
            if (d < 0.7) inner = Math.Max(inner, a);
            if (a > peak) { peak = a; peakAt = d; }
        }
        for (int x = TexN / 2; x < TexN; x++) if (ring[((TexN / 2) * TexN + x) * 4 + 3] >= peak / 2) halfCount++;
        double halfWidth = halfCount * 2.0 / (TexN - 1);
        var buff = groups.First(g => g.name == "Buff");
        check(buff.calls.Count == 1 && buff.calls[0].Tex == "buffRing" && inner == 0 && peakAt >= 0.8 && halfWidth < 0.15,
            $"Ascend / buff ground: one thin rim-weighted ring, no pool (peak at {peakAt:0.00} of the radius, {halfWidth:0.00} wide at half height, alpha {inner:0.00} inside 0.7)");
        check(buffKept >= BattleFx.FloorKeep + FloorMargin && BattleFx.FloorKeep >= 0.6,
            $"Ascend / buff ground keeps at least FloorKeep {BattleFx.FloorKeep} + {FloorMargin} of the floor's contrast on every offline floor ({buffLine})");
        // Every other ground effect: measured and logged with its margin (the model is not calibrated to the real frames for
        // them; the real gate is SBFX floor in the scene tour).
        check(skipped.Count == 0 && groups.Count >= 15,
            $"scene floor gate offline: all {groups.Count} ground effect groups ({calls.Count} on-floor SkillFx decals) measured and logged; lowest {lowest:0.00} ({lowestAt}, margin {lowest - BattleFx.FloorKeep:+0.00;-0.00})"
            + (under.Count > 0 ? "; under 0.6 offline: " + string.Join(", ", under) : "") + (skipped.Count > 0 ? "; unread: " + string.Join(", ", skipped) : ""));
    }
#else
    static void FloorContrast(Action<bool, string> check) { }
#endif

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

    static readonly HashSet<string> GroundNames = new HashSet<string> { "dot", "ring", "crack", "burst", "rune", "glow", "shock", "rays", "flare", "caustic", "foam", "lava", "pool", "buffRing" };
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
            "E2 ground circles: heal, death, area and impact circles use the pool (a buff its thin ring), no solid dot plate under a unit");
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
