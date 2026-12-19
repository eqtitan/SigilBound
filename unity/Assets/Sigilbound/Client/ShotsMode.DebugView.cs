// Test-build debug view of a hero's surface (L412: Morwenna's dark upper-arm oval showed in every build and in no offline
// render, and two builds were spent on guessed causes). Never in a player build: the file is compiled out with SB_STORE, and
// the shader's _SigilDebugView global is 0 unless this pass sets it.
//
// A proof run (-sbClipHeroes) of a hero in DebugViewHeroes ends with close shots of both shoulders in the hero's idle and
// first Spell clip, from four sides, once per channel of SigilCharacterPainted: the lit look, albedo, normal-mapped normal,
// vertex normal, raw normal map, AO, rim (R new rim, G black-paint rim, B kicker), shadow attenuation and the full light on
// grey paint; then twice with vertex colours on a copy of the mesh where every triangle has its own corners:
//   bone  each vertex's strongest bone (palette in the SBDEBUG lines of shots.log)
//   face  the triangle's index in the mesh + 1 in base 32, digit d as byte d*8+4 in R (lowest), G, B (PNG; 0,0,0 = none)
// Channels other than the lit look and grey are shot with post-processing off, so a byte is the channel's exact value.
#if !SB_STORE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        static readonly string[] DebugViewHeroes = { };   // off: a merge branch never ships it on (L412); add a hero id here only on a test-only branch
        static readonly (string name, float mode)[] DebugModes =
        {
            ("lit", 0f), ("albedo", 1f), ("normal", 2f), ("vnormal", 3f), ("nmap", 4f), ("ao", 5f), ("rim", 6f), ("shadow", 7f), ("grey", 9f),
            ("bone", 8f), ("face", 8f),
        };
        static readonly (string name, float az)[] DebugSides = { ("front", 55f), ("front2", -35f), ("back", -125f), ("back2", 145f) };

        IEnumerator DebugViews(HeroModel m, string id, List<string> clips)
        {
            var idle = m.Style.Idle ?? m.Style.Ready;
            var spell = clips.FirstOrDefault(c => c.IndexOf("Spell", StringComparison.OrdinalIgnoreCase) >= 0);
            var shots = new List<(string clip, float t)>();
            if (idle != null && m.Has(idle)) shots.Add((idle, PilotFrames[1]));
            if (spell != null) shots.Add((spell, PilotFrames[2]));
            var root = m.Root.transform;
            var swaps = new List<(SkinnedMeshRenderer r, Mesh old, Mesh dbg, List<Color32> bone, List<Color32> face)>();
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.sharedMesh == null) continue;
                var d = DebugMesh(r, out var bone, out var face, out var log);
                ShotLog($"SBDEBUG {id} {r.name}: {log}");
                if (d == null) continue;
                swaps.Add((r, r.sharedMesh, d, bone, face));
                r.sharedMesh = d;
            }
            var ra = BodyShaper.Find(root, "upperarm_r"); var la = BodyShaper.Find(root, "upperarm_l");
            ShotLog($"SBDEBUG {id} shots: {string.Join(" ", shots.Select(s => s.clip))}; arms {(ra != null && la != null ? "found" : "missing")}");
            int tier = PostFx.Tier;
            foreach (var (clip, t) in shots)
                foreach (var (side, azDeg) in DebugSides)
                {
                    for (int w = 0; w < 20; w++) { m.Pose(clip, t); yield return null; }   // springs come to rest
                    Vector3 look; float dist;
                    if (ra != null && la != null) { look = (ra.position + la.position) * 0.5f; dist = Mathf.Max(0.5f, Vector3.Distance(ra.position, la.position) * 3.2f); }
                    else { look = root.position + Vector3.up * 1.4f; dist = 1.4f; }
                    float el = 12f * Mathf.Deg2Rad, az = azDeg * Mathf.Deg2Rad;
                    var camPos = look + new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * dist;
                    foreach (var (mode, value) in DebugModes)
                    {
                        foreach (var s in swaps) if (mode == "bone" || mode == "face") s.dbg.SetColors(mode == "bone" ? s.bone : s.face);
                        Shader.SetGlobalFloat("_SigilDebugView", value);
                        PostFx.SetTier(mode == "lit" || mode == "grey" ? tier : 0);
                        Arena.Override(camPos, look, 34f, 1f);
                        m.Pose(clip, t);
                        yield return null; yield return null;
                        m.Pose(clip, t);
                        var name = $"dbg-{id}-{clip}-{side}-{mode}";
                        if (mode == "face") yield return ShotPng(name); else yield return ShotCrop(name);
                    }
                }
            Shader.SetGlobalFloat("_SigilDebugView", 0f);
            PostFx.SetTier(tier);
            foreach (var s in swaps) { if (s.r) s.r.sharedMesh = s.old; Destroy(s.dbg); }
        }

        // A copy of the renderer's mesh in which every triangle has its own three corners (raw stream copy: glTFast keeps the
        // skin as vertex data, L073), with its blend shapes, and the two colour sets.
        static Mesh DebugMesh(SkinnedMeshRenderer r, out List<Color32> bone, out List<Color32> face, out string log)
        {
            bone = null; face = null;
            var full = r.sharedMesh;
            if (!full.isReadable) { log = "mesh not readable, no debug mesh"; return null; }
            var corners = new List<int>(); var subs = new List<(int start, int count)>();
            for (int s = 0; s < full.subMeshCount; s++) { var tri = full.GetTriangles(s); subs.Add((corners.Count, tri.Length)); corners.AddRange(tri); }
            int n = corners.Count, nv = full.vertexCount;
            if (n / 3 >= 32767) { log = $"{n / 3} faces, too many for the face colours"; return null; }
            var outData = Mesh.AllocateWritableMeshData(1);
            var o = outData[0];
            using (var inData = Mesh.AcquireReadOnlyMeshData(full))
            {
                var src = inData[0];
                o.SetVertexBufferParams(n, full.GetVertexAttributes());
                for (int st = 0; st < src.vertexBufferCount; st++)
                {
                    var from = src.GetVertexData<byte>(st); var to = o.GetVertexData<byte>(st);
                    int stride = from.Length / nv;
                    for (int i = 0; i < n; i++) Unity.Collections.NativeArray<byte>.Copy(from, corners[i] * stride, to, i * stride, stride);
                }
            }
            o.SetIndexBufferParams(n, IndexFormat.UInt32);
            var ix = o.GetIndexData<int>(); for (int i = 0; i < n; i++) ix[i] = i;
            o.subMeshCount = subs.Count;
            const MeshUpdateFlags Keep = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            for (int s = 0; s < subs.Count; s++) o.SetSubMesh(s, new SubMeshDescriptor(subs[s].start, subs[s].count), Keep);
            var m = new Mesh { name = full.name + "_debug" };
            Mesh.ApplyAndDisposeWritableMeshData(outData, m, MeshUpdateFlags.DontRecalculateBounds);
            m.bindposes = full.bindposes; m.bounds = full.bounds;
            var dv = new Vector3[nv]; var dn = new Vector3[nv]; var dt = new Vector3[nv];
            var ev = new Vector3[n]; var en = new Vector3[n]; var et = new Vector3[n];
            for (int sh = 0; sh < full.blendShapeCount; sh++)
                for (int f = 0; f < full.GetBlendShapeFrameCount(sh); f++)
                {
                    full.GetBlendShapeFrameVertices(sh, f, dv, dn, dt);
                    for (int i = 0; i < n; i++) { ev[i] = dv[corners[i]]; en[i] = dn[corners[i]]; et[i] = dt[corners[i]]; }
                    m.AddBlendShapeFrame(full.GetBlendShapeName(sh), full.GetBlendShapeFrameWeight(sh, f), ev, en, et);
                }
            var dom = TearProbe.DominantBones(full);
            var bones = r.bones; var used = new SortedDictionary<int, Color32>();
            bone = new List<Color32>(n); face = new List<Color32>(n);
            for (int i = 0; i < n; i++)
            {
                int b = dom[corners[i]];
                if (!used.TryGetValue(b, out var c)) { c = b < 0 ? new Color32(0, 0, 0, 255) : (Color32)Color.HSVToRGB(b * 0.618034f % 1f, 0.8f, 0.95f); used[b] = c; }
                bone.Add(c);
                int id = i / 3 + 1;
                face.Add(new Color32((byte)((id & 31) * 8 + 4), (byte)((id >> 5 & 31) * 8 + 4), (byte)((id >> 10 & 31) * 8 + 4), 255));
            }
            var p0 = full.vertices[corners[0]];
            log = $"debug mesh {n / 3} faces in {subs.Count} submeshes, {full.blendShapeCount} shapes, face 0 corner 0 at {p0.x:0.0000},{p0.y:0.0000},{p0.z:0.0000}; bones " +
                  string.Join(" ", used.Select(kv => $"{(kv.Key >= 0 && kv.Key < bones.Length && bones[kv.Key] ? bones[kv.Key].name : "none")}={kv.Value.r},{kv.Value.g},{kv.Value.b}"));
            return m;
        }

        // ShotCrop as PNG: the face colours must reach the file exactly.
        IEnumerator ShotPng(string name)
        {
            yield return new WaitForEndOfFrame();
            int w = UnityEngine.Screen.width, h = UnityEngine.Screen.height, side = Mathf.Min(w, h);
            var tex = new Texture2D(side, side, TextureFormat.RGB24, false);
            try
            {
                tex.ReadPixels(new Rect((w - side) / 2, (h - side) / 2, side, side), 0, 0);
                tex.Apply(false);
                _shotCount++;
                File.WriteAllBytes(Path.Combine(_shotDir, $"{_shotCount:000}-{name}.png"), tex.EncodeToPNG());
            }
            finally { Destroy(tex); }
        }
    }
}
#endif
