import bpy, math, numpy as np
from mathutils import Vector
def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)
def mesh(name,V,F,mat=None,attrs=None,UV=None,smooth=True,sub=0,crease=None):
    m=bpy.data.meshes.new(name); V=np.asarray(V,'f4')
    if isinstance(F,np.ndarray):
        n=F.shape[1]; m.vertices.add(len(V)); m.vertices.foreach_set('co',V.ravel()); m.loops.add(F.size); m.loops.foreach_set('vertex_index',F.astype('i4').ravel()); m.polygons.add(len(F)); m.polygons.foreach_set('loop_start',np.arange(0,F.size,n,dtype='i4')); m.update(calc_edges=True)
    else: m.from_pydata(V.tolist(),[],F)
    for k,a in (attrs or {}).items():
        a=np.asarray(a,'f4')
        if a.ndim==1: m.attributes.new(k,'FLOAT','POINT').data.foreach_set('value',a)
        else: m.attributes.new(k,'FLOAT_VECTOR','POINT').data.foreach_set('vector',a[:,:3].ravel())
    if smooth: m.shade_smooth()
    o=bpy.data.objects.new(name,m); bpy.context.collection.objects.link(o)
    if mat: m.materials.append(mat)
    if sub: s=o.modifiers.new('s','SUBSURF'); s.levels=s.render_levels=sub
    return o
def aim(o,loc,tgt): a=Vector(loc);t=Vector(tgt);o.location=a;o.rotation_euler=(t-a).to_track_quat('-Z','Y').to_euler()
def light(loc,power,size,tgt=(0,0,1),col=(1,1,1)):
    l=bpy.data.lights.new('l','AREA');l.energy=power;l.size=size;l.color=col;o=bpy.data.objects.new('l',l);bpy.context.collection.objects.link(o);aim(o,loc,tgt);return o
def scene(spp=24,bg=(.86,.86,.85),k=1.):
    s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=spp;s.cycles.use_denoising=True;s.cycles.max_bounces=5;s.cycles.use_adaptive_sampling=True;s.cycles.adaptive_threshold=.03;s.render.use_persistent_data=True
    s.view_settings.view_transform='Standard';s.render.film_transparent=True
    w=bpy.data.worlds.new('w');s.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(*bg,1);w.node_tree.nodes['Background'].inputs[1].default_value=.35*k
def rig(yaw=0,k=1.,head=False):
    """studio light that turns with the camera, like the sheet's: big soft key from upper left, weak fill, rim"""
    for o in [o for o in bpy.data.objects if o.type=='LIGHT']: bpy.data.objects.remove(o)
    c,s=math.cos(yaw),math.sin(yaw); r=lambda x,y,z:(c*x-s*y,s*x+c*y,z)
    if head:   # the light of the head pictures: key high on the viewer's right, little fill, a rim behind
        T=(0,0,1.6);l=[light(r(1.5,-2.4,4.0),105*k,1.3,T),light(r(-2.2,-2.6,1.9),26*k,2.4,T),light(r(1.9,2.0,3.0),50*k,1.,T),light(r(-2.0,2.0,2.8),42*k,1.,T)];l[1].data.specular_factor=.15;e=light(r(.75,-3.,2.55),5*k,.45,T);return
    light(r(-1.6,-3.0,3.2),150*k,1.6,(0,0,1.1));light(r(2.4,-2.6,1.8),45*k,2.2,(0,0,1));light(r(1.8,2.4,2.8),55*k,1.2,(0,0,1.2));light(r(-2.2,2.0,2.4),38*k,1.2,(0,0,1.2))
def cam(yaw,cx=0,z0=-.06,z1=1.79,w=700,h=1560,dist=7.,camz=1.15,path='o.png',tgt=None):
    """framed like the sheet crops: yaw 0 = front, turning the camera round her"""
    s=bpy.context.scene;c=bpy.data.cameras.new('c');c.clip_start=.05
    o=bpy.data.objects.new('c',c);bpy.context.collection.objects.link(o);d=np.array([math.sin(yaw),-math.cos(yaw)]);r=np.array([math.cos(yaw),math.sin(yaw)])
    t=tgt if tgt is not None else np.array([*(r*cx),0.]); e=np.array([t[0]+d[0]*dist,t[1]+d[1]*dist,camz]); zc=(z0+z1)/2
    aim(o,e,(t[0],t[1],camz)); c.sensor_fit='VERTICAL';c.angle=2*math.atan((z1-z0)/2/dist);c.shift_y=(zc-camz)/(z1-z0)
    s.camera=o;s.render.resolution_x=w;s.render.resolution_y=h;s.render.filepath=path;s.render.image_settings.file_format='PNG';s.render.image_settings.color_mode='RGBA';s.render.image_settings.compression=15;bpy.ops.render.render(write_still=True)
