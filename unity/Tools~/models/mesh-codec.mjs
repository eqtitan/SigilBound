// "SBZ2" and "SBL2": the lossless packing of the hero GLBs and their LOD files (Core/MeshCodec.cs is the game's reader; change
// both together and raise VERSION). Every byte comes back exactly: the file holds the CRC-32 of the original, the packer
// unpacks each file once to check, and anything it can't reproduce ships the old way (gzip, "SBZ1").
//
// Why not gzip: it sees bytes, not a mesh. Here every number is predicted from what is already known and only the miss is
// stored, with an adaptive range coder: a triangle from the edges just drawn, a position from the triangle next to it (or as
// "the same place as an earlier vertex", half of all vertices sit on a seam), a UV the same way, skin from the neighbour, a
// normal from the faces around it. All the arithmetic is on whole numbers, so a phone and this script get the same answer.
//
// The same code* functions write and read: with an Encoder c.bit(...) stores the bit it is given, with a Decoder it returns the
// stored one, and the arrays fill up as they go.
//
// SBZ2, little-endian: "SBZ2", int version, int GLB length, uint CRC-32 of the GLB, int R, R bytes (gzip of the GLB with the
// coded numbers zeroed, itself "SBZ1" where that is smaller), int primitives, then per primitive 14 ints: vertices, indices,
// index offset, index bytes (2 or 4), positions are 1/2^this, offset and stride of POSITION, NORMAL, TEXCOORD_0, JOINTS_0 and
// WEIGHTS_0 in the GLB (one shared stride), joint bytes (1 or 2), 0, stream length; then the streams one after the other.
// SBL2: "SBL2", int version, int length and uint CRC-32 of the SBL1 file, its bytes 4-71, then one stream: kept or not for each full
// vertex, then the triangles.
import zlib from "node:zlib";

export const VERSION = 1;

// ---- adaptive binary range coder (LZMA's carry scheme; each probability is the mean of a fast and a slow estimate) ----
const TOP = 0x1000000;
class Encoder {
  constructor() { this.out = Buffer.alloc(1 << 16); this.n = 0; this.low = 0; this.range = 0xffffffff; this.cache = 0; this.pend = 1; this.decoding = false; }
  byte(b) { if (this.n === this.out.length) this.out = Buffer.concat([this.out, Buffer.alloc(this.out.length)]); this.out[this.n++] = b; }
  shift() {
    if (this.low < 0xff000000 || this.low > 0xffffffff) {
      const carry = this.low > 0xffffffff ? 1 : 0; let c = this.cache;
      do { this.byte((c + carry) & 255); c = 0xff; } while (--this.pend);
      this.cache = Math.floor(this.low / TOP) & 255;
    }
    this.pend++; this.low = (this.low % TOP) * 256;
  }
  bit(m, i, b) {
    const p = m[i], q = m[i + 1], bound = Math.imul(this.range >>> 12, (p + q) >>> 5) >>> 0;
    if (b) { this.low += bound; this.range -= bound; m[i] = p - (p >> 4); m[i + 1] = q - (q >> 6); }
    else { this.range = bound; m[i] = p + ((65535 - p) >> 4); m[i + 1] = q + ((65535 - q) >> 6); }
    while (this.range < TOP) { this.range = (this.range * 256) >>> 0; this.shift(); }
    return b;
  }
  raw(v, n) {
    for (let k = n - 1; k >= 0; k--) { this.range = this.range >>> 1; if ((v >>> k) & 1) this.low += this.range; while (this.range < TOP) { this.range = (this.range * 256) >>> 0; this.shift(); } }
    return v;
  }
  finish() { for (let i = 0; i < 5; i++) this.shift(); return this.out.subarray(0, this.n); }
}
class Decoder {
  constructor(d) { this.d = d; this.p = 1; this.range = 0xffffffff; this.code = 0; for (let i = 0; i < 4; i++) this.code = ((this.code << 8) | d[this.p++]) >>> 0; this.decoding = true; }
  next() { this.range = (this.range * 256) >>> 0; this.code = ((this.code << 8) | (this.p < this.d.length ? this.d[this.p] : 0)) >>> 0; this.p++; }
  bit(m, i) {
    const p = m[i], q = m[i + 1], bound = Math.imul(this.range >>> 12, (p + q) >>> 5) >>> 0; let b;
    if (this.code >= bound) { this.code = (this.code - bound) >>> 0; this.range = (this.range - bound) >>> 0; m[i] = p - (p >> 4); m[i + 1] = q - (q >> 6); b = 1; }
    else { this.range = bound; m[i] = p + ((65535 - p) >> 4); m[i + 1] = q + ((65535 - q) >> 6); b = 0; }
    while (this.range < TOP) this.next();
    return b;
  }
  raw(_, n) {
    let v = 0;
    for (let k = 0; k < n; k++) { this.range = this.range >>> 1; let b = 0; if (this.code >= this.range) { this.code = (this.code - this.range) >>> 0; b = 1; } v = v * 2 + b; while (this.range < TOP) this.next(); }
    return v;
  }
}
const probs = (n) => new Uint16Array(n * 2).fill(32768);

