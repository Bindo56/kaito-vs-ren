"""Every sound of the knee, the breath and the three finishers, made from nothing: noise, damped tones and bubbles. No recordings.

    blender -b --factory-startup -P finisher_sounds.py -- <folder> [regex]      (Blender only for its numpy)

The game takes them from Assets/_Project/Audio/Finishers; when they play stands in the films (Scripts/View/Finishers) and in KneelSound.
"""
import math, os, re, sys, wave
import numpy as np

RATE = 48000
rng = np.random.default_rng(7)


# ---------------------------------------------------------------- tools
def n(seconds): return int(round(seconds * RATE))
def t_(seconds): return np.arange(n(seconds)) / RATE
def db(x): return 10 ** (x / 20.0)


def curve(seconds, *points):
    """A line through (second, value), one value per sample."""
    x, y = zip(*points)
    return np.interp(t_(seconds), x, y)


def paint(seconds, shape, size=1024):
    """Noise with a spectrum that changes: shape(t, f) gives the loudness of frequencies f at second t."""
    hop, count = size // 4, n(seconds)
    out, window, f = np.zeros(count + 2 * size), np.hanning(size), np.fft.rfftfreq(size, 1 / RATE)
    for start in range(0, count + size, hop):
        spectrum = np.fft.rfft(rng.standard_normal(size) * window) * shape((start - size / 2) / RATE, f)
        out[start:start + size] += np.fft.irfft(spectrum, size) * window
    return out[size // 2:size // 2 + count] * 0.6


def band(f, low, high, steep=2.0):
    """1 between two frequencies, falling off on both sides."""
    f = np.maximum(f, 1.0)
    return 1 / np.sqrt((1 + (low / f) ** (2 * steep)) * (1 + (f / high) ** (2 * steep)))


def bump(f, centre, wide):
    """A resonance: centre in Hz, width in octaves."""
    return np.exp(-(np.log2(np.maximum(f, 1.0) / centre) / wide) ** 2)


def filtered(x, low, high, steep=2.0):
    size = 1 << (len(x) + 4096).bit_length()
    return np.fft.irfft(np.fft.rfft(x, size) * band(np.fft.rfftfreq(size, 1 / RATE), low, high, steep), size)[:len(x)]


def swell(x, attack, hold, fall): return 0.0 if x < 0 else min(x / attack, 1.0) if x < attack else 1.0 if x < attack + hold else math.exp(-(x - attack - hold) / fall)


def add(into, at, x, gain=1.0):
    a = n(at)
    if a >= len(into) or a < 0: return into
    b = min(len(into), a + len(x))
    into[a:b] += x[:b - a] * gain
    return into


def tone(f0, f1, drop, decay, seconds=None):
    """A damped sine that slides from f0 to f1: the low end of a blow."""
    t = t_(seconds or decay * 6)
    f = f1 + (f0 - f1) * np.exp(-t / drop)
    return np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-t / decay) * np.minimum(t / 0.0015, 1) * (1 - t / t[-1])


def bubble(radius, rise=0.10):
    """An air bubble in water (Minnaert): it rings at 3.26 / radius Hz and goes up a little as it nears the surface."""
    f0 = 3.26 / radius
    damp = 0.13 / radius + 0.0072 * radius ** -1.5
    t = t_(min(0.25, 5.0 / damp))
    return np.sin(2 * np.pi * f0 * (t + rise * damp * t * t / 2)) * np.exp(-damp * t) * np.minimum(t / 0.0006, 1)


def bubbles(seconds, rate, small=0.0008, large=0.009):
    """rate(t) bubbles a second, few big ones among many small ones."""
    out, t = np.zeros(n(seconds)), 0.0
    while t < seconds:
        r = rate(t)
        t += rng.exponential(1.0 / max(r, 0.5))
        if r < 0.6: continue
        size = small * (large / small) ** (rng.random() ** 1.5)
        add(out, t, bubble(size, rng.uniform(0.02, 0.18)), (size / large) ** 0.8 * rng.uniform(0.2, 1.0))
    return out


def shard(pitch, decay, seconds=None):
    """A piece of ice that is struck: a few tones that do not belong together."""
    t = t_(seconds or min(1.2, decay * 7))
    out = np.zeros(len(t))
    for ratio, loud, short in ((1, 1, 1), (1.47, 0.6, 0.8), (2.09, 0.55, 0.6), (2.76, 0.35, 0.45), (3.61, 0.25, 0.35), (5.2, 0.15, 0.2)):
        f = pitch * ratio * rng.uniform(0.98, 1.02)
        if f < RATE * 0.45: out += loud * np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / (decay * short))
    return out * np.minimum(t / 0.0004, 1)


