"""Faelan's face (L464), run once on the model of 2026-12-17 (faelan_touchup.py runs after it): (1) a dome of hair roots and skin behind the gaps at his hairline, and skin behind the slits
between lid and brow; (2) triangles whose tiny texture piece was baked black get the colour of the triangles they touch; (4) AO texels black under tiny head pieces get their neighbours' value; (3) the vertex colour's alpha
marks his face for the soft shadow (HeroModels.SoftShadeOf). His face lies in hundreds of scraps, so his rect is the whole texture and the alpha alone
says where the shadow is lifted. (4) AO texels black under tiny head pieces get their neighbours' value (only lighter). (7) Skin paint left on his dark sleeves takes the sleeve's colour. (6) Skin triangles within 3 mm of a sleeve go. (5) Over the whole body, pieces too small to carry painted detail that clash with every neighbour get their value. Skin triangles fighting his sleeve (6) go, which keeps him under his 25000 triangles.

    py faelan_face.py SRC OUT      paths without .glb; reads and writes SRC.glb, SRC_albedo.jpg, SRC_ao.jpg
"""
import sys,os,numpy as np
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)));import glb_io as G
from PIL import Image,ImageDraw
from scipy.interpolate import RBFInterpolator
from scipy.spatial import cKDTree
from scipy import ndimage
SRC,OUT=sys.argv[1:3];h=G.Hero(SRC+'.glb');V,N,U,F,J,W=[x.copy() for x in (h.V,h.N,h.UV,h.F,h.J,h.W)];n0=len(V);hd=h.jnames.index('Head')
A=np.asarray(Image.open(SRC+'_albedo.jpg').convert('RGB')).astype(int).copy();S=1024
# ---- 1 the patch: a dome through the skull and the hair shell, only where neither covers him
C=np.array([0,1.70,0.]);T=V[F];cen=T.mean(1);cover=np.zeros(len(F),bool);cover[:1626]=True;cover[17958:18384]=True;ii=np.where(cover&(np.linalg.norm(cen-C,axis=1)<.13)&(cen[:,1]>1.69))[0]
dirs=lambda az,el:np.stack([np.sin(az)*np.cos(el),np.sin(el),np.cos(az)*np.cos(el)],-1)
def first(d):
    a=T[ii][:,0];e1=T[ii][:,1]-a;e2=T[ii][:,2]-a;p=np.cross(d,e2);det=(e1*p).sum(1);ok=abs(det)>1e-12;inv=np.where(ok,1/np.where(ok,det,1),0);s=C-a;u=(s*p).sum(1)*inv;q=np.cross(s,e1);v=(q@d)*inv;t=(e2*q).sum(1)*inv
    t=t[ok&(u>=0)&(v>=0)&(u+v<=1)&(t>.066)];return t.min() if len(t) else np.nan
st=6;az=np.radians(np.arange(-84,85,st));el=np.radians(np.arange(12,61,st));g=np.array([[first(dirs(a,e)) for a in az] for e in el])
fa,fe=np.meshgrid(np.radians(np.arange(-86,87,2)),np.radians(np.arange(10,63,2)));fine=np.array([[first(dirs(a,e)) for a,e in zip(ra,re)] for ra,re in zip(fa,fe)]);D=dirs(fa,fe);ok=np.isfinite(fine)
if 1:
    print('holes by height',{int(np.degrees(e)):' '.join(str(int(round(np.degrees(a)))) for a,o in zip(ra,rk) if not o) for e,ra,rk in zip(fe[:,0],fa,ok) if (~rk).any()})
rb=RBFInterpolator(D[ok],fine[ok],neighbors=60,smoothing=1e-5);hole=~ok;print('fine grid holes',hole.sum(),'of',hole.size)
hp=D[hole];P=[];Q=[];idx={}
def vid(i,k):
    if (i,k) not in idx:
        d=dirs(az[k],el[i]);r=rb(d[None])[0];r=min(r,g[i,k]) if np.isfinite(g[i,k]) else r;idx[i,k]=len(P);P.append(C+d*(r-.0009))
    return idx[i,k]
