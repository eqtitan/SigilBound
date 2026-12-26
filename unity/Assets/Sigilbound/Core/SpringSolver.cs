// Spring bones for cloth (skirts, robes, coat tails), tails and hair: a small Verlet solver after UniVRM's
// VRMSpringBone (MIT licence, Copyright (c) 2020 VRM Consortium, Copyright (c) 2018 Masataka SUMI for
// MToon; https://github.com/vrm-c/UniVRM). Self-contained and allocation-free so it runs (and is tested) outside
// Unity; Client/SpringBones.cs feeds it the animated pose and writes the bones back.
//
// Each joint is a bone with a fixed length: its head follows the parent, its tail is simulated. Per fixed 1/60 s
// step: tail += inertia (1 - Drag) + Stiffness pull toward the animated rest direction + Gravity, the length is
// restored, the tail is pushed out of every capsule collider (thighs, calves; two passes), and the bone is rotated from its
// rest direction onto the tail. Fixed steps make it deterministic for a given frame sequence and keep it the
// same as the Blender/numpy previews (scratchpad ctd/tools/springsim.py mirrors this file line by line).
// Kinematic mode (Low quality): no inertia or history, the rest direction pushed out of the colliders once per
// frame - cloth still slides off the legs, nothing swings. FloorBand (capes): joints on the floor lie flat on it.
using System;

