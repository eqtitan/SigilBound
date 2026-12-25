"""part 1: her body, subdivided; paint positions for the face"""
import base,numpy as np,bpy,bmesh,pickle
import clemence_head as ch
from lib import *
bt=base.bt;ff=base.ff;g=base.g
def subdiv(V,F,U,J,W,nj,lv=1):
    """V welded, F tris into V, U per corner; returns verts, tris, corner uv, weights"""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    m=bpy.data.meshes.new('m');m.from_pydata(V.tolist(),[],F.tolist());uv=m.uv_layers.new();uv.data.foreach_set('uv',U.reshape(-1));o=bpy.data.objects.new('o',m);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;o.select_set(True)
    for i in range(nj):o.vertex_groups.new(name=str(i))
    for v in range(len(V)):
        for a,b in zip(J[v],W[v]):
            if b>0:o.vertex_groups[int(a)].add([v],float(b),'ADD')
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.tris_convert_to_quads(face_threshold=1.2,shape_threshold=1.2,uvs=True);bpy.ops.object.mode_set(mode='OBJECT')
    q=sum(len(p.vertices)==4 for p in m.polygons);print('quads',q,'of',len(m.polygons))
    s=o.modifiers.new('s','SUBSURF');s.levels=lv;s.uv_smooth='PRESERVE_BOUNDARIES';s.boundary_smooth='PRESERVE_CORNERS';bpy.ops.object.modifier_apply(modifier='s')
    t=o.modifiers.new('t','TRIANGULATE');bpy.ops.object.modifier_apply(modifier='t');m=o.data
    n=len(m.vertices);X=np.zeros(n*3);m.vertices.foreach_get('co',X);nf=len(m.polygons);L=np.zeros(nf*3,int);m.loops.foreach_get('vertex_index',L);Q=np.zeros(nf*6);m.uv_layers[0].data.foreach_get('uv',Q)
    WW=np.zeros((n,nj))
    for v in m.vertices:
        for e in v.groups:WW[v.index,e.group]=e.weight
    return X.reshape(-1,3),L.reshape(-1,3),Q.reshape(-1,3,2),WW
def refine(X,T,Q,W,sel):
    """every triangle in sel into four on the smooth surface (Phong tessellation); the ring around it is split to match, so nothing opens"""
    N=normals(X,T);E={};nx,nw=[],[];sid=np.zeros(len(T),bool);sid[sel]=1
    ed=lambda a,b:(a,b) if a<b else (b,a)
    for t in np.where(sid)[0]:
        for k in range(3):
            e=ed(T[t,k],T[t,(k+1)%3])
            if e not in E:
                a,b=e;m=(X[a]+X[b])/2;p=((m-N[a]*((m-X[a])@N[a]))+(m-N[b]*((m-X[b])@N[b])))/2;E[e]=len(X)+len(nx);nx.append(m*.25+p*.75);nw.append((W[a]+W[b])/2)
    T2,Q2=[],[]
    for t in range(len(T)):
        v=T[t];q=Q[t];m=[E.get(ed(v[k],v[(k+1)%3])) for k in range(3)];n=sum(x is not None for x in m);mq=[(q[k]+q[(k+1)%3])/2 for k in range(3)]
        if n==0:T2.append(v);Q2.append(q);continue
        if n==3:tri=[((0,-1),(0,0),(0,2))];P=[(v[0],m[0],m[2]),(m[0],v[1],m[1]),(m[2],m[1],v[2]),(m[0],m[1],m[2])];R=[(q[0],mq[0],mq[2]),(mq[0],q[1],mq[1]),(mq[2],mq[1],q[2]),(mq[0],mq[1],mq[2])]
        elif n==1:
            k=[i for i in range(3) if m[i] is not None][0];a,b_,c=k,(k+1)%3,(k+2)%3;P=[(v[a],m[k],v[c]),(m[k],v[b_],v[c])];R=[(q[a],mq[k],q[c]),(mq[k],q[b_],q[c])]
        else:
            k=[i for i in range(3) if m[i] is None][0];a,b_,c=k,(k+1)%3,(k+2)%3;P=[(v[a],v[b_],m[b_]),(v[a],m[b_],m[c]),(m[b_],v[c],m[c])];R=[(q[a],q[b_],mq[b_]),(q[a],mq[b_],mq[c]),(mq[b_],q[c],mq[c])]
        T2+=P;Q2+=R
    return np.r_[X,np.array(nx)],np.array(T2),np.array(Q2),np.r_[W,np.array(nw)]
