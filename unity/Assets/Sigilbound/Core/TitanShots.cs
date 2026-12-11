// The Titan's cinematic cameras (owner review of build 715, 2026-12-04: "one shot fills half the screen with the Titan's
// shoulder while the heroes are tiny and the arena edge shows; fewer, tighter angles that keep both the Titan and the heroes
// readable, never showing the arena's edge"). Until then each move had its own hand-placed eyes; the worst looked back from
// beside the Titan toward the team, out through the open side of the arena.
//
// The arena's edge: the sky wall (SkyColors.Arc*, the painted backdrop and its ridges) stands left, right and beyond the
// Titan, and is open behind the team (z below ArcBackZ). A view that looks out through that open side, or over the wall's
// painted top, shows the ground's far end and the bare sky; any view whose every ray ends on the ground inside the walls or on
// a wall shows only the scene. That is the edge rule (BackdropClear). The first pass (art/home-titan v1) used a distance rule
// instead (the frame's top within 55 m of the eye) and climbed until it held: steep, nearly top-down shots with the heroes
// small at the frame's edge. Shots now stay low and look toward the Titan with the sky wall behind it.
//
// Four shot kinds, each solved for the scene it frames:
//   Duel(side)  - low three-quarter from behind the team, off to one side: the heroes' backs in front, the whole Titan facing
//                 them. The establishing shot (arrival, the torrent's gather and second sweep, aftermaths).
//   Side(side)  - low and side-on to the line between team and Titan: both in profile (the knuckle-walk, the first sweep, the
//                 leap: its whole arc in one held shot).
//   Close       - in on the Titan from the team's side, its whole body with the nearest heroes at the frame's foot (the roar,
//                 the Earthsplitter's wind-up).
//   Over(hero)  - from behind one hero, low: that hero in front, the Titan whole over them (Bedrock Hammer's fists).
// For each the camera looks from a heading and elevation at the middle of the points it must show and backs off to the nearest
// distance that fits them all inside the frame (with margins). When the view is not clear of the edge, the heading turns
// toward straight behind the team (which faces the far wall) before the camera ever climbs. Positions are Unity world metres
// (Arena.ToUnity is the identity; the scenery is built at the origin).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public enum ShotKind { Duel, Side, Close, Over }

    // The Titan caldera's rock, as the scene builds it (Client/Scenery.Caldera) and the tests look at it. The crater wall stands
    // round the fight but is open behind the team; the side-on Titan shots look right past its ends, and it read as the world's
    // edge in every review up to v12. The far rim closes that gap: real rock, farther out than any camera of the fight goes.
    // Angles in degrees round Centre (0 = +x, 90 = +z, beyond the Titan).
    public static class CalderaRing
    {
        public static readonly V3 Centre = new V3(0, 0, 6);
        public const double WallFoot = 17, WallFrom = -15, WallTo = 195;
        public const double WallCrest = 19.5, RimFoot = 42, RimCrest = 46, RimFrom = 130, RimTo = 410, RimLow = 8.5, RimRise = 4;   // runs on behind the wall to 50 degrees either side, as far as the painted sky stands behind it; the "low" battle view on a wide phone stands 37 m out
        public const double CameraRoom = 3;   // every camera of the fight stays at least this far inside the rim
        public static double Radius(V3 p) => Math.Sqrt((p.X - Centre.X) * (p.X - Centre.X) + (p.Z - Centre.Z) * (p.Z - Centre.Z));

        // Does a ray from the eye meet rock before it leaves the caldera? Looked at level: what stands at the end of that heading.
        public static bool Rock(V3 eye, double dx, double dz) => Meets(eye, dx, dz, WallCrest, WallFrom, WallTo) || Meets(eye, dx, dz, RimFoot, RimFrom, RimTo);
        static bool Meets(V3 eye, double dx, double dz, double r, double from, double to)
        {
            double L = Math.Sqrt(dx * dx + dz * dz); if (L < 1e-9) return false; dx /= L; dz /= L;
            double ox = eye.X - Centre.X, oz = eye.Z - Centre.Z, b = ox * dx + oz * dz, c = ox * ox + oz * oz - r * r, disc = b * b - c;
            if (disc < 0) return false;
            foreach (var t in new[] { -b - Math.Sqrt(disc), -b + Math.Sqrt(disc) })   // the outer slope seen from outside, the inner face from inside
            {
                if (t <= 0) continue;
                double a = Math.Atan2(oz + dz * t, ox + dx * t) * 180 / Math.PI;
                foreach (var turn in new[] { -360.0, 0, 360 }) if (a + turn >= from && a + turn <= to) return true;
            }
            return false;
        }
        // the share of a view's width (its border columns included) that ends on rock
        public static double Backed(CamView v, double aspect, int columns = 41)
        {
            var f = v.Target - v.Eye; double L = Math.Sqrt(f.X * f.X + f.Z * f.Z); if (L < 1e-6) return 1;
            double fx = f.X / L, fz = f.Z / L, tx = Math.Tan(v.Fov * Math.PI / 360) * aspect * f.Length / L; int ok = 0;
            for (int i = 0; i < columns; i++) { double s = tx * (2.0 * i / (columns - 1) - 1); if (Rock(v.Eye, fx + fz * s, fz - fx * s)) ok++; }
            return ok / (double)columns;
        }
    }

    public static class TitanShots
    {
        public const double MarginX = 0.9, MarginTop = 0.86, MarginBottom = 0.9;   // NDC the points must stay inside
        public const double MaxElevation = 34, ElevationStep = 3, YawStep = 10, KeepClimb = 12, SideLens = 0.72;
        public const double BackMargin = 4, WallTop = 0.8;   // the open side counts this far inside ArcBackZ; the wall's solid share
        // the side walls show the scene only this far forward (v8 review: past it the painted ridges run out, so a side-on frame
        // showed bare flat ground to a hazy horizon and the cut end of the nearest ridge card, though every ray met a 'wall')
        public const double SideSolidZ = -15, RidgeX = 28, SideMinYaw = 50;
        static readonly double[] Narrow = { 1, 0.85, 0.7, 0.58 };
        // where on its arc (0 take-off, 1 landing) the leap shot checks its following aim against the edge rule (v8 checked five, v9 nineteen;
        // the aim between them looked past the ridges at 16:9 once side walls counted only where the ridges stand)
        public static readonly double[] LeapAimKs = Enumerable.Range(1, 39).Select(i => i / 40.0).ToArray();
        public static double FovFor(double aspect) => aspect < 0.75 ? 64 : 42;
        // Bedrock Hammer: the slam bends the Titan this share of its height toward its target (the side-on shot holds it);
        // Faultline Leap: the aim starts following the Titan up once it is this share of the apex off the ground.
        public const double SlamLean = 0.35, LeapFollowFrom = 0.4;
        // the leap's landing look (v8 review: after touchdown the aim went back to the take-off scene's middle, so the landed
        // Titan sat wholly in the left half of the frame): the Titan at its landing spot and the heroes it fell among. The
        // ground aim eases from the take-off look to this one along the arc, and the shot holds it through the quake.
        public static V3 LandLook(V3 team, double height, IList<V3> heroes)
        {
            var pts = TitanPoints(team, height); foreach (var h in heroes) pts.AddRange(HeroPoints(h));
            return Mid(pts);
        }
        // The leap's aim at arc progress k with the Titan at p: the ground look eases from the take-off look to the landing look,
        // and follows the Titan up once it is LeapFollowFrom of the apex high (BattleController.FaultlineLeap plays exactly this).
        public static V3 LeapAim(V3 look0, V3 land, V3 p, double groundY, double height, double apex, double k)
        {
            double f = Math.Max(0, Math.Min(1, (p.Y - groundY) / (apex * LeapFollowFrom)));
            var b = look0 + (land - look0) * k; var up = p + new V3(0, AimUp(height), 0);
            return b + (up - b) * f;
        }
        public static V3 LeapArc(V3 from, V3 to, double apex, double k) => from + (to - from) * k + new V3(0, 4 * apex * k * (1 - k), 0);
        // the aims the leap's eye must keep inside the arena, for a candidate take-off look
        public static Func<V3, IList<V3>> LeapAims(V3 from, V3 to, double height, double apex, IList<V3> heroes)
        {
            var land = LandLook(to, height, heroes);
            return look0 => LeapAimKs.Select(k => LeapAim(look0, land, LeapArc(from, to, apex, k), from.Y, height, apex, k)).Append(land).ToList();
        }
        // The lens that fits the landed Titan and every hero from the leap's fixed eye (v11 review: only 2 of the 4 heroes showed
        // at the landing), never narrower than the shot's own, at most LandFovMax.
        public const double LandFovMax = 62, LandShove = 1.4;
        public static double LandFov(V3 eye, V3 land, V3 team, double height, IList<V3> heroes, double aspect, double fov0)
        {
            // the heroes where the landing's shove leaves them (BattleController: Shove(team, LandShove) pushes each away from the impact)
            var pts = TitanPoints(team, height);
            foreach (var h in heroes) { var d = new V3(h.X - team.X, 0, h.Z - team.Z); var o = d.Length > 1e-6 ? d * (LandShove / d.Length) : new V3(0, 0, 0); pts.AddRange(HeroPoints(h + o)); }
            if (Fits(eye, land, fov0, aspect, pts)) return fov0;
            double lo = fov0, hi = LandFovMax; if (!Fits(eye, land, hi, aspect, pts)) return hi;
            for (int i = 0; i < 24; i++) { double m = (lo + hi) / 2; if (Fits(eye, land, m, aspect, pts)) hi = m; else lo = m; }
            return hi;
        }
        // the hop home's aim rises with the Titan (v11 review: the hop's peak cut its head and fists), this share of the hop height
        public const double HopFollow = 0.6;   // HopUp (the hop height) is defined above
        // the rise's slow motion (v8: 0.4 held about 50 frames on the Titan alone against the sky)
        public const double LeapRiseSpeed = 0.6;
        // The Faultline Leap's fit: the landing in the team and the take-off, with room round each for the real body (TitanPoints
        // is a slim stand-in, shoulders 1.4 m out; the landing sprawl is about twice that: build 4a16eca6 showed it off the frame's
        // edge). LeapRoomHalf of its height each way across and along the leap.
        public const double LeapRoomHalf = 0.2, HopUp = 3;
        public static List<V3> LeapRoom(V3 from, V3 to, double height)
        {
            var d = to - from; d = new V3(d.X, 0, d.Z); d = d.Length < 0.1 ? new V3(0, 0, -1) : d.Normalized;
            var p = new V3(0, 1, 0).Cross(d).Normalized; double r = height * LeapRoomHalf;
            var l = new List<V3>();
            foreach (var c in new[] { from, to }) { l.Add(c); l.Add(c + p * r); l.Add(c - p * r); l.Add(c + d * r); l.Add(c - d * r); }
            l.Add((from + to) * 0.5 + new V3(0, HopUp, 0));   // the hop home (TitanHopHome) under the same held shot
            return l;
        }

        // Heading (degrees round from straight behind the team, toward +side) and starting elevation per kind.
        static (double yaw, double elev) Pose(ShotKind k) => k switch
        {
            ShotKind.Duel => (32, 12), ShotKind.Side => (90, 10), ShotKind.Close => (22, 9), _ => (18, 12),
        };

        // The Titan's points that every shot keeps in frame: feet, horn tips (TitanSpec.HornTop), and its real bulk: shoulders and
        // arms BodyWide of its height out each side, BodyDeep front and back (v3 used 1.4 m and 1.2 m, about half the real body: the
        // landing sprawl and the slam spilled off the frame, build 4a16eca6).
        // Calibrated from the Titan's real bounds logged by the cine tour (build e83baeed: 8.7 m wide, 8.9 m tall, about 6 m deep,
        // 11 m with the fists up, for a 6.24 m head height): BodyTop, BodyWide and BodyDeep are shares of that height.
        public const double BodyTop = 1.35, BodyWide = 0.65, BodyDeep = 0.6, FistsUp = 1.75;   // BodyDeep: the model sits up to 1.4 m forward of its feet point (landing crouch, build 69d6019b)
        public static List<V3> TitanPoints(V3 feet, double height)
        {
            double horns = height * BodyTop, w = height * BodyWide, d = height * BodyDeep;
            return new List<V3>
            {
                feet, feet + new V3(0, horns, 0), feet + new V3(w, height * 0.8, 0), feet + new V3(-w, height * 0.8, 0),
                feet + new V3(0, height * 0.8, w), feet + new V3(0, height * 0.8, -w),
                feet + new V3(0, height * 0.45, d), feet + new V3(0, height * 0.45, -d),
            };
        }
        // Bedrock Hammer's fists above its horns at the top of the wind-up
        // where the leap's following aim points on the flying Titan: the middle of its real body
        public static double AimUp(double height) => height * BodyTop * 0.5;
        public static V3 FistsTop(V3 feet, double height) => feet + new V3(0, height * (FistsUp - BodyTop), 0);
        public static List<V3> HeroPoints(V3 feet) => new List<V3> { feet + new V3(0, 0.05, 0), feet + new V3(0, 2.2, 0), feet + new V3(0.45, 1.1, 0), feet + new V3(-0.45, 1.1, 0) };

        // Solves one shot. titan: its feet and height; heroes: the heroes' feet (all of them for Duel/Side/Close, the one in
        // front for Over); side: +1 or -1 (which flank); aspect: width / height; also: more Titan positions the shot must hold
        // (the leap's landing); aims: other points the camera will turn to look at from the same eye (the leap follows the Titan
        // up), each of which must also pass the edge rule.
        public static CamView Solve(ShotKind kind, V3 titan, double height, IList<V3> heroes, double aspect, int side = 1, IList<V3> also = null, IList<V3> aims = null, double lens = 0, Func<V3, IList<V3>> aimsOf = null)
        {
            var pts = TitanPoints(titan, height);
            if (also != null) foreach (var a in also) pts.AddRange(TitanPoints(a, height));
            var team = heroes.Count > 0 ? Centre(heroes) : titan + new V3(0, 0, -8);
            if (kind == ShotKind.Close)
            {
                // the nearest heroes to the Titan, at the frame's foot
                foreach (var h in heroes.OrderBy(h => Flat(h - titan).Length).Take(2)) pts.AddRange(HeroPoints(h));
            }
            else foreach (var h in heroes) pts.AddRange(HeroPoints(h));
            var axis = Flat(titan - team); axis = axis.Length < 0.1 ? new V3(0, 0, 1) : axis.Normalized;   // team -> Titan
            var perp = new V3(0, 1, 0).Cross(axis).Normalized;
            var (yaw0, elev0) = Pose(kind);
            // side-on shots use a longer lens from further back: a narrower frame keeps its top corners off the open side behind
            // the team (near the team a 42-degree side-on frame always reached it and turned toward behind the team)
            double fov0 = FovFor(aspect) * (lens > 0 ? lens : kind == ShotKind.Side ? SideLens : 1), fov = fov0;
            var target = Mid(pts);
            CamView best = default; bool ok = false;
            // keep the shot's heading and climb a little first (KeepClimb degrees: a side-on shot near the team only needs to look
            // down a bit more), then turn toward straight behind the team, climbing only when that is not enough. v2-v4 turned
            // first, and the hammer's side-on slam became a shot from behind the team with the Titan bending into it.
            var tries = new List<(double yaw, double e)>();
            for (double e = elev0; e <= elev0 + KeepClimb + 1e-6 && e <= MaxElevation; e += ElevationStep) tries.Add((yaw0, e));
            for (double e = elev0; e <= MaxElevation; e += ElevationStep)
                for (double yw = yaw0 - YawStep; yw >= -1e-6; yw -= YawStep) tries.Add((yw, e));
            // lenses: the shot's own first, then narrower (Narrow) before giving up its heading: since the side walls count only
            // where the ridges stand (SideSolidZ), a side-on frame must face a little toward the far wall, and a narrower frame
            // lets it do that while staying side-on (a Side shot turns no nearer behind the team than SideMinYaw)
            // the last pass: the shot's own lens turning as far as it must (the old search)
            double yawFloor = kind == ShotKind.Side ? SideMinYaw : -1;
            var passes = Narrow.Select(k => (k, floor: yawFloor)).Concat(new[] { (k: 1.0, floor: -1.0) });
            foreach (var (k, floor) in passes)
            foreach (var (yaw, e) in tries)
                {
                    if (yaw < floor - 1e-6) continue;
                    fov = fov0 * k;
                    double y = yaw * Math.PI / 180, el = e * Math.PI / 180;
                    // horizontal heading from the scene to the camera: behind the team (-axis), turned toward side
                    var h = (axis * -Math.Cos(y) + perp * (side * Math.Sin(y))).Normalized;
                    var dir = (h * Math.Cos(el) + new V3(0, Math.Sin(el), 0)).Normalized;   // from the target out to the eye
                    double lo = 1, hi = 200;
                    if (!Fits(target + dir * hi, target, fov, aspect, pts)) continue;
                    for (int i = 0; i < 30; i++) { double m = (lo + hi) / 2; if (Fits(target + dir * m, target, fov, aspect, pts)) hi = m; else lo = m; }
                    var v = new CamView { Eye = target + dir * hi, Target = target, Fov = fov };
                    if (!ok) { best = v; ok = true; }
                    var check = aims ?? aimsOf?.Invoke(target);
                    if (BackdropClear(v, aspect) && (check == null || check.All(a => BackdropClear(new CamView { Eye = v.Eye, Target = a, Fov = fov }, aspect)))) return v;
                }
            return ok ? best : new CamView { Eye = target + new V3(0, 12, -30), Target = target, Fov = fov };
        }

        // The edge rule: every ray along the frame's border ends on the ground inside the walls, on the sky wall (left, right or
        // beyond the Titan) or in the sky above it, never out through the open side behind the team.
        public static bool BackdropClear(CamView v, double aspect) => EdgeRays(v, aspect) == 0;
        public static bool EdgeClear(CamView v, double aspect) => BackdropClear(v, aspect);

        // How many of the border rays leave the arena (0 = clear).
        public static int EdgeRays(CamView v, double aspect)
        {
            var f = (v.Target - v.Eye).Normalized;
            var r = f.Cross(new V3(0, 1, 0)); r = r.Length < 1e-6 ? new V3(1, 0, 0) : r.Normalized;
            var u = r.Cross(f).Normalized;
            double ty = Math.Tan(v.Fov * Math.PI / 360), tx = ty * aspect;
            int bad = 0;
            for (int i = 0; i <= 8; i++)
            {
                double s = -1 + i / 4.0;                      // along the top edge, and down both sides
                if (!Ends(v.Eye, f + r * (s * tx) + u * ty)) bad++;
                if (i % 2 == 0 && !Ends(v.Eye, f + r * (-tx) + u * (ty * (1 - (i / 8.0) * 2)))) bad++;
                if (i % 2 == 0 && !Ends(v.Eye, f + r * tx + u * (ty * (1 - (i / 8.0) * 2)))) bad++;
            }
            return bad;
        }

        // Follows one ray to the first thing it meets: the ground inside the walls, a side or far wall, or up past the wall's painted
        // top into the sky dome (all fine: the wall fades into a dome and clear colour of the same sky, L062), or out through the
        // open side behind the team (the edge: the ground's far end and the bare sky beyond it).
        public static bool Ends(V3 eye, V3 d)
        {
            double halfW = SkyColors.ArcHalfW, farZ = SkyColors.ArcZ, backZ = SkyColors.ArcBackZ + BackMargin;
            double top = SkyColors.ArcY0 + SkyColors.ArcHeight * WallTop;
            double best = double.MaxValue; int what = 0;   // 1 ground, 2 wall, 3 open back, 4 over the top, 5 a side wall short of the ridges
            void Hit(double t, int w) { if (t > 1e-6 && t < best) { best = t; what = w; } }
            if (d.Y < 0) Hit(-eye.Y / d.Y, 1); else if (d.Y > 0) Hit((top - eye.Y) / d.Y, 4);
            if (d.X > 0) Hit((halfW - eye.X) / d.X, 2); else if (d.X < 0) Hit((-halfW - eye.X) / d.X, 2);
            if (d.Z > 0) Hit((farZ - eye.Z) / d.Z, 2); else if (d.Z < 0) Hit((backZ - eye.Z) / d.Z, 3);
            if (what == 3) return false;
            // where the ray ends: a side wall, or the ground out beside the ridges, behind SideSolidZ is the arena's edge too
            var p = eye + d * best;
            if (what == 2 && Math.Abs(p.X) > halfW - 1e-6 && p.Z < SideSolidZ) return false;
            if (what == 1 && Math.Abs(p.X) > RidgeX && p.Z < SideSolidZ) return false;
            return true;
        }

        public static double TopPitch(CamView v) => BattleLayout.PitchOf(v.Eye, v.Target) + v.Fov / 2;

        // How far an eye is from the Titan's body standing (or in the air) with its feet here: a box half its height wide each
        // way round its feet (its arms out at the landing and the slam; the slim stand-in box of v1 missed the landing pose),
        // up to the horn tips. Stage 15's art gate (2026-12-04) found the old Faultline Leap camera inside its arm on Gale days;
        // every move's camera path keeps TitanClear outside this box (HomeCineTests walks each move's path, for every hero it
        // can target). The shots never read the element.
        public const double BodyHalf = 0.6;
        public static double BodyGap(V3 eye, V3 feet, double height)
        {
            double half = height * BodyHalf, top = feet.Y + height * 1.18;
            double dx = Math.Max(0, Math.Abs(eye.X - feet.X) - half), dz = Math.Max(0, Math.Abs(eye.Z - feet.Z) - half);
            double dy = eye.Y > top ? eye.Y - top : eye.Y < feet.Y ? feet.Y - eye.Y : 0;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public static bool Fits(V3 eye, V3 target, double fov, double aspect, IEnumerable<V3> pts)
        {
            foreach (var p in pts)
            {
                var q = BattleLayout.ProjectTo(eye, target, fov, aspect, p);
                if (q == null || Math.Abs(q.Value.x) > MarginX || q.Value.y > MarginTop || q.Value.y < -MarginBottom) return false;
            }
            return true;
        }
        // Share of the screen height a set of points spans in this view (how big a figure reads).
        public static double ScreenHeight(CamView v, double aspect, IEnumerable<V3> pts)
        {
            double lo = 9, hi = -9;
            foreach (var p in pts) { var q = BattleLayout.ProjectTo(v.Eye, v.Target, v.Fov, aspect, p); if (q == null) continue; lo = Math.Min(lo, q.Value.y); hi = Math.Max(hi, q.Value.y); }
            return hi > lo ? (hi - lo) / 2 : 0;
        }

        static V3 Flat(V3 v) => new V3(v.X, 0, v.Z);
        static V3 Centre(IList<V3> ps) { var s = new V3(0, 0, 0); foreach (var p in ps) s = s + p; return s * (1.0 / ps.Count); }
        static V3 Mid(IList<V3> ps)
        {
            double x0 = ps.Min(p => p.X), x1 = ps.Max(p => p.X), y0 = ps.Min(p => p.Y), y1 = ps.Max(p => p.Y), z0 = ps.Min(p => p.Z), z1 = ps.Max(p => p.Z);
            return new V3((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
        }
    }
}
