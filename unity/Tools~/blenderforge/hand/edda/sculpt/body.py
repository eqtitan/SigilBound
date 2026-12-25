"""Base body: MakeHuman CC0 mesh, morphed and posed to the turnaround. World: x = her left, -y = forward, z up, metres."""
import numpy as np, json, glob, os
from paths import MH as D,SRC
def load_obj(p):
    V=[];F=[];FT=[];G=[];T=[];g=''
    for l in open(p):
        s=l.split()
        if not s: continue
        if s[0]=='v': V.append([float(a) for a in s[1:4]])
        elif s[0]=='vt': T.append([float(a) for a in s[1:3]])
        elif s[0]=='g': g=s[1]
        elif s[0]=='f': F.append([int(a.split('/')[0])-1 for a in s[1:]]);FT.append([int(a.split('/')[1])-1 for a in s[1:]]);G.append(g)
    return np.array(V),F,np.array(T),FT,G
def tgt(V,name,w):
    if w==0: return
    p=D+'targets/'+name+'.target'
    a=np.array([[float(x) for x in l.split()] for l in open(p) if l.strip() and l[0]!='#'],float).reshape(-1,4); V[a[:,0].astype(int)]+=w*a[:,1:4]
def both(V,name,w):
    d,n=name.split('/'); tgt(V,f'{d}/l-{n}',w); tgt(V,f'{d}/r-{n}',w)
def rot(axis,ang):
    a=np.asarray(axis,float);a=a/np.linalg.norm(a);K=np.array([[0,-a[2],a[1]],[a[2],0,-a[0]],[-a[1],a[0],0]]);return np.eye(3)+np.sin(ang)*K+(1-np.cos(ang))*K@K
def aimR(a,b):
    a=a/np.linalg.norm(a);b=b/np.linalg.norm(b);c=np.cross(a,b);s=np.linalg.norm(c);return np.eye(3) if s<1e-9 else rot(c,np.arctan2(s,a@b))
REST=.6
UA,LA=.0,.0
STR=(.2969,.2442)
AU,AL=(.1149,.0781,-.2624),(.1100,-.0820,-.2020)
MORPH=dict(muscle=.80,weight=.60)
FACE=[('head/head-scale-vert-decr',.0),('chin/chin-prominent-incr',.25),('chin/chin-width-decr',.15),('chin/chin-bones-incr',.45),
 ('eyebrows/eyebrows-trans-down',.35),('eyebrows/eyebrows-angle-up',.25),('nose/nose-scale-horiz-decr',.25),('nose/nose-hump-incr',.12),('nose/nose-point-up',.15),('nose/nose-width2-decr',.25),
 ('mouth/mouth-lowerlip-volume-incr',.30),('mouth/mouth-upperlip-volume-incr',.20),('mouth/mouth-scale-horiz-decr',.05),('mouth/mouth-angles-down',.12),('neck/neck-scale-horiz-incr',.15)]
