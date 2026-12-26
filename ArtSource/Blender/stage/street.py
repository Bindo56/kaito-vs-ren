"""
The black and white ink street: the wide street the fight is on, and the narrow one that runs away from it, which the fighters
come out of in the entrance. Everything is made here from quads and drawn pictures, without bought or downloaded models.

    python3 street.py            needs: pip install bpy pillow numpy, and the five open fonts named in README.md

Axes here: x along the fight, y up the narrow street, z up, in metres. In Unity that is x, z, y.
What moves is only marked here (see Mesh.move and people.py); the shader ConceptHaus/Stage/Ink moves it.
"""

import sys, os

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ink_art import *

V3 = Vector
W2 = 4.5  # half the width of the narrow street
BACK_Y = -14.2  # the fronts on the other side of the wide street, behind the camera of the fight
R = random.Random(21)

# The parts the stage is exported in. "Front" is what the fight is seen against and what throws shadows.
CHUNKS = {name: [] for name in ("Ground", "Front", "Street", "Back", "Far", "Tram", "Crowd", "Flyers")}
AT = ["Ground"]
BACKSIDE = False


def keep(m):
    if m.v:
        CHUNKS[AT[0]].append(m)


def zone(M):
    y = M.translation.y
    AT[0] = "Back" if BACKSIDE else "Front" if y < 14 else "Street"


def hangs(top, length, amount, phase):
    """Cloth or a lantern that hangs from a height and swings more the lower it is."""
    return lambda p: (min(1, max(0, (top - p[2]) / length) * amount), phase % 1, 0)


WALL = [flat(f"wall{i}", c) for i, c in enumerate(["#f4f1ea", "#e8e4da", "#d9d5cb", "#cbc7bd"])]
TR = flat("trim", "#8f8c86")
DK = flat("dark", "#2b2a2e", 0.4)
PO = flat("pole", "#4b4946")
WH = flat("white", PAP)
BL = flat("black", "#121116")
GY = flat("grey", "#a9a59d")
RD = flat("red", RED)
GL = flat("glassd", "#55524e", 0.3)
LG = flat("lgrey", "#dedad0")
LEAF = [flat(f"leaf{i}", c) for i, c in enumerate(["#3c3a37", "#5d5b57", "#8b8882"])]


class M2(Mesh):
    def tex(s, a, b, c, d, mat, sz=1.6):
        A, B, D = V3(a), V3(b), V3(d)
        u = (B - A).length / sz
        v = (D - A).length / sz
        s.quad(a, b, c, d, mat, uv=((0, 0), (u, 0), (u, v), (0, v)))

    def disc(s, c, ax, r, mat, n=16, tk=0.06):
        c = V3(c)
        ax = V3(ax).normalized()
        s.tube(c - ax * tk / 2, c + ax * tk / 2, r, r, mat, n)

    def ring(s, c, ax, r, t, mat, n=18):
        c = V3(c)
        ax = V3(ax).normalized()
        u = ax.orthogonal().normalized()
        w = ax.cross(u)
        P = [c + (u * math.cos(2 * math.pi * i / n) + w * math.sin(2 * math.pi * i / n)) * r for i in range(n)]
        for i in range(n):
            s.tube(P[i], P[(i + 1) % n], t, t, mat, 5, False)

    def ball(s, c, r, mat, sx=1, sz=1, n=10):
        s.lathe(c, [(r * math.sin(math.pi * k / 7) + 1e-4, -r * sz * math.cos(math.pi * k / 7)) for k in range(8)], mat, n, sx=sx)


SG = [
    ("カメラ館", RED, PAP),
    ("薬", PAP, RED),
    ("本", "#2d2b2b", PAP),
    ("眼鏡", PAP, "#2d2b2b"),
    ("喫茶", "#2d2b2b", PAP),
    ("ラーメン", RED, PAP),
    ("不動産", PAP, "#2d2b2b"),
    ("食堂", PAP, RED),
    ("時計", "#5a5753", PAP),
    ("居酒屋", "#2d2b2b", PAP),
    ("拳法道場", PAP, "#2d2b2b"),
    ("質屋", RED, PAP),
    ("整体", PAP, "#2d2b2b"),
    ("歯科", "#5a5753", PAP),
    ("麻雀", PAP, RED),
    ("古着", "#2d2b2b", PAP),
]


def sg(i, vert=True, sub=None):
    t, b, f = SG[i % len(SG)]
    return sign(t, b, f, vert, ["d", "b", "r", "k"][i % 4], f, emit=0, sub=sub)


def ac(m, x, y, z, r):
    m.box(x, x + 0.82, y - 0.34, y, z, z + 0.62, LG, front=fan())
    [m.box(x + q, x + q + 0.05, y - 0.34, y, z - 0.12, z, TR) for q in (0.08, 0.7)]
    m.tube((x + 0.86, y - 0.1, z + 0.2), (x + 1.0, y - 0.05, z + 0.1), 0.035, 0.035, GY, 6)
    m.tube((x + 1.0, y - 0.05, z + 0.1), (x + 1.0, y - 0.05, z - 1.8), 0.035, 0.035, GY, 6)


def plant(m, x, y, r, s=1):
    m.lathe((x, y, 0), [(0.1 * s, 0), (0.15 * s, 0.22 * s), (0.17 * s, 0.24 * s)], r.choice([DK, WH, GY]), 8)
    for q in range(16):
        a = r.uniform(0, 6.28)
        l = r.uniform(0.22, 0.5) * s
        t = r.uniform(0.3, 1.2)
        b = V3((x, y, 0.24 * s))
        e = b + V3((math.cos(a) * math.cos(t), math.sin(a) * math.cos(t), math.sin(t))) * l
        n = V3((-math.sin(a), math.cos(a), 0)) * 0.045 * s
        m.move = lambda p, z=b.z, a=a: (min(1, max(0, p[2] - z) * 0.5), a / 6.3, 0)
        m.quad(b - n * 0.4, (b + e) / 2 - n + V3((0, 0, 0.05)), e, (b + e) / 2 + n + V3((0, 0, 0.05)), r.choice(LEAF))
        m.move = still


