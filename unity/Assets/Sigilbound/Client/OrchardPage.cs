using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The Ember Orchard on a wide screen (rects: Core/MenuLayout.OrchardPage). One great burning tree fills the page; its ten fruits are the
    // ten stages of the grove named above it, the boss at the crown. Ashmira's painting stands beside it, a hundred seeds round its frame, and
    // she steps out of the dark as they light up. The picked stage is told before the roots. It was ten rows of boxes to scroll through.
    public sealed partial class App
    {
        int _orchardPick = -1;   // the stage being read about; -1: the next one
        int _orchardSeen = -1; (int k, float t0) _orchardLit = (-1, -9);   // the stage just won: its fruit splits and the seed flies to Ashmira's frame
        const float OrchardLitSecs = 1.5f, OrchardSplit = 0.45f;
        static readonly Color OrchardDark = new Color(0.032f, 0.020f, 0.043f), OrchardGold = new Color(1f, 0.74f, 0.36f);   // the first: the colour the tree's picture fades to

        void DrawOrchardWide(Rect area)
        {
            const int per = Game.OrchardBossEvery, groves = Game.OrchardStages / per;
            var o = G.Orchard; int next = Mathf.Min(o.cleared, Game.OrchardStages - 1), now = OrchardLayout.CurrentGrove(o.cleared);
            if (Time.frameCount - _orchardDrawnAt > 2) _groveOpen = _orchardPick = -1;   // always opens at the next stage
            _orchardDrawnAt = Time.frameCount;
            if (_orchardSeen >= 0 && o.cleared == _orchardSeen + 1) { _orchardLit = (_orchardSeen, Motion.Now + 0.35f); if (_orchardLit.k / per < groves) _groveOpen = _orchardLit.k / per; Sound.I?.Play(UiAudio.RewardS); }
            _orchardSeen = o.cleared; float lit = Access.ReduceMotion || _orchardLit.k < 0 ? 9 : Motion.Now - _orchardLit.t0;
            int grove = _groveOpen >= 0 && _groveOpen < groves ? _groveOpen : now, first = grove * per;
            int pick = _orchardPick >= first && _orchardPick < first + per ? _orchardPick : Mathf.Clamp(next, first, first + per - 1);
            var L = MenuLayout.OrchardPage(Ui.ToBox(area), Mathf.Max(44, Ui.Tap));

            var full = new Rect(Ui.Left, area.y, Ui.FullW, area.height); var tree = Ui.ToRect(L.Tree); var art = Skin.Tex("mode_orchard");
            GUI.color = new Color(OrchardDark.r, OrchardDark.g, OrchardDark.b, 0.97f); GUI.DrawTexture(full, Texture2D.whiteTexture); GUI.color = Color.white; if (art != null) Ui.Picture(tree, art, 0.5f, 0.5f);
            OrchardEmbers(tree);

            if (Ui.ScreenHeader(Ui.ToRect(L.Header), FirstFit(L.Header.W - 120, 16, "The Ember Orchard", "Ember Orchard", "Orchard"))) { GoBack(); return; }
            if (RoadArrow(Ui.ToRect(L.Info), Icon.Info)) OrchardRules();
            OrchardGrove(L, grove, now, groves, o.cleared);
            for (int i = 0; i < per; i++) OrchardFruit(Ui.ToRect(L.Seeds[i]), first + i, next, pick, first + i == _orchardLit.k ? lit : 9);
            OrchardWarden(Ui.ToRect(L.Poster), Ui.ToRect(L.Count), o, lit);
            if (lit > OrchardSplit && lit < OrchardLitSecs && _orchardLit.k / per == grove) OrchardFlight(Ui.ToRect(L.Seeds[_orchardLit.k % per]).center, OrchardRingAt(OrchardFrame(Ui.ToRect(L.Poster)), Mathf.Clamp(o.seeds - 1, 0, Game.SeedsToBuild - 1)), (lit - OrchardSplit) / (OrchardLitSecs - OrchardSplit));
            OrchardStage(L, pick, grove);
        }

        // Sparks climbing out of the crown, slow and few.
        static void OrchardEmbers(Rect t)
        {
            if (Access.ReduceMotion || Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < 26; i++)
            {
                float a = i * 0.618034f % 1, b = i * 0.754878f % 1, life = (Motion.Now * (0.045f + 0.04f * b) + a) % 1, x = t.x + t.width * (0.12f + 0.76f * b + 0.02f * Mathf.Sin(Motion.Now * 0.8f + i));
                float y = t.y + t.height * (0.66f - 0.62f * life), k = Mathf.Sin(life * Mathf.PI); Motion.Glow(new Vector2(x, y), 5 + 5 * a, OrchardGold, 0.9f * k);
            }
        }

        // The freed seed on its way, with a tail of sparks behind it.
        static void OrchardFlight(Vector2 a, Vector2 b, float t)
        {
            for (int i = 0; i < 14; i++)
            {
                float u = Mathf.Clamp01(t - i * 0.022f), e = u * u * (3 - 2 * u); var p = Vector2.Lerp(a, b, e) - new Vector2(0, Mathf.Sin(e * Mathf.PI) * 70);
                Motion.Glow(p, i == 0 ? 46 : 26 - i * 1.4f, i < 3 ? Palette.Hex("#ffe7b0") : OrchardGold, (1 - i / 14f) * (t < 1 ? 1 : 0));
            }
        }

        // The grove's name over the crown, an arrow to either side, and a light for each of the ten.
        void OrchardGrove(MenuLayout.OrchardRects L, int grove, int now, int groves, int cleared)
        {
            var g = Ui.ToRect(L.Grove); string name = Loc.F("orchard.grove", "Grove {n} \u00b7 {name}", ("n", grove + 1), ("name", Game.GroveNames[grove]));
            Ui.TextOnArt(new Rect(g.x, g.y, g.width, g.height - 14), FirstFit(g.width - 8, 17, name, Game.GroveNames[grove]), 17, OrchardGold, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            float s = Mathf.Min(16, g.width / groves);
            for (int i = 0; i < groves; i++)
            {
                var c = new Vector2(g.center.x + (i - (groves - 1) / 2f) * s, g.yMax - 5); bool on = i == grove, done = cleared >= (i + 1) * Game.OrchardBossEvery; float d = on ? 8 : 5;
                if (on || i == now) Motion.Glow(c, on ? 24 : 16, OrchardEmber, 0.7f);
                Ui.Dot(new Rect(c.x - d / 2, c.y - d / 2, d, d), on ? OrchardGold : done ? Palette.Hex("#d98a3c") : i == now ? OrchardEmber : new Color(0.6f, 0.5f, 0.5f, 0.4f));
            }
            if (RenownPager(Ui.ToRect(L.Prev), Icon.Back, grove > 0)) { _groveOpen = grove - 1; _orchardPick = -1; }
            if (RenownPager(Ui.ToRect(L.Next), Icon.Next, grove < groves - 1)) { _groveOpen = grove + 1; _orchardPick = -1; }
        }

        // One fruit: dark while closed, burning when it is next, and split open to its seed once won.
        void OrchardFruit(Rect r, int k, int next, int pick, float lit)
        {
            bool done = k < G.Orchard.cleared && lit > OrchardSplit, can = G.OrchardStageOpen(k), up = can && !done, boss = Game.IsOrchardBoss(k), on = k == pick; float d = r.width, pulse = Access.ReduceMotion ? 0.6f : 0.5f + 0.5f * Mathf.Sin(Motion.Now * 2.4f);
            // The picture's three fruits (Tools~/scenery/orchard_fruit.py): a closed husk, a ripe one, and one split open to its seeds.
            Motion.Glow(r.center, d * 1.8f, Color.black, 0.7f); if (on) Motion.Glow(r.center, d * 2.3f, OrchardGold, 0.6f);
            if (up) Motion.Shine(r.center, d * (2.6f + 0.25f * pulse), Motion.Now, OrchardGold, 1); else if (done) Motion.Glow(r.center, d * 1.7f, OrchardEmber, 0.5f);
            var art = Skin.Tex("orchard_fruit"); int s = up ? 1 : done ? 2 : 0; float z = d * (up ? 1.16f + 0.05f * pulse : on ? 1.12f : 1.04f);
            if (art != null && Event.current.type == EventType.Repaint) { var was = GUI.color; GUI.color = can ? Color.white : new Color(0.8f, 0.76f, 0.78f, 1); GUI.DrawTextureWithTexCoords(new Rect(r.center.x - z / 2, r.center.y - z / 2, z, z), art, new Rect(s / 3f, 0, 1 / 3f, 1)); GUI.color = was; }
            if (lit > OrchardSplit - 0.25f && lit < OrchardSplit + 0.5f) { float f = 1 - Mathf.Abs(lit - OrchardSplit) / 0.5f; Motion.Shine(r.center, d * (2.4f + 1.6f * f), Motion.Now, Color.white, f); }   // it splits open
            // Its number hangs on a small plate at the foot of the fruit.
            var col = on ? Palette.Hex("#ffe7b0") : can ? Color.white : Palette.Hex("#c9b6ae"); float bw = boss ? 48 : done ? 42 : 30; var b = new Rect(r.center.x - bw / 2, r.yMax - 12, bw, 19);
            Ui.Round(b, new Color(0.045f, 0.025f, 0.045f, 0.94f), on ? Palette.TrimHi : done ? Palette.Hex("#c9863f") : new Color(0.55f, 0.38f, 0.34f, 0.85f), 9);
            float mark = boss || done ? 13 : 0; if (mark > 0) Icons.Draw(new Rect(b.x + 6, b.center.y - mark / 2, mark, mark), done ? Icon.Check : Icon.Skull, done ? Palette.Good : col);
            Ui.Text(new Rect(b.x + (mark > 0 ? mark + 5 : 0), b.y, b.width - (mark > 0 ? mark + 7 : 0), b.height), (k + 1).ToString(), 13, col, FontStyle.Bold, TextAnchor.MiddleCenter);
            float tap = Mathf.Max(d, Mathf.Max(44, Ui.Tap)); if (Ui.Button(new Rect(r.center.x - tap / 2, r.center.y - tap / 2, tap, tap), "", Ui.Kind.Ghost)) { _orchardPick = k; Sound.I?.Play(UiAudio.Tap); }
        }

        // Ashmira, brighter with every seed; the seeds themselves are a hundred points round her frame.
        void OrchardWarden(Rect c, Rect count, OrchardSave o, float lit)
        {
            var me = Hero(Game.MythicalId); bool here = o.built || G.OwnsMythical; int seeds = here ? Game.SeedsToBuild : Mathf.Min(o.seeds, Game.SeedsToBuild); float have = seeds / (float)Game.SeedsToBuild, breath = Access.ReduceMotion ? 0 : Mathf.Sin(Motion.Now * 0.5f);
            Motion.Glow(c.center, c.height * 1.75f, OrchardEmber, 0.25f + 0.4f * have); Ui.Row(c, Palette.Panel2, Palette.Rarity(Rarity.Mythical));
            var i = Ui.CardInner(c); var pic = new Rect(i.x + 1, i.y + 1, i.width - 2, i.height - 2); var art = Portraits.Get(me.Id); float light = Mathf.Lerp(0.5f, 1, have);
            if (art != null) Ui.Picture(pic, art, 0.5f, 0.44f + 0.008f * breath, 0.94f - 0.018f * breath, new Color(light, light, light, 1)); else Ui.ElementBadge(new Rect(pic.center.x - 24, pic.center.y - 40, 48, 48), me.Element);
            Ui.Shade(new Rect(pic.x, pic.yMax - 62, pic.width, 62), 0.96f);
            Ui.Text(new Rect(pic.x + 4, pic.yMax - 40, pic.width - 8, 22), me.ShortName, 17, OrchardEmber, FontStyle.Bold, TextAnchor.MiddleCenter, false, true); Ui.Text(new Rect(pic.x + 4, pic.yMax - 20, pic.width - 8, 16), Loc.T("orchard.warden", "Lost warden"), 11, Palette.Hex("#d6c7a6"), FontStyle.Normal, TextAnchor.MiddleCenter);
            OrchardRing(OrchardFrame(c), lit < OrchardLitSecs ? Mathf.Max(0, seeds - 1) : seeds, lit - OrchardLitSecs);

            if (G.CanBuildMythical) { Motion.Shine(count.center, count.width * 1.1f, Motion.Now, OrchardGold, 0.7f); float h = Mathf.Max(48, Ui.Tap); if (Ui.Button(new Rect(count.x + 6, count.center.y - h / 2, count.width - 12, h), FirstFit(count.width - 44, 15, Loc.T("orchard.awaken", "Awaken Ashmira"), Loc.T("orchard.awaken.short", "Awaken her")), Ui.Kind.Primary, 15)) AwakenMythical(); return; }
            if (here) { Ui.TextOnArt(new Rect(count.x, count.y + 6, count.width, 22), Loc.F("orchard.joined", "{hero} has joined you", ("hero", me.ShortName)), 14, Palette.Good, FontStyle.Bold); Ui.TextOnArt(new Rect(count.x, count.y + 28, count.width, 18), Loc.F("orchard.stages", "{n} of {of} stages", ("n", o.cleared), ("of", Game.OrchardStages)), 12, Palette.Hex("#d6c7a6")); return; }
            Ui.TextOnArt(new Rect(count.x, count.y + 6, count.width, 26), Loc.F("orchard.seeds", "{n} of {of} seeds", ("n", o.seeds), ("of", Game.SeedsToBuild)), 18, OrchardGold, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            Ui.TextOnArt(new Rect(count.x, count.y + 32, count.width, 18), Loc.F("orchard.more", "{n} more awaken her", ("n", Game.SeedsToBuild - o.seeds)), 12, Palette.Hex("#d6c7a6"));
        }
        static Rect OrchardFrame(Rect c) => new Rect(c.x - 5, c.y - 5, c.width + 10, c.height + 10);
        // Where the seed i sits on the frame: clockwise from the middle of the top edge.
        static Vector2 OrchardRingAt(Rect r, int i)
        {
            float round = 2 * (r.width + r.height), d = ((i + 0.5f) * round / Game.SeedsToBuild + r.width / 2) % round;
            if (d < r.width) return new Vector2(r.x + d, r.y); d -= r.width; if (d < r.height) return new Vector2(r.xMax, r.y + d); d -= r.height;
            return d < r.width ? new Vector2(r.xMax - d, r.yMax) : new Vector2(r.x, r.yMax - (d - r.width));
        }
        static void OrchardRing(Rect r, int lit, float since)
        {
            if (Event.current.type != EventType.Repaint) return;
            int n = Game.SeedsToBuild; if (since >= 0 && since < 0.7f && lit > 0) Motion.Shine(OrchardRingAt(r, lit - 1), 90, Motion.Now, OrchardGold, 1 - since / 0.7f);   // the newest seed arrives
            float run = Access.ReduceMotion ? -9 : Motion.Now * 14 % n;
            for (int i = 0; i < n; i++)
            {
                var p = OrchardRingAt(r, i); bool on = i < lit; float near = Mathf.Clamp01(1 - Mathf.Abs(run - i) / 5), d = on ? 3.6f : 2.6f;
                if (on) Motion.Glow(p, 11 + 8 * near, OrchardGold, 0.5f + 0.5f * near);
                Ui.Dot(new Rect(p.x - d / 2, p.y - d / 2, d, d), on ? Palette.Hex("#ffd981") : new Color(0.62f, 0.42f, 0.4f, 0.45f));
            }
        }

        // The picked stage before the roots: who waits there, what a win brings, the grove's story, and the fight.
        void OrchardStage(MenuLayout.OrchardRects L, int k, int grove)
        {
            var p = Ui.ToRect(L.Plate); var w = Ui.ToRect(L.Words); bool done = k < G.Orchard.cleared, can = G.OrchardStageOpen(k), boss = Game.IsOrchardBoss(k); int lv = Game.OrchardLevel(k);
            Ui.Round(p, new Color(0.045f, 0.025f, 0.045f, 0.86f), new Color(0.75f, 0.45f, 0.28f, 0.55f), 14);
            string title = boss ? Loc.F("orchard.boss", "Stage {n} \u00b7 Boss \u00b7 Lv {lv}", ("n", k + 1), ("lv", lv + 2)) : Loc.F("orchard.stage", "Stage {n} \u00b7 Lv {lv}", ("n", k + 1), ("lv", lv));
            var best = done ? G.BestOf(BestTimes.Orchard(k)) : null; float tw = (float)Ui.MeasureText(title, 15) + 6; Ui.Text(new Rect(w.x, w.y, w.width, 20), title, 15, OrchardGold, FontStyle.Bold);
            var rw = Game.OrchardRewards(k, !done); string wins = done ? (best != null ? Loc.F("orchard.best", "Best {time}", ("time", BestTimes.Clock(best.Seconds))) : Loc.T("orchard.won", "Won"))
                : Loc.F("orchard.first", "1 seed, {stars}\u2605 gear, {gold} gold", ("stars", Game.OrchardFirstGear(k)), ("gold", Ui.Fmt(rw.Gold)));
            Ui.Text(new Rect(w.x + tw, w.y, w.width - tw, 20), wins, Ui.FitSize(wins, w.width - tw, 13, 11), done ? Palette.Hex("#d6c7a6") : Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            string lore = Game.GroveLore[grove]; var rest = new Rect(w.x, w.y + 21, w.width, w.height - 21); Ui.Text(rest, lore, TextH(lore, 12, w.width) <= rest.height ? 12 : 11, Palette.Hex("#d6c7a6"), FontStyle.Italic, TextAnchor.MiddleLeft, true);
            var go = Ui.ToRect(L.Go);
            if (!can) { Ui.StatePlate(go, Loc.F("orchard.closed", "Win {n} first", ("n", k)), false); return; }
            if (Ui.Button(go, done ? Loc.T("orchard.again", "Fight again") : Loc.T("orchard.fight", "Fight"), done ? Ui.Kind.Secondary : Ui.Kind.Primary, done ? 15 : 18)) Battle.Begin(BattleSpec.ForOrchard(k));
        }

        void OrchardRules() => InfoModal(Loc.T("orchard.title", "The Ember Orchard"), 250, b =>
        {
            float tap = Mathf.Max(44, Ui.Tap); string more = Loc.T("orchard.rules", "Stages are won in order, and every tenth is a boss. The first win on a stage gives a Seed and gear; winning again still gives gold and XP.");
            Ui.Text(new Rect(b.x, b.y, b.width, b.height - tap - 8), Game.OrchardIntroText + "\n\n" + more, 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            if (ModalFooter(b, Loc.T("common.close", "Close"))) CloseModal();
        });
    }
}
