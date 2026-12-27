"""A summon stone breaking open (2026-12-27): sfx_open_<rarity>.ogg, the build-up, and sfx_open_burst(_big).ogg, the burst.

  python make_opening.py [out_dir] [name ...]      (default Assets/Resources/Audio, all seven)
  python make_opening.py table [audio_dir] [csv]   the measurement table Tests~/SummonAudioTests.cs checks

Synthesized in numpy/scipy with the voices of make_summon.py (no samples, no third-party material), so the files belong to
the project. All in D, like the reveals they lead into. The seconds are Core/StoneOpening's (SummonAudioTests compares them):
  rise    a deep rumble swells under a rising breath of air, the stone humming
  beats   one bell chord a step of rarity, each higher and wider than the last, over a drum: Rare D5, Epic F#5, Legendary A5
          with choir and brass, Mythical D6; small glass notes in between, quicker and quicker, as the facets catch light
  crack   six cracks, closer and closer, each sharper; the rumble and a rising tone climb under them
  hush    everything stops: digital silence but for the tail of the room, held down 40 dB
  burst   an impact with a sub drop, breaking glass, pieces ringing as they fall; the big one adds timpani, a wider room
          and a deeper drop. It is its own file, so it always falls on the frame the stone bursts.
"""
import os, sys
import numpy as np
import soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import make_summon as M   # noqa: E402
from make_summon import SR, OUT, z, place, filt, bell, harp, brass, choir, boom, timpani, air, sweep_air, sparkle, embers, reverb, expd, midi   # noqa: E402
from sfx_measure import loudest, true_peak, harshness   # noqa: E402

# Core/StoneOpening
RISE, SPIN, BEAT, CRACK, HUSH, HUSH_STEP = 0.5, 0.45, 0.42, 0.6, 0.2, 0.05
RARITY = ("common", "rare", "epic", "legendary", "mythical")
def beat_at(k): return RISE + 0.35 + (k - 1) * BEAT
def crack_at(s): return RISE + SPIN + s * BEAT
def hush_at(s): return crack_at(s) + CRACK
def burst_at(s): return hush_at(s) + HUSH + s * HUSH_STEP
def crack_step(i): return CRACK * (1 - (1 - i / 6) ** 2) * 0.94

SPEC = {f"open_{n}": (burst_at(i), t) for i, (n, t) in enumerate(zip(RARITY, (-15.0, -14.2, -13.4, -12.4, -11.8)))}   # seconds, target loudest 400 ms
SPEC.update(open_burst=(1.5, -11.5), open_burst_big=(2.4, -10.0))


def crack_hit(seed, size):
    """One crack: a dry snap, the split running away from it, and a stony knock under it."""
    n = int(0.22 * SR); r = np.random.default_rng(seed); t = np.arange(n) / SR; y = np.zeros(n)
    y += filt(r.standard_normal(n), "band", (700, 1900)) * expd(n, 0.010) * 1.2 + filt(r.standard_normal(n), "band", (5600, 11000)) * expd(n, 0.006) * 0.5
    at = 0.006
    while at < 0.15:   # the split: grains, thinning out
        i = int(at * SR); m = int(0.012 * SR); g = filt(r.standard_normal(m), "band", (800 + 900 * r.random(), 2200)) * expd(m, 0.0025); e = min(n, i + m)
        y[i:e] += g[:e - i] * r.uniform(0.3, 0.9) * (1 - at / 0.17); at += r.uniform(0.004, 0.022)
    knock = np.sin(2 * np.pi * (150 - 20 * size) * t * (1 + 0.5 * np.exp(-t / 0.01))) * expd(n, 0.04) * 0.25
    return (y + knock) * (0.6 + 0.4 * size) * np.minimum(1, t / 0.0008)


