"""cape_calm.py - mark a hero's spring cape as calm cloth (mesh colour blue 0) for the shader's _CalmMark (HeroModels.CalmMarkOf).

In sun the edge lights (sheen, rim, the dark-paint rim boost) turn a cape pale where it turns edge-on to the camera: Augustin's
crimson cape read pale pink to near-white edge-on in turntable frames 010 and 022 of build 51168296202 (L519). Marked cloth keeps
only the hero's CalmMarkOf share of those terms there; facing cloth keeps all of them.

The cape is the whole connected piece that carries the cape-kind sb_2x spring bones (as cape_paint.py picks it). A hero without COLOR_0 gets one:
white (every other part shades as before: green 1 = no cloth lift mark, alpha 1 = no soft shade), blue 0 on the cape's points. A hero
that has COLOR_0 keeps its red, green and alpha; only blue changes.
Usage: python cape_calm.py heroes_hd/SB_Hero_augustin_HD.glb      (in place; needs a CalmMarkOf row for the hero to take effect)
       python cape_calm.py heroes_hd/SB_Hero_augustin_HD.glb --cloth   also green 0 on the same points: dark cloth for the shader's
       _ClothLift (HeroModels.ClothLiftOf, L487). In full sun Augustin's crimson read salmon red (lightness 0.44-0.55, build 51337300844)
       against 0.34 on his card: the battle lifts for dark paint added grey to it. Gold trim and emblem are bright, so the lift barely acts there.
"""
import sys
import numpy as np
import glb_io as G


def main(path, cloth=False):
    H = G.Hero(path); j, b = G.load(path); b = bytearray(b)
    # cape chains only (sb_20..sb_29, Core/Rig/RigChains): a tail on its own chain (sb_30, Augustin since tail_shrink.py) is part of the body piece
    cb = [i for i, x in enumerate(H.jnames) if x.startswith("sb_2") and len(x.split("_")[1]) == 2]
    if not cb: raise SystemExit("no sb_ spring bones: no cape to mark")
    cape = (np.isin(H.J, cb) * H.W).sum(1)[H.F].mean(1) > .5
    comp = G.components(H.F, G.weld(H.V, 1e-5)); whole = np.isin(comp, np.unique(comp[cape]))
    pts = np.unique(H.F[whole])
    prims = [p for m in j["meshes"] for p in m["primitives"] if "WEIGHTS_0" in p["attributes"]]
    if len(prims) != 1: raise SystemExit(f"expected one skinned primitive, found {len(prims)}")
    at = prims[0]["attributes"]; n = j["accessors"][at["POSITION"]]["count"]
    if n != len(H.V): raise SystemExit("vertex count differs from glb_io's view of the hero")
    if "COLOR_0" in at:
        col = np.asarray(G.acc(j, b, at["COLOR_0"]), float)
        if col.shape[1] == 3: raise SystemExit("COLOR_0 is RGB; this tool writes RGBA")
        col[:, 2] = 1; col[pts, 2] = 0
        if cloth: col[:, 1] = 1; col[pts, 1] = 0
        G.write_acc(b, j, at["COLOR_0"], col)
    else:
        col = np.full((n, 4), 255, np.uint8); col[pts, 2] = 0
        if cloth: col[pts, 1] = 0
        b += b"\0" * ((4 - len(b) % 4) % 4); off = len(b); blob = col.tobytes(); b += blob
        j["bufferViews"].append({"buffer": 0, "byteOffset": off, "byteLength": len(blob), "target": 34962})
        j["accessors"].append({"bufferView": len(j["bufferViews"]) - 1, "componentType": 5121, "normalized": True, "count": n, "type": "VEC4"})
        at["COLOR_0"] = len(j["accessors"]) - 1; j["buffers"][0]["byteLength"] = len(b)
    G.save(path, j, b)
    print(f"{path}: cape {int(whole.sum())} triangles, {len(pts)} of {n} points marked calm (blue 0){' and dark cloth (green 0)' if cloth else ''}")


if __name__ == "__main__": main(sys.argv[1], "--cloth" in sys.argv)
