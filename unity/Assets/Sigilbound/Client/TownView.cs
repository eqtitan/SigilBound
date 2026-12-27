// The home town in 3D (docs/sigilbound/art/TOWN.md): one baked mesh from Resources/Town (Tools~/scenery/make_town.py), its
// painted ground and its glowing parts. The light is in the paint, so there is a single moon and no lamps at run time.
// App.Town.cs shows it behind Home; while it stands, the arena's scenery and light are put away and come back after it.
using System.IO;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class TownView
    {
        const string TownRes = "Town/";
        // Toward the scene from the moon: make_town.py traced its shadows from the same side.
        static readonly Vector3 MoonDir = new Vector3(0.46f, -0.8f, 0.38f);
        static readonly Color Night = new Color(0.043f, 0.039f, 0.078f);

        GameObject _root, _clutter; Material _glow; int _tier = -1;
        Mesh _town, _small, _lights;
        Light _sun, _fill; (Color c, float i, Quaternion r) _sunWas, _fillWas;
        (Color amb, bool fog, Color fogC, float near, float far) _was; Color _clearWas;
        readonly Arena _arena;
        public bool Shown { get; private set; }
        public TownView(Arena arena) { _arena = arena; arena.BeforeBuild += Hide; }

        static readonly int FillColorId = Shader.PropertyToID("_SigilFillColor"), FillDirId = Shader.PropertyToID("_SigilFillDir"), EdgeId = Shader.PropertyToID("_SigilEdge");
        Color _fillColWas; Vector4 _fillDirWas; float _edgeWas;

        string _season = "";
        // tier: graphics; season: Core Town.Season ("" or "krampus"), the same town in other clothes.
        public void Show(int tier, string season)
        {
            if (Shown && tier == _tier && season == _season) return;
            if (season != _season) { Drop(); _season = season; }
            if (_town == null && !Load()) return;
            if (_root == null || tier != _tier) Dress(tier);
            if (Shown) return;
            Shown = true; _root.SetActive(true);
            if (_arena.SceneryRoot != null) _arena.SceneryRoot.gameObject.SetActive(false);
            _was = (RenderSettings.ambientLight, RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
            _clearWas = _arena.Cam.backgroundColor;
            _sun = _arena.Sun; _fill = _arena.Fill;
            _sunWas = (_sun.color, _sun.intensity, _sun.transform.rotation); _fillWas = (_fill.color, _fill.intensity, _fill.transform.rotation);
            _fillColWas = Shader.GetGlobalColor(FillColorId); _fillDirWas = Shader.GetGlobalVector(FillDirId); _edgeWas = Shader.GetGlobalFloat(EdgeId);
            RenderSettings.ambientLight = new Color(0.66f, 0.66f, 0.69f);
            RenderSettings.fog = true; RenderSettings.fogColor = Night; RenderSettings.fogStartDistance = 50; RenderSettings.fogEndDistance = 84;
            _arena.Cam.backgroundColor = Night;
            _sun.color = new Color(0.97f, 0.97f, 1f); _sun.intensity = 1.15f; _sun.transform.rotation = Quaternion.LookRotation(MoonDir);
            _fill.intensity = 0f; PostFx.Town(true);
            // the heroes' own front light, warm from the braziers round the square
            Shader.SetGlobalVector(FillDirId, new Vector3(0.1f, 0.6f, -0.8f).normalized); Shader.SetGlobalColor(FillColorId, new Color(1f, 0.84f, 0.66f) * 0.7f);
            Shader.SetGlobalFloat(EdgeId, 0f);
        }

        public void Hide()
        {
            if (!Shown) return;
            Shown = false; PostFx.Town(false); if (_root != null) _root.SetActive(false);
            if (_arena.SceneryRoot != null) _arena.SceneryRoot.gameObject.SetActive(true);
            RenderSettings.ambientLight = _was.amb; RenderSettings.fog = _was.fog; RenderSettings.fogColor = _was.fogC; RenderSettings.fogStartDistance = _was.near; RenderSettings.fogEndDistance = _was.far;
            _arena.Cam.backgroundColor = _clearWas;
            (_sun.color, _sun.intensity) = (_sunWas.c, _sunWas.i); _sun.transform.rotation = _sunWas.r;
            (_fill.color, _fill.intensity) = (_fillWas.c, _fillWas.i); _fill.transform.rotation = _fillWas.r;
            Shader.SetGlobalColor(FillColorId, _fillColWas); Shader.SetGlobalVector(FillDirId, _fillDirWas); Shader.SetGlobalFloat(EdgeId, _edgeWas);
        }

        // The lamps and the portal breathe a little (still with Reduce motion).
        public void Tick()
        {
            if (!Shown || _glow == null) return;
            if (_snow != null && _snow.gameObject.activeSelf == Access.ReduceMotion) _snow.gameObject.SetActive(!Access.ReduceMotion);
            float k = Access.ReduceMotion ? 1f : 1f + 0.09f * Mathf.Sin(Time.time * 1.7f) + 0.05f * Mathf.Sin(Time.time * 5.1f);
            _glow.SetColor("_EmissionColor", Color.white * (GlowGain * k));
        }
        const float GlowGain = 1.7f;

        string Tag => _season.Length > 0 ? "_" + _season : "";
        // Lets go of one season's meshes before the next is loaded.
        void Drop()
        {
            Hide(); if (_root != null) Object.Destroy(_root);
            foreach (var m in new[] { _town, _small, _lights }) if (m != null) Object.Destroy(m);
            _root = null; _town = _small = _lights = null; _tier = -1;
        }

        bool Load()
        {
            var a = Resources.Load<TextAsset>(TownRes + "town" + Tag);
            if (a == null) { Debug.LogWarning("[town] Resources/Town/town" + Tag + " missing"); return false; }
            Parse(a.bytes); Resources.UnloadAsset(a);
            return true;
        }

        void Parse(byte[] bytes)
        {
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (new string(br.ReadChars(4)) != "SBT1") throw new IOException("bad town header");
            int vc = br.ReadInt32(), parts = br.ReadInt32(); var ic = new int[parts];
            for (int i = 0; i < parts; i++) ic[i] = br.ReadInt32();
            var lo = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()); var sz = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
            var pos = new Vector3[vc]; var nrm = new Vector3[vc]; var uv = new Vector2[vc];
            for (int i = 0; i < vc; i++)
            {
                float x = (br.ReadInt16() + 32768) / 65535f, y = (br.ReadInt16() + 32768) / 65535f, z = (br.ReadInt16() + 32768) / 65535f;
                pos[i] = new Vector3(lo.x + x * sz.x, lo.y + y * sz.y, lo.z + z * sz.z);
                nrm[i] = new Vector3(br.ReadSByte(), br.ReadSByte(), br.ReadSByte()).normalized;
                float shade = br.ReadByte() / 255f; int row = br.ReadByte(); float light = br.ReadSByte() / 127f;
                uv[i] = row >= 32 ? new Vector2(0.06f + 0.88f * shade, (row - 32 + 0.5f) / 16f)
                                  : new Vector2((0.5f + shade * 63f) / 64f, (row * 16 + 0.5f + LightStep(light)) / 512f);
            }
            var meshes = new Mesh[parts];
            for (int p = 0; p < parts; p++)
            {
                // only the vertices this part uses, so a part that isn't drawn costs nothing
                var map = new System.Collections.Generic.Dictionary<int, int>(); var use = new System.Collections.Generic.List<int>(); var idx = new int[ic[p]];
                for (int i = 0; i < idx.Length; i++) { int v = br.ReadInt32(); if (!map.TryGetValue(v, out int n)) { n = use.Count; map[v] = n; use.Add(v); } idx[i] = n; }
                var P = new Vector3[use.Count]; var N = new Vector3[use.Count]; var U = new Vector2[use.Count];
                for (int i = 0; i < P.Length; i++) { P[i] = pos[use[i]]; N[i] = nrm[use[i]]; U[i] = uv[use[i]]; }
                var m = new Mesh { name = "Town" + p, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.vertices = P; m.normals = N; m.uv = U; m.triangles = idx; m.RecalculateBounds(); m.UploadMeshData(true);
                meshes[p] = m;
            }
            _town = meshes[0]; _small = meshes[1]; _lights = meshes[2];
        }
        // The ramp's 16 steps: 0 deep violet, 5.5 moonlight alone, 15 full firelight (paint_ramp in make_town.py).
        static float LightStep(float l) => Mathf.Clamp(l < 0 ? 5.5f + l * 9.5f / 1.7f : 5.5f + l * 9.5f, 0f, 15f);

        void Dress(int tier)
        {
            bool on = _root != null && _root.activeSelf;
            if (_root != null) Object.Destroy(_root);
            _tier = tier; _root = new GameObject("Town"); _root.SetActive(on);
            var ramp = Resources.Load<Texture2D>(TownRes + "ramp" + Tag); ramp.wrapMode = TextureWrapMode.Clamp;
            var glow = Resources.Load<Texture2D>(TownRes + "glow" + Tag); glow.wrapMode = TextureWrapMode.Clamp; glow.filterMode = FilterMode.Bilinear;
            var ground = Resources.Load<Texture2D>(TownRes + "ground" + Tag); ground.wrapMode = TextureWrapMode.Clamp; ground.anisoLevel = 4;
            var mat = new Material(Materials.Lit(Color.white, 0f, 0.05f)) { name = "Town", mainTexture = ramp }; mat.SetTexture("_BaseMap", ramp);
            SurfaceKit.Props(mat, tier);
            var gm = new Material(Materials.Lit(Color.white, 0f, 0.08f)) { name = "TownGround", mainTexture = ground }; gm.SetTexture("_BaseMap", ground);
            _glow = new Material(Materials.Glow(Color.black, Color.white, 1f)) { name = "TownGlow" }; _glow.SetTexture("_EmissionMap", glow);
            Part("Houses", _town, mat); _clutter = Part("Clutter", _small, mat); _clutter.SetActive(tier > 0); Part("Lights", _lights, _glow);
            Part("Ground", GroundMesh(), gm, true);
            _snow = null; if (_season == "krampus" && tier > 0) Snow();
        }
        // Krampus month: a thin, slow snowfall over the square (Medium and up; off with Reduce motion). One draw call.
        ParticleSystem _snow; static Material _flake;
        void Snow()
        {
            if (_flake == null)
            {
                const int n = 16; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Flake", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = new Vector2(x - 7.5f, y - 7.5f).magnitude / 7.5f; t.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1, 0, d))); }
                t.Apply(); _flake = Materials.Unlit(Color.white); _flake.mainTexture = t; _flake.name = "TownSnow";
            }
            var go = new GameObject("Snow"); go.transform.SetParent(_root.transform, false); go.transform.position = new Vector3(0, 13, 0);
            _snow = go.AddComponent<ParticleSystem>(); _snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = _snow.main; m.startLifetime = 9f; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.17f); m.maxParticles = 260; m.simulationSpace = ParticleSystemSimulationSpace.World; m.prewarm = true; m.loop = true;
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.86f, 1f, 0.35f), new Color(1f, 1f, 1f, 0.8f));
            var e = _snow.emission; e.rateOverTime = 28f;
            var s = _snow.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(44, 1, 30);
            var v = _snow.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(-0.5f, 0.2f); v.y = new ParticleSystem.MinMaxCurve(-1.7f, -1.1f); v.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = _flake; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            _snow.Play();
        }
        GameObject Part(string name, Mesh mesh, Material m, bool shadow = false)
        {
            var go = new GameObject(name); go.transform.SetParent(_root.transform, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = shadow;   // the town's own shadows are baked; the heroes' fall on the ground
            return go;
        }
        static Mesh GroundMesh()
        {
            const float x0 = -27, x1 = 27, z0 = -17, z1 = 24;   // make_town.py X0..Z1
            return new Mesh
            {
                name = "TownGround",
                vertices = new[] { new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z0) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
        }
    }
}
