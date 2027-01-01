// Loads the CC0 Quaternius hero models (StreamingAssets/Models/*.glb, prepared by
// unity/Tools~/models) at runtime with glTFast and builds each hero as the web game does
// (three3d.mjs buildRigged): borrowed body parts, shaved/bald heads, recolours from art.js LOOKS,
// height, the code-built kit with equipped-gear visuals (Core.KitBuilder + KitAssembler),
// proportions, and the clips (base clips plus the retargeted CC0 UAL spell/hit/death clips),
// chosen per hero (Core.AnimStyle). If glTFast isn't installed or a model fails to load,
// CharacterView keeps its placeholder figure.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    // A built hero with its animation controller (three3d.mjs makeAnim). Plays either legacy
    // Animation clips (the CC0 GLB heroes, and imported hero prefabs that bring their own clips) or,
    // for imported hero prefabs with a Humanoid avatar, Animator states built by the art import tool
    // (Editor/Art/HeroImportPipeline): one state per battle state in Core.HeroClips, where loops and
    // the return to Idle live in the controller.
    public sealed class HeroModel
    {
        public GameObject Root;
        public Animation Anim;
        public float Height;
        public AnimStyle Style;
        readonly Animator _animator;
        // Skeleton-library heroes (Core.RigProfiles): Humanoid clips on a runtime avatar, mixed by HumanoidRig.
        readonly HumanoidRig _hr;
        public HumanoidRig Humanoid => _hr;
        public float Tempo = 1f;   // gait tempo on walk and run (HumanoidRig.Gait)
        readonly Dictionary<string, string> _names = new Dictionary<string, string>(); // short name -> state name
        readonly Dictionary<string, float> _lengths = new Dictionary<string, float>();
        static readonly int SpeedParam = Animator.StringToHash("Speed");
        int _strikeN;

        public HeroModel(GameObject root, Animation anim, float height, AnimStyle style, IDictionary<string, string> aliases = null)
        {
            Root = root; Anim = anim; Height = height; Style = style;
            // Short names: "Armature|Sword_Idle.001" -> "Sword_Idle" (Blender suffixes renamed clips; lookups use plain names).
            if (anim != null) foreach (AnimationState s in anim) { var shortName = System.Text.RegularExpressions.Regex.Replace(s.name.Split('|').Last(), @"\.\d{3}$", ""); if (!_names.ContainsKey(shortName)) _names[shortName] = s.name; }
            // Canonical battle-state names (Core.HeroClips) pointing at the file's own clip names.
            if (aliases != null) foreach (var kv in aliases) { var clip = kv.Value.Split('|').Last(); if (_names.TryGetValue(clip, out var st)) _names[kv.Key] = st; }
            Idle(0);
        }

        // Skeleton-library hero: clip names are the baked Humanoid clips' names, plus the canonical aliases.
        public HeroModel(GameObject root, HumanoidRig rig, float height, AnimStyle style, IDictionary<string, string> aliases = null)
        {
            Root = root; _hr = rig; Height = height; Style = style;
            foreach (var n in rig.Library.Keys) _names[n] = n;
            if (aliases != null) foreach (var kv in aliases) { var clip = kv.Value.Split('|').Last(); if (_names.TryGetValue(clip, out var st)) _names[kv.Key] = st; }
            Tempo = rig.Gait.Tempo;
            Idle(0);
        }

        // Animator-driven hero: states[name] = the controller state that plays for battle state `name`.
        public HeroModel(GameObject root, Animator animator, IDictionary<string, string> states, IDictionary<string, float> lengths, float height, AnimStyle style)
        {
            Root = root; _animator = animator; Height = height; Style = style;
            foreach (var kv in states) _names[kv.Key] = kv.Value;
            if (lengths != null) foreach (var kv in lengths) _lengths[kv.Key] = kv.Value;
            Idle(0);
        }

        public bool Has(string name) => name != null && _names.ContainsKey(name);
        string IdleName => Has(Style.Idle) ? Style.Idle : _names.Keys.FirstOrDefault(n => n.StartsWith("Idle", StringComparison.Ordinal));
        public float Length(string name) => !Has(name) ? 0 : _hr != null ? _hr.Length(_names[name]) : _animator != null ? (_lengths.TryGetValue(name, out var l) ? l : 0.6f) : Anim[_names[name]].length;

        // Crossfade to `name`: loops when loop; otherwise plays once and returns to idle (or holds
        // the last frame with clamp, e.g. deaths). With an Animator the controller decides looping.
        public bool Play(string name, bool loop = false, float fade = 0.18f, float speed = 1f, bool clamp = false)
        {
            Posed = false;
            if (!Has(name)) return false;
            if (_hr != null)
            {
                SetCurrent(name);
                if (loop) _loopSpeed[_names[name]] = speed;
                (string, float)? q = !loop && !clamp && IdleName != null && IdleName != name ? (_names[IdleName], IdleLoopSpeed) : ((string, float)?)null;
                return _hr.Play(_names[name], loop, fade, speed, clamp, loop && Ambient(_names[name]), q);
            }
            if (_animator != null)
            {
                if (!_animator.isActiveAndEnabled) return false;
                _animator.SetFloat(SpeedParam, speed);
                _animator.CrossFadeInFixedTime(_names[name], fade, 0, 0f);
                return true;
            }
            if (Anim == null) return false;
            SetCurrent(name);
            var st = Anim[_names[name]];
            st.wrapMode = loop ? WrapMode.Loop : clamp ? WrapMode.ClampForever : WrapMode.Once;
            st.speed = speed;
            if (loop) _loopSpeed[st.name] = speed;
            st.time = 0;
            Anim.CrossFade(st.name, fade);
            if (!loop && !clamp && IdleName != null && IdleName != name)
            {
                var q = Anim.CrossFadeQueued(_names[IdleName], 0.22f, QueueMode.CompleteOthers);
                q.wrapMode = WrapMode.Loop; q.speed = IdleLoopSpeed; _loopSpeed[_names[IdleName]] = IdleLoopSpeed;
            }
            return true;
        }
        public string Current => _current;   // the clip last started with Play (the beat tour logs it)
        SpringBones _springs; bool _springsLooked;
        // the clip last started also tells the hero's spring bones whether he is dying or defeated (SpringSolver.Lying, L364)
        void SetCurrent(string name)
        {
            _current = name;
            if (!_springsLooked) { _springs = Root != null ? Root.GetComponentInChildren<SpringBones>(true) : null; _springsLooked = _springs != null; if (_springsLooked && _menu) _springs.SetMenu(true); }
            if (_springs != null) _springs.SetLying(LyingClip(name) || _names.TryGetValue(name, out var c) && LyingClip(c));
            if (_springs != null) _springs.SetStriking(StrikeClip(name) || _names.TryGetValue(name, out var s) && StrikeClip(s));
        }
        // shown on a menu (CharacterView.OnMenu): told to the spring bones, for SpringRig.MenuPose
        bool _menu;
        public void SetMenu(bool on)
        {
            _menu = on;
            if (!_springsLooked) { _springs = Root != null ? Root.GetComponentInChildren<SpringBones>(true) : null; _springsLooked = _springs != null; }
            if (_springs != null) _springs.SetMenu(on);
        }
        // a strike or an ult: SpringRig.StrikeFold folds a fan out of the sword arm's way (L367)
        static bool StrikeClip(string n) => n != null && (n.StartsWith("Sword_Attack", StringComparison.Ordinal) || n.StartsWith("Ult_", StringComparison.Ordinal));
        static bool LyingClip(string n) => n != null && (n.StartsWith("Death", StringComparison.Ordinal) || n.StartsWith("Defeat", StringComparison.Ordinal));
        string _current; bool _frozen; readonly Dictionary<AnimationState, float> _frozenSpeeds = new Dictionary<AnimationState, float>();

        // Normalized time of the clip last started with Play (time-based: identical at any frame rate).
        public float CurrentNormalized
        {
            get
            {
                if (_hr != null) return _current == null ? 1f : _hr.Normalized;
                if (_animator != null) return _animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                if (Anim == null || _current == null || !Has(_current)) return 1f;
                var st = Anim[_names[_current]];
                return st == null ? 1f : st.length > 0 ? st.time / st.length : 1f;
            }
        }

        // Waits (scaled time) until the current clip reaches normalized time t, or maxSeconds pass.
        public IEnumerator WaitNormalized(float t, float maxSeconds)
        {
            for (float w = 0; w < maxSeconds && CurrentNormalized < t; w += Time.deltaTime) yield return null;
        }

        // Hit-stop starts on the exact contact time (MECHANICS.md 4.1): the clip last started is set to normalized t, so the
        // held pose is the same at 30, 60 and 120 fps (WaitNormalized returns up to one frame past it).
        public void SnapNormalized(float t)
        {
            if (_current == null || !Has(_current)) return;
            if (_hr != null) { if (_hr.Normalized < 1f) _hr.SetNormalized(Mathf.Clamp(t, 0f, 0.999f)); return; }
            if (_animator != null || Anim == null) return;
            var st = Anim[_names[_current]]; if (st != null && st.enabled) st.time = Mathf.Clamp01(t) * st.length;
        }
        // Hit-stop: holds the pose (every playing clip at speed 0), then resumes at the speeds it had.
        public void SetFrozen(bool on)
        {
            if (on == _frozen) return;
            _frozen = on;
            if (_hr != null) { _hr.Frozen = on; return; }
            if (_animator != null) { _animator.speed = on ? 0f : 1f; return; }
            if (Anim == null) return;
            if (on) { _frozenSpeeds.Clear(); foreach (AnimationState s in Anim) if (s.enabled) { _frozenSpeeds[s] = s.speed; s.speed = 0f; } }
            else { foreach (var kv in _frozenSpeeds) if (kv.Key != null) kv.Key.speed = kv.Value; _frozenSpeeds.Clear(); }
        }

        // Idle, Ready and Stunned loops stay at 1x at every battle speed (MECHANICS.md 3.1): battle speed
        // scales Time.timeScale, so those loops play at their own speed divided by it. Actions still speed up.
        readonly Dictionary<string, float> _loopSpeed = new Dictionary<string, float>();
        float IdleLoopSpeed => Style.Titan ? 0.7f : Style.IdleSpeed;
        bool Ambient(string stateName)
        {
            foreach (var n in new[] { IdleName, Style.Ready, "Crouch_Idle_Loop" })
                if (n != null && Has(n) && stateName.StartsWith(_names[n], StringComparison.Ordinal)) return true;
            return false;
        }
        public void Tick()
        {
            if (_frozen || Anim == null || _animator != null) return;
            float ts = Time.timeScale; if (ts <= 0.01f) return;
            foreach (AnimationState s in Anim)
            {
                if (!s.enabled || s.wrapMode != WrapMode.Loop || !Ambient(s.name)) continue;
                var key = s.name.Replace(" - Queued Clone", "");
                if (_loopSpeed.TryGetValue(key, out var b)) s.speed = b / ts;
            }
        }

        // The unit's turn starts: blend into the family's combat stance (or idle at 1.1x).
        public void Ready()
        {
            var n = Style.Ready != null && Has(Style.Ready) ? Style.Ready : null;
            if (n == null) { var i = IdleName; if (i != null) Play(i, true, 0.15f, IdleLoopSpeed * 1.1f); return; }
            bool pose = n.EndsWith("_Enter", StringComparison.Ordinal);
            Play(n, !pose, 0.15f, 1f, pose);
        }

        bool _idlePhased;
        public void Idle(float fade = 0.25f)
        {
            var n = IdleName; if (n == null) return;
            Play(n, true, fade, IdleLoopSpeed);
            // First idle starts at a random phase (MECHANICS.md 5), so neighbours don't breathe together.
            if (!_idlePhased && _hr != null) { _idlePhased = true; _hr.SetNormalized(UnityEngine.Random.value); }
            if (!_idlePhased && _animator == null && Anim != null) { _idlePhased = true; var st = Anim[_names[n]]; if (st != null) st.time = UnityEngine.Random.value * st.length; }
        }
        // Plays `name` from `fromT` (normalized) at `speed` (negative = backwards), holding when done.
        public bool PlayFrom(string name, float fromT, float speed)
        {
            Posed = false;
            if (_hr != null && Has(name)) { SetCurrent(name); return _hr.PlayFrom(_names[name], fromT, speed); }
            if (Anim == null || !Has(name)) return false;
            SetCurrent(name);
            var st = Anim[_names[name]];
            st.wrapMode = WrapMode.ClampForever; st.speed = speed; st.time = Mathf.Clamp01(fromT) * st.length;
            Anim.CrossFade(st.name, 0.08f);
            return true;
        }
        // Stunned: a dazed, slumped loop (crouched idle, slowed) until the next action or Idle.
        public bool Stunned() => Has("Crouch_Idle_Loop") && Play("Crouch_Idle_Loop", true, 0.15f, 0.55f);

        // Guard against a light hit (Defense role, shields).
        public bool Block() => Style.Block != null && Has(Style.Block) && Play(Style.Block, false, 0.06f, 1.4f);
        // The losing side's survivors (held pose or slow loop).
        public void Defeat() { if (Style.Defeat != null && Has(Style.Defeat)) Play(Style.Defeat, Style.Defeat.EndsWith("_Loop"), 0.3f, Style.DefeatSpeed, !Style.Defeat.EndsWith("_Loop")); else Idle(0.3f); }
        // The strike clips rotate; each plays at its own pace (Impact.ClipSpeed) and LastStrike names the one that plays,
        // so the attack waits for that clip's contact frame (Impact.ImpactFor), not a family guess.
        public string LastStrike { get; private set; }
        public string PeekStrike() { var list = Style.Strike.Where(Has).ToArray(); return list.Length > 0 ? list[_strikeN % list.Length] : "Sword_Slash"; }
        public float Strike(float speed = 1f)
        {
            var list = Style.Strike.Where(Has).ToArray();
            var n = list.Length > 0 ? list[_strikeN++ % list.Length] : "Sword_Slash";
            LastStrike = n;
            speed *= (float)Impact.SpeedOf(n);
            Play(n, false, 0.1f, speed); return Length(n) / Mathf.Max(0.1f, speed);
        }
        // ult: the third skill or an all-enemies skill; plays the hero's ultimate cast if it has one.
        public float Cast(bool support, bool ult = false)
        {
            var n = support && Has(Style.Support) ? Style.Support : ult && Has(Style.Ult) ? Style.Ult : Has(Style.Cast) ? Style.Cast : "Gun_Shoot";
            Play(n, false, 0.12f); return Length(n);
        }
        // The hero's own clip for skill index `skill` (0-based), if it has one (Core.HeroClips Skill_<n>).
        public bool HasSkill(int skill) => skill >= 0 && Has($"Skill_{skill + 1}");
        public float Skill(int skill)
        {
            var n = $"Skill_{skill + 1}";
            if (!Has(n)) return -1;
            Play(n, false, 0.1f); return Length(n);
        }
        public void Hit(bool big)
        {
            if (Style.Titan)
            {
                // The HD Titan's own flinch and heavy stagger; the old stand-in's single HitReact.
                var own = (big ? Style.BigHit : Style.Hit).FirstOrDefault(Has);
                Play(own ?? (Has("HitReact") ? "HitReact" : "Idle"), false, 0.1f); return;
            }
            var list = big ? Style.BigHit : Style.Hit;
            Play(list.FirstOrDefault(Has) ?? "HitRecieve", false, 0.08f);
        }
        public bool Roll() => Has("Roll") && Play("Roll", false, 0.1f, 1.5f);
        public bool Die() { var n = Style.Death.FirstOrDefault(Has); return n != null && Play(n, false, 0.12f, 1f, true); }
        public void Win() { if (Style.WinHold) Play(Style.Win, false, 0.25f, Style.WinSpeed, true); else Play(Style.Win, true, 0.25f, Style.WinSpeed); }
        public void Run(bool back = false) => Play(back && Has("Run_Back") ? "Run_Back" : "Run", true, 0.15f, (back ? 1.5f : 1.4f) * Tempo);
        // Travel at a matched play speed (Core.Travel, motion audit 2026-12-04): forward for the run-in; back = the run home as
        // a backpedal (the run clip played backwards), never a forward jog sliding backwards. Tempo is the hero's gait.
        public void RunAt(float speed, bool back)
        {
            var n = back && Has("Run_Back") ? "Run_Back" : "Run";
            Play(n, true, 0.15f, (back ? -1f : 1f) * Mathf.Abs(speed) * Tempo);
        }
        // The file's own clip behind a battle-state name ("Run" -> "Jog_Fwd_Loop"), without Blender's path or suffix.
        public string ClipName(string state) => !_names.TryGetValue(state, out var st) ? null
            : System.Text.RegularExpressions.Regex.Replace(st.Split('|').Last().Replace(" - Queued Clone", ""), @"\.\d{3}$", "");

        // Seconds into `name`'s current cycle while it plays, else -1 (event crossings such as the Titan's footfalls).
        public float StateTime(string name)
        {
            if (!Has(name)) return -1f;
            if (_hr != null) return _hr.TimeOf(_names[name]);
            if (Anim == null) return -1f;
            var st = Anim[_names[name]];
            return st == null || !st.enabled ? -1f : st.time;
        }

        // A frozen frame of `name` at normalized time t (screenshot tour): exact, whatever the frame rate.
        // True after Pose (a frozen frame for a screenshot) until the next Play: layers that ease in (StanceLayer) show their
        // settled state then, as the game would after the ease (the clip tour shot frames 2 frames after posing).
        public bool Posed { get; private set; }
        public bool Pose(string name, float t)
        {
            Posed = true;
            if (!Has(name)) return false;
            SetCurrent(name);
            if (_hr != null) { _hr.Pose(_names[name], t); return true; }
            if (Anim == null) return false;
            Anim.Stop();
            var st = Anim[_names[name]];
            st.enabled = true; st.weight = 1f; st.speed = 0f; st.wrapMode = WrapMode.ClampForever; st.time = Mathf.Clamp01(t) * st.length;
            Anim.Sample();
            return true;
        }

        // Takes over from `other`, the same hero's other model: the same clip at the same moment, so the swap doesn't jump.
        public void CopyPoseFrom(HeroModel other)
        {
            if (other?._current == null || !Has(other._current)) return;
            float t = Mathf.Repeat(other.CurrentNormalized, 1f);
            _idlePhased = true;
            if (other._current == IdleName) Idle(0f); else Play(other._current, false, 0f);
            if (_hr != null) _hr.SetNormalized(t);
            else if (Anim != null && _animator == null) { var st = Anim[_names[_current]]; if (st != null) st.time = t * st.length; }
            SampleNow();
        }

        // The first frame shown after a build: the current clip applied now.
        public void SampleNow()
        {
            if (_hr != null) _hr.Evaluate(0f);
            else if (Anim != null) Anim.Sample();
        }
    }

    public static class HeroModels
    {
        public static bool Available
        {
            get
            {
#if SB_GLTFAST
                return true;
#else
                return false;
#endif
            }
        }

#if SB_GLTFAST
        sealed class Library
        {
            public GLTFast.GltfImport Gltf; public Transform Prototype; public float HeadY = 1.55f;
            public List<AnimationClip> Ual; public bool Failed;
        }
        static readonly Dictionary<string, Library> _libs = new Dictionary<string, Library>();
        static Dictionary<string, List<UalClip>> _ualData;
        static GameObject _libRoot;

        // Load tracing ("SBMODEL ..." lines in the player log): the real models have never shown in a
        // build (step 4: every hero is the code-built stand-in) and nothing was logged, so each stage
        // of the load says what it got.
        static void Trace(string msg) => Debug.Log("SBMODEL " + msg);

        // GLBs ship packed (prepare-models.mjs writes NAME.glbz; a ".gz" name is un-gzipped by Android's packaging): Unity stores every
        // StreamingAssets file uncompressed in the APK, so this cuts the models' share of the download to about a third.
        // A .glb read tries the .glbz first and unpacks it (ModelPack.Open), then falls back to a plain .glb.
        static IEnumerator ReadBytes(string file, Action<byte[]> done)
        {
            if (file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
            {
                byte[] gz = null;
                yield return ReadRaw(file + "z", b => gz = b, false);
                if (gz != null)
                {
                    // Unpack on a worker thread (plain byte work, about 1.4 MB out per hero): on the
                    // main thread it was one of the steps behind the team-screen hitches (performance review #4).
                    byte[] plain = null; double ms = 0;
                    var job = System.Threading.Tasks.Task.Run(() => { var sw = System.Diagnostics.Stopwatch.StartNew(); var o = ModelPack.Open(gz); ms = sw.Elapsed.TotalMilliseconds; return o; });
                    while (!job.IsCompleted) yield return null;
                    if (job.IsFaulted) Debug.LogWarning($"Sigilbound: couldn't unpack {file}z: {job.Exception?.GetBaseException().Message}");
                    else plain = job.Result;
                    if (plain != null) { Trace($"read {file}z: {gz.Length} -> {plain.Length} bytes, unpacked in {ms:0} ms on a worker"); done(plain); yield break; }
                }
            }
            yield return ReadRaw(file, done, true);
        }

        // At most one heavy main-thread step (an image decode or a texture upload) per frame across every
        // loader. A team, a stage's Hollow enemies and the Titan preload together; their decodes used to land
        // in the same frame after the glTF parses finished (performance review #4: 0.1-0.2 s per hero).
        static int _heavyFrame = -1;
        static IEnumerator HeavySlot()
        {
            while (_heavyFrame == Time.frameCount) yield return null;
            _heavyFrame = Time.frameCount;
            PerfLog.Loading(); // a load is under way: no unload now (PerfPolicy.UnloadNow)
        }

        static IEnumerator ReadRaw(string file, Action<byte[]> done, bool trace)
        {
            var path = Path.Combine(Application.streamingAssetsPath, "Models", file);
            byte[] data = null;
            if (path.Contains("://")) // Android: inside the APK
            {
                using (var req = UnityWebRequest.Get(path))
                {
                    yield return req.SendWebRequest();
                    if (req.result == UnityWebRequest.Result.Success) data = req.downloadHandler.data;
                }
            }
            else if (File.Exists(path)) data = File.ReadAllBytes(path);
            if (trace) Trace($"read {file}: {(data == null ? "MISSING at " + path : data.Length + " bytes")}");
            done(data);
        }

        // ---------- shared loads ----------
        // Shared, once-only loads (a base model, the UAL clips, the baked index) run on a loader that
        // lives for the whole game, and every hero just waits for them. They used to run inside the
        // first hero's own coroutine: when that hero's figure was destroyed mid-load (any screen
        // change: intro -> home -> battle), Unity silently stopped the coroutine, the model stayed
        // "loading" forever, and every later hero waited on it and kept its stand-in. That is why no
        // real model ever showed in the Unity builds, with nothing in the log.
        sealed class Loader : MonoBehaviour { void Update() => TickUnload(); }
        static Loader _loader;
        static readonly Dictionary<string, bool> _jobs = new Dictionary<string, bool>(); // key -> finished

        // Public for models loaded beside the heroes (Hell's Puzzle).
        public static IEnumerator Shared(string key, Func<IEnumerator> work)
        {
            if (!_jobs.ContainsKey(key))
            {
                _jobs[key] = false;
                if (_loader == null)
                {
                    var go = new GameObject("HeroModelLoader"); UnityEngine.Object.DontDestroyOnLoad(go);
                    _loader = go.AddComponent<Loader>();
                }
                _loader.StartCoroutine(RunJob(key, work()));
            }
            while (_jobs.TryGetValue(key, out var finished) && !finished) yield return null;
        }

        // Steps the job (and the steps it waits on) by hand, so an exception anywhere ends it with a
        // warning instead of leaving every waiting hero hanging.
        static IEnumerator RunJob(string key, IEnumerator work)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(work);
            while (stack.Count > 0)
            {
                object current;
                try
                {
                    if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                    current = stack.Peek().Current;
                }
                catch (Exception e) { Debug.LogWarning($"Sigilbound: loading {key} failed: {e}"); break; }
                if (current is IEnumerator nested) { stack.Push(nested); continue; }
                yield return current;
            }
            _jobs[key] = true;
        }

        static IEnumerator EnsureLibrary(string baseModel) => Shared("lib:" + baseModel, () => LoadLibrary(baseModel));
        static IEnumerator EnsureUal() => Shared("ual", LoadUal);
        static IEnumerator EnsureBakedIndex() => Shared("baked-index", LoadBakedIndex);
        static Library Lib(string baseModel) => _libs.TryGetValue(baseModel, out var l) ? l : null;

        // Loads a base model once: the parsed glTF (instantiated per unit) and a hidden prototype
        // instance that other heroes borrow body parts from.
        static IEnumerator LoadLibrary(string baseModel)
        {
            var lib = new Library();
            byte[] bytes = null;
            yield return ReadBytes(Looks.Files[baseModel], b => bytes = b);
            if (bytes != null)
            {
                lib.Gltf = new GLTFast.GltfImport(null, null, new SigilMaterialGenerator());
                var load = lib.Gltf.LoadGltfBinary(bytes, null, new GLTFast.ImportSettings { AnimationMethod = GLTFast.AnimationMethod.Legacy, GenerateMipMaps = false });
                float t0 = Time.realtimeSinceStartup;
                while (!load.IsCompleted) yield return null;
                Trace($"lib {baseModel}: parsed={(!load.IsFaulted && load.Result)} in {Time.realtimeSinceStartup - t0:0.0}s {load.Exception?.GetBaseException().Message}");
                if (load.IsFaulted || !load.Result) lib.Failed = true;
                else
                {
                    if (_libRoot == null) { _libRoot = new GameObject("HeroLibrary"); UnityEngine.Object.DontDestroyOnLoad(_libRoot); _libRoot.SetActive(false); }
                    var proto = new GameObject(baseModel).transform; proto.SetParent(_libRoot.transform, false);
                    var inst = lib.Gltf.InstantiateMainSceneAsync(proto);
                    while (!inst.IsCompleted) yield return null;
                    Trace($"lib {baseModel}: prototype={(!inst.IsFaulted && inst.Result)} children={proto.childCount} {inst.Exception?.GetBaseException().Message}");
                    lib.Prototype = proto;
                    var head = BodyShaper.Find(proto, "Head");
                    if (head != null) lib.HeadY = proto.InverseTransformPoint(head.position).y;
                }
            }
            else lib.Failed = true;
            if (lib.Failed) Debug.LogWarning($"Sigilbound: couldn't load {Looks.Files[baseModel]}");
            _libs[baseModel] = lib;
        }

        static IEnumerator LoadUal()
        {
            byte[] bytes = null;
            var path = Path.Combine(Application.streamingAssetsPath, "Models", "anims_ual.json");
            if (path.Contains("://")) { using (var req = UnityWebRequest.Get(path)) { yield return req.SendWebRequest(); if (req.result == UnityWebRequest.Result.Success) bytes = req.downloadHandler.data; } }
            else if (File.Exists(path)) bytes = File.ReadAllBytes(path);
            if (bytes == null) yield break;
            try { _ualData = UalClips.Parse(System.Text.Encoding.UTF8.GetString(bytes)); }
            catch (Exception e) { Debug.LogWarning("Sigilbound: anims_ual.json unreadable: " + e.Message); }
        }

        // Legacy clips from the retargeted UAL data, with paths relative to the Animation component.
        // The UAL tracks use three.js node names, which drop the dots ("UpperLegL", "FootL"); the
        // Unity bones keep them ("UpperLeg.L"). Bones are matched both ways: matching only the exact
        // name bound just the dot-free bones (hips, spine, head), so in spells the arms, legs and the
        // root-parented feet never moved and the legs stretched into stilts.
        // Position tracks are applied as motion relative to the bone's rest position (from the
        // untouched library prototype): the hooded data puts Body at about twice its rest height,
        // which floated hooded heroes about a metre while casting.
        static List<AnimationClip> BuildUal(string baseModel, Transform animRoot)
        {
            var src = UalClips.SourceFor(baseModel);
            if (_ualData == null || src == null || !_ualData.TryGetValue(src, out var clips)) return new List<AnimationClip>();
            var paths = new Dictionary<string, string>();
            void Index(Transform t, string p)
            {
                foreach (Transform c in t)
                {
                    var cp = p.Length == 0 ? c.name : p + "/" + c.name;
                    if (!paths.ContainsKey(c.name)) paths[c.name] = cp;
                    var bare = c.name.Replace(".", "");
                    if (!paths.ContainsKey(bare)) paths[bare] = cp;
                    Index(c, cp);
                }
            }
            Index(animRoot, "");
            var proto = Lib(baseModel)?.Prototype;
            Vector3? Rest(string bone)
            {
                if (proto == null) return null;
                foreach (var t in proto.GetComponentsInChildren<Transform>(true))
                    if (t.name == bone || t.name.Replace(".", "") == bone) return t.localPosition;
                return null;
            }
            var outp = new List<AnimationClip>();
            foreach (var c in clips)
            {
                var clip = new AnimationClip { name = c.Name, legacy = true, frameRate = (float)c.Fps };
                foreach (var tr in c.Rotations)
                {
                    if (!paths.TryGetValue(tr.Key, out var path)) continue;
                    var cx = new AnimationCurve(); var cy = new AnimationCurve(); var cz = new AnimationCurve(); var cw = new AnimationCurve();
                    Quaternion prev = Quaternion.identity;
                    for (int i = 0; i < c.Frames; i++)
                    {
                        float t = i / (float)c.Fps; var v = tr.Value;
                        var q = new Quaternion(v[i * 4], -v[i * 4 + 1], -v[i * 4 + 2], v[i * 4 + 3]); // three.js -> Unity (mirror X)
                        if (i > 0 && Quaternion.Dot(prev, q) < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        prev = q;
                        cx.AddKey(t, q.x); cy.AddKey(t, q.y); cz.AddKey(t, q.z); cw.AddKey(t, q.w);
                    }
                    clip.SetCurve(path, typeof(Transform), "localRotation.x", cx); clip.SetCurve(path, typeof(Transform), "localRotation.y", cy);
                    clip.SetCurve(path, typeof(Transform), "localRotation.z", cz); clip.SetCurve(path, typeof(Transform), "localRotation.w", cw);
                }
                foreach (var tr in c.Positions)
                {
                    if (!paths.TryGetValue(tr.Key, out var path)) continue;
                    var px = new AnimationCurve(); var py = new AnimationCurve(); var pz = new AnimationCurve();
                    var v = tr.Value;
                    // Offset so the clip's first frame sits at the bone's rest position (Unity space: X mirrored).
                    var rest = Rest(tr.Key);
                    var off = rest.HasValue ? rest.Value - new Vector3(-v[0], v[1], v[2]) : Vector3.zero;
                    for (int i = 0; i < c.Frames; i++) { float t = i / (float)c.Fps; px.AddKey(t, -v[i * 3] + off.x); py.AddKey(t, v[i * 3 + 1] + off.y); pz.AddKey(t, v[i * 3 + 2] + off.z); }
                    clip.SetCurve(path, typeof(Transform), "localPosition.x", px); clip.SetCurve(path, typeof(Transform), "localPosition.y", py); clip.SetCurve(path, typeof(Transform), "localPosition.z", pz);
                }
                clip.EnsureQuaternionContinuity();
                outp.Add(clip);
            }
            return outp;
        }

        // The hero's close-up model under `parent` (HasCloseUp); done(null) if it can't be built, and the page keeps the ordinary one.
        public static IEnumerator BuildCloseUp(Unit unit, Transform parent, Action<HeroModel> done) => BuildHd(unit, HeroArt.Body(unit.Template.Id), parent, done, detail: true);

        // Builds a hero under `parent`. Calls done(null) if it can't.
        public static IEnumerator Build(Unit unit, GearLook gear, Transform parent, Action<HeroModel> done)
        {
            bool titan = unit.Titan;
            string id = unit.Template.Id;
            var look = titan ? null : Looks.Of(id);
            string baseModel = titan ? "titan" : look.Base;
            var body = titan ? new BodySpec() : HeroArt.Body(id);
            var kit = titan ? new Dictionary<string, object>() : HeroArt.Kit(id);
            bool hollow = !unit.Ally && !unit.Rival && !titan;
            var parts = new Dictionary<string, string>(body.Parts);
            if (kit.TryGetValue("robe", out var robe) && (robe as string) == "long" && !parts.ContainsKey("legs")) parts["legs"] = "none"; // a long robe replaces the legs

            // A free-path hero baked in Blender (Tools~/blenderforge/quat.py) replaces the runtime build
            // for that hero (not its Hollow enemy copy, nor the Titan); anything missing falls back below.
            Trace($"build {id} base={baseModel} hollow={hollow}");
            if (titan)
            {
                // The high-detail Titan (heroes_hd/SB_Hero_<TitanSpec.Model>_HD.glb, from titan.json), else the old stone yeti below.
                yield return EnsureHdIndex();
                string tid = TitanSpec.Current.Model;
                if (_hd != null && _hd.Contains(tid))
                {
                    HeroModel hd = null;
                    yield return BuildHd(unit, new BodySpec(), parent, m => hd = m, tid, false, true);
                    Trace($"hd titan: {(hd != null ? "ok" : "FAILED, falling back")}");
                    if (hd != null) { done(hd); yield break; }
                }
            }
            if (!titan && hollow)
            {
                // Hollow copies use the hero's high-detail model too (PLAN step 58), darkened and crimson-lit.
                yield return EnsureHdIndex();
                if (_hd != null && _hd.Contains(id))
                {
                    HeroModel hd = null;
                    yield return BuildHd(unit, body, parent, m => hd = m, null, true);
                    Trace($"hd hollow {id}: {(hd != null ? "ok" : "FAILED, falling back")}");
                    if (hd != null) { done(hd); yield break; }
                }
            }
            if (!titan && !hollow)
            {
                yield return EnsureBakedIndex();
                // A high-detail hero (phase F, blenderforge/ubc.py) wins over the free-path bake.
                yield return EnsureHdIndex();
                if (_hd != null && _hd.Contains(id))
                {
                    HeroModel hd = null;
                    yield return BuildHd(unit, body, parent, m => hd = m);
                    Trace($"hd {id}: {(hd != null ? "ok" : "FAILED, falling back")}");
                    if (hd != null) { done(hd); yield break; }
                }
                bool isBaked = _baked != null && _baked.Contains(id);
                Trace($"baked index: {(_baked == null ? "none" : string.Join(",", _baked))}; {id} baked={isBaked}");
                if (isBaked)
                {
                    HeroModel built = null;
                    yield return BuildBaked(unit, look, body, parent, m => built = m);
                    Trace($"baked {id}: {(built != null ? "ok" : "FAILED, falling back")}");
                    if (built != null) { done(built); yield break; }
                }
            }

            yield return EnsureLibrary(baseModel);
            foreach (var src in parts.Values.Where(v => v != "none" && v != baseModel).Distinct()) yield return EnsureLibrary(src);
            yield return EnsureUal();
            var lib = Lib(baseModel);
            if (lib == null || lib.Failed || parent == null) { Trace($"build {id}: no library (failed={lib?.Failed}, parent={(parent != null)})"); done(null); yield break; }

            var holder = new GameObject("Model").transform;
            holder.SetParent(parent, false);
            holder.localPosition = BuildAway; // out of sight while it instantiates (no bind pose on screen; see Reveal)
            var inst = lib.Gltf.InstantiateMainSceneAsync(holder);
            while (!inst.IsCompleted) yield return null;
            if (inst.IsFaulted || !inst.Result || holder == null) { Trace($"build {id}: instantiate failed {inst.Exception?.GetBaseException().Message}"); if (holder) UnityEngine.Object.Destroy(holder.gameObject); done(null); yield break; }
            holder.localPosition = Vector3.zero;

            var bones = new Dictionary<string, Transform>();
            foreach (var t in holder.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            if (!titan)
            {
                BodyShaper.TagParts(holder, baseModel);
                var protos = _libs.Where(kv => kv.Value.Prototype != null).ToDictionary(kv => kv.Key, kv => kv.Value.Prototype);
                BodyShaper.SwapParts(holder, baseModel, parts, bones, protos);
                // The code-built sword replaces the hooded model's own; packs go under capes and backpieces.
                if (bones.TryGetValue("Sword", out var sword)) sword.gameObject.SetActive(false);
                bool packOff = kit.ContainsKey("cape") || (kit.TryGetValue("pack", out var pk) && pk is bool pb && !pb) || kit.ContainsKey("back");
                if (packOff && bones.TryGetValue("Backpack", out var pack)) pack.gameObject.SetActive(false);
            }
            // Rest positions for the character shader's detail textures (before anything moves).
            foreach (var smr0 in holder.GetComponentsInChildren<SkinnedMeshRenderer>(true)) CharacterLook.WriteRestPositions(smr0, holder);
            Recolour(holder, baseModel, look, body, hollow, unit.El);

            // Height: head at 1.85 m (3.6 for the Titan) times the hero's build (three3d.mjs).
            float k = (titan ? 3.6f : 1.85f) / Mathf.Max(0.1f, lib.HeadY) * (float)body.H;
            holder.localScale = Vector3.one * k;
            foreach (var r in holder.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }

            // Fresnel rim in the element colour (red for Hollow enemies), as applyCharacterLook.
            var rim = hollow ? Palette.Hex("#ff3355") : Palette.Element(unit.El);
            if (!titan)
            {
                float hipY = bones.TryGetValue("Hips", out var hips) ? holder.InverseTransformPoint(hips.position).y : 0.9f;
                var sockets = KitBuilder.Build(id, hollow, gear, hipY);
                KitAssembler.Attach(holder, bones, sockets, $"{id}|{(hollow ? 1 : 0)}|{baseModel}|{gear?.Key ?? "-"}|{string.Join(",", parts.Select(p => p.Key + p.Value))}", rim);
                BodyShaper.ShapeBody(holder, bones, body);
            }
            else KitAssembler.Attach(holder, bones, KitBuilder.BuildTitan(unit.El), $"titan|{unit.El}", Color.black); // stone horns, brow, tusks, shards

            var anim = holder.GetComponentInChildren<Animation>();
            if (anim != null && !titan)
            {
                if (lib.Ual == null) lib.Ual = BuildUal(baseModel, anim.transform);
                foreach (var c in lib.Ual) anim.AddClip(c, c.name);
            }
            Trace($"build {id}: done, anim={(anim != null ? anim.GetClipCount() + " clips" : "none")}");
            done(Reveal(holder, new HeroModel(holder.gameObject, anim, (titan ? 4.7f : 2.3f) * (float)body.H, titan ? AnimStyle.TitanStyle : AnimStyle.For(id))));
        }

        // ---------- high-detail heroes (phase F) ----------
        static HashSet<string> _hd, _hdLod1, _hdLod2, _hdMat;
        // Figures on the battlefield at once (allies + the largest wave), set by the battle; 0 in menus (Core.HdLodRule).
        public static int Crowd;
        static Dictionary<string, string> _hdKtx; // hero id -> its KTX2 maps ("a" albedo, "n" normal, "m" mask, "o" AO)

        // The parsed high-detail models, by cache key (hero id, "|hollow" for enemy copies, "titan|<element>",
        // "|l1" for the LOD1 mesh (Low and Medium, and every Hollow enemy), and "|lo" on the Low tier, which loads no normal map).
        // Bounded (code review H1, performance review #1): an entry counts the figures built from it (HdRef);
        // entries no figure uses are kept up to HdIdleCap, least recently used first out, and an evicted entry
        // frees its glTF meshes, material and textures. Before this every hero ever shown stayed in memory
        // (about 24 MB each), which could get the game killed on 4-6 GB phones.
        sealed class HdEntry
        {
            public GLTFast.GltfImport Gltf; public Material Mat;
            public readonly List<Texture2D> Tex = new List<Texture2D>();
            public Mesh Full, Lod; // the LOD1 mesh (HdLod) put on each figure in place of the full one
            public int Live; public float Used;
            // When a figure last claimed it and has not yet counted itself in Live (BuildHd waits for a heavy-work frame
            // first): a claimed entry is never evicted for HdClaimSeconds (SBMODEL "hd corvan: FAILED", stage 12 gate).
            public float Claimed = -1000f;
        }
        static readonly Dictionary<string, HdEntry> _hdLibs = new Dictionary<string, HdEntry>();
        public const int HdIdleCap = 8;    // unused models kept for quick reuse (menu lineup, the next battle)
        const int HdIdleHardCap = 16;      // ...or this many when they were all used or preloaded just now
        const float HdRecentSeconds = 30f; // a preloaded model waits this long for its battle before it may go
        const float HdClaimSeconds = 10f;  // a model a figure is about to build from stays this long (CachePolicy.Holding)
        public static int HdCached => _hdLibs.Count;
        static float _lastUnload = -100f;

        // On every high-detail figure: tells the cache when the figure is gone.
        // True for a high-detail hero instance (built by BuildHd).
        public static bool IsHd(Transform holder) => holder != null && holder.GetComponentInChildren<HdRef>(true) != null;
        sealed class HdRef : MonoBehaviour
        {
            public string Key;
            void OnDestroy() => ReleaseHd(Key);
        }
        static void ReleaseHd(string key)
        {
            if (key != null && _hdLibs.TryGetValue(key, out var e)) { e.Live = Math.Max(0, e.Live - 1); e.Used = Time.unscaledTime; }
        }
        static int Tier => Quality.I != null ? Quality.I.Tier : 2;
        // Close-up models (Tools~/models/heroes_cu, SB_Hero_<id>_CU.*, listed in index_cu.txt): a second, far denser model of a hero with
        // the same skeleton, shown only by the hero page's close-up (App.HeroCamera asks, CharacterView.ShowCloseUp swaps it in). Battles,
        // line-ups and the full-body page keep the ordinary model. Low never loads one, and none is kept once its figure is gone.
        const string CloseUpSuffix = "|cu";
        static HashSet<string> _hdCloseUp;
        public static bool HasCloseUp(string id) => Available && _hdCloseUp != null && _hdCloseUp.Contains(id) && CloseUpRule.Allowed(Tier, SystemInfo.systemMemorySize, SystemInfo.maxTextureSize);
        // The LOD1 mesh (about 45% of the triangles, PLAN P2-2) on Low and Medium, and for Hollow enemies on every
        // tier (they stand farther from the camera). The LOD is part of the key, so a tier change never reuses a
        // model loaded at the other detail. Heroes without a LOD1 file load the full mesh under the "|l1" key.
        // detail: the hero page's close-up figure (CloseUpSuffix); one mesh, never on Low, so no LOD in its key.
        static string HdKey(string id, Element el, bool titan, bool hollow, bool detail = false)
        {
            if (detail) return id + CloseUpSuffix;
            string k = titan ? $"titan|{el}" : hollow ? id + "|hollow" : id; // the Titan's runes take its current element
            // LOD level by tier, enemy and crowd (Core.HdLodRule, step 154): a hero without that LOD file takes the next finer one.
            int level = HdLodRule.Level(Tier, hollow, titan, Crowd);
            if (_hdLod1 != null && _hdLod2 != null) level = HdLodRule.Available(level, _hdLod1.Contains(id), _hdLod2.Contains(id));
            if (level == 2) k += "|l2"; else if (level == 1 || (!titan && (hollow || Tier <= 1))) k += "|l1";
            return Tier == 0 ? k + "|lo" : k;
        }

        // Frees models no figure uses beyond the cap, then (at most every few seconds) unused assets
        // (leaked materials and textures included). Called after screen changes and when a battle ends or
        // starts; waits two frames so figures destroyed this frame have let go of their models.
        public static void TrimSoon()
        {
            if (_loader == null) { var go = new GameObject("HeroModelLoader"); UnityEngine.Object.DontDestroyOnLoad(go); _loader = go.AddComponent<Loader>(); }
            _loader.StartCoroutine(TrimLater());
        }
        static IEnumerator TrimLater() { yield return null; yield return null; Trim(true); }
        public static void Trim(bool unloadAssets)
        {
            EvictIdle();
            // The old behaviour (perf tour "before" pass): at once, a request inside 3 s of the last unload dropped.
            if (unloadAssets && _unloadAsked < 0 && (PerfLog.Spread || Time.unscaledTime - _lastUnload > 3f)) _unloadAsked = Time.unscaledTime;
            TickUnload();
        }
        // Step 149: Resources.UnloadUnusedAssets runs a full GC and marks every loaded object (11-44 ms on the CI runner,
        // 32 times in one smoke tour). It used to run in the frames right after every screen change and battle start, on
        // top of the arena rebuild and the figures' set-up. Now a request waits for a quiet moment (PerfPolicy.UnloadNow:
        // no battle being fought, no model loading, no screen change for 1.5 s; at most every 15 s). The Loader checks it
        // every frame; the time it took goes to an SBPERF unload line.
        static float _unloadAsked = -1f;
        static AsyncOperation _unloadOp; static long _unloadT0; static float _unloadWorst; static int _unloadFrames;
        internal static void TickUnload()
        {
            float now = Time.unscaledTime;
            if (_unloadOp != null)
            {
                _unloadFrames++; _unloadWorst = Mathf.Max(_unloadWorst, Time.unscaledDeltaTime * 1000f);
                if (!_unloadOp.isDone) return;
                Debug.Log($"SBPERF unload {PerfLog.Ms(_unloadT0):0.0} ms to done over {_unloadFrames} frames (longest frame {_unloadWorst:0} ms; {(PerfLog.Spread ? "quiet moment" : "at once")})");
                _unloadOp = null;
            }
            if (!PerfPolicy.UnloadNow(PerfLog.Spread, now, _unloadAsked, _lastUnload, PerfLog.LastScreenChange, PerfLog.LastLoad, PerfLog.BattleRunning())) return;
            _unloadAsked = -1f; _lastUnload = now;
            _unloadT0 = PerfLog.Now; _unloadWorst = 0; _unloadFrames = 0;
            _unloadOp = Resources.UnloadUnusedAssets();
            double callMs = PerfLog.Ms(_unloadT0);
            if (callMs >= 2) Debug.Log($"SBPERF unload call {callMs:0.0} ms");
        }
        static void EvictIdle()
        {
            float now = Time.unscaledTime;
            // a close-up model is several ordinary ones in memory: gone as soon as no figure shows it
            foreach (var key in _hdLibs.Where(kv => kv.Key.EndsWith(CloseUpSuffix) && CachePolicy.Holding(kv.Value.Live, kv.Value.Claimed, now, HdClaimSeconds) == 0).Select(kv => kv.Key).ToList()) EvictHd(key);
            var entries = _hdLibs.Select(kv => new CachePolicy.Entry(kv.Key, CachePolicy.Holding(kv.Value.Live, kv.Value.Claimed, now, HdClaimSeconds), kv.Value.Used)).ToList();
            foreach (var key in CachePolicy.Evict(entries, Time.unscaledTime, HdIdleCap, HdIdleHardCap, HdRecentSeconds)) EvictHd(key);
        }
        // Every cached model no figure shows (the perf tour, between its passes, so each pass loads its heroes again).
        public static int EvictAllIdle()
        {
            float now = Time.unscaledTime;
            var idle = _hdLibs.Where(kv => CachePolicy.Holding(kv.Value.Live, kv.Value.Claimed, now, HdClaimSeconds) == 0).Select(kv => kv.Key).ToList();
            foreach (var key in idle) EvictHd(key);
            return idle.Count;
        }
        static void EvictHd(string key)
        {
            if (!_hdLibs.TryGetValue(key, out var e)) return;
            _hdLibs.Remove(key);
            ForgetHdJobs(key);
            try { e.Gltf?.Dispose(); } catch (Exception ex) { Debug.LogWarning($"Sigilbound: disposing {key}: {ex.Message}"); }
            if (e.Mat != null) UnityEngine.Object.Destroy(e.Mat);
            if (e.Lod != null) UnityEngine.Object.Destroy(e.Lod);
            foreach (var t in e.Tex) if (t != null) UnityEngine.Object.Destroy(t);
            Trace($"hd cache: evicted {key} ({_hdLibs.Count} left)");
        }
        // Lets the model load again later: after an eviction, or after a failed load (a transient read
        // error used to leave the hero as a block stand-in for the rest of the session; code review L5).
        static void ForgetHdJobs(string key)
        {
            foreach (var j in new[] { "hd:" + key, "preload:" + key })
                if (_jobs.TryGetValue(j, out var finished) && finished) _jobs.Remove(j);
        }

        static IEnumerator EnsureHdIndex() => Shared("hd-index", LoadHdIndex);
        static Dictionary<string, (float h, float b)> _hdBody;
        static IEnumerator EnsureHdBodies() => Shared("hd-body", LoadHdBodies);
        static IEnumerator LoadHdBodies()
        {
            var d = new Dictionary<string, (float, float)>();
            byte[] bytes = null;
            yield return ReadBytes(Path.Combine("heroes_hd", "body.json"), b => bytes = b);
            if (bytes != null)
            {
                try
                {
                    // {"id":[height,bulk],...}
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.UTF8.GetString(bytes), @"""([a-z]+)"":\[([0-9.]+),([0-9.]+)\]"))
                        d[m.Groups[1].Value] = (float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), float.Parse(m.Groups[3].Value, System.Globalization.CultureInfo.InvariantCulture));
                }
                catch (Exception e) { Debug.LogWarning("Sigilbound: heroes_hd/body.json unreadable: " + e.Message); }
            }
            _hdBody = d;
        }
        static IEnumerator LoadHdIndex()
        {
            var set = new HashSet<string>();
            byte[] bytes = null;
            yield return ReadBytes(Path.Combine("heroes_hd", "index.txt"), b => bytes = b);
            if (bytes != null)
                foreach (var line in System.Text.Encoding.UTF8.GetString(bytes).Split('\n'))
                    if (line.Trim().Length > 0) set.Add(line.Trim());
            _hd = set;
            // The Titan's model hookup (TitanSpec): which GLB, its size, face, horns, feet, reach and seams.
            bytes = null;
            yield return ReadRaw(Path.Combine("heroes_hd", "titan.json"), b => bytes = b, false);
            if (bytes != null)
            {
                try { TitanSpec.Current = TitanSpec.Parse(System.Text.Encoding.UTF8.GetString(bytes)); }
                catch (Exception e) { Debug.LogWarning("Sigilbound: heroes_hd/titan.json unreadable, keeping the defaults: " + e.Message); }
            }
            bytes = null;
            // Heroes that ship a LOD1 (SB_Hero_<id>_HD_LOD1.sbl, prepare-models.mjs); only these are asked for one.
            var lod = new HashSet<string>(); bytes = null;
            yield return ReadRaw(Path.Combine("heroes_hd", "index_lod1.txt"), b => bytes = b, false);
            if (bytes != null)
                foreach (var line in System.Text.Encoding.UTF8.GetString(bytes).Split('\n'))
                    if (line.Trim().Length > 0) lod.Add(line.Trim());
            _hdLod1 = lod;
            // Heroes that ship a LOD2 (SB_Hero_<id>_HD_LOD2.sbl, step 154): the rest draw their LOD1 where LOD2 is asked.
            var lod2 = new HashSet<string>(); bytes = null;
            yield return ReadRaw(Path.Combine("heroes_hd", "index_lod2.txt"), b => bytes = b, false);
            if (bytes != null)
                foreach (var line in System.Text.Encoding.UTF8.GetString(bytes).Split('\n'))
                    if (line.Trim().Length > 0) lod2.Add(line.Trim());
            _hdLod2 = lod2;
            // Heroes with a close-up model (SB_Hero_<id>_CU.*).
            var closeUp = new HashSet<string>(); bytes = null;
            yield return ReadRaw(Path.Combine("heroes_hd", "index_cu.txt"), b => bytes = b, false);
            if (bytes != null)
                foreach (var line in System.Text.Encoding.UTF8.GetString(bytes).Split('\n'))
                    if (line.Trim().Length > 0) closeUp.Add(line.Trim());
            _hdCloseUp = closeUp;
            // Heroes with a metal/smoothness map (SB_Hero_<id>_HD_mat.png): only these are asked for one.
            var mats = new HashSet<string>(); bytes = null;
            yield return ReadRaw(Path.Combine("heroes_hd", "index_mat.txt"), b => bytes = b, false);
            if (bytes != null)
                foreach (var line in System.Text.Encoding.UTF8.GetString(bytes).Split('\n'))
                    if (line.Trim().Length > 0) mats.Add(line.Trim());
            _hdMat = mats;
            // Heroes whose maps ship as KTX2 (GPU-compressed once transcoded): "<id> <maps>", maps from "anm".
            var ktx = new Dictionary<string, string>(); bytes = null;
            yield return ReadRaw(Path.Combine("heroes_hd", "index_ktx.txt"), b => bytes = b, false);
            if (bytes != null)
                foreach (var line in System.Text.Encoding.UTF8.GetString(bytes).Split('\n'))
                {
                    var parts = line.Trim().Split(' ');
                    if (parts.Length == 2 && parts[1].Contains("a")) ktx[parts[0]] = parts[1];
                }
            _hdKtx = ktx;
        }

        // The mask's blue channel is the glow (eyes, runes, auras), from the _glow PNG's brightness. Metal (R) and
        // smoothness (A) come from the hero's _mat PNG (R metal, G smoothness; blenderforge/hd_materials.py: blades,
        // shield rims, helmets and crowns), sampled at the mask's size; without one everything is matte (metal 0, smooth 90).
        // The Titan's PNG also carries its crystal ridges in the alpha (255 - ridge; blenderforge/titan_moves.py): they go to the
        // red channel instead of metal, which its material reads as the ridge glow (_RidgeColor) and a little sheen.
        // Heroes with KTX2 maps get this mask built ahead of time (ktx-worker.mjs buildMask, the same rule); this is
        // for any hero still on JPEG/PNG maps. A pixel loop only (no Unity calls), so it runs on a worker thread.
        static Color32[] MaskFromGlow(Color32[] g, int w, int h, Color32[] mat = null, int mw = 0, int mh = 0, bool ridges = false)
        {
            var mask = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    byte lum = g == null ? (byte)0 : (byte)Math.Min(255, (g[i].r * 3 + g[i].g * 6 + g[i].b) / 10 * 2);
                    byte metal = 0, smooth = 90;
                    if (mat != null) { var m = mat[(y * mh / h) * mw + (x * mw / w)]; metal = m.r; smooth = (byte)Math.Max(90, (int)m.g); }
                    if (ridges && g != null) metal = (byte)(255 - g[i].a);
                    mask[i] = new Color32(metal, 255, lum, smooth);
                }
            return mask;
        }
        static IEnumerator OnWorker(Action work)
        {
            var job = System.Threading.Tasks.Task.Run(work);
            while (!job.IsCompleted) yield return null;
            if (job.IsFaulted) Debug.LogWarning("Sigilbound: hero texture work failed: " + job.Exception?.GetBaseException().Message);
        }

        // Low quality: the high-detail heroes' normal maps off (on again above Low). Applies to every loaded
        // hero material now and to any loaded later.
        static bool _lowDetail;
        public static void SetLowDetail(bool low)
        {
            _lowDetail = low;
            foreach (var kv in _hdLibs)
            {
                NormalMapOn(kv.Value.Mat);
                if (kv.Value.Mat == null) continue;
                if (kv.Key.Contains("|hollow")) HollowLook.Body(kv.Value.Mat, Tier, low);
                else if (!kv.Key.StartsWith("titan|") && kv.Value.Mat.HasProperty("_EnvStrength")) kv.Value.Mat.SetFloat("_EnvStrength", low ? 0f : EnvStrength);
            }
        }
        const float EnvStrength = 2.2f; // checked in previews (scratchpad ctd/mat3): steel and gold props read as metal, wood and paint stay matte
        static void NormalMapOn(Material m)
        {
            if (m == null || !m.HasProperty("_BumpMap")) return;
            if (!_lowDetail && m.GetTexture("_BumpMap") != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
        }

        // Heroes whose element rim is narrower and softer than the shader's own (from 0.5, strength 0.7). The rim is added on top
        // of the paint, so on near-black armour the Flame colour turned every sloping surface flesh pink: Ilsabet's lower back
        // read as bare skin from the battle camera and her lifted hip cloth as pink card (build 48817855661, L391).
        // Vorgrim, the same: a cream wedge under his shin when he kneels and pale collar and arm edges on the hero page (build 51214730517).
        // Silas: his dark cloth and the lip of his cowl drew a white line round his neck at the full edge light (2026-12-24).
        static readonly Dictionary<string, (float from, float strength)> RimOf = new Dictionary<string, (float, float)> { ["ilsabet"] = (0.72f, 0.3f), ["vorgrim"] = (0.72f, 0.3f), ["silas"] = (0.68f, 0.4f), ["faelan"] = (0.70f, 0.32f) };   // Faelan: the edge light turned his feathers and kilt white at the rim
        // Heroes whose glow mask glows a colour of its own instead of their element's (x 2.2 like every glow): Ulfgar's shield bolt is ice
        // blue on his card, but as Gale it glowed mint, and at full strength the sun and the tonemap took it to near-white (build
        // 51170947054: median 240,249,233). His glow map is weak (a quarter strength, the narrow core a half) over saturated blue paint.
        internal static readonly Dictionary<string, string> GlowColorOf = new Dictionary<string, string> { ["ulfgar"] = "#2b5cff", ["gloam"] = "#0a94a8" /* barrow light: his cyan candles, eyes and claw veins under the purple of Shadow burned white */ };

        // Heroes whose cloth keeps only a share of the edge light where it turns edge-on (shader _CalmRect/_CalmEdge, L454): one UV
        // rect of the hero's texture, in glTF UV (the shader also tests 1 - v). Leofric's dark cape caught the boosted dark-paint
        // rim as broad white bands along its folds from the side (build 50561319344); his cape has its own patch for this
        // (blenderforge cape_patch.py: x 192-216, y 440-464 px of 1024, and its mirror, hold nothing else). Facing cloth is untouched.
        // ramp: the share of the painterly diffuse ramp kept inside the rect (round 10: the ramp's step drew the sun-lit side of each
        // fold as a hard pale stripe; 0 = smooth diffuse there, as the Low tier draws every hero). fold: a faint
        // light in the cloth's own hue where the sun does not reach it (shader _CalmFold; 0 = none). Pyrrhus's cape is the card's dark
        // charcoal-brown and fell to near black when his back is turned from the sun (build 50686886618); a ramp share of 0.6 did
        // not help (build 50692417402), because the ramp only shapes direct light and that cloth gets none.
        // mirror: 1 = the rect is tested at v and 1 - v, 0 = only where it really is (nyssa_parts.py cloak block; her body is painted in
        // the mirror). Her dark cloak went pale and striped in the crouched ready pose (build 50811856094 pilot-legacy-nyssa-idle).
        // Ysabeau's dark leggings (L367): a thigh pointing at the camera in her death is edge-on all round and took the element rim
        // plus the sun's edge light as one pale mint patch (build 50573054358); her leggings have their own block across the
        // atlas's middle row (blenderforge ysabeau_legcalm.py), which is its own mirror. Her ramp is as before (1).
        // Her hair shares the rect (ysabeau_haircalm.py, real build 50763800946): the side walls of its layers, seen edge-on behind an
        // ear or inside a lock, drew as grey-green shards; its two strand swatches sit in a strip under the leggings block and the
        // rect, still centred on the middle row, holds both and nothing else. Share kept 0: at 0.15 the thigh still read pale.
        // Her standing collar, the shirt's neckband inside it and her shoulder caps use flat texels inside the rect too
        // (ysabeau_cardfit.py): dark leather and a neck ring took the edge light as pale scraps beside her face.
        // Body pass 12 (real build 50793245030): her bodice's side and back, seen edge-on under the shoulder cap, drew as a bright cream
        // patch through a turn, so the rect grew to the atlas's left block, still its own mirror, and her bodice with its waist cloth,
        // her sleeves, her neck and the plain skin under her jaw moved into it; her head, hands, boots and bracers moved out
        // (ysabeau_bodicecalm.py, ysabeau_neckcalm.py). Facing cloth keeps its full light: only the edge-on share is dropped.
        // Named values, one hero a line: a row says only what differs from the defaults.
        internal sealed class CalmEdge { public Vector4 rect; public float keep = 0.15f, ramp = 0f, fold = 0f, mirror = 1f; }
        internal static readonly Dictionary<string, CalmEdge> CalmEdgeOf = new Dictionary<string, CalmEdge>
        {
            ["leofric"] = new CalmEdge { rect = new Vector4(0.1875f, 0.42969f, 0.21094f, 0.45312f) },
            ["pyrrhus"] = new CalmEdge { rect = new Vector4(0.07812f, 0.34375f, 0.10156f, 0.36719f), fold = 0.08f },
            ["nyssa"] = new CalmEdge { rect = new Vector4(0.247f, 0.803f, 1f, 1f), mirror = 0f },
            ["stormbearer"] = new CalmEdge { rect = new Vector4(0.66667f, 0.00781f, 0.68229f, 0.03125f), fold = 0.08f },
            ["ulfgar"] = new CalmEdge { rect = new Vector4(0.21875f, 0.17188f, 0.23438f, 0.18750f), fold = 0.08f },
            ["ysabeau"] = new CalmEdge { rect = new Vector4(0f, 0.25f, 0.40430f, 0.75f), keep = 0f, ramp = 1f },
            ["vorgrim"] = new CalmEdge { rect = new Vector4(0.66667f, 0f, 1f, 0.75f), keep = 0f, mirror = 0f },   // his sword, cape and tail tiles: turned edge-on each drew near white (L517; the blade in build 51198775687)
        };

        // Heroes whose metal map marks their real gold (Resources/GoldMapped.txt, one hero id per line, '#' comments): the shader's
        // "saturated yellow is gold" guess is switched off for them, so yellow cloth stays cloth (Aurelia's cape read as glossy
        // metal because the guess cannot tell her cape from her trim). Everyone else keeps the guess.
        static HashSet<string> _goldMapped;
        public static HashSet<string> ParseIdList(string text)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(text)) return ids;
            foreach (var raw in text.Split((char)10))
            {
                int hash = raw.IndexOf('#');
                var line = (hash >= 0 ? raw.Substring(0, hash) : raw).Trim();
                if (line.Length > 0) ids.Add(line);
            }
            return ids;
        }
        static bool GoldMapped(string id)
        {
            if (_goldMapped == null) { var t = Resources.Load<TextAsset>("GoldMapped"); _goldMapped = ParseIdList(t != null ? t.text : null); }
            return _goldMapped.Contains(id);
        }

        // Heroes whose dark paint keeps the look it had before the hero shading upgrade (shader _DarkLift: 0 = no lift, no steel
        // look, no plate light). Their dark cloth is painted in uneven patches that black hid; lifted, it read as blotches up close
        // (reviewer, runs 48842637376 and 48860429318: Morwenna's dress; L324). Repainting is the real fix. Aurelia had a row too; the
        // owner chose her lifted look, violet leggings included (2026-12-11). Ilsabet (owner, art 3 build 49209217255, 2026-12-14): the lift,
        // plate light and form hue turned her blackened plate slate grey with a violet cast, most of all from behind; she was approved
        // (build 48860433320) before the upgrade, so her row keeps that blackened look.
        internal static readonly Dictionary<string, float> DarkLiftOf = new Dictionary<string, float> { ["morwenna"] = 0f, ["ilsabet"] = 0f, ["vorgrim"] = 0.25f };

        // Heroes that take less of the battle midtone lift (shader _MidLift x _SigilLift, BattleLight.Lifted: near-black paint raised
        // toward grey so dark heroes read in battle). Ilsabet's blackened plate went slate grey with a violet cast under it (art 3
        // build 49209217255); her DarkLiftOf row alone did not help (build 49301580071), the lift is applied before the shading. L394.
        // Vorgrim (build 50851811271): the lift drew his blackened plate, greatsword and charred cape pale grey; the card has them near black (L517).
        internal static readonly Dictionary<string, float> MidLiftOf = new Dictionary<string, float> { ["ilsabet"] = 0f, ["vorgrim"] = 0f };
        // Real surfaces (shader _Surface): leather, skin, eyes, fruit and hair each answer the light in their own way, from the hero's own
        // smoothness map. strands = the hair's UV rect (glTF u0 v0 u1 v1, strands along v), grain = leather grain, bump = normal map strength,
        // gain = times the map's smoothness: the forge painted most leather at 0.28-0.34, which the shader reads as cloth (under 0.36).
        // A hero joins only with a smoothness map that tells its materials apart, after before and after pictures. Medium and up.
        internal static readonly Dictionary<string, (Vector4 strands, float grain, float bump, float gain)> SurfaceOf = new Dictionary<string, (Vector4, float, float, float)>
        {
            ["ashmira"] = (new Vector4(0.452f, 0f, 0.730f, 0.303f), 0.2f, 1.5f, 1f),
            // Owner 2027-01-01: the same light for the other heroes, their own design kept. Rect 2, 2, 2, 2 = no hair: a stag, and Silas, whose black crop turned gray.
            // More gain made fur, feathers and a wool scarf look wet (Faelan 1.5, Silas 1.6). Saskia (matte bark) showed no change, so she is not listed.
            ["hartwin"] = (new Vector4(2f, 2f, 2f, 2f), 0.15f, 1.2f, 1f),
            ["clemence"] = (new Vector4(0.690f, 0f, 0.942f, 0.317f), 0.15f, 1.2f, 1.5f),
            ["edda"] = (new Vector4(0.648f, 0.226f, 0.880f, 0.478f), 0.15f, 1.2f, 1f),
            ["faelan"] = (new Vector4(0.645f, 0.184f, 0.768f, 0.398f), 0.15f, 1.2f, 1.2f),
            ["hobb"] = (new Vector4(0.240f, 0.455f, 0.560f, 0.598f), 0.15f, 1.2f, 1.35f),
            ["silas"] = (new Vector4(2f, 2f, 2f, 2f), 0.15f, 1.2f, 1.15f),
            ["gorrum"] = (new Vector4(0.390f, 0.198f, 0.513f, 0.300f), 0.15f, 1.2f, 1.15f),
        };

        // Burning horns (shader _HornFire inside the horns' UV rect, glTF u0 v0 u1 v1 with v from root to tip, and HornFire.cs off them): Ashmira (owner, 2027-01-01). Medium and up.
        internal static readonly Dictionary<string, (Vector4 rect, float heat)> HornFireOf = new Dictionary<string, (Vector4, float)> { ["ashmira"] = (new Vector4(0.735f, 0f, 0.8135f, 0.3765f), 1f) };

        // Heroes whose own face shades itself in streaks under a high sun (shader _SoftShadeRect/_SoftShade): lift = the share of the
        // sun's shadow taken away inside one UV rect of the texture (glTF UV: v runs down). Morwenna had dark stripes down one cheek on
        // the home screen, from her thorn circlet and hair, never on her card, which draws no shadows. The rect holds her face, chin and
        // neck and nothing else (blenderforge uv_face_cut.py); soft_fade.py stores a fade at the rim in the model.
        // Ambrose (his face, moved to its own strip by face_chart.py) and Ysolde (her face, neck and front hair) joined on 2026-12-22 (owner GO).
        // Ysabeau had a dark smudge beside her mouth when hit (ysabeau_faceclear.py); her model's vertex colour is white, so the lift is full.
        internal static readonly Dictionary<string, (Vector4 rect, float lift)> SoftShadeOf = new Dictionary<string, (Vector4, float)> { ["morwenna"] = (new Vector4(0.7988f, 0.75f, 1f, 1f), 0.7f), ["ysabeau"] = (new Vector4(0f, 0.755f, 0.165f, 0.97f), 0.7f), ["dorian"] = (new Vector4(0.667f, 0.502f, 1f, 1f), 0.7f), ["ambrose"] = (new Vector4(0f, 0.802f, 0.7f, 1f), 0.7f), ["ysolde"] = (new Vector4(0.67f, 0f, 1f, 1f), 0.7f), ["bastian"] = (new Vector4(0f, 0.57f, 1f, 1f), 0.7f), ["ansel"] = (new Vector4(0.667f, 0.51f, 1f, 1f), 0.7f) };
        // A second rect with its own share (shader _SoftShadeRect2/_SoftShade2): Ysabeau's sails take no cast shadow. One thin sheet whose two
        // faces share a sky normal falls in its own shadow map: a staircase line across every panel and a comb along the ribs (real build
        // 50820975778). The rect is her painted sail patch (blenderforge ysabeau_sailpaint.py keeps the patch there, or prints the new row).
        internal static readonly Dictionary<string, (Vector4 rect, float lift)> SoftShade2Of = new Dictionary<string, (Vector4, float)> { ["ysabeau"] = (new Vector4(0.2642f, 0.6401f, 0.3179f, 0.7407f), 1f) };
        // Heroes whose dark cloth keeps only a share of the two lifts for dark paint (shader _ClothLift, L487). The battle midtone lift adds a
        // fixed grey, so near-black cloth came out about four times as bright in sunlight whatever it was painted: Ambrose's charcoal coat read
        // pale blue grey and Ysolde's oxblood leather pink, neither as on the card. Only cloth marked in the model takes less (mesh colour
        // green 0, blenderforge/dark_cloth.py); skin, metal and straps are lifted as before.
        // Augustin (2026-12-23): only his cape is marked (cape_calm.py --cloth); at 1 its crimson read salmon red in full sun (lightness 0.44-0.55,
        // build 51337300844) against 0.34 on his card. 0.35 keeps it deep crimson in sun and his folds in shade (dark_cloth.py game(), L487).
        internal static readonly Dictionary<string, float> ClothLiftOf = new Dictionary<string, float> { ["ambrose"] = 0.15f, ["bastian"] = 0.15f, ["clemence"] = 0.15f, ["ysolde"] = 0.15f, ["ansel"] = 0.15f, ["augustin"] = 0.35f };
        // Heroes whose cloth marked with the mesh colour's blue 0 is calm cloth (shader _CalmMark, L505): the edge lights keep only this share
        // where the surface turns edge-on. Bastian's dark cape lying flat on his back after a defeat is edge-on to the camera all over, and
        // the rim and edge lights drew it pale lilac on High and Low. No UV rect holds only his cape, so the model marks it (dark_cloth.py --calm).
        // Vorgrim's leg and collar plates: large and flat, they filled with cream edge light when he knelt (build 51226471283). His share is 0, as his
        // tiles' CalmEdgeOf row needs, so the mark itself holds what is kept (blenderforge calm_mark.py: legs 0.12, collar 0.25, waist 0.3).
        // Ansel's long robe (robe_long_ansel.py marks its skirt): its flanks in Walk and the robe lying behind him in Defeat read pale pink (build 51167702775).
        // Augustin's cape (cape_calm.py): marked like Bastian's, for the same edge light on cloth that lies flat.
        // Clemence's bob: the hair ends beside her jaw and the back of her head filled with cream edge light (build 51394024944).
        internal static readonly Dictionary<string, float> CalmMarkOf = new Dictionary<string, float> { ["bastian"] = 0.15f, ["clemence"] = 0.25f, ["vorgrim"] = 0f, ["ansel"] = 0.15f, ["augustin"] = 0.15f };

        static Material HdMaterial(string id, Texture2D alb, Texture2D nrm, Texture2D maskTex, Element el, bool hollow, bool titan = false, Texture2D aoTex = null)
        {
            var sh = Shader.Find("Sigilbound/CharacterPainted");
            var tmpl = Resources.Load<Material>("SigilMaterials/HeroPainted");
            Material mat = tmpl != null ? new Material(tmpl) : sh != null ? new Material(sh) : new Material(Materials.Lit(Color.white, 0, 0.3f));
            mat.name = "HD_" + id;
            if (mat.HasProperty("_GoldGuess")) mat.SetFloat("_GoldGuess", GoldMapped(id) ? 0f : 1f);
            if (!titan && DarkLiftOf.TryGetValue(id, out var darkLift) && mat.HasProperty("_DarkLift")) mat.SetFloat("_DarkLift", darkLift);
            if (!hollow && !titan && SurfaceOf.TryGetValue(id, out var surf) && mat.HasProperty("_Surface")) { mat.SetFloat("_Surface", 1f); mat.SetVector("_StrandRect", surf.strands); mat.SetFloat("_Grain", surf.grain); mat.SetFloat("_BumpScale", surf.bump); mat.SetFloat("_SmoothGain", surf.gain); }
            if (!hollow && !titan && HornFireOf.TryGetValue(id, out var horn) && mat.HasProperty("_HornFire")) { mat.SetFloat("_HornFire", horn.heat); mat.SetVector("_HornRect", horn.rect); }
            if (!titan && MidLiftOf.TryGetValue(id, out var midLift) && mat.HasProperty("_MidLift")) mat.SetFloat("_MidLift", midLift);
            if (!titan && ClothLiftOf.TryGetValue(id, out var clothLift) && mat.HasProperty("_ClothLift")) mat.SetFloat("_ClothLift", clothLift);
            if (!titan && SoftShadeOf.TryGetValue(id, out var soft) && mat.HasProperty("_SoftShadeRect")) { mat.SetVector("_SoftShadeRect", soft.rect); mat.SetFloat("_SoftShade", soft.lift); }
            if (!titan && SoftShade2Of.TryGetValue(id, out var soft2) && mat.HasProperty("_SoftShadeRect2")) { mat.SetVector("_SoftShadeRect2", soft2.rect); mat.SetFloat("_SoftShade2", soft2.lift); }
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            mat.mainTexture = alb;
            if (nrm != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            // Baked AO (bake-maps.mjs, step 154): its own map, multiplied with the mask's G in the shader. Not loaded on Low.
            if (aoTex != null && mat.HasProperty("_OcclusionMap")) mat.SetTexture("_OcclusionMap", aoTex);
            if (mat.HasProperty("_MaskMap") && maskTex != null)
            {
                mat.SetTexture("_MaskMap", maskTex);
                if (mat.HasProperty("_GlowColor")) mat.SetColor("_GlowColor", titan ? TitanSeam(el) * (float)TitanSpec.Current.GlowGain : (hollow ? Palette.Hex("#ff3355") : GlowColorOf.TryGetValue(id, out var glowHex) ? Palette.Hex(glowHex) : Palette.Element(el)) * 2.2f);
            }
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", titan ? TitanSeam(el) : hollow ? Palette.Hex("#ff3355") : Palette.Element(el));
            if (!hollow && !titan && RimOf.TryGetValue(id, out var rimOf) && mat.HasProperty("_RimFrom")) { mat.SetFloat("_RimFrom", rimOf.from); mat.SetFloat("_Rim", rimOf.strength); }
            if (!hollow && !titan && CalmEdgeOf.TryGetValue(id, out var calm) && mat.HasProperty("_CalmRect")) { mat.SetVector("_CalmRect", calm.rect); mat.SetFloat("_CalmEdge", calm.keep); mat.SetFloat("_CalmRamp", calm.ramp); mat.SetFloat("_CalmMirror", calm.mirror); mat.SetFloat("_CalmFold", calm.fold); }
            if (!hollow && !titan && CalmMarkOf.TryGetValue(id, out var calmMark) && mat.HasProperty("_CalmMark")) { mat.SetFloat("_CalmMark", 1f); mat.SetFloat("_CalmEdge", calmMark); }
            // The Titan's seams and visor glow only on front faces (art review H3): single-sided, whatever the
            // template says, so no glow island can show through the far side of a plate.
            if (titan && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            // Its seams run through the ramp (ember edge, element colour, white only in a flare core) instead of clipping to flat
            // white (battle scenes review E4; SigilCharacterPainted TitanSeam, Core BattleFx.TitanSeam).
            if (titan && mat.HasProperty("_GlowRamp")) mat.SetFloat("_GlowRamp", 1f);
            // The crystal ridges (mask red): dark until it attacks (TitanBody ramps _RidgeColor), with a little sheen.
            if (titan && mat.HasProperty("_RidgeColor")) { mat.SetColor("_RidgeColor", Color.black); mat.SetFloat("_Metallic", 0.35f); }
            // Metal reflection for the accessory metal maps (hd_materials.py); never on the Titan (its mask R is the
            // crystal ridges), off on Low quality (SetLowDetail).
            if (mat.HasProperty("_EnvStrength")) mat.SetFloat("_EnvStrength", titan || _lowDetail ? 0f : EnvStrength);
            if (hollow)
            {
                mat.name += "_Hollow";
                // The Hollow look (half desaturated, pulled halfway toward deep violet) is the shader's _Hollow switch: it used
                // to be a 1M-pixel loop over a readable copy of the albedo, which a GPU-compressed map doesn't have.
                if (mat.HasProperty("_Hollow")) mat.SetFloat("_Hollow", 1f);
                // The speckles (art review M2): the hero's glow mask, recoloured red on a near-black body, broke into scattered pink
                // pixels, so a Hollow copy has none; HollowLook adds the outline and eyes, and gives the body its black glass.
                if (mat.HasProperty("_GlowColor")) mat.SetColor("_GlowColor", Color.black);
                HollowLook.Body(mat, Tier, _lowDetail);
            }
            NormalMapOn(mat);
            return mat;
        }

        // The Titan's seam colour for the day's element: titan.json "seams", else the element colour.
        public static Color TitanSeam(Element el) { var h = TitanSpec.Current.SeamHex(el); return h != null ? Palette.Hex(h) : Palette.Element(el); }

        // Gives the triangles inside TitanSpec.GlowCut boxes a non-glowing texel (copies of the meshes, cached).
        static readonly Dictionary<int, Mesh> _glowCut = new Dictionary<int, Mesh>();
        static void ApplyGlowCut(Transform holder)
        {
            var spec = TitanSpec.Current;
            if (spec.GlowCut.Count == 0) return;
            foreach (var r in holder.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var src = r.sharedMesh;
                if (src == null || !src.isReadable) continue;
                if (!_glowCut.TryGetValue(src.GetInstanceID(), out var cut))
                {
                    var v = src.vertices; var uv = new List<Vector2>(); src.GetUVs(0, uv);
                    if (uv.Count != v.Length) continue;
                    var to = new Vector2((float)spec.GlowCutUv[0], (float)spec.GlowCutUv[1]); int n = 0;
                    for (int sm = 0; sm < src.subMeshCount; sm++)
                    {
                        var t = src.GetTriangles(sm);
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            var c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f;
                            if (!spec.InGlowCut(c.x, c.y, c.z)) continue;
                            uv[t[i]] = uv[t[i + 1]] = uv[t[i + 2]] = to; n++;
                        }
                    }
                    cut = UnityEngine.Object.Instantiate(src); cut.name = src.name + "_glowcut"; cut.SetUVs(0, uv);
                    _glowCut[src.GetInstanceID()] = cut;
                    Trace($"titan glow cut: {n} triangles");
                }
                r.sharedMesh = cut;
            }
        }

        // Reads and parses one high-detail model and its textures into the cache (a shared job: it runs
        // once per model, survives the view that asked for it, and can be started early by Preload).
        static IEnumerator LoadHd(string id, string cacheKey, Element el, bool hollow)
        {
            if (_hdLibs.ContainsKey(cacheKey)) yield break;
            {
                byte[] glb = null, alb = null, nrm = null, glow = null, maskb = null, lodb = null, matb = null, aob = null;
                bool low = cacheKey.EndsWith("|lo"), detail = cacheKey.EndsWith(CloseUpSuffix);
                string stem = $"SB_Hero_{id}_{(detail ? "CU" : "HD")}";   // the close-up model's files sit beside the ordinary ones
                int lodLevel = cacheKey.Contains("|l2") && _hdLod2 != null && _hdLod2.Contains(id) ? 2 : (cacheKey.Contains("|l1") || cacheKey.Contains("|l2")) && _hdLod1 != null && _hdLod1.Contains(id) ? 1 : 0;
                bool wantLod = lodLevel > 0;
                string maps = null;
                bool ktx = KtxAvailable && _hdKtx != null && _hdKtx.TryGetValue(id, out maps);
                if (detail) maps = "anmo";   // always all four, KTX2 only
                if (detail && !ktx) yield break;
                yield return ReadBytes(Path.Combine("heroes_hd", stem + ".glb"), b => glb = b);
                if (wantLod) yield return ReadRaw(Path.Combine("heroes_hd", $"SB_Hero_{id}_HD_LOD{lodLevel}.sbl"), b => lodb = b, true);
                if (ktx)
                {
                    // KTX2 (prepare-models.mjs): transcoded to a GPU format on a worker, no decode on the main thread,
                    // and the mask is built ahead of time.
                    yield return ReadRaw(Path.Combine("heroes_hd", stem + "_albedo.ktx2"), b => alb = b, true);
                    if (!low && maps.Contains("n")) yield return ReadRaw(Path.Combine("heroes_hd", stem + "_normal.ktx2"), b => nrm = b, true);
                    if (maps.Contains("m")) yield return ReadRaw(Path.Combine("heroes_hd", stem + "_mask.ktx2"), b => maskb = b, true);
                    if (!low && maps.Contains("o")) yield return ReadRaw(Path.Combine("heroes_hd", stem + "_ao.ktx2"), b => aob = b, true);
                }
                else
                {
                    // Textures ship as JPEG (blenderforge/compress); PNG is still read for older builds.
                    yield return ReadBytes(Path.Combine("heroes_hd", $"SB_Hero_{id}_HD_albedo.jpg"), b => alb = b);
                    if (alb == null) yield return ReadBytes(Path.Combine("heroes_hd", $"SB_Hero_{id}_HD_albedo.png"), b => alb = b);
                    if (!low) // Low draws no normal maps (SetLowDetail), so it doesn't load them
                    {
                        yield return ReadBytes(Path.Combine("heroes_hd", $"SB_Hero_{id}_HD_normal.jpg"), b => nrm = b);
                        if (nrm == null) yield return ReadBytes(Path.Combine("heroes_hd", $"SB_Hero_{id}_HD_normal.png"), b => nrm = b);
                    }
                    yield return ReadBytes(Path.Combine("heroes_hd", $"SB_Hero_{id}_HD_glow.png"), b => glow = b);
                    if (_hdMat != null && _hdMat.Contains(id)) yield return ReadBytes(Path.Combine("heroes_hd", $"SB_Hero_{id}_HD_mat.png"), b => matb = b);
                }
                if (glb == null || alb == null) { yield break; }
                HdLod lod = null;
                if (lodb != null)
                {
                    var job = System.Threading.Tasks.Task.Run(() => HdLod.Parse(ModelPack.Open(lodb)));
                    while (!job.IsCompleted) yield return null;
                    if (job.IsFaulted) Debug.LogWarning($"Sigilbound: LOD1 of {id} unreadable, using the full mesh: {job.Exception?.GetBaseException().Message}");
                    else lod = job.Result;
                }
                // Step 149 (spread): one import at a time, started in a heavy-slot frame, paced by LoadPacer; its main-thread
                // time goes to an SBPERF gltf line (it was the one untimed step of a load). Spread off: the old way, all at once.
                bool paced = PerfLog.Spread;
                if (paced)
                {
                    // Waiting its turn: the views of this model hold their stand-in clock meanwhile (ImportQueued, L427).
                    Queue(id, +1);
                    try
                    {
                        while (!PerfPolicy.GltfMayStart(PerfLog.Spread, _gltfBusy, Time.unscaledTime, _gltfSince)) yield return null;
                        yield return HeavySlot();
                    }
                    finally { Queue(id, -1); }
                    if (_hdLibs.ContainsKey(cacheKey)) yield break;
                    _gltfBusy = true; _gltfSince = Time.unscaledTime;
                }
                long gltfT0 = PerfLog.Now; int gltfF0 = Time.frameCount;
                var pacer = paced ? new LoadPacer(DefaultAgent()) : null;
                var gltf = new GLTFast.GltfImport(null, pacer, new SigilMaterialGenerator());
                var gltfCtx = new TimedContext(System.Threading.SynchronizationContext.Current) { Paced = paced, Label = cacheKey };
                System.Threading.Tasks.Task<bool> load = null;
                try { gltfCtx.Run(() => load = gltf.LoadGltfBinary(glb, null, new GLTFast.ImportSettings { AnimationMethod = GLTFast.AnimationMethod.Legacy, GenerateMipMaps = false })); }
                catch (Exception ex) { Debug.LogWarning($"Sigilbound: glTF import of {id} threw: {ex.Message}"); }
                while (load != null && !load.IsCompleted) yield return null;
                if (pacer != null) pacer.Loading = false;
                if (paced) _gltfBusy = false;
                Debug.Log($"SBPERF gltf {cacheKey}: main thread {gltfCtx.Ms:0.0} ms in {gltfCtx.Slices} slices over {Time.frameCount - gltfF0} frames, longest slice {gltfCtx.Longest:0.0} ms; {PerfLog.Ms(gltfT0):0} ms to done ({(paced ? "paced, one at a time" : "at once")})");
                if (load == null || load.IsFaulted || !load.Result) { Debug.LogWarning($"Sigilbound: couldn't load the high-detail {id}"); gltf.Dispose(); yield break; }
                // GPU copies only (no CPU copy of any map). Spread over frames (performance review #4): each upload
                // or decode takes its own HeavySlot frame. SBPERF lines log each step's main-thread time.
                var sw = System.Diagnostics.Stopwatch.StartNew(); double tAlb = 0, tNrm = 0, tGlow = 0, tMask = 0, tLod = 0;
                Texture2D albTex = null, nrmTex = null, maskTex = null, aoTex = null;
                if (ktx)
                {
                    yield return LoadKtx(alb, false, t => albTex = t, ms => tAlb = ms);
                    if (nrm != null) yield return LoadKtx(nrm, true, t => nrmTex = t, ms => tNrm = ms);
                    if (maskb != null) yield return LoadKtx(maskb, true, t => maskTex = t, ms => tMask = ms);
                    if (aob != null) yield return LoadKtx(aob, true, t => aoTex = t, ms => tMask += ms);
                }
                else
                {
                    yield return HeavySlot(); sw.Restart();
                    albTex = LoadPng(alb, false);
                    tAlb = sw.Elapsed.TotalMilliseconds;
                    yield return HeavySlot(); sw.Restart();
                    nrmTex = LoadPng(nrm, true, false);
                    tNrm = sw.Elapsed.TotalMilliseconds;
                    yield return HeavySlot(); sw.Restart();
                    var glowTex = LoadPng(glow, false, true);
                    Color32[] glowPx = null; int gw = 0, gh = 0;
                    if (glowTex != null) { glowPx = glowTex.GetPixels32(); gw = glowTex.width; gh = glowTex.height; UnityEngine.Object.Destroy(glowTex); }
                    var matTex = LoadPng(matb, false, true);
                    Color32[] matPx = null; int mw = 0, mh = 0;
                    if (matTex != null) { matPx = matTex.GetPixels32(); mw = matTex.width; mh = matTex.height; UnityEngine.Object.Destroy(matTex); }
                    if (glowPx == null && matPx != null) { gw = mw; gh = mh; }
                    tGlow = sw.Elapsed.TotalMilliseconds;
                    if (glowPx != null || matPx != null)
                    {
                        Color32[] mask = null;
                        bool ridges = cacheKey.StartsWith("titan|");
                        yield return OnWorker(() => mask = MaskFromGlow(glowPx, gw, gh, matPx, mw, mh, ridges));
                        yield return HeavySlot(); sw.Restart();
                        if (mask != null) { maskTex = new Texture2D(gw, gh, TextureFormat.RGBA32, true, true); maskTex.SetPixels32(mask); maskTex.Apply(true, true); }
                        tMask = sw.Elapsed.TotalMilliseconds;
                    }
                }
                // No glow and no metal map (30 image-to-3D heroes): still a mask. Without one the shader's default _MaskMap
                // is white = metal 1, smoothness 1 everywhere, which drew those heroes dark and metallic with sparkling
                // specks on fur and cloth (in-house report build 190: Fennick, Brega, Holt).
                if (maskTex == null && albTex != null)
                {
                    maskTex = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                    maskTex.SetPixels32(MaskFromGlow(null, 4, 4)); maskTex.Apply(false, true);
                }
                if (albTex == null) { Debug.LogWarning($"Sigilbound: the high-detail {id} has no albedo"); gltf.Dispose(); foreach (var t in new[] { nrmTex, maskTex, aoTex }) if (t != null) UnityEngine.Object.Destroy(t); yield break; }
                Mesh full = null, lodMesh = null;
                if (lod != null)
                {
                    yield return HeavySlot(); sw.Restart();
                    // The body is the one mesh; a hero with a glass part (HeroGlass, SB_Glass slot) also has the small lens mesh,
                    // and the LOD (built by prepare-models for the body only) goes on the largest mesh. One mesh: as before.
                    full = gltf.Meshes != null && gltf.Meshes.Count == 1 ? gltf.Meshes.First()
                        : gltf.Meshes != null && gltf.Meshes.Count > 1 ? gltf.Meshes.OrderByDescending(m => m.vertexCount).First() : null;
                    lodMesh = BuildLodMesh(full, lod, id, lodLevel);
                    if (lodMesh != null) full.UploadMeshData(true); // never drawn in a LOD1 entry: drop its CPU copy
                    tLod = sw.Elapsed.TotalMilliseconds;
                }
                double longest = Math.Max(Math.Max(tAlb, tLod), Math.Max(tNrm, Math.Max(tGlow, tMask)));
                Debug.Log($"SBPERF hd {cacheKey}: main thread albedo {tAlb:0.0} ms, normal {tNrm:0.0}, glow {tGlow:0.0}, mask {tMask:0.0}, lod {tLod:0.0}; longest frame step {longest:0.0} ms of {tAlb + tNrm + tGlow + tMask + tLod:0.0} ms; "
                    + $"{(ktx ? "KTX2" : "JPEG")} maps {Describe(albTex)} / {Describe(nrmTex)} / {Describe(maskTex)}{(aoTex != null ? " / ao " + Describe(aoTex) : "")} = {(TexBytes(albTex) + TexBytes(nrmTex) + TexBytes(maskTex) + TexBytes(aoTex)) / 1048576.0:0.00} MB"
                    + (lodMesh != null ? $"; LOD{lodLevel} {lod.Triangles} of {lod.FullIndices / 3} triangles, {lod.Keep.Length} of {lod.FullVertices} vertices" : ""));
                if (_hdLibs.ContainsKey(cacheKey)) // loaded meanwhile by another job: keep that one
                {
                    gltf.Dispose(); foreach (var t in new[] { albTex, nrmTex, maskTex, aoTex }) if (t != null) UnityEngine.Object.Destroy(t);
                    if (lodMesh != null) UnityEngine.Object.Destroy(lodMesh);
                    yield break;
                }
                var e = new HdEntry { Gltf = gltf, Used = Time.unscaledTime, Claimed = Time.unscaledTime, Full = lodMesh != null ? full : null, Lod = lodMesh };
                e.Mat = HdMaterial(id, albTex, nrmTex, maskTex, el, hollow, cacheKey.StartsWith("titan|"), aoTex);
                // Fine hair fade: tint and switch only when this hero's mesh carries the hair UV and fade (Client/HairFade.cs).
                HairFade.Apply(e.Mat, id, gltf.Meshes != null && gltf.Meshes.Count == 1 ? gltf.Meshes.First() : null, hollow);
                if (!cacheKey.StartsWith("titan|")) TwoSided.Apply(e.Mat, id);   // single-layer shells: both faces (Client/TwoSided.cs)
                e.Tex.Add(albTex); e.Tex.Add(nrmTex); e.Tex.Add(maskTex); e.Tex.Add(aoTex);
                _hdLibs[cacheKey] = e;
                EvictIdle();
            }
        }

        static string Describe(Texture2D t) => t == null ? "-" : $"{t.width}px {t.format}";
        // GPU bytes of a texture with its mips (Profiler.GetRuntimeMemorySizeLong needs a development build).
        static long TexBytes(Texture2D t)
        {
            if (t == null) return 0;
            long b = 0;
            for (int m = 0, w = t.width, h = t.height; m < t.mipmapCount; m++, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                long blocks = (long)((w + 3) / 4) * ((h + 3) / 4);
                switch (t.format)
                {
                    case TextureFormat.ETC_RGB4: case TextureFormat.ETC2_RGB: case TextureFormat.DXT1: case TextureFormat.BC4: b += blocks * 8; break;
                    case TextureFormat.ETC2_RGBA8: case TextureFormat.DXT5: case TextureFormat.BC7: case TextureFormat.BC5: case TextureFormat.ASTC_4x4: b += blocks * 16; break;
                    case TextureFormat.RGBA32: case TextureFormat.ARGB32: case TextureFormat.BGRA32: b += (long)w * h * 4; break;
                    case TextureFormat.RGB24: b += (long)w * h * 3; break;
                    default: b += (long)w * h * 4; break;
                }
            }
            return b;
        }

        // KTX for Unity (com.unity.cloud.ktx) is installed: the KTX2 maps can be used (else the JPEG/PNG ones are read).
        static bool KtxAvailable
        {
            get
            {
#if SB_KTX
                return true;
#else
                return false;
#endif
            }
        }
        static int _ktxFails;
        // Loads one KTX2 map: KTX for Unity transcodes it (Basis Universal ETC1S/UASTC) on a worker thread to what the
        // GPU supports (ETC2 or ASTC on Android, BC1/BC7 on Windows) and uploads it without a CPU copy. Its main-thread
        // parts (opening the file, then creating and uploading the texture in an async continuation) are timed through
        // TimedContext, so the SBPERF line compares like with like against the JPEG decodes.
        static IEnumerator LoadKtx(byte[] bytes, bool linear, Action<Texture2D> done, Action<double> mainMs)
        {
#if SB_KTX
            yield return HeavySlot();
            var data = new Unity.Collections.NativeArray<byte>(bytes, Unity.Collections.Allocator.Persistent);
            var ctx = new TimedContext(System.Threading.SynchronizationContext.Current);
            System.Threading.Tasks.Task<KtxUnity.TextureResult> task = null;
            ctx.Run(() =>
            {
                try { task = new KtxUnity.KtxTexture().LoadFromBytes(data.AsReadOnly(), linear); }
                catch (Exception ex) { Debug.LogWarning("Sigilbound: KTX2 map not loaded: " + ex.Message); }
            });
            while (task != null && !task.IsCompleted) yield return null;
            data.Dispose();
            Texture2D t = null;
            if (task != null && task.IsFaulted) Debug.LogWarning("Sigilbound: KTX2 map not loaded: " + task.Exception?.GetBaseException().Message);
            else if (task != null && task.Result != null && task.Result.errorCode != KtxUnity.ErrorCode.Success) Debug.LogWarning("Sigilbound: KTX2 map not loaded: " + task.Result.errorCode);
            else if (task != null && task.Result != null) t = task.Result.texture;
            if (t == null && ++_ktxFails <= 3) Debug.LogWarning("Sigilbound: KTX2 transcoding failed on this device");
            if (t != null) t.wrapMode = TextureWrapMode.Repeat;
            // Shading upgrade (2026-12-04): new textures come up bilinear, which snaps between mip levels (a visible band
            // across a hero walking toward the camera). Trilinear blends them; the albedo also gets 2x anisotropic for
            // the battle camera's slanted view of shoulders and heads. Costs a few GPU cycles per hero pixel, no memory.
            if (t != null) { t.filterMode = FilterMode.Trilinear; t.anisoLevel = linear ? 1 : 2; }
            mainMs(ctx.Ms);
            done(t);
#else
            mainMs(0); done(null); yield break;
#endif
        }

        // Runs code, and every continuation it posts (async/await), on the inner (Unity) context while adding up the
        // time they take: the main-thread cost of an async load.
        sealed class TimedContext : System.Threading.SynchronizationContext
        {
            readonly System.Threading.SynchronizationContext _inner;
            public double Ms, Longest;
            public int Slices;
            // Paced: a glTF load whose slices count toward the frame's shared glTF budget (LoadPacer, PerfPolicy.GltfDefer).
            // Label: logs "SBPERF gltf <label> slice" for any single slice of PerfPolicy.GltfSliceLogMs or more, in the frame
            // it ran, so a phone check spike carries it.
            public bool Paced;
            public string Label;
            public TimedContext(System.Threading.SynchronizationContext inner) { _inner = inner; }
            public void Run(Action a)
            {
                var prev = Current; SetSynchronizationContext(this);
                bool pace = Paced && _pacedDepth++ == 0;
                if (pace) { int f = Time.frameCount; if (f != _pacedFrame) { _pacedFrame = f; _pacedFrameMs = 0; } _pacedStart = PerfLog.Now; }
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try { a(); }
                finally
                {
                    double ms = sw.Elapsed.TotalMilliseconds;
                    Ms += ms; Slices++; if (ms > Longest) Longest = ms;
                    if (Paced && --_pacedDepth == 0) { _pacedFrameMs += ms; _pacedStart = 0; }
                    if (Label != null && ms >= PerfPolicy.GltfSliceLogMs) Debug.Log($"SBPERF gltf {Label} slice {ms:0.0} ms");
                    SetSynchronizationContext(prev);
                }
            }
            // Main-thread time paced glTF loads have used in this frame, the running slice included.
            static int _pacedFrame = -1, _pacedDepth;
            static double _pacedFrameMs;
            static long _pacedStart;
            public static double PacedMs() => (_pacedFrame == Time.frameCount ? _pacedFrameMs : 0) + (_pacedStart != 0 ? PerfLog.Ms(_pacedStart) : 0);
            public override void Post(System.Threading.SendOrPostCallback d, object state)
            {
                if (_inner != null) _inner.Post(_ => Run(() => d(state)), null); else Run(() => d(state));
            }
            public override void Send(System.Threading.SendOrPostCallback d, object state) => Run(() => d(state));
            public override System.Threading.SynchronizationContext CreateCopy() => this;
        }

        // Team-screen stalls (phone check, build 2128, SM-X700 on Low: 27 hitches up to 134 ms in the team step): opening the
        // team screen preloads a stage's Hollow enemies, eight glTF imports at once. glTFast's default agent breaks its work
        // at a 0.5-frame budget, but every import checks it on its own and the steps after its job waits don't check it at
        // all, so several imports' main-thread chunks (mesh creation, skins, clips, materials) landed in the same frame, on top
        // of the frame's heavy slot (a texture upload, a LOD1 build or a figure set-up). While loading, this agent also waits
        // when the heavy slot is taken this frame or paced glTF work already used its budget (PerfPolicy.GltfDefer); after
        // the load (instantiate) it is glTFast's default agent, unchanged.
        sealed class LoadPacer : GLTFast.IDeferAgent
        {
            readonly GLTFast.IDeferAgent _inner;
            public bool Loading = true;
            public LoadPacer(GLTFast.IDeferAgent inner) { _inner = inner; }
            bool Hold() => Loading && PerfPolicy.GltfDefer(PerfLog.Spread, _heavyFrame == Time.frameCount, TimedContext.PacedMs());
            public bool ShouldDefer() => Hold() || (_inner != null && _inner.ShouldDefer());
            public bool ShouldDefer(float duration) => Hold() || (_inner != null && _inner.ShouldDefer(duration));
            public async System.Threading.Tasks.Task BreakPoint() { if (ShouldDefer()) await System.Threading.Tasks.Task.Yield(); }
            public async System.Threading.Tasks.Task BreakPoint(float duration) { if (ShouldDefer(duration)) await System.Threading.Tasks.Task.Yield(); }
        }
        // glTFast's own default agent (a MonoBehaviour it creates once), taken from a throwaway import.
        static GLTFast.IDeferAgent _defaultAgent;
        static GLTFast.IDeferAgent DefaultAgent()
        {
            if (_defaultAgent == null || (_defaultAgent is UnityEngine.Object o && o == null))   // == null: Unity's fake null (L032)
            {
                var probe = new GLTFast.GltfImport(null, null, new SigilMaterialGenerator());
                _defaultAgent = probe.DeferAgent; probe.Dispose();
            }
            return _defaultAgent;
        }
        // One high-detail glTF import at a time (PerfPolicy.GltfMayStart).
        static bool _gltfBusy;
        // Models whose import is waiting for its turn (a count per model id: one model can queue as several cache keys).
        static readonly Dictionary<string, int> _gltfQueued = new Dictionary<string, int>();
        static void Queue(string id, int d)
        {
            _gltfQueued.TryGetValue(id, out int n); n += d;
            if (n > 0) _gltfQueued[id] = n; else _gltfQueued.Remove(id);
        }
        // Whether this unit's high-detail import is still waiting behind others (CharacterView's stand-in clock holds, L427).
        public static bool ImportQueued(Unit unit)
        {
            if (unit == null || _gltfQueued.Count == 0) return false;
            string id = unit.Titan ? TitanSpec.Current?.Model : unit.Template?.Id;
            return id != null && _gltfQueued.ContainsKey(id);
        }
        static float _gltfSince = -100f;

        // The LOD1 mesh: the full mesh's kept vertices (positions, normals, UVs, skin weights unchanged) and the
        // LOD's triangles, with the full mesh's bind poses and bounds. Checked against the full mesh first (vertex
        // and index counts, the first triangle and its positions); on any mismatch the hero keeps the full mesh.
        static Mesh BuildLodMesh(Mesh full, HdLod lod, string id, int level = 1)
        {
            try
            {
                if (full == null || !full.isReadable || full.subMeshCount != 1 || full.vertexCount != lod.FullVertices || full.GetIndexCount(0) != lod.FullIndices)
                { Debug.LogWarning($"Sigilbound: LOD1 of {id} doesn't match its mesh ({(full == null ? "none" : full.vertexCount + " vertices")}), using the full mesh"); return null; }
                var fullTris = full.GetTriangles(0);
                var tris = lod.UnityTriangles(fullTris[0], fullTris[1], fullTris[2]);
                var v = new List<Vector3>(full.vertexCount); full.GetVertices(v);
                bool samePos = tris != null;
                for (int k = 0; k < 3 && samePos; k++)
                {
                    var p = v[lod.FirstTriangle[k]]; // glTFast mirrors x (glTF is right-handed)
                    samePos = Mathf.Abs(Mathf.Abs(p.x) - Mathf.Abs(lod.FirstPositions[k * 3])) < 1e-3f && Mathf.Abs(p.y - lod.FirstPositions[k * 3 + 1]) < 1e-3f && Mathf.Abs(Mathf.Abs(p.z) - Mathf.Abs(lod.FirstPositions[k * 3 + 2])) < 1e-3f;
                }
                if (!samePos) { Debug.LogWarning($"Sigilbound: LOD1 of {id} doesn't match its mesh's vertex order, using the full mesh"); return null; }
                // Raw copy of each kept vertex, stream by stream, in the full mesh's own vertex layout: every attribute
                // keeps its exact format. (glTFast writes the skin as BlendWeight/BlendIndices vertex data, which
                // GetAllBoneWeights didn't return: the first try left LOD1 heroes unskinned, lying in their rig's space.)
                var attrs = full.GetVertexAttributes();
                var outData = Mesh.AllocateWritableMeshData(1);
                var o = outData[0];
                using (var inData = Mesh.AcquireReadOnlyMeshData(full))
                {
                    var src = inData[0];
                    o.SetVertexBufferParams(lod.Keep.Length, attrs);
                    for (int st = 0; st < src.vertexBufferCount; st++)
                    {
                        var from = src.GetVertexData<byte>(st); var to = o.GetVertexData<byte>(st);
                        int stride = from.Length / full.vertexCount;
                        if (stride * lod.Keep.Length != to.Length) throw new InvalidOperationException($"stream {st}: {stride} bytes per vertex, {to.Length} for {lod.Keep.Length}");
                        for (int i = 0; i < lod.Keep.Length; i++) Unity.Collections.NativeArray<byte>.Copy(from, lod.Keep[i] * stride, to, i * stride, stride);
                    }
                }
                bool wide = lod.Keep.Length > 65535;
                o.SetIndexBufferParams(tris.Length, wide ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16);
                if (wide) { var ix = o.GetIndexData<int>(); for (int i = 0; i < tris.Length; i++) ix[i] = tris[i]; }
                else { var ix = o.GetIndexData<ushort>(); for (int i = 0; i < tris.Length; i++) ix[i] = (ushort)tris[i]; }
                o.subMeshCount = 1;
                o.SetSubMesh(0, new UnityEngine.Rendering.SubMeshDescriptor(0, tris.Length), UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds | UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices);
                var m = new Mesh { name = full.name + "_LOD" + level };
                Mesh.ApplyAndDisposeWritableMeshData(outData, m, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
                m.bindposes = full.bindposes; // usually empty here: glTFast adds them at instantiation, where the LOD1 gets them (BuildHd)
                m.bounds = full.bounds;
                CopyBlendShapes(full, m, lod.Keep); // the face rig (face-rig.mjs, step 154) on the kept vertices
                if (full.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendIndices) != m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.BlendIndices))
                { UnityEngine.Object.Destroy(m); Debug.LogWarning($"Sigilbound: LOD1 of {id} lost its skin, using the full mesh"); return null; }
                m.UploadMeshData(true); // GPU copy only: nothing reads a hero mesh's vertices back
                return m;
            }
            catch (Exception ex) { Debug.LogWarning($"Sigilbound: LOD1 of {id} not built, using the full mesh: {ex.Message}"); return null; }
        }

        // Blend shapes of the full mesh onto a LOD mesh made of its kept vertices (same order as keep).
        internal static void CopyBlendShapes(Mesh full, Mesh lod, int[] keep)
        {
            int n = full.vertexCount;
            if (full.blendShapeCount == 0) return;
            Vector3[] dv = new Vector3[n], dn = new Vector3[n], dt = new Vector3[n];
            Vector3[] kv = new Vector3[keep.Length], kn = new Vector3[keep.Length], kt = new Vector3[keep.Length];
            for (int s = 0; s < full.blendShapeCount; s++)
                for (int f = 0; f < full.GetBlendShapeFrameCount(s); f++)
                {
                    full.GetBlendShapeFrameVertices(s, f, dv, dn, dt);
                    for (int i = 0; i < keep.Length; i++) { kv[i] = dv[keep[i]]; kn[i] = dn[keep[i]]; kt[i] = dt[keep[i]]; }
                    lod.AddBlendShapeFrame(full.GetBlendShapeName(s), full.GetBlendShapeFrameWeight(s, f), kv, kn, kt);
                }
        }

        // Starts loading these heroes' high-detail models in the background (menu lineup, the player's
        // team, the Titan before its fight), so their figures are ready when they are first shown.
        public static void Preload(IEnumerable<(string id, Element el, bool titan, bool hollow)> units)
        {
            if (!Available) return;
            foreach (var u in units)
            {
                var (id, el, titan, hollow) = u;
                string key = HdKey(id, el, titan, hollow);
                Kick("preload:" + key, () => PreloadOne(titan ? null : id, key, el, hollow));
            }
        }
        // id null: the Titan, whose model id comes from titan.json (read with the index).
        static IEnumerator PreloadOne(string id, string key, Element el, bool hollow)
        {
            yield return EnsureHdIndex();
            if (id == null) id = TitanSpec.Current.Model;
            if (_hd == null || !_hd.Contains(id)) yield break;
            yield return EnsureLibrary("ubc");
            yield return Shared("hd:" + key, () => LoadHd(id, key, el, hollow));
            if (!_hdLibs.ContainsKey(key) && _jobs.TryGetValue("hd:" + key, out var fin) && fin) _jobs.Remove("hd:" + key); // retry on the next request
        }
        // Starts a shared job without waiting for it.
        static void Kick(string key, Func<IEnumerator> work)
        {
            if (_jobs.ContainsKey(key)) return;
            if (_loader == null) { var go = new GameObject("HeroModelLoader"); UnityEngine.Object.DontDestroyOnLoad(go); _loader = go.AddComponent<Loader>(); }
            _jobs[key] = false;
            _loader.StartCoroutine(RunJob(key, work()));
        }

        // Removes every clip from an Animation (glTFast's auto-added ones) and its default clip.
        public static void ClearClips(Animation anim)
        {
            if (anim == null) return;
            var names = new List<string>();
            foreach (AnimationState st in anim) if (st != null) names.Add(st.name);
            foreach (var n in names) anim.RemoveClip(n);
            anim.clip = null;
        }

        static IEnumerator BuildHd(Unit unit, BodySpec body, Transform parent, Action<HeroModel> done, string hdId = null, bool hollow = false, bool titan = false, bool detail = false)
        {
            string id = hdId ?? unit.Template.Id;
            string cacheKey = HdKey(id, unit.El, titan, hollow, detail);
            yield return EnsureLibrary("ubc");
            var lib = Lib("ubc");
            if (lib == null || lib.Failed || parent == null) { done(null); yield break; }
            yield return Shared("hd:" + cacheKey, () => LoadHd(id, cacheKey, unit.El, hollow));
            if (!_hdLibs.TryGetValue(cacheKey, out var bk)) { ForgetHdJobs(cacheKey); done(null); yield break; }
            // Claim it before waiting for a heavy-work frame: an idle model loaded earlier in the run has an old Used time, and
            // the battle start's trim (or another model's load) evicted it during that wait, so the figure fell back to the
            // block stand-in ("SBMODEL hd corvan: FAILED, falling back" after Corvan loaded fine earlier in the same run).
            bk.Claimed = bk.Used = Time.unscaledTime;
            // Step 149: one figure's instantiate per frame, and its set-up in a frame of its own (HeavySlot, shared with the
            // texture uploads). A battle's figures used to arrive from the cache together and all build in the same frame
            // (the owner's S26+ check, build 299: 100 ms at battle start, 133 ms at the Titan's arrival).
            if (PerfLog.Spread) { yield return HeavySlot(); if (!_hdLibs.TryGetValue(cacheKey, out bk)) { Trace($"hd {cacheKey}: evicted while waiting to build"); ForgetHdJobs(cacheKey); done(null); yield break; } }
            PerfLog.Loading();
            if (parent == null) { Trace($"hd {cacheKey}: its figure was removed before it built"); done(null); yield break; }
            var holder = new GameObject("Model").transform;
            holder.SetParent(parent, false);
            bk.Live++; bk.Used = Time.unscaledTime;
            holder.gameObject.AddComponent<HdRef>().Key = cacheKey; // released when the figure is destroyed
            // Never seen in its bind (T) pose: the instance is built far below the arena, then kept unrendered until
            // its clips are on and the idle is sampled (in-house report 2026-11-28: Home at 2400x1080 caught the
            // heroes with their arms straight out while EnsureHdBodies was still loading). See Reveal.
            holder.localPosition = BuildAway;
            // Its main-thread time (the call and every continuation glTFast posts) goes to the SBPERF fig line.
            var instCtx = new TimedContext(System.Threading.SynchronizationContext.Current);
            System.Threading.Tasks.Task<bool> inst = null;
            instCtx.Run(() => inst = bk.Gltf.InstantiateMainSceneAsync(holder));
            while (inst != null && !inst.IsCompleted) yield return null;
            if (inst == null || inst.IsFaulted || !inst.Result || holder == null || holder.childCount == 0) { if (holder) UnityEngine.Object.Destroy(holder.gameObject); done(null); yield break; }
            if (PerfLog.Spread) yield return HeavySlot();
            PerfLog.Loading();
            if (holder == null) { done(null); yield break; }
            long setupT0 = PerfLog.Now; double setupMs = 0;
            holder.localPosition = Vector3.zero;
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                r.forceRenderingOff = true;
                // Every slot gets the hero's painted material, except a glass part's SB_Glass slot (HeroGlass): a hero without
                // that slot gets exactly what it got before. A glass-only renderer casts no shadow.
                bool glassOnly = HeroGlass.Dress(r, bk.Mat);
                r.shadowCastingMode = glassOnly ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    if (bk.Lod != null && smr.sharedMesh == bk.Full) // LOD1: same bones, fewer triangles
                    {
                        // glTFast gives a skinned mesh its bind poses only when the scene is instantiated (they come from the
                        // node's skin), so BuildLodMesh, which runs at load, copied none: a LOD1 with 0 bind poses isn't skinned
                        // and every LOD1 figure lay flat in its rig's space (laptop review 2026-11-29). Copy them here, once.
                        var fullPoses = bk.Full.bindposes;   // a copy; once per figure, not per frame
                        if (bk.Lod.bindposes.Length != fullPoses.Length) bk.Lod.bindposes = fullPoses;
                        if (bk.Lod.bindposes.Length > 0) smr.sharedMesh = bk.Lod;
                        else Debug.LogWarning($"Sigilbound: LOD1 of {id} has no bind poses, using the full mesh");
                    }
                }
            }
            // The clips' curve paths start at the glTF root node ("Armature/pelvis/..."), so the Animation must
            // sit on the object ABOVE that node. glTFast only makes a "Scene" object for files with several
            // root nodes; the high-detail files have one (Armature), which lands straight under the holder.
            // With the Animation on Armature itself no path matched and every hero stood in its bind pose.
            var root = holder.Find("Armature") != null ? holder.gameObject : holder.GetChild(0).gameObject;
            // Creature heroes (Core/Kit/Creatures.cs): their own clips, fixed scale, planted feet (CreatureRig).
            var creature = Creatures.Of(id);
            if (creature != null)
            {
                var c = Reveal(holder, CreatureRig.Setup(holder.gameObject, root, bk.Gltf.GetAnimationClips(), creature));
                Debug.Log($"SBPERF fig {cacheKey}: instantiate {instCtx.Ms:0.0} ms, set-up {PerfLog.Ms(setupT0):0.0} ms (creature rig)");
                done(c); yield break;
            }
            // Skeleton library (Core.RigProfiles, docs/sigilbound/art/SKELETON_LIBRARY.md): a migrated hero plays the shared
            // Humanoid clips on its own avatar (HumanoidRig); no RigExtras, no DigitigradeLegs, no per-hero clip overrides.
            // If the avatar or the baked clips are missing, the hero falls back to the legacy path below.
            string profileId = titan ? "titan" : id;
            HumanoidRig hr = RigProfiles.Migrated(profileId) ? HumanoidRig.Setup(root, holder, RigProfiles.Of(profileId)) : null;
            Trace($"{id}: rig {(hr != null ? "humanoid " + hr.Profile.Skeleton : RigProfiles.Of(profileId) != null ? "LEGACY (humanoid setup failed)" : "legacy")}");
            // Physics standard (Core/Rig/RigPhysics.cs): body colliders and chains on every library rig.
            if (hr != null) root.AddComponent<BodyPhysics>().Init(holder, hr.Profile);
            Animation anim = null;
            bool rigExt = false;
            var spec = titan ? TitanSpec.Current : null;
            if (hr == null)
            {
                anim = root.TryGetComponent<Animation>(out var hasAnim) ? hasAnim : root.AddComponent<Animation>();   // never ?? on a component: the editor's fake null defeats it
                // glTFast already put the model's own clips on this Animation (it adds one for any file with clips),
                // under their file names: a digitigrade hero's baked leg clips carry the shared clips' names. Left
                // there, they took the shared clips' place (the GetClip check below skips names that exist), no clip
                // moved the body and RigExtras' rest fix compounded every frame (build 180: Tansy and Corran
                // exploded). Start empty; the model's clips go back where they belong (an embedded Titan's below,
                // DigitigradeLegs' layered "~legs" twins).
                ClearClips(anim);
                // A separately rigged Titan brings its own clips ("clips": "embedded"); the shared UAL set is added
                // too, and only clips whose names the model doesn't have.
                if (spec != null && spec.Clips == "embedded")
                    foreach (var c in bk.Gltf.GetAnimationClips() ?? new AnimationClip[0]) if (c != null && !c.name.Contains("TPose")) anim.AddClip(c, c.name);
                foreach (var c in lib.Gltf.GetAnimationClips() ?? new AnimationClip[0]) if (c != null && !c.name.Contains("TPose") && anim.GetClip(c.name) == null) anim.AddClip(c, c.name);
                anim.playAutomatically = false; // never fall back to a default clip (the T-pose reference)
                // Creature rig extensions (tail, jaw, longer neck, digitigrade legs, wing bones; kit_rig.py):
                // re-apply this hero's rest-pose changes over the humanoid clips and drive the extra bones.
                // Not on a Titan with its own clips (titan_moves.py): they are authored on its own rest pose and its aliases
                // cover every clip the battle asks for, so there is nothing to re-express; the rest fix running in the frames
                // before its first clip (or on bones its clips don't key) only bent it (in-house build 190: a mangled Titan).
                bool ownTitanClips = spec != null && spec.Clips == "embedded" && bk.Gltf.GetAnimationClips() is AnimationClip[] tc && tc.Length > 0;
                rigExt = RigExtras.Needed(holder) && !ownTitanClips;
                if (rigExt) root.AddComponent<RigExtras>().Init(holder, lib.Prototype, anim);
                // Digitigrade legs (animal-folk; blenderforge/i3d_legs.py): the hero's own baked leg clips, layered
                // over the shared clips of the same name on the legs only.
                if (DigitigradeLegs.Needed(holder)) root.AddComponent<DigitigradeLegs>().Init(holder, anim, bk.Gltf.GetAnimationClips());
            }
            // Forearm twist helpers (Tools~/models/forearm_twist.mjs, L376): the clip's forearm roll spread from elbow to wrist.
            if (ForearmTwist.Needed(holder)) root.AddComponent<ForearmTwist>().Init(holder);
            // Physics standard (Core/Rig/RigPhysics.cs, docs/sigilbound/art/PHYSICS.md): every hero gets the body collider
            // set - a library rig got its BodyPhysics above; a legacy hero gets one from the default biped profile here (no
            // chains of its own). Spring chains in the GLB (sb_* nodes: capes, skirts, tails, hair) collide with it.
            var bodyPhys = root.GetComponent<BodyPhysics>();
            if (bodyPhys == null) { bodyPhys = root.AddComponent<BodyPhysics>(); bodyPhys.Init(holder, RigProfiles.Legacy(profileId)); }
            if (hr == null && !titan && FallPoseRig.Needed(id)) root.AddComponent<FallPoseRig>().Init(holder, id, anim);
            if (SpringBones.Needed(holder)) root.AddComponent<SpringBones>().Init(holder, id, bodyPhys);
            if (!hollow && !titan && HornFireOf.ContainsKey(id)) root.AddComponent<HornFire>().Init(holder);
            if (Companion.Needed(holder)) root.AddComponent<Companion>().Init(holder);   // a companion in the GLB (Gloam's Wisp)
            if (titan)
            {
                root.AddComponent<HandGrip>(); ApplyGlowCut(holder);
                // Its own clips are authored on its own rest pose: RigExtras must not re-express them (only shared ones).
                if (hr == null && spec.Clips == "embedded" && root.GetComponent<RigExtras>() is RigExtras rx)
                    foreach (var c in bk.Gltf.GetAnimationClips() ?? new AnimationClip[0]) if (c != null) rx.Own.Add(c.name);
                // Seams and core flaring in wind-ups, the breathing core, ridge glow and the crystals breaking off.
                root.AddComponent<TitanBody>().Init(holder, unit.El, anim, hr);
            }
            else if (AnimStyle.HdGrips(id))
            {
                var grip = root.AddComponent<HandGrip>(); grip.Side = Impact.FamilyOf(id) == WeaponFamily.Bow ? "l" : "r"; // bows: the left hand
                // the weapon in the left fist and a bare right fist (Bastian's card): both hands close, the empty one tighter
                if (AnimStyle.HdLeftWeapon(id)) { grip.CurlDeg = AnimStyle.FistCurl; root.AddComponent<HandGrip>().Side = "l"; }
            }
            // The rig is in metres with the head bone near 1.6 m: scale to the battle's hero height.
            float headY = 1.6f;
            var head = BodyShaper.Find(holder, spec != null ? spec.HeadBone : "Head");
            if (head != null) headY = Mathf.Max(0.5f, holder.InverseTransformPoint(head.position).y);
            else if (spec != null) { float top = MeshTop(holder); if (top > 0.1f) headY = top / (float)spec.HornTop; } // no head bone: the mesh top is the horn tips
            // a creature's longer neck raises its head (not the Titan: titan.json names its head bone): size it by where a humanoid head would sit
            var neck = rigExt && !titan ? BodyShaper.Find(holder, "neck_01") : null;
            if (neck != null) headY = Mathf.Max(0.5f, holder.InverseTransformPoint(neck.position).y + 0.08f);
            // Height and build from the approved design (heroes_hd/body.json): gnomes stand short, golems tall and broad.
            setupMs += PerfLog.Ms(setupT0);
            yield return EnsureHdBodies();
            if (holder == null) { done(null); yield break; }
            setupT0 = PerfLog.Now;
            float hgt = (float)body.H, bulk = 1f;
            if (_hdBody != null && _hdBody.TryGetValue(id, out var hb)) { hgt = hb.h; bulk = hb.b; }
            // The high-detail Titan towers over the team: its head lands at TitanSpec.Head in the battle (6.24 m;
            // heroes 1.85). The model sits inside the view's own Titan scale (ViewScale, 1.3), so it is built to
            // Head / ViewScale here; it used to take the full 6.24 m and the view scaled it again to 8.1 m,
            // which put its horns through its name tag and out of every framed camera (art review H3).
            float k = (titan ? (float)spec.ModelHead : 1.85f * hgt) / headY;
            if (titan) bulk = (float)spec.Bulk; // a broad stone colossus, not a stretched hero
            holder.localScale = new Vector3(k * bulk, k, k * bulk);
            // Feet on the ground: the lowest point of the mesh at y 0, plus the data's offset.
            if (titan)
            {
                float lift = (float)spec.FootOffset;
                if (spec.AutoGround) { float low = MeshBottom(holder); if (!float.IsNaN(low)) lift -= low; }
                holder.localPosition += Vector3.up * lift / Mathf.Max(0.01f, holder.parent != null ? holder.parent.lossyScale.y : 1f);
            }
            HeroModel model;
            if (hr != null)
            {
                var style = titan ? AnimStyle.TitanHd : AnimStyle.Hd(id);
                if (!titan) style.IdleSpeed *= hr.Gait.IdleTempo;
                // a hero's own walk, run and stun answer for the shared ones here too (HdAliasesFor, as the legacy path below): with the
                // shared aliases a skeleton-library hero ran the shared jog and walk, so no chain hero's own Walk/Run ever played (L455)
                model = new HeroModel(holder.gameObject, hr, titan ? (float)(spec.HornWorld / spec.ViewScale) : 2.3f * hgt, style, titan ? TitanAliases() : AnimStyle.HdAliasesFor(id));
            }
            else model = titan ? new HeroModel(holder.gameObject, anim, (float)(spec.HornWorld / spec.ViewScale), AnimStyle.TitanHd, TitanAliases())
                               : new HeroModel(holder.gameObject, anim, 2.3f * hgt, AnimStyle.Hd(id), AnimStyle.HdAliasesFor(id));
            bodyPhys.Model = model;
            var shown = Reveal(holder, model);
            setupMs += PerfLog.Ms(setupT0);
            Debug.Log($"SBPERF fig {cacheKey}: instantiate {instCtx.Ms:0.0} ms, set-up {setupMs:0.0} ms ({(hr != null ? "humanoid" : "legacy")} rig)");
            done(shown);
        }

        // Where a model is instantiated (out of every camera) until its instance is complete.
        static readonly Vector3 BuildAway = new Vector3(0, -1000, 0);
        // Shows a built model: its idle (started by the HeroModel) sampled now, then its renderers on, so the first
        // frame it is drawn is already the idle pose, not the bind pose.
        static HeroModel Reveal(Transform holder, HeroModel m)
        {
            if (holder == null) return m;
            m?.SampleNow();
            HeroForms.Show(holder, 1);   // a two-form hero starts in form 1 (the pomegranate; the seed-blade's bone at zero)
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
            return m;
        }

        static Dictionary<string, string> TitanAliases()
        {
            var d = new Dictionary<string, string>(AnimStyle.TitanHdAliases);
            foreach (var kv in TitanSpec.Current.Aliases) d[kv.Key] = kv.Value;
            return d;
        }
        // Lowest / highest point of a model's meshes in world metres above the view's root, NaN / 0 if none.
        static float MeshBottom(Transform holder)
        {
            float low = float.PositiveInfinity; var root = holder.parent != null ? holder.parent : holder;
            // From the meshes' bind-pose bounds (a renderer's world bounds aren't refreshed until it is drawn).
            foreach (var r in holder.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh == null) continue;
                var b = r.sharedMesh.bounds;
                for (int i = 0; i < 4; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, b.min.y, (i & 2) == 0 ? b.min.z : b.max.z);
                    low = Mathf.Min(low, r.transform.TransformPoint(corner).y - root.position.y);
                }
            }
            return float.IsInfinity(low) ? float.NaN : low;
        }
        static float MeshTop(Transform holder)
        {
            float top = 0;
            foreach (var r in holder.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.sharedMesh != null) top = Mathf.Max(top, r.sharedMesh.bounds.max.y);
            return top;
        }

        // ---------- baked free-path heroes ----------
        static HashSet<string> _baked;
        static readonly Dictionary<string, (GLTFast.GltfImport gltf, Material mat)> _bakedLibs = new Dictionary<string, (GLTFast.GltfImport, Material)>();

        static IEnumerator LoadBakedIndex()
        {
            var set = new HashSet<string>();
            byte[] bytes = null;
            yield return ReadBytes(Path.Combine("heroes", "index.txt"), b => bytes = b);
            if (bytes != null)
                foreach (var line in System.Text.Encoding.UTF8.GetString(bytes).Split('\n'))
                    if (line.Trim().Length > 0) set.Add(line.Trim());
            _baked = set;
        }

        // Decodes a JPEG/PNG into a mip-mapped texture. Unless the caller still needs the pixels, the CPU copy
        // is dropped after upload (markNonReadable), which halves its memory.
        // For models loaded beside the heroes (Hell's Puzzle, Client/HellsPuzzle.cs): the same packed-and-gzipped read, image
        // decode, glow-to-mask rule (blue = glow, matte) and glTF loader (our URP materials, legacy clips).
        public static IEnumerator ReadModelFile(string file, Action<byte[]> done) => ReadBytes(file, done);
        public static Texture2D DecodeImage(byte[] bytes, bool linear, bool readable = false) => LoadPng(bytes, linear, readable);
        public static Color32[] GlowMask(Color32[] glow, int w, int h) => MaskFromGlow(glow, w, h);
        public static GLTFast.GltfImport NewImport() => new GLTFast.GltfImport(null, null, new SigilMaterialGenerator());
        public static GLTFast.ImportSettings LegacyClips => new GLTFast.ImportSettings { AnimationMethod = GLTFast.AnimationMethod.Legacy, GenerateMipMaps = false };

        static Texture2D LoadPng(byte[] bytes, bool linear, bool readable = false)
        {
            if (bytes == null) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
            if (t.LoadImage(bytes, !readable)) return t;
            UnityEngine.Object.Destroy(t);
            return null;
        }

        // The baked GLB (same skeleton as its base model, no clips, no material) with the painted
        // albedo + glow PNGs, animated by the base model's own clips (identical node names and rest
        // transforms) plus the shared UAL clips.
        static IEnumerator BuildBaked(Unit unit, HeroLook look, BodySpec body, Transform parent, Action<HeroModel> done)
        {
            string id = unit.Template.Id, baseModel = Looks.BakedBaseOf(id);
            yield return EnsureLibrary(baseModel);
            yield return EnsureUal();
            var lib = Lib(baseModel);
            if (lib == null || lib.Failed || parent == null) { done(null); yield break; }
            if (!_bakedLibs.TryGetValue(id, out var bk))
            {
                byte[] glb = null, alb = null, glow = null;
                yield return ReadBytes(Path.Combine("heroes", $"SB_Hero_{id}_LOD0.glb"), b => glb = b);
                yield return ReadBytes(Path.Combine("heroes", $"SB_Hero_{id}_albedo.png"), b => alb = b);
                yield return ReadBytes(Path.Combine("heroes", $"SB_Hero_{id}_glow.png"), b => glow = b);
                if (glb == null || alb == null) { done(null); yield break; }
                var gltf = new GLTFast.GltfImport(null, null, new SigilMaterialGenerator());
                var load = gltf.LoadGltfBinary(glb, null, new GLTFast.ImportSettings { AnimationMethod = GLTFast.AnimationMethod.Legacy, GenerateMipMaps = false });
                while (!load.IsCompleted) yield return null;
                if (load.IsFaulted || !load.Result) { Debug.LogWarning($"Sigilbound: couldn't load the baked {id}"); done(null); yield break; }
                var mat = new Material(Materials.Lit(Color.white, 0, 0.25f)) { name = "Baked_" + id };
                var albTex = LoadPng(alb, false);
                mat.mainTexture = albTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albTex);
                var glowTex = LoadPng(glow, false);
                if (glowTex != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", glowTex);
                    mat.SetColor("_EmissionColor", Color.white * 1.5f);
                }
                bk = (gltf, mat); _bakedLibs[id] = bk;
            }
            var holder = new GameObject("Model").transform;
            holder.SetParent(parent, false);
            holder.localPosition = BuildAway; // out of sight while it instantiates (see Reveal)
            var inst = bk.gltf.InstantiateMainSceneAsync(holder);
            while (!inst.IsCompleted) yield return null;
            if (inst.IsFaulted || !inst.Result || holder == null || holder.childCount == 0) { Trace($"baked {id}: instantiate failed {inst.Exception?.GetBaseException().Message}"); if (holder) UnityEngine.Object.Destroy(holder.gameObject); done(null); yield break; }
            holder.localPosition = Vector3.zero;
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = bk.mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            // Clips: the base model's own, on the same root the base instance gets its Animation on.
            var root = holder.GetChild(0).gameObject;
            var anim = root.TryGetComponent<Animation>(out var hasAnim) ? hasAnim : root.AddComponent<Animation>();   // never ?? on a component: the editor's fake null defeats it
            foreach (var c in lib.Gltf.GetAnimationClips() ?? new AnimationClip[0]) if (c != null) anim.AddClip(c, c.name);
            if (lib.Ual == null) lib.Ual = BuildUal(baseModel, anim.transform);
            foreach (var c in lib.Ual) anim.AddClip(c, c.name);
            float k = 1.85f / Mathf.Max(0.1f, lib.HeadY) * (float)body.H;
            holder.localScale = Vector3.one * k;
            done(Reveal(holder, new HeroModel(holder.gameObject, anim, 2.3f * (float)body.H, AnimStyle.For(id))));
        }

        // Applies the hero's colour roles (three3d.mjs buildRigged recolour), trims hair for shaved
        // or bald heroes, hides hoods/hair/crowns the hero doesn't wear, and gives the Titan its
        // glowing element maw.
        static void Recolour(Transform root, string baseModel, HeroLook look, BodySpec body, bool hollow, Element el)
        {
            var colors = look == null ? Looks.TitanColors : Looks.RoleColors(look, hollow);
            var hide = new HashSet<string>(body.Hide ?? new string[0]);
            bool showCrown = look != null && look.Gear == "crown" && !hide.Contains("crown");
            var elColor = Palette.Element(el);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Kit", StringComparison.Ordinal)) continue;
                string srcBase = baseModel, kind = "";
                for (var p = r.transform; p != null && p != root; p = p.parent) { var tag = p.GetComponent<BodyShaper.PartTag>(); if (tag != null) { srcBase = tag.SrcBase; kind = tag.Kind; break; } }
                bool isHead = kind == "head";
                var mats = r.sharedMaterials;
                if (look != null && isHead && srcBase != "hooded" && (body.Shave || body.Bald) && r is SkinnedMeshRenderer smr)
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && Looks.RoleOf(srcBase, true, StripName(mats[i].name)) == "hair") BodyShaper.TrimHair(smr, i, body.Bald ? "beard" : "scalp");
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string role = Looks.RoleOf(srcBase, isHead, StripName(mats[i].name));
                    var m = mats[i];
                    if ((role == "crown" && !showCrown) || role == "tongue" || (role != null && (hide.Contains(role) || hide.Contains(kind + ":" + role)))) { mats[i] = Materials.Invisible(); continue; }
                    if (role == "maw") { mats[i] = Materials.Glow(elColor * 0.3f, elColor, 1.8f); continue; }
                    if (role == "eye" && (hollow || (look != null && look.Glow != null))) { var c = Palette.Hex(colors["eye"]); mats[i] = Materials.Glow(c, c, 3f); continue; }
                    Color col = role != null && colors.TryGetValue(role, out var hex) ? Palette.Hex(hex) : hollow ? Color.Lerp(Materials.BaseColor(m), Palette.Hex("#2e1f33"), 0.5f) : Materials.BaseColor(m);
                    bool shiny = (role == "armor" && srcBase == "monarch") || role == "trim" || role == "blade" || role == "crown";
                    if (look == null)
                    {
                        // Titan: dark basalt with glowing seams in the day's element (crackMaterial on Yeti_Main/Secondary).
                        bool seams = role == "stone" || role == "stoneDark";
                        mats[i] = CharacterLook.ShaderAvailable ? CharacterLook.For(col, seams ? "stone" : "default", Color.black, seams, elColor) : Materials.Lit(col, 0f, 0.05f);
                    }
                    else if (CharacterLook.ShaderAvailable)
                        mats[i] = CharacterLook.For(col, CharacterLook.RoleFromGame(role, srcBase, StripName(m.name)), hollow ? Palette.Hex("#ff3355") : elColor);
                    else mats[i] = Materials.Lit(col, shiny ? 0.3f : 0f, shiny ? 0.5f : 0.2f);
                }
                r.sharedMaterials = mats;
            }
        }
        static string StripName(string n) => n.Replace(" (Instance)", "");

        // glTFast material generator that makes our URP materials directly (so glTFast's own shader
        // graphs aren't needed in the build); colours are replaced by Recolour right after.
        sealed class SigilMaterialGenerator : GLTFast.Materials.IMaterialGenerator
        {
            public Material GetDefaultMaterial(bool pointsSupport = false) => Materials.Lit(Color.grey, 0, 0.2f);
            public Material GenerateMaterial(GLTFast.Schema.MaterialBase gltfMaterial, GLTFast.IGltfReadable gltf, bool pointsSupport = false)
            {
                var c = gltfMaterial.PbrMetallicRoughness != null ? gltfMaterial.PbrMetallicRoughness.BaseColor : Color.white;
                var m = new Material(Materials.Lit(c.gamma, 0, 0.2f)) { name = gltfMaterial.name }; // own instance: the name carries the role
                return m;
            }
            public void SetLogger(GLTFast.Logging.ICodeLogger logger) { }
        }
#else
        public static IEnumerator Build(Unit unit, GearLook gear, Transform parent, Action<HeroModel> done) { done(null); yield break; }
        public static void Preload(IEnumerable<(string id, Element el, bool titan, bool hollow)> units) { }
        public static bool ImportQueued(Unit unit) => false;
#endif
    }
}
