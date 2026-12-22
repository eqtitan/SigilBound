"""Faelan's hero-screen touch-up (L464), run once on faelan_face.py's output (the model shipped in f32d90b0): the four faults the
hero page's Close-up still showed.
 (8)  Collar: the collar's inner rim is an open ring and his neck skin ends inside it, so the hero page looked through the gap into the
      body and out of his back (pale jagged "shards" along the neckline). The neck's bottom edge runs 25 mm further down behind the rim
      in its own skin texels, and the ring is capped deeper down with a dark two-sided fan; two 4-edge holes under his jaw are capped.
 (9)  Hairline: light-tan teeth of forehead skin reach up under his curls; they take the hair-root colour beside them.
 (10) Thighs and knees: body-skin triangles lie up to 6 mm over the trousers (or 3 mm under) and show as orange slits; they go, as his
      arms' did in faelan_face.py step 6 (the trousers are behind each one).
 (11) Eyes: a dark spike points down from the outer corner of each eye: AO texels near black under skin triangles; they take the
      neighbours' AO (only lighter).

    py faelan_touchup.py SRC OUT     paths without .glb; reads and writes SRC.glb, SRC_albedo.jpg, SRC_ao.jpg
    DEBUG=1 py faelan_touchup.py ... paints every selection magenta in the albedo and removes nothing (to check what is picked)
"""
import sys,os,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import glb_io as G
from PIL import Image,ImageDraw
from scipy.spatial import cKDTree
from collections import defaultdict
SRC,OUT=sys.argv[1:3];DBG=os.environ.get('DEBUG')=='1'
h=G.Hero(SRC+'.glb');V,N,U,F,J,W=[np.asarray(x).copy() for x in (h.V,h.N,h.UV,h.F,h.J,h.W)];hd=h.jnames.index('Head')
j,b=G.load(SRC+'.glb');prim=j['meshes'][next(n['mesh'] for n in j['nodes'] if 'mesh' in n and 'skin' in n)]['primitives'][0]
ca=prim['attributes'].pop('COLOR_0');COL=G.acc(j,b,ca);COL=np.round(np.asarray(COL,float)*(255 if np.asarray(COL).max()<=1.0001 else 1)).astype(np.uint8)
cbv=j['accessors'][ca]['bufferView'];assert cbv==len(j['bufferViews'])-1 and ca==len(j['accessors'])-1,'COLOR_0 is expected last (faelan_face.py appends it)'
A=np.asarray(Image.open(SRC+'_albedo.jpg').convert('RGB')).astype(int).copy();S=A.shape[0]
T=V[F];cen=T.mean(1);nt=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);nt/=np.linalg.norm(nt,axis=1,keepdims=True)+1e-12
Ia=Image.open(SRC+'_ao.jpg');O=np.asarray(Ia.convert('L')).astype(float).copy();SA=O.shape[0];Oup=np.asarray(Image.fromarray(O.astype(np.uint8)).resize((S,S),Image.BILINEAR)).astype(float)
q=(U[F].mean(1)*S).astype(int).clip(0,S-1);ta=A[q[:,1],q[:,0]];ao=Oup[q[:,1],q[:,0]];tc=ta*ao[:,None]/255   # tc: what the game shows (albedo x AO)
uva=np.array([abs((lambda e:(e[1]-e[0])[0]*(e[2]-e[0])[1]-(e[1]-e[0])[1]*(e[2]-e[0])[0])(U[F[f]]*S))/2 for f in range(len(F))])   # UV area in albedo px
wb=G.weld(V);rep={}
for i,w in enumerate(wb):rep.setdefault(w,i)
ed=defaultdict(list)
for f,t in enumerate(F):
    for a_,b_ in ((0,1),(1,2),(2,0)):ed[(wb[t[a_]],wb[t[b_]])].append(f)
und=defaultdict(int)
for (a_,b_),l in ed.items():und[tuple(sorted((a_,b_)))]+=len(l)
def fp(f):
    e=U[F[f]]*S;lo=np.floor(e.min(0)).astype(int);hi=np.ceil(e.max(0)).astype(int)+1
    m=Image.new('L',tuple(hi-lo+1));ImageDraw.Draw(m).polygon([tuple(p) for p in e-lo],fill=1,outline=1);ys,xs=np.where(np.asarray(m)>0);ys+=lo[1];xs+=lo[0];k=(ys<S)&(xs<S)&(ys>=0)&(xs>=0);return ys[k],xs[k]
MAG=np.array([255,0,255])
# ---- 8 open rings at the collar and under the jaw: directed open edges (welded), chained into loops
op=[(a_,b_) for (a_,b_),l in ed.items() if und[tuple(sorted((a_,b_)))]==1]
nx={a_:b_ for a_,b_ in op}
loops=[];seen=set()
for a_ in list(nx):
    if a_ in seen:continue
    l=[a_];seen.add(a_);c_=nx.get(a_)
    while c_ is not None and c_ not in seen and len(l)<400:l.append(c_);seen.add(c_);c_=nx.get(c_)
    if c_==a_:loops.append(l)
