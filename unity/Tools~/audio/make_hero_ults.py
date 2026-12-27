"""Per-hero ultimate signatures for the Legendaries and the Mythical (audio plan item 4, 2026-12-05): sfx_ult_<hero>.ogg.

  python make_hero_ults.py [out_dir] [hero ...]     (default Assets/Resources/Audio, all)
  python make_hero_ults.py table [audio_dir] [csv]  the measurement table Tests~/HeroUltAudioTests.cs checks
  python make_hero_ults.py transforms [out_dir]     the Mythical transformation sounds (sfx_transform_<hero>.ogg)

Uniqueness rises with rarity (the owner's rule for actions): Commons, Rares and Epics keep their element's signature
(sfx_ult.py, #119). Each Legendary, and each of Ashmira's two forms, gets its own, built as that element's signature
(the same 0.45 s gathering swell and bloom on the contact, so the game's timing holds) with a motif of the hero's own
on top, taken from their ultimate (Seraphine's Requiem tolls a bell, Hartwin's Radiant Antlers sounds a hunting horn,
Zephyrine's Thousand Winds cuts four times, Ilsabet's Starfall falls and lands). Motifs are in the element's key
(flame D, tide E, gale G, light A, shadow A minor), made in numpy with make_summon.py's voices: no samples, project work.

Levels as #119's signatures: loudest 400 ms -11 LUFS as played (the stings row), true peak under -1.6 dBTP before the
encode and -1.0 decoded; the 2-5 kHz band under -9 dB of the file. The table also records how far each signature is
from its element's and from the nearest other hero's (a spectro-temporal distance in dB), which the test gates.
"""
import os, sys, hashlib, zlib
import numpy as np
import soundfile as sf

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
_argv = sys.argv; sys.argv = sys.argv[:1]   # sfx_ult reads argv[1] as its output folder at import
import sfx_ult as U                          # noqa: E402  (#119's element signatures: flame, tide, gale, light, shadow)
sys.argv = _argv
from sfx_measure import loudest, true_peak, harshness   # noqa: E402
from make_summon import (SR, z, place, filt, expd, bell, harp, brass, choir, boom, timpani, sweep_air, air, sparkle,   # noqa: E402
                         embers, reverb, saw, midi)

OUT = os.path.join(HERE, "..", "..", "Assets", "Resources", "Audio")
HIT = U.HIT   # 0.45 s: the bloom, where the earliest contact lands
# (sfx_ult's boom starts at zero phase and its tide bubbles end on a fade since 2026-12-05, L278: no click at the bloom)



BASE = {"flame": U.flame, "tide": U.tide, "gale": U.gale, "light": U.light, "shadow": U.shadow}
LEN = {"flame": 2.4, "tide": 2.4, "gale": 2.4, "light": 2.4, "shadow": U.SHADOW_SEC}


# ------------------------------------------------------------------ motif voices (stereo buffers of length L)
def horn(b, notes, bright=2600, gain=0.5, pan=0.0):
    """A brass call: [(midi, start s, length s)]."""
    for m, t0, d in notes: place(b, brass(m, d, bright, 0.02) * gain, t0, pan)


def tolls(b, m, times, gain=0.45, tau=1.1, pan=0.0):
    for i, t0 in enumerate(times): place(b, bell(m, min(2.0, len(b) / SR - t0), 1.0, tau) * gain, t0, pan * (-1) ** i)


def choir_at(b, chord, t0, d, gain=1.0, vowel=(700, 1150, 2500), attack=0.25):
    place(b, choir(chord, d, attack, vowel) * gain, t0)


def roar(b, f0, t0, d, gain=0.6, fall=0.6, seed=0):
    """A formant growl (dragon, furnace, titan): a rough saw with a falling pitch through 'ah' formants, plus breath."""
    n = int(d * SR); tt = np.arange(n) / SR; r = np.random.default_rng(seed)
    f = f0 * (1 + 0.25 * np.exp(-tt / 0.15)) * (1 - (1 - fall) * tt / d) * (1 + 0.03 * filt(r.standard_normal(n), "low", 30))
    x = 2 * ((np.cumsum(f) / SR) % 1) - 1
    x = filt(x, "band", (350, 750)) + 0.7 * filt(x, "band", (900, 1400)) + 0.25 * filt(x, "low", 300)
    x += 0.5 * filt(r.standard_normal(n), "band", (400, 1600)) * 0.4
    e = np.minimum(1, tt / 0.06) * np.exp(-np.maximum(tt - d * 0.4, 0) / (d * 0.35))
    place(b, np.tanh(2 * x * e) * gain, t0)


