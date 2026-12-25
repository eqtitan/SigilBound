import numpy as np
def seg_d(px,py,pts):
    """distance to a polyline, and length along it"""
    pts=np.array(pts,float);best=np.full(px.shape,1e9);al=np.zeros(px.shape);s=0
    for a,c in zip(pts[:-1],pts[1:]):
        v=c-a;l=np.hypot(*v);t=np.clip(((px-a[0])*v[0]+(py-a[1])*v[1])/l**2,0,1);d=np.hypot(px-a[0]-t*v[0],py-a[1]-t*v[1]);m=d<best;best=np.where(m,d,best);al=np.where(m,s+t*l,al);s+=l
    return best,al
