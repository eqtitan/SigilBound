"""Ultimate signatures, one per element (owner, 2026-12-04): sfx_ult_flame/tide/gale/light/shadow.ogg.

  python sfx_ult.py [out_dir] [element ...]      (default Assets/Resources/Audio, all five)

Synthesized from scratch in numpy (noise, sines, saws, filters; no samples, no third-party material), so they
belong to the project. Shape, the same for every element so they all land with the game's timing: a 0.45 s
gathering swell from the wind-up, a low bloom at 0.45 s (the earliest an ultimate's contact lands), then the
element's texture decaying to 2.4 s under the hits. The hits themselves stay the weapon and armour layers; the
signature carries the element and the size, and Sound.Ult ducks the music, ambience and the other effects
under it. Kept out of the clang band (2-5 kHz under -9 dB of the file) on purpose; stereo, levelled to the
stings row (loudest 400 ms -11 LUFS as played, true peak under -1.6 dBTP).
"""
import os, sys
import numpy as np
from scipy.signal import butter, sosfilt
from sfx_fix import _stft_apply, limit, write, as_played
from sfx_measure import loudest, true_peak, harshness

SR = 44100
DUR = 2.4
HIT = 0.45
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Audio")
n = int(DUR * SR); t = np.arange(n) / SR


def rng(seed): return np.random.default_rng(seed)
def noise(seed): return rng(seed).standard_normal(n)
def bp(x, lo, hi, order=2): return sosfilt(butter(order, [lo, hi], "band", fs=SR, output="sos"), x)
def lp(x, hi, order=2): return sosfilt(butter(order, hi, "low", fs=SR, output="sos"), x)
def hp(x, lo, order=2): return sosfilt(butter(order, lo, "high", fs=SR, output="sos"), x)
def env(points):
    """Piecewise-linear envelope from (time, level) points."""
    ts, ls = zip(*points); return np.interp(t, ts, ls)
def swell():   # the gathering: rises to the bloom, a short dip after it
    return env([(0, 0), (0.05, 0.08), (HIT - 0.02, 1.0), (HIT + 0.03, 0.55), (DUR, 0.55)])
def tail(tau=0.6, start=HIT): return np.where(t < start, 1.0, np.exp(-(t - start) / tau))
def sweep_bp(x, f_of_t, width=0.5):
    """Band-pass whose centre follows f_of_t(times) (Hz), width in octaves."""
    def g(f, tt):
        fc = f_of_t(tt)[None, :]; lf = np.log2(np.maximum(f, 1))[:, None]
        return np.exp(-0.5 * ((lf - np.log2(fc)) / width) ** 2)
    return _stft_apply(x[:, None], SR, g)[:, 0]
def boom(f0=70, f1=38, tau=0.55, at=HIT, seed=0):
    k = t >= at; tt = np.maximum(t - at, 0)
    f = f1 + (f0 - f1) * np.exp(-tt / 0.08)
    s = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / tau) * k
    thump = lp(noise(seed), 300) * np.exp(-tt / 0.06) * k * 0.6
    return s + thump
def saw(f, detune=0.0, seed=0):
    ph = rng(seed).random()
    return 2 * ((f * (1 + detune) * t + ph) % 1.0) - 1
def stereo(mid, side_l, side_r, width=1.0):
    return np.stack([mid + width * side_l, mid + width * side_r], 1)
def pan(x, p):   # equal power, p -1..1 (array or scalar)
    a = (np.asarray(p) + 1) * np.pi / 4
    return np.stack([x * np.cos(a), x * np.sin(a)], 1)


def flame():
    roar = sweep_bp(noise(1), lambda tt: np.interp(tt, [0, HIT, DUR], [250, 900, 380]), 0.9)
    roar *= swell() * tail(0.9) * (1 + 0.35 * lp(noise(2), 6))
    cr = np.zeros(n); r = rng(3)
    for at in np.sort(r.uniform(0.25, 2.1, 70)):
        i = int(at * SR); m = min(n - i, int(0.012 * SR))
        cr[i:i + m] += r.uniform(0.2, 1.0) * np.exp(-np.arange(m) / (0.002 * SR)) * r.choice([-1, 1])
    cr = bp(cr, 900, 2400) * tail(0.7, 0.3)
    bed = (lp(saw(73.4, 0, 4) + saw(110, 0.003, 5) + 0.6 * saw(146.8, -0.002, 6), 600)) * env([(0, 0), (HIT, 0.5), (DUR, 0)]) * 0.25
    whoomp = lp(noise(7), 500) * env([(0, 0), (0.3, 0.2), (HIT, 1), (HIT + 0.25, 0)]) * 0.8
    mid = roar * 0.9 + bed + whoomp + boom(80, 40, 0.6, seed=8) * 1.1
    return stereo(mid, roar * 0.3 + cr * 0.25, -roar * 0.3 + np.roll(cr, 331) * 0.25)


