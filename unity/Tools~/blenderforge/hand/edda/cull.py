"""Throws away what no camera ever sees, then lightens the rest. Looks at her in the sculpt's pose, at rest and in the moves of the library, from all
round, and keeps the triangles that show (with their neighbours). python cull.py ARMOUR_TRIANGLES -> shell.pkl"""
from lib import *
import pickle
from concurrent.futures import ThreadPoolExecutor
MOVES='Sword_Idle Idle_Loop Walk_Loop Jog_Fwd_Loop Sword_Attack Spell_Simple_Shoot Spell_Simple_Idle_Loop Hit_Chest Hit_Head Hit_Kneel Death01 Defeat_Slump Dance_Loop Ult_Overhead Ult_LeapSlam Ult_Blessing Ult_GroundPound Interact'.split()
def join():
    b,A,_=pickle.load(open(W+'/low.pkl','rb'));_,H,_,J4=pickle.load(open(W+'/head.pkl','rb'));nj=len(b.jn);hd=b.ix['Head'];o=0;c={k:[] for k in('V','N','R','RN','J','W','uv')};F,own=[],[];P=A+H
    for i,p in enumerate(P):
        for k in c: c[k].append(np.asarray(p[k]))
        F.append(p['F']+o);own.append(np.full(len(p['F']),i));o+=len(p['V'])
    m={k:np.concatenate(v) for k,v in c.items()};m['F']=np.concatenate(F);m['own']=np.concatenate(own);m['Jh']=np.where(m['J']>=nj,hd,m['J']);return b,P,m,J4,len(A)
def views(V,F,cnt,ex,h=1150,span=2.2):
    k=h/span;c=(V.min(0)+V.max(0))/2
    def one(a):
        az,el=np.radians(a);d=np.array([np.sin(az)*np.cos(el),np.sin(el),np.cos(az)*np.cos(el)]);r=np.array([np.cos(az),0,-np.sin(az)]);u=np.cross(d,r);Q=V-c;P=np.stack([Q@r*k+h/2,h/2-Q@u*k,Q@d],-1);t=depth(P,F[:,[0,2,1]],h,h)[0];return np.bincount(t[t>=0],minlength=len(F))
    for r in ex.map(one,[(a,e) for e in(-12,14,42) for a in range(0,360,45)]): cnt+=r
if __name__=='__main__':
    T=int(sys.argv[1]);b,P,m,J4,na=join();F=m['F'];cnt=np.zeros(len(F),int);C=g.Clips(BF+'/../models/ubc_anims.glb')
    with ThreadPoolExecutor(4) as ex:
        views(m['V'],F,cnt,ex);views(m['R'],F,cnt,ex)
        own=[c for c in C.clips if c.startswith('Sig_Edda_')]            # her own moves once they exist, the library's before
        for q in own or MOVES:
            for u in((.05,.2,.35,.5,.7,.9) if own else(.2,.5,.85)): views(skin(b.mats(C,q,u),m['R'],m['Jh'],m['W']),F,cnt,ex)
    np.save(W+'/seen.npy',cnt);thin=np.isin(m['own'],[i for i,p in enumerate(P) if '|in' in p['name'] or p['key'] in('collar','skin2','sw_wool','sleeve')]);see=cnt>=np.where(thin,12,40);_,wd=np.unique(np.round(m['R']*2e4).astype(int),axis=0,return_inverse=True);wd=wd.ravel()
    v=np.zeros(wd.max()+1,bool);v[wd[F[see]]]=1;k=see|(v[wd[F]].sum(1)>=2);kf={}
    for i,p in enumerate(P):
        z=m['own']==i;kf[p['key']]=kf.get(p['key'],np.zeros(2,int))+[z.sum(),(z&k).sum()]
    print('kept',k.sum(),'of',len(F),{a:tuple(int(x) for x in q) for a,q in kf.items() if q[1]>250})
    arm=m['own']<na;crop={};al=dict(skin0=1,sleeve=1,seat=1,trousers=1,shaft=1,shoe=1,sole=1,fore=1,greave=1,vest=1)      # the part of each sheet that shows
    for key in al:
        z=np.isin(m['own'],[i for i,p in enumerate(P) if p['key']==key])&k;u=m['uv'][F[z]].reshape(-1,2);lo,hi=(u.min(0)-.004).clip(0,1),(u.max(0)+.004).clip(0,1);crop[key]=(lo,hi)
    print('sheets cut to what shows',{a:round(float(np.prod(q[1]-q[0])),2) for a,q in crop.items()});pickle.dump(crop,open(W+'/crop.pkl','wb'))
    H=[]                                                            # the head: the face keeps most of its detail, the rest gets by with less
    for keys,n,t in((('skin0','skin2'),2500,40),(('skin1','skin3','skin4'),150,1),(('eye',),330,1),(('hair',),1500,40),(('braid',),1000,40),(('sw_dark','belttail'),999,1)):
        z=np.isin(m['own'],[i for i,p in enumerate(P) if p['key'] in keys and i>=na]);f=F[z&(k if t>1 else cnt>=1)] if keys[0]!='sw_dark' else F[z];H.append(simplify(m['V'],m['N'],f,n) if len(f)>n else f)
    whole=np.isin(m['own'],[i for i,p in enumerate(P) if p['key'] in('tongue','tab','belttail') and i<na])          # strap ends: a pointed end turns into a splinter when lightened
    Fa=F[k&arm&~whole];S=np.r_[F[k&whole&arm],simplify(m['V'],m['N'],Fa,T-int((k&whole&arm).sum()))];H=np.concatenate(H);pickle.dump((b,P,m,J4,na,S,H,k),open(W+'/shell.pkl','wb'));print('armour',len(S),'head',len(H),'all',len(S)+len(H))
