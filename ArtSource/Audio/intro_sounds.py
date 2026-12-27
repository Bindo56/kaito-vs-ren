"""Builds the sounds of the two match entrances and mixes them on the entrances' clock.

    python intro_sounds.py <folder for the game's clips> [<folder for the two mixes>]

Recordings come from Sources/ (all CC0, listed in ArtSource/CREDITS.md); drums, plucked strings, breath, fire and water rumble are made here.
Every clip starts at the moment its cue names, apart from those with a wind-up: LEAD holds the seconds before their hit.
The cue lists at the end are the ones of WalkInIntro.cs and KicksIntro.cs: frame, clip, volume, side (-1 left, 1 right, for Kaito on the left).
"""
import os
import sys
import numpy as np
import soundfile as sf
from scipy.signal import butter, fftconvolve, resample_poly, sosfilt

SR = 48000
FPS = 60.0
HERE = os.path.dirname(os.path.abspath(__file__))
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- tools
def seconds(n):
    return np.arange(int(n * SR)) / SR


def db(v):
    return 10 ** (v / 20)


def band(x, low=None, high=None, order=2):
    if low:
        x = sosfilt(butter(order, low, "high", fs=SR, output="sos"), x, axis=0)
    if high:
        x = sosfilt(butter(order, high, "low", fs=SR, output="sos"), x, axis=0)
    return x


def peak(x, level=1.0):
    return x * (level / max(np.abs(x).max(), 1e-9))


def pitched(x, ratio):
    """Played faster (higher and shorter) or slower."""
    n = int(len(x) / ratio)
    return np.interp(np.arange(n) * ratio, np.arange(len(x)), x)


def recording(name, start=0.0, length=None, pitch=1.0, low=None, high=None):
    x, rate = sf.read(os.path.join(HERE, "Sources", name), always_2d=True)
    x = x.mean(1)
    if rate != SR:
        g = np.gcd(rate, SR)
        x = resample_poly(x, SR // g, rate // g)
    x = x[int(start * SR):]
    if length:
        x = x[:int(length * SR)]
    return peak(fade(band(pitched(x, pitch), low, high), 0.001, 0.012))


def fade(x, into=0.002, out=0.02):
    x = x.copy()
    a, b = max(int(into * SR), 1), max(int(out * SR), 1)
    shape = (lambda v: v) if x.ndim == 1 else (lambda v: v[:, None])
    if into:
        x[:a] *= shape(np.linspace(0, 1, len(x[:a])))
    x[-b:] *= shape(np.linspace(1, 0, len(x[-b:])) ** 1.5)
    return x


def curve(t, *points):
    return np.interp(t, [p[0] for p in points], [p[1] for p in points])


def layers(*parts):
    """Each part is (start in seconds, level in dB, sound)."""
    stereo = any(p[2].ndim == 2 for p in parts)
    n = max(int(a * SR) + len(x) for a, _, x in parts)
    out = np.zeros((n, 2) if stereo else n)
    for a, level, x in parts:
        if stereo and x.ndim == 1:
            x = np.stack([x, x], 1)
        i = int(a * SR)
        out[i:i + len(x)] += x * db(level)
    return out


def noise(n):
    return rng.standard_normal(int(n * SR))


def swept(x, freq, width=0.5):
    """Noise through a band that moves with freq (one value a sample): a state variable filter."""
    f = 2 * np.sin(np.pi * np.minimum(freq, SR / 7) / SR)
    lp = bp = 0.0
    out = np.empty(len(x))
    for i in range(len(x)):
        lp += f[i] * bp
        hp = x[i] - lp - width * bp
        bp += f[i] * hp
        out[i] = bp
    return out


def room(x, wet=0.25, tail=1.1, dark=3800, width=0.8, seed=3):
    """The street around a sound: a few walls, then a soft tail. Mono in, stereo out."""
    r = np.random.default_rng(seed)
    t = seconds(tail)
    ends = []
    for _ in range(2):
        ir = r.standard_normal(len(t)) * 10 ** (-3 * t / tail) * np.minimum(t / 0.03, 1)
        ir = band(ir, 180, dark)
        for at, g in ((0.019, 5), (0.031, 4), (0.047, 3), (0.071, 2.4)):
            ir[int((at + r.uniform(0, 0.004)) * SR)] += g * r.choice((-1, 1))
        ends.append(ir / np.sqrt((ir ** 2).sum()))
    mid = (ends[0] + ends[1]) / 2
    x2 = np.concatenate([x, np.zeros(len(t) - 1)])
    sides = [fftconvolve(x, width * e + (1 - width) * mid)[:len(x2)] for e in ends]
    return fade(np.stack([x2 + wet * s * 1.4 for s in sides], 1), 0, 0.15)


# ---------------------------------------------------------------- instruments
def drum(pitch=62, length=1.6, skin=0.5, drop=0.45, decay=0.42):
    """A big barrel drum: the skin's tones, tighter at the hit, and the stick."""
    t = seconds(length)
    out = np.zeros(len(t))
    for ratio, level, ring in ((1, 1, 1), (1.59, 0.42, 0.55), (2.14, 0.26, 0.4), (2.65, 0.14, 0.3), (3.16, 0.08, 0.22)):
        f = pitch * ratio * (1 + drop * np.exp(-t / 0.035))
        out += level * np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / (decay * ring))
    stick = band(noise(length), 350, 2600) * np.exp(-t / 0.014) * skin
    thud = band(noise(length), None, 220) * np.exp(-t / 0.05) * 2.2 * skin
    return peak(np.tanh(1.5 * (out + stick + thud)))


