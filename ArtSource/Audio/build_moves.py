"""Builds the body sounds of the fight: swings, impacts, blocks, falls, steps and voices.

Every sound is layered from synthesis and CC0 recordings (see SOURCES.md) and written as 48 kHz mono WAV.
Usage: python build_moves.py <folder with the CC0 packs> <output folder>
Swings are built so that their loudest moment lies a fixed number of frames after the start (PEAKS), which is
the frame the blow lands on. Impacts are loudest within the first few milliseconds.
"""
import os, sys, csv
import numpy as np, soundfile as sf, scipy.signal as S

SR = 48000
SRC, OUT = sys.argv[1], sys.argv[2]
rng = np.random.default_rng(1987)
W, M = "Micro Pack - Organic Wooshes", "Micro Pack - CaptSubtle - Melon"
K, R, B = "kenney_impactsounds/Audio", "kenney_rpgaudio/Audio", "75-cc0-breaking-falling-hit-sfx"
VM, VH = "warfork-cc0/sounds/players/male", "80-CC0-creature-sfx-2"
report = []

# ---------------------------------------------------------------- tools
def load(path, a=0.0, b=None):
    x, r = sf.read(os.path.join(SRC, path), always_2d=True)
    x = x.mean(1)
    x = x[int(a * r): None if b is None else int(b * r)]
    if r != SR: x = S.resample_poly(x, SR // 100, r // 100)
    return x - x.mean()

def env(x, ms=5):
    n = max(1, int(SR * ms / 1000))
    return np.sqrt(np.convolve(x * x, np.ones(n) / n, "same"))

def onset(x, level=0.12):
    e = env(x, 2); return max(0, int(np.argmax(e > e.max() * level)) - int(.001 * SR))

def cut(x, seconds, start=None):
    """From its onset, faded out."""
    x = x[onset(x) if start is None else start:][: int(seconds * SR)].copy()
    f = min(len(x), int(seconds * SR * .5)); x[-f:] *= np.cos(np.linspace(0, np.pi / 2, f)) ** 2
    return x

def pitch(x, k):
    """Faster and higher (k > 1) or slower and lower, as a tape would do it."""
    n = max(2, int(len(x) / k)); return np.interp(np.linspace(0, len(x) - 1, n), np.arange(len(x)), x)

def band(x, lo=None, hi=None, order=2):
    if lo: x = S.sosfilt(S.butter(order, lo, "highpass", fs=SR, output="sos"), x)
    if hi: x = S.sosfilt(S.butter(order, hi, "lowpass", fs=SR, output="sos"), x)
    return x

def unit(x): return x / (abs(x).max() + 1e-9)

def mix(*layers, length=None):
    """Layers are (sound, gain, delay in seconds)."""
    n = max(int(d * SR) + len(x) for x, g, d in layers); out = np.zeros(n)
    for x, g, d in layers: i = int(d * SR); out[i:i + len(x)] += unit(x) * g
    return out if length is None else out[: int(length * SR)]

def drive(x, k): return np.tanh(unit(x) * k) / np.tanh(k)

def thump(f0, f1, seconds, bend=.03):
    t = np.arange(int(seconds * SR)) / SR
    f = f1 + (f0 - f1) * np.exp(-t / bend)
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / (seconds / 5)) * np.minimum(1, t / .0008)

def noise(seconds, lo, hi, decay):
    t = np.arange(int(seconds * SR)) / SR
    return band(rng.standard_normal(len(t)), lo, hi) * np.exp(-t / decay) * np.minimum(1, t / .0005)

def air(seconds, peak, centre, width, sharp=1.0):
    """The air a limb moves: noise through a band that rises to the peak and falls after it."""
    n, p = int(seconds * SR), int(peak * SR); t = np.arange(n) / SR
    rise = np.clip(t / peak, 0, 1) ** (2.6 * sharp)
    fall = np.exp(-np.clip(t - peak, 0, None) / ((seconds - peak) / 4))
    shape = np.where(np.arange(n) < p, rise, fall)
    f, tt, Z = S.stft(rng.standard_normal(n), SR, nperseg=512, noverlap=384)
    c = centre * (.45 + .55 * np.interp(tt, t, shape))
    g = np.exp(-(np.log((f[:, None] + 1) / c[None, :]) ** 2) / (2 * width ** 2))
    x = S.istft(Z * g, SR, nperseg=512, noverlap=384)[1]
    return np.pad(x, (0, max(0, n - len(x))))[:n] * shape

