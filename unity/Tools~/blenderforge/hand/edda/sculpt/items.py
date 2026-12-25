"""The mace (picture 15) and the half-cloak (pictures 17, 18), measured in those pictures. python items.py [render outprefix scale spp]"""
import sys,pickle;sys.path.insert(0,__import__('os').path.dirname(__import__('os').path.abspath(__file__)))
from geolib import *
import geolib as G
def shaped(name,ys,rs,mat,n=8,sharp=1.,K=.00098,seg=6,hf=None,rot=np.pi/8,nu=192,r=None):
    """turned part with an n-sided section; ys, rs in picture pixels"""
    ys,rs=np.array(ys,float),np.array(rs,float);t=np.arange(len(ys));tt=np.unique(np.concatenate([np.linspace(0,len(ys)-1,(len(ys)-1)*24+1),[i+e for i in t[1:-1] for e in(-.03,.03)]]));y=np.interp(tt,t,ys);r=np.interp(tt,t,rs);v,u=np.meshgrid(np.arange(len(y)),np.linspace(0,2*np.pi,nu,endpoint=False),indexing='ij');f=np.cos(np.pi/n)/np.cos(np.mod(u+rot,2*np.pi/n)-np.pi/n);f=1+sharp*(f/np.cos(np.pi/n)*np.cos(np.pi/n)-1);R=r[v]*f*K+.0004*fbm(np.cos(u)*3,np.sin(u)*3,y[v]*.03,4,int(ys[0])%50)
    if hf is not None: R=R+hf(u,y[v])
    P=np.stack([R*np.sin(u),-R*np.cos(u),(957-y[v])*K],-1);sheet(name,P,mat,.0006,wrap=True,out=P.mean((0,1)));return P
