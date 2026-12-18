"""Combat and effects pass (owner, 2026-12-04: the fights "sound like pots and pans banging together").

  python sfx_fix.py <source_dir> [out_dir]
  source_dir: the files as they were before this pass (git show 872d6aaf:unity/Assets/Resources/Audio/<file>)
  out_dir:    default Assets/Resources/Audio

What it does to each combat and effects file, by numbers (sfx_measure.py; we cannot listen):
  1. de-ring: the strongest sustained spectral lines in a sound's tail (modal plate and bell partials standing
     10-15 dB over their neighbourhood) are notched after the first 15-50 ms, so the strike keeps its attack
     but stops ringing like a pan;
  2. tail band cut: 2-5 kHz (the "clang" band) is turned down after the transient on the metal layers
     (plate and mail armour, the crit accent, the shield block, the body-fall clatter, the Titan's chain swing);
  3. shorter tails on the layers that stack (armour, crit): an extra decay after 100-120 ms;
  4. mono for the short one-shots (hits, armour, crit, swings, casts, statuses, deaths, UI): the game pans them
     itself (Sound.PanOf), phone speakers sum them, and it halves their size in the APK;
  5. level: each file to its AUDIO_STANDARD row (loudest 400 ms, as played), heavier weapons louder than light
     ones, every variant of a set on the same level (the code's volume jitter varies them);
  6. a true-peak limiter (4x oversampled, 1.5 ms look-ahead) to -1.6 dBTP (UI -6.5), then a check after the
     Vorbis encode, so no file decodes over -1 dBTP (UI -6).
Writes Ogg Vorbis (libsndfile, quality ~0.6). Prints before/after numbers per set.
"""
import os, sys, re
import numpy as np
import soundfile as sf
from scipy.signal import stft, istft, resample_poly
from scipy.ndimage import minimum_filter1d, uniform_filter1d, median_filter
from sfx_measure import loudest, true_peak, harshness

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "Resources", "Audio")


# ------------------------------------------------------------------ DSP
def _stft_apply(x, sr, gain_fn):
    """gain_fn(f [F], t [T]) -> linear gain [F, T]; x (n, ch)."""
    n = len(x)
    f, t, Z = stft(x.T, sr, nperseg=1024, noverlap=768, boundary="even", padded=True)
    Z = Z * gain_fn(f, t)[None, :, :]
    _, y = istft(Z, sr, nperseg=1024, noverlap=768, boundary=True)
    y = y.T[:n]
    if len(y) < n: y = np.vstack([y, np.zeros((n - len(y), x.shape[1]))])
    return y


def _band_weight(f, lo, hi, skirt=0.5):
    """1 inside [lo, hi], half-cosine skirts of `skirt` octaves outside."""
    lf = np.log2(np.maximum(f, 1.0))
    w = np.ones_like(f)
    a = np.clip((lf - (np.log2(lo) - skirt)) / skirt, 0, 1); b = np.clip(((np.log2(hi) + skirt) - lf) / skirt, 0, 1)
    w = np.minimum(0.5 - 0.5 * np.cos(np.pi * a), 0.5 - 0.5 * np.cos(np.pi * b))
    return w


def _ramp(t, t0, ramp=0.025):
    return np.clip((t - t0) / ramp, 0, 1) if t0 >= 0 else np.ones_like(t)


def band_cut(x, sr, lo, hi, db, t0=-1.0):
    """Turn lo..hi down by db (negative) from time t0 on (t0 < 0: the whole sound)."""
    return _stft_apply(x, sr, lambda f, t: 10 ** (db * _band_weight(f, lo, hi)[:, None] * _ramp(t, t0)[None, :] / 20))


def low_shelf(x, sr, fc, db):
    return _stft_apply(x, sr, lambda f, t: np.repeat((10 ** (db * (1 / (1 + (f / fc) ** 4)) / 20))[:, None], len(t), 1))


