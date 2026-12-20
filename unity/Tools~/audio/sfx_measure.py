"""Loudness, true peak and harshness of a sound file, by numbers (we cannot listen).

ITU-R BS.1770-4: K-weighting (the standard's two biquads, recomputed for any sample rate), 400 ms blocks with
75 % overlap, absolute (-70 LUFS) and relative (-10 LU) gates. True peak: 4x oversampled (polyphase FIR, as the
standard's annex 2), in dBTP. "Loudest" is the loudest 400 ms window (the whole file, padded, if shorter): the
standard's one-shot measure. Harshness, for the "pots and pans" report:
  harsh_db  energy in 2-5 kHz relative to the whole file (dB; around -9 dB is normal for a mixed impact)
  ring_ms   how long the 2-5 kHz band takes to fall 30 dB from its peak (a pan's ring; a thud is under ~120 ms)
  tonal_db  how far the strongest 2-5 kHz spectral line in the tail (after 60 ms) stands above that band's median
            (a sustained metallic resonance stands 25 dB or more above the band)

Needs numpy, scipy and soundfile (pip install numpy scipy soundfile; soundfile bundles libsndfile with Vorbis).
Validated: a 997 Hz sine of -20 dBFS peak measures -23.0 LUFS in one channel and -20.0 in two, true peak -20.0
dBTP, as BS.1770-4 specifies (run this file with no arguments).
"""
import sys
import numpy as np
import soundfile as sf
from scipy.signal import lfilter, resample_poly


def read(path, as_played=True):
    """Decode to (n, ch). as_played: a mono file is measured as Unity plays it, the same signal on both speakers
    (a centred mono clip is 3 LU louder than its one-channel measurement), so mono and stereo files compare."""
    x, sr = sf.read(path, dtype="float64", always_2d=True)
    if as_played and x.shape[1] == 1: x = np.repeat(x, 2, axis=1)
    return x, sr


def _kweight(x, sr):
    # BS.1770-4 pre-filter (high shelf) and RLB high-pass, bilinear designs valid at any rate.
    f0, G, Q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    K = np.tan(np.pi * f0 / sr); Vh = 10 ** (G / 20); Vb = Vh ** 0.4996667741545416
    a0 = 1 + K / Q + K * K
    b1 = [(Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0]
    a1 = [1, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0]
    f0, Q = 38.13547087602444, 0.5003270373238773
    K = np.tan(np.pi * f0 / sr)
    a2 = [1, 2 * (K * K - 1) / (1 + K / Q + K * K), (1 - K / Q + K * K) / (1 + K / Q + K * K)]
    b2 = [1, -2, 1]
    return lfilter(b2, a2, lfilter(b1, a1, x, axis=0), axis=0)


def _blocks(y, sr, win=0.4, hop=0.1):
    n, h = int(round(win * sr)), int(round(hop * sr))
    if len(y) < n: y = np.vstack([y, np.zeros((n - len(y), y.shape[1]))])
    starts = range(0, len(y) - n + 1, h)
    # channel weights: 1.0 for L/R/C (no surround here)
    return np.array([np.sum(np.mean(y[s:s + n] ** 2, axis=0)) for s in starts])


def lufs(z):
    return -0.691 + 10 * np.log10(np.maximum(z, 1e-12))


def integrated(x, sr):
    z = _blocks(_kweight(x, sr), sr)
    z = z[lufs(z) > -70]
    if len(z) == 0: return -70.0
    rel = lufs(np.mean(z)) - 10
    z = z[lufs(z) > rel]
    return float(lufs(np.mean(z))) if len(z) else -70.0


def loudest(x, sr):
    return float(lufs(_blocks(_kweight(x, sr), sr).max()))


def true_peak(x, sr):
    up = resample_poly(x, 4, 1, axis=0)
    return float(20 * np.log10(max(np.abs(up).max(), np.abs(x).max(), 1e-9)))


def band_env(x, sr, lo, hi, hop=0.005):
    """Short-time energy (dB) of one band, mono sum, 5 ms hop."""
    m = x.mean(axis=1)
    n = 1024; h = int(sr * hop)
    if len(m) < n: m = np.concatenate([m, np.zeros(n - len(m))])
    w = np.hanning(n); f = np.fft.rfftfreq(n, 1 / sr); sel = (f >= lo) & (f < hi)
    out = []
    for s in range(0, len(m) - n + 1, h):
        X = np.abs(np.fft.rfft(m[s:s + n] * w)) ** 2
        out.append(10 * np.log10(X[sel].sum() + 1e-15))
    return np.array(out)


def harshness(x, sr):
    m = x.mean(axis=1)
    X = np.abs(np.fft.rfft(m)) ** 2; f = np.fft.rfftfreq(len(m), 1 / sr)
    tot = X[f > 20].sum() + 1e-15
    harsh_db = 10 * np.log10(X[(f >= 2000) & (f < 5000)].sum() / tot + 1e-15)
    env = band_env(x, sr, 2000, 5000)
    pk = int(np.argmax(env)); after = np.where(env[pk:] < env[pk] - 30)[0]
    ring_ms = (after[0] if len(after) else len(env) - pk) * 5.0
    tail = m[int(0.06 * sr):]
    if len(tail) > 2048:
        T = np.abs(np.fft.rfft(tail * np.hanning(len(tail)))); ft = np.fft.rfftfreq(len(tail), 1 / sr)
        b = T[(ft >= 2000) & (ft < 5000)]
        tonal_db = 20 * np.log10(b.max() / (np.median(b) + 1e-12) + 1e-12)
    else:
        tonal_db = 0.0
    return float(harsh_db), float(ring_ms), float(tonal_db)


def measure(path):
    ch = sf.info(path).channels
    x, sr = read(path)
    m = _measure(x, sr); m["ch"] = ch
    return m


def _measure(x, sr):
    h, r, t = harshness(x, sr)
    return dict(sr=sr, ch=x.shape[1], sec=len(x) / sr, lufs=integrated(x, sr), loud=loudest(x, sr), tp=true_peak(x, sr),
                peak=float(20 * np.log10(max(np.abs(x).max(), 1e-9))), clip=int((np.abs(x) >= 0.999).sum()),
                harsh_db=h, ring_ms=r, tonal_db=t)


if __name__ == "__main__":
    sr = 48000; t = np.arange(sr * 3) / sr; s = 0.1 * np.sin(2 * np.pi * 997 * t)
    print("mono sine  ", round(integrated(s[:, None], sr), 2), "LUFS", round(true_peak(s[:, None], sr), 2), "dBTP")
    print("stereo sine", round(integrated(np.stack([s, s], 1), sr), 2), "LUFS")
    for p in sys.argv[1:]: print(p, measure(p))
