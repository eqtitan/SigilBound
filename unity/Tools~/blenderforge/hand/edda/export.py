"""The painted sheet and the light model -> SB_Hero_edda_HD.glb + _albedo/_normal/_mat.png.   python export.py OUT_DIR
The fine sculpt's surface directions become a normal map against the light model as the game builds it (tangents from the texture's own directions)."""
from lib import *
import pickle,json
from PIL import Image
from scipy.ndimage import gaussian_filter
import bake as bk
import skel
OUT=sys.argv[1];os.makedirs(OUT,exist_ok=True);NAME=OUT+'/SB_Hero_edda_HD'
from scipy.spatial import cKDTree
WOOL=.80                                                             # battle light lifts dark cloth: her oxblood starts a little darker
nz=lambda a:a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-9)
srgb=lambda a:np.where(a<=.0031308,a*12.92,1.055*np.clip(a,1e-6,None)**(1/2.4)-.055)
R,items,at,S=pickle.load(open(W+'/atlas.pkl','rb'));b,P,m,J4,na,FA,FH,kept=pickle.load(open(W+'/shell.pkl','rb'));z=np.load(W+'/baked.npz');cov=z['cov'];C=srgb(z['col'].astype('f4'));no=z['nor'].astype('f4')*2-1;no=np.stack([no[...,0],no[...,2],-no[...,1]],-1);ro=z['rough'][...,0].astype('f4');me=z['metal'][...,0].astype('f4');z=None
J4=np.array(J4);J4[1:4,2]=np.minimum(J4[1:4,2],[-.158,-.156,-.160])   # the braid's joints sit clear of the chest collider (PHYSICS.md): a pivot 1-3 cm off doesn't change her at rest
V,N=m['V'],nz(m['N']);own_v=np.repeat(np.arange(len(P)),[len(p['V']) for p in P]);UV=np.zeros((len(V),2))
for i,p in enumerate(P):
    q=own_v==i;r=R[p['key']];u=m['uv'][q]
    if 'crop' in r: lo,hi=r['crop'];u=(u-lo)/(hi-lo)
    if r.get('sw'): u=u.clip(0,1)
    UV[q]=bk.place(u,p['key'],items,at,S)
F=np.concatenate([FA,FH]);Fo=own_v[F[:,0]];TN=np.zeros((S,S,3),'f4');TN[...,2]=1;done=np.zeros((S,S),bool)
def tangent(f,box):
    """directions of the sheet on the surface at each texel of the box, and the sculpt's direction there in those terms"""
    x0,y0,x1,y1=box;w,h=x1-x0,y1-y0;t,bc,_=uvras((UV*S-[x0,y0]),f,w,h,6);k=t>=0;n=nz(interp(N,f,t,bc));a=V[f];e1,e2=a[:,1]-a[:,0],a[:,2]-a[:,0];d1,d2=UV[f[:,1]]-UV[f[:,0]],UV[f[:,2]]-UV[f[:,0]];det=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0];det=np.where(np.abs(det)<1e-14,1e-14,det);Tu=(e1*d2[:,1:]-e2*d1[:,1:])/det[:,None];Tv=(e2*d1[:,:1]-e1*d2[:,:1])/det[:,None]
    T_=Tu[t];B_=-Tv[t];T_=nz(T_-n*(T_*n).sum(-1,keepdims=True));B_=nz(B_-n*(B_*n).sum(-1,keepdims=True));o=no[y0:y1,x0:x1];q=np.stack([(o*T_).sum(-1),(o*B_).sum(-1),(o*n).sum(-1)],-1);return q,k&cov[y0:y1,x0:x1]
rep=[]
for key in R:                                                        # the mace was sculpted upright and lies in the fist (low.py)
    if key[:2]=='m_': x,y=at[key];w,h=items[key];no[y:y+h,x:x+w]=no[y:y+h,x:x+w]@np.array([[-1.,0,0],[0,0,1],[0,1,0]]).T@b.M[b.ix['hand_r']][:3,:3].T
