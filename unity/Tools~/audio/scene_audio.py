"""Scene audio pass (owner feedback 2026-12-04: "the audio sounds harsh"; ambience, music, crossfades, positional scene
sounds). Runs inside Blender's Python (numpy + audaspace), since the studio laptop has no ffmpeg or system Python (L259):

  blender -b --factory-startup --python scene_audio.py -- audit  <dir> <out.csv>     measure every amb_/music_ file
  blender -b --factory-startup --python scene_audio.py -- build  <src dir> <out dir>  make the scene set from the originals
  blender -b --factory-startup --python scene_audio.py -- table  <dir> <out.csv>     the committed measurement table
                                                                                    (Tests~/SceneAudioTests.cs reads it)
  blender -b --factory-startup --python scene_audio.py -- clips  <before> <after> <out dir>   before/after MP3s

`build` reads the shipped originals (the 2026-12-04 main files: CC0 field recordings designed by make_real.py, the CC0
battle theme and the project-made music) and writes:
  - every music loop normalised to -16 LUFS integrated, true peak <= -1.5 dBTP after Vorbis, harsh presence tamed;
  - every ambience bed at -24 LUFS integrated, true peak <= -4 dBTP, seam made equal-power, harsh presence tamed;
  - ten new beds so every biome has a fitting one (designed from the shipped CC0 beds plus code-made layers);
  - two positional loops (amb_pt_fire, amb_pt_water) for fire bowls, braziers, torches and the shoreline.
The numbers stand in for ears: nobody on this pass could listen. AUDIO_STANDARD section 2 sets the targets.
"""
import sys, os, csv, math, glob
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from scene_dsp import *

MUSIC_LUFS, MUSIC_TP = -16.0, -1.5           # standard: -16 +-1, <= -1 dBTP (0.5 dB kept for the encoder)
BED_LUFS, BED_TP = -24.0, -4.0               # standard: -24 +-2, <= -3 dBTP
PT_LUFS, PT_TP = -24.0, -6.0                 # positional loops: set like beds; code sets distance and pan
STING_LOUD, STING_TP = -11.0, -1.5           # the victory sting: loudest 400 ms (stings -11 +-2), played on the music bus
PRES_MAX_MUSIC, PRES_MAX_BED = -12.5, -9.0  # presence (2.5-6 kHz vs body) above this is tamed (harshness, see scene_dsp)
BED_S, BED_SR, BED_KBPS = 24.0, 32000, 112   # beds stay 24 s at 32 kHz; variety comes from scatter cues in code. Sources are encoded
# generously: Unity re-encodes every file at its import quality (AudioImportRules), so the APK size follows the duration,
# and a thin source would be compressed twice (a watery, swirly top end reads as harsh).


def args(): return sys.argv[sys.argv.index("--") + 1:]


def scene_files(d):
    return sorted(glob.glob(os.path.join(d, "amb_*.ogg")) + glob.glob(os.path.join(d, "music_*.ogg")))


def row(path, m):
    b = os.path.basename(path)
    f = lambda v: "" if v is None or (isinstance(v, float) and math.isnan(v)) else (round(v, 2) if isinstance(v, float) else v)
    return [b, m["sr"], m["ch"], f(m["dur"]), f(m["lufs"]), f(m["loud400"]), f(m["tp"]), f(m["pres"]), f(m["fizz"]), m["clip"], m["clicks"],
            f(m.get("seam_jump")), f(m.get("seam_level_db")), f(m.get("seam_spec"))]


HEAD = ["file", "rate", "ch", "dur_s", "lufs", "loud400", "tp_dbtp", "presence_db", "fizz_db", "clipped_runs", "clicks", "seam_jump", "seam_level_db", "seam_spec"]


def audit(d, out, files=None):
    rows = []
    for p in files or scene_files(d):
        loop = not os.path.basename(p).startswith("music_victory")
        rows.append(row(p, analyse(p, loop)))
        print(" ".join(str(v) for v in rows[-1]))
    with open(out, "w", newline="") as fh:
        w = csv.writer(fh); w.writerow(HEAD); w.writerows(rows)


