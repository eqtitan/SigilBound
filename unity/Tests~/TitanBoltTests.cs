using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

// titan-bolt-read (2026-12-19): a real-build capture of the Titan fight's storm bolt found three faults. 1. the line drew
// for 0.22 s (about 4 frames at 30 fps); 2. it had no sound of its own (the clip borrowed the storm lair's thunder); 3. the
// worm's-eye Titan camera showed no floor, so the bolt landed on the bottom edge. Round 2: widening that camera to show the
// floor shrank the Titan and broke the smallest-hero rule, so a bolt answering the fight now strikes the Titan's shoulder,
// where the camera already looks. Checks: the bolt's timing curve (BattleFx.BoltLevel), its own cue, and where it lands in
// the shipped worm's-eye view (BattleFx.TitanBoltSpot) at every screen shape.
static class TitanBoltTests
{
    const double Fps = 30;

    public static void Run(Action<bool, string> check)
    {
        Timing(check);
        Framing(check);
        Sources(check);
    }

    static void Timing(Action<bool, string> check)
    {
        // Bright hold: level 1 from the strike's first frame (the hit timing is unchanged: age 0 is the strike) to BoltSteady,
        // then a short flicker that ends bright at BoltHold, then the afterglow to BoltLife, then nothing.
        int drawn = 0, bright = 0, dips = 0;
        for (int f = 0; f < 60; f++)
        {
            double lv = BattleFx.BoltLevel(f / Fps, 0);
            if (lv > 0.01) drawn++;
            if (lv >= 0.99) bright++;
            if (f / Fps >= BattleFx.BoltSteady && f / Fps < BattleFx.BoltHold && lv < 0.5) dips++;
        }
        bool hold = BattleFx.BoltHold >= 0.55 && BattleFx.BoltHold <= 0.65 && BattleFx.BoltAfterglow >= 0.35 && BattleFx.BoltAfterglow <= 0.45;
        // round 5: one restrike, not a strobe: the dimmed frames inside the hold form a single run
        int runs = 0; bool prevDim = false;
        for (int f = 0; f < 60 && f / Fps < BattleFx.BoltHold; f++) { bool dim = BattleFx.BoltLevel(f / Fps, 0) < 0.5; if (dim && !prevDim) runs++; prevDim = dim; }
        bool startsNow = BattleFx.BoltLevel(0, 0) == 1 && BattleFx.BoltLevel(0, 1) == 1 && BattleFx.BoltLevel(-0.01, 0) == 0;
        bool ends = BattleFx.BoltLevel(BattleFx.BoltLife, 0) == 0 && BattleFx.BoltLevel(BattleFx.BoltHold - 0.005, 0) == 1;
        bool glow = BattleFx.BoltLevel(BattleFx.BoltHold + 0.01, 0) is var g0 && g0 > 0.3 && g0 <= BattleFx.BoltGlow
                    && BattleFx.BoltLevel(BattleFx.BoltHold + BattleFx.BoltAfterglow * 0.5, 0) < g0 && BattleFx.BoltLevel(BattleFx.BoltLife - 0.01, 0) < 0.02;
        check(hold && startsNow && ends && glow && dips >= 1 && runs == 1 && bright >= 15 && drawn >= 27,
            $"titan bolt: the line holds bright {BattleFx.BoltHold:0.00} s with one restrike ({dips} dimmed frames in {runs} run), then {BattleFx.BoltAfterglow:0.00} s of afterglow: drawn {drawn} frames at 30 fps, {bright} at full (was 0.22 s, about 4-7 frames); it starts on the strike's frame as before");
        // Settings > Flash effects: Reduced shows the same hold without the flicker dips, Off never draws it.
        bool reduced = Enumerable.Range(0, 60).Select(f => BattleFx.BoltLevel(f / Fps, 1)).Where((lv, f) => f / Fps < BattleFx.BoltHold).All(lv => lv == 1);
        bool off = Enumerable.Range(0, 60).All(f => BattleFx.BoltLevel(f / Fps, 2) == 0);
        check(reduced && off && Accessibility.BoltFlicks(1) == 1, "titan bolt: flash effects Reduced holds it steady (no flicker), Off hides it");
    }

