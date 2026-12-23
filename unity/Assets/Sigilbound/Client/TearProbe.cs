// The smoke tour's tear detector on a live hero (PLAN step 136, Core/Rig/TearCheck.cs): every skinned mesh of the figure
// is baked as it is drawn (after RigExtras, springs and the ground clamp) and measured against its bind pose. Screenshot
// tours only: one bake per frozen frame, nothing runs in a battle.
using System.Collections.Generic;
using Sigilbound.Core;
using UnityEngine;
using UnityEngine.Rendering;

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
        public int SpringVerts { get; private set; }

        // heroId: the hero measured; only its own PropDrop.Accessories bones are masked (none for any other hero)
        public static TearProbe Of(Transform root, float heroHeight, string heroId = null)
        {
            var p = new TearProbe();
            var bindMesh = new List<float>(); var bindWorld = new List<float>(); var tris = new List<int>(); var spring = new List<bool>(); var moved = new List<bool>();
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
                spring.AddRange(SpringVertices(m, r.bones));
                moved.AddRange(BoneVertices(m, r.bones, n => PropDrop.MovedBy(heroId, n)));
                // the unit: the Head bone's bind height in mesh space (the game sizes heroes by it), in world metres
                if (headY <= 0f)
                {
                    var bones = r.bones; var bp = m.bindposes;
                    for (int i = 0; i < bones.Length && i < bp.Length; i++)
                        if (bones[i] != null && bones[i].name == "Head") { headY = bp[i].inverse.GetColumn(3).y; scaleY = Mathf.Abs(r.transform.lossyScale.y); break; }
                }
            }
            if (p._smr.Count == 0) return null;
            bool head = headY > 0.3f;
            float meshUnit = head ? headY / 1.6f : 1.6f / 1.6f;
            float unit = head ? meshUnit * scaleY : Mathf.Max(0.1f, heroHeight / 2.3f * 1.85f / 1.6f);
            foreach (var s in spring) if (s) p.SpringVerts++;
            p.Mesh = TearCheck.Prepare(bindMesh.ToArray(), bindWorld.ToArray(), tris.ToArray(), unit, meshUnit, spring.ToArray(), moved.ToArray());
            p._posed = new float[bindMesh.Count];
            return p;
        }

        // Vertices whose strongest bone is a spring chain bone (sb_*). glTFast keeps skin weights as vertex data, not
        // BoneWeight1 (L073), so the BlendIndices/BlendWeight streams are read directly.
        static bool[] SpringVertices(Mesh m, Transform[] bones) => BoneVertices(m, bones, n => n.StartsWith("sb_", System.StringComparison.Ordinal));
        // Vertices whose strongest bone's name passes pick (spring chains; the accessory bones PropDrop moves).
        static bool[] BoneVertices(Mesh m, Transform[] bones, System.Func<string, bool> pick)
        {
            var res = new bool[m.vertexCount];
            var isSpring = new bool[bones.Length]; bool any = false;
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && pick(bones[i].name)) { isSpring[i] = true; any = true; }
            if (!any || !m.HasVertexAttribute(VertexAttribute.BlendIndices) || !m.HasVertexAttribute(VertexAttribute.BlendWeight)) return res;
            using (var data = UnityEngine.Mesh.AcquireReadOnlyMeshData(m))
            {
                var d = data[0];
                int si = m.GetVertexAttributeStream(VertexAttribute.BlendIndices), oi = m.GetVertexAttributeOffset(VertexAttribute.BlendIndices), ni = m.GetVertexAttributeDimension(VertexAttribute.BlendIndices);
                int sw = m.GetVertexAttributeStream(VertexAttribute.BlendWeight), ow = m.GetVertexAttributeOffset(VertexAttribute.BlendWeight), nw = m.GetVertexAttributeDimension(VertexAttribute.BlendWeight);
                var fi = m.GetVertexAttributeFormat(VertexAttribute.BlendIndices); var fw = m.GetVertexAttributeFormat(VertexAttribute.BlendWeight);
                var bi = d.GetVertexData<byte>(si); var bw = d.GetVertexData<byte>(sw);
                int stI = m.GetVertexBufferStride(si), stW = m.GetVertexBufferStride(sw);
                int n = Mathf.Min(ni, nw);
                for (int v = 0; v < res.Length; v++)
                {
                    float best = -1f; int bone = -1;
                    for (int k = 0; k < n; k++)
                    {
                        float w = Read(bw, v * stW + ow, k, fw); if (w <= best) continue;
                        best = w; bone = (int)Read(bi, v * stI + oi, k, fi);
                    }
                    res[v] = bone >= 0 && bone < isSpring.Length && isSpring[bone];
                }
            }
            return res;
        }

        // Each vertex's strongest bone (an index into the renderer's bones; -1 without skin streams): the test-build debug
        // view's bone colours (App.DebugViews, L423).
        internal static int[] DominantBones(Mesh m)
        {
            var res = new int[m.vertexCount];
            for (int v = 0; v < res.Length; v++) res[v] = -1;
            if (!m.HasVertexAttribute(VertexAttribute.BlendIndices) || !m.HasVertexAttribute(VertexAttribute.BlendWeight)) return res;
            using (var data = UnityEngine.Mesh.AcquireReadOnlyMeshData(m))
            {
                var d = data[0];
                int si = m.GetVertexAttributeStream(VertexAttribute.BlendIndices), oi = m.GetVertexAttributeOffset(VertexAttribute.BlendIndices), ni = m.GetVertexAttributeDimension(VertexAttribute.BlendIndices);
                int sw = m.GetVertexAttributeStream(VertexAttribute.BlendWeight), ow = m.GetVertexAttributeOffset(VertexAttribute.BlendWeight), nw = m.GetVertexAttributeDimension(VertexAttribute.BlendWeight);
                var fi = m.GetVertexAttributeFormat(VertexAttribute.BlendIndices); var fw = m.GetVertexAttributeFormat(VertexAttribute.BlendWeight);
                var bi = d.GetVertexData<byte>(si); var bw = d.GetVertexData<byte>(sw);
                int stI = m.GetVertexBufferStride(si), stW = m.GetVertexBufferStride(sw), n = Mathf.Min(ni, nw);
                for (int v = 0; v < res.Length; v++)
                {
                    float best = -1f;
                    for (int k = 0; k < n; k++) { float w = Read(bw, v * stW + ow, k, fw); if (w > best) { best = w; res[v] = (int)Read(bi, v * stI + oi, k, fi); } }
                }
            }
            return res;
        }

        static float Read(Unity.Collections.NativeArray<byte> a, int at, int k, VertexAttributeFormat f)
        {
            switch (f)
            {
                case VertexAttributeFormat.UInt8: case VertexAttributeFormat.SInt8: return a[at + k];
                case VertexAttributeFormat.UNorm8: return a[at + k] / 255f;
                case VertexAttributeFormat.UInt16: case VertexAttributeFormat.SInt16: return a[at + k * 2] | (a[at + k * 2 + 1] << 8);
                case VertexAttributeFormat.UNorm16: return (a[at + k * 2] | (a[at + k * 2 + 1] << 8)) / 65535f;
                case VertexAttributeFormat.Float16: return Mathf.HalfToFloat((ushort)(a[at + k * 2] | (a[at + k * 2 + 1] << 8)));
                case VertexAttributeFormat.UInt32: case VertexAttributeFormat.SInt32:
                    return a[at + k * 4] | (a[at + k * 4 + 1] << 8) | (a[at + k * 4 + 2] << 16) | (a[at + k * 4 + 3] << 24);
                default:
                    return System.BitConverter.ToSingle(new[] { a[at + k * 4], a[at + k * 4 + 1], a[at + k * 4 + 2], a[at + k * 4 + 3] }, 0);
            }
        }

        // the frame as drawn: call at the end of the frame (after LateUpdate: RigExtras, springs, ground clamp)
        public TearFrame Measure(float floorY, bool lying = false)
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
            return TearCheck.Measure(Mesh, _posed, floorY, lying);
        }

        public void Dispose() { if (_baked != null) Object.Destroy(_baked); }
    }
}
