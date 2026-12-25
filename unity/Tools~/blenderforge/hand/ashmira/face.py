import numpy as np;from PIL import Image;from lib import *;import base
from scipy.interpolate import RBFInterpolator
def clean():
    """the close-up painting without its hair and horns: skin grown over them"""
    a=np.asarray(Image.open(base.SRC+'/closeup/face_paint.png').convert('RGB'),float);h,w,_=a.shape;yy,xx=np.mgrid[:h,:w];r,g,b=np.moveaxis(a,-1,0)
    inner=((xx-505)/205)**2+((yy-400)/245)**2<1
    bad=((b>r*.72)&~(inner&(yy>225)))|((g>r*.52)&~inner)|(yy>672)
    x=np.abs(xx-505);bad|=(x>np.interp(yy,[0,60,120,170,215,300,430,500,560,610,650,668],[10,38,78,112,222,240,238,222,185,132,70,10]))
    bad=gaussian_filter(bad.astype(float),5)>.12
    out=a.copy();out[bad]=0;w0=(~bad).astype(float)
    fill=np.zeros_like(a);W=np.zeros((h,w))
    for s in(8,16,32,64,128):
        ws=gaussian_filter(w0,s);q=np.stack([gaussian_filter(out[...,c]*w0,s) for c in range(3)],-1)/np.maximum(ws,1e-6)[...,None];k=np.clip(ws*8,0,1)*(1-W);fill+=q*k[...,None];W+=k
    fill/=np.maximum(W,1e-6)[...,None];m=gaussian_filter(bad.astype(float),6)[...,None];return a*(1-m)*(1-bad[...,None])+fill*np.where(bad[...,None],1,m), ~bad
class Proj:
    def __init__(s,b):
        s.b=b;s.img,s.ok=clean();lm=b['lm'];n=[k for k in lm if k in base.CARD and not k.startswith('brow')];px=s.px0(np.array([lm[k] for k in n]));T=np.array([base.CARD[k] for k in n],float)
        an=np.array([(505,-60),(180,60),(830,60),(200,480),(810,480),(300,720),(710,720),(505,760),(505,120),(330,120),(680,120),(270,400),(740,400)],float);s.f=RBFInterpolator(np.r_[px,an],np.r_[T-px,0*an],kernel='thin_plate_spline',smoothing=.5);print('paint warp px',np.abs(T-px).mean(0),np.abs(T-px).max(0))
    def px0(s,P): return base.ff.project(s.b['cam'],np.c_[P,np.ones(len(P))]@s.b['A'])
    def px(s,P):
        q=s.px0(P)
        if len(q)<2000:return q+s.f(q)
        g=np.stack(np.meshgrid(np.arange(-100,1130,12.),np.arange(-100,900,12.)),-1);d=s.f(g.reshape(-1,2)).reshape(g.shape);c=[(q[:,1]+100)/12,(q[:,0]+100)/12];return q+np.stack([map_coordinates(d[...,k],c,order=1,mode='nearest') for k in(0,1)],1)
if __name__=='__main__':Image.fromarray(clean()[0].clip(0,255).astype('u1')).save('t.jpg')
