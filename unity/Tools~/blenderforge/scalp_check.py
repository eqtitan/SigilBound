"""Bare-scalp check for every hero (owner 2026-12-04: "See my image where hair should be on every model": hair must cover
the whole scalp to a natural hairline, so no bare skull shows above or behind the ear, at the sides or at the back;
MODEL_STANDARD.md section 4).

    bpyenv/Scripts/python scalp_check.py HEROES_HD_DIR [ids ...] [--json OUT] [--sheet DIR] [--limit 0.20]

Per hero (rest pose, shipped HD GLB + albedo):
  1. the head: triangles whose corners are all on the Head bone; the nose = the front-most head point near the Head
     joint's height, the eye line 3.5 cm above it;
  2. the skull zone: head triangles above the eye line and more than 6 cm behind the nose (temples back over the top,
     both sides above the ears, the back), plus the back of the head down to the nape (more than 12 cm behind the nose,
     down to 7 cm under the eye line), and round the ear (the head's side-most point near the eye line): the sideburn in
     front of it, the band over its top and the strip behind it (owner's hairline reference); the ear itself is left out;
  3. the hero's skin colour: the median texel colour of the cheeks and nose;
  4. bare: on kit heroes (separate hair, hats, helms over a full skin body) the face's own skin island in the skull zone;
     on image-to-3D soups (one fused mesh) the texels within the skin colour's reach;
  5. three orthographic id renders of everything near the head (left side, right side, back; painter's order) and, over
     the skull zone's visible pixels, the share whose texel colour is within the skin colour's reach (bare scalp).
Helmets, hoods, hats and hair are not skin-coloured, so covered heroes pass by themselves. The ear zones (sideburn, ear top,
behind the ear) are reported on their own (ear_share) and do not flag: they read ~100% bare on every kit head, the old ones
and the owner-approved ones alike (Morwenna v6, hair batch A), so they cannot tell good hair from bad. A hero is FLAGGED when the
worst view's bare share of the rest of the skull zone is over --limit (0.20: the approved look reads 0.11-0.18, the high
shells it replaced 0.33-0.41; owner approval of batch A, 2026-12-04) and the bare area is at least 20 cm2; heroes bald by design (shaved heads, skulls) are flagged too and need a call.
On kit heroes it also reports the likely cause first: how far the hair shell's back edge sits above the nape line
(shell_high_cm; Morwenna's was +7, fixed by moving the shell down, piece_fix hairDown).
--sheet writes one image per flagged hero (the three views, bare pixels in magenta) for the review.
"""
import sys, os, json, math, argparse
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glb_io as G  # noqa: E402


def _design_skin():
    """Skin tone per hero from the designs (concepts.json, new_heroes.json) and ubc_parts.SKIN (kit heroes)."""
    out = {}
    try:
        import ubc_parts as P
        root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "docs", "sigilbound", "concepts")
        for fn in ("concepts.json", "new_heroes.json"):
            p = os.path.join(root, fn)
            if not os.path.exists(p): continue
            j = json.load(open(p, encoding="utf8")); arr = j if isinstance(j, list) else (j.get("heroes") or list(j.values()))
            for d in arr:
                if isinstance(d, dict) and d.get("id") and d.get("skin"): out[d["id"]] = P.SKIN.get(d["skin"], d["skin"] if str(d["skin"]).startswith("#") else None)
    except Exception:
        pass
    return {k: v for k, v in out.items() if v}


DESIGN_SKIN = _design_skin()
MIN_CM2 = 20.0   # under this much bare scalp in all three views together a flag is a speck, not a bald patch


def _design_hair():
    out = {}
    root = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "docs", "sigilbound", "concepts")
    for fn in ("concepts.json", "new_heroes.json"):
        p = os.path.join(root, fn)
        if not os.path.exists(p): continue
        j = json.load(open(p, encoding="utf8")); arr = j if isinstance(j, list) else (j.get("heroes") or list(j.values()))
        for d in arr:
            hc = (d.get("hair") or {}).get("colour") if isinstance(d, dict) else None
            if hc and str(hc).startswith("#") and len(hc) == 7: out[d["id"]] = hc
    return out


