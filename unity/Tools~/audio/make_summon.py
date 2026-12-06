"""Summon reveal fanfares by rarity (audio plan item 1, 2026-12-05): sfx_reveal_<rarity>.ogg.

  python make_summon.py [out_dir] [rarity ...]     (default Assets/Resources/Audio, all five)
  python make_summon.py table [audio_dir] [csv]    the measurement table Tests~/SummonAudioTests.cs checks

Synthesized from scratch in numpy/scipy (sines, saws, filtered noise, a generated stereo reverb; no samples, no
third-party material), so the files belong to the project. All five are in D major, the menu theme's D (D dorian),
so a reveal sits on the Home music instead of fighting it.

The summon screen shows its result on the frame of the tap (no visual build-up yet), so every reveal lands on its
first beat: the hit is at most 0.08 s in. Size grows with rarity: length, width, low end, how many layers.
  common     0.9 s  a soft bloom and a two-note harp lift (not the confirm blip any more)
  rare       1.5 s  an air lift and a bright chime chord with a sparkle tail
  epic       2.4 s  a low bloom, a warm brass-pad Dmaj9 and a bell arpeggio
  legendary  3.6 s  timpani and sub, a three-note brass fanfare onto a full D major, choir "ah", bells, a long hall
  mythical   4.8 s  an ember hush on D minor that lifts to D major: two timpani, brass, choir, bells, embers in the tail

Rules kept (AUDIO_STANDARD): the 2-5 kHz "clang band" stays under -9 dB of each file (bell partials there are cut;
the sparkle lives above 5.5 kHz); the loudest 400 ms rises with rarity inside the stings row (-11 +-2 LUFS as
played, Common a little under it as the smallest reveal); true peak under -1.6 dBTP before the encode and under
-1.0 dBTP decoded. Every file is decoded after writing and re-levelled until it measures in its row (L267).
"""
import os, sys
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt, fftconvolve

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from sfx_measure import loudest, true_peak, harshness   # noqa: E402

SR = 44100
OUT = os.path.join(HERE, "..", "..", "Assets", "Resources", "Audio")
# rarity -> (seconds, target loudest-400 ms LUFS as played)
SPEC = {"common": (0.9, -13.2), "rare": (1.5, -11.8), "epic": (2.4, -10.6), "legendary": (3.6, -10.1), "mythical": (4.8, -9.5)}
CEIL = -1.6


def midi(m): return 440.0 * 2 ** ((m - 69) / 12)
def tt(sec): return np.arange(int(sec * SR)) / SR
def z(sec): return np.zeros((int(sec * SR), 2))


def sos(kind, f, order=2):
    if kind == "band": return butter(order, [f[0] / (SR / 2), f[1] / (SR / 2)], btype="band", output="sos")
    return butter(order, f / (SR / 2), btype=kind, output="sos")


def filt(x, kind, f, order=2): return sosfilt(sos(kind, f, order), x, axis=0)


def env(n, a, d, s, r, hold=None):
    """ADSR in seconds; hold = time at which the release starts (default: n - r)."""
    t = np.arange(n) / SR; total = n / SR
    h = total - r if hold is None else hold
    e = np.where(t < a, t / max(a, 1e-4), np.where(t < a + d, 1 - (1 - s) * (t - a) / max(d, 1e-4), s))
    rel = np.clip(1 - (t - h) / max(r, 1e-4), 0, 1)
    return e * np.where(t > h, rel, 1)


def expd(n, tau): return np.exp(-np.arange(n) / (tau * SR))


def clang_w(f):
    """Partial gain that keeps metal ring out of 2-5 kHz: full below 1.8 kHz, -14 dB inside the band, sparkle back above."""
    if f < 1800: return 1.0
    if f < 5200: return 0.32
    return 0.55


def place(buf, x, t0, pan=0.0, gain=1.0):
    """Add mono or stereo x into stereo buf at t0 s with an equal-power pan (-1 left .. 1 right)."""
    i = int(t0 * SR)
    if x.ndim == 1:
        a = (pan + 1) * np.pi / 4
        x = np.stack([x * np.cos(a), x * np.sin(a)], 1) * np.sqrt(2)
    n = min(len(x), len(buf) - i)
    if n <= 0: return
    # every voice ends on a 20 ms fade: a decaying note cut at its length (or at the buffer's end) is a click
    seg = x[:n].copy(); f = min(n, int(0.02 * SR))
    seg[n - f:] *= np.linspace(1, 0, f)[:, None]
    buf[i:i + n] += gain * seg