KINDS = ["ramen", "camera", "books", "drug", "game"]


def facade(w, floors, M, seed, d=8.0, signs=True, kind=None, maxsign=12):
    r = random.Random(seed)
    m = M2(f"b{seed}")
    m.M = M
    zone(M)
    pat = pattern(r.choice(["brick", "tile", "panel", "ribs", "panel", "brick"]))
    wall = r.choice(WALL)
    fh = 3.0
    g = 3.35
    H = g + fh * floors
    kind = kind or KINDS[seed % 5]
    m.tex((0, 0, g), (w, 0, g), (w, 0, H), (0, 0, H), pat, 1.6)
    m.quad((w, 0, g), (w, d, g), (w, d, H), (w, 0, H), wall)
    m.quad((0, d, g), (0, 0, g), (0, 0, H), (0, d, H), wall)
    m.quad((0, 0, H), (w, 0, H), (w, d, H), (0, d, H), wall)
    m.quad((0, d, g), (w, d, g), (w, 0, g), (0, 0, g), GY)
    m.box(0, w, 0.9, max(d, 0.95), 0, g, wall)
    pt = pattern("tile")
    for a in (0, w - 0.42):
        m.tex((a, 0, 0), (a + 0.42, 0, 0), (a + 0.42, 0, g), (a, 0, g), pt, 0.9)
        m.tex((a + 0.42, 0, 0), (a + 0.42, 0.9, 0), (a + 0.42, 0.9, g), (a + 0.42, 0, g), pt, 0.9)
        m.tex((a, 0.9, 0), (a, 0, 0), (a, 0, g), (a, 0.9, g), pt, 0.9)
    k = max(1, round((w - 0.8) / 2.7))
    sw = (w - 0.84) / k
    door = r.randrange(k)
    for i in range(k):
        x0 = 0.42 + i * sw
        x1 = x0 + sw
        m.box(x0, x1, 0.62, 0.9, 0, 0.42, pt if i != door else GY)
        m.quad((x0 + 0.05, 0.84, 0.42), (x1 - 0.05, 0.84, 0.42), (x1 - 0.05, 0.84, g - 0.42), (x0 + 0.05, 0.84, g - 0.42), shopfront(kind, (seed * 3 + i) % 4))
        for a in (x0, x1 - 0.07):
            m.box(a, a + 0.07, 0.7, 0.86, 0, g - 0.35, DK)
        m.box(x0, x1, 0.7, 0.86, g - 0.95, g - 0.89, DK)
        m.box(x0, x1, 0.6, 0.88, g - 0.42, g - 0.3, DK)
        if i == door:
            c = (x0 + x1) / 2
            m.box(x0 + 0.1, x1 - 0.1, 0.66, 0.84, 0, 2.3, DK)
            [
                m.quad(
                    (c + q * (sw / 2 - 0.2) if q < 0 else c + 0.04, 0.65, 0.12),
                    (c - 0.04 if q < 0 else c + q * (sw / 2 - 0.2), 0.65, 0.12),
                    (c - 0.04 if q < 0 else c + q * (sw / 2 - 0.2), 0.65, 2.2),
                    (c + q * (sw / 2 - 0.2) if q < 0 else c + 0.04, 0.65, 2.2),
                    GL,
                )
                for q in (-1, 1)
            ]
            [m.box(c + q * 0.12 - 0.02, c + q * 0.12 + 0.02, 0.6, 0.65, 0.9, 1.4, WH) for q in (-1, 1)]
            p = poster(seed + i)
            m.quad((c + 0.25, 0.64, 1.35), (c + 0.72, 0.64, 1.35), (c + 0.72, 0.64, 2.02), (c + 0.25, 0.64, 2.02), p)
            if kind == "ramen":
                n = 5
                for q in range(n):
                    a = x0 + 0.12 + q * (sw - 0.24) / n
                    b = a + (sw - 0.24) / n - 0.03
                    m.move = hangs(g - 0.6, 0.95, 0.35, q * 0.11)
                    m.quad(
                        (a, 0.5, g - 1.55),
                        (b, 0.55, g - 1.55),
                        (b, 0.5, g - 0.6),
                        (a, 0.5, g - 0.6),
                        sign("麺処中華屋"[q], RED if seed % 2 else "#2d2b2b", PAP, True, "b", None, emit=0)[0],
                    )
                    m.move = still
                m.tube((x0 + 0.05, 0.5, g - 0.58), (x1 - 0.05, 0.5, g - 0.58), 0.025, 0.025, PO, 6)
    m.box(-0.02, w + 0.02, -0.1, 0.9, 0, 0.1, GY)
    if kind == "ramen":
        for q in (0.25, w - 0.25):
            m.move = hangs(g - 0.6, 0.8, 0.4, q)
            lantern(m, (q, -0.32, g - 1.0), 0.26, 0.66, lantern_mat("麺" if q < 1 else "酒", RED if q < 1 else PAP, PAP if q < 1 else INK, 0), BL)
            m.move = still
            m.box(q - 0.02, q + 0.02, -0.34, 0, g - 0.6, g - 0.56, PO)
    s, a = sg(seed * 5 + {"ramen": 5, "camera": 0, "books": 2, "drug": 1, "game": 10}[kind] - seed * 5, False)
    sh = min(0.85, (w - 1.2) / a)
    sw2 = sh * a
    x0 = (w - sw2) / 2
    m.box(0.05, w - 0.05, -0.16, 0, g - 0.28, g + 0.72, LG)
    m.box(0.05, w - 0.05, -0.18, -0.16, g + 0.68, g + 0.74, DK)
    m.box(0.05, w - 0.05, -0.18, -0.16, g - 0.3, g - 0.24, DK)
    m.quad((x0, -0.17, g - 0.2), (x0 + sw2, -0.17, g - 0.2), (x0 + sw2, -0.17, g - 0.2 + sh), (x0, -0.17, g - 0.2 + sh), s)
    for q in range(int(w / 1.4)):
        x = 0.7 + q * 1.4
        m.tube((x, -0.16, g + 0.74), (x, -0.55, g + 0.95), 0.018, 0.018, PO, 5)
        m.lathe((x, -0.58, g + 0.86), [(0.1, 0), (0.05, 0.1), (0.02, 0.13)], DK, 8)
    if r.random() < 0.55 and kind != "ramen":
        n = int(w / 0.42)
        z0 = g - 0.95
        for i in range(n):
            a = 0.1 + i * (w - 0.2) / n
            b = a + (w - 0.2) / n
            c = RD if False else (WH if i % 2 else GY)
            m.quad((a, -1.15, z0), (b, -1.15, z0), (b, -0.1, g - 0.32), (a, -0.1, g - 0.32), c)
            m.quad((a, -1.15, z0 - 0.18), (b, -1.15, z0 - 0.18), (b, -1.15, z0), (a, -1.15, z0), c)
    # upper floors
    for f in range(floors):
        z = g + f * fh + 0.95
        top = z + 1.45
        st = (seed + f) % 4 if r.random() < 0.3 else seed % 4
        if top + 0.3 > H:
            continue
        m.box(-0.03, w + 0.03, -0.1, 0, g + f * fh + fh - 0.12, g + f * fh + fh, LG)
        n = max(1, int((w - 0.5) / (1.5 if st != 3 else 1.05)))
        for i in range(n):
            c = 0.25 + (i + 0.5) * (w - 0.5) / n
            hw = (w - 0.5) / n * 0.36
            z0 = z - 0.5 if st == 2 else z
            m.quad((c - hw, -0.01, z0), (c + hw, -0.01, z0), (c + hw, -0.01, top), (c - hw, -0.01, top), blinds(r.randrange(7)))
            for a, b in ((c - hw - 0.05, c - hw + 0.02), (c + hw - 0.02, c + hw + 0.05), (c - 0.02, c + 0.02)):
                m.box(a, b, -0.07, 0, z0, top, WH if st % 2 else DK)
            m.box(c - hw - 0.05, c + hw + 0.05, -0.07, 0, top - 0.02, top + 0.05, WH if st % 2 else DK)
            m.box(c - hw - 0.1, c + hw + 0.1, -0.14, 0, z0 - 0.09, z0, LG)
            if st == 1 and r.random() < 0.6:
                m.quad(
                    (c - hw - 0.1, -0.5, top + 0.06), (c + hw + 0.1, -0.5, top + 0.06), (c + hw + 0.1, -0.02, top + 0.28), (c - hw - 0.1, -0.02, top + 0.28), GY
                )
            if st != 2 and f > 0 and r.random() < 0.45:
                ac(m, c - 0.42, 0, z0 - 0.82, r)
        if st == 2:
            zb = z - 0.78
            m.box(0.12, w - 0.12, -0.95, 0, zb - 0.12, zb, LG)
            m.box(0.12, w - 0.12, -0.95, -0.9, zb + 0.95, zb + 1.02, DK)
            q = int(w / 0.17)
            for i in range(q + 1):
                a = 0.14 + i * (w - 0.3) / q
                m.box(a, a + 0.022, -0.94, -0.915, zb, zb + 0.95, DK)
            if r.random() < 0.7:  # washing line
                m.tube((0.3, -0.7, z + 1.1), (w - 0.3, -0.7, z + 1.1), 0.012, 0.012, PO, 4)
                x = 0.5
                while x < w - 1:
                    b = r.uniform(0.35, 0.6)
                    h = r.uniform(0.5, 0.85)
                    c = r.choice([WH, GY, DK])
                    m.move = hangs(z + 1.1, 0.8, 0.5, r.random())
                    m.quad((x, -0.7, z + 1.1 - h), (x + b, -0.72, z + 1.1 - h), (x + b, -0.7, z + 1.1), (x, -0.7, z + 1.1), c)
                    m.quad((x - 0.14, -0.7, z + 0.8), (x, -0.7, z + 0.72), (x, -0.7, z + 1.1), (x - 0.1, -0.7, z + 1.05), c)
                    m.quad((x + b, -0.7, z + 0.72), (x + b + 0.14, -0.7, z + 0.8), (x + b + 0.1, -0.7, z + 1.05), (x + b, -0.7, z + 1.1), c)
                    m.move = still
                    x += b + r.uniform(0.3, 0.6)
            else:
                ac(m, w * 0.6, -0.35, zb + 0.12, r)
        if r.random() < 0.3:
            p = poster(r.randrange(8))
            a = r.uniform(0.2, max(0.3, w - 1.2))
            m.quad((a, -0.05, z - 0.95), (a + 0.55, -0.05, z - 0.95), (a + 0.55, -0.05, z - 0.18), (a, -0.05, z - 0.18), p)
    a = r.choice([0.16, w - 0.16])
    m.tube((a, -0.08, g + 0.7), (a, -0.08, H), 0.055, 0.055, GY, 7)
    [m.box(a - 0.09, a + 0.09, -0.15, 0, z, z + 0.06, TR) for z in range(int(g + 1), int(H), 2)]
    P = wire(m, (0, -0.12, g + 1.0 + r.random() * 0.3), (w, -0.12, g + 1.0 + r.random() * 0.3), 0.14, PO, 0.02, 6)
    wire(m, (0, -0.14, g + 1.15), (w, -0.14, g + 0.95), 0.2, PO, 0.014, 6)
    m.box(w * 0.5 - 0.15, w * 0.5 + 0.15, -0.2, 0, g + 0.95, g + 1.3, GY)
    m.box(-0.05, w + 0.05, -0.14, 0.2, H, H + 0.45, LG)
    if d > 4:
        x = w * 0.35
        [m.tube((x + a, 2.6 + b, H), (x + a, 2.6 + b, H + 0.9), 0.05, 0.05, PO, 5) for a in (-0.6, 0.6) for b in (-0.6, 0.6)]
        m.lathe((x, 2.6, H + 0.9), [(0.95, 0), (0.95, 1.5), (0.5, 1.85), (0.05, 1.95)], WH, 14)
        [m.ring((x, 2.6, H + q), (0, 0, 1), 0.96, 0.02, TR, 14) for q in (1.2, 1.8)]
        x = w * 0.8
        m.tube((x, 1, H), (x, 1, H + 2.6), 0.025, 0.025, PO, 5)
        [m.tube((x - 0.5 + q * 0.03, 1, H + 2.5 - q * 0.12), (x + 0.5 - q * 0.03, 1, H + 2.5 - q * 0.12), 0.012, 0.012, PO, 4) for q in range(6)]
        m.tube((x, 0.6, H + 2.5), (x, 1.5, H + 1.9), 0.015, 0.015, PO, 4)
        [ac(m, w * 0.45 + q * 1.0, 1.4, H + 0.15, r) for q in range(2)]
    if signs:
        for a in ([0.3, w - 0.3] if w > 4.5 else [w * 0.5]):
            z = g + 1.15 + r.uniform(0, 0.9)
            lim = min(H + 0.5, g + maxsign)
            bw = r.uniform(0.72, 1.1)
            while z < lim - 1.4:
                ph = r.random()
                m.move = lambda p, ph=ph: (min(1, max(0, -p[1]) / 1.4), ph, 1)
                if r.random() < 0.16:
                    c = (a, -0.3 - bw / 2, z + bw / 2)
                    s, _ = sign(r.choice("酒薬本茶湯寿"), *r.choice([(RED, PAP), (PAP, INK), ("#2d2b2b", PAP)]), True, "b", None, emit=0)
                    m.tube((a - 0.08,) + c[1:], (a + 0.08,) + c[1:], bw / 2, bw / 2, DK, 20)
                    q = bw * 0.34
                    m.quad(
                        (a - 0.085, c[1] + q, c[2] - q), (a - 0.085, c[1] - q, c[2] - q), (a - 0.085, c[1] - q, c[2] + q), (a - 0.085, c[1] + q, c[2] + q), s
                    )
                    m.quad(
                        (a + 0.085, c[1] - q, c[2] - q), (a + 0.085, c[1] + q, c[2] - q), (a + 0.085, c[1] + q, c[2] + q), (a + 0.085, c[1] - q, c[2] + q), s
                    )
                    h = bw
                else:
                    s, asp = sg(r.randrange(99), sub=r.choice([None, None, "%dF" % r.randint(2, 6), "→"]))
                    h = min(bw * asp, lim - z + 0.6)
                    b = h / asp
                    m.slab(a - 0.1, a + 0.1, -0.34 - b, -0.34, z, z + h, s, DK)
                    [m.box(a - 0.125, a + 0.125, -0.38 - b, -0.30, q - 0.03, q + 0.03, DK) for q in (z, z + h)]
                    [m.box(a - 0.125, a + 0.125, q - 0.03, q + 0.03, z, z + h, DK) for q in (-0.34 - b, -0.34)]
                for q in (0.2, 0.8):
                    m.box(a - 0.03, a + 0.03, -0.34, 0, z + h * q, z + h * q + 0.06, PO)
                z += h + r.uniform(0.15, 0.7)
                m.move = still
    keep(m)
    # things in front of the shop
    m = M2(f"st{seed}")
    m.M = M
    x = r.uniform(0.3, 1)
    while x < w - 0.6:
        q = r.random()
        if q < 0.22:
            plant(m, x, -0.35, r, r.uniform(1, 1.7))
            x += 0.5
        elif q < 0.4:  # A board with a menu
            m.quad((x, -0.75, 0.02), (x + 0.55, -0.75, 0.02), (x + 0.55, -0.52, 1.0), (x, -0.52, 1.0), poster(r.randrange(8)))
            m.box(x - 0.03, x + 0.58, -0.55, -0.5, 0, 1.03, DK)
            x += 0.8
        elif q < 0.55:  # bottle crates
            for j in range(r.randint(1, 3)):
                z = j * 0.3
                m.box(x, x + 0.5, -0.6, -0.2, z, z + 0.27, GY if j % 2 else RD)
                [m.box(x + 0.03 + e * 0.12, x + 0.11 + e * 0.12, -0.615, -0.6, z + 0.07, z + 0.2, DK) for e in range(4)]
            [m.tube((x + 0.08 + e * 0.115, -0.4, z + 0.2), (x + 0.08 + e * 0.115, -0.4, z + 0.42), 0.035, 0.02, DK, 6) for e in range(4)]
            x += 0.7
        elif q < 0.68:
            [m.ball((x + 0.2 + e * 0.3, -0.4, 0.22), 0.24, LG if e else GY, 1, 0.95, 8) for e in range(2)]
            x += 0.9
        elif q < 0.8:
            m.tube((x, -0.3, 0), (x, -0.3, 2.3), 0.02, 0.02, PO, 5)
            m.move = lambda p, x=x: (max(0, p[0] - x) * 1.3, x % 1, 0)
            m.quad(
                (x + 0.03, -0.3, 0.6),
                (x + 0.55, -0.33, 0.6),
                (x + 0.55, -0.3, 2.25),
                (x + 0.03, -0.3, 2.25),
                sign(r.choice(["大安売", "営業中", "格闘祭", "生麦酒"]), *r.choice([(RED, PAP), (PAP, INK), ("#2d2b2b", PAP)]), True, "b", None, emit=0)[0],
            )
            m.move = still
            x += 0.8
        x += r.uniform(0.2, 0.9)
    keep(m)
    return H