def rim(pitch=520, length=0.35):
    t = seconds(length)
    x = sum(a * np.sin(2 * np.pi * pitch * r * t) * np.exp(-t / d) for r, a, d in ((1, 1, .035), (2.71, .6, .02), (5.1, .3, .01)))
    return peak(x + 0.5 * band(noise(length), 1800, 7000) * np.exp(-t / 0.006))


def string(pitch, length=2.4, bright=0.5, bite=0.3, damp=0.9965, bend=0.0):
    """A plucked string (koto when long and round, shamisen when short with a hard edge)."""
    n = int(length * SR)
    period = SR / pitch
    size = int(period)
    burst = np.random.default_rng(int(pitch * 10)).uniform(-1, 1, size)
    burst = np.convolve(np.concatenate([burst, burst]), np.ones(3) / 3, "same")[:size] * (1 - bright) + burst * bright
    line = np.zeros(n + size + 2)
    line[:size] = burst
    for a in range(size + 1, n, size - 1):                    # one period at a time: each is the last one, softened
        b = min(a + size - 1, n)
        i = np.arange(a, b)
        line[a:b] = damp * (0.5 * line[i - size] + 0.5 * line[i - size - 1])
    x = line[:n]
    tune = (SR / (size + 0.5)) / pitch
    t = seconds(length)[:n]
    at = np.cumsum((1 + bend * np.exp(-t / 0.05)) / tune)
    x = np.interp(at, np.arange(n), x, right=0)
    pick = band(noise(length)[:n], 900, 5200) * np.exp(-t / 0.005) * bite
    body = band(x, 90, 380) * 0.5
    return peak(fade(x + body + pick, 0.0005, 0.25))


def bowed(name, start, length, ratio, high=1800):
    x = recording(name, start, length * ratio, ratio, 40, high)
    return fade(x, 0.7, 0.7)


D3, EB3, G3, A3, BB3, D4, EB4, G4, A4 = (146.8 * 2 ** (n / 12) for n in (0, 1, 5, 7, 8, 12, 13, 17, 19))


# ---------------------------------------------------------------- foley
def step(i, weight=0.0):
    """A bare foot on asphalt: the heel, then the sole laid down."""
    heel = recording(f"footstep_carpet_00{i % 4}.ogg", pitch=0.80 + 0.05 * (i % 3))
    body = recording(f"impact_soft_medium_00{i % 4}.ogg", pitch=0.85 + 0.04 * (i % 2), high=260)
    sole = recording(f"footstep_grass_00{i % 4}.ogg", pitch=0.92 + 0.04 * (i % 3), low=500, high=5200)
    grit = recording("rock_falling_04.ogg", pitch=0.7 + 0.06 * i, low=1500, high=6500)
    return peak(room(layers((0, -3, heel), (0, -5 + weight, body), (0.045, -9, sole), (0.05, -31, grit)), 0.16, 0.5, 3000).mean(1))


def cloth(name, pitch=1.0, length=None, low=220):
    return peak(recording(name, 0, length, pitch, low, 7500))


def breath(length, inward, seed):
    t = seconds(length)
    x = np.random.default_rng(seed).standard_normal(len(t))
    shape = np.sin(np.pi * np.clip(t / length, 0, 1) ** (0.8 if inward else 0.5)) ** 1.6
    parts = ((620, 380, 0.5), (1750, 900, 1.0), (3300, 1400, 0.7)) if inward else ((480, 300, 1.0), (1250, 600, 0.8), (2700, 1100, 0.35))
    return peak(sum(g * band(x, c - w / 2, c + w / 2, 1) for c, w, g in parts) * shape)


