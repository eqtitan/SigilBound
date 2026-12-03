// MOCKUP (branch mockup/battle-layout-b, never merged; see Client/Mockup.cs). Only runs with -sbMockup.
// Home: a tighter staggered team and a closer, lower camera fitted into the gap between the side panels.
// Friends (tester builds): a gold-framed "coming soon" page on the left, the team turned to a rock wall that carries the
// "What's in the works" board (Resources/WorksBoard.txt, generated from docs/sigilbound/STAGES.md by tools/works-board.mjs).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        // The NDC box the team (and the wall) must fit in, set by the screen while drawing (x0, x1, y0, y1; y up).
        Vector4? _mockBox; string _mockFitKey = "";
        GameObject _worksWall;
        static readonly Vector3 WallPos = new Vector3(1.7f, 0, 4.6f);   // round 3: behind and right of the team, so they turn their backs to the camera to read it
        const float WallYaw = 14f;   // the board's face (local -Z) turned toward the camera and the team
        public const float MockEdgeGlow = 1.25f;   // round 2 (owner): 1.8 read as neon; shipped NightLights.EdgeSubtle is 0.6

        bool MockTeamScreen => Mockup.On && Ui.Landscape && !_shotNoUi && _shotLineup == null && (Screen == ScreenId.Home || Screen == ScreenId.Friends);

        // Home: two rows, front pair and back pair staggered, about 60% of the usual spread; Friends: the same group moved
        // left so the wall fits on the right.
        Vector3 MockLineupPos(List<string> ids, int i)
        {
            float x = ids.Count <= 1 ? 0 : (float)Creatures.LineupXs(ids)[i] * 0.6f;
            var p = new Vector3(x, 0, 0.25f + (i % 2) * 0.85f);
            if (Screen == ScreenId.Friends) p += new Vector3(-1.5f, 0, 0.1f);
            return p;
        }

        // Converts a rect in layout units to the NDC box used by Mockup.Fit.
        static Vector4 NdcBox(float ux0, float uy0, float ux1, float uy1)
        {
            float s = Ui.Scale;
            float X(float ux) => (ux + Ui.Offset) * s / UnityEngine.Screen.width * 2 - 1;
            float Y(float uy) => 1 - uy * s / UnityEngine.Screen.height * 2;
            return new Vector4(X(ux0), X(ux1), Y(uy1), Y(uy0));
        }

        // Every frame (App.Update): the menu camera for Home / Friends, fitted to the heroes (and the wall).
        void UpdateMockMenu()
        {
            if (Arena == null) return;
            NightLights.EdgeGlow = MockEdgeGlow;   // stronger night edge glow (arenas built from now on)
            bool friends = Mockup.On && Screen == ScreenId.Friends && Ui.Landscape;
            if (friends && _worksWall == null) _worksWall = BuildWorksWall();
            if (!friends && _worksWall != null) { Destroy(_worksWall); _worksWall = null; }
            // The team reads the board (round 2: they still looked at the camera): turned to the board's middle every frame.
            if (friends && MockTeamScreen) foreach (var v in _lineup) if (v) v.Face(WallPos + Vector3.up * 1.6f);
            if (Screen != ScreenId.Dungeon) _mockDunKey = "";   // the floor list opens at the highest unlocked floor again next time
            if (!MockTeamScreen || _mockBox == null || _lineup.Count == 0) { Arena.MockMenu = null; _mockFitKey = ""; return; }
            var b = _mockBox.Value;
            float aspect = Arena.Cam.aspect;
            string key = $"{Screen}|{_lineupKey}|{b.x:0.000}|{b.y:0.000}|{b.z:0.000}|{b.w:0.000}|{aspect:0.000}";
            if (key == _mockFitKey && Arena.MockMenu.HasValue) return;
            _mockFitKey = key;
            var pts = new List<Vector3>();
            foreach (var v in _lineup)
            {
                if (!v) continue;
                var p = v.Home;
                foreach (float k in new[] { -0.55f, 0.55f }) { pts.Add(p + Vector3.right * k); pts.Add(p + Vector3.right * k + Vector3.up * 2.45f); }
            }
            if (friends)
            {
                var rot = Quaternion.Euler(0, WallYaw, 0);
                foreach (float k in new[] { -1.8f, 1.8f }) { pts.Add(WallPos + rot * new Vector3(k, 0, 0)); pts.Add(WallPos + rot * new Vector3(k, 3.0f, 0)); }
            }
            var (eye, target) = Mockup.Fit(pts, 0f, 11f, 30f, Mathf.Max(0.2f, aspect), b.x, b.y, b.z, b.w);
            Arena.MockMenu = (eye, target, 30f);
            Debug.Log($"SBMOCK menu {Screen} eye={eye} target={target} box=({b.x:0.00},{b.y:0.00},{b.z:0.00},{b.w:0.00})");
        }

        // The rock wall with the board: low-poly rocks behind a framed wooden board with the stage list in TextMesh lines.
        GameObject BuildWorksWall()
        {
            var root = new GameObject("MockWorksWall");
            root.transform.position = WallPos; root.transform.rotation = Quaternion.Euler(0, WallYaw, 0);
            var rock = Materials.Lit(new Color(0.36f, 0.33f, 0.31f)); var rock2 = Materials.Lit(new Color(0.29f, 0.27f, 0.26f));
            var rnd = new System.Random(7);
            for (int i = 0; i < 9; i++)
            {
                var go = new GameObject("rock");
                go.AddComponent<MeshFilter>().sharedMesh = LowPoly.Blob(i % 4, 0.25f);
                go.AddComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? rock : rock2;
                go.transform.SetParent(root.transform, false);
                // Behind the board (round 1 had the rocks' fronts in front of it, so only the text showed).
                float x = -2.0f + (i % 5) * 1.0f + (float)rnd.NextDouble() * 0.2f, ry = i < 5 ? 0.8f : 2.3f;
                go.transform.localPosition = new Vector3(x, ry, 1.2f + (float)rnd.NextDouble() * 0.2f);
                go.transform.localScale = new Vector3(1.35f, i < 5 ? 1.6f : 1.3f, 0.75f);
                go.transform.localRotation = Quaternion.Euler(0, rnd.Next(0, 360), 0);
            }
            // Board: wood frame, a dark slate face, bright cream text and gold headings (round 2: "bigger, brighter").
            void Slab(string n, Vector3 pos, Vector3 size, Material m)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube); s.name = n;
                Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(root.transform, false); s.transform.localPosition = pos; s.transform.localScale = size;
                s.GetComponent<Renderer>().sharedMaterial = m;
            }
            Slab("frame", new Vector3(0, 1.75f, 0f), new Vector3(3.5f, 2.5f, 0.1f), Materials.Lit(new Color(0.42f, 0.27f, 0.12f)));
            // Round 3: an opaque face (round 2's see-through face was sorted over half the lines, which cut "ayout" and "ne").
            Slab("face", new Vector3(0, 1.75f, -0.07f), new Vector3(3.3f, 2.3f, 0.02f), Materials.Lit(new Color(0.07f, 0.055f, 0.045f)));
            void Line(string text, float x, float y, float lineH, Color c, bool centre) =>
                Vfx.WorldText(root.transform, text, new Vector3(x, y, -0.12f), lineH, c, FontStyle.Bold, centre ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            // TextMesh faces -Z by default; the board's front faces the camera (local -Z), so the text reads correctly.
            const float faceW = 3.3f, margin = 0.17f, textTop = 2.42f, textBottom = 0.72f, titleH = 0.24f;
            float maxW = faceW - 2 * margin;
            Line("WHAT'S IN THE WORKS", 0, 2.68f, Mathf.Min(titleH, maxW / Mathf.Max(0.1f, Vfx.TextWidth("WHAT'S IN THE WORKS", 1f))), new Color(1f, 0.82f, 0.36f), true);
            // The largest line height at which every line, wrapped by its measured width, fits inside the face.
            List<(string text, bool head, bool cont)> lines = null; float lh = 0.2f;
            for (; lh >= 0.07f; lh -= 0.005f)
            {
                lines = WrapMeasured(Mockup.WorksLines, maxW, lh);
                if (lines.Count * lh * 1.3f <= textTop - textBottom) break;
            }
            float y = textTop - lh * 0.5f, left = -faceW / 2 + margin;
            foreach (var l in lines)
            {
                Line(l.text, left + (l.cont ? Vfx.TextWidth("•  ", lh) : 0), y, lh, l.head ? new Color(1f, 0.78f, 0.3f) : new Color(1f, 0.96f, 0.86f), false);
                y -= lh * 1.3f;
            }
            Debug.Log($"SBMOCK works board: {lines.Count} lines at {lh:0.000} m (fits {textTop - textBottom:0.00} m)");
            return root;
        }

        // Wraps each board line by its measured width (Vfx.TextWidth) at line height lh; item lines get a bullet and hang.
        static List<(string text, bool head, bool cont)> WrapMeasured(IEnumerable<string> src, float maxW, float lh)
        {
            var res = new List<(string, bool, bool)>();
            foreach (var raw in src)
            {
                bool head = raw.StartsWith("*");
                string body = head ? raw.TrimStart('*').Trim() : raw.TrimStart('-', ' ');
                string prefix = head ? "" : "•  ";
                float indent = head ? 0 : Vfx.TextWidth(prefix, lh);
                var words = body.Split(' '); string cur = ""; bool first = true;
                foreach (var w in words)
                {
                    string next = cur.Length == 0 ? w : cur + " " + w;
                    float avail = maxW - (first ? 0 : indent);
                    if (cur.Length > 0 && Vfx.TextWidth((first ? prefix : "") + next, lh) > avail)
                    {
                        res.Add(((first ? prefix : "") + cur, head, !first)); first = false; cur = w;
                    }
                    else cur = next;
                }
                if (cur.Length > 0) res.Add(((first ? prefix : "") + cur, head, !first));
            }
            return res;
        }

        // ---------- Dungeons: pinned header, list opened at the highest unlocked floor, two-line runs box ----------
        string _mockDunKey = "";
        void DrawDungeonMock(Rect area)
        {
            var key = _dungeonKey; var D = Trials.Dungeon(key);
            int best = G.DungeonFloorsCleared(key), runs = G.DungeonRunsLeft(key);
            float tap = Mathf.Max(44, Ui.Tap), y = area.y + 6;
            // Pinned: back, the dungeon's name, Power, the dungeon switch and the runs box. Only the floors scroll.
            if (Ui.ScreenHeader(new Rect(Pad, y, Ui.W - Pad * 2, tap), D.Name, 120)) GoBack();
            Ui.TextOnArt(new Rect(Ui.W - Pad - 118, y + (tap - 24) / 2, 118, 24), $"Power {Ui.Fmt(G.TeamPower)}", 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            y += tap + 4;
            var names = Trials.Dungeons.Select(d => d.Name).ToArray();
            int sel = System.Array.FindIndex(Trials.Dungeons, d => d.Key == key);
            float segH = Mathf.Max(48, tap);
            int hit = Ui.Segmented(new Rect(Pad, y, Ui.W - Pad * 2, segH), names, sel, null, 12);
            if (hit >= 0 && hit != sel) { _dungeonKey = Trials.Dungeons[hit].Key; _mockDunKey = ""; }
            y += segH + 6;
            var rb = new Rect(Pad, y, Ui.W - Pad * 2, 46);
            Ui.SmallCard(rb, new Color(0.1f, 0.08f, 0.14f, 0.95f), Palette.Bronze);
            Ui.Text(new Rect(rb.x + 34, rb.y + 4, rb.width - 68, 20), runs == 1 ? "1 run left today" : $"{runs} runs left today", 14, runs > 0 ? Palette.Gold : Palette.Dim, FontStyle.Bold, TextAnchor.MiddleLeft);
            Ui.Text(new Rect(rb.x + 34, rb.y + 24, rb.width - 68, 18), "A loss doesn't use a run", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleLeft);
            y += rb.height + 6;
            Ui.GoldRule(new Rect(Pad, y - 3, Ui.W - Pad * 2, 1));

            // The scrolling list: the dungeon's card (reward, today's foes), then the floors.
            var view = new Rect(area.x, y, area.width, Mathf.Max(60, area.yMax - y));
            var el = G.TodayElement;
            var counters = GameData.Elements.Where(e => GameData.Strong(e) == el).Select(ElName);
            const float cardH = 96, rowH = 54, rowGap = 8;
            float content = 8 + cardH + 10 + Trials.DungeonFloors * (rowH + rowGap) + 8;
            int open = Mathf.Min(best, Trials.DungeonFloors - 1);
            string openKey = key + "/" + open;
            if (_mockDunKey != openKey)
            {
                _mockDunKey = openKey;
                _scroll.y = Mathf.Clamp(8 + cardH + 10 + open * (rowH + rowGap) - (view.height - rowH) * 0.4f, 0, Mathf.Max(0, content - view.height));
            }
            _scroll = Scroller.Begin(view, _scroll, content);
            float ly = 8;
            var r = Row(ref ly, cardH);
            Ui.Card(r);
            Ui.Text(new Rect(r.x + 16, r.y + 8, r.width - 32, 36), D.Blurb, 12, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(r.x + 16, r.y + 46, r.width - 32, 20), $"Reward: {D.Reward}", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleLeft);
            Ui.Text(new Rect(r.x + 16, r.y + 66, r.width - 32, 22), $"Today's foes lean {ElName(el)}: bring {string.Join(", ", counters)}.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleLeft);
            for (int f = 0; f < Trials.DungeonFloors; f++)
            {
                bool locked = f > best, done = f < best;
                var rw = Trials.DungeonRewards(key, f, !done);
                var fr = Row(ref ly, rowH, rowGap);
                if (locked)
                {
                    if (Ui.LockedCard(fr, $"Floor {f + 1}  ·  Lv {Game.StageLevel(Trials.DungeonIdx(f))}", $"Clear floor {f} to unlock")) Toast($"Clear floor {f} to unlock");
                    continue;
                }
                Ui.Card(fr, f == open && runs > 0);
                Ui.Text(new Rect(fr.x + 14, fr.y + 6, fr.width - 70, 22), $"{(Trials.IsBossFloor(f) ? "Boss · " : "")}Floor {f + 1}  {Ui.ColorTag($"Lv {Game.StageLevel(Trials.DungeonIdx(f))}", Palette.Dim)}", 14, Palette.Text, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
                Ui.Text(new Rect(fr.x + 14, fr.y + 28, fr.width - 70, 20), rw + (rw.Xp > 0 ? $" · {Ui.Fmt(rw.Xp)} XP" : ""), 11, Palette.Dim);
                Ui.Text(new Rect(fr.xMax - 90, fr.y, 60, fr.height), runs <= 0 ? "Tomorrow" : done ? "Done" : "Team", 12, done ? Palette.Good : Palette.Gold, FontStyle.Bold, TextAnchor.MiddleRight);
                Icons.Draw(new Rect(fr.xMax - 28, fr.center.y - 8, 16, 16), done ? Icon.Check : Icon.Next, done ? Palette.Good : Palette.Gold);
                if (Ui.Button(fr, "", Ui.Kind.Ghost))
                {
                    if (runs <= 0) Toast("No runs left today for this dungeon.");
                    else OpenDungeonPrep(key, f);
                }
            }
            Scroller.End();
            ScrollFade(view, _scroll.y, content);
        }

#if !SB_STORE
        // Friends in tester builds: the gold-framed "coming soon" page in the left column (the team and wall stay clear).
        void DrawFriendsSoon(Rect area)
        {
            var safe = Ui.Safe;
            float w = Mathf.Min(330, area.width * 0.34f);
            var r = new Rect(Mathf.Max(area.x, safe.x) + 16, area.y + 18, w, area.height - 26);
            Ui.Card(r, true);
            var c = Ui.CardContent(r, true);
            Ui.Banner(new Rect(r.center.x - 100, r.y + 4, 200, 28), "Friends", 17);
            float y = r.y + 46;
            Ui.Text(new Rect(c.x + 6, y, c.width - 12, 30), "Coming soon", 22, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
            y += 36;
            Ui.Text(new Rect(c.x + 8, y, c.width - 16, 60), "Friends and chat are being built. Your heroes are reading the plans on the wall.", 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            y += 64;
            foreach (var line in new[] { "Add friends with a friend code", "Chat and send small gifts", "Visit a friend's team" })
            {
                Icons.Draw(new Rect(c.x + 10, y + 4, 12, 12), Icon.Star, Palette.Gold);
                Ui.Text(new Rect(c.x + 28, y, c.width - 36, 20), line, 13, Palette.Hex("#e0d6c4"));
                y += 24;
            }
            Ui.Text(new Rect(c.x + 8, c.yMax - 74, c.width - 16, 22), "Everything else works offline.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
            var on = Online;
            if (Ui.Button(new Rect(c.x + 20, c.yMax - Mathf.Max(44, Ui.Tap) - 4, c.width - 40, Mathf.Max(44, Ui.Tap)), "Check again", Ui.Kind.Secondary, 13))
            { on.Probed = false; on.Probe(); }
            // The team stands between the page and the right edge, under the top bar and above the nav.
            _mockBox = NdcBox(r.xMax + 16, area.y + 10, Mathf.Min(Ui.W, safe.xMax) - 14, area.yMax - 6);
        }
#endif
    }
}
