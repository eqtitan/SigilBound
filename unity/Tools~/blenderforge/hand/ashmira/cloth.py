"""her cloak, draped by a small position-based cloth solver over her own body (arms lowered), then put back to the bind pose"""
import pickle,numpy as np;from scipy.spatial import cKDTree;from lib import *
b=pickle.load(open('body.pkl','rb'));jn=b['jn'];B=b['B'];X={n:B[i][:3,3] for i,n in enumerate(jn)};par={}
def pose_arms(deg=62):
    M=np.repeat(np.eye(4)[None],len(jn),0)
    for sd,s in(('_l',1),('_r',-1)):
        a=-s*np.radians(deg);R=np.eye(4);R[:2,:2]=[[np.cos(a),-np.sin(a)],[np.sin(a),np.cos(a)]];c=X['upperarm'+sd];T=np.eye(4);T[:3,3]=c;Ti=np.eye(4);Ti[:3,3]=-c;Q=T@R@Ti
        for i,n in enumerate(jn):
            if n.endswith(sd) and n.startswith(('upperarm','lowerarm','hand','thumb','index','middle','ring','pinky')):M[i]=Q
    return M
def lbs(V,W,M):return np.einsum('nk,kij,nj->ni',W,M[:,:3,:],np.c_[V,np.ones(len(V))])
def ilbs(V,W,M):
    A=np.einsum('nk,kij->nij',W,M);return np.linalg.solve(A[:,:3,:3],(V-A[:,:3,3])[...,None])[...,0]
W=b['W'];VB=b['V'];MP=pose_arms();VP=lbs(VB,W,MP);F=b['F'];NP=normals(VP,F);NB=normals(VB,F)
class Sim:
    def __init__(s,P,pin,rest=None,bend=.25,th=.007,colV=None,colN=None):
        s.P=P.copy();s.Q=P.copy();s.pin=pin;s.th=th;s.bend=bend;R=P if rest is None else rest;n,m=P.shape[:2];s.C=[]
        def add(a,b_,k):   # slices colouring
            s.C.append((a,b_,np.linalg.norm(R[a]-R[b_],axis=-1)[...,None],k))
        A=slice
        for o in(0,1):
            add((A(o,n-1,2),A(None)),(A(o+1,n,2),A(None)),1.);add((A(None),A(o,m-1,2)),(A(None),A(o+1,m,2)),1.)
            for c in(0,1):
                add((A(o,n-1,2),A(c,m-1,2)),(A(o+1,n,2),A(c+1,m,2)),.5);add((A(o,n-1,2),A(c+1,m,2)),(A(o+1,n,2),A(c,m-1,2)),.5)
        for o in range(4):
            if o<n-2: add((A(o,n-2,4),A(None)),(A(o+2,n,4),A(None)),bend)
            if o<m-2: add((A(None),A(o,m-2,4)),(A(None),A(o+2,m,4)),bend)
        if bend>.5:
            for o in range(8): add((A(None),A(o,m-4,8)),(A(None),A(o+4,m,8)),.35)
        s.tree=cKDTree(colV);s.cV,s.cN=colV,colN
    def fix(s,a,b_):  # keep slices of equal length
        return a,b_
    def step(s,it=10,g=-.0009,damp=.985,wind=None,fric=.55):
        v=(s.P-s.Q)*damp;s.Q=s.P.copy();N=s.P+v;N[...,1]+=g
        if wind is not None:N+=wind(N)
        w=(~s.pin).astype(float)[...,None];N=np.where(s.pin[...,None],s.P,N)
        for i in range(it):
            for a,b_,L,k in s.C:
                pa,pb=N[a],N[b_];h=min(pa.shape[0],pb.shape[0]);l=min(pa.shape[1],pb.shape[1]);pa=pa[:h,:l];pb=pb[:h,:l];d=pb-pa;q=np.linalg.norm(d,axis=-1,keepdims=True);wa,wb=w[a][:h,:l],w[b_][:h,:l];e=k*(q-L[:h,:l])/np.maximum(q,1e-9)/np.maximum(wa+wb,1e-9)*d
                Na=N[a];Na[:h,:l]+=wa*e;N[a]=Na;Nb=N[b_];Nb[:h,:l]-=wb*e;N[b_]=Nb
            if i%3==2 or i==it-1:
                f=N.reshape(-1,3);d,ix=s.tree.query(f,k=4,workers=4);wt=1/(d+.004)**2;wt/=wt.sum(1,keepdims=True);c=(s.cV[ix]*wt[...,None]).sum(1);n=(s.cN[ix]*wt[...,None]).sum(1);n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-9;h=((f-c)*n).sum(1);k=(h<s.th)&(d[:,0]<.06)&~s.pin.ravel();f[k]+=n[k]*(s.th-h[k])[:,None]
                if i==it-1:
                    q=s.Q.reshape(-1,3);mv=f-q;t=mv-n*(mv*n).sum(1,keepdims=True);f[k]-=fric*t[k]
                N=f.reshape(N.shape)
        s.P=N
