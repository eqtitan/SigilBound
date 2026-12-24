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
    nb=np.asarray(L['nose_base']);ph=sm(c[1]-.0005,c[1]+.002,y)*sm(nb[1]+.001,nb[1]-.003,y);d+=ph*(-.0007*bump(ax,0,.0026)+.0005*bump(ax,.0050,.0018))
    d+=.0014*bump(ax,.050,.012)*bump(y,1.708,.009)-.0012*bump(ax,.047,.012)*bump(y,1.676,.011)-.0006*bump(ax,.0315,.0030)*bump(y,mo[1]-.001,.0035)
    return X+N*(d*f)[:,None]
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
    # split by uv corner
    key=np.c_[T.reshape(-1),(Q.reshape(-1,2)*1e5).round().astype(int)];_,fi,iv=np.unique(key,axis=0,return_index=True,return_inverse=True);iv=iv.ravel()
    vi=T.reshape(-1)[fi];out=dict(V=X[vi],F=iv.reshape(-1,3),UV=Q.reshape(-1,2)[fi],W=W[vi],jn=b.jn,B=b.B,IBM=b.IBM,A=A,cam=cam,lm=lm,eyes=(p[1]['V'],p[1]['F']),lash=(p[0]['V'],p[0]['F']),rest=b.rest,names=b.names,joints=list(b.joints),kids={i:n.get('children',[]) for i,n in enumerate(b.j['nodes'])})
    pickle.dump(out,open('body.pkl','wb'));print(len(X),'verts',len(T),'tris')
if __name__=='__main__':build()
