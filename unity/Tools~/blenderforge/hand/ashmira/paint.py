"""one 4096 sheet: colour, normal, metal and smoothness, glow; every texel painted from where it lies on her"""
import pickle,numpy as np,sys,base,suit;from PIL import Image,ImageDraw;from lib import *;from lib import _perm;from face import Proj;import export_hero as ex
S=int(sys.argv[1]) if len(sys.argv)>1 else 4096;HH=S*3//4;SZ=np.array([S,HH]);K=S/4096;GAP=max(int(8*K),3)
b=pickle.load(open('body.pkl','rb'));L=pickle.load(open('parts.pkl','rb'));jn=b['jn'];keep=np.load('keep.npy')
# V0 as geo.py left it (lids fitted to the eyes)
import geo_lids;V,F,U=geo_lids.fit(b),b['F'][keep],b['UV'];N=normals(V,b['F']);P0=b['P0'];LAY=b['lay']
import body as BD
SH=dict(hair=(1500,1200),horn=(420,1500),mantle=(1200,560),cape=(900,1000),gold=(420,220),piping=(48,200),boot=(420,420),eye=(380,380),dark=(16,16),wet=(16,16),teeth=(260,60),tongue=(60,60),pomegranate=(760,760),blade=(760,760))
nm=np.array(jn)[b['W'].argmax(1)];comp=np.unique(base.g.components(F,np.arange(len(V))),return_inverse=True)[1];y=V[:,1];HY=b['B'][jn.index('Head')][1,3]
def dens(c):
    f=F[comp==c];n=nm[f].ravel();cy,cz,cx=V[f][:,:,1].mean(),V[f][:,:,2].mean(),np.abs(V[f][:,:,0]).mean();hd=np.mean(n=='Head')
    if hd>.6:return 6400 if cz>.03 else 1500
    if np.mean(_sw(n,('hand','thumb','index','middle','ring','pinky')))>.6:return 1900
    if np.mean(_sw(n,('neck','spine','clav','pelvis','Head')))>.6:return 2700 if cz>-.03 else 1300
    if np.mean(_sw(n,('upperarm','lowerarm')))>.5:return 1700
    return 1700
items={};info={}
_sw=lambda n,ps:np.array([str(x).startswith(ps) for x in n])
A3=lambda f:np.linalg.norm(np.cross(V[f[:,1]]-V[f[:,0]],V[f[:,2]]-V[f[:,0]]),axis=1).sum();A2=lambda f:np.abs(np.cross(U[f[:,1]]-U[f[:,0]],U[f[:,2]]-U[f[:,0]])).sum()
z=1.2
while True:
    items.clear()
    for k,(w,h) in SH.items():q=min(1,z) if k not in('dark','wet') else 1;items[k]=(int(w*K*q)+2*GAP,int(h*K*q)+2*GAP)
    for c in range(comp.max()+1):
        f=F[comp==c];d=dens(c)*K*z;sc=d*np.sqrt(A3(f)/max(A2(f),1e-12));uv=U[f];lo,hi=uv.min((0,1)),uv.max((0,1));wh=np.ceil((hi-lo)*sc).astype(int)+2*GAP;items[('b',c)]=tuple(int(q) for q in np.maximum(wh,4));info[c]=(lo,sc,d)
    at=ex.maxrects(items,S,HH)
    if at:break
    z*=.96
print('scale',round(z,2),'used %.0f%%'%(100*sum(a*b_ for a,b_ in items.values())/S/HH),'face texels per mm %.1f'%(6400*K*z/1000))
UB=np.zeros_like(U);vc=np.zeros(len(V),int)-1;vc[F]=comp[:,None]
for c in range(comp.max()+1):m=vc==c;lo,sc,_=info[c];UB[m]=(U[m]-lo)*sc+GAP+np.array(at[('b',c)])
AL=np.zeros((HH,S,3),'f4');AL[:]=(40,24,36);HT=np.zeros((HH,S),'f4');PX=np.ones((HH,S),'f4');SM_=np.full((HH,S),.35,'f4');ME=np.zeros((HH,S),'f4');GL=np.zeros((HH,S),'f4')
hexs=lambda *c:np.array(c,'f4')
def mix(C,col,a):a=np.clip(a,0,1)[...,None];return C*(1-a)+np.asarray(col,'f4')*a
# ------------------------------------------------ a tone-on-tone damask: pomegranates in an ogee lattice
def damask(n=512):
    im=Image.new('L',(n,n));d=ImageDraw.Draw(im);
    def motif(cx,cy,s):
        for (ox,oy) in [(i*n,j*n) for i in(-1,0,1) for j in(-1,0,1)]:
            X,Y=cx+ox,cy+oy;pl=lambda q,c:d.polygon([(X+x*s,Y+y*s) for x,y in q],fill=c)
            tt=np.linspace(0,2*np.pi,60);pl([(50*np.sin(t)*(1-.18*np.cos(t)),22-56*np.cos(t)) for t in tt],230)
            for k in(-1,0,1):pl([(k*15-9,-26),(k*30,-78+8*abs(k)),(k*15+9,-26)],230)
            for k in(-1,1):
                tt=np.linspace(0,1,24);cv=np.stack([k*(14+96*tt),86-120*tt**1.5],1);w=17*np.sin(np.pi*tt)**.8;pl([(x,y-q) for (x,y),q in zip(cv,w)]+[(x,y+q*.6) for (x,y),q in zip(cv[::-1],w[::-1])],205)
    motif(n/2,n/2,1.0);motif(0,0,1.0);[d.line([(x_,(y0_+k_*(.5+.5*np.cos(2*np.pi*x_/n))*n*.5)%n) for x_ in range(0)],fill=0) for y0_ in() for k_ in()];return gaussian_filter(np.asarray(im,float)/255,1.6,mode='wrap')
