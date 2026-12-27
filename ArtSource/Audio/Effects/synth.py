"""Building blocks for the fight effect sounds. Everything is made from noise and sine waves."""
import numpy as np
from scipy import signal
SR = 48000

def n(sec): return int(round(sec * SR))
def t_(sec): return np.arange(n(sec)) / SR
def curve(points, x):
    """Straight lines through (time, value) points."""
    p = np.array(points, float); return np.interp(x, p[:, 0], p[:, 1])
def lcurve(points, x):
    p = np.array(points, float); return np.exp(np.interp(x, p[:, 0], np.log(np.maximum(p[:, 1], 1e-6))))
def ad(sec, attack, decay, hold=0.0):
    """Attack, optional hold, then exponential fall (decay = seconds to -60 dB)."""
    t = t_(sec); e = np.minimum(t / max(attack, 1e-5), 1.0)
    e *= np.where(t > attack + hold, np.exp(-6.91 * (t - attack - hold) / decay), 1.0)
    f = min(n(0.008), len(e)); e[-f:] *= np.linspace(1, 0, f); return e

def filt(x, lo=None, hi=None, order=2):
    if lo: x = signal.sosfilt(signal.butter(order, lo, 'hp', fs=SR, output='sos'), x, axis=-1)
    if hi: x = signal.sosfilt(signal.butter(order, min(hi, 23000), 'lp', fs=SR, output='sos'), x, axis=-1)
    return x

def painted(rng, sec, bands, width=0.5, tilt=0.0):
    """Stereo noise coloured over time. bands = [(centre points, width in octaves, gain points)]."""
    N = n(sec); pad = 2048
    mid = rng.standard_normal(N + pad); out = []
    f = None
    for ch in range(2):
        x = np.sqrt(1 - width) * mid + np.sqrt(width) * rng.standard_normal(N + pad)
        f, tt, Z = signal.stft(x, SR, nperseg=1024, noverlap=768)
        G = np.zeros(Z.shape); lf = np.log2(np.maximum(f, 20))[:, None]
        for c, w, g in bands:
            cc = np.log2(lcurve(c, tt))[None, :]; gg = curve(g, tt)[None, :]
            G += gg * np.exp(-0.5 * ((lf - cc) / (w / 2)) ** 2)
        if tilt: G *= (np.maximum(f, 20)[:, None] / 1000) ** tilt
        _, y = signal.istft(Z * G, SR, nperseg=1024, noverlap=768); out.append(y[:N])
    return np.array(out)

def bubbles(rng, sec, count, f_lo, f_hi, when=(0.0, 0.5), rise=0.5, q=14, width=0.6, skew=2.0):
    """Water: many small ringing air bubbles, each rising in pitch."""
    N = n(sec); out = np.zeros((2, N))
    for _ in range(count):
        t0 = when[0] + (when[1] - when[0]) * rng.random() ** skew
        f0 = np.exp(rng.uniform(np.log(f_lo), np.log(f_hi)))
        d = min(q / f0 * rng.uniform(0.6, 1.6), 0.25); L = n(d * 1.2); i = n(t0)
        if i >= N: continue
        t = np.arange(L) / SR
        ph = 2 * np.pi * (f0 * t + f0 * rise * rng.uniform(0.3, 1.3) * t * t / (2 * d))
        s = np.sin(ph) * np.exp(-5 * t / d) * np.minimum(t / 0.0012, 1)
        s *= (f_lo / f0) ** 0.45 * rng.uniform(0.3, 1)
        p = 0.5 + (rng.random() - 0.5) * width; m = min(L, N - i)
        out[0, i:i + m] += s[:m] * np.cos(p * np.pi / 2); out[1, i:i + m] += s[:m] * np.sin(p * np.pi / 2)
    return out

def crackle(rng, sec, rate_pts, f_lo=900, f_hi=7000, width=0.8):
    """Fire: sharp random pops of very different strength."""
    N = n(sec); out = np.zeros((2, N)); t = 0.0
    while True:
        r = max(curve(rate_pts, t), 0.5); t += rng.exponential(1 / r); i = n(t)
        if i >= N: break
        f0 = np.exp(rng.uniform(np.log(f_lo), np.log(f_hi))); d = rng.uniform(0.002, 0.012); L = n(d * 4)
        u = np.arange(L) / SR
        s = (np.sin(2 * np.pi * f0 * u) * 0.6 + rng.standard_normal(L) * 0.7) * np.exp(-u / d)
        s *= rng.pareto(2.2) * 0.25 + 0.08; s = np.clip(s, -1.3, 1.3)
        p = 0.5 + (rng.random() - 0.5) * width; m = min(L, N - i)
        out[0, i:i + m] += s[:m] * np.cos(p * np.pi / 2); out[1, i:i + m] += s[:m] * np.sin(p * np.pi / 2)
    return out

