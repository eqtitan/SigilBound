// deepest point under the floor per clip (cm), by the bone that sinks; floor = the sole height in the bind pose
// node floor_check.mjs <hero.glb> <clip prefix ...> (uses ubc_anims.glb beside it; offline, no ground correction from the game)
import { loadHero, skin } from "./tear_check.mjs"; import fs from "node:fs";
const [f,...only]=process.argv.slice(2),h=loadHero(f),b=fs.readFileSync("ubc_anims.glb"),j=JSON.parse(b.subarray(20,20+b.readUInt32LE(12)));
const R=skin(h,null,0).pos;let fl=9;for(let v=0;v<h.nv;v++)fl=Math.min(fl,R[v*3+1]);
const top=v=>{let w=-1,t=0;for(let k=0;k<4;k++)if(h.W[v*4+k]>w){w=h.W[v*4+k];t=h.joints[h.J[v*4+k]]}return h.names[t]};
for(const a of j.animations){if(!only.some(o=>a.name.startsWith(o)))continue;const len=Math.max(...a.samplers.map(s=>j.accessors[s.input].max[0])),F=Math.round(len*30);const m={};for(let k=0;k<=F;k++){const P=skin(h,a.name,k/F).pos;for(let v=0;v<h.nv;v++){const d=fl-P[v*3+1];if(d>0.02){const n=top(v),x=m[n]??={d:0,fr:new Set()};if(d>x.d)x.d=d,x.at=k;x.fr.add(k)}}}
const r=Object.entries(m).sort((a,b)=>b[1].d-a[1].d).slice(0,4);console.log(a.name,r.length?r.map(([n,x])=>`${n} ${(x.d*100).toFixed(1)} cm at f${x.at} (${x.fr.size} of ${F+1} frames)`).join(", "):"nothing more than 2 cm under")}