DM=damask()
def dmk(x,y_,wx=.075,wy=.090):return map_coordinates(DM,[(y_/wy%1)*512,(x/wx%1)*512],order=1,mode='wrap')
SUIT=hexs(38,33,49);SUIT_L=hexs(70,61,90);SUIT_D=hexs(15,12,20)
def seg_d(px,py,pts):
    """distance to a polyline, and length along it"""
    pts=np.array(pts,float);best=np.full(px.shape,1e9);al=np.zeros(px.shape);s=0
    for a,c in zip(pts[:-1],pts[1:]):
        v=c-a;l=np.hypot(*v);t=np.clip(((px-a[0])*v[0]+(py-a[1])*v[1])/l**2,0,1);d=np.hypot(px-a[0]-t*v[0],py-a[1]-t*v[1]);m=d<best;best=np.where(m,d,best);al=np.where(m,s+t*l,al);s+=l
    return best,al
def seam(H,C,d,al,w=1.):
    """a sewn seam: the furrow, the cloth swelling beside it, thread on both sides. d and al in metres"""
    H=H-.0011*w*bump(d,0,.0009)+.0007*w*bump(d,.0030,.0022);th=bump(d,.0042,.00055)*(np.abs((al/.0042)%1-.5)<.33);H=H+.00045*th;C=mix(C,SUIT_D,.65*bump(d,0,.0011));C=mix(C,SUIT_L*1.15,.55*th);return H,C
HAIRB=1
def worley(P,f,seed=0):
    q=P*f;i0=np.floor(q).astype(np.int64);o=np.full(len(P),9.);val=lambda a,b_,c,k:_perm[(_perm[(_perm[(a+seed*7+k*31)&4095]+b_)&4095]+c)&4095]/4095.
    for dx in(-1,0,1):
        for dy in(-1,0,1):
            for dz in(-1,0,1):
                a,b_,c=i0[:,0]+dx,i0[:,1]+dy,i0[:,2]+dz;d=((a+val(a,b_,c,0)-q[:,0])**2+(b_+val(a,b_,c,1)-q[:,1])**2+(c+val(a,b_,c,2)-q[:,2])**2);o=np.minimum(o,d)
    return np.sqrt(o)
