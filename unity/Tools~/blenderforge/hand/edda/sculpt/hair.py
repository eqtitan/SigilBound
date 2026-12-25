"""Ash-blonde hair swept back into a thick braid; the braid's path is read off the side picture, its place in x off the back picture."""
import sys,pickle;sys.path.insert(0,__import__('os').path.dirname(__import__('os').path.abspath(__file__)))
from geolib import *
import body
from paths import W as W_
from skinpaint import hairline,frame,KH
from scipy.ndimage import distance_transform_edt
g=pickle.load(open(W_+'/geo2.pkl','rb'));b=g['body'];V=b['V'];BF=[f for f,q in zip(b['F'],b['G']) if q=='body'];HB=[f for f in BF if V[f].mean(0)[2]>1.44];bv=BVHTree.FromPolygons(V.tolist(),HB);S=[];rg=np.random.default_rng(1)
ez=V[[6799,7770],2].mean();c=np.array([0,-.022,ez+.028])
norm=lambda a:a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-9)
def add(n,P,r,m): S.append((n,P.reshape(-1,3),np.full(P.shape[0],P.shape[1],'i4'),np.broadcast_to(r,P.shape[:2]).ravel(),m))
na,ne=180,120;az=np.linspace(-np.pi,np.pi,na,endpoint=False);el=np.linspace(-1.35,np.pi/2,ne);RR=np.zeros((ne,na))
for i,e in enumerate(el):
    for j,a in enumerate(az):
        d=np.array([np.cos(e)*np.sin(a),-np.cos(e)*np.cos(a),np.sin(e)]);h=bv.ray_cast((c+d*.3).tolist(),(-d).tolist(),.3);RR[i,j]=.3-h[3] if h[0] is not None else np.nan
