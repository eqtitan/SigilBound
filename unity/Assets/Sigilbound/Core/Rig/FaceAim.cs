// Where the face close-up camera aims (smoke tour face frames, PLAN step 154 tool 2). It used to aim 8 cm above the Head
// bone's pivot; on a hero with a tall hood or hat and a low head joint (Odo: frog hood to 1.85 m, Head joint 1.47 m) that
// framed the hood's frog eyes and cut the mouth off, so blink and jaw shapes could not be proven (real builds 47550212306,
// 47562481901). Now it aims from the head's MEASURED top: the highest vertex skinned mostly to the Head bone in the idle
// pose, a fixed share of the way down toward the neck joint, which lands on the eyes-to-mouth middle for bare heads and
// hooded ones alike.
namespace Sigilbound.Core
{
    public static class FaceAim
    {
        public const float DownShare = 0.45f;   // from the head's top toward the neck joint: the middle of the face

        // Height to aim at. headTop: highest point of the head mesh (m, world); neckY: the neck joint (m, world);
        // headPivotY: the Head bone's pivot, used when the head could not be measured (headTop <= neckY).
        public static float LookY(float headTop, float neckY, float headPivotY)
        {
            if (!(headTop > neckY + 0.05f)) return headPivotY + 0.08f;   // unmeasured: the old rule
            return headTop - DownShare * (headTop - neckY);
        }
    }
}
