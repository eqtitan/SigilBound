"""Gown copies of shared clips: the same motion with the leg turns capped, for heroes in a closed floor-length gown.
Real build 48842626843: in Walk_Formal_Loop the swinging knee bends to 85 degrees and the thigh swings 50, so the boot kicks up
behind and comes out through the back of the gown (Morwenna and Juno, Run frame 0); in Ult_Channel's lunge the front leg
stepped out through the front of Morwenna's gown. No spring setting or collider can swing the cloth that far (tried: wider
leg capsules and a 40-degree swing limit left the kick outside). Capped legs take shorter steps, which a floor-length gown
hides; hips, spine, arms and timing stay the source clip's (so an ultimate's impact time does not move).
Each copy is APPENDED to ubc_anims.glb (new output data for the capped bones, every other channel shares the source clip's
data), so no other clip changes by a byte. After the clip file is rebuilt or merged, run this again. A copy that exists gets its
capped channels rewritten in place from the source and the caps below (same byte count), so a cap change needs no new copy.
Digitigrade heroes (meta_l/meta_r bones; i3d_legs.py) carry their own baked leg clip for every shared clip. None of them
wears a gown, so each gets its baked leg clip of the source under the copy's name (same length, same keys, shared data).
    python gown_clips.py [CLIPS.glb] [HEROES_HD_DIR]
Caps are degrees of turn away from the clip file's rest pose (legs straight down); the UAL idles stand at about 20.
"""
import os, sys, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); import glb_io as G
JOBS = [
    # source clip, gown copy, {bone: cap in degrees}
    # caps 12/20 still let the trailing heel lift out behind the back hem in 1 of 6 frames (real build 48857772484, Juno and
    # Morwenna Run); 9/10 keeps the heel down
    ("Walk_Formal_Loop", "Walk_Gown_Loop", {"thigh_l": 9, "thigh_r": 9, "calf_l": 10, "calf_r": 10}),
    # 9/12 still showed both boots under the lifted front hem in frames 3-4 (real build 48857772484, Morwenna)
    ("Ult_Channel", "Ult_Channel_Gown", {"thigh_l": 4, "thigh_r": 4, "calf_l": 5, "calf_r": 5}),
    # Juno (real build 48857772484): the thrust's lunge pushed her back boot through the coat's back panel (frame 5), and the
    # death's kicked leg went through the panel and up out of it (frames 0-3)
    # 12/12 still let her knee poke through the spring-swung front panel at the recovery (real build 48876022579, frame 5)
    ("Spear_Thrust", "Spear_Thrust_Gown", {"thigh_l": 7, "thigh_r": 7, "calf_l": 9, "calf_r": 9}),
    # 15 left Morwenna's boots past the hem lying down (real build 48883851745)
    ("Death01", "Death01_Gown", {"thigh_l": 8, "thigh_r": 8, "calf_l": 8, "calf_r": 8}),
    # Morwenna (real build 48857772484): her leg and boot stood outside her closed gown in the cast, both hits, her win and the slump
    # 10 let Juno's calf stand outside her back panel in frames 0-1 (real build 48883851745)
    ("Spell_Simple_Shoot", "Spell_Simple_Shoot_Gown", {"thigh_l": 6, "thigh_r": 6, "calf_l": 6, "calf_r": 6}),
    ("Hit_Chest", "Hit_Chest_Gown", {"thigh_l": 12, "thigh_r": 12, "calf_l": 12, "calf_r": 12}),
    ("Hit_Head", "Hit_Head_Gown", {"thigh_l": 12, "thigh_r": 12, "calf_l": 12, "calf_r": 12}),
    ("Interact", "Interact_Gown", {"thigh_l": 10, "thigh_r": 10, "calf_l": 10, "calf_r": 10}),
    # 30, then 18, left both legs outside the hem face-down (real builds 48883851745, 48891612938)
    ("Defeat_Slump", "Defeat_Slump_Gown", {"thigh_l": 10, "thigh_r": 10, "calf_l": 10, "calf_r": 10}),
]
a = sys.argv[1:]; f = a[0] if a else os.path.join(HERE, "..", "models", "ubc_anims.glb")
hd = a[1] if len(a) > 1 else os.path.join(os.path.dirname(os.path.abspath(f)), "heroes_hd")
j, b = G.load(f); b = bytearray(b)
names = [n.get("name", "") for n in j["nodes"]]
added = 0
for SRC, NEW, CAPS in JOBS:
    src = next(an for an in j["animations"] if an["name"] == SRC)
    have = next((an for an in j["animations"] if an["name"] == NEW), None)
    an = have or {"name": NEW, "channels": [{"sampler": c["sampler"], "target": dict(c["target"])} for c in src["channels"]],
                  "samplers": [dict(s) for s in src["samplers"]]}
    for ci, c in enumerate(an["channels"]):
        nm = names[c["target"]["node"]]
        if c["target"]["path"] != "rotation" or nm not in CAPS: continue
        lim, worst = CAPS[nm], 0.0
        s = an["samplers"][c["sampler"]]; Q = G.acc(j, b, src["samplers"][src["channels"][ci]["sampler"]]["output"]).astype(float)
        r0 = np.array(j["nodes"][c["target"]["node"]].get("rotation", [0, 0, 0, 1]), float)
        out = []
        for q in Q:
            d = G.qmul(G.qinv(r0), q / np.linalg.norm(q))           # the turn away from the rest pose, in the bone's frame
            if d[3] < 0: d = -d
            ang = 2 * np.degrees(np.arccos(min(1.0, d[3]))); worst = max(worst, ang)
            if ang > lim:
                ax = d[:3] / max(np.linalg.norm(d[:3]), 1e-12); h = np.radians(lim) / 2
                d = np.r_[ax * np.sin(h), np.cos(h)]
            out.append(G.qmul(r0, d))
        out = np.asarray(out, np.float32)
        if have:                                                      # rewrite the copy's own capped data in place
            ac = j["accessors"][s["output"]]; bv = j["bufferViews"][ac["bufferView"]]
            o = bv.get("byteOffset", 0) + ac.get("byteOffset", 0); b[o:o + out.nbytes] = out.tobytes()
            print(f"[gown_clips] {NEW} {nm}: recapped at {lim} degrees ({SRC} reaches {worst:.0f})"); continue
        while len(b) % 4: b.append(0)                                 # new data at the end of the buffer, its own view and accessor
        off = len(b); b += out.tobytes()
        j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": out.nbytes})
        j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5126, "count": len(out), "type": "VEC4"})
        s["output"] = len(j["accessors"]) - 1
        print(f"[gown_clips] {NEW} {nm}: capped at {lim} degrees ({SRC} reaches {worst:.0f})")
    if not have: j["animations"].append(an)
    added += 1
j["buffers"][0]["byteLength"] = len(b)
if added: G.save(f, j, b)
print(f"[gown_clips] {added} written, {len(j['animations'])} clips in {os.path.basename(f)}")

# digitigrade heroes: their baked leg clip of each source under the copy's name (they never play the gown copies)
import glob
for g in sorted(glob.glob(os.path.join(hd, "SB_Hero_*_HD.glb"))):
    hj, hb = G.load(g)
    if not any(n.get("name") == "meta_l" for n in hj["nodes"]): continue
    anims = hj.get("animations", []); have = {x["name"] for x in anims}; n0 = len(anims)
    for SRC, NEW, _ in JOBS:
        if NEW in have or SRC not in have: continue
        src = next(x for x in anims if x["name"] == SRC)
        anims.append({"name": NEW, "channels": [{"sampler": c["sampler"], "target": dict(c["target"])} for c in src["channels"]],
                      "samplers": [dict(s) for s in src["samplers"]]})
    if len(anims) > n0:
        G.save(g, hj, hb); print(f"[gown_clips] {os.path.basename(g)}: {len(anims) - n0} leg clip(s) shared from their source")