def skinw(P,k=24,sig=.035,no=('Head','neck_01'),VV=None):
    t=cKDTree(VP if VV is None else VV);d,i=t.query(P,k=k);a=np.exp(-(d-d[:,:1])/sig*2)/(d+.01);a/=a.sum(1,keepdims=True);w=np.einsum('nk,nkj->nj',a,W[i])
    to=jn.index('spine_03')
    for n in no:w[:,to]+=w[:,jn.index(n)];w[:,jn.index(n)]=0
    return w/w.sum(1,keepdims=True)
def fine(P,R,pin,s0,more,bend,g,steps=46):
    """the draped cloth again at twice the detail, with a little more cloth than room: the small wrinkles between the big folds"""
    from scipy.ndimage import zoom,gaussian_filter;n,m=pin.shape;z=lambda A,o=3:np.stack([zoom(A[...,c],((2*n-1)/n,(2*m-1)/m),order=o,grid_mode=False) for c in range(3)],-1)
    P2=z(P);R2=z(R)*more;q=np.zeros((2*n-1,2*m-1),bool);q[::2,::2]=pin;q[1::2]|=q[:-2:2]&q[2::2];q[:,1::2]|=q[:,:-2:2]&q[:,2::2]
    rg=np.random.default_rng(3);jit=np.stack([gaussian_filter(rg.standard_normal(q.shape),(5,2.2)) for _ in range(3)],-1);jit/=jit.std();P2=P2+.0011*jit*(~q)[...,None]
    s=Sim(P2,q,R2,bend=bend,th=s0.th,colV=s0.cV,colN=s0.cN)
    for k in range(steps):s.step(it=12,g=g,damp=.93 if k<steps-12 else .8,fric=.4)
    return s.P
