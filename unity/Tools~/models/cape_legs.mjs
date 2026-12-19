// Cape cloth inside the legs (gear physics gate, docs/sigilbound/art/GEAR_PHYSICS.md 3): plays every clip a caped hero
// plays with the game's spring solver (gear_sim.mjs) and counts the cape vertices that sit more than 1 cm under the
// hero's own leg SKIN (a bind-pose radius profile per thigh / calf, 10 bins along the bone: the median distance of the
// vertices each bone dominates), summed over the frames ("vertex-frames"), plus the deepest point. The body colliders
// are thinner than the legs (30th-percentile girth), so a count against them missed most of the cloth inside the legs
// (Tallow: 62 against the collider, 422 against the skin); the collider count is still reported as coll / collCm. Two reviews of rendered frames missed capes 3-8 cm inside the legs in Hit_Kneel and Defeat_Slump;
// this number found them. Lying clips (Death01) are measured but not judged: a body lying on its cape always overlaps.
//
//   node cape_legs.mjs [HERO ...]         print the numbers for these heroes (default: every hero in the baseline)
//   node cape_legs.mjs --check            every baseline hero against docs/sigilbound/art/cape_legs_baseline.txt; exit 1 when over
//   node cape_legs.mjs --write-baseline HERO ...   measure and (re)write these heroes' lines after LOOKING at the frames
//   SB_KIND_DEFAULTS=1 node cape_legs.mjs HERO     the same hero on the cape kind's default settings (a before/after)
// tent = per clip, the median over its frames of the cape's spread across the hero over the shoulder width (a settled
// tent shows, a one-frame flare in a spin does not); the hero's tent is the worst clip (standing clips): wide leg colliders splayed capes
// to 1.7-2.5x in a kneel (L254). Over = vertex-frames > line + 10, deepest > line + 1 cm, or tent > line + 0.25. A hero whose SpringRigs cape entry widens ThighR / CalfR
// past the rest-clearance rule (PhysicsTests) MUST have a line here: the wide collider is allowed only while this passes.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { spawnSync, spawn } from "node:child_process";

const HERE = path.dirname(fileURLToPath(import.meta.url));
const BASE = path.join(HERE, "..", "..", "..", "docs", "sigilbound", "art", "cape_legs_baseline.txt");
const NOT_JUDGED = /^(Death01|Sig_[A-Z][a-z]+_Death)$/;   // a chain hero's own Death is Death01 re-keyed or a slump to the floor: lying, like Death01
const SKIN_IN = 0.01;
const SKIP_START = 10;   // steps (1/60 s) at the start of each clip not judged: the preview cuts between clips where the game crossfades (0.12 s), so a cape catching up from the last pose read as deep in the legs   // inside = more than 1 cm under the hero's own leg skin (bind-pose radius profile); less is cloth resting on it
const SKIP = /Idle|Walk_Loop|Enter$|^Interact$/;   // idles are the warm-up; Walk_Loop and the short enters repeat the run / cast poses

function clipsOf(id) {
  const l = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((x) => x.split(" ")[0] === id);
  if (!l) throw new Error(`${id}: not in clipcheck.txt`);
  const all = l.trim().split(" ").slice(1);
  return [all[0], ...all.slice(1).filter((c) => !SKIP.test(c))];
}