# ------------------------------------------------------------------ code-made layers (no samples)
def rng(seed): return np.random.default_rng(seed)


def noise(n, seed, ch=2): return rng(seed).standard_normal((n, ch))


def colored(n, sr, seed, slope_db_oct, lo=20, hi=None, ch=2):
    """Noise with a spectral slope (-3 pink, -6 brown) band-limited lo..hi, circular (loops)."""
    x = noise(n, seed, ch)
    hi = hi or sr / 2
    return fft_eq(x, sr, lambda F: slope_db_oct * np.log2(np.maximum(F, lo) / 1000.0) + highpass(F, lo, 2) + lowpass(F, hi, 4))


def slow_env(n, sr, seed, rate_hz, depth, ch=1):
    """A smooth random gain curve (0..1 + depth swing), circular: band-limited noise below rate_hz."""
    e = fft_eq(noise(n, seed, ch), sr, lambda F: np.where(F < rate_hz, 0.0, -120.0))
    e = e / (np.abs(e).max() + 1e-9)
    return 1 + depth * e


def wind(n, sr, seed, lo=150, hi=1400, gust=0.12):
    """Moving band of noise: two band layers swapped by slow gust curves."""
    a = colored(n, sr, seed, -3, lo, hi) * slow_env(n, sr, seed + 1, gust, 0.7)
    b = fft_eq(colored(n, sr, seed + 2, -3, lo * 1.6, hi * 1.5), sr, lambda F: bell(F, (lo * hi) ** 0.5 * 1.3, 4, 1.2)) * slow_env(n, sr, seed + 3, gust * 0.8, 0.8)
    return a * 0.7 + b * 0.4


def events(n, sr, seed, per_min, make, jitter=True, ch=2):
    """Scatter one-shots (make(rng) -> array [m, ch]) at a Poisson rate, wrapping at the end (loop-safe)."""
    r = rng(seed); out = np.zeros((n, ch))
    k = max(1, int(round(per_min * n / sr / 60)))
    for i in range(k):
        t0 = int((i + r.uniform(0.15, 0.85) if jitter else i + 0.5) * n / k)
        e = make(r)
        idx = (np.arange(len(e)) + t0) % n
        out[idx] += e
    return out


def pan(m, p):
    """Mono [m] -> stereo with equal-power pan p -1..1."""
    a = (p + 1) * np.pi / 4
    return np.stack([m * math.cos(a), m * math.sin(a)], axis=1)


def modal(sr, freqs, decays, amps, dur, seed=0):
    t = np.arange(int(dur * sr)) / sr
    return sum(a * np.sin(2 * np.pi * f * t + seed * 0.7) * np.exp(-t / d) for f, d, a in zip(freqs, decays, amps))


def soft_attack(x, sr, ms):
    k = min(len(x), int(ms * 1e-3 * sr)); x = x.copy(); x[:k] *= np.sin(np.linspace(0, np.pi / 2, k)) ** 2; return x


def cricket(sr, seed):
    """One chirp train: 4-6 pulses of a 4.2-4.8 kHz tone, soft edges."""
    r = rng(seed); f = r.uniform(4200, 4800); out = []
    for _ in range(int(r.integers(4, 7))):
        t = np.arange(int(0.018 * sr)) / sr
        out.append(np.sin(2 * np.pi * f * t) * np.hanning(len(t))); out.append(np.zeros(int(0.022 * sr)))
    return np.concatenate(out)


def frog(sr, seed):
    """A low croak: a 90-140 Hz pulse train through two formants."""
    r = rng(seed); f0 = r.uniform(90, 140); d = r.uniform(0.18, 0.32); n = int(d * sr); t = np.arange(n) / sr
    src = (np.sin(2 * np.pi * f0 * t) > 0.6).astype(float) * np.hanning(n)
    y = fft_eq(src[:, None], sr, lambda F: bell(F, 420, 14, 0.8) + bell(F, 1100, 8, 0.7) + lowpass(F, 1800, 3) - 12)[:, 0]
    return y


