// Campaign world map (docs/sigilbound/PLAN.md steps 8 and 38), shown in landscape, with an Act I / Act II switch. Sigilbound's own land:
// a parchment map generated in code (noise coastlines raised along the road, hills and a
// vignette), a dashed road through ten chapter medallions (element icon, number, six pips for the
// stages cleared, lock when locked), the open chapter's road (ChapterRoad.cs), and a track
// of the real boss first-clear rewards (a Mystic Shard per chapter boss, plus a Radiant Shard
// every third chapter: Game.StageRewards). Normal/Hard switch top-left. Portrait keeps the list.
using System.Collections.Generic;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        // Chapter positions on the map, as fractions of its width and height (a winding road west to east).
        static readonly Vector2[] MapPoints =
        {
            new Vector2(0.07f, 0.68f), new Vector2(0.17f, 0.40f), new Vector2(0.27f, 0.62f), new Vector2(0.37f, 0.33f), new Vector2(0.47f, 0.58f),
            new Vector2(0.56f, 0.30f), new Vector2(0.65f, 0.60f), new Vector2(0.75f, 0.36f), new Vector2(0.85f, 0.64f), new Vector2(0.93f, 0.34f),
        };
        // Act 2 (chapters 11-15): along the storm coast from the harbour.
        static readonly Vector2[] MapPoints2 =
        {
            new Vector2(0.12f, 0.62f), new Vector2(0.31f, 0.36f), new Vector2(0.5f, 0.64f), new Vector2(0.69f, 0.36f), new Vector2(0.88f, 0.6f),
        };
        // Act I on the owner's painted world map (skin "bg_campaign"): each chapter on painted land, from the
        // western forests over the northern passes and the heartland to the corrupted east, the Last Pyre
        // deep in it. Fractions of the painting (its ornate border takes ~8% at the sides, ~7% top and bottom).
        static readonly Vector2[] PaintedPoints = ToV(MapLayout.Act1Painted);   // Core/MapLayout (the label tests use them too)
        static Vector2[] ToV((float x, float y)[] p) { var v = new Vector2[p.Length]; for (int i = 0; i < p.Length; i++) v[i] = new Vector2(p[i].x, p[i].y); return v; }
        static bool PaintedMap => Skin.Tex("bg_campaign") != null;
        static Vector2[] Act1Points => PaintedMap ? PaintedPoints : MapPoints;
        // Act II on the owner's painted storm-coast map (skin "bg_campaign2"), each chapter on its landmark:
        // the Saltreach harbour below the lighthouse, the drowned shrine in the fens, the barrow stones,
        // the burning great tree, and the Hollow King's spire on the far cliff.
        static readonly Vector2[] PaintedPoints2 = ToV(MapLayout.Act2Painted);
        static bool PaintedMap2 => Skin.Tex("bg_campaign2") != null;
        static Vector2[] Act2Points => PaintedMap2 ? PaintedPoints2 : MapPoints2;
        static readonly Texture2D[] _mapTex = new Texture2D[2];
        int _act; // 0 = follow progress, else 1 or 2 (the Act I / Act II switch)


        // The one-time Act II intro: shown on the campaign screen when the pop-up queue says it's its turn
        // (App.CheckPopups), so it never lands on top of a tip or the tutorial.
        bool Act2IntroPending() => G.S.cleared >= ClassicStages && PlayerPrefs.GetInt("sb.act2Intro", 0) == 0;
        void ShowAct2Intro()
        {
            PlayerPrefs.SetInt("sb.act2Intro", 1); PlayerPrefs.Save();
            _act = 2;
            Modal(Act2Title, 300, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, b.height - 56), Act2Intro, 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                if (ModalFooter(b, "To Saltreach")) CloseModal();
            });
        }

        // The map's labels, laid out once per set of inputs (Core MapLayout.LabelCache, L370): laying them out on every IMGUI pass
        // cost 14-28 ms a pass on a desktop CPU and made the map lag on phones (builds 1800-1873).
        readonly MapLayout.LabelCache _mapLabels = new MapLayout.LabelCache();
        // The map's CPU time in its Layout pass (no drawing happens there), for the tour's SBMAPCOST line: the last pass that
        // laid the labels out (open) and the last one that reused them (pass).
        internal static float MapOpenMs = -1, MapPassMs = -1;
        internal static int MapPasses;

        void DrawWorldMap(Rect area)
        {
            // Ui.Cover is a static: whatever happens while the map draws, the next screen must not inherit it
            // (code review L2: an exception left every button under the old stage list dead).
            bool timed = Event.current.type == EventType.Layout;
            long t0 = timed ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            int misses = _mapLabels.Misses;
            try { DrawWorldMapInner(area); }
            finally { Ui.Cover = null; Ui.OnTop = false; }
            if (timed)
            {
                float ms = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                if (_mapLabels.Misses != misses) MapOpenMs = ms; else MapPassMs = ms;
                MapPasses++;
            }
        }

        void DrawWorldMapInner(Rect area)
        {
            bool hard = _hardTab && G.S.cleared > 0;
            int progressAll = hard ? G.S.hardCleared : G.S.cleared;
            int act = MapAct(hard);
            var pts = act == 1 ? Act1Points : Act2Points;
            int c0 = act == 1 ? 0 : ClassicChapters, cn = act == 1 ? ClassicChapters : Chapters.Length - ClassicChapters;
            bool listOpen = _chapterOpen >= 0 && _chapterOpen < Chapters.Length;
            // No room for the switches in the top bar (a 4:3 tablet in landscape): they get their own row above the painting.
            // The whole screen's rects come from Core MapLayout.Campaign (the layout tests and the owner's sheet use the same):
            // the card and counter in a column beside the painting where there is room, on the tablet a switch row above it.
            bool switchRow = Ui.Landscape && !SwitchesInBar;
            var tpts = new List<(float x, float y)>(pts.Length); foreach (var v in pts) tpts.Add((v.x, v.y));
            var lay = MapLayout.Campaign(Ui.ToBox(area), switchRow, hard, G.OrchardOpen, act == 2, tpts, Ui.Tap);
            if (switchRow)
            {
                var (rowCard, rowSwitches) = MapLayout.SwitchRow(lay.Row, G.OrchardOpen);
                DrawCampaignSwitches(Ui.ToRect(rowSwitches));
                if (G.OrchardOpen && !hard) OrchardEntryCard(Ui.ToRect(rowCard));
            }
            var map = Ui.ToRect(lay.Map);
            // The paintings keep their shape (UI/UX review #8: drawn StretchToFill, landmarks widened up to 55% on
            // 20:9 phones): cropped to fill, or letterboxed on a dark parchment band when cropping would cut off a
            // chapter. The medallions are placed on the drawn image, so they stay on their landmarks at any aspect.
            var paint = act == 1 && PaintedMap ? Skin.Tex("bg_campaign") : act == 2 && PaintedMap2 ? Skin.Tex("bg_campaign2") : null;
            var img = map;
            if (paint != null)
            {
                img = Ui.ToRect(lay.Img);   // the painting's shape (MapLayout.Aspect), not the imported texture's 2:1
                if (Event.current.type == EventType.Repaint)
                {
                    if (lay.Column.W > 0) Ui.Round(Ui.ToRect(lay.Column), new Color(0.07f, 0.05f, 0.1f, 0.9f), Palette.Trim, 10);
                    var vis = Rect.MinMaxRect(Mathf.Max(map.x, img.x), Mathf.Max(map.y, img.y), Mathf.Min(map.xMax, img.xMax), Mathf.Min(map.yMax, img.yMax));
                    var uv = new Rect((vis.x - img.x) / img.width, 1 - (vis.yMax - img.y) / img.height, vis.width / img.width, vis.height / img.height);
                    GUI.DrawTextureWithTexCoords(vis, paint, uv);
                    Ui.Round(vis, Color.clear, Palette.Trim, 4);   // one line round the painting's own border: map and frame are the same rectangle
                }
            }
            else { GUI.DrawTexture(map, MapTexture(act), ScaleMode.StretchToFill); Ui.Round(map, Color.clear, Palette.Trim, 12); } // gilded frame (the drawn map is generated for any shape)

            if (listOpen && Event.current.type == EventType.Repaint && _roadChapter != _chapterOpen) { _roadChapter = _chapterOpen; _roadT0 = Motion.Now; _roadPick = -1; }
            if (!listOpen) _roadChapter = -1;
            else
            {
                // The open chapter takes the painting's place (ChapterRoad.cs); the counter and rewards beside it stay.
                var over = new Rect(img.x, img.y, img.width, lay.TrackInColumn || lay.Track.H <= 0 ? img.height : lay.Track.YMax - img.y);
                if (paint == null) over = map;
                DrawChapterRoad(over, paint, _chapterOpen, pts[_chapterOpen - c0], hard);
                if (lay.TrackInColumn) { MapCounter(lay, hard); DrawRewardColumn(Ui.ToRect(lay.Track), c0, cn, hard); if (G.OrchardOpen && !hard) OrchardEntryCard(Ui.ToRect(lay.Card)); }
                return;
            }

            // Road: dashes between consecutive medallions.
            for (int k = 0; k + 1 < cn; k++)
            {
                int c = c0 + k;
                Vector2 a = MapPos(img, pts[k]), b = MapPos(img, pts[k + 1]);
                bool walked = (c + 1) * StagesPerChapter <= (hard ? G.S.hardCleared : G.S.cleared);
                int dashes = Mathf.Max(3, Mathf.RoundToInt(Vector2.Distance(a, b) / 14));
                for (int d = 0; d < dashes; d += 2)
                {
                    var p = Vector2.Lerp(a, b, (d + 0.5f) / dashes);
                    Ui.Round(new Rect(p.x - 2.5f, p.y - 2.5f, 5, 5), walked ? Palette.Gold : new Color(0.25f, 0.18f, 0.1f, 0.8f), null, 2);
                }
            }

            // The Ember Orchard's way in (once 14-6 is won): a card in the map's lower left corner, on both acts.
            MaybeOrchardReveal();
            bool orchardCard = G.OrchardOpen && !hard && !switchRow;   // else it is in the switch row
            if (orchardCard) OrchardEntryCard(Ui.ToRect(lay.Card));
            // Medallions.
            int progress = progressAll;
            int current = Mathf.Min(Chapters.Length - 1, progress / StagesPerChapter);
            // Medallions sized from the painting's height, labels placed clear of every medallion, label, the title
            // ribbon and the counter (Core/MapLayout, step 138: they piled on each other on the 20:9 phone).
            float s = MapLayout.MedalSize(img.height);
            var banner = Ui.ToRect(lay.Banner);
            var counter = Ui.ToRect(lay.Counter);
            var centres = new (float x, float y)[cn]; var widths = new float[cn]; var widths2 = new float[cn];
            var lst = Ui.Label(11, null, FontStyle.Bold);
            for (int k = 0; k < cn; k++)
            {
                var p0 = MapPos(img, pts[k]); centres[k] = (p0.x, p0.y);
                float pad = switchRow ? MapLayout.LabelPadShort : MapLayout.LabelPad;
                widths[k] = Mathf.Min(200, lst.CalcSize(new GUIContent(Chapters[c0 + k])).x + pad);
                var (l1, l2) = MapLayout.Split(Chapters[c0 + k]);   // the two-line form, for a long name with no clear one-line spot
                widths2[k] = l2 == null ? 0 : Mathf.Max(lst.CalcSize(new GUIContent(l1)).x, lst.CalcSize(new GUIContent(l2)).x) + pad;
            }
            // Labels keep off the banner (to 2 under its ribbon) and the counter, inside the painting's gilt frame.
            var keepOut = MapLayout.CampaignKeepOut(lay, orchardCard);
            var bounds = paint != null ? lay.LabelBounds : Ui.ToBox(map);
            var labels = _mapLabels.Get(centres, s, widths, keepOut, bounds, switchRow, widths2, settle: switchRow);   // read-only
            for (int k = 0; k < cn; k++)
            {
                int c = c0 + k;
                int first = c * StagesPerChapter;
                bool locked = hard ? first > G.S.hardCleared || first >= G.S.cleared : first > G.S.cleared;
                int done = Mathf.Clamp(progress - first, 0, StagesPerChapter);
                var p = MapPos(img, pts[k]);
                var m = new Rect(p.x - s / 2, p.y - s / 2, s, s);
                int rad = Mathf.RoundToInt(s / 2);
                if (c == current && !locked) Ui.Round(new Rect(m.x - s * 0.2f, m.y - s * 0.2f, s * 1.4f, s * 1.4f), new Color(1f, 0.85f, 0.4f, 0.28f), null, Mathf.RoundToInt(s * 0.7f));
                var el = Game.ChapterElement(c);
                Ui.Round(m, locked ? Palette.Panel2 : Palette.Card, _chapterOpen == c ? Palette.TrimHi : locked ? Palette.Bronze : Palette.Trim, rad);
                // Open chapters show the painted element medallion inside a ring of the element's colour.
                bool medal = false;
                if (!locked)
                {
                    Ui.Round(new Rect(m.x + 2, m.y + 2, s - 4, s - 4), Palette.Card, Palette.Element(el), rad - 2);
                    medal = Icons.PaintedElement(new Rect(m.x + s * 0.1f, m.y + s * 0.08f, s * 0.8f, s * 0.8f), el);
                }
                if (!medal) Icons.Draw(new Rect(m.x + s * 0.18f, m.y + s * 0.14f, s * 0.64f, s * 0.64f), locked ? Icon.Lock : Icons.ForElement(el), locked ? Palette.Dim : Palette.Element(el));
                Ui.Text(new Rect(m.x, m.yMax - 18, s, 14), (c + 1).ToString(), 11, locked ? Palette.Dim : Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
                // Six pips: stages cleared in this chapter.
                for (int q = 0; q < StagesPerChapter; q++)
                    Ui.Round(new Rect(p.x - 21 + q * 7.5f, m.yMax + 3, 6, 6), q < done ? Palette.Gold : new Color(0, 0, 0, 0.55f), Palette.TrimLo, 3);
                // The chapter name on a dark pill where Core/MapLayout found room, readable when locked too (the lock
                // icon tells the state: art review H5).
                var label = Ui.ToRect(labels[k].Label);
                var labelCol = locked ? Palette.Hex("#cfc5b2") : Palette.Text;
                if (labels[k].TwoLines)
                {
                    var (l1, l2) = MapLayout.Split(Chapters[c]);
                    if (Event.current.type == EventType.Repaint) Ui.Round(new Rect(label.x, label.y + 1, label.width, label.height - 2), new Color(0.04f, 0.03f, 0.06f, 0.72f), null, 8);
                    Ui.Text(new Rect(label.x, label.y + 1, label.width, label.height / 2), l1, 11, labelCol, FontStyle.Bold, TextAnchor.MiddleCenter);
                    Ui.Text(new Rect(label.x, label.center.y - 1, label.width, label.height / 2), l2, 11, labelCol, FontStyle.Bold, TextAnchor.MiddleCenter);
                }
                else Ui.TextOnArt(label, Chapters[c], 11, labelCol, FontStyle.Bold);
                var hitM = new Rect(m.x - 6, m.y - 6, s + 12, s + 20);   // the medallion and its pips; the label is its own target
                bool tapM = Ui.Button(hitM, "", Ui.Kind.Ghost); tapM |= Ui.Button(label, "", Ui.Kind.Ghost);
                if (tapM)
                {
                    if (locked) Toast(hard && first < G.S.cleared ? $"Clear Hard {Game.StageLabel(first - 1)} to open {Chapters[c]}" : $"Clear stage {Game.StageLabel(first - 1)} to open {Chapters[c]}");
                    else _chapterOpen = _chapterOpen == c ? -1 : c;
                }
            }

            // Title; the Normal/Hard and Act switches are in the top bar (DrawCampaignSwitches), outside the painting.
            Ui.Banner(banner, (hard ? "Hard · " : "") + (act == 1 ? Act1Title : Act2Title), Mathf.RoundToInt(lay.BannerFont * (hard ? 0.84f : 1)));   // the longer Hard title ran over the ribbon's ends
            // The counter: in the column beside the painting, or at the right end of the reward row (the tablet; drawn below).
            string count = MapCount(hard);
            if (!lay.CounterInTrack) MapCounter(lay, hard);

            if (lay.TrackInColumn) DrawRewardColumn(Ui.ToRect(lay.Track), c0, cn, hard);
            else if (lay.Track.H > 0)
            {
                float reserve = lay.CounterInTrack ? MapLayout.TrackCounterW : 0;
                if (!hard) DrawRewardTrack(Ui.ToRect(lay.Track), c0, cn, reserve);
                else Ui.Round(Ui.ToRect(lay.Track), new Color(0.07f, 0.05f, 0.1f, 0.85f), Palette.Bronze, 10);
                if (lay.CounterInTrack) Ui.Text(counter, count, 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            }
        }

        string MapCount(bool hard) => hard ? $"Hard {G.S.hardCleared}/{G.S.cleared}" : $"{G.S.cleared}/{TotalStages} stages";
        void MapCounter(MapLayout.CampaignRects lay, bool hard)
        {
            var counter = Ui.ToRect(lay.Counter);
            Ui.Text(counter, MapCount(hard), 14, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            Ui.Bar(new Rect(counter.x + 8, counter.yMax + 1, counter.width - 16, 4), hard ? G.S.hardCleared / (float)Mathf.Max(1, G.S.cleared) : G.S.cleared / (float)TotalStages, Palette.Gold);
        }

        // Which act the map shows: the player's pick, else where their progress is.
        int MapAct(bool hard)
        {
            bool act2Open = G.S.cleared >= ClassicStages;
            int act = _act != 0 ? _act : (act2Open && (hard ? G.S.hardCleared : G.S.cleared) >= ClassicStages ? 2 : 1);
            return act == 2 && !act2Open ? 1 : act;
        }

        // The campaign's two switches as segmented controls in the top bar (UX review #7: the chips on the
        // painting were violet on violet and 28 dp tall). Locked options keep a readable label and a lock, and
        // say why when tapped.
        // Whether the landscape top bar had room for the switches last frame (App.DrawTopBar; UiLayout.CampaignSwitchesInBar).
        public bool SwitchesInBar = true;
        void DrawCampaignSwitches(Rect r)
        {
            bool hard = _hardTab && G.S.cleared > 0, act2Open = G.S.cleared >= ClassicStages;
            int act = MapAct(hard);
            float h = Mathf.Min(r.height, Mathf.Max(44, Ui.Tap)), segW = Mathf.Clamp(r.width / 4.4f, 62, 84), gap = 12;
            float total = segW * 4 + gap + 12, x = r.x + Mathf.Max(0, (r.width - total) / 2);
            var mode = new Rect(x, r.center.y - h / 2, segW * 2 + 6, h);
            var acts = new Rect(mode.xMax + gap, mode.y, segW * 2 + 6, h);
            int m = Ui.Segmented(mode, new[] { "Normal", "Hard" }, hard ? 1 : 0, new[] { true, G.HardUnlocked }, 14);
            if (m == 0 && hard) { _hardTab = false; _chapterOpen = -1; }
            else if (m == 1 && !G.HardUnlocked) Toast($"Clear stage {Game.StageLabel(Game.HardUnlock - 1)} to unlock Hard mode");
            else if (m == 1 && !hard) { _hardTab = true; _chapterOpen = -1; }
            int a = Ui.Segmented(acts, new[] { "Act I", "Act II" }, act - 1, new[] { true, act2Open }, 14);
            if (a == 1 && !act2Open) Toast($"Clear stage {Game.StageLabel(ClassicStages - 1)} to open Act II");
            else if (a >= 0 && a + 1 != act) { _act = a + 1; _chapterOpen = -1; }
        }

        static Vector2 MapPos(Rect map, Vector2 p) => new Vector2(map.x + p.x * map.width, map.y + p.y * map.height);

        // Boss first-clear rewards per chapter (Game.StageRewards): ticked once claimed.
        void DrawRewardTrack(Rect r, int c0, int cn, float reserveRight = 0)
        {
            Ui.Round(r, new Color(0.07f, 0.05f, 0.1f, 0.85f), Palette.Bronze, 10);
            // Labelled (UI/UX review #8: the track had no name).
            float lw = 104;
            Ui.Text(new Rect(r.x + 10, r.y, lw - 10, r.height), "Boss rewards", 12, Palette.Hex("#d6c7a6"), FontStyle.Bold);
            r = new Rect(r.x + lw, r.y, r.width - lw - reserveRight, r.height);
            float step = r.width / cn;
            for (int k = 0; k < cn; k++)
            {
                int c = c0 + k;
                int boss = c * StagesPerChapter + StagesPerChapter - 1;
                var rw = Game.StageRewards(boss, true);
                bool got = boss < G.S.cleared;
                float cx = r.x + step * (k + 0.5f);
                if (k > 0) GUI.DrawTexture(new Rect(cx - step + 14, r.center.y - 1, step - 28, 2), Ui.Solid(got ? Palette.Gold : Palette.Bronze));
                RewardSlot(new Vector2(cx, r.center.y), r.y + 4, rw, got);
            }
        }

        // The same rewards in the panel beside the painting, in rows; in Hard, which has none, the chapter bosses beaten there.
        void DrawRewardColumn(Rect r, int c0, int cn, bool hard)
        {
            Ui.Text(new Rect(r.x, r.y, r.width, MapLayout.RewardHead), hard ? "Hard bosses" : "Boss rewards", 12, Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleCenter);
            var cells = MapLayout.RewardCells(Ui.ToBox(r), cn);
            for (int k = 0; k < cn; k++)
            {
                int boss = (c0 + k) * StagesPerChapter + StagesPerChapter - 1;
                RewardSlot(new Vector2(cells[k].x, cells[k].y), r.y, hard ? null : Game.StageRewards(boss, true), boss < (hard ? G.S.hardCleared : G.S.cleared));
            }
        }

        void RewardSlot(Vector2 at, float top, Reward rw, bool got)
        {
            var slot = new Rect(at.x - 14, at.y - 14, 28, 28);
            Ui.Round(slot, got ? Palette.Hex("#3a2c14") : Palette.Card, got ? Palette.Gold : Palette.Bronze, 14);
            if (rw == null) Icons.Draw(new Rect(slot.x + 6, slot.y + 6, 16, 16), Icon.Skull, got ? Palette.Gold : Palette.Dim);
            else Icons.Currency(new Rect(slot.x + 6, slot.y + 6, 16, 16), Icons.Cur.MysticShard);
            // A Radiant Shard as well: its own crystal on the slot's corner (was a 9-point "+R").
            // Raised 6 over the slot's corner, but always 4 inside the row's border (the tablet's slimmer row: it touched it).
            float cy = Mathf.Max(slot.y - 6, top);
            if (rw != null && rw.Radiant > 0) Icons.Currency(new Rect(slot.xMax - 6, cy, 14, 14), Icons.Cur.RadiantShard);
            if (got) Icons.Draw(new Rect(slot.xMax - 10, slot.yMax - 10, 12, 12), Icon.Check, Palette.Good);
        }

        // Parchment map of Sigilbound, generated once: value-noise land raised along the road,
        // sea, coast lines, hill shading and a darkened border.
        // act 1: the heartland; act 2: a darker, stormier coast (more sea, its own noise).
        static Texture2D MapTexture(int act)
        {
            if (_mapTex[act - 1] != null) return _mapTex[act - 1];
            var pts = act == 1 ? MapPoints : MapPoints2;
            float seaBias = act == 1 ? 0f : 0.06f, noiseShift = act == 1 ? 0f : 37.5f;
            const int W = 512, H = 256;
            var px = new Color[W * H];
            Color sea = Palette.Hex(act == 1 ? "#2f5a5e" : "#24414e"), seaDeep = Palette.Hex(act == 1 ? "#1e3d44" : "#132a36"), land = Palette.Hex(act == 1 ? "#c9b083" : "#a99c7c"), landHi = Palette.Hex(act == 1 ? "#ddc79a" : "#c4b894"), hill = Palette.Hex(act == 1 ? "#9c8458" : "#6f6a5a"), coast = Palette.Hex("#5a4426");
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W, v = y / (float)H;
                    float n = Fbm(u * 6f + noiseShift, v * 3f);
                    // Raise land near the road so every chapter sits on solid ground.
                    float road = 1f;
                    for (int c = 0; c + 1 < pts.Length; c++) road = Mathf.Min(road, SegDist(new Vector2(u, v), pts[c], pts[c + 1]));
                    float h = n * 0.75f + Mathf.Clamp01(1 - road / 0.16f) * 0.45f - 0.18f - seaBias;
                    Color col;
                    if (h < 0.28f) col = Color.Lerp(seaDeep, sea, Mathf.Clamp01(h / 0.28f));
                    else if (h < 0.31f) col = coast;
                    else col = Color.Lerp(land, Color.Lerp(landHi, hill, Mathf.Clamp01((h - 0.62f) * 3f)), Mathf.Clamp01((h - 0.31f) * 1.6f));
                    // Paper grain and a darkened border.
                    col *= 0.94f + 0.06f * Hash(x, y);
                    float edge = Mathf.Min(Mathf.Min(u, 1 - u) * 2f, Mathf.Min(v, 1 - v) * 4f);
                    col = Color.Lerp(col * 0.55f, col, Mathf.Clamp01(edge * 3f));
                    col.a = 1;
                    px[y * W + x] = col;
                }
            // Texture rows go bottom-up; our v was top-down, so flip.
            var flipped = new Color[W * H];
            for (int y = 0; y < H; y++) System.Array.Copy(px, y * W, flipped, (H - 1 - y) * W, W);
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "world_map_act" + act };
            tex.SetPixels(flipped); tex.Apply();
            return _mapTex[act - 1] = tex;
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
        static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xffff) / 65535f; }
        static float VNoise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y); float xf = x - xi, yf = y - yi;
            float sx = xf * xf * (3 - 2 * xf), sy = yf * yf * (3 - 2 * yf);
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
        }
        static float Fbm(float x, float y)
        {
            float s = 0, amp = 0.5f, f = 1;
            for (int i = 0; i < 4; i++) { s += VNoise(x * f + 17.3f * i, y * f) * amp; f *= 2; amp *= 0.5f; }
            return s / 0.9375f;
        }
    }
}
