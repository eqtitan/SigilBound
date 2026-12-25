"""One texture sheet: lays out every piece, then lets Blender paint each fine sculpted piece straight onto its own place (colour, metal, roughness,
direction of the surface). writes atlas.pkl (places) and baked.npz"""
from lib import *
import pickle,bpy,math,time
import export_hero as eh
DENS=dict(vest=.80,skirtL=1.0,seat=.22,trousers=.62,sleeve=.85,collar=1.05,breastplate=1.15,backplate=1.0,sternum=1.4,pauldronL=1.15,sole=.40,heel=.30,fore=.30,shaft=.65,third=.62,crossA=.8,warbelt=.75,kneestrap=.5,shoe=.8,bracer=.9,padR=1.,hair=1.10,braid=1.0,skin0=2.9,skin1=.5,skin2=1.,skin3=.35,skin4=.35,eye=2.6,m_shaft=.8,m_flangeA=1.1,brstrap=.6,bstrap=.6,backstrap=.7,shstrap=.6,armband1=.6)
GAP=8                                                                # at 2048; doubles with the sheet
def pack(size):
    r1=pickle.load(open(W+'/low.pkl','rb'))[2];r2=pickle.load(open(W+'/head.pkl','rb'))[2];R={**r1,**r2};use=.97;cr=pickle.load(open(W+'/crop.pkl','rb'))
    for n,(lo,hi) in cr.items(): R[n]=dict(R[n],ext=tuple(np.array(R[n]['ext'])*(hi-lo)),crop=(lo,hi))
    items=None;z=1.
    while True:
        k=math.sqrt(use)*size*z;items={n:tuple(int(max(e*DENS.get(n,.9)*k*(1.8 if r.get('sw') else 1),12*size/2048))+2*GAP for e in r['ext']) for n,r in R.items()}
        items={n:(min(a,size//2+400),min(b,size//2+400)) for n,(a,b) in items.items()}
        if sum(a*b for a,b in items.values())<size*size*.93:
            at=eh.maxrects(items,size,size)
            if at: break
        z*=.975
    print('density',round(k),'px a metre at',size,'| used',round(sum(a*b for a,b in items.values())/size**2,2));return R,items,at
def place(uv,n,items,at,size): return (np.array(at[n])+GAP+uv*(np.array(items[n])-2*GAP))/size
def mesh(name,V,F,U,mat,attrs=None,smooth=True):
    """F: (n,3|4); U: per corner, image down"""
    m=bpy.data.meshes.new(name);V=np.asarray(V,'f4');n=F.shape[1];m.vertices.add(len(V));m.vertices.foreach_set('co',V.ravel());m.loops.add(F.size);m.loops.foreach_set('vertex_index',F.astype('i4').ravel());m.polygons.add(len(F));m.polygons.foreach_set('loop_start',np.arange(0,F.size,n,dtype='i4'));m.update(calc_edges=True);u=np.asarray(U,'f4').reshape(-1,2).copy();u[:,1]=1-u[:,1];m.uv_layers.new(name='u').data.foreach_set('uv',u.ravel())
    for k,a in (attrs or {}).items():
        a=np.asarray(a,'f4')
        if k[0]=='_': continue
        if a.ndim==1: m.attributes.new(k,'FLOAT','POINT').data.foreach_set('value',a)
        else: m.attributes.new(k,'FLOAT_VECTOR','POINT').data.foreach_set('vector',a[:,:3].ravel())
    m.shade_smooth();o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);m.materials.append(mat);return o
def scene(size,R,items,at,g=0,ng=1):
    import mats,items as it,body as mh,skinpaint,facetex;from PIL import Image
    bpy.ops.wm.read_factory_settings(use_empty=True);d=pickle.load(open(W+'/geo2.pkl','rb'));out=d['out']+[('m_'+o[0],)+tuple(o[1:]) for o in it.mace()];MT=mats.make();objs=[];b=d['body']
    load=np.zeros(ng);grp={}                                      # share the pieces out so no run holds them all
    for n,r in sorted(R.items(),key=lambda x:-(len(out[x[1]['src']][2]) if x[1].get('src') is not None and not x[1].get('sw') and not x[1].get('mesh') else 0)):
        k=int(load.argmin());grp[n]=k;load[k]+=1000+(len(out[r['src']][2]) if r.get('src') is not None and not r.get('sw') and not r.get('mesh') else 0)
    keep={R[n]['src'] for n in R if grp[n]==g and R[n].get('src') is not None};out=[o if i in keep else None for i,o in enumerate(out)];d=None
    P=lambda uv,n:place(uv,n,items,at,size)
    for n,r in R.items():
        if grp[n]!=g or 'col' in r or n.startswith('skin') or n=='eye': continue
        if r.get('sw'): q=np.array([[0,0,0],[1,0,0],[1,1,0],[0,1,0.]])*.05+[.3,.1,1.];objs.append(mesh(n,q,np.array([[0,1,2,3]]),P(np.array([[-.2,-.2],[1.2,-.2],[1.2,1.2],[-.2,1.2]]),n),MT[r['mat']]));continue
        if r.get('mesh'): V,N,F,U=r['mesh'];objs.append(mesh(n,V,F,P(U[F],n),MT[r['mat']]));continue
        nm,V,F,mat,a=out[r['src']];nv,nu,wrap,flip=[int(x) for x in a['_g']];c=F%(nv*nu);col=(c%nu).astype(float);row=c//nu
        if wrap: col=np.where((col==0)&(col.max(1,keepdims=True)==nu-1),nu,col)
        uv=np.stack([col/(nu-(0 if wrap else 1)),row/(nv-1)],-1)
        if 'crop' in r: lo,hi=r['crop'];uv=(uv-lo)/(hi-lo);bad=((uv<0)|(uv>1)).any((1,2));uv=P(uv,n);uv[bad]=-5.
        else: uv=P(uv,n)
        uv[(F>=nv*nu).any(1)]=-5.;objs.append(mesh(n,V,F,uv,MT[mat],a))
    # her skin, four times finer, with the colours measured from the owner's pictures
    out=None
    if g: return objs,MT
    MV,MF,MTx,MFT,MG=mh.load_obj(MH+'3dobjs/base.obj');BV=np.asarray(b['V']);hide=(BV[:,2]<1.44)|(np.abs(BV[:,0])>.125);fi=[k for k,(f,q) in enumerate(zip(MF,MG)) if q=='body' and not hide[f].any()];u_,inv=np.unique(np.concatenate([MF[k] for k in fi]),return_inverse=True);o=bpy.data.meshes.new('skin');L=[len(MF[k]) for k in fi];s=np.r_[0,np.cumsum(L)];o.from_pydata(BV[u_].tolist(),[],[inv[a:z].tolist() for a,z in zip(s[:-1],s[1:])]);U=np.concatenate([MTx[MFT[k]] for k in fi]);isl=np.zeros(len(U),int)-1;lay=np.full((len(U),2),-5.)
    ctr=np.concatenate([np.tile(MTx[MFT[k]].mean(0),(len(MFT[k]),1)) for k in fi])
    for n,r in R.items():
        if n.startswith('skin'): lo,hi=r['lohi'];c0,c1=r.get('crop',(0,1));lo,hi=lo+c0*(hi-lo),lo+c1*(hi-lo);k=((ctr>=lo-1e-4)&(ctr<=hi+1e-4)).all(1)&np.concatenate([np.tile(((MTx[MFT[k_]]>=lo-1e-4)&(MTx[MFT[k_]]<=hi+1e-4)).all(),len(MFT[k_])) for k_ in fi]);lay[k]=P((U[k]-lo)/(hi-lo),n)
    lay[:,1]=1-lay[:,1];o.uv_layers.new(name='u').data.foreach_set('uv',lay.astype('f4').ravel());o.shade_smooth();ob=bpy.data.objects.new('skin',o);bpy.context.collection.objects.link(ob);bpy.context.view_layer.objects.active=ob;q=ob.modifiers.new('s','SUBSURF');q.levels=q.render_levels=4;q.uv_smooth='PRESERVE_BOUNDARIES';me=bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()));ob.modifiers.clear();ob.data=me
    VV=np.zeros(len(me.vertices)*3,'f4');me.vertices.foreach_get('co',VV);VV=VV.reshape(-1,3);NN=np.zeros(len(VV)*3,'f4');me.vertices.foreach_get('normal',NN);NN=NN.reshape(-1,3);VV,A=skinpaint.skin_attrs(VV,NN,b);pc,pw=facetex.sample(VV,NN);pc=pc*(1-.62*A['dark'])[:,None]
    for k in('dark','lip','red','scar','scalp'): A[k]=A[k]*(1-pw)
    mc,ut=BV[10403],BV[466];mm=(np.abs(VV[:,0])<mc[0]*1.15)&(np.abs(VV[:,2]-mc[2])<.016)&(VV[:,1]<-.03);t=(np.abs(VV[:,0])/mc[0]).clip(0,1);inn=mm*np.clip((VV[:,1]-(ut[1]+(mc[1]-ut[1])*t**2)-.0055)/.003,0,1);A['dark']=np.maximum(A['dark'],inn);pw=pw*(1-inn)
    from scipy.spatial import cKDTree                             # brows: the sculpt's hairs, as paint
    H=next(x for x in pickle.load(open(W+'/hair2.pkl','rb')) if x[0]=='brow')[1].reshape(-1,6,3)
    if len(H)>50: q=np.concatenate([H[:,i]*(1-f)+H[:,i+1]*f for i in range(5) for f in(0,.33,.67)]);near=(VV[:,2]>1.60)&(VV[:,2]<1.68)&(VV[:,1]<-.06);dd=cKDTree(q).query(VV[near])[0];br=np.zeros(len(VV));br[near]=.55*np.exp(-(dd/.0006)**2);pc=pc*(1-br)[:,None]+np.array([.05,.03,.018])*br[:,None]
    A['pw']=pw
    for i,c in enumerate('rgb'): A['p'+c]=pc[:,i]
    for k,a in A.items(): me.attributes.new(k,'FLOAT','POINT').data.foreach_set('value',np.asarray(a,'f4'))
    me.materials.clear();me.materials.append(MT['skin']);objs.append(ob);print('skin',len(VV));return objs,MT
