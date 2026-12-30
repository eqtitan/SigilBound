// The light behind a thrown attack and a swung weapon. Until 2026-12-29 every trail drew the bare additive material, so each one
// was a flat bar with hard edges, and a fire trail turned yellow-green: a gradient key is clipped channel by channel at 1 (L453).
// Each element has its own picture (FxTextures.Trail) and one material, so a volley of one element still draws as one kind of thing.
using System.Collections.Generic;
using UnityEngine;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx
    {
        readonly Dictionary<string, Material> _trailMats = new Dictionary<string, Material>();
        const float TrailGain = 2f;   // the material's tint (the shader doubles it): the core blooms, the edges keep the hue
        static readonly AnimationCurve TrailShape = AnimationCurve.Linear(0, 1, 1, 0.7f);   // full width at the head: a narrow tip skews the picture on the first, longest piece

        void MakeTrails()
        {
            foreach (var style in FxTextures.TrailStyles)
            {
                var m = new Material(_add) { name = "Trail " + style, mainTexture = T(128, () => FxTextures.Trail(128, style)) };
                if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(TrailGain, TrailGain, TrailGain, 0.5f));
                _trailMats[style] = m;
            }
        }
        static string StyleOf(Pal p) { foreach (var kv in Palettes) if (ReferenceEquals(kv.Value, p)) return kv.Key; return "light"; }
        // A palette colour a trail can carry: at most 1 in every channel, its hue kept (the palette is linear already).
        static Color TrailColor(Color c) => Ldr(c, 1, 1);
        TrailRenderer LightTrail(Vector3 at, float time, float width, Pal p)
        {
            var tr = TakeTrail(at, time, width, Grad(TrailColor(Color.Lerp(p.Main, p.Core, 0.35f)), TrailColor(p.Main)));
            tr.sharedMaterial = _trailMats[StyleOf(p)]; tr.widthCurve = TrailShape; tr.colorGradient = Flat(tr.colorGradient);
            return tr;
        }
        // The picture fades the tail; the gradient only carries the colour.
        static Gradient Flat(Gradient g) { g.SetKeys(g.colorKeys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) }); return g; }
    }
}