def dering(x, sr, lo, hi, thr=12.0, depth=12.0, t0=0.02, maxn=14):
    """Notch the sustained lines of a ringing tail: peaks of the tail spectrum (after t0 + 40 ms) standing more
    than thr dB over a 1/3-octave median, at most maxn of them, each cut by depth dB from t0 on."""
    m = x.mean(1); s = int((t0 + 0.04) * sr)
    tail = m[s:]
    if len(tail) < 4096: return x, []
    nf = 1 << int(np.ceil(np.log2(len(tail))))
    T = 20 * np.log10(np.abs(np.fft.rfft(tail * np.hanning(len(tail)), nf)) + 1e-9)
    fr = np.fft.rfftfreq(nf, 1 / sr); df = fr[1]
    peaks = []
    for i in range(2, len(T) - 2):
        if not (lo <= fr[i] <= hi): continue
        if T[i] < T[i - 1] or T[i] < T[i + 1]: continue
        half = max(3, int(fr[i] * 0.115 / df))   # 1/3 octave
        ref = np.median(T[max(0, i - half):i + half])
        if T[i] - ref > thr: peaks.append((T[i] - ref, fr[i]))
    kept = []
    for p in sorted(peaks, reverse=True):   # strongest first, one notch per line (neighbours within 3 % merge)
        if all(abs(p[1] - q[1]) > 0.03 * q[1] for q in kept): kept.append(p)
    peaks = kept[:maxn]
    if not peaks: return x, []
    def g(f, t):
        G = np.zeros_like(f)
        for _, fp in peaks:
            bw = max(fp / 25, 2 * (sr / 1024))   # STFT bins are 43 Hz wide
            G = np.minimum(G, -depth * np.exp(-0.5 * ((f - fp) / bw) ** 2))
        return 10 ** (G[:, None] * _ramp(t, t0)[None, :] / 20)
    return _stft_apply(x, sr, g), [round(p[1]) for p in peaks]


def shorten(x, sr, t1, tau, cap=None):
    n = len(x); t = np.arange(n) / sr
    env = np.where(t < t1, 1.0, np.exp(-(t - t1) / tau))
    y = x * env[:, None]
    end = n
    if cap: end = min(end, int(cap * sr))
    # cut where the envelope is 60 dB down, with a 30 ms fade
    below = np.where(env < 1e-3)[0]
    if len(below): end = min(end, below[0])
    y = y[:end].copy(); k = min(len(y), int(0.03 * sr))
    y[-k:] *= np.linspace(1, 0, k)[:, None]
    return y


def limit(x, sr, ceiling_db, look=0.0015, rel=0.012):
    c = 10 ** (ceiling_db / 20); n = len(x)
    up = resample_poly(x, 4, 1, axis=0)
    pk = np.abs(up[:4 * n]).max(1)
    if len(pk) < 4 * n: pk = np.concatenate([pk, np.zeros(4 * n - len(pk))])
    pk = np.maximum(pk.reshape(n, 4).max(1), np.abs(x).max(1))
    r = np.minimum(1.0, c / np.maximum(pk, 1e-9))
    L = max(1, int(look * sr)); R = max(1, int(rel * sr))
    g = uniform_filter1d(minimum_filter1d(r, 2 * L + 1), L + 1)
    g = np.minimum(g, uniform_filter1d(minimum_filter1d(g, R), R))
    return x * g[:, None]


def mono(x):
    return x.mean(1, keepdims=True)


def as_played(x):
    return np.repeat(x, 2, axis=1) if x.shape[1] == 1 else x


