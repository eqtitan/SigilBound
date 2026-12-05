// Arena life in the game (Core/ArenaLife; owner, #118 "Build + Titan crater"): the layout's plants drawn with GPU instancing
// (one call per plant mesh and submesh, on instancing copies of the theme's ramp and glow materials; Editor/UrpSetup keeps
// the instancing variants in the build) and swayed by the wind (each clump tilts from its base, a slow gust over a quick
// flutter; no shader change, no texture), and the layout's small creatures on cheap loops: birds circling over the sides,
// butterflies fluttering over the fringe, crabs scuttling, frogs hopping, ember salamanders crawling. Lives under the scenery
// root, so it stops drawing when the scenery is hidden and goes with it. Devices without instancing get plain renderers
// (not static-batched) that sway the same way.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class ArenaLifeView : MonoBehaviour
    {
        sealed class Batch
        {
            public Mesh Mesh; public Vector3[] Pos; public Quaternion[] Rot; public Vector3[] Scale; public float[] Phase, Amp; public Matrix4x4[] M;
            public Transform[] Objects;   // the fallback's renderers
        }
        sealed class Critter { public CritterSpot S; public Transform T; public Transform[] Parts; }

        readonly List<Batch> _batches = new List<Batch>();
        readonly List<Critter> _critters = new List<Critter>();
        Material _ramp, _glow;
        public static bool Menu;   // set by Arena: the arena stands behind a menu (Home), not a battle
        bool _instanced;
        public static string Summary = "";
        static readonly Vector3 Wind = new Vector3(0.8f, 0, 0.6f).normalized;

        public static ArenaLifeView Build(Transform root, SceneLayout L, Material ramp, Material glow)
        {
            Summary = "";
            if (L == null || (L.Plants.Count == 0 && L.Critters.Count == 0) || ramp == null) return null;
            var v = new GameObject("ArenaLife").AddComponent<ArenaLifeView>();
            v.transform.SetParent(root, false);
            v._instanced = SystemInfo.supportsInstancing;
            if (v._instanced)
            {
                v._ramp = new Material(ramp) { name = "LifeRamp", enableInstancing = true };
                v._glow = glow != null ? new Material(glow) { name = "LifeGlow", enableInstancing = true } : v._ramp;
            }
            var groups = new Dictionary<string, List<PlantSpot>>();
            foreach (var p in L.Plants) { if (!groups.TryGetValue(p.Mesh, out var g)) groups[p.Mesh] = g = new List<PlantSpot>(); g.Add(p); }
            int tris = 0;
            foreach (var kv in groups)
            {
                var mesh = SceneryKit.Get(kv.Key);
                if (mesh == null) continue;
                int n = kv.Value.Count;
                var b = new Batch { Mesh = mesh, Pos = new Vector3[n], Rot = new Quaternion[n], Scale = new Vector3[n], Phase = new float[n], Amp = new float[n], M = new Matrix4x4[n] };
                bool tall = kv.Key.StartsWith("sea_grass") || kv.Key.StartsWith("reeds") || kv.Key.StartsWith("fern");
                for (int i = 0; i < n; i++)
                {
                    var s = kv.Value[i];
                    b.Pos[i] = new Vector3(s.X, s.Y, s.Z); b.Rot[i] = Quaternion.Euler(0, s.Yaw, 0); b.Scale[i] = Vector3.one * s.Scale;
                    b.Phase[i] = s.X * 0.37f + s.Z * 0.23f; b.Amp[i] = tall ? 7f : 4f;
                    b.M[i] = Matrix4x4.TRS(b.Pos[i], b.Rot[i], b.Scale[i]);
                }
                if (!v._instanced)
                {
                    b.Objects = new Transform[n];
                    for (int i = 0; i < n; i++)
                    {
                        var go = SceneryKit.PlaceMesh(v.transform, mesh, kv.Key, b.Pos[i], kv.Value[i].Scale, kv.Value[i].Yaw, ramp);
                        var mr = go.GetComponent<MeshRenderer>();
                        if (mesh.subMeshCount > 1 && glow != null) mr.sharedMaterials = new[] { ramp, glow };
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        go.AddComponent<SceneryMoves>();   // not static-batched: it sways
                        b.Objects[i] = go.transform;
                    }
                }
                tris += SceneMeshes.Box(kv.Key).Tris * n;
                v._batches.Add(b);
            }
            foreach (var c in L.Critters)
            {
                // behind the menus the team is posed close to the camera: birds read as chevrons beside their heads (Bugs and gaps sweep)
                if (Menu && (c.Kind == CritterKind.Gull || c.Kind == CritterKind.Hawk)) continue;
                v._critters.Add(MakeCritter(v.transform, c));
            }
            Summary = $"plants {L.Plants.Count} ({tris} tris, {v._batches.Count} kinds, {(v._instanced ? "instanced" : "renderers")}), critters {L.Critters.Count}";
            return v;
        }

        void LateUpdate()
        {
            float t = Time.time;
            foreach (var b in _batches)
            {
                for (int i = 0; i < b.Pos.Length; i++)
                {
                    // a slow gust rolling across the field and a quick flutter, tilting the clump from its base
                    float gust = 0.6f + 0.4f * Mathf.Sin(t * 0.45f + b.Phase[i] * 0.3f);
                    float a = b.Amp[i] * gust * (0.65f * Mathf.Sin(t * 1.7f + b.Phase[i]) + 0.35f * Mathf.Sin(t * 4.3f + b.Phase[i] * 2.1f) + 0.4f);
                    var sway = Quaternion.AngleAxis(a, Vector3.Cross(Vector3.up, Wind));
                    if (b.Objects != null) { if (b.Objects[i]) b.Objects[i].localRotation = sway * b.Rot[i]; }
                    else b.M[i] = Matrix4x4.TRS(b.Pos[i], sway * b.Rot[i], b.Scale[i]);
                }
                if (b.Objects != null) continue;
                var world = transform.localToWorldMatrix;
                var rp = new RenderParams(_ramp) { worldBounds = new Bounds(transform.position, Vector3.one * 120), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true, layer = gameObject.layer };
                if (world != Matrix4x4.identity) for (int i = 0; i < b.M.Length; i++) b.M[i] = world * b.M[i];
                Graphics.RenderMeshInstanced(rp, b.Mesh, 0, b.M);
                if (b.Mesh.subMeshCount > 1) { rp.material = _glow; Graphics.RenderMeshInstanced(rp, b.Mesh, 1, b.M); }
            }
            foreach (var c in _critters) Animate(c, t);
        }

        // ---------- creatures ----------
        static Mesh _ico, _wing;
        static Mesh Ico()
        {
            if (_ico != null) return _ico;
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var v = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
            for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
            var t = new[] { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
            _ico = new Mesh { name = "CritterBody", vertices = v, triangles = t }; _ico.RecalculateNormals();
            return _ico;
        }
        static Mesh Wing()
        {
            if (_wing != null) return _wing;
            // Two sided with its own vertices per side: shared vertices made RecalculateNormals average the faces to zero, and
            // the wings rendered pure black under any light or fog (build 47498048917, the Stormcrown fog).
            var p = new[] { new Vector3(0, 0, 0.3f), new Vector3(1, 0, 0.1f), new Vector3(0.9f, 0, -0.25f), new Vector3(0, 0, -0.35f) };
            var v = new[] { p[0], p[1], p[2], p[3], p[0], p[1], p[2], p[3] };
            _wing = new Mesh { name = "CritterWing", vertices = v, triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6 } }; _wing.RecalculateNormals();
            return _wing;
        }
        static Transform Part(Transform parent, Mesh mesh, Material m, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject("part"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.localPosition = pos; go.transform.localScale = scale;
            return go.transform;
        }
        static Critter MakeCritter(Transform root, CritterSpot s)
        {
            var go = new GameObject("Critter_" + s.Kind); go.transform.SetParent(root, false);
            go.AddComponent<SceneryMoves>();
            var c = new Critter { S = s, T = go.transform };
            switch (s.Kind)
            {
                case CritterKind.Gull:
                case CritterKind.Hawk:
                {
                    var m = Materials.Lit(s.Kind == CritterKind.Gull ? new Color(0.9f, 0.9f, 0.88f) : new Color(0.56f, 0.45f, 0.33f), 0, 0.1f);   // a tawny hawk: the dark brown read as black specks in the Stormcrown fog (build 47486805770)
                    float k = s.Kind == CritterKind.Gull ? 1f : 1.6f;
                    Part(go.transform, Ico(), m, Vector3.zero, new Vector3(0.09f, 0.08f, 0.26f) * k);
                    var wm = s.Kind == CritterKind.Gull ? Materials.Lit(new Color(0.62f, 0.66f, 0.7f), 0, 0.1f) : m;   // grey-backed gull wings (white read as a flat paper cross)
                    c.Parts = new[] { Part(go.transform, Wing(), wm, new Vector3(0.05f, 0, 0) * k, new Vector3(0.5f, 1, 0.45f) * k), Part(go.transform, Wing(), wm, new Vector3(-0.05f, 0, 0) * k, new Vector3(-0.5f, 1, 0.45f) * k) };
                    break;
                }
                case CritterKind.Butterfly:
                {
                    var m = Materials.Glow(new Color(0.5f, 0.66f, 1f), new Color(0.35f, 0.5f, 1f), 0.4f);
                    Part(go.transform, Ico(), Materials.Lit(new Color(0.15f, 0.12f, 0.1f)), Vector3.zero, new Vector3(0.012f, 0.012f, 0.05f));
                    c.Parts = new[] { Part(go.transform, Wing(), m, Vector3.zero, new Vector3(0.09f, 1, 0.1f)), Part(go.transform, Wing(), m, Vector3.zero, new Vector3(-0.09f, 1, 0.1f)) };
                    break;
                }
                case CritterKind.Crab:
                {
                    // a crab you can tell from a leaf: a darker shell, two raised claws on arms, three legs a side
                    var m = Materials.Lit(new Color(0.78f, 0.32f, 0.16f), 0, 0.3f); var shell = Materials.Lit(new Color(0.5f, 0.17f, 0.08f), 0, 0.35f);
                    Part(go.transform, Ico(), shell, new Vector3(0, 0.06f, 0), new Vector3(0.13f, 0.05f, 0.1f));
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        Part(go.transform, Ico(), m, new Vector3(0.09f * sd, 0.09f, 0.1f), new Vector3(0.025f, 0.05f, 0.025f));       // arm
                        Part(go.transform, Ico(), m, new Vector3(0.1f * sd, 0.14f, 0.12f), new Vector3(0.045f, 0.035f, 0.03f));      // claw
                        for (int l = 0; l < 3; l++) Part(go.transform, Ico(), m, new Vector3(0.15f * sd, 0.03f, -0.04f + l * 0.045f), new Vector3(0.06f, 0.01f, 0.01f));   // legs
                    }
                    break;
                }
                case CritterKind.Frog:
                {
                    var m = Materials.Lit(new Color(0.42f, 0.6f, 0.2f), 0, 0.35f);   // a mid frog green: dark vanished on the fens floor, bright yellow-green read as a glowing pickup (reviewers)
                    Part(go.transform, Ico(), m, new Vector3(0, 0.05f, 0), new Vector3(0.07f, 0.05f, 0.09f));
                    Part(go.transform, Ico(), Materials.Lit(new Color(0.85f, 0.75f, 0.2f)), new Vector3(0.035f, 0.09f, 0.05f), Vector3.one * 0.018f);
                    Part(go.transform, Ico(), Materials.Lit(new Color(0.85f, 0.75f, 0.2f)), new Vector3(-0.035f, 0.09f, 0.05f), Vector3.one * 0.018f);
                    break;
                }
                case CritterKind.Salamander:
                {
                    // a dark red-brown body with ember spots at the tail (an all-glowing chain read as beads, reviewer)
                    var m = Materials.Lit(new Color(0.32f, 0.1f, 0.05f), 0, 0.4f); var tip = Materials.Glow(new Color(0.5f, 0.15f, 0.05f), new Color(1f, 0.45f, 0.12f), 0.7f);
                    c.Parts = new Transform[6];
                    for (int i = 0; i < 6; i++) c.Parts[i] = Part(root, Ico(), i >= 4 ? tip : m, Vector3.zero, Vector3.one * (0.045f - i * 0.006f) * (i == 0 ? 1.2f : 1f));
                    foreach (var p in c.Parts) p.gameObject.AddComponent<SceneryMoves>();
                    break;
                }
            }
            // Readable at phone size (reviewer, build 47508590953: at life size the creatures were a few pixels and none could be found)
            float size = ArenaLife.SizeOf(s.Kind);
            if (s.Kind != CritterKind.Salamander) go.transform.localScale = Vector3.one * size;
            else foreach (var p in c.Parts) p.localScale *= size;
            Animate(c, 0);
            return c;
        }

        static void Animate(Critter c, float t)
        {
            var s = c.S; var centre = new Vector3(s.X, s.Y, s.Z); float ph = s.Phase;
            switch (s.Kind)
            {
                case CritterKind.Gull:
                case CritterKind.Hawk:
                {
                    float speed = s.Kind == CritterKind.Gull ? 1.6f : 1.1f, a = (t * speed) / s.Range + ph, dir = ph % 2 < 1 ? 1 : -1;
                    var p = centre + new Vector3(Mathf.Cos(a * dir), 0, Mathf.Sin(a * dir)) * s.Range + Vector3.up * 0.25f * Mathf.Sin(t * 0.8f + ph);
                    var tangent = new Vector3(-Mathf.Sin(a * dir), 0, Mathf.Cos(a * dir)) * dir;
                    c.T.localPosition = p; c.T.localRotation = Quaternion.LookRotation(tangent) * Quaternion.Euler(0, 0, -18f * dir);
                    // glide, then a few beats
                    float beat = Mathf.Sin(t * 0.5f + ph) > 0.55f ? 1f : 0.15f, flap = 28f * beat * Mathf.Sin(t * 9f + ph);
                    c.Parts[0].localRotation = Quaternion.Euler(0, 0, flap); c.Parts[1].localRotation = Quaternion.Euler(0, 0, -flap);
                    break;
                }
                case CritterKind.Butterfly:
                {
                    var p = centre + new Vector3(Mathf.Sin(t * 0.9f + ph) * s.Range, 0.15f * Mathf.Sin(t * 2.3f + ph), Mathf.Cos(t * 0.7f + ph * 1.3f) * s.Range);
                    var v = new Vector3(Mathf.Cos(t * 0.9f + ph) * 0.9f, 0, -Mathf.Sin(t * 0.7f + ph * 1.3f) * 0.7f);
                    c.T.localPosition = p; if (v.sqrMagnitude > 1e-4f) c.T.localRotation = Quaternion.LookRotation(v);
                    float flap = 55f * Mathf.Sin(t * 22f + ph);
                    c.Parts[0].localRotation = Quaternion.Euler(0, 0, flap); c.Parts[1].localRotation = Quaternion.Euler(0, 0, -flap);
                    break;
                }
                case CritterKind.Crab:
                {
                    // a dash sideways, a pause, a dash back
                    float u = Mathf.Repeat(t * 0.25f + ph, 1f), side = u < 0.2f ? Mathf.SmoothStep(0, 1, u / 0.2f) : u < 0.5f ? 1 : u < 0.7f ? 1 - Mathf.SmoothStep(0, 1, (u - 0.5f) / 0.2f) : 0;
                    var rot = Quaternion.Euler(0, ph * 57f, 0);
                    c.T.localPosition = centre + rot * Vector3.right * (side - 0.5f) * s.Range * 2; c.T.localRotation = rot;
                    break;
                }
                case CritterKind.Frog:
                {
                    // sits, then hops to the next spot round a small circle
                    float cyc = (t + ph) / 3.2f; int k = Mathf.FloorToInt(cyc); float u = cyc - k;
                    float a0 = k * 1.3f, a1 = (k + 1) * 1.3f, h = u > 0.82f ? (u - 0.82f) / 0.18f : 0;
                    float a = Mathf.Lerp(a0, a1, h);
                    var p = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * s.Range + Vector3.up * Mathf.Sin(h * Mathf.PI) * 0.18f;
                    c.T.localPosition = p; c.T.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a1), 0, Mathf.Cos(a1)));
                    break;
                }
                case CritterKind.Salamander:
                {
                    for (int i = 0; i < c.Parts.Length; i++)
                    {
                        float a = t * 0.35f / Mathf.Max(0.2f, s.Range) + ph - i * 0.3f;   // the segments spaced for the larger body
                        var p = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (s.Range + 0.06f * Mathf.Sin(t * 6f - i * 1.1f)) + Vector3.up * 0.07f;
                        c.Parts[i].localPosition = p;
                    }
                    c.T.localPosition = centre;
                    break;
                }
            }
        }
    }
}
