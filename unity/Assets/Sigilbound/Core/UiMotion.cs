// How the menus move (UI_STYLE_GUIDE 6): pages slide in, buttons sink and spring back, dialogs grow in, and a summon charges
// before its cards turn over. Plain arithmetic, checked in Tests~/UiMotionTests.cs; the client (Client/Motion.cs) keeps
// the clock and draws. Everything runs on seconds. Motion only changes what is drawn: a tap always lands where the button
// ends up, so nothing here makes a menu slower to use.
using System;

namespace Sigilbound.Core
{
    public static class UiMotion
    {
        public const float PageSecs = 0.2f, ModalSecs = 0.16f, NavSecs = 0.2f, ToastSecs = 0.16f, PressSecs = 0.05f, ReleaseSecs = 0.2f;
        public const float PageTravel = 72f;       // layout units a page slides
        public const float PageAlpha0 = 0.4f;      // a new page is never blank, even on its first frame
        public const float ModalScale0 = 0.94f, Overshoot = 0.3f;
        // The clock never jumps more than this in one frame, so a page that takes a while to load still slides in.
        public const float MaxStep = 0.05f;
        public static float Step(float dt) => dt < 0 ? 0 : Math.Min(dt, MaxStep);

        public static float Clamp01(float x) => x < 0 ? 0 : x > 1 ? 1 : x;
        public static float EaseOut(float x) { x = 1 - Clamp01(x); return 1 - x * x * x; }
        public static float Smooth(float x) { x = Clamp01(x); return x * x * (3 - 2 * x); }

        // ---------- pages ----------
        // +1: the new page comes from the right (deeper, or to a tab on the right), -1: from the left (Back, up to a tab's own page,
        // or a tab on the left). fromTab, toTab: the bottom tab each page belongs to (-1: none); root: it is that tab's own page.
        public static int PageDir(int fromTab, int toTab, bool fromRoot, bool toRoot, bool back) =>
            back ? -1 : fromTab >= 0 && toTab >= 0 && fromTab != toTab ? Math.Sign(toTab - fromTab) : toRoot && !fromRoot ? -1 : 1;
        public static float PageX(float t, int dir, bool reduce) => reduce ? 0 : dir * PageTravel * (1 - EaseOut(t / PageSecs));
        public static float PageAlpha(float t) => PageAlpha0 + (1 - PageAlpha0) * EaseOut(t / (PageSecs * 0.7f));

        // ---------- buttons ----------
        // How far a button is pressed in: 0 at rest, 1 held down. After the finger lifts it passes rest once and settles.
        public static float Press(float held) => EaseOut(held / PressSecs);
        public static float Release(float t, float from)
        {
            float k = Clamp01(t / ReleaseSecs);
            return k >= 1 ? 0 : k < 0.4f ? from + (-Overshoot * from - from) * EaseOut(k / 0.4f) : -Overshoot * from * (1 - Smooth((k - 0.4f) / 0.6f));
        }

        // ---------- dialogs ----------
        public static float ModalScale(float t, bool reduce) => reduce ? 1 : ModalScale0 + (1 - ModalScale0) * EaseOut(t / ModalSecs);
        public static float ModalAlpha(float t) => EaseOut(t / ModalSecs);

        // ---------- the summon stones ----------
        // Their glow breathes on the Summon page: 0 at rest, 1 at its brightest, one stone after another. Slow (a breath is
        // 4 seconds), so it never blinks. Reduce motion leaves the resting glow.
        public const float StoneSecs = 4f;
        public static float StonePulse(float t, int stone)
        {
            float k = 0.5f - 0.5f * (float)Math.Cos((t / StoneSecs - stone / 3f) * 2 * Math.PI);
            return k * k * (3 - 2 * k);
        }

        // ---------- the summon reveal (AUDIO_PLAN section 5) ----------
        // Charge: the same length for every pull, so it never gives the result away early. Tell: its last part, when the light
        // takes the best rarity's colour. Then the cards turn over one by one, the best one last after a short wait, and the
        // fanfare lands as that one turns. A tap at any moment goes straight to the result.
        public const float ChargeSecs = 0.8f, TellSecs = 0.25f, FlipSecs = 0.3f, DealSecs = 0.07f, BestWaitSecs = 0.25f, SheenSecs = 0.7f;
        // When card i of n starts to turn, from the tap on Summon. best: the index of the best card.
        public static float FlipAt(int i, int n, int best)
        {
            if (n <= 1) return ChargeSecs;
            return i == best ? ChargeSecs + (n - 1) * DealSecs + BestWaitSecs : ChargeSecs + (i > best ? i - 1 : i) * DealSecs;
        }
        // The fanfare and the burst: as the best card starts to turn.
        public static float LandAt(int n) => FlipAt(0, n, 0);
        public static float RevealSecs(int n) => LandAt(n) + FlipSecs;
        // When the title names the result: not before the best card shows its face.
        public static float NameAt(int n) => LandAt(n) + FlipSecs / 2;
        // Until every card is up a tap (or Back) only skips there, and for a moment longer it does nothing, so a double tap or a late
        // "Tap to skip" never lands on OK or on Again, which spends shards.
        public const float GuardSecs = 0.3f;
        public static bool TapSkips(float t, int n) => t < RevealSecs(n);
        public static bool TapIsForReveal(float t, int n) => t < RevealSecs(n) + GuardSecs;
        // A turning card: its width (1 flat, 0 edge on) and whether the face shows yet.
        public static (float width, bool face) Flip(float t)
        {
            float k = Smooth(t / FlipSecs);
            return ((float)Math.Abs(Math.Cos(Math.PI * k)), k >= 0.5f);
        }

        // Ten cards, two rows of five, in a dialog body of this size; W is 0 when they would be too small to read (portrait).
        public const int RevealCols = 5; public const float RevealGap = 8, RevealMinW = 80, RevealMaxH = 190;
        public static Box RevealCard(int i, int n, float width, float height)
        {
            int rows = (n + RevealCols - 1) / RevealCols;
            float h = Math.Min(RevealMaxH, (height - (rows - 1) * RevealGap) / rows), w = h / MenuLayout.PortraitAspect;
            float fit = (width - (RevealCols - 1) * RevealGap) / RevealCols;
            if (w > fit) { w = fit; h = w * MenuLayout.PortraitAspect; }
            if (w < RevealMinW) return new Box(0, 0, 0, 0);
            float x0 = (width - RevealCols * w - (RevealCols - 1) * RevealGap) / 2;
            return new Box(x0 + i % RevealCols * (w + RevealGap), i / RevealCols * (h + RevealGap), w, h);
        }
    }
}
