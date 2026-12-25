"""The sculpt's pieces as light meshes: every sheet keeps its own grid as texture coordinates, so the fine shape can be baked exactly (bake.py).
writes low.pkl: parts (name, V, N in the sculpt's pose, F, UV in atlas share, weights) and where each sheet lies on the texture."""
from lib import *
import skel,pickle,re
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree
SMOOTH=dict(wool=.011,trouser=.010,leather=.003,redleather=.003,steel=.0022,steelw=.0022,rubber=.003);CELL=dict(wool=.016,trouser=.017,steel=.010,steelw=.010,leather=.010,redleather=.010,rubber=.012,bone=.008)
GRIP=.30                                                     # metres from the pommel to the middle of the fist
DENS=dict(vest=.75,coatbase=.3,seat=.25,trousers=.7,sleeve=.85,collar=1.05,breastplate=1.15,backplate=1.0,sternum=1.4,pauldronL=1.15,sole=.55,heel=.45,fore=.45,shaft=.7,glove=.8,backstrap=.9,third=.8,crossA=.9,crossB=.9,kneestrap=.6)
TWIN=[(r'_R$',''),(r'^skirtR$','skirtL'),(r'^finL$','finU'),(r'^crossB$','crossA'),(r'^armband2$','armband1'),(r'^m_flangeB$','m_flangeA')]
def oddsmooth(P,s,wrap,axis):
    """smoothing that leaves the borders where they are"""
    if s<.35: return P
    n=P.shape[axis];k=min(int(4*s)+1,n-1)
    if wrap: return gaussian_filter1d(P,s,axis=axis,mode='wrap')
    P=np.moveaxis(P,axis,0);a=2*P[:1]-P[k:0:-1];z=2*P[-1:]-P[-2:-k-2:-1];return np.moveaxis(gaussian_filter1d(np.r_[a,P,z],s,axis=0)[k:-k],0,axis)
def gridn(P,wrap):
    du=(np.roll(P,-1,1)-np.roll(P,1,1)) if wrap else np.gradient(P,axis=1);n=np.cross(du,np.gradient(P,axis=0));l=np.linalg.norm(n,axis=-1,keepdims=True)
    for r,q in((0,1),(-1,-2)): bad=l[r,:,0]<1e-12;n[r,bad]=n[q,bad];l[r,bad]=l[q,bad]
    return n/np.maximum(l,1e-14)
def tris(I,flip):
    a,b,c,d=I[:-1,:-1].ravel(),I[:-1,1:].ravel(),I[1:,1:].ravel(),I[1:,:-1].ravel();F=np.r_[np.c_[a,b,c],np.c_[a,c,d]];return F[:,::-1] if flip else F
