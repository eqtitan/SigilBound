"""Her right hand in the mesh twice: closed round the pomegranate on acc_form1, a fist round the seed-blade on acc_form2 (the bones the game
hides for the form not shown), so the grip holds in every clip. The fingers are bent about their own joints until they lie on the item."""
import numpy as np,pickle
from scipy.optimize import least_squares
from scipy.spatial.transform import Rotation as Ro
FG=('index','middle','ring','pinky');RAD=dict(index=.0083,middle=.0086,ring=.0082,pinky=.0072,thumb=.0095)
def rot(axis,a):return Ro.from_rotvec(np.asarray(axis)/np.linalg.norm(axis)*a).as_matrix()
def solve(jn,B,f,dist,x0,lo,hi,reg):
    """bend finger f; dist(P) = distance of points from the item's skin. Returns the 4x4 of each joint, relative to rest"""
    ids=[jn.index(f'{f}_0{i}_r') for i in(1,2,3)];P=[B[i][:3,3] for i in ids]+[B[jn.index(f'{f}_04_leaf_r')][:3,3]]
    d=(P[3]-P[0])/np.linalg.norm(P[3]-P[0]);pal=np.array([0,-1.,0]) if f!='thumb' else np.array([-.45,-.35,-.82]);pal=pal-d*(pal@d);pal/=np.linalg.norm(pal);fx=np.cross(d,pal);sp=pal
    def pose(q):
        M=np.eye(4);out=[]
        for k in range(3):
            R=rot(fx,q[k])
            if k==0:R=R@rot(sp,q[3])
            p=P[k];L=np.eye(4);L[:3,:3]=R;L[:3,3]=p-R@p;M=M@L;out.append(M.copy())
        return out
    def cost(q):
        Ms=pose(q);r=[]
        for k in range(3):
            for t in(.35,.7,1.):
                x=P[k]+(P[k+1]-P[k])*t;x=Ms[k][:3,:3]@x+Ms[k][:3,3];e=dist(x)-RAD[f]+.0012;r.append(e*400*(1. if e>0 else 2.5))
        return np.r_[r,reg*(q-np.array(x0))]
    s=least_squares(cost,x0,bounds=(lo,hi));Ms=pose(s.x);gap=[]
    for k in range(3):x=P[k]+(P[k+1]-P[k])*1.;x=Ms[k][:3,:3]@x+Ms[k][:3,3];gap.append(round(float(dist(x)-RAD[f])*1000,1))
    print(f,'deg',np.degrees(s.x).round(),'gap mm at the joints',gap);return dict(zip(ids,Ms))
def bend(b,V,W,sel,G):
    M=np.tile(np.eye(4),(W.shape[1],1,1))
    for i,m in G.items():M[i]=m
    for f in FG+('thumb',):M[b['jn'].index(f'{f}_04_leaf_r')]=M[b['jn'].index(f'{f}_03_r')]
    A=np.einsum('vj,jab->vab',W[sel],M);return np.einsum('vab,vb->va',A,np.c_[V[sel],np.ones(sel.sum())])[:,:3]
