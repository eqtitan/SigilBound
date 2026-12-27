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
        // The battle's lookup: a number anchor (world) -> its unit's height on screen in pixels, 0 when none (BattleController).
        public System.Func<Vector3, float> UnitPx;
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
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = _particleMat; FxBudget.Admit(r);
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
            go.transform.rotation = _cam.transform.rotation; FxBudget.Admit(lr);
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

        // Floating numbers (art review M3; owner-approved battle layout 2026-12-03): placed in screen space on the hit unit
        // (Core NumberLayout.PlaceBattle: near its anchor, off every bar for the whole rise, stacked when several pop at
        // once) and kept on screen for their whole rise. Drawn on top of everything (no depth test) with a dark outline all
        // round and a drop shadow; a WEAK / RESIST tag sits beside the number in its own colour. The same status word on
        // several units in one instant ("Turn Meter +25%" on four allies) is one line over the group.
        // anchor: the hit unit's upper body in the world (BattleController.NumberAnchor). Reduce motion: no rise, a fade only.
        sealed class Num
        {
            public Transform T; public TextMesh Main, Shadow, Tag, TagShadow; public TextMesh[] OutMain, OutTag;
            public NumBox Box; public float Depth, Rise, Age, Life, Up, MainW, TagW, AX, AY, H, Th, Lift, UnitPx; public Color C, TagC;
            public bool Word;   // a status word: its own slot above the numbers (NumberLayout.WordLift)
            public Vector3 W;   // its anchor in the world: re-projected when its bar moves under it (KeepOffBars)
            // Held back (stage 15 QA S4-3: 60 of 35,040 stress-test numbers were dropped when a moved bar left them no spot):
            // hidden, its life not started, tried again every frame (KeepOffBars) until a spot frees, for at most HoldMax.
            public bool Held; public float Waited, Rise0;
        }
        const float HoldMax = 0.8f;   // seconds a held number waits for a spot (the crowd placed with it has ~0.64 s left) before it goes
        readonly List<Num> _nums = new List<Num>();
        Material _numMat;
        const float NumPx = 34f;           // a normal number's height at Ui.Scale 1 (pixels)
        const float TagK = 0.5f, TagGap = 0.25f;   // the tag's height and its gap from the number, in number heights
        // The units' bars in screen pixels (y up, like NumberLayout), set by BattleController each repaint: numbers never
        // sit on one.
        public readonly List<NumBox> Plates = new List<NumBox>();
        public readonly List<NumBox> StillPlates = new List<NumBox>();   // the bars of units standing at their spots (the rule's count)
        // The units' bodies in the same pixels: measured only (SBNUM). Keeping numbers off bodies (review E6) was taken out of
        // the effects branch: its offline placement put 69 of 72 real-build numbers on a body (L404); a follow-up works from SBNUM.
        public readonly List<NumBox> Bodies = new List<NumBox>();
        // The shots tour's log (SBNUM): every number that touches a body or bar, and every number while TraceAll (staged shots).
        public static System.Action<string> Trace; public static bool TraceAll;
        // The battle HUD's bottom in pixels from the top, set by BattleController; numbers stay below it.
        public float TopPx;
        public int LiveNumbers => _nums.Count;
        // Removes every floating number now on screen (the shots tour, before a staged shot: only what it stages is measured).
        public void ClearNumbers()
        {
            foreach (var n in _nums) if (n.T != null) Destroy(n.T.gameObject);
            _nums.Clear();
        }
        // Numbers on screen now that sit on a bar (SBPLATES, SBLAYOUT).
        public int NumbersOnPlates()
        {
            var live = new List<NumBox>(_nums.Count);
            foreach (var n in _nums) if (n.T != null && !n.Held) live.Add(new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H));
            return Core.NumberLayout.OnPlates(live, Plates);
        }
        // Bars move after a number is placed (the camera backs off at a battle's start, a bar finds new room when a model
        // loads): a number its bar now covers is placed again from its anchor (Core NumberLayout.Reflow); when no spot is left
        // it is held back, hidden with its life not started, and placed from the start as soon as one frees (S4-3).
        // BattleController calls this right after it sets Plates, before it counts NumbersOnStillBars,
        // so the count no longer depends on frame timing (stage 15 gate, run 47433832882, L163).
        public void KeepOffBars()
        {
            if (_cam == null || Plates.Count == 0) return;
            for (int i = _nums.Count - 1; i >= 0; i--)
            {
                var n = _nums[i];
                if (n.T == null) continue;
                float k = n.Held ? 0 : Mathf.Clamp01(n.Age / n.Life);
                if (!n.Held && !Core.NumberLayout.OnBars(new NumBox(n.Box.X, n.Box.Y + n.Rise * k, n.Box.W, n.Box.H), n.Rise * (1 - k), Plates)) continue;
                var sp = _cam.WorldToScreenPoint(n.W);
                if (sp.z > 0.1f) { n.AX = sp.x; n.AY = sp.y; }
                _live.Clear(); foreach (var o in _nums) if (o != n && o.T != null && !o.Held) _live.Add(new NumBox(o.Box.X, o.Box.Y + o.Up, o.Box.W, o.Box.H));
                var box = n.Box; double rise = n.Rise;
                if (n.Held)
                {
                    // A held number is placed afresh from its anchor (its box is not a spot yet), smaller if it must be.
                    Core.NumberLayout.PlacingUnitPx = n.UnitPx;
                    box = Core.NumberLayout.PlaceBattle(n.AX, n.AY + n.Lift, n.Box.W, n.Box.H, _live, Screen.width, Screen.height, TopBand, n.Rise0, 0, Plates, out rise, out double sk, out bool ok);
                    if (!ok) continue;
                    if (sk < 1) { float f = (float)sk; n.H *= f; n.Th *= f; n.MainW *= f; n.TagW *= f; }
                    n.Box = box; n.Rise = (float)rise; n.Held = false; n.Age = 0;
                    Place(n, n.H, n.Th);
                    continue;
                }
                Core.NumberLayout.PlacingUnitPx = n.UnitPx;
                if (!Core.NumberLayout.Reflow(ref box, ref rise, k, n.AX, n.AY + n.Lift, _live, Screen.width, Screen.height, TopBand, Plates))
                {
                    n.Held = true; n.Waited = 0; n.Age = 0; n.Up = 0;   // held back, not dropped; Float hides it and ends it after HoldMax
                    n.Box = new NumBox(n.AX, n.AY + n.Lift, n.Box.W, n.Box.H);
                    continue;
                }
                n.Box = box; n.Rise = (float)rise;
                Place(n, n.H, n.Th);
            }
        }
        float TopBand => Mathf.Max(Screen.height * 0.12f, TopPx);

        // The numbers on screen as obstacles for a new one: numbers of the same kind where they are now, the other kind (words
        // for a number, numbers for a word) as the whole band they still have to rise through.
        void LiveFor(bool word, Num except)
        {
            _live.Clear();
            foreach (var n in _nums)
            {
                if (n == except || n.T == null || n.Held) continue;
                var now = new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H);
                _live.Add(n.Word == word ? now : Core.NumberLayout.Swept(now, n.Rise * (1 - Mathf.Clamp01(n.Age / n.Life))));
            }
        }
        readonly List<NumBox> _otherKind = new List<NumBox>();
        // Whether a word box (with its rise) would cross a number's remaining band: then it is not drawn (never overlapping).
        bool CrossesNumbers(NumBox b, double rise, Num except)
        {
            _otherKind.Clear();
            foreach (var n in _nums)
                if (n != except && n.T != null && !n.Word && !n.Held)
                    _otherKind.Add(Core.NumberLayout.Swept(new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H), n.Rise * (1 - Mathf.Clamp01(n.Age / n.Life))));
            return Core.NumberLayout.OnBars(b, rise, _otherKind);
        }

        // A number follows the point it was placed for when the camera moves (the Titan's cinematic camera: "174 RESIST" floated
        // in empty sky, build 715) and is hidden while that point is off screen or behind the camera.
        bool Follow(Num n)
        {
            var sp = _cam.WorldToScreenPoint(n.W);
            if (sp.z <= 0.1f || sp.x < 0 || sp.x > Screen.width || sp.y < 0 || sp.y > Screen.height) return false;
            float dx = sp.x - n.AX, dy = sp.y - n.AY;
            if (Mathf.Abs(dx) + Mathf.Abs(dy) > 0.5f) { n.Box = new NumBox(n.Box.X + dx, n.Box.Y + dy, n.Box.W, n.Box.H); n.AX = sp.x; n.AY = sp.y; }
            n.Depth = sp.z;
            return true;
        }
        public int NumbersOnStillBars()
        {
            var live = new List<NumBox>(_nums.Count);
            foreach (var n in _nums) if (n.T != null && !n.Held) live.Add(new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H));
            return Core.NumberLayout.OnPlates(live, StillPlates);
        }
        // Numbers on screen now that sit far from the unit they belong to (SBLAYOUT; Core NumberLayout.Orphan). A status word
        // is measured from its own slot (AY + Lift), the anchor it was placed from; from the bare AY a word stacked in its slot
        // read as an orphan (#121 build, 2000x923 battle-wide).
        public int Orphans()
        {
            int k = 0;
            foreach (var n in _nums)
                if (n.T != null && !n.Held && Core.NumberLayout.Orphan(new NumBox(n.Box.X, n.Box.Y + n.Up, n.Box.W, n.Box.H), n.AX, n.AY + n.Lift, n.Box.H, n.UnitPx)) k++;
            return k;
        }
        public int LiveHeals { get { int k = 0; foreach (var n in _nums) if (n.Main != null && n.Main.text.StartsWith("+")) k++; return k; } }

        readonly Dictionary<string, (Num num, float t, List<Vector2> anchors)> _words = new Dictionary<string, (Num, float, List<Vector2>)>();
        readonly List<NumBox> _live = new List<NumBox>();

        public void Number(Vector3 anchor, string text, Color color, float size = 1f, string tag = null, Color? tagColor = null)
        {
            if (_cam == null) return;
            text = Loc.Show(text); if (tag != null) tag = Loc.Show(tag);   // floating words are text too (Core/Loc.cs; English unchanged)
            var sp = _cam.WorldToScreenPoint(anchor);
            if (sp.z <= 0.1f) return;
            if (_numMat == null)
            {
                _numMat = new Material(_font.material) { name = "NumberOnTop" };
                _numMat.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always); // never hidden behind a body
            }
            if (tag != null) tag = tag.TrimEnd('!');
            float h = NumPx * Ui.ShortScale * size;   // the short side in both orientations (UI_LAYOUT.md rule 2)
            // Never much bigger than its unit: portrait units are small, so a number sized from the short side outgrew them and
            // its stack climbed into the scenery (stage 16 QA, 20:9 portrait). UnitPx is the battle's lookup (0 = unknown).
            float upx = UnitPx != null ? UnitPx(anchor) : 0f;
            if (upx > 0) h = Mathf.Min(h, upx * (float)Core.NumberLayout.UnitShare * size);
            float rise = Access.ReduceMotion ? 0f : (float)Core.NumberLayout.Rise * h;
            float th = string.IsNullOrEmpty(tag) ? 0 : Mathf.Max(h * TagK, 15f * Ui.ShortScale);
            float mainW = (float)Core.NumberLayout.Width(text, h), tagW = th > 0 ? (float)Core.NumberLayout.Width(tag, th) : 0;
            // The outlined glyphs run past the estimated box, so the box used for stacking is padded (30% taller, 8% wider).
            float boxH = h * 1.3f; double w = (mainW + (th > 0 ? h * TagGap + tagW : 0)) * 1.08f;
            float top = TopBand;
            bool word = Core.NumberLayout.IsWord(text, tag);
            if (word && _words.TryGetValue(text, out var g) && g.num.T != null && !g.num.Held && Time.time - g.t < Core.NumberLayout.MergeWindow)
            {
                // The same word again in one instant: one line, re-placed over the whole group.
                g.anchors.Add(new Vector2(sp.x, sp.y));
                float gx = 0, gy = float.MinValue; foreach (var a in g.anchors) { gx += a.x; gy = Mathf.Max(gy, a.y); }
                gx /= g.anchors.Count;
                LiveFor(true, g.num);
                // At its drawn size, in the word slot; when the group has no spot off the bars and the numbers it keeps the one it has.
                float gl = (float)Core.NumberLayout.WordLift(g.num.Box.H);
                Core.NumberLayout.PlacingUnitPx = g.num.UnitPx;
                var gb = Core.NumberLayout.PlaceBattle(gx, gy + gl, g.num.Box.W, g.num.Box.H, _live, Screen.width, Screen.height, top, g.num.Rise, 0, Plates, out double gr, out _, out bool gShow);
                if (gShow && !CrossesNumbers(gb, gr, g.num)) { g.num.Box = gb; g.num.Rise = (float)gr; g.num.AX = gx; g.num.AY = gy; g.num.Lift = gl; }
                Place(g.num, h, th);
                return;
            }
            LiveFor(word, null);
            float lift = word ? (float)Core.NumberLayout.WordLift(boxH) : 0;   // a status word starts in its own slot above the numbers
            Core.NumberLayout.PlacingUnitPx = upx;
            var box = Core.NumberLayout.PlaceBattle(sp.x, sp.y + lift, w, boxH, _live, Screen.width, Screen.height, top, rise, word ? 0 : Random.Range(-1f, 1f), Plates, out double riseUsed, out double shrink, out bool show);
            if (!show && word) return;   // no spot off the bars near its unit: not drawn rather than drawn on a bar (stage 15 gate)
            // A number with no spot yet is held back (hidden, life not started) at full size and placed by KeepOffBars when one
            // frees (S4-3).
            if (!show) { shrink = 1; box = new NumBox(sp.x, sp.y + lift, w, boxH); riseUsed = rise; }
            if (word && CrossesNumbers(box, riseUsed, null)) return;   // a word never lies across a number (build 715)
            if (shrink < 1) { float k = (float)shrink; h *= k; th *= k; mainW *= k; tagW *= k; }   // drawn smaller to fit between the bars (candidate 3)
            if (Trace != null)
            {
                // SBNUM: what each number's line (number and tag, whole rise) overlaps in the real build. A measurement, not a gate.
                var sw = Core.NumberLayout.Swept(box, riseUsed); int onBody = 0, onBar = 0;
                foreach (var o in Bodies) if (sw.Overlaps(o)) onBody++;
                foreach (var o in Plates) if (sw.Overlaps(o)) onBar++;
                if (TraceAll || onBody > 0 || onBar > 0)
                    Trace($"SBNUM \"{text}{(string.IsNullOrEmpty(tag) ? "" : " " + tag)}\" show={show} at=({box.X:0},{box.Y:0}) {box.W:0}x{box.H:0} rise={riseUsed:0} scale={shrink:0.00} onBody={onBody} onBar={onBar} bodies={Bodies.Count}");
            }

            var go = new GameObject("num");
            var num = new Num { T = go.transform, Box = box, Depth = sp.z, Rise = (float)riseUsed, Life = 0.95f, C = color, TagC = tagColor ?? color,
                                MainW = mainW, TagW = tagW, AX = sp.x, AY = sp.y, H = h, Th = th, W = anchor, Word = word, Lift = lift, Rise0 = rise, UnitPx = upx };
            num.OutMain = new TextMesh[4]; for (int i = 0; i < 4; i++) num.OutMain[i] = Line(go.transform, text, 99);
            num.Shadow = Line(go.transform, text, 100); num.Main = Line(go.transform, text, 101);
            if (th > 0)
            {
                num.OutTag = new TextMesh[4]; for (int i = 0; i < 4; i++) num.OutTag[i] = Line(go.transform, tag, 99);
                num.TagShadow = Line(go.transform, tag, 100); num.Tag = Line(go.transform, tag, 101);
            }
            num.Held = !show;
            _nums.Add(num);
            if (word) _words[text] = (num, Time.time, new List<Vector2> { new Vector2(sp.x, sp.y) });
            Place(num, h, th);
            StartCoroutine(Float(num, h, th));
        }

        TextMesh Line(Transform parent, string text, int order)
        {
            var go = new GameObject(order == 101 ? "text" : "shadow"); go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font; tm.text = text; tm.fontSize = 64; tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = _numMat; r.sortingOrder = order;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return tm;
        }

        // Puts the number's lines at its box (plus the rise so far), sized to stay the same on screen: the number on the
        // left, the tag beside it on the right, each with a four-way dark outline and the drop shadow.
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
            void Outline(TextMesh[] o, float px, float x, float y)
            {
                if (o == null) return;
                float d = Mathf.Max(1.5f, px * 0.06f);
                for (int i = 0; i < 4; i++) Set(o[i], px, x + (i % 2 == 0 ? -d : d), y + (i < 2 ? -d : d), false);
            }
            float total = n.MainW + (n.TagW > 0 ? h * TagGap + n.TagW : 0), mx = cx - total / 2 + n.MainW / 2, my = top - (float)n.Box.H / 2;
            float tx = cx + total / 2 - n.TagW / 2, ty = my - (h - th) * 0.3f;
            Outline(n.OutMain, h, mx, my); Set(n.Shadow, h, mx, my, true); Set(n.Main, h, mx, my, false);
            Outline(n.OutTag, th, tx, ty); Set(n.TagShadow, th, tx, ty, true); Set(n.Tag, th, tx, ty, false);
        }

        IEnumerator Float(Num n, float h, float th)
        {
            for (n.Age = 0; n.Age < n.Life && n.T != null; n.Age += Time.deltaTime)
            {
                if (n.Held) { n.Age = 0; n.Waited += Time.deltaTime; if (n.Waited > HoldMax) break; }   // waiting for a spot (KeepOffBars)
                float k = n.Age / n.Life, a = n.Held ? 0 : k < 0.65f ? 1 : 1 - (k - 0.65f) / 0.35f;
                if (!Follow(n)) a = 0;   // its unit is off screen (a cinematic camera): hidden, not floating in the sky
                Place(n, n.H, n.Th);   // its own size: a held number placed later may be drawn smaller (KeepOffBars)
                Color C(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
                var outline = new Color(0.03f, 0.02f, 0.05f, a * 0.95f);
                n.Main.color = C(n.C, a); n.Shadow.color = new Color(0.04f, 0.02f, 0.06f, a * 0.85f);
                if (n.Tag != null) { n.Tag.color = C(n.TagC, a); n.TagShadow.color = new Color(0.04f, 0.02f, 0.06f, a * 0.9f); }
                if (n.OutMain != null) foreach (var o in n.OutMain) o.color = outline;
                if (n.OutTag != null) foreach (var o in n.OutTag) o.color = outline;
                yield return null;
            }
            _nums.Remove(n);
            if (n.T != null) Destroy(n.T.gameObject);
        }

        // The width in metres of a bold text line WorldText draws lineH metres tall (the font's real advances).
        public static float TextWidth(string text, float lineH)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            font.RequestCharactersInTexture(text, 64, FontStyle.Bold);
            float adv = 0;
            foreach (char ch in text) if (font.GetCharacterInfo(ch, out var ci, 64, FontStyle.Bold)) adv += ci.advance; else adv += 32;
            return adv * lineH / 64f * 1.04f;
        }

        // A depth-tested text line in the world (the Friends works board), lineH metres tall.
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

        // Settings > Screen shake: full | reduced | off.
        public static System.Func<string> ShakeSetting;
        public void Shake(float intensity = 0.12f)
        {
            ArenaLifeView.Startle(intensity);   // the birds feel it whatever the shake setting says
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
            ArenaLifeView.Startle(intensity);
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
