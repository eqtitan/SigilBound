using System;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The arena on a wide screen (rects: Core/MenuLayout.ArenaPage). Three rivals side by side, each the painting of their leader with
    // the rest of the team at its foot; tapping one opens team setup. It was a scrolling list that showed one rival at a time, as four
    // names, under a gold button each.
    public sealed partial class App
    {
        const int CrestLights = 28;
        (int seed, float t0) _rivalsIn = (0, -9);   // new rivals walk in one after another
        const float RivalInSecs = 0.32f, RivalInStep = 0.09f;

        void DrawArenaWide(Rect area)
        {
            var A = G.EnsureModes().arena; var tier = Trials.TierFor(A.points); var rivals = G.CurrentRivals(); int tries = G.S.daily.arenaTries;
            var L = MenuLayout.ArenaPage(Ui.ToBox(area), Mathf.Max(44, Ui.Tap), rivals.Count, !string.IsNullOrEmpty(A.pendingTier));
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), Loc.T("arena.title", "Arena"))) { GoBack(); return; }
            var line = Ui.ToRect(L.Line); string choose = Loc.T("arena.choose", "Choose a rival"), power = Loc.F("arena.power", "Your power {n}", ("n", Ui.Fmt(G.TeamPower)));
            Ui.TextOnArt(line, line.width < 230 ? choose : $"{choose}  ·  {Ui.ColorTag(power, Palette.Gold)}", 14, Palette.Hex("#f3e3c3"), FontStyle.Bold);
            if (PrepTool(Ui.ToRect(L.Fresh), Icon.Friends, Loc.T("arena.fresh", "New rivals"))) { G.RefreshRivals(); Save(); Sound.I?.Play(UiAudio.Tap); return; }
            ArenaRank(L, A, tier, tries);
            if (_rivalsIn.seed != A.seed) _rivalsIn = (A.seed, Access.ReduceMotion ? -9 : Motion.Now);
            for (int i = 0; i < rivals.Count; i++)
            {
                float t = Mathf.Clamp01((Motion.Now - _rivalsIn.t0 - i * RivalInStep) / RivalInSecs), rest = (1 - t) * (1 - t); var r = Ui.ToRect(L.Rivals[i]); var was = GUI.color;
                r.y += rest * 26; r.height -= rest * 26; GUI.color = new Color(1, 1, 1, t);
                bool go = RivalBanner(r, rivals[i], i, tries > 0); GUI.color = was;
                if (go) { OpenArenaPrep(rivals[i]); return; }
            }
        }

        // Your rank: a crest ringed by lights that fill up to the next tier.
        void ArenaRank(MenuLayout.ArenaRects L, ArenaSave A, ArenaTier tier, int tries)
        {
            int ti = Array.IndexOf(Trials.Tiers, tier); var next = ti + 1 < Trials.Tiers.Length ? Trials.Tiers[ti + 1] : null; var c = TierColor(ti);
            float way = next == null ? 1 : Mathf.Clamp01((A.points - tier.Min) / (float)(next.Min - tier.Min));
            var all = Ui.ToRect(L.Rank); Ui.Round(all, new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 14);
            var r = Ui.ToRect(L.Crest); float lit = way * CrestLights, d = r.width;
            Motion.Glow(r.center, d * 1.5f, c, 0.5f);
            for (int i = 0; i < CrestLights; i++)
            {
                float a = (i / (float)CrestLights - 0.25f) * Mathf.PI * 2; var at = r.center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (d / 2 - 4); bool on = i < lit;
                if (on) Motion.Glow(at, 16, c, 0.6f);
                float s = on ? 6 : 4; Ui.Dot(new Rect(at.x - s / 2, at.y - s / 2, s, s), on ? Color.Lerp(c, Color.white, 0.35f) : Palette.Line);
            }
            var disc = new Rect(r.x + 13, r.y + 13, d - 26, d - 26); Ui.Dot(disc, GearDark, c);
            float m = disc.width * 0.5f; Icons.Painted(new Rect(r.center.x - m / 2, disc.y + disc.height * 0.07f, m, m), "sword");
            Ui.Text(new Rect(disc.x, disc.y + disc.height * 0.57f, disc.width, disc.height * 0.22f), Ui.Fmt(A.points), d > 110 ? 22 : 16, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            if (d > 110) Ui.Text(new Rect(disc.x, disc.y + disc.height * 0.76f, disc.width, 16), Loc.T("arena.points", "points"), 11, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.MiddleCenter);
            Ui.Text(Ui.ToRect(L.Name), tier.Name, 20, Color.Lerp(c, Color.white, 0.25f), FontStyle.Bold, TextAnchor.MiddleCenter, false, true);
            Ui.Text(Ui.ToRect(L.Next), next != null ? Loc.F("arena.next", "{n} to {tier}", ("n", next.Min - A.points), ("tier", next.Name)) : Loc.F("arena.top", "Best {n}", ("n", A.best)), 12, Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.MiddleCenter);
            // The day's fights as swords, spent ones dark.
            var t = Ui.ToRect(L.Tries); float x = t.center.x - Trials.ArenaTries * MenuLayout.ArenaTryW / 2;
            for (int i = 0; i < Trials.ArenaTries; i++)
            {
                var at = new Vector2(x + (i + 0.5f) * MenuLayout.ArenaTryW, t.center.y); bool left = i < tries;
                if (left) Motion.Glow(at, 26, Palette.Gold, 0.35f);
                Icons.Draw(new Rect(at.x - 8, at.y - 8, 16, 16), Icon.Sword, left ? Palette.Gold : Palette.Line);
            }
            var w = Ui.ToRect(L.Goal); var g = Ui.ToRect(L.Reward);
            Ui.Text(Ui.ToRect(L.Week), Loc.F("arena.week", "This week {w} won, {l} lost", ("w", A.wins), ("l", A.losses)), 12, Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(A.pendingTier))   // last week's reward waits: the one lit button
            {
                Ui.Text(w, Loc.F("arena.lastweek", "Last week: {tier}", ("tier", A.pendingTier)), 12, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
                if (Ui.Button(new Rect(g.x + 12, g.y, g.width - 24, g.height - 3), Loc.T("arena.claim", "Claim"), Ui.Kind.Primary, 14)) { var rw = G.ClaimArenaWeekly(); Save(); if (rw != null) { Sound.I?.Play(UiAudio.RewardL); Toast(Loc.F("arena.claimed", "Weekly reward: {reward}", ("reward", rw))); } }
                return;
            }
            Ui.Text(w, Loc.T("arena.monday", "Monday's reward"), 12, Palette.Gold, FontStyle.Normal, TextAnchor.MiddleCenter);
            DrawRewardParts(new Rect(g.x + 8, g.y + 2, g.width - 16, Mathf.Min(24, g.height)), tier.Week, 14, Palette.Text);
        }
        static Color TierColor(int i) => i switch { 0 => Palette.Hex("#c9824a"), 1 => Palette.Hex("#c3ccd8"), 2 => Palette.Gold, 3 => Palette.Hex("#8fd8e0"), _ => Palette.Rarity(Rarity.Mythical) };

        // One rival: their strongest hero's painting, how hard they are, the team's faces, what a win is worth.
        bool RivalBanner(Rect tap, Rival rv, int i, bool open)
        {
            var r = Motion.Sink(tap);
            var lead = rv.Ids.OrderByDescending(id => Hero(id).Rarity).First(); var hero = Hero(lead); var hard = i == 0 ? Palette.Good : i == 1 ? Palette.Gold : Palette.Bad;
            Ui.Row(r, Color.Lerp(Palette.WellFocus, hard, 0.15f), open ? hard : Palette.Bronze);
            var inner = Ui.CardInner(r); var pic = new Rect(inner.x + 1, inner.y + 1, inner.width - 2, inner.height - 2); var art = Portraits.Get(lead);
            var alive = open ? LivingArt.Of(LivingArtRules.Portrait, art, Ui.CardInner(tap), 0.5f, 0.32f, 0.96f, Palette.Element(hero.Element)) : null;
            if (alive != null) GUI.DrawTexture(pic, alive, ScaleMode.StretchToFill, false);
            else Ui.Picture(pic, art, 0.5f, 0.32f, 0.96f, open ? (Color?)null : new Color(0.32f, 0.32f, 0.38f, 1f));
            bool two = !Ui.FitsLine(rv.Name, pic.width - 12, 12, true); float nameH = two ? 40 : 24;   // a narrow banner: the name takes two lines
            Ui.Shade(new Rect(pic.x, pic.y, pic.width, 50 + nameH), 0.96f, true);
            Ui.Shade(new Rect(pic.x, pic.yMax - pic.height * 0.62f, pic.width, pic.height * 0.62f), 0.97f);
            Ui.Text(new Rect(pic.x + 6, pic.y + 5, pic.width - 12, nameH), rv.Name, two ? 14 : Ui.FitSize(rv.Name, pic.width - 16, 16, 12, true), Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter, two, true);
            Ui.TextOnArt(new Rect(pic.x + 6, pic.y + 5 + nameH, pic.width - 12, 20), rv.Label, 13, hard, FontStyle.Bold, TextAnchor.MiddleCenter);
            // The team at its foot, leader included, so nobody has to guess who fights.
            int n = rv.Ids.Count, row = pic.width < 160 && n > 3 ? 2 : n;   // a narrow banner: two by two
            float d = Mathf.Min(44, (pic.width - 16) / row - 7), step = d + 7;
            for (int k = 0; k < n; k++)
            {
                var t = Hero(rv.Ids[k]); var f = new Rect(pic.center.x + (k % row - (row - 1) / 2f) * step - d / 2, pic.yMax - d - 56 - ((n - 1) / row - k / row) * step, d, d); var ring = Palette.Rarity(t.Rarity);
                Ui.Dot(new Rect(f.x - 2, f.y - 2, d + 4, d + 4), ring); Ui.Dot(f, Palette.Bg);
                if (!Portraits.Round(f, t.Id, open ? 1 : 0.4f)) Icons.Draw(new Rect(f.x + d * 0.25f, f.y + d * 0.25f, d * 0.5f, d * 0.5f), Icons.ForElement(t.Element), Palette.Element(t.Element));
                Ui.ElementBadge(new Rect(f.x - 4, f.yMax - 13, 16, 16), t.Element);
            }
            Ui.Text(new Rect(pic.x + 6, pic.yMax - 48, pic.width - 12, 20), Loc.F("arena.power.rival", "Power {n}", ("n", Ui.Fmt(rv.Power))) + "  " + Ui.ColorTag(Loc.F("arena.level", "Lv {n}", ("n", rv.Level)), Palette.Hex("#c9bda6")), 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            string stake = open ? Loc.F("arena.stake", "Win {gain}  ·  Lose {loss}", ("gain", Ui.ColorTag("+" + rv.Gain, Palette.Good)), ("loss", Ui.ColorTag(Trials.ArenaLoss.ToString().TrimStart('-'), Palette.Bad))) : Loc.T("arena.none", "No fights left today");
            Ui.Text(new Rect(pic.x + 6, pic.yMax - 27, pic.width - 12, 20), stake, 13, open ? Palette.Text : Ui.DisabledText, FontStyle.Bold, TextAnchor.MiddleCenter);
            if (!Ui.Button(tap, "", Ui.Kind.Ghost)) return false;
            if (!open) Toast(Loc.T("arena.none", "No fights left today"));
            return open;
        }
    }
}