namespace Sigilbound.Core
{
    public struct SVec
    {
        public float X, Y, Z;
        public SVec(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static SVec operator +(SVec a, SVec b) => new SVec(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static SVec operator -(SVec a, SVec b) => new SVec(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static SVec operator *(SVec a, float s) => new SVec(a.X * s, a.Y * s, a.Z * s);
        public static float Dot(SVec a, SVec b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static SVec Cross(SVec a, SVec b) => new SVec(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        public SVec Normalized { get { float l = Length; return l > 1e-9f ? this * (1f / l) : new SVec(0, 0, 0); } }
    }

    public struct SQuat
    {
        public float X, Y, Z, W;
        public SQuat(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }
        public static readonly SQuat Identity = new SQuat(0, 0, 0, 1);
        public static SQuat operator *(SQuat a, SQuat b) => new SQuat(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y, a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W, a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);
        public SQuat Inverse => new SQuat(-X, -Y, -Z, W);
        public SQuat Normalized { get { float l = (float)Math.Sqrt(X * X + Y * Y + Z * Z + W * W); return l > 1e-9f ? new SQuat(X / l, Y / l, Z / l, W / l) : Identity; } }
        public SVec Rotate(SVec v)
        {
            // v + 2w(q x v) + 2 q x (q x v)
            var q = new SVec(X, Y, Z); var t = SVec.Cross(q, v) * 2f;
            return v + t * W + SVec.Cross(q, t);
        }
        public static SQuat FromTo(SVec a, SVec b)
        {
            a = a.Normalized; b = b.Normalized; float d = SVec.Dot(a, b);
            if (d > 0.999999f) return Identity;
            if (d < -0.999999f)
            {
                var ax = SVec.Cross(new SVec(1, 0, 0), a); if (ax.Length < 1e-6f) ax = SVec.Cross(new SVec(0, 1, 0), a);
                ax = ax.Normalized; return new SQuat(ax.X, ax.Y, ax.Z, 0);
            }
            var c = SVec.Cross(a, b); return new SQuat(c.X, c.Y, c.Z, 1 + d).Normalized;
        }
    }

    public struct SCapsule { public SVec A, B; public float R; }

    public sealed class SpringSolver
    {
        public const float Step = 1f / 60f;
        public const int MaxSteps = 4;      // a slow frame catches up at most this many steps, then drops the rest
        public const float ResetDt = 0.25f;
        public const int CollisionPasses = 2; // push-out then length restore, twice (a tail between two capsules settles) // a longer gap (paused, off screen, first frame) restarts from rest

        readonly int[] _parent, _anchor;     // parent joint (-1: the chain root, then _anchor names its anchor)
        readonly SVec[] _lpos, _axis;        // head offset in the parent's space; tail offset in the joint's rest space
        readonly SQuat[] _lrot;              // rest local rotation
        readonly float[] _len;
        readonly SVec[] _cur, _prev, _head;
        readonly SQuat[] _rot;
        SVec _lieSpan; float _lieSpanL;      // the first chain's rest span root to tip, anchor space (SpringRig.LieGravity)
        readonly bool[] _lie;                // chain root low enough that the hero is lying (SpringRig.LieHeight)
        readonly bool[] _flat;               // joint lying on the floor this step (SpringRig.FloorBand)
        readonly SQuat[] _arot;              // purely animated rotation (parents at their animated rest): the heading on the floor
        readonly SVec[] _layN;               // SpringRig.LayFlat: a root's fan-plane normal in its anchor's space (zero: no partner chain)
        readonly bool[] _lay;                // joint laid flat this step (SpringRig.LayFlat)
        public readonly SQuat[] Local;       // output: local rotation per joint (relative to its parent)
        public readonly SpringRig Rig;
        readonly SVec[] _bar;                // a hanging item's handle direction last frame (SpringRig.HangItem)
        public SVec[] Arm;                   // per anchor, for SpringRig.HangItem: the anchor's place minus its parent joint's (hand minus elbow); null = none
        bool _started; float _acc;
        SQuat _spinR;                        // the first chain's anchor rotation last step (SpringRig.SpinCarry)
        float _rootY;                        // the first chain root's height last step (the fall carry of SpringRig.GravityLie)
        float _gf = 1f;                      // upright-gravity factor, eased (SpringRig.GravityFrom / GravityFull)
        public float GravityFactor => _gf;
        public int Joints => _parent.Length;
        public int StepsTaken { get; private set; }
        // a gown holding the legs (SpringRig.HoldThighR / HoldCalfR): each chain's outward direction in its anchor's space, and the
        // legs the game feeds in every frame
        // SpringRig.FloorRoll: each joint's ring tangent (the way to the next chain) in its own frame, null without FloorRoll
        readonly SVec[] _side;
        // turns unit direction a toward b by the share t of the angle between them, at an even rate (a straight mix of a side hem bone's pose,
        // in under the body, and its lay, out from it, swung through the middle at once: 10 cm in 5 mm of the body going down, L529)
        static SVec Turn(SVec a, SVec b, float t)
        {
            float c = Math.Max(-1f, Math.Min(1f, SVec.Dot(a, b))), th = (float)Math.Acos(c), s = (float)Math.Sin(th);
            if (s < 1e-3f) return t < 0.5f ? a : b;
            return (a * (float)Math.Sin((1f - t) * th) + b * (float)Math.Sin(t * th)) * (1f / s);
        }
        public const float LayRamp = 0.18f, LayTip = 0.25f;   // SpringRig.LayBelow: the Low lay eases in over 18 cm of the body going down, and over a bone's first quarter into the floor (L529)
        public const float FloorRollBand = 0.08f, FloorRollTip = 0.25f;   // eased in over the last 8 cm above the floor; in full once the tangent tips 0.25
        readonly SVec[] _out; readonly float[] _need; readonly int[] _root; readonly SCapsule[] _legs = new SCapsule[4]; SVec _hips, _down; bool _haveLegs; readonly float _half; float _stand = 1f;
        // What the last step did to each joint (screenshot tour SBSPRING, diagnosis only; nothing reads it back):
        // HitBody / HitGround = pushed out of a body capsule / the floor, HitClamp = held at the swing limit (MaxAngle).
        public const byte HitBody = 1, HitGround = 2, HitClamp = 4;
        public readonly byte[] Hit;
        public SQuat Rest(int i) => _lrot[i];
        public SVec Axis(int i) => _axis[i];

        public SpringSolver(int[] parent, int[] anchor, SVec[] lpos, SQuat[] lrot, SVec[] axis, SpringRig rig)
        {
            int n = parent.Length;
            _parent = parent; _anchor = anchor; _lpos = lpos; _lrot = lrot; _axis = axis; Rig = rig ?? new SpringRig();
            _len = new float[n]; for (int i = 0; i < n; i++) _len[i] = Math.Max(1e-5f, axis[i].Length);
            _cur = new SVec[n]; _prev = new SVec[n]; _head = new SVec[n]; _rot = new SQuat[n]; _flat = new bool[n]; _lie = new bool[n]; _arot = new SQuat[n]; _bar = new SVec[n]; Local = new SQuat[n]; Hit = new byte[n];
            for (int i = 0; i < n; i++) Local[i] = lrot[i];
            _out = new SVec[n]; _need = new float[n]; _root = new int[n]; var mid = new SVec(0, 0, 0); int roots = 0;
            for (int i = 0; i < n; i++) { _root[i] = parent[i] < 0 ? i : _root[parent[i]]; if (parent[i] < 0) { mid += lpos[i]; roots++; } }
            for (int i = 0; i < n; i++) { var d = lpos[_root[i]] - mid * (1f / Math.Max(1, roots)); _out[i] = d.Length > 1e-4f ? d.Normalized : new SVec(0, 0, 0); }
            {   // the first chain's rest span, root to tip, in its anchor's space (SpringRig.LieGravity)
                var rr = new SQuat[n]; _lieSpan = new SVec(0, 0, 0);
                for (int i = 0; i < n; i++) { rr[i] = parent[i] < 0 ? lrot[i] : rr[parent[i]] * lrot[i]; if (_root[i] == 0) _lieSpan += rr[i].Normalized.Rotate(axis[i]); }
                _lieSpanL = Math.Max(1e-5f, _lieSpan.Length);
            }
            if (Rig.FloorRoll > 0f)
            {
                _side = new SVec[n]; var brot = new SQuat[n];
                for (int i = 0; i < n; i++) brot[i] = parent[i] < 0 ? lrot[i] : brot[parent[i]] * lrot[i];
                for (int i = 0; i < n; i++) { int r = _root[i]; var tg = SVec.Cross(lrot[r].Rotate(axis[r]).Normalized, _out[i]); if (tg.Length > 0.5f) _side[i] = brot[i].Inverse.Rotate(tg.Normalized); }
            }
            var az = new System.Collections.Generic.List<double>(); for (int i = 0; i < n; i++) if (parent[i] < 0 && _out[i].Length > 0.5f) az.Add(Math.Atan2(_out[i].X, _out[i].Z));
            az.Sort(); double gap = 0; for (int i = 0; i < az.Count; i++) gap = Math.Max(gap, i > 0 ? az[i] - az[i - 1] : az[0] + 2 * Math.PI - az[az.Count - 1]);
            _half = (float)Math.Min(0.7, gap / 2);
            _lay = new bool[n];
            if (Rig.LayFlat > 0f)
            {   // the plane a wing fan spans: its own rest direction and the most spread other chain on the same anchor (Ysabeau's two
                // half-fans, or a pair of wings); a lone chain has no plane and is never laid flat
                _layN = new SVec[n];
                for (int i = 0; i < n; i++)
                {
                    if (parent[i] >= 0) continue;
                    var di = lrot[i].Rotate(axis[i]).Normalized; float best = 2f; SVec dj = default; int pj = -1;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i || parent[j] >= 0 || anchor[j] != anchor[i]) continue;
                        var d = lrot[j].Rotate(axis[j]).Normalized; float c = SVec.Dot(di, d);
                        if (c < best) { best = c; dj = d; pj = j; }
                    }
                    // one sign for both halves (lower index first): opposite normals turned the halves opposite ways when level
                    var nn = best < 0.98f ? (i < pj ? SVec.Cross(di, dj) : SVec.Cross(dj, di)) : default;
                    _layN[i] = nn.Length > 1e-3f ? nn.Normalized : default;
                }
                // more than two chains on one anchor (Ysabeau's rib fan, 4 ribs a wing, L367): every root takes ONE plane, the sum of
                // the cross products of all its anchor's chain directions (signs aligned to the most spread pair). Per-root partners
                // paired a left rib with a right one, so each rib closed in its own plane and the folded fan stayed open as a star
                for (int i = 0; i < n; i++)
                {
                    if (parent[i] >= 0) continue;
                    int cnt = 0; for (int j = 0; j < n; j++) if (parent[j] < 0 && anchor[j] == anchor[i]) cnt++;
                    if (cnt <= 2) continue;
                    SVec refN = default; float bestC = 2f; var sum = new SVec(0, 0, 0);
                    for (int a = 0; a < n; a++)
                        for (int b = a + 1; b < n; b++)
                        {
                            if (parent[a] >= 0 || parent[b] >= 0 || anchor[a] != anchor[i] || anchor[b] != anchor[i]) continue;
                            var da = lrot[a].Rotate(axis[a]).Normalized; var db = lrot[b].Rotate(axis[b]).Normalized; float c = SVec.Dot(da, db);
                            if (c < bestC) { bestC = c; refN = SVec.Cross(da, db); }
                        }
                    for (int a = 0; a < n; a++)
                        for (int b = a + 1; b < n; b++)
                        {
                            if (parent[a] >= 0 || parent[b] >= 0 || anchor[a] != anchor[i] || anchor[b] != anchor[i]) continue;
                            var cr = SVec.Cross(lrot[a].Rotate(axis[a]).Normalized, lrot[b].Rotate(axis[b]).Normalized);
                            sum = sum + (SVec.Dot(cr, refN) >= 0f ? cr : cr * -1f);
                        }
                    _layN[i] = sum.Length > 1e-3f ? sum.Normalized : default;
                }
            }
            if (Rig.Sheet > 0f) _rtip = new SVec[n];
            _downT = new float[n];   // the joint's place down its chain, 0 at the root .. 1 at the last joint (SpringRig.StiffnessTip)
            var depth = new int[n]; var root = new int[n]; var deepest = new int[n];
            for (int i = 0; i < n; i++)
            {
                depth[i] = parent[i] < 0 ? 0 : depth[parent[i]] + 1; root[i] = parent[i] < 0 ? i : root[parent[i]];
                deepest[root[i]] = Math.Max(deepest[root[i]], depth[i]);
            }
            for (int i = 0; i < n; i++) _downT[i] = deepest[root[i]] > 0 ? depth[i] / (float)deepest[root[i]] : 0f;
            _chain = new float[n]; int nroot = 0; var ord = new int[n];
            for (int i = 0; i < n; i++) { if (parent[i] < 0) ord[i] = nroot++; _chain[i] = ord[root[i]]; }
        }

        // The legs for a gown that holds them (SpringRig.HoldThighR): joint positions in holder space, before Update.
        public bool HoldsLegs => Rig.HoldThighR > 0 && Rig.HoldCalfR > 0;
        // SpringRig.UnderAlong: SpringBones feeds the pelvis every update; lying face up, the sheet runs from the collar towards it
        public void SetPelvis(SVec p) { _pelvis = p; _havePelvis = true; }
        SVec _pelvis; bool _havePelvis;
        // SpringRig.Wrap: the sheet's inward normal (anchor space) and each joint's share (its strand's place across the shoulders, squared)
        SVec _wrapN; float[] _wrapU; bool _haveWrap;
        // From the bind layout alone (the roots' offsets and first bones), so no bone-axis convention: the shoulder line is the two roots
        // furthest apart, the hang is the mean first bone square to it, and inward is from the roots' middle to the anchor, square to both
        void ReadWrap()
        {
            int n = _parent.Length; _wrapU = new float[n];
            int count = 0; for (int i = 0; i < n; i++) if (_parent[i] < 0) count++;
            if (count < 3) return;
            int a = -1, b = -1; float best = -1f;
            for (int i = 0; i < n; i++) if (_parent[i] < 0) for (int j = 0; j < n; j++) if (_parent[j] < 0) { float d = (_lpos[i] - _lpos[j]).Length; if (d > best) { best = d; a = i; b = j; } }
            var e = (_lpos[b] - _lpos[a]).Normalized; var c = new SVec(0, 0, 0); var dsum = new SVec(0, 0, 0);
            for (int i = 0; i < n; i++) if (_parent[i] < 0) { c += _lpos[i]; dsum += _lrot[i].Rotate(_axis[i]); }
            c = c * (1f / count);
            var dd = dsum - e * SVec.Dot(dsum, e); if (dd.Length < 1e-6f) return; dd = dd.Normalized;
            var v = c * -1f; v = v - e * SVec.Dot(v, e); v = v - dd * SVec.Dot(v, dd); if (v.Length < 1e-6f) return;
            _wrapN = v.Normalized; _haveWrap = true;
            float half = best / 2f;
            for (int i = 0; i < n; i++) { float t = SVec.Dot(_lpos[_root[i]] - c, e) / half; _wrapU[i] = t * t; }
        }

        public void SetLegs(SVec pelvis, SVec hipL, SVec kneeL, SVec ankleL, SVec hipR, SVec kneeR, SVec ankleR)
        {
            _hips = pelvis; _down = ((kneeL + kneeR + ankleL + ankleR) * 0.25f - pelvis).Normalized;
            _stand = Math.Max(0f, Math.Min(1f, (-_down.Y - 0.2f) / 0.4f));   // 1 = legs under her, 0 = lying or kicked up
            _legs[0] = new SCapsule { A = hipL, B = kneeL, R = Rig.HoldThighR }; _legs[1] = new SCapsule { A = kneeL, B = ankleL, R = Rig.HoldCalfR };
            _legs[2] = new SCapsule { A = hipR, B = kneeR, R = Rig.HoldThighR }; _legs[3] = new SCapsule { A = kneeR, B = ankleR, R = Rig.HoldCalfR };
            _haveLegs = true;
        }

        // Along the gown's own axis (hips to legs, so it holds lying down too) the joint's tail goes out, in its chain's direction,
        // past every leg at its height, and stays in its own sector of the ring. No nearest side and no memory: a leg can never be
        // left outside. The cloth runs straight between neighbouring joints, round the ring (the corner stands out further,
        // _half = half the widest gap between chains) and down the chain (half a segment above and below counts too).
        SVec HoldLegs(int i, SVec head, SVec next, float L, SQuat anchorRot)
        {
            var n = anchorRot.Rotate(_out[i]); n = (n - _down * SVec.Dot(n, _down)).Normalized; if (n.Length < 0.5f) return next;
            var g = SVec.Cross(_down, n); var v = next - head; float hn = SVec.Dot(head - _hips, n), hg = SVec.Dot(head - _hips, g), vn = SVec.Dot(v, n), vg = SVec.Dot(v, g);
            float need = Clear(SVec.Dot(next - _hips, _down), n, L);
            if (need > hn + vn)
            {   // a push also lifts the joint, and higher up the legs may ask for less (or more): solve for the push that clears them at the
                // height where it leaves the joint. Stepping towards it overshot and let go again every few frames (L355)
                float hh = SVec.Dot(head - _hips, _down), lo = vn, hi = Math.Max(vn, 0.98f * L);
                for (int k = 0; k < 8; k++)
                {
                    float m = (lo + hi) * 0.5f;
                    if (hn + m < Clear(hh + (float)Math.Sqrt(Math.Max(0f, L * L - m * m - vg * vg)), n, L)) lo = m; else hi = m;
                }
                need = hn + hi;
            }
            // the push builds fast and lets go slowly: over a shin lying flat, cloth pushed out also rises clear of it, and a push that
            // let go at once would start again every few frames
            float want = Math.Max(0f, need), was = _need[i];
            need = _need[i] = !_started ? want : want > was ? was + Math.Min(want - was, 3f * Step) : was - (was - want) * Math.Min(1f, 4f * Step);
            // chains that drift apart sideways leave the cloth flat across the front, with a shin through it
            // nothing but air holds cloth out: as she goes down the gown closes round her legs, it does not stand open like a bell
            float outw = Math.Max(hn + vn, need); if (_started) outw -= (outw - need) * 0.5f * (1f - _stand);
            float lim = Math.Max(0.03f, outw * 0.25f), side = Math.Max(-lim, Math.Min(lim, hg + vg));
            bool held = Math.Abs(outw - hn - vn) < 1e-6f && Math.Abs(side - hg - vg) < 1e-6f && SVec.Dot(v, _down) >= 0f;
            vn = outw < hn + vn - 1e-6f ? Math.Max(-0.98f * L, outw - hn) : Math.Max(vn, Math.Min(0.98f * L, outw - hn)); float room = (float)Math.Sqrt(Math.Max(0f, L * L - vn * vn)); vg = Math.Max(-room, Math.Min(room, side - hg));
            // always on down the gown: a joint folded back towards the waist shows the hem inside out
            var w = held ? next : head + n * vn + g * vg + _down * (float)Math.Sqrt(Math.Max(0f, L * L - vn * vn - vg * vg));
            float jr = Rig.JointRadius;
            if (w.Y < jr)
            {   // on the floor, not under it, and running outward along it (a kneeling hero's gown pools round her), towards the feet once she lies
                float dy = Math.Max(-0.999f * L, Math.Min(0.999f * L, jr - head.Y)); var nh = new SVec(n.X + _down.X, 0, n.Z + _down.Z).Normalized; var d = new SVec(w.X - head.X, 0, w.Z - head.Z);
                float dn = SVec.Dot(d, nh); if (dn < 0f) d = d - nh * dn; d = d + nh * Math.Max(0f, 0.1f * L - d.Length); d = d.Length > 1e-5f ? d.Normalized : nh;
                var onFloor = d * (float)Math.Sqrt(L * L - dy * dy) + new SVec(0, dy, 0); float e = Math.Min(1f, (jr - w.Y) / 0.04f);
                w = head + ((w - head) * (1f - e) + onFloor * e).Normalized * L;   // eased in with depth: a hem that only brushes the floor is not thrown sideways
            }
            if (_started)
            {   // and no faster than cloth moves: a hem that has to change sides as she falls sweeps there, it does not jump
                var d0 = (_cur[i] - head).Normalized; var d1 = (w - head).Normalized; float c = Math.Max(-1f, Math.Min(1f, SVec.Dot(d0, d1))), most = 4f * Step / L;
                if (Math.Acos(c) > most)
                {
                    var side1 = d1 - d0 * c; side1 = side1.Length > 1e-4f ? side1.Normalized : SVec.Cross(_down, n).Normalized;
                    w = head + (d0 * (float)Math.Cos(most) + side1 * (float)Math.Sin(most)) * L;
                    if (w.Y < jr)
                    {   // still on the floor: straight up, the way it already runs
                        float dy = Math.Max(-0.999f * L, Math.Min(0.999f * L, jr - head.Y)); var d = new SVec(w.X - head.X, 0, w.Z - head.Z);
                        if (d.Length > 1e-5f) { var up = d.Normalized * (float)Math.Sqrt(L * L - dy * dy) + new SVec(0, dy, 0); float e = Math.Min(1f, (jr - w.Y) / 0.04f); w = head + ((w - head) * (1f - e) + up * e).Normalized * L; }
                    }
                }
            }
            return w;   // still L long
        }

        // how far out along n the cloth must be at height h down the gown to clear both legs
        float Clear(float h, SVec n, float L)
        {
            float need = float.MinValue, ch = (float)Math.Cos(_half);
            // the margin is for fast legs: once she lies the cloth rests on them, close at the shins, with room for the hips at the thighs
            float thigh = 0.8f + 0.2f * _stand, calf = 0.35f + 0.65f * _stand;
            for (int k = 0; k < 4; k++)
            {
                var c = _legs[k]; float a = SVec.Dot(c.A - _hips, _down), b = SVec.Dot(c.B - _hips, _down), win = Math.Max(c.R, L * 0.5f), lo = h - win, hi = h + win, r = (c.R + Rig.JointRadius) * (k % 2 == 0 ? thigh : calf);
                float far = Math.Max(0f, Math.Max(lo - Math.Max(a, b), Math.Min(a, b) - hi)) * 2f; if (far > 0.5f) continue;   // past the leg's end the hold fades, it does not switch
                for (int e = 0; e < 2; e++)
                {
                    float t = Math.Abs(b - a) < 1e-6f ? e : Math.Max(0f, Math.Min(1f, ((e == 0 ? lo : hi) - a) / (b - a)));
                    var q = c.A + (c.B - c.A) * t - _hips; q = q - _down * SVec.Dot(q, _down);
                    float ql = q.Length, d = SVec.Dot(q, n), cd = ql > 1e-5f ? d / ql : 0f;
                    need = Math.Max(need, d + r - far); if (cd > 0f) need = Math.Max(need, (ql + r) / ch * Math.Min(1f, cd / ch) - far);
                }
            }
            return need;
        }
        readonly float[] _downT;
        readonly float[] _chain;             // the chain's place among the roots (SpringRig.Flutter phase)
        float _flTime, _flSpeed, _flTarget;  // SpringRig.Flutter: clock, eased holder speed, the speed Carry last saw

        // Only for rigs on the cape system (Hang, Sheet, Segments or Under): every other chain steps exactly as before it shipped.
        bool Blends => Interpolate && (Rig.Hang > 0 || Rig.Sheet > 0 || Rig.Segments > 0 || Rig.Under > 0);
        public void Reset() { _under = false; _lowT = 0f; _foldT = 0f; _tiltT = 0f; _spreadT = 0f; _strikeT = 0f; _menuT = Menu && Rig.MenuPose > 0f ? 1f : 0f; _layNow = false; _layOn = false; _started = false; _acc = 0; _havePrev = false; _yld[0] = 0f; _yld[1] = 0f; _swPn = 0; _swVel = false; }

        // Frame-rate independence (cape system, CAPE_SYSTEM.md 3): a frame that runs several fixed steps used to run all of them on the
        // frame's one pose, so at 12-20 fps the body jumped a whole frame at the first step and stood still for the rest: the cloth
        // met a leg that had teleported into it and the same clip gave different cloth at 12, 20 and 60 fps (tips 5-13 cm apart on
        // average, up to 73 cm). Step k of n now sees the pose (anchors and colliders) blended (k+1)/n of the way from the last
        // stepped frame to this one. One step a frame (60 fps, the parity fixtures) is unchanged.
        public static bool Interpolate = true;
        bool _havePrev;
        bool _under;                         // SpringRig.Under: the hero lies on his back on this cape (sticky between steps)
        SQuat[] _pRot, _iRot; SVec[] _pPos, _iPos; SCapsule[] _pCaps, _iCaps;
        static SQuat Nlerp(SQuat a, SQuat b, float t)
        {
            if (a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W < 0) b = new SQuat(-b.X, -b.Y, -b.Z, -b.W);
            return new SQuat(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t).Normalized;
        }
        void KeepPose(SQuat[] anchorRot, SVec[] anchorPos, SCapsule[] caps, int nCaps)
        {
            if (!Blends) return;
            if (_pRot == null || _pRot.Length != anchorRot.Length) { _pRot = new SQuat[anchorRot.Length]; _iRot = new SQuat[anchorRot.Length]; _pPos = new SVec[anchorPos.Length]; _iPos = new SVec[anchorPos.Length]; }
            if (_pCaps == null || _pCaps.Length < nCaps) { _pCaps = new SCapsule[nCaps]; _iCaps = new SCapsule[nCaps]; }
            Array.Copy(anchorRot, _pRot, anchorRot.Length); Array.Copy(anchorPos, _pPos, anchorPos.Length); Array.Copy(caps, _pCaps, nCaps);
            _pn = nCaps; _havePrev = true;
        }
        int _pn;

        // World inertia (GEAR_PHYSICS.md 5). The chains are simulated in the hero holder's space, so the holder's own motion
        // (the battle's run-in and knockback, turning, the hero page spin) never reached the cloth: a running hero's cape
        // hung like a board. The holder moved from its last frame to this one: a point held still in the world moves from p
        // to r * p + t in holder space. Carry moves the simulated tails (and their history, so no velocity is invented) that
        // far times Rig.Inertia, then the normal steps pull them back with their stiffness: the cloth trails a run, flicks on
        // a knockback and swings out on a spin. Call it once per frame before Update; it does nothing at Inertia 0, before
        // the first step, or for a jump the holder did not travel (CarryLimit: a spawn, a teleport, a snapped turn).
        public const float CarryMaxMove = 0.5f, CarryMaxTurnDeg = 60f;
        public static bool CarryLimit(SQuat r, SVec t) =>
            t.Length <= CarryMaxMove && Math.Abs(r.W) >= (float)Math.Cos(CarryMaxTurnDeg * Math.PI / 360.0);
        public void Carry(SQuat r, SVec t, float dt = 0f)
        {
            if (dt > 0f && CarryLimit(r, t)) _flTarget = t.Length / dt;   // SpringRig.Flutter's speed
            float s = Rig.Inertia;
            if (s <= 0f || !_started || !CarryLimit(r, t)) return;
            float tl = t.Length, cap = Rig.MaxPull * dt;   // SpringRig.MaxPull: the travel carried is capped at MaxPull m/s
            if (cap > 0f && tl > cap) t = t * (cap / tl);
            for (int i = 0; i < _cur.Length; i++)
            {
                _cur[i] = _cur[i] + (r.Rotate(_cur[i]) + t - _cur[i]) * s;
                _prev[i] = _prev[i] + (r.Rotate(_prev[i]) + t - _prev[i]) * s;
            }
        }

        // anchorRot/anchorPos: the chain roots' parents in model space (after the clip and RigExtras).
        // Returns the number of fixed steps run (0 when the frame was shorter than a step: the bones are re-aimed).
        public int Update(float dt, SQuat[] anchorRot, SVec[] anchorPos, SCapsule[] caps, int nCaps, bool kinematic)
        {
            StepsTaken = 0;
            if (Rig.ArmYield > 0f) SweepSpeeds(dt);
            if (kinematic) { Solve(anchorRot, anchorPos, caps, nCaps, 0f, true); _started = false; _havePrev = false; return 0; }
            if (!_started || dt > ResetDt || dt < 0)
            {
                _started = false; _acc = 0;
                Solve(anchorRot, anchorPos, caps, nCaps, Step, false); _started = true;
                KeepPose(anchorRot, anchorPos, caps, nCaps);
                return StepsTaken = 1;
            }
            _acc += dt; int steps = 0;
            int due = 0; float a = _acc; while (a >= Step - 1e-7f && due < MaxSteps) { a -= Step; due++; }   // the loop below runs this many
            bool blend = Blends && _havePrev && due > 1 && _pn == nCaps && _pRot.Length == anchorRot.Length;
            while (_acc >= Step - 1e-7f && steps < MaxSteps)
            {
                if (blend && steps < due - 1)
                {
                    float t = (steps + 1f) / due;
                    for (int i = 0; i < anchorRot.Length; i++) { _iRot[i] = Nlerp(_pRot[i], anchorRot[i], t); _iPos[i] = _pPos[i] + (anchorPos[i] - _pPos[i]) * t; }
                    for (int i = 0; i < nCaps; i++) _iCaps[i] = new SCapsule { A = _pCaps[i].A + (caps[i].A - _pCaps[i].A) * t, B = _pCaps[i].B + (caps[i].B - _pCaps[i].B) * t, R = caps[i].R };
                    Solve(_iRot, _iPos, _iCaps, nCaps, Step, false);
                }
                else Solve(anchorRot, anchorPos, caps, nCaps, Step, false);
                _acc -= Step; steps++;
            }
            if (steps == MaxSteps) _acc = 0;
            if (steps > 0) KeepPose(anchorRot, anchorPos, caps, nCaps);
            if (steps == 0) Aim(anchorRot, anchorPos);
            return StepsTaken = steps;
        }

        // The share of SpringRig.LieGravity for a chain whose animated root-to-tip direction has this height (sine of its elevation).
        static readonly float LieSin = (float)Math.Sin(SpringRig.LieGravityFull * Math.PI / 180.0);
        public static float LieGravityShare(float sinElevation)
        {
            float u = Math.Max(0f, Math.Min(1f, sinElevation / LieSin)); return u * u * (3f - 2f * u);
        }

        void Solve(SQuat[] anchorRot, SVec[] anchorPos, SCapsule[] caps, int nCaps, float dt, bool kinematic)
        {
            if (Rig.SpinCarry > 0 && _parent.Length > 0)
            {   // a fast turn of the clip takes the cloth along: without it his body turned through the cape (Stormbearer's Tempest)
                var r0 = anchorRot[_anchor[0]]; var o = anchorPos[_anchor[0]] + r0.Rotate(_lpos[0]);
                if (_started && !kinematic)
                {
                    var d = r0 * _spinR.Inverse; float y = 2f * (float)Math.Atan2(d.Y, d.W), pi = (float)Math.PI;
                    if (y > pi) y -= 2f * pi; else if (y < -pi) y += 2f * pi;
                    if (Math.Abs(y) < 1f)   // more than 57 degrees in a step is a cut
                    {
                        float a = y * Rig.SpinCarry * 0.5f; var q = new SQuat(0, (float)Math.Sin(a), 0, (float)Math.Cos(a));
                        for (int i = 0; i < _cur.Length; i++) { _cur[i] = o + q.Rotate(_cur[i] - o); _prev[i] = o + q.Rotate(_prev[i] - o); }
                    }
                }
                _spinR = r0;
            }
            float gf = 1f, upright = 1f;   // upright: the same measure, not eased (SpringRig.Wrap holds only while he stands)
            if (Rig.GravityFull > Rig.GravityFrom && _parent.Length > 0)
            {   // how upright: the first chain root's height in holder space (GEAR_PHYSICS.md 2; the kit skeleton's cape root stands
                // at 1.09-1.29 m and is under 1.0 m in every kneel, lunge and slump)
                var h0 = anchorPos[_anchor[0]] + anchorRot[_anchor[0]].Rotate(_lpos[0]);
                float u = Math.Max(0f, Math.Min(1f, (h0.Y - Rig.GravityFrom) / (Rig.GravityFull - Rig.GravityFrom)));
                float target = u * u * (3f - 2f * u); upright = target;
                if (Rig.GravityLie > 0)
                {   // he goes down: the cloth comes down with its root instead of hanging in the air above him (Ulfgar's cape reared
                    // 0.7 m over his back for half a second in Defeat_Slump). A jump of 20 cm in a step is a cut, not a fall.
                    float dy = h0.Y - _rootY; _rootY = h0.Y;
                    if (_started && !kinematic && dy < 0f && dy > -0.2f)
                    {
                        var f = new SVec(0, dy * (1f - target), 0);
                        for (int i = 0; i < _cur.Length; i++) { _cur[i] += f; _prev[i] += f; }
                    }
                }
                if (Rig.GravityLie > 0)
                {   // and back on once the hero lies (SpringRig.GravityLie): the cloth settles on him instead of keeping its last shape
                    float v = Math.Max(0f, Math.Min(1f, (Rig.GravityLie + SpringRig.GravityLieFade - h0.Y) / SpringRig.GravityLieFade));
                    target = Math.Max(target, v * v * (3f - 2f * v) * SpringRig.GravityLieShare);
                }
                _gf = !_started || kinematic ? target : _gf + (target - _gf) * Math.Min(1f, dt * 8f);
                gf = _gf;
            }
            float drag = Rig.Drag, stiff = Rig.Stiffness * dt, grav = Rig.Gravity * dt * gf, jr = Rig.JointRadius;
            float cosMax = Rig.MaxAngle > 0 ? (float)Math.Cos(Rig.MaxAngle * Math.PI / 180.0) : -2f;
            float fl = 0f;   // SpringRig.Flutter, this step
            if (Rig.Flutter > 0f && _started && !kinematic)
            {
                _flSpeed += (_flTarget - _flSpeed) * Math.Min(1f, dt * 8f); _flTime += dt;
                fl = Rig.Flutter * Rig.Gravity * dt * (0.2f + 0.05f * _flSpeed);
            }
            float band = Rig.FloorBand;
            if ((Rig.Wrap > 0f || Rig.Bow > 0f) && _wrapU == null) ReadWrap();
            if (_layN != null && !_haveBack) ReadBack(anchorRot);   // every path, Low quality (kinematic) too: its fold needs the back (L367)
            if (Rig.Under > 0f && band > 0f && !kinematic) _under = UnderBody(anchorRot, anchorPos);
            else _under = false;
            float sag = 0f;                      // SpringRig.LieGravity: how far the stiffness gives way to it, 0 unless the chain points up
            if (Rig.LieGravity > 0f && _parent.Length > 0)
            {
                float up = LieGravityShare(anchorRot[_anchor[0]].Normalized.Rotate(_lieSpan).Y / _lieSpanL);
                if (up > 0f) { grav += Rig.LieGravity * up * dt; sag = Rig.LieGravity * up / Math.Max(1e-3f, Rig.Stiffness); }
            }
            if (Rig.LowHang > 0f && kinematic) sag += Rig.LowHang * Rig.Gravity * gf / Math.Max(1e-3f, Rig.Stiffness);   // a chain on Low hangs where it would come to rest (L474)
            bool layNow = false;
            if (_layN != null)
            {   // SpringRig.LayFlat: how long the hero has been low (any root, or Under); Low quality (kinematic) lays at once
                bool low = false; for (int j = 0; j < _parent.Length && !low; j++) if (_parent[j] < 0 && LayGroup(j, anchorRot, anchorPos)) low = true;
                _lowT = low ? _lowT + dt : 0f; layNow = low && (kinematic || _under && Lying || _layOn || _lowT >= LayDelay - 1e-4f); _layOn = layNow; _layNow = layNow;
                int fr = 0; while (fr < _parent.Length && _parent[fr] >= 0) fr++;
                // ...and as she tips onto her back while falling (latched: it never reopens): the fan closes with the fall itself, so the
                // game's slower fall (L364) cannot catch it half open
                // ...measured from her last pose before the clip (re-read every update until Lying): the back read once from the first pose
                // is the BIND pose in the game, where her upper spine sits 31 deg off the clips' stance, so a stand read +0.52 and the mid-fall
                // tip never reached TiltFrom (confirm build 49362880907, L367); the lying test (Under) keeps the first reading
                if (!Lying && fr < _parent.Length) { var bt = Level(anchorRot[_anchor[fr]]); if (bt.Length > 1e-4f) { _backT = bt.Normalized; _haveBackT = true; } }
                float back = _haveBackT && fr < _parent.Length ? -anchorRot[_anchor[fr]].Rotate(_backT).Y : 0f; _bk = back;
                bool spread = Rig.LieSpread > 0f;   // SpringRig.LieSpread: no lying fold; the fan levels as she tips over (LevelBy)
                _spreadT = spread && Lying && _haveBackT ? Math.Max(_spreadT, Math.Min(1f, Math.Max(0f, (back - LieFrom) / (LieTo - LieFrom)))) : 0f;
                _tiltT = Lying && _haveBackT && !spread ? Math.Max(_tiltT, Math.Min(1f, Math.Max(0f, (back - TiltFrom) / (TiltTo - TiltFrom)))) : 0f;
                _foldT = Lying && _haveBack && !spread && (layNow || _foldT > 0f) ? (kinematic ? FoldTime : Math.Min(FoldTime, _foldT + dt)) : 0f;
                _strikeT = Striking && Rig.StrikeFold > 0f && !Lying ? (kinematic ? FoldTime : Math.Min(FoldTime, _strikeT + dt * FoldTime / Rig.StrikeFold)) : kinematic ? 0f : Math.Max(0f, _strikeT - dt * FoldTime / Math.Max(Rig.StrikeFold, 1e-3f));
                if (Rig.MenuPose > 0f) _menuT = Menu && !Striking && !Lying ? (kinematic ? 1f : Math.Min(1f, _menuT + dt / MenuEase)) : kinematic ? 0f : Math.Max(0f, _menuT - dt / MenuEase);
            }
            if (Rig.ArmYield > 0f && _sweepSg != null) ArmYield(anchorRot, anchorPos, kinematic);
            for (int i = 0; i < _parent.Length; i++)
            {
                SQuat pr; SVec pp;
                if (_parent[i] < 0) { pr = anchorRot[_anchor[i]]; pp = anchorPos[_anchor[i]]; }
                else { pr = _rot[_parent[i]]; pp = _head[_parent[i]]; }
                var head = pp + pr.Rotate(_lpos[i]);
                var restR = RestOf(pr, i);
                float L = _len[i]; Hit[i] = 0;
                if (band > 0) _arot[i] = ((_parent[i] < 0 ? anchorRot[_anchor[i]] : _arot[_parent[i]]) * _lrot[i]).Normalized;
                var boneDir = restR.Rotate(_axis[i]); var restDir = Rig.HangItem > 0f ? new SVec(0, -L, 0) : boneDir;   // HangItem: a held item on its handle
                // Lying on the floor (the floor = holder y 0, as ChainKinds.Ground; L043): a joint whose head is on the floor
                // and whose rest direction points into it (or whose parent already lies flat) aims along the floor at
                // joint-radius height, heading as the animation alone would point it (steady across neighbouring chains; the
                // simulated parents' bends made headings swing and the sheet tear), and meets only the floor - not the limbs
                // lying on it. A cape under a hero on its back then lies on the floor instead of 0.5 m inside it.
                // LieHeight (gear batch 2, L251): a part that curls up off the floor at rest (a long curled tail) has joints
                // right at the band, so the band alone flipped it curled/flat in the idle, and without the band the curl stood
                // up out of a lying body. With LieHeight the floor rule is off while the chain root is above it (the hero
                // stands: the curl keeps its shape on the plain ground) and holds for the WHOLE chain once the root is below it
                // (the hero lies: every joint comes down to the floor and runs along it).
                bool lie = Rig.LieHeight > 0 && (_parent[i] < 0 ? head.Y < Rig.LieHeight : _lie[_parent[i]]);
                _lie[i] = lie;
                // LayFlat (Ysabeau's fan, wing pass 2026-12-13): while the hero lies, a wing turns as ONE piece about its root so the
                // fan's plane faces up, and keeps its whole shape. The floor rule aims each bone along the floor by its own heading
                // and left a fan that pointed into the floor edge-on: a thin plank in Death01 (build 49193002244); the animated rest
                // instead stood the fan up off her back (owner must-fix 2026-12-02 "her wing props up").
                _lay[i] = _layN != null && (_parent[i] < 0 ? _layN[i].Length > 0.5f && (Rig.LieSpread > 0f && Lying ? _spreadT > 0f : layNow && LayGroup(i, anchorRot, anchorPos) || FoldAmount() > 0f) : _lay[_parent[i]]);
                if (_lay[i])
                {
                    var ql = _parent[i] < 0 ? LayRot(anchorRot[_anchor[i]], restR, i) : LayChild(restR, i, head);
                    var tl = head + ql.Rotate(_axis[i]);
                    if (_spreadT > 0f)
                    {   // SpringRig.LieSpread: a joint that would end under the lying height ends on it instead, its heading kept, so the
                        // levelled fan comes to rest spread on the ground (her wing roots end 5 cm under the floor on her back)
                        var sd = (tl - head).Normalized;
                        // ...and one that would end above it comes down to it as the spread completes (the cap falls from LieCap
                        // metres over the lying height to none): a pleated fan's ribs stand to both sides of its plane, so levelling
                        // the plane left some ribs 15 cm up and the sail between dipping under the ground in strips (real build
                        // 50779383497, L367 pass 20)
                        float st = _spreadT * _spreadT * (3f - 2f * _spreadT), want = tl.Y < Rig.LieSpread ? Rig.LieSpread : Math.Min(tl.Y, Rig.LieSpread + (1f - st) * LieCap);
                        if (want != tl.Y)
                        {
                            // pressed down, a rib never points steeper than LieSlope: straight down it has no heading left to keep and
                            // the bones after it hang under the floor
                            float dy = Math.Max(want < tl.Y ? -LieSlope : -1f, Math.Min(1f, (want - head.Y) / L)), hl = (float)Math.Sqrt(sd.X * sd.X + sd.Z * sd.Z);
                            if (hl > 1e-4f) { float k = (float)Math.Sqrt(1f - dy * dy) / hl; sd = new SVec(sd.X * k, dy, sd.Z * k); }
                        }
                        ql = (SQuat.FromTo(ql.Rotate(_axis[i]), sd) * ql).Normalized; tl = head + sd * L;
                    }
                    _prev[i] = tl; _cur[i] = tl; _flat[i] = false;
                    if (_rtip != null) _rtip[i] = tl;
                    _rot[i] = ql; _head[i] = head; Local[i] = (pr.Inverse * ql).Normalized;
                    continue;
                }
                bool flat = band > 0 && (_under || (Rig.LieHeight > 0 ? lie : head.Y < jr + band && (restDir.Y < 0 || _parent[i] >= 0 && _flat[_parent[i]])));
                _flat[i] = flat;
                if (flat)
                {
                    var ad = _arot[i].Rotate(_axis[i]); var hz = new SVec(ad.X, 0, ad.Z); float hl = hz.Length;
                    if (_under && Rig.UnderAlong > 0f && _havePelvis && hl > 1e-4f * L)
                    {   // SpringRig.UnderAlong (L454): towards the pelvis, not the animated heading
                        var a0 = anchorPos[_anchor[_root[i]]]; var bv = new SVec(_pelvis.X - a0.X, 0, _pelvis.Z - a0.Z); float bl = bv.Length;
                        if (bl > 1e-4f) { float k = Math.Min(1f, Rig.UnderAlong); hz = hz * ((1f - k) / hl) + bv * (k / bl); hl = hz.Length; }
                    }
                    if (hl > 1e-4f * L)
                    {
                        float sy = Math.Min(0.95f, Math.Max(-0.95f, (jr - head.Y) / L));
                        restDir = (hz * (1f / hl) * (float)Math.Sqrt(1f - sy * sy) + new SVec(0, sy, 0)) * L;
                    }
                }
                if (Rig.Hang > 0f && !flat) restDir = HangDir(restDir, L, Rig.Hang);   // cape system (SpringRig.Hang); the swing limit below follows it
                if ((Rig.Wrap > 0f || Rig.Bow > 0f) && !flat && _haveWrap)
                {   // SpringRig.Wrap: the outer strands come round the sides; SpringRig.Bow: the middle ones stand back off him
                    float k = Rig.Wrap * _wrapU[i] - Rig.Bow * (1f - Math.Min(1f, _wrapU[i]));
                    if (k != 0f) restDir = (restDir + anchorRot[_anchor[_root[i]]].Rotate(_wrapN) * (k * upright * _downT[i] * L)).Normalized * L;
                }
                if (_rtip != null) _rtip[i] = head + restDir;
                // LieHeight without a FloorBand (wings, L253): while the hero lies the chain goes straight to its animated rest and
                // holds it, with no swing limit and no colliders - the part lies exactly as it did before it had chains. Laying a
                // wing flat needs a heading, and a wing that points almost straight into the floor has none worth trusting: the
                // game and the preview disagreed on which side its membrane fell (real build 47519730666).
                bool hold = lie && band <= 0f && !kinematic && _started;
                if (hold)
                {
                    var eased = head + restDir;   // snap: the clip tour measures two frames after a jump, an ease read as a wrong pose (L253)
                    eased = head + (eased - head).Normalized * L;
                    _prev[i] = eased; _cur[i] = eased;
                    var qh = (SQuat.FromTo(boneDir, eased - head) * restR).Normalized;
                    _rot[i] = qh; _head[i] = head; Local[i] = (pr.Inverse * qh).Normalized;
                    continue;
                }
                SVec next; bool laid = false;   // laid along the floor on Low (below): past the swing limit by design
                if (kinematic || !_started)
                {
                    next = head + restDir;
                    if (sag > 0f) next = next + new SVec(0, -sag * L, 0);   // where stiffness and LieGravity balance: Low quality has no steps to fall in
                    float layW = 0f;   // a gown lies on Low only once the body is down, eased in: by bone height a standing hem whose tips touched the floor lay and
                    // stood up again from frame to frame (24 cm flicks in Ansel's Idle on Low, build 51234891080, L529)
                    if (Rig.FloorRoll > 0f) layW = Rig.LayBelow > 0f ? Math.Min(1f, Math.Max(0f, (Rig.LayBelow - anchorPos[_anchor[_root[i]]].Y) / LayRamp)) * Math.Min(1f, Math.Max(0f, (jr - next.Y) / (LayTip * L)))
                                                                : head.Y < jr + 0.5f * L ? 1f : 0f;
                    if (kinematic && Rig.LowHang > 0f && (Rig.FloorGrip > 0f || layW > 0f) && band <= 0f && next.Y < jr)   // a gown bone only once it is low enough to lie (standing, its hem would flare out like a bell)
                    {   // ...but a chain that rests on the floor on High lies along it on Low: hung straight down from a hand on the floor, the
                        // floor pushed every link back up and the chain stood in a column under the ball (Bastian Low, build 51145124346, L506)
                        var hz = new SVec(restDir.X, 0, restDir.Z); float hl = hz.Length;
                        if (hl < 1e-3f * L && _parent[i] >= 0) { var pd = _rot[_parent[i]].Rotate(_axis[_parent[i]]); hz = new SVec(pd.X, 0, pd.Z); hl = hz.Length; }
                        if (Rig.FloorRoll > 0f)
                        {   // a gown on the floor lies out along its chain's own direction round the body (as HoldLegs keeps it): laid along its
                            // kneeling pose a side hem bone pointed round the ring, HoldLegs pulled it back into its sector and the robe folded its
                            // gold hem under itself at the sides (Ansel Low, Defeat, L528)
                            var o = anchorRot[_anchor[_root[i]]].Rotate(_out[i]); o = new SVec(o.X, 0, o.Z);
                            if (o.Length > 0.3f) { hz = o.Normalized; hl = 1f; }
                        }
                        if (hl > 1e-4f * L)
                        {
                            float sy = Math.Min(0.95f, Math.Max(-0.95f, (jr - head.Y) / L));
                            var lay = head + (hz * (1f / hl) * (float)Math.Sqrt(1f - sy * sy) + new SVec(0, sy, 0)) * L; next = layW >= 1f || Rig.FloorRoll <= 0f ? lay : head + Turn((next - head).Normalized, (lay - head).Normalized, layW) * L; laid = Rig.FloorRoll > 0f;
                        }
                    }
                }
                else
                {
                    float sI = Rig.StiffnessTip > 0f ? (Rig.Stiffness + (Rig.StiffnessTip - Rig.Stiffness) * _downT[i]) * dt : stiff;
                    float dI = Rig.DragTip > 0f ? Rig.Drag + (Rig.DragTip - Rig.Drag) * _downT[i] : drag;
                    next = _cur[i] + (_cur[i] - _prev[i]) * (1f - dI) + restDir * (sI / L) + new SVec(0, -grav, 0);
                    if (fl > 0f) next = next + new SVec(0, fl * _downT[i] * _downT[i] * (float)Math.Sin(_flTime * SpringRig.FlutterHz - _downT[i] * 3f + _chain[i] * 1.7f), 0);
                }
                next = head + (next - head).Normalized * L;
                if (cosMax > -1.5f && !laid)
                {   // swing limit (physics standard): a teleporting clip root (a dash) can't whip the chain past MaxAngle
                    var d = (next - head) * (1f / L); var r = restDir * (1f / L); float c = SVec.Dot(d, r);
                    if (c < cosMax)
                    {
                        var perp = (d - r * c).Normalized; float sin = (float)Math.Sqrt(Math.Max(0f, 1f - cosMax * cosMax));
                        if (perp.Length < 0.5f) perp = SVec.Cross(r, new SVec(1, 0, 0)).Normalized;
                        next = head + (r * cosMax + perp * sin) * L; Hit[i] |= HitClamp;
                    }
                }
                bool grounded = Collide(ref next, head, L, jr, flat, caps, nCaps, i);
                float grip = grounded && _started && !kinematic ? Rig.FloorGrip : 0f;
                if (grip > 0f)
                {   // friction (SpringRig.FloorGrip): a joint on the floor keeps most of its place there, so a heavy end comes to rest
                    next = new SVec(next.X + (_cur[i].X - next.X) * grip, next.Y, next.Z + (_cur[i].Z - next.Z) * grip);
                    next = head + (next - head).Normalized * L;
                }
                if (_haveLegs && HoldsLegs) next = HoldLegs(i, head, next, L, anchorRot[_anchor[_root[i]]]);
                // LayFlat: a fan not yet laid keeps its tips above the floor (a half-fan pointed 35 cm into the floor in the wait before
                // it laid: build 49204717333 death-2, L364), also from a root on the floor under her back (49215411637 death-2, L366)
                if (_layN != null && next.Y < jr) { next = new SVec(next.X, jr, next.Z); next = head + (next - head).Normalized * L; }
                if (!kinematic)
                {
                    _prev[i] = _started ? _cur[i] + (next - _cur[i]) * grip : next;
                    _cur[i] = next;
                }
                var q = FloorRoll(i, Orient(i, restR, boneDir, next - head), head, next, jr);
                _rot[i] = q; _head[i] = head;
                Local[i] = (pr.Inverse * q).Normalized;
            }
            if (Rig.Sheet > 0f && !kinematic) SheetPass(anchorRot, anchorPos, caps, nCaps, jr);
        }

        // SpringRig.FloorRoll (gear_sim.mjs floorRoll): a bone low over the floor turns about its own length so its ring tangent lies level.
        // A swing (FromTo) keeps the roll the body's lean gave the chain: kneeling and falling the tangent stood near upright, and the
        // cloth between two chains went under the ground while the bones sat on it (L528). A near-upright bone is left alone: every
        // tangent of it is near level already, and the one exactly level is a quarter turn away.
        SQuat FloorRoll(int i, SQuat q, SVec head, SVec next, float jr)
        {
            if (_side == null || _side[i].Length < 0.5f) return q;
            float f = Math.Min(1f, Math.Max(0f, 1f - (next.Y - jr) / FloorRollBand)) * Math.Min(1f, Rig.FloorRoll); if (f <= 0f) return q;
            var a = (next - head).Normalized; var s = q.Rotate(_side[i]); s = (s - a * SVec.Dot(s, a)).Normalized;
            var tg = SVec.Cross(a, new SVec(0, 1, 0)); if (tg.Length < 1e-3f) return q; tg = tg.Normalized; if (SVec.Dot(tg, s) < 0f) tg = tg * -1f;
            float k = f * Math.Min(1f, Math.Abs(s.Y) / FloorRollTip); if (k <= 0f) return q;
            float ang = (float)Math.Atan2(SVec.Dot(SVec.Cross(s, tg), a), SVec.Dot(s, tg)) * k, sn = (float)Math.Sin(ang / 2);
            return (new SQuat(a.X * sn, a.Y * sn, a.Z * sn, (float)Math.Cos(ang / 2)) * q).Normalized;
        }

        // Push joint i's tail (next) out of the capsules (two passes): the tip as a point, or with SpringRig.Segments the whole bone
        // head -> next (rotated about its head so its closest point clears; contact in the bone's first quarter falls back to the tip).
        bool Collide(ref SVec next, SVec head, float L, float jr, bool flat, SCapsule[] caps, int nCaps, int i)
        {
            bool grounded = false, seg = Rig.Segments > 0f;
            for (int it = 0; it < CollisionPasses; it++)
            for (int k = 0; k < nCaps; k++)
            {
                if (flat && caps[k].R < ChainKinds.GroundR * 0.5f) continue;
                var ab = caps[k].B - caps[k].A; float abl = SVec.Dot(ab, ab);
                if (seg && caps[k].R < ChainKinds.GroundR * 0.5f)
                {
                    var d1 = next - head; var r0 = head - caps[k].A;
                    float a = SVec.Dot(d1, d1), f = SVec.Dot(ab, r0), c1 = SVec.Dot(d1, r0), b = SVec.Dot(d1, ab), su, tu;
                    if (abl <= 1e-12f) { tu = 0f; su = a > 1e-12f ? Clamp01(-c1 / a) : 0f; }
                    else
                    {
                        float den = a * abl - b * b; su = den > 1e-12f ? Clamp01((b * f - c1 * abl) / den) : 0f; tu = (b * su + f) / abl;
                        if (tu < 0f) { tu = 0f; su = a > 1e-12f ? Clamp01(-c1 / a) : 0f; } else if (tu > 1f) { tu = 1f; su = a > 1e-12f ? Clamp01((b - c1) / a) : 0f; }
                    }
                    var cp = head + d1 * su; var cc = caps[k].A + ab * tu; var sv = cp - cc; float sl = sv.Length, sr = caps[k].R + jr;
                    if (sl < sr && su >= 0.25f)
                    {
                        var tgt = cc + (sl > 1e-9f ? sv * (1f / sl) : (next - cc).Normalized) * sr;
                        next = head + (tgt - head).Normalized * L; Hit[i] |= HitBody;
                        continue;
                    }
                }
                float t = abl > 1e-12f ? Math.Max(0f, Math.Min(1f, SVec.Dot(next - caps[k].A, ab) / abl)) : 0f;
                var c = caps[k].A + ab * t; float rr = caps[k].R + jr; var dv = next - c; float dl = dv.Length;
                if (dl < rr)
                {
                    next = c + (dl > 1e-9f ? dv * (1f / dl) : new SVec(0, 0, 0)) * rr;
                    next = head + (next - head).Normalized * L;
                    if (caps[k].R >= ChainKinds.GroundR * 0.5f) { grounded = true; Hit[i] |= HitGround; } else Hit[i] |= HitBody;
                }
            }
            return grounded;
        }
        // SpringRig.Hang: a rest direction that points above the drape cone (less than HangDeg below level: the body pitched, as in the roll's
        // dive, a lunge or lying face down) is turned down toward the cone by Hang, keeping its heading; one pointing almost straight up has no
        // heading worth keeping and blends to straight down. Standing and running poses point further down than the cone and are untouched,
        // so a cape keeps its own drape there (a rule that touches only the poses it fixes, L255). 15 degrees: 30 and 50 parted the strands
        // in the roll and the slump (cape_measure.mjs gap 18-50 cm against 12-19).
        public const float HangDeg = 15f;
        static readonly float HangSin = -(float)Math.Sin(HangDeg * Math.PI / 180.0), HangEl = (float)Math.Asin(HangSin);
        public static SVec HangDir(SVec d, float L, float hang)
        {
            float u = d.Y / L;
            if (u <= HangSin) return d;
            var hz = new SVec(d.X, 0, d.Z); float hl = hz.Length; SVec t;
            if (hl > 0.2f * L)
            {
                float e = (float)Math.Asin(Math.Max(-1f, Math.Min(1f, u))), el = e + (HangEl - e) * hang;
                t = hz * ((float)Math.Cos(el) / hl) + new SVec(0, (float)Math.Sin(el), 0);
            }
            else
            {
                t = d * ((1f - hang) / L) + new SVec(0, -hang, 0); float tl = t.Length;
                if (tl < 1e-4f) return d; t = t * (1f / tl);
            }
            return t * L;
        }
        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        // SpringRig.Sheet (cape system): neighbouring chains of one sheet held together. Pairs (same bone index of two consecutive chains on
        // one anchor whose roots stand within SheetLink) are found on the first step, with their rest spacing. Each step: a pair opened past
        // SheetStretch x rest is drawn together, a pair that crossed (less than SheetOrder x rest across the sheet's own rest direction) is
        // pushed back to its side; then every bone is re-aimed at its moved tail, lengths kept, colliders applied again. History is kept, so
        // the correction carries on as motion, like cloth (position-based).
        int[] _pa, _pb; float[] _pd; SVec[] _rtip;
        void SheetPass(SQuat[] anchorRot, SVec[] anchorPos, SCapsule[] caps, int nCaps, float jr)
        {
            int n = _parent.Length;
            if (_pa == null)
            {
                var pa = new System.Collections.Generic.List<int>(); var pb = new System.Collections.Generic.List<int>(); var pd = new System.Collections.Generic.List<float>();
                int prev = -1;
                for (int i = 0; i <= n; i++)
                {
                    if (i < n && _parent[i] >= 0) continue;
                    if (prev >= 0 && i < n && _anchor[prev] == _anchor[i] && (_head[prev] - _head[i]).Length < SpringRig.SheetLink)
                    {
                        int na = i - prev, nb = 1; while (i + nb < n && _parent[i + nb] >= 0) nb++;
                        for (int k = 0; k < Math.Min(na, nb); k++) { pa.Add(prev + k); pb.Add(i + k); pd.Add(Math.Max(1e-3f, (_cur[i + k] - _cur[prev + k]).Length)); }
                    }
                    prev = i;
                }
                _pa = pa.ToArray(); _pb = pb.ToArray(); _pd = pd.ToArray();
                return;
            }
            float sh = Rig.Sheet * 0.5f;
            for (int p = 0; p < _pa.Length; p++)
            {
                int a = _pa[p], b = _pb[p]; float d0 = _pd[p];
                var dv = _cur[b] - _cur[a]; float d = dv.Length;
                if (d > d0 * SpringRig.SheetStretch && d > 1e-6f) { var corr = dv * ((d - d0 * SpringRig.SheetStretch) / d * sh); _cur[a] = _cur[a] + corr; _cur[b] = _cur[b] - corr; }
                var rv = _rtip[b] - _rtip[a]; float rl = rv.Length;
                if (rl > 1e-6f)
                {
                    var u = rv * (1f / rl); dv = _cur[b] - _cur[a]; float along = SVec.Dot(dv, u), min = d0 * SpringRig.SheetOrder;
                    if (along < min) { var push = u * ((min - along) * sh); _cur[a] = _cur[a] - push; _cur[b] = _cur[b] + push; }
                }
            }
            for (int i = 0; i < n; i++)
            {
                if (_lie[i] && Rig.FloorBand <= 0f || _lay[i]) continue;   // the lying hold / the laid-flat fan keeps its pose
                SQuat pr; SVec pp;
                if (_parent[i] < 0) { pr = anchorRot[_anchor[i]]; pp = anchorPos[_anchor[i]]; }
                else { pr = _rot[_parent[i]]; pp = _head[_parent[i]]; }
                var head = pp + pr.Rotate(_lpos[i]); var restR = RestOf(pr, i); float L = _len[i];
                var next = head + (_cur[i] - head).Normalized * L;
                Collide(ref next, head, L, jr, _flat[i], caps, nCaps, i);
                _cur[i] = next;
                var q = (SQuat.FromTo(restR.Rotate(_axis[i]), next - head) * restR).Normalized;
                _rot[i] = q; _head[i] = head; Local[i] = (pr.Inverse * q).Normalized;
            }
        }

        // The joint's rotation with its bone along `dir`: the shortest turn from rest. A hanging item (SpringRig.HangItem) is then also turned about
        // its own line so its handle (the joint's local X) lies across the forearm (Arm: the anchor seen from its parent joint; set by
        // SpringBones): the shortest turn alone let Holt's pot spin until the handle ran along his arm and cut through the bracer.
        // A handle has no front, so of the two headings the one nearer the last frame's is taken. Where the arm hangs straight down it has
        // no heading of its own and the grip's is kept (faded between).
        SQuat Orient(int i, SQuat restR, SVec boneDir, SVec dir)
        {
            var q = (SQuat.FromTo(boneDir, dir) * restR).Normalized;
            if (Rig.HangItem <= 0f) return q;
            var d = dir.Normalized; var x = new SVec(1, 0, 0);
            var have = q.Rotate(x); have = (have - d * SVec.Dot(have, d)).Normalized;
            var grip = restR.Rotate(x); grip = grip - d * SVec.Dot(grip, d); float g = grip.Length; if (g > 0.2f) grip = grip * (1f / g); else grip = have;
            var arm = Arm != null && _anchor[i] >= 0 ? SVec.Cross(Arm[_anchor[i]].Normalized, d) : new SVec(0, 0, 0); float w = arm.Length;
            var last = _started && _bar[i].Length > 0.5f ? _bar[i] : grip;
            if (SVec.Dot(grip, last) < 0) grip = grip * -1f;
            var want = grip;
            if (w > 0.25f) { arm = arm * (1f / w); if (SVec.Dot(arm, last) < 0) arm = arm * -1f; float f = Math.Min(1f, (w - 0.25f) / 0.25f); want = (grip * (1f - f) + arm * f).Normalized; }
            want = (want - d * SVec.Dot(want, d)).Normalized; if (want.Length < 0.5f) return q;
            _bar[i] = want;
            double h = 0.5 * Math.Atan2(SVec.Dot(SVec.Cross(have, want), d), SVec.Dot(have, want)); float sn = (float)Math.Sin(h);   // about `d` only: the shortest turn of a half circle could pick another axis and tip the pot over
            return (new SQuat(d.X * sn, d.Y * sn, d.Z * sn, (float)Math.Cos(h)) * q).Normalized;
        }

        // No step due this frame: keep the simulated tails, re-aim the bones from the parents' new pose.
        void Aim(SQuat[] anchorRot, SVec[] anchorPos)
        {
            for (int i = 0; i < _parent.Length; i++)
            {
                SQuat pr; SVec pp;
                if (_parent[i] < 0) { pr = anchorRot[_anchor[i]]; pp = anchorPos[_anchor[i]]; }
                else { pr = _rot[_parent[i]]; pp = _head[_parent[i]]; }
                var head = pp + pr.Rotate(_lpos[i]);
                var restR = RestOf(pr, i);
                var q = _lay[i] ? (_parent[i] < 0 ? LayRot(anchorRot[_anchor[i]], restR, i) : LayChild(restR, i, head))
                                : Orient(i, restR, restR.Rotate(_axis[i]), _cur[i] - head);
                if (_lay[i]) _cur[i] = head + q.Rotate(_axis[i]);
                _rot[i] = q; _head[i] = head; Local[i] = (pr.Inverse * q).Normalized;
            }
        }

        // SpringRig.LayFlat: a fan lies once ANY root on its anchor is low (or Under): a face-down slump left one half-fan's root
        // above LieHeight, and that half stood up as a fin beside the laid one
        bool LayGroup(int i, SQuat[] anchorRot, SVec[] anchorPos)
        {
            if (_under) return true;
            float h = Rig.LieHeight + (_layOn ? LayExit : 0f);   // once laid, it holds until the roots rise LayExit higher (a slump's end
            for (int j = 0; j < _parent.Length; j++)             // pose sat at the line and dropped the fan half way: a creased V)
                if (_parent[j] < 0 && _anchor[j] == _anchor[i] && (anchorPos[_anchor[j]] + anchorRot[_anchor[j]].Rotate(_lpos[j])).Y < h) return true;
            return false;
        }
        // Set by the hero model while a death or defeat clip plays (Client/HeroModels): on his back in one, the fan lays at once
        // instead of after LayDelay. The gallery's death-2 shot came 0.2 s after she lay down, inside the wait (build 49204717333);
        // a Roll is on its back for 0.12 s and keeps the wait, or the fan would flash level mid-roll (L364)
        public bool Lying;
        // Set by the hero model while a strike or ult clip plays (Client/HeroModels): with SpringRig.StrikeFold the fan folds closed
        public bool Striking;
        float _strikeT;
        // Set by the client where a hero is placed for a menu (Client/App.UpdateLineup through CharacterView.OnMenu): with
        // SpringRig.MenuPose the fan takes its menu pose. Off in battle and in the review captures. Setting it takes the pose at
        // once (she is placed before she is seen); a strike eases it out over MenuEase seconds and the idle after eases it back
        public bool Menu { get; private set; }
        public void SetMenu(bool on) { Menu = on; _menuT = on && Rig.MenuPose > 0f ? 1f : 0f; }
        public const float MenuEase = 0.15f;
        float _menuT;
        public float MenuAmount => _menuT * _menuT * (3f - 2f * _menuT);
        float _uc, _uay; SVec _backA; bool _haveBack;
        // the lay state for the gallery's SBGEAR line (L366: the game laid her fan 0.15 s late and the log could not say why)
        public string LayState => _layN == null ? "" : $"ly{(Lying ? 1 : 0)}u{(_under ? 1 : 0)}l{(_layOn ? 1 : 0)}t{_lowT:0.00}c{_uc:0.00}y{_uay:0.00}k{_tiltT:0.00}b{_bk:0.00}f{FoldAmount():0.00}";
        public const float LayExit = 0.15f;
        bool _layOn;
        // ...and only once the hero has stayed low LayDelay seconds: a roll passes through the floor band upside down for a frame or two
        public const float LayDelay = 0.25f;
        float _lowT;

        // SpringRig.LayFlat: the root's animated rest turned by the smallest rotation that makes its fan plane horizontal
        SQuat LayRot(SQuat anchorRot, SQuat restR, int i)
        {
            var nW = anchorRot.Rotate(_layN[i]);
            // not yet laid (Death01 mid-fall, before she is low): no levelling; the fan still closes in its own plane from the clip's
            // start, as it stood open behind her as a tall panel while she fell (fresh review of build 49349603452, L367)
            var lv = _spreadT > 0f ? LevelBy(nW) : _layNow ? SQuat.FromTo(nW, new SVec(0, nW.Y >= 0 ? 1 : -1, 0)) : SQuat.Identity;
            if (_foldN == null || _foldN.Length != _parent.Length) _foldN = new SVec[_parent.Length];
            _foldN[i] = nW;
            var flat = (lv * restR).Normalized;
            if (FoldAmount() <= 0f) return flat;
            // ...and once the hero is dead or defeated (Lying), the wing folds closed like a hand fan, eased over FoldTime: laid
            // open at her back's height it sank under the battle floor and showed only its two long gold spars (real build
            // 49301313832, L367). Each spar is one straight chain (about 1 m) and the membrane's inner edge is skinned to spine_03,
            // so the spar turns IN the fan's own plane (about _layN: no sail stands up) to point down her back, spread FoldDeg to its
            // side, level with the root (no dip: a 4 degree dip put the 1 m spars' tips 6 cm under the floor and failed the motion-tour
            // floor guard, build 49317619446; the fold alone already hid them under her, L367).
            var d = _lrot[i].Rotate(_axis[i]); var nA = _layN[i];
            var down = _upA * -1f; down = down - nA * SVec.Dot(down, nA);
            var side = d - nA * SVec.Dot(d, nA); side = side - down.Normalized * SVec.Dot(side, down.Normalized);
            float sl = side.Length; side = sl > 1e-4f ? side * (1f / sl) : new SVec(0, 0, 0);
            if (_foldSide == null || _foldSide.Length != _parent.Length) _foldSide = new SVec[_parent.Length];
            _foldSide[i] = anchorRot.Rotate(side);   // model space, for LayChild's tie-break
            if (_haveBack) _foldBack = anchorRot.Rotate(_backA);   // model space, the strike zig-zag's plane
            float a = (ZigAmount() > 0f ? FoldDeg : Rig.StrikeFoldDeg) * (float)Math.PI / 180f;
            var fA = (down.Normalized * (float)Math.Cos(a) + side * (float)Math.Sin(a)).Normalized;
            if (ZigAmount() <= 0f && _haveBack)
            {   // a strike fold aims down her BACK, not down the fan's own plane: Ysabeau's rib fan spreads nearly level behind her, so
                // its in-plane "down" pointed sideways and the two closed wings stood out as long rods in an X, one past her head, one
                // to her boot (fresh review of real build 50348861955, L367 pass 9). Down blends her back's down with world down
                // (StrikeWorld; a lunge tips her back toward level), each wing StrikeFoldDeg to its own side, a little off her back
                var x = SVec.Cross(_upA, _backA).Normalized; float sg = SVec.Dot(side, x) >= 0f ? 1f : -1f;
                var dn = (_upA * -(1f - StrikeWorld) + anchorRot.Inverse.Rotate(new SVec(0, -1, 0)) * StrikeWorld).Normalized;
                fA = (dn * (float)Math.Cos(a) + x * (sg * (float)Math.Sin(a)) + _backA * StrikeBack).Normalized;
            }
            var fold = (lv * anchorRot * SQuat.FromTo(d, fA) * _lrot[i]).Normalized;
            if (ZigAmount() <= 0f && _haveBack && Rig.StrikeGather > 0f)
            {   // SpringRig.StrikeGather: the fan first closes on its own top rib (up and away from her arms), then the closed fan
                // stows down her back. Folding every rib straight down took the low ribs through her sword forearm as it drew back
                var x = SVec.Cross(_upA, _backA).Normalized; float sg = SVec.Dot(d, x) >= 0f ? 1f : -1f, best = -2f; int top = i;
                for (int j = 0; j < _parent.Length; j++)
                {
                    if (_parent[j] >= 0 || _anchor[j] != _anchor[i]) continue;
                    var dj = _lrot[j].Rotate(_axis[j]); if ((SVec.Dot(dj, x) >= 0f ? 1f : -1f) != sg) continue;
                    float c = SVec.Dot(dj, _upA); if (c > best) { best = c; top = j; }
                }
                var gather = (lv * anchorRot * SQuat.FromTo(d, _lrot[top].Rotate(_axis[top])) * _lrot[i]).Normalized;
                return Nlerp(Nlerp(flat, gather, StrikeGatherAmount()), fold, StrikeZigAmount());
            }
            float t = FoldAmount();
            return Nlerp(flat, fold, t);
        }
        public const float FoldTime = 0.3f, FoldDeg = 5f, ZigDeg = 170f;
        // the strike fold's share of world down, and its lean off the back. Pass 17 (real build 50573054358: the tuck left rods and a
        // cream splinter standing off behind her shoulder): straight down her own back and along it, so the pack lies on her
        public const float StrikeWorld = 0f, StrikeBack = 0f;
        // the fold follows her tip onto her back in a death/defeat clip (or starts once she lies): from the clip's first frame, a half-closed fan
        // standing behind her upright crumpled; open while falling, it stood up as a tall panel (fresh review, build 49349603452, L367)
        public const float TiltFrom = 0.3f, TiltTo = 0.55f;   // the back direction's drop under level (sine): a stumble dips it 0.29

        // ...and each later joint of a folding spar turns back ZigDeg about the vertical (the folded fan plane is level), toward
        // its root: a spar is about 1 m of three straight bones, and folded straight down her back it reached past her hips and
        // lay beside her legs as a gold rod in death-1 (real build 49333257265, L367). Zig-zagged it stays within one bone
        // (about 33 cm) of her shoulders, under her torso.
        SQuat LayChild(SQuat restR, int i, SVec head)
        {
            // SpringRig.StrikeZig: a strike zig-zags the closed ribs too, in the plane of her back. Closed straight, each wing was a
            // rod of about 0.6 m that reached her boot tops or poked past her head (fresh review of real build 50434001018, L367 pass 10)
            float zs = Rig.StrikeZig > 0f && ZigAmount() <= 0f ? StrikeZigAmount() : 0f;
            if (ZigAmount() <= 0f && zs <= 0f) return restR;   // otherwise a strike fold keeps the wing one flat panel (StrikeFoldDeg)
            int r = i; while (_parent[r] >= 0) r = _parent[r];
            var rh = _head[r];
            float h = ZigDeg * (float)Math.PI / 360f, sn = (float)Math.Sin(h), cs = (float)Math.Cos(h);
            // laid: about the vertical (the folded fan is level); not yet laid: about the fan's own normal, so it closes in its plane
            var ax = zs > 0f ? SVec.Cross(restR.Rotate(_axis[i]), _foldBack).Normalized : _layNow ? new SVec(0, 1, 0) : _foldN[r].Normalized;
            var qa = (new SQuat(ax.X * sn, ax.Y * sn, ax.Z * sn, cs) * restR).Normalized; var qb = (new SQuat(-ax.X * sn, -ax.Y * sn, -ax.Z * sn, cs) * restR).Normalized;
            var ta = head + qa.Rotate(_axis[i]) - rh; var tb = head + qb.Rotate(_axis[i]) - rh;
            float da = _layNow ? ta.X * ta.X + ta.Z * ta.Z : ta.Length, db = _layNow ? tb.X * tb.X + tb.Z * tb.Z : tb.Length;
            // a tie (the first turn of a joint square to its fold axis lands both ways at the same distance) went by rounding noise:
            // the 4 ribs of one wing turned opposite ways and flipped frame to frame, and the folded fan splayed into a V kneeling
            // and a star face down (Defeat_Slump, L367). A tie turns toward the wing's outer side (LayRot's side), the same for every rib
            var sd = _foldSide != null ? _foldSide[r] : new SVec(0, 0, 0);
            var fold = (Math.Abs(da - db) > 1e-3f * Math.Max(1e-3f, Math.Max(da, db)) ? da <= db : SVec.Dot(ta - tb, sd) >= 0f) ? qa : qb;
            float t = zs > 0f ? zs : ZigAmount();
            return Nlerp(restR, fold, t);
        }
        float _foldT, _tiltT, _bk; bool _layNow, _haveBackT; SVec[] _foldN, _foldSide; SVec _backT, _foldBack;
        float StrikeAmount() { float c = _strikeT / FoldTime; return c * c * (3f - 2f * c); }
        // SpringRig.StrikeGather g: the first g of the strike fold closes the fan, the rest stows it (and zig-zags its ribs)
        float StrikeZigAmount() { float g = Rig.StrikeGather, c = _strikeT / FoldTime; if (g > 0f) c = Math.Max(0f, (c - g) / (1f - g)); return c * c * (3f - 2f * c); }
        float StrikeGatherAmount() { float g = Rig.StrikeGather, c = g > 0f ? Math.Min(1f, _strikeT / FoldTime / g) : 1f; return c * c * (3f - 2f * c); }
        // the roots' offset (anchor space) made level in this pose: the hero's back
        SVec Level(SQuat ar)
        {
            var b0 = new SVec(0, 0, 0); for (int i = 0; i < _parent.Length; i++) if (_parent[i] < 0) b0 = b0 + _lpos[i];
            var up = ar.Inverse.Rotate(new SVec(0, 1, 0)); return b0 - up * SVec.Dot(b0, up);
        }
        float ZigAmount() { float a = _foldT / FoldTime, b = _tiltT; a = a * a * (3f - 2f * a); b = b * b * (3f - 2f * b); return Math.Max(a, b); }   // the lying part of the fold
        float FoldAmount() { float a = _foldT / FoldTime, b = _tiltT, c = _strikeT / FoldTime; a = a * a * (3f - 2f * a); b = b * b * (3f - 2f * b); c = c * c * (3f - 2f * c); return Math.Max(Math.Max(a, b), c); }
        SVec _upA;

        // Model-space tail of joint i after the last update (tests, debugging).
        public SVec Tail(int i) => _head[i] + _rot[i].Rotate(_axis[i]);
        public SVec Head(int i) => _head[i];

        // SpringRig.Under: the chain roots' mean offset from their anchors points at the floor (cos below -UnderCos) and the anchors
        // are low: the hero lies on his back on the cloth. Once on, it holds until the offset turns past -UnderExit or the anchors rise
        // UnderBand above UnderHeight (a roll passes through it for a few frames; a flicker would flip the floor rule each step).
        // a LayFlat fan's back and up in its anchor's space, read once in the first (standing) pose: the roots' offset made level
        void ReadBack(SQuat[] anchorRot)
        {
            int r0 = 0; while (r0 < _parent.Length && _parent[r0] >= 0) r0++;
            if (r0 >= _parent.Length) return;
            var ar = anchorRot[_anchor[r0]];
            var b0 = new SVec(0, 0, 0); for (int i = 0; i < _parent.Length; i++) if (_parent[i] < 0) b0 = b0 + _lpos[i];
            var up = ar.Inverse.Rotate(new SVec(0, 1, 0)); var h = b0 - up * SVec.Dot(b0, up);
            _upA = up.Normalized;   // always: a strike fold points the spars down even when the roots sit on the anchor (no back offset)
            if (h.Length > 1e-4f) { _backA = h.Normalized; _haveBack = true; }
            // SpringRig.Cupped: a cupped or pleated fan has no plane of its own (the fitted one came out 37 degrees to one side for
            // Ysabeau's rebuilt wings, so one wing's ribs folded to both sides): its plane is her back's
            if (_haveBack && Rig.Cupped > 0f) for (int i = 0; i < _parent.Length; i++) if (_parent[i] < 0 && _layN[i].Length > 0.5f) _layN[i] = _backA;
            if (_haveBack && (Rig.Sweep > 0f || Rig.Lift > 0f || Rig.Square > 0f || Rig.Plumb > 0f || Rig.ArmYield > 0f || Rig.MenuPose > 0f))
            {   // SpringRig.Sweep: each root's turn sign, from its side in the fan's plane (as LayRot's strike fold): a turn +a about up
                // moves the back's +x (up x back) toward the front, so a wing on +x turns by -a
                _sweepSg = new float[_parent.Length]; var x = SVec.Cross(_upA, _backA).Normalized; float lowP = 9f, lowN = 9f; _lowRibP = _lowRibN = -1;
                for (int i = 0; i < _parent.Length; i++)
                {
                    if (_parent[i] >= 0 || _layN[i].Length < 0.5f) continue;
                    var d = _lrot[i].Rotate(_axis[i]); var nA = _layN[i];
                    var down = _upA * -1f; down = (down - nA * SVec.Dot(down, nA)).Normalized;
                    var side = d - nA * SVec.Dot(d, nA); side = side - down * SVec.Dot(side, down);
                    _sweepSg[i] = SVec.Dot(side, x) >= 0f ? -1f : 1f;
                    float y = SVec.Dot(d, _upA) / Math.Max(1e-6f, d.Length);
                    if (_sweepSg[i] < 0f) { if (y < lowN) { lowN = y; _lowRibN = i; } } else if (y < lowP) { lowP = y; _lowRibP = i; }
                }
            }
        }
        float[] _sweepSg; int _lowRibP = -1, _lowRibN = -1;   // each wing's lowest rib (SpringRig.MenuLowRib)
        public bool IsLowRib(int i) => i >= 0 && (i == _lowRibN || i == _lowRibP && !LowRibOneSide);
        // proofs only (ShotsMode's page capture, lift=old): the lift on the back's -x wing alone, as before L507. Play never sets it
        public static bool LowRibOneSide;

        // ---- SpringRig.LieSpread ----
        // the fan levels over this stretch of her back tipping over (the sine of its tip from upright, as TiltFrom / TiltTo)
        public const float LieFrom = 0.3f, LieTo = 0.9f, LieCap = 2f, LieSlope = 0.7f;
        float _spreadT;
        public float SpreadAmount => _spreadT;
        // the turn that lays the fan's plane level, taken by as much as she has tipped over: the open fan turns with the fall and
        // meets the floor spread, instead of standing behind her until she is down and dropping flat in one frame
        SQuat LevelBy(SVec nW)
        {
            var q = SQuat.FromTo(nW, new SVec(0, nW.Y >= 0 ? 1 : -1, 0)); float t = _spreadT; t = t * t * (3f - 2f * t); float s = q.W < 0 ? -1f : 1f;
            return new SQuat(q.X * s * t, q.Y * s * t, q.Z * s * t, 1f - t + q.W * s * t).Normalized;
        }

        // ---- SpringRig.ArmYield ----
        // YieldPast: a sweeper this many degrees past the furthest sweep is between the wings (nothing to clear). YieldAxis0/1: a
        // sweeper nearer the root's vertical than this does not count / counts in full. YieldFall: the share of the yield let go
        // per second once clear. YieldLook: the sweepers are also tested where they will be this many seconds on (a lunge moves
        // the hand 16 degrees a frame). YieldVMax caps that speed (a teleport is not a swing).
        public const float YieldPast = 30f, YieldAxis0 = 0.03f, YieldAxis1 = 0.1f, YieldFall = 5f, YieldLook = 0.03f, YieldVMax = 8f;
        public const int YieldSamples = 6;
        sealed class Wing { public int Anchor; public SVec C, Side; public float[] El, Az, RestAz, CurEl, CurAz; public float Reach; public int[] Tips; }
        Wing[] _wing; int[] _wingOf; readonly float[] _yld = new float[2];
        SCapsule[] _sweep; int _nSweep, _swPn; SVec[] _swPA, _swPB, _swVA, _swVB; bool _swVel;
        // the capsules an ArmYield fan gives way to (forearms, hands, the blade), in the anchors' space; the array is read, not kept
        public void SetSweepers(SCapsule[] sweepers, int n) { _sweep = sweepers; _nSweep = sweepers == null ? 0 : Math.Min(n, sweepers.Length); }
        // how far each side's fan has swung back, degrees (0 = +x side of the back, 1 = the other)
        public float YieldDeg(int side) => _yld[side];
        static float Ss(float x) { x = Math.Max(0f, Math.Min(1f, x)); return x * x * (3f - 2f * x); }
        void SweepSpeeds(float dt)
        {
            if (_nSweep == 0) { _swPn = 0; _swVel = false; return; }
            if (_swPA == null || _swPA.Length < _nSweep) { _swPA = new SVec[_nSweep]; _swPB = new SVec[_nSweep]; _swVA = new SVec[_nSweep]; _swVB = new SVec[_nSweep]; _swPn = 0; }
            bool ok = _swPn == _nSweep && dt > 1e-4f && dt <= 0.25f;
            for (int k = 0; k < _nSweep; k++)
            {
                if (ok)
                {
                    var va = (_sweep[k].A - _swPA[k]) * (1f / dt); var vb = (_sweep[k].B - _swPB[k]) * (1f / dt); float la = va.Length, lb = vb.Length;
                    _swVA[k] = la > YieldVMax ? va * (YieldVMax / la) : va; _swVB[k] = lb > YieldVMax ? vb * (YieldVMax / lb) : vb;
                }
                _swPA[k] = _sweep[k].A; _swPB[k] = _sweep[k].B;
            }
            _swVel = ok; _swPn = _nSweep;
        }
        void BuildWings()
        {   // per side, once, in the anchor's space: the roots' mean place, the outward direction, each rib's rise and sweep, the reach
            int n = _parent.Length; _wing = new Wing[2]; _wingOf = new int[n];
            for (int i = 0; i < n; i++) _wingOf[i] = -1;
            for (int w = 0; w < 2; w++)
            {
                int nw = 0; for (int i = 0; i < n; i++) if (_parent[i] < 0 && _sweepSg[i] == (w == 0 ? 1f : -1f)) nw++;
                var roots = new int[nw]; nw = 0; for (int i = 0; i < n; i++) if (_parent[i] < 0 && _sweepSg[i] == (w == 0 ? 1f : -1f)) roots[nw++] = i;
                if (roots.Length == 0) continue;
                var c = new SVec(0, 0, 0); var side = new SVec(0, 0, 0); var dirs = new SVec[roots.Length];
                for (int k = 0; k < roots.Length; k++)
                {
                    int i = roots[k]; c = c + _lpos[i]; var d = _lrot[i].Rotate(_axis[i]).Normalized; dirs[k] = d;
                    side = side + (d - _upA * SVec.Dot(d, _upA) - _backA * SVec.Dot(d, _backA));
                }
                if (side.Length < 1e-4f) continue;
                side = side.Normalized;
                var W = new Wing { Anchor = _anchor[roots[0]], C = c * (1f / roots.Length), Side = side, El = new float[roots.Length], Az = new float[roots.Length], RestAz = new float[roots.Length], CurEl = new float[roots.Length], CurAz = new float[roots.Length], Tips = new int[roots.Length] };
                for (int k = 0; k < roots.Length; k++)
                {
                    int i = roots[k], j = i; float len = 0f;
                    for (int q = i; q < n && (q == i || _parent[q] >= 0); q++) { len += _len[q]; j = q; _wingOf[q] = w; }
                    W.Reach = Math.Max(W.Reach, len); W.Tips[k] = j;
                    W.El[k] = (float)Math.Asin(Math.Max(-1f, Math.Min(1f, SVec.Dot(dirs[k], _upA)))); W.Az[k] = W.RestAz[k] = (float)Math.Atan2(SVec.Dot(dirs[k], _backA), SVec.Dot(dirs[k], side));
                }
                SortRibs(W.El, W.Az); _wing[w] = W;
            }
        }
        static void SortRibs(float[] el, float[] az)
        {
            for (int a = 1; a < el.Length; a++) for (int b = a; b > 0 && el[b] < el[b - 1]; b--) { float t = el[b]; el[b] = el[b - 1]; el[b - 1] = t; t = az[b]; az[b] = az[b - 1]; az[b - 1] = t; }
        }
        // Each open fan as one piece: how far it must swing back about its root's vertical so no sweeper sample is in front of the
        // sail at its own height (the sail's sweep there is read between the two ribs either side, from where the simulated ribs
        // are now). It rises at once (the arm pushes it), falls back eased once clear, and only a strike clip drives it: in her run
        // the elbows pass 5 cm behind the roots and a yield there flapped each wing shut every stride.
        void ArmYield(SQuat[] anchorRot, SVec[] anchorPos, bool kinematic)
        {
            const float D2R = (float)(Math.PI / 180.0); float max = Rig.ArmYield * D2R, m = Math.Max(1e-4f, Rig.YieldMargin), dt = Step;
            if (_wing == null) BuildWings();
            float open = 1f - FoldAmount(); int ns = Lying || !Striking ? 0 : _nSweep; bool live = _started && !kinematic;
            for (int w = 0; w < 2; w++)
            {
                var W = _wing[w]; if (W == null) continue;
                var pr = anchorRot[W.Anchor]; var rf = SquareRot(pr, open, out var sq) ? (sq * pr).Normalized : pr;
                var hinge = anchorPos[W.Anchor] + pr.Rotate(W.C); SVec up = rf.Rotate(_upA), back = rf.Rotate(_backA), side = rf.Rotate(W.Side);
                int nr = W.El.Length; float was = live ? _yld[w] * D2R : 0f; float[] el = W.El, az = W.Az;
                if (live)
                {   // where the ribs are now (they sway up to the swing limit off their rest), or the rest they are pulled to if nearer the arm
                    for (int k = 0; k < nr; k++)
                    {
                        var v = _cur[W.Tips[k]] - hinge; float a = SVec.Dot(v, side), b = SVec.Dot(v, back);
                        W.CurEl[k] = (float)Math.Atan2(SVec.Dot(v, up), Math.Sqrt(a * a + b * b)); W.CurAz[k] = Math.Min((float)Math.Atan2(b, a), W.RestAz[k] + (Rig.Sweep * D2R + was) * open);
                    }
                    SortRibs(W.CurEl, W.CurAz); el = W.CurEl; az = W.CurAz;
                }
                float room = max - was, push = 0f, free = 1e9f;
                for (int s = 0; s < ns; s++)
                    for (int pass = 0; pass < (_swVel ? 2 : 1); pass++)
                    {
                        SVec A = _sweep[s].A, B = _sweep[s].B; float R = _sweep[s].R;
                        if (pass == 1) { A = A + _swVA[s] * YieldLook; B = B + _swVB[s] * YieldLook; }
                        for (int j = 0; j <= YieldSamples; j++)
                        {
                            float t = (float)j / YieldSamples; var v = A * (1f - t) + B * t - hinge;
                            float a = SVec.Dot(v, side), b = SVec.Dot(v, back), h = SVec.Dot(v, up), rh = (float)Math.Sqrt(a * a + b * b); if (rh < 1e-4f) continue;
                            float e = (float)Math.Atan2(h, rh), az0 = e <= el[0] ? az[0] : az[nr - 1];
                            for (int q = 0; q + 1 < nr; q++) if (e > el[q] && e <= el[q + 1]) { float f = (e - el[q]) / Math.Max(1e-6f, el[q + 1] - el[q]); az0 = az[q] + (az[q + 1] - az[q]) * f; }
                            float dr = (float)Math.Atan2(R, rh), dl = (float)Math.Atan2(R + m, rh), ex = Math.Max(el[0] - e, e - el[nr - 1]), r3 = (float)Math.Sqrt(rh * rh + h * h);
                            // not at the hinge, not above or below the sail, not past its edge
                            float wg = Ss((rh - YieldAxis0) / (YieldAxis1 - YieldAxis0)) * (1f - Ss((ex - dr) / (dl - dr))) * (1f - Ss((r3 - W.Reach - R) / m)); if (!(wg > 0f)) continue;
                            float d = (float)Math.Atan2(b, a) + dl - az0;
                            if (d <= 0f) { free = Math.Min(free, -d / wg); continue; }
                            float past = (float)Math.Atan2(b, a) - (az0 + room);   // past the furthest sweep: between the wings
                            push = Math.Max(push, (past > 0f ? room * (1f - Ss(past / (YieldPast * D2R))) : Math.Min(d, room)) * wg);
                        }
                    }
                float pushD = push / D2R, freeD = free / D2R;
                float now = !live ? Math.Min(Rig.ArmYield, pushD) : pushD > 1e-3f ? Math.Min(Rig.ArmYield, _yld[w] + pushD) : Math.Max(0f, _yld[w] - Math.Min(freeD, _yld[w] * Math.Min(1f, YieldFall * dt)));
                float turn = (now - _yld[w]) * open * (w == 0 ? 1f : -1f) * D2R; _yld[w] = now;
                if (turn != 0f && live)
                {   // the simulated tails turn with it: the swing is the arm's push, not a spring catching up
                    float sh = (float)Math.Sin(turn / 2f); var q = new SQuat(up.X * sh, up.Y * sh, up.Z * sh, (float)Math.Cos(turn / 2f));
                    for (int i = 0; i < _parent.Length; i++) if (_wingOf[i] == w) { _cur[i] = hinge + q.Rotate(_cur[i] - hinge); _prev[i] = hinge + q.Rotate(_prev[i] - hinge); }
                }
            }
        }
        // a joint's animated rest: its parent's pose times its own rest; a swept fan's root (SpringRig.Sweep) turned about the back's
        // vertical, eased out while it folds
        SQuat RestOf(SQuat pr, int i)
        {
            if (_parent[i] >= 0 || _sweepSg == null || _sweepSg[i] == 0f) return (pr * _lrot[i]).Normalized;
            float m = MenuAmount;
            float open = 1f - FoldAmount(), h = (Rig.Sweep + Rig.MenuSweep * m + _yld[_sweepSg[i] > 0f ? 0 : 1]) * open * _sweepSg[i] * (float)Math.PI / 360f, sn = (float)Math.Sin(h);
            // SpringRig.MenuRoll: about her back's own direction, each wing's tip rising (the wing on the back's +x turns by +a)
            // SpringRig.MenuLowRib: the lowest rib of each wing turns up that much more, clear of a drawn-back arm
            float r = (Rig.MenuRoll + (IsLowRib(i) ? Rig.MenuLowRib : 0f)) * m * open * -_sweepSg[i] * (float)Math.PI / 360f, sr = (float)Math.Sin(r);
            // SpringRig.Lift: about the back's side axis, the back turning down, so a level fan stands upright as the card's wings
            float l = (Rig.Lift + Rig.MenuLift * m) * open * (float)Math.PI / 360f, sl = (float)Math.Sin(l); var x = SVec.Cross(_upA, _backA).Normalized;
            var q = (pr * new SQuat(_backA.X * sr, _backA.Y * sr, _backA.Z * sr, (float)Math.Cos(r)) * new SQuat(_upA.X * sn, _upA.Y * sn, _upA.Z * sn, (float)Math.Cos(h)) * new SQuat(x.X * sl, x.Y * sl, x.Z * sl, (float)Math.Cos(l)) * _lrot[i]).Normalized;
            return SquareRot(pr, open, out var sq) ? (sq * q).Normalized : q;
        }
        // SpringRig.Square and Plumb: the open fans as one piece turned about the model's vertical toward square behind the way she
        // faces (model -z), and tipped upright, instead of following every twist and lean of her chest. The turn is the one that
        // takes her back's direction to its squared, levelled one; it eases out as the fan folds (open), as she tips over (her back
        // under 0.8 level, none under 0.5) and as she turns round (her back within 60 degrees of the model's front, none at 90)
        bool SquareRot(SQuat pr, float open, out SQuat rot)
        {
            rot = SQuat.Identity;
            float S = Rig.Square + (Rig.MenuSquare - Rig.Square) * MenuAmount;   // SpringRig.MenuSquare stands in for Square on a menu
            if (!(S > 0f || Rig.Plumb > 0f) || !_haveBack || !(open > 0f)) return false;
            var b = pr.Rotate(_backA); float hl = (float)Math.Sqrt(b.X * b.X + b.Z * b.Z); if (hl < 1e-4f) return false;
            float lev = Math.Min(1f, Math.Max(0f, (hl - 0.5f) / 0.3f)), fr = Math.Min(1f, Math.Max(0f, -b.Z / hl / 0.5f));
            float w = open * lev * lev * (3f - 2f * lev) * fr * fr * (3f - 2f * fr); if (!(w > 0f)) return false;
            float az = (float)Math.Atan2(b.X, -b.Z) * (1f - S * w), el = (float)Math.Asin(Math.Max(-1f, Math.Min(1f, b.Y))) * (1f - Rig.Plumb * w), ce = (float)Math.Cos(el);
            rot = SQuat.FromTo(b, new SVec((float)Math.Sin(az) * ce, (float)Math.Sin(el), -(float)Math.Cos(az) * ce));
            return true;
        }

        bool UnderBody(SQuat[] anchorRot, SVec[] anchorPos)
        {
            var b = new SVec(0, 0, 0); float ay = 0f; int n = 0;
            for (int i = 0; i < _parent.Length; i++)
            {
                if (_parent[i] >= 0) continue;
                b = b + anchorRot[_anchor[i]].Rotate(_lpos[i]); ay += anchorPos[_anchor[i]].Y; n++;
            }
            float bl = b.Length; if (n == 0 || bl < 1e-4f) return false;
            float c = b.Y / bl; ay /= n;
            if (_layN != null)
            {   // a LayFlat fan reads the BACK, not the roots' offset: Ysabeau's roots sit mostly up her spine, so a chest raised a
                // little on her back left the offset short of UnderCos and her fan stood as a plank (real builds, L366). The back is
                // the roots' offset made level in the first (standing) pose, kept in the anchor's space.
                int r0 = 0; while (r0 < _parent.Length && _parent[r0] >= 0) r0++;
                if (_haveBack) c = anchorRot[_anchor[r0]].Rotate(_backA).Y;
            }
            _uc = c; _uay = ay;
            return _under ? c < -SpringRig.UnderExit && ay < SpringRig.UnderHeight + SpringRig.UnderBand
                          : c < -SpringRig.UnderCos && ay < SpringRig.UnderHeight;
        }
    }
}