def ridge(P,f,seed):return sm(.72,1.,1-np.abs(vnoise(P,f,seed)))
def paint_body():
    t,ba,m=ras(UB,F,S,HH,GAP);M=t>=0;P=interp(P0,F,t,ba,M);n=interp(N,F,t,ba,M);n/=np.linalg.norm(n,axis=1,keepdims=True)
    armv=np.array([x.startswith(('upperarm','lowerarm','hand','thumb','index','middle','ring','pinky')) for x in nm])|((np.abs(V[:,0])>.20)&(V[:,1]>1.3));arm=armv[F[t[M]]].any(1)&(np.abs(P[:,0])>.17);dn=np.array([info[c][2] for c in comp])[t[M]]
    ax=np.abs(P[:,0]);f0,f1,f2=suit.fields(P,arm,None);s=np.maximum(np.maximum(f0,f1),f2)
    XX=np.full((HH,S,3),np.nan,'f4');XX[M]=interp(V,F,t,ba,M);gx_=np.linalg.norm(np.gradient(XX,axis=1),axis=2);gy_=np.linalg.norm(np.gradient(XX,axis=0),axis=2);px_=(gx_+gy_)/2;px_=px_[M];px_=np.where(np.isfinite(px_)&(px_>.3/dn)&(px_<3/dn),px_,1/dn);pxf=px_
    # the simulated folds at full detail: what the triangles could not hold goes to the normal map
    fh=BD.folds_h(P,arm);fv=BD.folds_h(P0,BD.is_arm(P0,b['W'],jn));fres=fh-interp(fv[:,None],F,t,ba,M)[:,0]
    # ---- skin
    fb=fbm(P,22,3,1);C=np.tile(hexs(156,56,62),(len(P),1));bl=np.where(P[:,1]<1.2,.16,.30);C=mix(C,(184,82,84),bl*sm(.1,.9,fb));C=mix(C,(124,38,50),bl*sm(.1,.9,-fb));fine=fbm(P,420,2,4);C*=(1+.035*fine)[:,None];
    hdm=sm(HY-.09,HY-.02,P[:,1])*(~arm);po=np.zeros(len(P));fc=np.where(M[M]&(P[:,1]>1.2)|(~arm&(P[:,1]>.7)))[0];po[fc]=worley(P[fc],1150,3);cheek=hdm*sm(-.01,.03,P[:,2]);pore=sm(.42,.10,po)
    lines=ridge(P*np.array([1.,1.6,1.]),520,9)*.6+ridge(P*np.array([1.5,1.,1.2]),760,10)*.5
    H=-.000042*pore*(.35+.75*cheek)-.000045*lines+.00004*fbm(P,1500,2,6)+.00005*fine+.00022*fbm(P,70,2,8)*(1-.75*cheek);Sm=np.full(len(P),.42)-.12*pore*cheek+.05*fbm(P,60,2,12)
    C=mix(C,(112,30,40),.10*pore*(.5+.5*cheek));C*=(1-.05*cheek*sm(.5,1.,lines))[:,None]
    for q,yy in enumerate((HY-.052,HY-.075)):                     # two soft rings round the neck
        w_=(~arm)*sm(-.05,.0,P[:,2])*sm(.075,.03,ax);dd=P[:,1]-(yy-.10*ax**1.0*.35+.0012*np.sin(ax*90+q));w_=w_*sm(.055,.0,ax);H-=.00011*w_*bump(dd,0,.0016);H+=.00015*w_*bump(np.abs(dd),.0045,.003)
    C=mix(C,(206,84,92),.40*bump(P[:,1],HY-.105,.010)*bump(ax,.055,.05)*sm(-.02,.03,P[:,2]))      # collarbones catch the light
    C=mix(C,(120,22,44),.55*bump(ax,0,.010)*bump(P[:,1],1.42,.055)*(P[:,2]>.05))
    # ---- her face from the close-up painting
    pj=Proj(dict(b,V=V));k=np.where((P[:,1]>HY-.06)&(P[:,2]>-.02)&(ax<.10))[0];q=pj.px(P[k]);img=np.stack([map_coordinates(pj.img[...,c],[q[:,1]-.5,q[:,0]-.5],order=3,mode='nearest') for c in range(3)],1).clip(0,255)
    e=np.sqrt(((q[:,0]-505)/np.where(q[:,1]<250,232,245))**2+((q[:,1]-395)/np.where(q[:,1]<395,370,285))**2);a=sm(1.0,.80,e)*sm(.10,.42,n[k,2]);
    x_=np.abs(q[:,0]-505);tail=(q[:,1]<240)&(x_>125);a*=np.where(tail,sm(176,160,x_-.0*q[:,1])*1.,1.)
    
    for sd in(1,-1):                                               # the painting's own brow shadow above our brow goes
        X=(q[:,0]-505)*sd;yb=np.interp(X,[54,85,120,155,182,206],[214,202,188,179,180,193]);rf=np.stack([map_coordinates(pj.img[...,c],[np.maximum(yb-52,2),q[:,0]-.5],order=1,mode='nearest') for c in range(3)],1);w=sm(40,58,X)*sm(212,196,X)*sm(-50,-36,q[:,1]-yb)*sm(4,-3,q[:,1]-yb);img=img*(1-w[:,None])+rf*w[:,None]
    gE=[(306,262),(330,272),(368,303),(400,306),(432,298)]                # the painted lower rim of the eye lies on the lid: skin from under it
    for mir in(0,1):
        ex=[g_[0] if not mir else 1010-g_[0] for g_ in gE];o_=np.argsort(ex);yy_=np.interp(q[:,0],np.array(ex)[o_],np.array([g_[1] for g_ in gE])[o_]);w=sm(min(ex)-2,min(ex)+14,q[:,0])*sm(max(ex)+2,max(ex)-14,q[:,0])*sm(-22,-14,q[:,1]-yy_)*sm(26,14,q[:,1]-yy_);rf=np.stack([map_coordinates(pj.img[...,c],[yy_+30,q[:,0]-.5],order=1,mode='nearest') for c in range(3)],1)*.80;pale=sm(95,135,img[:,1]);w=w*np.maximum(pale,.0 if 0 else .9*sm(24,12,q[:,1]-yy_));img=img*(1-w[:,None])+rf*w[:,None]
    base_=C[k].copy();gy_=img.mean(1,keepdims=True);img=gy_+(img-gy_)*.86;C[k]=base_*(1-a[:,None])+img*a[:,None]
    # the brows to their full length, hair by hair
    for sd in(1,-1):
        X=(q[:,0]-505)*sd;B=np.array([[54,214],[85,202],[120,188],[155,179],[182,180],[206,193]],float);yb=np.interp(X,B[:,0],B[:,1]);hw=np.interp(X,[52,62,100,150,190,208],[7,10.5,11,9.5,6.5,1.5]);st=np.sin(X*.62+(q[:,1]-yb)*.42)*.25+np.sin(X*1.37-(q[:,1]-yb)*.6+1)*.18;w=sm(1.15,.55,np.abs(q[:,1]-yb)/hw+st*.35)*((X>50)&(X<209))*sm(.1,.3,n[k,2]);C[k]=mix(C[k],(52,10,20),(.62 if HAIRB else .93)*w);H[k]+=.00008*w*(1+st);Sm[k]-=.15*w
    ly=q[:,1];lip=(((q[:,0]-505)/104)**2+((ly-528)/42)**2<1);Sm[k]=np.where(lip&(img[:,0]<150),.56,Sm[k]);Sm[k]+=.10*np.exp(-((q[:,0]-505)/22)**2-((ly-400)/22)**2)
    H[k]+=np.where(lip,0.000055*np.sin((q[:,0]-505)*.55+.8*np.sin(ly*.2))*sm(1,.6,((q[:,0]-505)/104)**2+((ly-528)/42)**2),0)
    hc=P-np.array([0,HY+.125,-.012]);hr=np.linalg.norm(hc,axis=1);paz=np.degrees(np.abs(np.arctan2(hc[:,0],hc[:,2])));pol=np.degrees(np.arccos(np.clip(hc[:,1]/np.maximum(hr,1e-6),-1,1)));e_=pol-np.interp(paz,[0,14,30,48,62,80,110,180],[50,53,60,72,88,112,126,128]);stq=vnoise(np.c_[paz*1.0+pol*.35,pol*.06,0*pol],1.1,61)*.6+vnoise(np.c_[paz+pol*.35,pol*.08,0*pol],3.1,62)*.5;hw=sm(5.5,-1.5,e_+4.5*stq)*(nm_head:=(P[:,1]>HY-.02))*(hr<.16);C=mix(C,(38,22,48),.92*hw);H+=.0002*hw*stq
    lm=b['lm'];xl=(P[:,0]-lm['lipline'][0])/(abs(lm['mouth_l'][0]-lm['mouth_r'][0])/2);yl=lm['lipline'][1]+(lm['mouth_l'][1]-lm['lipline'][1])*np.clip(xl,-1,1)**2;ld=bump(P[:,1],yl,.0011)*sm(1.02,.9,np.abs(xl))*(P[:,2]>.03);ld=np.where((P[:,2]>.03)&(np.abs(P[:,1]-yl)<.007)&(np.abs(xl)<1)&(n[:,2]<.25),1,ld);C=mix(C,(34,8,14),.85*ld);Sm=Sm*(1-.75*ld)
    # ---- the suit
    on=sm(-.0004,.0004,s);xs,ys=suit.upx(P);u=ax;sheen=fbm(P*np.array([1,.55,1]),9,3,11);c=np.tile(SUIT,(len(P),1));c=mix(c,SUIT_L,.38*sm(0,.9,sheen));c=mix(c,SUIT_D,.40*sm(0,.9,-sheen));g=fbm(P,1100,2,13);gr=fbm(P,330,2,14);h=.00005*gr+.00005*g;c*=(1+.05*gr)[:,None];smo=.52+.05*gr
    ppm=.00062
    tor=(f0>-.004)&~arm&(f0>=f2)
    if tor.any():
        i=np.where(tor)[0];x,y_=xs[i],ys[i];fr=P[i,2]>-.01;hh,cc=h[i],c[i]
        vert=[(150,74),(158,150),(150,215),(128,285),(112,360),(104,430),(100,520),(104,640),(84,760),(50,840)]
        d,al=seg_d(x,y_,vert);hh,cc=seam(hh,cc,d*ppm,al*ppm);d2,al2=seg_d(x,y_,[(0,238),(36,270),(80,287),(128,285)] if True else 0);k2=np.where(fr,1.,0.);h3,c3=seam(hh,cc,d2*ppm,al2*ppm);hh=np.where(fr,h3,hh);cc=np.where(fr[:,None],c3,cc)
        d3=np.where(fr,x,x);h4,c4=seam(hh,cc,d3*ppm,y_*ppm);lowm=(y_>250)|~fr;hh=np.where(lowm,h4,hh);cc=np.where(lowm[:,None],c4,cc)
        # damask on the side panels and the cups' outer halves, plain satin in the middle
        side=np.where(fr,sm(292,312,y_),1.)*sm(4,11,d)*np.where(np.interp(y_,[v[1] for v in vert],[v[0] for v in vert])<x,1.,0.)*sm(.003,.007,f0[i]);D=dmk(P[i,0]*1.0+np.sign(P[i,0])*np.where(fr,0,.30)-np.sign(P[i,0])*.6*P[i,2],P[i,1],.0375,.045);hh+=.0007*D*side;cc=mix(cc,SUIT_L*1.15,.80*D*side);smo[i]+=.16*D*side-.10*(1-D)*side
        # boning channels between the seams
        for xx in(45,78):
            dd=np.abs(x-xx*np.interp(y_,[285,430,560],[1.15,.95,1.0]))*ppm;w=fr*sm(290,315,y_)*sm(560,520,y_);hh+=.0006*bump(dd,0,.0022)*w;cc=mix(cc,SUIT_L,.25*bump(dd,.0,.0012)*w);cc=mix(cc,SUIT_D,.4*bump(dd,.0036,.0010)*w)
        h[i],c[i]=hh,cc
    gl=(f1>-.004)&arm
    if gl.any():
        i=np.where(gl)[0];an=np.degrees(np.arctan2(P[i,1]-1.489,P[i,2]+.055));top=f1[i];w=.030;D=dmk(an/360*.30,top,.075,.060);bd=sm(.004,.007,top)*sm(w+.001,w-.002,top);h[i]+=.0005*D*bd;c[i]=mix(c[i],SUIT_L*1.12,.55*D*bd);smo[i]+=.14*D*bd;h[i],c[i]=seam(h[i],c[i],np.abs(top-w-.004),an/360*.30)
        el=bump(ax[i],.402,.05);wr=np.sin((ax[i]+.006*np.sin(np.radians(an*2)))/.0125*2*np.pi)*.5+.5;fold=el*wr*sm(-40,60,np.cos(np.radians(an+90))*90);h[i]+=.0016*fold;c[i]=mix(c[i],SUIT_D,.35*el*(1-wr));w2=bump(ax[i],.628,.03);wr2=np.sin(ax[i]/.0085*2*np.pi+1.5*np.sin(np.radians(an)))*.5+.5;h[i]+=.0010*w2*wr2;c[i]=mix(c[i],SUIT_D,.30*w2*(1-wr2))
        for zz in(-.075,-.054,-.033):                               # three points on the back of the hand
            d=np.abs(P[i,2]-(zz+(.0 if 0 else 0)*ax[i]))+((ax[i]<.672)|(ax[i]>.742))*1+(n[i,1]<.4)*1;h[i]+=.0007*bump(d,0,.0016);c[i]=mix(c[i],SUIT_D,.5*bump(d,.0026,.0010))
    bt_=(f2>-.004)&~arm
    if bt_.any():
        i=np.where(bt_)[0];lx=.112;an=np.degrees(np.arctan2(P[i,2]+.035,ax[i]-lx));top=f2[i];w=.040;D=dmk(an/360*.55,top,.0786,.080);bd=sm(.005,.009,top)*sm(w+.001,w-.002,top);h[i]+=.0006*D*bd;c[i]=mix(c[i],SUIT_L*1.12,.55*D*bd);smo[i]+=.14*D*bd;h[i],c[i]=seam(h[i],c[i],np.abs(top-w-.005),an/360*.5)
        d=np.abs(ax[i]-lx)*1.+(P[i,2]>-.03)*1;h[i],c[i]=seam(h[i],c[i],d,P[i,1]);kn=bump(P[i,1],.565,.045);fr=sm(0,.03,-P[i,2]-.035);wr=np.sin(P[i,1]/.014*2*np.pi+2*(ax[i]-lx)/.05)*.5+.5;h[i]+=.0018*kn*fr*wr;c[i]=mix(c[i],SUIT_D,.4*kn*fr*(1-wr));ank=bump(P[i,1],.150,.045);wr=np.sin(P[i,1]/.017*2*np.pi+1.2*np.sin(np.radians(an)))*.5+.5;h[i]+=.0020*ank*wr;c[i]=mix(c[i],SUIT_D,.4*ank*(1-wr));c[i]=mix(c[i],SUIT_L,.30*bump(P[i,1],.565,.05)*sm(.0,.03,P[i,2]+.0))
    C=C*(1-on[:,None])+c*on[:,None];C=mix(C,(104,16,38),.40*bump(s,-.0030,.0035)*(1-on));H=H*(1-on)+(h+fres)*on;dk=np.clip(-fres/.0007,-1,1);c=c;Sm=Sm*(1-on)+smo*on
    global SKN;SKN=1-on
    AL[M]=C;HT[M]=H;PX[M]=pxf;SM_[M]=Sm;return M
