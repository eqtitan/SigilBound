"""Ashmira's long hair (owner, 2027-01-01: gray roots, golden blonde tips, long), put on her finished models in place of the shoulder-length hair.
  python hair_long.py SRC.glb[.gz] OUT.glb [--battle] [--no-cape]     model: OUT is plain floats, run quantize-glb.mjs on it (build_ashmira_hair.sh)
  python hair_long.py --paint ALBEDO.jpg QUALITY                     colour sheet, in place
Locks start at the parting, go over the skull and fall: the front ones over the shoulder onto her chest, the rest behind her, outside the cloak.
--no-cape leaves her cloak out (the clasps and chain stay, as a necklace) and lets the hair fall on her bare back; the cape's own joints (sb_20..24) go too. Needs numpy, scipy, pillow; about 20 seconds; no Blender.
Running it again on its own result gives the same hair (it drops every triangle on the hair sheet first). Six chains sb_40..45 of five joints."""
import sys,gzip,json,struct,numpy as np
from scipy.spatial import cKDTree;from scipy.interpolate import CubicSpline;from scipy.ndimage import gaussian_filter,gaussian_filter1d,distance_transform_edt;from scipy.spatial.transform import Rotation as Ro
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x,float)-a)/(b-a),0,1))
bump=lambda x,c,w:np.exp(-((np.asarray(x,float)-c)/w)**2)
U0,U1,V0_,V1_=.4512,.7300,.0026,.3018                       # the hair sheet inside her texture (u along the strips, v from root to tip)

def paint(path,q):
    from PIL import Image
    im=Image.open(path).convert('RGB');W,H=im.size;a=np.asarray(im,'f4').copy();x0,x1,y0,y1=int(.4492*W),int(.7308*W),0,int(.3045*H)
    v,u=np.meshgrid((np.arange(y0,y1)+.5)/H,(np.arange(x0,x1)+.5)/W,indexing='ij');u=np.clip((u-U0)/(U1-U0),0,1);v=np.clip((v-V0_)/(V1_-V0_),0,1);K=(x1-x0)/1500
    def nz(sy,sx,seed):
        n=gaussian_filter(np.random.default_rng(seed).standard_normal(u.shape),(sy,sx),mode='wrap');return n/n.std()
    n=nz(150*K,.8*K+.2,1)*.55+nz(220*K,2.6*K,2)*.60+nz(260*K,8*K,3)*.45;st=(u*8)%1;edge=np.minimum(st,1-st);k=np.floor(u*8).astype(int).clip(0,7)
    t=np.clip(.52+.13*n+np.array([-.30,-.14,-.06,.0,.05,.10,.14,.19])[k]-.10*sm(.03,0,v)-.20*sm(.14,0,edge),0,1)
    pal=lambda R:np.stack([np.interp(t,[0,.3,.52,.78,1],np.array(R,float)[:,c]) for c in range(3)],-1)
    gray=pal([[22,21,22],[52,50,51],[90,87,87],[130,127,126],[178,175,173]]);gold=pal([[74,42,14],[132,82,28],[188,128,48],[217,164,78],[241,206,128]])   # deeper than they should look: the game lights pale hair up
    m=sm(.24,.78,v+.05*n+np.array([.02,-.03,.03,-.02,.04,-.04,.02,0])[k])[...,None]      # the melt is ragged, lock by lock
    a[y0:y1,x0:x1]=gray*(1-m)+gold*m;Image.fromarray(np.clip(a,0,255).round().astype('u1')).save(path,quality=q,subsampling=0,comment=b'sb-tex-v1');print('painted',path)
if sys.argv[1]=='--paint':paint(sys.argv[2],int(sys.argv[3]));raise SystemExit

