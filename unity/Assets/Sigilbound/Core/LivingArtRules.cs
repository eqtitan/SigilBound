// When the paintings on the mode cards move, and how much (Client/LivingArt.cs draws them, Shaders/SigilLivingArt.shader moves them).
// Checked in Tests~/LivingArtTests.cs.
using System;

namespace Sigilbound.Core
{
    public enum ArtLife { Still, Calm, Full }

    public static class LivingArtRules
    {
        public const string Portrait = "portrait";   // any hero's portrait (the Events card)
        // The shader's passes, in order. The last one is Calm: any of the paintings with only its lights moving.
        public static readonly string[] Scenes = { "mode_campaign", "mode_hard", "mode_dungeons", "mode_arena", "mode_titan", Portrait };
        public static int CalmPass => Scenes.Length;
        public static int Pass(string scene) => Array.IndexOf(Scenes, scene);
        // These have something passing behind the keep or the Titan, so they need the picture of what is there (_sky).
        public static bool HasSky(string scene) => scene == "mode_campaign" || scene == "mode_hard" || scene == "mode_titan";

        // moves: menus move at all (off with Reduce motion and in screenshot tours). Low quality keeps the painting and moves its lights;
        // a portrait has no lights of its own, so there it is still.
        public static ArtLife Life(int tier, bool moves, string scene) =>
            !moves || Pass(scene) < 0 ? ArtLife.Still : tier > 0 ? ArtLife.Full : scene == Portrait ? ArtLife.Still : ArtLife.Calm;

        // Redrawn 30 times a second at most, however fast the menus run: nothing on a card moves fast enough to need more.
        public const float MinGap = 1f / 34;
        public static bool Due(float now, float last) => now < last || now - last >= MinGap;
        // Texture size for a card this many pixels big: never more than the painting has to give.
        public static (int w, int h) Size(float w, float h, float cropW, float cropH)
        {
            float k = Math.Min(1, Math.Min(cropW / Math.Max(1, w), cropH / Math.Max(1, h)) * 1.25f);
            return (Math.Max(8, (int)Math.Round(w * k)), Math.Max(8, (int)Math.Round(h * k)));
        }
    }
}