left = lambda y: Matrix.Translation((-W2, y, 0)) @ Matrix.Rotation(math.pi / 2, 4, "Z")
right = lambda y, w: Matrix.Translation((W2, y + w, 0)) @ Matrix.Rotation(-math.pi / 2, 4, "Z")
# ---------------------------------------------------------------- ground
AT[0] = "Ground"
m = M2("ground")
m.tex((-60, -30, 0), (60, -30, 0), (60, 120, 0), (-60, 120, 0), pattern("road"), 3.2)
pv = pattern("pave")
tc = pattern("tact")


def slab(a, b, c, d):
    m.quad((a, c, 0.1), (b, c, 0.1), (b, d, 0.1), (a, d, 0.1), pv, uv=((a / 1.6, c / 1.6), (b / 1.6, c / 1.6), (b / 1.6, d / 1.6), (a / 1.6, d / 1.6)))
    m.box(a - 0.0, b, c - 0.14, c, 0, 0.11, LG)


for s in (-1, 1):
    a, b = sorted((s * W2, s * (W2 - 1.7)))
    slab(a, b, 6.2, 95)
    m.box(*sorted((s * (W2 - 1.7), s * (W2 - 1.84))), 4.6, 95, 0, 0.11, LG)
    a, b = sorted((s * (W2 - 1.7), s * 42))
    slab(a, b, 4.6, 6.2)
    a, b = sorted((s * (W2 - 1.1), s * 42))
    m.quad((a, 4.9, 0.104), (b, 4.9, 0.104), (b, 5.25, 0.104), (a, 5.25, 0.104), tc, uv=((a / 0.6, 0), (b / 0.6, 0), (b / 0.6, 0.6), (a / 0.6, 0.6)))