def whoosh(length, at, low, top, seed=1, sharp=2.0, width=0.7):
    """Air: rises to `at` (share of the length), brightest there."""
    t = np.linspace(0, 1, int(length * SR))
    shape = np.where(t < at, (t / at) ** sharp, ((1 - t) / (1 - at)) ** (sharp * 0.8))
    x = np.random.default_rng(seed).standard_normal(len(t))
    return peak(swept(x, low + (top - low) * shape, width) * shape)


def flames(length, shape, seed=5, crackle=0.5):
    """Fire: a rough low roar that flutters, air above it and sparks. shape: loudness over the length, 0 to 1."""
    r = np.random.default_rng(seed)
    t = seconds(length)
    flutter = 0.65 + 0.5 * peak(band(r.standard_normal(len(t)), 5, 17)) + 0.2 * np.sin(2 * np.pi * 11 * t + 2 * np.sin(5 * t))
    roar = peak(band(np.cumsum(r.standard_normal(len(t))) * 0.02, 55, 420)) * flutter
    air = peak(band(r.standard_normal(len(t)), 700, 3400, 1)) * flutter ** 2 * 0.28
    sparks = np.zeros(len(t))
    for i in r.integers(0, max(len(t) - 900, 1), int(length * 34)):
        d = r.integers(50, 420)
        sparks[i:i + d] += r.uniform(0.1, 1) ** 2 * r.standard_normal(d) * np.exp(-np.arange(d) / (d / 5))
    return peak((np.tanh(2.2 * roar) + air + crackle * band(sparks, 1400, 9000)) * shape)


def surf(length, shape, seed=6):
    """Heavy water: a low rush under recorded water."""
    r = np.random.default_rng(seed)
    t = seconds(length)
    rush = peak(band(r.standard_normal(len(t)), 90, 700, 1)) * (0.75 + 0.35 * peak(band(r.standard_normal(len(t)), 1.5, 7)))
    wet = np.resize(recording("water_loop_03.ogg", 0, None, 0.62, 150, 7000), len(t))
    return peak((0.8 * rush + 0.9 * wet) * shape)


def droplet(pitch=1.0):
    """A drop into still water: the tap on the surface, then the bubble under it, its note rising as it closes."""
    t = seconds(0.45 / pitch)
    f = pitch * (640 + 760 * (1 - np.exp(-np.maximum(t - 0.012, 0) / 0.05)))
    note = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-np.maximum(t - 0.012, 0) / (0.055 / pitch)) * np.minimum(t / 0.012, 1)
    second = np.interp(t - 0.085 / pitch, t, note, left=0) * 0.35
    tap = band(np.random.default_rng(9).standard_normal(len(t)), 1500, 7000) * np.exp(-t / 0.003) * 0.18
    return peak(note + second + tap)


def paint(pitch=1.0):
    return layers((0, 0, recording("splash_08.ogg", pitch=0.62 * pitch, low=160, high=7500)), (0.02, -5, recording("splash_02.ogg", pitch=0.55 * pitch, low=120, high=6000)))


def brush(length, seed):
    """The picture is painted over: a wide wet brush across it, left to right."""
    t = np.linspace(0, 1, int(length * SR))
    shape = np.sin(np.pi * t ** 0.75) ** 1.3
    r = np.random.default_rng(seed)
    bristles = band(r.standard_normal(len(t)), 900, 6500, 1) * (0.55 + 0.45 * peak(band(r.standard_normal(len(t)), 25, 90)))
    air = whoosh(length, 0.45, 160, 1500, seed + 1, 1.4)
    wet = np.resize(recording("splash_11.ogg", pitch=0.75, low=300, high=6500), len(t))
    x = peak(peak(bristles * shape) * 0.55 + air + wet * shape * 0.35)
    left = np.cos(np.pi / 2 * (0.15 + 0.7 * t)), np.sin(np.pi / 2 * (0.15 + 0.7 * t))
    return np.stack([x * left[0], x * left[1]], 1)


def low_hit(length=1.8, top=88, end=36):
    t = seconds(length)
    return peak(np.sin(2 * np.pi * np.cumsum(end + (top - end) * np.exp(-t / 0.09)) / SR) * np.exp(-t / (length / 4)))


LEAD = {"FireKick": 0.46, "HeadbandSnap": 0.16, "KickSwing": 0.24, "HairSweep": 0.22, "SleeveWhip": 0.12, "FistSwing": 0.16, "Wipe": 0.30, "PushOff": 0.05}


