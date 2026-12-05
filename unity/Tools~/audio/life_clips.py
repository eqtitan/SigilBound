"""Owner clips for the arena life sounds: each biome's bed under the battle music, before (silent creatures) and after.

  python life_clips.py <audio_dir> <out_dir>

Levels as the game mixes them: music at MusicVol 0.6 x 0.55, the bed at SfxVol 0.8 x 0.6 (the ambience bus), the bed's own
scatter (#122) in both versions, the creature calls and the new crow scatter only in "after", at Core/CritterAudio's gains
and gaps, panned at random. Each clip is also written through the phone-speaker model.
"""
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from summon_clips import load, add, phone_speaker, write_mp3, SR, MUSIC_GAIN   # noqa: E402

AMB = 0.8 * 0.6
SEC = 24.0
# clip, bed, [(cue, variants, gain, gap min, gap max)], (scatter file, gain, new?)
CASES = [
    ("saltreach_harbor", "amb_harbor", [("life_gull", 3, 0.9, 6, 14), ("life_crab", 3, 0.7, 9, 20)], ("sfx_lair_bell", 0.05, False)),
    ("black_fens", "amb_fen", [("life_frog", 3, 0.9, 5, 12)], ("sfx_lair_drip", 0.18, False)),
    ("ember_groves", "amb_fire", [("life_salamander", 2, 0.8, 10, 22), ("life_hawk", 2, 0.8, 18, 35)], None),
    ("storm_coast", "amb_storm", [("life_gull", 3, 0.9, 6, 14), ("life_crab", 3, 0.7, 9, 20)], ("sfx_lair_thunder", 0.22, False)),
    ("stormcrown_crag", "amb_crag", [("life_hawk", 2, 0.8, 18, 35)], ("sfx_lair_thunder", 0.18, False)),
    ("thornwick_road", "amb_forest", [], ("sfx_life_crow", 0.5, True)),
    ("wraithmoor_barrows", "amb_moor", [], ("sfx_life_crow", 0.55, True)),
]


def loop(x, n): return np.vstack([x] * (n // len(x) + 1))[:n]


def main():
    adir, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    music = load(os.path.join(adir, "music_battle.ogg")); n = int(SEC * SR)
    for name, bed, voices, scat in CASES:
        base = loop(music, n) * MUSIC_GAIN + loop(load(os.path.join(adir, bed + ".ogg")), n) * AMB
        for tag in ("before", "after"):
            b = base.copy(); r = np.random.default_rng(11)
            if scat and (tag == "after" or not scat[2]):
                t = r.uniform(3, 8)
                while t < SEC - 2: add(b, load(os.path.join(adir, scat[0] + ".ogg")), t, scat[1] * AMB); t += r.uniform(7, 16)
            if tag == "after":
                for cue, var, gain, g0, g1 in voices:
                    t = r.uniform(1, g0)
                    while t < SEC - 2:
                        v = r.integers(0, var); x = load(os.path.join(adir, f"sfx_{cue}{'' if v == 0 else '_' + str(v + 1)}.ogg"))
                        a = (r.uniform(-0.7, 0.7) + 1) * np.pi / 4
                        add(b, x * np.array([np.cos(a), np.sin(a)]) * np.sqrt(2), t, gain * AMB); t += r.uniform(g0, g1)
            write_mp3(os.path.join(out, f"{name}_{tag}.mp3"), b)
            write_mp3(os.path.join(out, f"{name}_{tag}_phone.mp3"), phone_speaker(b))
        print(name)


if __name__ == "__main__":
    main()