def shards(seconds, rate, low, high, decay):
    out, t = np.zeros(n(seconds)), 0.0
    while t < seconds:
        r = rate(t)
        t += rng.exponential(1.0 / max(r, 0.5))
        if r < 0.6: continue
        p = low * (high / low) ** rng.random()
        add(out, t, shard(p, decay * rng.uniform(0.4, 1.3) * (low / p) ** 0.4), rng.random() ** 2 + 0.06)
    return out


def snaps(seconds, rate, low, high, length=0.004):
    """Dry little cracks: wood in a fire, ice that gives, coal."""
    out, t = np.zeros(n(seconds)), 0.0
    while t < seconds:
        r = rate(t)
        t += rng.exponential(1.0 / max(r, 0.5))
        if r < 0.6: continue
        k = n(length * rng.uniform(0.4, 2.2))
        grain = rng.standard_normal(k) * np.exp(-np.linspace(0, 6, k))
        ring = low * (high / low) ** rng.random()
        tt = np.arange(k) / RATE
        add(out, t, grain * 0.5 + np.sin(2 * np.pi * ring * tt) * np.exp(-tt * 900), rng.random() ** 3 + 0.03)
    return out


def drive(x, much): return np.tanh(x * much) / math.tanh(much)


def norm(x, peak=0.9): return x * (peak / max(1e-9, np.max(np.abs(x))))


def room(x, seconds=0.9, wet=0.2, dark=4500, before=0.012):
    """A street between houses: in stereo, dark, over soon."""
    length = n(seconds) * 2
    t = np.arange(length) / RATE
    out = []
    for _ in range(2):
        tail = filtered(rng.standard_normal(length) * np.exp(-t * 6.9 / seconds) * np.minimum(t / 0.01, 1), 150, dark, 1.5)
        for wall in (0.019, 0.031, 0.047, 0.068): tail[n(wall * rng.uniform(0.85, 1.15))] += rng.uniform(1.5, 3.0) * math.exp(-wall * 14)
        tail /= np.sqrt(np.sum(tail ** 2))
        size = 1 << (len(x) + length).bit_length()
        far = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(tail, size), size)[:len(x) + length]
        both = np.zeros(len(x) + length + n(before))
        both[:len(x)] += x
        both[n(before):] += far * wet
        out.append(both)
    return np.stack(out, 1)


def dry(x): return np.stack([x, x], 1)


def loop(x, over):
    """The end runs into the beginning: a sound without a seam."""
    k = n(over)
    fade = np.sqrt(np.linspace(0, 1, k))
    out = x[:-k].copy()
    out[:k] = x[:k] * fade + x[-k:] * fade[::-1]
    return out


# ---------------------------------------------------------------- parts that come back
def whoosh(seconds, top, low=250, high=2600, thick=0.8):
    """Something quick through the air; loudest and brightest at `top`."""
    def shape(t, f):
        near = math.exp(-((t - top) / (seconds * (0.20 if t < top else 0.13))) ** 2)
        return near * bump(f, low * (high / low) ** near, thick)
    return norm(paint(seconds, shape))


def slap(seconds=0.09, low=700, high=5200):
    t = t_(seconds)
    return norm(filtered(rng.standard_normal(len(t)) * np.exp(-t / (seconds * 0.17)), low, high), 1.2)


def thump(low=52, high=190, decay=0.11):
    """The low end, with its first overtone, so that small speakers have something of it too."""
    return norm(tone(high, low, 0.022, decay) + 0.45 * tone(high * 2.1, low * 2, 0.018, decay * 0.55, decay * 6), 0.55)


def body(seconds=0.3, low=120, high=900, fall=0.045): return norm(paint(seconds, lambda t, f: swell(t, 0.002, 0.004, fall) * band(f, low, high), 256))


def strike(weight=1.0):
    """A blow that lands: the slap for the ear, the body for the size, the low end for the stomach."""
    out = np.zeros(n(0.7))
    add(out, 0, slap(), 0.75)
    add(out, 0.001, body(0.3, 140, 1100, 0.035 + 0.015 * weight), 0.8)
    add(out, 0.002, thump(58 - 10 * weight, 210, 0.08 + 0.06 * weight), 0.75 + 0.35 * weight)
    return drive(out, 1.3 + 0.5 * weight)


def cloth(seconds, *flaps):
    out = np.zeros(n(seconds))
    for at, long, loud in flaps:
        x = paint(long, lambda t, f: math.exp(-((t - long * 0.4) / (long * 0.22)) ** 2) * band(f, 500, 4200, 1.2) * (0.6 + 0.4 * math.sin(t * 160)))
        add(out, at, norm(x), loud)
    return out