def tone(sec, f_pts, env, kind='sine', detune=0.0, fm=None):
    """Pitched layer. fm = (ratio, depth points)."""
    t = t_(sec); f = lcurve(f_pts, t); out = []
    for s in (-1, 1):
        ph = 2 * np.pi * np.cumsum(f * (1 + s * detune)) / SR
        if fm: ph = ph + curve(fm[1], t) * np.sin(ph * fm[0])
        x = np.sin(ph) if kind == 'sine' else sum(np.sin(k * ph) / k for k in range(1, 14))
        out.append(x * env)
    return np.array(out)

def boom(sec, f0, f1, drop, decay, drive=1.5):
    t = t_(sec); f = f1 + (f0 - f1) * np.exp(-t / drop)
    x = np.sin(2 * np.pi * np.cumsum(f) / SR) * ad(sec, 0.003, decay)
    y = np.tanh(x * drive) / np.tanh(drive)
    return np.tile(0.5 * y + 0.8 * filt(np.tanh(6 * x) * ad(sec, .002, decay * .6), 150, 1400), (2, 1))   # overtones keep it audible on small speakers

def bell(rng, sec, f0, partials, decay, spread=0.002):
    """Metal: partials = [(ratio, level, decay factor)]."""
    t = t_(sec); out = np.zeros((2, len(t)))
    for r, a, d in partials:
        for ch in range(2):
            out[ch] += a * np.sin(2 * np.pi * f0 * r * (1 + rng.uniform(-spread, spread)) * t + rng.uniform(0, 6.28)) * np.exp(-6.91 * t / (decay * d))
    return out * np.minimum(t / 0.002, 1)
BOWL = [(1, 1, 1), (2.71, .6, .7), (5.15, .3, .45), (8.43, .14, .25)]
GONG = [(1, 1, 1), (1.48, .7, .9), (1.93, .6, .8), (2.54, .55, .65), (3.11, .4, .5), (4.27, .33, .4), (5.6, .25, .3), (7.3, .2, .2)]

def flutter(rng, sec, rate, depth):
    """Uneven flame-like movement, 1 +- depth."""
    k = max(int(sec * rate) + 4, 4); p = rng.uniform(-1, 1, k)
    from scipy.interpolate import CubicSpline
    return 1 + depth * np.clip(CubicSpline(np.arange(k), p)(np.linspace(0, k - 1.01, n(sec))), -1, 1)

def room(rng, x, sec=0.6, wet=0.15, dark=5000, pre=0.012):
    L = n(sec); t = np.arange(L) / SR
    ir = rng.standard_normal((2, L)) * np.exp(-6.91 * t / sec)
    ir = filt(ir, 180, dark); ir /= np.sqrt((ir ** 2).sum(axis=1, keepdims=True))
    y = np.array([signal.fftconvolve(x[c], ir[c]) for c in range(2)])
    y = np.pad(y, ((0, 0), (n(pre), 0))); d = np.pad(x, ((0, 0), (0, y.shape[1] - x.shape[1])))
    return d + wet * y

def mix(sec, *layers):
    """layers = (sound, start seconds, gain)."""
    out = np.zeros((2, n(sec)))
    for x, at, g in layers:
        if x.ndim == 1: x = np.tile(x, (2, 1))
        i = n(at); m = min(x.shape[1], out.shape[1] - i)
        if m > 0: out[:, i:i + m] += g * x[:, :m]
    return out

def unit(x): return x / (np.abs(x).max() + 1e-9)

def trim(x, db=-55, keep=0.0):
    e = np.abs(x).max(axis=0); thr = e.max() * 10 ** (db / 20); idx = np.nonzero(e > thr)[0]
    end = min(max(idx[-1] + n(0.02), n(keep)), x.shape[1]); x = x[:, :end].copy()
    f = min(n(0.015), end); x[:, -f:] *= np.linspace(1, 0, f); return x

def loopable(x, fade=0.25):
    """Cross-fade the end into the start so it repeats without a click."""
    f = n(fade); a = np.sin(np.linspace(0, np.pi / 2, f)); y = x[:, :-f].copy()
    y[:, :f] = x[:, :f] * a + x[:, -f:] * a[::-1]; return y

_b, _a = None, None
def loudness(x):
    """Loudest 100 ms, weighted roughly like hearing (dB)."""
    y = filt(x, 150); hs = filt(y, 1500, None, 1); y = y + 0.6 * hs
    p = (y ** 2).sum(axis=0); w = n(0.1)
    if len(p) < w: p = np.pad(p, (0, w - len(p)))
    c = np.cumsum(np.pad(p, (1, 0))); return 10 * np.log10((c[w:] - c[:-w]).max() / w + 1e-12)

def master(x, target, ceiling=-1.0):
    x = x * 10 ** ((target - loudness(x)) / 20); c = 10 ** (ceiling / 20); a = 0.6 * c
    m = np.abs(x); over = m > a
    x = np.where(over, np.sign(x) * (a + (c - a) * np.tanh((m - a) / (c - a))), x)
    return x
