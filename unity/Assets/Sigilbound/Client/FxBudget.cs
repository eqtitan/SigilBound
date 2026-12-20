// Low tier only: a cap on battle-effect renderers alive at once across the whole screen (review A2 round 8, lead's option a,
// L435). The Low budget counts every visible renderer (PerfBudgets.ByTier[0].Renderers = 90); the Hollow deep's mid-cast peak
// went over it on skill effects. Each effect piece that would make a renderer (SkillFx's pooled decals, pillars, domes, trails
// and lines; Vfx's hit and cast particle bursts and slashes) asks Admit as it starts, with its kind. Round 16 (L443): the cap
// has a priority. Path pieces (projectile trails, beams, bolts, blade arcs, wind ribbons: what shows who hits whom) and the
// cast's ground rune ring are kept first: at the cap, such a piece switches off the oldest live Extra piece (sparks, puffs,
// extra rings, halos, pillars, domes, bursts) and takes its place. An Extra piece at the cap stays off for its life. The count
// alive stays at LowFxKeyRenderers (10; extras alone stop at 8, and at 4 while a path or ring is alive, L447), except
// that rings and shield domes are never dropped (L449). L446: each target's hit, shield and ground ring
// is a Ring too. Medium and up are untouched. SBFXCAP in the budget log counts kept and dropped pieces by kind.
using System.Collections.Generic;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    public static class FxBudget
    {
        public enum Kind { Path = 0, Ring = 1, Extra = 2 }
        public static int Dropped, Kept;   // since the last SBFXCAP line (ShotsMode.LogBudget)
        public static readonly int[] KeptBy = new int[3], DroppedBy = new int[3];   // the same by Kind; an evicted Extra counts as dropped
        struct Live { public Renderer R; public Kind K; }
        static readonly List<Live> _live = new List<Live>();
        static readonly HashSet<Renderer> _off = new HashSet<Renderer>();   // switched off by the cap for this piece's life

        public static bool Admit(Renderer r, Kind kind = Kind.Extra)
        {
            if (r == null) return true;
            int tier = Quality.I != null ? Quality.I.Tier : 2;
            if (tier > 0) { r.enabled = true; return true; }
            _off.Remove(r);
            _live.RemoveAll(x => x.R == null || x.R == r || !x.R.enabled || !x.R.gameObject.activeInHierarchy);
            _off.RemoveWhere(x => x == null || !x.gameObject.activeInHierarchy);
            // all pieces stop at LowFxKeyRenderers; extras at LowFxRenderers, or LowFxExtrasWithKeys while a path or ring is alive.
            // A path or ring takes the oldest extra's place when full, and trims the extras to LowFxExtrasWithKeys (L446, L447).
            int extras = 0; foreach (var x in _live) if (x.K == Kind.Extra) extras++;
            bool keys = extras < _live.Count;
            bool ok;
            if (kind == Kind.Extra) ok = _live.Count < PerfBudgets.LowFxKeyRenderers && extras < (keys ? PerfBudgets.LowFxExtrasWithKeys : PerfBudgets.LowFxRenderers);
            else
            {
                while (extras > 0 && (extras > PerfBudgets.LowFxExtrasWithKeys || _live.Count >= PerfBudgets.LowFxKeyRenderers))
                {
                    int i = _live.FindIndex(x => x.K == Kind.Extra);   // the oldest extra piece gives its place
                    var ev = _live[i]; ev.R.enabled = false; _off.Add(ev.R); _live.RemoveAt(i); DroppedBy[(int)Kind.Extra]++; Dropped++; extras--;
                }
                // a ring (the cast circle, each target's hit, shield or ground ring, a shield dome) is never dropped: it shows who
                // was hit (review A2 round 20, L449); paths stop at LowFxKeyRenderers
                ok = kind == Kind.Ring || _live.Count < PerfBudgets.LowFxKeyRenderers;
            }
            r.enabled = ok;
            if (ok) { _live.Add(new Live { R = r, K = kind }); Kept++; KeptBy[(int)kind]++; }
            else { _off.Add(r); Dropped++; DroppedBy[(int)kind]++; }
            return ok;
        }

        // False while the cap keeps this renderer off (callers that switch renderers back on ask first).
        public static bool Allowed(Renderer r) => r == null || !_off.Contains(r);

        public static string Counts() => $"path:{KeptBy[0]}/{DroppedBy[0]} ring:{KeptBy[1]}/{DroppedBy[1]} extra:{KeptBy[2]}/{DroppedBy[2]}";
        public static void Reset() { Dropped = Kept = 0; System.Array.Clear(KeptBy, 0, 3); System.Array.Clear(DroppedBy, 0, 3); }
    }
}
