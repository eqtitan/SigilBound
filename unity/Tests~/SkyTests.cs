// Real-sun sky (owner decision 2026-11-28): Core/SolarClock (NOAA sun, low-precision moon, bands, face-the-equator
// mapping, the location estimate), SceneGen.LightOf under a real sky (night by design stays night, the Titan keeps its
// light, a 12 degree shadow floor, light and disc on one line), the deterministic tour clock, the one-time location
// question in the pop-up queue, and the client wiring (no network, coarse location only, both builds).
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;

static class SkyTests
{
    static DateTime U(int y, int mo, int d, int h, int mi = 0) => new DateTime(y, mo, d, h, mi, 0, DateTimeKind.Utc);

    // The highest the sun gets on a UTC day (minute steps) and when.
    static (double el, double az, DateTime at) Peak(DateTime day, double lat, double lon)
    {
        var best = (el: -999.0, az: 0.0, at: day);
        for (int m = 0; m < 1440; m++)
        {
            var t = day.AddMinutes(m); var p = SolarClock.Sun(t, lat, lon);
            if (p.Elevation > best.el) best = (p.Elevation, p.Azimuth, t);
        }
        return best;
    }

    static double Sep(SkyPos a, SkyPos b)
    {
        double r = Math.PI / 180;
        double c = Math.Sin(a.Elevation * r) * Math.Sin(b.Elevation * r) + Math.Cos(a.Elevation * r) * Math.Cos(b.Elevation * r) * Math.Cos((a.Azimuth - b.Azimuth) * r);
        return Math.Acos(Math.Max(-1, Math.Min(1, c))) / r;
    }

    // The tour's sky cases as numbers (what SBSKY logs in a real build), and with csv sun paths in camera angles:
    // yaw relative to the default camera's heading (negative = left) and elevation, every 10 minutes.
    public static void Probe(bool csv)
    {
        var day = U(2026, 11, 28, 0);
        var cases = new (string name, DateTime utc, double lat, double lon, int ch, int st)[]
        {
            ("ny-0700", day.AddHours(12), 40.7, -74.0, 0, 1), ("ny-1200", day.AddHours(17), 40.7, -74.0, 0, 1),
            ("ny-1730", day.AddHours(22.5), 40.7, -74.0, 0, 1), ("ny-2200", day.AddHours(27), 40.7, -74.0, 0, 1),
            ("sydney-1200", day.AddHours(1), -33.9, 151.2, 0, 1), ("lair-ny-1200", day.AddHours(17), 40.7, -74.0, 6, 5),
            ("ny-solstice-noon", U(2026, 6, 21, 16, 57), 40.7128, -74.006, 0, 1), ("tour-fixed", SkyClock.FixedUtc, SkyClock.FixedLat, SkyClock.FixedLon, 0, 1),
        };
        if (!csv)
        {
            Console.WriteLine("case\tsun el/az\tmoon el/az\tband\tlight pitch/yaw\tdisc el/yaw (rel. camera)\tbody");
            foreach (var k in cases)
            {
                var sky = SkyState.At(k.utc, k.lat, k.lon, k.name); var li = SceneGen.LightOf(k.ch, k.st, false, false, sky);
                Console.WriteLine($"{k.name}\t{sky.Sun.Elevation:0.0}/{sky.Sun.Azimuth:0}\t{sky.Moon.Elevation:0.0}/{sky.Moon.Azimuth:0}\t{li.Mood}\t{li.SunPitch:0.0}/{li.SunYaw:0}\t{li.DiscElevation:0.0}/{SolarClock.Wrap180(li.DiscYaw - SolarClock.CameraHeading):0}\t{(li.DiscMoon ? "moon" : "sun")}{(li.DesignNight ? " (night by design)" : "")}");
            }
            return;
        }
        Console.WriteLine("path,minute,rel_yaw,elevation");
        foreach (var (name, d0, lat, lon) in new[] { ("ny-nov28", day.AddHours(5), 40.7, -74.0), ("ny-jun21", U(2026, 6, 21, 4), 40.7, -74.0), ("sydney-nov28", U(2026, 11, 27, 13), -33.9, 151.2) })
            for (int m = 0; m < 1440; m += 10)
            {
                var p = SolarClock.Sun(d0.AddMinutes(m), lat, lon);
                if (p.Elevation < -3) continue;
                Console.WriteLine($"{name},{m},{SolarClock.Wrap180(SolarClock.SceneYaw(p.Azimuth, lat) - SolarClock.CameraHeading):0.00},{p.Elevation:0.00}");
            }
    }

    public static void Run(Action<bool, string> check)
    {
        var keep = SkyClock.Current; SkyClock.Current = null;
        try { Sun(check); Moon(check); Bands(check); Mapping(check); Guess(check); Light(check); Looks(check); Profiles(check); Edge(check); Colors(check); Join(check); Tour(check); Popups(check); Sources(check); }
        finally { SkyClock.Current = keep; }
    }

    // ---------- the sun against NOAA's solar calculator ----------
    static void Sun(Action<bool, string> check)
    {
        // New York (40.7128 N, 74.0060 W), June solstice 2026: solar noon about 12:57 EDT (16:57 UTC) at 72.7 degrees, due south.
        var ny = Peak(U(2026, 6, 21, 0), 40.7128, -74.006);
        check(Math.Abs(ny.el - 72.7) < 0.3 && Math.Abs(ny.az - 180) < 1.5 && Math.Abs((ny.at - U(2026, 6, 21, 16, 57)).TotalMinutes) <= 3,
            $"sky: New York's solstice noon sun reaches about 72.6-72.7 degrees due south near 16:57 UTC ({ny.el:0.00} az {ny.az:0.0} at {ny.at:HH:mm})");
        // Sunrise there that morning: azimuth about 58 degrees (north of east).
        DateTime rise = U(2026, 6, 21, 8);
        while (SolarClock.Sun(rise, 40.7128, -74.006).Elevation < -0.833) rise = rise.AddMinutes(1);
        var r = SolarClock.Sun(rise, 40.7128, -74.006);
        check(Math.Abs(r.Azimuth - 58) < 1.5 && Math.Abs((rise - U(2026, 6, 21, 9, 25)).TotalMinutes) <= 4,
            $"sky: New York's solstice sunrise is in the north-east, about 05:25 EDT ({rise:HH:mm}Z, az {r.Azimuth:0.0})");
        // London, December solstice: a 15 degree noon sun in the south.
        var lon = Peak(U(2026, 12, 21, 0), 51.5, -0.13);
        check(Math.Abs(lon.el - 15.1) < 0.35 && Math.Abs(lon.az - 180) < 1.5, $"sky: London's midwinter noon sun is about 15 degrees up, south ({lon.el:0.00}, az {lon.az:0.0})");
        // Sydney, December solstice: about 79.6 degrees, and to the NORTH (southern hemisphere).
        var syd = Peak(U(2026, 12, 21, 0), -33.87, 151.21);
        check(Math.Abs(syd.el - 79.6) < 0.35 && (syd.az < 2 || syd.az > 358), $"sky: Sydney's midsummer noon sun is about 79.6 degrees up, due north ({syd.el:0.00}, az {syd.az:0.0})");
        // The equator at the March equinox: the noon sun is overhead.
        var eq = Peak(U(2026, 3, 20, 0), 0, -78.5);
        check(eq.el > 89.3, $"sky: at the equator on the March equinox the noon sun is overhead ({eq.el:0.00})");
        check(SolarClock.Sun(U(2026, 6, 21, 4), 40.7, -74).Elevation < -15, "sky: New York at midnight in June: the sun is well below the horizon");
    }