def build():
    out = {}
    for i in range(4):
        out[f"Step{i + 1}"] = step(i)
    out["StepStance"] = layers((0, 0, step(1, 5)), (0.03, -13, recording("impact_soft_medium_001.ogg", high=200)), (0.0, -14, cloth("cloth_3.ogg")))
    out["Cloth1"] = cloth("cloth_1.ogg", 1.0)
    out["Cloth2"] = cloth("cloth_2.ogg", 0.92)
    out["Cloth3"] = cloth("cloth_4.ogg", 0.85)
    # The fist in the open palm: skin first, the bones after it.
    skin = recording("slap.wav", 0, 0.22, 0.80, 180, 5200)
    out["FistInPalm"] = room(layers((0, -3, skin), (0, -2, recording("impact_punch_medium_001.ogg", 0.015, None, 0.9)), (0.002, -7, recording("impact_soft_heavy_001.ogg", 0, 0.25, 1.2))), 0.22, 0.7).mean(1)
    out["PalmMeet"] = room(layers((0, -4, recording("impact_punch_medium_000.ogg", 0.01, None, 0.85, None, 1900)), (0.0, -14, skin), (0, -10, cloth("cloth_2.ogg", 1.1))), 0.2, 0.6).mean(1)
    out["HeadbandPull"] = layers((0, -2, cloth("cloth_belt_2.ogg", 0.85, None, 300)), (0.03, -4, recording("creak_leather.ogg", 0, None, 0.8, 200, 4000)), (0, -5, cloth("cloth_1.ogg", 1.1)))
    out["HeadbandSnap"] = room(layers((0, 0, recording("cloth_snap.wav", 0, 0.3, 0.9, 250, 7000)), (0, -7, cloth("cloth_2.ogg", 1.35)), (0, -9, recording("impact_punch_medium_003.ogg", 0.02, 0.12, 1.3))), 0.2, 0.6).mean(1)
    out["HairSweep"] = layers((0, 0, whoosh(0.62, 0.36, 350, 1900, 11, 1.5)), (0.06, -5, cloth("cloth_4.ogg", 0.8, None, 700)))
    out["SleeveWhip"] = layers((0, 0, whoosh(0.30, 0.4, 300, 1700, 12)), (0.05, -6, cloth("cloth_2.ogg", 1.25)))
    out["FistSwing"] = layers((0, 0, whoosh(0.34, 0.47, 180, 1300, 13)), (0.02, -8, cloth("cloth_1.ogg", 1.2)))
    out["BreathIn"] = breath(0.95, True, 21)
    out["BreathOut"] = breath(1.25, False, 22)
    out["BreathSharp"] = breath(0.42, True, 23)

    boom = drum(52, 2.4, 0.55, 0.6, 0.55)
    out["FistsMeet"] = room(layers((0, -1, boom), (0, -4, recording("impact_punch_heavy_002.ogg", 0.012, None, 0.85)), (0, -6, skin), (0, -5, low_hit()), (0.015, -8, paint(0.9)),
                                   (0.0, -13, recording("spell_fire_06.ogg", 0, None, 0.8, 150))), 0.42, 1.7, 3200)
    out["CardKaito"] = room(layers(*[(0.105 * i, l, string(p, 2.6, 0.35, 0.22, 0.9972)) for i, (p, l) in enumerate(((D3, -2), (A3, -4), (D4, -4), (EB4, -7)))], (0, -9, drum(70, 0.9, 0.3))), 0.34, 1.6, 4200)
    out["CardRen"] = room(layers(*[(a, l, string(p, 1.0, 0.85, 0.75, 0.990, 0.05)) for a, p, l in ((0, D3, -1), (0.10, D3, -6), (0.205, G3, -3), (0.31, A3, -2), (0.415, G3, -7))], (0, -7, drum(78, 0.8, 0.5)), (0.31, -13, rim())), 0.24, 1.0, 4600)
    out["Versus"] = room(layers((0, -1, drum(48, 2.6, 0.6, 0.7, 0.6)), (0.0, -4, drum(74, 1.4, 0.7)), (0, -5, low_hit(2.0)), (0, -9, recording("gong_01.ogg", 0, None, 0.42, 120, 5200)), (0, -13, recording("crash.wav", 0, 2.6, 0.9, 500)),
                                (0.005, -8, paint(1.1)), (0, -8, string(D3 / 2, 2.0, 0.8, 0.6, 0.994)), (0, -10, string(A3 / 2, 2.0, 0.8, 0.4, 0.994))), 0.36, 1.7, 4000)
    t = seconds(1.05)
    out["StormWater"] = fade(layers((0, 0, surf(1.05, curve(t, (0, 0), (0.28, 0.75), (0.7, 1), (1.05, 0.2)))), (0.05, -7, recording("splash_07.ogg", pitch=0.6, low=150, high=7000))), 0.01, 0.2)
    out["StormFire"] = fade(layers((0, 0, flames(1.05, curve(t, (0, 0), (0.12, 0.9), (0.6, 1), (1.05, 0.2)))), (0, -7, recording("spell_fire_04.ogg", pitch=0.8, low=120))), 0.01, 0.2)
    out["Wipe"] = brush(0.75, 31)

    # The second entrance.
    drop = droplet(0.86)
    out["WaterDrop"] = room(drop, 0.75, 2.6, 5200)
    out["WaterDropLow"] = room(droplet(0.62), 0.75, 2.6, 4200)
    out["NeckRoll"] = layers((0, 0, cloth("cloth_3.ogg", 0.85)), (0.27, -9, recording("wood_crack.ogg", 0, 0.05, 1.5, 700, 4500)), (0.33, -14, recording("wood_crack.ogg", 0, 0.05, 1.8, 900, 5000)))
    t = seconds(1.55)
    out["FireKick"] = room(layers((0, -2, flames(1.55, curve(t, (0, 0), (0.14, 0.10), (0.36, 0.85), (0.46, 1), (0.8, 0.45), (1.55, 0)), 8, 0.7)), (0.10, -3, whoosh(0.62, 0.5, 130, 1500, 14, 2.2)),
                                  (0.30, -7, recording("spell_fire_03.ogg", 0.05, None, 0.85, 120)), (0.40, -5, drum(56, 1.6, 0.35, 0.5))), 0.26, 1.3, 3600)
    out["FootLands"] = room(layers((0, 0, step(2, 6)), (0, -6, recording("impact_soft_heavy_003.ogg", 0, None, 0.9)), (0, -12, cloth("cloth_1.ogg"))), 0.2, 0.7).mean(1)
    out["EyesOpen"] = room(layers((0, -2, low_hit(1.5, 70, 41)), (0, -4, droplet(0.5)), (0.0, -8, string(D4, 2.2, 0.3, 0.1, 0.9975)), (0.0, -12, string(EB4, 2.2, 0.3, 0.1, 0.9975))), 0.6, 2.2, 4600)
    t = seconds(1.75)
    out["WaterRises"] = room(layers((0, 0, surf(1.75, curve(t, (0, 0), (0.35, 0.25), (0.75, 0.75), (1.05, 1), (1.30, 0.75), (1.75, 0)), 16)), (0.42, -5, recording("splash_01.ogg", pitch=0.5, low=130, high=7000)),
                                    (0.62, -4, recording("splash_05.ogg", pitch=0.55, low=130, high=7000)), (0.62, -8, drum(58, 1.2, 0.2)), (0.95, -8, recording("splash_07.ogg", pitch=0.7, low=200, high=7500))), 0.25, 1.4, 4500)
    t = seconds(0.95)
    out["WaterRing"] = surf(0.95, curve(t, (0, 0), (0.15, 0.9), (0.7, 0.8), (0.95, 0)), 17)
    out["Embers"] = flames(0.95, curve(t, (0, 0), (0.1, 0.9), (0.7, 0.8), (0.95, 0)), 18, 1.0)
    out["KickSwing"] = layers((0, 0, whoosh(0.40, 0.6, 140, 1700, 15, 2.6)), (0.08, -8, cloth("cloth_1.ogg", 1.3)))
    crack = recording("impact_wood_heavy_003.ogg", 0, None, 0.8, 120, 3200)
    out["KicksMeet"] = room(layers((0, 0, drum(46, 2.6, 0.7, 0.8, 0.6)), (0, -1, recording("impact_punch_heavy_000.ogg", 0.02, None, 0.75)), (0, -5, crack), (0, -6, skin), (0, -4, low_hit(2.2, 110, 34)),
                                   (0.01, -7, paint(1.0)), (0.01, -7, recording("spell_fire_04.ogg", 0.15, None, 0.8, 150)), (0, -11, recording("gong_01.ogg", 0, None, 0.5, 200, 4500))), 0.42, 1.9, 3400)
    out["PushOff"] = room(layers((0, -2, whoosh(0.36, 0.2, 140, 1200, 19, 1.6)), (0.05, -3, recording("impact_punch_heavy_001.ogg", 0.01, None, 0.8))), 0.2, 0.7).mean(1)
    t = seconds(0.72)
    slide = np.concatenate([recording("saw_scrape_02.wav", 0.5, 0.72 * 0.55, 0.55, 250, 3800), np.zeros(SR)])[:len(t)]
    grit = band(np.random.default_rng(41).standard_normal(len(t)), 500, 3600, 1) * (0.5 + 0.5 * np.random.default_rng(42).random(len(t)))
    shape = curve(t, (0, 0.5), (0.04, 1), (0.25, 0.6), (0.72, 0))
    out["Slide"] = fade(layers((0, -2, peak(grit * shape)), (0, -8, slide * shape), (0, -3, recording("footstep_carpet_001.ogg", pitch=0.7)), (0.0, -8, recording("rock_falling_01.ogg", pitch=0.85, low=500, high=5000))), 0.001, 0.08)
    out["BedWalkIn"] = bed_walk_in()
    out["BedKicks"] = bed_kicks()
    return out