SRC,OUT=sys.argv[1:3];BT='--battle' in sys.argv;BARE='--no-cape' in sys.argv;rng=np.random.default_rng(12)
CT={5126:'<f4',5125:'<u4',5123:'<u2',5122:'<i2',5121:'u1'};NC=dict(SCALAR=1,VEC2=2,VEC3=3,VEC4=4,MAT4=16)
d=(gzip.open if SRC.endswith('gz') else open)(SRC,'rb').read();n_=struct.unpack('<I',d[12:16])[0];js=json.loads(d[20:20+n_]);raw=np.frombuffer(d,'u1',offset=28+n_)
def rd(i):
    a=js['accessors'][i];v=js['bufferViews'][a['bufferView']];t=np.dtype(CT[a['componentType']]);w=t.itemsize*NC[a['type']];s=v.get('byteStride') or w;o=v.get('byteOffset',0)+a.get('byteOffset',0);r=raw[(o+np.arange(a['count'])[:,None]*s+np.arange(w))].copy().view(t)
    return np.maximum(r.astype('f8')/np.iinfo(t).max,-1) if a.get('normalized') else r
pr=js['meshes'][0]['primitives'][0];A_=pr['attributes'];V,N,U,J,W,C_=[rd(A_[k]) for k in('POSITION','NORMAL','TEXCOORD_0','JOINTS_0','WEIGHTS_0','COLOR_0')];F=rd(pr['indices']).reshape(-1,3).astype(int);M=[rd(t['POSITION']) for t in pr['targets']]
V=V.astype(float);J=J.astype(int);nodes=js['nodes'];sk=js['skins'][0];jl=list(sk['joints']);IB=rd(sk['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1).astype(float);jn=[nodes[k]['name'] for k in jl]
bind=lambda n:np.linalg.inv(IB[jn.index(n)]);HB=bind('Head');y0=HB[1,3];iH=jn.index('Head')
box=lambda u0,v0,u1,v1:((U[F]>=[u0,v0])&(U[F]<=[u1,v1])).all((1,2))
hairF=box(.449,-.01,.7309,.3045);cloak=box(.4490,.3062,.6760,.4470)|box(.816,.002,.986,.2535);gone=hairF.copy()
if BARE:
    gone|=cloak|(box(.2315,.7080,.2417,.7582)&(np.abs(V[F][:,:,0])>.235).all(1))      # and the cord that hemmed her gloves, round each upper arm (the cloak hid it)
old=int(hairF.sum());F=F[~gone];keep=np.unique(F)

# what the hair lies on: front and back of her (and the cloak) as height maps
horn=(U[:,0]>.734)&(U[:,0]<.814)&(U[:,1]<.377);ob=keep[(np.abs(V[keep,0])<.24)&(V[keep,1]>.95)&(V[keep,1]<1.60)&~horn[keep]&(np.abs(V[keep,2])<.3)];GX=np.linspace(-.2,.2,81);GY=np.linspace(1.0,1.60,61)
tri=V[F[np.isin(F,ob).all(1)]];bc=np.array([[a,b,1-a-b] for a in np.linspace(0,1,7) for b in np.linspace(0,1,7) if a+b<=1.001]);pts=np.einsum('kc,tcd->tkd',bc,tri).reshape(-1,3)
def hmap(s):
    g=np.full((61,81),-9.);ix=np.round((pts[:,0]+.2)/.005).astype(int);iy=np.round((pts[:,1]-1.0)/.01).astype(int);k=(ix>=0)&(ix<81)&(iy>=0)&(iy<61);np.maximum.at(g,(iy[k],ix[k]),s*pts[k,2])
    b=g<-5;i=distance_transform_edt(b,return_indices=True)[1];g=g[i[0],i[1]];g=np.maximum(g,g[:,::-1])
    for r in range(59,-1,-1):g[r]=np.maximum(g[r],g[r+1]-(.0012 if s<0 else .0022))         # it hangs on from what it passed, it does not follow every hollow
    return np.maximum(gaussian_filter(g,(2.5,3)),g-.002)
Fm,Bm=hmap(1),hmap(-1)
def look(m,x,y):
    from scipy.ndimage import map_coordinates
    x,y=np.broadcast_arrays(x,y);return map_coordinates(m,[np.clip((y-1.0)/.01,0,60),np.clip((x+.2)/.005,0,80)],order=1)
ou=ob[((V[ob]-[0,0,-.04])*[1,0,1]*N[ob]).sum(1)>.0];ou2=ou;ou=ou[V[ou,1]>1.40];SK=cKDTree(V[ou]);SN=N[ou]/(np.linalg.norm(N[ou],axis=1,keepdims=True)+1e-9)
def clear(C,off):
    """out of the shoulders and the collar"""
    for _ in range(3):
        q,i=SK.query(C);g=((C-V[ou][i])*SN[i]).sum(1);p=np.where((q<.05)&(g<off),off-g,0);p=gaussian_filter1d(p,1.0);C=C+SN[i]*p[:,None]
    return C
hm=keep[(J[keep,W[keep].argmax(1)]==iH)&~horn[keep]&(np.abs(V[keep,0])<.0795)];cH=np.array([0,y0+.125,-.012]);_d=V[hm]-cH;_r=np.linalg.norm(_d,axis=1);_t=cKDTree(_d/_r[:,None])
def skull(D):q,i=_t.query(D,k=10);w=1/(q+.03)**2;return (w*_r[i]).sum(-1)/w.sum(-1)
def D_(az,pol):az,pol=np.radians(az),np.radians(pol);return np.stack(np.broadcast_arrays(np.sin(pol)*np.sin(az),np.cos(pol),np.sin(pol)*np.cos(az)),-1)
def hang(az,y,l):
    h=y-y0;w=np.interp(h,[-.10,-.06,-.02,.03,.08,.13],[.112,.124,.126,.118,.104,.094]);f=np.interp(h,[-.10,0,.06,.13],[.070,.066,.074,.082]);r=np.interp(h,[-.10,-.04,.02,.09,.14],[.130,.140,.138,.128,.112]);a=np.radians(az);z=np.cos(a)
    return np.stack([np.sin(a)*(w+l),y*np.ones_like(a),cH[2]+z*np.where(z>0,f,r)+z*l],-1)
SPLIT=64.;FOLLOW=.84
def drape(sd,az,y,l):
    """below her jaw: in front of the shoulder (az < SPLIT) or behind it"""
    if az<SPLIT:x=sd*(.058+.072*(az-41)/(SPLIT-41)-.012*sm(1.50,1.25,y));z=look(Fm,x,y)+.012+l*1.3
    else:x=sd*.150*((180-az)/(180-SPLIT))**.9*(1-.16*sm(1.45,1.15,y));z=-(look(Bm,x,y)+.012+l*1.3)
    return np.stack(np.broadcast_arrays(x,y,z),-1)
def path(pz,sd,az,yend,lift,rib=False,n=26):
    fi=np.radians(np.interp(pz,[0,1],[47,-52]));D0=np.array([(.0008 if rib else .003)*sd,np.cos(fi),np.sin(fi)]);D0/=np.linalg.norm(D0);D1=D_(np.array(sd*az),np.array(86.));om=np.arccos(np.clip(D0@D1,-1,1));K=np.linspace(0,1,13)[:,None];D=(np.sin((1-K)*om)*D0+np.sin(K*om)*D1)/np.sin(om);kk=K[:,0]
    A=cH+D*(skull(D)+.0052+.019*np.sin(np.pi*np.clip(kk*.60+.16,0,1))*sm(-.11,.13,kk)+lift*sm(0,.25,kk))[:,None];y1=A[-1,1];y=np.linspace(y1,yend,n)[1:]
    a_=np.full(n-1,sd*az);H=hang(a_,y,lift)+(A[-1]-hang(np.array(float(sd*az)),np.array(y1),lift))*(1-sm(0,.10,y1-y))[:,None];k=sm(y0-.005,y0-(.085 if az<SPLIT else .125),y)[:,None];H=H*(1-k)+drape(sd,az,y,lift)*k
    H[2:]=clear(H[2:],.006+lift*.8);H[1:]=np.r_[H[1:2],gaussian_filter1d(H[1:],.9,axis=0,mode='nearest')[1:]]
    return np.r_[A,H]
def grid(P,Uv):
    n,m=P.shape[:2];i=np.arange(n*m).reshape(n,m);a,b,c,e=[q.ravel() for q in(i[:-1,:-1],i[:-1,1:],i[1:,1:],i[1:,:-1])];return P.reshape(-1,3),np.r_[np.c_[a,b,c],np.c_[a,c,e]],Uv.reshape(-1,2)
def normals(V,F):
    inv=np.unique(V.round(6),axis=0,return_inverse=True)[1].ravel();n=np.zeros((inv.max()+1,3));c=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])
    for k in range(3):np.add.at(n,inv[F[:,k]],c)
    n=n[inv];l=np.linalg.norm(n,axis=1,keepdims=True);return np.where(l>1e-14,n/np.maximum(l,1e-20),[0,1.,0])
