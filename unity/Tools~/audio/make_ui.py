"""The UI sound family (audio plan item 2, 2026-12-05): sfx_ui_*.ogg.

  python make_ui.py [out_dir] [name ...]     (default Assets/Resources/Audio, all)
  python make_ui.py table [audio_dir] [csv]  the measurement table Tests~/UiAudioTests.cs checks

Synthesized in numpy/scipy with make_summon.py's voices (no samples, project work), in D like the summon reveals and
the Home theme. Mono (UI sounds sit in the centre), 44.1 kHz. Until now every button played one tap and every claim
the battle coin; this gives each kind of action its own sound, sized by how much it matters:

  ui_tap (x3)      a soft felt-and-wood tock (buttons; variants rotate, so a run of taps does not machine-gun)
  ui_back          the tock falling a fourth (the Back button)
  ui_toggle_on/off a small rising / falling tick pair (chips that switch on and off)
  ui_deny          a muted low double thump, not a buzzer (a disabled button tapped: not enough gold, locked)
  ui_reward_s/m/l  rewards by size: two harp notes; a three-note lift with sparkle; a four-note lift, bells, a low bloom
  ui_levelup       a five-note rising run (a hero trains to a new level, gear upgrades)
  ui_rankup        the run onto a held chord with bells (a hero ranks up a star)
  ui_calendar      a soft stamp and two notes (the daily login claim)
  ui_calendar_big  the stamp and a small fanfare (day 7 of the login week)

Levels (AUDIO_STANDARD UI row, loudest 400 ms as played): taps and ticks -21, the rest rising with importance from -19
(small reward) to -16 (rank up, day 7), all inside the UI row's reach and at least 3 dB under the summon reveals.
True peak <= -6 dBTP (the UI row). The 2-5 kHz band stays under -9 dB of each file.
"""
import os, sys, hashlib
import numpy as np
import soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from sfx_measure import loudest, true_peak, harshness   # noqa: E402
from make_summon import SR, filt, expd, harp, bell, sparkle, reverb, limit, place, z   # noqa: E402

OUT = os.path.join(HERE, "..", "..", "Assets", "Resources", "Audio")
CEIL = -6.5
# name -> (target loudest-400 ms LUFS as played)
TARGET = {"ui_tap": -21.0, "ui_tap_2": -21.0, "ui_tap_3": -21.0, "ui_back": -21.0, "ui_toggle_on": -21.5, "ui_toggle_off": -21.5,
          "ui_deny": -21.0, "ui_reward_s": -19.0, "ui_reward_m": -18.0, "ui_reward_l": -16.5, "ui_levelup": -18.0,
          "ui_rankup": -16.0, "ui_calendar": -19.0, "ui_calendar_big": -16.0}


def tock(f=820, sec=0.09, seed=0, body=1.0):
    """Felt on wood: a short damped tone, a soft noise contact and a little low knock."""
    n = int(sec * SR); t = np.arange(n) / SR; r = np.random.default_rng(seed)
    tone = np.sin(2 * np.pi * f * t) * expd(n, 0.018) + 0.35 * np.sin(2 * np.pi * f * 2.02 * t) * expd(n, 0.008)
    contact = filt(r.standard_normal(n), "band", (500, 1900)) * expd(n, 0.0025) * 0.6
    knock = np.sin(2 * np.pi * 170 * t) * expd(n, 0.012) * 0.5 * body
    return (tone * 0.7 + contact + knock) * np.minimum(1, t / 0.0008)


def mono(b): return b.mean(axis=1)


def seq(notes, step, voice, sec, gain=1.0, tau=0.5):
    b = z(sec)
    for i, m in enumerate(notes): place(b, voice(m, max(0.2, sec - i * step), tau) * gain, i * step, 0)
    return b


def stamp():
    """A soft rubber-on-paper stamp: a low thud and a papery breath."""
    n = int(0.16 * SR); t = np.arange(n) / SR; r = np.random.default_rng(9)
    thud = np.sin(2 * np.pi * (140 + 120 * expd(n, 0.01)) * t) * expd(n, 0.035)
    paper = filt(r.standard_normal(n), "band", (700, 2200)) * expd(n, 0.02) * 0.35
    return (thud + paper) * np.minimum(1, t / 0.001)