def tide():
    surge = 1 + 0.4 * np.sin(2 * np.pi * 2.6 * t)
    wave = sweep_bp(noise(11), lambda tt: np.interp(tt, [0, HIT, 1.2, DUR], [250, 1500, 700, 350]), 0.7) * swell() * tail(0.9) * surge
    bub = np.zeros(n); r = rng(12)
    for at in r.uniform(0.35, 1.8, 45):
        i = int(at * SR); m = int(r.uniform(0.012, 0.03) * SR); m = min(m, n - i); tt = np.arange(m) / SR
        f = r.uniform(280, 850) * (1 + 6 * tt)
        bub[i:i + m] += np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / 0.008) * r.uniform(0.2, 0.6)
    splash = bp(noise(13), 500, 4000) * np.where(t >= HIT, np.exp(-(t - HIT) / 0.18), 0) * 0.6
    bed = (np.sin(2 * np.pi * 82.4 * t) + 0.6 * np.sin(2 * np.pi * 123.5 * t * 1.002)) * env([(0, 0), (HIT, 0.35), (DUR, 0)]) * 0.5
    mid = wave + bed + boom(68, 36, 0.7, seed=14) + splash * 0.6
    return stereo(mid, wave * 0.35 + bub * 0.35 + splash * 0.3, -wave * 0.35 + np.roll(bub, 517) * 0.35 - splash * 0.3)


def gale():
    gust = 1 + 0.5 * lp(noise(21), 3) / (np.std(lp(noise(21), 3)) + 1e-9) * 0.3
    wind = sweep_bp(noise(22), lambda tt: np.interp(tt, [0, HIT, 1.0, DUR], [300, 1300, 800, 450]), 0.35) * swell() * tail(1.0) * gust
    whoosh_a = sweep_bp(noise(23), lambda tt: np.interp(tt, [0, HIT, 0.8], [400, 1200, 500]), 0.6) * env([(0, 0), (0.25, 0.2), (HIT, 1), (0.8, 0)])
    whoosh_b = sweep_bp(noise(24), lambda tt: np.interp(tt, [0, 0.5, 1.2], [500, 1000, 400]), 0.6) * env([(0, 0), (0.45, 0), (0.7, 0.7), (1.2, 0)])
    whistle = np.sin(2 * np.pi * np.cumsum(np.interp(t, [0, HIT, DUR], [650, 1050, 800])) / SR) * env([(0, 0), (HIT, 0.08), (DUR, 0)])
    bed = (np.sin(2 * np.pi * 98 * t) + 0.5 * np.sin(2 * np.pi * 146.8 * t)) * env([(0, 0), (HIT, 0.3), (DUR, 0)]) * 0.4
    st = pan(whoosh_a, np.interp(t, [0, 0.8], [-0.8, 0.8])) + pan(whoosh_b, np.interp(t, [0.45, 1.2], [0.8, -0.8]))
    mid = wind * 0.8 + bed + whistle + boom(72, 42, 0.45, seed=25) * 0.9
    return np.stack([mid, mid], 1) + st * 0.9 + np.stack([wind * 0.25, -wind * 0.25], 1)


def light():
    chord = [220.0, 277.2, 329.6, 440.0]   # A major, open
    pad = sum(saw(f, d, 30 + i) for i, f in enumerate(chord) for d in (-0.004, 0.0, 0.004))
    def formant(f, tt): return (np.exp(-0.5 * ((f - 700) / 160) ** 2) + 0.7 * np.exp(-0.5 * ((f - 1220) / 200) ** 2)
                                + 0.12 * np.exp(-0.5 * ((f - 2600) / 300) ** 2) + 0.3 * (f < 400))[:, None] * np.ones_like(tt)[None, :]
    pad = _stft_apply(pad[:, None], SR, formant)[:, 0]
    pad *= env([(0, 0), (HIT, 1.0), (1.2, 0.7), (DUR, 0)]) * 0.12
    shimmer = hp(noise(31), 7000) * (0.5 + 0.5 * np.sin(2 * np.pi * 11 * t) ** 2) * env([(0, 0), (HIT, 0.25), (DUR, 0)])
    bell = sum(a * np.sin(2 * np.pi * f * t) * np.exp(-np.maximum(t - HIT, 0) / tau) * (t >= HIT)
               for f, a, tau in ((440, 0.5, 0.9), (880, 0.25, 0.5), (1320, 0.12, 0.3), (1760, 0.05, 0.2)))
    rise = sweep_bp(noise(32), lambda tt: np.interp(tt, [0, HIT], [600, 5000]), 0.5) * env([(0, 0), (HIT - 0.02, 0.4), (HIT, 0)])
    mid = pad + bell * 0.45 + boom(64, 40, 0.5, seed=33) * 0.8 + rise * 0.5
    return stereo(mid, shimmer * 0.4 + pad * 0.3, np.roll(shimmer, 911) * 0.4 - pad * 0.3)