def save(name, x, rms, fade=.012, peak=.89, start_fade=.0004):
    """Levelled by its loudest 50 ms, so all variants of a sound are equally loud."""
    x = band(x, 28); a = max(1, int(start_fade * SR)); x[:a] *= np.linspace(0, 1, a)
    f = min(len(x), int(fade * SR)); x[-f:] *= np.linspace(1, 0, f)
    x = x * (10 ** (rms / 20) / env(x, 50).max())
    over = abs(x).max() / peak
    if over > 1: x = np.where(abs(x) > peak * .6, np.sign(x) * (peak * .6 + peak * .4 * np.tanh((abs(x) - peak * .6) / (peak * .4))), x)
    parts = name.split("/"); name = parts[1] + "_" + parts[2] if parts[0] == "Voice" else parts[-1]
    name, take = name.rsplit("_", 1); name = "".join(w[0].upper() + w[1:] for w in name.split("_")) + "_" + take
    path = os.path.join(OUT, name + ".wav"); os.makedirs(os.path.dirname(path), exist_ok=True)
    sf.write(path, x, SR, subtype="PCM_16")
    f_, P = S.welch(x, SR, nperseg=min(4096, len(x))); c = np.cumsum(P) / P.sum()
    report.append([name, round(len(x) / SR, 3), round(env(x, 4).argmax() / SR * 1000), round(20 * np.log10(env(x, 50).max()), 1),
                   round(abs(x).max(), 2), int(f_[np.searchsorted(c, .5)]), int(f_[np.searchsorted(c, .9)])])

j = lambda a=.04: 1 + rng.uniform(-a, a)

# ---------------------------------------------------------------- swings
PEAKS = {"light": 3, "medium": 5, "heavy": 8}  # frames of 1/60 s from the start to the loudest moment
swish = [load(f"{W}/{n}.wav") for n in ("Swish 1", "Swish 2", "Swish 3", "Swish 4", "Swish 6", "Classic Swish 1", "Classic Swish 2")]
deep = [load(f"{W}/{n}.wav") for n in ("Whistle 2", "Whistle 3", "Whistle 5", "Whistle 6")]
def swing(kind, limb, i):
    p = PEAKS[kind] / 60
    long, centre, rms = {"light": (.16, 1900, -25), "medium": (.26, 1350, -22), "heavy": (.40, 900, -19)}[kind]
    if limb == "kick": centre *= .74; long *= 1.15; rms += 1
    a = air(long, p, centre * j(.08), .55)
    real = pitch(swish[(i * 2 + (limb == "kick")) % len(swish)], {"light": 1.15, "medium": .95, "heavy": .72}[kind] * j(.05) * (.88 if limb == "kick" else 1))
    low = pitch(deep[i % len(deep)], {"light": 1.2, "medium": .95, "heavy": .7}[kind] * j(.05))
    place = lambda x: (x[max(0, int(env(x).argmax() - p * SR)):], max(0, p - env(x).argmax() / SR))
    r_, rd = place(real); l_, ld = place(low)
    out = mix((a, .8, 0), (cut(r_, long, 0), .6, rd), (cut(l_, long, 0), .25 if kind == "light" else .45, ld), length=long + .05)
    save(f"Swing/swing_{limb}_{kind}_{i + 1}", band(out, 90, 9000), rms, fade=.05, start_fade=.004)
for limb in ("punch", "kick"):
    for kind in PEAKS:
        for i in range(4): swing(kind, limb, i)
for i in range(3):  # one turn of a spinning kick
    p = 6 / 60; save(f"Swing/spin_{i + 1}", mix((air(.36, p, 620 * j(.06), .6), 1, 0), (cut(pitch(deep[i], .62), .3), .5, .05), length=.38), -20, fade=.08, start_fade=.004)
for i in range(2):  # a rising uppercut: the air goes up with the fist
    a = air(.55, 8 / 60, 1000 * j(.05), .5); b = air(.55, .30, 2100 * j(.05), .4)
    save(f"Swing/rise_{i + 1}", mix((a, 1, 0), (b, .45, 0)), -19, fade=.12, start_fade=.004)

