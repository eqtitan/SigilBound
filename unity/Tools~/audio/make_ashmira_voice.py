"""Ashmira's finishing move's words: dry voice WAVs -> sfx_ash_say_<k>.ogg (close and whispered: a small room, even loudness).

  python make_ashmira_voice.py <folder with 0_not_again.wav .. 3_one_kiss_goodbye.wav> [out_dir]

The WAVs are Kokoro-82M v1.0 (Apache 2.0), voice af_heart; the last three have their pitch replaced by breath, a whisper.
Source and licence: Assets/Resources/Audio/CREDITS.md.
"""
import os, sys, numpy as np, soundfile as sf
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE); a=sys.argv; sys.argv=a[:1]
import sfx_ult as U
from make_summon import SR, filt, reverb
from sfx_measure import loudest, true_peak
src=a[1]; out=a[2] if len(a)>2 else os.path.join(HERE,'..','..','Assets','Resources','Audio'); T=[-10.5,-13,-13,-13]   # loudest 400 ms, LUFS: about 10 dB over the hushed scene (sfx_ash_fin_1)
for k,n in enumerate(("0_not_again","1_look_at_me","2_only_me","3_one_kiss_goodbye")):
    x,sr=sf.read(f"{src}/{n}.wav",always_2d=True); x=x.mean(1); assert sr==SR,sr
    i=np.nonzero(np.abs(x)>0.01*np.abs(x).max())[0]; x=x[max(0,i[0]-200):i[-1]+2000]; x=np.pad(x,(0,int(.7*SR)))
    y=np.stack([x,x],1); y=filt(y,"high",90); y=reverb(y,0.9 if k else 0.6,0.10 if k else 0.12,170+k)
    y=y/np.abs(y).max(); g=T[k]-loudest(y,SR)
    for _ in range(6):
        z=U.limit(np.tanh(y*10**(g/20)*1.0),SR,-1.6); d=T[k]-loudest(z,SR)
        if abs(d)<.2: break
        g+=d
    f=int(.2*SR); z[-f:]*=np.linspace(1,0,f)[:,None]; p=f"{out}/sfx_ash_say_{k}.ogg"; sf.write(p,z,SR,format="OGG",subtype="VORBIS",compression_level=.4); print(k,round(len(z)/SR,2),"loud %.1f tp %.1f"%(loudest(z,SR),true_peak(z,SR)))
