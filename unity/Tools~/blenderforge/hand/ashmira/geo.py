import os;BT=bool(os.environ.get('BATTLE'))
"""every other piece of her: horns, hair, cloak, clasps, boots, eyes, lashes, piping, props. Each part: V,N,F,UV (0..1 in its own sheet),W (n x 65), sheet"""
import pickle,numpy as np,base;from lib import *;from scipy.spatial import cKDTree;from scipy.interpolate import CubicSpline
import suit
b=pickle.load(open('body.pkl','rb'));jn=b['jn'];X={n:b['B'][i][:3,3] for i,n in enumerate(jn)};nj=len(jn);V0,F0,W0=b['V'],b['F'],b['W'];N0=normals(V0,F0);rng=np.random.default_rng(12)
def one(n,name):w=np.zeros((n,nj));w[:,jn.index(name)]=1;return w
def grid(P,U=None,closed=False,flip=False):
    n,m=P.shape[:2];i=np.arange(n*m).reshape(n,m);a,b_,c,e=[q.ravel() for q in(i[:-1,:-1],i[:-1,1:],i[1:,1:],i[1:,:-1])];F=np.r_[np.c_[a,b_,c],np.c_[a,c,e]]
    if flip:F=F[:,::-1]
    if U is None:u,v=np.meshgrid(np.linspace(0,1,m),np.linspace(0,1,n));U=np.stack([u,v],-1)
    return P.reshape(-1,3),F,np.asarray(U).reshape(-1,2)
def frames(C,up0):
    T=np.gradient(C,axis=0);T/=np.linalg.norm(T,axis=1,keepdims=True);A=np.zeros_like(C);u=up0-T[0]*(up0@T[0]);u/=np.linalg.norm(u)
    for i in range(len(C)):u=u-T[i]*(u@T[i]);u/=np.linalg.norm(u);A[i]=u
    return T,A,np.cross(T,A)
def tube(C,r,k=8,up=(0,0,1.),prof=None,vs=None,cap=True):
    C=np.asarray(C,float);T,A,B=frames(C,np.asarray(up,float));a=np.linspace(0,2*np.pi,k+1);r=np.broadcast_to(np.asarray(r,float),(len(C),));rr=r[:,None]*(prof if prof is not None else 1)*np.ones(k+1);P=C[:,None]+rr[...,None]*(np.cos(a)[None,:,None]*A[:,None]+np.sin(a)[None,:,None]*B[:,None]);U=None
    if vs is not None:U=np.stack(np.broadcast_arrays(np.linspace(0,1,k+1)[None],np.asarray(vs)[:,None]),-1)
    V,F,U=grid(P,U)
    n=normals(V,F)
    if ((V-np.repeat(C,k+1,0))*n).sum()<0:F=F[:,::-1];n=-n
    return V,F,U,n
class Parts:
    def __init__(s):s.L=[]
    def add(s,name,V,F,U,W,sheet,N=None):s.L.append(dict(name=name,V=V,F=np.asarray(F),UV=np.asarray(U,float),W=W,sheet=sheet,N=normals(V,F) if N is None else N))
P_=Parts();add=P_.add
# ---------------------------------------------------------------- eyes and lashes
def eyes():
    e,_=b['eyes'];out=[]
    for sd in(1,-1):
        q=e[e[:,0]*sd>0];c=base.ff.least_squares(lambda t:np.linalg.norm(q-t[:3],axis=1)-t[3],[*q.mean(0),.016]).x;out.append(c)
    return out
EY=eyes()
def fit_lids():
    """the lids lie on the balls after subdivision"""
    V=V0
    for c in EY:
        d=V-c[:3];r=np.linalg.norm(d,axis=1);k=(r<c[3]+.0009)&(d[:,2]>.0)&(r>.004);V[k]=c[:3]+d[k]/r[k][:,None]*(c[3]+.0009)
import geo_lids;V0[:]=geo_lids.fit(b);N0=normals(V0,F0)
for sd,c in zip((1,-1),EY):
    gz=np.array([sd*.03,-.02,1.]);gz/=np.linalg.norm(gz);r_=np.linspace(0,1,13)**.9;a=np.linspace(0,2*np.pi,33);R=c[3]
    e1=np.cross([0,1,0],gz);e1/=np.linalg.norm(e1);e2=np.cross(gz,e1);th=r_*1.45;cb=.0011*sm(.46,.0,th)          # a slight cornea
    P=c[:3]+((R+cb)*np.cos(th))[:,None,None]*gz+((R+cb)*np.sin(th))[:,None,None]*(np.cos(a)[None,:,None]*e1+np.sin(a)[None,:,None]*e2)
    U=np.stack([.5+.5*r_[:,None]*np.cos(a),.5-.5*r_[:,None]*np.sin(a)],-1);v,f,u=grid(P,U,flip=False);n=normals(v,f)
    if((v-c[:3])*n).sum()<0:f=f[:,::-1];n=-n
    add('eye',v,f,u,one(len(v),'Head'),'eye',n)
