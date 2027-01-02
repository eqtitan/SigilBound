// The 3D battlefield: camera, lights, sky backdrop, ground, the rune circle and chapter scenery.
// Battle positions and camera framing come from Core.BattleLayout (ported from three3d.mjs).
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class Arena : MonoBehaviour
    {
        public Camera Cam;
        public Light Sun, Fill;
        public SkyDisc Sky { get; private set; }   // the visible sun or moon of the arena last built (none for the Titan)
        GameObject _scenery;
        public Transform SceneryRoot => _scenery != null ? _scenery.transform : null;   // TapProps sets its fire bowls here
        string _camKey = BattleLayout.DefaultCamera; bool _framedBattle, _framedTitan; float _framedAspect;

        public static Vector3 ToUnity(V3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        public static Arena Create()
        {
            var a = new GameObject("Arena").AddComponent<Arena>();
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            a.Cam = camGo.AddComponent<Camera>();
            a.Cam.fieldOfView = 42; a.Cam.nearClipPlane = 0.1f; a.Cam.farClipPlane = 120;
            a.Cam.clearFlags = CameraClearFlags.SolidColor;
            camGo.transform.position = new Vector3(0, 7.2f, -9.6f);
            camGo.transform.LookAt(new Vector3(0, 0.9f, 1.1f));
            var sun = a.Sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.15f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48, -30, 0);
            var fill = a.Fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.35f; fill.color = new Color(0.6f, 0.7f, 1f);
            fill.transform.rotation = Quaternion.Euler(20, 150, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            a.SetPose(new Vector3(0, 7.2f, -9.6f), new Vector3(0, 0.9f, 1.1f), 42); // the rig's starting pose
            TapProps.Attach(a);   // tappable cosmetic props (stages D/F)
            return a;
        }

        // A full-screen menu (opaque painted backdrop) hides the arena: the camera keeps clearing the screen but
        // draws nothing and skips post-processing, so the 3D scene costs next to nothing behind it
        // (performance review #2). The menus are drawn over it as before.
        int _mask = ~0; bool _covered;
        public bool Covered => _covered;
        public void SetCovered(bool covered)
        {
            if (_covered == covered || Cam == null) return;
            _covered = covered;
            if (covered) { _mask = Cam.cullingMask; Cam.cullingMask = 0; } else Cam.cullingMask = _mask;
            PostFx.SetCovered(covered);
        }

        // ---------- camera rig ----------
        // The camera's pose = the framed view (_pose*), then the Titan's breathing tilt, then any cinematic
        // override (Titan intro, finishers), then the screen-shake offset (Vfx.ShakeOffset). LateUpdate
        // composes them, so nothing else writes the camera transform.
        Vector3 _posePos; Quaternion _poseRot = Quaternion.identity; float _poseFov = 42;
        float _breath, _ovW; public float BreathTarget;   // 0..1: the Titan winding up (BattleController)
        Vector3 _ovPos; Quaternion _ovRot = Quaternion.identity; float _ovFov = 42;
        public Vector3 BreathFocus;                        // where the breathing tilt looks (the Titan's head)
        // Screen shake (and Reduce motion, which turns it off) also scale the Titan's breathing tilt.
        public static float MotionScale => (Vfx.ShakeSetting?.Invoke() ?? "full") switch { "off" => 0f, "reduced" => 0.4f, _ => 1f };

        void SetPose(Vector3 pos, Vector3 target, float fov)
        {
            _posePos = pos; _poseRot = Quaternion.LookRotation(target - pos); _poseFov = fov;
            Cam.transform.position = pos; Cam.transform.rotation = _poseRot; Cam.fieldOfView = fov;
        }
        // A cinematic camera, blended in with weight w (0 = the battle view).
        // roll: a tilted (Dutch) angle in degrees, for the Titan's cinematics.
        public void Override(Vector3 pos, Vector3 lookAt, float fov, float w, float roll = 0f)
        {
            var d = lookAt - pos;
            _ovPos = pos; if (d.sqrMagnitude > 1e-4f) _ovRot = Quaternion.LookRotation(d, Quaternion.AngleAxis(roll, d.normalized) * Vector3.up); _ovFov = fov; _ovW = Mathf.Clamp01(w);
        }
        public void ClearOverride() => _ovW = 0;
        // The action camera (BattleController.ActionCam.cs): the pose while a unit acts, null at the battle view. near: its
        // framing against the battle view's (1 = the same), so a shake covers the same share of the screen from close up.
        public System.Func<(Vector3 eye, Vector3 look, float fov, float near)?> ShotFor;
        public Vector3 PosePosition => _posePos;
        public Quaternion PoseRotation => _poseRot;
        public float PoseFov => _poseFov;

        public float MenuShift; float _menuShift; // metres, x right
        public (Vector3 eye, Vector3 target, float fov)? TeamView;   // Home team camera (null = the usual menu view)
        void ComposeCamera()
        {
            // Breathing tilt: eases toward the target in ~0.35 s (time-based, frame-rate independent).
            _breath = Mathf.MoveTowards(_breath, _framedTitan ? Mathf.Clamp01(BreathTarget) : 0, Time.deltaTime / 0.35f);
            float b = Mathf.SmoothStep(0, 1, _breath) * MotionScale;
            var pos = _posePos + Vector3.down * 0.7f * b - (_poseRot * Vector3.forward) * 0.6f * b;
            if (pos.y < 0.4f) pos.y = 0.4f;
            // Compact landscape Home: the menu view slides sideways (eye and aim together) so the team stands clear of
            // the card column (App sets MenuShift from Core/HomeLayout.ShiftFor; in-house report build 207).
            // A battle view snaps back at once; Reduce motion snaps instead of sliding.
            if (_framedBattle || _framedTitan) _menuShift = 0f;
            else _menuShift = Access.ReduceMotion ? MenuShift : Mathf.MoveTowards(_menuShift, MenuShift, Time.deltaTime * 10f);
            pos += Vector3.right * _menuShift;
            var rot = b > 0 && BreathFocus != Vector3.zero ? Quaternion.Slerp(_poseRot, Quaternion.LookRotation(BreathFocus - pos), 0.3f * b) : _poseRot;
            float fov = _poseFov;
            // Home: the closer, lower team camera fitted between the side panels (App.TeamCamera.cs sets it).
            if (!_framedBattle && !_framedTitan && TeamView.HasValue)
            { pos = TeamView.Value.eye; rot = Quaternion.LookRotation(TeamView.Value.target - pos); fov = TeamView.Value.fov; }
            float shakeK = 1f;
            if (_framedBattle && ShotFor != null && ShotFor() is (Vector3, Vector3, float, float) shot)
            { pos = shot.eye; rot = Quaternion.LookRotation(shot.look - shot.eye); fov = shot.fov; shakeK = shot.near; }
            if (Access.ReduceMotion) ReducedOverride(ref pos, ref rot, ref fov);
            else if (_ovW > 0) { pos = Vector3.Lerp(pos, _ovPos, _ovW); rot = Quaternion.Slerp(rot, _ovRot, _ovW); fov = Mathf.Lerp(fov, _ovFov, _ovW); }
            // Titan cinematics keep the ground in frame (Faultline Leap, the final blow, Bedrock Hammer's low shot):
            // tilt down until the frame's bottom edge meets the ground within BattleLayout.GroundSeen metres.
            if (_framedTitan && _ovW > 0)
            {
                var f = rot * Vector3.forward;
                float pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
                float max = (float)BattleLayout.MaxPitchForGround(pos.y, fov);
                if (pitch > max) rot = Quaternion.AngleAxis((pitch - max) * _ovW, rot * Vector3.right) * rot;
            }
            SurfaceKit.Wind(!Access.ReduceMotion);
            SkyAmbient.Refresh(Quality.I != null ? Quality.I.Tier : 2, TownStands);
            SurfaceKit.Clouds((float)ArenaLife.CloudShade(Layout?.Light, Layout == null || Layout.Titan, Access.ReduceMotion));
            Cam.transform.position = pos + Vfx.ShakeOffset * shakeK; Cam.transform.rotation = rot; Cam.fieldOfView = fov;
        }

        // Settings > Accessibility > Reduce motion: a cinematic (Titan intro and moves, lair reveal) holds one still
        // shot instead of swinging, zooming or rolling: the pose it has once fully blended in, without the Dutch
        // roll, entered and left with a cut softened by a short dip (CutDip, drawn by OnGUI under the HUD).
        bool _held; Vector3 _heldPos; Quaternion _heldRot; float _heldFov;
        public static float CutDip { get; private set; }
        void ReducedOverride(ref Vector3 pos, ref Quaternion rot, ref float fov)
        {
            bool full = _ovW >= 0.999f;
            if (full && !_held)
            {
                _held = true; _heldPos = _ovPos; _heldFov = _ovFov; CutDip = 1f;
                var f = _ovRot * Vector3.forward; _heldRot = Quaternion.LookRotation(f, Vector3.up); // level horizon
            }
            else if (!full && _held) { _held = false; CutDip = 1f; }
            if (_held) { pos = _heldPos; rot = _heldRot; fov = _heldFov; }
            CutDip = Mathf.MoveTowards(CutDip, 0, Time.unscaledDeltaTime / 0.3f);
        }
        void OnGUI()
        {
            if (CutDip <= 0.01f || Event.current.type != EventType.Repaint) return;
            GUI.depth = 10; // under the HUD (App draws at depth 0)
            var keep = GUI.color; GUI.color = new Color(0, 0, 0, 0.55f * CutDip);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = keep;
        }

        // Menu view: the team lineup stands in front of a fixed camera.
        public void FrameMenu()
        {
            _framedBattle = false; _framedTitan = false; _ovW = 0; BreathTarget = 0; _breath = 0;
            SetPose(new Vector3(0, 7.2f, -9.6f), new Vector3(0, 0.9f, 1.1f), 42);
        }

        // Battle view: a camera preset (Three-quarter by default) at the closest distance that fits
        // the whole rune circle and the HUD tags on this screen's aspect ratio.
        public void FrameBattle(string camKey, bool titan)
        {
            _camKey = camKey; _framedBattle = true; _framedTitan = titan;
            _ovW = 0; BreathTarget = 0; // no cinematic override left over from the last fight (code review M4)
            _framedAspect = Cam.aspect;
            double aspect = Mathf.Max(0.2f, Cam.aspect);
            if (LineViewFor != null)
            {
                // The battle line's camera (BattleController.Bars.cs, Core BattleLine): fitted to the line-up, or the
                // shipped Titan view backed off for the team.
                var lv = LineViewFor((float)aspect);
                SetPose(lv.eye, lv.target, lv.fov);
                _viewTarget = lv.target;
            }
            else
            {
                // the usual presets, or a Titan-only view; campaign boss stages tilt up to show the lair (BattleLayout.BossView)
                var v = BattleLayout.View(camKey, aspect, titan, BossTilt && !titan);
                SetPose(ToUnity(v.Eye), ToUnity(v.Target), (float)v.Fov);
                _viewTarget = ToUnity(v.Target);
            }
            if (_ring != null) _ring.gameObject.SetActive(false);   // no rune ring under a battle (owner-approved battle layout)
            HideOccluders();
        }
        // The battle's camera for an aspect (set by the battle while it runs, null in the menus).
        public System.Func<float, (Vector3 eye, Vector3 target, float fov)> LineViewFor;
        // The battle line's camera again (after it backed off for a model at the screen edge), without re-hiding scenery.
        public void Reframe()
        {
            if (!_framedBattle || LineViewFor == null) return;
            var lv = LineViewFor(Mathf.Max(0.2f, Cam.aspect));
            SetPose(lv.eye, lv.target, lv.fov);
        }

        // Battles read by light, not glow (owner's reference, battle-reference-analysis.md; stages D/F, Core/BattleLight): a
        // bright warm key from the upper left of the battle camera, an ambient that lifts less (so the key's shadows read),
        // a lighter floor and shadows that reach the far enemies. The Titan's arena keeps its own light. RestoreLight puts
        // the arena's light back when the battle ends. BattleLight.Before (smoke-tour A/B) draws the pre-change light.
        Color _battleAmb, _battleSunCol; float _battleSun = -1, _battleShadow = 1, _battleShadowDist = -1; Quaternion _battleSunRot;
        // The lighter battle floor is set on the ground's own material (Scenery's GroundPaint / ArenaFloorPaint, one per painted
        // arena, used by that one renderer) and put back after the battle. A MaterialPropertyBlock gave the same colour but took
        // the biggest surface on screen out of the SRP Batcher on every battle frame (L374). The colour each material had before
        // the lift is kept here, so a lift is never applied twice (a cached paint reused by the next arena).
        static readonly List<(Material m, int id, Color c)> _floorLifted = new List<(Material, int, Color)>();
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");
        static void RestoreFloor()
        {
            foreach (var (m, id, c) in _floorLifted) if (m) m.SetColor(id, c);
            _floorLifted.Clear();
        }
        public void BrightenBattle(bool titan)
        {
            _battleSun = -1;   // the arena was just built with its own light: nothing to put back from the last battle
            RestoreFloor();    // ...except a floor lift whose battle never ended here (its material may be the cached paint again)
            NightLights.MoonPool = 0f; _revealLit = false; RestoreSky();   // no moon pool unless this battle's light turns it on below (a new arena: its own fog)
            if (titan) return;
            bool before = !BattleLight.LightOn;
            _battleAmb = RenderSettings.ambientLight;
            RenderSettings.ambientLight = new Color((float)BattleLight.Ambient(_battleAmb.r, before), (float)BattleLight.Ambient(_battleAmb.g, before), (float)BattleLight.Ambient(_battleAmb.b, before));
            _battleSun = Sun != null ? Sun.intensity : 0;
            if (Sun != null)
            {
                _battleSunRot = Sun.transform.rotation; _battleSunCol = Sun.color; _battleShadow = Sun.shadowStrength;
                Sun.intensity = (float)(before ? BattleLight.KeyBefore(_battleSun) : BattleLight.Key(_battleSun));
                Sun.transform.rotation = before ? Quaternion.Euler(48f, 35f, 0) : Quaternion.Euler(BattleLight.KeyPitch, BattleLight.KeyYaw, 0);
                if (!before)
                {
                    var w = BattleLight.KeyWarm;
                    Sun.color = Color.Lerp(_battleSunCol, new Color((float)w[0], (float)w[1], (float)w[2]), (float)BattleLight.KeyWarmMix);
                    Sun.shadowStrength = (float)BattleLight.ShadowStrength;
                }
            }
            if (before) return;
            // shadows out to the far enemies at this camera (Medium's 16 m stopped short of them)
            int tier = Quality.I != null ? Quality.I.Tier : 2;
            float camDist = Vector3.Distance(Cam.transform.position, ToUnity(BattleLayout.Centre));
            _battleShadowDist = SetShadowDistance(BattleLight.ShadowDistance(tier, camDist));
            // by night a stronger floor lift and the soft moonlit pool under the fight (Core/BattleLight, review A3)
            bool night = Light != null && BattleLight.NightLook(Light.Night, Layout?.Biome?.DarkSky ?? false);
            NightLights.MoonPool = night ? 1f : 0f;
            // a lighter floor: the ground's albedo raised on its own material (see _floorLifted), the same colour on every tier
            if (_scenery)
                foreach (var r in _scenery.GetComponentsInChildren<Renderer>(false))
                {
                    if (r.gameObject.name != "Ground") continue;   // the field and the arena floor (its second material, L432)
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        int id = m.HasProperty(BaseColorId) ? BaseColorId : m.HasProperty(ColorId) ? ColorId : -1;
                        if (id == -1 || _floorLifted.Exists(f => f.m == m)) continue;
                        var c = m.GetColor(id);
                        _floorLifted.Add((m, id, c));
                        m.SetColor(id, new Color((float)BattleLight.Floor(c.r, night), (float)BattleLight.Floor(c.g, night), (float)BattleLight.Floor(c.b, night), c.a));
                    }
                }
        }
        public void RestoreLight()
        {
            if (_battleSun < 0) return;
            RevealLight(false);   // first: it puts back the battle's key and ambient, which the lines below then restore
            RenderSettings.ambientLight = _battleAmb;
            if (Sun != null && BattleLight.LightOn) { Sun.color = _battleSunCol; Sun.shadowStrength = _battleShadow; }
            if (Sun != null) { Sun.intensity = _battleSun; Sun.transform.rotation = _battleSunRot; }
            if (_battleShadowDist >= 0) { SetShadowDistance(_battleShadowDist); _battleShadowDist = -1; }
            RestoreFloor();
            NightLights.MoonPool = 0f;
            _battleSun = -1;
        }
        // The lair reveal by night (Core/BattleLight, review A3): the fog pushed back, the lair's rim light, the key and the ambient
        // raised and the painted sky and ridges lightened while the reveal plays, all put back when it ends. Nothing by day,
        // nothing new on any tier (the rim light is the lair's own; the sky colour is set on its own materials and restored).
        Light _lairRim; float _rimI, _rimRange, _fogS, _fogE, _revKey; Color _revAmb; bool _revealLit;
        static readonly List<(Material m, int id, Color c)> _skyLifted = new List<(Material, int, Color)>();
        static void RestoreSky()
        {
            foreach (var (m, id, c) in _skyLifted) if (m) m.SetColor(id, c);
            _skyLifted.Clear();
        }
        public void RevealLight(bool on)
        {
            if (on == _revealLit) return;
            if (on && (Light == null || !Light.Night || !BattleLight.LightOn)) return;
            _revealLit = on;
            var react = _scenery ? _scenery.GetComponent<ArenaReactor>() : null;
            if (react != null) react.LightChanging();   // a storm flash ends on the old light first
            RevealLightSet(on);
            if (react != null) react.Rebase();          // its flashes now start from this light, and after the reveal from the battle's
        }
        void RevealLightSet(bool on)
        {
            if (!on)
            {
                RenderSettings.fogStartDistance = _fogS; RenderSettings.fogEndDistance = _fogE;
                RenderSettings.ambientLight = _revAmb;
                if (Sun != null) Sun.intensity = _revKey;
                if (_lairRim != null) { _lairRim.intensity = _rimI; _lairRim.range = _rimRange; }
                RestoreSky();
                return;
            }
            _fogS = RenderSettings.fogStartDistance; _fogE = RenderSettings.fogEndDistance;
            RenderSettings.fogStartDistance = _fogS * (float)BattleLight.RevealFogK; RenderSettings.fogEndDistance = _fogE * (float)BattleLight.RevealFogK;
            _revAmb = RenderSettings.ambientLight;
            float ak = (float)BattleLight.RevealAmbScale(Mathf.Max(_revAmb.r, Mathf.Max(_revAmb.g, _revAmb.b)));   // hue kept, brightest channel capped
            RenderSettings.ambientLight = new Color(_revAmb.r * ak, _revAmb.g * ak, _revAmb.b * ak, _revAmb.a);
            if (Sun != null) { _revKey = Sun.intensity; Sun.intensity = _revKey * (float)BattleLight.RevealKeyK; }
            if (_lairRim != null) { _rimI = _lairRim.intensity; _rimRange = _lairRim.range; _lairRim.intensity = _rimI * (float)BattleLight.RevealRimK; _lairRim.range = _rimRange * (float)BattleLight.RevealRimRangeK; }
            // the painted sky dome and arcs ("Sky", "SkyDome", "SkyRidge*"; not the moon, stars or the sun's glow)
            if (_scenery)
                foreach (var r in _scenery.GetComponentsInChildren<Renderer>(false))
                {
                    string n = r.gameObject.name;
                    if (n != "Sky" && n != "SkyDome" && !n.StartsWith("SkyRidge")) continue;
                    var m = r.sharedMaterial; if (m == null) continue;
                    int id = m.HasProperty(BaseColorId) ? BaseColorId : m.HasProperty(ColorId) ? ColorId : -1;
                    if (id == -1 || _skyLifted.Exists(f => f.m == m)) continue;
                    var c = m.GetColor(id); _skyLifted.Add((m, id, c));
                    float k = (float)BattleLight.RevealSkyK;
                    m.SetColor(id, new Color(c.r * k, c.g * k, c.b * k, c.a));
                }
        }
        // Sets the pipeline's shadow distance and returns the previous one.
        static float SetShadowDistance(float d)
        {
#if SB_URP
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
            { float old = urp.shadowDistance; urp.shadowDistance = d; return old; }
#endif
            float prev = QualitySettings.shadowDistance; QualitySettings.shadowDistance = d; return prev;
        }

        // Scenery that would block the battle from this camera (low presets such as Cinematic can sit
        // inside a rock or behind a tree): hide every prop the camera is inside or near, or that cuts a
        // sight line from the camera to the battle circle (its centre, its left/right/front edges and
        // head height). Restored when the camera changes. Ground, sky, water and the rune circle stay.
        readonly List<Renderer> _hidden = new List<Renderer>(); Vector3 _viewTarget;
        static readonly float[] OccluderRings = { 0.55f, 1.12f, 1.5f };   // the battle line reaches past the old ring (6 m lane)
        void HideOccluders()
        {
            Unhide(_hidden);
            if (!_scenery || !_framedBattle) { Remerge(); return; }
            Vector3 eye = Cam.transform.position;
            var c = _viewTarget;
            Vector3 right = Vector3.Cross(Vector3.up, (c - eye).normalized).normalized;
            // Sight lines to the whole battle ring (where every hero stands, plus a margin for the
            // name tags above them): centre, two rings of points, at foot, chest and tag height.
            var targets = new List<Vector3> { c };
            var ctr = ToUnity(BattleLayout.Centre);
            foreach (float k in OccluderRings)
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * Mathf.PI / 8f;
                    var p = ctr + new Vector3(Mathf.Cos(ang) * (float)BattleLayout.Rx * k, 0, Mathf.Sin(ang) * (float)BattleLayout.Rz * k);
                    foreach (float h in new[] { 0.3f, 1.2f, 2.4f }) targets.Add(p + Vector3.up * h);
                }
            HideBetween(new[] { eye }, targets, null);
            // which props the battle camera hid, by name and place (L450: compare Low with High in player.log)
            var hid = new System.Text.StringBuilder();
            foreach (var r in _hidden) if (r) hid.Append($" {r.gameObject.name}@{r.bounds.center.x:0.0},{r.bounds.center.z:0.0}{(r.GetComponentInParent<SceneryMerge>() != null ? "m" : "")}");
            Debug.Log($"SBHIDE battle tier={(Quality.I != null ? Quality.I.Tier : -1)} eye={eye.x:0.0},{eye.y:0.0},{eye.z:0.0} hidden={_hidden.Count}:{hid}");
        }

        static void Unhide(List<Renderer> hidden)
        {
            foreach (var r in hidden) if (r) r.enabled = true;
            hidden.Clear();
        }

        // Low: after a hide pass (or its undoing) the merged groups are rebuilt from the pieces still shown, so a camera-hidden
        // piece hides on Low exactly as on High (Scenery.MergeLow, review A2 round 17, L446).
        void Remerge()
        {
            if (_scenery && _scenery.GetComponentInChildren<SceneryMerge>() != null) Scenery.MergeLow(_scenery.transform);
        }

        // Hides scenery that sits within 1.2 m of an eye or cuts a sight line from any eye to any target
        // (ground, sky, water, the ring and far backdrop stay). keep: the subject's base (the lair landmark):
        // renderers centred within 3.5 m of it (the landmark, its bell, lamp or wheel) are never hidden.
        void HideBetween(Vector3[] eyes, List<Vector3> targets, Vector3? keep)
        {
            foreach (var r in _scenery.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                string n = r.gameObject.name;
                if (n == "Ground" || n.StartsWith("Sky") || n.StartsWith("Water") || n.StartsWith("Circle") || n.StartsWith("Rune") || n.StartsWith("Shaft")) continue;
                if (r.GetComponent<LowMergeParts>() != null) continue;   // Low's merged group: its pieces are tested one by one (L446)
                bool Blocks(Bounds b)
                {
                    if (b.extents.magnitude > 18f) return false; // sky domes, backdrop hills far away
                    if (b.max.y < 0.15f) return false;            // flat ground decals never block
                    if (keep.HasValue && new Vector2(b.center.x - keep.Value.x, b.center.z - keep.Value.z).sqrMagnitude < 3.5f * 3.5f) return false; // the landmark and its parts
                    foreach (var eye in eyes)
                    {
                        if (b.SqrDistance(eye) < 1.2f * 1.2f) return true;
                        var bb = b; bb.Expand(0.25f);
                        foreach (var t in targets)
                        {
                            var d = t - eye; float len = d.magnitude;
                            if (bb.IntersectRay(new Ray(eye, d / len), out float hit) && hit < len - 0.45f) return true;
                        }
                    }
                    return false;
                }
                if (Blocks(r.bounds)) { r.enabled = false; _hidden.Add(r); }
            }
            Remerge();   // Low: the merged groups without the pieces just hidden (L446)
        }

        // Hero page (App.HeroCamera): hide every prop within `radius` m of the hero (nothing stands on, beside or right
        // behind them, where the studio card goes) and every prop cutting the sight line from `eye` to the hero's feet,
        // chest or head. Its own list, so the battle's occluder hiding never re-enables these; null restores them.
        // Runs only when the hero, camera or arena changes (the key), not every frame.
        readonly List<Renderer> _stageHidden = new List<Renderer>(); string _stageKey = "";
        public void ClearStage(Vector3? hero, Vector3 eye, float height, float radius)
        {
            string key = hero.HasValue && _scenery
                ? $"{_scenery.GetInstanceID()}|{_scenery.transform.childCount}|{hero.Value.x:0.0}|{hero.Value.z:0.0}|{eye.x:0.0}|{eye.y:0.0}|{eye.z:0.0}|{radius:0.0}" : "";
            if (key == _stageKey) return;
            _stageKey = key;
            Unhide(_stageHidden);
            if (key == "") { Remerge(); return; }
            var h = hero.Value;
            var targets = new[] { h + Vector3.up * 0.2f, h + Vector3.up * (height * 0.55f), h + Vector3.up * height };
            foreach (var r in _scenery.GetComponentsInChildren<Renderer>(false))
            {
                if (!r.enabled) continue;
                string n = r.gameObject.name;
                if (n == "Ground" || n.StartsWith("Sky") || n.StartsWith("Water") || n.StartsWith("Circle") || n.StartsWith("Rune") || n.StartsWith("Shaft")) continue;
                if (r.GetComponent<LowMergeParts>() != null) continue;   // Low's merged group: its pieces are tested one by one (L446)
                bool Hides(Bounds b)
                {
                    if (b.extents.magnitude > 18f || b.max.y < 0.15f) return false;   // sky, far hills, flat decals
                    float dx = Mathf.Max(0, Mathf.Abs(b.center.x - h.x) - b.extents.x), dz = Mathf.Max(0, Mathf.Abs(b.center.z - h.z) - b.extents.z);
                    if (dx * dx + dz * dz < radius * radius) return true;
                    var bb = b; bb.Expand(0.25f);
                    foreach (var t in targets)
                    {
                        var d = t - eye; float len = d.magnitude;
                        if (len > 0.01f && bb.IntersectRay(new Ray(eye, d / len), out float hit) && hit < len) return true;
                    }
                    return false;
                }
                if (Hides(r.bounds)) { r.enabled = false; _stageHidden.Add(r); }
            }
            Remerge();
        }

        // The lair reveal's low camera path: hide scatter between its eyes and the landmark (base, middle, top).
        // FrameBattle (called when the reveal ends) puts them back and hides the battle view's own occluders.
        public void ClearSightForReveal(Vector3[] eyes, Vector3 landmark, float top)
        {
            Unhide(_hidden);
            if (!_scenery) return;
            var targets = new List<Vector3>();
            foreach (float k in new[] { 0.1f, 0.5f, 0.9f })
                foreach (float dx in new[] { -1.5f, 0f, 1.5f }) targets.Add(landmark + new Vector3(dx, top * k, 0));
            HideBetween(eyes, targets, landmark + Vector3.up * 0.5f);
        }

        void LateUpdate()
        {
            // Light shafts: Ultra only, slowly breathing.
            if (_shafts != null)
            {
                bool on = Quality.I != null && Quality.I.Tier == 3;
                if (_shafts.activeSelf != on) _shafts.SetActive(on);
                if (on) for (int i = 0; i < _shaftMats.Count; i++) { var c = _shaftMats[i].color; c.a = 0.07f + 0.035f * Mathf.Sin(Time.time * (0.4f + i * 0.13f) + i * 1.7f); _shaftMats[i].color = c; }
            }
            // Re-fit when the screen changes shape (rotation, split screen, foldables).
            if (_framedBattle && Mathf.Abs(Cam.aspect - _framedAspect) > 0.01f) FrameBattle(_camKey, _framedTitan);
            ComposeCamera(); PostFx.Tick();
            if (Sky != null) Sky.Follow(Cam);   // the sun stays "at infinity" wherever the camera went this frame
        }

        public void Show(bool on)
        {
            Cam.gameObject.SetActive(true);
            if (_scenery) _scenery.SetActive(on);
        }

        // interactive: a campaign boss stage or the Titan; the backdrop answers the fight (ArenaReactor).
        // stage: the stage within the chapter (0-5) for a campaign battle, -1 otherwise: picks the route stop
        // (Core.StoryScenes) and its time of day. hard: Hard mode, the same stops by night.
        // The generated layout of the arena last built (Core/SceneGen): the lair reveal reads its landmark from it.
        public SceneLayout Layout { get; private set; }
        // The light of the arena last built (Core/SceneGen.LightOf): band, direction, disc (ShotsMode logs it).
        public SceneLight Light { get; private set; }

        // A campaign boss stage (stage 6 of a chapter, Normal and Hard): FrameBattle uses the tilted views.
        public bool BossTilt { get; private set; }

        static readonly int FillDirId = Shader.PropertyToID("_SigilFillDir"), FillColorId = Shader.PropertyToID("_SigilFillColor");
        static readonly int EdgeId = Shader.PropertyToID("_SigilEdge"), LiftId = Shader.PropertyToID("_SigilLift");

        // Step 149: the menus' arena is kept (hidden) while a battle is fought and shown again when it ends, instead of being
        // generated and static-batched again: going back to Home cost a 100 ms frame on the owner's S26+ (build 299). Kept
        // only while the chapter, tier and the sky's place (to 3 degrees of sun height, 5 of its bearing) are the same and for
        // ten minutes at most, so the hour's colours never go stale. PerfLog.Spread off = the old rebuild every time.
        GameObject _menuScenery; string _menuKey; float _menuBuilt; int _menuPaint; SceneLayout _menuLayout; SkyDisc _menuSky; Transform _menuRing;
        GameObject _menuShafts; readonly List<Material> _menuShaftMats = new List<Material>();
        const float MenuKeepSeconds = 600f;
        static string MenuKey(int chapter, int tier, SceneLight li) =>
            $"{chapter}|{tier}|{Mathf.RoundToInt(li.SkyElevation / 3f)}|{Mathf.RoundToInt(li.SunYaw / 5f)}|{Mathf.RoundToInt(li.SunPitch / 3f)}|{li.Night}|{li.DiscMoon}";

        public bool TownStands;   // the home town is up (TownView): its own flat light
        public System.Action BeforeBuild;   // the home town puts the arena's light back before a new arena reads or sets it (TownView)
        public void Build(int chapter, bool titan, bool interactive = false, int stage = -1, bool hard = false)
        {
            BeforeBuild?.Invoke();
            long t0 = PerfLog.Now;
            BossTilt = !titan && stage == GameData.StagesPerChapter - 1;
            var set = titan || stage < 0 ? null : StoryScenes.Of(chapter, stage);
            int tier = Mathf.Clamp(Quality.I == null ? 2 : Quality.I.Tier, 0, 3);
            // The procedural scene (CAMPAIGN_SCENES_PLAN.md): campaign stops, and the chapter's ground for other modes.
            // The real sky (Core/SolarClock): the device's clock and coarse place, or the tour's fixed moment (SkySun).
            SkySun.Refresh();
            var li = Light = SceneGen.LightOf(chapter, stage, hard, titan);
            if (!PerfLog.Spread && _menuScenery) { if (_scenery == _menuScenery) _scenery = null; Destroy(_menuScenery); _menuScenery = null; }
            string menuKey = PerfLog.Spread && !titan && stage < 0 && !interactive && !hard ? MenuKey(chapter, tier, li) : null;
            bool reuse = menuKey != null && _menuScenery && _menuKey == menuKey && Time.unscaledTime - _menuBuilt < MenuKeepSeconds
                         && _menuPaint == Scenery.PaintVersion; // a battle arena in between repainted: the kept one's materials are gone (magenta)
            Layout = titan ? null : reuse ? _menuLayout : SceneGen.Generate(chapter, stage, hard, tier);
            var mood = li.Mood; float dusk = li.Dusk, fogK = li.FogK;
            bool night = li.Night;
            PostFx.SetArena(chapter, titan, true, night); // per-arena colour grade (postfx2 presets), cooler by night
            if (_scenery) { if (_scenery == _menuScenery) _scenery.SetActive(false); else Destroy(_scenery); }
            if (_menuScenery && menuKey != null && !reuse) { Destroy(_menuScenery); _menuScenery = null; } // a new menu arena replaces the kept one
            if (reuse) { _scenery = _menuScenery; _scenery.SetActive(true); }
            else _scenery = new GameObject("Scenery");
            var (top, bottom, ground, prop) = titan ? (Palette.Hex((Quality.I != null ? Quality.I.Tier : 2) <= 0 ? TitanLight.SkyTopLow : TitanLight.SkyTop), Palette.Hex(TitanLight.SkyLow), Palette.Hex(TitanLight.Ground), Palette.Hex("#100606")) : Palette.Scene(chapter);
            // A land with its own daytime sky wears it while the sun is up (the real sun can stand at noon over an evening palette).
            Color ownTop = default, ownHorizon = default;
            if (li.HasLook && !titan && !li.DesignNight && Biomes.Of(chapter) is Biome own && own.DaySkyTop != null)
            {
                float day = (float)BackdropLook.DaySky(li.SkyElevation);
                ownTop = Color.Lerp(top, Palette.Hex(own.DaySkyTop), day); ownHorizon = Color.Lerp(bottom, Palette.Hex(own.DaySkyBottom), day);
                top = ownTop; bottom = Color.Lerp(bottom, Palette.Hex(own.DayAir), day);
            }
            if (!titan && dusk > 0)
            {
                // Later stops drift toward dusk inside the chapter palette: the horizon toward the theme's shadow colour.
                var sil = Scenery.ShadowColor(chapter, false);
                bottom = Color.Lerp(bottom, sil * 1.6f, dusk);
                top = Color.Lerp(top, top * 0.55f, night ? 0.7f : dusk);
            }
            // Under the real sky the sky's own colours follow the hour (Core/SkyColors): the stage palette by day, warm
            // horizons through golden hour, dusk and dawn, deep blue to indigo with faint stars by night (none on Low). The
            // painted sky, the ridges' haze, the dome and the clear colour all take them (no seam between layers, L062).
            Color skyH = default, skyT = default; float stars = 0f;
            if (li.HasLook && !titan)
            {
                bool storm = Scenery.Stormy(chapter, false);
                Color dayH = ownHorizon != default ? ownHorizon : bottom, dayT = ownTop != default ? ownTop : top;
                var (h, z) = SkyColors.Of(li.SkyElevation, new Rgb(dayH.r, dayH.g, dayH.b), new Rgb(dayT.r, dayT.g, dayT.b), storm);
                skyH = new Color((float)h.R, (float)h.G, (float)h.B); skyT = new Color((float)z.R, (float)z.G, (float)z.B);
                stars = (float)SkyColors.Stars(li.SkyElevation, tier, storm);
            }
            Cam.backgroundColor = skyT != default ? skyT : top;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = bottom;
            // Fog per theme: thicker over marsh, fen, barrow and storm, clearer over the badlands (the battle camera sits ~19 m out).
            var (fogNear, fogFar) = Scenery.FogRange(chapter, titan);
            RenderSettings.fogStartDistance = fogNear * fogK; RenderSettings.fogEndDistance = fogFar * fogK;
            bool lair = set != null && stage == GameData.StagesPerChapter - 1;
            // Hero exposure stays constant (art review M2): the ambient and sun keep a floor on every stop, night included;
            // the mood darkens the world's albedo (SceneLight.WorldTint, painted into the ground and the ramps) and the sky.
            // Under the real sky (SceneLight.Look, Core/SkyLook) the band sets the strengths and tints: daylight at noon, warm
            // and low at dawn and dusk, cool and dim by moonlight (L060). The stage palette still shows through a little.
            bool band = li.HasLook && !titan, bandSun = band && !li.DesignNight;
            var lk = li.Look;
            RenderSettings.ambientLight = (band ? Color.Lerp(Color.Lerp(bottom, Color.white, 0.35f), new Color(lk.AmbR, lk.AmbG, lk.AmbB), 0.55f) : Color.Lerp(bottom, Color.white, 0.35f)) * li.Ambient * (titan ? (float)TitanLight.AmbientK : 1f);
            if (Sun != null)
            {
                Sun.color = Color.Lerp(Color.white, Color.Lerp(bottom, Color.white, 0.4f), 0.35f);
                Sun.intensity = li.Sun * (titan ? (float)TitanLight.KeyK : 1f);
                if (bandSun) Sun.color = Color.Lerp(new Color(lk.SunR, lk.SunG, lk.SunB), Sun.color, 0.25f);
                else if (night) Sun.color = Color.Lerp(Sun.color, new Color(0.7f, 0.8f, 1f), 0.5f); // moonlight
                // time of day: the real sun's (or moon's) direction, or the authored drop along the route; the Titan keeps
                // its fixed sun (its cinematics and caldera sky were lit for it).
                Sun.transform.rotation = Quaternion.Euler(titan ? 48 : li.SunPitch, titan ? -30 : li.SunYaw, 0);
            }
            if (Fill != null)
            {
                // The real sun stands in front of the default camera (it faces the equator), so the heroes' camera side
                // would sit in shadow: the fill then comes from behind the camera, a little stronger. Authored light keeps
                // the old rim fill from the far side.
                bool front = li.Real && !titan;
                Fill.transform.rotation = front ? Quaternion.Euler(26, (float)SolarClock.CameraHeading + 12, 0) : Quaternion.Euler(20, 150, 0);
                Fill.intensity = front ? (li.DiscMoon ? 0.42f : 0.5f) : 0.35f;
                Fill.color = front ? new Color(0.72f, 0.8f, 1f) : new Color(0.6f, 0.7f, 1f);
            }
            // The heroes' front fill (L060): the character shaders light only from the main light and ambient, so the Fill
            // light above never reached a face. Under the real sky they add _SigilFillColor from _SigilFillDir (behind the
            // camera, the Fill's direction); authored light sets it to black. The Titan's arena has its own (Core/TitanLight).
            bool heroFill = li.HasLook && !titan && Fill != null;
            Shader.SetGlobalVector(FillDirId, heroFill ? -Fill.transform.forward : Vector3.up);
            Shader.SetGlobalColor(FillColorId, heroFill ? new Color(lk.FillR, lk.FillG, lk.FillB) * lk.Fill : Color.black);
            if (titan)
            {
                Shader.SetGlobalVector(FillDirId, -(Quaternion.Euler(TitanLight.FillPitch, TitanLight.FillYaw, 0) * Vector3.forward));
                Shader.SetGlobalColor(FillColorId, new Color((float)TitanLight.Fill[0], (float)TitanLight.Fill[1], (float)TitanLight.Fill[2]) * (float)TitanLight.FillK);
            }
            // Dark heroes read in every light (Core/BattleLight, L104): a key-side edge light by mood (off at night, where the
            // element edge glow takes over) and a lift of the darkest albedo. Not in the tour's "before".
            bool lightOff = !BattleLight.ShaderOn;
            Shader.SetGlobalFloat(EdgeId, lightOff ? 0f : (float)(titan ? TitanLight.Edge : BattleLight.Edge(li.Mood, li.Night, li.WorldTint)));
            Shader.SetGlobalFloat(LiftId, lightOff ? 0f : (float)BattleLight.Lift);
            // The sky's light (Core/SkyLight): from the colours the sky and the ground are painted with, for the menus' kept arena too.
            float sunYaw = li.DiscYaw * Mathf.Deg2Rad;
            SkyAmbient.Scene(skyT != default ? skyT : top, skyH != default ? skyH : bottom, titan ? Palette.Hex(TitanLight.Bounce) : ground, new Vector3(Mathf.Sin(sunYaw), 0, Mathf.Cos(sunYaw)));
            // The sky (painted clouds) and the distant ridges are painted arcs built with the scenery.
            if (reuse)
            {
                Sky = _menuSky; if (Sky != null) Sky.Follow(Cam);
                _ring = _menuRing; _shafts = _menuShafts; _shaftMats.Clear(); _shaftMats.AddRange(_menuShaftMats);
                SetRing((float)BattleLayout.Ring);
                _ring.gameObject.SetActive(false);   // no rune ring (owner-approved battle layout)
                HideOccluders();
                Debug.Log($"SBPERF arena menu ch{chapter}: kept scenery shown again, {PerfLog.Ms(t0):0.0} ms");
                return;
            }

            // Ground, water or lava, scatter, horizon silhouettes and motes (scenery.mjs themes).
            // Scatter density by tier; Ultra stays at High's count (budget pass after build 138: ~25k scenery triangles).
            float density = SceneGen.Density[tier];
            long tScenery = PerfLog.Now;
            Scenery.Build(_scenery.transform, chapter, titan, density, bottom, top, interactive, Sun, set, hard, Layout, skyH, skyT, stars);
            if (lair && night) LairRim(set, Scenery.ShadowColor(chapter, false));
            double msScenery = PerfLog.Ms(tScenery); long tBatch = PerfLog.Now;
            // Night battle lighting (step 151): C (real fire lights by tier, painted pools) + the night edge glow on characters.
            NightLights.Build(_scenery.transform, titan ? null : li, Sun, Cam, tier, !titan && (Layout?.Biome?.DarkSky ?? false));
            // Low (renderer budget 90): small, near-ground and far scenery folded into one renderer per group, after the night
            // lights have read their sources' own bounds (Scenery.MergeLow, SceneGen.MergeGroup, L429).
            int lowMerged = tier == 0 && !titan ? Scenery.MergeLow(_scenery.transform) : 0;
            StaticBatch(_scenery);
            // The land's small creatures (Core/ArenaLife; none on Low, on the Titan or behind the menus) and the clouds' shadows.
            if (menuKey == null && !titan) ArenaLifeView.Build(_scenery.transform, Layout);
            double msBatch = PerfLog.Ms(tBatch);
            // The visible sun or moon, along the light (after the static batch: it follows the camera every frame).
            Sky = titan ? null : SkyDisc.Build(_scenery.transform, li, skyH != default ? skyH : bottom, Scenery.Stormy(chapter, false));
            if (Sky != null) Sky.Follow(Cam);
            // The rune circle, after the static batch so it can grow with the line-up (SetRing): units stand inside
            // its rim (BattleLayout.Slot keeps every footprint in), the whole circle scaled about BattleLayout.Centre.
            _ring = new GameObject("CircleRing").transform; _ring.SetParent(_scenery.transform, false);
            _ring.position = new Vector3((float)BattleLayout.RimCx, 0, (float)BattleLayout.RimCz);
            var circle = GameObject.CreatePrimitive(PrimitiveType.Cylinder); circle.name = "Circle";
            Destroy(circle.GetComponent<Collider>());
            circle.transform.SetParent(_ring, false);
            circle.transform.localPosition = new Vector3(0, 0.005f, 0);
            circle.transform.localScale = new Vector3((float)BattleLayout.RimRx * 2, 0.002f, (float)BattleLayout.RimRz * 2);
            circle.GetComponent<Renderer>().sharedMaterial = CharacterView.Unlit(new Color(1, 1, 1, 0.05f));
            RuneRing(1.0f, 0.06f, new Color(1f, 0.81f, 0.42f, 0.55f));
            RuneRing(0.82f, 0.03f, new Color(1f, 0.85f, 0.5f, 0.3f));
            SetRing((float)BattleLayout.Ring);
            _ring.gameObject.SetActive(false);   // no rune ring (owner-approved battle layout): heroes stand on the arena floor
            HideOccluders(); // a re-built arena under an already framed camera
            Shafts(titan ? Palette.Hex("#ff9a5a") : Color.Lerp(bottom, new Color(1f, 0.95f, 0.8f), 0.7f));
            if (menuKey != null)
            {
                _menuScenery = _scenery; _menuKey = menuKey; _menuBuilt = Time.unscaledTime; _menuPaint = Scenery.PaintVersion; _menuLayout = Layout;
                _menuSky = Sky; _menuRing = _ring; _menuShafts = _shafts; _menuShaftMats.Clear(); _menuShaftMats.AddRange(_shaftMats);
            }
            Debug.Log($"SBPERF arena {(titan ? "titan" : menuKey != null ? "menu" : stage >= 0 ? "stage" : "mode")} ch{chapter}: {PerfLog.Ms(t0):0.0} ms (scenery {msScenery:0.0}: {Scenery.LastTiming}; static batch {msBatch:0.0}{(lowMerged > 0 ? $", low merge -{lowMerged} renderers" : "")})");
        }

        // A night lair's rim light: a cool moonlit point light in front of and above the landmark, so its
        // silhouette and upper faces read against the dark sky (owner check, build 138). One light, every tier.
        void LairRim(StageSet set, Color sil)
        {
            Piece main = null;
            foreach (var p in set.Pieces) if (!p.Far && (main == null || p.R * p.Scale > main.R * main.Scale)) main = p;
            if (main == null) return;
            var lm = Layout?.Landmark;   // where the generator put it
            if (lm != null) main = new Piece { X = lm.X, Z = lm.Z, Scale = lm.Scale, R = main.R };
            var l = new GameObject("LairRim").AddComponent<Light>();
            l.transform.SetParent(_scenery.transform, false);
            l.transform.position = new Vector3(main.X * 0.8f, 5.5f * main.Scale + 1.5f, main.Z - main.R - 2.5f);
            l.type = LightType.Point; l.range = 18f; l.intensity = 1.8f; l.shadows = LightShadows.None;
            l.color = Color.Lerp(Color.Lerp(sil, Color.white, 0.5f), new Color(0.72f, 0.82f, 1f), 0.6f);
            _lairRim = l;
        }

        // Ultra: a few soft light shafts slanting down from the sun's side onto the arena
        // (alpha-blended gradient quads; no extra passes). Toggled with the tier in LateUpdate.
        GameObject _shafts; readonly List<Material> _shaftMats = new List<Material>();
        static Texture2D _shaftTex;
        void Shafts(Color tint)
        {
            _shaftMats.Clear();
            _shafts = new GameObject("LightShafts");
            _shafts.transform.SetParent(_scenery.transform, false);
            if (_shaftTex == null)
            {
                _shaftTex = new Texture2D(32, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Shaft" };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 32; x++)
                {
                    float u = x / 31f * 2 - 1, v = y / 63f; // v = 0 on the ground, 1 towards the sun
                    float a = Mathf.Pow(1 - Mathf.Abs(u), 2.2f) * Mathf.SmoothStep(0, 1, Mathf.Clamp01(v / 0.6f)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - v) / 0.2f));
                    _shaftTex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                _shaftTex.Apply();
            }
            var sunDir = Sun != null ? Sun.transform.forward : new Vector3(0.4f, -0.7f, 0.5f).normalized;
            var rng = new System.Random(7);
            for (int i = 0; i < 4; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "Shaft"; q.transform.SetParent(_shafts.transform, false);
                float x = -4.5f + i * 3f + (float)rng.NextDouble(), z = 2.5f + (float)rng.NextDouble() * 4f, len = 14f;
                // Lay the quad along the light direction, centred above its landing spot, turned to the camera.
                var foot = new Vector3(x, 0, z);
                q.transform.position = foot - sunDir * (len * 0.5f);
                var toCam = Cam.transform.position - q.transform.position; toCam -= Vector3.Dot(toCam, sunDir) * sunDir;
                q.transform.rotation = Quaternion.LookRotation(-toCam.normalized, -sunDir);
                q.transform.localScale = new Vector3(1.4f + (float)rng.NextDouble() * 1.4f, len, 1);
                var m = Materials.Unlit(new Color(tint.r, tint.g, tint.b, 0.08f)); m.mainTexture = _shaftTex;
                _shaftMats.Add(m);
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            _shafts.SetActive(Quality.I != null && Quality.I.Tier == 3);
        }

        // Static batching: everything in the arena that never moves (ground, circle, scatter) is
        // combined per material; animated water/lava, boss-stage props that sway or flare, the
        // backdrop arcs (drawn in a fixed far-to-near order) and particles are left out.
        static void StaticBatch(GameObject root)
        {
            var still = new List<GameObject>();
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mr.GetComponent<SceneryWave>() != null) continue;
                if (mr.GetComponentInParent<SceneryMoves>() != null || mr.gameObject.name.StartsWith("Sky")) continue; // swaying props; the sorted backdrop
                if (mr.GetComponentInParent<SceneryMerge>() != null || mr.GetComponent<LowMergeParts>() != null) continue; // Low's merged pieces stay readable for each re-merge (L446)
                still.Add(mr.gameObject);
            }
            if (still.Count > 1) StaticBatchingUtility.Combine(still.ToArray(), root);
        }

        // The rune circle's scale (BattleLayout.Ring): the battle sets it from its line-up before framing the camera.
        Transform _ring;
        public void SetRing(float k)
        {
            if (_ring == null) return;
            _ring.localScale = new Vector3(k, 1, k);
        }

        // A glowing ellipse on the ground at `k` times the rim size.
        void RuneRing(float k, float width, Color c)
        {
            var go = new GameObject("RuneRing");
            go.transform.SetParent(_ring, false);
            var lr = go.AddComponent<LineRenderer>();
            const int n = 96;
            lr.positionCount = n; lr.loop = true; lr.useWorldSpace = false;
            lr.widthMultiplier = width; lr.sharedMaterial = CharacterView.Unlit(c);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2;
                lr.SetPosition(i, new Vector3(Mathf.Sin(a) * (float)BattleLayout.RimRx * k, 0.02f, Mathf.Cos(a) * (float)BattleLayout.RimRz * k)); // local to the ring (centred on BattleLayout.Centre)
            }
        }

        void Prop(PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_scenery.transform);
            go.transform.position = pos; go.transform.localScale = scale;
            if (euler.HasValue) go.transform.eulerAngles = euler.Value;
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        // Battle positions: inside the rune circle, allies along the near arc and enemies along the far arc,
        // 2.2 m apart (BattleLayout.Slot); everyone idles facing the centre.
        public static Vector3 Slot(bool ally, int index, int count) => ToUnity(BattleLayout.Slot(ally, index, count));
        public static Vector3 Slot(bool ally, int index, System.Collections.Generic.IList<double> widths, double maxWidth = 0) => ToUnity(BattleLayout.Slot(ally, index, widths, maxWidth));
        public static float FacingYaw(Vector3 p) => (float)BattleLayout.FacingCentreYaw(new V3(p.x, p.y, p.z));
    }
}