def make(name):
    if name in ("ui_tap", "ui_tap_2", "ui_tap_3"):
        k = {"ui_tap": 0, "ui_tap_2": 1, "ui_tap_3": 2}[name]
        x = tock(820 * (1, 0.94, 1.06)[k], seed=k)
        return x
    if name == "ui_back":
        b = z(0.18); place(b, tock(880, seed=4), 0.0); place(b, tock(660, seed=5) * 0.85, 0.06)
        return mono(b)
    if name in ("ui_toggle_on", "ui_toggle_off"):
        a, c = (740, 990) if name == "ui_toggle_on" else (990, 740)
        b = z(0.14); place(b, tock(a, 0.07, 6, 0.4) * 0.8, 0.0); place(b, tock(c, 0.07, 7, 0.4), 0.045)
        return mono(b)
    if name == "ui_deny":
        b = z(0.22)
        for i in range(2):
            n = int(0.1 * SR); t = np.arange(n) / SR
            th = np.sin(2 * np.pi * 440 * t) * expd(n, 0.026) + 0.5 * np.sin(2 * np.pi * 660 * t) * expd(n, 0.014) + 0.4 * np.sin(2 * np.pi * 220 * t) * expd(n, 0.03)   # a phone plays 440-660 Hz, not 150 (L235)
            place(b, th * (1, 0.8)[i], i * 0.085)
        return mono(filt(b, "low", 1800))
    if name == "ui_reward_s":
        b = seq([74, 81], 0.07, harp, 0.5, 0.6, 0.35)   # D5 A5
        return mono(reverb(b, 0.6, 0.3))
    if name == "ui_reward_m":
        b = seq([69, 74, 78], 0.065, harp, 0.8, 0.55, 0.4)   # A4 D5 F#5
        place(b, bell(86, 0.6, 0.6, 0.4) * 0.12, 0.13)
        b += sparkle(0.8, 8, 61, tau=0.12) * 0.04
        return mono(reverb(b, 0.9, 0.35))
    if name == "ui_reward_l":
        b = seq([62, 69, 74, 78], 0.06, harp, 1.2, 0.5, 0.5)   # D4 A4 D5 F#5
        for i, m in enumerate((81, 86)): place(b, bell(m, 0.9, 0.7, 0.6) * 0.18, 0.18 + 0.05 * i)
        n = int(0.8 * SR); t = np.arange(n) / SR
        place(b, np.sin(2 * np.pi * 147 * t) * expd(n, 0.25) * np.minimum(1, t / 0.02) * 0.35, 0.18)   # a low D3 bloom
        b += sparkle(1.2, 14, 62, tau=0.15) * 0.04
        return mono(reverb(b, 1.2, 0.38))
    if name == "ui_levelup":
        b = seq([62, 66, 69, 74, 78], 0.055, harp, 0.8, 0.5, 0.35)   # D F# A D F#
        place(b, bell(81, 0.5, 0.6, 0.35) * 0.12, 0.25)
        return mono(reverb(b, 0.8, 0.3))
    if name == "ui_rankup":
        b = seq([62, 66, 69, 74], 0.06, harp, 1.4, 0.45, 0.4)
        for m in (74, 78, 81): place(b, harp(m, 1.1, 0.8) * 0.3, 0.26)   # the held chord
        for i, m in enumerate((86, 90)): place(b, bell(m, 1.0, 0.7, 0.7) * 0.16, 0.28 + 0.06 * i)
        b += sparkle(1.4, 16, 63, tau=0.18) * 0.04
        return mono(reverb(b, 1.3, 0.38))
    if name == "ui_calendar":
        b = z(0.6); place(b, stamp() * 0.9, 0.0)
        place(b, seq([74, 81], 0.07, harp, 0.5, 0.5, 0.35), 0.06)
        return mono(reverb(b, 0.6, 0.28))
    if name == "ui_calendar_big":
        b = z(1.4); place(b, stamp(), 0.0)
        place(b, seq([62, 69, 74, 78, 81], 0.06, harp, 1.3, 0.45, 0.45), 0.06)
        for i, m in enumerate((86, 90, 93)): place(b, bell(m, 1.0, 0.7, 0.7) * 0.15, 0.32 + 0.05 * i)
        n = int(0.9 * SR); t = np.arange(n) / SR
        place(b, np.sin(2 * np.pi * 147 * t) * expd(n, 0.3) * np.minimum(1, t / 0.02) * 0.3, 0.3)
        b += sparkle(1.4, 18, 64, tau=0.18) * 0.04
        return mono(reverb(b, 1.3, 0.38))
    raise KeyError(name)