def creak(sr, seed):
    """Wood under strain: a stick-slip pulse train (rate gliding 30-90 Hz) through wood resonances."""
    r = rng(seed); d = r.uniform(0.35, 0.9); n = int(d * sr); t = np.arange(n) / sr
    rate = np.interp(t, [0, d], [r.uniform(30, 60), r.uniform(50, 95)])
    ph = np.cumsum(rate / sr); pulses = (np.diff(np.floor(ph), prepend=0) > 0).astype(float)
    pulses *= 1 + 0.5 * r.standard_normal(n)
    y = fft_eq(pulses[:, None], sr, lambda F: bell(F, r.uniform(380, 520), 18, 0.5) + bell(F, r.uniform(900, 1300), 12, 0.6) + lowpass(F, 2500, 3) - 20)[:, 0]
    return y * np.hanning(n) ** 0.5


def knock(sr, seed):
    r = rng(seed)
    return modal(sr, [r.uniform(180, 240), r.uniform(430, 520), r.uniform(900, 1100)], [0.05, 0.03, 0.015], [1, 0.5, 0.25], 0.25)


def bell_far(sr, f0, dur=7.0):
    """A distant bell: inharmonic partials, long decay, air-absorbed (top cut)."""
    ratios, decays, amps = [0.5, 1.0, 1.19, 1.56, 2.0, 2.74], [3.5, 2.6, 2.0, 1.4, 1.1, 0.7], [0.6, 1.0, 0.5, 0.35, 0.3, 0.15]
    y = modal(sr, [f0 * k for k in ratios], decays, amps, dur)
    y = fft_eq(soft_attack(y, sr, 8)[:, None], sr, lambda F: lowpass(F, 1800, 2))[:, 0]
    return y


def glass_tone(sr, seed, dur):
    """Singing glass: three near-harmonic partials that swell and beat slowly (no hard attack)."""
    r = rng(seed); f = r.uniform(520, 820); n = int(dur * sr); t = np.arange(n) / sr
    env = np.sin(np.pi * t / dur) ** 2
    y = sum(a * np.sin(2 * np.pi * (f * k + r.uniform(-0.6, 0.6)) * t) for k, a in [(1, 1), (2.01, 0.35), (2.98, 0.12)])
    return y * env


def shimmer(sr, seed):
    """A crystal glint: a short cluster of soft high partials (2-4 kHz), 40 ms swell, 1 s ring."""
    r = rng(seed); f = r.uniform(1900, 3200)
    y = modal(sr, [f, f * 1.5, f * 2.07], [0.9, 0.6, 0.3], [1, 0.4, 0.15], 1.2)
    return soft_attack(y, sr, 40)


def thunder_far(sr, seed):
    """A distant roll: brown noise bursts under 180 Hz with a slow swell and a long tail."""
    r = rng(seed); d = r.uniform(3.5, 6.0); n = int(d * sr); t = np.arange(n) / sr
    x = colored(n, sr, seed, -6, 25, 180, 1)[:, 0]
    env = (1 - np.exp(-t / 0.35)) * np.exp(-t / (d * 0.35)) * (1 + 0.6 * slow_env(n, sr, seed + 9, 3.0, 0.8)[:, 0])
    return x * env


def slap(sr, seed):
    """Water against a pier post: a short low-passed noise burst with a hollow resonance."""
    r = rng(seed); n = int(r.uniform(0.15, 0.3) * sr); t = np.arange(n) / sr
    x = noise(n, seed, 1)[:, 0] * np.exp(-t / 0.05)
    return fft_eq(x[:, None], sr, lambda F: lowpass(F, 1400, 3) + bell(F, r.uniform(250, 400), 8, 0.6))[:, 0]


def grit(sr, seed):
    """Wind-blown sand hiss: a soft-edged band of high noise, 0.5-1.5 s."""
    r = rng(seed); n = int(r.uniform(0.5, 1.5) * sr)
    x = noise(n, seed, 2) * np.hanning(n)[:, None]
    return fft_eq(x, sr, lambda F: highpass(F, 2500, 2) + lowpass(F, 7000, 3))