def drums(b, times, m=38, gain=0.5, pans=None):
    for i, t0 in enumerate(times): place(b, timpani(m, 1.2) * gain, t0, 0 if pans is None else pans[i])


def slam(b, t0, gain=0.6):
    place(b, boom(1.2, 46, 2.4) * gain, t0); place(b, air(0.3, 200, 900, rise=False, seed=int(t0 * 100)) * gain * 0.5, t0)


def cuts(b, times, pans, f_to=3200, gain=0.45, seed=0):
    """Blade cuts: a fast whoosh into a high 'shing' above the clang band (6-9 kHz), panned."""
    for i, (t0, p) in enumerate(zip(times, pans)):
        place(b, sweep_air(0.12, 500, f_to, seed=seed + i) * gain, max(0, t0 - 0.1), p)
        place(b, sparkle(0.35, 10, seed + 50 + i, lo=6200, hi=9500, tau=0.06) * gain * 0.6, t0)
        place(b, air(0.06, 300, 1200, rise=False, seed=seed + 90 + i) * gain * 0.7, t0, p)


def whistle(b, t0, d, f0, f1, gain=0.12, pan=0.0):
    n = int(d * SR); tt = np.arange(n) / SR
    f = f0 * (f1 / f0) ** (tt / d)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.minimum(1, tt / 0.05) * np.minimum(1, (d - tt) / 0.05)
    place(b, x * gain, t0, pan)


def thunder(b, t0, gain=0.6, seed=7):
    n = int(1.6 * SR); tt = np.arange(n) / SR; r = np.random.default_rng(seed)
    crack = filt(r.standard_normal(n), "band", (300, 1800)) * np.exp(-tt / 0.05)
    rumble = filt(r.standard_normal(n), "low", 260) * np.exp(-tt / 0.6) * (1 + 0.6 * filt(r.standard_normal(n), "low", 8))
    place(b, (crack * 0.8 + rumble * 1.2) * gain, t0)


def bubbles(b, t0, d, count=30, gain=0.35, seed=3, lo=180, hi=520):
    r = np.random.default_rng(seed)
    for _ in range(count):
        at = t0 + r.uniform(0, d); m = int(r.uniform(0.02, 0.05) * SR); tt = np.arange(m) / SR
        f = r.uniform(lo, hi) * (1 + 4 * tt)
        place(b, np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-tt / 0.012) * r.uniform(0.3, 1) * gain, at, r.uniform(-0.7, 0.7))


def wings(b, t0, d, rate=14, gain=0.4, seed=5):
    n = int(d * SR); tt = np.arange(n) / SR; r = np.random.default_rng(seed)
    flap = np.clip(np.sin(2 * np.pi * rate * tt), 0, None) ** 3
    x = filt(r.standard_normal(n), "band", (250, 1100)) * flap * np.sin(np.pi * tt / d) ** 0.7
    place(b, x * gain, t0, 0.3)
    place(b, x[::-1] * gain * 0.6, t0 + 0.03, -0.3)


def gliss(b, notes, t0, step, gain=0.35, tau=0.6, pan_from=-0.7, pan_to=0.7):
    for i, m in enumerate(notes):
        p = pan_from + (pan_to - pan_from) * i / max(1, len(notes) - 1)
        place(b, harp(m, 1.2, tau) * gain, t0 + i * step, p)


def rocks(b, t0, d, count, gain=0.5, seed=0):
    """Stones clattering: short mid-band knocks (400-1500 Hz, phone-audible), denser at first, panned about."""
    r = np.random.default_rng(seed)
    for i in range(count):
        at = t0 + d * (i / count) ** 1.6 + r.uniform(0, 0.03); m = int(0.06 * SR); tt = np.arange(m) / SR
        f = r.uniform(380, 900)
        k = (np.sin(2 * np.pi * f * tt) * np.exp(-tt / 0.012) + 0.6 * filt(r.standard_normal(m), "band", (400, 1500)) * np.exp(-tt / 0.006))
        place(b, k * r.uniform(0.4, 1.0) * gain * (1 - 0.5 * i / count), at, r.uniform(-0.8, 0.8))


