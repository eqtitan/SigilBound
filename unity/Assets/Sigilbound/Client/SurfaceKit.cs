// Puts the battlefield's close-up surfaces and leaf cards on the scenery's materials (Core/Surfaces says which, the shader is
// Shaders/SigilScenery.shader; docs/sigilbound/art/SCENERY.md section 9). The scenery makes its materials as before (URP Lit
// with a painted texture); this moves them to the surface shader, keeping the paint and the tint. On Low, or if the shader or
// a texture is missing, nothing changes and the plain painted look stays.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class SurfaceKit
    {
        static Shader _shader; static bool _looked;
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
        static readonly Dictionary<Material, Material> _leafOf = new Dictionary<Material, Material>();
        static readonly int WindId = Shader.PropertyToID("_SBWind"), CloudId = Shader.PropertyToID("_SBCloud");

        static Shader Sh()
        {
            if (_looked) return _shader;
            _looked = true; _shader = Shader.Find("Sigilbound/Scenery");
            if (_shader != null && !_shader.isSupported) _shader = null;
            if (_shader == null) Debug.LogWarning("[scenery] Sigilbound/Scenery missing or unsupported; the plain painted look stays");
            return _shader;
        }
        static Texture2D Tex(string name)
        {
            if (_tex.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("Surfaces/" + name);
            if (t == null) Debug.LogWarning($"[scenery] Resources/Surfaces/{name} missing");
            return _tex[name] = t;
        }

        public static bool Available(int tier) => Surfaces.On(tier) && Sh() != null && Tex(Surfaces.LeafAtlas) != null;

        // The painted ground: the biome's two surfaces under its colour. False when the material was left as it is.
        public static bool Ground(Material m, Biome b, int tier)
        {
            var s = Surfaces.Of(b);
            if (!Available(tier) || Tex(s.Base) == null || Tex(s.Worn) == null) return false;
            Move(m, 0.08f); m.EnableKeyword("_SB_GROUND");
            m.SetTexture("_Surf0", Tex(s.Base)); m.SetTexture("_Surf1", Tex(s.Worn));
            m.SetVector("_Tiles", new Vector4(s.BaseTile, s.WornTile, 1, 1)); m.SetFloat("_Relief", s.Relief); m.SetFloat("_Wet", s.Wet);
            return true;
        }
        // Props and landmarks: rock, stone, bark or wood by the paint's alpha.
        public static bool Props(Material m, int tier)
        {
            if (!Available(tier)) return false;
            var p = Surfaces.PropTextures; foreach (var n in p) if (Tex(n) == null) return false;
            Move(m, 0.12f);
            for (int i = 0; i < p.Length; i++) m.SetTexture("_Surf" + i, Tex(p[i]));
            var t = Surfaces.PropTile; m.SetVector("_Tiles", new Vector4(t[1], t[2], t[3], t[4]));
            return true;
        }
        // A landmark that glows: the same, with its painted glow on top (the boss stage's pulse drives _EmissionColor).
        public static bool GlowingProps(Material m, Texture2D mask, Color glow, int tier)
        {
            if (!Props(m, tier)) return false;
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", mask); m.SetColor("_EmissionColor", glow);
            return true;
        }
        static void Move(Material m, float smoothness)
        {
            var tex = m.mainTexture; var c = Materials.BaseColor(m);
            m.shader = Sh(); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smoothness);
        }
        // A twin of `m` that also draws leaf cards, seen from both sides. surfaces: its solid parts keep their close-up surface.
        // gain: how bright the leaves stand over their paint (the meadow wears the ground's own colour, so it gets a lift).
        public static Material Leafy(Material m, Biome b, bool surfaces, float? gain = null)
        {
            var l = new Material(m) { name = m.name + "Leaf" };
            if (l.shader != Sh()) Move(l, 0.05f);
            l.DisableKeyword("_SB_GROUND"); l.EnableKeyword("_SB_LEAF");
            l.SetTexture("_LeafMap", Tex(Surfaces.LeafAtlas)); l.SetFloat("_LeafShift", Surfaces.Of(b).Blossom ? 0.5f : 0f);
            l.SetFloat("_ClassOn", surfaces ? 1 : 0); l.SetFloat("_LeafGain", gain ?? (surfaces ? 1f : 1.3f));
            l.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            return l;
        }
        public static void ClearLeaves() => _leafOf.Clear();
        public static void AddLeaf(Material ramp, Material leaf) => _leafOf[ramp] = leaf;
        // The leaf twin of a prop ramp, or null (Low, or the plain look).
        public static Material LeafOf(Material ramp) => ramp != null && _leafOf.TryGetValue(ramp, out var l) && l != null ? l : null;

        // The wind blows (0 = still: Settings > Accessibility > Reduce motion).
        public static void Wind(bool on) => Shader.SetGlobalFloat(WindId, on ? 1f : 0f);
        // The clouds' shadows drift over the ground and the props: how much of the light they take (Core/ArenaLife.CloudShade; 0 = none).
        public static void Clouds(float shade) => Shader.SetGlobalFloat(CloudId, shade);
    }
}
