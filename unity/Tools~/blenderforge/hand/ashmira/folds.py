"""cloth that is longer than the limb inside it: gloves, boots and bodice buckle into real folds. Each is a tube of cloth solved on her own arm,
leg or waist (position-based, collides with the limb), and kept as a map of how far it stands off the skin: folds.npz, height in metres over (angle, length)"""
import pickle,numpy as np;from scipy.ndimage import gaussian_filter,map_coordinates;from lib import *
b=pickle.load(open('body.pkl','rb'));V=b['P0'] if 'P0' in b else b['V'];jn=b['jn'];X={n:b['B'][i][:3,3] for i,n in enumerate(jn)};nm=np.array(jn)[b['W'].argmax(1)]
def profile(P,ctr,na,ns,s0,s1):
    """radius of the limb over angle and length. P: (s, y, z) points; ctr(s)->(y,z)"""
    a=np.arctan2(P[:,1]-ctr(P[:,0])[0],P[:,2]-ctr(P[:,0])[1]);r=np.hypot(P[:,1]-ctr(P[:,0])[0],P[:,2]-ctr(P[:,0])[1]);n=np.zeros((ns,na));w=np.zeros((ns,na))
    i=((P[:,0]-s0)/(s1-s0)*(ns-1)).round().astype(int);j=((a/(2*np.pi))%1*na).astype(int)%na;k=(i>=0)&(i<ns);np.add.at(n,(i[k],j[k]),r[k]);np.add.at(w,(i[k],j[k]),1);f=lambda q:gaussian_filter(q,(4,4),mode=('nearest','wrap'));R=f(n);q=f(w)
    for s in(8,16,40):m=q<1e-3;R=np.where(m,gaussian_filter(n,(s,s),mode=('nearest','wrap')),R);q=np.where(m,gaussian_filter(w,(s,s),mode=('nearest','wrap')),q)
    return gaussian_filter(R/np.maximum(q,1e-12),(3,3),mode=('nearest','wrap'))
def sim(R,ds,extra,girth=1.015,steps=260,it=14,th=.0012,bend=.12,seed=1,lim=.011,push=0.):
    ns,na=R.shape;da=2*np.pi/na;a=np.arange(na)*da;rg=np.random.default_rng(seed);L=np.arange(ns)*ds
    r0=R+th+.0012+.0010*gaussian_filter(rg.standard_normal((ns,na)),(4,6),mode=('nearest','wrap'))*8
    P=np.stack([np.broadcast_to(L[:,None],(ns,na)),r0*np.sin(a),r0*np.cos(a)],-1);Q=P.copy();e=np.broadcast_to(extra,(ns,na))
    H=lambda k:np.roll(P,-k,1)
    base_=np.stack([np.broadcast_to(L[:,None],(ns,na)),(R+th)*np.sin(a),(R+th)*np.cos(a)],-1);lv=np.linalg.norm(np.diff(base_,axis=0),axis=-1)*(1+(e[1:]+e[:-1])/2);lh=np.linalg.norm(np.roll(base_,-1,1)-base_,axis=-1)*girth;ld=np.sqrt(lv**2+((lh[1:]+lh[:-1])/2)**2);bv=np.linalg.norm(base_[4:]-base_[:-4],axis=-1);l4=lv[:-3]+lv[1:-2]+lv[2:-1]+lv[3:];bh=np.linalg.norm(np.roll(base_,-4,1)-base_,axis=-1)*girth
    def con(A,B,l,k,ineq=0):
        d=B-A;q=np.linalg.norm(d,axis=-1,keepdims=True);f=k*(q-l[...,None])/np.maximum(q,1e-9)*.5
        return f*d
    for t in range(steps):
        v=(P-Q)*(.93 if t<steps*.75 else .80);Q=P.copy();P=P+v
        for i in range(it):
            C=np.zeros_like(P);n=np.zeros((ns,na,1))
            c=con(P[:-1],P[1:],lv,1.);C[:-1]+=c;C[1:]-=c;n[:-1]+=1;n[1:]+=1
            Pr=np.roll(P,-1,1);c=con(P,Pr,lh,1.);C+=c;C-=np.roll(c,1,1);n+=2
            c=con(P[:-1],Pr[1:],ld,.7);C[:-1]+=c;C[1:]-=np.roll(c,1,1);c=con(Pr[:-1],P[1:],ld,.7);C[:-1]+=np.roll(c,1,1);C[1:]-=c;n+=2.8
            c=con(P[:-4],P[4:],l4,bend);C[:-4]+=c;C[4:]-=c;n+=2*bend;P4=np.roll(P,-4,1);c=con(P,P4,bh,bend);C+=c;C-=np.roll(c,4,1);n+=2*bend
            P=P+1.5*C/n
            if i%2 or i==it-1:
                rr=np.hypot(P[...,1],P[...,2]);aa=np.arctan2(P[...,1],P[...,2]);lo=map_coordinates(R,[np.clip(P[...,0]/ds,0,ns-1),(aa/da)%na],order=1,mode='grid-wrap')+th;q=np.clip(rr,lo,lo+lim);P[...,1:]*=(q/np.maximum(rr,1e-9))[...,None]
                P[:2]=base_[:2];P[-2:]=base_[-2:]
    rr=np.hypot(P[...,1],P[...,2]);aa=np.arctan2(P[...,1],P[...,2]);lo=map_coordinates(R,[np.clip(P[...,0]/ds,0,ns-1),(aa/da)%na],order=1,mode='grid-wrap');h=rr-lo-th
    # back on the regular grid
    from scipy.interpolate import griddata
    ps=np.c_[(P[...,0]/ds).ravel(),((aa/da)%na).ravel()];hh=h.ravel();ps=np.r_[ps,ps-[0,na],ps+[0,na]];hh=np.r_[hh,hh,hh];k=(ps[:,1]>-8)&(ps[:,1]<na+8);gi,gj=np.mgrid[:ns,:na];o=griddata(ps[k],hh[k],(gi,gj),method='linear');return np.nan_to_num(o)