# ------------------------------------------------------------------ voices
def bell(m, sec, bright=1.0, tau=0.9):
    """Soft glass bell: near-harmonic partials, each decaying faster the higher it is; clang band cut."""
    n = int(sec * SR); t = np.arange(n) / SR; f0 = midi(m); y = np.zeros(n)
    for k, (ratio, amp) in enumerate(((1, 1.0), (2.0, 0.45), (3.0, 0.18), (4.2, 0.10 * bright), (5.4, 0.06 * bright), (6.8, 0.04 * bright))):
        f = f0 * ratio
        if f > 15000: continue
        y += amp * clang_w(f) * np.sin(2 * np.pi * f * t + k) * expd(n, tau / (1 + 0.8 * k))
    return y * np.minimum(1, t / 0.002)


def harp(m, sec, tau=0.5):
    n = int(sec * SR); t = np.arange(n) / SR; f0 = midi(m); y = np.zeros(n)
    for k in range(1, 9):
        f = f0 * k
        if f > 12000: break
        y += (1 / k ** 1.3) * clang_w(f) * np.sin(2 * np.pi * f * t) * expd(n, tau / (1 + 0.35 * k))
    return y * np.minimum(1, t / 0.003)


def saw(f, sec, vib=0.0, vib_hz=5.2, phase=0.0):
    t = tt(sec); fi = f * (1 + vib * np.sin(2 * np.pi * vib_hz * t + phase))
    ph = np.cumsum(fi) / SR + phase
    return 2 * (ph % 1) - 1


def brass(m, sec, bright=2200, attack=0.05, vib=0.004):
    """Detuned saws through a filter that opens with the swell (a dark and a bright copy crossfaded by the envelope)."""
    n = int(sec * SR); f = midi(m)
    x = saw(f, sec, vib) + 0.7 * saw(f * 1.004, sec, vib, phase=0.3) + 0.5 * saw(f * 0.997, sec, vib, phase=0.6)
    e = env(n, attack, 0.25, 0.7, min(0.5, sec * 0.35))
    dark, lit = filt(x, "low", 500), filt(filt(x, "low", bright), "low", bright)
    k = np.clip(e * 1.2, 0, 1)
    return (dark * (1 - k) + lit * k) * e * 0.35


def choir(chord, sec, attack=0.35, vowel=(700, 1150, 2500)):
    """Formant 'ah': saw stacks with slow vibrato through three formant bands (F3 kept low, out of the clang band)."""
    n = int(sec * SR); y = np.zeros(n)
    for i, m in enumerate(chord):
        for d in (-0.003, 0.0, 0.003):
            y += saw(midi(m) * (1 + d), sec, 0.005, 4.8 + 0.3 * i, phase=i * 0.7 + d * 100)
    f1, f2, f3 = vowel
    out = filt(y, "band", (f1 * 0.8, f1 * 1.25)) + 0.6 * filt(y, "band", (f2 * 0.85, f2 * 1.18)) + 0.12 * filt(y, "band", (f3 * 0.9, f3 * 1.1))
    out += 0.25 * filt(y, "low", 400)
    return out * env(n, attack, 0.3, 0.85, min(1.0, sec * 0.4)) / (3 * len(chord))


def boom(sec=1.6, f0=52, punch=2.2):
    """Sub drop with harmonics (a phone speaker cannot play 50 Hz; the 2nd-4th harmonics carry it there)."""
    n = int(sec * SR); t = np.arange(n) / SR
    f = f0 * (1 + punch * expd(n, 0.03)); ph = 2 * np.pi * np.cumsum(f) / SR
    y = np.sin(ph) * expd(n, 0.35)
    y = np.tanh(2.2 * y) * 0.8   # saturation: harmonics for small speakers
    click = filt(np.random.default_rng(3).standard_normal(n), "low", 1200) * expd(n, 0.008) * 0.35
    return (y + click) * np.minimum(1, t / 0.001)


def timpani(m=38, sec=1.8):
    n = int(sec * SR); t = np.arange(n) / SR; f0 = midi(m)
    f = f0 * (1 + 0.25 * expd(n, 0.05)); ph = 2 * np.pi * np.cumsum(f) / SR
    y = np.sin(ph) * expd(n, 0.6) + 0.5 * np.sin(1.5 * ph) * expd(n, 0.35) + 0.3 * np.sin(1.99 * ph) * expd(n, 0.25)
    y += 0.4 * filt(np.random.default_rng(5).standard_normal(n), "band", (80, 700)) * expd(n, 0.04)
    return np.tanh(1.5 * y) * np.minimum(1, t / 0.002)


