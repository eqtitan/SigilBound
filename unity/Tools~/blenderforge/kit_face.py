"""Face and neckline clean-up for kit-body heroes (L464): the faults Faelan's hero page showed (faelan_face.py, faelan_touchup.py),
as one tool that takes the hero's name. Every step finds its targets by rule, not by triangle number.
 (1) Black face specks: head triangles whose texture piece was baked near black (albedo x AO) beside triangles that are not get a
     clean 4 px block in their neighbours' colour (their 3 vertices are split; nothing else moves).
 (2) AO specks: AO texels near black under head triangles beside bright neighbours take the neighbours' value (only lighter).
 (3) Tiny pieces (under 2 albedo px / half an AO texel) whose value clashes with EVERY triangle they touch take theirs.
 (4) Neckline: the collar's inner rim is a closed ring of open edges with the neck skin ending inside it, so the hero page sees
     through the gap into the body and out of the back (pale jagged "shards"). The neck's bottom edge runs 25 mm further down behind
     the rim in its own skin texels (outward), and the ring is capped deeper down with a dark fan facing up whose centre sinks 4 cm.
 (6) Closed holes in the scalp above the eyes, its open top under the hair included, are capped (Silas's halo showed through one at his hairline).
 (5) Stacked copies that can never show are dropped (room under the 25000 triangle cap).
 Steps for one hero only are in EXTRA at the bottom.

    py kit_face.py HERO SRC OUT     SRC/OUT paths without .glb; reads SRC.glb, SRC_albedo.jpg, SRC_ao.jpg (if any); writes OUT.*
    DEBUG=1 ...                      paints every selection magenta (rings green) and adds no geometry
"""
import sys,os,shutil,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import glb_io as G
from PIL import Image,ImageDraw
from scipy import ndimage
from collections import defaultdict
HERO,SRC,OUT=sys.argv[1:4];DBG=os.environ.get('DEBUG')=='1';MAG=np.array([255,0,255])
h=G.Hero(SRC+'.glb');V,N,U,F,J,W=[np.asarray(x).copy() for x in (h.V,h.N,h.UV,h.F,h.J,h.W)];hd=h.jnames.index('Head');n0=len(V)
j,b=G.load(SRC+'.glb');prim=j['meshes'][next(n['mesh'] for n in j['nodes'] if 'mesh' in n and 'skin' in n)]['primitives'][0]
COL=None
if 'COLOR_0' in prim['attributes']:
    ca=prim['attributes'].pop('COLOR_0');COL=np.asarray(G.acc(j,b,ca),float);COL=np.round(COL*(255 if COL.max()<=1.0001 else 1)).astype(np.uint8)
    assert j['accessors'][ca]['bufferView']==len(j['bufferViews'])-1 and ca==len(j['accessors'])-1,'COLOR_0 is expected last'
A=np.asarray(Image.open(SRC+'_albedo.jpg').convert('RGB')).astype(int).copy();S=A.shape[0]
HAS_AO=os.path.exists(SRC+'_ao.jpg')
if HAS_AO:Ia=Image.open(SRC+'_ao.jpg');O=np.asarray(Ia.convert('L')).astype(int).copy();SA=O.shape[0]
T=V[F];cen=T.mean(1);nt=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);nt/=np.linalg.norm(nt,axis=1,keepdims=True)+1e-12
q=(U[F].mean(1)*S).astype(int).clip(0,S-1);ta=A[q[:,1],q[:,0]]
ao=np.asarray(Image.fromarray(O.astype(np.uint8)).resize((S,S),Image.BILINEAR)).astype(float)[q[:,1],q[:,0]] if HAS_AO else np.full(len(F),255.)
tc=ta*ao[:,None]/255                                                   # what the game shows
e_=U[F]*S;uva=np.abs((e_[:,1,0]-e_[:,0,0])*(e_[:,2,1]-e_[:,0,1])-(e_[:,1,1]-e_[:,0,1])*(e_[:,2,0]-e_[:,0,0]))/2   # texture piece, albedo px
hw=np.where(J==hd,W,0).sum(1)[F].mean(1)>.5;headymin=V[(J[:,0]==hd)&(W[:,0]>.9)][:,1].min()
wb=G.weld(V);rep={}
for i,w in enumerate(wb):rep.setdefault(w,i)
w2t=defaultdict(list)
for f in range(len(F)):
    for x in wb[F[f]]:w2t[x].append(f)
