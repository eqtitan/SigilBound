// Painted hero card portraits (owner request: Grok Imagine art). Optional: Resources/Portraits/portrait_<id>
// (made with Tools~/skin/portrait.py). Heroes without one keep today's look everywhere.
using System.Collections.Generic;
using UnityEngine;

namespace Sigilbound.Client
{
    public static class Portraits
    {
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            if (!_tex.TryGetValue(heroId, out var t)) { t = Resources.Load<Texture2D>("Portraits/portrait_" + heroId); _tex[heroId] = t; }
            return t;
        }

        // The face: a square from the top-middle of the 3:4 portrait, in a rarity-coloured frame.
        public static bool Thumb(Rect r, string heroId, Color frame)
        {
            var t = Get(heroId); if (t == null) return false;
            Ui.Round(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), frame, null, 6);
            GUI.DrawTextureWithTexCoords(r, t, new Rect(0.12f, 0.38f, 0.76f, 0.57f));
            return true;
        }

        // The face in a circle, soft at the edge (a chapter's stages). Baked once per hero, one a frame at most: reading a picture back
        // makes the frame wait. Until then, and without a picture, false.
        static readonly Dictionary<string, Texture2D> _round = new Dictionary<string, Texture2D>();
        static int _roundFrame;
        const int RoundPx = 144;
        public static bool Round(Rect r, string heroId, float dim = 1)
        {
            if (!_round.TryGetValue(heroId ?? "", out var o) || o == null)
            {
                var t = Get(heroId); if (t == null || Event.current.type != EventType.Repaint || (_roundFrame == Time.frameCount && !App.InShots)) return false;
                _roundFrame = Time.frameCount; _round[heroId] = o = Bake(t);
            }
            if (Event.current.type != EventType.Repaint) return true;
            var was = GUI.color; GUI.color = new Color(was.r * dim, was.g * dim, was.b * dim, was.a);
            GUI.DrawTexture(r, o); GUI.color = was;
            return true;
        }
        static Texture2D Bake(Texture2D t)
        {
            var rt = RenderTexture.GetTemporary(RoundPx, RoundPx, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var was = RenderTexture.active;
            Graphics.Blit(t, rt, new Vector2(0.76f, 0.57f), new Vector2(0.12f, 0.38f));
            RenderTexture.active = rt; var o = new Texture2D(RoundPx, RoundPx, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "round_" + t.name };
            o.ReadPixels(new Rect(0, 0, RoundPx, RoundPx), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            var px = o.GetPixels32(); const float c = (RoundPx - 1) / 2f;
            for (int y = 0; y < RoundPx; y++) for (int x = 0; x < RoundPx; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (RoundPx / 2f); int k = y * RoundPx + x; var p = px[k];
                float rim = 1 - 0.45f * Mathf.SmoothStep(0, 1, (d - 0.72f) / 0.28f);   // darker toward the edge, so the face sits in its ring
                px[k] = new Color32((byte)(p.r * rim), (byte)(p.g * rim), (byte)(p.b * rim), (byte)(255 * Mathf.Clamp01((1 - d) * RoundPx / 2f)));
            }
            o.SetPixels32(px); o.Apply(true, true);
            return o;
        }

        // The whole card (3:4), framed.
        public static bool Card(Rect r, string heroId, Color frame) => Card(r, Get(heroId), frame);
        public static bool Card(Rect r, Texture2D t, Color frame)
        {
            if (t == null) return false;
            Ui.Round(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), frame, null, 10);
            GUI.DrawTexture(r, t, ScaleMode.ScaleAndCrop);
            return true;
        }
    }
}