// a value of `bits` bits, most significant first, each bit with its own probability per prefix
function tree(c, m, ctx, bits, v) { let n = 1; for (let k = bits - 1; k >= 0; k--) n = n * 2 + c.bit(m, ((ctx << bits) + n) * 2, (v >>> k) & 1); return n - (1 << bits); }
// unsigned number: its bit length (0-31) by tree, then the three bits after the leading one modelled, the rest raw
class UInts {
  constructor(ctxs) { this.len = probs(ctxs * 32); this.man = probs(ctxs * 32 * 8); }
  code(c, ctx, v) {
    const n = tree(c, this.len, ctx, 5, c.decoding ? 0 : v === 0 ? 0 : 32 - Math.clz32(v)); if (n < 2) return n;
    const at = ((ctx << 5) + n) * 8, top = Math.min(3, n - 1), low = n - 1 - top; let x = 1;
    for (let k = 0; k < top; k++) x = x * 2 + c.bit(this.man, (at + (k === 0 ? 0 : x - 1)) * 2, (v >>> (n - 2 - k)) & 1);
    return low > 0 ? x * 2 ** low + c.raw(v & ((1 << low) - 1), low) : x;
  }
}
// signed: magnitude, then the sign as its own bit
class Ints {
  constructor(ctxs) { this.mag = new UInts(ctxs); this.sign = probs(ctxs); }
  code(c, ctx, v) { const a = this.mag.code(c, ctx, Math.abs(v)); return a === 0 ? 0 : c.bit(this.sign, ctx * 2, v < 0 ? 1 : 0) ? -a : a; }
}
const blen = (v) => 32 - Math.clz32(Math.abs(v));

// Directed edge a -> b to a corner number. A plain table where a newer edge overwrites an older one in the same slot: the
// decoder makes the same table, so a lost edge only costs a few bits.
class Edges {
  constructor(n) { let s = 1024; while (s < n && s < 262144) s *= 2; this.mask = s - 1; this.a = new Int32Array(s).fill(-1); this.b = new Int32Array(s); this.x = new Int32Array(s); }
  at(a, b) { return ((Math.imul(a, 0x9e3779b1) ^ Math.imul(b, 0x85ebca6b)) >>> 11) & this.mask; }
  set(a, b, x) { const i = this.at(a, b); this.a[i] = a; this.b[i] = b; this.x[i] = x; }
  get(a, b) { const i = this.at(a, b); return this.a[i] === a && this.b[i] === b ? this.x[i] : -1; }
}