MB=paint_body()
def sheet(k,fn):
    w,h=items[k];x0,y0=at[k];iw,ih=w-2*GAP,h-2*GAP;u=(np.arange(w)+.5-GAP)/iw;v=(np.arange(h)+.5-GAP)/ih;uu,vv=np.meshgrid(u,v);r=fn(uu,vv,iw,ih);sl=np.s_[y0:y0+h,x0:x0+w];AL[sl]=r[0];SM_[sl]=r[1]
    if len(r)>2 and r[2] is not None:HT[sl]=r[2]
    if len(r)>3:PX[sl]=r[3]
    if len(r)>4 and r[4] is not None:ME[sl]=r[4]
    if len(r)>5:GL[sl]=r[5]
def nz(h,w,sy,sx,seed):
    n=np.random.default_rng(seed).standard_normal((h,w));n=gaussian_filter(n,(sy,sx),mode='wrap');return n/n.std()
def p_hair(u,v,w,h):
    H_,W_=u.shape;n=nz(H_,W_,150*K,.8*K+.2,1)*.55+nz(H_,W_,220*K,2.6*K,2)*.60+nz(H_,W_,260*K,8*K,3)*.45;st=(u*8)%1;edge=np.minimum(st,1-st);k=np.floor(u*8).astype(int).clip(0,7);tone=np.array([-.34,-.16,-.06,.0,.07,.13,.20,.27])[k];sh=np.array([0,.02,-.02,.03,0,-.03,.02,-.01])[k]
    t=np.clip(.40+.13*n+tone*.8+.26*bump(v,.20+sh,.065)+.15*bump(v,.56+sh,.09)-.10*sm(.03,0,v)-.10*sm(.72,1,v)-.10*bump(v,.38,.08)-.24*sm(.14,0,edge),0,1);R=np.array([[5,4,11],[20,17,36],[44,39,78],[104,100,158],[192,188,232]],'f4');C=np.stack([np.interp(t,[0,.3,.52,.78,1],R[:,c]) for c in range(3)],-1);return C,0.42+.08*np.clip(n,-1,1),.00016*n,np.full(u.shape,.040/(w/8))
