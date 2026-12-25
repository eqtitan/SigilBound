import ctypes,numpy as np,math
from scipy.ndimage import distance_transform_edt,gaussian_filter,map_coordinates
_l=ctypes.CDLL('./ras.so')
def ras(uv,F,W,H,pad=6):
    """tid,(b1,b2),inside mask; padded by the nearest covered texel"""
    uv=np.ascontiguousarray(uv,'f8');F=np.ascontiguousarray(F,'i4');t=np.full((H,W),-1,'i4');b=np.zeros((H,W,2),'f4');P=lambda a:a.ctypes.data_as(ctypes.c_void_p)
    _l.ras(P(uv),P(F),len(F),W,H,P(t),P(b));m=t>=0
    if pad:
        d,(iy,ix)=distance_transform_edt(~m,return_indices=True);k=(d<=pad)&~m;t[k]=t[iy[k],ix[k]];b[k]=b[iy[k],ix[k]]
    return t,b,m
def interp(A,F,t,b,m):
    f=F[t[m]];q=b[m];return A[f[:,0]]*(1-q[:,:1]-q[:,1:])+A[f[:,1]]*q[:,:1]+A[f[:,2]]*q[:,1:]
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x,float)-a)/(b-a),0,1))
bump=lambda x,c,w:np.exp(-((np.asarray(x,float)-c)/w)**2)
def normals(V,F):
    _,inv=np.unique(np.asarray(V).round(5),axis=0,return_inverse=True);inv=inv.ravel();n=np.zeros((inv.max()+1,3));c=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]])
    for k in range(3):np.add.at(n,inv[F[:,k]],c)
    n=n[inv];l=np.linalg.norm(n,axis=1,keepdims=True);n=np.where(l>1e-14,n/np.maximum(l,1e-20),[0,1.,0]);return n
_perm=np.random.default_rng(5).permutation(4096)
def vnoise(P,f,seed=0):
    """smooth value noise in 3D, -1..1"""
    q=np.asarray(P)*f+seed*17.3;i=np.floor(q).astype(np.int64);t=q-i;t=t*t*(3-2*t);o=0
    val=lambda a,b,c:_perm[(_perm[(_perm[(a+seed)&4095]+b)&4095]+c)&4095]/2047.5-1
    for dx in(0,1):
        for dy in(0,1):
            for dz in(0,1):
                w=(t[...,0] if dx else 1-t[...,0])*(t[...,1] if dy else 1-t[...,1])*(t[...,2] if dz else 1-t[...,2]);o=o+w*val(i[...,0]+dx,i[...,1]+dy,i[...,2]+dz)
    return o
def fbm(P,f,n=4,seed=0): return sum(vnoise(P,f*2**k,seed+k)*.5**k for k in range(n))
