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
# "dir" = the direction the chain leaves the hand at bind, in the hand's frame (n, f, b) from models/chainkit/grip_frame.mjs.
# The spring keeps a chain within MaxAngle of it (Ysolde 40 deg, Dorian 60), so the clip aims this vector. "aim": "free" =
# the chain runs from the holding hand toward the free hand (Ysolde's whip hangs between her two handles).
CHAIN = {
    "bastian": dict(name="Bastian", hand="l", kind="shackle", dir=(0.000, -0.237, -0.972)),
    "ansel":   dict(name="Ansel",   hand="l", kind="censer",    dir=(-0.063, 0.996, -0.061)),
    "dorian":  dict(name="Dorian",  hand="r", kind="anchor",    dir=(0.063, 0.996, -0.061)),
    "ysolde":  dict(name="Ysolde",  hand="r", kind="chainwhip", dir=(-0.900, 0.305, 0.311)),
    "ambrose": dict(name="Ambrose", hand="r", kind="hook",      dir=(0.063, 0.996, -0.061)),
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
FREE_REST = (V(0.25, -0.1, -1), V(0.1, -0.4, -0.9))   # the free arm (one-handed kinds) hangs relaxed a little forward
# CHAIN_HAND=bastian:r - try a hero's set on a body that still holds the weapon in the other hand (a template check only)
for _o in [x for x in os.environ.get("CHAIN_HAND", "").split(",") if ":" in x]: CHAIN[_o.split(":")[0]]["hand"] = _o.split(":")[1]

def _m(v, left): return Vector((-v.x, v.y, v.z)) if left else v
def _side(H): return H["hand"]
def _free(H): return "r" if H["hand"] == "l" else "l"

def hand_dir(H):
    """Where the chain leaves the holding hand now: H["dir"] in the hand's frame (f = hand -> middle_01, b = blade made
    square to f, n = f x b), the same frame grip_frame.mjs measures on the hero's own model."""
    s = _side(H); f = (head("middle_01_" + s) - head("hand_" + s)).normalized()
    b = blade(s); b = (b - f * b.dot(f)).normalized(); cn, cf, cb = H["dir"]
    return (cn * f.cross(b) + cf * f + cb * b).normalized()

def chain_aim(H, d):
    """Turn the holding hand so the chain leaves it along d (d = "free": toward the free hand). Heroes without a measured
    "dir": a fist grip leaves the little-finger side (-blade), a haft the thumb side (Ilsabet's haft_r)."""
    s = _side(H)
    if isinstance(d, str): d = head("hand_" + _free(H)) - head("hand_" + s)
    d = d.normalized()
    if "dir" in H: turn("hand_" + s, hand_dir(H).rotation_difference(d)); return
    if CHAIN_KINDS[H["kind"]] == "haft" and s == "r": turn("hand_r", haft_r().rotation_difference(d)); return
    turn("hand_" + s, (-blade(s)).rotation_difference(d))

CHAIN_KINDS = {"shackle": "fist", "censer": "fist", "anchor": "fist", "chainwhip": "fist", "hook": "haft"}

def _P(H): return POSES.get(H["key"], {})
def _guard(H): return _P(H).get("guard", GUARD[H["kind"]])
def _run(H): return _P(H).get("run", RUN[H["kind"]])
def _free_rest(H, pose=None):   # the free arm in a carry: the hero's own (per pose), else the kind's rule
    P = _P(H)
    if pose is not None and pose is P.get("run") and "free_run" in P: return P["free_run"]
    return P.get("free", None)

def chain_carry(H, q=None, down=0.0, pose=None, free_arm=True, fall=False):
    left = _side(H) == "l"; g = pose or _guard(H)
    a0 = g[2]
    u, l = ((p.lerp(dn, down)).normalized() for p, dn in zip(g[:2], DOWN[:2])) if down > 0 else g[:2]
    a = a0 if isinstance(a0, str) else ((a0.lerp(DOWN[2], down)).normalized() if down > 0 else a0)
    if q is not None: u, l = q @ u, q @ l; a = a if isinstance(a, str) else q @ a
    # lying (chest down past kneeling height): the chain leaves the fist straight into the floor, whatever way the body lies,
    # so the weapon falls flat beside the hand instead of standing up off it on the hand's bind angle (review 2026-12-18)
    # In a fall (Death, Defeat) it does so from the first frame: turning the fist while the body drops flicked the anchor up.
    # It leaves along the forearm kept near level (the rope trails on along the floor past the fist; tipped further down, the anchor below the last joint hung through the floor off a face-down hero): straight down off an arm laid on the floor
    # bent a short anchor chain (MaxAngle 60) into a rod standing off the hand.
    if (down > 0 or fall) and not isinstance(a, str):
        fl = Vector((l.x, l.y, min(l.z, 0.0) - 0.12)).normalized()
        a = fl if fall else a.lerp(fl, down).normalized()
    arm_to(_side(H), _m(u, left), _m(l, left))
    fr = _free_rest(H, pose) if free_arm else None
    if not free_arm: pass
    elif fr is not None:
        fu, fl = fr
        if q is not None: fu, fl = q @ fu, q @ fl
        arm_to(_free(H), _m(fu, left), _m(fl, left))
    elif H["kind"] in TWO_HANDED:   # the free hand on the chain/rope a forearm's length from the holding fist
        arm_to(_free(H), _m(Vector((-u.x * 0.2 + 0.25, u.y, u.z)).normalized(), left), _m(Vector((-l.x * 0.3 + 0.2, l.y, l.z)).normalized(), left))
    chain_aim(H, a if isinstance(a, str) else _m(a, left))

def chain_idle(H, breath_=0.0):
    reset(); legs(0.3, 0.28, 0.08 + breath_, 0.0, wide=0.12); twist(-8 if _side(H) == "r" else 8); lean(5)
    if H["kind"] not in TWO_HANDED and _free_rest(H) is None: arm_to(_free(H), _m(FREE_REST[0], _side(H) == "l"), _m(FREE_REST[1], _side(H) == "l"))
    chain_carry(H)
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
def _short_steps(moves, back=0.5, drop=0.6, names=("Strike", "Strike2", "Ult")):
    """The kind's moves with a shorter rear step and a shallower drop: a hero in a long cloak (Bastian) whose rear leg
    reaching back in the lunge went 7-8 cm into the cloak (cape_legs.mjs, PR #271 checks)."""
    out = dict(moves)
    for n in names:
        out[n] = [K(f, s if s == G else (s[0], s[1] * back, s[2] * drop, s[3]), b, a, aim, fr) for f, s, b, a, aim, fr in moves[n]]
    return out
MOVES = {"shackle": SWING_ONE, "censer": SWING_ONE, "hook": SWING_ONE, "anchor": SWING_TWO, "chainwhip": SWING_TWO}   # rope

# ---- per-hero choreography (2026-12-18, the regen-a card bodies). Written for a RIGHT hand like the kind tables (Ansel's
# are mirrored). Rules from the first look at the template on these bodies:
#   - sleeved robes and greatcoats (Ansel, Ambrose; Dorian less so) pull the sleeve into a tube when the upper arm goes
#     above the shoulder, so their moves keep the upper arm at or below horizontal (Ysolde's arms are bare);
#   - a hanging weapon (censer, anchor, hook) rests out from the hip on its chain; a walk keeps that carry (a cocked forearm
#     flared Ansel's sleeve over his legs);
#   - Ysolde's whip hangs from the right handle only (no two-anchor chain in the solver) and its bind shape is a loop
#     out from that handle, so it rests like the other hanging weapons: aimed down and out, the loop beside her.
S0 = (0.3, 0.34, 0.12, -0.06)          # weight back, ready
LUNGE = (0.62, 0.52, 0.18, 0.26)       # step in
DEEP = (0.82, 0.64, 0.4, 0.44)         # slam
REC = (0.45, 0.4, 0.14, 0.12)          # recovering
HIP_FREE = (V(0.3, 0.15, -0.94), V(-0.35, -0.55, -0.75))   # free fist resting at the belt
POSES = {
    "bastian": dict(   # card-match body (hero-solids aeccfabb): the ball on his LEFT fist; the kind's carry held it behind the hip, over his legs from behind
        guard=(V(-0.45, -0.05, -0.89), V(-0.78, -0.3, -0.55), V(-0.2, 0.0, -0.98)),   # fist out at the side, the ball hanging clear of the leg
        run=(V(-0.45, 0.0, -0.89), V(-0.72, -0.35, -0.6), V(-0.2, 0.1, -0.97)),
        moves=None,   # set below: the shackle moves with short rear steps (his cloak, cape_legs)
    ),
    "ansel": dict(
        defeat_upto=0.5, death_upto=0.5,  # dies and loses kneeling, slumped: the robe/coat is skinned to the legs (no springs), so lying face down it held its standing cone as a barrel or an open hem (real build 50426004080 Death-4/5)
        death_src="Defeat_Slump",   # on his back the robe skirt spread into a torn fan (real build 2026-12-18, Death-3 back)
        run_src="Walk_Formal_Loop",  # the jog pushed his knees through the robe hem (real build Run-2): the gowned heroes' brisk walk
        free_in_run=True,   # the free arm held relaxed in the run: the shared jog swung his hand up behind his head
        guard=(V(-0.4, -0.1, -0.9), V(-0.75, -0.35, -0.55), V(-0.1, 0.0, -1)),
        run=(V(-0.4, -0.05, -0.92), V(-0.7, -0.4, -0.6), V(-0.15, 0.1, -0.98)),
        moves={
            "Strike": [K(0, G, G, G, G),                                                                   # pendulum forward (contact 12)
                       K(6, S0, (-16, 2), (V(-0.35, 0.45, -0.82), V(-0.4, 0.6, -0.7)), V(-0.2, 0.7, -0.65)),
                       K(12, LUNGE, (14, 12), (V(-0.25, -0.7, -0.65), V(-0.2, -0.97, -0.1)), V(-0.1, -0.95, 0.1)),
                       K(18, LUNGE, (10, 10), (V(-0.3, -0.55, -0.78), V(-0.3, -0.85, -0.4)), V(-0.2, -0.6, -0.75)),
                       K(26, REC, (-4, 6), G, G), K(34, G, G, G, G)],
            "Strike2": [K(0, G, G, G, G),                                                                  # fling out to the side (contact 10)
                        K(5, S0, (8, 4), (V(-0.2, -0.6, -0.78), V(-0.1, -0.9, -0.4)), V(0.1, -0.8, -0.5)),
                        K(10, (0.55, 0.5, 0.16, 0.2), (-18, 8), (V(-0.75, -0.3, -0.55), V(-0.9, -0.35, -0.2)), V(-0.95, -0.1, 0.1)),
                        K(16, (0.55, 0.5, 0.16, 0.2), (-12, 6), (V(-0.7, -0.1, -0.7), V(-0.85, -0.2, -0.45)), V(-0.6, 0.1, -0.75)),
                        K(24, REC, (-4, 5), G, G), K(32, G, G, G, G)],
            "Cast": [K(0, G, G, G, G),                                                                     # censer lifted, the free hand blesses, low (raised, its sleeve pulled into strands; release 10)
                     K(6, (0.3, 0.3, 0.1, 0.0), (-6, 2), (V(-0.3, -0.55, -0.78), V(-0.15, -0.9, 0.4)), V(-0.1, -0.2, -0.97), (V(0.25, -0.45, -0.86), V(0.15, -0.9, -0.4))),
                     K(10, (0.3, 0.3, 0.1, 0.0), (-4, -2), (V(-0.3, -0.55, -0.78), V(-0.15, -0.9, 0.4)), V(-0.1, -0.2, -0.97), (V(0.25, -0.5, -0.83), V(0.1, -0.92, -0.35))),
                     K(20, G, G, G, G), K(30, G, G, G, G)],
            "Ult": [K(0, G, G, G, G),                                                                      # Kindled Prayer (all allies): a swing, then the censer raised over them (release 24)
                    K(8, S0, (-16, 2), (V(-0.35, 0.45, -0.82), V(-0.4, 0.6, -0.7)), V(-0.2, 0.7, -0.65)),
                    K(16, (0.3, 0.3, 0.1, 0.0), (-4, -2), (V(-0.3, -0.6, -0.74), V(-0.15, -0.85, 0.5)), V(-0.05, -0.2, -0.98)),
                    K(24, (0.3, 0.3, 0.1, 0.0), (-2, -6), (V(-0.3, -0.62, -0.72), V(-0.12, -0.8, 0.58)), V(-0.05, -0.1, -0.99), (V(0.4, -0.4, -0.82), V(0.45, -0.75, -0.48))),
                    K(34, (0.3, 0.3, 0.1, 0.0), (-2, -6), (V(-0.3, -0.62, -0.72), V(-0.12, -0.8, 0.58)), V(-0.05, -0.1, -0.99), (V(0.4, -0.4, -0.82), V(0.45, -0.75, -0.48))),
                    K(44, REC, (-4, 4), G, G), K(54, G, G, G, G)],
            "Win": [K(0, G, G, G, G),                                                                      # censer held up before him, a bow, the free hand open at his side (on his heart it pulled the sleeve into a strip across his chest)
                    K(10, (0.2, 0.2, 0.02, 0.0), (-6, 12), (V(-0.3, -0.65, -0.7), V(-0.1, -0.85, 0.5)), V(-0.05, -0.1, -0.99), (V(0.25, -0.3, -0.92), V(0.1, -0.75, -0.65))),
                    K(40, (0.2, 0.2, 0.02, 0.0), (-6, 12), (V(-0.3, -0.65, -0.7), V(-0.1, -0.85, 0.5)), V(-0.05, -0.1, -0.99), (V(0.25, -0.3, -0.92), V(0.1, -0.75, -0.65)))],
            "Flourish": [K(0, G, G, G, G),                                                                 # a pendulum at the side
                         K(6, G, (-6, 4), (V(-0.35, -0.45, -0.82), V(-0.4, -0.8, -0.4)), V(-0.2, -0.8, -0.55)),
                         K(13, G, (-10, 4), (V(-0.4, 0.3, -0.87), V(-0.5, 0.45, -0.7)), V(-0.3, 0.6, -0.7)),
                         K(20, G, (-8, 4), (V(-0.38, -0.3, -0.87), V(-0.5, -0.6, -0.6)), V(-0.2, -0.6, -0.75)),
                         K(30, G, G, G, G)],
        }),
    "dorian": dict(
        run_src="Walk_Formal_Loop",  # the jog's torso twist swung the carry fist from chest to hip and flung the anchor up over it (real build 50517909329 Run-1)
        defeat_upto=0.5,   # he loses kneeling over the anchor: lying face down the anchor flicked up off the floored fist, then hung under the floor (the anchor hangs below the chain's last joint)
        guard=(V(-0.3, -0.12, -0.95), V(-0.4, -0.5, -0.77), V(-0.35, -0.3, -0.89)),    # anchor hanging out beside the right foot, a little ahead
        run=(V(-0.35, -0.1, -0.93), V(-0.45, -0.4, -0.8), V(-0.45, -0.2, -0.87)),
        free=FREE_REST,
        moves={
            "Strike": [K(0, G, G, G, G),                                                                   # hauled round from behind, down in front (contact 12)
                       K(6, S0, (-35, -4), (V(-0.6, 0.55, -0.6), V(-0.5, 0.75, -0.4)), V(-0.3, 0.85, 0.4), (V(-0.1, 0.4, -0.9), V(-0.5, 0.6, -0.6))),
                       K(12, (0.72, 0.58, 0.2, 0.3), (20, 22), (V(-0.25, -0.85, -0.45), V(-0.1, -0.95, -0.3)), V(-0.05, -0.55, -0.83), (V(0.15, -0.8, -0.58), V(-0.2, -0.95, -0.25))),
                       K(18, (0.75, 0.6, 0.24, 0.34), (18, 24), (V(-0.25, -0.85, -0.45), V(-0.1, -0.95, -0.3)), V(0.0, -0.4, -0.92), (V(0.15, -0.8, -0.58), V(-0.2, -0.95, -0.25))),
                       K(26, REC, (-4, 8), G, G), K(36, G, G, G, G)],
            "Strike2": [K(0, G, G, G, G),                                                                  # a flat haul round the front (contact 12)
                        K(6, S0, (-40, 0), (V(-0.75, 0.45, -0.48), V(-0.6, 0.7, -0.38)), V(-0.6, 0.75, -0.1), (V(-0.2, 0.35, -0.9), V(-0.65, 0.6, -0.45))),
                        K(12, (0.6, 0.5, 0.16, 0.22), (25, 8), (V(-0.35, -0.85, -0.4), V(-0.05, -0.97, -0.25)), V(0.35, -0.9, -0.2), (V(0.25, -0.8, -0.55), V(-0.1, -0.97, -0.2))),
                        K(18, (0.6, 0.5, 0.18, 0.24), (35, 8), (V(0.0, -0.7, -0.7), V(0.35, -0.75, -0.55)), V(0.75, -0.4, -0.5), (V(0.35, -0.6, -0.7), V(0.25, -0.85, -0.45))),
                        K(28, (0.4, 0.38, 0.12, 0.1), (0, 6), G, G), K(38, G, G, G, G)],
            "Cast": [K(0, G, G, G, G),                                                                     # the free hand thrown forward (release 10)
                     K(6, (0.3, 0.3, 0.1, 0.0), (-6, 0), G, G, (V(0.3, -0.6, -0.74), V(0.2, -0.97, 0.1))),
                     K(10, (0.3, 0.3, 0.1, 0.0), (-4, -2), G, G, (V(0.3, -0.75, -0.6), V(0.15, -0.98, 0.15))),
                     K(20, G, G, G, G), K(30, G, G, G, G)],
            "Ult": [K(0, G, G, G, G),                                                                      # Tidebreak (all allies): the anchor hauled up and planted as a ward (release 20)
                    K(8, S0, (-35, -4), (V(-0.6, 0.55, -0.6), V(-0.5, 0.75, -0.4)), V(-0.3, 0.85, 0.4), (V(-0.1, 0.4, -0.9), V(-0.5, 0.6, -0.6))),
                    K(20, (0.6, 0.5, 0.18, 0.24), (10, 18), (V(-0.25, -0.85, -0.45), V(-0.1, -0.95, -0.3)), V(-0.05, -0.5, -0.86), (V(0.15, -0.8, -0.58), V(-0.2, -0.95, -0.25))),
                    K(32, (0.6, 0.5, 0.18, 0.24), (8, 14), (V(-0.25, -0.85, -0.45), V(-0.1, -0.95, -0.3)), V(-0.05, -0.4, -0.92), (V(0.15, -0.8, -0.58), V(-0.2, -0.95, -0.25))),
                    K(42, REC, (-4, 8), G, G), K(52, G, G, G, G)],
            "Win": [K(0, G, G, G, G),                                                                      # rope over the shoulder, anchor down his back
                    K(10, (0.2, 0.2, 0.02, 0.0), (-10, -4), (V(-0.3, -0.25, -0.92), V(0.1, -0.35, 0.93)), V(0.05, 0.6, -0.8), HIP_FREE),
                    K(40, (0.2, 0.2, 0.02, 0.0), (-10, -4), (V(-0.3, -0.25, -0.92), V(0.1, -0.35, 0.93)), V(0.05, 0.6, -0.8), HIP_FREE)],
            "Flourish": [K(0, G, G, G, G),                                                                 # the anchor swung once at his side
                         K(6, G, (-6, 4), (V(-0.4, -0.4, -0.82), V(-0.45, -0.7, -0.55)), V(-0.4, -0.8, -0.45)),
                         K(14, G, (-10, 4), (V(-0.4, 0.35, -0.85), V(-0.5, 0.5, -0.7)), V(-0.4, 0.7, -0.6)),
                         K(22, G, (-6, 4), (V(-0.35, -0.25, -0.9), V(-0.45, -0.5, -0.74)), V(-0.4, -0.5, -0.77)),
                         K(32, G, G, G, G)],
        }),
    "ysolde": dict(
        death_src="Defeat_Slump",   # on her back (Death01) the whip's chain vanished under her (real build 50434836797 Death-3..5)
        guard=(V(-0.5, -0.05, -0.86), V(-0.6, -0.35, -0.72), V(-0.72, -0.05, -0.69)),   # right fist out at the hip, the whip aimed out to her side: aimed down-forward its floor end lay in front of her feet and read as pooled round her shins from the battle camera (real build 50564851276 Idle)
        run=(V(-0.85, 0.1, -0.52), V(-0.85, 0.05, -0.52), V(-0.75, 0.15, -0.64)),   # fist held well out from her hip: at the hip the whip hung straight down across the front of her legs in Walk and Run (real builds Run-3, 50584134930 Walk-1..4, Run-1..4)
        free=FREE_REST,
        moves={
            "Strike": [K(0, G, G, G, G),                                                                   # overhead crack (contact 11)
                       K(6, S0, (-24, -4), (V(-0.85, 0.3, 0.43), V(-0.75, 0.55, 0.37)), V(-0.7, 0.65, 0.3), HIP_FREE),     # wound out to her right and back (overhead it lay on her hair, real build Strike-1)
                       K(11, LUNGE, (16, 12), (V(-0.45, -0.85, 0.27), V(-0.35, -0.9, -0.25)), V(-0.35, -0.85, -0.4), HIP_FREE),
                       K(17, LUNGE, (12, 12), (V(-0.5, -0.65, -0.57), V(-0.45, -0.7, -0.55)), V(-0.45, -0.55, -0.7), HIP_FREE),
                       K(26, REC, (-4, 6), G, G), K(34, G, G, G, G)],
            "Strike2": [K(0, G, G, G, G),                                                                  # a flat sweep at the waist (contact 12)
                        K(6, S0, (-30, 0), (V(-0.8, 0.45, -0.4), V(-0.75, 0.6, -0.25)), V(-0.6, 0.8, 0.0), HIP_FREE),
                        K(12, (0.6, 0.5, 0.16, 0.22), (22, 8), (V(-0.4, -0.85, -0.35), V(0.05, -0.98, -0.2)), V(0.6, -0.8, -0.05), HIP_FREE),
                        K(18, (0.6, 0.5, 0.18, 0.24), (30, 8), (V(0.05, -0.75, -0.65), V(0.45, -0.75, -0.5)), V(0.85, -0.3, -0.4), HIP_FREE),
                        K(28, REC, (0, 6), G, G), K(36, G, G, G, G)],
            "Cast": [K(0, G, G, G, G),                                                                     # the whip held out at her side, the free hand thrown forward (release 10); the chain pulled taut before her hung over her legs and hooked up her shin (real build Cast-4/5)
                     K(6, (0.3, 0.3, 0.1, 0.0), (-8, 0), (V(-0.6, -0.05, -0.8), V(-0.7, -0.3, -0.65)), V(-0.65, 0.15, -0.74), (V(0.3, -0.6, -0.74), V(0.2, -0.97, 0.1))),
                     K(10, (0.3, 0.3, 0.1, 0.0), (-6, -2), (V(-0.6, -0.05, -0.8), V(-0.7, -0.3, -0.65)), V(-0.65, 0.15, -0.74), (V(0.3, -0.75, -0.6), V(0.15, -0.98, 0.15))),
                     K(20, G, G, G, G), K(30, G, G, G, G)],
             "Ult": [K(0, G, G, G, G),                                                                      # swung back and forth at her right side, cracked down in front (impact 22); round her head it crossed her face, aimed up it folded into a standing hairpin
                     K(5, (0.3, 0.3, 0.1, 0.0), (-6, -4), (V(-0.92, -0.1, 0.35), V(-0.75, -0.3, 0.6)), V(-0.5, 0.75, -0.43), HIP_FREE),
                     K(9, (0.3, 0.3, 0.1, 0.0), (-6, -4), (V(-0.92, -0.1, 0.35), V(-0.75, -0.3, 0.6)), V(-0.5, -0.8, -0.33), HIP_FREE),
                     K(13, (0.3, 0.3, 0.1, 0.0), (-6, -4), (V(-0.92, -0.1, 0.35), V(-0.75, -0.3, 0.6)), V(-0.5, 0.8, -0.33), HIP_FREE),
                     K(17, S0, (-10, -6), (V(-0.92, -0.1, 0.35), V(-0.75, -0.3, 0.6)), V(-0.75, -0.5, 0.43), HIP_FREE),
                     K(22, DEEP, (4, 26), (V(-0.6, -0.7, -0.38), V(-0.55, -0.7, -0.45)), V(-0.5, -0.55, -0.67), HIP_FREE),   # cracked down to her right-front: down in front it crossed her waist and chest (real build Ult-2/3)
                     K(30, DEEP, (4, 26), (V(-0.6, -0.7, -0.38), V(-0.55, -0.7, -0.45)), V(-0.5, -0.45, -0.74), HIP_FREE),
                     K(38, (0.6, 0.5, 0.22, 0.25), (-4, 14), G, G), K(48, G, G, G, G)],
            "Win": [K(0, G, G, G, G),                                                                      # a crack out to the side, then the whip held out from her there, hanging clear of her (raised overhead it hung down her face)
                    K(8, (0.2, 0.2, 0.02, 0.0), (-14, -4), (V(-0.75, -0.15, 0.64), V(-0.6, -0.2, 0.77)), V(-0.6, 0.1, 0.8), HIP_FREE),
                    K(16, (0.25, 0.25, 0.06, 0.0), (-6, -6), (V(-0.92, -0.25, -0.3), V(-0.85, -0.45, -0.25)), V(-0.5, -0.3, -0.8), HIP_FREE),
                    K(40, (0.2, 0.2, 0.02, 0.0), (-6, -6), (V(-0.9, -0.25, -0.35), V(-0.82, -0.45, -0.35)), V(-0.35, -0.2, -0.9), HIP_FREE)],
            "Flourish": [K(0, G, G, G, G),                                                                 # one circle at her side
                         K(6, G, (-8, 2), (V(-0.7, -0.2, -0.68), V(-0.8, -0.3, -0.5)), V(-0.9, -0.3, 0.2), HIP_FREE),
                         K(12, G, (-10, 2), (V(-0.7, -0.1, -0.7), V(-0.8, 0.1, -0.55)), V(-0.4, 0.8, 0.4), HIP_FREE),
                         K(18, G, (-8, 2), (V(-0.7, -0.2, -0.68), V(-0.8, -0.3, -0.5)), V(-0.5, -0.8, -0.3), HIP_FREE),
                         K(28, G, G, G, G)],
        }),
    "ambrose": dict(
        guard=(V(-0.38, -0.12, -0.92), V(-0.45, -0.45, -0.77), V(-0.25, -0.2, -0.95)),  # hook hanging point down, out from the coat
        stun=True,
        bighit_src="Hit_Head",       # the kneel pushed the knee into the coat: it lay over the knee as a board (real build BigHit-1)
        run_src="Walk_Formal_Loop",  # the jog lifted the coat front into a plate over the knee (real build Run-2)
        defeat_upto=0.5, death_upto=0.5,  # dies and loses kneeling, slumped: the robe/coat is skinned to the legs (no springs), so lying face down it held its standing cone as a barrel or an open hem (real build 50426004080 Death-4/5)
        death_src="Defeat_Slump",   # falls forward, as the gowned heroes do: on his back (Death01) the coat flap stretched into a sheet over his leg (real build, tear 630)   # his own dazed stand: the shared Crouch_Idle_Loop pushes his calf-length coat out over the heels
        run=(V(-0.4, -0.15, -0.9), V(-0.5, -0.6, -0.6), V(-0.3, -0.4, -0.87)),
        moves={
            "Strike": [K(0, G, G, G, G),                                                                   # a hooking cut, pulled back past the hip (contact 8)
                       K(4, S0, (-10, 2), (V(-0.6, -0.35, -0.72), V(-0.5, -0.75, 0.4)), V(-0.3, -0.3, 0.9)),
                       K(8, LUNGE, (14, 12), (V(-0.3, -0.8, -0.5), V(-0.05, -0.95, -0.3)), V(0.2, -0.6, -0.77)),
                       K(14, LUNGE, (6, 10), (V(-0.35, 0.4, -0.85), V(-0.35, 0.6, -0.7)), V(-0.2, 0.5, -0.85)),
                       K(22, REC, (-4, 6), G, G), K(30, G, G, G, G)],
            "Strike2": [K(0, G, G, G, G),                                                                  # a rising hook, yanked back (contact 11)
                        K(5, S0, (-14, 4), (V(-0.4, 0.35, -0.85), V(-0.5, 0.4, -0.75)), V(-0.3, 0.3, -0.9)),
                        K(11, LUNGE, (12, 6), (V(-0.35, -0.85, -0.38), V(-0.25, -0.75, 0.6)), V(-0.1, -0.4, 0.9)),
                        K(17, LUNGE, (0, 6), (V(-0.45, -0.2, -0.87), V(-0.55, 0.2, -0.8)), V(-0.3, 0.2, -0.93)),
                        K(26, REC, (-4, 6), G, G), K(34, G, G, G, G)],
            "Cast": [K(0, G, G, G, G),                                                                     # the free hand held out (release 10)
                     K(6, (0.3, 0.3, 0.1, 0.0), (-6, 0), G, G, (V(0.3, -0.6, -0.74), V(0.2, -0.97, 0.1))),
                     K(10, (0.3, 0.3, 0.1, 0.0), (-4, -2), G, G, (V(0.3, -0.75, -0.6), V(0.15, -0.98, 0.15))),
                     K(20, G, G, G, G), K(30, G, G, G, G)],
            "Ult": [K(0, G, G, G, G),                                                                      # Night Watch (all allies): the hook held up, the free hand warding (release 20)
                    K(8, (0.2, 0.2, 0.02, 0.0), (-8, -2), (V(-0.35, -0.5, -0.8), V(-0.2, -0.75, 0.63)), V(-0.1, -0.1, -0.99)),
                    K(20, (0.3, 0.3, 0.1, 0.0), (-4, -6), (V(-0.35, -0.55, -0.76), V(-0.2, -0.7, 0.68)), V(-0.1, -0.1, -0.99), (V(0.3, -0.75, -0.6), V(0.15, -0.98, 0.15))),
                    K(32, (0.3, 0.3, 0.1, 0.0), (-4, -6), (V(-0.35, -0.55, -0.76), V(-0.2, -0.7, 0.68)), V(-0.1, -0.1, -0.99), (V(0.3, -0.75, -0.6), V(0.15, -0.98, 0.15))),
                    K(42, REC, (-4, 4), G, G), K(52, G, G, G, G)],
            "Win": [K(0, G, G, G, G),                                                                      # the hook lifted to look at
                    K(10, (0.2, 0.2, 0.02, 0.0), (-8, -2), (V(-0.35, -0.5, -0.8), V(-0.2, -0.75, 0.63)), V(-0.1, -0.1, -0.99)),
                    K(40, (0.2, 0.2, 0.02, 0.0), (-8, -2), (V(-0.35, -0.5, -0.8), V(-0.2, -0.75, 0.63)), V(-0.1, -0.1, -0.99))],
            "Flourish": [K(0, G, G, G, G),                                                                 # the hook twirled under the fist
                         K(6, G, (-6, 2), G, V(-0.8, -0.3, -0.5)),
                         K(12, G, (-8, 2), G, V(-0.3, 0.8, -0.5)),
                         K(18, G, (-6, 2), G, V(0.3, -0.6, -0.75)),
                         K(28, G, G, G, G)],
        }),
}

POSES["bastian"]["moves"] = _short_steps(SWING_ONE, back=0.2, drop=0.4)
# his heave swings the ball back low behind his hip: raised to the shoulder or above, the ball came up behind him and its chain
# fell across his face and chest at the wind-up (real build 50584134930 Strike-0)
POSES["bastian"]["moves"]["Strike"] = [POSES["bastian"]["moves"]["Strike"][0],
    K(4, (0.3, 0.34 * 0.2, 0.12 * 0.4, -0.06), (-34, -6), (V(-0.6, 0.5, -0.62), V(-0.5, 0.8, -0.3)), V(-0.3, 0.9, -0.3))] + POSES["bastian"]["moves"]["Strike"][2:]

def chain_pose(H, stance, body, armp, aim, free):
    left = _side(H) == "l"
    if stance == G: stance = (0.3, 0.28, 0.08, 0.0)
    reset(); legs(*stance, wide=0.12)
    tw, ln = (-8, 5) if body == G else body
    twist(-tw if left else tw); lean(ln)
    if armp == G:
        if H["kind"] not in TWO_HANDED or _free_rest(H) is not None or free:
            fu, fl = free or _free_rest(H) or FREE_REST; arm_to(_free(H), _m(fu, left), _m(fl, left))
        chain_carry(H)
        if free: arm_to(_free(H), _m(free[0], left), _m(free[1], left))
        a = _guard(H)[2] if aim == G else aim     # a carry arm can still aim the chain its own way (Ambrose's twirl)
        if free or aim != G: chain_aim(H, a if isinstance(a, str) else _m(a, left))
    else:
        arm_to(_side(H), _m(armp[0], left), _m(armp[1], left))
        if free or H["kind"] not in TWO_HANDED or _free_rest(H) is not None:
            # the free arm as keyed, else relaxed as in the idle (reset() leaves it in the T-pose)
            fu, fl = free or _free_rest(H) or FREE_REST; arm_to(_free(H), _m(fu, left), _m(fl, left))
        else: arm_to(_free(H), _m(Vector((armp[0].x * 0.3 + 0.2, armp[0].y, armp[0].z)).normalized(), left), _m(Vector((armp[1].x * 0.3 + 0.2, armp[1].y, armp[1].z)).normalized(), left))
        chain_aim(H, aim if isinstance(aim, str) else _m(aim, left))
    _grips(H)

def chain_move(H, move):
    new_action(f"Sig_{H['name']}_{move}")
    for f, stance, body, armp, aim, free in _P(H).get("moves", {}).get(move) or MOVES[H["kind"]][move]: chain_pose(H, stance, body, armp, aim, free); key(f)
    finish()

def chain_layer(H, src, move, chest=False, pose=None, still=False, upto=1.0, free_arm=None):
    """A shared clip with the weapon arm re-posed into the carry every frame (Ilsabet's ils_layer, any hand and kind)."""
    sa = next((a for a in existing if a.name == src), None)
    if sa is None: print("[chain-set] no source clip", src, flush=True); return
    f0, f1 = int(sa.frame_range[0]), int(sa.frame_range[1])
    f1 = f0 + round((f1 - f0) * upto)   # upto < 1: the clip cut where it should hold (the game holds a Defeat's last frame)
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
        chain_carry(H, q, down, pose, free_arm=_P(H).get("free_in_clips", not _P(H)) if free_arm is None else free_arm, fall=chest); _grips(H)
        for pb in arm.pose.bones:
            pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
            if pb.name == "pelvis": pb.keyframe_insert("location", frame=f, group=pb.name)
    finish(plant=False)

def chain_set(hero):
    H = dict(CHAIN[hero], key=hero); k = H["kind"]
    idle_loop(f"Sig_{H['name']}_Idle", lambda: chain_idle(H), (
        breath(2.0, 0.015, 0.03), breath(3.0, 0.02, 0.0), breath(2.0, 0.015, -0.03)))
    for move in ("Strike", "Strike2", "Cast", "Ult", "Win", "Flourish"): chain_move(H, move)
    fr = True if _P(H).get("free_in_run") else None
    chain_layer(H, "Walk_Loop", "Walk", pose=_run(H), still=True, free_arm=fr)
    chain_layer(H, _P(H).get("run_src", "Jog_Fwd_Loop"), "Run", pose=_run(H), still=True, free_arm=fr)
    chain_layer(H, "Hit_Chest", "Hit")
    chain_layer(H, _P(H).get("bighit_src", "Hit_Kneel"), "BigHit", pose=_run(H), still=True)
    chain_layer(H, "Hit_Head", "HitHead")
    chain_layer(H, _P(H).get("death_src", "Death01"), "Death", chest=True, upto=_P(H).get("death_upto", 1.0))
    chain_layer(H, _P(H).get("defeat_src", "Defeat_Slump"), "Defeat", chest=True, pose=_run(H), upto=_P(H).get("defeat_upto", 1.0))
    chain_layer(H, "Spell_Simple_Enter", "Support", still=True)
    chain_layer(H, "Spell_Simple_Shoot", "Shoot", still=True)
    if _P(H).get("stun"):   # a dazed loop standing up (head hung, a slow sway), played for the stun and the leap crouch (ActionSet.Stun)
        def dazed(): chain_idle(H); lean(6); nod(14); hips(0, 0, -0.015)
        idle_loop(f"Sig_{H['name']}_Stun", dazed, (
            lambda: (tilt(4), nod(4, yaw=6), hips(0.02, 0, -0.005)), lambda: (lean(2), nod(6)), lambda: (tilt(-4), nod(4, yaw=-6), hips(-0.02, 0, -0.005))))
    print(f"[chain-set] {hero}: {H['kind']} in the {'left' if H['hand'] == 'l' else 'right'} hand, 16 clips", flush=True)

for _h in CHAIN_SETS: chain_set(_h)