FACE2=[('cheek/cheek-bones-incr',.5),('cheek/cheek-volume-decr',.35),('eyes/eye-scale-incr',.18),('eyes/eye-corner2-up',.35),('eyes/eye-height2-decr',.25),('armslegs/lowerarm-scale-vert-incr',LA),('armslegs/upperarm-scale-vert-incr',UA),('armslegs/hand-scale-incr',.55),('armslegs/hand-fingers-length-incr',.5)]
BODYT=[('torso/torso-vshape-incr',.25),('torso/torso-scale-horiz-incr',.25),('hip/hip-scale-horiz-incr',.2)]
def build(pose=True,H=1.700,HS=1.10):
    V,F,T,FT,G=load_obj(D+'3dobjs/base.obj'); m,w=MORPH['muscle'],MORPH['weight']
    tgt(V,'macrodetails/caucasian-female-young',1.)
    mm=dict(averagemuscle=1-(m-.5)*2,maxmuscle=(m-.5)*2)
    for k,a in mm.items():
        tgt(V,f'macrodetails/universal-female-young-{k}-averageweight',a); tgt(V,f'macrodetails/proportions/female-young-{k}-averageweight-idealproportions',a*.6)
    for n,a in FACE+BODYT: tgt(V,n,a)
    for n,a in FACE2: both(V,n,a)
    if os.path.exists(SRC+'face.json'):
        for n,a in json.load(open(SRC+'face.json')).items(): (both if n[:2] in('ey','ch') and n[:5] in('eyes/','cheek') else tgt)(V,n,a)
    V=np.stack([V[:,0],-V[:,2],V[:,1]],1)/10
    bi=np.unique(np.concatenate([f for f,g in zip(F,G) if g=='body'])); z0,z1=V[bi,2].min(),V[bi,2].max(); s=H/(z1-z0); V=(V-[0,0,z0])*s
    S=json.load(open(D+'rigs/default.mhskel')); hv=V[np.concatenate([S['joints'][S['bones'][q]['head']] for q in('head',)])].mean(0); nz=V[np.array(S['joints'][S['bones']['neck02']['head']])].mean(0)
    w_=np.clip((V[:,2]-nz[2])/(hv[2]+.02-nz[2]),0,1)*(np.abs(V[:,0])<.14); w_=w_*w_*(3-2*w_); piv=np.array([0,nz[1],nz[2]+.02]); V=V+(V-piv)*((HS-1)*w_)[:,None]; V[:,1]+=.009*w_; W=json.load(open(D+'rigs/default_weights.mhw'))['weights']; Jn=S['joints']; B=S['bones']
    J=lambda n:V[Jn[n]].mean(0)
    hd={b:J(B[b]['head']) for b in B}; tl={b:J(B[b]['tail']) for b in B}
    V[:,1]-=hd['upperleg01.L'][1]; hd={b:J(B[b]['head']) for b in B}; tl={b:J(B[b]['tail']) for b in B}
    for sd,sg in(('.L',1),('.R',-1)):      # lengthen the arm bones to the measured elbow and wrist
        p,q,r=hd['upperarm01'+sd],hd['lowerarm01'+sd],hd['wrist'+sd]; a1,a2=q-p,r-q; l1,l2=np.linalg.norm(a1),np.linalg.norm(a2); a1/=l1;a2/=l2; t1=(V-p)@a1; t2=(V-q)@a2; f=hd['finger3-1'+sd]
        d=np.minimum.reduce([np.linalg.norm(V-(p+np.clip(t1,0,l1)[:,None]*a1),axis=1),np.linalg.norm(V-(q+np.clip(t2,0,l2)[:,None]*a2),axis=1),np.linalg.norm(V-f,axis=1)*.5])
        m=(d<.10)&(V[:,0]*sg>p[0]*sg-.005); V+=(m*np.clip(t1/l1,0,1)*(STR[0]-l1))[:,None]*a1+(m*np.clip(t2/l2,0,1)*(STR[1]-l2))[:,None]*a2
    hd={b:J(B[b]['head']) for b in B}; tl={b:J(B[b]['tail']) for b in B}
    order=[];
    def add(b):
        if b in order: return
        if B[b]['parent']: add(B[b]['parent'])
        order.append(b)
    for b in B: add(b)
    loc={}; X={}
    def run():
        X.clear()
        for b in order:
            p=B[b]['parent']; Rp,tp=X[p] if p else (np.eye(3),np.zeros(3)); R=loc.get(b,np.eye(3)); R2=Rp@R; X[b]=(R2,Rp@hd[b]+tp-R2@hd[b])
    run()
    if pose:
        def aim(b,end,d):       # point bone chain b..end along d
            run(); p=B[b]['parent']; Rp=X[p][0]; r=hd[end]-hd[b] if end in hd else tl[b]-hd[b]; loc[b]=Rp.T@aimR(Rp@r,np.asarray(d,float))@Rp; 
        for sd,sg in(('.L',1),('.R',-1)):
            aim('clavicle'+sd,'upperarm01'+sd,(sg*.9,.16,.06))
            aim('upperarm01'+sd,'lowerarm01'+sd,(sg*AU[0],AU[1],AU[2])); aim('lowerarm01'+sd,'wrist'+sd,(sg*AL[0],AL[1],AL[2])); aim('wrist'+sd,'finger3-1'+sd,(sg*.38,-.17,-1.))
            aim('upperleg01'+sd,'lowerleg01'+sd,(sg*.115,-.02,-1.)); aim('lowerleg01'+sd,'foot'+sd,(sg*.10,.08,-1.))
            run(); b='foot'+sd; Rp=X[B[b]['parent']][0]; r=Rp@(tl[b]-hd[b]); h=np.array([sg*.24,-1,0]); h/=np.linalg.norm(h); rest=tl[b]-hd[b]; dz=rest[2]/np.linalg.norm(rest[:2]); loc[b]=Rp.T@aimR(r,np.array([h[0],h[1],dz]))@Rp
            # roll the forearm so the palm faces the thigh, then curl the fingers
            for f in range(2,6):
                for k,a in((1,.10),(2,.20),(3,.15)):
                    b=f'finger{f}-{k}{sd}'; d=tl[b]-hd[b]; ax=hd['finger5-1'+sd]-hd['finger2-1'+sd]; loc[b]=rot(ax*sg,(a+.05*(f-2)))
            loc['finger1-2'+sd]=rot(hd['finger5-1'+sd]-hd['finger2-1'+sd],-.1*sg)
        run()
        M=np.zeros((len(V),3));sw=np.zeros(len(V))
        for b,l in W.items():
            if not l: continue
            a=np.array(l);i=a[:,0].astype(int);R,t=X[b];M[i]+=a[:,1:2]*(V[i]@R.T+t);sw[i]+=a[:,1]
        V=np.where(sw[:,None]>0,M/np.maximum(sw[:,None],1e-9),V)
    if os.path.exists(SRC+'face_rest.npz') and os.environ.get('NOREST') is None:
        q=np.load(SRC+'face_rest.npz');P,d=q['P'],q['d'];k=np.where(V[:,2]>1.0)[0];from scipy.spatial import cKDTree
        off=V[[6799,7770,302,5171]].mean(0)-q['ref'].mean(0)
        for sx in (0,):
            D2=((V[k][:,None]-(P+off)[None])**2).sum(2);w=np.exp(-D2/(2*.013**2));den=w.sum(1);far=np.clip(den/6.,0,1);V[k]+=(w@d/np.maximum(den,1e-9)[:,None])*far[:,None]*REST*(1-.92*np.exp(-((V[k][:,0]/.034)**2+((V[k][:,2]-V[493,2])/.013)**2)))[:,None]
    if os.environ.get('NOREST') is None and pose:   # measured against the front picture: lids 1.4 mm lower, mouth 4 mm and nose 3 mm wider
        for lid,dz in((11465,-.0016),(6828,.0002)):
            for sg in(1,-1):
                c=V[lid]*[sg,1,1]; q=V-c; V[:,2]+=dz*np.exp(-(q[:,0]/.013)**2-(np.where(q[:,2]>0,q[:,2]/.007,q[:,2]/.0022))**2)*(V[:,1]<-.07)*(V[:,2]>1.5)*(np.abs(V[:,0])<.08)
        x=V[:,0]; f=(V[:,1]<-.05)&(V[:,2]>1.45); V[:,0]+=f*x*(.08*np.exp(-((V[:,2]-V[493,2])/.012)**2-(x/.038)**4)+.07*np.exp(-((V[:,2]-V[302,2])/.011)**2-(x/.026)**4))
    if os.path.exists(SRC+'face_fine.npz') and os.environ.get('NOREST') is None and pose: V=V+np.load(SRC+'face_fine.npz')['d']
    j={b:X[b][0]@hd[b]+X[b][1] for b in B}; jt={b:X[b][0]@tl[b]+X[b][1] for b in B}
    dz=V[bi,2].min(); V[:,2]-=dz-.030
    for d in(j,jt):
        for b in d: d[b][2]-=dz-.030
    dom=np.zeros(len(V),int);bw=np.zeros(len(V))
    for k,b in enumerate(order):
        if W.get(b):
            a=np.array(W[b]);i=a[:,0].astype(int);u=a[:,1]>bw[i];dom[i[u]]=k;bw[i[u]]=a[u,1]
    return dict(V=V,F=F,G=G,j=j,jt=jt,dom=dom,order=order)