def step(soft=1.0):
    """A bare foot on the road: the heel, then the sole."""
    out = np.zeros(n(0.32))
    add(out, 0, thump(70, 150, 0.035), 0.7)
    add(out, 0.002, body(0.12, 200, 1500, 0.014), 0.55)
    add(out, 0.055, norm(paint(0.16, lambda t, f: swell(t, 0.02, 0.01, 0.035) * band(f, 900, 5200, 1.3))), 0.22)
    return out * soft


def fire(seconds, loud, low=90, high=1300, crackle=26, bright=0.35):
    """loud(t): how big the fire is. The roar flutters, the wood snaps."""
    wobble = np.interp(t_(seconds), np.linspace(0, seconds, int(seconds * 13) + 3), rng.uniform(0.45, 1.0, int(seconds * 13) + 3))
    level = np.array([loud(x) for x in np.linspace(0, seconds, 400)])
    level = np.interp(t_(seconds), np.linspace(0, seconds, 400), level)
    roar = norm(paint(seconds, lambda t, f: band(f, low, high, 1.1))) * wobble * level
    hiss = norm(paint(seconds, lambda t, f: band(f, 2500, 9000, 1.0))) * bright * level * wobble
    return roar + hiss * 0.5 + norm(snaps(seconds, lambda t: crackle * loud(t), 900, 4200)) * 0.55 * np.minimum(level * 1.6, 1)


def rush(seconds, loud, tint, wet=260):
    """Moving water. tint(t): the height of its voice in Hz."""
    noise = norm(paint(seconds, lambda t, f: loud(t) * (bump(f, tint(t), 1.1) + 0.35 * bump(f, tint(t) * 0.22, 0.9) + 0.12 * band(f, 3000, 9500))))
    return noise + 0.75 * norm(bubbles(seconds, lambda t: wet * loud(t)))


def breath(seconds, into, out, size=1.0, rough=0.0, lift=0.45):
    """In through the mouth from 0, out from `into` on. Noise in the shape of a throat; a little voice in it when it is hard."""
    a = (520, 1250, 2500)
    def shape(t, f):
        x = 0.0
        if 0 <= t < into: x, mouth = math.sin(math.pi * t / into) ** 1.3 * lift, 1.25
        elif into <= t < into + out:
            u = (t - into) / out
            x, mouth = min(u / 0.10, 1) * (1 - u) ** 1.7, 0.92 - 0.12 * u
        if x <= 0: return 0 * f
        return x * (bump(f, a[0] * mouth / size, 0.42) + 0.75 * bump(f, a[1] * mouth / size, 0.30) + 0.42 * bump(f, a[2] * mouth / size, 0.28) + 0.10 * band(f, 3500, 8000))
    x = norm(paint(seconds, shape, 2048))
    if rough > 0:
        t = t_(seconds)
        level = np.array([0 if u < into or u > into + out else min((u - into) / 0.05, 1) * max(0.0, 1 - (u - into) / out) ** 2.4 for u in t[::240]])
        pitch = curve(seconds, (0, 104), (into, 118), (into + out, 78)) * (1 + 0.03 * np.interp(t, np.arange(0, seconds + 1, 0.02), rng.standard_normal(len(np.arange(0, seconds + 1, 0.02)))))
        buzz = np.cumsum(pitch) / RATE % 1.0
        voice = filtered(np.exp(-buzz * 7) - 0.14, 90, 1400, 1.2)
        voice = filtered(voice, 280, 620, 1.0) + 0.5 * filtered(voice, 950, 1300, 2.0)
        x += norm(voice * np.interp(t, t[::240], level)) * rough
    return norm(x)


# ---------------------------------------------------------------- the sounds
def knee_give():
    """His legs give way: the gi, up to the knee on frame 31."""
    out = np.zeros(n(0.5))
    add(out, 0.10, cloth(0.4, (0, 0.34, 1)), 1)
    return dry(out)


def knee_drop():
    """The knee meets the road."""
    out = np.zeros(n(0.6))
    add(out, 0, thump(60, 170, 0.07), 0.9)
    add(out, 0, body(0.25, 160, 1300, 0.03), 0.65)
    add(out, 2 / 60, norm(paint(0.25, lambda t, f: swell(t, 0.01, 0.02, 0.05) * band(f, 1200, 6500))), 0.14)
    return room(out, 0.6, 0.16)