// ---- the triangle list ----
// Numbers are coded relative to `next`, the first vertex not used yet (a list in first-use order costs one bit for a new vertex).
const FE = 32, FV = 32;
function codeIndices(c, idx, nIdx) {
  const kind = probs(64), eTree = probs(64), rot = probs(16), nv = probs(256), vTree = probs(64 * 4), far = new Ints(4);
  const ea = new Int32Array(FE).fill(-1), eb = new Int32Array(FE).fill(-1), vf = new Int32Array(FV).fill(-1);
  let ep = 0, vp = 0, next = 0, hist = 0, last = 0;
  const pushV = (v) => { vf[vp++ & (FV - 1)] = v; };
  const vert = (ctx, v) => {   // new / recent / far
    if (c.bit(nv, (ctx * 16 + hist) * 2, c.decoding ? 0 : v === next ? 1 : 0)) { hist = (hist * 2 + 1) & 7; last = next; pushV(next); return next++; }
    let slot = -1; hist = (hist * 2) & 7;
    if (!c.decoding) for (let k = 0; k < FV; k++) if (vf[(vp - 1 - k) & (FV - 1)] === v) { slot = k; break; }
    if (c.bit(nv, (128 + ctx) * 2, slot >= 0 ? 1 : 0)) { slot = tree(c, vTree, ctx & 3, 5, slot); v = vf[(vp - 1 - slot) & (FV - 1)]; }
    else { v = last + far.code(c, ctx & 3, v - last); pushV(v); if (v >= next) next = v + 1; }
    last = v; return v;
  };
  for (let t = 0, h = 1; t < nIdx; t += 3) {
    let a = idx[t], b = idx[t + 1], d = idx[t + 2], e = -1, r = 0;
    if (!c.decoding) for (let k = 0; k < FE && e < 0; k++) { const s = (ep - 1 - k) & (FE - 1), x = ea[s], y = eb[s]; if (x < 0) break; if (x === b && y === a) { e = k; r = 0; } else if (x === d && y === b) { e = k; r = 1; } else if (x === a && y === d) { e = k; r = 2; } }
    const hit = c.bit(kind, h * 2, e >= 0 ? 1 : 0); h = (h * 2 + hit) & 31 | 32;
    if (hit) {
      e = tree(c, eTree, 0, 5, e); const s = (ep - 1 - e) & (FE - 1), p = eb[s], q = ea[s];   // the shared edge the other way round
      if (c.bit(rot, 0, r === 0 ? 0 : 1)) r = 1 + c.bit(rot, 2, r === 2 ? 1 : 0); else r = 0;
      const o = vert(0, r === 0 ? d : r === 1 ? a : b);
      if (r === 0) { a = p; b = q; d = o; } else if (r === 1) { b = p; d = q; a = o; } else { d = p; a = q; b = o; }
      const add = (x, y) => { const k = ep++ & (FE - 1); ea[k] = x; eb[k] = y; };
      if (r === 0) { add(b, d); add(d, a); } else if (r === 1) { add(d, a); add(a, b); } else { add(a, b); add(b, d); }
    } else {
      a = vert(1, a); b = vert(2, b); d = vert(3, d);
      for (const [x, y] of [[a, b], [b, d], [d, a]]) { const k = ep++ & (FE - 1); ea[k] = x; eb[k] = y; }
    }
    idx[t] = a; idx[t + 1] = b; idx[t + 2] = d;
  }
}

