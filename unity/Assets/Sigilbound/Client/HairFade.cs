// Fine hair fade, the loader side (technical artist, 2026-12-05; owner-approved mock-up hair-batch-e/kasimir_fine_fade_mockup.png).
// A short-haired hero's close-cropped hair layer carries, per vertex, a tiled hair UV (TEXCOORD_1 -> mesh UV1) and
// COLOR_0 (R = local fade 0..1, G = hair-layer flag). The shader (Shaders/SigilHairFade.hlsl) draws one shared tile of
// fine hairs there, tinted per hero, darker at the roots, keeping each hair only where the local fade passes its
// threshold, so the hairs thin out toward the hairline. Here: the tile is loaded once as a global texture, and a hero's
// material gets its tint and the switch _HairFade = 1 only when its mesh really has both attributes and the tint table
// lists it (a mesh without vertex colours reads them as white, which would flag every vertex as hair).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class HairFade
    {
        static bool _loaded;
        // Held here on purpose: a texture made at runtime and referenced only by a global shader property is no root for
        // Resources.UnloadUnusedAssets (HeroModels.TickUnload, about 30 times a smoke tour), which destroyed the tile soon after
        // the first hero loaded. The shader then sampled the default texture: one coverage and one threshold everywhere, so the
        // layer drew as a flat patch cut along the fade contour and never as hairs (real builds up to 47524031859; found by the must-fix lane).
        static Texture2D _tile; static bool _hadTile;   // _hadTile: only a tile that once loaded can count as "unloaded"
        static Dictionary<string, (float r, float g, float b, float ao)> _tints;
        static readonly int TileId = Shader.PropertyToID("_SigilHairTile"), TintId = Shader.PropertyToID("_HairTint"),
            OnId = Shader.PropertyToID("_HairFade"), AoId = Shader.PropertyToID("_HairAo");

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            // The tile is data (R hair, G per-hair threshold, B root to tip), so it must stay linear: it ships as PNG bytes
            // (Resources/HairFadeTile.bytes) decoded into a linear texture here, not as an imported PNG (sRGB by default).
            Texture2D tile = null;
            var png = Resources.Load<TextAsset>("HairFadeTile");
            if (png != null)
            {
                tile = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = "HairFadeTile" };
                if (tile.LoadImage(png.bytes, true))
                {
                    tile.wrapMode = TextureWrapMode.Repeat; tile.filterMode = FilterMode.Trilinear; tile.anisoLevel = 2;
                    tile.hideFlags = HideFlags.HideAndDontSave; _tile = tile; _hadTile = true;
                    Shader.SetGlobalTexture(TileId, tile);
                }
                else { Object.Destroy(tile); tile = null; Debug.LogWarning("HairFadeTile.bytes is not a readable PNG: no fine hairs"); }
            }
            var txt = Resources.Load<TextAsset>("HairTint");
            var errors = new List<string>();
            _tints = tile != null && txt != null ? HairTint.Parse(txt.text, errors) : new Dictionary<string, (float, float, float, float)>();
            foreach (var e in errors) Debug.LogWarning("HairTint.txt " + e);
        }

        // Called for every high-detail hero material (HeroModels.HdMaterial's caller). Hollow copies keep the plain layer.
        public static void Apply(Material mat, string id, Mesh mesh, bool hollow)
        {
            if (mat == null || !mat.HasProperty(OnId)) return;
            if (_loaded && _hadTile && _tile == null) { _loaded = false; Debug.LogWarning("SBHAIR tile was unloaded: loading it again"); }
            Load();
            bool on = !hollow && mesh != null && _tints.ContainsKey(id)
                && mesh.HasVertexAttribute(VertexAttribute.TexCoord1) && mesh.HasVertexAttribute(VertexAttribute.Color);
            mat.SetFloat(OnId, on ? 1f : 0f);
            if (on) { var t = _tints[id]; mat.SetColor(TintId, new Color(t.r, t.g, t.b, 1f)); mat.SetFloat(AoId, t.ao); Debug.Log($"SBHAIR {id}: fine hair fade on{(t.ao >= 0f ? $", layer ao {t.ao:0.00}" : "")}"); }   // sRGB: Unity linearises material colours
            else if (_tints.ContainsKey(id) && !hollow) Debug.LogWarning($"SBHAIR {id}: listed in HairTint.txt but its mesh has no hair UV (UV1) and fade (vertex colour)");
        }
    }
}
