"""Drawn effect textures for Ashmira's spells (numpy, no outside material)."""
import numpy as np, sys
from scipy.ndimage import gaussian_filter, map_coordinates
from PIL import Image, ImageDraw
O=(sys.argv[1] if len(sys.argv)>1 else '../../../Assets/Resources/Fx/Ashmira').rstrip('/')+'/'; rng=np.random.default_rng(5)
def grid(n): y,x=np.mgrid[0:n,0:n]; return (x+.5)/n*2-1, 1-(y+.5)/n*2
def sm(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def fbm(n,cells,seed,oct=5):
    r=np.random.default_rng(seed); o=np.zeros((n,n)); amp=1; tot=0
    for k in range(oct):
        c=cells*2**k; g=r.random((c,c)); yy,xx=np.mgrid[0:n,0:n]/n*c
        o+=amp*map_coordinates(g,[yy,xx],order=3,mode='grid-wrap'); tot+=amp; amp*=.5
    o=(o/tot-.5)*2.2+.5; return np.clip(o,0,1)
def save(name,rgb,a,pre=True):
    a=np.clip(a,0,1); rgb=np.broadcast_to(np.asarray(rgb,float),a.shape+(3,))
    Image.fromarray((np.dstack([np.clip(rgb,0,1),a])*255).astype(np.uint8),'RGBA').save(O+name)
# --- pomegranate blossom petal (4 variants in 2x2), shaded, folded
n=128; s=np.zeros((256,256,4))
for i in range(4):
    x,y=grid(n); bend=.25*(i-1.5)*y; w=(.62-.06*i)*np.sqrt(np.clip(1-((y+.05)/.93)**2,0,1))*(.62+.38*sm(-1,.5,y)); e=(np.abs(x-bend)/np.maximum(w,1e-3))
    wav=.05*np.sin(y*9+i); a=sm(1,.88,e+wav)*(np.abs(y+.05)<.93); fold=.5+.5*np.tanh((x-bend)*4+np.sin(y*3+i)); vein=1-.18*np.exp(-(np.sin((x-bend)/np.maximum(w,.05)*7)**2)*9)
    base=np.array([1,.23,.11]); deep=np.array([.62,.02,.07]); tip=np.array([1,.62,.32]); m=(sm(-1,.9,y))[...,None]
    c=(deep*(1-m)+base*m)*(.62+.5*fold[...,None])*vein[...,None]; c=c*(1-.5*sm(.75,1,e)[...,None])+tip*.5*sm(.72,1,e)[...,None]
    s[(i//2)*n:(i//2+1)*n,(i%2)*n:(i%2+1)*n]=np.dstack([c,a])
save('petal.png',s[...,:3],s[...,3])
# --- ruby seed (aril): a teardrop gem with a lit inside
x,y=grid(128); w=.62*np.sqrt(np.clip(1-(y/.9)**2,0,1))*(1-.35*sm(-.2,.9,y)); e=np.abs(x)/np.maximum(w,1e-3); a=sm(1,.93,e)*(np.abs(y)<.9)
core=np.exp(-((x)**2/.05+(y+.15)**2/.12)); spec=np.exp(-((x+.2)**2/.012+(y-.1)**2/.06)); rim=sm(.55,1,e)
c=np.array([.62,.02,.06])[None,None]+core[...,None]*np.array([.38,.62,.3])+spec[...,None]*.7+rim[...,None]*np.array([.35,.1,.08]); save('seed.png',c,a)
# --- scorch: burnt centre with glowing cracks (additive cracks separate)
n=256; x,y=grid(n); r=np.hypot(x,y); f=fbm(n,5,3); f2=fbm(n,9,8); rag=r+.35*(f-.5)
save('scorch.png',np.array([.03,.015,.02]),sm(.85,.2,rag)*.8)
rid=1-np.abs(fbm(n,6,21,3)*2-1); crack=np.clip((rid-.76)/.24,0,1)**1.3*sm(.8,.15,rag); glow=gaussian_filter(crack,5)
save('cracks.png',np.dstack([np.ones((n,n)),.35+.55*crack,.05+.4*crack**2]),crack+glow*.9)
# --- soft shock ring with ragged fire edge
a=np.arctan2(y,x); 
def around(freq,seed): fn=fbm(256,4,seed); return map_coordinates(fn,[(np.sin(a)*freq+1)%1*256,(np.cos(a)*freq+1)%1*256],order=1,mode='grid-wrap')
rr=r+.10*(around(.9,4)-.5)+.03*(f2-.5); band=np.exp(-((rr-.8)/.035)**2)+.55*sm(.35,.8,rr)*sm(.86,.8,rr)*np.clip(f2*1.6-.3,0,1); save('ring.png',np.ones(3),band)
# --- blossom sigil: gold filigree with pomegranate blossom (line art, antialiased by supersampling)
S=2048; im=Image.new('L',(S,S),0); d=ImageDraw.Draw(im); C=S/2
def poly(pts,w,fill=255): d.line([(C+p[0]*C*.96,C-p[1]*C*.96) for p in pts],fill=fill,width=int(w),joint='curve')
def circ(r0,w,fill=255): b=r0*C*.96; d.ellipse([C-b,C-b,C+b,C+b],outline=fill,width=int(w))
for r0,w in ((.985,9),(.95,4),(.70,6),(.665,3),(.30,5)): circ(r0,w)
T=np.linspace(0,1,40)
for i in range(6):   # petals between .30 and .66
    a0=i*np.pi/3+np.pi/2
    for sgn in (-1,1):
        for k,(wd,lw) in enumerate(((.40,8),(.27,4),(.13,3))):
            rad=.29+(.655-.29)*T; an=a0+sgn*wd*np.sin(np.pi*T**.85); poly(np.stack([rad*np.cos(an),rad*np.sin(an)],1),lw)
for i in range(12):  # vine scrolls and leaves in the outer band
    a0=i*np.pi/6; th=a0+T*np.pi/6; rad=.825+.075*np.sin(T*2*np.pi); poly(np.stack([rad*np.cos(th),rad*np.sin(th)],1),6)
    for q,sg in ((.25,-1),(.75,1)):
        th0=a0+q*np.pi/6; u=np.linspace(0,1,20)
        for h in (-1,1):
            rad=.825+sg*(.01)+h*.026*np.sin(np.pi*u); th=th0+(u-.5)*.17; poly(np.stack([rad*np.cos(th),rad*np.sin(th)],1),5)
        spir=np.linspace(0,1,40); rs=.045*(1-spir); ce=(.825-sg*.055); px=ce*np.cos(th0)+rs*np.cos(spir*11+i); py=ce*np.sin(th0)+rs*np.sin(spir*11+i); poly(np.stack([px,py],1),4)
for i in range(18):  # seeds round the heart
    an=i*np.pi/9; p=(.355*np.cos(an),.355*np.sin(an)) if i%3 else (.24*np.cos(an),.24*np.sin(an)); b=.017*C; d.ellipse([C+p[0]*C*.96-b,C-p[1]*C*.96-b,C+p[0]*C*.96+b,C-p[1]*C*.96+b],fill=255)
for i in range(6):   # crown of the fruit
    an=i*np.pi/3; poly([(.0,.0),(.17*np.cos(an-.22),.17*np.sin(an-.22)),(.25*np.cos(an),.25*np.sin(an)),(.17*np.cos(an+.22),.17*np.sin(an+.22)),(0,0)],5)
L=np.asarray(im.resize((512,512),Image.LANCZOS))/255.; g=gaussian_filter(L,4)*1.6+gaussian_filter(L,12)*1.2; save('sigil.png',np.ones(3),np.clip(L*.95+g*.42,0,1))
# --- fire crescent: 4x4 frames 256: sweeps on, then erodes from the tail
n=256; sheet=np.zeros((1024,1024,4)); x,y=grid(n); xb,yb=x,y; x=x*1.24; y=y*1.24
cx0,cy0=0,-.5; r=np.hypot(x-cx0,(y-cy0)); ang=np.arctan2(x-cx0,y-cy0)   # 0 = top, + right
u=(ang+1.55)/3.1; nz=fbm(512,6,31,5); 
for k in range(16):
    t=k/15; head=np.clip(t/.30,0,1)*1.12; tail=np.clip((t-.12)/.88,0,1)**1.1
    v=(r-.80)/(.36); strm=map_coordinates(nz,[(r*260+40)%512,(u*150-t*150)%512],order=1,mode='grid-wrap'); fine=map_coordinates(nz,[(r*700)%512,(u*230-t*260+90)%512],order=1,mode='grid-wrap')
    wid=np.sin(np.pi*np.clip(u,0,1))**.7; edge=np.exp(-((r-1.10)/.018)**2)*wid; body=sm(1.12,1.07,r)*sm(1.12-.52*wid,1.12,r)
    life=sm(head,head-.12,u)*sm(tail*1.15-.25,tail*1.15+.12,u); er=np.clip((strm*.6+fine*.6)-(.02+.60*t)-(.42*(1.1-r)),0,1)
    b=np.clip(body*er*2.6,0,1)*life; e=edge*life*(1-t)**.6*1.2; heat=np.clip(b*(1.15-1.0*t)*(.35+.8*sm(.75,1.1,r))+e,0,1.1)
    xs=[0,.12,.3,.5,.75,1.05]; col=np.stack([np.interp(heat,xs,c) for c in ([.2,.55,.95,1,1,1],[.01,.05,.2,.45,.75,.97],[.02,.02,.03,.07,.28,.8])],-1)
    al=np.clip(b*1.2+e,0,1)*sm(1,.9,np.maximum(np.abs(xb),np.abs(yb))); fr=np.dstack([col,al]); sheet[(k//4)*n:(k//4+1)*n,(k%4)*n:(k%4+1)*n]=fr
save('slash.png',sheet[...,:3],sheet[...,3])
# --- the orchard tree of light: 4x4 frames 256, grows then blossoms (R = branches, G = blossom, B = glow)
S=512; branches=[]; blooms=[]; r2=np.random.default_rng(12)
def grow(p,an,ln,w,t0,dep):
    pts=[p]; m=8
    for i in range(m): an+=r2.normal(0,.10)+(.03 if dep else 0)*np.sign(np.cos(an)); p=(p[0]+ln/m*np.cos(an),p[1]+ln/m*np.sin(an)); pts.append(p)
    t1=t0+(.24 if dep==0 else .15); branches.append((pts,w,t0,t1))
    if dep>=4: blooms.append((p,t1)); return
    if dep>=2: blooms.append((pts[5],t1))
    for q in ([-.55,.5] if dep else [-.72,.02,.7]): grow(p,an+q+r2.normal(0,.12),ln*(.74 if dep else .62)*r2.uniform(.85,1.12),w*.62,t1-.02,dep+1)
grow((0,-.96),np.pi/2,.62,30,0,0)
tree=np.zeros((1024,1024,3))
for k in range(16):
    t=k/11; B=Image.new('L',(S,S)); F=Image.new('L',(S,S)); db=ImageDraw.Draw(B); df=ImageDraw.Draw(F)
    P=lambda p:(S/2+p[0]*S/2*.98,S/2-p[1]*S/2*.98)
    for pts,w,t0,t1 in branches:
        q=np.clip((t-t0)/(t1-t0),0,1); mm=int(np.ceil(q*(len(pts)-1)))
        for i in range(mm): db.line([P(pts[i]),P(pts[i+1])],fill=255,width=max(1,int(w*S/1024*(1-.35*i/8)*(.5+.5*min(1,q+.2)))))
    for (p,t1),j in zip(blooms,range(999)):
        q=np.clip((t-t1+.03)/.22,0,1); rr=q*(6+3*(j%3)); c=P(p)
        if q>0:
            for m in range(5): an=m*2*np.pi/5+j; df.ellipse([c[0]+rr*.75*np.cos(an)-rr*.6,c[1]+rr*.75*np.sin(an)-rr*.6,c[0]+rr*.75*np.cos(an)+rr*.6,c[1]+rr*.75*np.sin(an)+rr*.6],fill=150+(m*40)%105)
    b=np.asarray(B)/255.; f_=np.asarray(F)/255.; gl=gaussian_filter(b,7)*.9+gaussian_filter(f_,8)*.9
    for ch,q in ((0,b),(1,f_),(2,gl)): tree[(k//4)*256:(k//4+1)*256,(k%4)*256:(k%4+1)*256,ch]=np.asarray(Image.fromarray(q.astype(np.float32)).resize((256,256),Image.BOX))
b,f_,gl=tree[...,0],tree[...,1],np.clip(tree[...,2],0,1); gold=np.array([1,.74,.34]); pink=np.array([1,.26,.16]); gc=np.array([1,.45,.15])
c=b[...,None]*gold*(1-f_[...,None])+f_[...,None]*pink*1.1+gl[...,None]*gc*.35; al=np.clip(c.max(-1),0,1); yy=np.tile(np.linspace(0,1,256),4)[:,None]; al*=1-.0*yy
save('tree.png',c/np.maximum(c.max(-1,keepdims=True),1e-3),al)
# leaf (gold-green) and light rays
x,y=grid(128); w=.36*np.clip(1-x*x,0,1)**.8; a=sm(1,.86,np.abs(y+.08*np.sin(x*3))/np.maximum(w,1e-3))*(np.abs(x)<.98); rib=np.exp(-(y+.08*np.sin(x*3))**2/.0008); c=np.array([.30,.62,.16])*(.7+.4*(y>-.08*np.sin(x*3)))[...,None]+rib[...,None]*np.array([.6,.45,.1]); save('leaf.png',c,a)
n=256; x,y=grid(n); r=np.hypot(x,y); an=np.arctan2(y,x); R=np.zeros((n,n)); q=np.random.default_rng(9)
for i in range(26): a0=q.uniform(-np.pi,np.pi); w=q.uniform(.015,.07); d_=np.angle(np.exp(1j*(an-a0))); R+=np.exp(-(d_/w)**2)*q.uniform(.4,1)*sm(q.uniform(.55,1),.1,r)
save('rays.png',np.ones(3),np.clip(R,0,1)*sm(.02,.15,r)*.9+np.exp(-(r/.12)**2))

# shaft of light (Pomegranate Grace): soft sides, streaks along its length, fading at the top and brightest low down
_w,_h=128,256; _x=(np.arange(_w)+.5)/_w*2-1; _y=(np.arange(_h)+.5)/_h   # y: 0 top, 1 foot
_r=np.random.default_rng(9); _s=gaussian_filter(_r.random(_w),3); _s=(_s-_s.min())/(_s.max()-_s.min())
_a=(np.exp(-_x**2*5)*(1-_x**2)*(.45+.55*_s))[None,:]*(sm(0,.45,_y)*(1-sm(.86,1,_y)))[:,None]
_p=np.full((_h,_w,4),255,np.uint8); _p[...,3]=(np.clip(_a,0,1)*255).astype(np.uint8); Image.fromarray(_p,'RGBA').save(O+'shaft.png')
