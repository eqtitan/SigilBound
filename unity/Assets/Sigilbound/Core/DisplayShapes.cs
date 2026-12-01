// The display shapes every screen must work on (docs/sigilbound/art/UI_LAYOUT.md, PLAN step 138; the owner: "We need a
// standard that is dynamic and works equally well on all native displays"). One table for the rule tests (Tests~) and the
// smoke tour's matrix pass (ShotsMode -sbShotsMatrix=<name>), and the one place the UI scale is worked out (Client/Ui.cs):
// landscape scales from the screen's SHORT side (RefH units tall: 480 on phones and tablets, 600 on desktops), portrait lays
// out a 390-unit column scaled to the width. So every shape sees the same text size in units, and only the long side's
// length changes: wider phones get more room at the sides, never smaller text.
namespace Sigilbound.Core
{
    public readonly struct DisplayShape
    {
        public readonly string Name; public readonly int PxW, PxH; public readonly bool Mobile;
        public DisplayShape(string name, int w, int h, bool mobile) { Name = name; PxW = w; PxH = h; Mobile = mobile; }
        public bool Landscape => PxW > PxH;
        public float Scale => DisplayShapes.ScaleOf(PxW, PxH, Mobile);
        public float UnitsW => PxW / Scale;   // the whole screen in layout units (Ui.FullW)
        public float UnitsH => PxH / Scale;   // (Ui.H)
        public float Aspect => System.Math.Max(PxW, PxH) / (float)System.Math.Min(PxW, PxH);
        public override string ToString() => $"{Name} {PxW}x{PxH}";
    }

    public static class DisplayShapes
    {
        public const float ColumnW = 390f, PhoneRefH = 480f, DesktopRefH = 600f;
        public static float RefH(bool mobile) => mobile ? PhoneRefH : DesktopRefH;
        // Pixels per layout unit (Ui.Scale): the short side in landscape, the 390 column in portrait.
        public static float ScaleOf(int pxW, int pxH, bool mobile) => pxW > pxH ? pxH / RefH(mobile) : pxW / ColumnW;

        // Phones at 16:9, 19.5:9 (2340x1080, and the owner's Galaxy S26+ at 2000x923), 20:9 and 21:9, both ways round;
        // a 4:3 tablet both ways round; 16:9 and 21:9 desktop windows.
        public static readonly DisplayShape[] Matrix =
        {
            new DisplayShape("phone-16x9-land", 1920, 1080, true),
            new DisplayShape("phone-19.5x9-land", 2340, 1080, true),
            new DisplayShape("phone-s26-land", 2000, 923, true),       // the owner's Galaxy S26+ as set (19.5:9; build 299 screenshots)
            new DisplayShape("phone-20x9-land", 2400, 1080, true),
            new DisplayShape("phone-21x9-land", 2520, 1080, true),
            new DisplayShape("phone-16x9-port", 1080, 1920, true),
            new DisplayShape("phone-19.5x9-port", 1080, 2340, true),
            new DisplayShape("phone-20x9-port", 1080, 2400, true),
            new DisplayShape("phone-21x9-port", 1080, 2520, true),
            new DisplayShape("tablet-4x3-land", 2048, 1536, true),
            new DisplayShape("tablet-4x3-port", 1536, 2048, true),
            new DisplayShape("desktop-16x9", 1920, 1080, false),
            new DisplayShape("desktop-21x9", 2560, 1080, false),       // UI_STANDARD.md 1: desktop 16:9 and 21:9
        };

        public static DisplayShape? Find(string name)
        {
            foreach (var s in Matrix) if (s.Name == name) return s;
            return null;
        }
    }
}
