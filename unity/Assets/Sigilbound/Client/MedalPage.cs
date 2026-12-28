using System.Linq;
using Sigilbound.Core;
using UnityEngine;

namespace Sigilbound.Client
{
    // Achievements on a wide screen (rects: Core/MenuLayout.Medals): every medal hangs on one wall, dark until it is earned, and a plate
    // tells about the one picked. It opens on a medal waiting to be claimed, and claiming moves on to the next. It was two columns of boxes.
    public sealed partial class App
    {
        string _medalPick; (string id, float t0) _medalLit = (null, -9);
        const float MedalLitSecs = 0.8f;

        static string MedalIcon(string id) => id switch
        {
            "win10" => "sword", "win100" => "shield", "win500" => "helm", "ch1" => "map", "ch5" => "map", "ch10" => "home", "hard6" => "skull", "hard30" => "skull", "heroes10" => "heart", "codex24" => "tome",
            "summon50" => "portal", "star6" => "star", "lv60" => "bolt", "gear10" => "gear", "titan" => "crown", "dungeon" => "tower", _ => "trophy",
        };
        Achievement MedalNext() => Game.Achievements.FirstOrDefault(G.AchReady) ?? Game.Achievements.Where(a => !G.AchClaimed(a)).OrderByDescending(a => G.AchProgress(a) / (float)a.Goal).FirstOrDefault() ?? Game.Achievements[0];

        void DrawMedalsWide(Rect area)
        {
            var all = Game.Achievements; var L = MenuLayout.Medals(Ui.ToBox(area), Mathf.Max(44, Ui.Tap), all.Length);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), Loc.T("medals.title", "Achievements"))) { _medalPick = null; GoBack(); return; }
            if (_medalPick == null) _medalPick = MedalNext().Id;
            int got = all.Count(G.AchClaimed), ready = G.AchReadyCount; float way = got / (float)all.Length;
            Ui.TextOnArt(Ui.ToRect(L.Note), ready > 0 ? Loc.P("medals.ready", ready, "{n} to claim", "{n} to claim") : Loc.F("medals.got", "{n} of {all} earned", ("n", got), ("all", all.Length)), 13, ready > 0 ? Palette.TrimHi : Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleRight);
            var wall = Ui.ToRect(L.Wall); SealArt.Sigil(wall.center, wall.height * 2.1f, Color.Lerp(Palette.Hex("#8c6bd6"), Palette.Gold, way), 0.16f + 0.3f * way);
            for (int i = 0; i < all.Length; i++)
            {
                var a = all[i]; var r = Ui.ToRect(L.Medals[i]); bool claimed = G.AchClaimed(a), can = G.AchReady(a), on = a.Id == _medalPick; float since = Motion.Now - _medalLit.t0;
                if (a.Id == _medalLit.id && since < MedalLitSecs) { float k = 1 - since / MedalLitSecs; Motion.Shine(r.center, r.width * (1.6f + 1.6f * (1 - k)), Motion.Now, Palette.TrimHi, k); }
                SealArt.Medal(r, MedalIcon(a.Id), G.AchProgress(a) / (float)a.Goal, can, claimed, false, on);
                if (on) SealArt.Arc(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), 1, Palette.TrimHi);
                if (L.Cell >= MenuLayout.MedalNameMinW) Ui.TextOnArt(new Rect(r.center.x - L.Cell / 2 + 3, r.yMax + 3, L.Cell - 6, MenuLayout.MedalNameH - 1), a.Name, 12, can ? Palette.TrimHi : claimed || on ? Palette.Text : Palette.Hex("#b8aa92"), FontStyle.Bold);
                float hw = Mathf.Min(L.Cell, Mathf.Max(r.width, 60));
                if (Ui.Button(new Rect(r.center.x - hw / 2, r.y, hw, r.height + (L.Cell >= MenuLayout.MedalNameMinW ? MenuLayout.MedalNameH : 0)), "", Ui.Kind.Ghost) && !on) { _medalPick = a.Id; Sound.I?.Play(UiAudio.Tap); }
            }
            MedalPlate(L, all.First(a => a.Id == _medalPick));
        }

        void MedalPlate(MenuLayout.MedalRects L, Achievement a)
        {
            bool claimed = G.AchClaimed(a), ready = G.AchReady(a); long v = G.AchProgress(a); float way = v / (float)a.Goal;
            Ui.Round(Ui.ToRect(L.Plate), new Color(0.045f, 0.035f, 0.07f, 0.9f), Palette.Trim, 10);
            SealArt.Medal(Ui.ToRect(L.Big), MedalIcon(a.Id), way, ready, claimed, false);
            var w = Ui.ToRect(L.Words); float y = w.center.y - 38;
            Ui.Text(new Rect(w.x, y, w.width, 26), a.Name, 20, Palette.TrimHi, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            Ui.Text(new Rect(w.x, y + 27, w.width, 20), a.Desc, 14, Palette.Text);
            Ui.Text(new Rect(w.x, y + 50, w.width, 22), $"{Ui.Fmt(System.Math.Min(v, a.Goal))} / {Ui.Fmt(a.Goal)}", 15, claimed ? Palette.Good : Palette.Gold, FontStyle.Bold);
            var z = Ui.ToRect(L.Prize); var parts = RewardParts(a.Reward); float pw = z.width / Mathf.Max(1, parts.Count), art = Mathf.Min(36, pw - 16);
            for (int i = 0; i < parts.Count; i++)
            {
                float cx = z.x + (i + 0.5f) * pw; var was = GUI.color; GUI.color = new Color(1, 1, 1, claimed ? 0.45f : 1); Icons.Currency(new Rect(cx - art / 2, z.center.y - 28, art, art), parts[i].cur); GUI.color = was;
                Ui.Text(new Rect(cx - pw / 2, z.center.y + 14, pw, 20), parts[i].amount, 14, claimed ? Palette.Dim : Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            var go = Ui.ToRect(L.Go);
            if (!ready) { Ui.StatePlate(go, claimed ? Loc.T("quests.done", "Done") : $"{Mathf.FloorToInt(100f * Mathf.Min(1, way))}%", claimed); return; }
            if (!Ui.Button(go, Loc.T("quests.claim", "Claim"), Ui.Kind.Primary, 16)) return;
            var rw = G.ClaimAch(a.Id); if (rw == null) return;
            Save(); Sound.I?.Play(UiAudio.RewardM); RewardToast($"{a.Name}: {rw}", rw, go); _medalLit = (a.Id, Access.ReduceMotion ? -9 : Motion.Now); if (G.AchReadyCount > 0) _medalPick = MedalNext().Id;
        }
    }
}