def body_fall():
    """The slump on the face: hands on frame 16, chest 23, the rest of him just after."""
    out = np.zeros(n(1.3))
    add(out, 0.05, cloth(0.45, (0, 0.4, 1)), 0.24)
    for at, loud in ((16, 0.45), (18, 0.35)): add(out, at / 60, slap(0.07, 400, 3500), loud)
    add(out, 23 / 60, thump(46, 150, 0.13), 1.0)
    add(out, 23 / 60, body(0.4, 100, 800, 0.06), 0.8)
    add(out, 27 / 60, thump(60, 120, 0.05), 0.4)
    add(out, 28 / 60, cloth(0.3, (0, 0.25, 1)), 0.16)
    return room(drive(out, 1.4), 0.7, 0.18)


def breath_hard(k):
    """The loser on the knee, one breath of 72 frames: the chest rises for 40 % of them, as in the Heaving clip."""
    return dry(breath(1.2, 0.46, 0.66, 1.0 + 0.03 * (k - 1), 0.16 + 0.08 * k, 0.55))


def breath_winner(k): return dry(breath(1.94, 0.76, 0.95, 0.97 + 0.03 * k, 0.05, 0.4))


# Washed Away
def tide_rise():
    """The water comes up behind him: a deep pull first, then the whole body of it. 56 frames."""
    s = 1.05
    out = rush(s, lambda t: ease(t, 0, 0.9) ** 1.5, lambda t: 260 + 900 * ease(t, 0, 1.0) ** 2, 320)
    sub = np.sin(2 * np.pi * np.cumsum(curve(s, (0, 38), (s, 64))) / RATE) * curve(s, (0, 0), (0.8, 1), (s, 0.7))
    return room(drive(out + 0.35 * sub, 1.2) * curve(s, (0, 1), (s - 0.05, 1), (s, 0)), 0.6, 0.15)


def ease(x, a, b):
    x = min(max((x - a) / (b - a), 0.0), 1.0)
    return x * x * (3 - 2 * x)


def tide_hit():
    """The wave breaks over him (12 frames after its start) and throws him up."""
    s, at = 1.35, 0.2
    out = rush(s, lambda t: ease(t, 0, at) ** 2 * 0.7 if t < at else 0.25 + 0.75 * math.exp(-(t - at) / 0.28), lambda t: 500 + 1300 * ease(t, 0, at) if t < at else 700 + 1100 * math.exp(-(t - at) / 0.2), 480)
    out = norm(out) * 0.75
    add(out, at, slap(0.12, 300, 3800), 0.8)
    add(out, at, body(0.5, 80, 900, 0.10), 0.9)
    add(out, at, thump(40, 150, 0.22), 1.1)
    return room(drive(out, 1.5) * curve(s, (0, 1), (s - 0.2, 1), (s, 0)), 0.8, 0.2)


def tide_whirl():
    """Held up in the water, 64 frames: it turns round him, from ear to ear, and air leaves him."""
    s = 1.3
    x = rush(s, lambda t: 0.55 + 0.45 * math.sin(t * 9), lambda t: 620 + 260 * math.sin(t * 9 + 0.8), 240)
    for k in range(9): add(x, rng.uniform(0.15, 1.0), bubble(rng.uniform(0.008, 0.016), 0.3), rng.uniform(0.4, 0.8))
    x = norm(x) * curve(s, (0, 0), (0.12, 1), (s - 0.25, 1), (s, 0))
    side = 0.5 + 0.35 * np.sin(t_(s) * 9)
    return np.stack([x * np.sqrt(1 - side), x * np.sqrt(side)], 1) * 1.3


def colour_wash():
    """86 frames: the colour runs out of him from the feet up. A hiss that climbs and thins, a glass tone under it that is left alone at the end."""
    s = 1.75
    out = norm(paint(s, lambda t, f: math.sin(math.pi * min(t / 1.45, 1)) ** 0.7 * bump(f, 900 * 6 ** min(t / 1.45, 1), 0.55))) * 0.55
    out += 0.35 * norm(bubbles(s, lambda t: 170 * max(0, 1 - t / 1.4), 0.0006, 0.004))
    t = t_(s)
    for f, loud in ((523.3, 1), (784.9, 0.6), (1318.5, 0.4), (1975.5, 0.22)):
        out += 0.11 * loud * np.sin(2 * np.pi * f * t + 0.6 * np.sin(t * 5)) * curve(s, (0, 0), (0.9, 0.7), (1.4, 1), (s, 0))
    return room(out, 1.4, 0.35, 7000)


def drip(k):
    out = np.zeros(n(0.4))
    add(out, 0, slap(0.02, 2500, 9000), 0.12)
    add(out, 0.012, bubble((0.0032, 0.0024, 0.0040)[k - 1], 0.22), 1.0)
    add(out, 0.075, bubble((0.0019, 0.0016, 0.0023)[k - 1], 0.25), 0.35)
    return room(out, 1.5, 0.4, 7000)


