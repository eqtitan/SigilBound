// The Hollow enemies' embers (Client/HollowLook): sparks rising off a body that crumbles away after its fall, or drawn in to one
// that takes shape at the start of a wave. The shared spark system, scaled by tier like every other effect; no new material.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class SkillFx
    {
        static readonly Color HollowSpark = new Color(2.2f, 0.25f, 0.5f, 1);

        // centre: the middle of the body as it stands or lies; half: how far it reaches each way (metres).
        public void HollowEmbers(Vector3 centre, Vector3 half, float dur, bool arriving)
        {
            var violet = Of(Element.Shadow).Main;
            StartCoroutine(Stream(dur, N((float)BattleFx.HollowEmberCount), k =>
            {
                var off = new Vector3(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y), Random.Range(-half.z, half.z));
                var up = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.6f, 1.5f), Random.Range(-0.25f, 0.25f));
                var c = Hdr(Random.value < 0.6f ? HollowSpark : violet, 1.1f);
                if (arriving) Spark(_over, centre + off * 1.9f, off * -1.9f + up * 0.3f, c, Random.Range(0.07f, 0.14f), Random.Range(0.35f, 0.6f));
                else Spark(_over, centre + off, up, c, Random.Range(0.08f, 0.16f), Random.Range(0.5f, 0.95f));
            }));
        }
    }
}
