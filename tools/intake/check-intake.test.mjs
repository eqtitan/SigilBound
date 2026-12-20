// Intake rules for Codex / outside art drops (node --test tools/intake/check-intake.test.mjs)
import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { checkAsset, checkFolder, imageSize, isPow2, isGlb, isLfsPointer } from "./check-intake.mjs";

const png = (w, h) => { const b = Buffer.alloc(33); b.writeUInt32BE(0x89504e47, 0); b.writeUInt32BE(0x0d0a1a0a, 4); b.writeUInt32BE(13, 8);
  b.write("IHDR", 12, "ascii"); b.writeUInt32BE(w, 16); b.writeUInt32BE(h, 20); return b; };
const jpg = (w, h) => Buffer.from([0xff, 0xd8, 0xff, 0xe0, 0x00, 0x04, 0x00, 0x00, 0xff, 0xc0, 0x00, 0x11, 0x08, h >> 8, h & 255, w >> 8, w & 255, 3, 0, 0, 0, 0]);
const glb = () => { const b = Buffer.alloc(12); b.write("glTF", 0, "ascii"); b.writeUInt32LE(2, 4); b.writeUInt32LE(12, 8); return b; };
const manifest = (o = {}) => Buffer.from(JSON.stringify({ id: "hero_kael", type: "hero", author: "codex", tool: "Blender 4.2", licence: "project-original", ...o }));
const f = (rel, bytes, size = bytes ? bytes.length : 10) => ({ rel, bytes, size });
const good = () => [f("manifest.json", manifest()), f("hero_kael.glb", glb()), f("hero_kael_BaseColor.png", png(2048, 2048)),
  f("hero_kael_Normal.png", png(2048, 2048)), f("hero_kael_ORM.png", png(2048, 2048)), f("preview.png", png(1280, 720)), f("source/hero_kael.blend", null, 9e7)];

test("headers: png, jpeg, glb, lfs pointer, powers of two", () => {
  assert.deepEqual(imageSize(png(2048, 1024)), { w: 2048, h: 1024, kind: "png" });
  assert.deepEqual(imageSize(jpg(512, 256)), { w: 512, h: 256, kind: "jpg" });
  assert.equal(imageSize(Buffer.from("hello world, not an image")), null);
  assert.ok(isGlb(glb()));
  assert.ok(isLfsPointer("version https://git-lfs.github.com/spec/v1\noid sha256:abc\nsize 12\n"));
  assert.ok(isPow2(2048) && !isPow2(2000) && !isPow2(0));
});

test("a complete 2K hero drop passes with no warnings", () => {
  const r = checkAsset("hero_kael", good());
  assert.deepEqual(r.errors, []);
  assert.deepEqual(r.warnings, []);
});

test("manifest problems are errors", () => {
  assert.match(checkAsset("hero_kael", good().filter((x) => x.rel !== "manifest.json")).errors.join(), /missing manifest/);
  const swap = (m) => good().map((x) => x.rel === "manifest.json" ? f("manifest.json", manifest(m)) : x);
  assert.match(checkAsset("hero_kael", swap({ id: "kael" })).errors.join(), /must equal the folder name/);
  assert.match(checkAsset("hero_kael", swap({ licence: "CC-BY-NC-4.0" })).errors.join(), /not on the allowed list/);
  assert.match(checkAsset("hero_kael", swap({ licence: "CC-BY-4.0" })).errors.join(), /needs source_urls/);
  assert.match(checkAsset("hero_kael", swap({ type: "character" })).errors.join(), /type must be one of/);
  assert.match(checkAsset("hero_kael", swap({ type: "animation" })).errors.join(), /lists its clips/);
  assert.match(checkAsset("hero_kael", [f("manifest.json", Buffer.from("{nope"))]).errors.join(), /not valid JSON/);
});

test("textures: over 2K, not a power of two, JPEG normals are errors; under 2K warns", () => {
  const withTex = (rel, b) => [...good().filter((x) => !x.rel.endsWith("_BaseColor.png")), f(rel, b)];
  assert.match(checkAsset("hero_kael", withTex("hero_kael_BaseColor.png", png(4096, 4096))).errors.join(), /cap is 2048/);
  assert.match(checkAsset("hero_kael", withTex("hero_kael_BaseColor.png", png(2000, 2000))).errors.join(), /powers of two/);
  assert.match(checkAsset("hero_kael", [...good(), f("hero_kael_Normal.jpg", jpg(2048, 2048))]).errors.join(), /normal maps are PNG/);
  const small = checkAsset("hero_kael", withTex("hero_kael_BaseColor.png", png(1024, 1024)));
  assert.deepEqual(small.errors, []);
  assert.match(small.warnings.join(), /target is 2048/);
});

test("naming, folders and authoring formats", () => {
  assert.match(checkAsset("Hero-Kael", []).errors.join(), /lower snake_case/);
  assert.match(checkAsset("hero_kael", [...good(), f("Kael Final.png", png(64, 64))]).errors.join(), /name files hero_kael/);
  assert.match(checkAsset("hero_kael", [...good(), f("hero_kael.fbx", null, 100)]).errors.join(), /go in source\//);
  assert.match(checkAsset("hero_kael", [...good(), f("textures/hero_kael_ORM.png", png(64, 64))]).errors.join(), /only source\//);
  assert.match(checkAsset("hero_kael", [...good(), f("source/big.zip", null, 6e7)]).errors.join(), /not an LFS format/);
  assert.match(checkAsset("hero_kael", good().filter((x) => !x.rel.endsWith(".glb"))).errors.join(), /no \.glb/);
  assert.match(checkAsset("hero_kael", [...good().filter((x) => !x.rel.endsWith(".glb")), f("hero_kael.glb", Buffer.from("not a glb at all"))]).errors.join(), /not a glTF 2.0 binary/);
});

test("checkFolder reads a real folder; an empty or missing intake is fine", () => {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "intake-"));
  assert.deepEqual(checkFolder(path.join(root, "missing")).errors, []);
  const d = path.join(root, "prop_brazier");
  fs.mkdirSync(path.join(d, "source"), { recursive: true });
  fs.writeFileSync(path.join(d, "manifest.json"), manifest({ id: "prop_brazier", type: "prop" }));
  fs.writeFileSync(path.join(d, "prop_brazier.glb"), glb());
  fs.writeFileSync(path.join(d, "prop_brazier_BaseColor.png"), png(2048, 2048));
  fs.writeFileSync(path.join(d, "prop_brazier_Normal.png"), png(2048, 2048));
  fs.writeFileSync(path.join(d, "prop_brazier_ORM.png"), png(2048, 2048));
  fs.writeFileSync(path.join(d, "source", "prop_brazier.psd"), "x");
  fs.writeFileSync(path.join(root, "README.md"), "loose files at the top are ignored");
  const r = checkFolder(root);
  assert.equal(r.assets, 1);
  assert.deepEqual(r.errors, []);
  fs.rmSync(root, { recursive: true, force: true });
});