def p_horn(u,v,w,h):
    import geo_horn as gh;ph=np.interp(v,gh.T,gh.PH);saw=ph%1;P=np.stack([np.cos(u*2*np.pi)*.9,np.sin(u*2*np.pi)*.9,v*22],-1);n=fbm(P,2.2,4,21);fi=nz(*u.shape,40*K,1.2*K,22)*.5+nz(*u.shape,70*K,4*K,23)*.5;groove=np.exp(-((saw-.98)/.09)**2)+np.exp(-((saw+.02)/.07)**2);C=np.tile(hexs(160,128,82),u.shape+(1,));C=mix(C,(206,178,128),.55*sm(-.3,.9,n+.4*fi)*sm(.05,.6,saw));C=mix(C,(120,80,40),.45*sm(0,1,-n));C=mix(C,(70,40,24),.80*groove*sm(1.0,.86,v));C=mix(C,(96,58,30),.55*sm(.14,0,v));C=mix(C,(222,200,158),.55*sm(.80,1,v));C*=(1+.07*fi)[...,None];return C,np.full(u.shape,.42)+.10*sm(0,1,n)-.18*groove,.0011*(-groove)+.00028*fi+.0005*n,np.full(u.shape,.90/h),None,np.clip(groove*sm(.02,.2,v)*1.0+.8*sm(.90,1,v),0,1)