def air(sec, lo, hi, rise=True, seed=1):
    """Filtered noise swell (rise) or burst (fall), band lo..hi."""
    n = int(sec * SR); x = np.random.default_rng(seed).standard_normal(n)
    x = filt(x, "band", (lo, hi))
    e = (np.arange(n) / n) ** 2.2 if rise else expd(n, sec / 4)
    return x * e


def sweep_air(sec, f_from, f_to, seed=2, q=1.6):
    """A noise whoosh whose band centre glides f_from -> f_to (block-wise bandpass, overlapped)."""
    n = int(sec * SR); x = np.random.default_rng(seed).standard_normal(n + 2048); y = np.zeros(n + 2048)
    blk = 512; w = np.hanning(2 * blk)
    for s in range(0, n, blk):
        fc = f_from * (f_to / f_from) ** (s / n)
        lo, hi = fc / q, min(fc * q, SR / 2 - 100)
        seg = filt(x[s:s + 2 * blk], "band", (lo, hi))
        y[s:s + len(seg)] += seg * w[:len(seg)]
    y = y[:n]
    return y * np.sin(np.pi * np.arange(n) / n) ** 1.5


def sparkle(sec, count, seed, lo=5600, hi=9500, tau=0.18):
    """Tiny high sine grains scattered in time and stereo (the shimmer phones do reproduce)."""
    r = np.random.default_rng(seed); out = z(sec)
    for _ in range(count):
        t0 = r.uniform(0, sec * 0.7) ** 1.4 / (sec * 0.7) ** 0.4
        g = r.uniform(0.3, 1.0) * (1 - t0 / sec)
        d = min(0.5, sec - t0)
        if d < 0.05: continue
        n = int(d * SR); t = np.arange(n) / SR
        grain = np.sin(2 * np.pi * r.uniform(lo, hi) * t) * expd(n, tau * r.uniform(0.5, 1.2)) * np.minimum(1, t / 0.004)
        place(out, grain * g, t0, r.uniform(-0.9, 0.9))
    return out


def embers(sec, rate, seed):
    """Crackle: sparse filtered clicks (a fire's pops), for the Mythical's flame."""
    r = np.random.default_rng(seed); out = z(sec)
    for _ in range(int(rate * sec)):
        t0 = r.uniform(0, sec - 0.05); n = int(0.03 * SR)
        c = filt(r.standard_normal(n), "band", (900, 1700)) * expd(n, 0.004)
        place(out, c * r.uniform(0.2, 1.0), t0, r.uniform(-0.8, 0.8))
    return out


def reverb(x, rt60, wet, seed=7, damp=5000, pre=0.018):
    """Stereo hall: decorrelated exponentially decaying noise IRs, damped, with a pre-delay."""
    r = np.random.default_rng(seed); n = int(rt60 * SR)
    t = np.arange(n) / SR; decay = np.exp(-6.9 * t / rt60)
    irs = []
    for ch in range(2):
        ir = r.standard_normal(n) * decay
        ir = filt(ir, "low", damp); ir = filt(ir, "high", 150)
        ir = np.concatenate([np.zeros(int(pre * SR)), ir]); irs.append(ir / np.sqrt(np.sum(ir ** 2)))
    wetx = np.stack([fftconvolve(x[:, 0], irs[0])[:len(x)], fftconvolve(x[:, 1], irs[1])[:len(x)]], 1)
    return x * (1 - wet * 0.5) + wetx * wet


# ------------------------------------------------------------------ the five reveals
def common():
    sec = SPEC["common"][0]; b = z(sec)
    place(b, air(0.09, 350, 1400, rise=False, seed=11) * 0.35, 0.0)
    place(b, harp(69, 0.8, 0.35) * 0.55, 0.0, -0.2)    # A4
    place(b, harp(74, 0.8, 0.40) * 0.6, 0.07, 0.2)     # D5
    place(b, bell(86, 0.6, 0.6, 0.25) * 0.08, 0.07, 0.3)   # a hint of air
    return reverb(b, 0.7, 0.35)


def rare():
    sec = SPEC["rare"][0]; b = z(sec)
    place(b, sweep_air(0.14, 700, 2400, seed=21) * 0.5, 0.0)
    for i, (m, p) in enumerate(((74, -0.4), (78, 0.0), (81, 0.4))):   # D5 F#5 A5
        place(b, bell(m, 1.3, 0.8, 0.7) * 0.32, 0.06 + 0.015 * i, p)
        place(b, harp(m - 12, 1.0, 0.45) * 0.25, 0.06 + 0.015 * i, p * 0.6)
    place(b, bell(86, 1.2, 0.5, 0.6) * 0.12, 0.10, 0.0)   # D6
    place(b, sparkle(1.3, 14, 22, tau=0.15) * 0.05, 0.08)
    return reverb(b, 1.2, 0.4)