for key,r in R.items():
    x,y=at[key];w,h=items[key];box=(x,y,x+w,y+h);own=[i for i,p in enumerate(P) if p['key']==key]
    if r.get('sw'): s=no[y:y+h,x:x+w];TN[y:y+h,x:x+w]=np.stack([s[...,0],-s[...,2],s[...,1]],-1);TN[y:y+h,x:x+w][~cov[y:y+h,x:x+w]]=[0,0,1];continue
    if 'col' in r:
        gw,gh=w-2*bk.GAP,h-2*bk.GAP;rs=lambda a:np.asarray(Image.fromarray(a.astype('f4')).resize((gw,gh),Image.BOX if gw<a.shape[1] else Image.BICUBIC),'f4');hh=rs(r['h']);px=r['px']*r['col'].shape[1]/gw;q=np.dstack([-np.gradient(hh,axis=1)/px,np.gradient(hh,axis=0)/px,np.ones_like(hh)]);q[...,:2]=np.clip(q[...,:2],-1.4,1.4);pad=lambda a:np.pad(a,((bk.GAP,)*2,(bk.GAP,)*2,(0,0)),mode='edge');TN[y:y+h,x:x+w]=pad(nz(q));c=np.dstack([rs(r['col'][...,i]) for i in range(3)]);C[y:y+h,x:x+w]=pad(srgb(c));ro[y:y+h,x:x+w]=.52;me[y:y+h,x:x+w]=0;cov[y:y+h,x:x+w]=1;continue
    if key=='eye':
        im=Image.open(SRC+'eye4.png').convert('RGB');lo,hi=r['lohi'];gw,gh=w-2*bk.GAP,h-2*bk.GAP;s=im.size[0];im=im.crop((int(lo[0]*s),int((1-hi[1])*s),int(hi[0]*s),int((1-lo[1])*s))).resize((gw,gh),Image.LANCZOS);C[y:y+h,x:x+w]=np.pad(np.asarray(im.transpose(Image.FLIP_TOP_BOTTOM),'f4')/255,((bk.GAP,)*2,(bk.GAP,)*2,(0,0)),mode='edge');ro[y:y+h,x:x+w]=.12;me[y:y+h,x:x+w]=0;cov[y:y+h,x:x+w]=1;continue
    best=None
    for i in own:
        q,k=tangent(m['F'][m['own']==i],box);s=q[...,2][k].mean() if k.any() else -1
        if best is None or s>best[0]+.002: best=(s,i,q,k)
    s,i,q,k=best
    if len(own)==1:                                                  # one piece, one sheet: against the lightened piece itself
        f=F[Fo==i]
        if len(f): q2,k2=tangent(f,box);ok=k2&(q2[...,2]>.15);q[ok]=q2[ok];k|=k2
    q[...,2]=np.maximum(q[...,2],.12);t=TN[y:y+h,x:x+w];t[k]=nz(q)[k];rep.append((round(float(s),3),key))
print('worst match of sheet and piece (1 = perfect)',sorted(rep)[:8])
d,ij=distance_transform_edt(~cov,return_indices=True);pd=(d>0)&(d<=12);q=(ij[0][pd],ij[1][pd])
for a in(C,TN,ro,me): a[pd]=a[q]
far=d>12;C[far]=np.array([60,48,40])/255.;ro[far]=.6;me[far]=0
for key,r in R.items():
    if r['mat']=='wool': x,y=at[key];w,h=items[key];C[y:y+h,x:x+w]*=WOOL
