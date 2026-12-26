// Reader of the packed hero meshes: "SBZ2" (a GLB) and "SBL2" (a LOD file), written by Tools~/models/mesh-codec.mjs, which
// explains the format and why it beats gzip. Lossless: the file carries the CRC-32 of the original bytes and a mismatch is an
// error, never a garbled model. Change both files together and raise Version. Everything that decides a prediction is whole-number
// arithmetic, so every phone gets the packer's answer. Runs on a worker thread (HeroModels.ReadBytes).
using System;

namespace Sigilbound.Core
{
    public static class MeshCodec
    {
        public const int Version = 1;
        const int Head = 14;

        public static bool IsPacked(byte[] d) => d != null && d.Length >= 16 && d[0] == 'S' && d[1] == 'B' && (d[2] == 'Z' || d[2] == 'L') && d[3] == '2';

        public static byte[] Unpack(byte[] d)
        {
            if (!IsPacked(d)) throw new FormatException("SBZ2: not a packed model");
            if (I32(d, 4) != Version) throw new FormatException("SBZ2: unknown version");
            byte[] o;
            try { o = d[2] == 'Z' ? Glb(d) : Lod(d); }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException || e is OverflowException || e is System.IO.InvalidDataException) { throw new FormatException("SBZ2: damaged file", e); }
            if (o.Length != I32(d, 8) || Crc32(o) != BitConverter.ToUInt32(d, 12)) throw new FormatException("SBZ2: checksum mismatch");
            return o;
        }

        static int I32(byte[] d, int o) => BitConverter.ToInt32(d, o);
        static void Room(long n, int len, string what) { if (n < 0 || n > len) throw new FormatException("SBZ2: bad " + what); }

        static byte[] Glb(byte[] d)
        {
            int r = I32(d, 16); Room(24L + r, d.Length, "size"); if (r < 0) throw new FormatException("SBZ2: bad size");
            var rest = new byte[r]; Buffer.BlockCopy(d, 20, rest, 0, r);
            var g = ModelPack.Open(rest);
            int o = 20 + r, n = I32(d, o); o += 4;
            long s = o + (long)n * Head * 4; if (n < 0) throw new FormatException("SBZ2: bad count"); Room(s, d.Length, "count");
            for (int p = 0; p < n; p++, o += Head * 4)
            {
                int nv = I32(d, o), ni = I32(d, o + 4), io = I32(d, o + 8), iw = I32(d, o + 12), k = I32(d, o + 16), op = I32(d, o + 20), on = I32(d, o + 24), ot = I32(d, o + 28), oj = I32(d, o + 32), ow = I32(d, o + 36), st = I32(d, o + 40), jw = I32(d, o + 44), len = I32(d, o + 52);
                if (nv <= 0 || nv > g.Length || ni <= 0 || ni > g.Length || ni % 3 != 0 || (iw != 2 && iw != 4) || (jw != 1 && jw != 2) || k < 0 || k > 23 || st < 0 || len < 0) throw new FormatException("SBZ2: bad primitive");
                Room(s + len, d.Length, "stream");
                var idx = new int[ni]; var m = new Mesh(nv); var c = new Range(d, (int)s, (int)s + len); s += len;
                Indices(c, idx); m.Read(c, idx);
                for (int i = 0; i < ni; i++) { int x = idx[i], a = io + i * iw; g[a] = (byte)x; g[a + 1] = (byte)(x >> 8); if (iw == 4) { g[a + 2] = (byte)(x >> 16); g[a + 3] = (byte)(x >> 24); } }
                float step = 1f / (1 << k);
                for (int v = 0; v < nv; v++)
                {
                    int q = v * st;
                    for (int i = 0; i < 3; i++)
                    {
                        F32(g, op + q + i * 4, m.P[v * 3 + i] * step);
                        int x = m.N[v * 3 + i], a = on + q + i * 2; g[a] = (byte)x; g[a + 1] = (byte)(x >> 8);
                    }
                    for (int i = 0; i < 2; i++) { int x = m.T[v * 2 + i], a = ot + q + i * 2; g[a] = (byte)x; g[a + 1] = (byte)(x >> 8); }
                    for (int i = 0; i < 4; i++) { g[oj + q + i * jw] = (byte)m.J[v * 4 + i]; if (jw == 2) g[oj + q + i * 2 + 1] = 0; F32(g, ow + q + i * 4, m.W[v * 4 + i] * (1f / 256)); }
                }
            }
            return g;
        }