def apply(parts,b):
    from lib import normals
    jn,B=b['jn'],b['B'];D=np.pi/180;by={p['name']:p for p in parts};bd=by['body'];V=bd['V'];W=np.asarray(bd['W']);fr,bl=by['pomegranate'],by['blade'];nj=len(jn)
    hd=np.array([n.endswith('_r') and n.startswith(('hand','index','middle','ring','pinky','thumb')) for n in jn]);on=W[:,:nj][:,hd].sum(1)>.5;pl=on&(np.abs(V[:,0]+.715)<.02)&(np.abs(V[:,2]+.05)<.02)&(bd['N'][:,1]<-.5);py=np.median(V[pl][:,1]);print('palm y',py.round(4))
    # ---- the fruit into the palm, toward the thumb so that the open fingers leave its cut side in view
    # crumbs that float beside the blade go
    import base;g=base.g;cc=np.unique(g.components(bl['F'],g.weld(bl['V'])),return_inverse=True)[1];n=np.bincount(cc[bl['F'][:,0]] if len(cc)==len(bl['V']) else cc);big=n>=.02*n.sum();kf=big[(cc[bl['F'][:,0]] if len(cc)==len(bl['V']) else cc)];print('blade pieces',n);bl=dict(bl,F=bl['F'][kf])
    c=(fr['V'].max(0)+fr['V'].min(0))/2;S=1.;Q=(fr['V']-c)*S;R=np.percentile(np.linalg.norm(Q,axis=1),55);C=np.array([-.735,py-R+.004,-.022]);fr=dict(fr,V=Q+C);sph=lambda x:np.linalg.norm(x-C)-R;print('fruit radius',R.round(4))
    G1={}
    for f in FG:G1.update(solve(jn,B,f,sph,[30*D,30*D,20*D,0],[-5*D,2*D,2*D,-16*D],[95*D,95*D,70*D,16*D],.25))
    G1.update(solve(jn,B,'thumb',sph,[5*D,10*D,15*D,0],[-35*D,0,0,-45*D],[60*D,60*D,70*D,45*D],.15))
    # ---- the handle across the finger roots
    u,s,vt=np.linalg.svd(bl['V']-bl['V'].mean(0),full_matrices=False);ax=vt[0]*np.sign(vt[0][2]);h=(bl['V']-bl['V'].mean(0))@ax;k=(h<-.175)&(h>-.24);hc=bl['V'][k].mean(0);rh=np.percentile(np.linalg.norm(np.cross(bl['V'][k]-hc,ax),axis=1),60);T=np.array([-.728,py-rh+.002,-.050]);bl=dict(bl,V=bl['V']+T-hc);cyl=lambda x:np.linalg.norm(np.cross(x-T,ax))-rh;print('handle radius',rh.round(4),'moved',(T-hc).round(3))
    G2={}
    for f in FG:G2.update(solve(jn,B,f,cyl,[70*D,85*D,45*D,0],[0,20*D,10*D,-8*D],[100*D,110*D,80*D,8*D],.05))
    G2.update(solve(jn,B,'thumb',cyl,[20*D,30*D,30*D,0],[-20*D,0,0,-45*D],[70*D,70*D,80*D,45*D],.08))
    V1=V.copy();V2=V.copy();V1[on]=bend(b,V,W,on,G1);V2[on]=bend(b,V,W,on,G2);mv=np.maximum(np.abs(V1-V).max(1),np.abs(V2-V).max(1))>.00005;far=on&((V[:,0]<B[jn.index('hand_r')][0,3]-.045)|mv);F=bd['F'];t=far[F].any(1);ids=np.where(far)[0];new=np.full(len(V),-1);new[ids]=len(V)+np.arange(len(ids));F2=np.where(far[F[t]],new[F[t]],F[t])
    print('moved behind the cut mm',(np.abs(V1-V)[on&~far].max()*1000).round(2));W=np.c_[W,np.zeros((len(W),nj+27-W.shape[1]))]
    W1=W.copy();W1[far]=0;W1[far,nj+25]=1;Wn=np.zeros((len(ids),nj+27));Wn[:,nj+26]=1;Va=V.copy();Va[far]=V1[far]
    N1=normals(Va,F);tmp=V.copy();tmp[far]=V2[far];N2=normals(tmp,F);Na=bd['N'].copy();Na[on]=N1[on]
    # the skin the wrist and the knuckles show is unchanged: keep the smooth seam at the cut
    bd=dict(bd,V=np.r_[Va,V2[ids]],N=np.r_[Na,N2[ids]],F=np.r_[F,F2],UV=np.r_[bd['UV'],bd['UV'][ids]],W=np.r_[W1,Wn],suit=np.r_[bd['suit'],bd['suit'][ids]]);bd['form2']=np.r_[np.zeros(len(V),bool),np.ones(len(ids),bool)]
    return [bd if p['name']=='body' else fr if p['name']=='pomegranate' else bl if p['name']=='blade' else p for p in parts]
if __name__=='__main__':
    M=pickle.load(open('model.pkl','rb'))['parts'];b=pickle.load(open('body.pkl','rb'));M=apply(M,b);import rend as r;from PIL import Image
    o=Image.new('RGB',(2100,1400))
    for j,(it,ot) in enumerate((('pomegranate',0),('blade',1))):
        r.reset();r.studio(k=1.,tgt=(-.75,1.48,-.03));m=r.material('all',tex='albedo.png',nrm='normal.png',mat='mat.png')
        for p in M:
            if p['name']==it:r.mesh(p['name'],p['V'],p['F'],N=p['N'],UV=p['UV'],mat=m)
            if p['name']=='body':
                f2=p['form2'];nj=len(b['jn']);hid=p['W'][:,nj+26-j]>.5;F=p['F'][~hid[p['F']].any(1)];r.mesh('b',p['V'],F,N=p['N'],UV=p['UV'],mat=m)
        for i,e in enumerate([(-.75,1.2,.7),(-.95,.85,.1),(-1.25,1.5,.35)]):r.shot('h.png',e,(-.75,1.45,-.03),.34,700,700,12);o.paste(Image.open('h.png').convert('RGB'),(700*i,700*j))
    o.save('t.jpg',quality=88)