def shard_ring(sec, count, seed, spread=0.7):
    """Pieces of crystal ringing as they fly and land: short glassy notes of the D major chord, high, thinning out."""
    r = np.random.default_rng(seed); out = z(sec)
    for _ in range(count):
        t0 = sec * spread * r.random() ** 1.7; m = r.choice([86, 90, 93, 98, 102, 105, 110]); f = midi(m) * r.uniform(0.985, 1.015); n = int(min(0.5, sec - t0) * SR)
        if n < 900: continue
        t = np.arange(n) / SR; y = sum(a * M.clang_w(f * q) * np.sin(2 * np.pi * f * q * t) * expd(n, 0.10 / (1 + k)) for k, (q, a) in enumerate(((1, 1), (2.76, 0.5), (5.4, 0.25))) if f * q < 15000)
        place(out, y * np.minimum(1, t / 0.0012) * r.uniform(0.25, 1) * (1 - 0.7 * t0 / sec), t0, r.uniform(-0.95, 0.95))
    return out


def build_up(s):
    """The build-up for a hero s steps above Common."""
    end, hold = burst_at(s), hush_at(s); b = z(end + 0.05); n = len(b); t = np.arange(n) / SR; up = np.clip(t / hold, 0, 1)
    # Rumble: low noise and a D1/D2 drone that swell to the hush; harmonics carry it on a phone.
    low = filt(np.random.default_rng(60 + s).standard_normal(n), "band", (45, 190)); drone = sum(np.sin(2 * np.pi * midi(m) * t * (1 + 0.0015 * np.sin(5 * t))) for m in (38, 45, 50)) / 3
    place(b, np.tanh(1.8 * (1.1 * low + 0.55 * drone)) * (0.05 + (0.09 + 0.05 * s) * up ** 1.6) * (1 + 0.25 * np.sin(2 * np.pi * (5 + 9 * up) * t)) * np.minimum(1, t / 0.12), 0)
    place(b, sweep_air(RISE + 0.25, 260, 1500, seed=61) * 1.5, 0.0, -0.2)            # the stone comes up
    place(b, air(hold - 0.3, 500, 1700, seed=62 + s) * (0.45 + 0.20 * s), 0.3, 0.15); place(b, air(hold - 0.5, 5800, 11000, seed=63 + s) * (0.16 + 0.05 * s), 0.5, -0.1)
    # A tone that climbs an octave to the hush: tension, wider with rarity.
    f = midi(50) * 2 ** (up ** 1.5); ph = 2 * np.pi * np.cumsum(f) / SR
    place(b, (np.sin(ph) + 0.5 * np.sin(2.003 * ph) + 0.25 * np.sin(3.001 * ph)) * 0.10 * up ** 2 * (1 + 0.2 * s), 0)
    # Facets catching light: glass notes up the pentatonic scale, quicker and quicker (the glints of Client/Motion.Opening).
    notes = [74, 76, 78, 81, 83, 86, 88, 90, 93, 95, 98]; g = 7 + 4 * s; front = crack_at(s)
    for i in range(g):
        at = 0.42 + (front - 0.4) * ((i + 0.5) / g) ** 0.75; place(b, bell(notes[int(i * (len(notes) - 1) / max(1, g - 1))], 0.7, 0.7, 0.28) * (0.20 + 0.14 * i / g), at, -0.7 + 1.4 * ((i * 0.618) % 1))
    # The beats.
    for k in range(1, s + 1):
        at = beat_at(k); root = (74, 78, 81, 86)[k - 1]
        place(b, timpani(38, 0.9) * (0.28 + 0.09 * k), at); place(b, boom(0.6, 50, 1.6) * (0.10 + 0.05 * k), at)
        for j, m in enumerate((root, root + (4 if k != 2 else 3), root + 7 + (1 if k == 2 else 0))): place(b, bell(m, 1.1, 0.8, 0.6) * (0.26 + 0.07 * k), at + 0.012 * j, -0.5 + 0.5 * j)
        if k >= 2:
            for m, p in ((50, -0.3), (57, 0.3), (62, 0.0)): place(b, brass(m, 0.42, 1500 + 500 * k, 0.03) * 0.16 * (k - 1), at, p)
        if k >= 3: place(b, choir([62, 66, 69, 74], hold - at, 0.12) * (0.55 + 0.2 * (k - 3)), at); place(b, sparkle(min(1.2, hold - at), 26, 64 + k, tau=0.16) * 0.06, at)
    for i in range(6):
        place(b, crack_hit(70 + i, i / 5) * (1.5 + 0.3 * i) * (1 + 0.45 * s), front + crack_step(i), (-0.45, 0.4, -0.2, 0.55, -0.6, 0.0)[i])
    b = reverb(b, 0.9 + 0.15 * s, 0.28)
    # The hush: 30 ms and it is gone, but for a trace of the room.
    return b[:int(end * SR)] * (10 ** (-40 * np.clip((t[:int(end * SR)] - hold) / 0.03, 0, 1) / 20))[:, None]


