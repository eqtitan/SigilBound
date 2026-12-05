"""Undo i3d_rig.py's T-pose step on a shipped image-to-3D hero GLB: the mesh back in its generated pose, as a clean
Blender file i3d_rig.py can rig again (re-rig without the TRELLIS source; Lazlo and Aveline, 2026-11-30).

    blender -b --python i3d_unpose.py -- HERO SHIPPED.glb OUT.npz [--dx auto|METRES] [--dz auto|METRES]   (Blender only for the landmark module)
    blender -b --python i3d_unpose.py -- --blend OUT.npz ALBEDO.jpg OUT_clean.blend

i3d_rig.py posed the UBC armature A1 (T-pose, joints on the landmarks) into the mesh's pose by aiming each limb bone
at its landmark (A2), skinned the mesh to A2 and posed it back to A1. So every vertex moved by
    v_T = sum_k w_k X_k^-1 v_g,   X_b = A2_world(b) A1_world(b)^-1
(X = identity for the trunk and clavicles, which are not aimed; fingers and balls follow their parent). The shipped
weights and A1 (the GLB's bind matrices) give v_g = (sum_k w_k X_k^-1)^-1 v_T. The landmarks are the ones the hero
was rigged with (i3d_landmarks_portrait.PREV_JOINTS), depths found the way i3d_rig does (ray_mid, on this mesh).
Faces the old tear step dropped stay dropped (their caps come back with the rest of the mesh).

--dx shifts the mesh in x so the body (median of the leg vertices below the pelvis) is on x 0, and the torso's depth
middle goes on z 0: i3d_prep centred the TRELLIS box, which a prop beside the body moves off the body (L065).
"""
import sys, os, json, math
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)


def b2g(p): return np.array([p[0], p[2], -p[1]], float)   # Blender (x, y, z) -> glTF (x, y up, z front)
def g2b(p): return np.array([p[0], -p[2], p[1]], float)


