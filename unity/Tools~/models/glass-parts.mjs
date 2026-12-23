// Glass parts (Client/HeroGlass.cs): a hero may carry, beside its one body mesh, small meshes whose material is named
// SB_Glass (Clemence's lens). The model tools that work on "the hero's mesh" (LOD1/LOD2 in prepare-models, the rarity
// trim in band-decimate, the face and shade locks) take the body from bodyPrim() and leave glass meshes untouched; a hero
// without glass gets exactly the mesh it got before. Tested by glass-parts.test.mjs.
export const GLASS_SLOT = "SB_Glass";

export const isGlassMesh = (mesh) => mesh.listPrimitives().length > 0 && mesh.listPrimitives().every((p) => p.getMaterial() && p.getMaterial().getName() === GLASS_SLOT);

// The body primitive: the only primitive of the only non-glass mesh, or null when the hero is not "one body mesh with one
// primitive" (then, as before, no LOD and no trim).
export function bodyPrim(doc) {
  const body = doc.getRoot().listMeshes().filter((m) => !isGlassMesh(m));
  if (body.length !== 1 || body[0].listPrimitives().length !== 1) return null;
  return body[0].listPrimitives()[0];
}

// For checks and logs: [{ name, triangles }] of every glass mesh.
export const glassMeshes = (doc) => doc.getRoot().listMeshes().filter(isGlassMesh).map((m) => ({
  name: m.getName(), triangles: m.listPrimitives().reduce((s, p) => s + (p.getIndices() ? p.getIndices().getCount() : p.getAttribute("POSITION").getCount()) / 3, 0),
}));