def limb():
    out={}
    # the left glove: along x from its top to the knuckles
    k=np.array([x.startswith(('upperarm','lowerarm','hand')) for x in nm])&(V[:,0]>.2);P=V[k];el,wr=X['lowerarm_l'][0],X['hand_l'][0];s0,s1=.245,wr+.055;c0=lambda s:(np.interp(s,*cl[0]),np.interp(s,*cl[1]))
    xs=np.linspace(s0,s1,24);cy=[];cz=[]
    for x in xs:q=P[np.abs(P[:,0]-x)<.014];cy.append((q[:,1].min()+q[:,1].max())/2);cz.append((q[:,2].min()+q[:,2].max())/2)
    cl=((xs,gf1(cy)),(xs,gf1(cz)));ds=.0016;ns=int((s1-s0)/ds)+1;na=168;R=profile(P[:,[0,1,2]],c0,na,ns,s0,s0+ds*(ns-1));s=s0+np.arange(ns)*ds;a=np.arange(na)*2*np.pi/na
    inner=.5+.5*np.cos(a-0.0)                                   # the crook of the elbow looks forward (+z)
    ex=(.035+.30*bump(s,el,.045)[:,None]*(.35+.65*inner)+.24*bump(s,wr-.012,.030)[:,None]*(.8+.2*inner)+.07*bump(s,(el+wr)/2,.07)[:,None])*(sm(s0+.02,s0+.07,s)*sm(s1-.004,s1-.03,s))[:,None]
    h=sim(R,ds,ex,girth=1.02,seed=3);out['glove']=dict(h=h,s0=s0,ds=ds,cl=cl);print('glove',h.max(),h.std())
    # the left boot: down the leg from its top to the ankle, s = -y
    k=np.array([x.startswith(('thigh_l','calf_l','foot_l','thigh_twist_01_l','calf_twist_01_l')) for x in nm])&(V[:,0]>.01);P=np.c_[-V[k][:,1],V[k][:,0],V[k][:,2]];kn=X['calf_l'][1];an=X['foot_l'][1];s0,s1=-.80,-(V[:,1].min()+.085);xs=np.linspace(s0,s1,26);cy=[];cz=[]
    for x in xs:q=P[np.abs(P[:,0]-x)<.018];cy.append((q[:,1].min()+q[:,1].max())/2);cz.append((q[:,2].min()+q[:,2].max())/2)
    cl2=((xs,gf1(cy)),(xs,gf1(cz)));c1=lambda s:(np.interp(s,*cl2[0]),np.interp(s,*cl2[1]));ds=.0021;ns=int((s1-s0)/ds)+1;na=200;R=profile(P,c1,na,ns,s0,s0+ds*(ns-1));s=s0+np.arange(ns)*ds;a=np.arange(na)*2*np.pi/na
    back=.5-.5*np.cos(a);ex=(.022+.24*bump(-s,kn,.055)[:,None]*(.12+.88*back)+.26*bump(-s,an+.045,.050)[:,None]+.05*bump(-s,(kn+an)/2,.08)[:,None])*(sm(s0,s0+.05,s)*sm(s1,s1-.02,s))[:,None]
    h=sim(R,ds,ex,girth=1.02,seed=5,lim=.013);out['boot']=dict(h=h,s0=s0,ds=ds,cl=cl2);print('boot',h.max(),h.std())
    # the bodice and the seat: a stiffer cloth, pulled in at the waist; it creases between the bones of the corset
    k=np.array([x.startswith(('spine','pelvis','clav')) for x in nm])&(np.abs(V[:,0])<.21);P=np.c_[-V[k][:,1],V[k][:,0],V[k][:,2]];s0,s1=-1.45,-.93;zc=lambda s:(0*s,np.interp(-s,[.93,1.05,1.2,1.4,1.45],[-.03,-.03,-.005,-.02,-.03]));ds=.0021;ns=int((s1-s0)/ds)+1;na=360;R=profile(P,zc,na,ns,s0,s0+ds*(ns-1));s=s0+np.arange(ns)*ds
    ex=(.012+.085*bump(-s,1.155,.040)+.05*bump(-s,1.245,.022)+.05*bump(-s,1.01,.035))[:,None]*(sm(s0,s0+.06,s)*sm(s1,s1-.03,s))[:,None];h=sim(R,ds,ex*np.ones((1,na)),girth=1.006,seed=7,lim=.006,steps=200);out['torso']=dict(h=h,s0=s0,ds=ds,cl=None);print('torso',h.max(),h.std())
    return out