RR=np.where(np.isnan(RR),np.nanmedian(RR),RR);ear=(np.abs(np.abs(az)[None]-1.80)<.42)&(np.abs(el[:,None]+.52)<.42);ix=distance_transform_edt(ear,return_indices=True)[1];R0=np.where(ear,RR[ix[0],ix[1]],RR);R0=gaussian_filter(np.where(ear,gaussian_filter(R0,(4,8),mode=('nearest','wrap')),R0),(1,1.2),mode=('nearest','wrap'))
def rad(d,R=None): R=R0 if R is None else R;e=np.arcsin(np.clip(d[...,2],-1,1));a=np.arctan2(d[...,0],-d[...,1]);return map_coordinates(np.c_[R,R[:,:1]],[((e-el[0])/(el[-1]-el[0])*(ne-1)).ravel(),(np.mod(a+np.pi,2*np.pi)/(2*np.pi)*na).ravel()],order=1,mode='nearest').reshape(e.shape)
# braid centre line: starts on the crown, runs down the back of the head, hangs free below the nape
q0=lambda px,py:(0,SY(px)+.013,float(SZ(py)))
def onback(z,lift): h=bv.ray_cast([0,.4,z],[0,-1,0]);return (0,h[0][1]+lift,z)
BC=[onback(1.722,.006),onback(1.700,.010),onback(1.670,.014),onback(1.640,.016),onback(1.605,.017),(0,.104,1.560),(-.001,.114,1.505),(-.002,.137,1.440),(-.002,.153,1.398),(-.002,.160,1.375)]
CB=spline(BC,420)
# strands: brushed from the hairline back into the braid, joining lower the lower they start
DK=[]
def flow(n,seed,lay,top=False):
    rg=np.random.default_rng(seed);d=norm(rg.normal(size=(n*5,3)));p=c+d*rad(d)[:,None];f=p[:,2]-hairline(p[:,1],ez)-.004*vn(p[:,0]*60,p[:,1]*60,0,3);ok=f>0;ok&=rg.random(len(f))<np.clip(f/.012,.10,1);d,p=d[ok][:n],p[ok][:n];N=len(d);m=30;s=np.linspace(0,1,m)[None,:,None]
    phi=np.arctan2(-(p[:,1]-.02),np.abs(p[:,0])*.0+(p[:,2]-ez+.09))   # how far forward it starts
    # join point on the braid
    lat=np.clip(np.abs(p[:,0])/.080,0,1);zz=p[:,2]-ez
    j=np.clip(.10+.42*lat**1.3+.30*np.clip(.06-zz,0,.14)/.14+rg.normal(0,.015,N)+.03*vn(p[:,1]*22,p[:,2]*22,0,9),.05,.70)
    # sections: neighbouring strands gather into the same lock, as a French braid takes them up
    lk=np.floor(j*22)/22;j=.35*j+.65*(lk+.02);jj=(j*len(CB)).astype(int);tgp=CB[jj];tg=norm(tgp-c+np.stack([np.sign(p[:,0])*.004,0*lat,0*lat],1)+rg.normal(0,.003,(N,3)))
    w=np.arccos(np.clip((d*tg).sum(1),-1,1))[:,None,None];q=norm((np.sin((1-s)*w)*d[:,None]+np.sin(s*w)*tg[:,None])/np.maximum(np.sin(w),1e-4));up=np.array([0,0,1.]);q=norm(q+up*(.20*np.sin(np.pi*s)*np.clip(-d[:,1]+.1,0,1)[:,None,None])+np.array([1,0,0])*(np.sign(d[:,0])*lat*.03)[:,None,None]*np.sin(np.pi*s))
    ang=np.arctan2(d[:,0],d[:,2]+.45);L1=np.abs(vn(ang*7+4*d[:,1],d[:,1]*3,0,11));L2=np.abs(vn(ang*19,d[:,1]*8,0,12));t=s[...,0]
    lift=.0020+(.0170*np.sin(np.pi*np.clip(t*.90+.06,0,1))**.65)*(.30+.70*lay*rg.random(N)[:,None]**.5)*(.45+1.0*np.clip(L1*2.4,0,1)[:,None])*(1-.45*lat[:,None]*(d[:,2]<.35)[:,None])+.0040*L2[:,None]*np.sin(np.pi*t)
    P=c+q*(rad(q)+lift)[...,None]+rg.normal(0,.0006,(N,1,3))*np.sin(np.pi*s)+.0010*np.stack([vn(t*5,np.arange(N)[:,None]*.37+k*9,0,20+k) for k in range(3)],-1)*np.sin(np.pi*s)
    # gather the strands into locks: each follows a leading strand, with its own lift, wave and shade
    ng=int(150*(1 if n>30000 else .8));gi=rg.choice(N,ng,replace=False);from scipy.spatial import cKDTree
    k=cKDTree(P[gi][:,0]*[1,.7,1]).query((P[:,0]+rg.normal(0,.0016,(N,3)))*[1,.7,1])[1];Pg=P[gi][k];sh_=np.sin(np.pi*np.clip(t,0,1))[...,None]**.7;P=Pg+(P-Pg)*(1-.50*sh_);tn=np.gradient(Pg,axis=1);tn/=np.linalg.norm(tn,axis=-1,keepdims=True)+1e-9;nr=norm(Pg-c);la=np.cross(nr,tn)
    r1,r2,r3,r4=(rg.random(ng)[k][:,None] for _ in range(4));P=P+la*((.0022+.0040*r1)*np.sin(2*np.pi*(t*(1.1+.7*r2)+r3))*np.sin(np.pi*t)**.6)[...,None]+nr*((.0075*(r4-.35)+.0020*np.sin(2*np.pi*(t*1.6+r2)))*np.sin(np.pi*t))[...,None]
    q_=np.linalg.norm(P-c,axis=-1);mn_=rad(norm(P-c))+.0012;P=c+norm(P-c)*np.maximum(q_,mn_)[...,None]
    kp=((P[...,2]-hairline(P[...,1],ez))[:,:25].min(1)>-.006);P=P[kp];t=t[:1]*np.ones((len(P),1));r2=r2[kp]
    add('scalp',P,np.interp(t,[0,.1,.9,1],[.00005,.00010,.00009,.00004]),'hair');dk=(.72+.25*r2)*np.ones_like(t);DK.append(np.maximum(dk,np.clip(1-t/.35,0,1)*.9).ravel())
