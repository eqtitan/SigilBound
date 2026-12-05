// Appends the meshes of one SBP1 kit file to another, replacing same-named ones (Client/SceneryKit.Parse format).
//   node append_sbp.mjs base.bytes add.bytes out.bytes
import fs from 'fs';
const [basePath, addPath, outPath] = process.argv.slice(2);
function parse(b) {
  if (b.toString('latin1', 0, 4) !== 'SBP1') throw new Error('not SBP1');
  let o = 4; const n = b.readInt32LE(o); o += 4; const out = [];
  for (let k = 0; k < n; k++) {
    const s = o; const ln = b[o]; o += 1; const name = b.toString('utf8', o, o + ln); o += ln;
    const vc = b.readInt32LE(o); o += 4; const subs = b[o]; o += 1; let ic = 0;
    for (let i = 0; i < subs; i++) { ic += b.readInt32LE(o); o += 4; }
    o += 24 + vc * 11 + 2 * ic;
    out.push({ name, bytes: b.subarray(s, o) });
  }
  if (o !== b.length) throw new Error('trailing bytes');
  return out;
}
const add = parse(fs.readFileSync(addPath)), names = new Set(add.map(m => m.name));
const merged = parse(fs.readFileSync(basePath)).filter(m => !names.has(m.name)).concat(add);
const head = Buffer.alloc(8); head.write('SBP1', 0, 'latin1'); head.writeInt32LE(merged.length, 4);
fs.writeFileSync(outPath, Buffer.concat([head, ...merged.map(m => m.bytes)]));
console.log('ok', merged.length, 'meshes,', add.length, 'added or replaced');
