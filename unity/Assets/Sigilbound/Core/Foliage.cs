// Real foliage from the shipped prop kit (docs/sigilbound/art/SCENERY.md section 9). The kit's trees, pines, bushes and tufts
// are smooth lumps with a leaf colour. On Medium and up each lump becomes a cluster of cut-out leaf cards around a small dark
// core: the same place, the same baked shade, no more triangles than the lump had, so the scene generator's boxes and budgets
// still hold. The cards keep the lump's round normals, so a crown is lit as one soft volume and not as a pile of paper.
// Pure arrays (no Unity types): Client/SceneryKit.cs makes the meshes, Tests~ checks them, Tools~/scenery previews them.
using System;
using System.Collections.Generic;

namespace Sigilbound.Core
{
    // A prop mesh as arrays: 3 floats a position and a normal, (shade, material row) and the card data (atlas u, v, sway, leaf).
    public sealed class PropArrays
    {
        public float[] Pos, Nrm, Shade; public byte[] Row; public float[] Card; public int[] Idx;
        public int Vertices => Row.Length;
        public int Tris => Idx.Length / 3;
    }

    public static class Foliage
    {
        // The leaf atlas's tiles (surfaces.py): the corner of each half-size tile. The blossom twig is the broadleaf tile's
        // right-hand neighbour, so a blossom biome only shifts u (Surfaces.Blossom, the shader's _LeafShift).
        public enum Leaf { Broad, Pine, Grass }
        public static (float u, float v) Tile(Leaf l) => l == Leaf.Broad ? (0f, 0f) : l == Leaf.Pine ? (0f, 0.5f) : (0.5f, 0.5f);
        const float Inset = 0.004f;
        public const int CoreTris = 20;

        public static Leaf KindOf(string mesh) => mesh.StartsWith("pine", StringComparison.Ordinal) ? Leaf.Pine : mesh.StartsWith("tuft", StringComparison.Ordinal) ? Leaf.Grass : Leaf.Broad;
        static bool IsFoliage(string mesh, int row) => Surfaces.IsLeaf(row) || (row == 5 && mesh.StartsWith("tuft", StringComparison.Ordinal));

        // The leafy version of a prop, or null when it has no leaves.
        public static PropArrays Leafy(string mesh, PropArrays m)
        {
            int nt = m.Tris; var leaf = new bool[nt]; bool any = false;
            for (int t = 0; t < nt; t++) any |= leaf[t] = IsFoliage(mesh, m.Row[m.Idx[t * 3]]);
            if (!any) return null;
            var o = new Out();
            // the trunk, branches and stones stay as they are; they sway a little with height
            float top = 0.5f; for (int i = 0; i < m.Vertices; i++) top = Math.Max(top, m.Pos[i * 3 + 1]);
            var map = new int[m.Vertices]; for (int i = 0; i < map.Length; i++) map[i] = -1;
            for (int t = 0; t < nt; t++)
            {
                if (leaf[t]) continue;
                for (int k = 0; k < 3; k++)
                {
                    int v = m.Idx[t * 3 + k];
                    if (map[v] < 0) map[v] = o.Vert(m.Pos[v * 3], m.Pos[v * 3 + 1], m.Pos[v * 3 + 2], m.Nrm[v * 3], m.Nrm[v * 3 + 1], m.Nrm[v * 3 + 2], m.Shade[v], m.Row[v], 0, 0, Sway(m.Pos[v * 3 + 1] / top) * 0.35f, 0);
                    o.Idx.Add(map[v]);
                }
            }
            var kind = KindOf(mesh); uint seed = 17; foreach (char c in mesh) seed = unchecked(seed * 31 + c);
            var lumps = Lumps(m, leaf);
            if (kind == Leaf.Grass) Tuft(o, m, leaf, new Rng(seed));
            else foreach (var l in lumps)
                if (kind == Leaf.Pine) Skirt(o, l, top, new Rng(seed += 101)); else Crown(o, l, lumps, top, new Rng(seed += 101));
            return o.Done();
        }

        // How far a point moves in the wind: nothing at the foot, all of it at the top.
        static float Sway(float h) { h = Math.Max(0, Math.Min(1, h)); return h * h; }

