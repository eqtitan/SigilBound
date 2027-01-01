"""Gloam's paint, worked out at each point of the sculpt: worn colour, light from above, ink in the creases, hatching where the form turns
under, thread, stains and scratches. colour(P, N, m, ...) -> albedo 0..1, metal, smoothness, glow."""
import numpy as np, gloam_body as B
from gloam_shapes import A, ss, bump, noise, fbm, stitches
BASE = {B.SKIN: (.205, .232, .285), B.LINEN: (.470, .435, .375), B.HIDE: (.500, .465, .405), B.CLAW: (.535, .500, .430), B.VEIN: (.30, .95, .85), B.IRON: (.20, .21, .24), B.STEEL: (.42, .43, .46), B.STRAP: (.135, .100, .085), B.SOLE: (.060, .055, .060),
        B.TUNIC: (.262, .148, .335), B.TRIM: (.490, .350, .235), B.UNDER: (.30, .29, .30), B.BELT: (.105, .090, .090)}
# gloves and claws (owner, 2027-01-01: the exact yellow of his pictures). Lit claw in the pictures: #FCCF38, hue 44 (38 to 51 over eight hands).
# Measured on film, the game's light multiplies his hands by about 3.9 in linear light, evenly over the channels: the lit half of the paint has to sit at #896F1A.
YELLOW, OCHRE = np.array([.590, .474, .112]), np.array([.330, .215, .060])
METAL = {B.STEEL: (.9, .55), B.CLAW: (0, .44), B.VEIN: (0, .5), B.STRAP: (0, .38), B.BELT: (0, .40), B.TUNIC: (0, .22), B.SKIN: (0, .34), B.HIDE: (0, .30)}
def mix(c, k, w): w = np.clip(w, 0, 1)[:, None]; return c * (1 - w) + np.asarray(k) * w


def seams(P):
    """the seams of the second skin: (distance across, distance along) of the nearest one"""
    x, y, z = P.T; out = []
    out.append((x, y + z * .5, (y < -.30) & (y > -.80)))                                                                        # nape to brow
    q = P - B.S; a = q @ B.ua; side = q @ B.N_(np.cross(B.ua, B.out)); out.append((side + .012 * np.sin(20 * a), a, (q @ B.out > .03) & (a > -.08) & (a < .34) & (P[:, 0] > .3)))                    # outside of the arm
    t = B.N_(B.KN - B.H); q = P - B.H; a = q @ t; s = np.cross(t, B.BO); out.append((q @ B.N_(s) - .02 + .010 * np.sin(24 * a), a, (q @ B.BO > .03) & (P[:, 2] < .74)))                      # outside of the thigh
    h = np.stack(B._hl(P), 1); out.append((h[:, 2] - .02 - .35 * (h[:, 1] - .10) + .006 * np.sin(40 * h[:, 1]), h[:, 1], (h[:, 1] > .125) & (h[:, 1] < .34) & (np.abs(h[:, 0]) > .08)))     # from the corner of the grin round the neck
    d = np.full(len(P), 1.); l = np.zeros(len(P))
    for a, b, on in out: m = on & (np.abs(a) < np.abs(d)); d[m] = a[m]; l[m] = b[m]
    return d, l


