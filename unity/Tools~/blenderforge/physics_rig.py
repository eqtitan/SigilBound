"""Physics standard, chain builder (docs/sigilbound/art/PHYSICS.md): adds spring chains for the dangling parts
physics_classify.py found on a shipped HD hero GLB, in place (no re-encode, nothing else about the model changes),
for the kinds the hero's overrides enable. Chains are nodes sb_<k>_<i> (last node = tip); k gives the kind
(Core/Physics/ColliderSet.cs ChainKinds: 20-29 cape, 30-34 tail, 40-49 hair, 55-69 flap; skirts 0-19 come from the
pilot's spring_rig.py ring). Runtime: Client/SpringBones.cs with the hero's body collider set.

    python3 physics_rig.py SRC.glb DST.glb HERO [--overrides Tools~/models/physics/overrides.json]

Rules every chain obeys (tests check them on the shipped files): >= 2 bones + a tip, <= MaxJointsPerHero joints per
hero, <= 255 skin joints, every chain joint at rest outside the colliders its kind collides with (by the kind's joint
radius; joints are pushed out at build time - moving a pivot a few cm doesn't change the skin at rest).
Run it LAST (after compress-hd.mjs, which prunes empty leaf nodes such as chain tips).
Weights: a part's vertices take the two neighbouring chains (blend across) and the two nearest bones along them
(tent weights down), blended with their old weights near the anchor so the top stays seated (after spring_rig.py)."""
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as glbio
from glb_io import write_acc, save
import physics_classify as pc

MAX_JOINTS = 48  # ChainKinds.MaxJointsPerHero
INFLATE = {"cape": 0.045}  # ChainKinds.Defaults Inflate
JOINT_R = {"banner": 0.02, "cape": 0.025, "tail": 0.04, "hair": 0.02, "flap": 0.02, "chain": 0.02, "skirt": 0.03, "ear": 0.015, "wing": 0.03}  # ChainKinds.Defaults


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)


def mat_rot(R):
    M = np.eye(4); M[:3, :3] = R; return glbio.mat_rot(M)


