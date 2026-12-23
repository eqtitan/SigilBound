"""Faelan's last free round (lead's hero-page review of build 51196625430, L464), run once on faelan_touchup.py's output.
 (12) Collar lining: the pieces the touch-up added behind the collar and the neck slit carried normals that point sideways (a two-sided
      fan shares its corners between both sides). The game's edge light lit those dark walls in the screen's teal, so the background
      seemed to show through between neck and collar and down the slit. Every added triangle whose normal disagrees with the way it faces
      gets its own corners with its own facing normal: a dark lining, shaded as the surface it is.
 (13) Bare forearms (his card: bare arms to leather bracers): between the short sleeve and the bracers (t 0.45-1.5 along the bind-pose
      arm, 0 shoulder, 1 elbow, 2 hand) every dark green arm piece, and every dark piece from t 0.7, and the muddy brown pieces from t 0.65 to 1.38 (the short sleeve's hem and the bracers stay), take
      the colour of the nearest skin pieces, with dark texels up to 2 px past its outline (texture filtering samples them).
 Darker skin paint just above the bracer (t 1.25-1.47, under 4.8 cm from the bone; the bracer starts at 5) takes the tone and AO of
 the forearm skin above it. The AO under those pieces (baked dark for the cloth) is lifted to the nearby skin's AO.
 (15) Only the arm's skin mesh between the short sleeve and the bracer keeps this paint; every other arm-weighted piece (straps, the
      short sleeve's hem, shoulder guard, bracer rings, hand) gets SRC's albedo and AO back (not main's: round 1's
      speck fixes on the bracers and guard stay), texels within 2 px of it included.
 (14) Flecks: dark or green texels inside the skin pieces there, and 1 px past them, take that piece's own colour.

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
A=np.asarray(Image.open(SRC+'_albedo.jpg').convert('RGB')).astype(int).copy();S=A.shape[0];A_in=A.copy()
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
# ---- 13 bare forearms: stray green pieces between the short sleeve and the bracers take the skin's colour
from scipy.ndimage import binary_dilation
q=(U[F].mean(1)*S).astype(int).clip(0,S-1);cen=T.mean(1)
P={n:np.linalg.inv(h.IBM[i])[:3,3] for i,n in enumerate(h.jnames)}
def col(f):
    ys,xs=fp(f);return np.median(A[ys,xs],0) if len(ys) else A[q[f,1],q[f,0]]
def grow(f,it):
    ys,xs=fp(f)
    if not len(ys):return ys,xs
    m=np.zeros((ys.max()-ys.min()+2*it+1,xs.max()-xs.min()+2*it+1),bool);m[ys-ys.min()+it,xs-xs.min()+it]=True;m=binary_dilation(m,iterations=it)
    yy,xx=np.where(m);yy+=ys.min()-it;xx+=xs.min()-it;k=(yy>=0)&(xx>=0)&(yy<S)&(xx<S);return yy[k],xx[k]
skinish=lambda c:(c[...,0]>90)&(c[...,0]>c[...,2]+25)
darkish=lambda c:(c[...,:3].max(-1)<70)|((c[...,1]>=c[...,0])&(c[...,:3].max(-1)<110))
Ia=Image.open(SRC+'_ao.jpg');O=np.asarray(Ia.convert('L')).astype(float).copy();SO=O.shape[0]
def aofp(f):
    ys,xs=fp(f);return (ys*SO//S,xs*SO//S)
n13=n14=0
for side in 'lr':
    a_,b_,hd=P['upperarm_'+side],P['lowerarm_'+side],P['hand_'+side];ids=[h.jnames.index(x+side) for x in ('upperarm_','lowerarm_')]
    on=np.isin(J[F][:,:,0],ids).all(1);L1=np.linalg.norm(b_-a_);L2=np.linalg.norm(hd-b_)
    t=np.where(((cen-b_)@(hd-b_))>0,1+((cen-b_)@(hd-b_))/L2**2,((cen-a_)@(b_-a_))/L1**2)
    zone=np.where(on&(t>=.45)&(t<=1.5))[0];c=np.array([col(f) for f in zone])
    sk=skinish(c);dk=c.max(1)<60;gr=dk&(c[:,1]>c[:,0]);tz=t[zone]
    tgt=gr|(dk&(tz>=.7))|(~sk&(tz>=.65)&(tz<=1.38))   # and the muddy brown pieces between elbow and bracer
    tree=cKDTree(cen[zone[sk]]);skc=c[sk]
    for k_ in np.where(tgt)[0]:
        f=zone[k_];_,nn=tree.query(cen[f],6);cc=np.median(skc[nn],0)
        ao=np.median(np.concatenate([O[aofp(g)] for g in zone[sk][nn]]+[[O[q[f,1]*SO//S,q[f,0]*SO//S]]]));oy,ox=aofp(f);O[oy,ox]=np.maximum(O[oy,ox],ao)
        ys,xs=fp(f);A[ys,xs]=cc
        yy,xx=grow(f,2);m=darkish(A[yy,xx]);A[yy[m],xx[m]]=cc;n13+=1
    ax=(hd-b_)/L2;rr=np.linalg.norm((cen[zone]-b_)-np.outer((cen[zone]-b_)@ax,ax),axis=1)
    up=np.where(sk&(tz>=.95)&(tz<1.25))[0];ut=cKDTree(cen[zone[up]])
    for k_ in np.where((sk|tgt)&(tz>=1.25)&(tz<=1.47)&(rr<.048))[0]:   # darker skin paint just above the bracer, once hidden by the green pieces
        _,nn=ut.query(cen[zone[k_]],4);cc=np.median(c[up[nn]],0);f=zone[k_]
        ao=np.median(np.concatenate([O[aofp(g)] for g in zone[up[nn]]]));oy,ox=aofp(f);O[oy,ox]=np.maximum(O[oy,ox],ao)
        if tgt[k_] or c[k_].sum()<cc.sum()-12:
            ys,xs=fp(f);A[ys,xs]=cc;yy,xx=grow(f,2);m=darkish(A[yy,xx])|(A[yy,xx].sum(1)<cc.sum()-12);A[yy[m],xx[m]]=cc;n13+=1
    for k_ in np.where(sk)[0]:
        f=zone[k_];yy,xx=grow(f,1);m=darkish(A[yy,xx])
        if m.any():A[yy[m],xx[m]]=c[k_];n14+=int(m.sum())
print('stray green / dark arm pieces given skin:',n13,'| dark flecks in the skin:',n14)
# ---- 15 keep the paint to the forearm skin: on every arm-weighted piece but the arm's skin mesh between the short sleeve and the bracer
#         (straps, the short sleeve's hem, shoulder guard, bracer rings, hand), SRC's albedo and AO come back
#         (SRC, not main: round 1 already cleaned black specks off the bracer rings and the guard), margin texels within 2 px included
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
wb=G.weld(V);nw=wb.max()+1
_,comp=connected_components(coo_matrix((np.ones(len(F)*2),(np.r_[wb[F[:,0]],wb[F[:,1]]],np.r_[wb[F[:,1]],wb[F[:,2]]])),shape=(nw,nw)),directed=False);tc=comp[wb[F[:,0]]]
O_in=np.asarray(Image.open(SRC+'_ao.jpg').convert('L')).astype(float)
keep=np.zeros((S,S),bool);back=np.zeros((S,S),bool)
for side in 'lr':
    a_,b_,hd=P['upperarm_'+side],P['lowerarm_'+side],P['hand_'+side];L1=np.linalg.norm(b_-a_);L2=np.linalg.norm(hd-b_)
    t=np.where(((cen-b_)@(hd-b_))>0,1+((cen-b_)@(hd-b_))/L2**2,((cen-a_)@(b_-a_))/L1**2)
    armj=[i for i,nm in enumerate(h.jnames) if nm.endswith('_'+side) and any(k in nm for k in ('upperarm','lowerarm','hand','thumb','index','middle','ring','pinky'))]
    onarm=np.isin(J[F][:,:,0],armj).all(1)
    lo=np.isin(J[F][:,:,0],[h.jnames.index('lowerarm_'+side)]).all(1)
    skinpiece=np.bincount(tc[lo]).argmax()
    ok=onarm&(tc==skinpiece)&(t>=.45)&(t<=1.5)
    for f in np.where(onarm)[0]:
        ys,xs=fp(f)
        if ok[f]:keep[ys,xs]=True
        else:back[ys,xs]=True
    print(side,'arm skin piece',skinpiece,'triangles kept painted',int(ok.sum()),'| other arm triangles restored',int((onarm&~ok).sum()))
back=binary_dilation(back,iterations=2)&~keep
A[back]=A_in[back];bo=np.zeros(O.shape,bool);yy,xx=np.where(back);bo[yy*SO//S,xx*SO//S]=True
ko=np.zeros(O.shape,bool);yy,xx=np.where(keep);ko[yy*SO//S,xx*SO//S]=True;bo&=~ko;O[bo]=O_in[bo]
print('texels given SRC paint back: albedo',int(back.sum()),'AO',int(bo.sum()))
# ---- write
V2=np.r_[V,np.array(nV).reshape(-1,3)];N2=np.r_[N,np.array(nN).reshape(-1,3)];U2=np.r_[U,np.array(nU).reshape(-1,2)];J2=np.r_[J,np.array(nJ).reshape(-1,4)];W2=np.r_[W,np.array(nW).reshape(-1,4)]
C2=np.r_[COL,np.array(nC,np.uint8).reshape(-1,4)].astype(np.uint8)
out=G.set_geometry(j,b,V2,N2,U2,J2,W2,F2);out=bytearray(out)
bv=j['bufferViews'][cbv];out=out[:bv['byteOffset']];out+=b'\0'*(-len(out)%4);bv['byteOffset']=len(out);bv['byteLength']=C2.nbytes;out+=C2.tobytes()
ac=j['accessors'][ca];ac['count']=len(V2);ac['componentType']=5121;ac['normalized']=True;ac['type']='VEC4';ac.pop('byteOffset',None);prim['attributes']['COLOR_0']=ca;j['buffers'][0]['byteLength']=len(out)
G.save(OUT+'.glb',j,out);print('vertices',len(V),'->',len(V2),'triangles',len(F2))
Image.fromarray(A.astype(np.uint8)).save(OUT+'_albedo.jpg',quality=95,subsampling=0,optimize=True,progressive=True,comment=Image.open(SRC+'_albedo.jpg').info.get('comment',b''))
Image.fromarray(O.round().astype(np.uint8)).save(OUT+'_ao.jpg',quality=95,subsampling=0,optimize=True,progressive='progressive' in Ia.info,comment=Ia.info.get('comment',b''))
for x in ('_glow.png','_normal.jpg'):
    if os.path.exists(SRC+x) and os.path.abspath(SRC+x)!=os.path.abspath(OUT+x):open(OUT+x,'wb').write(open(SRC+x,'rb').read())
