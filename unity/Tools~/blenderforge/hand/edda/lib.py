"""small shared tools: the sculpt's folder, its axes, a triangle rasterizer (C, built on first use)"""
import sys,os,ctypes,subprocess,numpy as np
HERE=os.path.dirname(os.path.abspath(__file__));HAND=os.path.dirname(HERE);BF=os.path.dirname(HAND)
for p in(BF,HAND,HERE+'/sculpt'):
    if p not in sys.path: sys.path.insert(0,p)
from paths import W,MH,SRC
import glb_io as g
from scipy.ndimage import distance_transform_edt
G=lambda P:np.stack([P[...,0],P[...,2],-P[...,1]],-1)          # sculpt (z up, front -y) -> game (y up, front z)
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x,float)-a)/(b-a),0,1))
_so=W+'/ras.so'
if not os.path.exists(_so) or os.path.getmtime(_so)<os.path.getmtime(HERE+'/ras.c'): subprocess.check_call(['cc','-O2','-shared','-fPIC','-o',_so,HERE+'/ras.c','-lm'])
_l=ctypes.CDLL(_so);_p=lambda a:a.ctypes.data_as(ctypes.c_void_p)
def depth(P,F,w,h):
    """P: x,y in pixels, z towards the eye. Which triangle is in front at each pixel, only those that face the eye"""
    P=np.ascontiguousarray(P,'f8');F=np.ascontiguousarray(F,'i4');t=np.full((h,w),-1,'i4');z=np.full((h,w),-1e9,'f4');b=np.zeros((h,w,2),'f4');_l.zras(_p(P),_p(F),len(F),w,h,_p(t),_p(z),_p(b));return t,z,b
def uvras(uv,F,w,h,pad=6):
    uv=np.ascontiguousarray(uv,'f8');F=np.ascontiguousarray(F,'i4');t=np.full((h,w),-1,'i4');b=np.zeros((h,w,2),'f4');_l.uras(_p(uv),_p(F),len(F),w,h,_p(t),_p(b));m=t>=0
    if pad: d,(iy,ix)=distance_transform_edt(~m,return_indices=True);k=(d<=pad)&~m;t[k]=t[iy[k],ix[k]];b[k]=b[iy[k],ix[k]]
    return t,b,m
def interp(A,F,t,b):
    k=t>=0;f=F[t[k]];q=b[k];o=np.zeros(t.shape+A.shape[1:]);o[k]=A[f[:,0]]*(1-q[:,:1]-q[:,1:])+A[f[:,1]]*q[:,:1]+A[f[:,2]]*q[:,1:];return o
def skin(M,V,J,W_):
    o=np.zeros_like(V)
    for k in range(J.shape[1]): m=M[J[:,k]];o+=W_[:,k:k+1]*(np.einsum('nij,nj->ni',m[:,:3,:3],V)+m[:,:3,3])
    return o
def top4(w):
    J=np.argsort(-w,1)[:,:4];q=np.take_along_axis(w,J,1);q=np.where(q<.012,0,q);q/=q.sum(1,keepdims=True);return np.where(q>0,J,0),q
def simplify(V,N,F,n):
    """meshopt, through models/simplify-parts.mjs"""
    d=W+f'/s{os.getpid()}';os.makedirs(d+'/bt',exist_ok=True);np.ascontiguousarray(F,'<u4').tofile(d+'/bt/i.bin');np.c_[V,N].astype('<f4').tofile(d+'/bt/v.bin');r=subprocess.run(['node',BF+'/../models/simplify-parts.mjs',str(n)],cwd=d,capture_output=True,text=True);assert r.returncode==0,r.stderr;print('  simplify',len(F),'->',r.stdout.strip());return np.fromfile(d+'/bt/o.bin','<u4').reshape(-1,3).astype(int)