def pop(b, t0, gain=0.6, seed=11):
    """A ripe fruit bursting: a soft low-mid thump with a wet formant, then seeds scattering."""
    n = int(0.25 * SR); tt = np.arange(n) / SR; r = np.random.default_rng(seed)
    thump = np.sin(2 * np.pi * (220 + 260 * np.exp(-tt / 0.02)) * tt) * np.exp(-tt / 0.05)
    wet = filt(r.standard_normal(n), "band", (500, 1300)) * np.exp(-tt / 0.03) * 0.6
    place(b, (thump + wet) * gain, t0)
    for _ in range(18):
        at = t0 + 0.02 + r.uniform(0, 0.35); m = int(0.01 * SR)
        c = filt(r.standard_normal(m), "band", (1000, 1800)) * np.exp(-np.arange(m) / (0.002 * SR))
        place(b, c * r.uniform(0.1, 0.4) * gain, at, r.uniform(-0.8, 0.8))


def hum(b, m, t0, d, gain=0.25, rise=True):
    """A focused tone: two detuned sines and a soft octave, swelling (a beam, an orb)."""
    n = int(d * SR); tt = np.arange(n) / SR; f = midi(m)
    x = np.sin(2 * np.pi * f * tt) + np.sin(2 * np.pi * f * 1.004 * tt) + 0.4 * np.sin(2 * np.pi * 2 * f * tt)
    e = (tt / d) ** 1.5 if rise else np.exp(-tt / (d * 0.4))
    place(b, x * e * np.minimum(1, (d - tt) / 0.08) * gain, t0)


# ------------------------------------------------------------------ the heroes (element, motif); H = HIT
def M(fn): return fn


def _vaelith(b):   # Last Pyre: a low funeral horn over the pyre, embers rising
    horn(b, [(50, 0.05, 0.5), (57, HIT, 1.6)], 2000, 0.55); place(b, embers(1.8, 30, 101) * 0.5, HIT)
def _kharra(b):    # Caldera Quake: a titan's bellow and two ground slams
    roar(b, 70, 0.1, 1.2, 0.55, 0.5, 102); slam(b, HIT, 0.7); slam(b, HIT + 0.42, 0.5)
def _wick(b):      # Kindle All: small lamp chimes lighting one after another
    for i, m in enumerate((74, 78, 81, 86, 90)): place(b, bell(m, 1.4, 0.8, 0.5) * 0.3, HIT + 0.09 * i, -0.8 + 0.4 * i)
    choir_at(b, [62, 66, 69], HIT, 1.6, 0.6)
def _pyrrhus(b):   # Sunder Quake: a hammer raised and slammed twice, the earth cracking, a war horn
    slam(b, HIT, 0.5); slam(b, HIT + 0.55, 0.4); rocks(b, HIT + 0.02, 0.9, 14, 0.5, 140)
    horn(b, [(50, HIT, 0.3), (57, HIT + 0.25, 1.3)], 2600, 0.55)
def _ilsabet(b):   # Starfall: a comet whistling down, landing in sparks
    whistle(b, 0.0, HIT, 2200, 500, 0.16, -0.5); place(b, sparkle(1.6, 40, 105, tau=0.25) * 0.08, HIT)
    gliss(b, [86, 81, 78, 74], HIT, 0.07, 0.25, 0.5, 0.7, -0.7)
def _obrecht(b):   # Flue Roar: a furnace roaring up the flue
    roar(b, 55, 0.0, 1.6, 0.65, 0.8, 106); place(b, sweep_air(1.2, 200, 900, seed=107) * 0.4, 0.0)
def _vorgrim(b):   # Molten Execution: a dragon's roar into a molten blow
    roar(b, 95, 0.0, 1.0, 0.6, 0.45, 108); slam(b, HIT + 0.15, 0.6); place(b, embers(1.5, 40, 109) * 0.4, HIT + 0.2)
def _edda(b):      # Pyre of Vows: three struck iron vows leading into the blow, then her fallen company's low oath over the pyre
    for i, t in enumerate((0.06, 0.25, HIT)): place(b, bell(57 + (0, 0, 7)[i], 1.6, 0.5, 0.9) * (0.22, 0.28, 0.45)[i], t, (-0.4, 0.4, 0.0)[i])
    slam(b, HIT, 0.45); choir_at(b, [45, 52, 57, 61], HIT + 0.05, 1.9, 1.0); place(b, embers(1.8, 34, 160) * 0.4, HIT + 0.2)
