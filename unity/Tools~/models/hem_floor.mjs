// A gown's hem under the floor (gear physics gate, docs/sigilbound/art/GEAR_PHYSICS.md): plays every clip a listed hero plays
// (clipcheck.txt) with the game's spring solver (gear_sim.mjs), on High (springs) and on Low (kinematic, no steps), and counts
// the skirt-cloth vertices (dominant joint a Skirt-kind chain bone sb_0..19) more than 5 mm under the floor (the holder's y = 0,
// where the ground is drawn). The chain bones never go under it, but the cloth between two chains can: lying on the floor the
// cloth curved inside the line of two chains 45 deg apart, and the body's lean rolled the chains, so in Ansel's kneel and death
// the hem went up to 8 cm under the ground and the ground cut stretches of it out of the picture (build 51215106474, L528).
// Every frame counts: there is no accepted line, a hem under the floor is a fault.
// The gold hem band (the skirt's lowest ring to the ring above it) is checked on its own as well: no point of it under the floor at
// all; no stretch of hem longer than THIN_RUN where the band is squashed to under THIN of its width (two chains splayed apart, the
// band blended half on each, folded edge-on: build 3aca022f2, Defeat on High, 54 cm of the front with no gold); and no point of it
// lying folded back in toward the body (a hem bone laid along its pose on Low, the robe tucked its hem under itself at the sides:
// 3aca022f2 Low). The ground hid none of these: the cloth was above it (L528).
//
//   node hem_floor.mjs [HERO ...]    print the numbers per clip (default: every hero in HEROES)
//   node hem_floor.mjs --check       every hero in HEROES; exit 1 when any frame of any clip has a hem vertex under the floor
//   SB_GLB=path node hem_floor.mjs HERO   the same for another model of the hero (a before/after)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const HERE = path.dirname(fileURLToPath(import.meta.url));
// floor-length robes and gowns on Skirt-kind chains whose hem reaches the floor (add a hero once its hem passes)
export const HEROES = ["ansel"];
export const SINK = 0.005;   // m under the floor a hem vertex may sit (a sliver the ground hides without a visible cut)
export const THIN = 0.4, THIN_RUN = 0.02;   // the gold band's posed/rest width below which it reads as missing, and the stretch of hem (m) that may be that thin

function clipsOf(id) {
  const l = fs.readFileSync(path.join(HERE, "clipcheck.txt"), "utf8").split(/\r?\n/).find((x) => x.split(" ")[0] === id);
  if (!l) throw new Error(`${id}: not in clipcheck.txt`);
  return l.trim().split(" ").slice(1);
}

// skirt cloth: the vertices whose largest weight is on a Skirt-kind chain bone (sb_0_* .. sb_19_*, GEAR_PHYSICS.md chain names)
export function skirtOf(h) {
  const out = [];
  for (let v = 0; v < h.nv; v++) {
    let bw = -1, bj = 0; for (let k = 0; k < 4; k++) if (h.W[v * 4 + k] > bw) { bw = h.W[v * 4 + k]; bj = h.J[v * 4 + k]; }
    const m = /^sb_(\d+)_/.exec(h.names[h.joints[bj]] || ""); if (m && +m[1] < 20) out.push(v);
  }
  return out;
}

// the gold hem band: each point of the skirt's lowest ring with its partner on the ring above (nearest at rest), and the outer layer's
// points in order round the ring; top = the skirt's top 6 cm (its centre stands for the body's axis)
export function bandOf(h, skirt) {
  const y = (v) => h.P[v * 3 + 1], y0 = Math.min(...skirt.map(y)), bot = skirt.filter((v) => y(v) < y0 + 0.004);
  const y1 = Math.min(...skirt.filter((v) => y(v) > y0 + 0.01).map(y)), up = skirt.filter((v) => Math.abs(y(v) - y1) < 0.004);
  const ymax = Math.max(...skirt.map(y)), top = skirt.filter((v) => y(v) > ymax - 0.06);
  const d = (a, b) => Math.hypot(h.P[a * 3] - h.P[b * 3], h.P[a * 3 + 1] - h.P[b * 3 + 1], h.P[a * 3 + 2] - h.P[b * 3 + 2]);
  const pairs = bot.map((b) => { let best = up[0], bd = 1e9; for (const u of up) { const x = d(b, u); if (x < bd) { bd = x; best = u; } } return [b, best, bd]; });
  const byA = new Map(); for (const p of pairs) { const b = p[0], a = Math.round(Math.atan2(h.P[b * 3], h.P[b * 3 + 2]) * 1800 / Math.PI), r = Math.hypot(h.P[b * 3], h.P[b * 3 + 2]); const o = byA.get(a); if (!o || r > o.r) byA.set(a, { r, p }); }
  const ring = [...byA.entries()].sort((a, b) => a[0] - b[0]).map((e) => e[1].p);
  return { pairs, ring, top, band: [...new Set(pairs.flatMap((p) => [p[0], p[1]]))] };
}
// one frame of the band: lowest point (m), longest thin stretch (m), points lying folded in
export function bandFrame(P, B) {
  let low = 1e9; for (const v of B.band) low = Math.min(low, P[v * 3 + 1]);
  let cx = 0, cz = 0; for (const v of B.top) { cx += P[v * 3]; cz += P[v * 3 + 2]; } cx /= B.top.length; cz /= B.top.length;
  const w = (p) => Math.hypot(P[p[0] * 3] - P[p[1] * 3], P[p[0] * 3 + 1] - P[p[1] * 3 + 1], P[p[0] * 3 + 2] - P[p[1] * 3 + 2]) / p[2];
  let run = 0, best = 0; const n = B.ring.length;
  for (let k = 0; k < 2 * n; k++) { const A = B.ring[k % n], C = B.ring[(k + 1) % n]; if ((w(A) + w(C)) / 2 < THIN) { run += Math.hypot(P[A[0] * 3] - P[C[0] * 3], P[A[0] * 3 + 2] - P[C[0] * 3 + 2]); best = Math.max(best, run); } else run = 0; if (k >= n && run === 0) break; }
  let folded = 0;
  for (const [b, u] of B.pairs) {   // lying (more along the floor than up), its edge pointing back toward the body
    const dx = P[b * 3] - P[u * 3], dy = P[b * 3 + 1] - P[u * 3 + 1], dz = P[b * 3 + 2] - P[u * 3 + 2], L = Math.hypot(dx, dy, dz), ox = P[b * 3] - cx, oz = P[b * 3 + 2] - cz, ol = Math.hypot(ox, oz);
    if (L > 1e-6 && ol > 1e-6 && Math.abs(dy) < 0.5 * L && (dx * ox + dz * oz) / (L * ol) < -0.5) folded++;
  }
  return { low, thin: best, folded };
}