for i in range(len(el)-1):
    for k in range(len(az)-1):
        lo,hi=np.degrees(el[i]),np.degrees(el[i+1]);x0,x1=np.degrees(az[k]),np.degrees(az[k+1]);m=hole&(np.degrees(fe)>=lo-1)&(np.degrees(fe)<=hi+1)&(np.degrees(fa)>=x0-1)&(np.degrees(fa)<=x1+1)
        if m.any():a,b,c,d=vid(i,k),vid(i,k+1),vid(i+1,k+1),vid(i+1,k);Q+=[(a,b,c),(a,c,d)]
P=np.array(P);Q=np.array(Q);nn=np.cross(P[Q[:,1]]-P[Q[:,0]],P[Q[:,2]]-P[Q[:,0]]);flip=(nn*(P[Q[:,0]]-C)).sum(1)<0;Q[flip]=Q[flip][:,::-1]
print('patch',len(P),'points',len(Q),'triangles; radius mm',(np.linalg.norm(P-C,axis=1)*1000).min().round(),(np.linalg.norm(P-C,axis=1)*1000).max().round())
# the lids: a strip of skin 5 mm behind the slits between lid and brow
for sg in (-1,1):
    e2=np.radians([5.5,14]);a2=np.radians(np.array([4,16,29,41])*sg);b0_=len(P);L=[]
    for e in e2:
        for a in a2:d=dirs(a,e);L.append(C+d*(rb(d[None])[0]-.005))
    for k in range(3):
        for t in ((k,k+1,k+5),(k,k+5,k+4)):
            t=np.array(t);x=np.array(L)[t];n_=np.cross(x[1]-x[0],x[2]-x[0]);t=t if n_@(x[0]-C)>0 else t[::-1];Q=np.r_[Q,[t+b0_]]
    P=np.r_[P,np.array(L)]
nlid=16
# ---- 2 black pieces: the head's go to a clean 4 px block each; the rest are painted where they lie
own=Image.new('L',(S,S));dr=ImageDraw.Draw(own)
for t in U[F]*S:dr.polygon([tuple(p) for p in t],fill=1,outline=1)
own=np.asarray(own)>0;c=(U[F].mean(1)*S).astype(int).clip(0,S-1);tc=A[c[:,1],c[:,0]];black=tc.max(1)<13;hw=np.where(J==hd,W,0).sum(1)[F].mean(1)>.5
kd=cKDTree(cen[~black]);good=np.where(~black)[0];nt=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]);nt/=np.linalg.norm(nt,axis=1,keepdims=True)+1e-12
wid=G.weld(V);w2t={}
for f in range(len(F)):
    for v in wid[F[f]]:w2t.setdefault(v,[]).append(f)
def near(f):
    s=[g for v in wid[F[f]] for g in w2t[v] if not black[g]]          # triangles that touch it, the best agreeing direction first
    s=sorted(set(s),key=lambda g:-(nt[g]@nt[f])-.5*(sum(x in set(wid[F[f]]) for x in wid[F[g]])==2))[:3] or good[kd.query(cen[f],k=3)[1]]
    return np.median(tc[list(s)],0).round().astype(int)
X0,Y0=next((x,y) for y in range(4,976,4) for x in range(4,976,4) if not own[y-2:y+42,x-2:x+42].any());tk=own.copy();tk[Y0-2:Y0+42,X0-2:X0+42]=True;cells=[(x,y) for y in range(140,900,4) for x in range(4,880,4) if not tk[y-1:y+5,x-1:x+5].any()];print('swatch at',X0,Y0,'free 4 px blocks',len(cells))
newF=F.copy();ev=[];eu=[];cell=0;hb=np.where(black&hw)[0]
for f in hb:
    x,y=cells[cell];cell+=1;A[y:y+4,x:x+4]=near(f);b=n0+len(ev);ev+=list(F[f]);eu+=[((x+.8)/S,(y+.8)/S),((x+3.2)/S,(y+.8)/S),((x+.8)/S,(y+3.2)/S)];newF[f]=[b,b+1,b+2]
