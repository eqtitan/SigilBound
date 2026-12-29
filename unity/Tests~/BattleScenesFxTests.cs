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
    // The offline model's own rim reading (L412 round 4; the build now measures per ring, L412): the 97th percentile of the
    // colour change within 2.2 m. Logged only: it read 0.39-0.43 offline where the build read 0.13 (L412).
    const double RimProbe = 2.2, RimPercentile = 0.97;
    public static void Run(Action<bool, string> check)
    {
        Pools(check);
        Murk(check);
        Seams(check);
        Hollow(check);
        Ground(check);
        FloorContrast(check);
        Sources(check);
        SparkHue(check);
    }

    // L453: a spark's start colour is Color32, so HDR colours used to clip channel by channel (warm orange came out pale
    // yellow-white). SparkColor scales them to fit with the hue kept and only a little turned toward white.
    static void SparkHue(Action<bool, string> check)
    {
        static double Hue(double r, double g, double b)
        {
            double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
            if (d < 1e-6) return 0;
            double h = mx == r ? (g - b) / d % 6 : mx == g ? (b - r) / d + 2 : (r - g) / d + 4;
            return (h * 60 + 360) % 360;
        }
        // the Titan bolt's embers and Eruption's rim streaks at their emitted brightness (SkillFx: Hdr(c, k) = c * k * 0.5)
        var cases = new[] { (2.8 * 1.2, 1.05 * 1.2, 0.22 * 1.2, "ember orange"), (2.8 * 0.8, 0.75 * 0.8, 0.1 * 0.8, "fire orange"), (0.4, 0.9, 2.6, "tide blue"), (0.6, 0.5, 0.4, "dim, under 1") };
        bool ok = true; var parts = new System.Collections.Generic.List<string>();
        foreach (var (r, g, b, name) in cases)
        {
            var (o1, o2, o3) = BattleFx.SparkColor(r, g, b);
            double cr = Math.Min(1, r), cg = Math.Min(1, g), cb = Math.Min(1, b);   // what Color32 made of it before
            double h0 = Hue(r, g, b), h1 = Hue(o1, o2, o3), hc = Hue(cr, cg, cb);
            double dh = Math.Abs(h1 - h0); dh = Math.Min(dh, 360 - dh);
            bool fits = o1 <= 1 && o2 <= 1 && o3 <= 1 && o1 >= 0 && o2 >= 0 && o3 >= 0;
            bool under = Math.Max(r, Math.Max(g, b)) > 1 || (o1 == r && o2 == g && o3 == b);
            ok &= fits && under && dh < 4;
            parts.Add($"{name} hue {h0:0} -> {h1:0} (clipped {hc:0})");
        }
        check(ok, "spark colours keep their hue inside Color32 (L453): " + string.Join(", ", parts));
    }

    // Round 4: every additive decal laid on the ground is drawn through its grounded copy; each one's middle (inside
    // GroundInner of its radius) stays at most GroundCentreMax alpha, so none is a solid plate.
    static void Ground(Action<bool, string> check)
    {
        bool mask = true;
        for (double d = 0; d < BattleFx.GroundInner; d += 0.01) if (BattleFx.GroundMask(d) > BattleFx.GroundCentreMax) mask = false;
        check(mask && BattleFx.GroundMask(BattleFx.GroundRimFull) >= 0.999, "E2 ground mask: see-through middle (at most 0.25 inside 0.3 of the radius), full strength at the rim");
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

    // ---------- the scene floor gate, offline (battle-gates-margin, L412) ----------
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
    sealed class GroundCall { public string Method, Variant, Tex, Colour; public double S0, S1, K, Life, H0, H1; public int Line; }
    static readonly Dictionary<string, float[]> _tex = new Dictionary<string, float[]>();
    const int TexN = 128;
    static float[] TexOf(string name)
    {
        if (_tex.TryGetValue(name, out var t)) return t;
        bool legacy = name.StartsWith("legacy:"); string bare = legacy ? name.Substring(7) : name;
        var gs = Sigilbound.Client.FxTextures.GroundSet.First(g => string.Equals(g.Name, bare, StringComparison.OrdinalIgnoreCase));
        if (legacy)
        {
            // main's mask before L412 (centre 0.1, soft ripples, rim from 0.45): the calibration casts are drawn as main drew them
            t = gs.Paint(TexN);
            for (int y = 0; y < TexN; y++) for (int x = 0; x < TexN; x++)
            {
                double u = x / (TexN - 1.0) * 2 - 1, v = y / (TexN - 1.0) * 2 - 1, d = Math.Sqrt(u * u + v * v);
                double rt = Math.Max(0, Math.Min(1, (d - BattleFx.GroundRimFrom) / (BattleFx.GroundRimTo - BattleFx.GroundRimFrom))), rim = rt * rt * (3 - 2 * rt), sn = Math.Sin(d * Math.PI * 5);
                t[(y * TexN + x) * 4 + 3] *= (float)Math.Min(1, BattleFx.GroundCentre + (1 - BattleFx.GroundCentre) * rim + BattleFx.GroundRipple * sn * sn * (1 - rim));
            }
        }
        else t = Sigilbound.Client.FxTextures.Grounded(gs.Paint(TexN), TexN, Sigilbound.Client.FxTextures.Arms(gs.Name));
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
    // ---- the calibrated floor model (round 2) ----
    // What the probe really sees (proof 50388629871's frames): the floors are smooth (relative spread 0.02-0.14 of the
    // display luminance), and the probe ellipse round the feet holds the unit's own legs and contact shadow, so the
    // contrast the gate keeps is mostly "the unit against its floor": an effect that lifts the floor toward the body's
    // brightness washes it out. Night scenes (display ~0.11) are the hardest: an additive decal at GroundPeak lifts them most.
    public sealed class FloorScene { public string Name; public double Floor, Spread, Body, ShadowK, ShadowR; }
    public static readonly FloorScene[] Scenes =
    {
        new FloorScene { Name = "night", Floor = 0.09, Spread = 0.08, Body = 0.26, ShadowK = 0.6, ShadowR = 0.5 },   // 12-6, 15-3 (floor 0.06-0.12)
        new FloorScene { Name = "dusk", Floor = 0.2, Spread = 0.08, Body = 0.25, ShadowK = 0.5, ShadowR = 0.6 },
        new FloorScene { Name = "day", Floor = 0.38, Spread = 0.02, Body = 0.1, ShadowK = 0.3, ShadowR = 1.0 },      // 05-6 (floor 0.38, dark Hollow foes, long sun shadows)
    };
    public static double BodyHalfW = 0.3, BodyNear = 0.12, BodySpread = 0.55, BloomK = 1.0, AuraK = 0, AuraR = 0.5, DecalGain = 1, CoverAdd = 0.12, WallGain = 1, CamPitch = 34, BloomTh = 0.35, BloomR = 1.8, Peak = 0;
    static double ToLinear(double display)   // the pre-tonemap value whose ACES + sRGB is `display`
    {
        double lo = 0, hi = 64;
        for (int i = 0; i < 60; i++) { double m = (lo + hi) / 2; if (Srgb(Aces(m)) < display) lo = m; else hi = m; }
        return (lo + hi) / 2;
    }
    // The peak rimDelta of the last CastContrast per scene (the best moment: the staged shot is taken at the effect's peak).
    static readonly Dictionary<string, double> LastRim = new Dictionary<string, double>();
    sealed class Timed { public GroundCall C; public double Start, Dx, Dz; public double[] Col; }
    // The worst contrast kept for one cast (decals with their start times) over the scenes, the units' offsets from the
    // effect's centre and every moment, with the clipped share at that moment.
    static (double kept, double clip, string at, double cover) CastContrast(IList<Timed> calls, IEnumerable<FloorScene> scenes, double[] offsets, double tMin = 0, double tMax = 99)
    {
        double worst = double.MaxValue, worstClip = 0, cover = 0; string at = ""; LastRim.Clear();
        double probe = BattleFx.FloorProbe * 0.6, end = calls.Max(c => c.Start + c.C.Life);
        foreach (var sc in scenes)
        {
            double fl = ToLinear(sc.Floor);
            foreach (double off in offsets)
                for (double t = Math.Max(0.03, tMin); t < Math.Min(end, tMax); t += tMax < 99 ? 0.03 : Math.Max(0.03, end / 24))
                {
                    double DecalAt(double gx, double gz, out double ag, out double ab)
                    {
                        double ar = 0; ag = 0; ab = 0;
                        foreach (var tc in calls)
                        {
                            var c = tc.C; double lt = t - tc.Start; if (lt <= 0 || lt >= c.Life || c.Tex.EndsWith("wall")) continue;
                            double u = lt / c.Life, ease = 1 - Math.Pow(1 - u, 3), fade = Math.Min(1, u / 0.12) * Math.Min(1, (1 - u) / 0.45);
                            double half = (c.S0 + (c.S1 - c.S0) * ease) / 2;
                            double alpha = AlphaAt(TexOf(c.Tex), (gx - tc.Dx) / half, (gz - tc.Dz) / half);
                            if (alpha <= 0) continue;
                            double k = c.K * fade, cr = tc.Col[0] * k * 0.5, cg = tc.Col[1] * k * 0.5, cb = tc.Col[2] * k * 0.5;
                            double pk = 2 * Math.Max(cr, Math.Max(cg, cb)), cap = (Peak > 0 ? Peak : BattleFx.GroundPeakAt(half * 2) * (c.Tex.Equals("hotrim", StringComparison.OrdinalIgnoreCase) ? BattleFx.HotRimPeak : 1)) * fade;
                            if (pk > cap && pk > 0) { cr *= cap / pk; cg *= cap / pk; cb *= cap / pk; }
                            double sa = Math.Min(1, 2 * alpha);
                            ar += 2 * cr * sa; ag += 2 * cg * sa; ab += 2 * cb * sa;
                        }
                        ag *= DecalGain; ab *= DecalGain;
                        return ar * DecalGain;
                    }
                    // The walls a ground point is seen through (SigilFxPillar: additive, Core facing the camera, full near the
                    // silhouette, soft at grazing, eased foot and top), along the view ray up to the camera (pitch CamPitch).
                    double WallAt(double gx, double gz, out double wg, out double wb)
                    {
                        double wr = 0; wg = 0; wb = 0; double sn = Math.Sin(CamPitch * Math.PI / 180), cs = Math.Cos(CamPitch * Math.PI / 180);
                        foreach (var tc in calls)
                        {
                            var c = tc.C; double lt = t - tc.Start; if (!c.Tex.EndsWith("wall") || lt <= 0 || lt >= c.Life) continue;
                            double u = lt / c.Life, ease = 1 - (1 - u) * (1 - u), a = Math.Min(1, u / 0.15) * Math.Min(1, (1 - u) / 0.5);
                            double r = c.S0 + (c.S1 - c.S0) * ease, h = c.H0 + (c.H1 - c.H0) * ease;
                            double op = BattleFx.PillarOpacity(2) * Math.Min(1, c.K * BattleFx.WallVeil) * a * WallGain;
                            double x = gx - tc.Dx, z = gz - tc.Dz, q = r * r - x * x; if (q <= 0 || h <= 0) continue;
                            double mx = Math.Max(tc.Col[0], Math.Max(tc.Col[1], tc.Col[2])); if (mx <= 0) continue;
                            foreach (double sgn in new[] { -1.0, 1.0 })
                            {
                                double tz = z + sgn * Math.Sqrt(q);   // the crossing's z on the tube
                                double tt = (z - tz) / cs; if (tt <= 0) continue;   // toward the camera (-z)
                                double y = tt * sn; if (y > h) continue;
                                double facing = Math.Abs(tz) * cs / r;
                                double edge = (BattleFx.PillarCore + (1 - BattleFx.PillarCore) * Math.Pow(Math.Max(0, 1 - facing), BattleFx.PillarFresnel)) * Sm(0, BattleFx.PillarRimSoft, facing);
                                double yv = y / h, vert = Sm(0, BattleFx.FadeBottom, yv) * (1 - Sm(1 - BattleFx.FadeTop, 1, yv)); vert *= vert;
                                double w = op * edge * vert * 0.72;
                                wr += tc.Col[0] / mx * w; wg += tc.Col[1] / mx * w; wb += tc.Col[2] / mx * w;
                            }
                        }
                        return wr;
                    }
                    double FloorAt(double fx, double fz)   // feet-relative ground point: floor x texture x contact shadow
                    {
                        double f = fl * Math.Max(0.1, 1 + sc.Spread * 2.5 * (Sigilbound.Client.FxTextures.Fbm((float)(fx * 3 + 11), (float)(fz * 3 + 3), 17) * 2 - 1));
                        double d = Math.Sqrt(fx * fx + fz * fz * 1.6);
                        // the unit's element ring at its feet (drawn in both captures)
                        double aura = AuraK * Math.Max(0, 1 - Math.Abs(Math.Sqrt(fx * fx + fz * fz) - AuraR) / 0.06);
                        return f * (1 - (1 - sc.ShadowK) * Math.Min(1, Math.Max(0, 1.4 - 1.4 * d / sc.ShadowR))) + aura;
                    }
                    // Bloom (PostFx threshold 0.88, soft knee, wide scatter) as an even haze over the probe.
                    double hr = 0, hg = 0, hb = 0; int hn = 0;
                    for (int j = 0; j < 16; j++) for (int i = 0; i < 16; i++)
                    {
                        double pu = i / 15.0 * 2 - 1, pv = j / 15.0 * 2 - 1; if (pu * pu + pv * pv > 1) continue;
                        double gx = off + pu * BloomR, gz = pv * BloomR;
                        double ar = DecalAt(gx, gz, out var ag, out var ab), f = FloorAt(gx - off, gz);
                        double cr = f + ar, cg = f + ag, cb = f + ab, br = Math.Max(cr, Math.Max(cg, cb)), th = BloomTh, knee = th * 0.5;
                        double soft = Math.Max(0, Math.Min(2 * knee, br - th + knee)); soft = soft * soft / (4 * knee + 1e-4);
                        double mul = Math.Max(br - th, soft) / Math.Max(br, 1e-4);
                        hr += cr * mul; hg += cg * mul; hb += cb * mul; hn++;
                    }
                    hr *= BloomK / hn; hg *= BloomK / hn; hb *= BloomK / hn;
                    // Readability (L412 round 4): the rim against the floor right next to it, as ShotsMode's rimDelta reads it:
                    // the RimPercentile of the displayed colour change (largest channel) over the floor within RimProbe m.
                    {
                        var ds = new List<double>(1024);
                        for (int j = 0; j < 32; j++) for (int i = 0; i < 32; i++)
                        {
                            double pu = i / 31.0 * 2 - 1, pv = j / 31.0 * 2 - 1; if (pu * pu + pv * pv > 1) continue;
                            double fx = pu * RimProbe, fz = pv * RimProbe, gx = off + fx, gz = fz;
                            double f = FloorAt(fx, fz), ar = DecalAt(gx, gz, out var ag, out var ab), wr = WallAt(gx, gz, out var wg, out var wb);
                            double o = Srgb(Aces(f));
                            ds.Add(Math.Max(Srgb(Aces(f + ar + wr + hr)) - o, Math.Max(Srgb(Aces(f + ag + wg + hg)) - o, Srgb(Aces(f + ab + wb + hb)) - o)));
                        }
                        ds.Sort(); double rd = ds[Math.Min(ds.Count - 1, (int)(ds.Count * RimPercentile))];
                        LastRim[sc.Name] = Math.Max(LastRim.TryGetValue(sc.Name, out var rp) ? rp : 0, rd);
                    }
                    double sw = 0, sqw = 0, so = 0, sqo = 0; int n = 0, clipped = 0, lit = 0, ground = 0;
                    for (int j = 0; j < 40; j++) for (int i = 0; i < 40; i++)
                    {
                        double pu = i / 39.0 * 2 - 1, pv = j / 39.0 * 2 - 1;
                        if (pu * pu + pv * pv > 1) continue;
                        double fx = pu * probe, fz = pv * probe, gx = off + fx, gz = fz;
                        double lw, lo;
                        if (pv > -BodyNear && Math.Abs(fx) < BodyHalfW)
                        {
                            // the unit's legs and body: drawn over the decals; only the bloom haze reaches them
                            double bl = ToLinearCached(sc.Body * Math.Max(0.1, 1 + BodySpread * (Sigilbound.Client.FxTextures.Fbm((float)(fx * 9 + 5), (float)(fz * 9 + 1), 29) * 2 - 1)));
                            double wr = WallAt(gx, gz, out var wg, out var wb);
                            lo = Lum(bl, bl, bl); lw = Lum(bl + hr + wr, bl + hg + wg, bl + hb + wb);
                        }
                        else
                        {
                            double f = FloorAt(fx, fz), ar = DecalAt(gx, gz, out var ag, out var ab), wr = WallAt(gx, gz, out var wg, out var wb);
                            ar += wr; ag += wg; ab += wb;
                            lo = Lum(f, f, f); lw = Lum(f + ar + hr, f + ag + hg, f + ab + hb);
                            ground++; if (Math.Max(ar, Math.Max(ag, ab)) >= CoverAdd) lit++;
                            if (Math.Max(Srgb(Aces(f + ar + hr)), Math.Max(Srgb(Aces(f + ag + hg)), Srgb(Aces(f + ab + hb)))) >= 0.97) clipped++;
                        }
                        sw += lw; sqw += lw * lw; so += lo; sqo += lo * lo; n++;
                    }
                    if (ground > 0) cover = Math.Max(cover, lit / (double)ground);
                    double mw = sw / n, mo = so / n, dw = Math.Sqrt(Math.Max(0, sqw / n - mw * mw)), dob = Math.Sqrt(Math.Max(0, sqo / n - mo * mo));
                    if (Math.Abs(mw - mo) < 0.02 && clipped / (double)n < 0.02) continue;   // the gate's "no ground effect here"
                    double kept = BattleFx.FloorKept(mw, dw, mo, dob);
                    if (kept < worst) { worst = kept; worstClip = clipped / (double)n; at = $"{sc.Name}, {off} m off, t {t:0.00} s"; }
                }
        }
        return (worst == double.MaxValue ? 1 : worst, worstClip, at, cover);
    }
    static double Sm(double a, double b, double x) { double k = Math.Max(0, Math.Min(1, (x - a) / Math.Max(1e-6, b - a))); return k * k * (3 - 2 * k); }
    static double Lum(double r, double g, double b) => 0.2126 * Srgb(Aces(r)) + 0.7152 * Srgb(Aces(g)) + 0.0722 * Srgb(Aces(b));
    static readonly Dictionary<int, double> _lin = new Dictionary<int, double>();
    static double ToLinearCached(double display) { int k = (int)Math.Round(display * 2000); return _lin.TryGetValue(k, out var v) ? v : _lin[k] = ToLinear(k / 2000.0); }

    // The radius each area method is called with in a battle (BattleController: Aoe 1.9, its Shockwave 2.6).
    static readonly Dictionary<string, double> CastRadius = new Dictionary<string, double> { ["Aoe"] = 1.9, ["Shockwave"] = 2.6 };
    static List<GroundCall> ReadGroundCalls(string fx, out List<string> skipped, Dictionary<string, double> extra = null)
    {
        var calls = new List<GroundCall>(); skipped = new List<string>();
        var lines = fx.Split('\n');
        string method = null, variant = ""; var defaults = new Dictionary<string, double>();
        var vars = new Dictionary<string, double> { ["s"] = 1, ["foot"] = 1.1, ["cs"] = 1, ["fl"] = 1, ["k"] = 1 };
        if (extra != null) foreach (var kv in extra) vars[kv.Key] = kv.Value;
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
                if (CastRadius.TryGetValue(method, out var cr)) defaults["radius"] = cr;
                if (!defaults.ContainsKey("radius")) defaults["radius"] = 2;
                continue;
            }
            if (method == null) continue;
            var cm = Regex.Match(line, @"^\s*(case [\w.]+:|default:)"); if (cm.Success) variant = cm.Groups[1].Value.TrimEnd(':');
            var lm = Regex.Match(line, @"\b(?:const )?float (\w+) = ([^;,]+)[;,]"); if (lm.Success) { try { defaults[lm.Groups[1].Value] = Eval(lm.Groups[2].Value, defaults); } catch { } }
            var lm2 = Regex.Match(line, @", (\w+) = \(float\)BattleFx\.(\w+);"); if (lm2.Success) defaults[lm2.Groups[1].Value] = Convert.ToDouble(typeof(BattleFx).GetField(lm2.Groups[2].Value).GetValue(null));
            // Walls (SkillFx.Wall: a soft tube round an area, hidden with the flat decals by HideFlat): pos, r0, r1, h0, h1, colour, k, life
            foreach (Match m in Regex.Matches(line, @"(?<![\w.])Wall\(([^;]*?)\);"))
            {
                if (line.TrimStart().StartsWith("void Wall")) continue;
                var args = new List<string>(); int depth = 0; var cur = new System.Text.StringBuilder();
                foreach (char ch in m.Groups[1].Value) { if (ch == '(') depth++; if (ch == ')') depth--; if (ch == ',' && depth == 0) { args.Add(cur.ToString().Trim()); cur.Clear(); } else cur.Append(ch); }
                args.Add(cur.ToString().Trim());
                if (args.Count < 8) continue;
                try
                {
                    string life = Regex.Replace(args[7], @"\(float\)BattleFx\.LifeOnTarget\(([\d.]+)\)", mm => Math.Min(double.Parse(mm.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), BattleFx.MaxLifeOnTarget).ToString(System.Globalization.CultureInfo.InvariantCulture));
                    calls.Add(new GroundCall { Method = method, Variant = variant, Tex = "wall", Colour = args[5], Line = li + 1,
                        S0 = Eval(args[1], defaults), S1 = Eval(args[2], defaults), H0 = Eval(args[3], defaults), H1 = Eval(args[4], defaults), K = Eval(args[6], defaults), Life = Eval(life, defaults) });
                }
                catch (Exception e) { skipped.Add($"{method}:{li + 1} wall {e.Message}"); }
            }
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
    // Real readings the model is calibrated against (SBFX floor, worst touched unit): main's Ascend (ring + pool, gold) on
    // 05-6 by day 0.58 (proof before 22961987); Thousand Winds (four Gale hits) on 12-6 by night 0.53 and Starless Rain
    // (the Shadow area flood and its shock, no pool) on 15-3 by night 0.54 (proof 50388629871).
    public const double CalibrationTolerance = 0.08, DiscMin = 0.7, StagedFrom = 0.27, StagedTo = 0.4;
    static void FloorContrast(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "floor contrast: client sources not found here (skipped)"); return; }
        var fx = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "SkillFx.cs"));
        var pals = new Dictionary<string, double[][]>();
        double[] Rgb(string a) => a.Split(',').Select(x => double.Parse(x.Trim().TrimEnd('f'), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        foreach (Match m in Regex.Matches(fx, @"(?:\[""(\w+)""\] = |static readonly Pal (\w+) = )new Pal \{ Core = L\(([^)]*)\), Main = L\(([^)]*)\), Deep = L\(([^)]*)\)"))
            pals[(m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[2].Value)] = new[] { Rgb(m.Groups[3].Value), Rgb(m.Groups[4].Value), Rgb(m.Groups[5].Value) };
        var elements = new[] { "flame", "gale", "tide", "light", "shadow", "physical" };
        // A colour expression in palette p (the method's P); a named palette keeps its own; F is the flame palette.
        double[] Col(string c, string p)
        {
            var mm = Regex.Match(c, @"^(\w+)\.(Core|Main|Deep)$");
            if (!mm.Success) return new[] { 4.0, 4.0, 4.0 };
            int slot = mm.Groups[2].Value == "Core" ? 0 : mm.Groups[2].Value == "Main" ? 1 : 2;
            string who = mm.Groups[1].Value == "P" ? p : mm.Groups[1].Value == "F" ? "flame" : mm.Groups[1].Value;
            return pals[who][slot];
        }
        var calls = ReadGroundCalls(fx, out var skipped);
        var critCalls = ReadGroundCalls(fx, out _, new Dictionary<string, double> { ["s"] = 1.55 }).Where(c => c.Method == "Impact").ToList();   // a crit hit: s = 1.55
        var offsetsUnit = new[] { 0.0, 0.35 }; var offsetsArea = new[] { 0.0, 0.9, 1.75 };
        List<Timed> Cast(IEnumerable<GroundCall> cs, string pal, double start = 0) => cs.Select(c => new Timed { C = c, Start = start, Col = Col(c.Colour, pal) }).ToList();
        IEnumerable<GroundCall> In(string method, string variant = null) => calls.Where(c => c.Method == method && (variant == null ? c.Variant == "" : c.Variant == variant));
        string AoeCase(string el) => el == "tide" ? "case Element.Tide" : el == "flame" ? "case Element.Flame" : el == "light" ? "case Element.Light" : el == "shadow" ? "case Element.Shadow" : "default";
        // Every cast that lays decals on the floor, as the battle composes them.
        var casts = new List<(string name, List<Timed> calls, double[] offs)>();
        foreach (var el in elements)
        {
            // a caster's ultimate on all: the element's area flood, then its shockwave 0.45 s later (no pool after a Shadow flood)
            var ult = Cast(In("Aoe", AoeCase(el)), el).Concat(Cast(In("Shockwave").Where(c => el != "shadow" || c.Tex != "pool"), el, 0.45)).ToList();
            casts.Add(($"area ult {el}", ult, offsetsArea));
            // a four-hit skill on one unit (Impact every MultiHitGap) with the element's detail
            // the Impact ground set at most once per GroundRepeat s per unit (SkillFx.FreshGround); the detail every hit
            List<Timed> Hits(Func<int, IEnumerable<GroundCall>> impact)
            {
                var l = new List<Timed>(); double last = -99;
                for (int h = 0; h < 4; h++)
                {
                    double at = h * Impact.MultiHitGap;
                    if (at - last >= BattleFx.GroundRepeat - 1e-9) { l.AddRange(Cast(impact(h), el, at)); last = at; }
                    l.AddRange(Cast(In("Detail", el == "tide" ? "case Element.Tide" : "-"), el, at));
                }
                return l;
            }
            casts.Add(($"4 hits {el}", Hits(h => In("Impact")), offsetsUnit));
            casts.Add(($"4 hits with crits {el}", Hits(h => h % 2 == 0 ? critCalls : In("Impact")), offsetsUnit));
            casts.Add(($"death {el}", Cast(In("DeathFade"), el), offsetsUnit));
            casts.Add(($"cast circle {el}", Cast(In("CastCircle"), el), offsetsUnit));
            casts.Add(($"cracks {el}", Cast(In("Cracks"), el), offsetsArea));
            casts.Add(($"titan slam {el}", Cast(In("TitanSlam").Concat(In("Shockwave")), el), offsetsArea));
        }
        casts.Add(("lava pool", Cast(In("LavaPool"), "flame"), offsetsArea));
        casts.Add(("storm bolt scorch", Cast(In("SkyFlash"), "tide"), offsetsUnit));   // titan-bolt-read: the glow and ember crack where a bolt lands
        casts.Add(("buff (Ascend)", Cast(In("Buff"), "GOLD"), offsetsUnit));
        var team = new List<Timed>();
        foreach (var (dx, dz) in new[] { (0.0, 0.0), (-1.1, 0.45), (1.1, -0.45), (0.0, 0.9) })
            foreach (var tc in Cast(In("Buff"), "GOLD")) { tc.Dx = dx; tc.Dz = dz; team.Add(tc); }
        casts.Add(("buff (Ascend, whole team)", team, offsetsUnit));
        casts.Add(("debuff", Cast(In("Buff"), "CURSE"), offsetsUnit));
        casts.Add(("heal", Cast(In("Heal"), "HEAL"), offsetsUnit));
        casts.Add(("shield", Cast(In("Shield"), "AQUA"), offsetsUnit));
        casts.Add(("signature water", Cast(In("Signature", "case Motif.Water"), "tide"), offsetsUnit));
        var covered = new HashSet<GroundCall>(casts.SelectMany(c => c.calls).Select(t => t.C));
        var missed = calls.Where(c => !covered.Contains(c) && c.Method != "Bubbles").Select(c => $"{c.Method}:{c.Line}").ToList();

        // Calibration against the real readings.
        var nightScene = Scenes.Where(x => x.Name == "night").ToArray(); var dayScene = Scenes.Where(x => x.Name == "day").ToArray();
        // The staged skill shots (BattleController.StageSkill, L412 round 3): the area flood and its shockwave at once on the
        // team's centre, then on each ally the hit (its ground set once per unit, FreshGround) and the hero's signature,
        // captured 0.3 s in; every ally is probed. Heroes: (name, element palette, Aoe case, motif case, shock pool).
        // The proof's 12-6 team: three allies close round the area's centre (frames 174-176), the probe on each.
        var team4 = new[] { (-1.3, 0.45), (-0.8, -0.55), (0.4, -0.2) };
        bool sigShares = fx.Contains("FreshGround(_hitGround, Ground(pos))"), areaSkips = fx.Contains("AreaGround(g, radius * 1.3f");
        List<List<Timed>> Staged(string el, string motif, bool shockPool, bool legacy, bool sigOnce, bool b9904 = false, bool area = true, bool single = false)
        {
            var per = new List<List<Timed>>();
            double cx = team4.Average(t => t.Item1) * 0.3, cz = team4.Average(t => t.Item2);
            foreach (var (px, pz) in team4)
            {
                var l = new List<Timed>();
                void Add(IEnumerable<GroundCall> cs, double dx, double dz)
                {
                    foreach (var c in cs)
                    {
                        var tex = legacy ? "legacy:" + c.Tex : c.Tex;
                        l.Add(new Timed { C = new GroundCall { Tex = tex, S0 = c.S0, S1 = c.S1, K = c.K, Life = c.Life, Method = c.Method, Colour = c.Colour }, Col = Col(c.Colour, el), Dx = dx - px, Dz = dz - pz });
                    }
                }
                // b9904a87's default area layer: the core-coloured shock band (now a thin ring)
                if (area) Add(In("Aoe", AoeCase(el)).Select(c => b9904 && AoeCase(el) == "default" && c.Tex != "wall" ? new GroundCall { Tex = "shock", S0 = c.S0, S1 = c.S1, K = 0.5, Life = c.Life, Method = c.Method, Colour = "P.Core" } : c), cx, cz);
                if (area) Add(In("Shockwave").Where(c => c.Tex != "pool"), cx, cz);
                // b9904a87 (the proof's code): the wave still laid its pool (radius 2.6: 2.08-3.90 m, PoolGain x 0.6, 0.45 s)
                if (area && b9904 && shockPool) Add(new[] { new GroundCall { Tex = "pool", S0 = 2.6 * 0.8, S1 = 2.6 * 1.5, K = BattleFx.PoolGain * 0.6, Life = 0.45, Method = "Shockwave", Colour = "P.Main" } }, cx, cz);
                foreach (var (tx, tz) in single ? team4.Take(1) : team4)
                {
                    // this code: a target inside the live area flood lays no ground set of its own (SkillFx.AreaGround)
                    if (area && !b9904 && areaSkips && Math.Sqrt((tx - cx) * (tx - cx) + (tz - cz) * (tz - cz)) < 1.9 * 1.3) continue;
                    Add(In("Impact"), tx, tz);
                    if (!sigOnce) Add(In("Signature", motif), tx, tz);
                }
                per.Add(l);
            }
            return per;
        }
        double StagedKept(List<List<Timed>> per, FloorScene sc) { Peak = 0.5; try { return per.Min(l => CastContrast(l, new[] { sc }, new[] { 0.0 }, StagedFrom, StagedTo).kept); } finally { Peak = 0; } }
        // b9904a87's staged shots (main's mask already rim-only then, so legacy: false; its shock pool unless Shadow;
        // the signature's ground always laid), against proof 50399513841.
        var stagedReal = new List<(string name, double real, double model)>
        {
            ("Maelstrom staged, 12-6 night", 0.55, StagedKept(Staged("tide", "case Motif.Water", true, false, false, true), nightScene.First())),
            ("Starless Rain staged, 15-3 night", 0.60, StagedKept(Staged("shadow", "case Motif.Water", false, false, false, true), nightScene.First())),
            ("Stormrend staged, 12-6 night", 0.67, StagedKept(Staged("gale", "case Motif.Stars", true, false, false, true), nightScene.First())),
            ("Eruption staged, 12-6 night", 0.74, StagedKept(Staged("flame", "case Motif.Embers", true, false, false, true), nightScene.First())),
        };
        // The proof's Maelstrom and Starless frames also hold a battle cast (banners "Drown the Light", "Starless Rain": a foe's
        // area flood stacked on the staged one), so only the clean pairs (Stormrend, Eruption) gate the calibration; the
        // staged shots now hold the battle's turns (ShotsMode, BattleController.HoldTurns).
        var bc = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "BattleController.cs"));
        var shots = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "ShotsMode.cs"));
        check(shots.Contains("Battle.HoldTurns = true;") && bc.Contains("while (HoldTurns && !_b.Over)"), "staged skill shots: the battle holds its turns while they are shown (no battle cast stacks on a staged one)");
        var cleanStaged = stagedReal.Where(c => c.name.StartsWith("Stormrend") || c.name.StartsWith("Eruption")).ToList();
        foreach (var c in stagedReal) Console.WriteLine($"  floor model calibration (staged, b9904a87): {c.name}: real {c.real:0.00}, model {c.model:0.00}");
        // The calibration casts as main drew them (before L412): main's mask, a pool per hit, the Shadow pool.
        Timed Old(GroundCall c, string pal, double start) => new Timed { C = new GroundCall { Tex = "legacy:" + c.Tex, S0 = c.S0, S1 = c.S1, K = c.K, Life = c.Life, Method = c.Method }, Start = start, Col = Col(c.Colour, pal) };
        // Ascend buffs every ally at once (two statuses each): the unit's own ring and its neighbours' (allies ~1.1 m apart, staggered).
        var oldBuff = new List<Timed>();
        foreach (var (dx, dz) in new[] { (0.0, 0.0), (-1.1, 0.45), (1.1, -0.45), (0.0, 0.9) })
        {
            oldBuff.Add(new Timed { C = new GroundCall { Tex = "legacy:ring", S0 = 0.6, S1 = 1.6, K = 0.5, Life = 0.8 }, Col = pals["GOLD"][1], Dx = dx, Dz = dz });
            oldBuff.Add(new Timed { C = new GroundCall { Tex = "legacy:pool", S0 = 0.7, S1 = 1.8, K = BattleFx.PoolGain * 0.4, Life = 0.9 }, Col = pals["GOLD"][1], Dx = dx, Dz = dz });
        }
        var oldWinds = new List<Timed>();
        for (int h = 0; h < 4; h++) foreach (var c in h % 2 == 0 ? critCalls : In("Impact").ToList()) oldWinds.Add(Old(c, "gale", h * Impact.MultiHitGap));
        var oldRain = new List<Timed> { Old(new GroundCall { Tex = "pool", S0 = 1.9 * 1.2, S1 = 1.9 * 2.2, K = BattleFx.PoolGain, Life = 1.4, Colour = "P.Main" }, "shadow", 0) };
        foreach (var c in In("Shockwave").Where(c => c.Tex != "pool")) oldRain.Add(Old(c, "shadow", 0.45));
        Peak = 0.5; var c1 = CastContrast(oldBuff, dayScene, offsetsUnit); var c2 = CastContrast(oldWinds, nightScene, offsetsUnit);
        var c3 = CastContrast(oldRain, nightScene, offsetsArea); Peak = 0;
        var cal = new List<(string name, double real, double model, double cover)>
        {
            ("Ascend at main, 05-6 day", 0.58, c1.kept, c1.cover), ("Thousand Winds, 12-6 night", 0.53, c2.kept, c2.cover), ("Starless Rain, 15-3 night", 0.54, c3.kept, c3.cover),
        };
        foreach (var c in cal) Console.WriteLine($"  floor model calibration: {c.name}: real {c.real:0.00}, model {c.model:0.00}, lit cover {c.cover * 100:0}%");

        // The staged skill shots as this code lays them (every unit probed, every moment, every scene).
        foreach (var (sname, sel, smotif) in new[] { ("staged Maelstrom", "tide", "case Motif.Water"), ("staged Starless Rain", "shadow", "case Motif.Water"),
                     ("staged Stormrend", "gale", "case Motif.Stars"), ("staged Eruption", "flame", "case Motif.Embers"), ("staged Dawnbreak", "light", "case Motif.Stars") })
        {
            var per = Staged(sel, smotif, true, false, sigShares);
            for (int i = 0; i < per.Count; i++) casts.Add(($"{sname} (ally {i + 1})", per[i], new[] { 0.0 }));
        }
        // the staged hits without an area: Crack the Sigil (every ally), Thousand Winds (one ally), and the support staging
        foreach (var (sname, sel, smotif, single) in new[] { ("staged Crack the Sigil", "shadow", "case Motif.Runes", false), ("staged Crack the Sigil gale", "gale", "case Motif.Runes", false), ("staged Thousand Winds", "gale", "case Motif.Wind", true) })
        {
            var per = Staged(sel, smotif, false, false, sigShares, false, false, single);
            for (int i = 0; i < (single ? 1 : per.Count); i++) casts.Add(($"{sname} (ally {i + 1})", per[i], new[] { 0.0 }));
        }
        foreach (var (sname, method, pal) in new[] { ("staged Ascend", "Buff", "GOLD"), ("staged team heal", "Heal", "HEAL") })
        {
            var l = new List<Timed>();
            foreach (var (tx, tz) in team4) foreach (var tc in Cast(In(method), pal)) { tc.Dx = tx - team4[0].Item1; tc.Dz = tz - team4[0].Item2; l.Add(tc); }
            casts.Add(($"{sname} (ally 1)", l, new[] { 0.0 }));
        }
        double lowest = double.MaxValue; string lowestAt = null; var under = new List<string>(); var log = new List<string>(); var rims = new List<(string name, double rim, string at)>();
        foreach (var (name, tcalls, offs) in casts)
        {
            if (tcalls.Count == 0) continue;
            var (kept, clip, at, cover) = CastContrast(tcalls, Scenes, offs);
            double rimMin = LastRim.Count > 0 ? LastRim.Values.Min() : 0; string rimAt = LastRim.Count > 0 ? LastRim.OrderBy(kv => kv.Value).First().Key : "";
            rims.Add((name, rimMin, rimAt));
            log.Add($"{name} {kept:0.00} cover {cover * 100:0}% (margin to {BattleFx.FloorKeep}: {kept - BattleFx.FloorKeep:+0.00;-0.00}; {string.Join("+", tcalls.Select(c => c.C.Tex).Distinct())}; worst {at}; clipped {clip * 100:0}%)");
            if (kept < lowest) { lowest = kept; lowestAt = name; }
            if (kept < DiscMin || BattleFx.FloorSolid(kept, clip)) under.Add($"{name} {kept:0.00}");
        }
        foreach (var l in log) Console.WriteLine("  floor contrast (calibrated): " + l);
        foreach (var r in rims.Where(r => r.name.StartsWith("staged"))) Console.WriteLine($"  rimDelta (offline, at peak, lowest scene): {r.name} {r.rim:0.000} ({r.at})");
        // The readability line comes from effects that read well in the real build at b9904a87 (peak 0.5): Crack the Sigil
        // (proof 50399513841, frame 169: crisp purple rings at each foot) and Eruption (frame 174: the orange rings).
        Peak = 0.5;
        double RefRim(List<List<Timed>> per) { double m = double.MaxValue; foreach (var l in per) { CastContrast(l, Scenes, new[] { 0.0 }); m = Math.Min(m, LastRim.Values.Min()); } return m; }
        double refCrack = RefRim(Staged("shadow", "case Motif.Runes", true, false, false, true, false, false)), refErupt = RefRim(Staged("flame", "case Motif.Embers", true, false, false, true));
        Peak = 0;
        Console.WriteLine($"  rimDelta reference (b9904a87, readable in the real build): Crack the Sigil {refCrack:0.000}, Eruption {refErupt:0.000}; RimMin {BattleFx.RimMin}");
        var smoke = File.ReadAllText(Path.Combine(root, "..", "tools", "unity-smoke-check.sh"));
        check(shots.Contains("SkillFx.I.FlatPeak()") && shots.Contains("SBFX peak fx-skill-") && shots.Contains("rimDelta=")
              && shots.Contains("SkillFx.I.FlatRings(") && shots.Contains("RingRim(") && smoke.Contains("FAINT$") && smoke.Contains("FAINT?$"),
            "staged skill shots: taken at their ground effects' peak (age logged), rimDelta measured per ring drawn and logged, FAINT? printed (FAINT fails once BattleFx.RimGate is on)");
        // L412 round 6 (proof 50418346571: one matrix shot read twice its draws): SBBUDGET's render counters never overlap an
        // SBFX measurement. SceneFloor marks the frames it drew and leaves two clean ones; LogBudget keeps the worst of
        // only the clean frames since; and every SceneFloor call comes after its shot's LogBudget, never between a shot and it.
        {
            var floorAt = shots.IndexOf("IEnumerator SceneFloor("); var floorEnd = shots.IndexOf("IEnumerator ShotNow(", floorAt);
            var floor = floorAt >= 0 && floorEnd > floorAt ? shots.Substring(floorAt, floorEnd - floorAt) : "";
            var lines = shots.Split('\n'); var bad = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].Contains("yield return SceneFloor(")) continue;
                bool budgeted = false;
                for (int j = i - 1; j >= Math.Max(0, i - 4) && !budgeted; j--) if (lines[j].Contains("LogBudget(")) budgeted = true;
                if (!budgeted) bad.Add($"line {i + 1}");
            }
            // the review videos' recorder too (ShotsMode.Trailer.cs Clip, used by ShotsMode.Video.cs): every frame it saves is marked
            var recLines = new[] { "ShotsMode.Trailer.cs", "ShotsMode.Video.cs" }.SelectMany(f => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f)).Split('\n'));
            var capLines = lines.Concat(recLines).Where(l => (l.Contains("ScreenCapture.CaptureScreenshotAsTexture") || l.Contains(".ReadPixels(")) && !l.TrimStart().StartsWith("//")).ToList();
            var unmarked = capLines.Where(l => !l.Contains("MarkOffscreen(); ")).ToList();
            check(floor.Contains("MarkOffscreen(floorFrom);") && floor.Contains("yield return null; yield return null;")
                  && shots.Contains("PerfBudgets.CleanWorst(_bDraws, _offscreen, PerfBudgets.BudgetWindow, from)") && shots.Contains("EnsureBudgetSampler(); MarkShotSetup();") && shots.Contains("SBBUDGET-FRAMES") && shots.Contains("RenderPipelineManager.beginCameraRendering += (ctx, c) => NoteRender(c);") && shots.Contains("PerfBudgets.ExtraRender(rl)") && shots.Contains("PerfBudgets.PerRender(") && shots.Contains("yield return BudgetSettle();") && shots.Contains("clean render samples {used.Count} under") && shots.Contains("frames={") && shots.Contains("IEnumerator BudgetSampler()")
                  && capLines.Count >= 10 && unmarked.Count == 0 && bad.Count == 0,
                $"SBBUDGET never reads a frame that rendered off screen: SceneFloor and all {capLines.Count} captures/readbacks are marked (MarkOffscreen), LogBudget keeps the worst clean frame and logs frames=, and each SceneFloor follows its shot's LogBudget" + (bad.Count > 0 ? "; SceneFloor without LogBudget before it at " + string.Join(", ", bad) : "") + (unmarked.Count > 0 ? "; unmarked: " + string.Join(" | ", unmarked.Select(l => l.Trim())) : ""));
        }
        // L412: the offline rim reading does not predict the build's (Crack the Sigil 0.39-0.43 offline, 0.13 in the build), so
        // it is logged, not checked. The line is the build's, on its frames: readable rings 0.24-0.46 pass, the faint one 0.13 fails.
        var faint = rims.Where(r => r.name.StartsWith("staged") && BattleFx.RimFaint(r.rim)).Select(r => $"{r.name} {r.rim:0.000}").ToList();
        if (faint.Count > 0) Console.WriteLine("  rimDelta under RimMin offline (logged, L412): " + string.Join(", ", faint));
        check(BattleFx.RimMin > 0.133 + 0.03 && BattleFx.RimMin < 0.241 - 0.03 && BattleFx.RimBandTo <= 1.0 && BattleFx.RimOutFrom > 1.0,
            $"readability line (L412): RimMin {BattleFx.RimMin} sits between the faint ring (0.133, b0ae7770 Thousand Winds) and the faintest readable one (0.241, Dawnbreak) with 0.03 to spare each side, sampled on the rim band and the floor outside it");
        // The night readings (the two this round fixes) are reproduced. The day Ascend reading (0.58, 05-6) is not: the model
        // rates main's buff rings 1.0+ there even with the whole team's rings, so something else in that frame (another
        // effect, bloom off the bright floor) took the contrast; it stays logged as an open gap (L412), not tuned away.
        var night = cal.Where(c => c.name.Contains("night")).ToList(); var day = cal.First(c => c.name.Contains("day"));
        var staged = new[] { "thousand-winds", "starless-rain", "ascend", "fresh-from-the-oven", "eruption", "maelstrom", "stormrend", "dawnbreak" };
        var missing = staged.Where(n => !shots.Contains($"\"{n}\"")).ToList();
        check(missing.Count == 0, "floor contrast: every ground-disc skill (area ults per element, multi-hit, buff, heal) has a staged scene shot with the floor check" + (missing.Count > 0 ? ": missing " + string.Join(", ", missing) : ""));
        check(cleanStaged.All(c => Math.Abs(c.model - c.real) <= CalibrationTolerance),
            $"floor model calibrated on the clean staged shots of proof 50399513841 within {CalibrationTolerance} ({string.Join("; ", cleanStaged.Select(c => $"{c.name} real {c.real:0.00} model {c.model:0.00}"))}); with a battle cast stacked (logged): {string.Join("; ", stagedReal.Except(cleanStaged).Select(c => $"{c.name} real {c.real:0.00} model {c.model:0.00}"))}");
        check(night.All(c => c.model <= c.real + CalibrationTolerance),
            $"floor model: never more optimistic than the older night readings by over {CalibrationTolerance} ({string.Join("; ", night.Select(c => $"{c.name} real {c.real:0.00} model {c.model:0.00}"))}); day not reproduced ({day.name} real {day.real:0.00} model {day.model:0.00}, open gap)");
        var ring = Sigilbound.Client.FxTextures.BuffRing(TexN); double inner = 0;
        for (int x = TexN / 2; x < TexN; x++) { double d = (x / (TexN - 1.0)) * 2 - 1; if (d < 0.7) inner = Math.Max(inner, ring[((TexN / 2) * TexN + x) * 4 + 3]); }
        var buff = casts.First(c => c.name == "buff (Ascend)");
        check(buff.calls.Count == 1 && buff.calls[0].C.Tex == "buffRing" && inner == 0, "Ascend / buff ground: one thin rim-weighted ring, no pool, clear inside 0.7 of its radius");
        check(under.Count == 0 && skipped.Count == 0 && missed.Count == 0 && casts.Count >= 40,
            $"every ground disc or ring cast ({casts.Count}, every on-floor SkillFx decal) keeps at least {DiscMin} of the floor's contrast in the calibrated model, gate {BattleFx.FloorKeep} (lowest {lowest:0.00}, {lowestAt})"
            + (under.Count > 0 ? "; under: " + string.Join(", ", under) : "") + (missed.Count > 0 ? "; not in a cast: " + string.Join(", ", missed) : "") + (skipped.Count > 0 ? "; unread: " + string.Join(", ", skipped) : ""));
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

    static readonly HashSet<string> GroundNames = new HashSet<string> { "dot", "ring", "crack", "burst", "rune", "glow", "shock", "rays", "flare", "caustic", "foam", "lava", "pool", "buffRing", "hotRim", "swirl" };
    static void Sources(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "battle scenes fx: client sources not found here (skipped)"); return; }
        string C(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        var fx = C("SkillFx.cs"); var arena = C("ArenaReact.cs"); var shader = C(Path.Combine("Shaders", "SigilCharacterPainted.shader"));
        var models = C("HeroModels.cs"); var vfx = C("Vfx.cs"); var bars = C("BattleController.Bars.cs");
#if SB_FXTEX   // the sims job checks out Tests~ and Core alone (CoreTests.csproj)
        // Trails: a trail with no picture draws as a flat bar (owner, 2026-12-29). Every element has one that fades to nothing on
        // both long edges and at the tail, and only LightTrail and Ashmira's own trail take a trail from the pool.
        var bars2 = new List<string>(); const int tn = 128;
        foreach (var style in Sigilbound.Client.FxTextures.TrailStyles)
        {
            var px = Sigilbound.Client.FxTextures.Trail(tn, style); float A(int x, int y) => px[(y * tn + x) * 4 + 3];
            float edge = 0, body = 0; for (int x = 0; x < tn; x++) { edge = Math.Max(edge, Math.Max(A(x, 0), A(x, tn - 1))); for (int y = 0; y < tn; y++) body = Math.Max(body, A(x, y)); }
            for (int y = 0; y < tn; y++) edge = Math.Max(edge, A(tn - 1, y));
            if (edge > 0.01f || body < 0.6f) bars2.Add($"{style}: edge {edge:0.00}, body {body:0.00}");
        }
        var trailSrc = string.Join("\n", Directory.GetFiles(Path.Combine(root, "Assets", "Sigilbound", "Client"), "SkillFx*.cs").Select(File.ReadAllText));
        check(bars2.Count == 0 && Regex.Matches(trailSrc, @"= TakeTrail\(").Count == 2 && trailSrc.Contains("tr.sharedMaterial = _trailMats[StyleOf(p)]") && Enum.GetNames(typeof(Element)).All(e => Sigilbound.Client.FxTextures.TrailStyles.Contains(e.ToLowerInvariant())),
            "trails: every element's trail has a picture with soft edges and a fading tail, and no trail is drawn as a bare strip" + (bars2.Count > 0 ? ": " + string.Join("; ", bars2) : ""));
#endif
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
              && shotsSrc.Contains("yield return SceneFloor($\"fx-skill-{name}-staged\", Battle.LastAreaAt);") && bars.Contains("public bool StageSkill(string heroId, int idx, Element? el = null, bool sound = false)")
              && shotsSrc.Contains("Battle.ModelsPending()") && cv.Contains("_shadow.gameObject.SetActive(!AwaitingModel)") && cv.Contains("AwaitingModel = false; ShadowFollowsBody();")
              && fx.Contains("OnBody(c, 1.3f * fl)") && fx.Contains("OnBody(P.Core, 1.0f), 1.0f, 0.2f"),
            "E2/E4 round 8: staged Rake, Crack the Sigil and Dawnbreak in their scenes with the floor check; models loaded before scene shots; no shadow without a body; storm flash capped");
        // Round 9: walls are soft veils (silhouette falloff, eased fade, lower strength); the crit starburst sits off the torso.
        var pillar = C(Path.Combine("Shaders", "SigilFxPillar.shader"));
        check(pillar.Contains("edge *= smoothstep(0.0, max(_RimSoft, 1e-3), facing);") && pillar.Contains("else vert *= vert;") && fx.Contains("_RimSoft\", (float)BattleFx.PillarRimSoft")
              && BattleFx.WallVeil <= 0.6 && BattleFx.PillarRimSoft >= 0.2 && fx.Contains("k * (float)BattleFx.WallVeil") && fx.Contains("var star = CritStarAt(pos);") && BattleFx.CritOffset >= 0.5 && BattleFx.CritScale <= 0.75,
            "E2/E3 round 9: walls fade at their sides and top (no glass box) at a lower strength; the crit starburst is beside the body, smaller");
        // Hollow bodies at night (15-6): the night glow and the rims are turned down on them in both shader paths, never by day.
        var paintedNight = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "Shaders", "SigilCharacterPainted.shader"));
        check(Regex.Matches(paintedNight, @"HollowAtNight\(kHollowNight\)").Count == 2 && Regex.Matches(paintedNight, @"HollowAtNight\(kHollowNightEdge\)").Count == 5
              && paintedNight.Contains("step(0.001, _SigilNightRim)")
              && paintedNight.Contains(FormattableString.Invariant($"kHollowNight = {BattleFx.HollowNight}, kHollowNightEdge = {BattleFx.HollowNightEdge};")),
            "Hollow bodies stay dark at night: the night glow, rim and key edge are turned down in both shader paths, daytime untouched");
        // Round 10: the Tide area is a rim-weighted pool, not a caustic plate; the floor gate keeps 0.6 of the contrast; the stagger
        // peak and main's Abyssal Spear bolt are staged.
        check(!fx.Contains("case Element.Tide: GroundFx(_caustic") && fx.Contains("case Element.Tide: GroundFx(_pool") && BattleFx.FloorKeep >= 0.6
              && shotsSrc.Contains("ShotNow(\"fx-titan-stagger-peak\")") && shotsSrc.Contains("ShotNow(\"fx-bolt-abyssal-spear-staged\")") && shotsSrc.Contains("Battle.StageSkillOnTitan(\"azura\", 2)"),
            "E2/E5 round 10: water areas see-through, floor gate at 0.6, stagger peak and Abyssal Spear bolt staged");
        check(BattleFx.DomeOpacity <= 0.5 && BattleFx.DomeCore <= 0.05 && fx.Contains("BattleFx.DomeOpacity") && !fx.Contains("Debris(pos, N(5), 2.4f"),
            "Shield dome and crit flash: a low fresnel rim, no dot over the hero, no dark rock chunks in the flash");
        check(BattleFx.BoltForks >= 3 && fx.Contains("BattleFx.FlashNear") && arena.Contains("RockMat()") && BattleFx.RockLift > 1 && BattleFx.RockGlow > 0,
            "E4 storm bolt: 3 forks, the flash drawn on the camera's side of the team; falling rocks lit (no black blobs)");
        // Falling rocks: the Titan's keep their ember glow; where the motes are spray or snow the rock stays stone (15-6 on Low: pink balls).
        double[] Glow(Biome b) { int v = Convert.ToInt32(b.MoteColor.Substring(1), 16); return BattleFx.RockGlowOf((v >> 16) / 255.0, (v >> 8 & 255) / 255.0, (v & 255) / 255.0); }
        double Bright(double[] c) => Math.Max(c[0], Math.Max(c[1], c[2]));
        var lands = Enumerable.Range(0, GameData.Chapters.Length).Select(c => SceneGen.Generate(c, 1).Biome).Distinct().ToList();
        var pale = lands.Where(b => { var c = Glow(b); return Bright(c) > 0.08 && (c[0] - c[2]) / Bright(c) < 0.55; }).Select(b => b.Name).ToList();
        check(pale.Count == 0 && Bright(Glow(Biomes.Titan)) > 0.3 && Bright(Glow(lands.First(b => b.Name == "storm coast"))) < 0.08 && arena.Contains("BattleFx.RockGlowOf(Tint.r, Tint.g, Tint.b)"),
            "falling rocks glow like embers only over fire; elsewhere they stay stone, never pale balls" + (pale.Count > 0 ? " - pale: " + string.Join(", ", pale) : ""));
        check(!fx.Contains("GroundFx(_dot, pos,") && Regex.Matches(fx, @"GroundFx\(_pool,").Count >= 4 && fx.Contains("FxTextures.Pool("),   // L412: the shockwave's pool went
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
