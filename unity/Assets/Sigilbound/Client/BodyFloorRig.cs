// Finds the trunk and head points Core/Rig/BodyFloor.cs measures a fallen hero with, and how far the body must rise in a pose.
// BodyPhysics asks after the clip has posed the bones and moves the hips.
using System.Collections.Generic;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed class BodyFloorRig
    {
        // The points in each bone's own frame; kept per mesh, because reading every vertex costs milliseconds and a battle shows heroes twice.
        sealed class Points { public int[] Trunk, Head; public Vector3[] TrunkAt, HeadAt; }
        static readonly Dictionary<int, Points> _known = new Dictionary<int, Points>();
        readonly Transform _space, _pelvis, _neck; readonly Transform[] _bones; readonly Points _p; readonly float[] _y = new float[BodyFloor.Samples];

        BodyFloorRig(Transform space, Transform pelvis, Transform neck, Transform[] bones, Points p) { _space = space; _pelvis = pelvis; _neck = neck; _bones = bones; _p = p; }

        // On the rest pose, before the holder is scaled (BodyPhysics.Init). Null when the mesh cannot be read or has no trunk.
        public static BodyFloorRig Build(Transform space)
        {
            var pelvis = BodyShaper.Find(space, "pelvis"); var neck = BodyShaper.Find(space, "neck_01"); if (pelvis == null || neck == null) return null;
            SkinnedMeshRenderer smr = null; foreach (var s in space.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (s.sharedMesh != null && s.sharedMesh.isReadable && (smr == null || s.sharedMesh.vertexCount > smr.sharedMesh.vertexCount)) smr = s;
            if (smr == null) return null;
            int key = smr.sharedMesh.GetInstanceID();
            if (!_known.TryGetValue(key, out var p)) _known[key] = p = Measure(smr);
            return p == null ? null : new BodyFloorRig(space, pelvis, neck, smr.bones, p);
        }

        static Points Measure(SkinnedMeshRenderer smr)
        {
            var bones = smr.bones; var mesh = smr.sharedMesh; var bind = mesh.bindposes; var kind = new int[bones.Length]; int pel = -1, nk = -1;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue; var n = bones[i].name.ToLowerInvariant();
                kind[i] = n == "pelvis" || n.StartsWith("spine", System.StringComparison.Ordinal) ? 1 : n == "head" ? 2 : 0;
                if (n == "pelvis") pel = i; else if (n == "neck_01") nk = i;
            }
            if (pel < 0 || nk < 0) return null;
            Vector3 a = bind[pel].inverse.MultiplyPoint3x4(Vector3.zero), ax = bind[nk].inverse.MultiplyPoint3x4(Vector3.zero) - a; float len = ax.magnitude; if (len < 1e-4f) return null; ax /= len;
            var verts = mesh.vertices; var bw = mesh.boneWeights;
            var trunk = new List<int>(); var head = new List<int>(); var along = new List<float>(); var off = new List<float>(); var top = new int[verts.Length];
            for (int v = 0; v < verts.Length && v < bw.Length; v++)
            {
                var w = bw[v]; int b = w.boneIndex0; float t = w.weight0;
                if (w.weight1 > t) { t = w.weight1; b = w.boneIndex1; }
                if (w.weight2 > t) { t = w.weight2; b = w.boneIndex2; }
                if (w.weight3 > t) b = w.boneIndex3;
                top[v] = b; if (kind[b] == 2) head.Add(v); if (kind[b] != 1) continue;
                var d = verts[v] - a; float s = Vector3.Dot(d, ax); trunk.Add(v); along.Add(s / len); off.Add((d - ax * s).magnitude);
            }
            var keep = BodyFloor.Trunk(along, off); if (keep.Count == 0) return null;
            for (int i = 0; i < keep.Count; i++) keep[i] = trunk[keep[i]];
            void Take(List<int> from, out int[] bone, out Vector3[] at)
            {
                int n = Mathf.Min(BodyFloor.Samples, from.Count); bone = new int[n]; at = new Vector3[n]; var pick = new List<int>(n);
                for (int i = 0; i < n; i++) pick.Add(from[(int)((long)i * from.Count / n)]);
                pick.Sort((x, y) => top[x] != top[y] ? top[x].CompareTo(top[y]) : x.CompareTo(y));   // bone by bone: Low needs one matrix per bone
                for (int i = 0; i < n; i++) { int v = pick[i]; bone[i] = top[v]; at[i] = bind[top[v]].MultiplyPoint3x4(verts[v]); }
            }
            var p = new Points(); Take(keep, out p.Trunk, out p.TrunkAt); Take(head, out p.Head, out p.HeadAt);
            return p;
        }

        float Low(int[] bone, Vector3[] at, float share)
        {
            if (bone.Length == 0) return 0f;
            var toSpace = _space.worldToLocalMatrix; var m = toSpace; int last = -1;
            for (int i = 0; i < bone.Length; i++)
            {
                if (bone[i] != last) { last = bone[i]; m = toSpace * _bones[last].localToWorldMatrix; }
                var p = at[i]; _y[i] = m.m10 * p.x + m.m11 * p.y + m.m12 * p.z + m.m13;
            }
            return BodyFloor.Low(_y, bone.Length, share);
        }

        // The hips' move that puts the torso on the floor (model metres), instead of colliders, the collider clamp's lift, as far as it lies.
        // settle: how far a body in the air may come down (BodyFloor.Settle, 0 = not at all).
        public float Lift(float colliders, float settle)
        {
            float up = (_space.InverseTransformPoint(_neck.position) - _space.InverseTransformPoint(_pelvis.position)).normalized.y, tip = BodyFloor.Tipping(up), lying = BodyFloor.Lying(up);
            if (tip <= 0f) return colliders;
            float trunk = Low(_p.Trunk, _p.TrunkAt, BodyFloor.TrunkShare), head = Low(_p.Head, _p.HeadAt, BodyFloor.HeadShare), lift = BodyFloor.Lift(trunk, head);
            if (lift <= 0f && settle > 0f) return Mathf.Lerp(colliders, -BodyFloor.Down(trunk, head, settle), lying);
            return Mathf.Max(lift * tip, colliders * (1f - lying));
        }
    }
}
