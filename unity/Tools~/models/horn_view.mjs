// horn_view.mjs CLIP...: how much of a hero's right forearm, hand and held item is drawn over (or under) her horns, from the
// cameras that look at her: the proof run's clip shots (perspective, az -55 front and 125 back in glTF terms, el 33, 2.2 H
// away, aimed at 0.62 H; ShotsMode.ClipCheck) and the battle sides (ortho, az +-70, el 33). Parts hidden behind the body do
// not count. A 3D gap says nothing here: Ashmira's pomegranate passed 12-25 cm from her horns and still read as through
// them from the front shot (run 48842621862, L252). Ashmira's numbers are built in: GLB=..., H (hero height) 1.93 m, horns =
// Head vertices more than 12 cm to the side above 1.45 m. PARTS=regex picks the bones; N=steps per clip; V=1 prints each step.
import {loadAll} from "./solid_check.mjs"; import {skin} from "./tear_check.mjs";
const h=loadAll(process.env.GLB||'heroes_hd/SB_Hero_ashmira_HD.glb'),jn=h.joints.map(i=>h.names[i]);
const dom=Array.from({length:h.nv},(_,v)=>{let b=0;for(let k=1;k<4;k++)if(h.W[v*4+k]>h.W[v*4+b])b=k;return jn[h.J[v*4+b]]});
const re=new RegExp(process.env.PARTS||"^(hand_r|acc_form1|lowerarm_r|lowerarm_twist_0[12]_r)$");
const horn=[],hand=[],body=[];for(let v=0;v<h.nv;v++){const x=h.P[v*3],y=h.P[v*3+1];if(dom[v]==='Head'&&Math.abs(x)>0.12&&y>1.45)horn.push(v);else if(re.test(dom[v]))hand.push(v);else if(v%2==0)body.push(v);}
const H=1.93,R=0.012;
const cams=[['proofF',-55,33,1],['proofB',125,33,1],['bR',-70,33,0],['bL',70,33,0]];
const steps=+(process.env.N||48);
for(const c of process.argv.slice(2)){let worst=[0];const row=[];const per={};for(let k=0;k<=steps;k++){const t=Math.min(.999,k/steps),P=skin(h,c,t).pos;let fw=0,fc='';
 for(const [nm,az,el,persp] of cams){const a=az*Math.PI/180,e=el*Math.PI/180,d=[Math.sin(a)*Math.cos(e),Math.sin(e),Math.cos(a)*Math.cos(e)],r=[Math.cos(a),0,-Math.sin(a)],u=[d[1]*r[2]-d[2]*r[1],d[2]*r[0]-d[0]*r[2],d[0]*r[1]-d[1]*r[0]];
  const look=[0,0.62*H,0],cp=look.map((x,i)=>x+d[i]*2.2*H);
  const pr=v=>{const p=[P[v*3]-look[0],P[v*3+1]-look[1],P[v*3+2]-look[2]];let X=p[0]*r[0]+p[1]*r[1]+p[2]*r[2],Y=p[0]*u[0]+p[1]*u[1]+p[2]*u[2];const near=p[0]*d[0]+p[1]*d[1]+p[2]*d[2];if(persp){const z=2.2*H-near;X*=2.2*H/z;Y*=2.2*H/z;}return [X,Y,near]};
  const bz=new Map();for(const v of body){const q=pr(v),k=Math.round(q[0]/R)+','+Math.round(q[1]/R);const z=bz.get(k);if(z===undefined||q[2]>z)bz.set(k,q[2]);}
  const g=new Set();for(const v of horn){const q=pr(v),i=Math.round(q[0]/R),j=Math.round(q[1]/R);for(let di=-1;di<=1;di++)for(let dj=-1;dj<=1;dj++)g.add((i+di)+','+(j+dj));}
  let n=0;for(const v of hand){const q=pr(v),k=Math.round(q[0]/R)+','+Math.round(q[1]/R);const z=bz.get(k);if(z!==undefined&&z>q[2]+0.03)continue;if(g.has(k))n++;}
  const f=n/hand.length;if(f>(per[nm]?.[0]??0))per[nm]=[f,t];if(f>fw){fw=f;fc=nm;}}
 if(fw>0.01)row.push(t.toFixed(2)+':'+(fw*100).toFixed(0)+'%@'+fc);if(fw>worst[0])worst=[fw,t,fc];}
 console.log(c,Object.entries(per).map(([k,[f,t]])=>k+' '+(f*100).toFixed(0)+'%@'+t.toFixed(2)).join('  ')||'clear');if(0)console.log(c,'worst',(worst[0]*100).toFixed(0)+'%',worst[1]!==undefined?'at t '+worst[1].toFixed(2)+' '+worst[2]:'');if(process.env.V)console.log(' ',row.join(' '));}