# ------------------------------------------------------------------ recipes
# set -> (target loudest-400 ms LUFS as played, mono?, steps). Steps run before levelling.
def P(**k): return k
METAL_TAIL = dict(lo=1800, hi=6000)
RECIPES = {
    # weapon impacts: heavier is louder (AUDIO_STANDARD 2); bright knife layers turned down
    "sfx_hit_heavy":   (-12.0, True, [("dering", P(lo=900, hi=6000, thr=14, depth=12, t0=0.02)), ("low_shelf", P(fc=180, db=2))]),
    "sfx_hit_shield":  (-12.5, True, [("dering", P(lo=400, hi=6000, thr=12, depth=12, t0=0.02)), ("band_cut", P(**METAL_TAIL, db=-6, t0=0.02)), ("shorten", P(t1=0.12, tau=0.12, cap=0.5))]),
    "sfx_hit_unarmed": (-13.0, True, []),
    "sfx_hit_polearm": (-13.0, True, [("band_cut", P(lo=2000, hi=5000, db=-2))]),
    "sfx_hit_blade":   (-13.5, True, [("band_cut", P(lo=2500, hi=6500, db=-3)), ("band_cut", P(lo=2500, hi=6500, db=-3, t0=0.03)), ("dering", P(lo=2500, hi=7000, thr=12, depth=10, t0=0.01))]),
    "sfx_hit_magic":   (-13.5, True, [("dering", P(lo=900, hi=6500, thr=12, depth=12, t0=0.03)), ("band_cut", P(lo=2000, hi=6000, db=-4, t0=0.04))]),
    "sfx_hit_arrow":   (-14.0, True, [("band_cut", P(lo=2000, hi=5000, db=-2))]),
    "sfx_hit_daggers": (-14.0, True, [("band_cut", P(lo=2500, hi=6500, db=-3)), ("band_cut", P(lo=2500, hi=6500, db=-3, t0=0.03))]),
    # "hit" (hit.ogg, one 0.14 s file) was dropped: the cue plays the sfx_hit_unarmed set
    # armour answers: the plate ring and mail jingle were the pans
    "sfx_armour_plate":   (-14.1, True, [("dering", P(lo=300, hi=6000, thr=12, depth=15, t0=0.015)), ("band_cut", P(**METAL_TAIL, db=-8, t0=0.02)),
                                         ("shorten", P(t1=0.10, tau=0.10, cap=0.55)), ("low_shelf", P(fc=250, db=3))]),
    "sfx_armour_mail":    (-14.3, True, [("band_cut", P(lo=2000, hi=7000, db=-6, t0=0.01)), ("dering", P(lo=1500, hi=8000, thr=12, depth=10, t0=0.01)),
                                         ("shorten", P(t1=0.12, tau=0.12, cap=0.5))]),
    "sfx_armour_leather": (-14.0, True, []),
    "sfx_armour_cloth":   (-14.1, True, []),
    # the crit accent: keep the crack and boom, lose the 570 ms plate ring (63 dB tonal line)
    "sfx_crit":        (-14.5, True, [("dering", P(lo=300, hi=6000, thr=10, depth=18, t0=0.02)), ("band_cut", P(lo=1500, hi=6000, db=-10, t0=0.03)),
                                      ("shorten", P(t1=0.10, tau=0.14, cap=0.7))]),
    # swings
    "sfx_swing_heavy":   (-13.5, True, [("band_cut", P(lo=2000, hi=7000, db=-6))]),
    "sfx_swing_polearm": (-14.0, True, [("band_cut", P(lo=2000, hi=5000, db=-2))]),
    "sfx_swing_shield":  (-14.0, True, [("band_cut", P(lo=2000, hi=6000, db=-3))]),
    "sfx_swing_blade":   (-14.2, True, [("band_cut", P(lo=2500, hi=8000, db=-3)), ("dering", P(lo=3000, hi=9000, thr=12, depth=10, t0=0.02))]),
    "sfx_swing_unarmed": (-14.1, True, []),
    "sfx_swing_bow":     (-14.5, True, []),
    "sfx_swing_daggers": (-14.3, True, [("band_cut", P(lo=2500, hi=8000, db=-3))]),
    "sfx_arrow":         (-14.2, True, [("band_cut", P(lo=1600, hi=3600, db=-6))]),   # the flight whistle sat in 1.8-3.2 kHz
    # casts and statuses
    "sfx_cast_flame":  (-13.5, True, []),
    "sfx_cast_tide":   (-13.5, True, [("band_cut", P(lo=2000, hi=5000, db=-2))]),
    "sfx_cast_gale":   (-13.5, True, [("band_cut", P(lo=2000, hi=5000, db=-3))]),
    "sfx_cast_light":  (-13.5, True, [("dering", P(lo=500, hi=6500, thr=12, depth=12, t0=0.05)), ("band_cut", P(lo=2000, hi=6000, db=-4, t0=0.05))]),
    "sfx_cast_shadow": (-13.5, True, []),
    "sfx_stun":   (-14.0, True, [("dering", P(lo=500, hi=6500, thr=12, depth=12, t0=0.03)), ("band_cut", P(lo=2000, hi=5000, db=-4))]),
    "sfx_shield": (-14.0, True, [("dering", P(lo=500, hi=6500, thr=12, depth=12, t0=0.03))]),
    "sfx_heal":   (-14.0, True, [("dering", P(lo=500, hi=6500, thr=14, depth=8, t0=0.05))]),
    "sfx_buff":   (-14.0, True, []), "sfx_debuff": (-14.0, True, []), "sfx_poison": (-14.0, True, []),
    # deaths: the gear clatter (metal pots, 0.28 s in) turned down
    "sfx_kill":   (-13.0, True, [("band_cut", P(**METAL_TAIL, db=-8, t0=0.25)), ("dering", P(lo=600, hi=6000, thr=12, depth=10, t0=0.25))]),
    "sfx_downed": (-13.0, True, [("band_cut", P(**METAL_TAIL, db=-8, t0=0.25)), ("dering", P(lo=600, hi=6000, thr=12, depth=10, t0=0.25))]),
    "hurt":       (-14.0, True, []),
    # UI and rewards (AUDIO_STANDARD: -20 +-2, true peak -6)
    "sfx_tap": (-20.0, True, []), "sfx_confirm": (-20.0, True, []), "sfx_reward": (-19.0, True, []),
    "coin": (-19.0, True, [("band_cut", P(lo=2000, hi=5000, db=-3))]), "level_up": (-20.0, True, []),
    # stings and set-pieces: true peak; loudness only when outside the -11 +-2 row
    "sfx_titan_swing": (None, False, [("band_cut", P(lo=2000, hi=6000, db=-5))]),
}
STING = re.compile(r"^(sfx_(titan_|earthsplit|meteor|lair_|hells_puzzle|summon_)|big_kill)")


