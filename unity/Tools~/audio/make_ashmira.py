"""Ashmira's six spells: sfx_ash_wind_<k>.ogg (the wind-up) and sfx_ash_land_<k>.ogg (the blow),
sfx_ash_hit.ogg (one foe catching fire) and sfx_ash_fin_<k>.ogg (her finishing move: 0 rage and leap, 1 the slow walk, 2 the kiss).

  AUDIO_SRC=~/.cache/sigil-audio-src ./fetch_sources.sh && python make_ashmira.py [out_dir] [k ...]

k: 0 Seed Toss, 1 Pomegranate Grace, 2 Ripen, 3 Seed-Blade, 4 Orchard Blaze, 5 Heart of the Pyre. Until now her sword swung with the
magic-orb sound, Orchard Blaze had no sound of its own and Ripen played the Ember Queen's cut. One family, two sides: the Orchard
Warden is wood, leaves, harp and a warm choir; the Ember Queen is steel, real fire and low brass. Both use D, as her old signatures.
Layers: CC0 recordings (sfx-kit booms, slams and whooshes; Kenney RPG Audio and Impact Sounds; a CC0 campfire) under voices made here
and in make_summon.py. Each wind-up swells to its peak at PEAK seconds (Client/Sound.AshSwell); each blow starts on its first sample.
"""
import os, sys
import numpy as np, soundfile as sf
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
_a = sys.argv; sys.argv = sys.argv[:1]
import sfx_ult as U                                    # noqa: E402
import make_hero_ults as H                             # noqa: E402
import stereo as ST                                    # noqa: E402
sys.argv = _a
from make_summon import SR, z, place, filt, expd, bell, harp, brass, choir, boom, timpani, sweep_air, sparkle, embers, reverb, midi   # noqa: E402
from sfx_measure import loudest, true_peak             # noqa: E402
OUT = os.path.join(HERE, "..", "..", "Assets", "Resources", "Audio")
PEAK = {0: 0.8, 1: 0.8, 2: 0.85, 3: 0.55, 4: 0.85, 5: 1.0}
SK, KR, KI = "sfx-kit/sounds/", "kenney-rpg/assets/kenney_rpgaudio/Audio/", "kenney-impact/sample/assets/audio/impact/"


def rec(path, ratio=1.0, ch=2): return ST.resample(ST.load(path, ch), ratio)
def unit(x): return x / (np.abs(x).max() + 1e-9)
def curve(n, pts): ts, v = zip(*pts); return np.interp(np.arange(n) / SR, ts, v)
def tail(x, sec, r=0.15): x = x[:int(sec * SR)].copy(); k = min(len(x), int(r * SR)); x[-k:] *= np.linspace(1, 0, k)[:, None]; return x


def fire(sec, env, seed, lo=180, hi=2600, crackle=40, campfire=0.5):
    """A blaze: turbulent noise that breathes and flutters, its pops, and a CC0 campfire recording underneath."""
    n = int(sec * SR); r = np.random.default_rng(seed); out = z(sec)
    for ch in range(2):
        x = r.standard_normal(n)
        breath = filt(r.standard_normal(n), "low", 5); flut = filt(r.standard_normal(n), "low", 24)
        mod = np.clip(1 + 0.55 * breath / (breath.std() + 1e-9) * 0.6 + 0.4 * flut / (flut.std() + 1e-9) * 0.6, 0.1, 3)
        out[:, ch] = (filt(x, "band", (lo, 700)) * 1.1 + filt(x, "band", (600, hi)) * 0.55) * mod
    out = unit(out); e = curve(n, env)[:, None]; out *= e
    c = ST.load("cc0-ambient/app/src/main/assets/ambient/scene_campfire.ogg", 2); i = r.integers(0, max(1, len(c) - n)); c = c[i:i + n]
    out[:len(c)] += unit(filt(c, "high", 250)) * campfire * e[:len(c)]
    for _ in range(int(crackle * sec)):                 # resin pops: a click with a short woody ring
        t0 = r.uniform(0, sec - 0.06); m = int(0.05 * SR); tt = np.arange(m) / SR; f = r.uniform(700, 2100)
        p = (filt(r.standard_normal(m), "band", (900, 3600)) * np.exp(-tt / 0.003) + 0.5 * np.sin(2 * np.pi * f * tt) * np.exp(-tt / 0.007)) * r.uniform(0.1, 0.7) ** 1.5
        place(out, p * e[int(t0 * SR), 0], t0, r.uniform(-0.9, 0.9))
    return out


