"""Remove the soft floor shadow a cut-out keeps under the feet (cutout.py stops at it): drop light, low-saturation pixels below
y0 that connect to the background. python3 shadowcut.py IN.png OUT.png Y0 VMIN SATMAX  (env KEEP="x0,x1,ymax;..." protects boxes)"""
import sys, numpy as np
from PIL import Image, ImageFilter
src,dst,y0,vmin,smax=sys.argv[1],sys.argv[2],int(sys.argv[3]),float(sys.argv[4]),float(sys.argv[5])
im=Image.open(src).convert('RGBA'); a=np.asarray(im).astype(float)
rgb=a[...,:3]; mx=rgb.max(-1); mn=rgb.min(-1); sat=(mx-mn)/np.maximum(mx,1)
kill=(mx>vmin)&(sat<smax); kill[:y0]=False
import os
for r in os.environ.get('KEEP','').split(';'):
    if r: x0,x1,y1=map(int,r.split(',')); kill[:y1,x0:x1]=False
from PIL import ImageDraw
bgm=a[...,3]<128
m=Image.fromarray(((kill|bgm)*255).astype(np.uint8)).copy()
for c in [(0,0),(m.size[0]-1,m.size[1]-1),(0,m.size[1]-1),(m.size[0]-1,0)]:
    ImageDraw.floodfill(m,c,128)
kill=(np.asarray(m)==128)&kill
al=a[...,3].copy(); al[kill]=0
al=np.asarray(Image.fromarray(al.astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3)))
out=np.dstack([rgb,al]).astype(np.uint8); Image.fromarray(out,'RGBA').save(dst)
bg=Image.new('RGB',im.size,(255,0,255)); bg.paste(Image.fromarray(out,'RGBA'),mask=Image.fromarray(al)); bg.resize((512,512)).save(dst.replace('.png','_chk.png'))