def as_played(x): return np.stack([x, x], 1)   # mono plays on both speakers (L233)


def level(name):
    x = make(name).astype(np.float64)
    x = filt(x, "high", 60); x = x - x.mean()
    f = min(len(x), int(0.02 * SR)); x[-f:] *= np.linspace(1, 0, f)
    tgt = TARGET[name]
    g = tgt - loudest(as_played(x), SR)
    y = limit((x * 10 ** (g / 20))[:, None], CEIL)[:, 0]
    for _ in range(6):
        d = tgt - loudest(as_played(y), SR)
        if abs(d) < 0.15: break
        g += d; y = limit((x * 10 ** (g / 20))[:, None], CEIL)[:, 0]
    return y


def write_checked(y, path, tgt):
    for _ in range(8):
        sf.write(path, y, SR, format="OGG", subtype="VORBIS", compression_level=0.15)
        d, _sr = sf.read(path, dtype="float64")
        lz, tp = loudest(as_played(d), SR), true_peak(as_played(d), SR)
        if tp > -6.0: y = limit((y * 10 ** ((-6.3 - tp) / 20))[:, None], CEIL - 0.3)[:, 0]; continue
        if abs(lz - tgt) > 0.4: y = limit((y * 10 ** ((tgt - lz) / 20))[:, None], CEIL)[:, 0]; continue
        return d
    return d


def table(audio_dir, csv_path):
    from summon_clips import phone_speaker
    rows = ["file,bytes,sha256,ch,dur_s,loud400,tp_dbtp,clang_db,phone_loud400,target"]
    for nm in TARGET:
        p = os.path.join(audio_dir, f"sfx_{nm}.ogg"); b = open(p, "rb").read()
        d, sr = sf.read(p, dtype="float64", always_2d=True); ch = d.shape[1]
        x = np.repeat(d, 2, axis=1) if ch == 1 else d
        h, _r, _t = harshness(x, sr)
        rows.append(f"sfx_{nm}.ogg,{len(b)},{hashlib.sha256(b).hexdigest()},{ch},{len(d) / sr:.3f},{loudest(x, sr):.2f},"
                    f"{true_peak(x, sr):.2f},{h:.1f},{loudest(phone_speaker(x), sr):.2f},{TARGET[nm]:.1f}")
    with open(csv_path, "w", newline="\n") as fh: fh.write("\n".join(rows) + "\n")
    print("\n".join(rows))


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "table":
        return table(sys.argv[2] if len(sys.argv) > 2 else OUT, sys.argv[3] if len(sys.argv) > 3 else os.path.join(HERE, "ui-measurements.csv"))
    out = sys.argv[1] if len(sys.argv) > 1 and sys.argv[1] not in TARGET else OUT
    names = [a for a in sys.argv[1:] if a in TARGET] or list(TARGET)
    os.makedirs(out, exist_ok=True)
    for nm in names:
        p = os.path.join(out, f"sfx_{nm}.ogg")
        d = write_checked(level(nm), p, TARGET[nm])
        x = as_played(d); h, ring, _t = harshness(x, SR)
        print(f"{nm:16s} {len(d) / SR:4.2f}s loudest {loudest(x, SR):6.2f}  tp {true_peak(x, SR):5.2f}  clang {h:6.1f}  {os.path.getsize(p) / 1024:4.1f} KB")


if __name__ == "__main__":
    main()
