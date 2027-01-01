"""Ashmira's fuller figure and bare hands (owner, 2027-01-01: "update model to 38DD as well, lose the gloves"), on her finished models and sheets.
  python figure.py SRC.glb[.gz] OUT.glb [--battle]     shape only; run hair_long.py on OUT next (her front locks lie on her chest), build_ashmira_hair.sh does both
  python figure.py --paint PREFIX MODEL.glb[.gz]       PREFIX_albedo.jpg, _normal.jpg, _mat.png, _ao.jpg in place: gloves to skin, dark nails
Bust: one smooth push through space, so skin, bodice, chain and cloak move together and nothing cuts through. Her full bust measures about 109 cm (43 in, a 38 band with a DD cup); the ribs
and the waist stay as they were. Her glutes (owner, 2027-01-01: "above average glutes") are a second push of the same kind, backwards. Refuses a model that already has it. Needs numpy, scipy, pillow."""
import sys,gzip,json,struct,numpy as np
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((np.asarray(x,float)-a)/(b-a),0,1))
AMP,CX,CY=.066,.074,1.386
GAMP,GX,GY=.039,.078,.980     # her glutes: how far back, and where
ARMS=[(0,.70,.0930,.945),(.0925,.70,.1835,.945)];HANDS=[(.445,.868,.5625,.995),(.5565,.868,.665,.995),(.655,.868,.745,.978),(.9285,.451,1,.5585)]

def push(P):
    """displacement of points P"""
    x,y,z=P.T;d=np.zeros_like(P);k=sm(-.03,.055,z)*sm(.215,.165,np.abs(x))
    for s in(1,-1):
        u=(x*s-CX);r=np.sqrt((u/np.where(u>0,.088,.082))**2+((y-CY)/np.where(y>CY,.120,.084))**2);w=np.clip(1-r**2.8,0,1)**(.80+.60*sm(CY-.05,CY+.06,y))*AMP     # a round top: at r*r she came to a point, seen from the side without her cloak
        d+=(w*k)[:,None]*np.array([s*.10,-.08,1.])
    k=sm(-.015,-.085,z)*sm(.26,.20,np.abs(x))
    for s in(1,-1):
        u=(x*s-GX);r=np.sqrt((u/np.where(u>0,.118,.090))**2+((y-GY)/np.where(y>GY,.155,.130))**2);w=np.clip(1-r**2.4,0,1)**1.35*GAMP
        d+=(w*k)[:,None]*np.array([s*.16,.06,-1.])
    return d

def read(SRC):
    CT={5126:'<f4',5125:'<u4',5123:'<u2',5122:'<i2',5121:'u1',5120:'i1'};NC=dict(SCALAR=1,VEC2=2,VEC3=3,VEC4=4,MAT4=16)
    d=(gzip.open if SRC.endswith('gz') else open)(SRC,'rb').read();n=struct.unpack('<I',d[12:16])[0];js=json.loads(d[20:20+n]);raw=np.frombuffer(d,'u1',offset=28+n)
    def rd(i):
        a=js['accessors'][i];v=js['bufferViews'][a['bufferView']];t=np.dtype(CT[a['componentType']]);w=t.itemsize*NC[a['type']];s=v.get('byteStride') or w;o=v.get('byteOffset',0)+a.get('byteOffset',0)
        r=raw[(o+np.arange(a['count'])[:,None]*s+np.arange(w))].copy().view(t).reshape(a['count'],-1);return np.maximum(r.astype('f8')/np.iinfo(t).max,-1) if a.get('normalized') else r
    return js,raw,rd