// ---- the vertices, in the order the triangles use them ----
const NB = 16;
function codeVertices(c, idx, nIdx, nv, A) {
  const P = A.pos, T = A.uv, N = A.nrm, J = A.joints, W = A.weights;
  // pid: the position class of a vertex (the first vertex with this position); nbr: the classes met beside it, newest first
  const pid = new Int32Array(nv).fill(-1), done = new Uint8Array(nv), nbr = new Int32Array(nv * NB).fill(-1), nbN = new Uint8Array(nv), lastOf = new Int32Array(nv).fill(-1);
  const src = new Int32Array(nv).fill(-1);   // the vertex a vertex's skin and normal are predicted from
  const order = new Int32Array(nv); let on = 0;
  const same = probs(64), pick = probs(64), nbTree = probs(16 * 4), farDup = new UInts(2), dp = new Ints(3 * 24 * 4), du = new Ints(2 * 24 * 4 + 8);
  const first = c.decoding ? null : new Map();
  const classes = new Int32Array(nv), rank = new Int32Array(nv); let nc = 0;
  const edge = new Edges(nIdx), vedge = new Edges(nIdx);   // the corner across an edge, by position class and by vertex
  const link = (a, b) => { const o = a * NB; for (let k = 0; k < NB; k++) if (nbr[o + k] === b) { for (; k > 0; k--) nbr[o + k] = nbr[o + k - 1]; nbr[o] = b; return; } for (let k = NB - 1; k > 0; k--) nbr[o + k] = nbr[o + k - 1]; nbr[o] = b; };
  let dupH = 0, pm = 8, um = 8, lastV = -1, lastU = -1;
  const posOf = (v, a, b) => {   // vertex v of the triangle v a b
    const ka = done[a], kb = done[b];
    const q = ka ? pid[a] : kb ? pid[b] : -1, ctx = (ka ? 1 : 0) + (kb ? 1 : 0);
    let cls = -1;
    if (!c.decoding) { const key = `${P[v * 3]},${P[v * 3 + 1]},${P[v * 3 + 2]}`; const f = first.get(key); if (f !== undefined) cls = f; else first.set(key, v); }
    if (c.bit(same, (ctx * 8 + dupH) * 2, cls >= 0 ? 1 : 0)) {
      dupH = (dupH * 2 + 1) & 7; let slot = -1;
      if (q >= 0) {
        if (!c.decoding) for (let i = 0; i < NB; i++) if (nbr[q * NB + i] === cls) { slot = i; break; }
        if (c.bit(pick, ctx * 2, slot >= 0 ? 1 : 0)) { slot = tree(c, nbTree, ctx, 4, slot); cls = nbr[q * NB + slot]; }
      }
      if (slot < 0) { const d = farDup.code(c, 0, c.decoding ? 0 : nc - 1 - rank[cls]); cls = classes[nc - 1 - d]; }
      pid[v] = cls; src[v] = lastOf[cls]; lastOf[cls] = v;
      for (let i = 0; i < 3; i++) P[v * 3 + i] = P[cls * 3 + i];
    } else {
      dupH = (dupH * 2) & 7; pid[v] = v; rank[v] = nc; classes[nc++] = v; lastOf[v] = v;
      let ref = ka ? a : kb ? b : lastV, x = -1;
      if (ka && kb) x = edge.get(pid[a], pid[b]);
      src[v] = ref;
      const mode = x >= 0 ? 2 : ka && kb ? 1 : 0; let m = Math.min(23, pm);
      for (let i = 0; i < 3; i++) {
        const pr = ref < 0 ? 0 : x >= 0 ? P[a * 3 + i] + P[b * 3 + i] - P[x * 3 + i] : ka && kb ? (P[a * 3 + i] + P[b * 3 + i]) >> 1 : P[ref * 3 + i];
        const r = dp.code(c, (i * 24 + m) * 4 + mode, P[v * 3 + i] - pr); P[v * 3 + i] = pr + r; m = Math.min(23, (m + blen(r) + 1) >> 1);
      }
      pm = m;
    }
    lastV = v;
  };
  const uvOf = (v, a, b) => {
    const ka = done[a], kb = done[b], x = ka && kb ? vedge.get(a, b) : -1;
    const ref = ka ? a : kb ? b : src[v] >= 0 && src[v] !== v ? src[v] : lastU, mode = x >= 0 ? 3 : ka && kb ? 2 : ka || kb ? 1 : 0;
    let m = Math.min(23, um);
    for (let i = 0; i < 2; i++) {
      let pr = ref < 0 ? 0 : T[ref * 2 + i];
      if (x >= 0) pr = Math.max(0, Math.min(65535, T[a * 2 + i] + T[b * 2 + i] - T[x * 2 + i])); else if (ka && kb) pr = (T[a * 2 + i] + T[b * 2 + i]) >> 1;
      const r = du.code(c, (i * 24 + m) * 4 + mode, T[v * 2 + i] - pr); T[v * 2 + i] = pr + r; m = Math.min(23, (m + blen(r) + 1) >> 1);
    }
    if (mode) um = m; lastU = v;
  };
  const one = (v, a, b) => { posOf(v, a, b); uvOf(v, a, b); done[v] = 1; order[on++] = v; };
  for (let t = 0; t < nIdx; t += 3) {
    for (let k = 0; k < 3; k++) if (!done[idx[t + k]]) one(idx[t + k], idx[t + (k + 1) % 3], idx[t + (k + 2) % 3]);
    for (let k = 0; k < 3; k++) {
      const a = idx[t + k], b = idx[t + (k + 1) % 3], x = idx[t + (k + 2) % 3], pa = pid[a], pb = pid[b];
      edge.set(pb, pa, x); vedge.set(b, a, x); if (pa !== pb) { link(pa, pb); link(pb, pa); }
    }
  }
  // vertices no triangle uses: against the one before
  for (let v = 0; v < nv; v++) if (!done[v]) one(v, v, v);

  {
    const js = probs(4 * 4 * 2), jm = probs(4 * 2), jw = probs(4 * 4), jt = probs(256 * 4), wd = new Ints(4 * 4 * 4), eq = probs(4); let h = 0;
    for (let o = 0; o < nv; o++) {
      const v = order[o], s = src[v] >= 0 && src[v] !== v ? src[v] : -1, dup = pid[v] !== v ? 1 : 0;
      if (s >= 0) {
        let e = 1; if (!c.decoding) for (let k = 0; k < 4; k++) if (J[v * 4 + k] !== J[s * 4 + k] || W[v * 4 + k] !== W[s * 4 + k]) e = 0;
        h = c.bit(eq, (dup * 2 + (dup ? 0 : h)) * 2, e);
        if (h) { for (let k = 0; k < 4; k++) { J[v * 4 + k] = J[s * 4 + k]; W[v * 4 + k] = W[s * 4 + k]; } continue; }
      }
      let left = 256, ps = 1;
      for (let k = 0; k < 4; k++) {
        const pj = s >= 0 ? J[s * 4 + k] : 0, z = left === 0 ? 1 : 0; let j = J[v * 4 + k];
        const sm = c.bit(js, (k * 4 + z * 2 + ps) * 2, j === pj ? 1 : 0);
        if (sm) j = pj; else {
          let hit = -1; if (s >= 0 && !c.decoding) for (let q = 0; q < 4; q++) if (q !== k && J[s * 4 + q] === j) { hit = q; break; }
          if (c.bit(jm, (k * 2 + z) * 2, hit >= 0 ? 1 : 0)) { hit = tree(c, jw, k, 2, hit); j = J[s * 4 + hit]; } else j = tree(c, jt, z, 8, j);
        }
        J[v * 4 + k] = j;
        const pw = z ? 0 : sm && s >= 0 ? W[s * 4 + k] : k === 0 ? 256 : 0;
        const w = z && k > 0 ? wd.code(c, 63, W[v * 4 + k]) : k === 3 ? left + wd.code(c, 62, W[v * 4 + 3] - left) : Math.min(pw, left) + wd.code(c, k * 8 + sm * 4 + (left > 200 ? 3 : left > 100 ? 2 : left > 30 ? 1 : 0), W[v * 4 + k] - Math.min(pw, left));
        W[v * 4 + k] = w; left -= w; ps = sm;
      }
    }
  }
  codeNormals(c, idx, nIdx, nv, P, N, pid, order);
}

