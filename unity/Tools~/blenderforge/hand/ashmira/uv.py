import base,numpy as np; from PIL import Image,ImageDraw
import clemence_head as ch
b=base.bt.Body('Female');p=b.parts[2];U=ch.uv_of(b,2);dom=np.array(b.jn)[p['J'][np.arange(len(p['V'])),p['W'].argmax(1)]]
im=Image.new('RGB',(1000,1000));d=ImageDraw.Draw(im);k=sorted(set(dom));rg=np.random.default_rng(1).integers(60,255,(len(k),3));
def reg(n): return base.bt.region(n)
for f in p['F']: d.polygon([tuple(x) for x in (U[f]*1000)],outline=[(255,80,80),(80,255,80),(80,80,255),(255,255,80),(80,255,255),(255,80,255)][reg(dom[f[0]])])
im.save('t.jpg'); c=base.g.components(p['F'],np.arange(len(p['V'])));print(len(set(c)),'uv islands',len(np.unique(p['V'].round(5),axis=0)))
c=base.g.components(p['F'],base.g.weld(p['V']));print(np.bincount(c)[:10])
