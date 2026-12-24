import bpy, math, numpy as np
def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)
Y2Z=lambda V: np.stack([V[:,0],-V[:,2],V[:,1]],1)
def mesh(name,V,F,N=None,UV=None,mat=None):
    m=bpy.data.meshes.new(name); m.from_pydata(Y2Z(np.asarray(V,float)).tolist(),[],np.asarray(F).tolist()); 
    if UV is not None:
        l=m.uv_layers.new(); idx=np.zeros(len(m.loops),int); m.loops.foreach_get('vertex_index',idx); u=np.asarray(UV)[idx].copy(); u[:,1]=1-u[:,1]; l.data.foreach_set('uv',u.ravel())
    m.shade_smooth()
    if N is not None: m.normals_split_custom_set_from_vertices(Y2Z(np.asarray(N,float)).tolist())
    o=bpy.data.objects.new(name,m); bpy.context.collection.objects.link(o)
    if mat: m.materials.append(mat)
    return o
def material(name,col=(.6,.6,.6),rough=.5,metal=0,tex=None,nrm=None,mat=None,sss=0):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*col,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    def img(p,cs):
        n=nt.nodes.new('ShaderNodeTexImage'); n.image=bpy.data.images.load(p); n.image.colorspace_settings.name=cs; return n
    if tex: nt.links.new(img(tex,'sRGB').outputs[0],b.inputs['Base Color'])
    if nrm: q=nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(img(nrm,'Non-Color').outputs[0],q.inputs[1]); nt.links.new(q.outputs[0],b.inputs['Normal'])
    if mat:
        s=nt.nodes.new('ShaderNodeSeparateColor'); nt.links.new(img(mat,'Non-Color').outputs[0],s.inputs[0]); nt.links.new(s.outputs[0],b.inputs['Metallic']); r=nt.nodes.new('ShaderNodeMath'); r.operation='SUBTRACT'; r.inputs[0].default_value=1; nt.links.new(s.outputs[1],r.inputs[1]); nt.links.new(r.outputs[0],b.inputs['Roughness'])
    return m
def light(loc,power,size,tgt,col=(1,1,1)):
    l=bpy.data.lights.new('l','AREA'); l.energy=power; l.size=size; l.color=col; o=bpy.data.objects.new('l',l); bpy.context.collection.objects.link(o); aim(o,loc,tgt)
from mathutils import Vector
def aim(o,loc,tgt): a=Vector((loc[0],-loc[2],loc[1])); t=Vector((tgt[0],-tgt[2],tgt[1])); o.location=a; o.rotation_euler=(t-a).to_track_quat('-Z','Y').to_euler()
def studio(tgt=(0,1.5,0),k=1.,bg=(.035,.03,.035)):
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.use_denoising=True; s.cycles.max_bounces=4; s.view_settings.view_transform='Standard'
    w=bpy.data.worlds.new('w'); s.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(*bg,1); w.node_tree.nodes['Background'].inputs[1].default_value=4.
    light((-1.6,2.6,2.4),70*k,1.2,tgt,(1,.95,.88)); light((2.0,1.8,1.6),22*k,1.5,tgt,(.8,.85,1)); light((1.2,2.6,-2.2),80*k,.8,tgt,(1,.75,.55)); light((-1.6,2.0,-2.0),40*k,.8,tgt,(.7,.7,1))
def shot(path,eye,tgt,h,w=800,ht=1000,spp=24):
    s=bpy.context.scene; c=bpy.data.cameras.new('c'); c.type='PERSP'; d=float(np.linalg.norm(np.subtract(eye,tgt))); c.sensor_fit='VERTICAL'; c.angle=2*math.atan(h/2/d); o=bpy.data.objects.new('c',c); bpy.context.collection.objects.link(o); aim(o,eye,tgt); s.camera=o; s.render.resolution_x=w; s.render.resolution_y=ht; s.cycles.samples=spp; s.render.filepath=path; s.render.image_settings.file_format='PNG'; s.render.image_settings.compression=15; bpy.ops.render.render(write_still=True)
