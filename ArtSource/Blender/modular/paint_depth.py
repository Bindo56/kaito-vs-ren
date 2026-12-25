r"""Step 23: depth in the skin: muscle bellies with the valleys between them, tendons and raised veins.

Run with a Python that has bpy, numpy, scipy and Pillow, after paint_ink.py: python paint_depth.py out/Accessories_Ren.blend
One height map in metres is modelled over the skin of the finished, reshaped body. Everything else comes from it:
T_Skin_Kaito_Depth, T_Skin_Ren_Depth   the tattooed skins with shaded valleys, lit ridges and veins (ink is shaded with the skin)
T_Skin_Normal_Depth                    the pores of T_Skin_Normal on top of the new shape, face left smooth
T_Skin_Mask_Depth                      R metallic, G occlusion with the valleys, B height (.5 is the bare surface), A smoothness
T_Skin_Kaito_Normal_Depth, T_Skin_Kaito_Mask_Depth   the same two with the planes and lines of FACE: only DRAWN_FACES have those
All are 1024. export_unity.py sends them to Unity under the names without _Depth.
"""
import os
import sys
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
from scipy.sparse import coo_matrix, diags
from scipy.spatial import cKDTree

HERE = os.path.dirname(os.path.abspath(__file__)); TEX = os.path.join(HERE, "textures")
sys.path.insert(0, HERE)
SIZE, WORK = 1024, 2048
SIDES = (("Left", 1), ("Right", -1))

