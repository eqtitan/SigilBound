// Game modes hub (docs/sigilbound/PLAN.md step 7): big code-drawn cards for every way to fight,
// each with its live status. Landscape: one row across the full width. Portrait: two columns.
// All art is drawn in code (gradients, a rune ring, Icons.cs shapes); nothing is copied.
using System;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        struct ModeCard
        {
            public string Title, Status, Locked;
            public Icon Icon; public Color Tint; public bool Open;
            public Action Go;
            public Texture2D Art; public float Cx, Cy, Share;   // the card's picture and the part of it that shows (Ui.Picture)
            public string Lives; public Color Mote;     // how the picture moves (LivingArt; null: it doesn't), and the colour of a portrait's motes
        }

        // The picture on a mode's card: its own square painting (subject in the middle 45% of the width, a little above the centre,
        // so every card shape from tall phone to wide tablet keeps it); Events shows the hero of the running Hunt.
        ModeCard Painted(ModeCard c, string skin) { c.Lives = skin; return WithArt(c, skin, 0.5f, 0.4f, 1f); }
        ModeCard WithArt(ModeCard c, string skin, float cx, float cy, float share, string hero = null)
        {
            c.Art = hero != null ? Portraits.Get(hero) : null;
            if (c.Art == null) { c.Art = skin != null ? Skin.Tex(skin) : null; c.Cx = cx; c.Cy = cy; c.Share = share; }
            else { c.Cx = 0.5f; c.Cy = 0.4f; c.Share = 0.96f; c.Lives = LivingArtRules.Portrait; c.Mote = Palette.Element(Hero(hero).Element); }
            return c;
        }

        ModeCard[] ModeCards()
        {
            var M = G.EnsureModes(); var A = M.arena; var tier = Trials.TierFor(A.points);
            int total = GameData.TotalStages, cleared = G.S.cleared;
            int runs = Enum.GetValues(typeof(DungeonKey)).Cast<DungeonKey>().Sum(k => G.DungeonRunsLeft(k));
            var cards = new System.Collections.Generic.List<ModeCard>
            {
                new ModeCard { Title = "Campaign", Icon = Icon.Map, Tint = Palette.Hex("#c08a3a"), Open = true,
                    Status = cleared >= total ? $"All {total} stages cleared" : $"Next: stage {Game.StageLabel(cleared)}\n{cleared}/{total} cleared",
                    Go = () => { _hardTab = false; _chapterOpen = -1; Go(ScreenId.Campaign); } },
                new ModeCard { Title = "Hard Campaign", Icon = Icon.Skull, Tint = Palette.Hex("#b0434f"), Open = G.HardUnlocked,
                    Locked = Words.Unlock(Game.StageLabel(Game.HardUnlock - 1)), Status = $"Tougher foes, double gold\n{G.S.hardCleared}/{cleared} cleared",
                    Go = () => { _hardTab = true; _chapterOpen = -1; Go(ScreenId.Campaign); } },
                new ModeCard { Title = "Dungeons", Icon = Icon.Portal, Tint = Palette.Hex("#3f9aa8"), Open = G.DungeonsOpen,
                    Locked = Words.Unlock("1-6"), Status = $"Gold, XP and gear sets\n{runs} runs left today",
                    Go = () => Go(ScreenId.Dungeon) },
                new ModeCard { Title = "Arena", Icon = Icon.Sword, Tint = Palette.Hex("#8a5ac0"), Open = G.ArenaOpen,
                    Locked = Words.Unlock("2-6"), Status = $"{tier.Name} · {A.points} pts\n{G.S.daily.arenaTries}/{Trials.ArenaTries} fights today",
                    Go = () => Go(ScreenId.ArenaPvp) },
                new ModeCard { Title = Titan.Name, Icon = Icon.Crown, Tint = Palette.Hex("#d6a940"), Open = true,
                    Status = $"Daily boss · {ElName(TitanElement(DateTime.Now))} today\n{G.S.daily.titanTries}/3 tries",
                    Go = () => Go(ScreenId.Titan) },
            };
            // Events (live ops LO1): the hub of running events (the Hunt, login campaigns), a card while any is on.
            var running = G.HubEvents();
            if (running.Count > 0)
            {
                var hunt = G.CurrentHunt();
                string lead = hunt != null ? "The Hunt for " + Hero(hunt.Hero).ShortName : running[0].Name;
                string count = running.Count == 1 ? "1 event running" : running.Count + " events running";
                cards.Add(new ModeCard { Title = "Events", Icon = Icon.Star, Tint = Palette.Rarity(Rarity.Legendary), Open = true,
                    Status = lead + "\n" + count, Go = OpenEvents });
            }
            for (int i = 0; i < cards.Count; i++)
                cards[i] = cards[i].Icon switch
                {
                    Icon.Map => Painted(cards[i], "mode_campaign"),
                    Icon.Skull => Painted(cards[i], "mode_hard"),
                    Icon.Portal => Painted(cards[i], "mode_dungeons"),
                    Icon.Sword => Painted(cards[i], "mode_arena"),
                    Icon.Crown => Painted(cards[i], "mode_titan"),
                    _ => WithArt(cards[i], "bg_title", 0.6f, 0.4f, 0.8f, G.CurrentHunt()?.Hero),
                };
            return cards.ToArray();
        }

        void DrawModes(Rect area)
        {
            var cards = ModeCards();
            if (Ui.Landscape)
            {
                // One row across the whole width (this screen lays out full width, see OnGUI); two rows on 4:3
                // tablets and narrow windows, where the cards were 113 units wide (Core/UiLayout.Modes).
                var boxes = UiLayout.Modes(Ui.ToBox(area), cards.Length, Ui.FullW);
                for (int i = 0; i < cards.Length; i++) DrawModeCard(Ui.ToRect(boxes[i]), cards[i]);
                return;
            }
            // Portrait: two columns, scrolling.
            float cw = (area.width - 3 * 12) / 2, ch = 230;
            int rows = (cards.Length + 1) / 2;
            _scroll = Scroller.Begin(area, _scroll, rows * (ch + 12) + 12);
            for (int i = 0; i < cards.Length; i++)
                DrawModeCard(new Rect(12 + (i % 2) * (cw + 12), 12 + (i / 2) * (ch + 12), cw, ch), cards[i]);
            Scroller.End();
        }

        void DrawModeCard(Rect r, ModeCard c)
        {
            var tap = r; r = Motion.Sink(r);   // sinks under the finger; the tap area stays
            // The painted card frame with the mode's picture inside it, dark at the head (title) and the foot (status).
            Ui.Row(r, Color.Lerp(Palette.WellFocus, c.Tint, 0.2f), c.Open ? c.Tint : Palette.Bronze);
            var inner = Ui.CardInner(r); var pic = new Rect(inner.x + 1, inner.y + 1, inner.width - 2, inner.height - 2);
            var alive = c.Open ? LivingArt.Of(c.Lives, c.Art, Ui.CardInner(tap), c.Cx, c.Cy, c.Share, c.Mote) : null;   // a locked card stays still
            if (alive != null) GUI.DrawTexture(pic, alive, ScaleMode.StretchToFill, false);
            else Ui.Picture(pic, c.Art, c.Cx, c.Cy, c.Share, c.Open ? (Color?)null : new Color(0.32f, 0.32f, 0.38f, 1f));
            // A short card (two rows on tablets and 16:9 phones) has room for the painting or the medallion, not both.
            bool small = pic.height < 220;
            Ui.Shade(new Rect(pic.x, pic.y, pic.width, small ? 48 : 64), 0.9f, true);
            Ui.Shade(new Rect(pic.x, pic.yMax - (small ? 84 : 130), pic.width, small ? 84 : 130), 0.97f);
            // Title band.
            var band = new Rect(pic.x, pic.y + 3, pic.width, 38);
            // Shrinks to fit (the Titan's name was cut off); still too wide at 12, it wraps to two lines in the band ("Kharvok the
            // Ashen Titan" was cut at 19.5:9 and S26+ landscape: SBFIT, build 1854; L368).
            int tpx = Ui.FitSize(c.Title, band.width - 12, 17, 12, true);
            bool twoLines = !Ui.FitsLine(c.Title, band.width - 12, 12, true);
            Ui.Text(twoLines ? new Rect(band.x + 6, band.y, band.width - 12, band.height) : band, c.Title, twoLines ? 15 : tpx, c.Open ? Palette.Gold : Palette.Hex("#cfc5b2"), FontStyle.Bold, TextAnchor.MiddleCenter, twoLines, true);
            // The mode's painted medallion above its status (map, skull, portal, sword, crown, star).
            var foot = new Rect(pic.x + 8, pic.yMax - 56, pic.width - 16, 52);
            float s = Mathf.Min(54, pic.height * 0.3f);
            var em = new Rect(foot.center.x - s / 2, foot.y - s - 2, s, s);
            string pn = c.Icon == Icon.Map ? "map" : c.Icon == Icon.Skull ? "skull" : c.Icon == Icon.Portal ? "portal" : c.Icon == Icon.Sword ? "sword" : c.Icon == Icon.Crown ? "crown" : c.Icon == Icon.Star ? "star" : null; // star: the Events card (reviewer: flat glyph)
            if (small && c.Open && c.Art != null) { }
            else if (pn == null || !Icons.Painted(em, pn, c.Open ? 1f : 0.45f)) Icons.Draw(em, c.Icon, c.Open ? Color.Lerp(c.Tint, Color.white, 0.35f) : Palette.Dim);
            if (!c.Open) Icons.Draw(new Rect(em.xMax - 16, em.yMax - 18, 18, 18), Icon.Lock, Ui.DisabledText);
            Ui.Text(foot, c.Open ? c.Status : c.Locked, 13, c.Open ? Palette.Text : Ui.DisabledText, FontStyle.Bold, TextAnchor.MiddleCenter, true); // the unlock hint stays readable
            // Runs, fights and tries left are plain text in the status (one badge style, and it is for things to
            // collect: UI/UX review #13).
            if (Ui.Button(tap, "", Ui.Kind.Ghost)) { if (c.Open) c.Go(); else Toast(c.Locked); } // a locked card says why
        }
    }
}
