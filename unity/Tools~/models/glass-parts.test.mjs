// Glass parts through the model tools: `node --test glass-parts.test.mjs` (run in CI after prepare-models).
// A synthetic hero: a 40x40 grid body plus a 200-triangle SB_Glass ring (like Clemence's 400-triangle lens). The rarity trim and the weld
// work on the body and leave the lens's mesh, material name, slot and triangle count as they were; a hero without glass
// still gets its one body mesh.
import test from "node:test";
import assert from "node:assert/strict";
import { Document } from "@gltf-transform/core";
import { bodyPrim, glassMeshes, isGlassMesh, GLASS_SLOT } from "./glass-parts.mjs";
import { decimateDoc } from "./band-decimate.mjs";
import { weldDoc } from "./weld-hd.mjs";
import { readHero } from "./bake-maps.mjs";
import { NodeIO } from "@gltf-transform/core";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";

function grid(doc, buf, n, name, matName, ring = false) {
  const P = [], N = [], UV = [], I = [];
  for (let y = 0; y <= n; y++) for (let x = 0; x <= n; x++) {
    let px = x / n - 0.5, py = y / n - 0.5;
    if (ring) { const a = (x / n) * Math.PI * 2, r = 0.17 + 0.18 * (y / n); px = Math.cos(a) * r; py = Math.sin(a) * r; }
    P.push(px, py + 1, Math.sin(x * 0.7) * Math.cos(y * 0.5) * 0.02); N.push(0, 0, 1); UV.push(0.5 + px, 0.5 + py);
  }
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const a = y * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1; I.push(a, b, d, a, d, c); }
  const acc = (type, arr, T) => doc.createAccessor().setType(type).setArray(new T(arr)).setBuffer(buf);
  const prim = doc.createPrimitive()
    .setAttribute("POSITION", acc("VEC3", P, Float32Array)).setAttribute("NORMAL", acc("VEC3", N, Float32Array))
    .setAttribute("TEXCOORD_0", acc("VEC2", UV, Float32Array)).setIndices(acc("SCALAR", I, Uint32Array))
    .setMaterial(doc.createMaterial(matName));
  const mesh = doc.createMesh(name).addPrimitive(prim);
  doc.getRoot().listScenes()[0].addChild(doc.createNode(name).setMesh(mesh));
  return mesh;
}
function hero(withGlass) {
  const doc = new Document(), buf = doc.createBuffer();
  doc.createScene("s");
  doc.getRoot().setDefaultScene(doc.getRoot().listScenes()[0]);
  const body = grid(doc, buf, 40, "body", "clemence_body");
  const lens = withGlass ? grid(doc, buf, 10, "shield_lens", GLASS_SLOT, true) : null;
  return { doc, body, lens };
}
const tris = (mesh) => mesh.listPrimitives().reduce((s, p) => s + p.getIndices().getCount() / 3, 0);

test("bodyPrim finds the body beside a glass part, and the one mesh of a hero without glass", () => {
  const a = hero(true), b = hero(false);
  assert.equal(bodyPrim(a.doc), a.body.listPrimitives()[0]);
  assert.equal(bodyPrim(b.doc), b.body.listPrimitives()[0]);
  assert.ok(isGlassMesh(a.lens) && !isGlassMesh(a.body));
  assert.deepEqual(glassMeshes(a.doc), [{ name: "shield_lens", triangles: 200 }]);
  assert.deepEqual(glassMeshes(b.doc), []);
});

test("two body meshes (no glass) still count as not one body: no LOD, no trim, as before", () => {
  const a = hero(false);
  grid(a.doc, a.doc.getRoot().listBuffers()[0], 4, "extra", "other");
  assert.equal(bodyPrim(a.doc), null);
});

test("the rarity trim cuts the body and leaves the glass part as it was", async () => {
  const a = hero(true), before = tris(a.lens), lensIdx = Array.from(a.lens.listPrimitives()[0].getIndices().getArray());
  const r = await decimateDoc(a.doc, tris(a.body) * 0.5);
  assert.ok(!r.why, `trim ran (${r.why})`);
  assert.ok(tris(a.body) < 3200, `body trimmed (${tris(a.body)} of 3200)`);
  assert.equal(tris(a.lens), before);
  assert.deepEqual(Array.from(a.lens.listPrimitives()[0].getIndices().getArray()), lensIdx);
  assert.equal(a.lens.listPrimitives()[0].getMaterial().getName(), GLASS_SLOT);
  assert.equal(a.doc.getRoot().listMeshes().length, 2);
});

test("the weld keeps the glass part its own mesh, material name and triangle count", async () => {
  const a = hero(true), before = tris(a.lens);
  await weldDoc(a.doc);
  assert.equal(a.doc.getRoot().listMeshes().length, 2);
  assert.equal(tris(a.lens), before);
  assert.equal(a.lens.listPrimitives()[0].getMaterial().getName(), GLASS_SLOT);
  assert.equal(a.lens.getName(), "shield_lens");
});

test("the AO bake reads the body only: the lens casts no AO and writes nothing into the body atlas", async () => {
  const a = hero(true), b = hero(false), dir = fs.mkdtempSync(path.join(os.tmpdir(), "glass-")), io = new NodeIO();
  const fa = path.join(dir, "a.glb"), fb = path.join(dir, "b.glb");
  fs.writeFileSync(fa, await io.writeBinary(a.doc)); fs.writeFileSync(fb, await io.writeBinary(b.doc));
  const ra = await readHero(fa), rb = await readHero(fb);
  assert.equal(ra.idx.length, rb.idx.length);
  assert.deepEqual(Array.from(ra.uv), Array.from(rb.uv));
  fs.rmSync(dir, { recursive: true, force: true });
});
