"""Faelan's last free round (lead's hero-page review of build 51196625430, L464), run once on faelan_touchup.py's output.
 (12) Collar lining: the pieces the touch-up added behind the collar and the neck slit carried normals that point sideways (a two-sided
      fan shares its corners between both sides). The game's edge light lit those dark walls in the screen's teal, so the background
      seemed to show through between neck and collar and down the slit. Every added triangle whose normal disagrees with the way it faces
      gets its own corners with its own facing normal: a dark lining, shaded as the surface it is.
 (13) Sleeves: f32d90b0's speck pass repainted near-black sleeve texels (the game lifts them to navy) in skin colour, a large orange patch
      above the right bracelets. Arm texels that were dark in ORIG get ORIG's paint back.
 (14) Sleeve specks: orange texels (lines, dots, a row of specks) inside a dark sleeve triangle take that triangle's dark colour, and a
      skin-coloured arm triangle with two or more dark neighbours turns dark (up to 4 passes), so the sleeve is one colour to the bracelets.

    py faelan_lining.py SRC ORIG OUT   paths without .glb; ORIG = the model before faelan_face.py (main's), for its albedo and triangles
"""
import sys,os,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import glb_io as G
from PIL import Image,ImageDraw
from scipy.spatial import cKDTree
from collections import defaultdict
SRC,ORIG,OUT=sys.argv[1:4]
h=G.Hero(SRC+'.glb');V,N,U,F,J,W=[np.asarray(x).copy() for x in (h.V,h.N,h.UV,h.F,h.J,h.W)]
j,b=G.load(SRC+'.glb');prim=j['meshes'][next(n['mesh'] for n in j['nodes'] if 'mesh' in n and 'skin' in n)]['primitives'][0]
ca=prim['attributes'].pop('COLOR_0');COL=G.acc(j,b,ca);COL=np.round(np.asarray(COL,float)*(255 if np.asarray(COL).max()<=1.0001 else 1)).astype(np.uint8)
cbv=j['accessors'][ca]['bufferView'];assert cbv==len(j['bufferViews'])-1 and ca==len(j['accessors'])-1,'COLOR_0 is expected last'
A=np.asarray(Image.open(SRC+'_albedo.jpg').convert('RGB')).astype(int).copy();S=A.shape[0]
A0=np.asarray(Image.open(ORIG+'_albedo.jpg').convert('RGB')).astype(int);assert A0.shape==A.shape
ho=G.Hero(ORIG+'.glb')
T=V[F];fn=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);fn/=np.linalg.norm(fn,axis=1,keepdims=True)+1e-12
def fp(f):
    e=U[F[f]]*S;lo=np.floor(e.min(0)).astype(int);hi=np.ceil(e.max(0)).astype(int)+1
    m=Image.new('L',tuple(hi-lo+1));ImageDraw.Draw(m).polygon([tuple(p) for p in e-lo],fill=1,outline=1);ys,xs=np.where(np.asarray(m)>0);ys+=lo[1];xs+=lo[0];k=(ys<S)&(xs<S)&(ys>=0)&(xs>=0);return ys[k],xs[k]
# ---- 12 added triangles: their own corners, their own facing normal
d,_=cKDTree(ho.V[ho.F].mean(1)).query(T.mean(1));added=d>1e-4
vn=N[F].mean(1);vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-12;wrong=added&((fn*vn).sum(1)<.5)
nV,nN,nU,nJ,nW,nC=[],[],[],[],[],[];F2=F.copy();n0=len(V)
for f in np.where(wrong)[0]:
    for k in range(3):
        i=F[f,k];nV.append(V[i]);nN.append(fn[f]);nU.append(U[i]);nJ.append(J[i]);nW.append(W[i]);nC.append(COL[i]);F2[f,k]=n0+len(nV)-1
print('added triangles:',added.sum(),'| given their own facing normal:',wrong.sum())
# ---- 13 sleeves: arm texels that were dark before the speck pass
arm=[h.jnames.index(n) for n in ('upperarm_l','lowerarm_l','upperarm_r','lowerarm_r')]
onarm=np.isin(J[F][:,:,0],arm).all(1)
q=(U[F].mean(1)*S).astype(int).clip(0,S-1)
n13=0
for f in np.where(onarm)[0]:
    ys,xs=fp(f)
    if not len(ys):continue
    o=A0[ys,xs];k=(o.max(1)<60)&(A[ys,xs].max(1)>=90)
    if k.mean()>.3:A[ys[k],xs[k]]=o[k];n13+=1