def bake(size,g,ng):
    t0=time.time();R,items,at,_=pickle.load(open(W+'/atlas.pkl','rb'));objs,MT=scene(size,R,items,at,g,ng);print('group',g,len(objs),'pieces',round(time.time()-t0),'s',flush=True);s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=1;s.cycles.use_denoising=False;s.render.bake.margin=0;s.render.bake.use_clear=False;empty=np.full(size*size*4,-9,'f4');s.render.threads_mode='FIXED';s.render.threads=2;o={}
    img=bpy.data.images.new('b',size,size,alpha=True,float_buffer=True);img.colorspace_settings.name='Non-Color';used={x.data.materials[0] for x in objs};wire={}
    for m in used:
        nt=m.node_tree;t=nt.nodes.new('ShaderNodeTexImage');t.image=img;nt.nodes.active=t;B=next((n for n in nt.nodes if n.type=='BSDF_PRINCIPLED'),None);wire[m]=(nt,B,nt.nodes.new('ShaderNodeEmission'))
    bpy.ops.object.select_all(action='DESELECT')
    for x in objs: x.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]
    if len(objs)>1: bpy.ops.object.join()                     # one object: Blender reloads the whole scene for every object it bakes
    print('joined',round(time.time()-t0),'s',flush=True)
    def run(kind,name):
        img.pixels.foreach_set(empty);img.update()
        for nt,B,E in wire.values():
            mo=nt.nodes['Material Output']
            if kind is None: nt.links.new(B.outputs[0],mo.inputs['Surface']);continue
            i=B.inputs[kind];[nt.links.remove(l) for l in list(E.inputs['Color'].links)]
            if i.links: nt.links.new(i.links[0].from_socket,E.inputs['Color'])
            else: v=i.default_value;E.inputs['Color'].default_value=tuple(v) if hasattr(v,'__len__') else (v,v,v,1)
            nt.links.new(E.outputs[0],mo.inputs['Surface'])
        if kind is None: bpy.ops.object.bake(type='NORMAL',normal_space='OBJECT',normal_r='POS_X',normal_g='POS_Y',normal_b='POS_Z')
        else: bpy.ops.object.bake(type='EMIT')
        a=np.empty(size*size*4,'f4');img.pixels.foreach_get(a);a=a.reshape(size,size,4)[::-1];o[name]=a[...,:3].astype('f2') if name!='mr' else a[...,:1].astype('f2');o['cov']=a[...,0]>-5;print(name,round(time.time()-t0),'s',flush=True)
    run('Base Color','col');run('Roughness','rough');run('Metallic','metal');run(None,'nor');np.savez(W+f'/part{g}.npz',**o)
