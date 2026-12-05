// Tappable cosmetic props (stages D and F; Client/TapProps.cs): which kit props flare when tapped, where each scene's two
// fire bowls stand on screen, and the flare's shape. Plain data so Tests~/BattleLightTests.cs checks it outside Unity.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    public static class TapPropRules
    {
        public enum Scene { None, Home, Forge, Titan }

        // Kit meshes that give light: fire (braziers, torches, lanterns) or a crystal's glow.
        public static bool Tappable(string mesh, out bool crystal)
        {
            crystal = mesh != null && mesh.StartsWith("crystal", StringComparison.Ordinal);
            return mesh == "brazier" || mesh == "torch_post" || mesh == "lantern" || crystal;
        }

        // Where the scene's fire bowls stand: viewport points (x right, y up, 0-1) cast onto the ground. Chosen on the
        // shipped cameras (stage 12 shots, the owner's 2000x923) where the ground shows and no unit, bar or panel is:
        //   Home (landscape): the open ground right of the team, between the achievements card and Continue;
        //   Sigil Forge: the far corners of the battle floor, clear of the HUD's corner buttons and the enemy bars;
        //   Titan: the camera looks up at the Titan and shows no floor, so the bowls stand on ruined pillars beside and behind
        //   it, in the gaps between the heroes (left of Morwenna, right of Vex).
        public static IReadOnlyList<(float x, float y)> Anchors(Scene s) => s switch
        {
            Scene.Home => new[] { (0.72f, 0.36f), (0.9f, 0.4f) },
            Scene.Forge => new[] { (0.08f, 0.6f), (0.95f, 0.47f) },
            Scene.Titan => new[] { (0.28f, 0.36f), (0.72f, 0.36f) },
            _ => Array.Empty<(float, float)>(),
        };
        public const float BowlScale = 1.0f;       // the kit brazier (about 1 m tall)
        public const float MaxDistance = 40f;      // no bowl further than this from the camera
        // Where no floor shows (the Titan): a pillar along the anchor's ray, PillarBeyond x the camera's distance from the
        // arena centre (behind the heroes), its top (the bowl) between PillarMin and PillarMax metres up, else no bowl.
        public const float PillarBeyond = 1.15f, PillarMin = 0.5f, PillarMax = 7f, PillarMeshHeight = 3.25f;   // column0
        // The Titan arena has a floor now (#118 basalt): its bowls stand on it at fixed spots at the crater's sides, clear of the
        // heroes' attack spots round the Titan. A pillar placed from the default camera stood behind a hero in the close-up
        // cinematics (Bugs and gaps sweep, build 47520016278).
        public static readonly (float x, float z)[] TitanBowls = { (-9.0f, 7.5f), (9.0f, 7.5f) };

        // The flare: a quick rise and a slower fall over FlareSeconds (t 0-1 -> 0-1-0), the light's peak and reach.
        public const float FlareSeconds = 0.9f, LightPeak = 6f, LightRange = 6.5f, FlameBurst = 3f;   // build 47433832882: 3.2 / 4.5 / 1.6 read too faint
        public static float Pulse(float t) { t = Math.Max(0, Math.Min(1, t)); return t < 0.18f ? t / 0.18f : (float)Math.Pow(1 - (t - 0.18f) / 0.82f, 2); }
        // A tap counts within this many UI units of a prop's screen box (Ui.Tap is 48).
        public const float ReachDp = 48f;
    }
}
