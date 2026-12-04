// node hand_idle_rot.mjs ubc_anims.glb CLIP T BONE rest : the BONE world rotation at CLIP time T (0..1) relative to its rest pose (the T-pose),
// D = W_clip W_rest^T, row-major JSON in glTF world space. blenderforge/i3d_proprot.py turns a held prop by rot = D^T X so it keeps its
// generated-pose world orientation in that clip (Rare re-rig, 2026-12-02; "rest" is the bind, as Corran's staff up used).
import { NodeIO } from "@gltf-transform/core";
const io = new NodeIO(); const doc = await io.read(process.argv[2]); const root = doc.getRoot();
const [clip, ts, bone, bindClip] = [process.argv[3], process.argv[4].split(",").map(Number), process.argv[5], process.argv[6] || "TPose"];
const nodes = root.listNodes(); const parent = new Map(); nodes.forEach(n => n.listChildren().forEach(c => parent.set(c, n)));
const qm = (q) => { const [x, y, z, w] = q; return [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]; };
const mm = (a, b) => a.map((r) => [0, 1, 2].map((c) => r[0] * b[0][c] + r[1] * b[1][c] + r[2] * b[2][c]));
const tr = (a) => [0, 1, 2].map((c) => [a[0][c], a[1][c], a[2][c]]);
const slerp = (a, b, u) => { let d = a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]; if (d < 0) { b = b.map(x => -x); d = -d; } const o = a.map((x, i) => x * (1 - u) + b[i] * u); const L = Math.hypot(...o); return o.map(x => x / L); };
function rotsAt(animName, t) {
  const an = root.listAnimations().find(a => a.getName() === animName); if (!an) throw new Error("no clip " + animName + ": " + root.listAnimations().map(a => a.getName()).join(","));
  const R = new Map();
  for (const ch of an.listChannels()) { if (ch.getTargetPath() !== "rotation") continue; const s = ch.getSampler(); const tin = s.getInput().getArray(), out = s.getOutput().getArray();
    const T = t * tin[tin.length - 1]; let k = 0; while (k < tin.length - 2 && tin[k + 1] < T) k++; const u = tin.length > 1 ? Math.max(0, Math.min(1, (T - tin[k]) / ((tin[k + 1] - tin[k]) || 1))) : 0;
    const q0 = Array.from(out.slice(k * 4, k * 4 + 4)), q1 = Array.from(out.slice(Math.min(k + 1, tin.length - 1) * 4, Math.min(k + 1, tin.length - 1) * 4 + 4)); R.set(ch.getTargetNode(), slerp(q0, q1, u)); }
  return R;
}
const world = (n, R) => { let M = qm(R.get(n) || n.getRotation()); let p = parent.get(n); while (p) { M = mm(qm(R.get(p) || p.getRotation()), M); p = parent.get(p); } return M; };
const b = nodes.find(n => n.getName() === bone);
const Rb = bindClip === "rest" ? new Map() : rotsAt(bindClip, 0);
const Wb = world(b, Rb);
for (const t of ts) { const Wn = world(b, rotsAt(clip, t)); const D = mm(Wn, tr(Wb)); console.log(JSON.stringify(D.map(r => r.map(x => +x.toFixed(5))))); }