ed=defaultdict(list)
for f,t in enumerate(F):
    for a_,b_ in ((0,1),(1,2),(2,0)):ed[(wb[t[a_]],wb[t[b_]])].append(f)
und=defaultdict(int)
for (a_,b_),l in ed.items():und[tuple(sorted((a_,b_)))]+=len(l)
def fp(f,s=S,dil=False):
    e=U[F[f]]*s;lo=np.floor(e.min(0)).astype(int)-1;hi=np.ceil(e.max(0)).astype(int)+1
    m=Image.new('L',tuple(hi-lo+1));ImageDraw.Draw(m).polygon([tuple(p) for p in e-lo],fill=1,outline=1);m=np.asarray(m)>0
    if dil:m=ndimage.binary_dilation(m)
    ys,xs=np.where(m);ys+=lo[1];xs+=lo[0];k=(ys<s)&(xs<s)&(ys>=0)&(xs>=0);return ys[k],xs[k]
nV,nN,nU,nJ,nW,nF,nC=[],[],[],[],[],[],[]
def addv(i,p=None,n=None,uv=None,jj=None,ww=None):
    nV.append(V[i] if p is None else p);nN.append(N[i] if n is None else n);nU.append(U[i] if uv is None else uv);nJ.append(J[i] if jj is None else jj);nW.append(W[i] if ww is None else ww)
    nC.append((COL[i] if COL is not None else np.array([255,255,255,255]))*np.array([1,1,1,0]));return n0+len(nV)-1
newF=F.copy()
# ---- 1 black face specks -> a clean 4 px block each
black=tc.max(1)<14
def near(f):
    s=sorted(set(g for x in wb[F[f]] for g in w2t[x] if not black[g] and g!=f),key=lambda g:-(nt[g]@nt[f]))[:3]
    return np.median(ta[s],0).round().astype(int) if s else None
own=Image.new('L',(S,S));dr=ImageDraw.Draw(own)
for t in U[F]*S:dr.polygon([tuple(p) for p in t],fill=1,outline=1)
own=ndimage.binary_dilation(np.asarray(own)>0,iterations=2)
cells=[(x,y) for y in range(4,S-8,5) for x in range(4,S-8,5) if not own[y-1:y+6,x-1:x+6].any()]
def lone(f):                                                           # a speck, not a dark feature: at most one black triangle touches it
    return sum(black[g] for g in set(g for x in wb[F[f]] for g in w2t[x]) if g!=f)<=1
hb=[f for f in np.where(black&hw)[0] if lone(f) and near(f) is not None];print('black face specks:',len(hb),'| free 4 px blocks',len(cells))
assert len(cells)>=len(hb),'not enough free texture space'
for k,f in enumerate(hb):
    x,y=cells[k];A[y:y+4,x:x+4]=MAG if DBG else near(f)
    if HAS_AO:
        ax,ay=int((x+2)*SA/S),int((y+2)*SA/S);nb=[g for xx in wb[F[f]] for g in w2t[xx] if not black[g] and g!=f];O[ay,ax]=max(O[ay,ax],int(np.median(ao[nb])) if nb else 200)
    if DBG:ys,xs=fp(f);A[ys,xs]=MAG;continue
    uvs=[((x+.8)/S,(y+.8)/S),((x+3.2)/S,(y+.8)/S),((x+.8)/S,(y+3.2)/S)];newF[f]=[addv(i,uv=np.array(uv)) for i,uv in zip(F[f],uvs)]
# ---- 2 AO specks on the head (only lighter)
lit=0
if HAS_AO:
    qa=(U[F].mean(1)*SA).astype(int).clip(0,SA-1);av=O[qa[:,1],qa[:,0]].copy()
    for f in np.where(hw&~black)[0]:
        nb=[g for x in wb[F[f]] for g in w2t[x] if g!=f]
        if not nb:continue
        tgt=int(np.median(av[nb]))
        if av[f]>tgt-60:continue
        ys,xs=fp(f,SA,True);k=O[ys,xs]<tgt;O[ys[k],xs[k]]=0 if DBG else tgt;lit+=1
