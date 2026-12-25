import numpy as np,pickle,base,geo_lids
b=pickle.load(open('body.pkl','rb'));lm=b['lm'];sm=lambda a,b_,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b_-a),0,1))
E=[]
for sd in(1,-1):
    e=b['eyes'][0];q=e[e[:,0]*sd>0];E.append(base.ff.least_squares(lambda t:np.linalg.norm(q-t[:3],axis=1)-t[3],[*q.mean(0),.016]).x)
AZ=[-75,-60,-45,-30,-15,0,15,30,45,60,75];UP=[-22,-19,-11,-4,2,9,12.5,15.5,14,14,10];LO=[-22,-22,-30,-31,-31,-31,-28,-23,-17,-9,2]
def blink(p):
    V=p['V'];D=np.zeros_like(V)
    if p['name'] not in('body','lash'):return D
    for sd,c in zip((1,-1),E):
        d=(V-c[:3])*[sd,1,1];r=np.linalg.norm(d,axis=1);az=np.degrees(np.arctan2(d[:,0],d[:,2]));el=np.degrees(np.arcsin(np.clip(d[:,1]/np.maximum(r,1e-9),-1,1)));u=np.interp(az,AZ,UP);l=np.interp(az,AZ,LO);k=(r<c[3]+.012)&(d[:,2]>0)&(np.abs(az)<75)&(el>(u+l)/2)
        if p['name']=='lash':k=V[:,0]*sd>0
        f=sm(34,1,el-u)*sm(c[3]+.012,c[3]+.005,r)*sm(75,62,np.abs(az));f=np.where(p['name']=='lash',1.,f);el2=np.radians(el-(u-l+1.2)*f);r2=np.where(p['name']=='lash',r,np.maximum(r,c[3]+.0012));h=np.cos(el2)*r2;Q=np.stack([h*np.sin(np.radians(az)),np.sin(el2)*r2,h*np.cos(np.radians(az))],1);D[k]=((Q-d)*[sd,1,1])[k]
    return D
def smile(p):
    V=p['V'];D=np.zeros_like(V)
    if p['name']!='body':return D
    for sd,s in((1,'_l'),(-1,'_r')):
        c=np.asarray(lm['mouth'+s])[:2];w=np.exp(-(((V[:,0]-c[0])/.013)**2+((V[:,1]-c[1])/.012)**2))*(V[:,2]>.03);D+=w[:,None]*np.array([sd*.0035,.0045,-.0015])
        w=np.exp(-(((V[:,0]-c[0]-sd*.010)/.016)**2+((V[:,1]-c[1]-.030)/.014)**2))*(V[:,2]>.03);D+=w[:,None]*np.array([0,.0015,.0015])
    return D

def jaw(p):
    """the lower jaw turns about the hinge under the ears; the pocket behind the lips opens with it"""
    V=p['V'];D=np.zeros_like(V);nme=p['name']
    if nme=='teeth_up':D[:,1]=-.0022;D[:,2]=.0205      # shut lips hide the teeth: they sit back and come forward as she opens
    if nme not in('body','teeth_low','tongue'):return D
    x,y,z=V.T;ax=np.abs(x);mo=lm['mouth_l'];s=np.clip(ax/mo[0],0,1.6);yl=lm['lipline'][1]+(mo[1]-lm['lipline'][1])*np.clip(s,0,1)**2-.0003
    if nme=='body':
        dU,dL=lipdist(V,p['F'],p['N'],s,yl);q=np.interp(s,[0,.55,.85,1.05,1.6],[.007,.009,.020,.028,.024]);w=sm(-q,q,dU-dL)
        w=w*sm(-.012,.022,z)*sm(1.590,1.612,y+np.clip(z-.02,0,.05)*.55)*(1-W0(p))
    else:w=np.full(len(V),1. if nme!='tongue' else .92)
    h=np.array([0,1.700,.004]);a=np.radians(17)*w;d=V-h;c,s_=np.cos(a),np.sin(a);D[:,1]=d[:,1]*c-d[:,2]*s_-d[:,1];D[:,2]=d[:,1]*s_+d[:,2]*c-d[:,2]
    if nme!='body':D[:,2]+=.0205 if nme=='teeth_low' else .010
    if nme=='body':
        lift=(1-w)*sm(1.,.5,s)*np.exp(-((y-yl)/.0075)**2)*(z>.058);pk=lift*sm(.0855,.0815,z);D[:,1]+=.0020*lift+.0045*pk      # the upper lip rises a little, the roof of the pocket more, so the teeth show
    return D
def W0(p):
    """share of the neck and body bones: they stay"""
    w=np.asarray(p['W'],float);return 1-np.clip(w[:,b['jn'].index('Head')],0,1)

def lipdist(V,F,N,s,yl):
    """how far each point is, along the skin, from the front of the upper and of the lower lip: the two only meet behind the teeth"""
    from scipy.sparse import coo_matrix;from scipy.sparse.csgraph import dijkstra
    _,f,i=np.unique(V.round(5),axis=0,return_index=True,return_inverse=True);i=i.ravel();P=V[f];G=i[F];e=np.unique(np.sort(np.r_[G[:,[0,1]],G[:,[1,2]],G[:,[2,0]]],1),axis=0);e=e[(P[e][:,:,1]>1.55).all(1)&(np.abs(P[e][:,:,0])<.09).all(1)];L=np.linalg.norm(P[e[:,0]]-P[e[:,1]],axis=1)+1e-7;A=coo_matrix((L,(e[:,0],e[:,1])),shape=(len(P),)*2).tocsr();y=P[:,1];fr=(N[f][:,2]>.55)&(P[:,2]>.075)&(s[f]<.85);o=[]
    for q in((y>yl[f]+.0035)&(y<yl[f]+.0065),(y<yl[f]-.0045)&(y>yl[f]-.0085)):d=dijkstra(A,directed=False,indices=np.where(fr&q)[0],min_only=True);o.append(np.where(np.isfinite(d),d,.2)[i])
    return o
