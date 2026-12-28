// Draws every floating battle number in one go. Each number is six copies of its text (a four-way outline, a drop shadow and
// the text), and six more for a tag; as separate TextMeshes a busy moment put 40 to 90 of them on screen, one draw each, and
// pushed fights over the draw budget (PR #413's build, 261 of 260). Here all of them are quads of one mesh: one renderer, one
// draw. The glyphs, their sizes and the order they are painted in are the ones TextMesh used.
using System.Collections.Generic;
using UnityEngine;

namespace Sigilbound.Client
{
    // Runs last, so a number moved this frame (Vfx.Float, Vfx.KeepOffBars) is drawn where it is now.
    [DefaultExecutionOrder(32000)]
    public sealed class NumberInk : MonoBehaviour
    {
        const int Px = 64;   // the size the glyphs are drawn at in the font's texture
        // The font's line, in letter heights (Liberation Sans): what TextMesh centres on. Font.ascent and Font.lineHeight are
        // whole pixels at size 13, 4% off.
        const float Ascent = 0.905f, LineHeight = 1.117f;
        // One line of text, centred on Pos and facing the camera.
        public sealed class Line
        {
            public string Text; public Vector3 Pos; public Quaternion Rot; public Color Color;
            public float Size;    // world units per glyph pixel
            public int Layer;     // 0 outline, 1 shadow, 2 text: painted in that order over all numbers
            public bool Dead;
        }

        readonly List<Line> _lines = new List<Line>();
        readonly List<Vector3> _v = new List<Vector3>(); readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<Color32> _c = new List<Color32>(); readonly List<int> _t = new List<int>();
        Font _font; Mesh _mesh; MeshRenderer _r; bool _stale;

        public static NumberInk Create(Transform parent, Font font)
        {
            var ink = new GameObject("numbers").AddComponent<NumberInk>();
            ink.transform.SetParent(parent, false);
            ink.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);   // the mesh is in world space
            ink._font = font; ink._mesh = new Mesh { name = "numbers" }; ink._mesh.MarkDynamic();
            ink.gameObject.AddComponent<MeshFilter>().sharedMesh = ink._mesh;
            ink._r = ink.gameObject.AddComponent<MeshRenderer>();
            ink._r.sharedMaterial = new Material(font.material) { name = "NumberOnTop" };
            ink._r.sharedMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);   // never hidden behind a body
            ink._r.sortingOrder = 101; ink._r.receiveShadows = false; ink._r.enabled = false;
            ink._r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Font.textureRebuilt += ink.Rebuilt;
            return ink;
        }
        void OnDestroy()
        {
            Font.textureRebuilt -= Rebuilt;
            if (_r != null) Destroy(_r.sharedMaterial);
            Destroy(_mesh);
        }

        public Line Add(string text, int layer)
        {
            var l = new Line { Text = text, Layer = layer, Rot = Quaternion.identity };
            _lines.Add(l);
            return l;
        }

        void LateUpdate() => Build();
        // The font moved its glyphs to a new texture: other text can ask for that after this frame's mesh was built.
        void Rebuilt(Font f) { if (f == _font) _stale = true; }
        void OnEnable() => UnityEngine.Rendering.RenderPipelineManager.beginContextRendering += BeforeRender;
        void OnDisable() => UnityEngine.Rendering.RenderPipelineManager.beginContextRendering -= BeforeRender;
        void BeforeRender(UnityEngine.Rendering.ScriptableRenderContext c, List<Camera> cams) { if (_stale && _r.enabled) Build(); }

        void Build()
        {
            _lines.RemoveAll(l => l.Dead);
            _v.Clear(); _uv.Clear(); _c.Clear(); _t.Clear();
            foreach (var l in _lines) if (l.Color.a > 0) _font.RequestCharactersInTexture(l.Text, Px, FontStyle.Bold);
            _stale = false;
            for (int layer = 0; layer < 3; layer++)
                foreach (var l in _lines) if (l.Layer == layer && l.Color.a > 0) Quads(l);
            _r.enabled = _t.Count > 0;
            _mesh.Clear();
            if (_t.Count == 0) return;
            _mesh.SetVertices(_v); _mesh.SetUVs(0, _uv); _mesh.SetColors(_c); _mesh.SetTriangles(_t, 0);
        }

        void Quads(Line l)
        {
            float w = 0;
            foreach (char ch in l.Text) if (_font.GetCharacterInfo(ch, out var g, Px, FontStyle.Bold)) w += g.advance;
            float x = -w / 2, baseline = (LineHeight / 2 - Ascent) * Px;
            Color32 c = l.Color;
            foreach (char ch in l.Text)
            {
                if (!_font.GetCharacterInfo(ch, out var g, Px, FontStyle.Bold)) continue;
                int i = _v.Count;
                Corner(l, x + g.minX, baseline + g.maxY, g.uvTopLeft, c); Corner(l, x + g.maxX, baseline + g.maxY, g.uvTopRight, c);
                Corner(l, x + g.maxX, baseline + g.minY, g.uvBottomRight, c); Corner(l, x + g.minX, baseline + g.minY, g.uvBottomLeft, c);
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
                x += g.advance;
            }
        }
        void Corner(Line l, float x, float y, Vector2 uv, Color32 c)
        {
            _v.Add(l.Pos + l.Rot * new Vector3(x * l.Size, y * l.Size, 0)); _uv.Add(uv); _c.Add(c);
        }
    }
}
