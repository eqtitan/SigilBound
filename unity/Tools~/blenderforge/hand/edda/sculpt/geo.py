"""Ash-Oath Warden: the outfit, piece by piece, placed from pixel positions measured on the front, side and back pictures."""
import sys,pickle;sys.path.insert(0,__import__('os').path.dirname(__import__('os').path.abspath(__file__)))
from geolib import *
import geolib as G, body
from paths import W
from scipy.interpolate import PchipInterpolator as PC
b=body.build();V=b['V'];J=b['j'];order=b['order'];dn=np.array(order)[b['dom']]
BF=np.array([f for f,g in zip(b['F'],b['G']) if g=='body'])
isin=lambda pre:np.array([any(x.startswith(p) for p in pre) for x in dn])
arm=isin(['upperarm','lowerarm','wrist','metacarpal','finger']);tor=isin(['spine','breast','root','pelvis','clavicle','shoulder','upperleg01','neck01']);head=isin(['head','neck02','neck03','jaw','special','levator','oculi','oris','orbic','risor','tempor','tongue','eye'])
sub=lambda m,al=False:BF[(m[BF].all(1) if al else m[BF].any(1))]
D=np.pi/180
def tab(xs,ys): o=np.argsort(xs);p=PC(np.array(xs,float)[o],np.array(ys,float)[o]);a,c=min(xs),max(xs);return lambda x:p(np.clip(x,a,c))
nrm=lambda a:np.asarray(a,float)/np.linalg.norm(a)
def scr(x,y,segs,w=.0007):
    o=np.zeros(np.shape(x))
    for s in segs: d,l=segd(x,y,s);L=sum(np.hypot(*(np.array(q)-p)) for p,q in zip(s[:-1],s[1:]));o=np.maximum(o,gs(d,w*(1.3-l/L))*(d<.004))
    return o
def rscr(seed,n,x0,x1,y0,y1,L=.03):
    r=np.random.default_rng(seed);o=[]
    for _ in range(n): a=r.uniform(0,np.pi);l=L*r.uniform(.3,1);x,y=r.uniform(x0,x1),r.uniform(y0,y1);o.append([(x,y),(x+l*np.cos(a),y+l*np.sin(a))])
    return o
rim=lambda e,w=.0035,h=.003:h*gs(e-w,w*.85)-.4*h*gs(e-w*2.6,w*.55)
# ---- the outer shell, straight from the outlines of the front, side and back pictures
ZT=[1.47,1.44,1.41,1.38,1.35,1.32,1.29,1.26,1.23,1.20,1.17,1.14,1.11,1.08,1.05,1.02,.99,.96,.93,.90,.87,.84,.81,.78,.75,.70,.66]
HW=tab(ZT,[.110,.128,.145,.156,.164,.169,.172,.173,.172,.167,.158,.150,.146,.149,.156,.164,.174,.184,.195,.203,.212,.219,.223,.227,.232,.239,.244])
FR=tab(ZT,[.092,.106,.128,.146,.157,.170,.182,.186,.182,.176,.168,.158,.153,.152,.153,.155,.156,.157,.158,.160,.163,.167,.171,.175,.179,.185,.190])
BK=tab(ZT,[.098,.108,.118,.126,.131,.134,.135,.134,.133,.131,.127,.123,.120,.118,.117,.116,.117,.121,.128,.136,.142,.146,.149,.152,.155,.159,.162])
def shell(th,z,n=2.25):
    y=np.where(np.cos(th)>0,FR(z),BK(z));return (np.abs(np.sin(th)/HW(z))**n+np.abs(np.cos(th)/y)**n)**(-1/n)
T=Field(V,sub(tor|isin(['upperleg02'])),(0,0,.62),(0,0,1.50),(0,-1,0),(1,0,0),R=.34,nt=260)
tz=lambda z:(np.asarray(z)-.62)/.88
print('body beyond the measured shell by (mm):',[(round(z,2),int(1000*max(float(T.at(a,tz(z)))-float(shell(a,z)) for a in np.linspace(0,6.28,48)))) for z in(1.4,1.35,1.3,1.26,1.2,1.1,1.0,.95)])
gi=np.meshgrid(np.linspace(.62,1.50,260),np.arange(360)*D,indexing='ij');SH=shell(gi[1],gi[0]);T.r=np.minimum(T.r,SH-.004) if 0 else T.r
def onT(th,z,rad): th=np.asarray(th,float);z=np.broadcast_to(z,th.shape);return np.stack([rad*np.sin(th),-rad*np.cos(th),z],-1)
def thx(x,z,back=False):
    th=np.pi if back else 0.
    for _ in range(40): a=np.arcsin(np.clip(x/float(shell(th,z)),-.985,.985));th=.5*th+.5*((np.pi-a) if back else a)
    return th
fp=lambda px,py:(thx(FX(px),Z(py)),float(Z(py)));bp=lambda px,py:(thx(BX(px),BZ(py),True),float(BZ(py)))
# ---- quilted undercoat: torso
quilt=lambda s,per,h:h*(np.abs(np.sin(np.pi*s/per))**.55-1);seamf=lambda s,per:gs(np.abs(np.mod(s/per+.5,1)-.5)*per,.0014)
m=(tor|arm|isin(['neck02','upperleg02']))&(V[:,2]>.98);cutv=lambda sg:((V[:,0]*sg)<.235)
TV,TF,TN=clip_mesh(V,[f for f in sub(m) if np.abs(V[f][:,0]).max()<.24 and V[f][:,2].max()<1.475],[],sub=2,smooth=3);kk=(np.abs(TV[TF][:,:,0]).max(1)<.200)&(TV[TF][:,:,2].max(1)<np.where(np.abs(TV[TF][:,:,0]).max(1)>.155,1.350,2));emit('coatbase',TV+TN*np.where((TV[:,2]>1.19)&(TV[:,2]<1.42),-.0035,.006)[:,None],TF[kk],'wool')
def vest(name,z0,z1,off,nv,nu):
    v,u=grid(nv,nu+1);v,u=v[:,:-1],u[:,:-1];th=u*2*np.pi;z=z1+(z0-z1)*v;r=shell(th,z)-off;x=r*np.sin(th);ft=np.cos(th)>0
    s=th*.155;tr=(sm(.0215,.0195,np.abs(x-.0017))*ft)*(z<1.24);h=(quilt(s+.0185,.0365,.0065)+.0035*fbm(x*14,z*40,th,3,2)*sm(1.2,1.1,z)+.0022*fbm(x*30,z*90,th,2,7))*(1-tr)+tr*(.0025-.0025*gs(x-.0017,.0012)+.0005*fbm(x*90,z*90,0,3,5))
    st=tr*(gs(np.abs(np.abs(x-.0017)-.0165),.0006)*(np.mod(z,.006)<.004));P=onT(th,z,r+h);sheet(name,P,'wool',.004,wrap=True,out=(0,0,1.1),uv=np.stack([s,z],-1),trimc=tr,seam=np.maximum(seamf(s+.0185,.0365)*(1-tr),st));return r
