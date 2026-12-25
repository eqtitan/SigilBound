// The fallen body on the floor (2026-12-24). The shared death and defeat clips drop the hips by a fixed amount made for one body, so a
// hero with shorter legs or a deeper trunk went under the floor: Caspian, Fennick, Lune, Wenna and Nell were gone but for a hand or a hat.
// The ground clamp (RigPhysics.GroundLift) was switched on hero by hero and knows only the body colliders, which do not follow the mesh.
// This rule measures the hero's own trunk and head instead: once the torso lies, the hips are placed so that the trunk rests on the floor.
// Client/BodyFloorRig.cs reads the mesh and BodyPhysics moves the hips; Tools~/models/sunk_check.mjs mirrors this and measures the roster.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class BodyFloor
    {
        // Left to the collider clamp. titan: no hero, falls in clips of its own. odo, obrecht: their clamp has a pad and their weapons turns
        // that were set against it (FallPose). mabon, merrit: they rest on the big item on their back (RigProfiles.LegacyBackGear).
        // bastian, clemence, dorian, edda, faelan, gorrum, hobb, silas: their own falls were made and approved with the clamp. benedict: bulky, much of
        // him far off the spine; measured by the trunk he lay deeper than with the clamp.
        public static readonly HashSet<string> Off = new HashSet<string> { "titan", "odo", "obrecht", "mabon", "merrit", "bastian", "benedict", "clemence", "dorian", "edda", "faelan", "gorrum", "hobb", "silas" };
        public static bool On(string heroId) => heroId != null && !Off.Contains(heroId);

        // What counts as the trunk: vertices of the pelvis and spine between a little below the pelvis and the neck, no farther from that
        // line than Wide times the typical distance. A pack, wings or a skirt's bell are left out: a hero lying on a pack sinks it, not the hero.
        public const float Below = 0.2f, Wide = 1.4f;
        public const int Samples = 240;
        // Lowest is a share of the points, not the one lowest point (a buckle), and it may be this deep (metres at model scale): a body
        // lying well has its back 2 to 7 cm in the ground, where the grass hides it.
        public const float TrunkShare = 0.05f, TrunkDepth = 0.05f, HeadShare = 0.25f, HeadDepth = 0.05f;

        // 1: the torso lies, 0: it is upright (a kneel, a crouch). upY: how far up the line from pelvis to neck points.
        public static float Lying(float upY) => Fall(upY, 0.75f, 0.4f);
        // The same, but taking hold as soon as the torso tips over: a short hero falling back is under the floor before he lies.
        public static float Tipping(float upY) => Fall(upY, 0.95f, 0.75f);
        static float Fall(float upY, float none, float full) { float t = Math.Max(0f, Math.Min(1f, (none - Math.Abs(upY)) / (none - full))); return t * t * (3f - 2f * t); }

        // The hips' lift from the heights of the trunk's and the head's low points over the floor. A head hanging lower than the trunk
        // counts for HeadMore at most, or a hunched hero's whole body hangs in the air for it (Benedict 0.6 m).
        public const float HeadMore = 0.12f;
        public static float Lift(float trunk, float head) { float t = Math.Max(0f, -trunk - TrunkDepth); return Math.Min(2f, Math.Max(t, Math.Min(t + HeadMore, -head - HeadDepth))); }

        // The other way: heroes the defeat slump leaves this far over the floor (metres) come down until the trunk or the head touches it.
        public static readonly Dictionary<string, float> Settle = new Dictionary<string, float> { ["aurex"] = 0.25f, ["perpetua"] = 0.2f, ["saskia"] = 0.2f, ["tansy"] = 0.2f };
        public static float Down(float trunk, float head, float most) => Math.Max(0f, Math.Min(most, Math.Min(trunk + TrunkDepth, head + HeadDepth)));

        // Which of the points are the trunk: along = share of the way from pelvis to neck, off = distance from that line.
        public static List<int> Trunk(IReadOnlyList<float> along, IReadOnlyList<float> off)
        {
            var near = new List<float>(); for (int i = 0; i < along.Count; i++) if (along[i] >= -Below && along[i] <= 1f) near.Add(off[i]);
            var keep = new List<int>(); if (near.Count == 0) return keep;
            near.Sort(); float max = near[near.Count / 2] * Wide;
            for (int i = 0; i < along.Count; i++) if (along[i] >= -Below && along[i] <= 1f && off[i] <= max) keep.Add(i);
            return keep;
        }

        // The value a share of the way up the sorted first n heights.
        public static float Low(float[] heights, int n, float share) { Array.Sort(heights, 0, n); return heights[(int)(share * (n - 1))]; }

        // Only while a hero dies or is defeated: a robe reaching the floor counts as trunk, and a lean in a strike would lift its wearer.
        public static bool InScope(string clip, AnimStyle st) => clip != null && (clip.StartsWith("Death", StringComparison.Ordinal) || clip.StartsWith("Defeat", StringComparison.Ordinal)
            || st != null && (st.Defeat == clip || st.Death != null && Array.IndexOf(st.Death, clip) >= 0));
        public const float Fade = 0.12f;   // seconds the rule takes to take hold and to let go when the clip changes

        // A shared clip that lays a hero down. In these the hips travel as the clip has them; RigExtras turned the travel by the hero's own
        // hip tilt, so part of "down" became "sideways" (Poppy lay 0.9 m up in the air, Perpetua 0.6 m, lesson L534).
        public static bool LayingClip(string clip) => clip != null && (clip.StartsWith("Death01", StringComparison.Ordinal) || clip.StartsWith("Defeat_Slump", StringComparison.Ordinal));
    }
}
