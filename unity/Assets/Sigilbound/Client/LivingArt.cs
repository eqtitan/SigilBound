// The paintings on the mode cards (Battle and Trials pages) move: clouds, storm, firelight, moonlight, lava, wind. A card asks for its
// picture with Of() and gets a small texture that Tick() redraws with Shaders/SigilLivingArt.shader before the page is drawn, so
// the page draws it like any other picture (scrolling, fades and colours included). Null means: draw the still painting. That is
// also the way out whenever anything is missing (shader, mask) and with Reduce motion on. When: Core/LivingArtRules.cs.
// Cost: one quad per card on screen, 30 times a second at most, and nothing at all on other pages.
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public static class LivingArt
    {
        sealed class Card
        {
            public string Scene; public Texture2D Art; public Box Crop; public Color Mote; public int W, H;
            public RenderTexture Out; public bool Ready; public float Drawn = -10, Seen;
        }
        static readonly List<Card> _cards = new List<Card>();
        static Material _mat; static bool _looked;
        static readonly bool[] _begun = new bool[LivingArtRules.Scenes.Length + 1];   // passes drawn before
        static readonly int KMask = Shader.PropertyToID("_Mask"), KSky = Shader.PropertyToID("_Sky"), KCrop = Shader.PropertyToID("_Crop"),
            KT = Shader.PropertyToID("_T"), KFlash = Shader.PropertyToID("_Flash"), KTint = Shader.PropertyToID("_Tint");
        const float ForgetSecs = 1f;   // a card not drawn for this long gives its texture back

        static Material Mat
        {
            get
            {
                if (_looked) return _mat;
                _looked = true;
                var sh = Shader.Find("Sigilbound/LivingArt");
                if (sh != null && sh.isSupported) _mat = new Material(sh) { name = "LivingArt", hideFlags = HideFlags.HideAndDontSave };
                else Debug.LogWarning("SBLIVING no shader: the mode cards stay still");
                return _mat;
            }
        }
        static ArtLife Life(string scene) => LivingArtRules.Life(Quality.I != null ? Quality.I.Tier : 2, Motion.Moves, scene);

        // The moving picture for a card that shows this part of art in r (layout units, as Ui.Picture crops it), or null.
        public static Texture Of(string scene, Texture2D art, Rect r, float cx, float cy, float share, Color mote)
        {
            if (scene == null || art == null || Event.current.type != EventType.Repaint || Life(scene) == ArtLife.Still || Mat == null) return null;
            var crop = MenuLayout.Crop(r.width, r.height, art.width, art.height, cx, cy, share);
            var (w, h) = LivingArtRules.Size(r.width * Ui.Scale, r.height * Ui.Scale, crop.W * art.width, crop.H * art.height);
            Card c = null;
            foreach (var k in _cards) if (k.Scene == scene && k.Art == art && k.W == w && k.H == h) { c = k; break; }
            if (c == null) _cards.Add(c = new Card { Scene = scene, Art = art, W = w, H = h });
            c.Crop = crop; c.Mote = mote; c.Seen = Time.realtimeSinceStartup;
            return c.Ready && c.Out != null && c.Out.IsCreated() ? c.Out : null;
        }

        // Once a frame, before anything is drawn.
        public static void Tick()
        {
            if (_cards.Count == 0) return;
            float now = Time.realtimeSinceStartup; bool first = false;
            var active = RenderTexture.active;
            for (int i = _cards.Count - 1; i >= 0; i--)
            {
                var c = _cards[i]; var life = Life(c.Scene);
                if (now - c.Seen > ForgetSecs || life == ArtLife.Still || c.Art == null) { Free(c); _cards.RemoveAt(i); continue; }
                bool lost = c.Out == null || !c.Out.IsCreated();   // Android drops textures when the game is put away
                if (!lost && !LivingArtRules.Due(Motion.Now, c.Drawn)) continue;
                // A pass is compiled by the phone the first time it draws: one new pass a frame, the other cards wait as still paintings.
                int pass = life == ArtLife.Calm ? LivingArtRules.CalmPass : LivingArtRules.Pass(c.Scene); bool fresh = !_begun[pass];
                if (fresh && first) continue;
                if (lost && !Make(c)) continue;
                float t0 = Time.realtimeSinceStartup;
                Draw(c, pass);
                if (!fresh) continue;
                first = _begun[pass] = true;
                Debug.Log($"SBPERF living art {c.Scene} {c.W}x{c.H} first draw {(Time.realtimeSinceStartup - t0) * 1000:0.0} ms");
            }
            RenderTexture.active = active;
        }

        static bool Make(Card c)
        {
            Free(c);
            c.Out = new RenderTexture(c.W, c.H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = "living_" + c.Scene, useMipMap = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            return c.Out.Create();
        }
        static void Draw(Card c, int pass)
        {
            bool portrait = c.Scene == LivingArtRules.Portrait;
            var mask = portrait ? null : Skin.Tex(c.Scene + "_live"); var sky = LivingArtRules.HasSky(c.Scene) ? Skin.Tex(c.Scene + "_sky") : null;
            c.Drawn = Motion.Now;
            if (!portrait && mask == null || LivingArtRules.HasSky(c.Scene) && sky == null) { c.Ready = false; return; }
            var m = Mat;
            m.SetTexture(KMask, mask); m.SetTexture(KSky, sky);
            m.SetVector(KCrop, new Vector4(c.Crop.X, c.Crop.Y, c.Crop.W, c.Crop.H));
            m.SetFloat(KT, Motion.Now); m.SetFloat(KFlash, Access.FlashScale); m.SetColor(KTint, c.Mote);
            Graphics.Blit(c.Art, c.Out, m, pass);
            c.Ready = true;
        }
        static void Free(Card c)
        {
            c.Ready = false;
            if (c.Out != null) { c.Out.Release(); Object.Destroy(c.Out); c.Out = null; }
        }

        // For the film log: what is moving now.
        public static string Summary
        {
            get
            {
                var s = "living";
                foreach (var c in _cards) s += $" {c.Scene}={(c.Ready ? Life(c.Scene).ToString() : "still")}:{c.W}x{c.H}";
                return s;
            }
        }
    }
}