def rot_between(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = float(a @ b)
    if c < -0.999999:
        ax = np.cross(a, [1, 0, 0]); ax = ax if np.linalg.norm(ax) > 1e-6 else np.cross(a, [0, 1, 0]); ax /= np.linalg.norm(ax)
        return 2 * np.outer(ax, ax) - np.eye(3)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + K + K @ K / (1 + c)


def ray_mids(V, F, pts):
    """i3d_rig.ray_mid on a numpy mesh (Blender coords): centre of the first solid layer hit from the front (-Y)."""
    out = []
    A, B, C = V[F[:, 0]], V[F[:, 1]], V[F[:, 2]]
    for x, z in pts:
        # barycentric in the xz plane
        d = (B[:, 0] - A[:, 0]) * (C[:, 2] - A[:, 2]) - (C[:, 0] - A[:, 0]) * (B[:, 2] - A[:, 2])
        ok = np.abs(d) > 1e-12
        w1 = ((x - A[:, 0]) * (C[:, 2] - A[:, 2]) - (C[:, 0] - A[:, 0]) * (z - A[:, 2])) / np.where(ok, d, 1)
        w2 = ((B[:, 0] - A[:, 0]) * (z - A[:, 2]) - (x - A[:, 0]) * (B[:, 2] - A[:, 2])) / np.where(ok, d, 1)
        w0 = 1 - w1 - w2
        hit = ok & (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        ys = np.sort((w0 * A[:, 1] + w1 * B[:, 1] + w2 * C[:, 1])[hit])
        if len(ys) == 0: out.append(0.0); continue
        y1 = ys[0]; y2 = ys[1] if len(ys) > 1 and ys[1] > y1 + 1e-3 else (ys[2] if len(ys) > 2 else y1 + 0.1)
        if y2 - y1 > 0.5: y2 = y1 + 0.12
        out.append((y1 + y2) / 2)
    return out


def bind_solve(J, spec, head, hero, digi):
    """--bind-joints (Rare re-rig, 2026-12-02): every unknown from what the shipped rig stored (L072). i3d_rig put A1's
    shoulder and hip heads exactly on their landmarks (ray depth included) and made each limb bone as long as its
    landmark distance, so: shoulders and hips come from the bind; a 2D elbow/knee and wrist/ankle take the depths at
    which both bones keep their A1 lengths (several solutions: the pair nearest the ray where it hit something, else
    nearest the shoulder / the pelvis for legs). Rays on the T-posed mesh can hit a prop the T-pose moved (Brega's
    left hip ray found his shield, Wenna's right shoulder ray her shell), and the default solve started from them."""
    ys = np.linspace(-1.2, 1.2, 481)
    for s in ("l", "r"):
        J["shoulder_" + s] = head["upperarm_" + s].copy(); J["hip_" + s] = head["thigh_" + s].copy()
        limbs = [(("shoulder_", "elbow_", "wrist_"), ("upperarm_", "lowerarm_", "hand_"), J["shoulder_" + s][1])]
        if not digi: limbs.append((("hip_", "knee_", "ankle_"), ("thigh_", "calf_", "foot_"), head["pelvis"][1]))
        for pts, bones, ref in limbs:
            a_, m_, b_ = [p_ + s for p_ in pts]
            if len(spec[m_]) == 3: continue
            L1 = float(np.linalg.norm(head[bones[1] + s] - head[bones[0] + s])); L2 = float(np.linalg.norm(head[bones[2] + s] - head[bones[1] + s]))
            rm = J[m_][1] if abs(J[m_][1]) > 1e-9 else ref
            E = np.stack([np.full_like(ys, J[m_][0]), ys, np.full_like(ys, J[m_][2])], 1)
            e1 = (np.linalg.norm(E - J[a_], axis=1) - L1) ** 2
            if len(spec[b_]) == 2:
                rb = J[b_][1] if abs(J[b_][1]) > 1e-9 else ref
                Wp = np.stack([np.full_like(ys, J[b_][0]), ys, np.full_like(ys, J[b_][2])], 1)
                e2 = (np.linalg.norm(E[:, None, :] - Wp[None, :, :], axis=2) - L2) ** 2
                cost = e1[:, None] + e2 + 1e-4 * ((ys[:, None] - rm) ** 2 + (ys[None, :] - rb) ** 2)
                if b_.startswith("ankle_") and len(spec["toe_" + s]) == 3:   # a foot points forward: the ankle behind the toe
                    cost = cost + 1.0 * (ys[None, :] < spec["toe_" + s][1] + 0.03)
                ie, iw = np.unravel_index(np.argmin(cost), cost.shape)
                J[m_][1], J[b_][1] = float(ys[ie]), float(ys[iw]); res = cost[ie, iw]
            else:
                cost = e1 + (np.linalg.norm(E - J[b_], axis=1) - L2) ** 2 + 1e-4 * (ys - rm) ** 2
                ie = int(np.argmin(cost)); J[m_][1] = float(ys[ie]); res = cost[ie]
            print(f"[unpose] {hero} {s} {m_[:-2]}/{b_[:-2]} depths {J[m_][1]:+.3f} {J[b_][1]:+.3f} (lengths {L1:.3f} {L2:.3f}, residual {res:.1e})")
        if len(spec["handend_" + s]) == 2: J["handend_" + s][1] = J["wrist_" + s][1]   # the bind keeps no hand length


def unpose(hero, glb, out, dx="auto", dzs="auto", bind_joints=False, depth=None):
    import glb_io as g
    import i3d_landmarks_portrait as LP
    H = g.Hero(glb)
    Vt, _ = H.skin()                      # bind = rest for the shipped i3d heroes
    # the depths came from rays on the mesh in its generated pose, which is what we are rebuilding. The trunk and legs
    # barely move in the T-pose step, so their rays run once on the shipped mesh; the elbows come from the bone lengths
    # (below). Iterating the rays on the rebuilt mesh does not converge (a hoop back in front catches the pelvis ray).
    spec = LP.PREV_JOINTS[hero]
    two = [k for k, v in spec.items() if len(v) == 2]
    Vg = Vt.copy()
    for it in range(1):
        Vb = np.array([g2b(p) for p in Vg])
        mids = ray_mids(Vb, H.F, [spec[k] for k in two])
        J = {k: np.array([v[0], v[1], v[2]], float) if len(v) == 3 else None for k, v in spec.items()}
        for k, y in zip(two, mids): J[k] = np.array([spec[k][0], y, spec[k][1]], float)
        # A1 joint heads (Blender coords) from the bind matrices
        W1 = {n: np.linalg.inv(H.IBM[i]) for i, n in enumerate(H.jnames)}
        head = {n: g2b(W1[n][:3, 3]) for n in W1}
        if bind_joints:
            bind_solve(J, spec, head, hero, "meta_l" in H.jnames)
            for k, v in (depth or {}).items():
                J[k][1] = float(v); print(f"[unpose] {k} depth set to {v}")
        # A1's limb lengths are the landmark distances: a 2D elbow or knee sits at the depth where both its bones have
        # their A1 lengths (the shoulder/hip and the wrist/ankle keep the ray's depth or their given one). The rays alone
        # can't see an arm reaching to a hoop that isn't back in front yet (Aveline)
        for s in (() if bind_joints else ("l", "r")):
            for pts, bones in ((("shoulder_", "elbow_", "wrist_"), ("upperarm_", "lowerarm_", "hand_")),):   # legs: the rays
                a_, m_, b_ = [p_ + s for p_ in pts]
                if len(spec[m_]) == 3: continue
                L1 = float(np.linalg.norm(head[bones[1] + s] - head[bones[0] + s])); L2 = float(np.linalg.norm(head[bones[2] + s] - head[bones[1] + s]))
                if len(spec[b_]) == 2 and abs(J[b_][1]) < 1e-9:
                    # the wrist's ray missed too (an arm the T-pose lifted away; the rig's own ray hit it): elbow and
                    # wrist depths together, both bone lengths kept, the pair nearest the shoulder's depth (Corran)
                    ys = np.linspace(-0.6, 0.6, 241)
                    E = np.stack([np.full_like(ys, J[m_][0]), ys, np.full_like(ys, J[m_][2])], 1)
                    e1 = (np.linalg.norm(E - J[a_], axis=1) - L1) ** 2
                    Wp = np.stack([np.full_like(ys, J[b_][0]), ys, np.full_like(ys, J[b_][2])], 1)
                    e2 = (np.linalg.norm(E[:, None, :] - Wp[None, :, :], axis=2) - L2) ** 2
                    cost = e1[:, None] + e2 + 1e-4 * ((ys[:, None] - J[a_][1]) ** 2 + (ys[None, :] - J[a_][1]) ** 2)
                    ie, iw = np.unravel_index(np.argmin(cost), cost.shape)
                    J[m_][1], J[b_][1] = float(ys[ie]), float(ys[iw])
                    if len(spec["handend_" + s]) == 2: J["handend_" + s][1] = J[b_][1]
                    print(f"[unpose] {s} arm: elbow depth {J[m_][1]:.3f}, wrist {J[b_][1]:.3f} (lengths {L1:.3f} {L2:.3f}, residual {cost[ie, iw]:.2e})")
                    continue
                ys = np.linspace(-0.8, 0.8, 1601)
                P = np.stack([np.full_like(ys, J[m_][0]), ys, np.full_like(ys, J[m_][2])], 1)
                err = (np.linalg.norm(P - J[a_], axis=1) - L1) ** 2 + (np.linalg.norm(P - J[b_], axis=1) - L2) ** 2
                J[m_][1] = float(ys[np.argmin(err)])
        seg = lambda a, b: float(np.linalg.norm(J[b] - J[a]))
        X = {}   # bone -> 4x4 (Blender coords) taking A1 world to A2 world
        # digitigrade legs (i3d_legs.py, Corran, Tansy) were laid on the mesh's own leg shape, swung about the hip only
        # far enough to put the ball under the humanoid ball: their vertices stay as shipped (X = identity), and a
        # re-rig measures its leg landmarks on that shape (canon then swings them by about nothing)
        digi = "meta_l" in H.jnames
        for s, sg in (("l", 1), ("r", -1)):
            hand_end = head["hand_" + s] + np.array([sg * max(0.06, seg("wrist_" + s, "handend_" + s)), 0, 0])
            arm = (("upperarm_" + s, head["lowerarm_" + s], "elbow_" + s), ("lowerarm_" + s, head["hand_" + s], "wrist_" + s),
                   ("hand_" + s, hand_end, "handend_" + s))
            leg = (("thigh_" + s, head["calf_" + s], "knee_" + s), ("calf_" + s, head["foot_" + s], "ankle_" + s),
                   ("foot_" + s, head["ball_" + s], "toe_" + s))
            for chain in ((arm,) if digi else (arm, leg)):
                R = np.eye(3); T = np.zeros(3)   # accumulated world transform of the chain so far: p -> R p + T
                for bone, tail, tgt in chain:
                    h = R @ head[bone] + T; t_ = R @ tail + T
                    v = t_ - h; t = J[tgt] - h
                    if bone.startswith("foot_"): v = np.array([v[0], v[1], 0]); t = np.array([t[0], t[1], 0])
                    q = rot_between(v, t) if np.linalg.norm(v) > 1e-5 and np.linalg.norm(t) > 1e-5 else np.eye(3)
                    # posed: p -> h + q (R p + T - h)
                    R, T = q @ R, h + q @ (T - h)
                    M = np.eye(4); M[:3, :3] = R; M[:3, 3] = T; X[bone] = M
        # children that follow: fingers, balls, leaves
        for n in H.jnames:
            if n in X: continue
            k = H.joints[H.jnames.index(n)]
            p = H.parent.get(k)
            while p is not None and H.names[p] not in X: p = H.parent.get(p)
            if p is not None: X[n] = X[H.names[p]]
        # Blender -> glTF conjugation
        C = np.eye(4); C[:3, :3] = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]])   # glTF = C @ blender
        Xg = {n: C @ M @ np.linalg.inv(C) for n, M in X.items()}
        Xinv = np.stack([np.linalg.inv(Xg[n]) if n in Xg else np.eye(4) for n in H.jnames])
        Mv = np.einsum("nk,nkij->nij", H.W, Xinv[H.J])
        Vg = np.einsum("nij,nj->ni", np.linalg.inv(Mv), np.c_[Vt, np.ones(len(Vt))])[:, :3]
        print(f"[unpose] pass {it + 1}: depths " + " ".join(f"{k} {J[k][1]:.3f}" for k in two))
    moved = np.linalg.norm(Vg - Vt, axis=1)
    # recentre the body
    pel = W1["pelvis"][:3, 3]
    if dx == "auto":
        legs = (Vg[:, 1] < pel[1] - 0.15) & (Vg[:, 1] > 0.15)
        shift = -float(np.median(Vg[legs, 0]))
    else: shift = float(dx)
    Vg[:, 0] += shift
    # and in depth: the torso's front-to-back middle (5-95 % of the vertices 0.9-1.3 m up, within 0.25 m of the mid-line)
    # on z 0 (a long snout or a hoop held out front moved the generator's box forward)
    tor = (Vg[:, 1] > 0.9) & (Vg[:, 1] < 1.3) & (np.abs(Vg[:, 0]) < 0.25)
    dz = -float(np.percentile(Vg[tor, 2], 5) + np.percentile(Vg[tor, 2], 95)) / 2 if dzs == "auto" else float(dzs)
    Vg[:, 2] += dz
    # the landmarks it undid, recentred (Blender coords): the starting point for the new ones
    Jn = {k: [float(v[0] + shift), float(v[1] - dz), float(v[2])] for k, v in J.items()}
    np.savez(out, V=Vg, UV=H.UV, F=H.F, shift=shift, dz=dz, joints=json.dumps(Jn))
    print(f"[unpose] {hero}: {int((moved > 0.005).sum())} of {len(Vt)} vertices back in the generated pose (max {moved.max():.2f} m), "
          f"x shift {shift:+.3f}, z shift {dz:+.3f}; landmark depths {dict(zip(two, [round(m, 3) for m in mids]))}")


