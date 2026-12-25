"""Her skeleton: the library's 65 joints with her own lengths, and for each joint how it stood in the sculpt (arms down, feet turned out).
The parts are carried back from the sculpt's pose with the exact inverse of the game's skinning, so whenever the game holds her arms as in the
pictures she looks as she did there."""
from lib import *
import body_template as bt,pickle
nz=lambda v:np.asarray(v,float)/np.linalg.norm(v)
def frame(d,h): d=nz(d);h=nz(np.asarray(h,float)-d*(d@h));return np.stack([d,h,np.cross(d,h)],1)
def aim(a,b):
    a,b=nz(a),nz(b);c=np.cross(a,b);s=np.linalg.norm(c);k=a@b
    if s<1e-9: return np.eye(3)
    c/=s;K=np.array([[0,-c[2],c[1]],[c[2],0,-c[0]],[-c[1],c[0],0]]);return np.eye(3)+s*K+(1-k)*K@K
S=np.diag([-1.,1,1])
FWD=nz([.24,0,1.])                                               # where her left foot and knee point in the sculpt
def make(body):
    j={n:G(np.asarray(v)) for n,v in body['j'].items()};jt={n:G(np.asarray(v)) for n,v in body['jt'].items()};b=bt.Body('Female');jn=b.jn;X=b.B[:,:3,3].copy();ix={n:i for i,n in enumerate(jn)};L=lambda n:X[ix[n]]
    A={'root':np.zeros(3),'pelvis':np.array([0,.902,.004]),'spine_01':np.array([0,1.022,.006]),'spine_02':np.array([0,1.140,.010]),'spine_03':np.array([0,1.268,.004]),'neck_01':np.array([0,1.474,-.016]),'Head':np.array([0,1.553,.006])};R={n:np.eye(3) for n in A}
    m=lambda n:j[n+'.L']
    A.update(clavicle_l=np.array([.028,1.405,.030]),upperarm_l=m('upperarm01'),lowerarm_l=m('lowerarm01'),hand_l=m('wrist'),thigh_l=m('upperleg01'),calf_l=m('lowerleg01'),foot_l=m('foot'));R['clavicle_l']=np.eye(3)
    for u,k in(('thumb',1),('index',2),('middle',3),('ring',4),('pinky',5)):
        for q in(1,2,3): A[f'{u}_0{q}_l']=m(f'finger{k}-{q}')
        A[f'{u}_04_leaf_l']=jt[f'finger{k}-3.L']
    foot=A['foot_l'];q=foot+FWD*.139;A['ball_l']=np.array([q[0],.030,q[2]]);A['ball_leaf_l']=A['ball_l']+FWD*.068
    U,Lo=A['lowerarm_l']-A['upperarm_l'],A['hand_l']-A['lowerarm_l'];h=np.cross(U,Lo);h0=np.array([0,-1.,0]);print('elbow bent in the sculpt, degrees',np.degrees(np.arccos(nz(U)@nz(Lo))).round(1))
    R['upperarm_l']=frame(U,h)@frame(L('lowerarm_l')-L('upperarm_l'),h0).T;R['lowerarm_l']=frame(Lo,h)@frame(L('hand_l')-L('lowerarm_l'),h0).T
    hf=lambda q:frame(q('middle_01_l')-q('hand_l'),q('index_01_l')-q('pinky_01_l'));R['hand_l']=hf(lambda n:A[n])@hf(L).T
    tw=R['lowerarm_l'].T@R['hand_l'];print('wrist against the forearm, degrees',np.degrees(np.arccos(np.clip((np.trace(tw)-1)/2,-1,1))).round(1))
    for u in('thumb','index','middle','ring','pinky'):
        P=[f'{u}_0{q}_l' for q in(1,2,3)]+[f'{u}_04_leaf_l'];r=R['hand_l']
        for a,c in zip(P[:-1],P[1:]): r=aim(r@(L(c)-L(a)),A[c]-A[a])@r;R[a]=r
        R[P[3]]=r
    zf=np.array([0,0,1.]);yaw=frame(FWD,[0,1,0])@frame(zf,[0,1,0]).T
    R['thigh_l']=frame(A['calf_l']-A['thigh_l'],FWD)@frame(L('calf_l')-L('thigh_l'),zf).T;R['calf_l']=frame(A['foot_l']-A['calf_l'],FWD)@frame(L('foot_l')-L('calf_l'),zf).T
    for n in('foot_l','ball_l','ball_leaf_l'): R[n]=yaw
    for n in list(A):
        if n.endswith('_l'): r=n[:-1]+'r';A[r]=S@A[n];R[r]=S@R[n]@S
    Y=np.zeros_like(X)
    for i,n in enumerate(jn): p=b.par[i];Y[i]=A[n] if p<0 else Y[p]+R[jn[p]].T@(A[n]-A[jn[p]])
    dy=0.;M=np.tile(np.eye(4),(len(jn),1,1))
    for i,n in enumerate(jn): M[i,:3,:3]=R[n];M[i,:3,3]=A[n]-R[n]@Y[i]
    leg=np.linalg.norm(A['calf_l']-A['thigh_l'])+np.linalg.norm(A['foot_l']-A['calf_l']);print('legs',leg.round(3),'library',(np.linalg.norm(L('calf_l')-L('thigh_l'))+np.linalg.norm(L('foot_l')-L('calf_l'))).round(3),'arm rest',Y[ix['hand_l']].round(3),'foot',Y[ix['foot_l']].round(3),'ball',Y[ix['ball_l']].round(3))
    floor=Y[ix['ball_l'],1]-A['ball_l'][1];Y[1:,1]-=floor;M[1:,:3,3]=np.stack([A[n]-R[n]@Y[i] for i,n in enumerate(jn)][1:])      # soles on the ground in the rest pose
    for i,k in enumerate(b.joints):
        b.B[i,:3,3]=Y[i];t,q,sc=b.rest[k]
        if b.par[i]>=0: b.rest[k]=((np.linalg.inv(b.B[b.par[i]])@b.B[i])[:3,3],q,sc)
    b.legr=Y[1,1]/X[1,1];b.IBM=np.linalg.inv(b.B);b.M=M;b.A=A;b.ix=ix;print('hips in the rest pose',Y[1].round(3));return b