# ------------------------------------------------------------------ the build
def taper_harsh(x, sr, pres_max, max_cut=6.0, ratio=1.0):
    """If the presence band is over the limit, a smooth dip at 3.5 kHz plus a gentle shelf above 7 kHz brings it down."""
    p, fz = harshness(x, sr)
    over = p - pres_max
    if over <= 0 and fz <= pres_max - 2: return x, 0.0
    cut = min(max_cut, ratio * max(0.0, over) + 0.5)
    fcut = min(max_cut, ratio * max(0.0, fz - (pres_max - 2)) + 0.5)
    y = fft_eq(x, sr, lambda F: bell(F, 3500, -cut, 1.6) + shelf(F, 7500, -fcut))
    return y, cut


def finish_bed(x, sr, name, log):
    x = x - x.mean(axis=0)
    x, cut = taper_harsh(x, sr, PRES_MAX_BED, 9.0, 0.5)   # half the excess: a bright bed (rain, insects) stays itself
    x = fft_eq(x, sr, lambda F: highpass(F, 35, 2))     # no sub rumble a phone speaker cannot play (only eats headroom)
    y = normalise(x, sr, BED_LUFS, BED_TP)
    log.append(f"{name}: presence cut {cut:.1f} dB")
    return y


def encode_checked(path, x, sr, kbps, ceil, loop=True, log=None):
    """Encode, decode, re-measure. If the codec pushed the true peak over the ceiling, limit lower and encode again. If the
    decoded loop no longer meets itself (the first pass found the Vorbis round trip turned music_map's seam from 1.7 into a
    17x step), give it the 6 ms wrap fade and encode again."""
    c = ceil; faded = False
    for _ in range(5):
        y = limit(x, sr, c) if c < ceil else x
        write(path, y, sr, kbps)
        d, _sr = load(path)
        tp = true_peak(d)
        if tp > ceil + 0.5:                # +0.5: the gate in Tests~ is the standard's ceiling, ceil keeps 0.5 dB spare
            c -= (tp - ceil) + 0.2; continue
        if loop and not faded and seam(d, sr)["jump"] > 4:
            x = wrap_fade(x, sr); faded = True
            if log is not None: log.append(f"{os.path.basename(path)}: wrap fade after the encode round trip")
            continue
        return tp
    return tp