def lash():
    """the upper lash line as a tapered strip, with single lashes growing from it"""
    lm=b['lm'];lv,lf=b['lash']
    for sd,s in((1,'_l'),(-1,'_r')):
        c=EY[0 if sd>0 else 1];ii,oo,up=lm['eye_in'+s],lm['eye_out'+s],lm['lid_up'+s];lo=lm['lid_low'+s]
        def arc(top,n=23):
            t=np.linspace(0,1,n);m=top;q=np.stack([ii[0]+(oo[0]-ii[0])*t,ii[1]+(oo[1]-ii[1])*t,0*t],1);k=(m[1]-(ii[1]+(oo[1]-ii[1])*.52));q[:,1]+=k*np.sin(np.pi*t**(.92))**.75
            d=q-c[:3];d[:,2]=np.sqrt(np.maximum((c[3]+.0014)**2-d[:,0]**2-d[:,1]**2,1e-8));return c[:3]+d
        A=arc(up);o=A-c[:3];o/=np.linalg.norm(o,axis=1,keepdims=True);t=np.linspace(0,1,23);w=np.interp(t,[0,.2,.7,1],[.0005,.0011,.0018,.0012]);P=np.stack([A-[0,.0002,0],A+o*.0009+np.c_[0*t,w*.5,0*t],A+np.c_[0*t,w,0*t]+o*.0002],0)
        for G in(P,):
            v,f,u=grid(G);n=normals(v,f)
            if(n*np.tile(o,(3,1))).sum()<0:f=f[:,::-1]
            add('lash',v,f,u*0+.5,one(len(v),'Head'),'dark')
        def hair(p0,d0,L,wd,curl):
            k=np.linspace(0,1,5)[:,None];C=p0+d0*L*k+np.array([0,1.,0])*curl*L*k**2;side=np.cross(d0,[0,1.,0]);side/=np.linalg.norm(side)+1e-9;ww=wd*(1-k**1.5)+.00002;Q=np.stack([C-side*ww,C+[0,.00012,0],C+side*ww],1);v,f,u=grid(Q);return v,f
        vs,fs,oo_=[],[],0
        for j,q in enumerate(np.linspace(.12,1.0,24)):
            i=q*22;k=int(min(i,21));p=A[k]*(1-i+k)+A[k+1]*(i-k);d=o[k]*.75+np.array([sd*(-.25+1.25*q),.18,.1]);d/=np.linalg.norm(d);v,f=hair(p+[0,.0006,0],d,.0050+.0040*sm(.3,1,q)+rng.uniform(-.0006,.0006),.00034,.55);vs+=[v];fs+=[f+oo_,f[:,::-1]+oo_];oo_+=len(v)
        v=np.concatenate(vs);add('lash',v,np.concatenate(fs),np.full((len(v),2),.5),one(len(v),'Head'),'dark',np.tile([0,.5,.86],(len(v),1)))
lash()
def mouth():
    """teeth and a tongue in the pocket behind her lips; the lower ones move with the jaw (morph.py)"""
    lm=b['lm'];yl=lm['lipline'][1]
    for up,name in((1,'teeth_up'),(0,'teeth_low')):
        n=57;a=np.linspace(-1,1,n);x=a*.0215;z=.0826-.0165*np.abs(a)**2.3-(0 if up else .0022);tw=14.;f=(a*tw/2+(.5 if not up else 0));bul=np.abs(np.sin(np.pi*f))**.45;r=.0011*bul;hg=(.0066 if up else .0058)*(1-.22*np.abs(a))*(1-.10*(1-bul));y0=yl+(.0076 if up else -.0078);sg=-1 if up else 1
        rows=[(0,-.0006),(.0,.0),(.35,.0009),(.7,.0010),(.94,.0006),(1.,-.0002),(1.,-.0022)];P=np.stack([np.stack([x*.9,y0+sg*hg*h,z+o_+r-.0115],1) for h,o_ in rows],0);V,F,U=grid(P,np.stack(np.broadcast_arrays(np.linspace(0,1,n)[None],np.array([h for h,_ in rows])[:,None]),-1));nr=normals(V,F)
        if nr[:,2].mean()<0:F=F[:,::-1];nr=-nr
        add(name,V,F,U,one(len(V),'Head'),'teeth',nr)
    v=np.linspace(0,1,9)[:,None];a=np.linspace(0,np.pi,13)[None];w=.0115*np.sqrt(np.clip(1-(v*1.0)**6,0,1))*(1-.25*v);P=np.stack([w*np.cos(a),yl-.0088+.0042*np.sin(a)*(1-.35*v**2)-.0010*np.exp(-((np.cos(a)*w)/.0016)**2),.0600+.0125*v+0*a],-1);V,F,U=grid(P);nr=normals(V,F)
    if nr[:,1].mean()<0:F=F[:,::-1];nr=-nr
    add('tongue',V,F,U,one(len(V),'Head'),'tongue',nr)
    # the wet line where the lower lid meets the ball
    for sd,s in((1,'_l'),(-1,'_r')):
        c=EY[0 if sd>0 else 1];ii,oo,m=lm['eye_in'+s],lm['eye_out'+s],lm['lid_low'+s];t=np.linspace(.03,.97,25);q=np.stack([ii[0]+(oo[0]-ii[0])*t,ii[1]+(oo[1]-ii[1])*t+(m[1]-(ii[1]+(oo[1]-ii[1])*.52))*np.sin(np.pi*t**.92)**.75+.0004],1);d=np.c_[q,0*t]-c[:3];d[:,2]=np.sqrt(np.maximum((c[3]+.0005)**2-d[:,0]**2-d[:,1]**2,1e-8));V,F,U,nr=tube(c[:3]+d,.00062*np.sin(np.pi*t)**.4,6);add('wet',V,F,U*0+.5,one(len(V),'Head'),'wet',nr)
