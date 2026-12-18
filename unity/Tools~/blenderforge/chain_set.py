"""Chain-weapon clip-set TEMPLATE (models/chainkit/README.md). Run inside make_hero_clips.py, which execs this file into its
own namespace when the environment names heroes:  CHAIN_SETS=bastian,ansel  (nothing is built without it, so the shipped
ubc_anims.glb does not change by accident).

One table per hero (CHAIN below) gives the hand, the weapon kind and the poses; everything else is the template:
  - the full clip set the game asks for (Core/Kit/HeroActions.cs slots): Idle (loop), Walk, Run, Hit, HitHead, BigHit,
    Death, Defeat, Support, Shoot (the shared clips with the weapon arm re-posed into the carry, as Ilsabet's ils_layer),
    and Strike, Strike2, Cast, Ult, Win, Flourish (authored from the kind's choreography below);
  - the carry rules of L378: the weapon is held where NO game camera draws it over the body (sweep.mjs proves it), cocked
    higher for walk/run/kneel (RUN pose), laid out beside the hand when the hero lies (DOWN pose);
  - left-handed heroes: every direction is mirrored (x -> -x) and the twist turns the other way.
Re-keying a new body = editing that hero's table (and the kind's MOVES if the body needs it), building, then running
chainkit/sweep.mjs and chainkit/clearance.mjs until both pass, then clip_contacts.mjs for the Impact.cs rows.

Directions are WORLD space as in make_hero_clips (front = -Y, up = +Z, the hero's right = -X), written for a RIGHT hand.
"""
import os

CHAIN_SETS = [h for h in os.environ.get("CHAIN_SETS", "").split(",") if h]

# Per hero: hand, kind, and the three carry poses (upper arm, forearm, weapon aim). GUARD = idle/recovery, RUN = walking,
# running and kneeling (cocked higher, above the striding legs), DOWN = lying. The numbers are starting points from
# Ilsabet's measured carry (behind and out from the holding hip, 120-165 degrees round from the front); every new body is
# re-measured with the sweep, never trusted from here.
CHAIN = {
    "bastian": dict(name="Bastian", hand="l", kind="shackle"),
    "ansel":   dict(name="Ansel",   hand="l", kind="censer"),
    "dorian":  dict(name="Dorian",  hand="r", kind="anchor"),
    "ysolde":  dict(name="Ysolde",  hand="r", kind="chainwhip"),
    "ambrose": dict(name="Ambrose", hand="r", kind="hook"),
}
GUARD = {   # by kind
    "shackle":   (V(-0.3, 0.55, -0.78), V(-0.35, 0.85, -0.4), V(-0.2, 0.6, -0.77)),      # fist back behind the hip at arm's length, ball hanging behind the body (L378 zone)
    "censer":    (V(-0.4, -0.1, -0.9), V(-0.75, -0.35, -0.55), V(-0.1, 0.0, -1)),       # forearm out and forward, censer on a slack chain
    "anchor":    (V(-0.3, 0.4, 0.85), V(0.4, 0.1, 0.9), V(0.0, 0.4, -0.9)),            # rope over the shoulder, anchor down behind
    "chainwhip": (V(-0.25, -0.3, -0.92), V(0.1, -0.85, -0.5), V(0.6, -0.3, -0.75)),     # fists in front of the hips, a loop between them
    "hook":      (V(-0.3, 0.05, -0.95), V(-0.5, -0.2, -0.85), V(-0.3, -0.2, -0.93)),    # point down beside the hip, away from the leg
}
RUN = {
    "shackle":   (V(-0.5, 0.6, -0.62), V(-0.5, 0.75, 0.42), V(-0.4, 0.5, -0.75)),
    "censer":    (V(-0.55, 0.3, -0.78), V(-0.8, 0.2, 0.55), V(-0.2, 0.2, -0.95)),
    "anchor":    (V(-0.3, 0.4, 0.85), V(0.4, 0.1, 0.9), V(0.0, 0.5, -0.85)),
    "chainwhip": (V(-0.5, 0.6, -0.62), V(-0.5, 0.75, 0.42), V(-0.3, 0.6, -0.7)),
    "hook":      (V(-0.5, 0.6, -0.62), V(-0.5, 0.75, 0.42), V(-0.3, 0.6, 0.7)),
}
DOWN = (V(-1, 0.05, -0.1), V(-1, -0.15, 0.0), V(-0.85, -0.45, 0.0))
TWO_HANDED = {"anchor", "chainwhip"}
# CHAIN_HAND=bastian:r - try a hero's set on a body that still holds the weapon in the other hand (a template check only)
for _o in [x for x in os.environ.get("CHAIN_HAND", "").split(",") if ":" in x]: CHAIN[_o.split(":")[0]]["hand"] = _o.split(":")[1]

