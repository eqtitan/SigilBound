// Gloam Barrowgate (owner-approved original hero, 2026-11-29): the data, runtime and model pieces that make him work.
//   - the dedication: hero page line, Settings > Credits, both CREDITS.md copies;
//   - the library profile: brute, heavy, hunched rest, claws rigid on the hands, Wisp's wings, the ground clamp;
//   - the ground clamp and companion motion rules (plain C#, the previews mirror them);
//   - the shipped GLB: wisp bone under the root, tabard and key-ring chains in budget, the 2048 x 1024 atlas.
using System;
using System.IO;
using System.Linq;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

static class GloamTests
{
    static string Find(params string[] rel)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var p = Path.Combine(new[] { d.FullName }.Concat(rel).ToArray());
            if (File.Exists(p) || Directory.Exists(p)) return p;
        }
        return null;
    }

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("\nGloam Barrowgate:");
        var g = Heroes.FirstOrDefault(h => h.Id == "gloam");
        check(g != null && g.Name == "Gloam Barrowgate" && g.Dedication == "Sam Kieth (1963 – 2026)", "gloam: hero page dedication reads \"Dedicated to Sam Kieth (1963 – 2026)\" (en dash)");
        check(CreditLines.Contains("Gloam Barrowgate is dedicated to the memory of Sam Kieth."), "gloam: the in-game credits carry the dedication");
        check(Heroes.Count(h => !string.IsNullOrEmpty(h.Dedication)) == 1, "gloam: the only hero with a dedication line");
        var screens = Find("unity", "Assets", "Sigilbound", "Client", "Screens.cs"); var settings = Find("unity", "Assets", "Sigilbound", "Client", "SettingsScreen.cs");
        if (screens != null && settings != null)
            check(File.ReadAllText(screens).Contains("\"Dedicated to \" + t.Dedication") && File.ReadAllText(settings).Contains("GameData.CreditLines"),
                  "gloam: the hero page shows the dedication and Settings lists the credit lines");
        foreach (var rel in new[] { new[] { "public", "game", "models", "CREDITS.md" }, new[] { "unity", "Assets", "StreamingAssets", "Models", "CREDITS.md" } })
        {
            var p = Find(rel); if (p == null) continue;
            check(File.ReadAllText(p).Contains("Gloam Barrowgate is dedicated to the memory of Sam Kieth."), $"gloam: {string.Join("/", rel)} carries the dedication");
        }
        check(Find("unity", "Assets", "Resources", "Portraits", "portrait_gloam.jpg") != null, "gloam: has a portrait");

        // library profile
        var p0 = RigProfiles.Of("gloam");
        check(p0 != null && p0.Skeleton == SkeletonKind.Brute && p0.Gait == GaitStyle.Heavy && p0.GroundClamp && RigProfiles.Legacy("gloam").GroundClamp,
              "gloam: brute skeleton, heavy gait, ground clamp on both paths");
        check(p0 != null && p0.Rigid.Count(r => r.Bone == "hand_l" || r.Bone == "hand_r") == 2 && p0.Chains.Count(c => c.Kind == ChainKind.SoftWings) == 2
              && p0.Addons.Any(a => a.Kind == AddonKind.Wings && a.Bones.Contains("wisp_wing_l")), "gloam: claws rigid on both hands, Wisp's wings flutter and swing");
        check(AnimStyle.Hd("gloam").Strike.SequenceEqual(new[] { "Punch_Jab", "Punch_Cross" }) && AnimStyle.Hd("gloam").Ready == "Punch_Enter" && HeroUlts.ClipFor("gloam") == "Ult_GroundPound",
              "gloam: claw strikes (jab, cross), guard stance, ground-pound ultimate");
        // his head sits low and forward, so the shared cross swept the guard forearm through the visor (SBMOVE 8.5 cm,
        // run 46224656475): the guard (left) forearm is extended through the cross, eased in and out, nothing else changes
        var cross = p0.MoveOffsets.Where(mo => mo.Clip == "Punch_Cross").ToList();
        check(cross.Count == 1 && cross[0].Muscle == "Left Forearm Stretch" && cross[0].Value >= 0.35f && cross[0].Value <= 0.5f
              && p0.MoveOffsets.All(mo => mo.Clip == "Punch_Cross") && cross[0].Envelope(8f / 30f) > 0.95f && cross[0].Envelope(16f / 30f) > 0.99f,
              "gloam: the cross extends the guard forearm (Left Forearm Stretch 0.35-0.5, full by frame 8 of 30) so it passes in front of the visor; no other clip adjusted");

        // ground clamp and companion rules
        // heroes who went under the floor when they fell (2026-12-11, Tools~/models/sunk_check.mjs): the clamp waits for the trunk
        check(RigPhysics.LyingLift(-0.5f, 0.1f) == 0f, "lying clamp: a low arm in a kneel lifts nothing (Wenna and Fennick would have risen 0.3-0.5 m off their feet)");
        check(Math.Abs(RigPhysics.LyingLift(-0.37f, -0.37f) - 0.37f) < 1e-6 && Math.Abs(RigPhysics.LyingLift(-0.3f, -0.02f) - 0.06f) < 1e-6 && RigPhysics.LyingLift(-0.3f, -0.3f, 0f) == 0f, "lying clamp: full lift once the trunk is down, growing with it on the way, none face down for a hero with bulk on the back");
        check(RigProfiles.SunkWhenLying.All(id => GameData.Hero(id) != null && RigProfiles.Legacy(id).GroundClamp && RigProfiles.Legacy(id).ClampLying && RigProfiles.Of(id) == null) && !RigProfiles.SunkWhenLying.Overlaps(RigProfiles.LegacyGroundClamp) && RigProfiles.BackBulk.IsSubsetOf(RigProfiles.SunkWhenLying)
              && RigProfiles.Legacy("wenna").ClampFaceUp && !RigProfiles.Legacy("lune").ClampFaceUp && !RigProfiles.Legacy("maelis").ClampLying, $"lying clamp: {RigProfiles.SunkWhenLying.Count} shipped heroes who sank through the floor when they fell are held on it; the heroes already clamped are unchanged");
        check(new[] { "augustin", "ashmira", "corran", "nyssa" }.All(id => RigProfiles.Of(id).GroundClamp && RigProfiles.Of(id).ClampLying) && !RigProfiles.Of("gloam").ClampLying, "lying clamp: the four library-rig heroes posed in Unity (Tools~/posebox: Corran 30% under, Augustin 29%) have it on their own profiles; Gloam keeps his");
        // legs on the floor (Core/Rig/LegFloor.cs)
        check(LegFloor.On.SetEquals(new[] { "ashmira", "augustin", "corran", "nyssa" }) && LegFloor.On.All(id => GameData.Hero(id) != null), "leg rule: on for the four measured library-rig heroes only, off for everyone else until the owner has seen it");
        check(new[] { "Hit_Kneel", "Hit_Chest", "Hit_Head", "Death01", "Defeat_Slump" }.All(LegFloor.InScope) && !new[] { "Idle_Loop", "Walk_Loop", "Sword_Attack", "Jump_Start", "Victory", null }.Any(LegFloor.InScope), "leg rule: hits, deaths and defeat only; idles, walks and strikes keep their clip's legs");
        check(LegFloor.InScope("Sig_x_Reel", new AnimStyle { BigHit = new[] { "Sig_x_Reel" } }) && !LegFloor.InScope("Sig_x_Slash", new AnimStyle { Strike = new[] { "Sig_x_Slash" }, BigHit = new[] { "Sig_x_Reel" } }) && !LegFloor.InScope(null, new AnimStyle()), "leg rule: a hero's own hit and death clips count too");
        {
            SVec lh = new SVec(0f, 0.6f, 0f), lk = new SVec(0f, 0.35f, 0.35f), la = new SVec(0f, -0.15f, 0.3f), goal = la + new SVec(0f, 0.2f, 0f);   // a kneel's front leg, the ankle 15 cm under
            LegFloor.Bend(lh, lk, la, goal, out var nk, out var na);
            check((na - goal).Length < 1e-4f && Math.Abs((nk - lh).Length - (lk - lh).Length) < 1e-4f && Math.Abs((na - nk).Length - (la - lk).Length) < 1e-4f && nk.Z > lk.Z && Math.Abs(nk.X) < 1e-5f, "leg rule: the ankle reaches its goal, thigh and shin keep their length, the knee bends further the way the clip bends it");
            LegFloor.Bend(lh, lk, la, new SVec(0f, -2f, 0f), out nk, out na);
            check(Math.Abs((na - lh).Length - ((lk - lh).Length + (la - lk).Length)) < 1e-3f, "leg rule: a goal out of reach straightens the leg and stretches nothing");
            LegFloor.Bend(lh, new SVec(0f, 0.3f, 0f), new SVec(0f, 0f, 0f), new SVec(0f, 0.1f, 0f), out nk, out na);
            check(!float.IsNaN(nk.X + nk.Y + nk.Z) && Math.Abs(na.Y - 0.1f) < 1e-3f, "leg rule: a dead straight leg still bends");
            check(LegFloor.Level(1f) == 1f && LegFloor.Level(0f) == 0f && LegFloor.Level(-1f) == 0f && LegFloor.Level(0.6f) > 0f && LegFloor.Level(0.6f) < 1f, "leg rule: a level foot is raised whole, one pointing its toes turns at the ankle");
            var toe = new SVec(0f, -0.15f, 0.1f); float t = LegFloor.Tilt(toe, 0.05f, LegFloor.MaxTilt), r = toe.Length, a = (float)Math.Asin(toe.Y / r) + t;
            check(t > 0f && (t == LegFloor.MaxTilt || Math.Abs(0.05f + r * Math.Sin(a)) < 1e-4) && LegFloor.Tilt(toe, 0.2f, 0.6f) == 0f && LegFloor.Tilt(toe, 0.05f, 0.1f) == 0.1f, "leg rule: the ankle turns until the toe is on the floor, never past its limit, not at all when the toe is clear");
        }
        check(RigPhysics.GroundLift(-0.2f) == 0.2f && RigPhysics.GroundLift(0.05f) == 0f && RigPhysics.GroundLift(-5f) == 0f, "ground clamp: lifts by the depth under the floor, never down, ignores nonsense");
        check(RigPhysics.ClampsGround("chest") && RigPhysics.ClampsGround("head") && RigPhysics.ClampsGround("lowerarm_l") && !RigPhysics.ClampsGround("thigh_l") && !RigPhysics.ClampsGround("calf_r"),
              "ground clamp: trunk, head and arms keep above the floor; knees and feet may touch it");
        var off = new SVec(0, 0, 0); var hip = new SVec(0.4f, 0.3f, -0.2f);
        for (int i = 0; i < 240; i++) off = CompanionMotion.Follow(off, hip, 1 / 60f);
        var once = CompanionMotion.Follow(new SVec(0, 0, 0), hip, 1 / 60f);
        check(Math.Abs(off.X - 0.34f) < 0.01f && off.Y == 0f && Math.Abs(off.Z + 0.17f) < 0.01f && once.X > 0 && once.X < 0.05f
              && Enumerable.Range(0, 100).All(i => Math.Abs(CompanionMotion.Bob(i * 0.05f)) <= CompanionMotion.BobHeight + 1e-6f),
              "companion: follows 85% of the hips' ground offset with a lag, stays at its height, bobs within 3 cm");

        // the shipped model
        var models = Find("unity", "Tools~", "models", "heroes_hd");
        var glb = models != null ? Path.Combine(models, "SB_Hero_gloam_HD.glb") : null;
        if (glb == null || !File.Exists(glb)) { check(Environment.GetEnvironmentVariable("CI") != "true", "gloam: model not found here (skipped)"); return; }
        var ga = GlbAnim.Read(File.ReadAllBytes(glb));
        int wisp = ga.Find("wisp"), root = ga.Find("root");
        check(wisp >= 0 && ga.Nodes[wisp].Parent == root && ga.Find("wisp_wing_l") >= 0 && ga.Find("wisp_wing_r") >= 0, "gloam: Wisp's bone hangs off the root (the clips never move it), with its two wing bones");
        var sb = ga.Hierarchy().Select(n => n.Name).Where(n => n.StartsWith("sb_")).ToList();
        int chains = sb.Select(n => n.Split('_')[1]).Distinct().Count(), joints = sb.Count - chains;
        check(sb.Count(n => n.StartsWith("sb_2")) > 0 && sb.Any(n => n.StartsWith("sb_64_")) && joints <= ChainKinds.MaxJointsPerHero,
              $"gloam: tabard panels on cape-kind chains, the key ring on a chain-kind chain, {joints} spring joints (budget {ChainKinds.MaxJointsPerHero})");
        var alb = Path.Combine(models, "SB_Hero_gloam_HD_albedo.jpg");
        if (File.Exists(alb))
        {
            var b = File.ReadAllBytes(alb); int w = 0, h = 0;
            for (int i = 2; i + 9 < b.Length; i++) if (b[i] == 0xFF && (b[i + 1] == 0xC0 || b[i + 1] == 0xC2)) { h = b[i + 5] << 8 | b[i + 6]; w = b[i + 7] << 8 | b[i + 8]; break; }
            check(w == 2048 && h == 1024, $"gloam: one atlas, 2048 x 1024 (body left, tabard panel, Wisp, heel and key ring right): {w} x {h}");
        }
    }
}