// per clip: frames with a hem vertex under the floor, the deepest (mm) and the most vertices under in one frame
export async function measure(id, low = false) {
  const M = await import("./gear_sim.mjs");
  const clips = clipsOf(id), res = Object.fromEntries(clips.map((c) => [c, { frames: 0, of: 0, mm: 0, verts: 0, bandLow: 1e9, thin: 0, folded: 0, bad: 0 }])); let skirt = null, B = null;
  M.simulate(id, { glb: process.env.SB_GLB || undefined, clips, views: [], size: 32, carry: true, noSpring: low, onFrame: ({ h, P, clip }) => {
    if (!skirt) { skirt = skirtOf(h); if (skirt.length) B = bandOf(h, skirt); }
    const r = res[clip]; let n = 0, deep = 0;
    for (const v of skirt) { const y = P[v * 3 + 1]; if (y < -SINK) { n++; if (-y > deep) deep = -y; } }
    r.of++; if (n) { r.frames++; r.verts = Math.max(r.verts, n); r.mm = Math.max(r.mm, Math.round(deep * 1000)); }
    const f = bandFrame(P, B); r.bandLow = Math.min(r.bandLow, f.low); r.thin = Math.max(r.thin, f.thin); r.folded = Math.max(r.folded, f.folded);
    if (f.low < 0 || f.thin > THIN_RUN || f.folded > 0) r.bad++;
  } });
  if (!skirt || !skirt.length) throw new Error(`${id}: no skirt-kind cloth (sb_0..19 chains)`);
  return res;
}

if (process.argv[1] && fileURLToPath(import.meta.url) === path.resolve(process.argv[1])) {
  const args = process.argv.slice(2), check = args.includes("--check"), ids = args.filter((a) => !a.startsWith("--"));
  let bad = 0;
  for (const id of ids.length ? ids : HEROES) for (const low of [false, true]) {
    const res = await measure(id, low), tier = low ? "Low" : "High";
    for (const [clip, r] of Object.entries(res)) {
      const over = r.frames > 0, band = r.bad > 0; if (over) bad++; if (band) bad++;
      if (over || !check) console.log(`HEM ${id} ${tier} ${clip}: ${r.frames}/${r.of} frames under the floor, deepest ${r.mm} mm, ${r.verts} vertices${over ? " OVER" : ""}`);
      if (band || !check) console.log(`BAND ${id} ${tier} ${clip}: ${r.bad}/${r.of} frames with a fault; gold band lowest ${(r.bandLow * 1000).toFixed(1)} mm, longest stretch squashed under ${THIN * 100}% ${(r.thin * 100).toFixed(1)} cm, most points folded in ${r.folded}${band ? " OVER" : ""}`);
    }
    console.log(`HEM ${id} ${tier}: ${Object.values(res).filter((r) => r.frames).length} of ${Object.keys(res).length} clips with the hem under the floor; ${Object.values(res).filter((r) => r.bad).length} with the gold band under the floor, squashed or folded in`);
  }
  if (check && bad) { console.error(`hem_floor: ${bad} fault(s): a hem more than ${SINK * 1000} mm under the floor, or the gold band under it, squashed over ${THIN_RUN * 100} cm or folded in (L528)`); process.exit(1); }
}
