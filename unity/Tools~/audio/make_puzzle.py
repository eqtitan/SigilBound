"""Hell's Puzzle's activation cue (docs/sigilbound/art/HELLS_PUZZLE.md 5.5): one 4.04 s sound on the clip's beat grid,
played by BattleController.PuzzleShow at the unfold's start. STRETCH (owner decisions hells-puzzle-3s and -5s, 2026-12-18: the
whole cinematic about 2.15 s -> 5.0 s at 1x, spread evenly) moves every event to its stretched beat (grid x STRETCH) and
lengthens the slow layers (hum swell, grind ripple, rattle, wisp, hiss, whisper); the short hits (tick, latch, whoosh,
crush, tinkle, clack) keep their own length and pitch, so nothing is resampled. Must equal Core/PuzzleCloseup.Stretch. Entirely code-made (numpy, ffmpeg): no recordings, no
voice asset, no TTS.

The whispered line "Open me... and owe me." is a PLACEHOLDER: shaped breath noise through moving vowel formants
(o-pe-n-mee ... a-n-o-mee), split so "owe me" lands on the price. It suggests a whisper without real words; the words
show as a subtitle in the battle banner. Replace it with a recorded or licensed voice when one is chosen.

Run:  python3 make_puzzle.py   (writes Assets/Resources/Audio/sfx_hells_puzzle.ogg; then re-measure its row in
      sfx-loudness.csv with sfx_measure.py). Without ffmpeg on PATH the ogg is written with soundfile (libsndfile Vorbis).
"""
import os, shutil
import numpy as np
from stereo import *

STRETCH = 5.0 / 2.15                 # seconds per grid second (Core/PuzzleCloseup.Stretch)
def T(x): return x * STRETCH         # a grid time or a slow layer's length, stretched

if shutil.which("ffmpeg") is None:   # libsndfile's Vorbis encoder instead (quality about ffmpeg's -q:a 2)
    import soundfile as _sf
    def write_ogg(x, path, q=2, sr=SR):
        x = np.asarray(x, dtype=np.float32)
        if x.ndim == 1: x = np.stack([x, x], 1)
        _sf.write(path, x, sr, format="OGG", subtype="VORBIS", compression_level=0.7)

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Resources", "Audio")
g = np.random.default_rng(1129)

def add(a, b):
    o = np.zeros(max(len(a), len(b))); o[:len(a)] += a; o[:len(b)] += b; return o

def burst(sec, lo, hi, tau, seed):
    n = N(sec); return band(noise(n, 0, seed), lo, hi) * np.exp(-tt(n) / tau)

def tick():                      # 0.10 dry iron tick (the shiver)
    return modal([(2350, 1, 0.03), (3720, 0.6, 0.02), (5100, 0.3, 0.015)], 0.12, seed=1) * 0.6

def latch():                     # 0.20 lid snap (small metal latch)
    return add(modal([(1800, 1, 0.05), (2900, 0.7, 0.04), (4400, 0.4, 0.03)], 0.15, seed=2), burst(0.03, 2000, 8000, 0.006, 3) * 0.5)

def grinds():                    # 0.35-0.80 bone-on-iron slides, 12 short grinds rising in pitch
    out = np.zeros(N(T(0.5)))
    for i in range(12):
        f = 300 * 2 ** (i / 10); x = burst(0.07, f * 0.7, f * 3, 0.03, 10 + i) * np.hanning(N(0.07))
        at = N(T(0.035 * i)); out[at:at + len(x)] += x[:len(out) - at] * (0.6 + 0.04 * i)
    return out

def hum():                       # core hum swelling to 0.75
    n = N(T(0.6)); t = tt(n); f = 55 + 25 * (t / T(0.6)) ** 2
    ph = 2 * np.pi * np.cumsum(f) / SR
    x = np.sin(ph) + 0.5 * np.sin(2 * ph) + 0.25 * np.sin(3 * ph + 0.3)
    return x * np.interp(t, [0, T(0.4), T(0.55), T(0.6)], [0, 0.8, 1, 0.3])

def whoosh(seed, f0):            # 0.80 chain whip (x4, detuned)
    n = N(0.18); t = tt(n); x = noise(n, 0, seed)
    c = f0 * (1 + 4 * (t / 0.18) ** 2)
    y = np.zeros(n); hop = 256
    for i in range(0, n, hop):
        seg = x[i:i + hop * 2]; y[i:i + len(seg)] += band(seg, c[i] * 0.6, c[i] * 1.8)[:len(seg)] * np.hanning(len(seg))
    return y * np.interp(t, [0, 0.12, 0.18], [0.2, 1, 0])

def rattle():                    # 0.90-1.00 chain rattle tightening
    out = np.zeros(N(T(0.14)))
    for i in range(22):
        at = N(T(0.1) * (i / 22) ** 0.7); x = modal([(g.uniform(1500, 3800), 1, 0.012)], 0.03, seed=40 + i) * g.uniform(0.3, 0.8)
        out[at:at + len(x)] += x[:len(out) - at]
    return out