const isqrt = (v) => { let r = Math.floor(Math.sqrt(v)); while (r * r > v) r--; while ((r + 1) * (r + 1) <= v) r++; return r; };
const divr = (a, b) => { const s = a < 0 ? -1 : 1, q = Math.floor((Math.abs(a) * 2 + b) / (2 * b)); return s * q; };
function codeNormals(c, idx, nIdx, nv, P, N, pid, order) {
  const own = new Float64Array(nv * 3), all = new Float64Array(nv * 3);
  for (let t = 0; t < nIdx; t += 3) {
    const a = idx[t] * 3, b = idx[t + 1] * 3, d = idx[t + 2] * 3;
    const ux = P[b] - P[a], uy = P[b + 1] - P[a + 1], uz = P[b + 2] - P[a + 2], vx = P[d] - P[a], vy = P[d + 1] - P[a + 1], vz = P[d + 2] - P[a + 2];
    const x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
    for (let k = 0; k < 3; k++) { const v = idx[t + k], q = pid[v]; own[v * 3] += x; own[v * 3 + 1] += y; own[v * 3 + 2] += z; all[q * 3] += x; all[q * 3 + 1] += y; all[q * 3 + 2] += z; }
  }
  const lastN = new Int32Array(nv).fill(-1), prevN = new Int32Array(nv).fill(-1), eq = probs(16), which = probs(8), d1 = new Ints(24 * 2 * 3), d3 = new Ints(4), A = [0, 0, 0], B = [0, 0, 0];
  let m = 8, wh = 0, eh = 0;
  for (let o = 0; o < nv; o++) {
    const v = order[o], q = pid[v]; let hit = 0;
    for (let s = lastN[q], tries = 0; s >= 0 && tries < 4 && !hit; s = prevN[s], tries++) {   // the normal of a vertex at the same place
      hit = c.bit(eq, (tries * 2 + (tries ? 0 : eh)) * 2, N[s * 3] === N[v * 3] && N[s * 3 + 1] === N[v * 3 + 1] && N[s * 3 + 2] === N[v * 3 + 2] ? 1 : 0); if (!tries) eh = hit;
      if (hit) for (let i = 0; i < 3; i++) N[v * 3 + i] = N[s * 3 + i];
    }
    if (hit) { continue; }
    for (let i = 0; i < 3; i++) { A[i] = all[q * 3 + i]; B[i] = own[v * 3 + i]; }
    norm(A); norm(B);
    if (A[0] !== B[0] || A[1] !== B[1] || A[2] !== B[2]) {
      let da = 0, db = 0; if (!c.decoding) for (let i = 0; i < 3; i++) { da += Math.abs(N[v * 3 + i] - A[i]); db += Math.abs(N[v * 3 + i] - B[i]); }
      wh = c.bit(which, wh * 2, db < da ? 1 : 0); if (wh) for (let i = 0; i < 3; i++) A[i] = B[i];
    }
    // the largest predicted component comes last: the length (32767) gives it, up to its sign and a unit of rounding
    const ax = Math.abs(A[0]), ay = Math.abs(A[1]), az = Math.abs(A[2]), k3 = az >= ax && az >= ay ? 2 : ay >= ax ? 1 : 0, k1 = (k3 + 1) % 3, k2 = (k3 + 2) % 3;
    const r1 = d1.code(c, m * 2, N[v * 3 + k1] - A[k1]); N[v * 3 + k1] = A[k1] + r1; m = Math.min(23, (m + blen(r1) + 1) >> 1);
    const r2 = d1.code(c, m * 2 + 1, N[v * 3 + k2] - A[k2]); N[v * 3 + k2] = A[k2] + r2; m = Math.min(23, (m + blen(r2) + 1) >> 1);
    const left = 32767 * 32767 - N[v * 3 + k1] * N[v * 3 + k1] - N[v * 3 + k2] * N[v * 3 + k2]; let z = left > 0 ? isqrt(left) : 0; if (z * z + z < left) z++;
    if (A[k3] < 0) z = -z;
    N[v * 3 + k3] = z + d3.code(c, 0, N[v * 3 + k3] - z);
    prevN[v] = lastN[q]; lastN[q] = v;
  }
}
function norm(a) {   // to length 32767, whole numbers only, so every machine gets the same
  const m = Math.max(Math.abs(a[0]), Math.abs(a[1]), Math.abs(a[2])); if (m === 0) { a[0] = 0; a[1] = 0; a[2] = 32767; return; }
  let s = 1; while (m / s >= 1048576) s *= 2;
  const x = Math.trunc(a[0] / s), y = Math.trunc(a[1] / s), z = Math.trunc(a[2] / s); let k = 1; const mm = Math.max(Math.abs(x), Math.abs(y), Math.abs(z)); while (mm * k < 262144) k *= 2;
  const X = x * k, Y = y * k, Z = z * k, l = isqrt(X * X + Y * Y + Z * Z);
  a[0] = divr(X * 32767, l); a[1] = divr(Y * 32767, l); a[2] = divr(Z * 32767, l);
}