keep(m)


def worn(im, d, r):
    d.rectangle((0, 0, 256, 1024), fill=PAP)
    for q in range(70):
        x, y = r.choice([r.randint(0, 30), r.randint(226, 256), r.randint(0, 256)]), r.randint(0, 1024)
        s = r.randint(2, 11)
        d.polygon([(x + r.randint(-s, s), y + r.randint(-s, s) * 2) for _ in range(5)], fill="#8b8882")


wn = mk("worn", 256, 1024, worn)
m = M2("marks")
for i in range(-15, 16):
    m.quad((i - 0.27, -2.4, 0.012), (i + 0.27, -2.4, 0.012), (i + 0.27, 2.6, 0.012), (i - 0.27, 2.6, 0.012), wn)
m.quad((-2.5, 7.0, 0.012), (2.5, 7.0, 0.012), (2.5, 7.4, 0.012), (-2.5, 7.4, 0.012), wn)
s, a = sign("止まれ", "#8b8882", PAP, True, "k", None, emit=0)
m.quad((1.9, 8.2, 0.011), (0.5, 8.2, 0.011), (0.5, 12.6, 0.011), (1.9, 12.6, 0.011), s, uv=((1, 0), (0, 0), (0, 1), (1, 1)))
m.v[-4:] = [V3(p) for p in ((0.5, 8.2, 0.011), (1.9, 8.2, 0.011), (1.9, 12.6, 0.011), (0.5, 12.6, 0.011))]
m.uv[-4:] = [(0, 0), (1, 0), (1, 1), (0, 1)]
for y in range(14, 95, 5):
    m.quad((-0.07, y, 0.012), (0.07, y, 0.012), (0.07, y + 2.4, 0.012), (-0.07, y + 2.4, 0.012), wn)
