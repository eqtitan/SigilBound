"""Before/after clips of the UI sounds for the owner's ear (audio plan item 2).

  python ui_clips.py <before_audio_dir> <after_audio_dir> <out_dir>

One scripted minute on the Home screens, with the menu theme under it at its mixer level, played twice: with the
sounds the game made before (one tap for every button, silence on a disabled button, the battle coin for every
claim, nothing on a level-up or rank-up) and with the new UI family (Core/UiAudio). Each is also written through the
phone-speaker model. Volumes follow Ui.Button and the call sites (tap 0.45 / ghost 0.3 before; 1.0 / 0.7 after).
"""
import os, sys
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from summon_clips import load, add, phone_speaker, write_mp3, SR, SFX_VOL, MUSIC_GAIN   # noqa: E402

# (time s, what happens, before [(file, vol)], after [(file, vol)])
SCRIPT = [
    (1.0, "tap a button", [("sfx_tap", 0.45)], [("sfx_ui_tap", 1)]),
    (1.7, "tap another", [("sfx_tap", 0.45)], [("sfx_ui_tap_2", 1)]),
    (2.3, "and another", [("sfx_tap", 0.45)], [("sfx_ui_tap_3", 1)]),
    (3.4, "Back", [("sfx_tap", 0.45)], [("sfx_ui_back", 1)]),
    (4.6, "a filter chip on", [("sfx_tap", 0.45)], [("sfx_ui_toggle_on", 1)]),
    (5.4, "and off", [("sfx_tap", 0.45)], [("sfx_ui_toggle_off", 1)]),
    (6.6, "a disabled button (not enough gold)", [], [("sfx_ui_deny", 0.8)]),
    (8.0, "claim the daily login", [("sfx_tap", 0.45), ("coin", 1)], [("sfx_ui_tap", 1), ("sfx_ui_calendar", 1)]),
    (10.0, "claim a quest", [("sfx_tap", 0.45), ("coin", 1)], [("sfx_ui_tap_2", 1), ("sfx_ui_reward_s", 1)]),
    (12.0, "train a hero to a new level", [("sfx_tap", 0.45)], [("sfx_ui_tap_3", 1), ("sfx_ui_levelup", 1)]),
    (14.0, "claim an achievement", [("sfx_tap", 0.45), ("coin", 1)], [("sfx_ui_tap", 1), ("sfx_ui_reward_m", 1)]),
    (16.2, "rank a hero up a star", [("sfx_tap", 0.45)], [("sfx_ui_tap_2", 1), ("sfx_ui_rankup", 1)]),
    (18.6, "claim the arena week", [("sfx_tap", 0.45)], [("sfx_ui_tap_3", 1), ("sfx_ui_reward_l", 1)]),
    (21.0, "claim day 7 of the login week", [("sfx_tap", 0.45), ("coin", 1)], [("sfx_ui_tap", 1), ("sfx_ui_calendar_big", 1)]),
]
SEC = 24.0


def main():
    bdir, adir, out = sys.argv[1], sys.argv[2], sys.argv[3]
    os.makedirs(out, exist_ok=True)
    music = load(os.path.join(adir, "music_menu.ogg"))[int(10 * SR):]
    n = int(SEC * SR)
    for tag, d, col in (("before", bdir, 2), ("after", adir, 3)):
        buf = np.zeros((n, 2)); buf += music[:n] * MUSIC_GAIN
        for row in SCRIPT:
            for f, v in row[col]: add(buf, load(os.path.join(d, f + ".ogg")), row[0], v * SFX_VOL)
        write_mp3(os.path.join(out, f"ui_{tag}.mp3"), buf)
        write_mp3(os.path.join(out, f"ui_{tag}_phone.mp3"), phone_speaker(buf))
    with open(os.path.join(out, "timeline.txt"), "w") as fh:
        for row in SCRIPT: fh.write(f"{row[0]:5.1f} s  {row[1]}\n")
    print("wrote", out)


if __name__ == "__main__":
    main()
