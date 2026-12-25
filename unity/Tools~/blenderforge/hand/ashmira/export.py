"""model.pkl -> SB_Hero_ashmira_HD.glb on the library skeleton, with her cape's 5x5 chain and the two swap props"""
import base,pickle,json,struct,sys,numpy as np
from scipy.spatial.transform import Rotation as Ro
b=pickle.load(open('body.pkl','rb'));P=pickle.load(open(sys.argv[2] if len(sys.argv)>2 else 'model.pkl','rb'))['parts'];jn=b['jn'];nj=len(jn);B=b['B'];OUT=sys.argv[1] if len(sys.argv)>1 else 'SB_Hero_ashmira_HD.glb'
joints=b['joints'];idx={k:n for n,k in enumerate(joints)};nodes=[]
for k in joints:
    t,q,_=b['rest'][k];d=dict(name=b['names'][k],translation=[float(x) for x in t],rotation=[float(x) for x in q]);c=[idx[x] for x in b['kids'][k] if x in idx]
    if c:d['children']=c
    nodes.append(d)
assert [n['name'] for n in nodes]==jn
def child(p,d):nodes.append(d);nodes[p].setdefault('children',[]).append(len(nodes)-1);return len(nodes)-1
import hands;P=hands.apply(P,b)
cape=next(p for p in P if p['name']=='cape');n,m=cape['grid'];G=cape['V'][:n*m].reshape(n,m,3);s3=jn.index('spine_03');extra=[None]*25;IB=[None]*25
co=np.linspace(.06,.94,5);Lr=np.linspace(0,1,5)
from scipy.ndimage import map_coordinates
at=lambda u,v:np.stack([map_coordinates(G[...,c],[[v*(n-1)],[u*(m-1)]],order=1)[0] for c in range(3)])
swap=G[0,0,0]>G[0,-1,0]
for c in range(5):
    pts=[at(co[c],v) for v in Lr]
    for k_ in range(1,5):                                      # the chains hang just behind the cloth where it lies on her: clear of the hip, thigh and calf colliders at rest
        for t_ in range(60):
            q=pts[k_];sd=lambda a,b_,r:np.linalg.norm(q-(a+np.clip((q-a)@(b_-a)/max((b_-a)@(b_-a),1e-9),0,1)*(b_-a)))-r-.025
            J_=lambda n_:B[jn.index(n_)][:3,3]
            if min([sd(J_('pelvis'),J_('pelvis'),.12),sd(J_('pelvis'),J_('spine_01'),.138)]+[sd(J_('thigh'+e),J_('calf'+e),.105) for e in('_l','_r')]+[sd(J_('calf'+e),J_('foot'+e),.13) for e in('_l','_r')])>.003:break
            pts[k_]=q-np.array([0,0,.002])
        print('chain',c,k_,'behind the cloth mm',t_*2)
    par=s3;Wp=B[s3]
    for j in range(5):
        y=(pts[j+1]-pts[j]) if j<4 else (pts[4]-pts[3]);y=y/np.linalg.norm(y);x=np.array([1.,0,0]);x-=y*(x@y);x/=np.linalg.norm(x);W=np.eye(4);W[:3,:3]=np.stack([x,y,np.cross(x,y)],1);W[:3,3]=pts[j]
        L=np.linalg.inv(Wp)@W;q=Ro.from_matrix(L[:3,:3]).as_quat();par=child(par,dict(name=f'sb_{20+c}_{j}',translation=L[:3,3].tolist(),rotation=q.tolist()));extra[c*5+j]=par;IB[c*5+j]=np.linalg.inv(W);Wp=W
hr=jn.index('hand_r');a1=child(hr,dict(name='acc_form1'));a2=child(hr,dict(name='acc_form2'));fit=child(jn.index('root'),dict(name='rest_fit',translation=[0.,0,0]))

# her hair hangs on six chains of three from the head (sb_40..45): above the ears it stays with the skull
HR=np.concatenate([p['V'] for p in P if p['name']=='hair']);hy=B[jn.index('Head')][1,3];cz=-.012;HAZ=[62,112,160,-62,-112,-160];hY=[hy+.050,hy-.005,hy-.062];HB=[];HI=[]
haz=np.degrees(np.arctan2(HR[:,0],HR[:,2]-cz))
for c,az in enumerate(HAZ):
    d_=np.abs((haz-az+180)%360-180);par=jn.index('Head');Wp=B[par]
    for j in range(3):
        k=(d_<24)&(np.abs(HR[:,1]-hY[j])<.02);q=np.median(HR[k],0);q[1]=hY[j];pts=q
        if j==0:last=None
        W=np.eye(4);y=np.array([0,-1.,0]);x=np.array([np.cos(np.radians(az)),0,-np.sin(np.radians(az))]);W[:3,:3]=np.stack([x,y,np.cross(x,y)],1);W[:3,3]=q
        L=np.linalg.inv(Wp)@W;par=child(par,dict(name=f'sb_{40+c}_{j}',translation=L[:3,3].tolist(),rotation=Ro.from_matrix(L[:3,:3]).as_quat().tolist()));HB.append(par);HI.append(np.linalg.inv(W));Wp=W
