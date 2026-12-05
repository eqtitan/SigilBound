// Forearm twist (lesson L213, lead 2026-12-05): the shared clips roll the forearm up to 168 degrees against the upper arm
// (Sword_Attack 1-3), and our skeleton has no twist bones, so the whole roll landed at the elbow and linear blend skinning
// pinched it to a third ("candy wrapper": Holt, Brega). A hero whose GLB has the helper bones lowerarm_twist_01_<s> and
// lowerarm_twist_02_<s> (Tools~/models/forearm_twist.mjs) gets this component. Each frame, after the clip (and after
// RigExtras' rest fix, so the order below is the order of work):
//   1. the roll of lowerarm_<s> about its wrist axis, relative to its rest, is taken off lowerarm (swing-twist split);
//   2. the hand gets it back (rotation and the wrist offset), so the hand's world pose is exactly the clip's;
//   3. twist_01 gets a third of the roll and twist_02 two thirds, so the forearm skin turns gradually from elbow to wrist;
//      lowerarm_roll_<s> gets the whole roll: rigid items on the forearm (a cauldron, a bracer) turn exactly as the clip says.
// A frame no clip wrote (lowerarm still holds what this wrote last) is left alone, so nothing builds up or freezes. Tools~/models/tear_check.mjs
// does the same offline (keep them equal).
// The helpers' share follows the roll continuously: a crossfade from the attack's peak roll (~168 degrees) into a hit clip
// crosses 180, where the shortest-way twist flips sign; the angle is kept on last frame's side (up to 240 degrees), so the
// forearm skin does not flick for a frame (review 2026-12-05). The hand and rigid items get the same rotation either way.
// One frame on its own (no history) gives the shortest-way angle, as tear_check.mjs measures.
using UnityEngine;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(50)]   // after the Animation, HumanoidRig (-50) and RigExtras (0); before BodyPhysics and SpringBones
    public sealed class ForearmTwist : MonoBehaviour
    {
        sealed class Side { public Transform Lo, Hand, T1, T2, Roll; public Quaternion Rest, Last; public Vector3 Axis; public float Prev; }
        Side[] _sides = new Side[0];

        public static bool Needed(Transform model) =>
            BodyShaper.Find(model, "lowerarm_twist_01_l") != null || BodyShaper.Find(model, "lowerarm_twist_01_r") != null;

        public void Init(Transform model)
        {
            var list = new System.Collections.Generic.List<Side>();
            foreach (var s in new[] { "l", "r" })
            {
                var lo = BodyShaper.Find(model, "lowerarm_" + s); var hand = BodyShaper.Find(model, "hand_" + s);
                var t1 = BodyShaper.Find(model, "lowerarm_twist_01_" + s); var t2 = BodyShaper.Find(model, "lowerarm_twist_02_" + s);
                var roll = BodyShaper.Find(model, "lowerarm_roll_" + s);   // optional: only a hero with rigid items on the forearm has it
                if (lo == null || hand == null || t1 == null || t2 == null || hand.parent != lo) continue;
                if (hand.localPosition.sqrMagnitude < 1e-8f) continue;
                list.Add(new Side { Lo = lo, Hand = hand, T1 = t1, T2 = t2, Roll = roll, Rest = lo.localRotation, Last = new Quaternion(0, 0, 0, 0), Axis = hand.localPosition.normalized });
            }
            _sides = list.ToArray();
        }

        public int Sides => _sides.Length;

        // The roll part of q about axis a (swing-twist split, q = swing * twist), shortest way round.
        public static Quaternion TwistOf(Quaternion q, Vector3 a)
        {
            float d = q.x * a.x + q.y * a.y + q.z * a.z;
            var t = new Quaternion(a.x * d, a.y * d, a.z * d, q.w);
            float n = Mathf.Sqrt(t.x * t.x + t.y * t.y + t.z * t.z + t.w * t.w);
            if (n < 1e-6f) return Quaternion.identity;
            t = new Quaternion(t.x / n, t.y / n, t.z / n, t.w / n);
            return t.w < 0 ? new Quaternion(-t.x, -t.y, -t.z, -t.w) : t;
        }

        // The signed angle (degrees) of twist t about axis a, moved by whole turns to lie nearest prev (within +-240).
        public static float Unwrapped(Quaternion t, Vector3 a, float prev)
        {
            float ang = 2f * Mathf.Atan2(t.x * a.x + t.y * a.y + t.z * a.z, t.w) * Mathf.Rad2Deg;
            while (ang - prev > 180f) ang -= 360f;
            while (ang - prev < -180f) ang += 360f;
            if (ang > 240f) ang -= 360f; else if (ang < -240f) ang += 360f;
            return ang;
        }

        // A fraction of a twist: the same axis, f times the angle.
        public static Quaternion Part(Quaternion t, float f)
        {
            float sn = Mathf.Sqrt(t.x * t.x + t.y * t.y + t.z * t.z);
            if (sn < 1e-6f) return Quaternion.identity;
            float ang = 2f * Mathf.Atan2(sn, t.w), k = Mathf.Sin(f * ang * 0.5f) / sn;
            return new Quaternion(t.x * k, t.y * k, t.z * k, Mathf.Cos(f * ang * 0.5f));
        }

        void LateUpdate()
        {
            foreach (var s in _sides)
            {
                if (s.Lo == null || s.Hand == null) continue;
                if (s.Lo.localRotation.Equals(s.Last)) continue;   // no clip wrote it since: everything still holds last frame's result
                var rel = Quaternion.Inverse(s.Rest) * s.Lo.localRotation;
                var tw = TwistOf(rel, s.Axis);
                s.Lo.localRotation = s.Last = s.Rest * (rel * Quaternion.Inverse(tw));
                s.Hand.localRotation = tw * s.Hand.localRotation;
                s.Hand.localPosition = tw * s.Hand.localPosition;
                s.Prev = Unwrapped(tw, s.Axis, s.Prev);
                s.T1.localRotation = Quaternion.AngleAxis(s.Prev / 3f, s.Axis);
                s.T2.localRotation = Quaternion.AngleAxis(s.Prev * 2f / 3f, s.Axis);
                if (s.Roll != null) s.Roll.localRotation = tw;
            }
        }
    }
}