def cloakp(hem_v,wm,hm,band):
    def f(u,v,w,h):
        x,y_=u*wm,v*hm;n=nz(*u.shape,40*K,40*K,31)*.5+nz(*u.shape,9*K,9*K,32)*.25;C=np.tile(hexs(39,32,54),u.shape+(1,));C=mix(C,(60,50,82),.40*sm(0,1.4,n));C=mix(C,(23,18,33),.45*sm(0,1.4,-n));px=wm/w;xi,yi=np.meshgrid(np.arange(u.shape[1]),np.arange(u.shape[0]));tw=np.sin((xi+yi)*2*np.pi/6)*.5;H=.00010*tw*(.001/px if px>.001 else 1)+.0002*n;C*=(1+.045*tw)[...,None]
        d=(1-v)*hm;b1=sm(band+.0010,band-.0010,d);D=dmk(x,d,band*.84,band*1.0);C=mix(C,(36,29,52),.6*b1);C=mix(C,(84,70,116),.62*D*b1);H=H+.0004*b1+.0003*D*b1;ln_=bump(d,.0035,.0020)+bump(np.minimum(u,1-u)*wm,.0035,.0020);C=mix(C,(96,78,142),.75*np.clip(ln_,0,1));H=H+.0004*np.clip(ln_,0,1)
        for q in(.0085,band+.003):th=bump(np.abs(d-q),0,.0009)*(np.abs((x/.0060)%1-.5)<.36);C=mix(C,(140,114,180),.6*th);H=H+.0005*th
        return C,.34+.02*D*b1+.03*n,H,np.full(u.shape,px),None,np.clip(D*b1*1.0,0,1)*(.12 if hem_v else 0)
    return f
