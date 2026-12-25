import numpy as np,base
AZ=[-75,-60,-45,-30,-15,0,15,30,45,60,75];UP=[-22,-19,-11,-4,2,9,12.5,15.5,14,14,10];LO=[-22,-22,-30,-31,-31,-31,-28,-23,-17,-9,2]
def fit(b):
    V=b['V'].copy();e,_=b['eyes']
    for sd in(1,-1):
        q=e[e[:,0]*sd>0];c=base.ff.least_squares(lambda t:np.linalg.norm(q-t[:3],axis=1)-t[3],[*q.mean(0),.016]).x
        d=V-c[:3];r=np.linalg.norm(d,axis=1);k=(r<c[3]+.0009)&(d[:,2]>0)&(r>.004);az=np.degrees(np.arctan2(d[:,0]*sd,d[:,2]));el=np.degrees(np.arcsin(np.clip(d[:,1]/np.maximum(r,1e-9),-1,1)));op=k&(el<np.interp(az,AZ,UP)-2.)&(el>np.interp(az,AZ,LO)+2.5)&(np.abs(az)<62);V[k]=c[:3]+d[k]/r[k][:,None]*(c[3]+.0009);deep=k&(r<c[3]-.0014)&(np.abs(az)<74);op=op|deep;V[op]=c[:3]+d[op]/r[op][:,None]*(c[3]-.0030)   # skin of the socket that lies in the opening goes behind the ball
    lm=b['lm'];yl=lm['lipline'][1]+(lm['mouth_l'][1]-lm['lipline'][1])*np.clip(V[:,0]/lm['mouth_l'][0],-1,1)**2;d=V[:,1]-yl;w=np.clip(1-(V[:,0]/lm['mouth_l'][0])**2,0,1)**.5*(V[:,2]>.055)*(np.abs(V[:,0])<lm['mouth_l'][0])
    V[:,1]+=w*np.where(d>0,-.0011*np.exp(-(d/.003)**2),.0009*np.exp(-(d/.003)**2))
    return V