DESIGN_HAIR = _design_hair()


def tri_colours(h, A):
    """Mean albedo colour per triangle from 7 samples (corners, edge midpoints, centre)."""
    H, W = A.shape[:2]
    T = h.UV[h.F]                                          # (n,3,2)
    pts = [T[:, 0], T[:, 1], T[:, 2], (T[:, 0] + T[:, 1]) / 2, (T[:, 1] + T[:, 2]) / 2, (T[:, 2] + T[:, 0]) / 2, T.mean(1)]
    # pull corner samples a little inside so a chart's padding is not sampled
    c = T.mean(1)
    acc = np.zeros((len(h.F), 3))
    for p in pts:
        q = p + (c - p) * 0.25
        x = np.clip((q[:, 0] * W).astype(int), 0, W - 1); y = np.clip((q[:, 1] * H).astype(int), 0, H - 1)
        acc += A[y, x]
    return acc / len(pts)


def check(glb, alb, limit, sheet=None, hid=""):
    h = G.Hero(glb); A = np.asarray(Image.open(alb).convert("RGB")).astype(float) / 255
    if "Head" not in h.jnames: return dict(hero=hid, status="no Head bone")
    V, F = h.V, h.F
    dom = h.J[np.arange(len(V)), h.W.argmax(1)]; dn = np.array([h.jnames[d] for d in dom])
    headF = np.all(dn[F] == "Head", axis=1)
    if headF.sum() < 50: return dict(hero=hid, status="tiny head")
    _, Gm = h.skin(); hj = Gm[h.names.index("Head")][:3, 3]
    C = V[F].mean(1)
    hv = np.unique(F[headF])
    near = hv[(V[hv, 1] > hj[1]) & (V[hv, 1] < hj[1] + 0.16) & (np.abs(V[hv, 0] - hj[0]) < 0.03)]
    if len(near) == 0: return dict(hero=hid, status="no face points")
    nose = V[near[np.argmax(V[near, 2])]]; eye_y = nose[1] + 0.035
    # skin colour: cheeks and nose (front 4 cm of the face, between the eye line and 6 cm below it)
    col = tri_colours(h, A)
    face = headF & (C[:, 2] > nose[2] - 0.04) & (C[:, 1] < eye_y) & (C[:, 1] > eye_y - 0.06)
    if face.sum() < 5: return dict(hero=hid, status="no face triangles")
    skin = np.median(col[face], 0); covered = False
    if skin @ [0.299, 0.587, 0.114] < 0.12:
        # a closed visor, mask or veil over the face: take the design skin tone at the bake's typical brightness instead
        covered = True
        tone = DESIGN_SKIN.get(hid)
        if tone is None: return dict(hero=hid, status="face covered, no design skin")
        skin = np.array([int(tone[i:i + 2], 16) for i in (1, 3, 5)]) / 255 * 0.55
    zone = headF & (((C[:, 1] > eye_y + 0.01) & (C[:, 2] < nose[2] - 0.06)) | ((C[:, 1] > eye_y - 0.07) & (C[:, 2] < nose[2] - 0.12)))
    # round the ear (owner 2026-12-04 hairline reference): the ear = the head's side-most point near the eye line; a
    # sideburn zone in front of it (no bare skin between the temple and the ear), the band over its top and the strip
    # behind it down to its bottom. The ear itself is left out.
    earz = np.zeros(len(F), bool)
    band = hv[(V[hv, 1] > eye_y - 0.06) & (V[hv, 1] < eye_y + 0.01)]
    ear_x = np.abs(V[band, 0]).max() if len(band) else 0
    if ear_x > 0.04:
        e_i = band[np.argmax(np.abs(V[band, 0]))]; ze, ye = V[e_i, 2], V[e_i, 1]
        ax = np.abs(C[:, 0])
        ear = (ax > ear_x - 0.014) & (np.abs(C[:, 2] - ze) < 0.032) & (np.abs(C[:, 1] - ye) < 0.045)
        side = headF & (ax > 0.04) & ~ear
        sideburn = side & (C[:, 2] > ze + 0.014) & (C[:, 2] < ze + 0.05) & (C[:, 1] > ye - 0.02) & (C[:, 1] < eye_y + 0.03)
        eartop = side & (np.abs(C[:, 2] - ze) < 0.035) & (C[:, 1] > ye + 0.03) & (C[:, 1] < eye_y + 0.05)
        behind = side & (C[:, 2] < ze - 0.022) & (C[:, 2] > ze - 0.07) & (C[:, 1] > ye - 0.035)
        earz = (sideburn | eartop | behind) & ~(zone & ~ear)
        zone = (zone & ~ear) | sideburn | eartop | behind
    dist = np.linalg.norm(col - skin, axis=1)
    # kit heroes (indexed meshes: hair, hats and helms are separate pieces over a full skin body): bare scalp is the face's
    # own skin island showing in the skull zone, whatever its colour (blond hair is skin-coloured, a painted scalp is still
    # bald). Image-to-3D heroes are one fused soup: there the texel colour has to decide.
    T0 = V[F]; fn = np.cross(T0[:, 1] - T0[:, 0], T0[:, 2] - T0[:, 0]); fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
    soup = float(np.mean(np.all(np.einsum("fkc,fc->fk", h.N[F], fn) > 0.999, axis=1))) >= 0.9 if h.N is not None else True
    skinlike = dist < max(0.09, 0.22 * np.linalg.norm(skin))
    hair = DESIGN_HAIR.get(hid)
    if hair is not None:   # blond or ginger hair can sit near the skin tone: a texel nearer the hair colour is hair
        hc = np.array([int(hair[i:i + 2], 16) for i in (1, 3, 5)]) / 255 * 0.55
        skinlike &= dist < np.linalg.norm(col - hc, axis=1)
    if soup:
        bare_t = zone & skinlike
        method = "colour"
    else:
        comp = G.components(F, G.weld(V))
        skin_isl = np.bincount(comp[face]).argmax()
        bare_t = zone & (comp == skin_isl) & skinlike
        method = "skin mesh + colour"
    # renders: everything above the shoulders (occluders: hair, gear, collars)
    cand = np.nonzero(C[:, 1] > hj[1] - 0.12)[0]
    x0, x1 = hj[0] - 0.2, hj[0] + 0.2; y0, y1 = hj[1] - 0.12, hj[1] + 0.32; S = 300 / (y1 - y0)
    views = []; worst = 0.0; worst_v = ""; tot_bare_px = 0; worst_ear = 0.0
    for name, az in (("left", 90), ("right", -90), ("back", 180)):
        a = math.radians(az); R1 = np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])
        P = (V - hj) @ R1.T; T = P[F[cand]]
        order = cand[np.argsort(T[:, :, 2].mean(1))]
        im = Image.new("I", (int((x1 - x0) * S), int((y1 - y0) * S)), -1); d = ImageDraw.Draw(im)
        for f in order:
            q = P[F[f]]
            d.polygon([((p[0] + hj[0] - x0) * S, (y1 - (p[1] + hj[1])) * S) for p in q], fill=int(f))
        ids = np.asarray(im)
        vis = ids >= 0
        z = np.zeros_like(vis); b = np.zeros_like(vis)
        z[vis] = zone[ids[vis]]; b[vis] = bare_t[ids[vis]]
        ez = np.zeros_like(vis); ez[vis] = earz[ids[vis]]
        share = (b & ~ez).sum() / max(1, (z & ~ez).sum())
        eshare = (b & ez).sum() / max(1, ez.sum()); worst_ear = max(worst_ear, eshare)
        tot_bare_px += int(b.sum())
        if share > worst: worst, worst_v = share, name
        views.append((name, ids, z, b, share))
    # cause first (owner: "move the 3d hair down"): on kit heroes the bare band is usually a hair shell placed too high. The
    # shell = the largest Head island (not the skin) reaching above the skull top; its back edge is compared with the
    # nape line (6 cm under the eye line) and its top with the skull top.
    shell_high = None
    if not soup:
        comp2 = G.components(F, G.weld(V)); skin_i = np.bincount(comp2[face]).argmax()
        skull_top = V[np.unique(F[comp2 == skin_i]), 1].max()
        best = None
        for c in np.unique(comp2[headF]):
            if c == skin_i: continue
            vs = np.unique(F[comp2 == c])
            if V[vs, 1].max() > skull_top and (best is None or len(vs) > best[1]): best = (c, len(vs))
        if best is not None:
            vs = np.unique(F[comp2 == best[0]]); back = vs[V[vs, 2] < nose[2] - 0.14]
            if len(back): shell_high = round(float((V[back, 1].min() - (eye_y - 0.06)) * 100), 1)
    px_cm2 = (1 / S * 100) ** 2
    res = dict(hero=hid, worst_view=worst_v, bare_share=round(float(worst), 3), ear_share=round(float(worst_ear), 3), bare_cm2=round(tot_bare_px * px_cm2, 1),
               skin=[round(float(v), 3) for v in skin], face_covered=covered, method=method, shell_high_cm=shell_high, flagged=bool(worst > limit and tot_bare_px * px_cm2 >= MIN_CM2))
    if sheet and res["flagged"]:
        tiles = []
        for name, ids, z, b, share in views:
            vis = ids >= 0; rgb = np.zeros(ids.shape + (3,))
            rgb[vis] = col[ids[vis]] * 1.6
            rgb[b] = [1, 0, 1]
            im = Image.fromarray((np.clip(rgb, 0, 1) * 255).astype(np.uint8)); ImageDraw.Draw(im).text((4, 4), f"{name} {share:.0%}", fill=(255, 255, 0))
            tiles.append(im)
        O = Image.new("RGB", (sum(t.width for t in tiles), tiles[0].height)); x = 0
        for t in tiles: O.paste(t, (x, 0)); x += t.width
        ImageDraw.Draw(O).text((4, O.height - 14), f"{hid}: bare scalp {worst:.0%} ({worst_v}), {res['bare_cm2']} cm2", fill=(255, 255, 255))
        O.save(os.path.join(sheet, f"scalp_{hid}.png"))
    return res


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("dir"); ap.add_argument("ids", nargs="*")
    ap.add_argument("--json"); ap.add_argument("--sheet"); ap.add_argument("--limit", type=float, default=0.20)
    a = ap.parse_args()
    ids = a.ids or sorted(f[8:-7] for f in os.listdir(a.dir) if f.startswith("SB_Hero_") and f.endswith("_HD.glb"))
    if a.sheet: os.makedirs(a.sheet, exist_ok=True)
    out = []
    for hid in ids:
        glb = os.path.join(a.dir, f"SB_Hero_{hid}_HD.glb"); alb = os.path.join(a.dir, f"SB_Hero_{hid}_HD_albedo.jpg")
        if not os.path.exists(alb): alb = alb[:-4] + ".png"
        try: r = check(glb, alb, a.limit, a.sheet, hid)
        except Exception as e: r = dict(hero=hid, status=f"error {type(e).__name__}: {e}")
        out.append(r)
        print(("FLAG " if r.get("flagged") else "ok   " if "bare_share" in r else "skip ") + hid, r.get("bare_share", r.get("status", "")), "ear", r.get("ear_share", ""), r.get("worst_view", ""), r.get("bare_cm2", ""), "(face covered)" if r.get("face_covered") else "", f"shell back edge {r['shell_high_cm']:+.1f} cm over the nape" if r.get("shell_high_cm") is not None else "", flush=True)
    fl = [r for r in out if r.get("flagged")]
    print(f"{len(fl)} of {len(out)} heroes flagged (bare scalp over {a.limit:.0%} of the skull zone in a side or back view)")
    if a.json: json.dump(out, open(a.json, "w"), indent=1)


if __name__ == "__main__":
    main()
