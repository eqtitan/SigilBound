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
        readonly SVec[] _bar;                // a hanging item's handle direction last frame (Rig.Hang)
        public SVec[] Arm;                   // per anchor, for Rig.Hang: the anchor's place minus its parent joint's (hand minus elbow); null = none
        bool _started; float _acc;
        float _gf = 1f;                      // upright-gravity factor, eased (SpringRig.GravityFrom / GravityFull)
        public float GravityFactor => _gf;
        public int Joints => _parent.Length;
        public int StepsTaken { get; private set; }

        public SpringSolver(int[] parent, int[] anchor, SVec[] lpos, SQuat[] lrot, SVec[] axis, SpringRig rig)
        {
            int n = parent.Length;
            _parent = parent; _anchor = anchor; _lpos = lpos; _lrot = lrot; _axis = axis; Rig = rig ?? new SpringRig();
            _len = new float[n]; for (int i = 0; i < n; i++) _len[i] = Math.Max(1e-5f, axis[i].Length);
            _cur = new SVec[n]; _prev = new SVec[n]; _head = new SVec[n]; _rot = new SQuat[n]; _flat = new bool[n]; _lie = new bool[n]; _arot = new SQuat[n]; _bar = new SVec[n]; Local = new SQuat[n];
            for (int i = 0; i < n; i++) Local[i] = lrot[i];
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
            float gf = 1f;
            if (Rig.GravityFull > Rig.GravityFrom && _parent.Length > 0)
            {   // how upright: the first chain root's height in holder space (GEAR_PHYSICS.md 2; the kit skeleton's cape root stands
                // at 1.09-1.29 m and is under 1.0 m in every kneel, lunge and slump)
                var h0 = anchorPos[_anchor[0]] + anchorRot[_anchor[0]].Rotate(_lpos[0]);
                float u = Math.Max(0f, Math.Min(1f, (h0.Y - Rig.GravityFrom) / (Rig.GravityFull - Rig.GravityFrom)));
                float target = u * u * (3f - 2f * u);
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
                var boneDir = restR.Rotate(_axis[i]); var restDir = Rig.Hang ? new SVec(0, -L, 0) : boneDir;   // Hang: a held item on its handle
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
                    }
                }
                if (!kinematic)
                {
                    _prev[i] = _started ? _cur[i] : next;
                    _cur[i] = next;
                }
                var q = Orient(i, restR, boneDir, next - head);
                _rot[i] = q; _head[i] = head;
                Local[i] = (pr.Inverse * q).Normalized;
            }
        }

        // The joint's rotation with its bone along `dir`: the shortest turn from rest. A hanging item (Rig.Hang) is then also turned about
        // its own line so its handle (the joint's local X) lies across the forearm (Arm: the anchor seen from its parent joint; set by
        // SpringBones): the shortest turn alone let Holt's pot spin until the handle ran along his arm and cut through the bracer.
        // A handle has no front, so of the two headings the one nearer the last frame's is taken. Where the arm hangs straight down it has
        // no heading of its own and the grip's is kept (faded between).
        SQuat Orient(int i, SQuat restR, SVec boneDir, SVec dir)
        {
            var q = (SQuat.FromTo(boneDir, dir) * restR).Normalized;
            if (!Rig.Hang) return q;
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
                var restR = (pr * _lrot[i]).Normalized;
                var q = Orient(i, restR, restR.Rotate(_axis[i]), _cur[i] - head);
                _rot[i] = q; _head[i] = head; Local[i] = (pr.Inverse * q).Normalized;
            }
        }

        // Model-space tail of joint i after the last update (tests, debugging).
        public SVec Tail(int i) => _head[i] + _rot[i].Rotate(_axis[i]);
    }
}
