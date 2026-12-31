// The feel of a blow (owner's 22-point review 2026-12-31: squash and stretch, impact frames, traces, forgiving input). Plain numbers
// in seconds, read by Client/CharacterView (the struck body), Client/PostFx (the impact frame), Client/BattleMarks (what the
// blow leaves on the ground) and BattleController (a tap that comes a moment early).
using System;

namespace Sigilbound.Core
{
    public static class HitFeel
    {
        // ---------- squash and stretch ----------
        // The struck body is pressed together, keeps that shape while the hit-stop holds, then springs past its height and settles.
        // Volume is kept: what it loses in height it gains in width. Small, because the heroes are people, not balloons.
        public const double SquashHit = 0.05, SquashBig = 0.10, SquashLife = 0.42;
        const double Damp = 9.5, Turns = 3.4;
        // Height, x the standing height; age = seconds since the hold let go (0 or less: still held).
        public static double Tall(double age, bool big)
        {
            double a = big ? SquashBig : SquashHit;
            if (age <= 0) return 1 - a;
            if (age >= SquashLife) return 1;
            double end = 1 - Math.Max(0, (age - SquashLife * 0.7) / (SquashLife * 0.3));   // home without a jump
            return 1 - a * Math.Exp(-Damp * age) * Math.Cos(2 * Math.PI * Turns * age) * end;
        }
        public static double Wide(double tall) => 1 / Math.Sqrt(Math.Max(0.5, tall));

        // ---------- the impact frame ----------
        // A crit that counts or an ultimate landing: for a few frames the picture loses its colour and gains contrast, like the one
        // inked frame an animator puts on a blow, then the colour returns. It darkens and drains, it never flashes white. At
        // most one every FrameGap real seconds, whatever the battle speed (three flashes in a second is the safety line, L110).
        public const double FrameHold = 0.05, FrameFade = 0.11, FrameGap = 0.6, FrameDrain = 75, FrameContrast = 32;
        public static double Frame(double age) => age < 0 ? 0 : age <= FrameHold ? 1 : Math.Max(0, 1 - (age - FrameHold) / FrameFade);

        // ---------- traces ----------
        // A broken, scorched patch where a crit or an ultimate landed. It stays through the next turns, then fades. One mesh and one
        // material for all of them (one renderer, one draw), none on Low.
        public const int MarksMax = 8;
        public const double MarkIn = 0.06, MarkHold = 14, MarkOut = 5, MarkSize = 0.85, MarkSizeUlt = 1.35, MarkNear = 0.7;
        public static int Marks(int tier) => tier <= 0 ? 0 : MarksMax;
        public static double MarkAlpha(double age) => age < 0 || age >= MarkHold + MarkOut ? 0 : age < MarkIn ? age / MarkIn : age <= MarkHold ? 1 : 1 - (age - MarkHold) / MarkOut;

        // ---------- a tap that comes early ----------
        // Coyote time forgives a late jump at a cliff's edge; this game has no jump, so its twin here is a buffered tap: a foe tapped
        // this long before your hero's turn opens counts as the first tap of that turn (real seconds, at any battle speed).
        public const double TapEarly = 0.35;
        public static bool Buffered(double tappedAt, double now) => now >= tappedAt && now - tappedAt <= TapEarly;
    }
}
