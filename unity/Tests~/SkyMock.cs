// `dotnet run -- skymock <dir>`: offline mock-ups of the real sky from the game's own colour code (Core/SkyColors,
// SkyProfile, SceneGen.LightOf): the painted sky arc (its gradient, feathered top and faded ends, no clouds), the dome
// behind it, the stars and the sun or moon, seen from the default battle eye turned toward the body like ShotsMode's
// "-up" frames. Writes PPM images (one per case, plus "before" frames with build 2's undecoded dome and hard arc top).
using System;
using System.IO;
using Sigilbound.Core;

static class SkyMock
{
    const int W = 640, H = 360;

    public static void Run(string dir)
    {
        Directory.CreateDirectory(dir);
        var day = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);
        var cases = new (string name, DateTime utc, double lat, double lon, int ch, int st)[]
        {
            ("night-ny-2200", day.AddHours(27), 40.7, -74.0, 0, 1),
            ("dusk-ny-1640", day.AddHours(21.67), 40.7, -74.0, 0, 1),
            ("dawn-ny-0700", day.AddHours(12), 40.7, -74.0, 0, 1),
            ("noon-ny-1200", day.AddHours(17), 40.7, -74.0, 0, 1),
            ("sydney-1200", day.AddHours(1), -33.9, 151.2, 0, 1),
            ("lair-ny-1200", day.AddHours(17), 40.7, -74.0, 6, 5),
        };
        foreach (var k in cases)
        {
            var sky = SkyState.At(k.utc, k.lat, k.lon, k.name);
            var li = SceneGen.LightOf(k.ch, k.st, false, false, sky);
            foreach (var before in new[] { false, true })
            {
                if (before && k.name != "sydney-1200" && k.name != "night-ny-2200") continue;
                var px = Render(li, k.ch, before);
                var path = Path.Combine(dir, k.name + (before ? "-before" : "") + ".ppm");
                using (var f = File.Create(path))
                {
                    var head = System.Text.Encoding.ASCII.GetBytes($"P6\n{W} {H}\n255\n");
                    f.Write(head, 0, head.Length); f.Write(px, 0, px.Length);
                }
                Console.WriteLine($"{path}: sun {sky.Sun.Elevation:0.0} band {li.Mood} sky el {li.SkyElevation:0.0} {(li.DiscMoon ? "moon" : "sun")} el {li.DiscElevation:0.0}");
            }
        }
    }

    static double Smooth(double a, double b, double v) { double t = Math.Max(0, Math.Min(1, (v - a) / (b - a))); return t * t * (3 - 2 * t); }

    static byte[] Render(SceneLight li, int chapter, bool before)
    {
        var b = Biomes.Of(chapter);
        var top = Rgb.Hex(b.SkyTop); var bottom = Rgb.Hex(b.SkyBottom);
        // Arena: later stops drift toward dusk inside the chapter palette (approximated: the zenith darkens)
        if (li.Dusk > 0) top = Rgb.Lerp(top, top.Times(0.55), li.Night ? 0.7 : li.Dusk);
        var (h, z) = before ? (bottom, top) : SkyColors.Of(li.SkyElevation, bottom, top, b.Storm);
        double stars = before ? 0 : SkyColors.Stars(li.SkyElevation, 2, b.Storm) * (1 - 0.5 * b.Clouds);
        var field = SkyColors.StarField(SkyColors.StarCount(2));
        var view = BattleLayout.View(BattleLayout.DefaultCamera, 16.0 / 9, false);
        var eye = view.Eye;
        double yaw = li.DiscYaw * Math.PI / 180, el = li.DiscElevation;
        double p = Math.Max(-8, Math.Min(40, el - 14)) * Math.PI / 180;
        var f = new V3(Math.Sin(yaw) * Math.Cos(p), Math.Sin(p), Math.Cos(yaw) * Math.Cos(p));
        var r = new V3(0, 1, 0).Cross(f).Normalized; var u = f.Cross(r);
        double tv = Math.Tan(62 * Math.PI / 360), ta = tv * W / H;
        var disc = new V3(Math.Sin(yaw) * Math.Cos(el * Math.PI / 180), Math.Sin(el * Math.PI / 180), Math.Cos(yaw) * Math.Cos(el * Math.PI / 180));
        // SkyDisc.Look (the moon, or the band's sun)
        Rgb dc, hc; double dDeg, hDeg;
        if (li.DiscMoon) { dc = new Rgb(0.86, 0.9, 1).Times(before ? 0.85 : 0.95); hc = Rgb.Lerp(new Rgb(0.55, 0.65, 1), h, 0.3).Times(before ? 0.2 : 0.26); dDeg = 3.2; hDeg = before ? 16 : 18; }
        else if (li.Mood == Mood.Dusk) { dc = new Rgb(1, 0.58, 0.32); hc = Rgb.Lerp(new Rgb(1, 0.45, 0.22), h, 0.3).Times(0.6); dDeg = 4.6; hDeg = 40; }
        else if (li.Mood == Mood.Golden) { dc = new Rgb(1, 0.8, 0.52); hc = Rgb.Lerp(new Rgb(1, 0.62, 0.32), h, 0.25).Times(0.5); dDeg = 4.2; hDeg = 36; }
        else if (li.Mood == Mood.Late) { dc = new Rgb(1, 0.93, 0.78); hc = Rgb.Lerp(new Rgb(1, 0.85, 0.6), h, 0.2).Times(0.4); dDeg = 3.9; hDeg = 32; }
        else { dc = new Rgb(1, 0.97, 0.9); hc = Rgb.Lerp(new Rgb(1, 0.92, 0.75), h, 0.2).Times(0.35); dDeg = 3.8; hDeg = 30; }
        double up = Smooth(-2, 1.5, el);
        var ground = Rgb.Hex(b.SceneGround).Times(li.WorldTint);

        var px = new byte[W * H * 3];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                double sx = (2 * (x + 0.5) / W - 1) * ta, sy = (1 - 2 * (y + 0.5) / H) * tv;
                var d = (f + r * sx + u * sy).Normalized;
                // the dome behind everything: its vertex colours (before: handed over undecoded, so shown too light)
                var domeHit = DomeHit(eye, d);
                var dome = SkyColors.At(h, z, before ? Math.Pow(Smooth(-8, 28, domeHit), 0.8) : SkyColors.DomeT(domeHit));
                if (before) dome = new Rgb(Rgb.ToSrgb(dome.R), Rgb.ToSrgb(dome.G), Rgb.ToSrgb(dome.B));
                var c = dome;
                // the stars (after the painted sky in the real draw order; drawn on the dome here, then the arc's alpha
                // hides those behind its opaque part, close enough for a mock)
                // the painted sky arc
                var (hit, au, ah) = ArcHit(eye, d);
                double arcA = 0; Rgb arc = default;
                if (hit)
                {
                    arcA = Smooth(0, 0.1, au) * Smooth(0, 0.1, 1 - au) * (before ? 1 : SkyColors.ArcAlphaAt(ah));
                    arc = SkyColors.At(h, z, SkyColors.ArcT(SkyColors.ArcVTop * ah));
                    c = Rgb.Lerp(c, arc, arcA);
                }
                if (stars > 0)
                    foreach (var s in field)
                    {
                        double ang = Math.Acos(Math.Max(-1, Math.Min(1, s.dir.Dot(d)))) * 180 / Math.PI, half = s.size * 0.8;
                        if (ang < half) c = Rgb.Lerp(c, new Rgb(0.92, 0.95, 1), s.bright * stars * (1 - ang / half));
                    }
                // the disc and halo: additive light (linear)
                if (up > 0.01)
                {
                    double a = Math.Acos(Math.Max(-1, Math.Min(1, disc.Dot(d)))) * 180 / Math.PI;
                    double rh = a / (hDeg / 2), rd = a / (dDeg / 2);
                    double kh = rh < 1.5 ? SkyProfile.Halo(rh) : 0;
                    double kd = rd < 1.5 ? (li.DiscMoon ? SkyProfile.Moon(rd, 0) : SkyProfile.Sun(rd)) : 0;
                    var lin = c.Linear;
                    lin = new Rgb(lin.R + (hc.R * kh + dc.R * kd) * up, lin.G + (hc.G * kh + dc.G * kd) * up, lin.B + (hc.B * kh + dc.B * kd) * up);
                    c = new Rgb(Rgb.ToSrgb(Math.Min(1, lin.R)), Rgb.ToSrgb(Math.Min(1, lin.G)), Rgb.ToSrgb(Math.Min(1, lin.B)));
                }
                // the ground (flat, at y 0) in front of everything below the horizon
                if (d.Y < 0)
                {
                    double t = -eye.Y / d.Y; var g = eye + d * t;
                    if (Math.Abs(g.X) < 60 && g.Z < 60 && g.Z > -60) c = Rgb.Lerp(ground, h.Times(0.6), Smooth(20, 45, Math.Sqrt(g.X * g.X + g.Z * g.Z)) * 0.5);
                }
                int i = (y * W + x) * 3;
                px[i] = (byte)(Math.Max(0, Math.Min(1, c.R)) * 255); px[i + 1] = (byte)(Math.Max(0, Math.Min(1, c.G)) * 255); px[i + 2] = (byte)(Math.Max(0, Math.Min(1, c.B)) * 255);
            }
        return px;
    }

    static double DomeHit(V3 eye, V3 d)
    {
        var o = eye - new V3(0, SkyColors.DomeY, 0);
        double bq = o.Dot(d), cq = o.Dot(o) - SkyColors.DomeRadius * SkyColors.DomeRadius;
        double t = -bq + Math.Sqrt(Math.Max(0, bq * bq - cq));
        var hit = o + d * t;
        return Math.Asin(Math.Max(-1, Math.Min(1, hit.Y / SkyColors.DomeRadius))) * 180 / Math.PI;
    }

    // The ray against the arc's vertical cards: nearest hit in front, its u along the strip and its height fraction.
    static (bool hit, double u, double h) ArcHit(V3 eye, V3 d)
    {
        double W2 = SkyColors.ArcHalfW, Z = SkyColors.ArcZ, B = SkyColors.ArcBackZ, c = 8;
        var path = new[] { (-W2, B), (-W2, Z - c), (-W2 + c, Z), (W2 - c, Z), (W2, Z - c), (W2, B) };
        var len = new double[path.Length];
        for (int i = 1; i < path.Length; i++) len[i] = len[i - 1] + Math.Sqrt(Math.Pow(path[i].Item1 - path[i - 1].Item1, 2) + Math.Pow(path[i].Item2 - path[i - 1].Item2, 2));
        double best = 1e9, bu = 0, bh = 0; bool any = false;
        for (int i = 1; i < path.Length; i++)
        {
            double ax = path[i - 1].Item1, az = path[i - 1].Item2, ex = path[i].Item1 - ax, ez = path[i].Item2 - az;
            double den = d.X * ez - d.Z * ex;
            if (Math.Abs(den) < 1e-9) continue;
            double t = ((ax - eye.X) * ez - (az - eye.Z) * ex) / den;
            double s = ((ax - eye.X) * d.Z - (az - eye.Z) * d.X) / den;
            if (t <= 0 || s < 0 || s > 1 || t >= best) continue;
            double y = eye.Y + d.Y * t, hf = (y - SkyColors.ArcY0) / SkyColors.ArcHeight;
            if (hf < 0 || hf > 1) continue;
            best = t; any = true; bu = (len[i - 1] + s * (len[i] - len[i - 1])) / len[path.Length - 1]; bh = hf;
        }
        return (any, bu, bh);
    }
}
