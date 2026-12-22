"""Steps 4-6: eyebrows and hair for both fighters as quad cards that share one strand texture.

Run: run.ps1 build_hair.py -Blend out\Eyes.blend <out_dir>   writes Hair.blend
Ren hair only, inside a later stage: run.ps1 build_hair.py -Blend out\Coat_Ren.blend <out_dir> ren_only=Coat_Ren
Every card is a strip of quads grown along the scalp. The texture is greyscale strands + alpha, tinted per
material. Ren's hair uses its own copy, T_Hair_Ren, coloured root to tip in sun colours.
"""
import bpy, sys, os, math
import numpy as np
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *

ARGS = sys.argv[sys.argv.index("--") + 1:]; OUT = ARGS[0]
REN_ONLY = dict(a.split("=") for a in ARGS if "=" in a).get("ren_only")    # rebuild only Hair_Ren inside a later stage, saved as <name>.blend
log = logger(os.path.join(OUT, "hair_log.txt"))
rig = bpy.data.objects["FighterRig"]; body = bpy.data.objects["Body"]
rng = np.random.default_rng(12)

# ================================================================ strand atlas
N = 2048
HAIR_V0 = 0.25                      # hair cells fill v 0.25-1 (root at the top), eyebrow cells v 0-0.25
CELLS = 5                           # dense, medium, spiky clump, wispy, scalp cap
val, alp = np.full((N, N), .6, np.float32), np.zeros((N, N), np.float32)
def paint(col0, col1, row0, row1, n, conv, w0, start=0.0, tip=(.75, 1.0), wave=.02, bright=(.5, 1.0), edge=.05):
    """n strands running from the top row (root) to the bottom row (tip) of one cell"""
    h, w = row1 - row0, col1 - col0
    t = (1 - (np.arange(h, dtype=np.float32) + .5) / h)[:, None]
    x = ((np.arange(w, dtype=np.float32) + .5))[None, :]
    V, A = val[row0:row1, col0:col1], alp[row0:row1, col0:col1]
    for _ in range(n):
        x0, L, s = rng.uniform(edge, 1 - edge), rng.uniform(*tip), rng.uniform(0, start) if start else 0
        c = .5 + (x0 - .5) * (1 - conv * t ** 1.4) + wave * np.sin(t * rng.uniform(2, 7) + rng.uniform(0, 6.28)) * t
        ww = np.maximum(w0 * rng.uniform(.7, 1.3) * np.sqrt(np.clip((L - t) / L, 0, 1)), .01)
        d = np.abs(x - c * w) / ww
        a = np.clip(1.4 - d, 0, 1) * (t < L) * (t >= s)
        b = rng.uniform(*bright) * (1 - .3 * np.clip(d, 0, 1) ** 2) * (.9 + .1 * np.sin(t * rng.uniform(4, 15)))
        V[:] = V * (1 - a) + b * a
        A[:] = np.maximum(A, a)
cw = N // CELLS; r0 = int(N * HAIR_V0)
paint(0 * cw + 6, 1 * cw - 6, r0, N, 150, .10, 4.2, tip=(.80, 1.0))
paint(1 * cw + 6, 2 * cw - 6, r0, N, 85, .25, 3.8, tip=(.65, 1.0))
paint(2 * cw + 6, 3 * cw - 6, r0, N, 110, .86, 4.2, tip=(.74, 1.0), wave=.02)
paint(3 * cw + 6, 4 * cw - 6, r0, N, 16, .30, 2.6, tip=(.6, 1.0), wave=.06)
paint(4 * cw + 6, 5 * cw - 6, r0, N, 260, 0, 3.6, start=.45, tip=(1.0, 1.02), bright=(.35, .75), edge=0)
c4 = slice(4 * cw, 5 * cw); tt = 1 - (np.arange(N - r0) + .5) / (N - r0)
alp[r0:, c4] = np.maximum(alp[r0:, c4], np.clip((tt - .35) / .2, 0, 1)[:, None])
shade = .55 + .45 * np.clip(tt / .3, 0, 1)                    # darker at the roots
val[r0:, :4 * cw] *= shade[:, None]
BROWS = 4; bw = N // BROWS
for k in range(BROWS):
    paint(k * bw + 10, (k + 1) * bw - 10, 8, r0 - 8, 15, .35, 9.0, start=.25, tip=(.6, 1.0), wave=.05, bright=(.55, 1.0), edge=.12)