        static void F32(byte[] g, int o, float f)
        {
            int x = BitConverter.SingleToInt32Bits(f);
            g[o] = (byte)x; g[o + 1] = (byte)(x >> 8); g[o + 2] = (byte)(x >> 16); g[o + 3] = (byte)(x >> 24);
        }

        static byte[] Lod(byte[] d)
        {
            if (d.Length < 84) throw new FormatException("SBL2: too short");
            int size = I32(d, 8), nv = I32(d, 20), keep = I32(d, 28), n = I32(d, 32); bool wide = keep > 65535;
            if (nv <= 0 || keep <= 0 || keep > nv || nv > 1 << 24 || n <= 0 || n > 1 << 26 || n % 3 != 0 || size != 72L + keep * 4L + n * (wide ? 4L : 2L)) throw new FormatException("SBL2: bad sizes");
            var o = new byte[size]; o[0] = (byte)'S'; o[1] = (byte)'B'; o[2] = (byte)'L'; o[3] = (byte)'1';
            Buffer.BlockCopy(d, 16, o, 4, 68);
            var c = new Range(d, 84, d.Length); var m = Probs(64); int at = 72;
            for (int v = 0, h = 0, p = 0; v < nv; v++)
            {
                int b = c.Bit(m, h * 2); h = (h * 2 + b) & 63;
                if (b == 1) { BitConverter.GetBytes(v - p).CopyTo(o, at); p = v; at += 4; }
            }
            if (at != 72 + keep * 4) throw new FormatException("SBL2: bad vertex list");
            var idx = new int[n]; Indices(c, idx);
            for (int i = 0; i < n; i++) { int x = idx[i]; o[at++] = (byte)x; o[at++] = (byte)(x >> 8); if (wide) { o[at++] = (byte)(x >> 16); o[at++] = (byte)(x >> 24); } }
            return o;
        }

        static uint[] _crc;
        public static uint Crc32(byte[] b)
        {
            var t = _crc;
            if (t == null)
            {
                t = new uint[256];
                for (uint i = 0; i < 256; i++) { uint x = i; for (int k = 0; k < 8; k++) x = (x & 1) != 0 ? 0xEDB88320u ^ (x >> 1) : x >> 1; t[i] = x; }
                _crc = t;
            }
            uint c = 0xFFFFFFFFu;
            foreach (byte x in b) c = t[(c ^ x) & 255] ^ (c >> 8);
            return ~c;
        }

        // ---- range decoder and number models ----
        static ushort[] Probs(int n) { var p = new ushort[n * 2]; for (int i = 0; i < p.Length; i++) p[i] = 32768; return p; }

        sealed class Range
        {
            readonly byte[] _d; int _p; readonly int _end; uint _range = 0xFFFFFFFF, _code;
            public Range(byte[] d, int from, int to) { _d = d; _p = from + 1; _end = to; for (int i = 0; i < 4; i++) _code = _code << 8 | Next(); }
            uint Next() { if (_p < _end) return _d[_p++]; if (_p++ > _end + 64) throw new FormatException("SBZ2: stream too short"); return 0; }

            public int Bit(ushort[] m, int i)
            {
                int p = m[i], q = m[i + 1]; uint bound = (_range >> 12) * (uint)((p + q) >> 5); int b;
                if (_code >= bound) { _code -= bound; _range -= bound; m[i] = (ushort)(p - (p >> 4)); m[i + 1] = (ushort)(q - (q >> 6)); b = 1; }
                else { _range = bound; m[i] = (ushort)(p + ((65535 - p) >> 4)); m[i + 1] = (ushort)(q + ((65535 - q) >> 6)); b = 0; }
                while (_range < 0x1000000) { _range <<= 8; _code = _code << 8 | Next(); }
                return b;
            }
            public int Raw(int n)
            {
                int v = 0;
                for (int k = 0; k < n; k++)
                {
                    _range >>= 1; int b = 0; if (_code >= _range) { _code -= _range; b = 1; }
                    v = v * 2 + b; while (_range < 0x1000000) { _range <<= 8; _code = _code << 8 | Next(); }
                }
                return v;
            }
            public int Tree(ushort[] m, int ctx, int bits) { int n = 1; for (int k = 0; k < bits; k++) n = n * 2 + Bit(m, ((ctx << bits) + n) * 2); return n - (1 << bits); }
        }

