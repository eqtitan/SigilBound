// Stage F effects (owner review 2026-12-02): the ultimate burst and the Hollow death embers. Same pools and primitives as
// SkillFx.cs; sized in metres from Core BattleFx so the limits are tested outside Unity.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx
    {
        public static int UltHits;   // the smoke tour's SBULT line: bursts shown this run

        // An ultimate reaching one unit, on the contact frame (BattleController.ShowEvents): every ultimate is visible in its
        // element colour at phone size (the owner saw nothing for Dawnbreak, Crown of Ruin, Avalanche or Drown in Dark: the
        // old ultimate signature was 0.05-0.14 m sparks, a few pixels on the phone, fired at the cast, not the contact).
        //   - a shock ring and a glow on the ground under the unit (BattleFx.UltRing), the ground's own cue at any angle
        //   - an upright flash and burst at its chest (UltFlash), dimmed by Settings > Flash effects
        //   - a translucent column (UltColumn; FxPillar, so the unit inside still shows), gone within MaxLifeOnTarget
        //   - big element motes, the element's own detail layer and the hero's motif in the element's colours
        // onFoe false (heals, shields, buffs from a support ultimate): no shock or burst, a softer ring and column.
        public void UltHit(Vector3 chest, Vector3 feet, Element el, Motif m, bool onFoe)
        {
            UltHits++;
            var P = Of(el); var g = Ground(feet);
            float ring = (float)BattleFx.UltRing, flash = (float)BattleFx.UltFlash, column = (float)BattleFx.UltColumn, life = (float)BattleFx.UltLife;
            float fl = Mathf.Max(0.25f, Access.FlashScale);
            GroundFx(_glow, g, ring * 0.45f, ring * 0.75f, P.Main, onFoe ? 0.6f : 0.45f, life);
            Wall(feet, 0.42f, onFoe ? 0.8f : 0.6f, 0.4f, column, P.Main, onFoe ? 1f : 0.8f, (float)BattleFx.LifeOnTarget(life));
            if (onFoe)
            {
                GroundFx(_shock, g, 0.5f, ring, P.Main, 1.0f, life * 0.75f);
                GroundFx(_shock, g, 0.3f, ring * 0.7f, P.Core, 0.6f, life * 0.6f);
                // The flash and burst take the element's MAIN colour: its core is near white for Tide and Light, and Azura's
                // Abyssal Spear read icy white rather than blue in build 47252136329.
                GroundFx(_flare, chest, flash * 0.5f, flash, P.Main, 0.9f * fl, 0.28f, 0, 0, true, true);
                GroundFx(_burst, chest, 0.8f, flash * 0.65f, P.Main, 0.8f * fl, 0.3f, 0, 0, true);
            }
            else GroundFx(_ring, g, 0.6f, ring * 0.7f, P.Core, 0.7f, life);
            int n = N(16);
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.2f;
                Spark(_over, chest + Random.insideUnitSphere * 0.45f, d * Random.Range(1.2f, 2.6f), Hdr(i % 2 == 0 ? P.Core : P.Main, 1.2f), Random.Range(0.16f, 0.3f), Random.Range(0.45f, 0.8f));
            }
            Detail(chest, el, 1.15f);
            Signature(chest, el, m, 1.1f, true);
        }

        // A Hollow crumbling away (HollowLook.FadeOut): violet and red embers rising off the body for the fade's length.
        public void HollowEmbers(Vector3 centre, float dur)
        {
            var red = new Color(2.2f, 0.25f, 0.5f, 1); var violet = Of(Element.Shadow).Main;
            StartCoroutine(Stream(dur, N(40), k => Spark(_over,
                centre + new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.8f, 0.9f) * (1 - k * 0.5f), Random.Range(-0.4f, 0.4f)),
                new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.4f), Random.Range(-0.2f, 0.2f)),
                Hdr(Random.value < 0.5f ? red : violet, 1.1f), Random.Range(0.08f, 0.16f), Random.Range(0.5f, 0.9f))));
        }
    }
}