        // ---- one leaf lump of the kit's mesh ----
        sealed class Lump
        {
            public float Cx, Cy, Cz, Rx, Ry, Rz, Y0, Y1; public byte Row; public int Tris; public List<int> Verts = new List<int>(); public PropArrays M;
            // the baked shade (occlusion and dapple) at the kit vertex nearest to a direction from the centre
            public float ShadeAt(float dx, float dy, float dz)
            {
                float best = -9, s = 0.5f;
                foreach (int v in Verts)
                {
                    float x = (M.Pos[v * 3] - Cx) / Rx, y = (M.Pos[v * 3 + 1] - Cy) / Ry, z = (M.Pos[v * 3 + 2] - Cz) / Rz, d = (x * dx + y * dy + z * dz) / (float)Math.Sqrt(x * x + y * y + z * z + 1e-6f);
                    if (d > best) { best = d; s = M.Shade[v]; }
                }
                return s;
            }
        }
        // Connected leaf pieces: the kit splits vertices at hard edges, so pieces join by position.
        static List<Lump> Lumps(PropArrays m, bool[] leaf)
        {
            var at = new Dictionary<(int, int, int), int>(); var parent = new int[m.Vertices];
            int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
            for (int i = 0; i < parent.Length; i++)
            {
                parent[i] = i;
                if (!IsRowUsed(m, i)) continue;
                var key = ((int)Math.Round(m.Pos[i * 3] * 2000), (int)Math.Round(m.Pos[i * 3 + 1] * 2000), (int)Math.Round(m.Pos[i * 3 + 2] * 2000));
                if (at.TryGetValue(key, out int j)) parent[Find(i)] = Find(j); else at[key] = i;
            }
            for (int t = 0; t < leaf.Length; t++) if (leaf[t]) { int a = Find(m.Idx[t * 3]); parent[Find(m.Idx[t * 3 + 1])] = a; parent[Find(m.Idx[t * 3 + 2])] = Find(a); }
            var by = new Dictionary<int, Lump>(); var list = new List<Lump>(); var seen = new HashSet<int>();
            for (int t = 0; t < leaf.Length; t++)
            {
                if (!leaf[t]) continue;
                int r = Find(m.Idx[t * 3]);
                if (!by.TryGetValue(r, out var l)) { by[r] = l = new Lump { Row = m.Row[m.Idx[t * 3]], M = m }; list.Add(l); }
                l.Tris++;
                for (int k = 0; k < 3; k++) if (seen.Add(m.Idx[t * 3 + k])) l.Verts.Add(m.Idx[t * 3 + k]);
            }
            foreach (var l in list)
            {
                float x0 = 1e9f, y0 = 1e9f, z0 = 1e9f, x1 = -1e9f, y1 = -1e9f, z1 = -1e9f;
                foreach (int v in l.Verts)
                {
                    x0 = Math.Min(x0, m.Pos[v * 3]); x1 = Math.Max(x1, m.Pos[v * 3]); y0 = Math.Min(y0, m.Pos[v * 3 + 1]); y1 = Math.Max(y1, m.Pos[v * 3 + 1]); z0 = Math.Min(z0, m.Pos[v * 3 + 2]); z1 = Math.Max(z1, m.Pos[v * 3 + 2]);
                }
                l.Cx = (x0 + x1) / 2; l.Cy = (y0 + y1) / 2; l.Cz = (z0 + z1) / 2; l.Y0 = y0; l.Y1 = y1;
                l.Rx = Math.Max(0.02f, (x1 - x0) / 2); l.Ry = Math.Max(0.02f, (y1 - y0) / 2); l.Rz = Math.Max(0.02f, (z1 - z0) / 2);
            }
            return list;
        }
        static bool IsRowUsed(PropArrays m, int v) => Surfaces.IsLeaf(m.Row[v]);

