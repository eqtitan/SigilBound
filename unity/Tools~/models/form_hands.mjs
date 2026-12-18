// A two-form hero's weapon hand: open under form 1's item, a closed fist round form 2's weapon (Ashmira: pomegranate, seed-blade).
// Her fingers have no weights of their own (i3d_rig skins a whole hand to hand_r, and the library's finger bones lie past her
// smaller generated fingers), so neither the clips nor HandGrip can close them, and fist_wrap alone would close the hand for both
// forms. Here the hand is in the mesh twice: the open one on acc_form1 and a copy closed by fist_wrap.mjs on acc_form2, the bones
// the game already scales to zero for the form that is not shown (Client/HeroForms.cs). Both copies end on the same wrist ring.
//   node form_hands.mjs HERO|FILE.glb [OUT.glb] [--cut 0.03] [any fist_wrap.mjs option]
import fs from "node:fs"; import os from "node:os"; import path from "node:path"; import { execFileSync } from "node:child_process"; import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core"; import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const HERE = path.dirname(fileURLToPath(import.meta.url)), A = process.argv.slice(2), src = A[0].endsWith(".glb") ? A[0] : path.join(HERE, "heroes_hd", `SB_Hero_${A[0]}_HD.glb`);
const dst = A[1]?.endsWith(".glb") ? A[1] : src, ci = A.indexOf("--cut"), CUT = ci < 0 ? 0.03 : +A[ci + 1], fistArgs = A.slice(dst === src ? 1 : 2).filter((_, i, a) => a[i] !== "--cut" && a[i - 1] !== "--cut");
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), read = async (f) => { const doc = await io.read(f), prim = doc.getRoot().listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0]; return { doc, prim, at: (s) => prim.getAttribute(s) }; };
const m = await read(src), nv = m.at("POSITION").getCount(), skin = m.doc.getRoot().listSkins()[0], jn = skin.listJoints().map((n) => n.getName()), J = (n) => jn.indexOf(n);
const f1 = J("acc_form1"), f2 = J("acc_form2"), hand = J("hand_r"); if (f1 < 0 || f2 < 0) throw Error("not a two-form hero");
const el = (a) => Array.from({ length: nv }, (_, v) => a.getElement(v, [])), P = el(m.at("POSITION")), JN = el(m.at("JOINTS_0")), W = el(m.at("WEIGHTS_0")), UV = el(m.at("TEXCOORD_0"));
const on = (v, j) => JN[v].reduce((s, q, k) => s + (q === j ? W[v][k] : 0), 0), body = (v) => UV[v][0] < 2 / 3;
if (P.some((_, v) => body(v) && on(v, f2) > 0.5)) { console.log(`${path.basename(src)}: has both hands already`); process.exit(0); }
// a copy for fist_wrap with the weapon on the hand bone and form 1's item out of the way
const tmp = path.join(os.tmpdir(), `form_hands_${process.pid}`), t = await read(src), tj = t.at("JOINTS_0").getArray(); for (let i = 0; i < tj.length; i++) tj[i] = tj[i] === f2 ? hand : tj[i] === f1 ? J("root") : tj[i];
fs.mkdirSync(tmp); await io.write(path.join(tmp, "a.glb"), t.doc);
process.stdout.write(execFileSync(process.execPath, [path.join(HERE, "fist_wrap.mjs"), path.join(tmp, "a.glb"), path.join(tmp, "b.glb"), ...fistArgs])); const b = await read(path.join(tmp, "b.glb")); fs.rmSync(tmp, { recursive: true });
const P2 = el(b.at("POSITION")), N2 = el(b.at("NORMAL"));
// the part that exists twice: hand skin past CUT m from the wrist joint; everything before it is shared, so the copies meet there
const ib = skin.getInverseBindMatrices().getElement(hand, []), s2 = ib[0] ** 2 + ib[1] ** 2 + ib[2] ** 2, O = [0, 1, 2].map((r) => -(ib[r * 4] * ib[12] + ib[r * 4 + 1] * ib[13] + ib[r * 4 + 2] * ib[14]) / s2);
const ie = skin.getInverseBindMatrices().getElement(J("lowerarm_r"), []), E = [0, 1, 2].map((r) => -(ie[r * 4] * ie[12] + ie[r * 4 + 1] * ie[13] + ie[r * 4 + 2] * ie[14]) / s2), L = Math.hypot(...O.map((x, k) => x - E[k])), ax = O.map((x, k) => (x - E[k]) / L);
const far = P.map((p, v) => body(v) && on(v, hand) > 0.5 && p.reduce((s, x, k) => s + (x - O[k]) * ax[k], 0) > CUT), idx = m.prim.getIndices().getArray(), map = new Map(), F = [];
for (let i = 0; i < idx.length; i += 3) { const f = [idx[i], idx[i + 1], idx[i + 2]]; if (!f.some((v) => far[v])) continue; F.push(...f.map((v) => { if (!far[v]) return v; if (!map.has(v)) map.set(v, nv + map.size); return map.get(v); })); }
const src2 = [...map.keys()], ext = (a, rows) => { const R = a.getArray(), q = a.getNormalized() ? { Int16Array: 32767, Uint16Array: 65535, Uint8Array: 255, Int8Array: 127 }[R.constructor.name] : 0, f = rows.flat().map((x) => (q ? Math.round(x * q) : x)), o = new R.constructor(R.length + f.length); o.set(R); o.set(f, R.length); a.setArray(o); };
ext(m.at("POSITION"), src2.map((v) => P2[v])); ext(m.at("NORMAL"), src2.map((v) => N2[v])); ext(m.at("TEXCOORD_0"), src2.map((v) => UV[v])); ext(m.at("JOINTS_0"), src2.map(() => [f2, 0, 0, 0])); ext(m.at("WEIGHTS_0"), src2.map(() => [1, 0, 0, 0]));
for (const g of m.prim.listTargets()) for (const s of g.listSemantics()) ext(g.getAttribute(s), src2.map(() => [0, 0, 0]));
src2.forEach((v) => { m.at("JOINTS_0").setElement(v, [f1, 0, 0, 0]); m.at("WEIGHTS_0").setElement(v, [1, 0, 0, 0]); });
let moved = 0; for (let v = 0; v < nv; v++) if (on(v, f2) > 0.5) { if (P2[v].some((x, k) => Math.abs(x - P[v][k]) > 1e-5)) moved++; m.at("POSITION").setElement(v, P2[v]); }
const total = nv + src2.length, ni = new (total > 65535 ? Uint32Array : idx.constructor)(idx.length + F.length); ni.set(idx); ni.set(F, idx.length); m.prim.getIndices().setArray(ni);
await io.write(dst, m.doc);
console.log(`${path.basename(src)}: ${F.length / 3} hand triangles twice (open on acc_form1, fist on acc_form2), ${moved} weapon vertices fitted, ${total} vertices in all`);
