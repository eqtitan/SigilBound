// Weapon-hand aim on the skeleton library (Core.WeaponHands, Client/HumanoidRig.AimHands, Editor/HumanoidClipBaker; L439).
// Ysolde's whip hung straight down in every move in the real build while the preview showed it aimed: the hero's own
// moves aim a weapon by turning the hand, and the Humanoid muscles don't keep that turn. The bake now stores the turn
// and the rig applies it after the muscle pose. These checks keep the preview-versus-game gap closed:
//   - the rig applies the stored turn right after the muscle pose, and the bake writes it,
//   - for every library hero with an aimed weapon, every one of its own moves has a stored turn for that hand, and the
//     stored turn (through the file's int16 round trip, sampled between stored frames) puts the hand within 3 degrees of
//     where the raw clip puts it on the hero's own skeleton (the legacy path and the preview), at every 2nd frame.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class WeaponHandTests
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
        var y = RigProfiles.Of("ysolde");
        check(y != null && y.Rigid.Any(r => r.Kind == RigidKind.Weapon && r.Bone == "hand_r" && r.Aim), "weapon hands: Ysolde's whip hand takes her moves' own turn on the library path");
        // the stored file keeps a turn to well under a tenth of a degree
        var q0 = new WeaponHands.Track { Clip = "Sig_T", Bone = "hand_r", Fps = 30f, Q = new float[] { 0.1f, -0.7f, 0.3f, 0.64f, 0f, 0f, 0f, 1f } };
        var back = WeaponHands.Read(WeaponHands.Write(new[] { q0 }));
        check(back.TryGetValue(("Sig_T", "hand_r"), out var b0) && b0.Frames == 2 && WeaponHands.Angle(WeaponHands.Sample(b0, 0f), WeaponHands.Sample(q0, 0f)) < 0.05f,
              "weapon hands: the stored file round-trips a turn within 0.05 degrees");

        var rig = Find("unity", "Assets", "Sigilbound", "Client", "HumanoidRig.cs");
        if (rig != null)
        {
            var src = File.ReadAllText(rig);
            int ev = src.IndexOf("_graph.Evaluate(0f);", StringComparison.Ordinal), aim = src.IndexOf("AimHands(sum);", StringComparison.Ordinal), ex = src.IndexOf("Extras(dt);", StringComparison.Ordinal);
            check(ev > 0 && aim > ev && ex > aim && src.Substring(ev, aim - ev).Split('\n').Length <= 2, "weapon hands: the humanoid rig sets the stored turn right after the muscle pose");
        }
        var baker = Find("unity", "Assets", "Sigilbound", "Editor", "HumanoidClipBaker.cs");
        if (baker != null) check(File.ReadAllText(baker).Contains("WeaponHands.Write(hands)"), "weapon hands: the humanoid bake stores the hero moves' weapon-hand turn");

        var models = Find("unity", "Tools~", "models");
        if (models == null || !File.Exists(Path.Combine(models, "ubc_anims.glb")))
        { bool ci = Environment.GetEnvironmentVariable("CI") == "true"; check(!ci, "weapon hands: models not found here" + (ci ? "" : " (skipped)")); return; }
        var lib = GlbAnim.Read(File.ReadAllBytes(Path.Combine(models, "ubc_anims.glb")));
        foreach (var p in RigProfiles.Table.Values)
            foreach (var r in p.Rigid.Where(r => r.Kind == RigidKind.Weapon && r.Aim))
            {
                var path = Path.Combine(models, "heroes_hd", $"SB_Hero_{p.Id}_HD.glb");
                check(File.Exists(path), $"weapon hands: {p.Id} model exists");
                if (!File.Exists(path)) continue;
                var hero = GlbAnim.Read(File.ReadAllBytes(path));
                int hb = hero.Find(r.Bone);
                check(hb >= 0, $"weapon hands: {p.Id} has its weapon hand {r.Bone}");
                if (hb < 0) continue;
                string prefix = "Sig_" + char.ToUpperInvariant(p.Id[0]) + p.Id.Substring(1) + "_";
                var moves = lib.Clips.Where(c => c.Name.StartsWith(prefix, StringComparison.Ordinal) && c.Length > 0).ToList();
                check(moves.Count >= 10, $"weapon hands: {p.Id} has its own moves in the library source ({moves.Count})");
                var tracks = moves.Select(c => WeaponHands.Bake(lib, c, r.Bone, RigProfiles.BakeFps)).Where(t => t != null).ToList();
                var stored = WeaponHands.Read(WeaponHands.Write(tracks));
                var missing = new List<string>(); var off = new List<string>(); float worst = 0f; int samples = 0;
                foreach (var c in moves)
                {
                    if (!WeaponHands.Wants(c.Name) || !stored.TryGetValue((c.Name, r.Bone), out var tr)) { missing.Add(c.Name); continue; }
                    float clipWorst = 0f;
                    for (int f = 0; f < tr.Frames - 1; f += 2)
                    {
                        float t = (f + 0.5f) / tr.Fps;   // between stored frames: the game samples anywhere
                        if (t > c.Length) break;
                        var raw = WeaponHands.ModelRotation(hero, hb, lib, c, t);
                        clipWorst = Math.Max(clipWorst, WeaponHands.Angle(raw, WeaponHands.Sample(tr, t)));
                        samples++;
                    }
                    worst = Math.Max(worst, clipWorst);
                    if (clipWorst > 3f) off.Add($"{c.Name} {clipWorst:0.0}");
                }
                check(missing.Count == 0, $"weapon hands: every {p.Id} move has a stored {r.Bone} turn {string.Join(",", missing)}");
                check(off.Count == 0 && samples > 100, $"weapon hands: {p.Id}'s {r.Bone} on the library path lands within 3 degrees of the raw clip in every move (worst {worst:0.0} deg over {samples} frames) {string.Join("; ", off)}");
            }
    }
}