def ignite(b, t0, size=1.0, seed=1):
    """The whoomp of fuel catching: air drawn in, a soft low punch, a wide breath of flame."""
    n = int(0.7 * size * SR); r = np.random.default_rng(seed); tt = np.arange(n) / SR
    for ch, pan in ((0, -0.5), (1, 0.5)):
        x = H.filt(r.standard_normal(n), "band", (140, 1500)); place(b, unit(x) * np.minimum(1, tt / 0.018) * np.exp(-tt / (0.16 * size)) * 0.7, t0, pan)
    f = 120 * np.exp(-tt / 0.09) + 52; s = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / (0.2 * size)) * np.minimum(1, tt / 0.004); place(b, np.tanh(2.4 * s) * 0.7, t0)


def whoosh(b, kind, t0, ratio=1.0, gain=0.8, pan=(-0.6, 0.6)):
    w = unit(ST.to_mono(rec(f"{SK}whooshes/whoosh-{kind}.wav", ratio))); p = np.linspace(pan[0], pan[1], len(w)); a = (p + 1) * np.pi / 4
    place(b, np.stack([w * np.cos(a), w * np.sin(a)], 1) * 1.3 * gain, t0)


def leaves(b, t0, sec, count, seed, gain=0.35):
    r = np.random.default_rng(seed)
    for _ in range(count):
        t = t0 + r.uniform(0, sec); m = int(r.uniform(0.02, 0.09) * SR); tt = np.arange(m) / SR
        place(b, filt(r.standard_normal(m), "band", (1500, 6500)) * np.sin(np.pi * tt / tt[-1]) ** 2 * r.uniform(0.2, 1) * gain * 0.4, t, r.uniform(-0.9, 0.9))


def wood(b, t0, count, sec, seed, gain=0.4):
    """Living wood stretching: slow creaks, a ladder of small ticks through a wooden body."""
    r = np.random.default_rng(seed)
    for i in range(count):
        t = t0 + sec * (i / count) ** 0.8 + r.uniform(0, 0.02); m = int(0.06 * SR); tt = np.arange(m) / SR; f = 230 + 260 * i / count + r.uniform(-20, 20)
        place(b, sum(a * np.sin(2 * np.pi * f * k * tt) * np.exp(-tt / d) for k, a, d in ((1, 1, .018), (2.7, .5, .01), (5.1, .3, .006))) * r.uniform(0.3, 1) * gain, t, r.uniform(-0.4, 0.4))


def pops(b, times, seed, gain=0.6):
    """Pomegranate seeds bursting: small, wet, pitched."""
    r = np.random.default_rng(seed)
    for t in times:
        m = int(0.12 * SR); tt = np.arange(m) / SR; f = r.uniform(300, 620)
        x = np.sin(2 * np.pi * np.cumsum(f * (1 + 1.4 * np.exp(-tt / 0.01))) / SR) * np.exp(-tt / 0.028) + 0.6 * filt(r.standard_normal(m), "band", (600, 2600)) * np.exp(-tt / 0.012)
        place(b, x * gain * r.uniform(0.6, 1), t, r.uniform(-0.6, 0.6))


