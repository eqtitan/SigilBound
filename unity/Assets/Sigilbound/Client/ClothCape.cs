// TEST BRANCH ONLY (claude/cape-cloth-test, never merge; owner 2026-12-13 "Test Unity Cloth on one hero"): the cape sheet on
// Unity Cloth instead of the spring chains, adapted from the owner's CapeMaterialPreset + CapePhysicsController (Heavy Wool).
// - the sheet's outer face is copied into its own skinned mesh with a Cloth component (two-sided by a reversed copy of its
//   triangles), skinned to spine_03 only; the spring sheet is hidden by scaling its chain roots to zero (the collar strip
//   stays, on spine_03)
// - the collar strip (100% on the Cape_Clasp bone, spine_03) has max distance 0: pinned, rigid at the clasp
// - body capsules: the hero's BodyPhysics colliders (physics standard)
// - motion from the unit's own movement (position delta, smoothed); no world wind; drag capped at maxHorizontalPull; lift;
//   flutter as randomAcceleration; a jump of more than 0.5 m in a frame clears the cloth's motion (the springs' CarryLimit)
// - cost: the Cloth profiler markers this player has, averaged (Report), and settle: the largest vertex speed (cm/s)
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed class ClothCape : MonoBehaviour
    {
        public static readonly HashSet<string> On = new HashSet<string>();   // hero ids loaded with a cloth cape (the clip tour sets it)
        public static readonly HashSet<string> Readable = new HashSet<string> { "leofric" };   // keep the mesh's CPU copy (cloth is built from it)

        // the owner's Heavy Wool preset
        const float Stretch = 0.85f, Bend = 0.45f, Damp = 0.30f, Friction = 0.55f, WorldVel = 0.25f, WorldAcc = 0.22f;
        const float SprintDrag = 0.70f, MaxPull = 6.5f, LiftScale = 0.09f, FlutterMul = 0.15f;
        static readonly Vector3 BaseFlutter = new Vector3(0.8f, 0.4f, 0.8f);

        public Cloth Cloth { get; private set; }
        public int Vertices { get; private set; }
        Vector3 _last, _vel; bool _has;
        Vector3[] _prevV; float _speed; readonly Queue<float> _speeds = new Queue<float>();
        readonly List<(string name, ProfilerRecorder rec)> _recs = new List<(string, ProfilerRecorder)>();

        public static bool Try(Transform holder, string id, BodyPhysics body)
        {
            if (!On.Contains(id)) return false;
            var smr = holder.GetComponentInChildren<SkinnedMeshRenderer>(); if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) return false;
            var c = smr.gameObject.AddComponent<ClothCape>();
            if (!c.Build(smr, body)) { Destroy(c); return false; }
            return true;
        }

        bool Build(SkinnedMeshRenderer smr, BodyPhysics body)
        {
            var mesh = smr.sharedMesh; var bones = smr.bones;
            var isSheet = bones.Select(b => b != null && b.name.StartsWith("sb_2")).ToArray();
            var bw = mesh.boneWeights; var tris = mesh.triangles; var pos = mesh.vertices;
            int n = pos.Length;
            var chainW = new float[n];
            for (int i = 0; i < n; i++) { var w = bw[i]; chainW[i] = (isSheet[w.boneIndex0] ? w.weight0 : 0) + (isSheet[w.boneIndex1] ? w.weight1 : 0) + (isSheet[w.boneIndex2] ? w.weight2 : 0) + (isSheet[w.boneIndex3] ? w.weight3 : 0); }
            // connected pieces (shared vertex indices); the sheet's two faces are the pieces that carry chain weights
            var par = Enumerable.Range(0, n).ToArray();
            int F(int x) { while (par[x] != x) x = par[x] = par[par[x]]; return x; }
            for (int t = 0; t < tris.Length; t += 3) { int a = F(tris[t]), b = F(tris[t + 1]), d = F(tris[t + 2]); par[b] = a; par[d] = a; }
            var faces = new Dictionary<int, (double z, int cnt)>();
            for (int i = 0; i < n; i++) if (chainW[i] > 0.5f) { int r = F(i); faces.TryGetValue(r, out var s); faces[r] = (s.z + pos[i].z, s.cnt + 1); }
            if (faces.Count == 0) return false;
            int outer = faces.OrderBy(kv => kv.Value.z / kv.Value.cnt).First().Key;   // glTF back is -z: the face furthest back
            var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>(); var nbw = new List<BoneWeight>(); var nt = new List<int>();
            var norms = mesh.normals; var uvs = mesh.uv;
            for (int t = 0; t < tris.Length; t += 3)
            {
                if (F(tris[t]) != outer) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = tris[t + k];
                    if (!map.TryGetValue(v, out int m)) { m = map[v] = nv.Count; nv.Add(pos[v]); nn.Add(norms[v]); nuv.Add(uvs[v]); nbw.Add(bw[v]); }
                    nt.Add(m);
                }
            }
            int nTri = nt.Count; for (int t = 0; t < nTri; t += 3) { nt.Add(nt[t]); nt.Add(nt[t + 2]); nt.Add(nt[t + 1]); }   // the back side
            // the cloth copy is skinned to the clasp's bone only (spine_03): the spring chains it came from are scaled to nothing
            // below to hide the spring sheet, and skinning the cloth to them collapsed its anchors (build 49214728705: the cape
            // vanished into a white glare and its vertices ran at 155 m/s)
            int anchor = System.Array.FindIndex(bones, b => b != null && b.name == "spine_03"); if (anchor < 0) return false;
            var clothBw = nbw.Select(_ => new BoneWeight { boneIndex0 = anchor, weight0 = 1f }).ToArray();
            var cm = new Mesh { name = "ClothCape" }; cm.SetVertices(nv); cm.SetNormals(nn); cm.SetUVs(0, nuv); cm.boneWeights = clothBw; cm.bindposes = mesh.bindposes; cm.SetTriangles(nt, 0); cm.RecalculateBounds();
            var go = new GameObject("ClothCape"); go.transform.SetParent(smr.transform.parent, false);
            go.transform.localPosition = smr.transform.localPosition; go.transform.localRotation = smr.transform.localRotation; go.transform.localScale = smr.transform.localScale;
            var r2 = go.AddComponent<SkinnedMeshRenderer>(); r2.bones = bones; r2.rootBone = smr.rootBone; r2.sharedMaterials = new[] { smr.sharedMaterials[0] }; r2.sharedMesh = cm; r2.updateWhenOffscreen = true;
            // hide the spring sheet: its chain roots scaled to nothing
            foreach (var b in bones) if (b != null && b.name.StartsWith("sb_2") && b.name.EndsWith("_0")) b.localScale = Vector3.zero;
            var cl = go.AddComponent<Cloth>();
            cl.stretchingStiffness = Stretch; cl.bendingStiffness = Bend; cl.damping = Damp; cl.friction = Friction;
            cl.worldVelocityScale = WorldVel; cl.worldAccelerationScale = WorldAcc; cl.useGravity = true;
            var co = cl.coefficients;   // cloth vertices (welded): pinned where the source vertex sits on the body (the collar strip)
            var cv = cl.vertices;
            for (int i = 0; i < co.Length; i++)
            {
                int near = 0; float best = float.MaxValue;
                for (int j = 0; j < nv.Count; j++) { float d = (nv[j] - cv[i]).sqrMagnitude; if (d < best) { best = d; near = j; } if (d < 1e-10f) break; }
                var w = nbw[near]; float cw = (isSheet[w.boneIndex0] ? w.weight0 : 0) + (isSheet[w.boneIndex1] ? w.weight1 : 0) + (isSheet[w.boneIndex2] ? w.weight2 : 0) + (isSheet[w.boneIndex3] ? w.weight3 : 0);
                co[i].maxDistance = cw < 0.01f ? 0f : 1.2f; co[i].collisionSphereDistance = float.MaxValue;
            }
            cl.coefficients = co;
            if (body != null) cl.capsuleColliders = body.Bodies.Where(b => b.Collider != null).Select(b => b.Collider).ToArray();
            Cloth = cl; Vertices = co.Length;
            // cost: every Cloth marker this player can record
            var hs = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(hs);
            foreach (var h in hs)
            {
                var d = ProfilerRecorderHandle.GetDescription(h);
                if (d.Name.IndexOf("Cloth", System.StringComparison.OrdinalIgnoreCase) >= 0) _recs.Add((d.Name, ProfilerRecorder.StartNew(d.Category, d.Name, 120)));
            }
            return true;
        }

        void LateUpdate()
        {
            if (Cloth == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var p = transform.position;
            if (_has && (p - _last).magnitude > 0.5f) { Cloth.ClearTransformMotion(); _vel = Vector3.zero; }
            else if (_has) { var v = p - _last; v.y = 0f; _vel = Vector3.Lerp(_vel, v / dt, dt * 8f); }
            _last = p; _has = true;
            float sp = _vel.magnitude;
            var drag = Vector3.ClampMagnitude(-_vel * SprintDrag, MaxPull);
            var lift = Vector3.up * Mathf.Min(sp * LiftScale, 1.5f);
            Cloth.externalAcceleration = drag + lift;   // no world wind in battle
            Cloth.randomAcceleration = BaseFlutter * (1f + sp * FlutterMul);
            // settle: the largest cloth vertex speed relative to the hero (cm/s), over the last half second
            var cv = Cloth.vertices; float mx = 0f;
            if (_prevV != null && _prevV.Length == cv.Length) for (int i = 0; i < cv.Length; i++) mx = Mathf.Max(mx, (cv[i] - _prevV[i]).magnitude);
            _prevV = cv; _speed = mx / dt * 100f;
            _speeds.Enqueue(_speed); while (_speeds.Count > 30) _speeds.Dequeue();
        }

        public float SettleCmS => _speeds.Count == 0 ? -1f : _speeds.Max();

        public string Report()
        {
            var parts = new List<string> { $"verts={Vertices}", $"settle={SettleCmS:0.0}cm/s" };
            foreach (var (name, rec) in _recs)
            {
                if (!rec.Valid || rec.Count == 0) continue;
                double s = 0; int k = rec.Count; for (int i = 0; i < k; i++) s += rec.GetSample(i).Value;
                parts.Add($"{name.Replace(' ', '_')}={s / k / 1e6:0.000}ms");
            }
            if (_recs.Count == 0) parts.Add("markers=none");
            return string.Join(" ", parts);
        }

        void OnDestroy() { foreach (var (_, rec) in _recs) rec.Dispose(); }
    }
}