export async function measure(id) {
  const M = await import("./gear_sim.mjs");
  const clips = clipsOf(id); let cape = null, legs = null, arms = null, pel = -1, back = 0, backN = 0; const res = {};
  M.simulate(id, { glb: process.env.SB_GLB || undefined, clips, views: ["back"], size: 32, carry: true, onFrame: ({ h, P, clip, world, step }) => {
    if (!cape) {
      cape = [];
      for (let v = 0; v < h.nv; v++) { let sw = 0; for (let k = 0; k < 4; k++) { const n = h.names[h.joints[h.J[v * 4 + k]]] || ""; if (h.W[v * 4 + k] > 0 && /^sb_2\d_/.test(n)) sw += h.W[v * 4 + k]; } if (sw > 0.5) cape.push(v); }
      const ix = (n) => h.names.indexOf(n), R = M.radiiOf(id);
      arms = [ix("upperarm_l"), ix("upperarm_r"), ix("thigh_l"), ix("thigh_r")]; pel = ix("pelvis");
      legs = [["thigh_l", "calf_l", 7], ["calf_l", "foot_l", 8], ["thigh_r", "calf_r", 11], ["calf_r", "foot_r", 12]].map(([a, b, ri]) => ({ a: ix(a), b: ix(b), r: R ? R[ri] : 0.07 }));
      // skin profile: bind-pose world positions of the bones, the leg vertices each segment dominates, median radius per bin
      const W0 = M.bindWorld(h); const dom = new Int32Array(h.nv);
      for (let v = 0; v < h.nv; v++) { let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; bj = h.J[v * 4 + k]; } dom[v] = h.joints[bj]; }
      for (const c of legs) {
        const A = [W0[c.a][12], W0[c.a][13], W0[c.a][14]], B = [W0[c.b][12], W0[c.b][13], W0[c.b][14]]; const ab = [B[0] - A[0], B[1] - A[1], B[2] - A[2]], L2 = ab[0] * ab[0] + ab[1] * ab[1] + ab[2] * ab[2];
        const bins = Array.from({ length: 10 }, () => []);
        for (let v = 0; v < h.nv; v++) { if (dom[v] !== c.a || cape.includes(v)) continue;
          const q = [h.P[v * 3] - A[0], h.P[v * 3 + 1] - A[1], h.P[v * 3 + 2] - A[2]]; const t = (q[0] * ab[0] + q[1] * ab[1] + q[2] * ab[2]) / L2; if (t < 0 || t > 1) continue;
          bins[Math.min(9, t * 10 | 0)].push(Math.hypot(q[0] - ab[0] * t, q[1] - ab[1] * t, q[2] - ab[2] * t)); }
        c.skin = bins.map((b) => { if (b.length < 5) return c.r; b.sort((x, y) => x - y); return Math.max(c.r, b[b.length >> 1]); });
      }
    }
    if (clip !== clips[0] && step < SKIP_START) return;
    if (clip === clips[0]) {   // the idle: how far behind the hips the rear tenth of the cape stands (cm; a stiff cape stands out)
      if (step > 60) { const pz = world[pel][14]; const zs = cape.map((v) => pz - P[v * 3 + 2]).sort((x, y) => y - x); const k = Math.max(1, zs.length / 10 | 0); back += zs.slice(0, k).reduce((x, y) => x + y, 0) / k; backN++; }
      return;
    }
    // tent: the cape's spread across the hero (along the hip line, flattened) over the shoulder width; a cape pushed out
    // sideways by wide leg colliders read 1.7-2.5x in a kneel (L254)
    const W = (k) => [world[arms[k]][12], world[arms[k]][13], world[arms[k]][14]];
    const [ul, ur, tl, tr] = [0, 1, 2, 3].map(W); const sw = Math.hypot(ul[0] - ur[0], ul[1] - ur[1], ul[2] - ur[2]);
    let ax = [tl[0] - tr[0], 0, tl[2] - tr[2]]; const al = Math.hypot(ax[0], ax[2]) || 1; ax = [ax[0] / al, 0, ax[2] / al];
    let lo = 1e9, hi = -1e9; for (const v of cape) { const d = P[v * 3] * ax[0] + P[v * 3 + 2] * ax[2]; if (d < lo) lo = d; if (d > hi) hi = d; }
    const tent = sw > 1e-3 ? (hi - lo) / sw : 0;
    let worst = 0, n = 0, wSkin = 0, nSkin = 0;
    for (const v of cape) {
      const px = P[v * 3], py = P[v * 3 + 1], pz = P[v * 3 + 2];
      for (const c of legs) {
        const ax = world[c.a][12], ay = world[c.a][13], az = world[c.a][14], bx = world[c.b][12] - ax, by = world[c.b][13] - ay, bz = world[c.b][14] - az;
        const qx = px - ax, qy = py - ay, qz = pz - az, t = Math.max(0, Math.min(1, (qx * bx + qy * by + qz * bz) / (bx * bx + by * by + bz * bz)));
        const dd = Math.hypot(qx - bx * t, qy - by * t, qz - bz * t), pen = c.r - dd, skin = c.skin[Math.min(9, t * 10 | 0)] - dd;
        if (skin > wSkin) wSkin = skin;
        if (pen > worst) worst = pen;
        if (skin > SKIN_IN) { nSkin++; if (pen > 0.015) n++; break; }
        if (pen > 0.015) { n++; break; }
      }
    }
    const r = res[clip] || (res[clip] = { n: 0, cm: 0, skin: 0, skinCm: 0, tent: 0, tents: [] }); r.n += n; r.cm = Math.max(r.cm, Math.round(worst * 1000) / 10); if (!r.worstStep || nSkin > r.worstN) { r.worstStep = step; r.worstN = nSkin; } r.skin += nSkin; r.skinCm = Math.max(r.skinCm, Math.round(wSkin * 1000) / 10); r.tents.push(tent); const st = r.tents.slice().sort((x, y) => x - y); r.tent = Math.round(st[st.length >> 1] * 100) / 100;
  } });
  let n = 0, cm = 0, lying = 0, tent = 0, skin = 0, skinCm = 0;
  for (const [c, v] of Object.entries(res)) { if (NOT_JUDGED.test(c)) { lying += v.n; continue; } n += v.n; cm = Math.max(cm, v.cm); tent = Math.max(tent, v.tent); skin += v.skin; skinCm = Math.max(skinCm, v.skinCm); }
  for (const v of Object.values(res)) delete v.tents;
  return { id, n: skin, cm: skinCm, coll: n, collCm: cm, tent, idleBack: Math.round(1000 * back / Math.max(1, backN)) / 10, lying, clips: res, verts: cape ? cape.length : 0 };
}

