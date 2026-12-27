// Give a hero the thing they hold in the portrait (2026-12-26): Nerys's ring of ice, Tobias's lute, Brann's forge gauntlets. Takes the
// placeholder pieces off the hand and builds the new one, stiff on the hand (and the cuffs on the forearms). hand_tile.py paints one
// swatch for each material into the atlas space the old pieces leave free.
//
//   node hand_make.mjs cut  ID IN.glb OUT.glb
//   node hand_make.mjs make ID IN.glb OUT.glb TILE.json
import fs from "node:fs";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero } from "./tear_check.mjs";

const [mode, id, src, out, tileFile] = process.argv.slice(2);
const h = loadHero(src), bones = h.joints.map((j) => h.names[j]), nv = h.nv, io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(src);
const prim = doc.getRoot().listMeshes()[0].listPrimitives()[0], I = prim.getIndices(), idx = I.getArray(), keep = [];
if (prim.getAttribute("POSITION").getCount() !== nv) throw new Error("vertex count");
if (prim.listTargets().length) throw new Error("face shapes not handled");
const key = new Map(), rep = Int32Array.from({ length: nv }, (_, i) => { const k = [0, 1, 2].map((q) => Math.round(h.P[i * 3 + q] * 1e4)).join(); if (!key.has(k)) key.set(k, i); return key.get(k); });
const par = Int32Array.from({ length: nv }, (_, i) => i), find = (x) => { while (par[x] !== x) { par[x] = par[par[x]]; x = par[x]; } return x; };
for (let t = 0; t < idx.length; t += 3) { const a = find(rep[idx[t]]); par[find(rep[idx[t + 1]])] = a; par[find(rep[idx[t + 2]])] = a; }
const old = new Map(), HR = bones.indexOf("hand_r");                          // a placeholder is a piece that follows the right hand and nothing else
for (let i = 0; i < nv; i++) { const r = find(rep[i]); for (let k = 0; k < 4; k++) if (h.W[i * 4 + k] > 0.02 && h.J[i * 4 + k] !== HR) old.set(r, false); if (!old.has(r)) old.set(r, true); }
for (let t = 0; t < idx.length; t += 3) if (!old.get(find(rep[idx[t]]))) keep.push(idx[t], idx[t + 1], idx[t + 2]);
console.log(`${id}: ${(idx.length - keep.length) / 3} triangles off the hand`);
const add = { POSITION: [], NORMAL: [], TEXCOORD_0: [], JOINTS_0: [], WEIGHTS_0: [] };
if (mode === "make") {
  const T = JSON.parse(fs.readFileSync(tileFile, "utf8")), { PI, sin, cos } = Math, circ = (n) => Array.from({ length: n + 1 }, (_, i) => 2 * PI * i / n);
  const fold = (x) => 1 - Math.abs(1 - (x % 2));                               // a swatch does not tile, so it runs there and back
  // rows of points; every sheet is turned so that it faces away from `mid` (a point, or one point for each row)
  const sheet = (bone, mat, rows, mid, su = 1, sv = 1) => { const b = bones.indexOf(bone), [u, v, w, hh] = T[mat], C = rows[0].length, V = rows.flatMap((row, q) => row.map((p, i) => ({ p, q, uv: [u + w * fold(i / (C - 1) * su), v + hh * fold(q / (rows.length - 1) * sv)] })));
    let F = []; for (let q = 0; q + 1 < rows.length; q++) for (let i = 0; i + 1 < C; i++) { const a = q * C + i; F.push([a, a + 1, a + C], [a + 1, a + C + 1, a + C]); }
    const N = (f) => { const [a, b, c] = f.map((i) => V[i].p), e = b.map((x, i) => x - a[i]), g = c.map((x, i) => x - a[i]); return [e[1] * g[2] - e[2] * g[1], e[2] * g[0] - e[0] * g[2], e[0] * g[1] - e[1] * g[0]]; };
    F = F.filter((f) => Math.hypot(...N(f)) > 1e-10); let s = 0; for (const f of F) { const n = N(f), o = Array.isArray(mid[0]) ? mid[V[f[0]].q] : mid; s += n.reduce((a, x, i) => a + x * (V[f[0]].p[i] - o[i]), 0); } if (s < 0) F = F.map((f) => [f[0], f[2], f[1]]);
    const sum = new Map(), k = (p) => p.map((x) => Math.round(x * 1e5)).join(); for (const f of F) { const n = N(f); for (const i of f) { const m = sum.get(k(V[i].p)) || [0, 0, 0]; sum.set(k(V[i].p), m.map((x, q) => x + n[q])); } }
    const b0 = nv + add.POSITION.length / 3; for (const x of V) { const n = sum.get(k(x.p)) || [0, 1, 0], l = Math.hypot(...n) || 1; add.POSITION.push(...x.p); add.NORMAL.push(...n.map((y) => y / l)); add.TEXCOORD_0.push(...x.uv); add.JOINTS_0.push(b, 0, 0, 0); add.WEIGHTS_0.push(1, 0, 0, 0); }
    for (const f of F) keep.push(...f.map((i) => b0 + i)); };
  const frame = (o, d, up) => { const l = Math.hypot(...d), z = d.map((x) => x / l), dot = up.reduce((a, x, i) => a + x * z[i], 0), y0 = up.map((x, i) => x - dot * z[i]), m = Math.hypot(...y0), y = y0.map((x) => x / m), x = [y[1] * z[2] - y[2] * z[1], y[2] * z[0] - y[0] * z[2], y[0] * z[1] - y[1] * z[0]]; return (a, b, c) => o.map((q, i) => q + x[i] * a + y[i] * b + z[i] * c); };
  const rod = (bone, mat, f, prof, n = 8, sx = 1, sy = 1) => { const A = circ(n); sheet(bone, mat, prof.map(([c, r, dx = 0, dy = 0]) => A.map((a) => f(dx + sin(a) * r * sx, dy + cos(a) * r * sy, c))), prof.map(([c, , dx = 0, dy = 0]) => f(dx, dy, c))); };
  if (id === "nerys") { const f = frame([-0.79, 1.39, 0.2], [0, 1, 0], [0, 0, -1]), R = 0.27, n = 28, A = circ(n), wob = (a) => 1 + 0.02 * sin(a * 7) + 0.012 * sin(a * 13);   // f: x, y in the ring's plane, z through it
    const tube = (R0, r, mat, m) => sheet("hand_r", mat, circ(m).map((b) => A.map((a) => f(sin(a) * (R0 * wob(a) + r * cos(b)), cos(a) * (R0 * wob(a) + r * cos(b)), r * 1.25 * sin(b)))), f(0, 0, 0), 4);
    const side = (z, dir) => sheet("hand_r", "pane", [0, 0.35, 0.7, 1].map((t) => A.map((a) => f(sin(a) * R * t, cos(a) * R * t, z * (1 - t ** 4) * 1.6))), f(0, 0, -dir * 0.3), 1, 1);
    tube(R, 0.02, "ice", 8); side(0.004, 1); side(-0.004, -1);
    for (let i = 0; i < 15; i++) { const a = 2 * PI * (i + 0.3 * sin(i * 5)) / 15, L = 0.035 + 0.045 * Math.abs(sin(i * 2.3)), o = f(sin(a) * R, cos(a) * R, 0), e = f(sin(a) * (R + 1), cos(a) * (R + 1), 0).map((x, q) => x - f(sin(a) * R, cos(a) * R, 0)[q]); rod("hand_r", "ice", frame(o, e, [0.1, 1, 0.1]), [[0.008, 0], [0.0081, 0.015], [0.02 + L * 0.4, 0.009, 0.003], [0.02 + L, 0]], 5); }
    rod("hand_r", "grip", frame([-0.715, 1.39, -0.04], [-0.2, 0, 1], [0, 1, 0]), [[-0.055, 0], [-0.05, 0.015], [0.05, 0.014], [0.055, 0]], 7); }
  if (id === "tobias") { const f = frame([-0.70, 1.415, -0.3], [-0.24, 0, 1], [0, 1, 0]), n = 12;   // z along the neck, y out of the soundboard
    const w = [[-0.15, 0], [-0.145, 0.045], [-0.115, 0.092], [-0.07, 0.117], [-0.02, 0.12], [0.03, 0.106], [0.08, 0.078], [0.125, 0.046], [0.165, 0.024]], half = Array.from({ length: n + 1 }, (_, i) => PI * i / n);
    sheet("hand_r", "ribs", w.map(([z, r]) => half.map((a) => f(cos(a) * r, -sin(a) * r * 0.85, z))), w.map(([z]) => f(0, 0.01, z)));
    sheet("hand_r", "board", w.map(([z, r]) => [-1, -0.5, 0, 0.5, 1].map((e) => f(e * r, 0.001, z))), f(0, -1, 0));
    sheet("hand_r", "dark", [[-1, -1], [1, -1]].map(([x]) => [0.1, 0.17, 0.3, 0.46].map((z) => f(x * (0.019 - z * 0.012), 0.008, z))), f(0, -1, 0.2));
    rod("hand_r", "ribs", f0(f), [[0.12, 0.018], [0.3, 0.0155], [0.46, 0.013]], 8, 1, 0.8); function f0(g) { return (a, b, c) => g(a, b - 0.006, c); }
    const hd = frame(f(0, 0, 0.45), f(0, -0.45, 1).map((x, i) => x - f(0, 0, 0)[i]), [0, 1, 0]); rod("hand_r", "dark", hd, [[0, 0], [0.002, 0.018], [0.09, 0.021], [0.1, 0.012], [0.104, 0]], 8, 1, 0.55);
    for (const s of [-1, 1]) for (let i = 0; i < 3; i++) rod("hand_r", "board", frame(hd(s * 0.014, 0, 0.022 + i * 0.027), hd(s, 0, 0).map((x, q) => x - hd(0, 0, 0)[q]), [0.1, 1, 0]), [[0, 0.004], [0.018, 0.004], [0.022, 0.008], [0.03, 0.007], [0.032, 0]], 5);
    for (let i = 0; i < 4; i++) { const x = (i - 1.5) * 0.009; sheet("hand_r", "string", [-0.0011, 0.0011].map((e) => [-0.085, 0.45].map((z) => f(x * (z < 0 ? 1.5 : 0.8) + e, z < 0 ? 0.009 : 0.013, z))), f(0, -1, 0.2)); }
    rod("hand_r", "dark", frame(f(-0.035, 0.004, -0.088), f(1, 0, 0).map((x, q) => x - f(0, 0, 0)[q]), [0, 1, 0]), [[0, 0], [0.001, 0.006], [0.069, 0.006], [0.07, 0]], 5);
    sheet("hand_r", "dark", [circ(12).map((a) => f(sin(a) * 0.026, 0.003, 0.035 + cos(a) * 0.026)), circ(12).map(() => f(0, 0.003, 0.035))], f(0, -1, 0)); }
  if (id === "brann") for (const s of [-1, 1]) { const S = s < 0 ? "r" : "l", f = frame([s * 0.55, 1.425, -0.05], [s, 0, 0], [0, 1, 0]), fore = "lowerarm_" + S, hand = "hand_" + S;   // z along the arm
    const box = (open, bone, mat, n = 16) => { const prof = [[open[0][0] + 0.004, 0, 0], ...open, ...(open.at(-1)[1] ? [[open.at(-1)[0] - 0.004, 0, 0]] : [])];   // closed inside the arm
      const A = circ(n), q = (v) => Math.sign(v) * Math.abs(v) ** 0.62; sheet(bone, mat, prof.map(([z, rx, ry]) => A.map((a) => f(q(sin(a)) * rx, q(cos(a)) * ry, z))), prof.map(([z]) => f(0, 0, z)), 2); };
    box([[-0.03, 0.052, 0.05], [-0.034, 0.068, 0.064], [-0.01, 0.072, 0.068], [0.005, 0.066, 0.062]], fore, "edge"); box([[0, 0.066, 0.062], [0.06, 0.076, 0.071], [0.11, 0.086, 0.08], [0.115, 0.074, 0.07]], fore, "iron"); box([[0.108, 0.07, 0.066], [0.15, 0.068, 0.062]], fore, "glow");
    box([[0.128, 0.05, 0.05], [0.132, 0.092, 0.08], [0.15, 0.1, 0.088], [0.17, 0.094, 0.083]], hand, "edge"); box([[0.165, 0.09, 0.08], [0.2, 0.1, 0.088], [0.29, 0.104, 0.09], [0.335, 0.096, 0.08], [0.355, 0.075, 0.06], [0.358, 0, 0]], hand, "iron");
    for (let i = 0; i < 4; i++) { const x = (i - 1.5) * 0.046; for (const [z, L] of [[0.225, 0.034], [0.3, 0.042]]) rod(hand, "edge", frame(f(x, 0.08, z), f(0, 1, 0.35).map((v, q) => v - f(0, 0, 0)[q]), [0.1, 0.2, 1]), [[0, 0], [0.0005, 0.021], [0.012, 0.019], [L, 0]], 4); }
    for (let i = 0; i < 3; i++) { const x = (i - 1) * 0.046; sheet(hand, "glow", [-0.0045, 0.0045].map((e) => [0.185, 0.24, 0.3, 0.34].map((z, k) => f(x + e, [0.09, 0.0925, 0.0925, 0.083][k], z))), f(0, -1, 0.25)); }
    for (const e of [-1, 1]) rod(fore, "glow", frame(f(e * 0.066, 0, 0.06), f(e, 0, 0).map((v, q) => v - f(0, 0, 0)[q]), [0.1, 1, 0.1]), [[0, 0], [0.0005, 0.022], [0.016, 0.02], [0.018, 0]], 8); }
  console.log(`${id}: new hand item ${add.POSITION.length / 3} vertices, ${keep.length / 3} triangles in all (before ${idx.length / 3})`);
}
const more = add.POSITION.length / 3;
const grow = (acc, vals) => { const n = acc.getElementSize(), o = acc.getArray(), f = acc.getNormalized() ? { 1: o.constructor === Int8Array ? 127 : 255, 2: o.constructor === Int16Array ? 32767 : 65535 }[o.BYTES_PER_ELEMENT] : 1, b = new o.constructor(o.length + more * n); b.set(o); for (let i = 0; i < vals.length; i++) b[o.length + i] = f === 1 ? vals[i] : Math.round(vals[i] * f); acc.setArray(b); };
if (more) for (const s of prim.listSemantics()) { if (!add[s]) throw new Error(`${s} not handled`); grow(prim.getAttribute(s), add[s]); }
const used = new Map(); for (const i of keep) if (!used.has(i)) used.set(i, used.size);
for (const s of prim.listSemantics()) { const a = prim.getAttribute(s), n = a.getElementSize(), o = a.getArray(), b = new o.constructor(used.size * n); for (const [i, j] of used) for (let k = 0; k < n; k++) b[j * n + k] = o[i * n + k]; a.setArray(b); }
I.setArray((used.size > 65535 ? Uint32Array : Uint16Array).from(keep.map((i) => used.get(i))));
await io.write(out, doc);