print('sleeve triangles given their dark paint back:',n13)
# ---- 14 orange inside the dark sleeve; skin pieces closed in by sleeve
wb=G.weld(V);ed=defaultdict(list)
for f,t in enumerate(F):
    for a_,b_ in ((0,1),(1,2),(2,0)):ed[tuple(sorted((wb[t[a_]],wb[t[b_]])))].append(f)
nb=defaultdict(set)
for l in ed.values():
    for x in l:nb[x].update(y for y in l if y!=x)
def col(f):
    ys,xs=fp(f);return np.median(A[ys,xs],0) if len(ys) else A[q[f,1],q[f,0]]
orange=lambda c:(c[...,0]>85)&(c[...,0]>c[...,2]+30)
n14p=n14t=0
for p in range(4):
    c=np.array([col(f) if onarm[f] else [0,0,0] for f in range(len(F))]);dk=onarm&(c.max(1)<60);ch=0
    for f in np.where(onarm&~dk&orange(c))[0]:
        dn=[g for g in nb[f] if dk[g]]
        if len(dn)>=2:ys,xs=fp(f);A[ys,xs]=np.median(c[dn],0);ch+=1
    n14t+=ch
    if not ch:break
c=np.array([col(f) if onarm[f] else [0,0,0] for f in range(len(F))]);dk=onarm&(c.max(1)<60)
for f in np.where(dk)[0]:
    ys,xs=fp(f);k=orange(A[ys,xs])
    if k.any():A[ys[k],xs[k]]=c[f];n14p+=int(k.sum())
from scipy.ndimage import binary_dilation
for f in np.where(dk)[0]:   # brown streaks at the pieces' edges (texels 1-2 px outside the footprint, sampled by filtering)
    ys,xs=fp(f)
    if not len(ys):continue
    m=np.zeros((ys.max()-ys.min()+5,xs.max()-xs.min()+5),bool);m[ys-ys.min()+2,xs-xs.min()+2]=True;m=binary_dilation(m,iterations=2)
    yy,xx=np.where(m);yy+=ys.min()-2;xx+=xs.min()-2;k=(yy>=0)&(xx>=0)&(yy<S)&(xx<S);yy,xx=yy[k],xx[k]
    k=A[yy,xx].max(1)>c[f].max()+30
    if k.any():A[yy[k],xx[k]]=c[f];n14p+=int(k.sum())
print('skin pieces closed in by sleeve turned dark:',n14t,'| light texels in and around dark sleeve pieces:',n14p)
# ---- write
V2=np.r_[V,np.array(nV).reshape(-1,3)];N2=np.r_[N,np.array(nN).reshape(-1,3)];U2=np.r_[U,np.array(nU).reshape(-1,2)];J2=np.r_[J,np.array(nJ).reshape(-1,4)];W2=np.r_[W,np.array(nW).reshape(-1,4)]
C2=np.r_[COL,np.array(nC,np.uint8).reshape(-1,4)].astype(np.uint8)
out=G.set_geometry(j,b,V2,N2,U2,J2,W2,F2);out=bytearray(out)
bv=j['bufferViews'][cbv];out=out[:bv['byteOffset']];out+=b'\0'*(-len(out)%4);bv['byteOffset']=len(out);bv['byteLength']=C2.nbytes;out+=C2.tobytes()
ac=j['accessors'][ca];ac['count']=len(V2);ac['componentType']=5121;ac['normalized']=True;ac['type']='VEC4';ac.pop('byteOffset',None);prim['attributes']['COLOR_0']=ca;j['buffers'][0]['byteLength']=len(out)
G.save(OUT+'.glb',j,out);print('vertices',len(V),'->',len(V2),'triangles',len(F2))
Image.fromarray(A.astype(np.uint8)).save(OUT+'_albedo.jpg',quality=95,subsampling=0,optimize=True,progressive=True,comment=Image.open(SRC+'_albedo.jpg').info.get('comment',b''))
for x in ('_ao.jpg','_glow.png','_normal.jpg'):
    if os.path.exists(SRC+x) and os.path.abspath(SRC+x)!=os.path.abspath(OUT+x):open(OUT+x,'wb').write(open(SRC+x,'rb').read())