        // unsigned number: its bit length, the three bits after the leading one, the rest raw
        sealed class UInts
        {
            readonly ushort[] _len, _man;
            public UInts(int ctxs) { _len = Probs(ctxs * 32); _man = Probs(ctxs * 32 * 8); }
            public int Read(Range c, int ctx)
            {
                int n = c.Tree(_len, ctx, 5); if (n < 2) return n;
                int at = ((ctx << 5) + n) * 8, top = Math.Min(3, n - 1), low = n - 1 - top, x = 1;
                for (int k = 0; k < top; k++) x = x * 2 + c.Bit(_man, (at + (k == 0 ? 0 : x - 1)) * 2);
                return low > 0 ? (x << low) + c.Raw(low) : x;
            }
        }
        sealed class Ints
        {
            readonly UInts _mag; readonly ushort[] _sign;
            public Ints(int ctxs) { _mag = new UInts(ctxs); _sign = Probs(ctxs); }
            public int Read(Range c, int ctx) { int a = _mag.Read(c, ctx); return a == 0 ? 0 : c.Bit(_sign, ctx * 2) == 1 ? -a : a; }
        }

        static int BitLen(int v) { uint a = (uint)Math.Abs((long)v); int n = 0; while (a != 0) { n++; a >>= 1; } return n; }

        sealed class Edges
        {
            readonly int _mask; readonly int[] _a, _b, _x;
            public Edges(int n) { int s = 1024; while (s < n && s < 262144) s *= 2; _mask = s - 1; _a = new int[s]; _b = new int[s]; _x = new int[s]; for (int i = 0; i < s; i++) _a[i] = -1; }
            int At(int a, int b) => (int)((unchecked((uint)a * 0x9E3779B1u) ^ unchecked((uint)b * 0x85EBCA6Bu)) >> 11) & _mask;
            public void Set(int a, int b, int x) { int i = At(a, b); _a[i] = a; _b[i] = b; _x[i] = x; }
            public int Get(int a, int b) { int i = At(a, b); return _a[i] == a && _b[i] == b ? _x[i] : -1; }
        }

        // ---- the triangle list ----
        static void Indices(Range c, int[] idx) => new IndexReader(c).Read(idx);

        sealed class IndexReader
        {
            readonly Range _c; readonly ushort[] _kind = Probs(64), _eTree = Probs(64), _rot = Probs(16), _nv = Probs(256), _vTree = Probs(64 * 4); readonly Ints _far = new Ints(4);
            readonly int[] _ea = new int[32], _eb = new int[32], _vf = new int[32]; int _ep, _vp, _next, _hist, _last;
            public IndexReader(Range c) { _c = c; for (int i = 0; i < 32; i++) _ea[i] = _eb[i] = _vf[i] = -1; }

            int Vert(int ctx)
            {
                if (_c.Bit(_nv, (ctx * 16 + _hist) * 2) == 1) { _hist = (_hist * 2 + 1) & 7; _last = _next; _vf[_vp++ & 31] = _next; return _next++; }
                _hist = (_hist * 2) & 7; int v;
                if (_c.Bit(_nv, (128 + ctx) * 2) == 1) v = _vf[(_vp - 1 - _c.Tree(_vTree, ctx & 3, 5)) & 31];
                else { v = _last + _far.Read(_c, ctx & 3); _vf[_vp++ & 31] = v; if (v >= _next) _next = v + 1; }
                return _last = v;
            }
            void Add(int x, int y) { int k = _ep++ & 31; _ea[k] = x; _eb[k] = y; }

