// Poses library-rig heroes with the game's own HumanoidRig and writes every node's model-space matrix parts, back in glTF axes.
// With PB_PHYSICS=1 the game's own BodyPhysics (ground clamp, leg rule) runs on each frame too. See ../../README.md.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text;
using UnityEditor; using UnityEngine; using Sigilbound.Core; using Sigilbound.Client;
public static class PoseBox {
  public static void Run() {
    try {
      Sigilbound.EditorTools.HumanoidClipBaker.Bake();
      var root = Path.GetFullPath(Path.Combine(Application.dataPath, "..")); var us = new List<float> { .08f, .24f, .4f, .56f, .72f, .9f }; for (int i = 0; i <= 25; i++) us.Add(i / 25f);
      var clips = (Environment.GetEnvironmentVariable("PB_CLIPS") ?? "Death01,Defeat_Slump,Hit_Kneel,Hit_Chest,Hit_Head,Idle_Loop").Split(',');
      foreach (var f in Directory.GetFiles(Path.Combine(root, "glb"), "*.glb")) {
        var key = Path.GetFileNameWithoutExtension(f); var id = key.Split('@')[0];
        try {
          var g = GlbAnim.Read(File.ReadAllBytes(f)); var top = new GameObject("holder_" + key); var av = new GameObject("scene"); av.transform.SetParent(top.transform, false);
          int n = g.Nodes.Count; var N = new Transform[n]; for (int i = 0; i < n; i++) N[i] = new GameObject(g.Nodes[i].Name).transform;
          for (int i = 0; i < n; i++) { var nd = g.Nodes[i]; N[i].SetParent(nd.Parent >= 0 ? N[nd.Parent] : av.transform, false); var p = GlbAnim.ToUnityPos(nd.T); var q = GlbAnim.ToUnityRot(nd.R); N[i].localPosition = new Vector3(p[0], p[1], p[2]); N[i].localRotation = new Quaternion(q[0], q[1], q[2], q[3]); N[i].localScale = new Vector3(nd.S[0], nd.S[1], nd.S[2]); }
          BodyPhysics phys = null; HeroModel model = null; System.Reflection.MethodInfo late = null;
          if (Environment.GetEnvironmentVariable("PB_PHYSICS") == "1") { Skin(Path.ChangeExtension(f, ".skin"), top.transform, N); phys = top.AddComponent<BodyPhysics>(); phys.Init(top.transform, RigProfiles.Table[id]); phys.Model = model = new HeroModel(); late = typeof(BodyPhysics).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); }
          var rig = HumanoidRig.Setup(av, top.transform, RigProfiles.Table[id]); if (rig == null) { Debug.LogError("POSEBOX " + key + ": no rig"); continue; }
          var sb = new StringBuilder("{\"id\":\"" + id + "\",\"nodes\":[" + string.Join(",", g.Nodes.Select(x => "\"" + x.Name + "\"")) + "],\"poses\":["); bool first = true;
          foreach (var c in clips) { if (!rig.Has(c)) { Debug.Log("POSEBOX no clip " + c); continue; } foreach (var u in us) { rig.Pose(c, u); if (phys != null) { model.Current = c; late.Invoke(phys, null); } if (!first) sb.Append(','); first = false; sb.Append("{\"clip\":\"" + c + "\",\"u\":" + F(u) + ",\"m\":["); for (int i = 0; i < n; i++) { var p = N[i].position; var q = N[i].rotation; var s = N[i].lossyScale; if (i > 0) sb.Append(','); sb.Append(F(-p.x) + "," + F(p.y) + "," + F(p.z) + "," + F(q.x) + "," + F(-q.y) + "," + F(-q.z) + "," + F(q.w) + "," + F(s.x)); } sb.Append("]}"); } }
          sb.Append("]}"); File.WriteAllText(Path.Combine(root, "out", key + ".json"), sb.ToString()); Debug.Log("POSEBOX wrote " + key + " nodes " + n); UnityEngine.Object.DestroyImmediate(top);
        } catch (Exception e) { Debug.LogError("POSEBOX " + key + ": " + e); }
      }
      EditorApplication.Exit(0);
    } catch (Exception e) { Debug.LogError("POSEBOX " + e); EditorApplication.Exit(2); }
  }
  // the hero's skin as one readable mesh on its bones (glTF axes -> Unity: x mirrored)
  static void Skin(string file, Transform top, Transform[] N) {
    using (var b = new BinaryReader(File.OpenRead(file))) {
      int nv = b.ReadInt32(), nj = b.ReadInt32(); var bones = new Transform[nj]; for (int i = 0; i < nj; i++) bones[i] = N[b.ReadInt32()];
      var bind = new Matrix4x4[nj]; for (int i = 0; i < nj; i++) { var m = new Matrix4x4(); for (int k = 0; k < 16; k++) m[k] = b.ReadSingle(); for (int k = 0; k < 4; k++) { m[0, k] = -m[0, k]; m[k, 0] = -m[k, 0]; } bind[i] = m; }
      var v = new Vector3[nv]; for (int i = 0; i < nv; i++) { float x = b.ReadSingle(), y = b.ReadSingle(), z = b.ReadSingle(); v[i] = new Vector3(-x, y, z); }
      var J = new int[nv * 4]; for (int i = 0; i < J.Length; i++) J[i] = b.ReadInt32(); var w = new BoneWeight[nv]; for (int i = 0; i < nv; i++) w[i] = new BoneWeight { boneIndex0 = J[i * 4], boneIndex1 = J[i * 4 + 1], boneIndex2 = J[i * 4 + 2], boneIndex3 = J[i * 4 + 3], weight0 = b.ReadSingle(), weight1 = b.ReadSingle(), weight2 = b.ReadSingle(), weight3 = b.ReadSingle() };
      var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = v, boneWeights = w, bindposes = bind }; var go = new GameObject("skin"); go.transform.SetParent(top, false); var r = go.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = mesh; r.bones = bones;
    }
  }
  static string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);
}