vest('vest',.955,1.30,.006,300,900)
# ---- skirt: two halves, open in front and behind
fs_x=lambda z:.052*np.clip((.962-z)/(.962-.664),0,1.1);bs_x=lambda z:.003+.030*np.clip((.952-z)/(.952-.703),0,1.1)
hem=tab([0,.25,.7,1.2,1.57,2.1,2.7,3.1416],[.664,.668,.700,.728,.741,.736,.716,.703])
def half(sg,seed):
    nv,nu=460,900;v,u=grid(nv,nu);z=.99+(.70-.99)*v
    for _ in range(3):
        t0=np.interp(-z,-np.linspace(1.,.6,60),[thx(fs_x(q)-.0*q,q) for q in np.linspace(1.,.6,60)]);t1=np.pi-np.interp(-z,-np.linspace(1.,.6,60),[np.pi-thx(bs_x(q),q,True) for q in np.linspace(1.,.6,60)]);th=t0+(t1-t0)*u;z=.99+(hem(th)-.99)*v
    r=shell(th,z);R_=shell(th,z);arc=R_[:1]*0+np.cumsum(np.r_['1',np.zeros((nv,1)),np.hypot(np.diff(r*np.sin(th),axis=1),np.diff(r*np.cos(th),axis=1))],axis=1);W=arc[:,-1:]
    sa=np.where(z<.962,arc,9);sb=np.where(z<.952,W-arc,9);e=np.minimum(np.minimum(sa,sb),z-hem(th));tr=sm(.0235,.0220,e);s=(th-.1)*.155
    fo=.010*np.sin(th*7+seed)*v**1.4+.005*vn(th*4,z*5,0,seed);h=(quilt(s,.0365,.0075)+.0030*fbm(th*3,z*34,0,3,seed)+.0016*fbm(th*9,z*90,0,3,seed+3))*(1-tr)+tr*(.0030+.0007*fbm(th*14,z*90,0,3,seed+5))+fo-.004*np.where(z>.955,1,0)
    st=tr*(gs(e-.0185,.0007)+gs(e-.004,.0006)*.6)*(np.mod(arc+z,.007)<.0045);dirt=.8*sm(.08,.0,e)*(1-tr)*sm(-.2,.5,fbm(th*6,z*30,0,3,seed+8))
    P=onT(th,z,r+h);P[...,0]*=sg;sheet('skirt'+'LR'[sg<0],P,'wool',.0045,out=(0,0,.85),uv=np.stack([arc,z],-1),trimc=tr,seam=np.maximum(seamf(s,.0365)*(1-tr),st),dirt=dirt)
    thw=th*sg;T.push(np.mod(thw,2*np.pi),tz(z),r+h)
half(1,3);half(-1,9)
T.r=np.maximum(T.r,np.where((gi[0]>.95)&(gi[0]<1.25),SH-.004,0));T.r=np.maximum(T.r,T.smooth(T.r,(3,5)))
# ---- collar
nkc=(J['neck01']+J['neck02'])/2;NF=Field(V,sub(isin(['neck','spine01','spine02','head','clavicle'])),(0,nkc[1],1.38),(0,nkc[1]-.004,1.58),(0,-1,0),(1,0,0),R=.16,nt=120)
ctop=tab([0,.12,.35,.7,1.2,3.15],[1.434,1.452,1.487,1.518,1.536,1.546]);cbot=tab([0,.6,1.4,3.15],[1.385,1.405,1.448,1.462])
nv,nu=170,700;v,u=grid(nv,nu);th=.012+(2*np.pi-.024)*u;at=np.minimum(th,2*np.pi-th);z=cbot(at)+(ctop(at)-cbot(at))*v
el=(np.abs(np.sin(th)/np.interp(z,[1.40,1.475,1.54],[.108,.090,.076]))**2.2+np.abs(np.cos(th)/np.interp(z,[1.40,1.475,1.54],[.092,.076,.070]))**2.2)**(-1/2.2);r=np.maximum(NF.at(th,(z-1.38)/.2,NF.smooth(NF.r,(5,9)))+.007,el)
e=np.minimum(ctop(at)-z,at*.08);s=th*.085;h=quilt(s,.0265,.0045)*sm(.004,.012,e)+.0045*gs(e-.004,.005)-.002*gs(e-.0115,.0018)+.0015*sm(.03,0,e)*sm(.1,.5,at)+.0015*fbm(th*8,z*50,0,3,6)
P=np.stack([(r+h)*np.sin(th),nkc[1]-(r+h)*np.cos(th),z],-1);sheet('collar',P,'wool',.007,out=(0,nkc[1],1.46),uv=np.stack([s,z],-1),seam=np.maximum(seamf(s,.0265)*sm(.008,.014,e),gs(e-.0115,.001)))
# ---- breast and back plates
def plate(name,back):
    nv,nu=330,520;v,u=grid(nv,nu);A=1.60;a=(2*u-1)*A;s=np.abs(a)
    if not back:
        X=[0,.03,.06,.082,.102,.125,.139,.152,.163];ZZ=[1.394,1.397,1.409,1.432,1.430,1.390,1.350,1.305,1.268];top=tab([abs(thx(x,z)) for x,z in zip(X,ZZ)]+[1.6],ZZ+[1.250]);bot=tab([0,.15,.45,.9,1.3,1.6],[1.212,1.200,1.172,1.152,1.146,1.146])
    else:
        X=[0,.05,.083,.105,.128,.147,.160];ZZ=[1.441,1.442,1.448,1.440,1.390,1.330,1.280];top=tab([np.pi-thx(x,z,True) for x,z in zip(X,ZZ)]+[1.6],ZZ+[1.250]);bot=tab([0,.4,.9,1.6],[1.191,1.180,1.156,1.144])
    th=a if not back else np.pi+a;z=top(s)+(bot(s)-top(s))*v;r=np.maximum(shell(th,z),T.smooth(T.r,(6,9))[0,0]*0+T.at(th,tz(z),TB)+.004);x=r*np.sin(a);ex=np.minimum((A-s)*.17,np.minimum((z-bot(s)),(top(s)-z)*.8))
    h=rim(ex,.0042,.0036)+.0030*sm(.0225,.0205,z-bot(s))*sm(.001,.004,z-bot(s))-.0012*gs(z-bot(s)-.0235,.0012)+.0010*fbm(x*20,z*20,0,3,8+back);sc=scr(x,z,rscr(4+back,16,-.15,.15,1.17,1.40)+[[(.055,1.355),(.085,1.385),(.10,1.392)]])
    if not back:
        h=h+.010*gs(np.hypot((np.abs(x)-.080)/1.15,z-1.272),.052)-.0055*gs(x,.040)*gs(z-1.29,.075);cs=[(-.138,1.320),(-.116,1.290),(-.100,1.250),(-.094,1.205),(-.092,1.152)];d=np.minimum(segd(x,z,cs)[0],segd(-x,z,cs)[0]);h=h-.0022*gs(d,.0016)+.0012*gs(d-.004,.003);ridge=0
    else: h=h-.004*gs(x,.018)*sm(1.16,1.25,z)+.005*gs(np.hypot((np.abs(x)-.075)/1.2,z-1.36),.05)
    h=h-.0008*sc;R=r+.002+h;P=onT(th,z,R);N=sheet(name,P,'steel',.0035,out=(0,0,1.28),scr=sc);T.push(np.mod(th,2*np.pi),tz(z),R)
    k=[(int(q*nv),int(w*nu)) for q,w in((.90,.055),(.90,.945),(.35,.05),(.35,.95))]+([(9,int(nu*w)) for w in(.30,.70)] if not back else []);dome([P[i] for i in k],[N[i] for i in k],.0042,.0026,'brassd');return