hV,hF,hU,hN,hA=[],[],[],[],[];cnt=[0,0]
def put(v,f,u,n,az):hV.append(v);hF.append(f+cnt[0]);hU.append(u);hN.append(n);hA.append(np.full(len(v),az));cnt[0]+=len(v);cnt[1]+=1
LREF=.20+.56;WL=.172;WS,WO=.0215,.0150     # clear waves (owner, 2027-01-01: "hair is wavy"): one every 17 cm, this far sideways and outwards; neighbours stay nearly in step, or they blur into frizz
def lock(pz,sd,az,yend,w,lift,seg=40,th=.34,wave=1.,strip=None,phase=0.,fine=False,rib=False):
    if BT:seg=max(12,int(seg*.58))
    C=path(pz,sd,az,yend,lift,rib);L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C,axis=0),axis=1))];g=np.linspace(0,L[-1],seg);C=np.stack([CubicSpline(L,C[:,c])(g) for c in range(3)],1);t=g/L[-1];y=C[:,1];low=sm(y0-.02,y0-.13,y)
    o=C-cH;o[:,1]*=.25+.75*sm(.34,.06,g/.5);o/=np.linalg.norm(o,axis=1,keepdims=True);face=np.array([.45*sd*np.clip(abs(C[:,0])/.13,0,1).mean(),0,1. if az<SPLIT else -1.]);o=o*(1-low)[:,None]+face*low[:,None];o/=np.linalg.norm(o,axis=1,keepdims=True);sdv=np.cross([0,1.,0],o);sdv/=np.linalg.norm(sdv,axis=1,keepdims=True)+1e-9
    amp=sm(.10,.27,g)*wave*(1+.30*sm(.35,.70,g));ang=(g+.012*np.sin(g*11+phase*3))/(.215 if BT else WL)*2*np.pi+phase;C=C+sdv*(np.sin(ang)*amp*WS)[:,None]+o*((np.cos(ang)*.6+.6)*amp*WO)[:,None]
    T=np.gradient(C,axis=0);T/=np.linalg.norm(T,axis=1,keepdims=True);Nn=o-T*(o*T).sum(1,keepdims=True)+np.array([0,.35,0])*sm(.14,0,g)[:,None];Nn-=T*(Nn*T).sum(1,keepdims=True);Nn/=np.linalg.norm(Nn,axis=1,keepdims=True);tw=.30*np.sin(g*9+phase)*sm(.18,.45,g);B=np.cross(T,Nn);Nt=Nn*np.cos(tw)[:,None]+B*np.sin(tw)[:,None];B=np.cross(T,Nt)
    ww=w*np.interp(t,[0,.06,.25,.66,.86,1],[.62,.85,1.05,1.0,.66,.04]);a=np.radians([-90,90] if rib else [-90,-28,28,90] if BT else [-90,0,90,180,270] if fine else [-90,-58,-28,0,28,58,90,180,270]);m=len(a);cx,cy=np.sin(a),np.cos(a);cy=np.where(cy<0,cy*.45,cy);P=C[:,None]+(ww[:,None]*cx)[...,None]*B[:,None]+(ww[:,None]*th*cy)[...,None]*Nt[:,None]
    st=rng.integers(2,5) if strip is None else strip;ua=np.array([.0,.05])+rng.uniform(.08,.86) if rib else np.linspace(.04,.96,4) if BT else np.interp(np.arange(m),[0,m-3,m-2,m-1],[.30,.70,.5,.30] if fine else [.03,.97,.5,.03])
    vv=np.clip(.25*t+.75*g/LREF,0,1);v,f,u=grid(P,np.stack(np.broadcast_arrays((st+ua[None])/8,vv[:,None]),-1));n=normals(v,f);vol=np.repeat(o,m,0)
    if rib or BT:
        nw=np.repeat(Nt,m,0)
        if(nw*n).sum()<0:f=f[:,::-1]
        n=nw+np.repeat(B,m,0)*np.tile([-.55,.55] if rib else np.sin(a)*.8,len(C))[:,None]
    elif((v-np.repeat(C,m,0))*n).sum()<0:f=f[:,::-1];n=-n
    n=np.where((n*vol).sum(1,keepdims=True)<-.15,n*.7-vol*.45,n*.62+vol*.38)
    if az<SPLIT+10 and not rib:kf=(sm(.80,.30,(n*vol).sum(1))*sm(.08,.2,np.repeat(g,m))*sm(SPLIT+10,SPLIT,az))[:,None];n=n*(1-kf)+np.array([sd*.12,.12,1.])*kf
    put(v,f,u,n/np.linalg.norm(n,axis=1,keepdims=True),sd*az)
