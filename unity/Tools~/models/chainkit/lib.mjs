// Chain-weapon kit shared code (README.md): the spec, the body/weapon vertex sets, and a per-clip replay from the idle.
import fs from "fs"; import path from "path"; import { pathToFileURL, fileURLToPath } from "url";
const HERE = path.dirname(fileURLToPath(import.meta.url));
export const SPEC = JSON.parse(fs.readFileSync(path.join(HERE, "weapons.json"), "utf8"));
export const M = await import(pathToFileURL(path.join(HERE, "..", "gear_sim.mjs")).href);

// The hero's weapons with their kind's rules merged in; env HAND=l|r overrides the hand (a body not rebuilt yet).
export function weaponsOf(hero) {
  const h = SPEC.heroes[hero]; if (!h) throw new Error(`no hero '${hero}' in chainkit/weapons.json`);
  return h.weapons.map((w) => ({ ...SPEC.kinds[w.kind], ...w, hand: process.env.HAND || w.hand }));
}

const dominant = (h, v) => { let b = 0, bw = -1; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; b = h.J[v * 4 + k]; } return h.names[h.joints[b]]; };
const FINGER = /^(index|middle|ring|pinky|thumb)/;

// Vertex sets from the skin: the measured part of the weapon and the body parts (head torso hips armHold armFree legs).
// Weapon vertices are those on the weapon's spring group sb_<group>_<k>; 'end' keeps only the last joint's.
export function setsFor(h, w) {
  const grp = new RegExp(`^sb_${w.group}_(\\d+)$`); let last = -1;
  for (let v = 0; v < h.nv; v++) { const m = grp.exec(dominant(h, v)); if (m) last = Math.max(last, +m[1]); }
  if (last < 0) throw new Error(`no vertices on spring group sb_${w.group}_* (weapon ${w.kind}); rig the weapon first (L354)`);
  const part = { head: [], torso: [], hips: [], armHold: [], armFree: [], legs: [] }, measure = [];
  const hs = w.hand === "l" ? "l" : "r", fs_ = hs === "l" ? "r" : "l";
  for (let v = 0; v < h.nv; v++) {
    const n = dominant(h, v), m = grp.exec(n);
    if (m) { if (w.measure === "chain" || +m[1] === last) measure.push(v); continue; }
    if (/^sb_/.test(n)) continue;                                   // other spring parts (capes, skirts) are cloth, not body
    if (/head|neck/i.test(n)) part.head.push(v);
    else if (/pelvis/.test(n)) part.hips.push(v);
    else if (/spine|clavicle/.test(n)) part.torso.push(v);
    else if (/thigh|calf|foot|^ball_/.test(n)) part.legs.push(v);
    else if ((/arm|hand/.test(n) || FINGER.test(n)) && n.endsWith("_" + hs)) part.armHold.push(v);
    else if ((/arm|hand/.test(n) || FINGER.test(n)) && n.endsWith("_" + fs_)) part.armFree.push(v);
  }
  // sample big sets so a frame stays cheap: weapon points to <= 64, each body part to <= 1500
  const sample = (a, n) => a.length <= n ? a : Array.from({ length: n }, (_, i) => a[Math.floor(i * a.length / n)]);
  for (const k in part) part[k] = sample(part[k], 1500);
  return { measure: w.measure === "chain" ? sample(measure, 64) : measure, part, last };
}

// The hero's clips as the game plays them (clipcheck.txt line, or env CLIPS=a,b,c).
export function clipsOf(hero) {
  if (process.env.CLIPS) return process.env.CLIPS.split(",");
  const line = fs.readFileSync(path.join(HERE, "..", "clipcheck.txt"), "utf8").split(/\r?\n/).find((l) => l.split(/\s+/)[0] === hero);
  if (!line) throw new Error(`no clipcheck.txt line for ${hero}; pass CLIPS=`); return line.trim().split(/\s+/).slice(1);
}

// Replay each clip from the hero's idle, as the game starts it (L378: a tour played from the last clip shows transients the
// game never has). cb({ h, P, clip, t }) per 60 fps step of the clip itself (the idle warm-up is not reported).
export function replay(hero, glb, clips, idle, cb, opts = {}) {
  let H = null;
  for (const clip of clips) {
    const list = clip === idle ? [idle] : [idle, clip];
    M.simulate(hero, { carry: true, glb, clips: list, views: ["front"], size: 16, ...opts, onFrame: (f) => { H ||= f.h; if (f.clip === clip) cb({ h: f.h, P: f.P, clip, t: f.step / 60 }); } });
  }
  return H;
}

export const centre = (P, vs) => { const c = [0, 0, 0]; for (const v of vs) for (let k = 0; k < 3; k++) c[k] += P[v * 3 + k]; return c.map((x) => x / vs.length); };
export function argv(usage) {
  const a = process.argv.slice(2); if (!a.length) { console.error(usage); process.exit(1); }
  const hero = a[0], o = { hero, glb: undefined, out: undefined };
  for (let i = 1; i < a.length; i++) { if (a[i] === "--glb") o.glb = a[++i]; else if (a[i] === "--out") o.out = a[++i]; else if (a[i] === "--idle") o.idle = a[++i]; }
  return o;
}
