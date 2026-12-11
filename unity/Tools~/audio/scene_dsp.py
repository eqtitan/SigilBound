"""Shared DSP for the scene audio pass (scene_audio.py): decode/encode through Blender's audaspace (aud), BS.1770-4
loudness, 4x true peak, loop-seam and click detectors, a harshness measure, circular (loop-safe) FFT filtering, a
true-peak limiter and an equal-power loop maker. numpy only, so it runs inside Blender's own Python on the studio laptop
(ffmpeg and a system Python are not installed there, L234). Everything treats a loop as circular: filtering and limiting
wrap around the end, so a seamless loop stays seamless.
"""
import math, os, hashlib
import numpy as np
import aud

FS_MEAS = 48000.0
# BS.1770-4 K-weighting at 48 kHz (table 1 / table 2), applied as their exact frequency response.
B1 = [1.53512485958697, -2.69169618940638, 1.19839281085285]
A1 = [1.0, -1.69065929318241, 0.73248077421585]
B2 = [1.0, -2.0, 1.0]
A2 = [1.0, -1.99004745483398, 0.99007225036621]


# ------------------------------------------------------------------ io
def load(path):
    """-> (float64 array [n, ch], sample rate)."""
    s = aud.Sound(path)
    rate, ch = s.specs
    x = np.asarray(s.data(), dtype=np.float64)
    if x.ndim == 1: x = x[:, None]
    return x, int(rate)


def resample(x, sr, to):
    if int(sr) == int(to): return x
    s = aud.Sound.buffer(np.ascontiguousarray(x, dtype=np.float32), float(sr))
    y = np.asarray(s.resample(float(to), True).data(), dtype=np.float64)
    return y if y.ndim == 2 else y[:, None]


def write(path, x, sr, kbps, codec="vorbis"):
    """Ogg Vorbis (kbps nominal) or MP3. Mono stays mono."""
    x = np.ascontiguousarray(np.clip(x, -1, 1), dtype=np.float32)
    ch = aud.CHANNELS_MONO if x.shape[1] == 1 else aud.CHANNELS_STEREO
    s = aud.Sound.buffer(x, float(sr))
    if os.path.exists(path): os.remove(path)
    if codec == "vorbis":
        s.write(path, int(sr), ch, aud.FORMAT_FLOAT32, aud.CONTAINER_OGG, aud.CODEC_VORBIS, int(kbps * 1000))
    else:
        s.write(path, int(sr), ch, aud.FORMAT_S16, aud.CONTAINER_MP3, aud.CODEC_MP3, int(kbps * 1000))


def sha256(path):
    with open(path, "rb") as fh: return hashlib.sha256(fh.read()).hexdigest()


# ------------------------------------------------------------------ measurement
def _resp(b, a, n, fs):
    w = 2 * np.pi * np.fft.rfftfreq(n, 1.0 / fs) / fs
    z = np.exp(-1j * w)
    return (b[0] + b[1] * z + b[2] * z * z) / (a[0] + a[1] * z + a[2] * z * z)


def _lufs(p): return -0.691 + 10 * math.log10(p) if p > 0 else -120.0


def loudness(x, sr):
    """-> dict: integrated LUFS (gated), loudest 400 ms, true peak dBTP (4x), sample peak dBFS."""
    y48 = resample(x, sr, FS_MEAS)
    n = y48.shape[0]
    pad = 1 << int(math.ceil(math.log2(n + 4096)))
    H = _resp(B1, A1, pad, FS_MEAS) * _resp(B2, A2, pad, FS_MEAS)
    k = np.zeros_like(y48)
    for c in range(y48.shape[1]):
        k[:, c] = np.fft.irfft(np.fft.rfft(y48[:, c], pad) * H, pad)[:n]
    blk, hop = int(0.4 * FS_MEAS), int(0.1 * FS_MEAS)
    e = k ** 2
    if n >= blk:
        cs = np.vstack([np.zeros((1, e.shape[1])), np.cumsum(e, axis=0)])
        st = np.arange(0, n - blk + 1, hop)
        zb = ((cs[st + blk] - cs[st]) / blk).sum(axis=1)
        lj = np.array([_lufs(v) for v in zb])
        g1 = zb[lj > -70]
        il = -120.0
        if len(g1):
            rel = _lufs(g1.mean()) - 10
            g2 = zb[(lj > -70) & (lj > rel)]
            if len(g2): il = _lufs(g2.mean())
        loud = float(lj.max())
    else:
        il = float("nan"); loud = _lufs(float(e.mean(axis=0).sum()))
    return {"lufs": il, "loud400": loud, "tp": true_peak(x), "sp": 20 * math.log10(max(1e-9, float(np.abs(x).max())))}