atlas = save_image("T_HairCards", np.dstack([val, val, val, alp]))
# Ren: his own copy of the atlas in sun colours, deep orange at the roots through amber to golden tips (rows: tip at r0, root at the top)
SUN = [(0.0, (1.00, .86, .44)), (.40, (.98, .66, .20)), (.75, (.86, .40, .08)), (1.0, (.66, .20, .04))]   # (root fraction, sRGB)
rf = np.zeros(N, np.float32); rf[r0:] = (np.arange(N - r0) + .5) / (N - r0)
sun = np.stack([np.interp(rf, [k for k, _ in SUN], [c[i] for _, c in SUN]) for i in range(3)], 1)[:, None, :]
lift_ = np.clip(val[..., None] * 1.25, 0, 1)                  # strands keep their light and dark, on top of the colour
ren_rgb = sun * (.35 + .65 * lift_); ren_rgb[:r0] = val[:r0, :, None]
ren_atlas = save_image("T_Hair_Ren", np.dstack([ren_rgb, alp]))
def sun_material(m):
    """point a Ren hair material at the sun atlas, untinted"""
    for n in m.node_tree.nodes:
        if n.type == 'TEX_IMAGE': n.image = ren_atlas
        if n.type == 'MIX' and n.data_type == 'RGBA': n.inputs["B"].default_value = (1, 1, 1, 1)
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (1, 1, 1, 1)
log("atlas coverage", [round(float(alp[r0:, i * cw:(i + 1) * cw].mean()), 2) for i in range(CELLS)])
def cell_uv(i):
    return (i * cw + 6) / N, ((i + 1) * cw - 6) / N, HAIR_V0, 1.0
def brow_uv(i):
    return (i * bw + 10) / N, ((i + 1) * bw - 10) / N, 8 / N, HAIR_V0 - 8 / N

# ================================================================ card builder
bvh = BVHTree.FromPolygons([v.co.copy() for v in body.data.vertices], [p.vertices[:] for p in body.data.polygons])
C = Vector((0, -0.015, 1.655))                                # middle of the skull
class Cards:
    def __init__(self):
        self.v, self.f, self.uv, self.n = [], [], [], []
    def strip(self, pts, sides, outs, width, uv, arch=.18, taper=.75, mirror_u=False):
        """rows of three vertices (edge, raised middle, edge) joined by quads"""
        u0, u1, v0, v1 = uv
        if mirror_u:
            u0, u1 = u1, u0
        b = len(self.v); m = len(pts) - 1
        for i, (p, s, o) in enumerate(zip(pts, sides, outs)):
            t = i / m; w = width * (1 - (1 - taper) * t) / 2
            for k in (-1, 0, 1):
                self.v.append(p + s * w * k + o * (width * arch * (1 - abs(k))))
                self.n.append((o + s * .45 * k).normalized())
                self.uv.append((u0 + (u1 - u0) * (k + 1) / 2, v1 + (v0 - v1) * t))
        for i in range(m):
            for k in (0, 1):
                a = b + i * 3 + k
                self.f.append((a, a + 1, a + 4, a + 3))
    def build(self, name, mat):
        me = bpy.data.meshes.new(name); me.from_pydata(self.v, [], self.f)
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        l = me.uv_layers.new(name="UVMap")
        l.data.foreach_set("uv", [c for lp in me.loops for c in self.uv[lp.vertex_index]])
        me.normals_split_custom_set_from_vertices(self.n)     # soft normals so the hair shades as one volume
        me.materials.append(mat)
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); bind(o, rig)
        quads = all(len(p.vertices) == 4 for p in me.polygons)
        log(name, "quads", len(me.polygons), "tris", 2 * len(me.polygons), "all quads", quads)
        return o

