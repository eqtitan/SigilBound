// Hell's Puzzle on its holder (docs/sigilbound/art/HELLS_PUZZLE.md 4-6, Core/Relics.cs). The pendant is its own GLB
// (StreamingAssets/Models/accessories/SB_Acc_hells_puzzle.glbz, shipped by prepare-models with the hero models) with its
// own renderer and its own material (L052: inside the hero atlas its ember glow would take the hero's element colour and
// dim with the hero's eyes). The material is the hero shader (Sigilbound/CharacterPainted) with the puzzle's albedo and a
// mask from its glow map; every frame its _GlowColor is ember x GlowGain x the hp_glow bone's scale, which the clip
// HellsPuzzle_Unfold animates (glTF can't animate material values, so the clip drives a bone).
// It hangs at the holder's hip_r on a 3-link spring chain made here (nodes sb_66_0..3 under the pelvis, chain kind,
// SpringRigs.HellsPuzzle: joints 10 cm wide, so the 21 cm box rests outside the thigh) and simulated by the holder's
// SpringBones against its body colliders like any GLB chain. If the hero's model is swapped (a stand-in replaced by the
// real model, L032), the pendant is hung again on the new one.
using System.Collections;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class HellsPuzzle : MonoBehaviour
    {
        public const string Socket = "hip_r";            // RigPhysics.StandardSockets: the right hip
        public const string ClipName = "HellsPuzzle_Unfold";
        public const float ClipLength = 1.5f;            // HELLS_PUZZLE.md 3: the clip's own length (design grid)
        // Play speed: the clip, its glow (hp_glow bone) and the beat grid stretch together (owner decision hells-puzzle-3s:
        // 1.5 grid seconds last 2.09 s at 1x).
        public static float PlaySpeed => (float)(1.0 / PuzzleCloseup.Stretch);
        public const float GlowGain = 3.2f;              // previews: strength 3.2 x hp_glow
        public static readonly Color Ember = new Color(1f, 0x4A / 255f, 0x1C / 255f);   // #FF4A1C
        const float LinkPitch = 0.024f;                   // m (glTF space of the hero, before its height scale)

        CharacterView _view; HeroModel _on;
        Transform _box, _glowBone, _chainRoot; Material _mat; Animation _anim;
        public bool Spent { get; private set; }
        public bool Hung => _box != null;
        public Transform Box => _box;
        // Where the chains leave from: the box's centre (10.5 cm below the bail, in the hero's scale).
        public Vector3 Core => _box != null ? _box.TransformPoint(new Vector3(0, -0.105f, 0)) : _view != null ? _view.Center : transform.position;

        public static HellsPuzzle Attach(CharacterView v)
        {
            if (v == null) return null;
            var p = v.GetComponent<HellsPuzzle>();
            if (p == null) { p = v.gameObject.AddComponent<HellsPuzzle>(); p._view = v; }
            return p;
        }
        public static HellsPuzzle Of(CharacterView v) => v != null ? v.GetComponent<HellsPuzzle>() : null;

#if SB_GLTFAST
        static GLTFast.GltfImport s_gltf; static Texture2D s_alb, s_mask; static bool s_loading, s_failed;

        static IEnumerator Load()
        {
            if (s_gltf != null || s_failed) yield break;
            if (s_loading) { while (s_loading) yield return null; yield break; }
            s_loading = true;
            byte[] glb = null, alb = null, glow = null;
            yield return HeroModels.ReadModelFile("accessories/SB_Acc_hells_puzzle.glb", b => glb = b);
            yield return HeroModels.ReadModelFile("accessories/SB_Acc_hells_puzzle_albedo.jpg", b => alb = b);
            yield return HeroModels.ReadModelFile("accessories/SB_Acc_hells_puzzle_glow.png", b => glow = b);
            if (glb == null || alb == null) { s_failed = true; s_loading = false; Debug.LogWarning("SBPUZZLE model missing"); yield break; }
            var gltf = HeroModels.NewImport();
            var load = gltf.LoadGltfBinary(glb, null, HeroModels.LegacyClips);
            while (!load.IsCompleted) yield return null;
            if (load.IsFaulted || !load.Result) { s_failed = true; s_loading = false; gltf.Dispose(); Debug.LogWarning("SBPUZZLE model failed to load"); yield break; }
            s_alb = HeroModels.DecodeImage(alb, false);
            var g = HeroModels.DecodeImage(glow, false, true);
            Color32[] gp = null; int gw = 4, gh = 4;
            if (g != null) { gp = g.GetPixels32(); gw = g.width; gh = g.height; Destroy(g); }
            var mask = HeroModels.GlowMask(gp, gw, gh);
            s_mask = new Texture2D(gw, gh, TextureFormat.RGBA32, true, true); s_mask.SetPixels32(mask); s_mask.Apply(true, true);
            s_gltf = gltf; s_loading = false;
            Debug.Log("SBPUZZLE model loaded");
        }

        // The puzzle's own material instance (never the hero's): the hero shader, its own albedo and glow mask.
        static Material MakeMaterial()
        {
            var tmpl = Resources.Load<Material>("SigilMaterials/HeroPainted");
            var sh = Shader.Find("Sigilbound/CharacterPainted");
            var m = tmpl != null ? new Material(tmpl) : sh != null ? new Material(sh) : new Material(Materials.Lit(Color.white, 0.3f, 0.4f));
            m.name = "HellsPuzzle";
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", s_alb);
            m.mainTexture = s_alb;
            if (m.HasProperty("_MaskMap")) m.SetTexture("_MaskMap", s_mask);
            if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", Ember * 0.5f);
            if (m.HasProperty("_EnvStrength")) m.SetFloat("_EnvStrength", 0.6f);
            if (m.HasProperty("_EmissionColor")) { m.EnableKeyword("_EMISSION"); if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", s_mask); }
            return m;
        }
#endif

        void LateUpdate()
        {
            if (_view == null) return;
            var hero = _view.Hero;
            if (hero != _on) { Unhang(); _on = hero; if (hero != null) StartCoroutine(Hang(hero)); }
            if (_mat != null && _glowBone != null)
            {
                var c = Ember * GlowGain * Mathf.Max(0f, _glowBone.localScale.x);
                if (_mat.HasProperty("_GlowColor")) _mat.SetColor("_GlowColor", c);
                if (_mat.HasProperty("_EmissionColor")) _mat.SetColor("_EmissionColor", c);
            }
        }

        void Unhang()
        {
            if (_chainRoot != null) Destroy(_chainRoot.gameObject);
            _chainRoot = null; _box = null; _glowBone = null; _anim = null;
            if (_mat != null) Destroy(_mat);
            _mat = null;
        }
        void OnDestroy() { if (_mat != null) Destroy(_mat); }

        IEnumerator Hang(HeroModel hero)
        {
#if SB_GLTFAST
            yield return Load();
            if (s_gltf == null || hero != _on || hero.Root == null) yield break;
            var holder = hero.Root.transform;
            var pelvis = BodyShaper.Find(holder, "pelvis");
            var body = hero.Root.GetComponentInChildren<BodyPhysics>();
            if (pelvis == null || body == null) { Debug.Log($"SBPUZZLE {_view.Unit?.Template?.Id}: no pelvis or body colliders (stand-in), not hung"); yield break; }
            // hip_r (RigPhysics.StandardSockets): beside the right thigh's top, pushed out by the thigh collider's radius
            // plus 1.5 cm (the hip fit's anchor), at pelvis height, in the model holder's own (unscaled glTF) space.
            var thigh = BodyShaper.Find(holder, "thigh_r");
            Vector3 pel = holder.InverseTransformPoint(pelvis.position);
            Vector3 th = thigh != null ? holder.InverseTransformPoint(thigh.position) : pel + new Vector3(0.1f, 0, 0);
            float thighR = 0.08f;
            foreach (var b in body.Bodies) if (b.Name == "thigh_r") thighR = b.R;
            float side = Mathf.Sign(th.x - pel.x); if (side == 0) side = 1;
            var anchor = new Vector3(th.x + side * (thighR + 0.015f), pel.y, pel.z);
            // the chain: 3 links (4 nodes, the last the tip), hanging straight down at rest
            var n0 = new GameObject($"sb_{ChainKinds.PuzzleChain}_0").transform;
            n0.SetParent(holder, false); n0.localPosition = anchor; n0.localRotation = Quaternion.identity; n0.localScale = Vector3.one;
            n0.SetParent(pelvis, true);   // rides on the hips; keeps the holder's space for its children
            var prev = n0; var links = new Transform[ChainKinds.PuzzleJoints];
            for (int i = 1; i <= ChainKinds.PuzzleJoints; i++)
            {
                var n = new GameObject($"sb_{ChainKinds.PuzzleChain}_{i}").transform;
                n.SetParent(prev, false); n.localPosition = new Vector3(0, -LinkPitch, 0); n.localRotation = Quaternion.identity;
                links[i - 1] = prev; prev = n;
            }
            var ironMat = Materials.Lit(new Color(0.16f, 0.14f, 0.13f), 0.7f, 0.45f);
            for (int i = 0; i < ChainKinds.PuzzleJoints; i++)
            {
                var l = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                var col = l.GetComponent<Collider>(); if (col != null) Destroy(col);
                l.name = "puzzle_link"; l.transform.SetParent(links[i], false);
                l.transform.localPosition = new Vector3(0, -LinkPitch * 0.5f, 0);
                l.transform.localRotation = Quaternion.Euler(0, i % 2 == 0 ? 0 : 90, 0);
                l.transform.localScale = new Vector3(0.012f, LinkPitch * 0.62f, 0.006f);
                l.GetComponent<Renderer>().sharedMaterial = ironMat;
            }
            // the box on the tip: its own instance of the GLB, its eye turned 45 degrees outward-forward
            var boxHolder = new GameObject("HellsPuzzleModel").transform;
            boxHolder.SetParent(prev, false); boxHolder.localPosition = Vector3.zero; boxHolder.localRotation = Quaternion.Euler(0, side * 45f, 0);
            var inst = s_gltf.InstantiateMainSceneAsync(boxHolder);
            while (!inst.IsCompleted) yield return null;
            if (inst.IsFaulted || !inst.Result || boxHolder == null || hero != _on) { if (n0 != null) Destroy(n0.gameObject); yield break; }
            _mat = MakeMaterial();
            foreach (var r in boxHolder.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = _mat; r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
            _glowBone = BodyShaper.Find(boxHolder, "hp_glow");
            _anim = boxHolder.GetComponentInChildren<Animation>();
            if (_anim == null || _anim.GetClip(ClipName) == null)
            {
                // glTFast adds the clips on the scene's top object; if not, put them on the object above the rig's root
                var top = boxHolder.childCount == 1 && boxHolder.GetChild(0).Find("hp_root") == null && boxHolder.GetChild(0).childCount > 1 ? boxHolder.GetChild(0) : boxHolder;
                _anim = top.TryGetComponent<Animation>(out var a0) ? a0 : top.gameObject.AddComponent<Animation>();   // not ??: the editor fake null defeats it (FakeNullTests)
                foreach (var c in s_gltf.GetAnimationClips() ?? new AnimationClip[0]) if (c != null && _anim.GetClip(c.name) == null) _anim.AddClip(c, c.name);
            }
            _anim.playAutomatically = false;
            _box = BodyShaper.Find(boxHolder, "hp_root") ?? boxHolder;
            _chainRoot = n0;
            Pose(Spent ? ClipLength : 0f);   // dormant (glow 0.10), or spent (0.15) if it already opened in this battle
            // the chain joins the holder's spring simulation (a new SpringBones if the hero had no chains)
            var host = body.gameObject;
            var sb = host.TryGetComponent<SpringBones>(out var sb0) ? sb0 : host.AddComponent<SpringBones>();
            sb.Init(holder, _view.Unit?.Template?.Id, body);
            Debug.Log($"SBPUZZLE hung {_view.Unit?.Template?.Id} at {Socket} side={(side > 0 ? "+x" : "-x")} anchor=({anchor.x:0.000},{anchor.y:0.000},{anchor.z:0.000}) thighR={thighR:0.000} joints={sb.Joints} heroLimitJoints={sb.HeroLimitJoints}");
#else
            yield break;
#endif
        }

        // Freezes the clip at time t (no playback): dormant at 0, spent at the end.
        void Pose(float t)
        {
            if (_anim == null) return;
            var st = _anim[ClipName]; if (st == null) return;
            _anim.Stop();
            st.enabled = true; st.weight = 1f; st.time = Mathf.Min(t, st.length); _anim.Sample(); st.enabled = false;
        }

        // Plays the unfold (5 phases over 1.5 grid seconds, 2.09 s at 1x; legacy Animation runs on scaled time, so it follows battle speed)
        // and leaves the box dull and shut for the rest of the battle. Returns false when there is no model to animate.
        public bool Open()
        {
            Spent = true;
            if (_anim == null || _anim[ClipName] == null) return false;
            var st = _anim[ClipName]; st.wrapMode = WrapMode.ClampForever; st.speed = PlaySpeed; st.time = 0f;   // from the start (it opens twice on the Titan)
            _anim.Play(ClipName);
            return true;
        }
        // Holds the unfold where it is (the close-up easing back at bloom's end), then lets it run on.
        public void Hold(bool on)
        {
            var st = _anim != null ? _anim[ClipName] : null;
            if (st != null) st.speed = on ? 0f : PlaySpeed;
        }
        // Spent without the show (a battle skipped or the cinematic cut short): dull glow, shut.
        public void MarkSpent() { Spent = true; Pose(ClipLength); }
        public float GlowNow => _glowBone != null ? _glowBone.localScale.x : -1f;
    }
}