def cap():
    for sd in(1,-1):
        n,m=(8,14) if BT else (12,22);az=np.linspace(0,180,m);hl=np.interp(az,HLA,HLP);K=np.linspace(0,1,n)[:,None];D=D_(np.broadcast_to(az*sd,(n,m)),2+(hl[None]-2)*K);P=cH+D*(skull(D)+.0050-.0062*sm(.80,1,K))[...,None];v,f,u=grid(P,np.stack([np.broadcast_to((az/180*6%1)*.115+.63,(n,m)),np.broadcast_to(.06+.14*K,(n,m))],-1));nr=normals(v,f)
        if((v-cH)*nr).sum()<0:f=f[:,::-1];nr=-nr
        put(v,f,u,nr,0)
HLA=[0,14,30,48,62,80,110,180];HLP=[50,53,60,72,88,112,126,128]
def baby():
    """short fine hairs along the hairline, combed back into the sweep"""
    for sd in(1,-1):
        for az in rng.uniform(1,86,170):
            p0=np.interp(az,HLA,HLP)+rng.uniform(-1.5,4.5)*sm(0,10,az+4);k=np.linspace(0,1,7);D=D_(sd*(az+rng.uniform(2,9)*k),p0-rng.uniform(7,17)*k);C=cH+D*(skull(D)+.0004+rng.uniform(.0030,.0060)*np.sin(np.pi*np.minimum(k*.75,1))+.002*k)[:,None];w=rng.uniform(.00016,.00030)*(1-.85*np.abs(2*k-1)**3)
            T=np.gradient(C,axis=0);T/=np.linalg.norm(T,axis=1,keepdims=True);X=np.cross(T,D);X/=np.linalg.norm(X,axis=1,keepdims=True);a=np.radians([0,120,240,360]);P=C[:,None]+w[:,None,None]*(np.cos(a)[None,:,None]*D[:,None]+np.sin(a)[None,:,None]*X[:,None]);v,f,u=grid(P,np.stack(np.broadcast_arrays((int(rng.integers(1,5))+.5)/8,(k*.15)[:,None]*np.ones(4)),-1));n=normals(v,f);o=np.repeat(D,4,0)
            if((v-np.repeat(C,4,0))*n).sum()<0:f=f[:,::-1];n=-n
            put(v,f,u,n*.5+o*.5,0)