TB=T.smooth(T.r,(6,9));plate('backplate',True);plate('breastplate',False)
T.r=T.smooth(T.r,(1.5,1.5))
# bone sternum
hwp=tab([Z(q) for q in(281,285,290,296,300,306,312,320,330,350,365,374,380,385)],[q*KF for q in(19,21,18,11,9,10.5,11,9,7.5,7,8.5,11,9,1)]);nv,nu=300,70;v,u=grid(nv,nu);z=Z(280)+(Z(386)-Z(280))*v;w=hwp(z);x=.0+(2*u-1)*w;TS=T.smooth(T.r,(4,7));th=x/T.at(0*x,tz(z),TS);r=T.at(th,tz(z),TS);q=np.abs(2*u-1);h=.0035+.0075*(1-q)**.8+.0012*gs((q-.72),.10)-.0009*np.abs(fbm(x*120,z*14,0,3,31))
sheet('sternum',onT(th,z,r+h),'bone',.006,out=(0,0,1.28));T.push(np.mod(th,2*np.pi),tz(z),r+h)
# ---- ribbons on any field
def ribbon(name,pts,w,mat='leather',off=.004,th_=.0038,closed=False,n=None,stitch=True,rivets=0,smf=(3,4),push=True,f=T,tf=tz,hfun=None,tip=None,rm='brassd',ends=0):
    P=np.array(pts,float);n=n or 260;C_=spline(P,n) if not closed else spline(np.vstack([P,P[:1]+[2*np.pi,0]]),n)
    fr=f.smooth(f.r,smf);rr=f.at(C_[:,0],tf(C_[:,1]),fr);LL=1. if f is T else np.linalg.norm(f.A1-f.A0);d=np.gradient(C_,axis=0);dm=np.stack([d[:,0]*rr,d[:,1]*LL],1);dm/=np.linalg.norm(dm,axis=1,keepdims=True);nm=np.stack([-dm[:,1],dm[:,0]],1);nw=max(13,int(w/.0016));q=np.linspace(-.5,.5,nw);W=np.broadcast_to(w,n).copy()
    sl0=np.r_[0,np.cumsum(np.hypot(np.diff(C_[:,0])*rr[1:],np.diff(C_[:,1])*LL))]
    if tip: W=W*np.clip((sl0[-1]-sl0)/tip,.06,1)**.8
    th=C_[:,0][:,None]+q[None]*(W*nm[:,0]/rr)[:,None];z=C_[:,1][:,None]+q[None]*(W*nm[:,1]/LL)[:,None];sl=sl0[:,None]*np.ones_like(q)
    e=(.5-np.abs(q))[None]*W[:,None]
    if ends or tip: e=np.minimum(e,np.minimum(sl if ends!=2 else 9,sl0[-1]-sl))
    h=off+.0014*(1-gs(e,.0022))-.0007*gs(e-.0055,.0012);st=np.zeros_like(th)
    if stitch: st=gs(e-.0055,.0008)*(np.mod(sl,.006)<.004);h=h+.0008*st
    h=h+.0007*fbm(sl*60,q[None]*w*60,0,3,int(abs(P[0,0])*50)%90)
    if hfun is not None: h=h+hfun(sl,q[None]*W[:,None])
    base=np.maximum(f.at(th,tf(z),fr),f.at(th,tf(z)));base=gaussian_filter(base,(3,1.5));R=base+h;Q=f.pos(th,tf(z),R);cc=f.pos(np.zeros(1),tf(np.array([C_[:,1].mean()])),np.zeros(1))[0]
    N=sheet(name,Q,mat,th_,out=cc,uv=np.stack([sl,q[None]*W[:,None]],-1),stitch=st)
    if rivets: k=np.linspace(0,n-1,rivets+2).astype(int)[1:-1];dome(Q[k,nw//2],N[k,nw//2],.0042,.0028,rm)
    if push: f.push(np.mod(th,2*np.pi),tf(z),R)
    return Q,N
def buckle(c,n,t,w,h,r=.0026,mat='brass',pin=True,name='buckle'):
    """rectangular frame at c: n outward, t along the strap, w along it, h across"""
    c,n,t=np.array(c,float),nrm(n),np.array(t,float);t=nrm(t-n*(t@n));s=np.cross(n,t);q=np.linspace(0,2*np.pi,80,endpoint=False);sq=lambda f:np.sign(f)*np.abs(f)**.45;C_=c+(sq(np.cos(q))*w/2)[:,None]*t+(sq(np.sin(q))*h/2)[:,None]*s+n*r*.9;tube(name,C_,r,mat,closed=True,up=tuple(n),n=10)
    if pin: tube(name+'pin',np.stack([c-t*w*.42+n*r,c+n*(r*1.9),c+t*w*.52+n*(r*1.9)]),r*.62,mat,up=tuple(n),n=8)
def buckT(th,z,w,h,tdir,lift=.003,r=.0026,f=T,tf=tz,**k):
    fr=f.smooth(f.r,(3,4));g=lambda a,c:f.pos(np.array(a),tf(np.array(c)),np.array(max(float(f.at(a,tf(c),fr)),float(f.at(a,tf(c))))+lift));c=g(th,z);LL=1. if f is T else np.linalg.norm(f.A1-f.A0);du=(g(th+.05,z)-g(th-.05,z));dv=g(th,z+.01/LL)-g(th,z-.01/LL);n=np.cross(du,dv);n*=np.sign(n@(c-f.pos(np.zeros(1),tf(np.array([z])),np.zeros(1))[0]));buckle(c,n,nrm(du)*tdir[0]+nrm(dv)*tdir[1],w,h,r,**k);return c,nrm(n)
wr=lambda fz,n=25:[(x,fz(x)) for x in np.linspace(-np.pi,np.pi,n)[:-1]]
# waist: two crossing straps, war belt, slanted third belt
T.r=np.maximum(T.r,T.smooth(T.r,(2,3)))
ribbon('third',wr(lambda a:.990+.028*np.sin(a)+.006*np.cos(a)),.036,closed=True,n=900,smf=(6,8),off=.003)
ribbon('crossA',wr(lambda a:1.117+.040*np.sin(a)),.034,closed=True,n=900,smf=(4,6),off=.002);ribbon('crossB',wr(lambda a:1.112-.043*np.sin(a)),.034,closed=True,n=900,smf=(4,6),off=.003)
ribbon('crossBend',[(thx(.030,1.105)+.02,1.108),(thx(.075,1.087),1.088),(thx(.118,1.070),1.068)],.036,off=.004,tip=.022,smf=(3,4))
buckT(thx(.045,1.10),1.101,.030,.046,(1,-.35),lift=.004)
for x,z,a in((-.058,1.150,-.7),(.058,1.150,.7)): Q=buckT(thx(x,z),z,.012,.040,(1,a*.6),lift=.004,pin=False,r=.0022)
bz=lambda a:1.029-.018*np.cos(a)
ribbon('warbelt',wr(bz),.058,closed=True,n=1000,smf=(6,8),off=.007,th_=.005)
for x in(-.099,.049,.078): c=thx(x,1.012);ribbon('keeper',[(c,bz(c)+.034),(c,bz(c)),(c,bz(c)-.034)],.016,off=.004,n=60,stitch=False,push=False)
for x in(-.075,-.055,.020,.038): a=thx(x,1.01);P_=T.pos(np.array(a),tz(np.array(bz(a))),np.array(float(T.at(a,tz(bz(a))))));dome([P_],[P_*[1,1,0]],.0028,.0006,'dark')
ribbon('belttail',[(thx(.030,1.0)+.02,1.008),(thx(.075,1.0),.998),(thx(.122,.99),.982)],.052,off=.006,tip=.030,th_=.005)
buckT(thx(-.012,1.01),1.010,.050,.070,(1,0),lift=.0045,r=.0038)
# the hanging end of the belt
Q,N=ribbon('hang',[(thx(.0925,1.0),1.012),(thx(.0925,.93),.93),(thx(.0925,.86),.828)],.041,off=.006,tip=.024,th_=.005,smf=(6,8))
k=[i for i in range(260) if Q[i,Q.shape[1]//2,2]<.852];NN=gaussian_filter(N,(12,6,0))[k];NN/=np.linalg.norm(NN,axis=-1,keepdims=True);QQ=gaussian_filter(Q,(4,2,0),mode='nearest')[k];QQ=.5*QQ+.5*Q[k];sheet('hangtip',QQ+NN*.0030,'brass',.007,out=(0,0,.85))
# diagonal strap over the back: right shoulder to left waist
ribbon('backstrap',[bp(478,288),bp(440,335),bp(395,372),bp(350,405),bp(318,430)],.030,off=.002,rivets=0)
# side buckled straps at the breastplate
for sg in(1,-1):
    Q,N=ribbon('sidestrap',[(sg*(1.57-.24),1.180),(sg*1.57,1.178),(sg*(1.57+.30),1.176)],.026,off=.002,ends=1,push=False);k=[(30,3),(30,-4),(60,3),(60,-4)];dome([Q[i] for i in k],[N[i] for i in k],.0030,.002,'brassd')
# ---- straps over the shoulders, laid on the coat
bvC=BVHTree.FromPolygons((TV+TN*.006).tolist(),TF.tolist())
def over(name,pts,w,lift,mat='leather',sgn=1,**k):
    C_=spline(np.array(pts),90);nn=[]
    for i,c in enumerate(C_):
        h=bvC.find_nearest(c.tolist());n=np.array(h[1]);n*=np.sign(n@(c-np.array([c[0]*.3,.0,1.30])));C_[i]=np.array(h[0])+n*lift;nn.append(n)
    C_=gaussian_filter1d(C_,3,axis=0,mode='nearest');nn=gaussian_filter1d(np.array(nn),6,axis=0);t=np.gradient(C_,axis=0);t/=np.linalg.norm(t,axis=1,keepdims=True);sd=np.cross(nn,t);sd/=np.linalg.norm(sd,axis=1,keepdims=True);q=np.linspace(-.5,.5,19);sl=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C_,axis=0),axis=1))];e=(.5-np.abs(q))[None]*w+0*sl[:,None];st=gs(e-.005,.0008)*(np.mod(sl[:,None],.006)<.004)
    P=C_[:,None]+q[None,:,None]*w*sd[:,None]+nn[:,None]*(.0014*(1-gs(e,.002)))[...,None];N=sheet(name,P,mat,.005,out=(C_[45][0]*.5,0,1.30),stitch=st);return P,N
