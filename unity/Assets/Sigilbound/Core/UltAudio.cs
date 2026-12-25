// Per-hero ultimate signatures (audio plan item 4, 2026-12-05; docs/sigilbound/audio/AUDIO_PLAN.md section 3). Plain data so
// Tests~/HeroUltAudioTests.cs checks it outside Unity. Uniqueness rises with rarity (the owner's rule for actions): Commons,
// Rares and Epics play their element's signature (sfx_ult_<element>); every Legendary, and each of the Mythical Ashmira's two
// forms, has a signature of its own (sfx_ult_<id>, Tools~/audio/make_hero_ults.py) on the element's timing.
namespace Sigilbound.Core
{
    public static class UltAudio
    {
        // Heroes with their own signature. ashmira_queen is Ashmira's Ember Queen form (her form-2 template keeps her id).
        public static readonly string[] Heroes =
        {
            "vaelith", "kharra", "wick", "pyrrhus", "ilsabet", "obrecht", "vorgrim", "edda", "ashmira", "ashmira_queen",
            "aelira", "azura", "morvoren", "leofric",
            "ulfgar", "zephyrine", "stormbearer", "aveline",
            "seraphine", "solenne", "aurex", "clemence", "hartwin",
            "morwenna", "nocturne", "kaelith", "vex", "aldric", "ondessa", "nyssa", "gloam", "vessa",
        };
        static System.Collections.Generic.HashSet<string> _set;

        // Every signature (element or hero) blooms 0.45 s in (sfx_ult.py HIT). When an ultimate's blow lands later (its clip's
        // impact frame, after the run-in), the signature waits so its bloom lands on the blow; never more than MaxWait.
        public const float Bloom = 0.45f, MaxWait = 1.2f;
        // Mythical transformations with a sound of their own (sfx_transform_<id>, make_hero_ults.py transforms): played with the
        // form burst on the way into form 2; it blooms on the transformation clip's burst (Sig_Ashmira_Ignite at 0.40 s).
        public static readonly string[] Transforms = { "ashmira" };
        public static string TransformKey(string heroId, int toForm) => toForm == 2 && heroId != null && System.Array.IndexOf(Transforms, heroId) >= 0 ? "transform_" + heroId : null;
        public static float Wait(float contactIn) => contactIn <= Bloom ? 0f : System.Math.Min(MaxWait, contactIn - Bloom);

        // The Sound name for a hero's ultimate ("ult_<id>", "ult_ashmira_queen"), or null when the hero plays its element's.
        public static string Key(string heroId, bool form2)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            _set ??= new System.Collections.Generic.HashSet<string>(Heroes);
            string id = form2 && _set.Contains(heroId + "_queen") ? heroId + "_queen" : heroId;
            return _set.Contains(id) ? "ult_" + id : null;
        }
    }
}
