// Login calendar and Renown screens (PLAN step 156 stage R2; RETENTION.md sections 6.2 and 6.4). Rules in
// Core/CalendarRenown.cs, layout in Core/CalendarLayout.cs (checked at every display shape in Tests~ RetentionTests).
// Every state has an icon and a word (claimed: a check and "Claimed"; today: a thick frame and "Today"; ready: "Claim";
// locked: a lock and "Lv 25"), never colour alone.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        Vector2 _calendarScroll, _renownScroll;
        float _renownX = -1;        // the strip's sideways scroll (-1: centre the next reward on open)
        string _calendarAutoDay;    // the UTC day the calendar last opened by itself (PopupQueue Calendar)

        // ---------- shared bits ----------
        // A reward as compact icon + amount pairs for small cells ("6,000" coin, "2" Worn).
        static List<(Icons.Cur cur, string amount)> RewardParts(Reward r)
        {
            var p = new List<(Icons.Cur, string)>();
            if (r == null) return p;
            if (r.Gold > 0) p.Add((Icons.Cur.Gold, r.Gold >= 1000 && r.Gold % 1000 == 0 ? $"{r.Gold / 1000}k" : r.Gold.ToString("N0"))); // "6k": fits a 62-unit portrait cell beside a second item
            if (r.Common > 0) p.Add((Icons.Cur.WornShard, r.Common.ToString()));
            if (r.Mystic > 0) p.Add((Icons.Cur.MysticShard, r.Mystic.ToString()));
            if (r.Radiant > 0) p.Add((Icons.Cur.RadiantShard, r.Radiant.ToString()));
            if (r.Tome > 0) p.Add((Icons.Cur.Tome, r.Tome.ToString()));
            if (r.Essence > 0) p.Add((Icons.Cur.Essence, r.Essence.ToString()));
            return p;
        }
        // Draws the parts centred on one line inside r.
        static void DrawRewardParts(Rect r, Reward rw, int size, Color text)
        {
            var parts = RewardParts(rw);
            if (parts.Count == 0) return;
            float icon = Mathf.Min(14, r.height), gap = 3;
            float[] tw = parts.Select(p => (float)Accessibility.ApproxWidth(p.amount, size, false) + 2).ToArray();
            float total = parts.Count * (icon + 2) + tw.Sum() + (parts.Count - 1) * gap;
            float x = r.center.x - total / 2;
            for (int i = 0; i < parts.Count; i++)
            {
                Icons.Currency(new Rect(x, r.center.y - icon / 2, icon, icon), parts[i].cur);
                x += icon + 2;
                Ui.Text(new Rect(x, r.y, tw[i] + 2, r.height), parts[i].amount, size, text, FontStyle.Bold);
                x += tw[i] + gap;
            }
        }

        // A save from before the calendar (decision D2): Renown from what it proves, and the milestone heroes for days
        // already logged in, granted once and named in a note.
        void MigrateRetentionNow()
        {
            var got = G.MigrateRetention();
            if (got.Count == 0) return;
            Save();
            string names = string.Join(", ", got.Select(h => Hero(h.id).Name));
            Debug.Log($"SBCALENDAR migrated: day {G.S.loginDay}, granted {names}, renown {G.RenownXp}");
            InfoModal("Login calendar", 230, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, b.height - Mathf.Max(44, Ui.Tap) - 8), $"The daily login is now a calendar with milestone heroes. You've logged in on {G.S.loginDay} days, so these heroes join you now: {names}.", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                if (ModalFooter(b, "Great")) CloseModal();
            });
        }

        // ---------- the calendar ----------
        void OpenCalendar() { _calendarScroll = Vector2.zero; Go(ScreenId.Calendar); }

        void DrawCalendar(Rect area)
        {
            var L = CalendarLayout.Calendar(Ui.ToBox(new Rect(0, 0, area.width, area.height)), Ui.Landscape, Ui.Tap);
            // Too short for the whole page (the 4:3 tablet in portrait): Claim stays pinned at the bottom and only the cells
            // and the hero panel scroll (run 46810313185: Claim was below the fold).
            bool pin = L.ContentH > area.height + 0.5f;
            float claimH = L.Claim.H;
            var view = pin ? new Rect(area.x, area.y, area.width, area.height - claimH - 14) : area;
            _calendarScroll = Scroller.Begin(view, _calendarScroll, pin ? L.Claim.Y - 6 : L.ContentH);
            int shown = G.CalendarShownDay, page = Calendar.PageOf(shown), first = Calendar.FirstDayOfPage(page);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), $"Login Calendar · Days {first}–{first + Calendar.PageDays - 1}")) GoBack();
            for (int i = 0; i < Calendar.PageDays; i++) CalendarCell(Ui.ToRect(L.Cells[i]), first + i);
            CalendarPanel(Ui.ToRect(L.Panel));
            bool can = G.LoginAvailable;
            string label = can ? $"Claim day {G.CalendarNextDay}" : "Claimed · come back tomorrow";
            if (!pin && Ui.Button(Ui.ToRect(L.Claim), label, Ui.Kind.Primary, 15, can)) ClaimCalendarNow();
            Scroller.End();
            if (pin && Ui.Button(new Rect(area.x + L.Claim.X, area.yMax - claimH - 6, L.Claim.W, claimH), label, Ui.Kind.Primary, 15, can)) ClaimCalendarNow();
        }

        void CalendarCell(Rect r, int day)
        {
            bool claimed = day <= G.S.loginDay, today = G.LoginAvailable && day == G.S.loginDay + 1;
            var ms = Calendar.MilestoneOn(day);
            var hero = ms != null ? Hero(ms.Hero) : null;
            Color edge = today ? Palette.TrimHi : hero != null ? Palette.Rarity(hero.Rarity) : Palette.Line;
            // A plain rounded cell: the painted small-card frame put its corner art on the day number and "Claimed" (run 46810313185).
            Ui.Round(r, claimed ? Palette.CardAlt : Palette.Card, edge, 8);
            if (today) { Ui.Round(new Rect(r.x - 2, r.y - 2, r.width + 4, 3), Palette.TrimHi, null, 1); Ui.Round(new Rect(r.x - 2, r.yMax - 1, r.width + 4, 3), Palette.TrimHi, null, 1); Ui.Round(new Rect(r.x - 2, r.y, 3, r.height), Palette.TrimHi, null, 1); Ui.Round(new Rect(r.xMax - 1, r.y, 3, r.height), Palette.TrimHi, null, 1); } // the thick "today" frame
            float line = Mathf.Min(16, r.height / 3.3f);
            Ui.Text(new Rect(r.x + 5, r.y + 2, r.width - 10, line), day.ToString(), 11, claimed ? Palette.Dim : Palette.Text, FontStyle.Bold);
            var mid = new Rect(r.x + 3, r.y + 2 + line, r.width - 6, r.height - 4 - line * 2);
            if (hero != null)
            {
                float th = Mathf.Min(mid.height, 22);
                bool face = Portraits.Thumb(new Rect(r.x + r.width - th - 6, r.y + 4, th, th), hero.Id, Palette.Rarity(hero.Rarity));
                Ui.Text(mid, hero.ShortName, 11, Palette.Rarity(hero.Rarity), FontStyle.Bold, TextAnchor.MiddleCenter);
                if (!face) Icons.Draw(new Rect(r.xMax - 18, r.y + 4, 12, 12), Icon.Crown, Palette.Rarity(hero.Rarity));
            }
            else DrawRewardParts(mid, Calendar.CellReward(day), 12, claimed ? Palette.Dim : Palette.Text);
            var foot = new Rect(r.x + 3, r.yMax - line - 2, r.width - 6, line);
            if (claimed)
            {
                Icons.Draw(new Rect(foot.x + 2, foot.center.y - 5, 10, 10), Icon.Check, Palette.Good);
                Ui.Text(new Rect(foot.x + 14, foot.y, foot.width - 14, foot.height), "Claimed", 11, Palette.Good);
            }
            else if (today) Ui.Text(foot, "Today", 11, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleCenter);
            else if (hero != null) Ui.Text(foot, hero.Rarity.ToString(), 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
        }

        // The next milestone hero: portrait, name, rarity and role, and "in 18 days" (or "after the last milestone").
        void CalendarPanel(Rect r)
        {
            Ui.Card(r);
            var inner = Ui.CardContent(r);
            var m = G.CalendarNextMilestone;
            var hero = m != null ? Hero(m.Hero) : null;
            if (hero == null)
            {
                Ui.Text(new Rect(inner.x + 4, inner.y, inner.width - 8, inner.height), "Every milestone hero is yours. Each page of 30 days still pays its rewards, with a Radiant Shard and a Skill Tome on day 30.", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft, true);
                return;
            }
            bool tall = inner.height >= 140;
            float ph = tall ? Mathf.Min(96, inner.height - 70) : Mathf.Min(64, inner.height - 8), pw = ph * 0.75f;
            var pic = tall ? new Rect(inner.center.x - pw / 2, inner.y + 4, pw, ph) : new Rect(inner.x + 4, inner.center.y - ph / 2, pw, ph);
            if (!Portraits.Card(pic, hero.Id, Palette.Rarity(hero.Rarity))) Ui.ElementBadge(new Rect(pic.center.x - 16, pic.center.y - 16, 32, 32), hero.Element, Palette.Rarity(hero.Rarity));
            int days = G.DaysUntil(m);
            string when = days == 0 ? "Today" : days == 1 ? "Tomorrow" : $"In {days} days";
            var tx = tall ? new Rect(inner.x + 4, pic.yMax + 6, inner.width - 8, 18) : new Rect(pic.xMax + 10, inner.y + 4, inner.xMax - pic.xMax - 14, 18);
            TextAnchor a = tall ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            Ui.Text(tx, $"Day {m.Day} hero · {when}", 12, Palette.TrimHi, FontStyle.Bold, a); tx.y += 19;
            Ui.Text(tx, hero.Name, 14, Palette.Rarity(hero.Rarity), FontStyle.Bold, a); tx.y += 19;
            Ui.Text(tx, $"{hero.Rarity} · {hero.Element} · {RoleName(hero.Role)}", 12, Palette.Dim, FontStyle.Normal, a);
            if (!tall && tx.yMax + 20 <= inner.yMax) { tx.y += 19; Ui.Text(tx, "Days logged in count, not a streak.", 11, Palette.Dim, FontStyle.Normal, a); }
        }

        void ClaimCalendarNow()
        {
            var c = G.ClaimCalendar();
            if (c == null) return;
            Save(); Sound.I?.Play("coin");
            if (c.Hero != null)
            {
                var t = Hero(c.Hero.id);
                InfoModal($"Day {c.Day}: {t.ShortName} joins you", 250, b =>
                {
                    float ph = 110, pw = ph * 0.75f;
                    if (!Portraits.Card(new Rect(b.center.x - pw / 2, b.y + 4, pw, ph), t.Id, Palette.Rarity(t.Rarity))) Ui.ElementBadge(new Rect(b.center.x - 18, b.y + 40, 36, 36), t.Element);
                    Ui.Text(new Rect(b.x, b.y + ph + 12, b.width, 40), $"{t.Name}, {t.Rarity} {t.Element} {RoleName(t.Role)}, a login calendar milestone hero.", 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                    if (ModalFooter(b, "Welcome")) CloseModal();
                });
            }
            else Toast($"Day {c.Day}: {c.Reward} · +{Renown.Login} Renown");
        }

        // ---------- Renown ----------
        void OpenRenown() { _renownX = -1; _renownScroll = Vector2.zero; Go(ScreenId.Renown); }

        void DrawRenown(Rect area)
        {
            var L = CalendarLayout.Renown(Ui.ToBox(new Rect(0, 0, area.width, area.height)), Ui.Tap);
            float sourcesH = 9 * 20 + 40;
            _renownScroll = Scroller.Begin(area, _renownScroll, L.ContentH + sourcesH);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), "Renown")) GoBack();
            int lv = G.RenownLevel; var (have, need) = G.RenownProgress;
            var badge = Ui.ToRect(L.Badge);
            Ui.Panel(new Rect(badge.x - 6, badge.y - 4, badge.width + 12, L.Bar.YMax - badge.y + 12)); // readable over the 3D team
            Ui.Text(new Rect(badge.x, badge.y, badge.width * 0.5f, badge.height), $"Level {lv}", 20, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(badge.x + badge.width * 0.5f, badge.y, badge.width * 0.5f, badge.height), $"{have:N0} / {need:N0} to level {lv + 1}", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleRight);
            Ui.Bar(Ui.ToRect(L.Bar), need > 0 ? have / (float)need : 0, Palette.Gold);

            // The strip: every 5 levels, scrolled to the next reward; arrows page it (48 dp targets at both ends).
            int top = G.RenownStripTop, count = top / Renown.RewardEvery;
            int next = 0; for (int i = 0; i < count; i++) { int l = (i + 1) * Renown.RewardEvery; if (!G.RenownClaimed(l)) { next = i; break; } }
            float maxX = Mathf.Max(0, count * (L.CardW + L.Gap) - L.Gap - L.Strip.W);
            if (_renownX < 0) _renownX = Mathf.Min(maxX, L.ScrollFor(next, count));
            var strip = Ui.ToRect(L.Strip);
            GUI.BeginGroup(new Rect(strip.x - 6, strip.y - 4, strip.width + 12, strip.height + 8)); // room for the cards' painted frames
            for (int i = 0; i < count; i++)
            {
                var c = L.Card(i, _renownX); var cr = new Rect(c.X - L.Strip.X + 6, 4, c.W, c.H);
                if (cr.xMax < 6.5f || cr.x > strip.width + 5.5f) continue; // whole cards only
                RenownCard(cr, (i + 1) * Renown.RewardEvery);
            }
            GUI.EndGroup();
            float aw = Mathf.Max(44, Ui.Tap), step = (L.CardW + L.Gap) * 3;
            var row = new Rect(strip.x, strip.yMax + 6, strip.width, aw);
            if (Ui.Button(new Rect(row.x, row.y, aw * 1.6f, aw), "Earlier", Ui.Kind.Secondary, 13, _renownX > 0)) _renownX = Mathf.Max(0, _renownX - step);
            if (Ui.Button(new Rect(row.xMax - aw * 1.6f, row.y, aw * 1.6f, aw), "Later", Ui.Kind.Secondary, 13, _renownX < maxX)) _renownX = Mathf.Min(maxX, _renownX + step);
            int ready = G.RenownReadyCount;
            Ui.Text(new Rect(row.x + aw * 1.6f + 8, row.y, row.width - aw * 3.2f - 16, aw), ready > 0 ? $"{ready} reward{(ready == 1 ? "" : "s")} ready" : "A reward every 5 levels", 12, ready > 0 ? Palette.TrimHi : Palette.Dim, FontStyle.Bold, TextAnchor.MiddleCenter);

            // Where Renown comes from (once a day or once ever, so replaying a stage all night earns nothing more).
            float y = row.yMax + 12;
            Ui.Panel(new Rect(strip.x - 6, y - 4, strip.width + 12, 24 + 8 * 20 + 12)); // readable over the 3D team
            Ui.Text(new Rect(strip.x + 4, y, strip.width - 8, 20), "How to earn Renown", 14, Palette.Text, FontStyle.Bold); y += 24;
            var src = new (string what, string amount)[]
            {
                ("Daily quest · finish all", $"{Renown.DailyQuest} · {Renown.DailyAll}"), ("Daily login", $"{Renown.Login}"),
                ("Weekly quest · finish all", $"{Renown.WeeklyQuest} · {Renown.WeeklyAll}"), ("Monthly quest · finish all", $"{Renown.MonthlyQuest} · {Renown.MonthlyAll}"),
                ("Campaign first clear (boss)", $"{Renown.FirstClear} ({Renown.FirstClearBoss})"), ("Hard first clear", $"{Renown.HardClear}"),
                ("Achievement claimed", $"{Renown.Achievement}"), ($"Battle win (first {Renown.WinCapPerDay} a day)", $"{Renown.Win}"),
            };
            foreach (var (what, amount) in src)
            {
                Ui.Text(new Rect(strip.x + 6, y, strip.width - 96, 20), what, 12, Palette.Text);
                Ui.Text(new Rect(strip.xMax - 88, y, 80, 20), amount, 12, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleRight);
                y += 20;
            }
            Scroller.End();
        }

        void RenownCard(Rect r, int level)
        {
            var rw = Renown.RewardAt(level);
            bool claimed = G.RenownClaimed(level), ready = G.RenownReady(level), locked = !claimed && !ready;
            Ui.SmallCard(r, claimed ? Palette.CardAlt : Palette.Card, ready ? Palette.TrimHi : Palette.Line, 10);
            var inner = new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 12);
            Ui.Text(new Rect(inner.x, inner.y, inner.width, 22), $"Lv {level}", 15, locked ? Palette.Dim : Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleCenter);
            // The reward as words (wrapping), one item a line: "10,000 gold" / "1 Skill Tome".
            var lines = RewardParts(rw);
            float ly = inner.y + 24;
            foreach (var (cur, _) in lines)
            {
                string word = cur switch
                {
                    // Short words beside the item's icon ("2 Mystic"): three cards fit the column without cutting text.
                    Icons.Cur.Gold => $"{rw.Gold:N0} gold", Icons.Cur.WornShard => $"{rw.Common} Worn",
                    Icons.Cur.MysticShard => $"{rw.Mystic} Mystic", Icons.Cur.RadiantShard => $"{rw.Radiant} Radiant",
                    Icons.Cur.Tome => $"{rw.Tome} {TomeName(rw.Tome)}", _ => $"{rw.Essence} essence",
                };
                Icons.Currency(new Rect(inner.x, ly + 2, 14, 14), cur);
                Ui.Text(new Rect(inner.x + 17, ly, inner.width - 17, 18), word, 11, locked ? Palette.Dim : Palette.Text);
                ly += 19;
            }
            float bh = Mathf.Max(44, Ui.Tap);
            var foot = new Rect(inner.x, inner.yMax - bh, inner.width, bh);
            if (ready)
            {
                if (Ui.Button(foot, "Claim", Ui.Kind.Primary, 13))
                {
                    var got = G.ClaimRenown(level);
                    if (got != null) { Save(); Sound.I?.Play("coin"); Toast($"Renown level {level}: {got}"); }
                }
            }
            else if (claimed)
            {
                Icons.Draw(new Rect(foot.center.x - 36, foot.center.y - 6, 12, 12), Icon.Check, Palette.Good);
                Ui.Text(new Rect(foot.center.x - 20, foot.y, 60, foot.height), "Claimed", 12, Palette.Good);
            }
            else
            {
                Icons.Draw(new Rect(foot.center.x - 32, foot.center.y - 6, 12, 12), Icon.Lock, Palette.Dim);
                Ui.Text(new Rect(foot.center.x - 16, foot.y, 56, foot.height), "Locked", 12, Palette.Dim);
            }
        }

        // The Home header badge: "Renown" over "Lv 12", a thin bar, and the count of rewards ready. Tapping opens Renown.
        void RenownBadge(Rect r)
        {
            int lv = G.RenownLevel; var (have, need) = G.RenownProgress;
            Ui.Round(r, new Color(0.06f, 0.05f, 0.04f, 0.82f), Palette.Trim, 10);
            Ui.Text(new Rect(r.x + 4, r.y + 2, r.width - 8, 14), "Renown", 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
            Ui.Text(new Rect(r.x + 4, r.y + 15, r.width - 8, 18), $"Lv {lv}", 14, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleCenter);
            Ui.Bar(new Rect(r.x + 8, r.yMax - 6, r.width - 16, 3), need > 0 ? have / (float)need : 0, Palette.Gold);
            Ui.Badge(new Vector2(r.xMax + 2, r.y - 6), G.RenownReadyCount); // on the corner, clear of "Renown" (it hid the n: run 46819276003)
            var hit = new Rect(r.x, r.center.y - Mathf.Max(r.height, Ui.Tap) / 2, r.width, Mathf.Max(r.height, Ui.Tap)); // 48 dp target
            if (Ui.Button(hit, "", Ui.Kind.Ghost)) OpenRenown();
        }
        // The landscape Home row (right column): level, bar, the next reward, and the ready count.
        const float RenownRowH = 50, RenownBadgeW = 64;
        void RenownRow(Rect r)
        {
            Ui.Card(r);
            int lv = G.RenownLevel; var (have, need) = G.RenownProgress;
            int nextLv = (lv / Renown.RewardEvery + 1) * Renown.RewardEvery;
            Ui.Text(new Rect(r.x + 14, r.y + 5, r.width - 80, 22), $"Renown Lv {lv}", 15, Palette.TrimHi, FontStyle.Bold);
            Ui.Bar(new Rect(r.x + 14, r.y + 28, r.width - 80, 4), need > 0 ? have / (float)need : 0, Palette.Gold);
            Ui.Text(new Rect(r.x + 14, r.y + 32, r.width - 80, 16), $"Lv {nextLv}: {Renown.RewardAt(nextLv)}", 11, Palette.Dim);
            Icons.Draw(new Rect(r.xMax - 32, r.center.y - 8, 16, 16), Icon.Next, Palette.Dim);
            Ui.Badge(new Vector2(r.xMax - 52, r.center.y), G.RenownReadyCount);
            if (Ui.Button(r, "", Ui.Kind.Ghost)) OpenRenown();
        }
    }
}
