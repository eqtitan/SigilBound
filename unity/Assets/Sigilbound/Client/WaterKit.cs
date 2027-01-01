// Living water on the shore arenas (Shaders/SigilWater.shader): moves the painted water's material to the wave shader and gives it
// the sky it mirrors and the sun or moon that glitters on it. Low, or a missing shader, keeps the painted water as it was.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class WaterKit
    {
        static Shader _shader; static bool _looked;
        static Shader Sh()
        {
            if (_looked) return _shader;
            _looked = true; _shader = Shader.Find("Sigilbound/Water");
            if (_shader != null && !_shader.isSupported) _shader = null;
            if (_shader == null) Debug.LogWarning("[scenery] Sigilbound/Water missing or unsupported; the painted water stays");
            return _shader;
        }
        public static bool Available(int tier) => tier >= 1 && Sh() != null;
        public static bool Is(Material m) => m != null && _shader != null && m.shader == _shader;

        public static void Dress(Material m, Color foam, Color skyTop, Color skyLow)
        {
            var tex = m.mainTexture; m.shader = Sh();
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); foam.a = 0.85f; m.SetColor("_Foam", foam);
            m.SetColor("_SkyTop", skyTop); m.SetColor("_SkyLow", Color.Lerp(skyLow, skyTop, 0.6f) * 0.9f);   // seen from above, water mirrors the higher sky
        }
        // Every build: the painted material is kept between arenas, the sun is not.
        public static void Light(Material m, SceneLight li, Color horizon)
        {
            float el = Mathf.Max(li?.DiscElevation ?? 40f, 4f) * Mathf.Deg2Rad, yaw = (li?.DiscYaw ?? 150f) * Mathf.Deg2Rad; bool moon = li != null && li.DiscMoon;
            m.SetVector("_SunDir", new Vector4(Mathf.Sin(yaw) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(yaw) * Mathf.Cos(el), 0));
            m.SetColor("_SunColor", (moon ? new Color(0.62f, 0.72f, 0.95f) * 0.7f : Color.Lerp(new Color(1f, 0.92f, 0.76f), horizon, 0.25f)));
            m.SetFloat("_Caustic", moon ? 0.45f : 1f);
        }
    }
}