def _ashmira(b):   # Ripen (Orchard Warden): a pomegranate bursting, a warm choir and a harp lift
    pop(b, HIT, 0.7); choir_at(b, [62, 66, 69, 74], HIT, 1.9, 0.9); gliss(b, [62, 66, 69, 74, 78, 81], HIT + 0.05, 0.06, 0.3)
def _ashmira_queen(b):   # Heart of the Pyre (Ember Queen): the seed-blade's cut, a fire roar and a brass call
    cuts(b, [HIT - 0.05], [0.0], 3600, 0.6, 110); roar(b, 82, HIT, 1.2, 0.45, 0.6, 111)
    horn(b, [(57, HIT, 0.25), (62, HIT + 0.2, 0.25), (69, HIT + 0.4, 1.4)], 3000, 0.5)

def _aelira(b):    # Sunken Crown: a choir heard from under the water
    x = z(len(b) / SR); choir_at(x, [64, 68, 71, 76], 0.15, 2.1, 1.3); b += filt(x, "low", 1400); bubbles(b, HIT, 1.2, 20, 0.25, 112)
def _azura(b):     # Abyssal Spear: a thrust and a deep-sea ping echoing back
    cuts(b, [HIT], [0.2], 2400, 0.5, 113)
    for i, (t0, p) in enumerate(((HIT + 0.05, 0.0), (HIT + 0.45, -0.6), (HIT + 0.85, 0.6))): place(b, bell(76, 1.2, 0.3, 0.6) * (0.5, 0.3, 0.18)[i], t0, p)
def _morvoren(b):  # Grave Tide: a low barrow hymn rising with the tide
    choir_at(b, [40, 47, 52, 55], 0.05, 2.2, 1.4, (450, 800, 2400), 0.4); place(b, sweep_air(1.4, 200, 700, seed=114) * 0.3, HIT)
def _leofric(b):   # Breach: a sea wall breaking, the wave crashing through, a horn
    slam(b, HIT, 0.45); place(b, air(1.4, 500, 2000, rise=False, seed=115) * 0.8, HIT + 0.05)
    horn(b, [(59, HIT, 0.3), (64, HIT + 0.25, 1.2)], 2600, 0.5)

def _ulfgar(b):    # Avalanche: boulders clattering down a slope, a shield-wall shout
    rocks(b, HIT - 0.1, 1.4, 40, 0.6, 141); slam(b, HIT, 0.4); roar(b, 120, HIT - 0.05, 0.7, 0.35, 0.8, 142)
def _zephyrine(b): # Thousand Winds: four cuts flying across, on Sig_Zephyrine_ThousandWinds' blows (clip time 0.383, 0.633, 0.933, 1.400 s at speed 1)
    cuts(b, [HIT, HIT + 0.25, HIT + 0.55], [-0.8, 0.8, -0.5], 3400, 0.5, 116); cuts(b, [HIT + 1.017], [0.3], 3800, 0.62, 117)
def _stormbearer(b):  # Tempest: a thunder crack and the storm howling round
    thunder(b, HIT, 0.7, 117); whistle(b, 0.1, 2.2, 520, 880, 0.14, -0.4); whistle(b, 0.3, 2.0, 700, 560, 0.1, 0.4)
def _aveline(b):   # Four Winds: a harp glissando and four gusts from four sides
    gliss(b, [67, 71, 74, 79, 83, 86], HIT - 0.1, 0.05, 0.35)
    for i, p in enumerate((-0.9, 0.9, -0.4, 0.4)): place(b, sweep_air(0.5, 400, 1400, seed=118 + i) * 0.35, HIT + 0.12 * i, p)

def _seraphine(b): # Requiem: the seventh bell tolling under a requiem choir
    tolls(b, 57, [HIT, HIT + 0.55, HIT + 1.1], 0.5, 1.4); choir_at(b, [57, 64, 69, 73], 0.1, 2.2, 1.1)
def _solenne(b):   # Saint's Light: a dawn horn and a bright choir
    horn(b, [(64, HIT, 0.3), (69, HIT + 0.25, 1.5)], 3000, 0.5); choir_at(b, [69, 73, 76], HIT, 1.8, 0.8)
def _aurex(b):     # Dawn Blade: a bright blade cut and a rising fanfare
    cuts(b, [HIT], [0.0], 3600, 0.55, 119); horn(b, [(57, HIT, 0.2), (61, HIT + 0.15, 0.2), (64, HIT + 0.3, 0.2), (69, HIT + 0.45, 1.3)], 3200, 0.5)