K=.00098
def mace():
    OUT.clear();shaped('spike',[43,60,88,92],[.6,8.5,17,10],'steel',n=4,rot=0);shaped('neck',[90,98],[10,11],'steel');shaped('cap',[97,99,106,108],[8,22,22,17],'steel');shaped('core',[104,300,306],[15.5,15.5,26],'steel')
    for y in(128,260): shaped('cband',[y-13,y-12,y+12,y+13],[15,21,21,15],'steel',n=6,rot=np.pi/6)
    I=spline([(14,97),(15,135),(36,152),(57,172),(52,205),(45,235),(15,253),(14,296)],260);O=np.array([(62,92),(68,112),(82,138),(119,170),(97,196),(83,220),(79,240),(86,268),(72,285),(56,305)],float)
    q=np.r_[0,np.cumsum(np.hypot(*np.diff(O,axis=0).T))];w=np.unique(np.r_[np.linspace(0,q[-1],240),q]);n=len(w)
    # curved scallops between the corners
    Oc=[];cor=[0,3,7,9]
    for a,b_ in zip(cor[:-1],cor[1:]): s=spline(O[a:b_+1],87 if b_!=9 else 86);Oc.append(s[(0 if a==0 else 1):])
    Oc=np.vstack(Oc);m=len(Oc);I=spline(I,m);v=np.linspace(0,1,40)[:,None,None];S=I[None]+(Oc-I)[None]*v
    for k in range(6):
        a=k*np.pi/3+np.pi/6;er=np.array([np.sin(a),-np.cos(a),0]);et=np.array([np.cos(a),np.sin(a),0]);W=np.linalg.norm(Oc-I,axis=1)[None];d=(1-v[...,0])*W;u_=np.linspace(0,1,m)[None]*230;e=np.minimum(d,np.minimum(u_,230-u_));th=np.interp(e,[0,11,13.5,40],[.4,4.6,5.6,5.6]);sc=.6*fbm(S[...,0]*.05,S[...,1]*.05,k,4,k)
        P=S[...,0:1]*K*er+(957-S[...,1:2])*K*np.array([0,0,1.]);c=P.mean((0,1));A=P+et*((th+sc)*K)[...,None];B=P-et*((th+sc)*K)[...,None];sheet('flangeA',A,'steel',.0008,out=c);sheet('flangeB',B,'steel',.0008,out=c)
        for r,y in((52,127),(76,170),(62,262)):
            p=r*K*er+np.array([0,0,(957-y)*K]);dome([p+et*5.5*K,p-et*5.5*K],[et,-et],.0050,.0036,'steel')
        b_=(k)*np.pi/3;nn=np.array([np.sin(b_),-np.cos(b_),0]);dome([nn*20.5*K+[0,0,(957-y)*K] for y in(128,260)],[nn]*2,.0048,.0036,'steel')
    rec=lambda u,y:-.0030*gs(y-342,16)**.5*(np.abs(np.mod(u+np.pi/8,np.pi/4)-np.pi/8)<.20)*(np.abs(y-342)<17)
    shaped('collar',[306,308,319,322,342,362,366,375,379],[30,37,37,33,27.5,29,33,33,25],'brass',hf=rec);shaped('collar2',[379,381,408,411],[23,25,25,21],'brass');dome([np.array([np.sin(a),-np.cos(a),0])*24.5*K+[0,0,(957-395)*K] for a in np.arange(8)*np.pi/4],[np.array([np.sin(a),-np.cos(a),0]) for a in np.arange(8)*np.pi/4],.0042,.0036,'brass')
    cr=lambda u,y:-.0010*gs(fbm(np.cos(u)*2,np.sin(u)*2,y*.012,3,71),.03);shaped('shaft',[408,584],[20,20],'steel',hf=cr)
    for y0,y1,r,mt in((486,506,23,'steel'),(580,584,24,'brass'),(584,603,22,'brass'),(603,607,24,'brass'),(850,854,24.5,'brass'),(854,873,22,'brass'),(873,878,24.5,'brass')):
        shaped('ring',[y0,y0+1,y1-1,y1],[r-3,r,r,r-3],mt,n=8 if mt=='steel' else 48)
        if y1-y0>12: aa=np.arange(8)*np.pi/4;dome([np.array([np.sin(a),-np.cos(a),0])*(r-.6)*K+[0,0,(957-(y0+y1)/2)*K] for a in aa],[np.array([np.sin(a),-np.cos(a),0]) for a in aa],.0038,.0030,mt)
    wrap=lambda u,y:.0022*np.abs(np.sin(np.pi*((y-607)/27.5+u/(2*np.pi))))**.45+.0006*fbm(np.cos(u)*3,np.sin(u)*3,y*.05,4,33);shaped('grip',list(np.linspace(606,851,24)),[19.3+1.0*np.sin(np.pi*i/23) for i in range(24)],'redleather',n=48,hf=wrap,nu=300)
    shaped('pommel',[877,880,896,925,937,940,957],[15,18,36,36,20,17,.6],'steel');return list(OUT)