END=lambda az:y0-(.335+.03*(az-41)/23 if az<SPLIT else np.interp(az,[SPLIT,90,130,180],[.37,.415,.45,.47]))
ph=lambda az,sd:az*.030+1.2*np.sin(az*.045+sd)+.9*sd
PZ=lambda az:np.interp(az,[43,178],[0.0,.97])
cap()
for sd in(1,-1):
    for az in np.r_[np.linspace(46,60,1 if BT else 3),np.linspace(68,178,6 if BT else 14)]:lock(PZ(az),sd,az,END(az)+.05+rng.uniform(-.01,.01),.030 if BT else .0235,-.004,seg=26,th=.25 if BT else .34,wave=.7,strip=2 if az<110 else 1,phase=ph(az,sd)+.12)
    for i,az in enumerate(np.r_[np.linspace(44,62,4 if BT else 9),np.linspace(66.5,178,13 if BT else 24)]):lock(PZ(az),sd,az,END(az)+rng.uniform(-.02,.02),rng.uniform(.0205,.0240) if BT else rng.uniform(.0085,.0118),.003+.0050*(i%2)+rng.uniform(0,.0015),seg=40,th=.42,phase=ph(az,sd)+rng.uniform(-.22,.22),wave=1.15,strip=[3,5,4][i%3])
    for az in np.r_[np.linspace(44,62,3 if BT else 8),np.linspace(67,177,5 if BT else 21)]:lock(PZ(az),sd,az,END(az)+rng.uniform(-.035,.045),rng.uniform(.0070,.0100) if BT else rng.uniform(.0030,.0056),.0085+rng.uniform(0,.004),seg=36,th=.55,phase=ph(az,sd)+rng.uniform(-.28,.28),wave=1.3,strip=int(rng.integers(3,7)),fine=True)
    if not BT:
        for az in np.r_[rng.uniform(43,SPLIT-.5,210),rng.uniform(SPLIT+1,178.5,430)]:lay=rng.random();lock(np.clip(PZ(az)+rng.uniform(-.025,.025),0,1),sd,az,END(az)+rng.uniform(-.045,.055)*(1 if lay>.35 else .5),rng.uniform(.0005,.0011),.0085+.0062*lay,seg=28,phase=ph(az,sd)+rng.normal(0,.24),wave=rng.uniform(1.0,1.4),strip=int(rng.integers(2,8)),rib=True)
        for az in rng.uniform(44,178,40):lock(np.clip(PZ(az)+rng.uniform(-.06,.06),0,1),sd,az,END(az)+rng.uniform(.0,.16),.00045,.0150+rng.uniform(0,.006),seg=30,phase=rng.uniform(0,6),wave=rng.uniform(1.2,1.9),strip=int(rng.integers(3,8)),rib=True)
    for az,ye,w_ in((43,.000,.010),(46,-.060,.011)):       # the two locks that frame her face, shorter
        lock(.0,sd,az,y0+ye,w_*(1.2 if BT else .72),.007,seg=26,th=.4,phase=ph(az,sd)+.15,wave=.9,strip=4)
        if not BT:
            for q in range(40):lock(rng.uniform(0,.03),sd,az+rng.uniform(-2.5,3.2),y0+ye-rng.uniform(-.014,.030),rng.uniform(.0005,.0010),.0085+rng.uniform(0,.004),seg=24,phase=ph(az,sd)+.15+rng.uniform(-.3,.3),wave=1.1,strip=int(rng.integers(3,8)),rib=True)