def oversample(x, f=4):
    """Circular band-limited oversampling by spectral zero padding."""
    n = x.shape[0]
    out = np.empty((n * f, x.shape[1]))
    for c in range(x.shape[1]):
        out[:, c] = np.fft.irfft(np.fft.rfft(x[:, c]), n * f) * f
    return out


def true_peak(x):
    return 20 * math.log10(max(1e-9, float(np.abs(oversample(x)).max())))


def psd(x, sr, nfft=8192):
    m = x.mean(axis=1)
    if len(m) < nfft: m = np.pad(m, (0, nfft - len(m)))
    w = np.hanning(nfft); hop = nfft // 2
    acc = np.zeros(nfft // 2 + 1); k = 0
    for i in range(0, len(m) - nfft + 1, hop):
        acc += np.abs(np.fft.rfft(m[i:i + nfft] * w)) ** 2; k += 1
    return np.fft.rfftfreq(nfft, 1.0 / sr), acc / max(1, k)


def band(f, p, lo, hi): return float(p[(f >= lo) & (f < hi)].sum()) + 1e-20


def harshness(x, sr):
    """Presence (2.5-6 kHz) and fizz (6-12 kHz) energy relative to the body (150 Hz-2 kHz), dB. Pink noise reads -4.7 / -4.7;
    a mixed orchestral/game track typically -10 .. -16. Higher = brighter / harsher."""
    f, p = psd(x, sr)
    body = band(f, p, 150, 2000)
    return 10 * math.log10(band(f, p, 2500, 6000) / body), 10 * math.log10(band(f, p, 6000, min(12000, sr / 2)) / body)


def clipped_runs(x, thr=0.995):
    """Runs of 3+ consecutive samples at full scale (flat-topped, hard clipped)."""
    n = 0
    for c in range(x.shape[1]):
        a = np.abs(x[:, c]) >= thr
        if not a.any(): continue
        d = np.diff(np.concatenate([[0], a.astype(np.int8), [0]]))
        starts, ends = np.where(d == 1)[0], np.where(d == -1)[0]
        n += int(((ends - starts) >= 3).sum())
    return n


def _hp(x, sr, fc):
    n = x.shape[0]; F = np.fft.rfftfreq(n, 1.0 / sr)
    g = 1.0 / np.sqrt(1 + (fc / np.maximum(F, 1e-3)) ** 8)
    return np.stack([np.fft.irfft(np.fft.rfft(x[:, c]) * g, n) for c in range(x.shape[1])], axis=1)


def click_events(x, sr, loop=True):
    """Isolated broadband spikes: samples of the >5 kHz residual 12x above the local (20 ms) RMS and above -50 dBFS.
    Searched circularly for loops so a seam click shows. Returns the sample index of each event (spikes closer than
    5 ms are one event)."""
    e = sr // 10
    xx = np.concatenate([x[-e:], x, x[:e]]) if loop else x
    a = np.abs(_hp(xx, sr, 5000)).max(axis=1)
    w = max(8, int(0.02 * sr))
    cs = np.concatenate([[0], np.cumsum(a ** 2)])
    idx = np.arange(len(a)); lo = np.clip(idx - w, 0, len(a)); hi = np.clip(idx + w, 0, len(a))
    rms = np.sqrt((cs[hi] - cs[lo]) / np.maximum(1, hi - lo))
    hit = (a > 12 * rms) & (a > 10 ** (-50 / 20))
    if loop: hit = hit[e:-e]
    pos = np.where(hit)[0]
    if len(pos) == 0: return pos
    return pos[np.concatenate([[True], np.diff(pos) > int(0.005 * sr)])]


def clicks(x, sr, loop=True): return int(len(click_events(x, sr, loop)))


def declick(x, sr, loop=True, fc=3500.0, half_ms=2.5):
    """Softens each detected spike: a Hann-windowed blend (+-2.5 ms) into a low-passed copy of the signal there. Leaves the
    rest untouched; on music it takes the tick off mechanical note starts without dulling the track."""
    ev = click_events(x, sr, loop)
    if len(ev) == 0: return x, 0
    soft = fft_eq(x, sr, lambda F: lowpass(F, fc, 4))
    h = int(half_ms * 1e-3 * sr); win = np.hanning(2 * h + 1)
    m = np.zeros(x.shape[0])
    for p in ev:
        idx = (np.arange(-h, h + 1) + p) % x.shape[0]
        m[idx] = np.maximum(m[idx], win)
    return x * (1 - m)[:, None] + soft * m[:, None], len(ev)


def wrap_fade(x, sr, ms=6.0):
    """Length-kept seam fix for music: a short fade out into the wrap and in after it (a click-free 12 ms dip on the bar
    line), used only where the end does not meet the start."""
    k = int(ms * 1e-3 * sr); y = x.copy()
    t = np.sin(np.linspace(0, np.pi / 2, k)) ** 2
    y[:k] *= t[:, None]; y[-k:] *= t[::-1][:, None]
    return y


def seam(x, sr):
    """How the loop's end meets its start. -> dict:
       jump: |x[0] - x[-1]| over the RMS of one-sample differences (a step a sample apart; < 4 reads as continuous);
       level_db: RMS of the last 100 ms vs the first 100 ms (a level jump at the wrap);
       spec: spectral distance across the wrap (last vs first 200 ms) over the median distance between neighbouring
             200 ms windows inside the file (1 = as smooth as anywhere else; > 2.5 = an audible change of texture)."""
    d = np.diff(x, axis=0)
    rd = np.sqrt((d ** 2).mean(axis=0)) + 1e-12
    jump = float((np.abs(x[0] - x[-1]) / rd).max())
    w = int(0.1 * sr)
    r = lambda s: 10 * math.log10(float((s ** 2).mean()) + 1e-12)
    level = abs(r(x[-w:]) - r(x[:w]))
    W = int(0.2 * sr)
    def spec(seg):
        m = seg.mean(axis=1) * np.hanning(len(seg))
        P = np.abs(np.fft.rfft(m)) ** 2
        # 24 log bands 100 Hz .. Nyquist
        F = np.fft.rfftfreq(len(seg), 1.0 / sr); edges = np.geomspace(100, sr / 2 * 0.98, 25)
        return np.array([10 * math.log10(P[(F >= edges[i]) & (F < edges[i + 1])].sum() + 1e-12) for i in range(24)])
    across = float(np.abs(spec(x[-W:]) - spec(x[:W])).mean())
    inner = []
    for i in range(W, x.shape[0] - 2 * W, max(W, x.shape[0] // 40)):
        inner.append(float(np.abs(spec(x[i - W:i]) - spec(x[i:i + W])).mean()))
    med = float(np.median(inner)) if inner else 1.0
    return {"jump": jump, "level_db": level, "spec": across / max(1e-6, med)}


def analyse(path, loop=True):
    x, sr = load(path)
    out = loudness(x, sr)
    out.update(sr=sr, ch=x.shape[1], dur=x.shape[0] / sr)
    out["pres"], out["fizz"] = harshness(x, sr)
    out["clip"] = clipped_runs(x)
    out["clicks"] = clicks(x, sr, loop)
    if loop: out.update({"seam_" + k: v for k, v in seam(x, sr).items()})
    return out


# ------------------------------------------------------------------ processing (all circular)
def fft_eq(x, sr, gain_db_fn):
    """Zero-phase EQ by a whole-file FFT: circular, so a loop stays a loop. gain_db_fn(freq array) -> dB."""
    n = x.shape[0]; F = np.fft.rfftfreq(n, 1.0 / sr); g = 10 ** (gain_db_fn(F) / 20)
    return np.stack([np.fft.irfft(np.fft.rfft(x[:, c]) * g, n) for c in range(x.shape[1])], axis=1)


def shelf(F, fc, db, slope=1.0):
    """Smooth high shelf: 0 dB well below fc, db well above (logistic in octaves)."""
    o = np.log2(np.maximum(F, 1.0) / fc)
    return db / (1 + np.exp(-o * 3.0 * slope))


def bell(F, fc, db, oct_w=1.0):
    o = np.log2(np.maximum(F, 1.0) / fc)
    return db * np.exp(-0.5 * (o / (oct_w / 2.355)) ** 2)


def lowpass(F, fc, order=4): return -10 * np.log10(1 + (F / fc) ** (2 * order))
def highpass(F, fc, order=2): return -10 * np.log10(1 + (fc / np.maximum(F, 1e-3)) ** (2 * order))


def _roll_min(g, w):
    """Circular running minimum over a centred window of w samples (log-doubling)."""
    m = g.copy(); k = 1
    while k < w:
        m = np.minimum(m, np.roll(m, -k)); k *= 2
    return np.roll(m, k // 2)


def _roll_mean(g, w):
    c = np.concatenate([[0], np.cumsum(np.concatenate([g[-w:], g, g[:w]]))])
    n = len(g); i = np.arange(n) + w
    return (c[i + w // 2 + 1] - c[i - w // 2]) / (2 * (w // 2) + 1)


def limit(x, sr, ceil_db, look_ms=3.0):
    """Circular look-ahead true-peak limiter: gain never above what keeps the 4x-oversampled peak under the ceiling."""
    c = 10 ** (ceil_db / 20)
    up = np.abs(oversample(x)).max(axis=1).reshape(-1, 4).max(axis=1)
    g = np.minimum(1.0, c / np.maximum(up, 1e-9))
    if g.min() >= 1.0: return x
    w = max(4, int(look_ms * 1e-3 * sr))
    g = _roll_min(g, 2 * w + 1)
    g = np.minimum(g, _roll_mean(g, w))
    g = _roll_mean(g, w)
    g = np.minimum(g, _roll_min(np.minimum(1.0, c / np.maximum(up, 1e-9)), 3))
    return x * g[:, None]


def normalise(x, sr, target, ceil_db, key="lufs"):
    """Gain to the target (integrated LUFS, or the loudest 400 ms with key='loud400'), true peak under the ceiling."""
    y = x
    for _ in range(6):
        m = loudness(y, sr)
        y = y * 10 ** ((target - m[key]) / 20)
        y = limit(y, sr, ceil_db)
        m = loudness(y, sr)
        if abs(m[key] - target) < 0.15 and m["tp"] <= ceil_db + 0.05: break
    return y


def make_loop(x, sr, xf_s):
    """Equal-power crossfade of the tail into the head: the result is xf_s shorter and wraps without a seam."""
    xf = int(xf_s * sr)
    t = np.linspace(0, 1, xf, endpoint=False)[:, None]
    y = x[:-xf].copy()
    y[:xf] = x[:xf] * np.sin(t * np.pi / 2) + x[-xf:] * np.cos(t * np.pi / 2)
    return y


def reshuffle(x, sr, out_s, seed, seg=(2.5, 5.0), xf_s=0.6):
    """A new arrangement of a texture bed: random 2.5-5 s grains of the source joined with equal-power crossfades, never
    two neighbouring grains from the same place, then closed into a loop. Breaks a short loop's audible period."""
    rng = np.random.default_rng(seed)
    n_out = int(out_s * sr) + int(xf_s * sr); xf = int(xf_s * sr)
    out = np.zeros((n_out + 2 * xf, x.shape[1])); pos = 0; last = -10 * sr
    t = np.linspace(0, 1, xf, endpoint=False)[:, None]
    fin, fout = np.sin(t * np.pi / 2), np.cos(t * np.pi / 2)
    while pos < n_out:
        L = int(rng.uniform(*seg) * sr)
        for _ in range(20):
            s = int(rng.uniform(0, x.shape[0] - L - xf - 1))
            if abs(s - last) > 4 * sr: break
        g = x[s:s + L + xf].copy()
        g[:xf] *= fin; g[-xf:] *= fout
        if pos == 0: g[:xf] = x[s:s + xf]
        end = min(len(out), pos + len(g)); out[pos:end] += g[:end - pos]
        pos += L; last = s
    return make_loop(out[:n_out], sr, xf_s)


def fit_len(x, n):
    """Tile or cut a loop to n samples (a loop source tiles seamlessly)."""
    if x.shape[0] >= n: return x[:n]
    reps = int(math.ceil(n / x.shape[0]))
    return np.concatenate([x] * reps)[:n]
