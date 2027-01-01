// A hero on the battlefield. Loads the hero's recoloured CC0 GLB model with glTFast
// (HeroModels) and plays its clips; while it loads, or if it can't, shows a stylized placeholder
// built from Unity's primitive shapes in the hero's colours, animated in code. A prefab at
// Resources/Heroes/<heroId> overrides both: one made by the art import tool (with a HeroRig) plays
// the full battle choreography; a hand-made one with an Animator gets triggers Attack / Cast / Hit / Die.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class CharacterView : MonoBehaviour
    {
        public Unit Unit;
        public GearLook Gear;             // equipped gear shown on the model (rarity and set)
        public HeroModel Hero => _model;
        // True from the start of a model load until HeroModels.Build has revealed it (or the block stand-in shows):
        // the menus draw a soft placeholder there meanwhile (LoadingPlaceholder, in-house report S4), never a gap.
        public bool AwaitingModel { get; private set; }
        // Effects round 8 (smoke 12-1, 15-1: a dark ellipse where a foe still loading stood): the contact shadow shows only
        // with a body above it (the model, or the stand-in once the load is slow or fails).
        Transform _shadow;
        void ShadowFollowsBody() { if (_shadow != null) _shadow.gameObject.SetActive(!AwaitingModel); }
        public Vector3 Home => _home;
        public string LineupKey;   // who and in what gear, for App.UpdateLineup
        // Thrown back from `from` by `dist` metres and back again (Titan finishers): out 0.14 s, hold, back 0.5 s.
        public void Shove(Vector3 from, float dist) { if (!gameObject.activeInHierarchy) return; if (_hitCo != null) { StopCoroutine(_hitCo); _hitCo = null; } StartCoroutine(ShoveRoutine(from, dist)); }
        IEnumerator ShoveRoutine(Vector3 from, float dist)
        {
            var dir = transform.position - from; dir.y = 0; if (dir.sqrMagnitude < 1e-4f) dir = -transform.forward; dir.Normalize();
            var start = transform.position; var outPos = start + dir * dist;
            if (_model != null && !_dead) _model.Hit(true);
            for (float t = 0; t < 0.14f; t += Time.deltaTime) { float k = t / 0.14f; transform.position = Vector3.Lerp(start, outPos, 1 - (1 - k) * (1 - k)) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.25f * dist; yield return null; }
            transform.position = outPos;
            yield return new WaitForSeconds(0.15f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime) { transform.position = Vector3.Lerp(outPos, _home, EaseIO(t / 0.5f)); yield return null; }
            transform.position = _home;
        }
        public Transform Model, ArmR, ArmL, HeadTop, Aura, Ring;
        Animator _animator;
        HeroModel _model;
        Transform _hollow;   // a Hollow enemy's model (HollowLook): it crumbles away after the fall
        Vector3 _home; Quaternion _homeRot;
        float _phase; bool _busy; bool _dead;

        // ---------- materials ----------
        static Material Lit(Color c) => Materials.Lit(c, 0f, 0.35f);
        // Unlit materials are new instances (the ring and aura change colour per unit). Those made while a
        // view is built belong to it and are destroyed with it (code review L10: they used to leak, a few per
        // unit per battle, which added up over auto-replay).
        static List<Material> _capture;
        List<Material> _owned;
        public static Material Unlit(Color c) { var m = Materials.Unlit(c); _capture?.Add(m); return m; }
        void OnDestroy()
        {
            if (_owned == null) return;
            foreach (var m in _owned) if (m != null) Destroy(m);
            _owned = null;
        }

        static Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }
        static Transform Pivot(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = pos; return t;
        }

        static Material _blob;
        static Material BlobMaterial
        {
            get
            {
                if (_blob != null) return _blob;
                const int n = 64;
                var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ContactShadow" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f) * 2 - 1, v = y / (n - 1f) * 2 - 1, d = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v));
                    px[y * n + x] = new Color32(0, 0, 0, (byte)(255 * Mathf.Pow(1 - d, 1.6f)));
                }
                t.SetPixels32(px); t.Apply();
                _blob = Materials.Unlit(new Color(0, 0, 0, 0.55f)); _blob.mainTexture = t; _blob.name = "ContactShadow"; // shared by all views
                return _blob;
            }
        }

        // ---------- construction ----------
        public static CharacterView Create(Unit unit, Vector3 pos, bool faceForward, float scale) =>
            Create(unit, pos, faceForward ? 0f : 180f, scale);

        // yaw: degrees around Y, 0 = facing +Z (battle units face the rune circle's centre).
        public static CharacterView Create(Unit unit, Vector3 pos, float yaw, float scale, GearLook gear = null)
        {
            var outer = _capture; var owned = new List<Material>(); _capture = owned;
            try
            {
                var v = CreateView(unit, pos, yaw, scale, gear);
                v._owned = owned;
                return v;
            }
            finally { _capture = outer; }
        }
        static CharacterView CreateView(Unit unit, Vector3 pos, float yaw, float scale, GearLook gear)
        {
            var root = new GameObject(unit.Name).transform;
            root.position = pos;
            root.rotation = Quaternion.Euler(0, yaw, 0);
            var view = root.gameObject.AddComponent<CharacterView>();
            view.Unit = unit; view.Gear = gear;
            PropDropLayer.Attach(view);   // long props laid down when the hero goes down (PropDrop)
            view.Model = Pivot("Model", root, Vector3.zero);
            view.Model.localScale = Vector3.one * scale;

            var prefab = unit.Titan ? null : Resources.Load<GameObject>($"Heroes/{unit.Template.Id}");
            GameObject inst = null;
            if (prefab != null)
            {
                inst = Instantiate(prefab, view.Model);
                inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity;
                // Imported hero art (HeroRig, from the art pipeline): driven like the GLB heroes. If the
                // prefab can't animate, drop it and use today's GLB hero / placeholder path instead.
                var rig = inst.GetComponent<HeroRig>();
                if (rig != null)
                {
                    var built = rig.Setup(unit, gear);
                    if (built != null)
                    {
                        view._model = built;
                        view.HeadTop = Pivot("HeadTop", view.Model, new Vector3(0, built.Height * 0.87f, 0));
                    }
                    else { Destroy(inst); inst = null; }
                }
                else
                {
                    // A hand-made prefab with an Animator using the triggers Attack / Cast / Hit / Die.
                    view._animator = inst.GetComponentInChildren<Animator>();
                    view.HeadTop = Pivot("HeadTop", view.Model, new Vector3(0, 2.0f, 0));
                }
            }
            if (inst == null)
            {
                if (unit.Titan) view.BuildTitan();
                else view.BuildPlaceholder(!unit.Ally && !unit.Rival);
                if (HeroModels.Available) { view.ShowStandIn(false); view.StartCoroutine(view.LoadModel()); }
                else Debug.Log("SBMODEL glTFast not compiled in: stand-in for " + unit.Template.Id);
            }

            // Element aura disc and selection ring at the feet.
            // Contact shadow: a soft dark blob under the feet (grounds units on every tier, also where
            // real shadows are off), sized to the unit; the Titan's is wider.
            var blob = Part(PrimitiveType.Quad, root, new Vector3(0, 0.006f, 0), new Vector3(1, 1, 1) * scale * (unit.Titan ? 2.6f : 1.05f), BlobMaterial, new Vector3(90, 0, 0));
            blob.name = "ContactShadow";
            view._shadow = blob.transform; view.ShadowFollowsBody();
            // No coloured element disc (owner-approved battle layout: the element shows on the bar's level badge). The turn
            // cue is a soft ring on the ground (SoftRing), lit by SetHighlight for the unit whose turn it is, a target, or
            // the boss's warm glow.
            var rm = Unlit(new Color(1, 1, 1, 0f)); rm.mainTexture = SoftRing;
            view.Ring = Part(PrimitiveType.Quad, root, new Vector3(0, 0.025f, 0), new Vector3(1.7f, 1.7f, 1f) * scale * (unit.Titan ? 2.2f : 1f), rm, new Vector3(90, 0, 0));
            view.Ring.name = "TurnRing";
            view.Ring.GetComponent<Renderer>().enabled = false;   // lit by SetHighlight (L449)
            view._home = root.position; view._homeRot = root.rotation;
            view._phase = Random.value * 10f;
            return view;
        }

        // Back to its spot and idle, unfrozen (a Titan move cut short by a retreat left it mid-leap).
        // Placed for a new shot (the end of a fight): this is where the hero stands from now on.
        public void StandAt(Vector3 at, Quaternion facing) { StopAllCoroutines(); _hitCo = null; _home = at; _homeRot = facing; transform.position = at; transform.rotation = facing; }
        // Team setup: a hero moving up when a place before them empties. Nothing is stopped: a model still loading goes on loading.
        public void ShiftTo(Vector3 at, Quaternion facing) { _home = at; _homeRot = facing; transform.position = at; transform.rotation = facing; }
        public void ResetToHome()
        {
            if (_turnCo != null) { StopCoroutine(_turnCo); _turnCo = null; }
            transform.position = _home; transform.rotation = _homeRot;
            if (_model != null) { _model.SetFrozen(false); _model.Idle(0.1f); }
        }

        // Swap the placeholder for the real model once glTFast has built it.
        IEnumerator LoadModel()
        {
            Debug.Log($"SBMODEL view {Unit?.Template?.Id}: loading (active={gameObject.activeInHierarchy})");
            var holder = new GameObject("GLB").transform;
            holder.SetParent(Model, false);
            HeroModel built = null;
            AwaitingModel = true;
            // The block stand-in stays hidden while the real model loads (owner report 2026-11-26: the menu
            // heroes and the Titan showed the old figures first, then swapped). It only appears if the load
            // is slow or fails, so a unit is never invisible for long.
            // The clock runs only while this unit's import is not waiting its turn (PerfPolicy.StandInDue, L427).
            bool finished = false;
            StartCoroutine(StandInIfSlow(() => finished));
            yield return HeroModels.Build(Unit, Gear, holder, m => built = m);
            finished = true; AwaitingModel = false; ShadowFollowsBody();
            Debug.Log($"SBMODEL view {Unit?.Template?.Id}: {(built != null ? "model shown" : "kept the stand-in")}");
            if (this == null) yield break;
            if (built == null) { if (holder) Destroy(holder.gameObject); ShowStandIn(true); CountStandIn("load failed", 0, 0); yield break; }
            foreach (Transform child in Model) if (child != holder && child != HeadTop) child.gameObject.SetActive(false);
            // The block stand-in bobs on Model (Update, plus or minus 2.5 cm from a random phase) until the real model is here. Put
            // Model back on the ground, or the hero keeps whatever height the bob had that frame, up to 5 cm apart per load (L377).
            Model.localPosition = Vector3.zero;
            StartCoroutine(PopIn(holder));
            Adopt(built, holder);
        }

        // The model this view plays from now on: its face, buff posture and the marker over its head.
        void Adopt(HeroModel built, Transform holder)
        {
            _model = built;
            if (_onMenu) built.SetMenu(true);
            // Face rig (step 154): idle blinks, pained on hits, cheer on victory, eyes shut on death. Null without a rig.
            _face = FaceRig.Attach(built.Root);
            if (_face != null && _dead) _face.Set(FaceExpression.Dead);
            // Hollow enemies: a red outline and glowing eyes on the dark body (art review M2).
            // It takes shape out of embers first; an older model, whose shader can't crumble, is dressed at once.
            if (Unit != null && !Unit.Ally && !Unit.Rival && !Unit.Titan)
            {
                _hollow = holder; bool hd = HeroModels.IsHd(holder);
                if (hd && !_dead) StartCoroutine(HollowLook.Arrive(holder, transform, _shadow, true, Random.value * (float)BattleFx.ArriveStagger, () => this != null && !_dead));
                else HollowLook.Apply(holder, transform, hd);
            }
            ArmL = ArmR = null;
            // Additive buff/debuff posture over the clips (MECHANICS.md 3.1).
            _posture = built.Root.AddComponent<PostureLayer>();
            _posture.Persistent = () =>
            {
                if (_dead || Unit == null) return (0f, 0f, false);
                bool buff = false, debuff = false, tremor = false;
                foreach (var e in Unit.Effects)
                {
                    if (e.Type == FxType.Stun) continue; // the dazed loop says it
                    if (FxDef.IsBuff(e.Type)) buff = true; else debuff = true;
                    if (e.Type == FxType.Poison || e.Type == FxType.Burn) tremor = true;
                }
                return (buff ? 1f : 0f, debuff ? 1f : 0f, tremor && !Unit.Titan);
            };
            if (HeadTop == null) HeadTop = Pivot("HeadTop", Model, Vector3.zero);
            HeadTop.SetParent(Model, false);
            HeadTop.gameObject.SetActive(true);
            HeadTop.localPosition = new Vector3(0, built.Height * 0.87f, 0);
            if (_dead) built.Die();
        }

        // The hero page's close-up asks for the hero's close-up model (HeroModels.HasCloseUp). It is built beside the shown figure, still
        // unseen, and takes its place in one frame, in the same pose; if it can't be built the figure stays as it is.
        public bool CloseUpShown { get; private set; }
        public bool CloseUpLoading { get; private set; }
        bool _closeUpAsked;
        public void ShowCloseUp()
        {
            if (_closeUpAsked || _model == null || AwaitingModel || _dead || Unit == null || Unit.Titan || !HeroModels.HasCloseUp(Unit.Template.Id)) return;
            _closeUpAsked = CloseUpLoading = true;
            StartCoroutine(LoadCloseUp());
        }
        IEnumerator LoadCloseUp()
        {
            var holder = new GameObject("GLB").transform;
            holder.SetParent(Model, false);
            bool built = false;
            yield return HeroModels.BuildCloseUp(Unit, holder, m =>
            {
                if (m == null || this == null) return;
                built = true;
                var old = _model;
                m.CopyPoseFrom(old);
                Adopt(m, holder);
                foreach (Transform child in Model) if (child != holder && child != HeadTop) { child.gameObject.SetActive(false); if (child.name == "GLB") Destroy(child.gameObject); }
                CloseUpShown = true;
            });
            CloseUpLoading = false;
            if (!built && holder) Destroy(holder.gameObject);
            Debug.Log($"SBMODEL close-up {Unit?.Template?.Id}: {(built ? "shown" : "not built, the ordinary model stays")}");
        }

        // The block stand-in (every child of Model except the HeadTop marker and a loaded model).
        void ShowStandIn(bool on)
        {
            if (on) AwaitingModel = false;
            if (on) ShadowFollowsBody();
            foreach (Transform child in Model) if (child != HeadTop && child.name != "GLB") child.gameObject.SetActive(on);
        }
        IEnumerator StandInIfSlow(System.Func<bool> finished)
        {
            double own = 0, total = 0; bool titan = Unit != null && Unit.Titan;
            while (!finished() && !PerfPolicy.StandInDue(own, total, titan))
            {
                yield return null;
                float dt = Time.unscaledDeltaTime; total += dt;
                if (!HeroModels.ImportQueued(Unit)) own += dt;
            }
            // In a menu nothing depends on seeing the unit: its portrait card (LoadingPlaceholder) stays until the model is here, however slow.
            if (this != null && !finished() && !_onMenu) { ShowStandIn(true); CountStandIn("slow", own, total); }
        }
        // Set by BattleController on the views it makes: a stand-in shown in battle is counted (L427). The proofs and the phone
        // check read the SBMODEL stand-in lines and the battle's SBPERF standins line, which should stay at zero.
        public bool InBattle;
        // Placed for a menu by App.UpdateLineup (the hero page and its close-up, the gallery, the Home and Friends line-ups), not
        // for a battle or a review capture: a hero whose spring rig has a menu pose takes it (SpringRig.MenuPose, Ysabeau's wings)
        public bool OnMenu { get => _onMenu; set { _onMenu = value; if (_model != null) _model.SetMenu(value); } }
        bool _onMenu;
        public static int BattleStandIns;
        void CountStandIn(string why, double own, double total)
        {
            if (!InBattle) return;
            BattleStandIns++;
            Debug.Log($"SBMODEL stand-in shown in battle: {Unit?.Template?.Id} ({why}; {own:0.0} s of its own load, {total:0.0} s since the view)");
        }
        // The real model arrives with a quick settle (95% -> 100%) instead of a hard swap.
        IEnumerator PopIn(Transform t)
        {
            var full = t.localScale;
            for (float k = 0; k < 1f && t != null; k += Time.unscaledDeltaTime / 0.22f) { t.localScale = full * Mathf.Lerp(0.95f, 1f, Mathf.SmoothStep(0, 1, k)); yield return null; }
            if (t != null) t.localScale = full;
        }

        void BuildPlaceholder(bool hollow)
        {
            var look = Palette.Looks.TryGetValue(Unit.Template.Id, out var l) ? l : Palette.Looks["brannoc"];
            Color Tint(Color c) => hollow ? Color.Lerp(c, new Color(0.18f, 0.12f, 0.2f), 0.55f) : c;
            Material skin = Lit(Tint(look.Skin)), hair = Lit(Tint(look.Hair)), armor = Lit(Tint(look.Armor)),
                armorDark = Lit(Tint(look.Armor * 0.7f)), accent = Lit(Tint(look.Accent)), metal = Lit(Tint(new Color(0.72f, 0.75f, 0.8f))),
                wood = Lit(Tint(new Color(0.42f, 0.29f, 0.16f))), boot = Lit(new Color(0.16f, 0.12f, 0.1f));
            Color glowC = hollow ? new Color(1f, 0.15f, 0.15f) : look.Glow ?? new Color(0.1f, 0.08f, 0.12f);
            Material eyes = look.Glow.HasValue || hollow ? Unlit(glowC) : Lit(glowC);
            var m = Model;

            // legs + boots
            Part(PrimitiveType.Capsule, m, new Vector3(-0.15f, 0.35f, 0), new Vector3(0.2f, 0.32f, 0.2f), armorDark);
            Part(PrimitiveType.Capsule, m, new Vector3(0.15f, 0.35f, 0), new Vector3(0.2f, 0.32f, 0.2f), armorDark);
            Part(PrimitiveType.Cube, m, new Vector3(-0.15f, 0.07f, 0.04f), new Vector3(0.2f, 0.14f, 0.3f), boot);
            Part(PrimitiveType.Cube, m, new Vector3(0.15f, 0.07f, 0.04f), new Vector3(0.2f, 0.14f, 0.3f), boot);
            // torso, skirt, belt, emblem
            Part(PrimitiveType.Capsule, m, new Vector3(0, 0.95f, 0), new Vector3(0.62f, 0.42f, 0.42f), armor);
            Part(PrimitiveType.Cylinder, m, new Vector3(0, 0.62f, 0), new Vector3(0.6f, 0.1f, 0.44f), armorDark);
            Part(PrimitiveType.Cylinder, m, new Vector3(0, 0.74f, 0), new Vector3(0.58f, 0.03f, 0.42f), accent);
            Part(PrimitiveType.Cube, m, new Vector3(0, 1.0f, 0.2f), new Vector3(0.1f, 0.1f, 0.04f), accent, new Vector3(0, 0, 45));
            // shoulders
            Part(PrimitiveType.Sphere, m, new Vector3(-0.33f, 1.22f, 0), new Vector3(0.26f, 0.2f, 0.26f), accent);
            Part(PrimitiveType.Sphere, m, new Vector3(0.33f, 1.22f, 0), new Vector3(0.26f, 0.2f, 0.26f), accent);
            // cape for epic/legendary heroes
            if (Unit.Template.Rarity >= Rarity.Epic)
                Part(PrimitiveType.Cube, m, new Vector3(0, 0.85f, -0.24f), new Vector3(0.62f, 0.85f, 0.04f), Lit(Tint(look.Accent * 0.55f)), new Vector3(-6, 0, 0));
            // head (big, stylized)
            var head = Pivot("Head", m, new Vector3(0, 1.55f, 0));
            Part(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.5f, 0.54f, 0.5f), skin);
            Part(PrimitiveType.Sphere, head, new Vector3(-0.1f, 0.02f, 0.22f), new Vector3(0.08f, 0.06f, 0.04f), eyes);
            Part(PrimitiveType.Sphere, head, new Vector3(0.1f, 0.02f, 0.22f), new Vector3(0.08f, 0.06f, 0.04f), eyes);
            if (look.Beard) Part(PrimitiveType.Sphere, head, new Vector3(0, -0.17f, 0.12f), new Vector3(0.36f, 0.26f, 0.3f), hair);
            switch (look.Gear)
            {
                case Headgear.Hood:
                case Headgear.Veil:
                    Part(PrimitiveType.Sphere, head, new Vector3(0, 0.06f, -0.04f), new Vector3(0.58f, 0.6f, 0.56f), look.Gear == Headgear.Hood ? armor : armorDark); break;
                case Headgear.Helm:
                    Part(PrimitiveType.Sphere, head, new Vector3(0, 0.1f, -0.01f), new Vector3(0.55f, 0.46f, 0.55f), metal);
                    Part(PrimitiveType.Cube, head, new Vector3(0, 0.0f, 0.25f), new Vector3(0.05f, 0.2f, 0.03f), metal); break;
                default:
                    Part(PrimitiveType.Sphere, head, new Vector3(0, 0.1f, -0.05f), new Vector3(0.54f, 0.44f, 0.52f), hair);
                    if (look.LongHair) Part(PrimitiveType.Capsule, head, new Vector3(0, -0.2f, -0.2f), new Vector3(0.44f, 0.32f, 0.16f), hair);
                    break;
            }
            switch (look.Gear)
            {
                case Headgear.Crown:
                    for (int i = 0; i < 5; i++) { float a = (i - 2) * 0.35f; Part(PrimitiveType.Cube, head, new Vector3(Mathf.Sin(a) * 0.2f, 0.3f, Mathf.Cos(a) * 0.2f - 0.02f), new Vector3(0.06f, 0.14f, 0.04f), accent, new Vector3(0, a * Mathf.Rad2Deg, 0)); }
                    break;
                case Headgear.Circlet: Part(PrimitiveType.Cylinder, head, new Vector3(0, 0.14f, -0.02f), new Vector3(0.52f, 0.015f, 0.52f), accent); break;
                case Headgear.Halo: Part(PrimitiveType.Cylinder, head, new Vector3(0, 0.44f, 0), new Vector3(0.42f, 0.01f, 0.42f), Unlit(look.Accent)); break;
                case Headgear.Horns:
                    Part(PrimitiveType.Capsule, head, new Vector3(-0.24f, 0.24f, 0), new Vector3(0.08f, 0.18f, 0.08f), Lit(new Color(0.9f, 0.86f, 0.75f)), new Vector3(0, 0, 35));
                    Part(PrimitiveType.Capsule, head, new Vector3(0.24f, 0.24f, 0), new Vector3(0.08f, 0.18f, 0.08f), Lit(new Color(0.9f, 0.86f, 0.75f)), new Vector3(0, 0, -35)); break;
                case Headgear.Bandana: Part(PrimitiveType.Cylinder, head, new Vector3(0, 0.1f, 0), new Vector3(0.53f, 0.04f, 0.53f), accent); break;
                case Headgear.Mask: Part(PrimitiveType.Sphere, head, new Vector3(0, -0.1f, 0.12f), new Vector3(0.42f, 0.22f, 0.32f), armor); break;
            }
            HeadTop = Pivot("HeadTop", m, new Vector3(0, 2.0f, 0));

            // arms pivot at the shoulder so they can swing
            ArmL = Pivot("ArmL", m, new Vector3(-0.38f, 1.18f, 0));
            Part(PrimitiveType.Capsule, ArmL, new Vector3(0, -0.28f, 0), new Vector3(0.16f, 0.28f, 0.16f), armorDark);
            Part(PrimitiveType.Sphere, ArmL, new Vector3(0, -0.58f, 0), Vector3.one * 0.13f, skin);
            ArmR = Pivot("ArmR", m, new Vector3(0.38f, 1.18f, 0));
            Part(PrimitiveType.Capsule, ArmR, new Vector3(0, -0.28f, 0), new Vector3(0.16f, 0.28f, 0.16f), armorDark);
            Part(PrimitiveType.Sphere, ArmR, new Vector3(0, -0.58f, 0), Vector3.one * 0.13f, skin);
            var hand = Pivot("Hand", ArmR, new Vector3(0, -0.6f, 0.06f));
            BuildProp(look.Prop, hand, ArmL, wood, metal, accent, Unlit(look.Accent));
        }

        static void BuildProp(Prop p, Transform hand, Transform offArm, Material wood, Material metal, Material accent, Material glow)
        {
            // Weapons point forward/up from the hand.
            switch (p)
            {
                case Prop.Spear: Part(PrimitiveType.Cylinder, hand, new Vector3(0, 0.35f, 0.1f), new Vector3(0.05f, 0.75f, 0.05f), wood, new Vector3(20, 0, 0)); Part(PrimitiveType.Cube, hand, new Vector3(0, 1.05f, 0.36f), new Vector3(0.08f, 0.22f, 0.03f), metal, new Vector3(20, 0, 0)); break;
                case Prop.Sword: case Prop.Katana: Part(PrimitiveType.Cube, hand, new Vector3(0, 0.45f, 0.12f), new Vector3(0.07f, 0.8f, 0.03f), metal, new Vector3(18, 0, 0)); Part(PrimitiveType.Cube, hand, new Vector3(0, 0.06f, 0.02f), new Vector3(0.24f, 0.04f, 0.06f), accent); break;
                case Prop.Staff: Part(PrimitiveType.Cylinder, hand, new Vector3(0, 0.3f, 0), new Vector3(0.05f, 0.75f, 0.05f), wood); Part(PrimitiveType.Sphere, hand, new Vector3(0, 1.08f, 0), Vector3.one * 0.18f, glow); break;
                case Prop.Hammer: case Prop.Club: Part(PrimitiveType.Cylinder, hand, new Vector3(0, 0.3f, 0.06f), new Vector3(0.06f, 0.4f, 0.06f), wood, new Vector3(15, 0, 0)); Part(PrimitiveType.Cube, hand, new Vector3(0, 0.72f, 0.18f), p == Prop.Hammer ? new Vector3(0.34f, 0.2f, 0.2f) : new Vector3(0.18f, 0.24f, 0.18f), p == Prop.Hammer ? metal : wood, new Vector3(15, 0, 0)); break;
                case Prop.Trident: Part(PrimitiveType.Cylinder, hand, new Vector3(0, 0.35f, 0.08f), new Vector3(0.04f, 0.75f, 0.04f), metal, new Vector3(12, 0, 0)); for (int i = -1; i <= 1; i++) Part(PrimitiveType.Cube, hand, new Vector3(i * 0.09f, 1.15f, 0.25f), new Vector3(0.03f, 0.2f, 0.03f), metal, new Vector3(12, 0, 0)); break;
                case Prop.Bow: Part(PrimitiveType.Capsule, hand, new Vector3(0, 0.1f, 0.1f), new Vector3(0.05f, 0.5f, 0.05f), wood); break;
                case Prop.Lantern: case Prop.Candle: Part(PrimitiveType.Cube, hand, new Vector3(0, -0.12f, 0.06f), new Vector3(0.14f, 0.18f, 0.14f), wood); Part(PrimitiveType.Sphere, hand, new Vector3(0, -0.12f, 0.06f), Vector3.one * 0.12f, glow); break;
                case Prop.Hook: Part(PrimitiveType.Cylinder, hand, new Vector3(0, 0.3f, 0.06f), new Vector3(0.04f, 0.35f, 0.04f), metal, new Vector3(15, 0, 0)); Part(PrimitiveType.Capsule, hand, new Vector3(0, 0.66f, 0.2f), new Vector3(0.05f, 0.14f, 0.05f), metal, new Vector3(110, 0, 0)); break;
                case Prop.Whip: Part(PrimitiveType.Capsule, hand, new Vector3(0, 0.25f, 0.3f), new Vector3(0.04f, 0.4f, 0.04f), accent, new Vector3(60, 0, 0)); break;
                case Prop.Daggers: Part(PrimitiveType.Cube, hand, new Vector3(0, 0.18f, 0.08f), new Vector3(0.05f, 0.3f, 0.02f), metal, new Vector3(25, 0, 0)); Part(PrimitiveType.Cube, offArm, new Vector3(0, -0.45f, 0.12f), new Vector3(0.05f, 0.3f, 0.02f), metal, new Vector3(25, 0, 0)); break;
                case Prop.Mirror: Part(PrimitiveType.Cylinder, hand, new Vector3(0, 0.3f, 0.05f), new Vector3(0.26f, 0.015f, 0.32f), glow, new Vector3(90, 0, 0)); break;
                case Prop.Orb: Part(PrimitiveType.Sphere, hand, new Vector3(0, 0.12f, 0.08f), Vector3.one * 0.22f, glow); break;
                case Prop.Bell: Part(PrimitiveType.Sphere, hand, new Vector3(0, -0.05f, 0.08f), new Vector3(0.2f, 0.24f, 0.2f), accent); break;
                case Prop.Shield:
                    Part(PrimitiveType.Cube, hand, new Vector3(0, 0.42f, 0.1f), new Vector3(0.06f, 0.65f, 0.03f), metal, new Vector3(18, 0, 0));
                    Part(PrimitiveType.Cylinder, offArm, new Vector3(-0.04f, -0.4f, 0.16f), new Vector3(0.44f, 0.03f, 0.52f), metal, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Sphere, offArm, new Vector3(-0.04f, -0.4f, 0.2f), Vector3.one * 0.1f, accent);
                    break;
            }
        }

        void BuildTitan()
        {
            Color el = Palette.Element(Unit.El);
            Material stone = Lit(new Color(0.42f, 0.39f, 0.36f)), dark = Lit(new Color(0.24f, 0.22f, 0.2f)), glow = Unlit(el);
            var m = Model;
            Part(PrimitiveType.Cube, m, new Vector3(-0.5f, 0.6f, 0), new Vector3(0.6f, 1.2f, 0.6f), dark);
            Part(PrimitiveType.Cube, m, new Vector3(0.5f, 0.6f, 0), new Vector3(0.6f, 1.2f, 0.6f), dark);
            Part(PrimitiveType.Cube, m, new Vector3(0, 2.0f, 0), new Vector3(2.0f, 1.8f, 1.2f), stone, new Vector3(0, 0, 2));
            Part(PrimitiveType.Cube, m, new Vector3(0, 3.25f, 0.1f), new Vector3(1.0f, 0.9f, 0.9f), stone);
            Part(PrimitiveType.Sphere, m, new Vector3(-0.22f, 3.3f, 0.55f), new Vector3(0.2f, 0.12f, 0.06f), glow);
            Part(PrimitiveType.Sphere, m, new Vector3(0.22f, 3.3f, 0.55f), new Vector3(0.2f, 0.12f, 0.06f), glow);
            Part(PrimitiveType.Cube, m, new Vector3(0, 2.1f, 0.61f), new Vector3(0.12f, 1.2f, 0.02f), glow, new Vector3(0, 0, 12));
            Part(PrimitiveType.Cube, m, new Vector3(-1.2f, 3.5f, 0), new Vector3(0.25f, 0.8f, 0.25f), dark, new Vector3(0, 0, 30));
            Part(PrimitiveType.Cube, m, new Vector3(1.2f, 3.5f, 0), new Vector3(0.25f, 0.8f, 0.25f), dark, new Vector3(0, 0, -30));
            ArmL = Pivot("ArmL", m, new Vector3(-1.25f, 2.7f, 0));
            Part(PrimitiveType.Cube, ArmL, new Vector3(0, -0.8f, 0), new Vector3(0.6f, 1.7f, 0.6f), stone);
            ArmR = Pivot("ArmR", m, new Vector3(1.25f, 2.7f, 0));
            Part(PrimitiveType.Cube, ArmR, new Vector3(0, -0.8f, 0), new Vector3(0.6f, 1.7f, 0.6f), stone);
            HeadTop = Pivot("HeadTop", m, new Vector3(0, 4.1f, 0));
        }

        // ---------- animation ----------
        void Update()
        {
            SquashTick();   // before the dead check: a killing blow's squash still settles
            if (_dead || Model == null) return;
            _model?.Tick();
            // Legendary and Mythical heroes carry a faint ambient aura of their signature motif (not at Low quality); Mythical
            // heroes add a slow ember-orbit ring (MYTHICAL.md).
            if (Unit.Template.Rarity >= Rarity.Legendary && !Unit.Titan && SkillFx.I != null && (Quality.I == null || Quality.I.Tier > 0) && Time.time >= _auraAt)
            {
                _auraAt = Time.time + 0.35f; SkillFx.I.Aura(transform.position, SkillFx.LookOf(Unit), HeroSignatures.Of(Unit.Template.Id, Unit.El));
                if (Unit.Template.Rarity == Rarity.Mythical) SkillFx.I.EmberOrbit(transform.position, Time.time);
            }
            FollowForm();
            FormGlowTick();
            float t = Time.time + _phase;
            if (_animator == null && _model == null)
            {
                Model.localPosition = new Vector3(0, Mathf.Sin(t * 2.4f) * 0.025f, 0);
                if (!_busy && ArmR != null)
                {
                    ArmR.localRotation = Quaternion.Euler(Mathf.Sin(t * 2.4f) * 5f - 8f, 0, 0);
                    ArmL.localRotation = Quaternion.Euler(-Mathf.Sin(t * 2.4f) * 4f - 4f, 0, 0);
                }
            }
            if (Aura != null) Aura.localScale = new Vector3(1.1f + Mathf.Sin(t * 3f) * 0.05f, 0.005f, 1.1f + Mathf.Sin(t * 3f) * 0.05f) * Model.localScale.x;
        }

        // The element floor disc steps aside while a cast circle of the same size shows (art review M3: the two
        // stacked into one big saturated stamp).
        float _auraBackAt;
        public void HideAura(float seconds)
        {
            if (Aura == null) return;
            Aura.gameObject.SetActive(false);
            _auraBackAt = Time.time + seconds;
            if (!_auraWaiting) StartCoroutine(AuraBack());
        }
        bool _auraWaiting;
        IEnumerator AuraBack()
        {
            _auraWaiting = true;
            while (Time.time < _auraBackAt) yield return null;
            _auraWaiting = false;
            if (Aura != null && !_dead) Aura.gameObject.SetActive(true);
        }

        // The soft turn ring's texture: a thin bright band at 78% of the radius with a faint fill inside.
        static Texture2D _softRing;
        public static Texture2D SoftRing
        {
            get
            {
                if (_softRing != null) return _softRing;
                const int n = 128;
                _softRing = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TurnRing" };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f) * 2 - 1, v = y / (n - 1f) * 2 - 1, d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.09f, 2)) + 0.18f * Mathf.Clamp01(1 - d / 0.8f) * Mathf.Clamp01(1 - d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(a)));
                }
                _softRing.SetPixels32(px); _softRing.Apply();
                return _softRing;
            }
        }

        public void SetHighlight(Color? c)
        {
            var r = Ring.GetComponent<Renderer>();
            r.sharedMaterial.color = c ?? new Color(1, 1, 1, 0);
            r.enabled = c.HasValue && c.Value.a > 0;   // an unlit ring is not drawn at all: Low counts every drawn renderer (L449)
        }

        // The web's attack choreography (three3d.mjs attack()): melee heroes run in, stop short and
        // strike; casters step forward and cast (or the support cast for heals and buffs); the Titan
        // jump-slams or swings in place. onSlam fires when the Titan lands.
        // skill: the skill index (0-based) when known; a hero with its own Skill_<n> clip plays that.
        // Steps a routine (and the routines it waits on) only while this view exists. Attacks run on the
        // battle controller, so they outlived a view destroyed mid-swing (leaving a battle, a scene change)
        // and threw on `transform`.
        IEnumerator WhileAlive(IEnumerator work)
        {
            var stack = new System.Collections.Generic.Stack<IEnumerator>(); stack.Push(work);
            while (stack.Count > 0)
            {
                if (this == null) yield break;
                if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                var cur = stack.Peek().Current;
                if (cur is IEnumerator nested) { stack.Push(nested); continue; }
                yield return cur;
            }
        }

        public IEnumerator Attack(Vector3 targetPos, bool melee, bool support = false, bool ult = false, System.Action onSlam = null, int skill = -1)
        {
            if (_model != null) { yield return WhileAlive(ModelAttack(targetPos, melee, support, ult, onSlam, skill)); yield break; }
            _busy = true;
            if (_animator != null) _animator.SetTrigger(melee ? "Attack" : "Cast");
            Vector3 dir = (targetPos - _home); dir.y = 0;
            Vector3 lungeTo = melee ? _home + dir * 0.55f : _home + dir.normalized * 0.2f;
            float dur = melee ? 0.22f : 0.18f;
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                transform.position = Vector3.Lerp(_home, lungeTo, Ease(k));
                // The real model can finish loading mid-swing and clears the stand-in's arms (L032), so re-check them
                // every frame instead of once: a null arm here used to throw and freeze the battle for good.
                var armR = ArmR; var armL = ArmL;
                if (armR != null && _animator == null)
                {
                    if (melee) armR.localRotation = Quaternion.Euler(Mathf.Lerp(0, -150, k), 0, 0);
                    else { armR.localRotation = Quaternion.Euler(Mathf.Lerp(0, -160, k), 0, 0); if (armL != null) armL.localRotation = Quaternion.Euler(Mathf.Lerp(0, -160, k), 0, 0); }
                }
                yield return null;
            }
            if (melee && _animator == null)
                for (float k = 0; k < 1; k += Time.deltaTime / 0.1f)
                {
                    var armR = ArmR; if (armR == null) break;
                    armR.localRotation = Quaternion.Euler(Mathf.Lerp(-150, 40, k), 0, 0); yield return null;
                }
            _busy = false;
        }

        // Centre-to-centre distance a melee attacker stops at: 1.15 m, plus a creature's own reach (a spider-folk's
        // legs reach well ahead of her). The target's reach is added by BattleController to the aim point.
        float MeleeStop => 1.15f + (float)Creatures.MeleeReach(Unit?.Template?.Id);

        // The signature clip an ultimate plays (null: the generic strike). Shared by the action and UltContactIn.
        string UltClip(bool support)
        {
            string sig = Unit.Form == 2 && !support && Unit.Hero?.FormUlt != null ? Unit.Hero.FormUlt : HeroUlts.ClipFor(Unit.Template.Id);
            // a support ultimate plays the shared blessing or the hero's own support ultimate (HeroUlts.SupportUlts)
            string own = HeroUlts.ClipFor(Unit.Template.Id);
            return !support ? sig : own != null && HeroUlts.SupportUlts.Contains(own) ? own : null;
        }
        // Seconds (scaled time) from the start of an ultimate's action to its blow: the run-in or step, then the clip's impact
        // frame at its speed, as the action below plays it. 0 when the ultimate has no signature clip. Sound.Ult starts the
        // signature so its bloom lands on this blow (audio plan item 4; clips whose blow comes late, e.g. Starfall at 0.77 s).
        public float UltContactIn(bool melee, bool support)
        {
            var m = Hero; string uc = UltClip(support);
            if (m == null || uc == null || !m.Has(uc) || !HeroUlts.Impact.TryGetValue(uc, out var imp)) return 0f;
            float lead = melee && HeroUlts.Travels.Contains(uc) ? 0.26f : 0.15f;   // the run-in or the short step (DoAct calls Sound.Ult after its 0.2 s pause)
            return lead + (float)imp * m.Length(uc) / Mathf.Max(0.1f, (float)Impact.SpeedOf(uc));
        }
        // Seconds (scaled) from the start of a melee strike to its blow, as ModelAttack plays it: the 0.26 s run-in, then the
        // contact frame of the strike clip that will play next (Impact.ImpactFor) at its speed. 0 for a hero's own Skill_<n>
        // clip (no measured contact) or no model. Sound.Swing starts the whoosh so it peaks just before this (Core/StrikeAudio).
        public float StrikeContactIn(int skill)
        {
            var m = Hero; if (m == null || Unit == null || m.HasSkill(skill)) return 0f;
            string clip = m.PeekStrike(); float len = m.Length(clip);
            if (len <= 0f) return 0f;
            return 0.26f + (float)Impact.ImpactFor(clip, Impact.FamilyOf(Unit.Template.Id)) * len / Mathf.Max(0.1f, (float)Impact.SpeedOf(clip));
        }
        IEnumerator ModelAttack(Vector3 targetPos, bool melee, bool support, bool ult, System.Action onSlam, int skill = -1)
        {
            _busy = true;
            var m = _model;
            Vector3 dir = targetPos - _home; dir.y = 0;
            if (Unit.Titan)
            {
                if (m.Has("Jump") && m.Has("Jump_Land") && (ult || Random.value < 0.4f))
                {
                    m.Play("Jump", false, 0.12f, 1.6f, true);
                    yield return new WaitForSeconds(0.3f);
                    m.Play("Jump_Land", false, 0.08f, 1.4f);
                    yield return new WaitForSeconds(0.12f);
                    onSlam?.Invoke();
                    yield return new WaitForSeconds(0.2f);
                }
                else { m.Strike(); yield return new WaitForSeconds(0.5f); }
                _busy = false; yield break;
            }
            // Signature ultimate (Legendary and Epic heroes, Core/Kit/HeroUlts): its own hand-made clip. Single-target
            // melee ultimates run in first when the clip travels; the rest play in place with a short step. The
            // action returns at the clip's impact time, so damage, numbers and effects land on the blow.
            // A two-form hero's attack ultimate in form 2 has its own clip (HeroDef.FormUlt; Ashmira's Heart of the Pyre: Sig_Ashmira_Pyre).
            string uc = ult ? UltClip(support) : null;
            if (uc != null && m.Has(uc))
            {
                if (melee && HeroUlts.Travels.Contains(uc))
                {
                    Vector3 to = _home + dir * Mathf.Max(0.35f, 1 - MeleeStop / Mathf.Max(MeleeStop + 0.05f, dir.magnitude));
                    yield return RunTo(_home, to, false);
                }
                else
                {
                    Vector3 to = _home + dir.normalized * 0.3f;
                    for (float k = 0; k < 1; k += Time.deltaTime / 0.15f) { transform.position = Vector3.Lerp(_home, to, Ease(k)); yield return null; }
                }
                if (!Blows.Is(Unit.Template.Id)) SkillFx.I?.WeaponTrail(BodyShaper.Find(m.Root.transform, "hand_r"), Unit.El, 1.0f, Unit.Template.Id == SkillFx.AshId);
                m.Play(uc, false, 0.1f, (float)Impact.SpeedOf(uc));
                yield return m.WaitNormalized((float)HeroUlts.Impact[uc], 2.5f);
                m.SnapNormalized((float)HeroUlts.Impact[uc]);
                _busy = false; yield break;
            }
            if (melee)
            {
                Vector3 to = _home + dir * Mathf.Max(0.35f, 1 - MeleeStop / Mathf.Max(MeleeStop + 0.05f, dir.magnitude));
                yield return RunTo(_home, to, false);
                if (!Blows.Is(Unit.Template.Id)) SkillFx.I?.WeaponTrail(BodyShaper.Find(m.Root.transform, "hand_r") ?? BodyShaper.Find(m.Root.transform, "Hand.R"), Unit.El, 0.45f, Unit.Template.Id == SkillFx.AshId);
                string strike = null;
                if (!m.HasSkill(skill)) { m.Strike(); strike = m.LastStrike; } else m.Skill(skill);
                // Contact at the measured contact frame of the clip that plays (ANIMATION_STANDARD.md 1), the family's
                // time only for a clip with no measurement (a hero's own Skill_<n>).
                float imp = (float)Impact.ImpactFor(strike, Impact.FamilyOf(Unit.Template.Id));
                yield return m.WaitNormalized(imp, 0.6f);
                m.SnapNormalized(imp);
            }
            else
            {
                if (!m.HasSkill(skill)) m.Cast(support, ult); else m.Skill(skill);
                Vector3 to = _home + dir.normalized * 0.2f;
                for (float k = 0; k < 1; k += Time.deltaTime / 0.2f) { transform.position = Vector3.Lerp(_home, to, Ease(k)); yield return null; }
                yield return new WaitForSeconds(0.15f);
            }
            _busy = false;
        }

        // Ashmira's finishing move (BattleController.AshFinish): the rage in place, then the leap, down on the blow.
        public IEnumerator FinishRage(float seconds)
        {
            _busy = true; var m = _model;
            if (m != null) { if (m.Has("Sig_Ashmira_Ignite")) m.Play("Sig_Ashmira_Ignite", false, 0.15f, Mathf.Max(0.3f, m.Length("Sig_Ashmira_Ignite") / seconds)); else m.Cast(false, true); }
            yield return new WaitForSeconds(seconds);
        }
        // Over the foe's head to the far side of it, turning to it as she lands.
        public IEnumerator FinishLeap(Vector3 to, Vector3 foe, float high, float seconds)
        {
            var m = _model; Vector3 from = transform.position; const string clip = "Sig_Ashmira_Pyre";
            if (m != null && m.Has(clip)) m.Play(clip, false, 0.08f, Mathf.Max(0.4f, m.Length(clip) * (float)HeroUlts.Impact[clip] / seconds));
            for (float t = 0; t < seconds; t += Time.deltaTime) { float u = t / seconds; transform.position = Vector3.Lerp(from, to, u) + Vector3.up * high * 4 * u * (1 - u); if (u > 0.55f && u - Time.deltaTime / seconds <= 0.55f) Face(foe); yield return null; }
            transform.position = to;
        }
        // A slow walk round the foe, from angle a0 to a1 (radians; at: the place for an angle), her eyes on it all the way.
        public IEnumerator FinishWalk(System.Func<float, Vector3> at, Vector3 foe, Vector3 eyes, float a0, float a1, float seconds)
        {
            var m = _model; var g = Gaze(eyes, 1, 0); if (_turnCo != null) { StopCoroutine(_turnCo); _turnCo = null; }
            if (m != null) { float len = 0; for (int i = 0; i < 20; i++) len += Vector3.Distance(at(Mathf.Lerp(a0, a1, i / 20f)), at(Mathf.Lerp(a0, a1, (i + 1) / 20f))); m.Play("Walk_Loop", true, 0.3f, (float)Travel.ClipSpeed("Walk_Loop", len, seconds, Model != null ? Model.localScale.x : 1f, Unit.Template.Id)); }
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds, a = Mathf.Lerp(a0, a1, u); var p = at(a); var ahead = at(a + (a1 - a0) * 0.02f) - p; var inward = foe - p; ahead.y = inward.y = 0; transform.position = p;
                var look = Quaternion.LookRotation(Vector3.Slerp(ahead.normalized, inward.normalized, 0.16f + 0.84f * Mathf.SmoothStep(0, 1, (u - 0.86f) / 0.14f)));
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 1 - Mathf.Exp(-9f * Time.deltaTime)); yield return null;
            }
            if (m != null) m.Idle(0.35f);
        }
        // Face to face: she closes the last step, rising (or bending) to the foe's height, and leans in.
        public IEnumerator FinishLean(Vector3 to, Vector3 eyes, float seconds)
        {
            Gaze(eyes, 1, 13); var from = transform.position; Face(eyes);
            for (float t = 0; t < seconds; t += Time.deltaTime) { transform.position = Vector3.Lerp(from, to, EaseIO(t / seconds)); yield return null; }
            transform.position = to;
        }
        public IEnumerator FinishEnd(float seconds)
        {
            var g = GetComponent<AshGaze>(); if (g != null) { g.Want = 0; g.Lean = 0; } var from = transform.position; var to = new Vector3(from.x, _home.y, from.z);
            for (float t = 0; t < seconds; t += Time.deltaTime) { transform.position = Vector3.Lerp(from, to, EaseIO(t / seconds)); yield return null; }
            transform.position = to; _busy = false;
        }
        // Home again after the kiss (owner, 2026-12-25: she used to backpedal): she turns her back on the petals and struts to her
        // place, facing the way she goes, then turns to the foes. A walk with AshStrut's hips on it; the feet keep the ground.
        public static float StrutTime(float dist) => Mathf.Clamp(dist / 1.15f, 1.6f, 5f);
        public IEnumerator FinishStrut()
        {
            var m = _model; Vector3 from = transform.position, d = _home - from; d.y = 0; float dist = d.magnitude;
            if (m == null || !m.Has("Walk_Loop") || dist < 0.6f) yield break;
            _busy = true; if (_turnCo != null) { StopCoroutine(_turnCo); _turnCo = null; }
            float dur = StrutTime(dist), scale = Model != null ? Model.localScale.x : 1f; var ahead = Quaternion.LookRotation(d); var start = transform.rotation;
            var strut = GetComponent<AshStrut>(); if (strut == null) { strut = gameObject.AddComponent<AshStrut>(); strut.Find(m); }
            strut.enabled = true; strut.Want = 1;
            m.Play("Walk_Loop", true, 0.35f, (float)Travel.ClipSpeed("Walk_Loop", dist, dur, scale, Unit.Template.Id));
            BattleController.Beat?.Invoke($"travel {Unit.Template.Id} strut dist={dist:0.00} time={dur:0.000} slide={Travel.Slide("Walk_Loop", dist, dur, scale, Unit.Template.Id):0.00}");
            const float pivot = 0.55f;   // she turns on the spot first, and only then sets off
            for (float t = 0; t < pivot + dur; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(start, ahead, EaseIO(Mathf.Clamp01(t / pivot)));
                transform.position = Vector3.Lerp(from, _home, (float)Travel.Progress(Mathf.Clamp01((t - pivot * 0.6f) / (dur + pivot * 0.4f)))); yield return null;
            }
            transform.position = _home; strut.Want = 0; m.Idle(0.35f);
            var there = transform.rotation; for (float t = 0; t < 0.45f; t += Time.deltaTime) { transform.rotation = Quaternion.Slerp(there, _homeRot, EaseIO(t / 0.45f)); yield return null; }
            transform.rotation = _homeRot; _busy = false;
        }
        AshGaze Gaze(Vector3 at, float want, float lean)
        {
            var g = GetComponent<AshGaze>(); if (g == null) { g = gameObject.AddComponent<AshGaze>(); if (_model != null) { g.Head = BodyShaper.Find(_model.Root.transform, "Head"); g.Chest = BodyShaper.Find(_model.Root.transform, "spine_03"); } }
            g.enabled = true; g.At = at; g.Want = want; g.Lean = lean; return g;
        }

        // The hero screen's tap: the hero's own strike (melee) or cast, in place.
        public void Showcase()
        {
            if (_dead || _busy) return;
            bool caster = Looks.IsCaster(Unit.Template.Id);
            if (caster) Sound.I?.Cast(Unit.El, 0.5f); else Sound.I?.Swing(Impact.FamilyOf(Unit.Template.Id), 0.5f);
            if (_model != null) { _flourishFree = Time.time + (caster ? _model.Cast(false) : _model.Strike()); return; }
            StartCoroutine(PlaceholderShowcase(!caster));
        }
        // The hero screen's idle flourish (HeroActions, Legendary and up): now and then, while the hero stands idle.
        float _flourishAt, _flourishFree;
        public void FlourishTick()
        {
            if (_dead || _busy || _model == null || Unit.Titan) return;
            var f = _model.Style.Flourish;
            if (f == null || !_model.Has(f)) return;
            if (_flourishAt <= 0f) { _flourishAt = Time.time + 3.5f; return; }
            if (Time.time < _flourishAt || Time.time < _flourishFree) return;
            _flourishAt = Time.time + Random.Range(9f, 15f);
            _model.Play(f, false, 0.25f);
            _flourishFree = Time.time + _model.Length(f);
        }
        IEnumerator PlaceholderShowcase(bool melee)
        {
            var home = _home; _home = transform.position;
            yield return Attack(transform.position + transform.forward * 0.6f, melee);
            yield return Recover();
            _home = home;
        }

        // Hit-stop (MECHANICS.md 4.1): freezes this hero's pose for `seconds` of scaled time. Holds that overlap (a multi-hit's
        // short stops, a counter during a hold) extend one hold instead of ending each other's.
        float _holdUntil; bool _holding;
        public bool Holding => _holding || Time.time < _holdUntil;
        public bool Busy => _busy;   // mid-move (attack, travel, recover): a hit reaction clip would cut the move
        public IEnumerator FreezeFor(float seconds)
        {
            if (_model == null || seconds <= 0) yield break;
            BattleController.Beat?.Invoke($"hold {Unit.Template.Id} {seconds:0.000}");
            _holdUntil = Mathf.Max(_holdUntil, Time.time + seconds);
            if (_holding) { while (_holding) yield return null; yield break; }
            _holding = true;
            _model.SetFrozen(true);
            while (Time.time < _holdUntil && this != null) yield return null;
            if (this == null) yield break;
            _model.SetFrozen(false);
            _holding = false;
        }
        // The target's side of a contact (ANIMATION_STANDARD.md 1): its reaction clip starts on the contact frame (Hit is called
        // in the same frame), shows its first beat for ReactLead, then holds until the stop ends; the knock-back push waits for
        // the end (MECHANICS.md 4.4). The whole stop is still `seconds`.
        public const float ReactLead = 0.05f;
        public IEnumerator HitStop(float seconds)
        {
            if (_model == null || seconds <= 0) yield break;
            float end = Time.time + seconds, lead = Mathf.Min(ReactLead, seconds * 0.5f);
            _holdUntil = Mathf.Max(_holdUntil, end);   // the knock-back waits from the contact frame on
            yield return new WaitForSeconds(lead);
            if (this == null) yield break;
            yield return FreezeFor(end - Time.time);
        }

        public IEnumerator Recover()
        {
            if (this == null) yield break;
            _busy = true;
            Vector3 from = transform.position;
            bool far = Vector3.Distance(from, _home) > 0.6f, ran = false;
            if (_model != null && Unit.Titan && Random.value < 0.5f)
            {
                var roars = new[] { "Yes", "No", "Wave" }.Where(_model.Has).ToArray();
                if (roars.Length > 0) _model.Play(roars[Random.Range(0, roars.Length)], false, 0.2f, 1.3f);
            }
            else if (_model != null && far) { ran = true; yield return RunTo(from, _home, true); if (this == null) yield break; }
            for (float k = ran ? 1 : 0; k < 1; k += Time.deltaTime / 0.25f)
            {
                transform.position = Vector3.Lerp(from, _home, Ease(k));
                if (ArmR != null && _animator == null)
                {
                    ArmR.localRotation = Quaternion.Slerp(ArmR.localRotation, Quaternion.identity, k);
                    ArmL.localRotation = Quaternion.Slerp(ArmL.localRotation, Quaternion.identity, k);
                }
                yield return null;
                if (this == null) yield break; // view destroyed mid-move (scene change); the caller's coroutine outlives it
            }
            transform.position = _home;
            if (_model != null && far && !Unit.Titan) _model.Idle(0.2f);
            _busy = false;
        }

        // big: a crit or more than 14% of max HP (heavier reaction). noHpLost: the blow was fully absorbed, so it
        // may be rolled away or blocked; a hit that costs HP never plays the dodge (MECHANICS.md 9.6).
        public void Hit(bool big = false, bool noHpLost = false)
        {
            if (_dead) return;
            if (_animator != null) _animator.SetTrigger("Hit");
            if (_model != null && !_busy)
            {
                bool guard = !big && !Unit.Titan && (Unit.Template.Role == Role.Defense || Impact.FamilyOf(Unit.Template.Id) == WeaponFamily.Shield) && Random.value < 0.5f;
                if (guard && _model.Block()) { }
                else if (!big && noHpLost && !Unit.Titan && Unit.Template.Role != Role.Defense && Random.value < 0.35f && _model.Roll()) { } // Defense never dodges
                else _model.Hit(big);
            }
            // The Titan gets the hit shake too, scaled to its bulk (not its knockback), and only when it stands at home: a move
            // in progress owns its transform (Titan_Walk, the leap), so a shake then would fight the travel.
            if (!Unit.Titan) _hitCo = StartCoroutine(HitRoutine(big));
            else if (!_busy && (transform.position - _home).sqrMagnitude < 0.01f) { if (_hitCo != null) StopCoroutine(_hitCo); _hitCo = StartCoroutine(TitanShake(big)); }
            if (!noHpLost) Squash(big);
            if (_face != null) _face.Set(FaceExpression.Pain, FaceExpressions.PainSeconds);
        }
        Coroutine _hitCo; float _auraAt;

        // Squash and stretch (Core/HitFeel): the struck body is pressed on the contact frame, held through the hit-stop, then springs
        // back. The whole model scales about its feet, so nothing leaves the ground. Not the Titan, not with Reduce motion.
        bool _squashing, _squashBig; Vector3 _squashBase;
        void Squash(bool big)
        {
            if (Unit.Titan || Model == null || Access.ReduceMotion) return;
            if (!_squashing) { _squashBase = Model.localScale; _squashBig = big; } else _squashBig |= big;
            _squashing = true; _squashAt = Time.time;
        }
        float _squashAt;
        void SquashTick()
        {
            if (!_squashing || Model == null) return;
            float age = Time.time - Mathf.Max(_squashAt + 0.03f, _holdUntil);
            if (age >= HitFeel.SquashLife) { _squashing = false; Model.localScale = _squashBase; return; }
            float tall = (float)HitFeel.Tall(age, _squashBig), wide = (float)HitFeel.Wide(tall);
            Model.localScale = Vector3.Scale(_squashBase, new Vector3(wide, tall, wide));
        }

        // The struck body flashes at its edges in the attacker's element colour (MECHANICS.md 4.3), through a property block, so
        // no shared material changes. Not on the Titan (its seams answer) nor on a two-form hero (her glow owns the block).
        MaterialPropertyBlock _flashMpb; Renderer[] _flashRends; GameObject _flashOf; float _flashAt; bool _flashing;
        public void HitFlash(Element el, bool big)
        {
            var root = _model?.Root;
            if (root == null || Unit.Titan || (Unit.Hero != null && Unit.Hero.HasForms) || Access.FlashScale <= 0f) return;
            if (_flashOf != root) { _flashOf = root; _flashRends = System.Array.FindAll(root.GetComponentsInChildren<Renderer>(true), r => r is SkinnedMeshRenderer || r is MeshRenderer); }
            _flashAt = Time.time;
            _flashCol = SkillFx.Of(el).Main; _flashCol /= Mathf.Max(0.01f, _flashCol.maxColorComponent);
            _flashGain = (float)(big ? BattleFx.HitFlashBig : BattleFx.HitFlashRim) * Access.FlashScale;
            if (!_flashing) StartCoroutine(FlashRoutine());
        }
        Color _flashCol; float _flashGain;
        IEnumerator FlashRoutine()
        {
            _flashing = true; _flashMpb ??= new MaterialPropertyBlock();
            while (this != null)
            {
                float k = (float)BattleFx.HitFlash(Time.time - _flashAt);
                foreach (var r in _flashRends)
                {
                    if (r == null) continue;
                    var m = r.sharedMaterial; if (m == null || !m.HasProperty("_RimColor") || !m.HasProperty("_Rim")) continue;
                    if (k <= 0f) { r.SetPropertyBlock(null); continue; }
                    _flashMpb.Clear();
                    _flashMpb.SetColor("_RimColor", Color.Lerp(m.GetColor("_RimColor"), _flashCol * _flashGain, k));
                    _flashMpb.SetFloat("_Rim", Mathf.Lerp(m.GetFloat("_Rim"), 1.6f, k));
                    r.SetPropertyBlock(_flashMpb);
                }
                if (k <= 0f) break;
                yield return null;
            }
            _flashing = false;
        }

        // Two forms (ASHMIRA_FORMS.md): the hand items follow the unit's form; a switch after the first frame gets the
        // one-second transformation beat (a flame burst and a small rise). A model swapped in later (the HD model arriving
        // after the stand-in) is set again.
        int _shownForm; GameObject _formModel; bool _formBeatOwed;
        void FollowForm()
        {
            if (Unit == null || Unit.Hero == null || !Unit.Hero.HasForms) return;
            var root = _model?.Root;
            // A switch made by her own action (Ripen) waits for the action's blow, then plays: the bloom flows into the ignition.
            if (_formBeatOwed && !_busy && !_dead) { _formBeatOwed = false; FormBeat(); }
            if (Unit.Form == _shownForm && root == _formModel) return;
            bool beat = _shownForm != 0 && Unit.Form != _shownForm && !_dead;
            _shownForm = Unit.Form; _formModel = root;
            if (root != null) HeroForms.Show(root.transform, Unit.Form);
            // Her own action set for the form (HeroActions Form2: the Ember Queen's idle, strike and cast), on the HD model.
            var set = HeroActions.For(Unit.Template.Id);
            if (_model != null && set?.Form2 != null && !Unit.Titan)
            {
                var keep = _model.Style;
                var st = AnimStyle.Hd(Unit.Template.Id, Unit.Form);
                st.IdleSpeed = keep.IdleSpeed;   // the rig's gait tempo is already in it
                _model.Style = st;
                if (!beat && !_busy && !_dead) _model.Idle(0.2f);
            }
            if (beat) { if (_busy) _formBeatOwed = true; else FormBeat(); }
            _glowBones = null;   // the model or the form changed: find the glow bones again
        }
        void FormBeat()
        {
            if (Unit.Hero.Id == SkillFx.AshId) SkillFx.I?.AshForm(transform.position, Unit.Form); else SkillFx.I?.FormBurst(transform.position, Unit.El);
            Sound.I?.Transform(Unit.Template.Id, Unit.Form, Sound.PanOf(transform.position));
            // The transformation showpiece (Mythical): her own 0.8 s clip, back to the new form's idle; else the small rise.
            string tc = Unit.Form == 2 ? HeroActions.For(Unit.Template.Id)?.Transform : null;
            if (tc != null && _model != null && _model.Has(tc)) _model.Play(tc, false, 0.1f);
            else StartCoroutine(FormRise());
        }

        // Form 2's glow while it holds (not at Low quality, and not once fallen): horn-tip and tail-tip flames, embers on the
        // cape hem (SkillFx.FormGlow), from the model's own bones.
        Transform _glowHead, _glowTail; Transform[] _glowBones; float _glowAt;
        readonly Vector3[] _glowFlames = new Vector3[3], _glowHem = new Vector3[5];
        // The Ember Queen's body glow (owner-approved fix after build 47038660394, where the flames alone didn't read at battle
        // distance): a strong Flame-coloured rim and a faint ember emission on every renderer of her model (a property block,
        // so the shared materials never change), and a warm point light at her chest (not at Low quality). It fades in over
        // half a second with form 2 and out with form 1 or her fall.
        static readonly Color QueenRim = new Color(1f, 0.38f, 0.1f) * 2.6f, QueenEmit = new Color(0.32f, 0.08f, 0.02f);
        const float QueenRimStrength = 1.7f;
        float _queenK; Light _queenLight; MaterialPropertyBlock _queenMpb; Renderer[] _queenRends; GameObject _queenRendsOf;
        void QueenGlowTick()
        {
            if (Unit == null || Unit.Hero == null || !Unit.Hero.HasForms) return;
            float want = Unit.Form == 2 && Unit.Alive && !_dead ? 1f : 0f;
            if (Mathf.Approximately(_queenK, want) && _queenRendsOf == _model?.Root) return;
            _queenK = Mathf.MoveTowards(_queenK, want, Time.deltaTime / 0.5f);
            var root = _model?.Root;
            if (root != null && _queenRendsOf != root) { _queenRends = root.GetComponentsInChildren<Renderer>(true); _queenRendsOf = root; }
            if (_queenRends != null)
            {
                _queenMpb ??= new MaterialPropertyBlock();
                foreach (var r in _queenRends)
                {
                    if (r == null || r is ParticleSystemRenderer) continue;
                    var m = r.sharedMaterial; if (m == null) continue;
                    r.GetPropertyBlock(_queenMpb);
                    var baseRim = m.HasProperty("_RimColor") ? m.GetColor("_RimColor") : Color.white;
                    float baseStrength = m.HasProperty("_Rim") ? m.GetFloat("_Rim") : 0.7f;
                    _queenMpb.SetColor("_RimColor", Color.Lerp(baseRim, QueenRim, _queenK));
                    _queenMpb.SetFloat("_Rim", Mathf.Lerp(baseStrength, QueenRimStrength, _queenK));
                    if (m.HasProperty("_EmissionColor")) _queenMpb.SetColor("_EmissionColor", Color.Lerp(m.GetColor("_EmissionColor"), QueenEmit, _queenK));
                    // Her glow mask (horns, cape hem): a faint ember in form 1 (HeroForms.Form1Glow), full fire as the Ember Queen.
                    if (m.HasProperty("_GlowColor")) _queenMpb.SetColor("_GlowColor", Color.Lerp(m.GetColor("_GlowColor") * HeroForms.Form1Glow, QueenEmit * 3f, _queenK));
                    r.SetPropertyBlock(_queenMpb);
                }
            }
            bool lightOk = Quality.I == null || Quality.I.Tier > 0;
            if (_queenK > 0 && lightOk && _queenLight == null)
            {
                var go = new GameObject("EmberQueenLight"); go.transform.SetParent(transform, false); go.transform.localPosition = new Vector3(0, 1.1f, 0.35f);
                _queenLight = go.AddComponent<Light>(); _queenLight.type = LightType.Point; _queenLight.color = new Color(1f, 0.45f, 0.15f); _queenLight.range = 3.2f;
                _queenLight.shadows = LightShadows.None;
            }
            if (_queenLight != null) { _queenLight.intensity = 2.4f * _queenK * (1f + 0.12f * Mathf.Sin(Time.time * 9f)); _queenLight.enabled = _queenK > 0 && lightOk; }
        }

        void FormGlowTick()
        {
            QueenGlowTick();
            if (Unit == null || Unit.Form != 2 || _dead || !Unit.Alive || SkillFx.I == null || _model?.Root == null) return;
            if (Quality.I != null && Quality.I.Tier == 0) return;
            if (Time.time < _glowAt) return;
            _glowAt = Time.time + 0.12f;
            if (_glowBones == null)
            {
                var root = _model.Root.transform;
                _glowHead = BodyShaper.Find(root, "Head") ?? BodyShaper.Find(root, "head");
                _glowTail = BodyShaper.Find(root, "sb_30_6");
                _glowBones = new Transform[5];
                for (int i = 0; i < 5; i++) _glowBones[i] = BodyShaper.Find(root, $"sb_2{i}_4");
            }
            int nf = 0, nh = 0;
            if (_glowHead != null)
            {
                // On each horn's crest, the top of its curl (measured on the shipped GLB from the Head bone: up 0.28-0.29, side
                // 0.12); the tips curl forward beside her cheeks, where a flame would cover her face.
                float s = Model != null ? Model.localScale.x : 1f;
                var up = _glowHead.up * 0.28f * s; var side = transform.right * 0.12f * s;
                _glowFlames[nf++] = _glowHead.position + up + side;
                _glowFlames[nf++] = _glowHead.position + up - side;
            }
            if (_glowTail != null) _glowFlames[nf++] = _glowTail.position;
            foreach (var b in _glowBones) if (b != null) _glowHem[nh++] = b.position;
            SkillFx.I.FormGlow(_glowFlames, nf, _glowHem, nh);
        }
        IEnumerator FormRise()
        {
            if (Model == null) yield break;
            var baseY = Model.localPosition.y;
            for (float k = 0; k < 1 && Model != null; k += Time.deltaTime / 0.8f)
            {
                var p = Model.localPosition; p.y = baseY + Mathf.Sin(k * Mathf.PI) * 0.25f; Model.localPosition = p;
                yield return null;
            }
            if (Model != null) { var p = Model.localPosition; p.y = baseY; Model.localPosition = p; }
        }
        FaceRig _face;
        public void Win() { if (!_dead && _model != null) { _busy = true; _model.Win(); if (_face != null) _face.Set(FaceExpression.Cheer); } }
        // "Revived!": the Revive effect saved this hero from falling. Buckle toward the ground (the death
        // clip to its middle), hold a beat, then rise back up (the same clip played backwards).
        public void Revived() { if (!_dead && _model != null && !Unit.Titan) StartCoroutine(ReviveRoutine()); }
        IEnumerator ReviveRoutine()
        {
            _busy = true;
            var death = _model.Style.Death.FirstOrDefault(_model.Has);
            if (death != null && _model.PlayFrom(death, 0f, 1.6f))
            {
                yield return _model.WaitNormalized(0.45f, 0.8f);
                _model.SetFrozen(true); yield return new WaitForSeconds(0.25f); _model.SetFrozen(false);
                _model.PlayFrom(death, 0.45f, -1.4f);
                yield return new WaitForSeconds(0.55f);
            }
            _model.Idle(0.2f);
            if (_face != null) _face.Set(FaceExpression.Neutral);
            _busy = false;
        }
        // Stunned: dazed loop, back to the stance after a moment (the skipped turn has no animation).
        // Ready (MECHANICS.md 3.1): the turn starts, so the hero takes its combat stance.
        public void Ready() { if (!_dead && !_busy && _model != null && !Unit.Titan) _model.Ready(); }

        // Knocked_Down (MECHANICS.md 3.1): a heavy or ultimate hit that also stuns. Thrown back 0.6 m,
        // down (the death clip to 0.55), held 0.6 s, then up again (the clip reversed) into the dazed loop.
        public void KnockDown()
        {
            if (_dead || _model == null || Unit.Titan) { Stun(); return; }
            if (_hitCo != null) { StopCoroutine(_hitCo); _hitCo = null; }
            var cs = Creatures.Of(Unit.Template.Id);
            StartCoroutine(cs != null && cs.KnockDownHoldsHit ? KnockHoldRoutine() : KnockDownRoutine());
        }
        // Creatures that can't fall over (a spider-folk): the hit pose, held, knocked back a little.
        IEnumerator KnockHoldRoutine()
        {
            _busy = true;
            var hit = _model.Style.Hit.FirstOrDefault(_model.Has);
            Vector3 from = transform.position, back = _home - transform.forward * 0.35f;
            if (hit != null && _model.PlayFrom(hit, 0f, 1.4f))
            {
                for (float t = 0; t < 0.18f; t += Time.deltaTime) { transform.position = Vector3.Lerp(from, back, 1 - (1 - t / 0.18f) * (1 - t / 0.18f)); yield return null; }
                yield return _model.WaitNormalized(0.45f, 0.6f);
                _model.SetFrozen(true); yield return new WaitForSeconds(0.9f); _model.SetFrozen(false);
                if (_dead) { _busy = false; yield break; }
                for (float t = 0; t < 0.35f; t += Time.deltaTime) { transform.position = Vector3.Lerp(back, _home, EaseIO(t / 0.35f)); yield return null; }
            }
            transform.position = _home;
            _busy = false;
            if (!_dead && _model.Stunned()) StartCoroutine(StunRoutine()); else if (!_dead) _model.Idle(0.2f);
        }
        IEnumerator KnockDownRoutine()
        {
            _busy = true;
            var death = _model.Style.Death.FirstOrDefault(_model.Has);
            Vector3 from = transform.position, down = _home - transform.forward * 0.6f;
            if (death != null && _model.PlayFrom(death, 0f, 1.5f))
            {
                for (float t = 0; t < 0.18f; t += Time.deltaTime) { transform.position = Vector3.Lerp(from, down, 1 - (1 - t / 0.18f) * (1 - t / 0.18f)); yield return null; }
                transform.position = down;
                yield return _model.WaitNormalized(0.55f, 0.8f);
                _model.SetFrozen(true); yield return new WaitForSeconds(0.6f); _model.SetFrozen(false);
                if (_dead) { _busy = false; yield break; }
                _model.PlayFrom(death, 0.55f, -1.3f);
                for (float t = 0; t < 0.45f; t += Time.deltaTime) { transform.position = Vector3.Lerp(down, _home, EaseIO(t / 0.45f)); yield return null; }
            }
            transform.position = _home;
            _busy = false;
            if (!_dead && _model.Stunned()) StartCoroutine(StunRoutine()); else if (!_dead) _model.Idle(0.2f);
        }

        PostureLayer _posture;
        // A buff or debuff just landed: the 0.4 s posture pulse (chest up / shoulders down).
        public void StatusPulse(bool buff) { if (!_dead && _posture != null) _posture.Pulse(buff); }

        // Counter (MECHANICS.md 3.1): the "Counter!" event. Turn toward the attacker in 0.10 s and strike
        // in place at 1.3x, then face home again. Busy heroes (mid-action) skip the clip, not the hit.
        // Returns the scaled seconds until the counter's blow lands (the turn, then the strike's contact frame), or -1 when
        // no clip plays; the battle shows the counter's damage at that moment.
        public float Counter(Vector3 attacker)
        {
            if (_dead || _model == null || Unit.Titan || _busy) return -1f;
            var clip = _model.PeekStrike();
            float len = _model.Length(clip), speed = 1.3f * (float)Impact.SpeedOf(clip);
            StartCoroutine(CounterRoutine(attacker));
            return 0.10f + (float)Impact.ImpactFor(clip, Impact.FamilyOf(Unit.Template.Id)) * len / speed;
        }
        IEnumerator CounterRoutine(Vector3 attacker)
        {
            _busy = true;
            if (_turnCo != null) { StopCoroutine(_turnCo); _turnCo = null; }   // its own 0.10 s turn wins
            Quaternion from = transform.rotation; var d = attacker - transform.position; d.y = 0;
            Quaternion to = d.sqrMagnitude > 0.01f ? Quaternion.LookRotation(d) : from;
            for (float t = 0; t < 0.10f; t += Time.deltaTime) { transform.rotation = Quaternion.Slerp(from, to, t / 0.10f); yield return null; }
            transform.rotation = to;
            float len = _model.Strike(1.3f);
            yield return new WaitForSeconds(Mathf.Min(len, 0.7f));
            for (float t = 0; t < 0.15f; t += Time.deltaTime) { transform.rotation = Quaternion.Slerp(to, _homeRot, t / 0.15f); yield return null; }
            transform.rotation = _homeRot;
            _busy = false;
        }

        public void Stun() { if (!_dead && _model != null && !Unit.Titan && !_busy && _model.Stunned()) StartCoroutine(StunRoutine()); }

        // Broken (MECHANICS.md 3.1 and 9.4): a weakness break, told apart from Stun's dazed crouch. A heavy recoil,
        // a 0.22 s hit-stop hold, then the shoulders-down posture pulse back into the stance (the lost turn itself
        // shows "Broken!"). The cracked ground and the BREAK! banner come from BattleController.
        public void Broken() { if (!_dead && _model != null && !Unit.Titan && !_busy) StartCoroutine(BrokenRoutine()); }
        IEnumerator BrokenRoutine()
        {
            _busy = true;
            _model.Hit(true);
            yield return new WaitForSeconds(0.16f);
            if (_dead) { _busy = false; yield break; }
            _model.SetFrozen(true); yield return new WaitForSeconds(0.22f); _model.SetFrozen(false);
            if (_posture != null) _posture.Pulse(false);
            yield return new WaitForSeconds(0.35f);
            if (!_dead) _model.Idle(0.25f);
            _busy = false;
        }
        IEnumerator StunRoutine() { yield return new WaitForSeconds(2.4f); if (!_dead && !_busy) _model.Idle(0.3f); }

        public void Lose() { if (!_dead && _model != null) { _busy = true; _model.Defeat(); } }
        IEnumerator HitRoutine(bool big)
        {
            // Knockback (MECHANICS.md 4.4): out in 0.08 s (ease-out), hold 0.05 s, back in 0.30 s (ease-in-out).
            // HP heroes shrug hits off (smaller push).
            Vector3 back = -transform.forward * (big ? 0.34f : 0.2f) * (Unit.Template.Role == Role.Hp ? 0.8f : 1f);
            while (Holding) yield return null;   // the push starts when hit-stop ends (MECHANICS.md 4.4)
            for (float t = 0; t < 0.08f; t += Time.deltaTime) { float k = t / 0.08f; transform.position = _home + back * (1 - (1 - k) * (1 - k)); yield return null; }
            transform.position = _home + back;
            yield return new WaitForSeconds(0.05f);
            for (float t = 0; t < 0.30f; t += Time.deltaTime) { float k = t / 0.30f; transform.position = _home + back * (1 - EaseIO(k)); yield return null; }
            transform.position = _home;
        }
        // The Titan's hit shake (MECHANICS.md 13): a damped sideways tremor with a small rock back, after hit-stop, 0.32 s
        // (heavy 0.42 s); 5 cm / 9 cm at the peak, so its 4 m bulk reads the blow without sliding. Ends exactly at home, and
        // stops early if a move takes the transform (busy).
        IEnumerator TitanShake(bool big)
        {
            while (Holding) yield return null;
            if (this == null) yield break;
            float len = big ? 0.42f : 0.32f, amp = big ? 0.09f : 0.05f;
            Vector3 side = transform.right, back = -transform.forward;
            for (float t = 0; t < len; t += Time.deltaTime)
            {
                if (this == null || _busy || _dead) yield break;
                float k = t / len, env = (1 - k) * (1 - k);
                transform.position = _home + side * (Mathf.Sin(k * 6f * Mathf.PI) * amp * env) + back * (Mathf.Sin(Mathf.Min(1f, k * 2f) * Mathf.PI) * amp * 0.6f);
                yield return null;
            }
            if (this != null && !_busy) transform.position = _home;
        }

        public void Die()
        {
            if (_dead) return;
            _dead = true;
            if (_model?.Root != null) foreach (var f in _model.Root.GetComponentsInChildren<HornFire>(true)) f.Out();
            if (_face != null) _face.Set(FaceExpression.Dead);
            if (_animator != null) _animator.SetTrigger("Die");
            if (_model != null && _model.Die()) StartCoroutine(SinkAfterDeath());
            else StartCoroutine(DieRoutine());
            if (_hollow != null) StartCoroutine(HollowLook.FadeOut(_hollow, _shadow, () => this != null && _dead));   // fallen heroes stay where they fell
        }
        IEnumerator DieRoutine()
        {
            Quaternion from = transform.rotation, to = from * Quaternion.Euler(-80, 0, 0);
            for (float k = 0; k < 1; k += Time.deltaTime / 0.45f) { transform.rotation = Quaternion.Slerp(from, to, Ease(k)); yield return null; }
            Vector3 p = transform.position;
            for (float k = 0; k < 1; k += Time.deltaTime / 0.8f) { transform.position = p + Vector3.down * k * 0.6f; yield return null; }
            if (Aura) Aura.gameObject.SetActive(false);
            if (Ring) Ring.gameObject.SetActive(false);
        }

        // After the death clip the fallen stay where they fell (owner request, 2026-11-26: sinking into the
        // ground read as vanishing); their ring and aura go out. Enemy bodies clear at the next wave.
        IEnumerator SinkAfterDeath()
        {
            yield return new WaitForSeconds(1.1f);
            if (Aura) Aura.gameObject.SetActive(false);
            if (Ring) Ring.gameObject.SetActive(false);
        }

        // Melee travel (Core.Travel, motion audit 2026-12-04): the time follows the distance, the speed is steady (ease in and out
        // over Travel.Ramp), and the run clip plays at the speed whose feet push at that ground speed, so they stay planted.
        // back: the run home, a backpedal (the run clip backwards) facing the foe. Before: a fixed 0.26 s / 0.25 s lerp on a
        // 1.4x jog (feet skated at 2-5x their stride) and a forward jog sliding backwards home.
        IEnumerator RunTo(Vector3 from, Vector3 to, bool back)
        {
            var m = _model; float dist = Vector3.Distance(from, to);
            float dur = (float)(back ? Travel.BackTime(dist) : Travel.Time(dist));
            if (m != null)
            {
                string clip = m.ClipName(back && m.Has("Run_Back") ? "Run_Back" : "Run");
                float scale = Model != null ? Model.localScale.x : 1f;
                float speed = (float)Travel.ClipSpeed(clip, dist, dur, scale, Unit.Template.Id) / Mathf.Max(0.3f, m.Tempo);
                m.RunAt(speed, back);
                BattleController.Beat?.Invoke($"travel {Unit.Template.Id} {(back ? "back" : "in")} dist={dist:0.00} time={dur:0.000} clip={clip ?? "-"} speed={speed * m.Tempo:0.00} slide={Travel.Slide(clip, dist, dur, scale, Unit.Template.Id):0.00}");
            }
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                transform.position = Vector3.LerpUnclamped(from, to, (float)Travel.Progress(t / dur));
                yield return null;
                if (this == null) yield break;
            }
            transform.position = to;
        }

        // Turn toward a point while acting, then back to the rest pose (units idle facing the centre). Eased over
        // Travel.TurnIn / TurnHome seconds (motion audit 2026-12-04: a one-frame turn popped 150 degrees at the new camera).
        public void Face(Vector3 target) { var d = target - transform.position; d.y = 0; if (d.sqrMagnitude > 0.01f) TurnTo(Quaternion.LookRotation(d), (float)Travel.TurnIn); }
        public void FaceHome() => TurnTo(_homeRot, (float)Travel.TurnHome);
        Coroutine _turnCo;
        void TurnTo(Quaternion to, float dur)
        {
            if (_turnCo != null) StopCoroutine(_turnCo);
            if (!isActiveAndEnabled || Quaternion.Angle(transform.rotation, to) < 1f) { transform.rotation = to; _turnCo = null; return; }
            _turnCo = StartCoroutine(TurnRoutine(to, dur));
        }
        IEnumerator TurnRoutine(Quaternion to, float dur)
        {
            Quaternion from = transform.rotation;
            for (float t = 0; t < dur; t += Time.deltaTime) { transform.rotation = Quaternion.Slerp(from, to, Ease(t / dur)); yield return null; }
            transform.rotation = to; _turnCo = null;
        }

        static float Ease(float k) => 1 - Mathf.Pow(1 - Mathf.Clamp01(k), 3);
        static float EaseIO(float k) { k = Mathf.Clamp01(k); return k < 0.5f ? 2 * k * k : 1 - Mathf.Pow(-2 * k + 2, 2) / 2; }
        public Vector3 Center => transform.position + Vector3.up * (HeadTop ? (HeadTop.position.y - transform.position.y) * 0.55f : 1f);
    }
}