def epic():
    sec = SPEC["epic"][0]; b = z(sec)
    place(b, sweep_air(0.10, 500, 1600, seed=31) * 0.35, 0.0)
    place(b, boom(1.2, 55, 1.8) * 0.22, 0.05)
    for m, p in ((50, 0), (57, -0.3), (62, 0.3), (66, -0.5), (69, 0.5), (76, 0.0)):   # Dmaj9: D3 A3 D4 F#4 A4 E5
        place(b, brass(m, 2.1, 3000, 0.04) * 0.42, 0.05, p)
    for i, m in enumerate((74, 78, 81, 86)):   # bell arpeggio up
        place(b, bell(m, 1.6, 0.8, 0.8) * 0.36, 0.08 + 0.06 * i, -0.5 + 0.33 * i)
    place(b, sparkle(2.0, 22, 32, tau=0.2) * 0.05, 0.2)
    return reverb(b, 1.8, 0.42)


def legendary():
    sec = SPEC["legendary"][0]; b = z(sec)
    place(b, air(0.08, 5500, 11000, rise=False, seed=41) * 0.25, 0.0)
    place(b, boom(1.8, 48, 2.4) * 0.26, 0.0)
    place(b, timpani(38, 2.0) * 0.4, 0.0)
    # fanfare: A3 - D4 pickups on the hit, then the full chord
    place(b, brass(57, 0.20, 2400, 0.012) * 0.55, 0.02, -0.15)
    place(b, brass(62, 0.22, 2400, 0.012) * 0.55, 0.16, 0.15)
    for m, p in ((38, 0), (50, 0), (57, -0.35), (62, 0.35), (66, -0.55), (69, 0.55)):
        place(b, brass(m, 2.8, 3600, 0.03) * 0.46, 0.32, p)
    place(b, timpani(38, 1.6) * 0.35, 0.32)
    place(b, choir([62, 66, 69, 74], 3.1, 0.25), 0.30)
    for i, m in enumerate((74, 81, 86, 90)):
        place(b, bell(m, 2.2, 0.9, 1.0) * 0.24, 0.34 + 0.07 * i, -0.6 + 0.4 * i)
    place(b, sparkle(3.0, 40, 42, tau=0.25) * 0.05, 0.32)
    return reverb(b, 2.6, 0.45)


def mythical():
    sec = SPEC["mythical"][0]; b = z(sec)
    # the hush: an ember breath on D minor, then the lift to D major
    place(b, embers(0.6, 40, 51) * 0.5, 0.0)
    place(b, sweep_air(0.42, 300, 1400, seed=52) * 0.4, 0.0)
    place(b, choir([50, 57, 62, 65], 0.6, 0.06) * 0.9, 0.0)   # D minor (F natural)
    place(b, boom(2.2, 44, 2.6) * 0.28, 0.0)
    place(b, timpani(38, 1.2) * 0.3, 0.0)
    place(b, timpani(38, 2.2) * 0.38, 0.38)
    place(b, boom(1.8, 50, 2.0) * 0.2, 0.38)
    place(b, air(0.1, 5500, 11000, rise=False, seed=53) * 0.25, 0.38)
    for m, p in ((38, 0), (50, 0), (57, -0.35), (62, 0.35), (66, -0.55), (69, 0.55), (74, 0.0)):
        place(b, brass(m, 3.6, 4000, 0.04) * 0.48, 0.38, p)
    place(b, choir([62, 66, 69, 74, 78], 4.1, 0.2), 0.38)   # D major (F sharp): the lift
    for i, m in enumerate((74, 78, 81, 86, 90, 93)):
        place(b, bell(m, 2.6, 1.0, 1.1) * 0.32, 0.42 + 0.06 * i, -0.75 + 0.3 * i)
    place(b, embers(4.0, 14, 54) * 0.35, 0.6)
    place(b, sparkle(4.0, 60, 55, tau=0.3) * 0.05, 0.4)
    return reverb(b, 3.2, 0.48)


MAKERS = {"common": common, "rare": rare, "epic": epic, "legendary": legendary, "mythical": mythical}


# ------------------------------------------------------------------ level, limit, encode, verify
def limit(x, ceiling_db, look=0.0015, rel=0.06):
    """True-peak-ish limiter: 4x oversampled peak detection, look-ahead gain with a smooth release."""
    from scipy.signal import resample_poly
    c = 10 ** (ceiling_db / 20)
    up = np.abs(resample_poly(x, 4, 1, axis=0)).max(axis=1).reshape(-1, 4).max(axis=1)[:len(x)]
    need = np.minimum(1, c / np.maximum(up, 1e-9))
    L = int(look * SR)
    need = _runmin(need, L)
    g = np.empty_like(need); a = np.exp(-1 / (rel * SR)); cur = 1.0
    for i, v in enumerate(need):
        cur = v if v < cur else a * cur + (1 - a) * v
        g[i] = cur
    return x * g[:, None]