        // ---- a round crown: a dark core and cards spread over the lump, turned a little every way ----
        static void Crown(Out o, Lump l, List<Lump> all, float top, Rng rng)
        {
            int cards = Math.Max(4, (l.Tris - CoreTris) / 2);
            float r = (l.Rx + l.Ry + l.Rz) / 3;
            if (l.Tris >= CoreTris + 8) Core(o, l, top);
            double turn = Math.PI * (3 - Math.Sqrt(5)); int made = 0;
            for (int i = 0, n = cards * 3; i < n && made < cards; i++)
            {
                // evenly over the ball; a spot buried in a neighbouring lump gives its card to the next free one
                int j = i * 97 % n;   // jumps about the ball, so the cards laid first already cover it evenly
                double y = 1 - 2 * (j + 0.5) / n, k = Math.Sqrt(Math.Max(0, 1 - y * y)), a = j * turn + rng.Range(-0.25, 0.25);
                float dx = (float)(Math.Cos(a) * k), dy = (float)y, dz = (float)(Math.Sin(a) * k);
                float px = l.Cx + dx * l.Rx * 0.80f, py = l.Cy + dy * l.Ry * 0.80f, pz = l.Cz + dz * l.Rz * 0.80f;
                bool last = n - i <= cards - made;
                if (!last && Buried(all, l, px, py, pz)) continue;
                made++;
                // the card's plane: across the outward direction, tilted up to about 35 degrees, any roll
                var nrm = Unit(dx + (float)rng.Range(-0.6, 0.6), dy + (float)rng.Range(-0.6, 0.6), dz + (float)rng.Range(-0.6, 0.6));
                var side = Unit(Cross(nrm, Math.Abs(nrm.y) < 0.9f ? (0f, 1f, 0f) : (1f, 0f, 0f))); var up = Cross(side, nrm);
                double roll = rng.Range(0, Math.PI * 2); float c = (float)Math.Cos(roll), s = (float)Math.Sin(roll), h = r * (float)rng.Range(0.52, 0.70);
                var ax = (x: (side.x * c + up.x * s) * h, y: (side.y * c + up.y * s) * h, z: (side.z * c + up.z * s) * h);
                var ay = (x: (up.x * c - side.x * s) * h, y: (up.y * c - side.y * s) * h, z: (up.z * c - side.z * s) * h);
                float shade = Math.Min(1f, l.ShadeAt(dx, dy, dz) * (float)rng.Range(0.92, 1.12));
                o.Quad(Leaf.Broad, l.Row, (u, v) =>
                {
                    float x = px + ax.x * (u * 2 - 1) + ay.x * (v * 2 - 1), yy = py + ax.y * (u * 2 - 1) + ay.y * (v * 2 - 1), z = pz + ax.z * (u * 2 - 1) + ay.z * (v * 2 - 1);
                    var q = Unit((x - l.Cx) / l.Rx, (yy - l.Cy) / l.Ry + 0.15f, (z - l.Cz) / l.Rz);
                    return (x, yy, z, q.x, q.y, q.z, shade, Sway(yy / top) + 0.12f);
                });
            }
        }
        static bool Buried(List<Lump> all, Lump me, float x, float y, float z)
        {
            foreach (var l in all)
            {
                if (l == me) continue;
                float a = (x - l.Cx) / l.Rx, b = (y - l.Cy) / l.Ry, c = (z - l.Cz) / l.Rz;
                if (a * a + b * b + c * c < 0.42f) return true;
            }
            return false;
        }
        // The crown's inside: a small dark icosahedron, so no sky shows through the middle.
        static readonly float[] IcoV = MakeIco();
        static readonly int[] IcoT = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        static float[] MakeIco()
        {
            float t = (1 + (float)Math.Sqrt(5)) / 2, k = 1 / (float)Math.Sqrt(1 + t * t); float a = k, b = t * k;
            return new[] { -a, b, 0, a, b, 0, -a, -b, 0, a, -b, 0, 0, -a, b, 0, a, b, 0, -a, -b, 0, a, -b, b, 0, -a, b, 0, a, -b, 0, -a, -b, 0, a };
        }
        static void Core(Out o, Lump l, float top)
        {
            int b = o.Count;
            for (int i = 0; i < 12; i++)
            {
                float x = IcoV[i * 3], y = IcoV[i * 3 + 1], z = IcoV[i * 3 + 2], py = l.Cy + y * l.Ry * 0.62f;
                o.Vert(l.Cx + x * l.Rx * 0.62f, py, l.Cz + z * l.Rz * 0.62f, x, y, z, l.ShadeAt(x, y, z) * 0.45f, l.Row, 0, 0, Sway(py / top), 0);
            }
            // outward faces are clockwise seen from outside, as Unity (and the kit) have them
            for (int t = 0; t < IcoT.Length; t += 3) o.Tri(b + IcoT[t], b + IcoT[t + 1], b + IcoT[t + 2], outward: true, l.Cx, l.Cy, l.Cz);
        }