# Muscles of the arm. Place runs 0 at the shoulder, 1 at the elbow, 2 at the wrist. Angle is round the arm in degrees: 0 the front
# (thumb side), 90 the inside (palm side), -90 the outside (back of the hand), 180 the back.
# (from, to, angle at the start, middle and end, half width in degrees, height in mm)
MUSCLES = (
    (-.42, .50, (-28, -52, -78), 40, 6.5), (-.46, .56, (-95, -92, -88), 38, 7.5), (-.42, .50, (-168, -140, -104), 40, 6.0),   # deltoid: front, middle, rear
    (.20, 1.00, (-8, -14, -6), 36, 7.0), (.16, .98, (44, 34, 22), 38, 7.0),                                                    # biceps: long and short head
    (.46, 1.06, (-72, -62, -44), 25, 4.5),                                                                                    # brachialis
    (.12, .84, (-122, -124, -140), 36, 7.0), (.04, .92, (128, 146, 160), 42, 7.5), (.52, 1.00, (92, 104, 124), 26, 4.0),       # triceps: lateral, long, medial head
    (.80, 1.72, (-52, -22, -6), 30, 6.5), (.94, 1.70, (-78, -56, -28), 22, 5.0),                                               # brachioradialis, long wrist extensor
    (.98, 1.82, (-104, -92, -78), 24, 5.0), (1.00, 1.84, (-138, -128, -116), 23, 4.5),                                         # finger extensors, outer wrist extensor
    (.98, 1.72, (76, 40, 24), 24, 5.0), (.98, 1.80, (92, 72, 56), 22, 4.5), (.98, 1.86, (128, 112, 92), 26, 5.0),              # forearm flexors
    (1.00, 1.86, (172, 160, 142), 24, 3.5),                                                                                   # edge of the ulna
)
TENDONS = (((1.62, 48), (1.8, 50), (2.0, 54)), ((1.62, 68), (1.8, 70), (2.0, 72)), ((1.66, -84), (1.84, -84), (2.0, -88)))    # wrist cords
ARM_VEINS = (                                                 # (radius in mm, height in mm, (place, angle) points)
    (2.7, 2.1, ((2.0, -34), (1.86, -26), (1.72, -36), (1.56, -28), (1.42, -40), (1.28, -30), (1.14, -14), (1.02, -20), (.90, -34), (.74, -36), (.58, -42), (.40, -36), (.20, -24), (.02, -14))),
    (2.4, 1.8, ((1.10, -16), (1.02, 6), (.95, 30), (.90, 58), (.84, 76))),
    (2.3, 1.7, ((1.90, 96), (1.72, 88), (1.54, 94), (1.38, 80), (1.22, 78), (1.06, 66), (.94, 62), (.82, 78), (.62, 82), (.42, 84))),
    (1.9, 1.5, ((1.84, 42), (1.66, 34), (1.52, 44), (1.36, 34), (1.22, 40), (1.10, 24), (1.02, 8))),
    (1.6, 1.2, ((1.54, 44), (1.44, 60), (1.36, 80))), (1.6, 1.3, ((1.56, -28), (1.48, -8), (1.38, 12), (1.36, 34))),
    (2.2, 1.7, ((1.08, -58), (.98, -72), (.84, -84), (.70, -78), (.56, -92), (.44, -84))), (1.7, 1.3, ((.84, -84), (.74, -104), (.62, -112))),
    (1.8, 1.4, ((.40, -36), (.28, -58), (.16, -62), (.06, -80))),
    (1.9, 1.5, ((1.94, -76), (1.78, -66), (1.62, -76), (1.46, -62), (1.34, -44), (1.28, -30))),
    (1.6, 1.2, ((1.62, -76), (1.50, -96), (1.36, -102), (1.24, -118))),
    (1.8, 1.4, ((.74, -36), (.64, -12), (.50, -6), (.36, -12))), (1.5, 1.1, ((.64, -12), (.56, 14), (.44, 20))),
)
DRAWN_FACES = ("Kaito",)                                      # Ren keeps a smooth face
# Planes and lines of the face, on both sides alike, measured on the head before it is enlarged.
# (radius in mm, height in mm, how strongly it is painted, points as (out from the middle, up) seen from the front, or (out, front to back, up))
FACE = (
    (5.5, 1.7, .5, ((.010, 1.655), (.030, 1.665), (.050, 1.660), (.060, 1.650))),                 # brow
    (4.6, -1.5, .8, ((.013, 1.646), (.022, 1.652), (.034, 1.654), (.047, 1.648))),                # eye socket under the brow
    (2.0, -.45, .35, ((.0050, 1.650), (.0062, 1.659), (.0070, 1.669))),                             # frown
    (2.6, -.35, .28, ((.013, 1.633), (.022, 1.6255), (.034, 1.6255), (.045, 1.632))),               # under the eye
    (3.4, -.3, .12, ((.0155, 1.628), (.023, 1.617), (.034, 1.610))),
    (8.0, 2.4, .70, ((.030, 1.612), (.047, 1.619), (.060, 1.625))),                               # cheekbone
    (11., -2.4, .30, ((.071, -.028, 1.611), (.066, -.050, 1.601), (.057, -.072, 1.589), (.046, -.088, 1.575), (.038, -.098, 1.562))),   # hollow of the cheek
    (3.0, -.7, .38, ((.0185, 1.609), (.0245, 1.598), (.0295, 1.585), (.0320, 1.572), (.0310, 1.561))),   # from the nose round the mouth
    (4.0, -1.0, .55, ((.0095, 1.650), (.0105, 1.636), (.0140, 1.622))), (3.2, .9, .6, ((0, 1.652), (0, 1.635), (0, 1.616))),     # side and bridge of the nose
    (1.7, -.7, .65, ((.0115, 1.615), (.0170, 1.612), (.0190, 1.603))),                             # wing of the nose
    (1.7, -.5, .6, ((0, 1.597), (0, 1.583))), (4.6, -1.2, .55, ((0, 1.5545), (.010, 1.5555), (.018, 1.559))),   # over and under the lips
    (2.4, -.5, .5, ((.0255, 1.570), (.0290, 1.564))), (1.9, -.6, .6, ((0, 1.546), (0, 1.534))),   # corner of the mouth, chin
    (6.0, 1.3, .5, ((.008, 1.543), (.012, 1.538))),
    (9.0, 2.2, .5, ((.071, -.028, 1.605), (.069, -.030, 1.585), (.064, -.034, 1.565))),           # jaw muscle
    (5.5, 1.6, .4, ((.066, -.008, 1.572), (.060, -.035, 1.553), (.046, -.070, 1.538), (.024, -.098, 1.530))),   # edge of the jaw
    (14., -1.8, .40, ((.066, -.066, 1.655), (.064, -.070, 1.672), (.062, -.066, 1.688))),          # temple
    (1.5, .9, .5, ((.068, -.052, 1.648), (.0675, -.060, 1.662), (.066, -.056, 1.676), (.062, -.066, 1.692))),   # vein on the temple
)
HEAD_JOINT, HEAD_SIZE = np.array((0, -.02, 1.55)), 1.18       # before proportions.py, and how much it enlarges the head
SHAPE_GAIN = .9                                               # how much the shape the mesh already has is pushed further
NORMAL_GAIN = 1.5
SHADOW, DEEP, LIGHT = (.78, .52, .37), (.42, .20, .14), (1.13, 1.12, 1.06)   # multiplied over skin (.8, .6, .5): burnt orange, dark red brown, sunlit
VEIN, FLUSH, STUBBLE = (.86, .93, 1.02), (.99, .82, .76), (.66, .61, .60)


