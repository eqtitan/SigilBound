using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The drawn parts Quests, Achievements and Renown share: an arc of light for progress and the sigil that lights up behind it all.
    public static class SealArt
    {
        const int Steps = 48, Px = 160, SigilPx = 512;
        static readonly Dictionary<int, Texture2D> _arcs = new Dictionary<int, Texture2D>();
        static Texture2D _sigil;

        // A ring filled clockwise from the top; frac 0 to 1. One picture a step, made the first time it shows.
        public static void Arc(Rect r, float frac, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            int step = frac <= 0 ? 0 : frac >= 1 ? Steps : Mathf.Clamp(Mathf.RoundToInt(frac * Steps), 1, Steps - 1); if (step == 0) return;
            if (!_arcs.TryGetValue(step, out var t) || t == null) _arcs[step] = t = MakeArc(step / (float)Steps);
            var was = GUI.color; GUI.color = was * c; GUI.DrawTexture(r, t); GUI.color = was;
        }
        static Texture2D MakeArc(float frac)
        {
            var px = new Color32[Px * Px]; const float c = (Px - 1) / 2f, aa = 1.4f, mid = Px * 0.468f, half = Px * 0.022f;
            for (int y = 0; y < Px; y++) for (int x = 0; x < Px; x++)
            {
                float u = x - c, v = y - c, d = Mathf.Sqrt(u * u + v * v), a = Mathf.Clamp01((half - Mathf.Abs(d - mid)) / aa + 0.5f);
                if (a > 0 && frac < 1)
                {
                    float turn = Mathf.Repeat(Mathf.Atan2(u, v) / (2 * Mathf.PI), 1), past = Mathf.Min(Mathf.Abs(turn - frac), 1 - Mathf.Abs(turn - frac)) * 2 * Mathf.PI * d;
                    if (turn > frac) a *= Mathf.Clamp01(1 - past / aa);
                }
                px[y * Px + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            var t = new Texture2D(Px, Px, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "seal_arc" }; t.SetPixels32(px); t.Apply(true, true); return t;
        }

        // The great sigil: circles, a seven-pointed star and marks round the rim, slowly turning. a: how brightly it burns.
        public static void Sigil(Vector2 at, float size, Color c, float a)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (_sigil == null) _sigil = MakeSigil();
            Motion.Turned(_sigil, at, size, Access.ReduceMotion ? 0 : Motion.Now * 2.2f % 360, new Color(c.r, c.g, c.b, a));
        }
        static Texture2D MakeSigil()
        {
            float t0 = Time.realtimeSinceStartup;
            const int N = SigilPx, P = 7; const float c = (N - 1) / 2f; var ink = new float[N * N];
            void Line(Vector2 p, Vector2 q, float w, float k)
            {
                int x0 = Mathf.Max(0, (int)(Mathf.Min(p.x, q.x) - w - 2)), x1 = Mathf.Min(N - 1, (int)(Mathf.Max(p.x, q.x) + w + 2)), y0 = Mathf.Max(0, (int)(Mathf.Min(p.y, q.y) - w - 2)), y1 = Mathf.Min(N - 1, (int)(Mathf.Max(p.y, q.y) + w + 2));
                Vector2 d = q - p; float len2 = d.sqrMagnitude;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    var v = new Vector2(x, y); float t = Mathf.Clamp01(Vector2.Dot(v - p, d) / len2), a = k * Mathf.Clamp01(w - (v - p - d * t).magnitude + 0.5f);
                    if (a > ink[y * N + x]) ink[y * N + x] = a;
                }
            }
            Vector2 On(float turn, float r) => new Vector2(c + Mathf.Sin(turn * 2 * Mathf.PI) * r * c, c + Mathf.Cos(turn * 2 * Mathf.PI) * r * c);
            foreach (var (r, w, k) in new[] { (0.985f, 1.3f, 1f), (0.86f, 1.0f, 0.9f), (0.70f, 0.9f, 0.55f) })
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                { float u = x - c, v = y - c, a = k * Mathf.Clamp01(w - Mathf.Abs(Mathf.Sqrt(u * u + v * v) - r * c) + 0.5f); if (a > ink[y * N + x]) ink[y * N + x] = a; }
            for (int i = 0; i < P; i++) { Line(On(i / (float)P, 0.86f), On((i + 3) / (float)P, 0.86f), 0.9f, 0.6f); }
            for (int i = 0; i < 42; i++)   // the marks on the rim: strokes and hooks, like the runes on the summoning stones
            {
                float t = i / 42f, s = 0.0055f; int k = i * 5 % 7;
                Line(On(t, 0.895f), On(t, 0.95f), 0.9f, 0.9f);
                if (k > 1) Line(On(t, k > 4 ? 0.95f : 0.925f), On(t + s, k % 2 == 0 ? 0.925f : 0.91f), 0.9f, 0.9f);
                if (k == 3 || k == 5) Line(On(t, 0.9f), On(t - s, 0.92f), 0.9f, 0.9f);
            }
            var px = new Color32[N * N]; for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(ink[i]) * 255));
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "seal_sigil" }; tex.SetPixels32(px); tex.Apply(true, true);
            Debug.Log($"SBPERF seal sigil {(Time.realtimeSinceStartup - t0) * 1000:0.0} ms");
            return tex;
        }

        // One medallion: its painted icon, the arc of how far it is, and how it stands. Ready ones shine, done ones carry a check.
        public static void Medal(Rect r, string icon, float frac, bool ready, bool done, bool locked, bool on = false)
        {
            float pulse = Access.ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(Motion.Now * 3);
            if (ready) Motion.Shine(r.center, r.width * 1.9f, Motion.Now, Palette.Gold, 0.65f + 0.35f * pulse); else if (on) Motion.Glow(r.center, r.width * 1.7f, Palette.Gold, 0.5f);
            Ui.Dot(r, new Color(0.035f, 0.03f, 0.055f, 0.9f));
            float e = r.width * 0.09f; Icons.Painted(new Rect(r.x + e, r.y + e, r.width - 2 * e, r.height - 2 * e), icon, locked ? 0.3f : done || ready ? 1 : 0.72f);
            Arc(r, 1, new Color(0.62f, 0.52f, 0.36f, 0.35f)); Arc(r, done ? 1 : frac, done ? Palette.Good : ready ? Palette.TrimHi : Palette.Gold);
            if (!done && !locked) return;
            float s = Mathf.Clamp(r.width * 0.3f, 16, 24); var b = new Rect(r.xMax - s * 0.9f, r.yMax - s * 0.95f, s, s);
            Ui.Dot(b, done ? Palette.Hex("#123d22") : Palette.Panel2, done ? Palette.Good : Palette.Bronze); Icons.Draw(new Rect(b.x + s * 0.24f, b.y + s * 0.24f, s * 0.52f, s * 0.52f), done ? Icon.Check : Icon.Lock, done ? Palette.Good : Palette.Text);
        }
    }

    // Quests on a wide screen (rects: Core/MenuLayout.Seals). The prize for finishing them all lies in a great seal; the quests stand
    // round it as medallions, and every one finished sends its line of light to the seal and makes the sigil behind it burn brighter.
    // A finished quest is tapped to claim it, an unfinished one takes the player to where it is done. It was two columns of boxes.
    public sealed partial class App
    {
        sealed class QuestItem { public string Name, Icon; public long V, Goal; public Reward Rw; public bool Claimed, Ready; public string Lock; public System.Func<Reward> Claim; public System.Action Go; }
        (int i, float t0) _sealLit = (-1, -9);   // the quest claimed last: its light runs to the seal
        const float SealLitSecs = 0.9f;

        static string QuestIcon(PeriodCounter c) => c switch
        {
            PeriodCounter.Win => "sword", PeriodCounter.Summon => "portal", PeriodCounter.Upgrade => "gear", PeriodCounter.Titan => "crown", PeriodCounter.Dungeon => "tower",
            PeriodCounter.Arena => "trophy", PeriodCounter.RankUp => "star", PeriodCounter.DailyAll => "clock", _ => "loop",
        };
        System.Action QuestWay(PeriodCounter c) => c switch
        {
            PeriodCounter.Win => () => { _hardTab = false; _chapterOpen = -1; Go(ScreenId.Campaign); }, PeriodCounter.Summon => () => Go(ScreenId.Summon), PeriodCounter.Titan => () => Go(ScreenId.Titan),
            PeriodCounter.Dungeon => () => Go(ScreenId.Dungeon), PeriodCounter.Arena => () => Go(ScreenId.ArenaPvp), PeriodCounter.DailyAll => () => _questsTab = 0, PeriodCounter.WeeklyAll => () => _questsTab = 1,
            _ => () => Go(ScreenId.Heroes),
        };
        QuestItem DailyItem(QuestDef q)
        {
            int p = G.QuestProgress(q.Id); bool claimed = G.QuestClaimed(q.Id); var c = q.Id switch { "win" => PeriodCounter.Win, "summon" => PeriodCounter.Summon, "upgrade" => PeriodCounter.Upgrade, "titan" => PeriodCounter.Titan, _ => PeriodCounter.All };
            return new QuestItem { Name = q.Name, Icon = QuestIcon(c), V = p, Goal = q.Goal, Rw = q.Reward, Claimed = claimed, Ready = p >= q.Goal && !claimed, Claim = () => G.ClaimQuest(q.Id), Go = QuestWay(c) };
        }
        QuestItem PeriodItem(PeriodQuestDef q) => new QuestItem
        {
            Name = q.Name, Icon = QuestIcon(q.Counter), V = G.PeriodProgress(q), Goal = G.PeriodGoal(q), Rw = q.Reward, Claimed = G.PeriodClaimed(q), Ready = G.PeriodReady(q),
            Lock = G.PeriodUnlocked(q) ? null : Words.Unlock(Game.StageLabel(q.UnlockStage - 1)), Claim = () => G.ClaimPeriod(q.Id), Go = QuestWay(q.Counter),
        };

        void DrawQuestsWide(Rect area)
        {
            var period = _questsTab == 1 ? Period.Weekly : Period.Monthly;
            var all = _questsTab == 0 ? DailyQuests.Where(q => q.Id != "all").Select(DailyItem).ToList() : Retention.Of(period).Where(q => q.Counter != PeriodCounter.All).Select(PeriodItem).ToList();
            var prize = _questsTab == 0 ? DailyItem(DailyQuests.First(q => q.Id == "all")) : PeriodItem(Retention.Of(period).First(q => q.Counter == PeriodCounter.All));
            var L = MenuLayout.Seals(Ui.ToBox(area), Mathf.Max(44, Ui.Tap), 3, all.Count);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), Loc.T("quests.title", "Quests"))) { GoBack(); return; }
            int[] waiting = { DailyReadyCount(), G.PeriodReadyCount(Period.Weekly), G.PeriodReadyCount(Period.Monthly) }; Icon[] tabs = { Icon.Light, Icon.Star, Icon.Shadow };
            for (int i = 0; i < 3; i++)
            {
                var t = Ui.ToRect(L.Tabs[i]); bool hit = PrepTool(t, tabs[i], QuestTabs[i], i == _questsTab); Ui.Badge(new Vector2(t.x + 28, t.center.y - 12), waiting[i]);
                if (hit && i != _questsTab) { _questsTab = i; _sealLit = (-1, -9); Sound.I?.Play(UiAudio.Tap); return; }
            }
            var now = G.Now(); var note = Ui.ToRect(L.Note);
            string left = _questsTab == 0 ? Loc.F("quests.day", "New in {t}", ("t", ResetIn(now.Date.AddDays(1) - now))) : Loc.F("quests.day", "New in {t}", ("t", Retention.ResetIn(period, now)));
            Ui.TextOnArt(note, left, 12, Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleRight);

            // ---- the seal: the sigil burns brighter with every quest done ----
            int done = all.Count(q => q.Claimed || q.Ready); float way = done / (float)all.Count, since = Motion.Now - _sealLit.t0, flash = since < SealLitSecs * 2 ? Mathf.Clamp01(1 - Mathf.Abs(since - SealLitSecs) / SealLitSecs) : 0;
            var s = Ui.ToRect(L.Seal); var tint = Color.Lerp(Palette.Hex("#8c6bd6"), Palette.Gold, way);
            SealArt.Sigil(s.center, Mathf.Min(L.Body.H * 1.02f, s.width * 1.8f), tint, 0.22f + 0.5f * way + 0.3f * flash);
            Motion.Glow(s.center, s.width * 1.6f, tint, 0.35f + 0.35f * way + 0.5f * flash);
            for (int i = 0; i < all.Count; i++) SealLine(L.Medals[i], L.Seal, all[i].Claimed, i == _sealLit.i ? since / SealLitSecs : 2);
            if (prize.Ready) Motion.Shine(s.center, s.width * 1.7f, Motion.Now, Palette.Gold, 0.9f);
            Ui.Dot(new Rect(s.x + 3, s.y + 3, s.width - 6, s.height - 6), new Color(0.04f, 0.03f, 0.07f, 0.94f), Palette.Bronze);
            SealArt.Arc(s, 1, new Color(0.62f, 0.52f, 0.36f, 0.35f)); SealArt.Arc(s, prize.Claimed ? 1 : prize.V / (float)prize.Goal, prize.Claimed ? Palette.Good : Palette.Gold);
            var parts = RewardParts(prize.Rw).OrderByDescending(p => p.cur == Icons.Cur.RadiantShard ? 3 : p.cur == Icons.Cur.MysticShard ? 2 : p.cur == Icons.Cur.Tome ? 1 : 0).ToList();
            float art = s.width * 0.4f, bob = Access.ReduceMotion ? 0 : Mathf.Sin(Motion.Now * 1.4f) * 2.5f; var was = GUI.color; GUI.color = new Color(1, 1, 1, prize.Claimed ? 0.45f : 1);
            Icons.Currency(new Rect(s.center.x - art / 2, s.y + s.height * 0.18f + bob, art, art), parts[0].cur, prize.Ready ? 1 : way * 0.8f); GUI.color = was;
            var foot = new Rect(s.x + s.width * 0.16f, s.y + s.height * 0.69f, s.width * 0.68f, 22);
            Ui.Text(foot, prize.Claimed ? Loc.T("quests.done", "Done") : prize.Ready ? Loc.T("quests.claim", "Claim") : $"{prize.V} / {prize.Goal}", s.width > 120 ? 18 : 15, prize.Claimed ? Palette.Good : prize.Ready ? Palette.TrimHi : Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            Ui.TextOnArt(Ui.ToRect(L.Name), prize.Claimed ? Loc.T("quests.all.done", "All finished") : Loc.T("quests.all", "Finish them all"), 14, Palette.Hex("#f3e3c3"), FontStyle.Bold, TextAnchor.MiddleCenter);
            RewardLine(Ui.ToRect(L.Prize), prize.Rw, TextAnchor.MiddleCenter, prize.Claimed ? Palette.Dim : Palette.Text);
            if (Ui.Button(s, "", Ui.Kind.Ghost) && prize.Ready) { ClaimQuestItem(prize, s, -1, true); return; }

            // ---- the quests round it ----
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i]; var m = Ui.ToRect(L.Medals[i]); var w = Ui.ToRect(L.Words[i]); bool l = m.center.x < s.center.x, locked = q.Lock != null; var side = l ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                SealArt.Medal(m, q.Icon, q.Goal > 0 ? q.V / (float)q.Goal : 0, q.Ready && !locked, q.Claimed, locked);
                QuestWords(w, q, locked, side);
                if (!Ui.Button(Ui.ToRect(L.Nodes[i]), "", Ui.Kind.Ghost) || q.Claimed) continue;
                if (locked) { Toast(q.Lock); return; }
                if (q.Ready) { ClaimQuestItem(q, m, i, _questsTab > 0); return; }
                Sound.I?.Play(UiAudio.Tap); q.Go(); return;
            }
        }
        // What a quest asks, how far it is and what it pays: two rows, or up to four where the page is narrow.
        static void QuestWords(Rect w, QuestItem q, bool locked, TextAnchor side)
        {
            bool left = side == TextAnchor.MiddleRight; var dim = Palette.Hex("#a99c86"); string name = Loc.Show(q.Name), more = null;
            if (Ui.MeasureText(name, 14) + 10 > w.width) (name, more) = Halves(name);
            string how = locked ? q.Lock : q.Claimed ? Loc.T("quests.done", "Done") : q.Ready ? Loc.T("quests.tap", "Tap to claim") : $"{Ui.Fmt(System.Math.Min(q.V, q.Goal))} / {Ui.Fmt(q.Goal)}";
            float hw = Mathf.Min(w.width, (float)Ui.MeasureText(how, 13) + 6), pay = q.Claimed || locked ? 0 : RewardWidth(q.Rw), line = more == null ? 20 : 17; bool under = pay > 0 && hw + 12 + pay > w.width;
            float tall = line * (more == null ? 1 : 2) + 22 + (under ? 20 : 0); if (under && tall > w.height + 2) { under = false; pay = 0; tall -= 20; }   // no room: the reward shows when it is claimed
            float y = w.center.y - tall / 2; var ink = locked || q.Claimed ? dim : Palette.Text;
            Ui.TextOnArt(new Rect(w.x, y, w.width, line), name, 14, ink, FontStyle.Bold, side); y += line; if (more != null) { Ui.TextOnArt(new Rect(w.x, y, w.width, line), more, 14, ink, FontStyle.Bold, side); y += line; }
            y += 2; Ui.TextOnArt(left ? new Rect(w.xMax - hw, y, hw, 20) : new Rect(w.x, y, hw, 20), how, 13, locked ? dim : q.Claimed ? Palette.Good : q.Ready ? Palette.TrimHi : Palette.Gold, FontStyle.Bold, side);
            if (pay > 0) RewardLine(under ? new Rect(w.x, y + 20, w.width, 20) : left ? new Rect(w.x, y, w.width - hw - 12, 20) : new Rect(w.x + hw + 12, y, w.width - hw - 12, 20), q.Rw, side, Palette.Text);
        }
        // One line cut in two at the space nearest its middle.
        static (string, string) Halves(string s)
        {
            int at = -1; for (int i = 1; i < s.Length - 1; i++) if (s[i] == ' ' && (at < 0 || Mathf.Abs(i - s.Length / 2) < Mathf.Abs(at - s.Length / 2))) at = i;
            return at < 0 ? (s, null) : (s.Substring(0, at), s.Substring(at + 1));
        }
        static string ResetIn(System.TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes}m" : $"{Mathf.Max(1, t.Minutes)}m";

        void ClaimQuestItem(QuestItem q, Rect from, int i, bool big)
        {
            var rw = q.Claim(); if (rw == null) return;
            Save(); _sealLit = (i, Access.ReduceMotion ? -9 : Motion.Now); Sound.I?.Play(big ? UiAudio.RewardM : UiAudio.RewardS); RewardToast($"{q.Name}: {rw}", rw, from);
        }

        // From a medallion to the seal: faint points, lit once the quest is claimed; run 0 to 1 while its light is on the way.
        static void SealLine(Box a, Box b, bool lit, float run)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 p = new Vector2(a.CenterX, a.Y + a.H / 2), q = new Vector2(b.CenterX, b.Y + b.H / 2), d = q - p; float len = d.magnitude; d /= len; float from = a.W / 2 + 7, to = len - b.W / 2 - 6;
            for (float u = from; u <= to; u += 9)
            {
                var at = p + d * u; bool on = lit && (run >= 1 || (u - from) / Mathf.Max(1, to - from) <= run);
                if (on) { Motion.Glow(at, 15, Palette.Gold, 0.45f); Ui.Dot(new Rect(at.x - 2.5f, at.y - 2.5f, 5, 5), Palette.Hex("#ffd981")); } else Ui.Dot(new Rect(at.x - 2, at.y - 2, 4, 4), new Color(0.75f, 0.68f, 0.55f, 0.4f));
            }
            if (lit && run > 0 && run < 1) Motion.Shine(p + d * Mathf.Lerp(from, to, run), 70, Motion.Now, Palette.TrimHi, 1);
        }

        // A reward as pictures and amounts along one row: from its left, its middle or its right.
        const float RewardPic = 17, RewardGap = 5, RewardApart = 11;
        static float RewardWidth(Reward rw) { var p = RewardParts(rw); return p.Sum(x => RewardPic + RewardGap + (float)Ui.MeasureText(x.amount, 13) + 2) + RewardApart * Mathf.Max(0, p.Count - 1); }
        static void RewardLine(Rect r, Reward rw, TextAnchor side, Color text)
        {
            var parts = RewardParts(rw); const float pic = RewardPic, gap = RewardGap, apart = RewardApart; var w = parts.Select(p => pic + gap + (float)Ui.MeasureText(p.amount, 13) + 2).ToArray();
            int n = parts.Count; float all() => w.Take(n).Sum() + apart * Mathf.Max(0, n - 1); while (n > 1 && all() > r.width) n--;
            float x = side == TextAnchor.MiddleLeft ? r.x : side == TextAnchor.MiddleRight ? r.xMax - all() : r.center.x - all() / 2;
            for (int i = 0; i < n; i++)
            {
                Ui.TextOnArt(new Rect(x + pic + gap, r.y, w[i] - pic - gap + 1, r.height), parts[i].amount, 13, text, FontStyle.Bold, TextAnchor.MiddleLeft);
                Icons.Currency(new Rect(x, r.center.y - pic / 2, pic, pic), parts[i].cur); x += w[i] + apart;
            }
        }
    }
}