def group(b,names):
    f=[q for q,g in zip(b['F'],b['G']) if g in names]; u=np.unique(np.concatenate(f)); m=-np.ones(len(b['V']),int);m[u]=np.arange(len(u));return b['V'][u],[[int(m[i]) for i in q] for q in f],u
def eyes(b):
    """high-poly eyes, fitted by the .mhclo barycentric map"""
    ln=open(D+'eyes/high-poly/high-poly.mhclo').read().split('\n'); i=[k for k,l in enumerate(ln) if l.startswith('verts')][0]; sc={}
    for l in ln:
        for a in 'xyz':
            if l.startswith(a+'_scale'): q=l.split(); sc[a]=(int(q[1]),int(q[2]),float(q[3]))
    out=[];V=b['V']; ax=dict(x=0,y=2,z=1); s={a:abs(V[p][ax[a]]-V[q][ax[a]])/d for a,(p,q,d) in sc.items()}
    for l in ln[i+1:]:
        q=l.split()
        if len(q)==9: k=[int(x) for x in q[:3]];w=[float(x) for x in q[3:6]];o=[float(x) for x in q[6:]]; out.append(sum(a*V[c] for a,c in zip(w,k))+np.array([o[0]*s['x'],-o[2]*s['z'],o[1]*s['y']]))
        elif len(q)==1 and q[0].isdigit(): out.append(V[int(q[0])])
        elif out: break
    _,F,T,FT,_=load_obj(D+'eyes/high-poly/high-poly.obj');O=np.array(out)
    if os.path.exists(SRC+'face_fine.npz') and not os.environ.get('NOREST'):   # seat the eyeballs behind the reshaped lids
        d=np.load(SRC+'face_fine.npz')['d'];V0=V-d;bf=np.unique([i for f,g in zip(b['F'],b['G']) if g=='body' for i in f]);O0=O.copy()
        for s in(1,-1):
            m=O[:,0]*s>0;q=O0[m];c=(q.min(0)+q.max(0))/2;r=(q.max(0)-q.min(0))[0]/2;print('eye',c.round(4),round(r,4))
            # iris centres read on the front head picture; depth from the lids
            z_=np.load(SRC+'face_fine.npz');cc=z_['cc'];o=z_['out'];C=json.load(open(SRC+'cams2.json'))['front'];from facetex import camf;from scipy.optimize import least_squares
            px=np.array([[593.,380.],[432.,380.]]);B=np.array([0,.008,0.])
            for _ in range(3):
                if s<0: B=B1*[-1,1,1]-[0,-.0018,.0010];break
                B[[0,2]]=least_squares(lambda p:np.r_[(camf(C,np.array([c+[p[0],B[1]-r,p[1]],(c+[p[0],B[1]-r,p[1]])*[-1,1,1]]),cc)-px).ravel()],B[[0,2]]).x
                k=o[(np.linalg.norm((V[o]-c-B)[:,[0,2]],axis=1)<r*.95)&(np.abs(V[o][:,2]-c[2]-B[2])<.012)&(V[o][:,1]<c[1])];k=np.r_[k];q_=V[k]
                B[1]=min((np.sum((.0002-g).clip(0)**2)*30+np.mean(np.sort(g)[:40]**2)*12,dy) for dy in np.arange(-.004,.013,.0004) for g in [np.linalg.norm(q_-c-[B[0],dy,B[2]],axis=1)-r])[1]
            B=B+[0,-.0018,.0010];B1=B;print('  moved mm',(B*1000).round(1));O[m]+=B
    return O,F,T,FT
if __name__=='__main__':
    b=build(); 
    for n in('head','neck01','spine01','clavicle.L','upperarm01.L','lowerarm01.L','wrist.L','finger3-1.L','upperleg01.L','lowerleg01.L','foot.L','root'): print(n,b['j'][n].round(3))
    e=eyes(b); print(e[0].shape,len(e[1]),e[0].min(0),e[0].max(0)); V,F,u=group(b,{'body'}); print(V.min(0),V.max(0))