def sculpt(X,T,lm):
    """the forms a face this close needs: lid folds, lip edge and volume, philtrum, cheekbones"""
    N=normals(X,T);x,y,z=X.T;ax=np.abs(x);d=np.zeros(len(X));f=(N[:,2]>.0)&(z>.02)&(y>1.60)
    L=lm;ein,eout,up,lo=[np.asarray(L[k]) for k in('eye_in_l','eye_out_l','lid_up_l','lid_low_l')];t=np.clip((ax-ein[0])/(eout[0]-ein[0]),0,1)
    arc=lambda m:ein[1]+(eout[1]-ein[1])*t+(m[1]-(ein[1]+(eout[1]-ein[1])*.52))*np.sin(np.pi*t**.92)**.75
    inx=sm(-.10,.12,(ax-ein[0])/(eout[0]-ein[0]))*sm(1.25,1.0,(ax-ein[0])/(eout[0]-ein[0]));u=y-arc(up);d+=inx*(-.00085*bump(u,.0052,.0011)+.00075*bump(u,.0082,.0022)+.00030*bump(u,.0025,.0014));l=arc(lo)-y;d+=inx*(.00035*bump(l,.0022,.0013)-.00045*bump(l,.0062,.0022))
    c,ll,mo,li=[np.asarray(L[k]) for k in('cupid','lip_low','mouth_l','lipline')];s=np.clip(ax/mo[0],0,1.2);yt=np.interp(s,[0,.17,.45,.75,1.,1.2],[c[1]-.0004,c[1]+.0009,c[1]-.0008,c[1]-.0034,mo[1],mo[1]]);yb=np.interp(s,[0,.35,.7,1.,1.2],[ll[1],ll[1]+.0008,ll[1]+.0052,mo[1],mo[1]]);yl=li[1]+(mo[1]-li[1])*np.clip(s,0,1)**2;ins=sm(1.0,.8,s)
    d+=ins*(.00050*bump(y,yt+.0004,.0010)+.00030*bump(y,yb-.0002,.0012)-.00035*bump(y,yb-.0040,.0022))       # the rolled edge
    d+=ins*(.0009*bump(y,yl-.0052,.0034)*bump(ax,.0075,.0070)-.0004*bump(ax,0,.0022)*bump(y,yl-.005,.004)+.0007*bump(ax,0,.0045)*bump(y,yl+.0032,.0026))
    nb=np.asarray(L['nose_base']);ph=sm(c[1]-.0005,c[1]+.002,y)*sm(nb[1]+.001,nb[1]-.003,y);d+=ph*(-.00055*bump(ax,0,.0030)+.00022*bump(ax,.0054,.0024))
    d+=.0014*bump(ax,.050,.012)*bump(y,1.708,.009)-.0012*bump(ax,.047,.012)*bump(y,1.676,.011)-.0006*bump(ax,.0315,.0030)*bump(y,mo[1]-.001,.0035)
    al=np.asarray(L['ala_l']);d-=.0008*bump(np.hypot((ax-al[0])*1.,(y-(al[1]+.002))*.7),.0052,.0016)*(ax>al[0]-.002)          # the crease round the nostril
    d+=.0011*bump(ax,.030,.012)*bump(y,up[1]+.0135,.0050)-.0007*bump(ax,ein[0]-.003,.004)*bump(y,ein[1]+.004,.005)            # brow bone, inner corner
    d-=.0007*bump(np.abs(y-np.interp(ax,[ein[0],.030,eout[0]],[lo[1]-.0085,lo[1]-.0105,lo[1]-.0060])),0,.0018)*sm(ein[0]-.002,ein[0]+.006,ax)*sm(eout[0]+.002,eout[0]-.010,ax)
    d+=.0010*bump(ax,.0,.010)*bump(y,mo[1]-.0300,.0080)-.0010*bump(ax,0,.013)*bump(y,mo[1]-.0165,.0035)                         # chin and the fold over it
    return X+N*(d*f)[:,None]
