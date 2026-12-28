// The Hollow enemies' look (art review M2, PMO P2-9; ART_DIRECTION 1.5): a clean, continuous red outline and two
// glowing red eyes on a black glass body, instead of the old scattered pink speckles (a normal-mapped fresnel rim
// and the hero's own glow mask, both recoloured red, on a near-black albedo).
//   - outline: Shaders/SigilHollowOutline.shader as TWO extra materials on each renderer: a stencil MASK of the enemy's own
//     visible surface, then the inverted-hull OUTLINE, drawn only outside that mask. One line round the whole silhouette;
//     before, every piece outlined the pieces in front of it and the enemies read as pink wireframes (owner review
//     2026-12-02 stage C, first built in #91). Constant pixel width by tier (Core BattleFx.OutlineWidth), an HDR red
//     on High and Ultra. Each enemy has its own stencil number, so a front one keeps its line over the one behind; two unlit position-only draws per piece, so Low keeps it.
//   - eyes: per eye a hot core and a soft halo (Shaders/SigilHollowEye.shader), parented to the head bone so they follow every
//     clip. Steady (no flicker or pulse, so Settings > Flash effects has nothing to dim).
//   - veins: slow-pulsing lines of corruption in the body's own shader (SigilCharacterPainted _HollowVein; none on Low).
//   - Arrive and FadeOut: an enemy takes shape out of embers when its model is in, and crumbles away once it has fallen.
//     Fallen heroes stay where they fell (owner, 2026-11-26).
// The HD model's own speckle sources are switched off where its material is made (HeroModels.HdMaterial).
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class HollowLook
    {
        static int _outlineFor = -1;
        static int TierNow => Quality.I != null ? Quality.I.Tier : 2;

        public const int MaskQueue = 2465, OutlineQueue = 2470;   // after every opaque and alpha-tested body piece (2000-2450)

        static Color Red(float gain) { var r = BattleFx.HollowRed; return new Color((float)r[0] * gain, (float)r[1] * gain, (float)r[2] * gain, 1); }

        // Two materials per stencil number, shared by every piece of the enemy that has it. The lines are re-sized when the tier
        // or the screen height changes.
        static readonly Material[] _outlines = new Material[BattleFx.StencilIds], _masks = new Material[BattleFx.StencilIds];
        static readonly Transform[] _owner = new Transform[BattleFx.StencilIds]; static int _next;

        static int SlotOf(Transform view)
        {
            var taken = new int[_owner.Length];
            for (int i = 0; i < taken.Length; i++) taken[i] = _owner[i] == null ? 0 : _owner[i] == view ? 2 : 1;   // destroyed views read null
            int slot = BattleFx.StencilSlot(taken, _next); _next = slot + 1; _owner[slot] = view;
            return slot;
        }

        static Material Make(string name, int slot, int queue)
        {
            var sh = Shader.Find("Sigilbound/HollowOutline");
            if (sh == null || !sh.isSupported) return null;   // no outline rather than a magenta hull
            var m = new Material(sh) { name = name + slot, renderQueue = queue };   // the shader's defaults are the outline's
            m.SetFloat("_StencilRef", (slot + 1) * BattleFx.StencilStep);
            return m;
        }

        static Material Outline(int slot)
        {
            int tier = TierNow, key = tier * 100000 + Screen.height;
            var m = _outlines[slot] != null ? _outlines[slot] : _outlines[slot] = Make("HollowOutline", slot, OutlineQueue);
            if (m == null) return null;
            if (_outlineFor != key) { _outlineFor = key; foreach (var o in _outlines) if (o != null) Size(o, tier); }
            Size(m, tier);
            return m;
        }

        // A high-detail enemy's body: black glass. The paint is darkened, its folds and plates come back with the normal map, they catch
        // the light like polished stone, and the rim is a deep red, not pink (it was flat violet paint without its normal map: at
        // battle size every enemy was one matt shape in a pink line). Set again when the quality tier changes.
        public static void Body(Material m, int tier, bool low)
        {
            if (m == null || !m.HasProperty("_Hollow")) return;
            float t = low ? 1.35f : 1f; var tint = BattleFx.HollowGlass;   // Low has neither the normal map nor the reflection: the paint keeps more of its light there
            m.SetColor("_Tint", new Color((float)tint[0] * t, (float)tint[1] * t, (float)tint[2] * t, 1));
            m.SetFloat("_BumpScale", (float)BattleFx.HollowBump); m.SetFloat("_Smoothness", 1f); m.SetFloat("_EnvStrength", low ? 0f : (float)BattleFx.HollowShine);
            m.SetColor("_RimColor", Palette.Hex(BattleFx.HollowRimHex)); m.SetFloat("_RimFrom", (float)BattleFx.HollowRimFrom); m.SetFloat("_Rim", (float)BattleFx.HollowRim);
            m.SetFloat("_HollowVein", (float)BattleFx.HollowVein(tier));
        }

        static void Size(Material m, int tier)
        {
            m.SetFloat("_Width", (float)BattleFx.OutlineWidth(tier, Screen.height));
            m.SetColor("_OutlineColor", Red((float)BattleFx.OutlineGain(tier)));
        }

        // The stencil mask: the enemy's own visible surface (no colour, no width), drawn before every outline. Where two enemies
        // overlap it holds the front one's number: the front line passes over the body behind, the line behind fails the depth test.
        static Material Mask(int slot)
        {
            if (_masks[slot] != null) return _masks[slot];
            var m = _masks[slot] = Make("HollowMask", slot, MaskQueue);
            if (m == null) return null;
            m.SetFloat("_Width", 0);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.SetFloat("_StencilComp", (float)UnityEngine.Rendering.CompareFunction.Always);
            m.SetFloat("_StencilPass", (float)UnityEngine.Rendering.StencilOp.Replace);
            m.SetFloat("_ColorMask", 0);
            m.SetFloat("_OffsetF", -1); m.SetFloat("_OffsetU", -1);
            return m;
        }

        // Dresses a loaded enemy model: the outline on every mesh, and eyes when it is a high-detail hero (the older
        // models and the stand-ins already have glowing eye materials). headTop: the view's head-top marker.
        public static void Apply(Transform holder, Transform view, bool hd)
        {
            if (holder == null) return;
            int slot = SlotOf(view != null ? view : holder); Material mat = Outline(slot), mask = Mask(slot);
            if (mat != null && mask != null)
                foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;   // not particles, lines or trails
                    var mats = r.sharedMaterials;
                    if (mats.Length == 0 || System.Array.IndexOf(mats, mat) >= 0) continue;
                    if (System.Array.Exists(mats, m => m != null && m.shader != null && m.shader.name == "Sigilbound/HeroGlass")) continue;   // a glass lens: the frame's outline is enough
                    var more = new Material[mats.Length + 2];
                    mats.CopyTo(more, 0); more[mats.Length] = mask; more[mats.Length + 1] = mat;
                    r.sharedMaterials = more;
                }
            if (hd) Eyes(holder, view);
        }

        // Takes the outline and its mask off every piece and puts the eyes out.
        static void Undress(Transform holder)
        {
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                var mats = r.sharedMaterials; var less = System.Array.FindAll(mats, m => !IsOurs(m));
                if (less.Length != mats.Length) r.sharedMaterials = less;
            }
            foreach (var t in holder.GetComponentsInChildren<Transform>(true)) if (t.name == "HollowEyes") t.gameObject.SetActive(false);
        }
        static bool IsOurs(Material m) => m != null && (System.Array.IndexOf(_outlines, m) >= 0 || System.Array.IndexOf(_masks, m) >= 0);

        // A new enemy takes shape out of embers, then puts on its outline and eyes. Run by CharacterView when the model is in;
        // alive: false once the enemy has fallen or is gone.
        public static IEnumerator Arrive(Transform holder, Transform view, Transform shadow, bool hd, float wait, System.Func<bool> alive)
        {
            if (holder == null) yield break;
            var rends = Bodies(holder); var under = shadow != null ? shadow.localScale : Vector3.one;
            Show(rends, 0f); Ground(shadow, under, 0f);
            for (float t = 0; t < wait; t += Time.deltaTime) { yield return null; if (holder == null) yield break; Show(rends, 0f); }
            var (mid, half) = Extent(rends, holder);
            SkillFx.I?.HollowEmbers(mid, half, (float)BattleFx.ArriveTime * 0.7f, true);
            for (float t = 0; t < (float)BattleFx.ArriveTime && holder != null && alive(); t += Time.deltaTime) { float k = t / (float)BattleFx.ArriveTime; Show(rends, k); Ground(shadow, under, k); yield return null; }
            Ground(shadow, under, 1f);
            if (holder == null) yield break;
            Show(rends, 1f);
            if (alive()) Apply(holder, view, hd);
        }

        // A fallen enemy crumbles away once its fall has landed. The view stays (its numbers, the wave's clean-up); only the model goes.
        public static IEnumerator FadeOut(Transform holder, Transform shadow, System.Func<bool> alive)
        {
            for (float t = 0; t < (float)BattleFx.FadeAfter; t += Time.deltaTime) yield return null;
            if (holder == null || !alive()) yield break;
            Undress(holder);
            var rends = Bodies(holder); var under = shadow != null ? shadow.localScale : Vector3.one;
            // a piece whose shader can't crumble (glass, a glowing prop) goes out at the start instead of popping at the end
            foreach (var r in rends) if (r != null && !Crumbles(r)) r.enabled = false;
            var (mid, half) = Extent(rends, holder);
            SkillFx.I?.HollowEmbers(mid, half, (float)BattleFx.FadeTime, false);
            for (float t = 0; t < (float)BattleFx.FadeTime; t += Time.deltaTime)
            {
                if (holder == null || !alive()) yield break;
                float k = 1f - t / (float)BattleFx.FadeTime; Show(rends, k); Ground(shadow, under, k);
                yield return null;
            }
            Ground(shadow, under, 0f);
            if (holder != null) holder.gameObject.SetActive(false);
        }

        // The soft shadow under its feet comes and goes with it.
        static void Ground(Transform shadow, Vector3 full, float k) { if (shadow != null) shadow.localScale = full * Mathf.SmoothStep(0, 1, k); }

        static Renderer[] Bodies(Transform holder) => System.Array.FindAll(holder.GetComponentsInChildren<Renderer>(true), r => r is SkinnedMeshRenderer || r is MeshRenderer);
        static bool Crumbles(Renderer r) => System.Array.TrueForAll(r.sharedMaterials, m => m == null || m.HasProperty("_Dissolve"));

        // How much of the body is there: 1 = all of it (the property block goes, so the pieces batch again), 0 = nothing.
        static MaterialPropertyBlock _block;
        static void Show(Renderer[] rends, float k)
        {
            _block ??= new MaterialPropertyBlock();
            var edge = new Color(2.1f, 0.42f, 0.07f, 1);   // embers: orange where it burns, red on the body
            foreach (var r in rends)
            {
                if (r == null) continue;
                if (k >= 1f) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(_block);
                _block.SetFloat("_Dissolve", 1f - Mathf.SmoothStep(0, 1, k)); _block.SetColor("_DissolveColor", edge);
                r.SetPropertyBlock(_block);
            }
        }

        // The middle and half size of the body's biggest piece, standing or lying (capped: a long weapon is not a body).
        static (Vector3 mid, Vector3 half) Extent(Renderer[] rends, Transform holder)
        {
            Bounds? big = null;
            foreach (var r in rends) if (r != null && r.enabled && (big == null || r.bounds.size.sqrMagnitude > big.Value.size.sqrMagnitude)) big = r.bounds;
            if (big == null) return (holder.position + Vector3.up * 0.9f, new Vector3(0.4f, 0.8f, 0.4f));
            return (big.Value.center, Vector3.Min(big.Value.extents * 0.8f, Vector3.one * 1.3f));
        }

        static void Eyes(Transform holder, Transform view)
        {
            var head = BodyShaper.Find(holder, "Head") ?? BodyShaper.Find(holder, "head");
            if (head == null || view == null || !EyeMaterials()) return;
            // The head's span: the rig puts its head bone at 1.6 m on a ~1.85 m figure (HeroModels.BuildHd); about a
            // quarter of a metre from the joint to the crown, scaled with the figure.
            float bodyScale = Mathf.Max(0.3f, (head.position.y - view.position.y) / 1.6f);
            float span = 0.24f * bodyScale;
            Vector3 up = Vector3.up, fwd = view.forward, right = Vector3.Cross(up, fwd).normalized;
            var mid = head.position + up * ((float)BattleFx.EyeUp * span) + fwd * ((float)BattleFx.EyeForward * span);
            var root = new GameObject("HollowEyes").transform;
            root.SetParent(head, true);
            root.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up));
            root.localScale = Vector3.one * ((float)BattleFx.EyeApart * span) / Mathf.Max(1e-3f, head.lossyScale.x);   // one unit is an eye's distance from the middle
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = EyePair();
            var r = root.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = _eyeMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var eyes = root.gameObject.AddComponent<EyeFade>();
            eyes.FaceLocal = head.InverseTransformDirection(fwd); eyes.R = r;
        }

        // Both eyes in one mesh and one draw: each vertex sits at its eye's middle, the shader spreads it to the camera by its uv.
        static Mesh _eyePair;
        static Mesh EyePair()
        {
            if (_eyePair != null) return _eyePair;
            var v = new Vector3[8]; var uv = new Vector2[8]; var tri = new int[12];
            for (int e = 0; e < 2; e++)
            {
                for (int i = 0; i < 4; i++) { v[e * 4 + i] = new Vector3(e * 2 - 1, 0, 0); uv[e * 4 + i] = new Vector2(i & 1, i >> 1); }
                int o = e * 4, k = e * 6; tri[k] = o; tri[k + 1] = o + 2; tri[k + 2] = o + 1; tri[k + 3] = o + 1; tri[k + 4] = o + 2; tri[k + 5] = o + 3;
            }
            _eyePair = new Mesh { name = "HollowEyes", vertices = v, uv = uv, triangles = tri, bounds = new Bounds(Vector3.zero, Vector3.one * 10f) };
            return _eyePair;
        }

        // The eyes' one material, re-coloured when the tier changes. False without the shader: no eyes, never magenta ones.
        // Its texture holds the halo in red and the core, at its own smaller size, in green.
        static Material _eyeMat; static int _eyeFor = -1;
        static bool EyeMaterials()
        {
            if (_eyeMat == null)
            {
                var sh = Shader.Find("Sigilbound/HollowEye");
                if (sh == null || !sh.isSupported) return false;
                float Core(float d) { float a = Mathf.Clamp01(1 - d); return Mathf.Max(a * a * (0.6f + 0.4f * Mathf.Clamp01(1 - d * 2.2f)), Mathf.Clamp01(1 - d * 2.6f)); }
                _eyeMat = new Material(sh) { name = "HollowEyes", mainTexture = Dot("HollowEye", 64, d => Mathf.Exp(-d * d * 5f) * Mathf.Clamp01((1 - d) * 4f), d => Core(d * (float)BattleFx.EyeHalo)) };
                _eyeMat.SetFloat("_Size", (float)(BattleFx.EyeSize * BattleFx.EyeHalo / BattleFx.EyeApart));
                _eyeMat.SetFloat("_Pull", (float)(BattleFx.EyePull / (BattleFx.EyeApart * 0.24)));
            }
            int tier = TierNow; if (_eyeFor == tier) return true;
            _eyeFor = tier;
            Color C(double[] c, double k) => new Color((float)(c[0] * k), (float)(c[1] * k), (float)(c[2] * k), 1);
            _eyeMat.SetColor("_Color", C(BattleFx.EyeCore, BattleFx.EyeGain(tier)));
            _eyeMat.SetColor("_Halo", C(BattleFx.EyeHaloRed, BattleFx.EyeHaloGain));
            return true;
        }
        static Texture2D Dot(string name, int n, System.Func<float, float> red, System.Func<float, float> green)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, name = name };
            var mid = new Vector2(n / 2f - 0.5f, n / 2f - 0.5f);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = Vector2.Distance(new Vector2(x, y), mid) / (n / 2f); t.SetPixel(x, y, new Color(red(d), green(d), 0, 1)); }
            t.Apply(false, true);
            return t;
        }

        // Fades the eyes for the way the face is turned (BattleFx.EyeFade).
        sealed class EyeFade : MonoBehaviour
        {
            public Vector3 FaceLocal = Vector3.forward; public Renderer R;
            MaterialPropertyBlock _mpb; float _last = -1;
            void LateUpdate()
            {
                var cam = Camera.main; if (cam == null || R == null) return;
                Vector3 face = transform.parent != null ? transform.parent.TransformDirection(FaceLocal) : FaceLocal, to = cam.transform.position - transform.position;
                face.y = 0; to.y = 0;
                float fade = (float)BattleFx.EyeFade(face.sqrMagnitude > 1e-6f && to.sqrMagnitude > 1e-6f ? Vector3.Dot(face.normalized, to.normalized) : 1f);
                if (Mathf.Abs(fade - _last) < 0.01f) return;
                _last = fade; _mpb ??= new MaterialPropertyBlock();
                _mpb.SetFloat("_Fade", fade); R.SetPropertyBlock(_mpb); R.enabled = fade > 0.001f;
            }
        }
    }
}