def grow(cards, p, d, length, width, uv, seg, off, steer, stiff=.5, **kw):
    """march a strip from p along d; steer(p, t) gives the direction hair wants to go; off(t) = height above skin"""
    pts, sides, outs = [], [], []
    d = d.normalized()
    for i in range(seg + 1):
        t = i / seg
        q, nq, _, _ = bvh.find_nearest(p)
        h = (p - q).dot(nq)
        if h < off(t):
            p = q + nq * off(t)
        out = (nq - d * nq.dot(d))
        out = out.normalized() if out.length > .15 else (outs[-1] if outs else Vector((0, 0, 1)))
        s = d.cross(out).normalized()
        pts.append(p.copy()); sides.append(s); outs.append(out)
        d = (d * stiff + steer(p, t) * (1 - stiff)).normalized()
        p = p + d * (length / seg)
    cards.strip(pts, sides, outs, width, uv, mirror_u=rng.random() < .5, **kw)

# hairline: elevation (degrees, seen from the skull centre) against azimuth (0 = face, 180 = nape)
HL_A = [0, 25, 45, 58, 70, 80, 100, 115, 135, 180]
HL_E = [33, 34, 30, 22, 0, 6, 9, -8, -28, -40]
def hairline(az):
    return float(np.interp(abs(az), HL_A, HL_E))
def scalp(az, el):
    a, e = math.radians(az), math.radians(el)
    d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    loc, n, _, _ = bvh.ray_cast(C, d)
    if n.dot(d) < 0:
        n = -n
    return loc, n
def roots(count, jitter=.35):
    """evenly spread points over the haired part of the scalp: (azimuth, elevation, 0 at the hairline .. 1 at the crown)"""
    out, ga = [], math.pi * (3 - math.sqrt(5))
    M = int(count / .62)
    for i in range(M):
        z = 1 - 1.72 * (i + .5) / M
        az = math.degrees((i * ga + rng.normal(0, jitter * .1)) % (2 * math.pi)); az = az - 360 if az > 180 else az
        el = math.degrees(math.asin(max(-1, min(1, z)))) + rng.normal(0, jitter * 4)
        e0 = hairline(az)
        if el >= e0:
            out.append((az, min(el, 89.5), (el - e0) / (90 - e0)))
    return out

def cap(cards, cols=96, rings=12, lift=.0016):
    """thin quad cap that hides the scalp and fades out at the hairline"""
    u0, u1, v0, v1 = cell_uv(4); b = len(cards.v)
    for j in range(rings + 1):
        s = (j / rings) ** 1.3
        for i in range(cols + 1):
            az = -180 + 360 * i / cols; e0 = hairline(az) - 3
            p, n = scalp(az, e0 + (89.9 - e0) * s)
            w = abs(((i / 4) % 2) - 1)
            cards.v.append(p + n * lift); cards.n.append(n)
            cards.uv.append((u0 + (u1 - u0) * w, v1 + (v0 - v1) * min(.9, j / rings * 2.2)))
    for j in range(rings):
        for i in range(cols):
            a = b + j * (cols + 1) + i
            cards.f.append((a, a + 1, a + cols + 2, a + cols + 1))

def ramp(x, a, b):
    return max(0.0, min(1.0, (x - a) / (b - a)))

# ================================================================ Kaito: short black spikes, pushed up and back
k = Cards(); cap(k)
def lump(p, f, seed):
    """smooth random field, so neighbouring locks lean the same way instead of each going its own"""
    return Vector([noise.noise(p * f + Vector((seed + 7 * a, 0, 0))) for a in range(3)])
def k_flow(p, t):
    top = ramp(p.z, 1.665, 1.735)
    return (Vector((p.x * 2.2, .80 - .15 * top, -.55 + 1.15 * top)) + lump(p, 28, 3) * .7 * top).normalized()
for layer, (count, cells, lift, wid, l_top, l_side, off) in enumerate((
        (260, (0, 0, 1), .16, .022, .030, .021, .0022),
        (175, (2, 2, 1), .50, .019, .050, .022, .0045),
        (70, (1, 2, 3), .60, .013, .056, .024, .0055))):
    for az, el, s in roots(count):
        p, n = scalp(az, el)
        top = ramp(p.z, 1.665, 1.735); size = 1 + .55 * noise.noise(p * 40 + Vector((9 * layer, 0, 0)))
        L = (l_side + (l_top - l_side) * top) * size * rng.uniform(.8, 1.15)
        if s < .10:
            L *= .75
        lf = lift * (.22 + 1.0 * top)
        f = k_flow(p, 0) + Vector(rng.normal(0, .10, 3))
        d = (f - n * f.dot(n)).normalized() * (1 - lf) + n * lf
        grow(k, p - n * .001, d, L, wid * (.6 + .5 * size) * rng.uniform(.8, 1.2), cell_uv(int(rng.choice(cells))), 5,
             lambda t, o=off: o * (.3 + .7 * t), k_flow, stiff=.8, taper=.8)