flow(46000,1,.25)
def locks(sd,tab,n,dkb):
    # big combed sections: each starts at the hairline, sweeps back over the head and is taken up by the braid
    rg=np.random.default_rng(sd);m=44;t=np.linspace(0,1,m)
    for az0,jz,wd,li,tw,back in tab:
        for sg in(1,-1):
            a=sg*np.radians(az0+rg.uniform(-2.5,2.5));e=1.35
            while e>-.9:
                d=np.array([np.cos(e)*np.sin(a),-np.cos(e)*np.cos(a),np.sin(e)]);p=c+d*rad(d)
                if p[2]<hairline(p[1],ez)+.004+back: break
                e-=.02
            J=CB[np.abs(CB[:,2]-jz-rg.uniform(-.004,.004)).argmin()]+[sg*.009*min(1,az0/20),-.004,0];g=norm(J-c);w=np.arccos(np.clip(d@g,-1,1))
            q=norm((np.sin((1-t)*w)[:,None]*d+np.sin(t*w)[:,None]*g)/np.sin(w)+np.array([0,0,1.])*(np.sin(np.pi*t)*.22*np.clip(1-abs(az0-60)/70,0,1))[:,None]+np.array([sg*.10,0,0])*(np.sin(np.pi*t)*(az0<50)*min(1,az0/30))[:,None]+np.array([0,0,1.])*(np.sin(2*np.pi*t+rg.uniform(-1,1))*.035*np.sin(np.pi*t))[:,None])
            L=li*np.sin(np.pi*np.clip(t*.93+.03,0,1))**.6;C0=c+q*(rad(q)+.0015+L)[:,None];e1=np.linalg.norm(J-C0[-1]);C0+=(J-C0[-1])*(np.clip((t-.72)/.28,0,1)**2)[:,None];T=norm(np.gradient(C0,axis=0));U=norm(np.cross(q,T));C0=C0+U*(rg.uniform(.004,.009)*np.sin(2*np.pi*(t*rg.uniform(.9,1.4)+rg.random()))*np.sin(np.pi*t)**.7)[:,None];T=norm(np.gradient(C0,axis=0));U=norm(np.cross(q,T));W_=np.cross(T,U);tone=rg.uniform(-.16,.16)
            W1=wd*np.interp(t,[0,.12,.45,.8,1],[1.15,1.15,1.1,.85,.50]);H1=np.interp(t,[0,.15,.5,.8,1],[.0012,.0030,.0052,.0068,.0060])
            r=np.sqrt(rg.random(n))[:,None];an=rg.random(n)[:,None]*2*np.pi;an=an+tw*2*np.pi*np.clip((t-.5)/.5,0,1)[None]**1.3;x_=r*np.cos(an)+.10*vn(t[None]*5,np.arange(n)[:,None]*.6,0,sd+int(az0));y_=r*np.sin(an)
            y_=y_+.35*(1-x_**2)-.1;P=C0[None]+(x_*W1)[...,None]*U[None]+(y_*H1)[...,None]*W_[None]+rg.normal(0,.0004,(n,1,3))
            st=rg.uniform(0,.10,n)[:,None];t2=st+(1-st)*t[None];ix=t2*(m-1);k0=np.minimum(ix.astype(int),m-2);fr=(ix-k0)[...,None];nn_=np.arange(n)[:,None];P=P[nn_,k0]*(1-fr)+P[nn_,k0+1]*fr
            q_=np.linalg.norm(P-c,axis=-1);R_=rad(norm(P-c));b_=np.clip(t/.13,0,1)[None]**1.0;q_=R_+.0003+(np.maximum(q_-R_,.0010))*b_*(2-b_);P=c+norm(P-c)*q_[...,None]
            f_=P[:,0,2]-hairline(P[:,0,1],ez)-.0035*vn(P[:,0,0]*90,P[:,0,1]*90,0,3);g_=(P[...,2]-hairline(P[...,1],ez))[:,:36].min(1);kp=(f_>-.001)&(g_>-.007);P=P[kp]
            add('scalp',P,np.interp(t,[0,.1,.95,1],[.00005,.00010,.00010,.00006]),'hair')
            sh=np.clip(.36+.80*vn(np.cos(an[:,:1])*3.5,r*2,0,int(az0)+7*sd)+rg.normal(0,.16,(n,1))+dkb+tone+.30*np.abs(x_[:,:1])**3,0,.92)*np.ones((1,m));sh=sh[kp];DK.append(np.maximum(np.maximum(sh,np.clip(1.15-t/.40,0,1)[None]*(.60+.30*np.clip((az0-20)/50,0,1))),np.clip((t-.86)/.14,0,1)[None]*.75).ravel())
