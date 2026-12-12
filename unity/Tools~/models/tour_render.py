"""Every clip frame of a hero at the game's own tour camera and shot size (L329, Obrecht pass 2).

The offline 8/10 that missed Obrecht's shoulder slab judged motion_strip frames, where the slab was a tenth of its tour size.
This renders each tour frame (time (k + 0.5) / 6) where the game's camera put it: the build's SBOBJ dump gives the camera
and the hero's world transform (the GLB's Sword_Idle pose fits the dump to 0.3 mm), and dump_relight.py's fit puts the
screen onto the 720 px shot. Per clip it writes one image, 6 frames wide and 3 rows: the real shot, the old maps offline,
the new maps (the shipped albedo and AO) offline. The light is a flat key plus AO, so it is a check for paint and shape,
not for the game's shading.
    python tour_render.py back|front CLIP,CLIP,... OUTDIR SMOKE_DIR ALBEDO_OLD AO_OLD [SCALE,TX,TY]
Only Obrecht's dump is written (ShotsMode: morwenna, obrecht); the clip aliases below are his (HeroAnim ClipOverride).
"""
import sys, glob, os, subprocess, numpy as np
from PIL import Image
def load_bin(p):
    b=open(p,'rb').read(); nv,n,nt,mt=np.frombuffer(b[:16],np.int32)
    o=16; poses=np.frombuffer(b[o:o+n*nv*12],np.float32).reshape(n,nv,3).astype(float); o+=n*nv*12
    I=np.frombuffer(b[o:o+nt*12],np.int32).reshape(nt,3); o+=nt*12
    UV=np.frombuffer(b[o:o+nv*8],np.float32).reshape(nv,2).astype(float)
    return poses,I,UV
def load_dump(p):
    V=[];cam=None
    for l in open(p):
        if l.startswith('v '): V.append([float(x) for x in l.split()[1:4]])
        elif l.startswith('# cam'): cam=l.split()
    return np.array(V),cam
def umeyama(A,B):   # B ~ s R A + t (R may reflect)
    ma,mb=A.mean(0),B.mean(0); a,b=A-ma,B-mb
    U,S,Vt=np.linalg.svd(b.T@a/len(A)); R=U@Vt; s=S.sum()/(a**2).sum(1).mean()
    return s,R,mb-s*R@ma
