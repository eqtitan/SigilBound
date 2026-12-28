// The end of a fight as a scene (Core/EndScene.cs, Client/BattleController.EndScene.cs): nothing on the page touches at any
// phone shape, the line-up fits the camera, amounts count up to the real number, and it never holds the player up for long.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class EndSceneTests
{
    public static void Run(Action<bool, string> check)
    {
        var bad = new List<string>();
        foreach (var (w, h) in DisplayShapes.Matrix.Where(d => d.Landscape).Select(d => (d.UnitsW, d.UnitsH)).Append((976f, 480f)))   // and the owner's phone beside its camera
            foreach (float tap in new[] { 44f, 60f, 72f })
            {
                var s = new Box(0, 0, w, h); var p = EndScene.Lay(s, tap); var all = new[] { p.Title, p.Sub, p.Names, p.Rewards, p.Buttons };
                for (int i = 0; i < all.Length; i++) { if (!all[i].Inside(s)) bad.Add($"{w}x{h}/{tap}: {i} leaves"); for (int j = 0; j < i; j++) if (all[i].Overlaps(all[j])) bad.Add($"{w}x{h}/{tap}: {j} on {i}"); }
                if (p.Buttons.H < tap) bad.Add("buttons under the finger size");
                if (p.Names.Y - p.Sub.YMax < h * 0.3f) bad.Add($"{w}x{h}/{tap}: only {p.Names.Y - p.Sub.YMax} left for the heroes");
                for (int n = 1; n <= 5; n++)
                {
                    float pw = EndScene.PlateW(w, n); var xs = EndScene.Plates(Enumerable.Repeat(w / 2, n).ToList(), pw, 4, w - 4);
                    for (int i = 0; i < n; i++) if (xs[i] - pw / 2 < 3.5f || xs[i] + pw / 2 > w - 3.5f || i > 0 && xs[i] - xs[i - 1] < pw + 7.5f) bad.Add($"{w}/{n}: plate {i} at {xs[i]}");
                }
            }
        check(bad.Count == 0, "end scene: title, names, rewards and buttons never touch or leave the screen, and the heroes keep a third of it " + string.Join("; ", bad.Take(5)));

        bool even = true, fits = true;
        for (int n = 1; n <= 5; n++) for (int best = -1; best < n; best++)
        {
            var o = EndScene.Order(n, best); if (o.OrderBy(x => x).SequenceEqual(Enumerable.Range(0, n)) == false || best >= 0 && o[(n - 1) / 2] != best) even = false;
            var widths = Enumerable.Repeat(1.0, n).ToList(); var sp = EndScene.Spots(widths, best < 0 ? -1 : o.IndexOf(best));
            if (Math.Abs(sp[0].x + sp[n - 1].x) > 1e-6 || best >= 0 && sp[o.IndexOf(best)].z <= sp.Where((_, i) => i != o.IndexOf(best)).Select(q => q.z).DefaultIfEmpty(-9).Max()) even = false;
            foreach (double aspect in new[] { 2.17, 1.78, 1.33 })
            {
                double d = EndScene.Distance(sp[n - 1].x, aspect), half = (d - EndScene.Forward) * Math.Tan(EndScene.Fov * Math.PI / 360) * aspect;
                if (half < sp[n - 1].x + 0.9) fits = false;
            }
        }
        check(even, "end scene: every hero stands once, evenly round the middle, the best one in the middle and in front");
        check(fits, "end scene: the whole line is in the picture for 1 to 5 heroes on a phone, 16:9 and a tablet");

        bool counts = true; foreach (long to in new long[] { 1, 7, 1040, 2_600_000 }) { long last = 0; for (float t = -0.1f; t < 1; t += 0.01f) { long c = EndScene.Count(to, t); if (c < last || c > to) counts = false; last = c; } if (last != to) counts = false; }
        check(counts, "end scene: an amount only counts up and ends on the real number");
        check(EndScene.Land(0) > 1.5f && EndScene.Land(9) == 1 && Math.Abs(EndScene.Level(4.5, 6.25, 9) - 6.25) < 1e-6 && Math.Abs(EndScene.Level(4.5, 6.25, 0) - 4.5) < 1e-6, "end scene: the title settles at its own size, a level bar runs from the old level to the new one");
        check(EndScene.ButtonsAt(9) <= 1.8f && EndScene.Done(5, 4) <= 3.2f, "end scene: the way on is there within 1.8 seconds, everything has landed within about 3");
        string src = File.ReadAllText(Path.Combine(AppContext.BaseDirectory.Split("Tests~")[0], "Assets/Sigilbound/Client/BattleController.EndScene.cs"));
        check(src.Contains("if (a <= 0) return;") && src.Contains("DrawResults("), "end scene: buttons can't be pressed before they show, and Stats still opens the full table");
    }
}