#          angle round the head, height where the braid takes it, half width, lift, twist, start behind hairline
locks(3,[(3,1.716,.014,.0055,.0,.0),(16,1.712,.016,.0065,.0,.0),(33,1.708,.018,.0085,.1,.0),(52,1.684,.017,.0070,.15,.0),(68,1.655,.016,.0060,.3,.0),(80,1.625,.015,.0055,.6,.0),(92,1.598,.014,.0055,.7,.0),(112,1.576,.014,.0050,.5,.0),(135,1.555,.014,.0045,.3,.0),(155,1.542,.013,.0040,.2,.0)],2400,.12)
locks(4,[(1,1.716,.011,.0125,.15,.002),(9,1.712,.009,.0085,.2,.004),(17,1.710,.011,.0135,.25,.002),(26,1.704,.009,.0095,.3,.005),(35,1.697,.012,.0140,.3,.003),(45,1.684,.009,.0095,.35,.006),(54,1.668,.012,.0115,.45,.004),(65,1.640,.010,.0085,.6,.006),(75,1.606,.011,.0095,.8,.006),(88,1.585,.009,.0080,.8,.006)],1500,-.10)
def braid(C_,a,br,per,nh,seed,taper,name='braid',up=(0,1,0),sc=1.,fr=0):
    rg=np.random.default_rng(seed);m=len(C_);T=norm(np.gradient(C_,axis=0));U=norm(np.cross(T,np.broadcast_to(np.asarray(up,float),T.shape)));W=norm(np.cross(U,T));W*=np.sign((W*(C_-c)).sum(1).mean());sl=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C_,axis=0),axis=1))];tp=np.interp(sl/sl[-1],*taper);pr=per*np.interp(sl/sl[-1],[0,.3,1],[1.,1.08,.86]);phs=np.r_[0,np.cumsum(np.diff(sl)/pr[1:])]*2*np.pi
    for k in range(3):
        ph=phs+k*2*np.pi/3;off=(a*np.sin(ph)*tp)[:,None]*U+(a*.62*np.sin(2*ph)*tp)[:,None]*W;cc=C_+off;t=norm(np.gradient(cc,axis=0));u=norm(np.cross(t,W));w=np.cross(u,t);BR.append((cc,u,w,br*tp))
        r=np.sqrt(rg.random(nh))[:,None];an=rg.random(nh)[:,None]*2*np.pi;tone=np.clip(.34+.60*vn(np.cos(an)*2.6,np.sin(an)*2.6,r*2,seed+k)+rg.normal(0,.15,(nh,1)),0,.8);an=an+sl[None]*7;r=r*(1+.10*vn(sl[None]*60,np.arange(nh)[:,None]*.5,0,seed+k))
        # flat, wide sections; thinner where they dive under the next one
        dep=np.cos(0)*np.sin(2*ph);wf=1.16+.10*dep;hf=.80+.12*dep
        P=cc[None]+(r*np.cos(an)*br*tp*wf)[...,None]*u[None]+(r*np.sin(an)*br*tp*hf)[...,None]*w[None]+rg.normal(0,.00035,(nh,1,3));add(name,P,np.full(P.shape[:2],.00010*sc),'hair');DB.append(np.clip(tone+.50*np.clip(-dep-.15,0,1)[None],0,.95).ravel())
    n=nh//14;i=rg.integers(5,m-14,n);dd=norm(rg.normal(size=(n,3)));F=np.stack([C_[np.minimum(i+j,m-1)] for j in range(12)],1)+(dd*(a+br)*.95)[:,None]*(np.linspace(.9,1.15,12)[None,:,None])*tp[i][:,None,None];add('fly',F,np.full(F.shape[:2],.00004),'hair')
