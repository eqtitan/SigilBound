// Screens for the web's extras.js / v0.21 features: Hard campaign map, Achievements, Hero Codex,
// skill upgrades with Skill Tomes, team presets and gear lock.
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        bool _hardTab, _prepHard, _codex;

        // ---------- campaign: Normal / Hard and Act switches (portrait) ----------
        // The same segmented switches as the landscape top bar (DrawCampaignSwitches, PLAN step 106), at least
        // 48 dp tall. Returns the y below them.
        float CampaignTabs(float y)
        {
            float h = Mathf.Max(48, Ui.Tap);
            DrawCampaignSwitches(new Rect(Pad, y, Ui.W - Pad * 2, h));
            return y + h + 10;
        }
        // The chapters of the act the switch shows, and a locked chapter card's colour: dimmed but opaque, so
        // the Home heroes behind the list don't show through its text.
        (int from, int to) ActChapters(bool hard) => MapAct(hard) == 2 ? (ClassicChapters, Chapters.Length) : (0, ClassicChapters);
        static Color ChapterCard(Color c, bool locked) => locked ? Color.Lerp(c, new Color(0.05f, 0.04f, 0.07f), 0.45f) : new Color(c.r, c.g, c.b, 0.95f);

        void DrawHardCampaign(Rect area)
        {
            int hc = G.S.hardCleared;
            var (c0, c1) = ActChapters(true);
            int open = _chapterOpen >= 0 ? _chapterOpen : Mathf.Clamp(hc / StagesPerChapter, c0, c1 - 1);
            float content = 160 + (c1 - c0) * 70 + 70;
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = CampaignTabs(8);
            Ui.Banner(new Rect(Ui.W / 2 - 140, y + 2, 280, 30), "Hard Campaign", 19); y += 40;
            Ui.Text(new Rect(Pad, y, Ui.W - Pad * 2, 48), $"Replay stages you've cleared on Normal ({hc}/{G.S.cleared} done). Enemies are about 60% stronger and 10 levels higher, but pay double gold, extra XP and better gear.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            y += 54;
            for (int c = c0; c < c1; c++)
            {
                int first = c * StagesPerChapter;
                bool locked = first >= G.S.cleared || first > hc;
                bool isOpen = open == c && !locked;
                var r = Row(ref y, isOpen ? 76 + Mathf.Max(48, Ui.Tap) : 60);
                Ui.Row(r, ChapterCard(Color.Lerp(Palette.Hex("#1a0a0a"), Palette.Panel, 0.4f), locked), Palette.Hex("#7a2a2a"));
                int done = Mathf.Clamp(hc - first, 0, StagesPerChapter);
                Ui.Text(new Rect(r.x + 14, r.y + 8, r.width - 60, 24), $"Hard {c + 1}. {Chapters[c]}", 16, locked ? Palette.Dim : Palette.Text, FontStyle.Bold);
                Ui.Text(new Rect(r.x + 14, r.y + 32, r.width - 60, 20), $"Lv {Game.StageLevel(first) + Game.HardLvl}–{Game.StageLevel(first + 5) + Game.HardLvl} · {done}/{StagesPerChapter}", 12, Palette.Dim);
                Ui.Text(new Rect(r.xMax - 64, r.y + 8, 54, 40), locked ? "Locked" : isOpen ? "–" : "+", 13, Palette.Dim);
                if (!locked && Ui.Button(new Rect(r.x, r.y, r.width, 60), "", Ui.Kind.Ghost)) _chapterOpen = isOpen ? 99 : c;
                if (!isOpen) continue;
                float sw = (r.width - 28 - 5 * 6) / 6f;
                for (int s = 0; s < StagesPerChapter; s++)
                {
                    int idx = first + s;
                    var b = new Rect(r.x + 14 + s * (sw + 6), r.y + 64, sw, Mathf.Max(48, Ui.Tap));
                    bool can = G.HardOpen(idx);
                    var kind = idx < hc ? Ui.Kind.Secondary : can ? Ui.Kind.Primary : Ui.Kind.Chip; // red is for destructive actions only (rule 3); the banner says Hard
                    if (Ui.Button(b, Game.IsBossStage(idx) ? "Boss" : Game.StageLabel(idx), kind, 13, can)) OpenPrep(idx, false, ScreenId.Campaign, true);
                }
            }
            Scroller.End();
        }

        // ---------- prep: presets, best team, auto-equip team ----------
        float DrawPresets(float y)
        {
            float t = Mathf.Max(44, Ui.Tap);
            var r = Row(ref y, 60 + Game.TeamPresets * (t + 6) + t);
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 14, r.y + 8, 160, t), "Team presets", 14, Palette.Text, FontStyle.Bold);
            if (Ui.Button(new Rect(r.xMax - 134, r.y + 6, 120, t), "Best team", Ui.Kind.Secondary, 12)) { G.TeamBest(); Save(); Toast("Strongest 4 heroes selected"); }
            for (int i = 0; i < Game.TeamPresets; i++)
            {
                float ry = r.y + 14 + t + i * (t + 6);
                var heroes = G.PresetHeroes(i);
                Ui.Text(new Rect(r.x + 14, ry, 60, t), $"Team {i + 1}", 12, Palette.Text, FontStyle.Bold);
                Ui.Text(new Rect(r.x + 74, ry, r.width - 74 - 168, t), heroes.Count == 0 ? "empty" : string.Join(", ", heroes.Select(h => Hero(h.id).ShortName)), 11, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.MiddleLeft);
                int k = i;
                if (Ui.Button(new Rect(r.xMax - 164, ry, 72, t), "Load", Ui.Kind.Secondary, 12)) { if (G.TeamLoad(k)) { Save(); Toast($"Team {k + 1} loaded"); } else Toast("That preset is empty. Build a team, then tap Save."); }
                if (Ui.Button(new Rect(r.xMax - 86, ry, 72, t), "Save", Ui.Kind.Secondary, 12)) AskSavePreset(k);
            }
            if (Ui.Button(new Rect(r.x + 14, r.yMax - t - 8, r.width - 28, t), "Auto-equip whole team", Ui.Kind.Secondary, 12)) { G.AutoEquipTeam(); Save(); Toast("Best gear equipped on your team"); }
            return y;
        }

        // ---------- hero: skills with Skill Tome upgrades ----------
        // Texts are measured at the card's width, so a long skill grows its row instead of losing its last line.
        static string SkillsPassive(HeroDef t) { var p = SkillText.Passive(t) ?? SkillText.Forms(t); return p == null ? null : Ui.ColorTag(t.HasForms ? "Forms · " : "Passive · ", Palette.Gold) + p; }
        static float SkillsPassiveH(HeroDef t, float w) { var p = SkillsPassive(t); return p == null ? 0 : Mathf.Max(t.HasForms ? 40 : 24, TextH(p, 12, w - 28) + 6); }
        static string SkillLine(HeroSave h, HeroDef t, int i)
        {
            var s = t.Skills[i]; int lv = h.SkillLv(i);
            return SkillText.Describe(s) + (lv > 0 ? Ui.ColorTag($"  +{Mathf.Min(lv, 3) * 8}% power{(lv >= 4 && s.Cooldown > 1 ? ", −1 cooldown" : "")}", Palette.Good) : "");
        }
        static float SkillLineH(HeroSave h, HeroDef t, int i, float w) => Mathf.Max(40, TextH(SkillLine(h, t, i), 12, w - 28));
        static float FormLineH(HeroDef t, int i, float w) => Mathf.Max(42, TextH(SkillText.Describe(t.FormSkills[i]), 12, w - 28));
        static float SkillsHeight(HeroSave h, HeroDef t, float w, float tap)
        {
            float H = 52 + SkillTomesFootH + SkillsPassiveH(t, w) + (t.HasForms ? 30 : 0);
            for (int i = 0; i < t.Skills.Length; i++) H += 30 + SkillLineH(h, t, i, w) + tap;
            if (t.HasForms) for (int i = 0; i < t.FormSkills.Length; i++) H += 22 + FormLineH(t, i, w);
            return H;
        }
        float DrawSkills(HeroSave h, HeroDef t, float y)
        {
            var passive = SkillsPassive(t);   // a two-form hero: both forms and what switches them
            float tap = Mathf.Max(44, Ui.Tap), extra = SkillsPassiveH(t, RowW);
            var r = Row(ref y, SkillsHeight(h, t, RowW, tap));
            float sy = r.y + 32 + extra;
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 14, r.y + 6, 100, 24), "Skills", 15, Palette.Text, FontStyle.Bold);
            if (passive != null) Ui.Text(new Rect(r.x + 14, r.y + 30, r.width - 28, extra - 4), passive, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(r.xMax - 174, r.y + 6, 160, 24), $"{G.S.tomes} Skill Tome{(G.S.tomes == 1 ? "" : "s")}", 12, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleRight);
            for (int i = 0; i < t.Skills.Length; i++)
            {
                var s = t.Skills[i]; int lv = h.SkillLv(i), cd = Core.Battle.SkillCooldown(s, lv);
                float dh = SkillLineH(h, t, i, r.width);
                Ui.Text(new Rect(r.x + 14, sy, r.width - 28, 20), $"A{i + 1} · {s.Name}  {Ui.ColorTag($"Lv {lv + 1}/5", Palette.Gold)}   {Ui.ColorTag(s.Cooldown > 0 ? $"cooldown {cd}" : "basic", Palette.Dim)}", 13, Palette.Text, FontStyle.Bold);
                Ui.Text(new Rect(r.x + 14, sy + 20, r.width - 28, dh), SkillLine(h, t, i), 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
                if (lv < Game.SkillMaxLv)
                {
                    int cost = Game.SkillUpCost(lv); int k = i;
                    string next = lv + 1 < 4 ? "+8% power" : s.Cooldown > 1 ? "−1 cooldown" : "mastery";
                    // A featured Hunt hero with Hunt Tomes (stage R4): half the row upgrades with one Hunt Tome, whatever the level.
                    int ht = G.HuntTomesFor(h); float uw = ht > 0 ? (r.width - 28 - 8) / 2 : r.width - 28;
                    if (Ui.Button(new Rect(r.x + 14, sy + 22 + dh, uw, tap), ht > 0 ? $"{cost} tome{(cost > 1 ? "s" : "")} · {next}" : $"Upgrade · {cost} tome{(cost > 1 ? "s" : "")} · {next}", Ui.Kind.Secondary, 12, G.CanSkillUp(h, i)))
                    { if (G.SkillUp(h, k)) { Save(); Sound.I?.Play("buff"); Toast($"{s.Name} → Lv {lv + 2}"); } }
                    if (ht > 0 && Ui.Button(new Rect(r.x + 14 + uw + 8, sy + 22 + dh, uw, tap), Loc.F("hunt.tome.button", "1 Hunt Tome ({n} left)", ("n", ht)), Ui.Kind.Primary, 12, G.CanSkillUpWithHuntTome(h, i)))
                    { if (G.SkillUpWithHuntTome(h, k)) { Save(); Sound.I?.Play("buff"); Toast(Loc.F("hunt.tome.toast", "{skill} → Lv {lv} (Hunt Tome)", ("skill", s.Name), ("lv", lv + 2))); } }
                }
                else Ui.Text(new Rect(r.x + 14, sy + 22 + dh, r.width - 28, tap), "Mastered", 12, Palette.Gold, FontStyle.Bold);
                sy += 30 + dh + tap;
            }
            if (t.HasForms)
            {
                // Form 2's skills share the tome levels of the same slot (A1, A2, A3).
                float fy = sy;
                Ui.Text(new Rect(r.x + 14, fy, r.width - 28, 22), Ui.ColorTag($"{t.FormName} ({GameData.RoleName(t.FormRole)})", Palette.Rarity(t.Rarity)) + Ui.ColorTag("  · same skill levels", Palette.Dim), 13, Palette.Text, FontStyle.Bold);
                sy = fy + 26;
                for (int i = 0; i < t.FormSkills.Length; i++)
                {
                    var s = t.FormSkills[i]; int cd = Core.Battle.SkillCooldown(s, h.SkillLv(i));
                    float fh = FormLineH(t, i, r.width);
                    Ui.Text(new Rect(r.x + 14, sy, r.width - 28, 20), $"A{i + 1} · {s.Name}   {Ui.ColorTag(s.Cooldown > 0 ? $"cooldown {cd}" : "basic", Palette.Dim)}", 13, Palette.Text, FontStyle.Bold);
                    Ui.Text(new Rect(r.x + 14, sy + 20, r.width - 28, fh), SkillText.Describe(s), 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
                    sy += 22 + fh;
                }
            }
            // Two lines of room (it was cut on one line at every shape: SBFIT, build 1854; L368); one line sits in the middle.
            Ui.Text(new Rect(r.x + 14, r.yMax - 22 - SkillTomesFootH, r.width - 28, 18 + SkillTomesFootH), SkillTomesFoot, 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            return y;
        }
        public const string SkillTomesFoot = "Skill Tomes: Hard bosses, dungeon floors 5 and 10, achievements, weekly Arena.";
        public const float SkillTomesFootH = 16;   // the second line's room under the skills

        // ---------- quests: Daily · Weekly · Monthly (PLAN step 156 stage R1) ----------
        // One Quests screen (owner 2026-12-04: one "Quests" entry point with Daily / Weekly / Monthly tabs; Achievements keep
        // their own name and screen): one tab per period, the "finish all" goal first, the reset time under the tabs, and every
        // row's state as a word on its button (Claim, Done, 3/5, Locked).
        int _questsTab; // 0 daily, 1 weekly, 2 monthly

        // Opens the Quests screen on the first tab with something to claim (daily when nothing is ready).
        void OpenQuests()
        {
            _questsTab = DailyReadyCount() > 0 ? 0 : G.PeriodReadyCount(Period.Weekly) > 0 ? 1 : G.PeriodReadyCount(Period.Monthly) > 0 ? 2 : 0;
            _scroll = Vector2.zero;
            Go(ScreenId.Quests);
        }
        int DailyReadyCount() { int n = 0; foreach (var q in DailyQuests) if (!G.QuestClaimed(q.Id) && G.QuestProgress(q.Id) >= q.Goal) n++; return n; }
        // Weekly and monthly rewards waiting (the Home Quests card's link and the nav badge add them to the dailies).
        int PeriodQuestsReady => G.PeriodReadyCount(Period.Weekly) + G.PeriodReadyCount(Period.Monthly);
        int AllQuestsReady => DailyReadyCount() + PeriodQuestsReady;

        // One quest row: name and detail, a bar, "progress · reward", and the button (enabled only when ready).
        bool QuestRow(Rect r, string name, string detail, long v, long goal, Reward rw, bool claimed, bool ready, string lockText, bool detailLine = false)
        {
            string reward = rw.ToString(), rewardShort = RewardShort(rw); // "20k gold, 2 Mystic, 1 Tome" when the full words would be cut
            float tap = Mathf.Max(44, Ui.Tap);
            bool locked = lockText != null;
            Ui.SmallCard(r, Palette.Panel, claimed ? Palette.Gold : Palette.Line, 10);
            // Text and the button inside the frame's content columns (step 138, UI_LAYOUT.md rule 3).
            var inner = Skin.Tex("card_small") != null ? Ui.ToRect(UiLayout.FrameInner(Ui.ToBox(r), Skin.Border9("card_small"), 0.3f)) : new Rect(r.x + 8, r.y, r.width - 16, r.height);
            // Text starts clear of the frame's corner ornament (the real-build shots of run 46780181726 had the first letters on it).
            float bw = 84, bx = inner.xMax - bw, tx = Mathf.Max(inner.x + 6, r.x + 22), tw = bx - 8 - tx, ty = r.center.y - 24;
            // detailLine (achievements): the name on its own line and the description under it (UI batch 2: "Title · description"
            // was cut at every shape; A6, O7). The row is DetailLineExtra taller, so the bar and reward keep their spacing.
            if (detailLine && !string.IsNullOrEmpty(detail))
            {
                ty = r.center.y - 24 - DetailLineExtra / 2;
                Ui.Text(new Rect(tx, ty, tw, 18), $"<b>{name}</b>", 12, locked ? Palette.Dim : Palette.Text);
                ty += DetailLineExtra;
                Ui.Text(new Rect(tx, ty, tw, 18), detail, 12, Palette.Dim);
            }
            else
            {
                string title = string.IsNullOrEmpty(detail) ? $"<b>{name}</b>" : $"<b>{name}</b> · {Ui.ColorTag(detail, Palette.Dim)}";
                Ui.Text(new Rect(tx, ty, tw, 18), title, 12, locked ? Palette.Dim : Palette.Text);
            }
            Ui.Bar(new Rect(tx, ty + 21, tw, 5), goal > 0 ? Mathf.Min(1f, v / (float)goal) : 0, Palette.Gold);
            long shown = System.Math.Min(v, goal);
            string prog = goal >= 10000 ? $"{Ui.Fmt(shown)}/{Ui.Fmt(goal)}" : $"{shown}/{goal}";
            if (locked)
            {
                Icons.Draw(new Rect(tx, ty + 30, 14, 14), Icon.Lock, Palette.Dim);
                // The lock icon already says "locked": on a narrow phone the line drops "Clear ... to unlock" to "After stage 2-6"
                // before it cuts the reward (QA r3 N4).
                string lockShort = Words.LockShort(lockText);
                Ui.Text(new Rect(tx + 18, ty + 29, tw - 18, 18), FirstFit(tw - 18, 12, $"{lockText} · {reward}", $"{lockText} · {rewardShort}", $"{lockShort} · {rewardShort}"), 12, Palette.Dim);
            }
            // The button already shows "3/5"; the line repeats the count only where the button shows a percentage.
            else Ui.Text(new Rect(tx, ty + 29, tw, 18), goal >= 1000 ? FirstFit(tw, 12, $"{prog} · {reward}", $"{prog} · {rewardShort}") : FirstFit(tw, 12, reward, rewardShort), 12, Palette.Dim);
            // A disabled button names its state (rule 5).
            string shortProg = goal >= 1000 ? $"{Mathf.FloorToInt(100f * Mathf.Min(1f, v / (float)goal))}%" : $"{shown}/{goal}";
            string label = locked ? "Locked" : claimed ? "Done" : ready ? "Claim" : shortProg;
            float bh = Mathf.Min(tap, r.height - 8);
            _questRowBtn = new Rect(bx, r.center.y - bh / 2, bw, bh);
            // Claim is the only gold button; progress, Done and Locked are the one painted state plate (build 715 review).
            if (ready && !locked) return Ui.Button(_questRowBtn, label, Ui.Kind.Primary, 13);
            Ui.StatePlate(_questRowBtn, label, claimed);
            return false;
        }
        Rect _questRowBtn;   // the last QuestRow's button: where a claim's reward banner and coins start

        void DrawQuests(Rect area)
        {
            if (Ui.Landscape) { DrawQuestsWide(area); return; }
            float tap = Mathf.Max(44, Ui.Tap);
            float rh = Mathf.Max(64, tap + 12);  // the button (48 dp) fits inside its row; the three text lines sit between the frame's bands
            int rows = _questsTab == 0 ? DailyQuests.Length : _questsTab == 1 ? Retention.Weekly.Length : Retention.Monthly.Length;
            var cols = MenuLayout.Columns(Ui.W);
            float content = 60 + tap + Mathf.Max(48, tap) + 40 + (rows + cols.Length - 1) / cols.Length * (rh + 6) + 20;
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            if (Ui.ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), "Quests")) GoBack();
            y += tap + 6;
            // The three tabs, each with a red count of rewards ready to claim (a number, never a bare dot).
            var seg = new Rect(cols[0].X, y, cols[0].W, Mathf.Max(48, tap));
            int[] ready = { DailyReadyCount(), G.PeriodReadyCount(Period.Weekly), G.PeriodReadyCount(Period.Monthly) };
            int hit = Ui.Segmented(seg, QuestTabs, _questsTab, null, 13);
            float sw = (seg.width - 6) / QuestTabs.Length;
            for (int i = 0; i < QuestTabs.Length; i++) Ui.Badge(new Vector2(seg.x + 3 + (i + 1) * sw - 12, seg.y + 2), ready[i]);
            if (hit >= 0 && hit != _questsTab) { _questsTab = hit; _scroll = Vector2.zero; }
            y += seg.height + 8;
            var now = G.Now();
            string sub = _questsTab == 0 ? $"{DailyQuests.Count(q => G.QuestClaimed(q.Id))}/{DailyQuests.Length} claimed · resets daily at 00:00 UTC"
                : _questsTab == 1 ? $"{G.PeriodClaimedCount(Period.Weekly)}/{Retention.Weekly.Length} claimed · resets Monday 00:00 UTC · {Retention.ResetIn(Period.Weekly, now)}"
                : $"{G.PeriodClaimedCount(Period.Monthly)}/{Retention.Monthly.Length} claimed · resets on the 1st, 00:00 UTC · {Retention.ResetIn(Period.Monthly, now)}";
            Ui.TextOnArt(new Rect(cols[0].X + 8, y, cols[0].W - 16, 20), sub, 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            y += 28;
            // Rows fill the columns left to right, the "finish all" goal first.
            int n = 0; float y0 = y;
            Rect Next() { var c = cols[n % cols.Length]; return new Rect(c.X, y0 + n++ / cols.Length * (rh + 6), c.W, rh); }
            if (_questsTab == 0)
                foreach (var q in DailyQuests.OrderBy(q => q.Id == "all" ? 0 : 1))
                {
                    int p = G.QuestProgress(q.Id); bool claimed = G.QuestClaimed(q.Id), done = p >= q.Goal;
                    if (QuestRow(Next(), q.Name, null, p, q.Goal, q.Reward, claimed, done && !claimed, null))
                    { var rw = G.ClaimQuest(q.Id); if (rw != null) { Save(); Sound.I?.Play(UiAudio.RewardS); RewardToast("Quest complete: " + rw, rw, _questRowBtn); } }
                }
            else
                foreach (var q in Retention.Of(_questsTab == 1 ? Period.Weekly : Period.Monthly).OrderBy(q => q.Counter == PeriodCounter.All ? 0 : 1))
                {
                    string lockText = G.PeriodUnlocked(q) ? null : Words.Unlock(Game.StageLabel(q.UnlockStage - 1));
                    if (QuestRow(Next(), q.Name, null, G.PeriodProgress(q), G.PeriodGoal(q), q.Reward, G.PeriodClaimed(q), G.PeriodReady(q), lockText))
                    { var rw = G.ClaimPeriod(q.Id); if (rw != null) { Save(); Sound.I?.Play(UiAudio.RewardM); RewardToast($"{q.Name}: {rw}", rw, _questRowBtn); } }
                }
            Scroller.End();
        }
        static readonly string[] QuestTabs = { "Daily", "Weekly", "Monthly" };

        // ---------- achievements: their own screen and Home card (owner 2026-12-04) ----------
        void DrawAchievements(Rect area)
        {
            if (Ui.Landscape) { DrawMedalsWide(area); return; }
            float tap = Mathf.Max(44, Ui.Tap);
            float rh = Mathf.Max(64, tap + 12) + DetailLineExtra;   // the description has its own line
            var cols = MenuLayout.Columns(Ui.W);
            float content = 60 + tap + 28 + (Game.Achievements.Length + cols.Length - 1) / cols.Length * (rh + 6) + 20;
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            if (Ui.ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), "Achievements")) GoBack();
            y += tap + 6;
            Ui.TextOnArt(new Rect(cols[0].X + 8, y, cols[0].W - 16, 20), $"{Game.Achievements.Count(G.AchClaimed)}/{Game.Achievements.Length} claimed · rewards for milestones", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            y += 28;
            int n = 0; float y0 = y;
            Rect Next() { var c = cols[n % cols.Length]; return new Rect(c.X, y0 + n++ / cols.Length * (rh + 6), c.W, rh); }
            foreach (var a in Game.Achievements)
            {
                if (QuestRow(Next(), a.Name, a.Desc, G.AchProgress(a), a.Goal, a.Reward, G.AchClaimed(a), G.AchReady(a), null, true))
                { var rw = G.ClaimAch(a.Id); if (rw != null) { Save(); Sound.I?.Play(UiAudio.RewardM); RewardToast($"{a.Name}: {rw}", rw, _questRowBtn); } }
            }
            Scroller.End();
        }

        const float DetailLineExtra = 16;
        float AchievementsCard(float y) { AchievementsCard(Row(ref y, 58)); return y; }
        void AchievementsCard(Rect r)
        {
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 14, r.y + 6, r.width - 80, 24), "Achievements", 16, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            string got = $"{Game.Achievements.Count(G.AchClaimed)}/{Game.Achievements.Length} claimed";   // the short form when the card is narrow (A6)
            Ui.Text(new Rect(r.x + 14, r.y + 30, r.width - 80, 20), FirstFit(r.width - 80, 11, got + " · rewards for milestones", got), 11, Palette.Dim);
            Icons.Draw(new Rect(r.xMax - 32, r.center.y - 8, 16, 16), Icon.Next, Palette.Dim);
            Ui.Badge(new Vector2(r.xMax - 52, r.center.y), G.AchReadyCount); // the one red "something to collect" badge
            if (Ui.Button(r, "", Ui.Kind.Ghost)) { _scroll = Vector2.zero; Go(ScreenId.Achievements); }
        }

        // ---------- hero codex ----------
        void DrawCodex(Rect area)
        {
            if (Ui.Landscape) { DrawCodexWide(area); return; }
            var owned = new System.Collections.Generic.HashSet<string>(G.S.heroes.Select(h => h.id));
            var groups = System.Enum.GetValues(typeof(Rarity)).Cast<Rarity>().Reverse().Select(r => (r, list: Heroes.Where(t => t.Rarity == r).ToList())).Where(g => g.list.Count > 0).ToList();
            float cell = (Ui.W - Pad * 2 - 3 * 8) / 4;
            float content = 140 + groups.Sum(g => 34 + Mathf.Ceil(g.list.Count / 4f) * (cell + 8));
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            y = HeroTabs(y, owned.Count);
            Ui.Text(new Rect(Pad, y, Ui.W - Pad * 2, 36), "Every hero in Sigilbound. Summon undiscovered heroes with shards; Mythical heroes are earned.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            y += 40;
            foreach (var (rar, list) in groups)
            {
                Ui.Text(new Rect(Pad, y, 200, 26), rar.ToString(), 15, Palette.Rarity(rar), FontStyle.Bold); y += 30;
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i]; bool known = owned.Contains(t.Id);
                    var r = new Rect(Pad + (i % 4) * (cell + 8), y + (i / 4) * (cell + 8), cell, cell);
                    Ui.Row(r, known ? Palette.Panel2 : Palette.Well, known ? Palette.Rarity(t.Rarity) : Palette.Line);
                    // Everything inside the painted frame's content rect (UI_STYLE_GUIDE 2: text never on a border).
                    var ci = Ui.CardInner(r);
                    if (known) Ui.Round(new Rect(ci.x + 2, ci.y + 2, 6, ci.height - 26), Palette.Element(t.Element), null, 3);
                    // Undiscovered: a dark silhouette mark instead of the name.
                    Ui.Text(new Rect(ci.x, ci.y, ci.width, ci.height - 20), known ? t.ShortName.Substring(0, 1) : "?", known ? 28 : 30, known ? Palette.Text : Palette.ButtonHi, FontStyle.Bold, TextAnchor.MiddleCenter);
                    Ui.Text(new Rect(ci.x, ci.yMax - 20, ci.width, 20), known ? t.ShortName : "???", 11, known ? Palette.Text : Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
                    if (Ui.Button(r, "", Ui.Kind.Ghost)) CodexPopup(t, known);
                }
                y += Mathf.Ceil(list.Count / 4f) * (cell + 8) + 4;
            }
            Scroller.End();
        }

        // Heroes / Codex tab chips; returns y below.
        float HeroTabs(float y, int discovered)
        {
            float h = Mathf.Max(48, Ui.Tap);
            HeroTabs(new Rect(Pad, y, Ui.W - Pad * 2, h), discovered);
            return y + h + 10;
        }
        void HeroTabs(Rect r, int discovered)
        {
            // Mutually exclusive tabs: the segmented switch (rule 4), 48 dp tall.
            int hit = Ui.Segmented(r, new[] { $"Heroes ({G.S.heroes.Count})", $"Codex ({discovered}/{Heroes.Length})" }, _codex ? 1 : 0, null, 13);
            if (hit >= 0 && (hit == 1) != _codex) { _codex = hit == 1; _scroll = Vector2.zero; }
        }

        void CodexPopup(HeroDef t, bool known)
        {
            float h = 190 + t.Skills.Length * 64;
            InfoModal(known ? t.Name : "Undiscovered hero", Mathf.Min(Ui.Safe.height - 40, h), b =>
            {
                float y = b.y;
                Ui.Text(new Rect(b.x, y, b.width, 20), Tag(t), 13, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter); y += 28;
                for (int i = 0; i < t.Skills.Length; i++)
                {
                    var s = t.Skills[i];
                    Ui.Text(new Rect(b.x, y, b.width, 20), $"A{i + 1} · {(known ? s.Name : "???")}   {Ui.ColorTag(s.Cooldown > 0 ? $"cooldown {s.Cooldown}" : "basic", Palette.Dim)}", 13, Palette.Text, FontStyle.Bold);
                    Ui.Text(new Rect(b.x, y + 20, b.width, 40), SkillText.Describe(s), 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
                    y += 64;
                }
                Ui.Text(new Rect(b.x, y, b.width, 36), known ? "In your roster." : t.Rarity == Rarity.Mythical ? "Earned in the Ember Orchard, never summoned." : $"Found through {(t.Rarity >= Rarity.Epic ? "Mystic or Radiant" : "any")} shard summons.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperCenter, true);
                if (ModalFooter(b, "Close")) CloseModal();
            });
        }
    }
}