# ---------------------------------------------------------------- the beds: ambience and score, one long clip for each entrance
def bed(length):
    return np.zeros((int(length * SR), 2))


def put(b, at, level, x, side=0.0):
    i = int(at * SR)
    if i >= len(b):
        return
    if x.ndim == 1:
        a = (side + 1) * np.pi / 4
        x = np.stack([x * np.cos(a), x * np.sin(a)], 1) * 1.2
    x = x[:len(b) - i]
    b[i:i + len(x)] += x * db(level)


def air(length, seed, low=120, high=900):
    """Wind down the street, wide and slow."""
    t = seconds(length)
    ends = []
    for s in (seed, seed + 1):
        r = np.random.default_rng(s)
        x = r.standard_normal(len(t))
        gust = np.interp(t, np.arange(0, length + 2, 1.1), r.uniform(0.35, 1, len(np.arange(0, length + 2, 1.1))))
        ends.append(peak(band(x, low, high, 1) * gust))
    return np.stack(ends, 1)


# The walk sets the pulse: a step every 38 frames. After it the beats are spread evenly up to the fists.
PULSE = [0, 38, 76, 114, 152, 190] + [190 + 346 / 9 * i for i in range(1, 9)]


def bed_walk_in():
    length, bump = 11.35, 536 / FPS
    b = bed(length)
    put(b, 0, -29, air(length, 51))
    city = recording("city_hum.ogg", 0, 7.0, 0.7, 60, 900)
    for k in range(3):
        put(b, k * 4.6, -31, fade(city[:int(5.6 * SR)], 0.9, 0.9), (-0.3, 0.3, 0)[k])
    put(b, 0.0, -15, bowed("cello_C2.wav", 6, 5.4, 2 ** (2 / 12)), -0.15)
    put(b, 4.55, -15, bowed("cello_G2.wav", 5, 2.7, 1.0), -0.15)
    put(b, 6.5, -14, bowed("cello_C2.wav", 12, 2.35, 2 ** (2 / 12)), -0.15)
    put(b, 7.4, -17, fade(recording("cello_A3.wav", 5, 1.5, 1.0, 100, 3000), 0.6, 0.12), 0.2)
    soft, small, tick = room(drum(64, 1.3, 0.25), 0.3, 1.2, 2600), room(drum(96, 0.7, 0.45, 0.3, 0.2), 0.25, 0.9), room(rim(), 0.3, 0.9)
    for i, f in enumerate(PULSE):
        lift = 1.0 * max(i - 9, 0)
        put(b, f / FPS, -12 + lift + (1.5 if i % 4 == 0 else 0), soft)
        gap = 38.4 / FPS
        if i >= 2:
            put(b, f / FPS + gap / 2, -21 + lift, small, 0.25)
        if i >= 5:
            put(b, f / FPS + gap * 0.75, -27 + lift, tick, -0.3)
        if i >= 11:
            put(b, f / FPS + gap * 0.25, -25 + lift, small, -0.2)
    # Holds its breath just before the fists meet; they answer with the drum.
    t = np.arange(len(b)) / SR
    b *= curve(t, (0, 0), (0.25, 1), (bump - 0.30, 1), (bump - 0.12, 0.10), (bump + 0.25, 0.10), (bump + 0.6, 1))[:, None]
    put(b, bump + 0.45, -14, fade(recording("cello_D3.wav", 9, 2.0, 1.0, 60, 2600), 0.5, 0.2), 0.1)
    for f, level in ((571, -15), (580, -13), (588, -11), (624, -10), (633, -12), (642, -9)):
        put(b, f / FPS, level, small if f % 2 else soft)
    return b * curve(t, (length - 0.75, 1), (length - 0.15, 0.0))[:, None]


