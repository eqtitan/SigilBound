using UnityEngine;

namespace Sigilbound.Client
{
    // Glass for one named part of a hero (Clemence's lens shield; Shaders/SigilHeroGlass.shader). The model carries the part as
    // its own mesh whose glTF material is named GlassSlot; HeroModels.BuildHd gives that slot the glass material instead of the
    // hero's painted one. A hero without the slot never reaches this code: same materials, same draws as before (HeroGlassTests).
    public static class HeroGlass
    {
        public const string GlassSlot = "SB_Glass";   // agreed with hero-solids (2026-12-23)
        static Material _clear, _hollow;

        // True for a material that glTFast made from the SB_Glass slot (glTFast names each material after its glTF material).
        public static bool IsGlassSlot(Material m) => m != null && (m.name == GlassSlot || m.name.StartsWith(GlassSlot + " "));

        // One shared material per look (the lens has no texture); null when the shader is missing (then the slot keeps the
        // hero material, as an opaque painted lens).
        public static Material For(bool hollow)
        {
            if (hollow ? _hollow != null : _clear != null) return hollow ? _hollow : _clear;
            var sh = Shader.Find("Sigilbound/HeroGlass");
            if (sh == null) return null;
            var m = new Material(sh) { name = hollow ? "HeroGlass_Hollow" : "HeroGlass" };
            if (hollow) m.SetFloat("_Hollow", 1f);
            if (hollow) _hollow = m; else _clear = m;
            return m;
        }

        // The hero material's own hollow flag (HdMaterial sets _Hollow on enemy copies).
        public static bool HollowOf(Material hero) => hero != null && hero.HasProperty("_Hollow") && hero.GetFloat("_Hollow") > 0.5f;

        // Fills one renderer's slots: SB_Glass slots get the glass, every other slot the hero material. Returns true when the
        // renderer drew glass only (then it casts no shadow).
        public static bool Dress(Renderer r, Material hero)
        {
            var mats = r.sharedMaterials;
            bool any = false, all = mats.Length > 0;
            for (int i = 0; i < mats.Length; i++)
            {
                if (IsGlassSlot(mats[i]))
                {
                    var g = For(HollowOf(hero));
                    if (g != null) { mats[i] = g; any = true; continue; }
                }
                mats[i] = hero; all = false;
            }
            r.sharedMaterials = mats;
            return any && all;
        }
    }
}
