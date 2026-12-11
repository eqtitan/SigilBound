// Scoring the hero gates on labelled real cases (lesson L217; tools/release/gate-eval.mjs, gate-eval/README.md).
// A check takes one case and answers "flag" (it would stop this hero), "pass", or null (it cannot judge this case: no
// frames, no solids numbers). The score of a check is what it did on the cases it could judge:
//   catches      FAIL cases it flagged          misses        FAIL cases it passed
//   false alarms PASS cases it flagged          plus the time it took
// Pure functions: no files, no clock (the tool supplies images and timing).

// ---------- the tear line, exactly as Core/Rig/TearCheck.cs Over and tools/unity-smoke-check.sh judge it ----------
export const MARGIN = { areaGrow: 1.25, areaPlus: 50, vertsPlus: 8, sunkPlus: 25, holesGrow: 1.1, holesPlus: 20 };   // sunk was +10 until 2026-12-05
export function tearOver(after, line, { sunk = true, m = MARGIN } = {}) {
  const why = [];
  if (after.area > line.area * m.areaGrow + m.areaPlus) why.push(`area ${after.area} > ${line.area}`);
  if (after.loose > line.loose + m.vertsPlus) why.push(`loose ${after.loose} > ${line.loose}`);
  if (after.still > line.still + m.vertsPlus) why.push(`still ${after.still} > ${line.still}`);
  if (sunk && after.sunk > line.sunk + m.sunkPlus) why.push(`sunk ${after.sunk} > ${line.sunk}`);
  if (after.float > line.float + m.vertsPlus) why.push(`float ${after.float} > ${line.float}`);
  if (after.holes > line.holes * m.holesGrow + m.holesPlus) why.push(`holes ${after.holes} > ${line.holes}`);
  return why;
}

// ---------- image checks on a crop pair (grey 0..255, same size; the tool decodes the JPEGs) ----------
// The two builds frame a hero a few pixels apart, so the after crop is first slid to where it matches best.
export function align(a, b, w, h, range = 14) {
  let best = { dx: 0, dy: 0, s: Infinity };
  for (let dy = -range; dy <= range; dy += 2) for (let dx = -range; dx <= range; dx += 2) {
    let s = 0, n = 0;
    for (let y = range; y < h - range; y += 3) for (let x = range; x < w - range; x += 3) { s += Math.abs(a[y * w + x] - b[(y - dy) * w + (x - dx)]); n++; }
    const v = s / n + 0.01 * (Math.abs(dx) + Math.abs(dy)); // on a tie the smaller move wins (flat crops match everywhere)
    if (v < best.s) best = { dx, dy, s: v };
  }
  return best;
}
// Connected blobs (4-neighbour) of marked pixels; returns their sizes.
export function blobs(mark, w, h) {
  const seen = new Uint8Array(w * h), sizes = [], stack = [];
  for (let i = 0; i < w * h; i++) {
    if (!mark[i] || seen[i]) continue;
    let n = 0; stack.push(i); seen[i] = 1;
    while (stack.length) { const p = stack.pop(); n++; const x = p % w, y = (p - x) / w;
      for (const q of [x > 0 ? p - 1 : -1, x < w - 1 ? p + 1 : -1, y > 0 ? p - w : -1, y < h - 1 ? p + w : -1]) if (q >= 0 && mark[q] && !seen[q]) { seen[q] = 1; stack.push(q); } }
    sizes.push(n);
  }
  return sizes;
}
// New dark marks: pixels that are dark after the change where nothing dark was nearby before (a hole shows the dark
// inside or the background; drifting leaves and embers are bright, so they do not count). "Nearby" is a (2r+1) square:
// the two builds never line up to the pixel (the camera fits the hero's bounds), and without it every dark outline that
// moved by a pixel counted (first version, r = 0: 10 false alarms on 14 clean crops; r = 6: none, and Quill and Corvan still caught). Score = pixels in blobs of minBlob or more.
export function darkMarks(before, after, w, h, { drop = 45, dark = 70, minBlob = 6, r = 6 } = {}) {
  const sh = align(before, after, w, h), R = 16 + r, mark = new Uint8Array(w * h);
  // darkest value of "before" within r pixels (two passes: rows, then columns)
  const row = new Uint8Array(w * h), near = new Uint8Array(w * h);
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { let m = 255; for (let k = Math.max(0, x - r); k <= Math.min(w - 1, x + r); k++) if (before[y * w + k] < m) m = before[y * w + k]; row[y * w + x] = m; }
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { let m = 255; for (let k = Math.max(0, y - r); k <= Math.min(h - 1, y + r); k++) if (row[k * w + x] < m) m = row[k * w + x]; near[y * w + x] = m; }
  for (let y = R; y < h - R; y++) for (let x = R; x < w - R; x++) {
    const v = after[(y - sh.dy) * w + (x - sh.dx)];
    if (v < dark && near[y * w + x] - v > drop) mark[y * w + x] = 1;
  }
  return blobs(mark, w, h).filter((n) => n >= minBlob).reduce((s, n) => s + n, 0);
}
// Shape change: large areas that differ strongly either way (a cloth with a new outline). Leaves are large and bright
// too, so pixels that are leaf-coloured in either crop are left out (rgb needed). Score = pixels in blobs of 150 or more.
export function shapeChange(before, after, rgbBefore, rgbAfter, w, h, { diff = 45, minBlob = 150 } = {}) {
  const sh = align(before, after, w, h), R = 16, mark = new Uint8Array(w * h);
  const leaf = (c, i) => c[i * 3] > 150 && c[i * 3] - c[i * 3 + 2] > 70 && c[i * 3 + 1] > 70 && c[i * 3 + 1] < c[i * 3] - 20; // orange
  for (let y = R; y < h - R; y++) for (let x = R; x < w - R; x++) {
    const i = y * w + x, j = (y - sh.dy) * w + (x - sh.dx);
    if (Math.abs(before[i] - after[j]) > diff && !leaf(rgbBefore, i) && !leaf(rgbAfter, j)) mark[i] = 1;
  }
  return blobs(mark, w, h).filter((n) => n >= minBlob).reduce((s, n) => s + n, 0);
}

