using System.Collections.Generic;
using System.Linq;
using Sigilbound.Core;
using UnityEngine;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    // The gear page on a wide screen (rects: Core/MenuLayout.Gear). Every piece is a rendered object (Resources/Skin/icons/gear_*,
    // Tools~/skin/gear_icons.py): four around the hero who wears them, the bag as a grid of pictures, one big one with its numbers.
    // Only one button is ever lit: Equip, when nobody wears the piece looked at.
    public sealed partial class App
    {
        int _gearPick;                                  // the piece looked at (uid); 0: chosen when the page or the slot opens
        (int uid, Rect from, float t0) _gearFly;        // the piece on its way from the panel to its slot
        float _gearUpT0 = -9;                           // when the picked piece was last upgraded (it flares)
        const float GearFlySecs = 0.42f, GearFlashSecs = 0.7f;
        (string key, int now, int then) _gearPower;     // the power line, worked out once per change

        bool GearStage => Screen == ScreenId.Equip && Ui.Landscape;

        static string GearIcon(Slot slot, GearSet set) => $"gear_{slot.ToString().ToLowerInvariant()}_{set.ToString().ToLowerInvariant()}";
        static readonly Color GearDark = new Color(0.035f, 0.03f, 0.055f, 0.86f);

        // A piece drawn as an object: light in its rarity's colour behind it, the picture, nothing else.
        static void GearPicture(Rect r, GearSave g, float light)
        {
            if (Event.current.type != EventType.Repaint) return;
            Motion.Glow(r.center, r.width * 1.25f, Palette.GearRarity(g.rarity), light * (0.35f + 0.1f * g.rarity));
            if (!Icons.Painted(r, GearIcon(g.Slot, g.Set))) Icons.Draw(new Rect(r.x + r.width * 0.2f, r.y + r.height * 0.2f, r.width * 0.6f, r.height * 0.6f), GearGlyph(g.Slot), Palette.GearRarity(g.rarity));
        }
        static Icon GearGlyph(Slot s) => s == Slot.Weapon ? Icon.Sword : s == Slot.Helm ? Icon.Helm : s == Slot.Chest ? Icon.Shield : Icon.Bolt;

        // A better piece for the slot that nobody wears.
        bool GearBetter(HeroSave h, Slot slot)
        {
            var on = G.GearByUid(h.GetGear(slot)); double best = on == null ? 0 : Game.GearScore(on);
            foreach (var g in G.S.gear) if (g.Slot == slot && Game.GearScore(g) > best + 0.01 && G.GearOwner(g) == null) return true;
            return false;
        }

        // One of the hero's four pieces: a dark round setting with the object standing out of it, its level and slot name under it.
        bool GearMedal(Rect r, HeroSave h, Slot slot, bool on)
        {
            var g = G.GearByUid(h.GetGear(slot)); bool flying = g != null && _gearFly.uid == g.uid && Motion.Now - _gearFly.t0 < GearFlySecs;
            if (Event.current.type == EventType.Repaint)
            {
                float t = Motion.Now, pulse = Access.ReduceMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(t * 3);
                if (on) Motion.Shine(r.center, r.width * 1.75f, t, Palette.Gold, 0.55f + 0.25f * pulse);
                Ui.Dot(r, GearDark, on ? Palette.Gold : g != null ? Palette.GearRarity(g.rarity) : Palette.Bronze);
                var pic = new Rect(r.x - r.width * 0.03f, r.y - r.height * 0.03f, r.width * 1.06f, r.height * 1.06f);
                if (g != null && !flying) GearPicture(pic, g, 0.6f);
                else if (g == null)
                {
                    var was = GUI.color; GUI.color = new Color(0.42f, 0.4f, 0.5f, 0.5f * was.a); Icons.Painted(pic, GearIcon(slot, GearSet.Vigor)); GUI.color = was;   // the empty setting keeps a shadow of what belongs there
                }
                if (g != null && _gearFly.uid == g.uid)   // it has just landed
                {
                    float k = (t - _gearFly.t0 - GearFlySecs) / GearFlashSecs;
                    if (k >= 0 && k < 1) Motion.Shine(r.center, r.width * (1.6f + 1.2f * k), t, Color.Lerp(Color.white, Palette.GearRarity(g.rarity), k), 1.6f * (1 - k));
                }
            }
            if (GearBetter(h, slot))
            {
                var b = new Rect(r.xMax - 19, r.y - 3, 22, 22);
                Ui.Dot(b, Palette.Hex("#123d22"), Palette.Good); Icons.Draw(new Rect(b.x + 4, b.y + 4, 14, 14), Icon.Climb, Palette.Good);
            }
            Ui.TextOnArt(new Rect(r.x - 6, r.yMax + 1, r.width + 12, MenuLayout.GearLabelH - 1), g == null ? slot.ToString() : $"{slot} {Ui.ColorTag("+" + g.level, Palette.Gold)}", 12, on ? Palette.Gold : g == null ? Palette.Dim : Palette.Text, FontStyle.Bold);
            return Ui.Button(new Rect(r.x, r.y, r.width, r.height + MenuLayout.GearLabelH), "", Ui.Kind.Ghost);
        }

        void PickSlot(Slot slot) { _slot = slot; _gearOrder = null; _gearPick = 0; _scroll = Vector2.zero; Sound.I?.Play(UiAudio.Tap); }

        void DrawGearWide(Rect area, HeroSave h, List<GearSave> list)
        {
            _heroClose = false;   // the pieces stand round the whole hero
            float tap = Mathf.Max(44, Ui.Tap);
            var L = MenuLayout.Gear(Ui.ToBox(area), tap); var def = Hero(h.id);
            var worn = G.GearByUid(h.GetGear(_slot));
            // What the page opens on: the best piece nobody wears if it beats the worn one, else the worn one.
            var pick = list.FirstOrDefault(g => g.uid == _gearPick);
            if (pick == null)
            {
                var free = list.FirstOrDefault(g => G.GearOwner(g) == null);
                pick = free != null && (worn == null || Game.GearScore(free) > Game.GearScore(worn) + 0.01) ? free : worn ?? list.FirstOrDefault();
                _gearPick = pick?.uid ?? 0;
            }

            // ---- the hero and what they wear ----
            var hero = Ui.ToRect(L.Hero);
            _heroStage = NdcBox(hero.x, hero.y + 4, hero.xMax, hero.yMax); _heroBox = null;
            if (!_lineupStay) LoadingPlaceholder.DrawStage(hero, _lineup);
            if (Ui.ScreenHeader(Ui.ToRect(L.Header), Loc.F("gear.title", "Gear · {name}", ("name", def.ShortName)))) { GoBack(); return; }
            int si = 0;
            foreach (Slot slot in System.Enum.GetValues(typeof(Slot)))
                if (GearMedal(Ui.ToRect(L.Slots[si++]), h, slot, slot == _slot) && slot != _slot) { PickSlot(slot); return; }
            string key = $"{h.uid}|{h.level}|{h.stars}|{string.Join(",", System.Enum.GetValues(typeof(Slot)).Cast<Slot>().Select(s => { var g = G.GearByUid(h.GetGear(s)); return g == null ? "-" : g.uid + "+" + g.level; }))}|{_slot}|{pick?.uid}+{pick?.level}";
            if (_gearPower.key != key) _gearPower = (key, G.Power(h), pick == null ? G.Power(h) : G.PowerWith(h, _slot, pick.uid));
            int gain = _gearPower.then - _gearPower.now;
            Ui.TextOnArt(Ui.ToRect(L.Line), Loc.F("gear.power", "Power {n}", ("n", Ui.ColorTag(Ui.Fmt(_gearPower.now), Palette.Gold))) + $"{(gain == 0 ? "" : " " + Ui.ColorTag((gain > 0 ? "+" : "-") + Ui.Fmt(Mathf.Abs(gain)), gain > 0 ? Palette.Good : Palette.Bad))}", 14, Palette.Text, FontStyle.Bold);
            using (Ui.SameFace(tap, (Loc.T("gear.auto", "Auto-equip"), L.Best.W, 13, Ui.Kind.Secondary), (Loc.T("sell.junk", "Sell Worn and Fine"), L.Junk.W, 13, Ui.Kind.Secondary)))
            {
                if (Ui.Button(Ui.ToRect(L.Best), Loc.T("gear.auto", "Auto-equip"), Ui.Kind.Secondary, 13)) { G.AutoEquip(h); Save(); _gearPick = 0; Toast(Loc.T("gear.auto.done", "Best available gear equipped")); }
                if (Ui.Button(Ui.ToRect(L.Junk), Loc.T("sell.junk", "Sell Worn and Fine"), Ui.Kind.Secondary, 13)) AskSellJunk();
            }

            // ---- the piece looked at ----
            Ui.SlimCards = true; Ui.Card(Ui.ToRect(L.Panel)); Ui.SlimCards = false;
            var bag = Ui.ToRect(L.Bag);
            if (pick == null)
            {
                var dark = Ui.ToRect(L.Picture); var was = GUI.color; GUI.color = new Color(0.42f, 0.4f, 0.5f, 0.6f); Icons.Painted(dark, GearIcon(_slot, GearSet.Vigor)); GUI.color = was;
                Ui.Text(Ui.ToRect(L.Name), _slot.ToString(), 16, Palette.Text, FontStyle.Bold);
                Ui.Text(Ui.ToRect(L.Text), Loc.T("gear.none", "Nothing for this slot yet. Clear campaign stages to find gear."), 13, Palette.Text, FontStyle.Normal, TextAnchor.UpperLeft, true);
                return;
            }
            GearDetail(L, h, pick, worn, tap);

            // ---- the bag ----
            var line = GUI.color; GUI.color = new Color(0.85f, 0.68f, 0.36f, 0.55f); Motion.Beam(new Rect(bag.x, bag.y - 6, bag.width, 1.5f)); GUI.color = line;
            float content = MenuLayout.GearTile(bag.width, list.Count - 1).YMax + 10;
            _scroll = Scroller.Begin(bag, _scroll, content);
            for (int i = 0; i < list.Count; i++)
            {
                var b = MenuLayout.GearTile(bag.width, i);
                if (b.YMax < _scroll.y - 4 || b.Y > _scroll.y + bag.height + 4) continue;
                if (GearTile(new Rect(b.X, b.Y + 2, b.W, b.H), list[i], h, list[i] == pick)) { _gearPick = list[i].uid; Sound.I?.Play(UiAudio.Tap); }
            }
            Scroller.End();
            if (content > bag.height + 1) ScrollFade(bag, _scroll.y, content);
            DrawGearFly(L);
        }

        bool GearTile(Rect r, GearSave g, HeroSave h, bool on)
        {
            var rar = Palette.GearRarity(g.rarity); var owner = G.GearOwner(g);
            Ui.Round(r, GearDark, on ? Palette.Gold : Color.Lerp(rar, GearDark, 0.35f), 9);
            if (Event.current.type == EventType.Repaint)
            {
                if (on) Motion.Ring(r, Palette.Gold, Access.ReduceMotion ? 0.8f : 0.65f + 0.3f * Mathf.Sin(Motion.Now * 3), 9);
                float p = r.width * 0.04f; GearPicture(new Rect(r.x + p, r.y + p, r.width - 2 * p, r.height - 2 * p), g, on ? 0.75f : 0.5f);
            }
            if (g.level > 0) Ui.TextOnArt(new Rect(r.xMax - 30, r.yMax - 18, 28, 16), "+" + g.level, 12, Palette.Gold, FontStyle.Bold);
            if (owner != null) Portraits.Thumb(new Rect(r.x + 3, r.yMax - 23, 20, 20), owner.id, owner == h ? Palette.Good : Palette.Bronze);
            if (g.locked) Icons.Draw(new Rect(r.x + 4, r.y + 4, 13, 13), Icon.Lock, Palette.Gold);
            return Ui.Button(r, "", Ui.Kind.Ghost);
        }

        void GearDetail(MenuLayout.GearRects L, HeroSave h, GearSave g, GearSave worn, float tap)
        {
            var pic = Ui.ToRect(L.Picture); var rar = Palette.GearRarity(g.rarity); var owner = G.GearOwner(g); float t = Motion.Now;
            if (g.rarity >= 3) Motion.Shine(pic.center, pic.width * 1.25f, t, rar, 0.18f * (g.rarity - 1));
            float up = (t - _gearUpT0) / 0.6f, lift = Access.ReduceMotion ? 0 : Mathf.Sin(t * 1.4f) * 1.6f;
            GearPicture(new Rect(pic.x, pic.y + lift, pic.width, pic.height), g, 0.75f);
            if (up >= 0 && up < 1) Motion.Shine(pic.center, pic.width * (1 + 0.6f * up), t, Color.Lerp(Color.white, Palette.Gold, up), 1.5f * (1 - up));

            Ui.Text(Ui.ToRect(L.Name), $"{Ui.ColorTag($"{GearRarityNames[g.rarity]} {g.Set} {g.Slot}", rar)} {Ui.ColorTag("+" + g.level, Palette.Gold)}", 16, Palette.Text, FontStyle.Bold);
            var x = Ui.ToRect(L.Text); int main = Game.GearMainValue(g), was = worn == null ? 0 : Game.GearMainValue(worn), diff = main - was;
            Ui.Text(new Rect(x.x, x.y, x.width, 22), $"{SlotMainStat(g.Slot).ToString().ToUpperInvariant()} +{main}{(g == worn || diff == 0 ? "" : "  " + Ui.ColorTag((diff > 0 ? "+" : "-") + Mathf.Abs(diff), diff > 0 ? Palette.Good : Palette.Bad))}", 17, Palette.Text, FontStyle.Bold);
            string subs = string.Join(" · ", g.subs.Select(s => SkillText.StatName((Stat)s.stat, s.val)));
            int have = System.Enum.GetValues(typeof(Slot)).Cast<Slot>().Count(s => s == g.Slot || G.GearByUid(h.GetGear(s))?.Set == g.Set);
            float half = x.height - 24 - 18;
            Ui.Text(new Rect(x.x, x.y + 24, x.width, half), subs.Length > 0 ? subs : Loc.T("gear.nosubs", "No bonus stats"), 12, Palette.Hex("#c9bda6"), FontStyle.Normal, TextAnchor.UpperLeft, true);
            Ui.Text(new Rect(x.x, x.yMax - 18, x.width, 17), Loc.F("gear.set", "{set} set {n}/2: {bonus}", ("set", g.Set.ToString()), ("n", Mathf.Min(have, 2)), ("bonus", SetBonus(g.Set).desc)) + (owner != null && owner != h ? " · " + Loc.F("gear.owner", "On {name}", ("name", Hero(owner.id).ShortName)) : ""), 12, have >= 2 ? Palette.Good : Palette.Dim, FontStyle.Bold);

            Rect equip = Ui.ToRect(L.Buttons[0]), upR = Ui.ToRect(L.Buttons[1]), lockR = Ui.ToRect(L.Buttons[2]), sell = Ui.ToRect(L.Buttons[3]);
            if (owner == h) { if (Ui.Button(equip, Loc.T("gear.off", "Unequip"), Ui.Kind.Secondary, 14)) { h.SetGear(g.Slot, 0); Save(); } }
            else if (Ui.Button(equip, Loc.T("gear.on", "Equip"), owner == null ? Ui.Kind.Primary : Ui.Kind.Secondary, 15))   // taking it off someone else is never the lit way on
                PutOn(h, g, pic);
            int cost = Game.GearUpgradeCost(g);
            if (g.level >= GearMaxLevel) Ui.StatePlate(upR, Loc.T("gear.top", "Top level"), true, 13);
            else if (Ui.Button(upR, Loc.F("gear.up", "Up · {n}", ("n", Ui.Fmt(cost))), Ui.Kind.Secondary, 13, G.S.gold >= cost) && G.UpgradeGear(g)) { Save(); _gearUpT0 = Motion.Now; Sound.I?.Play(UiAudio.LevelUp, 0.8f); }
            if (Ui.Button(lockR, g.locked ? Loc.T("gear.locked", "Locked") : Loc.T("gear.lock", "Lock"), g.locked ? Ui.Kind.ChipOn : Ui.Kind.Chip, 12)) { g.locked = !g.locked; Save(); }
            if (owner == null && !g.locked && Ui.Button(sell, Loc.T("gear.sell", "Sell"), Ui.Kind.Danger, 12)) AskSellPiece(g);
        }

        void PutOn(HeroSave h, GearSave g, Rect from)
        {
            G.Equip(h, g); Save(); Sound.I?.Play(UiAudio.RankUp, 0.6f);
            _gearFly = (g.uid, from, Access.ReduceMotion ? Motion.Now - GearFlySecs : Motion.Now);
        }

        // The equipped piece leaves the panel, crosses to its slot and lands there (GearMedal flares).
        void DrawGearFly(MenuLayout.GearRects L)
        {
            float k = (Motion.Now - _gearFly.t0) / GearFlySecs; var g = k >= 0 && k < 1 ? G.GearByUid(_gearFly.uid) : null;
            if (g == null || Event.current.type != EventType.Repaint) return;
            float e = UiMotion.Smooth(k); var to = Ui.ToRect(L.Slots[(int)g.Slot]); var c = Vector2.Lerp(_gearFly.from.center, to.center, e); c.y -= Mathf.Sin(k * Mathf.PI) * 46;
            float s = Mathf.Lerp(_gearFly.from.width, to.width * 1.06f, e) * (1 + 0.25f * Mathf.Sin(k * Mathf.PI));
            Motion.Shine(c, s * 1.5f, Motion.Now, Palette.GearRarity(g.rarity), 0.9f);
            GearPicture(new Rect(c.x - s / 2, c.y - s / 2, s, s), g, 0.6f);
        }

        void AskSellJunk()
        {
            var junk = G.JunkGear();
            if (junk.Count == 0) Toast(Loc.T("sell.none", "No spare Worn or Fine gear to sell"));
            else AskSell(Loc.P("sell.count", junk.Count, "Sell {n} piece?", "Sell {n} pieces?"), Loc.T("sell.junk.what", "All Worn and Fine gear that no hero wears, for every slot. Locked gear is kept."), junk.Sum(Game.GearSellValue), () => G.SellJunk());
        }
        void AskSellPiece(GearSave g)
        {
            int v = Game.GearSellValue(g);
            if (Game.AskBeforeSelling(g)) AskSell(Loc.T("sell.one", "Sell this piece?"), $"{GearRarityNames[g.rarity]} {g.Set} {g.Slot} +{g.level}", v, () => G.SellGear(g));
            else { G.SellGear(g); Save(); Toast(SoldText(v)); }
        }
    }
}
