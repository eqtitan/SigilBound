// Home and Friends team camera, and the Friends "coming soon" page with the "What's in the works" board (owner-approved
// mockup, built 2026-12-03; laptop_review/screenshot-review-2026-12-02.md "Owner's choices").
//   Home (landscape): a tighter staggered team and a closer, lower camera fitted into the gap between the side panels, so
//   the team is bigger and no card covers a hero; the night edge glow is NightLights.EdgeShipped (1.25).
//   Friends (tester builds, while friends and chat are not available): a gold-framed "coming soon" page on the left, the
//   team turned to a rock wall that carries the board (Resources/WorksBoard.txt, generated from docs/sigilbound/STAGES.md
//   by tools/works-board.mjs; prepare-models regenerates it and CI checks it with --check).
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        // The NDC box the team (and the wall) must fit in, set by the screen while drawing (x0, x1, y0, y1; y up).
        Vector4? _teamBox; string _teamFitKey = "";
        Vector4? _heroBox;   // portrait hero page: the stage between the stars line and the Level panel (set by DrawHero)
        public const float HeroViewScale = 1.5f;   // the hero page's single hero (App.UpdateLineup)
        GameObject _worksWall;
        static readonly Vector3 WallPos = new Vector3(2.4f, 0, 5.0f);   // behind and right of the team: they turn to read it (moved right: the team hid its words, stage 12 art gate)
        const float WallYaw = 14f;   // the board's face (local -Z) turned toward the camera and the team
        public const float TeamPitch = 11f, TeamFov = 30f;
        const float PortraitTeamTop = 130f, PortraitTeamBottom = 130f;   // units under the top bar / above the nav kept for the title, chips and the two buttons
        public const float PortraitTeamHalfW = 0.85f;   // metres either side of a hero the portrait Home fit keeps (shields, robes: S4-2)

        // Portrait Home too (B11, build 669: at 19.5:9 to 21:9 portrait the outer heroes were half off the sides).
        bool TeamScreen => !_shotNoUi && _shotLineup == null && (Screen == ScreenId.Home || (Ui.Landscape && Screen == ScreenId.Friends && FriendsSoonShown));

        // One row on a shallow arc, spaced so no shield or weapon covers a neighbour (Core/HomeLayout.TeamSpots; owner review
        // of build 715: the two staggered rows hid Azura behind Ulfgar's shield); Friends: moved left so the wall fits on the right.
        Vector3 TeamPos(List<string> ids, int i)
        {
            var s = HomeLayout.TeamSpots(ids)[i];
            var p = new Vector3((float)s.x, 0, (float)s.z);
            if (Screen == ScreenId.Friends) p += new Vector3(-2.4f, 0, -0.4f);   // left and forward of the board, so no hero stands in front of its words
            return p;
        }

        // A tap on the i-th Home hero (owner review of build 715): its show-off pose (HomeLife.ShowOff). The Home tour drives
        // it too. Returns whether a pose was shown.
        public bool HomeTap(int i)
        {
            if (Screen != ScreenId.Home || i < 0 || i >= _lineup.Count || _lineup[i] == null) return false;
            var life = _lineup[i].GetComponent<HomeLife>();
            return life != null && life.ShowOff();
        }
        // Taps on Home: a short press that did not drag, inside the team's free area (_teamBox: between the cards), on a hero.
        Vector2 _homeDown; float _homeDownT = -1;
        void UpdateHomeTaps()
        {
            if (!TeamScreen || Screen != ScreenId.Home || _teamBox == null || Arena == null) { _homeDownT = -1; return; }
            if (Input.GetMouseButtonDown(0)) { _homeDown = Input.mousePosition; _homeDownT = Time.unscaledTime; }
            if (!Input.GetMouseButtonUp(0) || _homeDownT < 0) return;
            Vector2 p = Input.mousePosition; float held = Time.unscaledTime - _homeDownT; _homeDownT = -1;
            if (held > 0.45f || (p - _homeDown).magnitude > 14 * Ui.Scale || Scroller.WasDragging) return;
            var b = _teamBox.Value;
            float nx = p.x / UnityEngine.Screen.width * 2 - 1, ny = p.y / UnityEngine.Screen.height * 2 - 1;
            if (nx < b.x || nx > b.y || ny < b.z || ny > b.w) return;
            Vector2 vp = new Vector2(p.x / UnityEngine.Screen.width, p.y / UnityEngine.Screen.height);
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < _lineup.Count; i++)
            {
                var r = ViewBox(Arena.Cam, _lineup[i]); if (r == null || !r.Value.Contains(vp)) continue;
                float d = Vector3.Distance(Arena.Cam.transform.position, _lineup[i].transform.position);   // the nearer hero wins
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best >= 0) HomeTap(best);
        }

        // A rect in layout units as the NDC box BattleLine.Fit takes.
        static Vector4 NdcBox(float ux0, float uy0, float ux1, float uy1)
        {
            float s = Ui.Scale;
            float X(float ux) => (ux + Ui.Offset) * s / UnityEngine.Screen.width * 2 - 1;
            float Y(float uy) => 1 - uy * s / UnityEngine.Screen.height * 2;
            return new Vector4(X(ux0), X(ux1), Y(uy1), Y(uy0));
        }

        // Every frame (App.Update): the Home / Friends camera, fitted to the heroes (and the wall).
        void UpdateTeamCamera()
        {
            if (Arena == null) return;
            bool friends = Screen == ScreenId.Friends && Ui.Landscape && FriendsSoonShown;
            if (friends && _worksWall == null) _worksWall = BuildWorksWall();
            if (!friends && _worksWall != null) { Destroy(_worksWall); _worksWall = null; }
            // The team reads the board.
            if (friends && TeamScreen) foreach (var v in _lineup) if (v) v.Face(WallPos + Vector3.up * 1.6f);
            if (Screen != ScreenId.Dungeon) _dungeonOpenKey = "";   // the floor list opens at the highest floor again next time
            // Portrait Home: the band between the title and chips and the two bottom buttons, inside the safe sides.
            if (TeamScreen && !Ui.Landscape && Screen == ScreenId.Home) { var sf = Ui.Safe; _teamBox = NdcBox(sf.x + 8, sf.y + 44 + PortraitTeamTop, sf.xMax - 8, sf.yMax - 64 - PortraitTeamBottom); }
            if (Screen == ScreenId.Hero && !Ui.Landscape && _heroBox != null && _shotLineup == null && _lineup.Count == 1 && _lineup[0]) { FitHeroCamera(); return; }
            if (!TeamScreen || _teamBox == null || _lineup.Count == 0) { Arena.TeamView = null; _teamFitKey = ""; return; }
            var b = _teamBox.Value;
            float aspect = Arena.Cam.aspect;
            string key = $"{Screen}|{_lineupKey}|{b.x:0.000}|{b.y:0.000}|{b.z:0.000}|{b.w:0.000}|{aspect:0.000}";
            if (key == _teamFitKey && Arena.TeamView.HasValue) return;
            _teamFitKey = key;
            var pts = new List<V3>();
            foreach (var v in _lineup)
            {
                if (!v) continue;
                var p = v.Home;
                // Portrait Home (stage 15 QA S4-2: at 21:9 the outer heroes' shield and robe touched the screen sides): the fit
                // keeps PortraitTeamHalfW of each hero's width, not the bare 0.55 m of their shoulders.
                float hw = Ui.Landscape ? 0.7f : Mathf.Max(0.7f, PortraitTeamHalfW);   // 0.7: weapons held upright beside the body (HomeLife)
                foreach (float k in new[] { -hw, hw }) { pts.Add(new V3(p.x + k, 0, p.z)); pts.Add(new V3(p.x + k, 2.6, p.z)); }
            }
            if (friends)
            {
                var rot = Quaternion.Euler(0, WallYaw, 0);
                foreach (float k in new[] { -1.8f, 1.8f })
                {
                    var a = WallPos + rot * new Vector3(k, 0, 0); var c = WallPos + rot * new Vector3(k, 3.0f, 0);
                    pts.Add(new V3(a.x, a.y, a.z)); pts.Add(new V3(c.x, c.y, c.z));
                }
            }
            var view = BattleLine.Fit(pts, 0, TeamPitch, TeamFov, Mathf.Max(0.2f, aspect), b.x, b.y, b.z, b.w);
            Arena.TeamView = (Arena.ToUnity(view.Eye), Arena.ToUnity(view.Target), TeamFov);
        }

        // Portrait hero page (B8, QA build 669: the Level panel hid the hero below the shoulders and the hint sat under it): the
        // camera fits the whole hero, turned any way by a spin (a box of their width around them), into the stage DrawHero
        // leaves between the stars line and the Level panel.
        void FitHeroCamera()
        {
            var b = _heroBox.Value; float aspect = Arena.Cam.aspect;
            string key = $"hero|{_lineupKey}|{b.x:0.000}|{b.y:0.000}|{b.z:0.000}|{b.w:0.000}|{aspect:0.000}";
            if (key == _teamFitKey && Arena.TeamView.HasValue) return;
            _teamFitKey = key;
            var p = _lineup[0].Home; float k = 0.55f * HeroViewScale, top = 2.45f * HeroViewScale;
            var pts = new List<V3>();
            foreach (float kx in new[] { -k, k }) foreach (float kz in new[] { -k, k }) { pts.Add(new V3(p.x + kx, 0, p.z + kz)); pts.Add(new V3(p.x + kx, top, p.z + kz)); }
            var view = BattleLine.Fit(pts, 0, TeamPitch, TeamFov, Mathf.Max(0.2f, aspect), b.x, b.y, b.z, b.w);
            Arena.TeamView = (Arena.ToUnity(view.Eye), Arena.ToUnity(view.Target), TeamFov);
        }

        // The rock wall with the board: low-poly rocks behind a framed wooden board with the stage list in TextMesh lines.
        GameObject BuildWorksWall()
        {
            var root = new GameObject("WorksWall");
            root.transform.position = WallPos; root.transform.rotation = Quaternion.Euler(0, WallYaw, 0);
            var rock = Materials.Lit(new Color(0.36f, 0.33f, 0.31f)); var rock2 = Materials.Lit(new Color(0.29f, 0.27f, 0.26f));
            var rnd = new System.Random(7);
            for (int i = 0; i < 9; i++)
            {
                var go = new GameObject("rock");
                go.AddComponent<MeshFilter>().sharedMesh = LowPoly.Blob(i % 4, 0.25f);
                go.AddComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? rock : rock2;
                go.transform.SetParent(root.transform, false);
                float x = -2.0f + (i % 5) * 1.0f + (float)rnd.NextDouble() * 0.2f, ry = i < 5 ? 0.8f : 2.3f;
                go.transform.localPosition = new Vector3(x, ry, 1.2f + (float)rnd.NextDouble() * 0.2f);   // behind the board
                go.transform.localScale = new Vector3(1.35f, i < 5 ? 1.6f : 1.3f, 0.75f);
                go.transform.localRotation = Quaternion.Euler(0, rnd.Next(0, 360), 0);
            }
            void Slab(string n, Vector3 pos, Vector3 size, Material m)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cube); s.name = n;
                Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(root.transform, false); s.transform.localPosition = pos; s.transform.localScale = size;
                s.GetComponent<Renderer>().sharedMaterial = m;
            }
            // Board: a wood frame, an opaque dark slate face, bright cream text and gold headings.
            Slab("frame", new Vector3(0, 1.75f, 0f), new Vector3(3.5f, 2.5f, 0.1f), Materials.Lit(new Color(0.42f, 0.27f, 0.12f)));
            Slab("face", new Vector3(0, 1.75f, -0.07f), new Vector3(3.3f, 2.3f, 0.02f), Materials.Lit(new Color(0.07f, 0.055f, 0.045f)));
            void Line(string text, float x, float y, float lineH, Color c, bool centre) =>
                Vfx.WorldText(root.transform, text, new Vector3(x, y, -0.12f), lineH, c, FontStyle.Bold, centre ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft);
            const float faceW = 3.3f, margin = 0.17f, textTop = 2.42f, textBottom = 0.72f, titleH = 0.24f;
            float maxW = faceW - 2 * margin;
            Line("WHAT'S IN THE WORKS", 0, 2.68f, Mathf.Min(titleH, maxW / Mathf.Max(0.1f, Vfx.TextWidth("WHAT'S IN THE WORKS", 1f))), new Color(1f, 0.82f, 0.36f), true);
            // The largest line height at which every line, wrapped by its measured width, fits inside the face.
            List<(string text, bool head, bool cont)> lines = null; float lh = 0.2f;
            for (; lh >= 0.07f; lh -= 0.005f)
            {
                lines = WrapMeasured(WorksLines, maxW, lh);
                if (lines.Count * lh * 1.3f <= textTop - textBottom) break;
            }
            float y = textTop - lh * 0.5f, left = -faceW / 2 + margin;
            foreach (var l in lines)
            {
                Line(l.text, left + (l.cont ? Vfx.TextWidth("•  ", lh) : 0), y, lh, l.head ? new Color(1f, 0.78f, 0.3f) : new Color(1f, 0.96f, 0.86f), false);
                y -= lh * 1.3f;
            }
            Debug.Log($"SBWORKS board: {lines.Count} lines at {lh:0.000} m (fits {textTop - textBottom:0.00} m)");
            return root;
        }

        // The board's lines (Resources/WorksBoard.txt): "*Heading" for a group, plain lines for items, "#" comments.
        static string[] _works;
        public static string[] WorksLines
        {
            get
            {
                if (_works != null) return _works;
                var ta = Resources.Load<TextAsset>("WorksBoard");
                _works = (ta != null ? ta.text : "*Stage list unavailable").Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0 && !l.StartsWith("#")).ToArray();
                return _works;
            }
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

