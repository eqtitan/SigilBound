// The battle line-up, its camera and the slim bars (owner-approved mockup round 6, built 2026-12-03; Core/BattleLine.cs).
//   - both teams in one diagonal row each, seen from the allies' left flank (BattleLine.Slots); portrait looks straight
//     across the lane; Titan fights keep the shipped Titan camera, the team a little closer and the camera backed off;
//   - the camera fitted to the line-up (BattleLine.View), then backed off a little at a time while a real model (a raised
//     weapon, wide wings) still touches the screen's sides or top (BattleLine.PullStep, at most MaxPull);
//   - one slim bar above each head (Core UnitBar): level badge, HP over the turn meter, up to three status icons with the
//     shield chip (and an enemy's intent) at the right end; a boss gets a gold crown plate with its name and a BOSS badge;
//     bars never sit on a body or on another bar (UnitBar.Resolve), and the rules are measured every repaint
//     (LayoutRules: the battle layout tour logs them as SBLAYOUT and the smoke check fails the build on a broken one);
//   - the soft ring under the unit whose turn it is is the only turn cue (no turn strip, no element discs, no rune disc).
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;
using static Sigilbound.Core.GameData;

namespace Sigilbound.Client
{
    public sealed partial class BattleController
    {
        // ---------- line-up and camera ----------
        // Casters, archers and supports stand on the line; tanks and melee step toward the lane.
        static bool Ranged(Unit u) =>
            u != null && !u.Titan && (Looks.IsCaster(u.Template.Id) || Impact.FamilyOf(u.Template.Id) == WeaponFamily.Bow || u.Template.Role == Role.Support);
        static LineUnit LineOf(Unit u) => new LineUnit(Ranged(u), u.Boss, UnitWidth(u));
        static List<LineUnit> LineOf(List<Unit> units)
        {
            var l = new List<LineUnit>(units.Count);
            foreach (var u in units) if (!u.Titan) l.Add(LineOf(u));
            return l;
        }

        float _pull;            // metres the camera has backed off for a real model at the edge (the target)
        // The camera eases to _pull over about PullEaseSeconds instead of hopping (stage 16 QA: 0.96 to 1.32 m in one frame on
        // 20:9 portrait). The edge check measures at the target (_pullAtTarget) so the gate still sees the corrected view.
        float _pullShown, _pullSpeed; bool _pullAtTarget;
        public const float PullEaseSeconds = 0.3f;
        float _lineAspect;      // the aspect the view was worked out for
        CamView _lineView;
        // The battle's camera for this aspect (Arena.FrameBattle asks for it, and again when the screen turns).
        (Vector3 eye, Vector3 target, float fov) LineView(float aspect)
        {
            if (_b == null) return (Vector3.zero, Vector3.forward, 30f);
            if (Mathf.Abs(aspect - _lineAspect) > 0.01f || _lineView.Fov <= 0)
            {
                _lineAspect = aspect; _pull = 0; _pullShown = 0;
                if (IsTitan)
                {
                    var widths = new List<double>(_b.Allies.Count); foreach (var u in _b.Allies) widths.Add(UnitWidth(u));
                    var (tv, pulled) = BattleLine.TitanView(CamKey, aspect, widths, _maxWidth);
                    _lineView = tv;
                    Debug.Log($"SBLAYOUT titan view: shipped {CamKey}, backed off {pulled:0.00} m (squeeze {BattleLine.TitanSqueeze})");
                }
                else
                {
                    var waves = new List<IList<LineUnit>>();
                    foreach (var w in _b.Waves) waves.Add(LineOf(w));
                    _lineView = BattleLine.View(LineOf(_b.Allies), waves, aspect);
                }
            }
            var v = BattleLine.Pulled(_lineView, _pullAtTarget ? _pull : _pullShown);
            return (Arena.ToUnity(v.Eye), Arena.ToUnity(v.Target), (float)v.Fov);
        }

        // Where a side's units stand, and the yaw they idle at.
        void SpawnLine(List<Unit> units, bool ally)
        {
            var widths = new List<double>(units.Count); foreach (var u in units) widths.Add(UnitWidth(u));
            var line = new List<LineUnit>(units.Count); foreach (var u in units) line.Add(LineOf(u));
            var slots = IsTitan ? null : BattleLine.Slots(line, ally, BattleLine.Centre, App.Arena.Cam.aspect < 1);   // portrait: two staggered ranks
            for (int i = 0; i < units.Count; i++)
            {
                var u = units[i];
                float scale = u.Titan ? (float)TitanSpec.Current.ViewScale : u.Boss ? (float)BattleLayout.BossScale(u.Template.Id) : 1f;
                Vector3 pos; float yaw;
                if (IsTitan)
                {
                    pos = u.Titan ? Arena.ToUnity(BattleLayout.TitanSlot()) : Arena.ToUnity(BattleLine.TitanAlly(i, widths, _maxWidth));
                    yaw = Arena.FacingYaw(pos);   // the shipped facing
                }
                else { pos = Arena.ToUnity(slots[i].pos); yaw = (float)slots[i].yaw; }
                _views[u] = CharacterView.Create(u, pos, yaw, scale, G.GearLookOf(u));
                if (_views[u] != null) _views[u].InBattle = true;   // stand-ins shown in battle are counted (L427)
            }
        }

        // How tall a unit stands (feet to the top of its head), for its bar and number anchor.
        float UnitHeight(Unit u, CharacterView v)
        {
            if (u.Titan) return TitanHeight(v) * 1.12f;
            float s = u.Boss ? (float)BattleLayout.BossScale(u.Template.Id) : 1f;
            // Frame 1 (main build 2029: barFromOwner 11.5% on matrix-battle-10-6-start's opening frame, 2.9% later): until a
            // model has been posed for PoseFrames frames its head marker and bounds are not trusted; the bar is seeded from the
            // rest-pose head (2.0 m x scale), so the opening layout is the same every run.
            if (v == null || !Posed(v)) return 2.0f * s;
            return v.HeadTop ? Mathf.Max(1f, v.HeadTop.position.y - v.transform.position.y + 0.1f * s) : 2.0f * s;
        }
        const int PoseFrames = 2;
        readonly Dictionary<CharacterView, int> _posedFrom = new Dictionary<CharacterView, int>();
        bool Posed(CharacterView v)
        {
            if (v.AwaitingModel || v.Model == null) { _posedFrom.Remove(v); return false; }
            if (!_posedFrom.TryGetValue(v, out int f)) _posedFrom[v] = f = Time.frameCount;
            return Time.frameCount - f >= PoseFrames;
        }

        // Numbers start on the hit unit's upper body and rise from there, under its bar (never from the bar). The Titan's
        // start on its upper body from its head bone (it moves in its cinematics).
        Vector3 LineNumberAnchor(Unit u, CharacterView v)
        {
            if (u != null && u.Titan)
            {
                TitanTagPoint(v);
                if (_titanHead != null) return _titanHead.position + Vector3.down * (TitanHeight(v) * 0.3f);
                return v.transform.position + Vector3.up * (UnitHeight(u, v) * 0.5f);
            }
            return v.transform.position + Vector3.up * (UnitHeight(u, v) * 0.42f);
        }

