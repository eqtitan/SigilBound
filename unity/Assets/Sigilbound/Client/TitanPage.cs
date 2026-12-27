using System.Collections;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The Titan's page on a wide screen (rects: Core/MenuLayout.TitanPage). The Titan stands there alive in today's element; a tap on
    // one of its moves makes it do the move while the panel says what it does to you. The damage rewards are a track with your best of
    // the day on it, and one button is lit. It was two scrolling columns of text, the Titan only a picture behind them.
    public sealed partial class App
    {
        bool TitanStage => Screen == ScreenId.Titan && Ui.Landscape;
        int _titanMove, _titanTier = -1; Coroutine _titanCo;
        static readonly string[] TitanClips = { "fists", "leap", "breath" };
        static readonly string[][] TitanClipsElse = { new[] { "Ult_Overhead", "Sword_Attack", "Punch_Cross" }, new[] { "Jump" }, new[] { "Ult_Channel", "Interact" } };

        void DrawTitanWide(Rect area)
        {
            var L = MenuLayout.TitanPage(Ui.ToBox(area), Mathf.Max(44, Ui.Tap)); var hero = Ui.ToRect(L.Hero);
            _heroClose = false; _heroStage = NdcBox(hero.x, hero.y, hero.xMax, hero.yMax); _heroBox = null;
            LoadingPlaceholder.DrawStage(hero, _lineup);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), L.Header.W < 320 ? Titan.ShortName : Titan.Name)) { GoBack(); return; }
            if (!ShotNoHints) Ui.TextOnArt(Ui.ToRect(L.Line), Loc.T("titan.hint", "Tap a move to see it"), 11, Palette.Hex("#d6c7a6"));

            Ui.SlimCards = true; Ui.Card(Ui.ToRect(L.Panel)); Ui.SlimCards = false;
            // ---- today: its element, who beats it, the tries left ----
            var el = TitanElement(System.DateTime.Now); var d = Ui.ToRect(L.Today); int tries = G.S.daily.titanTries; float b = Mathf.Min(36, d.height - 6);
            Ui.ElementBadge(new Rect(d.x, d.center.y - b / 2, b, b), el, Palette.Element(el));
            var strong = Elements.Where(x => Strong(x) == el).Select(x => Ui.ColorTag(x.ToString(), Palette.Element(x)));
            Ui.Text(new Rect(d.x + b + 10, d.center.y - 20, d.width - b - 10, 21), Loc.F("titan.today", "{element} today", ("element", Ui.ColorTag(ElName(el), Palette.Element(el)))), 15, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(d.x + b + 10, d.center.y + 1, d.width - b - 10, 18), Loc.F("titan.bring", "Bring {elements} heroes", ("elements", string.Join(" or ", strong))), 12, Palette.Hex("#d6c7a6"));
            var tr = Ui.ToRect(L.Tries);
            Ui.Text(new Rect(tr.x, tr.center.y - 19, tr.width, 18), tries > 0 ? Loc.P("titan.tries", tries, "{n} try left", "{n} tries left") : Loc.T("dungeon.tomorrow", "Back tomorrow"), 12, tries > 0 ? Palette.Gold : Palette.Hex("#c9bda6"), FontStyle.Bold, TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
            {
                var at = new Vector2(tr.center.x + (i - 1) * 20, tr.center.y + 10); bool lit = i < tries;
                if (lit) Motion.Glow(at, 26, Palette.Gold, 0.6f);
                Ui.Dot(new Rect(at.x - 5, at.y - 5, 10, 10), lit ? Palette.Hex("#ffe7b0") : new Color(0.04f, 0.03f, 0.06f, 0.6f), lit ? Palette.Gold : Palette.Line);
            }
            if (RoadArrow(Ui.ToRect(L.Info), Icon.Info)) TitanAbout();

            // ---- its moves ----
            Icon[] marks = { Icon.Sword, Icon.Climb, Icon.Flame };
            for (int i = 0; i < 3; i++)
            {
                var m = Ui.ToRect(L.Moves[i]); string name = Titan.Skills[i].Name; if (Ui.MeasureText(name, 13) > m.width - 44) name = name.Substring(name.LastIndexOf(' ') + 1);
                if (PrepTool(m, marks[i], name, i == _titanMove)) { _titanMove = i; TitanShow(i); }
            }
            var t = Ui.ToRect(L.Text); var sk = Titan.Skills[_titanMove];
            string what = SkillText.DescribeFoe(sk, 1) + (sk.Cooldown > 0 ? " \u00b7 " + Loc.F("titan.every", "every {n} turns", ("n", sk.Cooldown)) : ""), lore = TitanMoveLore[_titanMove]; float wh = TextH(what, 13, t.width), lh = TextH(lore, 12, t.width);
            Ui.Text(new Rect(t.x, t.y, t.width, wh), what, 13, Palette.Text, FontStyle.Bold, TextAnchor.UpperLeft, true);
            if (wh + 4 + lh <= t.height) Ui.Text(new Rect(t.x, t.y + wh + 4, t.width, lh), lore, 12, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.UpperLeft, true);

            TitanTrack(L);
            if (Ui.Button(Ui.ToRect(L.Go), tries > 0 ? Loc.T("road.team", "Team") + " \u25B6" : Loc.T("events.tomorrow", "Tomorrow"), tries > 0 ? Ui.Kind.Primary : Ui.Kind.Secondary, 17, tries > 0)) { OpenPrep(-1, true, ScreenId.Titan); return; }
            if (Ui.Button(Ui.ToRect(L.Second), Loc.T("titan.practice", "Practice"), Ui.Kind.Secondary, 14)) OpenPrep(-1, true, ScreenId.Titan, false, true);
        }

        // The rewards of one fight by damage dealt: a line that fills to today's best, a picture at every step, the picked step in words.
        void TitanTrack(MenuLayout.TitanRects L)
        {
            var r = Ui.ToRect(L.Track); long best = G.S.daily.titanBest; int n = TitanTiers.Length, got = -1; for (int i = 0; i < n; i++) if (best > 0 && best >= TitanTiers[i].Dmg) got = i;
            int pick = _titanTier < 0 ? Mathf.Min(n - 1, got + 1) : _titanTier; float w = r.width / n, dd = Mathf.Min(34, w - 8), cy = r.y + 22 + dd / 2;
            Ui.Text(new Rect(r.x, r.y, r.width, 18), Loc.T("titan.rewards", "Rewards for damage"), 13, Palette.Text, FontStyle.Bold);
            Ui.Text(new Rect(r.x, r.y, r.width, 18), best > 0 ? Loc.F("titan.best", "Best today {n}", ("n", Ui.Fmt(best))) : G.S.titanBestAllTime > 0 ? Loc.F("titan.ever", "Best ever {n}", ("n", Ui.Fmt(G.S.titanBestAllTime))) : Loc.T("titan.every.try", "Every try pays"), 12, Palette.Gold, FontStyle.Bold, TextAnchor.MiddleRight);
            float X(int i) => r.x + w * (i + 0.5f); float x0 = X(0), x1 = X(n - 1);
            float to = got < 0 ? x0 : got == n - 1 ? x1 : Mathf.Lerp(X(got), X(got + 1), (best - TitanTiers[got].Dmg) / (float)(TitanTiers[got + 1].Dmg - TitanTiers[got].Dmg));
            Ui.Round(new Rect(x0, cy - 2, x1 - x0, 4), new Color(1, 1, 1, 0.13f), null, 2);
            if (to > x0) Ui.Round(new Rect(x0, cy - 2, to - x0, 4), Palette.Gold, null, 2);
            for (int i = 0; i < n; i++)
            {
                var rw = TitanTiers[i].Reward; bool have = i <= got, on = i == pick; var c = new Rect(X(i) - dd / 2, cy - dd / 2, dd, dd);
                if (on) Motion.Glow(c.center, dd * 1.9f, Palette.Gold, 0.55f);
                Ui.Dot(c, new Color(0.045f, 0.035f, 0.07f), have || on ? Palette.Gold : Palette.Trim);
                Icons.Currency(new Rect(c.x + 5, c.y + 5, dd - 10, dd - 10), rw.Radiant > 0 ? Icons.Cur.RadiantShard : rw.Mystic > 0 ? Icons.Cur.MysticShard : Icons.Cur.WornShard);
                if (have) { var k = new Rect(c.xMax - 13, c.yMax - 13, 15, 15); Ui.Dot(k, Palette.Hex("#123a22"), Palette.Good); Icons.Draw(new Rect(k.x + 3, k.y + 3, 9, 9), Icon.Check, Palette.Good); }
                Ui.Text(new Rect(X(i) - w / 2, c.yMax + 2, w, 16), i == 0 ? Loc.T("titan.any", "Any") : Loc.F("titan.k", "{n}k", ("n", TitanTiers[i].Dmg / 1000)), 12, on ? Palette.Gold : Palette.Hex("#d6c7a6"), FontStyle.Bold, TextAnchor.MiddleCenter);
                if (Ui.Button(new Rect(X(i) - w / 2, r.y + 18, w, r.height - 18), "", Ui.Kind.Ghost)) { _titanTier = i; Sound.I?.Play(UiAudio.Tap); }
            }
            Ui.Round(Ui.ToRect(L.Drop), new Color(1, 1, 1, 0.05f), null, 8); DrawRewardParts(Ui.ToRect(L.Drop), TitanTiers[pick].Reward, 13, Palette.Text);
        }

        // It does the move where it stands, its chest flaring as in the fight.
        void TitanShow(int move)
        {
            if (_lineup.Count != 1 || !_lineup[0] || _lineup[0].Hero == null || _lineup[0].AwaitingModel) return;
            if (_titanCo != null) StopCoroutine(_titanCo);
            _titanCo = StartCoroutine(TitanDoes(_lineup[0], move));
        }
        IEnumerator TitanDoes(CharacterView v, int move)
        {
            var m = v.Hero; var body = TitanBody.Of(v); string clip = TitanSpec.Current.ClipOf(TitanClips[move], null); if (clip == null || !m.Has(clip)) clip = TitanClipsElse[move].FirstOrDefault(m.Has); if (clip == null) yield break;
            m.PlayFrom(clip, 0f, 1f); body?.Charge(1, 0.5f); if (move == 2) Sound.I?.Play("titanRoar", 0.5f, 1, 0);
            float len = m.Length(clip), hit = len * (move == 0 ? (float)TitanSpec.Current.Ev("fists", "impact", 0.56) : 0.6f);
            yield return new WaitForSeconds(hit); if (!v) yield break;
            body?.Pulse(); body?.Charge(0, 0.6f);
            yield return new WaitForSeconds(Mathf.Max(0, len - hit)); if (!v) yield break;
            string land = move == 1 ? TitanSpec.Current.ClipOf("land", null) : null;
            if (land != null && m.Has(land)) { m.PlayFrom(land, 0f, 1f); body?.Pulse(); yield return new WaitForSeconds(m.Length(land)); if (!v) yield break; }
            m.Idle(0.3f); _titanCo = null;
        }

        void TitanAbout() => InfoModal(Loc.T("titan.about", "The Titan"), 300, b =>
        {
            float t = Mathf.Max(44, Ui.Tap);
            Ui.Text(new Rect(b.x, b.y, b.width, b.height - t - 8), Loc.F("titan.rules", "It can't be killed: deal as much damage as you can in {n} of its turns. It is immune to stun and to turn meter drain.", ("n", TitanTurns)) + "\n\n" + TitanRidges, 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
            if (ModalFooter(b, Loc.T("common.close", "Close"))) CloseModal();
        });
    }
}