def _m(v, left): return Vector((-v.x, v.y, v.z)) if left else v
def _side(H): return H["hand"]
def _free(H): return "r" if H["hand"] == "l" else "l"

def chain_aim(H, d):
    """Turn the holding hand so the weapon leaves it along d: for a fist grip the chain leaves the little-finger side
    (-blade), for a haft grip the haft leaves the thumb side (Ilsabet's haft_r measured on her model; re-measure per body)."""
    s = _side(H); d = d.normalized()
    if CHAIN_KINDS[H["kind"]] == "haft" and s == "r": turn("hand_r", haft_r().rotation_difference(d)); return
    turn("hand_" + s, (-blade(s)).rotation_difference(d))

CHAIN_KINDS = {"shackle": "fist", "censer": "fist", "anchor": "fist", "chainwhip": "fist", "hook": "haft"}

def chain_carry(H, q=None, down=0.0, pose=None):
    left = _side(H) == "l"; g = pose or GUARD[H["kind"]]
    u, l, a = ((p.lerp(dn, down)).normalized() for p, dn in zip(g, DOWN)) if down > 0 else g
    if q is not None: u, l, a = q @ u, q @ l, q @ a
    arm_to(_side(H), _m(u, left), _m(l, left)); chain_aim(H, _m(a, left))
    if H["kind"] in TWO_HANDED:   # the free hand on the chain/rope a forearm's length from the holding fist
        arm_to(_free(H), _m(Vector((-u.x * 0.2 + 0.25, u.y, u.z)).normalized(), left), _m(Vector((-l.x * 0.3 + 0.2, l.y, l.z)).normalized(), left))

def chain_idle(H, breath_=0.0):
    reset(); legs(0.3, 0.28, 0.08 + breath_, 0.0, wide=0.12); twist(-8 if _side(H) == "r" else 8); lean(5)
    chain_carry(H)
    if H["kind"] not in TWO_HANDED: arm_to(_free(H), _m(V(0.25, -0.1, -1), _side(H) == "l"), _m(V(0.1, -0.4, -0.9), _side(H) == "l"))
    _grips(H)

def _grips(H):
    s = _side(H); grip(s, 1.0)
    if H["kind"] in TWO_HANDED: grip(_free(H), 1.0)
    else: grip(_free(H), 0.6)