            public void Read(int[] idx)
            {
                for (int t = 0, h = 1; t < idx.Length; t += 3)
                {
                    int a, b, d, hit = _c.Bit(_kind, h * 2); h = (h * 2 + hit) & 31 | 32;
                    if (hit == 1)
                    {
                        int s = (_ep - 1 - _c.Tree(_eTree, 0, 5)) & 31, p = _eb[s], q = _ea[s], r = _c.Bit(_rot, 0) == 1 ? 1 + _c.Bit(_rot, 2) : 0, o = Vert(0);
                        if (r == 0) { a = p; b = q; d = o; Add(b, d); Add(d, a); }
                        else if (r == 1) { b = p; d = q; a = o; Add(d, a); Add(a, b); }
                        else { d = p; a = q; b = o; Add(a, b); Add(b, d); }
                    }
                    else { a = Vert(1); b = Vert(2); d = Vert(3); Add(a, b); Add(b, d); Add(d, a); }
                    if (a < 0 || b < 0 || d < 0) throw new FormatException("SBZ2: bad index");
                    idx[t] = a; idx[t + 1] = b; idx[t + 2] = d;
                }
            }
        }

        // ---- the vertices, in the order the triangles use them ----
        sealed class Mesh
        {
            const int NB = 16;
            public readonly int[] P, N, T, J, W;
            readonly int _nv; readonly int[] _pid, _nbr, _lastOf, _src, _order, _classes, _rank; readonly bool[] _done;
            readonly ushort[] _same = Probs(64), _pick = Probs(64), _nbTree = Probs(16 * 4); readonly UInts _farDup = new UInts(2); readonly Ints _dp = new Ints(3 * 24 * 4), _du = new Ints(2 * 24 * 4 + 8);
            int _on, _nc, _dupH, _pm = 8, _um = 8, _lastV = -1, _lastU = -1; Edges _edge, _vedge; Range _c;

            public Mesh(int nv)
            {
                _nv = nv; P = new int[nv * 3]; N = new int[nv * 3]; T = new int[nv * 2]; J = new int[nv * 4]; W = new int[nv * 4];
                _pid = new int[nv]; _nbr = new int[nv * NB]; _lastOf = new int[nv]; _src = new int[nv]; _order = new int[nv]; _classes = new int[nv]; _rank = new int[nv]; _done = new bool[nv];
                for (int i = 0; i < nv; i++) _pid[i] = _lastOf[i] = _src[i] = -1;
                for (int i = 0; i < _nbr.Length; i++) _nbr[i] = -1;
            }

            void Link(int a, int b)
            {
                int o = a * NB, k = 0; while (k < NB - 1 && _nbr[o + k] != b) k++;
                for (; k > 0; k--) _nbr[o + k] = _nbr[o + k - 1];
                _nbr[o] = b;
            }

            void Position(int v, int a, int b)
            {
                bool ka = _done[a], kb = _done[b]; int q = ka ? _pid[a] : kb ? _pid[b] : -1, ctx = (ka ? 1 : 0) + (kb ? 1 : 0);
                if (_c.Bit(_same, (ctx * 8 + _dupH) * 2) == 1)
                {
                    _dupH = (_dupH * 2 + 1) & 7;
                    int cls = q >= 0 && _c.Bit(_pick, ctx * 2) == 1 ? _nbr[q * NB + _c.Tree(_nbTree, ctx, 4)] : _classes[_nc - 1 - _farDup.Read(_c, 0)];
                    _pid[v] = cls; _src[v] = _lastOf[cls]; _lastOf[cls] = v;
                    for (int i = 0; i < 3; i++) P[v * 3 + i] = P[cls * 3 + i];
                }
                else
                {
                    _dupH = (_dupH * 2) & 7; _pid[v] = v; _rank[v] = _nc; _classes[_nc++] = v; _lastOf[v] = v;
                    int re = ka ? a : kb ? b : _lastV, x = ka && kb ? _edge.Get(_pid[a], _pid[b]) : -1; _src[v] = re;
                    int mode = x >= 0 ? 2 : ka && kb ? 1 : 0, m = Math.Min(23, _pm);
                    for (int i = 0; i < 3; i++)
                    {
                        int pr = re < 0 ? 0 : x >= 0 ? P[a * 3 + i] + P[b * 3 + i] - P[x * 3 + i] : ka && kb ? (P[a * 3 + i] + P[b * 3 + i]) >> 1 : P[re * 3 + i];
                        int r = _dp.Read(_c, (i * 24 + m) * 4 + mode); P[v * 3 + i] = pr + r; m = Math.Min(23, (m + BitLen(r) + 1) >> 1);
                    }
                    _pm = m;
                }
                _lastV = v;
            }

