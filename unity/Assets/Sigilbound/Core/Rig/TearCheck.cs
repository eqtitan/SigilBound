// Tear detector (PLAN step 136, review R01/R23/R42): measures a skinned hero frame against its bind pose, so model faults
// people used to find by eye in clip-check frames are caught in the smoke tour (ShotsMode ClipCheckTour, SBTEAR lines) and
// offline (unity/Tools~/models/tear_check.mjs, the same rules; keep the two equal).
//   area  - torn or stretched skin: posed area of triangles with an edge more than 3x its bind length (after the frame's
//           median edge scale) and longer than 2 cm, in cm2 at a 1.6 m head height
//   loose - welded vertices of pieces that touch another piece in the bind pose (3 cm) and are 6 cm from every other piece
//           in the frame (a torn fragment on the wrong bone flying off, a prop breaking from the hand)
//   still - welded vertices of pieces that kept their bind position (< 2 cm) while the mesh moved 30 cm (median): geometry
//           on a bone no clip moves (a pole on neutral_bone standing through a lying hero)
//   sunk  - % of the mesh more than 3 cm under the floor
//   float - (static) welded vertices of pieces already apart from every other piece in the bind pose (a claw left by the
//           hip; halos too, by design)
//   holes - (static) open boundary length in cm (holes the rig left, missing surfaces)
// i3d heroes all carry some stretch (fused robes between the legs, armpits), so a hero is judged against its own accepted
// line (docs/sigilbound/art/tear_baseline.txt): a measure that grows past the margin fails (Over). Numbers find candidates;
// the frame is still LOOKED at before anything is called torn or fixed (L008).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace Sigilbound.Core
{
    public sealed class TearMesh
    {
        public int Verts, Welded, Main, Tris;
        public int[] Weld, Rep, Piece, Size, Tri;
        public float[] Bind, BindEdge;   // world bind positions (per welded vertex), bind edge lengths (3 per triangle)
        public bool[] Attached, Skip;   // Skip: triangles on spring-driven cloth, left out of the stretch measure
        public bool[] Moved, PieceMoved; // vertices (welded) and pieces the game moves on purpose (PropDrop accessories): not loose, not sunk
        public float Unit, Holes; public int Float;
    }

    public struct TearFrame
    {
        public float Area, Share, Sunk, Scale, BodyMove; public int Loose, Still;
    }

    public sealed class TearAccepted
    {
        public float Area, Sunk, Holes; public int Loose, Still, Float;
    }

    public static class TearCheck
    {
        public const float StretchRatio = 3f, StretchMinEdge = 0.02f, Attach = 0.03f, LooseGap = 0.06f, StillBody = 0.30f, StillMove = 0.02f, Under = 0.03f;
        public const int MinPiece = 8;
        // margins over a hero's accepted line
        // SunkPlus was 10 until 2026-12-05. Sunk moves 7 to 16 points between two real builds of the SAME model (Quill 10 -> 26,
        // Ember 11 -> 18) and rose 11 to 18 on trimmed heroes a reviewer found unchanged, so +10 stopped 4 clean heroes of 14 on
        // the gate eval set and caught nothing. 25 clears that noise and still fails a hero that newly lies under the floor
        // (L046, L125: those read 60-100). Scored with tools/release/gate-eval.mjs (L218).
        public const float AreaGrow = 1.25f, AreaPlus = 50f, SunkPlus = 25f, HolesGrow = 1.1f, HolesPlus = 20f; public const int VertsPlus = 8;

        // meshBind: the mesh's own bind positions (welded at 0.1 mm); worldBind: the same vertices in the space frames are
        // measured in (may equal meshBind); tris: triangle indices; unit: metres per 1.6 m of head height in the world space,
        // meshUnit the same in mesh space (the static measures, float and holes, use the mesh's own shape: a hero's build
        // scale is wider than tall). spring: vertices whose dominant bone is an sb_ chain bone (the cape tour judges that
        // cloth, SBCAPE; springs move it in frozen frames), left out of the stretch measure.
        public static TearMesh Prepare(float[] meshBind, float[] worldBind, int[] tris, float unit, float meshUnit = 0f, bool[] spring = null, bool[] moved = null)
        {
            if (meshUnit <= 0f) meshUnit = unit;
            int nv = meshBind.Length / 3;
            var m = new TearMesh { Verts = nv, Weld = new int[nv], Unit = unit, Tri = tris, Tris = tris.Length / 3 };
            var map = new Dictionary<(long, long, long), int>();
            for (int v = 0; v < nv; v++)
            {
                var k = (Q(meshBind[v * 3]), Q(meshBind[v * 3 + 1]), Q(meshBind[v * 3 + 2]));
                if (!map.TryGetValue(k, out int id)) { id = map.Count; map[k] = id; }
                m.Weld[v] = id;
            }
            int nw = m.Welded = map.Count;
            m.Rep = new int[nw]; for (int w = 0; w < nw; w++) m.Rep[w] = -1;
            for (int v = 0; v < nv; v++) if (m.Rep[m.Weld[v]] < 0) m.Rep[m.Weld[v]] = v;
            var up = new int[nw]; for (int i = 0; i < nw; i++) up[i] = i;
            int Find(int a) { while (up[a] != a) { up[a] = up[up[a]]; a = up[a]; } return a; }
            for (int t = 0; t < tris.Length; t += 3)
            {
                int a = Find(m.Weld[tris[t]]), b = Find(m.Weld[tris[t + 1]]); up[b] = a;
                int c = Find(m.Weld[tris[t + 2]]); up[c] = Find(a);
            }
            m.Piece = new int[nw]; var idOf = new Dictionary<int, int>(); var size = new List<int>();
            for (int w = 0; w < nw; w++)
            {
                int r = Find(w);
                if (!idOf.TryGetValue(r, out int id)) { id = size.Count; idOf[r] = id; size.Add(0); }
                m.Piece[w] = id; size[id]++;
            }
            m.Size = size.ToArray();
            for (int i = 1; i < m.Size.Length; i++) if (m.Size[i] > m.Size[m.Main]) m.Main = i;
            m.Bind = new float[nw * 3];
            for (int w = 0; w < nw; w++) for (int c = 0; c < 3; c++) m.Bind[w * 3 + c] = worldBind[m.Rep[w] * 3 + c];
            m.BindEdge = new float[tris.Length];
            for (int t = 0; t < tris.Length; t += 3) for (int e = 0; e < 3; e++) m.BindEdge[t + e] = Dist(worldBind, tris[t + e], tris[t + (e + 1) % 3]);
            m.Moved = new bool[nw]; m.PieceMoved = new bool[m.Size.Length];
            if (moved != null)
            {
                var movedCount = new int[m.Size.Length];
                for (int w = 0; w < nw; w++) if (moved[m.Rep[w]]) { m.Moved[w] = true; movedCount[m.Piece[w]]++; }
                for (int p = 0; p < m.Size.Length; p++) m.PieceMoved[p] = p != m.Main && movedCount[p] * 2 > m.Size[p];
            }
            m.Skip = new bool[tris.Length / 3];
            if (spring != null) for (int t = 0; t < tris.Length; t += 3) m.Skip[t / 3] = spring[tris[t]] || spring[tris[t + 1]] || spring[tris[t + 2]];
            // a face on the same three welded corners as an earlier one (the reverse copy that makes a single-layer cape or
            // a P1 patch two-sided, solid_fill.mjs) is the same surface: measured once (tear_check.mjs does the same)
            var seenTri = new HashSet<(int, int, int)>();
            for (int t = 0; t < tris.Length; t += 3)
            {
                int x = m.Weld[tris[t]], y = m.Weld[tris[t + 1]], z = m.Weld[tris[t + 2]];
                if (x > y) (x, y) = (y, x);
                if (y > z) (y, z) = (z, y);
                if (x > y) (x, y) = (y, x);
                if (!seenTri.Add((x, y, z))) m.Skip[t / 3] = true;
            }
            var mb = new float[nw * 3];
            for (int w = 0; w < nw; w++) for (int c = 0; c < 3; c++) mb[w * 3 + c] = meshBind[m.Rep[w] * 3 + c];
            m.Attached = Touching(m, mb, Attach * meshUnit);
            for (int p = 0; p < m.Size.Length; p++) if (!m.Attached[p]) m.Float += m.Size[p];
            var edges = new Dictionary<long, int>();
            for (int t = 0; t < tris.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    long a = m.Weld[tris[t + e]], b = m.Weld[tris[t + (e + 1) % 3]]; if (a == b) continue;
                    if (a > b) { var x = a; a = b; b = x; }
                    long k = a * 4194304L + b; edges.TryGetValue(k, out int n); edges[k] = n + 1;
                }
            double holes = 0;
            foreach (var kv in edges)
                if (kv.Value == 1) { int a = (int)(kv.Key / 4194304L), b = (int)(kv.Key % 4194304L); holes += Dist(mb, a, b); }
            m.Holes = (float)(holes / meshUnit * 100.0);
            return m;
        }

        static long Q(float x) => (long)Math.Round(x / 1e-4);
        static float Dist(float[] p, int a, int b)
        {
            float x = p[a * 3] - p[b * 3], y = p[a * 3 + 1] - p[b * 3 + 1], z = p[a * 3 + 2] - p[b * 3 + 2];
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        // per piece: does any welded vertex have a vertex of another piece within r? (the main piece and pieces under
        // MinPiece welded vertices count as touching)
        static bool[] Touching(TearMesh m, float[] wp, float r)
        {
            int nw = m.Welded; var head = new Dictionary<long, int>(nw); var next = new int[nw];
            long Cell(int w, int dx, int dy, int dz) =>
                ((long)(Math.Floor(wp[w * 3] / r) + dx + 1048576) << 42) | ((long)(Math.Floor(wp[w * 3 + 1] / r) + dy + 1048576) << 21) | (long)(Math.Floor(wp[w * 3 + 2] / r) + dz + 1048576);
            for (int w = 0; w < nw; w++) { long k = Cell(w, 0, 0, 0); next[w] = head.TryGetValue(k, out int h) ? h : -1; head[k] = w; }
            var res = new bool[m.Size.Length]; float r2 = r * r;
            for (int p = 0; p < res.Length; p++) res[p] = p == m.Main || m.Size[p] < MinPiece;
            for (int w = 0; w < nw; w++)
            {
                int p = m.Piece[w]; if (res[p]) continue;
                for (int dx = -1; dx <= 1 && !res[p]; dx++)
                    for (int dy = -1; dy <= 1 && !res[p]; dy++)
                        for (int dz = -1; dz <= 1 && !res[p]; dz++)
                        {
                            if (!head.TryGetValue(Cell(w, dx, dy, dz), out int o)) continue;
                            for (; o >= 0; o = next[o])
                            {
                                if (m.Piece[o] == p) continue;
                                float ex = wp[o * 3] - wp[w * 3], ey = wp[o * 3 + 1] - wp[w * 3 + 1], ez = wp[o * 3 + 2] - wp[w * 3 + 2];
                                if (ex * ex + ey * ey + ez * ez < r2) { res[p] = true; break; }
                            }
                        }
            }
            return res;
        }

        // posed: the frame's positions for every mesh vertex, in the worldBind space; floorY in that space.
        // lying: a death or defeat frame, the only frames where PropDrop moves the masked pieces on purpose; elsewhere (and with no
        // mask) every piece counts as before (perf-devices review of the mask, 2026-12-05)
        public static TearFrame Measure(TearMesh m, float[] posed, float floorY, bool lying = false)
        {
            float u = m.Unit; var tris = m.Tri;
            var rs = new List<float>();
            for (int t = 0; t < tris.Length; t += 21) if (m.BindEdge[t] > 1e-4f) rs.Add(Dist(posed, tris[t], tris[t + 1]) / m.BindEdge[t]);
            rs.Sort(); float scale = rs.Count > 0 ? rs[rs.Count / 2] : 1f; if (scale < 1e-6f) scale = 1f;
            int torn = 0; double area = 0;
            for (int t = 0; t < tris.Length; t += 3)
            {
                if (m.Skip[t / 3]) continue;
                bool hit = false;
                for (int e = 0; e < 3 && !hit; e++)
                {
                    float b = m.BindEdge[t + e]; if (b < 1e-4f) continue;
                    float pl = Dist(posed, tris[t + e], tris[t + (e + 1) % 3]) / scale;
                    if (pl > StretchRatio * b && pl > StretchMinEdge * u) hit = true;
                }
                if (!hit) continue;
                torn++;
                int A = tris[t], B = tris[t + 1], C = tris[t + 2];
                double ux = posed[B * 3] - posed[A * 3], uy = posed[B * 3 + 1] - posed[A * 3 + 1], uz = posed[B * 3 + 2] - posed[A * 3 + 2];
                double vx = posed[C * 3] - posed[A * 3], vy = posed[C * 3 + 1] - posed[A * 3 + 1], vz = posed[C * 3 + 2] - posed[A * 3 + 2];
                double cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
                area += 0.5 * Math.Sqrt(cx * cx + cy * cy + cz * cz) / (scale * scale);
            }
            int nw = m.Welded; var wp = new float[nw * 3];
            for (int w = 0; w < nw; w++) for (int c = 0; c < 3; c++) wp[w * 3 + c] = posed[m.Rep[w] * 3 + c] / scale;
            var near = Touching(m, wp, LooseGap * u);
            int loose = 0;
            for (int p = 0; p < m.Size.Length; p++) if (m.Attached[p] && !near[p] && !(lying && m.PieceMoved[p])) loose += m.Size[p];
            var disp = new float[nw]; var all = new List<float>();
            for (int w = 0; w < nw; w++)
            {
                float x = wp[w * 3] - m.Bind[w * 3], y = wp[w * 3 + 1] - m.Bind[w * 3 + 1], z = wp[w * 3 + 2] - m.Bind[w * 3 + 2];
                disp[w] = (float)Math.Sqrt(x * x + y * y + z * z);
                if (w % 7 == 0) all.Add(disp[w]);
            }
            all.Sort(); float body = all.Count > 0 ? all[all.Count / 2] : 0f;
            int still = 0;
            if (body > StillBody * u)
            {
                var mx = new float[m.Size.Length];
                for (int w = 0; w < nw; w++) mx[m.Piece[w]] = Math.Max(mx[m.Piece[w]], disp[w]);
                for (int p = 0; p < m.Size.Length; p++) if (p != m.Main && m.Size[p] >= MinPiece && mx[p] < StillMove * u) still += m.Size[p];
            }
            int under = 0;
            for (int w = 0; w < nw; w++) if (!(lying && m.Moved[w]) && posed[m.Rep[w] * 3 + 1] < floorY - Under * u) under++;   // the floor in the frame's own space
            return new TearFrame
            {
                Area = (float)(area / (u * u) * 1e4), Share = m.Tris > 0 ? torn / (float)m.Tris : 0f, Loose = loose, Still = still,
                Sunk = nw > 0 ? under * 100f / nw : 0f, Scale = scale, BodyMove = body / u,
            };
        }

        // The reasons a hero's worst measures go past its accepted line (none = within it). No line = zeros.
        public static List<string> Over(float area, int loose, int still, float sunk, int flt, float holes, TearAccepted b, bool judgeSunk = true)
        {
            b = b ?? new TearAccepted(); var why = new List<string>();
            if (area > b.Area * AreaGrow + AreaPlus) why.Add($"area {area:0} > {b.Area:0}cm2");
            if (loose > b.Loose + VertsPlus) why.Add($"loose {loose} > {b.Loose}v");
            if (still > b.Still + VertsPlus) why.Add($"still {still} > {b.Still}v");
            if (judgeSunk && sunk > b.Sunk + SunkPlus) why.Add($"sunk {sunk:0} > {b.Sunk:0}%");
            if (flt > b.Float + VertsPlus) why.Add($"float {flt} > {b.Float}v");
            if (holes > b.Holes * HolesGrow + HolesPlus) why.Add($"holes {holes:0} > {b.Holes:0}cm");
            return why;
        }

        // docs/sigilbound/art/tear_baseline.txt: "<hero> area=.. loose=.. still=.. sunk=.. float=.. holes=..", # comments
        public static Dictionary<string, TearAccepted> ParseBaseline(string text)
        {
            var d = new Dictionary<string, TearAccepted>();
            foreach (var raw in (text ?? "").Split('\n'))
            {
                int hash = raw.IndexOf('#'); var line = (hash >= 0 ? raw.Substring(0, hash) : raw).Trim();
                if (line.Length == 0) continue;
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                var a = new TearAccepted();
                for (int i = 1; i < parts.Length; i++)
                {
                    int eq = parts[i].IndexOf('='); if (eq <= 0) continue;
                    float.TryParse(parts[i].Substring(eq + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float v);
                    switch (parts[i].Substring(0, eq))
                    {
                        case "area": a.Area = v; break; case "sunk": a.Sunk = v; break; case "holes": a.Holes = v; break;
                        case "loose": a.Loose = (int)v; break; case "still": a.Still = (int)v; break; case "float": a.Float = (int)v; break;
                    }
                }
                d[parts[0]] = a;
            }
            return d;
        }
    }

    // The clip-check tour's heroes come from the What's New list (PLAN step 136): every hero the newest entries name, so a
    // model change is checked in the real build without editing a hand-kept list.
    public static class ClipTour
    {
        // A proof plays a clip up to each shot at its own speed, as a battle does, instead of jumping from pose to pose: after a
        // jump a trailing leg stands on the far side of a cape that never had time to move (Ashmira's leap, run 48807262274; lesson L342).
        // The clip positions (0..1) to pose on the way from `from` to `to`, one per frame at `fps`; `to` itself is the last one.
        public static List<float> Approach(float from, float to, float seconds, int fps)
        {
            int n = seconds > 0 && to > from ? System.Math.Max(1, (int)System.Math.Ceiling((to - from) * seconds * fps - 1e-4)) : 1;
            var list = new List<float>(n);
            for (int i = 1; i <= n; i++) list.Add(i == n ? to : from + (to - from) * i / n);
            return list;
        }

        // the newest entries: every entry dated within WindowDays of the top one. A stage merges several PRs whose entries
        // keep their own dates; "the top date only" toured just the last merge (stage 6 candidate, build 551: only Bastian,
        // named in passing, while eight changed heroes went unmeasured; L128). The tour caps the hero count (ClipTourMax).
        public const int WindowDays = 1;
        public static List<ChangelogEntry> Newest(List<ChangelogEntry> all)
        {
            var list = new List<ChangelogEntry>();
            if (all == null || all.Count == 0) return list;
            bool top = System.DateTime.TryParseExact(all[0].Date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t0);
            foreach (var e in all)
            {
                if (e.Date == all[0].Date) { list.Add(e); continue; }
                if (top && System.DateTime.TryParseExact(e.Date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t)
                    && (t0 - t).TotalDays <= WindowDays) list.Add(e);
            }
            return list;
        }

        // Heroes named in the entries' titles and lines, in order of first mention: by full name ("Ember Tallow", "Tallow Firth"),
        // or by an alias from Aliases that names exactly one of the heroes ("Corran's staff"). The old rule (any capitalized word
        // of a name no other name has) dropped heroes behind shared words and let place and element words in ("the Ember
        // Orchard" toured the Orchard Warden; "Gale heroes" Gale Stormbearer): full names and a kept list are exact.
        public static List<string> HeroesNamed(IEnumerable<ChangelogEntry> entries, IEnumerable<HeroDef> heroes, IEnumerable<string> aliases = null)
        {
            var full = new List<(string name, string id)>();
            foreach (var h in heroes) if (!string.IsNullOrEmpty(h?.Name)) full.Add((h.Name, h.Id));
            var alias = new List<(string word, string id)>();
            foreach (var w in aliases ?? Aliases)
            {
                var owners = full.Where(f => IndexOfWord(f.name, w) >= 0).Select(f => f.id).Distinct().ToList();
                if (owners.Count == 1) alias.Add((w, owners[0]));   // a word in two names, or in none, names nobody
            }
            var found = new List<(int at, string id)>(); int offset = 0;
            foreach (var e in entries)
            {
                var texts = new List<string> { e.Title }; foreach (var it in e.Items) texts.Add(it.Text);
                foreach (var text in texts)
                {
                    foreach (var (name, id) in full) { int i = IndexOfWord(text, name); if (i >= 0) found.Add((offset + i, id)); }
                    foreach (var (word, id) in alias) { int i = IndexOfWord(text, word); if (i >= 0) found.Add((offset + i, id)); }
                    offset += text.Length + 1;
                }
            }
            found.Sort((x, y) => x.at.CompareTo(y.at));
            var ids = new List<string>();
            foreach (var f in found) if (!ids.Contains(f.id)) ids.Add(f.id);
            return ids;
        }

        // The words that name a hero on their own in What's New lines: first names that are only names. Left out on purpose:
        // words in two heroes' names (Tallow, Lumen, Gloam), elements, places and plain words that start sentences or name
        // things (Ember, Gale, Amber, Drift, Cinder, Marrow, Briar, Kettle, Sable...), and titles (Sister, Sir, Captain).
        // Write the full name for those. A new hero tours by its full name until its first name is added here.
        public static readonly string[] Aliases = (
            "Brannoc Mira Pell Odo Ysolde Corvan Hask Nyx Tamsin Gorrum Velka Aurelia Kaito Maelis Thrain Oriel Vaelith Morwenna " +
            "Seraphine Ulfgar Bram Hobb Greta Tilly Ronan Isla Dunstan Marisol Brega Fennick Orla Silas Wynn Tobias Nerys Rhea Corwin " +
            "Astrid Caspian Ignis Lyra Malachar Selene Brann Ysra Oswin Grimsby Hollis Auren Thessaly Lucan Kharra Aelira Zephyrine " +
            "Solenne Nell Perrin Merrit Sienna Calder Dorian Ivo Saoirse Gideon Liora Bastian Elowen Faelan Azura Pyrrhus Kaelith Aurex " +
            "Vex Dace Dulcie Holt Rhosyn Saskia Kasimir Imogen Ilsabet Obrecht Edric Corran Ysabeau Wendel Hilde Aveline Jory Morag " +
            "Wenna Lazlo Mungo Neve Kaija Morvoren Leofric Hettie Abel Benedict Emeric Ottavia Augustin Clemence Pernille Jasper Mabon " +
            "Tindra Ambrose Lune Ondessa Vorgrim Talvo Wystan Crusk Hartwin Nyssa Vessa Ashmira Stormbearer").Split(' ');

        static int IndexOfWord(string text, string word)
        {
            for (int i = text.IndexOf(word, StringComparison.Ordinal); i >= 0; i = text.IndexOf(word, i + 1, StringComparison.Ordinal))
            {
                bool l = i == 0 || !char.IsLetter(text[i - 1]), r = i + word.Length >= text.Length || !char.IsLetter(text[i + word.Length]);
                if (l && r) return i;
            }
            return -1;
        }

        // Every clip the hero's style can play, in tour order (logical names; the model resolves aliases such as "Run").
        public static List<string> Clips(AnimStyle st, string ultClip, string heroId = null)
        {
            var clips = new List<string>();
            void Add(string c) { if (c != null && !clips.Contains(c)) clips.Add(c); }
            void AddAll(string[] cs) { foreach (var c in cs ?? new string[0]) Add(c); }
            Add(st.Idle); Add(st.Ready); Add("Walk_Loop"); Add("Run");
            AddAll(st.Strike); Add(st.Cast); Add(st.Support); Add(ultClip); Add(st.Ult);
            AddAll(st.Hit); AddAll(st.BigHit); AddAll(st.Death); Add(st.Defeat); Add(st.Win); AddAll(st.Fidget); Add(st.Block); Add(st.Flourish);
            // a hero's own action set: its transformation, form 2 clips and form 2 ultimate (HeroActions)
            var set = HeroActions.For(heroId);
            if (set != null) { Add(set.Transform); Add(set.Stun); if (set.Form2 != null) { var f2 = AnimStyle.Hd(heroId, 2); Add(f2.Idle); AddAll(f2.Strike); Add(f2.Cast); } }
            if (heroId != null) Add(GameData.Heroes.FirstOrDefault(h => h.Id == heroId)?.FormUlt);
            return clips;
        }
    }
}