if not BT:baby()
HV,HF,HU,HN,HZ=map(np.concatenate,(hV,hF,hU,hN,hA));HU=HU*[U1-U0,V1_-V0_]+[U0,V0_];HN=HN/np.linalg.norm(HN,axis=1,keepdims=True);assert np.isfinite(HV).all() and np.isfinite(HN).all();print('locks',cnt[1],'hair triangles',old,'->',len(HF))

# six chains of five joints: front, side and back on each side
CA=[52,92,150,-52,-92,-150];yj=lambda az:np.linspace(y0+.030,END(abs(az))+.01,5) if abs(az)<SPLIT else np.r_[y0+.030,np.linspace(y0-.055,END(abs(az))+.01,4)]
idx={nodes[k]['name']:k for k in range(len(nodes))};IBn={jn[k]:IB[k] for k in range(len(jn))}
for c,az in enumerate(CA):
    Pc=path(PZ(abs(az)),np.sign(az),abs(az),END(abs(az)),.004);Y=yj(az);o_=np.argsort(Pc[13:,1]);q=np.stack([np.interp(Y,Pc[13:,1][o_],Pc[13:,k][o_]) for k in range(3)],1);Wp=HB;par=idx['Head']
    for j in range(5):
        y=q[j+1]-q[j] if j<4 else q[4]-q[3];y=y/np.linalg.norm(y);x=np.array([1.,0,0]);x-=y*(x@y);x/=np.linalg.norm(x);w=np.eye(4);w[:3,:3]=np.stack([x,y,np.cross(x,y)],1);w[:3,3]=q[j];L=np.linalg.inv(Wp)@w;nm=f'sb_{40+c}_{j}';nd=dict(name=nm,translation=L[:3,3].tolist(),rotation=Ro.from_matrix(L[:3,:3]).as_quat().tolist())
        if nm in idx:k=nodes[idx[nm]].get('children');nodes[idx[nm]]=dict(nd,**({'children':k} if k else {}))
        else:nodes.append(nd);idx[nm]=len(nodes)-1;nodes[par].setdefault('children',[]).append(idx[nm]);jl.append(idx[nm]);jn.append(nm)
        IBn[nm]=np.linalg.inv(w);par=idx[nm];Wp=w
