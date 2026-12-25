import numpy as np, bpy, bmesh
from mathutils.bvhtree import BVHTree
from scipy.ndimage import gaussian_filter, map_coordinates, gaussian_filter1d
KF,KS,KB=.001682,.00156,.001563
FX=lambda px:(px-432)*KF                      # front view, enlarged crop pixels -> x
BX=lambda px:-(px-416)*KB                     # back view -> x
SY=lambda px:(px-432)*KS                      # side view -> y (depth)
Z=lambda py:(1107-py)*KF
SZ=lambda py:(1196-py)*KS
BZ=lambda py:(1197-py)*KB
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x,float)-a)/(b-a),0,1))
gs=lambda d,w:np.exp(-(np.asarray(d,float)/w)**2)
_p=np.random.default_rng(5).permutation(4096)
def vn(x,y,z=0.,seed=0):
    q=np.stack(np.broadcast_arrays(np.asarray(x,float)+seed*17.3,np.asarray(y,float),np.asarray(z,float)),-1);i=np.floor(q).astype(np.int64);t=q-i;t=t*t*(3-2*t);o=0
    for a in(0,1):
        for b in(0,1):
            for c in(0,1):
                w=np.where(a,t[...,0],1-t[...,0])*np.where(b,t[...,1],1-t[...,1])*np.where(c,t[...,2],1-t[...,2])
                o=o+w*(_p[(_p[(_p[(i[...,0]+a+seed)&4095]+i[...,1]+b)&4095]+i[...,2]+c)&4095]/2047.5-1)
    return o
def fbm(x,y,z=0.,n=4,seed=0): return sum(vn(np.asarray(x)*2**k,np.asarray(y)*2**k,np.asarray(z)*2**k,seed+k)*.5**k for k in range(n))
def segd(px,py,pts):
    """distance from grid to a polyline, and arc position along it"""
    D=np.full(np.shape(px),1e9);S=np.zeros(np.shape(px));l=0
    for a,b in zip(pts[:-1],pts[1:]):
        a=np.array(a,float);b=np.array(b,float);v=b-a;L=np.hypot(*v)+1e-12;t=np.clip(((px-a[0])*v[0]+(py-a[1])*v[1])/L**2,0,1);d=np.hypot(px-a[0]-t*v[0],py-a[1]-t*v[1]);k=d<D;D=np.where(k,d,D);S=np.where(k,l+t*L,S);l+=L
    return D,S
def spline(P,n):
    P=np.asarray(P,float);Q=np.vstack([2*P[0]-P[1],P,2*P[-1]-P[-2]]);u=np.linspace(0,len(P)-1,n);i=np.minimum(u.astype(int),len(P)-2);t=(u-i)[:,None];a,b,c,d=Q[i],Q[i+1],Q[i+2],Q[i+3]
    R=.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3);s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(R,axis=0),axis=1))];q=np.linspace(0,s[-1],n);return np.stack([np.interp(q,s,R[:,k]) for k in range(R.shape[1])],1)
def gnorm(P,wrap=False):
    if wrap: du=np.roll(P,-1,1)-np.roll(P,1,1)
    else: du=np.gradient(P,axis=1)
    dv=np.gradient(P,axis=0);n=np.cross(du,dv);l=np.linalg.norm(n,axis=-1,keepdims=True);return n/np.maximum(l,1e-12)