def back(b,V,N,J,W_):
    """sculpt pose -> rest pose"""
    M=np.einsum('nk,nkij->nij',W_,b.M[J]);I=np.linalg.inv(M);P=np.einsum('nij,nj->ni',I[:,:3,:3],V)+I[:,:3,3];n=np.einsum('nji,nj->ni',M[:,:3,:3],N);return P,n/np.maximum(np.linalg.norm(n,axis=1,keepdims=True),1e-9)
MAP={'root':'pelvis','spine05':'pelvis','spine04':'spine_01','spine03':'spine_01','spine02':'spine_02','spine01':'spine_03','breast':'spine_03','neck01':'neck_01','neck02':'neck_01','neck03':'neck_01','clavicle':'clavicle','shoulder01':'clavicle','upperarm':'upperarm','lowerarm':'lowerarm','wrist':'hand','metacarpal':'hand','pelvis':'pelvis','upperleg':'thigh','lowerleg':'calf','foot':'foot','toe':'ball'}
def body_weights(body,b):
    """MakeHuman's own skin weights, on the library's bones"""
    import json;WJ=json.load(open(MH+'rigs/default_weights.mhw'))['weights'];w=np.zeros((len(body['V']),len(b.jn)))
    for n,l in WJ.items():
        if not l: continue
        q,sd=(n[:-2],'_'+n[-1].lower()) if n[-2:] in('.L','.R') else (n,'')
        if q.startswith('finger'): u,k=q[6:].split('-');t={'1':'thumb','2':'index','3':'middle','4':'ring','5':'pinky'}[u]+f'_0{k}'
        else: t=next((MAP[k] for k in sorted(MAP,key=len,reverse=True) if q.startswith(k)),'Head')
        i=b.ix.get(t+sd,b.ix.get(t));a=np.array(l);w[a[:,0].astype(int),i]+=a[:,1]
    return w/np.maximum(w.sum(1,keepdims=True),1e-9)
if __name__=='__main__':
    d=pickle.load(open(W+'/geo2.pkl','rb'));b=make(d['body']);w=body_weights(d['body'],b);print(w.sum(1).min())
