"""colour of the face, measured from the three head pictures (facetex.npz: evened pictures, masks and fitted cameras). sample(P,N): colour and trust per point"""
import numpy as np
from paths import SRC
def camf(p,P,cc):
    y,t,r,s,tx,ty=p;Q=P-cc;c,q=np.cos(y),np.sin(y);u=Q[:,0]*c+Q[:,1]*q;dp=-Q[:,0]*q+Q[:,1]*c;v=Q[:,2];ct,st=np.cos(t),np.sin(t);v,dp=v*ct-dp*st,v*st+dp*ct;f=s/(1+dp/2.2);u,v=u*f,v*f;return np.stack([tx+u*np.cos(r)-v*np.sin(r),ty-(u*np.sin(r)+v*np.cos(r))],1)
def sample(P,N):
    from scipy.ndimage import map_coordinates as mc,gaussian_filter
    t=np.load(SRC+'facetex.npz');cc=t['cc'];acc=np.zeros((len(P),3));W=np.zeros(len(P));ez=1.6265
    for n,mir in(('front',0),('q',0),('side',0),('q',1),('side',1)):
        Q=P*[-1,1,1] if mir else P;NN=N*[-1,1,1] if mir else N;p=t[n+'_cam'];uv=camf(p,Q,cc);G=uv/16
        uv=uv+np.stack([mc(t[n+'_warp'][...,c],[G[:,1],G[:,0]],order=1,mode='nearest') for c in(0,1)],1);im=t[n+'_clean' if mir else n];co=[uv[:,1],uv[:,0]]
        c=np.stack([(mc(im[...,k].astype('f4'),co,order=1,mode='nearest')/255)**2 for k in range(3)],1);m=mc(t[n+'_m'].astype('f4'),co,order=1,mode='constant')
        a,b_=p[0],p[1];vd=np.array([np.sin(a)*np.cos(b_),-np.cos(a)*np.cos(b_),np.sin(b_)]);f=(NN@vd).clip(0,1);w=m*np.clip((f-.22)/.5,0,1)**2*f**3
        w*=np.clip(Q[:,0]/.012+.5,0,1) if n!='front' else 14.*np.clip((.066-np.abs(P[:,0]))/.018,0.02,1)
        w*=np.clip((N[:,2]+.80)/.30,0,1);w*=(P[:,1]<.03)&(P[:,2]>1.49);acc+=c*w[:,None];W+=w
    return acc/(W[:,None]+1e-9),np.clip(W/.12,0,1)