def soft_touch():
    """Two fingers on the drawing: one clear drop, and rings going out."""
    s = 1.0
    out, t = np.zeros(n(s)), t_(s)
    add(out, 0, bubble(0.0036, 0.15), 1.0)
    for f, loud, late in ((880, 0.5, 0), (1318.5, 0.35, 0.03), (1760, 0.22, 0.06)):
        add(out, late, np.sin(2 * np.pi * f * t) * np.exp(-t / 0.30) * np.minimum(t / 0.004, 1), loud * 0.5)
    return room(out, 1.6, 0.4, 8000)


def paint_burst():
    """He bursts into his own colours: a wet blow, then paint in the air and on the road."""
    s = 1.7
    out = np.zeros(n(s))
    add(out, 0, slap(0.10, 500, 6000), 0.9)
    add(out, 0, body(0.5, 90, 1000, 0.08), 1.0)
    add(out, 0, thump(38, 200, 0.26), 1.2)
    add(out, 0.004, norm(rush(1.5, lambda t: math.exp(-t / 0.20), lambda t: 600 + 1700 * math.exp(-t / 0.12), 700)), 0.9)
    for _ in range(34):
        at = 0.25 + abs(rng.normal(0.35, 0.28))
        add(out, at, slap(0.05, 300, 2600), 0.30 * rng.random() ** 1.5 * math.exp(-at))
        add(out, at + 0.006, bubble(rng.uniform(0.002, 0.007), 0.15), 0.30 * rng.random())
    return room(drive(out, 1.6), 1.1, 0.25)


# Frozen Solid
def cold_breath():
    """In until frame 42, held, and out over frame 72 as frost."""
    s = 1.55
    out = breath(s, 0.70, 0.72, 0.95, 0.0, 0.8) * 0.7
    out += 0.45 * norm(paint(s, lambda t, f: ease(t, 0.72, 0.95) * (1 - ease(t, 1.1, 1.5)) * band(f, 4500, 11000)))
    return room(out, 1.0, 0.25, 8000)


def ice_grow():
    """Crystals come out of the road round his feet, 60 frames."""
    s = 1.25
    out = 0.8 * norm(snaps(s, lambda t: 12 + 50 * ease(t, 0, 0.8), 1500, 6000, 0.003)) + 0.4 * norm(shards(s, lambda t: 8 + 16 * t, 2200, 6800, 0.06))
    return room(out * curve(s, (0, 0.4), (0.9, 1), (s, 0)), 0.9, 0.25, 9000)


def ki_hum():
    s = 0.62
    t = t_(s)
    f = curve(s, (0, 110), (s, 220))
    p = 2 * np.pi * np.cumsum(f) / RATE
    x = (np.sin(p) + 0.5 * np.sin(2 * p + np.sin(t * 40)) + 0.25 * np.sin(3.01 * p)) * curve(s, (0, 0), (0.45, 1), (s, 0))
    return room(x + 0.4 * norm(paint(s, lambda u, f: ease(u, 0, 0.5) * bump(f, 1800 + 3000 * u, 0.6))) * curve(s, (0, 0), (0.45, 1), (s, 0)), 0.6, 0.2)


def ground_blow():
    """The fist meets the road and the cold goes into it."""
    out = np.zeros(n(1.3))
    add(out, 0, strike(1.4), 1.0)
    add(out, 0, thump(34, 130, 0.30), 1.0)
    add(out, 0.004, norm(snaps(0.5, lambda t: 260 * math.exp(-t / 0.10), 600, 4000, 0.006)), 0.8)
    add(out, 0.01, norm(shards(0.9, lambda t: 90 * math.exp(-t / 0.15), 900, 4200, 0.10)), 0.4)
    return room(drive(out, 1.7), 1.1, 0.25)


def ice_run():
    """30 frames of ice racing from him to the loser, left to right."""
    s = 0.75
    x = 0.9 * norm(snaps(s, lambda t: 190 if t < 0.52 else 30, 900, 5200, 0.005)) + 0.5 * norm(shards(s, lambda t: 70 if t < 0.52 else 10, 1200, 5200, 0.05))
    x += 0.45 * norm(paint(s, lambda t, f: ease(t, 0, 0.45) * (1 - ease(t, 0.5, 0.7)) * bump(f, 500 + 2200 * t, 1.0)))
    side = curve(s, (0, 0.15), (0.5, 0.85), (s, 0.85))
    wet = room(x, 0.7, 0.22, 8000)
    dryer = np.stack([x * np.sqrt(1 - side), x * np.sqrt(side)], 1) * 1.4
    wet[:len(x)] += dryer - np.stack([x, x], 1)
    return wet