def burst(big):
    sec = SPEC["open_burst_big" if big else "open_burst"][0]; b = z(sec); r = np.random.default_rng(80)
    place(b, boom(min(sec, 1.9), 44 if big else 54, 2.8 if big else 2.2) * (0.62 if big else 0.45), 0.0)
    n = int(0.5 * SR); blast = filt(r.standard_normal(n), "band", (180, 1500)) * expd(n, 0.085 if big else 0.055); place(b, blast * 0.8, 0.0)
    for k in range(5 if big else 3): place(b, crack_hit(81 + k, 1) * 0.6, 0.004 + 0.021 * k, -0.6 + 0.3 * k)
    place(b, air(0.6, 5600, 11500, rise=False, seed=86) * 0.32, 0.0); place(b, sweep_air(0.7 if big else 0.45, 1500, 240, seed=87) * 0.7, 0.03)   # the shock wave going past
    place(b, shard_ring(sec, 46 if big else 24, 88) * (0.17 if big else 0.15), 0.03)
    if big: place(b, timpani(38, 2.0) * 0.5, 0.0); place(b, timpani(26, 1.6) * 0.3, 0.13); place(b, choir([50, 57, 62, 66], 1.4, 0.03) * 0.5, 0.0); place(b, sparkle(2.0, 40, 89, tau=0.22) * 0.05, 0.15)
    return reverb(b, 2.4 if big else 1.3, 0.38 if big else 0.30)


def make(name): return burst(name == "open_burst_big") if name.startswith("open_burst") else build_up(RARITY.index(name[5:]))


def table(audio_dir, csv_path):
    import hashlib
    from summon_clips import phone_speaker
    rows = ["file,bytes,sha256,ch,dur_s,loud400,tp_dbtp,clang_db,hush_db,phone_loud400,target"]
    for nm in SPEC:
        p = os.path.join(audio_dir, f"sfx_{nm}.ogg"); raw = open(p, "rb").read(); d, sr = sf.read(p, dtype="float64", always_2d=True); h, _r, _t = harshness(d, sr)
        quiet = 0.0   # how far the held breath lies under the loudest 400 ms
        if not nm.startswith("open_burst"): s = RARITY.index(nm[5:]); q = d[int((hush_at(s) + 0.06) * sr):int((burst_at(s) - 0.02) * sr)]; quiet = 20 * np.log10(np.sqrt((q ** 2).mean()) + 1e-9) - loudest(d, sr)
        rows.append(f"sfx_{nm}.ogg,{len(raw)},{hashlib.sha256(raw).hexdigest()},{d.shape[1]},{len(d) / sr:.3f},{loudest(d, sr):.2f},{true_peak(d, sr):.2f},{h:.1f},{quiet:.1f},{loudest(phone_speaker(d), sr):.2f},{SPEC[nm][1]:.1f}")
    with open(csv_path, "w", newline="\n") as fh: fh.write("\n".join(rows) + "\n")
    print("\n".join(rows))


def main():
    a = sys.argv[1:]
    if a and a[0] == "table": return table(a[1] if len(a) > 1 else OUT, a[2] if len(a) > 2 else os.path.join(HERE, "opening-measurements.csv"))
    out = a[0] if a and a[0] not in SPEC else OUT; os.makedirs(out, exist_ok=True)
    M.SPEC.update(SPEC); M.MAKERS.update({n: (lambda n=n: make(n)) for n in SPEC})   # make_summon's levelling, limiter and re-check on the decoded file
    for nm in [x for x in a if x in SPEC] or list(SPEC):
        p = os.path.join(out, f"sfx_{nm}.ogg"); M.write_checked(M.build(nm), p, SPEC[nm][1]); print(nm, os.path.getsize(p))


if __name__ == "__main__":
    main()
