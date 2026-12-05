"""Turn a held prop so it keeps its generated-pose world orientation in a battle idle (Rare re-rig, 2026-12-02, L119).

    blender -b --python-use-system-env --python i3d_proprot.py -- HERO RIGGED.glb BONE 'D json'

D = the bone's idle rotation relative to its T-pose (node models/hand_idle_rot.mjs ubc_anims.glb CLIP 0 BONE rest). i3d_rig aims
each limb bone from the T-pose A1 at its landmark (X = A2 A1^-1, minimal rotations), so a prop rigid on the hand leaves
the T-pose step at an angle no clip asked for (Wenna's club and Holt's cauldron sat inside the body in Sword_Idle).
rot = D^T X (glTF) is the bind-space turn after which the idle shows the prop as it stood in the generated mesh; pass
it with the printed pivot to i3d_refit FITS turn {bone, rot, pivot, fist}. X is recomputed from i3d_landmarks."""
import sys, os, json, numpy as np
a = sys.argv[sys.argv.index("--") + 1:]
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g, i3d_landmarks_portrait as LP
from i3d_unpose import rot_between, g2b
hero, glb, bone, D = a[0], a[1], a[2], np.array(json.loads(a[3]))
H = g.Hero(glb); W1 = {n: np.linalg.inv(H.IBM[i]) for i, n in enumerate(H.jnames)}; head = {n: g2b(W1[n][:3, 3]) for n in W1}
J = {k: np.array(v, float) for k, v in LP.LANDMARKS[hero]["joints"].items()}
s = bone[-1]; sg = 1 if s == "l" else -1
hand_end = head["hand_" + s] + np.array([sg * max(0.06, float(np.linalg.norm(J["handend_" + s] - J["wrist_" + s]))), 0, 0])
R = np.eye(3); T = np.zeros(3); X = {}
for b, tail, tgt in (("upperarm_" + s, head["lowerarm_" + s], "elbow_" + s), ("lowerarm_" + s, head["hand_" + s], "wrist_" + s), ("hand_" + s, hand_end, "handend_" + s)):
    h = R @ head[b] + T; t_ = R @ tail + T; q = rot_between(t_ - h, J[tgt] - h); R, T = q @ R, h + q @ (T - h); X[b] = (R.copy(), T.copy())
C = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]])
Xg = C @ X[bone][0] @ C.T
Q = D.T @ Xg
ang = np.degrees(np.arccos(np.clip((np.trace(Q) - 1) / 2, -1, 1)))
piv = W1[bone][:3, 3] + (np.array([sg * 0.05, 0, 0]) if bone.startswith("hand") else 0.5 * (W1["hand_" + s][:3, 3] - W1[bone][:3, 3]))
print(f"{hero} {bone}: turn {ang:.1f} deg  rot {json.dumps(np.round(Q, 5).tolist())}  pivot {json.dumps(np.round(piv, 4).tolist())}")
