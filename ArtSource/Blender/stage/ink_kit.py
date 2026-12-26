"""Building blocks of the ink street: meshes put together from quads, and signs drawn with open fonts."""

import math, os, random
import bpy  # brings mathutils
from mathutils import Matrix, Vector
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONTS = os.environ.get("STAGE_FONTS", os.path.join(HERE, "fonts"))
FONT = {
    key: os.path.join(FONTS, name + "-Regular.ttf")
    for key, name in dict(d="DelaGothicOne", r="ReggaeOne", b="YujiBoku", k="RocknRollOne", p="MochiyPopOne").items()
}


def hexc(h):
    h = h.lstrip("#")
    return tuple(int(h[i : i + 2], 16) / 255 for i in (0, 2, 4))


class Paint:
    """What a face is drawn with: a flat tone, or a picture."""

    def __init__(self, name, tone=None, picture=None):
        self.name, self.tone, self.picture = name, tone, picture


MATS = {}


def flat(name, tone, rough=0, emit=0, img=None):
    if name not in MATS:
        MATS[name] = Paint(name, None if img else tone, img)
    return MATS[name]


def still(p):
    """How a point moves: share of the wind or the rattle, phase, 0 for wind and 1 for a rattle when somebody is hit hard."""
    return (0.0, 0.0, 0.0)