def lie_down():
    """the hair rises from the hairline at a slope instead of standing up as a wall over the brow"""
    s=next(p for p in P if p['key']=='skin0');tr=cKDTree(s['V']);q=np.where(np.isin(own_v,[i for i,p in enumerate(P) if p['name']=='hair']))[0];X=V[q];d,j=tr.query(X,k=6);w=1/(d+.002);w/=w.sum(1,keepdims=True);sp=(s['V'][j]*w[...,None]).sum(1);n=nz((s['N'][j]*w[...,None]).sum(1));o=((X-sp)*n).sum(1)
    e=X[(o<.0012)&(X[:,2]>.0)&(X[:,1]>1.60)];dist=cKDTree(e).query(X-n*np.maximum(o,0)[:,None])[0];lim=.0015+.0165*(1-np.exp(-dist/.020))+.25*np.maximum(dist-.035,0);k=np.where(X[:,2]>-.02,np.clip((X[:,2]+.02)/.04,0,1),0);dn=np.maximum(o-lim,0)*k;print('hair laid down by up to',round(float(dn.max())*1000,1),'mm; stood',np.round(np.percentile(o[k>0],[50,90,100])*1000,1))
    D_=-n*dn[:,None];V[q]+=D_;m['R'][q]+=D_@b.M[b.ix['Head']][:3,:3]
lie_down()
def hairline():
    """fine strands painted on the skin where the solid hair ends (brow, temples, by the ears), so it grows out of the skin and doesn't sit on it as a
    cap; and more depth between the clumps"""
    rng=np.random.default_rng(7);tr=[];hp=[]
    for i,p in enumerate(P):
        if p['name'] in('hair','hair_side'): a=m['V'][m['F'][m['own']==i]] if 'own' in m else p['V'][p['F']];w=rng.dirichlet([1,1,1],(len(a),60));hp.append(np.einsum('nki,nij->nkj',w,a).reshape(-1,3))
    hp=np.concatenate(hp)
    def noise(a,n,k,sig):                                            # a random row along the hairline angle
        r=gaussian_filter(rng.random(n),sig,mode='wrap');r=(r-r.min())/(r.max()-r.min());return r[(((a+np.pi)/(2*np.pi)*n*k).astype(int))%n]
    for i,p in enumerate(P):
        if p['key']!='skin0': continue
        x,y=at['skin0'];w,h=items['skin0'];q=own_v==i;f=m['F'][m['own']==i];t,bc,_=uvras(UV*S-[x,y],f,w,h,6);k=t>=0;X=interp(V,f,t,bc)[k];Nn=nz(interp(N,f,t,bc)[k]);sub=rng.permutation(len(X))[:60000]
        dd,j=cKDTree(X[sub]).query(hp);o=hp[((hp-X[sub][j])*Nn[sub][j]).sum(1)>.0002];near=(X[:,1]>1.575);d=np.full(len(X),1.);d[near]=cKDTree(o).query(X[near])[0]
        a=np.arctan2(X[:,0],X[:,1]-1.62);ln=.0020+.0072*noise(a,2600,1,2.0)**2+.0014*noise(a,300,1,3.);al=np.clip((ln-d)/.0040+.35,0,1)*(.45+.55*noise(a,4200,1,1.));tone=.58+.45*noise(a,3600,1,1.6);c=C[y:y+h,x:x+w];q_=c[k];hc=np.array([.50,.40,.29])
        sc=np.clip(1-np.abs(q_-np.array([122,98,78])/255.).max(1)/.10,0,1)*near;al=np.maximum(al,sc*.9);al=al*(X[:,2]>-.06);q_=q_*(1-al[:,None])+hc*tone[:,None]*al[:,None];c[k]=q_
    for key in('hair','braid'):
        x,y=at[key];w,h=items[key];c=C[y:y+h,x:x+w];l=c.mean(-1);b_=gaussian_filter(l,34);g_=np.clip(1+.95*(l-b_)/np.maximum(b_,.1),.45,1.5);C[y:y+h,x:x+w]=np.clip(c*g_[...,None]*np.array([1.0,.975,.95]),0,1)