def heart(level=1.0):
    return layers((0, 0, band(low_hit(0.5, 62, 44), None, 160)), (0.23, -5, band(low_hit(0.45, 56, 42), None, 150)))


def bed_kicks():
    length, meet = 13.2, 634 / FPS
    b = bed(length)
    put(b, 0, -30, air(length, 61, 90, 520))
    put(b, 0.0, -17, bowed("cello_C2.wav", 5, 6.4, 2 ** (-10 / 12), 900))
    put(b, 0.3, -21, bowed("cello_C2.wav", 11, 5.6, 2 ** (2 / 12), 1200), 0.2)
    put(b, 0.75, -17, room(string(D3, 3.0, 0.3, 0.12, 0.9978), 0.6, 2.4), -0.2)
    put(b, 1.95, -19, room(string(A3, 3.0, 0.3, 0.12, 0.9978), 0.6, 2.4), -0.2)
    put(b, 2.55, -21, room(string(BB3, 3.0, 0.3, 0.12, 0.9978), 0.6, 2.4), -0.2)
    for k, at in enumerate((2.42, 3.32, 6.42)):              # his heart, close to his face
        put(b, at, -11, heart())
    # Up with the water.
    put(b, 6.9, -15, fade(recording("cello_D3.wav", 5, 1.9, 1.0, 60, 2400), 1.2, 0.35), -0.1)
    put(b, 7.2, -17, fade(recording("cello_A3.wav", 5, 1.5, 1.0, 100, 3000), 1.0, 0.35), 0.15)
    roll = drum(68, 0.7, 0.3)
    for i in range(15):
        put(b, 7.30 + 1.15 * i / 15, -29 + i * 0.9, roll, (-1) ** i * 0.2)
    put(b, 8.5, -11, room(drum(58, 1.6, 0.4), 0.4, 1.6))
    put(b, 8.5, -16, bowed("cello_C2.wav", 14, 1.9, 2 ** (2 / 12), 1300))
    put(b, 9.0, -20, fade(recording("cello_D3.wav", 9, 1.5, 2 ** (1 / 12), 60, 2600), 0.8, 0.12), 0.2)   # a half tone against it
    for at, level in ((9.32, -10), (9.86, -9)):
        put(b, at, level, heart())
    t = np.arange(len(b)) / SR
    b *= curve(t, (0, 0), (0.4, 1), (10.28, 1), (10.40, 0.12), (meet + 0.35, 0.10), (meet + 0.7, 1))[:, None]
    put(b, 11.15, -14, fade(recording("cello_C2.wav", 9, 2.0, 2 ** (2 / 12), 50, 1900), 0.4, 0.2))
    small = room(drum(96, 0.7, 0.45, 0.3, 0.2), 0.25, 0.9)
    for i in range(7):
        put(b, 11.95 + 0.105 * i, -19 + 1.3 * i, small, (-1) ** i * 0.25)
    return b * curve(t, (length - 0.75, 1), (length - 0.15, 0.0))[:, None]


