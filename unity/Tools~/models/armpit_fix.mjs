// One command: measure how far a hero's sleeves are fused to the ribs, cut the armpits free, measure again (regen-b, 2026-12-11).
//   node armpit_fix.mjs HERO|FILE.glb [OUTDIR] [--install] [--hang 20] [--under 0.03] [--spread 0.22] [--force]
// Writes OUTDIR/SB_Hero_<id>_HD.glb (default ./armpit_out, git-ignored or delete it); --install puts it in heroes_hd, only when no
// fewer of the ten test poses pass and the bad triangles fall by a tenth. Needs Blender: SB_BPY = blender.exe (default: 4.2's usual place),
// SB_BPY_PATH = a folder with scipy for its Python. A hero with sources: put "armpits" and "soften" in his landmarks instead
// (blenderforge/armpits.py): cleaner, Silas passes 9 poses that way and 5 this way. It needs a
// closed skin: of 36 fused heroes tried on 2026-12-11 it refused 24 (old bodies full of holes), did not help 9 and helped 2. Then LOOK at every frame (L008).
import fs from "node:fs"; import path from "node:path"; import { execFileSync, spawnSync } from "node:child_process"; import { fileURLToPath } from "node:url";
const here = path.dirname(fileURLToPath(import.meta.url)), bf = path.join(here, "../blenderforge"), A = process.argv.slice(2), opt = {}, pos = [];
for (let i = 0; i < A.length; i++) if (A[i] === "--install" || A[i] === "--force") opt[A[i].slice(2)] = true; else if (A[i].startsWith("--")) opt[A[i].slice(2)] = A[++i]; else pos.push(A[i]);
if (!pos[0]) { console.log("usage: node armpit_fix.mjs HERO|FILE.glb [OUTDIR] [--install]"); process.exit(1); }
const src = pos[0].endsWith(".glb") ? path.resolve(pos[0]) : path.join(here, "heroes_hd", `SB_Hero_${pos[0]}_HD.glb`), out = path.resolve(pos[1] || "armpit_out"), dst = path.join(out, path.basename(src));
const B = process.env.SB_BPY || "C:/Program Files/Blender Foundation/Blender 4.2/blender.exe", env = { ...process.env, PYTHONPATH: process.env.SB_BPY_PATH || process.env.PYTHONPATH || "" };
fs.mkdirSync(out, { recursive: true });
const depth = (f) => { const t = execFileSync("node", [path.join(here, "armpit_depth.mjs"), f], { encoding: "utf8" }), d = [...t.matchAll(/drop (-?[\d.]+)/g)].map((m) => +m[1]); return d.length ? Math.max(...d) : NaN; };
const poses = (f, tag) => { const t = spawnSync(B, ["-b", "-P", path.join(bf, "pose_check.py"), "--", f, path.join(out, tag)], { encoding: "utf8", maxBuffer: 1 << 28 }).stdout, p = [...t.matchAll(/^POSE (\S+) ([\d.]+) (\[.*\]) .*(PASS|FAIL)/gm)]; if (!p.length) throw Error("pose_check gave no result for " + f);
  return { pass: p.filter((m) => m[4] === "PASS").length, bad: p.reduce((s, m) => s + [...m[3].matchAll(/, (\d+)\)/g)].reduce((x, y) => x + +y[1], 0), 0), line: p.map((m) => `${m[1]} ${(+m[2]).toFixed(2)}`).join("  ") }; };
const d0 = depth(src), id = path.basename(src).replace(/SB_Hero_|_HD\.glb/g, ""); console.log(`${id}: sleeves fused to about ${d0.toFixed(0)} cm under the shoulder joint` + (d0 > 10 ? "" : " - fine (under 10), nothing to do"));
if (!(d0 > 10) && !opt.force) process.exit(0);
const extra = ["hang", "under", "spread"].flatMap((k) => (opt[k] ? ["--" + k, opt[k]] : [])); fs.rmSync(dst, { force: true });
const r = spawnSync(B, ["-b", "--factory-startup", "--python-use-system-env", "-P", path.join(bf, "armpit_fix.py"), "--", src, dst, ...extra], { encoding: "utf8", env, maxBuffer: 1 << 28 }), log = r.stdout + r.stderr;
console.log(log.split(/\r?\n/).filter((l) => /^\[(fix|armpit)\]|Error/.test(l)).map((l) => "  " + l).join("\n"));
if (!fs.existsSync(dst)) { console.log(`${id}: NOT repaired`); process.exit(2); }
const a = poses(src, "before"), b = poses(dst, "after"), better = b.pass >= a.pass && b.bad < a.bad * 0.9;   // the COUNT must fall by a tenth: added triangles alone lower the share (L200)
console.log(`  before ${a.pass}/10 (${a.bad} bad triangles)  ${a.line}\n  after  ${b.pass}/10 (${b.bad} bad triangles)  ${b.line}`);
console.log(`${id}: depth ${d0.toFixed(0)} -> ${depth(dst).toFixed(0)} cm, poses ${a.pass} -> ${b.pass}, bad triangles ${a.bad} -> ${b.bad}: ${better ? "BETTER" : "NOT better, left alone"}`);
if (opt.install && better) { fs.copyFileSync(dst, path.join(here, "heroes_hd", path.basename(src))); console.log("installed; now bake-maps.mjs, physics_classify.py, prepare-models.mjs, and look at every frame"); }