def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def finished_body(path):
    """The body as export_unity.py sends it to Unity."""
    from open_palms import open_palms, pad_palms, tuck_skin, cover_skin, fist_flesh
    from proportions import reshape
    bpy.ops.wm.open_mainfile(filepath=path)
    body, rig = bpy.data.objects["Body"], bpy.data.objects["FighterRig"]
    open_palms(bpy.data.objects)
    for step in (pad_palms, cover_skin, tuck_skin, fist_flesh): step(body, rig)
    reshape(rig)
    return body, rig


class Skin:
    """The skin unrolled: for every texel the values of the mesh there, carried a little over the island edges so slopes hold at seams."""

    def __init__(self, me, layer="UV1_Skin", over=.6):
        me.calc_loop_triangles(); n = len(me.loop_triangles)
        self.verts = np.empty(n * 3, int); me.loop_triangles.foreach_get("vertices", self.verts); self.verts = self.verts.reshape(-1, 3)
        loops = np.empty(n * 3, int); me.loop_triangles.foreach_get("loops", loops)
        uv = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[layer].data.foreach_get("uv", uv)
        p = uv.reshape(-1, 2)[loops].reshape(-1, 3, 2) * WORK
        a, b = p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]; area = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]
        fair = np.abs(area) > 1e-6
        self.tri = np.full((WORK, WORK), -1); self.bary = np.zeros((WORK, WORK, 2), np.float32); inside = np.zeros((WORK, WORK), bool)
        low, high = np.floor(p.min(1) - 2).astype(int), np.ceil(p.max(1) + 2).astype(int); span = (high - low).max(1) + 1
        near = np.full((WORK, WORK), 9.0, np.float32)
        for size in range(4, span[fair].max() + 8, 8):         # triangles of like size together
            pick = np.nonzero(fair & (span > size - 8) & (span <= size))[0]
            for part in np.array_split(pick, max(1, len(pick) * size * size // 4_000_000)):
                if not len(part): continue
                g = np.arange(size); X = low[part, 0, None, None] + g[None, None, :]; Y = low[part, 1, None, None] + g[None, :, None]
                X, Y = np.broadcast_arrays(X, Y); rx, ry = X + .5 - p[part, 0, 0][:, None, None], Y + .5 - p[part, 0, 1][:, None, None]
                A, B, D = a[part][:, None, None], b[part][:, None, None], area[part][:, None, None]
                s, t = (rx * B[..., 1] - ry * B[..., 0]) / D, (A[..., 0] * ry - A[..., 1] * rx) / D
                out = np.maximum(np.maximum(-s, -t), s + t - 1)
                reach = 2.2 / np.sqrt(np.abs(D)) + .02         # about two texels over the edge
                ok = (out < np.minimum(reach, over * 3)) & (X >= 0) & (Y >= 0) & (X < WORK) & (Y < WORK)
                x, y, o = X[ok], Y[ok], np.maximum(out[ok], 0); ids = np.broadcast_to(part[:, None, None], X.shape)[ok]; s, t = s[ok], t[ok]
                order = np.argsort(-o); x, y, o, ids, s, t = (v[order] for v in (x, y, o, ids, s, t))
                better = o < near[y, x]
                x, y, o, ids, s, t = (v[better] for v in (x, y, o, ids, s, t))
                near[y, x] = o; self.tri[y, x] = ids; self.bary[y, x] = np.stack((s, t), 1); inside[y, x] |= o <= 0
        self.known = self.tri >= 0; self.inside = inside
        self.v = self.verts[self.tri[self.known]]; self.w = self.bary[self.known]

    def __call__(self, values):
        """Values per point of the mesh, read at the known texels."""
        s, t = self.w[:, 0], self.w[:, 1]
        if values.ndim > 1: s, t = s[:, None], t[:, None]
        return values[self.v[:, 0]] * (1 - s - t) + values[self.v[:, 1]] * s + values[self.v[:, 2]] * t

    def sheet(self, values, rest=0.0):
        out = np.full((WORK, WORK) + values.shape[1:], rest, np.float32); out[self.known] = values
        return out

    def blur(self, sheet, sigma):
        """Blur that does not mix in the empty space between the islands."""
        k = self.known.astype(np.float32); size = (sigma, sigma) + (0,) * (sheet.ndim - 2); w = gaussian_filter(k, sigma)
        return gaussian_filter(sheet * (k if sheet.ndim == 2 else k[..., None]), size) / np.maximum(w if sheet.ndim == 2 else w[..., None], 1e-3)


def neighbours(me):
    """Averages each point with the points it shares an edge with. Works on the mesh, so it runs straight across the seams of the UVs."""
    n = len(me.vertices); e = np.empty(len(me.edges) * 2, int); me.edges.foreach_get("vertices", e); e = e.reshape(-1, 2)
    i, j = np.concatenate((e[:, 0], e[:, 1])), np.concatenate((e[:, 1], e[:, 0]))
    L = coo_matrix((np.ones(len(i)), (i, j)), (n, n)).tocsr()
    return diags(1 / np.maximum(np.asarray(L.sum(1)).ravel(), 1)) @ L


def smooth(L, values, times):
    for _ in range(times): values = .5 * values + .5 * (L @ values)
    return values


def relief(L, co, normal):
    """How far each point stands out from (or sinks under) its smoothed surroundings, fine and broad."""
    out, p = [], co.copy(); q = None
    for k in range(1, 141):
        p = .5 * p + .5 * (L @ p)
        if k == 9: q = p.copy()
        if k in (40, 140): out.append(((q - p) * normal).sum(1))
    return out


def arm_place(points, bones, side):
    """Place along the arm (0 shoulder, 1 elbow, 2 wrist) and angle round it in degrees; see MUSCLES."""
    place, angle, best = np.zeros(len(points)), np.zeros(len(points)), np.full(len(points), 9.0)
    for k in range(2):
        head, axis, size, front, out = arm_frame(bones, side, k)
        rel = points - head; t = rel @ axis / size
        off = np.abs(t - np.clip(t, 0, 1)); nearer = off < best - 1e-9
        place[nearer] = (k + np.clip(t, 0 if k else -.6, 1.1))[nearer]
        angle[nearer] = np.degrees(np.arctan2(rel @ out, rel @ front))[nearer]; best[nearer] = off[nearer]
    return place, angle


def arm_frame(bones, side, k):
    bone = bones[side + ("UpperArm", "LowerArm")[k]]
    head = np.array(bone.head_local); axis = np.array(bone.tail_local) - head; size = np.linalg.norm(axis); axis /= size
    front = np.array([0, -1.0, 0]); front -= axis * (front @ axis); front /= np.linalg.norm(front)
    return head, axis, size, front, np.cross(axis, front) * (1 if side == "Left" else -1)


def curve(points, step=.0012):
    """A smooth line through the points, as closely spaced samples and the share of the length at each."""
    p = np.asarray(points, float); p = np.vstack((2 * p[0] - p[1], p, 2 * p[-1] - p[-2])); out = []
    for a, b, c, d in zip(p[:-3], p[1:-2], p[2:-1], p[3:]):
        t = np.linspace(0, 1, max(2, int(np.linalg.norm(c - b) / step)), endpoint=False)[:, None]
        out.append(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3))
    out = np.vstack(out + [p[-2][None]])
    return out, np.linspace(0, 1, len(out))


class Lines:
    """Lines drawn on the surface, each with its radius and height."""

    def __init__(self, tree):
        self.tree, self.items = tree, []

    def add(self, points, radius, height, fade=(.06, .10), wiggle=0, seed=0):
        p, share = curve(points)
        if wiggle:
            r = np.random.default_rng(seed); s = np.arange(len(p)) * .0012
            for _ in range(3):
                d = r.normal(size=3); p = p + wiggle * .4 * d / np.linalg.norm(d) * np.sin(s * r.uniform(110, 260) + r.uniform(0, 6))[:, None]
        p = np.array([self.tree.find_nearest(Vector(q))[0][:] for q in p])
        self.items.append((p, radius, height * ramp(share, 0, fade[0]) * ramp(share, 1, 1 - fade[1])))

    def height(self, points, soft=1.0):
        """The highest line at every point, rounded across."""
        out = np.zeros(len(points))
        for p, radius, h in self.items:
            low, high = p.min(0) - radius * 3, p.max(0) + radius * 3
            near = np.nonzero(((points > low) & (points < high)).all(1))[0]
            if not len(near): continue
            d, i = cKDTree(p).query(points[near], distance_upper_bound=radius * 3); ok = np.isfinite(d); near = near[ok]
            out[near] = np.maximum(out[near], h[i[ok]] * np.exp(-(d[ok] / (radius * soft)) ** 2 * .9))
        return out


def on_arm(tree, bones, side, place, angle):
    """The point of the surface at a place and angle of the arm."""
    k = int(place >= 1); head, axis, size, front, out = arm_frame(bones, side, k); a = np.radians(angle)
    ray = front * np.cos(a) + out * np.sin(a); start = head + axis * size * (place - k)
    hit = tree.ray_cast(Vector(start), Vector(ray), .14)[0]
    return np.array(hit if hit is not None else start + ray * .05)


def muscles(place, angle):
    """Bellies side by side: the highest wins, so a valley is left where two meet. Fine fibres run along them."""
    top = np.zeros(len(place)); grain = np.random.default_rng(3).normal(size=(9, 180))
    for start, end, turn, half, height in MUSCLES:
        u = (place - start) / (end - start); ok = (u > 0) & (u < 1); u = u[ok]
        rise = np.sin(np.pi * u) ** .65; middle = np.interp(u, (0, .5, 1), turn)
        d = ((angle[ok] - middle + 180) % 360 - 180) / (half * (.42 + .68 * rise))
        fibres = map_coordinates(grain, (np.clip(u * 8, 0, 8), (d * 14 + 90 + turn[1]) % 179), order=1)
        h = height * rise * np.clip(1 - d ** 2, 0, 1) ** .8 + .16 * fibres * rise * np.clip(1 - d ** 2, 0, 1)
        top[ok] = np.maximum(top[ok], h)
    return top / 1000


def draw_lines(tree, bones):
    veins, cords, creases = Lines(tree), Lines(tree), Lines(tree)
    J = lambda name: np.array(bones[name].head_local)
    for side, x in SIDES:
        at = lambda *pa: on_arm(tree, bones, side, *pa)
        for n, (radius, height, points) in enumerate(ARM_VEINS):
            veins.add([at(*p) for p in points], radius / 1000, height / 1000, wiggle=.0035, seed=n)
        for points in TENDONS: cords.add([at(*p) for p in points], .0032, .0016, (.3, .2))
        knuckle = {f: J(side + f + "Proximal") for f in ("Index", "Middle", "Ring", "Little")}
        wrist = J(side + "Hand"); back = np.array([x * .05, 0, 0])
        for f, k in knuckle.items():                          # cords from the wrist to each knuckle, on the back of the hand
            cords.add([wrist + (k - wrist) * t + back for t in (.18, .5, .8, 1.0)], .0036, .0021, (.3, .05))
        gaps = [(knuckle[a] + knuckle[b]) / 2 for a, b in (("Index", "Middle"), ("Middle", "Ring"), ("Ring", "Little"))]
        root = [wrist + np.array([0, dy, 0]) + back for dy in (-.022, -.004, .02)]
        for n, (g, r) in enumerate(zip(gaps, root)):
            veins.add([g + back, g * .72 + r * .28 + back * .3, g * .4 + r * .6 + back * .2, r], .0021, .0017, wiggle=.003, seed=20 + n)
        veins.add([gaps[0] * .55 + root[0] * .45 + back * .3, gaps[1] * .7 + root[1] * .3 + back * .3], .0017, .0013, wiggle=.002, seed=30)
        veins.add([gaps[1] * .35 + root[1] * .65 + back * .3, gaps[2] * .6 + root[2] * .4 + back * .3], .0017, .0013, wiggle=.002, seed=31)
        # neck: the strap muscle from behind the ear to the collarbone, the vein that crosses it, the collarbone's lower edge
        cords.add([(x * .068, .004, 1.592), (x * .064, -.022, 1.555), (x * .045, -.055, 1.51), (x * .016, -.075, 1.462)], .0095, .0042, (.2, .05))
        veins.add([(x * .066, -.030, 1.585), (x * .070, -.034, 1.55), (x * .068, -.040, 1.515), (x * .070, -.045, 1.475)], .0024, .0017, wiggle=.002, seed=40)
        # feet: cords to the toes and the arch of veins across them
        toe, ankle = J(side + "Toes"), J(side + "Foot"); up = np.array([0, 0, .06])
        for n, dx in enumerate((-.034, -.012, .010, .030)):
            cords.add([ankle + (0, -.05, .02) + up, (ankle + toe) / 2 + (dx * .5, 0, 0) + up, toe + (dx, 0, 0) + up], .0040, .0018, (.35, .1))
        veins.add([ankle + (-x * .035, -.03, .02) + up, (ankle + toe) / 2 + (-x * .03, .02, 0) + up, toe + (-.020, .035, 0) + up, toe + (.004, .028, 0) + up, toe + (.026, .038, 0) + up,
                   (ankle + toe) / 2 + (x * .03, .01, 0) + up], .0023, .0017, wiggle=.003, seed=50)
        # shin and calf
        knee, foot = J(side + "LowerLeg"), J(side + "Foot"); shin = foot - knee
        for n, (dx, dy) in enumerate(((-.07, -.01), (-.05, .06))):
            veins.add([knee + shin * t + (x * dx, dy + .012 * np.sin(t * 9 + n), 0) for t in (.25, .4, .55, .7, .85, .97)], .0024, .0016, wiggle=.004, seed=60 + n)
    return veins, cords


def noise(points, size, seed):
    """Smooth random values between about -1 and 1, in lumps of the given size in metres."""
    grid = np.random.default_rng(seed).normal(size=(48, 48, 48))
    return map_coordinates(grid, (points / size).T, order=1, mode="grid-wrap")


def draw_face(P, N, tree, joint, on_head):
    """Height of the face's planes and lines, and how much paint shades (below 0) or lights (above 0) them."""
    height, paint = np.zeros(len(P)), np.zeros(len(P)); near = np.nonzero(on_head > .02)[0]; Q = P[near]
    for radius, h, strength, points in FACE:
        for x in (1, -1):
            if x < 0 and all(p[0] == 0 for p in points): continue
            path = []
            for p in points:
                q = joint + (np.array((x * p[0], p[1] if len(p) == 3 else -.3, p[-1])) - HEAD_JOINT) * HEAD_SIZE
                hit = tree.ray_cast(Vector(q), Vector((0, 1, 0)))[0] if len(p) == 2 else None
                path.append(np.array(hit if hit is not None else q))
            line = Lines(tree); line.add(path, radius * HEAD_SIZE / 1000, 1, (.22, .22))
            on = line.height(Q); height[near] += on * h / 1000; paint[near] += on * strength * np.sign(h)
    # light from above: the head stays upright in a fight, so its undersides can be painted darker
    paint += np.where(N[:, 2] < 0, .95, .30) * N[:, 2] * (np.abs(N[:, 2]) > .08)
    return height * on_head, paint * on_head


def face_grain(P, joint, on_head):
    """Pores, uneven colour and stubble: (height, darkening, redness, stubble)."""
    q = HEAD_JOINT + (P - joint) / HEAD_SIZE; ax, y, z = np.abs(q[:, 0]), q[:, 1], q[:, 2]
    pores = np.clip(noise(P, .0016, 5) - .35, 0, 2); blotch = noise(P, .011, 6) * .6 + noise(P, .005, 7) * .4
    line = np.interp(y, (-.13, -.10, -.075, -.03, -.005), (1.592, 1.584, 1.573, 1.590, 1.615))
    lips = (((ax / .029) ** 2 + ((z - 1.5695) / .0125) ** 2) < 1) & (y < -.08)
    beard = ramp(line - z, -.004, .010) * ramp(z, 1.505, 1.530) * ramp(y, .012, -.012) * ~lips
    warm = np.exp(-(((ax - .040) / .020) ** 2 + ((z - 1.612) / .014) ** 2)) * (y < -.05) + np.exp(-((ax / .014) ** 2 + ((z - 1.609) / .010) ** 2)) * (y < -.11)
    front = on_head * ~lips * (y < .02)
    return -.00011 * pores * front, .05 * pores * front + .025 * blotch * on_head, np.clip(.60 * warm + .10 * blotch, 0, 1) * front, beard * np.clip(.30 + .16 * noise(P, .0016, 8), 0, 1) * on_head


def texture(name):
    im = Image.open(os.path.join(TEX, name + ".png"))
    return np.asarray(im.resize((WORK, WORK), Image.LANCZOS), np.float32)[::-1] / 255     # rows bottom-up, like the UVs


def save(name, sheet):
    a = sheet.reshape(SIZE, WORK // SIZE, SIZE, WORK // SIZE, -1).mean((1, 3))[::-1]
    Image.fromarray((a.clip(0, 1) * 255 + .5).astype(np.uint8)).save(os.path.join(TEX, name + ".png"))


def build(body, rig):
    me, bones = body.data, rig.data.bones; n = len(me.vertices)
    co = np.empty(n * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    normal = np.empty(n * 3); me.vertices.foreach_get("normal", normal); normal = normal.reshape(-1, 3)
    names = {g.index: g.name for g in body.vertex_groups}; weight = {}
    for v in me.vertices:
        for g in v.groups: weight.setdefault(names[g.group], np.zeros(n))[v.index] = g.weight
    total = lambda *ends: np.clip(sum(w for k, w in weight.items() if k.endswith(ends) and not k.startswith("Under")), 0, 1)
    skin = Skin(me); P, N = skin(co), skin(normal); N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
    tree = BVHTree.FromPolygons([Vector(c) for c in co], [p.vertices[:] for p in me.polygons])

    arm = skin(total("UpperArm", "LowerArm")); shoulder = skin(total("Shoulder")); head = skin(weight["Head"])
    face = ramp(head, .35, .85); hands = skin(total("Hand", "Proximal", "Intermediate", "Distal"))
    mesh = neighbours(me); fine, broad = (skin(r) for r in relief(mesh, co, normal))
    calm = (1 - face) * (1 - .8 * hands)
    shape = SHAPE_GAIN * (np.clip(fine, -.004, .004) + .45 * np.clip(broad, -.010, .010)) * calm

    hold = np.clip(arm + .55 * shoulder * (np.abs(P[:, 0]) > .15), 0, 1)
    veins, cords = draw_lines(tree, bones)

    def form(points, hold, shape, bare):
        """The body under the skin: the mesh's own shape pushed further, the muscles of the arm and the cords."""
        bulk = np.zeros(len(points))
        for side, x in SIDES:
            mine = points[:, 0] * x > 0
            bulk[mine] = muscles(*arm_place(points[mine], bones, side)) * ramp(hold[mine], .15, .75)
        return shape + bulk + cords.height(points) * bare
    here = form(P, hold, shape, 1 - face)
    # the same height at the points of the mesh, smoothed there: what valleys and ridges are measured against
    of = lambda *ends: total(*ends); bare = 1 - ramp(weight["Head"], .35, .85)
    r = relief(mesh, co, normal)
    own = SHAPE_GAIN * (np.clip(r[0], -.004, .004) + .45 * np.clip(r[1], -.010, .010)) * bare * (1 - .8 * of("Hand", "Proximal", "Intermediate", "Distal"))
    points = form(co, np.clip(of("UpperArm", "LowerArm") + .55 * of("Shoulder") * (np.abs(co[:, 0]) > .15), 0, 1), own, bare)
    near = here - skin(smooth(mesh, points, 6)); far = here - skin(smooth(mesh, points, 60))

    vein = veins.height(P) * (1 - .9 * face)
    beside = np.maximum(veins.height(P, 1.9) - veins.height(P, 1.0), 0) * (1 - .9 * face)   # the skin dips a little beside a vein
    joint = np.array(bones["Head"].head_local); on_head = ramp(head, .25, .85)
    planes, paint = draw_face(P, N, tree, joint, on_head); pores, dark, red, stubble = face_grain(P, joint, on_head)
    raised = skin.blur(skin.sheet(vein - .35 * beside), .9)
    height = skin.blur(skin.sheet(here), 1.6) + raised; drawn = skin.blur(skin.sheet(here + planes), 1.6) + skin.sheet(pores) + raised
    features = fine * ramp(head, .5, .9) * (P[:, 1] < bones["Head"].head_local[1] + .02)     # cheekbones, eye sockets, sides of the nose and mouth
    return skin, P, (height, drawn), *(skin.sheet(v) for v in (near, far, vein, beside, 1 - face, features, paint, dark, red, stubble))


def slopes(skin, P, height):
    """Slope of the height along U and V, in metres per metre."""
    place = skin.sheet(P); out = []
    for axis in (1, 0):
        back, ahead = (np.roll(skin.known, s, axis) for s in (1, -1)); ok = back & ahead & skin.known
        length = np.linalg.norm(np.roll(place, -1, axis) - np.roll(place, 1, axis), axis=2)
        ok &= (length > 2e-4) & (length < .02)
        out.append(np.where(ok, (np.roll(height, -1, axis) - np.roll(height, 1, axis)) / np.maximum(length, 2e-4), 0))
    return out


def main(path):
    skin, P, heights, near, far, vein, beside, mild, features, paint, dark, red, stubble = build(*finished_body(path))
    away = 1 - skin.known.astype(np.float32); blue = np.clip(vein / .0018, 0, 1) * mild
    for who in ("Ren", "Kaito"):
        drawn = who in DRAWN_FACES; height = heights[drawn]; own = f"{who}_" if drawn else ""
        su, sv = slopes(skin, P, height)
        flat = texture("T_Skin_Normal")[..., :3] * 2 - 1; flat[..., 2] = np.maximum(flat[..., 2], .2)
        n = np.stack((flat[..., 0] / flat[..., 2] - NORMAL_GAIN * su, flat[..., 1] / flat[..., 2] - NORMAL_GAIN * sv, np.ones_like(su)), 2)
        n /= np.linalg.norm(n, axis=2, keepdims=True); save(f"T_Skin_{own}Normal_Depth", n * .5 + .5)

        # valleys darker and warmer, ridges lighter
        valley = np.clip(-near / .0014, 0, 1) * .55 + np.clip(-far / .0050, 0, 1) * .60 + np.clip(beside / .0007, 0, 1) * .30
        ridge = np.clip(near / .0014, 0, 1) * .40 + np.clip(far / .0045, 0, 1) * .70
        valley, ridge = (np.clip(v * 1.2, 0, 1.2) * mild for v in (valley, ridge))
        share, depth = (.30, .0045) if drawn else (.42, .0035)
        valley += share * np.clip(-features / depth, 0, 1); ridge += .35 * np.clip(features / .0035, 0, 1)   # the mesh's own cheeks, sockets and nose
        if drawn: valley += 1.15 * np.clip(-paint, 0, 1); ridge += .75 * np.clip(paint, 0, 1)
        shades = [(.85 * np.clip(valley, 0, 1), SHADOW), (.30 * ramp(valley, .65, 1.15), DEEP), (.80 * np.clip(ridge, 0, 1), LIGHT), (.55 * blue, VEIN)]
        if drawn: shades += [(red, FLUSH), (stubble, STUBBLE)]
        tint = np.ones((WORK, WORK, 3), np.float32)
        for amount, colour in shades: tint *= 1 + amount[..., None] * (np.array(colour, np.float32) - 1)
        if drawn: tint *= 1 - dark[..., None]
        save(f"T_Skin_{who}_Depth", texture(f"T_Skin_{who}_Color")[..., :3] * tint)

        mask = texture("T_Skin_Mask"); mask[..., 1] *= 1 - .55 * np.clip(valley, 0, 1)
        mask[..., 2] = np.clip(.5 + height / .024, 0, 1) * (1 - away) + .5 * away
        matte = np.clip(mask[..., 3] / .1, 0, 1)                # the armpits stay as dull as build_skin.py made them
        mask[..., 3] = matte * np.clip(mask[..., 3] + .07 * ridge + .05 * blue - .10 * np.clip(valley, 0, 1), .1, .8)
        save(f"T_Skin_{own}Mask_Depth", mask)


if __name__ == "__main__":
    main(os.path.abspath(sys.argv[1]))