def merge(ng):
    o=None
    for g in range(ng):
        z=np.load(W+f'/part{g}.npz');c=z['cov']
        if o is None: o={k:z[k].copy() for k in z.files};continue
        for k in o:
            if k!='cov': o[k][c]=z[k][c]
        o['cov']|=c
    np.savez(W+'/baked.npz',**o);print('covered',round(float(o['cov'].mean()),3))
if __name__=='__main__':                                             # bake.py SIZE GROUPS (runs one group at a time, each in its own process)
    size,ng=int(sys.argv[1]),int(sys.argv[2])
    if len(sys.argv)>3: bake(size,int(sys.argv[3]),ng)
    else:
        import subprocess
        R,items,at=pack(size);pickle.dump((R,items,at,size),open(W+'/atlas.pkl','wb'));del R
        from concurrent.futures import ThreadPoolExecutor             # two at a time: about 4 GB each
        def go(g):
            r=subprocess.run([sys.executable,__file__,str(size),str(ng),str(g)],capture_output=True,text=True);print('\n'.join(l for l in r.stdout.splitlines() if not l.startswith(('Fra:','Info','elbow')))[-600:],r.stderr[-600:],flush=True);return r.returncode
        with ThreadPoolExecutor(2) as ex: rc=list(ex.map(go,range(ng)))
        if any(rc): sys.exit(f'groups failed {rc}')
        merge(ng)