// ---------- the checks: today's gates and candidates. img(c) -> { before, after, rgbBefore, rgbAfter, w, h } or null ----------
export const CHECKS = {
  "tear-line": { status: "gate today (CI smoke check)", run: (c) => c.shipped || c.imageOnly ? null : tearOver(c.after.tear, c.before.tear).length ? "flag" : "pass",
    about: "a tear measure past its accepted line (area x1.25+50, loose/still/float +8, sunk +25, holes x1.1+20)" },
  "tear-line-sunk-10": { status: "the gate until 2026-12-05", run: (c) => c.shipped || c.imageOnly ? null : tearOver(c.after.tear, c.before.tear, { m: { ...MARGIN, sunkPlus: 10 } }).length ? "flag" : "pass",
    about: "the tear line with the old sunk margin of +10, kept for the record of that change" },
  "see-through-0.3": { status: "gate today (P1 Solids, hero-solids branch)", run: (c) => c.solid ? (c.solid.see >= 0.3 ? "flag" : "pass") : null,
    about: "solid_check: 0.3% or more of the silhouette is see-through in the worst view" },
  "tear-line-no-sunk": { status: "candidate", run: (c) => c.shipped || c.imageOnly ? null : tearOver(c.after.tear, c.before.tear, { sunk: false }).length ? "flag" : "pass",
    about: "the tear line without the sunk measure: scores the same as +25 here, but would not stop a hero that newly lies under the floor (L046, L125)" },
  "see-through-2.0": { status: "candidate", run: (c) => c.solid ? (c.solid.see >= 2.0 ? "flag" : "pass") : null, about: "solid_check at 2.0% instead of 0.3%" },
  "holes-rise-10": { status: "candidate", run: (c) => c.shipped || c.imageOnly ? null : c.after.tear.holes - c.before.tear.holes >= 10 ? "flag" : "pass", about: "open boundary grows by 10 cm or more (the line allows x1.1 + 20)" },
  "crop-dark-marks": { status: "candidate (new)", image: true, run: (c, img) => { const p = img(c); return p ? (darkMarks(p.before, p.after, p.w, p.h) >= 25 ? "flag" : "pass") : null; },
    about: "new dark marks in the before/after crop of one body area (25 px or more in blobs)" },
  "crop-shape": { status: "candidate (new)", image: true, run: (c, img) => { const p = img(c); return p ? (shapeChange(p.before, p.after, p.rgbBefore, p.rgbAfter, p.w, p.h) >= 900 ? "flag" : "pass") : null; },
    about: "a large changed area in the crop that is not a leaf (900 px or more in blobs of 150+)" },
};
// Sets: a hero is stopped when any member flags it; a set judges a case when any member can.
export const SETS = {
  "gates before 12-05": ["tear-line-sunk-10", "see-through-0.3"],
  "gates today": ["tear-line", "see-through-0.3"],
  "candidate set": ["tear-line-no-sunk", "see-through-2.0", "holes-rise-10", "crop-dark-marks", "crop-shape"],
};

export function score(cases, verdicts) { // verdicts: id -> "flag" | "pass" | null
  const s = { judged: 0, fails: 0, passes: 0, catches: [], misses: [], falseAlarms: [] };
  for (const c of cases) {
    const v = verdicts[c.id]; if (v == null) continue;
    s.judged++;
    if (c.label === "FAIL") { s.fails++; (v === "flag" ? s.catches : s.misses).push(c.id); }
    else { s.passes++; if (v === "flag") s.falseAlarms.push(c.id); }
  }
  s.catchRate = s.fails ? s.catches.length / s.fails : null;
  s.falseAlarmRate = s.passes ? s.falseAlarms.length / s.passes : null;
  return s;
}
export function runCheck(name, cases, img) { const v = {}; for (const c of cases) v[c.id] = CHECKS[name].run(c, img); return v; }
export function runSet(names, cases, img) {
  const each = names.map((n) => runCheck(n, cases, img)), v = {};
  for (const c of cases) { const r = each.map((e) => e[c.id]).filter((x) => x != null); v[c.id] = r.length ? (r.includes("flag") ? "flag" : "pass") : null; }
  return v;
}

// Keep-or-drop rule for a change (owner decision 2026-12-05): scored against the same cases as what it replaces.
//   better  more catches with no more false alarms, or fewer false alarms with no fewer catches
//   trade   better on the cases but at least twice the run time (report it; a person decides)
//   same / worse otherwise
export function compare(base, cand, baseMs = 0, candMs = 0) {
  const dc = cand.catches.length - base.catches.length, df = cand.falseAlarms.length - base.falseAlarms.length;
  const better = (dc > 0 && df <= 0) || (df < 0 && dc >= 0), worse = (dc < 0 && df >= 0) || (df > 0 && dc <= 0);
  const slow = baseMs > 0 ? candMs >= 2 * baseMs && candMs - baseMs >= 1000 : false;
  return { catches: dc, falseAlarms: df, verdict: better ? (slow ? "trade" : "better") : worse ? "worse" : dc === 0 && df === 0 ? "same" : "mixed", slow };
}
