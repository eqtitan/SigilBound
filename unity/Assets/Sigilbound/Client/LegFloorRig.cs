// Moves the leg bones for Core/Rig/LegFloor.cs. BodyPhysics runs it right after its ground clamp, before the spring chains read the
// body, so cloth falls on the legs where they end up.
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed class LegFloorRig
    {
        sealed class Skin { public Transform Bone; public Vector3[] Points; }
        sealed class Leg { public Transform Thigh, Calf, End; public Skin Shin; public Skin[] Foot; public Vector3 Up; }
        readonly List<Leg> _legs = new List<Leg>(); readonly Transform _space; float _w;
        static readonly Vector3[] Dirs = (from x in new[] { -1, 0, 1 } from y in new[] { -1, 0, 1 } from z in new[] { -1, 0, 1 } where x != 0 || y != 0 || z != 0 select new Vector3(x, y, z).normalized).ToArray();

        // On the rest pose, before the holder is scaled (BodyPhysics.Init). Null when the mesh cannot be read or no leg has a foot of its own (a gown).
        public static LegFloorRig Build(Transform space)
        {
            var smr = space.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null && s.sharedMesh.isReadable).OrderByDescending(s => s.sharedMesh.vertexCount).FirstOrDefault();
            if (smr == null) return null;
            var rig = new LegFloorRig(space); var bones = smr.bones; var bind = smr.sharedMesh.bindposes; var verts = smr.sharedMesh.vertices; var bw = smr.sharedMesh.boneWeights;
            var own = new Dictionary<int, List<Vector3>>();   // the vertices each leg bone carries most of, in that bone's frame
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && System.Text.RegularExpressions.Regex.IsMatch(bones[i].name, "^(calf|meta|foot|ball)_[lr]$")) own[i] = new List<Vector3>();
            for (int v = 0; v < verts.Length && v < bw.Length; v++)
            {
                var w = bw[v]; int b = w.boneIndex0; float top = w.weight0;
                if (w.weight1 > top) { top = w.weight1; b = w.boneIndex1; }
                if (w.weight2 > top) { top = w.weight2; b = w.boneIndex2; }
                if (w.weight3 > top) b = w.boneIndex3;
                if (own.TryGetValue(b, out var l)) l.Add(bind[b].MultiplyPoint3x4(verts[v]));
            }
            Skin Of(string name, System.Func<Vector3, bool> keep = null)
            {
                int i = System.Array.FindIndex(bones, t => t != null && t.name == name); if (i < 0 || !own.TryGetValue(i, out var all)) return null;
                var pts = keep == null ? all : all.Where(keep).ToList(); if (pts.Count == 0) return null;
                return new Skin { Bone = bones[i], Points = Dirs.Select(d => { var best = pts[0]; foreach (var p in pts) if (Vector3.Dot(p, d) > Vector3.Dot(best, d)) best = p; return best; }).Distinct().ToArray() };
            }
            foreach (var s in new[] { "l", "r" })
            {
                var leg = new Leg { Thigh = BodyShaper.Find(space, "thigh_" + s), Calf = BodyShaper.Find(space, "calf_" + s), End = BodyShaper.Find(space, "meta_" + s) }; if (leg.End == null) leg.End = BodyShaper.Find(space, "foot_" + s);
                if (leg.Thigh == null || leg.Calf == null || leg.End == null) continue;
                leg.Foot = new[] { Of("meta_" + s), Of("foot_" + s), Of("ball_" + s) }.Where(k => k != null).ToArray(); if (leg.Foot.Length == 0) continue;
                var axis = leg.Calf.InverseTransformPoint(leg.End.position); float half = LegFloor.ShinFrom * axis.sqrMagnitude;
                leg.Shin = Of("calf_" + s, p => Vector3.Dot(p, axis) > half);
                leg.Up = leg.End.InverseTransformDirection(space.up);
                rig._legs.Add(leg);
            }
            return rig._legs.Count > 0 ? rig : null;
        }
        LegFloorRig(Transform space) { _space = space; }

        Vector3 Local(Vector3 world) => _space.InverseTransformPoint(world);   // model metres, the floor at y 0
        float Low(Skin s) { float y = float.MaxValue; foreach (var p in s.Points) y = Mathf.Min(y, Local(s.Bone.TransformPoint(p)).y); return y; }
        float FootLow(Leg l) { float y = float.MaxValue; foreach (var f in l.Foot) y = Mathf.Min(y, Low(f)); return y; }
        static SVec V(Vector3 v) => new SVec(v.x, v.y, v.z);
        static Vector3 U(SVec v) => new Vector3(v.X, v.Y, v.Z);

        // The ankle to a goal (model metres); the foot keeps the way it faces.
        void Place(Leg l, Vector3 goal)
        {
            var foot = l.End.rotation; Vector3 hip = Local(l.Thigh.position);
            LegFloor.Bend(V(hip), V(Local(l.Calf.position)), V(Local(l.End.position)), V(goal), out var knee, out var ankle);
            l.Thigh.rotation = Quaternion.FromToRotation(l.Calf.position - l.Thigh.position, _space.TransformPoint(U(knee)) - l.Thigh.position) * l.Thigh.rotation;
            l.Calf.rotation = Quaternion.FromToRotation(l.End.position - l.Calf.position, _space.TransformPoint(U(ankle)) - l.Calf.position) * l.Calf.rotation;
            l.End.rotation = foot;
        }
        void Raise(Leg l, float d) => Place(l, Local(l.End.position) + Vector3.up * d);

        // lift: how far the clamp raised the body this frame (model metres). on: the clip is one of the rule's; snap: a frozen pose, no fade.
        public void Apply(float lift, bool on, float dt, bool snap)
        {
            _w = snap ? (on ? 1f : 0f) : Mathf.MoveTowards(_w, on ? 1f : 0f, dt / LegFloor.Fade);
            if (_w <= 0f) return;
            foreach (var l in _legs)
            {
                Quaternion a = l.Thigh.localRotation, b = l.Calf.localRotation, c = l.End.localRotation;
                if (lift > 1e-4f) Raise(l, -lift);
                float level = LegFloor.Level(_space.InverseTransformDirection(l.End.TransformDirection(l.Up)).y);
                for (int n = 0; n < 3; n++) { float d = Mathf.Max(l.Shin != null ? -Low(l.Shin) : 0f, -FootLow(l) * level); if (d < LegFloor.Tolerance) break; Raise(l, d); }
                float left = LegFloor.MaxTilt * (1f - level);
                for (int n = 0; n < 3 && left > 0.01f; n++)
                {
                    Vector3 ankle = Local(l.End.position), low = Vector3.up * float.MaxValue;
                    foreach (var f in l.Foot) foreach (var p in f.Points) { var q = Local(f.Bone.TransformPoint(p)); if (q.y < low.y) low = q; }
                    float turn = LegFloor.Tilt(V(low - ankle), ankle.y, left); if (turn <= 0f) break;
                    left -= turn;
                    var axis = Vector3.Cross(low - ankle, Vector3.up).normalized;   // turns the low point upward
                    l.End.rotation = Quaternion.AngleAxis(turn * Mathf.Rad2Deg, _space.TransformDirection(axis)) * l.End.rotation;
                }
                for (int n = 0; n < 2; n++) { float d = -FootLow(l); if (d < LegFloor.Tolerance) break; Raise(l, d); }
                if (_w < 1f) { l.Thigh.localRotation = Quaternion.Slerp(a, l.Thigh.localRotation, _w); l.Calf.localRotation = Quaternion.Slerp(b, l.Calf.localRotation, _w); l.End.localRotation = Quaternion.Slerp(c, l.End.localRotation, _w); }
            }
        }
    }
}