print('AO head specks lightened:',lit)
# ---- 3 tiny clashing pieces, whole body
skip=np.zeros(len(F),bool);skip[hb]=True
def fixmap(I,s,tinypx,name,lighten=False):
    qq=(U[F].mean(1)*s).astype(int).clip(0,s-1);v=I[qq[:,1],qq[:,0]].copy().reshape(len(F),-1).astype(int);e=U[F]*s
    ua=np.abs((e[:,1,0]-e[:,0,0])*(e[:,2,1]-e[:,0,1])-(e[:,1,1]-e[:,0,1])*(e[:,2,0]-e[:,0,0]))/2;tiny=(ua<tinypx)&~skip;n=0
    for f in np.where(tiny)[0]:
        nb=[g for x in wb[F[f]] for g in w2t[x] if g!=f and not tiny[g] and not black[g]]
        if len(nb)<2:continue
        d=np.abs(v[nb]-v[f]).max(1)
        if d.min()<=60:continue                                   # agrees with one neighbour: painted on purpose
        tgt=np.median(v[nb],0).round().astype(int)
        if tgt.max()<40 or (lighten and tgt[0]<=v[f][0]):continue
        ys,xs=fp(f,s,True);cur=I[ys,xs].reshape(len(ys),-1);k=np.abs(cur-v[f]).max(1)<=40
        I[ys[k],xs[k]]=(MAG if I.ndim==3 else 0) if DBG else (tgt if I.ndim==3 else tgt[0]);n+=1
    print(name,'tiny clashing pieces repainted:',n)
fixmap(A,S,2,'albedo')
if HAS_AO:fixmap(O,SA,.5,'AO',lighten=True)
# ---- 4 neckline: the collar ring, the neck's bottom edge
op=[(a_,b_) for (a_,b_),l in ed.items() if und[tuple(sorted((a_,b_)))]==1];nx={a_:b_ for a_,b_ in op}
loops=[];seen=set()
for a_ in list(nx):
    if a_ in seen:continue
    l=[a_];seen.add(a_);c_=nx.get(a_)
    while c_ is not None and c_ not in seen and len(l)<400:l.append(c_);seen.add(c_);c_=nx.get(c_)
    if c_==a_:loops.append(l)
rings=[]
for l in loops:
    p=V[[rep[x] for x in l]];m=p.mean(0)
    if len(l)>=12 and abs(m[0])<.03 and .15<np.ptp(p[:,0])<.34 and headymin-.15<m[1]<headymin+.02:rings.append(l)
print('collar rings:',[len(l) for l in rings])
inring=set(x for l in rings for x in l);ne=[]
# the neck skin is the head's main piece; a beard or hair piece has its own open bottom edge, and a skirt there sticks out beside the jaw (Gorrum)
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
wv=wb[F];_,comp=connected_components(coo_matrix((np.ones(len(F)*3),(wv.ravel(),np.repeat(wv[:,:1],3,1).ravel())),shape=(wb.max()+1,)*2),directed=False)
tcomp=comp[wv[:,0]];main=np.bincount(tcomp[hw]).argmax() if hw.any() else -1
for l in rings:
    p=V[[rep[x] for x in l]];m=p.mean(0);rad=np.linalg.norm((p-m)[:,[0,2]],axis=1).max()
    for a_,b_ in op:
        if a_ in inring or b_ in inring:continue
        pa,pb=V[rep[a_]],V[rep[b_]];mm=(pa+pb)/2;f=ed[(a_,b_)][0]
        if p[:,1].min()-.01<mm[1]<p[:,1].max()+.04 and np.linalg.norm((mm-m)[[0,2]])<rad+.01 and cen[f][1]>mm[1]+.001 and tcomp[f]==main:ne.append((a_,b_,f))
def below(pt,d=.025):                                                 # how far straight down to the next surface (the collar, the chest plate), at most d
    k=np.where((np.abs(cen[:,0]-pt[0])<.06)&(np.abs(cen[:,2]-pt[2])<.06)&(cen[:,1]<pt[1]-.002)&(cen[:,1]>pt[1]-d-.04))[0];best=d
    for f in k:
        a,b,c=T[f];v0,v1=b-a,c-a;dd=np.array([0,-1.,0]);h=np.cross(dd,v1);det=v0@h
        if abs(det)<1e-12:continue
        sv=pt-a;u=(sv@h)/det;q=np.cross(sv,v0);v=(dd@q)/det;t=(v1@q)/det
        if u>=0 and v>=0 and u+v<=1 and .002<t<best:best=t
    return best