def gather(b, peak, lo, hi, seed, gain=0.6, sec=None):
    n = int(peak * SR); r = np.random.default_rng(seed); w = sweep_air(peak * 1.35, lo, hi, seed); e = np.arange(len(w)) / (peak * SR); e = np.where(e < 1, np.clip(e, 0, 1) ** 1.8, np.exp(-(e - 1) * peak / 0.07))
    place(b, unit(w[::-1][::-1]) * e * gain, 0, -0.35); place(b, unit(sweep_air(peak * 1.35, lo * 1.3, hi * 1.2, seed + 1)) * e * gain, 0, 0.35)


def rwhoosh(b, kind, peak, gain): x = unit(rec(f"{SK}reverse-whooshes/reverse-whoosh-{kind}.wav")); i = int(np.argmax(np.abs(filt(x, 'low', 900)).sum(1))); t0 = peak - i / SR; x = x[int(max(0, -t0) * SR):]; place(b, x * gain, max(0, t0))


def ding(b, notes, t0, step, gain, tau=0.8, seed=0):
    for i, m in enumerate(notes): place(b, bell(m, 1.6, 0.8, tau) * gain * (1 - 0.06 * i), t0 + i * step, -0.6 + 1.2 * i / max(1, len(notes) - 1))


def slam(b, t0, kind, gain, ratio=1.0): place(b, unit(rec(f"{SK}{kind}.wav", ratio)) * gain, t0)


# ------------------------------------------------------------------ wind-ups
def wind0():   # three seeds spun in the fingers, the sparks taking hold, the throw
    b = z(1.3); ding(b, [74, 78, 81], 0.08, 0.17, 0.2, 0.35); gather(b, 0.72, 400, 1700, 11, 0.45); place(b, embers(0.9, 45, 12) * 0.5, 0.05); whoosh(b, "medium-hard", 0.66, 1.05, 0.9); return reverb(b, 0.9, 0.18, 13)
def wind1():   # leaves stirring and a harp climbing to the bloom
    b = z(1.7); leaves(b, 0.0, 1.2, 70, 21, 0.6); H.gliss(b, [62, 66, 69, 74, 78, 81], 0.12, 0.105, 0.42, 0.6); gather(b, 0.8, 350, 1300, 22, 0.28); place(b, choir([62, 69], 1.3, 0.7) * 0.7, 0.05); return reverb(b, 1.4, 0.32, 23)
def wind2():   # the tree growing: creaking wood, a root-deep note, a choir opening
    b = z(2.0); wood(b, 0.0, 34, 1.05, 31, 0.45); leaves(b, 0.3, 1.2, 90, 32, 0.55); place(b, choir([50, 57, 62, 66], 1.7, 0.8) * 1.3, 0.0); gather(b, 0.85, 250, 1100, 33, 0.35)
    H.gliss(b, [62, 66, 69, 74, 78, 81, 86], 0.25, 0.09, 0.32, 0.7); slam(b, 0.0, "booms-and-bass/bass-rumble-medium", 0.35); return reverb(b, 1.8, 0.36, 34)
def wind3():   # steel drawn through fire
    b = z(1.0); s = filt(unit(rec(KR + "drawKnife2.ogg", 0.85)), "high", 500); place(b, s * 0.5, 0.05); place(b, fire(0.9, [(0, 0), (0.5, 0.8), (0.62, 1), (0.9, 0)], 41), 0); whoosh(b, "fast-hard", 0.42, 0.8, 1.1); return reverb(b, 0.7, 0.15, 42)
def wind4():   # a low call, the fire drawn in, seeds let loose along the ground
    b = z(1.9); rwhoosh(b, "medium-strong", 0.85, 0.55); place(b, fire(1.7, [(0, 0), (0.85, 0.8), (1.3, 1), (1.7, 0)], 51, crackle=70), 0); H.horn(b, [(50, 0.1, 0.9), (57, 0.45, 0.8)], 1900, 0.45)
    pops(b, [0.86, 0.95, 1.04, 1.13, 1.22, 1.3], 52, 0.45); whoosh(b, "medium-hard", 0.72, 0.85, 0.8); return reverb(b, 1.2, 0.22, 53)