        // ---- one skirt of a conifer: drooping branches from the trunk out past the cone's rim, in two staggered rows ----
        static void Skirt(Out o, Lump l, float top, Rng rng)
        {
            int cards = Math.Max(6, l.Tris / 2), low = (cards + 1) * 3 / 5; float r = (l.Rx + l.Rz) / 2, h = l.Y1 - l.Y0; double a0 = rng.Range(0, 6.28);
            for (int i = 0; i < cards; i++)
            {
                bool upper = i >= low; int n = upper ? cards - low : low, k = upper ? i - low : i;
                double a = a0 + (k + (upper ? 0.5 : 0)) * Math.PI * 2 / n + rng.Range(-0.12, 0.12);
                float cx = (float)Math.Sin(a), cz = (float)Math.Cos(a), len = r * (upper ? 0.80f : 1.08f) * (float)rng.Range(0.92, 1.08), wide = len * 0.40f;
                float y0 = l.Y0 + h * (upper ? 0.78f : 0.42f), y1 = l.Y0 + h * (upper ? 0.26f : -0.04f) + (float)rng.Range(-0.04, 0.04) * h, roll = (float)rng.Range(-0.35, 0.35);
                float shade = l.ShadeAt(cx, upper ? 0.5f : -0.2f, cz) * (upper ? 1.1f : 0.9f);
                o.Quad(Leaf.Pine, l.Row, (u, v) =>
                {
                    float s = (u * 2 - 1) * wide, d = v * len, y = y0 + (y1 - y0) * v * (0.7f + 0.3f * v) + s * roll;
                    var q = Unit(cx * 0.8f + cz * (u - 0.5f) * 0.8f, 0.75f, cz * 0.8f - cx * (u - 0.5f) * 0.8f);
                    return (l.Cx + cx * d + cz * s, y, l.Cz + cz * d - cx * s, q.x, q.y, q.z, Math.Min(1f, shade * (0.55f + 0.55f * v)), Sway(y / top) + 0.10f * v);
                });
            }
        }

        // ---- a grass tuft: five leaning cards through one root ----
        public const int TuftCards = 5;
        static void Tuft(Out o, PropArrays m, bool[] leaf, Rng rng)
        {
            float cx = 0, cz = 0, h = 0.1f, r = 0.05f; int n = 0;
            for (int t = 0; t < leaf.Length; t++) if (leaf[t]) for (int k = 0; k < 3; k++) { int v = m.Idx[t * 3 + k]; cx += m.Pos[v * 3]; cz += m.Pos[v * 3 + 2]; n++; h = Math.Max(h, m.Pos[v * 3 + 1]); }
            cx /= n; cz /= n;
            for (int t = 0; t < leaf.Length; t++) if (leaf[t]) for (int k = 0; k < 3; k++) { int v = m.Idx[t * 3 + k]; r = Math.Max(r, Math.Max(Math.Abs(m.Pos[v * 3] - cx), Math.Abs(m.Pos[v * 3 + 2] - cz))); }
            for (int i = 0; i < TuftCards; i++) GrassCard(o, cx, 0, cz, h * (float)rng.Range(0.8, 1.02), r * 1.05f, i * 180.0 / TuftCards + rng.Range(-10, 10), (float)rng.Range(-0.22, 0.22), 5, 0.42f, 0.9f);
        }
        static void GrassCard(Out o, float x, float y, float z, float h, float half, double yaw, float lean, byte row, float root, float tip)
        {
            float c = (float)Math.Cos(yaw * Math.PI / 180), s = (float)Math.Sin(yaw * Math.PI / 180);
            o.Quad(Leaf.Grass, row, (u, v) => (x + c * half * (u * 2 - 1) - s * lean * h * v, y - 0.02f + h * v, z + s * half * (u * 2 - 1) + c * lean * h * v, 0, 1, 0, root + (tip - root) * v, v * v * 0.55f));
        }