    // ---------- the moon: low precision, checked against eclipses ----------
    static void Moon(Action<bool, string> check)
    {
        // Total lunar eclipse, 3 March 2026 (greatest about 11:33 UTC): the moon stands opposite the sun.
        var s = SolarClock.Sun(U(2026, 3, 3, 11, 33), 20, -150); var m = SolarClock.Moon(U(2026, 3, 3, 11, 33), 20, -150);
        check(Math.Abs(Sep(s, m) - 180) < 2.5, $"sky: at the March 2026 lunar eclipse the moon is opposite the sun ({Sep(s, m):0.0} degrees apart)");
        // Total solar eclipse, 12 August 2026 (greatest about 17:46 UTC near 65.2 N 25.2 W): the moon covers the sun
        // (our moon is geocentric, so up to a degree of parallax on top of its own error).
        s = SolarClock.Sun(U(2026, 8, 12, 17, 46), 65.2, -25.2); m = SolarClock.Moon(U(2026, 8, 12, 17, 46), 65.2, -25.2);
        check(Sep(s, m) < 2.5, $"sky: at the August 2026 solar eclipse the moon sits on the sun ({Sep(s, m):0.0} degrees apart)");
    }

    // ---------- the time-of-day band ----------
    static void Bands(Action<bool, string> check)
    {
        var want = new (double el, Mood m)[] { (-30, Mood.Night), (-6.01, Mood.Night), (-6, Mood.Dusk), (0, Mood.Dusk), (2.9, Mood.Dusk), (3, Mood.Golden), (11.9, Mood.Golden), (12, Mood.Late), (24.9, Mood.Late), (25, Mood.Day), (72.6, Mood.Day) };
        var bad = want.Where(w => SolarClock.BandOf(w.el) != w.m).Select(w => $"{w.el}->{SolarClock.BandOf(w.el)}").ToList();
        check(bad.Count == 0, "sky: bands from the sun's elevation: night below -6, dusk to 3, golden to 12, late to 25, then day" + (bad.Count > 0 ? " (" + string.Join(", ", bad) + ")" : ""));
        // A New York day in late November walks through every band.
        var day = Enumerable.Range(0, 24).Select(h => SkyState.At(U(2026, 11, 28, 5).AddHours(h), 40.7, -74).Band).Distinct().ToList();
        check(day.Count == 5, $"sky: a New York day passes through all five bands ({string.Join(",", day)})");
    }

    // ---------- face the equator ----------
    static void Mapping(Action<bool, string> check)
    {
        double head = SolarClock.CameraHeading;
        check(Math.Abs(head - (-BattleLayout.Camera(BattleLayout.DefaultCamera).Yaw)) < 1e-9 && Math.Abs(head + 15) < 1e-9, $"sky: the equator lies along the default camera's heading ({head:0.0} degrees yaw)");
        check(Math.Abs(SolarClock.SceneYaw(180, 40) - head) < 1e-9 && Math.Abs(SolarClock.SceneYaw(0, -34) - head) < 1e-9,
            "sky: south is straight ahead of the default camera in the north, north straight ahead in the south");
        // Where east lands on screen in the default battle view (landscape): left in the north, right in the south.
        var v = BattleLayout.View(BattleLayout.DefaultCamera, 16.0 / 9, false);
        double ScreenX(double az, double lat)
        {
            double y = SolarClock.SceneYaw(az, lat) * Math.PI / 180;
            var p = v.Eye + new V3(Math.Sin(y) * 100, 0, Math.Cos(y) * 100);
            var q = BattleLayout.ProjectTo(v.Eye, new V3(v.Target.X, v.Eye.Y, v.Target.Z), v.Fov, 16.0 / 9, p);
            return q?.x ?? double.NaN;
        }
        check(ScreenX(120, 40.7) < 0 && ScreenX(240, 40.7) > 0 && ScreenX(60, -33.9) > 0 && ScreenX(300, -33.9) < 0,
            "sky: the northern sun rises on the left and sets on the right; the southern sun rises on the right");
        check(Math.Abs(SolarClock.AzimuthOf(SolarClock.SceneYaw(123, 40), 40) - 123) < 1e-9 && Math.Abs(SolarClock.AzimuthOf(SolarClock.SceneYaw(17, -20), -20) - 17) < 1e-9,
            "sky: scene yaw and compass azimuth map back and forth");
        // Over a winter day in New York the sun is in front of the camera (within 90 degrees of its heading) from about
        // 9:00 to 15:00 EST, i.e. for most of the daylight.
        int up = 0, ahead = 0;
        for (int m = 0; m < 1440; m += 10)
        {
            var p = SolarClock.Sun(U(2026, 11, 28, 0).AddMinutes(m), 40.7, -74);
            if (p.Elevation <= 0) continue; up++;
            if (Math.Abs(SolarClock.Wrap180(SolarClock.SceneYaw(p.Azimuth, 40.7) - head)) < 90) ahead++;
        }
        check(up > 0 && ahead == up, $"sky: in a northern winter the sun stays in the camera's half of the sky all day ({ahead}/{up} daylight samples)");
    }