def hairw(V,X):
    # weight: nothing above the first joint, all on the chains from the second down, blended between neighbours round the head
    a=np.degrees(np.arctan2(V[:,0],V[:,2]-cz));t=np.clip((hY[0]+.030-V[:,1])/(.045),0,1);t=t*t*(3-2*t);t*=np.clip((np.abs(a)-24)/16,0,1)
    D_=np.abs((a[:,None]-np.array(HAZ)[None]+180)%360-180);w=np.clip(1-D_/54,0,None)**1.5;w/=w.sum(1,keepdims=True)+1e-9;lv=np.clip((hY[0]-V[:,1])/(hY[0]-hY[1]),0,1)
    lv=lv*lv*(3-2*lv);X[:,jn.index('Head')]=1-t;base_=nj+28
    for c in range(6):X[:,base_+c*3]+=t*w[:,c]*(1-lv);X[:,base_+c*3+1]+=t*w[:,c]*lv
jl=list(range(nj))+extra+[a1,a2,fit]+HB;IBM=np.concatenate([b['IBM'],np.array(IB),b['IBM'][hr][None],b['IBM'][hr][None],np.linalg.inv(B[jn.index('root')])[None],np.array(HI)])
Vs,Ns,Us,Ws,Fs=[],[],[],[],[];Cs=[];Bl=[];Sm=[];Jw=[];o=0
import morph;TB=.009 if 'BT' in OUT else .004;DARKP=('hair','mantle','cape','boot','heel','piping','lash','brow')
for p in P:
    W=np.asarray(p['W'],float);N_=len(p['V']);X=np.zeros((N_,nj+28+18))
    if p['name']=='cape':
        r=(W.astype(int)//m)/(n-1);u=(W.astype(int)%m)/(m-1);cf=np.clip((u-.06)/.88*4,0,4);c0=np.minimum(cf.astype(int),3);f=cf-c0;f=f*f*(3-2*f)
        vf=np.clip(r*4-.5,0,3);j0=np.minimum(vf.astype(int),2);g=vf-j0;i=np.arange(N_)
        for c,wc in((c0,1-f),(c0+1,f)):
            for j,wj in((j0,1-g),(j0+1,g)):X[i,nj+c*5+j]+=wc*wj
        t=np.clip(1-r/.05,0,1)[:,None];X=X*(1-t);X[:,s3]+=t[:,0]
    elif p['name']=='hair':hairw(p['V'],X)
    else:X[:,:W.shape[1]]=W
    if p['name'] in('teeth_up','teeth_low','tongue'):p=dict(p,V=p['V']-[0,0,TB])      # behind shut lips the teeth stay well back; JawOpen brings them forward
    c_=np.full((N_,4),255);p['name'] in DARKP and c_.__setitem__((slice(None),1),0)
    if p['name']=='body':c_[p['suit'],1]=0
    Cs.append(c_);Bl.append(morph.blink(p));Sm.append(morph.smile(p));Jw.append(morph.jaw(p)+([0,0,TB] if p['name'] in('teeth_up','teeth_low','tongue') else 0));Vs.append(p['V']);Ns.append(p['N']);Us.append(p['UV']);Ws.append(X);Fs.append(p['F']+o);o+=N_
V,N,U,W,F=map(np.concatenate,(Vs,Ns,Us,Ws,Fs));CO=np.concatenate(Cs);BL=np.concatenate(Bl);SM=np.concatenate(Sm);JW=np.concatenate(Jw);used=np.zeros(len(V),bool);used[F]=1;re=np.cumsum(used)-1;V,N,U,W,F=V[used],N[used],U[used],W[used],re[F];CO,BL,SM,JW=CO[used],BL[used],SM[used],JW[used];print('blink moves',(np.abs(BL)>1e-5).any(1).sum())
PT=np.repeat(np.arange(len(P)),[len(p['F']) for p in P]);a=V[F];kf=np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1)>1e-12;PT=PT[kf];F=F[np.linalg.norm(np.cross(a[:,1]-a[:,0],a[:,2]-a[:,0]),axis=1)>1e-12]
print('joints',len(jl));J=np.argsort(-W,axis=1)[:,:4];w=np.take_along_axis(W,J,1);w/=w.sum(1,keepdims=True);J=np.where(w>0,J,0)
lm=b['lm'];yl=lm['lipline'][1];lip=(np.abs(V[:,0])<abs(lm['mouth_l'][0])*1.02)&(np.abs(V[:,1]-yl)<.0045)&(V[:,2]>.070)&(np.abs(N[:,1])>.45*np.linalg.norm(N,axis=1));N=N.copy();N[lip]=N[lip]*.15+[0,0,1.];print('lip edge normals',lip.sum())      # the shut lips' inner edges caught the edge light as a white line
ln=np.linalg.norm(N,axis=1);bad=~(ln>.1);N[bad]=[0,0,1];N/=np.linalg.norm(N,axis=1,keepdims=True);print('verts',len(V),'tris',len(F),'bad normals',bad.sum(),'height',np.ptp(V[:,1]))
assert np.isfinite(V).all() and np.isfinite(N).all() and np.isfinite(w).all()
if len(sys.argv)>3:
    import subprocess,os
    keep=[i for i,p in enumerate(P) if p['name'] in('mantle','cape')];k=np.isin(PT,keep);Vl=np.zeros(len(V),'u1');Vl[F[k]]=1
    F[~k].astype('<u4').tofile('bt/i.bin');np.c_[V,N].astype('<f4').tofile('bt/v.bin');print(subprocess.run(['node',base.R+'/../models/simplify-parts.mjs',str(int(sys.argv[3])-int(k.sum()))],capture_output=True,text=True))
    F=np.r_[F[k],np.fromfile('bt/o.bin','<u4').reshape(-1,3).astype(int)];used=np.zeros(len(V),bool);used[F]=1;re=np.cumsum(used)-1;V,N,U,w,J,CO,BL,SM,JW=[q[used] for q in(V,N,U,w,J,CO,BL,SM,JW)];F=re[F];print('battle',len(V),len(F))