ARMN=('upperarm','lowerarm','hand','thumb','index','middle','ring','pinky')
def is_arm(P,W,jn):
    nm=np.array(jn)[W.argmax(1)];return np.array([x.startswith(ARMN) for x in nm])|((np.abs(P[:,0])>.20)&(P[:,1]>1.3))
TH=dict(suit=.0021,glove=.0013,boot=.0024)
def folds_h(P,arm):
    """how far the cloth stands off her: simulated folds, strongest where a limb bends"""
    import folds,os
    if not os.path.exists('folds.pkl'):return np.zeros(len(P))
    D=pickle.load(open('folds.pkl','rb'));ax=np.abs(P[:,0]);y=P[:,1];g=folds.at(D['glove'],P,'glove')*np.clip(.16+1.*bump(ax,.402,.050)+.95*bump(ax,.640,.034),0,1)*arm*sm(.690,.672,ax);bo=folds.at(D['boot'],P,'boot')*np.clip(.14+.95*bump(y,.565,.065)+1.*bump(y,.150,.065),0,1)*(~arm)*(y<.95)
    t=folds.at(D['torso'],P,'torso')*(~arm)*(y>=.95)*np.clip(1.*bump(y,1.165,.055)+0*y,0,1)*sm(1.30,1.25,y)*sm(.99,1.02,y)*np.where(P[:,2]>-.01,sm(.035,.075,ax),1)*.55
    return g+bo+t
