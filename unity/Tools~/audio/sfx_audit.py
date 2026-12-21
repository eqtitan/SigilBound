"""Measure every shipped sound and write the loudness table Tests~/SfxLoudnessTests.cs checks.

  python sfx_audit.py [audio_dir] [out.csv]     (defaults: Assets/Resources/Audio, sfx-loudness.csv next to this file)

One row per .ogg: category (the AUDIO_STANDARD bus row it is held to), sha256 and size (so a re-rendered file
without a re-measure fails the test), and the numbers from sfx_measure.py. Categories outside the combat and
effects pass (music_, amb_) are measured too and marked "music"/"ambience"; the test does not gate them.
Prints a per-category summary for the audit report.
"""
import os, sys, csv, hashlib, re
from collections import defaultdict
from sfx_measure import measure

HERE = os.path.dirname(os.path.abspath(__file__))
AUDIO = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, "..", "..", "Assets", "Resources", "Audio")
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.join(HERE, "sfx-loudness.csv")

# file stem (variant suffix removed) -> category; first match wins
RULES = [
    (r"^music_", "music"), (r"^amb_", "ambience"),
    (r"^sfx_ult_|^sfx_transform_", "ult"),   # transformations sit in the ultimates' row
    (r"^sfx_(titan_|earthsplit|meteor|lair_|hells_puzzle|summon_)", "sting"), (r"^big_kill$", "sting"),
    (r"^sfx_(tap|confirm|reward)$", "ui"), (r"^(coin|level_up)$", "ui"),
    (r"^sfx_hit_|^hit$", "hit"), (r"^sfx_armour_", "armour"), (r"^sfx_crit", "crit"),
    (r"^sfx_(swing_|arrow)", "swing"), (r"^sfx_cast_", "cast"),
    (r"^sfx_(buff|debuff|poison|shield|stun|heal)", "status"),
    (r"^sfx_(kill|downed)|^hurt$", "death"),
]


def stem(name):
    return re.sub(r"_\d+$", "", os.path.splitext(name)[0])


def category(name):
    s = stem(name)
    for pat, cat in RULES:
        if re.search(pat, s): return cat
    return "other"


def main():
    rows = []
    for f in sorted(os.listdir(AUDIO)):
        if not f.endswith(".ogg"): continue
        p = os.path.join(AUDIO, f)
        b = open(p, "rb").read()
        m = measure(p)
        rows.append(dict(file=f, set=stem(f), category=category(f), bytes=len(b), sha256=hashlib.sha256(b).hexdigest(),
                         ch=m["ch"], sr=m["sr"], sec=round(m["sec"], 3), lufs=round(m["lufs"], 2), loud=round(m["loud"], 2),
                         tp=round(m["tp"], 2), clip=m["clip"], harsh_db=round(m["harsh_db"], 1), ring_ms=round(m["ring_ms"]),
                         tonal_db=round(m["tonal_db"], 1)))
    with open(OUT, "w", newline="") as fh:
        w = csv.DictWriter(fh, fieldnames=list(rows[0].keys())); w.writeheader(); w.writerows(rows)
    by = defaultdict(list)
    for r in rows: by[r["category"]].append(r)
    print(f"{len(rows)} files, {sum(r['tp'] > -1 for r in rows)} over -1 dBTP, {sum(r['tp'] > 0 for r in rows)} over 0 dBTP, "
          f"{sum(r['clip'] > 0 for r in rows)} with clipped samples")
    print(f"{'category':9s} {'n':>3s} {'loudest 400ms':>15s} {'true peak':>13s} {'>-1dBTP':>7s} {'harsh dB':>13s} {'ring ms':>10s} {'tonal':>11s}")
    for c, rs in sorted(by.items()):
        def rng(k): return f"{min(r[k] for r in rs):6.1f}..{max(r[k] for r in rs):6.1f}"
        print(f"{c:9s} {len(rs):3d} {rng('loud'):>15s} {rng('tp'):>13s} {sum(r['tp'] > -1 for r in rs):7d} {rng('harsh_db'):>13s} "
              f"{min(r['ring_ms'] for r in rs):4d}..{max(r['ring_ms'] for r in rs):4d} {rng('tonal_db'):>11s}")
    sets = defaultdict(list)
    for r in rows: sets[r["set"]].append(r["loud"])
    wide = [(s, max(v) - min(v)) for s, v in sets.items() if len(v) > 1 and max(v) - min(v) > 2]
    if wide: print("variant sets over 2 LU spread:", ", ".join(f"{s} {d:.1f}" for s, d in sorted(wide, key=lambda t: -t[1])))
    print("wrote", os.path.relpath(OUT))


if __name__ == "__main__":
    main()
