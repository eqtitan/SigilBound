// The home town (docs/sigilbound/art/TOWN.md): a path-traced picture of it (Tools~/scenery/town_render.py) behind the live
// team, seen by the very camera that took the picture, with everything that moves drawn on top (TownFx.cs).
// App.Town.cs shows it behind Home; while it stands, the arena's scenery and light are put away and come back after it.
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class TownView
    {
        const string TownRes = "Town/";
        static readonly Color Night = new Color(0.035f, 0.042f, 0.085f);
        const float PlateAt = 120f;   // metres from the camera: behind every hero and every effect

        GameObject _root; Texture2D _picture; Material _paint; TownFx _fx; string _season; int _tier = -1;
        Light _sun, _fill; (Color c, float i, Quaternion r) _sunWas, _fillWas;
        (Color amb, bool fog) _was; Color _clearWas;
        readonly Arena _arena;
        public bool Shown { get; private set; }
        public TownFx Fx => _fx;
        public TownView(Arena arena) { _arena = arena; arena.BeforeBuild += Hide; }

        static readonly int FillColorId = Shader.PropertyToID("_SigilFillColor"), FillDirId = Shader.PropertyToID("_SigilFillDir"), EdgeId = Shader.PropertyToID("_SigilEdge"),
            NightRimId = Shader.PropertyToID("_SigilNightRim"), EnvNightId = Shader.PropertyToID("_SigilEnvNight");
        Color _fillColWas; Vector4 _fillDirWas; float _edgeWas, _nightRimWas, _envNightWas;

        public static Vector3 Eye => new Vector3(Town.EyeX, Town.EyeY, Town.EyeZ);
        public static Quaternion Look => Quaternion.Euler(Town.Pitch, 0, 0);

        // tier: graphics; season: Core Town.Season ("" or "krampus"), the same town in other clothes.
        public void Show(int tier, string season)
        {
            if (Shown && tier == _tier && season == _season) return;
            if (season != _season || _root == null) { Drop(); _season = season; if (!Build()) return; }
            _tier = tier; _fx.Tier = tier;
            if (Shown) return;
            Shown = true; _arena.TownStands = true; _root.SetActive(true);
            if (_arena.SceneryRoot != null) _arena.SceneryRoot.gameObject.SetActive(false);
            _was = (RenderSettings.ambientLight, RenderSettings.fog); _clearWas = _arena.Cam.backgroundColor;
            _sun = _arena.Sun; _fill = _arena.Fill;
            _sunWas = (_sun.color, _sun.intensity, _sun.transform.rotation); _fillWas = (_fill.color, _fill.intensity, _fill.transform.rotation);
            _fillColWas = Shader.GetGlobalColor(FillColorId); _fillDirWas = Shader.GetGlobalVector(FillDirId); _edgeWas = Shader.GetGlobalFloat(EdgeId);
            _nightRimWas = Shader.GetGlobalFloat(NightRimId); _envNightWas = Shader.GetGlobalFloat(EnvNightId);
            RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.48f); RenderSettings.fog = false; _arena.Cam.backgroundColor = Night;
            // the picture's moon, from behind the left roofs, and the lava's warm light from the right
            _sun.color = new Color(0.80f, 0.88f, 1f); _sun.intensity = 1.0f; _sun.transform.rotation = Quaternion.LookRotation(new Vector3(0.6f, -0.72f, -0.35f));
            _fill.intensity = 0f; PostFx.Town(true);
            Shader.SetGlobalVector(FillDirId, new Vector3(0.75f, 0.35f, -0.55f).normalized); Shader.SetGlobalColor(FillColorId, new Color(1f, 0.62f, 0.36f) * 0.80f);
            Shader.SetGlobalFloat(EdgeId, 0f);
            // a night arena behind the town left its element glow on every hero: pale, glassy outlines (owner's phone, 2026-12-27)
            Shader.SetGlobalFloat(NightRimId, 0f); Shader.SetGlobalFloat(EnvNightId, 1f);
        }

        public void Hide()
        {
            if (!Shown) return;
            Shown = false; _arena.TownStands = false; PostFx.Town(false); if (_root != null) _root.SetActive(false);
            if (_arena.SceneryRoot != null) _arena.SceneryRoot.gameObject.SetActive(true);
            RenderSettings.ambientLight = _was.amb; RenderSettings.fog = _was.fog; _arena.Cam.backgroundColor = _clearWas;
            (_sun.color, _sun.intensity) = (_sunWas.c, _sunWas.i); _sun.transform.rotation = _sunWas.r;
            (_fill.color, _fill.intensity) = (_fillWas.c, _fillWas.i); _fill.transform.rotation = _fillWas.r;
            Shader.SetGlobalColor(FillColorId, _fillColWas); Shader.SetGlobalVector(FillDirId, _fillDirWas); Shader.SetGlobalFloat(EdgeId, _edgeWas);
            Shader.SetGlobalFloat(NightRimId, _nightRimWas); Shader.SetGlobalFloat(EnvNightId, _envNightWas);
        }

        public void Tick() { if (Shown) _fx.Tick(); }

        void Drop()
        {
            Hide(); if (_root != null) Object.Destroy(_root); if (_picture != null) Object.Destroy(_picture); if (_paint != null) Object.Destroy(_paint);
            _fx?.Dispose(); _root = null; _picture = null; _paint = null; _fx = null; _tier = -1;
        }

        bool Build()
        {
            string tag = _season.Length > 0 ? "_" + _season : "";
            var jpg = Resources.Load<TextAsset>(TownRes + "town" + tag); var spots = Resources.Load<TextAsset>(TownRes + "spots" + tag); var atlas = Resources.Load<TextAsset>(TownRes + "fx");
            if (jpg == null || spots == null || atlas == null) { Debug.LogWarning("[town] Resources/Town is missing files for '" + _season + "'"); return false; }
            // Read as bytes, so no import setting shrinks or squares the picture (L295).
            _picture = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Town", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            bool ok = _picture.LoadImage(jpg.bytes, true); Resources.UnloadAsset(jpg);
            if (!ok) { Debug.LogWarning("[town] the picture can't be read"); return false; }
            _root = new GameObject("Town"); _root.SetActive(false);
            _paint = Materials.Unlit(Color.white); _paint.name = "Town"; _paint.mainTexture = _picture; _paint.renderQueue = 2990;   // after the team is drawn, before anything see-through
            float hw = PlateAt * Town.TanWide, hh = hw * _picture.height / _picture.width;
            var plate = new GameObject("Picture"); plate.transform.SetParent(_root.transform, false); plate.transform.SetPositionAndRotation(Eye + Look * Vector3.forward * PlateAt, Look);
            var mesh = new Mesh { name = "TownPicture", vertices = new[] { new Vector3(-hw, -hh), new Vector3(-hw, hh), new Vector3(hw, hh), new Vector3(hw, -hh) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, colors = new[] { Color.white, Color.white, Color.white, Color.white }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            plate.AddComponent<MeshFilter>().sharedMesh = mesh; Plain(plate.AddComponent<MeshRenderer>(), _paint);
            _fx = new TownFx(_root.transform, spots.text, atlas.bytes, _season);
            return true;
        }
        internal static void Plain(MeshRenderer r, Material m) { r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; }
    }
}
