"""Owner clips for the per-hero ultimate signatures (audio plan item 4).

  python hero_ult_clips.py <audio_dir> <out_dir>

One reel per element over the battle music at its mixer level (ducked -8 dB under each ultimate, as Sound.Ult does):
first the element signature every hero of that element played until now ("before"), then each Legendary's own, 1.2 s
apart, in the order the timeline file lists. Each reel is also written through the phone-speaker model.
"""
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from summon_clips import load, add, phone_speaker, write_mp3, duck_curve, SR, SFX_VOL, MUSIC_GAIN   # noqa: E402
from make_hero_ults import HEROES   # noqa: E402

ULT_VOL = 0.7   # Sound.UltVolume
GAP = 1.2


def main():
    adir, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    music = load(os.path.join(adir, "music_battle.ogg"))
    lines = []
    for el in ("flame", "tide", "gale", "light", "shadow"):
        names = ["(element) " + el] + [h for h, (e, _f) in HEROES.items() if e == el]
        clips = [load(os.path.join(adir, f"sfx_ult_{el}.ogg"))] + [load(os.path.join(adir, f"sfx_ult_{h}.ogg")) for h in names[1:]]
        t, starts = 1.0, []
        for c in clips: starts.append(t); t += len(c) / SR + GAP
        n = int((t + 0.5) * SR); buf = np.zeros((n, 2))
        mus = np.vstack([music] * (n // len(music) + 1))[:n]
        g = np.ones(n)
        for s, c in zip(starts, clips): g = np.minimum(g, duck_curve(n, s, -8.0, len(c) / SR * 0.6))
        buf += mus * MUSIC_GAIN * g[:, None]
        for s, c in zip(starts, clips): add(buf, c, s, ULT_VOL * SFX_VOL)
        write_mp3(os.path.join(out, f"ults_{el}.mp3"), buf)
        write_mp3(os.path.join(out, f"ults_{el}_phone.mp3"), phone_speaker(buf))
        lines.append(f"ults_{el}.mp3")
        lines += [f"  {s:5.1f} s  {nm}" for s, nm in zip(starts, names)]
    with open(os.path.join(out, "timeline.txt"), "w") as fh: fh.write("\n".join(lines) + "\n")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
