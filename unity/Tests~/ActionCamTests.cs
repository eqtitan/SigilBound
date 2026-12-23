// The action camera (Core/ActionCam.cs; client: BattleController.ActionCam.cs): its shots on real battle layouts at the
// display shapes, projected with the shot's own maths, plus the rules on when it moves and how it comes home.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sigilbound.Core;

static class ActionCamTests
{
    static string Src(string rel)
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && dir != null; i++, dir = Path.GetDirectoryName(dir)) { var p = Path.Combine(dir, rel); if (File.Exists(p)) return File.ReadAllText(p); }
        return "";
    }
    // Where a point lands in a view: NDC x, y and the depth in metres.
    static (double x, double y, double z) Ndc(CamView v, double aspect, V3 p)
    {
        var f = (v.Target - v.Eye).Normalized; var r = new V3(0, 1, 0).Cross(f).Normalized; var u = f.Cross(r);
        var d = p - v.Eye; double z = d.Dot(f), t = Math.Tan(v.Fov * Math.PI / 360);
        return (d.Dot(r) / (z * t * aspect), d.Dot(u) / (z * t), z);
    }

    public static void Run(Action<bool, string> check)
    {
        Shots(check);
        Rules(check);
        Roster(check);
        Rig(check);
        Client(check);
    }

    static void Shots(Action<bool, string> check)
    {
        var mix = Enumerable.Range(0, 4).Select(i => new LineUnit(i % 2 == 1, false, 1)).ToList();
        double nearest = 1, farthest = 0, box = 0, face = 0, facing = 0, hidden = 0, body = double.MaxValue; string boxAt = "", faceAt = "", hidAt = "";
        foreach (double aspect in new[] { 4 / 3.0, 16 / 9.0, 2000 / 923.0, 2.4, 9 / 16.0, 923 / 2000.0 })
        {
            bool portrait = aspect < 1;
            var a = BattleLine.Slots(mix, true, BattleLine.Centre, portrait); var e = BattleLine.Slots(mix, false, BattleLine.Centre, portrait);
            var home = BattleLine.View(mix, new List<IList<LineUnit>> { mix }, aspect);
            double yaw = ActionCam.YawOf(home);
            for (int n = 1; n <= 4; n++) foreach (var side in new[] { a, e }) foreach (double near in new[] { ActionCam.StrikeNear, ActionCam.AreaNear, ActionCam.FinalNear })
            {
                var pts = new List<V3>(); foreach (var s in side.Take(n)) BattleLine.FramePoints(pts, s.pos, BattleLine.HeroH, BattleLine.FrameHalfW, false, yaw);
                bool strike = near == ActionCam.StrikeNear;
                var shot = ActionCam.Frame(home, pts, aspect, near, strike ? 0 : ActionCam.SwingDeg, strike ? 0 : ActionCam.LowDeg);
                double k = ActionCam.Distance(shot) / ActionCam.Distance(home);
                nearest = Math.Min(nearest, k - near); farthest = Math.Max(farthest, k);
                if (k > ActionCam.WorthIt) continue;   // the client stays at the battle view
                foreach (var p in pts) { var q = Ndc(shot, aspect, p); double o = q.z <= 0 ? 9 : Math.Max(Math.Abs(q.x), Math.Abs(q.y)); if (o > box) { box = o; boxAt = $"aspect {aspect:0.00}, {n} units, near {near}"; } }
            }
            foreach (bool ally in new[] { true, false })
            {
                var own = ally ? a : e;
                for (int i = 0; i < own.Length; i++)
                {
                    var others = a.Concat(e).Where(s => (s.pos - own[i].pos).Length > 0.01).Select(s => s.pos).ToList();
                    var v = ActionCam.CloseUp(home, own[i].pos, BattleLine.HeroH, 0.5, own[i].yaw, aspect, others);
                    var head = Ndc(v, aspect, own[i].pos + new V3(0, BattleLine.HeroH, 0)); var thigh = Ndc(v, aspect, own[i].pos + new V3(0, BattleLine.HeroH * ActionCam.CloseFrom, 0));
                    double o = Math.Max(Math.Abs(head.x), Math.Max(head.y, -thigh.y)); if (o > face) { face = o; faceAt = $"aspect {aspect:0.00} unit {i}"; }
                    body = Math.Min(body, head.y - thigh.y);
                    // in front of the caster: the caster's facing and the camera's look are opposed
                    facing = Math.Max(facing, Math.Abs(ActionCam.Wrap(-ActionCam.YawOf(v) - own[i].yaw - 180)));
                    double h = others.Max(x => ActionCam.Hidden(v, own[i].pos, 0.5, x)); if (h > hidden) { hidden = h; hidAt = $"aspect {aspect:0.00} {(ally ? "ally" : "foe")} {i}"; }
                }
            }
        }
        check(nearest >= -1e-6 && farthest <= 1 + 1e-6, $"action camera: no shot is nearer than its limit or farther than the battle view (farthest {farthest:0.00}x)");
        check(box <= 1, $"action camera: everyone an action frames is on screen, at every shape and count (worst {box:0.00} of the half-frame: {boxAt})");
        check(face <= 0.9 && body >= 0.3, $"action camera: the close-up holds the caster from the thighs to the head (worst edge {face:0.00}, {faceAt}; at least {body / 2:0%} of the screen's height)");
        check(facing <= 53, $"action camera: the close-up looks the caster in the face (at most {facing:0} degrees off)");
        check(hidden <= 0.35, $"action camera: no close-up is taken through another unit (at most {hidden:0%} of the caster covered, {hidAt})");
        var fwd = new CamView { Eye = new V3(0, 1, -5), Target = new V3(0, 1, 0), Fov = 30 };
        check(ActionCam.Hidden(fwd, new V3(0, 0, 0), 0.5, new V3(0, 0, -2)) > 0.9 && ActionCam.Hidden(fwd, new V3(0, 0, 0), 0.5, new V3(0, 0, 2)) == 0 && ActionCam.Hidden(fwd, new V3(0, 0, 0), 0.5, new V3(3, 0, -2)) == 0,
              "action camera: a unit in front hides the caster, one behind or beside does not (self-test)");
    }

    static void Rules(Action<bool, string> check)
    {
        check(ActionCam.Strength(1, 1, false) == 1 && ActionCam.Strength(2, 1, false) < 1 && ActionCam.Strength(3, 1, false) < ActionCam.Strength(2, 1, false)
              && ActionCam.Strength(1, 0.4, false) < 1 && ActionCam.Strength(1, 0, false) == 0 && ActionCam.Strength(1, 1, true) == 0,
              "action camera: full at 1x, smaller at 2x and 3x and with Reduced shake, none with Screen shake off or Reduce motion");
        check(ActionCam.WantsCloseUp(1, 1, 1, false, false) && !ActionCam.WantsCloseUp(1, 1, 1, false, true) && !ActionCam.WantsCloseUp(1, 1, 1, true, false)
              && !ActionCam.WantsCloseUp(1, 1, 0.3, false, false) && !ActionCam.WantsCloseUp(ActionCam.Strength(3, 1, false), 3, 9, false, false) && !ActionCam.WantsCloseUp(ActionCam.Strength(1, 0.4, false), 1, 1, false, false),
              "action camera: a close-up once per hero and fight, never on auto-replay, at 3x, with less motion, or for under half a second");
        double top = 0; for (double t = -0.1; t < 0.5; t += 0.001) top = Math.Max(top, ActionCam.Punch(t));
        check(ActionCam.Punch(-0.01) == 0 && ActionCam.Punch(ActionCam.PunchTime) == 0 && top <= 1 && top > 0.97, "action camera: the punch rises once and is gone in 0.3 s");
        check(BattleFx.HitFlash(-1) == 0 && BattleFx.HitFlash(0) == 1 && BattleFx.HitFlash(BattleFx.HitFlashHold) == 1 && BattleFx.HitFlash(BattleFx.HitFlashHold + BattleFx.HitFlashFade) == 0,
              "impact flash: full for 0.06 s, gone 0.10 s later (MECHANICS.md 4.3)");
    }

    // Who gets the close-up on their ultimate (skill 3), from the real clips. What's New says "at 1x, an Epic or rarer hero":
    // a changed clip or number that makes this untrue has to change that line too (Release Captain, 2026-12-23).
    static void Roster(Action<bool, string> check)
    {
        var len = AnimStandardTests.ClipLengths();
        if (len == null) { check(true, "action camera roster: no clip file in this checkout (skipped)"); return; }
        var at1 = new List<string>(); var at2 = new List<string>(); var shortOnes = new List<string>(); var below = new List<string>();
        foreach (var h in GameData.Heroes.Where(h => h.Skills.Length > 2))
        {
            var sk = h.Skills[2]; bool support = sk.Mult == 0, melee = !support && !Looks.IsCaster(h.Id) && sk.Target == Target.Enemy;
            string clip = HeroUlts.ClipFor(h.Id); if (support && clip != null && !HeroUlts.SupportUlts.Contains(clip)) clip = null;
            // as CharacterView.UltContactIn: no signature clip = no close-up
            double until = -1;
            if (clip != null && len.TryGetValue(clip, out var l) && HeroUlts.Impact.TryGetValue(clip, out var imp))
                until = ActionCam.UntilCut((melee && HeroUlts.Travels.Contains(clip) ? 0.26 : 0.15) + imp * l / Impact.SpeedOf(clip), melee);
            bool Takes(double speed) => until > 0 && ActionCam.WantsCloseUp(ActionCam.Strength(speed, 1, false), speed, until, false, false);
            if (Takes(2)) at2.Add(h.Id);
            if (Takes(1)) { at1.Add(h.Id); if (h.Rarity < Rarity.Epic) below.Add(h.Id); }
            else if (h.Rarity >= Rarity.Epic) shortOnes.Add($"{h.Id} ({clip})");
        }
        check(at1.Count > 0 && below.Count == 0 && shortOnes.All(s => s.Contains("Ult_DashStrike")) && shortOnes.Count <= at1.Count / 5,
              $"action camera: at 1x, {at1.Count} Epic and rarer heroes open their ultimate on a close-up; {shortOnes.Count} do not ({string.Join(", ", shortOnes)}); below Epic: {(below.Count == 0 ? "none" : string.Join(", ", below))}");
        check(at2.Count == 0, $"action camera: no ultimate's wind-up is long enough for a close-up at 2x ({string.Join(", ", at2)})");
    }

    static void Rig(Action<bool, string> check)
    {
        var home = new CamView { Eye = new V3(0, 8, -14), Target = new V3(0, 1, 0), Fov = 31 };
        var shot = new CamView { Eye = new V3(2, 4, -7), Target = new V3(2, 1, 0), Fov = 31 };
        double Off(CamView v) => (v.Eye - home.Eye).Length + (v.Target - home.Target).Length + Math.Abs(v.Fov - home.Fov);
        var rig = new ActionCamRig(); rig.To(home, shot, 0.4, 0);
        check(!rig.Moving && Off(rig.View(home)) == 0, "action camera: strength 0 never moves it");
        rig.To(home, shot, 0.4, 1); double jump = 0; var last = rig.View(home);
        void Play(double secs) { for (double t = 0; t < secs; t += 1 / 60.0) { rig.Step(1 / 60.0); var v = rig.View(home); jump = Math.Max(jump, (v.Eye - last.Eye).Length); last = v; } }
        Play(0.2); rig.GoHome(home, ActionCam.HomeOut); Play(0.2); rig.To(home, shot, 0.4, 1); Play(1.5); double held = (last.Eye - shot.Eye).Length;
        rig.GoHome(home, ActionCam.HomeOut); Play(1);
        check(held < 0.6 && jump < 0.6 && !rig.Moving && Off(rig.View(home)) == 0, $"action camera: a turned-back move never jumps (largest step {jump:0.00} m a frame) and it ends exactly on the battle view");
        rig.Hit(0.05); rig.Step(ActionCam.PunchRise); double hit = Off(rig.View(home)); rig.Step(1);
        check(hit > 0.5 && Off(rig.View(home)) == 0 && !rig.Moving, "action camera: a punch at the battle view goes in and comes back to it");
        rig.To(home, shot, 0, 1); check((rig.View(home).Eye - shot.Eye).Length < 1e-9, "action camera: a cut is on its shot at once");
        rig.Reset(); check(!rig.Moving && Off(rig.View(home)) == 0, "action camera: leaving a fight puts it back");
    }

    static void Client(Action<bool, string> check)
    {
        string dir = "unity/Assets/Sigilbound/Client/", ac = Src(dir + "BattleController.ActionCam.cs"), bc = Src(dir + "BattleController.cs"), shots = Src(dir + "ShotsMode.cs");
        if (ac.Length == 0) { check(true, "action camera sources: not in this checkout (skipped)"); return; }
        check(shots.Contains("ActionCamOn = VideoArg()"), "client: the screenshot tours measure the battle view, with the action camera held");
        check(ac.Contains("_b.Enemies.Any(e => e.Alive)") && !ac.Contains("_b.Over"), "client: the final blow asks who is left (the battle is only over at the end of the turn, after the blow has been shown)");
        check(ac.Contains("_camFight++;") && ac.Contains("if (fight != _camFight) yield break;"), "client: a slow motion cut short by leaving the fight never sets the menus' speed");
        check(bc.Contains("if (pzOpen != null) { CamHome(0);") && ac.Contains("if (_finished || _finalBlow") && bc.Contains("ResetActionCam();   // a shot, a pending cut"),
              "client: Hell's Puzzle plays from the battle view, and a retreat drops the shot, its pending cut and any slow motion");
        check(ac.Contains("App.ModalOpen) yield return null;"), "client: results held back for the fall wait for an open box to close; they are never dropped");
        check(bc.Contains("CamHome();") && bc.Contains("ResetActionCam();"), "client: the camera goes home after each action and is reset between fights");
    }
}