mouth()
# ---------------------------------------------------------------- horns
def horns():
    n=100 if BT else 260;t=np.linspace(0,1,n);cy=X['Head'][1]+.118
    ang=np.radians(158-405*t**.93);R=np.interp(t,[0,.12,.35,.62,.85,1],[.124,.118,.098,.073,.058,.064]);es=np.array([.90,0,-.436]);nn=np.array([.436,0,.90]);dr=np.interp(t,[0,.25,.5,.75,.9,1],[0,-.012,-.004,.030,.050,.066])
    from scipy.ndimage import gaussian_filter1d as gf;R=gf(R,8,mode='nearest');dr=gf(dr,8,mode='nearest')
    C=np.array([.146,cy,-.030])+(np.cos(ang)*R)[:,None]*es+(np.sin(ang)*R)[:,None]*np.array([0,1.,0])+dr[:,None]*nn
    r=.0350*(1-t)**.62+.0020;L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C,axis=0),axis=1))];ph=np.cumsum(np.r_[0,np.diff(L)]/(.0095+.0115*(1-t)));k=14 if BT else 24;a=np.linspace(0,2*np.pi,k+1)
    saw=(ph%1);rg=np.where(saw<.8,saw/.8,(1-saw)/.2);amp=.115*sm(1,.80,t)*sm(0,.05,t);prof=1+(rg[:,None]-.5)*amp[:,None]*(1+.25*np.cos(3*a+1)+.18*np.cos(7*a+2.))+.05*np.cos(2*a)[None]+.045*np.cos(a-2.2)[None]**3
    for sd in(1,-1):
        c=C*[sd,1,1];v,f,u,nr=tube(c,r,k,up=(sd*nn[0],0,nn[2]),prof=prof if sd>0 else prof[:,::-1],vs=t)
        f=f[~((np.abs(v[f][:,:,0]).max(1)<.060)&(u[f][:,:,1].max(1)<.2))]
        add('horn',v,f,u,one(len(v),'Head'),'horn',nr)
    return C,r,ph,L
HC,HR,HPH,HL=horns()
# ---------------------------------------------------------------- hair
hd=(W0.argmax(1)==jn.index('Head'));HV=V0[hd];HV=HV[np.abs(HV[:,0])<.0795];cH=np.array([0,X['Head'][1]+.125,-.012]);_d=HV-cH;_r=np.linalg.norm(_d,axis=1);_t=cKDTree(_d/_r[:,None])
def skull(D):
    q,i=_t.query(D,k=10);w=1/(q+.03)**2;return (w*_r[i]).sum(-1)/w.sum(-1)
def D_(az,pol):az,pol=np.radians(az),np.radians(pol);return np.stack(np.broadcast_arrays(np.sin(pol)*np.sin(az),np.cos(pol),np.sin(pol)*np.cos(az)),-1)
def hang(az,y,l):
    """outline of the hanging hair at height y: half width, front and back depth"""
    h=y-X['Head'][1];w=np.interp(h,[-.10,-.06,-.02,.03,.08,.13],[.108,.126,.130,.118,.104,.094]);f=np.interp(h,[-.10,0,.06,.13],[.070,.066,.074,.082]);r=np.interp(h,[-.10,-.04,.02,.09,.14],[.150,.152,.142,.128,.112]);a=np.radians(az);z=np.cos(a)
    return np.stack([np.sin(a)*(w+l),y*np.ones_like(a),cH[2]+z*np.where(z>0,f,r)+z*l],-1)
class HairB:
    def __init__(s):s.V=[];s.F=[];s.U=[];s.N=[];s.o=0;s.n=0
    def lock(s,pz,sd,az,yend,w,lift,seg=26,th=.34,wave=1.,strip=None,phase=0.,polstart=0.,fine=False):
        """from the parting at depth pz over the skull to azimuth az, then hanging to yend"""
        if BT:
            if w<.0045:return
            seg=15;w=w*1.65
        fi=np.radians(np.interp(pz,[0,1],[47,-52]));D0=np.array([.010*sd,np.cos(fi),np.sin(fi)]);D0/=np.linalg.norm(D0);D1=D_(np.array(sd*az),np.array(86.));om=np.arccos(np.clip(D0@D1,-1,1));K=np.linspace(0,1,13)[:,None];D=(np.sin((1-K)*om)*D0+np.sin(K*om)*D1)/np.sin(om);rad=skull(D);kk=K[:,0]
        A=cH+D*(rad+.0052+.019*np.sin(np.pi*np.clip(kk*.60+.16,0,1))*sm(-.06,.13,kk)+lift*sm(0,.25,kk))[:,None]
        y1=A[-1,1];y=np.linspace(y1,yend,16)[1:];tt=(y1-y)/(y1-yend);H=hang(np.full(15,sd*az),y,lift);H+=(A[-1]-hang(np.array(float(sd*az)),np.array(y1),lift))*(1-sm(0,.55,tt))[:,None]
        C=np.r_[A,H];L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C,axis=0),axis=1))];g=np.linspace(0,L[-1],seg);C=np.stack([CubicSpline(L,C[:,c])(g) for c in range(3)],1);t=g/L[-1]
        o=C-cH;o[:,1]*=.25;o/=np.linalg.norm(o,axis=1,keepdims=True);sdv=np.cross([0,1.,0],o);sdv/=np.linalg.norm(sdv,axis=1,keepdims=True)+1e-9
        q=np.sin(g/.062*2*np.pi*.5+phase)*sm(.35,.75,t)*wave;q2=np.cos(g/.062*2*np.pi*.5+phase)*sm(.4,.8,t)*wave;C=C+sdv*(q*.0125)[:,None]+o*(q2*.0085)[:,None]
        C=C+(o*.022+sdv*sd*.010*np.sign(np.sin(phase*3+1)))*(sm(.84,1,t)**2)[:,None]+np.array([0,.006,0])*(sm(.9,1,t)**2)[:,None]
        T,_,_=frames(C,o[0]);Nn=o-T*(o*T).sum(1,keepdims=True)+np.array([0,.35,0])*sm(.5,0,t)[:,None];Nn-=T*(Nn*T).sum(1,keepdims=True);Nn/=np.linalg.norm(Nn,axis=1,keepdims=True);tw=.35*np.sin(t*5+phase)*sm(.3,.8,t);B=np.cross(T,Nn);Nt=Nn*np.cos(tw)[:,None]+B*np.sin(tw)[:,None];B=np.cross(T,Nt)
        ww=w*np.interp(t,[0,.08,.35,.72,.90,1],[.62,.85,1.05,1.0,.62,.03]);a=np.radians([-90,0,90,180,270] if fine else [-90,-58,-28,0,28,58,90,180,270]);np_=len(a);cx=np.sin(a);cy=np.cos(a);cy=np.where(cy<0,cy*.45,cy);rid=np.zeros(np_);
        P=C[:,None]+(ww[:,None]*cx)[...,None]*B[:,None]+(ww[:,None]*th*(cy+rid))[...,None]*Nt[:,None]
        st=rng.integers(2,5) if strip is None else strip;ua=np.interp(np.arange(np_),[0,np_-3,np_-2,np_-1],[.30,.70,.5,.30] if fine else [.03,.97,.5,.03]);U=np.stack(np.broadcast_arrays((st+ua[None])/8,t[:,None]),-1);v,f,u=grid(P,U);n=normals(v,f)
        if((v-np.repeat(C,np_,0))*n).sum()<0:f=f[:,::-1];n=-n
        vol=np.repeat(o,np_,0);n=np.where((n*vol).sum(1,keepdims=True)<-.15,n*.7-vol*.45,n*.62+vol*.38);n/=np.linalg.norm(n,axis=1,keepdims=True)
        s.V.append(v);s.F.append(f+s.o);s.U.append(u);s.N.append(n);s.o+=len(v);s.n+=1
    def cap(s):
        """the closed under-layer on the skull"""
        for sd in(1,-1):
            n,m=12,22;az=np.linspace(0,180,m);hl=np.interp(az,[0,14,30,48,62,80,110,180],[50,53,60,72,88,112,126,128]);K=np.linspace(0,1,n)[:,None];pol=2+(hl[None]-2)*K;D=D_(np.broadcast_to(az*sd,(n,m)),pol);P=cH+D*(skull(D)+.0050-.0062*sm(.80,1,K)+(0 if BT else .0065)*np.exp(-(D[...,0]/.13)**2)*sm(.55,.9,D[...,1]))[...,None];U=np.stack([np.broadcast_to((az/180*6%1)*.115+.63,(n,m)),np.broadcast_to(.10+.35*K,(n,m))],-1);v,f,u=grid(P,U);nr=normals(v,f)
            if((v-cH)*nr).sum()<0:f=f[:,::-1];nr=-nr
            s.V.append(v);s.F.append(f+s.o);s.U.append(u);s.N.append(nr);s.o+=len(v)
