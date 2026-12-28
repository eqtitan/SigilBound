using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // Ranking one hero up on a wide screen (rects: Core/MenuLayout.RankUp). The hero stands there live under their stars, the next star
    // waiting as an outline; the heroes used up are faces in the panel, and on Rank Up they fly into the hero as light. One button is
    // ever lit, whatever comes next: train, prepare or rank up. It was two scrolling columns that shared the page with the bulk tools.
    public sealed partial class App
    {
        bool RankHero => Screen == ScreenId.Heroes && (_rp == RosterPanel.RankUp || _rp == RosterPanel.RankPick) && Ui.Landscape && G.HeroByUid(_rankUid) != null;
        bool RankStage => RankHero && _rp == RosterPanel.RankUp;

        List<(string id, Rect from)> _rankFly = new List<(string id, Rect from)>(); float _rankT0 = -9; Box[] _rankFaces;
        const float RankFlySecs = 0.5f, RankFlyStep = 0.08f, RankStarSecs = 0.6f;
        float RankLands => _rankT0 + RankFlySecs + Mathf.Max(0, _rankFly.Count - 1) * RankFlyStep;

        void DrawRankWide(Rect area, HeroSave h)
        {
            _heroClose = false;
            var t = Hero(h.id); bool maxed = h.stars >= MaxStars; int cap = MaxLevelFor(h.stars), gold = RankUpGold(h.stars), sig = maxed ? 0 : G.HuntSigilsFor(h); bool atCap = h.level >= cap;
            var L = MenuLayout.RankUp(Ui.ToBox(area), Mathf.Max(44, Ui.Tap), maxed ? 1 : h.stars, sig > 0);
            var hero = Ui.ToRect(L.Hero); _rankFaces = L.Faces;
            _heroStage = NdcBox(hero.x, hero.y + 4, hero.xMax, hero.yMax); _heroBox = null;
            LoadingPlaceholder.DrawStage(hero, _lineup);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), Loc.T("rankup.title", "Rank Up"))) { RosterBack(); return; }
            float landed = Motion.Now - RankLands; bool busy = landed < RankStarSecs;   // a second tap on Rank Up must not press what comes next
            if (landed >= 0 && landed < RankStarSecs && Event.current.type == EventType.Repaint) Motion.Shine(hero.center, 180 + 320 * landed / RankStarSecs, Motion.Now, Color.Lerp(Color.white, Palette.Gold, landed / RankStarSecs), 1.4f * (1 - landed / RankStarSecs));
            RankStars(Ui.ToRect(L.Stars), h.stars, landed);

            if (PrepTool(Ui.ToRect(L.Tools[0]), Icon.Auto, Loc.T("rankup.fill", "Auto-fill"), false, maxed) && !maxed)
            {
                FillSlots(h, false);
                if (_slots.Any(s => s == null)) Toast(Loc.F("rankup.fill.short", "Only {n} of {all} safe heroes. Pick the rest by hand.", ("n", _slots.Count(s => s != null)), ("all", h.stars)));
            }
            var prep = maxed ? null : RankPrepPlan(h); bool canPrep = prep != null && prep.Steps.Count > 0;
            if (PrepTool(Ui.ToRect(L.Tools[1]), Icon.Plus, Loc.T("rankup.prepare.word", "Prepare"), false, !canPrep)) { if (canPrep) AskPrepare(h, prep); else Toast(RankPrepWhy(h, prep, maxed)); }
            if (PrepTool(Ui.ToRect(L.Tools[2]), Icon.Climb, Loc.T("rankup.all.word", "Rank all"))) { OpenPanel(RosterPanel.RankAll); return; }

            // ---- the panel ----
            Ui.SlimCards = true; Ui.Card(Ui.ToRect(L.Panel)); Ui.SlimCards = false;
            float tagW = Ui.Label(13, null, FontStyle.Bold).CalcSize(new GUIContent(Tag(t))).x + 12; bool roomy = L.Title.W - tagW > 190;   // a narrow panel: the name alone
            Ui.Text(Ui.ToRect(L.Title), t.Name, 18, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleLeft, false, true);
            if (roomy) Ui.Text(Ui.ToRect(L.Title), Tag(t), 13, Palette.Text, FontStyle.Bold, TextAnchor.MiddleRight);
            if (maxed)
            {
                Ui.Text(Ui.ToRect(L.Inner), Loc.T("hero.ascended", "Fully ascended!"), 24, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter, false, true);
                RankFlight(hero); return;
            }
            int p0 = G.Power(h); h.stars++; int p1 = G.Power(h); h.stars--;
            RankGains(Ui.ToRect(L.Stats), (Loc.T("rankup.cap", "Highest level"), cap.ToString(), MaxLevelFor(h.stars + 1).ToString()), (Loc.T("rankup.power", "Power"), Ui.Fmt(p0), Ui.Fmt(p1)), (Loc.T("rankup.stats", "HP, ATK, DEF"), null, "+15%"));

            int ready = _slots.Count(s => s != null); var warn = _slots.Select(f => f == null ? null : G.ProtectWarning(f)).ToList(); bool danger = warn.Any(Game.Dangerous), full = ready == h.stars;
            var lab = Ui.ToRect(L.Label);
            Ui.Text(lab, Loc.P("rankup.uses", h.stars, "Uses up {n} hero", "Uses up {n} heroes") + Loc.F("rankup.uses.at", " at {n}", ("n", h.stars)) + "\u2605", 14, Palette.Text, FontStyle.Bold);
            Ui.Text(lab, Loc.F("rankup.ready", "{n} of {all} ready", ("n", ready), ("all", h.stars)), 13, full ? Palette.Good : Palette.Gold, FontStyle.Bold, TextAnchor.MiddleRight);
            for (int i = 0; i < _slots.Count && i < L.Faces.Length; i++) if (RankFace(Ui.ToRect(L.Faces[i]), i, warn[i]) && !busy) { _slotPick = i; OpenPanel(RosterPanel.RankPick); return; }

            // ---- one line on what is in the way, one lit button for the next step ----
            var note = Ui.ToRect(L.Note); var go = Ui.ToRect(L.Go); string say = null; var tone = Palette.Hex("#d6c7a6");
            if (warn.Any(w => w != null))
            {
                say = Loc.F(danger ? "rankup.careful" : "rankup.picked", danger ? "Careful, picked by hand: {names}. Hold the button to confirm." : "Picked by hand: {names}.", ("names", string.Join(", ", Enumerable.Range(0, _slots.Count).Where(i => warn[i] != null).Select(i => $"{Hero(_slots[i].id).ShortName} ({warn[i]})"))));
                tone = danger ? Palette.Bad : Palette.Hex("#e8b45a");
            }
            if (!atCap)
            {
                say ??= Loc.F("rankup.level.first", "Level {cap} comes first. {name} is level {n}.", ("cap", cap), ("name", t.ShortName), ("n", h.level));
                if (Ui.Button(go, Loc.F("rankup.train", "Train to {cap}", ("cap", cap)), Ui.Kind.Primary, 16) && !busy) { _heroUid = h.uid; Go(ScreenId.Hero); return; }
            }
            else if (!full && canPrep && ready >= G.FodderReady(h))
            {
                int makes = h.stars - G.FodderReady(h) - prep.Short;
                say ??= Loc.F("rankup.prepare.what", "Prepare makes {n} more from {used} spare heroes for {gold} gold.", ("n", makes), ("used", prep.FodderUsed), ("gold", Ui.Fmt(prep.Gold)));
                if (Ui.Button(go, Loc.T("rankup.prepare.button", "Prepare fodder"), Ui.Kind.Primary, 16) && !busy) AskPrepare(h, prep);
            }
            else
            {
                bool rich = G.S.gold >= gold, can = full && rich;
                say ??= !full ? RankPrepWhy(h, prep, false) : rich ? Loc.T("rankup.gone", "The heroes used up are gone for good.") : Loc.F("rankup.gold", "You have {n} of {all} gold.", ("n", Ui.Fmt(G.S.gold)), ("all", Ui.Fmt(gold)));
                string label = Loc.F("rankup.go", "Rank Up · {n}", ("n", Ui.Fmt(gold)));
                if ((danger ? HoldButton(go, Loc.F("rankup.hold", "Hold: {what}", ("what", label)), "rankup", can) : Ui.Button(go, label, Ui.Kind.Primary, 16, can)) && !busy)
                { RankGo(h); return; }
            }
            Ui.Text(note, say, 12, tone, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            if (sig > 0) RankSigils(Ui.ToRect(L.Second), h, sig);
            RankFlight(hero);
        }

        void RankGo(HeroSave h)
        {
            int was = h.stars; var from = _slots.Select((f, i) => (f.id, Ui.ToRect(_rankFaces[i]))).ToList();
            DoRankUp(h);
            if (h.stars == was) return;
            _rankFly = Access.ReduceMotion ? new List<(string id, Rect from)>() : from; _rankT0 = Motion.Now; StartCoroutine(RankBurst());
        }
        IEnumerator RankBurst() { while (Motion.Now < RankLands) yield return null; if (RankStage) Vfx.I?.Burst(new Vector3(0, 1.5f, 0.4f), Palette.Gold, true); }

        // The stars they have, and the next one as an outline that breathes; a new one lands with a flash.
        static void RankStars(Rect r, int stars, float landed)
        {
            if (Event.current.type != EventType.Repaint) return;
            int n = landed < 0 ? stars : Mathf.Min(MaxStars, stars + 1); const float s = 28, gap = 6; float x = r.center.x - (n * (s + gap) - gap) / 2;
            Ui.Round(new Rect(x - 14, r.y - 1, n * (s + gap) - gap + 28, r.height + 2), new Color(0.04f, 0.03f, 0.06f, 0.6f), null, 17);
            for (int i = 0; i < n; i++)
            {
                var b = new Rect(x + i * (s + gap), r.center.y - s / 2, s, s); bool on = i < stars, fresh = i == stars - 1 && landed < RankStarSecs;
                if (fresh && landed < 0) on = false;
                if (on)
                {
                    if (fresh) { float k = 1 - landed / RankStarSecs; Motion.Shine(b.center, 60 + 70 * k, Motion.Now, Palette.Gold, 1.6f * k); b = new Rect(b.x - 9 * k, b.y - 9 * k, s + 18 * k, s + 18 * k); }
                    Motion.Glow(b.center, 44, Palette.Gold, 0.4f); Icons.Draw(b, Icon.Star, Palette.Gold);
                }
                else { float a = Access.ReduceMotion ? 0.6f : 0.45f + 0.25f * Mathf.Sin(Motion.Now * 3); Icons.Draw(b, Icon.StarEmpty, new Color(1f, 0.86f, 0.5f, a)); }
            }
        }

        static void RankGains(Rect r, params (string name, string from, string to)[] parts)
        {
            var was = GUI.color; GUI.color = new Color(0.85f, 0.68f, 0.36f, 0.5f); Motion.Beam(new Rect(r.x, r.y - 5, r.width, 1.5f)); Motion.Beam(new Rect(r.x, r.yMax + 4, r.width, 1.5f)); GUI.color = was;
            float w = r.width / parts.Length;
            for (int i = 0; i < parts.Length; i++)
            {
                var (name, from, to) = parts[i];
                Ui.Text(new Rect(r.x + i * w, r.y, w, 22), (from == null ? "" : Ui.ColorTag(from + "  \u2192  ", Palette.Hex("#c9bda6"))) + Ui.ColorTag(to, Palette.Good), 15, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(r.x + i * w, r.y + 21, w, 16), name, 11, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.MiddleCenter);
            }
        }

        // One hero used up: a face to change, or an empty place to fill. True when tapped.
        bool RankFace(Rect r, int i, string warn)
        {
            var f = _slots[i]; bool danger = Game.Dangerous(warn); float over = r.width + 16; var words = new Rect(r.center.x - over / 2, r.yMax + 3, over, 16);
            if (f == null)
            {
                Ui.Dot(r, GearDark, Palette.Bronze); Icons.Draw(new Rect(r.center.x - 10, r.center.y - 10, 20, 20), Icon.Plus, Palette.Gold);
                Ui.Text(words, Loc.T("rankup.pick", "Pick"), 12, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            else
            {
                var t = Hero(f.id); var ring = danger ? Palette.Bad : warn != null ? Palette.Hex("#e8b45a") : Palette.Rarity(t.Rarity);
                Ui.Dot(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), ring); Ui.Dot(r, Palette.Bg);
                if (!Portraits.Round(r, t.Id, 1)) Icons.Draw(new Rect(r.x + r.width * 0.25f, r.y + r.height * 0.25f, r.width * 0.5f, r.height * 0.5f), Icons.ForElement(t.Element), Palette.Element(t.Element));
                Ui.Text(words, t.ShortName, 12, Palette.Text, FontStyle.Bold, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(words.x, words.yMax - 1, over, 15), warn ?? Loc.F("rankup.lv", "Lv {n}", ("n", f.level)), 11, warn != null ? ring : Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.MiddleCenter);
            }
            return Ui.Button(new Rect(r.x, r.y, r.width, r.height + MenuLayout.RankWordsH), "", Ui.Kind.Ghost);
        }

        // The faces on their way into the hero: each one a comet that shrinks into light.
        void RankFlight(Rect hero)
        {
            if (Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < _rankFly.Count; i++)
            {
                float k = (Motion.Now - _rankT0 - i * RankFlyStep) / RankFlySecs; if (k < 0 || k >= 1) continue;
                float e = k * k; var a = _rankFly[i].from.center; var b = new Vector2(hero.center.x, hero.y + hero.height * 0.45f);
                Vector2 At(float u) => Vector2.Lerp(a, b, u) + new Vector2(0, -90 * Mathf.Sin(u * Mathf.PI));
                for (int j = 1; j <= 5; j++) Motion.Glow(At(Mathf.Max(0, e - j * 0.05f)), 46 - 6 * j, Palette.Gold, 0.55f - 0.08f * j);
                float d = Mathf.Lerp(_rankFly[i].from.width, 16, e); var at = At(e); var r = new Rect(at.x - d / 2, at.y - d / 2, d, d);
                Motion.Shine(at, d * 1.9f, Motion.Now, Palette.Gold, 0.9f); Ui.Dot(new Rect(r.x - 2, r.y - 2, d + 4, d + 4), Palette.Gold); Portraits.Round(r, _rankFly[i].id, 1);
            }
        }

        RankAllPlan RankPrepPlan(HeroSave h)
        {
            if (G.FodderReady(h) >= h.stars) return null;
            string key = $"{h.uid}:{h.stars}:{G.S.heroes.Count}:{G.S.gold}";
            if (_prepKey != key) { _prepPlan = G.PlanFodder(h); _prepKey = key; }
            return _prepPlan;
        }
        static string RankPrepWhy(HeroSave h, RankAllPlan plan, bool maxed) => maxed ? Loc.T("hero.ascended", "Fully ascended!")
            : plan == null ? Loc.T("rankup.enough", "Enough safe heroes are ready. Auto-fill picks them.")
            : plan.GoldShort ? Loc.T("rankup.nogold", "Not enough gold to make more yet.")
            : Loc.F("rankup.nospare", "No spare heroes to make {n}-star ones from yet. Summon more, or pick by hand.", ("n", h.stars));

        // Hunt Sigils (stage R4): each fills one place for the featured hero; the rest come from the faces.
        void RankSigils(Rect r, HeroSave h, int sig)
        {
            int use = Mathf.Min(sig, h.stars); var rest = _slots.Where(x => x != null).Take(h.stars - use).ToList(); bool ok = rest.Count == h.stars - use && G.CanRankUpWithSigils(h);
            string label = use == h.stars ? Loc.P("rankup.sigils", use, "{n} Hunt Sigil", "{n} Hunt Sigils") : Loc.F("rankup.sigils.and", "{n} Hunt Sigils + {k}", ("n", use), ("k", h.stars - use));
            if (!Ui.Button(r, label, Ui.Kind.Secondary, 14, ok)) return;
            if (!G.RankUpWithSigils(h, rest, use)) { Toast(Loc.T("rankup.gone.off", "That rank-up isn't possible any more.")); return; }
            Save(); Sound.I?.Play(UiAudio.RankUp); Toast(Loc.F("hunt.sigil.toast", "{hero} is now {stars}★! (Hunt Sigils)", ("hero", Hero(h.id).ShortName), ("stars", h.stars)));
            _rankFly.Clear(); _rankT0 = Motion.Now; StartCoroutine(RankBurst()); FillSlots(h, true);
        }
    }
}
