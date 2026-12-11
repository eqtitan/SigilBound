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
        readonly bool[] _lie;                // chain root low enough that the hero is lying (SpringRig.LieHeight)
        readonly bool[] _flat;               // joint lying on the floor this step (SpringRig.FloorBand)
        readonly SQuat[] _arot;              // purely animated rotation (parents at their animated rest): the heading on the floor
        public readonly SQuat[] Local;       // output: local rotation per joint (relative to its parent)
        public readonly SpringRig Rig;
        bool _started; float _acc;
        SQuat _spinR;                        // the first chain's anchor rotation last step (SpringRig.SpinCarry)
        float _rootY;                        // the first chain root's height last step (the fall carry of SpringRig.GravityLie)
        float _gf = 1f;                      // upright-gravity factor, eased (SpringRig.GravityFrom / GravityFull)
        public float GravityFactor => _gf;
        public int Joints => _parent.Length;
        public int StepsTaken { get; private set; }
        // a gown holding the legs (SpringRig.HoldThighR / HoldCalfR): each chain's outward direction in its anchor's space, and the
        // legs the game feeds in every frame
        readonly SVec[] _out; readonly float[] _need; readonly int[] _root; readonly SCapsule[] _legs = new SCapsule[4]; SVec _hips, _down; bool _haveLegs; readonly float _half; float _stand = 1f;

        public SpringSolver(int[] parent, int[] anchor, SVec[] lpos, SQuat[] lrot, SVec[] axis, SpringRig rig)
        {
            int n = parent.Length;
            _parent = parent; _anchor = anchor; _lpos = lpos; _lrot = lrot; _axis = axis; Rig = rig ?? new SpringRig();
            _len = new float[n]; for (int i = 0; i < n; i++) _len[i] = Math.Max(1e-5f, axis[i].Length);
            _cur = new SVec[n]; _prev = new SVec[n]; _head = new SVec[n]; _rot = new SQuat[n]; _flat = new bool[n]; _lie = new bool[n]; _arot = new SQuat[n]; Local = new SQuat[n];
            for (int i = 0; i < n; i++) Local[i] = lrot[i];
            _out = new SVec[n]; _need = new float[n]; _root = new int[n]; var mid = new SVec(0, 0, 0); int roots = 0;
            for (int i = 0; i < n; i++) { _root[i] = parent[i] < 0 ? i : _root[parent[i]]; if (parent[i] < 0) { mid += lpos[i]; roots++; } }
            for (int i = 0; i < n; i++) { var d = lpos[_root[i]] - mid * (1f / Math.Max(1, roots)); _out[i] = d.Length > 1e-4f ? d.Normalized : new SVec(0, 0, 0); }
            var az = new System.Collections.Generic.List<double>(); for (int i = 0; i < n; i++) if (parent[i] < 0 && _out[i].Length > 0.5f) az.Add(Math.Atan2(_out[i].X, _out[i].Z));
            az.Sort(); double gap = 0; for (int i = 0; i < az.Count; i++) gap = Math.Max(gap, i > 0 ? az[i] - az[i - 1] : az[0] + 2 * Math.PI - az[az.Count - 1]);
            _half = (float)Math.Min(0.7, gap / 2);
        }

        // The legs for a gown that holds them (SpringRig.HoldThighR): joint positions in holder space, before Update.
        public bool HoldsLegs => Rig.HoldThighR > 0 && Rig.HoldCalfR > 0;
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
                // height where it leaves the joint. Stepping towards it overshot and let go again every few frames (L242)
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

        public void Reset() { _started = false; _acc = 0; }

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
        public void Carry(SQuat r, SVec t)
        {
            float s = Rig.Inertia;
            if (s <= 0f || !_started || !CarryLimit(r, t)) return;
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
            if (kinematic) { Solve(anchorRot, anchorPos, caps, nCaps, 0f, true); _started = false; return 0; }
            if (!_started || dt > ResetDt || dt < 0)
            {
                _started = false; _acc = 0;
                Solve(anchorRot, anchorPos, caps, nCaps, Step, false); _started = true;
                return StepsTaken = 1;
            }
            _acc += dt; int steps = 0;
            while (_acc >= Step - 1e-7f && steps < MaxSteps) { Solve(anchorRot, anchorPos, caps, nCaps, Step, false); _acc -= Step; steps++; }
            if (steps == MaxSteps) _acc = 0;
            if (steps == 0) Aim(anchorRot, anchorPos);
            return StepsTaken = steps;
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
            float gf = 1f;
            if (Rig.GravityFull > Rig.GravityFrom && _parent.Length > 0)
            {   // how upright: the first chain root's height in holder space (GEAR_PHYSICS.md 2; the kit skeleton's cape root stands
                // at 1.09-1.29 m and is under 1.0 m in every kneel, lunge and slump)
                var h0 = anchorPos[_anchor[0]] + anchorRot[_anchor[0]].Rotate(_lpos[0]);
                float u = Math.Max(0f, Math.Min(1f, (h0.Y - Rig.GravityFrom) / (Rig.GravityFull - Rig.GravityFrom)));
                float target = u * u * (3f - 2f * u);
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
            float band = Rig.FloorBand;
            for (int i = 0; i < _parent.Length; i++)
            {
                SQuat pr; SVec pp;
                if (_parent[i] < 0) { pr = anchorRot[_anchor[i]]; pp = anchorPos[_anchor[i]]; }
                else { pr = _rot[_parent[i]]; pp = _head[_parent[i]]; }
                var head = pp + pr.Rotate(_lpos[i]);
                var restR = (pr * _lrot[i]).Normalized;
                float L = _len[i];
                if (band > 0) _arot[i] = ((_parent[i] < 0 ? anchorRot[_anchor[i]] : _arot[_parent[i]]) * _lrot[i]).Normalized;
                var boneDir = restR.Rotate(_axis[i]); var restDir = boneDir;
                // Lying on the floor (the floor = holder y 0, as ChainKinds.Ground; L043): a joint whose head is on the floor
                // and whose rest direction points into it (or whose parent already lies flat) aims along the floor at
                // joint-radius height, heading as the animation alone would point it (steady across neighbouring chains; the
                // simulated parents' bends made headings swing and the sheet tear), and meets only the floor - not the limbs
                // lying on it. A cape under a hero on its back then lies on the floor instead of 0.5 m inside it.
                // LieHeight (gear batch 2, L235): a part that curls up off the floor at rest (a long curled tail) has joints
                // right at the band, so the band alone flipped it curled/flat in the idle, and without the band the curl stood
                // up out of a lying body. With LieHeight the floor rule is off while the chain root is above it (the hero
                // stands: the curl keeps its shape on the plain ground) and holds for the WHOLE chain once the root is below it
                // (the hero lies: every joint comes down to the floor and runs along it).
                bool lie = Rig.LieHeight > 0 && (_parent[i] < 0 ? head.Y < Rig.LieHeight : _lie[_parent[i]]);
                _lie[i] = lie;
                bool flat = band > 0 && (Rig.LieHeight > 0 ? lie : head.Y < jr + band && (restDir.Y < 0 || _parent[i] >= 0 && _flat[_parent[i]]));
                _flat[i] = flat;
                if (flat)
                {
                    var ad = _arot[i].Rotate(_axis[i]); var hz = new SVec(ad.X, 0, ad.Z); float hl = hz.Length;
                    if (hl > 1e-4f * L)
                    {
                        float sy = Math.Min(0.95f, Math.Max(-0.95f, (jr - head.Y) / L));
                        restDir = (hz * (1f / hl) * (float)Math.Sqrt(1f - sy * sy) + new SVec(0, sy, 0)) * L;
                    }
                }
                // LieHeight without a FloorBand (wings, L237): while the hero lies the chain goes straight to its animated rest and
                // holds it, with no swing limit and no colliders - the part lies exactly as it did before it had chains. Laying a
                // wing flat needs a heading, and a wing that points almost straight into the floor has none worth trusting: the
                // game and the preview disagreed on which side its membrane fell (real build 47519730666).
                bool hold = lie && band <= 0f && !kinematic && _started;
                if (hold)
                {
                    var eased = head + restDir;   // snap: the clip tour measures two frames after a jump, an ease read as a wrong pose (L237)
                    eased = head + (eased - head).Normalized * L;
                    _prev[i] = eased; _cur[i] = eased;
                    var qh = (SQuat.FromTo(boneDir, eased - head) * restR).Normalized;
                    _rot[i] = qh; _head[i] = head; Local[i] = (pr.Inverse * qh).Normalized;
                    continue;
                }
                SVec next;
                if (kinematic || !_started) next = head + restDir;
                else next = _cur[i] + (_cur[i] - _prev[i]) * (1f - drag) + restDir * (stiff / L) + new SVec(0, -grav, 0);
                next = head + (next - head).Normalized * L;
                if (cosMax > -1.5f)
                {   // swing limit (physics standard): a teleporting clip root (a dash) can't whip the chain past MaxAngle
                    var d = (next - head) * (1f / L); var r = restDir * (1f / L); float c = SVec.Dot(d, r);
                    if (c < cosMax)
                    {
                        var perp = (d - r * c).Normalized; float sin = (float)Math.Sqrt(Math.Max(0f, 1f - cosMax * cosMax));
                        if (perp.Length < 0.5f) perp = SVec.Cross(r, new SVec(1, 0, 0)).Normalized;
                        next = head + (r * cosMax + perp * sin) * L;
                    }
                }
                bool grounded = false;
                for (int it = 0; it < CollisionPasses; it++)
                for (int k = 0; k < nCaps; k++)
                {
                    if (flat && caps[k].R < ChainKinds.GroundR * 0.5f) continue;
                    var ab = caps[k].B - caps[k].A; float abl = SVec.Dot(ab, ab);
                    float t = abl > 1e-12f ? Math.Max(0f, Math.Min(1f, SVec.Dot(next - caps[k].A, ab) / abl)) : 0f;
                    var c = caps[k].A + ab * t; float rr = caps[k].R + jr; var dv = next - c; float dl = dv.Length;
                    if (dl < rr)
                    {
                        next = c + (dl > 1e-9f ? dv * (1f / dl) : new SVec(0, 0, 0)) * rr;
                        next = head + (next - head).Normalized * L;
                        if (caps[k].R >= ChainKinds.GroundR * 0.5f) grounded = true;
                    }
                }
                float grip = grounded && _started && !kinematic ? Rig.FloorGrip : 0f;
                if (grip > 0f)
                {   // friction (SpringRig.FloorGrip): a joint on the floor keeps most of its place there, so a heavy end comes to rest
                    next = new SVec(next.X + (_cur[i].X - next.X) * grip, next.Y, next.Z + (_cur[i].Z - next.Z) * grip);
                    next = head + (next - head).Normalized * L;
                }
                if (_haveLegs && HoldsLegs) next = HoldLegs(i, head, next, L, anchorRot[_anchor[_root[i]]]);
                if (!kinematic)
                {
                    _prev[i] = _started ? _cur[i] + (next - _cur[i]) * grip : next;
                    _cur[i] = next;
                }
                var q = (SQuat.FromTo(boneDir, next - head) * restR).Normalized;
                _rot[i] = q; _head[i] = head;
                Local[i] = (pr.Inverse * q).Normalized;
            }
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
                var restR = (pr * _lrot[i]).Normalized;
                var q = (SQuat.FromTo(restR.Rotate(_axis[i]), _cur[i] - head) * restR).Normalized;
                _rot[i] = q; _head[i] = head; Local[i] = (pr.Inverse * q).Normalized;
            }
        }

        // Model-space tail of joint i after the last update (tests, debugging).
        public SVec Tail(int i) => _head[i] + _rot[i].Rotate(_axis[i]);
    }
}