def build(src, out):
    log = []
    os.makedirs(out, exist_ok=True)
    SR = BED_SR; N = int(BED_S * SR)
    B = {}
    for p in sorted(glob.glob(os.path.join(src, "amb_*.ogg"))):
        x, sr = load(p)
        B[os.path.basename(p)[4:-4]] = resample(x, sr, SR)
    beds = {}
    # existing beds: harshness tamed, levelled; a bed whose end does not meet its start (audit: amb_fire jumped 10x the
    # sample-to-sample RMS at the wrap, a click every 24 s) is re-closed with a 0.5 s equal-power crossfade
    for k in ["forest", "meadow", "shore", "wind", "marsh", "fire", "storm", "caldera"]:
        x = B[k]
        if x.shape[0] > N: x = x[:N]
        s = seam(x, SR)
        if s["jump"] > 4 or s["spec"] > 2.5:
            x = make_loop(x, SR, 0.5); log.append(f"amb_{k}: seam re-closed (jump {s['jump']:.1f}, spec {s['spec']:.2f})")
        beds[k] = x
    n = N
    # --- new beds (every source below is a shipped CC0-derived bed or a code-made layer)
    beds["canyon"] = (fft_eq(B["wind"], SR, lambda F: lowpass(F, 2200, 3)) * 0.85
                      + colored(n, SR, 21, -6, 30, 260) * slow_env(n, SR, 22, 0.08, 0.8) * 0.05
                      + events(n, SR, 23, 5, lambda r: grit(SR, int(r.integers(1e6)))) * 0.03)
    beds["ruins"] = (fft_eq(B["meadow"], SR, lambda F: lowpass(F, 6500, 2)) * 0.55
                     + wind(n, SR, 31, 300, 1800, 0.1) * 0.025
                     + fft_eq(colored(n, SR, 32, -3, 500, 1500) * slow_env(n, SR, 33, 0.07, 0.9), SR, lambda F: bell(F, 820, 10, 0.25) + bell(F, 1240, 7, 0.25) - 10) * 0.05
                     + events(n, SR, 34, 2.5, lambda r: pan(bell_far(SR, r.uniform(180, 240)), r.uniform(-0.6, 0.6))) * 0.012)
    beds["crystal"] = (colored(n, SR, 41, -6, 30, 500) * 0.06
                       + fft_eq(B["wind"], SR, lambda F: lowpass(F, 1500, 3) - 6) * 0.5
                       + pan(np.sin(2 * np.pi * 55 * np.arange(n) / SR) * 0.6 + np.sin(2 * np.pi * 82.5 * np.arange(n) / SR) * 0.4, 0) * slow_env(n, SR, 42, 0.05, 0.5) * 0.004
                       + events(n, SR, 43, 9, lambda r: pan(shimmer(SR, int(r.integers(1e6))), r.uniform(-0.8, 0.8))) * 0.006)
    beds["glass"] = (fft_eq(B["wind"], SR, lambda F: lowpass(F, 3000, 2)) * 0.7
                     + events(n, SR, 51, 4, lambda r: pan(glass_tone(SR, int(r.integers(1e6)), r.uniform(4, 7)), r.uniform(-0.7, 0.7))) * 0.006
                     + events(n, SR, 52, 4, lambda r: grit(SR, int(r.integers(1e6)))) * 0.025)
    beds["harbor"] = (B["shore"] * 0.8
                      + events(n, SR, 61, 6, lambda r: pan(creak(SR, int(r.integers(1e6))), r.uniform(-0.8, 0.8))) * 0.05
                      + events(n, SR, 62, 9, lambda r: pan(slap(SR, int(r.integers(1e6))), r.uniform(-0.5, 0.5))) * 0.09
                      + events(n, SR, 63, 3, lambda r: pan(knock(SR, int(r.integers(1e6))), r.uniform(-0.7, 0.7))) * 0.02
                      + events(n, SR, 64, 1.3, lambda r: pan(bell_far(SR, r.uniform(420, 520), 5), r.uniform(-0.8, 0.8))) * 0.008)
    beds["moor"] = (fft_eq(B["wind"], SR, lambda F: lowpass(F, 1100, 3)) * 0.85
                    + fft_eq(B["marsh"], SR, lambda F: bell(F, 4500, 3, 1.0) + highpass(F, 3000, 3) - 4) * 0.3
                    + pan(np.sin(2 * np.pi * (1760 / BED_S) * np.arange(n) / SR), 0) * slow_env(n, SR, 71, 0.04, 0.9) * 0.003)
    beds["fen"] = (fft_eq(B["marsh"], SR, lambda F: lowpass(F, 4500, 2)) * 0.8
                   + events(n, SR, 81, 10, lambda r: pan(frog(SR, int(r.integers(1e6))), r.uniform(-0.8, 0.8))) * 0.05
                   + colored(n, SR, 82, -6, 30, 300) * 0.02)
    beds["crag"] = (fft_eq(B["wind"], SR, lambda F: shelf(F, 900, 3) + lowpass(F, 4500, 2)) * 0.9
                    + wind(n, SR, 91, 200, 2200, 0.15) * 0.03
                    + events(n, SR, 92, 2.5, lambda r: pan(thunder_far(SR, int(r.integers(1e6))), r.uniform(-0.6, 0.6))) * 0.25)
    beds["forest_night"] = (fft_eq(B["forest"], SR, lambda F: lowpass(F, 1800, 3)) * 0.7
                            + events(n, SR, 101, 24, lambda r: pan(cricket(SR, int(r.integers(1e6))), r.uniform(-0.9, 0.9))) * 0.01)
    beds["meadow_night"] = (fft_eq(B["meadow"], SR, lambda F: lowpass(F, 1600, 3)) * 0.55
                            + fft_eq(B["marsh"], SR, lambda F: highpass(F, 3000, 3)) * 0.35
                            + events(n, SR, 111, 30, lambda r: pan(cricket(SR, int(r.integers(1e6))), r.uniform(-0.9, 0.9))) * 0.008)
    # Home follows the player's real time of day (owner 2026-12-04): a day camp, dusk, and a warm firelit night camp.
    # (the shipped fire bed clicks at its wrap, so each home bed is closed again with a 0.5 s crossfade below)
    fire_l = B["fire"]
    beds["home_day"] = (fft_eq(B["meadow"], SR, lambda F: lowpass(F, 7000, 2)) * 0.5
                        + fft_eq(B["wind"], SR, lambda F: lowpass(F, 1800, 2)) * 0.35
                        + fft_eq(fire_l, SR, lambda F: lowpass(F, 4000, 2)) * 0.12)
    beds["home_dusk"] = (fft_eq(B["forest"], SR, lambda F: lowpass(F, 3500, 2)) * 0.55
                         + events(n, SR, 131, 10, lambda r: pan(cricket(SR, int(r.integers(1e6))), r.uniform(-0.9, 0.9))) * 0.006
                         + fft_eq(fire_l, SR, lambda F: lowpass(F, 5000, 2)) * 0.3)
    beds["home_night"] = (fft_eq(fire_l, SR, lambda F: highpass(F, 90, 2) + bell(F, 250, 2, 1.5)) * 0.75
                          + events(n, SR, 141, 26, lambda r: pan(cricket(SR, int(r.integers(1e6))), r.uniform(-0.9, 0.9))) * 0.008
                          + fft_eq(B["wind"], SR, lambda F: lowpass(F, 900, 3)) * 0.25)
    for k in ["home_day", "home_dusk", "home_night"]: beds[k] = make_loop(beds[k], SR, 0.5)
    for k, x in beds.items():
        y = finish_bed(x, SR, "amb_" + k, log)
        tp = encode_checked(os.path.join(out, f"amb_{k}.ogg"), y, SR, BED_KBPS, BED_TP, True, log)
        log.append(f"amb_{k}: tp after encode {tp:.2f}")
    # --- positional loops (mono-centred stereo so the code's pan places them)
    PN = int(8.0 * SR)
    fire = fft_eq(B["fire"][:PN + int(0.5 * SR)], SR, lambda F: highpass(F, 120, 2) + lowpass(F, 6000, 2))
    fire = make_loop(fire.mean(axis=1, keepdims=True).repeat(2, 1), SR, 0.5)
    water = fft_eq(B["shore"][:PN + int(0.5 * SR)], SR, lambda F: lowpass(F, 3500, 2) + highpass(F, 80, 2))
    water = make_loop(water.mean(axis=1, keepdims=True).repeat(2, 1), SR, 0.5) + events(PN, SR, 121, 14, lambda r: pan(slap(SR, int(r.integers(1e6))), 0)) * 0.08
    for k, x in [("pt_fire", fire), ("pt_water", water)]:
        y = normalise(fft_eq(x - x.mean(0), SR, lambda F: highpass(F, 60, 2)), SR, PT_LUFS, PT_TP)
        tp = encode_checked(os.path.join(out, f"amb_{k}.ogg"), y[:, :1], SR, 80, PT_TP, True, log)
        log.append(f"amb_{k}: tp after encode {tp:.2f}")
    # --- music
    for p in sorted(glob.glob(os.path.join(src, "music_*.ogg"))):
        name = os.path.basename(p)[:-4]
        x, sr = render_act2() if name == "music_act2" else load(p)
        finish_music(name, x, sr, out, log)
    with open(os.path.join(out, "_build_log.txt"), "w") as fh: fh.write("\n".join(log))
    print("\n".join(log))


