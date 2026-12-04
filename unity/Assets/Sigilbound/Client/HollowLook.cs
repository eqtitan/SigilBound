// The Hollow enemies' look (art review M2, PMO P2-9; ART_DIRECTION 1.5; owner review 2026-12-02, stage C): readable dark
// copies of the heroes they copy.
//   - body: the CharacterPainted shader's _Hollow switch (30% of the hero's own colour, tinted violet, darks lifted) and its
//     soft red rim (HeroModels.HdMaterial). The older models are recoloured violet by Looks.RoleColors.
//   - outline: Shaders/SigilHollowOutline.shader, as TWO extra materials on every renderer of the enemy: a stencil MASK of
//     the enemy's own visible surface, then the inverted-hull OUTLINE drawn only outside that mask. One line round the whole
//     silhouette, however many pieces it is made of (before stage C every piece outlined the pieces in front of it, and the
//     flat-shaded meshes outlined every facet: the owner's "pink wireframe ghosts"). Constant pixel width by tier
//     (Core BattleFx.OutlineWidth); deep crimson, just over the bloom threshold on High and Ultra.
//   - eyes: per eye a hot HDR core and a soft red halo (Shaders/SigilHollowEye, additive), parented to the head bone so they
//     follow every clip, pulled toward the camera so the head never hides them, faded out only for a head turned away
//     (BattleFx.EyeSize / EyeHalo / EyePull / EyeFade). Steady (no flicker or pulse, so Settings > Flash effects has
//     nothing to dim).
//   - death: FadeOut, after the death clip lands: the outline and eyes go out, then the body crumbles away (_Dissolve in both
//     character shaders) with violet-red embers, and is hidden. Dead Hollows no longer lie glowing on the floor.
// FxLook.Before (the smoke tour's matched before/after frames only) dresses enemies the pre-stage-C way.
using System.Collections;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class HollowLook
    {
        static Material _outline, _mask, _outlineBefore, _eyes, _eyesBefore, _eyeCore, _eyeHalo; static int _outlineFor = -1, _beforeFor = -1, _eyeFor = -1; static Texture2D _dot, _halo;
        static int TierNow => Quality.I != null ? Quality.I.Tier : 2;
        public const int MaskQueue = 2465, OutlineQueue = 2470;   // after every opaque and alpha-tested body piece (2000-2450)

        static Color Red(double[] rgb, float gain) => new Color((float)rgb[0] * gain, (float)rgb[1] * gain, (float)rgb[2] * gain, 1);
        static Shader OutlineShader() { var sh = Shader.Find("Sigilbound/HollowOutline"); return sh != null && sh.isSupported ? sh : null; }

        // The shared outline material, re-sized when the tier or the screen height changes.
        public static Material Outline()
        {
            int tier = TierNow, key = tier * 100000 + Screen.height;
            if (_outline == null)
            {
                var sh = OutlineShader(); if (sh == null) return null;   // no outline rather than a magenta hull
                _outline = new Material(sh) { name = "HollowOutline", renderQueue = OutlineQueue };
                _outline.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
                _outline.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.NotEqual);
                _outline.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Keep);
                _outline.SetFloat("_ColorMask", 15);
            }
            if (_outlineFor != key)
            {
                _outlineFor = key;
                _outline.SetFloat("_Width", (float)BattleFx.OutlineWidth(tier, Screen.height));
                _outline.SetColor("_OutlineColor", Red(BattleFx.HollowRed, (float)BattleFx.OutlineGain(tier)));
            }
            return _outline;
        }

        // The stencil mask: the enemy's own visible surface (no colour, no width), drawn before every outline.
        public static Material Mask()
        {
            if (_mask != null) return _mask;
            var sh = OutlineShader(); if (sh == null) return null;
            _mask = new Material(sh) { name = "HollowMask", renderQueue = MaskQueue };
            _mask.SetFloat("_Width", 0);
            _mask.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            _mask.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.Always);
            _mask.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Replace);
            _mask.SetFloat("_ColorMask", 0);
            _mask.SetFloat("_OffsetF", -1); _mask.SetFloat("_OffsetU", -1);
            return _mask;
        }

        // The pre-stage-C outline (tour "before" frames only): one hull per piece, no mask, the old hot pink.
        static Material OutlineBefore()
        {
            int tier = TierNow, key = tier * 100000 + Screen.height;
            if (_outlineBefore == null)
            {
                var sh = OutlineShader(); if (sh == null) return null;
                _outlineBefore = new Material(sh) { name = "HollowOutlineBefore", renderQueue = 2010 };
                _outlineBefore.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
                _outlineBefore.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.Always);
                _outlineBefore.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Keep);
                _outlineBefore.SetFloat("_ColorMask", 15);
            }
            if (_beforeFor != key)
            {
                _beforeFor = key;
                _outlineBefore.SetFloat("_Width", (float)BattleFx.OutlineWidth(tier, Screen.height));
                _outlineBefore.SetColor("_OutlineColor", Red(BattleFx.HollowRedBefore, (float)BattleFx.OutlineGainBefore(tier)));
            }
            return _outlineBefore;
        }

        // Dresses a loaded enemy model: mask and outline on every mesh, and eyes when it is a high-detail hero (the older
        // models and the stand-ins already have glowing eye materials).
        public static void Apply(Transform holder, Transform view, bool hd)
        {
            if (holder == null) return;
            bool before = FxLook.Before;
            var add = before ? new[] { OutlineBefore() } : new[] { Mask(), Outline() };
            if (System.Array.TrueForAll(add, m => m != null))
                foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;   // not particles, lines or trails
                    if (r.gameObject.name == "Eye") continue;                             // our own eye dots
                    var mats = r.sharedMaterials;
                    if (mats.Length == 0 || System.Array.IndexOf(mats, add[add.Length - 1]) >= 0) continue;
                    var more = new Material[mats.Length + add.Length];
                    mats.CopyTo(more, 0); add.CopyTo(more, mats.Length);
                    r.sharedMaterials = more;
                }
            if (hd) Eyes(holder, view, before);
        }

        // Takes the outline (and mask) off every renderer under holder, and puts the eyes out.
        static void Undress(Transform holder)
        {
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                var mats = r.sharedMaterials; int keep = 0;
                foreach (var m in mats) if (!IsOurs(m)) keep++;
                if (keep == mats.Length) continue;
                var less = new Material[keep]; int k = 0;
                foreach (var m in mats) if (!IsOurs(m)) less[k++] = m;
                r.sharedMaterials = less;
            }
            foreach (var t in holder.GetComponentsInChildren<Transform>(true)) if (t.name == "HollowEyes") t.gameObject.SetActive(false);
        }
        static bool IsOurs(Material m) => m != null && (m == _outline || m == _mask || m == _outlineBefore);

        // The death fade (BattleFx.FadeAfter / FadeTime): run by CharacterView.Die on a Hollow. The view stays (its numbers,
        // the wave clean-up); only the model goes. alive: false once the view is gone (scene change, next wave).
        public static IEnumerator FadeOut(Transform holder, System.Func<bool> alive, Element el)
        {
            if (holder == null || FxLook.Before) yield break;   // the "before" look kept its bodies, as builds before stage C
            yield return new WaitForSeconds((float)BattleFx.FadeAfter);
            if (holder == null || !alive()) yield break;
            Undress(holder);
            var rends = holder.GetComponentsInChildren<Renderer>(true);
            var mpb = new MaterialPropertyBlock();
            var edge = Red(BattleFx.HollowRed, 1.7f); edge.b += 0.35f;   // a violet-red hot edge
            // Renderers whose shader has no death fade (glow kit on URP Lit) go out at the start rather than pop at the end.
            foreach (var r in rends) if (r != null && !Fades(r)) r.enabled = false;
            var fx = SkillFx.I; var centre = holder.position + Vector3.up * 0.9f;
            fx?.HollowEmbers(centre, (float)BattleFx.FadeTime);
            for (float t = 0; t < BattleFx.FadeTime; t += Time.deltaTime)
            {
                if (holder == null || !alive()) yield break;
                float k = Mathf.SmoothStep(0, 1, t / (float)BattleFx.FadeTime);
                foreach (var r in rends)
                {
                    if (r == null || !r.enabled) continue;
                    r.GetPropertyBlock(mpb); mpb.SetFloat("_Dissolve", k); mpb.SetColor("_DissolveColor", edge); r.SetPropertyBlock(mpb);
                }
                yield return null;
            }
            if (holder != null) holder.gameObject.SetActive(false);
        }
        static bool Fades(Renderer r)
        {
            foreach (var m in r.sharedMaterials) if (m != null && !IsOurs(m) && !m.HasProperty("_Dissolve")) return false;
            return true;
        }

        static void Eyes(Transform holder, Transform view, bool before)
        {
            var head = BodyShaper.Find(holder, "Head") ?? BodyShaper.Find(holder, "head");
            if (head == null || view == null) return;
            // The head's span: the rig puts its head bone at 1.6 m on a ~1.85 m figure (HeroModels.BuildHd); about a
            // quarter of a metre from the joint to the crown, scaled with the figure.
            float bodyScale = Mathf.Max(0.3f, (head.position.y - view.position.y) / 1.6f);
            float span = 0.24f * bodyScale;
            Vector3 up = Vector3.up, fwd = view.forward, right = Vector3.Cross(up, fwd).normalized;
            var mid = head.position + up * ((float)BattleFx.EyeUp * span) + fwd * ((float)BattleFx.EyeForward * span);
            var root = new GameObject("HollowEyes").transform;
            root.SetParent(head, true);
            root.position = mid;
            var eyes = root.gameObject.AddComponent<FaceCamera>();
            eyes.FaceLocal = head.InverseTransformDirection(fwd);   // the face's forward in the head bone's space
            bool glow = !before && EyeMaterials();
            eyes.Pull = glow ? (float)BattleFx.EyePull * bodyScale : 0;
            float size = (float)(before ? BattleFx.EyeSizeBefore : BattleFx.EyeSize);
            for (int s = -1; s <= 1; s += 2)
            {
                var at = mid + right * (s * (float)BattleFx.EyeApart * span);
                if (glow)
                {
                    // the halo first (drawn under the core: both additive, so the order only matters for sorting ties)
                    eyes.Quads.Add(EyeQuad(root, at, size * span * (float)BattleFx.EyeHalo, _eyeHalo));
                    eyes.Quads.Add(EyeQuad(root, at, size * span, _eyeCore));
                }
                else eyes.Quads.Add(EyeQuad(root, at, size * span, EyeMaterial(before)));
            }
        }

        static Transform EyeQuad(Transform root, Vector3 at, float metres, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>());
            q.name = "Eye"; q.transform.SetParent(root, true);   // "Eye": Apply never outlines it
            q.transform.position = at;
            q.transform.localScale = Vector3.one * metres / Mathf.Max(1e-3f, root.lossyScale.x);
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return q.transform;
        }

        // The glowing eye materials (core and halo), re-coloured when the tier changes. False when the shader is missing
        // (then the eyes fall back to the plain additive dots).
        static bool EyeMaterials()
        {
            var sh = Shader.Find("Sigilbound/HollowEye");
            if (sh == null || !sh.isSupported) return false;
            if (_eyeCore == null)
            {
                Dot();
                if (_halo == null)
                {
                    const int n = 64; _halo = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "EyeHalo" };
                    for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                        float a = Mathf.Exp(-d * d * 5f) * Mathf.Clamp01((1 - d) * 4f);   // a soft gaussian glow, zero at the edge
                        _halo.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                    _halo.Apply(false, true);
                }
                _eyeCore = new Material(sh) { name = "HollowEyeCore", mainTexture = _dot };
                _eyeHalo = new Material(sh) { name = "HollowEyeHalo", mainTexture = _halo, renderQueue = sh.renderQueue - 1 };
            }
            int tier = TierNow;
            if (_eyeFor != tier)
            {
                _eyeFor = tier;
                var c = BattleFx.EyeCoreColour(tier); var h = BattleFx.EyeHaloColour(tier);
                _eyeCore.SetColor("_Color", new Color((float)c[0], (float)c[1], (float)c[2], 1));
                _eyeHalo.SetColor("_Color", new Color((float)h[0], (float)h[1], (float)h[2], 1));
            }
            return true;
        }

        static Texture2D Dot()
        {
            if (_dot != null) return _dot;
            const int n = 32; _dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "EyeDot" };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                float a = Mathf.Clamp01(1 - d); a = a * a * (0.6f + 0.4f * Mathf.Clamp01(1 - d * 2.2f)); // bright core, soft halo
                a = Mathf.Max(a, Mathf.Clamp01(1 - d * 2.6f));   // a solid hot core over the middle 40%, so the dot survives the downscale
                _dot.SetPixel(x, y, new Color(1, 1, 1, a));
            }
            _dot.Apply(false, true);
            return _dot;
        }

        // The plain additive dots: the tour's "before" look, or the fallback when the eye shader is missing.
        static Material EyeMaterial(bool before)
        {
            if (before ? _eyesBefore != null : _eyes != null) return before ? _eyesBefore : _eyes;
            var add = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            var mat = new Material(add) { name = before ? "HollowEyesBefore" : "HollowEyes", mainTexture = Dot() };
            // Legacy additive doubles; a hot core (the green and blue lift it toward orange-white in the middle).
            Color c;
            if (before) { c = Red(BattleFx.HollowRedBefore, (float)(TierNow >= 2 ? 2.2 : 1.2) * 0.5f); c.g += 0.12f; c.b += 0.08f; }
            else { c = Red(new[] { 1.0, 0.1, 0.1 }, (float)BattleFx.EyeGain(TierNow) * 0.5f); c.g += 0.22f; c.b += 0.1f; }
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", c); else mat.color = c;
            if (before) _eyesBefore = mat; else _eyes = mat;
            return mat;
        }

        // Keeps the eye quads turned to the camera, and (glowing eyes) sets each one's pull and its fade for the way the
        // face is turned (BattleFx.EyeFade): full from the front round to three-quarter, gone for a head turned away.
        sealed class FaceCamera : MonoBehaviour
        {
            public readonly System.Collections.Generic.List<Transform> Quads = new System.Collections.Generic.List<Transform>();
            public Vector3 FaceLocal = Vector3.forward; public float Pull;
            MaterialPropertyBlock _mpb; Renderer[] _rends; float _lastFade = -1;
            void LateUpdate()
            {
                var cam = Camera.main; if (cam == null) return;
                var rot = cam.transform.rotation;
                foreach (var q in Quads) if (q != null) q.rotation = rot;
                if (Pull <= 0) return;
                var face = transform.parent != null ? transform.parent.TransformDirection(FaceLocal) : FaceLocal;
                var toCam = cam.transform.position - transform.position;
                face.y = 0; toCam.y = 0;
                float facing = face.sqrMagnitude > 1e-6f && toCam.sqrMagnitude > 1e-6f ? Vector3.Dot(face.normalized, toCam.normalized) : 1f;
                float fade = (float)BattleFx.EyeFade(facing);
                if (Mathf.Abs(fade - _lastFade) < 0.01f) return;
                _lastFade = fade;
                if (_mpb == null) { _mpb = new MaterialPropertyBlock(); _rends = new Renderer[Quads.Count]; for (int i = 0; i < Quads.Count; i++) _rends[i] = Quads[i] != null ? Quads[i].GetComponent<Renderer>() : null; }
                foreach (var r in _rends)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(_mpb); _mpb.SetFloat("_Fade", fade); _mpb.SetFloat("_Pull", Pull); r.SetPropertyBlock(_mpb);
                    r.enabled = fade > 0.001f;
                }
            }
        }
    }

    // The smoke tour's matched before/after switch (ShotsMode.UltTour, like _SigilPre154 for the maps tour): true draws the
    // pre-stage-C Hollows and effects in this same build. Never true in play.
    public static class FxLook
    {
        public static bool Before { get; private set; }
        public static void Set(bool before) { Before = before; Shader.SetGlobalFloat("_SigilFxBefore", before ? 1f : 0f); }
    }
}