def _clemence(b):  # Focused Beam: a crystal tone focusing to a point, a prism flash
    hum(b, 81, 0.0, HIT + 0.02, 0.3, True); place(b, sparkle(1.4, 30, 120, tau=0.2) * 0.08, HIT)
    place(b, bell(81, 1.6, 0.8, 0.9) * 0.35, HIT); place(b, bell(88, 1.4, 0.6, 0.7) * 0.2, HIT + 0.04, 0.4)
def _hartwin(b):   # Radiant Antlers: a hunting horn call and a stag's bell
    horn(b, [(57, 0.05, 0.25), (64, 0.3, 0.2), (69, HIT, 1.3)], 2400, 0.55); place(b, bell(69, 1.8, 0.5, 1.0) * 0.3, HIT + 0.1)

def _morwenna(b):  # Drown in Dark: sinking into the abyss, a deep reversed swell and a choir going under
    x = z(len(b) / SR); choir_at(x, [45, 52, 57, 60], 0.1, 2.8, 1.2, (500, 900, 2400)); b += filt(x, "low", 1000)
    bubbles(b, HIT, 1.5, 18, 0.2, 121, 120, 300)
def _nocturne(b):  # Eclipse Strike: the light snuffed out, three dark cuts in the black
    place(b, sweep_air(HIT, 3000, 500, seed=143) * 0.5, 0.0)
    cuts(b, [HIT, HIT + 0.14, HIT + 0.28], [-0.7, 0.7, 0.0], 2600, 0.55, 122); choir_at(b, [57, 60, 64], HIT + 0.2, 2.2, 0.6, (500, 900, 2400))
def _kaelith(b):   # Eclipse Tide: a black orb humming, a dark wave
    hum(b, 69, 0.0, HIT + 0.05, 0.3, True); place(b, sweep_air(1.6, 400, 1400, seed=123) * 0.5, HIT); choir_at(b, [57, 60, 64, 69], HIT, 2.0, 0.9, (600, 1000, 2400))
def _vex(b):       # Crown of Ruin: a hollow king's choir and a crown cracking
    choir_at(b, [45, 51, 57], 0.05, 2.4, 1.2, (450, 850, 2400), 0.3); place(b, air(0.3, 600, 1800, rise=False, seed=124) * 0.7, HIT); slam(b, HIT, 0.4)
def _aldric(b):    # Eclipse Wall: twin blades left and right, a wall of shadow rising with a knight's choir
    cuts(b, [HIT, HIT + 0.08], [-0.9, 0.9], 2800, 0.45, 125); choir_at(b, [45, 52, 57, 64], HIT, 2.6, 1.0, (450, 800, 2400), 0.5)
def _ondessa(b):   # Drown the Light: a mire gurgling, a lantern going out
    bubbles(b, 0.1, 1.8, 45, 0.4, 127, 140, 380); hum(b, 69, 0.0, 1.0, 0.18, False)
def _nyssa(b):     # Deathmoth Strike: a swarm of moth wings, a strike, the moths scattering
    wings(b, 0.0, HIT + 0.05, 18, 0.8, 128); cuts(b, [HIT], [0.3], 2800, 0.45, 129); wings(b, HIT + 0.1, 1.4, 22, 0.45, 144)
def _gloam(b):     # Barrow Breaker (owner 2026-12-27: all physical): a beast's bellow, both fists into the ground, stones raining down
    roar(b, 88, 0.0, 0.55, 0.7, 1.1, 130); slam(b, HIT, 0.5); slam(b, HIT + 0.2, 0.25); rocks(b, HIT + 0.02, 1.7, 46, 0.9, 131)
    place(b, air(0.8, 500, 1800, rise=False, seed=133) * 0.9, HIT); roar(b, 74, HIT + 0.35, 1.3, 0.55, 0.55, 132)
def _vessa(b):     # Silkfall Pounce: a long silk drop, a spider's hiss and a pounce
    place(b, sweep_air(HIT, 1500, 600, seed=132) * 0.5, 0.0, -0.4); place(b, air(0.5, 3000, 4800, rise=True, seed=133) * 0.05, HIT - 0.4)
    roar(b, 180, HIT - 0.02, 0.5, 0.35, 0.7, 134); slam(b, HIT, 0.45)


