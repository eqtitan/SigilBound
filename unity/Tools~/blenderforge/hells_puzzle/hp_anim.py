"""Hell's Puzzle unfold clip as pure functions of time (seconds), shared by the builder (keys) and the previews.
Beat grid: hells_puzzle/phases_timing.md (design A). Plate order: 0 top (eye), 1-5 upper ring (1 = front-top, then
round), 6-10 lower ring, 11 bottom."""
import math
FPS, LENGTH = 60, 1.5
OUT = 0.030          # slide distance on the face normal at full bloom (m)
TILT3, TILT4 = 35.0, 55.0

def clamp(x, a=0.0, b=1.0): return a if x < a else b if x > b else x
def ease_out(u): u = clamp(u); return 1 - (1 - u) ** 3
def ease_in(u): u = clamp(u); return u * u
def smooth(u): u = clamp(u); return u * u * (3 - 2 * u)
def back_out(u, s=1.6):   # small overshoot, settles at 1
    u = clamp(u); u -= 1; return 1 + (s + 1) * u ** 3 + s * u ** 2

def lerp(a, b, u): return a + (b - a) * u

def open_start(i):
    """When plate i starts opening and with which tilt target (phase 3 = upper ring, phase 4 = the other 7)."""
    if 1 <= i <= 5: return 0.35 + 0.03 * (i - 1), 3
    rest = [6, 7, 8, 9, 10, 11, 0]
    return 0.55 + 0.02 * rest.index(i), 4

def close_start(i):
    """Snap shut 1.05-1.12: one ripple, top first, bottom last, each plate slams in 0.03 s."""
    order = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11]
    return 1.05 + 0.04 * order.index(i) / 11

def plate(i, t):
    """(slide metres along the face normal, tilt degrees) of plate i at time t."""
    d, tilt = 0.0, 0.0
    if i == 1 and 0.20 <= t:   # awakening tell: front-top plate out 20%
        d = 0.2 * OUT * ease_out((t - 0.20) / 0.10)
    s, ph = open_start(i)
    if t >= s:
        u = (t - s) / 0.12
        d0 = 0.2 * OUT if i == 1 else 0.0
        d = lerp(d0, OUT, back_out(u))
        tilt = (TILT3 if ph == 3 else TILT4) * ease_out(u)
    if ph == 3 and t >= 0.55:   # upper ring keeps going to the full-bloom seed-head angle
        tilt = lerp(TILT3, TILT4, smooth((t - 0.55) / 0.15))
    c = close_start(i)
    if t >= c:
        u = ease_in((t - c) / 0.03)
        d, tilt = lerp(d, 0.0, u), lerp(tilt, 0.0, u)
    return d, tilt

def lid(t):
    """Eye lid opening angle in degrees (0 = shut, half-lidded look): snaps open 0.20-0.25 (3 frames), shuts 1.30-1.40."""
    if t < 0.20: return 0.0
    if t < 0.25: return 80.0 * ease_out((t - 0.20) / 0.05)
    if t < 1.30: return 80.0
    return 80.0 * (1 - smooth((t - 1.30) / 0.10))

def shiver(t):
    """Small body rotation (degrees about the hanging axis): anticipation at 0.10, recoil after the snap at 1.12."""
    a = 0.0
    if 0.08 <= t <= 0.16: a += 2.0 * math.sin((t - 0.08) / 0.08 * 2 * math.pi)
    if 1.11 <= t <= 1.22: a += 3.0 * math.exp(-(t - 1.11) * 30) * math.sin((t - 1.11) / 0.11 * 3 * math.pi)
    return a

def glow(t):
    """Emissive multiplier of the seams, core and iris (hp_glow bone scale): dormant 0.10, awake 1.0, bloom peak 1.6
    at 0.75, held to 0.80, 1.2 while the chains bind, the price wisp lifts it back to 1.0 at 1.30, spent 0.15."""
    if t < 0.15: return 0.10
    if t < 0.35: return lerp(0.10, 1.0, ease_in((t - 0.15) / 0.20))
    if t < 0.55: return 1.0
    if t < 0.75: return lerp(1.0, 1.6, smooth((t - 0.55) / 0.20))
    if t < 0.80: return 1.6
    if t < 1.00: return lerp(1.6, 1.2, smooth((t - 0.80) / 0.20))
    if t < 1.12: return lerp(1.2, 0.5, smooth((t - 1.00) / 0.12))
    if t < 1.15: return 0.5
    if t < 1.30: return lerp(0.5, 1.0, smooth((t - 1.15) / 0.15))
    return lerp(1.0, 0.15, smooth((t - 1.30) / 0.20))
