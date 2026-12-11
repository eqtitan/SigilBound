# posebox

Poses library-rig heroes (`RigProfiles.Table`) in a throwaway Unity project with the game's own `HumanoidRig`, so the offline
checks in `../models` can measure them. Those heroes play through Unity's humanoid retargeting, which the tools cannot redo.

    mkdir -p WORK/glb && cp ../models/heroes_hd/SB_Hero_corran_HD.glb WORK/glb/corran.glb
    mkdir -p WORK/Tools~/models/heroes_hd && cp ../models/ubc_anims.glb WORK/Tools~/models/     # the clip baker reads it
    ./run.sh WORK               # poses as the clips give them
    ./run.sh WORK physics       # poses after the game's own BodyPhysics (ground clamp, leg rule)
    node ../models/leg_check.mjs --poses WORK/out corran            # use the poses WITHOUT physics here: the tool adds both itself

About 20 s once the project exists. `PB_CLIPS` picks other clips.
