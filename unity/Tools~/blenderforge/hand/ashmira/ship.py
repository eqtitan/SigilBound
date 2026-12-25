# ship.py: textures and GLBs from the build folder into the repo's source folders
from PIL import Image
import subprocess,os
import base;M=os.environ.get('OUTM') or base.R+'/../models/';s=''
def tex(o,alb,nrm,mask,ao,q):
    for n,z in(('albedo',alb),('normal',nrm)):Image.open(s+n+'.png').convert('RGB').resize(z,1).save(o+n+'.jpg',quality=q,subsampling=0,comment=b'sb-tex-v1')
    Image.open(s+'ao.png').resize(ao,1).save(o+'ao.jpg',quality=88)
    for n in('mat','glow'):Image.open(s+n+'.png').resize(mask,1).save(o+n+'.png')
c=M+'heroes_cu/SB_Hero_ashmira_CU';h=M+'heroes_hd/SB_Hero_ashmira_HD'
tex(c+'_',(3072,2304),(4096,3072),(2048,1536),(1024,768),94);tex(h+'_',(1536,1152),(1536,1152),(768,576),(256,192),88)
for i,o,n,t in(('CU.glb',c+'.glb','10','14'),('BT.glb',h+'.glb','10','13')):subprocess.run(['node',base.R+'/../models/quantize-glb.mjs',i,o,n,t],check=True)
subprocess.run(['node',M+'zero-normals.mjs','--fix',c+'.glb',h+'.glb'],check=True)
subprocess.run(['gzip','-9','-n','-f',c+'.glb'],check=True)
for f in(c,h):os.system(f'ls -la {f}*')