# ---------------------------------------------------------------- impacts
punch_m = [load(f"{K}/impactPunch_medium_00{i}.ogg") for i in range(5)]
punch_h = [load(f"{K}/impactPunch_heavy_00{i}.ogg") for i in range(5)]
soft = [load(f"{K}/impactSoft_heavy_00{i}.ogg") for i in range(5)]
slap = [load(f"{M}/Slap the Melon {i}.wav") for i in (3, 1, 2)] + [load(f"{B}/bfh1_hit_{n}.ogg") for n in ("01", "03", "08", "06")]
meat = [load(f"{B}/bfh1_hit_{n}.ogg") for n in ("02", "07")] + [load(f"{M}/Hammer Strike.wav")]
def hit(name, i, low, lowlen, body, slapgain, bright, rms, long, crunch=0.0, k=1.6):
    # weight, body, knuckles (so that a phone speaker still has a hit to play), skin, crack
    layers = [(thump(low * 2.6 * j(), low * j(), lowlen), .62, .001),
              (cut(pitch(body[i % len(body)], j(.05)), long), .6, 0),
              (thump(1150 * j(.08), 330 * j(.08), .07, .012), .55, 0),
              (noise(long, 380, 1500, long / 7), .75, 0),
              (band(cut(pitch(slap[(i * 3) % len(slap)], j(.08)), .09), 700, bright + 1500), slapgain * 1.5, 0),
              (noise(.06, 1300, bright + 1500, .013), slapgain * 1.3, 0)]
    if crunch: layers.append((band(cut(pitch(meat[i % len(meat)], .85 * j()), long), 120, 2600), crunch, .008))
    save(f"Hit/{name}_{i + 1}", drive(mix(*layers), k), rms, fade=.06)
for i in range(5):
    hit("hit_light", i, 115, .11, punch_m, .75, 5200, -17, .13)
    # a blow to the head is all skin and crack, one to the body has more weight and crunch
    hit("hit_medium_head", i, 104, .15, punch_m, .95, 5600, -14.5, .17, .1)
    hit("hit_medium_body", i, 84, .19, punch_m, .55, 3800, -14.5, .20, .5)
    hit("hit_heavy_head", i, 76, .24, punch_h, .95, 5400, -12, .24, .25, 2.0)
    hit("hit_heavy_body", i, 60, .30, punch_h, .55, 3600, -12, .30, .75, 2.0)
for i in range(4): hit("hit_special", i, 60, .30, punch_h, .75, 4600, -11.5, .30, .55, 2.2)
for i in range(3): hit("hit_rapid", i, 100, .12, punch_h, .65, 4600, -15.5, .12, .2)
for i in range(2): hit("hit_finish", i, 48, .55, punch_h, .8, 5000, -9.5, .5, .7, 2.6)

# blocks: arms and cloth take it, so no slap of skin and no crunch
leather = load(f"{R}/dropLeather.ogg"); cloths = [load(f"{R}/cloth{i}.ogg") for i in (1, 2, 3, 4)]
for kind, low, rms, long in (("light", 170, -20, .10), ("medium", 135, -18, .14), ("heavy", 100, -15.5, .20)):
    for i in range(3):
        x = mix((thump(low * 1.8 * j(), low * j(), long), .8, 0), (band(cut(pitch(soft[i], 1.5 * j()), long), 60, 1200), .7, 0),
                (noise(.08, 300, 1500, .020), .9, 0), (band(cut(pitch(leather, 1.2 * j()), long + .05), 150, 2600), .4, .006))
        save(f"Block/block_{kind}_{i + 1}", drive(x, 1.3), rms, fade=.05)

# ---------------------------------------------------------------- throws, falls, floor
for i in range(3):  # hands close on cloth
    save(f"Throw/grab_{i + 1}", mix((band(cut(pitch(cloths[i], 1.25 * j()), .22), 180), .8, 0), (band(cut(slap[3 + i], .06), 300, 2600), .7, 0), (cut(pitch(soft[i], 1.6), .08), .5, 0)), -19, fade=.05)
for i in range(2):
    save(f"Throw/break_{i + 1}", mix((band(cut(slap[1 + i], .08), 500, 4500), .9, 0), (cut(pitch(soft[i], 1.7), .1), .7, 0), (cut(cloths[i + 1], .25), .5, .03)), -17, fade=.05)
def fall(name, i, low, rms, second, dust=.35):
    x = mix((thump(low * 2 * j(), low * j(), .34), 1, 0), (cut(pitch(soft[i % 5], .8 * j()), .35), .8, 0), (cut(pitch(punch_h[(i + 2) % 5], .75 * j()), .3), .6, .004),
            (noise(.22, 220, 2600, .05), dust * 1.8, .002), (cut(pitch(cloths[i % 4], .9 * j()), .4), .4, .02),
            (cut(pitch(soft[(i + 1) % 5], 1.15 * j()), .2), .45 if second else 0, .085 * j(.2)))
    save(f"Fall/{name}_{i + 1}", drive(x, 1.6), rms, fade=.1)
