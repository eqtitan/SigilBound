"""textured look at the exported model: python see.py DIR OUT.jpg [face|rest|Clip:u ...]   (normal map, plain light, back faces culled as in the game)"""
from lib import *
from PIL import Image
D=sys.argv[1];h=g.Hero(D+'/SB_Hero_edda_HD.glb')
T=lambda n:np.asarray(Image.open(D+f'/SB_Hero_edda_HD_{n}.png').convert('RGB'),'f4')/255
al,no,ma=T('albedo'),T('normal')*2-1,T('mat')
nz=lambda a:a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-9)
def shot(V,N,az,el=8,w=560,hh=900,c=(0,.92,0),span=1.95,ss=2):
    w,hh=w*ss,hh*ss;a,e=np.radians(az),np.radians(el);d=np.array([np.sin(a)*np.cos(e),np.sin(e),np.cos(a)*np.cos(e)]);r=np.array([np.cos(a),0,-np.sin(a)]);u=np.cross(d,r);k=hh/span;Q=V-np.array(c);F=h.F;t,z,b=depth(np.stack([Q@r*k+w/2,hh/2-Q@u*k,Q@d],-1),F[:,[0,2,1]],w,hh);b=b[...,::-1];m=t>=0;tt=t[m];U=h.UV;uv=interp(U,F,t,b)[m];n=nz(interp(N,F,t,b)[m]);S=al.shape[0];q=np.clip((uv*S).astype(int),0,S-1);A=al[q[:,1],q[:,0]]**2.2;tn=no[q[:,1],q[:,0]];mr=ma[q[:,1],q[:,0]]
    f=F[tt];e1,e2=V[f[:,1]]-V[f[:,0]],V[f[:,2]]-V[f[:,0]];d1,d2=U[f[:,1]]-U[f[:,0]],U[f[:,2]]-U[f[:,0]];det=d1[:,0]*d2[:,1]-d1[:,1]*d2[:,0];sg=np.where(det<0,-1.,1.)[:,None];Tu=nz((e1*d2[:,1:]-e2*d1[:,1:])*sg);Tv=nz((e2*d1[:,:1]-e1*d2[:,:1])*sg);n=nz(nz(Tu-n*(Tu*n).sum(1,keepdims=True))*tn[:,:1]-nz(Tv-n*(Tv*n).sum(1,keepdims=True))*tn[:,1:2]+n*tn[:,2:])
    im=np.full((hh,w,3),.62);L=nz(r*.45+np.array([0,.65,0])+d*.65);H=nz(L+d);diff=np.clip(n@L,0,1)[:,None];me,sm_=mr[:,:1],mr[:,1:2];rf=2*(n@d)[:,None]*n-d;env=.25+.75*np.clip(rf[:,1:2]*.6+.4,0,1);sp=np.clip(n@H,0,1)[:,None]**(6+90*sm_**2)*(.1+.9*sm_);col=A*(1-me)*(.42+1.05*diff)+A*me*(env*.9+diff*.35)+(me*A*1.3+(1-me)*.10)*sp;im[m]=np.clip(col,0,1);return (im.reshape(hh//ss,ss,w//ss,ss,3).mean((1,3)).clip(0,1)**(1/2.2)*255).astype('u1')
def posed(s):
    if s in('rest','face'): return h.V,h.N
    global CL
    c,u=s.split(':');CL=globals().get('CL') or g.Clips(BF+'/../models/ubc_anims.glb');G_=h.globals_(CL.local_pose(h,c,float(u)));M=np.stack([G_[k]@h.IBM[i] for i,k in enumerate(h.joints)]);V=skin(M,h.V,h.J,h.W);M[:,:3,3]=0;return V,nz(skin(M,h.N,h.J,h.W))
if __name__=='__main__':
    ims=[]
    for s in sys.argv[3:]:
        V,N=posed(s)
        if s=='face': ims+=[shot(V,N,a,2,560,700,(0,h.V[:,1].max()-.135,0),.36) for a in(0,35,90,180)]
        else: ims.append(np.vstack([shot(V,N,a,w=560 if s!='rest' else 900) for a in(25,205)]))
    Image.fromarray(np.hstack(ims)).save(sys.argv[2],quality=90)