def ice_climb():
    """86 frames: it closes round his legs and goes up. Creaks under load, and more and more small cracks."""
    s = 1.55
    out = 0.7 * norm(snaps(s, lambda t: 25 + 45 * abs(math.sin(t * 5.2)), 800, 4500, 0.005)) + 0.35 * norm(shards(s, lambda t: 10 + 14 * t, 1400, 5000, 0.05))
    for at, f0, f1, long in ((0.05, 210, 330, 0.34), (0.52, 260, 410, 0.30), (0.95, 330, 560, 0.42)):
        t = t_(long)
        grit = np.sign(np.sin(2 * np.pi * np.cumsum(curve(long, (0, 38), (long, 90)) * rng.uniform(0.8, 1.2, len(t))) / RATE))
        x = filtered(np.diff(grit, prepend=0) + 0.02 * rng.standard_normal(len(t)), f0, f1 * 5, 1.2) * np.sin(np.pi * t / long)
        add(out, at, norm(x), 0.5)
    return room(out * curve(s, (0, 0.5), (0.3, 1), (s - 0.1, 1), (s, 0)), 0.8, 0.22, 8000)


def ice_close():
    """86 frames up over the face, faster and higher, and on the last ones it shuts: one deep glass note, and nothing."""
    s, shut = 2.4, 1.30
    out = np.zeros(n(s))
    x = 0.7 * norm(snaps(shut, lambda t: 30 + 170 * (t / shut) ** 2, 1500, 7000, 0.003)) + 0.45 * norm(shards(shut, lambda t: 12 + 60 * (t / shut) ** 2, 2000, 7000, 0.04))
    x += 0.4 * norm(paint(shut, lambda t, f: ease(t, 0, shut) ** 2 * bump(f, 1500 * 4 ** (t / shut), 0.35)))
    add(out, 0, x * curve(shut, (0, 0.35), (shut - 0.02, 1), (shut, 0)), 0.75)
    add(out, shut, shard(392, 0.42, 1.0), 0.5)
    add(out, shut, thump(60, 140, 0.10), 0.5)
    return room(out, 1.5, 0.35, 8000)


def cold_air():
    """A breath of wind over the statue, 88 frames."""
    s = 1.7
    x = paint(s, lambda t, f: math.sin(math.pi * t / s) * (bump(f, 480 + 160 * math.sin(t * 3.1), 0.28) + 0.4 * bump(f, 1150 + 300 * math.sin(t * 2.3 + 1), 0.2)), 4096)
    return room(norm(x), 1.2, 0.3)


def kick_air(k): return dry(whoosh((0.30, 0.34, 0.42)[k - 1], (0.18, 0.20, 0.24)[k - 1], 260 - 40 * k, 2900 - 300 * k))


def ice_kick():
    """The foot stops on the statue: dull, hard, with the glass of it answering."""
    out = np.zeros(n(0.9))
    add(out, 0, strike(0.8), 0.9)
    add(out, 0, shard(620, 0.16, 0.8), 0.45)
    add(out, 0, slap(0.03, 2500, 9000), 0.5)
    return room(drive(out, 1.4), 0.8, 0.2, 7000)


def ice_cracks():
    """34 frames: the cracks run through him, one, two, and then all of them; a last frame of nothing before he breaks."""
    s = 34 / 60
    out = 0.55 * norm(snaps(s, lambda t: 14 + 420 * (t / s) ** 2.5, 1200, 6000, 0.004))
    for at, loud in ((0.02, 0.8), (0.17, 0.7), (0.28, 0.85), (0.36, 0.8), (0.42, 0.9), (0.47, 1.0)):
        k = n(0.05)
        add(out, at, filtered(rng.standard_normal(k) * np.exp(-np.linspace(0, 9, k)), 700, 6500), loud)
        add(out, at, shard(rng.uniform(1100, 2400), 0.05), 0.25 * loud)
    return dry(norm(out) * curve(s, (0, 1), (s - 0.045, 1), (s - 0.03, 0), (s, 0)))


def ice_shatter():
    """The statue goes. Everything at once, then the pieces, large ones first."""
    s = 2.0
    out = np.zeros(n(s))
    add(out, 0, slap(0.14, 900, 9500), 1.1)
    add(out, 0, body(0.45, 110, 1200, 0.07), 0.9)
    add(out, 0, thump(36, 210, 0.28), 1.2)
    add(out, 0, norm(shards(1.6, lambda t: 420 * math.exp(-t / 0.16), 700, 6500, 0.16)), 0.95)
    add(out, 0, norm(snaps(0.9, lambda t: 500 * math.exp(-t / 0.12), 700, 5000, 0.007)), 0.75)
    add(out, 0.02, norm(paint(1.0, lambda t, f: math.exp(-t / 0.16) * band(f, 3500, 12000))), 0.45)
    add(out, 0.03, norm(shards(1.7, lambda t: 260 * math.exp(-t / 0.30), 1500, 7500, 0.12)), 0.6)
    return room(drive(out, 1.6), 1.4, 0.3, 8000)