def wind5():   # everything pulled into the blade: embers, breath, a heart beating faster, then nothing for an instant
    b = z(1.35); rwhoosh(b, "long-strong", 1.0, 0.7); place(b, fire(1.05, [(0, 0), (0.95, 1), (1.02, 0.1), (1.05, 0)], 61, crackle=80), 0)
    for i, t in enumerate((0.05, 0.36, 0.62, 0.83)): place(b, timpani(33, 0.5) * (0.35 + 0.12 * i), t); place(b, boom(0.3, 62) * 0.3, t + 0.09)
    place(b, choir([50, 57, 62, 65], 1.1, 0.8, (500, 900, 2400)) * 1.3, 0); x = b.copy(); x[int(1.05 * SR):] *= 0.25; return reverb(x, 1.0, 0.2, 62)
# ------------------------------------------------------------------ blows
def land0():
    b = z(1.5); pops(b, [0, 0.035, 0.08], 71, 0.9); ignite(b, 0.0, 0.75, 72); place(b, unit(rec(KI + "impactPunch_medium_001.ogg")) * 0.5, 0); place(b, fire(1.4, [(0, 0.7), (0.25, 0.5), (1.4, 0)], 73, crackle=55) * 0.6, 0.02); return reverb(b, 0.9, 0.16, 74)
def land1():
    b = z(2.6); pops(b, [0, 0.05, 0.12, 0.2], 81, 0.5); place(b, choir([62, 66, 69, 74], 2.2, 0.06) * 1.9, 0); ding(b, [74, 78, 81, 86, 90], 0.0, 0.07, 0.34, 1.0); H.gliss(b, [62, 69, 74, 78], 0.0, 0.03, 0.5, 0.9); leaves(b, 0.05, 1.6, 90, 82, 0.7); place(b, sparkle(1.8, 40, 83) * 0.10, 0.1); return reverb(b, 2.0, 0.4, 84)
def land2():   # the blossom opening over the team; the ignition follows as sfx_transform_ashmira
    b = z(2.8); H.pop(b, 0.0, 0.6, 91); place(b, timpani(38, 1.6) * 0.45, 0); place(b, choir([50, 57, 62, 66, 69, 74], 2.4, 0.05) * 2.4, 0); H.horn(b, [(62, 0.0, 1.6), (69, 0.0, 1.6)], 2600, 0.4); ding(b, [74, 78, 81, 86, 90, 93], 0.02, 0.08, 0.32, 1.1); leaves(b, 0.0, 2.0, 140, 92, 0.8); place(b, sparkle(2.2, 60, 93) * 0.12, 0.1); return reverb(b, 2.4, 0.42, 94)
def land3():
    b = z(1.3); place(b, unit(ST.onset(ST.load(KR + "knifeSlice.ogg", 2))) * 0.8, 0); H.cuts(b, [0.03], [0.0], 3000, 0.9, 101); ignite(b, 0.02, 0.6, 102); place(b, unit(rec(KI + "impactPunch_heavy_001.ogg")) * 0.6, 0); place(b, fire(1.2, [(0, 0.8), (0.3, 0.45), (1.2, 0)], 103) * 0.6, 0.02); return reverb(b, 0.8, 0.15, 104)
def land4():
    b = z(2.6); slam(b, 0, "booms-and-bass/boom-hit-medium", 0.6)
    for i, t in enumerate((0.0, 0.09, 0.17, 0.34)): ignite(b, t, 0.9 + 0.15 * i, 111 + i)
    pops(b, [0.0, 0.1, 0.18, 0.35, 0.4], 115, 0.6); place(b, fire(2.5, [(0, 1), (0.5, 0.85), (1.3, 0.35), (2.5, 0)], 116, crackle=75) * 1.0, 0.0); H.horn(b, [(50, 0.0, 1.4), (57, 0.0, 1.4), (62, 0.1, 1.3)], 2400, 0.4); return reverb(b, 1.5, 0.22, 117)
