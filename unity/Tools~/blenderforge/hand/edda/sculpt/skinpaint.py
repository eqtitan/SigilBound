import numpy as np
from geolib import gs,sm,fbm,segd
KH=.000444
def frame(b):
    """head picture pixels -> her face: centred on the eyes"""
    B=b['V'];ez=B[[6799,7770],2].mean();return (lambda px:(px-514)*KH),(lambda py:ez+(381-py)*KH)
SCAR=[[(578,250),(588,272),(597,300),(612,322)],[(612,322),(609,338),(604,356)],[(598,416),(620,440),(632,466),(640,490),(647,520)]]
def hairline(y,ez):   # y depth -> height of the hairline, read off the front and side head pictures
    return ez+np.interp(y,[-.118,-.110,-.100,-.088,-.082,-.077,-.069,-.060,-.048,-.022,.0,.02,.05,.09],[.071,.068,.065,.059,.050,.036,.021,.010,.003,-.002,-.012,-.030,-.050,-.075])
def skin_attrs(V,N,b):
    B=b['V'];eo,ei,lt,lb=[B[k] for k in(6799,7770,11465,6828)];mc,ut,l2,ml,nt,ch=[B[k] for k in(10403,466,492,493,302,5171)];ez=(eo[2]+ei[2])/2
    X=V[:,0];x=np.abs(X);y,z=V[:,1],V[:,2];f=(y<-.045)&(z>1.47);t=np.clip(x/mc[0],0,1)
    zu=ut[2]+(mc[2]-ut[2])*t**1.5+.0012*gs(x-.006,.004);zl=l2[2]+(mc[2]-l2[2])*t**2.2;lip=sm(-.0010,.0010,zu-z)*sm(-.0012,.0012,z-zl)*sm(1.06,.97,x/mc[0])*f
    red=.36*gs(np.hypot(x-.043,(z-nt[2]-.004)*1.2),.022)*f+.55*gs(np.hypot(x,z-nt[2]),.015)*f+.18*gs(np.hypot(x-.036,z-ez+.012),.014)*f+.15*sm(.2,.6,fbm(X*30,y*30,z*30,3,2))+.3*((x>.070)&(z<ez+.01)&(np.abs(y-.0)<.04))
    ex=np.array([ei[[0,2]],(ei*.5+lt*.5)[[0,2]]+[0,.0012],lt[[0,2]],(eo*.5+lt*.5)[[0,2]]+[0,.0010],eo[[0,2]],(eo*.5+lb*.5)[[0,2]]-[0,.0008],lb[[0,2]],ei[[0,2]]]);d,_=segd(x,z,ex);dark=(.85*gs(d,.0019)+.30*gs(np.hypot((x-lt[0])*.6,z-lt[2]-.005),.007))*f
    dark=np.maximum(dark,.6*gs(np.hypot(x-.009,z-nt[2]+.0085),.0036)*f*(N[:,2]<-.25));dark=np.maximum(dark,.65*gs(z-(ml[2]+(mc[2]-ml[2])*t**2),.0012)*(x<mc[0])*f)
    fx,fz=frame(b);sc=np.zeros(len(V))
    for s,k in zip(SCAR,(.9,.35,1.)): d,_=segd(X,z,[(fx(p),fz(q)) for p,q in s]);sc=np.maximum(sc,k*gs(d,.0011)*(y<-.03))
    
    line=hairline(y,ez)+.004*fbm(X*60,y*60,z*30,2,5);s_=sm(-.003,.010,z-line)*(z>1.50)*sm(.055,.040,np.hypot((y+.002)*1.1,z-ez+.020)*(x>.066)+.06*(x<=.066)*0+.0) if 0 else sm(-.003,.010,z-line)*(z>1.50)*np.where(x>.078,sm(ez+.004,ez+.014,z),1)
    return V,dict(lip=lip*.8,red=np.clip(red,0,1),dark=np.clip(dark,0,1),scalp=s_,scar=sc)
