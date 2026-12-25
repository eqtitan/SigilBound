"""Ashmira, high-detail build, part 1: body on the library skeleton, face fitted to her own close-up painting, subdivided."""
import sys, os, math, numpy as np
R=os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); sys.path[:0]=[R+'/hand',R]
import body_template as bt, face_fit as ff, glb_io as g
SRC=R+'/../artgen/sources/ashmira'
BODY=dict(height=1.02,head=1.0,shoulders=1.0,chest_w=1.0,chest_d=1.0,waist_w=.93,waist_d=.93,hips_w=1.0,hips_d=1.0,arm=1.0,arm_w=.98,leg=1.05,thigh_w=1.0,calf_w=.96,neck=1.03,neck_w=.95,foot=.97)
CARD=dict(eye_out_r=(306,262),eye_in_r=(432,298),lid_up_r=(370,249),lid_low_r=(368,303),eye_in_l=(578,298),eye_out_l=(704,262),lid_up_l=(640,249),lid_low_l=(642,303),
 brow_in_r=(447,212),brow_in_l=(563,212),brow_peak_r=(372,184),brow_peak_l=(638,184),nose=(505,405),nose_base=(505,447),ala_r=(449,420),ala_l=(561,420),
 mouth_r=(404,511),mouth_l=(610,511),cupid=(505,493),lipline=(505,521),lip_low=(505,569),chin=(505,668))
ROWS=[(350,762,1),(430,757,1),(500,733,1),(560,694,1),(610,640,1)]+[(350,250,-1),(430,255,-1),(500,277,-1),(560,316,-1),(610,370,-1)]
def make():
    b=bt.Body('Female'); p=b.parts
    dom=np.array(b.jn)[p[2]['J'][np.arange(len(p[2]['V'])),p[2]['W'].argmax(1)]]
    cam,ids,mv=ff.fit(p,dom,CARD,ROWS,rounds=4,soft=(.006,.006,.0025),px=3.)
    b.cam=cam; b.paintV=[q['V'].copy() for q in p]       # the projection works in this space
    b.ids=ids
    b.shape(BODY); return b
if __name__=='__main__':
    b=make(); print(b.cam, [ (n,x.round(3)) for n,x in zip(b.jn,b.B[:,:3,3]) if n in('Head','neck_01','pelvis','hand_l','spine_03','upperarm_l','calf_l','foot_l')])
    for p in b.parts: print(p['name'],p['V'].min(0).round(3),p['V'].max(0).round(3),len(p['V']))