hairline()
h2=S//2;half=lambda a:a.reshape(h2,2,h2,2,-1).mean((1,3));sv=lambda a,n:Image.fromarray((np.clip(a,0,1)*255).round().astype('u1')).save(NAME+n,compress_level=3)
sv(half(C),'_albedo.png');sv(nz(half(TN))*.5+.5,'_normal.png');sv(np.dstack([half(me)*.83,half(1-ro)*(1-.36*half(me)),np.zeros((h2,h2))]),'_mat.png')
# ---- the model, in the rest pose
def col(key,scale=1.):
    o=np.zeros((len(V),3));i=0
    for p in P: n=len(p['V']);o[i:i+n]=np.asarray(p[key])*scale if key in p else 0;i+=n
    Mh=b.M[b.ix['Head']][:3,:3];return G(o)@Mh
def settle(X,F):
    """the neck skin of the finished light mesh: bends between head and body with no crack at the jaw, and nothing shows past it inside the collar"""
    X=X.copy();J_,W_=m['J'],m['W'];us=np.zeros(len(X),bool);us[F.ravel()]=1;sk=[i for i,p in enumerate(P) if p['name']=='skin'];lo=min(sk,key=lambda i:X[own_v==i][:,1].min())
    n=np.where(own_v==lo)[0];h=np.where(us&np.isin(own_v,[i for i in sk if i!=lo]))[0];seam=h[cKDTree(X[n[us[n]]]).query(X[h])[0]<1e-4];d,k=cKDTree(X[seam]).query(X[n]);k=seam[k]
    y=X[n,1];t=np.clip((1.548-y)/.04,0,1)*np.clip(d/.012,0,1);ax=np.array([0,0,.004]);c=X[n]*[0,1,0]+ax;X[n]=c+(X[n]-c)*(1-.12*t)[:,None];X[n,1]-=.045*np.clip((1.498-y)/.03,0,1)
    full=np.zeros((len(n),J_.max()+1));np.add.at(full,(np.arange(len(n))[:,None],J_[k]),W_[k]);low_=np.zeros(full.shape[1]);low_[b.ix['neck_01']],low_[b.ix['spine_03']]=.5,.5
    u=np.clip(d/.035,0,1)[:,None];full=full*(1-u)+low_*u;o=np.argsort(-full,1)[:,:4];w=np.take_along_axis(full,o,1);J_[n],W_[n]=o,w/w.sum(1,keepdims=True)
    return X
BL,JW,SM=col('Blink'),col('Jaw',.8),col('Smile');X,Nr=settle(m['R'],F),nz(m['RN']);a=X[F];F=F[np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1)>1e-11];used=np.unique(F);re=np.zeros(len(V),int);re[used]=np.arange(len(used));F=re[F];X,Nr,UV,J,Wt,BL,JW,SM,ow=[q[used] for q in(X,Nr,UV,m['J'],m['W'],BL,JW,SM,own_v)]
fn=np.cross(X[F[:,1]]-X[F[:,0]],X[F[:,2]]-X[F[:,0]]);bad=np.where(np.linalg.norm(Nr,axis=1)<.5)[0]
for i in bad: q=fn[(F==i).any(1)].sum(0);Nr[i]=q/np.linalg.norm(q)
nj=len(b.jn);J=np.where(J>=nj,J+1,J)                                # rest_fit is joint nj
dark=np.array([P[i]['mat'] in('dark','rubber','trouser','hair','leather','wool') for i in range(len(P))])[ow];CO=np.full((len(X),4),255);CO[dark,1]=0
nodes=[];joints=list(b.joints);idx={k:n for n,k in enumerate(joints)}
for k in joints:
    t,q,_=b.rest[k];d=dict(name=b.names[k],translation=[float(x) for x in t],rotation=[float(x) for x in q]);c=[idx[x] for x in b.j['nodes'][k].get('children',[]) if x in idx]
    if c: d['children']=c
    nodes.append(d)