for i in range(4): fall("fall_floor", i, 58, -14, True)
for i in range(3): fall("slam_floor", i, 46, -11, True, .5)
for i in range(2): fall("wall", i, 62, -12, False, .6)
for i in range(3): fall("knees", i, 95, -20, True, .2)
walk = [load(f"{K}/footstep_concrete_00{i}.ogg") for i in range(5)] + [load(f"{K}/footstep_carpet_00{i}.ogg") for i in (0, 1, 3)]
for i in range(6):  # bare feet: the heel and a little skin, no shoe
    x = mix((band(cut(pitch(walk[i], .85 * j()), .14), 70, 1700), .9, 0), (thump(150, 85 * j(), .07), .5, 0))
    save(f"Floor/step_{i + 1}", x, -29, fade=.04)
for i in range(3):
    save(f"Floor/dash_{i + 1}", mix((band(noise(.20, 250, 2400, .06), 250, 2400), .6, .0), (band(cut(walk[i], .16), 80, 1800), .8, 0), (air(.3, .06, 700, .5), .5, 0)), -23, fade=.08)
    save(f"Floor/land_{i + 1}", mix((thump(140 * j(), 72 * j(), .13), .9, 0), (band(cut(pitch(soft[i], 1.2), .16), 60, 1500), .6, 0), (band(cut(walk[i + 1], .14), 100, 2200), .6, .012), (cut(cloths[i], .3), .3, .02)), -20, fade=.06)
for i in range(2):
    save(f"Floor/jump_{i + 1}", mix((band(cut(walk[i + 2], .12), 90, 1900), .7, 0), (air(.3, .07, 800, .55), .6, 0), (cut(cloths[i + 1], .3), .5, .01)), -24, fade=.08)
    save(f"Floor/knee_{i + 1}", mix((thump(150, 62 * j(), .2), 1, 0), (cut(pitch(soft[i + 1], .95), .2), .8, 0), (cut(pitch(punch_m[i], .8), .14), .5, .045), (band(noise(.18, 250, 2300, .05), 250, 2300), .35, .003), (cut(cloths[i], .35), .35, .03)), -17, fade=.08)
for i in range(5):
    save(f"Cloth/cloth_{i + 1}", band(cut(pitch(cloths[i % 4], (1.0, .9, 1.1, 1.0, 1.2)[i] * j()), .34), 140, 6500), -29, fade=.12)

# ---------------------------------------------------------------- voices
def voice(who, kind, i, path, k, rms, stretch=None):
    x = load(path); e = env(x, 8); a = max(0, int(np.argmax(e > e.max() * (.3 if 'hurt' not in kind and kind != 'ko' else .2))) - int(.018 * SR)); z = len(e) - int(np.argmax(e[::-1] > e.max() * .03))
    x = pitch(x[a:z], k)
    save(f"Voice/{who}/{kind}_{i}", band(x, 85, 11000), rms, fade=.06, start_fade=.012)
kaito = {"effort_light": [("dash_1", 1.04), ("dash_2", 1.0), ("jump_2", 1.0)], "effort_heavy": [("jump_1", .97), ("jump_2", .93), ("dash_1", .94)],
         "hurt_light": [("pain25", 1.0), ("pain50", 1.03), ("pain75", 1.0)], "hurt_heavy": [("pain100", 1.0), ("pain75", .94), ("pain50", .94)],
         "shout": [("pain100", .92), ("jump_1", .90)], "ko": [("death", .97)]}
ren = {"effort_light": [("human_01", 1.0), ("human_02", 1.0), ("human_05", 1.06)], "effort_heavy": [("human_06", 1.0), ("human_05", .97), ("human_02", .93)],
       "hurt_light": [("human_03", .97), ("human_07", 1.05), ("human_01", .92)], "hurt_heavy": [("human_07", .97), ("human_03", .90), ("human_06", .93)],
       "shout": [("human_08", .96), ("human_04", .92)], "ko": [("human_08", .84)]}
level = {"effort_light": -23, "effort_heavy": -20, "hurt_light": -22, "hurt_heavy": -19, "shout": -17, "ko": -17}
for who, table, folder in (("Kaito", kaito, VM), ("Ren", ren, VH)):
    for kind, takes in table.items():
        for i, (f, k) in enumerate(takes): voice(who, kind, i + 1, f"{folder}/{f}.ogg", k, level[kind])

with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "moves_report.csv"), "w", newline="") as f:
    w = csv.writer(f); w.writerow("name seconds peak_ms loud_db peak med_hz p90_hz".split()); w.writerows(report)
for r in report: print(*r)
print(len(report), "sounds")
