// Fine hair fade (technical artist, 2026-12-05; owner-approved mock-up docs/sigilbound/art/rollout/model-finish/hair-batch-e/
// kasimir_fine_fade_mockup.png): on a short-haired hero's close-cropped hair layer, one shared 256 px tile of fine hairs,
// tinted per hero (_HairTint), darker at the roots, each hair kept only where the local fade (vertex TEXCOORD2.x) passes that
// hair's threshold, so the hairs thin out toward the hairline and the scalp shows between them. The layer's own pixels are
// cut out (clip, which this shader already does for alpha), so there is no extra pass and no blending.
// Inputs per vertex: TEXCOORD1 = tiled hair UV, TEXCOORD2.x = 0 off the layer, 0.25 + 0.75 x fade on it (vertex colours are
// taken: face shadow, dark cloth, calm cloth). Material: _HairFade (1 only when the mesh has both, Client/HairFade.cs), _HairTint. Global: _SigilHairTile (R hair coverage, G per-hair
// threshold, B position along the hair: 0 root, 1 tip; linear, repeat).
#ifndef SIGIL_HAIR_FADE_INCLUDED
#define SIGIL_HAIR_FADE_INCLUDED

TEXTURE2D(_SigilHairTile); SAMPLER(sampler_SigilHairTile);

static const float kHairTexels = 256.0;   // the tile's size: footprint for the far blend
static const float kHairFarFrom = 4.0;    // tile texels per pixel where single hairs start giving way to the dither (full at 2x)
static const float kHairRoot = 0.55;      // colour at the root (B = 0); the tip (B = 1) is kHairRoot + kHairGain
static const float kHairGain = 0.6;       // root-to-tip brightening: tint x (0.55 + 0.6 B), as in the approved mock-up
static const float kHairSpread = 0.2;     // per-hair brightness spread (from the threshold channel)

float4 SigilHairVert(float2 uv, float code) { return float4(uv, saturate((code - 0.25) / 0.75), step(0.125, code)); }

// hair: xy tiled UV, z fade, w flag (interpolated). Call after the albedo's own clip, before lighting; returns the albedo to
// light. The UV derivatives are taken first, outside any branch (no implicit gradients inside flow control: fxc and mobile GLSL refuse or misbehave).
float3 SigilHairFade(float4 hair, float3 albedo, float2 pixel)
{
    float2 dx = ddx(hair.xy), dy = ddy(hair.xy);
    if (_HairFade * hair.w > 0.5)
    {
        float4 t = SAMPLE_TEXTURE2D_GRAD(_SigilHairTile, sampler_SigilHairTile, hair.xy, dx, dy);
        // From afar (more than kHairFarFrom tile texels per pixel) single hairs would sparkle: the layer turns solid and each
        // pixel's threshold becomes a still screen-space dither (interleaved gradient noise), so the hairline stays a soft
        // stippled band as wide as the fade at every distance, never a cut along the scalp triangles' fade contour (run
        // 47490408646: a fixed 0.5 threshold gave a hard polygonal edge). The dither does not crawl while the camera is still.
        float far = saturate(sqrt(max(dot(dx, dx), dot(dy, dy))) * kHairTexels / kHairFarFrom - 1.0);
        float ign = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
        float cover = lerp(t.r, 1.0, far), threshold = lerp(t.g, ign, far);   // a hair where coverage > 0.25 (HAIR_FADE.md)
        clip(min(cover - 0.25, hair.z - threshold));
        float shade = (kHairRoot + kHairGain * lerp(t.b, 0.5, far)) * (1.0 + kHairSpread * (t.g - 0.5) * (1.0 - far));
        return _HairTint.rgb * shade;
    }
    return albedo;
}

// The hair layer's mean colour, for the hero shader's blurred albedo (its dark-paint and material guesses compare the two).
float3 SigilHairEven(float4 hair, float3 blur)
{
    return lerp(blur, _HairTint.rgb * (kHairRoot + kHairGain * 0.5), step(0.5, _HairFade * hair.w));
}

// The occlusion a hair-layer pixel is lit with: the hero's own value (_HairAo, the AO measured under the hair shell;
// Resources/HairTint.txt) instead of the scalp's AO texels, which the bake darkened under the shell. _HairAo < 0: unchanged.
float SigilHairAo(float4 hair, float ao)
{
    float on = step(0.5, _HairFade * hair.w) * step(0.0, _HairAo);
    return lerp(ao, _HairAo, on);
}

#endif