for yy in (3.35, 4.05):
    m.box(-42, 42, yy, yy + 0.07, 0, 0.03, DK)
m.box(-42, 42, 3.42, 4.05, 0, 0.012, GY)
for x, y in ((-3.4, -3.1), (4.6, 3.0), (1.4, 15), (-7.5, 0.4)):
    m.disc((x, y, 0.008), (0, 0, 1), 0.4, DK, 22, 0.016)
    m.disc((x, y, 0.012), (0, 0, 1), 0.34, GY, 22, 0.018)
    [m.box(x - 0.26, x + 0.26, y + q - 0.02, y + q + 0.02, 0, 0.024, DK) for q in (-0.18, -0.06, 0.06, 0.18)]
slab(-42, 42, BACK_Y, BACK_Y + 1.6)
m.box(-42, 42, BACK_Y + 1.6, BACK_Y + 1.74, 0, 0.11, LG)
keep(m)
# ---------------------------------------------------------------- buildings
sd = 11
for side in (0, 1):
    y = 6.2
    kk = ["ramen", "camera"] if side == 0 else ["books", "game"]
    for j, ww in enumerate((3.9, 3.95)):
        facade(ww, 4, left(y) if side == 0 else right(y, ww), sd, 0.95, True, kk[j])
        y += ww + 0.02
        sd += 1
    while y < 86:
        w = R.uniform(4.6, 7.5)
        facade(w, R.randint(2, 6), left(y) if side == 0 else right(y, w), sd, 8 if y > 14 else 0.95)
        y += w + 0.05
        sd += 1
for side in (-1, 1):
    x = W2 + 1.0
    j = 0
    while x < 27:
        w = [6.4, 6.8, 6.0, 7, 7][min(j, 4)]
        facade(
            w,
            [4, 3, 5, 4, 4][min(j, 4)],
            Matrix.Translation((x if side > 0 else -x - w, 6.2, 0)),
            sd,
            8,
            j > 0,
            ["drug", "ramen", "camera", "game", "books"][(j + (side > 0) * 2) % 5],
            7,
        )
        x += w + 0.05
        sd += 1
        j += 1
BACKSIDE = True
x = -34
while x < 34:
    w = R.uniform(5.5, 7.5)
    facade(w, R.randint(2, 4), Matrix.Translation((x + w, BACK_Y, 0)) @ Matrix.Rotation(math.pi, 4, "Z"), sd, 8, False)
    x += w + 0.05
    sd += 1
BACKSIDE = False
# skyline: sun, tower, layered blocks
AT[0] = "Far"
m = M2("far")
sun = flat("sunred", RED, 0.9)
m.disc((0, 150, 34), (0, 1, 0), 17, sun, 64, 0.2)


