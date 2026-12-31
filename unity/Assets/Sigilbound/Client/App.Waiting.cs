// Rewards that wait (Core/Waiting.cs, docs/sigilbound/art/TOWN.md). In town a chest stands on the terrace of every place that
// holds one. Anywhere else, and at the end of a fight, finishing something slides a short notice in at the right.
// Owner, 2026-12-31: "When there is a notification like completed quest how can the user see that?"
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class App
    {
        List<WaitingReward> _waiting = new List<WaitingReward>(); float _waitingAt; Game _waitingOf;
        readonly HashSet<string> _waitingSeen = new HashSet<string>(); readonly Dictionary<string, float> _chestSince = new Dictionary<string, float>();
        string _doneTitle, _doneText, _donePlace; float _doneT0 = -99;
        public const float DoneSecs = 5f;

        // Every frame; the list itself is made four times a second.
        void UpdateWaiting()
        {
            if (Time.unscaledTime < _waitingAt && _waitingOf == G) return;
            _waitingAt = Time.unscaledTime + 0.25f; bool first = _waitingOf != G; _waitingOf = G;
            _waiting = Waiting.For(G);
            foreach (var id in new[] { "quests", "achievements", "calendar", "trials" })
                if (!_waiting.Exists(w => w.Place == id)) _chestSince.Remove(id); else if (!_chestSince.ContainsKey(id)) _chestSince[id] = Motion.Now;
            if (first) { _waitingSeen.Clear(); foreach (var w in _waiting) _waitingSeen.Add(w.Id); return; }   // what already waited is no news
            if (Screen == ScreenId.Battle && !(Battle.EndSceneUp && Battle.EndSettled)) return;   // never over a fight: it comes when the rewards are in
            var fresh = _waiting.FindAll(w => !_waitingSeen.Contains(w.Id));
            _waitingSeen.Clear(); foreach (var w in _waiting) _waitingSeen.Add(w.Id);
            // The town shows its chest, and the pages themselves show what is ready.
            if (TownOn || Screen == ScreenId.Quests || Screen == ScreenId.Achievements || Tutorial.Active) return;
            fresh.RemoveAll(w => w.Name == null); if (fresh.Count == 0) return;
            bool quest = fresh.Exists(w => w.Quest), both = quest && fresh.Exists(w => !w.Quest);
            _donePlace = quest ? "quests" : "achievements"; _doneT0 = Motion.Now;
            _doneTitle = fresh.Count > 1 ? Loc.F("done.many", "{n} rewards are ready", ("n", fresh.Count)) : quest ? Loc.T("done.quest", "Quest finished") : Loc.T("done.medal", "Achievement earned");
            _doneText = fresh.Count == 1 ? fresh[0].Name : both ? Loc.T("done.both", "Quests and achievements") : quest ? Loc.T("done.quests", "Quests") : Loc.T("done.medals", "Achievements");
        }

        // The notice: the chest and two lines on a soft shade, no box. A tap opens the page; at the end of a fight it only tells.
        void DrawDone()
        {
            float t = Motion.Now - _doneT0; bool fight = Screen == ScreenId.Battle;
            if (fight && !Battle.EndSceneUp) { _doneTitle = null; return; }   // the next fight has begun
            if (_doneTitle == null || t < 0 || t > DoneSecs && !fight) return;   // at the end of a fight it stays with the results
            var s = Ui.SafeContent();
            string line = _doneText, how = fight ? Loc.T("done.home", "Collect it at Home") : Loc.T("done.tap", "Tap to collect");
            float w = Mathf.Max(SerifW(_doneTitle, 16), (float)Ui.MeasureText(line, 13), (float)Ui.MeasureText(how, 13)) + 78, h = 60;
            float come = Motion.On ? UiMotion.EaseOut(Mathf.Clamp01(t / 0.35f)) : 1, away = fight ? 1 : Mathf.Clamp01((DoneSecs - t) / 0.4f);
            // On a page it stands in the free end of the tab bar, over no button; where the tabs fill the bar, just above it.
            float bar = Ui.Safe.yMax - 64, room = s.xMax - NavCell(NavItems.Length - 1, bar).xMax;
            var r = new Rect(s.xMax - w - 6, room > w + 12 ? bar + 2 : bar - h - 6, w, h);
            if (fight)   // beside the Stats button, clear of the title and the heroes; under it where the screen is too narrow
            {
                float stats = Mathf.Max(44, Ui.Tap) + 14; bool beside = s.xMax - stats - w > s.center.x + 140;
                r.x = s.xMax - w - (beside ? stats : 6); r.y = s.y + (beside ? 4 : stats + 10);
            }
            if (Motion.Moves) r.x += 60 * (1 - come);
            if (!fight && !ModalOpen && Ui.Button(r, "", Ui.Kind.Ghost)) { _doneT0 = -99; if (_donePlace == "quests") OpenQuests(); else Go(ScreenId.Achievements); return; }
            var was = GUI.color; GUI.color = new Color(1, 1, 1, come * away);
            Cloud(new Rect(r.x - 26, r.y - 12, r.width + 60, r.height + 24), 1f); Cloud(new Rect(r.x - 10, r.y - 4, r.width + 30, r.height + 8), 0.8f);
            Icons.Painted(ChestPose(new Rect(r.x, r.y + 1, 58, 58), t), "chest");
            var words = new Rect(r.x + 66, r.y + 1, r.width - 66, 22);
            Lettering(words, _doneTitle, 16, Palette.Gold, true, false, TextAnchor.MiddleLeft);
            Lettering(new Rect(words.x, words.y + 21, words.width, 17), line, 13, Palette.Text, false, false, TextAnchor.MiddleLeft);
            Lettering(new Rect(words.x, words.y + 38, words.width, 17), how, 13, new Color(0.80f, 0.79f, 0.84f), false, false, TextAnchor.MiddleLeft);
            GUI.color = was;
        }

        // A chest drops in with a bounce, then gives a small hop every few seconds.
        static Rect ChestPose(Rect r, float since)
        {
            if (!Motion.Moves) return r;
            float pop = Mathf.Clamp01(since / 0.45f), size = pop >= 1 ? 1 : 1 + 0.25f * Mathf.Sin(pop * Mathf.PI) - (1 - pop) * (1 - pop);
            float hop = Mathf.Repeat(since, 3.2f) - 2.6f, up = hop > 0 ? Mathf.Abs(Mathf.Sin(hop / 0.6f * Mathf.PI * 2)) * (1 - hop / 0.6f) * 0.16f : 0;
            float w = r.width * size, h = r.height * size;
            return new Rect(r.center.x - w / 2, r.yMax - h - up * r.height, w, h);
        }

        // The chests of the town, under the lettering.
        void DrawChests()
        {
            foreach (var kv in _chestSince)
            {
                if (Event.current.type != EventType.Repaint) break;
                Icons.Painted(ChestPose(ChestRect(kv.Key), Motion.Now - kv.Value), "chest");
            }
        }
        Rect ChestRect(string id)
        {
            var (x, y, z) = Town.Chest(id); var foot = TownPoint(x, y, z); float w = Mathf.Max(46, TownPoint(x + 1.05f, y, z).x - TownPoint(x - 1.05f, y, z).x);
            return new Rect(foot.x - w / 2, foot.y - w * 0.82f, w, w);
        }
    }
}