def baby(s):
    """short fine hairs along the hairline, combed back into the sweep"""
    for sd in(1,-1):
        for az in rng.uniform(1,86,170):
            p0=np.interp(az,HLA,HLP)+rng.uniform(-1.5,4.5)*sm(0,10,az+4);L=rng.uniform(7,17);k=np.linspace(0,1,7);D=D_(sd*(az+rng.uniform(2,9)*k),p0-L*k);r=skull(D)+.0004+rng.uniform(.0030,.0060)*np.sin(np.pi*np.minimum(k*.75,1))+.002*k;C=cH+D*r[:,None];w=rng.uniform(.00016,.00030)*(1-.85*np.abs(2*k-1)**3)
            v,f,u,n=tube(C,w,3,up=D[0]);st=int(rng.integers(1,5));o=(D/np.linalg.norm(D,axis=1,keepdims=True)).repeat(4,0);s.V.append(v);s.F.append(f+s.o);s.U.append(np.stack([np.full(len(v),(st+.5)/8),np.repeat(k*.3,4)],1));s.N.append(n*.5+o*.5);s.o+=len(v);s.n+=1
HLA=[0,14,30,48,62,80,110,180];HLP=[50,53,60,72,88,112,126,128]
HairB.baby=baby
def hair():
    h=HairB();h.cap();y0=X['Head'][1]
    ph=lambda az,sd:az*.052+.5*sd+1.
    for sd in(1,-1):
        # under layer, the outer sweep, narrower locks over it, single strands, curtain bangs; neighbours wave together. Deeper layers are darker
        for az in np.linspace(60,176,6 if BT else 13):h.lock(np.clip((az-40)/140,0,1),sd,az,y0-.055-.018*sm(100,170,az)+rng.uniform(-.006,.006),.020 if BT else .027,-.012,seg=20,wave=.7,strip=0,phase=ph(az,sd)+.5)
        for i,az in enumerate(np.linspace(48,178,13 if BT else 27)):
            pz=np.interp(az,[48,178],[0.01,.98]);yy=y0-np.interp(az,[49,60,90,130,178],[.096,.090,.060,.064,.074])+rng.uniform(-.008,.008);h.lock(pz,sd,az,yy,rng.uniform(.0100,.0135) if BT else rng.uniform(.0080,.0110),.002+.0050*(i%2)+rng.uniform(0,.0015),seg=30,th=.42,phase=ph(az,sd)+rng.uniform(-.25,.25),wave=1.25,strip=[1,3,2][i%3])
        for i,az in enumerate(np.linspace(45,176,5 if BT else 40)):
            pz=np.interp(az,[45,178],[0.0,.95]);yy=y0-np.interp(az,[46,60,90,130,178],[.085,.080,.050,.055,.066])+rng.uniform(-.016,.014);h.lock(pz,sd,az,yy,rng.uniform(.0038,.0068) if BT else rng.uniform(.0028,.0054),.0070+rng.uniform(0,.0045),seg=26,th=.55,phase=ph(az,sd)+rng.uniform(-.5,.5),wave=1.35,strip=int(rng.integers(2,6)))
        if not BT:
            for az in np.linspace(43,177,115)+rng.uniform(-.5,.5,115):h.lock(np.clip(np.interp(az,[45,178],[0.0,.95])+rng.uniform(-.03,.03),0,1),sd,az,y0-np.interp(az,[46,60,90,130,178],[.080,.074,.048,.052,.060])+rng.uniform(-.026,.016),rng.uniform(.0013,.0024),.0095+rng.uniform(0,.0040),seg=24,th=.8,phase=ph(az,sd)+rng.uniform(-.6,.6),wave=rng.uniform(1.2,1.6),strip=int(rng.integers(3,8)),fine=True)
            for az in rng.uniform(42,178,22):h.lock(np.clip(np.interp(az,[45,178],[0.0,.95])+rng.uniform(-.06,.06),0,1),sd,az,y0-rng.uniform(.03,.10),.00075,.0145+rng.uniform(0,.0065),seg=22,th=1.,phase=rng.uniform(0,6),wave=rng.uniform(1.3,2.2),strip=int(rng.integers(3,8)),fine=True)
        for az,ye,w_ in((43,.035,.010),(46,.000,.012),(50,-.030,.010)):
            h.lock(.0,sd,az,y0+ye,w_*(1. if BT else .72),.006,seg=22,th=.4,phase=ph(az,sd)+.6,wave=.9,strip=4)
            if not BT:
                for q in range(6):h.lock(rng.uniform(0,.03),sd,az+rng.uniform(-2.5,3),y0+ye-rng.uniform(-.01,.02),rng.uniform(.0014,.0030),.0075+rng.uniform(0,.004),seg=22,th=.7,phase=ph(az,sd)+.6+rng.uniform(-.4,.4),wave=1.1,strip=int(rng.integers(3,8)),fine=True)
        for az in(42,50,60,74,96,120,150,170):h.lock(np.interp(az,[41,150],[0,.7]),sd,az,y0-.045-rng.uniform(0,.04),.0024,.013+rng.uniform(0,.003),seg=22,th=.6,phase=ph(az,sd)+rng.uniform(-.8,.8),wave=1.6,strip=6)
    if not BT:h.baby()
    V=np.concatenate(h.V);add('hair',V,np.concatenate(h.F),np.concatenate(h.U),one(len(V),'Head'),'hair',np.concatenate(h.N));print('locks',h.n,'hair tris',sum(map(len,h.F)))
