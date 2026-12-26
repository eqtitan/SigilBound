// Long props laid down when a hero goes down (2026-12-05 for Lune, 2026-12-23 for everyone): a staff, spear or polearm is part of the
// hero's mesh, skinned to the hand, so in Death01 and Defeat_Slump it followed the hand through the floor. For every
// hero not in Off, Client/PropDropLayer.cs turns the prop hand while a death or defeat clip plays so the prop lies flat beside the body, its
// tip resting on the ground. The prop's direction is measured from the model itself (no table to regenerate after a remodel):
// the vertices skinned to the hand or its fingers, farther than MinFar from the hand joint; their main axis, pointed at the
// prop's head (the farthest end, or for a prop held mid-shaft the wider end).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public static class PropDrop
    {
        // On for every hero with a long prop in a hand (2026-12-23; opt-in for 15 heroes before that): measured on the shipped models,
        // the weapons of over 100 heroes went 0.3 to 1.8 m into the floor in Defeat_Slump (Tools~/models/prop_check.mjs), so a list of
        // the ones somebody had noticed was always short. The rule finds the prop on the model itself; a hero without one is untouched.
        // Off: odo and obrecht lay theirs with turns made for them (Core/Rig/FallPose.cs); ambrose, bastian, dorian, ilsabet and ysolde
        // fall in clips of their own, made with a chain weapon that hangs on springs; vessa holds nothing, and the rule took her claws for one.
        public static readonly HashSet<string> Off = new HashSet<string> { "odo", "obrecht", "ambrose", "bastian", "dorian", "ilsabet", "vessa", "ysolde" };

        public const double MinFar = 0.22, MinReach = 0.35, Fade = 0.35, FloorClear = 0.03;
        public const double HandRest = 0.05;   // a lying hero's hand joint rests this high (hero scale 1): the palm on the floor, not through it
        public const int MinVerts = 40;
        public const double HeadShaft = 0.5, HeadWider = 1.25;   // a mid-shaft grip: the butt runs past half the head side and the head spreads 1.25x wider

        public static bool On(string heroId) => heroId != null && !Off.Contains(heroId);
        // A laid prop touches the floor: the drawn mesh's lowest point (metres above it) may not be higher than this once the hero lies
        // (the pelvis under LyingPelvis; a kneeling hero's prop leans). The clip tour logs OFFFLOOR and the smoke check fails on it.
        public const double OffFloor = 0.12, LyingPelvis = 0.35;
        public static bool Floats(double propLow, double pelvisY, double scale) => pelvisY < LyingPelvis * scale && propLow > OffFloor * scale;
        // A body that is itself under the floor is left alone: the rule works on arms and props, and lifting those out of a sunk body
        // leaves a loose arm on the ground (shipped Lune, 97% under in Death01, proof 48718182690; Wenna 94%, Brega 59%). 1 with the
        // shoulders above the floor, 0 once they are SunkAt under it, at hero scale 1.
        public const double SunkAt = 0.06;
        public static double Above(double shoulderY, double scale) => Math.Max(0, Math.Min(1, 1 + shoulderY / (SunkAt * Math.Max(1e-6, scale))));
        // where a lying hero's hand belongs: the height the clip gave it (the ground clamp's lift taken back off), never below the floor
        public static double HandHeight(double handY, double lift, double floor) => Math.Max(floor, handY - Math.Max(0, lift));
        // A long prop in each hand: both are laid, each clear of the body, its own arm left out (Kettle's grave hooks went blade-down
        // through the floor, butts up like pegs). Not for a hero whose other hand holds a forearm item (Holt's cauldron).
        public static bool TwoHanded(string heroId) => On(heroId) && !HasForearmItem(heroId) && SpringRigs.Of(heroId, ChainKind.Chain).HangItem <= 0f;   // a hanging pot (Holt) hangs by itself

        // Forearm shields (lead request 2026-12-05: Brega's wheel shield, fixed to his outer forearm, stood on edge half through
        // the floor in Death01 and Defeat_Slump; Lucan and Aurelia carry forearm shields too). The shield is part of the body mesh,
        // skinned to the forearm: the forearm's vertices farther than ShieldOut from its axis (elbow to wrist). In a lying clip the
        // layer twists the forearm about its own axis so the shield's face lies level (its flat side up or down, whichever is the
        // smaller turn; the hand stays where the clip put it), then the hand-on-the-floor lift applies.
        // The heroes with a forearm shield; the clips leave it on edge, 13 to 28 cm into the floor. Listed, because big cuffs and sleeves
        // measure the same as a small shield.
        public static readonly HashSet<string> Shields = new HashSet<string> { "aldric", "amber", "aurelia", "brega", "clemence", "dace", "dunstan", "edric", "gideon", "hask", "hendrick", "hilde", "hobb", "leofric", "loam", "lucan", "malachar", "mira", "perrin", "pyrrhus", "rhea", "rowan", "saoirse", "silas", "stormbearer", "tallow", "thessaly", "ulfgar" };
        public const double ShieldOut = 0.12; public const int ShieldMinVerts = 200;
        public const double ShieldTip = 60;   // degrees the forearm may tip at the elbow after the twist to level a shield set at an angle to it
        public static bool HasShield(string heroId) => heroId != null && Shields.Contains(heroId);
        public static bool HasForearmPiece(string heroId) => HasShield(heroId) || HasForearmItem(heroId);
        public struct Shield { public V3 Normal, Centre; public double Radius, Size; public int Verts; public V3[] Rim; }   // Rim: its outermost points (from the elbow), Centre/Size: the piece's middle and its half-size (80th percentile from the middle)

        // Rigid items on a forearm twist roll bone that a lying clip leaves against the head or the hips (Holt's cauldron stood on
        // its rim by his helmet in Death01 and lay over his hip in Defeat_Slump; real build 47583930489; must-fix 55cd0d13): in a
        // death or defeat clip the upper arm swings about the vertical (heights kept) to the ArmSwings angle that leaves the item
        // the most air to the body capsules (head, torso, legs; up to ItemClear) and holds it while he stays down; the item
        // itself is not turned (Holt's cauldron opens along the forearm: no roll can stand it up). Value: the side the item is on.
        // Empty since Holt's pot hangs from his fist on a spring chain (SpringRigs "holt:chain") and lies down by itself.
        public static readonly Dictionary<string, string> ForearmItems = new Dictionary<string, string>();
        public const double ItemClear = 0.12; public const double ItemKeep = 0.04;   // a held swing changes only for this much more air (m at hero scale 1)
        public static bool HasForearmItem(string heroId) => heroId != null && ForearmItems.ContainsKey(heroId);
        // offsets from the elbow joint (mesh space at bind) of the vertices skinned to the forearm, and the forearm's direction
        public static bool MeasureShield(IList<V3> offsets, V3 axis, out Shield shield)
        {
            shield = default; axis = axis.Normalized;
            var pts = new List<V3>(); double far = 0;
            foreach (var d in offsets) { var r = d - axis * d.Dot(axis); double L = r.Length; if (L <= ShieldOut) continue; pts.Add(d); far = Math.Max(far, L); }
            if (pts.Count < ShieldMinVerts) return false;
            var c = new V3(0, 0, 0); foreach (var p in pts) c = c + p; c = c * (1.0 / pts.Count);
            double[] C = new double[9];
            foreach (var p in pts) { var v = new[] { p.X - c.X, p.Y - c.Y, p.Z - c.Z }; for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) C[a * 3 + b] += v[a] * v[b]; }
            V3 Mul(V3 v) => new V3(C[0] * v.X + C[1] * v.Y + C[2] * v.Z, C[3] * v.X + C[4] * v.Y + C[5] * v.Z, C[6] * v.X + C[7] * v.Y + C[8] * v.Z);
            var e1 = new V3(1, 0.3, 0.2).Normalized;
            for (int i = 0; i < 80; i++) { var n = Mul(e1); double l = n.Length; if (l < 1e-12) break; e1 = n * (1.0 / l); }
            var e2 = Math.Abs(e1.X) < 0.9 ? new V3(1, 0, 0) : new V3(0, 1, 0);
            for (int i = 0; i < 80; i++) { e2 = e2 - e1 * e2.Dot(e1); var n = Mul(e2); n = n - e1 * n.Dot(e1); double l = n.Length; if (l < 1e-12) break; e2 = n * (1.0 / l); }
            var dc = pts.Select(p => (p - c).Length).OrderBy(x => x).ToList();
            shield = new Shield { Normal = e1.Cross(e2).Normalized, Centre = c, Radius = far, Size = dc[(int)(dc.Count * 0.8)], Verts = pts.Count, Rim = Outer(pts) };   // the face's normal: across its two wide axes
            return true;
        }

        // the points farthest out in 26 directions: what a turned shield can touch the floor with, without reading every vertex a frame
        static V3[] Outer(List<V3> pts)
        {
            var rim = new HashSet<int>();
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && y == 0 && z == 0) continue;
                var dir = new V3(x, y, z); int best = 0; double far = double.MinValue;
                for (int i = 0; i < pts.Count; i++) { double t = pts[i].Dot(dir); if (t > far) { far = t; best = i; } }
                rim.Add(best);
            }
            return rim.Select(i => pts[i]).ToArray();
        }
        // A levelled shield hangs under a forearm that lies on the floor, so its whole face was in the ground (Malachar and Hask on
        // their backs, 2026-12-23): the elbow rises by what the shield's lowest point is under ShieldRest, as far as the upper arm
        // reaches, and the forearm keeps its level. Returns the elbow's new height above the shoulder.
        public const double ShieldRest = 0.01, ShieldReach = 0.95;
        public static double ElbowRise(double elbowAboveShoulder, double lowest, double upperArm, double scale)
            => Math.Max(elbowAboveShoulder, Math.Min(elbowAboveShoulder + Math.Max(0, ShieldRest * scale - lowest), ShieldReach * upperArm));

        // Worn pieces on their own accessory bones (acc_*, rigid, parented to the spine): what each does (2026-12-05, Wynn first:
        // lying on his back put his quiver half under the floor and his falcon under him and through his face).
        //   Swing: in a death or defeat clip the piece swings about its bone's head out to the hero's side and lies flat, its far
        //          end resting on the floor (PropDrop.Lay), instead of passing through the ground under him.
        //   Fly:   a perched animal stays upright whatever the body does (the jog's lean laid the falcon level, beak forward); in a
        //          death or defeat clip it rises up and away and shrinks to nothing over FlyTime, as if it took flight.
        public enum AccMode { Swing, Fly }
        public static readonly Dictionary<string, (string bone, AccMode mode)[]> Accessories = new Dictionary<string, (string, AccMode)[]>
        {
            ["wynn"] = new[] { ("acc_quiver", AccMode.Swing), ("acc_falcon", AccMode.Fly) },
        };
        public const double FlyTime = 0.7, FlyUp = 1.6, FlyOut = 0.6;
        public static bool HasAccessories(string heroId) => heroId != null && Accessories.ContainsKey(heroId);
        // Every accessory bone the layer moves on purpose (the tear check leaves their pieces out of its loose and sunk counts:
        // a falcon that flies off is meant to leave the body; build 6f6d5ce4 counted it as 550 loose vertices).
        public static readonly HashSet<string> MovedBones = new HashSet<string>(Accessories.Values.SelectMany(a => a.Select(x => x.bone)));
        // a bone this hero's layer moves (its own Accessories entry only: another hero with a bone of the same name is measured in full)
        public static bool MovedBy(string heroId, string bone) => heroId != null && Accessories.TryGetValue(heroId, out var a) && a.Any(x => x.bone == bone);

        // The flight: how far up and out the perched animal is (metres, at hero scale 1) and its size (1 to 0) at progress k (0..1).
        public static (double up, double outward, double size) Flight(double k)
        {
            k = Math.Max(0, Math.Min(1, k)); double e = k * k * (3 - 2 * k);
            return (FlyUp * e, FlyOut * e, Math.Max(0, 1 - e * 1.15));
        }

        public struct Prop { public V3 Axis, Side; public double Reach, Back; public int Verts; }   // Side: the prop's width (a bow's curve, a trident's forks), across Axis

        // The prop's main axis from its vertices' offsets from the hand joint (any frame: mesh space at bind). False when there is
        // no long piece (fewer than MinVerts past MinFar, or shorter than MinReach).
        public static bool Measure(IList<V3> offsets, out Prop prop, double minReach = MinReach)
        {
            prop = default;
            var pts = new List<V3>(); V3 far = new V3(0, 0, 0); double farL = 0;
            foreach (var d in offsets) { double L = d.Length; if (L < MinFar) continue; pts.Add(d); if (L > farL) { farL = L; far = d; } }
            if (pts.Count < MinVerts || farL < minReach) return false;
            // main axis through the grip: power iteration on the second-moment matrix
            double[] C = new double[9];
            foreach (var d in pts) { var v = new[] { d.X, d.Y, d.Z }; for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++) C[a * 3 + b] += v[a] * v[b]; }
            var e = far * (1.0 / farL);
            for (int it = 0; it < 60; it++)
            {
                var n = new V3(C[0] * e.X + C[1] * e.Y + C[2] * e.Z, C[3] * e.X + C[4] * e.Y + C[5] * e.Z, C[6] * e.X + C[7] * e.Y + C[8] * e.Z);
                double l = n.Length; if (l < 1e-12) break; e = n * (1.0 / l);
            }
            if (e.Dot(far) < 0) e = e * -1;
            double fwd = 0, back = 0; foreach (var d in pts) { double t = d.Dot(e); fwd = Math.Max(fwd, t); back = Math.Max(back, -t); }
            if (back > HeadShaft * fwd && Spread(pts, e * -1, back) > HeadWider * Spread(pts, e, fwd)) { e = e * -1; (fwd, back) = (back, fwd); }
            // the second axis (deflated power iteration): the direction the prop spreads across its length
            var e2 = Math.Abs(e.X) < 0.9 ? new V3(1, 0, 0) : new V3(0, 1, 0);
            for (int it = 0; it < 60; it++)
            {
                e2 = e2 - e * e2.Dot(e); double l0 = e2.Length; if (l0 < 1e-12) break; e2 = e2 * (1.0 / l0);
                var n = new V3(C[0] * e2.X + C[1] * e2.Y + C[2] * e2.Z, C[3] * e2.X + C[4] * e2.Y + C[5] * e2.Z, C[6] * e2.X + C[7] * e2.Y + C[8] * e2.Z);
                n = n - e * n.Dot(e); double l = n.Length; if (l < 1e-12) break; e2 = n * (1.0 / l);
            }
            prop = new Prop { Axis = e, Side = e2, Reach = fwd, Back = back, Verts = pts.Count };
            return true;
        }

        // How wide the prop is across its axis in the outer quarter of one end.
        static double Spread(List<V3> pts, V3 dir, double len)
        {
            double m = 0;
            foreach (var d in pts) { double t = d.Dot(dir); if (t < len * 0.75) continue; m = Math.Max(m, (d - dir * t).Length); }
            return m;
        }

        // Where the prop lies (2026-12-05 review of Maelis and Wynn: only turning the hand, the old rule tipped the head to the floor
        // whatever the grip, so a trident held mid-shaft stuck its butt up at 45 degrees out of her body, it lay over her head in
        // Death01 because its heading ran that way, and Wynn's bow lay on its edge with its curved limbs under the floor):
        //   - the tilt by grip: a prop held at its end tips its head to the floor (Lay); one held mid-shaft (Back > MidGrip x
        //     Reach) lies nearly level, its longer side dipped no more than lifts the other end Lift; when the hand is high
        //     (kneeling, above KneelH) it stands planted beside the body, butt on the ground, as a fighter leans on a spear;
        //   - the heading: of Headings directions round the hand, the one whose prop passes least through the body (Seg capsules),
        //     ties going to the heading it had (Turn; a centimetre inside the body outweighs a turn, Deep);
        //   - the roll (client): its width (Side) lies level, so a bow lies flat, not on its edge.
        public struct Seg { public V3 A, B; public double R; public Seg(V3 a, V3 b, double r) { A = a; B = b; R = r; } }
        public const double MidGrip = 0.35, Lift = 0.12, KneelH = 0.35, Turn = 0.05, Deep = 10, Near = 0.08, KneelEase = 0.15;   // Near: the hand's own reach (the prop arm is not a capsule); 0.2 let a kneeling trident cross her hip
        public const int Headings = 24, Samples = 12;
        // face down the prop hand often lies under or against the body and no heading clears it (replayed: Lune's Defeat_Slump
        // 0 of 24, Wynn's 1): the arm then swings out along the floor (the upper arm turned about the vertical through the
        // shoulder by ArmSwings degrees) to the swing whose best heading sinks least, a small cost per degree (SwingCost)
        public static readonly double[] ArmSwings = { 0, 25, -25, 50, -50, 75, -75 };
        public const double SwingCost = 0.0004, SwingFrom = 0.005;
        public static readonly double[] ElbowSwings = { 0, 35, -35, 70, -70 };   // the elbow's turn about the vertical, searched with ArmSwings
        // a worn piece whose pivot ends under the floor (Wynn's quiver on his back: 16 cm under when he lies face up) is lifted to
        // rest AccRest above it and pushed SwingOut to the side, so it lies flat beside him instead of turning about a buried pivot
        public const double AccRest = 0.04, SwingOut = 0.28;
        // capsule radii are measured from the hero's own mesh (the CapPercentile distance of each bone's vertices to its segment,
        // clamped to CapMin..CapMax) and padded by Clearance: fixed slim radii let Maelis's trident run under her armoured,
        // crested head on the floor (head capsule 12 cm at 10 cm up; her head measures 19 cm)
        public const double CapPercentile = 0.85, CapMin = 0.05, CapMax = 0.35, Clearance = 0.04;
        public static double CapRadius(List<double> dists, double fallback)
        {
            if (dists == null || dists.Count < 20) return fallback;
            dists.Sort(); return Math.Max(CapMin, Math.Min(CapMax, dists[(int)(dists.Count * CapPercentile)]));
        }

        // The prop's head direction (unit) for a hand at hand (floor at floorY), the heading it had, its reach and back (metres),
        // the body's capsules and the hero's scale.
        public static V3 Rest(V3 hand, double floorY, V3 had, V3 side, double reach, double back, IList<Seg> body, double scale)
            => RestBest(hand, floorY, had, side, reach, back, body, scale).axis;
        // the best heading and how far it still sinks into the body (0 = clear)
        public static (V3 axis, double inside) RestBest(V3 hand, double floorY, V3 had, V3 side, double reach, double back, IList<Seg> body, double scale)
        {
            double h = Math.Max(0, hand.Y - floorY - FloorClear * scale);
            double s = Tilt(h, reach, back, scale);
            double c = Math.Sqrt(Math.Max(0, 1 - s * s));
            var h0 = new V3(had.X, 0, had.Z); h0 = h0.Length < 0.3 ? new V3(side.X, 0, side.Z) : h0;
            h0 = h0.Length < 1e-9 ? new V3(1, 0, 0) : h0.Normalized;
            double a0 = Math.Atan2(h0.Z, h0.X);
            V3 best = default; double bestCost = double.MaxValue, bestIn = 0;
            for (int k = 0; k < Headings; k++)
            {
                double a = a0 + 2 * Math.PI * k / Headings;
                var d = new V3(Math.Cos(a), 0, Math.Sin(a));
                var axis = d * c + new V3(0, -s, 0);
                double inn = Inside(hand, axis, reach, back, body, scale), cost = Turn * (1 - Math.Cos(a - a0)) + Deep * inn + Soft * Near2(hand, axis, reach, back, body, scale);
                if (cost < bestCost - 1e-9) { bestCost = cost; best = axis; bestIn = inn; }
            }
            return (best.Normalized, bestIn);
        }

        // Head-down tilt (sine, negative = butt down) for a hand h metres above the floor.
        public static double Tilt(double h, double reach, double back, double scale)
        {
            if (reach <= 1e-6) return 0;
            if (back <= MidGrip * reach) return Math.Min(1, h / reach);                    // held at the end: the head rests on the floor
            // lying: nearly level, the longer side dipped
            double lying = reach >= back ? Math.Min(h / reach, Lift * scale / back) : -Math.Min(h / back, Lift * scale / reach);
            // kneeling: planted, butt on the ground; a prop too short to reach it hangs with its longer side down
            double kneeling = back >= h ? -h / back : reach >= h ? h / reach : reach >= back ? 1 : -1;
            // from one to the other as the hand comes down, or the prop jumps in one frame
            double k = Math.Max(0, Math.Min(1, (h - KneelH * scale) / (KneelEase * scale)));
            return lying + (kneeling - lying) * k * k * (3 - 2 * k);
        }

        // How close the prop runs to the body within SoftReach outside the capsules, summed (metres): a heading that only grazes the
        // body counted as clear, and a trident grazing Maelis's head capsule still read as lying over her head (build bfc35698). The
        // soft term prefers the heading that lies well clear of the body; it outweighs a turn (Turn) but never a real overlap (Deep).
        public const double Soft = 1.0, SoftReach = 0.25;
        public static double Near2(V3 hand, V3 axis, double reach, double back, IList<Seg> body, double scale)
        {
            if (body == null) return 0;
            double sum = 0, w = SoftReach * scale;
            for (int i = 0; i <= Samples; i++)
            {
                double t = -back + (reach + back) * i / Samples; if (Math.Abs(t) < Near * scale) continue;
                var p = hand + axis * t;
                foreach (var g in body) { double d = Dist(p, g.A, g.B); if (d < g.R + w) sum += Math.Min(w, g.R + w - d); }
            }
            return sum;
        }

        // How far the prop's samples (past Near from the hand) sink into the body's capsules, summed (metres).
        public static double Inside(V3 hand, V3 axis, double reach, double back, IList<Seg> body, double scale)
        {
            if (body == null) return 0;
            double sum = 0;
            for (int i = 0; i <= Samples; i++)
            {
                double t = -back + (reach + back) * i / Samples; if (Math.Abs(t) < Near * scale) continue;
                var p = hand + axis * t;
                foreach (var g in body) { double d = Dist(p, g.A, g.B); if (d < g.R) sum += g.R - d; }
            }
            return sum;
        }

        static double Dist(V3 p, V3 a, V3 b)
        {
            var ab = b - a; double L = ab.Dot(ab); double t = L > 1e-12 ? Math.Max(0, Math.Min(1, (p - a).Dot(ab) / L)) : 0;
            return (p - (a + ab * t)).Length;
        }

        // Where the prop's head should point while lying down: along the ground in its current heading (or the given side when it
        // points straight up or down), tilted down just enough that a head handY above the floor reaches it. Unit vector.
        public static V3 Lay(V3 current, V3 side, double handY, double reach)
        {
            var h = new V3(current.X, 0, current.Z);
            h = h.Length < 0.3 ? new V3(side.X, 0, side.Z).Normalized : h.Normalized;
            double s = reach > 1e-6 ? Math.Max(0, Math.Min(1, (handY - FloorClear) / reach)) : 0;
            return (h * Math.Sqrt(1 - s * s) + new V3(0, -s, 0)).Normalized;
        }
    }
}
