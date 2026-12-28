// Landscape stage list and team setup (docs/sigilbound/PLAN.md step 9). Real data only:
// enemies from Game.StageWaves / HardWaves, drops from Game.StageRewards (+ the gear chance in
// Game.RollStageGear), element matchups from GameData.ElementMultiplier. Portrait keeps the old
// screens (Screens.cs DrawPrep, the chapter list).
using System;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        Element? _prepFilter;

        static List<List<EnemySpec>> WavesFor(int stage, bool hard) => hard ? Game.HardWaves(stage) : Game.StageWaves(stage);

        // ---------- what team setup is for: a campaign stage (normal or Hard), the Titan, or a dungeon floor ----------
        // Dungeon floors go through team setup too (UX review #17: a tap on the floor row started the run).
        bool _prepDungeon; DungeonKey _prepDKey; int _prepFloor;
        // The arena goes through team setup too, like every other fight (UI/UX review #10: Fight started at once,
        // and the Climb Summary's "Edit Team" opened the Heroes list).
        bool _prepArena; Rival _prepRival;
        public void OpenArenaPrep(Rival rv)
        {
            if (rv == null) { Go(ScreenId.ArenaPvp); return; }
            _prepArena = true; _prepRival = rv; _prepDungeon = false;
            _prepStage = -1; _prepTitan = _prepPractice = _prepHard = false; _prepBack = ScreenId.ArenaPvp;
            try { HeroModels.Preload(rv.Ids.Where(id => Hero(id) != null).Select(id => (id, Hero(id).Element, false, false)).ToList()); } catch (Exception e) { Debug.LogWarning("Sigilbound: preload failed: " + e.Message); }
            Go(ScreenId.Prep);
        }
        void OpenDungeonPrep(DungeonKey key, int floor)
        {
            _prepArena = false;
            _prepDungeon = true; _prepDKey = key; _prepFloor = floor;
            _prepStage = -1; _prepTitan = _prepPractice = _prepHard = false; _prepBack = ScreenId.Dungeon;
            Go(ScreenId.Prep);
        }
        static List<List<EnemySpec>> RivalWaves(Rival rv) => new List<List<EnemySpec>>
        {
            rv.Ids.Where(id => Hero(id) != null).Select(id => new EnemySpec { Template = Hero(id), Level = rv.Level, ShownLevel = rv.Level, Stars = rv.Stars, Mul = 1, El = Hero(id).Element }).ToList(),
        };
        List<List<EnemySpec>> PrepWaves() => _prepTitan ? null : _prepArena ? RivalWaves(_prepRival) : _prepDungeon ? Trials.DungeonWaves(_prepDKey, _prepFloor, G.TodayElement) : WavesFor(_prepStage, _prepHard);
        string PrepTitle() => _prepTitan ? "Titan Challenge" : _prepArena ? $"Arena · vs {_prepRival.Name}" : _prepDungeon ? $"{Trials.Dungeon(_prepDKey).Name} · Floor {_prepFloor + 1}"
            : $"{(_prepHard ? "Hard " : "Stage ")}{Game.StageLabel(_prepStage)} · {StoryScenes.StopName(_prepStage) ?? Chapters[Game.ChapterOf(_prepStage)]}";
        string PrepSub(List<List<EnemySpec>> waves)
        {
            if (_prepTitan) return _prepPractice ? $"{TitanElement(DateTime.Now)} Titan · Practice: no rewards, no try used" : $"{TitanElement(DateTime.Now)} Titan today · {G.S.daily.titanTries} tries left";
            if (_prepArena) return $"{_prepRival.Label} · Lv {_prepRival.Level} · Power ~{Ui.Fmt(_prepRival.Power)} · {G.S.daily.arenaTries} fights left";
            if (_prepDungeon)
            {
                int runs = G.DungeonRunsLeft(_prepDKey), lv = waves.Count > 0 ? waves.SelectMany(w => w).Max(e => e.ShownLevel) : 0;
                return $"Enemy Lv {lv} · {waves.Count} waves{(Trials.IsBossFloor(_prepFloor) ? " · Boss" : "")} · {runs} run{(runs == 1 ? "" : "s")} left";
            }
            return $"Enemy Lv {Game.StageLevel(_prepStage) + (_prepHard ? Game.HardLvl : 0)} · {waves.Count} waves{(Game.IsBossStage(_prepStage) ? " · Boss" : "")}{(_prepHard ? " · Hard" : "")}";
        }
        // One word for the fight button everywhere: Battle (UI/UX review #16: "Fight floor N", "Challenge the Titan").
        public static Rect PrepCta;   // where "Battle" is (the tutorial points at it)
        string PrepGoLabel() => _prepTitan && _prepPractice ? "Battle (practice)" : _prepHard ? "Battle (Hard)" : "Battle";
        bool PrepCanGo() => G.Team.Count > 0 && (!_prepTitan || _prepPractice || G.S.daily.titanTries > 0) && (!_prepDungeon || G.CanEnterFloor(_prepDKey, _prepFloor)) && (!_prepArena || G.S.daily.arenaTries > 0);
        void PrepGo()
        {
            if (_prepArena) Battle.Begin(BattleSpec.ForArena(_prepRival));
            else if (_prepTitan && _prepPractice) Battle.Begin(BattleSpec.TitanPractice());
            else if (_prepDungeon) Battle.Begin(BattleSpec.ForDungeon(_prepDKey, _prepFloor));
            else if (_prepHard) Battle.Begin(BattleSpec.ForHard(_prepStage));
            else Battle.Begin(_prepTitan ? -1 : _prepStage);
        }

        // Preset Save asks before replacing a different saved team (UX review #17: it overwrote silently).
        void AskSavePreset(int k)
        {
            var ph = G.PresetHeroes(k);
            if (ph.Count == 0 || ph.Select(h => h.uid).SequenceEqual(G.S.team)) { G.TeamSave(k); Save(); Toast($"Saved as team {k + 1}"); return; }
            string was = string.Join(", ", ph.Select(h => Hero(h.id).ShortName));
            string now = G.Team.Count == 0 ? "an empty team" : string.Join(", ", G.Team.Select(h => Hero(h.id).ShortName));
            Modal($"Replace team {k + 1}?", 230, b =>
            {
                Ui.Text(new Rect(b.x, b.y, b.width, b.height - 56), $"Team {k + 1} is {was}.\nSave {now} over it?", 14, Palette.Text, FontStyle.Normal, TextAnchor.UpperCenter, true);
                float t = Mathf.Max(44, Ui.Tap);
                int hit = Ui.ButtonRow(new Rect(b.x, b.yMax - t, b.width, t), new[] { ("Keep it", UiRole.Secondary, true), ("Replace", UiRole.Primary, true) });
                if (hit == 0) CloseModal(); else if (hit == 1) { G.TeamSave(k); Save(); CloseModal(); Toast($"Saved as team {k + 1}"); }
            });
        }

        // Enemy chip: the element's icon on a dark disc (its shape reads without colour: UX review #4), name and
        // level; gold ring for a boss. When "Name LvN" doesn't fit on one line (the in-house report's "Tamsin Lv"),
        // the level goes under the name, and the font steps down to 11 (the text floor) before a long name is cut.
        static readonly GUIContent _chipText = new GUIContent();
        static float TextW(string t, int size) { _chipText.text = t; return Ui.Label(size).CalcSize(_chipText).x; }
        static void EnemyChip(Rect r, EnemySpec e, int size = 12)
        {
            float d = Mathf.Min(24, r.height);
            var disc = new Rect(r.x, r.y + (r.height - d) / 2, d, d);
            Ui.ElementBadge(disc, e.El, e.Boss ? Palette.Gold : (Color?)null); // the boss is marked by its gold ring (the word "Boss" cut names off)
            var tr = new Rect(disc.xMax + 4, r.y, r.width - d - 4, r.height);
            string name = e.Template.ShortName, lv = "Lv" + e.ShownLevel;
            if (TextW(name + " " + lv, size) <= tr.width) { Ui.Text(tr, $"{name} {Ui.ColorTag(lv, Palette.Dim)}", size, Palette.Text); return; }
            bool stack = r.height >= 28;
            int fs = size; string n = name;
            while (fs > Ui.MinText && TextW(stack ? n : n + " " + lv, fs) > tr.width) fs--;
            while (n.Length > 3 && TextW(stack ? n : n + " " + lv, fs) > tr.width) n = n.Substring(0, n.Length - 2) + "…";
            if (!stack) { Ui.Text(tr, $"{n} {Ui.ColorTag(lv, Palette.Dim)}", fs, Palette.Text); return; }
            float hh = Mathf.Min(16, tr.height / 2);
            Ui.Text(new Rect(tr.x, tr.center.y - hh, tr.width, hh), n, fs, Palette.Text, FontStyle.Normal, TextAnchor.LowerLeft);
            Ui.Text(new Rect(tr.x, tr.center.y, tr.width, hh), lv, Mathf.Min(fs, 11), Palette.Dim, FontStyle.Normal, TextAnchor.UpperLeft);
        }

        // A soft dark fade at the edge of a scroll view that has more below (and above, once scrolled).
        static void ScrollFade(Rect view, float scrollY, float contentH)
        {
            if (Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < 6; i++)
            {
                float a = 0.11f * (6 - i) / 6f;
                if (scrollY < contentH - view.height - 1) GUI.DrawTexture(new Rect(view.x, view.yMax - (i + 1) * 3, view.width, 3), Ui.Solid(new Color(0.05f, 0.04f, 0.07f, a * 2.4f)));
                if (scrollY > 1) GUI.DrawTexture(new Rect(view.x, view.y + i * 3, view.width, 3), Ui.Solid(new Color(0.05f, 0.04f, 0.07f, a * 2.4f)));
            }
        }

        // Five elements: Flame → Gale → Tide → Flame as a triangle, Light ↔ Shadow below. Rings mark
        // the elements in your team (gold) and among the foes (red); arrows show who beats whom.
        static void DrawElementWheel(Rect r, HashSet<Element> mine, HashSet<Element> theirs)
        {
            var pos = new Dictionary<Element, Vector2>
            {
                [Element.Flame] = new Vector2(0.5f, 0.12f), [Element.Gale] = new Vector2(0.84f, 0.58f), [Element.Tide] = new Vector2(0.16f, 0.58f),
                [Element.Light] = new Vector2(0.3f, 0.9f), [Element.Shadow] = new Vector2(0.7f, 0.9f),
            };
            Vector2 P(Element e) => new Vector2(r.x + pos[e].x * r.width, r.y + pos[e].y * r.height);
            void Arrow(Element a, Element b)
            {
                Vector2 pa = P(a), pb = P(b);
                for (int i = 2; i < 9; i++)
                {
                    var p = Vector2.Lerp(pa, pb, i / 10f);
                    float s = i == 8 ? 6 : 3;
                    Ui.Round(new Rect(p.x - s / 2, p.y - s / 2, s, s), Palette.Element(a), null, 3);
                }
            }
            foreach (var e in Elements) Arrow(e, Strong(e));
            float n = Mathf.Max(24, r.width * 0.2f);
            foreach (var e in Elements)
            {
                var p = P(e); var node = new Rect(p.x - n / 2, p.y - n / 2, n, n);
                Color ring = mine.Contains(e) && theirs.Contains(e) ? Palette.TrimHi : mine.Contains(e) ? Palette.Gold : theirs.Contains(e) ? Palette.Bad : Palette.Bronze;
                Ui.Round(node, Palette.Card, ring, Mathf.RoundToInt(n / 2));
                Icons.Draw(new Rect(node.x + n * 0.2f, node.y + n * 0.2f, n * 0.6f, n * 0.6f), Icons.ForElement(e), Palette.Element(e));
            }
        }
    }
}
