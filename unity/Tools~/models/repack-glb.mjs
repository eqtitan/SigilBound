// Drops accessors nothing uses, keeping every node (compress-hd.mjs's full prune would also drop the spring-chain tip nodes, which
// no mesh is skinned to). The numpy rig tools (blenderforge wing_chain.py, hoop_chain.py) append new JOINTS/WEIGHTS/IBM accessors
// and leave the old ones in the buffer: each pass added ~360 KB to Aveline v3 (2026-12-14). Usage: node repack-glb.mjs IN.glb OUT.glb
// Order for a high-detail hero with chains: accessory_attach -> compress-hd.mjs -> chain tools -> repack-glb.mjs -> face-rig.mjs.
import { NodeIO, PropertyType } from "@gltf-transform/core";
import { ALL_EXTENSIONS } from "@gltf-transform/extensions";
import { prune } from "@gltf-transform/functions";
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS);
const doc = await io.read(process.argv[2]);
await doc.transform(prune({ propertyTypes: [PropertyType.ACCESSOR] }));
await io.write(process.argv[3], doc);
