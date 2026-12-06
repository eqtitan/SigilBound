// When a melee swing's whoosh starts (audio plan, sync with the heroes' own clips, 2026-12-05). Plain data so Tests~ checks it.
// Until now the whoosh played as the action began, before the run-in: 0.4-0.7 s ahead of the blow. Now it starts so its
// loudest moment lands just before the contact (CharacterView.StrikeContactIn: the run-in, then the clip's measured
// contact frame at its speed, Impact.ImpactFor), for the shared clips and every hero's own (HeroActions, Impact.ClipImpact).
namespace Sigilbound.Core
{
    public static class StrikeAudio
    {
        // Seconds into each family's sfx_swing_* files where the whoosh is loudest (mean of the variants, measured on the
        // shipped files), plus 0.04 s so the whoosh peaks just before the blow rather than on it. Bows: the sound is the draw
        // and the release, and their contact is the arrow landing, so they keep starting with the action.
        public static float Lead(WeaponFamily f) => f switch
        {
            WeaponFamily.Blade => 0.10f, WeaponFamily.Daggers => 0.09f, WeaponFamily.Heavy => 0.18f, WeaponFamily.Polearm => 0.21f,
            WeaponFamily.Shield => 0.21f, WeaponFamily.Unarmed => 0.14f, _ => 0f,
        };
        public const float MaxWait = 1.0f;
        // How long to hold the whoosh back (scaled seconds); 0 = play now.
        public static float Wait(WeaponFamily f, float contactIn)
        {
            if (f == WeaponFamily.Bow || f == WeaponFamily.Caster || f == WeaponFamily.Support || contactIn <= 0f) return 0f;
            float w = contactIn - Lead(f);
            return w <= 0f ? 0f : System.Math.Min(MaxWait, w);
        }
    }
}