# ---- choreography by kind: each move is a list of keys (frame, stance, body, arm, aim, free). stance = legs() args,
# body = (twist, lean), arm = (upper, forearm), aim = weapon direction, free = free arm (upper, forearm) or None (relaxed),
# "guard" = the carry pose. Contact/impact frame noted per move (Impact.cs rows come from clip_contacts.mjs after the build).
G = "guard"
def K(f, stance, body, armp, aim, free=None): return (f, stance, body, armp, aim, free)
SWING_ONE = {   # one-handed chain (shackle, censer, hook)
    "Strike": [K(0, G, G, G, G),                                                               # heave from behind, flat arc out front (contact 9)
               K(4, (0.3, 0.34, 0.12, -0.06), (-34, -6), (V(-0.8, 0.5, 0.3), V(-0.6, 0.7, 0.4)), V(-0.5, 0.85, 0.1)),
               K(9, (0.72, 0.58, 0.2, 0.3), (18, 14), (V(-0.2, -1, 0.0), V(0.0, -1, 0.0)), V(0.1, -0.95, -0.2)),
               K(14, (0.72, 0.58, 0.22, 0.34), (34, 12), (V(0.4, -0.8, -0.3), V(0.7, -0.6, -0.3)), V(0.8, -0.2, -0.5)),
               K(22, (0.45, 0.4, 0.14, 0.12), (-4, 8), G, G), K(32, G, G, G, G)],
    "Strike2": [K(0, G, G, G, G),                                                              # overhead slam to the ground past the front foot (contact 10)
                K(5, (0.3, 0.34, 0.12, -0.06), (-30, -10), (V(-0.45, 0.55, 0.7), V(-0.2, 0.7, 0.68)), V(0.0, 0.6, 0.8)),
                K(10, (0.75, 0.6, 0.3, 0.36), (10, 30), (V(-0.2, -0.9, -0.4), V(-0.15, -0.8, -0.58)), V(-0.1, -0.3, -0.95)),
                K(17, (0.8, 0.62, 0.36, 0.42), (8, 36), (V(-0.3, -0.6, -0.74), V(-0.25, -0.55, -0.8)), V(-0.1, -0.2, -0.97)),
                K(22, (0.5, 0.45, 0.18, 0.2), (-4, 14), (V(-0.9, -0.15, 0.1), V(-0.75, 0.0, 0.62)), V(-0.7, 0.2, 0.65)),
                K(32, G, G, G, G)],
    "Cast": [K(0, G, G, G, G),                                                                 # weapon raised, free hand releases (0.35 s = frame 10)
             K(6, (0.3, 0.3, 0.1, 0.0), (-10, -4), (V(-0.6, 0.2, 0.75), V(-0.4, 0.3, 0.86)), V(-0.3, 0.2, 0.93), (V(0.5, -0.6, 0.2), V(0.3, -0.9, 0.2))),
             K(10, (0.3, 0.3, 0.1, 0.0), (-6, -6), (V(-0.6, 0.2, 0.75), V(-0.4, 0.3, 0.86)), V(-0.3, 0.2, 0.93), (V(0.4, -0.9, 0.1), V(0.2, -1, 0.1))),
             K(20, G, G, G, G), K(30, G, G, G, G)],
    "Ult": [K(0, G, G, G, G),                                                                  # wind up, leap, slam (impact 20 = 0.67 s)
            K(8, (0.3, 0.34, 0.2, -0.06), (-30, 10), (V(-0.8, 0.5, 0.3), V(-0.6, 0.7, 0.4)), V(-0.4, 0.9, 0.2)),
            K(14, (0.45, 0.4, 0.06, 0.1), (-6, -12), (V(-0.45, 0.55, 0.7), V(-0.2, 0.7, 0.68)), V(0.0, 0.5, 0.86)),
            K(20, (0.85, 0.65, 0.42, 0.46), (10, 40), (V(-0.12, -0.7, -0.7), V(-0.05, -0.62, -0.78)), V(-0.06, -0.25, -0.97)),
            K(26, (0.85, 0.65, 0.42, 0.46), (10, 40), (V(-0.12, -0.7, -0.7), V(-0.05, -0.62, -0.78)), V(-0.06, -0.25, -0.97)),
            K(32, (0.6, 0.5, 0.22, 0.25), (-4, 18), (V(-0.92, -0.15, 0.1), V(-0.75, 0.0, 0.62)), V(-0.7, 0.2, 0.65)),
            K(42, G, G, G, G)],
    "Win": [K(0, G, G, G, G),                                                                  # weapon raised high to the side, held
            K(10, (0.2, 0.2, 0.02, 0.0), (-10, -8), (V(-0.7, 0.1, 0.7), V(-0.45, 0.0, 0.9)), V(-0.6, 0.2, 0.77)),
            K(40, (0.2, 0.2, 0.02, 0.0), (-10, -8), (V(-0.7, 0.1, 0.7), V(-0.45, 0.0, 0.9)), V(-0.6, 0.2, 0.77))],
    "Flourish": [K(0, G, G, G, G),                                                             # one wide wheel at the side, then back to the carry
                 K(6, G, (-10, 4), (V(-0.9, 0.3, -0.3), V(-0.85, 0.45, -0.2)), V(-0.6, 0.7, -0.4)),
                 K(12, G, (-14, 2), (V(-0.9, 0.1, 0.4), V(-0.8, 0.1, 0.6)), V(-0.7, 0.0, 0.7)),
                 K(18, G, (-10, 4), (V(-0.9, -0.3, -0.2), V(-0.85, -0.45, -0.2)), V(-0.6, -0.6, -0.5)),
                 K(28, G, G, G, G)],
}
SWING_TWO = {k: v for k, v in SWING_ONE.items()}   # two-handed kinds start from the same paths; the free hand follows the
MOVES = {"shackle": SWING_ONE, "censer": SWING_ONE, "hook": SWING_ONE, "anchor": SWING_TWO, "chainwhip": SWING_TWO}   # rope