def mantle(mt):
    n,m=34,140;T=np.radians(np.linspace(32,328,m))    # 0 = front; opening in front
    zc,yn=-.045,X['neck_01'][1];sag=np.abs(np.degrees(T)-180)
    # the neckline: high round the nape, running down to the two clasps on the upper chest
    rx=np.interp(sag,[0,60,100,130,148],[.075,.088,.102,.098,.088]);rz=np.interp(sag,[0,60,100,130,148],[.075,.072,.072,.105,.140]);yy=np.interp(sag,[0,50,90,115,135,148],[yn+.042,yn+.040,yn+.020,yn-.020,yn-.062,yn-.088])
    I=np.stack([np.sin(T)*rx/np.maximum(np.abs(np.sin(T))*1,.0)*np.abs(np.sin(T)) if 0 else np.sin(T)*rx*1.15,yy,zc+np.cos(T)*rz],1)
    ln=np.interp(sag,[0,60,90,108,122,136,148],[.225,.235,.262,.250,.185,.122,.090]);v=np.linspace(0,1,n)[:,None]
    out=np.stack([np.sin(T),0*T,np.cos(T)],1);P=I[None]+out[None]*(v*ln[None,:])[...,None];P[...,1]+=.05*v+.015
    P[0]=I;P[1:]+=.006*np.stack([fbm(P[1:],11,3,7),fbm(P[1:],11,3,8),fbm(P[1:],11,3,9)],-1)
    # much more cloth than neck: the free edge sinks into a cowl between the nape and the clasps
    k=np.interp(sag,[0,40,80,120,148],[1.10,1.14,1.20,1.24,1.24]);u=np.cumsum(np.r_[0,np.linalg.norm(np.diff(I,axis=0),axis=1)*(k[1:]+k[:-1])/2]);u-=u[m//2];wd=v*ln[None]*1.22
    rr=.20;an=u/rr*.62;R=np.stack([(rr+wd)*np.sin(an)[None],0*wd,(rr+wd)*np.cos(an)[None]],-1)*np.array([1/.62,1,1.])
    R=P.copy();R[...,0]*=1.24;R[...,2]=zc+(R[...,2]-zc)*1.24
    pin=np.zeros((n,m),bool);pin[:3,:3]=True;pin[:3,-3:]=True;pin[0,(sag<98)]=True;pin[0,np.abs(sag-50)<2.5]=True;pin[0,np.abs(sag-92)<2.5]=True
    s=Sim(P,pin,R,bend=.22,th=.014,colV=np.r_[VP,mt[0]],colN=np.r_[NP,mt[1]])
    for q in range(190):s.step(it=10,g=-.0008,damp=.97 if q<140 else .88,fric=.35)
    G=fine(s.P,R,pin,s,1.035,.10,-.0006);M_=G[:,::-1]*[-1,1,1];q=np.linspace(-1,1,G.shape[1]);w=sm(-.07,.07,-q)[None,:,None]      # her left side fell best: the right side is its mirror
    return G*w+M_*(1-w)
def cape(mt):
    """the long back piece, gathered under the mantle"""
    n,m=70,90;a=np.linspace(-1,1,m);top=X['neck_01'][1]-.075
    x=a*.150;y=top-.030*np.abs(a)**2;z=-.150+.055*np.abs(a)**2.2;I=np.stack([x,y,z],1);L=1.02;v=np.linspace(0,1,n)[:,None]
    P=np.stack([np.broadcast_to(a[None]*(.150+.24*v),(n,m)),y[None]-L*v*np.ones(m),z[None]-.05-.10*v*np.ones(m)-.02*np.sin(a*11)[None]*v**.5*1.6],-1);P[0]=I
    R=np.stack([np.broadcast_to(a[None]*(.215+.27*v**1.0),(n,m)),-L*v*np.ones(m),0*v*np.ones(m)],-1)
    pin=np.zeros((n,m),bool);pin[0]=True
    s=Sim(P,pin,R,bend=.75,th=.016,colV=VP,colN=NP)
    for k in range(170):s.step(it=10,damp=.975 if k<130 else .9,wind=lambda N:np.array([0,0,-.00010]))
    return fine(s.P,R,pin,s,1.03,.18,-.0006)
if __name__=='__main__':
    import time;from concurrent.futures import ProcessPoolExecutor as PE
    t=time.time()
    C=cape(None);k=24;Q=C[:k];t1=np.gradient(Q,axis=1);t0=np.gradient(Q,axis=0);n_=np.cross(t0,t1);n_*=np.sign(-n_[...,2:3]);n_/=np.linalg.norm(n_,axis=-1,keepdims=True)
    from scipy.ndimage import gaussian_filter1d
    M=mantle((Q.reshape(-1,3),n_.reshape(-1,3)))
    np.savez('cloth.npz',M=M,C=C,VP=VP,F=F);print(time.time()-t,M.min((0,1)),M.max((0,1)),C.min((0,1)),C.max((0,1)))