print('neck bottom edges:',len(ne))
if DBG:
    for l in rings:
        for i in range(len(l)):ys,xs=fp(ed[(l[i],l[(i+1)%len(l)])][0]);A[ys,xs]=[0,255,0]
    for a_,b_,f in ne:ys,xs=fp(f);A[ys,xs]=MAG
else:
    def tuck(v):return v-[0,min(.025,below(v)+.004),0]                # down to the surface below and 4 mm into it, never past it: a skirt over Gorrum's chest plate stood out beside his jaw
    duv=U[F[min((ed[(l[i],l[(i+1)%len(l)])][0] for l in rings for i in range(len(l))),key=lambda f:tc[f].sum())]].mean(0) if rings else None
    DARK_SKIRT={'gorrum'}                                              # armour collars: a skirt that hangs free over the plate takes the collar's darkest paint and reads as shadow; on cloth collars (Hobb's red shirt) that paint showed as red teeth, so skin stays
    for side in (1,):
        for a_,b_,f in ne:
            t=list(F[f]);ia=next(v for v in t if wb[v]==a_);ib=next(v for v in t if wb[v]==b_)
            free=HERO in DARK_SKIRT and (below(V[ia])>=.025 or below(V[ib])>=.025);ua,ub=(duv,duv) if free else (U[ia],U[ib])
            A0,B0=addv(ia,n=side*N[ia],uv=ua),addv(ib,n=side*N[ib],uv=ub);A1,B1=addv(ia,p=tuck(V[ia]),n=side*N[ia],uv=ua),addv(ib,p=tuck(V[ib]),n=side*N[ib],uv=ub)
            nF.extend([[B0,A0,A1],[B0,A1,B1]] if side==1 else [[A0,B0,A1],[A1,B0,B1]])
    for l in rings:
        idx=[rep[x] for x in l];p=V[idx];m=p.mean(0)
        adj=[ed[(l[i],l[(i+1)%len(l)])][0] for i in range(len(l))];uv=U[F[min(adj,key=lambda f:tc[f].sum())]].mean(0)
        jw=defaultdict(float)
        for i in idx:
            for jj,ww in zip(J[i],W[i]):jw[int(jj)]+=ww
        top=sorted(jw.items(),key=lambda x:-x[1])[:4];cj=np.array([t[0] for t in top]+[0]*(4-len(top)));cw=np.array([t[1] for t in top]+[0.]*(4-len(top)));cw/=cw.sum()
        n=sum(np.cross(p[i]-m,p[(i+1)%len(p)]-m) for i in range(len(p)));n/=np.linalg.norm(n);n=n if n[1]>0 else -n;c=m-.04*n
        for side in (1,):
            ring=[addv(i,n=side*n,uv=uv) for i in idx];cc=addv(idx[0],p=c,n=side*n,uv=uv,jj=cj,ww=cw)
            for i in range(len(ring)):a_,b_=ring[i],ring[(i+1)%len(ring)];nF.append([a_,b_,cc] if side==1 else [b_,a_,cc])