M=os.path.dirname(os.path.abspath(__file__))
view,clips,out,SMOKE,ALB_OLD,AO_OLD=sys.argv[1],sys.argv[2].split(','),sys.argv[3],sys.argv[4],sys.argv[5],sys.argv[6]; os.makedirs(out,exist_ok=True)
SC,TX,TY=(float(x) for x in (sys.argv[7] if len(sys.argv)>7 else '1.455,-162,-270').split(','))   # dump_relight.py's fit
W,H=1280,720
V0,cam=load_dump(f'{SMOKE}/obj-obrecht-{view}-Sword_Idle-0.obj')
ALIAS={'Run':'Walk_Loop'}   # HeroAnim ClipOverride for obrecht
specs=['Sword_Idle:0.0833']+[f'{ALIAS.get(c,c)}:{(k+0.5)/6:.4f}' for c in clips for k in range(6)]
subprocess.run(['node',f'{M}/tour_poses.mjs',f'{M}/heroes_hd/SB_Hero_obrecht_HD.glb',f'{out}/p.bin',*specs],check=True,capture_output=True)
poses,I,UV=load_bin(f'{out}/p.bin'); s,R,t=umeyama(poses[0],V0)
c=np.array(cam[3:6],float);fw=np.array(cam[7:10],float);up=np.array(cam[11:14],float);fov=float(cam[15]);asp=float(cam[17])
fw/=np.linalg.norm(fw); rt=np.cross(up,fw); rt/=np.linalg.norm(rt); up=np.cross(fw,rt); tf=np.tan(np.radians(fov)/2)
Lw=np.array([0.01,0.91,-0.41]); Lw/=np.linalg.norm(Lw)
tex={k:np.asarray(Image.open(p).convert('RGB')).astype(float) for k,p in (('alb_old',ALB_OLD),('alb_new',f'{M}/heroes_hd/SB_Hero_obrecht_HD_albedo.jpg'),('ao_old',AO_OLD),('ao_new',f'{M}/heroes_hd/SB_Hero_obrecht_HD_ao.jpg'))}
def render(P):
    V=s*P@R.T+t; d=V-c; z=d@fw
    px=((d@rt)/(z*tf*asp)*0.5+0.5)*W; py=(0.5-(d@up)/(z*tf)*0.5)*H
    zb=np.full((H,W),np.inf); uvb=np.full((H,W,2),np.nan); sh=np.zeros((H,W))
    n=np.cross(V[I[:,1]]-V[I[:,0]],V[I[:,2]]-V[I[:,0]]); n/=np.linalg.norm(n,axis=1,keepdims=True)+1e-12
    n=-n   # the mirror (det -1) turns glTF's counter-clockwise fronts round
    front=(n*(V[I].mean(1)-c)).sum(1)<0
    for f in np.where(front)[0]:
        vi=I[f]; xs,ys,zs=px[vi],py[vi],z[vi]
        if (zs<=0).any(): continue
        x0,x1=int(max(0,np.floor(xs.min()))),int(min(W-1,np.ceil(xs.max()))); y0,y1=int(max(0,np.floor(ys.min()))),int(min(H-1,np.ceil(ys.max())))
        if x0>x1 or y0>y1: continue
        den=(ys[1]-ys[2])*(xs[0]-xs[2])+(xs[2]-xs[1])*(ys[0]-ys[2])
        if abs(den)<1e-12: continue
        gx,gy=np.meshgrid(np.arange(x0,x1+1)+0.5,np.arange(y0,y1+1)+0.5)
        a=((ys[1]-ys[2])*(gx-xs[2])+(xs[2]-xs[1])*(gy-ys[2]))/den; b=((ys[2]-ys[0])*(gx-xs[2])+(xs[0]-xs[2])*(gy-ys[2]))/den; g=1-a-b
        m=(a>=0)&(b>=0)&(g>=0)
        if not m.any(): continue
        iz=a/zs[0]+b/zs[1]+g/zs[2]; yy,xx,zm=gy[m].astype(int),gx[m].astype(int),1/iz[m]
        ok=zm<zb[yy,xx]
        if not ok.any(): continue
        yy,xx=yy[ok],xx[ok]; aa,bb,gg,izm=a[m][ok],b[m][ok],g[m][ok],iz[m][ok]
        uv=(np.outer(aa/zs[0],UV[vi[0]])+np.outer(bb/zs[1],UV[vi[1]])+np.outer(gg/zs[2],UV[vi[2]]))/izm[:,None]
        uvb[yy,xx]=uv; zb[yy,xx]=zm[ok]; sh[yy,xx]=0.38+0.62*max(0,n[f]@Lw)
    yy,xx=np.mgrid[0:720,0:720]
    sy=np.clip(((yy-TY)/SC).astype(int),0,H-1); sx=np.clip(((xx-TX)/SC+280).astype(int),0,W-1)
    return uvb[sy,sx],sh[sy,sx]
def paint(uvb,sh,alb,ao):
    A=tex[alb]; O=tex[ao]; h,w=A.shape[:2]; ok=~np.isnan(uvb[...,0]); img=np.zeros(uvb.shape[:2]+(3,)); img[:]=(43,36,32)
    u=np.mod(uvb[ok],1); tx=np.clip((u[:,0]*w).astype(int),0,w-1); ty=np.clip((u[:,1]*h).astype(int),0,h-1)
    oh,ow=O.shape[:2]; ox=np.clip((u[:,0]*ow).astype(int),0,ow-1); oy=np.clip((u[:,1]*oh).astype(int),0,oh-1)
    img[ok]=A[ty,tx]*(O[oy,ox,:1]/255.0)*sh[ok][:,None]*1.15
    return img.clip(0,255).astype(np.uint8)
for ci,cl in enumerate(clips):
    rows=[]
    for which in ('old','new'):
        row=[]
        for k in range(6):
            uvb,sh=render(poses[1+ci*6+k]); row.append(paint(uvb,sh,'alb_'+which,'ao_'+which))
        rows.append(np.concatenate(row,1))
    real=[]
    for k in range(6):
        g=glob.glob(f'{SMOKE}/*-clip-obrecht-{view}-{cl}-{k}.jpg'); real.append(np.asarray(Image.open(g[0]).convert('RGB')) if g else np.zeros((720,720,3),np.uint8))
    Image.fromarray(np.concatenate([np.concatenate(real,1)]+rows,0)).save(f'{out}/{view}_{cl}.jpg',quality=85)
    print('done',view,cl,flush=True)