# ================================================================ Ren: long brown hair tied back, fringe, ponytail
r = Cards(); cap(r)
TIE = Vector((0, .098, 1.672))
def r_flow(p, t):
    d = TIE - p
    return d.normalized() if d.length > .012 else Vector((0, .6, -.8))
for layer, (count, cells, lift, wid, off) in enumerate((
        (150, (0, 0, 1), .12, .026, .003), (120, (0, 1), .28, .024, .0075), (45, (3, 1), .34, .018, .010))):
    for az, el, s in roots(count):
        p, n = scalp(az, el)
        ang = (p - C).angle(TIE - C); L = ang * .098 * rng.uniform(.92, 1.03)
        if L < .02:
            continue
        f = r_flow(p, 0) + Vector(rng.normal(0, .06, 3))
        d = (f - n * f.dot(n)).normalized() * (1 - lift) + n * lift
        front = ramp(p.z, 1.68, 1.73)
        soft = s < .16 and abs(az) > 50                        # thin, frayed cards along the lower edge
        cell = int(rng.choice((1, 3))) if soft else int(rng.choice(cells))
        grow(r, p - n * .001, d, L, wid * rng.uniform(.85, 1.15) * (.6 if soft else 1), cell_uv(cell), 8,
             lambda t, o=off, h=front: o * (.3 + .7 * min(1, t * 3)) + .008 * h * math.sin(math.pi * min(1, t * 1.1)),
             r_flow, stiff=.55, taper=.8)
