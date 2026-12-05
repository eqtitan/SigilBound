// Status icons (owner-approved legend, 2026-11-26) in place of the text tags (DEF+, PSN...) under the
// health bars. Gold rims are buffs, violet rims debuffs; the small number is the turns left. Tapping a
// unit's icons opens the legend. Art: Resources/StatusIcons/<FxType>.png, rendered from the approved page.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class StatusIcons
    {
        static readonly Dictionary<FxType, Texture2D> _tex = new Dictionary<FxType, Texture2D>();
        public static Texture2D Get(FxType t)
        {
            if (!_tex.TryGetValue(t, out var x)) { x = Resources.Load<Texture2D>("StatusIcons/" + t); _tex[t] = x; }
            return x;
        }

        public static readonly (FxType t, string name, string what)[] Legend =
        {
            (FxType.AtkUp, "Attack up", "Deals more damage."), (FxType.DefUp, "Defense up", "Takes less damage."),
            (FxType.SpdUp, "Speed up", "Acts sooner."), (FxType.Regen, "Regeneration", "Heals each turn."),
            (FxType.Shield, "Shield", "Absorbs damage."), (FxType.Taunt, "Taunt", "Enemies must attack it."),
            (FxType.Counter, "Counter", "Strikes back when hit."), (FxType.Revive, "Revive", "Saved once from falling."),
            (FxType.AtkDown, "Attack down", "Deals less damage."), (FxType.DefDown, "Defense down", "Takes more damage."),
            (FxType.Slow, "Slow", "Acts later."), (FxType.Poison, "Poison", "Loses health each turn (stacks up to 3)."),
            (FxType.Burn, "Burn", "Takes fire damage each turn (stacks up to 3)."), (FxType.Stun, "Stun", "Skips its next turn."),
            (FxType.Broken, "Broken", "Weakness break: its orange bar filled (hits from the element that beats it), so it loses its next turn."),
        };

        // "Poison: loses health each turn" for a hold-to-show hint (Ui.Hint).
        public static string Describe(FxType t)
        {
            foreach (var l in Legend) if (l.t == t) return l.name + ": " + l.what;
            return t.ToString();
        }

        // Draws the icons left to right from (x, y) (or centred on x when centre), each `size` square with its
        // turns in the corner. Effects without art fall back to their text tag. Returns the area covered.
        public static Rect Row(float x, float y, IList<Effect> effects, float size, bool centre) => Row(x, y, effects, size, centre, null);

        // The status row inside a battle unit frame (owner-approved design, step 138; Core UnitFrame): buffs from the left on
        // a gold rim, debuffs from the right on a red rim, turns left as a small number on each, a stack count in the corner,
        // and "+N" in the last slot when they don't all fit. A new effect pops on its icon.
        public static void FrameRow(UnitFrame.Rects r, IList<Effect> effects, IList<(FxType fx, float k)> pops)
        {
            int nb = 0, nd = 0;
            // A two-form hero's Form effect shows as the badge on her bar (BattleController), not as an icon.
            for (int i = 0; i < effects.Count; i++) if (effects[i].Type == FxType.Form) continue; else if (FxDef.IsBuff(effects[i].Type)) nb++; else nd++;
            var (sb, sd, more) = UnitFrame.Fit(nb, nd, r.Slots);
            int ib = 0, id = 0;
            for (int i = 0; i < effects.Count; i++)
            {
                var e = effects[i]; bool buff = FxDef.IsBuff(e.Type);
                if (e.Type == FxType.Form) continue;
                if (buff && ib < sb) FrameIcon(Ui.ToRect(r.Icon(ib++)), e, true, pops);
                else if (!buff && id < sd) FrameIcon(Ui.ToRect(r.IconFromRight(id++)), e, false, pops);
            }
            if (more > 0)
            {
                var m = Ui.ToRect(r.Icon(sb));
                Ui.Round(m, new Color(0.07f, 0.05f, 0.09f, 0.95f), Palette.Dim, 8);
                Ui.Text(new Rect(m.x - 4, m.y, m.width + 8, m.height), "+" + more, 11, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
        }
        static void FrameIcon(Rect r, Effect e, bool buff, IList<(FxType fx, float k)> pops)
        {
            float pk = -1;
            if (pops != null) for (int p = 0; p < pops.Count; p++) if (pops[p].fx == e.Type) pk = pops[p].k;
            float s = pk >= 0 ? 1f + 0.5f * (1f - pk) * (1f - pk) : 1f;
            var c = new Rect(r.center.x - r.width * s / 2, r.center.y - r.height * s / 2, r.width * s, r.height * s);
            Ui.Round(c, buff ? new Color(0.17f, 0.23f, 0.33f) : new Color(0.23f, 0.14f, 0.25f), buff ? Palette.Gold : Palette.Hex("#e0524f"), Mathf.RoundToInt(c.width / 2));
            var t = Get(e.Type);
            var inner = new Rect(c.x + 2, c.y + 2, c.width - 4, c.height - 4);
            if (t != null) GUI.DrawTexture(inner, t);
            else Ui.Text(inner, SkillText.EffectShort(e.Type), 11, buff ? Palette.Gold : Palette.Hex("#c07aff"), FontStyle.Bold, TextAnchor.MiddleCenter);
            if (e.Stacks > 1) Ui.Text(new Rect(c.x - 5, c.y - 6, 12, 12), e.Stacks.ToString(), 11, new Color(1f, 0.85f, 0.45f), FontStyle.Bold, TextAnchor.MiddleCenter);
            if (e.Turns > 0 && e.Type != FxType.Shield)
            {
                var n = new Rect(c.xMax - 7, c.yMax - 8, 11, 11);
                Ui.Round(n, new Color(0.07f, 0.05f, 0.09f, 0.95f), buff ? Palette.Gold : Palette.Hex("#e0524f"), 5);
                Ui.Text(new Rect(n.x - 3, n.y - 1, n.width + 6, n.height + 2), NumText.Of(e.Turns), 11, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
        }

        // pops: effects just applied, with their age 0..1. Each pops on its icon (drawn 1.7x, easing back, on a soft glow
        // in the buff or debuff colour) instead of floating its name over the battle (PLAN step 137: "Regen" and
        // "Taunt" landed on the plates).
        public static Rect Row(float x, float y, IList<Effect> effects, float size, bool centre, IList<(FxType fx, float k)> pops)
        {
            // A stacked effect (Poison/Burn x2/x3) gets extra room on its right for a readable "x3" (the
            // corner badge was too small to read at battle size).
            // The turns badge is at least 12 units with a 10-point digit (UX review #3: it was about 6.5 sp), so
            // icons get a wider gap for the badge that hangs off their corner.
            float bsz = Mathf.Max(12, size * 0.62f), gap = 2 + bsz * 0.35f, sw = size * 1.3f;
            float w = -gap; foreach (var e in effects) if (e.Type != FxType.Form) w += size + gap + (e.Stacks > 1 ? sw : 0);
            float x0 = centre ? x - w / 2 : x, cx = x0;
            int fs = Mathf.Max(Ui.MinText, Mathf.RoundToInt(size * 0.72f));
            for (int i = 0; i < effects.Count; i++)
            {
                var e = effects[i]; if (e.Type == FxType.Form) continue;   // shown as the form badge, not an icon
                var r = new Rect(cx, y, size, size);
                cx += size + gap + (e.Stacks > 1 ? sw : 0);
                var t = Get(e.Type);
                float pk = -1;
                if (pops != null) for (int p = 0; p < pops.Count; p++) if (pops[p].fx == e.Type) pk = pops[p].k;
                if (pk >= 0)
                {
                    float s = 1f + 0.7f * (1f - pk) * (1f - pk), gsz = size * (s + 0.35f);
                    var c = FxDef.IsBuff(e.Type) ? new Color(1f, 0.85f, 0.4f, 0.55f * (1f - pk)) : new Color(0.75f, 0.45f, 1f, 0.55f * (1f - pk));
                    Ui.Round(new Rect(r.center.x - gsz / 2, r.center.y - gsz / 2, gsz, gsz), c, null, Mathf.RoundToInt(gsz / 2));
                    if (t != null) GUI.DrawTexture(new Rect(r.center.x - size * s / 2, r.center.y - size * s / 2, size * s, size * s), t);
                }
                else if (t != null) GUI.DrawTexture(r, t);
                else Ui.Text(r, SkillText.EffectShort(e.Type), 11, FxDef.IsBuff(e.Type) ? Palette.Gold : Palette.Hex("#c07aff"), FontStyle.Bold, TextAnchor.MiddleCenter);
                if (e.Stacks > 1)
                {
                    var sr = new Rect(r.xMax + 1, r.y, sw, size);
                    Ui.Text(new Rect(sr.x + 1, sr.y + 1, sr.width, sr.height), NumText.Times(e.Stacks), fs, new Color(0, 0, 0, 0.85f), FontStyle.Bold, TextAnchor.MiddleLeft);
                    Ui.Text(sr, NumText.Times(e.Stacks), fs, new Color(1f, 0.85f, 0.45f), FontStyle.Bold, TextAnchor.MiddleLeft);
                }
                if (e.Turns > 0 && e.Type != FxType.Shield)
                {
                    var n = new Rect(r.xMax - bsz * 0.65f, r.yMax - bsz * 0.65f, bsz, bsz);
                    Ui.Round(n, new Color(0.07f, 0.05f, 0.09f, 0.95f), FxDef.IsBuff(e.Type) ? Palette.Gold : Palette.Hex("#a05ae0"), Mathf.RoundToInt(bsz / 2));
                    Ui.Text(n, NumText.Of(e.Turns), Mathf.Max(Ui.MinText, Mathf.RoundToInt(bsz * 0.8f)), Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
                }
            }
            return new Rect(x0, y, Mathf.Max(0, w), size);
        }

        // A unit bar's icon row (BattleController.Bars): one entry per kind of effect, buffs first, with how many of it the
        // unit carries (several instances, or one with Stacks). The Form effect shows on the level badge, not here.
        public const int BarMax = 3;
        public static List<(FxType type, int count)> Group(IList<Effect> effects)
        {
            var list = new List<(FxType, int)>();
            for (int pass = 0; pass < 2; pass++)
                foreach (var e in effects)
                {
                    if (e.Type == FxType.Form || FxDef.IsBuff(e.Type) != (pass == 0)) continue;
                    int n = Mathf.Max(1, e.Stacks), at = list.FindIndex(x => x.Item1 == e.Type);
                    if (at >= 0) list[at] = (e.Type, list[at].Item2 + n); else list.Add((e.Type, n));
                }
            return list;
        }
        // The unit bar's hold hint: the shield's value first (it is drawn as an HP-bar overlay, not a number), then the effects.
        public static string HoldLine(int shield, List<(FxType type, int count)> kinds)
        {
            string fx = kinds.Count > 0 ? DescribeAll(kinds) : "";
            if (shield <= 0) return fx;
            return fx.Length > 0 ? $"Shield {NumText.Full(shield)} · {fx}" : $"Shield {NumText.Full(shield)}";
        }
        // Every effect on the bar, for the hold hint ("Attack Up x3 · Shield · Poison").
        public static string DescribeAll(List<(FxType type, int count)> kinds)
        {
            var parts = new List<string>();
            foreach (var (t, n) in kinds) parts.Add(n > 1 ? $"{SkillText.EffectShort(t)} x{n}" : SkillText.EffectShort(t));
            return string.Join(" · ", parts);
        }

        // The legend modal: every icon, its name and what it does, in two columns.
        public static void ShowLegend(App app)
        {
            int rows = (Legend.Length + 1) / 2;
            float t = Mathf.Max(44, Ui.Tap);
            app.InfoModal("Status icons", 70 + rows * 40 + t, b =>
            {
                float cw = b.width / 2;
                for (int i = 0; i < Legend.Length; i++)
                {
                    var (t, name, what) = Legend[i];
                    float x = b.x + (i % 2) * cw, y = b.y + (i / 2) * 40;
                    var tex = Get(t); if (tex != null) GUI.DrawTexture(new Rect(x, y, 34, 34), tex);
                    Ui.Text(new Rect(x + 40, y, cw - 44, 18), name, 13, Palette.Text, FontStyle.Bold);
                    Ui.Text(new Rect(x + 40, y + 17, cw - 44, 18), what, 11, Palette.Dim);
                }
                if (app.ModalFooter(b, "Close")) app.CloseModal(); // the one info-modal footer, 48 dp
            });
        }
    }
}
