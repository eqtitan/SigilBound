// Held props and forearm shields of a hero lying down (deaths and defeat), as the clips and the ground clamp leave them, without the
// prop rule (Core/Kit/PropDrop.cs, Client/PropDropLayer.cs). Finds the heroes that rule should list.
//   node prop_check.mjs [--json OUT] [HERO ...]     default: every heroes_hd model; heroes on the rule's lists are marked *
// Per hand prop (the vertices skinned to the hand or its fingers, over 22 cm from the joint, as PropDrop.Measure takes them): reach,
// the deepest point under the floor, the highest point over it. Per forearm shield (over 12 cm off the forearm's axis): the same.
// Library-rig heroes (RigProfiles.Table) are refused: they play through Unity's retargeting (leg_check.mjs says how to pose them).
import fs from "node:fs"; import path from "node:path"; import { fileURLToPath } from "node:url";
import { loadHero, skin } from "./tear_check.mjs"; import { colliders, clampLift } from "./sunk_check.mjs";
const HERE = path.dirname(fileURLToPath(import.meta.url)), ASSETS = path.join(HERE, "../../Assets/Sigilbound/Core");
const profiles = fs.readFileSync(path.join(ASSETS, "Rig/RigProfiles.cs"), "utf8"), drop = fs.readFileSync(path.join(ASSETS, "Kit/PropDrop.cs"), "utf8");
const set = (name) => new Set([...((drop.match(new RegExp(name + " = new HashSet<string> \\{([^}]*)\\}")) ?? [])[1] ?? "").matchAll(/"([a-z_]+)"/g)].map((m) => m[1]));
const off = set("Off"), shields = set("Shields"), US = [.72, .8, .9, 1];
const clipsOf = (id) => { const l = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((x) => x.split(/\s+/)[0] === id); const c = (l ?? "").trim().split(/\s+/).slice(1).filter((x) => /Death|Defeat/.test(x)); return c.length ? c : ["Death01", "Defeat_Slump"]; };
export function hero(file, id) {
  if (new RegExp(`\\["${id}"\\] = P\\(`).test(profiles)) throw new Error("library rig");
  const h = loadHero(file), caps = colliders(h, id), rest = skin(h, null, 0), parts = {}, at = (n) => { const i = h.names.indexOf(n); return i < 0 ? null : [rest.world[i][12], rest.world[i][13], rest.world[i][14]]; };
  for (let v = 0; v < h.nv; v++) {
    let bw = -1, bj = 0; for (let q = 0; q < 4; q++) if (h.W[v * 4 + q] > bw) { bw = h.W[v * 4 + q]; bj = h.J[v * 4 + q]; }
    const n = h.names[h.joints[bj]], hand = n.match(/^(?:hand|(?:index|middle|ring|pinky|thumb)_0[123])_([lr])$/), arm = n.match(/^lowerarm(?:_roll)?_([lr])$/), p = [0, 1, 2].map((k) => rest.pos[v * 3 + k]);
    if (hand) { const o = at("hand_" + hand[1]), d = Math.hypot(...p.map((x, k) => x - o[k])); if (d >= .22) { const e = parts["prop_" + hand[1]] ??= { v: [], reach: 0 }; e.v.push(v); e.reach = Math.max(e.reach, d); } }
    else if (arm) { const a = at("lowerarm_" + arm[1]), b = at("hand_" + arm[1]); if (!a || !b) continue; const ax = b.map((x, k) => x - a[k]), L = Math.hypot(...ax), r = p.map((x, k) => x - a[k]), t = r.reduce((s, x, k) => s + x * ax[k], 0) / L, d = Math.sqrt(Math.max(0, r.reduce((s, x) => s + x * x, 0) - t * t)); if (d > .12) { const e = parts["shield_" + arm[1]] ??= { v: [], reach: 0 }; e.v.push(v); e.reach = Math.max(e.reach, d); } }
  }
  const out = [];
  for (const [name, e] of Object.entries(parts)) {
    if (e.v.length < (name[0] === "s" ? 200 : 40)) continue;
    let low = 9, high = -9, lw = "", hw = "";
    for (const clip of clipsOf(id)) for (const u of US) { const { pos, world } = skin(h, clip, u), lift = clampLift(h, caps, id, world, clip); let a = 9, b = -9; for (const v of e.v) { const y = pos[v * 3 + 1] + lift; a = Math.min(a, y); b = Math.max(b, y); } if (a < low) { low = a; lw = clip; } if (b > high) { high = b; hw = clip; } }
    out.push({ name, verts: e.v.length, reach: e.reach, low, lw, high, hw });
  }
  return { id, parts: out };
}
if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const args = process.argv.slice(2), i = args.indexOf("--json"), json = i < 0 ? null : args.splice(i, 2)[1], dir = path.join(HERE, "heroes_hd"), all = [];
  const ids = args.length ? args : fs.readdirSync(dir).map((f) => f.match(/^SB_Hero_(.+)_HD\.glb$/)?.[1]).filter(Boolean);
  for (const id of ids) try { const r = hero(path.join(dir, `SB_Hero_${id}_HD.glb`), id); all.push(r); for (const p of r.parts) console.log((id + ((p.name[0] === "s" ? shields.has(id) : !off.has(id)) ? "*" : "")).padEnd(13), p.name.padEnd(9), `reach ${p.reach.toFixed(2)} m | deepest ${(100 * p.low).toFixed(0).padStart(4)} cm ${p.lw.padEnd(18)} | highest ${(100 * p.high).toFixed(0).padStart(4)} cm ${p.hw} | ${p.verts} verts`); } catch (e) { console.log(id, "skipped:", e.message); }
  if (json) fs.writeFileSync(json, JSON.stringify(all));
}