for sg in(1,-1):
    P,N=over('shstrap',[(sg*.094,-.112,1.405),(sg*.100,-.080,1.445),(sg*.106,-.02,1.47),(sg*.106,.05,1.465),(sg*.098,.105,1.425)],.032,.010);dome([P[8,9],P[-9,9]],[N[8,9],N[-9,9]],.0045,.003,'brassd')
# throat strap
tzz=lambda th:Z(261)
ribT=Field(V,sub(tor|head),(0,0,1.36),(0,0,1.50),(0,-1,0),(1,0,0),R=.2,nt=80);rr=lambda x,z:None
x=np.linspace(-.052,.056,120);yc=np.interp(np.abs(x),[0,.03,.06,.09],[-.112,-.110,-.099,-.075])-.004;q=np.linspace(-.5,.5,17);zc=Z(261)-.0*x;e=(.5-np.abs(q))[None]*.022;st=gs(e-.004,.0007)*(np.mod(x[:,None],.005)<.0034)
P=np.stack([x[:,None]+0*q,yc[:,None]-.0012*(1-gs(e,.002)),zc[:,None]+q*np.where(x>.045,.022*np.clip((.0565-x)/.0115,.1,1),.022)[:,None]],-1);sheet('throat',P,'leather',.004,out=(0,.1,1.42),stitch=st);buckle((-.012,-.1165,Z(261)),(0,-1,.1),(1,0,0),.024,.031,.0024);dome([(-.040,-.112,Z(261)),(.036,-.113,Z(261))],[(0,-1,0)]*2,.0035,.0022,'brassd')
# ---- left pauldron: every section is a slice at one depth, from the inner arch to the scalloped rim
def pauld(name,ys,arch,xi,rimz,rimx,mat,brass=1,seed=0,flare=.010,fat=2.45,bw=.0200,nv=230,nu=420,riv=True):
    v,u=grid(nv,nu);y=ys[0]+(ys[1]-ys[0])*u;a=v*np.pi/2;x0,z0,x1,z1=xi(y),arch(y),rimx(y),rimz(y);p=2/fat
    x=x0+(x1-x0)*np.sin(a)**p;z=z1+(z0-z1)*np.cos(a)**p;y=y+0.;P=np.stack([x,y,z],-1);N=gnorm(P);N*=np.sign((N*(P-[.17,.03,1.36])).sum(-1).mean())
    sv=np.r_['0',np.zeros((1,nu)),np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=-1),axis=0)];su=np.r_['1',np.zeros((nv,1)),np.cumsum(np.linalg.norm(np.diff(P,axis=1),axis=-1),axis=1)];L=sv[-1:]
    e=np.minimum(np.minimum(sv,L-sv),np.minimum(su,su[:,-1:]-su));sc=scr(sv,su,rscr(seed,9,.03,.14,.05,.25));h=flare*sm(.020,0,L-sv)+.0012*fbm(x*18,y*18,z*18,3,seed)-.0008*sc
    br=sm(bw+.0007,bw-.0007,e) if brass else 0*e;h=h+(.0022*br+rim(e,.0028,.0022) if brass else rim(e,.004,.0036));P=P+N*h[...,None];sheet(name,P,mat,.0035,out=(.15,.03,1.33),brass=br,scr=sc*(1-br))
    if riv: k=[(int(nv*a_),int(nu*b_)) for a_,b_ in riv] if riv is not True else [(int(nv*.62),int(nu*.085)),(int(nv*.80),int(nu*.32)),(int(nv*.80),int(nu*.68)),(int(nv*.62),int(nu*.915)),(int(nv*.10),int(nu*.5))];dome([P[i] for i in k],[N[i] for i in k],.0045,.0028,'brassd')
    return P,N
ar=tab([-.097,-.085,-.05,.022,.06,.106,.144,.158],[1.375,1.400,1.445,1.491,1.495,1.475,1.430,1.385]);xiL=tab([-.097,-.05,.022,.06,.11,.158],[.106,.138,.172,.174,.150,.104])
rz=tab([-.097,-.078,-.046,-.023,.0,.03,.06,.083,.106,.138,.158],[1.332,1.318,1.345,1.314,1.322,1.334,1.330,1.316,1.345,1.318,1.332]);rx=tab([-.097,-.078,-.046,-.023,.0,.03,.06,.083,.106,.138,.158],[.140,.156,.192,.232,.272,.296,.284,.246,.200,.160,.138])
Pp,_=pauld('pauldronL',(-.097,.158),ar,xiL,rz,rx,'steel',seed=3)
# its standing flange and the fin
nv,nu=60,300;v,u=grid(nv,nu);y=-.096+.253*u;oz=tab([-.097,-.078,-.034,.037,.08,.106,.140,.158],[1.385,1.458,1.518,1.547,1.535,1.513,1.450,1.392]);fx=xiL(y)+(-.022*v+.006*np.sin(v*np.pi/2)*0)*np.sin(np.pi*u)**.6;z=ar(y)-.004+(oz(y)-ar(y)+.004)*v;e=(1-v)*np.maximum(oz(y)-ar(y),1e-4);P=np.stack([fx-.0,y-.010*v*np.cos(np.pi*u)*0,z],-1);sheet('flange',P+np.array([1.,0,0])*(.0028*gs(e-.003,.003))[...,None],'steel',.0045,out=(-1,0,1.4),scr=scr(y,z,rscr(8,5,-.08,.13,1.45,1.53,.02)))
fb=spline([(.176,-.046,1.386),(.212,-.012,1.418),(.243,.040,1.432),(.212,.092,1.418),(.176,.126,1.386)],260);fe=spline([(.176,-.050,1.386),(.236,-.022,1.440),(.291,.040,1.484),(.236,.102,1.440),(.176,.130,1.386)],260);v,u=grid(60,260);P=fb[None]-.006*np.array([.6,0,.8])+v[...,None]*(fe-fb+.006*np.array([.6,0,.8]))[None];wd=np.linalg.norm(fe-fb,axis=1)[None];e=(1-v)*wd;mid=np.sin(np.pi*u)**.5
for q,s_ in((.0045,1),(-.0045,-1)):
    pass