OUT=[]
def emit(name,V,F,mat,**at): OUT.append((name,np.asarray(V,'f4'),np.asarray(F,'i4'),mat,{k:np.asarray(a,'f4') for k,a in at.items()}))
def sheet(name,P,mat,th=.003,wrap=False,out=None,uv=None,**at):
    """closed sheet from a grid of outer points; `out` is a point the normals must face away from"""
    P=np.asarray(P,float);nv,nu=P.shape[:2];N=gnorm(P,wrap)
    if out is not None and (N*(P-np.asarray(out))).sum(-1).mean()<0: N=-N;flip=True
    else: flip=False
    I=np.arange(nv*nu).reshape(nv,nu);q=lambda I,w:np.stack([I[:-1,:-1],I[:-1,1:],I[1:,1:],I[1:,:-1]],-1).reshape(-1,4) if not w else np.stack([I[:-1],np.roll(I,-1,1)[:-1],np.roll(I,-1,1)[1:],I[1:]],-1).reshape(-1,4)
    A=q(I,wrap);B=q(I+nv*nu,wrap)[:,::-1]
    if wrap: rims=[I[0],I[-1][::-1]];closed=True
    else: rims=[np.r_[I[0],I[1:,-1],I[-1,-2::-1],I[-2:0:-1,0]]];closed=True
    R=[]
    for r in rims: s=np.roll(r,-1);R.append(np.stack([s,r,r+nv*nu,s+nv*nu],1))
    F=np.vstack([A,B]+R); F=F[:,::-1] if flip else F
    V=np.vstack([P.reshape(-1,3),(P-N*th).reshape(-1,3)]);at={k:np.concatenate([np.asarray(a,float).reshape(nv*nu,-1)]*2).squeeze() for k,a in at.items()}
    if uv is not None: at['uvm']=np.concatenate([np.concatenate([np.asarray(uv).reshape(-1,2),np.zeros((nv*nu,1))],1)]*2)
    emit(name,V,F,mat,_g=(nv,nu,wrap,flip),**at);return N
def tube(name,C,r,mat,n=12,closed=False,flat=1.,up=(0,0,1),cap=True):
    C=np.asarray(C,float);T=np.gradient(C,axis=0) if not closed else np.roll(C,-1,0)-np.roll(C,1,0);T/=np.linalg.norm(T,axis=1,keepdims=True);u=np.cross(T,up);u/=np.maximum(np.linalg.norm(u,axis=1,keepdims=True),1e-9);w=np.cross(u,T);r=np.broadcast_to(r,len(C))
    a=np.linspace(0,2*np.pi,n,endpoint=False);P=C[:,None]+(np.cos(a)[None,:,None]*u[:,None]+flat*np.sin(a)[None,:,None]*w[:,None])*r[:,None,None]
    I=np.arange(len(C)*n).reshape(-1,n);J=np.vstack([I,I[:1]]) if closed else I;F=np.stack([J[:-1],J[1:],np.roll(J,-1,1)[1:],np.roll(J,-1,1)[:-1]],-1).reshape(-1,4);V=P.reshape(-1,3)
    if cap and not closed: V=np.vstack([V,C[:1],C[-1:]]);k=len(V);F=np.vstack([F,np.stack([np.roll(I[0],-1),I[0],np.full(n,k-2),np.full(n,k-2)],1),np.stack([I[-1],np.roll(I[-1],-1),np.full(n,k-1),np.full(n,k-1)],1)])
    emit(name,V,F,mat,_t=(len(C),n,closed,bool(cap and not closed)))
def dome(P,N,r,h,mat,name='rivet'):
    """rivets at points P with normals N"""
    P=np.atleast_2d(P);N=np.atleast_2d(N);VV=[];FF=[];k=0;na,nr=14,5
    for p,n in zip(P,N):
        n=n/np.linalg.norm(n);u=np.cross(n,[.3,.5,.8]);u/=np.linalg.norm(u);w=np.cross(n,u);a=np.linspace(0,2*np.pi,na,endpoint=False);e=np.linspace(0,np.pi/2,nr);R=[p+(np.cos(t)*r)*(np.cos(a)[:,None]*u+np.sin(a)[:,None]*w)+n*(np.sin(t)*h-.0005) for t in e];V=np.vstack(R);I=np.arange(na*nr).reshape(nr,na);FF.append(k+np.stack([I[:-1],np.roll(I,-1,1)[:-1],np.roll(I,-1,1)[1:],I[1:]],-1).reshape(-1,4));VV.append(V);k+=len(V)
    emit(name,np.vstack(VV),np.vstack(FF),mat,_d=(len(P),nr,na))
def mirror_from(i0):
    for n,V,F,m,at in list(OUT[i0:]):
        a={k:v.copy() for k,v in at.items()};OUT.append((n+'_R',V*np.array([-1,1,1],'f4'),F[:,::-1].copy(),m,a))