caps=[]
for l in loops:
    p=V[[rep[x] for x in l]];m=p.mean(0)
    if not(1.46<m[1]<1.60 and abs(m[0])<.13 and len(l) in (4,24) and np.ptp(p[:,0])<.25):continue
    caps.append(l)
print('rings capped:',[len(l) for l in caps])
nV,nN,nU,nJ,nW,nF,nC=[],[],[],[],[],[],[];base=len(V)
for l in caps:
    idx=[rep[x] for x in l];p=V[idx];m=p.mean(0)
    adj=[ed[(l[i],l[(i+1)%len(l)])][0] for i in range(len(l))]
    pick=min(adj,key=lambda f:tc[f].sum()) if len(l)>4 else adj[0]          # the collar's darkest triangle, else the skin beside the hole
    uv=U[F[pick]].mean(0)
    jw=defaultdict(float)
    for i in idx:
        for jj,ww in zip(J[i],W[i]):jw[int(jj)]+=ww
    top=sorted(jw.items(),key=lambda x:-x[1])[:4];cj=np.array([t[0] for t in top]+[0]*(4-len(top)));cw=np.array([t[1] for t in top]+[0.]*(4-len(top)));cw/=cw.sum()
    n=np.zeros(3)
    for i in range(len(p)):n+=np.cross(p[i]-m,p[(i+1)%len(p)]-m)
    n/=np.linalg.norm(n)
    if n[1]<0:n=-n
    if len(l)>4:m=m-.04*n                     # the collar's cap sinks 4 cm at its centre, under the neck skin, so the V of the collar keeps its skin
    for side in (1,-1):
        s0=base+len(nV)
        for i in idx:nV.append(V[i]);nN.append(side*n);nU.append(uv);nJ.append(J[i]);nW.append(W[i]);nC.append(COL[i]*[1,1,1,0])
        nV.append(m);nN.append(side*n);nU.append(uv);nJ.append(cj);nW.append(cw);nC.append([255,255,255,0]);c0=s0+len(idx)
        for i in range(len(idx)):
            a_,b_=s0+i,s0+(i+1)%len(idx);nF.append([a_,b_,c0] if side==1 else [b_,a_,c0])
print('cap triangles added:',len(nF))
# the neck's own bottom edge (open, skin) runs down 25 mm as a skirt in the skin's texels, two-sided, so above the collar's rim the
# camera sees neck skin (the hero page lights his neck bright; a dark cap shows there as black teeth); the dark cap stays below it
inloop=set(x for l in caps for x in l)
skinish0=(ta[:,0]>90)&(ta[:,0]>ta[:,1]+12)&(ta[:,1]>ta[:,2]+10)
ne=[]
for a_,b_ in op:
    if a_ in inloop or b_ in inloop:continue
    pa,pb=V[rep[a_]],V[rep[b_]];m_=(pa+pb)/2;f=ed[(a_,b_)][0]
    if 1.46<m_[1]<1.60 and abs(m_[0])<.13 and skinish0[f]:ne.append((a_,b_,f))
for side in (1,-1):
    for a_,b_,f in ne:
        t=list(F[f]);ia=next(v for v in t if wb[v]==a_);ib=next(v for v in t if wb[v]==b_);s0=base+len(nV)
        for i in (ia,ib):nV.append(V[i]);nN.append(side*N[i]);nU.append(U[i]);nJ.append(J[i]);nW.append(W[i]);nC.append(COL[i]*[1,1,1,0])
        for i in (ia,ib):nV.append(V[i]-[0,.025,0]);nN.append(side*N[i]);nU.append(U[i]);nJ.append(J[i]);nW.append(W[i]);nC.append(COL[i]*[1,1,1,0])
        A0,B0,A1,B1=s0,s0+1,s0+2,s0+3
        nF+= [[B0,A0,A1],[B0,A1,B1]] if side==1 else [[A0,B0,A1],[A1,B0,B1]]
print('neck skirt: edges',len(ne),'| triangles added so far:',len(nF))
# ---- 9 the hairline's light-tan teeth under the curls take the hair-root colour beside them
hh=np.where(J==hd,W,0).sum(1)[F].min(1)>.5
tan=(tc[:,0]>=100)&(tc[:,1]>=80)&(tc[:,0]-tc[:,2]<66)
root=(tc[:,0]<95)&(tc[:,0]>55)&(tc[:,0]>tc[:,1]+20)
zone9=hh&(cen[:,1]>1.764)&(cen[:,1]<1.80)&(cen[:,2]>.035)&(np.abs(cen[:,0])<.058)
teeth=zone9&tan;rc=np.median(tc[zone9&root],0) if (zone9&root).any() else np.array([75,47,29])
print('hairline teeth repainted:',teeth.sum(),'with root colour',rc.round())
# ---- 11 the dark spike under each eye's outer corner is the AO map: skin triangles there whose AO is near black get their neighbours' (only lighter)
spike=hh&(ta[:,0]>90)&(ta[:,0]>ta[:,1]+12)&(ta[:,1]>ta[:,2]+10)&(ao<70)&(cen[:,1]>1.684)&(cen[:,1]<1.697)&(np.abs(cen[:,0])>.036)&(np.abs(cen[:,0])<.056)&(cen[:,2]>.06)
print('eye-corner spikes (dark AO under skin):',spike.sum(),np.where(spike)[0].tolist())
kc=cKDTree(cen)
def paint(sel,colfn):   # only texels no other triangle uses (curls and his temple share texels with the teeth)
    used=np.zeros((S,S),bool)
    for f in np.where(~sel&(uva<4000))[0]:
        ys,xs=fp(f);used[ys,xs]=True
    n=0
    for f in np.where(sel)[0]:
        ys,xs=fp(f);k=~used[ys,xs];c=MAG if DBG else colfn(f);A[ys[k],xs[k]]=np.round(c).astype(int);n+=k.sum()
    return n