def render_act2():
    """music_act2 is re-rendered from its generator (make_music2.act2) instead of post-processed: the seam was in the
    arrangement (the all-in last section stopped dead into the sparse bar 1, and the wind's gust curve did not wrap),
    which no crossfade can fix. The generator's own render folds every tail past the end onto the start."""
    import make_music2
    y = np.asarray(make_music2.act2(), dtype=np.float64)
    return y, make_music2.SR


def finish_music(name, x, sr, out, log):
    x = x - x.mean(axis=0)
    loop = name != "music_victory"
    x, nclk = declick(x, sr, loop)          # audit: music_titan ticked on every note start (243 in 70 s), boss 42, map 19
    x, cut = taper_harsh(x, sr, PRES_MAX_MUSIC)
    if loop:
        s = seam(x, sr)
        if s["jump"] > 4: x = wrap_fade(x, sr); log.append(f"{name}: wrap fade (jump {s['jump']:.1f})")
    log.append(f"{name}: {nclk} ticks softened")
    if name == "music_victory":
        y = normalise(x, sr, STING_LOUD - (3.01 if x.shape[1] == 1 else 0), STING_TP, key="loud400")
    else:
        y = normalise(x, sr, MUSIC_LUFS - (3.01 if x.shape[1] == 1 else 0), MUSIC_TP)   # mono plays from both speakers: 3 dB louder as heard
    kbps = 192 if x.shape[1] == 2 else 112   # generous source; Unity re-encodes at its music quality (0.45)
    tp = encode_checked(os.path.join(out, name + ".ogg"), y, sr, kbps, MUSIC_TP, loop, log)
    log.append(f"{name}: presence cut {cut:.1f} dB, tp after encode {tp:.2f}")