def layers(X,T,Q,W,b,lm):
    """the bare skin and the clothes become separate layers: finer triangles where cloth folds, a cut along every edge of the suit, and cloth with a thickness"""
    import suit;jn=b.jn
    for lv in range(3):
        c=X[T].mean(1);e=np.linalg.norm(X[T]-X[np.roll(T,1,1)],axis=2).max(1);nm=np.array(jn)[W.argmax(1)][T[:,0]];lim=np.where(c[:,1]>1.60,.0062,.0092);hd=np.array([x.startswith(('hand','thumb','index','middle','ring','pinky')) for x in nm]);lim=np.where(hd,.0062,lim);foot=c[:,1]<X[:,1].min()+.080;k=np.where((e>lim)&~foot)[0]
        if not len(k):break
        X,T,Q,W=refine(X,T,Q,W,k)
        print('refine',lv,len(k),len(T))
    arm=is_arm(X,W,jn);f=np.stack(suit.fields(X,arm,None),1);s=f.max(1);s=np.where(np.abs(s)<.0006,np.where(s>=0,.0006,-.0006),s)
    # triangles that join arm and torso patches: keep out of the cut unless both sides agree
    E={};nx,nw=[],[];n0=len(X)
    T2,Q2,side=[],[],[];cutseg=[]
    for t in range(len(T)):
        v=T[t];q=Q[t];sg=s[v]>0
        if sg.all() or not sg.any():T2.append(v);Q2.append(q);side.append(sg[0]);continue
        k=[i for i in range(3) if sg[i]!=sg[(i+1)%3] and sg[i]!=sg[(i+2)%3]][0];a,b1,c=v[k],v[(k+1)%3],v[(k+2)%3];qa,qb,qc=q[k],q[(k+1)%3],q[(k+2)%3];pt=[];pq=[]
        for o,qo in((b1,qb),(c,qc)):
            e=(a,o) if a<o else (o,a);u=s[a]/(s[a]-s[o])
            if e not in E:E[e]=n0+len(nx);nx.append(X[a]*(1-u)+X[o]*u);nw.append(W[a]*(1-u)+W[o]*u)
            pt.append(E[e]);pq.append(qa*(1-u)+qo*u)
        T2+=[(a,pt[0],pt[1]),(pt[0],b1,c),(pt[0],c,pt[1])];Q2+=[(qa,pq[0],pq[1]),(pq[0],qb,qc),(pq[0],qc,pq[1])];side+=[sg[k],not sg[k],not sg[k]];cutseg.append((pt[0],pt[1],pq[0],pq[1],sg[k]))
    X=np.r_[X,np.array(nx)];W=np.r_[W,np.array(nw)];T=np.array(T2);Q=np.array(Q2);side=np.array(side);nc=len(nx)
    sg_=np.array([(a-n0,c-n0) for a,c,*_ in cutseg]);dg=np.bincount(sg_.ravel(),minlength=nc)     # the cut line runs smooth
    for _ in range(6):
        c_=X[n0:].copy();av=np.zeros_like(c_);np.add.at(av,sg_[:,0],c_[sg_[:,1]]);np.add.at(av,sg_[:,1],c_[sg_[:,0]]);k=dg==2;c_[k]=.5*c_[k]+.25*av[k];X[n0:]=c_;N=normals(X,T)
    # a second copy of every cut point: the first stays on the skin, the second is the rim of the cloth
    P0=X.copy();dup=np.arange(n0,n0+nc);new=np.arange(len(X),len(X)+nc);mp=np.arange(len(X));mp[dup]=new;T=np.where(side[:,None],mp[T],T);X=np.r_[X,X[dup]];P0=np.r_[P0,P0[dup]];W=np.r_[W,W[dup]];N=np.r_[N,N[dup]]
    arm=is_arm(P0,W,jn);lay=np.zeros(len(X),int);insuit=np.zeros(len(X),bool);insuit[T[side]]=1;arm_=arm&insuit;leg=insuit&~arm&(P0[:,1]<1.0)&(np.stack(suit.fields(P0,arm,None),1).argmax(1)==2);lay[insuit]=1;lay[arm_]=2;lay[leg]=3
    th=np.choose(lay,[0,TH['suit'],TH['glove'],TH['boot']]);fd=suit.fields(P0,arm,None);sd=np.maximum(np.maximum(fd[0],fd[1]),fd[2]);X=X+N*(anatomy(P0,W,jn,b.B[jn.index('Head')][1,3],arm)*np.where(lay==0,1.,.35))[:,None]
    tip=np.where(arm,sm(.80,.70,np.abs(P0[:,0])),1.);th=th*np.where(arm,.35+.65*tip,1.);h=folds_h(P0,arm)*(lay>0)*sm(.004,.022,sd);X=X+N*(th+h)[:,None]+N*(press(P0,lay,sd))[:,None]
    # the rim: a strip from the cloth down to the skin
    rT,rQ=[],[]
    for a,c,qa,qc,sk in cutseg:
        A,C=mp[a],mp[c]                                       # triangle corner k -> cut a->c runs so that the corner's side is on its left
        q=[(A,C,c),(A,c,a)] if sk else [(C,A,a),(C,a,c)];qq=[(qa,qc,qc),(qa,qc,qa)] if sk else [(qc,qa,qa),(qc,qa,qc)]
        for t_,u_ in zip(q,qq):rT.append(t_[::-1]);rQ.append(u_[::-1])
    rT=np.array(rT);n=np.cross(X[rT[:,1]]-X[rT[:,0]],X[rT[:,2]]-X[rT[:,0]]);n_skin=N[rT[:,0]]
    # the strip must face away from the cloth, i.e. toward falling suit distance
    g=np.zeros(len(rT));cT=T[side]
    out_=X[rT].mean(1)
    T=np.r_[T,rT];Q=np.r_[Q,np.array(rQ)];print('layers: cut',len(cutseg),'tris',len(T),'verts',len(X));
    rim=dict(P=X[new],N=N[new],W=W[new],lay=lay[new],seg=sg_)
    return X,T,Q,W,dict(P0=P0,lay=lay,rim=rim)
