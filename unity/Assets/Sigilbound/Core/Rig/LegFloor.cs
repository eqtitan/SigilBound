// Legs on the floor (2026-12-11). The shared clips were made for one body; on the heroes' own legs the planted foot of Hit_Kneel went
// 20 to 35 cm into the floor (153 of 158 heroes measured had a leg more than 10 cm under in a hit, Tools~/models/leg_check.mjs), shins
// sank in Death01, and the ground clamp, which raises the whole body, left lying legs in the air (Brega 13 cm).
// After the clip and the clamp, each leg keeps the height its clip gave it (the clamp's lift is taken back out), then bends at the knee
// until its foot and lower shin rest on the floor. The knee stays in the clip's own bend plane. Only in hits, deaths and defeat, and
// for every hero not in Off (2026-12-23; before that a list of seven the owner had approved: Ashmira, Dorian, Ambrose, Bastian, Clemence, Ansel, Augustin).
// Client/LegFloorRig.cs moves the bones; Tools~/models/leg_check.mjs mirrors this and measures the roster.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class LegFloor
    {
        // Left as the clips have them, measured with leg_check.mjs on 2026-12-23. First line: the body itself lies a quarter or more under
        // the floor, so lifting the legs out would leave them lying there alone (they can come off once the ground clamp holds the body
        // up, PR #222). Second: the rule put a lying boot deeper than the clip did, or (saskia, wystan) threw a knee-drop leg up in the air. Third: rigs the tool cannot pose and nobody has seen.
        public static readonly HashSet<string> Off = new HashSet<string>
        {
            "aveline", "barley", "brannoc", "brega", "caspian", "corwin", "fennick", "hartwin", "jasper", "kharra", "lune", "morvoren", "nell", "nettle", "perpetua", "poppy", "rook", "talvo", "tansy", "vex", "vorgrim", "wenna",
            "aurex", "crusk", "holt", "marrow", "obrecht", "odo", "saskia", "wystan",
            "gloam", "titan", "ysolde",
        };
        public static bool On(string heroId) => heroId != null && !Off.Contains(heroId);
        public static bool InScope(string clip) => clip != null && (clip.StartsWith("Hit_", StringComparison.Ordinal) || clip.StartsWith("Death", StringComparison.Ordinal) || clip.StartsWith("Defeat", StringComparison.Ordinal));

        // A hero may take hits and die in clips of its own (Sig_<hero>_...), which only its style knows.
        public static bool InScope(string clip, AnimStyle st) => InScope(clip) || clip != null && st != null && (Has(st.Hit, clip) || Has(st.BigHit, clip) || Has(st.Death, clip) || st.Defeat == clip);
        static bool Has(string[] a, string c) => a != null && Array.IndexOf(a, c) >= 0;

        public const float Tolerance = 0.004f;   // metres: closer than this is on the floor
        public const float MaxTilt = 0.6f;       // radians the ankle may turn in all
        public const float Fade = 0.12f;         // seconds the rule takes to let go (and to take hold) when the clip changes
        public const float ShinFrom = 0.5f;      // the shin counts from this share of the way to the ankle: raising the ankle cannot lift the knee

        static float Smooth(float a, float b, float x) { float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a))); return t * t * (3f - 2f * t); }
        // 1: the foot stands level (the planted foot of a kneel) and is raised whole. 0: it points its toes down or back (the trailing leg,
        // lying face down) and turns at the ankle, or the whole shin would be hoisted for a few centimetres of toe.
        // upY: how far up the standing foot's own up direction points now.
        public static float Level(float upY) => Smooth(0.45f, 0.8f, upY);

        // The knee and ankle for an ankle goal; a goal out of the leg's reach is pulled in.
        public static void Bend(SVec hip, SVec knee, SVec ankle, SVec goal, out SVec newKnee, out SVec newAnkle)
        {
            float la = (knee - hip).Length, lb = (ankle - knee).Length; var to = goal - hip;
            float c = Math.Max(Math.Abs(la - lb) + 1e-4f, Math.Min(la + lb - 1e-4f, to.Length)); var dir = to.Normalized;
            var pole = knee - hip; pole = pole - dir * SVec.Dot(pole, dir);
            if (pole.Length < 1e-4f) pole = new SVec(0, 1, 0) - dir * dir.Y;
            pole = pole.Normalized;
            float cos = Math.Max(-1f, Math.Min(1f, (la * la + c * c - lb * lb) / (2f * la * c)));
            newKnee = hip + dir * (la * cos) + pole * (la * (float)Math.Sqrt(1f - cos * cos)); newAnkle = hip + dir * c;
        }

        // How far (radians) the foot turns at the ankle so that its lowest point, at offset from the ankle, reaches the floor. ankleY: the ankle's height.
        public static float Tilt(SVec offset, float ankleY, float left)
        {
            float r = offset.Length, flat = (float)Math.Sqrt(offset.X * offset.X + offset.Z * offset.Z);
            if (flat < 0.03f || ankleY + offset.Y > -Tolerance) return 0f;
            return Math.Min(left, Math.Max(0f, (float)(Math.Asin(Math.Max(-1f, Math.Min(1f, -ankleY / r))) - Math.Asin(Math.Max(-1f, Math.Min(1f, offset.Y / r))))));
        }
    }
}