def child(p,d): nodes.append(d);nodes[p].setdefault('children',[]).append(len(nodes)-1);return len(nodes)-1
root=next(i for i,d in enumerate(nodes) if d['name']=='root');hd=next(i for i,d in enumerate(nodes) if d['name']=='Head');fit=child(root,dict(name='rest_fit',translation=[0.,0,0]));from scipy.spatial.transform import Rotation as Ro
par,Wp=hd,b.B[b.ix['Head']];jl=list(range(len(joints)))+[fit];IBM=[*b.IBM,np.linalg.inv(b.B[b.ix['root']])]
for i,p in enumerate(J4):                                            # the braid: bones along it, the last one a tip
    y=nz(J4[min(i+1,len(J4)-1)]-J4[min(i,len(J4)-2)]);x=np.array([1.,0,0]);x=nz(x-y*(x@y));M=np.eye(4);M[:3,:3]=np.stack([x,y,np.cross(x,y)],1);M[:3,3]=p;L=np.linalg.inv(Wp)@M;par=child(par,dict(name=f'sb_40_{i}',translation=L[:3,3].tolist(),rotation=Ro.from_matrix(L[:3,:3]).as_quat().tolist()));jl.append(par);IBM.append(np.linalg.inv(M));Wp=M
bn=bytearray();vw=[];ac=[]
def acc(A,ty,ct,tg=None):
    while len(bn)%4: bn.append(0)
    A=np.ascontiguousarray(A.astype({5126:'<f4',5125:'<u4',5121:'u1'}[ct]));vw.append(dict(buffer=0,byteOffset=len(bn),byteLength=A.nbytes,**({'target':tg} if tg else {})));bn.extend(A.tobytes());d=dict(bufferView=len(vw)-1,componentType=ct,count=len(A),type=ty)
    if ty=='VEC3': d['min'],d['max']=A.min(0).tolist(),A.max(0).tolist()
    ac.append(d);return len(ac)-1
assert np.isfinite(X).all() and np.isfinite(Nr).all() and np.allclose(Wt.sum(1),1,atol=1e-5)
at_=dict(POSITION=acc(X,'VEC3',5126,34962),NORMAL=acc(Nr,'VEC3',5126,34962),TEXCOORD_0=acc(UV,'VEC2',5126,34962),JOINTS_0=acc(J,'VEC4',5121,34962),WEIGHTS_0=acc(Wt,'VEC4',5126,34962),COLOR_0=acc(CO,'VEC4',5121,34962));ac[-1]['normalized']=True
mesh=dict(extras=dict(targetNames=['Blink','JawOpen','Smile','Frown']),weights=[0,0,0,0],name='SB_Hero_edda',primitives=[dict(attributes=at_,indices=acc(F.reshape(-1,1),'SCALAR',5125,34963),mode=4,material=0,targets=[dict(POSITION=acc(T,'VEC3',5126)) for T in(BL,JW,SM,-SM*.7)])])
nodes.append(dict(name='SB_Hero_edda',mesh=0,skin=0));nodes.append(dict(name='Armature',children=[root,len(nodes)-1]))
j=dict(asset=dict(version='2.0',generator='hand/edda/export.py'),scene=0,scenes=[dict(name='Scene',nodes=[len(nodes)-1])],nodes=nodes,meshes=[mesh],materials=[dict(name='SB_Hero_edda',pbrMetallicRoughness=dict(metallicFactor=0,roughnessFactor=.6))],skins=[dict(joints=jl,skeleton=root,inverseBindMatrices=acc(np.array(IBM).transpose(0,2,1).reshape(-1,16),'MAT4',5126))],accessors=ac,bufferViews=vw,buffers=[dict(byteLength=len(bn))])
g.save(NAME+'.glb',j,bn);print('edda',len(X),'points',len(F),'triangles, height',np.ptp(X[:,1]).round(3),'blink/jaw/smile move',[(np.abs(q)>1e-5).any(1).sum() for q in(BL,JW,SM)],round(os.path.getsize(NAME+'.glb')/1e6,2),'MB')