def _runmin(v, L):
    from scipy.ndimage import minimum_filter1d
    return minimum_filter1d(v, size=2 * L + 1, mode="nearest")


def fades(x, fin=0.002, fout=0.05):
    n = len(x); a, b = int(fin * SR), int(fout * SR)
    x[:a] *= np.linspace(0, 1, a)[:, None]; x[n - b:] *= np.linspace(1, 0, b)[:, None]
    return x


def build(name):
    sec, target = SPEC[name]
    x = MAKERS[name]()
    x = filt(x, "high", 30)
    # A phone cannot play under ~400 Hz: sub energy only spends the loudness row there. Keep a little for headphones
    # (the saturated booms carry their harmonics) and shelf the rest down 6 dB under 130 Hz.
    x = x - (1 - 10 ** (-6 / 20)) * filt(x, "low", 130, 2)
    x = fades(x - x.mean(axis=0))
    g = target - loudest(x, SR)
    y = limit(x * 10 ** (g / 20), CEIL)
    for _ in range(6):   # the limiter lowers the loudest window a little: re-measure and correct
        d = target - loudest(y, SR)
        if abs(d) < 0.15: break
        g += d; y = limit(x * 10 ** (g / 20), CEIL)
    return y


def write_checked(y, path, target):
    """Encode, decode, re-measure; correct loudness and peak on the shipped (decoded) file (L267)."""
    for _ in range(8):
        sf.write(path, y, SR, format="OGG", subtype="VORBIS", compression_level=0.15)
        d, _sr = sf.read(path, dtype="float64", always_2d=True)
        lz, tp = loudest(d, SR), true_peak(d, SR)
        if tp > -1.0: y = limit(y * 10 ** ((-1.3 - tp) / 20), CEIL - 0.3); continue
        if abs(lz - target) > 0.4: y = limit(y * 10 ** ((target - lz) / 20), CEIL); continue
        return d
    return d


def table(audio_dir, csv_path):
    """The committed measurement table SummonAudioTests reads (Tests~ cannot decode Ogg): size and SHA-256 per file,
    so a re-encoded sound without a fresh row fails; loudness as played, true peak, clang band, and the loudest 400 ms
    through the phone-speaker model (summon_clips.phone_speaker)."""
    import hashlib
    from summon_clips import phone_speaker
    rows = ["file,bytes,sha256,ch,dur_s,loud400,tp_dbtp,clang_db,phone_loud400,target"]
    for nm in MAKERS:
        p = os.path.join(audio_dir, f"sfx_reveal_{nm}.ogg"); b = open(p, "rb").read()
        d, sr = sf.read(p, dtype="float64", always_2d=True); ch = d.shape[1]
        x = np.repeat(d, 2, axis=1) if ch == 1 else d
        h, _r, _t = harshness(x, sr)
        rows.append(f"sfx_reveal_{nm}.ogg,{len(b)},{hashlib.sha256(b).hexdigest()},{ch},{len(d) / sr:.3f},{loudest(x, sr):.2f},"
                    f"{true_peak(x, sr):.2f},{h:.1f},{loudest(phone_speaker(x), sr):.2f},{SPEC[nm][1]:.1f}")
    with open(csv_path, "w", newline="\n") as fh: fh.write("\n".join(rows) + "\n")
    print("\n".join(rows))


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "table":
        return table(sys.argv[2] if len(sys.argv) > 2 else OUT, sys.argv[3] if len(sys.argv) > 3 else os.path.join(HERE, "summon-measurements.csv"))
    out = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1] in MAKERS else OUT
    names = [a for a in sys.argv[1:] if a in MAKERS] or list(MAKERS)
    os.makedirs(out, exist_ok=True)
    for nm in names:
        y = build(nm)
        p = os.path.join(out, f"sfx_reveal_{nm}.ogg")
        d = write_checked(y, p, SPEC[nm][1])
        h, ring, tonal = harshness(d, SR)
        print(f"{nm:10s} {len(d) / SR:4.2f}s loudest {loudest(d, SR):6.2f} LUFS  tp {true_peak(d, SR):5.2f} dBTP  "
              f"clang {h:6.1f} dB  ring {ring:5.0f} ms  {os.path.getsize(p) / 1024:5.1f} KB")


if __name__ == "__main__":
    main()