            void Uv(int v, int a, int b)
            {
                bool ka = _done[a], kb = _done[b]; int x = ka && kb ? _vedge.Get(a, b) : -1;
                int re = ka ? a : kb ? b : _src[v] >= 0 && _src[v] != v ? _src[v] : _lastU, mode = x >= 0 ? 3 : ka && kb ? 2 : ka || kb ? 1 : 0, m = Math.Min(23, _um);
                for (int i = 0; i < 2; i++)
                {
                    int pr = re < 0 ? 0 : T[re * 2 + i];
                    if (x >= 0) pr = Math.Max(0, Math.Min(65535, T[a * 2 + i] + T[b * 2 + i] - T[x * 2 + i])); else if (ka && kb) pr = (T[a * 2 + i] + T[b * 2 + i]) >> 1;
                    int r = _du.Read(_c, (i * 24 + m) * 4 + mode); T[v * 2 + i] = pr + r; m = Math.Min(23, (m + BitLen(r) + 1) >> 1);
                }
                if (mode != 0) _um = m; _lastU = v;
            }

            void One(int v, int a, int b) { Position(v, a, b); Uv(v, a, b); _done[v] = true; _order[_on++] = v; }

            public void Read(Range c, int[] idx)
            {
                _c = c; _edge = new Edges(idx.Length); _vedge = new Edges(idx.Length);
                for (int t = 0; t < idx.Length; t += 3)
                {
                    for (int k = 0; k < 3; k++) if (!_done[idx[t + k]]) One(idx[t + k], idx[t + (k + 1) % 3], idx[t + (k + 2) % 3]);
                    for (int k = 0; k < 3; k++)
                    {
                        int a = idx[t + k], b = idx[t + (k + 1) % 3], x = idx[t + (k + 2) % 3], pa = _pid[a], pb = _pid[b];
                        _edge.Set(pb, pa, x); _vedge.Set(b, a, x); if (pa != pb) { Link(pa, pb); Link(pb, pa); }
                    }
                }
                for (int v = 0; v < _nv; v++) if (!_done[v]) One(v, v, v);
                Skin(); Normals(idx);
            }

            void Skin()
            {
                var c = _c; ushort[] js = Probs(4 * 4 * 2), jm = Probs(4 * 2), jw = Probs(4 * 4), jt = Probs(256 * 4), eq = Probs(4); var wd = new Ints(4 * 4 * 4); int h = 0;
                for (int o = 0; o < _nv; o++)
                {
                    int v = _order[o], s = _src[v] != v ? _src[v] : -1; bool dup = _pid[v] != v;
                    if (s >= 0)
                    {
                        h = c.Bit(eq, (dup ? 2 : h) * 2);
                        if (h == 1) { for (int k = 0; k < 4; k++) { J[v * 4 + k] = J[s * 4 + k]; W[v * 4 + k] = W[s * 4 + k]; } continue; }
                    }
                    int left = 256, ps = 1;
                    for (int k = 0; k < 4; k++)
                    {
                        int pj = s >= 0 ? J[s * 4 + k] : 0, z = left == 0 ? 1 : 0, sm = c.Bit(js, (k * 4 + z * 2 + ps) * 2);
                        J[v * 4 + k] = sm == 1 ? pj : c.Bit(jm, (k * 2 + z) * 2) == 1 ? J[s * 4 + c.Tree(jw, k, 2)] : c.Tree(jt, z, 8);
                        int w;
                        if (z == 1 && k > 0) w = wd.Read(c, 63);
                        else if (k == 3) w = left + wd.Read(c, 62);
                        else
                        {
                            int pw = Math.Min(z == 1 ? 0 : sm == 1 && s >= 0 ? W[s * 4 + k] : k == 0 ? 256 : 0, left);
                            w = pw + wd.Read(c, k * 8 + sm * 4 + (left > 200 ? 3 : left > 100 ? 2 : left > 30 ? 1 : 0));
                        }
                        W[v * 4 + k] = w; left -= w; ps = sm;
                    }
                }
            }