hair()
# ---------------------------------------------------------------- cloak
import cloth as cl
def cloak():
    d=np.load('cloth.npz');from scipy.ndimage import gaussian_filter
    for key,sheet in(('M','mantle'),('C','cape')):
        G=d[key];G=G[np.ix_(np.linspace(0,G.shape[0]-1,G.shape[0]//2+1).round().astype(int),np.linspace(0,G.shape[1]-1,G.shape[1]//3).round().astype(int))] if BT else G;n,m=G.shape[:2]
        G=np.stack([gaussian_filter(G[...,c],(.6,.6)) for c in range(3)],-1)
        v,f,u=grid(G);nr=normals(v,f);ref=np.array([0,1.42 if key=='M' else 0,-.02]);o=v-ref
        if key=='C':o=np.tile([0,0,-1.],(len(v),1))
        if(nr*o).sum()<0:f=f[:,::-1];nr=-nr
        if key=='M':
            W=cl.skinw(v);n2=nr;vb=cl.ilbs(v,W,cl.MP);f2=f
        else:
            vb=v.copy();W=np.zeros((len(v),nj+25));vv=np.repeat(np.linspace(0,1,n),m)
        nb=normals(vb,f);ns=np.stack([gaussian_filter(nb[:,c].reshape(n,m),(1.5,2.5)) for c in range(3)],-1).reshape(-1,3);ns/=np.maximum(np.linalg.norm(ns,axis=1,keepdims=True),.6)
        # thickness: an inner sheet and a rolled border
        th=0.;inn=vb.copy();i=np.arange(n*m).reshape(n,m);ring=np.r_[i[0,:],i[1:,-1],i[-1,-2::-1],i[-2:0:-1,0]];rv=np.r_[vb[ring],vb[ring]+0*nb[ring],inn[ring]]
        k=len(ring);r2=np.r_[ring,ring[:1]];Pb=np.stack([vb[r2],inn[r2]-0*nb[r2]],0);mid=(Pb[0]+Pb[1])/2;ctr=vb.mean(0);tan=np.gradient(mid,axis=0);out=np.cross(tan,nb[r2]);ii=i[np.clip(np.where(i.ravel()[:,None]==r2[None])[0]//m,1,n-2),np.clip(np.where(i.ravel()[:,None]==r2[None])[0]%m,1,m-2)]
        order=np.array([np.where(i.ravel()==q)[0][0] for q in r2]);ii=i[np.clip(order//m,1,n-2),np.clip(order%m,1,m-2)];o=mid-(vb[ii]);o-=nb[r2]*(o*nb[r2]).sum(1,keepdims=True);o/=np.linalg.norm(o,axis=1,keepdims=True)+1e-9
        rr=.0030;aa=np.radians([75,35,0,-35,-75]);Pr=np.stack([mid+o*rr*np.cos(a)+nb[r2]*(rr*np.sin(a)) for a in aa],0);Ur=np.stack([u[r2]*.985+.0075 for _ in aa],0);vr,fr,ur=grid(Pr,Ur);nrr=normals(vr,fr)
        if(nrr*np.tile(o,(5,1))).sum()<0:fr=fr[:,::-1];nrr=-nrr
        V=np.r_[vb,inn,vr];FF=np.r_[f,f[:,::-1]+n*m,fr+2*n*m];UU=np.r_[u,u,ur];NN=np.r_[nb,-nb,nrr]
        idx=np.r_[np.arange(n*m),np.arange(n*m),np.tile(r2,5)]
        if key=='M':WW=W[idx]
        else:WW=idx
        P_.L.append(dict(name='mantle' if key=='M' else 'cape',V=V,F=FF,UV=UU,W=WW,sheet=sheet,N=NN,grid=(n,m),inner=np.r_[np.zeros(n*m),np.ones(n*m),np.zeros(len(vr))]))
    return d
CL=cloak()
# ---------------------------------------------------------------- clasps: the crescent seed clasps of her cloak concept, and a fine chain between them
def clasps():
    M=next(p for p in P_.L if p['name']=='mantle');n,m=M['grid'];G=M['V'][:n*m].reshape(n,m,3);Gn=M['N'][:n*m].reshape(n,m,3);Wg=M['W'][:n*m].reshape(n,m,-1);cs=[]
    for sd,col in((1,4),(-1,m-5)):
        if G[2,col,0]*sd<0:col=m-1-col
        c=G[2,col].copy();w=Wg[2,col];nn=Gn[1:5,min(col,m-1-col) if col<m//2 else col].mean(0);nn=nn+np.array([0,.1,.9]);nn/=np.linalg.norm(nn);e1=np.cross([0,1,0],nn);e1/=np.linalg.norm(e1);e2=np.cross(nn,e1);c=c+nn*.0115
        # domed boss with a raised rim
        rs=np.array([0,.25,.5,.68,.74,.80,.88,.95,1.0,1.0]);h=np.array([.0062,.0058,.0046,.0028,.0024,.0042,.0050,.0042,.0012,-.0105]);a=np.linspace(0,2*np.pi,41);R=.0175;P=c+(rs[:,None]*R)[...,None]*(np.cos(a)[None,:,None]*e1+np.sin(a)[None,:,None]*e2)+h[:,None,None]*nn;U=np.stack([.5+.49*rs[:,None]*np.cos(a),.5-.49*rs[:,None]*np.sin(a)],-1);v,f,u=grid(P,U);nr=normals(v,f)
        if(nr*nn).sum()<0:f=f[:,::-1];nr=-nr
        add('clasp',v,f,u*[.5,1.],np.tile(w,(len(v),1)),'gold',nr);cs.append((c,w,nn))
    A,B=cs[0],cs[1]
    t=np.linspace(0,1,47);C=A[0]+(B[0]-A[0])*t[:,None];C[:,1]-=.030*np.sin(np.pi*t)**.9;C[:,2]+=.0
    tr=cKDTree(V0);
    for _ in range(6):
        d,i=tr.query(C,k=6);q=V0[i].mean(1);nq=N0[i].mean(1);nq/=np.linalg.norm(nq,axis=1,keepdims=True);h=((C-q)*nq).sum(1);C+=nq*(.0045-h)[:,None]*(sm(0,.12,t)*sm(1,.88,t))[:,None]
    T=np.gradient(C,axis=0);T/=np.linalg.norm(T,axis=1,keepdims=True)
    for i in range(1,46):                                         # links, turned a quarter each
        nq=N0[tr.query(C[i])[1]];s1=np.cross(T[i],nq);s1/=np.linalg.norm(s1);e=s1 if i%2 else nq;a=np.linspace(0,2*np.pi,11);L=C[i]+T[i]*(np.cos(a)*.0034)[:,None]+e*(np.sin(a)*.0020)[:,None];v,f,u,nr=tube(L,.00062,5,up=np.cross(T[i],e));w=W0[tr.query(C[i])[1]]
        add('chain',v,f,u*[.05,.05]+[.70,.45],np.tile(w,(len(v),1)),'gold',nr)
BT or clasps()
# ---------------------------------------------------------------- piping along every edge of the suit
def piping():
    d=W0.argmax(1);nm=np.array(jn)[d];arm=np.array([x.startswith(('upperarm','lowerarm','hand','thumb','index','middle','ring','pinky')) for x in nm])|((np.abs(V0[:,0])>.20)&(V0[:,1]>1.3));_,first,inv=np.unique(V0.round(5),axis=0,return_index=True,return_inverse=True);inv=inv.ravel();P=V0[first];Nn=N0[first];Ww=W0[first];ar=arm[first];F=inv[F0];f3=suit.fields(P,ar,None);tot=0
    for fi,fl in enumerate(f3):
        s=fl[F];
        if fi==0:ok=~ar[F].any(1)
        elif fi==1:ok=ar[F].all(1)
        else:ok=(P[F][:,:,1]<1.0).all(1)&~ar[F].any(1)
        seg={};pts={}
        for t in np.where(ok&(s.min(1)<0)&(s.max(1)>=0))[0]:
            e=[]
            for a,c in((0,1),(1,2),(2,0)):
                if(s[t,a]<0)!=(s[t,c]<0):
                    i,j=sorted((F[t,a],F[t,c]));k=(i,j)
                    if k not in pts:u=fl[i]/(fl[i]-fl[j]);pts[k]=(P[i]*(1-u)+P[j]*u,Nn[i]*(1-u)+Nn[j]*u,Ww[i]*(1-u)+Ww[j]*u)
                    e.append(k)
            if len(e)==2:seg.setdefault(e[0],[]).append(e[1]);seg.setdefault(e[1],[]).append(e[0])
        seen=set()
        for st in sorted(seg,key=lambda k:len(seg[k])):
            if st in seen:continue
            ch=[st];seen.add(st);cur=st
            while True:
                nx=[k for k in seg[cur] if k not in seen]
                if not nx:break
                cur=nx[0];seen.add(cur);ch.append(cur)
            if len(ch)<12:continue
            closed=ch[0] in seg[ch[-1]];Q=np.array([pts[k][0] for k in ch]);M=np.array([pts[k][1] for k in ch]);WW=np.array([pts[k][2] for k in ch])
            if closed:Q=np.r_[Q,Q[:1]];M=np.r_[M,M[:1]];WW=np.r_[WW,WW[:1]]
            L=np.r_[0,np.cumsum(np.linalg.norm(np.diff(Q,axis=0),axis=1))];k_=np.r_[True,np.diff(L)>1e-6];Q,M,WW,L=Q[k_],M[k_],WW[k_],L[k_];n=max(int(L[-1]/.0065),8);g=np.linspace(0,L[-1],n);ip=lambda A:np.stack([np.interp(g,L,A[:,c]) for c in range(A.shape[1])],1);Q,M,WW=ip(Q),ip(M),ip(WW)
            from scipy.ndimage import gaussian_filter1d as gf
            for c in(Q,M):c[:]=gf(c,1.0,axis=0,mode='wrap' if closed else 'nearest')
            if closed:Q[-1]=Q[0];M[-1]=M[0]
            M/=np.linalg.norm(M,axis=1,keepdims=True);r=.0024 if fi==0 else .0028;T=np.gradient(Q,axis=0)
            if closed:T[0]=T[-1]=(Q[1]-Q[-2])
            T/=np.linalg.norm(T,axis=1,keepdims=True);B=np.cross(T,M);B/=np.linalg.norm(B,axis=1,keepdims=True);a=np.radians(np.linspace(-20,200,6));G=Q[:,None]+M[:,None]*.0006+(r*np.cos(a))[None,:,None]*B[:,None]+(r*np.sin(a))[None,:,None]*M[:,None];U=np.stack(np.broadcast_arrays(np.linspace(0,1,6)[None],(g/.10)[:,None]),-1);v,f,u=grid(G,U);nr=normals(v,f)
            if(nr*np.repeat(M,6,0)).sum()<0:f=f[:,::-1];nr=-nr
            u=u.copy();u[:,1]=np.abs((u[:,1]+1)%2-1)
            add('piping',v,f,u,np.repeat(WW,6,0),'piping',nr);tot+=len(f)
    print('piping tris',tot)
piping()
# ---------------------------------------------------------------- boots: the foot of the boot, pointed, with a low heel
def boots():
    an=X['foot_l'];fl=V0[:,1].min();lx=an[0]
    z0,z1=an[2]-.052,X['ball_leaf_l'][2]+.052 if 'ball_leaf_l' in X else .17
    n,m=30,33;v=np.linspace(0,1,n)[:,None];a=np.linspace(0,2*np.pi,m)[None];z=z0+(z1-z0)*v
    w=np.interp(v,[0,.03,.10,.22,.45,.66,.80,.90,.97,1],[.004,.019,.029,.032,.030,.0385,.034,.022,.010,.001]);h=np.interp(v,[0,.03,.10,.22,.34,.50,.66,.80,.90,.97,1],[.060,.085,.112,.125,.120,.082,.058,.043,.033,.024,.014]);base_=np.interp(v,[0,.18,.30,.55,.62,.85,1],[.022,.022,.020,.006,.003,.004,.009])
    from scipy.ndimage import gaussian_filter1d as gf;w,h,base_=[gf(q,1.0,axis=0,mode='nearest') for q in(w,h,base_)]
    c=np.sin(a);s=(1-np.cos(a))/2;prof=np.sign(c)*np.abs(c)**.80;P=np.stack([lx+.004*np.sin(np.pi*v)*0-(.006*sm(.5,.9,v))+w*prof*(1-.30*sm(.45,1,s)*sm(.7,.2,v)),fl+base_+(h-base_)*s**.92,np.broadcast_to(z,(n,m))],-1)
    for sd,e in((1,'_l'),(-1,'_r')):
        q=P*[sd,1,1];U=np.stack(np.broadcast_arrays(np.linspace(0,1,m)[None],v),-1);vv,f,u=grid(q,U);nr=normals(vv,f);ct=np.stack([np.full(len(vv),sd*lx),np.repeat(fl+(h+base_)[:,0]/2,m),vv[:,2]],1)
        if((vv-ct)*nr).sum()<0:f=f[:,::-1];nr=-nr
        q_=sm(X['ball_l'][2]-.03,X['ball_l'][2]+.03,vv[:,2]);up=sm(fl+.085,fl+.13,vv[:,1])*.5;W=np.zeros((len(vv),nj));W[:,jn.index('ball'+e)]=q_*(1-up);W[:,jn.index('calf'+e)]=up*(1-q_)*.6;W[:,jn.index('foot'+e)]=1-W.sum(1);add('boot',vv,f,u,W,'boot',nr)
        # heel block and sole
        hz=np.linspace(0,1,5)[:,None];ha=np.linspace(0,2*np.pi,17)[None];rr=.026-.007*hz;H=np.stack([sd*lx+rr*np.cos(ha),np.broadcast_to(fl+.026*(1-hz),(5,17)),z0+.034+rr*1.05*np.sin(ha)],-1);H=np.concatenate([H,np.broadcast_to(H[-1:].mean(1,keepdims=True),(1,17,3))],0);vh,fh,uh=grid(H);nh=normals(vh,fh)
        if((vh-H.mean((0,1)))*nh).sum()<0:fh=fh[:,::-1];nh=-nh
        add('heel',vh,fh,uh*[.1,.1]+[.45,.02],one(len(vh),'foot'+e),'boot',nh)
        # the turned-down top of the boot: a cuff round the ankle that covers where leg and boot meet
        def ring(y):
            q0=V0[(np.abs(V0[:,1]-fl-y)<.006)&(V0[:,0]*sd>0)];c0=(q0.min(0)+q0.max(0))/2;return c0[0],c0[2],np.ptp(q0[:,0])/2,np.ptp(q0[:,2])/2
        cs=[];ca=np.linspace(0,2*np.pi,41)
        for y,o_ in((.098,.0010),(.078,.0060),(.074,.0085),(.080,.0105),(.104,.0085),(.128,.0068),(.134,.0060),(.137,.0035),(.133,.0008)):
            yy=y+.012*np.cos(ca)*sm(.09,.13,y);x_,z_,rx,rz=ring(max(y,.092));cs.append(np.stack([x_+(rx+o_)*np.sin(ca),fl+yy,z_+(rz+o_)*np.cos(ca)],1))
        cs=np.array(cs);vc,fc,uc=grid(cs);nc=normals(vc,fc);cc=np.array([x_,0,z_]);dd=(vc-cc)*[1,0,1]
        if (nc*dd)[41*3:41*6].sum()<0:fc=fc[:,::-1];nc=-nc
        k_=sm(.075,.125,vc[:,1]-fl)*.6+.3;W=np.zeros((len(vc),nj));W[:,jn.index('calf'+e)]=k_;W[:,jn.index('foot'+e)]=1-k_;add('boot',vc,fc,np.stack([uc[:,0]*.3+.35,.30+.10*uc[:,1]],1),W,'boot',nc)
boots()
fl_=V0[:,1].min();KEEP=~((V0[F0][:,:,1]<fl_+.088).any(1));np.save('keep.npy',KEEP)
# ---------------------------------------------------------------- props from her own source meshes, at full detail
def props():
    g=base.g;j,bb=g.load('before.glb');bb=bytes(bb);nm=[n.get('name') for n in j['nodes']];jo=[nm[k] for k in j['skins'][0]['joints']];at=j['meshes'][0]['primitives'][0]['attributes'];V=g.acc(j,bb,at['POSITION']);J=g.acc(j,bb,at['JOINTS_0']).astype(int);W=g.acc(j,bb,at['WEIGHTS_0']);d=J[np.arange(len(V)),W.argmax(1)];I=g.acc(j,bb,j['skins'][0]['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1);h=np.linalg.inv(I)[jo.index('hand_r')];Bn=b['B'][jn.index('hand_r')]
    from itertools import permutations,product
    for f_,ac in(('pomegranate','acc_form1'),('blade','acc_form2')):
        oi=np.where(d==jo.index(ac))[0];Fo=g.acc(j,bb,j['meshes'][0]['primitives'][0]['indices']).reshape(-1,3).astype(int);cf=np.unique(g.components(Fo,g.weld(V)),return_inverse=True)[1];cc=np.zeros(len(V),int);cc[Fo]=cf[:,None];big=np.argmax(np.bincount(cc[oi]));old=V[oi[cc[oi]==big]];print(np.bincount(cc[oi])[np.unique(cc[oi])]);j2,b2=g.load(base.SRC+f'/ashmira_{f_}.glb');b2=bytes(b2);p=j2['meshes'][0]['primitives'][0];S=g.acc(j2,b2,p['attributes']['POSITION']);U=g.acc(j2,b2,p['attributes']['TEXCOORD_0']);F=g.acc(j2,b2,p['indices']).reshape(-1,3).astype(int);iv=j2['images'][0];bv=j2['bufferViews'][iv['bufferView']];open(f'{f_}.png','wb').write(b2[bv.get('byteOffset',0):bv.get('byteOffset',0)+bv['byteLength']])
        t=cKDTree(old);cS=(S.max(0)+S.min(0))/2;cO=(old.max(0)+old.min(0))/2;sc=np.linalg.norm(np.ptp(old,axis=0))/np.linalg.norm(np.ptp(S,axis=0));best=None;sub=S[::7]
        for pr in permutations(range(3)):
            for sg in product((1,-1),repeat=3):
                R=np.zeros((3,3));R[range(3),pr]=sg
                if np.linalg.det(R)<0:continue
                T=cO;s=sc
                for it in range(25):
                    q=s*(sub-cS)@R.T+T;e,i=t.query(q);A=sub-cS;Bq=old[i];ma,mb=A.mean(0),Bq.mean(0);Hh=(A-ma).T@(Bq-mb);u_,sv,vt=np.linalg.svd(Hh);D=np.diag([1,1,np.sign(np.linalg.det(vt.T@u_.T))]);R=vt.T@D@u_.T;T=mb-s*R@ma
                e=t.query(s*(sub-cS)@R.T+T)[0].mean()
                if best is None or e<best[0]:best=(e,R,T,s)
        e,R,T,s=best;Q=s*(S-cS)@R.T+T;print(f_,'placed, mean gap mm',round(e*1000,2),'tris',len(F));loc=(Q-h[:3,3])@h[:3,:3];Q=loc@Bn[:3,:3].T+Bn[:3,3]
        w=np.zeros((len(Q),nj+27));w[:,nj+25+(f_=='blade')]=1;add(f_,Q,F,U,w,f_)
props()
if BT:
    full=pickle.load(open('parts.pkl','rb'));own={p['name'] for p in P_.L};print({n:sum(len(p['F']) for p in P_.L if p['name']==n) for n in('hair','horn','mantle','cape')})
    pk=pickle.load(open('packing.pkl','rb'));G_=pk['GAP'];M=pickle.load(open('model.pkl','rb'))['parts'];keepn=('hair','horn','mantle','cape')
    def pq(uv,k):w,h=pk['items'][k];return (uv*np.array([w-2*G_,h-2*G_])+G_+np.array(pk['at'][k]))/pk['SZ']
    pickle.dump(dict(parts=[p for p in M if p['name'] not in keepn]+[dict(p,UV=pq(p['UV'],p['sheet'])) for p in P_.L if p['name'] in keepn]),open('model_b.pkl','wb'));raise SystemExit
pickle.dump(P_.L,open('parts.pkl','wb'));from collections import Counter;c=Counter()
for p in P_.L:c[p['name']]+=len(p['F'])
print(dict(c),sum(c.values()))
np.savez('horn.npz',t=np.linspace(0,1,len(HPH)),ph=HPH)