def act2_only(out):
    log = []
    x, sr = render_act2()
    finish_music("music_act2", x, sr, out, log)
    print("\n".join(log))


def table(d, out):
    """The committed measurement table: one row per amb_/music_ file with its sha256, so a re-encoded file without a
    fresh measurement fails Tests~ (SceneAudioTests)."""
    rows = []
    for p in scene_files(d):
        loop = not os.path.basename(p).startswith("music_victory")
        m = analyse(p, loop)
        rows.append(row(p, m) + [os.path.getsize(p), sha256(p)])
        print(" ".join(str(v) for v in rows[-1][:14]))
    with open(out, "w", newline="") as fh:
        w = csv.writer(fh, lineterminator="\n"); w.writerow(HEAD + ["bytes", "sha256"]); w.writerows(rows)


# ------------------------------------------------------------------ before/after clips
HEARD_MUSIC = 0.6 * 0.55        # default music slider x MusicMax (Sound.cs)
HEARD_AMB = 0.8 * 0.6           # default effects slider x AmbMax
THEMES = ["dusk forest", "teal shore", "red badlands", "green marsh", "gold ruins", "blossom forest", "moonlit shore", "amethyst badlands",
          "glow marsh", "burning ruins", "saltreach harbor", "black fens", "wraithmoor barrows", "ember groves", "storm coast", "glass desert",
          "stormcrown crag"]
OLD_BEDS = ["forest", "shore", "wind", "marsh", "meadow", "meadow", "shore", "wind", "marsh", "fire", "shore", "marsh", "wind", "fire", "storm", "wind", "storm"]
NEW_BEDS = ["forest", "shore", "canyon", "marsh", "ruins", "meadow", "shore", "crystal", "fen", "fire", "harbor", "fen", "moor", "fire", "storm", "glass", "crag"]


def clip_of(path, sec, sr=44100, gain=1.0, loops=2, play_sr=None):
    x, s = load(path)
    if play_sr is None and os.path.basename(path).startswith("amb_") and os.path.dirname(os.path.abspath(path)) == AFTER_DIR: play_sr = 24000   # beds ship at 24 kHz now (AudioImportRules)
    if play_sr: x = resample(x, s, play_sr); s = play_sr
    x = resample(x, s, sr)
    if x.shape[1] == 1: x = x.repeat(2, 1)
    n = int(sec * sr)
    if x.shape[0] < n: x = np.concatenate([x] * int(math.ceil(n / x.shape[0])))   # a loop played round: the seam is heard
    y = x[:n] * gain
    f = int(0.05 * sr); y[:f] *= np.linspace(0, 1, f)[:, None]; y[-int(0.8 * sr):] *= np.linspace(1, 0, int(0.8 * sr))[:, None]
    return y


AFTER_DIR = None