#if SB_STORE
        bool FriendsSoonShown => false;
#else
        // Friends shows the coming-soon page while friends and chat can't be reached (it was a dead "not available right
        // now" tab, owner's review 2 Dec); a reachable service keeps its sign-up and friends pages.
        bool FriendsSoonShown => Online != null && !Online.SignedIn && (!Online.Probed || Online.Unavailable != null || (Online.Busy && Online.Data == null));

        // The gold-framed coming-soon page: landscape in the left column (the team and the wall on the right), portrait the
        // whole column.
        void DrawFriendsSoon(Rect area)
        {
            var safe = Ui.Safe;
            bool land = Ui.Landscape;
            float w = land ? Mathf.Min(330, area.width * 0.34f) : area.width - 2 * Pad;
            var r = land ? new Rect(Mathf.Max(area.x, safe.x) + 16, area.y + 18, w, area.height - 26) : new Rect(area.x + Pad, area.y + 12, w, Mathf.Min(area.height - 20, 360));
            Ui.Card(r, true);
            var c = Ui.CardContent(r, true);
            Ui.Banner(new Rect(r.center.x - 100, r.y + 4, 200, 28), "Friends", 17);
            float y = r.y + 46;
            Ui.Text(new Rect(c.x + 6, y, c.width - 12, 30), "Coming soon", 22, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
            y += 36;
            Ui.Text(new Rect(c.x + 8, y, c.width - 16, 60), land ? "Friends and chat are being built. Your heroes are reading the plans on the wall." : "Friends and chat are being built.", 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            y += land ? 64 : 30;
            foreach (var line in new[] { "Add friends with a friend code", "Chat and send small gifts", "Visit a friend's team" })
            {
                Icons.Draw(new Rect(c.x + 10, y + 4, 12, 12), Icon.Star, Palette.Gold);
                Ui.Text(new Rect(c.x + 28, y, c.width - 36, 20), line, 13, Palette.Hex("#e0d6c4"));
                y += 24;
            }
            Ui.Text(new Rect(c.x + 8, c.yMax - Mathf.Max(44, Ui.Tap) - 30, c.width - 16, 22), "Everything else works offline.", 12, Palette.Dim, FontStyle.Normal, TextAnchor.MiddleCenter);
            var on = Online;
            if (Ui.Button(new Rect(c.x + 20, c.yMax - Mathf.Max(44, Ui.Tap) - 4, c.width - 40, Mathf.Max(44, Ui.Tap)), on.Busy ? "Checking…" : "Check again", Ui.Kind.Secondary, 13, !on.Busy))
            { on.Probed = false; on.Probe(); }
            // The team stands between the page and the right edge, under the top bar and above the nav.
            if (land) _teamBox = NdcBox(r.xMax + 16, area.y + 10, Mathf.Min(Ui.W, safe.xMax) - 14, area.yMax - 6);
        }
#endif
    }
}
