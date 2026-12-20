// Weapon-hand aim for heroes on the skeleton library (lesson L426).
// A hero's own moves (Sig_<hero>_*) aim a held weapon by turning the holding hand (blenderforge/chain_set.py chain_aim).
// The Humanoid bake (Editor/HumanoidClipBaker.cs) keeps only muscles, and Unity's hand muscles clamp and redistribute
// that turn, so on the library path Ysolde's whip hung straight down in every move while the preview (which plays the
// raw clip) and the legacy heroes showed the aim. So the bake also stores each Sig_ clip's weapon-hand rotation in the
// skeleton's model space (the avatar root's space), sampled at RigProfiles.BakeFps, and Client/HumanoidRig sets the
// hand to it after the muscle pose for weapon RigidSpecs marked Aim. Model space, not the forearm's: Unity spreads the
// arm twist over the arm bones (lowerArmTwist), so a forearm-relative turn would land off by part of that twist.
// Plain C#: the editor bake, the runtime and the core tests share it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sigilbound.Core
{
    public static class WeaponHands
    {
        public const string Asset = "WeaponHands";          // Resources/HumanoidClips/<set>/WeaponHands.bytes
        public static readonly string[] Bones = { "hand_l", "hand_r" };
        public static bool Wants(string clip) => clip != null && clip.StartsWith("Sig_", StringComparison.Ordinal);

        public sealed class Track
        {
            public string Clip, Bone; public float Fps; public float[] Q;   // Q: frames x 4 (x, y, z, w), Unity space
            public int Frames => Q.Length / 4;
        }

        // ---- quaternion helpers (x, y, z, w) ----
        public static float[] Mul(float[] a, float[] b) => new[]
        {
            a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
            a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
            a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
            a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
        };
        public static float Angle(float[] a, float[] b)
        {
            double d = Math.Abs(a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]);
            return (float)(2 * Math.Acos(Math.Min(1.0, d)) * 180 / Math.PI);
        }
        static float[] Norm(float[] q)
        {
            float m = (float)Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
            return m > 1e-6f ? new[] { q[0] / m, q[1] / m, q[2] / m, q[3] / m } : new float[] { 0, 0, 0, 1 };
        }

        // Model-space rotation (Unity space) of node `node` of skeleton g at time t of clip c: each joint's local rotation
        // is its clip track, else its rest. byName maps the clip's own node names onto g (null: the clip is g's own).
        public static float[] ModelRotation(GlbAnim g, int node, GlbAnim clipSource, GlbAnim.Clip c, float t)
        {
            var q = new float[] { 0, 0, 0, 1 };
            for (int i = node; i >= 0; i = g.Nodes[i].Parent)
            {
                float[] local = null;
                if (c != null)
                {
                    string name = g.Nodes[i].Name;
                    foreach (var tr in c.Tracks)
                        if (tr.Path == "rotation" && (clipSource == g ? tr.Node == i : clipSource.Nodes[tr.Node].Name == name)) { local = GlbAnim.Sample(tr, t); break; }
                }
                q = Mul(GlbAnim.ToUnityRot(local ?? g.Nodes[i].R), q);
            }
            return q;
        }

        // The stored track of one clip and hand, from the reference rig's raw clip (null when the clip doesn't turn the hand).
        public static Track Bake(GlbAnim g, GlbAnim.Clip c, string bone, float fps)
        {
            int b = g.Find(bone);
            if (b < 0 || !c.Tracks.Any(tr => tr.Path == "rotation" && tr.Node == b)) return null;
            int frames = Math.Max(2, (int)Math.Ceiling(c.Length * fps) + 1);
            var q = new float[frames * 4];
            float[] prev = null;
            for (int f = 0; f < frames; f++)
            {
                var r = ModelRotation(g, b, g, c, Math.Min(c.Length, f / fps));
                if (prev != null && r[0] * prev[0] + r[1] * prev[1] + r[2] * prev[2] + r[3] * prev[3] < 0) r = new[] { -r[0], -r[1], -r[2], -r[3] };
                Array.Copy(r, 0, q, f * 4, 4); prev = r;
            }
            return new Track { Clip = c.Name, Bone = bone, Fps = fps, Q = q };
        }

        // The track's rotation at time t (seconds, clamped to the clip), normalized lerp between stored frames.
        public static float[] Sample(Track tr, float t)
        {
            float x = Math.Max(0f, t * tr.Fps);
            int lo = Math.Min(tr.Frames - 1, (int)Math.Floor(x)), hi = Math.Min(tr.Frames - 1, lo + 1);
            float f = Math.Min(1f, x - lo);
            var o = new float[4];
            for (int k = 0; k < 4; k++) o[k] = tr.Q[lo * 4 + k] * (1 - f) + tr.Q[hi * 4 + k] * f;
            return Norm(o);
        }

        // ---- the stored file: int16 per component (1/32767: under 0.01 degrees) ----
        public static byte[] Write(IEnumerable<Track> tracks)
        {
            var list = tracks.ToList();
            using var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms))
            {
                w.Write(1); w.Write(list.Count);
                foreach (var t in list)
                {
                    w.Write(t.Clip); w.Write(t.Bone); w.Write(t.Fps); w.Write(t.Frames);
                    foreach (var v in t.Q) w.Write((short)Math.Round(Math.Max(-1f, Math.Min(1f, v)) * 32767f));
                }
            }
            return ms.ToArray();
        }

        public static Dictionary<(string clip, string bone), Track> Read(byte[] bytes)
        {
            var d = new Dictionary<(string, string), Track>();
            if (bytes == null || bytes.Length < 8) return d;
            using var r = new BinaryReader(new MemoryStream(bytes));
            if (r.ReadInt32() != 1) return d;
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++)
            {
                var t = new Track { Clip = r.ReadString(), Bone = r.ReadString(), Fps = r.ReadSingle() };
                int frames = r.ReadInt32();
                t.Q = new float[frames * 4];
                for (int k = 0; k < t.Q.Length; k++) t.Q[k] = r.ReadInt16() / 32767f;
                d[(t.Clip, t.Bone)] = t;
            }
            return d;
        }
    }
}
