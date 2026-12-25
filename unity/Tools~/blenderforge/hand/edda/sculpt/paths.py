"""where things are: EDDA_W = work folder, MH = MakeHuman's CC0 data folder, SRC = what was fitted to the owner's pictures"""
import os
HERE=os.path.dirname(os.path.abspath(__file__));W=os.environ.get('EDDA_W','/tmp/edda');MH=os.environ.get('MH',W+'/makehuman/makehuman/data/');SRC=os.path.normpath(HERE+'/../../../../artgen/sources/edda')+'/'
os.makedirs(W,exist_ok=True)
