// lining_simplify.mjs - simplify a lining sheet (blenderforge/rim_line.py) to a triangle count, its border locked so the lining
// still meets the rim of the piece it lines (lock false: the border may move by up to err of the sheet's size too). Reads JSON {V: [x,y,z,...], F: [a,b,c,...], target} on stdin, writes JSON {F, error}.
import { MeshoptSimplifier } from "meshoptimizer";

let s = ""; process.stdin.setEncoding("utf8");
process.stdin.on("data", (d) => (s += d));
process.stdin.on("end", async () => {
  await MeshoptSimplifier.ready;
  const { V, F, target, err = 0.05, lock = true, pin = null } = JSON.parse(s);
  let out, error;
  if (pin) {   // pinned vertices stay where they are (the lining's edge on the guard's rim); the rest of the border may move
    const n = V.length / 3, vl = new Uint8Array(n); for (const i of pin) vl[i] = 1;
    [out, error] = MeshoptSimplifier.simplifyWithAttributes(new Uint32Array(F), new Float32Array(V), 3, new Float32Array(n), 1, [0], vl, target * 3, err, []);
  } else [out, error] = MeshoptSimplifier.simplify(new Uint32Array(F), new Float32Array(V), 3, target * 3, err, lock ? ["LockBorder"] : []);
  process.stdout.write(JSON.stringify({ F: Array.from(out), error }));
});
