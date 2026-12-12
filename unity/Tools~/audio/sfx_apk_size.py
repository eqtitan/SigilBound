"""Estimate what the combat and effects sounds weigh in the APK, before and after a pass.

  python sfx_apk_size.py <before_dir> <after_dir>

Unity re-encodes every clip at import (AudioImportRules: Vorbis quality 0.5 for sfx_*), so the repo's .ogg sizes
are not what ships. This re-encodes each decoded file at libvorbis quality 0.5 (libsndfile compression 0.5) at its
own rate and channel count, the closest stand-in for Unity's encoder without the editor. Music and ambience are left
out (another pass owns them). Prints the totals in MB.
"""
import io, os, sys
import soundfile as sf


def size(path):
    x, sr = sf.read(path, dtype="float32", always_2d=True)
    b = io.BytesIO(); sf.write(b, x, sr, format="OGG", subtype="VORBIS", compression_level=0.5)
    return len(b.getvalue())


def total(d):
    fs = [f for f in os.listdir(d) if f.endswith(".ogg") and not f.startswith(("music_", "amb_"))]
    return sum(size(os.path.join(d, f)) for f in fs), len(fs)


if __name__ == "__main__":
    (b, nb), (a, na) = total(sys.argv[1]), total(sys.argv[2])
    print(f"before: {nb} files {b / 1048576:.2f} MB   after: {na} files {a / 1048576:.2f} MB   change {(a - b) / 1048576:+.2f} MB")
