// The battle line-up and camera (owner-approved mockup, round 6, 2026-12-03; laptop_review/battle-reference-analysis.md).
// Plain math, testable outside Unity; Unity coordinates (as BattleLayout). Client/BattleController places the units and
// the camera from here, Tests~/BattleLineTests checks the result at the owner's S26+ shape (2000x923) and the matrix.
//   - one row per team, both rows running diagonally across the screen, seen from the allies' left flank: the rows run
//     along Perp, the teams face each other across a Lane metres wide along Axis (48 degrees off the view line);
//   - Spacing metres between neighbours (x the mean width of the pair), melee and tanks MeleeForward toward the lane,
//     a boss a further BossForward and turned BossTurn degrees toward the camera;
//   - a camera CamPitch down with a CamFov lens, as close as it can be while every unit (feet, shoulders, head and its
//     bar) fits FitX of the width, feet included (FitYLo), with room above for the bars (FitYHi);
//   - Titan fights keep the shipped close Titan camera (BattleLayout.View); the team stands TitanSqueeze closer together
//     and the camera backs off along its own line of sight only as far as needed for no hero to touch the sides.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    // What the layout needs to know about a unit.
    public struct LineUnit
    {
        public bool Ranged, Boss;
        public double Width;    // Creatures.LineupWidth x BossWidth for a boss
        public LineUnit(bool ranged, bool boss, double width) { Ranged = ranged; Boss = boss; Width = width; }
    }

    public static class BattleLine
    {
        public const double CamYaw = 0, CamPitch = 31, CamFov = 30;
        public const double LineOff = 48;   // degrees between a row and the camera's right axis
        public static readonly V3 Axis = new V3(Math.Cos(LineOff * Math.PI / 180), 0, Math.Sin(LineOff * Math.PI / 180));   // allies -> enemies
        public static readonly V3 Perp = new V3(Math.Sin(LineOff * Math.PI / 180), 0, -Math.Cos(LineOff * Math.PI / 180));  // along a row
        public const double Lane = 6.0, Spacing = 1.75, MeleeForward = 0.4, BossForward = 0.8, BossTurn = 35;
        public static readonly V3 Centre = new V3(0, 0, 1.0);
        // The fit box in NDC (y up): 94% of the width, the bottom may crop the nearest feet, room above for bars.
        // Stage 12 gates (build 669, B9): the whole front unit shows, feet included (FitYLo was -1.14, which cut the front ally
        // at the bottom at 20:9 and 4:3), and real models are wider than their nominal footprint (capes, staffs), so the fit
        // keeps FrameHalfW of each unit's width either side.
        public const double FitX = 0.94, FitYLo = -0.95, FitYHi = 0.8, FrameHalfW = 0.68;
        public const double HeadRoom = 0.75;   // metres above a unit's height kept on screen (its bar)
        public const double HeroH = 2.0;        // the nominal height the camera fits (the real head is under it)

        public static double FaceYaw(bool ally) => Math.Atan2(Axis.X, Axis.Z) * 180 / Math.PI + (ally ? 0 : 180);

        // Where each unit of a side stands (index-aligned) and the yaw it idles at.
        public static (V3 pos, double yaw)[] Slots(IList<LineUnit> units, bool ally) => Slots(units, ally, Centre);
        public static (V3 pos, double yaw)[] Slots(IList<LineUnit> units, bool ally, V3 centre) => Slots(units, ally, centre, false);
        // Portrait (B9, build 669: outer heroes cut at the sides, the smallest 6% tall): each row is two staggered ranks, units
        // PortraitSpacing apart across the screen and PortraitStagger deep, so a row is about 2/3 as wide as the landscape row.
        // Battle-scenes review C1/C2 (2026-12-18): a portrait row is bound by the screen's WIDTH, so on tall phones the heroes
        // were 9% of the height with a fifth of the screen empty under the front row. The ranks are now narrower (1.1, was
        // 1.3), so the camera comes closer. Depth costs no width, so the ranks are deeper and the teams further apart across
        // the lane (PortraitRanks): the first try (3.4 m deep, the old lane) put the allies' front rank among the foes' front
        // rank on screen at 21:9 (proof run 50239375737). A 4:3 tablet is bound by its HEIGHT, so it gets less depth.
        // Every unit still stands PortraitMinHalf from the lane's middle (a boss steps forward from the front rank).
        public const double PortraitSpacing = 1.1, PortraitMinHalf = 1.1;
        // The ranks' depth and the extra lane width in portrait: 4:3 (aspect 0.75 and wider) 2.2 m and +0.5 m, 16:9 and taller
        // (0.5625 and narrower) 3.0 m and +2 m, linear between (PortraitT). C1 rounds 3-4: the 4:3 lane is narrower (+0.5,
        // was +1), its ranks shallower (2.2, was 2.4) and its camera a little steeper through a longer lens (CameraFor). With the
        // compact skill panel that wins back part of the size the clear bottom band costs, not all: in the real build a 4:3
        // tablet upright draws its heroes about a tenth smaller than main (proof run 50266150329: 10.8-11.0% vs main's
        // 11.7-12.8%), the trade for the skill panel staying clear of the front row. The bars and the two teams stay clear.
        public static double PortraitT(double aspect) => Math.Max(0, Math.Min(1, (0.75 - aspect) / (0.75 - 0.5625)));
        public static (double stagger, double laneExtra) PortraitRanks(double aspect)
        {
            double t = PortraitT(aspect);
            return (2.2 + 0.8 * t, 0.5 + 1.5 * t);
        }
        // bool portrait: the 16:9 portrait ranks (tests); the battle passes the real aspect to SlotsAt.
        public static (V3 pos, double yaw)[] Slots(IList<LineUnit> units, bool ally, V3 centre, bool portrait) => SlotsAt(units, ally, centre, portrait ? 9 / 16.0 : 16 / 9.0);
        public static (V3 pos, double yaw)[] SlotsAt(IList<LineUnit> units, bool ally, V3 centre, double aspect)
        {
            if (aspect < 1) return PortraitSlots(units, ally, centre, aspect);
            int n = units.Count; var res = new (V3, double)[n];
            double sign = ally ? -1 : 1, face = FaceYaw(ally);
            var xs = new double[n]; double x = 0;
            for (int k = 1; k < n; k++) { x += Spacing * (units[k - 1].Width + units[k].Width) / 2; xs[k] = x; }
            double mid = x / 2;
            for (int k = 0; k < n; k++)
            {
                var u = units[k];
                double fwd = (u.Ranged ? 0 : MeleeForward) + (u.Boss ? BossForward : 0);
                res[k] = (centre + Axis * (sign * (Lane / 2 - fwd)) + Perp * (xs[k] - mid), u.Boss && !ally ? face - BossTurn : face);
            }
            return res;
        }

        static (V3 pos, double yaw)[] PortraitSlots(IList<LineUnit> units, bool ally, V3 centre, double aspect)
        {
            var (stagger, laneExtra) = PortraitRanks(aspect);
            int n = units.Count; var res = new (V3, double)[n];
            double sign = ally ? -1 : 1, face = FaceYaw(ally);
            var xs = new double[n]; double x = 0;
            for (int k = 1; k < n; k++) { x += PortraitSpacing * (units[k - 1].Width + units[k].Width) / 2; xs[k] = x; }
            double mid = x / 2;
            for (int k = 0; k < n; k++)
            {
                var u = units[k];
                double fwd = (u.Ranged ? 0 : MeleeForward) + (u.Boss ? BossForward : 0) + (k % 2 == 0 ? stagger / 2 : -stagger / 2);
                res[k] = (centre + Axis * (sign * Math.Max(PortraitMinHalf, (Lane + laneExtra) / 2 - fwd)) + Perp * (xs[k] - mid), u.Boss && !ally ? face - BossTurn : face);
            }
            return res;
        }

        // The camera's basis for a yaw / pitch (yaw 0 looks along +Z, as BattleLayout.CameraPosition).
        static (V3 f, V3 r, V3 u) Basis(double yawDeg, double pitchDeg)
        {
            double yaw = yawDeg * Math.PI / 180, pitch = pitchDeg * Math.PI / 180;
            var f = new V3(-Math.Sin(yaw) * Math.Cos(pitch), -Math.Sin(pitch), Math.Cos(yaw) * Math.Cos(pitch)).Normalized;
            var r = new V3(0, 1, 0).Cross(f).Normalized;
            return (f, r, f.Cross(r));
        }
        static (V3 f, V3 r, V3 u) Basis(V3 eye, V3 target)
        {
            var f = (target - eye).Normalized; var r = new V3(0, 1, 0).Cross(f).Normalized;
            return (f, r, f.Cross(r));
        }

        // NDC (x right, y up, -1..1) of p for a view, or null behind the camera.
        public static (double x, double y)? Ndc(CamView v, double aspect, V3 p)
        {
            var (f, r, u) = Basis(v.Eye, v.Target);
            var d = p - v.Eye; double z = d.Dot(f);
            if (z <= 0.05) return null;
            double t = Math.Tan(v.Fov * Math.PI / 360);
            return (d.Dot(r) / (z * t * aspect), d.Dot(u) / (z * t));
        }

        // A camera along (yaw, pitch) with lens vfov, as close as it can be while every point projects inside
        // [x0,x1] x [y0,y1] (NDC, y up), centred in that box.
        public static CamView Fit(IList<V3> pts, double yawDeg, double pitchDeg, double vfov, double aspect, double x0, double x1, double y0, double y1)
        {
            var (f, r, u) = Basis(yawDeg, pitchDeg);
            double th = Math.Tan(vfov * Math.PI / 360);
            var c = new V3(0, 0, 0); foreach (var p in pts) c = c + p; c = c * (1.0 / Math.Max(1, pts.Count));
            double tx = (x0 + x1) / 2, ty = (y0 + y1) / 2;
            bool Box(V3 e, out double minx, out double maxx, out double miny, out double maxy)
            {
                minx = miny = double.MaxValue; maxx = maxy = double.MinValue; bool ok = true;
                foreach (var p in pts)
                {
                    var v = p - e; double z = v.Dot(f);
                    if (z < 0.3) { ok = false; z = 0.3; }
                    double x = v.Dot(r) / (z * th * aspect), y = v.Dot(u) / (z * th);
                    minx = Math.Min(minx, x); maxx = Math.Max(maxx, x); miny = Math.Min(miny, y); maxy = Math.Max(maxy, y);
                }
                return ok;
            }
            (V3 eye, V3 target, bool ok) At(double d)
            {
                var t = c;
                for (int it = 0; it < 10; it++)
                {
                    Box(t - f * d, out var a, out var b, out var e, out var g);
                    t = t + r * (((a + b) / 2 - tx) * d * th * aspect) + u * (((e + g) / 2 - ty) * d * th);
                }
                var eye = t - f * d;
                bool ok = Box(eye, out var minx, out var maxx, out var miny, out var maxy);
                ok &= minx >= x0 - 0.01 && maxx <= x1 + 0.01 && miny >= y0 - 0.01 && maxy <= y1 + 0.01;
                return (eye, t, ok);
            }
            double lo = 2, hi = 90;
            for (int i = 0; i < 32; i++) { double m = (lo + hi) / 2; if (At(m).ok) hi = m; else lo = m; }
            var best = At(hi);
            return new CamView { Eye = best.eye, Target = best.target, Fov = vfov };
        }

        // True when every point projects inside |x| <= xLim and |y| <= yLim.
        public static bool InFrame(IList<V3> pts, CamView v, double aspect, double xLim, double yLim = 1)
        {
            foreach (var p in pts)
            {
                var q = Ndc(v, aspect, p);
                if (q == null || Math.Abs(q.Value.x) > xLim || Math.Abs(q.Value.y) > yLim) return false;
            }
            return true;
        }

        // The points the camera keeps on screen for a unit at pos: both shoulders at the feet and above the head plus its bar.
        // A boss also keeps its crown plate on screen, under the HUD (BossRoom more above its bar).
        public const double BossRoom = 0.6;   // candidate 3: 0.45 left Hask's plate above the HUD floor
        // FootDepth (stage 15 QA S3-1: the front-right ally's hem and turn ring ran off the bottom in every landscape shape):
        // the ground a unit covers toward and away from the camera, not only across: the turn ring under it (CharacterView's
        // 1.7 m ring quad) and a long robe or cape hem. The landscape fit keeps that footprint on screen too (portrait looks
        // down on the rows from higher up, where the footprint sits inside the body's box; adding it there squeezed the 4:3 bars).
        // C1 (proof run 50239375737): portrait counts it too: a 4:3 tablet's front-row hems ran 23 units into the skill buttons
        // with only the feet fitted.
        public const double FootDepth = 0.75;   // the ring's visible rim (it fades past ~0.75 m); 0.85 squeezed the 4:3 5v5 bars
        public static V3 Depth(double yawDeg) => new V3(-Math.Sin(yawDeg * Math.PI / 180), 0, Math.Cos(yawDeg * Math.PI / 180));
        public static void FramePoints(List<V3> pts, V3 pos, double height, double halfW, bool boss = false, double yawDeg = CamYaw, double depth = 0)
        {
            var side = new V3(Math.Cos(yawDeg * Math.PI / 180), 0, Math.Sin(yawDeg * Math.PI / 180));
            foreach (double s in new[] { -1.0, 1.0 })
            {
                pts.Add(pos + side * (halfW * s));
                pts.Add(pos + side * (halfW * s) + new V3(0, height + HeadRoom + (boss ? BossRoom : 0), 0));
                if (depth > 0) pts.Add(pos + Depth(yawDeg) * (depth * s));
            }
        }

        // Portrait (a phone held upright): the same line-up seen from behind the allies, looking straight across the lane
        // (yaw PortraitYaw puts the view along Axis), higher and with a wider lens, so each row runs across the narrow screen,
        // allies at the bottom and foes at the top. The diagonal view at a portrait aspect drew heroes 6-9% of the height.
        // C1/C2 (battle-scenes review 2026-12-18): pitch 40 and a 36-degree lens (were 46 and 46) stand the heroes up taller for
        // the same row width. The fit box is the room between the slim HUD and the bottom UI in layout units, not fixed NDC:
        // the portrait UI is a 390-unit column, so a taller phone has more units, and a fixed NDC box left 4:3 tablets' front
        // row on the bottom edge (its bars on the row behind) while tall phones kept empty floor under it.
        public const double PortraitYaw = -(90 - LineOff), PortraitPitch = 40, PortraitFov = 36, PortraitFitX = 0.9;
        // A 4:3 tablet (bound by its height): 42 degrees through a 28-degree lens, blending to PortraitPitch / PortraitFov at 16:9.
        public const double TabletPortraitPitch = 42, TabletPortraitFov = 28;
        // Layout units kept clear at the top (the HUD row 6 + 48 + 4, the banner row 30, and 12 so the back rank's bars sit
        // under it) and at the bottom: the manual turn's whole skill panel, the round buttons (8 under, 56, 8 over:
        // PortraitSkillUnits) and the skill's description box over them (PortraitDescUnits: a one-line box, 30 + one
        // 12-pt line; the client passes the tallest box its heroes' skills really draw), plus PortraitHemMargin.
        // C1 round 3 (proof run 50250951421): the band counted the buttons only (64), and the description box covered the
        // front row's legs on 4:3 tablets (footRoom 47) and 16:9 phones (40). The rows sit at the bottom of the room.
        public const double PortraitTopUnits = 100, PortraitSkillUnits = 8 + 56 + 8, PortraitDescUnits = 46, PortraitHemMargin = 8;
        public const double PortraitBottomUnits = PortraitSkillUnits + PortraitDescUnits + PortraitHemMargin;
        // A 4:3 tablet held upright (C1 round 4: the stacked panel cost its heroes 10.6% -> 9.9%, under main): the compact
        // panel, the description box BESIDE the round buttons as in landscape (buttons unchanged: 56 units, 10 apart), so the
        // band is 8 under plus the box (PortraitCompactDescUnits: three 12-pt lines in the narrower box, 30 + 3 x 14 + 2;
        // never under the 56-unit buttons). Only the short portrait screen: taller phones have the height for the stacked panel.
        public const double PortraitCompactDescUnits = 74;
        public static bool CompactSkillPanel(double aspect) => aspect < 1 && aspect > 0.7;
        // The skill panel's top over the safe bottom (nominal), and the band the portrait frame keeps clear (plus the margin).
        public static double PanelUnits(double aspect) => CompactSkillPanel(aspect) ? 8 + Math.Max(56, PortraitCompactDescUnits) : PortraitSkillUnits + PortraitDescUnits;
        public static double BottomFor(double aspect) => PanelUnits(aspect) + PortraitHemMargin;
        // The fit box's bottom and top (NDC, y up) for a portrait screen of this aspect; safeTop / safeBottom: the device's
        // safe-area insets in layout units (a notch, the gesture bar); bottomUnits: the band kept clear over the safe bottom
        // (BottomFor(aspect) when not given).
        public static (double y0, double y1) PortraitBand(double aspect, double safeTop = 0, double safeBottom = 0, double bottomUnits = -1)
        {
            if (bottomUnits < 0) bottomUnits = BottomFor(aspect);
            double h = DisplayShapes.ColumnW / Math.Max(0.2, aspect);   // the screen's height in layout units (DisplayShapes.ScaleOf)
            return (-1 + 2 * (bottomUnits + safeBottom) / h, 1 - 2 * (PortraitTopUnits + safeTop) / h);
        }
        // C3 (battle-scenes review 2026-12-18): a boss fight's frame is set by the boss's crown plate at the top and the front
        // allies' feet at the bottom, so the far regular foes measured 17.9-18.3% in real builds against the 18% landscape
        // rule (passing or failing by the idle pose). Boss fights look from a little lower (28) through a longer lens (24):
        // the far row loses less to perspective, about +8% for the smallest foe; ordinary fights keep the approved 31 / 30.
        public const double BossPitch = 28, BossFov = 24;
        public static (double yaw, double pitch, double fov, double y0, double y1) CameraFor(double aspect, bool boss = false, double safeTop = 0, double safeBottom = 0, double bottomUnits = -1)
        {
            if (aspect < 1)
            {
                var (y0, y1) = PortraitBand(aspect, safeTop, safeBottom, bottomUnits); double t = PortraitT(aspect);
                return (PortraitYaw, TabletPortraitPitch + (PortraitPitch - TabletPortraitPitch) * t, TabletPortraitFov + (PortraitFov - TabletPortraitFov) * t, y0, y1);
            }
            return boss ? (CamYaw, BossPitch, BossFov, FitYLo, FitYHi) : (CamYaw, CamPitch, CamFov, FitYLo, FitYHi);
        }

        // The battle camera for these allies and every wave of foes (each wave stands where the first did). A fight with a
        // boss in any wave keeps the boss framing for all its waves (no camera jump between waves). safeTop / safeBottom: the
        // portrait safe-area insets in layout units; bottomUnits: the portrait band kept clear over the safe bottom (the skill
        // panel and the hem margin, BottomFor(aspect) by default).
        public static CamView View(IList<LineUnit> allies, IList<IList<LineUnit>> waves, double aspect, double safeTop = 0, double safeBottom = 0, double bottomUnits = -1)
        {
            bool boss = false;
            foreach (var w in waves) foreach (var u in w) boss |= u.Boss;
            var c = CameraFor(aspect, boss, safeTop, safeBottom, bottomUnits);
            var pts = new List<V3>();
            bool portrait = aspect < 1;
            var a = SlotsAt(allies, true, Centre, aspect);
            for (int i = 0; i < a.Length; i++) FramePoints(pts, a[i].pos, HeroH, FrameHalfW * allies[i].Width, false, c.yaw, FootDepth);
            foreach (var w in waves)
            {
                var s = SlotsAt(w, false, Centre, aspect);
                // A boss keeps room for its crown plate in landscape only: portrait bars carry the BOSS badge, no plate (C1).
                for (int i = 0; i < s.Length; i++) FramePoints(pts, s[i].pos, HeroH * (w[i].Boss ? BattleLayout.BossWidth : 1), FrameHalfW * w[i].Width, w[i].Boss && !portrait, c.yaw, FootDepth);
            }
            double fx = portrait ? PortraitFitX : FitX;
            var v = Fit(pts, c.yaw, c.pitch, c.fov, Math.Max(0.2, aspect), -fx, fx, c.y0, c.y1);
            if (!portrait) return v;
            // Portrait: when the rows are bound by the width the frame has height to spare; refit in a box exactly as tall as
            // the rows that starts at the box's bottom, so the rows sit low and the camera stays as close.
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var p in pts) { var q = Ndc(v, Math.Max(0.2, aspect), p); if (q == null) continue; lo = Math.Min(lo, q.Value.y); hi = Math.Max(hi, q.Value.y); }
            double rows = hi - lo;
            if (rows >= c.y1 - c.y0 - 0.01) return v;   // bound by the height: the box is already full
            return Fit(pts, c.yaw, c.pitch, c.fov, Math.Max(0.2, aspect), -fx, fx, c.y0, c.y0 + rows + 0.01);
        }

        // The camera backing off along its line of sight (the in-game pull-back when a real model is wider than its
        // nominal width): Pulled(v, 0) is v.
        public static CamView Pulled(CamView v, double metres)
        {
            var back = (v.Eye - v.Target).Normalized;
            return new CamView { Eye = v.Eye + back * metres, Target = v.Target, Fov = v.Fov };
        }
        public const double PullStep = 0.12, MaxPull = 6;
        public const int PullStepsPerMeasure = 50;   // the whole of MaxPull on one measuring frame if needed (stage 16 candidate: no edge shown while stepping)

        // ---------- Titan fights ----------
        // TitanEdge 0.9 and TitanReach (owner, build 715 review: Ulfgar's axe and cape ran off the left edge): the side check
        // counts a hero's weapon and cape, not only the shoulders, and keeps a little more margin.
        public const double TitanSqueeze = 0.8, TitanEdge = 0.9, TitanPullStep = 0.35, TitanReach = 1.1, TitanBaseBack = 0.5;   // always backed off this much
        public const int TitanPullSteps = 16;
        // An ally's spot in a Titan fight: the shipped slot, TitanSqueeze closer to the team's middle.
        public static V3 TitanAlly(int i, IList<double> widths, double maxWidth)
        {
            var p = BattleLayout.Slot(true, i, widths, maxWidth); var mid = BattleLayout.TeamCentre;
            return new V3(mid.X + (p.X - mid.X) * TitanSqueeze, p.Y, p.Z);
        }
        // The shipped Titan view (key), backed off until every hero (weapon and cape TitanReach m either side, times its
        // line-up width; head 2.3 m) is inside TitanEdge of the width; the worm view crops the legs by design, so only the
        // sides count. The client also measures the real renderers (weapons, capes) and backs off further if one is out.
        public static (CamView view, double pulled) TitanView(string key, double aspect, IList<double> allyWidths, double maxWidth)
        {
            var v = BattleLayout.View(key, aspect, true);
            var side = new V3(0, 1, 0).Cross((v.Target - v.Eye).Normalized).Normalized;
            var pts = new List<V3>();
            for (int i = 0; i < allyWidths.Count; i++)
            {
                var p = TitanAlly(i, allyWidths, maxWidth);
                double reach = TitanReach * Math.Max(1, allyWidths[i]);
                foreach (double k in new[] { -reach, reach }) { pts.Add(p + side * k); pts.Add(p + side * k + new V3(0, 2.3, 0)); }
            }
            for (int s = 0; s <= TitanPullSteps; s++)
            {
                double m = TitanBaseBack + TitanPullStep * s;
                var c = Pulled(v, m);
                if (InFrame(pts, c, aspect, TitanEdge, 99)) return (c, m);
            }
            double most = TitanBaseBack + TitanPullStep * TitanPullSteps;
            return (Pulled(v, most), most);
        }
    }

    // What the battle screen really drew on the boss's bar in its last repaint (filled by BattleController.DrawBar while a tour
    // measures every frame), so the staged boss shot of the display matrix can't pass on a state that was set but never shown.
    public struct BossBarSeen
    {
        public int Frame;            // the frame it was drawn in
        public bool Skull, Glyph;    // the boss skull on the badge, the element chip above it
        public float Shield;         // the shield overlay's width in units (0: none drawn)
        public int Icons, Count, Debuffs;   // status icons drawn, the highest number in a count badge on a buff, debuff icons
        // "ok", or BROKEN with what is missing: the matrix step fails on an SBLAYOUT line with inProgress=True and BROKEN.
        public string Verdict(bool fresh)
        {
            var miss = new List<string>();
            if (!fresh) miss.Add("boss bar");
            else
            {
                if (!Skull) miss.Add("skull");
                if (!Glyph) miss.Add("element glyph");
                if (Shield < 1f) miss.Add("shield overlay");
                if (Count < 2) miss.Add("buff count badge");
                if (Debuffs < 1) miss.Add("debuff chip");
            }
            return miss.Count == 0 ? "ok" : "BROKEN (not on screen: " + string.Join(", ", miss) + ")";
        }
    }

    // ---------- the slim bar above each head (layout units, y down; Core PlateBox) ----------
    // About 200x20 px at the phone scale (1.92 px per unit at 2000x923): the level badge in the element colour, HP over a
    // thin turn-meter strip, a row of up to three status icons above with the shield chip at its right end. A boss's bar
    // carries its name on a gold crown plate on top and a BOSS badge at its right end; the Titan's bar is wider.
    public static class UnitBar
    {
        public const float BarW = 104f, HpH = 7f, TmH = 3f, BadgeS = 14f, IconS = 11f, IconGap = 2f;
        public const float FrameH = IconS + IconGap + BadgeS;
        public const float BossPlateH = 20f, BossBadgeW = 36f;
        public const float BossSkull = 0.85f;   // the boss skull's size on the level badge, as a share of the badge (owner note 9)
        public const float HeadGapPx = 10f;   // screen pixels between the head and the bar's bottom
        public const float Gap = 3f;          // units kept clear round every bar
        public const float BossGap = 6f;      // and round a boss's (or the Titan's) bar: "a few px" more from its neighbours
        public static float Width(bool boss, bool titan, bool compact = false) => (titan ? BarW * 1.6f : boss ? BarW * 1.35f : BarW) * (compact ? CompactK : 1f);
        // Portrait (candidate 2: a 104-unit bar was a quarter of a portrait screen and the two staggered ranks left no gap
        // that wide, so a front-rank bar landed on a back-rank body): bars are CompactK as wide.
        public const float CompactK = 0.68f;   // candidate 3 offline: 0.76 left tablet-portrait 5v5 bars wider than the gaps between the back rank
        public static float Height(bool plate) => FrameH + (plate ? BossPlateH : 0);

        // The bar's first-choice box for a head at (hx, hy) (units, y down), pxPerUnit the UI scale.
        public static PlateBox Above(float hx, float hy, bool boss, bool titan, bool plate, float pxPerUnit, bool compact = false)
        {
            float w = Width(boss, titan, compact), h = Height(plate);
            return new PlateBox(hx - w / 2 + BadgeS / 2, hy - HeadGapPx / Math.Max(0.1f, pxPerUnit) - h, w, h);
        }

        public static PlateBox Grow(PlateBox b, float g) => new PlateBox(b.X - g, b.Y - g, b.W + 2 * g, b.H + 2 * g);
        public const float BodyGap = 2f;   // units clear round every other body (about 4 px on a phone)

        // Moves each bar (highest first) to the cheapest nearby spot (sideways 10 units, up 8; up costs 1.6x) that sits on
        // no body it may not cover and on no other bar (with Gap, BossGap round a big bar), inside [minX, maxX] and under
        // hudBottom. blocks(bar, body): whether that body is an obstacle for that bar (a unit's own body never is; in a
        // Titan fight the Titan's body behind the team is not one for the heroes' bars). big: a boss or Titan bar.
        // Returns the bars that found no free spot, on a body and on another bar.
        public static (int onBody, int onBar) Resolve(List<PlateBox> bars, IList<PlateBox> bodies, Func<int, int, bool> blocks, IList<bool> big,
                                                      float hudBottom, float minX, float maxX)
        {
            var order = Enumerable.Range(0, bars.Count).OrderBy(i => bars[i].Y).ToList();
            var placed = new List<(PlateBox b, bool big)>();
            int onBody = 0, onBar = 0;
            bool OnBody(PlateBox b, int self)
            {
                for (int j = 0; j < bodies.Count; j++) if (j != self && blocks(self, j) && b.Overlaps(Grow(bodies[j], BodyGap))) return true;
                return false;
            }
            bool OnBar(PlateBox b, bool isBig)
            {
                foreach (var p in placed) if (Grow(p.b, isBig || p.big ? BossGap : Gap).Overlaps(b)) return true;
                return false;
            }
            foreach (int i in order)
            {
                var b0 = bars[i]; bool isBig = big != null && i < big.Count && big[i];
                // A bar already above the HUD floor (a boss's crown plate under a low HUD) may still move sideways at its own
                // height: every candidate used to be skipped, so it stayed on the head below it (candidate 3, Hask on Corvan).
                float floor = Math.Min(hudBottom, b0.Y);
                b0.X = Math.Max(minX, Math.Min(maxX - b0.W, b0.X));
                PlateBox best = b0; float bestCost = float.MaxValue;
                // Up to 20 rows up (never down: that sits on its own head), 30 steps either way
                // (candidate 2: the boss wave's 7 bars and the portrait ranks ran out of room in 12 x 16).
                for (int up = 0; up <= 20; up++)
                    for (int k = -30; k <= 30; k++)
                    {
                        var c = new PlateBox(b0.X + k * 10f, b0.Y - up * 8f, b0.W, b0.H);
                        if (c.X < minX || c.X + c.W > maxX || c.Y < floor) continue;
                        float cost = Math.Abs(k) * 10f + (up >= 0 ? up * 8f * 1.6f : -up * 8f * 3f);
                        if (cost < bestCost && !OnBody(c, i) && !OnBar(c, isBig)) { bestCost = cost; best = c; }
                    }
                if (bestCost == float.MaxValue)
                {
                    // Nowhere clear: the spot in reach that covers the least of any body and bar, and it is counted.
                    double least = double.MaxValue;
                    for (int up = 0; up <= 20; up++)
                        for (int k = -30; k <= 30; k++)
                        {
                            var c = new PlateBox(b0.X + k * 10f, b0.Y - up * 8f, b0.W, b0.H);
                            if (c.X < minX || c.X + c.W > maxX || c.Y < floor) continue;
                            double area = 0;
                            for (int j = 0; j < bodies.Count; j++) if (j != i && blocks(i, j)) area += PlateLayout.OverlapArea(c, bodies[j]);
                            foreach (var p in placed) area += PlateLayout.OverlapArea(c, p.b) * 2;
                            if (area < least) { least = area; best = c; }
                        }
                    if (OnBody(best, i)) onBody++;
                    if (OnBar(best, false)) onBar++;
                }
                placed.Add((best, isBig));
                bars[i] = best;
            }
            return (onBody, onBar);
        }
    }

    // ---------- the layout rules, measured (BattleLineTests offline, the battle layout tour in a real build) ----------
    public struct LayoutReport
    {
        public int Units, BarOnBody, BarOnBar, AtEdge, Orphans, NumbersOnBars;
        public double MinHero, MinAlly, MinFoe;   // fractions of the screen height (a boss divided by its 1.35 scale)
        // Heroes at least this tall on a landscape phone in a real build: round 6 measured 23-31% (run 47131404919); framing the
        // whole front unit (B9) costs about a tenth of that.
        // The offline test measures nominal boxes (feet to a 1.85 m head, no hair or raised weapon), which read about 20%
        // under the real models (round 6: 24% offline against 31% in the game for the same 4v3 allies), so it uses
        // MinHeroNominal.
        public const double MinHeroRule = 0.18, MinHeroNominal = 0.15;   // 18% since the whole front unit shows (build 669 measured 22-26% before)
        // The rule per display shape (B9: the real build now measures every matrix shape): phones in landscape 20%, other
        // landscape shapes (tablets, desktops) 15%, portrait 7% (a row across the narrow side; it was 6% at 5v5 21:9).
        public static double MinHeroFor(double aspect) => aspect < 1 ? 0.07 : aspect >= 1.7 ? MinHeroRule : 0.15;   // portrait 7%: a steeper portrait camera (46) keeps the two ranks' bars clear (candidate 3)
        public bool HudShown;   // measured on a frame with the battle HUD drawn (not a cinematic): only those count
        public string Smallest;   // the unit behind minHero ("corvan 18.3%"), so a size failure names who is small (L347)
        public string Detail;   // which bar sits on which body ("vex bar on ulfgar"), so a BROKEN line says where
        public double MinHeroLimit;   // 0 = MinHeroRule
        public bool Ok => (HudShown || !CountHud) ? Rules : true;
        public bool CountHud;   // the real build sets it: a cinematic frame (no HUD) is logged but never fails
        // Portrait (C2, proof run 50239375737): an ally's body box over a foe's (the two teams mixed on screen at 21:9 while
        // no bar sat on a body). CountTeams: counted as a rule (portrait, not the Titan's worm view).
        public int TeamOverlap; public bool CountTeams;
        public double? FootRoom;   // layout units between the lowest unit's drawn extent (hem, ring) and the screen bottom (logged)
        // Portrait manual turn (C1 round 3, proof run 50250951421): ally body boxes over the skill panel (the description box
        // and the round buttons), counted while the panel shows; SkillBand: the panel's top over the screen bottom (units).
        public int BodyOnSkills; public bool CountSkills; public double? SkillBand;
        public bool Rules => BarOnBody == 0 && BarOnBar == 0 && AtEdge == 0 && Orphans == 0 && NumbersOnBars == 0 && (!CountTeams || TeamOverlap == 0) && (!CountSkills || BodyOnSkills == 0) && MinHero >= (MinHeroLimit > 0 ? MinHeroLimit : MinHeroRule);
        public string Line => $"bars={Units} barOnBody={BarOnBody} barOnBar={BarOnBar} atEdge={AtEdge} orphans={Orphans} numbersOnBars={NumbersOnBars} " +
                              $"minHero={MinHero * 100:0}% minAlly={MinAlly * 100:0}% minFoe={MinFoe * 100:0}% {(CountTeams ? $"teamOverlap={TeamOverlap} " : "")}{(FootRoom.HasValue ? $"footRoom={FootRoom.Value:0} " : "")}{(SkillBand.HasValue ? $"skillBand={SkillBand.Value:0} " : "")}{(CountSkills ? $"bodyOnSkills={BodyOnSkills} " : "")}{(CountHud ? (HudShown ? "hud=on " : "hud=off ") : "")}{(CountHud && !HudShown ? (Rules ? "cinematic" : "cinematic-unchecked") : Ok ? "ok" : "BROKEN")}{(string.IsNullOrEmpty(Detail) ? "" : " [" + Detail + "]")}{(string.IsNullOrEmpty(Smallest) ? "" : " smallest=" + Smallest)}";
    }

    public static class LayoutRules
    {
        // A bar sits on a body or another bar (no Gap here: touching is a fault only when they overlap).
        // gap: units kept clear round a body (UnitBar.BodyGap, as the placer keeps): near-touching counts (candidate 3: Hask's
        // bar ended 2 px into Corvan's head).
        public static int BarsOnBodies(IList<PlateBox> bars, IList<PlateBox> bodies, Func<int, int, bool> blocks, float gap = UnitBar.BodyGap)
        {
            int n = 0;
            for (int i = 0; i < bars.Count; i++)
                for (int j = 0; j < bodies.Count; j++) if (i != j && blocks(i, j) && bars[i].Overlaps(UnitBar.Grow(bodies[j], gap))) { n++; break; }
            return n;
        }
        // Ally body boxes over an area of the screen (the portrait skill panel), counted per body.
        public static int AlliesOver(IList<PlateBox> bodies, IList<bool> ally, PlateBox area)
        {
            int n = 0;
            for (int i = 0; i < bodies.Count; i++) if (ally[i] && bodies[i].Overlaps(area)) n++;
            return n;
        }
        // Ally bodies over foe bodies (gap units kept clear round each), counted per pair.
        public static int TeamsOverlap(IList<PlateBox> bodies, IList<bool> ally, float gap = UnitBar.BodyGap)
        {
            int n = 0;
            for (int i = 0; i < bodies.Count; i++) if (ally[i])
                for (int j = 0; j < bodies.Count; j++) if (!ally[j] && bodies[i].Overlaps(UnitBar.Grow(bodies[j], gap))) n++;
            return n;
        }
        public static int BarsOnBars(IList<PlateBox> bars)
        {
            int n = 0;
            for (int i = 0; i < bars.Count; i++) for (int j = i + 1; j < bars.Count; j++) if (bars[i].Overlaps(bars[j])) n++;
            return n;
        }
        // A body (heroes and foes; not the Titan, whose legs the worm view crops by design) touches an edge of the safe area.
        // B9 (build 669): the bottom counts too. The whole body (head to feet) stays inside all four sides.
        // bottom: false in Titan fights, whose shipped worm view crops the team at the waist by design (owner: "the shipped close
        // camera"; candidate 2 flagged every hero there); the sides and top still count and the camera backs off for them.
        public static bool AtEdge(PlateBox body, float safeX0, float safeX1, float screenH, bool bottom = true) => body.X < safeX0 + 2 || body.X + body.W > safeX1 - 2 || body.Y < 2 || (bottom && body.Y + body.H > screenH - 2);
    }
}
