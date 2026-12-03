// MOCKUP branch mockup/battle-layout-b (owner review by eye, 2026-12-02; never merged). Everything here is switched on
// only with the command-line flag -sbMockup (the mockup screenshot tour, -sbShotsMockup, sets it too), so the shipped
// layout, the rule tests and the smoke gates are unchanged.
//   Battle: two staggered lines on a diagonal (allies front-left, enemies back-right, tanks and melee in front, casters
//   and archers behind), no rune ring or element discs, a closer three-quarter camera fitted to the units, one slim bar
//   above each head, no turn strip, a soft ring under the acting hero, a slim top banner for skill names.
//   Home: a closer, lower camera fitted between the side panels, a tighter staggered team, a stronger night edge glow.
//   Friends: a "coming soon" page and a rock wall with the "What's in the works" board (Resources/WorksBoard.txt).
//   Dungeons: a pinned header, the list opened at the highest unlocked floor, a two-line runs box.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class Mockup
    {
        static bool? _on;
        public static bool On
        {
            get => _on ??= Environment.GetCommandLineArgs().Any(a => a == "-sbMockup" || a == "-sbShotsMockup");
            set => _on = value;
        }

        // ---------- camera fitting ----------
        // A camera looking along (yaw, pitch) (the BattleLayout.CameraPosition convention: yaw 0 looks along +Z, positive
        // yaw puts the eye on the right), vertical field of view vfov, placed as close as it can be while every point
        // projects inside the NDC box [x0,x1] x [y0,y1] (y up), and centred in it.
        public static (Vector3 eye, Vector3 target) Fit(IList<Vector3> pts, float yawDeg, float pitchDeg, float vfov, float aspect,
                                                        float x0, float x1, float y0, float y1)
        {
            float yaw = yawDeg * Mathf.Deg2Rad, pitch = pitchDeg * Mathf.Deg2Rad;
            var f = new Vector3(-Mathf.Sin(yaw) * Mathf.Cos(pitch), -Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)).normalized;
            var r = Vector3.Cross(Vector3.up, f).normalized; var u = Vector3.Cross(f, r);
            float th = Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad);
            var c = Vector3.zero; foreach (var p in pts) c += p; c /= Mathf.Max(1, pts.Count);
            float tx = (x0 + x1) / 2, ty = (y0 + y1) / 2;
            bool Box(Vector3 e, out float minx, out float maxx, out float miny, out float maxy)
            {
                minx = miny = float.MaxValue; maxx = maxy = float.MinValue; bool ok = true;
                foreach (var p in pts)
                {
                    var v = p - e; float z = Vector3.Dot(v, f);
                    if (z < 0.3f) { ok = false; z = 0.3f; }
                    float x = Vector3.Dot(v, r) / (z * th * aspect), y = Vector3.Dot(v, u) / (z * th);
                    minx = Mathf.Min(minx, x); maxx = Mathf.Max(maxx, x); miny = Mathf.Min(miny, y); maxy = Mathf.Max(maxy, y);
                }
                return ok;
            }
            (Vector3 eye, Vector3 target, bool ok) At(float d)
            {
                var t = c;
                for (int it = 0; it < 10; it++)
                {
                    Box(t - f * d, out var a, out var b, out var e, out var g);
                    t += r * (((a + b) / 2 - tx) * d * th * aspect) + u * (((e + g) / 2 - ty) * d * th);
                }
                var eye = t - f * d;
                bool ok = Box(eye, out var minx, out var maxx, out var miny, out var maxy);
                ok &= minx >= x0 - 0.01f && maxx <= x1 + 0.01f && miny >= y0 - 0.01f && maxy <= y1 + 0.01f;
                return (eye, t, ok);
            }
            float lo = 2f, hi = 90f;
            for (int i = 0; i < 32; i++) { float m = (lo + hi) / 2; if (At(m).ok) hi = m; else lo = m; }
            var best = At(hi);
            return (best.eye, best.target);
        }

        // True when every point projects inside |x| <= xLim and |y| <= 1 for a camera at eye looking at target.
        public static bool InFrame(IList<Vector3> pts, Vector3 eye, Vector3 target, float vfov, float aspect, float xLim, float yLim = 1f)
        {
            var f = (target - eye).normalized; var r = Vector3.Cross(Vector3.up, f).normalized; var u = Vector3.Cross(f, r);
            float th = Mathf.Tan(vfov * 0.5f * Mathf.Deg2Rad);
            foreach (var p in pts)
            {
                var v = p - eye; float z = Vector3.Dot(v, f);
                if (z < 0.3f) return false;
                if (Mathf.Abs(Vector3.Dot(v, r) / (z * th * aspect)) > xLim || Mathf.Abs(Vector3.Dot(v, u) / (z * th)) > yLim) return false;
            }
            return true;
        }

        // ---------- battle line-up ----------
        // Round 2 (owner 2026-12-02: "the teams must face each other, the camera angle must change"): a higher camera (38 degrees
        // down) from the allies' side and a little behind (eye 6 degrees to the left), a long lens (22 degrees) so the far side
        // is not much smaller than the near one. The teams face each other along Axis; each side's two rows run diagonally
        // across the floor (along Perp, receding to the back-left), the back row in the front row's gaps. Offline search at
        // 2000x923 (sim of this maths): about 31-33% of the screen height for both sides with 3 foes, 27-29% with 4-5 foes.
        // Round 3 (owner: "spread out", feet were cut at the bottom): wider rows, a wider gap between the teams, a 31-degree camera
        // with an 18-degree lens, and room below the feet. Offline check (2.0 m figures; round 2 measured ~10% taller in game):
        // 43+ px clear between neighbours on a side, 220+ px between the teams, allies ~30% and foes ~29% before that 10%.
        // Round 4/5 (owner's reference screenshot, laptop_review/battle-reference-analysis.md): ONE row per team, both rows
        // running diagonally on screen (about 23 degrees, upper-left to lower-right), the enemy row shifted up-right (deeper);
        // the teams face each other across a 3.8 m lane (Axis), units 1.75 m apart along their row (Perp), melee 0.4 m
        // forward. The camera looks along +Z, 32 degrees down with a 30-degree lens, 60 degrees off the row direction. The
        // nearest unit may crop at the bottom, never its head or bar. Offline check of this maths (2.0 m figures, ~10% under
        // the game's): allies 30-34%, enemies 27-30% of the screen height.
        // Round 5 (owner: "the camera sat behind our team"): the rows turned to 48 degrees off the view line, so the camera looks 42
        // degrees off the facing direction from the allies' left flank (round 4: 30). The offline check of this maths lands on the
        // reference's head positions (allies (576,315)->(1213,680), enemies (1020,185)->(1421,340); reference (480,300)->(1030,560)
        // and (915,190)->(1480,350)) with 92+ px between the teams. 60-70 degrees, as first asked, ran the rows into the screen:
        // heroes 20-27% of the screen height and neighbours overlapping.
        public const float CamYaw = 0f, CamPitch = 31f, CamFov = 30f;
        const float LineOff = 48f;
        public static readonly Vector3 Axis = new Vector3(Mathf.Cos(LineOff * Mathf.Deg2Rad), 0f, Mathf.Sin(LineOff * Mathf.Deg2Rad));    // allies -> enemies (across the lane)
        public static readonly Vector3 Perp = new Vector3(Mathf.Sin(LineOff * Mathf.Deg2Rad), 0f, -Mathf.Cos(LineOff * Mathf.Deg2Rad));   // along a row (toward the near right)
        public const float Lane = 6.0f, Spacing = 1.75f,   // round 6 (owner: "push the heroes further apart from the enemies"): lane 4.6 -> 6.0 m, spacing 1.9 -> 1.75 m to keep the size
                            MeleeForward = 0.4f, BossForward = 0.8f, BossTurn = 35f;
        public static Vector3 BattleCentre = new Vector3(0, 0, 1.0f);
        public static Vector3? BattleEye, BattleTarget;   // set by the battle before framing; Arena.FrameBattle uses them
        public static float BattleFov = CamFov;

        // Casters, archers and supports stand on the line; tanks and melee step 0.4 m toward the lane (Looks.IsCaster, bows, Role.Support).
        public static bool Ranged(Unit u) =>
            u != null && !u.Titan && (Looks.IsCaster(u.Template.Id) || Impact.FamilyOf(u.Template.Id) == WeaponFamily.Bow || u.Template.Role == Role.Support);

        // Where each unit of a side stands (index-aligned with units), and the yaw it idles at.
        public static List<(Vector3 pos, float yaw)> Slots(IList<Unit> units, bool ally, Vector3 centre, IList<double> widths)
        {
            var res = new (Vector3, float)[units.Count];
            float sign = ally ? -1 : 1;
            float faceYaw = Mathf.Atan2(Axis.x, Axis.z) * Mathf.Rad2Deg + (ally ? 0f : 180f);   // each side faces the other across the lane
            var w = Enumerable.Range(0, units.Count).Select(i => i < widths.Count ? (float)widths[i] : 1f).ToList();
            var xs = new float[units.Count]; float x = 0;
            for (int k = 1; k < units.Count; k++) { x += Spacing * (w[k - 1] + w[k]) / 2; xs[k] = x; }
            float mid = x / 2;
            for (int k = 0; k < units.Count; k++)
            {
                var u = units[k];
                float fwd = (Ranged(u) ? 0f : MeleeForward) + (u.Boss ? BossForward : 0f);
                // A boss turns toward the camera (round 3: Hask's shield hid his body).
                res[k] = (centre + Axis * (sign * (Lane / 2 - fwd)) + Perp * (xs[k] - mid), u.Boss && !ally ? faceYaw - BossTurn : faceYaw);
            }
            return res.ToList();
        }

        // Points the battle camera must keep inside the frame for a unit at pos (feet, both shoulders, head and its bar).
        public static void FramePoints(List<Vector3> pts, Vector3 pos, float height, float halfW)
        {
            var side = new Vector3(Mathf.Cos(CamYaw * Mathf.Deg2Rad), 0, Mathf.Sin(CamYaw * Mathf.Deg2Rad));
            foreach (float s in new[] { -1f, 1f })
            {
                pts.Add(pos + side * halfW * s);
                pts.Add(pos + side * halfW * s + Vector3.up * (height + 0.75f));   // head plus the slim bar above it
            }
        }

        // ---------- the slim bar ----------
        // Units (phone scale 1.92 px per unit at 2000x923): about 200x20 px for the badge and bars.
        public const float BarW = 104f, HpH = 7f, TmH = 3f, BadgeS = 14f, IconS = 11f, IconGap = 2f;
        public const float FrameH = IconS + IconGap + BadgeS;
        public const float BossPlateH = 20f;   // round 4: the boss's name plate above its bar
        public static readonly Color BossGlow = new Color(1f, 0.62f, 0.3f, 0.38f);   // a soft warm ground glow under the boss
        public static readonly Color TurnRing =new Color(0.72f, 0.9f, 1f, 0.85f);   // soft cool white: not the Light element's yellow

        // ---------- textures ----------
        static Texture2D _ring;
        public static Texture2D SoftRing
        {
            get
            {
                if (_ring != null) return _ring;
                const int n = 128;
                _ring = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "MockTurnRing" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f) * 2 - 1, v = y / (n - 1f) * 2 - 1, d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.09f, 2)) + 0.18f * Mathf.Clamp01(1 - d / 0.8f) * Mathf.Clamp01(1 - d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a)));
                }
                _ring.SetPixels32(px); _ring.Apply();
                return _ring;
            }
        }

        // ---------- "What's in the works" board ----------
        static string[] _works;
        public static string[] WorksLines
        {
            get
            {
                if (_works != null) return _works;
                var ta = Resources.Load<TextAsset>("WorksBoard");
                _works = (ta != null ? ta.text : "Stage list unavailable")
                    .Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
                return _works;
            }
        }
    }
}