# ---------------------------------------------------------------- the cue lists: frame, clip, volume in dB, side
K, R = -0.35, 0.35
WALK_IN = [
    (0, "BedWalkIn", -5, 0),
    # The feet, close to the ground, then the two of them coming on; the last steps are under the close-ups.
    (0, "Step1", -8, K), (1, "Step3", -13, 0.55), (4, "Cloth3", -17, K), (38, "Step2", -7, K), (40, "Step4", -12, 0.55),
    (52, "FistInPalm", -8, R), (76, "Step3", -13, K), (78, "Step1", -13, R), (80, "FistInPalm", -5, R),
    (92, "Cloth2", -19, K), (114, "Step4", -13, K), (116, "Step2", -14, R),
    (128, "BreathOut", -19, 0), (152, "Step1", -19, K), (154, "Step3", -20, R), (190, "Step2", -18, K),
    (130, "CardKaito", -9, 0),
    (226, "HeadbandPull", -9, 0.05), (248, "HeadbandSnap", -10, -0.1), (258, "HeadbandSnap", -5, 0.1), (272, "Cloth3", -13, 0),
    (281, "CardRen", -8, 0), (316, "HairSweep", -9, 0.05), (350, "Cloth2", -17, 0.1), (366, "BreathOut", -23, 0),
    (400, "Cloth1", -17, K), (452, "PalmMeet", -9, K), (458, "SleeveWhip", -11, R), (477, "SleeveWhip", -12, R),
    (496, "Cloth1", -17, 0), (510, "BreathSharp", -20, 0),
    (534, "FistSwing", -8, 0), (536, "FistsMeet", -1, 0),
    (562, "Cloth2", -18, K), (580, "StepStance", -8, -0.15), (581, "StepStance", -10, 0.15), (596, "StepStance", -7, -0.2), (598, "Step2", -10, 0.2),
    (597, "Versus", -2, 0), (609, "StormWater", -8, -0.6), (609, "StormFire", -9, 0.6),
    (654, "Wipe", -5, 0),
]
KICKS = [
    (0, "BedKicks", -3, 0), (20, "WaterDrop", -11, K), (62, "WaterDropLow", -14, K),
    (80, "Step1", -19, 0.5), (92, "BreathOut", -22, K), (120, "Step2", -13, R),
    # Eyes closed: he hears the feet come nearer before the picture shows them again.
    (150, "BreathIn", -14, -0.05), (160, "Step3", -10, 0.6), (200, "Step4", -10, R), (222, "Cloth3", -20, R), (240, "Step1", -9, R),
    (258, "CardRen", -7, 0), (274, "NeckRoll", -9, 0), (306, "BreathOut", -20, 0),
    (334, "Cloth1", -14, 0), (350, "FireKick", -3, 0), (376, "FootLands", -8, 0.05),
    (384, "CardKaito", -10, 0), (396, "WaterDropLow", -15, 0), (410, "EyesOpen", -5, 0),
    (434, "BreathSharp", -15, K), (432, "WaterRises", -5, 0), (452, "Cloth1", -14, K), (470, "StepStance", -10, K), (498, "BreathOut", -18, K),
    (508, "WaterRing", -15, -0.6), (508, "Embers", -14, 0.6),
    (566, "BreathOut", -19, K), (588, "BreathIn", -21, R),
    (620, "Cloth2", -15, 0), (632, "KickSwing", -6, -0.4), (634, "KickSwing", -7, 0.4), (634, "KicksMeet", 0, 0),
    (647, "PushOff", -8, 0), (661, "Slide", -7, -0.5), (662, "Slide", -8, 0.5), (690, "Cloth1", -17, 0),
    (696, "Versus", -2, 0), (704, "StormWater", -13, -0.7), (704, "StormFire", -13, 0.7), (742, "Cloth2", -16, 0),
    (768, "Wipe", -5, 0),
]


