import bpy,numpy as np,pickle,rend as r
from PIL import Image
M=pickle.load(open('model.pkl','rb'))['parts'];r.reset();s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=24;S=1024;H=768
im=bpy.data.images.new('ao',S,H);im.generated_color=(1,1,1,1);m=bpy.data.materials.new('m');m.use_nodes=True;t=m.node_tree.nodes.new('ShaderNodeTexImage');t.image=im;m.node_tree.nodes.active=t
w=bpy.data.worlds.new('w');s.world=w;w.light_settings.distance=.12
s.cycles.samples=96;obs=[]
for p in M:
    kw=dict(mat=m)
    if p['name'] in('mantle','cape'):
        k=p['grid'][0]*p['grid'][1];o=(p['F']<k).all(1);obs.append(r.mesh(p['name'],p['V'],p['F'][o],N=p['N'],UV=p['UV'],mat=m));r.mesh('x',p['V'],p['F'][~o])
    elif p['name'] in('body','boot'):obs.append(r.mesh(p['name'],p['V'],p['F'],N=p['N'],UV=p['UV'],mat=m))
    elif p['name'] in('hair','horn'):r.mesh('x',p['V'],p['F'])
for o in obs:o.select_set(True)
bpy.context.view_layer.objects.active=obs[0];bpy.ops.object.join();s.render.bake.margin=6;bpy.ops.object.bake(type='AO')
a=np.array(im.pixels[:]).reshape(H,S,4)[::-1,:,0].copy()
from scipy.ndimage import gaussian_filter as gf
for p in M:
    if p['name'] in('hair','horn','eye','lash','clasp','chain','piping','heel','pomegranate','blade'):
        u=p['UV'];x0,y0=np.floor(u.min(0)*[S,H]).astype(int)-2;x1,y1=np.ceil(u.max(0)*[S,H]).astype(int)+2;x0=max(x0,0);y0=max(y0,0);q=a[y0:y1,x0:x1]
        q[:]=np.interp(np.arange(len(q))/len(q),[0,.2,.6,1],[.8,1,.95,.8])[:,None] if p['name']=='hair' else 1.
a=.25+.75*np.clip(gf(a,1.3),0,1)
Image.fromarray((np.clip(a,0,1)*255).astype('u1')).convert('RGB').save('ao.png')