    // ---------- where the player probably is ----------
    static void Guess(Action<bool, string> check)
    {
        var us = LocationGuess.Estimate(-5, "US", "America/New_York", false, true);
        check(us.lat == 39 && us.lon == -75, $"sky guess: a US phone on Eastern time: 39 N, 75 W from the zone ({us.lat}, {us.lon})");
        var de = LocationGuess.Estimate(1, "de", "Europe/Berlin", false, true);
        check(de.lat == 51 && de.lon == 10, $"sky guess: a single-zone country uses its own longitude ({de.lat}, {de.lon})");
        var cn = LocationGuess.Estimate(8, "CN", "Asia/Shanghai");
        check(cn.lon == 114, "sky guess: China's one zone is far east of its people: the country's longitude wins");
        var au = LocationGuess.Estimate(10, null, "Australia/Sydney", true, false);
        check(au.lat == -40 && au.lon == 150, $"sky guess: no region, a southern zone name: 40 S ({au.lat}, {au.lon})");
        var dst = LocationGuess.Estimate(-3, null, null, true, false);
        check(dst.lat == -40 && dst.lon == -45, "sky guess: daylight saving in January marks a southern zone");
        var none = LocationGuess.Estimate(5.5, null, null);
        check(none.lat == 40 && none.lon == 82.5, "sky guess: nothing known but the offset: 40 N, longitude = offset x 15");
        check(LocationGuess.Estimate(14, "", "").lon == 180 && LocationGuess.Estimate(-12, "ZZ", null).lon == -180, "sky guess: offsets past the date line clamp to +-180");
        check(LocationGuess.Round1(40.7128) == 40.7 && LocationGuess.Round1(-74.006) == -74.0 && LocationGuess.Round1(-33.86) == -33.9, "sky guess: cached places keep one decimal");
    }

    // ---------- the stage light under a real sky ----------
    static void Light(Action<bool, string> check)
    {
        var noon = SkyState.At(U(2026, 11, 28, 17), 40.7, -74);
        var dawn = SkyState.At(U(2026, 11, 28, 12, 20), 40.7, -74);
        var night = SkyState.At(U(2026, 11, 29, 3), 40.7, -74);
        // Chapter 1 stop 2 is authored "late"; the real sky decides.
        var a = SceneGen.LightOf(0, 1, false, false, null);
        check(!a.Real && a.Mood == Mood.Late && a.SunPitch == 44 && Math.Abs(SolarClock.Wrap180(a.DiscYaw - a.SunYaw - 180)) < 1e-3, "sky light: without a real sky every stage keeps its authored light (disc opposite the light)");
        var d = SceneGen.LightOf(0, 1, false, false, noon);
        check(d.Real && d.Mood == noon.Band && Math.Abs(d.DiscElevation - noon.Sun.Elevation) < 1e-3 && Math.Abs(d.SunPitch - Math.Max(12, noon.Sun.Elevation)) < 1e-3,
            $"sky light: the real sun picks the band and the light's pitch ({d.Mood}, pitch {d.SunPitch:0.0})");
        // The light travels away from the disc: horizontal directions opposite, so shadows point away from it.
        double Ly = d.SunYaw * Math.PI / 180, Dy = d.DiscYaw * Math.PI / 180;
        check(Math.Abs(Math.Sin(Ly) * Math.Sin(Dy) + Math.Cos(Ly) * Math.Cos(Dy) + 1) < 1e-4, "sky light: the light comes from exactly where the disc is");
        var e = SceneGen.LightOf(0, 1, false, false, dawn);
        check(e.SunPitch >= 12 && e.DiscElevation < 12 && e.DiscElevation == (float)dawn.Sun.Elevation, $"sky light: a low sun keeps the shadows at 12 degrees or more while the disc sits low ({e.DiscElevation:0.0})");
        var n = SceneGen.LightOf(0, 1, false, false, night);
        check(n.Night && n.DiscMoon && n.Sun < d.Sun && n.SunPitch >= 12, "sky light: at real night the moon lights the stage, dimmer");
        // A night-by-design lair (chapter 7's crown crag) at real noon stays night under a moon; so does Hard mode.
        var lair = SceneGen.LightOf(6, 5, false, false, noon);
        var hard = SceneGen.LightOf(0, 1, true, false, noon);
        check(StoryScenes.Of(6, 5).Mood == Mood.Night && lair.Night && lair.DiscMoon && lair.DesignNight && hard.Night && hard.DesignNight,
            "sky light: story night stops and Hard mode stay night at real noon (moon, lair light)");
        // The Titan keeps its fixed dramatic light.
        var t = SceneGen.LightOf(0, -1, false, true, noon);
        check(!t.Real && t.Mood == Mood.Day && t.SunPitch == 50, "sky light: the Titan's caldera ignores the real sky");
        // Storm dimming still sits on top.
        int storm = Enumerable.Range(0, GameData.Chapters.Length).First(c => Biomes.Of(c).Storm && StoryScenes.Of(c, 0)?.Mood != Mood.Night);
        int calm = Enumerable.Range(0, GameData.Chapters.Length).First(c => !Biomes.Of(c).Storm && StoryScenes.Of(c, 0)?.Mood != Mood.Night);
        check(SceneGen.LightOf(storm, 0, false, false, noon).Sun < SceneGen.LightOf(calm, 0, false, false, noon).Sun, "sky light: a storm stage is still dimmer under the same real sun");
        // The generator reads the same sky (the layout's light is the arena's).
        SkyClock.Current = noon;
        try
        {
            var L = SceneGen.Generate(0, 1);
            check(L.Light.Real && L.Light.Mood == noon.Band, "sky light: the scene generator lights the layout with SkyClock's sky");
        }
        finally { SkyClock.Current = null; }
        check(!SceneGen.Generate(0, 1).Light.Real, "sky light: with SkyClock cleared the layout is authored again");
    }

    // ---------- the band's light and the heroes' faces (L060) ----------
    // Unity's Euler(pitch, yaw) forward, negated: the direction toward the light.
    static V3 Toward(double pitch, double yaw) { double p = pitch * Math.PI / 180, y = yaw * Math.PI / 180; return new V3(-Math.Sin(y) * Math.Cos(p), Math.Sin(p), -Math.Cos(y) * Math.Cos(p)); }
    static double Wrap(double ndl) => Math.Max(0, Math.Min(1, (ndl + 0.3) / 1.3));   // the character shaders' wrap diffuse (_Wrap 0.3)
    // A face turned to the default battle camera, as the character shaders light it: main light (wrap), ambient (flat,
    // about 0.7 of RenderSettings' strength after the stage tint) and, under the real sky, the front fill from behind the camera.
    public static double Face(SceneLight li)
    {
        var v = BattleLayout.View(BattleLayout.DefaultCamera, 16.0 / 9, false); var n = (v.Eye - v.Target).Normalized;
        double f = Wrap(n.Dot(Toward(li.SunPitch, li.SunYaw))) * li.Sun + li.Ambient * 0.7;
        if (li.HasLook) f += Wrap(n.Dot(Toward(26, SolarClock.CameraHeading + 12))) * li.Look.Fill;
        return f;
    }
    // Light on level ground (SceneGen's lane check uses the same measure).
    public static double Ground(SceneLight li) => li.Sun * Math.Sin(li.SunPitch * Math.PI / 180) + li.Ambient * 0.55;

