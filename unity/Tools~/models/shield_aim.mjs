// Which way should a forearm shield face? For angles from straight out of the back of the arm (0) toward the hero's front (90), over
// the clips the hero REALLY plays (20 frames each): how many frames the held shaft passes through the shield's disc, how many the
// shield lies flat like a tray (its face within 32 degrees of straight up or down), and how far it faces the enemy on average.
//   node shield_aim.mjs HERO.glb CLIP [CLIP ...]        then wear_fix.mjs --shield DEG,0.75,-0.005   (lesson L256; read only)
// The disc is 31 cm, 12 cm off the forearm bone, 75 % down the forearm (Stormbearer); the clips come from ubc_anims.glb.
import { loadAll } from "./solid_check.mjs";
import { skin } from "./tear_check.mjs";
const sub=(a,b)=>a.map((x,i)=>x-b[i]),dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2],len=a=>Math.hypot(...a),add=(a,b,k=1)=>a.map((x,i)=>x+b[i]*k),cross=(p,q)=>[p[1]*q[2]-p[2]*q[1],p[2]*q[0]-p[0]*q[2],p[0]*q[1]-p[1]*q[0]],unit=a=>a.map(x=>x/len(a));
const clips = process.argv.slice(3); if (!clips.length) { console.error("usage: node shield_aim.mjs HERO.glb CLIP [CLIP ...]"); process.exit(2); }
const h = loadAll(process.argv[2]); const T=v=>{let b=0;for(let k=1;k<4;k++)if(h.W[v*4+k]>h.W[v*4+b])b=k;return h.names[h.joints[h.J[v*4+b]]]};
const sp=[];for(let v=0;v<h.nv;v++)if(T(v)==="hand_r"&&h.UV[v*2]>.667)sp.push(v);
const li=h.names.indexOf("lowerarm_l"),hi=h.names.indexOf("hand_l"); const inv=(m,p)=>{const d=[p[0]-m[12],p[1]-m[13],p[2]-m[14]];const s=m[0]**2+m[1]**2+m[2]**2;return [0,1,2].map(i=>(m[i*4]*d[0]+m[i*4+1]*d[1]+m[i*4+2]*d[2])/s)},ap=(m,p)=>[0,1,2].map(i=>m[i]*p[0]+m[4+i]*p[1]+m[8+i]*p[2]+m[12+i]);
const bw=skin(h,null,0).world,E=[bw[li][12],bw[li][13],bw[li][14]],Hd=[bw[hi][12],bw[hi][13],bw[hi][14]],X=unit(sub(Hd,E)),L=len(sub(Hd,E)),up=unit(sub([0,1,0],X.map(x=>x*X[1])));let fw=cross(X,up);if(fw[2]<0)fw=fw.map(x=>-x);
const cfg=[];for(const d of [-45,-30,-15,0,15,30,45,60,75,90])for(const f of [.75])cfg.push([d,f]);
const res=cfg.map(()=>({hit:{},fwd:{},tray:{}}));
for(const c of clips)for(let k=0;k<20;k++){const s=skin(h,c,(k+.5)/20),p=s.pos,w=s.world[li];
 const pts=sp.map(v=>[p[v*3],p[v*3+1],p[v*3+2]]);
 cfg.forEach(([d,f],i)=>{const r=d*Math.PI/180,n=unit(add(up.map(x=>x*Math.cos(r)),fw,Math.sin(r))),C0=add(add(E,X,L*f),n,.1+.02),C=ap(w,inv(bw[li],C0)),N=unit(sub(ap(w,inv(bw[li],add(C0,n,.1))),C));
  // penetration: spear vertices both sides of the disc plane with shaft crossing inside the radius
  let a=null;const ds=pts.map(q=>dot(sub(q,C),N));const near=pts.filter((q,j)=>Math.abs(ds[j])<.03&&len(add(sub(q,C),N,-ds[j]))<.31);
  const pos=ds.some(x=>x>.03),neg=ds.some(x=>x<-.03); let hit=near.length>2&&pos&&neg;
  if(!hit&&pos&&neg){const i1=ds.indexOf(Math.max(...ds)),i2=ds.indexOf(Math.min(...ds)),t=ds[i1]/(ds[i1]-ds[i2]),q=add(pts[i1],sub(pts[i2],pts[i1]),t);hit=len(sub(q,C))<.31;}
  if(hit)res[i].hit[c]=(res[i].hit[c]||0)+1; res[i].fwd[c]=(res[i].fwd[c]||0)+N[2]/20; if(Math.abs(N[1])>.85)res[i].tray[c]=(res[i].tray[c]||0)+1;});}
 const sh = (o) => Object.entries(o).map(([k, v]) => k + ":" + v).join(" ") || "none";
cfg.forEach(([d, f], i) => { const fw = Object.values(res[i].fwd); console.log(`deg ${d} | shaft through the disc: ${sh(res[i].hit)} | flat as a tray: ${sh(res[i].tray)} | faces forward ${(fw.reduce((a, b) => a + b, 0) / fw.length).toFixed(2)}`); });