# ---- 6 scalp holes: closed rings of open edges on the head above the eyes (small holes, and the scalp's open top under the hair cap)
# let what is behind show through where the hair leaves a gap (Silas's halo at the middle of his hairline). Each gets a flat fan wound like the surface around it, in the darkest piece within 3 cm (hair), not black.
hw_v=np.where(J==hd,W,0).sum(1);sc=0
for l in loops:
    if l in rings or not 3<=len(l)<=80:continue
    idx=[rep[x] for x in l];p=V[idx]
    if hw_v[idx].min()<.9 or p[:,1].mean()<headymin+.17 or np.ptp(p[:,0])>.16:continue
    m=p.mean(0);fn=[np.cross(p[(i+1)%len(p)]-m,p[i]-m) for i in range(len(p))];fn=[x/(np.linalg.norm(x)+1e-15) for x in fn]
    if np.linalg.norm(sum(fn))<.6*len(fn):continue                 # a twisted ring (a tuft's base): its fan folds over itself and would cancel
    adj=[ed[(l[i],l[(i+1)%len(l)])][0] for i in range(len(l))];sc+=1
    d_=np.linalg.norm(cen[:,None,:]-p[None,::max(1,len(p)//12)],axis=2).min(1);nb=np.where((d_<.03)&hw&(tc.max(1)>=20)&(uva>=2))[0]
    uv=U[F[nb[np.argmin(tc[nb].sum(1))]]].mean(0) if len(nb) else U[F[min(adj,key=lambda f:tc[f].sum())]].mean(0)   # the darkest real piece near it: hair
    if DBG:
        for f in adj:ys,xs=fp(f);A[ys,xs]=[0,255,255]
        continue
    m=p.mean(0);nn=sum(np.cross(p[i]-m,p[(i+1)%len(p)]-m) for i in range(len(p)));nn=-nn/(np.linalg.norm(nn)+1e-12)
    nm_=N[idx].mean(0);nm_/=np.linalg.norm(nm_)+1e-12;ring=[addv(i,uv=uv) for i in idx];cc=addv(idx[0],p=m,n=nm_,uv=uv)   # shaded like the scalp edge, not lit as a flat lid
    for i in range(len(ring)):nF.append([ring[(i+1)%len(ring)],ring[i],cc])     # the open edge runs a->b in its triangle: the cap takes b->a
print('scalp holes capped:',sc)
print('triangles added:',len(nF))
# ---- 5 stacked copies: a triangle on exactly the same welded corners, same winding, same skinning and a colour within 24 of its
# twin can never show (the depth test keeps one): the later copy is kept, the earlier dropped, where no edge is left open. Frees room under the 25000 cap.
t_=wb[F];r_=np.argmin(t_,1);k_=np.stack([t_[np.arange(len(t_)),(r_+i)%3] for i in range(3)],1);last={};drop=np.zeros(len(F),bool)
def skin(f):return np.round(np.r_[J[F[f]].ravel(),W[F[f]].ravel()*50])
for f in range(len(F)):
    key=tuple(k_[f])
    if key in last:
        g=last[key]
        ek=[tuple(sorted((t_[g][a_],t_[g][b_]))) for a_,b_ in ((0,1),(1,2),(2,0))]
        if g not in hb and f not in hb and np.abs(ta[g]-ta[f]).max()<=24 and np.array_equal(np.sort(skin(g)),np.sort(skin(f))) and min(und[e] for e in ek)>=3:
            drop[g]=True                                          # only where every edge keeps two triangles: no edge of the layer opens
            for e in ek:und[e]-=1
    last[key]=f
print('stacked hidden copies dropped:',int(drop.sum()))
if DBG or os.environ.get('NODROP')=='1':drop[:]=False
newF=newF[~drop]
# ---- steps for one hero
EXTRA={}
if HERO in EXTRA:EXTRA[HERO]()
# ---- write
V2=np.r_[V,np.array(nV).reshape(-1,3)];N2=np.r_[N,np.array(nN).reshape(-1,3)];U2=np.r_[U,np.array(nU).reshape(-1,2)];J2=np.r_[J,np.array(nJ).reshape(-1,4)];W2=np.r_[W,np.array(nW).reshape(-1,4)]
F2=np.r_[newF,np.array(nF,int).reshape(-1,3)];assert len(F2)<=25000 or DBG or os.environ.get('NODROP')=='1',f'over the 25000 triangle cap: {len(F2)}';print(HERO,'vertices',n0,'->',len(V2),'triangles',len(F),'->',len(F2))
out=bytearray(G.set_geometry(j,b,V2,N2,U2,J2,W2,F2))
if COL is not None:
    C2=np.r_[COL,np.array(nC,np.uint8).reshape(-1,4)].astype(np.uint8);bv=j['bufferViews'][-1];out=out[:bv['byteOffset']];out+=b'\0'*(-len(out)%4);bv['byteOffset']=len(out);bv['byteLength']=C2.nbytes;out+=C2.tobytes()
    ac=j['accessors'][ca];ac['count']=len(V2);prim['attributes']['COLOR_0']=ca;j['buffers'][0]['byteLength']=len(out)
G.save(OUT+'.glb',j,out)
Image.fromarray(A.astype(np.uint8)).save(OUT+'_albedo.jpg',quality=95,subsampling=0,optimize=True,progressive=True,comment=Image.open(SRC+'_albedo.jpg').info.get('comment',b''))
if HAS_AO:Image.fromarray(O.astype(np.uint8)).save(OUT+'_ao.jpg',quality=95,subsampling=0,optimize=True,progressive='progressive' in Ia.info,comment=Ia.info.get('comment',b''))
for x in ('glow.png','mat.png','normal.jpg'):
    if os.path.exists(f'{SRC}_{x}') and SRC!=OUT:shutil.copyfile(f'{SRC}_{x}',f'{OUT}_{x}')
