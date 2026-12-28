using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The hero page on a wide screen (rects: Core/MenuLayout.Hero). The hero stands between the four pieces they wear, exactly as on
    // the gear page; the panel tells the rest without scrolling, and one button is lit: the next step in making them stronger. It was
    // two scrolling columns of cards with a dozen framed buttons, the gear under the fold.
    public sealed partial class App
    {
        float _levelT0 = -9;
        const float LevelFlashSecs = 0.9f;
        float _heroPaneMax;   // how far the skills scroll (the matrix tour shoots its end)

        void DrawHeroWide(Rect area, HeroSave h, HeroDef t)
        {
            float tap = Mathf.Max(44, Ui.Tap); var L = MenuLayout.Hero(Ui.ToBox(area), tap); var st = G.HeroStats(h);
            PaneFor("hero" + h.uid);
            // ---- the hero and what they wear ----
            var hero = Ui.ToRect(L.Hero); var stage = Ui.ToRect(L.Stage);
            _heroStage = _heroClose ? NdcBox(stage.x + 8, L.Header.YMax + 6, stage.xMax - 8, L.Tools[0].Y - 6) : NdcBox(hero.x, hero.y + 4, hero.xMax, hero.yMax); _heroBox = null;
            LoadingPlaceholder.DrawStage(hero, _lineup);   // a hero still loading shows the portrait card, never an empty glow
            float up = (Motion.Now - _levelT0) / LevelFlashSecs;
            if (!_heroClose && up >= 0 && up < 1 && Event.current.type == EventType.Repaint) Motion.Shine(new Vector2(hero.center.x, hero.yMax - 20), 160 + 260 * up, Motion.Now, Color.Lerp(Palette.TrimHi, Palette.Gold, up), 1.1f * (1 - up));
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), t.Name)) { GoBack(); return; }
            if (!_heroClose)
            {
                int si = 0;
                foreach (Slot slot in System.Enum.GetValues(typeof(Slot)))
                    if (GearMedal(Ui.ToRect(L.Slots[si++]), h, slot, false)) { _slot = slot; Go(ScreenId.Equip); return; }
                if (!ShotNoHints) Ui.TextOnArt(Ui.ToRect(L.Line), L.Line.W < 165 ? Loc.T("hero.hint.short", "Drag to spin") : Loc.T("hero.hint", "Drag to spin · tap to attack"), 11, Palette.Hex("#d6c7a6"));
            }
            HeroTools(L, h);

            // ---- who they are, and how strong ----
            Ui.SlimCards = true; Ui.Card(Ui.ToRect(L.Panel)); Ui.SlimCards = false;
            var tag = Ui.ToRect(L.Tag);
            Ui.Text(tag, $"{Ui.ColorTag(Ui.Stars(h.stars), Palette.Gold)}  {Tag(t)}", L.Inner.W < 380 ? 12 : 13, Palette.Text, FontStyle.Bold);
            Ui.Text(tag, Loc.F("gear.power", "Power {n}", ("n", Ui.ColorTag(Ui.Fmt(st.Power), Palette.Gold))), L.Inner.W < 380 ? 13 : 15, Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            HeroLevelRow(L, h, up);
            var s = Ui.ToRect(L.Stats); float cw = s.width / 6;
            var line = GUI.color; GUI.color = new Color(0.85f, 0.68f, 0.36f, 0.5f); Motion.Beam(new Rect(s.x, s.y - 4, s.width, 1.5f)); Motion.Beam(new Rect(s.x, s.yMax + 4, s.width, 1.5f)); GUI.color = line;
            string[] names = { "HP", "ATK", "DEF", "SPD", Loc.T("stat.crit", "Crit"), Loc.T("stat.critdmg", "Crit DMG") }, vals = { Ui.Fmt(st.Hp), st.Atk.ToString(), st.Def.ToString(), st.Spd.ToString(), st.Crit + "%", st.Cdmg + "%" };
            for (int i = 0; i < 6; i++)
            {
                Ui.Text(new Rect(s.x + i * cw, s.y, cw, 20), vals[i], 15, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(s.x + i * cw, s.y + 19, cw, 16), names[i], 11, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.MiddleCenter);
            }
            HeroSkills(L, h, t, st, tap);
        }

        // Lock, Release and Close-up: lit marks with a word under the hero.
        void HeroTools(MenuLayout.HeroRects L, HeroSave h)
        {
            if (PrepTool(Ui.ToRect(L.Tools[0]), Icon.Lock, h.locked ? Loc.T("hero.locked", "Locked") : Loc.T("gear.lock", "Lock"), h.locked)) { h.locked = !h.locked; Save(); }
            // A hero the rules keep (Mythical, locked, in your team, your last) says why when asked, never a Release that does nothing.
            string keep = G.ReleaseBlock(h);
            if (PrepTool(Ui.ToRect(L.Tools[1]), Icon.Portal, Loc.T("hero.release", "Release"), false, keep != null)) AskRelease(h);
            if (!HeroPresentationOff && PrepTool(Ui.ToRect(L.Tools[2]), Icon.Camera, _heroClose ? Loc.T("hero.full", "Full body") : Loc.T("hero.close", "Close-up"), _heroClose)) ToggleHeroClose();
        }

        // The level, its bar, and the next step: train, or rank up at the cap.
        void HeroLevelRow(MenuLayout.HeroRects L, HeroSave h, float up)
        {
            int cap = MaxLevelFor(h.stars); bool atCap = h.level >= cap, maxed = atCap && h.stars >= MaxStars;
            var lv = Ui.ToRect(L.Level); var one = Ui.ToRect(L.TrainOne); var all = Ui.ToRect(L.TrainAll); var both = Rect.MinMaxRect(one.x, one.y, all.xMax, all.yMax);
            var gold = up >= 0 && up < 1 ? Color.Lerp(Color.white, Palette.Text, up) : Palette.Text;
            Ui.Text(lv, Loc.F("hero.level", "Level {n}", ("n", h.level)) + Ui.ColorTag(" / " + cap, Palette.Dim), 17, gold, FontStyle.Bold);
            Ui.Bar(Ui.ToRect(L.Bar), atCap ? 1 : h.xp / (float)XpToNext(h.level), Palette.Gold);
            if (maxed) { Ui.Text(both, Loc.T("hero.ascended", "Fully ascended!"), 15, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter); return; }   // nowhere left to rank (B6)
            if (atCap)
            {
                int safe = G.FodderReady(h); bool ready = safe >= h.stars || G.CanRankUp(h) || G.CanRankUpWithSigils(h);   // Hunt Sigils count as fodder (stage R4)
                if (Ui.Button(both, ready ? Loc.F("hero.rankup", "Rank Up to {n}", ("n", h.stars + 1)) + "\u2605" : Loc.F("hero.fodder", "Rank Up · {n} of {all} heroes ready", ("n", safe), ("all", h.stars)), Ui.Kind.Primary, 14)) OpenRankUp(h);
                return;
            }
            int cost = Mathf.CeilToInt((XpToNext(h.level) - h.xp) / (float)TrainXpPerGold), full = Mathf.CeilToInt(G.XpToCap(h) / (float)TrainXpPerGold);
            Tutorial.NoteTrain(both, h.uid, true);
            int now = h.level;
            if (Ui.Button(one, Loc.F("hero.train", "Train · {n}", ("n", Ui.Fmt(cost))), Ui.Kind.Primary, one.width < 120 ? 12 : 14, G.S.gold >= cost)) { G.Train(h, false); Save(); }
            if (Ui.Button(all, Loc.F("hero.trainto", "To {cap} · {n}", ("cap", cap), ("n", Ui.Fmt(full))), Ui.Kind.Secondary, all.width < 120 ? 10 : 13, G.S.gold >= full)) { G.Train(h, true); Save(); }
            if (h.level > now) { _levelT0 = Motion.Now; Sound.I?.Play(UiAudio.LevelUp); Toast(Loc.F("hero.levelled", "{name} reached level {n}.", ("name", Hero(h.id).ShortName), ("n", h.level))); }
        }

        // Every skill at once: its mark (the fight's own icon) with the level as pips, what it does, and what one more level costs and
        // gives. A two-form hero's other skills, the passive, the gear sets and the relic follow below.
        void HeroSkills(MenuLayout.HeroRects L, HeroSave h, HeroDef t, Stats st, float tap)
        {
            var view = Ui.ToRect(L.Text); const float d = 42, gap = 10; float upW = MenuLayout.SkillUpW, w = view.width - 4, tx = d + 12; int ht = G.HuntTomesFor(h);
            float textW = w - tx - (upW + 8) * (ht > 0 ? 2 : 1), formW = w - tx;
            string Name(SkillDef s, int lv, float room)
            {
                if (s.Cooldown <= 0) return $"{s.Name}  {Ui.ColorTag(Loc.T("hero.basic", "every turn"), Palette.Hex("#a89c86"))}";
                int n = Core.Battle.SkillCooldown(s, lv); string wait = Loc.F("hero.cooldown", "every {n} turns", ("n", n));
                if (Ui.Label(14, null, FontStyle.Bold).CalcSize(new GUIContent(s.Name + "  " + wait)).x > room) wait = Loc.F("hero.cooldown.short", "{n} turns", ("n", n));
                return $"{s.Name}  {Ui.ColorTag(wait, Palette.Hex("#a89c86"))}";
            }
            float RowH(string body, float bw) => Mathf.Max(d + 12, 21 + TextH(body, 12, bw));
            var tail = new System.Collections.Generic.List<(string text, Color col, FontStyle fs)>();
            if (SkillsPassive(t) is string passive) tail.Add((passive, Palette.Hex("#d6c7a6"), FontStyle.Normal));
            if (st.Sets.Count > 0) tail.Add((Loc.F("hero.sets", "Gear sets: {sets}", ("sets", string.Join(", ", st.Sets.Select(x => $"{x} ({SetBonus(x).desc})")))), Palette.Good, FontStyle.Normal));
            if (!string.IsNullOrEmpty(t.Dedication)) tail.Add((Loc.F("hero.dedicated", "Dedicated to {name}", ("name", t.Dedication)), Palette.Gold, FontStyle.Italic));
            float content = 4;
            for (int i = 0; i < t.Skills.Length; i++) content += RowH(SkillLine(h, t, i), textW) + gap;
            if (t.HasForms) { content += 26; foreach (var f in t.FormSkills) content += RowH(SkillText.Describe(f), formW) + gap; }
            foreach (var p in tail) content += TextH(p.text, 12, w) + 4;
            if (G.PuzzleOwned) content += 68 + tap;

            _paneScroll = Scroller.Begin(view, _paneScroll, content); float y = 2;
            void Mark(SkillDef s, int lv, float my)
            {
                var r = new Rect(1, my, d, d); Ui.Dot(r, GearDark, Palette.Trim);
                Icons.Draw(new Rect(r.x + d * 0.27f, r.y + d * 0.27f, d * 0.46f, d * 0.46f), BattleController.SkillIcon(s.Target), Palette.Hex("#ffe7b0"));
                for (int p = 0; p <= Game.SkillMaxLv; p++) Ui.Dot(new Rect(r.center.x + (p - Game.SkillMaxLv / 2f) * 8 - 2.5f, r.yMax + 4, 5, 5), p <= lv ? Palette.Gold : Palette.Line);
            }
            for (int i = 0; i < t.Skills.Length; i++)
            {
                string body = SkillLine(h, t, i); float rh = RowH(body, textW);
                Mark(t.Skills[i], h.SkillLv(i), y);
                Ui.Text(new Rect(tx, y - 1, textW, 20), Name(t.Skills[i], h.SkillLv(i), textW), 14, Palette.Gold, FontStyle.Bold);
                Ui.Text(new Rect(tx, y + 20, textW, rh - 20), body, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                SkillUpgrade(new Rect(w - upW, y, upW, tap), h, t, i, ht);
                y += rh + gap;
            }
            if (t.HasForms)
            {
                Ui.Text(new Rect(0, y, w, 22), Loc.F("hero.form", "As {name} ({role}), at the same levels", ("name", t.FormName), ("role", RoleName(t.FormRole))), 13, Palette.Rarity(t.Rarity), FontStyle.Bold); y += 26;
                for (int i = 0; i < t.FormSkills.Length; i++)
                {
                    var f = t.FormSkills[i]; string body = SkillText.Describe(f); float rh = RowH(body, formW); Mark(f, h.SkillLv(i), y);
                    Ui.Text(new Rect(tx, y - 1, formW, 20), Name(f, h.SkillLv(i), formW), 14, Palette.Gold, FontStyle.Bold); Ui.Text(new Rect(tx, y + 20, formW, rh - 20), body, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                    y += rh + gap;
                }
            }
            foreach (var p in tail) { float ph = TextH(p.text, 12, w); Ui.Text(new Rect(0, y, w, ph), p.text, 12, p.col, p.fs, TextAnchor.UpperLeft, true); y += ph + 4; }
            if (G.PuzzleOwned) { Column(0, w); DrawRelicSlot(h, ref y, tap); Column(0, 0); }
            Scroller.End();
            _heroPaneMax = Mathf.Max(0, content - view.height);
            if (content > view.height + 1) ScrollFade(view, _paneScroll.y, content);
        }

        // What one more level costs and what it gives, as one small plate.
        void SkillUpgrade(Rect r, HeroSave h, HeroDef t, int i, int huntTomes)
        {
            var s = t.Skills[i]; int lv = h.SkillLv(i);
            if (lv >= Game.SkillMaxLv) { Ui.Text(r, Loc.T("skill.mastered", "Mastered"), 12, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter); return; }
            string gain = lv + 1 < 4 ? Loc.T("skill.power", "+8% power") : s.Cooldown > 1 ? Loc.T("skill.cooldown", "1 turn sooner") : Loc.T("skill.mastery", "Mastery");
            bool Plate(Rect p, string cost, bool can, Color edge)
            {
                Ui.Round(p, can ? new Color(0.16f, 0.12f, 0.06f, 0.9f) : GearDark, can ? edge : Palette.Line, 10);
                float cy = p.center.y; var ink = can ? Palette.Text : Palette.Dim; float cw = Ui.Label(14, null, FontStyle.Bold).CalcSize(new GUIContent(cost)).x, x = p.center.x - (cw + 24) / 2;
                Ui.Text(new Rect(x, cy - 20, cw + 4, 20), cost, 14, ink, FontStyle.Bold); Icons.Currency(new Rect(x + cw + 5, cy - 20, 19, 19), Icons.Cur.Tome);
                Ui.Text(new Rect(p.x + 2, cy + 1, p.width - 4, 16), gain, 11, can ? Palette.Good : Palette.Dim, FontStyle.Bold, TextAnchor.MiddleCenter);
                return Ui.Button(p, "", Ui.Kind.Ghost, 13, can);
            }
            bool done = false;
            if (Plate(r, Game.SkillUpCost(lv).ToString(), G.CanSkillUp(h, i), Palette.Trim)) done = G.SkillUp(h, i);
            // A featured Hunt hero with Hunt Tomes (stage R4): a second plate upgrades with one Hunt Tome, whatever the level.
            if (huntTomes > 0 && Plate(new Rect(r.x - r.width - 8, r.y, r.width, r.height), Loc.F("hunt.tome.plate", "Hunt 1 of {n}", ("n", huntTomes)), G.CanSkillUpWithHuntTome(h, i), Palette.Gold)) done = G.SkillUpWithHuntTome(h, i);
            if (done) { Save(); Sound.I?.Play("buff"); _levelT0 = Motion.Now; Toast(Loc.F("skill.up", "{skill} is now level {n}", ("skill", s.Name), ("n", lv + 2))); }
        }
    }
}
