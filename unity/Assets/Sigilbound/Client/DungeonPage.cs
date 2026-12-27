using System;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The dungeons on a wide screen (rects: Core/MenuLayout.Dungeon). Ten floors go down as two flights of stairs in front of the
    // painted door, each with the face of who leads it; one plate tells what waits on the floor picked and what it gives. It was a
    // box of text beside a scrolling list of ten equal rows.
    public sealed partial class App
    {
        int _floorPick; string _floorKey = "";
        static Icon DungeonIcon(DungeonKey k) => k == DungeonKey.Vault ? Icon.Coin : k == DungeonKey.Trial ? Icon.Tome : Icon.Shield;

        void DrawDungeonWide(Rect area)
        {
            var key = _dungeonKey; var D = Trials.Dungeon(key); bool forge = key == DungeonKey.Forge; int best = G.DungeonFloorsCleared(key), runs = G.DungeonRunsLeft(key), open = Mathf.Min(best, Trials.DungeonFloors - 1);
            var sets = (GearSet[])Enum.GetValues(typeof(GearSet)); var L = MenuLayout.Dungeon(Ui.ToBox(area), Mathf.Max(44, Ui.Tap), Trials.Dungeons.Length, forge ? sets.Length : 0);
            string k = key + "/" + open; if (_floorKey != k) { _floorKey = k; _floorPick = open; }   // it opens on the floor to play next
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), Loc.T("dungeon.title", "Dungeons"))) { GoBack(); return; }
            for (int i = 0; i < L.Doors.Length; i++)
            {
                var d = Trials.Dungeons[i];
                if (PrepTool(Ui.ToRect(L.Doors[i]), DungeonIcon(d.Key), d.Name, d.Key == key) && d.Key != key) { _dungeonKey = d.Key; Sound.I?.Play(UiAudio.Tap); return; }
            }
            // The day's runs: lights that go out as you win.
            var rr = Ui.ToRect(L.Runs); Ui.TextOnArt(new Rect(rr.x, rr.y, rr.width, 20), runs > 0 ? Loc.P("dungeon.runs", runs, "{n} run left", "{n} runs left") : Loc.T("dungeon.tomorrow", "Back tomorrow"), 12, runs > 0 ? Palette.Gold : Palette.Hex("#c9bda6"), FontStyle.Bold);
            for (int i = 0; i < Trials.DungeonRuns; i++)
            {
                var at = new Vector2(rr.center.x + (i - (Trials.DungeonRuns - 1) / 2f) * 20, rr.y + 32); bool lit = i < runs;
                if (lit) Motion.Glow(at, 30, Palette.Gold, 0.5f);
                Ui.Dot(new Rect(at.x - 5, at.y - 5, 10, 10), lit ? Palette.Gold : Palette.Panel2, lit ? Palette.TrimHi : Palette.Line);
            }

            var ln = Ui.ToRect(L.Line); var el = G.TodayElement; string lean = Loc.F("dungeon.lean", "Today's foes lean {el}: bring {with}.", ("el", Ui.ColorTag(ElName(el), Palette.Element(el))), ("with", string.Join(", ", Elements.Where(e => Strong(e) == el).Select(e => Ui.ColorTag(ElName(e), Palette.Element(e))))));
            if (ln.width > 430) lean += "  " + Loc.T("dungeon.loss", "A loss doesn't use a run.");
            Ui.Round(ln, new Color(0.04f, 0.03f, 0.06f, 0.6f), null, 12);
            Ui.Text(new Rect(ln.x + 12, ln.center.y - 20, ln.width - 24, 20), forge ? Loc.F("dungeon.forging", "Forging {set}: {what}", ("set", Ui.ColorTag(G.ForgeSet.ToString(), Palette.Gold)), ("what", SetBonus(G.ForgeSet).desc)) : ln.width > 560 ? D.Blurb : Loc.F("dungeon.gives", "Gives {what}", ("what", D.Reward)), 13, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(ln.x + 12, ln.center.y, ln.width - 24, 19), lean, 12, Palette.Hex("#d6c7a6"));
            if (forge)   // the set to forge: its weapon as a picture, the chosen one lit
                for (int i = 0; i < sets.Length; i++)
                {
                    float s = L.Sets.H - 4; var b = new Rect(L.Sets.X + i * (L.Sets.H + 4) + 2, L.Sets.Y + 2, s, s); bool on = G.ForgeSet == sets[i];
                    if (on) Motion.Glow(b.center, s * 1.8f, Palette.Gold, 0.6f);
                    Ui.Dot(b, GearDark, on ? Palette.Gold : Palette.Bronze); Icons.Painted(new Rect(b.x + s * 0.08f, b.y + s * 0.08f, s * 0.84f, s * 0.84f), GearIcon(Slot.Weapon, sets[i]), on ? 1f : 0.6f);
                    if (Ui.Button(new Rect(b.x - 2, b.y - 2, L.Sets.H, L.Sets.H), "", Ui.Kind.Ghost) && !on) { G.ForgeSet = sets[i]; Save(); Sound.I?.Play(UiAudio.Tap); }
                }

            // ---- the stairs ----
            int n = Trials.DungeonFloors; Box At(int f) => MenuLayout.DungeonStop(L, f, n, Trials.IsBossFloor(f));
            for (int f = 0; f + 1 < n; f++) RoadDots(At(f), At(f + 1), f, f < best);
            float pulse = Access.ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(Motion.Now * 3);
            for (int f = 0; f < n; f++)
            {
                var r = Ui.ToRect(At(f)); bool boss = Trials.IsBossFloor(f), can = f <= best, done = f < best, next = f == best && runs > 0, on = f == _floorPick; var last = Trials.DungeonWaves(key, f, el).Last(); var lead = last.FirstOrDefault(e => e.Boss) ?? last[1];
                if (next) Motion.Shine(r.center, r.width * 2.1f, Motion.Now, Palette.Gold, 0.7f + 0.3f * pulse); else if (on) Motion.Glow(r.center, r.width * 1.8f, Palette.Gold, 0.55f);
                RoadFace(r, lead, on || next ? Palette.TrimHi : done ? Palette.Gold : Palette.Bronze, can ? 1 : 0.38f, on ? 3 : 2);
                if (boss) Icons.Draw(new Rect(r.center.x - 10, r.y - 13, 20, 16), Icon.Crown, can ? Palette.Gold : Palette.Dim);
                if (done || !can)
                {
                    var b = new Rect(r.xMax - 15, r.yMax - 17, 18, 18);
                    Ui.Dot(b, done ? Palette.Hex("#123d22") : Palette.Panel2, done ? Palette.Good : Palette.Bronze); Icons.Draw(new Rect(b.x + 4, b.y + 4, 10, 10), done ? Icon.Check : Icon.Lock, done ? Palette.Good : Palette.Dim);
                }
                Ui.TextOnArt(new Rect(r.center.x - 30, r.yMax + 3, 60, 16), Loc.F("dungeon.lv", "Lv {n}", ("n", Trials.FloorLevel(f))), 12, on || next ? Palette.Gold : can ? Palette.Text : Palette.Dim, FontStyle.Bold);
                float hit = Mathf.Min(L.Road.W / n, Mathf.Max(r.width, 48));
                if (Ui.Button(new Rect(r.center.x - hit / 2, r.y, hit, r.height + MenuLayout.FloorLabelH), "", Ui.Kind.Ghost)) { if (on && can && runs > 0) { OpenDungeonPrep(key, f); return; } _floorPick = f; Sound.I?.Play(UiAudio.Tap); }
            }
            FloorPlate(L, key, _floorPick, best, runs);
        }

        // The floor picked: who waits at its end, what it gives, and the way in.
        void FloorPlate(MenuLayout.DungeonRects L, DungeonKey key, int f, int best, int runs)
        {
            Ui.Round(Ui.ToRect(L.Plate), new Color(0.045f, 0.035f, 0.07f, 0.9f), Palette.Trim, 10);
            bool can = f <= best, boss = Trials.IsBossFloor(f); var l = Ui.ToRect(L.Label); float y = l.center.y - 31;
            Ui.Text(new Rect(l.x, y, l.width, 24), Loc.F("dungeon.floor", "Floor {n}", ("n", f + 1)) + (boss ? " " + Ui.ColorTag(Loc.T("road.boss", "Boss"), Palette.Gold) : ""), 18, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(l.x, y + 24, l.width, 18), Loc.F("dungeon.level", "Level {n}", ("n", Trials.FloorLevel(f))), 13, Palette.Hex("#d6c7a6"));
            Ui.Text(new Rect(l.x, y + 43, l.width, 17), Loc.F("dungeon.stars", "{n}-star team", ("n", Trials.FloorStars(f))), 12, Palette.Hex("#c9bda6"));

            var wave = Trials.DungeonWaves(key, f, G.TodayElement).Last(); float ew = Mathf.Min(92, L.Enemies.W / wave.Count), d = Mathf.Min(L.Enemies.H - 20, ew - 12), x0 = L.Enemies.CenterX - ew * wave.Count / 2;
            for (int i = 0; i < wave.Count; i++)
            {
                var e = wave[i]; float cx = x0 + ew * (i + 0.5f); var r = new Rect(cx - d / 2, L.Enemies.Y + 1, d, d);
                RoadFace(r, e, e.Boss ? Palette.Gold : Palette.Element(e.El), 1, 2); Ui.ElementBadge(new Rect(r.x - 5, r.yMax - 16, 19, 19), e.El);
                if (e.Boss) Icons.Draw(new Rect(r.xMax - 12, r.y - 2, 18, 15), Icon.Crown, Palette.Gold);
                Ui.Text(new Rect(cx - ew / 2 + 1, r.yMax + 1, ew - 2, 16), e.Template.ShortName, 12, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            }

            // Everything it gives, first-clear extras included, in at most three lines.
            var rw = Trials.DungeonRewards(key, f, f >= best); bool forge = key == DungeonKey.Forge; int rar = Trials.ForgeRarity(f); int extra = rw.Common + rw.Mystic;
            int rows = (forge ? 1 : 0) + (rw.Xp > 0 ? 1 : 0) + (rw.Gold > 0 ? 1 : 0) + (rw.Essence > 0 ? 1 : 0) + (extra > 0 ? 1 : 0); float rh = Mathf.Min(27, L.Drops.H / rows), dy = L.Drops.Y + (L.Drops.H - rows * rh) / 2;
            Rect Drop(string text, Color c) { var r = new Rect(L.Drops.X, dy, rh - 3, rh - 3); Ui.Text(new Rect(r.xMax + 7, dy, L.Drops.W - rh - 4, rh - 3), text, 13, c, FontStyle.Bold); dy += rh; return r; }
            if (forge) Icons.Painted(Drop(GearRarityNames[rar], Palette.GearRarity(rar)), GearIcon(Slot.Weapon, G.ForgeSet));
            if (rw.Gold > 0) Icons.Currency(Drop(Ui.Fmt(rw.Gold), Palette.Text), Icons.Cur.Gold);
            if (rw.Xp > 0) Icons.Draw(Drop(Loc.F("dungeon.xp", "{n} XP", ("n", Ui.Fmt(rw.Xp))), Palette.Text), Icon.Climb, Palette.Good);
            if (rw.Essence > 0) Icons.Currency(Drop(rw.Essence.ToString(), Palette.Text), Icons.Cur.Essence);
            if (extra > 0) Icons.Currency(Drop(rw.Tome > 0 ? Loc.T("dungeon.first.boss", "+ tome, first win") : Loc.T("dungeon.first", "first win"), Palette.Good), rw.Mystic > 0 ? Icons.Cur.MysticShard : Icons.Cur.WornShard);

            var go = Ui.ToRect(L.Go); bool play = can && runs > 0;
            if (Ui.Button(go, !can ? Loc.T("road.locked", "Locked") : runs <= 0 ? Loc.T("events.tomorrow", "Tomorrow") : Loc.T("road.team", "Team") + " \u25B6", play ? Ui.Kind.Primary : Ui.Kind.Secondary, 16, play)) OpenDungeonPrep(key, f);
            else if (!can) Ui.Text(new Rect(go.x - 6, go.yMax + 1, go.width + 12, 15), Loc.F("dungeon.clear", "Clear floor {n} first", ("n", f)), 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
        }
    }
}
