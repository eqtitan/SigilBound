import numpy as np
from PIL import Image,ImageDraw
from lib import *
YPX=[0,75,175,200,280,430,520,555,700,835,1000];YM=[1.525,1.475,1.412,1.39,1.335,1.225,1.155,1.13,1.02,.905,.80]
HY=[.80,.86,.92,.98,1.04,1.10,1.13,1.16,1.19,1.22,1.25,1.31,1.37,1.40,1.43,1.6];HW=[.186,.189,.186,.179,.164,.147,.136,.119,.107,.099,.101,.116,.129,.134,.147,.157]
PY=[0,75,150,200,250,280,350,430,500,555,600,700,780,835,1000];PW=[275,268,270,240,238,225,195,172,205,233,250,278,293,300,305]
S=2
def poly(front):
    im=Image.new('L',(700*S,1100*S));d=ImageDraw.Draw(im);D=lambda P,c:d.polygon([(x*S,y*S) for x,y in P],fill=c)
    def curve(P,n=12):
        from scipy.interpolate import PchipInterpolator,splprep,splev
        P=np.array(P,float);t=np.r_[0,np.cumsum(np.linalg.norm(np.diff(P,axis=0),axis=1))];f=PchipInterpolator(t,P,axis=0);return [tuple(q) for q in f(np.linspace(0,t[-1],n*len(P)))]
    if front:
        top=curve([(0,176),(28,152),(62,122),(105,95),(150,74)])+curve([(150,74),(185,96),(220,128),(270,152),(400,158)])
        low=curve([(400,556),(233,556),(170,640),(112,725),(66,797),(38,826),(16,838),(0,840)])
        D([(0,176)]+top+[(400,158)]+low+[(0,840)],255)
        hole=curve([(400,428),(176,428),(152,482),(134,530),(121,563)])+[(146,545)]+curve([(146,545),(126,592),(113,640),(103,697)])+curve([(103,697),(130,648),(163,585),(198,502),(400,500)])
        D(hole,0)
    else:
        top=curve([(0,262),(60,250),(140,205),(220,162),(400,158)]);low=curve([(400,556),(233,556),(205,650),(160,750),(90,835),(30,900),(0,910)])
        D(top+low+[(0,910)],255);D(curve([(400,428),(176,428),(150,455),(140,470),(160,490),(198,502),(400,500)]),0)
    a=np.asarray(im)>127;import scipy.ndimage as n;return (n.distance_transform_edt(a)-n.distance_transform_edt(~a)).astype('f4')/S*.00068
SD=[poly(1),poly(0)]
def upx(P): 
    y=np.interp(P[:,1],YM[::-1],YPX[::-1]);u=np.abs(P[:,0])/np.interp(P[:,1],HY,HW);return u*np.interp(y,PY,PW),y
def body_f(P,zmid=-.012):
    x,y=upx(P);f=[map_coordinates(s,[y*S,x*S],order=1,mode='nearest') for s in SD];zc=np.interp(P[:,1],[.9,1.05,1.22,1.4,1.5],[-.03,-.03,.012,.0,-.03]);k=sm(-.012,.012,P[:,2]-zc);return f[0]*k+f[1]*(1-k)
ARM=(1.489,-.056)
def glove_f(P):
    a=np.arctan2(P[:,1]-ARM[0],P[:,2]-ARM[1]);return np.abs(P[:,0])-(.262-.020*np.cos(a-.6)**2*np.sign(np.cos(a-.6)))
def boot_f(P):
    lx=np.interp(P[:,1],[.07,.57,1.],[.114,.114,.105]);lz=np.interp(P[:,1],[.07,.57,1.],[-.07,-.034,-.03]);a=np.degrees(np.arctan2(np.abs(P[:,2]-lz),(np.abs(P[:,0])-lx)))   # 0 outer side, 180 inner
    top=np.interp(a,[0,8,30,60,90,130,180],[.962,.945,.892,.835,.795,.760,.745]);return (top-P[:,1])*.72
def fields(P,arm,leg):
    """signed distance into the suit, metres: >0 suit"""
    f=np.where(arm,-1.,body_f(P));g=np.where(arm,glove_f(P),-1.);b=np.where((P[:,1]<1.0)&~arm,boot_f(P),-1.);return f,g,b