        // ---------- staged frames for the battle layout tour (ShotsMode -sbShotsLayout) ----------
        public bool InCinematic => _cinema;
        // An area hit on the foes: a WEAK number, a status word and a RESIST number on an ally at once, through the same
        // Vfx.Number path and anchors a real hit uses.
        public void StageNumbers()
        {
            if (Vfx.I == null) return;
            int fi = 0, ai = 0;
            foreach (var kv in _views)
            {
                if (!kv.Key.Alive || kv.Value == null) continue;
                if (!kv.Key.Ally)
                {
                    if (fi == 0) Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), "1,284", new Color(1f, 0.55f, 0.3f), 1f, "WEAK!", new Color(1f, 0.62f, 0.25f));
                    else if (fi == 1) Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), "Turn Meter -15%", new Color(0.8f, 0.9f, 1f), WordSize);
                    else Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), Ui.Fmt(900 + 97 * fi), new Color(1f, 0.85f, 0.6f));
                    fi++;
                }
                else if (ai++ == 1) Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), "642", new Color(0.7f, 0.7f, 0.8f), 1f, "RESIST", new Color(0.78f, 0.82f, 0.95f));
            }
        }
        // Battle scenes review effects (layout tour fx-*-staged shots): each effect at a fixed moment, through the real code.
        // A busy moment (E6): crits with WEAK and plain hits on four allies at once, front row and back, so numbers meet bodies.
        public void StageBusyHits()
        {
            if (Vfx.I == null) return;
            int i = 0;
            foreach (var kv in _views)
            {
                if (!kv.Key.Ally || !kv.Key.Alive || kv.Value == null) continue;
                if (i % 2 == 0) Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), "CRIT " + Ui.Fmt(1410 + 113 * i), new Color(1f, 0.85f, 0.2f), 1.3f, "WEAK!", new Color(1f, 0.62f, 0.25f));
                else Vfx.I.Number(NumberAnchor(kv.Key, kv.Value), Ui.Fmt(973 + 41 * i), Color.white);
                if (++i >= 4) break;
            }
        }
        // A heavy hit on the Titan (E5): the stagger it gets at most once a turn and its hit shake, through the real view code.
        // Returns "ok", or why nothing could move (busy, away from home, no Titan), for the SBFX line.
        // The Titan's chest relative to its feet (the stagger's recoil, measured for the peak frame; round 10), or false.
        public bool TitanChestOffset(out Vector3 off)
        {
            off = Vector3.zero;
            foreach (var kv in _views)
            {
                if (!kv.Key.Titan || kv.Value == null) continue;
                var body = TitanBody.Of(kv.Value); if (body == null || body.Chest == null) return false;
                off = body.Chest.position - kv.Value.transform.position; return true;
            }
            return false;
        }
        // Round 10: a hero's skill landing on the Titan as a real one does (its hit, its signature, and for an ultimate the
        // scenery's answer, ArenaEvents.RaiseShock: the storm bolt on a storm arena). Main's bolt frame came from Abyssal Spear.
        public bool StageSkillOnTitan(string heroId, int idx)
        {
            var fx = SkillFx.I; var h = GameData.Hero(heroId);
            if (fx == null || h == null || idx < 0 || idx >= h.Skills.Length) return false;
            foreach (var kv in _views)
            {
                if (!kv.Key.Titan || !kv.Key.Alive || kv.Value == null) continue;
                var body = TitanBody.Of(kv.Value); var at = body != null ? body.ChestPoint(kv.Value) : kv.Value.Center;
                fx.Impact(at, SkillFx.LookOf(heroId, h.Element), false); fx.Signature(at, SkillFx.LookOf(heroId, h.Element), HeroSignatures.Of(heroId, h.Element), idx == 2 ? 1.0f : 0.9f);
                if (idx == 2) ArenaEvents.RaiseShock(kv.Value.transform.position, 1f, false);
                return true;
            }
            return false;
        }
        // Review videos (ShotsMode.Video.cs titan:beat=crit): a hero's critical blow on the Titan through the real hit path's
        // pieces (BattleController's hit: weapon x plate, impact and signature, the heavy stagger when it is free, the crit
        // flash, the arena's answer, the "CRIT" number, the shake). Returns "ok" or why not (busy, dead, no titan).
        public string StageTitanCrit(string heroId)
        {
            var h = GameData.Hero(heroId);
            foreach (var kv in _views)
            {
                if (!kv.Key.Titan || kv.Value == null) continue;
                if (!kv.Key.Alive) return "dead";
                var v = kv.Value;
                if (v.Busy) return "busy";
                var body = TitanBody.Of(v); var at = body != null ? body.ChestPoint(v) : v.Center;
                var el = h != null ? SkillFx.LookOf(heroId, h.Element) : _lastEl; var fam = Impact.FamilyOf(heroId);
                Sound.I?.Hit(fam, true, Sound.ArmourOf(kv.Key), Sound.PanOf(at), 0.8f);
                if (SkillFx.I != null) { SkillFx.I.Impact(at, el, true); if (h != null) SkillFx.I.Signature(at, el, HeroSignatures.Of(heroId, el), 0.9f); }
                v.Hit(true);
                SkillFx.I?.CritFlash(el);
                ArenaEvents.RaiseHit(v.transform.position, 0.05f, true, false);
                Vfx.I.Number(NumberAnchor(kv.Key, v), "CRIT " + Ui.Fmt(48210), new Color(1f, 0.85f, 0.2f), 1.3f, null, new Color(0.78f, 0.82f, 0.95f));
                Vfx.I.Shake();
                return "ok";
            }
            return "no titan";
        }
        // Review videos only (ShotsMode.Video.cs fx:skill=): no leftover banner from the last real cast before a staged one.
        public void ClearStageBanner() => _banner = "";
        // Where a bolt answering the Titan fight lands (titan-bolt-read; ArenaReactor.StrikeSpot): the Titan's shoulder on the
        // side of the living team's middle gap (Core BattleFx.TitanBoltSpot), from its live position. null outside a Titan fight.
        public Vector3? TitanBoltSpot()
        {
            if (!InProgress || !IsTitan) return null;
            var xs = new List<double>();
            foreach (var kv in _views)
                if (!kv.Key.Titan && kv.Key.Ally && kv.Key.Alive && kv.Value != null) xs.Add(kv.Value.transform.position.x);
            var tv = TitanView; var t = tv != null ? tv.transform.position : Vector3.zero;
            var s = BattleFx.TitanBoltSpot(tv != null ? new V3(t.x, 0, t.z) : BattleLayout.TitanSlot(), xs);
            return new Vector3((float)s.X, (float)s.Y, (float)s.Z);
        }
        public string StageTitanStagger()
        {
            foreach (var kv in _views)
            {
                if (!kv.Key.Titan || kv.Value == null) continue;
                if (!kv.Key.Alive) return "dead";
                if (kv.Value.Busy) return "busy";
                kv.Value.Hit(true);
                return "ok";
            }
            return "no titan";
        }
        // A foe caster's ultimate on the team (E2): the area flood and its shockwave, centred as the real one (x 0.3).
        public Vector3 LastAreaAt { get; private set; }
        // Every living unit's feet on the ground (the shots tour's floor check round each unit).
        // Effects round 8: one named foe skill landing on the team as a real cast shows it (the smoke tour's staged skill shots,
        // so a fix is proven on the skill that showed the fault, not on whatever the random battle cast): the area flood and shock
        // for an ultimate on all, then the hit and the caster's signature on each target (the first ally for a single target).
        // el: the element the foe casts in (half of a stage's foes take the chapter's element, Game.ChapterElement), else its own.
        // sound (review videos only, ShotsMode.Video.cs fx:skill=): the skill's banner and the cues the battle plays for that cast
        // too (the caster's swing or cast, an ultimate's signature, each hit's weapon x armour, a heal), so the video's cue log has them; the
        // smoke tour's frozen shots pass false and stay silent as before.
        public bool StageSkill(string heroId, int idx, Element? el = null, bool sound = false)
        {
            var fx = SkillFx.I; var h = GameData.Hero(heroId);
            if (fx == null || h == null || idx < 0 || idx >= h.Skills.Length) return false;
            var sk = h.Skills[idx]; var E = SkillFx.LookOf(heroId, el ?? h.Element); var motif = HeroSignatures.Of(heroId, E);
            var targets = new List<CharacterView>(); var units = new List<Unit>();
            foreach (var kv in _views) if (kv.Key.Ally && kv.Key.Alive && kv.Value != null) { targets.Add(kv.Value); units.Add(kv.Key); }
            if (targets.Count == 0) return false;
            bool all = sk.Target == Target.AllEnemies || sk.Target == Target.AllAllies, support = sk.Mult <= 0;
            if (!all) { targets.RemoveRange(1, targets.Count - 1); units.RemoveRange(1, units.Count - 1); }
            Vector3 sum = Vector3.zero; foreach (var v in targets) sum += v.transform.position;
            var c = sum / targets.Count; if (all) c.x *= 0.3f; c.y = 0; LastAreaAt = c;
            var fam = Impact.FamilyOf(heroId);
            if (sound)
            {
                _banner = sk.Name;   // the cast's own banner, as a real cast sets it (never the last real cast's)
                float cpan = Sound.PanOf(c);
                if (E != SkillFx.Blow && (support || fam == WeaponFamily.Caster || fam == WeaponFamily.Support)) Sound.I?.Cast(E, 0.6f, cpan); else Sound.I?.Swing(fam, 0.6f, cpan);
                if (idx == 2) Sound.I?.Ult(E, cpan, heroId, false, 0f);
            }
            if (E == SkillFx.Blow) { if (!support && idx == 2) fx.GroundSlam(c, true); }
            else if (idx == 2 && all && !support) { fx.Aoe(c, 1.9f, E); fx.Shockwave(c, E, 2.6f, E != Element.Shadow); }
            // L412: support skills lay their heal pool and one buff ring per status, as the battle does (deduped per unit);
            // multi-hit skills land every hit MultiHitGap apart with crits on alternate hits (Thousand Winds), as the battle does.
            if (support)
            {
                bool heals = false; foreach (var f in sk.Fx ?? System.Array.Empty<FxDef>()) if (f.Type == FxType.Heal) heals = true;
                foreach (var v in targets)
                {
                    var feet = v.transform.position;
                    if (heals) { fx.Heal(feet); if (sound) Sound.I?.PlayAt("heal", v.Center, 0.5f); }
                    foreach (var f in sk.Fx ?? System.Array.Empty<FxDef>()) if (f.Type != FxType.Heal) fx.Buff(feet, FxDef.IsBuff(f.Type));
                }
                return true;
            }
            for (int ti = 0; ti < targets.Count; ti++)
            {
                var tv = targets[ti]; var armour = Sound.ArmourOf(units[ti]);
                for (int hit = 0; hit < Mathf.Max(1, sk.Hits); hit++)
                {
                    bool crit = sk.Hits > 1 && hit % 2 == 0;
                    if (hit == 0) { fx.Impact(tv.Center, E, crit); fx.Signature(tv.Center, E, motif, idx == 2 ? 1.0f : 0.9f); if (sound) Sound.I?.Hit(fam, crit, armour, Sound.PanOf(tv.Center)); }
                    else StartCoroutine(Later(hit * (float)Impact.MultiHitGap, () => { if (tv == null) return; fx.Impact(tv.Center, E, crit); if (sound) Sound.I?.Hit(fam, crit, armour, Sound.PanOf(tv.Center)); }));
                }
            }
            return true;
        }
        // Any unit's model still loading (the shots tour waits for none, round 8).
        public bool ModelsPending()
        {
            foreach (var kv in _views) if (kv.Key.Alive && kv.Value != null && kv.Value.AwaitingModel) return true;
            return false;
        }
        public List<Vector3> FeetPoints()
        {
            var l = new List<Vector3>();
            foreach (var kv in _views) if (kv.Key.Alive && kv.Value != null && !kv.Key.Titan) { var p = kv.Value.transform.position; p.y = 0; l.Add(p); }
            return l;
        }
        public void StageAreaCentre(out Vector3 at)
        {
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var kv in _views) if (kv.Key.Ally && kv.Key.Alive && kv.Value != null) { sum += kv.Value.transform.position; n++; }
            at = n > 0 ? sum / n : Vector3.zero; at.x *= 0.3f;
        }   // the staged area's centre (the shots tour samples the floor there)
        public bool StageArea(Element el)
        {
            var fx = SkillFx.I; if (fx == null) return false;
            Vector3 sum = Vector3.zero; int n = 0;
            foreach (var kv in _views) if (kv.Key.Ally && kv.Key.Alive && kv.Value != null) { sum += kv.Value.transform.position; n++; }
            if (n == 0) return false;
            var c = sum / n; c.x *= 0.3f; LastAreaAt = c;
            fx.Aoe(c, 1.9f, el); fx.Shockwave(c, el, 2.6f, el != Element.Shadow);
            return true;
        }
        // A team heal: a heal number at 65% and "Turn Meter +25%" on every living ally (the word merges into one line).
        public void StageHeals()
        {
            if (Vfx.I == null) return;
            int i = 0;
            var allies = new List<(Unit u, CharacterView v)>();
            foreach (var kv in _views) if (kv.Key.Ally && kv.Key.Alive && kv.Value != null) allies.Add((kv.Key, kv.Value));
            foreach (var (u, v) in allies)
            {
                Vfx.I.Number(NumberAnchor(u, v), "+" + Ui.Fmt(1200 + 137 * i++), new Color(0.45f, 1f, 0.5f), (float)NumberLayout.HealSize);
                Vfx.I.Number(NumberAnchor(u, v), "Turn Meter +25%", new Color(0.8f, 0.9f, 1f), WordSize);
            }
        }

        // ---------- the slim bars ----------
        public LayoutReport Layout { get; private set; }   // measured on the last repaint (the SBLAYOUT line)
        public float Pulled => _pull;
        public int LayoutFrame { get; private set; }   // the frame Layout was last measured (only while the HUD is drawn)
        public bool LayoutSettled { get; private set; }     // every model loaded and standing at its spot
        public static bool MeasureEveryFrame;               // the battle layout tour: renderer bounds on every repaint
        readonly List<(Unit u, CharacterView v)> _barUnits = new List<(Unit, CharacterView)>();
        readonly List<PlateBox> _bodies = new List<PlateBox>(), _bars = new List<PlateBox>();
        readonly List<bool> _moving = new List<bool>();
        readonly List<bool> _bigBar = new List<bool>();
        readonly List<float> _headY = new List<float>(), _headX = new List<float>();
        readonly Dictionary<CharacterView, Renderer[]> _rends = new Dictionary<CharacterView, Renderer[]>();
        bool BarBlocks(int bar, int body) => !(_barUnits[body].u.Titan && !_barUnits[bar].u.Titan);   // the Titan behind the team is no obstacle for hero bars
        System.Func<int, int, bool> _barBlocks, _ruleBlocks;
        readonly List<bool> _home = new List<bool>();
        readonly List<PlateBox> _stillBars = new List<PlateBox>();
        float _edgeAt;

        static PlateBox ScreenBox(Camera cam, Vector3 a, Vector3 b, Vector3 c, Vector3 d, out bool behind)
        {
            float s = Ui.Scale, minx = float.MaxValue, maxx = float.MinValue, miny = float.MaxValue, maxy = float.MinValue; behind = false;
            for (int k = 0; k < 4; k++)
            {
                var p = k == 0 ? a : k == 1 ? b : k == 2 ? c : d;
                var q = cam.WorldToScreenPoint(p); if (q.z < 0.1f) { behind = true; continue; }
                float gx = q.x / s - Ui.Offset, gy = (Screen.height - q.y) / s;
                if (gx < minx) minx = gx; if (gx > maxx) maxx = gx; if (gy < miny) miny = gy; if (gy > maxy) maxy = gy;
            }
            return new PlateBox(minx, miny, maxx - minx, maxy - miny);
        }

        // The unit's real extent on screen: up to the model's renderer tops (a raised weapon), down to its feet.
        PlateBox Extent(Unit u, CharacterView v, Camera cam, Vector3 side)
        {
            float hw = (IsTitan ? 0.65f : 0.45f) * (float)Creatures.LineupWidth(u.Template.Id) * (u.Boss ? (float)BattleLayout.BossWidth : 1f);
            var feet = v.transform.position; float top = feet.y + UnitHeight(u, v);
            if (v.Model != null)
            {
                if (!_rends.TryGetValue(v, out var rs) || rs == null || (rs.Length == 0 && v.Hero != null)) _rends[v] = rs = v.Model.GetComponentsInChildren<Renderer>();
                float cap = feet.y + 3.2f * (u.Boss ? 1.35f : 1f);
                foreach (var r in rs)
                    if (r != null && r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)) top = Mathf.Max(top, Mathf.Min(r.bounds.max.y, cap));
            }
            var t = new Vector3(feet.x, top, feet.z);
            var box = ScreenBox(cam, feet - side * hw, feet + side * hw, t - side * hw, t + side * hw, out _);
            // The real model, not a standard box (stage 15 QA S3-1: the front-right ally's hem and turn ring ran off the bottom
            // in every landscape shape while atEdge read 0; build 715: Ulfgar's axe and cape ran off the left). The renderers'
            // bounds, each corner at most Reach x line-up width from the feet across and in depth (a loose skinned AABB or a
            // stray effect must not push the camera back for nothing), widen the box on every side; in landscape the turn
            // ring's footprint (BattleLine.FootDepth toward and away from the camera) counts too.
            float wu = Mathf.Max(1f, (float)Creatures.LineupWidth(u.Template.Id)) * (u.Boss ? (float)BattleLayout.BossWidth : 1f);
            float reach = (float)BattleLine.TitanReach * wu;
            var depth = Vector3.Cross(side, Vector3.up).normalized;
            float x0 = box.X, x1 = box.X + box.W, y0 = box.Y, y1 = box.Y + box.H;
            void Grow(PlateBox g) { x0 = Mathf.Min(x0, g.X); x1 = Mathf.Max(x1, g.X + g.W); y0 = Mathf.Min(y0, g.Y); y1 = Mathf.Max(y1, g.Y + g.H); }
            if (v.Model != null && _rends.TryGetValue(v, out var rr) && rr != null)
            {
                float lo = 0, hi = 0, near = 0, far = 0;
                foreach (var r in rr)
                {
                    if (r == null || !r.enabled || !(r is SkinnedMeshRenderer || r is MeshRenderer)) continue;
                    var b = r.bounds;
                    for (int c = 0; c < 4; c++)
                    {
                        var p = new Vector3((c & 1) == 0 ? b.min.x : b.max.x, feet.y, (c & 2) == 0 ? b.min.z : b.max.z) - feet;
                        float d = Vector3.Dot(p, side), e = Vector3.Dot(p, depth);
                        lo = Mathf.Min(lo, Mathf.Max(-reach, d)); hi = Mathf.Max(hi, Mathf.Min(reach, d));
                        near = Mathf.Min(near, Mathf.Max(-reach, e)); far = Mathf.Max(far, Mathf.Min(reach, e));
                    }
                }
                float mid = (feet.y + top) / 2;
                Grow(ScreenBox(cam, feet + side * lo + Vector3.up * (mid - feet.y), feet + side * hi + Vector3.up * (mid - feet.y), t + side * lo, t + side * hi, out _));
                if (!IsTitan) Grow(ScreenBox(cam, feet + depth * near, feet + depth * far, feet + depth * near, feet + depth * far, out _));
            }
            if (!IsTitan && Ui.Landscape)
            {
                float fd = (float)BattleLine.FootDepth * (u.Boss ? (float)BattleLayout.BossWidth : 1f);
                Grow(ScreenBox(cam, feet - depth * fd, feet + depth * fd, feet - depth * fd, feet + depth * fd, out _));
            }
            return new PlateBox(x0, y0, x1 - x0, y1 - y0);
        }

        // Lays out, measures and draws one bar per living unit. hudBottom: the slim HUD's bottom (bars stay under it).
        void UnitBars(Camera cam, bool manual, List<Unit> targets, float hudBottom)
        {
            _barUnits.Clear(); _bodies.Clear(); _bars.Clear(); _bigBar.Clear(); _headY.Clear(); _headX.Clear();
            _barBlocks ??= BarBlocks;
            float s = Ui.Scale;
            var side = cam.transform.right; side.y = 0; side.Normalize();
            foreach (var kv in _views)
            {
                var u = kv.Key; var v = kv.Value;
                if (v == null) continue;
                v.SetHighlight(manual && targets.Contains(u) ? (u.Ally ? TargetAlly : TargetFoe) : u == _actor ? TurnRing : u.Boss && !u.Ally ? BossGlow : (Color?)null);
                if (!u.Alive) continue;
                var feet = v.transform.position; float h = UnitHeight(u, v);
                float hw = (u.Titan ? 2.0f : 0.42f * (float)Creatures.LineupWidth(u.Template.Id)) * (u.Boss ? (float)BattleLayout.BossWidth : 1f);
                var topW = u.Titan ? TitanTagPoint(v) - Vector3.up * 0.3f : feet + Vector3.up * (h + 0.04f);
                var tp = new Vector3(feet.x, topW.y, feet.z);
                var body = ScreenBox(cam, feet - side * hw, feet + side * hw, tp - side * hw, tp + side * hw, out bool behind);
                if (behind || !BarInShot(body)) continue;
                var head = cam.WorldToScreenPoint(topW);
                float hx = head.x / s - Ui.Offset, hy = (Screen.height - head.y) / s;
                bool boss = u.Boss && !u.Ally;
                _barUnits.Add((u, v)); _bodies.Add(body); _headY.Add(hy); _headX.Add(hx); _bigBar.Add(boss || u.Titan);
                // Portrait: compact bars, and the boss keeps its BOSS badge but not the crown plate above (no room between the
                // packed foe row's bars on a portrait tablet, candidate 3 offline).
                _bars.Add(UnitBar.Above(hx, hy, boss, u.Titan, boss && Ui.Landscape, s, !Ui.Landscape));
            }
            float minX = Mathf.Max(0, Ui.Safe.x) + 4, maxX = Mathf.Min(Ui.W, Ui.Safe.xMax) - 4;
            if (maxX - minX < Ui.W * 0.5f) { minX = 4; maxX = Ui.W - 4; }   // a safe area not read yet (frame 1): the whole width
            // A unit away from its spot (a lunge, a knockback) does not push the standing units' bars aside (proof 50407980811),
            // not even by finding no room for its own bar (proof 50448214375); its own bar follows its live head.
            _moving.Clear();
            for (int i = 0; i < _barUnits.Count; i++) { var mv = _barUnits[i].v; _moving.Add((mv.transform.position - mv.Home).sqrMagnitude >= 0.01f); }
            UnitBar.Resolve(_bars, _bodies, _barBlocks, _bigBar, hudBottom, minX, maxX, _moving);
            if (Event.current.type == EventType.Repaint) Measure(cam, side, hudBottom);
            // The boxes of every bar first, as one draw; the glyphs, numbers and icons go on top.
            if (Event.current.type == EventType.Repaint)
            {
                for (int i = 0; i < _barUnits.Count; i++) DrawBarBoxes(_barUnits[i].u, Ui.ToRect(_bars[i]), manual && targets.Contains(_barUnits[i].u));
                BoxBatch.Flush();
            }
            for (int i = 0; i < _barUnits.Count; i++)
                DrawBar(_barUnits[i].u, _barUnits[i].v, Ui.ToRect(_bars[i]), manual, manual && targets.Contains(_barUnits[i].u), cam);
        }

        static readonly Color ShieldFill = new Color(0.78f, 0.9f, 1f, 0.72f), ShieldEdge = new Color(1f, 1f, 1f, 0.95f);   // the HP-bar shield overlay
        static readonly Color TargetAlly = new Color(0.36f, 0.82f, 0.48f, 0.8f), TargetFoe = new Color(1f, 0.35f, 0.35f, 0.85f);
        static readonly Color BossGlow = new Color(1f, 0.62f, 0.3f, 0.38f);   // a soft warm ground glow under the boss
        static readonly Color TurnRing = new Color(0.72f, 0.9f, 1f, 0.85f);   // soft cool white: not the Light element's yellow

        // On repaint: the layout rules (SBLAYOUT), the camera's pull-back, the bars as obstacles for the numbers.
        void Measure(Camera cam, Vector3 side, float hudBottom)
        {
            var r = new LayoutReport { Units = _barUnits.Count, MinHero = 1, MinAlly = 1, MinFoe = 1, CountHud = true, HudShown = !_cinema, MinHeroLimit = LayoutReport.MinHeroFor(cam.aspect) };
            bool away = _rig.Away;   // the action camera is in: the layout and edge rules are the battle view's
            if (!away) LayoutFrame = Time.frameCount;
            // The rules hold between units standing at their spots: a hero mid-lunge crosses its neighbours' bars for a
            // moment by design (its bar and body are still obstacles for the others' placement).
            _home.Clear(); _stillBars.Clear();
            for (int i = 0; i < _barUnits.Count; i++)
            {
                var hv = _barUnits[i].v; bool home = (hv.transform.position - hv.Home).sqrMagnitude < 0.01f;
                _home.Add(home); if (home) _stillBars.Add(_bars[i]);
            }
            _ruleBlocks ??= (i, j) => BarBlocks(i, j) && _home[i] && _home[j];
            r.BarOnBody = LayoutRules.BarsOnBodies(_bars, _bodies, _ruleBlocks);
            r.BarOnBar = LayoutRules.BarsOnBars(_stillBars);
            // Every bar over its own unit (C3 review, proof run 50338760254): the largest bar-to-head offset of the units at
            // their spots, a rule in landscape (not the Titan's worm view), logged everywhere.
            var (far, fi) = LayoutRules.BarFromOwner(_bars, _headX, Ui.W, i => _home[i] && !_barUnits[i].u.Titan);
            r.BarFromOwner = far; r.CountBarFromOwner = Ui.Landscape && !IsTitan;
            if (fi >= 0 && far > LayoutReport.BarFromOwnerMax) r.FarBar = _barUnits[fi].u.Template.Id;
            if (r.BarOnBody > 0)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < _bars.Count; i++)
                    for (int j = 0; j < _bodies.Count; j++)
                        if (i != j && _ruleBlocks(i, j) && _bars[i].Overlaps(UnitBar.Grow(_bodies[j], UnitBar.BodyGap)))
                        {
                            if (sb.Length > 0) sb.Append("; ");
                            sb.Append(_barUnits[i].u.Template.Id).Append(" bar on ").Append(_barUnits[j].u.Template.Id)
                              .Append($" ({_bars[i].X:0},{_bars[i].Y:0} {_bars[i].W:0}x{_bars[i].H:0} vs {_bodies[j].X:0},{_bodies[j].Y:0} {_bodies[j].W:0}x{_bodies[j].H:0})");
                        }
                r.Detail = sb.ToString();
            }
            bool settled = true; int pullFor = 0;
            bool edges = !away && (Time.unscaledTime >= _edgeAt || MeasureEveryFrame);   // renderer bounds a few times a second
            if (edges) _edgeAt = Time.unscaledTime + 0.25f;
            for (int i = 0; i < _barUnits.Count; i++)
            {
                var (u, v) = _barUnits[i];
                if (u.Titan) continue;
                if (v.Hero == null) settled = false;
                float frac = _bodies[i].H / Ui.H / (u.Boss ? (float)BattleLayout.BossWidth : 1f);
                if (frac < r.MinHero) r.Smallest = $"{u.Template.Id}{(u.Boss ? "(boss)" : "")} {frac * 100:0.0}%";
                r.MinHero = Mathf.Min((float)r.MinHero, frac);
                if (u.Ally) r.MinAlly = Mathf.Min((float)r.MinAlly, frac); else r.MinFoe = Mathf.Min((float)r.MinFoe, frac);
            }
            if (edges && !_cinema) { _pullAtTarget = true; App.Arena.Reframe(); }   // measure where the camera is heading
            if (edges) pullFor = EdgeCount(cam, side);
            if (!edges) r.AtEdge = Layout.AtEdge;
            var vfx = Vfx.I;
            if (vfx != null)
            {
                float s = Ui.Scale;
                vfx.Plates.Clear(); vfx.StillPlates.Clear(); vfx.Bodies.Clear();
                for (int i = 0; i < _bars.Count; i++)
                {
                    var b = _bars[i];
                    var nb = new NumBox((b.X + b.W / 2 + Ui.Offset) * s, Screen.height - (b.Y + b.H / 2) * s, (b.W + 8) * s, (b.H + 6) * s);
                    vfx.Plates.Add(nb); if (_home[i]) vfx.StillPlates.Add(nb);
                }
                // The bodies as soft obstacles for new numbers (review E6). Not the Titan's: it fills the far side of the screen,
                // and its own numbers already start above its head.
                for (int i = 0; i < _bodies.Count && i < _barUnits.Count; i++)
                {
                    if (_barUnits[i].u.Titan) continue;
                    var bd = _bodies[i];
                    vfx.Bodies.Add(new NumBox((bd.X + bd.W / 2 + Ui.Offset) * s, Screen.height - (bd.Y + bd.H / 2) * s, bd.W * s, bd.H * s));
                }
                vfx.KeepOffBars();   // numbers its bar moved onto are placed again before the count (L163)
                r.Orphans = vfx.Orphans(); r.NumbersOnBars = vfx.NumbersOnStillBars();
                vfx.TopPx = hudBottom * s;
                vfx.UnitPx = UnitPxAt;
            }
            LayoutSettled = settled;
            // Back the camera off until every unit standing at its spot is fully on screen (models loaded): step by step on
            // this measuring frame, re-measuring each step, so the edge is cleared at once and atEdge reports what is left
            // after the correction. It used to take one step per measure (4 a second) and record the count from before
            // that step, so a real-bounds edge (a cape or weapon swinging past the side) showed for a second and the
            // stage 16 candidate's shots caught it (atEdge=1 at pulled=0.36 m, 2000x923; 1.08 m, 1080x2520).
            // The Titan's view backs off too (it never moved: candidate 2 logged pulled=0.00m with heroes at its sides).
            if (edges && (settled || Time.time - _tGame0 > 4f) && !_cinema)   // a model that never loads must not stop it (B9)
                for (int step = 0; pullFor > 0 && _pull < BattleLine.MaxPull && step < BattleLine.PullStepsPerMeasure; step++)
                {
                    _pull += (float)BattleLine.PullStep;
                    App.Arena.Reframe();
                    pullFor = EdgeCount(cam, side);
                    _pullSpeed = Mathf.Max(0.5f, (_pull - _pullShown) / PullEaseSeconds);
                }
            if (_pullAtTarget) { _pullAtTarget = false; App.Arena.Reframe(); }
            if (edges) r.AtEdge = pullFor;
            EasePull();
            if (!away) Layout = r;
            for (int i = _pops.Count - 1; i >= 0; i--) if (Time.time - _pops[i].t > PopTime) _pops.RemoveAt(i);
        }

        // The screen height (px) of the unit whose number anchor is nearest the given point (numbers are capped by it, Vfx).
        float UnitPxAt(Vector3 anchor)
        {
            float best = 4f, px = 0;   // within 2 m of a unit's anchor, else unknown
            for (int i = 0; i < _barUnits.Count && i < _bodies.Count; i++)
            {
                var (u, v) = _barUnits[i];
                if (v == null) continue;
                float d = (LineNumberAnchor(u, v) - anchor).sqrMagnitude;
                if (d < best) { best = d; px = _bodies[i].H * Ui.Scale; }
            }
            return px;
        }

        // The shown camera moves toward the target pull at the speed set when the target last grew (about 0.3 s).
        void EasePull()
        {
            if (_cinema || Mathf.Approximately(_pullShown, _pull)) return;
            _pullShown = Mathf.MoveTowards(_pullShown, _pull, Mathf.Max(0.5f, _pullSpeed) * Time.unscaledDeltaTime);
            App.Arena.Reframe();
        }

        // Units standing at their spots whose drawn extent (renderer bounds, ring) touches the screen's sides or bottom.
        int EdgeCount(Camera cam, Vector3 side)
        {
            int n = 0;
            for (int i = 0; i < _barUnits.Count; i++)
            {
                var (u, v) = _barUnits[i];
                if (u.Titan || v == null || v.Hero == null) continue;
                bool home = (v.transform.position - v.Home).sqrMagnitude < 0.01f;
                if (home && LayoutRules.AtEdge(Extent(u, v, cam, side), Ui.Safe.x, Ui.Safe.xMax, Ui.Safe.yMax, !IsTitan)) n++;
            }
            return n;
        }

        // Where a bar's parts are: its dark backing, element badge, BOSS badge, HP and turn-meter strips. r: the whole bar.
        static (Rect Back, Rect Badge, Rect Boss, Rect Hp, Rect Tm) BarParts(bool boss, Rect r)
        {
            float bS = UnitBar.BadgeS, by = r.y + (boss && Ui.Landscape ? UnitBar.BossPlateH : 0) + UnitBar.IconS + UnitBar.IconGap;
            float bx = r.x + bS + 3, bw = r.width - bS - 5 - (boss ? UnitBar.BossBadgeW + 2 : 0);
            var hp = new Rect(bx, by + 2, bw, UnitBar.HpH);
            return (new Rect(r.x, by, r.width, bS), new Rect(r.x, by, bS, bS), new Rect(r.xMax - UnitBar.BossBadgeW, by, UnitBar.BossBadgeW, bS), hp, new Rect(bx, hp.yMax + 1.5f, bw, UnitBar.TmH));
        }

        // Badge, then HP over a thin turn-meter strip (and the break meter), on one dark backing.
        void DrawBarBoxes(Unit u, Rect r, bool target)
        {
            bool boss = u.Boss && !u.Ally;
            var (back, badge, bb, hp, tm) = BarParts(boss, r);
            var ec = Palette.Element(u.El);
            BoxBatch.Round(new Rect(back.x - 1, back.y - 1, back.width + 2, back.height + 2), new Color(0.04f, 0.03f, 0.06f, 0.82f), target ? (Color?)Palette.Gold : null, 4);
            BoxBatch.Round(badge, new Color(ec.r * 0.45f, ec.g * 0.45f, ec.b * 0.45f, 1f), ec, 3);
            if (boss) BoxBatch.Round(bb, Palette.Gold, Palette.Hex("#5a3a10"), 4);
            float frac = u.Titan ? (float)TitanSpec.Health(_titanShown) : u.Hp / (float)u.MaxHp;
            BoxBatch.Bar(hp, frac, u.Ally ? Palette.Good : Palette.Bad);
            if (boss) _bossShield = 0;
            var sh = u.Shield;
            if (sh != null)
            {
                // Past the HP fill, sized by the shield's share of max HP; a shield bigger than the missing HP lies over the end of
                // the fill (translucent, so the HP under it still shows), with a bright top edge so it reads as a layer.
                float sw = hp.width * Mathf.Clamp01(sh.Val / (float)u.MaxHp), sx = Mathf.Min(hp.x + hp.width * Mathf.Clamp01(frac), hp.xMax - sw);
                if (sw > 0.5f)
                {
                    BoxBatch.Fill(new Rect(sx, hp.y, sw, hp.height), Ui.Solid(ShieldFill));
                    BoxBatch.Fill(new Rect(sx, hp.y, sw, Mathf.Max(1f, hp.height * 0.25f)), Ui.Solid(ShieldEdge));
                    if (boss) _bossShield = sw;
                }
            }
            BoxBatch.Bar(tm, (float)(u.Tm / Core.Battle.TmFull), TmGold);
        }
        float _bossShield;   // the shield's width on the boss's bar, for BossSeen

        public BossBarSeen BossSeen;   // tours only (MeasureEveryFrame): what the boss's bar showed on the last repaint
        void DrawBar(Unit u, CharacterView v, Rect r, bool manual, bool target, Camera cam)
        {
            bool boss = u.Boss && !u.Ally, seen = boss && MeasureEveryFrame && Event.current.type == EventType.Repaint;
            if (seen) BossSeen = new BossBarSeen { Frame = Time.frameCount };
            var r0 = r;
            if (boss && Ui.Landscape)   // portrait: the BOSS badge only (its bar has no room for the plate, see UnitBars)
            {
                // The boss reads as the boss: its name on a gold-rimmed crown plate above the bar, a BOSS badge on the bar.
                _gc.text = u.Name;
                float nw = Mathf.Min(r.width + 40, Ui.Label(13, null, FontStyle.Bold).CalcSize(_gc).x + 34);
                var plate = new Rect(r.center.x - nw / 2, r.y, nw, UnitBar.BossPlateH - 2);
                Ui.Round(plate, new Color(0.16f, 0.07f, 0.05f, 0.92f), Palette.Gold, 5);
                Icons.Draw(new Rect(plate.x + 5, plate.y + 3, 12, 12), Icon.Crown, Palette.Gold);
                Ui.Text(new Rect(plate.x + 20, plate.y, plate.width - 24, plate.height), u.Name, 13, Palette.Hex("#ffe2a0"), FontStyle.Bold, TextAnchor.MiddleCenter);
                r = new Rect(r.x, r.y + UnitBar.BossPlateH, r.width, r.height - UnitBar.BossPlateH);
            }
            float bS = UnitBar.BadgeS, iS = UnitBar.IconS, iy = r.y;
            float rightEnd = r.xMax;
            // Enemy intent: a small icon at the right end of the icon row (tap for the details).
            if (!u.Ally && u != _actor && !_b.Over && !_finished)
            {
                var it = _intents.Of(_b, u);
                if (it != null && it.Kind != IntentKind.None)
                {
                    var ir = new Rect(rightEnd - iS - 2, iy, iS + 2, iS + 2);
                    Ui.Hint(ir, "Next move: " + EnemyIntentUi.WordOf(it.Kind));
                    Ui.Round(ir, new Color(0.05f, 0.06f, 0.07f, 0.88f), EnemyIntentUi.ColourOf(it.Kind), 3);
                    Icons.Draw(new Rect(ir.x + 1.5f, ir.y + 1.5f, iS - 1, iS - 1), EnemyIntentUi.IconOf(it.Kind), EnemyIntentUi.ColourOf(it.Kind));
                    if (!App.ModalOpen && !manual && Ui.Button(new Rect(ir.center.x - Ui.Tap / 2, ir.center.y - Ui.Tap / 2, Ui.Tap, Ui.Tap), "", Ui.Kind.Ghost)) EnemyIntentUi.ShowDetails(App, it);
                    rightEnd = ir.x - 2;
                }
            }
            // A shield is an overlay on the HP bar (below), sized by its amount; no value chip in the icon row (owner, build
            // 715 review: "see at a glance how big the shield is"). Holding the bar says its value with the effects.
            var kinds = StatusIcons.Group(u.Effects);
            Ui.Hint(r, StatusIcons.HoldLine(u.Shield != null ? u.Shield.Val : 0, kinds));
            float iconsX = r.x + bS + 2;
            // A two-form hero's form (ASHMIRA_FORMS.md) as the first chip of the icon row: a green leaf dot in form 1, a flame
            // dot with the turns left in form 2. It sat on the level badge's corner and covered the level (stage 12 art gate).
            if (u.Hero != null && u.Hero.HasForms)
            {
                Effect fe = null; foreach (var e in u.Effects) if (e.Type == FxType.Form) { fe = e; break; }
                var dot = new Rect(iconsX, iy, iS + (fe != null ? 8 : 0), iS);
                Ui.Round(dot, u.Form == 2 ? Palette.Hex("#ff5a2a") : Palette.Hex("#5fcf6a"), Color.white, 5);
                if (fe != null) Ui.Text(new Rect(dot.x, dot.y - 1, dot.width, dot.height + 2), NumText.Of(fe.Turns), 11, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
                Ui.Hint(dot, u.Form == 2 ? $"Second form: {(fe != null ? fe.Turns : 0)} of her turns left" : "First form");
                iconsX = dot.xMax + 2;
            }
            int m = target ? Core.Battle.Matchup(_actor, _actor.Template.Skills[_sel], u) : 0;
            if (m != 0)
            {
                // WEAK / RESIST as a tag in the icon row of a target on a manual turn.
                var tr = new Rect(iconsX, iy - 1, 50, iS + 2);
                Ui.Round(tr, m > 0 ? Palette.Hex("#1f3326") : Palette.Hex("#3a1c1c"), m > 0 ? Palette.Good : Palette.Bad, 3);
                Ui.Text(tr, m > 0 ? "▲ WEAK" : "▼ RESIST", 10, m > 0 ? Palette.Hex("#bfe8c8") : Palette.Hex("#ffc0b0"), FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            else if (Access.ShowNames || NameShown(u))
                Ui.Text(new Rect(iconsX, iy - 2, Mathf.Max(20, rightEnd - iconsX), iS + 4), u.Ally ? u.Template.ShortName : u.Name, 11, Palette.Text, FontStyle.Bold, TextAnchor.MiddleLeft);
            else if (u.Effects.Count > 0 && !(u.Effects.Count == 1 && u.Effects[0].Type == FxType.Form))
            {
                // One icon per kind of effect (buffs first), up to StatusIcons.BarMax; the same buff stacked shows its count as a
                // small number badge in the icon's top-right corner. No "+3" text (owner, build 715 review: "+3" read as a stat
                // bonus). Holding the bar lists every effect (the hint over the whole bar; an icon's own hint names just it).
                int shown = 0;
                foreach (var (type, count) in kinds)
                {
                    if (shown >= StatusIcons.BarMax || iconsX + (shown + 1) * (iS + 2) > rightEnd) break;
                    var ir = new Rect(iconsX + shown * (iS + 2), iy, iS, iS);
                    float pop = 0; foreach (var p in _pops) if (p.u == u && p.fx == type) pop = 1 - Mathf.Clamp01((Time.time - p.t) / PopTime);
                    if (pop > 0) ir = new Rect(ir.x - pop * 2, ir.y - pop * 2, ir.width + pop * 4, ir.height + pop * 4);
                    Ui.Hint(ir, StatusIcons.Describe(type));
                    // Buff or debuff by shape, not colour alone (ACCESSIBILITY_AND_L10N.md A2): buffs round, debuffs square.
                    bool isBuff = FxDef.IsBuff(type);
                    Chips.Draw(ir, iS, new Color(0.05f, 0.04f, 0.07f, 0.85f), isBuff ? Palette.BuffFrame : Palette.Bad, isBuff ? Mathf.RoundToInt(iS / 2) : 1, StatusIcons.Get(type), (iS - 2) / iS);
                    if (count > 1)
                    {
                        float nb = Mathf.Max(10, iS * 0.62f);
                        var n = new Rect(ir.xMax - nb * 0.6f, ir.y - nb * 0.4f, nb, nb);
                        Ui.Round(n, new Color(0.07f, 0.05f, 0.09f, 0.95f), isBuff ? Palette.BuffFrame : Palette.Bad, Mathf.RoundToInt(nb / 2));
                        Ui.Text(n, NumText.Of(count), Mathf.Max(9, Mathf.RoundToInt(nb * 0.8f)), Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
                    }
                    if (seen) { BossSeen.Icons++; if (!isBuff) BossSeen.Debuffs++; else if (count > 1) BossSeen.Count = Mathf.Max(BossSeen.Count, count); }
                    shown++;
                }
            }
            // On the boxes DrawBarBoxes drew: the level or skull, the element chip, the BOSS word and the break meter.
            var (back, badge, bb, hp, tm) = BarParts(boss, r0);
            var ec = Palette.Element(u.El);
            if (boss)
            {
                // A boss (the Titan too) shows a bone skull on its element badge instead of the level (owner, build 715 note 9;
                // mockup option A: keeps the element colour). Holding it still says the level.
                float k = UnitBar.BossSkull * bS;
                Icons.Draw(new Rect(badge.center.x - k / 2, badge.center.y - k / 2, k, k), Icon.Skull, Palette.Hex("#f4ecdc"));
                Ui.Hint(badge, $"Boss · level {u.Level}");
                if (seen) BossSeen.Skull = true;
            }
            else Ui.Text(new Rect(badge.x - 3, badge.y, badge.width + 6, badge.height), NumText.Of(u.Level), 11, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            // The element as a glyph, not only the badge colour (ACCESSIBILITY_AND_L10N.md A1, L164): a small round chip in the
            // icon row's free cell right above the badge (the icon row starts right of the badge column), inside the bar's box.
            var er = new Rect(badge.center.x - iS / 2, iy, iS, iS);
            Ui.Hint(er, Ui.ElementHint(u.El));
            // Glyph near-white over a darker fill, filling most of the chip (reviewer, run 47512406910: the thin Flame and Gale
            // glyphs read faint at phone size at 72% and 45% white; now about 13:1 on every element).
            Chips.Draw(er, iS, new Color(ec.r * 0.2f, ec.g * 0.2f, ec.b * 0.2f, 0.95f), ec, Mathf.RoundToInt(iS / 2), Icons.ForElement(u.El), 0.86f, Color.Lerp(ec, Color.white, 0.75f));
            if (seen) BossSeen.Glyph = true;
            if (boss)
            {
                Ui.Hint(bb, "Boss: the strongest foe of this fight");
                Ui.Text(bb, "BOSS", 11, Palette.Hex("#2a1606"), FontStyle.Bold, TextAnchor.MiddleCenter);
            }
            if (seen) BossSeen.Shield = _bossShield;
            if (u.Break > 0) BreakBar(new Rect(tm.x, tm.yMax + 0.5f, tm.width, 1.5f), u.Break);
            if (App.ModalOpen) return;
            if (target)
            {
                // The whole unit, from its bar down to its feet, is the tap target for the chosen skill.
                Vector3 feet = cam.WorldToScreenPoint(v.transform.position);
                float fy = (Screen.height - feet.y) / Ui.Scale;
                var tap = new Rect(r.center.x - Mathf.Max(48, r.width / 2), r.y, Mathf.Max(96, r.width), Mathf.Max(70, fy - r.y + 30));
                if (Ui.Button(tap, "", Ui.Kind.Ghost))
                {
                    var sk = _actor.Template.Skills[_sel];
                    _chosen = sk.Target == Target.Enemy || sk.Target == Target.Ally ? u : null;
                    _awaiting = false;
                }
                return;
            }
            if (manual) return;
            // Off a manual turn: the icon row opens the status legend, the bar itself shows the unit's name for a moment.
            var iconsR = new Rect(iconsX, iy, Mathf.Max(iS, rightEnd - iconsX), iS);
            if (u.Effects.Count > 0 && Ui.Button(new Rect(iconsR.x - 4, iconsR.center.y - Ui.Tap / 2, Mathf.Max(iconsR.width + 8, Ui.Tap), Ui.Tap), "", Ui.Kind.Ghost)) StatusIcons.ShowLegend(App);
            else if (Ui.Button(new Rect(back.x, back.center.y - Ui.Tap / 2, back.width, Ui.Tap), "", Ui.Kind.Ghost)) _nameTap[u] = Time.unscaledTime;
        }
    }
}