def ice_rain():
    """Pieces on the road, 74 frames: knocks and rings, fewer and fewer, one that spins out at the end."""
    s = 2.3
    out = 0.8 * norm(shards(s, lambda t: 60 * math.exp(-t / 0.45), 900, 5200, 0.09))
    x, at, gap = np.zeros(n(s)), 0.02, 0.05
    while at < 1.5:
        add(x, at, body(0.08, 300, 2600, 0.010), rng.uniform(0.3, 1.0) * math.exp(-at * 1.6))
        at += rng.exponential(gap); gap *= 1.09
    out += 0.5 * norm(x)
    at, gap = 1.15, 0.11
    while gap > 0.012: add(out, at, shard(2650, 0.05), 0.30 * (gap / 0.11) ** 0.5); at += gap; gap *= 0.80
    return room(out, 1.1, 0.3, 8000)


# Burnt Page
def finger_snap():
    """The snap, and the flame that takes in his hand."""
    out = np.zeros(n(0.9))
    t = t_(0.06)
    add(out, 0, norm(filtered(rng.standard_normal(len(t)) * np.exp(-t / 0.004), 1400, 7000) + 0.02 * np.sin(2 * np.pi * 2100 * t) * np.exp(-t / 0.008)), 1.0)
    add(out, 0.03, norm(paint(0.35, lambda t, f: swell(t, 0.03, 0.02, 0.09) * bump(f, 420 + 1500 * math.exp(-t / 0.08), 1.0))), 0.55)
    add(out, 0.05, norm(fire(0.8, lambda t: math.exp(-t / 0.3), 200, 1800, 30)), 0.28)
    return room(out, 0.8, 0.22, 7000)


def fire_up():
    """The ground round him goes up in flames: the air is pulled in, then it opens. Burns on for 35 frames."""
    s = 1.0
    out = 0.8 * norm(fire(s, lambda t: ease(t, 0, 0.05) * (0.35 + 0.65 * math.exp(-t / 0.22)), 60, 1500, 40))
    add(out, 0, norm(paint(0.5, lambda t, f: swell(t, 0.025, 0.02, 0.10) * bump(f, 160 + 700 * math.exp(-t / 0.09), 1.1))), 0.9)
    add(out, 0.01, thump(42, 120, 0.20), 0.9)
    return room(drive(out, 1.5) * curve(s, (0, 1), (s - 0.12, 1), (s, 0)), 0.8, 0.2)


def fire_kick(k):
    """Three kicks, each heavier, each with more fire in it."""
    s = 0.62 + 0.14 * k
    out = np.zeros(n(s))
    add(out, 0, strike(0.5 + 0.4 * k), 1.0)
    add(out, 0.004, norm(fire(s, lambda t: math.exp(-t / (0.10 + 0.06 * k)), 80, 1600, 40 + 20 * k)), 0.40 + 0.14 * k)
    add(out, 0, norm(paint(0.45, lambda t, f: swell(t, 0.02, 0.01, 0.06 + 0.03 * k) * bump(f, 180 + 900 * math.exp(-t / 0.08), 1.0))), 0.35 + 0.12 * k)
    if k == 3: add(out, 0, thump(34, 160, 0.30), 0.9)
    return room(drive(out, 1.4 + 0.2 * k), 0.7 + 0.1 * k, 0.2)


def charring():
    """After the third kick he burns through, 40 frames: a hiss that goes down as the coal closes."""
    s = 0.95
    out = 0.7 * norm(fire(s, lambda t: 1 - ease(t, 0.25, 0.9), 120, 1700, 70)) + 0.5 * norm(paint(s, lambda t, f: math.sin(math.pi * t / s) * bump(f, 5200 * 0.35 ** (t / s), 0.7)))
    return room(out * curve(s, (0, 0), (0.08, 1), (s, 0)), 0.7, 0.18)


def embers():
    """What is left of him glows, without a seam, 3 s: hardly a fire any more, ticks as it cools."""
    s = 3.5
    out = 0.22 * norm(paint(s, lambda t, f: (0.7 + 0.3 * math.sin(t * 4)) * band(f, 80, 420))) + 0.6 * norm(snaps(s, lambda t: 13, 1300, 5200, 0.003))
    out += 0.12 * norm(shards(s, lambda t: 3, 2400, 4800, 0.012))
    return dry(loop(out, 0.5))