def build():
    d=pickle.load(open(W+'/geo2.pkl','rb'));out=d['out'];b=skel.make(d['body']);BWt=skel.body_weights(d['body'],b);BV=np.asarray(d['body']['V']);seat=[o[0] for o in out].index('seat');parts=[];rects={};cnt={}
    seen=np.unique(np.concatenate([np.asarray(f) for f,q in zip(d['body']['F'],d['body']['G']) if q=='body']))
    ix=b.ix;tree=cKDTree(BV[seen]);one=lambda n,**w:np.tile(sum(np.eye(len(ix))[ix[k]]*v for k,v in w.items()),(n,1))
    def near(P,allow=None,k=12):
        q,i=tree.query(P,k=k);a=1/(q+.004)**2;w=(BWt[seen][i]*a[...,None]).sum(1)
        if allow is not None: w=w*np.array([any(n.startswith(p) for p in allow) for n in b.jn])
        return w/np.maximum(w.sum(1,keepdims=True),1e-9)
    def torso(P):
        z=P[:,2];w=np.zeros((len(P),len(ix)));q=[('pelvis',.985),('spine_01',1.085),('spine_02',1.20),('spine_03',1.44),('neck_01',9)];hi=np.ones(len(P))
        for n,t in q: u=sm(t-.035,t+.035,z) if t<9 else 0*z;w[:,ix[n]]=hi*(1-u);hi=hi*u
        return w
    def weights(n,P,side):
        if n.startswith('m_') or n=='mace': return one(len(P),hand_r=1)
        s='_l' if side>0 else '_r';o=len(P);z=P[:,2];K=lambda **w:one(o,**{(k+s if k in('clavicle','upperarm','lowerarm','hand','thumb_01','thigh','calf','foot','ball') else k):v for k,v in w.items()})
        if n in('breastplate','backplate','sternum','sidestrap','backstrap','shstrap','throat'): u=sm(1.13,1.23,z)[:,None];return K(spine_03=1)*(.45+.55*u)+K(spine_02=1)*(.55-.55*u)
        if n=='collar': u=.55*sm(1.44,1.54,z)[:,None];return K(spine_03=1)*(1-u)+K(neck_01=1)*u
        if n in('pauldronL','flange','finU','finL','finrim','capR'): return K(clavicle=.5,upperarm=.5)
        if n=='padR': return K(clavicle=.72,upperarm=.28)
        if n=='lame1': return K(clavicle=.18,upperarm=.82)
        if n in('lame2','plateR'): return K(upperarm=1)
        if n in('sleeve','armband1','armband2'):return near(P,['clavicle'+s,'upperarm'+s,'lowerarm'+s,'spine_03'])
        if n in('bracer','brstrap','vambrace'): return K(lowerarm=1)
        if n in('couter','fanO','fanI'): return K(lowerarm=.7,upperarm=.3)
        if n in('handplate','stud'): return K(hand=1)
        if n=='thumbplate': return K(thumb_01=1)
        if n=='glove': return near(P,['lowerarm'+s,'hand'+s,'thumb','index','middle','ring','pinky'])*1.
        if n.startswith('skirt') or n in('hang','hangtip'): u=sm(.985,.72,z)**.75*.92;return K(pelvis=1)*(1-u)[:,None]+K(thigh=1)*u[:,None]
        if n=='seat': return near(P,['pelvis','thigh','spine_01'])
        if n=='trousers': return near(P,['pelvis','thigh'+s,'calf'+s])
        if n in('kneestrap','kneecop','klame','fanK'): return K(thigh=.35,calf=.65)
        if n in('greave','bstrap','tongue','tab'): return K(calf=1)
        if n=='shaft': u=sm(.145,.095,z)[:,None];return K(calf=1)*(1-u)+K(foot=1)*u
        if n in('shoe','sole','heel','fore'): f=skel.FWD;t=G(P)@f-b.A['ball_l' if side>0 else 'ball_r']@(f if side>0 else f*[-1,1,1]) if side>0 else G(P)@(f*[-1,1,1])-b.A['ball_r']@(f*[-1,1,1]);u=sm(-.025,.03,t)[:,None];return K(foot=1)*(1-u)+K(ball=1)*u
        return torso(P)
    last=None;import items;n_out=len(out);hr=b.B[ix['hand_r'],:3,3];gr=np.array([b.B[ix['middle_01_r'],0,3],hr[1]-.040,b.B[ix['middle_01_r'],2,3]+.012]);b.grip=gr
    out=out+[('m_'+o[0]+('_'+o[3] if o[0]=='ring' else ''),)+tuple(o[1:]) for o in items.mace()]
    for i,(nm,V,F,mat,at) in enumerate(out):
        V=np.asarray(V,float);mace=i>=n_out;n0=re.sub(r'_R$','',nm);right=nm.endswith('_R')
        if n_out>i>seat: V=V.copy();V[:,1]-=np.where(V[:,0]>0,.036,-.028)*sm(.92,.45,V[:,2])       # the picture's stance: one foot ahead of the other
        side=1 if V[:,0].mean()>=0 else -1;K_CELL=.014 if mace else 0;cnt[nm]=cnt.get(nm,0)+1;own=n0
        if mace: own='mace'
        elif n0=='rivet': own=last or 'vest'
        elif n0 in('buckle','bucklepin'): own=last
        if '_g' in at:
            nv,nu,wrap,flip=[int(x) for x in at['_g']];P=V[:nv*nu].reshape(nv,nu,3);inner=V[nv*nu:].reshape(nv,nu,3);lu=np.linalg.norm(np.diff(P,axis=1),axis=-1).sum(1);lv=np.linalg.norm(np.diff(P,axis=0),axis=-1).sum(0);Lu,Lv=np.percentile(lu,85)*(nu/(nu-1) if wrap else 1),np.percentile(lv,85)
            su,sv=SMOOTH.get(mat,.002)/(Lu/nu),SMOOTH.get(mat,.002)/(Lv/nv);Q=oddsmooth(oddsmooth(P,sv,False,0),su,bool(wrap),1);N=gridn(Q,wrap);Th=np.median(np.linalg.norm(P-inner,axis=-1));ref=P-inner;sg=np.sign((N*ref).sum(-1).mean());N=N*sg
            c=max(CELL.get(mat,.008),K_CELL);r=np.unique(np.linspace(0,nv-1,int(np.clip(round(Lv/c)+1,3,60))).round().astype(int))
            if mace and wrap: turn=np.linalg.norm(np.diff(P[:,0],2,axis=0),axis=1);r=np.unique(np.r_[0,nv-1,[q+1 for q in range(1,len(turn)-1) if turn[q]>.0012 and turn[q]>=turn[max(q-6,0):q+7].max()]]).astype(int)
            k=np.unique(np.linspace(0,nu-(0 if wrap else 1),int(np.clip(round(Lu/c)+1,3,96)) if not (mace and wrap) else 9).round().astype(int));kk=k%nu
            key=n0
            for a,q in TWIN: key=re.sub(a,q,key)
            if key not in rects: rects[key]=dict(src=i,ext=(Lu,Lv),mat=mat)
            p,nn=Q[np.ix_(r,kk)],N[np.ix_(r,kk)];uv=np.stack(np.meshgrid(k/(nu-(0 if wrap else 1)),r/(nv-1)),-1);I=np.arange(len(r)*len(k)).reshape(len(r),len(k));f=tris(I,bool(flip))
            q=p.reshape(-1,3);t=q[f];fn=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])
            if (fn*nn.reshape(-1,3)[f].mean(1)).sum()<0: f=f[:,::-1]
            layers=[(q,nn.reshape(-1,3),f)]
            if not wrap and not mace and n0 not in('finU','finL','sternum'):       # the inside: it meets the outside in a sharp rim
                in_=np.minimum(np.minimum(I//len(k),len(r)-1-I//len(k)),np.minimum(I%len(k),len(k)-1-I%len(k)))>0;layers.append((q-nn.reshape(-1,3)*(Th*in_.ravel())[:,None],-nn.reshape(-1,3),f[:,::-1]))
            for a,(pp,no,ff) in enumerate(layers): parts.append(dict(name=nm+('|in' if a else ''),key=key,mat=mat,V=pp,N=no,F=ff,uv=uv.reshape(-1,2),W=weights(n0,pp,side)))
            last=n0
        elif n0=='glove':                                        # MakeHuman's own hand and its texture layout; the same mesh serves for the baking
            if right: continue
            import body as mh;MV,MF,MT,MFT,MG=mh.load_obj(MH+'3dobjs/base.obj');dn=np.array(d['body']['order'])[d['body']['dom']];ok=np.array([x.startswith(('wrist','metacarpal','lowerarm02','finger')) for x in dn])&(BV[:,0]>0);fi=[k for k,(f,q) in enumerate(zip(MF,MG)) if q=='body' and ok[f].all()];co={};PV,PU,FF,pi=[],[],[],[]
            for k in fi:
                r=[co.setdefault((v,t),len(co)) for v,t in zip(MF[k],MFT[k])];FF+=[(r[0],r[1],r[2]),(r[0],r[2],r[3])] if len(r)==4 else [tuple(r)]
            pi=np.array([v for v,_ in co]);PU=MT[[t for _,t in co]];FF=np.array(FF);fn=np.zeros((len(BV),3))
            for k in fi: q=BV[MF[k]];n_=np.cross(q[2]-q[0],q[-1]-q[1]);np.add.at(fn,MF[k],n_)
            fn/=np.linalg.norm(fn,axis=1,keepdims=True)+1e-12;P=BV[pi]+fn[pi]*.0022;comp=g.components(FF,np.arange(len(P)))
            for ci,cid in enumerate(np.unique(comp)):
                fa=FF[comp==cid];vi,inv=np.unique(fa,return_inverse=True);fa=inv.reshape(-1,3);p_,u_,nn=P[vi],PU[vi],fn[pi][vi];lo,hi=u_.min(0),u_.max(0);t3=np.linalg.norm(np.cross(p_[fa[:,1]]-p_[fa[:,0]],p_[fa[:,2]]-p_[fa[:,0]]),axis=1).sum();e1,e2=u_[fa[:,1]]-u_[fa[:,0]],u_[fa[:,2]]-u_[fa[:,0]];sc=np.sqrt(t3/np.abs(e1[:,0]*e2[:,1]-e1[:,1]*e2[:,0]).sum());key=f'glove{ci}'
                rects[key]=dict(src=None,ext=tuple((hi-lo)*sc),mat=mat,mesh=(p_,nn,fa,(u_-lo)/(hi-lo)))
                for sd in(1,-1): m_=np.array([sd,1,1]);parts.append(dict(name='glove'+('' if sd>0 else '_R'),key=key,mat=mat,V=p_*m_,N=nn*m_,F=fa if sd>0 else fa[:,::-1],uv=(u_-lo)/(hi-lo),W=weights('glove',p_*m_,sd)))
            last='glove'
        elif n0=='coatbase':
            u_,inv=np.unique(np.asarray(F),return_inverse=True);f=inv.reshape(-1,4);P=V[u_];f=np.r_[f[:,:3],f[:,[0,2,3]]];f=f[(f[:,0]!=f[:,1])&(f[:,1]!=f[:,2])&(f[:,0]!=f[:,2])];no=np.zeros_like(P);t=P[f];fn=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0]);[np.add.at(no,f[:,k],fn) for k in range(3)];no/=np.linalg.norm(no,axis=1,keepdims=True)+1e-12
            rects.setdefault('sw_wool',dict(src=i,ext=(.05,.05),mat=mat,sw=1));parts.append(dict(name=nm,key='sw_wool',mat=mat,V=P,N=no,F=f,uv=np.stack([.1+.8*(P[:,0]*1.9+.5),.1+.8*(P[:,2]-1.)*1.9],-1).clip(.02,.98),W=near(P)))
        else:
            if '_t' in at:
                nc,n,cl,cap=[int(x) for x in at['_t']]
                if n0=='finrim': continue
                C=V[:nc*n].reshape(nc,n,3);k=np.linspace(0,nc-(0 if cl else 1),{'buckle':8,'bucklepin':2}.get(n0,8)+1).round().astype(int);m=4;q=C[np.ix_(k%nc,(np.arange(m+1)*n//m)%n)];ce=C.mean(1)[k%nc][:,None];no=q-ce;no/=np.linalg.norm(no,axis=-1,keepdims=True)+1e-12;I=np.arange(len(k)*(m+1)).reshape(len(k),m+1);f=tris(I,False);uv=np.stack(np.meshgrid(np.linspace(0,1,m+1),np.linspace(0,1,len(k))),-1).reshape(-1,2);P=q.reshape(-1,3);no=no.reshape(-1,3)
            else:
                np_,nr,na=[int(x) for x in at['_d']];C=V.reshape(np_,nr,na,3);PP,NN,FF=[],[],[];m=5
                for a in range(np_):
                    base=C[a,0][(np.arange(m)*na//m)];top=C[a,-1].mean(0);ax=top-C[a,0].mean(0);ax/=np.linalg.norm(ax);mid=C[a,2][(np.arange(m)*na//m)] ;s_=len(PP)*(m+1);e=base-C[a,0].mean(0);e/=np.linalg.norm(e,axis=1,keepdims=True);PP.append(np.r_[base,top[None]]);NN.append(np.r_[e*.8+ax*.6,ax[None]]);FF.append(np.c_[np.arange(m),(np.arange(m)+1)%m,np.full(m,m)]+s_)
                P,no,f=np.concatenate(PP),np.concatenate(NN),np.concatenate(FF);uv=np.tile(np.r_[np.stack([.5+.45*np.cos(np.arange(m)*2*np.pi/m),.5+.45*np.sin(np.arange(m)*2*np.pi/m)],1),[[.5,.5]]],(np_,1))
            t=P[f];fn=np.cross(t[:,1]-t[:,0],t[:,2]-t[:,0])
            if (fn*no[f].mean(1)).sum()<0: f=f[:,::-1]
            key='sw_'+mat;rects.setdefault(key,dict(src=i,ext=(.03,.03),mat=mat,sw=1));w=weights(own,P,side)
            parts.append(dict(name=nm+('' if n0!='rivet' else ':'+own),key=key,mat=mat,V=P,N=no,F=f,uv=uv,W=w))
    # strap ends lie along the boot (the sculpt's stood off it like spikes), the back strap clear of the plate
    for sd in(1,-1):
        Q=np.concatenate([p['V'] for p in parts if p['name'].split('|')[0].replace('_R','')=='shaft' and '|in' not in p['name'] and p['V'][:,0].mean()*sd>0]);tr=cKDTree(Q)
        for p in parts:
            if p['name'].split('|')[0].replace('_R','')=='tongue' and p['V'][:,0].mean()*sd>0:
                q,k=tr.query(p['V'],k=6);c=Q[k].mean(1);e=p['V']-c;l=np.linalg.norm(e,axis=1,keepdims=True);far=.0095 if '|in' not in p['name'] else .0070;p['V']=c+e/np.maximum(l,1e-6)*np.minimum(l,far)
    for p in parts:
        if p['name'].split('|')[0] in('backstrap','shstrap','shstrap_R','sidestrap'): p['V']=p['V']+(p['N'] if '|in' not in p['name'] else -p['N'])*.004
    for p in parts:
        p['V'],p['N']=G(p['V']),G(p['N']);p['J'],p['W']=top4(p['W'])
        if p['name'].startswith('m_'):                           # the mace: made upright, laid through the closed right fist, its head forward
            T=np.array([[-1.,0,0],[0,0,1],[0,1,0]]);p['V']=(p['V']-[0,GRIP,0])@T.T+b.grip;p['N']=p['N']@T.T;p['R'],p['RN']=p['V'],p['N'];M=b.M[ix['hand_r']];p['V']=p['R']@M[:3,:3].T+M[:3,3];p['N']=p['RN']@M[:3,:3].T
        else: p['R'],p['RN']=skel.back(b,p['V'],p['N'],p['J'],p['W'])
    print(len(parts),'parts',sum(len(p['F']) for p in parts),'triangles before simplifying');return b,parts,rects
if __name__=='__main__':
    b,parts,rects=build();pickle.dump((b,parts,rects),open(W+'/low.pkl','wb'));print('rest pose',np.concatenate([p['R'] for p in parts]).min(0).round(3),np.concatenate([p['R'] for p in parts]).max(0).round(3));m={}
    for p in parts: q=p['name'].split('|')[0].split(':')[0].replace('_R','');m[q]=m.get(q,0)+len(p['F'])
    print(sorted(m.items(),key=lambda x:-x[1])[:60]);print({k:tuple(np.round(v['ext'],2)) for k,v in rects.items()})