export function readBaseline() {
  const out = {}; if (!fs.existsSync(BASE)) return out;
  for (const l of fs.readFileSync(BASE, "utf8").split(/\r?\n/)) { const m = /^(\w+) n=(\d+) cm=([\d.]+)(?: tent=([\d.]+))?/.exec(l); if (m) out[m[1]] = { n: +m[2], cm: +m[3], tent: m[4] !== undefined ? +m[4] : null }; }
  return out;
}

async function main() {
  const a = process.argv.slice(2);
  if (a[0] === "--one") { console.log(JSON.stringify(await measure(a[1]))); return; }
  const base = readBaseline(), check = a.includes("--check"), write = a.includes("--write-baseline");
  const ids = a.filter((x) => !x.startsWith("--")); const heroes = ids.length ? ids : Object.keys(base);
  // one child per hero, four at a time (each takes 15-30 s)
  const results = {}; const queue = heroes.slice();
  await Promise.all(Array.from({ length: Math.min(4, queue.length) }, async () => {
    while (queue.length) {
      const id = queue.shift();
      results[id] = await new Promise((resolve) => {
        const p = spawn(process.execPath, [fileURLToPath(import.meta.url), "--one", id], { env: process.env }); let o = "", e = "";
        p.stdout.on("data", (d) => (o += d)); p.stderr.on("data", (d) => (e += d));
        p.on("close", () => { try { resolve(JSON.parse(o.trim().split("\n").pop())); } catch { resolve({ id, error: (e || o).trim().split("\n").pop() }); } });
      });
    }
  }));
  let bad = 0;
  for (const id of heroes) {
    const r = results[id];
    if (r.error) { console.log(`${id.padEnd(12)} ERROR ${r.error}`); bad++; continue; }
    const b = base[id], over = b && (r.n > b.n + 10 || r.cm > b.cm + 1 || (b.tent !== null && r.tent > b.tent + 0.25));
    const worstClips = Object.entries(r.clips).filter(([c, v]) => v.skin > 0 && !NOT_JUDGED.test(c)).map(([c, v]) => `${c} ${v.skin} (${v.skinCm} cm)`).join(", ");
    console.log(`${id.padEnd(12)} n=${r.n} cm=${r.cm} tent=${r.tent} lying=${r.lying}${b ? ` line n=${b.n} cm=${b.cm}${b.tent !== null ? " tent=" + b.tent : ""}` : " (no line)"}${over ? " OVER" : ""}${worstClips ? "  " + worstClips : ""}`);
    if (over) bad++;
  }
  if (write) {
    const lines = fs.existsSync(BASE) ? fs.readFileSync(BASE, "utf8").split(/\r?\n/) : [];
    for (const id of heroes) { const r = results[id]; if (r.error) continue; const l = `${id} n=${r.n} cm=${r.cm} tent=${r.tent}`; const i = lines.findIndex((x) => x.split(" ")[0] === id); if (i >= 0) lines[i] = l; else lines.push(l); }
    fs.writeFileSync(BASE, lines.filter((x, i) => x.length || i < lines.length - 1).join("\n").replace(/\n*$/, "\n")); console.log(`wrote ${path.relative(process.cwd(), BASE)}`);
  }
  if (check) { console.log(bad ? `${bad} hero(es) over their cape-in-legs line.` : "No cape is further into the legs than its accepted line (a no-worse-than-today gate, not a clean bill: see cape_legs_baseline.txt)."); process.exit(bad ? 1 : 0); }
}
if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) main();