n9=paint(teeth,lambda f:np.clip(rc/max(ao[f]/255,.3),0,255))
n11=0
for f in np.where(spike)[0]:
    nb=[g for g in kc.query_ball_point(cen[f],.006) if g!=f and hh[g] and ta[g,0]>90 and ao[g]>=110]
    v=np.median(ao[nb])*.9 if nb else 140.
    e=U[F[f]]*SA;lo=np.floor(e.min(0)).astype(int);hi=np.ceil(e.max(0)).astype(int)
    for y in range(lo[1],hi[1]+1):
        for x in range(lo[0],hi[0]+1):
            if 0<=x<SA and 0<=y<SA and O[y,x]<v:O[y,x]=0 if DBG else v;n11+=1
# ---- 10 thighs and knees: skin over (or just under) the trousers
skinish=(ta[:,0]>75)&(ta[:,0]>ta[:,1]+15)&(ta[:,1]>ta[:,2]+12)   # the slits' paint (albedo; the AO darkens some)
dark=ta.max(1)<45
legz=(cen[:,1]>.45)&(cen[:,1]<1.05)&(np.abs(cen[:,0])<.25)
fight=np.zeros(len(F),bool)
for i in np.where(skinish&legz)[0]:
    nb=np.array([g for g in kc.query_ball_point(cen[i],.04) if dark[g] and not skinish[g]])
    if not len(nb):continue
    a=T[nb,0];e1=T[nb,1]-a;e2=T[nb,2]-a;p_=np.cross(nt[i],e2);det=(e1*p_).sum(1);ok=abs(det)>1e-12;inv=np.where(ok,1/np.where(ok,det,1),0);s_=cen[i]-a
    u=(s_*p_).sum(1)*inv;qq=np.cross(s_,e1);v=(qq@nt[i])*inv;t=(e2*qq).sum(1)*inv;on=ok&(u>=0)&(v>=0)&(u+v<=1)
    fight[i]=(on&(((t<-1e-6)&(t>-.006))|((t>1e-6)&(t<.003)))).any()
print('leg skin triangles over the trousers:',fight.sum(),'heights',np.round(np.percentile(cen[fight][:,1],[0,50,100]),2) if fight.any() else '-')
if DBG:
    for f in np.where(fight)[0]:ys,xs=fp(f);A[ys,xs]=MAG
    for l in caps:
        for i in range(len(l)):f=ed[(l[i],l[(i+1)%len(l)])][0];ys,xs=fp(f);A[ys,xs]=[0,255,0]
    fight[:]=False
# ---- write
keep=~fight;V2=np.r_[V,np.array(nV)];N2=np.r_[N,np.array(nN)];U2=np.r_[U,np.array(nU)];J2=np.r_[J,np.array(nJ)];W2=np.r_[W,np.array(nW)];F2=np.r_[F[keep],np.array(nF)]
C2=np.r_[COL,np.array(nC,np.uint8)].astype(np.uint8)
out=G.set_geometry(j,b,V2,N2,U2,J2,W2,F2);out=bytearray(out)
bv=j['bufferViews'][cbv];out=out[:bv['byteOffset']];out+=b'\0'*(-len(out)%4);bv['byteOffset']=len(out);bv['byteLength']=C2.nbytes;out+=C2.tobytes()
ac=j['accessors'][ca];ac['count']=len(V2);ac['componentType']=5121;ac['normalized']=True;ac['type']='VEC4';ac.pop('byteOffset',None);prim['attributes']['COLOR_0']=ca;j['buffers'][0]['byteLength']=len(out)
G.save(OUT+'.glb',j,out);print('vertices',len(V),'->',len(V2),'triangles',len(F),'->',len(F2),'| albedo texels: teeth',n9,'| AO texels: eyes',n11)
Image.fromarray(A.astype(np.uint8)).save(OUT+'_albedo.jpg',quality=95,subsampling=0,optimize=True,progressive=True,comment=Image.open(SRC+'_albedo.jpg').info.get('comment',b''))
Image.fromarray(O.round().astype(np.uint8)).save(OUT+'_ao.jpg',quality=95,subsampling=0,optimize=True,progressive='progressive' in Ia.info,comment=Ia.info.get('comment',b''))
