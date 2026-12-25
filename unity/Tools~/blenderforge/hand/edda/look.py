"""quick look: python look.py OUT.jpg MODEL.pkl|GLB [clip:u ...]  flat colours by material, back faces culled as in the game"""
from lib import *
import pickle
from PIL import Image
COL=dict(wool=(120,28,36),steel=(150,150,150),steelw=(140,138,134),brass=(176,140,70),brassd=(150,110,60),leather=(92,56,38),redleather=(120,50,40),trouser=(78,62,48),bone=(210,190,150),rubber=(40,38,36),dark=(20,20,20),skin=(214,160,130),hair=(190,160,110),eye=(230,230,230))
def shade(V,F,N,C,az,el=6,w=520,h=900,c=(0,.92,0),span=1.95,UV=None,tex=None):
    a,e=np.radians(az),np.radians(el);d=np.array([np.sin(a)*np.cos(e),np.sin(e),np.cos(a)*np.cos(e)]);r=np.array([np.cos(a),0,-np.sin(a)]);u=np.cross(d,r);k=h/span;Q=V-np.array(c);P=np.stack([Q@r*k+w/2,h/2-Q@u*k,Q@d],-1);t,z,b=depth(P,F[:,[0,2,1]],w,h);b=b[...,::-1];m=t>=0;im=np.full((h,w,3),232.)
    n=interp(N,F,t,b);n/=np.linalg.norm(n,axis=-1,keepdims=True)+1e-9;L=np.array([.4,.6,.7]);L=L/np.linalg.norm(L);l=.38+.62*np.clip(n@(L[0]*r+L[1]*np.array([0,1,0])+L[2]*d),0,1)
    if tex is not None:
        q=interp(UV,F,t,b);S=tex.shape[0];col=tex[np.clip((q[...,1]*S).astype(int),0,S-1),np.clip((q[...,0]*S).astype(int),0,S-1)].astype(float)
    else: col=np.zeros((h,w,3));col[m]=C[t[m]]
    im[m]=np.clip(col[m]*l[m][:,None]*1.1,0,255);return im.astype('u1')
def pose(b,C,clip,u): return b.mats(C,clip,u)
if __name__=='__main__':
    dst,src=sys.argv[1:3];b,parts,_=pickle.load(open(src,'rb'));o=0;V,N,R,RN,J,Q,F,C=[],[],[],[],[],[],[],[]
    for p in parts: V.append(p['V']);N.append(p['N']);R.append(p['R']);RN.append(p['RN']);J.append(p['J']);Q.append(p['W']);F.append(p['F']+o);C.append(np.tile(COL.get(p['mat'],(200,0,200)),(len(p['F']),1)));o+=len(p['V'])
    V,N,R,RN,J,Q,F,C=map(np.concatenate,(V,N,R,RN,J,Q,F,C));ims=[]
    for s in sys.argv[3:]:
        if s=='sculpt': v,n=V,N
        elif s=='rest': v,n=R,RN
        else: c,u=s.split(':');CL=globals().setdefault('CL',g.Clips(BF+'/../models/ubc_anims.glb'));M=pose(b,CL,c,float(u));v=skin(M,R,J,Q);M0=M.copy();M0[:,:3,3]=0;n=skin(M0,RN,J,Q)
        ims.append(np.vstack([shade(v,F,n,C,a,c=(0,.92,0) if s!='rest' else (0,.92,0),w=520 if s!='rest' else 900) for a in((25,205))]))
    Image.fromarray(np.hstack(ims)).save(dst,quality=88)
