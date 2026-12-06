// Home's dusk and night camp (Core/HomeCampRules; owner, build 715 review: "the night variant is a warm camp: a campfire
// and torches lighting the team, a moonlit rim on their backs"). Built by Arena.Build for Home only, after the scenery; it
// lives under the scenery root, so the kept menu arena keeps it. The fire's light flickers; the torches' lights only on
// Medium and up (the fire's light on every tier: it is what makes the team read).
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class HomeCamp : MonoBehaviour
    {
        static readonly int ExtraId = Shader.PropertyToID("_SigilExtraLights");
        readonly List<Light> _lights = new List<Light>(); readonly List<float> _base = new List<float>();
        public static string Summary = "";
        // Where the campfire stands while Home has one (App.TeamCamera fits it with the team), else null.
        public static Vector3? FireAt;
        public Vector3 Fire;   // this camp's fire (a kept menu arena brings it back)

        static Vector3 V(double[] p) => new Vector3((float)p[0], (float)p[1], (float)p[2]);
        static Color C(double[] c, double k = 1) => new Color((float)(c[0] * k), (float)(c[1] * k), (float)(c[2] * k));

        public static void Build(Transform scenery, SceneLight li, int tier)
        {
            Summary = ""; FireAt = null;
            var kind = HomeCampRules.Of(li);
            if (kind == HomeCampRules.Kind.None) return;
            var root = new GameObject("HomeCamp"); root.transform.SetParent(scenery, false);
            var camp = root.AddComponent<HomeCamp>();
            var ramp = Scenery.RampMaterial; var ember = Scenery.EmberMaterial; var fire = Scenery.FireMaterial;
            // the campfire: a ring of stones, three logs leaning together, a bed of embers and a flame
            var at = V(HomeCampRules.Fire);
            if (SceneryKit.Ready && ramp != null)
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2;
                    SceneryKit.Place(root.transform, i % 2 == 0 ? "debris0" : "debris1", at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.5f, 1.1f, i * 47f, ramp, ember);
                }
            var bark = Materials.Lit(new Color(0.24f, 0.16f, 0.1f), 0, 0.05f);
            for (int i = 0; i < 3; i++)
            {
                var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(log.GetComponent<Collider>());
                log.name = "CampLog"; log.transform.SetParent(root.transform, false);
                float a = i * 120f;
                log.transform.localPosition = at + Quaternion.Euler(0, a, 0) * new Vector3(0, 0.22f, 0.16f);
                log.transform.localRotation = Quaternion.Euler(0, a, 0) * Quaternion.Euler(-58f, 0, 0);
                log.transform.localScale = new Vector3(0.11f, 0.3f, 0.11f);
                log.GetComponent<Renderer>().sharedMaterial = bark;
            }
            if (ember != null)
            {
                var bed = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(bed.GetComponent<Collider>());
                bed.name = "CampEmbers"; bed.transform.SetParent(root.transform, false);
                bed.transform.localPosition = at + new Vector3(0, 0.03f, 0); bed.transform.localScale = new Vector3(0.62f, 0.09f, 0.62f);
                bed.GetComponent<Renderer>().sharedMaterial = ember;
            }
            Flame(root.transform, at + new Vector3(0, 0.12f, 0), kind == HomeCampRules.Kind.Night ? HomeCampRules.FlameNight : HomeCampRules.FlameDusk, tier);
            FireAt = at; camp.Fire = at;
            camp.Add(root.transform, at + Vector3.up * (float)HomeCampRules.FireHeight, (float)HomeCampRules.FireIntensity(kind), (float)HomeCampRules.FireRange);
            // two torches beside the team
            if (SceneryKit.Ready && ramp != null)
            {
                SceneryKit.EnsurePack("story_act1");
                foreach (float sx in new[] { -1f, 1f })
                {
                    var p = new Vector3(sx * (float)HomeCampRules.TorchX, 0, (float)HomeCampRules.TorchZ);
                    var t = SceneryKit.Place(root.transform, "torch_post", p, 1f, sx * 20f, ramp, fire != null ? fire : ember);
                    if (t == null) continue;
                    Flame(root.transform, p + new Vector3(0, 2.3f, 0), 0.45f, tier);
                    if (tier >= 1) camp.Add(root.transform, p + new Vector3(0, 2.2f, 0), (float)HomeCampRules.TorchIntensity * (kind == HomeCampRules.Kind.Night ? 1f : 0.6f), (float)HomeCampRules.TorchRange);
                }
            }
            // far fires on the horizon (night only)
            if (kind == HomeCampRules.Kind.Night && fire != null)
                foreach (var f in HomeCampRules.FarFires)
                {
                    var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(s.GetComponent<Collider>());
                    s.name = "FarFire"; s.transform.SetParent(root.transform, false);
                    s.transform.localPosition = V(f); s.transform.localScale = Vector3.one * (float)HomeCampRules.FarFireSize;
                    var r = s.GetComponent<Renderer>(); r.sharedMaterial = fire; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            Shader.SetGlobalFloat(ExtraId, 1f);   // the character shaders take the fire's light
            Summary = $"camp {kind}: fire {HomeCampRules.FireIntensity(kind):0.0}, lights {camp._lights.Count}";
        }

        void Add(Transform root, Vector3 pos, float intensity, float range)
        {
            var l = new GameObject("CampLight").AddComponent<Light>();
            l.transform.SetParent(root, false); l.transform.localPosition = pos;
            l.type = LightType.Point; l.range = range; l.intensity = intensity; l.color = C(HomeCampRules.FireColor); l.shadows = LightShadows.None;
            _lights.Add(l); _base.Add(intensity);
        }

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < _lights.Count; i++)
                if (_lights[i] != null) _lights[i].intensity = _base[i] * (0.88f + 0.08f * Mathf.Sin(t * 9.1f + i * 2.3f) + 0.06f * Mathf.Sin(t * 23.7f + i));
        }

        static void Flame(Transform parent, Vector3 at, float k, int tier)
        {
            var go = new GameObject("CampFlame"); go.transform.SetParent(parent, false);
            go.transform.localPosition = at; go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = true; main.prewarm = true; main.maxParticles = 80;   // play on awake + prewarm: the camp is built under an inactive parent, where Play() does nothing, so the flames never started (no flames in any Home shot) main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f * k, 1.3f * k);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f * k, 0.5f * k); main.gravityModifier = -0.25f;
            // reviewer, build 47520016278: additive soft dots in a white-ish colour summed to a flat pale blob; orange-red tongues now
            var c = new Color(1f, 0.42f, 0.1f, 0.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(c, new Color(1f, 0.62f, 0.2f, 0.6f));
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8; sh.radius = 0.18f * k;
            var em = ps.emission; em.rateOverTime = (tier == 0 ? 10 : 22) * k;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.45f), 0), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 0.45f), new GradientColorKey(new Color(0.8f, 0.18f, 0.05f), 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0.35f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            // Sprites/Default, as the crater steam uses: the legacy additive shader drew no particles under URP (no build ever showed
            // the flames, even prewarmed and playing on awake; mesh quads with it, like the Hollow eyes, do draw)
            var spr = Shader.Find("Sprites/Default");
            var mat = spr != null ? new Material(spr) : Materials.Unlit(Color.white);
            mat.mainTexture = Scenery.MoteTex(false);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mat.mainTexture);
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.2f; r.velocityScale = 0.08f;   // tongues, not dots
            ps.Play();
            // sparks rising off the fire
            var sp = new GameObject("CampSparks"); sp.transform.SetParent(go.transform, false);
            var ss = sp.AddComponent<ParticleSystem>(); ss.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = ss.main; sm.loop = true; sm.playOnAwake = true; sm.prewarm = true; sm.maxParticles = 30; sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f); sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * k, 1.8f * k);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.05f); sm.startColor = new Color(1f, 0.7f, 0.3f, 1f);
            var ssh = ss.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 18; ssh.radius = 0.2f * k;
            var sem = ss.emission; sem.rateOverTime = (tier == 0 ? 3 : 7) * k;
            var snz = ss.noise; snz.enabled = true; snz.strength = 0.35f; snz.frequency = 1.2f;
            var sr = sp.GetComponent<ParticleSystemRenderer>(); sr.sharedMaterial = mat;
            ss.Play();
        }
    }
}