def tower(cx, cy, h, b):
    lv = [0, 0.1, 0.2, 0.31, 0.43, 0.56, 0.7, 0.84, 1.0]
    wd = lambda t: b * ((1 - t) ** 1.7 * 0.94 + 0.05)
    for a, c in zip(lv, lv[1:]):
        for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            m.tube((cx + sx * wd(a), cy + sy * wd(a), a * h), (cx + sx * wd(c), cy + sy * wd(c), c * h), 0.42 * (1.25 - a), 0.42 * (1.25 - c), BL, 5, False)
        for sy in (-1, 1):
            m.tube((cx - wd(a), cy + sy * wd(a), a * h), (cx + wd(c), cy + sy * wd(c), c * h), 0.2, 0.2, BL, 4, False)
            m.tube((cx + wd(a), cy + sy * wd(a), a * h), (cx - wd(c), cy + sy * wd(c), c * h), 0.2, 0.2, BL, 4, False)
            m.tube((cx - wd(c), cy + sy * wd(c), c * h), (cx + wd(c), cy + sy * wd(c), c * h), 0.24, 0.24, BL, 4, False)
    for t, k in ((0.43, 1.5), (0.72, 1.6)):
        m.box(cx - wd(t) * k, cx + wd(t) * k, cy - wd(t) * k, cy + wd(t) * k, t * h, t * h + 1.8, DK)
    m.tube((cx, cy, h), (cx, cy, h * 1.16), 0.18, 0.05, BL, 5)


tower(0, 132, 50, 8.5)
for s in (-1, 1):
    for i in range(7):
        x, h = s * (46 + i % 2 * 7), R.uniform(12, 26)
        y = -30 + i * 9
        m.box(*sorted((x, x + s * 7)), y, y + 8, 0, h, WALL[i % 4])
        for z in range(3, int(h) - 1, 2):
            for q in range(5):
                if R.random() < 0.7:
                    m.quad(
                        (x - s * 0.05, y + 0.7 + q * 1.45, z),
                        (x - s * 0.05, y + 1.6 + q * 1.45, z),
                        (x - s * 0.05, y + 1.6 + q * 1.45, z + 1.1),
                        (x - s * 0.05, y + 0.7 + q * 1.45, z + 1.1),
                        GY if R.random() < 0.6 else DK,
                    )
for i in range(12):
    x = -54 + i * 9
    h = R.uniform(10, 24)
    m.box(x, x + 8, -46, -38, 0, h, WALL[i % 4])
    for z in range(3, int(h) - 1, 2):
        for q in range(6):
            if R.random() < 0.7:
                m.quad(
                    (x + 1.3 + q * 1.05, -37.9, z),
                    (x + 0.6 + q * 1.05, -37.9, z),
                    (x + 0.6 + q * 1.05, -37.9, z + 1.1),
                    (x + 1.3 + q * 1.05, -37.9, z + 1.1),
                    GY if R.random() < 0.6 else DK,
                )
for i in range(15):
    x = -56 + i * 8
    h = R.uniform(20, 40) * (0.42 if abs(x) < 9 else 1)
    m.box(x, x + 7, 104 + i % 3 * 5, 114 + i % 3 * 5, 0, h, WALL[i % 4])
    for z in range(3, int(h) - 1, 2):
        for q in range(6):
            if R.random() < 0.7:
                y = 103.9 + i % 3 * 5
                m.quad(
                    (x + 0.5 + q * 1.05, y, z),
                    (x + 1.15 + q * 1.05, y, z),
                    (x + 1.15 + q * 1.05, y, z + 1.1),
                    (x + 0.5 + q * 1.05, y, z + 1.1),
                    GY if R.random() < 0.6 else DK,
                )
keep(m)
# ---------------------------------------------------------------- poles and wires
AT[0] = "Street"
m = M2("poles")
ys = (5.3, 14.6, 24, 34, 45, 57, 70)


def bigpole(x, y, s):
    m.tube((x, y, 0), (x, y, 8.9), 0.17, 0.12, WALL[3], 10)
    [m.box(x - 0.95, x + 0.95, y - 0.06, y + 0.06, z, z + 0.11, PO) for z in (8.2, 7.5)]
    for z in (8.31, 7.61):
        [
            (
                m.tube((x + q, y, z), (x + q, y, z + 0.09), 0.03, 0.03, PO, 6),
                m.lathe((x + q, y, z + 0.09), [(0.07, 0), (0.05, 0.05), (0.07, 0.08), (0.04, 0.14), (0.01, 0.16)], WH, 8),
            )
            for q in (-0.82, -0.42, 0.42, 0.82)
        ]
    m.lathe((x + 0.42, y - 0.12, 6.2), [(0.05, 0), (0.27, 0.03), (0.27, 0.85), (0.2, 0.92), (0.03, 0.95)], GY, 12)
    [m.tube((x + 0.42 + q, y - 0.12, 7.1), (x + 0.42 + q, y - 0.12, 7.32), 0.035, 0.02, WH, 6) for q in (-0.12, 0.12)]
    m.box(x - 0.05, x + 0.5, y - 0.05, y + 0.05, 6.05, 6.15, PO)
    for z in range(2, 8):
        m.box(x - 0.24, x + 0.24, y - 0.015, y + 0.015, z + 0.3, z + 0.33, PO)
    m.box(x - 0.16, x + 0.16, y - 0.3, y - 0.14, 1.2, 1.75, LG)
    m.quad(
        (x - 0.17, y - 0.185, 2.0),
        (x + 0.17, y - 0.185, 2.0),
        (x + 0.17, y - 0.185, 2.95),
        (x - 0.17, y - 0.185, 2.95),
        sign(["中央街", "西一番", "東二番"][int(y) % 3], PAP, INK, True, "k", INK, emit=0)[0],
    )
    m.box(x - s * 1.35, x, y - 0.3, y - 0.22, 5.35, 5.43, PO) if s > 0 else m.box(x, x + 1.35, y - 0.3, y - 0.22, 5.35, 5.43, PO)
    m.lathe((x - s * 1.3, y - 0.26, 5.15), [(0.24, 0), (0.2, 0.12), (0.06, 0.2)], DK, 10)


