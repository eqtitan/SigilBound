# ITU-R BS.1770-4 integrated loudness + 4x-oversampled true peak, run inside Blender (aud + numpy).
# Audit tool for docs/sigilbound/standards/AUDIO_STANDARD.md (not game code). Used because ffmpeg is not installed on the
# studio laptop; with ffmpeg, `ffmpeg -i f.ogg -af ebur128=peak=true -f null -` gives the same figures.
# Method: decode with Blender's audaspace, resample to 48 kHz, K-weight with the BS.1770-4 48 kHz biquads (applied as
# their exact frequency response via FFT), 400 ms blocks at 75% overlap, -70 LUFS absolute and -10 LU relative gates.
# True peak: 4x oversampling by spectral zero padding. Files under 400 ms get the whole-file K-weighted loudness instead
# of an integrated value. Check: a 997 Hz full-scale mono sine (Vorbis) reads -2.9 LUFS (BS.1770 expects -3.0).
# usage: blender -b --python loudness.py -- out.csv file1.ogg file2.ogg ...
import sys, os, math
import numpy as np
import aud

args = sys.argv[sys.argv.index("--") + 1:]
out, files = args[0], args[1:]
FS = 48000.0
# K-weighting coefficients at 48 kHz (BS.1770-4 table 1 / table 2)
B1 = [1.53512485958697, -2.69169618940638, 1.19839281085285]
A1 = [1.0, -1.69065929318241, 0.73248077421585]
B2 = [1.0, -2.0, 1.0]
A2 = [1.0, -1.99004745483398, 0.99007225036621]

def resp(b, a, n):
    w = 2 * np.pi * np.fft.rfftfreq(n, 1.0 / FS) / FS
    z = np.exp(-1j * w)
    return (b[0] + b[1] * z + b[2] * z * z) / (a[0] + a[1] * z + a[2] * z * z)

def lufs(p):
    return -0.691 + 10 * math.log10(p) if p > 0 else float("-inf")

rows = []
for f in files:
    try:
        s = aud.Sound(f)
        rate, ch = s.specs
        x = np.asarray(s.resample(48000, True).data(), dtype=np.float64)
        if x.ndim == 1:
            x = x[:, None]
        n = x.shape[0]
        dur = n / FS
        pad = 1 << int(math.ceil(math.log2(n + 4096)))
        H = resp(B1, A1, pad) * resp(B2, A2, pad)
        y = np.zeros_like(x)
        tp = 0.0
        for c in range(x.shape[1]):
            X = np.fft.rfft(x[:, c], pad)
            y[:, c] = np.fft.irfft(X * H, pad)[:n]
            # true peak: 4x oversample by zero padding the spectrum
            up = np.fft.irfft(X, pad * 4)[: n * 4] * 4
            tp = max(tp, float(np.max(np.abs(up))), float(np.max(np.abs(x[:, c]))))
        sp = float(np.max(np.abs(x)))
        # gating blocks 400 ms, 75% overlap
        blk, hop = int(0.4 * FS), int(0.1 * FS)
        e = (y ** 2)
        if n >= blk:
            cs = np.vstack([np.zeros((1, e.shape[1])), np.cumsum(e, axis=0)])
            starts = np.arange(0, n - blk + 1, hop)
            z = (cs[starts + blk] - cs[starts]) / blk  # per channel mean square
            zb = z.sum(axis=1)  # stereo L+R weight 1.0
            lj = np.array([lufs(v) for v in zb])
            g1 = zb[lj > -70]
            if len(g1):
                rel = lufs(g1.mean()) - 10
                g2 = zb[(lj > -70) & (lj > rel)]
                il = lufs(g2.mean()) if len(g2) else float("-inf")
            else:
                il = float("-inf")
            mmax = float(np.max(lj))
        else:
            il = float("nan")
            mmax = lufs(float(e.mean(axis=0).sum()))  # whole-file loudness for sub-400 ms sounds
        rows.append((os.path.basename(f), rate, ch, round(dur, 3), round(il, 1) if not math.isnan(il) else "", round(mmax, 1),
                     round(20 * math.log10(sp), 1) if sp > 0 else -999, round(20 * math.log10(tp), 1) if tp > 0 else -999))
    except Exception as ex:
        rows.append((os.path.basename(f), "ERR", str(ex), "", "", "", "", ""))

with open(out, "w") as fh:
    fh.write("file,rate,ch,dur_s,integrated_lufs,loudest_400ms_or_whole_lufs,sample_peak_dbfs,true_peak_dbtp\n")
    for r in rows:
        fh.write(",".join(str(v) for v in r) + "\n")
print("wrote", len(rows))