def category_ceiling(name):
    return -6.5 if name in ("sfx_tap", "sfx_confirm", "sfx_reward", "coin", "level_up") else -1.6


def process(name, x, sr):
    stem = re.sub(r"_\d+$", "", name)
    if stem in RECIPES: target, to_mono, steps = RECIPES[stem]
    elif STING.match(stem): target, to_mono, steps = None, False, []
    else: return None, None
    notes = []
    if to_mono: x = mono(x)
    for op, k in steps:
        if op == "dering": x, pk = dering(x, sr, **k); notes.append(f"notched {pk}" if pk else "no lines")
        elif op == "band_cut": x = band_cut(x, sr, **k)
        elif op == "low_shelf": x = low_shelf(x, sr, **k)
        elif op == "shorten": x = shorten(x, sr, **k)
    cur = loudest(as_played(x), sr)
    if target is None:   # stings: keep their level unless outside the row
        target = cur if -12.5 <= cur <= -9.5 else (-12.0 if cur < -12.5 else -10.0)
    ceil = category_ceiling(stem)
    # gain to the target, limit the transient, re-measure (limiting lowers the loudest window a little); at most
    # 6 dB of gain above the first pass, so a spiky file is limited, never squashed flat
    g0 = target - cur
    y = limit(x * 10 ** (g0 / 20), sr, ceil)
    for _ in range(4):
        d = target - loudest(as_played(y), sr)
        if abs(d) < 0.25: break
        g0 = min(g0 + d, (target - cur) + 6)
        y = limit(x * 10 ** (g0 / 20), sr, ceil)
    return y, (target, ceil, notes)


def write(path, x, sr):
    sf.write(path, x.astype(np.float32), sr, format="OGG", subtype="VORBIS", compression_level=0.4)


def main():
    global OUT
    SRC = sys.argv[1]
    if len(sys.argv) > 2: OUT = sys.argv[2]
    files = sorted(f for f in os.listdir(SRC) if f.endswith(".ogg"))
    done = 0
    for f in files:
        name = f[:-4]
        x, sr = sf.read(os.path.join(SRC, f), dtype="float64", always_2d=True)
        b_l, b_tp = loudest(as_played(x), sr), true_peak(x, sr); b_h = harshness(as_played(x), sr)
        y, info = process(name, x, sr)
        if y is None: continue
        target, ceil, notes = info
        out = os.path.join(OUT, f)
        for _ in range(8):   # re-check the decoded file: the encode moves peaks, the limiter lowers the loudest window
            write(out, y, sr)
            z, _ = sf.read(out, dtype="float64", always_2d=True)
            tp = true_peak(z, sr); lz = loudest(as_played(z), sr)
            if tp > ceil + 0.5: y = limit(y * 10 ** ((ceil + 0.3 - tp) / 20), sr, ceil)
            elif lz < target - 0.5: y = limit(y * 10 ** ((target - lz) / 20), sr, ceil - 0.3)
            else: break
        a_l = loudest(as_played(z), sr); a_h = harshness(as_played(z), sr)
        print(f"{name:24s} loud {b_l:6.1f} -> {a_l:6.1f}  tp {b_tp:5.1f} -> {tp:5.1f}  harsh {b_h[0]:5.1f} -> {a_h[0]:5.1f}  "
              f"ring {b_h[1]:4.0f} -> {a_h[1]:4.0f} ms  tonal {b_h[2]:4.1f} -> {a_h[2]:4.1f}  ch {x.shape[1]}->{z.shape[1]} {' '.join(notes)}")
        done += 1
    print(done, "files written to", os.path.relpath(OUT))


if __name__ == "__main__":
    main()