// ---- the files ----
const CRC = Uint32Array.from({ length: 256 }, (_, i) => { for (let k = 0; k < 8; k++) i = i & 1 ? 0xedb88320 ^ (i >>> 1) : i >>> 1; return i; });
const crc = (b) => { let c = -1; for (const x of b) c = CRC[(c ^ x) & 255] ^ (c >>> 8); return ~c >>> 0; };
const COMP = { 5120: 1, 5121: 1, 5122: 2, 5123: 2, 5125: 4, 5126: 4 }, NUM = { SCALAR: 1, VEC2: 2, VEC3: 3, VEC4: 4 };
const HEAD = 14;
const arrays = (nv) => ({ pos: new Int32Array(nv * 3), nrm: new Int32Array(nv * 3), uv: new Int32Array(nv * 2), joints: new Int32Array(nv * 4), weights: new Int32Array(nv * 4) });

// The numbers of one primitive between the GLB `g` and whole-number arrays. each(offset, get, set) for every coded number.
function readPrim(g, h, idx, A) {
  const [nv, ni, io, iw, k, op, on, ot, oj, ow, st, jw] = h, s = 2 ** k;
  for (let i = 0; i < ni; i++) idx[i] = iw === 2 ? g.readUInt16LE(io + i * 2) : g.readUInt32LE(io + i * 4);
  for (let v = 0; v < nv; v++) {
    const o = v * st;
    for (let i = 0; i < 3; i++) { A.pos[v * 3 + i] = g.readFloatLE(op + o + i * 4) * s; A.nrm[v * 3 + i] = g.readInt16LE(on + o + i * 2); }
    for (let i = 0; i < 2; i++) A.uv[v * 2 + i] = g.readUInt16LE(ot + o + i * 2);
    for (let i = 0; i < 4; i++) { A.joints[v * 4 + i] = jw === 1 ? g[oj + o + i] : g.readUInt16LE(oj + o + i * 2); A.weights[v * 4 + i] = g.readFloatLE(ow + o + i * 4) * 256; }
  }
}
function writePrim(g, h, idx, A) {
  const [nv, ni, io, iw, k, op, on, ot, oj, ow, st, jw] = h, s = 2 ** k;
  for (let i = 0; i < ni; i++) if (iw === 2) g.writeUInt16LE(idx[i], io + i * 2); else g.writeUInt32LE(idx[i], io + i * 4);
  for (let v = 0; v < nv; v++) {
    const o = v * st;
    for (let i = 0; i < 3; i++) { g.writeFloatLE(A.pos[v * 3 + i] / s, op + o + i * 4); g.writeInt16LE(A.nrm[v * 3 + i], on + o + i * 2); }
    for (let i = 0; i < 2; i++) g.writeUInt16LE(A.uv[v * 2 + i], ot + o + i * 2);
    for (let i = 0; i < 4; i++) { if (jw === 1) g[oj + o + i] = A.joints[v * 4 + i]; else g.writeUInt16LE(A.joints[v * 4 + i], oj + o + i * 2); g.writeFloatLE(A.weights[v * 4 + i] / 256, ow + o + i * 4); }
  }
}

