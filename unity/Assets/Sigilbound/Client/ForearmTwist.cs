// Forearm twist (lesson L213, lead 2026-12-05): the shared clips roll the forearm up to 168 degrees against the upper arm
// (Sword_Attack 1-3), and our skeleton has no twist bones, so the whole roll landed at the elbow and linear blend skinning
// pinched it to a third ("candy wrapper": Holt, Brega). A hero whose GLB has the helper bones lowerarm_twist_01_<s> and
// lowerarm_twist_02_<s> (Tools~/models/forearm_twist.mjs) gets this component. Each frame, after the clip (and after
// RigExtras' rest fix, so the order below is the order of work):
//   1. the roll of lowerarm_<s> about its wrist axis, relative to its rest, is taken off lowerarm (swing-twist split);
//   2. the hand gets it back (rotation and the wrist offset), so the hand's world pose is exactly the clip's;
//   3. twist_01 gets a third of the roll and twist_02 two thirds, so the forearm skin turns gradually from elbow to wrist.
// It is idempotent: a frame no clip wrote has no roll left on lowerarm and changes nothing. Tools~/models/tear_check.mjs
// does the same offline (keep them equal).
using UnityEngine;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(50)]   // after the Animation, HumanoidRig (-50) and RigExtras (0); before BodyPhysics and SpringBones
    public sealed class ForearmTwist : MonoBehaviour
    {
        sealed class Side { public Transform Lo, Hand, T1, T2; public Quaternion Rest; public Vector3 Axis; }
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
                if (lo == null || hand == null || t1 == null || t2 == null || hand.parent != lo) continue;
                if (hand.localPosition.sqrMagnitude < 1e-8f) continue;
                list.Add(new Side { Lo = lo, Hand = hand, T1 = t1, T2 = t2, Rest = lo.localRotation, Axis = hand.localPosition.normalized });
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
                var rel = Quaternion.Inverse(s.Rest) * s.Lo.localRotation;
                var tw = TwistOf(rel, s.Axis);
                if (Quaternion.Angle(tw, Quaternion.identity) < 0.01f) { s.T1.localRotation = s.T2.localRotation = Quaternion.identity; continue; }
                s.Lo.localRotation = s.Rest * (rel * Quaternion.Inverse(tw));
                s.Hand.localRotation = tw * s.Hand.localRotation;
                s.Hand.localPosition = tw * s.Hand.localPosition;
                s.T1.localRotation = Part(tw, 1f / 3f);
                s.T2.localRotation = Part(tw, 2f / 3f);
            }
        }
    }
}