class Mesh:
    def __init__(s, name):
        s.n = name
        s.v = []
        s.f = []
        s.m = []
        s.uv = []
        s.mats = []
        s.M = Matrix()
        s.c = []
        s.nr = []
        s.move = still

    def mi(s, mat):
        if isinstance(mat, tuple):
            mat = mat[0]
        if mat not in s.mats:
            s.mats.append(mat)
        return s.mats.index(mat)

    def quad(s, a, b, c, d, mat, uv=((0, 0), (1, 0), (1, 1), (0, 1)), nr=None):
        s.nr += [s.M.to_3x3() @ n for n in nr] if nr else [None] * 4
        i = len(s.v)
        s.v += [s.M @ Vector(p) for p in (a, b, c, d)]
        s.c += [s.move(p) for p in (a, b, c, d)]
        s.f.append((i, i + 1, i + 2, i + 3))
        s.m.append(s.mi(mat))
        s.uv += list(uv)

    def tri(s, a, b, c, mat):
        s.nr += [None] * 3
        i = len(s.v)
        s.v += [s.M @ Vector(p) for p in (a, b, c)]
        s.c += [s.move(p) for p in (a, b, c)]
        s.f.append((i, i + 1, i + 2))
        s.m.append(s.mi(mat))
        s.uv += [(0, 0), (1, 0), (1, 1)]

    def box(s, x0, x1, y0, y1, z0, z1, mat, front=None):
        q = s.quad
        q((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), front or mat)
        q((x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1), mat)
        q((x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1), mat)
        q((x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1), mat)
        q((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), mat)
        q((x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0), mat)

    def slab(s, x0, x1, y0, y1, z0, z1, side, mat):  # sign board that shows a picture on both flat sides (normal along x)
        s.quad((x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1), side)
        s.quad((x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1), side)
        q = s.quad
        q((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), mat)
        q((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), mat)
        q((x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0), mat)

    def tube(s, p0, p1, r0, r1, mat, n=8, cap=True):
        p0, p1 = Vector(p0), Vector(p1)
        ax = (p1 - p0).normalized()
        u = ax.orthogonal().normalized()
        w = ax.cross(u)
        c = [[p + (u * math.cos(2 * math.pi * i / n) + w * math.sin(2 * math.pi * i / n)) * r for i in range(n)] for p, r in ((p0, r0), (p1, r1))]
        out = [u * math.cos(2 * math.pi * i / n) + w * math.sin(2 * math.pi * i / n) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            s.quad(
                c[0][i], c[0][j], c[1][j], c[1][i], mat, uv=((i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)), nr=(out[i], out[j], out[j], out[i])
            )
        if cap:
            for k, p in ((0, p0), (1, p1)):
                for i in range(n):
                    j = (i + 1) % n
                    s.tri(p, c[k][j] if k == 0 else c[k][i], c[k][i] if k == 0 else c[k][j], mat)

    def lathe(s, c, prof, mat, n=14, uvm=False, sx=1):
        c = Vector(c)
        slope = [Vector((b[1] - a[1], a[0] - b[0])).normalized() if (Vector(b) - Vector(a)).length > 1e-6 else Vector((1, 0)) for a, b in zip(prof, prof[1:])]

        def bend(k, j):  # the slope at one end of a ring of faces: shared with the next ring unless there is a sharp edge
            o = slope[j] if 0 <= j < len(slope) else slope[k]
            return (slope[k] + o).normalized() if slope[k].dot(o) > 0.55 else slope[k]

        for k in range(len(prof) - 1):
            (r0, z0), (r1, z1) = prof[k], prof[k + 1]
            zt, zb = prof[-1][1], prof[0][1]
            for i in range(n):
                a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
                P = lambda r, t, z: c + Vector((r * math.cos(t) * sx, r * math.sin(t), z))
                lo, hi = bend(k, k - 1), bend(k, k + 1)
                N = lambda q, t: Vector((q.x * math.cos(t), q.x * math.sin(t), q.y))
                u0, u1 = (i / n * 2) % 1, ((i + 1) / n * 2 - 1e-4) % 1
                s.quad(
                    P(r0, a, z0),
                    P(r0, b, z0),
                    P(r1, b, z1),
                    P(r1, a, z1),
                    mat,
                    uv=((u0, (z0 - zb) / (zt - zb)), (u1, (z0 - zb) / (zt - zb)), (u1, (z1 - zb) / (zt - zb)), (u0, (z1 - zb) / (zt - zb))),
                    nr=(N(lo, a), N(lo, b), N(hi, b), N(hi, a)),
                )


def art(w, h, draw):
    im = Image.new("RGB", (w, h))
    draw(im, ImageDraw.Draw(im))
    return im


def sign(text, bg, fg, vert=True, font="d", border=None, px=170, sub=None, emit=1.0, glow=None):
    """a shop sign; vertical text runs top to bottom. Returns material, height/width"""
    key = f"sg_{text}_{bg}_{fg}_{vert}_{font}_{sub}_{emit}"
    asp = (len(text) * 0.98 + 0.5 + (0.55 if sub else 0)) / 1.25
    if key in MATS:
        return MATS[key], asp
    n = len(text)
    S = int(px * 0.98)
    L = int(px * (n * 0.98 + 0.5 + (0.55 if sub else 0)))
    W = int(px * 1.25)
    w, h = (W, L) if vert else (L, W)

    def d(im, dr):
        dr.rectangle((0, 0, w, h), fill=bg)
        ft = ImageFont.truetype(FONT[font], int(px * 0.86))
        for i, ch in enumerate(text):
            c = (w / 2, px * 0.25 + S * (i + 0.5)) if vert else (px * 0.25 + S * (i + 0.5), h / 2)
            if vert and ch == "ー":
                dr.line((c[0], c[1] - S * 0.32, c[0], c[1] + S * 0.32), fill=fg, width=int(px * 0.13))
                continue
            dr.text(c, ch, font=ft, fill=fg, anchor="mm")
        if sub:
            f2 = ImageFont.truetype(FONT["k"], int(px * 0.34))
            dr.text((w / 2, h - px * 0.36) if vert else (w - px * 0.34, h / 2), sub, font=f2, fill=fg, anchor="mm")
        if border:
            dr.rectangle((5, 5, w - 6, h - 6), outline=border, width=int(px * 0.06))

    return flat(key, "#fff", 0.6, emit, art(w, h, d)), asp


def lantern(m, c, r, h, mat, cap):
    m.lathe(c, [(r * 0.62, -h / 2), (r * 0.88, -h * 0.36), (r, -h * 0.12), (r, h * 0.12), (r * 0.88, h * 0.36), (r * 0.62, h / 2)], mat, 16)
    m.tube((c[0], c[1], c[2] - h / 2 - 0.05), (c[0], c[1], c[2] - h / 2 + 0.01), r * 0.62, r * 0.62, cap, 12)
    m.tube((c[0], c[1], c[2] + h / 2 - 0.01), (c[0], c[1], c[2] + h / 2 + 0.06), r * 0.62, r * 0.62, cap, 12)


def lantern_mat(text, bg, fg, emit=1.6, font="b"):
    key = f"la_{text}_{bg}_{fg}"
    if key in MATS:
        return MATS[key]

    def d(im, dr):
        dr.rectangle((0, 0, 512, 512), fill=bg)
        n = len(text)
        f = ImageFont.truetype(FONT[font], int(min(300, 430 / n)))
        for i, ch in enumerate(text):
            y = 256 + (i - (n - 1) / 2) * (440 / n)
            if ch == "ー":
                dr.line((256, y - 50, 256, y + 50), fill=fg, width=24)
            else:
                dr.text((256, y), ch, font=f, fill=fg, anchor="mm")
        for y in range(0, 512, 34):
            dr.line((0, y, 512, y), fill=tuple(int(c * 205) for c in hexc(bg)), width=4)

    return flat(key, "#fff", 0.7, emit, art(512, 512, d))


def wire(m, a, b, sag, mat, r=0.018, n=10, sway=0.3):
    """A cable that hangs between two points and swings in its middle."""
    a, b = Vector(a), Vector(b)
    span, phase, before = b - a, (a.x * 0.31 + a.y * 0.17 + a.z) % 1, m.move
    if sway:
        m.move = lambda p: (sway * math.sin(math.pi * min(1, max(0, (Vector(p) - a).dot(span) / span.length_squared))), phase, 0)
    P = [a.lerp(b, i / n) - Vector((0, 0, sag * 4 * (i / n) * (1 - i / n))) for i in range(n + 1)]
    for p, q in zip(P, P[1:]):
        m.tube(p, q, r, r, mat, 4, False)
    m.move = before
    return P