def gf1(q):
    from scipy.ndimage import gaussian_filter1d as g;return g(np.array(q),1.5,mode='nearest')
def at(D,P,kind):
    """fold height at points of her body"""
    if kind=='glove':s=np.abs(P[:,0]);y,z=P[:,1],P[:,2]
    elif kind=='boot':s=-P[:,1];y,z=np.abs(P[:,0]),P[:,2]
    else:s=-P[:,1];y,z=P[:,0],P[:,2]
    if D['cl'] is None:cy,cz=0*s,np.interp(-s,[.93,1.05,1.2,1.4,1.45],[-.03,-.03,-.005,-.02,-.03])
    else:cy,cz=np.interp(s,*D['cl'][0]),np.interp(s,*D['cl'][1])
    h=D['h'];ns,na=h.shape;a=np.arctan2(y-cy,z-cz)/(2*np.pi)%1*na;i=(s-D['s0'])/D['ds'];o=(i>=0)&(i<=ns-1);H=np.pad(h,((0,0),(3,3)),mode='wrap');return map_coordinates(H,[np.clip(i,0,ns-1),a+3],order=1)*o
if __name__=='__main__':
    o=limb();pickle.dump(o,open('folds.pkl','wb'));from PIL import Image
    ims=[]
    for k,d in o.items():
        h=gaussian_filter(d['h'],.6);gy,gx=np.gradient(h,d['ds']);l=1/np.sqrt(1+gx**2+gy**2);I=np.clip(.5+.45*(gy*.8-gx*.5)*l*1.3,0,1);ims.append(Image.fromarray((I*255).astype('u1')).resize((h.shape[1]*3,h.shape[0]*3)))
    W=sum(i.width+8 for i in ims);O=Image.new('L',(W,max(i.height for i in ims)));x=0
    for i in ims:O.paste(i,(x,0));x+=i.width+8
    O.save('t.jpg',quality=88)
