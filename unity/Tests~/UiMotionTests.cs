// Menu motion (Core/UiMotion.cs; UI_STYLE_GUIDE 6): short, eases out, bounces at most once, ends exactly at rest, and the
// client never moves what a tap is tested against.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class UiMotionTests
{
    public static void Run(Action<bool, string> check)
    {
        // ---- times from the style guide ----
        check(UiMotion.PageSecs <= 0.2f && UiMotion.ModalSecs <= 0.2f && UiMotion.NavSecs <= 0.2f && UiMotion.ToastSecs <= 0.2f && UiMotion.PressSecs <= 0.1f && UiMotion.ReleaseSecs <= 0.2f,
            "ui motion: a press shows within 100 ms and nothing on the way to a page takes over 200 ms");
        check(UiMotion.Step(2f) == UiMotion.MaxStep && UiMotion.Step(0.016f) == 0.016f && UiMotion.Step(-1f) == 0, "ui motion: a slow frame never skips a slide");

        // ---- pages ----
        check(UiMotion.PageX(0, 1, false) == UiMotion.PageTravel && UiMotion.PageX(UiMotion.PageSecs, 1, false) == 0 && UiMotion.PageX(9, -1, false) == 0 && UiMotion.PageAlpha(UiMotion.PageSecs) == 1,
            "ui motion: a page ends exactly in place and fully drawn");
        check(UiMotion.PageAlpha(0) >= 0.2f && Math.Abs(UiMotion.PageX(UiMotion.PageSecs / 2, 1, false)) <= UiMotion.PageTravel * 0.15f, "ui motion: a page is never blank and is nearly in place half way");
        check(UiMotion.PageDir(0, 3, true, true, false) == 1 && UiMotion.PageDir(3, 1, true, true, false) == -1, "ui motion: tabs slide the way they lie in the bar");
        check(UiMotion.PageDir(2, 2, true, false, false) == 1 && UiMotion.PageDir(2, 2, false, true, false) == -1 && UiMotion.PageDir(0, 3, true, true, true) == -1 && UiMotion.PageDir(-1, 2, false, true, false) == -1,
            "ui motion: deeper comes from the right, Back and up from the left");
        check(UiMotion.PageX(0, 1, true) == 0 && UiMotion.ModalScale(0, true) == 1, "ui motion: Reduce motion keeps the fades only");

        // ---- buttons: down, past rest once, rest ----
        var rel = Enumerable.Range(0, 101).Select(i => UiMotion.Release(i / 100f * UiMotion.ReleaseSecs, 1)).ToList();
        int turns = 0; for (int i = 2; i < rel.Count; i++) if ((rel[i] - rel[i - 1]) * (rel[i - 1] - rel[i - 2]) < -1e-9f) turns++;
        check(rel[0] == 1 && rel[100] == 0 && rel.Min() < -0.2f && rel.Min() >= -UiMotion.Overshoot - 1e-4f && turns == 1, $"ui motion: a button springs back past rest once ({turns} turn, lowest {rel.Min():0.00})");
        check(rel.Zip(rel.Skip(1), (x, y) => Math.Abs(x - y)).Max() < 0.12f, "ui motion: the spring has no jump in it");
        check(UiMotion.Press(0) == 0 && UiMotion.Press(UiMotion.PressSecs) == 1, "ui motion: a press goes all the way down");

        // ---- the summon stones ----
        var glow = Enumerable.Range(0, 3).Select(st => Enumerable.Range(0, 401).Select(i => UiMotion.StonePulse(i * UiMotion.StoneSecs / 400, st)).ToList()).ToList();
        check(glow.All(g => g.Min() >= 0 && g.Min() < 0.01f && g.Max() <= 1 && g.Max() > 0.99f && Math.Abs(g[0] - g[400]) < 1e-3f), "summon stones: the glow breathes between its rest and its brightest and joins up with itself");
        check(UiMotion.StoneSecs >= 3 && glow.All(g => g.Zip(g.Skip(1), (x, y) => Math.Abs(x - y)).Max() < 0.02f), "summon stones: a slow breath, never a blink");
        check(Enumerable.Range(0, 3).Select(st => glow[st].IndexOf(glow[st].Max())).Distinct().Count() == 3, "summon stones: one after another, not all at once");
        var root = AppContext.BaseDirectory; while (root != null && !Directory.Exists(Path.Combine(root, "unity", "Assets"))) root = Path.GetDirectoryName(root);
        var icons = Path.Combine(root, "unity", "Assets", "Resources", "Skin", "icons");
        check(new[] { "worn", "mystic", "radiant" }.All(n => File.Exists(Path.Combine(icons, $"shard_{n}.png")) && File.Exists(Path.Combine(icons, $"shard_{n}_glow.png"))), "summon stones: every stone ships with its glow");

        // ---- the summon reveal ----
        for (int st = 0; st <= StoneOpening.MaxSteps; st++)
        {
            float open = StoneOpening.OpenAt(st);
            for (int best = 0; best < 10; best++)
            {
                var at = Enumerable.Range(0, 10).Select(i => UiMotion.FlipAt(i, 10, best, open)).ToList();
                var order = Enumerable.Range(0, 10).Where(i => i != best).Select(i => at[i]).ToList();
                if (at[best] < order.Max() + UiMotion.BestWaitSecs - 1e-4f || at[best] != UiMotion.LandAt(10, open) || order.Zip(order.Skip(1), (x, y) => y - x).Any(d => Math.Abs(d - UiMotion.DealSecs) > 1e-4f) || at.Min() != open)
                    check(false, $"ui motion: cards turn in order and the best one last (best {best}, step {st})");
            }
            foreach (int n in new[] { 1, 10 })
            {
                float end = UiMotion.RevealSecs(n, open);
                check(UiMotion.TapSkips(0, n, open) && UiMotion.TapSkips(open + 0.01f, n, open) && UiMotion.TapIsForReveal(end - 0.01f, n, open), $"ui motion: until {n} card(s) are up a tap skips and never reaches OK or Again (step {st})");
                check(!UiMotion.TapSkips(end, n, open) && UiMotion.TapIsForReveal(end + 0.15f, n, open) && !UiMotion.TapIsForReveal(end + 0.35f, n, open), $"ui motion: the second tap of a double tap is swallowed, then the buttons work ({n}, step {st})");
                check(UiMotion.Flip(UiMotion.NameAt(n, open) - UiMotion.LandAt(n, open) - 0.01f).face == false && UiMotion.NameAt(n, open) < end, $"ui motion: the title does not name the result before the best card shows ({n}, step {st})");
            }
        }

        // ---- the stone breaking open (Core/StoneOpening) ----
        var all = Enumerable.Range(0, StoneOpening.MaxSteps + 1).ToList();
        check(StoneOpening.Steps(Rarity.Common) == 0 && StoneOpening.Steps(Rarity.Legendary) == 3 && StoneOpening.Steps(Rarity.Mythical) == 4, "stone opening: a step of colour for each rarity above Common");
        check(UiMotion.RevealSecs(1, StoneOpening.OpenAt(0)) <= 2.6f && UiMotion.RevealSecs(1, StoneOpening.OpenAt(3)) <= 4.1f && UiMotion.RevealSecs(10, StoneOpening.OpenAt(3)) <= 5f,
            $"stone opening: untouched, a Common shows in {UiMotion.RevealSecs(1, StoneOpening.OpenAt(0)):0.0} s, a Legendary in {UiMotion.RevealSecs(1, StoneOpening.OpenAt(3)):0.0} s, ten with one in {UiMotion.RevealSecs(10, StoneOpening.OpenAt(3)):0.0} s");
        check(all.All(st => Enumerable.Range(1, st).All(k => StoneOpening.BeatAt(k) > StoneOpening.RiseSecs && StoneOpening.BeatAt(k) < StoneOpening.CrackAt(st) - 0.3f)), "stone opening: every colour has shown before the stone cracks");
        check(StoneOpening.BeatSecs > 1 / 3f && Enumerable.Range(0, 5).All(i => StoneOpening.CrackStepAt(i + 1) > StoneOpening.CrackStepAt(i)), "stone opening: the beats stay under three a second");
        check(all.All(st => StoneOpening.Turn(0, st) == 0 && Math.Abs(StoneOpening.Turn(StoneOpening.CrackAt(st), st) % StoneOpening.SpinCells) < 1e-3f), "stone opening: the turn starts and stops with the face to us");
        check(all.All(st => StoneOpening.CrackStep(StoneOpening.CrackAt(st) - 0.01f, st) == -1 && StoneOpening.CrackStep(StoneOpening.HushAt(st), st) == StoneOpening.CrackCells - 1), "stone opening: whole until the first crack, all cracks before the hush");
        check(all.All(st => { var h = Enumerable.Range(0, 200).Select(i => StoneOpening.Heat(i / 200f * StoneOpening.BurstAt(st), st)).ToList(); return h.Min() >= 0 && h.Max() <= 1; }) && all.All(st => StoneOpening.Hush(StoneOpening.BurstAt(st) - 0.05f, st) == 1 && StoneOpening.Hush(StoneOpening.HushAt(st), st) == 0), "stone opening: the light stays in range and the hush is whole before the burst");
        var cells = Enumerable.Range(0, StoneOpening.SpinCells + StoneOpening.CrackCells + StoneOpening.ShardCells).Select(StoneOpening.Cell).ToList();
        check(cells.All(c => c.X >= 0 && c.XMax <= 1 && c.Y >= -1e-5f && c.YMax <= 1 + 1e-5f) && cells.Select(c => (c.X, c.Y)).Distinct().Count() == 36, "stone opening: 36 pictures, all inside the sheet");
        check(all.All(st => StoneOpening.Pieces(st, true) * 3 < StoneOpening.Pieces(st, false) * 2 && StoneOpening.Sparks(st, true) * 2 <= StoneOpening.Sparks(st, false)), "stone opening: Low throws about half as much");
        var sheets = Path.Combine(root, "unity", "Assets", "Resources", "Skin", "summon");
        var maker = File.ReadAllText(Path.Combine(root, "unity", "Tools~", "skin", "shard_stones.py"));
        check(new[] { "worn", "mystic", "radiant" }.All(n => File.Exists(Path.Combine(sheets, $"shard_{n}_open.png")) && File.Exists(Path.Combine(sheets, $"shard_{n}_flare.png"))), "stone opening: every stone ships with its sheet and its light");
        check(maker.Contains($"SPIN, CRACK, PIECES, COLS, CELL = {StoneOpening.SpinCells}, {StoneOpening.CrackCells}, {StoneOpening.ShardCells}, {StoneOpening.Cols}, 340"), "stone opening: the sheets were rendered to the layout the game reads");
        check(UiMotion.Flip(0) == (1f, false) && UiMotion.Flip(UiMotion.FlipSecs).face && Math.Abs(UiMotion.Flip(UiMotion.FlipSecs).width - 1) < 1e-4f && UiMotion.Flip(UiMotion.FlipSecs / 2).width < 0.01f, "ui motion: a card turns through its edge");

        // Ten cards at every landscape shape: readable, inside the dialog, apart from each other, the dialog on the screen.
        const float tap = 60;   // 48 dp on a 300 dpi phone
        var bad = new System.Collections.Generic.List<string>();
        foreach (var s in DisplayShapes.Matrix.Where(x => x.Landscape))
        {
            float w = UiLayout.ModalWidth(s.UnitsW - 60, UiLayout.WideModalW) - 32, h = s.UnitsH - 48 - 72 - 40 - 14 - tap;
            var c = Enumerable.Range(0, 10).Select(i => UiMotion.RevealCard(i, 10, w, h)).ToList();
            if (c.Any(b => b.W < UiMotion.RevealMinW || b.X < -0.01f || b.XMax > w + 0.01f || b.YMax > h + 0.01f)) bad.Add($"{s.UnitsW:0}x{s.UnitsH:0}: {c[0].W:0} wide");
            for (int i = 0; i < 10; i++) for (int k = i + 1; k < 10; k++) if (c[i].Overlaps(c[k])) bad.Add($"{s.UnitsW:0}: {i} on {k}");
        }
        check(bad.Count == 0, "ui motion: ten pulls are ten readable cards at every landscape shape" + (bad.Count > 0 ? " - " + string.Join("; ", bad) : ""));
        check(UiMotion.RevealCard(0, 10, 326, 700).W == 0, "ui motion: portrait keeps the list of names");

        // ---- wiring ----
        var client = Path.Combine(root, "unity", "Assets", "Sigilbound", "Client");
        var m = File.ReadAllText(Path.Combine(client, "Motion.cs"));
        foreach (var fn in new[] { "void PageIn()", "void ModalIn(Rect box)" })
        {
            int i = m.IndexOf(fn, StringComparison.Ordinal); var body = m.Substring(i, m.IndexOf("\n        }\n", i, StringComparison.Ordinal) - i);
            check(body.Contains("Event.current.type != EventType.Repaint) return;") && body.IndexOf("EventType.Repaint", StringComparison.Ordinal) < body.IndexOf("GUI.matrix = ", StringComparison.Ordinal),
                $"ui motion: {fn.Split(' ')[1]} moves the picture only, so a tap during a slide lands on the button");
        }
        check(m.Contains("if (Motion.Moves) Sound.I?.Opening(rarity);") && m.Contains("Skipped = !Motion.Moves") && m.Contains("if (!_reveal.Skipped) Motion.Opening("), "stone opening: Reduce motion goes straight to the result");
        var o = File.ReadAllText(Path.Combine(client, "Motion.Opening.cs"));
        check(System.Text.RegularExpressions.Regex.Matches(o, @"Tinted\(all, Texture2D\.whiteTexture, A\(").Count == 1 && o.Contains("flash * flash * Access.FlashScale)"), "stone opening: one flash over the whole screen, by the player's flash setting");
        check(m.Contains("public static bool On => !App.InShots || Time.captureFramerate > 0;"), "ui motion: screenshot tours show the end state");
    }
}
