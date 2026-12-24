import { NodeIO } from "@gltf-transform/core";import { ALL_EXTENSIONS } from "@gltf-transform/extensions";import { quantize, dequantize, prune, dedup } from "@gltf-transform/functions";
const [,,i,o,n,t]=process.argv;const io=new NodeIO().registerExtensions(ALL_EXTENSIONS);const d=await io.read(i);
await d.transform(dequantize(),dedup(),prune({keepAttributes:true}),quantize({pattern:/^(NORMAL|TEXCOORD_0)$/,quantizeNormal:+n,quantizeTexcoord:+t}));await io.write(o,d);