def anatomy(P,W,jn,HY,arm):
    """collarbones, the two neck tendons, the notch, breastbone, shoulder and thigh forms under the skin"""
    from paintlib import seg_d
    ax=np.abs(P[:,0]);y=P[:,1];z=P[:,2];fr=sm(-.03,.02,z);yc=HY-.108;o=np.zeros(len(P));sk=(~arm)&(y>1.25)&(y<HY+.03)
    d,_=seg_d(ax,y,[(.014,yc-.004),(.050,yc-.001),(.095,yc+.010),(.150,yc+.022)]);k=sm(.005,.022,ax)*sm(.165,.125,ax);o+=sk*(.0052*bump(d,0,.0066)*k*sm(-.07,-.02,z))
    o-=sk*.0046*np.exp(-((ax-.075)/.035)**2-((y-(yc+.022))/.010)**2)*sm(-.06,0,z)-0
    o-=sk*fr*.0032*np.exp(-(ax/.010)**2-((y-(yc+.004))/.010)**2)
    d,_=seg_d(ax,y,[(.013,yc+.004),(.026,yc+.040),(.047,yc+.085),(.062,yc+.120)]);o+=sk*.0036*bump(d,0,.0062)*sm(-.05,-.01,z)*sm(yc+.002,yc+.018,y)*sm(yc+.112,yc+.080,y)
    o-=sk*fr*.0012*bump(ax,.0,.006)*sm(yc-.13,yc-.08,y)*sm(yc-.005,yc-.03,y)
    th=(y<1.0)&(y>.55)&~arm;lx=.105;a=np.degrees(np.arctan2(z+.03,ax-lx));o+=th*(.0022*bump(a,95,28)*bump(y,.80,.10)-.0016*bump(a,35,12)*bump(y,.80,.12)-.0014*bump(a,140,12)*bump(y,.80,.10))
    return o
def press(P,lay,sd):
    """her flesh gives a little where a tight hem holds it, and swells beside it"""
    return np.where(lay==0,-.0016*bump(sd,0,.004)+.0011*bump(sd,-.014,.009),0)*(P[:,1]<1.56)
def build():
    b=bt.Body('Female');p=b.parts;dom=np.array(b.jn)[p[2]['J'][np.arange(len(p[2]['V'])),p[2]['W'].argmax(1)]]
    cam,ids,_=ff.fit(p,dom,base.CARD,(),rounds=1,soft=(.0022,.0025,.0006),px=10.)
    pre=p[2]['V'].copy();b.shape(base.BODY)
    hd=np.where(dom=='Head')[0];A=np.linalg.lstsq(np.c_[p[2]['V'][hd],np.ones(len(hd))],pre[hd],rcond=None)[0]   # final -> fitting space
    V=p[2]['V'];uq,first,inv=np.unique(V.round(5),axis=0,return_index=True,return_inverse=True);inv=inv.ravel();F=inv[p[2]['F']];U=ch.uv_of(b,2)[p[2]['F']]
    ok=(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2]);F=F[ok];U=U[ok]
    X,T,Q,W=subdiv(V[first],F,U,p[2]['J'][first],p[2]['W'][first],len(b.jn))
    lm={n:(X[inv[k]] if s==2 else p[0]['V'][k]) for n,(s,k) in ids.items()}
    c=X[T].mean(1);k=np.where((W[T].argmax(-1)==b.jn.index('Head')).all(1)&(c[:,2]>.012)&(c[:,1]>1.612)&(c[:,1]<1.80)&(np.abs(c[:,0])<.074))[0];n0=len(T);X,T,Q,W=refine(X,T,Q,W,k);print('face',len(k),'->',len(k)*4,'tris of',n0,len(T));X=sculpt(X,T,lm)
    X,T,Q,W,extra=layers(X,T,Q,W,b,lm)
    # split by uv corner
    key=np.c_[T.reshape(-1),(Q.reshape(-1,2)*1e5).round().astype(int)];_,fi,iv=np.unique(key,axis=0,return_index=True,return_inverse=True);iv=iv.ravel()
    vi=T.reshape(-1)[fi];out=dict(rim=extra['rim'],P0=extra['P0'][vi],lay=extra['lay'][vi],V=X[vi],F=iv.reshape(-1,3),UV=Q.reshape(-1,2)[fi],W=W[vi],jn=b.jn,B=b.B,IBM=b.IBM,A=A,cam=cam,lm=lm,eyes=(p[1]['V'],p[1]['F']),lash=(p[0]['V'],p[0]['F']),rest=b.rest,names=b.names,joints=list(b.joints),kids={i:n.get('children',[]) for i,n in enumerate(b.j['nodes'])})
    pickle.dump(out,open('body.pkl','wb'));print(len(X),'verts',len(T),'tris')
if __name__=='__main__':build()
