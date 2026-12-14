// Spring bones (character TD pilot 2026-11-28; Core/SpringSolver.cs, Client/SpringBones.cs, Core/Kit/SpringRigs.cs):
// the preview tool and the game run the same solver (parity fixture written by the preview solver), it is
// deterministic, cheap, keeps cloth out of the leg capsules, the Low-quality kinematic mode has no history, and every
// spring-rigged hero GLB has well-formed chains and a settings entry.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Sigilbound.Core;

static class SpringTests
{
    static SVec V(JsonElement a, int o = 0) => new SVec(a[o].GetSingle(), a[o + 1].GetSingle(), a[o + 2].GetSingle());
    static SQuat Q(JsonElement a) => new SQuat(a[0].GetSingle(), a[1].GetSingle(), a[2].GetSingle(), a[3].GetSingle());
    static float QDist(SQuat a, SQuat b) => 1f - Math.Abs(a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W);

    // A skirt-like test rig: n chains of 3 joints round a pelvis anchor.
    static SpringSolver Rig(int chains, SpringRig r = null)
    {
        var par = new List<int>(); var anc = new List<int>(); var lp = new List<SVec>(); var lr = new List<SQuat>(); var ax = new List<SVec>();
        for (int c = 0; c < chains; c++)
        {
            double a = c * 2 * Math.PI / chains; float sx = (float)Math.Sin(a), cz = (float)Math.Cos(a);
            for (int s = 0; s < 3; s++)
            {
                par.Add(s == 0 ? -1 : par.Count - 1); anc.Add(s == 0 ? 0 : -1);
                lp.Add(s == 0 ? new SVec(0.12f * sx, -0.02f, 0.12f * cz) : new SVec(0.03f * sx, -0.2f, 0.03f * cz));
                lr.Add(SQuat.Identity); ax.Add(new SVec(0.03f * sx, -0.2f, 0.03f * cz));
            }
        }
        return new SpringSolver(par.ToArray(), anc.ToArray(), lp.ToArray(), lr.ToArray(), ax.ToArray(), r ?? new SpringRig());
    }

    static void Drive(SpringSolver s, int frames, Func<int, float> dt, List<SQuat> record, bool kin = false)
    {
        var ar = new SQuat[1]; var ap = new SVec[1]; var caps = new SCapsule[4];
        for (int f = 0; f < frames; f++)
        {
            float t = f / 60f, ang = 0.7f * (float)Math.Sin(t * 3);
            ar[0] = new SQuat(0, (float)Math.Sin(ang / 2), 0, (float)Math.Cos(ang / 2));
            ap[0] = new SVec(0.1f * (float)Math.Sin(t * 2), 0.9f, 0.2f * (float)Math.Sin(t * 4));
            var kL = new SVec(0.1f, 0.45f, 0.3f * (float)Math.Sin(t * 6)); var kR = new SVec(-0.1f, 0.45f, -0.3f * (float)Math.Sin(t * 6));
            caps[0] = new SCapsule { A = new SVec(0.1f, 0.85f, 0), B = kL, R = 0.09f }; caps[1] = new SCapsule { A = kL, B = new SVec(0.1f, 0.05f, 0), R = 0.07f };
            caps[2] = new SCapsule { A = new SVec(-0.1f, 0.85f, 0), B = kR, R = 0.09f }; caps[3] = new SCapsule { A = kR, B = new SVec(-0.1f, 0.05f, 0), R = 0.07f };
            s.Update(dt(f), ar, ap, caps, 4, kin);
            if (record != null) record.AddRange(s.Local);
        }
    }