DB=[];BR=[]
braid(CB,.0165,.0138,.112,1900,5,([0,.05,.12,.22,.36,.62,.85,1],[.30,.62,.85,1.0,1.10,1.0,.82,.55]))
# tie and tail
rt=np.random.default_rng(3);nt=900;a0=CB[-1];tail0=a0+rt.normal(0,.0045,(nt,1,3))*np.array([1,1,.3]);s=np.linspace(0,1,16)[None,:,None];L=rt.uniform(.55,1.1,(nt,1,1));tl=tail0+s*np.array([-.002,.014,-.108])*L+np.sin(np.pi*s**.8)*rt.normal(0,.0065,(nt,1,3))*np.array([1,1,0])+np.array([0,.006,0])*np.sin(np.pi*s);add('tail',tl,np.linspace(.00010,.00003,16)[None]*np.ones((nt,1)),'hair')
q=np.linspace(0,2*np.pi*4,140);T=norm(CB[-1]-CB[-6]);u=norm(np.cross(T,[0,1,0]));w=np.cross(u,T);tie=CB[-1]-T*.004+(.0115*np.cos(q))[:,None]*u+(.0115*np.sin(q))[:,None]*w+T*(q/q[-1]*.013)[:,None];OUT.clear();tube('tie',tie,.0018,'leather',n=8)
# a few loose strands at the temples and nape (seen in the head pictures)
for sg in(1,-1):
    for j,(x,y,dz,L,sw,n) in enumerate(((.066,-.074,.044,.150,.010,4),(.070,-.060,.026,.128,.006,4),(.072,-.040,.012,.075,.012,5),(.045,.030,-.060,.060,.010,8))):
        rr=np.random.default_rng(60+j+5*(sg>0));t=np.linspace(0,1,30);p0=np.array([sg*x,y,ez+dz]);d=norm(p0-c);p0=c+d*(rad(d)+.003);P=p0[None,None]+rr.normal(0,.0014,(n,1,3))+np.stack([sg*(.012*np.sin(np.pi*.8*t)+sw*np.sin(t*5+j)*t*.7),-.006*np.sin(np.pi*t)+.012*t,-L*t],-1)[None]*rr.uniform(.8,1.06,(n,1,1))+rr.normal(0,.0025,(n,1,3))*t[None,:,None]*.8;q=P-c;rq=np.linalg.norm(q,axis=-1);mn=rad(norm(q),RR)+.0025;P=c+norm(q)*np.where(P[...,2]>1.52,np.maximum(rq,mn),rq)[...,None];add('loose',P,np.linspace(.00011,.00005,30)[None]*np.ones((n,1)),'hair')
# brows, traced from the front head picture
fx,fz=frame(b)
def surf(x,z): h=bv.ray_cast([x,-.4,z],[0,1,0]);return np.array(h[0]),np.array(h[1])
B=[];br=np.random.default_rng(8);bw=[(18,349),(46,340),(84,331),(110,327),(138,340)]
for sg in(1,-1):
    for _ in range(2):
        t=br.random()**.95;xp,yp=np.interp(t,[0,.25,.55,.75,1],[p[0] for p in bw]),np.interp(t,[0,.25,.55,.75,1],[p[1] for p in bw]);x=xp*KH;z=fz(yp);th=np.interp(t,[0,.15,.6,1],[6.,9.,7.,1.7])*KH
        if sg>0 and abs(t-.66)<.028 and br.random()<.85: continue      # the scar cuts through her left brow
        p,n=surf(sg*(x+br.normal(0,.0005)),z+br.uniform(-1,1)*th);u=np.array([sg*np.interp(t,[0,.2,1],[.35,.85,1]),.35*t+.1,np.interp(t,[0,.25,.65,1],[.9,.45,.10,-.45])])+br.normal(0,.13,3);u-=n*(u@n);u=norm(u);L=br.uniform(.0045,.0085);s=np.linspace(0,1,6)[:,None];B.append(p+u*L*s+n*(.0009*np.sin(np.pi*s*.8)+.0002))
add('brow',np.array(B),np.linspace(.00004,.000015,6)[None]*np.ones((len(B),1)),'brow')
eo,ei,lt,lb=[V[k] for k in(6799,7770,11465,6828)];L_=[]
for up,mid,nn,ln in((1,lt,150,.0052),):
    C2=spline([ei,ei*.5+mid*.5+[0,-.0008,(.0016 if up else -.0012)],mid,eo*.45+mid*.55+[0,0,(.0012 if up else -.0010)],eo],60)
    for _ in range(nn):
        t=br.uniform(.08,1);k=t*58;p=C2[int(k)]+(C2[int(k)+1]-C2[int(k)])*(k%1)+[0,-.0010,0];d=norm(np.array([(t-.45)*.9,-1,.05 if up else -.45])+br.normal(0,.08,3));s=np.linspace(0,1,7)[:,None];l=ln*br.uniform(.7,1.1)*np.interp(t,[0,.6,1],[.6,1,1.1]);q=p+d*l*s+np.array([0,0,1. if up else -.6])*l*.35*s**2
        for sg in(1,-1): L_.append(q*[sg,1,1])
add('lash',np.array(L_),np.linspace(.00014,.00002,7)[None]*np.ones((len(L_),1)),'lash')
pickle.dump(dict(c=c,CB=CB,strands=BR,az=az,el=el,R0=R0,ez=ez),open(W_+'/braid.pkl','wb'));pickle.dump((DK,DB),open(W_+'/dk.pkl','wb'));pickle.dump(S,open(W_+'/hair2.pkl','wb'));pickle.dump(OUT,open(W_+'/hairgeo2.pkl','wb'));print(len(S),sum(len(x[1]) for x in S))