def crush():                     # 1.00 low impact + bass drop + red-flash sizzle
    n = N(0.6); t = tt(n)
    boom = np.sin(2 * np.pi * np.cumsum(48 * (1 + 1.5 * np.exp(-t / 0.04))) / SR) * np.exp(-t / 0.22)
    drop = np.sin(2 * np.pi * np.cumsum(90 * np.exp(-t / 0.15) + 30) / SR) * np.exp(-t / 0.35) * 0.6
    sizzle = hp(noise(n, 0, 60), 3000) * np.exp(-t / 0.12) * 0.35
    crack = burst(0.05, 400, 4000, 0.01, 61) * 1.2
    out = boom + drop + sizzle; out[:len(crack)] += crack[:n]
    return out

def tinkle():                    # 1.05 glyph shatter tinkle
    out = np.zeros(N(0.4))
    for i in range(9):
        at = N(g.uniform(0, 0.08)); x = modal([(g.uniform(3000, 7000), 1, 0.08)], 0.25, seed=70 + i) * g.uniform(0.2, 0.5)
        out[at:at + len(x)] += x[:len(out) - at]
    return out

def clack():                     # 1.12 hard metallic clack (snap shut)
    return add(modal([(620, 1, 0.08), (1450, 0.8, 0.06), (2600, 0.5, 0.04), (3900, 0.3, 0.03)], 0.25, seed=80), burst(0.02, 800, 6000, 0.004, 81))

def suck():                      # 1.15-1.30 wisp suck-in (a reversed breath)
    x = burst(T(0.18), 600, 5000, T(0.06), 90)[::-1]
    return x * np.linspace(0.2, 1, len(x))

def hiss():                      # 1.30-1.50 cooling hiss
    n = N(T(0.35)); return hp(noise(n, 0, 95), 2500) * np.exp(-tt(n) / T(0.14)) * 0.5

# whisper placeholder: breath noise through vowel formants (F1, F2, F3 per vowel), syllable envelopes
V = {"o": (480, 860, 2450), "e": (560, 1750, 2500), "n": (300, 1300, 2400), "i": (300, 2250, 2950), "a": (720, 1220, 2550), "u": (350, 800, 2300)}
def whisper(sylls, sec):
    sylls = [(T(a), v, e) for a, v, e in sylls]; sec = T(sec)   # a slower breath, formants (pitch) unchanged
    n = N(sec); src = hp(noise(n, 0, 101), 300)
    times = np.array([s[0] for s in sylls]); u = np.linspace(0, 1, 512) * sec
    def track(j): return lambda q: float(np.interp(q * sec, times, [V[s[1]][j] for s in sylls]))
    env = np.interp(tt(n), times, [s[2] for s in sylls])
    y = formant_filter(src * env, [track(0), track(1), track(2)], bw=(110, 140, 220))
    return lp(y, 6000)

open_me = whisper([(0.0, "o", 0.0), (0.06, "o", 1.0), (0.16, "e", 0.8), (0.24, "n", 0.5), (0.30, "n", 0.2), (0.34, "i", 0.9), (0.50, "i", 0.6), (0.55, "i", 0.0)], 0.56)
owe_me = whisper([(0.0, "a", 0.0), (0.05, "a", 0.8), (0.12, "n", 0.4), (0.18, "o", 1.0), (0.30, "u", 0.7), (0.34, "n", 0.3), (0.38, "i", 0.9), (0.48, "i", 0.4), (0.50, "i", 0.0)], 0.5)

L = T(1.75)
sfx = mix(L, [
    (tick(), T(0.10), 0.5), (latch(), T(0.20), 0.55), (grinds(), T(0.35), 0.45), (hum(), T(0.15), 0.35),
    (whoosh(30, 500), T(0.80), 0.35, -0.3), (whoosh(31, 560), T(0.81), 0.35, 0.3), (whoosh(32, 470), T(0.82), 0.3, -0.15), (whoosh(33, 600), T(0.83), 0.3, 0.15),
    (rattle(), T(0.90), 0.6), (crush(), T(1.00), 1.0), (tinkle(), T(1.05), 0.5), (clack(), T(1.12), 0.7), (suck(), T(1.15), 0.4), (hiss(), T(1.30), 0.35),
])
voice = mix(L, [(open_me, T(0.15), 1.0), (owe_me, T(1.10), 1.0)])
voice = verb(voice, 0.6, 0.3, 3000, predelay=0.01, seed=7, tail=False)
# the whisper about 6 dB under the effects
def rms(x): return np.sqrt(np.mean(x ** 2) + 1e-12)
voice *= rms(sfx) / rms(voice) * 10 ** (-6 / 20) * 1.6
x = verb(sfx, 0.9, 0.18, 3500, predelay=0.012, seed=8) [:N(L)] + voice[:N(L)]
y = finish(x, -11.8, win=0.2, ceil_db=-1.8)   # STRETCH spreads the crush cluster over more than one 400 ms window: -11.8 here keeps the loudest 400 ms (BS.1770) at the old -12.1 LUFS
os.makedirs(OUT, exist_ok=True)
write_ogg(y, os.path.join(OUT, "sfx_hells_puzzle.ogg"), q=2)
print("sfx_hells_puzzle", stats(y))
