// The owner's 22-point review (2026-12-31): the feel of a blow (Core/HitFeel): squash and stretch,
// the impact frame, marks on the ground, and a tap that comes a moment early.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class HitFeelTests
{
    public static void Run(Action<bool, string> check)
    {
        string root = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..");
        while (!Directory.Exists(Path.Combine(root, "Assets", "Sigilbound"))) root = Path.Combine(root, "..");
        string Src(params string[] p) => File.ReadAllText(Path.Combine(new[] { root, "Assets", "Sigilbound" }.Concat(p).ToArray()));

        var post = Src("Client", "PostFx.cs");

        // ---------- squash and stretch ----------
        foreach (bool big in new[] { false, true })
        {
            double a = big ? HitFeel.SquashBig : HitFeel.SquashHit, min = 9, max = 0, step = 0, last = HitFeel.Tall(0, big);
            for (double t = 0; t <= HitFeel.SquashLife + 0.1; t += 0.001)
            { double y = HitFeel.Tall(t, big); min = Math.Min(min, y); max = Math.Max(max, y); step = Math.Max(step, Math.Abs(y - last)); last = y; }
            check(Math.Abs(HitFeel.Tall(-1, big) - (1 - a)) < 1e-9 && min >= 1 - a - 1e-9 && max > 1 + a * 0.1 && max < 1 + a && step < a * 0.05 && HitFeel.Tall(HitFeel.SquashLife, big) == 1,
                $"squash (big={big}): held through the stop, springs past its height, settles at exactly 1 without a jump (min {min:0.000}, max {max:0.000})");
        }
        check(Math.Abs(HitFeel.Wide(0.9) * HitFeel.Wide(0.9) * 0.9 - 1) < 1e-9 && HitFeel.SquashBig <= 0.12, "squash: keeps the body's volume, and stays small enough for people");
        var view = Src("Client", "CharacterView.cs");
        check(view.Contains("if (Unit.Titan || Model == null || Access.ReduceMotion) return;") && view.IndexOf("SquashTick();", StringComparison.Ordinal) < view.IndexOf("if (_dead || Model == null) return;", StringComparison.Ordinal),
            "squash: off with Reduce motion and on the Titan, and a killing blow's squash still settles");

        // ---------- impact frame ----------
        check(HitFeel.Frame(-0.1) == 0 && HitFeel.Frame(0) == 1 && HitFeel.Frame(HitFeel.FrameHold + HitFeel.FrameFade) == 0 && HitFeel.FrameHold + HitFeel.FrameFade <= 0.2, "impact frame: gone within 0.2 s");
        check(1 / HitFeel.FrameGap < 3, "impact frame: under three a second at every battle speed (L110)");
        check(post.Contains("if (Access.FlashScale <= 0f || Time.unscaledTime - _impactReal"), "impact frame: Settings > Flash effects Off turns it off, and its gap runs on real seconds");

        // ---------- ground marks ----------
        check(HitFeel.Marks(0) == 0 && HitFeel.Marks(2) <= 8, "ground marks: none on Low, a small cap elsewhere");
        check(HitFeel.MarkAlpha(0) == 0 && HitFeel.MarkAlpha(5) == 1 && HitFeel.MarkAlpha(HitFeel.MarkHold + HitFeel.MarkOut) == 0 && HitFeel.MarkHold >= 10, "ground marks: last through several turns, then fade");
        var marks = Src("Client", "BattleMarks.cs");
        check(marks.Split("AddComponent<MeshRenderer>").Length == 2, "ground marks: one renderer for all of them");

        // ---------- early tap ----------
        check(HitFeel.Buffered(10, 10.2) && !HitFeel.Buffered(10, 10.5) && !HitFeel.Buffered(10, 9.9) && !HitFeel.Buffered(float.MinValue, 1), "early tap: counts for 0.35 s, never an old one");
    }
}