def model(SRC,OUT,battle):
    from scipy.spatial import ConvexHull
    js,raw,rd=read(SRC);ex=js['meshes'][0].setdefault('extras',{});
    if ex.get('sbFigure'):print('already has the fuller figure, left as it is');raise SystemExit(3)
    ex['sbFigure']=1;pr=js['meshes'][0]['primitives'][0];A=pr['attributes'];V,N,U,J,W=[rd(A[k]).astype(float) for k in('POSITION','NORMAL','TEXCOORD_0','JOINTS_0','WEIGHTS_0')];F=rd(pr['indices']).reshape(-1,3).astype(int);J=J.astype(int)
    jn=[js['nodes'][k]['name'] for k in js['skins'][0]['joints']];box=lambda R:np.isin(np.arange(len(V)),np.unique(F[np.any([((U[F]>=r[:2])&(U[F]<=r[2:])).all((1,2)) for r in R],0)]))
    off=np.array([x.startswith(('hand','lowerarm','index','middle','ring','pinky','thumb','acc_','Head')) for x in jn]);k=1-np.clip((W*off[J]).sum(1),0,1)
    torso=(U[:,0]<.245)&(U[:,1]<.708)
    def girth(V):
        g=[(ConvexHull(V[m][:,[0,2]]).area*100,y) for y in np.arange(1.33,1.46,.01) for m in[torso&(np.abs(V[:,1]-y)<(.012 if battle else .006))&(np.abs(V[:,0])<.2)] if m.sum()>5];return max(g)
    def hips(V):
        t=(np.abs(V[:,0])<.24);return max((ConvexHull(V[m][:,[0,2]]).area*100,y) for y in np.arange(.90,1.06,.01) for m in[t&(np.abs(V[:,1]-y)<(.012 if battle else .006))&(V[:,2]>-.25)] if m.sum()>5)
    print('hips before, cm',np.round(hips(V),2))
    print('full bust before, cm',np.round(girth(V),2))
    # bare arms: the folds of the gloves go (the surface is relaxed and keeps its volume), and so does their thickness
    arm,hand=box(ARMS),box(HANDS);ax=np.abs(V[:,0]);uq,inv=np.unique(V.round(5),axis=0,return_inverse=True);inv=inv.ravel();P=uq.copy();g=np.zeros(len(uq));np.maximum.at(g,inv,np.maximum((0 if battle else 1)*arm*sm(.165,.20,ax),(arm|hand)*sm(.600,.625,ax)*sm(.690,.665,ax)))
    E=np.r_[F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]];E=inv[E];E=E[(E[:,0]!=E[:,1])&(g[E]>0).any(1)];E=np.r_[E,E[:,::-1]];deg=np.bincount(E[:,0],minlength=len(P)).clip(1)[:,None]
    for it in range(12 if battle else 40):
        L=np.zeros_like(P);np.add.at(L,E[:,0],P[E[:,1]]);P+=(L/deg-P)*(g*(.5 if it%2==0 else -.52))[:,None]*(np.bincount(E[:,0],minlength=len(P))>0)[:,None]
    X=P[inv];X-=N*(.0013*np.maximum(arm*sm(.165,.20,ax),hand*.75)+(.0045 if battle else .0015)*arm*sm(.19,.23,ax)*sm(.48,.43,ax))[:,None]
    # the figure, with the normals carried along by the same push
    D=push(X)*k[:,None];h=1e-4;Jm=np.stack([(push(X+e)-push(X-e))/(2*h) for e in np.eye(3)*h],-1)*k[:,None,None]+np.eye(3);N2=np.einsum('vba,vb->va',np.linalg.inv(Jm),N);X+=D
    print('hips after, cm',np.round(hips(X),2))
    fn=np.cross(X[F[:,1]]-X[F[:,0]],X[F[:,2]]-X[F[:,0]]);vn=np.zeros_like(P)
    for c in range(3):np.add.at(vn,inv[F[:,c]],fn)
    vn=vn[inv];vn/=np.linalg.norm(vn,axis=1,keepdims=True)+1e-12;a=(0 if battle else 1)*(arm*sm(.165,.20,ax))[:,None];a=np.maximum(a,g[inv][:,None]);N2/=np.linalg.norm(N2,axis=1,keepdims=True)+1e-12;N2=N2*(1-a)+vn*a;N2/=np.linalg.norm(N2,axis=1,keepdims=True)+1e-12
    print('full bust after, cm',np.round(girth(X),2),'moved up to',np.round(np.linalg.norm(D,axis=1).max(),3))
    # her two right hands hang on swap bones and turned in one piece, which opened a gap at the wrist (the glove's cuff hid it): near the arm they now follow it, like her left hand
    names=np.array(jn);last=arm&(V[:,0]<0)&(ax>.605);ia=np.where(last)[0]
    for b in('acc_form1','acc_form2'):
        bi=jn.index(b);own=((J==bi)*W).sum(1);f=np.where(hand&(own>.99)&(V[:,0]<-.60)&(ax<.700))[0];hw=sm(.625,.700,ax[f])
        for v,w_ in zip(f,hw):
            n=ia[np.argmin(((V[ia]-V[v])[:,1:]**2).sum(1))];q={}
            for j,c in zip(J[n],W[n]):
                if c>0 and not names[j].startswith(('hand','acc_')):q[j]=q.get(j,0)+c
            q=sorted(q.items(),key=lambda t:-t[1])[:3];t=sum(c for _,c in q);J[v]=0;W[v]=0
            for i,(j,c) in enumerate(q):J[v,i]=j;W[v,i]=(1-w_)*c/t
            J[v,3]=bi;W[v,3]=w_
        print(b,len(f),'points at the wrist follow the arm; bone at',np.round(np.linalg.inv(rd(js['skins'][0]['inverseBindMatrices'])[bi].reshape(4,4).T)[:3,3],3))
    bn=bytearray(raw.tobytes())
    for key,a in(('POSITION',X),('NORMAL',N2),('JOINTS_0',J),('WEIGHTS_0',W)):
        while len(bn)%4:bn.append(0)
        b=a.astype('<u2' if key=='JOINTS_0' else '<f4');js['bufferViews'].append(dict(buffer=0,byteOffset=len(bn),byteLength=b.nbytes,target=34962));bn+=b.tobytes();q=dict(bufferView=len(js['bufferViews'])-1,componentType=5123 if key=='JOINTS_0' else 5126,count=len(b),type='VEC%d'%b.shape[1])
        if key=='POSITION':q.update(min=b.min(0).tolist(),max=b.max(0).tolist())
        js['accessors'].append(q);A[key]=len(js['accessors'])-1
    js['buffers']=[dict(byteLength=len(bn))];s=json.dumps(js).encode();s+=b' '*(-len(s)%4);bn+=b'\0'*(-len(bn)%4)
    (gzip.open if OUT.endswith('gz') else open)(OUT,'wb').write(struct.pack('<4sII',b'glTF',2,28+len(s)+len(bn))+struct.pack('<I4s',len(s),b'JSON')+s+struct.pack('<I4s',len(bn),b'BIN\0')+bn)

