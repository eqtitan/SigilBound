// Menu screens (immediate-mode GUI on the 390-point logical canvas).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        const float Pad = 16;
        static float RowW => _colW > 0 ? _colW : Ui.W - Pad * 2;
        static Rect Row(ref float y, float h, float gap = 10) { var r = _colW > 0 ? new Rect(_colX, y, _colW, h) : new Rect(Pad, y, Ui.W - Pad * 2, h); y += h + gap; return r; }

        string HeroLine(HeroSave h)
        {
            var t = Hero(h.id);
            return $"{Ui.ColorTag(Ui.Stars(h.stars), Palette.Gold)}  {t.Name}";   // the level leads the second line (step 138: a long name cut it off)
        }
        string Tag(HeroDef t) => $"{Ui.ColorTag(t.Rarity.ToString(), Palette.Rarity(t.Rarity))} · {Ui.ColorTag(t.Element.ToString(), Palette.Element(t.Element))} · {RoleName(t.Role)}";

        // ---------- intro ----------
        void DrawIntro(Rect area)
        {
            // Title screen: the owner's citadel painting behind everything (skin "bg_title").
            Ui.Backdrop(new Rect(Ui.Left, 0, Ui.FullW, Ui.H), "bg_title", 0.25f);
            float y = area.y + 20;
            Ui.Heading(new Rect(0, y, Ui.W, 44), "SIGILBOUND", 34, TextAnchor.MiddleCenter); y += 48;
            // A soft dark band so the line reads over the painting's bright sigils.
            float bw = Mathf.Min(Ui.W - 40, 560);
            Ui.Round(new Rect(Ui.W / 2 - bw / 2, y - 2, bw, 44), new Color(0.04f, 0.03f, 0.07f, 0.72f), null, 14);
            Ui.Text(new Rect(30, y, Ui.W - 60, 40), "The Sigil has shattered. Choose the first champion to answer your call.", 14, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter, true);
            if (Ui.Landscape) { IntroCards(new Rect(area.x, y + 48, area.width, area.yMax - y - 48 - 14)); return; }
            // Starter cards 18 apart (their painted frames ran into each other: UI/UX review #19), each with a
            // Choose button; rarity and element as a letter tab and an icon badge, not two coloured words.
            y = area.yMax - 3 * 100 - 30;
            foreach (var id in Starters)
            {
                var t = Hero(id);
                var r = Row(ref y, 82, 18);
                Ui.Card(r);
                Ui.RarityTab(r, t.Rarity, 16);
                // Who they are, first of all: the hero's picture (the player's first choice was three cards of words).
                float cw = Mathf.Max(Ui.Tap * 1.8f, 92), fx = r.x + 78, fw = r.width - cw - 78 - 18;
                HeroFace(new Rect(r.x + 14, r.y + 13, 56, 56), t);
                Ui.ElementBadge(new Rect(r.x + 9, r.y + 8, 20, 20), t.Element);
                Ui.Text(new Rect(fx, r.y + 10, fw, 24), t.Name, 16, Palette.Text, FontStyle.Bold);
                Ui.Text(new Rect(fx, r.y + 34, fw, 18), $"{t.Element} · {RoleName(t.Role)}", 13, Palette.Hex("#d6c7a6"));
                Ui.Text(new Rect(fx, r.y + 52, fw, 18), t.Skills[t.Skills.Length - 1].Name, 12, Palette.Text);
                bool pick = Ui.Button(new Rect(r.xMax - cw - 12, r.center.y - Ui.Tap / 2, cw, Ui.Tap), "Choose", Ui.Kind.Primary, 14);
                if (pick | Ui.Button(r, "", Ui.Kind.Ghost)) StartWithHero(t);
            }
        }
        void StartWithHero(HeroDef t)
        {
            G.StartWith(t.Id); Save(); Go(ScreenId.Home); Tutorial.Start();
            InfoModal("Welcome!", 190, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 60), $"{t.Name} answers your call, joined by Pell and Odo. Summon more heroes with your shards, then fight in the Campaign.", 15, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                if (ModalFooter(b, "Let's go")) CloseModal();
            });
        }
        // Wide: the three heroes side by side, each card their painting with the words on its foot.
        void IntroCards(Rect area)
        {
            const float gap = 18;
            float cw = Mathf.Min(300, (area.width - 2 * Pad - 2 * gap) / 3), x = area.center.x - (3 * cw + 2 * gap) / 2, tap = Mathf.Max(44, Ui.Tap);
            foreach (var id in Starters)
            {
                var t = Hero(id); var r = new Rect(x, area.y, cw, area.height); x += cw + gap;
                Ui.Row(r, Palette.Panel2, Palette.Rarity(t.Rarity));
                var c = Ui.CardInner(r); var art = Portraits.Get(t.Id);
                if (art != null) Ui.Picture(c, art, 0.5f, 0.3f, 0.94f, null);
                float foot = 22 + 18 + 18 + tap + 24;
                Ui.Shade(new Rect(c.x, c.yMax - foot - 46, c.width, foot + 46), 0.97f);
                Ui.ElementBadge(new Rect(c.x + 6, c.y + 6, 26, 26), t.Element);
                Ui.RarityTab(new Rect(c.x, c.y, c.width, 22), t.Rarity, 18);
                float fy = c.yMax - foot;
                Ui.Text(new Rect(c.x + 8, fy, c.width - 16, 24), t.Name, 18, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter); fy += 24;
                Ui.Text(new Rect(c.x + 8, fy, c.width - 16, 18), $"{t.Rarity} · {t.Element} · {RoleName(t.Role)}", 13, Palette.Hex("#e0d6c4"), FontStyle.Normal, TextAnchor.MiddleCenter); fy += 18;
                Ui.Text(new Rect(c.x + 8, fy, c.width - 16, 18), string.Join(" · ", t.Skills.Select(s => s.Name)), 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
                bool pick = Ui.Button(new Rect(c.center.x - 75, c.yMax - tap - 10, 150, tap), "Choose", Ui.Kind.Primary, 16);
                if (pick | Ui.Button(r, "", Ui.Kind.Ghost)) StartWithHero(t);
            }
        }

        // ---------- home ----------
        // Landscape (UX review #2): the team stands in the middle in 3D, daily login and quests on the left, and
        // "Continue Campaign" pinned on the right, always visible (the welcome tip points at it).
        // Portrait (in-house report S4: the cards covered the team): HomeLayout keeps the team's band of the
        // screen clear. Login, quests and achievements fold into a strip of tabs under the title (each with its
        // ready count); a tab opens its card in a sheet under the team's feet; the button stays pinned above the nav.
        public static Rect HomeCta; // where "Continue Campaign" is (the tutorial points at it)
        public static Rect HomeLane; // the space between Home's panels, where the team stands (the tutorial's card keeps to it)
        Vector2 _homeLeftScroll, _homeSheetScroll;
        float _homeShiftX; // compact landscape Home: the menu camera's sideways shift (Arena.MenuShift)
        int _homeTab = -1; // portrait: the open card (0 login, 1 quests, 2 achievements), -1 none

        static Rect R(URect r) => new Rect((float)r.X, (float)r.Y, (float)r.W, (float)r.H);

        void DrawHome(Rect area)
        {
            if (Ui.Landscape) { if (TownBare) DrawTown(area); else DrawHomeWide(area); return; }   // the town (App.Town.cs)
            var lay = HomeLayout.Portrait(new URect(area.x, area.y, area.width, area.height), Ui.H, Ui.Tap, Pad);
            var title = R(lay.title); var strip = R(lay.strip); var sheet = R(lay.sheet); var cta = R(lay.cta);
            LoadingPlaceholder.DrawLineup(Arena != null ? Arena.Cam : null, _lineup); // soft cards where heroes are still loading
            Ui.Heading(new Rect(0, title.y, Ui.W, 36), "SIGILBOUND", 28, TextAnchor.MiddleCenter);
            HomeLane = new Rect(Pad, strip.yMax + 6, Ui.W - 2 * Pad, area.yMax - strip.yMax - 12);
            HomeSubtitleLine(new Rect(0, title.y + 34, Ui.W, 18), 12);   // a slimmer strip, clear of the tab badges below it (proof 47594956817)
            HomeTabs(strip);
            if (_homeTab >= 0 && sheet.height >= 60)
            {
                float content = _homeTab == 1 ? QuestsHeight : _homeTab == 0 ? LoginCardH(sheet.width) : 64;
                var view = new Rect(sheet.x, sheet.y, sheet.width, Mathf.Min(sheet.height, content + 2));
                _homeSheetScroll = Scroller.Begin(view, _homeSheetScroll, content);
                var r = new Rect(0, 0, view.width, content);
                if (_homeTab == 0) LoginCard(r); else if (_homeTab == 1) QuestsCard(r); else AchievementsCard(r);
                Scroller.End();
                if (content > view.height + 1) ScrollFade(view, _homeSheetScroll.y, content);
            }
            else if (_homeTab >= 0) { if (_homeTab == 2) Go(ScreenId.Achievements); else ShowHomeCard(_homeTab); _homeTab = -1; } // no room under the team: a modal
            float ch = Mathf.Max(44, Ui.Tap);
            if (_homeTab < 0 && sheet.height >= ch) HomeChips(new Rect(sheet.x, sheet.yMax - ch, sheet.width, ch)); // Settings / How to play, low and out of the team's way
            HomeContinue(cta);
        }

        // The tab strip: Login, Quests, Achievements, each with what's waiting; the open one is lit.
        void HomeTabs(Rect r)
        {
            int quests = 0, questsDone = 0;
            foreach (var q in DailyQuests) { if (G.QuestClaimed(q.Id)) questsDone++; else if (G.QuestProgress(q.Id) >= q.Goal) quests++; }
            quests += PeriodQuestsReady;   // one Quests entry: the dailies count on the tab, every reward waiting on its dot
            int ach = G.AchReadyCount;
            var tabs = new (string label, int ready)[]
            {
                (G.LoginAvailable ? "Login · Claim" : "Login · Done", G.LoginAvailable ? 1 : 0),
                ($"Quests {questsDone}/{DailyQuests.Length}", quests),
                ("Achievements", ach),
            };
            float g = 6, w = (r.width - g * (tabs.Length - 1)) / tabs.Length;
            // A narrow tab (21:9 portrait, stage 15 QA S4-2: "LOGIN · CLAIM" ran into its frame even at the smallest size) says
            // only "Login"; its gold badge already shows a claim is waiting.
            if (Ui.FitSize(tabs[0].label, w - 2 * Ui.ButtonInset(r.height, Ui.Kind.Chip), 13, Ui.MinText, true) <= Ui.MinText) tabs[0].label = "Login";
            for (int i = 0; i < tabs.Length; i++)
            {
                var b = new Rect(r.x + i * (w + g), r.y, w, r.height);
                if (Ui.Button(b, tabs[i].label, _homeTab == i ? Ui.Kind.ChipOn : Ui.Kind.Chip, 13))
                {
                    _homeTab = _homeTab == i ? -1 : i; _homeSheetScroll = Vector2.zero;
                }
                if (tabs[i].ready > 0)
                {
                    var dot = new Rect(b.xMax - 20, b.y - 6, 22, 18);
                    Ui.Dot(dot, Palette.Gold);
                    Ui.Text(dot, NumText.Of(tabs[i].ready), 11, Palette.Hex("#1a1208"), FontStyle.Bold, TextAnchor.MiddleCenter);
                }
            }
        }

        // A card in a modal, for screens too short to open it under the team.
        void ShowHomeCard(int tab) => InfoModal(tab == 0 ? "Login Calendar" : "Daily Quests", (tab == 0 ? 64 : QuestsHeight) + 80 + Mathf.Max(44, Ui.Tap), b =>
        {
            var r = new Rect(b.x, b.y, b.width, tab == 0 ? 64 : QuestsHeight);
            if (tab == 0) LoginCard(r); else QuestsCard(r);
            if (ModalFooter(b, "Close")) CloseModal();
        });

        void DrawHomeWide(Rect area)
        {
            LoadingPlaceholder.DrawLineup(Arena != null ? Arena.Cam : null, _lineup); // soft cards where heroes are still loading
            // Core/UiLayout.Home: two columns either side of the team at 16:9 and wider; one column on the right
            // (Continue pinned at its foot) on 4:3 tablets and narrow windows, where the middle was 96 units wide.
            var L = UiLayout.Home(Ui.ToBox(area), Ui.Tap, Ui.FullW);
            var mid = Ui.ToRect(L.Title);
            Ui.Heading(new Rect(mid.x - 40, mid.y, mid.width + 80, 40), "SIGILBOUND", 30, TextAnchor.MiddleCenter);
            HomeSubtitleLine(new Rect(mid.x, mid.yMax, mid.width, 22), 13);
            var cta = Ui.ToRect(L.Cta);
            HomeContinue(cta);
            float laneX0 = L.Compact ? L.Team.X + 8 : L.Left.XMax + 6, laneX1 = L.Compact ? L.Team.XMax - 8 : L.Right.X - 6;
            HomeLane = new Rect(laneX0, mid.yMax + 26, laneX1 - laneX0, area.yMax - 8 - (mid.yMax + 26));
            float chipsH = Mathf.Max(44, Ui.Tap);
            // Compact: the menu camera slides so the team stands in the space left of the column (Core/HomeLayout).
            _homeShiftX = L.Compact ? (float)HomeLayout.ShiftFor((L.Team.CenterX - Ui.Left) / Ui.FullW, Ui.FullW / Ui.H) : 0f;
            // The team camera (App.TeamCamera.cs, owner-approved mockup): a bigger team fitted into the gap between the side
            // panels (compact: beside the one column), under the title.
            _teamBox = L.Compact ? NdcBox(L.Team.X + 10, mid.yMax + 28, L.Team.X + L.Team.W - 10, area.yMax - 4)
                                 : NdcBox(L.Left.XMax + 10, mid.yMax + 28, L.Right.X - 10, area.yMax - 4);
            if (L.Compact)
            {
                // One full-height column on the right edge: login, achievements, quests, the help chips (it scrolls
                // only on screens shorter than a 1024x768 window).
                var col = Ui.ToRect(L.Left);
                float lh = LoginCardH(col.width), content = UiLayout.HomeColumnH(DailyQuests.Length, chipsH, lh);
                _homeLeftScroll = Scroller.Begin(col, _homeLeftScroll, content);
                float cy = 0, g = UiLayout.HomeGap;
                LoginCard(new Rect(0, cy, col.width, lh)); cy += lh + g;
                AchievementsCard(new Rect(0, cy, col.width, UiLayout.AchievementsH)); cy += UiLayout.AchievementsH + g;
                float cq = HomeNext.QuestsAllDone(G) ? 84 : UiLayout.QuestsHCompact(DailyQuests.Length, lh);   // rows scroll inside (848)
                QuestsCard(new Rect(0, cy, col.width, cq)); cy += cq + g;
                HomeChips(new Rect(0, cy, col.width, chipsH));
                Scroller.End();
                if (content > col.height + 1) ScrollFade(col, _homeLeftScroll.y, content);
                return;
            }
            var left = Ui.ToRect(L.Left); var right = Ui.ToRect(L.Right);
            // Right: the main call to action at the bottom (pinned), the login reward and achievements above it.
            float ry = right.y;
            float loginH = LoginCardH(right.width);
            LoginCard(new Rect(right.x, ry, right.width, loginH)); ry += loginH + 10;
            if (cta.y - ry >= 58 + 10) AchievementsCard(new Rect(right.x, ry, right.width, 58));

            // Left: the daily quests card takes the column above the help chips (and the achievements, when they move
            // here); its banner and frame stay put and only its rows scroll when it is short (step 138: on the 20:9 phone
            // the whole column scrolled, so the banner slid off under the top bar and the frame was cut).
            float achH = cta.y - ry < 68 ? 68 : 0; // achievements move here when the right column is full
            // All done: the card shrinks to its one line (build 715: the 120-unit floor left a tall empty frame).
            float qh = Mathf.Max(Mathf.Min(120, QuestsHeight), Mathf.Min(QuestsHeight, left.height - chipsH - 10 - achH));
            QuestsCard(new Rect(left.x, left.y, left.width, qh));
            float y = left.y + qh + 10;
            if (achH > 0) { AchievementsCard(new Rect(left.x, y, left.width, 58)); y += achH; }
            HomeChips(new Rect(left.x, y, left.width, chipsH));
        }

        // The line under the title: the next goal while there is one (Core HomeNext.Goal, FTUE change F), tappable, in gold;
        // otherwise the stats. Shrinks to fit one line.
        void HomeSubtitleLine(Rect r, int size)
        {
            var (kind, text, uid) = HomeNext.Goal(G);
            if (kind == GoalKind.None) { Ui.TextOnArt(r, HomeSubtitle(), size, Palette.Text); return; }
            Ui.TextOnArt(r, text, Ui.FitSize(text, r.width - 24, size, 10), Palette.Gold);
            // The tap area stays inside the title block (a taller one would cover the tab strip just below in portrait); the same
            // places are one tap away on the nav, so the line is a shortcut, not the only way.
            float w = Mathf.Min(r.width, Ui.Label(size).CalcSize(new GUIContent(text)).x + 24);
            var hit = new Rect(r.center.x - w / 2, r.y - 4, w, r.height + 6);
            if (Ui.Button(hit, "", Ui.Kind.Ghost)) GoGoal(kind, uid);
        }
        void GoGoal(GoalKind kind, int uid)
        {
            switch (kind)
            {
                case GoalKind.FillTeam: Go(ScreenId.Heroes); break;
                case GoalKind.Unlock: Go(ScreenId.Trials); break;
                case GoalKind.RankUp: OpenHero(uid); break;
                case GoalKind.Essence: Go(ScreenId.Summon); break;
            }
        }
        string HomeSubtitle() => $"Campaign {G.S.cleared}/{TotalStages} · {G.S.heroes.Count} heroes · {G.S.wins} wins";
        float QuestsHeight => HomeNext.QuestsAllDone(G) ? 84 : UiLayout.QuestsH(DailyQuests.Length);   // all done: one line

        void HomeContinue(Rect r)
        {
            HomeCta = r;
            // The best next thing (Core HomeNext: the campaign, then a Titan try, Hard mode, a dungeon run, an arena fight),
            // always on one line: the label shrinks to fit ("CAMPAIGN COMPLETE! REPLAY STAGES" wrapped on the S26+).
            var (_, label, _) = HomeNext.Best(G);
            int px = Ui.FitSize(label, r.width - 40, 17, 11, true);
            if (Ui.Button(r, label, Ui.Kind.Primary, px)) GoNext();
        }
        void GoNext()
        {
            var (kind, _, stage) = HomeNext.Best(G);
            switch (kind)
            {
                case NextKind.Orchard: Go(ScreenId.Orchard); break;   // the Orchard screen opens at the current grove (and the awakening)
                case NextKind.Titan: Go(ScreenId.Titan); break;
                case NextKind.Hard: OpenPrep(stage, false, ScreenId.Home, true); break;
                case NextKind.Dungeons: Go(ScreenId.Trials); Go(ScreenId.Dungeon); break;
                case NextKind.Arena: Go(ScreenId.Trials); Go(ScreenId.ArenaPvp); break;
                case NextKind.Replay: Go(ScreenId.Campaign); break;
                default: OpenPrep(stage, false, ScreenId.Home); break;
            }
        }

        void LoginCard(Rect r)
        {
            Ui.Card(r);
            bool login = G.LoginAvailable;
            float bw = UiLayout.LoginButtonW, bh = Mathf.Min(r.height - 8, Mathf.Max(44, Ui.Tap));
            // The login calendar (stage R2): day N of the days logged in, today's cell, and the next milestone hero.
            // Claimed: a countdown to tomorrow's calendar reward on a grey plate (Home rules, owner's choices 2026-12-02).
            // The card opens the calendar; its button claims today.
            int day = G.CalendarShownDay; var ms = Calendar.MilestoneOn(day); var next = G.CalendarNextMilestone;
            string today = ms != null && Hero(ms.Hero) != null ? Hero(ms.Hero).Name : Calendar.CellReward(day).ToString();
            string soon = next != null && next != ms && Hero(next.Hero) != null ? $" · {Hero(next.Hero).ShortName} in {G.DaysUntil(next)} day{(G.DaysUntil(next) == 1 ? "" : "s")}" : "";
            // Text inside the frame's content rect, left of the button; each line picks the longest wording that fits, so
            // the milestone countdown is never the part cut (stage 13 gate: "Login Calendar · D…", "… · Lucan…").
            var inner = Ui.CardContent(r);
            var cb = new Rect(Mathf.Min(r.xMax - bw - 10, inner.xMax - bw), r.center.y - bh / 2, bw, bh);
            float tx = inner.x + 2, tw = UiLayout.LoginTextW(Ui.ToBox(r), Ui.ToBox(inner));
            Ui.Text(new Rect(tx, r.y + 8, tw, 24), FirstFit(tw, 16, $"Login Calendar · Day {day}", $"Calendar · Day {day}", $"Day {day}"), 16, Palette.Text, FontStyle.Bold);
            string line2;
            if (!login) line2 = HomeNext.LoginWaitLine(G, G.Now());
            else
            {
                string todayShort = ms != null && Hero(ms.Hero) != null ? Hero(ms.Hero).ShortName : RewardShort(Calendar.CellReward(day));
                string soonShort = soon.Length > 0 ? $" · {Hero(next.Hero).ShortName} in {G.DaysUntil(next)}d" : "";
                line2 = FirstFit(tw, 13, today + soon, todayShort + soon, todayShort + soonShort, todayShort);
            }
            // Claimed on a card LoginCardH made tall: the countdown line wraps to two lines under the title (L368).
            if (!login && r.height >= UiLayout.LoginHTall - 0.5f) Ui.Text(new Rect(tx, r.y + 30, tw, inner.yMax - r.y - 26), line2, 13, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            else Ui.Text(new Rect(tx, r.y + 32, tw, 22), line2, 13, Palette.Dim);
            if (login) { if (Ui.Button(cb, "Claim", Ui.Kind.Primary, 14)) ClaimCalendarNow(); }
            else DonePlate(cb, "Claimed", true);
            if (Ui.Button(new Rect(r.x, r.y, cb.x - 4 - r.x, r.height), "", Ui.Kind.Ghost)) OpenCalendar();
        }

        // The login card's height at width w: LoginHTall once today is claimed and the "Tomorrow in …" line (measured with the
        // widest countdown) doesn't fit one line at the fit rule's floor, so it wraps to two lines instead of being cut (L368).
        float LoginCardH(float w)
        {
            if (G.LoginAvailable) return UiLayout.LoginH;
            var r = new Rect(0, 0, w, UiLayout.LoginH);
            float tw = UiLayout.LoginTextW(Ui.ToBox(r), Ui.ToBox(Ui.CardContent(r)));
            return Ui.MeasureText($"Tomorrow in 23h 59m: {HomeNext.TomorrowText(G)}", TextFit.Floor(13)) > tw ? UiLayout.LoginHTall : UiLayout.LoginH;
        }

        // The first wording that fits width at size (else the last, which Ui.Text shrinks or cuts as a last resort).
        static string FirstFit(float width, int size, params string[] options)
        {
            foreach (var o in options) if (Ui.MeasureText(o, size) <= width) return o;
            return options[options.Length - 1];
        }
        // A cell's reward in short words: "6k gold, 2 Worn".
        static string RewardShort(Reward r) => string.Join(", ", RewardParts(r).Select(p => p.cur switch
        {
            Icons.Cur.Gold => $"{p.amount} gold", Icons.Cur.WornShard => $"{p.amount} Worn", Icons.Cur.MysticShard => $"{p.amount} Mystic",
            Icons.Cur.RadiantShard => $"{p.amount} Radiant", Icons.Cur.Tome => $"{p.amount} Tome", _ => $"{p.amount} essence",
        }));

        Vector2 _questScroll;
        // The banner sits on the card and never scrolls; the rows go in the frame's content rect (the buttons stay off the
        // painted band: step 138) and scroll there when the card is shorter than all of them.
        void QuestsCard(Rect r)
        {
            Ui.Card(r);
            var inner = Ui.CardContent(r);
            float bannerW = QuestsBannerW(r.width);
            Ui.Banner(new Rect(r.center.x - bannerW / 2, r.y + 6, bannerW, 26), "Quests", 15);
            QuestsHeaderLink(r);
            if (HomeNext.QuestsAllDone(G))
            {
                // Everything claimed: one line and the time to the reset (owner's choices, 2026-12-02).
                Icons.Draw(new Rect(inner.x + 4, r.y + 46, 16, 16), Icon.Check, Palette.Good);
                Ui.Text(new Rect(inner.x + 26, r.y + 40, inner.width - 30, 28), HomeNext.QuestsDoneLine(G.Now()), 14, Palette.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
                return;
            }
            var list = new Rect(inner.x, r.y + 40, inner.width, Mathf.Max(0, inner.yMax - r.y - 40));
            // Each state's plate sits on its own row with a gap (build 715: 42-unit plates on 47-unit rows touched and read as
            // one grey slab); the Claim button's tap area still reaches Ui.Tap (Ui.HitRect).
            float contentH = DailyQuests.Length * UiLayout.QuestRowH, bw = 78, bh = UiLayout.QuestRowH - UiLayout.QuestPlateGap;
            // Scrolls (with the fade) as soon as a row would be cut: build 715 cut the last row by up to 14 units.
            bool scroll = contentH > list.height + 0.5f;
            if (scroll) _questScroll = Scroller.Begin(list, _questScroll, contentH);
            float ox = scroll ? 0 : list.x, qy = scroll ? 0 : list.y, lw = list.width;
            foreach (var q in DailyQuests)
            {
                int p = Mathf.Min(q.Goal, G.QuestProgress(q.Id)); bool claimed = G.QuestClaimed(q.Id), done = p >= q.Goal;
                float tw = lw - bw - 16;
                Ui.Text(new Rect(ox + 4, qy + 1, tw, 17), q.Name, 13, Palette.Text);
                Ui.Bar(new Rect(ox + 4, qy + 19, Mathf.Min(220, tw), 5), p / (float)q.Goal, Palette.Gold);
                // The count leads the line whenever the whole line fits (measured as the fit rule draws it: the bold estimate
                // dropped it on 20:9 phones too, run 49471120335); only when it doesn't (4:3 tablet: "0/4 · 3,000 gold, 1 Mystic
                // Shard" was cut) is the line the reward alone, as the count is on the row's plate and bar (L368).
                string rl = $"{p}/{q.Goal} · {q.Reward}", rw0 = q.Reward.ToString();
                string qline = Ui.FitsAtFloor(rl, tw, 12) ? rl : Ui.FitsAtFloor(rw0, tw, 12) ? rw0 : RewardShort(q.Reward);
                Ui.Text(new Rect(ox + 4, qy + 24, tw, 16), qline, 12, Palette.Dim);   // clear of the next quest's name (it read as that name's heading)
                // Claim is the only gold button; progress and Done sit on grey plates (they looked like Claim buttons).
                var qb = new Rect(ox + lw - bw - 2, qy + 24 - bh / 2, bw, bh);
                if (done && !claimed) { if (Ui.Button(qb, "Claim", Ui.Kind.Primary, 13)) { var rw = G.ClaimQuest(q.Id); if (rw != null) { Save(); Sound.I?.Play(UiAudio.RewardS); RewardToast("Quest complete: " + rw, rw, qb); } } }
                else DonePlate(qb, claimed ? "Done" : $"{p}/{q.Goal}", claimed);
                qy += UiLayout.QuestRowH;
            }
            if (scroll) { Scroller.End(); ScrollFade(list, _questScroll.y, contentH); }
        }

        // The Quests card's title row is the one way into the Quests screen (owner 2026-12-04: one Quests entry point with
        // Daily / Weekly / Monthly tabs): a chevron, and the weekly and monthly rewards waiting as its badge. No extra row,
        // so the compact Home column still fits 800x600 (ux rule 12).
        // The ribbon leaves 66 units at each end for the ">" and the waiting count (stage 13 gate: on the 4:3 tablet the
        // arrow sat on the ribbon's tail).
        public static float QuestsBannerW(float cardW) => Mathf.Clamp(cardW - 2 * 66, 90, 220);
        void QuestsHeaderLink(Rect r)
        {
            var hr = new Rect(r.x, r.y, r.width, 38);
            Icons.Draw(new Rect(hr.xMax - 32, hr.center.y - 8, 16, 16), Icon.Next, Palette.Dim);
            Ui.Badge(new Vector2(hr.xMax - 52, hr.center.y), PeriodQuestsReady);
            if (Ui.Button(hr, "", Ui.Kind.Ghost)) OpenQuests();
        }

        // Reset save moved to Settings > Danger zone (UX review #17: it sat beside How to play).
        // One settings entry: the menu button in the top bar (owner's choices, 2026-12-02: there were two).
        void HomeChips(Rect r)
        {
            // The Lantern Market (stage R3, RETENTION 6.6: an entry on Home) beside the help chip.
            float half = (r.width - 8) / 2;
            if (Ui.Button(new Rect(r.x, r.y, half, r.height), Loc.T("market.chip", "Lantern Market"), Ui.Kind.Chip, Ui.FitSize(Loc.T("market.chip", "Lantern Market"), half - 12, 13, 11))) OpenMarket();
            if (Ui.Button(new Rect(r.x + half + 8, r.y, half, r.height), "How to play", Ui.Kind.Chip, 13)) ShowHelp();
        }

        // A state, not a button (Ui.StatePlate): the painted plate, dimmed with a check when done or claimed.
        static void DonePlate(Rect r, string text, bool done) => Ui.StatePlate(r, text, done);

        void ShowHelp() => InfoModal("How to play", 470, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 350),
                    "Battles: units act when their Turn Meter fills, so faster heroes act more often. On your hero's turn, pick a skill, then tap a highlighted target.\n\n" +
                    "Elements: Flame beats Gale, Gale beats Tide, Tide beats Flame. Light and Shadow beat each other.\n\n" +
                    "Grow: win battles for XP or train with gold. At max level, rank up by using heroes with the same star count.\n\n" +
                    "Trials: the Titan (3 tries a day), Dungeons for gold, XP and the gear set you want (3 winning runs each a day), and the Arena (5 fights a day, Bronze to Sigil).\n\n" +
                    "Free: nothing is for sale. Every shard is earned by playing, and the Lantern Market takes only gold and essence.", 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                if (ModalFooter(b)) CloseModal();
            });

        // ---------- campaign ----------
        void DrawCampaign(Rect area)
        {
            var (c0, c1) = ActChapters(false);
            int open = _chapterOpen >= 0 ? _chapterOpen : Mathf.Clamp(G.S.cleared / StagesPerChapter, c0, c1 - 1);
            MaybeOrchardReveal();
            float content = 108 + (c1 - c0) * 70 + 70 + (G.OrchardOpen ? Mathf.Max(48, Ui.Tap) + 32 : 0);
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = CampaignTabs(8);
            y = OrchardEntry(y);   // the secret path, once 14-6 is won
            Ui.Banner(new Rect(Ui.W / 2 - 130, y + 2, 260, 30), "Campaign", 19); y += 42;
            for (int c = c0; c < c1; c++)
            {
                int first = c * StagesPerChapter;
                bool locked = first > G.S.cleared;
                bool isOpen = open == c && !locked;
                var r = Row(ref y, isOpen ? 76 + Mathf.Max(48, Ui.Tap) : 60);
                var sc = Palette.Scene(c);
                Ui.Row(r, ChapterCard(Color.Lerp(sc.top, Palette.Panel, 0.6f), locked), Palette.Line);
                int done = Mathf.Clamp(G.S.cleared - first, 0, StagesPerChapter);
                Ui.Text(new Rect(r.x + 14, r.y + 8, r.width - 60, 24), $"{c + 1}. {Chapters[c]}", 16, locked ? Palette.Dim : Palette.Text, FontStyle.Bold);
                Ui.Text(new Rect(r.x + 14, r.y + 32, r.width - 60, 20), $"{Game.ChapterElement(c)} · Lv {Game.StageLevel(first)}–{Game.StageLevel(first + 5)} · {done}/{StagesPerChapter}", 12, Palette.Dim);
                Ui.Text(new Rect(r.xMax - 64, r.y + 8, 54, 40), locked ? "Locked" : isOpen ? "–" : "+", 13, Palette.Dim);
                if (!locked && Ui.Button(new Rect(r.x, r.y, r.width, 60), "", Ui.Kind.Ghost)) _chapterOpen = isOpen ? 99 : c;
                if (isOpen && _scrollToOpen) { _scrollToOpen = false; _scroll.y = Mathf.Max(0, r.y - 60); }   // the tour opens a chapter below the fold
                if (isOpen)
                {
                    float sw = (r.width - 28 - 5 * 6) / 6f;
                    for (int s = 0; s < StagesPerChapter; s++)
                    {
                        int idx = first + s;
                        var b = new Rect(r.x + 14 + s * (sw + 6), r.y + 64, sw, Mathf.Max(48, Ui.Tap));
                        var kind = idx < G.S.cleared ? Ui.Kind.Secondary : idx == G.S.cleared ? Ui.Kind.Primary : Ui.Kind.Chip;
                        if (Ui.Button(b, Game.IsBossStage(idx) ? "Boss" : Game.StageLabel(idx), kind, 13, idx <= G.S.cleared)) OpenPrep(idx, false, ScreenId.Campaign);
                    }
                }
            }
            Scroller.End();
        }

        // ---------- team prep ----------
        public void OpenHero(int uid) { _heroUid = uid; Go(ScreenId.Hero); } // the defeat card's advice (Core/StrengthAdvice)
        public void EditTeam(int stage, bool hard = false) => OpenPrep(stage, false, ScreenId.Campaign, hard); // from the results screen
        public void EditDungeonTeam(DungeonKey key, int floor) => OpenDungeonPrep(key, floor);
        // While the player picks a team, start loading this fight's enemy models (their Hollow copies, the
        // same for Hard) and the Titan, so they arrive as themselves when the battle starts.
        void PreloadStage(int stage, bool titan)
        {
            try
            {
                var want = new System.Collections.Generic.List<(string, Element, bool, bool)>();
                if (titan) want.Add(("titan", GameData.TitanElement(G.Now()), true, false));
                else if (stage >= 0)
                    foreach (var w in Game.StageWaves(stage)) foreach (var e in w) want.Add((e.Template.Id, e.El, false, true));
                HeroModels.Preload(want);
            }
            catch (System.Exception e) { Debug.LogWarning("Sigilbound: preload failed: " + e.Message); }
        }
        void OpenPrep(int stage, bool titan, ScreenId back, bool hard = false, bool practice = false) { PreloadStage(stage, titan); _prepDungeon = _prepArena = false; _prepStage = stage; _prepTitan = titan; _prepPractice = titan && practice; _prepHard = hard && !titan; _prepBack = back; Go(ScreenId.Prep); }

        // Portrait team setup: the landscape blocks stacked (UI/UX review #23: no waves, matchup or element filter
        // here before), under the shared header; text over the 3D scene sits on a dark pill.
        void DrawPrep(Rect area)
        {
            var waves = PrepWaves();
            var heroes = SortedHeroes().Where(h => _prepFilter == null || Hero(h.id).Element == _prepFilter).ToList();
            float tap = Mathf.Max(44, Ui.Tap);
            float wavesH = waves == null ? 0 : waves.Count * 40 + 4;
            float cardH = UiLayout.CardH(tap);
            float content = 300 + wavesH + tap * 2 + 70 + Mathf.Ceil(heroes.Count / 2f) * (cardH + 8);
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            if (Ui.ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), PrepTitle())) GoBack();
            y += tap + 8;
            Ui.TextOnArt(new Rect(Pad + 8, y, Ui.W - 48, 20), $"{PrepSub(waves)} · Power {Ui.Fmt(G.TeamPower)}", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft); y += 28;
            var team = G.Team;
            Ui.TextOnArt(new Rect(Pad + 8, y, Ui.W - 48, 20), $"Team ({team.Count}/4): " + (team.Count == 0 ? "tap heroes below" : string.Join(", ", team.Select(h => Hero(h.id).ShortName))), 13, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft); y += 30;
            PrepCta = Row(ref y, Mathf.Max(50, tap));
            if (Ui.Button(PrepCta, PrepGoLabel(), Ui.Kind.Primary, 18, PrepCanGo())) PrepGo();
            PrepCta.y -= _scroll.y - area.y;   // in the page's units, for the tutorial's ring
            // Matchup and waves, as in landscape.
            var theirs = new System.Collections.Generic.HashSet<Element>(waves == null ? new[] { TitanElement(System.DateTime.Now) } : waves.SelectMany(w => w).Select(e => e.El));
            int good = team.Count(h => theirs.Any(e => ElementMultiplier(Hero(h.id).Element, e) > 1));
            int bad = team.Count(h => theirs.Any(e => ElementMultiplier(e, Hero(h.id).Element) > 1));
            var mr = Row(ref y, 24, 4);
            Ui.Round(mr, new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 10);
            Ui.Text(mr, $"{Ui.ColorTag($"{good} strong", Palette.Good)} · {Ui.ColorTag($"{bad} weak", Palette.Bad)} against these foes", 12, Palette.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
            if (waves != null)
            {
                var wr = Row(ref y, waves.Count * 40, 8);
                Ui.Round(wr, new Color(0.07f, 0.05f, 0.1f, 0.85f), Palette.Bronze, 10);
                for (int w = 0; w < waves.Count; w++)
                {
                    float wy = wr.y + 2 + w * 40;
                    Ui.Text(new Rect(wr.x + 8, wy, 60, 36), $"Wave {w + 1}", 11, Palette.Hex("#c9bda6"), FontStyle.Bold);
                    float ex = wr.x + 66, ew = (wr.width - 72) / Mathf.Max(1, waves[w].Count);
                    foreach (var e in waves[w]) { EnemyChip(new Rect(ex, wy + 4, ew - 2, 30), e); ex += ew; }
                }
            }
            y = DrawPresets(y);
            // Element filter chips above the picker, as in landscape.
            float fw = (Ui.W - Pad * 2 - 5 * 4) / 6f;
            if (Ui.Button(new Rect(Pad, y, fw, tap), "All", _prepFilter == null ? Ui.Kind.ChipOn : Ui.Kind.Chip, 12)) _prepFilter = null;
            for (int i = 0; i < Elements.Length; i++)
            {
                var el = Elements[i]; var b = new Rect(Pad + (i + 1) * (fw + 4), y, fw, tap);
                if (Ui.Button(b, "", _prepFilter == el ? Ui.Kind.ChipOn : Ui.Kind.Chip)) _prepFilter = _prepFilter == el ? (Element?)null : el;
                Icons.Draw(new Rect(b.center.x - 9, b.center.y - 9, 18, 18), Icons.ForElement(el), Palette.Element(el));
            }
            y += tap + 8;
            float cw = (Ui.W - Pad * 2 - 8) / 2;
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i]; var t = Hero(h.id);
                var r = new Rect(Pad + (i % 2) * (cw + 8), y + (i / 2) * (cardH + 8), cw, cardH);
                bool inTeam = G.S.team.Contains(h.uid);
                HeroPickCard(r, t, inTeam, inTeam ? G.S.team.IndexOf(h.uid) : -1, $"{Ui.ColorTag(Ui.Stars(h.stars), Palette.Gold)} Lv {h.level} · {Ui.Fmt(G.Power(h))}");
                if (Ui.Button(r, "", Ui.Kind.Ghost))
                {
                    if (inTeam) G.S.team.Remove(h.uid);
                    else if (G.S.team.Count < 4) G.S.team.Add(h.uid);
                    else Toast("Team is full (4). Tap a team member to remove them.");
                    Save();
                }
            }
            Scroller.End();
        }

        // A hero card in a team picker (landscape and portrait team setup): the small card frame, in the team the one
        // "selected" mark (gold rim and wash, underline, check; design rule 4), and the face, element, name and the
        // stars, level and power line inside the frame's content rect (Core/UiLayout.HeroCard; L028: the chip plate
        // used before drew its crown ornaments over the name and power).
        static void HeroPickCard(Rect r, HeroDef t, bool inTeam, int slot, string line)
        {
            Ui.CardFrame(r, inTeam, Palette.Rarity(t.Rarity));
            Ui.RarityTab(r, t.Rarity, 14); // rarity as a letter too, not only the frame colour (UX review #4)
            var c = Ui.HeroCardRects(r, Portraits.Get(t.Id) != null);
            if (c.Face.W > 0) Portraits.Thumb(Ui.ToRect(c.Face), t.Id, Palette.Rarity(t.Rarity));
            Ui.ElementBadge(Ui.ToRect(c.Badge), t.Element);
            Ui.Text(Ui.ToRect(c.Name), t.ShortName + (slot >= 0 ? $"  #{slot + 1}" : ""), 13, Palette.Text, FontStyle.Bold);
            Ui.Text(Ui.ToRect(c.Line), line, 11, Palette.Hex("#c9bda6"));
        }

        // ---------- heroes ----------
        System.Collections.Generic.List<HeroSave> SortedHeroes()
        {
            var list = G.S.heroes.ToList();
            return _sort switch
            {
                "level" => list.OrderByDescending(h => h.stars).ThenByDescending(h => h.level).ToList(),
                "rarity" => list.OrderByDescending(h => Hero(h.id).Rarity).ThenByDescending(h => h.level).ToList(),
                _ => list.OrderByDescending(G.Power).ToList(),
            };
        }

        void DrawHeroes(Rect area)
        {
            if (DrawRosterPanel(area)) return; // Release Heroes / Rank Up panels (RosterUi.cs)
            if (Ui.Landscape) { DrawHeroesWide(area); return; }
            var list = SortedHeroes();
            float content = 100 + HeroToolsExtra + list.Count * 62 + 40;
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = HeroTabs(8, G.S.heroes.Select(h => h.id).Distinct().Count());
            y = HeroListTools(y); // sort chips (saved), Release…, Rank up all, Undo
            foreach (var h in list)
            {
                var t = Hero(h.id);
                var r = Row(ref y, 54, 8);
                Ui.SmallCard(r, Palette.Panel, Palette.Rarity(t.Rarity), 12);
                Ui.Round(new Rect(r.x + 8, r.y + 10, 6, 34), Palette.Element(t.Element), null, 3);
                float tx = Portraits.Thumb(new Rect(r.x + 20, r.y + 6, 42, 42), t.Id, Palette.Rarity(t.Rarity)) ? 70 : 22; // painted portrait, when there is one
                Ui.RarityTab(new Rect(r.x + 20, r.y + 4, tx > 22 ? 48 : 16, 16), t.Rarity, 15); // rarity as a letter too, not only the frame colour (UX review #4)
                int ti = G.S.team.IndexOf(h.uid);
                // Team tag above the power on the right; the right column is as wide as its text needs and the name takes
                // the rest, shrinking then "…" (step 138: "Morwenna Abyss-(" ran into "In team #2"; UI_LAYOUT.md rule 5).
                // In the team: a small gold "#2" chip with the team shield instead of the words "In team #2", so the name and its
                // line keep the width (UI batch 2: the row cut its name, line and tag at every shape; A6, O7).
                string team = ti >= 0 ? $"#{ti + 1}" : null, pw = Ui.Fmt(G.Power(h)); // "Team 1-3" are the presets (UX review #14)
                float chipW = team != null ? Ui.TeamChipW : 0;
                float rw = Mathf.Max(chipW, Ui.Label(13, null, FontStyle.Bold).CalcSize(new GUIContent(pw)).x) + 2;
                var tt = UiLayout.TitleAndTag(Ui.ToBox(new Rect(r.x + tx, r.y, r.width - tx - 10, r.height)), rw);
                var right = Ui.ToRect(tt.Tag); var name = Ui.ToRect(tt.Title);
                if (team != null) Ui.TeamChip(new Rect(right.xMax - chipW, r.y + 7, chipW, 18), team);
                Ui.Text(new Rect(right.x, ti >= 0 ? r.y + 26 : r.y, right.width, ti >= 0 ? 22 : 54), pw, 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
                // A long title ("Morwenna Abyss-Crowned" with six stars) keeps the stars and the first name; the hero page has
                // the full name (batch 2 real build: the last 2 SBFIT cuts on the list).
                bool fullFits = Ui.MeasureText($"{Ui.Stars(h.stars)}  {t.Name}", 14) <= name.width;
                Ui.Text(new Rect(name.x, r.y + 4, name.width, 24), fullFits ? HeroLine(h) : $"{Ui.ColorTag(Ui.Stars(h.stars), Palette.Gold)}  {t.ShortName}", 14, Palette.Text, FontStyle.Bold);
                // The rarity word goes first when the line is too long: the letter tab and the rim already show it.
                string full = $"Lv {h.level} · {t.Rarity} · {t.Element} · {RoleName(t.Role)}";
                Ui.Text(new Rect(name.x, r.y + 28, name.width, 20), Ui.MeasureText(full, 12) <= name.width ? $"Lv {h.level} · {Tag(t)}"
                    : $"Lv {h.level} · {Ui.ColorTag(t.Element.ToString(), Palette.Element(t.Element))} · {RoleName(t.Role)}", 12, Palette.Dim);
                if (Ui.Button(r, "", Ui.Kind.Ghost)) { _heroUid = h.uid; Go(ScreenId.Hero); }
            }
            Scroller.End();
        }

        void DrawHero(Rect area)
        {
            var h = G.HeroByUid(_heroUid);
            if (h == null) { Go(ScreenId.Heroes); return; }
            var t = Hero(h.id);
            if (Ui.Landscape) { DrawHeroWide(area, h, t); return; }
            var st = G.HeroStats(h);
            float tap = Mathf.Max(44, Ui.Tap);
            // Where the hero stands in 3D: at least HeroStageH (the hero page presentation, App.HeroCamera.cs), and in portrait
            // (B8) a share of the screen, so the camera fits the whole hero above the Level panel.
            float stage = Ui.Landscape ? HeroStageH : Mathf.Max(HeroStageH, area.height * 0.42f);
            // Close-up: the stage runs down to the bottom bar, so the face and torso are really bigger (run 47499256358: fitted
            // into the strip above the Level panel the close-up was barely larger than the full body). The panel scrolls below.
            // In close-up the Level panel starts below the visible area (closePush), so no empty frame edge shows under the hero.
            const float closePush = 24f;
            if (_heroClose && !HeroPresentationOff) stage = Mathf.Max(stage, area.height - (22 + 2 * tap) + closePush);
            float content = 300 + (stage - 230) + 150 + 120 + 130 + t.Skills.Length * (90 + tap) + 90 + tap * 3 + (G.PuzzleOwned ? 70 + tap : 0) + (string.IsNullOrEmpty(t.Dedication) ? 0 : 22);
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            // The shared header (Back + title); Lock and Release on the row under it, both 48 dp.
            if (Ui.ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), t.Name)) GoBack();
            y += tap + 6;
            HeroButtons(new Rect(Pad, y, Ui.W - Pad * 2, tap), h);
            y += tap + 8;
            Ui.TextOnArt(new Rect(Pad + 8, y, Ui.W - 48, 20), $"{Ui.ColorTag(Ui.Stars(h.stars), Palette.Gold)}   {Tag(t)}   Power {Ui.ColorTag(Ui.Fmt(st.Power), Palette.Gold)}", 13, Palette.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            // The hero stands here in 3D (App.UpdateHeroViewer: drag to spin, tap to attack); the hint sits under their feet and
            // above the Level panel, with a gap. HeroHintGap (stage 15 QA S4-1): the panel's painted frame reaches about 7 units
            // above its rect, so the hint ends HeroHintGap above the panel, not 8 (it sat on the frame's top edge).
            // App.HeroCamera frames the hero into _heroStage (NDC now, while Ui.Offset is the column's, L318); FitHeroCamera uses
            // _heroBox when the presentation is off (the A/B tour's before frames).
            float stageY = area.y + y - _scroll.y;
            // Both start below the stars line (the strip begins at it: a full-body top at +4 let Brega's helmet run up behind the
            // stats row, run 47592553290), so horns, crowns and helmets never touch it; the full body ends above the hint.
            _heroStage = NdcBox(area.x + 8, stageY + (_heroClose ? 28 : 26), area.xMax - 8, stageY + stage - (_heroClose ? closePush + 8 : 56));
            _heroBox = Ui.Landscape ? (Vector4?)null : NdcBox(Ui.Safe.x + 8, area.y + y + 24, Ui.Safe.xMax - 8, area.y + y + stage - 22 - UiLayout.HeroHintGap);
            y += stage;
            // not over the close-up, and not in the store tour
            if (!_heroClose)
                if (!ShotNoHints) Ui.Text(new Rect(Pad, y - 16 - UiLayout.HeroHintGap, Ui.W - 32, 16), "Drag to spin · tap to attack", 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(t.Dedication)) // owner request: Gloam Barrowgate is dedicated to Sam Kieth
            { Ui.Text(new Rect(Pad, y, Ui.W - 32, 18), "Dedicated to " + t.Dedication, 12, Palette.Gold, FontStyle.Italic, TextAnchor.MiddleCenter); y += 22; }

            HeroLevelCard(h, ref y, tap, area, _scroll);
            HeroStatsCard(h, ref y);
            HeroGearCard(h, ref y, tap);
            if (G.PuzzleOwned) DrawRelicSlot(h, ref y, tap);

            y = DrawSkills(h, t, y);
            Scroller.End();
        }

        // Lock, Release and Close-up on one row.
        void HeroButtons(Rect row, HeroSave h)
        {
            // Three in a row when the presentation is on: Lock, Release, Close-up (in the scene the button touched heroes' heads).
            bool closeBtn = !HeroPresentationOff;
            // The Close-up button is the narrow one, so "Kept: Mythical" still fits on one line in the Release slot.
            bool narrow = row.width < 330; float closeW = narrow ? 96 : 104;
            float hw = closeBtn ? (row.width - 16 - closeW) / 2 : (row.width - 8) / 2, lockW = closeBtn && narrow ? 68 : hw;
            if (closeBtn && Ui.Button(new Rect(row.xMax - closeW, row.y, closeW, row.height), _heroClose ? "Full body" : "Close-up", _heroClose ? Ui.Kind.ChipOn : Ui.Kind.Chip, 12)) ToggleHeroClose();
            if (Ui.Button(new Rect(row.x, row.y, lockW, row.height), h.locked ? "Locked" : "Lock", h.locked ? Ui.Kind.ChipOn : Ui.Kind.Chip, narrow ? 11 : 13)) { h.locked = !h.locked; Save(); }
            // A hero the rules keep (Mythical, locked, in your team, your last) shows why instead of a Release that does nothing.
            string keep = G.ReleaseBlock(h);
            if (Ui.Button(new Rect(row.x + lockW + 8, row.y, hw * 2 - lockW, row.height), keep == null ? "Release" : $"Kept: {keep}", Ui.Kind.Secondary, keep != null && closeBtn ? 11 : 13, keep == null)) AskRelease(h);
        }

        static float HeroLevelH(HeroSave h, float tap) { bool cap = h.level >= MaxLevelFor(h.stars); return cap && h.stars >= MaxStars ? 70 : (cap ? 74 : 60) + tap; }
        // The level card; view and scroll are the scroll view it sits in (the tutorial rings its Train row).
        void HeroLevelCard(HeroSave h, ref float y, float tap, Rect view, Vector2 scroll)
        {
            int cap = MaxLevelFor(h.stars); bool atCap = h.level >= cap;
            // A 6★ hero has nowhere to rank: no button, only "Fully ascended!" (B6: a disabled "Rank Up to 7★" showed).
            bool maxed = atCap && h.stars >= MaxStars;
            var r = Row(ref y, HeroLevelH(h, tap));
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 14, r.y + 8, 200, 22), $"Level {h.level} / {cap}", 15, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(r.xMax - 160, r.y + 8, 146, 22), atCap ? "MAX" : $"{h.xp} / {XpToNext(h.level)} XP", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleRight);
            Ui.Bar(new Rect(r.x + 14, r.y + 34, r.width - 28, 6), atCap ? 1 : h.xp / (float)XpToNext(h.level), Palette.Gold);
            if (atCap)
            {
                // Safe fodder (what auto-fill may use) is the number that matters; the button always opens the Rank Up panel, where
                // Prepare fodder makes what is missing (FTUE change D).
                int safe = maxed ? 0 : G.FodderReady(h);
                Ui.Text(new Rect(r.x + 14, r.y + 44, r.width - 28, 20), h.stars >= MaxStars ? "Fully ascended!" : $"Rank up: {h.stars} other {h.stars}★ heroes ({safe} ready) + {Ui.Fmt(RankUpGold(h.stars))} gold", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleLeft, true);
                if (!maxed && Ui.Button(new Rect(r.x + 14, r.y + 66, r.width - 28, tap), safe >= h.stars || G.CanRankUp(h) || G.CanRankUpWithSigils(h) ? $"Rank Up to {h.stars + 1}\u2605" : "Rank Up · Prepare fodder", Ui.Kind.Primary, 14)) OpenRankUp(h); // Hunt Sigils count as fodder (stage R4)
            }
            else
            {
                int lvlCost = Mathf.CeilToInt((XpToNext(h.level) - h.xp) / (float)TrainXpPerGold), maxCost = Mathf.CeilToInt(G.XpToCap(h) / (float)TrainXpPerGold);
                var trainRow = new Rect(r.x + 14, r.y + 50, r.width - 28, tap);
                // In the screen's own GUI space (the scroll view's origin is area.position, offset by the scroll): GUIToScreenPoint
                // inside a scroll view put the ring half a button too high on portrait phones (reviewer, proof 47517609236).
                Tutorial.NoteTrain(new Rect(view.x + trainRow.x - scroll.x, view.y + trainRow.y - scroll.y, trainRow.width, trainRow.height), h.uid,
                    trainRow.y >= scroll.y - 1 && trainRow.yMax <= scroll.y + view.height + 1);   // fully inside the scroll view
                // Tutorial step 4 rings this row: bring it on screen (on landscape phones it sat under the fold, so the ring was
                // drawn behind the nav; real-build proof run 47509598389).
                if (Tutorial.Step == 4 && scroll.y < trainRow.yMax + 28 - view.height) _scroll.y = trainRow.yMax + 28 - view.height;   // the card's frame too
                if (Ui.Button(new Rect(r.x + 14, r.y + 50, r.width / 2 - 19, tap), $"Train +1 · {Ui.Fmt(lvlCost)}", Ui.Kind.Secondary, 13, G.S.gold >= lvlCost)) { int lv0 = h.level; G.Train(h, false); Save(); if (h.level > lv0) { Sound.I?.Play(UiAudio.LevelUp); Toast($"{Hero(h.id).ShortName} reached level {h.level}."); } }
                if (Ui.Button(new Rect(r.x + r.width / 2 + 5, r.y + 50, r.width / 2 - 19, tap), $"{(r.width < 340 ? "To" : "Train to")} {cap} · {Ui.Fmt(maxCost)}", Ui.Kind.Secondary, 13, G.S.gold >= maxCost)) { int lv0 = h.level; G.Train(h, true); Save(); if (h.level > lv0) { Sound.I?.Play(UiAudio.LevelUp); Toast($"{Hero(h.id).ShortName} reached level {h.level}."); } }
            }
        }

        const float HeroStatsH = 110;
        void HeroStatsCard(HeroSave h, ref float y)
        {
            var st = G.HeroStats(h);
            var r = Row(ref y, HeroStatsH);
            Ui.Card(r);
            string[] stats = { $"HP  {Ui.Fmt(st.Hp)}", $"ATK  {st.Atk}", $"DEF  {st.Def}", $"SPD  {st.Spd}", $"Crit  {st.Crit}%", $"Crit DMG  {st.Cdmg}%" };
            for (int i = 0; i < stats.Length; i++) Ui.Text(new Rect(r.x + 14 + (i % 2) * (r.width / 2), r.y + 10 + (i / 2) * 26, r.width / 2 - 20, 24), stats[i], 14, Palette.Text);
            Ui.Text(new Rect(r.x + 14, r.y + 86, r.width - 28, 18), st.Sets.Count > 0 ? "Sets: " + string.Join(", ", st.Sets.Select(s => $"{s} ({SetBonus(s).desc})")) : "Equip 2 pieces of a set for a bonus.", 11, Palette.Dim);
        }

        // Four slots in a row, or two rows of two in a narrow pane ("Weapon +12" was cut at a quarter of 300 units).
        static int GearCols(float w) => w < 420 ? 2 : 4;   // under 420 the plate of "Weapon +0" lost its number (SBLABEL, proof run 51166307048)
        static float HeroGearH(float w, float tap) => GearCols(w) == 4 ? 86 + tap : 86 + tap + 62;
        void HeroGearCard(HeroSave h, ref float y, float tap)
        {
            var r = Row(ref y, HeroGearH(RowW, tap)); int cols = GearCols(r.width);
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 14, r.y + 8, 100, tap), "Gear", 15, Palette.Text, FontStyle.Bold);
            if (Ui.Button(new Rect(r.xMax - 134, r.y + 6, 120, tap), "Auto-equip", Ui.Kind.Secondary, 12)) { G.AutoEquip(h); Save(); Toast("Best available gear equipped"); }
            float gw = (r.width - 28 - 6 * (cols - 1)) / cols, gh = cols == 4 ? 64 : 56;
            int si = 0;
            foreach (Slot slot in System.Enum.GetValues(typeof(Slot)))
            {
                var g = G.GearByUid(h.GetGear(slot));
                var b = new Rect(r.x + 14 + si % cols * (gw + 6), r.y + 14 + tap + si / cols * (gh + 6), gw, gh);
                string label = g == null ? $"{slot}\n{Ui.ColorTag("empty", Palette.Dim)}" : $"{slot} +{g.level}\n{Ui.ColorTag(g.Set.ToString(), Palette.GearRarity(g.rarity))}";
                // Two lines don't fit the painted plate at this shape: the narrow pane's slots are plain wells.
                if (cols == 2) { Ui.Panel(b, Palette.Well, g == null ? Palette.Line : Palette.GearRarity(g.rarity), 8); Ui.Text(b, label, 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter, true); }
                if (Ui.Button(b, cols == 2 ? "" : label, cols == 2 ? Ui.Kind.Ghost : Ui.Kind.Secondary, 12)) { _slot = slot; Go(ScreenId.Equip); }
                si++;
            }
        }

        // Hell's Puzzle's relic slot (Core/Relics.cs): one per account, any hero may hold it; giving it to this hero takes it
        // off the last holder. Not a gear slot: it is never in the bag, sold or auto-equipped.
        void DrawRelicSlot(HeroSave h, ref float y, float tap)
        {
            var r = Row(ref y, 58 + tap);
            Ui.Card(r);
            var holder = G.PuzzleHolder; bool mine = G.HoldsPuzzle(h);
            Ui.Text(new Rect(r.x + 14, r.y + 6, r.width - 28, 22), $"Relic  {Ui.ColorTag(Relics.PuzzleName, HellsPuzzle.Ember)}", 15, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(r.x + 14, r.y + 28, r.width - 28, 28), mine ? "Held by this hero. " + Relics.PuzzleBlurb : holder != null ? $"Held by {Hero(holder.id).ShortName}." : "In the relic slot: no hero holds it.", 11, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            var btn = new Rect(r.x + 14, r.y + 50, r.width - 28, tap);
            if (mine) { if (Ui.Button(btn, "Take it off", Ui.Kind.Secondary, 13)) { G.UnequipPuzzle(); Save(); } }
            else if (Ui.Button(btn, holder != null ? $"Give it to {Hero(h.id).ShortName}" : "Give it to this hero", Ui.Kind.Primary, 13)) { G.EquipPuzzle(h); Save(); Toast($"{Relics.PuzzleName} hangs at {Hero(h.id).ShortName}'s hip"); }
        }

        void AskRelease(HeroSave h)
        {
            var keep = G.ReleaseBlock(h);
            if (keep != null) { Toast(h.locked ? "Unlock this hero first." : $"Can't release: {keep}."); return; }
            int ess = EssenceValue(Hero(h.id).Rarity) * h.stars;
            Modal($"Release {Hero(h.id).ShortName}?", 210, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, 60), $"They leave your roster for good. Their gear returns to your bag. You get {ess} essence.", 14, Palette.Dim, FontStyle.Normal, TextAnchor.UpperCenter, true);
                if (Ui.Button(new Rect(b.x, b.yMax - 46, b.width / 2 - 5, 44), "Cancel", Ui.Kind.Secondary)) CloseModal();
                if (Ui.Button(new Rect(b.x + b.width / 2 + 5, b.yMax - 46, b.width / 2 - 5, 44), "Release", Ui.Kind.Danger))
                {
                    var u = G.ReleaseMany(G.PlanReleaseOne(h)); // gear back to the bag, out of saved presets
                    if (u == null) { CloseModal(); Toast($"Can't release: {G.ReleaseBlock(h) ?? "kept by the release rules"}."); return; }   // never claim a release that didn't happen
                    SetUndo(u);
                    Save(); CloseModal(); Toast($"+{u.Essence} essence · Undo on the Heroes list for 2 minutes"); Go(ScreenId.Heroes);
                }
            });
        }

        // Selling can't be undone, and Sell sits beside Equip: one stray tap sold a Heroic weapon (playthrough 2026-12-26).
        void AskSell(string title, string line, int gold, System.Action sell) => Modal(title, 210, b =>
        {
            Ui.Text(new Rect(b.x, b.y, b.width, 80), line + "\n\n" + Loc.F("sell.ask", "You get {n} gold. This can't be undone.", ("n", Ui.Fmt(gold))), 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
            float tp = Mathf.Max(44, Ui.Tap);
            if (Ui.Button(new Rect(b.x, b.yMax - tp, b.width / 2 - 5, tp), Loc.T("sell.keep", "Keep"), Ui.Kind.Secondary)) CloseModal();
            if (Ui.Button(new Rect(b.x + b.width / 2 + 5, b.yMax - tp, b.width / 2 - 5, tp), "Sell", Ui.Kind.Danger)) { sell(); Save(); CloseModal(); Toast(SoldText(gold)); }
        });
        static string SoldText(int gold) => Loc.F("sell.done", "Sold for {n} gold", ("n", Ui.Fmt(gold)));

        void DrawEquip(Rect area)
        {
            var h = G.HeroByUid(_heroUid);
            if (h == null) { Go(ScreenId.Heroes); return; }
            // Best first, in the order the page opened with: sorted again after each upgrade, the piece jumped to another spot and
            // the next tap on Up paid for a different one (playthrough 2026-12-26).
            if (_gearOrder == null)
            {
                _gearOrder = new System.Collections.Generic.Dictionary<int, int>();
                foreach (var g in G.S.gear.Where(g => g.Slot == _slot).OrderByDescending(Game.GearScore)) _gearOrder.TryAdd(g.uid, _gearOrder.Count);
            }
            var list = G.S.gear.Where(g => g.Slot == _slot && _gearOrder.ContainsKey(g.uid)).OrderBy(g => _gearOrder[g.uid]).ToList();
            float tap = Mathf.Max(44, Ui.Tap), rowH;
            // Wide: the gear stands in as many columns as fit, and the two buttons share the title's row (it was one phone column
            // in the middle of the screen, two items to a page).
            bool wide = Ui.Landscape && Ui.W >= UiLayout.TwoColMin;
            float pw = Ui.W - Pad * 2; int cols = wide ? UiLayout.GearCols(pw) : 1, rows = (list.Count + cols - 1) / cols;
            float colW = (pw - (cols - 1) * UiLayout.GearColGap) / cols;
            rowH = UiLayout.GearRowH(tap, colW);
            float content = (wide ? 30 + tap : 80 + tap * 2) + Mathf.Max(1, rows) * (rowH + 8) + 24;
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            // The shared header: Back and "<slot> for <hero>".
            float hw = wide ? 180 : (pw - 8) / 2, hx = wide ? Ui.W - Pad - 2 * hw - 8 : Pad;
            if (Ui.ScreenHeader(new Rect(Pad, y, wide ? hx - 12 - Pad : pw, tap), $"{_slot} · {Hero(h.id).ShortName}")) GoBack();
            if (!wide) y += tap + 6;
            if (h.GetGear(_slot) != 0 && Ui.Button(new Rect(hx, y, hw, tap), "Unequip", Ui.Kind.Secondary, 13)) { h.SetGear(_slot, 0); Save(); Go(ScreenId.Hero); }
            if (Ui.Button(new Rect(hx + hw + 8, y, hw, tap), Loc.T("sell.junk", "Sell Worn and Fine"), Ui.Kind.Secondary, 12))
            {
                var junk = G.JunkGear();
                if (junk.Count == 0) Toast(Loc.T("sell.none", "No spare Worn or Fine gear to sell"));
                else AskSell(Loc.P("sell.count", junk.Count, "Sell {n} piece?", "Sell {n} pieces?"), Loc.T("sell.junk.what", "All Worn and Fine gear that no hero wears, for every slot. Locked gear is kept."), junk.Sum(Game.GearSellValue), () => G.SellJunk());
            }
            y += tap + 10;
            if (list.Count == 0) Ui.TextOnArt(Row(ref y, 32), "Nothing for this slot yet. Clear campaign stages to find gear.", 13, Palette.Text);
            for (int gi = 0; gi < list.Count; gi++)
            {
                var g = list[gi];
                // Core/UiLayout.GearRow: the name on its own line across the row (at 1024x768 it ran under Lock), then
                // the stats on the left beside two 48 dp button rows: Lock and Upgrade, Sell and Equip (the Primary, last). A wide
                // card has all four in one row, so more pieces fit on a phone held sideways.
                var r = new Rect(Pad + gi % cols * (colW + UiLayout.GearColGap), y + gi / cols * (rowH + 8), colW, rowH);
                var owner = G.GearOwner(g);
                Ui.CardFrame(r, false, Palette.GearRarity(g.rarity));
                var L = UiLayout.GearRow(Ui.ToBox(r), Ui.CardBorder, tap, g.level < GearMaxLevel, owner == null && !g.locked);
                Ui.Text(Ui.ToRect(L.Name), $"{Ui.ColorTag(GearRarityNames[g.rarity], Palette.GearRarity(g.rarity))} {g.Set} {g.Slot} +{g.level}", 14, Palette.Text, FontStyle.Bold);
                Ui.Text(Ui.ToRect(L.Main), $"{SlotMainStat(g.Slot).ToString().ToUpper()} +{Game.GearMainValue(g)}", 13, Palette.Text);
                Ui.Text(Ui.ToRect(L.Subs), string.Join(" · ", g.subs.Select(s => SkillText.StatName((Stat)s.stat, s.val))) + (owner != null ? $"\nOn {Hero(owner.id).ShortName}" : ""), 11, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.UpperLeft, true);
                int cost = Game.GearUpgradeCost(g);
                if (g.level < GearMaxLevel && Ui.Button(Ui.ToRect(L.Up), $"Up · {Ui.Fmt(cost)}", Ui.Kind.Secondary, 12, G.S.gold >= cost)) { if (G.UpgradeGear(g)) { Save(); Sound.I?.Play(UiAudio.LevelUp, 0.8f); Toast($"Upgraded to +{g.level}"); } }
                if (Ui.Button(Ui.ToRect(L.Lock), g.locked ? "Locked" : "Lock", g.locked ? Ui.Kind.ChipOn : Ui.Kind.Chip, 11)) { g.locked = !g.locked; Save(); }
                if (owner == null && !g.locked && Ui.Button(Ui.ToRect(L.Sell), "Sell", Ui.Kind.Danger, 11))
                {
                    int v = Game.GearSellValue(g);
                    if (Game.AskBeforeSelling(g)) AskSell(Loc.T("sell.one", "Sell this piece?"), $"{GearRarityNames[g.rarity]} {g.Set} {g.Slot} +{g.level}", v, () => G.SellGear(g));
                    else { G.SellGear(g); Save(); Toast(SoldText(v)); }
                }
                if (owner != h && Ui.Button(Ui.ToRect(L.Equip), "Equip", Ui.Kind.Primary, 13)) { G.Equip(h, g); Save(); Go(ScreenId.Hero); }
                else if (owner == h) Ui.Text(Ui.ToRect(L.Equip), "Equipped", 12, Palette.Good, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            Scroller.End();
            if (content > area.height + 1) ScrollFade(area, _scroll.y, content);
        }

        // ---------- summon ----------
        void DrawSummon(Rect area)
        {
            if (Ui.Landscape) { DrawSummonWide(area); return; }   // on the owner's altar painting (MenuBackdrop)
            float content = 64 + 3 * 160 + 130;
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            Ui.Banner(new Rect(Ui.W / 2 - 130, y + 2, 260, 30), "Summon", 19); y += 38;
            { var sr = Row(ref y, 34); Ui.Round(sr, new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 10); // on the altar painting: a dark backing (art review H5)
              Ui.Text(new Rect(sr.x + 8, sr.y, sr.width - 16, sr.height), SummonNote, 12, Palette.Hex("#e0d6c4"), FontStyle.Normal, TextAnchor.MiddleCenter, true); }
            foreach (Shard s in System.Enum.GetValues(typeof(Shard)))
            {
                var r = Row(ref y, 148);
                var rates = ShardRates(s);
                Color c = ShardColor(s);
                Ui.Row(r, new Color(0.12f, 0.1f, 0.17f, 0.94f), c);
                string name = ShardName(s);
                Icons.Currency(new Rect(r.x + 16, r.y + 13, 16, 16), Icons.ShardCur(s));   // clear of the painted row rim
                Ui.Text(new Rect(r.x + 36, r.y + 8, r.width - 50, 24), $"{name}  {Ui.ColorTag($"owned {Ui.Fmt(G.ShardCount(s))}", Palette.Dim)}", 16, c, FontStyle.Bold);
                Ui.Text(new Rect(r.x + 14, r.y + 34, r.width - 28, 20), RateText(rates), 12, Palette.Text);
                if (ShardPity(s) > 0) Ui.Text(new Rect(r.x + 14, r.y + 54, r.width - 28, 20), $"Guaranteed Legendary in {G.PityLeft(s)} summons", 12, Palette.Gold);
                SummonButtons(s, new Rect(r.x + 14, r.y + 88, r.width / 2 - 19, 46), new Rect(r.x + r.width / 2 + 5, r.y + 88, r.width / 2 - 19, 46));
            }
            var e = Row(ref y, 110);
            Ui.Row(e, new Color(0.12f, 0.1f, 0.17f, 0.94f));
            Ui.Text(new Rect(e.x + 14, e.y + 8, e.width - 28, 22), $"Essence Exchange  {Ui.ColorTag($"you have {Ui.Fmt(G.S.essence)}", Palette.Dim)}", 15, Palette.Text, FontStyle.Bold);
            int k = 0;
            foreach (Shard s in System.Enum.GetValues(typeof(Shard)))
            {
                ExchangeButton(new Rect(e.x + 14 + k * ((e.width - 40) / 3 + 6), e.y + 42, (e.width - 40) / 3, 54), s);
                k++;
            }
            Scroller.End();
            if (content > area.height + 1) ScrollFade(area, _scroll.y, content); // the Radiant card and the exchange are below the fold
        }

        const string SummonNote = "Shards drop from the campaign, quests, the Titan and daily logins.";
        static Color ShardColor(Shard s) => s == Shard.Common ? Palette.Hex("#c9a37b") : s == Shard.Mystic ? Palette.Blue : Palette.Hex("#ffb02e");
        static string RateText(double[] rates) => string.Join(" · ", Enumerable.Range(0, 4).Where(i => rates[i] > 0).Select(i => Ui.ColorTag($"{(Rarity)i} {rates[i]}%", Palette.Rarity((Rarity)i))));
        void SummonButtons(Shard s, Rect one, Rect ten)
        {
            int have = G.ShardCount(s);
            bool tight = one.width < 110;   // three cards side by side on a 4:3 tablet
            if (Ui.Button(one, tight ? "×1" : "Summon ×1", Ui.Kind.Primary, 15, have >= 1)) DoSummon(s, 1);
            if (Ui.Button(ten, have >= 10 ? tight ? "×10" : "Summon ×10" : tight ? $"{have}/10" : $"×10 · {have}/10", Ui.Kind.Secondary, 15, have >= 10)) DoSummon(s, 10); // disabled: says how many you have
        }
        void ExchangeButton(Rect r, Shard s)
        {
            int cost = ExchangeCost(s);
            if (Ui.Button(r, r.height >= 54 ? $"{ShardName(s).Replace(" Shard", "")}\n{cost} essence" : $"{ShardName(s).Replace(" Shard", "")} · {cost}{(r.width > 170 ? " essence" : "")}", Ui.Kind.Secondary, 12, G.S.essence >= cost) && G.Exchange(s))
            { Save(); Sound.I?.Play(UiAudio.RewardS); Toast($"+1 {ShardName(s)}"); }
        }

        void DoSummon(Shard s, int n)
        {
            var res = G.Summon(s, n);
            var joined = G.LastJoined.ToList();
            if (res.Count == 0) { Toast("Not enough shards."); return; }
            Save();
            TelemetryHooks.Summon(s.ToString(), res.Select(h => Hero(h.id).Rarity));
            ShowSummon(s, n, res, joined);
        }
        // What a summon brought. Also called by the review film (ShotsMode.Video), with heroes it picks itself.
        void ShowSummon(Shard s, int n, List<HeroSave> res, List<HeroSave> joined)
        {
            var best = res.Max(h => Hero(h.id).Rarity);
            // The best rarity's reveal fanfare (Core/RevealAudio): one cue, so a 10-pull never stacks into noise (L273).
            // It lands as the best card turns over (Motion.cs), and the dialog's title names it once its face shows.
            void Land()
            {
                Sound.I?.Reveal(best);
                Vfx.I.Burst(new Vector3(0, 1.2f, 0.6f), Palette.Rarity(best), true);
                if (best >= Rarity.Epic) Vfx.I.Shake(0.15f);
            }
            // A single pull with a painted portrait gets the card reveal above its line.
            bool card = res.Count == 1 && Portraits.Get(res[0].id) != null;
            // The portrait card shrinks to what the screen has room for (on a landscape phone the 240-unit card pushed OK and
            // Again off the bottom; real-build proof run 47509598389).
            string joinedText = joined.Count > 0 ? $"{string.Join(", ", joined.Select(j => Hero(j.id).ShortName))} joined your team!" : null;
            float joinedH = joinedText == null ? 0 : Mathf.Ceil(Ui.Label(13, null, FontStyle.Normal, TextAnchor.MiddleCenter, true).CalcHeight(new GUIContent(joinedText), Mathf.Min(App.ModalW, Ui.W - 40) - 60)) + 6;
            // Height from what the card holds (the modal adds 56 above its body and 16 below): the old 120 + 60 allowance left a
            // blank band over the buttons (reviewer, proof 47546782592).
            float tpS = Mathf.Max(44, Ui.Tap);
            float rest = 72 + res.Count * 26 + joinedH + 14 + tpS;
            float ch = card ? Mathf.Clamp(Ui.H - 48 - rest - 10, 110, 240) : 0, cw = ch * 0.75f;
            // Ten pulls are ten cards, five to a row (a list of names in portrait, where cards would be too small to read).
            int bestAt = res.FindIndex(h => Hero(h.id).Rarity == best);
            float gridW = UiLayout.ModalWidth(Ui.SafeContent().width, WideModalW) - 32, gridH = Ui.H - 48 - 72 - joinedH - 14 - tpS;
            bool grid = res.Count > 1 && UiMotion.RevealCard(0, res.Count, gridW, gridH).W > 0;
            if (grid) { var last = UiMotion.RevealCard(res.Count - 1, res.Count, gridW, gridH); gridH = last.YMax; gridW = 5 * last.W + 4 * UiMotion.RevealGap + 32; rest = 72 + gridH + 6 + joinedH + 14 + tpS; }
            Modal("Summoned!", rest + (card ? ch + 10 : 0), b =>
            {
                float top = 0;
                if (card) { var c = new Rect(b.center.x - cw / 2, b.y, cw, ch); BestHalo(c, best); TurnCard(c, 0, best, r => Portraits.Card(r, res[0].id, Palette.Rarity(best))); top = ch + 10; }
                // The best card last, so its light falls over its neighbours.
                for (int k = 0; grid && k < res.Count; k++)
                {
                    int i = k == res.Count - 1 ? bestAt : k < bestAt ? k : k + 1;
                    var c = UiMotion.RevealCard(i, res.Count, b.width, gridH); var h = res[i]; var t = Hero(h.id); var at = new Rect(b.x + c.X, b.y + c.Y, c.W, c.H);
                    if (i == bestAt) BestHalo(at, best);
                    TurnCard(at, i, t.Rarity, r => HeroCard(r, t, true, h.stars, null, null, -1));
                }
                if (grid) top = gridH + 6 - res.Count * 26;
                var keep = GUI.color; GUI.color = new Color(keep.r, keep.g, keep.b, keep.a * RevealWords);
                for (int i = 0; !grid && i < res.Count; i++)
                {
                    var t = Hero(res[i].id);
                    Ui.Text(new Rect(b.x, b.y + top + i * 26, b.width, 24), $"{Ui.ColorTag(Ui.Stars(res[i].stars), Palette.Gold)}  {Ui.ColorTag(t.Name, Palette.RarityName(t.Rarity))}  {Ui.ColorTag(t.Element.ToString(), Palette.Element(t.Element))}", 14, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                }
                // A summon that filled an empty team slot says so (FTUE change A): one line, names shortened to fit.
                if (joinedText != null) Ui.Text(new Rect(b.x, b.y + top + res.Count * 26 + 2, b.width, joinedH), joinedText, 13, Palette.Gold, FontStyle.Normal, TextAnchor.MiddleCenter, true);   // two lines: long names, other languages
                GUI.color = keep;
                bool again = G.ShardCount(s) >= n; float tp = Mathf.Max(44, Ui.Tap);
                var row = again ? new[] { ("OK", UiRole.Secondary, true), ($"Again ×{n}", UiRole.Primary, true) } : new[] { ("OK", UiRole.Primary, true) };
                int hit = Ui.ButtonRow(new Rect(b.x, b.yMax - tp, b.width, tp), row);
                if (hit == 0) CloseModal(); else if (hit == 1) DoSummon(s, n);
            }, grid ? Mathf.Max(ModalW, gridW + 32) : ModalW);
            StartReveal(res.Count, bestAt, Icons.ShardCur(s), ShardColor(s), best, best == Rarity.Legendary ? "LEGENDARY!" : "Summoned!", Land);
        }

        // ---------- titan ----------
        static float TextH(string text, int size, float w) => string.IsNullOrEmpty(text) ? 0 : Mathf.Ceil(Ui.Label(size, null, FontStyle.Normal, TextAnchor.UpperLeft, true).CalcHeight(new GUIContent(text), w)) + 2;
        float TitanMovesHeight(float w)
        {
            float h = 42;
            for (int i = 0; i < Titan.Skills.Length; i++) h += 30 + TextH(i < TitanMoveLore.Length ? TitanMoveLore[i] : "", 11, w - 28) + TextH(SkillText.DescribeFoe(Titan.Skills[i], 1), 11, w - 28);
            return h;
        }
        void DrawTitan(Rect area)
        {
            if (Ui.Landscape) { DrawTitanWide(area); return; }
            float content = 330 + TitanMovesHeight(Ui.W - 2 * Pad) + 90 + TitanTiers.Length * 70 + 80;   // measured: the moves grow with their text
            _scroll = Scroller.Begin(area, _scroll, content);
            float y = 8;
            float tap = Mathf.Max(44, Ui.Tap);
            if (Ui.ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), Titan.Name)) GoBack();
            y += tap + 10;
            TitanTodayCard(ref y, tap);
            TitanPracticeButton(ref y, tap);
            TitanMovesCard(ref y);
            TitanNote(ref y);
            TitanTiersCard(ref y);
            Scroller.End();
        }

        void TitanTodayCard(ref float y, float tap)
        {
            var el = TitanElement(System.DateTime.Now);
            var r = Row(ref y, 124 + tap);
            Ui.Card(r);
            var strong = Elements.Where(x => Strong(x) == el).ToList();
            Ui.Text(new Rect(r.x + 14, r.y + 10, r.width - 28, 22), $"Today's element: {Ui.ColorTag(el.ToString(), Palette.Element(el))}", 15, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(r.x + 14, r.y + 34, r.width - 28, 60), $"Bring {string.Join(" or ", strong)} heroes. The Titan can't be killed: deal as much damage as you can in {TitanTurns} of its turns. It's immune to stun and turn meter drain.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(r.x + 14, r.y + 94, r.width - 28, 22), $"Tries left today: {Ui.ColorTag($"{G.S.daily.titanTries}/3", Palette.Gold)} · Best today: {NumText.Full(G.S.daily.titanBest)}", 13, Palette.Text);
            // "Team ▶" as on stages and floors: it opens team setup (one word for it: UI/UX review #16).
            if (Ui.Button(new Rect(r.x + 14, r.y + 118, r.width - 28, tap), G.S.daily.titanTries > 0 ? "Team \u25B6" : "No tries left today", Ui.Kind.Primary, 15, G.S.daily.titanTries > 0)) OpenPrep(-1, true, ScreenId.Titan);
        }
        void TitanPracticeButton(ref float y, float tap)
        {
            // Practice: unlimited Titan fights with no rewards and no try used (try out teams, see the Titan).
            var pr = Row(ref y, tap);
            if (Ui.Button(pr, RowW < 300 ? "Practice (no rewards)" : "Practice (no rewards, no try used)", Ui.Kind.Secondary, 14)) OpenPrep(-1, true, ScreenId.Titan, false, true);
        }
        void TitanMovesCard(ref float y)
        {
            // Its moves (owner request 2026-11-28): what each one looks like on the remodelled body, and the numbers
            // (at the Titan fight's pace, 1: Battle.PaceNow there).
            var r = Row(ref y, TitanMovesHeight(RowW));
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 14, r.y + 8, r.width - 28, 22), "Its moves", 15, Palette.Text, FontStyle.Bold);
            // Each move's lore and its numbers measured at their width, so the last line ("40% DEF Down (2t)") never runs
            // under the panel's edge (owner, build 638).
            float sy = r.y + 34;
            for (int i = 0; i < Titan.Skills.Length; i++)
            {
                var sk = Titan.Skills[i];
                string lore = i < TitanMoveLore.Length ? TitanMoveLore[i] : "", what = SkillText.DescribeFoe(sk, 1);
                float tw = r.width - 28, lh = TextH(lore, 11, tw), wh = TextH(what, 11, tw);
                Ui.Text(new Rect(r.x + 14, sy, tw, 20), sk.Name + (sk.Cooldown > 0 ? $"  ·  cooldown {sk.Cooldown}" : "  ·  basic"), 13, Palette.Gold, FontStyle.Bold);
                Ui.Text(new Rect(r.x + 14, sy + 20, tw, lh), lore, 11, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                Ui.Text(new Rect(r.x + 14, sy + 22 + lh, tw, wh), what, 11, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
                sy += 30 + lh + wh;
            }
        }
        const string TitanRidges = "Its heart-fire drinks whichever shard-wind blows that day, so its element changes daily. Its crystal ridges crack off as you deal damage: the first at 66% of its health bar, more at 33%.";
        static float TitanNoteHeight(float w) => TextH(TitanRidges, 12, w - 28) + 16;
        void TitanNote(ref float y)
        {
            // The ridges note on its own plate (it floated over the 3D scene).
            var note = Row(ref y, TitanNoteHeight(RowW));
            Ui.Round(note, new Color(0.06f, 0.05f, 0.08f, Ui.HudBacking), Palette.TrimLo, 10);
            Ui.Text(new Rect(note.x + 14, note.y + 8, note.width - 28, note.height - 16), TitanRidges, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
        }
        static float TitanTiersHeight(float w) { float h = 40 + 26; foreach (var t in TitanTiers) h += 26 + TextH(t.Reward.ToString(), 12, w - 48); return h; }
        void TitanTiersCard(ref float y)
        {
            // Damage tiers: the threshold, then its reward on its own wrapped line, one number style throughout
            // (it mixed "125.0K+" with "15,000+"; owner, build 638).
            var r = Row(ref y, TitanTiersHeight(RowW));
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 14, r.y + 8, r.width - 28, 22), "Damage rewards (per try)", 15, Palette.Text, FontStyle.Bold);
            float ty = r.y + 36;
            for (int i = 0; i < TitanTiers.Length; i++)
            {
                var t = TitanTiers[i]; float rewH = TextH(t.Reward.ToString(), 12, r.width - 48);   // a long reward wraps and its row grows
                bool got = G.S.daily.titanBest > 0 && G.S.daily.titanBest >= t.Dmg;
                if (got) Icons.Draw(new Rect(r.x + 14, ty + 3, 16, 16), Icon.Check, Palette.Good);
                Ui.Text(new Rect(r.x + 34, ty, r.width - 48, 22), i == 0 ? "Any damage" : NumText.Full(t.Dmg) + "+", 13, got ? Palette.Good : Palette.Text, FontStyle.Bold);
                Ui.Text(new Rect(r.x + 34, ty + 20, r.width - 48, rewH), t.Reward.ToString(), 12, Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft, true);
                ty += 26 + rewH;
            }
            Ui.Text(new Rect(r.x + 14, ty, r.width - 28, 22), $"All-time best: {NumText.Full(G.S.titanBestAllTime)}", 12, Palette.Dim);
            // The all-time best inside the rewards card's foot (it floated over the 3D scene: stage 12 art gate).
        }
    }
}
