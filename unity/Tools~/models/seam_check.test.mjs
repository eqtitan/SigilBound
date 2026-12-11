// Unit tests for seam_check's edge rules on a synthetic quad: `node --test unity/Tools~/models/seam_check.test.mjs`
// Two triangles share the edge x = 0 in 3D but sit on separate UV islands (left island u 0.1..0.3, right u 0.6..0.8),
// so the shared edge is a UV break. The albedo decides what each side shows.
import test from "node:test";
import assert from "node:assert/strict";
import { seamEdges } from "./seam_check.mjs";

const W = 256;
function albedo(fn) { const d = new Uint8Array(W * W * 4); for (let y = 0; y < W; y++) for (let x = 0; x < W; x++) { const c = fn(x / W, y / W); d.set([...c, 255], (y * W + x) * 4); } return { w: W, h: W, d }; }
// left tri: (-1,0) (0,0) (0,1); right tri: (0,0) (1,0) (0,1); the shared edge is (0,0)-(0,1)
function quad({ flatRight = false } = {}) {
  const P = Float64Array.from([-1, 0, 0, 0, 0, 0, 0, 1, 0, /* right, own vertices (UV break) */ 0, 0, 0, 1, 0, 0, 0, 1, 0]);
  const UV = Float64Array.from([0.1, 0.5, 0.3, 0.5, 0.3, 0.3, /* right island */ 0.6, 0.5, 0.8, 0.5, 0.6, 0.3]);
  if (flatRight) UV.set([0.7, 0.4, 0.7, 0.4, 0.7, 0.4], 6);
  return { P, UV, I: Uint32Array.from([0, 1, 2, 3, 4, 5]), nv: 6, onTex: new Uint8Array(6).fill(1) };
}

test("a designed colour border on an island edge (flat both sides) is not a seam", () => {
  const alb = albedo((u) => (u < 0.5 ? [200, 40, 40] : [40, 40, 200]));
  const { seams, open } = seamEdges(quad(), alb);
  assert.equal(seams.length, 0);
  assert.equal(open.length, 4);   // the quad's outer border
});

test("a gutter line along the island edge (same colour a few texels in) is a bake seam", () => {
  // both islands brown, but the left island's last 3 texels at its u = 0.3 edge are near black (gutter bleed)
  const alb = albedo((u) => (u > 0.3 - 3 / W && u < 0.3 + 1 / W ? [10, 10, 10] : [150, 100, 60]));
  const { seams } = seamEdges(quad(), alb);
  assert.equal(seams.length, 1);
  assert.equal(seams[0].kind, "bake");
});

test("a flat one-texel patch whose colour does not match the skin is a patch seam", () => {
  const alb = albedo((u) => (u > 0.65 && u < 0.75 ? [230, 230, 230] : [150, 100, 60]));
  const { seams } = seamEdges(quad({ flatRight: true }), alb);
  assert.equal(seams.length, 1);
  assert.equal(seams[0].kind, "patch");
});

test("a flat patch that matches the skin is not a seam", () => {
  const alb = albedo(() => [150, 100, 60]);
  const { seams } = seamEdges(quad({ flatRight: true }), alb);
  assert.equal(seams.length, 0);
});

test("new geometry (isNew) counts as patch even with spread UVs", () => {
  const alb = albedo((u) => (u > 0.5 ? [40, 160, 40] : [150, 100, 60]));
  const { seams } = seamEdges(quad(), alb, (t) => t === 1);
  assert.equal(seams.length, 1);
  assert.equal(seams[0].kind, "patch");
});

// normals for the quad's six vertices: all +z (flat), or the shared edge's copies tilted apart about the y axis
const tilt = (deg) => { const r = deg * Math.PI / 180; return [Math.sin(r), 0, Math.cos(r)]; };
function withNormals(q, left, right) { const N = new Float64Array(18); for (let v = 0; v < 6; v++) N.set(v < 3 ? left(v) : right(v), v * 3); return N; }

test("a lighting seam (smooth surface, copies 30 degrees apart) is a split", () => {
  const q = quad(); const N = withNormals(q, (v) => (v === 0 ? [0, 0, 1] : tilt(-15)), (v) => (v === 4 ? [0, 0, 1] : tilt(15)));
  const { splits } = seamEdges(q, null, () => false, { normals: N });
  assert.equal(splits.length, 1);
});

test("a flat-shaded quad (every normal its face's) has no split", () => {
  const q = quad(); const N = withNormals(q, () => [0, 0, 1], () => [0, 0, 1]);
  assert.equal(seamEdges(q, null, () => false, { normals: N }).splits.length, 0);
});

test("--p0: any island-border step of 25/255 counts, even a designed-looking border", () => {
  const alb = albedo((u) => (u < 0.5 ? [120, 90, 60] : [160, 90, 60]));
  assert.equal(seamEdges(quad(), alb).seams.length, 0);
  const { seams } = seamEdges(quad(), alb, () => false, { p0: true });
  assert.equal(seams.length, 1);
  assert.equal(seams[0].kind, "step");
});