IB=np.stack([IBn[n] for n in jn])
X=np.zeros((len(HV),len(jn)));a=np.abs(HZ);sgn=np.where(HZ<0,3,0);ft=a<SPLIT;k=sm(92,150,a);r=np.arange(len(HV))
for c,wc in((np.zeros(len(a),int),np.where(ft,1.,0)),(np.ones(len(a),int),np.where(ft,0,1-k)),(np.full(len(a),2),np.where(ft,0,k))):
    Y=np.stack([yj(CA[q])[::-1] for q in range(3)]);cf=np.array([0.]*len(a))
    for q in range(3):
        m=c==q;cf[m]=np.interp(HV[m,1],Y[q],[4,3,2,1,0])
    g=np.clip(cf-.5,0,3);j0=np.minimum(g.astype(int),2);g=g-j0;g=g*g*(3-2*g)
    for j,wj in((j0,1-g),(j0+1,g)):X[r,np.array([[jn.index(f'sb_{40+x}_{z}') for z in range(5)] for x in range(6)])[c+sgn,j]]+=wc*wj
t=(sm(y0+.045,y0-.02,HV[:,1])*(HZ!=0))[:,None];X*=t;X[:,iH]+=1-t[:,0];
# below her jaw the hair mostly goes with what it lies on (the skin weights of the cloak or body under it), and the chains add the swing: hung from
# the head alone it sank into the cloak and her chest as soon as she moved her arms (first game pictures, 2027-01-01). In front only the trunk counts, an arm must not lift it
ou2=ou2[~((U[ou2,0]>.816)&(U[ou2,1]<.2535))]      # the long cape swings on its own chains: the tips follow the shoulder cape's hem instead
B_=np.zeros((len(ou2),len(jn)));np.add.at(B_,(np.arange(len(ou2))[:,None],J[ou2]),W[ou2]);arm=[i for i,n in enumerate(jn) if n.startswith(('upperarm','lowerarm','hand','clavicle'))];neck=[i for i,n in enumerate(jn) if n.startswith(('neck','Head'))];FQ=B_.copy();FQ[:,arm]=0
fix=FQ.sum(1)<.05;FQ[fix,jn.index('spine_03')]=1;FQ/=FQ.sum(1,keepdims=True);q_,i_=cKDTree(V[ou2]).query(HV,k=24);w_=1/(q_+.012)**2;w_/=w_.sum(1,keepdims=True);SW=np.where(ft[:,None],np.einsum('vk,vkj->vj',w_,FQ[i_]),np.einsum('vk,vkj->vj',w_,B_[i_]))
SW[:,jn.index('spine_03')]+=SW[:,neck].sum(1);SW[:,neck]=0;SW/=SW.sum(1,keepdims=True);fo=(FOLLOW*sm(y0-.035,y0-.135,HV[:,1])*(HZ!=0))[:,None];X=X*(1-fo)+SW*fo
HJ=np.argsort(-X,axis=1)[:,:4];HW=np.take_along_axis(X,HJ,1);HW/=HW.sum(1,keepdims=True);HJ=np.where(HW>0,HJ,0)

