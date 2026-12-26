"""Smaller things that give the wide street its life: lanterns and little flags across it, banners, a cat, a bench, bins."""

from street import *


def string(m, a, b, sag, n, seed):
    """A cord with paper lanterns and little flags on it."""
    r = random.Random(seed)
    cord = wire(m, a, b, sag, BL, 0.012, n * 2, sway=0)
    for i, p in enumerate(cord[1:-1]):
        phase = r.random()
        m.move = hangs(p.z, 0.5, 0.55, phase)
        if i % 2 == 0:
            m.lathe(p - V3((0, 0, 0.27)), [(0.07, -0.16), (0.15, -0.1), (0.17, 0), (0.15, 0.1), (0.07, 0.16)], WH if i % 4 else GY, 12)
            for z in (-0.43, -0.11):
                m.tube(p + V3((0, 0, z - 0.02)), p + V3((0, 0, z + 0.02)), 0.075, 0.075, BL, 10)
        else:
            m.tri(p + V3((-0.12, 0, 0)), p + V3((0.12, 0, 0)), p + V3((0, 0, -0.3)), LG if i % 4 == 1 else DK)
        m.move = still


def banner(m, x, y, text, tone, letter, side):
    """A tall cloth on a pole that the wind takes at its free edge."""
    m.tube((x, y, 0.1), (x, y, 3.3), 0.028, 0.022, PO, 6)
    m.tube((x, y, 3.2), (x + side * 0.62, y, 3.2), 0.014, 0.014, PO, 5)
    cloth, tall = sign(text, tone, letter, True, "b", None, emit=0)
    m.move = lambda p: (min(1, abs(p[0] - x) * 1.3) * 0.8 * min(1, (3.3 - p[2])), (x * 0.37) % 1, 0)
    a, b = sorted((x + side * 0.03, x + side * 0.61))
    for k in range(4):  # in bands, so that it can bend
        z0, z1 = 0.75 + k * 0.6, 1.35 + k * 0.6
        m.quad((a, y, z0), (b, y, z0), (b, y, z1), (a, y, z1), cloth, uv=((0, k / 4), (1, k / 4), (1, (k + 1) / 4), (0, (k + 1) / 4)))
    m.move = still
    m.lathe((x, y, 0.1), [(0.17, 0), (0.17, 0.09), (0.05, 0.14)], DK, 10)


def cat(m, x, y, z):
    m.lathe((x, y, z), [(0.1, 0), (0.12, 0.07), (0.09, 0.2), (0.055, 0.27)], BL, 10)
    m.ball((x, y - 0.03, z + 0.33), 0.075, BL, 1.05, 0.9, 10)
    for s in (-1, 1):
        m.tri((x + s * 0.065, y - 0.02, z + 0.37), (x + s * 0.02, y - 0.02, z + 0.39), (x + s * 0.05, y - 0.02, z + 0.45), BL)
        m.quad(
            (x + s * 0.028 - 0.012, y - 0.104, z + 0.33),
            (x + s * 0.028 + 0.012, y - 0.104, z + 0.33),
            (x + s * 0.028 + 0.012, y - 0.102, z + 0.35),
            (x + s * 0.028 - 0.012, y - 0.102, z + 0.35),
            WH,
        )
    m.move = lambda p: (min(1, max(0, z + 0.05 - p[2]) * 1.6), 0.3, 0)
    m.tube((x + 0.07, y - 0.06, z + 0.03), (x + 0.12, y - 0.1, z - 0.22), 0.022, 0.02, BL, 6)
    m.tube((x + 0.12, y - 0.1, z - 0.22), (x + 0.07, y - 0.1, z - 0.36), 0.02, 0.012, BL, 6)
    m.move = still


def bench(m, x, y):
    for k in range(3):
        m.box(x - 0.75, x + 0.75, y + k * 0.14, y + k * 0.14 + 0.11, 0.5, 0.55, LG)
    for k in range(2):
        m.box(x - 0.75, x + 0.75, y + 0.44, y + 0.48, 0.66 + k * 0.17, 0.78 + k * 0.17, LG)
    for s in (-1, 1):
        m.box(x + s * 0.6 - 0.03, x + s * 0.6 + 0.03, y, y + 0.46, 0.1, 0.5, DK)
        m.box(x + s * 0.6 - 0.03, x + s * 0.6 + 0.03, y + 0.42, y + 0.47, 0.5, 0.98, DK)


def bins(m, x, y):
    for k, tone in enumerate((GY, WH)):
        a = x + k * 0.5
        m.lathe((a, y, 0.1), [(0.19, 0), (0.22, 0.78), (0.23, 0.8)], tone, 14)
        m.lathe((a, y, 0.9), [(0.24, 0), (0.22, 0.07), (0.05, 0.12)], DK, 14)
        m.disc((a, y - 0.215, 0.62), (0, 1, 0), 0.08, BL, 14, 0.03)


AT[0] = "Front"
m = M2("extras")
string(m, (-(W2 - 0.32), 5.25, 6.9), (-13.5, 5.6, 6.5), 0.55, 7, 1)
string(m, (W2 - 0.32, 5.25, 6.9), (13.5, 5.6, 6.5), 0.55, 7, 2)
string(m, (-(W2 - 0.32), 5.35, 6.55), (W2 - 0.32, 5.35, 6.55), 0.5, 7, 3)
for x, text, tone, letter, side in (
    (-5.35, "格闘祭", INK, PAP, -1),
    (5.3, "格闘祭", INK, PAP, 1),
    (-9.0, "生麦酒", PAP, INK, 1),
    (9.2, "大安売", PAP, INK, -1),
    (13.4, "営業中", INK, PAP, 1),
    (-14.2, "格闘祭", PAP, INK, 1),
):
    banner(m, x, 4.95, text, tone, letter, side)
cat(m, 7.6, 5.75, 2.05)
bench(m, -8.2, 5.35)
bench(m, 11.6, 5.35)
bins(m, 8.6, 5.55)
bins(m, -12.9, 5.55)
keep(m)
