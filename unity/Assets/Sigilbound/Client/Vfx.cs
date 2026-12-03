// Battle effects built in code: particle bursts, projectiles with trails,
// floating damage numbers, heal sparkles and camera shake.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Sigilbound.Core;

namespace Sigilbound.Client
{
    public sealed class Vfx : MonoBehaviour
    {
        public static Vfx I;
        Material _particleMat; Font _font; Camera _cam; Vector3 _camHome;

        public static Vfx Create(Camera cam)
        {
            var v = new GameObject("Vfx").AddComponent<Vfx>();
            v._cam = cam; v._camHome = cam.transform.position;
            v._particleMat = new Material(Shader.Find("Sprites/Default"));
            v._particleMat.mainTexture = SoftDot();
            v._font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            I = v;
            return v;
        }

        static Texture2D SoftDot()
        {
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f - 0.5f, n / 2f - 0.5f)) / (n / 2f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - d * d)));
                }
            t.Apply();
            return t;
        }

        ParticleSystem MakeSystem(Vector3 pos, Color color, int count, float speed, float size, float life, float gravity, bool sphere = true)
        {
            var go = new GameObject("fx");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed); main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.5f));
            main.gravityModifier = gravity; main.simulationSpace = ParticleSystemSimulationSpace.World; main.stopAction = ParticleSystemStopAction.Destroy;
            main.maxParticles = 200;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var sh = ps.shape; sh.shapeType = sphere ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Circle; sh.radius = 0.15f;
            if (!sphere) sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = _particleMat;
            ps.Play();
            return ps;
        }

        public void Burst(Vector3 pos, Color color, bool big)
        {
            MakeSystem(pos, color, big ? 40 : 20, big ? 5f : 3.2f, big ? 0.35f : 0.25f, 0.55f, 0.6f);
            MakeSystem(pos, Color.white, big ? 10 : 5, 1.5f, big ? 0.9f : 0.6f, 0.18f, 0f); // flash core
        }
        public void Heal(Vector3 pos) => StartCoroutine(Rise(pos, new Color(0.45f, 1f, 0.5f), 18));
        public void Buff(Vector3 pos, bool good) => StartCoroutine(Rise(pos, good ? new Color(1f, 0.85f, 0.4f) : new Color(0.75f, 0.45f, 1f), 10));
        public void Dissolve(Vector3 pos) => MakeSystem(pos, new Color(0.5f, 0.5f, 0.55f), 40, 1.6f, 0.3f, 1.2f, -0.3f);
        public void Cast(Vector3 pos, Color color) => MakeSystem(pos, color, 24, 1.2f, 0.3f, 0.7f, -0.6f, false);

        IEnumerator Rise(Vector3 pos, Color color, int n)
        {
            var ps = MakeSystem(pos + Vector3.down * 0.5f, color, n, 0.5f, 0.22f, 1.0f, -0.8f, false);
            yield return null;
        }

        public IEnumerator Projectile(Vector3 from, Vector3 to, Color color, float dur = 0.3f)
        {
            var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(orb.GetComponent<Collider>());
            orb.transform.localScale = Vector3.one * 0.28f;
            orb.GetComponent<Renderer>().sharedMaterial = CharacterView.Unlit(Color.Lerp(color, Color.white, 0.4f));
            var trail = orb.AddComponent<TrailRenderer>();
            trail.time = 0.25f; trail.startWidth = 0.25f; trail.endWidth = 0f;
            trail.sharedMaterial = _particleMat;
            trail.startColor = color; trail.endColor = new Color(color.r, color.g, color.b, 0);
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                orb.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                yield return null;
            }
            Destroy(orb);
        }

        public void Slash(Vector3 pos, Color color)
        {
            var go = new GameObject("slash");
            go.transform.position = pos;
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 12; lr.useWorldSpace = false; lr.sharedMaterial = _particleMat;
            lr.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.5f, 0.18f), new Keyframe(1, 0));
            lr.startColor = Color.white; lr.endColor = color;
            float rot = Random.Range(-30f, 30f);
            for (int i = 0; i < 12; i++)
            {
                float a = Mathf.Lerp(-1.1f, 1.1f, i / 11f);
                lr.SetPosition(i, Quaternion.Euler(0, 0, rot) * new Vector3(Mathf.Sin(a) * 0.7f, Mathf.Cos(a) * 0.7f - 0.4f, 0));
            }
            go.transform.rotation = _cam.transform.rotation;
            StartCoroutine(FadeLine(lr, 0.22f));
        }
        IEnumerator FadeLine(LineRenderer lr, float dur)
        {
            Color s = lr.startColor, e = lr.endColor;
            for (float k = 0; k < 1; k += Time.deltaTime / dur)
            {
                lr.startColor = new Color(s.r, s.g, s.b, 1 - k); lr.endColor = new Color(e.r, e.g, e.b, 1 - k);
                yield return null;
            }
            Destroy(lr.gameObject);
        }

        // Floating numbers (art review M3): placed in screen space above the unit's head tag (Core NumberLayout),
        // with a little random spread, stacked upward when several pop at once, and kept on screen for their whole
        // rise. Drawn on top of everything (no depth test) with a dark drop shadow; a WEAK!/RESIST tag is its own
        // smaller line under the number, in its own colour, so it stays readable over any background.
        // anchor: the head-tag point in the world (BattleController.NumberAnchor). Reduce motion: no rise, a fade only.
        sealed class Num
        {
            public Transform T; public TextMesh Main, Shadow, Tag, TagShadow; public NumBox Box; public float Depth, Rise, Age, Life, Up; public Color C, TagC;
            // MOCKUP (-sbMockup): a dark outline all round (four offset copies) and the WEAK / RESIST tag beside the number.
            public TextMesh[] OutMain, OutTag; public bool Side; public float MainW, TagW, AX, AY, H;   // AX, AY: the anchor in pixels (round 5 orphan check)
        }
        const float MockTagK = 0.5f, MockTagGap = 0.25f;   // tag height and gap, in number heights
        readonly List<Num> _nums = new List<Num>();
        Material _numMat;
        const float NumPx = 34f;           // a normal number's height at Ui.Scale 1 (pixels)
        // The units' name plates in screen pixels (y up, like NumberLayout), set by BattleController each repaint:
        // numbers never start on one (PLAN step 137).
        public readonly List<NumBox> Plates = new List<NumBox>();
        // The battle HUD's bottom (round pill) in pixels from the top, set by BattleController; numbers stay below it.
        public float TopPx;
        // Numbers on screen now that sit on a plate (the smoke tour's SBPLATES line).
        public int LiveNumbers => _nums.Count;   // MOCKUP tour: numbers on screen now
        // MOCKUP round 5: numbers that sit far from the unit they belong to: more than 150 px sideways beyond their own half
        // width, or more than 150 px outside the band from their start (AboveTag) to the end of their rise.
        public int Orphans()
        {
            int k = 0;
            foreach (var n in _nums)
            {
                if (n.T == null) continue;
                float dx = Mathf.Abs((float)n.Box.X - n.AX) - (float)n.Box.W / 2, dy = (float)n.Box.Y + n.Up - n.AY;
                float hi = (float)(Core.NumberLayout.AboveTag + Core.NumberLayout.Rise + 1) * n.H;
                if (dx > 150 || dy > hi + 150 || dy < -150) k++;
            }
            return k;
        }
        public int NumbersOnPlates()
        {
            var live = new List<NumBox>(_nums.Count);
            foreach (var n in _nums) if (n.T != null) live.Add(new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H));
            return Core.NumberLayout.OnPlates(live, Plates);
        }

        public void Number(Vector3 anchor, string text, Color color, float size = 1f, string tag = null, Color? tagColor = null)
        {
            if (_cam == null) return;
            var sp = _cam.WorldToScreenPoint(anchor);
            if (sp.z <= 0.1f) return;
            if (_numMat == null)
            {
                _numMat = new Material(_font.material) { name = "NumberOnTop" };
                _numMat.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always); // never hidden behind a body
            }
            if (Mockup.On && tag != null) tag = tag.TrimEnd('!');
            float h = NumPx * Ui.ShortScale * size;   // the short side in both orientations (UI_LAYOUT.md rule 2): portrait drew them 25% bigger
            float rise = Access.ReduceMotion ? 0f : (float)Core.NumberLayout.Rise * h;
            float th = string.IsNullOrEmpty(tag) ? 0 : Mathf.Max(h * 0.62f, 20f * Ui.ShortScale); // the tag line
            float boxH = h + th;
            var live = new List<NumBox>(_nums.Count);
            foreach (var n in _nums) live.Add(new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H)); // where each is now (they all rise at one speed)
            double w = System.Math.Max(Core.NumberLayout.Width(text, h), string.IsNullOrEmpty(tag) ? 0 : Core.NumberLayout.Width(tag, th));
            bool side = Mockup.On;   // MOCKUP: the tag sits beside the number, one row
            float mainW = (float)Core.NumberLayout.Width(text, h), tagW = 0;
            if (side)
            {
                th = string.IsNullOrEmpty(tag) ? 0 : Mathf.Max(h * MockTagK, 15f * Ui.ShortScale);
                tagW = th > 0 ? (float)Core.NumberLayout.Width(tag, th) : 0;
                // Round 2: "Turn Meter -15%" and "1,284 WEAK" piled up. The outlined glyphs run past the estimated box, so
                // the box that stacking uses is padded (30% taller, 15% wider) and words get their own full row.
                boxH = h * 1.3f; w = (mainW + (th > 0 ? h * MockTagGap + tagW : 0)) * 1.15f;
            }
            float top = Mathf.Max(Screen.height * 0.12f, TopPx); // the header, turn-order bar and round pill
            IList<NumBox> avoid = Plates;
            if (side)
            {
                // MOCKUP round 4: a number must stay off the bars for its whole rise, not only where it starts (two heal
                // numbers rose into bars), so each bar blocks the band below it that a rising number would cross.
                var swept = new List<NumBox>(Plates.Count);
                foreach (var p in Plates) swept.Add(new NumBox(p.X, p.Y - rise / 2, p.W, p.H + rise));
                avoid = swept;
                // The same status word on several units in one instant ("Turn Meter +25%" on four allies) is ONE line,
                // re-placed above the whole group.
                int letters = 0; foreach (char ch in text) if (char.IsLetter(ch)) letters++;
                bool word = tag == null && letters >= 3 && !text.StartsWith("CRIT");
                if (word && _words.TryGetValue(text, out var g) && g.num.T != null && Time.time - g.t < 0.3f)
                {
                    g.anchors.Add(new Vector2(sp.x, sp.y));
                    float gx = 0, gy = float.MinValue; foreach (var a in g.anchors) { gx += a.x; gy = Mathf.Max(gy, a.y); }
                    gx /= g.anchors.Count;
                    var others = new List<NumBox>(_nums.Count);
                    foreach (var n in _nums) if (n != g.num) others.Add(new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H));
                    g.num.Box = Core.NumberLayout.Place(gx, gy, w, boxH, others, Screen.width, Screen.height, top, rise, 0, avoid);
                    g.num.AX = gx; g.num.AY = gy;
                    Place(g.num, h, th);
                    return;
                }
                if (word) _pendingWord = text; else _pendingWord = null;
            }
            var box = Core.NumberLayout.Place(sp.x, sp.y, w, boxH, live, Screen.width, Screen.height, top, rise, Random.Range(-1f, 1f), avoid);

            var go = new GameObject("num");
            var num = new Num { T = go.transform, Box = box, Depth = sp.z, Rise = rise, Life = 0.95f, C = color, TagC = tagColor ?? color, AX = sp.x, AY = sp.y, H = h };
            num.Shadow = Line(go.transform, text, 100); num.Main = Line(go.transform, text, 101);
            if (th > 0) { num.TagShadow = Line(go.transform, tag, 100); num.Tag = Line(go.transform, tag, 101); }
            if (side)
            {
                num.Side = true; num.MainW = mainW; num.TagW = tagW;
                num.OutMain = new TextMesh[4]; for (int i = 0; i < 4; i++) num.OutMain[i] = Line(go.transform, text, 100);
                if (th > 0) { num.OutTag = new TextMesh[4]; for (int i = 0; i < 4; i++) num.OutTag[i] = Line(go.transform, tag, 100); }
            }
            _nums.Add(num);
            if (side && _pendingWord != null) _words[_pendingWord] = (num, Time.time, new List<Vector2> { new Vector2(sp.x, sp.y) });
            Place(num, h, th);
            StartCoroutine(Float(num, h, th));
        }
        readonly Dictionary<string, (Num num, float t, List<Vector2> anchors)> _words = new Dictionary<string, (Num, float, List<Vector2>)>();
        string _pendingWord;
        public int LiveHeals { get { int k = 0; foreach (var n in _nums) if (n.Main != null && n.Main.text.StartsWith("+")) k++; return k; } }   // MOCKUP tour

        // MOCKUP: the width in metres of a bold text line WorldText draws lineH metres tall (the font's real advances).
        public static float TextWidth(string text, float lineH)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font.RequestCharactersInTexture(text, 64, FontStyle.Bold);
            float adv = 0;
            foreach (char ch in text) if (font.GetCharacterInfo(ch, out var ci, 64, FontStyle.Bold)) adv += ci.advance; else adv += 32;
            return adv * lineH / 64f * 1.04f;
        }

        // MOCKUP: a depth-tested text line in the world (the Friends works board), lineH metres tall.
        public static TextMesh WorldText(Transform parent, string text, Vector3 localPos, float lineH, Color c, FontStyle fs, TextAnchor anchor)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("line"); go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font; tm.text = text; tm.fontSize = 64; tm.fontStyle = fs; tm.color = c;
            tm.anchor = anchor; tm.alignment = TextAlignment.Left;
            tm.characterSize = lineH * 10f / 64f;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        TextMesh Line(Transform parent, string text, int order)
        {
            var go = new GameObject(order == 100 ? "shadow" : "text"); go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font; tm.text = text; tm.fontSize = 64; tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = _numMat; r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return tm;
        }

        // Puts the number's lines at its box (plus the rise so far), sized to stay the same on screen.
        void Place(Num n, float h, float th)
        {
            float worldPerPx = 2f * n.Depth * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
            float up = n.Up = n.Rise * Mathf.Clamp01(n.Age / n.Life); // a steady rise: numbers stacked together keep their gaps
            float cx = (float)n.Box.X, cy = (float)n.Box.Y + up, top = cy + (float)n.Box.H / 2;
            var rot = _cam.transform.rotation;
            void Set(TextMesh tm, float px, float x, float y, bool shadow)
            {
                if (tm == null) return;
                float off = shadow ? Mathf.Max(1.5f, px * 0.07f) : 0;
                tm.transform.position = _cam.ScreenToWorldPoint(new Vector3(x + off, y - off, n.Depth));
                tm.transform.rotation = rot;
                tm.characterSize = px * worldPerPx * 10f / tm.fontSize / 0.92f; // TextMesh line height ~ fontSize x characterSize / 10
            }
            if (n.Side)
            {
                // MOCKUP: number on the left of the box, the tag beside it on the right (baseline-ish aligned), each with a
                // four-way dark outline plus the drop shadow.
                float total = n.MainW + (n.TagW > 0 ? h * MockTagGap + n.TagW : 0), mx = cx - total / 2 + n.MainW / 2, my = top - h / 2;
                float tx = cx + total / 2 - n.TagW / 2, ty = my - (h - th) * 0.3f;
                void Outline(TextMesh[] o, float px, float x, float y)
                {
                    if (o == null) return;
                    float d = Mathf.Max(1.5f, px * 0.06f);
                    for (int i = 0; i < 4; i++)
                    {
                        Set(o[i], px, x + (i % 2 == 0 ? -d : d), y + (i < 2 ? -d : d), false);
                    }
                }
                Outline(n.OutMain, h, mx, my); Set(n.Shadow, h, mx, my, true); Set(n.Main, h, mx, my, false);
                Outline(n.OutTag, th, tx, ty); Set(n.TagShadow, th, tx, ty, true); Set(n.Tag, th, tx, ty, false);
                return;
            }
            Set(n.Shadow, h, cx, top - h / 2, true); Set(n.Main, h, cx, top - h / 2, false);
            Set(n.TagShadow, th, cx, top - h - th / 2, true); Set(n.Tag, th, cx, top - h - th / 2, false);
        }

        IEnumerator Float(Num n, float h, float th)
        {
            for (n.Age = 0; n.Age < n.Life && n.T != null; n.Age += Time.deltaTime)
            {
                float k = n.Age / n.Life, a = k < 0.65f ? 1 : 1 - (k - 0.65f) / 0.35f;
                Place(n, h, th);
                Color C(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
                n.Main.color = C(n.C, a); n.Shadow.color = new Color(0.04f, 0.02f, 0.06f, a * 0.85f);
                if (n.Tag != null) { n.Tag.color = C(n.TagC, a); n.TagShadow.color = new Color(0.04f, 0.02f, 0.06f, a * 0.9f); }
                if (n.OutMain != null) foreach (var o in n.OutMain) o.color = new Color(0.03f, 0.02f, 0.05f, a * 0.95f);
                if (n.OutTag != null) foreach (var o in n.OutTag) o.color = new Color(0.03f, 0.02f, 0.05f, a * 0.95f);
                yield return null;
            }
            _nums.Remove(n);
            if (n.T != null) Destroy(n.T.gameObject);
        }

        // Settings > Screen shake: full | reduced | off.
        public static System.Func<string> ShakeSetting;
        public void Shake(float intensity = 0.12f)
        {
            string s = ShakeSetting?.Invoke() ?? "full";
            if (s == "off") return;
            StartCoroutine(ShakeRoutine(s == "reduced" ? intensity * 0.4f : intensity));
        }
        // Time-based, so it looks the same at 30, 60 and 120 fps: a smooth noise offset sampled at a fixed
        // 28 Hz of shake (not a new random jump every rendered frame) that fades over `dur`. It is an
        // OFFSET (ShakeOffset) the Arena's camera rig adds, so shakes, the breathing tilt and cinematic
        // cameras never fight over the camera transform.
        public static Vector3 ShakeOffset;
        static readonly List<Vector3> _shakes = new List<Vector3>();
        public void ShakeLong(float intensity, float dur)
        {
            string s = ShakeSetting?.Invoke() ?? "full";
            if (s == "off") return;
            StartCoroutine(ShakeRoutine(s == "reduced" ? intensity * 0.4f : intensity, dur));
        }
        IEnumerator ShakeRoutine(float intensity, float dur = 0.22f)
        {
            float seed = Random.value * 100f; int slot = _shakes.Count; _shakes.Add(Vector3.zero);
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = t / dur, f = (seed + t) * 28f;
                var n = new Vector3(Mathf.PerlinNoise(f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, f) - 0.5f, Mathf.PerlinNoise(f, f * 0.5f) - 0.5f) * 2f;
                if (slot < _shakes.Count) _shakes[slot] = n * intensity * (1 - k);
                Sum();
                yield return null;
            }
            if (slot < _shakes.Count) _shakes[slot] = Vector3.zero;
            if (_shakes.TrueForAll(v => v == Vector3.zero)) _shakes.Clear();
            Sum();
        }
        static void Sum() { var o = Vector3.zero; foreach (var v in _shakes) o += v; ShakeOffset = o; }
    }
}
