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
        public const double PortraitSpacing = 1.3, PortraitStagger = 1.8;   // deep enough that a front-rank bar sits under the back rank's feet, not among its bodies (candidate 3)
        public static (V3 pos, double yaw)[] Slots(IList<LineUnit> units, bool ally, V3 centre, bool portrait)
        {
            if (portrait) return PortraitSlots(units, ally, centre);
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

        static (V3 pos, double yaw)[] PortraitSlots(IList<LineUnit> units, bool ally, V3 centre)
        {
            int n = units.Count; var res = new (V3, double)[n];
            double sign = ally ? -1 : 1, face = FaceYaw(ally);
            var xs = new double[n]; double x = 0;
            for (int k = 1; k < n; k++) { x += PortraitSpacing * (units[k - 1].Width + units[k].Width) / 2; xs[k] = x; }
            double mid = x / 2;
            for (int k = 0; k < n; k++)
            {
                var u = units[k];
                double fwd = (u.Ranged ? 0 : MeleeForward) + (u.Boss ? BossForward : 0) + (k % 2 == 0 ? PortraitStagger / 2 : -PortraitStagger / 2);
                res[k] = (centre + Axis * (sign * (Lane / 2 - fwd)) + Perp * (xs[k] - mid), u.Boss && !ally ? face - BossTurn : face);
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
        public const double PortraitYaw = -(90 - LineOff), PortraitPitch = 46, PortraitFov = 46, PortraitYLo = -0.9, PortraitYHi = 0.72, PortraitFitX = 0.9;
        // C3 (battle-scenes review 2026-12-18): a boss fight's frame is set by the boss's crown plate at the top and the front
        // allies' feet at the bottom, so the far regular foes measured 17.9-18.3% in real builds against the 18% landscape
        // rule (passing or failing by the idle pose). Landscape boss fights look through a longer lens (22): the far row loses
        // less to perspective; ordinary fights keep the approved 31 / 30. The pitch stays a little steeper (32): the first try,
        // 28 / 24, packed the rows so the front ally's head reached the boss's feet and her bar slid 24% of the width sideways
        // beside a foe (proof run 50338760254); 32 keeps at least main's head room under the boss. Portrait is unchanged.
        public const double BossPitch = 32, BossFov = 22;
        public static (double yaw, double pitch, double fov, double y0, double y1) CameraFor(double aspect, bool boss = false) =>
            aspect < 1 ? (PortraitYaw, PortraitPitch, PortraitFov, PortraitYLo, PortraitYHi)
            : boss ? (CamYaw, BossPitch, BossFov, FitYLo, FitYHi) : (CamYaw, CamPitch, CamFov, FitYLo, FitYHi);

        // The battle camera for these allies and every wave of foes (each wave stands where the first did). A fight with a
        // boss in any wave keeps the boss framing for all its waves (no camera jump between waves).
        // bossCamera: force the boss framing on or off (tests: main's camera for a boss fight); null = from the waves.
        public static CamView View(IList<LineUnit> allies, IList<IList<LineUnit>> waves, double aspect, bool? bossCamera = null)
        {
            bool boss = false;
            foreach (var w in waves) foreach (var u in w) boss |= u.Boss;
            if (bossCamera.HasValue) boss = bossCamera.Value;
            var c = CameraFor(aspect, boss);
            var pts = new List<V3>();
            bool portrait = aspect < 1;
            var a = Slots(allies, true, Centre, portrait);
            for (int i = 0; i < a.Length; i++) FramePoints(pts, a[i].pos, HeroH, FrameHalfW * allies[i].Width, false, c.yaw, portrait ? 0 : FootDepth);
            foreach (var w in waves)
            {
                var s = Slots(w, false, Centre, portrait);
                for (int i = 0; i < s.Length; i++) FramePoints(pts, s[i].pos, HeroH * (w[i].Boss ? BattleLayout.BossWidth : 1), FrameHalfW * w[i].Width, w[i].Boss, c.yaw, portrait ? 0 : FootDepth);
            }
            double fx = portrait ? PortraitFitX : FitX;
            return Fit(pts, c.yaw, c.pitch, c.fov, Math.Max(0.2, aspect), -fx, fx, c.y0, c.y1);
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

        // Places every bar over its own head (battle-gates-margin: SBLAYOUT barFromOwner read 10.9% and 15.6% on the 4:3 boss
        // shot, gate 8%: the old cost made sideways cheaper than up, and the first bar placed took the spot the next one
        // needed, so that one slid far). Bars go highest first; each takes
        //   1. the lowest clear spot straight above its head, nudged sideways at most NudgeK of the width: blocked, it stacks
        //      UP over its neighbour's bar (up to MaxLift units, never down onto its own head);
        //   2. if nothing there is clear, a clear spot at most `budget` sideways, the one leaving the most room for the bars
        //      not placed yet (least overlap with their first choices), then nearest the head, then lowest;
        //   3. if nothing is clear at all, the spot in reach covering the least of any body and bar (counted, as before).
        // The budget starts at the nudge and grows (Budgets) until every bar is clear, so two bars that must share a gap each
        // move part of the way instead of one moving all of it. A spot is clear on no body the bar may not cover (with
        // BodyGap) and no placed bar (Gap, BossGap round a big bar), inside [minX, maxX] and under hudBottom (a first choice
        // already above hudBottom may keep its own height). blocks(bar, body): whether that body is an obstacle for that bar
        // (a unit's own body never is; in a Titan fight the Titan's body behind the team is not one for the heroes' bars).
        // big: a boss or Titan bar. Returns the bars that found no free spot, on a body and on another bar.
        public const float NudgeK = 0.025f;   // sideways nudge in step 1, a share of the width (16 units on 4:3, 26 on a phone)
        public const float MaxLift = 160f;    // how far up a bar may stack above its first choice (units)
        static readonly float[] Budgets = { 0.035f, 0.045f, 0.05f, 0.055f, 0.06f, 0.065f, 0.075f, 0.09f, 0.12f, 1f };
        const float StepY = 4f, StepX = 2f, Reach = 300f;
        static readonly float[] Centre = { 1f }, Sides = { -1f, 1f };
        // The last call's inputs and result: OnGUI lays the bars out for each event of a frame with the same inputs.
        static List<PlateBox> _lastIn = new List<PlateBox>(), _lastBodies = new List<PlateBox>(), _lastOut = new List<PlateBox>();
        static List<bool> _lastBig = new List<bool>(), _lastMoving = new List<bool>(); static object _lastBlocks; static float _lastHud, _lastMin, _lastMax;
        static (int, int) _lastRes;

        // moving (optional): units away from their spots (a lunge, a knockback). Proof 50407980811 (10-6-late at 2340x1080):
        // Vex's bar slid 8.9% aside because a foe lunging past filled the spot over her head. A moving unit's body is no
        // obstacle for a standing unit's bar, and the standing units' bars are solved first, on their own, so a passing unit
        // never pushes a bar off its owner; the moving unit's own bar then follows its live head (see Solve; the layout rules
        // skip moving units too).
        public static (int onBody, int onBar) Resolve(List<PlateBox> bars, IList<PlateBox> bodies, Func<int, int, bool> blocks, IList<bool> big,
                                                      float hudBottom, float minX, float maxX, IList<bool> moving = null)
        {
            if (Same(bars, bodies, blocks, big, hudBottom, minX, maxX, moving))
            {
                for (int i = 0; i < bars.Count; i++) bars[i] = _lastOut[i];
                return _lastRes;
            }
            var eff = blocks;
            if (moving != null && moving.Any(m => m)) eff = (i, j) => blocks(i, j) && !(j < moving.Count && moving[j] && !(i < moving.Count && moving[i]));
            var res = Solve(bars, bodies, eff, big, hudBottom, minX, maxX, moving);
            _lastOut.Clear(); _lastOut.AddRange(bars); _lastRes = res;
            return res;
        }

        static bool Same(List<PlateBox> bars, IList<PlateBox> bodies, Func<int, int, bool> blocks, IList<bool> big, float hudBottom, float minX, float maxX, IList<bool> moving)
        {
            bool same = ReferenceEquals(blocks, _lastBlocks) && hudBottom == _lastHud && minX == _lastMin && maxX == _lastMax
                        && bars.Count == _lastIn.Count && bodies.Count == _lastBodies.Count && (big?.Count ?? 0) == _lastBig.Count && _lastOut.Count == bars.Count;
            for (int i = 0; same && i < bars.Count; i++) same = Eq(bars[i], _lastIn[i]);
            for (int i = 0; same && i < bodies.Count; i++) same = Eq(bodies[i], _lastBodies[i]);
            for (int i = 0; same && big != null && i < big.Count; i++) same = big[i] == _lastBig[i];
            same = same && (moving?.Count ?? 0) == _lastMoving.Count;
            for (int i = 0; same && moving != null && i < moving.Count; i++) same = moving[i] == _lastMoving[i];
            if (same) return true;
            _lastMoving.Clear(); if (moving != null) _lastMoving.AddRange(moving);
            _lastBlocks = blocks; _lastHud = hudBottom; _lastMin = minX; _lastMax = maxX; _lastOut.Clear();
            _lastIn.Clear(); _lastIn.AddRange(bars); _lastBodies.Clear(); _lastBodies.AddRange(bodies); _lastBig.Clear(); if (big != null) _lastBig.AddRange(big);
            return false;
        }
        static bool Eq(PlateBox a, PlateBox b) => a.X == b.X && a.Y == b.Y && a.W == b.W && a.H == b.H;

        // Proof 50448214375 (boss-heal-staged, barFromOwner 8.4% for a standing Hask): an ally lunging in among the foes had
        // no clear spot for its own bar, so the sideways budget grew for every bar, and each larger budget's first pass (no
        // yielding yet) let the boss's crown plate stack slide the whole new budget. So the standing bars are solved first, on
        // their own, as if no one were moving; then each moving unit's bar is placed with the standing ones fixed, straight
        // over its live head and stacked up over the standing bars (a standing body is no obstacle for it: the rules skip
        // moving units, and keeping clear of the bodies it passes sent a lunging boss's bar 23% away from him).
        static (int onBody, int onBar) Solve(List<PlateBox> bars, IList<PlateBox> bodies, Func<int, int, bool> blocks, IList<bool> big,
                                             float hudBottom, float minX, float maxX, IList<bool> moving = null)
        {
            bool Mv(int i) => moving != null && i < moving.Count && moving[i];
            if (moving == null || !Enumerable.Range(0, bars.Count).Any(Mv) || bodies.Count != bars.Count)
                return SolveFrom(bars, bodies, blocks, big, hudBottom, minX, maxX, null, null);
            var st = Enumerable.Range(0, bars.Count).Where(i => !Mv(i)).ToList();
            var sb = st.Select(i => bars[i]).ToList();
            var res = SolveFrom(sb, st.Select(i => bodies[i]).ToList(), (a, b) => blocks(st[a], st[b]),
                                big == null ? null : st.Select(i => i < big.Count && big[i]).ToList(), hudBottom, minX, maxX, null, null);
            for (int k = 0; k < st.Count; k++) bars[st[k]] = sb[k];
            var more = SolveFrom(bars, bodies, (i, j) => blocks(i, j) && !(Mv(i) && !Mv(j)), big, hudBottom, minX, maxX, moving, new HashSet<int>(st), MovingReachK);
            return (res.onBody + more.onBody, res.onBar + more.onBar);
        }

        // How far aside a moving unit's bar may go (a share of the width): with no clear spot that near, it takes the spot there
        // covering the least of the standing bars, so it stays with its unit (a lunging boss's plate stack slid 18% without it,
        // the HUD floor leaving it no room to stack up over the bars it passed).
        public const float MovingReachK = 0.06f;

        // The budget search over `bars`, sideways at most maxK of the width; the `fixedBars` keep their spots (placed first, as
        // obstacles for the rest).
        static (int onBody, int onBar) SolveFrom(List<PlateBox> bars, IList<PlateBox> bodies, Func<int, int, bool> blocks, IList<bool> big,
                                                 float hudBottom, float minX, float maxX, IList<bool> moving, HashSet<int> fixedBars, float maxK = 1f)
        {
            var first = new List<PlateBox>(bars);
            bool Mv(int i) => moving != null && i < moving.Count && moving[i];
            var order = Enumerable.Range(0, bars.Count).OrderBy(i => fixedBars != null && fixedBars.Contains(i) ? 0 : 1).ThenBy(i => Mv(i) ? 1 : 0).ThenBy(i => bars[i].Y).ToList();
            float width = Math.Max(1f, maxX - minX);
            var trial = new List<PlateBox>(first);
            var yielding = new HashSet<int>();
            foreach (float k in Budgets)
            {
                if (k > maxK) break;
                float budget = Math.Min(Reach, k * width);
                yielding.Clear();
                for (int t = 0; t < (k < 1f ? 3 : 1); t++)
                {
                    for (int i = 0; i < bars.Count; i++) trial[i] = first[i];
                    int stuck = Place(trial, first, order, bodies, blocks, big, hudBottom, minX, maxX, budget, yielding, false, null, fixedBars);
                    if (stuck < 0)
                    {
                        for (int i = 0; i < bars.Count; i++) bars[i] = trial[i];
                        return (0, 0);
                    }
                    // The bars placed before the stuck one near its reach make room for it next time (they leave its first
                    // choice clear, within the same budget), so a shared gap is split instead of taken by whoever went first.
                    var f = first[stuck]; int before = yielding.Count;
                    var band = new PlateBox(f.X - budget - BossGap, f.Y - MaxLift - BossGap, f.W + 2 * budget + 2 * BossGap, f.H + MaxLift + 2 * BossGap);
                    foreach (int j in order) { if (j == stuck) break; if ((fixedBars == null || !fixedBars.Contains(j)) && trial[j].Overlaps(band)) yielding.Add(j); }
                    if (yielding.Count == before) break;
                }
            }
            // Nowhere clear for some bar even with the whole reach: those take the spot covering the least, counted.
            int onBody = 0, onBar = 0;
            for (int i = 0; i < bars.Count; i++) trial[i] = first[i];
            yielding.Clear();
            Place(trial, first, order, bodies, blocks, big, hudBottom, minX, maxX, Math.Min(Reach, maxK * width), yielding, true, (ob, oo) => { onBody += ob; onBar += oo; }, fixedBars);
            for (int i = 0; i < bars.Count; i++) bars[i] = trial[i];
            return (onBody, onBar);
        }

        // One greedy pass with a sideways budget. Returns the first bar with no clear spot (-1: all clear) unless `settle`,
        // which places such a bar on the least-covering spot and reports it through `count`. A `yielding` bar skips step 1
        // when its spot there would cover a later bar's first choice.
        static int Place(List<PlateBox> bars, IList<PlateBox> first, List<int> order, IList<PlateBox> bodies, Func<int, int, bool> blocks,
                         IList<bool> big, float hudBottom, float minX, float maxX, float budget, HashSet<int> yielding, bool settle, Action<int, int> count = null, HashSet<int> fixedBars = null)
        {
            var placed = new List<(PlateBox b, bool big)>();
            var done = new bool[bars.Count];
            float nudge = NudgeK * Math.Max(1f, maxX - minX);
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
            double Crowd(PlateBox c, int self)   // overlap with the first choices of the bars still to place
            {
                double a = 0;
                for (int j = 0; j < first.Count; j++) if (j != self && !done[j]) a += PlateLayout.OverlapArea(c, Grow(first[j], Gap));
                return a;
            }
            foreach (int i in order)
            {
                var b0 = bars[i]; bool isBig = big != null && i < big.Count && big[i];
                if (fixedBars != null && fixedBars.Contains(i)) { placed.Add((b0, isBig)); done[i] = true; continue; }   // a standing bar already solved
                // A bar already above the HUD floor (a boss's crown plate under a low HUD) may still move sideways at its own
                // height: every candidate used to be skipped, so it stayed on the head below it (candidate 3, Hask on Corvan).
                float floor = Math.Min(hudBottom, b0.Y);
                float x0 = Math.Max(minX, Math.Min(maxX - b0.W, b0.X));
                float lo = Math.Max(minX, x0 - budget), hi = Math.Min(maxX - b0.W, x0 + budget);
                var rows = new List<float>();
                for (float up = 0; up <= MaxLift; up += StepY) { float y = b0.Y - up; if (y < floor) { rows.Add(floor); break; } rows.Add(y); }
                PlateBox pick = b0; bool found = false;
                // 1. straight above the head, a small nudge at most: the lowest clear row, then the smallest nudge.
                foreach (float y in rows)
                {
                    for (float dx = 0; dx <= nudge && !found; dx += StepX)
                        foreach (float sx in dx == 0 ? Centre : Sides)
                        {
                            float x = x0 + sx * dx;
                            if (x < minX || x + b0.W > maxX) continue;
                            var c = new PlateBox(x, y, b0.W, b0.H);
                            if (!OnBody(c, i) && !OnBar(c, isBig) && (!yielding.Contains(i) || Crowd(c, i) < 0.5)) { pick = c; found = true; break; }
                        }
                    if (found) break;
                }
                // 2. within the budget: most room left for the others, then nearest the head, then lowest.
                if (!found)
                {
                    double bestCrowd = double.MaxValue; float bestDx = float.MaxValue, step = Math.Max(StepX, budget / 24f);
                    for (int r = 0; r < rows.Count; r += 2)
                        for (float x = lo; x <= hi; x += step)
                        {
                            var c = new PlateBox(x, rows[r], b0.W, b0.H);
                            if (OnBody(c, i) || OnBar(c, isBig)) continue;
                            double crowd = Crowd(c, i); float dx = Math.Abs(x - x0);
                            if (crowd < bestCrowd - 0.5 || (crowd < bestCrowd + 0.5 && dx < bestDx)) { bestCrowd = crowd; bestDx = dx; pick = c; found = true; }
                        }
                }
                if (!found)
                {
                    if (!settle) return i;
                    // 3. nowhere clear: the spot in reach that covers the least of any body and bar, and it is counted.
                    double least = double.MaxValue;
                    foreach (float y in rows)
                        for (float x = lo; x <= hi; x += 10f)
                        {
                            var c = new PlateBox(x, y, b0.W, b0.H);
                            double area = 0;
                            for (int j = 0; j < bodies.Count; j++) if (j != i && blocks(i, j)) area += PlateLayout.OverlapArea(c, bodies[j]);
                            foreach (var p in placed) area += PlateLayout.OverlapArea(c, p.b) * 2;
                            if (area < least) { least = area; pick = c; }
                        }
                    count?.Invoke(OnBody(pick, i) ? 1 : 0, OnBar(pick, false) ? 1 : 0);
                }
                placed.Add((pick, isBig)); done[i] = true;
                bars[i] = pick;
            }
            return -1;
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
        // C3 review (proof run 50338760254): the boss camera left no room between the front ally's head and the boss's feet,
        // so UnitBar.Resolve slid her bar ~24% of the width sideways, beside a foe, and every rule still read ok. BarFromOwner:
        // the largest horizontal distance from a bar's centre to its own unit's head, as a share of the screen width (units
        // at their spots). Main's frames (build 1894) read up to ~6% (the boss bar, wider and pushed off Corvan's head), the
        // rest 1-3%; a 104-unit bar still spans its owner's head within about 5-7% on a landscape phone. BROKEN over
        // BarFromOwnerMax where counted (landscape, not the Titan's worm view).
        public const double BarFromOwnerMax = 0.08;
        public double BarFromOwner; public bool CountBarFromOwner; public string FarBar;
        public bool Rules => BarOnBody == 0 && BarOnBar == 0 && AtEdge == 0 && Orphans == 0 && NumbersOnBars == 0 && (!CountBarFromOwner || BarFromOwner <= BarFromOwnerMax) && MinHero >= (MinHeroLimit > 0 ? MinHeroLimit : MinHeroRule);
        public string Line => $"bars={Units} barOnBody={BarOnBody} barOnBar={BarOnBar} atEdge={AtEdge} orphans={Orphans} numbersOnBars={NumbersOnBars} " +
                              $"minHero={MinHero * 100:0}% minAlly={MinAlly * 100:0}% minFoe={MinFoe * 100:0}% barFromOwner={BarFromOwner * 100:0.0}%{(string.IsNullOrEmpty(FarBar) ? "" : "(" + FarBar + ")")} {(CountHud ? (HudShown ? "hud=on " : "hud=off ") : "")}{(CountHud && !HudShown ? (Rules ? "cinematic" : "cinematic-unchecked") : Ok ? "ok" : "BROKEN")}{(string.IsNullOrEmpty(Detail) ? "" : " [" + Detail + "]")}{(string.IsNullOrEmpty(Smallest) ? "" : " smallest=" + Smallest)}";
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
        // The largest horizontal distance from a bar's centre to its owner's head (headX, units), as a share of width; the bar
        // is drawn from UnitBar.Above, whose first choice sits BadgeS/2 right of the head. count(i): whether bar i counts.
        public static (double frac, int index) BarFromOwner(IList<PlateBox> bars, IList<float> headX, float width, Func<int, bool> count = null)
        {
            double worst = 0; int at = -1;
            for (int i = 0; i < bars.Count && i < headX.Count; i++)
            {
                if (count != null && !count(i)) continue;
                double d = Math.Abs(bars[i].X + bars[i].W / 2 - UnitBar.BadgeS / 2 - headX[i]) / Math.Max(1f, width);
                if (d > worst) { worst = d; at = i; }
            }
            return (worst, at);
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
