"""Gloam Barrowgate, after i3d_prep: turn the cleaned TRELLIS body to face -Y and deepen the hunch to round 4 (head/hood lower and
forward between the plates, upper back swelled). Used as: bpyenv/bin/python gloam_hunch.py -- gloam_clean.blend gloam_hunch.blend 0.12 0.10 0.06
-- IN.blend OUT.blend DY DZ  (head shift forward/down, metres)"""
import bpy, sys, math
from mathutils import Vector, Matrix
a=sys.argv[sys.argv.index('--')+1:]; IN,OUT=a[0],a[1]; DY,DZ=float(a[2]),float(a[3]); HB=float(a[4]) if len(a)>4 else 0.0
bpy.ops.wm.open_mainfile(filepath=IN)
o=bpy.data.objects['Body']; me=o.data
R=Matrix.Rotation(math.radians(-90),3,'Z')   # +X front -> -Y front
for v in me.vertices: v.co=R@v.co
xs=[v.co.x for v in me.vertices]; ys=[v.co.y for v in me.vertices]
cx=(min(xs)+max(xs))/2; cy=(min(ys)+max(ys))/2
def ss(e0,e1,x):
    t=max(0.0,min(1.0,(x-e0)/(e1-e0))); return t*t*(3-2*t)
for v in me.vertices:
    p=v.co; p.x-=cx; p.y-=cy
    if DY or DZ:
        r=math.hypot(p.x, (p.y+0.05)*0.8)
        w=ss(1.36,1.52,p.z)*(1-ss(0.20,0.30,r))
        p.y-=DY*w; p.z-=DZ*w
        # rounded back: the upper back swells out behind the shoulder plates
        wb=ss(1.10,1.40,p.z)*(1-ss(1.62,1.78,p.z))*(1-ss(0.18,0.34,abs(p.x)))*ss(0.02,0.14,p.y)
        p.y+=HB*wb; p.z+=HB*0.4*wb
me.update()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('[hunch] ok', [round(min(v.co[i] for v in me.vertices),3) for i in range(3)], [round(max(v.co[i] for v in me.vertices),3) for i in range(3)])
