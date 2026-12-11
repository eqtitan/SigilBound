// Lays a ring worn behind the head flat on the floor when its hero lies down (the rule: Core/Rig/FloorRing.cs).
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(160)]   // after the clip, RigExtras and BodyPhysics' ground lift (150)
    public sealed class FloorRingPose : MonoBehaviour
    {
        Transform _space, _ring; Vector3 _at; Quaternion _rot; float _r;

        public static bool Needed(Transform model) => BodyShaper.Find(model, FloorRing.Bone) != null;

        // space: the model holder (unscaled glTF metres, floor at 0); called on the rest pose
        public void Init(Transform space)
        {
            _space = space; _ring = BodyShaper.Find(space, FloorRing.Bone); var rim = BodyShaper.Find(space, FloorRing.Rim);
            if (_ring == null || rim == null) { enabled = false; return; }
            _at = _ring.localPosition; _rot = _ring.localRotation;
            _r = Vector3.Distance(space.InverseTransformPoint(_ring.position), space.InverseTransformPoint(rim.position));
        }

        void LateUpdate()
        {
            if (_ring == null) return;
            _ring.localPosition = _at; _ring.localRotation = _rot;   // no clip writes this bone
            var c = _space.InverseTransformPoint(_ring.position); var n = _space.InverseTransformDirection(_ring.forward);
            var (c2, n2) = FloorRing.Place(new SVec(c.x, c.y, c.z), new SVec(n.x, n.y, n.z), _r);
            var to = new Vector3(n2.X, n2.Y, n2.Z);
            if (c2.Y != c.y) _ring.position = _space.TransformPoint(new Vector3(c2.X, c2.Y, c2.Z));
            if ((to - n).sqrMagnitude > 1e-10f) _ring.rotation = Quaternion.FromToRotation(_ring.forward, _space.TransformDirection(to)) * _ring.rotation;
        }
    }
}
