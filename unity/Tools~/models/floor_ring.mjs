// Gives a flat ring worn behind the head (Aurex's halo) its own bone, so the game can lay it on the floor when the hero lies
// down (Core/Rig/FloorRing.cs, Client/FloorRingPose.cs). Until then it rides the bone it was attached to, exactly as before.
//   node floor_ring.mjs HERO|FILE.glb [--bone spine_03] [--ymin 1.35] [--zmax -0.2]
// The ring: every vertex bound fully to --bone, above --ymin and behind --zmax, in pieces that lie wholly inside that box.
import path from "node:path"; import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core"; import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
const A = process.argv.slice(2), opt = (k, d) => { const i = A.indexOf(k); return i < 0 ? d : A[i + 1]; }, HERE = path.dirname(fileURLToPath(import.meta.url));
const file = A[0].endsWith(".glb") ? A[0] : path.join(HERE, "heroes_hd", `SB_Hero_${A[0]}_HD.glb`), bone = opt("--bone", "spine_03"), YMIN = +opt("--ymin", 1.35), ZMAX = +opt("--zmax", -0.2);
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS), doc = await io.read(file), root = doc.getRoot(), skin = root.listSkins()[0], joints = skin.listJoints(), names = joints.map((j) => j.getName());
if (names.includes("acc_floor_ring")) { console.log(`${path.basename(file)}: has its ring bone already`); process.exit(0); }
const prim = root.listMeshes().flatMap((m) => m.listPrimitives()).sort((a, b) => b.getAttribute("POSITION").getCount() - a.getAttribute("POSITION").getCount())[0], at = (s) => prim.getAttribute(s);
const nv = at("POSITION").getCount(), P = Array.from({ length: nv }, (_, v) => at("POSITION").getElement(v, [])), idx = prim.getIndices().getArray(), b = names.indexOf(bone), par = Array.from({ length: nv }, (_, i) => i);
const find = (x) => { while (par[x] !== x) x = par[x] = par[par[x]]; return x; }, seen = new Map(); P.forEach((p, v) => { const k = p.map((x) => Math.round(x * 2e4)).join(); if (seen.has(k)) par[find(v)] = find(seen.get(k)); else seen.set(k, v); });
for (let i = 0; i < idx.length; i += 3) { par[find(idx[i])] = find(idx[i + 1]); par[find(idx[i])] = find(idx[i + 2]); }
const ok = new Map(); P.forEach((p, v) => { const J = at("JOINTS_0").getElement(v, []), W = at("WEIGHTS_0").getElement(v, []), r = find(v); ok.set(r, (ok.get(r) ?? true) && J.reduce((s, j, k) => s + (j === b ? W[k] : 0), 0) > 0.99 && p[1] > YMIN && p[2] < ZMAX); });
const ring = P.map((_, v) => v).filter((v) => ok.get(find(v))); if (ring.length < 100) throw Error("no ring found");
const lo = [9, 9, 9], hi = [-9, -9, -9]; ring.forEach((v) => P[v].forEach((x, k) => { lo[k] = Math.min(lo[k], x); hi[k] = Math.max(hi[k], x); }));
const c = lo.map((x, k) => (x + hi[k]) / 2), r = Math.max(...ring.map((v) => Math.hypot(P[v][0] - c[0], P[v][1] - c[1])));
// the new bone stands at the ring's centre with the world's axes in the bind pose, so its forward axis is the ring's normal: local = inverse(bind of the parent) * T(c)
const ib = skin.getInverseBindMatrices(), M = ib.getElement(b, []), s = Math.hypot(M[0], M[1], M[2]), R = [0, 1, 2].map((k) => [M[k], M[4 + k], M[8 + k]].map((x) => x / s));   // rows
const t = [0, 1, 2].map((k) => M[k] * c[0] + M[4 + k] * c[1] + M[8 + k] * c[2] + M[12 + k]), tr = R[0][0] + R[1][1] + R[2][2];
const quat = (m) => { const T = m[0][0] + m[1][1] + m[2][2]; let q; if (T > 0) { const k = 2 * Math.sqrt(T + 1); q = [(m[2][1] - m[1][2]) / k, (m[0][2] - m[2][0]) / k, (m[1][0] - m[0][1]) / k, k / 4]; } else { const i = m[0][0] > m[1][1] && m[0][0] > m[2][2] ? 0 : m[1][1] > m[2][2] ? 1 : 2, j = (i + 1) % 3, l = (i + 2) % 3, k = 2 * Math.sqrt(1 + m[i][i] - m[j][j] - m[l][l]); q = [0, 0, 0, (m[l][j] - m[j][l]) / k]; q[i] = k / 4; q[j] = (m[j][i] + m[i][j]) / k; q[l] = (m[l][i] + m[i][l]) / k; } return q; };
const node = doc.createNode("acc_floor_ring").setTranslation(t).setRotation(quat(R)).setScale([s, s, s]), rim = doc.createNode("acc_floor_ring_rim").setTranslation([0, r, 0]); node.addChild(rim); joints[b].addChild(node); skin.addJoint(node);
const arr = ib.getArray(), ni = new Float32Array(arr.length + 16); ni.set(arr); ni.set([1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -c[0], -c[1], -c[2], 1], arr.length); ib.setArray(ni);
for (const v of ring) { at("JOINTS_0").setElement(v, [joints.length, 0, 0, 0]); at("WEIGHTS_0").setElement(v, [1, 0, 0, 0]); }
await io.write(file, doc);
console.log(`${path.basename(file)}: ring of ${ring.length} vertices on its own bone, centre ${c.map((x) => x.toFixed(2)).join(" ")}, radius ${r.toFixed(2)} m`);
