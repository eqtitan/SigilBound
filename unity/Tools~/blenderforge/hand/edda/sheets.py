"""every 2nd frame of every move she plays, two sides: python sheets.py MODEL_DIR CLIPS.glb OUT_DIR [Move ...]"""
import sys,os;A=sys.argv;sys.argv=[A[0],A[1],'x']
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'see.py')).read().split("if __name__")[0])
from multiprocessing import Pool
from PIL import ImageDraw
CL=g.Clips(A[2]);OUT=A[3];os.makedirs(OUT,exist_ok=True);todo=A[4:] or [c for c in CL.clips if c.startswith('Sig_Edda_')];FPS=30
def one(q):
    c,u=q;V,N=posed(f'{c}:{u}');o=np.array([V[:,0].mean(),.95,V[:,2].mean()]);return np.vstack([shot(V,N,a,el,250,300,o,2.35,1) for a,el in((55,20),(235,20))])
if __name__=='__main__':
    with Pool(4) as p:
        for c in todo:
            n=max(2,int(CL.clips[c][1]*FPS/2)+1);f=p.map(one,[(c,i/(n-1)) for i in range(n)]);cols=9
            for s in range(0,n,18):
                f_=f[s:s+18];f_+=[np.full_like(f[0],200)]*(-len(f_)%cols);im=Image.fromarray(np.vstack([np.hstack(f_[i:i+cols]) for i in range(0,len(f_),cols)]));ImageDraw.Draw(im).text((4,4),f'{c} frames {s*2}-{min(n,s+18)*2}',fill=(0,0,0));im.save(f'{OUT}/{c}_{s//18}.jpg',quality=85)
            print(c,n)
