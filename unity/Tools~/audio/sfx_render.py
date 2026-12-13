"""Before/after listening clips for the owner (no game render: mixed from the files with the game's timing and rules).

  python sfx_render.py <before_dir> <after_dir> <out_dir>

Writes battle_before.mp3 / battle_after.mp3 (a scripted 24 s battle excerpt) and ult_<element>_before/after.mp3.
"Before" mixes the old files with the old Sound.cs rules (three layers per blow at their old gains, any number of
identical cues on one frame, no ducking, no ultimate signature: an ultimate was its cast plus its hits). "After"
mixes the new files with the new rules (Sound.Rules: bus gains, per-beat and voice limits, 1/sqrt(n) on a shared
beat, pitch and volume jitter, the element signature and the duck under it). Timing follows BattleController.DoAct
and ShowEvents (0.12 s between targets, multi-hits 0.26 s apart, area blows on one frame). The battle music plays
under both at its default level (0.6 slider x 0.55) as a reference; the device's clipping at full scale is applied
to both, and the script prints how often each mix hit it. Effects slider 0.8 (the default).
"""
import os, sys, re
import numpy as np
import soundfile as sf
from math import gcd
from scipy.signal import resample_poly


def load(p):
    """Decode at 44.1 kHz (a few files are 32 or 48 kHz), always as (n, ch)."""
    x, sr = sf.read(p, dtype="float64", always_2d=True)
    if sr != SR: g = gcd(SR, sr); x = resample_poly(x, SR // g, sr // g, axis=0)
    return x

SR = 44100
SFX = 0.8
MUSIC = 0.6 * 0.55
RULES = {  # bus: gain, voices, perBeat, priority, pitchJitter, volJitter, duck  (copy of Sound.Rules)
    "Ui": (1, 2, 1, 5, .02, 0, 1), "Swing": (.9, 3, 2, 2, .07, .12, .56), "Hit": (1, 4, 3, 4, .06, .12, .71),
    "Armour": (.8, 3, 2, 3, .07, .15, .71), "Crit": (.9, 2, 1, 6, .04, .1, 1), "Cast": (1, 2, 2, 3, .05, .1, .56),
    "Status": (.9, 3, 2, 2, .06, .12, .56), "Death": (1, 3, 2, 7, .04, .08, 1), "Ult": (1, 2, 1, 9, .02, 0, 1), "Sting": (1, 4, 2, 8, .04, 0, 1)}
FILES = {"crit": "sfx_crit", "kill": "sfx_kill", "downed": "sfx_downed", "heal": "sfx_heal", "buff": "sfx_buff", "coin": "coin",
         "tap": "sfx_tap", "debuff": "sfx_debuff", "stun": "sfx_stun", "poison": "sfx_poison", "shield": "sfx_shield", "arrow": "sfx_arrow"}


def bus_of(n):
    if n.startswith("ult_"): return "Ult"
    if n.startswith("armour_"): return "Armour"
    if n == "crit": return "Crit"
    if n.startswith("hit_"): return "Hit"
    if n.startswith("swing") or n == "arrow": return "Swing"
    if n.startswith("cast"): return "Cast"
    if n in ("kill", "downed"): return "Death"
    if n in ("heal", "buff", "debuff", "stun", "poison", "shield"): return "Status"
    return "Ui"


class Mixer:
    def __init__(self, d, new, seed, sec):
        self.d, self.new, self.r = d, new, np.random.default_rng(seed)
        self.n = int(sec * SR); self.cache = {}; self.last = {}; self.voices = []; self.ducks = []

    def variants(self, name):
        if name not in self.cache:
            f = FILES.get(name, "sfx_" + name); out = []
            for v in range(1, 9):
                p = os.path.join(self.d, f + ("" if v == 1 else f"_{v}") + ".ogg")
                if not os.path.exists(p): break
                out.append(load(p))
            self.cache[name] = out
        return self.cache[name]

    def play(self, t, name, vol=1.0, rate=1.0, jit=0.06, pan=0.0):
        set_ = self.variants(name)
        if not set_: return
        bus = bus_of(name); g, voices, per, pri, pj, vj, duck = RULES[bus]
        if self.new:
            live = [v for v in self.voices if v["bus"] == bus and v["t0"] <= t < v["t1"]]
            beat = sum(1 for v in live if t - v["t0"] < 0.04)
            if beat >= per: return
            if len(live) >= voices: min(live, key=lambda v: v["t0"])["t1"] = t   # the oldest makes room
            if sum(1 for v in self.voices if v["t0"] <= t < v["t1"]) >= 16:
                cand = [v for v in self.voices if v["t0"] <= t < v["t1"] and RULES[v["bus"]][3] <= pri]
                if not cand: return
                min(cand, key=lambda v: (RULES[v["bus"]][3], v["t0"]))["t1"] = t
            j = max(jit, pj) if jit > 0 else 0
            vol *= g * (self.r.uniform(1 - vj, 1) if vj else 1) / np.sqrt(1 + beat)
        else:
            j = jit
        i = 0
        if len(set_) > 1:
            last = self.last.get(name, -1)
            i = int(self.r.integers(0, len(set_) - (1 if last >= 0 else 0)))
            if last >= 0 and i >= last: i += 1
        self.last[name] = i
        x = set_[i]
        rr = rate * (1 + self.r.uniform(-1, 1) * j)
        idx = np.arange(0, len(x) - 1, rr)
        y = np.stack([np.interp(idx, np.arange(len(x)), x[:, c]) for c in range(x.shape[1])], 1)
        if y.shape[1] == 1: y = np.repeat(y, 2, 1)
        y = y * np.array([min(1, 1 - pan), min(1, 1 + pan)])   # Unity's stereo pan as a balance
        self.voices.append(dict(bus=bus, t0=t, t1=t + len(y) / SR, y=y * vol * SFX))

    def ult(self, t, el, pan):
        set_ = self.variants("ult_" + el)
        if not set_: return
        self.ducks.append((t, t + len(set_[0]) / SR * 0.6))
        self.play(t, "ult_" + el, ULT_VOL, 1, 0.02, pan * 0.5)

    def duck_env(self):
        tt = np.arange(self.n) / SR; target = np.zeros(self.n)
        for a, b in self.ducks: target[(tt >= a) & (tt < b)] = 1
        d = np.zeros(self.n); up, dn = 1 / (0.06 * SR), 1 / (0.45 * SR); cur = 0.0
        for k in range(self.n):
            cur = min(target[k], cur + up) if target[k] > cur else max(target[k], cur - dn); d[k] = cur
        return d

    def render(self, music=None, music_until=None, sting=None):
        out = np.zeros((self.n, 2)); d = self.duck_env() if self.new else np.zeros(self.n)
        for v in self.voices:
            a = int(v["t0"] * SR); b = min(self.n, int(v["t1"] * SR), a + len(v["y"]))
            if b <= a: continue
            seg = v["y"][:b - a]
            if self.new: seg = seg * (1 - d[a:b] * (1 - RULES[v["bus"]][6]))[:, None]
            out[a:b] += seg
        if music is not None:
            m = load(music); m = np.repeat(m, 2, 1) if m.shape[1] == 1 else m
            k = min(self.n, len(m)); mm = m[:k] * MUSIC
            if music_until:
                tt = np.arange(k) / SR; mm *= np.clip((music_until + 1.2 - tt) / 1.2, 0, 1)[:, None]   # the 1.2 s crossfade out
            if self.new: mm *= (1 - d[:k] * (1 - 0.4))[:, None]
            out[:k] += mm
        if sting is not None:
            s = load(sting[1]); s = np.repeat(s, 2, 1) if s.shape[1] == 1 else s
            a = int(sting[0] * SR); k = min(len(s), self.n - a); out[a:a + k] += s[:k] * 0.6 * 0.9
        return out


def hit(m, t, fam, crit, armour, pan, new):
    weight = {"heavy": 1, "shield": .95, "blade": .9, "polearm": .85, "unarmed": .75, "daggers": .7, "arrow": .6}.get(fam, .35)
    if new:   # Sound.Hit after the pass: the three layers share one blow's headroom
        m.play(t, "hit_" + fam, HIT_W[1] if crit else HIT_W[0], 1, 0.06, pan)
        m.play(t, "armour_" + armour, (HIT_A[1] if crit else HIT_A[0]) * weight, 1, 0.05, pan)
        if crit: m.play(t, "crit", HIT_C, 1, 0.05, pan)
        return
    m.play(t, "hit_" + fam, 1 if crit else 0.8, 1, 0.06, pan)
    m.play(t, "armour_" + armour, (1 if crit else 0.85) * weight, 1, 0.05, pan)
    if crit: m.play(t, "crit", 0.6, 1, 0.05, pan)


HIT_W, HIT_A, HIT_C = (0.6, 0.75), (0.45, 0.6), 0.4
ULT_VOL = 0.7   # copy of Sound.Ult   # copy of Sound.Hit's layer gains


def battle(m, new, music_dir):
    E = [0.45, 0.6, 0.75, 0.55, 0.35]; A = [-0.45, -0.6, -0.75, -0.55]
    m.play(0.8, "swing_blade", 0.6, pan=A[0]); hit(m, 1.15, "blade", False, "plate", E[0], new)
    m.play(2.2, "swing_heavy", 0.6, pan=A[1]); hit(m, 2.65, "heavy", True, "plate", E[1], new)
    m.play(4.0, "swing_daggers", 0.6, pan=E[2])
    for k in range(3): hit(m, 4.3 + 0.26 * k, "daggers", False, "mail", A[2], new)
    m.play(5.8, "swing_bow", 0.6, pan=A[3]); m.play(6.0, "arrow", 0.7, pan=A[3]); hit(m, 6.35, "arrow", False, "leather", E[3], new)
    m.play(7.4, "cast_flame", 0.6, pan=A[0]); hit(m, 8.0, "magic", False, "cloth", E[4], new); m.play(8.15, "poison", 0.4, pan=E[4])
    m.play(9.2, "swing_shield", 0.6, pan=E[0]); hit(m, 9.6, "shield", True, "plate", A[1], new)
    m.play(10.8, "cast_light", 0.6, pan=A[2]); m.play(11.3, "heal", 0.5, pan=A[0]); m.play(11.3, "heal", 0.5, pan=A[1]); m.play(11.5, "buff", 0.4, pan=A[1])
    m.play(12.6, "shield", 0.4, pan=A[0]); m.play(12.9, "stun", 0.4, pan=E[1])
    # the ultimate: an area blow on five enemies, two crits, two deaths
    m.play(14.0, "swing_blade", 0.6, pan=A[0])
    if new: m.ult(14.0, "flame", A[0])
    for k, (arm, cr) in enumerate([("plate", True), ("plate", False), ("mail", True), ("plate", False), ("leather", False)]): hit(m, 14.6, "blade", cr, arm, E[k], new)
    m.play(14.85, "kill", 0.9, pan=E[2]); m.play(14.85, "kill", 0.9, pan=E[4])
    m.play(17.0, "swing_heavy", 0.6, pan=E[0]); hit(m, 17.4, "heavy", True, "plate", A[3], new); m.play(17.6, "downed", 0.9, pan=A[3])
    m.play(19.0, "swing_polearm", 0.6, pan=E[1])
    for k, arm in enumerate(["plate", "mail", "plate", "cloth"]): hit(m, 19.4, "polearm", False, arm, A[k], new)
    m.play(21.45, "coin", 1); m.play(22.5, "tap", 0.45, jit=0); m.play(23.0, "tap", 0.45, jit=0)
    return m.render(os.path.join(music_dir, "music_battle.ogg"), 21.0, (21.0, os.path.join(music_dir, "music_victory.ogg")))


def ult_clip(m, new, el, music_dir):
    E = [0.45, 0.6, 0.75, 0.55, 0.35]
    m.play(0.4, "cast_" + el, 0.6, pan=-0.5)
    if new: m.ult(0.4, el, -0.5)
    for k in range(5): hit(m, 1.0, "magic", k in (1, 3), ["plate", "mail", "plate", "leather", "cloth"][k], E[k], new)
    m.play(1.25, "kill", 0.9, pan=E[2])
    return m.render(os.path.join(music_dir, "music_battle.ogg"))


def write(path, x):
    over = int((np.abs(x) > 1).sum()); pk = 20 * np.log10(np.abs(x).max() + 1e-9)
    sf.write(path, np.clip(x, -1, 1).astype(np.float32), SR, format="MP3", subtype="MPEG_LAYER_III")
    return pk, over


if __name__ == "__main__":
    from sfx_measure import integrated, loudest, true_peak
    before, after, out = sys.argv[1:4]
    os.makedirs(out, exist_ok=True)
    music_dir = before   # the same music under both mixes (the music is another pass's)
    rows = []
    for tag, d, new in (("before", before, False), ("after", after, True)):
        x = battle(Mixer(d, new, 7, 24.5), new, music_dir)
        pk, over = write(os.path.join(out, f"battle_{tag}.mp3"), x)
        rows.append((f"battle_{tag}", integrated(x, SR), loudest(x, SR), true_peak(x, SR), over))
        for el in ("flame", "tide", "gale", "light", "shadow"):
            x = ult_clip(Mixer(d, new, 11, 4.0), new, el, music_dir)
            pk, over = write(os.path.join(out, f"ult_{el}_{tag}.mp3"), x)
            rows.append((f"ult_{el}_{tag}", integrated(x, SR), loudest(x, SR), true_peak(x, SR), over))
    # the old battle at the new battle's loudness (clipped first, as the phone would, then turned down), so the ear
    # compares the sound, not the level
    xb = np.clip(battle(Mixer(before, False, 7, 24.5), False, music_dir), -1, 1)
    xa = battle(Mixer(after, True, 7, 24.5), True, music_dir)
    xb *= 10 ** ((integrated(xa, SR) - integrated(xb, SR)) / 20)
    write(os.path.join(out, "battle_before_same_loudness.mp3"), xb)
    rows.append(("battle_before_same_loudness", integrated(xb, SR), loudest(xb, SR), true_peak(xb, SR), 0))
    for r in rows: print(f"{r[0]:20s} integrated {r[1]:6.1f} LUFS  loudest 400 ms {r[2]:6.1f}  true peak {r[3]:5.1f} dBTP  samples over full scale {r[4]}")
