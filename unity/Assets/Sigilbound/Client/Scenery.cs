// Battle arenas after game3d/scenery.mjs: the ten chapter themes, plus five act 2 themes (harbor
// posts and lanterns, fen dead trees and reeds, barrow stones and mounds, glowing ember groves, storm-coast rain) (same colours, scaled like the web
// rig), a two-tone ground with a worn patch around the rune circle and a winding dirt path, water or
// lava where the theme has them, scatter (grass tufts, rocks, trees with themed leaves, crystals,
// mushrooms, badland strata), dark silhouettes on the horizon, and drifting motes (leaves, spray,
// dust, fireflies, sparks, petals, embers). Everything is built in code, deterministic per chapter.
// The scenery pass (SCENERY.md): props come from the baked Blender kit (SceneryKit) painted by one ramp
// per theme, the sky, ridges and ground are painted in code (SceneryPaint), and boss stages get an
// ArenaReactor (ArenaReact.cs) that makes the backdrop answer the fight.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class Scenery
    {
        // The biome table moved to Core/Biomes.cs (the scene generator and its tests read it too).
        static ArenaReactor.Hazard HazardOf(string vent) => vent switch
        {
            "water" => ArenaReactor.Hazard.Water, "lava" => ArenaReactor.Hazard.Lava, "crystal" => ArenaReactor.Hazard.Crystal, "spores" => ArenaReactor.Hazard.Spores, _ => ArenaReactor.Hazard.Dust,
        };
        public static string ThemeName(int chapter, bool titan) => ThemeOf(chapter, titan).Name;
        static Biome ThemeOf(int chapter, bool titan) => Biomes.Of(chapter, titan);
        public static Color ShadowColor(int chapter, bool titan) => Palette.Hex(ThemeOf(chapter, titan).Sil);
        public static (float near, float far) FogRange(int chapter, bool titan) { var th = ThemeOf(chapter, titan); return (th.FogNear, th.FogFar); }
        public static bool Stormy(int chapter, bool titan) => ThemeOf(chapter, titan).Storm;

        const float AG = 0.46f, AP = 0.55f; // albedo scaling for the ground and the props (the web's bright rig)
        static Color D(string hex, float k) { var c = Palette.Hex(hex) * k; c.a = 1; return c; }

        // The painted textures for the last arena (they are rebuilt only when the arena changes).
        static string _paintKey; static readonly List<Object> _paint = new List<Object>();
        // The fire and ember glows (lanterns, torch posts, fire story pieces; braziers): NightLights finds its sources by them.
        public static Material RampMaterial => _ramp;
        // Bumped whenever cached paint (materials, textures) or terrain meshes are destroyed: a scenery kept from an earlier
        // build (Arena's menu arena) still points at them and would draw magenta / without ground, so it must be rebuilt.
        public static int PaintVersion;
        // The arena floor under the fight (Core/ArenaFloor, review A1/A2): a sharp patch with a ragged outline and one clutter mesh.
        // FloorOff: the tour's "before" (ShotsMode, SBFRAMECOST arena-floor) - no floor and no clutter.
        public static bool FloorOff;
        static Mesh _floorMesh, _clutterMesh;
        // A crystal land's crystals: lit facets, mote-coloured, with a glow under the bloom threshold (0.88). Half smooth: at 0.78 a
        // whole flat facet that faced the sun turned into one white slab with a halo (05-3, 06-6).
        static Material CrystalMat(Color mote) => CrystalMat(mote * 0.42f, mote, 0.12f);
        static Material CrystalMat(Color body, Color mote, float glow) { var m = Materials.Glow(body, mote, glow); m = new Material(m) { name = "SceneryCrystal" }; if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.5f); return Keep(m); }
        static Material _groundMat, _clutterMat, _arenaFloorMat, _waterMat, _ramp, _farRamp, _glow, _cap, _fire, _ember; static Material[] _backMats; static Mesh[] _arcs; static bool _baked;   // _baked: this land wears the baked backdrop (BackdropKit)
        static Material _domeMat, _starMat; static Mesh _dome, _stars;   // the sky dome behind the painted arcs (SceneryPaint.Dome) and the night's stars
        static readonly Dictionary<string, Material> _glows = new Dictionary<string, Material>();
        static Color32[] _rampPx, _farRampPx;                                       // the ramps on the CPU, to paint generated landmarks
        static readonly Dictionary<string, Material> _landmarkMats = new Dictionary<string, Material>();
        static T Keep<T>(T o) where T : Object { _paint.Add(o); return o; }

        // Builds the arena under `root`. density: scatter density (quality tier). top/fog: the sky's
        // zenith and horizon (Palette.Scene, after the stop's mood). interactive: a boss stage or the Titan
        // (ArenaReactor). set: the campaign stop (Core.StoryScenes) whose set-pieces stand here; night: Hard
        // mode, the same stops by night with lanterns lit. skyHorizon/skyTop: the sky's own colours under the real sky
        // (Core/SkyColors, per time of day) for the painted sky, the ridges' haze and the dome; default: fog and top.
        // stars: how much of the star field shows (SkyColors.Stars; 0 by day and on Low).
        public static void Build(Transform root, int chapter, bool titan, float density, Color fog, Color top = default, bool interactive = false, Light sun = null,
                                 StageSet set = null, bool night = false, SceneLayout layout = null, Color skyHorizon = default, Color skyTop = default, float stars = 0f)
        {
            long t0 = PerfLog.Now; double msPaint = 0, msItems = 0; uint paintSum = 0;
            var th = ThemeOf(chapter, titan);
            if (titan) layout = null;   // the Titan keeps its caldera build (Caldera, the scatter loop below)
            float tint = layout?.Light.WorldTint ?? 1f;
            var rng = new System.Random(titan ? 1337 : 101 + chapter * 7);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            if (top == default) top = Color.Lerp(fog, Color.black, 0.6f);
            bool bandSky = skyHorizon != default;
            if (!bandSky) { skyHorizon = fog; skyTop = top; }
            if (skyTop == default) skyTop = top;
            // the ridges' haze leans to the sky's horizon, so they sit in the same air as the sky behind them
            Color ridgeFog = bandSky ? Color.Lerp(fog, skyHorizon, 0.6f) : fog;
            Color skySun = bandSky ? Color.Lerp(skyHorizon, Color.white, 0.45f) : Color.Lerp(fog, Color.white, 0.45f);
            Color sunTint = Color.Lerp(fog, Color.white, 0.45f);
            bool kit = SceneryKit.Ready;
            float waterZ = th.Water != null || titan ? 10f : -1f;

            // Under the real sun (SceneLight.Real) the painted sky has no fixed sun-side glow: the disc's halo is the glow.
            bool realSun = layout != null && layout.Light.Real;
            int tier = Quality.I != null ? Quality.I.Tier : 2;
            string key = $"{th.Name}/{chapter}/{layout?.Stage ?? -1}/{titan}/{kit}/{realSun}/{tier}/{FloorOff}/{ColorUtility.ToHtmlStringRGB(fog)}{ColorUtility.ToHtmlStringRGB(top)}/{ColorUtility.ToHtmlStringRGB(skyHorizon)}{ColorUtility.ToHtmlStringRGB(skyTop)}/{stars:0.00}"; // per stage: the road and the mood // the mood changes sky and ridges
            bool painted = key != _paintKey;
            if (key != _paintKey)
            {
                if (_paint.Count > 0) PaintVersion++;
                foreach (var o in _paint) if (o != null) Object.Destroy(o);
                _paint.Clear(); _paintKey = key; _landmarkMats.Clear(); _burning.Clear();
                SceneryPaint.Sum = 0;   // the threaded paint's checksum (SceneryPaint.Each, Fold)
                uint seed = (uint)(titan ? 1337 : 101 + chapter * 7);
                var horizon = Color.Lerp(D(th.Hill, AG), fog * 0.6f, 0.5f);
                float[] path = null;
                if (layout != null) { path = new float[layout.Path.Count * 2]; for (int i = 0; i < layout.Path.Count; i++) { path[i * 2] = layout.Path[i].x; path[i * 2 + 1] = layout.Path[i].z; } }
                // leaf litter, ash or shingle blotches in the biome's colour, seeded per stage
                Color spots = th.Leaves != null ? D(th.Leaves[th.Leaves.Length - 1], AG) : D(th.Rock, AG); spots.a = layout != null ? 0.35f : 0f;
                Color32[] fieldPx = null;
                var groundTex = Keep(SceneryPaint.Ground(D(th.Grass, AG), D(th.Grass2, AG), D(th.Worn, AG * 0.9f), D(th.Rock, 0.5f), layout != null ? layout.Seed % 97u : (uint)(chapter % 7), th.Ruins, D(th.Worn, 0.25f), waterZ, horizon,
                                                         path: path, world: tint, lane: layout?.Light.LaneTint ?? 1f, lift: layout?.Light.LaneLift ?? 1f, spots: spots, forge: th.Forge,
                                                         pixels: p => fieldPx = p, bare: th.Forge && !titan && !FloorOff, rich: th.Backdrop != null && !th.Forge));
                // The arena floor's sharp patch under the battle (every arena but the Titan's caldera): 512 px over about 17 m (3.5 cm
                // a texel; the field is 35 cm; 256 px on Low) of brightness-neutral detail over the field's own texels, read through
                // the field mesh's own uv mapping (FieldSampler), inside a ragged outline (Core/ArenaFloor). The forge's stones end in
                // broken stones and rubble inside it (review A1).
                _arenaFloorMat = null; _floorMesh = null; _clutterMesh = null;
                FloorTiming = "no floor";
                if (!titan && !FloorOff)
                {
                    uint fseed = layout != null ? layout.Seed : (uint)(101 + chapter * 7);
                    float half = (float)ArenaFloor.Half(th.Forge), dry = th.Forge ? 0f : th.Water != null ? 0.15f : th.Leaves != null ? 0.4f : 1f;
                    long tf = PerfLog.Now;
                    var field = FieldSampler(fieldPx, 256, layout != null && layout.Relief > 0);
                    var floorTex = Keep(SceneryPaint.Floor(field, D(th.Grass2, AG), D(th.Worn, AG * 0.9f), D(th.Rock, 0.5f), spots, ArenaFloor.Px[tier], half, fseed,
                                                           forge: th.Forge, dry: dry, lift: layout?.Light.LaneLift ?? 1f, night: layout?.Light.Night ?? false));
                    _arenaFloorMat = Keep(new Material(Materials.Lit(Color.white, 0, 0.08f)) { name = "ArenaFloorPaint", mainTexture = floorTex });
                    SurfaceKit.Ground(_arenaFloorMat, th, tier);
                    // drawn before the field (Geometry-1): the field's pixels under the floor fail the depth test instead of being
                    // shaded twice. SBFRAMECOST arena-floor was x1.17-1.21 in every proof (fill cost, not noise; L451).
                    _arenaFloorMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry - 1;
                    if (_arenaFloorMat.HasProperty("_BaseMap")) _arenaFloorMat.SetTexture("_BaseMap", floorTex);
                    _floorMesh = Keep(FloorMesh(th.Forge, fseed, tier, half));
                    if (kit) _clutterMesh = Keep(ClutterMesh(ArenaFloor.Clutter(th, tier, fseed, waterZ)));
                    FloorTiming = $"floor {ArenaFloor.Px[tier]}px {PerfLog.Ms(tf):0} ms";
                }
                _groundMat = Keep(new Material(Materials.Lit(Color.white, 0, 0.08f)) { name = "GroundPaint", mainTexture = groundTex });
                if (_groundMat.HasProperty("_BaseMap")) _groundMat.SetTexture("_BaseMap", groundTex);
                // close-up surfaces on Medium and up (Core/Surfaces); the clutter's twin of the field's paint also cuts out the meadow's grass
                _clutterMat = _groundMat; _meadow = null;
                if (SurfaceKit.Ground(_groundMat, th, tier) && layout != null)
                {
                    _clutterMat = Keep(SurfaceKit.Leafy(_groundMat, th, false));
                    _meadow = Foliage.MeadowMesh(Surfaces.Meadow(th, tier, layout.Seed, waterZ, layout.Path), (x, z) => (float)layout.Height(x, z));
                }
                // sky and three ridge layers: painted strips around the arena, pre-hazed and unlit. The nearest
                // ridge card stands at z 28 (x +-30), inside the ground the high menu/gallery and battle cameras see at the
                // top of the frame (they look down ~30 degrees and never see the true horizon), so the field
                // always ends in painted hills; low Titan cameras see the farther ranges and the sky above.
                _arcs = new[] { Keep(SceneryPaint.Backdrop((float)SkyColors.ArcHalfW, (float)SkyColors.ArcZ, (float)SkyColors.ArcBackZ, (float)SkyColors.ArcY0, (float)SkyColors.ArcHeight, (float)SkyColors.ArcVTop, (float)SkyColors.ArcFadeTop)), Keep(SceneryPaint.Backdrop(42, 38, -28, -1.5f, 15)),
                                Keep(SceneryPaint.Backdrop(36, 33, -26, -1.5f, 10)), Keep(SceneryPaint.Backdrop(30, 28, -24, -1.5f, 7)) };
                // water: painted, low gloss (a glossy plane mirrored Unity's default blue sky and a hard sun streak);
                // lava: dark crust with glowing veins, the glow building only far out
                if (titan)
                {
                    var (crust, veins) = SceneryPaint.Lava(seed);
                    _waterMat = Keep(new Material(Materials.Glow(Color.white, Color.white, 1f)) { name = "LavaCrust", mainTexture = Keep(crust) });
                    if (_waterMat.HasProperty("_BaseMap")) _waterMat.SetTexture("_BaseMap", crust);
                    if (_waterMat.HasProperty("_BaseColor")) _waterMat.SetColor("_BaseColor", Color.white);
                    if (_waterMat.HasProperty("_EmissionMap")) { _waterMat.EnableKeyword("_EMISSION"); _waterMat.SetTexture("_EmissionMap", Keep(veins)); _waterMat.SetColor("_EmissionColor", Color.white * 1.1f); }
                    if (_waterMat.HasProperty("_Smoothness")) _waterMat.SetFloat("_Smoothness", 0.15f);
                }
                else if (th.Water != null)
                {
                    // Medium and up: living water (Client/WaterKit) with its own moving foam, so none is painted on
                    Color foam = D("#e8f0f0", layout != null && layout.Light.Night ? 0.42f : 0.7f), shoal = Color.Lerp(D(th.Water, 1.25f), D(th.Worn, 0.6f), 0.25f);
                    bool alive = WaterKit.Available(tier);
                    var wt = Keep(SceneryPaint.Water(D(th.Water, 0.75f), shoal, alive ? shoal : foam, D(th.Worn, AG * 0.6f), fog, seed));
                    _waterMat = Keep(new Material(Materials.Lit(Color.white, 0, 0.25f)) { name = "WaterPaint", mainTexture = wt });
                    if (_waterMat.HasProperty("_BaseMap")) _waterMat.SetTexture("_BaseMap", wt);
                    if (alive) WaterKit.Dress(_waterMat, foam, skyTop, skyHorizon);
                }
                _backMats = BackdropKit.Build(th, skyTop, skyHorizon, ridgeFog); _baked = _backMats != null;
                if (_baked) for (int i = 0; i < 4; i++) { Keep(_backMats[i]); if (i > 0) _arcs[i] = Keep(BackdropKit.Ring(i - 1, th.BackTall)); }
                else _backMats = new Material[4];
                for (int i = 0; i < 4 && _backMats[i] == null; i++)
                {
                    var tex = Keep(i == 0 ? SceneryPaint.Sky(skyTop, skyHorizon, skySun, seed, th.Clouds, th.Storm, realSun ? 0f : 0.55f) : SceneryPaint.Ridge(i - 1, th.Style, Palette.Hex(th.Sil), ridgeFog, skySun, seed));
                    var m = _backMats[i] = Keep(Materials.Unlit(Color.white)); m.mainTexture = tex;
                    m.renderQueue = i == 0 ? SkyDisc.Queue - 2 : 2996 + i; // far to near, before the effects; the stars (2995) and the sun or moon disc (SkyDisc, 2996) between the sky and the ridges
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                }
                // The sky dome (L061): drawn first of the backdrop (queue 2993), unlit and without depth write; whatever is
                // nearer (ground, ridges, the painted sky) covers it. Its colours are the painted sky's, converted for vertex
                // colours (L062), so the two agree where the sky's feathered top ends.
                _dome = Keep(SceneryPaint.Dome(skyHorizon, skyTop));
                _domeMat = Keep(Materials.Unlit(Color.white)); _domeMat.renderQueue = SkyDisc.Queue - 3;
                // The night's stars (none by day, on Low or with no real sky): after the painted sky, before the moon. Fewer
                // where the stage is cloudy.
                _stars = null; _starMat = null;
                float starK = stars * (1f - 0.5f * th.Clouds);
                if (starK > 0.01f && SkyColors.StarCount(tier) > 0)
                {
                    _stars = Keep(SceneryPaint.Stars(SkyColors.StarCount(tier), starK, new Color(0.92f, 0.95f, 1f)));
                    _starMat = Keep(Materials.Unlit(Color.white)); _starMat.renderQueue = SkyDisc.Queue - 1;
                }
                if (kit)
                {
                    _rampPx = SceneryPaint.RampPixels(Rows(th, tint), Palette.Hex(th.Sil), sunTint);
                    var ramp = Keep(SceneryPaint.Ramp(Rows(th, tint), Palette.Hex(th.Sil), sunTint));
                    _ramp = Keep(new Material(Materials.Lit(Color.white, 0, 0.12f)) { name = "SceneryRamp", mainTexture = ramp });
                    if (_ramp.HasProperty("_BaseMap")) _ramp.SetTexture("_BaseMap", ramp);
                    SurfaceKit.ClearLeaves();
                    if (SurfaceKit.Props(_ramp, tier)) SurfaceKit.AddLeaf(_ramp, Keep(SurfaceKit.Leafy(_ramp, th, true)));
                    // Landmarks on the horizon: the same painting pushed toward the ridges' shadow colour and darkened,
                    // so after the fog they still read as a silhouette instead of washing out (owner check, build 133).
                    var sil = Palette.Hex(th.Sil); var rows = Rows(th, tint);
                    for (int i = 0; i < rows.Length; i++) { var c = Color.Lerp(rows[i], sil, 0.55f) * 0.7f; c.a = 1; rows[i] = c; }
                    _farRampPx = SceneryPaint.RampPixels(rows, sil, Color.Lerp(sil, sunTint, 0.3f));
                    var farRamp = Keep(SceneryPaint.Ramp(rows, sil, Color.Lerp(sil, sunTint, 0.3f)));
                    _farRamp = Keep(new Material(Materials.Lit(Color.white, 0, 0.05f)) { name = "SceneryFarRamp", mainTexture = farRamp });
                    if (_farRamp.HasProperty("_BaseMap")) _farRamp.SetTexture("_BaseMap", farRamp);
                    if (SurfaceKit.Available(tier)) SurfaceKit.AddLeaf(_farRamp, Keep(SurfaceKit.Leafy(_farRamp, th, false, 1f)));
                }
                var mote = Palette.Hex(th.MoteColor);
                // The glass desert's crystals are glass, not lamps: a pale lilac body with a faint glow, so their facets read.
                // Other crystal lands (gold ruins, amethyst badlands, burning ruins) the same way: a lit body in the mote colour
                // with a soft glow. At 1.2 the bloom burned them to flat white cut-outs (real screenshots, build 182).
                _glow = th.Name == "glass desert" ? CrystalMat(Palette.Hex("#b4a6d6") * 0.6f, Palette.Hex("#d6c8ff"), 0.14f)
                      // stages D/F (owner: "unshaded crystals"): under the brighter battle key the 0.7 body burned to a flat
                      // blob through the bloom. A darker, glossier body with a faint inner glow keeps each facet's own shade.
                      : th.Crystals && !th.Mushrooms ? CrystalMat(mote)
                      : Materials.Glow(mote * 0.4f, mote, th.Mushrooms ? 0.9f : 1.2f);
                // Mushroom caps (glow marsh, black fens): a lit cap in the mote colour with a soft glow, so it keeps its shading. On _glow
                // (0.9) the bloom washed them to flat cream discs with no shape (VFX report on the Sunken Cathedral, run 47582641000
                // 96-life-cathedral; main's scene-09-3 too), as it once did the crystals.
                _cap = Materials.Glow(mote * 0.55f, mote, 0.3f);
                _fire = Materials.Glow(Palette.Hex("#3a1a08"), Palette.Hex("#ffb050"), 1.8f);
                // Brazier embers (art review M3: the old coals were a flat overexposed disc, a lamp shade): a dim warm
                // glow kept under the bloom threshold (0.88); the light and the small flame come from ArenaReactor.
                _ember = Materials.Glow(Palette.Hex("#2a1206"), Palette.Hex("#ff7a2e"), 0.8f);
            }

            msPaint = PerfLog.Ms(t0); if (painted) paintSum = SceneryPaint.Sum;
            // ---- sky and distant ridges ----
            Backdrop(root, "SkyDome", _dome, _baked ? _backMats[0] : _domeMat);   // the baked sky is the whole dome: no painted arc before it
            if (_stars != null) Backdrop(root, "SkyStars", _stars, _starMat);
            for (int i = _baked ? 1 : 0; i < 4; i++) Backdrop(root, i == 0 ? "Sky" : "SkyRidge" + (i - 1), _arcs[i], _backMats[i]);

            // ---- ground: the painted 90 m field and a plain far field under the ridges ----
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(ground.GetComponent<Collider>());
            ground.name = "Ground"; ground.transform.SetParent(root, false);
            ground.transform.localScale = new Vector3(9, 1, 9);
            if (layout != null && layout.Relief > 0) Terrain(ground, layout);
            ground.GetComponent<Renderer>().sharedMaterial = _groundMat;
            ground.GetComponent<Renderer>().receiveShadows = true;
            var far = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Object.Destroy(far.GetComponent<Collider>());
            far.name = "GroundFar"; far.transform.SetParent(root, false);
            far.transform.localPosition = new Vector3(0, -0.03f, 0); far.transform.localScale = new Vector3(30, 1, 30);
            far.GetComponent<Renderer>().sharedMaterial = Materials.Lit(Color.Lerp(D(th.Grass, AG), fog, 0.3f), 0, 0.05f);
            far.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (_arenaFloorMat != null && _floorMesh != null)
            {
                // The floor is a second submesh of the field's own renderer (review A2 round 4, L432): one renderer, so it gets
                // exactly the field's lights (URP picks each renderer's point and spot lights itself: the separate patch lost the
                // ring moonlight and the brazier glow the field around it caught at night), probes, shadows, batching and the
                // battle's floor lift. The field is flat under the whole floor and one terrain cell round it (SceneGen.TerrainHeight,
                // ArenaFloor.FlatMask); the floor sits ArenaFloor.Lift above it.
                // One renderer for field, floor and (off the forge) clutter: submeshes 0, 1, 2, so all three get the field's light
                // list, probe, layer and lift by construction (L432; a separate clutter renderer got its own point lights, L439).
                // The clutter takes the field's material and the field texture's colour at each bit (L434), normals mostly up (L437).
                // Shadows: the combined renderer casts none (the clutter's tufts shaded the floor's rim, L438); a shadow-only
                // twin of the plain field mesh, also named "Ground", casts exactly the field's own shadows as before.
                var gmf = ground.GetComponent<MeshFilter>(); var fieldMesh = gmf.sharedMesh;
                bool clutterIn = !th.Forge && _clutterMesh != null && _clutterMesh.vertexCount > 0;   // none on Low (ArenaFloor.ClutterCount): no shadow twin there, the field casts as before
                var cm = clutterIn ? ClutterOnField(_clutterMesh, FieldUv(layout != null && layout.Relief > 0), _meadow) : null;
                var both = FieldWithFloor(fieldMesh, _floorMesh, cm, ground.transform.localScale);
                if (cm != null) Object.Destroy(cm);
                gmf.sharedMesh = both; ground.AddComponent<SceneryMeshOwner>().Mesh = both;
                var gr = ground.GetComponent<Renderer>();
                gr.sharedMaterials = clutterIn ? new[] { _groundMat, _arenaFloorMat, _clutterMat } : new[] { _groundMat, _arenaFloorMat };
                if (clutterIn)
                {
                    gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var shadow = new GameObject("Ground"); shadow.transform.SetParent(root, false);
                    shadow.transform.localPosition = ground.transform.localPosition; shadow.transform.localScale = ground.transform.localScale;
                    shadow.AddComponent<MeshFilter>().sharedMesh = fieldMesh;
                    var sr = shadow.AddComponent<MeshRenderer>(); sr.sharedMaterial = _groundMat; sr.receiveShadows = false;
                    sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                }
                if (th.Forge && _clutterMesh != null && _ramp != null)
                {
                    var cl = new GameObject("FloorClutter"); cl.transform.SetParent(root, false);
                    cl.AddComponent<MeshFilter>().sharedMesh = _clutterMesh;
                    var cr = cl.AddComponent<MeshRenderer>(); cr.sharedMaterial = _ramp; cr.receiveShadows = true;
                    cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // ---- water / lava beyond the far side ----
            if (waterZ > 0)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Plane);
                Object.Destroy(w.GetComponent<Collider>());
                w.name = titan ? "Lava" : "Water"; w.transform.SetParent(root, false);
                // stays above the ground through its whole bob (SceneryWave); 90 x 16 m from the shore line at z 10
                w.transform.localPosition = new Vector3(0, titan ? 0.04f : 0.06f, waterZ + 8f);
                w.transform.localScale = new Vector3(9, 1, 1.6f);
                w.GetComponent<Renderer>().sharedMaterial = _waterMat;
                if (!titan) { var sm = ShoreMesh((uint)(101 + chapter * 7)); w.GetComponent<MeshFilter>().sharedMesh = sm; w.AddComponent<SceneryMeshOwner>().Mesh = sm; }
                w.GetComponent<Renderer>().receiveShadows = false; // tree shadows popping with the quality tier's shadow distance
                if (!titan && WaterKit.Is(_waterMat)) { WaterKit.Light(_waterMat, layout?.Light, skyHorizon); w.AddComponent<SceneryWave>().Still = true; }   // the shader moves it
                else w.AddComponent<SceneryWave>().Lava = titan;
                if (!titan) Sound.RegisterWater(root, new Vector3(0, 0, waterZ), 45f);   // the shoreline laps where the camera is nearest (Sound.Scene.cs)
            }
            if (titan) Caldera(root, th);

            ArenaReactor react = null;
            if (interactive)
            {
                react = root.gameObject.AddComponent<ArenaReactor>();
                react.Kind = HazardOf(th.Vent); react.Storm = th.Storm; react.NoCracks = titan; // the Titan's own moves crack the ground (SkillFx)
                react.Tint = Palette.Hex(th.MoteColor); react.Ramp = _ramp; react.Sun = sun;
                react.Tier = Quality.I != null ? Quality.I.Tier : 2;
            }

            long tItems = PerfLog.Now; double msBefore = PerfLog.Ms(t0) - msPaint;
            if (!kit) ScatterSimple(root, th, titan, density, R);
            else if (layout != null)
            {
                // ---- the generated scene (Core/SceneGen): every placement already checked against every camera ----
                SceneryKit.EnsurePack(GameData.ActOf(chapter) == 1 ? "story_act1" : "story_act2");
                _layout = layout;
                foreach (var it in layout.Items) PlaceItem(root, it, react);
                _layout = null;
                if (react != null)
                {
                    react.Vents.Add(new Vector3(-6.8f, 0, 8f)); react.Vents.Add(new Vector3(6.8f, 0, 8f));
                    react.Vents.Add(new Vector3(R(-2f, 2f), 0, waterZ > 0 ? waterZ + 0.8f : 11.5f));
                }
            }
            else
            {
                // ---- scatter (kept off the arena ellipse and the camera side) ----
                var pieces = set?.Pieces ?? new Piece[0];
                bool UnderPiece(float x, float z) { foreach (var pc in pieces) if ((x - pc.X) * (x - pc.X) + (z - pc.Z) * (z - pc.Z) < (pc.R + 0.6f) * (pc.R + 0.6f)) return true; return false; }
                bool Clear(float x, float z) => Mathf.Pow(x / 6.2f, 2) + Mathf.Pow((z - 0.6f) / 5.6f, 2) < 1 || z < -7 || (waterZ > 0 && z > waterZ - 0.6f) || UnderPiece(x, z)
                    || (titan && (InCalderaWall(x, z) || OnLavaVein(x, z)));
                var table = Picks(th);
                float total = 0; foreach (var p in table) total += p.w;
                int n = Mathf.RoundToInt(70 * density);
                for (int i = 0; i < n; i++)
                {
                    float a = R(0, Mathf.PI * 2), r = R(6.5f, 20.5f), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r * 0.9f + 4f; // inside the near ridge
                    if (Clear(x, z)) continue;
                    float pick = R(0, total); var e = table[0];
                    foreach (var p in table) { if (pick < p.w) { e = p; break; } pick -= p.w; }
                    var names = SceneryKit.Variants(e.prefix);
                    if (names.Count == 0) continue;
                    var name = names[(int)R(0, names.Count - 0.01f)];
                    var go = Place(root, name, new Vector3(x, 0, z), R(e.lo, e.hi), R(0, 360));
                    if (react != null && e.sway && go != null) { go.AddComponent<SceneryMoves>(); react.Sway.Add(go.transform); }
                    if (name == "banner_pole") Banner(root, go, react);
                    if (name == "brazier" && react != null && go != null) { go.AddComponent<SceneryMoves>(); react.Braziers.Add(go.transform); }
                }
                // grass tufts near the arena edge (they read as texture)
                for (int i = 0; i < Mathf.RoundToInt(40 * density); i++)
                {
                    float a = R(0, Mathf.PI * 2), k = R(1.05f, 1.5f); float x = Mathf.Sin(a) * 6.2f * k, z = 0.6f + Mathf.Cos(a) * 5.6f * k;
                    if (z < -6.5f) continue;
                    Place(root, "tuft" + (int)R(0, 2.99f), new Vector3(x, 0, z), R(0.5f, 0.8f), R(0, 360));
                }
                // ---- the campaign stop: its set-pieces, the landmark ahead or the lair ----
                if (set != null) Stop(root, set, chapter, react);
                // ---- Hard mode by night: lanterns lit along the flanks ----
                if (night && !titan)
                    foreach (var (lx, lz) in new[] { (-7.6f, 3f), (7.6f, 3f), (-8.4f, 9.5f), (8.4f, 9.5f) })
                        if (!UnderPiece(lx, lz)) Place(root, "lantern", new Vector3(lx, 0, lz), 1.05f, 0);
                // ---- boss stages: braziers flanking the foes, war banners behind them, vents beyond ----
                if (react != null)
                {
                    float back = titan ? 9f : 7.8f, bx = titan ? 4.8f : 4.0f;
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var b = Place(root, "brazier", new Vector3(sx * 6.7f, 0, 4.4f), 1.1f, R(0, 360));
                        if (b != null) { b.AddComponent<SceneryMoves>(); react.Braziers.Add(b.transform); }
                        Banner(root, Place(root, "banner_pole", new Vector3(sx * bx, 0, back), 1.15f, 0), react);
                    }
                    react.Vents.Add(new Vector3(-6.8f, 0, 8f)); react.Vents.Add(new Vector3(6.8f, 0, 8f));
                    react.Vents.Add(new Vector3(R(-2f, 2f), 0, waterZ > 0 ? waterZ + 0.8f : 11.5f));
                }
            }

            msItems = PerfLog.Ms(tItems);
            // ---- drifting motes ----
            Motes(root, th, density);
            // Step 149: where an arena build spends its time (Arena logs it in its SBPERF arena line). The first real build
            // (run 46560525079) put 440-560 ms of the CI runner's arena build in Scenery.Build itself, static batch ~1 ms.
            LastTiming = $"paint {msPaint:0}{(painted ? $" sum {paintSum:x8}" + " (" + FloorTiming + ")" : " (kept)")}, ground+backdrop {msBefore:0}, pieces {msItems:0}, motes {PerfLog.Ms(t0) - msPaint - msBefore - msItems:0}";
        }
        public static string LastTiming = "", FloorTiming = "no floor";

        // ---------- the Titan's caldera (SCENERY.md section 4, art review H3) ----------
        // A crater ridge: a ring of basalt wall behind and beside the arena, open toward the camera side, with a
        // thin line of glowing lava at its foot; and two lava-vein strips (the lava lake's crust-and-vein
        // painting) running in from the flanks to the lake, so the floor isn't a flat slab from the low views.
        // The wall is built in short chunks so the occluder pass can hide a chunk that blocks a camera.
        public static readonly Vector3 CalderaCentre = new Vector3(0, 0, 6f);
        public const float CalderaFoot = 17f, CalderaCrest = 19.5f, CalderaOuter = 22f, CalderaFrom = -15f, CalderaTo = 195f;
        static bool InCalderaWall(float x, float z)
        {
            float dx = x - CalderaCentre.x, dz = z - CalderaCentre.z, r = Mathf.Sqrt(dx * dx + dz * dz);
            float a = Mathf.Atan2(dz, dx) * Mathf.Rad2Deg; if (a < -90f) a += 360f;
            return r > CalderaFoot - 0.8f && a > CalderaFrom - 4f && a < CalderaTo + 4f;
        }
        static readonly (float x, float z, float yaw)[] LavaVeins = { (-9.6f, 3.2f, -14f), (9.6f, 3.2f, 14f) };
        const float VeinLen = 15f, VeinWide = 2.2f;
        static bool OnLavaVein(float x, float z)
        {
            foreach (var (vx, vz, yaw) in LavaVeins)
            {
                float c = Mathf.Cos(yaw * Mathf.Deg2Rad), sn = Mathf.Sin(yaw * Mathf.Deg2Rad);
                float lx = (x - vx) * c - (z - vz) * sn, lz = (x - vx) * sn + (z - vz) * c;   // across, along
                if (Mathf.Abs(lx) < VeinWide * 0.5f + 0.5f && Mathf.Abs(lz) < VeinLen * 0.5f) return true;
            }
            return false;
        }
        static void Caldera(Transform root, Biome th)
        {
            var parent = new GameObject("Caldera").transform; parent.SetParent(root, false);
            // Lava veins: the lake's material on long narrow planes (u along the vein), just above the ground.
            foreach (var (vx, vz, yaw) in LavaVeins)
            {
                var v = GameObject.CreatePrimitive(PrimitiveType.Plane);
                Object.Destroy(v.GetComponent<Collider>());
                v.name = "LavaVein"; v.transform.SetParent(parent, false);
                v.transform.localPosition = new Vector3(vx, 0.035f, vz);
                v.transform.localRotation = Quaternion.Euler(0, yaw + 90f, 0);
                v.transform.localScale = new Vector3(VeinLen / 10f, 1, VeinWide / 10f);
                var r = v.GetComponent<Renderer>(); r.sharedMaterial = _waterMat; r.receiveShadows = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Crater ridge: 14 chunks, each a strip of quads across the wall's profile (foot, shoulder, crest, back).
            var rng = new System.Random(4242);
            var rock = Materials.Lit(Color.Lerp(D(th.Rock, 0.9f), Palette.Hex(th.Sil), 0.35f), 0, 0.1f);
            var glow = Materials.Glow(Palette.Hex("#3a1206"), Palette.Hex("#ff6a1a"), 1.2f);
            const int chunks = 14, per = 5;
            int n = chunks * per;
            var crest = new float[n + 1];
            for (int i = 0; i <= n; i++) crest[i] = 4.2f + 1.6f * (float)rng.NextDouble() + 1.2f * Mathf.Sin(i * 0.37f);
            for (int c = 0; c < chunks; c++)
            {
                var verts = new List<Vector3>(); var tris = new List<int>(); var foot = new List<Vector3>(); var footTris = new List<int>();
                for (int j = 0; j <= per; j++)
                {
                    int i = c * per + j;
                    float a = Mathf.Lerp(CalderaFrom, CalderaTo, i / (float)n) * Mathf.Deg2Rad, h = crest[i];
                    var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float jit = ((i * 7919) % 13) / 13f - 0.5f;   // the same for both chunks sharing this edge
                    verts.Add(CalderaCentre + d * CalderaFoot + Vector3.down * 0.15f);
                    verts.Add(CalderaCentre + d * (CalderaFoot + 1.1f + jit * 0.4f) + Vector3.up * h * 0.62f);
                    verts.Add(CalderaCentre + d * (CalderaCrest + jit * 0.5f) + Vector3.up * h);
                    verts.Add(CalderaCentre + d * CalderaOuter + Vector3.up * h * 0.45f);
                    foot.Add(CalderaCentre + d * (CalderaFoot - 0.7f) + Vector3.up * 0.04f);
                    foot.Add(CalderaCentre + d * (CalderaFoot + 0.15f) + Vector3.up * 0.04f);
                    if (j == 0) continue;
                    int b0 = (j - 1) * 4, b1 = j * 4;
                    for (int k = 0; k < 3; k++) { tris.AddRange(new[] { b0 + k, b0 + k + 1, b1 + k }); tris.AddRange(new[] { b1 + k, b0 + k + 1, b1 + k + 1 }); }
                    int f0 = (j - 1) * 2, f1 = j * 2;
                    footTris.AddRange(new[] { f0, f0 + 1, f1, f1, f0 + 1, f1 + 1 });
                }
                Strip(parent, "CalderaRidge" + c, verts, tris, rock, true);
                Strip(parent, "LavaFoot" + c, foot, footTris, glow, false);
            }
        }
        static readonly Dictionary<string, Mesh> _calderaMeshes = new Dictionary<string, Mesh>(); // built once (fixed seed)
        static void Strip(Transform parent, string name, List<Vector3> verts, List<int> tris, Material m, bool shadows)
        {
            if (!_calderaMeshes.TryGetValue(name, out var mesh) || mesh == null) _calderaMeshes[name] = mesh = BuildStrip(name, verts, tris);
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = shadows;
        }
        static Mesh BuildStrip(string name, List<Vector3> verts, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            // Every face of the wall's profile (and the flat foot glow) looks upward: wind each triangle so its
            // normal has a positive y (Unity's front face is clockwise seen from the normal's side).
            var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                var p0 = verts[t[i]]; var nrm = Vector3.Cross(verts[t[i + 1]] - p0, verts[t[i + 2]] - p0);
                if (nrm.y < 0) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            }
            mesh.triangles = t; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static readonly HashSet<Material> _burning = new HashSet<Material>();   // painted landmarks on fire: the night lights count them as fires
        public static Material EmberMaterial => _ember;
        public static bool Burns(Material m) => m != null && (m == _fire || m == _ember || _burning.Contains(m));

        // One generated placement: the near or far ramp, the stop's glow, an image-to-3D landmark's own painted texture,
        // and the boss-stage behaviours (sway, flare, toll, spin ...) handed to the reactor.
        static void PlaceItem(Transform root, Placement it, ArenaReactor react)
        {
            bool far = it.Far || it.Layer == Layer.Skyline;
            var pc = new Piece { Mesh = it.Mesh, Glow = it.Glow, Fx = it.Fx, FxY = it.FxY, Scale = it.Scale };
            var glow = GlowFor(pc);
            bool pulses = react != null && (it.Fx == LairFx.Chime || it.Fx == LairFx.Drip || it.Fx == LairFx.Pulse || it.Fx == LairFx.Beam || it.Fx == LairFx.Snuff);
            if (pulses) glow = Keep(new Material(glow));
            var lm = SceneryKit.Landmark(it.Mesh);
            GameObject go;
            if (lm != null)
            {
                string mk = it.Mesh + (far ? "/far" : "");
                if (!_landmarkMats.TryGetValue(mk, out var mat) || mat == null)
                {
                    var gc = Palette.Hex(StoryScenes.GlowHex(it.Glow) ?? "#ffd890");
                    var tex = Keep(SceneryPaint.LandmarkTexture(lm.Shade, lm.Row, lm.W, lm.H, far ? _farRampPx : _rampPx, gc, out var mask));
                    if (mask != null)
                    {
                        // glowing texels: a glow material with the mask as its emission map (the reactor's pulse drives its colour)
                        Keep(mask);
                        mat = Keep(new Material(Materials.Glow(Color.white, gc, far ? 0.6f : 1.1f)) { name = "Landmark_" + it.Mesh, mainTexture = tex });
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                        if (mat.HasProperty("_EmissionMap")) { mat.EnableKeyword("_EMISSION"); mat.SetTexture("_EmissionMap", mask); }
                        if (lm.Crafted && mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", far ? 0.05f : 0.12f);
                        if (lm.Crafted && !far && mat.HasProperty("_EmissionColor")) SurfaceKit.GlowingProps(mat, mask, mat.GetColor("_EmissionColor"), Quality.I != null ? Quality.I.Tier : 2);
                        if (it.Glow == "fire") _burning.Add(mat);
                    }
                    else mat = Keep(new Material(Materials.Lit(Color.white, 0, far ? 0.05f : 0.12f)) { name = "Landmark_" + it.Mesh, mainTexture = tex });
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mask == null && !far) SurfaceKit.Props(mat, Quality.I != null ? Quality.I.Tier : 2);
                    _landmarkMats[mk] = mat;
                }
                go = SceneryKit.PlaceMesh(root, lm.Mesh, it.Mesh, new Vector3(it.X, it.Y, it.Z), it.Scale, it.Yaw, mat);
                if (pulses && mat.HasProperty("_EmissionMap") && mat.GetTexture("_EmissionMap") != null) { mat = Keep(new Material(mat)); go.GetComponent<MeshRenderer>().sharedMaterial = mat; glow = mat; }
            }
            else go = SceneryKit.Place(root, it.Mesh, new Vector3(it.X, it.Y, it.Z), it.Scale, it.Yaw, far ? _farRamp : _ramp, glow);
            if (go == null) { Debug.LogWarning("[scenery] mesh missing: " + it.Mesh); return; }
            bool story = it.Layer == Layer.SetPiece || it.Layer == Layer.Landmark || it.Layer == Layer.LandmarkPart;
            if (story) go.name = "Story_" + it.Mesh;
            if (lm == null) GlassBody(go, it.Glow, glow);
            // Low: small, near-ground and far pieces are merged after the night lights have found their sources (MergeLow);
            // a merged piece stands still (no sway, its banner cloth too) and loses its tap flare.
            var merge = SceneGen.MergeGroup(_layout, it);
            if (merge != null) go.AddComponent<SceneryMerge>().Group = merge;
            if (it.Mesh == "banner_pole") Banner(root, go, merge != null ? null : react);
            if (react == null || merge != null) return;
            if (it.Mesh == "brazier") { go.AddComponent<SceneryMoves>(); react.Braziers.Add(go.transform); return; }
            if (it.Fx == LairFx.Sway || (!story && it.Sway)) { go.AddComponent<SceneryMoves>(); react.Sway.Add(go.transform); }
            else if (it.Fx == LairFx.Vent) react.Vents.Add(go.transform.position);
            else if (it.Fx != LairFx.None)
            {
                go.AddComponent<SceneryMoves>();
                react.Lair.Add(new ArenaReactor.LairPart { T = go.transform, Fx = it.Fx, Anchor = go.transform.position + Vector3.up * it.FxY * it.Scale, Glow = pulses ? glow : null });
            }
        }

        static SceneLayout _layout;   // the layout being placed (PlaceItem's merge group)

        // Low phones (Core/SceneGen.MergeGroup, renderer budget 90): every piece marked SceneryMerge is folded into one renderer per
        // group, one submesh per material, so the static batch draws it as before but the frame counts one renderer. The pieces'
        // GameObjects stay (sounds, night-light sources, tap registrations hold their transforms); their renderers go. Called by
        // Arena after NightLights.Build (it reads each source's own bounds) and before the static batch.
        // Builds (or rebuilds) Low's merged groups from their pieces. The pieces stay, drawn by nothing (forceRenderingOff), so
        // the camera's hide passes (Arena.HideBetween) test and hide each piece exactly as on High; a hidden piece (renderer
        // off) is left out of its group, and Arena calls this again after every hide pass (review A2 round 17, L446).
        public static int MergeLow(Transform root)
        {
            foreach (var old in root.GetComponentsInChildren<LowMergeParts>(true)) { old.gameObject.SetActive(false); Object.Destroy(old.gameObject); }
            var groups = new Dictionary<string, List<MeshRenderer>>();
            foreach (var m in root.GetComponentsInChildren<SceneryMerge>())
                foreach (var mr in m.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mr.GetComponentInParent<SceneryMoves>() != null) continue;
                    if (!groups.TryGetValue(m.Group, out var l)) groups[m.Group] = l = new List<MeshRenderer>();
                    l.Add(mr);
                }
            int removed = 0;
            foreach (var kv in groups)
            {
                bool merge = kv.Value.Count >= 2;
                var toLocal = root.worldToLocalMatrix;
                var parts = new List<LowMergeParts.Part>();
                foreach (var mr in kv.Value)
                {
                    mr.forceRenderingOff = merge;
                    if (merge && mr.enabled)   // a piece a camera pass hid (renderer off) stays out of the group (L446)
                        parts.Add(new LowMergeParts.Part { Mesh = mr.GetComponent<MeshFilter>().sharedMesh, Mats = mr.sharedMaterials, Mtx = toLocal * mr.transform.localToWorldMatrix });
                }
                if (!merge) continue;
                removed += kv.Value.Count - 1;
                if (parts.Count == 0) continue;
                var go = LowMergeParts.Build(root, "LowMerge_" + kv.Key, parts);
                go.AddComponent<LowMergeParts>();
            }
            return removed;
        }

        static Mesh FieldWithFloor(Mesh field, Mesh floor, Mesh clutter, Vector3 scale)
        {
            var fv = field.vertices; var fn = field.normals; var fu = field.uv; var ft = field.triangles;
            var pv = floor.vertices; var pn = floor.normals; var pu = floor.uv; var pt = floor.triangles;
            var cv = clutter != null ? clutter.vertices : new Vector3[0]; var cn = clutter != null ? clutter.normals : new Vector3[0];
            var cu = clutter != null ? clutter.uv : new Vector2[0]; var ct = clutter != null ? clutter.triangles : new int[0];
            int nf = fv.Length, np = pv.Length;
            var v = new Vector3[nf + np + cv.Length]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length];
            System.Array.Copy(fv, v, nf); System.Array.Copy(fu, uv, nf);
            if (fn.Length == nf) System.Array.Copy(fn, n, nf); else for (int i = 0; i < nf; i++) n[i] = Vector3.up;
            for (int i = 0; i < np; i++)
            {
                v[nf + i] = new Vector3(pv[i].x / scale.x, pv[i].y + ArenaFloor.Lift, pv[i].z / scale.z);
                n[nf + i] = pn.Length == np ? pn[i] : Vector3.up; uv[nf + i] = pu[i];
            }
            for (int i = 0; i < cv.Length; i++)
            {
                int j = nf + np + i; var w = cn.Length == cv.Length ? cn[i] : Vector3.up;
                v[j] = new Vector3(cv[i].x / scale.x, cv[i].y, cv[i].z / scale.z);
                n[j] = new Vector3(w.x * scale.x, w.y * scale.y, w.z * scale.z).normalized;   // normals use the inverse scale
                uv[j] = cu[i];
            }
            var t1 = new int[pt.Length]; for (int i = 0; i < pt.Length; i++) t1[i] = pt[i] + nf;
            var t2 = new int[ct.Length]; for (int i = 0; i < ct.Length; i++) t2[i] = ct[i] + nf + np;
            var m = new Mesh { name = "FieldWithFloor", indexFormat = v.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.vertices = v; m.normals = n; m.uv = uv; m.subMeshCount = ct.Length > 0 ? 3 : 2;
            var cc = new List<Vector4>(); if (clutter != null) clutter.GetUVs(1, cc);
            if (cc.Count == cv.Length && cc.Count > 0) { var all = new List<Vector4>(v.Length); for (int i = 0; i < nf + np; i++) all.Add(Vector4.zero); all.AddRange(cc); m.SetUVs(1, all); }
            m.SetTriangles(ft, 0); m.SetTriangles(t1, 1); if (ct.Length > 0) m.SetTriangles(t2, 2);
            m.RecalculateBounds();
            return m;
        }
        // The clutter re-coloured as the field (L434): each vertex reads the field texture at its own spot (fieldUv), its normal
        // kept a quarter of the way from straight up (ClutterTilt, L437) so side fires light it as they light the ground.
        public const float ClutterTilt = 0.25f;
        // meadow: the grass outside the fight (Core/Surfaces.Meadow), appended in the same colours with its card data in TEXCOORD1.
        static PropArrays _meadow;
        static Mesh ClutterOnField(Mesh clutter, System.Func<float, float, Vector2> fieldUv, PropArrays meadow = null)
        {
            var cv = clutter.vertices; var cn = clutter.normals;
            var n = new Vector3[cv.Length]; var uv = new Vector2[cv.Length];
            for (int i = 0; i < cv.Length; i++)
            {
                n[i] = Vector3.Lerp(Vector3.up, cn.Length == cv.Length ? cn[i] : Vector3.up, ClutterTilt).normalized;
                uv[i] = fieldUv(cv[i].x, cv[i].z);
            }
            var m = new Mesh { name = "FloorClutterField", indexFormat = clutter.indexFormat };
            var tri = clutter.triangles;
            if (meadow != null)
            {
                int b = cv.Length, k = meadow.Vertices, t = tri.Length;
                System.Array.Resize(ref cv, b + k); System.Array.Resize(ref n, b + k); System.Array.Resize(ref uv, b + k); System.Array.Resize(ref tri, t + meadow.Idx.Length);
                var card = new List<Vector4>(b + k); for (int i = 0; i < b; i++) card.Add(Vector4.zero);
                for (int i = 0; i < k; i++)
                {
                    cv[b + i] = new Vector3(meadow.Pos[i * 3], meadow.Pos[i * 3 + 1], meadow.Pos[i * 3 + 2]); n[b + i] = Vector3.up;
                    uv[b + i] = fieldUv(cv[b + i].x, cv[b + i].z); card.Add(new Vector4(meadow.Card[i * 4], meadow.Card[i * 4 + 1], meadow.Card[i * 4 + 2], meadow.Card[i * 4 + 3]));
                }
                for (int i = 0; i < meadow.Idx.Length; i++) tri[t + i] = b + meadow.Idx[i];
                m.vertices = cv; m.SetUVs(1, card);
            }
            m.vertices = cv; m.normals = n; m.uv = uv; m.triangles = tri;
            m.RecalculateBounds();
            return m;
        }
        static Mesh FloorMesh(bool forge, uint seed, int tier, float half)
        {
            int segs = ArenaFloor.Segments[Mathf.Clamp(tier, 0, 3)], rings = ArenaFloor.Rings;
            var v = new List<Vector3> { new Vector3(0, 0, (float)ArenaFloor.Cz) }; var tris = new List<int>();
            for (int r = 1; r <= rings; r++)
                for (int i = 0; i < segs; i++)
                {
                    double a = i / (double)segs * System.Math.PI * 2, e = ArenaFloor.Edge(a, seed, forge) * r / rings;
                    var (x, z) = ArenaFloor.At(a, e);
                    v.Add(new Vector3((float)x, 0, (float)z));
                }
            for (int i = 0; i < segs; i++) { int j = (i + 1) % segs; tris.AddRange(new[] { 0, 1 + j, 1 + i }); }
            for (int r = 1; r < rings; r++)
            {
                int b0 = 1 + (r - 1) * segs, b1 = 1 + r * segs;
                for (int i = 0; i < segs; i++) { int j = (i + 1) % segs; tris.AddRange(new[] { b0 + i, b0 + j, b1 + i, b1 + i, b0 + j, b1 + j }); }
            }
            var uv = new Vector2[v.Count]; var nrm = new Vector3[v.Count];
            for (int i = 0; i < v.Count; i++) { uv[i] = new Vector2((1 - v[i].x / half) * 0.5f, (1 - v[i].z / half) * 0.5f); nrm[i] = Vector3.up; }
            var m = new Mesh { name = "ArenaFloor" };
            m.SetVertices(v); m.uv = uv; m.normals = nrm; m.SetTriangles(tris, 0);
            WindUp(m);
            m.RecalculateBounds();
            return m;
        }
        // Every triangle faces up (Unity's front face is clockwise seen from its normal's side).
        static void WindUp(Mesh m)
        {
            var t = m.triangles; var v = m.vertices;
            for (int i = 0; i < t.Length; i += 3)
                if (Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y < 0) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; }
            m.triangles = t;
        }

        // The floor's clutter (Core/ArenaFloor.Clutter) as one mesh (Scenery: the field's submesh 2, drawn with the field's material and
        // the field texture's colour at each bit, L434; the ramp uv written here is replaced there).
        // Tufts: four thin blades, both faces, normals up so they light like the ground; pebbles: a low five-sided cap; leaves: a
        // flat quad; rubble chips: a low four-sided cap. All sit in the floor, the caps sunk a few millimetres.
        static Mesh ClutterMesh(List<ArenaFloor.Bit> bits)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var nrm = new List<Vector3>(); var tris = new List<int>();
            float Row(int r) => (r * 4 + 2) / (SceneryPaint.Rows * 4f);
            void Vert(Vector3 p, float u, int row, Vector3 n) { v.Add(p); uv.Add(new Vector2(u, Row(row))); nrm.Add(n); }
            void Up(int a, int b, int c) { if (Vector3.Cross(v[b] - v[a], v[c] - v[a]).y < 0) tris.AddRange(new[] { a, c, b }); else tris.AddRange(new[] { a, b, c }); }   // faces up (as BuildStrip)
            foreach (var b in bits)
            {
                var c = new Vector3(b.X, ArenaFloor.Lift, b.Z); var q = Quaternion.Euler(0, b.Yaw, 0);
                int i0 = v.Count;
                switch (b.K)
                {
                    case ArenaFloor.Kind.Tuft:
                    {
                        int row = b.Variant == 0 ? SceneryKit.Moss : b.Variant == 1 ? SceneryKit.LeafA : SceneryKit.Reed;
                        for (int k = 0; k < 4; k++)
                        {
                            var dir = q * Quaternion.Euler(0, k * 90f + 20f * k, 0) * Vector3.forward;
                            var side = Vector3.Cross(Vector3.up, dir) * 0.012f;
                            float h = b.Size * (0.75f + 0.25f * ((k * 7 + b.Variant) % 4) / 3f);
                            var tip = c + dir * b.Size * 0.45f + Vector3.up * h;
                            int s = v.Count;
                            Vert(c - side, 0.3f, row, Vector3.up); Vert(c + side, 0.3f, row, Vector3.up); Vert(tip, 0.85f, row, Vector3.up);
                            tris.AddRange(new[] { s, s + 2, s + 1, s, s + 1, s + 2 });   // both faces
                        }
                        break;
                    }
                    case ArenaFloor.Kind.Leaf:
                    {
                        int row = SceneryKit.LeafA + b.Variant;
                        var f = q * Vector3.forward * b.Size * 0.5f; var sd = q * Vector3.right * b.Size * 0.22f; var up = Vector3.up * 0.006f;
                        Vert(c + up - f, 0.55f, row, Vector3.up); Vert(c + up + sd, 0.7f, row, Vector3.up); Vert(c + up + f, 0.6f, row, Vector3.up); Vert(c + up - sd, 0.5f, row, Vector3.up);
                        Up(i0, i0 + 1, i0 + 2); Up(i0, i0 + 2, i0 + 3);
                        break;
                    }
                    default:
                    {
                        bool chip = b.K == ArenaFloor.Kind.Chip; int sides = chip ? 4 : 5;
                        int row = chip ? SceneryKit.Stone : b.Variant == 0 ? SceneryKit.Stone : SceneryKit.Rock;
                        float r = b.Size * 0.5f, h = ArenaFloor.Height(b);
                        Vert(c + Vector3.up * h, 0.8f, row, Vector3.up);
                        for (int k = 0; k < sides; k++)
                        {
                            float a = (k / (float)sides) * Mathf.PI * 2 + b.Variant;
                            float rr = r * (0.75f + 0.25f * ((k * 5 + b.Variant * 3) % 4) / 3f);
                            var p = c + q * new Vector3(Mathf.Cos(a) * rr, -0.006f, Mathf.Sin(a) * rr);
                            Vert(p, 0.35f + 0.25f * Mathf.Clamp01(-(Mathf.Cos(a) - Mathf.Sin(a)) * 0.5f + 0.5f), row, (p - c).normalized + Vector3.up);
                        }
                        for (int k = 0; k < sides; k++) Up(i0, i0 + 1 + (k + 1) % sides, i0 + 1 + k);
                        break;
                    }
                }
            }
            for (int i = 0; i < nrm.Count; i++) nrm[i] = nrm[i].normalized;
            var m = new Mesh { name = "FloorClutter" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(nrm); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // The ground's relief (Core/SceneGen.TerrainHeight): the 90 m field as a grid, flat in the lane, on the road and
        // at the shore. The texture mapping is copied from Unity's Plane (fitted to its own vertices), so the painted
        // ground lines up exactly as before.
        // The relief mesh's uv = o + dx*lx + dz*lz (plane-local x, z), fitted from three of Unity Plane's vertices. Kept exactly
        // as shipped: the arena floor reads the field through this same mapping (FieldSampler), so the two always agree.
        static (Vector2 o, Vector2 dx, Vector2 dz) TerrainUvMap(Vector3[] pv, Vector2[] pu)
        {
            int i0 = 0, i1 = 0, i2 = 0;
            for (int i = 0; i < pv.Length; i++)
            {
                if (pv[i].x < pv[i0].x - 1e-3f || (Mathf.Abs(pv[i].x - pv[i0].x) < 1e-3f && pv[i].z < pv[i0].z)) i0 = i;
            }
            for (int i = 0; i < pv.Length; i++) { if (Mathf.Abs(pv[i].z - pv[i0].z) < 1e-3f && pv[i].x > pv[i1].x) i1 = i; }
            i1 = i1 == i0 ? 1 : i1;
            for (int i = 0; i < pv.Length; i++) { if (Mathf.Abs(pv[i].x - pv[i0].x) < 1e-3f && pv[i].z > pv[i2].z) i2 = i; }
            float dxp = pv[i1].x - pv[i0].x, dzp = pv[i2].z - pv[i0].z;
            Vector2 du = (pu[i1] - pu[i0]) / dxp, dv = (pu[i2] - pu[i0]) / dzp;
            return (pu[i0] - du * pv[i0].x - dv * pv[i0].z, du, dv);
        }
        // The flat Plane's own mapping (a field with no relief), fitted from its corner and the far ends of its first row and column.
        static (Vector2 o, Vector2 dx, Vector2 dz) PlaneUvMap(Vector3[] pv, Vector2[] pu)
        {
            int i0 = 0;
            for (int i = 0; i < pv.Length; i++)
                if (pv[i].x < pv[i0].x - 1e-3f || (Mathf.Abs(pv[i].x - pv[i0].x) < 1e-3f && pv[i].z < pv[i0].z)) i0 = i;
            int i1 = i0, i2 = i0;
            for (int i = 0; i < pv.Length; i++)
            {
                if (Mathf.Abs(pv[i].z - pv[i0].z) < 1e-3f && pv[i].x > pv[i1].x) i1 = i;
                if (Mathf.Abs(pv[i].x - pv[i0].x) < 1e-3f && pv[i].z > pv[i2].z) i2 = i;
            }
            Vector2 du = (pu[i1] - pu[i0]) / (pv[i1].x - pv[i0].x), dv = (pu[i2] - pu[i0]) / (pv[i2].z - pv[i0].z);
            return (pu[i0] - du * pv[i0].x - dv * pv[i0].z, du, dv);
        }
        static Vector3[] _planeV; static Vector2[] _planeU;
        // The field's colour at world (x, z) exactly as the field mesh shows it (mip 0, bilinear, clamped): its texels px (n x n,
        // SceneryPaint.Ground) through the relief mesh's or the plane's uv mapping (the ground is scaled 9x at the origin).
        // The field texture's uv at a root-space (x, z) in metres: the relief mesh's own mapping, or the Plane's.
        static System.Func<float, float, Vector2> FieldUv(bool relief)
        {
            if (_planeV == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Plane); go.SetActive(false);
                var m = go.GetComponent<MeshFilter>().sharedMesh; _planeV = m.vertices; _planeU = m.uv;
                Object.Destroy(go);
            }
            var (o, dx, dz) = relief ? TerrainUvMap(_planeV, _planeU) : PlaneUvMap(_planeV, _planeU);
            return (x, z) => o + dx * (x / 9f) + dz * (z / 9f);
        }
        static System.Func<float, float, Color> FieldSampler(Color32[] px, int n, bool relief)
        {
            var map = FieldUv(relief);
            return (x, z) =>
            {
                Vector2 uv = map(x, z);
                float fx = Mathf.Clamp(Mathf.Clamp01(uv.x) * n - 0.5f, 0, n - 1.001f), fy = Mathf.Clamp(Mathf.Clamp01(uv.y) * n - 0.5f, 0, n - 1.001f);
                int ix = (int)fx, iy = (int)fy; float tx = fx - ix, ty = fy - iy;
                Color32 a = px[iy * n + ix], b = px[iy * n + ix + 1], c = px[(iy + 1) * n + ix], d = px[(iy + 1) * n + ix + 1];
                Color ab = Color.Lerp(a, b, tx), cd = Color.Lerp(c, d, tx);
                return Color.Lerp(ab, cd, ty);
            };
        }
        static readonly Dictionary<string, Mesh> _terrain = new Dictionary<string, Mesh>();
        static void Terrain(GameObject ground, SceneLayout layout)
        {
            var mf = ground.GetComponent<MeshFilter>();
            string key = $"{layout.Chapter}/{layout.Stage}/{layout.Tier}";
            if (!_terrain.TryGetValue(key, out var mesh) || mesh == null)
            {
                if (_terrain.Count > 6) { PaintVersion++; foreach (var m in _terrain.Values) if (m != null) Object.Destroy(m); _terrain.Clear(); }
                var (uo, udx, udz) = TerrainUvMap(mf.sharedMesh.vertices, mf.sharedMesh.uv);
                int n = SceneGen.TerrainGrid[layout.Tier] + 1;
                var verts = new Vector3[n * n]; var uv = new Vector2[n * n]; var tris = new int[(n - 1) * (n - 1) * 6];
                for (int z = 0; z < n; z++)
                    for (int x = 0; x < n; x++)
                    {
                        float wx = -45f + 90f * x / (n - 1), wz = -45f + 90f * z / (n - 1);
                        float lx = wx / 9f, lz = wz / 9f;   // the plane is scaled 9x
                        verts[z * n + x] = new Vector3(lx, layout.Height(wx, wz), lz);
                        uv[z * n + x] = uo + udx * lx + udz * lz;
                    }
                int t = 0;
                for (int z = 0; z < n - 1; z++)
                    for (int x = 0; x < n - 1; x++)
                    {
                        int a = z * n + x;
                        tris[t++] = a; tris[t++] = a + n; tris[t++] = a + 1; tris[t++] = a + 1; tris[t++] = a + n; tris[t++] = a + n + 1;
                    }
                mesh = new Mesh { name = "Terrain" };
                mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tris; mesh.RecalculateNormals(); mesh.RecalculateBounds();
                _terrain[key] = mesh;
            }
            // heights are in world metres; the plane's 9x scale is on x and z only
            mf.sharedMesh = mesh;
        }

        // An unlit painted arc (sky or ridge): no shadows, never hidden as an occluder ("Sky" names).
        static void Backdrop(Transform root, string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        }

        // Places a stop's pieces (meshes from the base kit or this act's story pack) and hands the lair's
        // moving parts to the reactor.
        static void Stop(Transform root, StageSet set, int chapter, ArenaReactor react)
        {
            SceneryKit.EnsurePack(GameData.ActOf(chapter) == 1 ? "story_act1" : "story_act2");
            foreach (var pc in set.Pieces)
            {
                var glow = GlowFor(pc);
                bool pulses = react != null && (pc.Fx == LairFx.Chime || pc.Fx == LairFx.Drip || pc.Fx == LairFx.Pulse || pc.Fx == LairFx.Beam || pc.Fx == LairFx.Snuff);
                if (pulses) glow = Keep(new Material(glow)); // its own glow, so the reactor can pulse or snuff just this piece
                var go = SceneryKit.Place(root, pc.Mesh, new Vector3(pc.X, pc.Y, pc.Z), pc.Scale, pc.Yaw, pc.Far ? _farRamp : _ramp, glow);
                if (go == null) { Debug.LogWarning("[scenery] story piece missing: " + pc.Mesh); continue; }
                go.name = "Story_" + pc.Mesh;
                GlassBody(go, pc.Glow, glow);
                if (pc.Mesh == "banner_pole") Banner(root, go, react);
                if (react == null) continue;
                if (pc.Fx == LairFx.Sway) { go.AddComponent<SceneryMoves>(); react.Sway.Add(go.transform); }
                else if (pc.Fx == LairFx.Vent) react.Vents.Add(go.transform.position);
                else if (pc.Fx != LairFx.None)
                {
                    go.AddComponent<SceneryMoves>();
                    react.Lair.Add(new ArenaReactor.LairPart { T = go.transform, Fx = pc.Fx, Anchor = go.transform.position + Vector3.up * pc.FxY * pc.Scale, Glow = pulses ? glow : null });
                }
            }
        }

        // A glass piece (glow "glass": the Glass Wastes' spires) is glass all through. SceneryKit.Place gives a mesh's first part the
        // colour ramp and only its second the glow, so the spire bodies were painted from the ramp's shadow end and read as black
        // obelisks against the sand (VFX review; #194 scenes proof 47568790813). The stop-6 lair is pale: it has its own painting.
        static void GlassBody(GameObject go, string glowKey, Material glow)
        {
            if (go == null || glowKey != "glass" || glow == null) return;
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = glow;
                mr.sharedMaterials = mats;
            }
        }

        static Material GlowFor(Piece pc)
        {
            string hex = StoryScenes.GlowHex(pc.Glow);
            if (pc.Mesh == "brazier" && (hex == null || pc.Glow == "fire")) return _ember;
            if (pc.Glow == "fire" || (hex == null && (pc.Mesh == "lantern" || pc.Mesh == "torch_post"))) return _fire;
            if (hex == null && pc.Mesh != null && pc.Mesh.StartsWith("mushrooms")) return _cap;   // soft-glow caps, not bloom-white discs
            if (hex == null) return _glow;
            if (!_glows.TryGetValue(hex, out var m) || m == null)
            {
                var c = Palette.Hex(hex);
                // Glass spires: a pale cyan glass body lit like the rest (darker facets away from the light) with a faint
                // inner glow; the singing flash on crits (ArenaReactor Chime) brightens it briefly. Others: lamp-like glows.
                _glows[hex] = m = pc.Glow == "glass" ? Materials.Glow(Palette.Hex("#8ec6d6"), c, 0.22f) : Materials.Glow(c * 0.4f, c, 1.2f);
            }
            return m;
        }

        static GameObject Place(Transform root, string name, Vector3 p, float s, float yaw)
        {
            bool fire = name == "brazier" || name == "lantern" || name == "torch_post";
            return SceneryKit.Place(root, name, p, s, yaw, _ramp, name == "brazier" ? _ember : fire ? _fire : name.StartsWith("mushrooms") ? _cap : _glow);
        }

        // A banner cloth hanging from the pole's crossbar; sways on boss stages.
        static void Banner(Transform root, GameObject pole, ArenaReactor react)
        {
            if (pole == null) return;
            var cloth = SceneryKit.Place(pole.transform, "banner_cloth", new Vector3(0, 2.85f, 0), 1, 0, _ramp, _glow);
            if (react != null && cloth != null) { cloth.AddComponent<SceneryMoves>(); react.Cloths.Add(cloth.transform); }
        }

        // Material rows of the prop ramp from the theme's colours (make_props.py rows).
        static Color[] Rows(Biome th, float tint = 1f)
        {
            var r = new Color[SceneryPaint.Rows];
            Color H(string h) => Palette.Hex(h);
            var leaves = th.Leaves ?? new[] { th.Tuft };
            var rock = H(th.Strata != null ? th.Strata[0] : th.Rock);
            r[SceneryKit.Bark] = H(th.Bark); r[SceneryKit.Rock] = rock; r[SceneryKit.Moss] = Color.Lerp(H(th.Tuft), rock, 0.35f);
            for (int i = 0; i < 3; i++) r[SceneryKit.LeafA + i] = H(leaves[i % leaves.Length]) * (th.GlowLeaves ? 1.45f : 1f); // ember groves: leaves that seem lit from within
            r[SceneryKit.Wood] = Color.Lerp(H(th.Bark) * 1.35f, H(th.Worn), 0.3f);
            r[SceneryKit.Stone] = th.Strata != null ? H(th.Strata[2]) : Color.Lerp(H(th.Rock), H(th.Worn), 0.35f) * 1.08f;
            r[SceneryKit.Cloth] = H(th.Cloth); r[SceneryKit.Metal] = H("#3c3a40"); r[SceneryKit.Cap] = H(th.MoteColor) * 0.5f; r[SceneryKit.Stem] = H("#d8cdb0");
            r[SceneryKit.Reed] = Color.Lerp(H(th.Tuft), H(th.Worn), 0.3f); r[SceneryKit.Earth] = th.Strata != null ? H(th.Strata[1]) : H(th.Hill);
            r[SceneryKit.Trim] = H("#c9a24a"); r[SceneryKit.Coal] = H("#2a1a14");
            for (int i = 0; i < r.Length; i++) { var c = r[i] * AP * tint; c.a = 1; r[i] = c; }
            return r;
        }

        // What grows or stands in each theme: (kit prefix, weight, scale range, sways on boss stages).
        static List<(string prefix, float w, float lo, float hi, bool sway)> Picks(Biome th)
        {
            var l = new List<(string, float, float, float, bool)> { ("rock", 3f, 0.7f, 1.8f, false), ("tuft", 1.2f, 0.8f, 1.3f, false) };
            if (th.Leaves != null && th.Pines) { l.Add(("pine", 3.5f, 0.8f, 1.3f, true)); l.Add(("bush", 0.6f, 0.7f, 1.0f, true)); }
            else if (th.Leaves != null) { l.Add(("oak", 3f, 0.8f, 1.3f, true)); l.Add(("bush", 1.5f, 0.8f, 1.3f, true)); if (!th.GlowLeaves && th.Style == "forest") l.Add(("pine", 1.5f, 0.8f, 1.2f, true)); }
            if (th.DeadTrees) l.Add(("dead", 2.5f, 0.8f, 1.3f, true));
            if (th.Strata != null) l.Add(("mesa", 2.5f, 1.0f, 1.8f, false));
            if (th.Crystals) l.Add(("crystal", 1.5f, 0.8f, 1.5f, false));
            if (th.Mushrooms) l.Add(("mushrooms", 2f, 0.9f, 1.6f, false));
            if (th.Reeds || th.Water != null && th.Style != "sea") l.Add(("reeds", 2f, 0.8f, 1.2f, true));
            if (th.Stones) { l.Add(("stone", 2f, 0.8f, 1.3f, false)); l.Add(("mound", 0.6f, 0.8f, 1.2f, false)); }
            if (th.Posts) { l.Add(("post", 2f, 0.9f, 1.2f, false)); l.Add(("crate", 1.2f, 0.8f, 1.2f, false)); }
            if (th.Lanterns) l.Add(("lantern", 1.5f, 0.9f, 1.1f, false));
            if (th.Ruins) { l.Add(("column", 2f, 0.9f, 1.2f, false)); l.Add(("wall", 1.5f, 0.9f, 1.2f, false)); l.Add(("arch", 0.5f, 1f, 1.2f, false)); l.Add(("banner_pole", 0.4f, 1f, 1.1f, false)); l.Add(("brazier", 0.4f, 1f, 1.1f, false)); }
            if (th.Style == "sea" && !th.Posts) l.Add(("post", 0.6f, 0.9f, 1.2f, false)); // driftwood stakes on the shore
            return l;
        }

        // Without the prop kit (missing Resources/Scenery/props.bytes): the original primitive scatter.
        static void ScatterSimple(Transform root, Biome th, bool titan, float density, System.Func<float, float, float> R)
        {
            bool Clear(float x, float z) => Mathf.Pow(x / 6.2f, 2) + Mathf.Pow((z - 0.6f) / 5.6f, 2) < 1 || z < -7;
            int n = Mathf.RoundToInt(70 * density);
            var rock = Materials.Lit(D(th.Rock, AP), 0, 0.15f); var bark = Materials.Lit(D(th.Bark, AP), 0, 0.1f); var tuft = Materials.Lit(D(th.Tuft, AG * 1.1f), 0, 0.1f);
            for (int i = 0; i < n; i++)
            {
                float a = R(0, Mathf.PI * 2), r = R(6.5f, 22f), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r * 0.9f + 4f;
                if (Clear(x, z)) continue;
                float s = R(0.6f, 1.6f), pick = R(0, 1);
                if (Act2Prop(root, th, new Vector3(x, 0, z), s, pick, bark, rock, R)) continue;
                if (th.Leaves != null && pick < 0.35f) Tree(root, new Vector3(x, 0, z), s, bark, th.Leaves, R, th.GlowLeaves ? th.MoteColor : null);
                else if (pick < 0.6f) Rock(root, new Vector3(x, 0, z), s, rock, R);
                else if (th.Strata != null && pick < 0.8f) Mesa(root, new Vector3(x, 0, z), s, th.Strata, R);
                else if (th.Crystals && pick < 0.75f) Prop(root, PrimitiveType.Cube, new Vector3(x, 0.6f * s, z), new Vector3(0.3f, 1.2f, 0.3f) * s, Materials.Glow(Palette.Hex(th.MoteColor) * 0.4f, Palette.Hex(th.MoteColor), 1.2f), new Vector3(R(-15, 15), 45, R(-15, 15)));
                else if (th.Mushrooms && pick < 0.8f) { Prop(root, PrimitiveType.Cylinder, new Vector3(x, 0.2f * s, z), new Vector3(0.12f, 0.2f, 0.12f) * s, bark); Prop(root, PrimitiveType.Sphere, new Vector3(x, 0.42f * s, z), new Vector3(0.6f, 0.25f, 0.6f) * s, _cap); }
                else for (int k = 0; k < 3; k++) MeshProp(root, LowPoly.Tuft((int)R(0, LowPoly.Variants - 0.01f)), new Vector3(x + R(-0.4f, 0.4f), 0, z + R(-0.4f, 0.4f)), Vector3.one * 0.45f * s, tuft, new Vector3(0, R(0, 360), 0));
            }
            for (int i = 0; i < Mathf.RoundToInt(60 * density); i++)
            {
                float a = R(0, Mathf.PI * 2), k = R(1.05f, 1.5f); float x = Mathf.Sin(a) * 6.2f * k, z = 0.6f + Mathf.Cos(a) * 5.6f * k;
                if (z < -6.5f) continue;
                MeshProp(root, LowPoly.Tuft((int)R(0, LowPoly.Variants - 0.01f)), new Vector3(x, 0, z), Vector3.one * R(0.22f, 0.32f), tuft, new Vector3(0, R(0, 360), 0));
            }
        }

        // The water's strip with a near edge that follows the painted waterline (SceneryPaint.Shore), so the real ground shows up to
        // the foam. Unity's plane coordinates (10 x 10, scaled by the caller) and its uv: u falls with x, v = 1 at the shore.
        static Mesh ShoreMesh(uint seed)
        {
            // rows close together at the shore, wider out: enough for the waves (WaterKit); Low's flat paint takes the two edges
            const int n = 192; int rows = WaterKit.Available(Quality.I != null ? Quality.I.Tier : 2) ? 14 : 1, w = rows + 1;
            var v = new Vector3[(n + 1) * w]; var uv = new Vector2[v.Length]; var shore = new Vector2[v.Length]; var up = new Vector3[v.Length]; var t = new int[n * rows * 6];
            for (int i = 0; i <= n; i++)
            {
                float x = (i / (float)n * 2 - 1) * 45f, near = SceneryPaint.Shore(x, seed);
                for (int k = 0; k < w; k++)
                {
                    float f = k / (float)rows, d = Mathf.Lerp(near, 16f, rows > 1 ? Mathf.Pow(f, 1.6f) : f); int o = i * w + k;
                    v[o] = new Vector3(x / 9f, 0, (d - 8f) / 1.6f); uv[o] = new Vector2((1 - x / 45f) * 0.5f, 1 - d / 16f); shore[o] = new Vector2(d - near, 0); up[o] = Vector3.up;
                    if (i < n && k < rows) { int q = (i * rows + k) * 6; t[q] = o; t[q + 1] = o + 1; t[q + 2] = o + w; t[q + 3] = o + w; t[q + 4] = o + 1; t[q + 5] = o + w + 1; }
                }
            }
            var m = new Mesh { name = "Shore", vertices = v, uv = uv, uv2 = shore, normals = up, triangles = t };
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        static void Prop(Transform root, PrimitiveType t, Vector3 pos, Vector3 scale, Material m, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(t);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            if (euler.HasValue) go.transform.localEulerAngles = euler.Value;
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        // Faceted low-poly trees as in scenery.mjs: a broadleaf (tapered trunk, clustered faceted
        // canopy) or, about a third of the time, a pine of stacked cones.
        // Act 2 scatter. Returns true when it placed something for this slot.
        static bool Act2Prop(Transform root, Biome th, Vector3 p, float s, float pick, Material bark, Material rock, System.Func<float, float, float> R)
        {
            if (th.Posts && pick < 0.3f)
            {
                // A pier post, sometimes with a crate stack beside it.
                Prop(root, PrimitiveType.Cylinder, p + Vector3.up * 0.7f * s, new Vector3(0.18f, 0.7f, 0.18f) * s, bark);
                if (R(0, 1) < 0.5f) Prop(root, PrimitiveType.Cube, p + new Vector3(0.5f, 0.25f, 0) * s, Vector3.one * 0.5f * s, Materials.Lit(D(th.Cloth, AP), 0, 0.1f), new Vector3(0, R(0, 90), 0));
                return true;
            }
            if (th.Lanterns && pick < 0.42f)
            {
                Prop(root, PrimitiveType.Cylinder, p + Vector3.up * 1.1f * s, new Vector3(0.07f, 1.1f, 0.07f) * s, bark);
                Prop(root, PrimitiveType.Sphere, p + Vector3.up * 2.25f * s, Vector3.one * 0.26f * s, Materials.Glow(Palette.Hex("#3a2a10"), Palette.Hex("#ffcf70"), 1.6f));
                return true;
            }
            if (th.DeadTrees && pick < 0.3f)
            {
                // A bare, leaning trunk with a few crooked branches.
                float h = R(1.8f, 3.0f) * s, lean = R(-12, 12);
                Prop(root, PrimitiveType.Cylinder, p + Vector3.up * h * 0.5f, new Vector3(0.14f * s, h * 0.5f, 0.14f * s), bark, new Vector3(lean, R(0, 360), 0));
                for (int i = 0; i < 3; i++)
                    Prop(root, PrimitiveType.Cylinder, p + Vector3.up * h * R(0.55f, 0.9f), new Vector3(0.05f, 0.45f, 0.05f) * s, bark, new Vector3(R(35, 70), R(0, 360), 0));
                return true;
            }
            if (th.Reeds && pick < 0.5f)
            {
                var reed = Materials.Lit(D(th.Tuft, AG), 0, 0.1f);
                for (int i = 0; i < 6; i++)
                    Prop(root, PrimitiveType.Cylinder, p + new Vector3(R(-0.4f, 0.4f), 0.5f * s, R(-0.4f, 0.4f)), new Vector3(0.03f, 0.5f * s, 0.03f), reed, new Vector3(R(-10, 10), 0, R(-10, 10)));
                return true;
            }
            if (th.Stones && pick < 0.35f)
            {
                if (R(0, 1) < 0.65f) // a standing stone
                    Prop(root, PrimitiveType.Cube, p + Vector3.up * 0.9f * s, new Vector3(0.5f, 1.8f, 0.35f) * s, rock, new Vector3(R(-6, 6), R(0, 360), R(-6, 6)));
                else // a barrow mound
                    Prop(root, PrimitiveType.Sphere, p, new Vector3(2.4f, 1.0f, 1.8f) * s, Materials.Lit(D(th.Hill, AP), 0, 0.08f));
                return true;
            }
            return false;
        }

        static void Tree(Transform root, Vector3 p, float s, Material bark, string[] leaves, System.Func<float, float, float> R, string glow = null)
        {
            int V() => (int)R(0, LowPoly.Variants - 0.01f);
            if (R(0, 1) < 0.33f)
            {
                var pine = Materials.Lit(D(leaves[0], AP) * 0.8f, 0, 0.08f);
                float h = R(2.6f, 3.6f) * s;
                MeshProp(root, LowPoly.Trunk(6, 0.6f), p, new Vector3(0.16f, 0.8f, 0.16f) * s, bark, new Vector3(0, R(0, 360), 0));
                for (int i = 0; i < 3; i++)
                {
                    float k = 1 - i * 0.28f;
                    MeshProp(root, LowPoly.Cone(7), p + Vector3.up * (0.55f * s + i * h * 0.24f), new Vector3(0.95f * k, h * 0.42f, 0.95f * k) * s, pine, new Vector3(0, R(0, 360), 0));
                }
                return;
            }
            float trunkH = R(1.3f, 1.8f) * s;
            MeshProp(root, LowPoly.Trunk(6, 0.55f), p, new Vector3(0.2f * s, trunkH, 0.2f * s), bark, new Vector3(0, R(0, 360), 0));
            int clumps = (int)R(3, 5.99f);
            for (int i = 0; i < clumps; i++)
            {
                var c = D(leaves[(int)R(0, leaves.Length - 0.01f)], AP);
                float r = R(0.75f, 1.15f) * s;
                var at = p + new Vector3(R(-0.55f, 0.55f) * s, trunkH + R(0.2f, 0.9f) * s, R(-0.55f, 0.55f) * s);
                var leafMat = glow != null ? Materials.Glow(c * 0.5f, Palette.Hex(glow), 0.8f) : Materials.Lit(c, 0, 0.08f); // ember groves: glowing leaves
                MeshProp(root, LowPoly.Blob(V(), 0.12f), at, new Vector3(r, r * R(0.8f, 1f), r), leafMat, new Vector3(R(0, 360), R(0, 360), R(0, 360)));
            }
        }

        // A faceted boulder, half sunk into the ground, sometimes with a smaller one beside it.
        static void Rock(Transform root, Vector3 p, float s, Material rock, System.Func<float, float, float> R)
        {
            int V() => (int)R(0, LowPoly.Variants - 0.01f);
            float w = R(0.45f, 0.7f) * s;
            MeshProp(root, LowPoly.Blob(V(), 0.22f), p + Vector3.up * w * 0.25f, new Vector3(w, w * R(0.55f, 0.8f), w * R(0.8f, 1.1f)), rock, new Vector3(R(-15, 15), R(0, 360), R(-15, 15)));
            if (R(0, 1) < 0.4f)
                MeshProp(root, LowPoly.Blob(V(), 0.25f), p + new Vector3(w * 1.1f, w * 0.1f, R(-0.3f, 0.3f)), Vector3.one * w * 0.45f, rock, new Vector3(R(0, 360), R(0, 360), R(0, 360)));
        }

        static void MeshProp(Transform root, Mesh mesh, Vector3 pos, Vector3 scale, Material m, Vector3 euler)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        static void Mesa(Transform root, Vector3 p, float s, string[] strata, System.Func<float, float, float> R)
        {
            float y = 0;
            for (int i = 0; i < 4; i++)
            {
                float h = R(0.3f, 0.6f) * s, w = (1.6f - i * 0.25f) * s;
                Prop(root, PrimitiveType.Cylinder, p + Vector3.up * (y + h / 2), new Vector3(w, h / 2, w * 0.8f), Materials.Lit(D(strata[i % strata.Length], AP), 0, 0.1f));
                y += h;
            }
        }

        // Ground texture: noise between the two grass tones, the worn ellipse around the rune circle,
        // and the dirt path from the camera side into the background (scenery.mjs terrain).
        static Texture2D GroundTexture(Biome th, int chapter)
        {
            const int N = 256; const float extent = 45f; // the plane is 90 m wide
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color g1 = D(th.Grass, AG), g2 = D(th.Grass2, AG), worn = D(th.Worn, AG * 0.9f);
            var px = new Color[N * N];
            float[][] path = { new[] { 0.6f, -14f }, new[] { 0.4f, -5f }, new[] { 0f, 0.5f }, new[] { -0.8f, 6.5f }, new[] { -2.6f, 13f }, new[] { -1.2f, 21f }, new[] { 2.6f, 30f }, new[] { 4.5f, 42f } };
            float PathDist(float x, float z)
            {
                float best = 1e9f;
                for (int i = 0; i < path.Length - 1; i++)
                {
                    float ax = path[i][0], az = path[i][1], dx = path[i + 1][0] - ax, dz = path[i + 1][1] - az;
                    float u = Mathf.Clamp01(((x - ax) * dx + (z - az) * dz) / (dx * dx + dz * dz));
                    best = Mathf.Min(best, Mathf.Sqrt(Mathf.Pow(x - ax - dx * u, 2) + Mathf.Pow(z - az - dz * u, 2)));
                }
                return best;
            }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // Unity's Plane maps u to -X and v to -Z; invert so world (wx, wz) lines up.
                    float wx = -(x / (N - 1f) * 2 - 1) * extent, wz = -(y / (N - 1f) * 2 - 1) * extent;
                    float n = Mathf.PerlinNoise(wx * 0.18f + chapter * 3.1f, wz * 0.18f) * 0.65f + Mathf.PerlinNoise(wx * 0.9f, wz * 0.9f + chapter) * 0.35f;
                    var c = Color.Lerp(g1, g2, n);
                    float e = Mathf.Sqrt(Mathf.Pow(wx / 5.4f, 2) + Mathf.Pow((wz - 0.6f) / 5.0f, 2));
                    float wornK = Mathf.Clamp01((1.25f - e) / 0.5f) * (0.75f + 0.25f * n);
                    float pathK = Mathf.Clamp01((1.3f - PathDist(wx, wz)) / 0.8f) * 0.8f;
                    c = Color.Lerp(c, worn, Mathf.Max(wornK, pathK));
                    c *= 0.9f + 0.2f * Mathf.PerlinNoise(wx * 3f, wz * 3f);
                    c.a = 1;
                    px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static void Motes(Transform root, Biome th, float density)
        {
            var go = new GameObject("Motes"); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(0, 2, 2);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = 8; main.maxParticles = Mathf.RoundToInt(160 * density); main.simulationSpace = ParticleSystemSimulationSpace.World;
            var c = Palette.Hex(th.MoteColor);
            bool glowy = th.Motes == "fireflies" || th.Motes == "sparks" || th.Motes == "embers";
            main.startColor = new ParticleSystem.MinMaxGradient(c, Color.Lerp(c, Color.white, 0.3f));
            main.startSize = th.Motes == "leaves" || th.Motes == "petals" ? new ParticleSystem.MinMaxCurve(0.08f, 0.16f) : new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startSpeed = 0.2f;
            main.gravityModifier = th.Motes == "embers" || th.Motes == "sparks" ? -0.02f : th.Motes == "leaves" || th.Motes == "petals" ? 0.01f : th.Motes == "rain" ? 0.6f : 0f;
            if (th.Motes == "rain") { main.startLifetime = 1.6f; main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f); }
            var em = ps.emission; em.rateOverTime = (th.Motes == "rain" ? 90 : 20) * density;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(16, 4, 12);
            var noise = ps.noise; noise.enabled = true; noise.strength = th.Motes == "fireflies" ? 0.6f : 0.35f; noise.frequency = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(glowy ? 1 : 0.8f, 0.2f), new GradientAlphaKey(glowy ? 1 : 0.8f, 0.8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            // Textured, blended particles: without a texture each mote drew as a solid square
            // (the "orange squares" on devices). Leaves and petals get a leaf shape, the rest a soft dot.
            bool leafy = th.Motes == "leaves" || th.Motes == "petals";
            var tex = leafy ? MoteTex(true) : MoteTex(false);
            var add = Shader.Find("Legacy Shaders/Particles/Additive");
            var blend = Shader.Find("Sprites/Default");
            var mat = glowy && add != null ? new Material(add) : blend != null ? new Material(blend) : Materials.Unlit(Color.white);
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            r.sharedMaterial = mat;
            ps.Play();
        }

        static Texture2D _dotTex, _leafTex;
        internal static Texture2D MoteTex(bool leaf)
        {
            if (leaf ? _leafTex != null : _dotTex != null) return leaf ? _leafTex : _dotTex;
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = leaf ? "mote_leaf" : "mote_dot" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1, a;
                    if (leaf)
                    {
                        // A pointed leaf along the diagonal: an ellipse pinched at both ends, with a soft edge.
                        float pu = (u + v) * 0.7071f, pv = (v - u) * 0.7071f;
                        float w = 0.42f * (1 - pu * pu);
                        a = Mathf.Clamp01((w - Mathf.Abs(pv)) * 10f) * Mathf.Clamp01((1 - Mathf.Abs(pu)) * 6f);
                    }
                    else { float d = Mathf.Sqrt(u * u + v * v); a = Mathf.Clamp01(1 - d); a *= a; }
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px); t.Apply();
            if (leaf) _leafTex = t; else _dotTex = t;
            return t;
        }
    }

    // Marks scenery that moves on boss stages (sway, flames): left out of the arena's static batch.
    public sealed class SceneryMoves : MonoBehaviour { }
    // Marks a piece Low merges into one renderer per group (Scenery.MergeLow, Core/SceneGen.MergeGroup).
    public sealed class SceneryMerge : MonoBehaviour { public string Group; }
    // Marks Low's merged renderer for a group (Scenery.MergeLow): the hide passes skip it (they test the pieces themselves).
    public sealed class LowMergeParts : MonoBehaviour
    {
        public sealed class Part { public Mesh Mesh; public Material[] Mats; public Matrix4x4 Mtx; }

        // One renderer for `parts` under root, a submesh per material.
        public static GameObject Build(Transform root, string name, List<Part> parts)
        {
            var byMat = new Dictionary<Material, List<CombineInstance>>(); var order = new List<Material>(); long verts = 0;
            foreach (var pt in parts)
            {
                for (int i = 0; i < pt.Mesh.subMeshCount && i < pt.Mats.Length; i++)
                {
                    if (pt.Mats[i] == null) continue;
                    if (!byMat.TryGetValue(pt.Mats[i], out var l)) { byMat[pt.Mats[i]] = l = new List<CombineInstance>(); order.Add(pt.Mats[i]); }
                    l.Add(new CombineInstance { mesh = pt.Mesh, subMeshIndex = i, transform = pt.Mtx });
                }
                verts += pt.Mesh.vertexCount;
            }
            var fmt = verts > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            var sub = new CombineInstance[order.Count];
            for (int i = 0; i < order.Count; i++)
            {
                var part = new Mesh { indexFormat = fmt };
                part.CombineMeshes(byMat[order[i]].ToArray(), true, true);
                sub[i] = new CombineInstance { mesh = part, transform = Matrix4x4.identity };
            }
            var merged = new Mesh { name = name, indexFormat = fmt };
            merged.CombineMeshes(sub, false, false);
            foreach (var c in sub) Object.Destroy(c.mesh);
            merged.RecalculateBounds();
            var go = new GameObject(name); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = merged;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = order.ToArray(); r.receiveShadows = true;
            go.AddComponent<SceneryMeshOwner>().Mesh = merged;
            return go;
        }
    }
    // Destroys a mesh built for one arena (Low's merged scenery) with the arena.
    public sealed class SceneryMeshOwner : MonoBehaviour { public Mesh Mesh; void OnDestroy() { if (Mesh != null) Destroy(Mesh); } }

    // Gentle swell on water, slow pulse on lava.
    public sealed class SceneryWave : MonoBehaviour
    {
        public bool Lava, Still; Vector3 _p;
        void Start() { _p = transform.localPosition; }
        // Bob amplitude stays below the plane's height above the ground (0.06 water, 0.04 lava): a water plane
        // that bobbed 3 cm from 1.5 cm sank under the ground every few seconds and flickered (owner report).
        void Update() { if (Still) return; transform.localPosition = _p + Vector3.up * Mathf.Sin(Time.time * (Lava ? 0.8f : 1.2f)) * (Lava ? 0.01f : 0.025f); }
    }
}
