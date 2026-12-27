// The ultimate burst (owner review 2026-12-02, stage F; ported from PR 91 onto the ground and flash rules main has had since:
// BattleFx.GroundMask, GroundPeak and AirPeak). Same pools and primitives as SkillFx.cs, sized in metres from Core BattleFx.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx
    {
        // An ultimate reaching one unit, on its contact frame (BattleController.ShowEvents). Before, the only thing an ultimate
        // added on its targets was a signature of 5 to 14 cm sparks fired at the cast, before the blow had landed.
        //   - a shock ring on the ground under the unit (one ground set per unit, FreshGround)
        //   - an upright flash at its chest, held to AirPeak and dimmed by Settings > Flash effects
        //   - a translucent column, gone within MaxLifeOnTarget
        //   - big element motes and streaks, the element's own detail layer and the hero's motif
        // onFoe false (heals, shields and buffs of a support ultimate): no shock or flash, a softer ring and column.
        // crowd (three or more reached at once): the ring, column, sparks and motif only. The rest is one draw call each per unit,
        // which put a whole-team ultimate 22 over what it cost before (278 to 300) and a layout shot over the 310 budget.
        public void UltHit(Vector3 chest, Vector3 feet, Element el, Motif m, bool onFoe, bool crowd = false)
        {
            if (el == Blow && onFoe) { BlowHit(chest, feet, crowd); return; }
            var P = Of(el); var g = Ground(feet);
            float ring = (float)BattleFx.UltRing, flash = (float)BattleFx.UltFlash, life = (float)BattleFx.UltLife;
            float fl = Mathf.Max(0.25f, Access.FlashScale);
            Wall(feet, 0.42f, onFoe ? 0.8f : 0.6f, 0.4f, (float)BattleFx.UltColumn, P.Main, onFoe ? 1f : 0.7f, (float)BattleFx.LifeOnTarget(life));
            if (FreshGround(_hitGround, g))
            {
                GroundFx(onFoe ? _shock : _ring, g, 0.5f, onFoe ? ring : ring * 0.7f, P.Main, onFoe ? 1f : 0.7f, life * 0.75f);
                if (onFoe && !crowd) GroundFx(_pool, g, ring * 0.5f, ring * 0.8f, P.Main, 0.5f, life);
            }
            if (onFoe)
            {
                // the element's MAIN colour: the core is near white for Tide and Light
                if (!crowd) GroundFx(_flare, chest, flash * 0.5f, flash, OnBody(P.Main, 0.9f * fl), 0.9f * fl, 0.28f, 0, 0, true, true);
                for (int i = 0; i < N(14); i++)
                {
                    var o = Random.onUnitSphere; o.y = Mathf.Abs(o.y) * 0.7f;
                    Streak(chest + o * 0.25f, o * Random.Range(4f, 7.5f), Hdr(i % 3 == 0 ? P.Core : P.Main, 1.4f), Random.Range(0.05f, 0.09f), Random.Range(0.22f, 0.4f));
                }
            }
            for (int i = 0; i < N(16); i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f + 0.2f;
                Spark(_over, chest + Random.insideUnitSphere * 0.45f, d * Random.Range(1.2f, 2.6f), Hdr(i % 2 == 0 ? P.Core : P.Main, 1.2f), Random.Range(0.14f, 0.26f), Random.Range(0.45f, 0.8f));
            }
            if (!crowd) Detail(chest, el, 1.1f);
            Signature(chest, el, m, 1.1f);
        }
    }
}