# backs of the hands on the sheet (left, right): fingertip and a point further down the finger, in 1/700 of the HANDS box
TIPS=[[((136,590),(205,440)),((322,666),(325,455)),((546,562),(440,420)),((672,276),(500,262)),((46,348),(110,235))],[((178,646),(215,460)),((386,663),(365,450)),((592,497),(450,370)),((661,186),(490,212)),((44,430),(100,310))]]
VIEW=[(.445,.865,.56,.995),(.555,.865,.665,.995)]
def paint(pre,glb):
    from PIL import Image,ImageDraw
    from scipy.ndimage import gaussian_filter,binary_dilation,distance_transform_edt
    def op(s):return np.asarray(Image.open(pre+s).convert('RGB')).astype('f4')
    def rects(a,R):
        H,W=a.shape[:2]
        for r in R:yield slice(int(r[1]*H),int(np.ceil(r[3]*H))),slice(int(r[0]*W),int(np.ceil(r[2]*W)))
    al=op('_albedo.jpg');H,W=al.shape[:2];K=W/3072;rng=np.random.default_rng(5)
    def nz(s):n=gaussian_filter(rng.standard_normal((H,W)),s*K);return n/n.std()
    bg=al[int(.62*H):int(.66*H),int(.94*W):int(.98*W)].mean((0,1));red=lambda a:(a[...,0]>1.45*a[...,2])&(a[...,0]>95)&(a[...,2]>.8*a[...,1])
    js,raw,rd=read(glb);pr=js['meshes'][0]['primitives'][0];U=rd(pr['attributes']['TEXCOORD_0']).astype(float);F=rd(pr['indices']).reshape(-1,3).astype(int);UT=U[F];mine=np.any([((UT>=q[:2])&(UT<=q[2:])).all((1,2)) for q in ARMS+HANDS],0)
    def cover(fs,shape):
        i=Image.new('L',(shape[1],shape[0]));dr=ImageDraw.Draw(i)
        for t in fs*[shape[1],shape[0]]:dr.polygon([tuple(x) for x in t],fill=255)
        return np.asarray(i)>0
    sl=list(rects(al,ARMS))[1];src=al[sl];m=red(src);skin=src[m].mean(0);print('skin',skin.round())
    tone=1+.035*nz(26)+.022*nz(7)+.030*nz(1.1);full=np.zeros((H,W),bool)
    # which texels were glove: not skin, not the sheet's empty ground
    for r,(sy,sx) in zip(ARMS+HANDS,rects(al,ARMS+HANDS)):
        a=al[sy,sx];blue=(a[...,2]>a[...,0]*1.02);f=gaussian_filter(blue.astype('f4'),2.2*K)>.35;full[sy,sx]|=f
    own=cover(UT[mine],(H,W));free=binary_dilation(own,iterations=max(3,int(round(9*K))))&~binary_dilation(cover(UT[~mine],(H,W)),iterations=1);full&=own;full=binary_dilation(full,iterations=max(2,int(round(12*K))))&(own|free);seed=full   # over the dark hem line beside the skin, and out past the seams
    w=np.maximum(np.clip(gaussian_filter(full.astype('f4'),16*K)*2,0,1)*own,full)[...,None];new=skin*tone[...,None]
    hd=np.zeros((H,W),'f4')
    for sy,sx in rects(al,HANDS):hd[sy,sx]=1
    hd=gaussian_filter(hd,6*K)[...,None];new=new*(1-hd*np.array([.02,.06,.05]))                                   # hands a touch redder than the arms
    yy,xx=np.mgrid[:H,:W].astype('f4');nail=np.zeros((H,W),'f4');rough=np.zeros((H,W),'f4')
    for v,T in zip(VIEW,TIPS):
        for i,(t,b) in enumerate(T):
            q=lambda p:np.array([(v[0]+p[0]/700*(v[2]-v[0]))*W,(v[1]+p[1]/700*(v[3]-v[1]))*H]);t,b=q(t),q(b);ax=(b-t)/np.linalg.norm(b-t);s=(xx-t[0])*ax[0]+(yy-t[1])*ax[1];c=-(xx-t[0])*ax[1]+(yy-t[1])*ax[0]
            hw,hl=(13.5*K,16*K) if i!=3 else (11*K,13*K);z=((np.abs(c)/hw)**2.6+(np.abs(s-hl-3.5*K)/hl)**2.6);e=.16 if K>.8 else .3
            n=sm(1+e,1-e,z);new*=(1-.22*np.exp(-((z-1.16)/.16)**2))[...,None];new=new*(1-n[...,None])+np.array([44,18,34])*(1+.55*np.exp(-((c/hw+.25)/.28)**2))[...,None]*n[...,None];nail=np.maximum(nail,n)
            for at in(54,58,100 if i!=4 else 58):new*=(1-.075*np.exp(-((s-at*K)/(2.1*K))**2)*np.exp(-(c/(15*K))**2))[...,None]      # the creases over the joints
    al=al*(1-w)+new*w;Image.fromarray(np.clip(al,0,255).round().astype('u1')).save(pre+'_albedo.jpg',quality=94 if K>.8 else 88,subsampling=0,comment=b'sb-tex-v1')
    def fit(m,shape):return np.asarray(Image.fromarray((np.clip(m,0,1)*255).astype('u1')).resize(shape[1::-1],Image.BILINEAR)).astype('f4')/255
    no=op('_normal.jpg');wn=fit(w[...,0],no.shape)[...,None];hn=fit(hd[...,0],no.shape)[...,None];k2=no.shape[1]/3072
    flat=np.array([128,128,255.]);soft=np.stack([gaussian_filter(no[...,c],3*k2) for c in range(3)],-1);tend=np.zeros(no.shape[:2],'f4')
    for v in VIEW:                                                                                                                                       # the tendons stay, softer; the folds at the wrist go
        y0=int((v[1]+.27*(v[3]-v[1]))*no.shape[0]);y1=int((v[1]+.66*(v[3]-v[1]))*no.shape[0]);tend[y0:y1,int(v[0]*no.shape[1]):int(v[2]*no.shape[1])]=1
    tend=gaussian_filter(tend,8*k2)[...,None];pore=np.stack([gaussian_filter(rng.standard_normal(no.shape[:2]),1.1*k2+.3) for _ in(0,1)]+[np.zeros(no.shape[:2])],-1);pore*=3.2/pore[...,0].std()
    bare=flat+pore+(soft-flat)*.38*tend*hn;no=no*(1-wn)+bare*wn;Image.fromarray(np.clip(no,0,255).round().astype('u1')).save(pre+'_normal.jpg',**(dict(quality=94,subsampling=0) if K>.8 else dict(quality=88,optimize=True,progressive=True,comment=b'sb-tex-v1')))   # the battle sheet: as compress-textures.py writes it
    im=Image.open(pre+'_mat.png');ma=np.asarray(im).astype('f4');wm=fit(w[...,0],ma.shape);sy,sx=list(rects(ma,ARMS))[1];sk=ma[sy,sx][fit(red(op('_albedo.jpg')).astype('f4'),ma.shape)[sy,sx]*(1-wm[sy,sx])>.95];nm=fit(nail,ma.shape)
    for c in range(3):
        mean=sk[:,c].mean();ma[...,c]=ma[...,c]*(1-wm)+(mean*(1-nm)+(mean if c!=1 else 185)*nm)*wm
    print('mat of skin',sk.mean(0).round(1));Image.fromarray(np.clip(ma,0,255).round().astype('u1'),im.mode).save(pre+'_mat.png')
    ao=Image.open(pre+'_ao.jpg');a=np.asarray(ao).astype('f4');a=a if a.ndim==3 else a[...,None];mk=np.zeros(a.shape[:2],'f4');kk=a.shape[1]/1024
    for sy,sx in rects(a,ARMS):
        p=cover(UT[mine],a.shape)[sy,sx];b=a[sy,sx];n=gaussian_filter(p.astype('f4'),11*kk)+1e-4;s_=np.stack([gaussian_filter(b[...,c]*p,11*kk)/n for c in range(b.shape[-1])],-1);b=b*(~p[...,None])+np.maximum(s_,118)*p[...,None];a[sy,sx]=b
    Image.fromarray(np.clip(a,0,255).round().astype('u1').squeeze()).save(pre+'_ao.jpg',quality=92);print('painted',pre)

if __name__=='__main__':
    if sys.argv[1]=='--paint':paint(sys.argv[2],sys.argv[3])
    else:model(sys.argv[1],sys.argv[2],'--battle' in sys.argv)
