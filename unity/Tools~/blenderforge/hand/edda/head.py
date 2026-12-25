"""Her head: the fitted face as light skin with its shapes (blink, open mouth, smile), eyes, lashes, and the hair as solid sculpted clumps, as her sheet
asks. The hair's paint and relief are gathered from the sculpt's own strands: each texel keeps the strand that lies on top.
writes head.pkl: parts, rects, hair textures"""
from lib import *
import skel,pickle,body as mh
from scipy.ndimage import gaussian_filter,maximum_filter,map_coordinates
from scipy.spatial import cKDTree
RNG=np.random.default_rng(2)
def target(name,n):
    d=np.zeros((n,3))
    for l in open(MH+'targets/expression/units/caucasian/'+name+'.target'):
        if l.strip() and l[0]!='#': q=l.split();d[int(q[0])]+=[float(x) for x in q[1:4]]
    return d[:,[0,1,2]]*[.1,.1,.1]                                # MakeHuman's own axes are already the game's: y up, z front
def splat(idx,h,col,n,H,C):
    o=np.argsort(h,kind='stable');idx,h,col=idx[o],h[o],col[o];k=h>=H[idx];np.put(H,idx[k],h[k]);C[idx[k]]=col[k]
def strand_colour(dk,rnd): 
    lo,hi,root=np.array([.170,.112,.062]),np.array([.80,.625,.395]),np.array([.105,.068,.036]);t=rnd[...,None];c=lo+(hi-lo)*(.25+.75*t);return c*(1-dk[...,None]*.70)+root*dk[...,None]*.70
def resample(P,A,m):
    n=P.shape[1];x=np.linspace(0,n-1,m);i=np.minimum(x.astype(int),n-2);f=(x-i)[None,:];return P[:,i]*(1-f[...,None])+P[:,i+1]*f[...,None],A[:,i]*(1-f)+A[:,i+1]*f
def finish(H,C,px,sig):
    """from the top strands: colour with the gaps darkened, height for the relief"""
    from scipy.ndimage import distance_transform_edt
    m=H>-1;ix=distance_transform_edt(~m,return_indices=True)[1];H=np.where(m,H,H[ix[0],ix[1]]);C=C[ix[0],ix[1]];top=gaussian_filter(maximum_filter(H,int(2*sig)|1),sig*.6);gap=np.clip((top-H)/.0030,0,1);H2=gaussian_filter(H,.7);C=np.stack([gaussian_filter(C[...,k],.55) for k in range(3)],-1)*(1-.50*gap[...,None]**1.1);return C,H2,m
