"""Arena life sounds (2026-12-05): the calls of #118's arena creatures and the crows over Thornwick Road and Wraithmoor.

  python make_life.py [out_dir] [set ...]        (default Assets/Resources/Audio)
  python make_life.py table [audio_dir] [csv]    the measurement table Tests~/LifeAudioTests.cs checks

  life_bird (x4)        a songbird's short whistled phrase (2026-12-26), low like a thrush so it never turns shrill
  life_owl (x2)         an owl far off over the night forest and the night meadow (2026-12-26)

Synthesized in numpy/scipy (make_summon.py's helpers; no samples, project work). Mono one-shots heard now and then from
where the creature is on screen (Core/CritterAudio, Sound.Scene), quiet enough to sit inside the ambience bed:
  life_gull (x3)        a gull's yelps over the harbour and the coast
  life_hawk (x2)        a hawk's far, falling cry over the crag and the ember groves
  life_crab (x3)        a crab's dry clicks on the shingle (very quiet)
  life_frog (x3)        a frog's croak in the fens
  life_salamander (x2)  an ember salamander's soft hiss and crackle
  life_crow (x2)        crows far off: a scatter over the Thornwick Road forest and the Wraithmoor moor
Levels: loudest 400 ms as played -22 to -28 LUFS (the beds sit at -24 integrated; under the battle music they need it), true peak <= -6 dBTP, the 2-5 kHz band
under -9 dB of each file, audible on a phone (the calls live in 400 Hz - 2 kHz).
"""
import os, sys, hashlib
import numpy as np
import soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from sfx_measure import loudest, true_peak, harshness   # noqa: E402
from make_summon import SR, filt, expd, reverb, limit, place, z, embers   # noqa: E402

OUT = os.path.join(HERE, "..", "..", "Assets", "Resources", "Audio")
CEIL = -6.5
SETS = {"life_gull": (3, -22.0), "life_hawk": (2, -25.0), "life_crab": (3, -28.0), "life_frog": (3, -23.0),
        "life_salamander": (2, -26.0), "life_crow": (2, -24.0), "life_bird": (4, -25.0), "life_owl": (2, -25.0)}


def tone(f_of_t, sec, harm=((1, 1.0), (2, 0.35), (3, 0.15)), jitter=0.0, seed=0):
    n = int(sec * SR); t = np.arange(n) / SR; r = np.random.default_rng(seed)
    f = f_of_t(t) * (1 + jitter * filt(r.standard_normal(n), "low", 40))
    ph = 2 * np.pi * np.cumsum(f) / SR
    return sum(a * np.sin(k * ph) for k, a in harm)


def env(sec, a, r):
    n = int(sec * SR); t = np.arange(n) / SR
    return np.minimum(1, t / a) * np.minimum(1, (sec - t) / r)


def gull(v):
    r = np.random.default_rng(10 + v); b = z(1.4); t0 = 0.02
    for i in range(r.integers(2, 4)):
        d = r.uniform(0.22, 0.34); f0 = r.uniform(1150, 1350)
        y = tone(lambda t: f0 * (1.0 - 0.3 * t / d) * (1 + 0.02 * np.sin(2 * np.pi * 28 * t)), d, ((1, 1), (2, 0.3), (3, 0.08)), 0.01, v * 7 + i)
        y = filt(y, "band", (700, 2000)) * env(d, 0.03, 0.08)
        y += 0.15 * filt(np.random.default_rng(i).standard_normal(len(y)), "band", (800, 1800)) * env(d, 0.02, 0.1)
        place(b, y, t0, r.uniform(-0.3, 0.3)); t0 += d + r.uniform(0.04, 0.12)
    return reverb(b, 0.8, 0.3, seed=20 + v)


def hawk(v):
    d = 0.9 + 0.15 * v; b = z(d + 0.8)
    y = tone(lambda t: (1700 - 500 * (t / d) ** 0.7), d, ((1, 1), (2, 0.25)), 0.02, 30 + v)
    y = filt(y, "low", 2200) * env(d, 0.05, 0.4) * (1 + 0.3 * np.sin(2 * np.pi * 9 * np.arange(len(y)) / SR))
    place(b, y, 0.02)
    return reverb(b, 1.6, 0.55, seed=40 + v)   # far off: more hall than call