re=np.full(len(V),-1);re[keep]=np.arange(len(keep));hc=C_[np.unique(rd(pr['indices']).reshape(-1,3)[hairF][:3000])].mean(0);z=np.zeros((len(HV),3))
V=np.r_[V[keep],HV];N=np.r_[N[keep],HN];N/=np.linalg.norm(N,axis=1,keepdims=True);U=np.r_[U[keep],HU];J=np.r_[J[keep],HJ];W=np.r_[W[keep],HW];C_=np.r_[C_[keep],np.tile(hc,(len(HV),1))];M=[np.r_[m[keep],z] for m in M];F=np.r_[re[F],HF+len(keep)]
e=V[F];F=F[np.linalg.norm(np.cross(e[:,1]-e[:,0],e[:,2]-e[:,0]),axis=1)>1e-12]
if BARE:                                                      # no cloth left on the cape's chains: take them out of the skin and the bone tree, or the game simulates nothing for nothing
    cut={i for i,n in enumerate(jn) if n.startswith('sb_2')};left=[i for i in range(len(jn)) if i not in cut];assert not (np.isin(J,list(cut))&(W>0)).any()
    mp=np.zeros(len(jn),int);mp[left]=np.arange(len(left));J=np.where(W>0,mp[J],0);off={jl[i] for i in cut}
    for n in nodes:
        if 'children' in n:
            n['children']=[c for c in n['children'] if c not in off]
            if not n['children']:del n['children']
    jl=[jl[i] for i in left];jn=[jn[i] for i in left];IB=IB[left];old_=sorted(set(range(len(nodes)))-off);nm={o:k for k,o in enumerate(old_)};js['nodes']=nodes=[nodes[o] for o in old_];jl=[nm[j] for j in jl]
    for n in nodes:
        if 'children' in n:n['children']=[nm[c] for c in n['children']]
    for s_ in js['scenes']:s_['nodes']=[nm[c] for c in s_['nodes']]
    if 'skeleton' in sk:sk['skeleton']=nm[sk['skeleton']]
bn=bytearray();vw=[];ac=[]
def acc(A,ty,ct,tg=None):
    while len(bn)%4:bn.append(0)
    A=np.ascontiguousarray(A.astype(CT[ct]));vw.append(dict(buffer=0,byteOffset=len(bn),byteLength=A.nbytes,**({'target':tg} if tg else {})));bn.extend(A.tobytes());q=dict(bufferView=len(vw)-1,componentType=ct,count=len(A),type=ty)
    if ty=='VEC3':q['min'],q['max']=A.min(0).tolist(),A.max(0).tolist()
    ac.append(q);return len(ac)-1
pr['attributes']=dict(POSITION=acc(V,'VEC3',5126,34962),NORMAL=acc(N,'VEC3',5126,34962),TEXCOORD_0=acc(U,'VEC2',5126,34962),JOINTS_0=acc(J,'VEC4',5121,34962),WEIGHTS_0=acc(W,'VEC4',5126,34962),COLOR_0=acc(C_,'VEC4',5126,34962));pr['indices']=acc(F.reshape(-1,1),'SCALAR',5125,34963);pr['targets']=[dict(POSITION=acc(m,'VEC3',5126)) for m in M]
sk['joints']=jl;sk['inverseBindMatrices']=acc(IB.transpose(0,2,1).reshape(-1,16),'MAT4',5126);js.update(accessors=ac,bufferViews=vw,buffers=[dict(byteLength=len(bn))])
s=json.dumps(js).encode();s+=b' '*(-len(s)%4);bn+=b'\0'*(-len(bn)%4);open(OUT,'wb').write(struct.pack('<4sII',b'glTF',2,28+len(s)+len(bn))+struct.pack('<I4s',len(s),b'JSON')+s+struct.pack('<I4s',len(bn),b'BIN\0')+bn);print(OUT,'verts',len(V),'tris',len(F),'joints',len(jl))
