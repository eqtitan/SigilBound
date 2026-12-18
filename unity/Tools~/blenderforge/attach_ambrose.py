"""accessory_attach.py for Ambrose with a fixed swing for the hanging key ring (regen worker A, 2026-12-18).

    bpyenv python attach_ambrose.py -- SWING_DEG <the accessory_attach.py arguments>

hip_l:hang swings the chain out in 3 degree steps until no ring vertex touches the hip/leg skin. On Ambrose the "hip skin"
includes his greatcoat, which flares out below the belt, and the contact test (nearer the leg axis than the nearest surface)
never clears there, so the search ran to its 60 degree end and the ring stood out sideways. This wrapper runs
accessory_attach unchanged except that the swing search tries only SWING_DEG (rounded to its 3 degree steps): the angle at
which the ring's bottom clears the coat's flare (measured from the coat's cross-sections), and the springs take it from there.
A wrapper instead of a change to the shared tool; if a second hero needs it, accessory_attach should take a --hang-swing."""
import sys, os, builtins
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
i = sys.argv.index("--")
deg = float(sys.argv[i + 1]); del sys.argv[i + 1]
import accessory_attach as A
_range = builtins.range
def _fixed(*a):
    if a == (0, 21): return [int(round(deg / 3))]
    return _range(*a)
A.range = _fixed
A.main()