def blend(npz, albedo, out):
    import bpy, bmesh
    d = np.load(npz)
    V, UV, F = d["V"], d["UV"], d["F"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    me = bpy.data.meshes.new("Body")
    me.from_pydata([tuple(g2b(p)) for p in V], [], [tuple(int(i) for i in f) for f in F])
    uvl = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index; uvl.data[li].uv = (UV[vi][0], 1 - UV[vi][1])
    me.update()
    o = bpy.data.objects.new("Body", me); bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)   # glTF split UV seams; i3d_rig works on a welded mesh
    bm.to_mesh(me); bm.free()
    img = bpy.data.images.load(albedo); img.pack()
    mat = bpy.data.materials.new("M"); mat.use_nodes = True
    t = mat.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img
    mat.node_tree.links.new(t.outputs[0], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    me.materials.append(mat)
    bpy.ops.wm.save_as_mainfile(filepath=out)
    print(f"[unpose] wrote {out}: {len(me.vertices)} vertices, {len(me.polygons)} faces")


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    if a[0] == "--blend": blend(*a[1:4])
    else:
        dx = a[a.index("--dx") + 1] if "--dx" in a else "auto"
        dzs = a[a.index("--dz") + 1] if "--dz" in a else "auto"
        dep = dict((kv.split("=")[0], float(kv.split("=")[1])) for kv in a[a.index("--depth") + 1].split(",")) if "--depth" in a else None
        unpose(a[0], a[1], a[2], dx, dzs, "--bind-joints" in a, dep)