HEROES = {   # id -> (element, motif)
    "vaelith": ("flame", _vaelith), "kharra": ("flame", _kharra), "wick": ("flame", _wick), "pyrrhus": ("flame", _pyrrhus),
    "ilsabet": ("flame", _ilsabet), "obrecht": ("flame", _obrecht), "vorgrim": ("flame", _vorgrim),
    "ashmira": ("flame", _ashmira), "ashmira_queen": ("flame", _ashmira_queen),
    "aelira": ("tide", _aelira), "azura": ("tide", _azura), "morvoren": ("tide", _morvoren), "leofric": ("tide", _leofric),
    "ulfgar": ("gale", _ulfgar), "zephyrine": ("gale", _zephyrine), "stormbearer": ("gale", _stormbearer), "aveline": ("gale", _aveline),
    "seraphine": ("light", _seraphine), "edda": ("light", _edda), "solenne": ("light", _solenne), "aurex": ("light", _aurex), "clemence": ("light", _clemence),
    "hartwin": ("light", _hartwin),
    "morwenna": ("shadow", _morwenna), "nocturne": ("shadow", _nocturne), "kaelith": ("shadow", _kaelith), "vex": ("shadow", _vex),
    "aldric": ("shadow", _aldric), "ondessa": ("shadow", _ondessa), "nyssa": ("shadow", _nyssa), "gloam": ("shadow", _gloam),
    "vessa": ("shadow", _vessa),
}
# Transformations (Mythical form changes): the sound plays as the form burst starts (CharacterView, with SkillFx.FormBurst)
# and blooms on the transformation clip's own burst. Sig_Ashmira_Ignite bursts 0.40 s in (frame 12 at 30 fps, speed 1; action-sets session, #168).
TRANSFORM_BURST = {"ashmira": 0.40}


def _transform_ashmira():
    """Orchard Warden to Ember Queen: embers gathering and a rising rush into the burst, then a fire bloom with a short
    choir and brass chord in D and bells, embers in the tail (1.8 s)."""
    T = TRANSFORM_BURST["ashmira"]; b = z(1.8)
    place(b, embers(T, 60, 151) * 0.6, 0.0)
    place(b, sweep_air(T + 0.02, 300, 2600, seed=152) * 0.55, 0.0)
    place(b, air(0.35, 300, 1500, rise=False, seed=153) * 0.8, T)          # the whoomp
    place(b, boom(1.0, 60, 2.0) * 0.25, T)
    choir_at(b, [62, 66, 69, 74], T, 1.3, 0.9, attack=0.05)
    horn(b, [(50, T, 1.0), (57, T, 1.0), (62, T, 1.0)], 3200, 0.4)
    for i, m in enumerate((78, 81, 86)): place(b, bell(m, 1.1, 0.8, 0.6) * 0.18, T + 0.04 + 0.05 * i, -0.5 + 0.5 * i)
    place(b, embers(1.2, 22, 154) * 0.4, T + 0.1)
    b = reverb(b, 1.3, 0.35, seed=155)
    return U.finish(filt(b, "high", 90))


TRANSFORMS = {"ashmira": _transform_ashmira}

PLAIN = {"gloam": 0.12}   # physical heroes (Core Blows): their element's magic stays far under the blow
MOTIF_DB = -1.5   # the motif's loudest 400 ms relative to the element signature's, before the final level


def build(hero):
    el, motif = HEROES[hero]
    base = BASE[el]()
    m = z(LEN[el]); motif(m)
    m = reverb(m, 1.4 if el != "shadow" else 2.0, 0.35, seed=zlib.crc32(hero.encode()) % 1000)   # a stable seed: Python's hash() changes every run (L278)
    m = filt(m, "high", 90)
    g = 10 ** ((loudest(base, SR) + MOTIF_DB - loudest(m, SR)) / 20)
    x = base * PLAIN.get(hero, 0.85) + m * g
    return U.finish(x)


def write_checked(y, path, target=-11.0):
    for _ in range(8):
        sf.write(path, y, SR, format="OGG", subtype="VORBIS", compression_level=0.15)
        d, _sr = sf.read(path, dtype="float64", always_2d=True)
        lz, tp = loudest(d, SR), true_peak(d, SR)
        if tp > -1.0: y = y * 10 ** ((-1.3 - tp) / 20); continue
        if abs(lz - target) > 0.5: y = y * 10 ** ((target - lz) / 20); continue
        return d
    return d


