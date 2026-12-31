// Home team camera (owner-approved mockup, built 2026-12-03; laptop_review/screenshot-review-2026-12-02.md "Owner's choices").
//   Home (landscape): a tighter staggered team and a closer, lower camera fitted into the gap between the side panels, so
//   the team is bigger and no card covers a hero; the night edge glow is NightLights.EdgeShipped (1.25).
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        // The NDC box the team must fit in, set by the screen while drawing (x0, x1, y0, y1; y up).
        Vector4? _teamBox; string _teamFitKey = "";
        Vector4? _heroBox;   // portrait hero page: the stage between the stars line and the Level panel (set by DrawHero)
        public const float HeroViewScale = 1.5f;   // the hero page's single hero (App.UpdateLineup)
        public const float TeamPitch = 11f, TeamFov = 30f;
        const float PortraitTeamTop = 130f, PortraitTeamBottom = 130f;   // units under the top bar / above the nav kept for the title, chips and the two buttons
        public const float PortraitTeamHalfW = 0.85f;   // metres either side of a hero the portrait Home fit keeps (shields, robes: S4-2)

        // Portrait Home too (B11, build 669: at 19.5:9 to 21:9 portrait the outer heroes were half off the sides).
        bool TeamScreen => !_shotNoUi && _shotLineup == null && Screen == ScreenId.Home;

        // Two rows, the front pair and the back pair staggered, about 60% of the usual spread.
        Vector3 TeamPos(List<string> ids, int i)
        {
            float x = ids.Count <= 1 ? 0 : (float)Creatures.LineupXs(ids)[i] * 0.6f;
            return new Vector3(x, 0, 0.25f + (i % 2) * 0.85f);
        }

        // A rect in layout units as the NDC box BattleLine.Fit takes.
        static Vector4 NdcBox(float ux0, float uy0, float ux1, float uy1)
        {
            float s = Ui.Scale;
            float X(float ux) => (ux + Ui.Offset) * s / UnityEngine.Screen.width * 2 - 1;
            float Y(float uy) => 1 - uy * s / UnityEngine.Screen.height * 2;
            return new Vector4(X(ux0), X(ux1), Y(uy1), Y(uy0));
        }

        // Every frame (App.Update): the Home camera, fitted to the heroes.
        void UpdateTeamCamera()
        {
            if (Arena == null) return;
            if (Screen != ScreenId.Dungeon) _dungeonOpenKey = "";   // the floor list opens at the highest floor again next time
            UpdateWaiting();                  // what can be collected (App.Waiting.cs)
            if (UpdateTown()) return;         // Home is the town (App.Town.cs)
            if (UpdatePrepCamera()) return;   // team setup (TeamPage.cs)
            if (UpdateHeroCamera()) return;   // the hero page frames its own hero (App.HeroCamera.cs)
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
                float hw = Ui.Landscape ? 0.55f : PortraitTeamHalfW;
                foreach (float k in new[] { -hw, hw }) { pts.Add(new V3(p.x + k, 0, p.z)); pts.Add(new V3(p.x + k, 2.45, p.z)); }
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
    }
}
