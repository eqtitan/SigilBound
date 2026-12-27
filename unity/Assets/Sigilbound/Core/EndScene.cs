// The end of a fight as a scene (Client/BattleController.EndScene.cs): when each thing lands, where the heroes stand and where
// their names go. Pure numbers, checked by Tests~/EndSceneTests.cs. Seconds count from the cut to the scene.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class EndScene
    {
        public const float TitleAt = 0.15f, TitleSecs = 0.32f, NamesAt = 0.75f, NameStep = 0.12f, XpSecs = 0.8f;
        public const float RewardsAt = 1.25f, RewardStep = 0.24f, CountSecs = 0.5f, ButtonsSecs = 0.35f;
        public static float NameAt(int i) => NamesAt + i * NameStep;
        public static float XpAt(int i) => NameAt(i) + 0.25f;
        public static float RewardAt(int i) => RewardsAt + i * RewardStep;
        // The way on: the buttons fade in while the rewards still land (a tap before that lands everything at once).
        public static float ButtonsAt(int rewards) => RewardsAt + Math.Min(rewards, 4) * RewardStep * 0.5f;
        // Everything has landed: a tap before this goes straight here.
        public static float Done(int heroes, int rewards) =>
            Math.Max(Math.Max(XpAt(Math.Max(0, heroes - 1)) + XpSecs, RewardAt(Math.Max(0, rewards - 1)) + CountSecs), ButtonsAt(rewards) + ButtonsSecs);

        static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Out(float x) { x = 1 - Clamp01(x); return 1 - x * x * x; }
        // A counted-up amount: starts at 0, never passes the real one, and is exactly it once CountSecs are over.
        public static long Count(long to, float t) => t >= CountSecs ? to : t <= 0 ? 0 : Math.Min(to, (long)(to * (double)Out(t / CountSecs)));
        // Something landing: comes in large and settles at 1, once below it.
        public static float Land(float t, float secs = TitleSecs)
        {
            float k = Clamp01(t / secs);
            return k >= 1 ? 1 : k < 0.7f ? 1.9f + (0.96f - 1.9f) * Out(k / 0.7f) : 0.96f + 0.04f * Out((k - 0.7f) / 0.3f);
        }
        // The level bar: from `before` to `after` levels (whole part = level, fraction = the way to the next one).
        public static double Level(double before, double after, float t) => before + (after - before) * Out(t / XpSecs);

        // ---------- the line-up: side by side facing the camera, the best hero one step forward near the middle ----------
        public const double Gap = 1.75, Forward = 0.7, Back = 0.35, Fov = 30, EyeY = 1.05, LookY = 0.76;
        // A loss: the furthest the camera turns from the battle view, in degrees.
        public const float DefeatYaw = 48;
        // Metres to the right of the middle, and towards the camera, for hero i of n; `best` stands in front.
        public static List<(double x, double z)> Spots(IList<double> widths, int best)
        {
            var spots = new List<(double, double)>(); double x = 0, total = 0;
            for (int i = 1; i < widths.Count; i++) total += Step(widths, i);
            for (int i = 0; i < widths.Count; i++) { if (i > 0) x += Step(widths, i); spots.Add((x - total / 2, i == best ? Forward : i % 2 == 0 ? 0 : -Back)); }
            return spots;
        }
        static double Step(IList<double> w, int i) => Gap * (w[i] + w[i - 1]) / 2;
        // The order across the screen: the best hero in the middle (left of it for an even number), the others as they fought.
        public static List<int> Order(int n, int best)
        {
            var o = new List<int>(); for (int i = 0; i < n; i++) if (i != best) o.Add(i);
            if (best >= 0 && best < n) o.Insert((n - 1) / 2, best);
            return o;
        }
        // How far away the camera stands: the whole line fits the width with a margin, and nobody fills more than the space between
        // the title and the names.
        public static double Distance(double halfWidth, double aspect, double height = 2.0)
        {
            double t = Math.Tan(Fov * Math.PI / 360);
            return Math.Max((halfWidth + 1.0) / (t * aspect * 0.92), height / (2 * t * 0.445)) + Forward;
        }

        // ---------- the page ----------
        public struct Page { public Box Title, Sub, Names, Rewards, Buttons; }
        // s: the safe screen. From the bottom up: buttons, rewards, names; the title at the top; the heroes in between.
        public static Page Lay(Box s, float tap)
        {
            var p = new Page { Title = new Box(s.X, s.Y + 6, s.W, 62), Sub = new Box(s.X, s.Y + 68, s.W, 20) };
            p.Buttons = new Box(s.X + 12, s.YMax - tap - 6, s.W - 24, tap);
            p.Rewards = new Box(s.X, p.Buttons.Y - 46, s.W, 40);
            p.Names = new Box(s.X, p.Rewards.Y - 48, s.W, 44);
            return p;
        }
        // Name plates under their heroes: as close to each one's middle as they can be without touching or leaving the page.
        public static List<float> Plates(IList<float> centres, float width, float left, float right, float gap = 8)
        {
            var x = new List<float>(centres); int n = x.Count; if (n == 0) return x;
            for (int i = 0; i < n; i++) x[i] = Math.Max(x[i], i == 0 ? left + width / 2 : x[i - 1] + width + gap);
            float over = x[n - 1] + width / 2 - right;
            if (over > 0) x[n - 1] -= over;
            for (int i = n - 2; i >= 0; i--) x[i] = Math.Min(x[i], x[i + 1] - width - gap);
            return x;
        }
        public static float PlateW(float width, int n) => Math.Min(170, (width - (n - 1) * 8 - 8) / Math.Max(1, n));
    }
}