        // The meadow's clumps (Core/Surfaces.Meadow) as one mesh: two crossed cards each, straight up normals (lit as the ground
        // they stand on). shade carries the clump's tone. height: the terrain's height at x, z.
        public static PropArrays MeadowMesh(List<Surfaces.Clump> clumps, Func<float, float, float> height)
        {
            var o = new Out();
            foreach (var c in clumps)
                for (int k = 0; k < 2; k++) GrassCard(o, c.X, height(c.X, c.Z), c.Z, c.Size, c.Size * 0.62f, c.Yaw + k * 82, k == 0 ? 0.12f : -0.1f, 5, c.Tone * 0.5f, c.Tone * 0.5f);
            return o.Done();
        }

        // ---- small vector help and the output lists ----
        static (float x, float y, float z) Unit(float x, float y, float z) { float l = (float)Math.Sqrt(x * x + y * y + z * z); return l < 1e-6f ? (0f, 1f, 0f) : (x / l, y / l, z / l); }
        static (float x, float y, float z) Unit((float x, float y, float z) v) => Unit(v.x, v.y, v.z);
        static (float x, float y, float z) Cross((float x, float y, float z) a, (float x, float y, float z) b) => (a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

        sealed class Out
        {
            public readonly List<float> Pos = new List<float>(), Nrm = new List<float>(), Shade = new List<float>(), Card = new List<float>(); public readonly List<byte> Row = new List<byte>(); public readonly List<int> Idx = new List<int>();
            public int Count => Row.Count;
            public int Vert(float x, float y, float z, float nx, float ny, float nz, float shade, byte row, float u, float v, float sway, float leaf)
            {
                Pos.Add(x); Pos.Add(y); Pos.Add(z); Nrm.Add(nx); Nrm.Add(ny); Nrm.Add(nz); Shade.Add(shade); Row.Add(row); Card.Add(u); Card.Add(v); Card.Add(sway); Card.Add(leaf);
                return Row.Count - 1;
            }
            public void Quad(Leaf leaf, byte row, Func<float, float, (float x, float y, float z, float nx, float ny, float nz, float shade, float sway)> at)
            {
                var (tu, tv) = Tile(leaf); int b = Count;
                for (int k = 0; k < 4; k++)
                {
                    float u = k == 1 || k == 2 ? 1 : 0, v = k >= 2 ? 1 : 0; var p = at(u, v);
                    Vert(p.x, p.y, p.z, p.nx, p.ny, p.nz, p.shade, row, tu + Inset + u * (0.5f - 2 * Inset), tv + Inset + v * (0.5f - 2 * Inset), p.sway, 1);
                }
                Idx.Add(b); Idx.Add(b + 2); Idx.Add(b + 1); Idx.Add(b); Idx.Add(b + 3); Idx.Add(b + 2);
            }
            public void Tri(int a, int b, int c, bool outward, float cx, float cy, float cz)
            {
                (float, float, float) P(int i) => (Pos[i * 3], Pos[i * 3 + 1], Pos[i * 3 + 2]);
                var (ax, ay, az) = P(a); var (bx, by, bz) = P(b); var (dx, dy, dz) = P(c);
                var n = Cross((bx - ax, by - ay, bz - az), (dx - ax, dy - ay, dz - az));
                bool away = n.x * (ax - cx) + n.y * (ay - cy) + n.z * (az - cz) > 0;   // Unity: clockwise in a left-handed frame, so this cross product points out
                Idx.Add(a); if (away == outward) { Idx.Add(b); Idx.Add(c); } else { Idx.Add(c); Idx.Add(b); }
            }
            public PropArrays Done() => new PropArrays { Pos = Pos.ToArray(), Nrm = Nrm.ToArray(), Shade = Shade.ToArray(), Row = Row.ToArray(), Card = Card.ToArray(), Idx = Idx.ToArray() };
        }
    }
}
