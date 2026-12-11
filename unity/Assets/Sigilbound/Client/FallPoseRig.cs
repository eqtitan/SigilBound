// Turns the bones Core/Rig/FallPose.cs lists while a clip it names plays (death clips, the defeat slump): after the clip, before the body colliders and the springs
// read the pose (BodyPhysics 150, SpringBones 200). The turn is as strong as the clip is in the blend, so it fades in and out with it.
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(120)]
    public sealed class FallPoseRig : MonoBehaviour
    {
        sealed class Turned { public FallTurn Turn; public Transform Bone; public Quaternion Base, Written; public bool Have; }
        readonly List<Turned> _turns = new List<Turned>(); readonly List<AnimationState> _falls = new List<AnimationState>(); readonly List<string> _names = new List<string>();

        public static bool Needed(string hero) => FallPose.Of(hero).Any();

        public void Init(Transform model, string hero, Animation anim)
        {
            foreach (var t in FallPose.Of(hero)) { var b = BodyShaper.Find(model, t.Bone); if (b != null) _turns.Add(new Turned { Turn = t, Bone = b }); else Debug.LogWarning($"SBFALL {hero}: no bone {t.Bone}"); }
            foreach (AnimationState s in anim) if (FallPose.InScope(hero, DigitigradeLegs.BaseName(s.name))) { _falls.Add(s); _names.Add(DigitigradeLegs.BaseName(s.name)); }
            Debug.Log($"SBFALL {hero}: {_turns.Count} bone turns in {_falls.Count} clips");
            if (_turns.Count == 0 || _falls.Count == 0) enabled = false;
        }

        void LateUpdate()
        {
            foreach (var t in _turns)
            {
                // nothing wrote this bone since our last frame (the crown's bone has no clip): start from the pose before our turn
                if (t.Have && t.Bone.localRotation == t.Written) t.Bone.localRotation = t.Base;
                t.Base = t.Bone.localRotation; float w = 0f;
                for (int i = 0; i < _falls.Count; i++) { var s = _falls[i]; if (s != null && s.enabled && s.length > 0f && t.Turn.Covers(_names[i])) w += s.weight * t.Turn.Weight(Mathf.Clamp01(s.time / s.length)); }
                if (w > 0f) { var q = FallPose.Rotation(t.Turn, Mathf.Min(1f, w)); t.Bone.localRotation = t.Base * new Quaternion(q.X, q.Y, q.Z, q.W); }
                t.Written = t.Bone.localRotation; t.Have = true;
            }
        }
    }
}
