"""Ultimate signatures, one per element (owner, 2026-12-04): sfx_ult_flame/tide/gale/light/shadow.ogg.

  python sfx_ult.py [out_dir] [element ...]      (default Assets/Resources/Audio, all five)

Synthesized from scratch in numpy (noise, sines, saws, filters; no samples, no third-party material), so they
belong to the project. Shape, the same for every element so they all land with the game's timing: a 0.45 s
gathering swell from the wind-up, a low bloom at 0.45 s (the earliest an ultimate's contact lands), then the
element's texture decaying to 2.4 s (Shadow 3.4 s, a longer dark tail) under the hits. The hits themselves stay the weapon and armour layers; the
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
    # phase counted from the onset and a 1 ms attack: counted from t = 0 the sine entered mid-cycle at the bloom, a click
    # (owner chose "fix the clicks", 2026-12-05; L175)
    s = np.sin(2 * np.pi * np.cumsum(f * k) / SR) * np.exp(-tt / tau) * k * np.minimum(1, tt / 0.001)
    thump = lp(noise(seed), 300) * np.exp(-tt / 0.06) * k * np.minimum(1, tt / 0.001) * 0.6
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
        fade = np.minimum(1, (m - np.arange(m)) / (0.003 * SR))   # each bubble ends on a 3 ms fade, not a cut (L175)
        bub[i:i + m] += np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / 0.008) * r.uniform(0.2, 0.6) * fade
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


def _length(sec):
    """Re-time the module's clock (DUR, n, t) for a signature of its own length; returns the old length."""
    global DUR, n, t
    old = DUR; DUR = sec; n = int(DUR * SR); t = np.arange(n) / SR
    return old


def _whisper(seed, at, dur, rise=True, close=1.0):
    """A whispered phrase: noise through three vowel formants in the phone band (400 Hz - 3 kHz), cut into 3-6 syllables
    a second (speech rhythm), each syllable starting on a soft 'h' or 's' breath. rise: swelling in (a reversed whisper);
    otherwise fading away. close: more of the 1-3 kHz presence that makes a voice sound near the ear."""
    r = rng(seed); x = noise(seed + 1)
    f1, f2, f3 = r.uniform(420, 700), r.uniform(1050, 1600), r.uniform(2200, 2700)
    x = bp(x, f1 * 0.82, f1 * 1.22) + (0.7 + 0.3 * close) * bp(x, f2 * 0.86, f2 * 1.16) + 0.35 * close * bp(x, f3 * 0.9, f3 * 1.1)
    tt = (t - at) / dur; inside = (tt >= 0) & (tt < 1); tc = np.clip(tt, 0, 1)
    shape = np.where(inside, (tc ** 2.0 if rise else (1 - tc) ** 1.6) * np.sin(np.pi * tc) ** 0.25, 0)
    rate = r.uniform(3.5, 6.0); ph = np.cumsum(rate * (1 + 0.25 * np.sin(2 * np.pi * 0.7 * t + r.uniform(0, 6)))) / SR
    syll = np.clip(np.sin(2 * np.pi * ph), 0, None) ** 0.6   # syllables: on, off, on ...
    if rise: syll = syll[::-1].copy()                          # a reversed phrase: each syllable swells and snaps off
    return x * shape * (0.25 + 0.75 * syll)


SHADOW_SEC = 3.4   # longer than the others: the dark tail lingers (owner, 2026-12-04: "Spookier")


def shadow():
    # Spookier (owner, 2026-12-04, after "make ult shadow spooky"). A ghostly in-breath and a wail rising into the bloom,
    # many close reversed whispers crawling in from both sides in the phone band, a soft deep thud, then a long dark tail:
    # the drone sinking and beating, the minor-second and tritone cluster smearing down, the wail falling away and
    # whispers fading out on alternate sides until 3.4 s.
    old = _length(SHADOW_SEC)
    try:
        sink = np.interp(t, [0, HIT, DUR], [1.0, 1.0, 0.9])   # everything tonal slides down 10 % after the bloom
        drone = (np.sin(2 * np.pi * np.cumsum(41.2 * sink) / SR) + np.sin(2 * np.pi * np.cumsum(41.9 * sink) / SR)) * 0.5   # 0.7 Hz beating
        rumble = lp(bp(noise(41), 60, 380), 300) * (1 + 0.5 * np.sin(2 * np.pi * 0.6 * t))
        low = (drone * 0.8 + rumble * 0.9) * env([(0, 0.05), (HIT, 0.8), (1.4, 0.7), (2.6, 0.45), (DUR, 0)])
        cluster = sum(a * saw(f, d, 50 + i) for i, (f, a, d) in enumerate(((55.0, 1, 0), (58.27, 0.8, 0.003), (77.78, 0.6, -0.004), (110.0, 0.35, 0.002))))
        cluster = lp(cluster * sink, 600) * env([(0, 0), (HIT, 0.3), (1.6, 0.3), (DUR, 0)]) * 0.35
        # the ghostly in-breath: breath noise through an 'oo' formant, swelling into the bloom, then cut
        inhale = (bp(noise(45), 300, 900) + 0.6 * bp(noise(46), 900, 1600)) * np.where(t < HIT, np.clip(t / HIT, 0, 1) ** 2.2, 0)
        # the wail: two detuned voices (a minor second apart) rising into the bloom with a slow vibrato, then falling away
        wf = np.interp(t, [0, HIT, 1.2, DUR], [380, 820, 700, 330]) * (1 + 0.018 * np.sin(2 * np.pi * 5.2 * t))
        wail = np.sin(2 * np.pi * np.cumsum(wf) / SR) + 0.7 * np.sin(2 * np.pi * np.cumsum(wf * 1.059) / SR) + 0.25 * np.sin(2 * np.pi * np.cumsum(wf * 2) / SR)
        wail *= env([(0, 0), (0.1, 0.03), (HIT, 0.11), (0.7, 0.06), (1.6, 0.07), (2.8, 0.035), (DUR, 0)])
        # whispers: six reversed phrases before the bloom, close; six fading phrases on alternate sides after it
        pre = [(0.0, 0.46), (0.06, 0.4), (0.12, 0.34), (0.03, 0.43), (0.15, 0.31), (0.2, 0.26)]
        pre_l = sum(_whisper(60 + k, at, d, True, 1.0) for k, (at, d) in enumerate(pre[0::2]))
        pre_r = sum(_whisper(70 + k, at, d, True, 1.0) for k, (at, d) in enumerate(pre[1::2]))
        post = [(0.6, 0.8), (0.95, 0.9), (1.3, 0.9), (1.7, 1.0), (2.1, 1.0), (2.5, 0.85)]
        post_l = sum(_whisper(80 + k, at, d, False, 0.8) for k, (at, d) in enumerate(post[0::2]))
        post_r = sum(_whisper(90 + k, at, d, False, 0.8) for k, (at, d) in enumerate(post[1::2]))
        fade = env([(0, 1), (1.2, 1), (DUR, 0.45)])   # the tail darkens and recedes: later whispers quieter
        rev = lp(noise(43), 900) * np.where(t < HIT, np.exp((t - HIT) / 0.15), 0) * 0.7   # a dark reversed swell into the bloom
        thud = boom(50, 28, 1.1, seed=44)
        mid = low * 0.55 + cluster + rev + thud + wail * 2.2 + inhale * 0.5
        wl = pre_l * 2.2 + post_l * 2.3 * fade; wr = pre_r * 2.2 + post_r * 2.3 * fade   # the whispers carry it on a phone speaker
        return np.stack([mid + wl + wail * 0.5, mid + wr - wail * 0.5], 1)
    finally:
        _length(old)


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