def crab(v):
    r = np.random.default_rng(50 + v); b = z(0.8); t0 = 0.02
    for _ in range(r.integers(4, 8)):
        n = int(0.008 * SR); c = filt(filt(r.standard_normal(n), "band", (600, 1400)), "low", 1800) * expd(n, 0.002)   # dry clicks, kept under 2 kHz
        place(b, c * r.uniform(0.5, 1.0), t0, 0); t0 += r.uniform(0.04, 0.11)
    return reverb(b, 0.3, 0.15, seed=60 + v)


def frog(v):
    r = np.random.default_rng(70 + v); b = z(1.2); t0 = 0.02
    for k in range(2):
        d = r.uniform(0.18, 0.26); n = int(d * SR); t = np.arange(n) / SR
        f0 = r.uniform(150, 210)
        src = 2 * ((np.cumsum(f0 * np.ones(n)) / SR) % 1) - 1
        pulses = np.clip(np.sin(2 * np.pi * r.uniform(22, 30) * t), 0, None) ** 2   # the croak's rattle
        y = (filt(src, "band", (420, 750)) + 0.6 * filt(src, "band", (1000, 1500))) * pulses * env(d, 0.01, 0.05)
        place(b, y, t0, 0); t0 += d + r.uniform(0.15, 0.3)
    return reverb(b, 0.6, 0.25, seed=80 + v)


def salamander(v):
    b = z(1.0); r = np.random.default_rng(90 + v)
    n = int(0.7 * SR); hiss = filt(r.standard_normal(n), "band", (600, 1600)) * env(0.7, 0.15, 0.3) * 0.5
    place(b, hiss, 0.05, 0); place(b, embers(0.9, 26, 95 + v) * 0.7, 0.0, 0)
    return reverb(b, 0.4, 0.2, seed=100 + v)


def crow(v):
    r = np.random.default_rng(110 + v); b = z(1.8); t0 = 0.02
    for i in range(r.integers(2, 4)):
        d = r.uniform(0.2, 0.28); f0 = r.uniform(560, 700); n = int(d * SR)
        src = 2 * ((np.cumsum(f0 * (1 - 0.15 * np.arange(n) / n) * (1 + 0.04 * r.standard_normal(n))) / SR) % 1) - 1   # rough
        y = (filt(src, "band", (800, 1300)) + 0.7 * filt(src, "band", (1400, 1900)) + 0.3 * filt(r.standard_normal(n), "band", (700, 1700))) * env(d, 0.02, 0.07)
        place(b, y, t0, 0); t0 += d + r.uniform(0.12, 0.25)
    return reverb(b, 1.4, 0.45, seed=120 + v)


def bird(v):
    r = np.random.default_rng(130 + v); b = z(1.6); t0 = 0.02; f0 = r.uniform(1350, 1550)
    steps = [1.0, 1.125, 1.25, 0.89, 1.2]
    for i in range(r.integers(3, 6)):
        d = r.uniform(0.07, 0.17); f = f0 * steps[r.integers(0, len(steps))]; bend = r.uniform(-0.14, 0.16); trill = r.random() < 0.35
        y = tone(lambda t: f * (1 + bend * t / d) * (1 + (0.035 * np.sin(2 * np.pi * 32 * t) if trill else 0)), d, ((1, 1), (2, 0.06)), 0.004, v * 11 + i)
        y = filt(y, "low", 2300) * env(d, 0.015, 0.04) * r.uniform(0.6, 1.0)
        place(b, y, t0, 0); t0 += d + r.uniform(0.03, 0.11)
    return reverb(b, 1.1, 0.35, seed=140 + v)


