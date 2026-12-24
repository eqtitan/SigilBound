// Creature rig extensions on the UBC humanoid skeleton (blenderforge/kit_rig.py; owner direction
// 2026-11-27, the six Grok heroes). Two jobs, after every animation frame (LateUpdate):
//
// 1. Rest-pose fix. The shared UBC clips key every bone's local rotation and translation absolutely,
//    so a bone whose rest pose was changed for this hero (digitigrade legs, a head moved forward on a
//    longer neck) would be dragged back to the humanoid pose. At build time each bone is compared with
//    the UBC reference skeleton (the clip library's prototype); for those that differ the clip value is
//    re-expressed relative to the new rest: rotation D*q, position T1 + D*(p - T0), D = R1 * R0^-1.
//    This matches how Blender applies the same clips (rest-relative), so previews and the game agree.
//    Digitigrade legs (DigitigradeLegs.cs) are skipped: their baked leg clips are already in the hero's rest.
// 2. Procedural bones no clip names: a tail chain (spring sway that lags body motion and whips on a
//    strike), a jaw (breathing, opening on an attack), wing bones (a gentle flutter).
using System.Collections.Generic;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed class RigExtras : MonoBehaviour
    {
        // Last: what this component wrote last frame. A bone no clip wrote since still holds exactly that, and is
        // left alone: re-applying the fix to its own output compounded every frame (build 180: a hero whose
        // shared clips never played had its body flung into the sky and smeared into a sheet).
        sealed class Fix { public Transform T; public Quaternion D; public Vector3 T0, T1; public Quaternion LastR; public Vector3 LastP; public bool Hips; }
        readonly List<Fix> _fix = new List<Fix>();
        Transform[] _tail = new Transform[0]; Quaternion[] _tailRest = new Quaternion[0];
        Transform _jaw; Quaternion _jawRest;
        Transform _wingL, _wingR; Quaternion _wingLRest, _wingRRest;
        Animation _anim;
        Vector3 _lastPos; float _sway, _swayVel, _strike, _phase;

        // True when the model carries any extension bone (only those heroes get the component).
        public static bool Needed(Transform root) =>
            BodyShaper.Find(root, "tail_01") != null || BodyShaper.Find(root, "jaw") != null ||
            BodyShaper.Find(root, "wing_l") != null || BodyShaper.Find(root, "neck_02") != null ||
            BodyShaper.Find(root, "rest_fit") != null; // image-to-3D heroes (blenderforge/i3d_rig.py): joints moved to the mesh

        // Call right after the model is instantiated, before any clip plays (the bones are at rest).
        public void Init(Transform model, Transform reference, Animation anim)
        {
            _anim = anim; _phase = Random.value * 10f;
            if (reference != null)
            {
                var refBones = new Dictionary<string, Transform>();
                foreach (var t in reference.GetComponentsInChildren<Transform>(true)) if (!refBones.ContainsKey(t.name)) refBones[t.name] = t;
                bool digi = DigitigradeLegs.Needed(model);
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                {
                    if (!refBones.TryGetValue(t.name, out var r) || t == model) continue;
                    if (Quaternion.Angle(t.localRotation, r.localRotation) < 0.5f && (t.localPosition - r.localPosition).sqrMagnitude < 4e-6f) continue;
                    if (t.name == "Armature" || t.name == "root") continue;
                    if (digi && DigitigradeLegs.LegBone(t.name)) continue; // its own baked leg clips own these bones
                    _fix.Add(new Fix { T = t, D = t.localRotation * Quaternion.Inverse(r.localRotation), T0 = r.localPosition, T1 = t.localPosition, LastR = t.localRotation, LastP = t.localPosition, Hips = t.name == "pelvis" });
                }
            }
            var tails = new List<Transform>();
            for (int i = 1; i <= 12; i++) { var t = BodyShaper.Find(model, $"tail_{i:00}"); if (t == null) break; tails.Add(t); }
            _tail = tails.ToArray(); _tailRest = new Quaternion[_tail.Length];
            for (int i = 0; i < _tail.Length; i++) _tailRest[i] = _tail[i].localRotation;
            _jaw = BodyShaper.Find(model, "jaw"); if (_jaw != null) _jawRest = _jaw.localRotation;
            _wingL = BodyShaper.Find(model, "wing_l"); if (_wingL != null) _wingLRest = _wingL.localRotation;
            _wingR = BodyShaper.Find(model, "wing_r"); if (_wingR != null) _wingRRest = _wingR.localRotation;
            _lastPos = transform.position;
        }

        public int FixedBones => _fix.Count;
        // Clips authored on this model's own rest pose (the Titan's, blenderforge/titan_moves.py): while they play the
        // rest-pose fix is skipped, since it would bend them a second time.
        public readonly HashSet<string> Own = new HashSet<string>();
        bool OwnPlaying()
        {
            if (Own.Count == 0 || _anim == null) return false;
            float own = 0, all = 0;
            foreach (AnimationState s in _anim)
            {
                if (!s.enabled || s.weight <= 0) continue;
                all += s.weight; if (Own.Contains(s.clip != null ? s.clip.name : s.name)) own += s.weight;
            }
            return all > 0 && own >= all * 0.5f;
        }

        // How much of the pose comes from the shared clips that lay a hero down. In those the hips travel as the clip has them: turned by the
        // hero's own hip tilt, part of "down" became "sideways" and the hero lay in the air (BodyFloor.LayingClip, L534).
        // The states are looked up once per set of clips: reading a state's name allocates, and this runs every frame.
        readonly List<AnimationState> _laying = new List<AnimationState>(); int _clips = -1;
        float Laying()
        {
            if (_anim == null) return 0f;
            int n = _anim.GetClipCount();
            if (n != _clips) { _clips = n; _laying.Clear(); foreach (AnimationState s in _anim) if (Core.BodyFloor.LayingClip(DigitigradeLegs.BaseName(s.name))) _laying.Add(s); }
            float down = 0f; foreach (var s in _laying) if (s != null && s.enabled) down += s.weight;
            if (down <= 0f) return 0f;
            float all = 0f; foreach (AnimationState s in _anim) if (s.enabled) all += s.weight;
            return Mathf.Clamp01(down / all);
        }

        // An attack is playing: the strike envelope rises while one is active (from the clip names).
        bool Attacking()
        {
            if (_anim == null) return false;
            foreach (AnimationState s in _anim)
            {
                if (!s.enabled || s.weight < 0.5f) continue;
                var n = s.name;
                if (n.Contains("Attack") || n.Contains("Punch") || n.Contains("Shoot") || n.Contains("Thrust") || n.StartsWith("Ult_")) return true;
            }
            return false;
        }

        // The clip tour measures frozen frames: with the timer running, the same frame put the tail somewhere else in every build
        // (Talvo read 75, 117 and 595). Set, the tail, jaw and wings stand at this time, with no sway left over from moving.
        public static float? HoldTime;

        void LateUpdate()
        {
            if (!OwnPlaying()) foreach (var f in _fix)
            {
                if (f.T == null) continue;
                var q = f.T.localRotation; var p = f.T.localPosition;
                if (q.Equals(f.LastR) && p.Equals(f.LastP)) continue;   // no clip wrote it: already in the hero's rest frame
                f.T.localRotation = f.LastR = f.D * q;
                var travel = p - f.T0; var turned = f.D * travel;
                f.T.localPosition = f.LastP = f.T1 + (f.Hips ? Vector3.Lerp(turned, travel, Laying()) : turned);
            }
            float dt = Mathf.Max(1e-4f, Time.deltaTime), t = Time.time + _phase;
            _strike = Mathf.MoveTowards(_strike, Attacking() ? 1f : 0f, dt * 4f);
            // tail: a damped spring driven by sideways body motion, plus a travelling idle wave
            var v = (transform.position - _lastPos) / dt; _lastPos = transform.position;
            float side = Vector3.Dot(v, transform.right);
            _swayVel += (-side * 0.08f - _sway) * 30f * dt; _swayVel *= Mathf.Exp(-6f * dt); _sway += _swayVel * dt;
            if (HoldTime is float held) { t = held; _sway = _swayVel = 0f; _strike = Attacking() ? 1f : 0f; }
            for (int i = 0; i < _tail.Length; i++)
            {
                if (_tail[i] == null) continue;
                float k = (i + 1f) / _tail.Length;
                float yaw = (6f + 6f * k) * Mathf.Sin(t * 3.2f - i * 0.7f) + _sway * 40f * k + 18f * k * _strike * Mathf.Sin(t * 9f - i);
                float pitch = 3f * Mathf.Sin(t * 2.1f - i * 0.5f);
                _tail[i].localRotation = _tailRest[i] * Quaternion.Euler(pitch, yaw, 0f);
            }
            if (_jaw != null)
                _jaw.localRotation = _jawRest * Quaternion.Euler(3f + 2f * Mathf.Sin(t * 2f) + 24f * _strike, 0f, 0f);
            if (_wingL != null) _wingL.localRotation = _wingLRest * Quaternion.Euler(3f * Mathf.Sin(t * 5f + 1f), 14f * Mathf.Sin(t * 5f), 0f);
            if (_wingR != null) _wingR.localRotation = _wingRRest * Quaternion.Euler(3f * Mathf.Sin(t * 5f + 1f), -14f * Mathf.Sin(t * 5f), 0f);
        }
    }
}