def p_gold(u,v,w,h):
    r=np.hypot((u-.25)*4*.5/.49*1.,(v-.5)*2/.98);a=np.arctan2((v-.5)*2,(u-.25)*4);boss=u<.5;C=np.tile(hexs(206,150,62),u.shape+(1,));H=0*u;inn=sm(.70,.66,r);H=H-.0009*bump(r,.72,.035)-.0006*bump(r,.905,.02)
    sd=0*u
    for q in range(8):aa=q*np.pi/4;x=r*np.cos(a-aa);y_=r*np.sin(a-aa);e=((x-.47)/.155)**2+(y_/.095)**2;sd=np.maximum(sd,np.sqrt(np.clip(1-e,0,1)))
    sd=np.maximum(sd,np.sqrt(np.clip(1-(r/.22)**2,0,1)));H=H+boss*inn*.0016*sd;C=mix(C,(92,52,22),boss*inn*.75*sm(.35,0,sd));C=mix(C,(246,206,120),boss*.6*sm(.6,1,sd));bead=.5+.5*np.cos(a*28);C=mix(C,(120,72,28),boss*.6*bump(r,.72,.05));H=H+boss*.0005*bead*bump(r,.955,.04);C=mix(C,(120,72,28),boss*.5*bump(r,.955,.05)*(1-bead));n=nz(*u.shape,1.2,1.2,41)*.4+nz(*u.shape,14*K,14*K,42)*.6;C*=(1+.06*n)[...,None];return C,.62+.06*n-.2*(1-sd)*inn*boss,H,np.full(u.shape,.070/w),np.where(u<.5,.92,.45)
def p_pipe(u,v,w,h):tw=np.sin((v*12+u*1.2)*2*np.pi);C=np.tile(hexs(58,46,98),u.shape+(1,));C=mix(C,(104,88,158),.5*sm(-.2,1,tw));C=mix(C,(18,13,34),.5*sm(.3,1,-tw));return C,.55+0*u,.00035*tw,np.full(u.shape,.10/h)
def p_boot(u,v,w,h):
    s=(1-np.cos(u*2*np.pi))/2;n=nz(*u.shape,3*K,3*K,51)*.4+nz(*u.shape,40*K,40*K,52)*.6;C=np.tile(SUIT*.84,u.shape+(1,));C=mix(C,SUIT_L*.95,.3*sm(0,1.5,n)+.25*sm(.75,1,s)*sm(.5,.8,v));C=mix(C,SUIT_D,.35*sm(0,1.5,-n));H=.00016*n;sole=sm(.105,.095,s);C=mix(C,(26,18,24),sole);H=H-.0012*bump(s,.115,.012);d=np.abs(v-(.60+.10*np.cos(u*2*np.pi)));pb=bump(d,.0,.030)*(s>.11);C=mix(C,(120,100,150),.75*pb);H=H+.0010*pb;d=np.abs(d-.045);H,C=seam(H,C,np.where(s>.12,d*.24,1),u*.25);cr=np.sin(v*2*np.pi*22+2*np.sin(u*2*np.pi))*.5+.5;k=bump(v,.50,.06)*sm(.4,.8,s);H=H+.0009*k*cr;C=mix(C,SUIT_D,.4*k*(1-cr));return C,.54-.25*sole+.04*n,H,np.full(u.shape,.26/h)
def p_eye(u,v,w,h):
    x,y_=(u-.5)*2,(.5-v)*2;r=np.hypot(x,y_);a=np.arctan2(y_,x);C=np.tile(hexs(176,146,138),u.shape+(1,));C=mix(C,(150,84,84),.75*sm(.35,.62,r));rg=np.random.default_rng(6);ve=0*u;IR=.282
    fib=sum(np.sin(a*k+rg.uniform(0,6)+r*rg.uniform(-9,9))/3 for k in(17,29,41,67,97));q=r/IR;I=np.tile(hexs(226,140,28),u.shape+(1,));I=mix(I,(255,206,84),.80*bump(q,.62,.22)*sm(-.9,1.2,fib));I=mix(I,(150,66,14),.65*sm(-.1,1.3,-fib)*sm(.3,.6,q));I=mix(I,(120,44,10),.70*bump(q,.40,.07));I=mix(I,(255,220,120),.55*sm(.2,-.8,y_/IR)*bump(q,.66,.2));I=mix(I,(52,16,8),sm(.80,.98,q));I=mix(I,(8,4,5),sm(.385,.345,q));I=mix(I,(60,20,8),.45*sm(-.1,.9,y_/IR));C=C*(1-sm(1.03,.97,q))[...,None]+I*sm(1.03,.97,q)[...,None];C=mix(C,(70,20,30),.55*sm(.06,.36,y_)*(1-.4*sm(1.03,.97,q)));hl=np.hypot((x+.105)/1.,(y_-.115)/.85);C=mix(C,(255,250,238),sm(.056,.040,hl));C=mix(C,(255,226,170),.55*sm(.040,.022,np.hypot(x-.10,y_+.11)));return C,.88+0*u,0*u,np.full(u.shape,.03/w),None,.0*u