def land5():   # the cut, one held breath (0.13 s, as the light holds), then the pyre
    G = 0.13; b = z(4.0); place(b, unit(ST.onset(ST.load(KR + "knifeSlice2.ogg", 2))) * 0.8, 0); H.cuts(b, [0.02], [0.0], 3600, 1.0, 121); place(b, bell(86, 1.4, 1, 0.7) * 0.25, 0.01)
    slam(b, G, "cinematic-hits/cinematic-slam-massive", 0.85); slam(b, G, "booms-and-bass/boom-drop-strong", 0.6); ignite(b, G, 1.7, 122); ignite(b, G + 0.1, 1.3, 123); place(b, timpani(33, 1.8) * 0.6, G)
    H.roar(b, 78, G, 1.6, 0.55, 0.55, 124); place(b, fire(3.7, [(0, 1), (0.9, 0.9), (1.9, 0.4), (3.7, 0)], 125, crackle=85) * 1.15, G); H.horn(b, [(50, G, 1.9), (57, G, 1.9), (62, G + 0.05, 1.9), (65, G + 0.05, 1.9)], 2800, 0.5); place(b, choir([50, 57, 62, 65, 69], 2.4, 0.08, (600, 1050, 2400)) * 1.9, G)
    H.rocks(b, G + 0.15, 1.3, 26, 0.3, 126); return reverb(b, 2.4, 0.3, 127)


def fin0():   # the finishing move's rage (SkillFx.FinRage 1.1 s, FinLeap 0.75 s): a furnace growl climbing, a heart speeding up, the leap, and the fire dying away under it
    b = z(2.3); H.roar(b, 52, 0.05, 0.5, 0.30, 0.7, 141); H.roar(b, 62, 0.35, 0.6, 0.45, 0.9, 142); H.roar(b, 84, 0.7, 0.6, 0.85, 0.7, 143); H.roar(b, 126, 0.74, 0.5, 0.45, 0.6, 144)
    place(b, fire(1.9, [(0, 0.1), (1.0, 0.9), (1.12, 1), (1.4, 0.35), (1.9, 0)], 145, crackle=80) * 0.8, 0); t = 0.05
    for i in range(5): place(b, timpani(33, 0.5) * (0.25 + 0.1 * i), t); t += 0.28 - 0.03 * i
    rwhoosh(b, "medium-strong", 1.1, 0.5); ignite(b, 1.1, 0.9, 146); whoosh(b, "medium-soft", 1.15, 0.7, 0.8); return reverb(b, 1.6, 0.22, 147)
def fin1():   # the charm (FinWalk 4.2 s): hushed on purpose, her voice sits on top. A slow heart, one low warm chord, a few far harp notes, her steps
    b = z(5.4); n = int(5.0 * SR); e = curve(n, [(0, 0), (1.2, 0.8), (4.0, 1), (5.0, 0)])[:, None]
    for m, g in ((38, 0.5), (45, 0.35), (53, 0.22), (57, 0.16)): x = unit(choir([m], 5.0))[:n]; b[:len(x)] += (x if x.ndim == 2 else x[:, None]) * g * e[:len(x)]
    for t, m in ((0.05, 62), (0.2, 65), (0.35, 69), (2.0, 74), (3.75, 70), (3.95, 69)): place(b, harp(m, 1.8) * 0.32, t, -0.3 if m % 2 else 0.3)
    for i in range(5): place(b, timpani(33, 0.35) * 0.34, 0.3 + i * 0.95); place(b, timpani(31, 0.3) * 0.2, 0.52 + i * 0.95)
    for i in range(8): place(b, unit(rec(KI + "footstep_concrete_00%d.ogg" % (i % 4), 0.9)) * 0.12, 0.25 + 0.5 * i, -0.4 + 0.1 * i)
    return reverb(b, 2.4, 0.35, 151)