    public static void Run(Action<bool, string> check)
    {
        // 0. the SBSPRING diagnosis flags (screenshot tour): a chain driven through the legs reports body hits, and the flags
        //    change nothing (same output as a solver nobody reads)
        {
            var a1 = Rig(4, new SpringRig { Stiffness = 4f, Drag = 0.3f, JointRadius = 0.04f, MaxAngle = 25f }); var r1 = new List<SQuat>();
            int body = 0, clamp = 0; var ar = new SQuat[1]; var ap = new SVec[1];
            Drive(a1, 120, f => 1f / 60f, r1);
            for (int i = 0; i < a1.Joints; i++) { if ((a1.Hit[i] & SpringSolver.HitBody) != 0) body++; if ((a1.Hit[i] & SpringSolver.HitClamp) != 0) clamp++; }
            var a2 = Rig(4, new SpringRig { Stiffness = 4f, Drag = 0.3f, JointRadius = 0.04f, MaxAngle = 25f }); var r2 = new List<SQuat>();
            Drive(a2, 120, f => 1f / 60f, r2);
            bool same = r1.Count == r2.Count; for (int i = 0; same && i < r1.Count; i++) same = r1[i].X == r2[i].X && r1[i].W == r2[i].W;
            int anyHit = 0; var a3 = Rig(4, new SpringRig { Stiffness = 4f, Drag = 0.3f, JointRadius = 0.04f, MaxAngle = 25f });
            for (int f = 0; f < 120; f++) { Drive(a3, 1, _ => 1f / 60f, null); for (int i = 0; i < a3.Joints; i++) anyHit |= a3.Hit[i]; }
            check(same && (anyHit & SpringSolver.HitBody) != 0 && a1.Rest(0).W == 1f, $"spring: the SBSPRING flags see the chains pushed out of the legs (flags seen {anyHit}) and leave the motion as it was");
        }
        // 1. parity with the preview solver (scratchpad ctd/tools/springsim.py -> fixtures/spring_parity.json; the floor
        //    case - a cape-like sheet falling onto its back with FloorBand, MaxAngle, a torso and the ground, L043 -
        //    scratchpad capes_death/tools/mkfixture_floor.py -> fixtures/spring_parity_floor.json)
        foreach (var (file, what, minFlat) in new[] { ("spring_parity.json", "", -1), ("spring_parity_floor.json", " (lying on the floor)", 1) })
        {
            var fx = Path.Combine(AppContext.BaseDirectory, "fixtures", file);
            if (!File.Exists(fx)) { check(false, $"spring: parity fixture {file} missing"); continue; }
            using var d = JsonDocument.Parse(File.ReadAllText(fx));
            var r = d.RootElement; var rg = r.GetProperty("rig");
            float Opt(string k) => rg.TryGetProperty(k, out var e) ? e.GetSingle() : 0f;
            var rig = new SpringRig { Stiffness = rg.GetProperty("Stiffness").GetSingle(), Drag = rg.GetProperty("Drag").GetSingle(), Gravity = rg.GetProperty("Gravity").GetSingle(), JointRadius = rg.GetProperty("JointRadius").GetSingle(),
                                      MaxAngle = Opt("MaxAngle"), FloorBand = Opt("FloorBand") };
            var js = r.GetProperty("joints").EnumerateArray().ToList();
            var s = new SpringSolver(js.Select(j => j.GetProperty("parent").GetInt32()).ToArray(), js.Select(j => j.GetProperty("anchor").GetInt32()).ToArray(),
                js.Select(j => V(j.GetProperty("lpos"))).ToArray(), js.Select(j => Q(j.GetProperty("lrot"))).ToArray(), js.Select(j => V(j.GetProperty("axis"))).ToArray(), rig);
            float worst = 0; int n = 0; float lowest = 9;
            SpringSolver.Interpolate = false;   // these fixtures predate frame blending (cape system): their multi-step frames ran on one pose; 6k covers blending
            foreach (var f in r.GetProperty("frames").EnumerateArray())
            {
                var caps = f.GetProperty("caps").EnumerateArray().Select(c => new SCapsule { A = V(c, 0), B = V(c, 3), R = c[6].GetSingle() }).ToArray();
                s.Update(f.GetProperty("dt").GetSingle(), new[] { Q(f.GetProperty("ar")) }, new[] { V(f.GetProperty("ap")) }, caps, caps.Length, f.GetProperty("kin").GetBoolean());
                int i = 0;
                foreach (var q in f.GetProperty("out").EnumerateArray()) { worst = Math.Max(worst, QDist(s.Local[i++], Q(q))); }
                n++;
            }
            SpringSolver.Interpolate = true;
            for (int i = 0; i < s.Joints; i++) lowest = Math.Min(lowest, s.Tail(i).Y);
            check(n > 100 && worst < 1e-4f, $"spring: game solver matches the preview solver{what} over {n} frames (worst quaternion gap {worst:E1})");
            if (minFlat > 0) check(rig.FloorBand > 0 && lowest > 0f && Enumerable.Range(0, s.Joints).All(i => s.Tail(i).Y < 0.05f),
                                   $"spring: the floor fixture ends with the sheet lying flat on the floor (tails {lowest * 100:0.0}-5 cm)");
        }

        // 2. determinism: the same frame sequence twice gives bit-identical bones; uneven frame times too
        var a = new List<SQuat>(); var b = new List<SQuat>();
        Func<int, float> uneven = f => f % 7 == 0 ? 1 / 30f : f % 5 == 0 ? 0.011f : 1 / 60f;
        Drive(Rig(10), 900, uneven, a); Drive(Rig(10), 900, uneven, b);
        check(a.Count == b.Count && a.Zip(b, (x, y) => x.X == y.X && x.Y == y.Y && x.Z == y.Z && x.W == y.W).All(z => z), "spring: deterministic for a given frame sequence");
        check(a.All(q => !float.IsNaN(q.X) && !float.IsNaN(q.W)), "spring: no NaN under uneven frames");

        // 3. colliders: every tail stays out of the leg capsules (dynamic and kinematic)
        foreach (bool kin in new[] { false, true })
        {
            var s = Rig(12); var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 0.9f, 0) };
            // a thigh swung forward through the skirt front
            var caps = new[] { new SCapsule { A = new SVec(0.1f, 0.85f, 0.0f), B = new SVec(0.1f, 0.55f, 0.32f), R = 0.09f } };
            for (int f = 0; f < 120; f++) s.Update(1 / 60f, ar, ap, caps, 1, kin);
            float minGap = 9;
            for (int i = 0; i < s.Joints; i++)
            {
                var p = s.Tail(i); var ab = caps[0].B - caps[0].A; float t = Math.Max(0, Math.Min(1, SVec.Dot(p - caps[0].A, ab) / SVec.Dot(ab, ab)));
                minGap = Math.Min(minGap, (p - (caps[0].A + ab * t)).Length - caps[0].R - s.Rig.JointRadius);
            }
            check(minGap > (kin ? -0.02f : -0.01f), $"spring: tails stay out of a thigh capsule ({(kin ? "kinematic" : "dynamic")}, worst {minGap * 100:0.0} cm)");
        }

        // 4. Low quality (kinematic): no history - the pose depends on this frame only
        {
            var s1 = Rig(6); var s2 = Rig(6);
            Drive(s1, 200, f => 1 / 60f, null, kin: true);
            var r1 = new List<SQuat>(); var r2 = new List<SQuat>();
            Drive(s1, 1, f => 1 / 60f, r1, kin: true); Drive(s2, 1, f => 1 / 60f, r2, kin: true);
            check(r1.Zip(r2, (x, y) => QDist(x, y) < 1e-6f).All(z => z), "spring: Low quality is kinematic (no swing history)");
            check(s1.StepsTaken == 0, "spring: Low quality runs no simulation steps");
        }

        // 5. a long gap (pause, off screen) restarts from rest instead of exploding
        {
            var s = Rig(8); var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 0.9f, 0) }; var none = new SCapsule[0];
            for (int f = 0; f < 60; f++) s.Update(1 / 60f, ar, ap, none, 0, false);
            ap[0] = new SVec(5, 0.9f, 0); s.Update(2f, ar, ap, none, 0, false);
            float err = 0; for (int i = 0; i < s.Joints; i++) err = Math.Max(err, QDist(s.Local[i], SQuat.Identity));
            check(err < 1e-5f && s.StepsTaken == 1, "spring: a long frame gap resets the chains to rest");
            s.Update(0.5f / 60f, ar, ap, none, 0, false);
            check(s.StepsTaken == 0, "spring: a frame shorter than a step only re-aims the bones");
            for (int f = 0; f < 3; f++) s.Update(0.2f, ar, ap, none, 0, false);
            check(s.StepsTaken == SpringSolver.MaxSteps, "spring: a slow frame catches up at most MaxSteps steps");
        }

        // 6. cost: the largest pilot rig (12 chains x 3, 4 capsules) per frame
        {
            var s = Rig(12); Drive(s, 200, f => 1 / 60f, null);
            double us = double.MaxValue;
            for (int rep = 0; rep < 3; rep++) { var sw = Stopwatch.StartNew(); Drive(s, 10000, f => 1 / 60f, null); sw.Stop(); us = Math.Min(us, sw.Elapsed.TotalMilliseconds * 1000 / 10000); }
            check(us < 100, $"spring: 36 joints x 4 capsules cost {us:0.0} us per frame on this machine, best of 3 (budget 100 us)");
        }

        // 6b. world inertia (SpringRig.Inertia, SpringSolver.Carry; docs/sigilbound/art/GEAR_PHYSICS.md 5): the holder's own
        //     motion (run-in, knockback, turns, hero page spin) reaches the cloth; off at Inertia 0, never on a teleport
        {
            SpringSolver Run2(float inertia, Func<int, (SQuat, SVec)?> carry, int frames = 60)
            {
                var s = Rig(8, new SpringRig { Stiffness = 2.2f, Drag = 0.55f, JointRadius = 0.025f, MaxAngle = 30f, Inertia = inertia });
                var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 0.9f, 0) }; var none = new SCapsule[0];
                for (int f = 0; f < frames; f++) { var c = carry(f); if (c.HasValue) s.Carry(c.Value.Item1, c.Value.Item2); s.Update(1 / 60f, ar, ap, none, 0, false); }
                return s;
            }
            float MeanZ(SpringSolver s) { float z = 0; for (int i = 0; i < s.Joints; i++) z += s.Tail(i).Z; return z / s.Joints; }
            float Gap(SpringSolver x, SpringSolver y) { float g = 0; for (int i = 0; i < x.Joints; i++) g = Math.Max(g, QDist(x.Local[i], y.Local[i])); return g; }
            Func<int, (SQuat, SVec)?> run = f => f >= 20 ? (SQuat.Identity, new SVec(0, 0, -2.6f / 60f)) : ((SQuat, SVec)?)null;   // runs forward (+z) at 2.6 m/s
            var still = Run2(1f, f => null); var off = Run2(0f, run); var on = Run2(0.8f, run);
            check(Gap(still, off) == 0f, "spring: Inertia 0 ignores the holder's motion (cloth exactly as before world inertia)");
            check(MeanZ(still) - MeanZ(on) > 0.02f, $"spring: with world inertia a running hero's cloth trails behind ({(MeanZ(still) - MeanZ(on)) * 100:0.0} cm)");
            var jump = Run2(1f, f => f == 30 ? (SQuat.Identity, new SVec(0, 0, -1.2f)) : ((SQuat, SVec)?)null);
            float h90 = (float)Math.Sqrt(0.5);
            var snap = Run2(1f, f => f == 30 ? (new SQuat(0, h90, 0, h90), new SVec(0, 0, 0)) : ((SQuat, SVec)?)null);
            check(Gap(still, jump) == 0f && Gap(still, snap) == 0f, "spring: a teleport (1.2 m) or a snapped 90-degree turn is not carried (CarryLimit)");
            var spin = Run2(1f, f => f >= 20 ? (new SQuat(0, (float)Math.Sin(0.05), 0, (float)Math.Cos(0.05)), new SVec(0, 0, 0)) : ((SQuat, SVec)?)null);
            check(Gap(still, spin) > 1e-4f && Enumerable.Range(0, spin.Joints).All(i => !float.IsNaN(spin.Tail(i).X)), "spring: a hero page spin swings the cloth out (no NaN)");
            var a2 = Run2(0.8f, run); check(Gap(on, a2) == 0f, "spring: world inertia stays deterministic");
            check(ChainKinds.Defaults(ChainKind.Cape).Inertia > 0 && ChainKinds.Defaults(ChainKind.Hair).Inertia > 0 && ChainKinds.Defaults(ChainKind.Tail).Inertia > 0,
                  "spring: capes, hair and tails keep world inertia by default (GEAR_PHYSICS.md 5)");
        }

        // 6c. lying mode (SpringRig.LieHeight, L251): a part that curls up off the floor keeps the plain ground while the
        //     chain root is above LieHeight, and the whole chain lies on the floor once the root is below it
        {
            SpringSolver Curl(float floorBand, float lie, float rootY)
            {
                // one chain of 5 joints from the root: back, down, then curling up (rest directions point up at the end)
                var ax = new[] { new SVec(0, -0.1f, -0.15f), new SVec(0, -0.15f, -0.1f), new SVec(0, -0.05f, -0.17f), new SVec(0, 0.12f, -0.12f), new SVec(0, 0.17f, 0.03f) };
                var par = new int[5]; var anc = new int[5]; var lp = new SVec[5]; var lr = new SQuat[5];
                for (int i = 0; i < 5; i++) { par[i] = i - 1; anc[i] = i == 0 ? 0 : -1; lp[i] = i == 0 ? new SVec(0, 0, 0) : ax[i - 1]; lr[i] = SQuat.Identity; }
                var s2 = new SpringSolver(par, anc, lp, lr, ax, new SpringRig { Stiffness = 4f, Drag = 0.5f, JointRadius = 0.04f, MaxAngle = 30f, FloorBand = floorBand, LieHeight = lie });
                var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, rootY, 0) }; var caps = new[] { ChainKinds.Ground() };
                for (int f2 = 0; f2 < 120; f2++) s2.Update(1 / 60f, ar, ap, caps, 1, false);
                return s2;
            }
            var plain = Curl(0f, 0f, 0.39f); var stand = Curl(0.05f, 0.1f, 0.39f); var lying = Curl(0.05f, 0.1f, 0.02f);
            float gap = 0; for (int i = 0; i < plain.Joints; i++) gap = Math.Max(gap, QDist(plain.Local[i], stand.Local[i]));
            check(gap == 0f, "spring: with LieHeight a standing hero's curled tail meets only the plain ground (same as no floor band)");
            float top = 0; for (int i = 0; i < lying.Joints; i++) top = Math.Max(top, lying.Tail(i).Y);
            check(top < 0.12f && plain.Tail(4).Y > 0.2f, $"spring: with LieHeight the whole chain lies on the floor once its root is down (highest tail {top * 100:0.0} cm)");
        }

        // 6d. lying hold (LieHeight without FloorBand, wings, L253): while the chain root is low the chain eases back to its
        //     animated rest and holds it exactly (as a rigid part), whatever it was doing; above LieHeight it swings as usual
        {
            var rig = new SpringRig { Stiffness = 3f, Drag = 0.5f, JointRadius = 0.03f, MaxAngle = 20f, LieHeight = 0.5f, Inertia = 0.4f };
            var s3 = Rig(4, rig); var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 1.3f, 0) }; var none = new SCapsule[0];
            for (int f3 = 0; f3 < 40; f3++) { s3.Carry(SQuat.Identity, new SVec(0, 0, -0.05f)); s3.Update(1 / 60f, ar, ap, none, 0, false); }
            float swung = 0; for (int i = 0; i < s3.Joints; i++) swung = Math.Max(swung, QDist(s3.Local[i], SQuat.Identity));
            ap[0] = new SVec(0, 0.2f, 0);
            for (int f3 = 0; f3 < 60; f3++) s3.Update(1 / 60f, ar, ap, none, 0, false);   // a lying hero does not travel
            float held = 0; for (int i = 0; i < s3.Joints; i++) held = Math.Max(held, QDist(s3.Local[i], SQuat.Identity));
            check(swung > 1e-4f && held < 1e-6f, $"spring: LieHeight without a floor band holds the animated rest while the hero lies (swing standing {swung:E1}, lying {held:E1})");
        }

        // 6d2. MaxPull (owner's Godot cape package, max_horizontal_pull): a 12 m/s run-in carried with MaxPull 3 trails exactly as a
        //      3 m/s one, and less than uncapped, so a fast dash no longer streams the cape out flat
        {
            SpringSolver Run(float pull, float speed)
            {
                var rig = new SpringRig { Stiffness = 1.4f, Drag = 0.4f, Gravity = 1f, JointRadius = 0.03f, Inertia = 0.8f, MaxPull = pull };
                var s = Rig(5, rig); var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 1.3f, 0) }; var none = new SCapsule[0];
                for (int f = 0; f < 90; f++) { s.Carry(SQuat.Identity, new SVec(0, 0, -speed / 60f), 1 / 60f); s.Update(1 / 60f, ar, ap, none, 0, false); }
                return s;
            }
            float Trail(SpringSolver s) => -s.Tail(s.Joints - 1).Z;
            float fast = Trail(Run(0f, 12f)), capped = Trail(Run(3f, 12f)), slow = Trail(Run(0f, 3f));
            check(capped < fast - 0.05f && Math.Abs(capped - slow) < 1e-5f, $"spring: MaxPull caps the run carried into the cloth (hem trail at 12 m/s {fast * 100:0} cm, capped at 3 m/s {capped * 100:0} cm, a 3 m/s run {slow * 100:0} cm)");
        }

        // 6d3. Flutter (owner's cape package, hem flutter, no world wind): the hem ripples, more in a run than standing, the root
        //      bone barely moves, and Flutter 0 is the plain solver to the bit
        {
            float[] Hem(float flutter, float speed, int joint)
            {
                var rig = new SpringRig { Stiffness = 1.4f, StiffnessTip = 0.5f, Drag = 0.4f, DragTip = 0.55f, Gravity = 1f, JointRadius = 0.03f, Inertia = 0.8f, MaxPull = 3f, Flutter = flutter };
                var s = Rig(5, rig); var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 1.3f, 0) }; var none = new SCapsule[0];
                var ys = new float[60];
                for (int f = 0; f < 150; f++)
                {
                    s.Carry(SQuat.Identity, new SVec(0, 0, -speed / 60f), 1 / 60f); s.Update(1 / 60f, ar, ap, none, 0, false);
                    if (f >= 90) ys[f - 90] = s.Tail(joint).Y;
                }
                return ys;
            }
            float Range(float[] a) { float lo = 1e9f, hi = -1e9f; foreach (var v in a) { lo = Math.Min(lo, v); hi = Math.Max(hi, v); } return hi - lo; }
            float runHem = Range(Hem(0.6f, 6f, 4)), standHem = Range(Hem(0.6f, 0f, 4)), offHem = Range(Hem(0f, 6f, 4)), runRoot = Range(Hem(0.6f, 6f, 0));
            bool same = true; var a0 = Hem(0f, 6f, 4); var b0 = Hem(0f, 6f, 4); for (int i = 0; i < a0.Length; i++) same &= a0[i] == b0[i];
            check(runHem > offHem + 0.002f && runHem > standHem && runRoot < runHem * 0.25f && same,
                $"spring: Flutter ripples the hem, more in a run (hem bob {runHem * 100:0.0} cm running, {standHem * 100:0.0} cm standing, {offHem * 100:0.0} cm off; root {runRoot * 100:0.00} cm)");
        }

        // 6e. upright-only gravity (SpringRig.GravityFrom / GravityFull, stiff capes): gravity pulls the chain down while its root
        //     stands high, none when it is low (kneel, lunge, slump, lying), eased in between; 0 = gravity always, as before
        {
            SpringSolver Drop(float rootY, float from, float full, int frames = 90)
            {
                var s4 = Rig(1, new SpringRig { Stiffness = 1.5f, Drag = 0.5f, Gravity = 2f, JointRadius = 0.02f, GravityFrom = from, GravityFull = full });
                var ar = new[] { new SQuat(0.3826834f, 0, 0, 0.9238795f) }; var ap = new[] { new SVec(0, rootY, 0) }; var none = new SCapsule[0];   // a chain tilted 45 deg off vertical, as a stiff cape
                for (int f4 = 0; f4 < frames; f4++) s4.Update(1 / 60f, ar, ap, none, 0, false);
                return s4;
            }
            float Tip(SpringSolver x) => x.Tail(x.Joints - 1).Y;
            var always = Drop(1.2f, 0f, 0f); var standing = Drop(1.2f, 0.98f, 1.08f); var kneeling = Drop(0.85f, 0.98f, 1.08f); var noGrav = Drop(0.85f, 0f, 0f);
            var kneelNone = Rig(1, new SpringRig { Stiffness = 1.5f, Drag = 0.5f, Gravity = 0f, JointRadius = 0.02f });
            { var ar = new[] { new SQuat(0.3826834f, 0, 0, 0.9238795f) }; var ap = new[] { new SVec(0, 0.85f, 0) }; for (int f4 = 0; f4 < 90; f4++) kneelNone.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false); }
            check(Math.Abs(Tip(standing) - Tip(always)) < 1e-4f && standing.GravityFactor > 0.999f, "spring: upright-only gravity is full gravity while the chain root stands above GravityFull");
            check(Math.Abs(Tip(kneeling) - Tip(kneelNone)) < 1e-4f && kneeling.GravityFactor < 1e-3f, "spring: upright-only gravity is off while the chain root is below GravityFrom (kneel, slump, lying)");
            check(Tip(noGrav) < Tip(kneelNone) - 1e-3f, "spring: with GravityFrom/GravityFull at 0 gravity stays on at any height (as before)");
            var mid = Rig(1, new SpringRig { Stiffness = 1.5f, Drag = 0.5f, Gravity = 2f, JointRadius = 0.02f, GravityFrom = 0.98f, GravityFull = 1.08f });
            { var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 1.2f, 0) }; for (int f4 = 0; f4 < 30; f4++) mid.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false); ap[0] = new SVec(0, 0.85f, 0); mid.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false); }
            check(mid.GravityFactor > 0.5f && mid.GravityFactor < 1f, $"spring: upright-only gravity eases out over several steps when the hero drops (one step after: {mid.GravityFactor:0.00})");
        }

        // 6f. some gravity back for a lying hero (SpringRig.GravityLie): GravityLieShare at or below it, none in the kneel above its fade, off at 0
        {
            float Gf(float rootY, float lie)
            {
                var s5 = Rig(1, new SpringRig { Stiffness = 1.5f, Drag = 0.5f, Gravity = 2f, JointRadius = 0.02f, GravityFrom = 0.98f, GravityFull = 1.08f, GravityLie = lie });
                var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, rootY, 0) };
                for (int f5 = 0; f5 < 90; f5++) s5.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false);
                return s5.GravityFactor;
            }
            check(Math.Abs(Gf(0.4f, 0.65f) - SpringRig.GravityLieShare) < 1e-3f && Gf(0.85f, 0.65f) < 1e-3f && Gf(1.2f, 0.65f) > 0.999f, "spring: GravityLie brings gravity back while the hero lies, not in a kneel, and leaves standing alone");
            float Hang(float lie)
            {   // a chain held out level while its root falls 0.7 m in 14 steps: how far its tip is above the root at the end of the fall
                var s7 = Rig(1, new SpringRig { Stiffness = 1.5f, Drag = 0.65f, Gravity = 2f, JointRadius = 0.02f, GravityFrom = 0.8f, GravityFull = 0.95f, GravityLie = lie });
                var ar = new[] { new SQuat(0.7071068f, 0, 0, 0.7071068f) }; var ap = new[] { new SVec(0, 0.78f, 0) };
                for (int f7 = 0; f7 < 60; f7++) s7.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false);
                for (int f7 = 1; f7 <= 14; f7++) { ap[0] = new SVec(0, 0.78f - 0.05f * f7, 0); s7.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false); }
                return s7.Tail(s7.Joints - 1).Y - ap[0].Y;
            }
            check(Hang(0.5f) < Hang(0f) - 0.05f, $"spring: with GravityLie the cloth comes down with a falling hero (tip {Hang(0.5f):0.00} m above the root, {Hang(0f):0.00} without)");
            check(Gf(0.4f, 0f) < 1e-3f, "spring: without GravityLie upright-only gravity stays off while the hero lies (as before)");
        }

        // 6h. spin carry (SpringRig.SpinCarry): a chain behind a body that turns 30 degrees a step stays behind it; 0 = it is left standing
        {
            float Lag(float carry)
            {   // the angle between the chain's level direction and its rest direction after six fast steps
                var s8 = Rig(1, new SpringRig { Stiffness = 1.5f, Drag = 0.65f, JointRadius = 0.02f, SpinCarry = carry });
                var tilt = new SQuat(0.7071068f, 0, 0, 0.7071068f); var ap = new[] { new SVec(0, 0, 0) }; SQuat Yaw(int n) { double h = n * Math.PI / 12; return new SQuat(0, (float)Math.Sin(h), 0, (float)Math.Cos(h)); }
                for (int f8 = 0; f8 < 30; f8++) s8.Update(1 / 60f, new[] { tilt }, ap, new SCapsule[0], 0, false);
                var rest = s8.Tail(s8.Joints - 1);
                for (int f8 = 1; f8 <= 6; f8++) s8.Update(1 / 60f, new[] { (Yaw(f8) * tilt).Normalized }, ap, new SCapsule[0], 0, false);
                var want = Yaw(6).Rotate(rest); var got = s8.Tail(s8.Joints - 1); double a = Math.Atan2(want.X, want.Z), b = Math.Atan2(got.X, got.Z), e = Math.Abs(a - b); return (float)(Math.Min(e, 2 * Math.PI - e) * 180 / Math.PI);
            }
            float off = Lag(0f), on = Lag(0.7f);
            check(on < off * 0.6f && Lag(1f) < 15f, $"spring: SpinCarry takes the cloth along in a fast turn (lag {off:0} degrees without, {on:0} at 0.7)");
        }

        // 6g. floor friction (SpringRig.FloorGrip): a chain whose root stops above the floor comes to rest; at 0 it still slides
        {
            float Slide(float grip)
            {
                var s6 = Rig(1, new SpringRig { Stiffness = 0f, Drag = 0.02f, Gravity = 3f, JointRadius = 0.02f, FloorGrip = grip });
                var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 0.1f, 0) };
                var floor = new[] { new SCapsule { A = new SVec(0, -ChainKinds.GroundR, 0), B = new SVec(0, -ChainKinds.GroundR, 0), R = ChainKinds.GroundR } };
                for (int f6 = 0; f6 < 60; f6++) { if (f6 < 20) ap[0] = new SVec(f6 * 0.02f, 0.1f, 0); s6.Update(1 / 60f, ar, ap, floor, 1, false); }
                var a6 = s6.Tail(s6.Joints - 1); for (int f6 = 0; f6 < 10; f6++) s6.Update(1 / 60f, ar, ap, floor, 1, false);
                return (s6.Tail(s6.Joints - 1) - a6).Length;
            }
            float free = Slide(0f), held = Slide(0.8f);
            check(held < 2e-3f && held < free * 0.25f, $"spring: FloorGrip brings a chain on the floor to rest (moves {held * 100:0.00} cm in 10 steps, {free * 100:0.00} without)");
        }

        // 6i. the settings above are opt-in: no kind default has them, and only the heroes listed here do (a branch that gives them to
        //     a hero adds the entry, with its own proof). Every other chain moves bit for bit as before them (PR notes, 2026-12-11).
        {
            var optIn = new HashSet<string> { "leofric:cape" };   // GravityLie 0.55: his sheet cape settles onto his back face down (owner review 2026-12-14; cape_legs 14 / 1.5 cm)
            bool Uses(SpringRig r) => r.GravityLie != 0f || r.SpinCarry != 0f || r.FloorGrip != 0f;
            var kinds = Enum.GetValues(typeof(ChainKind)).Cast<ChainKind>().Where(k => Uses(ChainKinds.Defaults(k))).Select(k => k.ToString()).ToList();
            var wrong = SpringRigs.ById.Where(kv => Uses(kv.Value) != optIn.Contains(kv.Key)).Select(kv => kv.Key).ToList();
            check(kinds.Count == 0 && wrong.Count == 0, "spring: GravityLie, SpinCarry and FloorGrip are off except for the heroes listed in SpringTests 6i" + (kinds.Count + wrong.Count > 0 ? " - " + string.Join(", ", kinds.Concat(wrong)) : ""));
        }

        // 6j. lying gravity (SpringRig.LieGravity): only Talvo's and Vorgrim's tails have it; it fades in over 0-20 degrees of the tail
        //     base's elevation; on their real clips (spring_lie_fixture.mjs) the game and gear_sim.mjs agree, the run and the fall on the
        //     back come out bit for bit as without it; Roll and Defeat_Slump are the only two clips it may change; and face down the tail comes to the floor, in Low quality too
        {
            var with = SpringRigs.ById.Where(kv => kv.Value.LieGravity != 0f).Select(kv => kv.Key).OrderBy(k => k).ToList();
            bool kinds = Enum.GetValues(typeof(ChainKind)).Cast<ChainKind>().All(k => ChainKinds.Defaults(k) == null || ChainKinds.Defaults(k).LieGravity == 0f);
            check(with.SequenceEqual(new[] { "talvo:tail", "vorgrim:tail" }) && kinds, $"spring: only the two long tails have lying gravity ({string.Join(", ", with)})");
            float Share(double deg) => SpringSolver.LieGravityShare((float)Math.Sin(deg * Math.PI / 180));
            float step = 0; for (double d = -10; d < 30; d += 0.5) step = Math.Max(step, Share(d + 0.5) - Share(d));
            check(Share(-90) == 0f && Share(-1) == 0f && Share(0) == 0f && Share(10) > 0.3f && Share(10) < 0.7f && Share(20.1) == 1f && step < 0.05f,
                  $"spring: lying gravity fades in from 0 to 20 degrees (largest change in half a degree {step * 100:0.0}%)");
            var fx = Path.Combine(AppContext.BaseDirectory, "fixtures", "spring_lie_gravity.json");
            if (!File.Exists(fx)) check(false, "spring: fixture spring_lie_gravity.json missing (node spring_lie_fixture.mjs)");
            else
            {
                using var d = JsonDocument.Parse(File.ReadAllText(fx));
                foreach (var hero in d.RootElement.GetProperty("heroes").EnumerateObject())
                {
                    var rig = SpringRigs.ById[hero.Name + ":tail"]; var none = new SpringRig();
                    foreach (var fi in typeof(SpringRig).GetFields().Where(x => !x.IsStatic)) fi.SetValue(none, fi.GetValue(rig));
                    none.LieGravity = 0f;
                    var js = hero.Value.GetProperty("joints").EnumerateArray().ToList();
                    SpringSolver Make(SpringRig r) => new SpringSolver(js.Select(j => j.GetProperty("parent").GetInt32()).ToArray(), js.Select(j => j.GetProperty("parent").GetInt32() < 0 ? 0 : -1).ToArray(),
                        js.Select(j => V(j.GetProperty("lpos"))).ToArray(), js.Select(j => Q(j.GetProperty("lrot"))).ToArray(), js.Select(j => V(j.GetProperty("axis"))).ToArray(), r);
                    // the only two clips of theirs it may change (lead, 2026-12-11). Swimming and the root-motion roll lift the tail too, but no hero plays them.
                    var allowed = new HashSet<string> { "Roll", "Defeat_Slump" }; var unplayed = new HashSet<string> { "Roll_RM", "Swim_Fwd_Loop" };
                    var lift = hero.Value.GetProperty("lift").EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetDouble());
                    var missing = AnimStyle.HdClips.Where(c => !lift.ContainsKey(c)).ToList();
                    var raised = lift.Where(x => x.Value > 0).Select(x => x.Key).Where(c => !unplayed.Contains(c)).OrderBy(c => c).ToList();
                    check(missing.Count == 0 && raised.SequenceEqual(allowed.OrderBy(c => c)),
                          $"spring: Roll and Defeat_Slump are the only clips {hero.Name} plays that lying gravity can change ({lift.Count} clips; raised: {string.Join(", ", raised)}{(missing.Count > 0 ? "; not measured: " + string.Join(", ", missing) : "")})");
                    foreach (var clip in hero.Value.GetProperty("clips").EnumerateObject())
                    {
                        var on = Make(rig); var off = Make(none); var low = Make(rig); float worst = 0, change = 0, rollEnd = 0; int n = 0;
                        foreach (var f in clip.Value.EnumerateArray())
                        {
                            var ar = new[] { Q(f.GetProperty("ar")) }; var ap = new[] { V(f.GetProperty("ap")) }; var cv = f.GetProperty("caps"); var caps = new SCapsule[cv.GetArrayLength() / 7];
                            for (int k = 0; k < caps.Length; k++) caps[k] = new SCapsule { A = V(cv, k * 7), B = V(cv, k * 7 + 3), R = cv[k * 7 + 6].GetSingle() };
                            if (f.GetProperty("c") is var m && m.ValueKind == JsonValueKind.Array) { on.Carry(Q(m), V(m, 4)); off.Carry(Q(m), V(m, 4)); }
                            on.Update(1 / 60f, ar, ap, caps, caps.Length, false); off.Update(1 / 60f, ar, ap, caps, caps.Length, false); low.Update(1 / 60f, ar, ap, caps, caps.Length, true);
                            var o = f.GetProperty("out");
                            for (int i = 0; i < on.Joints; i++)
                            {
                                worst = Math.Max(worst, QDist(on.Local[i], new SQuat(o[i * 4].GetSingle(), o[i * 4 + 1].GetSingle(), o[i * 4 + 2].GetSingle(), o[i * 4 + 3].GetSingle())));
                                change = Math.Max(change, (on.Tail(i) - off.Tail(i)).Length);
                            }
                            rollEnd = Enumerable.Range(0, on.Joints).Max(i => (on.Tail(i) - off.Tail(i)).Length); if (rollEnd < 1e-3f) rollEnd = 0f;
                            n++;
                        }
                        check(n >= 40 && worst < 1e-4f, $"spring: {hero.Name}'s tail in {clip.Name}: the game's solver matches gear_sim.mjs over {n} frames (worst quaternion gap {worst:E1})");
                        if (!allowed.Contains(clip.Name)) { check(change == 0f, $"spring: lying gravity changes nothing in {hero.Name}'s {clip.Name}"); continue; }
                        if (clip.Name == "Roll") { check(change > 0.2f && rollEnd == 0f, $"spring: {hero.Name}'s tail hangs over the body in the dodge and ends it as before (changed by up to {change * 100:0} cm)"); continue; }
                        // measured from the tail's own root, for every hero (owner 2026-12-13, L310): a bulky hero's pelvis sits high face down
                        // (Vorgrim's tail root 63 cm), so a fixed height failed a tail that only goes down. On the floor = no joint more than
                        // 5 cm above the root, the tip under 20 cm, and lying gravity lowers the highest joint by more than 20 cm against it off.
                        float Tip(SpringSolver s) => s.Tail(s.Joints - 1).Y; float Top(SpringSolver s) => Enumerable.Range(0, s.Joints).Max(i => s.Tail(i).Y);
                        float Arch(SpringSolver s) => Top(s) - s.Head(0).Y;
                        check(Top(off) - Top(on) > 0.2f && Arch(on) < 0.05f && Tip(on) < 0.2f && Arch(low) < 0.05f && Tip(low) < 0.2f,
                              $"spring: {hero.Name} lies face down with the tail on the floor (highest joint {Top(off) * 100:0} -> {Top(on) * 100:0} cm, {Arch(on) * 100:0} cm above its root at {on.Head(0).Y * 100:0} cm; tip {Tip(off) * 100:0} -> {Tip(on) * 100:0} cm; Low quality {Arch(low) * 100:0} cm above the root, tip {Tip(low) * 100:0} cm)");
                    }
                }
            }
        }

        // 6k. cape system (docs/sigilbound/art/CAPE_SYSTEM.md): frame blending, Hang, Sheet, Segments and Under.
        {
            // opt-in: no kind default has Hang/Sheet/Segments; only the proof heroes do until the real-build verdict
            var optIn = new HashSet<string> { "clemence:cape", "leofric:cape", "stormbearer:cape", "vorgrim:cape", "talvo:tail", "kaija:cape", "ottavia:cape", "ysabeau:softwings" };
            bool Uses(SpringRig r) => r.Hang != 0f || r.Sheet != 0f || r.Segments != 0f || r.Under != 0f;
            var kinds = Enum.GetValues(typeof(ChainKind)).Cast<ChainKind>().Where(k => Uses(ChainKinds.Defaults(k))).Select(k => k.ToString()).ToList();
            var wrong = SpringRigs.ById.Where(kv => Uses(kv.Value) != optIn.Contains(kv.Key)).Select(kv => kv.Key).ToList();
            check(kinds.Count == 0 && wrong.Count == 0, "spring: Hang, Sheet, Segments and Under are off except for the cape-system heroes listed in SpringTests 6k" + (kinds.Count + wrong.Count > 0 ? " - " + string.Join(", ", kinds.Concat(wrong)) : ""));

            // Under: a hero on his back (the anchor pitched so the chain root faces the floor, 20 cm up) with a thigh lying across the
            // cape's path. Without it the first joint is not on the floor rule (its rest runs level) and the strand is held up on the thigh
            // (the step to flat neighbours is the fin, real build 49176798256); with it every joint lies at joint height on the floor
            // under the leg. Standing: untouched.
            {
                SpringSolver Lying(SpringRig r) => new SpringSolver(new[] { -1, 0, 1, 2 }, new[] { 0, -1, -1, -1 }, new[] { new SVec(0, 0, -0.15f), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0) },
                    new[] { SQuat.Identity, SQuat.Identity, SQuat.Identity, SQuat.Identity }, new[] { new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0) }, r);
                float High(SpringRig r, float pitchDeg, float ay)
                {
                    var s = Lying(r); float a = pitchDeg * (float)Math.PI / 360f; var ar = new[] { new SQuat((float)Math.Sin(a), 0, 0, (float)Math.Cos(a)) }; var ap = new[] { new SVec(0, ay, 0) };
                    var leg = new[] { new SCapsule { A = new SVec(-0.3f, 0.08f, 0.45f), B = new SVec(0.3f, 0.08f, 0.45f), R = 0.08f } };
                    for (int f = 0; f < 120; f++) s.Update(1 / 60f, ar, ap, leg, 1, false);
                    return Enumerable.Range(0, s.Joints).Max(i => s.Tail(i).Y);
                }
                var cape = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, FloorBand = 0.05f };
                var under = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, FloorBand = 0.05f, Under = 1f };
                float off = High(cape, -90f, 0.2f), on = High(under, -90f, 0.2f), standA = High(cape, 0f, 1.3f), standB = High(under, 0f, 1.3f);
                check(off - on > 0.02f && on < 0.03f && standA == standB,
                      $"spring: Under lays a cape flat under a hero on his back, under the leg (highest joint {off * 100:0.0} -> {on * 100:0.0} cm; standing unchanged {standA == standB})");
            }

            // one chain of 4 x 0.25 m hanging from a shoulder anchor; the anchor pitched forward by `pitch` degrees (a back bent over)
            SpringSolver Cape(SpringRig r) => new SpringSolver(new[] { -1, 0, 1, 2 }, new[] { 0, -1, -1, -1 }, new[] { new SVec(0, 0, -0.15f), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0) },
                new[] { SQuat.Identity, SQuat.Identity, SQuat.Identity, SQuat.Identity }, new[] { new SVec(0, -0.25f, -0.02f), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0) }, r);
            float TipY(SpringRig r, float pitch, int frames = 120)
            {
                var s = Cape(r); float a = pitch * (float)Math.PI / 360f; var ar = new[] { new SQuat((float)Math.Sin(a), 0, 0, (float)Math.Cos(a)) }; var ap = new[] { new SVec(0, 1.3f, 0) };
                for (int f = 0; f < frames; f++) s.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false);
                return s.Tail(3).Y - 1.3f;
            }
            // the cape kind's defaults (no gravity: the shipped kit capes before upright gravity), with and without Hang
            var stiff = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f };
            var hung = new SpringRig { Stiffness = 2.2f, Drag = 0.55f, Gravity = 0f, JointRadius = 0.025f, MaxAngle = 12f, Hang = 1f };
            // pitched 120 degrees (back past level, the roll's dive): without Hang the swing limit holds the cape up off the back; with it, it hangs
            float up0 = TipY(stiff, -120f), up1 = TipY(hung, -120f), st0 = TipY(stiff, 0f), st1 = TipY(hung, 0f);
            check(up0 > 0.3f && up1 < -0.3f && st0 == st1,
                  $"spring: Hang drapes a cape off a back pitched 120 degrees (tip {up0 * 100:0} -> {up1 * 100:0} cm from its root) and leaves a standing pose bit for bit ({st0 * 100:0.0} cm)");

            // Sheet: two strands, a capsule pushed between them from the side holds one; with Sheet they stay within SheetStretch of their spacing
            float Open(SpringRig r)
            {
                var s = new SpringSolver(new[] { -1, 0, 1, -1, 3, 4 }, new[] { 0, -1, -1, 0, -1, -1 },
                    new[] { new SVec(-0.05f, 0, 0), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0), new SVec(0.05f, 0, 0), new SVec(0, -0.25f, 0), new SVec(0, -0.25f, 0) },
                    Enumerable.Repeat(SQuat.Identity, 6).ToArray(), Enumerable.Repeat(new SVec(0, -0.25f, 0), 6).ToArray(), r);
                var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 1.2f, 0) }; float worst = 0;
                for (int f = 0; f < 90; f++)
                {
                    float x = -0.4f + f * 0.006f;   // a leg sweeping in from the left at the hem
                    var caps = new[] { new SCapsule { A = new SVec(x, 0.2f, -0.3f), B = new SVec(x, 0.6f, 0.3f), R = 0.08f } };
                    s.Update(1 / 60f, ar, ap, caps, 1, false);
                    worst = Math.Max(worst, (s.Tail(5) - s.Tail(2)).Length);
                }
                return worst;
            }
            float open0 = Open(new SpringRig { Stiffness = 1f, Drag = 0.5f, JointRadius = 0.02f }), open1 = Open(new SpringRig { Stiffness = 1f, Drag = 0.5f, JointRadius = 0.02f, Sheet = 1f });
            check(open1 < open0 * 0.8f && open1 < 0.1f * SpringRig.SheetStretch + 0.06f,
                  $"spring: Sheet keeps two strands together when a leg pushes one aside (hem gap {open0 * 100:0.0} -> {open1 * 100:0.0} cm, rest 10 cm)");

            // Segments: a capsule across the middle of a long bone (both ends clear) is pushed out only when whole bones collide
            float Mid(SpringRig r)
            {
                var s = new SpringSolver(new[] { -1 }, new[] { 0 }, new[] { new SVec(0, 0, 0) }, new[] { SQuat.Identity }, new[] { new SVec(0, -0.6f, 0) }, r);
                var cap = new SCapsule { A = new SVec(-0.3f, 0.7f, 0.03f), B = new SVec(0.3f, 0.7f, 0.03f), R = 0.08f };
                for (int f = 0; f < 60; f++) s.Update(1 / 60f, new[] { SQuat.Identity }, new[] { new SVec(0, 1f, 0) }, new[] { cap }, 1, false);
                var h = new SVec(0, 1f, 0); var t = s.Tail(0); var d = t - h;
                float u = Math.Max(0f, Math.Min(1f, SVec.Dot(new SVec(0, 0.7f, 0.03f) - h, d) / SVec.Dot(d, d)));
                var p = h + d * u; return (float)Math.Sqrt((p.Y - 0.7f) * (p.Y - 0.7f) + (p.Z - 0.03f) * (p.Z - 0.03f)) - cap.R - r.JointRadius;
            }
            float m0 = Mid(new SpringRig { Stiffness = 1f, Drag = 0.5f, JointRadius = 0.02f }), m1 = Mid(new SpringRig { Stiffness = 1f, Drag = 0.5f, JointRadius = 0.02f, Segments = 1f });
            check(m0 < -0.05f && m1 > -0.005f, $"spring: Segments keeps the middle of a bone out of a leg its joints clear (bone {-m0 * 100:0.0} -> {Math.Max(0f, -m1) * 100:0.0} cm inside)");

            // frame blending: the same motion at 15 fps lands closer to 60 fps with it than without (the legs no longer jump a whole frame at once)
            float Gap(bool blend)
            {
                var r60 = new List<SQuat>(); var r15 = new List<SQuat>();
                SpringSolver.Interpolate = blend;
                var s60 = Rig(4, new SpringRig { Stiffness = 1.5f, Drag = 0.4f, JointRadius = 0.04f }); var s15 = Rig(4, new SpringRig { Stiffness = 1.5f, Drag = 0.4f, JointRadius = 0.04f });
                var all60 = new List<SQuat>(); Drive(s60, 240, _ => 1f / 60f, all60);
                // 15 fps: drive with the same motion sampled every 4th frame
                var ar = new SQuat[1]; var ap = new SVec[1]; var caps = new SCapsule[4]; float worst = 0;
                for (int f = 0; f < 240; f += 4)
                {
                    float t = f / 60f, ang = 0.7f * (float)Math.Sin(t * 3);
                    ar[0] = new SQuat(0, (float)Math.Sin(ang / 2), 0, (float)Math.Cos(ang / 2)); ap[0] = new SVec(0.1f * (float)Math.Sin(t * 2), 0.9f, 0.2f * (float)Math.Sin(t * 4));
                    var kL = new SVec(0.1f, 0.45f, 0.3f * (float)Math.Sin(t * 6)); var kR = new SVec(-0.1f, 0.45f, -0.3f * (float)Math.Sin(t * 6));
                    caps[0] = new SCapsule { A = new SVec(0.1f, 0.85f, 0), B = kL, R = 0.09f }; caps[1] = new SCapsule { A = kL, B = new SVec(0.1f, 0.05f, 0), R = 0.07f };
                    caps[2] = new SCapsule { A = new SVec(-0.1f, 0.85f, 0), B = kR, R = 0.09f }; caps[3] = new SCapsule { A = kR, B = new SVec(-0.1f, 0.05f, 0), R = 0.07f };
                    s15.Update(f == 0 ? 1 / 60f : 4 / 60f, ar, ap, caps, 4, false);
                    int k = f * s60.Joints; for (int i = 0; i < s60.Joints; i++) worst = Math.Max(worst, QDist(s15.Local[i], all60[k + i]));
                }
                SpringSolver.Interpolate = true;
                return worst;
            }
            float g0 = Gap(false), g1 = Gap(true);
            check(g1 < g0, $"spring: frame blending brings 15 fps cloth closer to 60 fps (worst quaternion gap {g0:E1} -> {g1:E1})");

            // parity: the game's solver matches gear_sim.mjs on Clemence's and Vorgrim's capes played at 20 fps (blended steps, Hang, Sheet, Segments)
            var fx = Path.Combine(AppContext.BaseDirectory, "fixtures", "spring_cape.json");
            if (!File.Exists(fx)) check(false, "spring: fixture spring_cape.json missing (node spring_cape_fixture.mjs)");
            else
            {
                using var d = JsonDocument.Parse(File.ReadAllText(fx));
                foreach (var hero in d.RootElement.GetProperty("heroes").EnumerateObject())
                {
                    var js = hero.Value.GetProperty("joints").EnumerateArray().ToList();
                    var s = new SpringSolver(js.Select(j => j.GetProperty("parent").GetInt32()).ToArray(), js.Select(j => j.GetProperty("anchor").GetInt32()).ToArray(),
                        js.Select(j => V(j.GetProperty("lpos"))).ToArray(), js.Select(j => Q(j.GetProperty("lrot"))).ToArray(), js.Select(j => V(j.GetProperty("axis"))).ToArray(), SpringRigs.ById[hero.Name + ":cape"]);
                    float worst = 0; int n = 0;
                    foreach (var f in hero.Value.GetProperty("frames").EnumerateArray())
                    {
                        var arj = f.GetProperty("ar"); var apj = f.GetProperty("ap"); var cv = f.GetProperty("caps");
                        var ar = new SQuat[arj.GetArrayLength() / 4]; for (int k = 0; k < ar.Length; k++) ar[k] = new SQuat(arj[k * 4].GetSingle(), arj[k * 4 + 1].GetSingle(), arj[k * 4 + 2].GetSingle(), arj[k * 4 + 3].GetSingle());
                        var ap = new SVec[apj.GetArrayLength() / 3]; for (int k = 0; k < ap.Length; k++) ap[k] = V(apj, k * 3);
                        var caps = new SCapsule[cv.GetArrayLength() / 7]; for (int k = 0; k < caps.Length; k++) caps[k] = new SCapsule { A = V(cv, k * 7), B = V(cv, k * 7 + 3), R = cv[k * 7 + 6].GetSingle() };
                        s.Update(f.GetProperty("dt").GetSingle(), ar, ap, caps, caps.Length, f.GetProperty("kin").GetBoolean());
                        var o = f.GetProperty("out");
                        for (int i = 0; i < s.Joints; i++) worst = Math.Max(worst, QDist(s.Local[i], new SQuat(o[i * 4].GetSingle(), o[i * 4 + 1].GetSingle(), o[i * 4 + 2].GetSingle(), o[i * 4 + 3].GetSingle())));
                        n++;
                    }
                    check(n >= 60 && worst < 1e-4f, $"spring: {hero.Name}'s cape at 20 fps with the cape system: the game's solver matches gear_sim.mjs over {n} frames (worst quaternion gap {worst:E1})");
                }
            }
        }

        // 7. clip overrides name real clips and change only their own heroes
        foreach (var kv in AnimStyle.HdOverrides)
        {
            var o = kv.Value; var st = AnimStyle.Hd(kv.Key);
            var names = new[] { o.Idle, o.Run }.Concat(o.BigHit ?? new string[0]).Concat(o.Strike ?? new string[0]).Where(x => x != null).ToList();
            bool real = names.All(n => AnimStyle.HdClips.Contains(n));
            bool applied = (o.Idle == null || st.Idle == o.Idle) && (o.Run == null || AnimStyle.HdAliasesFor(kv.Key)["Run"] == o.Run) && (o.Strike == null || st.Strike.SequenceEqual(o.Strike)) && (o.BigHit == null || st.BigHit.SequenceEqual(o.BigHit));
            check(real && applied, $"clip override {kv.Key}: {string.Join(",", names)}");
        }
        check(AnimStyle.HdAliasesFor("aldric")["Run"] == "Jog_Fwd_Loop" && ReferenceEquals(AnimStyle.HdAliasesFor("aldric"), AnimStyle.HdAliases), "clip override: other heroes keep the shared aliases");

        // 8. data: every spring-rigged GLB has chains of >= 2 bones + tip, <= 255 joints, and a SpringRigs entry
        string models = null;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        { var p = Path.Combine(dir.FullName, "unity", "Tools~", "models", "heroes_hd"); if (Directory.Exists(p)) { models = p; break; } }
        if (models == null) { bool ci = Environment.GetEnvironmentVariable("CI") == "true"; check(!ci, "spring: models not found here" + (ci ? "" : " (skipped)")); return; }
        // accessory metal maps (blenderforge/hd_materials.py): every listed hero has its map, every map is listed
        var matIndex = Path.Combine(models, "index_mat.txt");
        var listed = File.Exists(matIndex) ? File.ReadAllLines(matIndex).Where(l => l.Trim().Length > 0).Select(l => l.Trim()).ToList() : new List<string>();
        var maps = Directory.GetFiles(models, "SB_Hero_*_HD_mat.png").Select(f => { var n = Path.GetFileName(f).Substring(8); return n.Substring(0, n.Length - 11); }).ToList();
        check(listed.All(maps.Contains) && maps.All(listed.Contains), $"materials: {maps.Count} accessory metal maps, all listed in index_mat.txt");
        var rigged = new List<string>(); var mountMiss = new List<string>(); int humanoid = 0, other = 0; var arch = new Dictionary<string, GearArchetype>();
        foreach (var f in Directory.GetFiles(models, "SB_Hero_*_HD.glb").OrderBy(x => x))
        {
            var id = Path.GetFileName(f).Substring(8); id = id.Substring(0, id.Length - 7);
            var bytes = File.ReadAllBytes(f); int n = BitConverter.ToInt32(bytes, 12);
            using var d = JsonDocument.Parse(System.Text.Encoding.UTF8.GetString(bytes, 20, n));
            var names = d.RootElement.GetProperty("nodes").EnumerateArray().Select(x => x.TryGetProperty("name", out var nm) ? nm.GetString() : "").ToList();
            // 8b. gear mount sockets (Core/GearMounts, CAPE_STANDARD 9): every humanoid hero has a bone for every socket
            if (names.Contains("pelvis") && names.Contains("spine_03"))
            {
                humanoid++;
                foreach (var m in GearMounts.All) if (GearMounts.BoneOf(m, names.Contains) == null) mountMiss.Add($"{id}:{m.Name}");
                var wp = NodeWorld(d.RootElement);
                float Y(string b) => names.IndexOf(b) is int k && k >= 0 ? wp[k].Y : 0f;
                float span = names.Contains("upperarm_l") && names.Contains("upperarm_r") ? System.Numerics.Vector3.Distance(wp[names.IndexOf("upperarm_l")], wp[names.IndexOf("upperarm_r")]) : 0f;
                var prof = RigProfiles.Of(id);
                arch[id] = GearMounts.ArchetypeOf(prof != null && prof.Skeleton == SkeletonKind.Brute, names.Any(GearMounts.IsTailChain), span, Y("Head"));
            }
            else other++;
            var sb = names.Where(x => x.StartsWith("sb_")).ToList();
            if (sb.Count == 0) { if (SpringRigs.Has(id)) check(false, $"spring: {id} has settings but no chains"); continue; }
            rigged.Add(id);
            var chains = sb.GroupBy(x => x.Split('_')[1]).ToList();
            int joints = d.RootElement.GetProperty("skins")[0].GetProperty("joints").GetArrayLength();
            bool ok = chains.All(g => g.Count() >= 3 && g.Select(x => int.Parse(x.Split('_')[2])).OrderBy(x => x).SequenceEqual(Enumerable.Range(0, g.Count())));
            // settings: a SpringRigs entry, or the kind defaults for a hero the physics standard rigged (models/physics/overrides.json)
            bool settings = SpringRigs.Has(id) || PhysicsTests.Overrides(models).ContainsKey(id);
            check(ok && joints <= 255 && settings, $"spring: {id} {chains.Count} chains, {joints} joints, settings {(settings ? "found" : "MISSING")}");
        }
        check(humanoid > 0 && mountMiss.Count == 0, $"mounts: all {GearMounts.All.Length} gear mount sockets resolve on {humanoid} humanoid heroes ({other} creatures without the humanoid spine skipped){(mountMiss.Count > 0 ? "; missing " + string.Join(",", mountMiss.Take(12)) : "")}");
        // 8c. body archetypes (GearMounts.ArchetypeOf): the list goes in CAPE_STANDARD 9; known cases checked
        foreach (var g in arch.GroupBy(kv => kv.Value).OrderBy(g => g.Key)) Console.WriteLine($"  archetype {g.Key} {g.Count()}: {(g.Key == GearArchetype.Standard ? "(the rest)" : string.Join(" ", g.Select(kv => kv.Key).OrderBy(x => x)))}");
        GearArchetype A(string h) => arch.TryGetValue(h, out var a) ? a : GearArchetype.Standard;
        check(arch.Count == 0 || (A("vorgrim") == GearArchetype.Tailed && A("ysabeau") != GearArchetype.Tailed && A("leofric") == GearArchetype.Standard),
            $"mounts: archetypes - vorgrim {A("vorgrim")} (Tailed), ysabeau {A("ysabeau")} (wings are not a tail), leofric {A("leofric")} (Standard)");
        check(SpringRigs.ById.Keys.Select(SpringRigs.HeroOf).All(rigged.Contains), $"spring: every SpringRigs entry is rigged ({string.Join(",", rigged)})");
    
    // world positions of a glTF's nodes at rest (translation, rotation, scale down the hierarchy)
    static System.Numerics.Vector3[] NodeWorld(JsonElement root)
    {
        var nodes = root.GetProperty("nodes").EnumerateArray().ToList(); int n = nodes.Count;
        var parent = Enumerable.Repeat(-1, n).ToArray();
        for (int i = 0; i < n; i++) if (nodes[i].TryGetProperty("children", out var ch)) foreach (var c in ch.EnumerateArray()) parent[c.GetInt32()] = i;
        var local = new System.Numerics.Matrix4x4[n]; var world = new System.Numerics.Matrix4x4?[n];
        float[] F(JsonElement e, string k, float[] def) => e.TryGetProperty(k, out var a) ? a.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray() : def;
        for (int i = 0; i < n; i++)
        {
            var t = F(nodes[i], "translation", new[] { 0f, 0f, 0f }); var r = F(nodes[i], "rotation", new[] { 0f, 0f, 0f, 1f }); var sc = F(nodes[i], "scale", new[] { 1f, 1f, 1f });
            local[i] = System.Numerics.Matrix4x4.CreateScale(sc[0], sc[1], sc[2]) * System.Numerics.Matrix4x4.CreateFromQuaternion(new System.Numerics.Quaternion(r[0], r[1], r[2], r[3])) * System.Numerics.Matrix4x4.CreateTranslation(t[0], t[1], t[2]);
        }
        System.Numerics.Matrix4x4 W(int i) => world[i] ??= parent[i] < 0 ? local[i] : local[i] * W(parent[i]);
        return Enumerable.Range(0, n).Select(i => W(i).Translation).ToArray();
    }
}
}
