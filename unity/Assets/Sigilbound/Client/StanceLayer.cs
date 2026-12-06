// A hero's bearing at rest (Core/Kit/HeroStance.cs): after the animation each frame, while the hero is in its idle, the upper
// spine pitches back, the shoulders draw back, the head levels and the held weapon stands upright beside the body. The weight
// eases in and out (HeroStance.Fade) so strikes, casts and hits play as authored. Added by CharacterView.Create to every view
// of a hero with a stance (hero page, battle, Home); on Home, HomeLife already holds the weapon, so this layer leaves it.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(110)]   // after the animation (HumanoidRig -50), before HomeLife (120), body physics (150), springs (200)
    public sealed class StanceLayer : MonoBehaviour
    {
        CharacterView _v; HeroModel _m; HeroStance _s;
        Transform _chest, _clavL, _clavR, _neck, _head, _hand, _upper, _lower;
        Vector3 _axis; bool _upright, _right, _grip; float _reach, _back, _w, _ww;

        public static void Attach(CharacterView v)
        {
            if (v == null || v.Unit == null || v.Unit.Titan || v.Unit.Template == null) return;
            if (HeroStance.TryGet(v.Unit.Template.Id, out _) && v.GetComponent<StanceLayer>() == null) v.gameObject.AddComponent<StanceLayer>();
        }

        void Bind()
        {
            if (_v == null) _v = GetComponent<CharacterView>();
            if (_v == null || _m == _v.Hero) return;
            _m = _v.Hero; _grip = false; _chest = null;
            if (_m == null || _m.Root == null || !HeroStance.TryGet(_v.Unit.Template.Id, out _s)) return;
            var r = _m.Root.transform;
            _chest = BodyShaper.Find(r, "spine_02"); _clavL = BodyShaper.Find(r, "clavicle_l"); _clavR = BodyShaper.Find(r, "clavicle_r");
            _neck = BodyShaper.Find(r, "neck_01"); _head = BodyShaper.Find(r, "Head");
            string id = _v.Unit.Template.Id;
            if (_s.Weapon && WeaponRest.TryGet(id, out var e))
            {
                _hand = BodyShaper.Find(r, e.Side == 'l' ? "hand_l" : "hand_r");
                _upper = BodyShaper.Find(r, e.Side == 'l' ? "upperarm_l" : "upperarm_r"); _lower = BodyShaper.Find(r, e.Side == 'l' ? "lowerarm_l" : "lowerarm_r");
                _axis = new Vector3(e.X, e.Y, e.Z).normalized; _right = e.Side != 'l';
                _reach = e.Reach; _back = e.Back; _upright = WeaponRest.Upright(id, e.Reach);
                _grip = _hand != null && _axis.sqrMagnitude > 0.5f;
            }
        }

        void LateUpdate()
        {
            Bind();
            if (_m == null || _chest == null) return;
            bool idle = _m.Idling;
            // the weapon also stays upright through hit reactions: Hit_Chest's recovery swung a mid-shaft trident diagonally
            // through the legs (reviewer, build e4aaaf1f; the raw clip does it too, offline)
            string cur = _m.Current;
            bool hit = !idle && cur != null && (cur.StartsWith("Hit_", System.StringComparison.Ordinal)
                // and while walking or running: the shared walk swung the mid-shaft trident through her legs (regen-b review 2026-12-05)
                || cur == "Run" || cur == "Run_Back" || cur.Contains("Walk") || cur.Contains("Jog"));
            _w = Mathf.MoveTowards(_w, idle ? 1f : 0f, Time.deltaTime / (float)HeroStance.Fade);
            _ww = Mathf.MoveTowards(_ww, idle || hit ? 1f : 0f, Time.deltaTime / (float)HeroStance.Fade);
            if (_m.Posed) { _w = idle ? 1f : 0f; _ww = idle || hit ? 1f : 0f; }   // a frozen frame shows the settled layer
            // the strike's aim: the weapon's head turned to the hero's facing around the impact (HeroStance.Thrust)
            float wt = 0f;
            if (_grip && _s.Thrust != null && cur == _s.Thrust)
                wt = (float)HeroStance.ThrustWeight(_m.CurrentNormalized, Impact.ClipImpact.TryGetValue(cur, out var imp) ? imp : 0.45);
            if (wt > 0.001f && _hand != null)
            {
                var rt = transform; float dip = (float)HeroStance.ThrustDip * Mathf.Deg2Rad;
                var aim = (rt.forward * Mathf.Cos(dip) - Vector3.up * Mathf.Sin(dip)).normalized;
                var turnT = Quaternion.FromToRotation(_hand.rotation * _axis, aim);
                _hand.rotation = Quaternion.Slerp(Quaternion.identity, turnT, wt) * _hand.rotation;
            }
            if (_w <= 0.001f && _ww <= 0.001f) return;
            float w = _w * _w * (3f - 2f * _w), ww = _ww * _ww * (3f - 2f * _ww);
            var root = transform; Vector3 up = Vector3.up, right = root.right, fwd = root.forward;
            // chest up: the upper spine pitches back (AngleAxis about the hero's right with a positive angle tips it forward)
            float chest = Mathf.Min((float)_s.Chest, (float)HeroStance.MaxChest) * w;
            _chest.rotation = Quaternion.AngleAxis(-chest, right) * _chest.rotation;
            // shoulders back: each clavicle turns about the vertical so its shoulder moves backward
            float sh = Mathf.Min((float)_s.Shoulders, (float)HeroStance.MaxShoulders) * w;
            foreach (var c in new[] { _clavL, _clavR })
            {
                if (c == null) continue;
                float sideSign = Mathf.Sign(Vector3.Dot(c.position - _chest.position, right));
                c.rotation = Quaternion.AngleAxis(sh * sideSign, up) * c.rotation;
            }
            // head level: neck -> head within HeadLean degrees of upright in the hero's forward/up plane
            if (_neck != null && _head != null)
            {
                var d = _head.position - _neck.position;
                float lean = Mathf.Atan2(Vector3.Dot(d, fwd), Vector3.Dot(d, up)) * Mathf.Rad2Deg;
                // only a forward lean is corrected (Maelis's standing idle already leans back; v1 tipped her head forward)
                float fix = Mathf.Clamp(lean - (float)_s.HeadLean, 0f, (float)HeroStance.MaxHeadTurn) * w;
                _neck.rotation = Quaternion.AngleAxis(-fix, right) * _neck.rotation;
                // chin up a little (the face's pitch is the head bone's own)
                if (_s.ChinUp > 0) _head.rotation = Quaternion.AngleAxis(-Mathf.Min((float)_s.ChinUp, (float)HeroStance.MaxChinUp) * w, right) * _head.rotation;
            }
            // the weapon hand rises so the upright weapon's butt rests on the ground: a two-joint reach (upper arm, forearm) to a
            // grip out and forward of the shoulder, the elbow out and back
            if (_grip && _upright && _upper != null && _lower != null && w > 0.001f)
            {
                float scale = _m.Root.transform.lossyScale.y;
                Vector3 side = _right ? right : -right, S = _upper.position;
                float want = (float)(_back * scale * Mathf.Cos((float)WeaponRest.UpOut * Mathf.Deg2Rad) - WeaponRest.PlantDepth);
                float now = _hand.position.y - root.position.y, rise = Mathf.Clamp(want - now, 0f, (float)HeroStance.MaxGripRise * scale);
                if (rise > 0.005f)
                {
                    var T = S + side * (float)HeroStance.GripOut * scale + fwd * (float)HeroStance.GripForward * scale;
                    T.y = root.position.y + now + rise;
                    float a = Vector3.Distance(S, _lower.position), b = Vector3.Distance(_lower.position, _hand.position);
                    var dv = T - S; float d = Mathf.Min(dv.magnitude, (a + b) * 0.999f); var u = dv.normalized;
                    var pole = -fwd * 0.6f + side * 0.8f - up * 0.2f; var v = (pole - Vector3.Dot(pole, u) * u).normalized;
                    float al = Mathf.Acos(Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f));
                    var E2 = S + a * (Mathf.Cos(al) * u + Mathf.Sin(al) * v);
                    _upper.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(_lower.position - S, E2 - S), w) * _upper.rotation;
                    var T2 = S + u * d;
                    _lower.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(_hand.position - _lower.position, T2 - _lower.position), w) * _lower.rotation;
                }
            }
            // the weapon stands upright beside the body (Home: HomeLife holds it)
            if (_grip && _hand != null && GetComponent<HomeLife>() == null)
            {
                float scale = _m.Root.transform.lossyScale.y, handY = _hand.position.y - root.position.y;
                var local = WeaponRest.Target(_upright, _right, _reach * scale, handY, _back * scale);
                var target = (right * (float)local.X + up * (float)local.Y + fwd * (float)local.Z).normalized;
                var turn = Quaternion.FromToRotation(_hand.rotation * _axis, target);
                _hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, ww) * _hand.rotation;
            }
        }
    }
}