def chain_pose(H, stance, body, armp, aim, free):
    left = _side(H) == "l"
    if stance == G: stance = (0.3, 0.28, 0.08, 0.0)
    reset(); legs(*stance, wide=0.12)
    tw, ln = (-8, 5) if body == G else body
    twist(-tw if left else tw); lean(ln)
    if armp == G: chain_carry(H)
    else:
        arm_to(_side(H), _m(armp[0], left), _m(armp[1], left)); chain_aim(H, _m(aim, left))
        if H["kind"] in TWO_HANDED: arm_to(_free(H), _m(Vector((armp[0].x * 0.3 + 0.2, armp[0].y, armp[0].z)).normalized(), left), _m(Vector((armp[1].x * 0.3 + 0.2, armp[1].y, armp[1].z)).normalized(), left))
    if free and H["kind"] not in TWO_HANDED: arm_to(_free(H), _m(free[0], left), _m(free[1], left))
    _grips(H)

def chain_move(H, move):
    new_action(f"Sig_{H['name']}_{move}")
    for f, stance, body, armp, aim, free in MOVES[H["kind"]][move]: chain_pose(H, stance, body, armp, aim, free); key(f)
    finish()

def chain_layer(H, src, move, chest=False, pose=None, still=False):
    """A shared clip with the weapon arm re-posed into the carry every frame (Ilsabet's ils_layer, any hand and kind)."""
    sa = next((a for a in existing if a.name == src), None)
    if sa is None: print("[chain-set] no source clip", src, flush=True); return
    f0, f1 = int(sa.frame_range[0]), int(sa.frame_range[1])
    new_action(f"Sig_{H['name']}_{move}")
    curves = {}
    for fc in sa.fcurves:
        mt = re.match(r'pose\.bones\["(.+)"\]\.(rotation_quaternion|location|scale)$', fc.data_path)
        if mt: curves[(mt.group(1), mt.group(2), fc.array_index)] = fc
    z0 = None
    for f in range(f0, f1 + 1):
        reset()
        for pb in arm.pose.bones:
            pb.rotation_quaternion = Quaternion([curves[(pb.name, "rotation_quaternion", i)].evaluate(f) if (pb.name, "rotation_quaternion", i) in curves else pb.rotation_quaternion[i] for i in range(4)])
            if any((pb.name, "location", i) in curves for i in range(3)):
                pb.location = Vector([curves[(pb.name, "location", i)].evaluate(f) if (pb.name, "location", i) in curves else 0.0 for i in range(3)])
        upd(); down = 0.0
        if chest:   # laid out beside the hand only once the chest is down past kneeling height (L378 Defeat note)
            sp = arm.pose.bones["spine_03"]
            q = (mw @ sp.matrix).to_quaternion() @ (mw @ sp.bone.matrix_local).to_quaternion().inverted()
            z = head("spine_03").z; z0 = z if z0 is None else z0
            t = min(1.0, max(0.0, ((z0 - z) / z0 - 0.4) / 0.3)); down = t * t * (3 - 2 * t)
            q = chest_yaw_q().slerp(q, down)
        else:
            q = None if still else chest_yaw_q()
        chain_carry(H, q, down, pose); _grips(H)
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "pelvis": pb.keyframe_insert("location", frame=f, group=pb.name)
    finish(plant=False)

def chain_set(hero):
    H = CHAIN[hero]; k = H["kind"]
    idle_loop(f"Sig_{H['name']}_Idle", lambda: chain_idle(H), (
        breath(2.0, 0.015, 0.03), breath(3.0, 0.02, 0.0), breath(2.0, 0.015, -0.03)))
    for move in ("Strike", "Strike2", "Cast", "Ult", "Win", "Flourish"): chain_move(H, move)
    chain_layer(H, "Walk_Loop", "Walk", pose=RUN[k], still=True)
    chain_layer(H, "Jog_Fwd_Loop", "Run", pose=RUN[k], still=True)
    chain_layer(H, "Hit_Chest", "Hit")
    chain_layer(H, "Hit_Kneel", "BigHit", pose=RUN[k], still=True)
    chain_layer(H, "Hit_Head", "HitHead")
    chain_layer(H, "Death01", "Death", chest=True)
    chain_layer(H, "Defeat_Slump", "Defeat", chest=True, pose=RUN[k])
    chain_layer(H, "Spell_Simple_Enter", "Support", still=True)
    chain_layer(H, "Spell_Simple_Shoot", "Shoot", still=True)
    print(f"[chain-set] {hero}: {H['kind']} in the {'left' if H['hand'] == 'l' else 'right'} hand, 16 clips", flush=True)

for _h in CHAIN_SETS: chain_set(_h)