Nf=gnorm(P);Nf*=np.sign((Nf[...,2]).mean());th_f=(.0075*(1-v)+.0022)*mid
br=sm(.0085,.007,e);Pu=P+Nf*(th_f+.0018*br)[...,None];Pl=P-Nf*(th_f+.0018*br)[...,None];sheet('finU',Pu,'steel',.0015,out=(.24,.04,1.30),brass=br);sheet('finL',Pl[:,::-1],'steel',.0015,out=(.24,.04,1.60),brass=br[:,::-1]);tube('finrim',fe,.0032*np.sin(np.pi*np.linspace(0.02,.98,260))**.3,'brass',n=10)
# lower lames wrap the arm
sh,elb,wri=J['upperarm01.L'],J['lowerarm01.L'],J['wrist.L'];ax=nrm(elb-sh);La=np.linalg.norm(elb-sh);o1=nrm(np.array([1,.0,0])-ax*ax[0]);o2=np.cross(o1,ax);o2*=np.sign(o2[1])
def wrapA(name,a0,a1,tf0,tf1,rad,mat,c0=None,axv=None,L=None,e1=None,e2=None,nv=110,nu=260,seed=0,fn=None,th_=.0035,riv=(),rm='brassd',thv=None):
    """plate wrapped round a limb: angle a from e1 towards e2, length t from c0"""
    c0=sh+np.array([0,.020,0]) if c0 is None else c0;axv=ax if axv is None else axv;L=La if L is None else L;e1=o1 if e1 is None else e1;e2=o2 if e2 is None else e2
    v,u=grid(nv,nu);a=a0+(a1-a0)*u;t=tf0(a)+(tf1(a)-tf0(a))*v;r=rad(a,t);e=np.minimum(np.minimum(u,1-u)*(a1-a0)*r,np.minimum(v,1-v)*np.abs(tf1(a)-tf0(a))*L);h,at=fn(a,t,u,v,e) if fn else (0,{});R=r+h;P=c0+(axv*L)*t[...,None]+R[...,None]*(np.cos(a)[...,None]*e1+np.sin(a)[...,None]*e2);N=sheet(name,P,mat,th_,out=c0+axv*L*t.mean(),uv=np.stack([a*r,t*L],-1),**at)
    if riv: k=[(int(nv*x),int(nu*y)) for x,y in riv];dome([P[i] for i in k],[N[i] for i in k],.0042,.0028,rm)
    return P,N
def pl(seed,ridge=0,rw=.004,n=4,band=0): 
    def f(a,t,u,v,e): sc=scr(a*.07,t*.25,rscr(seed,n,-.1,.1,0,.3,.025));return rim(e,rw,.0034)+.0010*fbm(a*1.6,t*7,0,3,seed)-.0008*sc,dict(scr=sc)
    return f
def lea(seed,sew=.0065):
    def f(a,t,u,v,e): st=gs(e-sew,.0008)*(np.mod(a*.07+t*.27,.006)<.004);return .0022*(1-gs(e,.003))-.0008*gs(e-sew-.002,.0014)+.0009*fbm(a*2,t*8,0,4,seed)+.0008*st,dict(stitch=st)
    return f
tilt=lambda k,c:(lambda a:c+k*np.cos(a)*1.)   # keeps the edges level although the arm slants
ra=lambda k:(lambda a,t:.0675+k+.004*np.cos(a)+.010*np.clip(t-.5,-1,1)*0)
i0=len(OUT);wrapA('lame2',-1.65,1.65,tilt(.02,.40),tilt(.075,.585),ra(.000),'steel',seed=1,fn=pl(21),riv=((.72,.10),(.72,.90)));wrapA('lame1',-1.70,1.70,tilt(.02,.22),tilt(.075,.425),ra(.005),'steel',seed=2,fn=pl(22),riv=((.72,.10),(.72,.90)))
# ---- right shoulder: steel cap, leather pad, leather plate (built on the left, then moved across)
def flip(i0):
    for i in range(i0,len(OUT)): n,V_,F_,m_,at=OUT[i];OUT[i]=(n+'_R',V_*np.array([-1,1,1],'f4'),F_[:,::-1].copy(),m_,at)