            void Normals(int[] idx)
            {
                var c = _c; var own = new long[_nv * 3]; var all = new long[_nv * 3];
                for (int t = 0; t < idx.Length; t += 3)
                {
                    int a = idx[t] * 3, b = idx[t + 1] * 3, d = idx[t + 2] * 3;
                    long ux = P[b] - P[a], uy = P[b + 1] - P[a + 1], uz = P[b + 2] - P[a + 2], vx = P[d] - P[a], vy = P[d + 1] - P[a + 1], vz = P[d + 2] - P[a + 2];
                    long x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
                    for (int k = 0; k < 3; k++) { int v = idx[t + k] * 3, q = _pid[idx[t + k]] * 3; own[v] += x; own[v + 1] += y; own[v + 2] += z; all[q] += x; all[q + 1] += y; all[q + 2] += z; }
                }
                var lastN = new int[_nv]; var prevN = new int[_nv]; for (int i = 0; i < _nv; i++) lastN[i] = prevN[i] = -1;
                ushort[] eq = Probs(16), which = Probs(8); var d1 = new Ints(24 * 2 * 3); var d3 = new Ints(4); int[] A = new int[3], B = new int[3]; int m = 8, wh = 0, eh = 0;
                for (int o = 0; o < _nv; o++)
                {
                    int v = _order[o], q = _pid[v], hit = 0;
                    for (int s = lastN[q], tries = 0; s >= 0 && tries < 4 && hit == 0; s = prevN[s], tries++)
                    {
                        hit = c.Bit(eq, (tries * 2 + (tries != 0 ? 0 : eh)) * 2); if (tries == 0) eh = hit;
                        if (hit == 1) for (int i = 0; i < 3; i++) N[v * 3 + i] = N[s * 3 + i];
                    }
                    if (hit == 1) continue;
                    Norm(all, q * 3, A); Norm(own, v * 3, B);
                    if (A[0] != B[0] || A[1] != B[1] || A[2] != B[2]) { wh = c.Bit(which, wh * 2); if (wh == 1) { A[0] = B[0]; A[1] = B[1]; A[2] = B[2]; } }
                    int ax = Math.Abs(A[0]), ay = Math.Abs(A[1]), az = Math.Abs(A[2]), k3 = az >= ax && az >= ay ? 2 : ay >= ax ? 1 : 0, k1 = (k3 + 1) % 3, k2 = (k3 + 2) % 3;
                    int r1 = d1.Read(c, m * 2); long n1 = N[v * 3 + k1] = A[k1] + r1; m = Math.Min(23, (m + BitLen(r1) + 1) >> 1);
                    int r2 = d1.Read(c, m * 2 + 1); long n2 = N[v * 3 + k2] = A[k2] + r2; m = Math.Min(23, (m + BitLen(r2) + 1) >> 1);
                    long left = 32767L * 32767 - n1 * n1 - n2 * n2, z = left > 0 ? Isqrt(left) : 0; if (z * z + z < left) z++;
                    if (A[k3] < 0) z = -z;
                    N[v * 3 + k3] = (int)z + d3.Read(c, 0);
                    prevN[v] = lastN[q]; lastN[q] = v;
                }
            }

            static long Isqrt(long v) { long r = (long)Math.Sqrt(v); while (r * r > v) r--; while ((r + 1) * (r + 1) <= v) r++; return r; }
            static int DivRound(long a, long b) { long q = (Math.Abs(a) * 2 + b) / (2 * b); return (int)(a < 0 ? -q : q); }

            // to length 32767, whole numbers only
            static void Norm(long[] f, int o, int[] r)
            {
                long x = f[o], y = f[o + 1], z = f[o + 2], m = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
                if (m == 0) { r[0] = 0; r[1] = 0; r[2] = 32767; return; }
                long s = 1; while (m >= 1048576 * s) s *= 2;
                x /= s; y /= s; z /= s; m = Math.Max(Math.Abs(x), Math.Max(Math.Abs(y), Math.Abs(z)));
                long k = 1; while (m * k < 262144) k *= 2;
                x *= k; y *= k; z *= k; long l = Isqrt(x * x + y * y + z * z);
                r[0] = DivRound(x * 32767, l); r[1] = DivRound(y * 32767, l); r[2] = DivRound(z * 32767, l);
            }
        }
    }
}
