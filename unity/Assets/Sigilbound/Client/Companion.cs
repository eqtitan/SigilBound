// A hero's small companion baked into its GLB (Gloam Barrowgate's Wisp, a lantern-moth: blenderforge/gloam_parts.py).
// The companion is a node "wisp" under the rig's root, not under the pelvis, so the battle clips never move it. Each
// frame it hovers at its rest spot by the hero's feet with a slow bob, and follows the hips' ground offset with a
// short lag (a lunge, a stagger or a fall drags it along a moment later). Its wing lobes flutter and swing as soft
// wings (RigProfiles, BodyPhysics), which run after this. The offline previews mirror it (scratchpad review.py Wisp).
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(100)]
    public sealed class Companion : MonoBehaviour
    {
        Transform _space, _node, _hips; Vector3 _rest, _hipsRest, _off; float _t;   // _rest, _hipsRest, _off: holder space (model metres)

        public static bool Needed(Transform holder) => BodyShaper.Find(holder, CompanionMotion.Node) != null;

        public void Init(Transform holder)
        {
            _space = holder; _node = BodyShaper.Find(holder, CompanionMotion.Node); _hips = BodyShaper.Find(holder, "pelvis");
            if (_node == null || _hips == null) { enabled = false; return; }
            _rest = holder.InverseTransformPoint(_node.position); _hipsRest = holder.InverseTransformPoint(_hips.position);
            _t = (GetInstanceID() & 255) / 255f * CompanionMotion.BobPeriod;   // lineup companions don't bob in step
        }

        void LateUpdate()
        {
            if (_node == null || _space == null) return;
            float dt = Time.deltaTime;
            _t += dt;
            var d = _space.InverseTransformPoint(_hips.position) - _hipsRest;   // the holder's y is up (the root bone is not)
            var follow = CompanionMotion.Follow(new SVec(_off.x, _off.y, _off.z), new SVec(d.x, 0f, d.z), dt);
            _off = new Vector3(follow.X, follow.Y, follow.Z);
            _node.position = _space.TransformPoint(_rest + _off + new Vector3(0f, CompanionMotion.Bob(_t), 0f));
        }
    }
}