class Builder:
    def __init__(self, src, hid):
        self.hid = hid
        self.body = b = pc.Body(src)
        # --keep-chains (regen-a 2026-12-05): a hero whose gown already came with Skirt chains (sb_0..19 from
        # accessory_attach --skirt) gets its other chains added beside them; without the flag any sb_ node still stops it
        if any(n.startswith("sb_") for n in b.names) and "--keep-chains" not in sys.argv: raise SystemExit("already has spring chains")
        self.R, _ = pc.measure(b)
        self.parts, self.rigid, self.caps = pc.classify(b, self.R)
        self.j, binb = glbio.load(src); self.bin = bytearray(binb)
        self.h = b.h; self.W = b.h.W.copy(); self.J = b.h.J.copy(); self.P = b.P
        self.sk = self.j["skins"][0]; self.ibm_new = []; self.nodes = self.j["nodes"]; self.report = []

    def pos(self, n): return self.body.pos(n)

    def rig_override(self, kind):
        """ThighR / CalfR of the hero's SpringRigs entry ("id:kind", then "id"; Core/Kit/SpringRigs.cs): the runtime uses
        them instead of the measured radius + inflate, so the rest clearance must too."""
        import re
        src = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Sigilbound", "Core", "Kit", "SpringRigs.cs")
        if not os.path.exists(src): return {}
        txt = open(src).read()
        for key in (f"{self.hid}:{kind}", self.hid):
            m = re.search(r'\["%s"\]\s*=\s*new SpringRig\s*\{([^}]*)\}' % re.escape(key), txt)
            if m: return {k: float(v) for k, v in re.findall(r'(ThighR|CalfR)\s*=\s*([\d.]+)f?', m.group(1)) if float(v) > 0}
        return {}

    def push_out(self, pts, kind):
        """Chain joints at rest must sit outside the colliders their kind collides with, by the kind's joint radius."""
        mask = pc.KIND_MASK[kind]; jr = JOINT_R[kind] + INFLATE.get(kind, 0.0) + 0.005; out = []
        ov = self.rig_override(kind)
        for p in pts:
            p = np.array(p, float)
            for _ in range(3):
                for (nm, A, B, r, g) in self.caps:
                    if not (g & mask): continue
                    if nm.startswith("thigh") and "ThighR" in ov: r = ov["ThighR"] - INFLATE.get(kind, 0.0)
                    if nm.startswith("calf") and "CalfR" in ov: r = ov["CalfR"] - INFLATE.get(kind, 0.0)
                    ab = B - A; t = float(np.clip(((p - A) @ ab) / max(ab @ ab, 1e-12), 0, 1)); c = A + ab * t
                    d = p - c; dl = float(np.linalg.norm(d))
                    if dl < r + jr: p = c + (d / max(dl, 1e-9) if dl > 1e-6 else np.array([0, 0, -1.0])) * (r + jr)
            out.append(p)
        return out

    def add_chain(self, k, anchor, pts):
        nodes = self.nodes; sk = self.sk; names = self.body.names
        # with --keep-chains, two chains must never share a number (a kept skirt chain and a new one would share bone names)
        if any(n.startswith("sb_%d_" % k) for n in names): raise SystemExit("chain sb_%d_ already exists in the file" % k)
        ai = names.index(anchor); Ga = self.body.G[ai]; ia = np.linalg.inv(Ga); qa = glbio.qinv(mat_rot(Ga[:3, :3])); prev = None; out = []
        for s_, p_ in enumerate(pts):
            n_ = {"name": f"sb_{k}_{s_}", "translation": list(map(float, (ia @ np.r_[p_, 1])[:3] if s_ == 0 else p_ - pts[s_ - 1]))}
            if s_ == 0: n_["rotation"] = list(map(float, qa))
            nodes.append(n_); ni = len(nodes) - 1
            (nodes[ai] if s_ == 0 else nodes[prev]).setdefault("children", []).append(ni); prev = ni
            if s_ < len(pts) - 1:
                sk["joints"].append(ni); out.append(len(sk["joints"]) - 1)
                M = np.eye(4); M[:3, 3] = p_; self.ibm_new.append(np.linalg.inv(M))
        return out

    def setw(self, i, ws, mix):
        W, Jt = self.W, self.J
        ws = {kk: v * mix for kk, v in ws.items()}
        for q in range(4):
            if W[i, q] > 0: ws[int(Jt[i, q])] = ws.get(int(Jt[i, q]), 0) + W[i, q] * (1 - mix)
        top = sorted(ws.items(), key=lambda kv: -kv[1])[:4]; s_ = sum(w for _, w in top)
        Jt[i] = [kk for kk, _ in top] + [0] * (4 - len(top)); W[i] = [w / s_ for _, w in top] + [0.0] * (4 - len(top))

    def sheet(self, kind, m, anchor, k0, K, J, ytop, across="x", top_band=(0.05, 0.15), min_band=15):
        """Chains hanging down a sheet (cape, hair curtain): K chains spread across `across`, J bones each from ytop
        to the sheet's lowest point; vertices blend between the two neighbouring chains and the nearest bones."""
        P = self.P; ax = 0 if across == "x" else 2
        sel = m & (P[:, 1] < ytop + 0.02)
        if sel.sum() < 40: return 0
        lo, hi = np.percentile(P[sel, ax], 4), np.percentile(P[sel, ax], 96)
        xs = np.linspace(lo, hi, K) if K > 1 else np.array([(lo + hi) / 2])
        dx = (hi - lo) / max(K - 1, 1)
        chains = []
        for kk, x0 in enumerate(xs):
            band = sel & (np.abs(P[:, ax] - x0) < max(dx * 0.6, 0.03))
            if band.sum() < min_band: continue
            yb = np.percentile(P[band, 1], 3); ys = np.linspace(ytop, yb, J + 1); pts = []
            for y in ys:
                bb = band & (np.abs(P[:, 1] - y) < max(0.04, (ytop - yb) / J / 2))
                q = P[bb] if bb.sum() > 3 else P[band]
                p = np.median(q, 0); p[ax] = x0; p[1] = y; pts.append(p)
            pts = self.push_out(pts, kind)
            chains.append((x0, yb, self.add_chain(k0 + len(chains), anchor, pts)))
        if not chains: return 0
        cx = np.array([c[0] for c in chains])
        for i in np.nonzero(m)[0]:
            x = np.clip(P[i, ax], cx[0], cx[-1])
            if len(cx) == 1: pairs = [(chains[0], 1.0)]
            else:
                k1 = int(np.clip(np.searchsorted(cx, x), 1, len(cx) - 1)); k0_ = k1 - 1
                t = (x - cx[k0_]) / max(cx[k1] - cx[k0_], 1e-6); pairs = [(chains[k0_], 1 - t), (chains[k1], t)]
            ws = {}
            for (x0, yb, jl), wk in pairs:
                spv = np.clip((ytop - P[i, 1]) / max(ytop - yb, 1e-3), 0, 1.15) * J
                for bb in range(J):
                    tent = 1.0 if (bb == 0 and spv <= 0.5) or (bb == J - 1 and spv >= J - 0.5) else max(0.0, 1 - abs(spv - (bb + 0.5)))
                    if tent > 0: ws[jl[bb]] = ws.get(jl[bb], 0) + wk * tent
            if not ws: continue
            f = float(smooth(ytop + top_band[0], ytop - top_band[1], P[i, 1]))   # above the chain roots: old weights
            if f > 0: self.setw(i, ws, f)
        self.report.append(dict(kind=kind, chains=len(chains), bones=J, joints=len(chains) * J, verts=int(m.sum())))
        return len(chains) * J

    def whole_islands(self, m):
        """Kit parts are their own islands (a cape sheet with its thickness): take every island the part mostly covers,
        drop the few part vertices on islands it barely touches (the body). A fused image-to-3D mesh (one island) keeps
        the classifier's mask."""
        isl = self.body.isl_v; n = len(isl); strong = []
        for il, c in zip(*np.unique(isl[m], return_counts=True)):
            tot = int((isl == il).sum())
            if c / tot >= 0.4 and tot < 0.3 * n: strong.append(il)
        return np.isin(isl, strong) if strong else m

    def cape(self, part, o):
        m = self.whole_islands(part["mask"]); anchor = o.get("anchor", "spine_03")
        ytop = o.get("top", float(self.pos(anchor)[1]))
        width = float(np.percentile(self.P[m, 0], 96) - np.percentile(self.P[m, 0], 4))
        K = o.get("K", int(np.clip(round(width / 0.07), 5, 7))); J = o.get("J", 3)
        return self.sheet("cape", m, anchor, 20, K, J, ytop, top_band=tuple(o.get("top_band", (0.05, 0.15))))

    def hair(self, part, o):
        m = self.whole_islands(part["mask"]); head = self.pos("Head")
        ytop = o.get("top", float(head[1] - 0.02))
        width = part["x"][1] - part["x"][0]
        K = o.get("K", int(np.clip(round(width / 0.1), 2, 5))); J = o.get("J", 2 if part.get("length", 0.3) < 0.3 else 3)
        return self.sheet("hair", m, "Head", 40, K, J, ytop, top_band=(0.03, 0.08), min_band=10)

    def flap(self, part, o, k):
        m = part["mask"]; P = self.P
        anchor = o.get("anchor", part["anchor"]); ytop = float(P[m, 1].max()) - 0.01
        return self.sheet("flap", m, anchor, k, 1, o.get("J", 2), ytop, top_band=(0.02, 0.05), min_band=8)

    def wing(self, part, o):
        """Wings (MODEL_STANDARD rule 3, owner 2026-12-01): one chain per wing piece (its own island), J bones from the root
        (the piece's point nearest the anchor joint) out to its tip (the farthest point), soft-wing kind sb_35..39. Wings
        reach up and out, so a hanging sheet (cape/hair) does not fit them. The root band keeps the anchor's weight, so the
        join stays hidden; the runtime collides the chain with the head, torso and arms (ChainKinds.SoftWings)."""
        P = self.P; anchor = o.get("anchor", part["anchor"]); J = o.get("J", 3); a = self.pos(anchor)
        isl = self.body.isl_v; m = part["mask"]
        n_all = len(isl)   # the wing pieces are their own islands; the body island (which the mask brushes) is never a wing
        ids = [il for il, c in zip(*np.unique(isl[m], return_counts=True)) if c >= 40 and int((isl == il).sum()) < 0.3 * n_all]
        if o.get("min_span"): ids = [il for il in ids if float(np.ptp(P[isl == il, 0])) >= o["min_span"]]   # the wing piece, not a tunic the box brushes
        ids = sorted(ids, key=lambda il: -int((isl == il).sum()))[:o.get("islands", 5)]
        groups = [np.nonzero(isl == il)[0] for il in ids]
        if o.get("spars") and groups:
            # thin separate sticks inside the box (Ysabeau's gold wing spars: 20-vertex islands rigid on the anchor) ride
            # the wing they belong to, or they stay put while the membrane swings and stand out as loose lines
            dom = self.body.dom; have = set(ids)
            for il in np.unique(isl[m]):
                if il < 0 or il in have: continue
                vs = np.nonzero(isl == il)[0]
                if len(vs) > 200 or m[vs].mean() < 0.9 or np.ptp(P[vs], axis=0).max() < o["spars"]: continue
                if np.mean([d == anchor for d in dom[vs]]) < 0.9: continue
                groups[0] = np.r_[groups[0], vs]
        if o.get("ribs") and groups:
            # gear physics batch 1 (Kaelith's ragged wings, L126 again): with two wing pieces the ribs of BOTH wings are
            # separate islands outside the classifier's wing mask; each rib (an anchor-rigid island of <= 200 vertices and
            # at least "ribs" m long, inside a wing's bounds + 5 cm) rides the wing whose bounds hold most of it
            dom = self.body.dom; have = set(ids)
            lo = [P[g].min(0) - 0.05 for g in groups]; hi = [P[g].max(0) + 0.05 for g in groups]
            for il in np.unique(isl[isl >= 0]):
                if il in have: continue
                vs = np.nonzero(isl == il)[0]
                if len(vs) > 200 or np.ptp(P[vs], axis=0).max() < o["ribs"]: continue
                if np.mean([d == anchor for d in dom[vs]]) < 0.9: continue
                inside = [float(np.all((P[vs] >= lo[g]) & (P[vs] <= hi[g]), axis=1).mean()) for g in range(len(groups))]
                g = int(np.argmax(inside))
                if inside[g] < 0.6: continue
                groups[g] = np.r_[groups[g], vs]; have.add(il)
                self.report.append(dict(kind="wing-rib", wing=g, verts=int(len(vs))))
        if o.get("split_x"):
            # one piece that holds both wings (Ysabeau's fan, joined behind the spine): a chain per side of the anchor,
            # each rooted at its own point nearest the anchor; the shared middle stays on the anchor (the root band)
            groups = [h for g in groups for h in (g[P[g, 0] >= a[0]], g[P[g, 0] < a[0]]) if len(h) >= 20]
        total = 0
        for n_, vs in enumerate(groups[:5]):
            d = np.linalg.norm(P[vs] - a, axis=1); root = P[vs[np.argmin(d)]]
            if o.get("tuck", True):
                # hide the join (MODEL_STANDARD rule 3): move the whole wing so its root sinks 6 mm into the body surface
                # behind it (the nearest vertex of the body island); a wing left floating off the back reads as a separate
                # card from the side and the audit flags it
                body = np.nonzero(isl == np.bincount(isl[isl >= 0]).argmax())[0]
                near = body[np.linalg.norm(P[body] - root, axis=1) < 0.3]
                if len(near):
                    nb = P[near[np.argmin(np.linalg.norm(P[near] - root, axis=1))]]
                    gap = nb - root; gl = float(np.linalg.norm(gap))
                    if gl > 1e-4:
                        shift = gap + gap / gl * 0.006
                        P[vs] = P[vs] + shift; root = root + shift; self.moved = True
                        self.report.append(dict(kind="wing-tuck", moved_cm=round((gl + 0.006) * 100, 1)))
            far = np.linalg.norm(P[vs] - root, axis=1); tip = P[vs[np.argmax(far)]]
            pts = [root + (tip - root) * s for s in np.linspace(0, 1, J + 1)]
            jl = self.add_chain(35 + n_, anchor, pts)
            ax = tip - root; L = max(float(np.linalg.norm(ax)), 1e-3); ax /= L
            for i in vs:
                spv = np.clip(float(np.dot(P[i] - root, ax)) / L, 0, 1) * J
                ws = {}
                for bb in range(J):
                    tent = 1.0 if (bb == 0 and spv <= 0.5) or (bb == J - 1 and spv >= J - 0.5) else max(0.0, 1 - abs(spv - (bb + 0.5)))
                    if tent > 0: ws[jl[bb]] = tent
                f = float(np.clip(spv / 0.35, 0, 1))   # the first 12% of the wing stays on the anchor: hidden root
                if ws and f > 0: self.setw(i, ws, f)
            self.report.append(dict(kind="wing", chains=1, bones=J, joints=J, verts=int(len(vs)), length=round(L, 3)))
            total += J
        return total

    def tail_bones(self):
        """The rig's own tail_01.. chain (i3d_rig "tail") becomes spring chain 30 (+ a tip node); RigExtras then no
        longer sways it (it looks for tail_01)."""
        names = self.body.names; nodes = self.nodes
        tb = sorted(n for n in names if n.startswith("tail_"))
        for k_, n_ in enumerate(tb): nodes[names.index(n_)]["name"] = f"sb_30_{k_}"
        last = nodes[names.index(tb[-1])]; prevt = nodes[names.index(tb[-2])].get("translation", [0, -0.1, 0]) if len(tb) > 1 else [0, -0.1, 0]
        nodes.append({"name": f"sb_30_{len(tb)}", "translation": list(map(float, prevt))}); last.setdefault("children", []).append(len(nodes) - 1)
        self.report.append(dict(kind="tail", chains=1, bones=len(tb), joints=len(tb), verts=0, from_rig=True))
        return len(tb)

    def tube(self, e):
        """A tube fused into an image-to-3D shell (a long tail rigid on the pelvis; gear batch 2): picked by box, ordered by
        the distance ALONG the surface from where it leaves the body ("root": the box vertices nearest this point), so a
        curled tail gets a chain that follows its curl. J bones through the centres of J+1 slices of that distance; weights
        tent along it; the first "blend" of the length keeps the body weight, so the base cannot tear (L018)."""
        import heapq
        x0, x1, y0, y1, z0, z1 = e["box"]; P = self.P; wid = self.body.wid
        m = (P[:, 0] >= x0) & (P[:, 0] <= x1) & (P[:, 1] >= y0) & (P[:, 1] <= y1) & (P[:, 2] >= z0) & (P[:, 2] <= z1)
        for ex in e.get("exclude", []):
            a0, a1, b0, b1, c0, c1 = ex
            m &= ~((P[:, 0] >= a0) & (P[:, 0] <= a1) & (P[:, 1] >= b0) & (P[:, 1] <= b1) & (P[:, 2] >= c0) & (P[:, 2] <= c1))
        nw = int(wid.max()) + 1; mw = np.zeros(nw, bool); mw[wid[m]] = True
        Pw = np.zeros((nw, 3)); Pw[wid] = P
        adj = [[] for _ in range(nw)]
        for f in wid[self.h.F]:
            for a_, b_ in ((f[0], f[1]), (f[1], f[2]), (f[2], f[0])):
                if a_ != b_ and mw[a_] and mw[b_]: adj[a_].append(b_); adj[b_].append(a_)
        root = np.array(e["root"], float); cand = np.nonzero(mw)[0]
        d0 = np.linalg.norm(Pw[cand] - root, axis=1); seeds = cand[d0 < d0.min() + e.get("seed", 0.04)]
        dist = np.full(nw, np.inf); pq = []
        for s_ in seeds: dist[s_] = 0.0; pq.append((0.0, int(s_)))
        heapq.heapify(pq)
        while pq:
            d, u = heapq.heappop(pq)
            if d > dist[u]: continue
            for v in adj[u]:
                nd = d + float(np.linalg.norm(Pw[v] - Pw[u]))
                if nd < dist[v]: dist[v] = nd; heapq.heappush(pq, (nd, v))
        g = dist[wid]; sel = m & np.isfinite(g)
        if sel.sum() < 40: raise SystemExit(f"tube {e}: only {int(sel.sum())} connected vertices")
        L = float(np.percentile(g[sel], 99.5)); J = e.get("J", 5); pts = []
        for k_ in range(J + 1):
            s_ = L * k_ / J; band = sel & (np.abs(g - s_) < L / J * 0.35)
            if band.sum() < 3: band = sel & (np.abs(g - s_) < L / J * 0.7)
            pts.append(P[band].mean(0))
        jl = self.add_chain(e.get("k0", 30), e["anchor"], pts); blend = e.get("blend", 0.12)
        for i in np.nonzero(sel)[0]:
            spv = float(np.clip(g[i] / L, 0, 1)) * J; ws = {}
            for bb in range(J):
                tent = 1.0 if (bb == 0 and spv <= 0.5) or (bb == J - 1 and spv >= J - 0.5) else max(0.0, 1 - abs(spv - (bb + 0.5)))
                if tent > 0: ws[jl[bb]] = tent
            f_ = float(np.clip(g[i] / (L * blend), 0, 1))
            if ws and f_ > 0: self.setw(i, ws, f_)
        self.report.append(dict(kind=e["kind"], mode="tube", chains=1, bones=J, joints=J, verts=int(sel.sum()), length=round(L, 3),
                                dropped=int(m.sum() - sel.sum()), pts=[[round(float(c), 3) for c in p] for p in pts]))
        return J

    def boxes(self, ov):
        """Explicit parts for fused image-to-3D meshes, where the classifier only gives hints (L040): each entry names a
        kind, a box in glTF space [x0, x1, y0, y1, z0, z1] (y up, +z front), the anchor bone, the first chain number k0,
        K chains across x and J bones from "top" down to the part's lowest point (Gloam's tabard panels and key ring)."""
        total = 0
        for e in ov.get("boxes", []):
            if e.get("mode") == "tube": total += self.tube(e); continue
            x0, x1, y0, y1, z0, z1 = e["box"]; P = self.P
            m = (P[:, 0] >= x0) & (P[:, 0] <= x1) & (P[:, 1] >= y0) & (P[:, 1] <= y1) & (P[:, 2] >= z0) & (P[:, 2] <= z1)
            if e.get("dom"): m &= np.isin(self.body.dom, e["dom"])
            if e.get("layer"):
                # only the outer layer seen along z (a tabard panel over the legs): vertices within "layer" of the
                # front-most (z0 > 0) or back-most (z1 < 0) vertex of their 2 cm x/y cell
                sgn = 1.0 if z0 > 0 else -1.0; cell = 0.02
                key = np.floor(P[:, 0] / cell).astype(int) * 100003 + np.floor(P[:, 1] / cell).astype(int)
                best = {}
                for i in np.nonzero(m)[0]: best[key[i]] = max(best.get(key[i], -9.0), sgn * P[i, 2])
                m &= np.array([bool(m[i]) and sgn * P[i, 2] >= best[key[i]] - e["layer"] for i in range(len(P))])
            if e.get("rebind"):
                # cloth that bone heat gave to the legs (or elsewhere) rides the anchor before the chains go on, so the top
                # band blends into the anchor, not into a thigh (L018: legs splitting cloth)
                ai = self.body.names.index(e["anchor"]); ji = self.sk["joints"].index(ai)
                rb = [self.sk["joints"].index(self.body.names.index(n)) for n in e["rebind"]]
                for i in np.nonzero(m)[0]:
                    w = sum(self.W[i, q] for q in range(4) if int(self.J[i, q]) in rb)
                    if w <= 0: continue
                    ws = {}
                    for q in range(4):
                        if self.W[i, q] <= 0: continue
                        jj = ji if int(self.J[i, q]) in rb else int(self.J[i, q]); ws[jj] = ws.get(jj, 0) + self.W[i, q]
                    top = sorted(ws.items(), key=lambda kv: -kv[1])[:4]; s_ = sum(x for _, x in top)
                    self.J[i] = [k for k, _ in top] + [0] * (4 - len(top)); self.W[i] = [x / s_ for _, x in top] + [0.0] * (4 - len(top))
            j0 = len(self.sk["joints"])
            n = self.sheet(e["kind"], m, e["anchor"], e["k0"], e.get("K", 1), e.get("J", 2), e["top"],
                           top_band=tuple(e.get("top_band", (0.05, 0.15))), min_band=e.get("min_band", 8))
            if not n: raise SystemExit(f"box {e} built no chain")
            if e.get("cut"):
                # free the panel: faces below the chain roots that join a chained vertex to an unchained one (the fused
                # mesh's skin between the panel and a leg or a side flap) become degenerate, so the panel's edge swings
                # free instead of stretching a sheet to the leg (L018, L040)
                cw = np.zeros(len(P))
                for q in range(4): cw += np.where(self.J[:, q] >= j0, self.W[:, q], 0.0)
                F = self.h.F; c = cw[F]
                cut = (c.max(1) - c.min(1) > e["cut"]) & (P[F, 1].mean(1) < e["top"] - 0.05)
                # and the specks the cut leaves: chained islands of a few faces
                keep = ~cut & (F[:, 0] != F[:, 1]); lab = glbio.components(F[keep], self.body.wid)
                ids, cnt = np.unique(lab, return_counts=True); tiny = set(ids[cnt < 8])
                kf = np.nonzero(keep)[0]; specks = np.array([f for f, l in zip(kf, lab) if l in tiny and c[f].max() > 0.5], int)
                if len(specks): cut[specks] = True
                self.cut_faces = np.r_[getattr(self, "cut_faces", np.zeros(0, int)), np.nonzero(cut)[0]]
                self.report[-1]["cut_faces"] = int(cut.sum())
            total += n
        return total

    def build(self, ov):
        kinds = ov.get("chains", [])
        total = self.boxes(ov); flap_k = 55
        wo = ov.get("wing", {})
        if "wing" in kinds and wo.get("box") and not any(p["kind"] == "wing" for p in self.parts):
            # wings the classifier misses (a low-poly fan under its 150-vertex floor): picked by a box in glTF space
            # [x0, x1, y0, y1, z0, z1], as "boxes" picks fused cloth panels (L040)
            x0, x1, y0, y1, z0, z1 = wo["box"]; P = self.P
            m = (P[:, 0] >= x0) & (P[:, 0] <= x1) & (P[:, 1] >= y0) & (P[:, 1] <= y1) & (P[:, 2] >= z0) & (P[:, 2] <= z1)
            self.parts.append(dict(kind="wing", mask=m, anchor=wo.get("anchor", "spine_03"), bones=False))
        for p in self.parts:
            o = ov.get(p["kind"], {})
            if p["kind"] not in kinds: continue
            if p["kind"] == "cape": total += self.cape(p, o)
            elif p["kind"] == "hair": total += self.hair(p, o)
            elif p["kind"] == "flap" and flap_k < 70:
                n = self.flap(p, o, flap_k); flap_k += 1 if n else 0; total += n
            elif p["kind"] == "tail" and p.get("bones"): total += self.tail_bones()
            elif p["kind"] == "wing" and not p.get("bones"): total += self.wing(p, o)
        if total == 0: raise SystemExit("no chains built")
        if total > MAX_JOINTS: raise SystemExit(f"{total} spring joints > budget {MAX_JOINTS}")
        if len(self.sk["joints"]) > 255: raise SystemExit("too many joints for uint8")
        return total

    def save(self, dst):
        j, b = self.j, self.bin
        at = j["meshes"][0]["primitives"][0]["attributes"]
        write_acc(b, j, at["JOINTS_0"], self.J); write_acc(b, j, at["WEIGHTS_0"], self.W)
        if getattr(self, "moved", False): write_acc(b, j, at["POSITION"], self.P)   # wings tucked into the body (wing "tuck")
        if len(getattr(self, "cut_faces", [])):
            F = self.h.F.copy(); F[self.cut_faces] = F[self.cut_faces, :1]
            write_acc(b, j, j["meshes"][0]["primitives"][0]["indices"], F.ravel())
        if self.ibm_new:
            ai = self.sk["inverseBindMatrices"]; acc = j["accessors"][ai]; bv = j["bufferViews"][acc["bufferView"]]
            end = bv.get("byteOffset", 0) + bv["byteLength"]
            extra = b"".join(np.asarray(M.T, np.float32).tobytes() for M in self.ibm_new)
            if end == len(b) or end == j["buffers"][0]["byteLength"]:
                b = b[:end] + bytearray(extra)
                bv["byteLength"] += len(extra)
            else:
                # the IBM view is not last (a gltf-transform layout, e.g. Aveline's PR #22 GLB): copy it to the end,
                # 4-byte aligned, with the new matrices after it; the old bytes stay unused
                old = bytes(b[bv.get("byteOffset", 0) + acc.get("byteOffset", 0): bv.get("byteOffset", 0) + acc.get("byteOffset", 0) + acc["count"] * 64])
                b = bytearray(b) + bytearray((-len(b)) % 4)
                bv["byteOffset"] = len(b); acc["byteOffset"] = 0; bv.pop("byteStride", None)
                b += bytearray(old + extra); bv["byteLength"] = len(old) + len(extra)
            acc["count"] += len(self.ibm_new); j["buffers"][0]["byteLength"] = len(b)
        save(dst, j, b)


def load_overrides(path):
    return json.load(open(path)) if path and os.path.exists(path) else {}


def main():
    a = sys.argv[1:]
    src, dst, hid = a[:3]
    here = os.path.dirname(os.path.abspath(__file__))
    ovp = a[a.index("--overrides") + 1] if "--overrides" in a else os.path.join(here, "..", "models", "physics", "overrides.json")
    ov = load_overrides(ovp).get(hid)
    if not ov: raise SystemExit(f"{hid}: no physics overrides entry (classify first, then enable kinds)")
    bd = Builder(src, hid); n = bd.build(ov); bd.save(dst)
    print(json.dumps(dict(hero=hid, joints=n, chains=bd.report)))


if __name__ == "__main__":
    main()