for i in range(34):                                           # fringe: parted in the middle, falls over the forehead to the temples
    side = 1 if i % 2 else -1
    az = side * (6 + 42 * ((i // 2 + rng.uniform(.2, .8)) / 17)); p, n = scalp(az, hairline(az) + rng.uniform(2, 11))
    sw = side * (.16 + .26 * rng.random())
    def fall(p, t, sw=sw):
        return Vector((sw * (1 - .7 * t), -.10 + .25 * t, .15 - 1.5 * min(1, t * 1.6))).normalized()
    grow(r, p - n * .001, Vector((sw * .9, -.35, .55)), rng.uniform(.058, .098), rng.uniform(.011, .019),
         cell_uv(int(rng.choice((2, 2, 1, 3)))), 9, lambda t, h=rng.uniform(.006, .011): .001 + h * min(1, t * 4),
         fall, stiff=.5, taper=.7)
PT = 120                                                      # ponytail: a full bunch that leaves the tie going back, then falls
for i in range(PT):
    a = i * 2.4; rad = math.sqrt((i + .5) / PT)
    o = Vector((math.cos(a) * rad, 0, math.sin(a) * rad))
    def drop(p, t, o=o):
        return Vector((o.x * .32 * (1 - 1.2 * t), .38 * (1 - t) ** 2 - .06, -.45 - 1.4 * t + o.z * .15 * (1 - t))).normalized()
    grow(r, TIE + o * .011 + Vector((0, -.004, 0)), Vector((o.x * .45, 1, .10 + o.z * .35)), rng.uniform(.16, .23),
         rng.uniform(.022, .032), cell_uv(int(rng.choice((0, 0, 1, 2)))), 10, lambda t: .004 + .006 * t, drop, stiff=.5, taper=.62)
b0 = len(r.v); u0, u1, v0, v1 = cell_uv(4)                      # hair tie: small quad ring on the opaque part of the cap cell
for i in range(17):
    for j in range(9):
        A, B = 2 * math.pi * i / 16, 2 * math.pi * j / 8
        n = Vector((math.cos(A) * math.cos(B), math.sin(B), math.sin(A) * math.cos(B)))
        r.v.append(TIE + Vector((math.cos(A) * .0125, .004, math.sin(A) * .0125)) + n * .0045); r.n.append(n)
        r.uv.append((u0 + (u1 - u0) * (.3 + .4 * j / 8), v0 + .02 + .1 * abs(i / 8 - 1)))
for i in range(16):
    for j in range(8):
        a = b0 + i * 9 + j; r.f.append((a, a + 1, a + 10, a + 9))

# ================================================================ eyebrows
def brows(curve, height, per_row, rows, length, width, name, mat):
    c = Cards(); xs, zs = zip(*curve)
    for side in (1, -1):
        for j in range(rows):
            for i in range(per_row):
                t = (i + .5 + rng.uniform(-.3, .3)) / per_row
                x = xs[0] + (xs[-1] - xs[0]) * t
                h = height * (1 - .55 * ramp(t, .55, 1)) * (.8 + .2 * ramp(t, 0, .2))
                z = float(np.interp(x, xs, zs)) + h * ((j + .5) / rows - .5) - h * .25
                loc, n, _, _ = bvh.ray_cast(Vector((x * side, -1, z)), Vector((0, 1, 0)))
                up = 1.0 - 1.35 * ramp(t, .0, .75) - .35 * (j / max(1, rows - 1)) * ramp(t, .2, .6)
                d = Vector((side * (.35 + .75 * ramp(t, 0, .4)), 0, up))
                d = (d - n * d.dot(n)).normalized()
                grow(c, loc, d, length * rng.uniform(.85, 1.15), width, brow_uv(int(rng.integers(BROWS))), 3,
                     lambda t: .0003 + .0011 * t + .0002 * j, lambda p, t, d=d: d, stiff=.7, arch=.06, taper=.85)
    return c.build(name, mat)

if REN_ONLY:                                                   # later stage: swap Hair_Ren in place, keep everything else
    old = bpy.data.objects.get("Hair_Ren"); mat = old.data.materials[0]; bpy.data.objects.remove(old); sun_material(mat)
    o = r.build("Hair_Ren", mat); me = o.data; me.uv_layers[0].name = "UV1_Skin"
    from mathutils.kdtree import KDTree
    bd = body.data; bl = np.empty(len(bd.loops), int); bd.loops.foreach_get("vertex_index", bl)
    b2 = np.empty(len(bd.loops) * 2); bd.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2); BX = np.zeros(len(bd.vertices)); BX[bl] = b2.reshape(-1, 2)[:, 0]
    kd = KDTree(len(bd.vertices))
    for v in bd.vertices: kd.insert(v.co, v.index)
    kd.balance(); HV = np.array([v.co[:] for v in me.vertices]); hx = np.array([BX[kd.find(Vector(p))[1]] for p in HV]); lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv)
    me.uv_layers.new(name="UV2_Gradient", do_init=False).data.foreach_set("uv", np.stack([hx[lv], np.clip(HV[lv, 2] / 1.82, 0, 1)], 1).ravel())
    me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True
    bpy.data.orphans_purge(do_recursive=True); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, REN_ONLY + ".blend")); log("Hair_Ren rebuilt into", REN_ONLY); log("DONE"); sys.exit(0)
mats = {"Kaito": material("Hair_Kaito", (.060, .052, .050), .50, atlas, True),
        "Ren": material("Hair_Ren", (.50, .27, .115), .58, atlas, True)}
sun_material(mats["Ren"]); k.build("Hair_Kaito", mats["Kaito"]); r.build("Hair_Ren", mats["Ren"])
brows([(.0115, 1.6535), (.030, 1.6585), (.044, 1.6595), (.055, 1.6555)], .0085, 20, 3, .0095, .0062, "Brows_Kaito", mats["Kaito"])
brows([(.0130, 1.6525), (.030, 1.6605), (.042, 1.6645), (.056, 1.6580)], .0050, 19, 2, .0085, .0050, "Brows_Ren",
      material("Brows_Ren", (.27, .14, .06), .5, atlas, True))
for m in {*mats.values(), bpy.data.materials["Brows_Ren"]}:
    m.node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = .08
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Hair.blend"))
log("objects", [o.name for o in bpy.data.objects]); log("DONE")
