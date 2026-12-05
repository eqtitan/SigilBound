// The Home team at rest (owner review of build 715, 2026-12-04): living idles, weapons upright or lowered, a tap to show off.
//   - Rest: a relaxed standing idle (Idle_Loop) in place of the battle stance (HeroModel.IdleOverride, cleared when the Home
//     view goes: the cached model may fight next). The battle stances held spears and axes out sideways into the panels.
//   - Weight shifts: every 6-11 s (per hero, seeded by its id) a few seconds of the talking idle, which shifts the weight and
//     moves the hands, then back.
//   - Flourish: now and then one hero (never two at once) gives a short gesture: a raised hand (Interact) or, for casters, a
//     gathering of power (Spell_Simple_Enter).
//   - Weapons at rest: after the animation each frame the weapon hand turns so the weapon points up beside the body (polearms,
//     staffs, long heavy weapons) or down beside the leg (blades), from its measured axis (Core/Kit/WeaponRest). Off while
//     the hero shows off (the weapon swings with the pose), eased back after.
//   - Tap (App.HomeTap): the hero's in-place signature ultimate, or its victory pose, with its sound and motif.
// Home only; battle views never get this component.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    [DefaultExecutionOrder(120)]   // after the animation (HumanoidRig -50 in Update), before body physics (150) and springs (200)
    public sealed class HomeLife : MonoBehaviour
    {
        public const string RestIdle = "Idle_Loop", ShiftIdle = "Idle_Talking_Loop";
        public const float GripFade = 0.18f, MaxPose = 2.4f;
        static float _flourishUntil;   // one flourish at a time across the team

        CharacterView _v; HeroModel _m; System.Random _rng;
        Transform _hand; Vector3 _axis; bool _upright, _right; float _reach, _back; bool _grip;
        float _w = 1f, _wTarget = 1f, _nextShift, _shiftEnd = -1f, _nextFlourish, _poseEnd = -1f;

        public static HomeLife Attach(CharacterView v)
        {
            if (v == null) return null;
            var h = v.GetComponent<HomeLife>();
            return h != null ? h : v.gameObject.AddComponent<HomeLife>();
        }

        void Start()
        {
            _v = GetComponent<CharacterView>();
            int seed = 17; foreach (char c in _v != null && _v.Unit != null ? _v.Unit.Template.Id : name) seed = seed * 31 + c;
            _rng = new System.Random(seed);
            _nextShift = Time.time + 2f + R() * 5f;
            _nextFlourish = Time.time + 5f + R() * 9f;
        }
        float R() => (float)_rng.NextDouble();

        void Bind()
        {
            if (_v == null || _m == _v.Hero) return;
            _m = _v.Hero; _grip = false;
            if (_m == null || _m.Root == null) return;
            if (_m.Has(RestIdle)) { _m.IdleOverride = RestIdle; _m.Idle(0.3f); }
            string id = _v.Unit.Template.Id;
            if (WeaponRest.TryGet(id, out var e))
            {
                _hand = BodyShaper.Find(_m.Root.transform, e.Side == 'l' ? "hand_l" : "hand_r");
                _axis = new Vector3(e.X, e.Y, e.Z).normalized; _right = e.Side != 'l';
                _reach = e.Reach; _back = e.Back; _upright = WeaponRest.Upright(id, e.Reach);
                _grip = _hand != null && _axis.sqrMagnitude > 0.5f;
            }
        }

        void OnDestroy() { if (_m != null) _m.IdleOverride = null; }

        void Update()
        {
            Bind();
            if (_m == null) return;
            float t = Time.time;
            if (_poseEnd > 0)
            {
                if (t >= _poseEnd) { _poseEnd = -1f; _wTarget = 1f; _m.Idle(0.35f); _nextShift = t + 4f + R() * 4f; }
            }
            else if (_shiftEnd > 0)
            {
                if (t >= _shiftEnd) { _shiftEnd = -1f; _m.Idle(0.6f); _nextShift = t + 6f + R() * 5f; }
            }
            else if (t >= _nextFlourish && t >= _flourishUntil)
            {
                string clip = Looks.IsCaster(_v.Unit.Template.Id) && _m.Has("Spell_Simple_Enter") ? "Spell_Simple_Enter" : "Interact";
                if (_m.Has(clip) && _m.Play(clip, false, 0.3f, 0.9f))
                {
                    float len = Mathf.Min(MaxPose, _m.Length(clip) / 0.9f);
                    _poseEnd = t + len; _flourishUntil = t + len + 2.5f;
                }
                _nextFlourish = t + 14f + R() * 10f;
            }
            else if (t >= _nextShift && _m.Has(ShiftIdle))
            {
                _m.Play(ShiftIdle, true, 0.6f, 1f);
                _shiftEnd = t + 2.5f + R() * 1.5f;
            }
            _w = Mathf.MoveTowards(_w, _wTarget, Time.deltaTime / GripFade);
        }

        // The tap: the in-place signature ultimate (one that does not travel to a target), else the victory pose.
        public bool ShowOff()
        {
            Bind();
            if (_m == null || _poseEnd > 0) return false;
            string id = _v.Unit.Template.Id;
            string ult = HeroUlts.ClipFor(id);
            bool useUlt = ult != null && !HeroUlts.Travels.Contains(ult) && _m.Has(ult);
            string clip = useUlt ? ult : _m.Style.Win;
            if (clip == null || !_m.Has(clip)) return false;
            float speed = useUlt ? 1f : _m.Style.WinSpeed;
            if (!_m.Play(clip, false, 0.15f, speed, !useUlt && _m.Style.WinHold)) return false;
            _shiftEnd = -1f; _wTarget = 0f;
            _poseEnd = Time.time + Mathf.Min(MaxPose, _m.Length(clip) / Mathf.Max(0.1f, speed) + (useUlt ? 0.1f : 0.4f));
            bool caster = Looks.IsCaster(id);
            if (caster) Sound.I?.Cast(_v.Unit.El, 0.55f); else Sound.I?.Swing(Impact.FamilyOf(id), 0.55f);
            SkillFx.I?.Signature(_v.Center, _v.Unit.El, HeroSignatures.Of(id, _v.Unit.El), 0.9f);
            return true;
        }

        void LateUpdate()
        {
            if (!_grip || _hand == null || _w <= 0.001f) return;
            var root = transform;
            float handY = _hand.position.y - root.position.y;
            float scale = _m.Root.transform.lossyScale.y;
            var local = WeaponRest.Target(_upright, _right, _reach * scale, handY, _back * scale);
            var target = (root.right * (float)local.X + Vector3.up * (float)local.Y + root.forward * (float)local.Z).normalized;
            var cur = _hand.rotation * _axis;
            var turn = Quaternion.FromToRotation(cur, target);
            _hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, Ease(_w)) * _hand.rotation;
        }
        static float Ease(float x) => x * x * (3f - 2f * x);
    }
}
