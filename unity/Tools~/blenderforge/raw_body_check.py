"""Raw image-to-3D body, before any work: gaps between arms and ribs by height, and a picture from six sides (regen worker A, 2026-12-11).

    blender -b --python raw_body_check.py -- BODY.glb OUT.png     (heights for a 1.70 m body; one span = arms and trunk are one solid there)
"""
import bpy,sys,numpy as np
from PIL import Image
g,out=sys.argv[sys.argv.index("--")+1:]
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=g)
o=max((o for o in bpy.data.objects if o.type=="MESH"),key=lambda o:len(o.data.polygons));M=o.matrix_world;me=o.data;me.calc_loop_triangles()
V=np.array([M@v.co for v in me.vertices]);V[:,2]-=V[:,2].min();s=1.7/V[:,2].max();V*=s;V=V[:,[1,0,2]]*np.array([1,-1,1]) if np.ptp(V[:,1])>np.ptp(V[:,0]) else V;T=np.array([t.vertices for t in me.loop_triangles])
print("tris",len(T),"width",np.ptp(V[:,0]).round(2),"depth",np.ptp(V[:,1]).round(2))
def slice_(z):
    S=[]
    for t in T[(V[T][:,:,2].min(1)<z)&(V[T][:,:,2].max(1)>z)]:
        p=[]
        for i in range(3):
            a,b=V[t[i]],V[t[(i+1)%3]]
            if (a[2]<z)!=(b[2]<z): f=(z-a[2])/(b[2]-a[2]);p.append((a+(b-a)*f)[:2])
        if len(p)==2:S.append(p)
    return np.array(S)
for z in np.arange(1.0,1.48,.03):
    S=slice_(z);n=400;g_=np.zeros((n,n*2),bool)
    # solid spans along x: union over y of scanline fill
    from PIL import ImageDraw
    im=Image.new("1",(800,400));d=ImageDraw.Draw(im)
    for a,b in S:d.line([(a[0]*500+400,a[1]*500+200),(b[0]*500+400,b[1]*500+200)],fill=1,width=1)
    r=np.asarray(im).any(0).astype(int);x=np.flatnonzero(np.diff(np.r_[0,r,0]));R=[((x[i]-400)/5,(x[i+1]-400)/5) for i in range(0,len(x),2)]
    print("z %.2f"%z," | ".join("%.0f..%.0f"%q for q in R),"gaps cm",[round(R[i+1][0]-R[i][1],1) for i in range(len(R)-1)])

from PIL import ImageDraw
im=next(i for i in bpy.data.images if i.size[0]>0);W,H=im.size;px=np.array(im.pixels[:]).reshape(H,W,-1)[...,:3]
uv=me.uv_layers.active.data;U=np.array([[uv[l].uv[:] for l in t.loops] for t in me.loop_triangles]).mean(1)
C=px[(U[:,1]%1*(H-1)).astype(int),(U[:,0]%1*(W-1)).astype(int)]
S=620;sheet=Image.new("RGB",(S*4,S*2),(235,235,235))
def view(az,el,ctr,half,ox,oy):
    a,e=np.radians(az),np.radians(el);R=np.array([np.cos(a),np.sin(a),0]);F=np.array([-np.sin(a)*np.cos(e),np.cos(a)*np.cos(e),-np.sin(e)]);Up=np.cross(R,F)
    P=V-np.array(ctr);q=np.c_[P@R,P@Up,P@F];tri=q[T];n=np.cross((V[T][:,1]-V[T][:,0]),(V[T][:,2]-V[T][:,0]));n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-9
    t=Image.new("RGB",(S*2,S*2),(235,235,235));d=ImageDraw.Draw(t);sh=.55+.55*np.clip(n@(-F*.8+Up*.5),0,1)
    flip=np.sign(np.linalg.det(M.to_3x3()))
    for k in np.argsort(-tri[:,:,2].mean(1)):
        p=[(S+x/half*S,S-y/half*S) for x,y in tri[k][:,:2]];d.polygon(p,fill=tuple(int(v) for v in np.clip(C[k]**.9*sh[k]*1.5,0,1)*255))
    sheet.paste(t.resize((S,S),Image.LANCZOS),(ox*S,oy*S))
front=-1 if V[np.abs(V[:,2]-.04)<.04][:,1].min()<-V[np.abs(V[:,2]-.04)<.04][:,1].max() else 1
b=0 if front<0 else 180
for i,az in enumerate((0,45,90,180)):view(b+az,0,(0,0,.85),.95,i,0)
view(b,0,(0,0,1.25),.45,0,1);view(b+180,0,(0,0,1.25),.45,1,1);view(b,-35,(.2,0,1.25),.3,2,1);view(b,0,(0,-.0,1.55),.2,3,1)
sheet.save(out)