for y in ys:
    for s in (-1, 1):
        bigpole(s * (W2 - 0.32), y, s)
for a, b in zip(ys, ys[1:]):
    for s in (-1, 1):
        x = s * (W2 - 0.32)
        for z in (8.45, 7.76):
            [wire(m, (x + q, a, z), (x + q, b, z), R.uniform(0.3, 0.55), BL, 0.018, 8) for q in (-0.82, -0.42, 0.42, 0.82)]
        wire(m, (x, a, 6.6), (-x, b, 6.9), 0.6, BL, 0.024, 10)
        wire(m, (x, a, 5.9), (x, b, 5.9), 0.5, BL, 0.035, 8)
        wire(m, (x, a, 5.75), (s * W2, a + R.uniform(2, 5), 5.0), 0.25, BL, 0.014, 6)
for s in (-1, 1):
    x = s * (W2 - 0.32)
    [wire(m, (x + q, 5.3, z), (s * 27, 5.1, z + 0.4), 0.9, BL, 0.018, 14) for z in (8.45, 7.76) for q in (-0.42, 0.42, 0.82)]
    wire(m, (x, 5.3, 6.3), (-x, 5.3, 6.45), 0.45, BL, 0.026, 12)
    wire(m, (x, 5.3, 6.0), (s * 13, 6.1, 5.1), 0.5, BL, 0.02, 10)
perch = wire(m, (-(W2 - 0.32), 5.2, 5.55), (W2 - 0.32, 5.2, 5.6), 0.38, BL, 0.026, 14, sway=0)
keep(m)
# ---------------------------------------------------------------- street furniture
AT[0] = "Front"
m = M2("props")


def bike(x, y, rot):
    m.M = Matrix.Translation((x, y, 0.1)) @ Matrix.Rotation(rot, 4, "Z")
    [
        (
            m.ring((q, 0, 0.33), (0, 1, 0), 0.32, 0.022, BL, 18),
            [
                m.tube((q, 0, 0.33), (q + 0.31 * math.cos(a), 0, 0.33 + 0.31 * math.sin(a)), 0.005, 0.005, GY, 3, False)
                for a in [k * math.pi / 5 for k in range(10)]
            ],
            m.disc((q, 0, 0.33), (0, 1, 0), 0.04, DK, 8, 0.08),
        )
        for q in (-0.52, 0.52)
    ]
    T = lambda a, b, r=0.02, c=DK: m.tube(a, b, r, r, c, 6)
    T((-0.52, 0, 0.33), (-0.1, 0, 0.3))
    T((-0.1, 0, 0.3), (-0.22, 0, 0.82))
    T((-0.22, 0, 0.75), (0.4, 0, 0.78))
    T((-0.1, 0, 0.3), (0.38, 0, 0.7))
    T((-0.52, 0, 0.33), (-0.2, 0, 0.72))
    T((0.38, 0, 0.7), (0.52, 0, 0.33))
    T((0.38, 0, 0.7), (0.34, 0, 0.95))
    T((0.34, -0.26, 0.97), (0.34, 0.26, 0.97))
    m.box(-0.36, -0.12, -0.07, 0.07, 0.82, 0.89, BL)
    for k in range(5):
        z = 0.72 + k * 0.045
        m.ring((0.56, 0, z), (0, 0, 1), 0.16 + k * 0.01, 0.008, DK, 10)
    m.disc((-0.1, 0, 0.3), (0, 1, 0), 0.09, GY, 12, 0.05)
    m.M = Matrix()


def vend(x, i):
    y = 5.5
    m.box(x - 0.52, x + 0.52, y, y + 0.66, 0.1, 1.98, [RD, WH, DK][i % 3], front=drinks(i))
    m.box(x - 0.54, x + 0.54, y - 0.05, y + 0.66, 1.98, 2.05, GY)


bike(-6.0, 4.95, 0.12)
bike(-7.4, 5.0, -0.1)
bike(8.2, 5.0, 0.05)
bike(5.0, 10.2, 1.5)
bike(-3.4, 12.4, 1.62)
[vend(x, i) for i, x in enumerate((6.4, 7.5, -10.4, -11.5))]


def cone(x, y):
    m.box(x - 0.18, x + 0.18, y - 0.18, y + 0.18, 0.0, 0.04, DK)
    m.lathe((x, y, 0.04), [(0.13, 0), (0.105, 0.17)], RD, 12)
    m.lathe((x, y, 0.04), [(0.105, 0.17), (0.08, 0.32)], WH, 12)
    m.lathe((x, y, 0.04), [(0.08, 0.32), (0.03, 0.58), (0.01, 0.6)], RD, 12)


[cone(x + 0, y) for x, y in ((3.1, 4.3), (3.7, 4.25), (-3.2, 4.35))]


def rail(x0, x1):
    n = max(1, round((x1 - x0) / 1.6))
    [m.tube((x0 + i * (x1 - x0) / n, 4.72, 0.1), (x0 + i * (x1 - x0) / n, 4.72, 0.88), 0.045, 0.045, WH, 8) for i in range(n + 1)]
    [m.tube((x0, 4.72, z), (x1, 4.72, z), 0.03, 0.03, WH, 7) for z in (0.86, 0.55)]


