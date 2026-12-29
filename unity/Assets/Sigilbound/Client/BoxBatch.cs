// Draws many small boxes of the battle bars in one go. IMGUI makes one draw and one material switch for every box, even when
// two in a row use the same texture: seven bars were 98 of the 163 switches of a boss fight, whose limit is 200 (PR #416's
// build, 201). Here their boxes are quads of one mesh over one small texture that holds the same pixels Ui.Round and Ui.Solid
// use, cut and stretched the same way, so nothing looks different. Painted in the order they were added.
using System.Collections.Generic;
using UnityEngine;

namespace Sigilbound.Client
{
    public static class BoxBatch
    {
        const int Side = 256, Pad = 1;   // room for about 250 kinds of box; a battle uses about 40
        static Texture2D _atlas; static Mesh _mesh; static Material _mat; static bool _tried;
        static int _x, _y, _row;
        static readonly Dictionary<Texture2D, RectInt> _at = new Dictionary<Texture2D, RectInt>();
        static readonly List<Vector3> _v = new List<Vector3>(); static readonly List<Vector2> _uv = new List<Vector2>();
        static readonly List<Color32> _c = new List<Color32>(); static readonly List<int> _t = new List<int>();

        // The boxes of Ui.Round, Ui.Bar and a filled rectangle. Repaint only; Flush draws them.
        public static void Round(Rect r, Color fill, Color? border, int radius)
        {
            var t = Ui.RoundTex(fill, border, radius);
            if (!Ready(t)) { Flush(); Ui.Round(r, fill, border, radius); return; }
            bool small = Mathf.Min(r.width, r.height) <= radius * 2 + 6;   // the rule of Ui.Round
            r = Snap(r);
            if (small) { Quad(t, r, 0, 0, t.width, t.height); return; }
            // Nine pieces: the corners keep their size (in whole pixels), the texture's middle line fills the rest (the border of Ui.SliceStyle).
            float k = GUI.matrix.m00, b = radius + 2, e = k > 0 ? Mathf.Round(b * k) / k : b, x1 = r.x + e, x2 = r.xMax - e, y1 = r.y + e, y2 = r.yMax - e;
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 3; i++)
                {
                    float xa = i == 0 ? r.x : i == 1 ? x1 : x2, xb = i == 0 ? x1 : i == 1 ? x2 : r.xMax, ya = j == 0 ? r.y : j == 1 ? y1 : y2, yb = j == 0 ? y1 : j == 1 ? y2 : r.yMax;
                    Quad(t, new Rect(xa, ya, xb - xa, yb - ya), i == 0 ? 0 : b, j == 0 ? 0 : b, i == 2 ? 2 * b : b, j == 2 ? 2 * b : b);
                }
        }
        public static void Bar(Rect r, float pct, Color fill)
        {
            Round(r, new Color(0, 0, 0, 0.55f), null, 3);
            if (pct > 0) Round(new Rect(r.x, r.y, r.width * Mathf.Clamp01(pct), r.height), fill, null, 3);
        }
        public static void Fill(Rect r, Texture2D solid)
        {
            if (!Ready(solid)) { Flush(); GUI.DrawTexture(r, solid); } else Quad(solid, Snap(r), 0, 0, 1, 1);
        }

        // On whole screen pixels, as IMGUI puts its textures: position and size each rounded, where about half a pixel goes
        // down across and up along the height (read off IMGUI's own edges on frozen frames at two screen shapes).
        static Rect Snap(Rect r)
        {
            var m = GUI.matrix; float sx = m.m00, sy = m.m11;
            if (sx <= 0 || sy <= 0) return r;
            float X(float v) => Mathf.Ceil(v - 0.52f);
            float Y(float v) => Mathf.Floor(v + 0.52f);
            return new Rect((X(r.x * sx + m.m03) - m.m03) / sx, (Y(r.y * sy + m.m13) - m.m13) / sy, X(r.width * sx) / sx, Y(r.height * sy) / sy);
        }

        // Whether `t` is in the shared texture. No IMGUI shader in this build, or no room left: the caller draws the old way.
        static bool Ready(Texture2D t)
        {
            if (!_tried)
            {
                _tried = true;
                var s = Shader.Find("Hidden/Internal-GUITextureClip");   // the shader IMGUI itself draws textures with
                if (s != null && s.isSupported) _mat = new Material(s) { name = "BoxBatch", hideFlags = HideFlags.HideAndDontSave };
            }
            if (_mat == null) return false;
            if (_atlas == null)
            {
                _atlas = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { name = "BoxBatch", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                _mat.mainTexture = _atlas; _mat.SetInt("_ManualTex2SRGB", QualitySettings.activeColorSpace == ColorSpace.Linear ? 1 : 0);   // as IMGUI sets it _at.Clear(); _x = _y = _row = 0;
            }
            if (_at.ContainsKey(t)) return true;
            int w = t.width + Pad * 2, h = t.height + Pad * 2;
            if (_x + w > Side) { _x = 0; _y += _row; _row = 0; }
            if (_y + h > Side) return false;
            for (int y = 0; y < h; y++)   // with its edge pixels repeated around it: what clamping gave each texture on its own
                for (int x = 0; x < w; x++)
                    _atlas.SetPixel(_x + x, _y + y, t.GetPixel(Mathf.Clamp(x - Pad, 0, t.width - 1), Mathf.Clamp(y - Pad, 0, t.height - 1)));
            _atlas.Apply(false);
            _at[t] = new RectInt(_x + Pad, _y + Pad, t.width, t.height);
            _x += w; _row = Mathf.Max(_row, h);
            return true;
        }

        // A piece of `t` (texels from its top left) on `r` (GUI units).
        static void Quad(Texture2D t, Rect r, float u0, float v0, float u1, float v1)
        {
            var a = _at[t]; int i = _v.Count; Color32 c = GUI.color;
            float ua = (a.x + u0) / Side, ub = (a.x + u1) / Side, va = (a.yMax - v0) / Side, vb = (a.yMax - v1) / Side;
            _v.Add(new Vector3(r.x, r.y, 0)); _v.Add(new Vector3(r.xMax, r.y, 0));
            _v.Add(new Vector3(r.xMax, r.yMax, 0)); _v.Add(new Vector3(r.x, r.yMax, 0));
            _uv.Add(new Vector2(ua, va)); _uv.Add(new Vector2(ub, va)); _uv.Add(new Vector2(ub, vb)); _uv.Add(new Vector2(ua, vb));
            for (int k = 0; k < 4; k++) _c.Add(c);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2); _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        // Under the GUI.matrix the boxes were added with (Unity already has it set for the drawing).
        public static void Flush()
        {
            if (_t.Count == 0) return;
            if (_mesh == null) { _mesh = new Mesh { name = "BoxBatch", hideFlags = HideFlags.HideAndDontSave }; _mesh.MarkDynamic(); }
            _mesh.Clear(); _mesh.SetVertices(_v); _mesh.SetUVs(0, _uv); _mesh.SetColors(_c); _mesh.SetTriangles(_t, 0);
            _v.Clear(); _uv.Clear(); _c.Clear(); _t.Clear();
            if (_mat.SetPass(0)) Graphics.DrawMeshNow(_mesh, Matrix4x4.identity);
        }
    }
}
