"""Blender half of face_uv_ysolde.py (regen-a, 2026-12-18); run with Blender's python (bpy module), not by hand.
    unwrap PATCH.npz OUT_UV.npy          conformal unwrap of the welded face patch (one island), UV per vertex
    bake SAMPLES.npz TPOSE.glb PREP.glb HI.glb OUT.npz OFF
        each sample (T-pose point + normal) -> nearest T-pose bake-source triangle -> same triangle in the prep frame ->
        ray from OFF outside along the normal onto the high-detail mesh (first face facing the same way, else nearest);
        writes the hit UV and how (1 ray, 2 nearest)."""
import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as g
import bpy, bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree

mode = sys.argv[1]
if mode == "unwrap":
    d = np.load(sys.argv[2]); V, F = d["V"], d["F"]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    me = bpy.data.meshes.new("p"); me.from_pydata([tuple(v) for v in V], [], [tuple(int(x) for x in f) for f in F]); me.update()
    o = bpy.data.objects.new("p", me); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active = o; o.select_set(True)
    me.uv_layers.new(name="UV")
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="CONFORMAL", margin=0.0, correct_aspect=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    U = np.zeros((len(V), 2)); uvd = me.uv_layers.active.data
    for lp in me.loops: U[lp.vertex_index] = uvd[lp.index].uv
    np.save(sys.argv[3], U); print("[face-uv-bl] unwrap", len(V), "verts")
elif mode == "bake":
    S = np.load(sys.argv[2]); Q, NQ = S["Q"], S["N"]
    def mesh(p):
        j, b = g.load(p); pr = j["meshes"][0]["primitives"][0]
        V = g.acc(j, b, pr["attributes"]["POSITION"]).astype(np.float64); F = g.acc(j, b, pr["indices"]).reshape(-1, 3).astype(np.int64)
        UV = g.acc(j, b, pr["attributes"]["TEXCOORD_0"]).astype(np.float64) if "TEXCOORD_0" in pr["attributes"] else None
        return V, F, UV
    TV, TF, _ = mesh(sys.argv[3]); PVv, PFf, _ = mesh(sys.argv[4]); HV, HF, HUV = mesh(sys.argv[5]); OFF = float(sys.argv[7])
    assert len(TF) == len(PFf)
    # high-detail mesh into the prep frame (hi_bake_source.py: 1.85 m tall, feet at 0, centred in x / z)
    lo, hi = HV.min(0), HV.max(0); s = 1.85 / (hi[1] - lo[1]); c = (lo + hi) / 2
    HP = np.c_[(HV[:, 0] - c[0]) * s, (HV[:, 1] - lo[1]) * s, (HV[:, 2] - c[2]) * s]
    bt = BVHTree.FromPolygons([tuple(v) for v in TV], [tuple(int(x) for x in f) for f in TF])
    bh = BVHTree.FromPolygons([tuple(v) for v in HP], [tuple(int(x) for x in f) for f in HF])
    chk = bh.find_nearest(Vector(PVv[PFf[1000]].mean(0)))
    print("[face-uv-bl] prep vs hi offset check %.2f mm" % (chk[3] * 1000))
    hn = np.cross(HP[HF[:, 1]] - HP[HF[:, 0]], HP[HF[:, 2]] - HP[HF[:, 0]])
    def bary(p, a, b, c_):
        v0, v1, v2 = b - a, c_ - a, p - a; d00, d01, d11 = v0 @ v0, v0 @ v1, v1 @ v1; d20, d21 = v2 @ v0, v2 @ v1
        den = d00 * d11 - d01 * d01 + 1e-30; v = (d11 * d20 - d01 * d21) / den; w = (d00 * d21 - d01 * d20) / den
        return np.array([1 - v - w, v, w])
    out = np.zeros((len(Q), 2)); how = np.zeros(len(Q), np.int8); dist = []
    for i, (q, n) in enumerate(zip(Q, NQ)):
        loc, _, fi, dd = bt.find_nearest(Vector(q)); dist.append(dd)
        ta, tb, tc = TV[TF[fi]]; pa, pb, pc = PVv[PFf[fi]]
        bc = bary(np.array(loc), ta, tb, tc); qp = bc @ np.array([pa, pb, pc])
        Et = np.c_[tb - ta, tc - ta, np.cross(tb - ta, tc - ta)]; Ep = np.c_[pb - pa, pc - pa, np.cross(pb - pa, pc - pa)]
        try: R = Ep @ np.linalg.inv(Et)
        except np.linalg.LinAlgError: R = np.eye(3)
        npn = R @ n; npn /= np.linalg.norm(npn) + 1e-12
        o = qp + npn * OFF; dv = Vector(-npn); hit = None; start = Vector(o); left = OFF + 0.02
        for _ in range(6):
            r = bh.ray_cast(start, dv, left)
            if r[0] is None: break
            if hn[r[2]] @ npn > 0: hit = r; break
            step = (r[0] - start).length + 1e-4; left -= step; start = r[0] + dv * 1e-4
            if left <= 0: break
        if hit is None:
            hit = bh.find_nearest(Vector(qp)); how[i] = 2
        else: how[i] = 1
        f = HF[hit[2]]; b3 = bary(np.array(hit[0]), *HP[f]); b3 = np.clip(b3, 0, None); b3 /= b3.sum()
        out[i] = b3 @ HUV[f]
    np.savez(sys.argv[6], uv=out, how=how)
    print("[face-uv-bl] baked", len(Q), "texels; T-pose source distance median %.1f mm, p95 %.1f mm" % (np.median(dist) * 1000, np.percentile(dist, 95) * 1000))