# ------------------------------------------------------------------ uniqueness
def features(x, sr, sec=2.4):
    """Log energy in 20 log-spaced bands (100 Hz - 10 kHz) per 100 ms over the first 2.4 s, level removed (dB)."""
    m = x.mean(axis=1)[:int(sec * sr)]; m = np.pad(m, (0, max(0, int(sec * sr) - len(m))))
    edges = np.geomspace(100, 10000, 21); hop = int(0.1 * sr); out = []
    for s in range(0, len(m) - hop + 1, hop):
        X = np.abs(np.fft.rfft(m[s:s + hop] * np.hanning(hop))) ** 2; f = np.fft.rfftfreq(hop, 1 / sr)
        out.append([10 * np.log10(X[(f >= a) & (f < c)].sum() + 1e-10) for a, c in zip(edges[:-1], edges[1:])])
    F = np.array(out); return np.maximum(F - F.max(), -60)   # 60 dB floor under the loudest cell


def dist(a, b): return float(np.sqrt(np.mean((a - b) ** 2)))


def table(audio_dir, csv_path):
    from summon_clips import phone_speaker
    feats, rows, el_phone = {}, [], {}
    for el in BASE:
        d, sr = sf.read(os.path.join(audio_dir, f"sfx_ult_{el}.ogg"), dtype="float64", always_2d=True)
        feats["el:" + el] = features(d, sr); el_phone[el] = loudest(phone_speaker(d), sr)
    data = {}
    for h in HEROES:
        p = os.path.join(audio_dir, f"sfx_ult_{h}.ogg"); raw = open(p, "rb").read()
        d, sr = sf.read(p, dtype="float64", always_2d=True)
        feats[h] = features(d, sr); data[h] = (raw, d, sr)
    out = ["file,bytes,sha256,ch,dur_s,element,loud400,tp_dbtp,clang_db,phone_loud400,element_phone_loud400,from_element_db,nearest,nearest_db"]
    for h, (raw, d, sr) in data.items():
        el = HEROES[h][0]; hh, _r, _t = harshness(d, sr)
        others = [(dist(feats[h], feats[o]), o) for o in HEROES if o != h]
        nd, no = min(others)
        out.append(f"sfx_ult_{h}.ogg,{len(raw)},{hashlib.sha256(raw).hexdigest()},{d.shape[1]},{len(d) / sr:.3f},{el},{loudest(d, sr):.2f},"
                   f"{true_peak(d, sr):.2f},{hh:.1f},{loudest(phone_speaker(d), sr):.2f},{el_phone[el]:.2f},{dist(feats[h], feats['el:' + el]):.2f},{no},{nd:.2f}")
    with open(csv_path, "w", newline="\n") as fh: fh.write("\n".join(out) + "\n")
    print("\n".join(out))
    els = [k for k in feats if k.startswith("el:")]
    print("element-to-element nearest:", min(dist(feats[a], feats[b]) for a in els for b in els if a < b))


def main():
    if len(sys.argv) > 1 and sys.argv[1] == "table":
        return table(sys.argv[2] if len(sys.argv) > 2 else OUT, sys.argv[3] if len(sys.argv) > 3 else os.path.join(HERE, "hero-ult-measurements.csv"))
    if len(sys.argv) > 1 and sys.argv[1] == "transforms":
        out = sys.argv[2] if len(sys.argv) > 2 else OUT
        for h, fn in TRANSFORMS.items():
            p = os.path.join(out, f"sfx_transform_{h}.ogg"); d = write_checked(fn(), p)
            hh, _r, _t = harshness(d, SR)
            print(f"transform {h}: {len(d) / SR:4.2f}s loudest {loudest(d, SR):6.2f}  tp {true_peak(d, SR):5.2f}  clang {hh:6.1f}")
        return
    out = sys.argv[1] if len(sys.argv) > 1 and sys.argv[1] not in HEROES else OUT
    names = [a for a in sys.argv[1:] if a in HEROES] or list(HEROES)
    os.makedirs(out, exist_ok=True)
    for h in names:
        p = os.path.join(out, f"sfx_ult_{h}.ogg")
        d = write_checked(build(h), p)
        hh, ring, _t = harshness(d, SR)
        print(f"{h:14s} {len(d) / SR:4.2f}s loudest {loudest(d, SR):6.2f}  tp {true_peak(d, SR):5.2f}  clang {hh:6.1f}  {os.path.getsize(p) / 1024:5.1f} KB")


if __name__ == "__main__":
    main()