def colour(P, N, m, L, V, torso, occ, P0):
    """occ: how closed in each point is at 1.5, 4, 9 and 20 cm"""
    ta = ((P - B.E) @ B.fa) / B.FL; ra = np.linalg.norm(P - B.E - ((P - B.E) @ B.fa)[:, None] * B.fa, axis=1); cuff = (ta > .86) & (ta < 1.35) & (ra < .30); m = np.where((m == B.SKIN) & cuff, B.LINEN, m)   # the arm's end shows in the cuff: linen, or it reads as a hole
    yel = (m == B.HIDE) | (m == B.CLAW) | ((m == B.LINEN) & ~((P[:, 2] < .5) & (P[:, 1] > -.6) & (P[:, 0] < .62)))
    n1, n2, n3 = fbm(P, 9, 51, 3), fbm(P, 48, 52, 2), noise(P, 3.2, 53); c = np.array([BASE.get(k, (.5, .5, .5)) for k in range(17)])[m].copy(); c[yel] = YELLOW; c[m == B.CLAW] *= .90; gl = np.zeros(len(P)); skin, tun, lin = m == B.SKIN, m == B.TUNIC, m == B.LINEN; me = np.array([METAL.get(k, (0, .2))[0] for k in range(17)])[m]; sm = np.array([METAL.get(k, (0, .2))[1] for k in range(17)])[m]
    up = N @ B.N_((.10, -.38, .92)); tone = np.clip(.5 + .5 * up, 0, 1)
    # cloth and hide of their own
    c *= (1 + .13 * n1 + .07 * n2)[:, None]
    boots = lin & (P[:, 2] < .5) & (P[:, 1] > -.6) & (P[:, 0] < .62); c = mix(c, c * [.80, .72, .62], boots * 1.); c = mix(c, [.23, .19, .155], lin * ~yel * np.clip(.15 + 1.1 * n1 - .2 * n2, 0, .65)); c = mix(c, OCHRE, yel * np.where(m == B.CLAW, .3, 1.) * np.clip(.04 + .8 * n1 - .2 * n2, 0, .45)); weave = np.sin(P[:, 0] * 1100) * np.sin((P[:, 2] + .4 * P[:, 1]) * 1100); c *= (1 + .06 * weave * (lin | tun))[:, None]
    c = mix(c, [.285, .325, .390], skin * np.clip(n1 * 1.2, 0, .5)); c = mix(c, [.105, .112, .145], skin * np.clip(-n1 * 1.1 + .3 * n3, 0, .5))
    if tun.any():
        hole, col, tr = B.tunic_lines(P, L, V); edge = np.minimum(np.abs(hole + .016) - .013, np.abs(col + .016) - .014); trim = np.where(L > B.LB, np.abs(tr) - .0135, 1.); t = tun * ss(.0015, -.0015, np.minimum(edge, trim)); c = mix(c, c * [.62, .60, .66], tun * ss(-.005, .02, tr) * .75)
        thr = .5 + .5 * np.sin((L + P[:, 0] * .7) * 900); c = mix(c, np.array(BASE[B.TRIM]) * (.80 + .25 * thr + .15 * n1)[:, None], t); sm = sm + .10 * t; c = mix(c, c * .35, tun * bump(np.minimum(np.abs(edge), np.abs(trim)), .0028) * .8)
    # light painted in: his own from above, cool below
    lift = .52 + .86 * tone ** 1.35; c = c * np.stack([lift, lift * (1 + .02 * (1 - tone)), lift * (1 + .10 * (1 - tone))], 1)
    # worn edges
    wear = np.clip(-occ[4] , 0, 1); c = c + (wear * np.where(m == B.CLAW, .14, np.where(np.isin(m, (B.STEEL, B.STRAP, B.BELT)), .24, np.where(skin, .13, .16))) * (.7 + .5 * n2))[:, None] * np.where(yel[:, None], [1., .84, .30], [.92, .97, 1.])
    # shadow gathered in the hollows, then ink
    deep = .34 * occ[0] + .30 * occ[1] + .26 * occ[2] + .22 * occ[3]; c = c * np.clip(1.12 - .92 * deep, .12, 1.2)[:, None]
    ink = ss(.42, .64, occ[0] * .55 + occ[1] * .52 + occ[2] * .16 + .13 * n2 + .06 * n1 - .10 * tone); dark = np.array([.030, .028, .045]); soft = skin | tun | lin | (m == B.HIDE); mitt = (lin & ~boots) | (m == B.HIDE); c = mix(c, dark, ink * soft * np.where(cuff & lin, .20, np.where(mitt, .45, .93)))   # his gloves turn their undersides to the ultimate's camera: any darker and the cuff reads as an empty hole
    fi = m == B.HIDE; c = mix(c, dark, fi * ss(.30, .62, occ[0] + .08 * n2) * .7)
    qf = (P - B.W) / B.FS; kf, tf = qf @ B.HK, qf @ B.HT; gap = np.abs(tf + .098); c = mix(c, dark, fi * bump(gap, .0045 + .004 * ss(.2, .28, kf)) * ss(.10, .17, kf) * (tf < .10) * .95)
    # hatching: short strokes down the form where it turns under
    hs = np.sin((P @ A(.62, .55, .56)) * 2 * np.pi / .0145 + 1.3 * noise(P, 9, 61)); hs2 = np.sin((P @ A(-.60, .62, .50)) * 2 * np.pi / .0145 + 1.3 * noise(P, 9, 62)); sh = np.clip(.95 * (1 - tone) + .75 * deep - .33 + .16 * n1, 0, 1); br = ss(-.35, .25, noise(P, 26, 63))
    hat = ss(.0, .30, hs - (1 - 1.45 * sh)) * br * ss(.16, .30, sh); hat = np.maximum(hat, ss(.0, .30, hs2 - (1.35 - 1.45 * sh)) * br * ss(.45, .6, sh)); c = mix(c, dark, hat * (skin * .72 + tun * .55 + lin * .35 + ((m == B.HIDE) | (m == B.CLAW)) * .55))
    # seams and their thread
    d, l = seams(P); lace = stitches(l, d, .034, .0050, .021) * skin; c = mix(c, dark, skin * bump(d, .0052) * .95); c = mix(c, c * .35, skin * stitches(l + .0035, d - .002, .034, .0075, .024) * .8); c = mix(c, np.array([.62, .56, .45]), lace)
    # threads that stray from the frayed cuffs up the arm and the leg
    q = P - B.E; t = (q @ B.fa) / B.FL; v = q - (q @ B.fa)[:, None] * B.fa; th = np.arctan2(v @ B.out, v @ B.ff_); far = np.clip((.34 - t) * B.FL / .17, 0, 1); on = skin & (np.linalg.norm(v, axis=1) < .30) & (P[:, 0] > .4) & (P[:, 2] > .5)
    st = np.minimum(np.abs((th * 2.4 + .55 * noise(np.stack([th * 1.2, t * 7, 0 * t], 1), 1, 71) + .9 * t) % 1 - .5), np.abs((th * 1.7 - .8 * noise(np.stack([th, t * 6, 0 * t], 1), 1, 72) - 1.6 * t) % 1 - .5)); w = .085 * (1 - far) ** .8; ln = noise(np.stack([np.floor(th * 2.4 + .5), 0 * t, 0 * t], 1), 1.7, 73) * .35 + .65
    c = mix(c, dark, on * ss(w + .05, w + .01, st) * (far < ln)); c = mix(c, [.48, .36, .10], on * ss(w * .55, w * .3, st) * (far < ln * .9))
    # the claw: cold light along the ridge, scratches
    cl = m == B.CLAW; s = np.clip(noise(P * A(1.2, 1.2, 1), 60, 64) - .45, 0, 1); c = c * (1 - .15 * cl * s)[:, None]; v = m == B.VEIN; c[v] = BASE[B.VEIN]; gl[v] = .85
    # the glove: rust and ink where it was torn, long ink folds, short strokes under the claw
    q = P - B.E; t = (q @ B.fa) / B.FL; v = q - (q @ B.fa)[:, None] * B.fa; th = np.arctan2(v @ B.out, v @ B.ff_); glove = ((m == B.LINEN) & ~boots) | (m == B.HIDE) | (m == B.CLAW); up_ = np.clip((.98 - t) / .62, 0, 1) * glove
    c = mix(c, [.400, .185, .050], up_ * (.78 + .35 * n1)); st = np.abs((th * 3.1 + .8 * noise(np.stack([th * 1.3, t * 5, 0 * t], 1), 1, 91)) % 1 - .5); ln = .55 * noise(np.stack([np.floor(th * 3.1), 0 * t, 0 * t], 1), 1.7, 92); wd = .30 * np.clip((.74 + .30 * ln - t) / .44, 0, 1); c = mix(c, dark, glove * ss(wd + .06, wd, st) * (wd > .01) * .95)
    K_ = (P - B.W) / B.FS; fl = np.abs(np.sin(t * 9 + 1.4 * np.sin(th + .6) + 2.2 * noise(P, 5, 3))); c = mix(c, dark, glove * (m == B.LINEN) * ss(.13, .04, fl) * ss(-.2, .3, noise(P, 7, 93)) * .9)
    side = N @ B.HB; und = (m == B.CLAW) * bump(side - .30, .30); hs3 = np.sin((K_ @ B.HK) * 2 * np.pi / .030 + 1.2 * noise(P, 9, 94)); c = mix(c, dark, und * ss(.1, .4, hs3 - .2 - 1.2 * np.abs(side - .30)) * ss(.54, .30, K_ @ B.HK) * .85)
    # the face
    x, y, z = B._hl(P0); f = skin & (y < .24) & (np.abs(x) < .24) & (z > -.34) & (z < .16)
    if f.any():
        i = np.where(f)[0]; g = B.face(x[i], y[i], z[i]); cc = c[i]; r = g["round"]; mo, to = g["mouth"], g["tooth"]; zz, mm = g["zz"], g["m"]
        ivory = np.array([.95, .92, .83]) * (1.03 - .20 * np.clip(mm, 0, 1) ** 2 - .16 * ss(.0, .25, .25 - g["t"]))[:, None]; ivory = ivory * (1 + .04 * n2[i] + .05 * n1[i])[:, None]; ivory = mix(ivory, [.56, .47, .33], ss(.80, 1.05, g["t"] + .10 * n2[i]) * .5)
        cc = mix(cc, dark, bump(z[i] - B.ROOF - .004, .009) * (y[i] < B.BACK + .02) * .95); cc = mix(cc, ivory, ss(.3, .6, mo)); cc = mix(cc, dark, ss(.35, .7, g["gap"]) * mo); cc = mix(cc, dark, mo * ss(.35, .0, r * 0 + B.N_([0, 1, 0]) @ N[i].T * -1 + 1) * .0); under = ((y[i] - B.BACK) * B.TALL - (z[i] - B.ROOF) * (B.FRONT + .02)) / np.hypot(B.FRONT + .02, B.TALL); cc = mix(cc, dark, mo * ss(-.010, -.003, under) * .96)
        e = g["eye"]; cc = mix(cc, dark, np.clip(g["socket"] * 1.5, 0, .96)); core = ss(.5, .95, e); cc = mix(cc, [.16, .72, .68], core); cc = mix(cc, [.80, 1., .96], ss(.55, 1., core * ss(.0, .010, .0085 - np.abs(z[i] - g['ez']))) * .9); gl[i] = np.maximum(gl[i], core); sm[i] = np.where(to > .5, .62, sm[i]); sm[i] = np.where(core > .5, .5, sm[i])
        c[i] = cc
    return np.clip(c, 0, 1), me, np.clip(sm * (1 - .4 * occ[0]) + .05 * n2, 0, 1), gl
