// The action camera's cues (Core/ActionCam has the shots and the numbers): the camera moves in on whoever acts, opens a
// hero's first ultimate on their face, punches on heavy contacts and slows time on the winning blow, then goes back to the
// battle view before the next choice. Presentation only. Titan fights keep their own cameras and only get the punch.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class BattleController
    {
        // The screenshot tours measure the battle view (bars, floors, sizes), so they hold the camera there; the review
        // videos and normal play leave it on (ShotsMode.RunShots).
        public static bool ActionCamOn = true;
        readonly ActionCamRig _rig = new ActionCamRig();
        readonly HashSet<Unit> _closeSeen = new HashSet<Unit>();
        bool _closeUp, _finalBlow, _fallSeen; int _camRun, _camFight;    // _camRun: cancels a cue still waiting when the next action (or battle) starts

        Transform _closeOn; Vector3 _closeFrom, _closeMoved;   // the caster's head, where it was at the cut, how far the shot has followed
        public bool CamAway => _rig.Away;
        bool CamPlays => ActionCamOn && !IsTitan && !_cinema;
        double CamStrength => ActionCam.Strength(G.S.settings.speed, Arena.MotionScale, Access.ReduceMotion);

        CamView HomeView()
        {
            var a = App.Arena; var eye = a.PosePosition; var f = a.PoseRotation * Vector3.forward;
            float d = _lineView.Fov > 0 ? (float)ActionCam.Distance(_lineView) + _pullShown : 20f;
            return new CamView { Eye = V(eye), Target = V(eye + f * d), Fov = a.PoseFov };
        }
        // Arena asks for this each LateUpdate: the shot to draw, or null at the battle view.
        (Vector3 eye, Vector3 look, float fov, float near)? CamShot()
        {
            _rig.Step(Time.deltaTime);
            if (_closeUp && _closeOn != null)
            {   // a leap or a run-in stays in frame; the idle's sway and a crouching wind-up do not move the camera
                var d = _closeOn.position - _closeFrom; d.y = Mathf.Max(0, d.y - 0.15f); d.x *= 0.8f; d.z *= 0.8f;
                var next = Vector3.Lerp(_closeMoved, d, 1 - Mathf.Exp(-9f * Time.deltaTime));
                var by = next - _closeMoved; _closeMoved = next; _rig.Follow(new V3(by.x, by.y, by.z));
            }
            if (!_rig.Moving) return null;
            var home = HomeView(); var v = _rig.View(home);
            float near = Mathf.Clamp01((float)(ActionCam.Distance(v) * v.Fov / (ActionCam.Distance(home) * home.Fov)));
            return (Arena.ToUnity(v.Eye), Arena.ToUnity(v.Target), (float)v.Fov, near);
        }

        void ResetActionCam() { ClearEndScene(); _rig.Reset(); _camRun++; _camFight++; _closeUp = _finalBlow = _fallSeen = false; _closeSeen.Clear(); }
        void CamHome(double dur = ActionCam.HomeOut) { _camRun++; _closeUp = false; if (!_finalBlow) _rig.GoHome(HomeView(), dur); }

        void AddPoints(List<V3> pts, Unit u, CharacterView v, Vector3 feet)
        {
            double boss = u.Boss ? BattleLayout.BossWidth : 1;
            BattleLine.FramePoints(pts, V(feet), BattleLine.HeroH * boss, BattleLine.FrameHalfW * UnitWidth(u), false, ActionCam.YawOf(HomeView()));
        }
        // Everyone an action touches. A melee attacker is framed where it strikes, not at its spot.
        void FrameAction(Unit u, CharacterView view, List<Unit> on, bool melee, bool big, double dur)
        {
            var pts = new List<V3>();
            foreach (var t in on) if (_views.TryGetValue(t, out var tv) && tv != null) AddPoints(pts, t, tv, tv.Home);
            if (pts.Count == 0 || !big || melee || Blows.Is(u.Template.Id))   // a ground slam: the fists that land it are in the shot too
            {
                var at = view.Home;
                if (melee && on.Count > 0 && _views.TryGetValue(on[0], out var t0) && t0 != null) at = t0.Home + (view.Home - t0.Home).normalized * 1.4f;
                AddPoints(pts, u, view, at);
            }
            var home = HomeView();
            var shot = ActionCam.Frame(home, pts, App.Arena.Cam.aspect, big ? ActionCam.AreaNear : ActionCam.StrikeNear, big ? (u.Ally ? ActionCam.SwingDeg : -ActionCam.SwingDeg) : 0, big ? ActionCam.LowDeg : 0);
            _closeUp = false;
            // Upright, a whole team fills the width already: a shot no closer would only slide the picture about.
            if (ActionCam.Distance(shot) > ActionCam.Distance(home) * ActionCam.WorthIt) { _rig.GoHome(home, dur); return; }
            _rig.To(home, shot, dur, CamStrength);
            Beat?.Invoke($"cam {(big ? "area" : "strike")} {u.Template.Id} near={ActionCam.Distance(shot) / ActionCam.Distance(home):0.00}");
        }

        // The action begins (DoAct, before its 0.2 s breath): an ultimate may open on the caster.
        void CamActionStart(Unit u, CharacterView view, bool ult, bool melee, bool support)
        {
            _camRun++;
            if (!CamPlays || view == null || !ult || view.Hero == null || !(u.Ally || u.Boss)) return;
            float contact = view.UltContactIn(melee, support);
            double until = ActionCam.UntilCut(contact, melee);
            if (contact <= 0 || !ActionCam.WantsCloseUp(CamStrength, G.S.settings.speed, until, Replaying, _closeSeen.Contains(u))) return;
            _closeSeen.Add(u); _closeUp = true;
            var home = HomeView();
            double h = view.HeadTop != null ? Mathf.Max(1f, view.HeadTop.position.y - view.transform.position.y) : BattleLine.HeroH;
            var shot = ActionCam.CloseUp(home, V(view.transform.position), h, 0.5 * UnitWidth(u), view.transform.eulerAngles.y, App.Arena.Cam.aspect,
                _views.Where(kv => kv.Key != u && kv.Value != null).Select(kv => V(kv.Value.Home)).ToList());
            _rig.To(home, shot, 0, 1);
            // the head bone, not HeadTop: that pivot stays put while the clip leaps
            var rig = view.Hero.Root != null ? view.Hero.Root.transform : view.transform;
            _closeOn = BodyShaper.Find(rig, "Head") ?? BodyShaper.Find(rig, "head") ?? view.HeadTop; _closeFrom = _closeOn != null ? _closeOn.position : Vector3.zero; _closeMoved = Vector3.zero;
            Beat?.Invoke($"cam closeup {u.Template.Id} for={until:0.00}");
        }
        // The action's targets are known: move in on them, now or (after a close-up) just before the blow.
        void CamAction(Unit u, CharacterView view, List<Unit> on, bool ult, bool melee, bool support)
        {
            if (!CamPlays || view == null) return;
            if (!_closeUp) { FrameAction(u, view, on, melee, ult, ult ? ActionCam.AreaIn : ActionCam.StrikeIn); return; }
            float wait = view.UltContactIn(melee, support) - (float)(melee ? ActionCam.CutBeforeBlow : Blows.Is(u.Template.Id) ? Blows.CutBeforeSlam : ActionCam.CutBeforeRelease);
            StartCoroutine(CutToAction(_camRun, wait, u, view, on, melee));
        }
        IEnumerator CutToAction(int run, float wait, Unit u, CharacterView view, List<Unit> on, bool melee)
        {
            if (wait > 0) yield return new WaitForSeconds(wait);
            if (run != _camRun || view == null || _b == null) yield break;
            FrameAction(u, view, on, melee, true, 0);
        }

        // A contact's weight on the camera: nothing on a light hit, a punch and a shake by how hard it lands (MECHANICS.md 4.2).
        int _punchFrame = -1;
        void CamContact(Unit by, bool crit, bool ult)
        {
            bool heavy = by != null && (by.Titan || by.Boss || Impact.FamilyOf(by.Template.Id) == WeaponFamily.Heavy);
            if (!ActionCamOn || Access.ReduceMotion || _cinema || !(crit || ult || heavy)) return;
            _rig.Hit((ult ? ActionCam.PunchUlt : crit ? ActionCam.PunchCrit : ActionCam.PunchHeavy) * Arena.MotionScale);
            if (Time.frameCount == _punchFrame) return;   // an area blow's targets share one shake
            _punchFrame = Time.frameCount;
            if (ult) Vfx.I.ShakeLong(0.16f, 0.35f); else if (!crit) Vfx.I.ShakeLong(0.06f, 0.18f);
        }

        // The blow that wins the fight: in on the last foe to fall, in slow motion.
        void CamFinalBlow(Unit fallen, CharacterView v)
        {
            // the battle calls itself over only at the end of the turn, after this has been shown: ask who is left instead
            if (_finished || _finalBlow || fallen.Ally || _b.Wave < _b.Waves.Count - 1 || _b.Enemies.Any(e => e.Alive) || !CamPlays || CamStrength <= 0 || Replaying) return;
            _finalBlow = _fallSeen = true; _camRun++;
            var pts = new List<V3>(); AddPoints(pts, fallen, v, v.Home);
            var home = HomeView();
            _rig.To(home, ActionCam.Frame(home, pts, App.Arena.Cam.aspect, ActionCam.FinalNear, ActionCam.SwingDeg, ActionCam.LowDeg), ActionCam.FinalIn * ActionCam.SlowMo, CamStrength);
            _rig.Hit(ActionCam.PunchFinal * Arena.MotionScale);
            Beat?.Invoke($"cam final {fallen.Template.Id}");
            StartCoroutine(FinalSlow(_camFight));
        }
        IEnumerator FinalSlow(int fight)
        {
            float speed = PlaySpeed, slow = speed * (float)ActionCam.SlowMo;
            if (!_paused) Time.timeScale = slow;
            yield return new WaitForSeconds((float)ActionCam.SlowReal * slow);
            if (fight != _camFight) yield break;   // left the fight meanwhile: a retreat leaves InProgress set, and the menus would run at battle speed
            if (!_paused && !_finished) Time.timeScale = PlaySpeed;
            _finalBlow = false; CamHome(0.9);
        }

        // The results wait for the fall they follow; the rewards are already granted and saved, and Back still leaves.
        IEnumerator ResultsAfterFall(string title, ResultsSpec spec, Battle of)
        {
            yield return new WaitForSecondsRealtime((float)ActionCam.FallReal);
            while (_b == of && _finished && App.Screen == ScreenId.Battle && App.ModalOpen) yield return null;   // a status list or feedback box opened meanwhile: after it
            if (_b == of && _finished && App.Screen == ScreenId.Battle) ShowResults(title, spec);
        }

        // The bars while the camera is in: none on a close-up; else only the units well inside the frame.
        bool BarInShot(PlateBox body)
        {
            if (!_rig.Away) return true;
            if (_closeUp) return false;
            float x = body.X + body.W / 2;
            return x > Ui.W * 0.04f && x < Ui.W * 0.96f && body.Y > Ui.H * 0.1f && body.Y + body.H * 0.4f < Ui.H;
        }
    }
}
