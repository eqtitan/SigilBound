// Hell's Puzzle in battle (docs/sigilbound/art/HELLS_PUZZLE.md 3 and 5, Core/Relics.cs). Presentation only: the
// engine already applied the bonus and the price (Battle.Hit emits Open, Crush and Price); this stages them before the
// holder's own attack, on the clip's beat grid (grid times; at 1x each grid second lasts PuzzleCloseup.Stretch, about
// 2.33 s: owner decision hells-puzzle-5s, the whole show 5.0 s at 1x; the timeline runs on scaled time, so it follows the
// battle speed like every other move):
//   0.00 dormant, 0.15 awakening, 0.35 first opening, 0.55 full bloom, 0.80 four rune-chains whip out of the open
//   plates (no hooks), 0.90 they coil round the target and cinch, 1.00 crush: red flash, Hit_Big and the big red number
//   (1.6x a crit, "Hell's Puzzle" under it), 1.05 the chains shatter into ember sparks, 1.05-1.12 the box snaps shut,
//   1.15 the price: a red wisp from the holder into the seams, the holder flinches with its red "-30%", 1.30 spent: the
//   seams stay dim for the rest of the battle.
// The close-up (Core/PuzzleCloseup.cs, owner request after CI run 46238013232): a 0.25-grid push-in on the holder's hip
// and the box before the unfold, the unfold's 0.00-0.80 in the close-up, then a 0.40-grid hold with the box open while the
// close-up stays on the box, then one 0.35 s eased move (aimed at the box) lands on the battle view as the chains launch, so the chains, the crush and the flinch play in the battle view (1.51 s added at 1x, scaled by
// battle speed; the whole show 5.0 s at 1x). Through the hold the plates breathe and the glow pulses (HellsPuzzle.Hold).
// (The breath: one draw-in, 25% of the open pose, glow x0.15, while the close-up is on the box.)
// The sound cue runs on the show clock: at 1x with the close-up it starts with the push-in (an ember bed) and hums through
// the hold; otherwise it starts at the unfold and skips its hold section (PuzzleCueSync). Skipped with Reduce motion, in auto-replay/Auto Climb once
// seen this session, when no box hangs or no clear angle exists; a tap eases it back at once.
// Reduce motion: no whip, coil or shake (the chains appear in place and fade), the flash sphere doesn't swell. Flash
// effects (Settings > Accessibility) scale the red flash and the screen flash. Low quality: half the links, no sparks.
// The whispered line "Open me... and owe me." is a code-made placeholder breath in the sound cue (no voice asset yet);
// the words show as a subtitle in the battle banner and in the log (SBPUZZLE line).
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed partial class BattleController
    {
        static readonly Color PuzzleRed = new Color(1f, 0.2f, 0.133f);      // #FF3322 (the number)
        static readonly Color FlashRed = new Color(1f, 0.165f, 0.078f);     // #FF2A14 (the flash)
        // The screenshot tour freezes the battle on each beat (ShotsMode.PuzzleTour): dormant, awakening, opening, bloom,
        // chains, impact, snap, flinch, spent.
        public static System.Action<string> PuzzleBeatHook;
        // ...and inside the hold at the breath's extremes (PuzzleCloseup.HoldShots: out1, in1, out2, then mid-move).
        public static System.Action<string> PuzzleHoldHook;
        public static readonly string[] PuzzleBeats = { "dormant", "awakening", "opening", "bloom", "chains", "impact", "snap", "flinch", "spent" };

        void HangPuzzles()
        {
            foreach (var kv in _views) if (kv.Key.Puzzle && kv.Value != null) HellsPuzzle.Attach(kv.Value);
        }

        // The Open beat's cinematic; returns the events left for the normal attack (Open, Crush and Price shown here).
        IEnumerator PuzzleShow(Unit u, CharacterView view, Unit target, List<BattleEvent> events, System.Action<List<BattleEvent>> rest)
        {
            var crush = events.Where(e => e.Puzzle == PuzzleBeat.Crush).ToList();
            var price = events.Where(e => e.Puzzle == PuzzleBeat.Price).ToList();
            var tv = target != null && _views.TryGetValue(target, out var tvv) ? tvv : null;
            if (view == null || tv == null) { rest(events); yield break; }
            rest(events.Where(e => e.Puzzle == PuzzleBeat.None).ToList());
            var pz = HellsPuzzle.Of(view);
            bool reduce = Access.ReduceMotion, low = Quality.I != null && Quality.I.Tier == 0;
            int ci = crush.Count > 0 ? events.IndexOf(crush[0]) : -1;
            int absorbed = ci > 0 && events[ci - 1].Type == EvType.Absorb && events[ci - 1].Unit == target ? events[ci - 1].Amount : 0;
            int dealt = crush.Sum(e => e.Amount), paid = price.Sum(e => e.Amount);
            Debug.Log($"SBPUZZLE open holder={u.Template.Id} target={target.Template.Id} boss={(target.Boss ? "true" : "false")} titan={(target.Titan ? "true" : "false")} maxHp={target.MaxHp} bonus={dealt + absorbed} dealt={dealt} absorbed={absorbed} price={paid} holderHp={u.Hp}/{u.MaxHp} reduceMotion={(reduce ? "true" : "false")} low={(low ? "true" : "false")} line=\"{Relics.PuzzleLine}\"");
            view.Face(tv.transform.position);
            // The close-up (Core/PuzzleCloseup.cs): pushed in on the hip and the box for the unfold's first 0.80 s, eased
            // back to the battle view, the box held open, before the chains launch.
            var arena = App.Arena;
            var shot = PuzzleCloseupShot(u, view, tv, pz, reduce);
            bool close = shot.Found;
            var plan = close ? PuzzleMovePlan(shot, view, pz, "in") : default;
            float c0 = Time.time; _puzzleC0 = c0; float real0 = Time.unscaledTime, skipT = -1, skipW = 0, w = 0;
            int phase = 0;   // 0 pre-roll, 1 unfold to the chains, 2 hold (easing back), 3 battle view
            float phaseT = Time.time;
            float Weight()
            {
                if (!close) return 0;
                if (skipT >= 0) return skipW * (float)PuzzleCloseup.EaseBack((Time.time - skipT) / PuzzleCloseup.SkipEase);
                return phase == 0 ? (float)PuzzleCloseup.PushIn((Time.time - phaseT) / PuzzleCloseup.PreRoll)
                     : phase == 1 ? 1f : phase == 2 ? (float)PuzzleCloseup.HoldWeight(Time.time - phaseT) : 0f;
            }
            void Cam()
            {
                if (!close || phase == 3) return;
                if (skipT < 0 && phase < 3 && Time.unscaledTime - real0 > PuzzleCloseup.TapGuard && Input.GetMouseButtonDown(0))
                {
                    skipW = Weight(); skipT = Time.time;
                    if (phase < 2) _puzzleCueHold = false;   // no hold now: the cue skips its hold section
                    Debug.Log($"SBPUZZLE cam=battle reason=tap at={Time.time - c0:0.00}");
                }
                w = Weight();
                if (w >= 0.999f || (plan.Cut && w > 0.001f)) arena.Override(Arena.ToUnity(shot.Eye), Arena.ToUnity(shot.Look), (float)shot.Fov, 1f);   // a cut: the close-up until the end
                else if (w > 0.001f)
                {
                    // in or out of the close-up along PuzzleCloseup.Between: aimed at the box the whole way, never a pan over scenery
                    var mv = PuzzleCloseup.Between(shot, V(arena.PosePosition), V(arena.PoseRotation * Vector3.forward), arena.PoseFov, pz != null && pz.Hung ? V(pz.Core) : shot.Look, 1 - w, plan.Arc);
                    arena.Override(Arena.ToUnity(mv.eye), Arena.ToUnity(mv.look), (float)mv.fov, 1f);
                }
                else arena.ClearOverride();
                _cinema = _skippable = _puzzleCam = w > 0.001f; PuzzleCamWeight = w;
            }
            bool SkipDone() => skipT >= 0 && Time.time - skipT >= PuzzleCloseup.SkipEase;
            // The cue (PuzzleCloseup.CueUnfold / CueHoldAt): with the close-up at 1x it starts now, its ember bed under the
            // push-in, and plays its hold section (the breathing hum) through the hold; otherwise it starts with the unfold.
            bool full = close && Time.timeScale <= 1.01f;
            var cue = full ? Sound.I?.PlayCue("hellsPuzzle", view.Center, 0.95f) : null;
            _puzzleCueHold = full;
            if (close)
            {
                Debug.Log($"SBPUZZLE cam=closeup eye={shot.Eye} look={shot.Look} fov={shot.Fov:0} dist={shot.Distance:0.00} yaw={shot.Yaw} box={PuzzleCloseup.BoxFraction(shot, HolderHeight(view)):0.00} preRoll={PuzzleCloseup.PreRoll} back={PuzzleCloseup.Back} added={PuzzleCloseup.Added(Time.timeScale):0.00}s speed={Time.timeScale:0.#}");
                _closeupSeen = true;
                while (Time.time - phaseT < PuzzleCloseup.PreRoll && skipT < 0) { Cam(); yield return null; }
            }
            phase = 1;
            bool animated = pz != null && pz.Open();
            if (!full) cue = Sound.I?.PlayCue("hellsPuzzle", view.Center, 0.95f);
            if (cue != null)
            {
                bool late = cue.time < PuzzleCloseup.CueUnfold - 0.03f;   // no push-in, or a tap cut it short
                if (late) cue.time = (float)PuzzleCloseup.CueUnfold;
                StartCoroutine(PuzzleCueSync(cue, cue.clip, ++_puzzleCueRun, late));
            }
            float t0 = Time.time;
            const float S = (float)PuzzleCloseup.Stretch;   // grid -> seconds at 1x (owner decision hells-puzzle-5s)
            IEnumerator Until(float t) { while (Time.time - t0 < t * S) { Cam(); yield return null; } }
            void Beat(int i) { PuzzleBeatHook?.Invoke(PuzzleBeats[i]); }
            Beat(0);
            _banner = Relics.PuzzleName;
            yield return Until(0.15f); Beat(1); _banner = "“Open me…”";
            yield return Until(0.35f); Beat(2);
            yield return Until(0.55f); Beat(3);
            yield return Until(0.80f);
            if (close && !SkipDone())
            {
                // the hold: the box stays open at bloom's end, its plates breathing (HellsPuzzle.Hold), the cue humming
                // under it at 1x (its hold section), the close-up stays on it, then one 0.35 s move to the battle view lands as the chains launch
                phase = 2; phaseT = Time.time;
                plan = PuzzleMovePlan(shot, view, pz, "out");   // the units may have moved since the push-in
                pz?.Hold(true);
                int hs = 0;
                while (Time.time - phaseT < PuzzleCloseup.Back && !SkipDone())
                {
                    if (PuzzleHoldHook != null && hs < PuzzleCloseup.HoldShots.Length && (Time.time - phaseT) / PuzzleCloseup.Back >= PuzzleCloseup.HoldShotsAt[hs])
                        PuzzleHoldHook(PuzzleCloseup.HoldShots[hs++]);
                    Cam(); yield return null;
                }
                pz?.Hold(false);
                if (_puzzleCueHold && cue != null && cue.time < PuzzleCloseup.CueHoldEnd - 0.03f && cue.time >= PuzzleCloseup.CueHoldAt - 0.2f)
                    cue.time = (float)PuzzleCloseup.CueHoldEnd;   // a tap cut the hold short: on to the chains' whoosh
                _puzzleCueHold = false;
                t0 += Time.time - phaseT;   // every later beat moves by the hold
            }
            phase = 3;
            if (close) { arena.ClearOverride(); _cinema = _skippable = _puzzleCam = false; PuzzleCamWeight = 0; Debug.Log($"SBPUZZLE cam=battle chains at={Time.time - c0:0.00}"); }
            var chains = StartCoroutine(PuzzleChains(pz, view, tv, target.Titan, reduce, low, t0));
            yield return Until(0.95f); Beat(4);
            yield return Until(1.00f);
            // the crush
            tv.Hit(true);
            Vfx.I.Shake(target.Titan ? 0.22f : 0.18f);   // Vfx follows Settings > Screen shake (off with Reduce motion)
            SkillFx.I?.CritFlash(Element.Flame);           // the short red screen flash (Flash effects setting)
            StartCoroutine(PuzzleFlash(tv, reduce));
            StartCoroutine(ShowEvents(crush, PuzzleRed));
            Beat(5);
            yield return Until(1.05f); Beat(6);
            yield return Until(1.15f);
            // the price
            _banner = "“…and owe me.”";
            if (pz != null && pz.Hung) StartCoroutine(Vfx.I.Projectile(view.Center, pz.Core, FlashRed, 0.15f * S));
            StartCoroutine(ShowEvents(price, PuzzleRed));
            Beat(7);
            yield return Until(1.30f); Beat(8);
            yield return Until(1.50f);
            if (!animated) pz?.MarkSpent();
            yield return chains;
            _banner = ""; _puzzleC0 = -1;
        }

        // ---------- the cue's sections (Core/PuzzleCloseup.CueHoldAt) ----------
        bool _puzzleCueHold;             // the hold will play with the cue's hum (the close-up at 1x, no tap yet)
        int _puzzleCueRun;               // the latest show's cue (the Titan opens it twice)
        // Seeks the cue over its hold section when it gets there and the hold is not playing (no close-up, 2x/3x, a tap
        // before the hold). It outlives the show: at 2x/3x the cue (1x pitch) is still behind the pictures when the show
        // ends. late: the cue started at its unfold (not with the push-in), so it fades in over 0.05 s from mid-bed.
        IEnumerator PuzzleCueSync(AudioSource cue, AudioClip clip, int run, bool late)
        {
            float at = (float)PuzzleCloseup.CueHoldAt, end = (float)PuzzleCloseup.CueHoldEnd, real0 = Time.unscaledTime, vol = cue.volume;
            while (cue != null && cue.clip == clip && run == _puzzleCueRun && Time.unscaledTime - real0 < 15f)
            {
                if (late) { float k = Mathf.Clamp01((Time.unscaledTime - real0) / 0.05f); cue.volume = vol * k; late = k < 1; }
                float ct = cue.time;
                if (ct >= end && !late) yield break;
                if (ct >= at && ct < end && !_puzzleCueHold)
                {
                    cue.time = (float)PuzzleCloseup.CueSkipHold(ct);
                    Debug.Log($"SBPUZZLE cue skips its hold section at={ct:0.00} to={cue.time:0.00}");
                }
                yield return null;
            }
            if (cue != null && cue.clip == clip && run == _puzzleCueRun) cue.volume = vol;
        }

        // ---------- the close-up (Core/PuzzleCloseup.cs) ----------
        bool _puzzleCam;                 // the close-up is on screen: the HUD steps aside, the subtitle stays
        float _puzzleC0 = -1;            // scaled time the show started (-1 = none running)
        // Seconds of the show so far (scaled time: the tour's beat freezes don't count), or -1; the tour logs it per beat.
        public float PuzzleClock => _puzzleC0 < 0 ? -1f : Time.time - _puzzleC0;
        static bool _closeupSeen;        // auto-replay and Auto Climb show it once per session
        public float PuzzleCamWeight { get; private set; }   // 0 = the battle view, 1 = the close-up (the screenshot tour logs it)
        public static void ForgetPuzzleCloseup() => _closeupSeen = false;   // the screenshot tour
        static V3 V(Vector3 p) => new V3(p.x, p.y, p.z);
        static float HolderHeight(CharacterView v) => v != null && v.HeadTop ? Mathf.Max(1f, (v.HeadTop.position.y - v.transform.position.y) / 0.87f) : 1.8f;

        // The shot for this holder, or Found = false (and why, in the log) when the close-up is skipped.
        CloseupShot PuzzleCloseupShot(Unit u, CharacterView view, CharacterView tv, HellsPuzzle pz, bool reduce)
        {
            var why = PuzzleCloseup.SkipReason(reduce, Replaying, _closeupSeen);
            if (why == null && (pz == null || !pz.Hung)) why = "noBox";
            if (why != null) { Debug.Log($"SBPUZZLE cam=battle reason={why}"); return default; }
            var bodies = PuzzleBodies(null);
            var feet = view.transform.position;
            var shot = PuzzleCloseup.Frame(V(feet), HolderHeight(view), V(tv.transform.position - feet), V(pz.Core), bodies);
            if (!shot.Found) Debug.Log($"SBPUZZLE cam=battle reason=blocked bodies={bodies.Count}");
            return shot;
        }

        // Every unit's body but skip's: its BodyPhysics capsules (the physics standard), or a rough capsule for a stand-in.
        List<CamCapsule> PuzzleBodies(CharacterView skip)
        {
            var bodies = new List<CamCapsule>();
            foreach (var kv in _views)
            {
                var v = kv.Value; if (v == null || v == skip) continue;
                var bp = v.Hero != null && v.Hero.Root != null ? v.Hero.Root.GetComponentInChildren<BodyPhysics>() : null;
                if (bp != null && bp.Bodies.Count > 0)
                {
                    foreach (var b in bp.Bodies)
                        if (b.A != null && b.B != null) bodies.Add(new CamCapsule(V(b.A.position), V(b.B.position), b.R * Mathf.Abs(b.A.lossyScale.x)));
                }
                else
                {
                    float h = HolderHeight(v), r = 0.35f * h / 1.8f; var f = v.transform.position;
                    bodies.Add(new CamCapsule(V(f + Vector3.up * r), V(f + Vector3.up * Mathf.Max(r, h - r)), r));
                }
            }
            return bodies;
        }

        // The camera's move in or out of the close-up, past every other unit (PuzzleCloseup.PlanMove): an arc over their
        // heads, or a cut when no arc clears them.
        PuzzleCloseup.MovePlan PuzzleMovePlan(CloseupShot shot, CharacterView view, HellsPuzzle pz, string when)
        {
            var arena = App.Arena; var cam = arena != null ? arena.Cam : null;
            var plan = PuzzleCloseup.PlanMove(shot, V(arena.PosePosition), V(arena.PoseRotation * Vector3.forward), arena.PoseFov, pz != null && pz.Hung ? V(pz.Core) : shot.Look,
                HolderHeight(view), PuzzleBodies(view), cam != null && cam.pixelHeight > 0 ? (double)cam.pixelWidth / cam.pixelHeight : 16.0 / 9);
            Debug.Log($"SBPUZZLE cam move {when} arc={plan.Arc:0.00} cut={(plan.Cut ? "true" : "false")} nearest={(plan.Nearest > 99 ? 99 : plan.Nearest):0.00}");
            return plan;
        }

        // Four rune-chains from the open box to the target: whip (0.80-0.90), coil and cinch (0.90-1.00), shatter (1.05-1.15),
        // grid times (seconds = grid x PuzzleCloseup.Stretch at 1x).
        IEnumerator PuzzleChains(HellsPuzzle pz, CharacterView from, CharacterView to, bool titan, bool reduce, bool low, float t0)
        {
            float H = to.HeadTop ? Mathf.Max(1f, to.HeadTop.position.y - to.transform.position.y) : titan ? 6f : 2.2f;
            float s = Mathf.Max(1f, from.HeadTop ? (from.HeadTop.position.y - from.transform.position.y) / 2.2f : 1f);   // hero scale (links 0.14 m at 1.8 m)
            float R = titan ? Mathf.Max(1.2f, H * 0.16f) : Mathf.Max(0.32f, H * 0.17f);
            float pitch = 0.11f * s * (low ? 2f : 1f);
            var root = new GameObject("PuzzleChains").transform;
            var iron = Materials.Lit(new Color(0.13f, 0.11f, 0.1f), 0.6f, 0.4f);
            var glow = new Material(Materials.Glow(new Color(0.25f, 0.06f, 0.03f), HellsPuzzle.Ember, 2f)) { name = "PuzzleChainGlow" };
            Vector3 P0 = pz != null && pz.Hung ? pz.Core : from.Center;
            var C = to.transform.position;
            var fwd = (C - P0); fwd.y = 0; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, fwd);
            float[] heights = { 0.75f, 0.65f, 0.55f, 0.45f }; float[] lateral = { -1f, 1f, -1f, 1f };
            var chains = new List<(List<Transform> arc, List<Transform> coil, Vector3 a, Vector3 w, float hgt, float th0)>();
            for (int c = 0; c < 4; c++)
            {
                float hgt = H * heights[c];
                float th0 = Mathf.Atan2(-fwd.z, -fwd.x) + lateral[c] * 0.5f;   // wrap starts on the side facing the holder
                var w = C + Vector3.up * hgt + new Vector3(Mathf.Cos(th0), 0, Mathf.Sin(th0)) * (R + 0.15f);
                var a = (P0 + w) * 0.5f + Vector3.up * 0.6f * s + right * lateral[c] * 0.35f * s;
                float len = Vector3.Distance(P0, a) + Vector3.Distance(a, w);
                int n = Mathf.Clamp(Mathf.CeilToInt(len / pitch), 4, 80), m = Mathf.Clamp(Mathf.CeilToInt(1.25f * 2 * Mathf.PI * R / pitch), 4, 80);
                var arc = new List<Transform>(); var coil = new List<Transform>();
                for (int k = 0; k < n + m; k++)
                {
                    var l = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    var col = l.GetComponent<Collider>(); if (col != null) Destroy(col);
                    l.transform.SetParent(root, false);
                    l.transform.localScale = new Vector3(0.06f * s, 0.07f * s, 0.035f * s);   // an oval link about 0.14 x 0.06, bar 0.035
                    var r = l.GetComponent<Renderer>(); r.sharedMaterial = k % 2 == 0 ? glow : iron; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    l.SetActive(false);
                    (k < n ? arc : coil).Add(l.transform);
                }
                chains.Add((arc, coil, a, w, hgt, th0));
            }
            Vector3 Bez(Vector3 p0, Vector3 p1, Vector3 p2, float u) => (1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * p1 + u * u * p2;
            void Orient(Transform l, Vector3 pos, Vector3 tangent, int k)
            {
                l.position = pos;
                if (tangent.sqrMagnitude > 1e-6f) l.rotation = Quaternion.FromToRotation(Vector3.up, tangent.normalized) * Quaternion.Euler(0, k % 2 == 0 ? 0 : 90, 0);
            }
            bool sparked = false;
            while ((Time.time - t0) / (float)PuzzleCloseup.Stretch < 1.17f && root != null && to != null)
            {
                float t = (Time.time - t0) / (float)PuzzleCloseup.Stretch;   // grid time
                float head = reduce ? 1f : Mathf.Clamp01((t - 0.80f) / 0.10f); head *= head;          // whip: the head accelerates
                float wrap = reduce ? 1f : Mathf.Clamp01((t - 0.90f) / 0.10f);
                float shatter = Mathf.Clamp01((t - 1.05f) / 0.10f);
                float pulse = t >= 0.90f && t < 1.05f ? 4f * (0.75f + 0.25f * Mathf.Sin(t * 8f * 2 * Mathf.PI)) : 2f;
                glow.SetColor("_EmissionColor", HellsPuzzle.Ember * pulse * (1 - shatter));
                if (pz != null && pz.Hung) P0 = pz.Core;
                foreach (var (arc, coil, a, w, hgt, th0) in chains)
                {
                    for (int k = 0; k < arc.Count; k++)
                    {
                        float u = (k + 0.5f) / arc.Count;
                        bool on = u <= head && shatter < 1;   // links appear behind the accelerating head (the whip)
                        arc[k].gameObject.SetActive(on);
                        if (!on) continue;
                        Orient(arc[k], Bez(P0, a, w, u), Bez(P0, a, w, Mathf.Min(1, u + 0.01f)) - Bez(P0, a, w, u), k);
                        arc[k].localScale = Vector3.Scale(new Vector3(0.06f, 0.07f, 0.035f) * s, Vector3.one * (1 - shatter));
                    }
                    float rad = Mathf.Lerp(R + 0.15f, R + 0.02f, wrap);
                    for (int j = 0; j < coil.Count; j++)
                    {
                        float f = (j + 0.5f) / coil.Count;
                        bool on = head >= 1 && f <= wrap && shatter < 1;
                        coil[j].gameObject.SetActive(on);
                        if (!on) continue;
                        float ang = th0 + f * 1.25f * 2 * Mathf.PI;
                        var pos = C + Vector3.up * (hgt - f * 0.1f * s) + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * rad;
                        Orient(coil[j], pos, new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang)), j + 1);
                        coil[j].localScale = Vector3.Scale(new Vector3(0.06f, 0.07f, 0.035f) * s, Vector3.one * (1 - shatter));
                    }
                }
                if (t >= 1.05f && !sparked)
                {
                    sparked = true;
                    if (!low) foreach (var ch in chains) Vfx.I.Burst(C + Vector3.up * ch.hgt, HellsPuzzle.Ember, true);   // the links break into ember sparks
                }
                yield return null;
            }
            if (root != null) Destroy(root.gameObject);
            Destroy(glow);
        }

        // The red flash on the target at the crush: a burst sphere 1.2x its size, alpha 0.6 -> 0 in 0.18 grid (0.25 s at 1x).
        IEnumerator PuzzleFlash(CharacterView tv, bool reduce)
        {
            float fs = Access.FlashScale; if (fs <= 0 || tv == null) yield break;
            float H = tv.HeadTop ? Mathf.Max(1f, tv.HeadTop.position.y - tv.transform.position.y) : 2.2f;
            var sph = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var col = sph.GetComponent<Collider>(); if (col != null) Destroy(col);
            var mat = Materials.Unlit(new Color(FlashRed.r, FlashRed.g, FlashRed.b, 0.6f * fs));
            var r = sph.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sph.transform.position = tv.transform.position + Vector3.up * H * 0.5f;
            float dur = 0.18f * (float)PuzzleCloseup.Stretch;
            for (float t = 0; t < dur && sph != null; t += Time.deltaTime)
            {
                float k = t / dur;
                sph.transform.localScale = Vector3.one * H * 1.2f * (reduce ? 1f : 0.8f + 0.4f * k);
                Materials.SetBase(mat, new Color(FlashRed.r, FlashRed.g, FlashRed.b, 0.6f * fs * (1 - k) * (1 - k)));
                yield return null;
            }
            if (sph != null) Destroy(sph);
            Destroy(mat);
        }

        // The numbers of the two puzzle beats (ShowEvents): the crush's big red number with its caption, the holder's red
        // "-30%" flinch with the HP actually lost under it.
        void PuzzleNumber(BattleEvent e, CharacterView v)
        {
            if (e.Puzzle == PuzzleBeat.Crush)
            {
                Vfx.I.Number(NumberAnchor(e.Unit, v), Ui.Fmt(e.Amount), PuzzleRed, 1.6f * 1.3f, Relics.PuzzleName, new Color(1f, 0.55f, 0.45f));
                Debug.Log($"SBPUZZLE crush target={e.Unit.Template.Id} dealt={e.Amount} hp={e.Unit.Hp}/{e.Unit.MaxHp}");
            }
            else if (e.Puzzle == PuzzleBeat.Price)
            {
                if (v.Hero != null) v.Hero.Hit(false); else v.Hit(true);   // the flinch (Hit_Chest on the UBC set), never a block or roll
                Vfx.I.Number(NumberAnchor(e.Unit, v), "-30%", PuzzleRed, 1.15f, $"-{Ui.Fmt(e.Amount)} HP", new Color(1f, 0.6f, 0.5f));
                Debug.Log($"SBPUZZLE price holder={e.Unit.Template.Id} lost={e.Amount} hp={e.Unit.Hp}/{e.Unit.MaxHp}");
            }
        }
    }
}