def _whisper(seed, at, dur, rise=True):
    """A breathy 'hhaah' made of noise through two vowel formants, swelling in (a reversed whisper) or fading out."""
    r = rng(seed); x = noise(seed + 1)
    f1, f2 = r.uniform(450, 650), r.uniform(1100, 1500)
    x = bp(x, f1 * 0.8, f1 * 1.25) + 0.7 * bp(x, f2 * 0.85, f2 * 1.2) + 0.25 * bp(x, 1800, 2600)
    tt = (t - at) / dur; inside = (tt >= 0) & (tt < 1); tc = np.clip(tt, 0, 1)
    shape = np.where(inside, (tc ** 2.5 if rise else (1 - tc) ** 2) * np.sin(np.pi * tc) ** 0.3, 0)
    flutter = 1 + 0.35 * np.sin(2 * np.pi * r.uniform(5, 9) * t + r.uniform(0, 6))   # the breath catches
    return x * shape * flutter


def shadow():
    # Spooky (owner, 2026-12-04: "make ult shadow spooky"): a low breathy drone that beats against itself, reversed
    # whispers crawling in from both sides before the bloom, a detuned minor-second and tritone cluster sinking in pitch,
    # a faint wavering wail, and a slow dark tail of whispers trailing away. The bloom is a soft, deep thud, not a crack.
    sink = np.interp(t, [0, HIT, DUR], [1.0, 1.0, 0.94])   # everything tonal slides down 6 % after the bloom
    drone = (np.sin(2 * np.pi * np.cumsum(41.2 * sink) / SR) + np.sin(2 * np.pi * np.cumsum(41.9 * sink) / SR)) * 0.5   # 0.7 Hz beating
    breath = lp(bp(noise(41), 70, 420), 380) * (1 + 0.5 * np.sin(2 * np.pi * 0.9 * t))   # air through the drone, slowly breathing
    low = (drone * 0.8 + breath * 0.9) * env([(0, 0.1), (HIT, 0.9), (1.2, 0.75), (DUR, 0)])
    cluster = sum(a * saw(f * 1.0, d, 50 + i) for i, (f, a, d) in enumerate(((55.0, 1, 0), (58.27, 0.8, 0.003), (77.78, 0.6, -0.004), (110.0, 0.35, 0.002))))
    cluster = lp(cluster, 700) * env([(0, 0), (HIT, 0.35), (1.4, 0.3), (DUR, 0)]) * 0.35
    wail_f = np.interp(t, [0, HIT, DUR], [740, 700, 560]) * (1 + 0.012 * np.sin(2 * np.pi * 5.5 * t))
    wail = (np.sin(2 * np.pi * np.cumsum(wail_f) / SR) + 0.6 * np.sin(2 * np.pi * np.cumsum(wail_f * 1.059) / SR)) * env([(0, 0), (0.3, 0), (HIT, 0.05), (1.5, 0.06), (DUR, 0)])
    whis_l = sum(_whisper(60 + k, at, d, True) for k, (at, d) in enumerate(((0.0, 0.47), (0.12, 0.34))))
    whis_r = sum(_whisper(70 + k, at, d, True) for k, (at, d) in enumerate(((0.05, 0.42), (0.18, 0.28))))
    tail_l = sum(_whisper(80 + k, at, d, False) for k, (at, d) in enumerate(((0.75, 0.7), (1.45, 0.8))))
    tail_r = sum(_whisper(90 + k, at, d, False) for k, (at, d) in enumerate(((1.0, 0.75), (1.7, 0.65))))
    rev = lp(noise(43), 900) * np.where(t < HIT, np.exp((t - HIT) / 0.15), 0) * 0.8   # a dark reversed swell into the bloom
    thud = boom(52, 30, 0.9, seed=44)
    mid = low * 0.6 + cluster + rev + thud * 1.0 + wail * 2.0
    wl = whis_l * 1.6 + tail_l * 1.2; wr = whis_r * 1.6 + tail_r * 1.2   # the whispers carry it on a phone speaker (no sub there)
    return np.stack([mid + wl + wail * 0.6, mid + wr - wail * 0.6], 1)


def finish(x):
    k = int(0.004 * SR); x[:k] *= np.linspace(0, 1, k)[:, None]; k = int(0.25 * SR); x[-k:] *= np.linspace(1, 0, k)[:, None]
    x = hp(x.T, 28).T
    target, ceil = -11.0, -1.6
    cur = loudest(x, SR); g = target - cur; y = limit(x * 10 ** (g / 20), SR, ceil)
    for _ in range(4):
        d = target - loudest(y, SR)
        if abs(d) < 0.25: break
        g += d; y = limit(x * 10 ** (g / 20), SR, ceil)
    return y


if __name__ == "__main__":
    import soundfile as sf
    only = sys.argv[2:]   # sfx_ult.py <out_dir> shadow: remake just those (the others keep their bytes and pins)
    for name, fn in (("flame", flame), ("tide", tide), ("gale", gale), ("light", light), ("shadow", shadow)):
        if only and name not in only: continue
        y = finish(fn())
        p = os.path.join(OUT, f"sfx_ult_{name}.ogg")
        write(p, y, SR)
        z, _ = sf.read(p, dtype="float64", always_2d=True)
        h = harshness(z, SR)
        print(f"sfx_ult_{name:7s} loudest {loudest(z, SR):6.1f} LUFS  true peak {true_peak(z, SR):5.1f} dBTP  2-5 kHz {h[0]:5.1f} dB  ring {h[1]:4.0f} ms")
