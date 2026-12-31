// Hero page presentation (technical artist, 2026-12-04; owner goal: "players look at the heroes and are amazed"):
//   camera   a lower, longer-lens view fitted to the 3D strip of the hero page (DrawHero's stage), so the hero fills it
//            head to feet instead of standing small under the high menu camera; it follows the page as it scrolls.
//   light    a studio key (warm, upper left front) and a back kicker (cool, tinted by the hero's element) in the hero
//            shader (_SigilStudio, Shaders/SigilCharacterPainted.shader), independent of the real sky: the hero page looks
//            the same at noon and at midnight. Eased in and out so leaving the page does not pop.
//   backdrop a studio card (element-tinted, opaque in the middle, fading out at its edges) 4.2 m behind the hero so the
//            forest falls away, a brighter element halo in front of it, and a warm light pool at the feet (unlit quads);
//            scenery within 7 m of the hero or in the camera's sight line is hidden while the page is open (Arena.ClearStage).
//   turntable after 8 s without a touch the hero turns slowly (12 deg/s); a touch stops it. Off with Reduce motion.
// Everything here is shut off by the screenshot tour's A/B switch (ShotsMode ShadeTour: HeroPresentationOff).
using System.Collections;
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
        // inside the menu column's OnGUI (Updater.Overlay begins full width after it, so in Update it is 0; L318).
        Vector4? _heroStage;
        string _heroFitKey = "";
        float _studio, _heroTouchT, _heroTurn;
        bool _heroClose;   // the page's close-up: face and torso fill the stage (DrawHero's button; owner, #107 sheet)
        const float CloseFrom = 0.62f;   // the close-up without a head bone: from this share of the hero's height up to the head top
        // The close-up follows the hero's Head bone (HeadTop is a fixed marker at standing height: heroes in a crouched fighting
        // stance had their head low or out of frame, run 47514578421). The window is CloseWindow x the hero's height tall,
        // centred a little above the bone (it sits at the base of the skull); the camera then glides with the head.
        // The window runs from CloseBelowBone under the bone (the chest) up to the hero's real top (headgear included, measured
        // once from the mesh, HeadTopOf) plus CloseMargin, but never less than CloseAboveBone above it. One taller window for
        // everyone cleared Odo's hood but shrank Ashmira and Vex (run 47560865039).
        const float CloseBelowBone = 0.17f, CloseAboveBone = 0.14f, CloseMargin = 0.02f, HeadReach = 0.3f, CloseFollow = 5f;
        string _headTopKey = ""; float _headTopUp;   // the measured top, as height above the head bone (world units)
        // The full body's width: the hero's real reach from its own vertical axis, measured once (WidthOf), so a wide hero
        // (Brega's wheel and arms) is not cut by the frame. A percentile, so the few vertices of a long thin spear or sword
        // tip do not shrink the whole hero. Never under the old fixed half-width.
        const float WidthPercentile = 0.97f, MinHalfWidth = 0.55f;
        string _widthKey = ""; float _halfWidth;
        const float ClosePitch = -2f;   // the close-up looks from just below eye level (from above, a bowed head hid the eyes)
        static readonly int CloseId = Shader.PropertyToID("_SigilClose"); float _closeLight;
        Transform _heroHead; string _heroHeadKey = ""; Vector3 _closeRef, _closeAt, _closeEye, _closeTarget;
        const float CloseFov = 20f;      // a longer lens for the close-up: flatter, portrait-like proportions
        const float CloseKey = 1f, CloseKick = 1f;   // the close-up's key and kicker, relative to the full-body page (a boost blew whites)
        const float CloseHeadroom = 1.0f;   // the close-up frames this far above the head top: horns, crowns and halos stay clear of the button
        GameObject _heroHalo, _heroPool, _heroCard;
        public const float HeroStageH = 356f;          // DrawHero's 3D strip height (layout units); 330 -> 356: heroes about 8% larger (reviewer)
        const float HeroClearRadius = 4.7f;            // x hero scale: scenery hidden around the hero on the page (7 m at 1.5)
        // Where the ground cuts each quad, as a texture v (0 = bottom): centre height / quad height below the middle. The textures
        // fade to clear toward that line, so the quads melt into the ground instead of ending in a straight edge (L320).
        const float CardGroundV = 0.5f - 1.5f / 8f, HaloGroundV = 0.5f - 1.3f / 6f;
        static readonly int StudioId = Shader.PropertyToID("_SigilStudio"), KeyDirId = Shader.PropertyToID("_SigilKeyDir"),
            KeyColId = Shader.PropertyToID("_SigilKeyColor"), KickDirId = Shader.PropertyToID("_SigilKickDir"), KickColId = Shader.PropertyToID("_SigilKickColor");

        public void ToggleHeroClose() { _heroClose = !_heroClose; _heroTouchT = Time.unscaledTime; }

        bool HeroPage => (Screen == ScreenId.Hero || GearStage || RankStage || TitanStage) && _lineup.Count == 1 && _lineup[0] && !HeroPresentationOff && !_shotNoUi;

        // Screenshots of the close-up wait for the hero's close-up model (CharacterView.ShowCloseUp), 20 s at most.
        IEnumerator CloseUpReady()
        {
            yield return null; yield return null;   // the camera asks for the model on its next update
            for (float end = Time.realtimeSinceStartup + 20f; Time.realtimeSinceStartup < end && _lineup.Count == 1 && _lineup[0] && _lineup[0].CloseUpLoading;) yield return null;
        }

        // Called first thing in UpdateTeamCamera; true when the hero page owns the camera this frame.
        bool UpdateHeroCamera()
        {
            bool on = HeroPage && Arena != null && !Arena.Covered;
            UpdateStudioLight(on ? 1f : 0f);
            UpdateBackdrop(on);
            if (!on || _heroStage == null) { _heroFitKey = ""; if (!on) _heroClose = false; PostFx.SetHeroFocus(null); if (Arena != null) Arena.ClearStage(null, default, 0, 0); return false; }
            if (_lineupStay && Arena.TeamView.HasValue) return true;   // changing gear: the view holds still
            var v = _lineup[0];
            var b = _heroStage.Value;
            float scale = v.transform.lossyScale.y;
            float top = v.HeadTop ? Mathf.Max(0.8f, (v.HeadTop.position.y - v.transform.position.y) * 1.14f) : 1.8f * scale;
            float aspect = Arena.Cam.aspect;
            var p = v.Home;
            if (_heroClose) v.ShowCloseUp();   // the denser close-up model, for a hero who has one; stays until the page is left
            string key = $"{_lineupKey}|{b.x:0.000}|{b.y:0.000}|{b.z:0.000}|{b.w:0.000}|{aspect:0.000}|{top:0.00}|{v.CloseUpShown}|{_heroClose}";
            if (key != _heroFitKey || !Arena.TeamView.HasValue)
            {
                if (!_heroFitKey.StartsWith(_lineupKey + "|")) _heroTouchT = Time.unscaledTime;   // a new hero: the turntable waits again
                _heroFitKey = key;
                if (_widthKey != _lineupKey && v.Hero != null && v.Hero.Root != null) { _widthKey = _lineupKey; _halfWidth = WidthOf(v.Hero.Root, p, WidthPercentile); }
                float w = _heroClose ? 0.36f * scale : Mathf.Max(MinHalfWidth * scale, _halfWidth);   // the turntable swings arms and weapons round
                float bottom = _heroClose ? top * CloseFrom : 0f;  // close-up: from the waist to the head top
                float ceil = _heroClose ? top * CloseHeadroom : top;
                var c = p;   // the window's centre line
                string headKey = $"{_lineupKey}|{v.CloseUpShown}";   // the close-up model brings its own Head bone
                if (_heroHeadKey != headKey) { _heroHeadKey = headKey; _heroHead = null; }
                if (_heroHead == null && v.Hero != null && v.Hero.Root != null)
                    foreach (var t in v.Hero.Root.GetComponentsInChildren<Transform>(true)) if (t.name == "Head") { _heroHead = t; break; }
                if (_heroHead != null && _headTopKey != _lineupKey) { _headTopKey = _lineupKey; _headTopUp = HeadTopOf(v.Hero.Root, _heroHead.position, top * HeadReach); }
                // Full body: up to the real top of the head and headgear too (Brega's helmet ran up behind the stats row).
                if (!_heroClose && _heroHead != null) ceil = Mathf.Max(ceil, _heroHead.position.y - v.transform.position.y + _headTopUp + top * CloseMargin);
                if (_heroClose && _heroHead != null)
                {
                    _closeRef = _closeAt = _heroHead.position;
                    float boneY = _closeRef.y - v.transform.position.y;
                    ceil = boneY + Mathf.Max(top * CloseAboveBone, _headTopUp + top * CloseMargin);
                    bottom = boneY - top * CloseBelowBone; c = new Vector3(_closeRef.x, p.y, _closeRef.z);
                }
                // Points in front of and behind the axis too: the close-up camera looks very slightly up, so a part sticking out
                // toward it (Odo's hood eyes) lands higher on screen than the same height on the axis (run 47569479368).
                float depth = _heroClose ? top * HeadReach * 0.6f : w;
                var pts = new List<V3>();
                foreach (float k in new[] { -w, w }) foreach (float dz in new[] { -depth, 0f, depth })
                    { pts.Add(new V3(c.x + k, bottom, c.z + dz)); pts.Add(new V3(c.x + k, ceil, c.z + dz)); }
                float fov = _heroClose ? CloseFov : HeroFov;
                var view = BattleLine.Fit(pts, 0, _heroClose ? ClosePitch : HeroPitch, fov, Mathf.Max(0.2f, aspect), b.x, b.y, b.z, b.w);
                Arena.TeamView = (Arena.ToUnity(view.Eye), Arena.ToUnity(view.Target), fov);
                _closeEye = Arena.TeamView.Value.eye; _closeTarget = Arena.TeamView.Value.target;
            }
            // The close-up glides after the head as the idle moves it (no refit: the fitted view is only shifted).
            if (_heroClose && _heroHead != null)
            {
                _closeAt = Access.ReduceMotion || InShots ? _heroHead.position : Vector3.Lerp(_closeAt, _heroHead.position, 1f - Mathf.Exp(-CloseFollow * Time.unscaledDeltaTime));
                var d = _closeAt - _closeRef;
                Arena.TeamView = (_closeEye + d, _closeTarget + d, CloseFov);
            }
            // Close-up depth of field: focus on the chest, everything behind the hero goes soft (PostFx.SetHeroFocus).
            PostFx.SetHeroFocus(_heroClose ? Vector3.Distance(Arena.TeamView.Value.eye, p + Vector3.up * top * 0.7f) : (float?)null, Battle != null && Battle.InProgress);
            Arena.ClearStage(p, Arena.TeamView.Value.eye, top, HeroClearRadius * scale);
            UpdateTurntable(v);
            return true;
        }

        // The highest point of the hero's mesh within reach of the head bone, as height above the bone: hoods, plumes, halos,
        // horns and crowns count, a raised arm or weapon further out does not. Measured once per hero (one BakeMesh per renderer).
        static float HeadTopOf(GameObject root, Vector3 head, float reach)
        {
            float best = 0f, r2 = reach * reach;
            foreach (var w in WorldVerts(root))
            {
                float dx = w.x - head.x, dz = w.z - head.z;
                if (dx * dx + dz * dz <= r2 && w.y - head.y > best) best = w.y - head.y;
            }
            return best;
        }

        // Every visible vertex of the hero in world space: skinned meshes as posed now, AND rigid attached parts (hoods,
        // helmets, moss, held props such as Brega's wheel are plain MeshRenderers; skipping them left Odo's hood eyes and
        // Brega's wheel out of the fit, run 47569479368).
        static List<Vector3> WorldVerts(GameObject root)
        {
            var all = new List<Vector3>(); var verts = new List<Vector3>(); var baked = new Mesh();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (smr.sharedMesh == null || !smr.enabled) continue;
                smr.BakeMesh(baked, true); baked.GetVertices(verts);
                // BakeMesh(useScale: true) leaves the transform's scale out of the vertices, so the full matrix puts it back (as TearProbe
                // does). With a scale of one, head tops read 0.2-0.35 m low: Seraphine's halo ran behind the stats row (run 48719632335, L322).
                var m = smr.transform.localToWorldMatrix;
                foreach (var lv in verts) all.Add(m.MultiplyPoint3x4(lv));
            }
            Destroy(baked);
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null || !mr.enabled) continue;
                if (!mf.sharedMesh.isReadable)   // its vertices are on the GPU only: its bounding box stands in
                {
                    var bb = mr.bounds;
                    for (int k = 0; k < 8; k++) all.Add(new Vector3((k & 1) == 0 ? bb.min.x : bb.max.x, (k & 2) == 0 ? bb.min.y : bb.max.y, (k & 4) == 0 ? bb.min.z : bb.max.z));
                    continue;
                }
                mf.sharedMesh.GetVertices(verts);
                var m = mf.transform.localToWorldMatrix;
                foreach (var lv in verts) all.Add(m.MultiplyPoint3x4(lv));
            }
            return all;
        }

        // The radius round the hero's vertical axis that holds the given share of its vertices (the whole hero, any facing:
        // the turntable spins it). Measured once per hero.
        static float WidthOf(GameObject root, Vector3 axis, float share)
        {
            var d = new List<float>();
            foreach (var w in WorldVerts(root)) { float dx = w.x - axis.x, dz = w.z - axis.z; d.Add(Mathf.Sqrt(dx * dx + dz * dz)); }
            if (d.Count == 0) return 0f;
            d.Sort();
            return d[Mathf.Clamp((int)(d.Count * share), 0, d.Count - 1)];
        }

        // share: 1 on the hero page, PrepStudio on team setup (TeamPage.cs), 0 elsewhere.
        void UpdateStudioLight(float share)
        {
            bool on = share > 0f;
            _studio = Access.ReduceMotion ? share : Mathf.MoveTowards(_studio, share, Time.unscaledDeltaTime * 3f);
            Shader.SetGlobalFloat(StudioId, _studio);
            _closeLight = Access.ReduceMotion || InShots ? (on && _heroClose ? 1f : 0f) : Mathf.MoveTowards(_closeLight, on && _heroClose ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            Shader.SetGlobalFloat(CloseId, _closeLight);
            if (_studio <= 0f && !on) { Shader.SetGlobalColor(KickColId, Color.black); return; }
            var el = _lineup.Count == 1 && _lineup[0] && _lineup[0].Unit != null ? Palette.Element(_lineup[0].Unit.El) : Color.white;
            Shader.SetGlobalVector(KeyDirId, new Vector3(-0.5f, 0.7f, -0.55f).normalized);       // upper left, in front of the hero
            Shader.SetGlobalColor(KeyColId, new Color(1.0f, 0.95f, 0.86f) * 1.35f * (_heroClose ? CloseKey : 1f));
            Shader.SetGlobalVector(KickDirId, new Vector3(0.6f, 0.45f, 0.75f).normalized);       // behind, right, above
            // Mostly white, a little element: a purple hero in a purple field needs a pale edge to separate (owner: "can't really see Vex").
            Shader.SetGlobalColor(KickColId, Color.Lerp(new Color(0.82f, 0.88f, 1f), el, 0.22f) * 1.8f * (_heroClose ? CloseKick : 1f) * _studio);
        }

        void UpdateBackdrop(bool on)
        {
            if (!on || _studio <= 0.01f)
            {
                if (_heroHalo) _heroHalo.SetActive(false);
                if (_heroPool) _heroPool.SetActive(false);
                if (_heroCard) _heroCard.SetActive(false);
                if (!on) return;
            }
            var v = _lineup[0];
            var el = v.Unit != null ? Palette.Element(v.Unit.El) : Color.white;
            if (!_heroHalo) _heroHalo = BackdropQuad("HeroHalo", RadialTexture(false, HaloGroundV));
            if (!_heroPool) _heroPool = BackdropQuad("HeroPool", RadialTexture(true, -1f));
            if (!_heroCard) _heroCard = BackdropQuad("HeroCard", CardTexture(CardGroundV));
            _heroHalo.SetActive(true); _heroPool.SetActive(true); _heroCard.SetActive(true);
            float scale = v.transform.lossyScale.y;
            var cam = Arena.Cam.transform;
            // The halo stands 2.2 m behind the hero, facing the camera; the pool lies on the ground under the feet.
            var behind = v.Home + new Vector3(0, 1.3f * scale, 0) + Vector3.ProjectOnPlane(v.Home - cam.position, Vector3.up).normalized * 2.2f;
            _heroHalo.transform.position = behind;
            _heroHalo.transform.rotation = Quaternion.LookRotation(behind - cam.position);
            _heroHalo.transform.localScale = Vector3.one * 6f * scale;
            // The studio card: further back than the halo (drawn behind it), big enough to fill the stage around the hero.
            var flat = Vector3.ProjectOnPlane(v.Home - cam.position, Vector3.up).normalized;
            var card = v.Home + new Vector3(0, 1.5f * scale, 0) + flat * 4.2f;
            _heroCard.transform.position = card;
            _heroCard.transform.rotation = Quaternion.LookRotation(card - cam.position);
            _heroCard.transform.localScale = new Vector3(11f, 8f, 1f) * scale;
            _heroPool.transform.position = v.Home + Vector3.up * 0.015f;
            _heroPool.transform.rotation = Quaternion.Euler(90, 0, 0);
            _heroPool.transform.localScale = Vector3.one * 2.4f * scale;
            // Dark heroes (Vex, Morwenna, Ulfgar) need a lighter field behind them to read: a mid-value card, only lightly
            // element-tinted, so a hero dressed in their own element colour (Vex's purple robe) does not melt into it.
            var cardCol = Color.Lerp(new Color(0.36f, 0.37f, 0.43f), el, 0.2f); if (TitanStage) cardCol = new Color(0.13f, 0.07f, 0.075f);   // the dark of its lair: its seams are the light
            Materials.SetBase(_heroCard.GetComponent<Renderer>().sharedMaterial, new Color(cardCol.r, cardCol.g, cardCol.b, 0.97f * _studio));
            var haloCol = Color.Lerp(el, Color.white, 0.5f);   // a paler glow than the element, for the same reason
            Materials.SetBase(_heroHalo.GetComponent<Renderer>().sharedMaterial, new Color(haloCol.r, haloCol.g, haloCol.b, 0.7f * _studio));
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

        // Backdrop gradients in 16-bit float where the device has it: 8 bits showed rings in the soft falloff, and per-texel
        // dither noise turned into blotches once the close-up's blur magnified it (reviewer, runs 47508595181 and 47514578421).
        static TextureFormat BackdropFormat => SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf) ? TextureFormat.RGBAHalf : TextureFormat.RGBA32;

        // The studio card: a rounded field, opaque in the middle and fading to clear at its edges (so it melts into the
        // scene instead of showing a rectangle), slightly brighter in the centre than at the rim (a soft vignette), and clear
        // where it meets the ground.
        static Texture2D CardTexture(float groundV)
        {
            const int N = 128;
            var t = new Texture2D(N, N, BackdropFormat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float e = Mathf.Clamp01((d - 0.5f) / 0.5f), a = (1f - e * e * (3f - 2f * e)) * GroundFade((y + 0.5f) / N, groundV);   // manual smoothstep (L059)
                    float g = Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(d));
                    px[y * N + x] = new Color(g, g, g, a);
                }
            t.SetPixels(px); t.Apply(false, true);
            return t;
        }

        // 0 at and below the ground line, rising smoothly to 1 a fifth of the quad above it (manual smoothstep, L059).
        static float GroundFade(float v, float groundV)
        {
            float e = Mathf.Clamp01((v - groundV) / 0.2f);
            return e * e * (3f - 2f * e);
        }

        // A white radial falloff in alpha (the material colour tints it): soft for the halo, a firmer disc for the pool.
        static Texture2D RadialTexture(bool pool, float groundV)
        {
            const int N = 128;
            var t = new Texture2D(N, N, BackdropFormat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2 - 1, dy = (y + 0.5f) / N * 2 - 1, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float e = Mathf.Clamp01((d - 0.35f) / 0.65f); float a = pool ? 1f - e * e * (3f - 2f * e) : Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                    if (groundV >= 0f) a *= GroundFade((y + 0.5f) / N, groundV);
                    px[y * N + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px); t.Apply(false, true);
            return t;
        }
    }
}