rail(9.3, 15.7)
rail(-16, -9.2)
for s in (-1, 1):  # traffic lights and road signs
    x = s * 3.35
    m.tube((x, 4.9, 0), (x, 4.9, 4.6), 0.075, 0.06, LG, 8)
    m.box(x - 0.6 if s > 0 else x, x if s > 0 else x + 0.6, 4.86, 4.94, 4.35, 4.43, LG)
    c = x - s * 0.72
    m.box(c - 0.62, c + 0.62, 4.72, 4.92, 4.2, 4.58, DK)
    for q in (-1, 0, 1):
        m.disc((c + q * 0.38, 4.71, 4.39), (0, 1, 0), 0.14, RD if q == 1 else GY, 16, 0.03)
        m.lathe((c + q * 0.38, 4.62, 4.45), [(0.16, 0.02), (0.16, 0.09)], DK, 10)
    m.box(x - 0.17, x + 0.17, 4.7, 4.86, 2.35, 3.0, DK)
    [m.quad((x - 0.12, 4.69, z), (x + 0.12, 4.69, z), (x + 0.12, 4.69, z + 0.24), (x - 0.12, 4.69, z + 0.24), RD if z > 2.6 else GY) for z in (2.42, 2.7)]
    m.disc((s * 3.35, 4.8, 3.45), (0, 1, 0), 0.33, RD if s < 0 else WH, 24, 0.03)
    m.disc((s * 3.35, 4.775, 3.45), (0, 1, 0), 0.25, WH if s < 0 else GY, 24, 0.03)
    m.box(s * 3.35 - 0.17, s * 3.35 + 0.17, 4.74, 4.765, 3.4, 3.5, RD if s < 0 else DK)
# hydrant box, post box, standing ashtray, manga stand
m.box(4.95, 5.45, 5.2, 5.6, 0.1, 1.35, RD)
m.quad((5.0, 5.19, 0.95), (5.4, 5.19, 0.95), (5.4, 5.19, 1.25), (5.0, 5.19, 1.25), sign("郵便", RED, PAP, False, "d", None, emit=0)[0])
m.box(5.05, 5.35, 5.17, 5.2, 0.8, 0.86, BL)
m.lathe((5.2, 5.4, 1.35), [(0.3, 0), (0.2, 0.08), (0.02, 0.12)], RD, 10)
keep(m)
# big boards over the corner shops
m = M2("boards")
for x0, x1, z0, z1, t, bg_, f in ((-8.6, -6.2, 4.3, 6.65, "嵐", RED, PAP), (6.2, 8.6, 4.3, 6.65, "炎", RED, PAP)):
    m.box(x0 - 0.12, x1 + 0.12, 5.75, 6.1, z0 - 0.12, z1 + 0.12, DK)
    m.quad((x0, 5.74, z0), (x1, 5.74, z0), (x1, 5.74, z1), (x0, 5.74, z1), sign(t, bg_, f, True, "r", f, emit=0, px=520)[0])
    [m.tube((x, 5.8, z1 + 0.1), (x, 5.2, z1 + 0.45), 0.03, 0.03, PO, 5) for x in (x0 + 0.5, (x0 + x1) / 2, x1 - 0.5)]
    [m.lathe((x, 5.15, z1 + 0.33), [(0.16, 0), (0.08, 0.14), (0.03, 0.18)], DK, 10) for x in (x0 + 0.5, (x0 + x1) / 2, x1 - 0.5)]
    [m.box(x - 0.05, x + 0.05, 5.95, 6.6, z0 - 0.6, z0, PO) for x in (x0 + 0.3, x1 - 0.3)]
keep(m)


# ---------------------------------------------------------------- tram
def tram(x1, L=11):
    m = M2("tram")
    x0 = x1 - L
    y0, y1 = 2.95, 4.35
    zb, zt = 0.62, 3.35
    m.quad((x0, y0, zb), (x1 - 0.35, y0, zb), (x1 - 0.35, y0, zt), (x0, y0, zt), tramside())
    m.box(x0, x1 - 0.35, y0 + 0.01, y1, zb, zt, WH)
    m.quad((x1 - 0.35, y0, zb), (x1, y0 + 0.28, zb), (x1, y0 + 0.28, zt), (x1 - 0.35, y0, zt), WH)
    m.quad((x1, y0 + 0.28, zb), (x1, y1 - 0.28, zb), (x1, y1 - 0.28, zt), (x1, y0 + 0.28, zt), tramfront())
    m.quad((x1, y1 - 0.28, zb), (x1 - 0.35, y1, zb), (x1 - 0.35, y1, zt), (x1, y1 - 0.28, zt), WH)
    m.box(x0, x1 - 0.2, y0 - 0.04, y1 + 0.04, zt, zt + 0.12, GY)
    [m.box(x0 + q, x0 + q + 1.6, y0 + 0.25, y1 - 0.25, zt + 0.12, zt + 0.5, LG) for q in (1.2, 4.2, 7.4)]
    m.box(x0, x1 - 0.4, y0 + 0.05, y1 - 0.05, 0.28, zb, DK)
    for q in (1.6, 2.8, 7.6, 8.8):
        m.disc((x0 + q, y0 + 0.08, 0.36), (0, 1, 0), 0.34, BL, 20, 0.12)
        m.disc((x0 + q, y0 + 0.0, 0.36), (0, 1, 0), 0.2, GY, 16, 0.08)
    m.box(x1 - 0.05, x1 + 0.3, y0 + 0.2, y1 - 0.2, 0.2, 0.42, DK)
    [m.tube((x1, y0 + 0.4 + q * 0.18, 0.16), (x1 + 0.42, y0 + 0.4 + q * 0.18, 0.12), 0.02, 0.02, PO, 4) for q in range(4)]
    c = (x0 + x1) / 2
    m.tube((c - 0.7, 3.65, zt + 0.5), (c + 0.35, 3.65, zt + 1.05), 0.025, 0.025, PO, 5)
    m.tube((c + 0.35, 3.65, zt + 1.05), (c - 0.5, 3.65, zt + 1.75), 0.025, 0.025, PO, 5)
    m.tube((c - 0.5, 2.95, zt + 1.77), (c - 0.5, 4.35, zt + 1.77), 0.035, 0.035, PO, 5)
    CHUNKS["Tram"].append(m)


m = M2("ohl")
m.tube((-42, 3.65, 5.13), (42, 3.65, 5.13), 0.016, 0.016, BL, 4)
keep(m)
tram(0)