def main():
    d=pickle.load(open(W+'/geo2.pkl','rb'));body=d['body'];b=skel.make(body);wB=skel.body_weights(body,b);V=np.asarray(body['V']);MV,MF,MT,MFT,MG=mh.load_obj(MH+'3dobjs/base.obj');parts=[];rects={};hd=np.eye(len(b.jn))[b.ix['Head']]
    # ---- skin of head and neck
    hide=(V[:,2]<1.462)|(np.abs(V[:,0])>.115)|((V[:,2]<1.500)&((np.abs(V[:,0])>.060)|(V[:,1]>.050)));fi=[k for k,(f,q) in enumerate(zip(MF,MG)) if q=='body' and not hide[f].any()];n_=np.zeros((len(V),3))
    for f,q in zip(MF,MG):
        if q=='body': e=V[f];x=np.cross(e[2]-e[0],e[-1]-e[1]);np.add.at(n_,f,x)
    n_/=np.linalg.norm(n_,axis=1,keepdims=True)+1e-12;L={s:target(s,len(V)) for s in('eye-left-closure','eye-right-closure','mouth-open','mouth-corner-puller')};jaw=np.abs(L['mouth-open']).sum(1)
    co={};FF=[]
    for k in fi:
        r=[co.setdefault((v,t),len(co)) for v,t in zip(MF[k],MFT[k])];FF+=[(r[0],r[1],r[2]),(r[0],r[2],r[3])] if len(r)==4 else [tuple(r)]
    pi=np.array([v for v,_ in co]);U=MT[[t for _,t in co]];FF=np.array(FF);comp=g.components(FF,np.arange(len(pi)));print('skin',len(FF),'tris; texture islands',[(int((comp==c).sum()),U[np.unique(FF[comp==c])].min(0).round(2),U[np.unique(FF[comp==c])].max(0).round(2)) for c in np.unique(comp)])
    bl=(L['eye-left-closure']+L['eye-right-closure'])[pi]
    for ci,cid in enumerate(np.unique(comp)):                     # each texture island on its own
        fa=FF[comp==cid];vi,inv=np.unique(fa,return_inverse=True);fa=inv.reshape(-1,3);p_,u_=V[pi[vi]],U[vi];lo,hi=u_.min(0),u_.max(0);t3=np.linalg.norm(np.cross(p_[fa[:,1]]-p_[fa[:,0]],p_[fa[:,2]]-p_[fa[:,0]]),axis=1).sum();e1,e2=u_[fa[:,1]]-u_[fa[:,0]],u_[fa[:,2]]-u_[fa[:,0]];sc=np.sqrt(t3/np.abs(e1[:,0]*e2[:,1]-e1[:,1]*e2[:,0]).sum());key=f'skin{ci}';print(key,len(fa),p_.min(0).round(3),p_.max(0).round(3))
        rects[key]=dict(ext=tuple((hi-lo)*sc),mat='skin',lohi=(lo,hi));w=wB[pi[vi]].copy();up=sm(1.500,1.550,p_[:,2])[:,None];face=((p_[:,1]<-.02)&(p_[:,2]>1.53))[:,None]*1.;k=np.maximum(up*.85,face) if ci==0 else np.ones_like(up);w=w*(1-k)+hd*k;w/=w.sum(1,keepdims=True)
        parts.append(dict(name='skin',key=key,mat='skin',V=G(p_),N=G(n_[pi[vi]]),F=fa,uv=(u_-lo)/(hi-lo),W=w,Blink=bl[vi],Jaw=L['mouth-open'][pi[vi]],Smile=L['mouth-corner-puller'][pi[vi]]*.45,mhv=pi[vi]))
    # ---- eyes
    O,EF,ET,EFT=mh.eyes(body);from PIL import Image;al=np.asarray(Image.open(SRC+'eye4.png').convert('RGBA'))[...,3]/255.;sz=al.shape[0];uvc=lambda f:ET[f].mean(0);ok=[];
    for f,t in zip(EF,EFT): q=ET[t].mean(0);ok.append(al[min(sz-1,int((1-q[1])*sz)),min(sz-1,int(q[0]*sz))]>.5)
    co={};F2=[]
    for f,t,o in zip(EF,EFT,ok):
        if not o or O[f][:,1].mean()>O[O[:,0]*np.sign(O[f][0,0])>0][:,1].mean()+.001: continue
        r=[co.setdefault((v,u),len(co)) for v,u in zip(f,t)];F2+=[(r[0],r[1],r[2]),(r[0],r[2],r[3])] if len(r)==4 else [tuple(r)]
    pi=np.array([v for v,_ in co]);U=ET[[u for _,u in co]];F2=np.array(F2);P=O[pi];c=np.where(P[:,:1]>0,O[O[:,0]>0].mean(0)[None],O[O[:,0]<0].mean(0)[None]);N=P-c;N/=np.linalg.norm(N,axis=1,keepdims=True);lo,hi=U.min(0),U.max(0);print('eyes',len(F2),'uv',lo,hi)
    t=P[F2]
    if (np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])*N[F2].mean(1)).sum()<0: F2=F2[:,::-1]
    rects['eye']=dict(ext=(.045,.045*(hi-lo)[1]/(hi-lo)[0]),mat='eye',lohi=(lo,hi));parts.append(dict(name='eyes',key='eye',mat='eye',V=G(P),N=G(N),F=F2,uv=(U-lo)/(hi-lo),W=np.tile(hd,(len(P),1))))
    # ---- lashes: one dark strip along each upper lid
    S_=pickle.load(open(W+'/hair2.pkl','rb'));la=next(x for x in S_ if x[0]=='lash')[1].reshape(300,7,3);skV=G(V);tr=cKDTree(V)
    for sd in(1,-1):
        q=la[la[:,0,0]*sd>0];x=np.abs(q[:,0,0]);bins=np.linspace(x.min(),x.max(),8);B=np.array([q[np.argsort(np.abs(x-t))[:8]][:,0].mean(0) for t in bins]);T=np.array([q[np.argsort(np.abs(x-t))[:8]][:,-1].mean(0) for t in bins]);P=np.r_[B,T];f=np.array([[i,i+1,i+9] for i in range(7)]+[[i,i+9,i+8] for i in range(7)]);f=np.r_[f,f[:,::-1]+16];P=np.r_[P,P];k=tr.query(np.r_[B,B,B,B])[1];n=np.tile([0,-.8,.6],(32,1));parts.append(dict(name='lash',key='sw_dark',mat='dark',V=G(P),N=G(n),F=f,uv=np.full((32,2),.5)+RNG.uniform(-.2,.2,(32,2)),W=np.tile(hd,(32,1)),Blink=bl_at(L,k)))
    # ---- hair over the skull
    B=pickle.load(open(W+'/braid.pkl','rb'));DK,DB=pickle.load(open(W+'/dk.pkl','rb'));c=B['c'];DKi=iter(DK);PX=3000.;ph0,ph1,la1=np.radians(-8),np.radians(236),np.radians(89);R=.105;nh,nw=int((ph1-ph0)*R*PX),int(2*la1*R*PX);Hm=np.full(nh*nw,-9.,'f4');Cm=np.zeros((nh*nw,3),'f4');cnt=np.zeros(nh*nw,'f4');low_=[]
    par=lambda q:(np.mod(np.arctan2(q[...,2],-q[...,1])-ph0,2*np.pi),np.arcsin(np.clip(q[...,0]/np.linalg.norm(q,axis=-1),-1,1)))
    for x in S_:
        if x[0]!='scalp': continue
        n,m=len(x[2]),int(x[2][0]);dk=next(DKi).reshape(n,m)
        for a in range(0,n,6000):
            P,A=resample(x[1].reshape(n,m,3)[a:a+6000],dk[a:a+6000],380);q=P-c;r=np.linalg.norm(q,axis=-1);u,l=par(q);i=(u*R*PX).astype(int);j=((l+la1)*R*PX).astype(int);k=(i>=0)&(i<nh)&(j>=0)&(j<nw);rnd=np.broadcast_to(RNG.random((len(P),1))**1.1,r.shape);col=strand_colour(A,rnd);low_.append(P[::3,::4].reshape(-1,3));ii=(i*nw+j)[k];splat(ii,r[k].astype('f4'),col[k].astype('f4'),nh*nw,Hm,Cm);np.add.at(cnt,ii,1)
    Hm=Hm.reshape(nh,nw);cov=gaussian_filter(np.minimum(cnt.reshape(nh,nw),6)/6.,10);C1,H1,m1=finish(Hm,Cm.reshape(nh,nw,3),PX,14);env=gaussian_filter(np.where(Hm>0,Hm,0),9)/np.maximum(gaussian_filter((Hm>0)*1.,9),1e-3);env=np.maximum(env,gaussian_filter(maximum_filter(np.where(Hm>0,Hm,0),15),7)-.0010)*(cov>.02)+env*(cov<=.02)
    rects['hair']=dict(ext=(nw/PX,nh/PX),mat='hair',col=C1,h=H1,px=1/PX);nr,nc=36,31;ci=np.linspace(0,nw-1,nc);on=cov>.42;r0=np.where(on.any(0),on.argmax(0),nh//2).astype(float);r1=np.where(on.any(0),nh-1-on[::-1].argmax(0),nh//2).astype(float);r0,r1=[gaussian_filter(q,14)[ci.astype(int)] for q in(r0,r1)];t=np.linspace(0,1,nr-2);dl=.0055*PX;I=np.vstack([r0-dl,r0+(r1-r0)*t[:,None],r1+dl]).clip(0,nh-1);J=np.broadcast_to(ci,I.shape);edge=np.zeros(I.shape,bool);edge[[0,-1]]=1
    cv=map_coordinates(cov,[I,J],order=1);rr=map_coordinates(env,[I,J],order=1);ph=ph0+I/(R*PX);l=J/(R*PX)-la1;dr=np.stack([np.sin(l),-np.cos(l)*np.cos(ph),np.cos(l)*np.sin(ph)],-1)
    import bpy
    from mathutils.bvhtree import BVHTree
    bv=BVHTree.FromPolygons(V.tolist(),[MF[k] for k in fi]);sk=np.zeros(I.shape)
    for a in np.ndindex(I.shape): h=bv.ray_cast((c+dr[a]*.3).tolist(),(-dr[a]).tolist(),.3);sk[a]=.3-h[3] if h[0] is not None else np.nan
    full=~edge;sk=np.where(np.isnan(sk),rr-.004,sk);r=np.where(full,np.maximum(rr,sk+.0012),sk-.0035);P=c+dr*r[...,None];id_=np.arange(nr*nc).reshape(nr,nc);q=np.stack([id_[:-1,:-1],id_[:-1,1:],id_[1:,1:],id_[1:,:-1]],-1).reshape(-1,4);keep=full.ravel()[q].any(1);q=q[keep];F=np.r_[q[:,:3],q[:,[0,2,3]]];X=P.reshape(-1,3);t=X[F];fn=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])
    if (fn*(t.mean(1)-c)).sum()<0: F=F[:,::-1];fn=-fn
    N=np.zeros_like(X);[np.add.at(N,F[:,k],fn) for k in range(3)];N/=np.linalg.norm(N,axis=1,keepdims=True)+1e-12;N=np.where(np.linalg.norm(N,axis=1,keepdims=True)>.5,N,dr.reshape(-1,3));parts.append(dict(name='hair',key='hair',mat='hair',V=G(X),N=G(N),F=F,uv=np.stack([(J.ravel()+.5)/nw,(I.ravel()+.5)/nh],-1),W=np.tile(hd,(len(X),1))));print('hair cap',len(F))
    # ---- the hair between the temple and the ear, where the round cap runs out: the skin there, lifted to the strands
    sp=next(p for p in parts if p['key']=='skin0');Q=V[sp['mhv']];st_=np.concatenate(low_);capP=X[full.ravel()];tr2=cKDTree(st_);d0=tr2.query(Q,k=24)[0].mean(1);x_=np.abs(Q[:,0]);on_=(d0<.0065)&(x_>.050)&(x_<.079)&(Q[:,2]>1.585)&(Q[:,1]>-.075)&(Q[:,1]<.075);f=sp['F'][on_[sp['F']].sum(1)>=1];vi,inv=np.unique(f,return_inverse=True);f=inv.reshape(-1,3);q=Q[vi];n=np.stack([sp['N'][vi][:,0],-sp['N'][vi][:,2],sp['N'][vi][:,1]],-1);ins=on_[vi]
    q=q+n*np.where(ins,np.interp(d0[vi],[.0035,.0065],[.0038,.0004]),-.0030)[:,None];uv=np.stack([np.where(q[:,0]<0,.02+(1.70-q[:,2])*1.6,.98-(1.70-q[:,2])*1.6),.30+(q[:,1]+.075)*1.9],-1).clip(.01,.99);parts.append(dict(name='hair_side',key='hair',mat='hair',V=G(q),N=G(n),F=f,uv=uv,W=np.tile(hd,(len(q),1))));print('hair by the ears',len(f))
    # ---- braid: three clumps round each other, one texture
    st=[x for x in S_ if x[0]=='braid'];CB=B['CB'];sl=np.r_[0,np.cumsum(np.linalg.norm(np.diff(CB,axis=0),axis=1))];BP=2600.;bh,bw=int(sl[-1]*1.25*BP),int(.092*BP);Hb=np.full(bh*bw,-9.,'f4');Cb=np.zeros((bh*bw,3),'f4');x=st[0];cc,u,w_,rad=B['strands'][0];s0=np.r_[0,np.cumsum(np.linalg.norm(np.diff(cc,axis=0),axis=1))];P=x[1].reshape(1900,420,3);A=DB[0].reshape(1900,420);Lm=1000;f=np.linspace(0,419,Lm);cc1,u1,w1,rd=[np.stack([np.interp(f,np.arange(420),q[:,k]) for k in range(q.shape[1])],1) for q in(cc,u,w_,rad[:,None])]
    P,A=resample(P,A,Lm);e=P-cc1[None];ex,ey=(e*u1).sum(-1),(e*w1).sum(-1);an=np.mod(np.arctan2(ey,ex),2*np.pi);r=np.hypot(ex,ey)/rd[:,0];i=np.broadcast_to((np.arange(Lm)/Lm*bh).astype(int),r.shape).ravel();j=(an/(2*np.pi)*bw).astype(int).clip(0,bw-1).ravel();rnd=np.broadcast_to(RNG.random((len(P),1))**1.1,r.shape);splat(i*bw+j,(r*.0135).ravel().astype('f4'),strand_colour(A,rnd).reshape(-1,3).astype('f4'),0,Hb,Cb);C2,H2,_=finish(Hb.reshape(bh,bw),Cb.reshape(bh,bw,3),BP,6);rects['braid']=dict(ext=(bw/BP,bh/BP),mat='hair',col=C2,h=H2,px=1/BP)
    J4,jj=chain(b,CB);bw_=lambda P:braidw(b,P,J4,hd)
    for cc,u,w_,rad in B['strands']:
        k=np.linspace(6,419,40).round().astype(int);m=7;a=np.arange(m+1)/m*2*np.pi;Q=cc[k][:,None]+(np.cos(a)[None,:,None]*u[k][:,None]*1.16+np.sin(a)[None,:,None]*w_[k][:,None]*.82)*rad[k][:,None,None];n=(np.cos(a)[None,:,None]*u[k][:,None]+np.sin(a)[None,:,None]*w_[k][:,None]*1.3)*np.ones((len(k),1,1));n/=np.linalg.norm(n,axis=-1,keepdims=True);I=np.arange(len(k)*(m+1)).reshape(len(k),m+1);q=np.stack([I[:-1,:-1],I[:-1,1:],I[1:,1:],I[1:,:-1]],-1).reshape(-1,4);F=np.r_[q[:,:3],q[:,[0,2,3]]];X=Q.reshape(-1,3);nn=n.reshape(-1,3);t=X[F]
        if (np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])*nn[F].mean(1)).sum()<0: F=F[:,::-1]
        parts.append(dict(name='braid',key='braid',mat='hair',V=G(X),N=G(nn),F=F,uv=np.stack([np.tile(np.arange(m+1)/m,len(k)),np.repeat(k/420,m+1)],-1).clip(.004,.996),W=bw_(G(X)),chain=1))
    tl=next(x for x in S_ if x[0]=='tail')[1].reshape(900,16,3);cl=tl.mean(0);ex=np.array([1.,0,0]);k=[0,2,5,8,11,14];m=6;a=np.arange(m+1)/m*2*np.pi;R_=[.0085,.0125,.0150,.0140,.0095,.0015];Q=np.stack([cl[i]+np.cos(a)[:,None]*ex*r+np.sin(a)[:,None]*np.array([0,1,.1])*r*.8 for i,r in zip(k,R_)]);n=np.stack([np.cos(a)[:,None]*ex+np.sin(a)[:,None]*np.array([0,1,-.2]) for _ in k]);I=np.arange(len(k)*(m+1)).reshape(len(k),m+1);q=np.stack([I[:-1,:-1],I[:-1,1:],I[1:,1:],I[1:,:-1]],-1).reshape(-1,4);F=np.r_[q[:,:3],q[:,[0,2,3]]];X=Q.reshape(-1,3);nn=n.reshape(-1,3);nn/=np.linalg.norm(nn,axis=1,keepdims=True);t=X[F]
    if (np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])*nn[F].mean(1)).sum()<0: F=F[:,::-1]
    parts.append(dict(name='tail',key='braid',mat='hair',V=G(X),N=G(nn),F=F,uv=np.stack([np.tile(np.arange(m+1)/m,len(k)),np.repeat(np.linspace(.62,.95,len(k)),m+1)],-1).clip(.004,.996),W=bw_(G(X)),chain=1))
    e=CB[-1];T=skel.nz(CB[-1]-CB[-6]);u=skel.nz(np.cross(T,[0,1,0]));w_=np.cross(u,T);Q=np.stack([e+T*z+(np.cos(a)[:,None]*u+np.sin(a)[:,None]*w_)*r for z,r in((-.006,.0110),(-.003,.0145),(.008,.0145),(.011,.0100))]);n=np.stack([np.cos(a)[:,None]*u+np.sin(a)[:,None]*w_]*4);I=np.arange(4*(m+1)).reshape(4,m+1);q=np.stack([I[:-1,:-1],I[:-1,1:],I[1:,1:],I[1:,:-1]],-1).reshape(-1,4);F=np.r_[q[:,:3],q[:,[0,2,3]]];X=Q.reshape(-1,3);nn=n.reshape(-1,3);t=X[F]
    if (np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])*nn[F].mean(1)).sum()<0: F=F[:,::-1]
    parts.append(dict(name='tie',key='belttail',mat='leather',V=G(X),N=G(nn),F=F,uv=np.stack([np.tile(np.arange(m+1)/m,4),np.repeat([.1,.3,.7,.9],m+1)],-1),W=bw_(G(X)),chain=1))
    for p in parts:
        p['J'],p['W']=top4(p['W']);nj=len(b.jn);q=p['J']>=nj;Jb=np.where(q,b.ix['Head'],p['J']);p['R'],p['RN']=skel.back(b,p['V'],p['N'],Jb,p['W'])
    M=np.linalg.inv(b.M[b.ix['Head']]);J4=[(M@np.r_[q,1])[:3] for q in J4];print({p['name']:len(p['F']) for p in parts});pickle.dump((b,parts,rects,J4),open(W+'/head.pkl','wb'))
def bl_at(L,k): return (L['eye-left-closure']+L['eye-right-closure'])[k]
def chain(b,CB):
    """the braid hangs free from the nape: four bones, the last a tip (sb_40_0..4). Points in the sculpt's pose, game axes"""
    z=[1.520,1.470,1.420,1.370,1.300];q=[CB[np.abs(CB[:,2]-t).argmin()] if t>1.376 else CB[-1]+np.array([0,.012*(1.37-t)/.07,t-1.375]) for t in z];return [G(np.array(x)) for x in q],None
def braidw(b,P,J4,hd):
    n=len(b.jn);w=np.zeros((len(P),n+4));y=np.array([q[1] for q in J4]);f=np.clip(np.interp(-P[:,1],-y,np.arange(5)),0,3.999)-.5;up=sm(y[0]+.030,y[0]-.012,P[:,1]);w[:,b.ix['Head']]=1-up
    f=np.clip(f,0,3);i=np.minimum(f.astype(int),2);t=f-i;t=t*t*(3-2*t);r=np.arange(len(P));w[r,n+i]+=up*(1-t);w[r,n+i+1]+=up*t;return w
if __name__=='__main__': main()