Kc=.00153   # cloak: its shoulders set against hers; its length then comes out at 1.10 m, calf length as the sheet says
def cloak():
    OUT.clear();nv,nu=900,2600;v,u=grid(nv,nu);a=(2*u-1);y0=205;ymid=878
    # half width and front-edge position by height, from the front picture; depth is not shown anywhere
    yy=[196,215,232,262,300,400,500,650,780,840,880];hw=np.interp(np.linspace(196,880,300),yy,[84,124,141,152,161,181,199,218,232,238,241]);hw=gaussian_filter1d(hw,5,mode='nearest');fe=[44,45,46,44,42,45,50,56,61,64,65]
    y=196+(864-196)*v;lift=22*np.sin(np.pi*(np.abs(a)))**2*v**2;H=np.interp(y,np.linspace(196,880,300),hw);F=np.interp(y,yy,fe);dep=H*np.interp(y,[196,300,500,880],[.80,.66,.60,.58]);t0=np.arcsin(np.clip(F/H,0,.99))*1.;th=np.pi+a*(np.pi-t0);g=sm(.10,.9,v)
    ph=a*6.3+.45*vn(a*3,v*1.0,0,3);fo=(.62*np.cos(2*np.pi*ph)+.38*np.cos(2*np.pi*(ph*.5+.2))-.15*np.cos(4*np.pi*ph))*np.interp(v,[0,.12,.45,1],[0,.10,.50,1.])*40*(.85+.6*vn(a*5,v*.6,0,9));fo=fo*np.interp(np.abs(a),[0,.9,.97,1],[1,1,.4,.15]);rr=(np.abs(np.sin(th))**2.3+np.abs(np.cos(th))**2.3)**(-1/2.3)
    X=(H+fo)*rr*np.sin(th);Y=-(dep+fo)*rr*np.cos(th);ys=y-lift+(fo*.35)*v+4*vn(a*9,v*2,0,14)*v;nz=.0007*fbm(a*40,v*30,0,4,5)
    P=np.stack([X*Kc,Y*Kc,(912-ys)*Kc],-1);sl=np.cumsum(np.r_['1',np.zeros((nv,1)),np.linalg.norm(np.diff(P,axis=1),axis=-1)],axis=1)/Kc;dl=(864-y)+0*u
    # embroidered band: 47 px high, one rosette per 48 px
    q=dl-13;b=(q>0)&(q<47);s=np.mod(sl[-60:-59],48)-24+0*sl;t=q-23.5;R=np.hypot(s,t);A=np.arctan2(t,s);pt=np.maximum(gs(np.abs(q-3)*1.,1.3),gs(np.abs(q-44),1.3));pt=np.maximum(pt,.9*gs(np.abs(q-7.5),.7));pt=np.maximum(pt,.9*gs(np.abs(q-39.5),.7))
    pet=sm(1.2,-.6,np.abs(R-7.5)-4.2*np.abs(np.cos(2*A))**.7)*(R<12.5)*(np.abs(np.sin(4*A+np.pi/2))>.25);dia=np.maximum(gs(np.abs(np.abs(s)-np.abs(t)*1.45)-0,1.25)*(R>11)*(np.abs(t)<15),gs(np.hypot(np.abs(s)-24,t)-5.2,1.2)*(np.abs(t)<13));lf=sm(1.,-1.,np.hypot((np.abs(s)-24)*1.,(np.abs(t)-10.5)*1.)-2.6);lf=np.maximum(lf,sm(1.,-1.,np.hypot(s*.8,np.abs(t)-13.2)-2.0));mo=np.maximum.reduce([pt,pet,dia,lf])*b
    Nn=gnorm(P);Nn*=np.sign((Nn*(P-[0,0,.6])).sum(-1).mean());e=np.minimum((864-y),np.minimum(sl,sl[:,-1:]-sl));P=P+Nn*(nz+.0010*mo+.0012*sm(8,6,e)-.0008*gs(e-7.5,.8))[...,None]
    sheet('cloak',P,'cloakwool',.004,out=(0,0,.6),uv=np.stack([sl*Kc,y*Kc],-1),trimc=mo*.95,seam=.8*b*(1-mo)+.45*gs(e-7.5,.7))
    # rolled hood collar
    pz=lambda y:(912-y)*Kc
    C_=np.array([(42,-88,224),(62,-82,206),(84,-42,190),(84,12,184),(54,48,180),(0,60,178)],float);C_=np.vstack([C_,(C_*[-1,1,1])[-2::-1]]);C_=spline(np.stack([C_[:,0]*Kc,C_[:,1]*Kc,pz(C_[:,2])],1),700);L=np.linspace(0,1,700)
    for k,(dx,dz,r,sd) in enumerate(((0,0,27,1),(-15,14,18,2),(12,-15,22,3))):
        rad=r*Kc*np.interp(np.abs(L*2-1),[0,.6,.9,1],[1.05,1.1,.95,.55]);T_=np.gradient(C_,axis=0);T_/=np.linalg.norm(T_,axis=1,keepdims=True);o=np.cross(T_,[0,0,1.]);o/=np.linalg.norm(o,axis=1,keepdims=True);o*=np.sign((o*(C_-[0,0,C_[0,2]])).sum(-1).mean());cc=C_+o*dx*Kc+np.array([0,0,1.])*dz*Kc*np.interp(np.abs(L*2-1),[0,.85,1],[1,.8,.2])[:,None];aa=np.linspace(0,2*np.pi,160,endpoint=False);w=np.cross(T_,o);rr=rad[:,None]*(1+.16*vn(L[:,None]*9+aa[None]*.6,np.cos(aa)[None]*1.2,np.sin(aa)[None]*1.2,sd)+.10*np.abs(vn(L[:,None]*22+aa[None]*1.5,np.cos(aa)[None],0,sd+4)));P=cc[:,None]+(np.cos(aa)[None]*rr*1.15)[...,None]*o[:,None]+(np.sin(aa)[None]*rr*.75)[...,None]*w[:,None];sheet('hood',P,'cloakwool',.003,wrap=True,out=cc.mean(0));s_=len(OUT)
    # discs and the two chains
    cl=[]
    for sg in(-1,1):
        c=np.array([sg*49.5*Kc,-103*Kc,pz(232)]);n=np.array([sg*.25,-1,.12]);n/=np.linalg.norm(n);r_=np.cross((0,0,1),n);r_/=np.linalg.norm(r_);up=np.cross(n,r_);vv,uu=grid(60,121);vv,uu=vv[:,:-1],uu[:,:-1]*2*np.pi;rr=vv*13*Kc;h=.004*(1-vv**2)+.0022*gs(vv-.92,.06)+.0010*gs(vv-.55,.05)+.0008*np.cos(uu*8)*gs(vv-.3,.2);P=c+(rr*np.cos(uu))[...,None]*r_+(rr*np.sin(uu))[...,None]*up+h[...,None]*n;sheet('disc',P,'brass',.004,wrap=True,out=c-n*.1);cl.append(c)
    for d,x0 in((5,9),(27,7)):
        L_=np.array([cl[0]+[x0*Kc,-.002,-d*.16*Kc],[0,cl[0][1]-.006,cl[0][2]-d*Kc-1.5*Kc],cl[1]+[-x0*Kc,-.002,-d*.16*Kc]]);pa=spline(L_,200);q=np.r_[0,np.cumsum(np.linalg.norm(np.diff(pa,axis=0),axis=1))];n=int(q[-1]/.0068)
        for i in range(n+1):
            s=q[-1]*i/n;p=np.array([np.interp(s,q,pa[:,k]) for k in range(3)]);p2=np.array([np.interp(min(s+.002,q[-1]),q,pa[:,k])-np.interp(max(s-.002,0),q,pa[:,k]) for k in range(3)]);p2/=np.linalg.norm(p2);sd=np.cross(p2,[0,-1,0]);sd/=np.linalg.norm(sd);nn=np.cross(sd,p2);sd=sd if i%2 else (.25*sd+.97*nn);aa=np.linspace(0,2*np.pi,28,endpoint=False);tube('link',p+(np.cos(aa)*.0052)[:,None]*p2+(np.sin(aa)*.0034)[:,None]*sd,.00105,'brass',closed=True,n=8,up=tuple(np.cross(p2,sd)))
    return list(OUT)
if __name__=='__main__':
    which,pre,sc,spp=sys.argv[1],sys.argv[2],float(sys.argv[3]),int(sys.argv[4]);import bl,mats,bpy,math
    O=mace() if which=='mace' else cloak();bl.reset();bl.scene(spp);MT=mats.make()
    for n,V,F,m,at in O: bl.mesh(n,V,F,MT[m],at)
    k=1.17/996   # shown px -> share of picture height
    for v in sys.argv[5:]:
        y=dict(front=0,back=math.pi,q=math.radians(35),edge=math.radians(30))[v];bl.rig(y)
        if which=='mace': bl.cam(y,0,(957-996)*K,957*K,w=int(330*1.6*sc),h=int(996*1.6*sc),camz=.5,path=f'{pre}{v}.png')
        else: bl.cam(y,0,(912-996)*Kc,912*Kc,w=int(672*1.6*sc),h=int(996*1.6*sc),camz=.8,path=f'{pre}{v}.png')
