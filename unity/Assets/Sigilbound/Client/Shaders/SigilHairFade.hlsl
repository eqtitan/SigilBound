// Fine hair fade (technical artist, 2026-12-05; owner-approved mock-up docs/sigilbound/art/rollout/model-finish/hair-batch-e/
// kasimir_fine_fade_mockup.png): on a short-haired hero's close-cropped hair layer, one shared 256 px tile of fine hairs,
// tinted per hero (_HairTint), darker at the roots, each hair shown only where the local fade (vertex TEXCOORD2.x) passes that
// hair's threshold, so the hairs thin out toward the hairline and the scalp shows between them. The layer carries the scalp's
// own UVs, so "the scalp between the hairs" is its own albedo: hairs are blended over it and nothing is cut out. Cutting out
// (until 2026-12-26, run 51989533354) gave hard straw-like strands on light hair, and a bright hole at Lumen's and Emeric's
// temple, where no scalp lies under the layer.
// Inputs per vertex: TEXCOORD1 = tiled hair UV, TEXCOORD2.x = 0 off the layer, 0.25 + 0.75 x fade on it (vertex colours are
// taken: face shadow, dark cloth, calm cloth). Material: _HairFade (1 only when the mesh has both, Client/HairFade.cs), _HairTint. Global: _SigilHairTile (R hair coverage, G per-hair
// threshold, B position along the hair: 0 root, 1 tip; linear, repeat).
#ifndef SIGIL_HAIR_FADE_INCLUDED
#define SIGIL_HAIR_FADE_INCLUDED

TEXTURE2D(_SigilHairTile); SAMPLER(sampler_SigilHairTile);

static const float kHairTexels = 256.0;   // the tile's size: footprint for the far blend
static const float kHairFiner = 1.8;      // the layer's UV is 8 cm a tile; drawn at 4.4 cm, hairs about 0.7 mm wide, as fine as the mock-up
static const float kHairFarFrom = 5.0;    // tile texels per pixel where single hairs give way to their mean (fully at 2x)
static const float kHairRoot = 0.55;      // colour at the root (B = 0); the tip (B = 1) is kHairRoot + kHairGain
static const float kHairGain = 0.6;       // root-to-tip brightening: tint x (0.55 + 0.6 B), as in the approved mock-up
static const float kHairSpread = 0.2;     // per-hair brightness spread (from the threshold channel)
static const float kHairSoft = 0.45;      // a hair reaches full strength this much fade past its threshold (no hard cut at the hairline)
static const float kHairUnder = 0.8;      // how much of the scalp between the hairs reads as hair roots where the fade is full
static const float kHairEdge = 0.25;      // edge light (rim, sheen, kicker) left on cropped hair: it is matt, and the dark-paint
                                          // boost lit the crown under Corwin's crest as a white patch (run 51989533354)

float4 SigilHairVert(float2 uv, float code) { return float4(uv, saturate((code - 0.25) / 0.75), step(0.125, code)); }

// hair: xy tiled UV, z fade, w flag (interpolated); scalp: the layer's own albedo. Call after the albedo's own clip, before
// lighting; returns the albedo to light. body = how much of the pixel is hair (0 off the layer), for the calls below. The UV
// derivatives are taken first, outside any branch (no implicit gradients inside flow control: fxc and mobile GLSL refuse or misbehave).
float3 SigilHairFade(float4 hair, float3 scalp, out float body)
{
    float2 uv = hair.xy * kHairFiner;
    float2 dx = ddx(uv), dy = ddy(uv);
    body = 0.0;
    if (_HairFade * hair.w > 0.5)
    {
        float4 t = SAMPLE_TEXTURE2D_GRAD(_SigilHairTile, sampler_SigilHairTile, uv, dx, dy);
        // From afar (more than kHairFarFrom tile texels per pixel) single hairs would sparkle: the layer turns to their mean, which
        // follows the fade smoothly, so the hairline is a soft band at every distance, never a cut along the scalp triangles' fade
        // contour (run 47490408646).
        float far = saturate(sqrt(max(dot(dx, dx), dot(dy, dy))) * kHairTexels / kHairFarFrom - 1.0);
        float under = kHairUnder * smoothstep(0.05, 0.85, hair.z);
        float strand = smoothstep(0.15, 0.6, t.r) * smoothstep(0.0, kHairSoft, hair.z - t.g * 0.75);
        strand = lerp(strand, 0.6 * smoothstep(0.0, 1.0, hair.z), far);
        float shade = (kHairRoot + kHairGain * lerp(t.b, 0.5, far)) * (1.0 + kHairSpread * (t.g - 0.5) * (1.0 - far));
        body = 1.0 - (1.0 - under) * (1.0 - strand);
        return lerp(lerp(scalp, _HairTint.rgb * kHairRoot, under), _HairTint.rgb * shade, strand);
    }
    return scalp;
}

// The hair layer's mean colour, for the hero shader's blurred albedo (its dark-paint and material guesses compare the two).
float3 SigilHairEven(float body, float3 blur)
{
    return lerp(blur, _HairTint.rgb * (kHairRoot + kHairGain * 0.5), body);
}

// The occlusion a hair pixel is lit with: the hero's own value (_HairAo, the AO measured under the hair shell;
// Resources/HairTint.txt) instead of the scalp's AO texels, which the bake darkened under the shell. _HairAo < 0: unchanged.
float SigilHairAo(float body, float ao)
{
    return lerp(ao, _HairAo, body * step(0.0, _HairAo));
}

// Share of the edge light kept: 1 off the layer.
float SigilHairCalm(float body) { return lerp(1.0, kHairEdge, body); }

#endif
