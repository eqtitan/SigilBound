// The scenery prop kit: meshes made procedurally in Blender (Tools~/scenery/make_props.py) with
// baked ambient occlusion and a painterly shade term, stored compactly in Resources/Scenery/props.bytes.
// Each vertex carries (shade, material row) as its UV, so one per-theme ramp texture
// (SceneryPaint.Ramp) paints every prop; submesh 1, where present, is the glowing part.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class SceneryKit
    {
        // Material rows (make_props.py).
        public const int Bark = 0, LeafA = 1, LeafB = 2, LeafC = 3, Rock = 4, Moss = 5, Wood = 6, Stone = 7, Cloth = 8, Metal = 9, Cap = 10, Stem = 11, Reed = 12, Earth = 13, Trim = 14, Coal = 15;

        static Dictionary<string, Mesh> _meshes;
        static bool _tried;

        public static bool Ready { get { Load(); return _meshes != null && _meshes.Count > 0; } }

        public static Mesh Get(string name)
        {
            Load();
            if (_meshes != null && _meshes.TryGetValue(name, out var m)) return m;
            foreach (var pack in _packs.Values) if (pack != null && pack.TryGetValue(name, out m)) return m;
            return null;
        }

        // ---- leaf cards (Core/Foliage): a prop's leafy mesh, made the first time it is placed; null when it has no leaves ----
        static readonly Dictionary<string, Mesh> _leafy = new Dictionary<string, Mesh>();
        public static Mesh Leafy(string name)
        {
            if (_leafy.TryGetValue(name, out var done)) return done;
            var src = Get(name); if (src == null) return null;
            var v = src.vertices; var n = src.normals; var uv = src.uv;
            var a = new PropArrays { Pos = new float[v.Length * 3], Nrm = new float[v.Length * 3], Shade = new float[v.Length], Row = new byte[v.Length], Idx = src.GetTriangles(0) };
            for (int i = 0; i < v.Length; i++)
            {
                a.Pos[i * 3] = v[i].x; a.Pos[i * 3 + 1] = v[i].y; a.Pos[i * 3 + 2] = v[i].z; a.Nrm[i * 3] = n[i].x; a.Nrm[i * 3 + 1] = n[i].y; a.Nrm[i * 3 + 2] = n[i].z;
                a.Shade[i] = uv[i].x; a.Row[i] = (byte)(uv[i].y * SceneryPaint.Rows);
            }
            var o = Foliage.Leafy(name, a);
            if (o == null) return _leafy[name] = null;
            // the glowing part (submesh 1) keeps its own vertices behind the leaves
            int no = o.Vertices, extra = src.subMeshCount > 1 ? v.Length : 0;
            var pv = new Vector3[no + extra]; var pn = new Vector3[pv.Length]; var pu = new Vector2[pv.Length]; var card = new List<Vector4>(pv.Length);
            for (int i = 0; i < no; i++)
            {
                pv[i] = new Vector3(o.Pos[i * 3], o.Pos[i * 3 + 1], o.Pos[i * 3 + 2]); pn[i] = new Vector3(o.Nrm[i * 3], o.Nrm[i * 3 + 1], o.Nrm[i * 3 + 2]);
                pu[i] = new Vector2(o.Shade[i], (o.Row[i] + 0.5f) / SceneryPaint.Rows); card.Add(new Vector4(o.Card[i * 4], o.Card[i * 4 + 1], o.Card[i * 4 + 2], o.Card[i * 4 + 3]));
            }
            for (int i = 0; i < extra; i++) { pv[no + i] = v[i]; pn[no + i] = n[i]; pu[no + i] = uv[i]; card.Add(Vector4.zero); }
            var mesh = new Mesh { name = name, vertices = pv, normals = pn, uv = pu, subMeshCount = src.subMeshCount };
            mesh.SetUVs(1, card); mesh.SetTriangles(o.Idx, 0, false);
            for (int s = 1; s < src.subMeshCount; s++) { var t = src.GetTriangles(s); for (int i = 0; i < t.Length; i++) t[i] += no; mesh.SetTriangles(t, s, false); }
            // The kit mesh's box, not the leaves': the battle camera hides a prop by its box (Arena.HideBetween), and a few
            // overhanging leaves made it hide whole trees that main keeps (third real build, stage 2-6).
            mesh.bounds = src.bounds;
            return _leafy[name] = mesh;
        }

        // The story packs (Resources/Scenery/story_act1.bytes, story_act2.bytes: the campaign stops' set-pieces,
        // Tools~/scenery/make_landmarks.py), loaded the first time a chapter of that act is built.
        static readonly Dictionary<string, Dictionary<string, Mesh>> _packs = new Dictionary<string, Dictionary<string, Mesh>>();
        public static void EnsurePack(string pack)
        {
            if (_packs.ContainsKey(pack)) return;
            _packs[pack] = null;
            var ta = Resources.Load<TextAsset>("Scenery/" + pack);
            if (ta == null) { Debug.LogWarning($"[scenery] Resources/Scenery/{pack}.bytes missing"); return; }
            try { _packs[pack] = Parse(ta.bytes); }
            catch (System.Exception e) { Debug.LogWarning($"[scenery] {pack} failed to load: " + e.Message); }
            Resources.UnloadAsset(ta);
        }

        static void Load()
        {
            if (_tried) return;
            _tried = true;
            var ta = Resources.Load<TextAsset>("Scenery/props");
            if (ta == null) { Debug.LogWarning("[scenery] Resources/Scenery/props.bytes missing; using the simple props"); return; }
            try { _meshes = Parse(ta.bytes); }
            catch (System.Exception e) { Debug.LogWarning("[scenery] prop kit failed to load: " + e.Message); _meshes = null; }
            Resources.UnloadAsset(ta);
        }

        public static Dictionary<string, Mesh> Parse(byte[] bytes)
        {
            var d = new Dictionary<string, Mesh>();
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "SBP1") throw new IOException("bad header");
            int count = br.ReadInt32();
            for (int m = 0; m < count; m++)
            {
                string name = new string(br.ReadChars(br.ReadByte()));
                int vc = br.ReadInt32(); int subs = br.ReadByte();
                var ic = new int[subs]; for (int s = 0; s < subs; s++) ic[s] = br.ReadInt32();
                var lo = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var sz = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
                var pos = new Vector3[vc]; var nrm = new Vector3[vc]; var uv = new Vector2[vc];
                for (int i = 0; i < vc; i++)
                {
                    float qx = (br.ReadInt16() + 32768) / 65535f, qy = (br.ReadInt16() + 32768) / 65535f, qz = (br.ReadInt16() + 32768) / 65535f;
                    pos[i] = new Vector3(lo.x + qx * sz.x, lo.y + qy * sz.y, lo.z + qz * sz.z);
                    nrm[i] = new Vector3(br.ReadSByte(), br.ReadSByte(), br.ReadSByte()).normalized;
                    float shade = br.ReadByte() / 255f; int row = br.ReadByte();
                    uv[i] = new Vector2(shade, (row + 0.5f) / SceneryPaint.Rows);
                }
                var mesh = new Mesh { name = name };
                mesh.vertices = pos; mesh.normals = nrm; mesh.uv = uv;
                mesh.subMeshCount = subs;
                for (int s = 0; s < subs; s++)
                {
                    var idx = new int[ic[s]];
                    for (int i = 0; i < idx.Length; i++) idx[i] = br.ReadUInt16();
                    mesh.SetTriangles(idx, s, false);
                }
                mesh.RecalculateBounds();
                d[name] = mesh;
            }
            return d;
        }

        // ---- image-to-3D landmarks (Tools~/scenery/i3d_landmark.py): Resources/Scenery/Landmarks/<name>.bytes, SBL1 ----
        // A mesh with real UVs plus a gradient-map texture: per texel a material row and a shade, painted at arena build time
        // from the chapter's ramp (SceneryPaint.LandmarkTexture), so it wears the biome's palette like the procedural props.
        public sealed class LandmarkData { public Mesh Mesh; public byte[] Shade, Row; public int W, H; public bool Crafted; }   // Crafted: hand-built (rows 17 and 18), so its glow map sits on the surface shader
        static readonly Dictionary<string, LandmarkData> _landmarks = new Dictionary<string, LandmarkData>();
        public static LandmarkData Landmark(string name)
        {
            if (name == null) return null;
            if (_landmarks.TryGetValue(name, out var d)) return d;
            _landmarks[name] = null;
            var ta = Resources.Load<TextAsset>("Scenery/Landmarks/" + name);
            if (ta == null) return null;
            try { _landmarks[name] = d = ParseLandmark(ta.bytes); }
            catch (System.Exception e) { Debug.LogWarning($"[scenery] landmark {name} failed to load: " + e.Message); }
            Resources.UnloadAsset(ta);
            return d;
        }

        public static LandmarkData ParseLandmark(byte[] bytes)
        {
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "SBL1") throw new IOException("bad header");
            string name = new string(br.ReadChars(br.ReadByte()));
            int vc = br.ReadInt32(), ic = br.ReadInt32();
            var lo = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            var sz = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            var pos = new Vector3[vc]; var nrm = new Vector3[vc]; var uv = new Vector2[vc];
            for (int i = 0; i < vc; i++)
            {
                float qx = (br.ReadInt16() + 32768) / 65535f, qy = (br.ReadInt16() + 32768) / 65535f, qz = (br.ReadInt16() + 32768) / 65535f;
                pos[i] = new Vector3(lo.x + qx * sz.x, lo.y + qy * sz.y, lo.z + qz * sz.z);
                nrm[i] = new Vector3(br.ReadSByte(), br.ReadSByte(), br.ReadSByte()).normalized;
                uv[i] = new Vector2(br.ReadUInt16() / 65535f, br.ReadUInt16() / 65535f);
            }
            var idx = new int[ic];
            for (int i = 0; i < ic; i++) idx[i] = br.ReadUInt16();
            int w = br.ReadInt16(), h = br.ReadInt16();
            var d = new LandmarkData { W = w, H = h, Shade = br.ReadBytes(w * h), Row = br.ReadBytes(w * h) };
            d.Crafted = System.Array.Exists(d.Row, r => r > SceneryPaint.GlowRow);
            var mesh = new Mesh { name = name };
            mesh.vertices = pos; mesh.normals = nrm; mesh.uv = uv; mesh.triangles = idx; mesh.RecalculateBounds();
            d.Mesh = mesh;
            return d;
        }

        // A mesh under root with one material (a generated landmark).
        public static GameObject PlaceMesh(Transform root, Mesh mesh, string name, Vector3 pos, float scale, float yaw, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos; go.transform.localScale = Vector3.one * scale; go.transform.localEulerAngles = new Vector3(0, yaw, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        // The kit's names that start with `prefix` (oak0, oak1 ...).
        public static List<string> Variants(string prefix)
        {
            Load();
            var l = new List<string>();
            if (_meshes != null) foreach (var k in _meshes.Keys) if (k.StartsWith(prefix)) l.Add(k);
            l.Sort();
            return l;
        }

        // A prop under root: one shared ramp material, plus the glow material on submesh 1.
        public static GameObject Place(Transform root, string name, Vector3 pos, float scale, float yaw, Material ramp, Material glow)
        {
            var mesh = Get(name);
            if (mesh == null) return null;
            // Medium and up: trees, bushes and tufts wear leaf cards in the ramp's leaf twin (SurfaceKit)
            var leafMat = SurfaceKit.LeafOf(ramp); var leafy = leafMat != null ? Leafy(name) : null;
            if (leafy != null) { mesh = leafy; ramp = leafMat; }
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos; go.transform.localScale = Vector3.one * scale; go.transform.localEulerAngles = new Vector3(0, yaw, 0);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mesh.subMeshCount > 1 ? new[] { ramp, glow } : new[] { ramp };
            TapProps.Register(go.transform, name);   // glowing props flare when tapped (cosmetic)
            Sound.RegisterPoint(go.transform, name);   // braziers, torches and lanterns crackle where they stand (Sound.Scene.cs)
            return go;
        }
    }
}
