// Low tier only: a cap on battle-effect renderers alive at once (review A2 round 8, lead's option a, L385). The Low budget
// counts every visible renderer (PerfBudgets.ByTier[0].Renderers = 90); the Hollow deep's mid-cast peak went over it on skill
// effects. Each effect piece that would make a renderer (SkillFx's pooled decals, pillars, domes, trails and lines; Vfx's hit
// and cast particle bursts and slashes) asks Admit as it starts: over the cap its renderer stays off for that piece's life, the
// rest of the effect plays. The first pieces of a cast start first and are kept, so the skill's signature shape and colour
// stay; later sparks and extra rings are the ones dropped. Medium and up are untouched. SBFXCAP in the budget log counts both.
using System.Collections.Generic;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public static class FxBudget
    {
        public static int Dropped, Kept;   // since the last SBFXCAP line (ShotsMode.LogBudget)
        static readonly List<Renderer> _live = new List<Renderer>();

        public static bool Admit(Renderer r)
        {
            if (r == null) return true;
            int tier = Quality.I != null ? Quality.I.Tier : 2;
            if (tier > 0) { r.enabled = true; return true; }
            _live.RemoveAll(x => x == null || x == r || !x.enabled || !x.gameObject.activeInHierarchy);
            bool ok = _live.Count < PerfBudgets.LowFxRenderers;
            r.enabled = ok;
            if (ok) { _live.Add(r); Kept++; } else Dropped++;
            return ok;
        }
    }
}
