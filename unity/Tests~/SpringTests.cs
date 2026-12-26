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
        // 0. a held item on its handle (SpringRig.HangItem, Holt's coal pot): straight down whatever the hand does, from the first frame, on Low
        //    quality too, and a hand that jumps can't throw it past the swing limit (the coals stay in)
        {
            var rig = SpringRigs.Of("holt", ChainKind.Chain);
            check(rig.HangItem > 0f && rig.MaxAngle > 0 && rig.MaxAngle < 90, "spring: Holt's pot hangs (HangItem) and has a swing limit under 90 degrees");
            SpringSolver Pot() => new SpringSolver(new[] { -1 }, new[] { 0 }, new[] { new SVec(0, 0, 0) }, new[] { SQuat.Identity }, new[] { new SVec(0, -0.39f, 0) }, rig);
            float Down(SpringSolver s, SQuat hand) => -((hand * s.Local[0]).Normalized.Rotate(new SVec(0, -1f, 0))).Y;   // 1 = straight down
            var none = new SCapsule[0]; float s45 = (float)Math.Sin(Math.PI / 8), c45 = (float)Math.Cos(Math.PI / 8); float worst = 1f, low = 1f;
            foreach (var hand in new[] { SQuat.Identity, new SQuat(1, 0, 0, 0), new SQuat(s45, 0, 0, c45), new SQuat(0, 0, (float)Math.Sqrt(0.5), (float)Math.Sqrt(0.5)) })
            {
                var live = Pot(); live.Update(1f / 60f, new[] { hand }, new[] { new SVec(0, 1.4f, 0) }, none, 0, false); worst = Math.Min(worst, Down(live, hand));
                var still = Pot(); still.Update(1f / 60f, new[] { hand }, new[] { new SVec(0, 1.4f, 0) }, none, 0, true); low = Math.Min(low, Down(still, hand));
            }
            check(worst > 0.999f && low > 0.999f, $"spring: a hanging item points straight down in every hand pose, first frame {worst:0.000} and Low quality {low:0.000}");
            {   // the handle lies across the forearm whatever way the wrist is bent (it ran along the arm and cut the bracer), and does not flip
                var g = Pot(); float along = 0f, turn = 0f; SVec was = new SVec(0, 0, 0);
                for (int f = 0; f < 120; f++)
                {
                    double t = f / 60.0; var arm = new SVec((float)Math.Sin(t * 2), 0.2f, (float)Math.Cos(t * 2)).Normalized;
                    var hand = (new SQuat(0, (float)Math.Sin(t), 0, (float)Math.Cos(t)) * new SQuat((float)Math.Sin(t * 0.7), 0, 0, (float)Math.Cos(t * 0.7))).Normalized;
                    g.Arm = new[] { arm }; g.Update(1f / 60f, new[] { hand }, new[] { new SVec(0, 1.4f, 0) }, none, 0, false);
                    var bar = (hand * g.Local[0]).Normalized.Rotate(new SVec(1, 0, 0)); along = Math.Max(along, Math.Abs(SVec.Dot(bar, arm))); if (f > 0) turn = Math.Max(turn, 1f - SVec.Dot(bar, was)); was = bar;
                }
                check(along < 0.15f && turn < 0.05f, $"spring: a hanging item's handle lies across the forearm (along it {along:0.00}) and turns smoothly ({turn:0.000})");
            }
            var thrown = Pot(); float least = 1f;
            for (int f = 0; f < 240; f++)
            {
                bool up = f % 60 >= 30; var hand = up ? new SQuat(1, 0, 0, 0) : SQuat.Identity;   // the hand jumps 1 m and turns over, twice a second
                thrown.Update(1f / 60f, new[] { hand }, new[] { up ? new SVec(0.5f, 1.7f, 0.3f) : new SVec(0, 0.75f, 0) }, none, 0, false); least = Math.Min(least, Down(thrown, hand));
            }
            check(least >= (float)Math.Cos(rig.MaxAngle * Math.PI / 180.0) - 0.01f, $"spring: a thrown pot stays inside its {rig.MaxAngle:0} degree swing (cos {least:0.00})");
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
            foreach (var f in r.GetProperty("frames").EnumerateArray())
            {
                var caps = f.GetProperty("caps").EnumerateArray().Select(c => new SCapsule { A = V(c, 0), B = V(c, 3), R = c[6].GetSingle() }).ToArray();
                s.Update(f.GetProperty("dt").GetSingle(), new[] { Q(f.GetProperty("ar")) }, new[] { V(f.GetProperty("ap")) }, caps, caps.Length, f.GetProperty("kin").GetBoolean());
                int i = 0;
                foreach (var q in f.GetProperty("out").EnumerateArray()) { worst = Math.Max(worst, QDist(s.Local[i++], Q(q))); }
                n++;
            }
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
        // 4b. Low quality chains hang (SpringRig.LowHang, L474): a chain stored straight out to the side ends where the moving solver brings it
        //     to rest, with no steps; without LowHang it keeps its stored shape
        {
            SpringSolver Side(float hang) => new SpringSolver(new[] { -1, 0, 1, 2 }, new[] { 0, -1, -1, -1 },
                new[] { new SVec(0, 0, 0), new SVec(0.2f, 0, 0), new SVec(0.2f, 0, 0), new SVec(0.2f, 0, 0) }, Enumerable.Repeat(SQuat.Identity, 4).ToArray(),
                Enumerable.Repeat(new SVec(0.2f, 0, 0), 4).ToArray(), new SpringRig { Stiffness = 0.5f, Drag = 0.5f, Gravity = 0.6f, JointRadius = 0.02f, MaxAngle = 75f, LowHang = hang });
            var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 3f, 0) }; var none = new SCapsule[0];
            var stiff = Side(0f); var hung = Side(1f); var moving = Side(1f);
            stiff.Update(1 / 60f, ar, ap, none, 0, true); hung.Update(1 / 60f, ar, ap, none, 0, true);
            for (int f = 0; f < 900; f++) moving.Update(1 / 60f, ar, ap, none, 0, false);
            float gap = Enumerable.Range(0, 4).Max(i => (hung.Tail(i) - moving.Tail(i)).Length);
            check(Math.Abs(stiff.Tail(3).Y - 3f) < 1e-4f && gap < 0.03f && hung.StepsTaken == 0,
                  $"spring: on Low a LowHang chain hangs where the moving one comes to rest (worst gap {gap * 100:0.0} cm), others keep their stored shape");
            check(new[] { "ysolde", "bastian", "ansel", "dorian" }.All(id => SpringRigs.Of(id, ChainKind.Chain).LowHang > 0f), "spring: the hanging chains of Ysolde, Bastian, Ansel and Dorian hang on Low too");
            check(SpringRigs.Of("vorgrim", ChainKind.Cape).LowHang > 0f, "spring: Vorgrim's cape hangs on Low too (he leans forward: without it the cape stood straight out behind him, build 51198775687)");
            check(SpringRigs.Of("augustin", ChainKind.Cape).LowHang > 0f, "spring: Augustin's cape hangs on Low too (it stood out behind him in his battle idle, real build 51337300844)");
            check(new[] { "ulfgar", "leofric", "pyrrhus", "stormbearer" }.All(id => SpringRigs.Of(id, ChainKind.Cape).LowHang >= 0.8f), "spring: the sheet capes of Ulfgar, Leofric, Pyrrhus and Stormbearer hang on Low too, instead of standing out behind them (L474)");
        }

        // 4b. Low quality chains hang (SpringRig.LowHang, L474): a chain stored straight out to the side ends where the moving solver brings it
        //     to rest, with no steps; without LowHang it keeps its stored shape
        {
            SpringSolver Side(float hang) => new SpringSolver(new[] { -1, 0, 1, 2 }, new[] { 0, -1, -1, -1 },
                new[] { new SVec(0, 0, 0), new SVec(0.2f, 0, 0), new SVec(0.2f, 0, 0), new SVec(0.2f, 0, 0) }, Enumerable.Repeat(SQuat.Identity, 4).ToArray(),
                Enumerable.Repeat(new SVec(0.2f, 0, 0), 4).ToArray(), new SpringRig { Stiffness = 0.5f, Drag = 0.5f, Gravity = 0.6f, JointRadius = 0.02f, MaxAngle = 75f, LowHang = hang });
            var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 3f, 0) }; var none = new SCapsule[0];
            var stiff = Side(0f); var hung = Side(1f); var moving = Side(1f);
            stiff.Update(1 / 60f, ar, ap, none, 0, true); hung.Update(1 / 60f, ar, ap, none, 0, true);
            for (int f = 0; f < 900; f++) moving.Update(1 / 60f, ar, ap, none, 0, false);
            float gap = Enumerable.Range(0, 4).Max(i => (hung.Tail(i) - moving.Tail(i)).Length);
            check(Math.Abs(stiff.Tail(3).Y - 3f) < 1e-4f && gap < 0.03f && hung.StepsTaken == 0,
                  $"spring: on Low a LowHang chain hangs where the moving one comes to rest (worst gap {gap * 100:0.0} cm), others keep their stored shape");
            check(SpringRigs.Of("dorian", ChainKind.Chain).LowHang > 0f, "spring: Dorian's anchor chain hangs on Low too");
            check(SpringRigs.Of("ansel", ChainKind.Skirt).LowHang > 0f, "spring: Ansel's floor-length robe hangs on Low too, so the kneel doesn't stand it out level over his shins (L527)");
        }
        // 4c. ...and a floor chain (FloorGrip, no FloorBand) whose hand lies on the floor lies along it on Low (L506): hung straight down, the
        //     floor pushed every link back up and Bastian's chain stood in a column under the ball (build 51145124346 Low hang shots)
        {
            SpringSolver Flat(SpringRig rig) => new SpringSolver(new[] { -1, 0, 1, 2, 3 }, new[] { 0, -1, -1, -1, -1 },
                new[] { new SVec(0, 0, 0), new SVec(0.1f, 0, 0), new SVec(0.1f, 0, 0), new SVec(0.1f, 0, 0), new SVec(0.1f, 0, 0) }, Enumerable.Repeat(SQuat.Identity, 5).ToArray(),
                Enumerable.Repeat(new SVec(0.1f, 0, 0), 5).ToArray(), rig);
            var bas = SpringRigs.Of("bastian", ChainKind.Chain);
            var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 0.1f, 0) }; var caps = new[] { ChainKinds.Ground() };
            var lies = Flat(bas); lies.Update(1 / 60f, ar, ap, caps, 1, true);
            float reach = new SVec(lies.Tail(4).X, 0, lies.Tail(4).Z).Length, high = Enumerable.Range(0, 5).Max(i => lies.Tail(i).Y);
            var noGrip = Flat(new SpringRig { Stiffness = bas.Stiffness, Gravity = bas.Gravity, JointRadius = bas.JointRadius, LowHang = 1f });
            noGrip.Update(1 / 60f, ar, ap, caps, 1, true);
            float reach0 = new SVec(noGrip.Tail(4).X, 0, noGrip.Tail(4).Z).Length;
            check(bas.FloorGrip > 0f && reach > 0.4f && high < bas.JointRadius + 0.03f && reach0 < 0.2f,
                  $"spring: on Low a floor chain lies along the floor from a hand on it (reach {reach * 100:0} cm, highest joint {high * 100:0} cm), a chain without FloorGrip is unchanged ({reach0 * 100:0} cm)");
        }

        // 4d. FloorRoll (L528): a chain bone low over the floor turns about its own length so its ring tangent (the way to the next chain)
        //     lies level. A body on its side rolled the ring's tangents upright and the cloth between two chains went under the ground
        //     while the bones sat on it (Ansel's kneel and death, build 51215106474); bones up off the floor keep their turn
        {
            var ar = new[] { new SQuat(0, 0, (float)Math.Sin(Math.PI / 4), (float)Math.Cos(Math.PI / 4)) }; var ap = new[] { new SVec(0, 0.115f, 0) };
            var caps = new[] { ChainKinds.Ground() };
            SpringSolver Lie(float roll) { var s = Rig(8, new SpringRig { JointRadius = 0.03f, FloorRoll = roll }); s.Update(1 / 60f, ar, ap, caps, 1, true); return s; }
            // per joint: how far its ring tangent tips out of level (0 level .. 1 upright), across its bone
            float[] Tilt(SpringSolver s)
            {
                var w = new SQuat[s.Joints]; var t = new float[s.Joints];
                for (int i = 0; i < s.Joints; i++)
                {
                    int c = i / 3; double a = c * 2 * Math.PI / 8; var o = new SVec((float)Math.Sin(a), 0, (float)Math.Cos(a)); var ax = new SVec(0.03f * o.X, -0.2f, 0.03f * o.Z);
                    w[i] = (i % 3 == 0 ? ar[0] : w[i - 1]) * s.Local[i];
                    var b = w[i].Rotate(ax).Normalized; var tg = w[i].Rotate(SVec.Cross(ax.Normalized, o).Normalized); tg = (tg - b * SVec.Dot(tg, b)).Normalized;
                    t[i] = Math.Abs(tg.Y);
                }
                return t;
            }
            var on = Lie(1f); var off = Lie(0f); float[] tOn = Tilt(on), tOff = Tilt(off);
            var low = Enumerable.Range(0, on.Joints).Where(i => off.Tail(i).Y < 0.03f + 0.01f).ToArray();
            var high = Enumerable.Range(0, on.Joints).Where(i => off.Tail(i).Y > 0.03f + SpringSolver.FloorRollBand + 0.02f && on.Tail(i).Y > 0.03f + SpringSolver.FloorRollBand + 0.02f && (i % 3 == 0 || off.Tail(i - 1).Y > 0.2f)).ToArray();
            float worstOff = low.Length > 0 ? low.Max(i => tOff[i]) : 0f, worstOn = low.Length > 0 ? low.Max(i => tOn[i]) : 1f;
            float moved = high.Length > 0 ? high.Max(i => QDist(on.Local[i], off.Local[i])) : 1f;
            check(low.Length >= 4 && worstOff > 0.4f && worstOn < 0.15f && high.Length > 0 && moved < 1e-4f,
                  $"spring: FloorRoll lays the ring tangent of a bone on the floor level ({low.Length} bones: tipped {worstOff:0.00} without, {worstOn:0.00} with) and leaves the {high.Length} bones up off the floor alone (L528)");
            check(SpringRigs.Of("ansel", ChainKind.Skirt).FloorRoll > 0f && SpringRigs.Of("ansel", ChainKind.Skirt).JointRadius >= 0.03f,
                  "spring: Ansel's floor-length robe rolls level on the floor and keeps its joints 3 cm up, so no hem goes under the ground (hem_floor.mjs, L528)");
        }
        // 4e. On Low a FloorRoll gown bone that would go into the floor lies out along its own chain's direction (L528): laid along its pose,
        //     a side hem bone of a body leaning over pointed back in under the robe and folded its gold hem under itself (Ansel Low, Defeat);
        //     a bone still high (standing, the hem just reaching the floor) is left to its pose, or the hem would flare out like a bell
        {
            var caps = new[] { ChainKinds.Ground() }; float s20 = (float)Math.Sin(Math.PI / 18), c20 = (float)Math.Cos(Math.PI / 18);   // leaning 20 deg toward +x
            SpringSolver Low(float roll, float y, float below = 0f) { var s = Rig(8, new SpringRig { JointRadius = 0.03f, LowHang = 1f, FloorRoll = roll, LayBelow = below }); s.Update(1 / 60f, new[] { new SQuat(0, 0, s20, c20) }, new[] { new SVec(0, y, 0) }, caps, 1, true); return s; }
            int side = 6 * 3;   // chain 6 of 8 sits at -x: the lean points its bones toward +x, in under the body
            var on = Low(1f, 0.25f); var off = Low(0f, 0.25f);
            float outOn = on.Tail(side + 2).X - on.Tail(side + 1).X, outOff = off.Tail(side + 2).X - off.Tail(side + 1).X;
            var stOn = Low(1f, 0.62f); var stOff = Low(0f, 0.62f); float stand = Enumerable.Range(0, stOn.Joints).Max(i => (stOn.Tail(i) - stOff.Tail(i)).Length);   // where each bone ends (FloorRoll still turns a low bone about its own length)
            check(outOff > 0.02f && outOn < -0.1f && on.Tail(side + 2).Y > 0.02f && stand < 1e-4f,
                  $"spring: on Low a gown bone on the floor lies out from the body ({outOn:0.00} m along -x, {outOff:0.00} without FloorRoll: in under the robe), and a standing hem ends where it did ({stand:0.00000} m) (L528)");
            // ...and with LayBelow (L529) it lies only once the body is down, eased in: judged by bone height, a standing hem whose tips touched the
            // floor lay and stood up again from frame to frame (Ansel Low, Idle, 24 cm flicks, build 51234891080)
            var stB = Low(1f, 0.62f, 0.45f); float standB = Enumerable.Range(0, stB.Joints).Max(i => (stB.Tail(i) - stOff.Tail(i)).Length);
            float Steps(float below) { float j = 0f; SpringSolver was = null; for (float y = 0.62f; y >= 0.15f; y -= 0.005f) { var s = Low(1f, y, below); if (was != null) for (int i = 0; i < s.Joints; i++) j = Math.Max(j, (s.Tail(i) - was.Tail(i)).Length); was = s; } return j; }
            float eased = Steps(0.45f), byHeight = Steps(0f); var downB = Low(1f, 0.25f, 0.45f);
            check(standB < 1e-4f && eased < 0.35f * byHeight && byHeight > 0.2f && downB.Tail(side + 2).X - downB.Tail(side + 1).X < -0.1f,
                  $"spring: on Low LayBelow keeps a standing gown to its pose ({standB:0.00000} m) and eases the lay in as the body goes down: lowered 5 mm a step, no bone end moves more than {eased * 100:0.0} cm ({byHeight * 100:0.0} cm by bone height), and down it lies out (L529)");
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

        // 6d0. LayFlat (Ysabeau's fan, L363): two half-fan chains on one anchor span an upright plane; once the hero has been low
        //     LayDelay seconds the whole fan turns as one piece so that plane lies level (the floor rule folded it edge-on)
        {
            SpringSolver Fan(float layFlat)
            {
                var par = new int[6]; var anc = new int[6]; var lp = new SVec[6]; var lr = new SQuat[6]; var ax = new SVec[6];
                for (int c = 0; c < 2; c++)
                    for (int k = 0; k < 3; k++)
                    {
                        int i = c * 3 + k; par[i] = k == 0 ? -1 : i - 1; anc[i] = k == 0 ? 0 : -1; lr[i] = SQuat.Identity;
                        ax[i] = new SVec(c == 0 ? -0.12f : 0.12f, 0.16f, 0f); lp[i] = k == 0 ? new SVec(0, 0, 0) : ax[i - 1];
                    }
                return new SpringSolver(par, anc, lp, lr, ax, new SpringRig { Stiffness = 3f, Drag = 0.5f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.25f, LieHeight = 0.35f, LayFlat = layFlat });
            }
            var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 0.15f, 0) }; var caps = new[] { ChainKinds.Ground() };
            var on = Fan(1f); var off = Fan(0f);
            float early = 0;
            for (int f2 = 0; f2 < 60; f2++)
            {
                on.Update(1 / 60f, ar, ap, caps, 1, false); off.Update(1 / 60f, ar, ap, caps, 1, false);
                if (f2 < 12) for (int i = 0; i < 6; i++) early = Math.Max(early, QDist(on.Local[i], off.Local[i]));
            }
            float Level(SpringSolver f) { var n = SVec.Cross(f.Tail(2) - f.Head(0), f.Tail(5) - f.Head(3)); return Math.Abs(n.Y) / Math.Max(1e-6f, n.Length); }
            check(early == 0f, "spring: LayFlat waits LayDelay before laying a fan (a roll passes the floor band without it)");
            check(Level(on) > 0.95f, $"spring: LayFlat lays a lying hero's wing fan level, whole (plane normal {Level(on):0.00} of vertical)");
        }

        // 6d1. StrikeFold (Ysabeau's fan, L367): while a strike or ult plays (Striking) a standing hero's fan closes down her back in
        //     StrikeFold seconds, out of the sword arm's way, and opens again after; without Striking it is untouched
        {
            SpringSolver Fan2(float strikeFold)
            {
                var par = new int[6]; var anc = new int[6]; var lp = new SVec[6]; var lr = new SQuat[6]; var ax = new SVec[6];
                for (int c = 0; c < 2; c++)
                    for (int k = 0; k < 3; k++)
                    {
                        int i = c * 3 + k; par[i] = k == 0 ? -1 : i - 1; anc[i] = k == 0 ? 0 : -1; lr[i] = SQuat.Identity;
                        ax[i] = new SVec(c == 0 ? -0.12f : 0.12f, 0.16f, 0f); lp[i] = k == 0 ? new SVec(0, 0, 0) : ax[i - 1];
                    }
                return new SpringSolver(par, anc, lp, lr, ax, new SpringRig { Stiffness = 9f, Drag = 0.5f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.25f, LayFlat = 1f, Under = 1f, Segments = 1f, StrikeFold = strikeFold });
            }
            var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 1.3f, 0) }; var caps = new[] { ChainKinds.Ground() };
            var on = Fan2(0.1f); var off = Fan2(0f); var plain = Fan2(0.1f);
            void Step(int n) { for (int f5 = 0; f5 < n; f5++) { on.Update(1 / 60f, ar, ap, caps, 1, false); off.Update(1 / 60f, ar, ap, caps, 1, false); plain.Update(1 / 60f, ar, ap, caps, 1, false); } }
            float Tip(SpringSolver x) => Math.Max(x.Tail(2).Y, x.Tail(5).Y);
            Step(30); float open = Tip(on);
            on.Striking = true; off.Striking = true; Step(9);
            float closed = Tip(on), offTip = Tip(off);
            float zig = Math.Max(QDist(on.Local[1], SQuat.Identity), QDist(on.Local[4], SQuat.Identity));   // a strike fold keeps each spar straight (StrikeFoldDeg; the zig-zag is for lying)
            on.Striking = false; off.Striking = false; Step(30);
            check(closed < open - 0.2f && Math.Abs(offTip - open) < 1e-3f, $"spring: StrikeFold closes a standing fan down her back while she strikes (tip {open:0.00} -> {closed:0.00} m; StrikeFold 0 stays {offTip:0.00})");
            check(zig < 0.05f, $"spring: a strike fold keeps each folded spar straight, one flat panel (later joints off their rest by {zig:0.000})");
            check(Math.Abs(Tip(on) - Tip(plain)) < 1e-3f, $"spring: StrikeFold opens the fan again after the strike (tip {Tip(on):0.00} vs never struck {Tip(plain):0.00})");
        }

        // 6d2. rib fan (Ysabeau's wings re-rigged, 4 rib chains a wing on one anchor, L367): a strike closes all 4 ribs of a wing onto
        //     one line like a hand fan and they open again after; lying, every rib of a wing Z-folds to the same side (ribs that
        //     picked opposite sides splayed the folded fan into a V and a crumpled star)
        {
            float[] angs = { 15f, 51f, 86f, 112f };
            SpringSolver Ribs(bool level = false, float sweep = 0f, float lift = 0f, float zig = 0f)
            {
                int n = 2 * angs.Length * 3; var par = new int[n]; var anc = new int[n]; var lp = new SVec[n]; var lr = new SQuat[n]; var ax = new SVec[n];
                for (int c = 0; c < 2 * angs.Length; c++)
                {
                    float sd = c < angs.Length ? 1f : -1f, a = angs[c % angs.Length] * (float)Math.PI / 180f;
                    var d = (level ? new SVec(sd * (float)Math.Sin(a), -0.15f, -(float)Math.Cos(a)) : new SVec(sd * (float)Math.Sin(a), -(float)Math.Cos(a), -0.02f)).Normalized * 0.16f;
                    for (int k = 0; k < 3; k++)
                    {
                        int i = c * 3 + k; par[i] = k == 0 ? -1 : i - 1; anc[i] = k == 0 ? 0 : -1; lr[i] = SQuat.Identity;
                        ax[i] = d; lp[i] = k == 0 ? new SVec(0, 0, -0.1f) : d;
                    }
                }
                return new SpringSolver(par, anc, lp, lr, ax, new SpringRig { Stiffness = 9f, Drag = 0.5f, JointRadius = 0.03f, MaxAngle = 20f, FloorBand = 0.25f, LieHeight = 0.35f, LayFlat = 1f, Under = 1f, Segments = 1f, StrikeFold = 0.1f, StrikeFoldDeg = 15f, Sweep = sweep, Lift = lift, StrikeZig = zig });
            }
            var ar = new[] { SQuat.Identity }; var ap = new[] { new SVec(0, 1.3f, 0) }; var caps = new[] { ChainKinds.Ground() };
            var on = Ribs(); var plain = Ribs();
            void Step(int n) { for (int f5 = 0; f5 < n; f5++) { on.Update(1 / 60f, ar, ap, caps, 1, false); plain.Update(1 / 60f, ar, ap, caps, 1, false); } }
            SVec Dir(SpringSolver x, int rib, int bone) { int i = rib * 3 + bone; return (x.Tail(i) - x.Head(i)).Normalized; }
            float Spread(SpringSolver x, int bone)
            {
                float worst = 1f;
                for (int sd = 0; sd < 2; sd++) for (int p = 0; p < angs.Length; p++) for (int q = p + 1; q < angs.Length; q++)
                    worst = Math.Min(worst, SVec.Dot(Dir(x, sd * angs.Length + p, bone), Dir(x, sd * angs.Length + q, bone)));
                return (float)(Math.Acos(Math.Min(1f, worst)) * 180 / Math.PI);
            }
            Step(30); float open = Spread(on, 0);
            on.Striking = true; Step(12); float closed = Spread(on, 0);
            on.Striking = false; Step(40);
            float back = 0; for (int i = 0; i < 2 * angs.Length * 3; i++) back = Math.Max(back, (on.Tail(i) - plain.Tail(i)).Length);
            check(open > 60f && closed < 2f, $"spring: a strike closes every rib of a wing onto one line, like a hand fan (spread {open:0} -> {closed:0.0} deg)");
            check(back < 1e-3f, $"spring: the rib fan opens again after the strike ({back * 100:0.00} cm from never struck)");
            // a fan spread nearly LEVEL behind her (Ysabeau's own rest): the strike fold aims each closed wing down her back,
            // 15 degrees to its side; folded in the fan's own plane the two wings stood out as an X of rods, one past her head
            // (fresh review of real build 50348861955, L367 pass 9)
            {
                var lv = Ribs(true); var ar2 = new[] { SQuat.Identity }; var ap2 = new[] { new SVec(0, 1.3f, 0) };
                for (int f6 = 0; f6 < 30; f6++) lv.Update(1 / 60f, ar2, ap2, caps, 1, false);
                lv.Striking = true; for (int f6 = 0; f6 < 12; f6++) lv.Update(1 / 60f, ar2, ap2, caps, 1, false);
                var wr = Dir(lv, 1, 0); var wl = Dir(lv, angs.Length + 1, 0);
                float vee = (float)(Math.Acos(Math.Min(1f, SVec.Dot(wr, wl))) * 180 / Math.PI);
                check(wr.Y < -0.8f && wl.Y < -0.8f && vee < 45f && wr.X * wl.X < 0f, $"spring: a level rib fan folds down her back in a strike (wing dirs y {wr.Y:0.00} / {wl.Y:0.00}, {vee:0} deg apart)");
            }
            // swept (SpringRig.Sweep 30): standing, each wing's tips sit further back (-z) than unswept, the same on both sides; a
            // strike fold eases the sweep out, so the closed wings land where the unswept ones do (L367 pass 9)
            {
                var sw = Ribs(false, 30f); var un = Ribs(); var ar3 = new[] { SQuat.Identity }; var ap3 = new[] { new SVec(0, 1.3f, 0) };
                void Both(int n3) { for (int f7 = 0; f7 < n3; f7++) { sw.Update(1 / 60f, ar3, ap3, caps, 1, false); un.Update(1 / 60f, ar3, ap3, caps, 1, false); } }
                Both(60); int tR = 3 * 3 - 1, tL = (angs.Length + 3) * 3 - 1;
                float backR = un.Tail(tR).Z - sw.Tail(tR).Z, backL = un.Tail(tL).Z - sw.Tail(tL).Z;
                sw.Striking = true; un.Striking = true; Both(30);
                float gap = 0; for (int i = 0; i < 2 * angs.Length * 3; i++) gap = Math.Max(gap, (sw.Tail(i) - un.Tail(i)).Length);
                check(backR > 0.03f && backL > 0.03f && Math.Abs(backR - backL) < 0.01f && gap < 0.01f, $"spring: a swept fan stands back on both sides and folds where the unswept one does (tips back {backR * 100:0.0} / {backL * 100:0.0} cm, folded gap {gap * 100:0.00} cm)");
            }
            // squared and plumb (SpringRig.Square 0.7, Plumb 1): her chest turned 40 degrees and leant 25, the open fan's face keeps
            // 0.3 of the turn and none of the lean; a strike fold lands where the plain fan's does, and lying it changes nothing
            // (Ysabeau's fans showed 0.3 of their face on the hero screen, L367 pass 16)
            {
                var sq = Ribs(false, 0f, 10f); sq.Rig.Square = 0.7f; sq.Rig.Plumb = 1f; var un = Ribs(false, 0f, 10f); var id = Ribs(false, 0f, 10f);
                float yw = 40f * (float)Math.PI / 360f, pt = 25f * (float)Math.PI / 360f;
                var tw = new[] { (new SQuat(0, (float)Math.Sin(yw), 0, (float)Math.Cos(yw)) * new SQuat((float)Math.Sin(pt), 0, 0, (float)Math.Cos(pt))).Normalized };
                var a0 = new[] { SQuat.Identity }; var ap5 = new[] { new SVec(0, 1.3f, 0) };
                // the first update is on the bind pose, as the game's (the fan's back is read from it)
                sq.Update(1 / 60f, a0, ap5, caps, 1, false); un.Update(1 / 60f, a0, ap5, caps, 1, false);
                void Run5(SQuat[] r, int n5) { for (int f9 = 0; f9 < n5; f9++) { sq.Update(1 / 60f, r, ap5, caps, 1, false); un.Update(1 / 60f, r, ap5, caps, 1, false); } }
                for (int f9 = 0; f9 < 90; f9++) id.Update(1 / 60f, a0, ap5, caps, 1, false);
                Run5(tw, 90);
                (float az, float el) Face(SpringSolver x)
                {
                    var n5 = SVec.Cross((x.Tail(2) - x.Head(0)).Normalized, (x.Tail(3 * 3 + 2) - x.Head(3 * 3)).Normalized).Normalized; if (n5.Z < 0) n5 = n5 * -1f;
                    return ((float)(Math.Atan2(n5.X, n5.Z) * 180 / Math.PI), (float)(Math.Asin(n5.Y) * 180 / Math.PI));
                }
                var fs = Face(sq); var fu = Face(un); var fi = Face(id);
                check(Math.Abs(fu.az - fi.az) > 35f && Math.Abs(fs.az - fi.az) > 8f && Math.Abs(fs.az - fi.az) < 16f && Math.Abs(fu.el - fi.el) > 20f && Math.Abs(fs.el - fi.el) < 3f,
                    $"spring: Square and Plumb keep an open fan square behind her and upright (face turned {Math.Abs(fu.az - fi.az):0} -> {Math.Abs(fs.az - fi.az):0} deg, tipped {Math.Abs(fu.el - fi.el):0} -> {Math.Abs(fs.el - fi.el):0} deg)");
                sq.Striking = true; un.Striking = true; Run5(tw, 30);
                float gap5 = 0; for (int i = 0; i < 2 * angs.Length * 3; i++) gap5 = Math.Max(gap5, (sq.Tail(i) - un.Tail(i)).Length);
                sq.Striking = false; un.Striking = false;
                float lie = 90f * (float)Math.PI / 360f; var dn = new[] { (new SQuat(0, (float)Math.Sin(yw), 0, (float)Math.Cos(yw)) * new SQuat(-(float)Math.Sin(lie), 0, 0, (float)Math.Cos(lie))).Normalized };
                var ap6 = new[] { new SVec(0, 0.6f, 0) }; float gap6 = 0;
                for (int f9 = 0; f9 < 90; f9++) { sq.Update(1 / 60f, dn, ap6, caps, 1, false); un.Update(1 / 60f, dn, ap6, caps, 1, false); }
                for (int i = 0; i < 2 * angs.Length * 3; i++) gap6 = Math.Max(gap6, (sq.Tail(i) - un.Tail(i)).Length);
                check(gap5 < 0.01f && gap6 < 0.01f, $"spring: a squared fan folds in a strike and lies where the plain one does (gap {gap5 * 100:0.00} / {gap6 * 100:0.00} cm)");
            }
            // gathered (SpringRig.StrikeGather 0.5): the first half of a strike fold closes the fan on its top rib, every rib still at
            // full length; the second half stows it where the plain fold does. Folding every rib straight down took Ysabeau's low
            // ribs through her sword forearm, and a 0.1 s fold read as the wings vanishing (real build 50573054358, L367 pass 17)
            {
                var ga = Ribs(false, 0f, 0f, 1f); ga.Rig.StrikeGather = 0.5f; ga.Rig.StrikeFold = 0.2f; var pl = Ribs(false, 0f, 0f, 1f); pl.Rig.StrikeFold = 0.2f;
                var ar7 = new[] { SQuat.Identity }; var ap7 = new[] { new SVec(0, 1.3f, 0) };
                void Two(int n7) { for (int f7 = 0; f7 < n7; f7++) { ga.Update(1 / 60f, ar7, ap7, caps, 1, false); pl.Update(1 / 60f, ar7, ap7, caps, 1, false); } }
                Two(30); var topR = Dir(ga, angs.Length - 1, 0); var topL = Dir(ga, 2 * angs.Length - 1, 0);
                ga.Striking = true; pl.Striking = true; Two(6);
                float off = 0f, reach = 1f;
                for (int c7 = 0; c7 < 2 * angs.Length; c7++)
                {
                    off = Math.Max(off, (float)(Math.Acos(Math.Min(1f, SVec.Dot(Dir(ga, c7, 0), c7 < angs.Length ? topR : topL))) * 180 / Math.PI));
                    reach = Math.Min(reach, (ga.Tail(c7 * 3 + 2) - ga.Head(c7 * 3)).Length);
                }
                Two(30); float gap7 = 0; for (int i = 0; i < 2 * angs.Length * 3; i++) gap7 = Math.Max(gap7, (ga.Tail(i) - pl.Tail(i)).Length);
                check(off < 8f && reach > 0.44f && gap7 < 0.01f, $"spring: a gathered strike fold closes the fan on its top rib, then stows it where the plain fold does (ribs {off:0} deg off the top rib at full length {reach * 100:0} cm, stowed gap {gap7 * 100:0.00} cm)");
            }
            // arm yield (SpringRig.ArmYield 60): in a strike an open fan swings back, as one piece, behind an arm put through its sail,
            // and opens again when the arm leaves; the other wing stays; it only acts in a strike clip; off (0) the sweepers are not
            // read at all; Low quality (kinematic) yields too. Ysabeau's strike fold was ragged sticks for 1.8 s (L367 pass 18)
            {
                SpringSolver Y(float deg) { var x = Ribs(); x.Rig.StrikeFold = 0f; x.Rig.ArmYield = deg; x.Rig.YieldMargin = 0.03f; return x; }
                var arY = new[] { SQuat.Identity }; var apY = new[] { new SVec(0, 1.3f, 0) };
                // a forearm through the +x fan from the front, level with its root, 25 cm out
                var arm = new[] { new SCapsule { A = new SVec(0.25f, 1.3f, 0.10f), B = new SVec(0.25f, 1.3f, -0.25f), R = 0.045f } };
                var yl = Y(60f); var twin = Y(60f); var never = Y(60f); var off = Y(0f); var bare = Y(0f); var idle = Y(60f);
                var all = new[] { yl, twin, never, off, bare, idle };
                void RunY(int nY) { for (int f8 = 0; f8 < nY; f8++) foreach (var x in all) x.Update(1 / 60f, arY, apY, caps, 1, false); }
                RunY(30);
                yl.SetSweepers(arm, 1); twin.SetSweepers(arm, 1); off.SetSweepers(arm, 1); idle.SetSweepers(arm, 1);
                yl.Striking = twin.Striking = never.Striking = off.Striking = bare.Striking = true;
                RunY(20);
                // the sail's sweep at the arm's height (rib 2 of the +x wing is the level one) against the arm's far end, seen from above about the root
                float Sweep(SpringSolver x, int rib) { var d = x.Tail(rib * 3 + 2) - x.Head(rib * 3); return (float)(Math.Atan2(-d.Z, Math.Abs(d.X)) * 180 / Math.PI); }
                float armAz = (float)(Math.Atan2(0.25f - 0.1f, 0.25f) * 180 / Math.PI), hi = Math.Max(yl.YieldDeg(0), yl.YieldDeg(1)), lo = Math.Min(yl.YieldDeg(0), yl.YieldDeg(1));
                float sailAz = Math.Min(Sweep(yl, 2), Sweep(yl, 3)), otherAz = Math.Max(Sweep(yl, angs.Length + 2), Sweep(yl, angs.Length + 3));
                float spanY = (float)(Math.Acos(SVec.Dot(Dir(yl, 0, 0), Dir(yl, angs.Length - 1, 0))) * 180 / Math.PI);
                check(hi > 25f && lo < 0.5f && sailAz > armAz && otherAz < 10f && spanY > 90f,
                    $"spring: ArmYield swings the open fan back behind an arm through its sail, the other wing stays, the fan stays open (yield {hi:0} / {lo:0.0} deg, sail {sailAz:0} deg vs arm {armAz:0} deg, other wing {otherAz:0} deg, fan still {spanY:0} deg wide)");
                bool same = true, untouched = true, idleStill = Math.Max(idle.YieldDeg(0), idle.YieldDeg(1)) == 0f;
                for (int i = 0; i < 2 * angs.Length * 3; i++)
                {
                    same &= yl.Local[i].X == twin.Local[i].X && yl.Local[i].Y == twin.Local[i].Y && yl.Local[i].Z == twin.Local[i].Z && yl.Local[i].W == twin.Local[i].W;
                    untouched &= off.Local[i].X == bare.Local[i].X && off.Local[i].Y == bare.Local[i].Y && off.Local[i].Z == bare.Local[i].Z && off.Local[i].W == bare.Local[i].W;
                }
                check(same && untouched && idleStill, $"spring: ArmYield is deterministic ({same}), off by default leaves a fan exactly as it was ({untouched}) and does nothing outside a strike clip ({idleStill})");
                yl.SetSweepers(arm, 0); twin.SetSweepers(arm, 0); RunY(120);
                float gapY = 0; for (int i = 0; i < 2 * angs.Length * 3; i++) gapY = Math.Max(gapY, (yl.Tail(i) - never.Tail(i)).Length);
                check(Math.Max(yl.YieldDeg(0), yl.YieldDeg(1)) < 0.5f && gapY < 0.01f, $"spring: ArmYield opens the fan again once the arm has left (yield {Math.Max(yl.YieldDeg(0), yl.YieldDeg(1)):0.00} deg, tips {gapY * 100:0.00} cm from a fan never pushed)");
                var low = Y(60f); low.Update(1 / 60f, arY, apY, caps, 1, true); low.SetSweepers(arm, 1); low.Striking = true; low.Update(1 / 60f, arY, apY, caps, 1, true);
                check(Math.Max(low.YieldDeg(0), low.YieldDeg(1)) > 25f && Math.Min(Sweep(low, 2), Sweep(low, 3)) > armAz, $"spring: ArmYield clears the arm on Low quality too (kinematic, yield {Math.Max(low.YieldDeg(0), low.YieldDeg(1)):0} deg)");
                var sw8 = System.Diagnostics.Stopwatch.StartNew(); yl.SetSweepers(arm, 1); for (int f8 = 0; f8 < 600; f8++) yl.Update(1 / 60f, arY, apY, caps, 1, false); sw8.Stop();
                check(sw8.Elapsed.TotalMilliseconds / 600 < 0.5, $"spring: an ArmYield fan of 24 joints steps in {sw8.Elapsed.TotalMilliseconds / 600 * 1000:0} microseconds (budget 500)");
            }
            // lie spread (SpringRig.LieSpread 0.02): dying on her back the fan stays open and comes to rest on the ground, every joint at
            // or just over the lying height, none under the floor, none standing up; without it the lying fold closes it under her (L367 pass 18)
            {
                SpringSolver Lie(float h) { var x = Ribs(); x.Rig.StrikeFold = 0f; x.Rig.LieHeight = 0f; x.Rig.Cupped = 1f; x.Rig.LieSpread = h; return x; }
                var sp = Lie(0.02f); var fo = Lie(0f); var up0 = new[] { SQuat.Identity }; var at0 = new[] { new SVec(0, 1.3f, 0) };
                for (int f8 = 0; f8 < 30; f8++) { sp.Update(1 / 60f, up0, at0, caps, 1, false); fo.Update(1 / 60f, up0, at0, caps, 1, false); }
                sp.Lying = true; fo.Lying = true; float minY = 9f, maxY = -9f;
                for (int f8 = 0; f8 <= 60; f8++)
                {   // she tips over backwards in half a second and lies for another half
                    float t8 = Math.Min(1f, f8 / 30f), an = -90f * t8 * (float)Math.PI / 360f;
                    var rr = new[] { new SQuat((float)Math.Sin(an), 0, 0, (float)Math.Cos(an)) }; var pp = new[] { new SVec(0, 1.3f - 1.2f * t8, 0) };
                    sp.Update(1 / 60f, rr, pp, caps, 1, false); fo.Update(1 / 60f, rr, pp, caps, 1, false);
                    for (int i = 0; i < 2 * angs.Length * 3; i++) minY = Math.Min(minY, sp.Tail(i).Y);
                }
                for (int i = 0; i < 2 * angs.Length * 3; i++) maxY = Math.Max(maxY, sp.Tail(i).Y);
                float Wide(SpringSolver x) => (float)(Math.Acos(Math.Max(-1f, Math.Min(1f, SVec.Dot(Dir(x, 0, 0), Dir(x, angs.Length - 1, 0))))) * 180 / Math.PI);
                float Out(SpringSolver x) { float o = 0; for (int c8 = 0; c8 < 2 * angs.Length; c8++) { var d = x.Tail(c8 * 3 + 2) - x.Head(c8 * 3); o = Math.Max(o, (float)Math.Sqrt(d.X * d.X + d.Z * d.Z)); } return o; }
                check(sp.SpreadAmount > 0.99f && minY > 0.02f - 2e-3f && maxY < 0.035f && Wide(sp) > 70f && Out(sp) > 0.4f && Out(fo) < Out(sp) - 0.1f,
                    $"spring: LieSpread lays the open fan on the ground beside her (joints {minY * 100:0.0}..{maxY * 100:0.0} cm up through the fall and after, fan {Wide(sp):0} deg wide, ribs reach {Out(sp) * 100:0} cm out; the lying fold {Out(fo) * 100:0} cm)");
            }
            // menu pose (SpringRig.MenuPose, SpringSolver.SetMenu): shown on a menu the fans take a pose of their own (Ysabeau's wings
            // rolled up and squared so both read as sails on the hero page, L367 pass 19). Off by default: the flag alone, or the
            // settings alone, change nothing. Set, the pose is there at once; a strike eases it out and the idle after eases it back.
            {
                SpringSolver M(float pose) { var x = Ribs(); x.Rig.StrikeFold = 0f; x.Rig.MenuPose = pose; x.Rig.MenuSquare = 1f; x.Rig.MenuSweep = -30f; x.Rig.MenuRoll = 45f; x.Rig.MenuLift = 15f; return x; }
                SpringSolver P0() { var x = Ribs(); x.Rig.StrikeFold = 0f; return x; }
                var arM = new[] { SQuat.Identity }; var apM = new[] { new SVec(0, 1.3f, 0) }; int nM = 2 * angs.Length * 3;
                bool Same(SpringSolver x, SpringSolver y) { for (int i = 0; i < nM; i++) { var d = x.Tail(i) - y.Tail(i); if (d.X != 0f || d.Y != 0f || d.Z != 0f) return false; } return true; }
                float TipY(SpringSolver x) { float y = 0; for (int c8 = 0; c8 < 2 * angs.Length; c8++) y += x.Tail(c8 * 3 + 2).Y; return y / (2 * angs.Length); }
                void Run(SpringSolver x, int frames, bool low = false) { for (int f8 = 0; f8 < frames; f8++) x.Update(1 / 60f, arM, apM, caps, 1, low); }
                var plain0 = P0(); var flagOnly = M(0f); flagOnly.SetMenu(true); var setOnly = M(1f); var on1 = M(1f); on1.SetMenu(true); var on2 = M(1f); on2.SetMenu(true);
                Run(plain0, 120); Run(flagOnly, 120); Run(setOnly, 120); Run(on1, 120); Run(on2, 120);
                check(Same(plain0, flagOnly) && Same(plain0, setOnly) && flagOnly.MenuAmount == 0f && setOnly.MenuAmount == 0f,
                    "spring: the menu flag without MenuPose, and MenuPose without the flag, leave a fan exactly as it was (bit for bit over 120 frames)");
                float mir = 0f; for (int c8 = 0; c8 < angs.Length; c8++) { var l8 = on1.Tail(c8 * 3 + 2); var r8 = on1.Tail((c8 + angs.Length) * 3 + 2); mir = Math.Max(mir, Math.Max(Math.Abs(l8.X + r8.X), Math.Max(Math.Abs(l8.Y - r8.Y), Math.Abs(l8.Z - r8.Z)))); }
                check(on1.MenuAmount == 1f && TipY(on1) > TipY(plain0) + 0.1f && mir < 2e-3f && Same(on1, on2),
                    $"spring: on a menu a MenuPose fan takes its pose at once, both wings alike (rib tips {(TipY(on1) - TipY(plain0)) * 100:0} cm higher than in battle, left and right within {mir * 1000:0.0} mm, two runs identical)");
                // a strike (a tap on the hero page) eases the pose out to the battle one with no jump, and the idle after eases it back
                float before = TipY(on1), step = 0f, last = before; on1.Striking = true; float mid = -1f;
                for (int f8 = 0; f8 < 60; f8++) { Run(on1, 1); float y = TipY(on1); step = Math.Max(step, Math.Abs(y - last)); last = y; if (f8 == 3) mid = on1.MenuAmount; }
                float struck = TipY(on1); bool out0 = on1.MenuAmount == 0f; on1.Striking = false;
                for (int f8 = 0; f8 < 90; f8++) { Run(on1, 1); float y = TipY(on1); step = Math.Max(step, Math.Abs(y - last)); last = y; }
                check(out0 && mid > 0f && mid < 1f && Math.Abs(struck - TipY(plain0)) < 0.01f && on1.MenuAmount == 1f && Math.Abs(TipY(on1) - before) < 0.01f && step < 0.08f && step < (before - struck) * 0.4f,
                    $"spring: a strike eases the menu pose out to the battle pose and the idle after eases it back (part way after 4 frames {mid:0.00}, tips within {Math.Abs(struck - TipY(plain0)) * 1000:0} mm of battle, back within {Math.Abs(TipY(on1) - before) * 1000:0} mm, largest step {step * 1000:0} mm a frame of a {(before - struck) * 1000:0} mm move)");
                // Low quality (kinematic): the pose is still taken, with no simulation
                var low1 = M(1f); low1.SetMenu(true); Run(low1, 2, true); var low0 = P0(); Run(low0, 2, true);
                check(low1.MenuAmount == 1f && TipY(low1) > TipY(low0) + 0.1f, $"spring: on Low quality the menu pose is still taken (rib tips {(TipY(low1) - TipY(low0)) * 100:0} cm higher)");
                // MenuLowRib: the lowest rib of each wing turns up more, both by the same; every other rib stays where it was
                {
                    var lo = M(1f); lo.Rig.MenuLowRib = 20f; lo.SetMenu(true); var no = M(1f); no.SetMenu(true); Run(lo, 120); Run(no, 120); var moved = new List<int>(); float rise = 9f;
                    for (int c8 = 0; c8 < 2 * angs.Length; c8++) { var d8 = lo.Tail(c8 * 3 + 2) - no.Tail(c8 * 3 + 2); if (d8.Length > 1e-3f) { moved.Add(c8); rise = Math.Min(rise, d8.Y); } }
                    float even = Math.Abs(lo.Tail(2).Y - lo.Tail(angs.Length * 3 + 2).Y);
                    check(moved.SequenceEqual(new[] { 0, angs.Length }) && rise > 0.03f && even < 2e-3f, $"spring: MenuLowRib lifts the lowest rib of each wing and no other (ribs {string.Join(",", moved)}, tips at least {rise * 100:0} cm higher, left and right within {even * 1000:0.0} mm)");
                }
                // The game mirrors x when it loads a model (glTFast) and the offline sim does not, so a rule that names a side by the sign
                // of x picks the other wing there: Ysabeau's lift went to her free wing and her sword-side sail sometimes hung (L507).
                // A mirrored hero must give the mirrored answer: her own menu settings, one wing cut differently, a turned chest, an arm.
                {
                    SVec Mv(SVec v) => new SVec(-v.X, v.Y, v.Z); SQuat Mq(SQuat q) => new SQuat(q.X, -q.Y, -q.Z, q.W);
                    SpringSolver One(bool mir8)
                    {
                        int n = 2 * angs.Length * 3; var par = new int[n]; var anc = new int[n]; var lp = new SVec[n]; var lr = new SQuat[n]; var ax = new SVec[n];
                        for (int i = 0; i < n; i++)
                        {
                            int c8 = i / 3, k = i % 3; float sd = c8 < angs.Length ? 1f : -1f, a = (angs[c8 % angs.Length] + (sd > 0 ? 6f : 0f)) * (float)Math.PI / 180f;
                            var d = new SVec(sd * (float)Math.Sin(a), -(float)Math.Cos(a), -0.3f).Normalized * 0.2f; var p = k == 0 ? new SVec(sd * 0.05f, 0f, -0.1f) : d;
                            par[i] = k == 0 ? -1 : i - 1; anc[i] = k == 0 ? 0 : -1; lr[i] = SQuat.Identity; ax[i] = mir8 ? Mv(d) : d; lp[i] = mir8 ? Mv(p) : p;
                        }
                        var rg = SpringRigs.Of("ysabeau", ChainKind.SoftWings); var x8 = new SpringSolver(par, anc, lp, lr, ax, rg); x8.SetMenu(true); return x8;
                    }
                    var a8 = One(false); var b8 = One(true); float hy = 30f * (float)Math.PI / 360f, gap8 = 0f; var turn = new SQuat(0, (float)Math.Sin(hy), 0, (float)Math.Cos(hy)); var at8 = new SVec(0, 1.3f, 0);
                    var arm = new SCapsule { A = new SVec(-0.06f, 1.24f, -0.2f), B = new SVec(-0.12f, 1.1f, -0.35f), R = 0.036f }; var armM = new SCapsule { A = Mv(arm.A), B = Mv(arm.B), R = arm.R };
                    for (int f8 = 0; f8 < 180; f8++)
                    {
                        var q8 = f8 == 0 ? SQuat.Identity : turn;
                        a8.Update(1 / 60f, new[] { q8 }, new[] { at8 }, new[] { arm }, 1, false); b8.Update(1 / 60f, new[] { Mq(q8) }, new[] { Mv(at8) }, new[] { armM }, 1, false);
                        for (int i = 0; i < 2 * angs.Length * 3; i++) gap8 = Math.Max(gap8, (Mv(a8.Tail(i)) - b8.Tail(i)).Length);
                    }
                    check(gap8 < 1e-3f, $"spring: Ysabeau's menu wings come out mirrored when the model is mirrored, as the game loads it (largest difference {gap8 * 1000:0.00} mm)");
                }
                var sw9 = System.Diagnostics.Stopwatch.StartNew(); Run(on2, 600); sw9.Stop();
                check(sw9.Elapsed.TotalMilliseconds / 600 < 0.5, $"spring: a menu-pose fan of 24 joints steps in {sw9.Elapsed.TotalMilliseconds / 600 * 1000:0} microseconds (budget 500)");
            }
            // a level fan lifted upright (SpringRig.Lift 40) stands taller and less deep standing; with StrikeZig a strike folds each
            // closed rib into a bundle near its root instead of a 0.48 m rod (fresh review of real build 50434001018, L367 pass 10)
            {
                var flat = Ribs(true); var up = Ribs(true, 0f, 40f); var zz = Ribs(true, 0f, 0f, 1f); var ar4 = new[] { SQuat.Identity }; var ap4 = new[] { new SVec(0, 1.3f, 0) };
                void All(int n4) { for (int f8 = 0; f8 < n4; f8++) { flat.Update(1 / 60f, ar4, ap4, caps, 1, false); up.Update(1 / 60f, ar4, ap4, caps, 1, false); zz.Update(1 / 60f, ar4, ap4, caps, 1, false); } }
                All(60);
                float Depth(SpringSolver x) { float d = 0; for (int c = 0; c < 2 * angs.Length; c++) d = Math.Max(d, -x.Tail(c * 3 + 2).Z); return d; }
                float dFlat = Depth(flat), dUp = Depth(up);
                check(dUp < dFlat - 0.1f, $"spring: Lift stands a level fan upright (deepest tip behind her {dFlat * 100:0} -> {dUp * 100:0} cm)");
                zz.Striking = true; flat.Striking = true; All(30);
                float Reach(SpringSolver x) { float m = 0; for (int c = 0; c < 2 * angs.Length; c++) m = Math.Max(m, (x.Tail(c * 3 + 2) - x.Head(c * 3)).Length); return m; }
                float rz = Reach(zz), rs = Reach(flat);
                check(rz < 0.25f && rs > 0.4f, $"spring: StrikeZig folds each closed rib into a bundle near its root (tip reach {rs * 100:0} -> {rz * 100:0} cm)");
                zz.Striking = false; All(60); var calm = Ribs(true); for (int f8 = 0; f8 < 120; f8++) calm.Update(1 / 60f, ar4, ap4, caps, 1, false);
                float back2 = 0; for (int i = 0; i < 2 * angs.Length * 3; i++) back2 = Math.Max(back2, (zz.Tail(i) - calm.Tail(i)).Length);
                check(back2 < 1e-3f, $"spring: a zig-zag strike fold opens again after ({back2 * 100:0.00} cm from never struck)");
            }
            // she falls face down: her up axis lies along the floor, her back faces the sky, the anchor near the floor
            on.Lying = true; ar[0] = SQuat.FromTo(new SVec(0, 1, 0), new SVec(0, 0, 1)); ap[0] = new SVec(0, 0.05f, 0); Step(90);
            float zig = Math.Max(Spread(on, 1), Spread(on, 2));
            check(zig < 10f, $"spring: lying, every rib of a wing folds to the same side (later bones {zig:0.0} deg apart; {on.LayState})");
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

        // 6f2. LieGravity judges the whole chain, root to tip (Augustin's curled tail): a chain that hangs down, then curls back. Turned face
        //      down its first bone lies level and only the curl points up; the pull still comes on there, and standing it changes nothing
        {
            SpringSolver Curl(float lieGravity, SQuat anchor)
            {
                var ax = new[] { new SVec(0, -0.2f, 0), new SVec(0, -0.1f, -0.15f), new SVec(0, 0.05f, -0.2f) };
                var s6 = new SpringSolver(new[] { -1, 0, 1 }, new[] { 0, -1, -1 }, new[] { new SVec(0, 0, -0.1f), ax[0], ax[1] },
                    new[] { SQuat.Identity, SQuat.Identity, SQuat.Identity }, ax, new SpringRig { Stiffness = 8f, Drag = 0.7f, Gravity = 0f, LieGravity = lieGravity, JointRadius = 0.04f });
                var ar = new[] { anchor }; var ap = new[] { new SVec(0, 0.5f, 0) };
                for (int f6 = 0; f6 < 120; f6++) s6.Update(1 / 60f, ar, ap, new SCapsule[0], 0, false);
                return s6;
            }
            var faceDown = new SQuat(0.7071068f, 0, 0, 0.7071068f);   // 90 deg about x: the first bone (down) turns level, the curl's tip up
            float TipY(SpringSolver x) => x.Tail(x.Joints - 1).Y;
            float down = TipY(Curl(0f, faceDown)) - TipY(Curl(16f, faceDown));
            check(down > 0.05f, $"spring: LieGravity lays a curled chain down when it points up root to tip, its first bone level (tip {down * 100:0.0} cm lower)");
            check(Math.Abs(TipY(Curl(16f, SQuat.Identity)) - TipY(Curl(0f, SQuat.Identity))) < 1e-6f, "spring: LieGravity leaves a curled chain alone while it hangs down root to tip (standing)");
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

        // 6j. a gown that holds the legs (SpringRig.HoldThighR / HoldCalfR): after a stride that takes a leg out between two chains, the
        //     chains on that side stay further out than the leg; without it the leg is left outside
        {
            (bool inside, bool back) Stride(bool hold)
            {
                var par = new List<int>(); var anc = new List<int>(); var lp = new List<SVec>(); var lr = new List<SQuat>(); var ax = new List<SVec>();
                for (int c = 0; c < 8; c++) { double a = c * Math.PI / 4; for (int s = 0; s < 3; s++) { par.Add(s == 0 ? -1 : par.Count - 1); anc.Add(s == 0 ? 0 : -1); lp.Add(s == 0 ? new SVec((float)Math.Sin(a) * 0.14f, 0, (float)Math.Cos(a) * 0.14f) : new SVec(0, -0.3f, 0)); lr.Add(SQuat.Identity); ax.Add(new SVec(0, -0.3f, 0)); } }
                var sv = new SpringSolver(par.ToArray(), anc.ToArray(), lp.ToArray(), lr.ToArray(), ax.ToArray(), new SpringRig { Stiffness = 2.6f, Drag = 0.6f, Gravity = 0.1f, JointRadius = 0.025f, MaxAngle = 28f, HoldThighR = hold ? 0.085f : 0f, HoldCalfR = hold ? 0.065f : 0f });
                var ar = new[] { SQuat.Identity }; var hip = new SVec(0, 1, 0); var ap = new[] { hip }; var caps = new SCapsule[2]; bool inside = true;
                bool Held(SVec knee, SVec ankle)
                {   // the front chains' tails at the knee's and ankle's height are in front of them
                    bool ok = true; foreach (int c in new[] { 7, 0, 1 }) { var n = new SVec((float)Math.Sin(c * Math.PI / 4), 0, (float)Math.Cos(c * Math.PI / 4)); for (int s = 1; s < 3; s++) { var t = sv.Tail(c * 3 + s); var q = Math.Abs(t.Y - knee.Y) < Math.Abs(t.Y - ankle.Y) ? knee : ankle; if (Math.Abs(t.Y - q.Y) < 0.08f) ok &= SVec.Dot(t - q, n) > 0.05f; } }
                    return ok;
                }
                SVec kL = default, aL = default;
                for (int f = 0; f < 240; f++)
                {
                    double ph = f < 180 ? Math.Sin(f * 0.14) : 0; SVec Knee(double p, float x) => new SVec(x, 1f - 0.45f * (float)Math.Cos(p), 0.45f * (float)Math.Sin(p));
                    SVec hl = new SVec(0.09f, 1, 0), hr = new SVec(-0.09f, 1, 0); kL = Knee(ph * 0.9, 0.09f); var kR = Knee(-ph * 0.9, -0.09f); aL = kL + new SVec(0, -0.42f, 0.05f * (float)ph); var aR = kR + new SVec(0, -0.42f, -0.05f * (float)ph);
                    caps[0] = new SCapsule { A = hl, B = kL, R = 0.05f }; caps[1] = new SCapsule { A = hr, B = kR, R = 0.05f };
                    if (hold) sv.SetLegs(hip, hl, kL, aL, hr, kR, aR);
                    sv.Update(1 / 60f, ar, ap, caps, 2, false); if (f > 20 && f < 180) inside &= Held(kL, aL);
                }
                return (inside, Held(kL, aL));
            }
            // and when she drops to her knees the gown pools on the floor: no joint under it, none folded back up inside out
            (float low, float fold, float stir) Kneel()
            {
                var par = new List<int>(); var anc = new List<int>(); var lp = new List<SVec>(); var lr = new List<SQuat>(); var ax = new List<SVec>();
                for (int c = 0; c < 8; c++) { double a = c * Math.PI / 4; for (int s = 0; s < 3; s++) { par.Add(s == 0 ? -1 : par.Count - 1); anc.Add(s == 0 ? 0 : -1); lp.Add(s == 0 ? new SVec((float)Math.Sin(a) * 0.14f, 0, (float)Math.Cos(a) * 0.14f) : new SVec(0, -0.3f, 0)); lr.Add(SQuat.Identity); ax.Add(new SVec(0, -0.3f, 0)); } }
                var sv = new SpringSolver(par.ToArray(), anc.ToArray(), lp.ToArray(), lr.ToArray(), ax.ToArray(), new SpringRig { Stiffness = 2.6f, Drag = 0.6f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 50f, HoldThighR = 0.1f, HoldCalfR = 0.11f });
                var ar = new[] { SQuat.Identity }; var caps = new[] { ChainKinds.Ground() }; float low = 9f, fold = 1f, stir = 0f; var last = new SVec[24];
                for (int f = 0; f < 120; f++)
                {
                    float y = 1f - 0.5f * Math.Min(1f, f / 20f), k = Math.Min(1f, f / 20f); var hip = new SVec(0, y, 0);
                    SVec K(float x) => new SVec(x, y - 0.45f + 0.02f * k, 0.1f * k); SVec A(float x) => new SVec(x, Math.Max(0.08f, y - 0.9f), -0.3f * k);
                    sv.SetLegs(hip, new SVec(0.09f, y, 0), K(0.09f), A(0.09f), new SVec(-0.09f, y, 0), K(-0.09f), A(-0.09f));
                    sv.Update(1 / 60f, ar, new[] { hip }, caps, 1, false);
                    for (int j = 0; j < 24; j++) { var t = sv.Tail(j); if (f > 90) stir = Math.Max(stir, (t - last[j]).Length); last[j] = t; }
                    if (f < 5) continue;
                    for (int c = 0; c < 8; c++) { var t0 = sv.Tail(c * 3); var t1 = sv.Tail(c * 3 + 1); var t2 = sv.Tail(c * 3 + 2); low = Math.Min(low, Math.Min(t1.Y, t2.Y)); fold = Math.Min(fold, SVec.Dot((t1 - t0).Normalized, (t2 - t1).Normalized)); }
                }
                return (low, fold, stir);
            }
            var kn = Kneel(); check(kn.low > 0.005f && kn.fold > -0.1f && kn.stir < 0.01f, $"spring: a gown that holds the legs pools on the floor when the hero kneels (lowest joint {kn.low:0.000} m, sharpest bend cos {kn.fold:0.00}, once settled it moves {kn.stir * 100:0.0} cm a frame at most)");
            // one knee up, the other shin flat behind her, then she falls on her face: the cloth over the flat shin comes to rest (a push that
            // also lifts the joint must be solved, not stepped towards), and the front hem sweeps to her feet, it does not jump there (L355)
            (float stir, float jump) Fall()
            {
                var par = new List<int>(); var anc = new List<int>(); var lp = new List<SVec>(); var lr = new List<SQuat>(); var ax = new List<SVec>();
                for (int c = 0; c < 8; c++) { double a = c * Math.PI / 4; for (int s = 0; s < 3; s++) { par.Add(s == 0 ? -1 : par.Count - 1); anc.Add(s == 0 ? 0 : -1); lp.Add(s == 0 ? new SVec((float)Math.Sin(a) * 0.14f, 0, (float)Math.Cos(a) * 0.14f) : new SVec(0, -0.3f, 0)); lr.Add(SQuat.Identity); ax.Add(new SVec(0, -0.3f, 0)); } }
                var sv = new SpringSolver(par.ToArray(), anc.ToArray(), lp.ToArray(), lr.ToArray(), ax.ToArray(), new SpringRig { Stiffness = 2.6f, Drag = 0.6f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 50f, HoldThighR = 0.1f, HoldCalfR = 0.11f });
                var caps = new[] { ChainKinds.Ground() }; float stir = 0f, jump = 0f; var last = new SVec[24]; var lastHead = new SVec[24];
                for (int f = 0; f < 180; f++)
                {
                    float k = Math.Min(1f, f / 14f), fall = Math.Max(0f, Math.Min(1f, (f - 90) / 24f)), tilt = fall * (float)Math.PI / 2f; float y = 0.95f - 0.45f * k - 0.35f * fall;
                    var hip = new SVec(0, y, 0.35f * fall); var ar = new[] { SQuat.FromTo(new SVec(0, 1, 0), new SVec(0, (float)Math.Cos(tilt), (float)Math.Sin(tilt))) }; float s = 1f - fall;
                    var hl = new SVec(0.09f, y, hip.Z); var hr = new SVec(-0.09f, y, hip.Z);
                    var kl = new SVec(0.1f, (0.5f - 0.15f * k) * s + 0.12f * fall, 0.42f * k * s - 0.1f * fall); var al = new SVec(0.1f, 0.08f, 0.45f * k * s - 0.5f * fall);
                    var kr = new SVec(-0.1f, (0.5f - 0.42f * k) * s + 0.12f * fall, 0.05f * k * s - 0.1f * fall); var an = new SVec(-0.1f, 0.08f, -0.32f * k * s - 0.5f * fall);
                    sv.SetLegs(hip, hl, kl, al, hr, kr, an); sv.Update(1 / 60f, ar, new[] { hip }, caps, 1, false);
                    for (int j = 0; j < 24; j++)
                    {
                        var t = sv.Tail(j); var h = j % 3 == 0 ? hip + ar[0].Rotate(lp[j]) : sv.Tail(j - 1); var dir = (t - h).Normalized;
                        if (f > 60 && f < 90) stir = Math.Max(stir, (t - last[j]).Length); if (f > 90) jump = Math.Max(jump, (dir - lastHead[j]).Length); last[j] = t; lastHead[j] = dir;
                    }
                }
                return (stir, jump);
            }
            var fl = Fall(); check(fl.stir < 0.005f && fl.jump < 0.5f, $"spring: a gown over a flat shin comes to rest and its hem sweeps round as the hero falls (moves {fl.stir * 100:0.0} cm a frame in the kneel, turns at most {fl.jump:0.00} of its length in one frame of the fall)");
            // on her back with one leg kicked up (Death01): the widest the hem ring gets round legs that are 30 cm apart
            float Bell()
            {
                var par = new List<int>(); var anc = new List<int>(); var lp = new List<SVec>(); var lr = new List<SQuat>(); var ax = new List<SVec>();
                for (int c = 0; c < 8; c++) { double a = c * Math.PI / 4; var o = new SVec((float)Math.Sin(a), 0, (float)Math.Cos(a)); for (int s = 0; s < 3; s++) { par.Add(s == 0 ? -1 : par.Count - 1); anc.Add(s == 0 ? 0 : -1); var d = (o * 0.35f + new SVec(0, -1f, 0)).Normalized * 0.3f; lp.Add(s == 0 ? o * 0.14f : d); lr.Add(SQuat.Identity); ax.Add(d); } }
                var sv = new SpringSolver(par.ToArray(), anc.ToArray(), lp.ToArray(), lr.ToArray(), ax.ToArray(), new SpringRig { Stiffness = 2.6f, Drag = 0.6f, Gravity = 1f, JointRadius = 0.025f, MaxAngle = 50f, HoldThighR = 0.1f, HoldCalfR = 0.11f });
                var caps = new[] { ChainKinds.Ground() }; float wide = 0f;
                for (int f = 0; f < 120; f++)
                {
                    float fall = Math.Max(0f, Math.Min(1f, (f - 30) / 24f)), tilt = -fall * (float)Math.PI / 2f, kick = 0.7f * (float)Math.Sin(Math.PI * Math.Max(0f, Math.Min(1f, (f - 30) / 48f)));
                    var hip = new SVec(0, 0.95f - 0.8f * fall, 0); var ar = new[] { SQuat.FromTo(new SVec(0, 1, 0), new SVec(0, (float)Math.Cos(tilt), (float)Math.Sin(tilt))) };
                    SVec Leg(float x, float up, float len) { double g = tilt - up; return hip + new SVec(x, -(float)Math.Cos(g) * len, -(float)Math.Sin(g) * len); }
                    sv.SetLegs(hip, Leg(0.09f, 0, 0), Leg(0.12f, kick, 0.42f), Leg(0.15f, kick, 0.84f), Leg(-0.09f, 0, 0), Leg(-0.12f, 0, 0.42f), Leg(-0.15f, 0, 0.84f)); sv.Update(1 / 60f, ar, new[] { hip }, caps, 1, false);
                    if (f >= 62) for (int j = 2; j < 24; j += 3) wide = Math.Max(wide, Math.Abs(sv.Tail(j).X));
                }
                return wide;
            }
            float bell = Bell(); check(bell < 0.42f, $"spring: a gown closes round the legs of a hero falling on her back instead of standing open like a bell (hem {bell * 100:0} cm to the side, ankles 15 cm)");
            var on = Stride(true); var off = Stride(false);
            check(on.inside && on.back && !off.inside, "spring: a gown with HoldThighR/HoldCalfR keeps the legs inside it through a stride (without them a knee comes out)");
        }

        // 6i. the settings above are opt-in: no kind default has them, and only the heroes listed here do (a branch that gives them to
        //     a hero adds the entry, with its own proof). Every other chain moves bit for bit as before them (PR notes, 2026-12-11).
        {
            // ysolde:chain (regen-a 2026-12-18, chain heroes): FloorGrip/GravityLie let her whip chain lie on the floor in Death01
            // instead of standing off the lying hand (gear_sim Death01, scratch notes ch/ysolde/work/NOTES.md)
            // bastian:chain (gear-physics 2026-12-18, his own clips): FloorGrip 0.8 keeps his flail ball by his lying hand in Death/Defeat; without
            // it the ball slid away along the floor (gear_sim --carry slide_cm Death 54 -> 13, Defeat 52 -> 6; frames checked, ball out of view without)
            // augustin:cape (gear-system 2026-12-22): GravityLie with GravityFrom 5 m = gravity only once he lies, so the cape settles on him at
            // the end of Defeat_Slump instead of rearing up; standing it moves as before (tail-through-cape frames 51 main -> 46, gear-system/augustin)
            // ansel:skirt (gear-physics 2026-12-22, his floor-length robe, decision ansel-long-robe): the gown recipe's HoldThighR/HoldCalfR keep
            // the robe outside his legs (gear_sim Walk/Run/BigHit/Death/Defeat front, back, both sides: no leg through; L526)
            // nettle:tail (2026-12-26, remade from his card): GravityLie lays his fox tail on his legs in Defeat_Slump, where it stood straight up (GravityFrom out of reach: never on while he stands)
            var optIn = new HashSet<string> { "ysolde:chain", "nettle:tail", "bastian:chain", "leofric:cape", "pyrrhus:cape", "stormbearer:cape", "ulfgar:cape", "ansel:skirt", "augustin:cape" };   // GravityLie, UnderAlong, Wrap, Bow (L454)
            bool Uses(SpringRig r) => r.GravityLie != 0f || r.SpinCarry != 0f || r.FloorGrip != 0f || r.HoldThighR != 0f || r.HoldCalfR != 0f || r.UnderAlong != 0f || r.Wrap != 0f || r.Bow != 0f;
            var kinds = Enum.GetValues(typeof(ChainKind)).Cast<ChainKind>().Where(k => Uses(ChainKinds.Defaults(k))).Select(k => k.ToString()).ToList();
            var wrong = SpringRigs.ById.Where(kv => Uses(kv.Value) != optIn.Contains(kv.Key)).Select(kv => kv.Key).ToList();
            check(kinds.Count == 0 && wrong.Count == 0, "spring: GravityLie, SpinCarry, FloorGrip, HoldThighR/HoldCalfR, UnderAlong, Wrap and Bow are off except for the heroes listed in SpringTests 6i" + (kinds.Count + wrong.Count > 0 ? " - " + string.Join(", ", kinds.Concat(wrong)) : ""));
        }

        // 7. clip overrides name real clips and change only their own heroes
        check(AnimStyle.Hd("holt").Block == "Spell_Simple_Idle_Loop" && !AnimStyle.Hd("holt").Fidget.Contains("Idle_Talking_Loop") && AnimStyle.Hd("holt").Win == "Spell_Simple_Enter" && AnimStyle.Hd("holt").BigHit.SequenceEqual(new[] { "Hit_Head" }) && AnimStyle.HdAliasesFor("holt")["Run"] == "Walk_Loop", "clip override: Holt blocks with his cauldron out front and never fidgets with the talking clip (his ladle went through his helmet)");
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
        var rigged = new List<string>();
        foreach (var f in Directory.GetFiles(models, "SB_Hero_*_HD.glb").OrderBy(x => x))
        {
            var id = Path.GetFileName(f).Substring(8); id = id.Substring(0, id.Length - 7);
            var bytes = File.ReadAllBytes(f); int n = BitConverter.ToInt32(bytes, 12);
            using var d = JsonDocument.Parse(System.Text.Encoding.UTF8.GetString(bytes, 20, n));
            var names = d.RootElement.GetProperty("nodes").EnumerateArray().Select(x => x.TryGetProperty("name", out var nm) ? nm.GetString() : "").ToList();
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
        check(SpringRigs.ById.Keys.Select(SpringRigs.HeroOf).All(rigged.Contains), $"spring: every SpringRigs entry is rigged ({string.Join(",", rigged)})");
    }
}
