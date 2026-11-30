// Rig landmark audit for image-to-3D heroes (brain L065): flags a skin whose joints missed the body.
// For every heroes_hd/*_HD.glb with the rest_fit marker it prints, per hero: how many vertices each side's thigh /
// upper arm / forearm owns (left/right ratio; ~1 on a two-legged, two-armed figure), the median x of the head and
// lower-leg vertices relative to the pelvis joint (the body's mid-line vs the skeleton's), and FLAG when the thigh
// ratio is below 0.33 or above 3 or a median is more than 8 cm off (arm ratios are shown only: held props skew them).
// Gowns, held props and one-sided capes make honest exceptions: look at each flagged hero (bind-pose render coloured
// by bone) before calling it broken.   Usage: node rig_audit.mjs [DIR]
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { NodeIO } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";

const dir = process.argv[2] || path.join(path.dirname(fileURLToPath(import.meta.url)), "heroes_hd");
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const rows = [];
for (const f of fs.readdirSync(dir).filter((n) => /_HD\.glb$/.test(n))) {
  const doc = await io.read(path.join(dir, f)); const root = doc.getRoot();
  if (!root.listNodes().some((n) => n.getName() === "rest_fit")) continue;
  const skin = root.listSkins()[0]; const jn = skin.listJoints().map((n) => n.getName());
  // the pelvis joint's bind x (inverse of its inverse bind matrix; rotation-only 3x3, so x = -(R^T t).x)
  const ib = skin.getInverseBindMatrices().getElement(jn.indexOf("pelvis"), []);
  const px = -(ib[0] * ib[12] + ib[1] * ib[13] + ib[2] * ib[14]);
  const cnt = {}; const head = [], legs = [];
  for (const mesh of root.listMeshes()) for (const prim of mesh.listPrimitives()) {
    const P = prim.getAttribute("POSITION"), J = prim.getAttribute("JOINTS_0"), W = prim.getAttribute("WEIGHTS_0");
    if (!P || !J || !W) continue;
    const p = [], j = [], w = [];
    for (let i = 0; i < P.getCount(); i++) {
      P.getElement(i, p); J.getElement(i, j); W.getElement(i, w);
      let m = 0; for (let k = 1; k < 4; k++) if (w[k] > w[m]) m = k;
      const b = jn[j[m]]; cnt[b] = (cnt[b] || 0) + 1;
      if (p[1] > 1.55 && p[1] < 1.75 && Math.abs(p[0] - px) < 0.35) head.push(p[0]);
      if (p[1] > 0.3 && p[1] < 0.6 && Math.abs(p[0] - px) < 0.4) legs.push(p[0]);
    }
  }
  const r = (a, b) => ((cnt[a] || 0) + 1) / ((cnt[b] || 0) + 1);
  const med = (a) => (a.length ? a.sort((x, y) => x - y)[a.length >> 1] : 0);
  const ratios = [r("thigh_l", "thigh_r"), r("upperarm_l", "upperarm_r"), r("lowerarm_l", "lowerarm_r")];
  const mids = [med(head) - px, med(legs) - px];
  const flag = ratios[0] < 0.33 || ratios[0] > 3 || mids.some((x) => Math.abs(x) > 0.08);   // arms: props skew them, shown only
  rows.push({ hero: f.replace(/^SB_Hero_|_HD\.glb$/g, ""), ratios, mids, flag });
}
rows.sort((a, b) => b.flag - a.flag || a.hero.localeCompare(b.hero));
console.log("hero        thigh L/R  upperarm L/R  forearm L/R  head x  legs x");
for (const o of rows) console.log(`${o.hero.padEnd(11)} ${o.ratios.map((x) => x.toFixed(2).padStart(10)).join("   ")}  ${o.mids.map((x) => x.toFixed(2).padStart(6)).join("  ")}${o.flag ? "  FLAG" : ""}`);
