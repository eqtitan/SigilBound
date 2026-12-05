"""Before/after clips of the summon reveal for the owner's ear (audio plan item 1).

  python summon_clips.py <before_audio_dir> <after_audio_dir> <out_dir>

Each clip is the Home screen as heard: the menu theme at its mixer level (MusicVol 0.6 x 0.55), two seconds in,
the summon tap, then the reveal and its tail. Before: what DoSummon played (a low "cast" at rate 0.6 and volume 0.5,
plus the old cue by the best rarity: confirm / rare / epic / legendary; the Mythical awakening used legendary at
rate 0.85). After: the new sfx_reveal_<rarity> alone, with the music ducked as Sound.Reveal ducks it. Every clip is
written twice: full range, and through phone_speaker() (the phone-check model), so the owner hears both.
"""
import os, sys
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt, resample_poly

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from sfx_measure import loudest, true_peak, integrated   # noqa: E402

SR = 44100
SFX_VOL, MUSIC_GAIN = 0.8, 0.6 * 0.55
# Sound.Reveal: the music duck per rarity (dB) and how long it holds (s); kept equal to Core/RevealAudio.cs.
DUCK = {"common": 0.0, "rare": -3.0, "epic": -6.0, "legendary": -10.0, "mythical": -10.0}
HOLD = {"common": 0.0, "rare": 1.0, "epic": 1.8, "legendary": 2.8, "mythical": 3.8}
BEFORE = {"common": ("sfx_confirm", 1.0), "rare": ("sfx_summon_rare", 1.0), "epic": ("sfx_summon_epic", 1.0),
          "legendary": ("sfx_summon_legendary", 1.0), "mythical": ("sfx_summon_legendary", 0.85)}


def load(path):
    x, sr = sf.read(path, dtype="float64", always_2d=True)
    if x.shape[1] == 1: x = np.repeat(x, 2, axis=1)
    if sr != SR: x = resample_poly(x, SR, sr, axis=0)
    return x


def at_rate(x, rate):
    """Unity's pitch: play faster/slower (rate 0.6 = 1/0.6 longer, lower)."""
    if abs(rate - 1) < 1e-6: return x
    n = int(len(x) / rate); idx = np.arange(n) * rate
    return np.stack([np.interp(idx, np.arange(len(x)), x[:, c]) for c in range(2)], 1)


def add(buf, x, t0, g):
    i = int(t0 * SR); n = min(len(x), len(buf) - i)
    if n > 0: buf[i:i + n] += g * x[:n]


def duck_curve(n, t0, db, hold, attack=40.0, release=8.0):
    """The scene mixer's duck: attack 40 dB/s, release 8 dB/s (MIXER.md)."""
    t = np.arange(n) / SR; d = np.zeros(n)
    if db >= 0: return np.ones(n)
    a_end = t0 + (-db) / attack
    d = np.where(t < t0, 0, np.where(t < a_end, db * (t - t0) / (a_end - t0), db))
    r0 = t0 + hold
    d = np.where(t > r0, np.minimum(0, db + release * (t - r0)), d)
    d = np.where(t < t0, 0, d)
    return 10 ** (d / 20)


def phone_speaker(x):
    """A phone's speaker, roughly: mono, nothing under ~400 Hz (4th-order high-pass), a gentle 1-3 kHz presence,
    rolled off over 9 kHz, and the phone's own limiter."""
    m = x.mean(axis=1)
    m = sosfilt(butter(4, 400 / (SR / 2), "high", output="sos"), m)
    m = sosfilt(butter(2, 9000 / (SR / 2), "low", output="sos"), m)
    pres = sosfilt(butter(2, [1000 / (SR / 2), 3000 / (SR / 2)], "band", output="sos"), m)
    m = m + 0.25 * pres
    pk = np.abs(m).max()
    if pk > 0.89: m = np.tanh(m / 0.89) * 0.89
    return np.stack([m, m], 1)


def write_mp3(path, x):
    pk = np.abs(x).max()
    if pk > 0.98: x = x * 0.98 / pk
    sf.write(path, x.astype(np.float32), SR, format="MP3")


def clip(music, cue_layers, rarity, after, sec):
    n = int(sec * SR); buf = np.zeros((n, 2))
    mus = music[:n] if len(music) >= n else np.vstack([music, np.zeros((n - len(music), 2))])
    tap = 2.0
    g = duck_curve(n, tap, DUCK[rarity], HOLD[rarity]) if after else np.ones(n)
    buf += mus * MUSIC_GAIN * g[:, None]
    for x, vol in cue_layers: add(buf, x, tap, vol * SFX_VOL)
    return buf


def main():
    bdir, adir, out = sys.argv[1], sys.argv[2], sys.argv[3]
    os.makedirs(out, exist_ok=True)
    music = load(os.path.join(adir, "music_menu.ogg"))
    music = music[int(10 * SR):]   # a phrase into the loop, as Home usually is
    tap = load(os.path.join(adir, "sfx_tap.ogg")) if os.path.exists(os.path.join(adir, "sfx_tap.ogg")) else np.zeros((1, 2))
    cast = load(os.path.join(bdir, "sfx_hit_magic.ogg"))
    rows = []
    for r in ("common", "rare", "epic", "legendary", "mythical"):
        old, rate = BEFORE[r]
        before_layers = [(tap, 0.45), (at_rate(cast, 0.6), 0.5), (at_rate(load(os.path.join(bdir, old + ".ogg")), rate), 1.0)]
        new = load(os.path.join(adir, f"sfx_reveal_{r}.ogg"))
        after_layers = [(tap, 0.45), (new, 1.0)]
        sec = 2.0 + max(len(new) / SR, 2.0) + 1.5
        for tag, layers, aft in (("before", before_layers, False), ("after", after_layers, True)):
            y = clip(music, layers, r, aft, sec)
            write_mp3(os.path.join(out, f"summon_{r}_{tag}.mp3"), y)
            write_mp3(os.path.join(out, f"summon_{r}_{tag}_phone.mp3"), phone_speaker(y))
            cue = y[int(2.0 * SR):int((2.0 + 1.2) * SR)]
            rows.append((r, tag, loudest(cue, SR), true_peak(y, SR), loudest(phone_speaker(cue), SR)))
    print(f"{'rarity':10s} {'clip':7s} {'reveal loudest':>15s} {'clip tp':>8s} {'phone loudest':>14s}")
    for r, tag, lz, tp, ph in rows: print(f"{r:10s} {tag:7s} {lz:12.1f} LUFS {tp:6.1f}  {ph:11.1f} LUFS")


if __name__ == "__main__":
    main()