def owl(v):
    r = np.random.default_rng(150 + v); b = z(2.6); t0 = 0.02; f0 = 455 + 30 * v
    for d, gap, amp in ((0.16, 0.16, 0.7), (0.13, 0.1, 0.6), (0.55, 0.0, 1.0)):   # hoo, hu-hooo
        y = tone(lambda t: f0 * (1 + 0.03 * np.sin(np.pi * t / d)) * (1 + 0.006 * np.sin(2 * np.pi * 6 * t)), d, ((1, 1), (2, 0.45), (3, 0.12)), 0.004, v * 5)
        y += 0.05 * filt(r.standard_normal(len(y)), "band", (420, 900))
        place(b, y * env(d, 0.04, 0.09) * amp, t0, 0); t0 += d + gap
    return reverb(b, 1.8, 0.5, seed=160 + v)


MAKERS = {"life_gull": gull, "life_hawk": hawk, "life_crab": crab, "life_frog": frog, "life_salamander": salamander, "life_crow": crow, "life_bird": bird, "life_owl": owl}


def as_played(x): return np.stack([x, x], 1)


def files():
    for s, (count, tgt) in SETS.items():
        for v in range(count): yield (s if v == 0 else f"{s}_{v + 1}"), s, v, tgt


def level(x, tgt):
    x = filt(x.mean(axis=1) if x.ndim == 2 else x, "high", 120); x = x - x.mean()
    f = int(0.02 * SR); x[-f:] *= np.linspace(1, 0, f)
    g = tgt - loudest(as_played(x), SR); y = limit((x * 10 ** (g / 20))[:, None], CEIL)[:, 0]
    for _ in range(6):
        d = tgt - loudest(as_played(y), SR)
        if abs(d) < 0.15: break
        g += d; y = limit((x * 10 ** (g / 20))[:, None], CEIL)[:, 0]
    return y


def write_checked(y, path, tgt):
    for _ in range(8):
        sf.write(path, y, SR, format="OGG", subtype="VORBIS", compression_level=0.2)
        d, _ = sf.read(path, dtype="float64")
        lz, tp = loudest(as_played(d), SR), true_peak(as_played(d), SR)
        if tp > -6.0: y = limit((y * 10 ** ((-6.3 - tp) / 20))[:, None], CEIL - 0.3)[:, 0]; continue
        if abs(lz - tgt) > 0.4: y = limit((y * 10 ** ((tgt - lz) / 20))[:, None], CEIL)[:, 0]; continue
        return d
    return d


def table(audio_dir, csv_path):
    from summon_clips import phone_speaker
    rows = ["file,bytes,sha256,ch,dur_s,loud400,tp_dbtp,clang_db,phone_loud400,target"]
    for name, s, v, tgt in files():
        p = os.path.join(audio_dir, f"sfx_{name}.ogg"); raw = open(p, "rb").read()
        d, sr = sf.read(p, dtype="float64", always_2d=True); x = np.repeat(d, 2, axis=1) if d.shape[1] == 1 else d
        h, _r, _t = harshness(x, sr)
        rows.append(f"sfx_{name}.ogg,{len(raw)},{hashlib.sha256(raw).hexdigest()},{d.shape[1]},{len(d) / sr:.3f},{loudest(x, sr):.2f},"
                    f"{true_peak(x, sr):.2f},{h:.1f},{loudest(phone_speaker(x), sr):.2f},{tgt:.1f}")
    with open(csv_path, "w", newline="\n") as fh: fh.write("\n".join(rows) + "\n")
    print("\n".join(rows))


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "table":
        return table(sys.argv[2] if len(sys.argv) > 2 else OUT, sys.argv[3] if len(sys.argv) > 3 else os.path.join(HERE, "life-measurements.csv"))
    out = sys.argv[1] if len(sys.argv) > 1 else OUT
    os.makedirs(out, exist_ok=True)
    only = set(sys.argv[2:])   # set names to write; none = all
    for name, s, v, tgt in files():
        if only and s not in only: continue
        p = os.path.join(out, f"sfx_{name}.ogg"); d = write_checked(level(MAKERS[s](v), tgt), p, tgt)
        x = as_played(d); h, _r, _t = harshness(x, SR)
        print(f"{name:18s} {len(d) / SR:4.2f}s loudest {loudest(x, SR):6.2f}  tp {true_peak(x, SR):5.2f}  clang {h:6.1f}")


if __name__ == "__main__":
    main()
