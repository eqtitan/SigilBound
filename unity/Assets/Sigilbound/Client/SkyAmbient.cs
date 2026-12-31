// Puts the sky's light (Core/SkyLight) into the ambient probe every lit shader reads. RenderSettings.ambientLight stays the one
// number the battle light, the lair reveal, the storm's flash and the town write; this turns it into light from above, below
// and the sun's side, once a frame and only when something changed (Arena.LateUpdate). Also hands the hero shader the sky's and
// the ground's hue for its metal reflections, so steel mirrors the place it stands in.
using UnityEngine;
using UnityEngine.Rendering;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class SkyAmbient
    {
        static readonly int SkyHueId = Shader.PropertyToID("_SigilSkyHue"), GroundHueId = Shader.PropertyToID("_SigilGroundHue");
        const float MetalShare = 0.55f;   // how far a metal's mirrored studio turns to the scene's own colours
        static double[] _zenith, _horizon, _ground; static Vector3 _side; static bool _scene;
        static Color _seen; static bool _seenOn, _dirty = true;

        static double[] Lin(Color c) { c = c.linear; return new double[] { c.r, c.g, c.b }; }

        // The arena just built: its sky's two colours, its ground's and where its sun or moon stands. titan: keeps its own flat light.
        public static void Scene(Color zenith, Color horizon, Color ground, Vector3 toSun, bool titan)
        {
            _zenith = Lin(zenith); _horizon = Lin(horizon); _ground = Lin(ground);
            toSun.y = 0; _side = toSun.sqrMagnitude > 1e-4f ? toSun.normalized : Vector3.zero;
            _scene = !titan; _dirty = true;
        }

        // town: the home town's picture is lit for its own flat light.
        public static void Refresh(int tier, bool town)
        {
            var a = RenderSettings.ambientLight; bool on = _scene && !town && SkyLight.On(tier);
            if (!_dirty && a == _seen && on == _seenOn && RenderSettings.ambientMode == AmbientMode.Custom) return;
            _dirty = false; _seen = a; _seenOn = on;
            var sh = new SphericalHarmonicsL2();
            var amb = Lin(a);
            if (!on)
            {
                for (int c = 0; c < 3; c++) sh[c, 0] = (float)amb[c];
                Shader.SetGlobalVector(SkyHueId, Vector4.zero); Shader.SetGlobalVector(GroundHueId, Vector4.zero);
            }
            else
            {
                var (up, down, side) = SkyLight.Of(amb, _zenith, _horizon, _ground);
                for (int c = 0; c < 3; c++)
                {   // Unity's order: 0 constant, 1 y, 2 z, 3 x
                    sh[c, 0] = (float)((up[c] + down[c]) / 2); sh[c, 1] = (float)((up[c] - down[c]) / 2);
                    sh[c, 2] = (float)side[c] * _side.z; sh[c, 3] = (float)side[c] * _side.x;
                }
                var s = SkyLight.SkyHue(_zenith); var g = SkyLight.Hue(_ground);
                Shader.SetGlobalVector(SkyHueId, new Vector4((float)s[0], (float)s[1], (float)s[2], MetalShare));
                Shader.SetGlobalVector(GroundHueId, new Vector4((float)g[0], (float)g[1], (float)g[2], MetalShare));
            }
            RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = sh;
        }
    }
}
