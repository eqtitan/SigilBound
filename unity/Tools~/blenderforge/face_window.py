"""Which faces fill a window of an offline face-ID render, with their dominant bone, atlas u and paint tone (L338).

    FACEID=1 SIZE=900 node vfid.mjs ROOT HERO GLB fid CLIP     (vpt.mjs pointed at a copy of gear_sim.mjs whose render(),
    when FACEID is set, skips the background fill and writes img = face index + 1 as R | G<<8 | B<<16 instead of the shaded colour)
    python face_window.py BLENDERFORGE_DIR SRC_HD.glb X0 Y0 X1 Y1   (reads fid/<hero>-Interact.png; pixel window on the sheet)

Faces whose u lies in the re-skin column (>= 1536/1792 for Obrecht) are already new stone; the rest are old atlas.
"""
import sys, numpy as np, collections
from PIL import Image
sys.path.insert(0, sys.argv[1]); import glb_io as G
src=sys.argv[2]; x0,y0,x1,y1=map(int,sys.argv[3:7])
h=G.Hero(src); jn=h.jnames; V,F,UV,J,W=h.V,h.F,h.UV,h.J,h.W
dom=np.array([jn[J[i][np.argmax(W[i])]] for i in range(len(V))])
alb=np.asarray(Image.open(src[:-4]+'_albedo.jpg').convert('L'),float); H,Wd=alb.shape
im=np.asarray(Image.open('fid/obrecht-Interact.png').convert('RGB'),np.int64)[y0:y1,x0:x1]
fid=(im[...,0]|(im[...,1]<<8)|(im[...,2]<<16))-1
cnt=collections.Counter(fid[(fid>=0)&(fid<len(F))].ravel().tolist())
print('faces in window',len(cnt),'(glb faces',len(F),')')
rows=[]
for f,n in cnt.items():
  uv=UV[F[f]]; c=uv.mean(0); lum=alb[min(H-1,int(c[1]*H)),min(Wd-1,int(c[0]*Wd))]
  b=collections.Counter(dom[F[f]].tolist()).most_common(1)[0][0]
  rows.append((n,f,b,round(float(c[0]),3),round(lum)))
newcol=sum(n for n,f,b,u,l in rows if u>=1536/1792)
print('pixels in new column',newcol,'of',sum(r[0] for r in rows))
by=collections.defaultdict(int)
for n,f,b,u,l in rows:
  if u<1536/1792: by[b]+=n
print('old-atlas pixels by bone',dict(sorted(by.items(),key=lambda x:-x[1])))
for r in sorted(rows,reverse=True)[:25]:
  if r[3]<1536/1792: print(r)
