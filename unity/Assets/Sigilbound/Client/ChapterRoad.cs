using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // An open chapter (rects: Core/MapLayout.Road). The map moves in on the chapter and its six stages stand along a road, each with
    // the face of who leads it; the plate under them tells about the one picked, with one lit button. It was a list of six rows,
    // each with its own framed button, in a second gold frame over the map.
    public sealed partial class App
    {
        int _roadChapter = -1, _roadPick = -1; float _roadT0;
        const float RoadZoom = 2.1f, RoadSecs = 0.5f;

        void DrawChapterRoad(Rect a, Texture2D paint, int c, Vector2 at, bool hard)
        {
            float tap = Mathf.Max(44, Ui.Tap), t = Motion.Now - _roadT0, k = Access.ReduceMotion ? 1 : UiMotion.Smooth(Mathf.Clamp01(t / RoadSecs)), show = Access.ReduceMotion ? 1 : Mathf.Clamp01((t - RoadSecs * 0.45f) / 0.3f);
            var L = MapLayout.Road(Ui.ToBox(a), tap); int first = c * StagesPerChapter, progress = hard ? G.S.hardCleared : G.S.cleared;
            if (_roadPick < first || _roadPick >= first + StagesPerChapter) _roadPick = Mathf.Clamp(progress, first, first + StagesPerChapter - 1);

            // ---- the painting, moving in ----
            if (Event.current.type == EventType.Repaint)
            {
                if (paint != null)
                {
                    var v = MapLayout.RoadView(at.x, at.y, MapLayout.Aspect(c >= ClassicChapters), a.width / a.height, RoadZoom);
                    float x = Mathf.Lerp(0, v.X, k), y = Mathf.Lerp(0, v.Y, k), w = Mathf.Lerp(1, v.W, k), h = Mathf.Lerp(1, v.H, k);
                    GUI.DrawTextureWithTexCoords(a, paint, new Rect(x, 1 - y - h, w, h));
                }
                else GUI.DrawTexture(a, MapTexture(c >= ClassicChapters ? 2 : 1), ScaleMode.StretchToFill);
                GUI.DrawTexture(a, Ui.Solid(new Color(0.03f, 0.02f, 0.05f, 0.42f * k)));
                Ui.Shade(new Rect(a.x, a.y, a.width, 84), 0.9f * k, true); Ui.Shade(new Rect(a.x, L.Plate.Y - 40, a.width, a.yMax - L.Plate.Y + 40), 0.9f * k);
                Ui.Round(a, Color.clear, Palette.Trim, 4);
            }
            var keep = GUI.color; GUI.color = new Color(keep.r, keep.g, keep.b, keep.a * show);
            try { RoadContents(L, c, first, progress, hard, tap); } finally { GUI.color = keep; }
        }

        void RoadContents(MapLayout.RoadRects L, int c, int first, int progress, bool hard, float tap)
        {
            // ---- the chapter's name, and the way to its neighbours ----
            int c0 = c < ClassicChapters ? 0 : ClassicChapters, c1 = c < ClassicChapters ? ClassicChapters : Chapters.Length, lvl = hard ? Game.HardLvl : 0;
            string name = $"{c + 1}. {Chapters[c]}";
            Ui.Banner(Ui.ToRect(L.Title), name, Ui.FitSize(name, L.Title.W - 70, 17, 12, true));
            if (c > c0 && RoadArrow(Ui.ToRect(L.Prev), Icon.Back)) { _chapterOpen = c - 1; return; }
            if (c + 1 < c1 && RoadArrow(Ui.ToRect(L.Next), Icon.Next)) { _chapterOpen = c + 1; return; }
            if (RoadArrow(Ui.ToRect(L.Close), Icon.Close)) { _chapterOpen = -1; return; }
            string story = StoryOf(c), line = $"{Game.ChapterElement(c)} · Lv {Game.StageLevel(first) + lvl}–{Game.StageLevel(first + StagesPerChapter - 1) + lvl}{(hard ? " · Hard" : "")}";
            Ui.Text(Ui.ToRect(L.Story), story ?? line, 12, Palette.Hex("#efe4cd"), FontStyle.Italic, TextAnchor.MiddleCenter, true);

            // ---- the road ----
            bool Open(int i) => hard ? G.HardOpen(i) : i <= G.S.cleared;
            for (int s = 0; s + 1 < StagesPerChapter; s++) RoadDots(MapLayout.RoadStop(L, s, StagesPerChapter), MapLayout.RoadStop(L, s + 1, StagesPerChapter), s, first + s < progress);
            for (int s = 0; s < StagesPerChapter; s++)
            {
                int idx = first + s; var r = Ui.ToRect(MapLayout.RoadStop(L, s, StagesPerChapter)); bool open = Open(idx), clear = idx < progress, next = idx == progress && open, on = idx == _roadPick, boss = Game.IsBossStage(idx);
                var wave = WavesFor(idx, hard).Last(); var lead = wave.FirstOrDefault(e => e.Boss) ?? wave.OrderByDescending(e => e.Template.Rarity).First();
                float pulse = Access.ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(Motion.Now * 3);
                if (next) Motion.Shine(r.center, r.width * 2.1f, Motion.Now, Palette.Gold, 0.7f + 0.3f * pulse);
                else if (on) Motion.Glow(r.center, r.width * 1.8f, Palette.Gold, 0.55f);
                RoadFace(r, lead, on || next ? Palette.TrimHi : clear ? Palette.Gold : Palette.Bronze, open ? 1 : 0.38f, on ? 3 : 2);
                if (boss) Icons.Draw(new Rect(r.center.x - 11, r.y - 15, 22, 18), Icon.Crown, open ? Palette.Gold : Palette.Dim);
                if (clear || !open)
                {
                    var b = new Rect(r.xMax - 17, r.yMax - 19, 20, 20);
                    Ui.Dot(b, clear ? Palette.Hex("#123d22") : Palette.Panel2, clear ? Palette.Good : Palette.Bronze); Icons.Draw(new Rect(b.x + 4, b.y + 4, 12, 12), clear ? Icon.Check : Icon.Lock, clear ? Palette.Good : Palette.Dim);
                }
                float lw = L.Road.W / StagesPerChapter;
                Ui.TextOnArt(new Rect(r.center.x - 30, r.yMax + 1, 60, 16), Game.StageLabel(idx), 13, on || next ? Palette.Gold : open ? Palette.Text : Palette.Dim, FontStyle.Bold);
                float nw = Mathf.Min(lw * 1.25f, 2 * Mathf.Min(r.center.x - L.Road.X, L.Road.XMax - r.center.x) + 12);   // neighbours stand at other heights
                if (lw >= 96) Ui.TextOnArt(new Rect(r.center.x - nw / 2, r.yMax + 16, nw, 15), StoryScenes.StopName(idx) ?? "", 11, open ? Palette.Hex("#d6c7a6") : Palette.Dim);
                if (Ui.Button(new Rect(r.center.x - Mathf.Max(r.width, tap) / 2, r.y, Mathf.Max(r.width, tap), r.height + MapLayout.RoadLabelH), "", Ui.Kind.Ghost))
                {
                    if (on && open) { OpenPrep(idx, false, ScreenId.Campaign, hard); return; }
                    _roadPick = idx; Sound.I?.Play(UiAudio.Tap);
                }
            }
            RoadPlate(L, _roadPick, hard, progress, Open(_roadPick));
        }

        static bool RoadArrow(Rect r, Icon i)
        {
            var d = new Rect(r.center.x - 15, r.center.y - 15, 30, 30);
            Ui.Dot(d, new Color(0.04f, 0.03f, 0.06f, 0.78f), Palette.Trim); Icons.Draw(new Rect(d.x + 8, d.y + 8, 14, 14), i, Palette.Hex("#ffe7b0"));
            return Ui.Button(r, "", Ui.Kind.Ghost);
        }

        // A face in a ring, with its element's mark when there is room.
        static void RoadFace(Rect r, EnemySpec e, Color ring, float dim, float edge)
        {
            Ui.Dot(new Rect(r.x - edge, r.y - edge, r.width + 2 * edge, r.height + 2 * edge), ring);
            Ui.Dot(r, Palette.Bg);
            if (!Portraits.Round(r, e.Template.Id, dim)) Icons.Draw(new Rect(r.x + r.width * 0.25f, r.y + r.height * 0.25f, r.width * 0.5f, r.height * 0.5f), Icons.ForElement(e.El), Palette.Element(e.El) * new Color(dim, dim, dim, 1));
        }

        // Footprints of light from one stop to the next, on a gentle curve: gold where the player has walked.
        static void RoadDots(Box a, Box b, int s, bool walked)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 p = new Vector2(a.CenterX, a.Y + a.H / 2), q = new Vector2(b.CenterX, b.Y + b.H / 2), d = q - p; float len = d.magnitude; d /= len;
            var side = new Vector2(-d.y, d.x) * (s % 2 == 0 ? 12 : -12); float from = a.W / 2 + 7, to = len - b.W / 2 - 7;
            for (float u = from; u <= to; u += 11)
            {
                var at = p + d * u + side * Mathf.Sin(u / len * Mathf.PI);
                if (walked) { Motion.Glow(at, 16, Palette.Gold, 0.4f); Ui.Dot(new Rect(at.x - 2.5f, at.y - 2.5f, 5, 5), Palette.Hex("#ffd981")); }
                else Ui.Dot(new Rect(at.x - 2, at.y - 2, 4, 4), new Color(0.75f, 0.68f, 0.55f, 0.45f));
            }
        }

        // The stage picked: who waits there, what it gives, and the way in.
        void RoadPlate(MapLayout.RoadRects L, int idx, bool hard, int progress, bool open)
        {
            bool clear = idx < progress;
            Ui.Round(Ui.ToRect(L.Plate), new Color(0.045f, 0.035f, 0.07f, 0.9f), Palette.Trim, 10);
            var l = Ui.ToRect(L.Label); var best = clear ? G.BestOf(hard ? BestTimes.Hard(idx) : BestTimes.Stage(idx)) : null; float y = l.center.y - (best != null ? 31 : 22);
            Ui.Text(new Rect(l.x, y, l.width, 24), $"{Game.StageLabel(idx)}{(Game.IsBossStage(idx) ? " " + Ui.ColorTag(Loc.T("road.boss", "Boss"), Palette.Gold) : "")}", 18, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(l.x, y + 24, l.width, 18), StoryScenes.StopName(idx) ?? "", 13, Palette.Hex("#d6c7a6"));
            if (best != null) Ui.Text(new Rect(l.x, y + 43, l.width, 17), Loc.F("road.best", "Best {time}", ("time", BestTimes.Clock(best.Seconds))), 12, Palette.Dim);

            var wave = WavesFor(idx, hard).Last(); float ew = Mathf.Min(92, L.Enemies.W / wave.Count), d = Mathf.Min(L.Enemies.H - 32, ew - 10), x0 = L.Enemies.CenterX - ew * wave.Count / 2;
            for (int i = 0; i < wave.Count; i++)
            {
                var e = wave[i]; float cx = x0 + ew * (i + 0.5f); var r = new Rect(cx - d / 2, L.Enemies.Y + 1, d, d);
                RoadFace(r, e, e.Boss ? Palette.Gold : Palette.Element(e.El), 1, 2);
                Ui.ElementBadge(new Rect(r.x - 5, r.yMax - 16, 19, 19), e.El);
                Ui.Text(new Rect(cx - ew / 2 + 1, r.yMax + 1, ew - 2, 16), e.Template.ShortName, 12, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(cx - ew / 2 + 1, r.yMax + 15, ew - 2, 15), "Lv" + e.ShownLevel, 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
            }

            var rw = hard ? Game.HardRewards(idx, !clear) : Game.StageRewards(idx, !clear); int shards = rw.Common + rw.Mystic + rw.Radiant, rows = shards > 0 ? 3 : 2; float rh = Mathf.Min(27, L.Drops.H / rows), dy = L.Drops.Y + (L.Drops.H - rows * rh) / 2;
            Rect Drop(string text) { var r = new Rect(L.Drops.X, dy, rh - 3, rh - 3); Ui.Text(new Rect(r.xMax + 7, dy, L.Drops.W - rh - 4, rh - 3), text, 13, Palette.Text, FontStyle.Bold); dy += rh; return r; }
            Icons.Currency(Drop(Ui.Fmt(rw.Gold)), Icons.Cur.Gold);
            if (shards > 0) Icons.Currency(Drop("+" + shards), rw.Radiant > 0 ? Icons.Cur.RadiantShard : rw.Mystic > 0 ? Icons.Cur.MysticShard : Icons.Cur.WornShard);
            Icons.Painted(Drop($"{(Game.IsBossStage(idx) ? 90 : 45)}%"), GearIcon(Slot.Chest, GearSet.Vigor));

            // It opens team setup, so it says so (UX review #14: it read "Battle").
            if (Ui.Button(Ui.ToRect(L.Go), open ? Loc.T("road.team", "Team") + " \u25B6" : Loc.T("road.locked", "Locked"), open ? Ui.Kind.Primary : Ui.Kind.Secondary, 16, open)) OpenPrep(idx, false, ScreenId.Campaign, hard);
            else if (!open) Ui.Text(new Rect(L.Go.X - 6, L.Go.YMax + 1, L.Go.W + 12, 15), hard && idx >= G.S.cleared ? Words.Unlock(Game.StageLabel(idx)) : Words.Unlock((hard ? "Hard " : "") + Game.StageLabel(idx - 1)), 11, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
        }
    }
}