    static void Looks(Action<bool, string> check)
    {
        var day = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);
        SceneLight At(double h) => SceneGen.LightOf(0, 1, false, false, SkyState.At(day.AddHours(h), 40.7, -74));
        var authored = SceneGen.LightOf(0, 0, false, false, null);   // chapter 1 stop 1: authored Day (build 214's battle)
        var dawn = At(12); var noon = At(17); var dusk = At(22.5); var night = At(27);
        check(!authored.HasLook && authored.Mood == Mood.Day, "sky look: authored light has no band look and no hero fill (unchanged)");
        double gA = Ground(authored), gN = Ground(noon), gD = Ground(dawn), gNi = Ground(night);
        check(gN >= gA * 0.9, $"sky look: NY noon in November lights the field like the authored day ({gN:0.00} vs {gA:0.00}), though the sun is only {noon.SunPitch:0} degrees up");
        check(gD < gN * 0.6 && gNi < gN * 0.5 && gNi > gN * 0.25, $"sky look: dawn and night clearly darker than noon, night still readable (noon {gN:0.00}, dawn {gD:0.00}, night {gNi:0.00})");
        check(dawn.Look.SunR > dawn.Look.SunG && dawn.Look.SunG > dawn.Look.SunB && night.Look.SunB > night.Look.SunR && night.Look.AmbB > night.Look.AmbR,
            "sky look: dawn and dusk light is warm, moonlight and the night ambient cool");
        check(dusk.Night && dusk.HasLook, "sky look: 17:30 in late November is already night (sun 11 degrees down)");
        // The heroes' faces: build 1 lit them by ambient alone under a real sun ahead of the camera (26% of build 214's).
        double fA = Face(authored), fN = Face(noon), fNi = Face(night), fD = Face(dawn);
        var bare = SceneGen.LightOf(0, 1, false, false, SkyState.At(day.AddHours(17), 40.7, -74)); bare.HasLook = false; bare.Sun = 1.15f; bare.Ambient = 0.55f;
        check(Face(bare) < fA * 0.4, $"sky look: without the front fill a noon face gets {Face(bare) / fA:0%} of the authored light (build 1's dark heroes)");
        check(fN >= fA * 0.9 && fN <= fA * 1.2, $"sky look: a face at NY noon matches build 214's battle ({fN / fA:0%})");
        check(fNi >= fA * 0.55 && fNi < fN && fD >= fA * 0.55, $"sky look: faces stay readable at dawn ({fD / fA:0%}) and night ({fNi / fA:0%}), dimmer than noon");
        // Owner's phone, 2026-12-31 21:49: "Game might be to dark". Faces had 51% of the authored light and an ambient that was pure blue once decoded.
        double blue = Rgb.ToLinear(night.Look.AmbB * night.Ambient) / Rgb.ToLinear(night.Look.AmbR * night.Ambient);
        check(fNi >= fA * 0.7 && blue < 2.2 && night.WorldTint >= 0.85f, $"sky look: at night a face keeps {fNi / fA:0%} of the authored light, the ambient is {blue:0.0}x as blue as red (it was 4x: red cloth turned purple) and the ground keeps {night.WorldTint:0%} of its paint");
        var lair = SceneGen.LightOf(6, 5, false, false, SkyState.At(day.AddHours(17), 40.7, -74));
        check(lair.DesignNight && lair.HasLook && Math.Abs(lair.Sun - SceneGen.LightOf(6, 5, false, false, null).Sun * 0.9) < 1e-4, "sky look: a night-by-design lair keeps its authored strength and gains the front fill");
    }

    // ---------- the textures' alpha profiles (L059: build 1 drew the sun and moon as squares) ----------
    static void Profiles(Action<bool, string> check)
    {
        check(SkyProfile.Sun(0) == 1 && SkyProfile.Sun(0.5) < 0.01 && SkyProfile.Sun(1) == 0 && SkyProfile.Sun(Math.Sqrt(2)) == 0, $"sky disc: the sun is a round core that is gone well inside the quad (r 0.5: {SkyProfile.Sun(0.5):0.000})");
        check(SkyProfile.Halo(0) == 1 && SkyProfile.Halo(1) == 0 && SkyProfile.Halo(0.5) > 0.2, "sky disc: the halo is a soft tail that dies at the quad's edge");
        double edgeMid = SkyProfile.Moon(0.98, 0), corner = SkyProfile.Moon(0.98, 0.98), centre = SkyProfile.Moon(0, 0);
        check(centre > 0.7 && edgeMid < 0.01 && corner < 0.01 && Math.Abs(SkyProfile.Moon(0.6, 0) - SkyProfile.Moon(0, 0.6)) < 0.05, $"sky disc: the moon is round (centre {centre:0.00}, edge {edgeMid:0.000}, corner {corner:0.000})");
        // Round: the same alpha at the same radius in any direction (the build-1 bug kept ~0.6 out to the corners).
        double r = 0.36, a1 = SkyProfile.Sun(r), a2 = SkyProfile.Sun(Math.Sqrt(r * r / 2) * Math.Sqrt(2));
        check(Math.Abs(a1 - a2) < 1e-9 && SkyProfile.Sun(0.7) < 0.001, "sky disc: the sun's quad corners are fully transparent");
        check(SkyProfile.Beam(0, 0.9) > 0.6 && SkyProfile.Beam(1, 0.9) == 0 && SkyProfile.Beam(0, 0) == 0, "sky disc: beams are soft across and fade out down their length");
        // The edge glow as the player sees it: below the HUD's top band (y 0.86) at NY noon's strength, and gone by mid-frame.
        double g = SkyEdge.GlowAt(SkyEdge.HudBottom, 0.84, false), mid = SkyEdge.GlowAt(0.5, 0.84, false);
        check(g >= 0.18 && g <= 0.35 && mid < 0.03, $"edge glow: adds {g:0.00} (linear) just below the HUD at NY noon and fades out by mid-frame ({mid:0.000})");
        check(SkyEdge.GlowAt(SkyEdge.HudBottom, 0.2, true) < g * 0.3, "edge glow: the moon's is faint");
    }

    // ---------- the edge glow (owner decision: the disc stays true; a glow and beams from the top edge) ----------
    static V3 Dir(double yawDeg, double elDeg)
    {
        double y = yawDeg * Math.PI / 180, e = elDeg * Math.PI / 180;
        return new V3(Math.Sin(y) * Math.Cos(e), Math.Sin(e), Math.Cos(y) * Math.Cos(e));
    }
    static (double outDeg, double x, bool behind) InView(CamView v, double aspect, V3 dir)
    {
        var f = (v.Target - v.Eye).Normalized; var r = new V3(0, 1, 0).Cross(f).Normalized; var u = f.Cross(r);
        return SkyEdge.Frame(dir, r, u, f, v.Fov, aspect);
    }

    static void Edge(Action<bool, string> check)
    {
        check(SkyEdge.Strength(0, 30, false, false).glow == 0 && SkyEdge.Strength(20, -3, false, false).glow == 0, "edge glow: none while the disc is in frame or below the horizon");
        var near = SkyEdge.Strength(10, 25, false, false); var far = SkyEdge.Strength(80, 25, false, false);
        check(near.glow > far.glow && far.glow > 0.2 && near.beams == near.glow, $"edge glow: weaker the farther the sun is outside the frame, never gone while it is up ({near.glow:0.00} vs {far.glow:0.00})");
        check(SkyEdge.Strength(30, 70, false, false).glow < SkyEdge.Strength(30, 25, false, false).glow * 0.7, "edge glow: weaker for a high noon sun");
        var moon = SkyEdge.Strength(30, 25, true, false);
        check(moon.beams == 0 && moon.glow > 0 && moon.glow < SkyEdge.Strength(30, 25, false, false).glow * 0.5, "edge glow: a faint moon glow with no beams");
        check(SkyEdge.Strength(30, 25, false, true).glow < SkyEdge.Strength(30, 25, false, false).glow * 0.5, "edge glow: storms dim it");
        // The default battle view (16:9) at the owner's cases: NY 12:00 (sun ahead, above the frame) and 17:30 (moon).
        var view = BattleLayout.View(BattleLayout.DefaultCamera, 16.0 / 9, false);
        foreach (var (name, utc, minGlow) in new[] { ("NY 12:00", U(2026, 11, 28, 17), 0.5), ("NY 17:30", U(2026, 11, 28, 22, 30), 0.08) })
        {
            var li = SceneGen.LightOf(0, 1, false, false, SkyState.At(utc, 40.7, -74));
            var (o, x, _) = InView(view, 16.0 / 9, Dir(li.DiscYaw, li.DiscElevation));
            var g = SkyEdge.Strength(o, li.DiscElevation, li.DiscMoon, false);
            check(o > 0 && g.glow >= minGlow, $"edge glow: the default battle view shows it at {name} ({(li.DiscMoon ? "moon" : "sun")} {o:0}° outside, glow {g.glow:0.00}, from x {x:0.00})");
        }
        // The glow comes from the sun's side; in a low view (Cinematic) a low sun inside the frame is the disc, not a glow.
        var left = InView(view, 16.0 / 9, Dir(SolarClock.CameraHeading - 30, 20));
        check(left.x < 0.5 && InView(view, 16.0 / 9, Dir(SolarClock.CameraHeading + 30, 20)).x > 0.5, "edge glow: enters on the sun's side of the top edge");
        var low = BattleLayout.View("low", 16.0 / 9, false);
        var lf = (low.Target - low.Eye).Normalized; double lowYaw = Math.Atan2(lf.X, lf.Z) * 180 / Math.PI;
        var inLow = InView(low, 16.0 / 9, Dir(lowYaw, 3));
        check(inLow.outDeg == 0 && SkyEdge.Strength(inLow.outDeg, 3, false, false).glow == 0, "edge glow: none when the disc is truly in frame (Cinematic, low sun ahead)");
    }

    // ---------- the sky's colours per time of day (owner feedback, run 46300118533: flat grey nights, a band at the dome) ----------
    static (Rgb h, Rgb z) SkyOf(int chapter, double sunEl, bool storm = false)
    {
        var b = Biomes.Of(chapter);
        return SkyColors.Of(sunEl, Rgb.Hex(b.SkyBottom), Rgb.Hex(b.SkyTop), storm);
    }

    static void Colors(Action<bool, string> check)
    {
        var day = new DateTime(2026, 11, 28, 0, 0, 0, DateTimeKind.Utc);
        SceneLight At(double h, int ch = 0, int st = 1) => SceneGen.LightOf(ch, st, false, false, SkyState.At(day.AddHours(h), 40.7, -74));
        var night = At(27); var noon = At(17); var lair = At(17, 6, 5); var dawn = At(12);
        check(night.SkyElevation < -20 && Math.Abs(noon.SkyElevation - noon.DiscElevation) < 1e-3 && lair.SkyElevation == -20 && SceneGen.LightOf(0, 0, false, false, null).SkyElevation == 50,
            $"sky colours: the sky follows the real sun (NY 22:00 {night.SkyElevation:0}, noon {noon.SkyElevation:0}); a night-by-design lair at noon keeps a night sky");
        int chapters = 0; bool allBlue = true; string worst = "";
        for (int i = 0; i < Biomes.Count; i++)
        {
            var b = Biomes.ByIndex(i);
            chapters++;
            var (h, z) = SkyColors.Of(-20, Rgb.Hex(b.SkyBottom), Rgb.Hex(b.SkyTop), b.Storm);
            bool ok = z.Luma < h.Luma * 0.6 && z.B > z.R * 1.8 && z.B > z.G * 1.6 && h.B > h.R * 1.5 && h.B > h.G && h.Luma < 0.2;
            if (!ok) { allBlue = false; worst += $" {b.Name}: h {h} z {z}"; }
        }
        var (nh, nz) = SkyOf(0, night.SkyElevation);
        check(allBlue && chapters >= 10, $"sky colours: every stage's night is a deep blue horizon under a darker, bluer indigo zenith (chapter 1: horizon {nh}, zenith {nz}; {chapters} stages){worst}");
        var (dh, dz) = SkyOf(0, noon.SkyElevation); var b0 = Biomes.Of(0);
        check(dh.MaxDiff(Rgb.Hex(b0.SkyBottom)) < 1e-9 && dz.MaxDiff(Rgb.Hex(b0.SkyTop)) < 1e-9, "sky colours: day (sun above 25 degrees) keeps the stage's own painted palette exactly");
        check(nz.Luma < dz.Luma && nh.Luma < dh.Luma * 0.5, "sky colours: night is darker than day at both ends");
        foreach (var el in new[] { -2.0, 0.5, 3.0 })
        {
            var (wh, wz) = SkyOf(1, el);
            check(wh.R > wh.B * 1.4 && wh.R > wh.G && wz.B > wz.R && wh.Luma > wz.Luma, $"sky colours: around sunrise and sunset (sun {el:0.0}) the horizon is warm under a cooler zenith ({wh} / {wz})");
        }
        // No jumps: a minute of sun (a quarter degree) never changes the sky by more than a hair, across every band edge.
        double jump = 0;
        for (double el = -20; el < 40; el += 0.25) { var a = SkyOf(0, el); var c = SkyOf(0, el + 0.25); jump = Math.Max(jump, Math.Max(a.h.MaxDiff(c.h), a.z.MaxDiff(c.z))); }
        check(jump < 0.05, $"sky colours: dawn and dusk blend smoothly through the bands (largest step per quarter degree, about a minute of sun: {jump:0.000})");
        var (sh, _) = SkyOf(0, 50, true);
        check(Math.Abs(sh.R - sh.B) < Math.Abs(dh.R - dh.B), "sky colours: storms grey the sky");

        // Stars: present at night, absent by day and on Low (tier 0); a few hundred, all in the upper sky.
        check(SkyColors.Stars(night.SkyElevation, 2, false) > 0.9 && SkyColors.Stars(lair.SkyElevation, 1, false) > 0.9, "stars: shown at real night and on a night-by-design stop");
        check(SkyColors.Stars(noon.SkyElevation, 3, false) == 0 && SkyColors.Stars(dawn.SkyElevation, 3, false) == 0 && SkyColors.Stars(-3, 2, false) == 0, "stars: none by day, at dawn or in civil twilight");
        check(SkyColors.Stars(night.SkyElevation, 0, false) == 0 && SkyColors.StarCount(0) == 0, "stars: none on Low");
        check(SkyColors.Stars(-20, 2, true) < 0.5, "stars: storms hide most of them");
        var field = SkyColors.StarField(SkyColors.StarCount(2));
        double minEl = field.Min(f => Math.Asin(f.dir.Y) * 180 / Math.PI);
        check(field.Count >= 200 && field.Count <= 600 && minEl > 11 && field.All(f => Math.Abs(f.dir.Length - 1) < 1e-9 && f.bright >= 0 && f.bright <= 1)
              && SkyColors.StarField(50)[7].dir.X == SkyColors.StarField(50)[7].dir.X,
            $"stars: {field.Count} points above {minEl:0} degrees, the same every run");
        // A Linear project does not decode vertex colours (L062): the dome's colour handed to the GPU undone, the round trip exact.
        var c0 = Rgb.Hex(b0.SkyTop); var lin = c0.Linear;
        check(lin.R < c0.R * 0.3 && Math.Abs(Rgb.ToSrgb(lin.R) - c0.R) < 1e-9 && Math.Abs(Rgb.ToSrgb(Rgb.ToLinear(0.5)) - 0.5) < 1e-9,
            $"sky dome: vertex colours are converted to linear (stage zenith {c0} -> {lin}); undecoded it showed as {new Rgb(Rgb.ToSrgb(c0.R), Rgb.ToSrgb(c0.G), Rgb.ToSrgb(c0.B))} (build 2's grey band)");
    }

    // A point on the painted sky arc (SceneryPaint.Backdrop's path, SkyColors' arc constants): u along it, h up its height.
    static V3 ArcPoint(double u, double h)
    {
        double W = SkyColors.ArcHalfW, Z = SkyColors.ArcZ, B = SkyColors.ArcBackZ, c = 8;
        var path = new[] { (-W, B), (-W, Z - c), (-W + c, Z), (W - c, Z), (W, Z - c), (W, B) };
        var len = new double[path.Length];
        for (int i = 1; i < path.Length; i++) len[i] = len[i - 1] + Math.Sqrt(Math.Pow(path[i].Item1 - path[i - 1].Item1, 2) + Math.Pow(path[i].Item2 - path[i - 1].Item2, 2));
        double d = u * len[path.Length - 1];
        int k = 1; while (k < path.Length - 1 && len[k] < d) k++;
        double t = (d - len[k - 1]) / Math.Max(1e-9, len[k] - len[k - 1]);
        return new V3(path[k - 1].Item1 + (path[k].Item1 - path[k - 1].Item1) * t, SkyColors.ArcY0 + SkyColors.ArcHeight * h, path[k - 1].Item2 + (path[k].Item2 - path[k - 1].Item2) * t);
    }
    // The dome's elevation (from its centre) where the ray from the eye through p meets it.
    static double DomeElevationBehind(V3 eye, V3 p)
    {
        var c = new V3(0, SkyColors.DomeY, 0); var d = (p - eye).Normalized; var o = eye - c;
        double bq = o.Dot(d), cq = o.Dot(o) - SkyColors.DomeRadius * SkyColors.DomeRadius;
        double t = -bq + Math.Sqrt(Math.Max(0, bq * bq - cq));
        var hit = o + d * t;
        return Math.Asin(Math.Max(-1, Math.Min(1, hit.Y / SkyColors.DomeRadius))) * 180 / Math.PI;
    }
    // The cameras that can see the painted sky's join: every battle view (16:9 and portrait, boss tilt) through its own
    // frame, the default view's eye turned anywhere up to 40 degrees with a 62 degree lens (ShotsMode's "-up" frames,
    // which stand for any look toward the sky), and the lair reveal's shots.
    public static IEnumerable<(string name, CamView view, double aspect, bool turned)> SkyEyes()
    {
        foreach (var key in new[] { "classic", "high", "low", "angle", "front" })
            foreach (var aspect in new[] { 16.0 / 9, 9.0 / 19.5 })
                foreach (var boss in new[] { false, true })
                {
                    var v = BattleLayout.View(key, aspect, boss);
                    string name = $"{key}{(aspect < 1 ? " portrait" : "")}{(boss ? " boss" : "")}";
                    yield return (name, v, aspect, false);
                    if (key == BattleLayout.DefaultCamera) yield return (name + " turned up", v, 16.0 / 9, true);
                }
        foreach (var ch in new[] { 0, 6 })
            foreach (var cam in SceneGen.Generate(ch, GameData.StagesPerChapter - 1).Cams)
                if (cam.Name.StartsWith("reveal")) yield return ($"lair {ch} {cam.Name}", cam.View, cam.Aspect > 0 ? cam.Aspect : 16.0 / 9, false);
    }
    static bool Sees((string name, CamView view, double aspect, bool turned) c, V3 p)
    {
        if (c.turned)
        {
            var d = (p - c.view.Eye).Normalized; double el = Math.Asin(d.Y) * 180 / Math.PI;
            return el >= -8 - 31 && el <= 40 + 31;
        }
        var q = BattleLayout.ProjectTo(c.view.Eye, c.view.Target, c.view.Fov, c.aspect, p);
        return q != null && Math.Abs(q.Value.x) <= 1 && Math.Abs(q.Value.y) <= 1;
    }
    // Where the dome shows through the painted sky (its feathered top, and its ends fading over the last 10% of its length):
    // the largest colour difference between the two that any of those cameras can see.
    // ends: the battle views, Cinematic and the lair reveal; turned: the default eye turned toward the sky (the ends sit
    // beside and behind it, where one fixed dome cannot match a strip seen from every eye; a soft 24 m fade there).
    public static (double top, double ends, double turned, string where) JoinDelta(Rgb horizon, Rgb zenith)
    {
        double top = 0, ends = 0, turned = 0; string where = "";
        foreach (var cam in SkyEyes())
        {
            for (double u = 0; u <= 1.0001; u += 0.01)
                for (double h = 0; h <= 1.0001; h += 0.01)
                {
                    bool fadeTop = h >= 1 - SkyColors.ArcFadeTop, fadeEnd = u < SceneryEndLength || u > 1 - SceneryEndLength;
                    if (!fadeTop && !fadeEnd) continue;
                    var p = ArcPoint(u, h);
                    if (p.Y < 4 || !Sees(cam, p)) continue;   // under the ground and the ridges, or out of that camera's frame
                    var arc = SkyColors.At(horizon, zenith, SkyColors.ArcT(SkyColors.ArcVTop * h));
                    var dome = SkyColors.At(horizon, zenith, SkyColors.DomeT(DomeElevationBehind(cam.view.Eye, p)));
                    double dd = arc.MaxDiff(dome);
                    if (fadeTop && dd > top) top = dd;
                    if (fadeEnd && !fadeTop && cam.turned && dd > turned) { turned = dd; where = $"{cam.name} u {u:0.00} h {h:0.00}"; }
                    if (fadeEnd && !fadeTop && !cam.turned && dd > ends) ends = dd;
                }
        }
        return (top, ends, turned, where);
    }
    const double SceneryEndLength = 0.1;   // SceneryPaint.EndLength

    static void Join(Action<bool, string> check)
    {
        foreach (var (band, el) in new[] { ("night", -20.0), ("blue hour", -6.0), ("dusk", -1.0), ("dawn", 2.0), ("golden", 8.0), ("late", 18.0), ("day", 50.0) })
            foreach (var ch in new[] { 0, 6 })
            {
                var (h, z) = SkyOf(ch, el);
                var (top, ends, turned, where) = JoinDelta(h, z);
                check(top < 0.01 && ends < 0.03 && turned < 0.1, $"sky join: dome and painted sky agree where they meet at {band}, chapter {ch + 1} (feathered top {top:0.000}; faded ends {ends:0.000} from the battle, Cinematic and reveal views, {turned:0.000} looking up from the default eye at {where})");
            }
        check(SkyColors.ArcAlphaAt(0) == 1 && SkyColors.ArcAlphaAt(1 - SkyColors.ArcFadeTop) == 1 && SkyColors.ArcAlphaAt(1) == 0 && SkyColors.ArcFadeTop >= 0.15 && SkyColors.ArcFadeTop <= 0.2,
            "sky join: the painted sky's top edge feathers out over its last 15-20%");
        check(SkyColors.ArcT(SkyColors.ArcVTop * (1 - SkyColors.ArcFadeTop)) == 1, "sky join: the feathered band is all zenith colour on the arc, the same colour the dome has there");
    }

    // The dome (radius 80 around (0, 8, 0)) stays inside the camera's far plane (120 m) from every battle view, portrait
    // and boss tilt included.
    static bool SceneryDomeFar()
    {
        foreach (var key in new[] { "classic", "high", "low", "angle", "front" })
            foreach (var aspect in new[] { 16.0 / 9, 9.0 / 19.5 })
                foreach (var boss in new[] { false, true })
                {
                    var e = BattleLayout.View(key, aspect, boss).Eye - new V3(0, 8, 0);
                    if (e.Length + 80 > 118) return false;
                }
        return true;
    }

    // ---------- the screenshot tour and the tests never depend on the hour ----------
    static void Tour(Action<bool, string> check)
    {
        var f1 = SkyClock.Fixed(); var f2 = SkyClock.Fixed();
        check(f1.Utc == U(2026, 6, 21, 16) && f1.Lat == 40.7 && f1.Lon == -74.0 && f1.Sun.Elevation == f2.Sun.Elevation && f1.Moon.Azimuth == f2.Moon.Azimuth && f1.Band == Mood.Day,
            $"sky tour: the fixed moment is midsummer noon in New York, the same every run ({f1})");
        var l1 = SceneGen.LightOf(0, 1, false, false, f1); var l2 = SceneGen.LightOf(0, 1, false, false, f2);
        check(l1.SunPitch == l2.SunPitch && l1.SunYaw == l2.SunYaw && l1.DiscYaw == l2.DiscYaw && l1.Sun == l2.Sun, "sky tour: the same sky gives the same light");
        check(SkyClock.Current == null, "sky tour: tests leave SkyClock empty (authored light) unless they set it");
    }

    // ---------- the one-time location question ----------
    static void Popups(Action<bool, string> check)
    {
        var c = new PopupContext { OnHome = true, SkyAskPending = true, UpdateAvailable = true, SinceClose = 10 };
        check(PopupQueue.Next(c) == Popup.SkyAsk, "sky popup: the location question comes before the update banner");
        c.TipPending = true;
        check(PopupQueue.Next(c) == Popup.Tip, "sky popup: tips go first");
        c = new PopupContext { OnHome = true, SkyAskPending = true, FirstLaunch = true, SinceClose = 10 };
        check(PopupQueue.Next(c) == Popup.None, "sky popup: never on the very first launch");
        c = new PopupContext { InBattle = true, SkyAskPending = true, SinceClose = 10 };
        check(PopupQueue.Next(c) == Popup.None, "sky popup: never in battle or away from Home");
        check(Array.IndexOf(PopupQueue.Order, Popup.SkyAsk) == Array.IndexOf(PopupQueue.Order, Popup.UpdateBanner) - 1, "sky popup: listed just before the update banner");
    }

    // ---------- the client side ----------
    static void Sources(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "sky: sources not found here (skipped client checks)"); return; }
        string Src(string rel) { var p = Path.Combine(root, "Assets", "Sigilbound", rel); return File.Exists(p) ? File.ReadAllText(p) : ""; }
        var sun = Src("Client/SkySun.cs"); var core = Src("Core/SolarClock.cs"); var disc = Src("Client/SkyDisc.cs");
        var arena = Src("Client/Arena.cs"); var shots = Src("Client/ShotsMode.cs"); var set = Src("Client/SettingsScreen.cs"); var app = Src("Client/App.cs");
        var perm = Src("Editor/AndroidLocationPermission.cs"); var urp = Src("Editor/UrpSetup.cs"); var scen = Src("Client/Scenery.cs");
        string[] net = { "UnityWebRequest", "HttpClient", "WebRequest", "WWW(", "Online.", "Socket" };
        check(sun.Length > 0 && core.Length > 0 && !net.Any(w => sun.Contains(w) || core.Contains(w) || disc.Contains(w)), "sky: the location never leaves the device (no network code in SkySun, SolarClock or SkyDisc)");
        check(sun.Contains("ACCESS_COARSE_LOCATION") && sun.Contains("Permission.RequestUserPermission") && sun.Contains("Input.location.Start(5000f") && sun.Contains("Input.location.Stop()")
              && sun.Contains("LocationGuess.Round1(lat)") && !sun.Contains("ACCESS_FINE_LOCATION"),
            "sky: one coarse, low-accuracy fix, the service stopped after it, cached rounded to 0.1 degree");
        check(perm.Contains("Coarse = \"android.permission.ACCESS_COARSE_LOCATION\"") && perm.Contains("root.RemoveChild(n)") && !perm.Contains("IsStoreBuild") && perm.Contains("IPostGenerateGradleAndroidProject"),
            "sky: the manifest gets approximate location (and loses Unity's automatic fine location) in both the tester and the store build");
        check(app.Contains("SkyAskPending = SkySun.AskPending(G.S.cleared)") && app.Contains("SkySun.Why") && sun.Contains("cleared >= 3") && sun.Contains("Application.platform == RuntimePlatform.Android"),
            "sky: Android asks once, after a few cleared stages, with an in-game reason first");
        check(sun.Contains("Lets the sky show the real sun where you are"), "sky: the reason line says what the location is for");
        check(set.Contains("\"Real sun at my location\"") && set.Contains("\"Use my location\"") && sun.Contains("GetInt(KOn, 1) == 1"), "sky: Settings has Real sun at my location (on by default) and Use my location");
        check(sun.Contains("if (App.NoSave || App.InShots) { SkyClock.Current = SkyClock.Fixed(); return; }") && shots.Contains("IEnumerator SkyTour()") && shots.Contains("SkySun.FixedUtc = null"),
            "sky: the screenshot tour runs on a fixed clock and place; its sky step sets and clears its own moments");
        foreach (var name in new[] { "ny-0700", "ny-1200", "ny-1730", "ny-2200", "sydney-1200", "lair-ny-1200" })
            check(shots.Contains($"(\"{name}\""), $"sky: the tour photographs {name}");
        check(arena.Contains("SkySun.Refresh();") && arena.IndexOf("SkySun.Refresh();") < arena.IndexOf("SceneGen.Generate(") && arena.Contains("SkyDisc.Build(") && arena.Contains("Sky.Follow(Cam)"),
            "sky: the arena reads the sky before generating the stage and keeps the disc on the light's line every frame");
        check(disc.Contains("Shader.Find(\"Sigilbound/SkyGlow\")") && urp.Contains("\"Sigilbound/SkyGlow\"") && File.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client", "Shaders", "SigilSkyGlow.shader")),
            "sky: the disc's additive shader ships (always-included list)");
        var sh = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "Shaders", "SigilSkyGlow.shader"));
        check(sh.Contains("Blend One One") && sh.Contains("ZWrite Off") && !sh.Contains("multi_compile_fog"), "sky: the disc is unlit additive light with no fog and no depth write");
        check(disc.Contains("EdgeQueue = 3100") && disc.Contains("tier >= 2 ? 5 : tier == 1 ? 3 : 0") && disc.Contains("int beams = Moon ? 0") && shots.Contains("edge glow"),
            "edge glow: drawn over the 3D scene and under the HUD, 5 beams (3 on Medium, none on Low or by moonlight), logged by the tour");
        check(scen.Contains("i == 0 ? SkyDisc.Queue - 2") && scen.Contains("_starMat.renderQueue = SkyDisc.Queue - 1") && disc.Contains("Queue = 2996") && scen.Contains("2996 + i"),
            "sky: the stars and then the disc draw after the painted sky and before the backdrop ridges");
        // L059: Unity's Mathf.SmoothStep(from, to, t) eases between from and to; only (0, 1) bounds behave like smoothstep.
        var client = Directory.GetFiles(Path.Combine(root, "Assets", "Sigilbound"), "*.cs", SearchOption.AllDirectories)
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), @"Mathf\.SmoothStep\(\s*(?!0f?\s*,\s*1f?\s*,)(?!1f?\s*,\s*0f?\s*,)-?[\d.]")).Select(Path.GetFileName).ToArray();
        check(client.Length == 0, "sky disc: no Mathf.SmoothStep used as GLSL smoothstep (bounds other than 0 and 1)" + (client.Length > 0 ? ": " + string.Join(", ", client) : ""));
        check(disc.Contains("SkyProfile.Sun(r)") && disc.Contains("SkyProfile.Moon(") && disc.Contains("SkyProfile.Halo(r)") && disc.Contains("ShaderStatus") && shots.Contains("SkyDisc.ShaderStatus"),
            "sky disc: the textures come from Core/SkyProfile and the tour logs whether the SkyGlow shader was found");
        var ch = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "Shaders", "SigilCharacter.shader"));
        var cp = File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", "Shaders", "SigilCharacterPainted.shader"));
        check(ch.Contains("_SigilFillColor.rgb * saturate((dot(n, _SigilFillDir.xyz)") && cp.Contains("_SigilFillColor.rgb * saturate((dot(n, _SigilFillDir.xyz)")
              && arena.Contains("Shader.SetGlobalColor(FillColorId, heroFill ?") && arena.Contains(": Color.black)"),
            "sky look: both character shaders add the front fill, and the arena sets it black under authored light");
        var paint = Src("Client/SceneryPaint.cs");
        check(scen.Contains("Backdrop(root, \"SkyDome\"") && scen.Contains("_domeMat.renderQueue = SkyDisc.Queue - 3") && paint.Contains("C32(o, EndFade(u))") && paint.Contains("* EndFade((x + 0.5f) / w)")
              && SceneryDomeFar(),
            "sky dome: a gradient dome behind the painted arcs, whose ends fade (sky) and sink (ridges) instead of stopping in a wall");
        check(paint.Contains("var c = VertexColor(L(horizon, top, t));") && paint.Contains("c.linear") && paint.Contains("SkyColors.DomeT(") && paint.Contains("SkyColors.ArcAlphaAt(rows[j])")
              && scen.Contains("(float)SkyColors.ArcFadeTop)") && scen.Contains("SceneryPaint.Dome(skyHorizon, skyTop)") && scen.Contains("SceneryPaint.Sky(skyTop, skyHorizon"),
            "sky dome: its vertex colours are converted for the Linear project (L062), the painted sky feathers its top into it, and both use the same colours");
        check(arena.Contains("SkyColors.Of(li.SkyElevation") && arena.Contains("SkyColors.Stars(li.SkyElevation, tier, storm)") && scen.Contains("SkyColors.StarCount(tier) > 0")
              && arena.Contains("Cam.backgroundColor = skyT != default ? skyT : top;"),
            "sky colours: the arena colours the sky by the hour and builds stars only at night and above Low");
    }
}