class Field:
    """radius of what is already there around an axis; every new layer is pushed in so the next sits on top"""
    def __init__(s,V,F,A0,A1,front,side,t0=0,t1=1,R=.35,nt=200,na=360,sg=(1.5,1.5)):
        s.A0,s.A1=np.array(A0,float),np.array(A1,float);s.e1,s.e2=np.array(front,float),np.array(side,float);ax=s.A1-s.A0;ax/=np.linalg.norm(ax);s.e1-=ax*(s.e1@ax);s.e1/=np.linalg.norm(s.e1);s.e2-=ax*(s.e2@ax)+s.e1*(s.e2@s.e1);s.e2/=np.linalg.norm(s.e2);s.t0,s.t1,s.nt,s.na=t0,t1,nt,na;s.ax=ax
        b=BVHTree.FromPolygons(V.tolist(),[list(map(int,f)) for f in F]);r=np.full((nt,na),np.nan)
        for i,t in enumerate(np.linspace(t0,t1,nt)):
            c=s.A0+(s.A1-s.A0)*t
            for j in range(na):
                a=j*2*np.pi/na;d=np.cos(a)*s.e1+np.sin(a)*s.e2;h=b.ray_cast((c+d*R).tolist(),(-d).tolist(),R*1.0)
                if h[0] is not None: r[i,j]=R-h[3]
        m=np.isnan(r)
        if m.any():
            from scipy.ndimage import distance_transform_edt as e;ix=e(m,return_indices=True)[1];r=r[ix[0],ix[1]]
        s.r=s.smooth(r,sg)
    def smooth(s,r,sg): return gaussian_filter(r,sg,mode=('nearest','wrap'))
    def at(s,th,t,r=None):
        r=s.r if r is None else r;i=(np.asarray(t,float)-s.t0)/(s.t1-s.t0)*(s.nt-1);j=np.asarray(th,float)/(2*np.pi)*s.na;i,j=np.broadcast_arrays(i,j);sh=i.shape;return map_coordinates(np.c_[r,r[:,:1]],[np.clip(i,0,s.nt-1).ravel(),np.mod(j,s.na).ravel()],order=1).reshape(sh)
    def pos(s,th,t,rad): th=np.asarray(th);return s.A0+(s.A1-s.A0)*np.asarray(t)[...,None]+rad[...,None]*(np.cos(th)[...,None]*s.e1+np.sin(th)[...,None]*s.e2)
    def push(s,th,t,rad,grow=1):
        """raise the field where a layer (grid of th,t,rad) now lies"""
        i=np.round((t-s.t0)/(s.t1-s.t0)*(s.nt-1)).astype(int);j=np.mod(np.round(th/(2*np.pi)*s.na).astype(int),s.na);k=(i>=0)&(i<s.nt);n=s.r.copy();np.maximum.at(n,(i[k],j[k]),rad[k]);s.r=n
def grid(nv,nu): return np.meshgrid(np.linspace(0,1,nv),np.linspace(0,1,nu),indexing='ij')
def edge(u,v,w,h):
    """distance in metres to the border of a grid, given its rough width and height"""
    return np.minimum(np.minimum(u,1-u)*w,np.minimum(v,1-v)*h)
def clip_mesh(V,F,planes,sub=0,smooth=0):
    bm=bmesh.new();vs=[bm.verts.new(v) for v in V.tolist()]
    for f in F: bm.faces.new([vs[i] for i in f])
    for q in planes:
        co,no=q[:2];ok=q[2] if len(q)>2 else (lambda v:True);vv=[v for v in bm.verts if ok(v.co)];sv=set(vv);bmesh.ops.bisect_plane(bm,geom=vv+[e for e in bm.edges if e.verts[0] in sv and e.verts[1] in sv]+[f for f in bm.faces if all(v in sv for v in f.verts)],plane_co=co,plane_no=no,clear_outer=True)
    if sub: bmesh.ops.subdivide_edges(bm,edges=bm.edges[:],cuts=sub,use_grid_fill=True,smooth=1.0)
    for _ in range(smooth): bmesh.ops.smooth_vert(bm,verts=bm.verts[:],factor=.5,use_axis_x=True,use_axis_y=True,use_axis_z=True)
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4]);bm.normal_update();bm.verts.index_update();V=np.array([v.co[:] for v in bm.verts]);N=np.array([v.normal[:] for v in bm.verts]);F=[[v.index for v in f.verts] for f in bm.faces];bm.free()
    return V,np.array([f if len(f)==4 else f+[f[-1]] for f in F]),N