i0=len(OUT)
arR=tab([-.090,-.05,.03,.11,.150],[1.375,1.432,1.470,1.432,1.375]);xiR=tab([-.090,-.05,.03,.11,.150],[.130,.150,.165,.150,.130]);rzR=tab([-.090,-.060,-.03,.03,.09,.12,.150],[1.336,1.318,1.325,1.343,1.325,1.318,1.336]);rxR=tab([-.090,-.060,-.03,.03,.09,.12,.150],[.168,.208,.250,.283,.250,.208,.168])
pauld('capR',(-.090,.150),arR,xiR,rzR,rxR,'steel',brass=0,seed=13,riv=((.80,.22),(.80,.78),(.6,.10),(.6,.90)))
nv,nu=110,360;v,u=grid(nv,nu);w=2*u-1;yt=.03+.128*np.sin(w*np.pi/2*1.0);top=np.cos(w*np.pi/2);pt=.026*(1-np.abs(2*v-1)*1.0)*sm(.55,1.,np.abs(w))
xx=(.102+.033*top)+(.094-.001*top)*v;zz=1.380+.094*top**.8-(.014+.020*top)*v**1.5*1.0-pt+.010*np.sin(np.pi*v)*top;yy=yt-np.sign(w)*(-.0+.012*v)*(1-top);P=np.stack([xx,yy,zz],-1);N=gnorm(P);N*=np.sign(N[nv//2,nu//2,2]);sv=np.r_['0',np.zeros((1,nu)),np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=-1),axis=0)];su=np.r_['1',np.zeros((nv,1)),np.cumsum(np.linalg.norm(np.diff(P,axis=1),axis=-1),axis=1)];e=np.minimum(np.minimum(sv,sv[-1:]-sv),np.minimum(su,su[:,-1:]-su));st=gs(e-.010,.0009)*(np.mod(sv+su,.007)<.0045)
P=P+N*(.007+.004*gs(e-.004,.004)-.0018*gs(e-.0105,.0018)+.0012*fbm(xx*30,yy*30,zz*30,4,5)+.0008*st)[...,None];sheet('padR',P,'redleather',.007,out=(.14,.03,1.32),stitch=st)
wrapA('plateR',-1.55,1.55,tilt(.02,.26),tilt(.075,.565),ra(.002),'redleather',fn=lea(41,.009),th_=.005,riv=((.85,.10),(.85,.90)));flip(i0)
# ---- arms, both sides alike
i0=len(OUT);fa=nrm(wri-elb);Lf=np.linalg.norm(wri-elb)
C_=spline([sh+[-.050,.030,-.004],sh+[.002,.034,-.032],sh+ax*La*.5+[0,.014,0],sh+ax*La*.86,elb+fa*Lf*.10+[0,.004,0],elb+fa*Lf*.26,elb+fa*Lf*.36],340);C_=gaussian_filter1d(C_,9,axis=0,mode='nearest');s=np.r_[0,np.cumsum(np.linalg.norm(np.diff(C_,axis=0),axis=1))];Tn=np.gradient(C_,axis=0);Tn/=np.linalg.norm(Tn,axis=1,keepdims=True);E1=np.array([1.,0,0])-Tn*Tn[:,:1];E1/=np.linalg.norm(E1,axis=1,keepdims=True);E2=np.cross(E1,Tn);nu=420;a=np.linspace(0,2*np.pi,nu,endpoint=False);r=np.interp(s/s[-1],[0,.12,.35,.6,.75,.9,1],[.044,.050,.0580,.0575,.0555,.0500,.0480])[:,None];S_=s[:,None]+0*a
inner=np.clip(np.cos(a-np.pi*1.25)[None],0,1);bend=gs(S_-La-.05,.075);h=quilt(a[None]*.058+.004*np.sin(S_*20),.0364,.0058)+.0050*fbm(np.cos(a)[None]*1.2+S_*12,S_*26,np.sin(a)[None]*1.2,3,51)*(.45+.55*bend)+.0050*bend*inner*np.sin(S_*170+2*np.sin(a)[None])+.0016*fbm(np.cos(a)[None]*4,S_*70,np.sin(a)[None]*4,3,52)
P=C_[:,None]+(r+h)[...,None]*(np.cos(a)[None,:,None]*E1[:,None]+np.sin(a)[None,:,None]*E2[:,None]);sheet('sleeve',P,'wool',.004,wrap=True,out=None if 0 else C_.mean(0),uv=np.stack([a[None]*.058+0*S_,S_],-1),seam=seamf(a[None]*.058+.004*np.sin(S_*20),.0364))
full=lambda c,k=0:(lambda a:c+k*np.cos(a)+0*a)
band=lambda w:(lambda a,t,u,v,e:((.0016*(1-gs(np.minimum(v,1-v)*w,.0022))+.0006*fbm(a*3,t*30,0,3,9)),dict(stitch=gs(np.minimum(v,1-v)*w-.004,.0008)*(np.mod(a*.06,.006)<.004))))
wrapA('armband1',-np.pi,np.pi,full(.60,.05),full(.69,.05),lambda a,t:.0615+0*a,'leather',fn=band(.024),nv=24)
f1=nrm(np.array([1,.0,0])-fa*fa[0]);f2=np.cross(f1,fa);f2*=np.sign(f2[1]);FA=dict(c0=elb+np.array([-.004,.0,0]),axv=fa,L=Lf,e1=f1,e2=f2)
wrapA('armband2',-np.pi,np.pi,full(.945,.02),full(1.04,.02),lambda a,t:.0545+0*a,'leather',fn=band(.026),nv=24)
rb=lambda a,t:np.interp(t,[.1,.4,.7,1.0,1.1],[.0525,.0510,.0450,.0400,.0390])
wrapA('bracer',-np.pi,np.pi,full(.17,.03),full(1.03),rb,'leather',nv=200,nu=300,fn=lambda a,t,u,v,e:(.0012*fbm(a*2,t*12,0,4,61)+.0022*gs(np.minimum(v,1-v)*.2-.003,.003)+.0014*np.sin(t*60+a)*sm(.8,1,t),{}),**FA)
for q in(.40,.72): wrapA('brstrap',-np.pi,np.pi,full(q),full(q+.095),lambda a,t:rb(a,t)+.0030,'leather',fn=band(.023),nv=24,**FA)
for q in(.447,.767):
    an_=-1.95;c=FA['c0']+fa*Lf*q;n=np.cos(an_)*f1+np.sin(an_)*f2;buckle(c+n*(float(rb(0,q))+.0052),n,np.cross(n,fa),.021,.030,.0022)
rv=lambda a,t:np.interp(t,[-.05,.1,.5,.96],[.0690,.0650,.0560,.0480])
wrapA('vambrace',-1.60,1.02,lambda a:.10-.105*np.cos((a+.29)*1.15),lambda a:.945+0*a,rv,'steel',nv=300,nu=300,fn=pl(63,rw=.0042,n=7),riv=((.10,.30),(.10,.70),(.22,.09),(.22,.91),(.42,.06),(.42,.94),(.88,.10),(.88,.90)),**FA)
# elbow cup, behind and outside, with its fans
xa=nrm(ax+fa);g1=nrm(np.array([.35,1,.12])-xa*(np.array([.35,1,.12])@xa));g2=np.cross(g1,xa);g2*=np.sign(g2[0])
def cup(a,t,u,v,e): w=np.abs(2*v-1);return .024*np.cos(np.clip(t,-1,1)*np.pi/2)**.8*np.clip(1-(a/1.9)**2,0,1)+.0030*gs(t,.05)-.0020*gs(np.abs(t)-.62,.035)+rim(e,.004,.0034)+.0010*fbm(a*1.5,t*3,0,3,66),dict(scr=scr(a*.06,t*.06,rscr(67,6,-.08,.08,-.05,.05,.02)))
wrapA('couter',-1.62,1.62,lambda a:-1.+.45*np.abs(a/1.62)**2,lambda a:1.-.45*np.abs(a/1.62)**2,lambda a,t:.0625+0*a,'steel',c0=elb+np.array([-.003,-.007,-.004]),axv=xa,L=.066,e1=g1,e2=g2,nv=200,nu=300,fn=cup)
def patch(c,n,up,poly,mat,off=0.,dm=.008,name='patch',th_=.004,rs=1,rivets=((0,0),),brass=0,facet=0):
    """a plate with a polygon outline (metres, right/up), domed, lying on normal n"""
    c=np.array(c,float);n=nrm(n);up=np.array(up,float);up=nrm(up-n*(up@n));rt=np.cross(up,n);poly=np.array(poly,float);cc=poly.mean(0);q=poly-cc;ang=np.arctan2(q[:,1],q[:,0]);o=np.argsort(ang);q=q[o];nu=240;aa=np.linspace(-np.pi,np.pi,nu,endpoint=False);R=np.zeros(nu)
    for i in range(len(q)):
        A_,B_=q[i],q[(i+1)%len(q)];d=np.stack([np.cos(aa),np.sin(aa)],1);den=d[:,0]*(B_-A_)[1]-d[:,1]*(B_-A_)[0];t=(A_[0]*(B_-A_)[1]-A_[1]*(B_-A_)[0])/np.where(np.abs(den)<1e-9,1e-9,den);s_=(A_[0]*d[:,1]-A_[1]*d[:,0])/np.where(np.abs(den)<1e-9,1e-9,den);k=(t>0)&(s_>=-1e-6)&(s_<=1+1e-6);R=np.where(k,np.maximum(R,t),R)
    R=gaussian_filter1d(R,rs,mode='wrap');v,u=grid(60,nu+1);v,u=v[:,:-1],u[:,:-1];v=np.sin(v*np.pi/2)**.9;rr=v*R[None];X=rr*np.cos(aa)[None]+cc[0];Y=rr*np.sin(aa)[None]+cc[1];e=(1-v)*R[None];h=off+dm*(1-v**2)+rim(e,.0034,.0030)+.0006*fbm(X*50,Y*50,0,3,7)
    P=c+X[...,None]*rt+Y[...,None]*up+h[...,None]*n;sheet(name,P,mat,th_,wrap=True,out=c-n*.1);
    for x,y in rivets: d=np.hypot(X-x,Y-y);i=np.unravel_index(d.argmin(),d.shape);dome([P[i]],[n],.0050,.0034,'brassd')
hexp=[(-.030,.004),(-.020,.036),(.006,.026),(.026,.034),(.032,.0),(.020,-.036),(-.012,-.034)]
patch(elb+f1*.066+np.array([.004,-.012,.010]),f1*1.+np.array([.12,-.15,.10]),-xa,hexp,'steel',name='fanO');patch(elb-f1*.064+np.array([0,.006,.004]),-f1+np.array([0,.1,0]),-xa,[(x*.8,y*.9) for x,y in hexp],'steel',name='fanI')
# hand: glove, back plate, four studs, thumb plate
hk=J['finger3-1.L'];ha=nrm(hk-wri);Lh=np.linalg.norm(hk-wri);k2,k5=J['finger2-1.L'],J['finger5-1.L'];ac=nrm((k5-k2)-ha*((k5-k2)@ha));bk_=np.cross(ac,ha);bk_*=np.sign(bk_[0]);print('hand back faces',bk_.round(2),'across',ac.round(2),Lh)
gl=isin(['wrist','metacarpal','lowerarm02','finger'])&(V[:,0]>0);GV,GF,GN=clip_mesh(V,[f for f in sub(gl,True)],[],sub=2,smooth=1);emit('glove',GV+GN*(.0020+.0007*fbm(GV[:,0]*90,GV[:,1]*90,GV[:,2]*90,3,2))[:,None],GF,'leather')
HB_=BVHTree.FromPolygons((GV+GN*.002).tolist(),GF.tolist())
def top_(p): h=HB_.ray_cast((p+bk_*.08).tolist(),(-bk_).tolist(),.12);return np.array(h[0]) if h[0] is not None else p
v,u=grid(90,120);X=(2*u-1)*(.040-.003*v);tt=-.10+.66*v;P=np.zeros((90,120,3));mid=top_(wri+ha*Lh*.25);base=wri+ (k2+k5)/2*0
for j in range(0,120,7): pass
cen=lambda t:wri+ha*Lh*t+((k2+k5)/2-hk)@ac*ac*t
pr=np.array([[ (top_(cen(t)+ac*x)-cen(t))@bk_ for x in np.linspace(-.030,.030,9)] for t in np.linspace(-.1,.56,9)]);pr=gaussian_filter(pr,1.);hh=map_coordinates(pr,[v*8,np.clip((X+.030)/.060*8,0,8)],order=1,mode='nearest')-np.clip(np.abs(X)-.028,0,1)*1.1;e=np.minimum(np.minimum(u,1-u)*.078,np.minimum(v,1-v)*Lh*.66)
P=wri+tt[...,None]*Lh*ha+(((k2+k5)/2-hk)@ac*tt)[...,None]*ac+X[...,None]*ac+(gaussian_filter(hh,4)+.0065+rim(e,.0036,.003))[...,None]*bk_;N=sheet('handplate',P,'steel',.003,out=wri+ha*Lh*.25-bk_*.1);k=[(14,12),(14,107),(75,12),(75,107)];dome([P[i] for i in k],[N[i] for i in k],.0033,.0024,'brassd')
for q in range(2,6):
    c=top_(J[f'finger{q}-1.L']-ha*.004);n=nrm(bk_-ha*.10);nn=8;aa=np.linspace(0,2*np.pi,33);R_=.0098-.0006*(q==5);v,u=grid(30,65);aa=u[:,:-1]*2*np.pi;vv=v[:,:-1];fc=np.cos(np.pi/8)/np.cos(np.mod(aa,np.pi/4)-np.pi/8);ph=vv*np.pi/2;s1=nrm(ac-n*(ac@n));s2=np.cross(n,s1);P=c+(np.sin(ph)*R_)[...,None]*(np.cos(aa)[...,None]*s1+np.sin(aa)[...,None]*s2)+(np.cos(ph)*.0085*(.93+.07*fc)-.001)[...,None]*n;sheet('stud',P,'steel',.0008,wrap=True,out=c-n*.05)
t1,t2=J['finger1-1.L'],J['finger1-2.L'];c=t1*.35+t2*.65;h=HB_.ray_cast((c+(-np.array([-.2,1,0]))*.06).tolist(),[-.2,1.,0],.1);c=np.array(h[0]) if h[0] is not None else c;patch(c,(.25,-1,.1),-(t2-t1),[(-.009,.013),(.009,.013),(.012,-.004),(0,-.017),(-.012,-.004)],'steel',dm=.004,rs=4,name='thumbplate',rivets=())
mirror_from(i0)
# ---- legs
i0=len(OUT);kn,an,hp=J['lowerleg01.L'],J['foot.L'],J['upperleg01.L'];print('knee',kn.round(3),'ankle',an.round(3),'hip',hp.round(3))
zL=[.95,.80,.70,.66,.58,.52,.46,.42,.38,.34,.30,.26,.22,.18,.14,.10];cx=tab(zL,[.082,.100,.117,.120,.128,.134,.141,.143,.149,.153,.156,.159,.164,.168,.171,.173]);rx_=tab(zL,[.066,.084,.090,.089,.081,.077,.069,.069,.069,.066,.063,.058,.052,.049,.049,.051])
cy=tab(zL,[.0,-.006,-.012,-.014,-.012,-.008,-.004,.004,.012,.014,.015,.015,.015,.016,.018,.022]);ry=tab(zL,[.088,.098,.102,.100,.092,.086,.078,.074,.074,.073,.070,.065,.060,.057,.058,.062]);FD=np.array([.20,-1.,0]);FD/=np.linalg.norm(FD);SD=np.array([-FD[1],FD[0],0.])
def legR(a,z,n=2.1): return (np.abs(np.cos(a)/ry(z))**n+np.abs(np.sin(a)/rx_(z))**n)**(-1/n)
def leg(name,a0,a1,z0,z1,off,mat,fn=None,nv=200,nu=300,th_=.0035,wrap=False,riv=(),rm='brassd',R=None):
    """plate round the leg; a=0 is the front of the leg, positive towards the outer side"""
    v,u=grid(nv,nu+1 if wrap else nu);v,u=(v[:,:-1],u[:,:-1]) if wrap else (v,u);a=a0+(a1-a0)*u;zt,zb=z0(a),z1(a);z=zt+(zb-zt)*v;r=legR(a,z) if R is None else R(a,z);e=np.minimum(np.minimum(u,1-u)*(a1-a0)*r,np.minimum(v,1-v)*np.abs(zt-zb));h,at=fn(a,z,u,v,e) if fn else (0,{});q=r+off+h;P=np.stack([cx(z),cy(z),z],-1)+q[...,None]*(np.cos(a)[...,None]*FD+np.sin(a)[...,None]*SD);zc=z.mean();N=sheet(name,P,mat,th_,wrap=wrap,out=(cx(zc),cy(zc),zc),uv=np.stack([a*r,z],-1),**at)
    if riv: k=[(int(nv*x),int(nu*y)) for x,y in riv];dome([P[i] for i in k],[N[i] for i in k],.0044,.0030,rm)
    return P,N
K_=lambda z:(lambda a:z+0*a)
def trou(a,z,u,v,e):
    x,y=np.cos(a),np.sin(a);w=np.abs(vn(x*1.4+z*5,y*1.4,z*15,21));w2=np.abs(vn(x*2.6+z*9,y*2.6,z*36,22));k=.25+.75*np.maximum(sm(.66,.52,z),sm(.85,.95,z));sg=np.minimum(gs(np.abs(a)-np.pi/2-.1,.02)+gs(a-.05,.012)*(z>.55),1);return .010*(.5-w*1.6)*k+.004*(.5-w2*1.6)*k+.0008*fbm(a*8,z*60,0,3,23)-.0016*sg,dict(seam=.7*sg)
v,u=grid(160,361);v,u=v[:,:-1],u[:,:-1];th=u*2*np.pi;z=.97-.225*v;w=np.sqrt(np.clip(1-(np.clip(.82-z,0,1)/.0752)**2,0,1));r=(shell(th,np.maximum(z,.80))-.045)*w+.0015*fbm(th*3,z*30,0,3,77);P=onT(th,z,r);sheet('seat',P,'trouser',.003,wrap=True,out=(0,0,.88));mark=len(OUT)
leg('trousers',-np.pi,np.pi,K_(.98),K_(.375),0.,'trouser',trou,nv=640,nu=460,wrap=True)
leg('kneestrap',1.2,2*np.pi-1.2,K_(.487),K_(.460),.003,'leather',lambda a,z,u,v,e:(.0015*(1-gs(np.minimum(v,1-v)*.027,.002)),dict(stitch=gs(np.minimum(v,1-v)*.027-.004,.0008)*(np.mod(a*.07,.006)<.004))),nv=24)
def shaft(a,z,u,v,e): x,y=np.cos(a),np.sin(a);sm_=gs(np.abs(a)-np.pi+.0,.02)+gs(np.abs(a)-1.75,.02);return -.0075*sm(1.75,1.5,np.abs(a))*sm(.14,.16,z)+.0018*fbm(a*3,z*30,0,4,41)+.0060*np.abs(vn(x*2,y*2,z*24,42))*sm(.28,.12,z)-.002*sm_+.0035*sm(.372,.375,z)+.003*gs(z-.392,.003),dict(stitch=.8*gs(z-.3705,.0008)*(np.mod(a*.07,.006)<.004),seam=.5*sm_)
leg('shaft',-np.pi,np.pi,K_(.396),K_(.085),.002,'leather',shaft,nv=420,nu=440,wrap=True)
rg_=lambda a,z:legR(a,z)+.0045
def greave(a,z,u,v,e):
    sc=scr(a*.07,z,rscr(44,12,-.1,.1,.14,.36,.03));return rim(e,.004,.0034)+.0125*np.clip(1-np.abs(a)/.62,0,1)*sm(.12,.18,z)+.016*sm(.165,.125,z)*np.cos(a*.7)**2+.0010*fbm(a*1.6,z*20,0,3,44)-.0008*sc,dict(scr=sc)
leg('greave',-1.62,1.72,K_(.425),lambda a:.128+.012*np.abs(a/1.6)**2-.010*np.exp(-(a/.25)**2),0,'steelw',greave,nv=440,nu=360,R=rg_,riv=((.32,.05),(.32,.95),(.62,.05),(.86,.93)))
rk=lambda a,z:legR(a,z)+.0085-.004*np.sin(a)**2
def chev(k,sd): 
    def f(a,z,u,v,e): return rim(e,.0038,.0034)+.010*np.clip(1-np.abs(a)/.5,0,1)+.0008*fbm(a*2,z*20,0,3,sd),{}
    return f
leg('klame',-1.45,1.50,K_(.455),lambda a:.366+.044*np.clip(np.abs(a)/.95,0,1.4),.002,'steelw',chev(0,46),nv=150,R=rk,riv=((.75,.06),(.75,.94)))
def kcop(a,z,u,v,e):
    d=gs(np.hypot((z-.500)*1.15,a*.055),.060);sc=scr(a*.07,z,rscr(47,9,-.08,.08,.44,.55,.025));return .021*d+.009*np.clip(1-np.abs(a)/.9,0,1)+.0022*gs(z-.500-.010*np.abs(a),.004)*0-.0022*gs(e-.017,.0018)+.0020*sm(.017,.012,e)+rim(e,.004,.0034)+.0010*fbm(a*1.7,z*20,0,3,47)-.0008*sc,dict(scr=sc)
leg('kneecop',-1.45,1.50,lambda a:.568-.040*np.clip(np.abs(a)/.95,0,1.25),lambda a:.402+.036*np.clip(np.abs(a)/.95,0,1.3),.0045,'steelw',kcop,nv=280,nu=360,R=rk,riv=((.45,.045),(.45,.955),(.62,.045),(.62,.955)))
# the butterfly fan at the outer side of the knee
zc=.488;c=np.array([cx(zc),cy(zc),zc])+SD*(float(rx_(zc))+.022)+FD*.0;patch(c,SD+FD*.30+np.array([0,0,.04]),(0,0,1),[(-.030,.014),(-.004,.056),(.020,.052),(.044,.030),(.036,.0),(.045,-.030),(.022,-.058),(-.004,-.046),(-.030,-.018)],'steelw',dm=-.0045,name='fanK',rs=1.5,rivets=((-.018,.0),(-.006,.010),(-.006,-.010)))
# three buckled straps
for zc in(.352,.264,.178):
    leg('bstrap',1.05,2*np.pi-1.58,K_(zc+.0125),K_(zc-.0125),.0062,'leather',lambda a,z,u,v,e:(.0015*(1-gs(np.minimum(v,1-v)*.025,.002)),dict(stitch=gs(np.minimum(v,1-v)*.025-.004,.0008)*(np.mod(a*.07,.006)<.004))),nv=24)
    f_=lambda a,o:np.array([cx(zc),cy(zc),zc])+(float(legR(a,zc))+o)*(np.cos(a)*FD+np.sin(a)*SD);a=1.62;n=nrm(np.cos(a)*FD+np.sin(a)*SD);c=f_(a,.0125);t=nrm(f_(a+.05,0)-f_(a-.05,0));buckle(c,n,t,.024,.034,.0024)
    v,u=grid(20,60);L=.058;w=.024*np.clip((1-u)*L/.012,.1,1)**.8;ps=c+t*.004+n*.001;P=ps+(u*L)[...,None]*t+((v-.5)*w)[...,None]*np.array([0,0,1.])+(.004+.012*u-.9*(u*L)**2*4)[...,None]*n;sheet('tongue',P,'leather',.0032,out=c-n*.1,stitch=gs(np.minimum(v,1-v)*w-.004,.0008)*(np.mod(u*L,.006)<.004))
    v,u=grid(20,40);P=c-t*.020+n*.0005+((u-.5)*.030)[...,None]*t+((v-.5)*.026)[...,None]*np.array([0,0,1.])-n*.0015+(.001*np.sin(np.pi*u))[...,None]*n;N=sheet('tab',P,'leather',.0035,out=c-n*.1);dome([c-t*.027+n*.0004+[0,0,.007],c-t*.027+n*.0004-[0,0,.007]],[n,n],.0028,.002,'brassd')
# shoe
hd=nrm([.24,-1,0]);sd=np.array([-hd[1],hd[0],0.]);hc=np.array([cx(.10),cy(.10),0])-hd*.074;Ls=.258
def shoe(name,z0,infl,mat,tops,hf=None,nv=300,nu=260,s0=0,s1=1,flat=None):
    v,u=grid(nv,nu+1);v,u=v[:,:-1],u[:,:-1];s=s0+(s1-s0)*(.5-.5*np.cos(np.pi*v));S=[0,.03,.10,.25,.45,.62,.78,.90,.97,1.];w=np.interp(s,S,[.0004,.026,.038,.043,.044,.050,.051,.043,.028,.0004]);w=gaussian_filter1d(w,3,axis=0)*sm(0,.004,v)*sm(1,.996,v)+infl*sm(0,.004,v)*sm(1,.996,v);asy=.006*np.sin(np.pi*s);top_=gaussian_filter1d(np.interp(s,S,tops),6,axis=0);a=u*2*np.pi;c,q=np.cos(a),np.sin(a);X=w*np.sign(c)*np.abs(c)**.75;Zz=np.where(q>0,top_*np.abs(q)**.85,0)
    if flat is not None: Zz=np.where(q>0,flat*np.abs(q)**.25,0)
    P=hc+(s*Ls+infl*(2*s-1))[...,None]*hd+(X-asy)[...,None]*sd+(z0+Zz)[...,None]*np.array([0,0,1.]);N=gnorm(P,True);N*=np.sign((N*(P-P.mean((0,1)))).sum(-1).mean());at={}
    if hf is not None: h,at=hf(s,a,Zz);P=P+N*h[...,None]
    sheet(name,P,mat,.0015,wrap=True,out=P.mean((0,1)),uv=np.stack([s*Ls,a*.05],-1),**at);return P
def shd(s,a,zz):
    k=(zz>.004)*1.;h=.0016*fbm(s*12,a*2,0,4,61)+.0018*np.abs(vn(s*14,a*1.3,0,62))*gs(s-.70,.10)*np.sin(a)**2;d=s-.50-.02*np.cos(a*2);fl=sm(.105,.097,np.abs(d))*sm(.10,.16,np.sin(a));e=(.1-np.abs(d))*Ls;h=h+.0055*fl-.0008*gs(e-.005,.0012)*fl+.0016*gs(s-.13-.02*np.sin(a),.008);st=gs(e-.005,.0009)*fl*(np.mod(a*.06,.006)<.004)+gs(zz-.004,.0008)*(np.mod(s*Ls,.006)<.004);return h*k,dict(stitch=np.clip(st*k,0,1))
shoe('shoe',.027,0,'leather',[.075,.100,.112,.112,.092,.070,.060,.054,.043,.024],shd)
def lug(s,a,zz): side=np.abs(np.cos(a))**.3;return -.0045*sm(.35,.55,np.abs(np.mod(s*Ls/.017,1)-.5)*2)*(zz<.012)*side*((s>.36)|(s<.29)),{}
shoe('sole',.008,.0035,'rubber',[0]*10,lug,flat=.021);shoe('heel',0,.0040,'rubber',[0]*10,s1=.33,flat=.030,nv=120);shoe('fore',.001,.0030,'rubber',[0]*10,lug,s0=.42,s1=1.,flat=.020,nv=240)
mirror_from(mark)
for i in range(mark,len(OUT)):
    V_=OUT[i][1];V_[:,1]+=np.where(V_[:,0]>0,.036,-.028)*sm(.92,.45,V_[:,2])
pickle.dump(dict(out=OUT,body=b),open(W+'/geo2.pkl','wb'));print(len(OUT),'pieces',sum(len(o[2]) for o in OUT),'quads')