    static void Framing(Action<bool, string> check)
    {
        string dir = AppContext.BaseDirectory, hd = null;
        for (int i = 0; i < 8 && dir != null && hd == null; i++, dir = Path.GetDirectoryName(dir))
        { var p = Path.Combine(dir, "Tools~", "models", "heroes_hd", "titan.json"); if (File.Exists(p)) hd = p; }
        var keep = TitanSpec.Current;
        try
        {
            if (hd != null) TitanSpec.Current = TitanSpec.Parse(File.ReadAllText(hd));
            var bad = new List<string>(); var notes = new List<string>();
            foreach (var s in DisplayShapes.Matrix)
            {
                double aspect = s.PxW / (double)s.PxH;
                for (int n = 1; n <= 4; n++)
                {
                    var widths = Enumerable.Repeat(1.0, n).ToList(); if (n >= 2) widths[1] = 1.3;
                    var (v, _) = BattleLine.TitanView(BattleLayout.DefaultTitanCamera, aspect, widths, 1.3);
                    var allies = Enumerable.Range(0, n).Select(i => BattleLine.TitanAlly(i, widths, 1.3)).ToList();
                    var spot = BattleFx.TitanBoltSpot(BattleLayout.TitanSlot(), allies.Select(a => a.X).ToList());
                    var q = BattleLine.Ndc(v, aspect, spot);
                    // inside the frame, over the heroes' lower half and under the Titan's tag (its bar and plate sit above)
                    if (q == null || Math.Abs(q.Value.x) > 0.8 || q.Value.y < -0.5 || q.Value.y > BattleLayout.WormTagTop)
                        bad.Add($"{s.Name} {n} heroes: impact at {(q == null ? "behind" : $"({q.Value.x:0.00},{q.Value.y:0.00})")}");
                    // clear of the Titan's bar (about +-0.16 NDC wide, its bottom near 0.12 NDC): on its narrowest slant (ArenaReact:
                    // 13 m out per 36 m up, round 4) the bolt's line is outside the bar's width where it reaches the bar's height
                    else
                    {
                        var up = new V3((spot.X < 0 ? -1 : 1) * 13.0, 36, 2);
                        for (double t = 0; t <= 1; t += 0.005)
                        {
                            var b = BattleLine.Ndc(v, aspect, spot + up * t);
                            if (b == null || b.Value.y < 0.12) continue;
                            if (Math.Abs(b.Value.x) < 0.18) bad.Add($"{s.Name} {n} heroes: the bolt reaches the bar's height at x {b.Value.x:0.00}, through the Titan's bar");
                            break;
                        }
                    }
                    // no hero in front of it: the camera's line to the impact passes each hero 0.55 m to the side or 0.4 m over its head
                    foreach (var a in allies)
                    {
                        double t = (a.Z - v.Eye.Z) / (spot.Z - v.Eye.Z);
                        if (t <= 0 || t >= 1) continue;
                        double x = v.Eye.X + (spot.X - v.Eye.X) * t, y = v.Eye.Y + (spot.Y - v.Eye.Y) * t;
                        if (Math.Abs(x - a.X) < 0.55 && y < 1.85 + 0.4) bad.Add($"{s.Name} {n} heroes: a hero in front of the impact (line {y:0.00} m up, {Math.Abs(x - a.X):0.00} m to the side)");
                    }
                    // the lens is the shipped worm's-eye one (round 1 widened it to ~73 degrees and broke the smallest-hero rule)
                    if (v.Fov > 60) bad.Add($"{s.Name}: worm's-eye lens {v.Fov:0} deg (main ~54)");
                    if (n == 4 && s.Name == "phone-s26-land") notes.Add($"S26 impact ({q?.x:0.00},{q?.y:0.00}), lens {v.Fov:0} deg");
                }
            }
            check(bad.Count == 0, $"titan bolt framing: on all {DisplayShapes.Matrix.Length} shapes with 1-4 heroes the bolt strikes the Titan's shoulder inside the frame (was under -0.93, off the bottom edge), under its tag ({BattleLayout.WormTagTop}), no hero in front of it, the worm's-eye lens unchanged ({string.Join("; ", notes)})"
                + (bad.Count > 0 ? " — " + string.Join("; ", bad.Take(5)) : ""));
        }
        finally { TitanSpec.Current = keep; }
    }

    static void Sources(Action<bool, string> check)
    {
        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(true, "titan bolt: client sources not found here (skipped)"); return; }
        string C(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        var arena = C("ArenaReact.cs"); var sound = C("Sound.cs"); var fx = C("SkillFx.cs"); var bars = C("BattleController.Bars.cs"); var bc = C("BattleController.cs");
        var video = C("ShotsMode.Video.cs");
        int at = arena.IndexOf("void Lightning(", StringComparison.Ordinal);
        // the method's whole body, to the next section (a fixed window broke twice as Lightning grew)
        int stop = at < 0 ? -1 : arena.IndexOf("void Crack(", at, StringComparison.Ordinal);
        string body = at < 0 ? "" : arena.Substring(at, (stop < 0 ? arena.Length : stop) - at);
        check(arena.Contains("BattleFx.BoltLevel(_boltAge, Access.Flash)") && body.Contains("_boltAge = 0;") && body.Contains("Sound.I?.PlayAt(\"titanBolt\", end")
              && sound.Contains("[\"titanBolt\"] = \"sfx_titan_bolt\"") && !video.Contains("PlayAt(\"lairThunder\", boltAt"),
            "titan bolt: its line follows BoltLevel from the strike, and the strike plays its own crack-and-impact cue (titanBolt -> sfx_titan_bolt), not the lair's thunder");
        string audio = Path.Combine(root, "Assets", "Resources", "Audio");
        var files = Directory.Exists(audio) ? Directory.GetFiles(audio, "sfx_titan_bolt*.ogg").Length : 0;
        var credits = File.Exists(Path.Combine(audio, "CREDITS.md")) ? File.ReadAllText(Path.Combine(audio, "CREDITS.md")) : "";
        check(files >= 3 && File.Exists(Path.Combine(root, "Tools~", "audio", "make_bolt.py")) && credits.Contains("make_bolt.py") && credits.Contains("`Resources/Audio/sfx_titan_bolt*.ogg`"),
            $"titan bolt: {files} variants of its cue, made by Tools~/audio/make_bolt.py (procedural, no samples) and credited");
        check(fx.Contains("BattleFx.ScorchRadius") && fx.Contains("BattleFx.BoltLife") && fx.Contains("bool onBody = at.y > 0.5f;") && bars.Contains("BattleFx.TitanBoltSpot(") && bc.Contains("ArenaReactor.StrikeSpot = IsTitan ? TitanBoltSpot")
              && bc.Contains("ArenaReactor.StrikeSpot = null;") && arena.Contains("if (target == null && !ambient && StrikeSpot != null) target = StrikeSpot();"),
            "titan bolt: where it lands stays lit for its whole life (a scorch on the floor, a glow and falling embers on a body); in a Titan fight a bolt answering the fight strikes the Titan's shoulder (the storm's own timer keeps the far ridges)");
    }
}