def p_img(f,sm0,glow=None):
    def g_(u,v,w,h):
        im=Image.open(f).convert('RGB').resize((w,h),Image.LANCZOS);a=np.asarray(im,'f4');a=255*(a/255)**(.58 if 'pome' in f else .9);a=np.pad(a,((GAP,GAP),(GAP,GAP),(0,0)),mode='wrap');l=a@np.array([.3,.59,.11]);H=.00002*(l-gaussian_filter(l,6*K));mx=a.max(-1);G=0*u if glow is None else np.clip((a[...,0]-150)/80,0,1)*np.clip((a[...,1]-70)/60,0,1)*np.clip((60-a[...,2])/40+1,0,1);return a*np.array([1.,.95,.95],'f4'),np.full(u.shape,sm0),H,np.full(u.shape,.3/w),None,G*(glow or 0)
    return g_
sheet('hair',p_hair);sheet('horn',p_horn);sheet('mantle',cloakp(0,1.15,.215,.026));sheet('cape',cloakp(1,.62,1.0,.075));sheet('gold',p_gold);sheet('piping',p_pipe);sheet('boot',p_boot);sheet('eye',p_eye);sheet('dark',lambda u,v,w,h:(np.tile(hexs(20,9,14),u.shape+(1,)),.4+0*u,0*u,1+0*u));sheet('wet',lambda u,v,w,h:(np.tile(hexs(205,120,112),u.shape+(1,)),.95+0*u,0*u,1+0*u))
def p_teeth(u,v,w,h):f=np.abs(np.sin(np.pi*(u*2-1)*7));C=np.tile(hexs(226,206,184),u.shape+(1,));C=mix(C,(120,60,56),.75*sm(.28,.05,f)+.55*sm(.25,0,v));C=mix(C,(90,40,44),.55*sm(.55,1.,np.abs(u*2-1)));return C,.82+0*u,0*u,np.full(u.shape,.043/w)
sheet('teeth',p_teeth);sheet('tongue',lambda u,v,w,h:(mix(np.tile(hexs(150,44,58),u.shape+(1,)),(70,14,26),sm(.6,0,v)),.6+0*u,.00006*nz(*u.shape,1,1,77),np.full(u.shape,.02/w)));sheet('pomegranate',p_img('pomegranate.png',.62,.55));sheet('blade',p_img('blade.png',.5,1.))
def pk(uv,k):w,h=items[k];x0,y0=at[k];return uv*np.array([w-2*GAP,h-2*GAP])+GAP+np.array([x0,y0])
gx=np.zeros_like(HT);gy=np.zeros_like(HT);gx[:,1:-1]=(HT[:,2:]-HT[:,:-2])/2;gy[1:-1]=(HT[2:]-HT[:-2])/2
for (x0,y0),(w,h) in [(at[k],items[k]) for k in items]:              # no slope across the border of a piece
    gx[y0:y0+h,[x0,x0+w-1]]=0;gy[[y0,y0+h-1],x0:x0+w]=0
skm=np.zeros((HH,S),'f4');skm[MB]=SKN;kc=1-.72*skm;cv=np.clip((HT-gaussian_filter(HT,2.2))/PX,-.5,.5)*kc;cw=np.clip((HT-gaussian_filter(HT,9))/PX/2.5,-.5,.5);AL*=(1+.75*cv+.55*cw)[...,None];SM_+=.12*cv+.08*cw
k=1.0;NM=np.dstack([-gx/PX*k,gy/PX*k,np.ones_like(HT)]);NM/=np.linalg.norm(NM,axis=-1,keepdims=True)
sv=lambda a,n:Image.fromarray(np.clip(a,0,255).round().astype('u1')).save(n,compress_level=1)
sv(AL,'albedo.png');sv((NM*.5+.5)*255,'normal.png');sv(np.dstack([ME*255,SM_*255,0*ME]),'mat.png');sv(np.dstack([GL*255]*3),'glow.png')
Vs=[V];Ns=[N];Us=[UB/SZ];Fs=[F];Ws=[b['W']];o=len(V);tag=[np.zeros(len(F),int)];names=['body']
Ws[0]=np.c_[b['W'],np.zeros((len(V),27))]
pickle.dump(dict(parts=[dict(name='body',suit=np.maximum.reduce(suit.fields(V,(np.abs(V[:,0])>.20)&(V[:,1]>1.3),None))>0,V=V,N=N,F=F,UV=UB/SZ,W=b['W'])]+[dict(p,UV=pk(p['UV'],p['sheet'])/SZ) for p in L]),open('model.pkl','wb'))

pickle.dump(dict(at=at,items=items,GAP=GAP,SZ=SZ),open('packing.pkl','wb'))
