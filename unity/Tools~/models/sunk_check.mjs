// Which heroes' bodies go under the floor when they lie down, with the game's ground clamp simulated (BodyPhysics.Clamp,
// Core/Rig/RigPhysics.ClampsGround: the lowest head, trunk and arm collider is lifted to the floor). tear_check.mjs leaves the
// clamp out on purpose, so its "sunk" reads high for clamped heroes and says nothing about what the player sees.
//   node sunk_check.mjs [--min 10] [--json OUT] [HERO ...]     default: every heroes_hd model, the ones over --min % printed
// Per hero: now = % of the mesh more than 3 cm under the floor in the worst lying frame as the game plays it; clamp = the same
// with the clamp on, and how far it lifts; gap = how far the trunk's lowest skin ends off the floor with the clamp (+ hovers).
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { loadHero, skin } from "./tear_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), RIG = path.join(HERE, "../../Assets/Sigilbound/Core/Rig");
const args = process.argv.slice(2); const opt = (n, d) => { const i = args.indexOf(n); return i < 0 ? d : args.splice(i, 2)[1]; };
const min = +opt("--min", 10), json = opt("--json", null);
const prof = fs.readFileSync(path.join(RIG, "RigProfiles.cs"), "utf8"), data = fs.readFileSync(path.join(RIG, "BodyColliderData.cs"), "utf8");
const set = (name) => new Set([...((prof.match(new RegExp(name + " = new HashSet<string> \\{([^}]*)\\}")) ?? [])[1] ?? "").matchAll(/"([a-z_]+)"/g)].map((m) => m[1]));
export const clamped = set("LegacyGroundClamp"); const table = prof.slice(prof.indexOf("Table = new")).split(/\n(?= {12}\["[a-z_]+"\] = P\()/).slice(1).map((e) => [e.match(/\["([a-z_]+)"/)[1], e.split(/\n {8}\}/)[0]]); for (const [id, e] of table) if (/GroundClamp = /.test(e)) clamped.add(id);
const lying = set("LegacyClampLying"), faceUp = set("BackBulk"); for (const id of lying) clamped.add(id); for (const [id, e] of table) if (/ClampLying = true/.test(e)) lying.add(id);
const names = [...data.match(/Names = new List<string> \{([^}]*)\}/)[1].matchAll(/"([a-z_]+)"/g)].map((m) => m[1]);
const radii = {}; for (const m of data.matchAll(/\["([a-z_]+)"\] = new\[\] \{([^}]*)\}/g)) radii[m[1]] = m[2].split(",").map((x) => parseFloat(x));
const CAPS = [["head", "Head", null, 1.1], ["neck", "neck_01", "Head", .45], ["chest", "spine_03", "neck_01", .8], ["spine", "spine_01", "spine_03", .6], ["hips", "pelvis", "spine_01", 1.3],
  ...["l", "r"].flatMap((s) => [["upperarm_" + s, "upperarm_" + s, "lowerarm_" + s, .2], ["lowerarm_" + s, "lowerarm_" + s, "hand_" + s, .17]])];
const LYING = [["Death01", .72], ["Death01", .9], ["Defeat_Slump", .72], ["Defeat_Slump", .9]];
const D = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
const at = (h, w, n) => { const i = h.names.findIndex((x) => x?.toLowerCase() === n.toLowerCase()); return i < 0 || !w[i] ? null : [w[i][12], w[i][13], w[i][14]]; };
export function colliders(h, id) { const rest = skin(h, null, 0).world;
  return CAPS.map(([n, a, b, f]) => { const A = at(h, rest, a), B = b ? at(h, rest, b) : at(h, rest, h.names[h.parent?.[h.names.findIndex((x) => x?.toLowerCase() === a.toLowerCase())]] ?? "neck_01"); const r = radii[id]?.[names.indexOf(n)]; return A ? { a, b, r: Math.max(.02, Math.min(.6, r > 0 ? r : f * (B ? D(A, B) : .1))) } : null; }).filter(Boolean); }
// how far BodyPhysics.Clamp raises the body in this pose; force: as if the hero were clamped
export function clampLift(h, caps, id, world, clip, force = false) {
  if (!force && !clamped.has(id)) return 0; let low = 9, body = 9; for (const c of caps) { const A = at(h, world, c.a), B = c.b ? at(h, world, c.b) : A; if (A && B) { const q = Math.min(A[1], B[1]) - c.r; low = Math.min(low, q); if (!/arm/.test(c.a)) body = Math.min(body, q); } }
  let lift = low < 0 && low > -2 ? -low : 0; if (lying.has(id)) { lift = Math.min(lift, 3 * Math.max(0, -body)); if (faceUp.has(id) && clip === "Defeat_Slump") lift = 0; } return lift;
}
export function lie(file, id) {
  const h = loadHero(file), caps = colliders(h, id);
  const trunk = new Uint8Array(h.nv); for (let v = 0; v < h.nv; v++) { let bw = -1, bj = 0; for (let q = 0; q < 4; q++) if (h.W[v * 4 + q] > bw) { bw = h.W[v * 4 + q]; bj = h.J[v * 4 + q]; } trunk[v] = /^(pelvis|spine)/.test(h.names[h.joints[bj]]) ? 1 : 0; }
  const rows = LYING.map(([clip, u]) => { const { pos, world } = skin(h, clip, u), lift = clampLift(h, caps, id, world, clip, true);
    const y = [], t = []; for (let v = 0; v < h.nv; v++) { y.push(pos[v * 3 + 1]); if (trunk[v]) t.push(pos[v * 3 + 1]); } t.sort((a, b) => a - b);
    const under = (k) => 100 * y.filter((q) => q + k < -.03).length / y.length; return { clip, u, lift, raw: under(0), lifted: under(lift), gap: (t[Math.floor(t.length * .01)] ?? 0) + lift }; });
  return { id, clamp: clamped.has(id), rows };
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const dir = path.join(HERE, "heroes_hd"); const ids = args.length ? args : fs.readdirSync(dir).map((f) => f.match(/^SB_Hero_(.+)_HD\.glb$/)?.[1]).filter(Boolean); const out = [];
  for (const id of ids) { try { const r = lie(path.join(dir, `SB_Hero_${id}_HD.glb`), id); const worst = r.rows.reduce((a, b) => ((r.clamp ? b.lifted > a.lifted : b.raw > a.raw) ? b : a)); out.push({ ...r, now: r.clamp ? worst.lifted : worst.raw, worst }); } catch (e) { console.log(id, "failed:", e.message); } }
  out.sort((a, b) => b.now - a.now); const bad = out.filter((r) => r.now > min); console.log(`${out.length} heroes, ${clamped.size} clamped, ${bad.length} over ${min}% under the floor when lying`);
  for (const r of args.length ? out : bad) console.log(r.id.padEnd(11), r.clamp ? "CLAMPED" : "       ", `now ${r.now.toFixed(0).padStart(3)}% (${r.worst.clip} ${r.worst.u})`, "|", r.rows.map((q) => `${q.clip.slice(0, 5)}${q.u}: ${q.raw.toFixed(0)}->${q.lifted.toFixed(0)}% lift ${q.lift.toFixed(2)} gap ${q.gap >= 0 ? "+" : ""}${q.gap.toFixed(2)}`).join(" | "));
  if (json) fs.writeFileSync(json, JSON.stringify(out));
}