def fin2():   # the kiss: a breath of silence with one bell (0 to FinKiss 0.8 s), then the foe comes apart, a soft bloom and petals, no blast
    b = z(4.2); place(b, bell(86, 1.6) * 0.35, 0.02); place(b, sweep_air(0.8, 400, 3000)[: int(0.8 * SR)] * 0.25, 0.0)
    place(b, boom(0.9, 44) * 0.8, 0.8); ignite(b, 0.8, 0.8, 161); x = fire(1.8, [(0, 0.9), (0.5, 0.5), (1.8, 0)], 162, crackle=30); place(b, x * 0.4, 0.8)
    for i, m in enumerate((62, 69, 74, 78, 81)): place(b, harp(m, 2.2) * 0.45, 0.8 + 0.045 * i, -0.5 + 0.25 * i)
    n = int(2.4 * SR); c = unit(choir([62, 66, 69], 2.4))[:n]; place(b, (c if c.ndim == 1 else c.mean(1)) * curve(len(c), [(0, 0.8), (0.3, 1), (2.4, 0)]) * 0.35, 0.8); rwhoosh(b, "medium-strong", 0.8, 0.45); return reverb(b, 2.2, 0.3, 163)
def hit0():   # one foe catching fire inside a bigger spell: a soft thump, a spit of flame
    b = z(0.6); ignite(b, 0.0, 0.5, 131); pops(b, [0.0, 0.03], 132, 0.5); place(b, fire(0.55, [(0, 0.8), (0.55, 0)], 133, crackle=60) * 0.5, 0); return reverb(b, 0.5, 0.1, 134)


TARGET = {"fin": {0: -13.5, 1: -21, 2: -12}, "hit": {0: -15}, "wind": {0: -19, 1: -19, 2: -15, 3: -17, 4: -13.5, 5: -13}, "land": {0: -15.5, 1: -15, 2: -12, 3: -15, 4: -11, 5: -9.5}}   # loudest 400 ms, LUFS as played


def finish(x, target):
    k = int(0.0015 * SR); x[:k] *= np.linspace(0, 1, k)[:, None]; k = int(0.25 * SR); x[-k:] *= np.linspace(1, 0, k)[:, None]; x = filt(x, "high", 32)
    x = unit(x); X = np.tanh(1.5 * x) / 1.5; g = target - loudest(X, SR); y = X
    for _ in range(6):
        y = U.limit(X * 10 ** (g / 20), SR, -1.6); d = target - loudest(y, SR)
        if abs(d) < 0.2: break
        g += d
    return y


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else OUT; ks = [int(a) for a in sys.argv[2:]] or range(6); os.makedirs(out, exist_ok=True)
    for kind in ("wind", "land", "hit", "fin"):
        for k in ks:
            if k not in TARGET[kind]: continue
            y = finish(globals()[f"{kind}{k}"](), TARGET[kind][k]); p = os.path.join(out, "sfx_ash_hit.ogg" if kind == "hit" else f"sfx_ash_{kind}_{k}.ogg"); sf.write(p, y, SR, format="OGG", subtype="VORBIS", compression_level=0.4)
            d, _ = sf.read(p, always_2d=True); e = np.abs(filt(d, "low", 2500)).max(1); w = int(0.05 * SR); pk = np.argmax(np.convolve(e, np.ones(w) / w, "same")) / SR
            hi = filt(d, "high", 400); print(f"{kind}{k} {len(d)/SR:.2f}s loud {loudest(d, SR):.1f} tp {true_peak(d, SR):.1f} peak@{pk:.2f} phone {loudest(hi, SR):.1f} {os.path.getsize(p)//1024}KB")