// The header of a primitive this codec can take (a triangle list with the hero layout), or null.
function primHead(g, js, bin, p) {
  if ((p.mode ?? 4) !== 4 || p.indices == null) return null;
  const at = (i, type, comps) => {
    const a = i == null ? null : js.accessors[i]; if (!a || a.sparse || a.bufferView == null || a.type !== type || !comps.includes(a.componentType)) return null;
    const v = js.bufferViews[a.bufferView]; if (v.buffer) return null;
    return { n: a.count, off: bin + (v.byteOffset || 0) + (a.byteOffset || 0), size: COMP[a.componentType], stride: v.byteStride || COMP[a.componentType] * NUM[type] };
  };
  const q = p.attributes, I = at(p.indices, "SCALAR", [5123, 5125]), P = at(q.POSITION, "VEC3", [5126]), N = at(q.NORMAL, "VEC3", [5122]), T = at(q.TEXCOORD_0, "VEC2", [5123]), J = at(q.JOINTS_0, "VEC4", [5121, 5123]), W = at(q.WEIGHTS_0, "VEC4", [5126]);
  if (!I || !P || !N || !T || !J || !W || [N, T, J, W].some((x) => x.n !== P.n || x.stride !== P.stride) || I.stride !== I.size || I.n % 3 || !I.n || !P.n) return null;
  let k = -1;   // positions as whole steps of 1/2^k
  for (let e = 0; e < 24 && k < 0; e++) { const s = 2 ** e; let ok = true; for (let v = 0; v < P.n && ok; v++) for (let i = 0; i < 3; i++) { const x = g.readFloatLE(P.off + v * P.stride + i * 4) * s; if (!Number.isInteger(x) || Math.abs(x) >= 1048576) { ok = false; break; } } if (ok) k = e; }
  if (k < 0) return null;
  for (let v = 0; v < P.n; v++) for (let i = 0; i < 4; i++) { const x = g.readFloatLE(W.off + v * W.stride + i * 4) * 256; if (!Number.isInteger(x) || x < 0 || x > 256) return null; }
  if (J.size === 2) for (let v = 0; v < P.n; v++) for (let i = 0; i < 4; i++) if (g.readUInt16LE(J.off + v * J.stride + i * 2) > 255) return null;
  return [P.n, I.n, I.off, I.size, k, P.off, N.off, T.off, J.off, W.off, P.stride, J.size, 0, 0];
}

// GLB -> SBZ2, or null when it doesn't fit or doesn't come back exactly. packRest: the smaller of gzip and gzip of SBZ1.
export function packGlb(g, packRest = (b) => zlib.gzipSync(b, { level: 9 })) {
  if (g.length < 28 || g.toString("latin1", 0, 4) !== "glTF" || g.readUInt32LE(16) !== 0x4e4f534a) return null;
  const jl = g.readUInt32LE(12), js = JSON.parse(g.toString("utf8", 20, 20 + jl)), heads = [], streams = [], rest = Buffer.from(g), used = new Set();
  for (const m of js.meshes || []) for (const p of m.primitives) {
    const mine = [p.indices, ...["POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"].map((n) => p.attributes[n])];
    if (mine.some((i) => used.has(i))) continue;
    const h = primHead(g, js, 28 + jl, p); if (!h) continue;
    mine.forEach((i) => used.add(i));
    const idx = new Int32Array(h[1]), A = arrays(h[0]), c = new Encoder();
    readPrim(g, h, idx, A); if (idx.some((v) => v >= h[0])) return null;
    codeIndices(c, idx, h[1]); codeVertices(c, idx, h[1], h[0], A);
    const s = Buffer.from(c.finish()); h[HEAD - 1] = s.length; heads.push(h); streams.push(s);
    writePrim(rest, h, new Int32Array(h[1]), arrays(h[0]));
  }
  if (!heads.length) return null;
  const r = packRest(rest), b = Buffer.alloc(24 + r.length + heads.length * HEAD * 4);
  b.write("SBZ2", 0, "latin1"); b.writeInt32LE(VERSION, 4); b.writeInt32LE(g.length, 8); b.writeUInt32LE(crc(g), 12); b.writeInt32LE(r.length, 16); r.copy(b, 20);
  let o = 20 + r.length; b.writeInt32LE(heads.length, o); o += 4;
  for (const h of heads) for (const x of h) { b.writeInt32LE(x, o); o += 4; }
  const out = Buffer.concat([b, ...streams]);
  try { return openModel(out).equals(g) ? out : null; } catch { return null; }
}

