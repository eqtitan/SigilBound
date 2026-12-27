// Login calendar and Renown screens (PLAN step 156 stage R2; RETENTION.md sections 6.2 and 6.4). Rules in
// Core/CalendarRenown.cs, layout in Core/CalendarLayout.cs (checked at every display shape in Tests~ RetentionTests).
// Every state has an icon and a word (claimed: a check and "Claimed"; today: a thick frame and "Today"; ready: "Claim";
// locked: a lock and "Lv 25"), never colour alone. A claimed milestone cell keeps the hero's name in its foot and shows the
// check beside the day number.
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
        // The UTC day the calendar last opened by itself (PopupQueue.CalendarDue), kept on this device so a relaunch the same
        // day does not open it again (owner 2026-12-04: once a day, only while today's reward is unclaimed).
        const string KCalendarAuto = "sb_calendar_auto_day";
        string _calendarAutoDay;
        string CalendarAutoDay
        {
            get => _calendarAutoDay ??= PlayerPrefs.GetString(KCalendarAuto, "");
            set { _calendarAutoDay = value; PlayerPrefs.SetString(KCalendarAuto, value); PlayerPrefs.Save(); }
        }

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
        // Draws the parts centred on one line inside r, or one a row when one line would not fit (Core
        // CalendarLayout.RewardRows; widths measured with the real font, so an icon never sits on an amount).
        static void DrawRewardParts(Rect r, Reward rw, int size, Color text)
        {
            var parts = RewardParts(rw);
            if (parts.Count == 0) return;
            float icon = Mathf.Min(14, r.height), gap = 4;
            float[] tw = parts.Select(p => (float)Ui.MeasureText(p.amount, size) + 1).ToArray();
            var rows = CalendarLayout.RewardRows(Ui.ToBox(r), parts.Count, tw, ref icon, ref gap, out bool two);
            if (two) icon = Mathf.Min(icon, r.height / parts.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                var b = Ui.ToRect(rows[i]);
                Icons.Currency(new Rect(b.x, b.center.y - icon / 2, icon, icon), parts[i].cur);
                Ui.Text(new Rect(b.x + icon + 2, b.y, tw[i] + 2, b.height), parts[i].amount, size, text, FontStyle.Bold);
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
            // One line on the button at every width (QA r2 S4-2: "tomorrow" wrapped below the plate).
            float lw = UiLayout.LabelRoom(L.Claim, false) - 8;   // the button's own label room (QA r3 N3: W - 40 wrapped on the 4:3 tablet)
            const string claimedFull = "Claimed · come back tomorrow";
            string label = can ? $"Claim day {G.CalendarNextDay}" : Ui.FitSize(claimedFull, lw, 15, 12, true) > 12 ? claimedFull : "Claimed · back tomorrow";
            int lpx = Ui.FitSize(label, lw, 15, 11, true);
            if (!pin && Ui.Button(Ui.ToRect(L.Claim), label, Ui.Kind.Primary, lpx, can)) ClaimCalendarNow();
            Scroller.End();
            if (pin) ScrollFade(view, _calendarScroll.y, L.Claim.Y - 6);   // more days below the fold (QA r3 N7)
            if (pin && Ui.Button(new Rect(area.x + L.Claim.X, area.yMax - claimH - 6, L.Claim.W, claimH), label, Ui.Kind.Primary, lpx, can)) ClaimCalendarNow();
        }

        void CalendarCell(Rect r, int day)
        {
            bool claimed = day <= G.S.loginDay, today = G.LoginAvailable && day == G.S.loginDay + 1;
            var ms = Calendar.MilestoneOn(day);
            var hero = ms != null ? Hero(ms.Hero) : null;
            Color edge = today ? Palette.TrimHi : hero != null ? Palette.Rarity(hero.Rarity) : Palette.Line;
            // The painted small-card frame like the other cards, at a thin scale and inside the cell (L172: drawn around a
            // small cell, the frame covered its text); everything sits in the bands inside the frame (Core CalendarLayout.Cell).
            Ui.Round(r, claimed ? Palette.CardAlt : Palette.Card, edge, 8);
            Skin.DrawFrame(r, "card_small", CalendarLayout.CellFrameK, false);
            if (today) { Ui.Round(new Rect(r.x - 2, r.y - 2, r.width + 4, 3), Palette.TrimHi, null, 1); Ui.Round(new Rect(r.x - 2, r.yMax - 1, r.width + 4, 3), Palette.TrimHi, null, 1); Ui.Round(new Rect(r.x - 2, r.y, 3, r.height), Palette.TrimHi, null, 1); Ui.Round(new Rect(r.xMax - 1, r.y, 3, r.height), Palette.TrimHi, null, 1); } // the thick "today" frame
            var c = CalendarLayout.Cell(Ui.ToBox(r), Ui.CardBorder);
            Rect top = Ui.ToRect(c.Top), mid = Ui.ToRect(c.Mid), foot = Ui.ToRect(c.Foot);
            Ui.Text(top, day.ToString(), 11, claimed ? Palette.Dim : Palette.Text, FontStyle.Bold);
            if (hero != null)
            {
                // A milestone: the portrait in the middle band, the name in the foot (never on the portrait: stage 13 gate),
                // and the state beside the day number (a check when claimed, "Today" on its day).
                float th = Mathf.Min(mid.height, mid.width - 4);
                if (!Portraits.Thumb(new Rect(mid.center.x - th / 2, mid.center.y - th / 2, th, th), hero.Id, Palette.Rarity(hero.Rarity)))
                    Icons.Draw(new Rect(mid.center.x - 7, mid.center.y - 7, 14, 14), Icon.Crown, Palette.Rarity(hero.Rarity));
                if (claimed) Icons.Draw(new Rect(top.xMax - 11, top.center.y - 5, 10, 10), Icon.Check, Palette.Good);
                else if (today) Ui.Text(new Rect(top.x + 14, top.y, top.width - 14, top.height), "Today", 11, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleRight);
                Ui.Text(foot, hero.ShortName, 11, claimed ? Palette.Dim : Palette.Rarity(hero.Rarity), FontStyle.Bold, TextAnchor.MiddleCenter);
                return;
            }
            DrawRewardParts(mid, Calendar.CellReward(day), 12, claimed ? Palette.Dim : Palette.Text);
            if (claimed)
            {
                // Check and word side by side in the foot; on a narrow cell (4:3 tablet landscape, where the hero panel takes
                // 180 units) the word would cut there, so the check moves up beside the day number, as on milestone tiles,
                // and the word gets the whole foot (L386).
                if (Ui.FitsAtFloor("Claimed", foot.width - 12, 11))
                {
                    Icons.Draw(new Rect(foot.x + 1, foot.center.y - 5, 10, 10), Icon.Check, Palette.Good);
                    Ui.Text(new Rect(foot.x + 12, foot.y, foot.width - 12, foot.height), "Claimed", 11, Palette.Good);
                }
                else
                {
                    Icons.Draw(new Rect(top.xMax - 11, top.center.y - 5, 10, 10), Icon.Check, Palette.Good);
                    Ui.Text(foot, "Claimed", 11, Palette.Good, FontStyle.Normal, TextAnchor.MiddleCenter);
                }
            }
            else if (today) Ui.Text(foot, "Today", 11, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        // The next milestone hero: portrait, when it comes, name, rarity, element and role; on a tall panel (wide screens,
        // tablets) also its ultimate, the rule ("days logged in, not a streak") and the milestone after it.
        void CalendarPanel(Rect r)
        {
            // The painted card frame reaches past its rect: move the rect in by that much so the corner ornaments stay on
            // screen and off the last column of day cells (QA r3 N5).
            float reach = Skin.FrameReach(r, "card").Out;
            r = new Rect(r.x + reach, r.y, Mathf.Max(0, r.width - 2 * reach), r.height);
            Ui.Card(r);
            var inner = Ui.CardContent(r);
            var m = G.CalendarNextMilestone;
            var hero = m != null ? Hero(m.Hero) : null;
            if (hero == null)
            {
                Ui.Text(new Rect(inner.x + 4, inner.y, inner.width - 8, inner.height), "Every milestone hero is yours. Each page of 30 days still pays its rewards, with a Radiant Shard and a Skill Tome on day 30.", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft, true);
                return;
            }
            // Every line is planned before drawing (Core CalendarLayout.Panel; L386): required lines wrap onto their own rows
            // instead of being cut, the portrait takes the height left, and a line with no room is counted, not silently lost.
            int days = G.DaysUntil(m);
            var after = Calendar.Milestones.FirstOrDefault(x => x.Day > m.Day);
            var afterHero = after != null ? Hero(after.Hero) : null;
            var content = new CalendarLayout.PanelContent
            {
                Day = m.Day, When = days == 0 ? "Today" : days == 1 ? "Tomorrow" : $"In {days} days", Name = hero.Name, ShortName = hero.ShortName,
                Rarity = new[] { hero.Rarity.ToString(), hero.Element.ToString(), RoleName(hero.Role) },
                Ultimate = hero.Skills?.LastOrDefault(k => k.Cooldown > 0)?.Name, AfterName = afterHero?.ShortName, AfterDay = after?.Day ?? 0,
            };
            var plan = CalendarLayout.Panel(inner.width, inner.height, content, (t, px, bold) => Ui.FloorWidth(t, px, bold ? FontStyle.Bold : FontStyle.Normal));
            bool tall = plan.Tall;
            float ph = plan.Portrait, pw = ph * 0.75f;
            var pic = tall ? new Rect(inner.center.x - pw / 2, inner.y + 4, pw, ph) : new Rect(inner.x + 4, inner.center.y - ph / 2, pw, ph);
            if (!Portraits.Card(pic, hero.Id, Palette.Rarity(hero.Rarity))) Ui.ElementBadge(new Rect(pic.center.x - 16, pic.center.y - 16, 32, 32), hero.Element, Palette.Rarity(hero.Rarity));
            var tx = tall ? new Rect(inner.x + 4, pic.yMax + 6, plan.TextW, 18) : new Rect(pic.xMax + 10, inner.y + 2, plan.TextW, 18);
            TextAnchor a = tall ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            foreach (var row in plan.Rows)
            {
                Color col = row.Kind switch
                {
                    CalendarLayout.PanelLine.Head => Palette.TrimHi, CalendarLayout.PanelLine.Name => Palette.Rarity(hero.Rarity),
                    CalendarLayout.PanelLine.Ultimate => Palette.Text, _ => Palette.Dim,
                };
                Ui.Text(tx, row.Text, row.Size, col, row.Bold ? FontStyle.Bold : FontStyle.Normal, a);
                tx.y += row.Advance;
            }
            if (Event.current.type == EventType.Repaint) { CalPanelLines = plan.Rows.Count; CalPanelDropped = plan.Dropped; CalPanelPortrait = ph; }
        }

        // The milestone panel at its last draw: rows drawn, required rows with no room, portrait height (the matrix tour logs
        // them as SBCALPANEL; a dropped row, or no panel measured at all, is BROKEN: L386).
        public static int CalPanelLines = -1, CalPanelDropped = -1; public static float CalPanelPortrait = -1;

        // The milestone pop-up's hero line at its last draw: the height of its box above Welcome, and the ink that did
        // not fit it (the tours log both as SBPOPUP; under 18 units of room or any overflow is BROKEN).
        public static float MilestoneRoom = -1, MilestoneOverflow = -1;

        void ClaimCalendarNow()
        {
            var c = G.ClaimCalendar();
            if (c == null) return;
            Save(); Sound.I?.Play(UiAudio.CalendarClaim(c.Hero != null));   // a milestone hero gets the bigger claim (Core/UiAudio)
            if (c.Hero != null)
            {
                var t = Hero(c.Hero.id);
                // 300 tall: on a narrow phone the hero line wraps to two rows, and at 250 the second row sat under Welcome
                // (stage 13 art gate r3). The line's box is the room between the portrait and the button, whatever the tap size.
                InfoModal($"Day {c.Day}: {t.ShortName} joins you", 300, b =>
                {
                    float ph = 110, pw = ph * 0.75f;
                    if (!Portraits.Card(new Rect(b.center.x - pw / 2, b.y + 4, pw, ph), t.Id, Palette.Rarity(t.Rarity))) Ui.ElementBadge(new Rect(b.center.x - 18, b.y + 40, 36, 36), t.Element);
                    float foot = b.yMax - Mathf.Max(44, Ui.Tap);   // top of ModalFooter's button
                    var line = new Rect(b.x, b.y + ph + 12, b.width, foot - 6 - (b.y + ph + 12));
                    string blurb = $"{t.Name}, {t.Rarity} {t.Element} {RoleName(t.Role)}, a login calendar milestone hero.";
                    Ui.Text(line, blurb, 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                    if (Event.current.type == EventType.Repaint) { MilestoneRoom = line.height; MilestoneOverflow = Ui.WrapOverflow(line, blurb, 13, FontStyle.Normal, TextAnchor.UpperCenter); }
                    if (ModalFooter(b, "Welcome")) { CloseModal(); EventClaimNotes(c); HuntClaimNotes(c); } // a Hunt hero on the same day comes next
                });
            }
            else { RewardToast($"Day {c.Day}: {c.Reward} · +{Renown.Login} Renown", c.Reward, new Rect(Ui.W / 2 - 40, Ui.H / 2 - 20, 80, 40)); EventClaimNotes(c); HuntClaimNotes(c); }   // the reward banner and coins (build 715 review)
        }

        // ---------- Renown ----------
        void OpenRenown() { _renownX = -1; _renownScroll = Vector2.zero; Go(ScreenId.Renown); }

        void DrawRenown(Rect area)
        {
            // Landscape: the level and the reward strip on the left, how to earn Renown beside them.
            bool wide = Ui.Landscape; float pageW = Mathf.Min(area.width, 1120), px = (area.width - pageW) / 2, leftW = wide ? Mathf.Round(pageW * 0.56f) : area.width;
            var L = CalendarLayout.Renown(Ui.ToBox(new Rect(wide ? px : 0, 0, leftW, area.height)), Ui.Tap);
            float sourcesH = 9 * 20 + 40;
            Ui.SlimCards = wide;
            _renownScroll = Scroller.Begin(area, _renownScroll, wide ? Mathf.Max(L.ContentH + Mathf.Max(44, Ui.Tap) + 8, L.Badge.Y + sourcesH + 12) : L.ContentH + sourcesH);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), "Renown")) GoBack();
            int lv = G.RenownLevel; var (have, need) = G.RenownProgress;
            var badge = Ui.ToRect(L.Badge);
            // Panels sit far enough in that their painted corners stay on screen, and text sits inside the gold inner edge
            // (stage 13 gate: corners clipped at the portrait edge, "50 / 275 to level 6" on the frame line on desktop).
            var lvPanel = RenownPanel(new Rect(badge.x, badge.y - 4, badge.width, L.Bar.YMax - badge.y + 12), area.x, out var lvIn);
            Ui.Text(new Rect(lvIn.x, badge.y, lvIn.width * 0.45f, badge.height), $"Level {lv}", 20, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(lvIn.x + lvIn.width * 0.45f, badge.y, lvIn.width * 0.55f, badge.height), $"{have:N0} / {need:N0} to level {lv + 1}", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleRight);
            // The bar on a visible empty track (a bronze edge around a lighter well), so the part still to earn reads too.
            var bar = new Rect(lvIn.x, L.Bar.Y, lvIn.width, L.Bar.H);
            Ui.Round(new Rect(bar.x - 1, bar.y - 1, bar.width + 2, bar.height + 2), Palette.Bronze, null, 4);
            Ui.Bar(bar, need > 0 ? have / (float)need : 0, Palette.Gold, Palette.Hex("#3b3026"));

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
            // Between the arrows, on its own plate: the 3D team behind showed through and crossed the words (stage 13 gate).
            var mid = new Rect(row.x + aw * 1.6f + 8, row.y + 6, row.width - aw * 3.2f - 16, aw - 12);
            Ui.Round(mid, new Color(Palette.Well.r, Palette.Well.g, Palette.Well.b, Ui.HudBacking), Palette.Line, 8);
            Ui.Text(new Rect(mid.x + 6, mid.y, mid.width - 12, mid.height), ready > 0 ? $"{ready} reward{(ready == 1 ? "" : "s")} ready" : "A reward every 5 levels", 12, ready > 0 ? Palette.TrimHi : Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);

            // Where Renown comes from (once a day or once ever, so replaying a stage all night earns nothing more).
            float y = wide ? badge.y : row.yMax + 12;
            RenownPanel(wide ? new Rect(px + leftW + 4, y - 4, pageW - leftW - 16, 24 + 8 * 20 + 20) : new Rect(strip.x, y - 4, strip.width, 24 + 8 * 20 + 12), area.x, out var srcIn); // readable over the 3D team
            Ui.Text(new Rect(srcIn.x, y, srcIn.width, 20), "How to earn Renown", 14, Palette.Text, FontStyle.Bold); y += 24;
            var src = new (string what, string amount)[]
            {
                ("Daily quest · finish all", $"{Renown.DailyQuest} · {Renown.DailyAll}"), ("Daily login", $"{Renown.Login}"),
                ("Weekly quest · finish all", $"{Renown.WeeklyQuest} · {Renown.WeeklyAll}"), ("Monthly quest · finish all", $"{Renown.MonthlyQuest} · {Renown.MonthlyAll}"),
                ("Campaign first clear (boss)", $"{Renown.FirstClear} ({Renown.FirstClearBoss})"), ("Hard first clear", $"{Renown.HardClear}"),
                ("Achievement claimed", $"{Renown.Achievement}"), ($"Battle win (first {Renown.WinCapPerDay} a day)", $"{Renown.Win}"),
            };
            foreach (var (what, amount) in src)
            {
                Ui.Text(new Rect(srcIn.x, y, srcIn.width - 74, 20), what, 12, Palette.Text);
                Ui.Text(new Rect(srcIn.xMax - 70, y, 70, 20), amount, 12, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleRight);
                y += 20;
            }
            Scroller.End();
            Ui.SlimCards = false;
        }

        // A plain painted panel for want (x and width, in the scroll view's coordinates, whose left edge is ox on screen),
        // moved in so its frame stays on screen; inner: where text may go.
        Rect RenownPanel(Rect want, float ox, out Rect inner)
        {
            var (reachOut, reachIn) = Skin.FrameReach(want);
            var sc = Ui.SafeContent(0); sc.x -= ox;
            float x0 = Mathf.Max(want.x, Mathf.Max(Ui.Left - ox, sc.x) + reachOut), x1 = Mathf.Min(want.xMax, Mathf.Min(Ui.Left - ox + Ui.FullW, sc.xMax) - reachOut);
            var r = new Rect(x0, want.y, x1 - x0, want.height);
            Ui.Panel(r);
            inner = new Rect(r.x + reachIn, r.y, r.width - 2 * reachIn, r.height);
            return r;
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
                // Centred as a pair: at the card's edge the picture sat on its frame.
                float pw = Mathf.Min(inner.width, 18 + Ui.Label(11).CalcSize(new GUIContent(word)).x + 1), px = inner.center.x - pw / 2;
                Icons.Currency(new Rect(px, ly + 2, 14, 14), cur);
                Ui.Text(new Rect(px + 18, ly, pw - 18 + 2, 18), word, 11, locked ? Palette.Dim : Palette.Text);
                ly += 19;
            }
            float bh = Mathf.Max(44, Ui.Tap);
            var foot = new Rect(inner.x, inner.yMax - bh, inner.width, bh);
            if (ready)
            {
                if (Ui.Button(foot, "Claim", Ui.Kind.Primary, 13))
                {
                    var got = G.ClaimRenown(level);
                    if (got != null) { Save(); Sound.I?.Play(UiAudio.RewardM); Toast($"Renown level {level}: {got}"); }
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

        // The top bar's profile chip (owner 2026-12-04: Renown sits next to the currencies, not on Home): "Lv 12", a thin bar
        // and the count of level rewards ready. A tap opens Renown (levels, rewards, where Renown comes from).
        // The Renown chip at the start of the top bar (width from Core/TopBarFit). Condensed, it drops the crown and keeps
        // "Lv 5". The red ready count sits on the chip's top-right corner, inside the bar, so the screen edge never cuts it.
        void RenownChip(float x, float y, float w, TopBarLayout fit)
        {
            string text = $"Lv {G.RenownLevel}"; var (have, need) = G.RenownProgress;
            var cr = new Rect(x, y, w, 28);
            if (!TownBare) Ui.Panel(cr, Palette.Well, Palette.Trim, 13);   // over the town: no chip (App.Town.cs)
            if (fit.Level == 0)
            {
                Icons.Draw(new Rect(x + 7, y + 6, 16, 16), Icon.Crown, Palette.TrimHi);
                Ui.Text(new Rect(x + 24, y, w - 30, 26), text, TopBarFit.TextPx, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            else Ui.Text(new Rect(x + 2, y, w - 4, 26), text, TopBarFit.TextPx, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleCenter);
            Ui.Bar(new Rect(x + 8, cr.yMax - 5, w - 16, 2), need > 0 ? have / (float)need : 0, Palette.Gold);
            Ui.Badge(RenownBadgeCentre(cr), G.RenownReadyCount, RenownBadgeH);
            if (Ui.Button(new Rect(x, y - 8, w + fit.Gap, Mathf.Max(44, Ui.Tap)), "", Ui.Kind.Ghost)) OpenRenown();
        }
        // The ready-count badge: 16 tall, its top 1 unit below the bar's top edge (the chip starts 8 below it).
        public const float RenownBadgeH = 16f;
        public static Vector2 RenownBadgeCentre(Rect chip) => new Vector2(chip.xMax - 3, chip.y - 7 + 1 + RenownBadgeH / 2);
    }
}