bn=bytearray();vw=[];ac=[]
def acc(A,ty,ct,tg=None):
    while len(bn)%4:bn.append(0)
    A=np.ascontiguousarray(A.astype({5126:'<f4',5125:'<u4',5121:'u1'}[ct]));vw.append(dict(buffer=0,byteOffset=len(bn),byteLength=A.nbytes,**({'target':tg} if tg else {})));bn.extend(A.tobytes());d=dict(bufferView=len(vw)-1,componentType=ct,count=len(A),type=ty)
    if ty=='VEC3':d['min'],d['max']=A.min(0).tolist(),A.max(0).tolist()
    ac.append(d);return len(ac)-1
at_=dict(POSITION=acc(V,'VEC3',5126,34962),NORMAL=acc(N,'VEC3',5126,34962),TEXCOORD_0=acc(U,'VEC2',5126,34962),JOINTS_0=acc(J,'VEC4',5121,34962),WEIGHTS_0=acc(w,'VEC4',5126,34962))
at_['COLOR_0']=acc(CO,'VEC4',5121,34962);ac[-1]['normalized']=True
mesh=dict(extras=dict(targetNames=['Blink','JawOpen','Smile','Frown']),weights=[0,0,0,0],name='SB_Hero_ashmira',primitives=[dict(attributes=at_,indices=acc(F.reshape(-1,1),'SCALAR',5125,34963),mode=4,material=0,targets=[dict(POSITION=acc(T,'VEC3',5126)) for T in(BL,JW,SM,-SM*.7)])])
nodes.append(dict(name='SB_Hero_ashmira',mesh=0,skin=0));root=jn.index('root');nodes.append(dict(name='Armature',children=[root,len(nodes)-1]))
j=dict(asset=dict(version='2.0',generator='ash/export.py'),scene=0,scenes=[dict(name='Scene',nodes=[len(nodes)-1])],nodes=nodes,meshes=[mesh],materials=[dict(name='SB_Hero_ashmira',pbrMetallicRoughness=dict(metallicFactor=0,roughnessFactor=.6))],skins=[dict(joints=jl,skeleton=root,inverseBindMatrices=acc(IBM.transpose(0,2,1).reshape(-1,16),'MAT4',5126))],accessors=ac,bufferViews=vw,buffers=[dict(byteLength=len(bn))])
s=json.dumps(j).encode();s+=b' '*(-len(s)%4);bn+=b'\0'*(-len(bn)%4);open(OUT,'wb').write(struct.pack('<4sII',b'glTF',2,28+len(s)+len(bn))+struct.pack('<I4s',len(s),b'JSON')+s+struct.pack('<I4s',len(bn),b'BIN\0')+bn)
