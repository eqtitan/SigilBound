// Tappable cosmetic props (owner-approved screenshot review, stages D and F): fire bowls, braziers, torches, lanterns and
// crystals flare when tapped: the flame (or the crystal's glow) bursts, sparks rise, a warm light pulses (Medium and up)
// and a soft cue plays. Cosmetic only: nothing in the game state changes, and a tap only counts where no UI was drawn
// (Ui.OverUi) and the finger did not drag. Every glowing kit prop is tappable wherever it stands (SceneryKit.Place
// registers it); three scenes also get two fire bowls of their own, set on open ground the camera shows (anchors in
// screen fractions, Core/TapPropRules): Home (landscape, right of the team), the Sigil Forge battle and the Titan arena.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class TapProps : MonoBehaviour
    {
        public enum Kind { Fire, Crystal }
        sealed class Prop { public Transform T; public Kind K; public float Flare; public Light L; public ParticleSystem Ps; public Transform Flame; public Vector3 FlameScale; }

        static TapProps _i;
        // The battle scene BattleController is in (Forge, Titan) or None; Home is read from the arena's team camera.
        public static TapPropRules.Scene Battle;
        public static int Taps { get; private set; }   // the smoke tour logs it
        readonly List<Prop> _props = new List<Prop>();
        readonly List<GameObject> _bowls = new List<GameObject>(), _pillars = new List<GameObject>();
        Arena _arena; TapPropRules.Scene _placed = TapPropRules.Scene.None; float _stable; Vector3 _camPos; Quaternion _camRot;
        Vector2 _down; float _downAt; bool _press;

        public static void Attach(Arena a) { _i = a.gameObject.AddComponent<TapProps>(); _i._arena = a; }

        // Every glowing kit prop (SceneryKit.Place) and the fire bowls: tappable while they exist.
        public static void Register(Transform t, string mesh)
        {
            if (_i == null || t == null) return;
            if (!TapPropRules.Tappable(mesh, out bool crystal)) return;
            _i._props.Add(new Prop { T = t, K = crystal ? Kind.Crystal : Kind.Fire });
        }

        // Smoke tour only: flares the scene's fire bowls (as a tap would) so a shot shows the flare; returns how many.
        public static int FlareBowls()
        {
            if (_i == null) return 0; int n = 0;
            foreach (var b in _i._bowls) { var p = b != null ? _i._props.Find(q => q.T == b.transform) : null; if (p != null) { _i.Flare(p); n++; } }
            return n;
        }
        public static int BowlCount => _i == null ? 0 : _i._bowls.FindAll(b => b != null).Count;
        public static int PropCount => _i == null ? 0 : _i._props.Count;

        void Update()
        {
            _props.RemoveAll(p => p.T == null);
            PlaceBowls();
            HandleTap();
            int tier = Quality.I != null ? Quality.I.Tier : 2;
            foreach (var p in _props)
            {
                if (p.Flare <= 0) continue;
                p.Flare = Mathf.Max(0, p.Flare - Time.unscaledDeltaTime / TapPropRules.FlareSeconds);
                float k = TapPropRules.Pulse(1 - p.Flare);
                if (p.L != null) { p.L.enabled = tier >= 1 && p.Flare > 0; p.L.intensity = k * TapPropRules.LightPeak; }
                if (p.Flame != null) p.Flame.localScale = p.FlameScale * (1 + k * TapPropRules.FlameBurst);
            }
        }

        // ---------- the tap ----------
        void HandleTap()
        {
            if (Input.GetMouseButtonDown(0)) { _down = Input.mousePosition; _downAt = Time.unscaledTime; _press = true; }
            if (!_press || !Input.GetMouseButtonUp(0)) return;
            _press = false;
            Vector2 up = Input.mousePosition;
            if ((up - _down).magnitude > 14 * Ui.Scale || Time.unscaledTime - _downAt > 0.5f) return;   // a drag or a hold
            if (Ui.OverUi(new Vector2(up.x, UnityEngine.Screen.height - up.y))) return;                  // a button, panel or card
            var cam = _arena != null ? _arena.Cam : null; if (cam == null) return;
            Prop best = null; float bestD = TapPropRules.ReachDp * Ui.Scale;
            foreach (var p in _props)
            {
                if (!p.T.gameObject.activeInHierarchy) continue;
                var r = p.T.GetComponentInChildren<Renderer>(); if (r == null || !r.enabled) continue;
                var s = cam.WorldToScreenPoint(r.bounds.center); if (s.z <= 0) continue;
                // the prop's screen box, grown to at least the tap reach
                float d = Vector2.Distance(new Vector2(s.x, s.y), up) - ScreenRadius(cam, r.bounds) * 0.6f;
                if (d < bestD) { bestD = d; best = p; }
            }
            if (best != null) Flare(best);
        }

        static float ScreenRadius(Camera cam, Bounds b)
        {
            var a = cam.WorldToScreenPoint(b.center); var c = cam.WorldToScreenPoint(b.center + cam.transform.up * b.extents.magnitude);
            return Vector2.Distance(a, c);
        }

        void Flare(Prop p)
        {
            Taps++;
            p.Flare = 1;
            var r = p.T.GetComponentInChildren<Renderer>();
            Vector3 top = r != null ? new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z) : p.T.position + Vector3.up;
            Color c = p.K == Kind.Crystal ? Color.Lerp(r != null && r.sharedMaterials.Length > 1 ? r.sharedMaterials[1].color : new Color(0.8f, 0.6f, 1f), Color.white, 0.3f) : new Color(1f, 0.55f, 0.2f);
            if (p.L == null)
            {
                p.L = new GameObject("TapLight").AddComponent<Light>(); p.L.transform.SetParent(p.T, false);
                p.L.type = LightType.Point; p.L.range = TapPropRules.LightRange; p.L.shadows = LightShadows.None; p.L.enabled = false;
            }
            p.L.transform.position = top + Vector3.up * 0.2f; p.L.color = c;
            if (p.Ps == null) p.Ps = Sparks(p.T, c);
            p.Ps.transform.position = top; p.Ps.Play(); p.Ps.Emit(Quality.I != null && Quality.I.Tier == 0 ? 20 : 45);   // a stopped system does not move its sparks
            Sound.I?.Play(p.K == Kind.Crystal ? "lairChime" : "cast_flame", p.K == Kind.Crystal ? 0.35f : 0.4f, p.K == Kind.Crystal ? 1.2f : 1.1f);
        }

        static ParticleSystem Sparks(Transform parent, Color c)
        {
            var go = new GameObject("TapSparks"); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.playOnAwake = false; main.maxParticles = 90; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f); main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f); main.gravityModifier = -0.15f;
            main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, 0.5f));
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28; sh.radius = 0.15f; go.transform.rotation = Quaternion.Euler(-90, 0, 0);
            var em = ps.emission; em.rateOverTime = 0;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var add = Shader.Find("Legacy Shaders/Particles/Additive");
            var mat = add != null ? new Material(add) : Materials.Unlit(Color.white);
            mat.mainTexture = Scenery.MoteTex(false);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            return ps;
        }

        // ---------- the fire bowls of Home, the Sigil Forge and the Titan arena ----------
        TapPropRules.Scene CurrentScene()
        {
            if (Battle != TapPropRules.Scene.None) return Battle;
            return _arena != null && _arena.TeamView.HasValue && Ui.Landscape ? TapPropRules.Scene.Home : TapPropRules.Scene.None;
        }

        void PlaceBowls()
        {
            var scene = CurrentScene(); var cam = _arena != null ? _arena.Cam : null;
            if (cam == null) return;
            // wait until the camera has stood still for a moment (framing, team fit and intros move it), then place once
            bool moved = (cam.transform.position - _camPos).sqrMagnitude > 1e-4f || Quaternion.Angle(cam.transform.rotation, _camRot) > 0.1f;
            _camPos = cam.transform.position; _camRot = cam.transform.rotation;
            if (moved) _stable = 0; else _stable += Time.unscaledDeltaTime;
            if (scene == _placed && (_bowls.Count == 0 || _bowls[0] != null)) return;
            if (scene != TapPropRules.Scene.None && _stable < 0.3f) return;
            foreach (var b in _bowls) if (b != null) Destroy(b);
            foreach (var b in _pillars) if (b != null) Destroy(b);
            _bowls.Clear(); _pillars.Clear();
            _placed = scene;
            if (scene == TapPropRules.Scene.None) return;
            var parent = _arena.SceneryRoot; if (parent == null) return;
            foreach (var (vx, vy) in TapPropRules.Anchors(scene))
            {
                var ray = cam.ViewportPointToRay(new Vector3(vx, vy, 0));
                float t = ray.direction.y < -0.05f ? -ray.origin.y / ray.direction.y : float.MaxValue;
                Vector3 at;
                if (t <= TapPropRules.MaxDistance) at = ray.origin + ray.direction * t;   // on the floor
                else if (scene == TapPropRules.Scene.Titan)
                {
                    // no floor on screen (the camera looks up at the Titan): the bowl stands on a ruined pillar behind the heroes
                    var c = cam.transform.position;
                    at = ray.GetPoint(new Vector2(c.x, c.z).magnitude * TapPropRules.PillarBeyond);
                    if (at.y < TapPropRules.PillarMin || at.y > TapPropRules.PillarMax) continue;
                    var col = SceneryKit.Place(parent, "column0", parent.InverseTransformPoint(new Vector3(at.x, 0, at.z)), at.y / TapPropRules.PillarMeshHeight, Random.Range(0f, 360f), Scenery.RampMaterial, Scenery.EmberMaterial);
                    if (col != null) { col.name = "TapPillar"; _pillars.Add(col); }
                }
                else continue;                                           // above the horizon or too far: no ground there
                var go = SceneryKit.Place(parent, "brazier", parent.InverseTransformPoint(at), TapPropRules.BowlScale, Random.Range(0f, 360f), Scenery.RampMaterial, Scenery.EmberMaterial);
                if (go == null) continue;
                go.name = "TapBowl";
                _bowls.Add(go);
                var p = _props.Find(q => q.T == go.transform);
                if (p == null) { p = new Prop { T = go.transform, K = Kind.Fire }; _props.Add(p); }
                // its own small flame (ArenaReactor gives braziers one only on interactive arenas)
                var flame = new GameObject("TapFlame"); flame.transform.SetParent(go.transform, false);
                flame.transform.localPosition = new Vector3(0, 0.98f, 0);
                var q2 = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q2.GetComponent<Collider>());
                q2.name = "TapFlameQuad"; q2.transform.SetParent(flame.transform, false); q2.transform.localScale = new Vector3(0.42f, 0.6f, 1);
                q2.GetComponent<Renderer>().sharedMaterial = FlameMat();
                q2.AddComponent<Billboard>();
                p.Flame = flame.transform; p.FlameScale = Vector3.one;
            }
        }

        static Material _flameMat;
        static Material FlameMat()
        {
            if (_flameMat != null) return _flameMat;
            var add = Shader.Find("Legacy Shaders/Particles/Additive");
            _flameMat = add != null ? new Material(add) : Materials.Unlit(new Color(1f, 0.6f, 0.25f, 0.8f));
            _flameMat.mainTexture = Scenery.MoteTex(false);
            if (_flameMat.HasProperty("_TintColor")) _flameMat.SetColor("_TintColor", new Color(0.9f, 0.45f, 0.15f, 0.5f));
            return _flameMat;
        }

        // Faces the camera every frame (the bowls' flame).
        sealed class Billboard : MonoBehaviour
        {
            void LateUpdate() { var c = Camera.main; if (c != null) transform.rotation = Quaternion.LookRotation(transform.position - c.transform.position, Vector3.up); }
        }
    }
}
