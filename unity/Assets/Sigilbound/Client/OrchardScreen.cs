// The Ember Orchard screen (owner decision 2026-12-02, docs/sigilbound/design/MYTHICAL.md): the secret part of the map that
// opens after 14-6. 100 stages in ten groves of ten; each first win gives a Mythical Seed, and 100 Seeds awaken Ashmira
// Emberseed, the first Mythical hero ("MYTHICAL!" fanfare in ember crimson). Rules in Core/Orchard.cs.
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        int _groveOpen = -1; int _orchardDrawnAt = -10;
        public const string OrchardTip = "orchard";   // the "a secret path opens" pop-up, shown once (modes.tips)
        static readonly Color OrchardEmber = new Color(1f, 0.231f, 0.361f);   // #ff3b5c, the Mythical frame colour

        // The campaign's way in: a card under the switches (portrait) or on the map (landscape). Shown only once 14-6 is won,
        // so the Orchard stays a secret until then. Returns the y below it.
        float OrchardEntry(float y)
        {
            if (!G.OrchardOpen) return y;
            float tap = Mathf.Max(48, Ui.Tap);
            var r = Row(ref y, tap + 22);
            OrchardEntryCard(r);
            return y;
        }
        void OrchardEntryCard(Rect r)
        {
            Ui.Row(r, new Color(0.16f, 0.05f, 0.07f, 0.96f), OrchardEmber);
            var o = G.Orchard;
            string sub = o.built ? $"{Hero(Game.MythicalId).ShortName} has joined you · {o.cleared}/{Game.OrchardStages} stages"
                : G.CanBuildMythical ? "100 Mythical Seeds: awaken her!" : $"Secret path · {o.seeds}/{Game.SeedsToBuild} Mythical Seeds";
            // Inside the painted band (UI_STYLE_GUIDE 3): the text sits in the card's inner rect (Ui.CardInner, the red rim), not at
            // fixed offsets from its edge. Fixed offsets put the title over the band's top edge at every size (runs 48927962900,
            // 48934372537). Three shapes: the tablet's low card in the switch row (one line, title and the count); the card in a
            // narrow column beside the painting (16:9 phone and desktop: the title and line wrap); and the usual two lines.
            var inner = Ui.CardInner(r);
            float x = inner.x + 8, w = inner.width - 16;
            const string title = "✦ The Ember Orchard";
            if (inner.height < 30)
            {
                string brief = o.built ? $"{o.cleared}/{Game.OrchardStages} stages" : G.CanBuildMythical ? "Awaken her!" : $"{o.seeds}/{Game.SeedsToBuild} Seeds";
                // Measured, never overlapped (the tablet's 250-unit card drew the title into "0/100 Seeds": run 49143386622):
                // a shorter title first, then the count alone; the type stays at 12 (the standard's floor).
                string head = title;
                float Wd(string s, FontStyle f) => Ui.Label(12, null, f).CalcSize(new GUIContent(s)).x;
                if (Wd(head, FontStyle.Bold) + 10 + Wd(brief, FontStyle.Normal) > w) head = "✦ Ember Orchard";
                if (Wd(head, FontStyle.Bold) + 10 + Wd(brief, FontStyle.Normal) > w && !o.built && !G.CanBuildMythical) brief = $"{o.seeds}/{Game.SeedsToBuild}";
                Ui.Text(new Rect(x, inner.y, w, inner.height), head, 12, OrchardEmber, FontStyle.Bold, TextAnchor.MiddleLeft);
                Ui.Text(new Rect(x, inner.y, w, inner.height), brief, 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleRight);
            }
            else
            {
                int ts = inner.height >= 40 && w >= 200 ? 16 : 14;
                var st = new GUIStyle(Ui.Label(ts, null, FontStyle.Bold)) { wordWrap = true };
                // The 16:9 column's card wrapped a word or two per line ("The / Ember / Orchard", run 49143386622; then
                // "Ember / Orchard" and "Secret path · / 0/100 Seeds", run 49153086943). There nothing wraps: each line is
                // measured whole (the title shortens, then drops to 12, the standard's floor) and the block sits centred.
                if (st.CalcHeight(new GUIContent(title), w) > 2.5f * ts)
                {
                    float Wd(string s, int sz, FontStyle f) => Ui.Label(sz, null, f).CalcSize(new GUIContent(s)).x;
                    // CalcSize under-reads the slanted bold and the ✦ fallback glyph: "✦ Ember Orchard" measured as fitting
                    // still ran into the red rim on both 16:9 cards (run 49163848349). So each try keeps a margin, and the
                    // ✦ goes before the size drops below the floor; the shortest form is the last resort.
                    bool Fits(string s, int sz) => Wd(s, sz, FontStyle.Bold) * 1.12f + 8 <= w;
                    string head = "Orchard"; int hs = 12;
                    foreach (var (s, sz) in new[] { ("✦ Ember Orchard", ts), ("✦ Ember Orchard", 12), ("Ember Orchard", ts), ("Ember Orchard", 12), ("✦ Orchard", 12) })
                        if (Fits(s, sz)) { head = s; hs = sz; break; }
                    var lines = new System.Collections.Generic.List<string>();
                    if (o.built) { lines.Add($"{Hero(Game.MythicalId).ShortName} joined"); lines.Add($"{o.cleared}/{Game.OrchardStages} stages"); }
                    else if (G.CanBuildMythical) { lines.Add("100 Seeds:"); lines.Add("awaken her!"); }
                    else { lines.Add("Secret path"); lines.Add($"{o.seeds}/{Game.SeedsToBuild} Seeds"); }
                    float lh = 18, block = hs + 8 + lines.Count * lh, top = inner.y + Mathf.Max(0, (inner.height - block) / 2);
                    Ui.Text(new Rect(x, top, w, hs + 6), head, hs, OrchardEmber, FontStyle.Bold, TextAnchor.MiddleCenter);
                    for (int i = 0; i < lines.Count; i++)
                        Ui.Text(new Rect(inner.x, top + hs + 8 + i * lh, inner.width, lh), lines[i], 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
                    if (Ui.Button(r, "", Ui.Kind.Ghost)) Go(ScreenId.Orchard);
                    return;
                }
                string head2 = title;
                float th = Mathf.Min(inner.height - 16, st.CalcHeight(new GUIContent(head2), w));
                Ui.Text(new Rect(x, inner.y + 1, w, th), head2, ts, OrchardEmber, FontStyle.Bold, TextAnchor.UpperLeft, true);
                Ui.Text(new Rect(x, inner.y + 1 + th, w, inner.yMax - inner.y - 1 - th), sub, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            }
            if (Ui.Button(r, "", Ui.Kind.Ghost)) Go(ScreenId.Orchard);
        }

        // Once, the first time the campaign shows after 14-6 is won.
        void MaybeOrchardReveal()
        {
            if (!G.OrchardOpen || G.S.modes == null || G.S.modes.tips.Contains(OrchardTip) || App.NoSave) return;
            G.S.modes.tips.Add(OrchardTip); Save();
            Sound.I?.Play("epic", 1, 1, 0);
            OrchardRevealModal();
        }
        // The pop-up itself (ShotsMode captures it at every shape: the story text must fit).
        void OrchardRevealModal()
        {
            Modal("A secret path opens", 250, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 130), Game.OrchardRevealText, 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                float tp = Mathf.Max(44, Ui.Tap);
                int hit = Ui.ButtonRow(new Rect(b.x, b.yMax - tp, b.width, tp), new[] { ("Later", UiRole.Secondary, true), ("Enter ▶", UiRole.Primary, true) });
                if (hit == 0) CloseModal(); else if (hit == 1) { CloseModal(); Go(ScreenId.Orchard); }
            });
        }

        void DrawOrchard(Rect area)
        {
            const int groves = Game.OrchardStages / Game.OrchardBossEvery;
            var o = G.Orchard;
            float tap = Mathf.Max(48, Ui.Tap);
            int cur = OrchardLayout.CurrentGrove(o.cleared);   // the grove with the next stage
            int open = _groveOpen >= 0 ? _groveOpen : cur;
            // Wide: her card and the story on the left, the groves beside them.
            bool two = Ui.Landscape && Ui.W >= UiLayout.TwoColMin;
            float lw = two ? Mathf.Min(400, (Ui.W - Pad * 2) * 0.38f) : Ui.W - Pad * 2;
            float content = OrchardLayout.Content(tap, groves) - (two ? OrchardLayout.CardBottom(tap) - OrchardLayout.Top - tap : 0);
            // On opening (a screen not drawn in the last frames), scroll only as far as needed to show the current grove below the
            // Seeds card, never past the card: the title, its Back button and the card stay in view (QA B5 build 628; B7 build 631,
            // where scrolling to the grove's top hid all three). With 100 Seeds ready it doesn't scroll at all: Awaken stays in view.
            if (Time.frameCount - _orchardDrawnAt > 2 && _groveOpen < 0)
                _scroll.y = Ui.Landscape ? 0 : OrchardLayout.OpenScroll(tap, area.height, content, G.CanBuildMythical);   // landscape opens at the title (B7): the short view had scrolled it off
            _orchardDrawnAt = Time.frameCount;
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            if (Ui.ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), "The Ember Orchard")) GoBack();
            y += tap + 10;
            // QA B4: on a dark plate, not straight over the 3D scene.
            float y0 = y - 4;
            Ui.Round(new Rect(Pad, y - 4, lw, 64), new Color(0.07f, 0.05f, 0.09f, 0.9f), null, 10);
            Ui.Text(new Rect(Pad + 10, y, lw - 20, 56), Game.OrchardIntroText, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            y += 70;

            // Seeds and the awakening.
            if (two) Column(Pad, lw);
            var card = Row(ref y, 92 + tap);   // OrchardLayout.CardBottom
            Ui.Row(card, new Color(0.14f, 0.05f, 0.07f, 0.96f), OrchardEmber);   // the shared painted card, ember rim (UI_STYLE_GUIDE 1, 3)
            var me = Hero(Game.MythicalId);
            if (Portraits.Get(me.Id) != null) Portraits.Card(new Rect(card.x + 12, card.y + 12, 64, 86), me.Id, OrchardEmber);
            float tx = card.x + 86, tw = card.width - 96;
            Ui.Text(new Rect(tx, card.y + 10, tw, 22), $"{Ui.ColorTag("MYTHICAL", OrchardEmber)} · {me.Name}", 14, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(tx, card.y + 30, tw, 18), $"{Game.SeedName(2)}: {Ui.ColorTag($"{o.seeds}/{Game.SeedsToBuild}", Palette.Gold)} · stages {o.cleared}/{Game.OrchardStages}", 12, Palette.Text);
            Ui.Bar(new Rect(tx, card.y + 52, tw - 8, 8), Mathf.Clamp01(o.seeds / (float)Game.SeedsToBuild), OrchardEmber);
            var btn = new Rect(tx, card.yMax - tap - 12, tw - 4, tap);   // QA B2: beside the portrait, never over it
            if (o.built || G.OwnsMythical) Ui.Text(btn, $"{me.ShortName} has joined you. The Orchard stays open for gold and XP.", 12, Palette.Good, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            else if (Ui.Button(btn, G.CanBuildMythical ? "Awaken Ashmira" : $"{Game.SeedsToBuild - o.seeds} more Seeds to awaken her", Ui.Kind.Primary, 14, G.CanBuildMythical)) AwakenMythical();

            if (two) { Column(Pad + lw + 14, Ui.W - Pad * 2 - lw - 14); y = y0; }
            // Ten groves of ten stages; every tenth is a boss. The current grove is drawn first, straight under the Seeds card
            // (QA B5/B7: no scrolling past the card to reach it), then the others in order.
            foreach (int gi in OrchardLayout.GroveOrder(cur, groves))
            {
                int first = gi * Game.OrchardBossEvery;
                bool locked = first > o.cleared;
                bool isOpen = open == gi && !locked;
                var r = Row(ref y, isOpen ? OrchardLayout.OpenGroveH(tap) : 60);
                Ui.Row(r, ChapterCard(Color.Lerp(Palette.Hex("#3a0f14"), Palette.Panel, 0.4f), locked), Palette.Hex("#8a2a34"));
                int done = Mathf.Clamp(o.cleared - first, 0, Game.OrchardBossEvery);
                // The grove's name on its card; "next stage" moved to the second line so a long name still fits a phone.
                Ui.Text(new Rect(r.x + 14, r.y + 8, r.width - 70, 24), $"Grove {gi + 1} · {Game.GroveNames[gi]}", 16, locked ? Palette.Dim : Palette.Text, FontStyle.Bold);
                string next = gi == cur && o.cleared < Game.OrchardStages ? "Next stage · " : "";
                Ui.Text(new Rect(r.x + 14, r.y + 32, r.width - 70, 20), $"{next}Flame · Lv {Game.OrchardLevel(first)}–{Game.OrchardLevel(first + 9) + 2} · {done}/{Game.OrchardBossEvery}", 12, Palette.Dim);
                // Drawn plus and minus (the dash was drawn as a stray mark in the corner).
                if (locked) Ui.Text(new Rect(r.xMax - 74, r.y + 10, 58, 40), "Locked", 13, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleRight);
                else Icons.Draw(new Rect(r.xMax - 34, r.y + 22, 16, 16), isOpen ? Icon.Minus : Icon.Plus, Palette.Hex("#d6c7a6"));
                if (!locked && Ui.Button(new Rect(r.x, r.y, r.width, 60), "", Ui.Kind.Ghost)) _groveOpen = isOpen ? 99 : gi;
                if (!isOpen) continue;
                Ui.Text(new Rect(r.x + 14, r.y + 58, r.width - 28, OrchardLayout.LoreH - 6), Game.GroveLore[gi], 11, Palette.Hex("#e8d8c0"), FontStyle.Italic, TextAnchor.UpperLeft, true);
                float sw = (r.width - 28 - 4 * 6) / 5f;
                for (int s = 0; s < Game.OrchardBossEvery; s++)
                {
                    int k = first + s;
                    var b = new Rect(r.x + 14 + (s % 5) * (sw + 6), r.y + 62 + OrchardLayout.LoreH + (s / 5) * (tap + OrchardLayout.TileGap), sw, tap);
                    bool can = G.OrchardStageOpen(k);
                    var kind = k < o.cleared ? Ui.Kind.Secondary : can ? Ui.Kind.Primary : Ui.Kind.Chip;
                    if (Ui.Button(b, Game.IsOrchardBoss(k) ? "Boss" : (k + 1).ToString(), kind, 13, can)) Battle.Begin(BattleSpec.ForOrchard(k));
                    // A cleared stage's best time on its own line under the tile (it sat on the tile's painted frame: stage 12 gate).
                    var best = k < o.cleared ? G.BestOf(BestTimes.Orchard(k)) : null;
                    if (best != null) Ui.Text(new Rect(b.x, b.yMax + 1, b.width, OrchardLayout.TileGap - 2), BestTimes.Clock(best.Seconds), 11, Palette.Hex("#d8ccb6"), FontStyle.Bold, TextAnchor.MiddleCenter);
                }
            }
            if (two) Column(0, 0);
            Scroller.End();
            if (two && content > area.height + 1) ScrollFade(area, _scroll.y, content);
        }

        // 100 Seeds: she joins at 5 stars, with the Mythical fanfare (MYTHICAL.md: "MYTHICAL!" in crimson).
        void AwakenMythical()
        {
            var h = G.BuildMythical();
            if (h == null) return;
            Save();
            Sound.I?.Reveal(Rarity.Mythical);   // the Mythical fanfare (Core/RevealAudio)
            Vfx.I.Burst(new Vector3(0, 1.2f, 0.6f), OrchardEmber, true);
            Vfx.I.Shake(0.25f);
            // The portrait card shrinks to fit short screens (stage 17 smoke: on landscape phones the 506-high pop-up ran off the
            // bottom and hid its buttons; Modal doesn't clamp to the screen). Below 120 high the card is left out.
            const float baseH = 120 + 26 + 60 + 50;
            float ch = Portraits.Get(h.id) != null ? Mathf.Min(240, Ui.Safe.height - 40 - baseH - 10) : 0;
            bool card = ch >= 120;
            Modal(Ui.ColorTag(MythicalTitle, OrchardEmber), baseH + (card ? ch + 10 : 0), b =>
            {
                float top = 0;
                if (card) { float cw = ch * 0.75f; Portraits.Card(new Rect(b.center.x - cw / 2, b.y, cw, ch), h.id, Palette.Rarity(Rarity.Mythical)); top = ch + 10; }
                var t = Hero(h.id);
                Ui.Text(new Rect(b.x, b.y + top, b.width, 24), $"{Ui.ColorTag(Ui.Stars(h.stars), Palette.Gold)}  {Ui.ColorTag(t.Name, Palette.RarityName(t.Rarity))}  {Ui.ColorTag(t.Element.ToString(), Palette.Element(t.Element))}", 14, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(b.x, b.y + top + 26, b.width, 40), SkillText.Forms(t), 11, Palette.Dim, FontStyle.Normal, TextAnchor.UpperCenter, true);
                Ui.Text(new Rect(b.x, b.y + top + 70, b.width, 46), Game.AwakenText, 12, Palette.Text, FontStyle.Italic, TextAnchor.UpperCenter, true);
                float tp = Mathf.Max(44, Ui.Tap);
                int hit = Ui.ButtonRow(new Rect(b.x, b.yMax - tp, b.width, tp), new[] { ("OK", UiRole.Secondary, true), ("See her ▶", UiRole.Primary, true) });
                if (hit == 0) CloseModal(); else if (hit == 1) { CloseModal(); _heroUid = h.uid; Go(ScreenId.Hero); }
            });
        }
        public const string MythicalTitle = "MYTHICAL!";
    }
}