// SBL1 bytes (a LOD file, Core/HdLod.cs) -> SBL2, or null.
export function packLod(d) {
  const nv = d.readInt32LE(8), keep = d.readInt32LE(16), n = d.readInt32LE(20), wide = keep > 65535, c = new Encoder(), kept = new Uint8Array(nv), idx = new Int32Array(n);
  for (let i = 0, v = 0; i < keep; i++) { v += d.readInt32LE(72 + i * 4); kept[v] = 1; }
  for (let i = 0; i < n; i++) idx[i] = wide ? d.readUInt32LE(72 + keep * 4 + i * 4) : d.readUInt16LE(72 + keep * 4 + i * 2);
  codeKept(c, kept, nv); codeIndices(c, idx, n);
  const b = Buffer.alloc(84); b.write("SBL2", 0, "latin1"); b.writeInt32LE(VERSION, 4); b.writeInt32LE(d.length, 8); b.writeUInt32LE(crc(d), 12); d.copy(b, 16, 4, 72);
  const out = Buffer.concat([b, c.finish()]);
  try { return openModel(out).equals(d) ? out : null; } catch { return null; }
}
function codeKept(c, kept, nv) { const m = probs(64); for (let v = 0, h = 0; v < nv; v++) { kept[v] = c.bit(m, h * 2, kept[v]); h = (h * 2 + kept[v]) & 63; } }

function openSbl2(d) {
  const nv = d.readInt32LE(20), keep = d.readInt32LE(28), n = d.readInt32LE(32), wide = keep > 65535, out = Buffer.alloc(d.readInt32LE(8)), c = new Decoder(d.subarray(84)), kept = new Uint8Array(nv), idx = new Int32Array(n);
  out.write("SBL1", 0, "latin1"); d.copy(out, 4, 16, 84); codeKept(c, kept, nv); codeIndices(c, idx, n);
  let o = 72; for (let v = 0, p = 0; v < nv; v++) if (kept[v]) { out.writeInt32LE(v - p, o); p = v; o += 4; }
  for (let i = 0; i < n; i++) { if (wide) { out.writeUInt32LE(idx[i], o); o += 4; } else { out.writeUInt16LE(idx[i], o); o += 2; } }
  return out;
}
function openSbz2(d) {
  const R = d.readInt32LE(16), g = Buffer.from(openModel(d.subarray(20, 20 + R))); let o = 20 + R; const n = d.readInt32LE(o); o += 4; let s = o + n * HEAD * 4;
  for (let p = 0; p < n; p++) {
    const h = Array.from({ length: HEAD }, (_, i) => d.readInt32LE(o + i * 4)), idx = new Int32Array(h[1]), A = arrays(h[0]), c = new Decoder(d.subarray(s, s + h[HEAD - 1])); o += HEAD * 4; s += h[HEAD - 1];
    codeIndices(c, idx, h[1]); codeVertices(c, idx, h[1], h[0], A); writePrim(g, h, idx, A);
  }
  return g;
}
function openSbz1(d) {
  const n = d.readInt32LE(8), head = 12 + n * 12, glb = Buffer.from(d.subarray(head));
  for (let r = 0; r < n; r++) {
    const off = d.readInt32LE(12 + r * 12), len = d.readInt32LE(16 + r * 12), stride = d.readInt32LE(20 + r * 12), count = len / stride;
    for (let k = 0; k < stride; k++) for (let i = 0, src = head + off + k * count, dst = off + k; i < count; i++, dst += stride) glb[dst] = d[src + i];
  }
  return glb;
}

// Any shipped model file (.glbz, .sbl) -> its plain bytes. The game's twin is ModelPack.Open.
export function openModel(d) {
  if (d.length > 2 && d[0] === 0x1f && d[1] === 0x8b) return openModel(zlib.gunzipSync(d));
  const magic = d.toString("latin1", 0, 4);
  if (magic === "SBZ1") return openSbz1(d);
  if (magic !== "SBZ2" && magic !== "SBL2") return d;
  if (d.readInt32LE(4) !== VERSION) throw new Error(`${magic}: unknown version`);
  const out = magic === "SBZ2" ? openSbz2(d) : openSbl2(d);
  if (out.length !== d.readInt32LE(8) || crc(out) !== d.readUInt32LE(12)) throw new Error(`${magic}: checksum mismatch`);
  return out;
}
