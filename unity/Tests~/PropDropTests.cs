// Long props laid down when a hero goes down (Core/Kit/PropDrop.cs, Client/PropDropLayer.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class PropDropTests
{
    public static void Run(Action<bool, string> check)
    {
        // a staff gripped mid-shaft: 0.7 m of plain shaft one way, 0.9 m the other ending in a wide head (a crook or a crescent)
        var staff = new List<V3>();
        for (int i = 0; i <= 70; i++) staff.Add(new V3(0.01 * (i % 3), -0.01 * i, 0));                 // down to the butt
        for (int i = 0; i <= 90; i++) staff.Add(new V3(0.01 * (i % 3), 0.01 * i, 0));                  // up to the head
        for (int i = 0; i < 40; i++) staff.Add(new V3(-0.16 + 0.008 * i, 0.85 + 0.002 * (i % 5), 0.02));  // the head's width
        check(PropDrop.Measure(staff, out var p) && p.Axis.Y > 0.9 && Math.Abs(p.Reach - 0.9) < 0.05, $"prop drop: a staff gripped mid-shaft points at its head, the wider end (axis y {p.Axis.Y:0.00}, reach {p.Reach:0.00})");
        // the same staff with its head at the short end: still the head (wider), not the farthest point
        var flip = staff.Select(v => new V3(v.X, v.Y < 0.5 && v.X > -0.1 ? -v.Y * 1.3 : v.Y, v.Z)).ToList();
        check(PropDrop.Measure(flip, out var q) && q.Axis.Y > 0.9, $"prop drop: a staff whose plain end runs farther still points at its wider head (axis y {q.Axis.Y:0.00})");
        // a short prop (a dagger) is left alone
        var dagger = Enumerable.Range(0, 60).Select(i => new V3(0, 0.23 + 0.0015 * i, 0)).ToList();
        check(!PropDrop.Measure(dagger, out _), "prop drop: a prop shorter than MinReach is left as the clip holds it");
        var key = Enumerable.Range(0, 60).Select(i => new V3(0, 0.23 + 0.0025 * i, 0)).ToList();   // a 0.38 m key
        check(PropDrop.Measure(key, out _), "prop drop: a prop as short as Silas's key (0.38 m) is laid down too (it stood straight up face down)");

        // lying down: along the ground in its heading, the head tilted just enough to reach the floor; side used when vertical
        var lay = PropDrop.Lay(new V3(0.6, 0.8, 0), new V3(1, 0, 0), 0.4, 1.2);
        double headY = 0.4 + lay.Y * 1.2;
        check(Math.Abs(lay.Length - 1) < 1e-9 && Math.Abs(headY - PropDrop.FloorClear) < 1e-6 && lay.X > 0.9, $"prop drop: the head rests on the floor along the prop's heading (head at {headY:0.000} m)");
        var vert = PropDrop.Lay(new V3(0, -1, 0), new V3(0, 0, 1), 0.2, 1.0);
        check(vert.Z > 0.9 && vert.Y <= 0, "prop drop: a prop pointing straight down lies out to the side instead");
        var low = PropDrop.Lay(new V3(1, 0, 0), new V3(0, 0, 1), 0.01, 1.0);
        check(Math.Abs(low.Y) < 1e-9, "prop drop: a hand already on the floor lays the prop flat");

        // the rest rule (review of Maelis and Wynn, 2026-12-05): tilt by grip, heading clear of the body, width level
        var bow = new List<V3>();
        for (int i = -70; i <= 70; i++) { double y = 0.01 * i; bow.Add(new V3(0.12 * (1 - (y / 0.7) * (y / 0.7)), y, 0)); }   // limbs curving out along x
        check(PropDrop.Measure(bow, out var bp) && Math.Abs(bp.Side.X) > 0.9 && Math.Abs(bp.Side.Dot(bp.Axis)) < 1e-6, $"prop drop: a bow's width runs along its curve (side x {bp.Side.X:0.00}), so it can be laid flat");
        check(Math.Abs(PropDrop.Tilt(0.4, 1.2, 0.1, 1) - 0.4 / 1.2) < 1e-9, "prop drop: a prop held at its end tips its head to the floor");
        double ml = PropDrop.Tilt(0.3, 0.77, 0.98, 1);
        check(ml < 0 && -ml * 0.77 <= PropDrop.Lift + 1e-9, $"prop drop: a trident held mid-shaft lies nearly level when she lies down (its head lifts {-ml * 0.77:0.00} m, not 45 degrees)");
        double kn = PropDrop.Tilt(0.6, 0.77, 0.98, 1);
        check(Math.Abs(0.6 + kn * 0.98) < 1e-9, $"prop drop: kneeling, a trident held mid-shaft stands planted, its butt on the ground");
        double sh1 = PropDrop.Tilt(0.6, 0.38, 0.3, 1);
        check(sh1 == 1, "prop drop: kneeling, a short tool held mid-shaft hangs with its longer side down (Cole's pick pointed at the sky)");
        { double worst = 0, was = PropDrop.Tilt(0.9, 0.77, 0.98, 1); for (double h = 0.9; h > 0.05; h -= 0.01) { double now = PropDrop.Tilt(h, 0.77, 0.98, 1); worst = Math.Max(worst, Math.Abs(now - was)); was = now; }
          check(worst < 0.1, $"prop drop: a prop held mid-shaft turns smoothly from planted to lying as the hand comes down (largest step {worst:0.00} per cm)"); }
        var torso = new[] { new PropDrop.Seg(new V3(0.15, 0.1, 0), new V3(1.2, 0.1, 0), 0.14) };   // lying along +x beside the hand
        var away = PropDrop.Rest(new V3(0, 0.1, 0), 0, new V3(1, 0, 0), new V3(0, 0, 1), 0.9, 0.05, torso, 1);
        check(PropDrop.Inside(new V3(0, 0.1, 0), away, 0.9, 0.05, torso, 1)< 1e-9 && away.X < 0.8, $"prop drop: a prop heading through the body turns to lie clear of it (heading x {away.X:0.00})");
        var far2 = new[] { new PropDrop.Seg(new V3(0.7, 0.1, 0), new V3(1.7, 0.1, 0), 0.14) };   // well away from a prop heading +z
        var keep = PropDrop.Rest(new V3(0, 0.1, 0), 0, new V3(0, 0, 1), new V3(1, 0, 0), 0.9, 0.05, far2, 1);
        check(keep.Z > 0.95, "prop drop: a prop already clear of the body keeps its heading");
        var head = new[] { new PropDrop.Seg(new V3(0, 0.1, 0.3), new V3(0, 0.1, 0.5), 0.12) };
        var off = PropDrop.Rest(new V3(0, 0.05, 0), 0, new V3(0, 0, 1), new V3(1, 0, 0), 0.8, 0.9, head, 1);
        check(PropDrop.Inside(new V3(0, 0.05, 0), off, 0.8, 0.9, head, 1) < 1e-9, "prop drop: a trident whose head would rest on her face lies beside her instead (Death01)");
        // a forearm shield: a disc 0.4 m across standing out from the forearm (along x, elbow at 0), its face toward +z
        var arm = new List<V3>();
        for (int i = 0; i < 300; i++) { double t = i / 300.0 * 0.28; arm.Add(new V3(t, 0.04 * Math.Cos(i), 0.04 * Math.Sin(i))); }   // the forearm itself
        for (int i = 0; i < 600; i++) { double ang = i * 2.399, r = 0.2 * Math.Sqrt((i + 0.5) / 600); arm.Add(new V3(0.15 + r * Math.Cos(ang), 0.12 + r * Math.Sin(ang), 0.06)); }
        check(PropDrop.MeasureShield(arm, new V3(1, 0, 0), out var sh) && Math.Abs(sh.Normal.Z) > 0.95, $"prop drop: a forearm shield's face is measured across its two wide axes (normal z {sh.Normal.Z:0.00})");
        check(Math.Abs(sh.Rim.Max(q => q.Z) - 0.06) < 1e-9 && sh.Rim.Max(q => q.Y) > 0.31, "prop drop: a shield's rim points reach its edges, so the layer knows its lowest point (Malachar, Hask)");
        { double up = PropDrop.ElbowRise(0.02, -0.08, 0.28, 1), short1 = PropDrop.ElbowRise(0.02, -0.9, 0.28, 1);
          check(Math.Abs(up - 0.11) < 1e-9 && PropDrop.ElbowRise(0.02, 0.4, 0.28, 1) == 0.02 && short1 < 0.28 && short1 > 0.2 && PropDrop.ElbowRise(0.3, -0.9, 0.28, 1) == 0.3,
              $"prop drop: a levelled shield 8 cm under the floor raises the elbow onto it ({up:0.00}), one in the air does not, never past the upper arm ({short1:0.00})"); }
        check(!PropDrop.MeasureShield(arm.Take(300).ToList(), new V3(1, 0, 0), out _), "prop drop: a bare forearm has no shield");
        check(PropDrop.On("lucan") && PropDrop.HasShield("lucan"), "prop drop: Lucan lays both his mace (hand prop) and his forearm shield");
        check(PropDrop.HasShield("brega") && PropDrop.HasShield("lucan") && PropDrop.HasShield("aurelia") && !PropDrop.HasShield("lune"), "prop drop: Brega, Lucan and Aurelia lay their forearm shields flat when they fall");
        check(PropDrop.On("zephyrine") && PropDrop.TwoHanded("zephyrine"), "prop drop: Zephyrine lays both curved swords (they pointed down through the floor face down)");
        check(PropDrop.On("kettle") && PropDrop.TwoHanded("kettle") && !PropDrop.TwoHanded("holt"), "prop drop: Kettle lays both his grave hooks (one in each hand); Holt's other arm is left to the cauldron rule");
        check(PropDrop.On("fennick") && !PropDrop.On("perpetua") && !PropDrop.On("poppy"), "prop drop: Fennick lays his pole; off for Perpetua and Poppy, who hang in the air when defeated (L534)");
        check(PropDrop.On("wenna"), "prop drop: Wenna lays her coral club down (it pressed into her chest as she fell)");
        check(PropDrop.On("aurex") && PropDrop.On("silas") && PropDrop.HasShield("silas") && PropDrop.On("stormbearer") && PropDrop.HasShield("stormbearer"), "prop drop: Silas and Stormbearer lay their forearm shields as well as the key and the spear, and Aurex his longsword");
        check(PropDrop.On("brega") && PropDrop.HasShield("brega"), "prop drop: Brega lays both his club (it stood up like a post face down) and his wheel shield");
        check(PropDrop.On("holt") && !PropDrop.HasShield("holt"), "prop drop: Holt lays his ladle down (its shaft went into the ground in Defeat_Slump); his cauldron is not a shield");
        check(PropDrop.On("lune"), "prop drop: on for Lune (her staff cut the floor in Death01 and Defeat_Slump)");
        check(PropDrop.Accessories.TryGetValue("wynn", out var wa) && wa.Any(x => x.bone == "acc_quiver" && x.mode == PropDrop.AccMode.Swing) && wa.Any(x => x.bone == "acc_falcon" && x.mode == PropDrop.AccMode.Fly),
            "prop drop: Wynn's quiver swings flat beside him and his falcon takes flight when he goes down");
        check(PropDrop.MovedBones.Contains("acc_falcon") && PropDrop.MovedBones.Contains("acc_quiver"), "prop drop: the tear check is told which accessory bones move on purpose (not loose, not sunk)");
        check(PropDrop.MovedBy("wynn", "acc_quiver") && !PropDrop.MovedBy("lune", "acc_quiver") && !PropDrop.MovedBy(null, "acc_quiver"), "prop drop: the mask is per hero (another hero's bone of the same name is measured in full)");
        check(PropDrop.On("wynn"), "prop drop: Wynn's bow lies flat when he falls (it pointed through the floor on his back)");
        var f0 = PropDrop.Flight(0); var f1 = PropDrop.Flight(1); var fh = PropDrop.Flight(0.5);
        check(f0.up == 0 && f0.size == 1 && f1.up >= 1.5 && f1.size == 0 && fh.size > 0 && fh.size < 1 && fh.up > 0, "prop drop: the flight rises from the perch and shrinks to nothing");
        check(!PropDrop.On(null) && PropDrop.Off.All(id => GameData.Hero(id) != null && !PropDrop.On(id)) && GameData.Heroes.Count(h => PropDrop.On(h.Id)) == GameData.Heroes.Length - PropDrop.Off.Count,
            "prop drop: on for every hero except the few listed as off (a list of heroes to lay was always short: over 100 dropped weapons through the floor)");
        check(FallPose.Turns.Where(t => t.Bone.StartsWith("hand_")).All(t => PropDrop.Off.Contains(t.Hero)), "prop drop: a hero whose hand was turned for the fall (FallPose) keeps those turns");
        check(PropDrop.Shields.All(id => GameData.Hero(id) != null && !PropDrop.Off.Contains(id)) && PropDrop.HasShield("clemence") && PropDrop.HasShield("ulfgar") && PropDrop.On("clemence") && PropDrop.On("ulfgar"),
            "prop drop: Clemence's sword and shield and Ulfgar's axe and shield are laid flat");

        string root = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && root != null && !Directory.Exists(Path.Combine(root, "Assets", "Sigilbound", "Client")); i++) root = Path.GetDirectoryName(root);
        if (root == null) { check(false, "prop drop sources: Assets not found"); return; }
        string Read(string f) => File.ReadAllText(Path.Combine(root, "Assets", "Sigilbound", "Client", f));
        string cv = Read("CharacterView.cs"), layer = Read("PropDropLayer.cs");
        check(cv.Contains("PropDropLayer.Attach(view);"), "prop drop: every hero view gets the layer");
        check(layer.Contains("_m.Style.Death") && layer.Contains("_m.Style.Defeat"), "prop drop: the layer acts only while a death or defeat clip plays");
        check(layer.Contains("PropDrop.Rest(") && layer.Contains("Vector3.Cross(Vector3.up, target)"), "prop drop: the layer lays the prop clear of the body with its width level");
        check(layer.Contains("LiftHand(\"l\", ease); LiftHand(\"r\", ease);") && PropDrop.HandRest > PropDrop.FloorClear, "prop drop: a hand the clip puts through the floor is lifted to rest on it before the prop is laid (Wynn's Death01 arm and bow)");
        check(Read("ShotsMode.cs").Contains("IsDown(") && Read("ShotsMode.cs").Contains("SBPROP"), "prop drop: the clip tour logs how the prop of a lying hero is laid");
        check(layer.Contains("Warm();") && layer.Contains("_known.TryGetValue(key"), "prop drop: a model is measured once, while the hero loads (15-40 ms on a PC, a hitch if done as a hero falls)");
        check(layer.Contains("ShieldTick(ease)") && layer.Contains("Vector3.SignedAngle(nP, uP, a)"), "prop drop: the layer twists the shield forearm so the face lies level");
        check(layer.Contains("OrdinalIgnoreCase") && layer.Contains("_body[i * 2] = Bone(_m.Root.transform"), "prop drop: body capsules find the head whatever its case (image-to-3D rigs name it Head)");
        check(PropDrop.Inside(new V3(0, 0.5, 0), new V3(1, 0, 0), 0.9, 0.9, new[] { new PropDrop.Seg(new V3(0.12, 0, 0), new V3(0.12, 1, 0), 0.06) }, 1) > 0, "prop drop: a shaft crossing the body just past the hand counts as inside it");
        { var d = Enumerable.Range(0, 100).Select(i => 0.1 + i * 0.001).ToList(); double r = PropDrop.CapRadius(d, 0.12);
          check(Math.Abs(r - 0.185) < 0.002 && PropDrop.CapRadius(new List<double> { 0.3 }, 0.12) == 0.12 && PropDrop.CapRadius(Enumerable.Repeat(0.9, 50).ToList(), 0.12) == PropDrop.CapMax,
            $"prop drop: a capsule's radius is the bone's own bulk (85th percentile {r:0.000}), the default when too few vertices, capped"); }
        check(layer.Contains("(_capR[i] + (float)PropDrop.Clearance) * scale"), "prop drop: the body capsules use the measured radii plus clearance (fixed slim radii let Maelis's trident run under her head)");
        { var torso2 = new[] { new PropDrop.Seg(new V3(-0.6, 0.1, 0), new V3(0.6, 0.1, 0), 0.25) };   // face down, the hand at the torso's edge
          var (_, inUnder) = PropDrop.RestBest(new V3(0, 0.06, 0.1), 0, new V3(1, 0, 0), new V3(0, 0, 1), 1.0, 0.55, torso2, 1);
          var (_, inOut) = PropDrop.RestBest(new V3(0, 0.06, 0.6), 0, new V3(1, 0, 0), new V3(0, 0, 1), 1.0, 0.55, torso2, 1);
          check(inUnder > PropDrop.SwingFrom && inOut < inUnder, $"prop drop: a hand under the body has no clear heading ({inUnder:0.00}) and one swung out along the floor does better ({inOut:0.00}), so the arm swings out"); }
        check(layer.Contains("SwingArm(scale, body, had, side, ease)") && layer.Contains("PropDrop.SwingOut"), "prop drop: the layer swings a buried prop arm out, and lifts a worn piece whose pivot is under the floor out beside the body (Wynn's quiver)");
        check(layer.Contains("lowerarm_roll_") && layer.Contains("_shieldFrame.localToWorldMatrix"), "prop drop: a forearm shield on a twist roll bone is found and read in that bone's frame (Brega with twist bones)");
        check(layer.Contains("RaiseShield(e);") && layer.Contains("PropDrop.ElbowRise("), "prop drop: the layer raises a levelled shield out of the floor");
        check(layer.Contains("PropDrop.ShieldTip") && PropDrop.ShieldTip >= 45, "prop drop: a shield set at an angle to the forearm is levelled by tipping the forearm too (Brega's wheel stayed 45 degrees off after the twist)");
        { var headC = new[] { new PropDrop.Seg(new V3(-0.46, 0.1, 0), new V3(-0.66, 0.1, 0), 0.23) };   // her head 46 cm from the hand, along -x
          var graze = new V3(-0.97, 0, -0.25).Normalized;   // flat, just past the head capsule
          var pick = PropDrop.Rest(new V3(0, 0.06, 0), 0, graze, new V3(0, 0, 1), 0.77, 0.98, headC, 1);
          check(PropDrop.Near2(new V3(0, 0.06, 0), pick, 0.77, 0.98, headC, 1) < PropDrop.Near2(new V3(0, 0.06, 0), graze, 0.77, 0.98, headC, 1) && PropDrop.Inside(new V3(0, 0.06, 0), pick, 0.77, 0.98, headC, 1) < 1e-9,
            "prop drop: of the clear headings the one lying well away from the head wins, not one grazing it (Maelis Death01, build bfc35698)"); }
        check(PropDrop.HasForearmItem("holt") && PropDrop.ForearmItems["holt"] == "l" && !PropDrop.HasShield("holt"), "prop drop: Holt's cauldron is a forearm item on his left roll bone: his arm swings it clear and holds that swing while he lies (must-fix 55cd0d13, 0ad13f52)");
        check(layer.Contains("ItemTick(ease)") && layer.Contains("_itemSwing") && !layer.Contains("_itemRoll.rotation = Quaternion.AngleAxis"), "prop drop: the forearm item swings clear with the arm and holds that swing while he lies; the item itself is never rolled (Holt's cauldron opens along the forearm: a roll only spun it, review 2026-12-06)");
        check(layer.Contains("Swap(); var r2 = LayProp(ease); Swap();"), "prop drop: the second hand's prop is laid by the same rule (its own heading, its own arm out of the body)");
        check(layer.Contains("PropDrop.ElbowSwings") && PropDrop.ElbowSwings.Length >= 3, "prop drop: a hand trapped under the chest face down is freed by the shoulder swing and the elbow turn together (Lune's staff stayed under her)");
        {
            // the ground clamp (BodyPhysics) lifts a heavy body after the clip: the prop rule must run after it, or it lays the prop in a pose nobody sees
            int Order(string src) { var mo = System.Text.RegularExpressions.Regex.Match(src, @"\[DefaultExecutionOrder\((-?\d+)\)\]"); return mo.Success ? int.Parse(mo.Groups[1].Value) : 0; }
            int po = Order(layer), bo = Order(Read("BodyPhysics.cs")), so = Order(Read("SpringBones.cs"));
            check(po > bo && po < so, $"prop drop: the layer runs after the ground clamp and before the springs ({bo} < {po} < {so}); before it, Brega's hammer was laid on the floor and then lifted 0.35 m with him");
            check(Math.Abs(PropDrop.HandHeight(0.17, 0.31, 0.05) - 0.05) < 1e-9 && Math.Abs(PropDrop.HandHeight(0.6, 0.31, 0.05) - 0.29) < 1e-9 && PropDrop.HandHeight(0.4, 0, 0.05) == 0.4,
                "prop drop: a lifted body's hand goes back to the clip's height or the floor; with no lift it stays where the clip put it");
            check(layer.Contains("MOVED=") && layer.Contains("drawnY="), "prop drop: the log compares the hand as laid with the hand as drawn, so a later layer moving the body is flagged");
        }
        { string smoke = Path.Combine(root, "..", "tools", "unity-smoke-check.sh");
          check(File.Exists(smoke) && File.ReadAllText(smoke).Contains("MOVED=") && File.ReadAllText(smoke).Contains("OFFFLOOR"), "prop drop: the smoke check fails a build whose laid prop is drawn somewhere else than logged, or off the floor"); }
        check(PropDrop.Floats(0.30, 0.25, 1) && !PropDrop.Floats(0.03, 0.25, 1) && !PropDrop.Floats(0.30, 0.8, 1), "prop drop: a lying hero's prop 0.3 m up counts as floating (Brega, proof 47982472676); one on the floor, or a kneeling hero's leaning prop, does not");
        check(PropDrop.Above(-0.25, 1) == 0 && PropDrop.Above(-0.08, 1) == 0 && PropDrop.Above(0.04, 1) == 1 && PropDrop.Above(-0.03, 1) > 0 && PropDrop.Above(-0.03, 1) < 1 && layer.Contains("* BodyAbove();"),
            "prop drop: a hero whose body is under the floor is left as it is (shipped Lune died with only a loose arm on the ground, proof 48718182690)");
        check(layer.Contains("mesh.isReadable"), "prop drop: an unreadable mesh is skipped, never read");
        check(layer.Contains("if (_m.Posed) _w = down ? 1f : 0f;"), "prop drop: a frozen frame shows the prop laid down (the clip tour shoots 2 frames after posing, before the ease)");
    }
}
