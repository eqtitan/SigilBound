"""How near the shield, the sword and the thighs' plates come to her, over every 2nd frame of the clips she may play.
    python check_clearance.py PARTS_DIR [GRIP ...]      negative = inside the head ball / torso; prints the worst frame of each clip"""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import clemence_blockout as cb; bt, g = cb.bt, cb.g
CLIPS = "Sword_Idle Sword_Attack Jog_Fwd_Loop Walk_Loop Hit_Chest Hit_Head Hit_Kneel Spell_Simple_Shoot Ult_DashStrike Punch_Cross Death01 Defeat_Slump Dance_Loop Idle_Loop".split()
def run(parts, C):
    s = cb.build(parts); P = {p["name"]: p for p in s.P}; sh = P["shield_shield_solid"]; sw = P["sword_clemence_sword"]; i = {n: s.jn.index(n) for n in ("Head", "spine_03", "spine_01")}; hv = s.V[s.dom == "Head"]; hair = P["hair"]["V"]; c0 = hair.mean(0); r0 = np.linalg.norm(hair - c0, axis=1).max() * .90; out = []
    for c in CLIPS:
        n = max(3, int(C.clips[c][1] * 15)); w = [(9, 0)] * 4
        for f in range(n + 1):
            M = s.b.mats(C, c, f / n); a, b = bt.skin(M, sh["V"], sh["J"], sh["W"]), bt.skin(M, sw["V"], sw["J"], sw["W"]); h = M[i["Head"]] @ np.r_[c0, 1]; I = np.linalg.inv(M[i["spine_03"]]); q = a @ I[:3, :3].T + I[:3, 3]; q = q[(q[:, 1] > 1.12) & (q[:, 1] < 1.42)]
            t = (np.sqrt((q[:, 0] / .150) ** 2 + (q[:, 2] / .135) ** 2).min() - 1) * .14 if len(q) else 9; t2 = b @ I[:3, :3].T + I[:3, 3]; t2 = t2[(t2[:, 1] > 1.12) & (t2[:, 1] < 1.42)]; t2 = (np.sqrt((t2[:, 0] / .150) ** 2 + (t2[:, 2] / .135) ** 2).min() - 1) * .14 if len(t2) else 9
            for k, v in enumerate((np.linalg.norm(a - h[:3], axis=1).min() - r0, np.linalg.norm(b - h[:3], axis=1).min() - r0, t, t2)):
                if v < w[k][0]: w[k] = (v, f / n)
        out.append((c, w))
    return out
if __name__ == "__main__":
    C = g.Clips(os.path.join(bt.BF, "../models/ubc_anims.glb"))
    for G in [float(x) for x in sys.argv[2:]] or [cb.GRIP]:
        cb.GRIP = G; print(f"[clear] grip {G:.3f}: cm to the head: shield | sword; to the chest: shield | sword (share of the clip)")
        for c, w in run(sys.argv[1], C): print(f"   {c:20s}" + " ".join(f"{100 * v:7.1f} @{u:.2f}" if v < 5 else "       -     " for v, u in w))
