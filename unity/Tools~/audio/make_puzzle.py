"""Hell's Puzzle's activation cue (docs/sigilbound/art/HELLS_PUZZLE.md 5.5): one sound on the show clock of the
close-up at 1x (Core/PuzzleCloseup: cue time = show time), so it has two sections the pictures only have with the close-up:
  0 - CUE_UNFOLD        the push-in (PreRoll): a low ember crackle and a faint swell into the first tick (was 0.81 s of
                        silence from the push-in's start to the tick);
  CUE_HOLD - +HOLD      the hold at bloom's end (Back): a low hum breathing once with the plates and the glow
                        (PuzzleCloseup.Breath), where the cue used to pause.
BattleController.PuzzleShow starts it with the push-in when both sections will play (close-up at 1x) and otherwise from
CUE_UNFOLD at the unfold's start, seeking over the hold section (the cue then plays exactly as the old one did). The hold
section is its own bus with its own short reverb, silent at both edges, so the seek over it is clean. STRETCH (owner decisions hells-puzzle-3s and -5s, 2026-12-18: the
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
PRE = T(0.25)                        # the close-up's push-in (PuzzleCloseup.PreRoll): the cue's unfold starts here
HOLD = T(0.40)                       # the close-up's hold at bloom's end (PuzzleCloseup.Back)
CUE_UNFOLD, CUE_HOLD = PRE, PRE + T(0.80)   # PuzzleCloseup.CueUnfold, CueHoldAt (= ChainLaunch - Back)
def C(grid): return PRE + T(grid) + (HOLD if grid >= 0.80 else 0)   # a grid time on the cue's (show) clock
BREATHS = 1                          # PuzzleCloseup.BreathCycles: the plates draw in and out once, while the camera is on the box
MOVE = 0.35                          # PuzzleCloseup.Move: the hold's last part, the camera's move (the hum stays open under it)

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

def breath(u):                   # PuzzleCloseup.Breath: 0 open .. 1 drawn in, BREATHS eased cycles over the on-box part of the hold (u 0..1 of the hold)
    w = (HOLD - MOVE) / HOLD; u = np.clip(np.asarray(u) / w, 0, 1); return 0.5 * (1 - np.cos(2 * np.pi * BREATHS * u))

def crackles(sec, rate0, rate1, seed, lo=1400, hi=6000):   # sparse ember pops, the rate rising rate0 -> rate1 per second
    r = np.random.default_rng(seed); n = N(sec); out = np.zeros(n); t = 0.0
    while True:
        t += r.exponential(1 / (rate0 + (rate1 - rate0) * min(1, t / sec)))
        if t >= sec - 0.02: break
        k = N(r.uniform(0.004, 0.012)); e = np.exp(-np.arange(k) / (SR * r.uniform(0.0015, 0.004)))
        e[:N(0.001)] *= np.linspace(0, 1, N(0.001)); e[-N(0.002):] *= np.linspace(1, 0, N(0.002))   # each pop on a fade (L278)
        x = band(r.standard_normal(k), lo * r.uniform(0.8, 1.2), hi) * e * r.uniform(0.25, 1.0) ** 1.5
        i = N(t); out[i:i + k] += x[:n - i]
    return out

def ember_bed():                 # the push-in: ember crackle and a faint swell up to the tick, gone by the first opening
    end = C(0.35); n = N(end); t = tt(n); tick = C(0.10)
    swell = band(noise(n, 1, 120), 180, 1400) * 0.5 + band(noise(n, 1, 121), 500, 2400) * 0.25
    env = np.interp(t, [0, 0.04, 0.16, tick * 0.5, tick, C(0.20), end], [0, 0.0, 0.42, 0.5, 1.0, 0.45, 0]) ** 1.3   # up from 0.05 s on a gentle fade (review: the first 0.35 s were under -45 dB)
    pops = crackles(end, 9, 20, 122) * np.interp(t, [0, 0.04, 0.14, tick, end], [0, 0, 1, 1, 0.3])
    return swell * env * 0.55 + pops * 0.7

def hold_hum():                  # the hold: the core hum's last pitch (80 Hz) held, breathing once with the plates
    n = N(HOLD); t = tt(n); b = breath(t / HOLD)
    f = 80 * (1 - 0.015 * b)                                     # sags a little as the plates draw in
    ph = 2 * np.pi * np.cumsum(f) / SR; ph -= ph[0]              # phase from the section's onset (L278)
    ph2 = 2 * np.pi * np.cumsum(f * 1.0085) / SR; ph2 -= ph2[0]  # a second voice: a slow beat
    tone = 0.5 * np.sin(ph) + sum(np.sin(k * (ph if k % 2 else ph2)) / k ** 0.7 for k in range(2, 9))
    tone = np.tanh(tone * 0.8)
    tone = lp(tone, 130) * 0.4 + band(tone, 130, 2500) + band(tone, 280, 1100) * 0.8   # the weight in harmonics a phone speaker plays (L276)
    tone = tone * (1 - 0.4 * b)                                   # louder open, softer drawn in: in step with the glow
    air = band(noise(n, 1, 130), 350, 1800) * b * 0.35            # the draw: a soft inhale as the plates come in
    pops = crackles(HOLD, 9, 9, 131) * 0.35
    return tone + air + pops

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

L = C(1.75)
BED_GAIN, HOLD_GAIN = 0.55, 0.30   # the push-in's bed and the hold's hum, under the effects (measured: HELLS_PUZZLE.md 5.5)
sfx = mix(L, [
    (tick(), C(0.10), 0.5), (latch(), C(0.20), 0.55), (grinds(), C(0.35), 0.45), (hum(), C(0.15), 0.35),
    (whoosh(30, 500), C(0.80), 0.35, -0.3), (whoosh(31, 560), C(0.81), 0.35, 0.3), (whoosh(32, 470), C(0.82), 0.3, -0.15), (whoosh(33, 600), C(0.83), 0.3, 0.15),
    (rattle(), C(0.90), 0.6), (crush(), C(1.00), 1.0), (tinkle(), C(1.05), 0.5), (clack(), C(1.12), 0.7), (suck(), C(1.15), 0.4), (hiss(), C(1.30), 0.35),
])
bed = mix(L, [(ember_bed(), 0.0, BED_GAIN)])
voice = mix(L, [(open_me, C(0.15), 1.0), (owe_me, C(1.10), 1.0)])
voice = verb(voice, 0.6, 0.3, 3000, predelay=0.01, seed=7, tail=False)
# the whisper about 6 dB under the effects (the effects without the push-in's bed, as before it)
def rms(x): return np.sqrt(np.mean(x ** 2) + 1e-12)
voice *= rms(sfx) / rms(voice) * 10 ** (-6 / 20) * 1.6
x = verb(sfx + bed, 0.9, 0.18, 3500, predelay=0.012, seed=8) [:N(L)] + voice[:N(L)]
# the hold's own bus: a short reverb of its own, faded to silence at both edges so the seek over it (no close-up, 2x/3x,
# a tap) cuts nothing that is sounding
hb = verb(st(hold_hum()), 0.7, 0.2, 3000, predelay=0.01, seed=9, tail=False)[:N(HOLD)]
he = np.interp(tt(len(hb)), [0, 0.06, HOLD - 0.12, HOLD], [0, 1, 1, 0]) ** 1.5
x[N(CUE_HOLD):N(CUE_HOLD) + len(hb)] += hb * he[:, None] * HOLD_GAIN
y = finish(x, -11.8, win=0.2, ceil_db=-2.0)   # ceiling -2.0 (was -1.8): the longer encode came out at -1.13 dBTP, too near the -1 row (L275). STRETCH spreads the crush cluster over more than one 400 ms window: -11.8 here keeps the loudest 400 ms (BS.1770) at the old -12.1 LUFS
os.makedirs(OUT, exist_ok=True)
write_ogg(y, os.path.join(OUT, "sfx_hells_puzzle.ogg"), q=2)
print("sfx_hells_puzzle", stats(y))
