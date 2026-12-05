// Home follows the player's real time of day (owner, build 715 review). The light band already comes from the phone
// clock (SceneGen.LightOf with SkyClock: day, late, golden, dusk, night). What changes with it now: at dusk a small camp
// is lit, and at night Home is a warm camp: a campfire in front of the team and two torches beside it light the heroes'
// faces (a real light plus the shaders' hero fill), the moon stands behind them so their backs and shoulders get a cool
// rim, and a few far fires glow on the horizon. By day nothing is added. Plain numbers, so Tests~ checks them.
namespace Sigilbound.Core
{
    public static class HomeCampRules
    {
        public enum Kind { None, Dusk, Night }
        public static Kind Of(SceneLight li) => li == null ? Kind.None : li.Night ? Kind.Night : li.Mood == Mood.Dusk ? Kind.Dusk : Kind.None;

        // Where: the fire just in front of the team's front row (App.TeamCamera: rows at z 0.25 and 1.1), and Home's team camera
        // fits the fire too, so it is always on screen (build 47464036142: at z -1.5 the fitted camera left it under the nav bar);
        // the torches just past the widest lineup's ends, a little behind it.
        public static readonly double[] Fire = { 0, 0, -0.7 };
        public const double FrontRowZ = 0.25;
        public const double FireFlameTop = 0.9, TorchX = 3.75, TorchZ = 1.9;
        // The fire's light: warm, from in front and below the faces.
        public static readonly double[] FireColor = { 1.0, 0.6, 0.3 };
        public static double FireIntensity(Kind k) => k == Kind.Night ? 4.0 : k == Kind.Dusk ? 2.0 : 0;   // reviewer, build 47508590953: at 2.6 the team still read blue at night
        public const double FireRange = 9, FireHeight = 0.7, TorchIntensity = 0.9, TorchRange = 4.5;
        // The heroes' fill (the character shaders' _SigilFillColor, no light cost): warm firelight on the camera side.
        public static double Fill(Kind k) => k == Kind.Night ? 1.6 : k == Kind.Dusk ? 0.8 : 0;
        // The element-colour night edge glow (NightLights.EdgeGlow 1.25) at the camp: the firelight carries the faces now, and at
        // full strength the glow turned the team cool and neon (build 47464036142), so the camp keeps it subtle.
        public const float CampEdgeGlow = 0.35f;
        public const float FlameNight = 1.3f, FlameDusk = 0.8f;
        public static readonly double[] FillColor = { 1.0, 0.68, 0.42 };
        // The moon behind the team (light travelling toward the camera): a cool rim on backs and shoulders.
        public const float MoonPitch = 32f, MoonYaw = 180f;
        public const double MoonIntensity = 0.55;
        // Far fires on the horizon (x, y, z): small glows in front of the nearest ridge card (z 28).
        public static readonly double[][] FarFires =
        {
            new[] { -17.0, 0.6, 25.5 }, new[] { -9.5, 1.4, 26.5 }, new[] { -3.0, 0.9, 27.0 }, new[] { 6.5, 1.8, 26.0 }, new[] { 14.0, 0.8, 25.0 }, new[] { 19.5, 1.2, 26.5 },
        };
        public const double FarFireSize = 0.32;

        // Screen height fraction (0 = top) of a world point seen by Home's menu camera (HomeLayout.MenuEye, MenuTarget, MenuFov).
        public static double ScreenY(double y, double z)
        {
            double[] e = HomeLayout.MenuEye, t = HomeLayout.MenuTarget;
            double pitch = System.Math.Atan2(e[1] - t[1], t[2] - e[2]), a = System.Math.Atan2(e[1] - y, z - e[2]);
            return 0.5 + 0.5 * System.Math.Tan(a - pitch) / System.Math.Tan(HomeLayout.MenuFov * System.Math.PI / 360);
        }
    }
}