paint=0
for f in np.where(black&~hw)[0]:
    q=U[F[f]]*S;lo=np.floor(q.min(0)).astype(int)-1;hi=np.ceil(q.max(0)).astype(int)+1;m=Image.new('L',tuple(hi-lo+1));ImageDraw.Draw(m).polygon([tuple(p) for p in q-lo],fill=1,outline=1);m=ndimage.binary_dilation(np.asarray(m)>0)
    ys,xs=np.where(m);ys+=lo[1];xs+=lo[0];k=(ys>=0)&(xs>=0)&(ys<S)&(xs<S);ys,xs=ys[k],xs[k];k=A[ys,xs].max(1)<14;A[ys[k],xs[k]]=near(f);paint+=1
print('black pieces: head',len(hb),'moved, rest',paint,'painted')
# the patch's paint: above 30 degrees the hair at the roots, below it the skin beside it (the lids darker), over a 40 px swatch
fh=np.where((np.arange(len(F))<1626)&~black&(cen[:,1]>1.735)&(cen[:,2]>.04))[0];sk=fh[tc[fh].max(1)>60];kt=cKDTree(cen[sk]);daz=np.degrees(np.arctan2(P[:,0],P[:,2]));de=np.degrees(np.arcsin((P[:,1]-C[1])/np.linalg.norm(P-C,axis=1)))
pu=np.stack([X0+2+36*(daz+90)/180,Y0+2+36*(1-(de-10)/55)],1);yy,xx=np.mgrid[0:40,0:40];ga=np.radians((xx-2)/36*180-90);ge=np.radians(10+55*(1-(yy-2)/36));pos=C+dirs(ga,ge)*.103
A[Y0:Y0+40,X0:X0+40]=np.median(tc[sk[kt.query(pos.reshape(-1,3),k=min(24,len(sk)))[1]]],1).reshape(40,40,3).round()
hr=np.where((np.arange(len(F))>=17958)&(np.arange(len(F))<18384)&~black&(cen[:,2]>0)&(cen[:,1]>1.72))[0];hair=np.median(tc[hr],0);print('hair',hair,'skin',np.median(tc[sk],0))
upper=np.degrees(ge)>30;A[Y0:Y0+40,X0:X0+40][upper]=(hair*.8).round();skn=np.median(tc[sk],0)
x1,y1=next((x,y) for x,y in cells[200:] if not tk[y-1:y+13,x-1:x+13].any());A[y1:y1+12,x1:x1+12]=(skn*.62).round()
low=np.degrees(ge)<=30;A[Y0:Y0+40,X0:X0+40][low]=(A[Y0:Y0+40,X0:X0+40][low]*.84).round()
pu[-nlid:]=np.array([[x1+3+(k%4)*2,y1+3+(k%8//4)*5] for k in range(nlid)])
# ---- 4 the AO map (256 px) is black under head triangles whose piece is a texel or less, beside bright neighbours: a dark triangle on his cheek
# in the game (L464; shadow_view.mjs does not read AO, so the offline check missed it). Those texels get the neighbours' value, only ever lighter.
O=np.asarray(Image.open(SRC+'_ao.jpg').convert('RGB')).astype(int).copy();so=O.shape[0];qa=(U[F].mean(1)*so).astype(int).clip(0,so-1);av=O[qa[:,1],qa[:,0],0]
ht=np.where(hw)[0];aw={}
for f in ht:
    for x in wid[F[f]]:aw.setdefault(x,[]).append(f)
lit=0
for f in ht:
    nb=[g for x in wid[F[f]] for g in aw[x] if g!=f]
    if not nb:continue
    tgt=int(np.median(av[nb]))
    if av[f]>tgt-60:continue
    q=U[F[f]]*so;lo=np.floor(q.min(0)).astype(int)-1;hi=np.ceil(q.max(0)).astype(int)+1;m=Image.new('L',tuple(hi-lo+1));ImageDraw.Draw(m).polygon([tuple(p) for p in q-lo],fill=1,outline=1);m=ndimage.binary_dilation(np.asarray(m)>0)
    ys,xs=np.where(m);ys+=lo[1];xs+=lo[0];k=(ys>=0)&(xs>=0)&(ys<so)&(xs<so);ys,xs=ys[k],xs[k];k=O[ys,xs,0]<tgt;O[ys[k],xs[k]]=tgt;lit+=1
print('AO: head triangles lightened',lit)
# ---- 5 the whole body: a piece too small to carry painted detail (under 2 albedo px, under half an AO texel) whose value clashes with EVERY
# triangle it touches gets theirs (orange specks on his sleeve and trousers, dark AO blotches on his shirt). Buttons, seams and straps are
# bigger pieces, or agree with a neighbour, and stay as they are.
wb=G.weld(V,3e-4);b2t={}
for f in range(len(F)):
    for x in wb[F[f]]:b2t.setdefault(x,[]).append(f)
skip=np.zeros(len(F),bool);skip[hb]=True
def fixmap(I,s,tinypx,name,lighten=False):
    q=(U[F].mean(1)*s).astype(int).clip(0,s-1);v=I[q[:,1],q[:,0]].copy();e=U[F]*s
    ua=np.abs((e[:,1,0]-e[:,0,0])*(e[:,2,1]-e[:,0,1])-(e[:,1,1]-e[:,0,1])*(e[:,2,0]-e[:,0,0]))/2;tiny=(ua<tinypx)&~skip;n=0
    for f in np.where(tiny)[0]:
        nb=[g for x in wb[F[f]] for g in b2t[x] if g!=f and not tiny[g] and not black[g]]   # a black piece's old texels are not its colour (step 2)
        if len(nb)<2:continue
        d=np.abs(v[nb]-v[f]).max(1)
        if d.min()<=60:continue                                   # agrees with one neighbour: painted on purpose
        tgt=np.median(v[nb],0).round().astype(int)
        if tgt.max()<40:continue                                  # never paint a piece near black
        if lighten and tgt[0]<=v[f][0]:continue
        qq=e[f];lo=np.floor(qq.min(0)).astype(int)-1;hi=np.ceil(qq.max(0)).astype(int)+1;m=Image.new('L',tuple(hi-lo+1));ImageDraw.Draw(m).polygon([tuple(p) for p in qq-lo],fill=1,outline=1);m=ndimage.binary_dilation(np.asarray(m)>0)
        ys,xs=np.where(m);ys+=lo[1];xs+=lo[0];k=(ys>=0)&(xs>=0)&(ys<s)&(xs<s);ys,xs=ys[k],xs[k]
        k=np.abs(I[ys,xs]-v[f]).max(1)<=40;I[ys[k],xs[k]]=tgt;n+=1      # only the texels that carry the clash
    print(name,'tiny pieces that clash with every neighbour, repainted:',n)
fixmap(A,S,2,'albedo');fixmap(O,so,.5,'AO',lighten=True)
# ---- 6 his arms: skin triangles lying up to 6 mm over the sleeve, or 3 mm under it, fight it for the same pixels, so the game draws orange
# triangles and a dotted pattern on the sleeve. The sleeve is there in every such place, so those skin triangles go (head and hands stay).
csk=(tc[:,0]>110)&(tc[:,0]>tc[:,1]+15)&(tc[:,1]>tc[:,2]+10)
keyj=[i for i,k in enumerate(h.jnames) if any(x in k for x in ('Head','neck','Hand','hand','Index','Thumb','Middle','Ring','Pinky'))]
exj=(np.isin(J,keyj)&(W>.3)).any(1)[F].any(1);kc=cKDTree(cen);fight=np.zeros(len(F),bool)
for i in np.where(csk&~exj&~black&(cen[:,1]>1.2))[0]:                     # arms only: boots share skin's colour
    nb=np.array([g for g in kc.query_ball_point(cen[i],.04) if not csk[g]])
    if not len(nb):continue
    a=T[nb,0];e1=T[nb,1]-a;e2=T[nb,2]-a;p_=np.cross(nt[i],e2);det=(e1*p_).sum(1);ok=abs(det)>1e-12;inv=np.where(ok,1/np.where(ok,det,1),0);s_=cen[i]-a
    u=(s_*p_).sum(1)*inv;qq=np.cross(s_,e1);v=(qq@nt[i])*inv;t=(e2*qq).sum(1)*inv;on=ok&(u>=0)&(v>=0)&(u+v<=1)
    fight[i]=(on&(((t<-1e-6)&(t>-.006))|((t>1e-6)&(t<.003)))).any()   # sleeve up to 6 mm behind, or 3 mm over
print('skin triangles fighting the sleeve, removed:',fight.sum())
print('  by height',np.round(np.percentile(cen[fight][:,1],[0,50,100]),2) if fight.any() else '-')
# ---- 7 his sleeves: the bake left skin paint on the dark sleeve - small islands of skin-coloured triangles (6 or fewer, joined by edges)
# with sleeve all round, and skin texels inside sleeve triangles. Both take the sleeve's colour; a texel that a kept skin triangle also
# uses is left alone, so his bare upper arms and hands stay as they are.
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
qa=(U[F].mean(1)*S).astype(int).clip(0,S-1);ac=A[qa[:,1],qa[:,0]]
isk=lambda c:(c[...,0]>110)&(c[...,0]>c[...,1]+15)&(c[...,1]>c[...,2]+10)
armz=(cen[:,1]>1.2)&(np.abs(cen[:,0])>.2)&~exj&~fight;sk7=isk(ac)&armz;dk=armz&~isk(ac)&(ac.max(1)<120)
ed={}
for f in range(len(F)):
    for a_,b_ in ((0,1),(1,2),(2,0)):
        k_=tuple(sorted((wb[F[f][a_]],wb[F[f][b_]])));ed.setdefault(k_,[]).append(f)
pr=[(l[0],l[1]) for l in ed.values() if len(l)==2]
pa=np.array([x for x,y in pr]);pb=np.array([y for x,y in pr])
same=sk7[pa]&sk7[pb];g=coo_matrix((np.ones(same.sum()),(pa[same],pb[same])),shape=(len(F),len(F)))
nc,lab=connected_components(g,directed=False);sz=np.bincount(lab[sk7],minlength=nc)
nbd=np.zeros(nc);nbs=np.zeros(nc)
for x,y in pr:
    for u_,v_ in ((x,y),(y,x)):
        if sk7[u_] and not sk7[v_]:nbs[lab[u_]]+=1;nbd[lab[u_]]+=dk[v_]
isl=sk7&(sz[lab]<=6)&(nbd[lab]>=.75*np.maximum(nbs[lab],1))
def fp(f):
    e=U[F[f]]*S;lo=np.floor(e.min(0)).astype(int);hi=np.ceil(e.max(0)).astype(int)+1
    if (hi-lo).max()>200:return None
    m=Image.new('L',tuple(hi-lo+1));ImageDraw.Draw(m).polygon([tuple(p) for p in e-lo],fill=1,outline=1);ys,xs=np.where(np.asarray(m)>0);ys+=lo[1];xs+=lo[0];k_=(ys<S)&(xs<S)&(ys>=0)&(xs>=0);return ys[k_],xs[k_]
keep=np.zeros((S,S),bool)
for f in np.where(isk(ac)&~isl)[0]:
    r=fp(f)
    if r is not None:keep[r]=True
sleeve=np.median(ac[dk],0)
n7=0
for f in np.where(isl|dk)[0]:
    r=fp(f)
    if r is None:continue
    ys,xs=r;k_=isk(A[ys,xs])&~keep[ys,xs]
    if not k_.any():continue
    if isl[f]:
        nb=[g_ for x in wb[F[f]] for g_ in b2t[x] if dk[g_]];col=np.median(ac[nb],0) if nb else sleeve
    else:col=np.median(A[ys[~k_],xs[~k_]],0) if (~k_).sum()>2 else ac[f]
    A[ys[k_],xs[k_]]=col.round().astype(int);n7+=k_.sum()
print('sleeve: skin islands',isl.sum(),'triangles, skin texels repainted',n7)
# ---- write
ev=np.array(ev);pn=np.zeros((len(P),3));pn[:]=(P-C)/np.linalg.norm(P-C,axis=1,keepdims=True)
sV,sN=V[F[:1626]].reshape(-1,3),N[F[:1626]].reshape(-1,3);d,i=cKDTree(sV).query(P);pn=np.where((d<.004)[:,None],sN[i],pn);b0=n0+len(ev)
PJ=np.tile([hd,0,0,0],(len(P),1));PW=np.tile([1.,0,0,0],(len(P),1))
V2=np.r_[V,V[ev],P];N2=np.r_[N,N[ev],pn];U2=np.r_[U,np.array(eu),pu/S];J2=np.r_[J,J[ev],PJ];W2=np.r_[W,W[ev],PW];ar=np.linalg.norm(np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]),axis=1)/2*1e6;ar=np.where(fight,np.inf,ar);extra=max(0,len(F)-fight.sum()+len(Q)-25000);keep=(ar>=np.sort(ar)[extra])&~fight if extra else ~fight;print('triangles dropped',(~keep).sum(),'of which skin fighting the sleeve',int(fight.sum()));nk=keep[:1626].sum();F2=np.r_[newF[:1626][keep[:1626]],Q+b0,newF[1626:][keep[1626:]]]
j,b=G.load(SRC+'.glb');out=G.set_geometry(j,b,V2,N2,U2,J2,W2,F2)
# ---- 3 the soft shadow's mark: 1 on the face, fading out over 24 mm to the rest of him
skin=np.zeros(len(V2),bool);hs=np.where((np.arange(len(F2))<nk+len(Q)))[0];ctr=V2[F2[hs]].mean(1);hh=np.where(J2==hd,W2,0).sum(1);use=hs[(ctr[:,1]>1.60)&(hh[F2[hs]].min(1)>.5)];skin[np.unique(F2[use])]=True
key=G.weld(V2);ins=np.zeros(key.max()+1,bool);ins[key[skin]]=True;skin=ins[key]
al=np.clip((V2[:,1]-1.585)/.03,0,1)*np.clip((V2[:,2]+.055)/.03,0,1);al=al*al*(3-2*al);al=np.where(skin,al,0)
col=np.full((len(V2),4),255,np.uint8);col[:,3]=np.round(al*255);A_=j['meshes'][0]['primitives'][0]['attributes'];out=bytearray(out);out+=b'\0'*(-len(out)%4);j['bufferViews'].append(dict(buffer=0,byteOffset=len(out),byteLength=col.nbytes,byteStride=4,target=34962));out+=col.tobytes()
j['accessors'].append(dict(bufferView=len(j['bufferViews'])-1,byteOffset=0,componentType=5121,normalized=True,count=len(V2),type='VEC4'));A_['COLOR_0']=len(j['accessors'])-1;j['buffers'][0]['byteLength']=len(out)
G.save(OUT+'.glb',j,out);print('vertices',n0,'->',len(V2),'triangles',len(F),'->',len(F2),'| lifted points',(al>0).sum(),'full',(al>.99).sum())
Ia=Image.open(SRC+'_ao.jpg');Image.fromarray(O.astype(np.uint8)).save(OUT+'_ao.jpg',quality=95,subsampling=0,optimize=True,progressive='progressive' in Ia.info,comment=Ia.info.get('comment',b''))
Image.fromarray(A.astype(np.uint8)).save(OUT+'_albedo.jpg',quality=95,subsampling=0,optimize=True,progressive=True,comment=Image.open(SRC+'_albedo.jpg').info.get('comment',b''))   # the source is already phone size (its sb-tex-v1 mark stays): a second pass at 82 would smear his eyes
