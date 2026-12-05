// The Titan's cinematic cameras (owner review of build 715, 2026-12-04: "one shot fills half the screen with the Titan's
// shoulder while the heroes are tiny and the arena edge shows; fewer, tighter angles that keep both the Titan and the heroes
// readable, never showing the arena's edge"). Until then each move had its own hand-placed eyes, several of them low and
// looking up (the intro's crane, the Earthsplitter's low angle, Bedrock Hammer's 72-degree lens over the victim, the torrent's
// over-the-shoulder shot and its ground-level wide shot), so the frame's top showed the far ground's end and the sky.
//
// Four shot kinds, each solved for the scene it frames:
//   Duel(side)  - high three-quarter from behind the team, off to one side: the heroes' backs in front, the whole Titan facing
//                 them. The establishing shot (arrival, leap, the torrent's gather and second sweep, aftermaths).
//   Side(side)  - high and side-on to the line between team and Titan: both in profile (the knuckle-walk, the first sweep).
//   Close       - in on the Titan from the team's side, its whole body with the nearest heroes at the frame's foot (the roar,
//                 the Earthsplitter's wind-up).
//   Over(hero)  - from behind one hero, high: that hero in front, the Titan whole over them (Bedrock Hammer's fists).
// For each the camera looks from a fixed heading and elevation at the middle of the points it must show and backs off to the
// nearest distance that fits them all inside the frame (with margins). Then the edge rule: the frame's top must meet the ground
// within FieldSee metres of the eye (the painted field is 90 m across, so its end and the sky never show); when it does not,
// the camera climbs (more elevation) and solves again. Positions are Unity world metres (Arena.ToUnity is the identity).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Sigilbound.Core
{
    public enum ShotKind { Duel, Side, Close, Over }

    public static class TitanShots
    {
        public const double FieldSee = 55;                 // metres of ground the frame's top may reach (the far field runs to 150 m; fog by then)
        public const double MarginX = 0.9, MarginTop = 0.86, MarginBottom = 0.9;   // NDC the points must stay inside
        public const double MaxElevation = 62, ElevationStep = 2;
        public static double FovFor(double aspect) => aspect < 0.75 ? 64 : 42;

        // Heading (degrees round from straight behind the team, toward +side) and starting elevation per kind.
        static (double yaw, double elev) Pose(ShotKind k) => k switch
        {
            ShotKind.Duel => (60, 20), ShotKind.Side => (90, 18), ShotKind.Close => (70, 14), _ => (40, 20),
        };

        // The Titan's points that every shot keeps in frame: feet, head, horn tips (TitanSpec.HornTop) and shoulders.
        public static List<V3> TitanPoints(V3 feet, double height)
        {
            double horns = height * 1.18;
            return new List<V3>
            {
                feet, feet + new V3(0, horns, 0), feet + new V3(1.4, height * 0.85, 0), feet + new V3(-1.4, height * 0.85, 0),
                feet + new V3(0, height * 0.45, 1.2), feet + new V3(0, height * 0.45, -1.2),
            };
        }
        public static List<V3> HeroPoints(V3 feet) => new List<V3> { feet + new V3(0, 0.05, 0), feet + new V3(0, 2.2, 0), feet + new V3(0.45, 1.1, 0), feet + new V3(-0.45, 1.1, 0) };

        // Solves one shot. titan: its feet and height; heroes: the heroes' feet (all of them for Duel/Side/Close, the one in
        // front for Over); side: +1 or -1 (which flank); aspect: width / height.
        public static CamView Solve(ShotKind kind, V3 titan, double height, IList<V3> heroes, double aspect, int side = 1)
        {
            var pts = TitanPoints(titan, height);
            var team = heroes.Count > 0 ? Centre(heroes) : titan + new V3(0, 0, -8);
            if (kind == ShotKind.Close)
            {
                // the nearest heroes to the Titan, at the frame's foot
                foreach (var h in heroes.OrderBy(h => Flat(h - titan).Length).Take(2)) pts.AddRange(HeroPoints(h));
            }
            else foreach (var h in heroes) pts.AddRange(HeroPoints(h));
            var axis = Flat(titan - team); axis = axis.Length < 0.1 ? new V3(0, 0, 1) : axis.Normalized;   // team -> Titan
            var perp = new V3(0, 1, 0).Cross(axis).Normalized;
            var (yaw, elev) = Pose(kind);
            double fov = FovFor(aspect);
            CamView best = default; bool ok = false;
            for (double e = elev; e <= MaxElevation; e += ElevationStep)
            {
                double y = yaw * Math.PI / 180, el = e * Math.PI / 180;
                // horizontal heading from the scene to the camera: behind the team (-axis), turned toward side
                var h = (axis * -Math.Cos(y) + perp * (side * Math.Sin(y))).Normalized;
                var dir = (h * Math.Cos(el) + new V3(0, Math.Sin(el), 0)).Normalized;   // from the target out to the eye
                var target = Mid(pts);
                double lo = 1, hi = 200;
                if (!Fits(target + dir * hi, target, fov, aspect, pts)) continue;
                for (int i = 0; i < 30; i++) { double m = (lo + hi) / 2; if (Fits(target + dir * m, target, fov, aspect, pts)) hi = m; else lo = m; }
                best = new CamView { Eye = target + dir * hi, Target = target, Fov = fov }; ok = true;
                if (EdgeClear(best)) return best;
            }
            return ok ? best : new CamView { Eye = Mid(pts) + new V3(0, 30, -30), Target = Mid(pts), Fov = fov };
        }

        // How far an eye is from the Titan's body standing (or in the air) with its feet here: the box BattleLayout.TitanGap
        // uses at its slot (half-width 0.45 of its height, up to the horn tips), moved with it. Stage 15's art gate (2026-12-04)
        // found the old Faultline Leap camera inside its arm on Gale days; every move's camera path keeps TitanClear outside
        // this box (HomeCineTests walks each move's path, for every hero it can target). The shots never read the element.
        public static double BodyGap(V3 eye, V3 feet, double height)
        {
            double half = height * 0.45, top = feet.Y + height * 1.18;
            double dx = Math.Max(0, Math.Abs(eye.X - feet.X) - half), dz = Math.Max(0, Math.Abs(eye.Z - feet.Z) - half);
            double dy = eye.Y > top ? eye.Y - top : eye.Y < feet.Y ? feet.Y - eye.Y : 0;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        // True when the frame's top meets the ground within FieldSee metres of the eye (no far ground end, no sky).
        public static bool EdgeClear(CamView v) => TopPitch(v) <= -Math.Atan(Math.Max(0.05, v.Eye.Y) / FieldSee) * 180 / Math.PI + 1e-6;
        public static double TopPitch(CamView v) => BattleLayout.PitchOf(v.Eye, v.Target) + v.Fov / 2;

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