def clips(before, after, out):
    global AFTER_DIR; AFTER_DIR = os.path.abspath(after)
    os.makedirs(out, exist_ok=True)
    SR = 44100
    for i, (t, ob, nb) in enumerate(zip(THEMES, OLD_BEDS, NEW_BEDS)):
        slug = t.replace(" ", "-")
        # 30 s: a 24 s bed played round once, so the loop seam is inside the clip. At the in-game default gain.
        write(os.path.join(out, f"biome-{i:02d}-{slug}-before.mp3"), clip_of(os.path.join(before, f"amb_{ob}.ogg"), 30, SR, HEARD_AMB), SR, 160, "mp3")
        write(os.path.join(out, f"biome-{i:02d}-{slug}-after.mp3"), clip_of(os.path.join(after, f"amb_{nb}.ogg"), 30, SR, HEARD_AMB), SR, 160, "mp3")
    write(os.path.join(out, "biome-titan-caldera-before.mp3"), clip_of(os.path.join(before, "amb_caldera.ogg"), 30, SR, HEARD_AMB), SR, 160, "mp3")
    write(os.path.join(out, "biome-titan-caldera-after.mp3"), clip_of(os.path.join(after, "amb_caldera.ogg"), 30, SR, HEARD_AMB), SR, 160, "mp3")
    for nb in ["forest_night", "meadow_night"]:
        write(os.path.join(out, f"night-{nb.replace('_night', '')}-after.mp3"), clip_of(os.path.join(after, f"amb_{nb}.ogg"), 30, SR, HEARD_AMB), SR, 160, "mp3")
    for k in ["home_day", "home_dusk", "home_night"]:   # Home had no bed before: only the menu music played
        write(os.path.join(out, f"home-{k[5:]}-after.mp3"), clip_of(os.path.join(after, f"amb_{k}.ogg"), 30, SR, HEARD_AMB), SR, 160, "mp3")
    for k in ["pt_fire", "pt_water"]:
        write(os.path.join(out, f"positional-{k[3:]}-after.mp3"), clip_of(os.path.join(after, f"amb_{k}.ogg"), 20, SR, HEARD_AMB), SR, 160, "mp3")
    for m in ["menu", "map", "battle", "boss", "titan", "act2", "victory"]:
        sec = 8 if m == "victory" else 40
        for tag, d in [("before", before), ("after", after)]:
            write(os.path.join(out, f"music-{m}-{tag}.mp3"), clip_of(os.path.join(d, f"music_{m}.ogg"), sec, SR, HEARD_MUSIC), SR, 192, "mp3")
    # the seam itself: the last 4 s into the first 4 s of each loop, before and after (a click or a jump shows here)
    for m in ["menu", "map", "battle", "boss", "titan", "act2"]:
        for tag, d in [("before", before), ("after", after)]:
            x, s = load(os.path.join(d, f"music_{m}.ogg")); x = resample(x, s, SR)
            if x.shape[1] == 1: x = x.repeat(2, 1)
            y = np.concatenate([x[-4 * SR:], x[:4 * SR]]) * HEARD_MUSIC
            write(os.path.join(out, f"seam-music-{m}-{tag}.mp3"), y, SR, 192, "mp3")
    # a mix as heard in a battle: music + bed, then the duck the code applies under a burst of hits and an ultimate
    for tag, d, bed in [("before", before, "forest"), ("after", after, "forest")]:
        mus = clip_of(os.path.join(d, "music_battle.ogg"), 30, SR, HEARD_MUSIC)
        amb = clip_of(os.path.join(d, f"amb_{bed}.ogg"), 30, SR, HEARD_AMB)
        if tag == "after":
            t = np.arange(mus.shape[0]) / SR
            duck = np.ones_like(t)
            for a, b, db in [(8, 12, -3.0), (16, 19, -8.0)]:    # combat activity, then an ultimate (Sound.Scene.cs DuckFor)
                k = (t >= a) & (t < b); duck[k] = 10 ** (db / 20)
            duck = np.convolve(duck, np.ones(int(0.25 * SR)) / int(0.25 * SR), mode="same")
            mus *= duck[:, None]; amb *= (1 - (1 - duck) * 0.5)[:, None]
        write(os.path.join(out, f"mix-battle-forest-{tag}.mp3"), mus + amb, SR, 192, "mp3")


if __name__ == "__main__":
    a = args()
    if a[0] == "audit": audit(a[1], a[2])
    elif a[0] == "build": build(a[1], a[2])
    elif a[0] == "table": table(a[1], a[2])
    elif a[0] == "clips": clips(a[1], a[2], a[3])
    elif a[0] == "act2": act2_only(a[1])
