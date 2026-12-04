// Hero page presentation (technical artist, 2026-12-04; owner goal: "players look at the heroes and are amazed"):
//   camera   a lower, longer-lens view fitted to the 3D strip of the hero page (DrawHero's stage), so the hero fills it
//            head to feet instead of standing small under the high menu camera; it follows the page as it scrolls.
//   light    a studio key (warm, upper left front) and a back kicker (cool, tinted by the hero's element) in the hero
//            shader (_SigilStudio, Shaders/SigilCharacterPainted.shader), independent of the real sky: the hero page looks
//            the same at noon and at midnight. Eased in and out so leaving the page does not pop.
//   backdrop a soft element-tinted halo behind the hero and a warm light pool at the feet (two unlit quads).
//   turntable after 8 s without a touch the hero turns slowly (12 deg/s); a touch stops it. Off with Reduce motion.
// Everything here is shut off by the screenshot tour's A/B switch (ShotsMode ShadeTour: HeroPresentationOff).
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        public const float HeroPitch = 7f, HeroFov = 28f;
        const float HeroIdleTurnAfter = 8f, HeroTurnSpeed = 12f;   // seconds untouched, degrees per second
        public static bool HeroPresentationOff;                    // ShotsMode ShadeTour "before" frames: the old hero page
        // DrawHero's 3D strip as an NDC box (x0, x1, y0, y1), converted while DrawHero runs: Ui.Offset is right only
        // inside the menu column's OnGUI (Updater.Overlay begins full width after it, so in Update it is 0; L155).
        Vector4? _heroStage;
        string _heroFitKey = "";
        float _studio, _heroTouchT, _heroTurn;
        GameObject _heroHalo, _heroPool;
        static readonly int StudioId = Shader.PropertyToID("_SigilStudio"), KeyDirId = Shader.PropertyToID("_SigilKeyDir"),
            KeyColId = Shader.PropertyToID("_SigilKeyColor"), KickDirId = Shader.PropertyToID("_SigilKickDir"), KickColId = Shader.PropertyToID("_SigilKickColor");

        bool HeroPage => Screen == ScreenId.Hero && _lineup.Count == 1 && _lineup[0] && !HeroPresentationOff && !_shotNoUi;

        // Called first thing in UpdateTeamCamera; true when the hero page owns the camera this frame.
        bool UpdateHeroCamera()
        {
            bool on = HeroPage && Arena != null && !Arena.Covered;
            UpdateStudioLight(on);
            UpdateBackdrop(on);
            if (!on || _heroStage == null) { _heroFitKey = ""; return false; }
            var v = _lineup[0];
            var b = _heroStage.Value;
            float scale = v.transform.lossyScale.y;
            float top = v.HeadTop ? Mathf.Max(0.8f, (v.HeadTop.position.y - v.transform.position.y) * 1.14f) : 1.8f * scale;
            float aspect = Arena.Cam.aspect;
            var p = v.Home;
            string key = $"{_lineupKey}|{b.x:0.000}|{b.y:0.000}|{b.z:0.000}|{b.w:0.000}|{aspect:0.000}|{top:0.00}";
            if (key != _heroFitKey || !Arena.TeamView.HasValue)
            {
                if (!_heroFitKey.StartsWith(_lineupKey + "|")) _heroTouchT = Time.unscaledTime;   // a new hero: the turntable waits again
                _heroFitKey = key;
                float w = 0.55f * scale;   // room for the turntable: arms and weapons swing out
                var pts = new List<V3>();
                foreach (float k in new[] { -w, w }) { pts.Add(new V3(p.x + k, 0, p.z)); pts.Add(new V3(p.x + k, top, p.z)); }
                var view = BattleLine.Fit(pts, 0, HeroPitch, HeroFov, Mathf.Max(0.2f, aspect), b.x, b.y, b.z, b.w);
                Arena.TeamView = (Arena.ToUnity(view.Eye), Arena.ToUnity(view.Target), HeroFov);
            }
            UpdateTurntable(v);
            return true;
        }

        void UpdateStudioLight(bool on)
        {
            _studio = Access.ReduceMotion ? (on ? 1f : 0f) : Mathf.MoveTowards(_studio, on ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            Shader.SetGlobalFloat(StudioId, _studio);
            if (_studio <= 0f && !on) { Shader.SetGlobalColor(KickColId, Color.black); return; }
            var el = _lineup.Count == 1 && _lineup[0] && _lineup[0].Unit != null ? Palette.Element(_lineup[0].Unit.El) : Color.white;
            Shader.SetGlobalVector(KeyDirId, new Vector3(-0.5f, 0.7f, -0.55f).normalized);       // upper left, in front of the hero
            Shader.SetGlobalColor(KeyColId, new Color(1.0f, 0.95f, 0.86f) * 1.35f);
            Shader.SetGlobalVector(KickDirId, new Vector3(0.6f, 0.45f, 0.75f).normalized);       // behind, right, above
            Shader.SetGlobalColor(KickColId, Color.Lerp(new Color(0.78f, 0.86f, 1f), el, 0.35f) * 1.5f * _studio);
        }

        void UpdateBackdrop(bool on)
        {
            if (!on || _studio <= 0.01f)
            {
                if (_heroHalo) _heroHalo.SetActive(false);
                if (_heroPool) _heroPool.SetActive(false);
                if (!on) return;
            }
            var v = _lineup[0];
            var el = v.Unit != null ? Palette.Element(v.Unit.El) : Color.white;
            if (!_heroHalo) _heroHalo = BackdropQuad("HeroHalo", RadialTexture(false));
            if (!_heroPool) _heroPool = BackdropQuad("HeroPool", RadialTexture(true));
            _heroHalo.SetActive(true); _heroPool.SetActive(true);
            float scale = v.transform.lossyScale.y;
            var cam = Arena.Cam.transform;
            // The halo stands 2.2 m behind the hero, facing the camera; the pool lies on the ground under the feet.
            var behind = v.Home + new Vector3(0, 1.3f * scale, 0) + Vector3.ProjectOnPlane(v.Home - cam.position, Vector3.up).normalized * 2.2f;
            _heroHalo.transform.position = behind;
            _heroHalo.transform.rotation = Quaternion.LookRotation(behind - cam.position);
            _heroHalo.transform.localScale = Vector3.one * 5.2f * scale;
            _heroPool.transform.position = v.Home + Vector3.up * 0.015f;
            _heroPool.transform.rotation = Quaternion.Euler(90, 0, 0);
            _heroPool.transform.localScale = Vector3.one * 2.4f * scale;
            Materials.SetBase(_heroHalo.GetComponent<Renderer>().sharedMaterial, new Color(el.r, el.g, el.b, 0.42f * _studio));
            Materials.SetBase(_heroPool.GetComponent<Renderer>().sharedMaterial, new Color(1f, 0.86f, 0.62f, 0.5f * _studio));
        }

        void UpdateTurntable(CharacterView v)
        {
            if (Input.GetMouseButton(0)) { _heroTouchT = Time.unscaledTime; _heroTurn = 0; return; }
            if (Access.ReduceMotion || InShots || Time.unscaledTime - _heroTouchT < HeroIdleTurnAfter) { _heroTurn = 0; return; }
            _heroTurn = Mathf.MoveTowards(_heroTurn, HeroTurnSpeed, Time.unscaledDeltaTime * 6f);   // eases up to speed
            v.transform.Rotate(0, _heroTurn * Time.unscaledDeltaTime, 0, Space.World);
        }

        static GameObject BackdropQuad(string name, Texture2D tex)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); go.name = name;
            Destroy(go.GetComponent<Collider>());
            var m = Materials.Unlit(Color.white);
            m.mainTexture = tex; if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return go;
        }

        // A white radial falloff in alpha (the material colour tints it): soft for the halo, a firmer disc for the pool.
        static Texture2D RadialTexture(bool pool)
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float e = Mathf.Clamp01((d - 0.35f) / 0.65f); float a = pool ? 1f - e * e * (3f - 2f * e) : Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }
    }
}