def turn_away(): return dry(cloth(0.7, (0, 0.38, 1.0), (0.26, 0.34, 0.6)))


def coal_kick():
    """A heel on charcoal: dry and hollow."""
    out = np.zeros(n(0.7))
    add(out, 0, strike(0.7), 0.85)
    t = t_(0.2)
    for f, loud in ((233, 1), (411, 0.7), (640, 0.4)): add(out, 0, np.sin(2 * np.pi * f * t) * np.exp(-t / 0.035), 0.35 * loud)
    add(out, 0.01, norm(snaps(0.4, lambda t: 170 * math.exp(-t / 0.12), 500, 2600, 0.006)), 0.6)
    return room(drive(out, 1.4), 0.7, 0.2)


def ash_fall():
    """The coal gives way and comes down as ash, with the last fire going out of it. 60 frames and what floats after them."""
    s = 2.2
    out = np.zeros(n(s))
    add(out, 0, thump(36, 170, 0.28), 1.1)
    add(out, 0, slap(0.10, 400, 4000), 0.7)
    add(out, 0, norm(fire(1.3, lambda t: math.exp(-t / 0.25), 60, 1600, 60)), 0.9)
    add(out, 0.01, norm(snaps(1.5, lambda t: 380 * math.exp(-t / 0.28), 350, 2400, 0.009)), 0.85)
    add(out, 0.05, norm(paint(2.0, lambda t, f: ease(t, 0, 0.15) * math.exp(-t / 0.55) * band(f, 1800, 7500, 1.0))), 0.35)
    return room(drive(out, 1.6), 1.2, 0.25)


SOUNDS = dict(
    KneeGive=knee_give, KneeDrop=knee_drop, BodyFall=body_fall, BreathHard_1=lambda: breath_hard(1), BreathHard_2=lambda: breath_hard(2), BreathHard_3=lambda: breath_hard(3),
    BreathCalm_1=lambda: breath_winner(1), BreathCalm_2=lambda: breath_winner(2), Step_1=lambda: room(step(), 0.6, 0.16), Step_2=lambda: room(step(), 0.6, 0.16), Step_3=lambda: room(step(), 0.6, 0.16),
    TideRise=tide_rise, TideHit=tide_hit, TideWhirl=tide_whirl, ColourWash=colour_wash, Drip_1=lambda: drip(1), Drip_2=lambda: drip(2), Drip_3=lambda: drip(3), SoftTouch=soft_touch, PaintBurst=paint_burst,
    ColdBreath=cold_breath, IceGrow=ice_grow, KiHum=ki_hum, GroundBlow=ground_blow, IceRun=ice_run, IceClimb=ice_climb, IceClose=ice_close, ColdAir=cold_air, IceKick=ice_kick, IceCracks=ice_cracks,
    IceShatter=ice_shatter, IceRain=ice_rain,
    FingerSnap=finger_snap, FireUp=fire_up, KickAir1=lambda: kick_air(1), KickAir2=lambda: kick_air(2), KickAir3=lambda: kick_air(3), FireKick1=lambda: fire_kick(1), FireKick2=lambda: fire_kick(2),
    FireKick3=lambda: fire_kick(3), Charring=charring, Embers=embers, TurnAway=turn_away, CoalKick=coal_kick, AshFall=ash_fall)
SEAMLESS = {"Embers"}


def save(path, x, name):
    x = x - x.mean(0)
    x = norm(x, 0.89)
    if name not in SEAMLESS:
        loud = np.nonzero(np.max(np.abs(x), 1) > db(-62))[0]
        x = x[:loud[-1] + 1]
        k = min(n(0.02), len(x))
        x[-k:] *= np.linspace(1, 0, k)[:, None]
        k = n(0.0005)
        x[:k] *= np.linspace(0, 1, k)[:, None]
    with wave.open(path, "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(RATE)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:]
    os.makedirs(args[0], exist_ok=True)
    with open(os.path.join(args[0], "made.log"), "w") as log:
        for name, make in SOUNDS.items():
            if len(args) > 1 and not re.search(args[1], name): continue
            rng = np.random.default_rng(sum(ord(c) * 31 ** i for i, c in enumerate(name)) % 2 ** 32)  # each sound is the same whatever else is made
            try:
                save(os.path.join(args[0], name + ".wav"), make(), name)
                log.write(name + " ok\n")
            except Exception as e:
                import traceback
                log.write(name + " " + traceback.format_exc() + "\n")
