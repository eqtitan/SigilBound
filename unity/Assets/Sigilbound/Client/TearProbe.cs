// The smoke tour's tear detector on a live hero (PLAN step 136, Core/Rig/TearCheck.cs): every skinned mesh of the figure
// is baked as it is drawn (after RigExtras, springs and the ground clamp) and measured against its bind pose. Screenshot
// tours only: one bake per frozen frame, nothing runs in a battle.
using System.Collections.Generic;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed class TearProbe
    {
        readonly List<SkinnedMeshRenderer> _smr = new List<SkinnedMeshRenderer>();
        readonly List<int> _start = new List<int>();
        readonly Mesh _baked = new Mesh();
        readonly List<Vector3> _v = new List<Vector3>();
        float[] _posed;
        public TearMesh Mesh { get; private set; }
        public int Verts => Mesh?.Verts ?? 0;

        public static TearProbe Of(Transform root, float heroHeight)
        {
            var p = new TearProbe();
            var bindMesh = new List<float>(); var bindWorld = new List<float>(); var tris = new List<int>();
            float headY = 0f, scaleY = 1f;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.sharedMesh == null || !r.sharedMesh.isReadable) continue;
                var m = r.sharedMesh; int b = bindMesh.Count / 3;
                p._smr.Add(r); p._start.Add(b);
                var l2w = r.transform.localToWorldMatrix;
                foreach (var v in m.vertices)
                {
                    bindMesh.Add(v.x); bindMesh.Add(v.y); bindMesh.Add(v.z);
                    var w = l2w.MultiplyPoint3x4(v); bindWorld.Add(w.x); bindWorld.Add(w.y); bindWorld.Add(w.z);
                }
                for (int s = 0; s < m.subMeshCount; s++) foreach (var i in m.GetTriangles(s)) tris.Add(b + i);
                // the unit: the Head bone's bind height in mesh space (the game sizes heroes by it), in world metres
                if (headY <= 0f)
                {
                    var bones = r.bones; var bp = m.bindposes;
                    for (int i = 0; i < bones.Length && i < bp.Length; i++)
                        if (bones[i] != null && bones[i].name == "Head") { headY = bp[i].inverse.GetColumn(3).y; scaleY = Mathf.Abs(r.transform.lossyScale.y); break; }
                }
            }
            if (p._smr.Count == 0) return null;
            float unit = headY > 0.3f ? headY * scaleY / 1.6f : Mathf.Max(0.1f, heroHeight / 2.3f * 1.85f / 1.6f);
            p.Mesh = TearCheck.Prepare(bindMesh.ToArray(), bindWorld.ToArray(), tris.ToArray(), unit);
            p._posed = new float[bindMesh.Count];
            return p;
        }

        // the frame as drawn: call at the end of the frame (after LateUpdate: RigExtras, springs, ground clamp)
        public TearFrame Measure(float floorY)
        {
            for (int s = 0; s < _smr.Count; s++)
            {
                var r = _smr[s]; if (r == null) continue;
                r.BakeMesh(_baked, true);
                _baked.GetVertices(_v);
                var l2w = r.transform.localToWorldMatrix; int b = _start[s] * 3;
                for (int i = 0; i < _v.Count && b + i * 3 + 2 < _posed.Length; i++)
                {
                    var w = l2w.MultiplyPoint3x4(_v[i]);
                    _posed[b + i * 3] = w.x; _posed[b + i * 3 + 1] = w.y; _posed[b + i * 3 + 2] = w.z;
                }
            }
            return TearCheck.Measure(Mesh, _posed, floorY);
        }

        public void Dispose() { if (_baked != null) Object.Destroy(_baked); }
    }
}