def limited(x, top=db(-1.5)):
    """Rounds off what goes over the top, looking 4 ms ahead."""
    from scipy.ndimage import maximum_filter1d, uniform_filter1d
    level = maximum_filter1d(np.abs(x).max(1), int(0.008 * SR))
    gain = uniform_filter1d(np.minimum(1, top / np.maximum(level, 1e-9)), int(0.004 * SR))
    return x * gain[:, None]


def mix(clips, cues, length=14.5):
    b = bed(length)
    for frame, name, level, side in cues:
        x = clips[name]
        at = frame / FPS - LEAD.get(name, 0)
        if x.ndim == 1:
            x = np.stack([x, x], 1)
        a = (side + 1) * np.pi / 4
        x = x * np.array([np.cos(a), np.sin(a)]) * np.sqrt(2)
        cut = max(-int(at * SR), 0)
        put(b, max(at, 0), level, x[cut:])
    return b


if __name__ == "__main__":
    made = build()
    for name, x in made.items():
        x = band(x, 28)
        if not name.startswith("Bed"):
            heard = np.nonzero(np.abs(x).reshape(len(x), -1).max(1) > np.abs(x).max() * db(-54))[0][-1]
            x = peak(fade(x[:heard + 1], 0, min(0.12, heard / SR / 4)), db(-1))
        made[name] = x
    os.makedirs(sys.argv[1], exist_ok=True)
    for name, x in made.items():
        file = f"Step_{name[4:]}" if name[:4] == "Step" and name[4:].isdigit() else name   # takes of one sound
        sf.write(os.path.join(sys.argv[1], f"Intro{file}.wav"), x, SR, "PCM_16")
    if len(sys.argv) > 2:
        os.makedirs(sys.argv[2], exist_ok=True)
        for name, cues in (("WalkIn", WALK_IN), ("Kicks", KICKS)):
            x = mix(made, cues)
            sf.write(os.path.join(sys.argv[2], f"{name}_raw.wav"), x, SR, "FLOAT")
            sf.write(os.path.join(sys.argv[2], f"{name}.wav"), limited(x), SR, "PCM_16")
