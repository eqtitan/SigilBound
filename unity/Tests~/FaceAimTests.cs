// The face close-up camera aims at the face, not at a hood above it (Core/Rig/FaceAim.cs).
using System;

static class FaceAimTests
{
    public static void Run(Action<bool, string> check)
    {
        // Odo: frog hood up to 1.85 m, neck joint 1.40 m, Head pivot 1.47 m; his eyes are near 1.67 m and his mouth near 1.61 m.
        float odo = Sigilbound.Core.FaceAim.LookY(1.85f, 1.40f, 1.47f);
        check(odo > 1.60f && odo < 1.68f, $"face aim: a tall-hooded head is framed between mouth and eyes ({odo:0.000} m), not at the hood");
        // A bare head: top 1.85, neck 1.50, eyes about 1.71 and mouth 1.64.
        float bare = Sigilbound.Core.FaceAim.LookY(1.85f, 1.50f, 1.57f);
        check(bare > 1.63f && bare < 1.72f, $"face aim: a bare head is framed between mouth and eyes ({bare:0.000} m)");
        // Not measured: the old rule (8 cm above the Head pivot).
        check(Math.Abs(Sigilbound.Core.FaceAim.LookY(0f, 1.5f, 1.57f) - 1.65f) < 1e-4, "face aim: an unmeasured head falls back to 8 cm above the Head pivot");
    }
}
