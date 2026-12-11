// Hangs a held item by its handle from the fist on a spring chain, so it swings and stays upright instead of turning with the arm
// (Holt's coal pot, review 2026-12-11: rigid on his forearm it lay sideways or upside down in most attacks, coals still in).
// --up: the item's own upright direction in the bind pose as accessory_attach leaves it (measure it: a generated prop leans as its
// concept image did; Holt's pot by 51 degrees, fitted as the axis its belly and rim are round about). In the first frame of the
// idle the middle of its handle's top sits in the fist and the item hangs straight below it; the bind pose is worked back from that.
// Adds nodes sb_<chain>_0 (fist), _1 (the item's middle), _2 (tip); everything is weighted to _0. Settings: Core/Kit/SpringRigs.cs
// ["hero:chain"]. Run after piece_seat / face-rig and before forearm_twist (compress-hd prunes the tip nodes).
//   node hang_piece.mjs HERO --bone lowerarm_l --hand hand_l --fist X,Y,Z --grip X,Y,Z [--up X,Y,Z] [--chain 64] [--drop 0.02] [--clip Idle_Loop]
//     --fist: the middle of the closed fist; --grip: the line through the fist the handle's bar lies along (both bind pose, metres)
import path from "node:path"; import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core"; import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { loadHero, poseWorld } from "./tear_check.mjs";
const here = path.dirname(fileURLToPath(import.meta.url)), [hero, ...r] = process.argv.slice(2), o = (k, d) => { const i = r.indexOf("--" + k); return i < 0 ? d : r[i + 1]; };
const v3 = (k) => o(k).split(",").map(Number), file = path.join(here, "heroes_hd", `SB_Hero_${hero}_HD.glb`), CH = +o("chain", 64), bone = o("bone"), hand = o("hand");
const sub = (a, b) => a.map((x, i) => x - b[i]), dot = (a, b) => a.reduce((s, x, i) => s + x * b[i], 0), cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], unit = (a) => { const l = Math.hypot(...a); return a.map((x) => x / l); };
const frame = (up, bar) => { const y = unit(up), z = unit(sub(bar, y.map((c) => c * dot(bar, y)))), x = cross(y, z); return [x, y, z]; };   // rows: the axes
const h = loadHero(file), hi = h.names.indexOf(hand), rest = poseWorld(h, null, 0)[hi], idle = poseWorld(h, o("clip", "Idle_Loop"), 0)[hi];
// tear_check matrices: find the layout once (translation in 12..14 = column major)
const cm = (m) => ({ R: [[m[0], m[4], m[8]], [m[1], m[5], m[9]], [m[2], m[6], m[10]]], t: [m[12], m[13], m[14]] }), A = cm(rest), B = cm(idle);
const mul = (R, p) => R.map((row) => dot(row, p)), tr = (R) => [0, 1, 2].map((i) => [0, 1, 2].map((j) => R[j][i])), mm = (P, Q) => P.map((row) => [0, 1, 2].map((j) => row[0] * Q[0][j] + row[1] * Q[1][j] + row[2] * Q[2][j]));
const un = (R) => tr(tr(R).map(unit)), D = mm(un(B.R), tr(un(A.R)));   // how the hand turns from bind to idle
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS); try { const m = await import("meshoptimizer"); io.registerDependencies({ "meshopt.decoder": m.MeshoptDecoder, "meshopt.encoder": m.MeshoptEncoder }); await m.MeshoptDecoder.ready; } catch {}
const doc = await io.read(file), root = doc.getRoot(), node = root.listNodes().find((n) => n.getMesh() && n.getSkin()), skin = node.getSkin(), joints = skin.listJoints(), prim = node.getMesh().listPrimitives()[0];
const P = prim.getAttribute("POSITION"), N = prim.getAttribute("NORMAL"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0"), bi = joints.findIndex((j) => j.getName() === bone), F = v3("fist");
// the item: separate pieces whose every vertex is the bone's alone
const nv = P.getCount(), key = new Map(), rep = [], par = [...Array(nv).keys()], find = (x) => { while (par[x] !== x) x = par[x] = par[par[x]]; return x; }, G = (a, i) => a.getElement(i, []);
for (let i = 0; i < nv; i++) { const k = G(P, i).map((x) => Math.round(x * 1e4)).join(); if (!key.has(k)) key.set(k, i); rep[i] = key.get(k); par[i] = rep[i]; }
const I = prim.getIndices().getArray(); for (let t = 0; t < I.length; t += 3) { const a = find(rep[I[t]]); par[find(rep[I[t + 1]])] = a; par[find(rep[I[t + 2]])] = a; }
const only = new Map(); for (let i = 0; i < nv; i++) { const j = G(J, i), w = G(W, i), f = find(i), ok = j.every((q, k) => w[k] < 0.02 || q === bi); only.set(f, (only.get(f) ?? true) && ok); }
const sel = [...Array(nv).keys()].filter((i) => only.get(find(i))); if (sel.length < 50) { console.error(`${hero}: nothing rigid on ${bone}`); process.exit(1); }
// the item turned upright about the origin (--up), so the handle is on top and the belly below
const U = o("up") ? (() => { const u = unit(v3("up")), q = Math.abs(u[0]) < 0.9 ? [1, 0, 0] : [0, 0, 1]; return frame(u, q); })() : [[1, 0, 0], [0, 1, 0], [0, 0, 1]];
const Q = sel.map((i) => mul(U, G(P, i))), ys = Q.map((p) => p[1]), y1 = Math.max(...ys), y0 = Math.min(...ys), top = Q.filter((p) => p[1] > y1 - 0.06 * (y1 - y0)), mean = (L) => [0, 1, 2].map((a) => L.reduce((s, p) => s + p[a], 0) / L.length);
const H = mean(top), mid = Q.filter((p) => p[1] < y0 + 0.7 * (y1 - y0)), C = [0, 1, 2].map((a) => (Math.max(...mid.map((p) => p[a])) + Math.min(...mid.map((p) => p[a]))) / 2);
// the bar's direction: the longest horizontal spread of the handle's upper part
const arch = Q.filter((p) => p[1] > y1 - 0.14 * (y1 - y0)), am = mean(arch); let sxx = 0, szz = 0, sxz = 0; for (const p of arch) { const x = p[0] - am[0], z = p[2] - am[2]; sxx += x * x; szz += z * z; sxz += x * z; }
const th = 0.5 * Math.atan2(2 * sxz, sxx - szz), bar = [Math.cos(th), 0, Math.sin(th)];
const from = frame([0, 1, 0], bar); let grip = mul(D, v3("grip")), to = frame([0, 1, 0], grip);
const Ri = mm(tr(to), from), R = mm(tr(D), Ri);   // item -> idle world -> bind
const drop = +o("drop", 0.0), L = Math.hypot(...sub(H, C)), down = mul(tr(D), [0, -1, 0]), place = (p) => mul(R, sub(p, H)).map((x, a) => x + F[a] + down[a] * -drop);
const hn = root.listNodes().find((n) => n.getName() === hand), hw = cm(hn.getWorldMatrix()), s = Math.hypot(...tr(hw.R)[0]), inv = tr(un(hw.R));
const loc = (p) => mul(inv, sub(p, hw.t)).map((x) => x / s), dir = (d) => mul(inv, d).map((x) => x / s);
const gx = unit(sub(v3("grip"), down.map((c) => c * dot(v3("grip"), down)))), gy = down.map((c) => -c), gz = cross(gx, gy), M0 = tr([gx, gy, gz]);   // joint 0's axes (bind world): X the handle's bar, Y up
const quat = (m) => { const w = Math.sqrt(Math.max(0, 1 + m[0][0] + m[1][1] + m[2][2])) / 2; if (w > 1e-3) return [(m[2][1] - m[1][2]) / (4 * w), (m[0][2] - m[2][0]) / (4 * w), (m[1][0] - m[0][1]) / (4 * w), w]; const i = m[0][0] > m[1][1] && m[0][0] > m[2][2] ? 0 : m[1][1] > m[2][2] ? 1 : 2, j = (i + 1) % 3, k = (i + 2) % 3, s = Math.sqrt(1 + m[i][i] - m[j][j] - m[k][k]) * 2, q = [0, 0, 0, (m[k][j] - m[j][k]) / s]; q[i] = s / 4; q[j] = (m[j][i] + m[i][j]) / s; q[k] = (m[k][i] + m[i][k]) / s; return q; };
const mk = (i, t) => doc.createNode(`sb_${CH}_${i}`).setTranslation(t), n0 = mk(0, loc(F)).setRotation(quat(mm(inv, M0))), n1 = mk(1, [0, -L / s, 0]), n2 = mk(2, [0, -0.02 / s, 0]);
hn.addChild(n0); n0.addChild(n1); n1.addChild(n2);
const ib = skin.getInverseBindMatrices(), old = ib.getArray(), arr = new Float32Array(old.length + 48); arr.set(old); const nj = joints.length;
const invert = (m) => { const q = cm(m), k = Math.hypot(...tr(q.R)[0]), Z = tr(un(q.R)).map((row) => row.map((x) => x / k)), t = mul(Z, q.t).map((x) => -x); return [Z[0][0], Z[1][0], Z[2][0], 0, Z[0][1], Z[1][1], Z[2][1], 0, Z[0][2], Z[1][2], Z[2][2], 0, ...t, 1]; };
const mw = node.getWorldMatrix(); if (Math.abs(mw[0] - 1) + Math.abs(mw[12]) > 1e-4) console.log("note: the mesh node is not at the origin");
[n0, n1, n2].forEach((n, i) => { skin.addJoint(n); arr.set(invert(n.getWorldMatrix()), old.length + i * 16); }); ib.setArray(arr);
sel.forEach((i, q) => { P.setElement(i, place(Q[q])); N.setElement(i, mul(R, mul(U, G(N, i)))); J.setElement(i, [nj, 0, 0, 0]); W.setElement(i, [1, 0, 0, 0]); });
await io.write(file, doc); console.log(`${hero}: ${sel.length} vertices hang from ${hand} on sb_${CH}_0..2, ${(L * 100).toFixed(0)} cm from fist to middle; in the idle the fist is ${(mul(un(B.R), loc(F)).map((x, a) => x * s + B.t[a])[1]).toFixed(2)} m up, the item reaches ${(Math.max(...Q.map((p) => -mul(Ri, sub(p, H))[1]))).toFixed(2)} m down`);
