import {MeshoptSimplifier as S} from 'meshoptimizer';import fs from 'fs';await S.ready;const d='bt/';
const rb=(f,T)=>{const b=fs.readFileSync(d+f);return new T(b.buffer.slice(b.byteOffset,b.byteOffset+b.length));};
let i=rb('i.bin',Uint32Array);const v=rb('v.bin',Float32Array),n=v.length/6,p=new Float32Array(n*3),a=new Float32Array(n*3);for(let k=0;k<n;k++)for(let c=0;c<3;c++){p[k*3+c]=v[k*6+c];a[k*3+c]=v[k*6+3+c];}
const T=+process.argv[2]*3;let e=.004,r;for(;e<.1;e*=1.5){r=S.simplifyWithAttributes(i,p,3,a,3,[.15,.15,.15],null,T,e,[]);i=r[0];if(i.length<=T*1.03)break;}
fs.writeFileSync(d+'o.bin',Buffer.from(i.buffer,i.byteOffset,i.byteLength));console.log(i.length/3,e);
