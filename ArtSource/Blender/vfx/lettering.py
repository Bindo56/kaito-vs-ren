"""Builds the graffiti letters of the on-screen text and the brush marks behind them. Same helpers and UV sets as drive_impact.py.

    blender -b --factory-startup -P lettering.py -- <parts> <fbx dir> <texture dir> <preview dir>

parts: all, or a comma list of the functions below (see run.ps1).

The letters start from the outlines of Bangers (SIL Open Font License, ArtSource/Fonts/Bangers), which are made fatter and
uneven, given paint runs, and turned into solids: a flat face with a chiselled edge, a block that runs back and down from
it, and a bigger shell turned inside out, of which only the ink line round everything shows. One unit is the size of the font;
X along the line, Z up from the baseline, Y away from the camera. One object per letter, called G_ and its character code.

UV sets of the letters:
    UV0  position in the letter      UV1  x: distance to the next letter  y: random number per letter
    UV2  x: 0 face, 1 chiselled edge, 2 block, 3 ink                      y: 0 outer edge of the chisel, 1 inner
"""
import math, os, sys
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
import drive_impact as di
from drive_impact import Strokes, clear, link, set_uv, run, PARTS, FBX_DIR, PREVIEW_DIR

FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Fonts", "Bangers", "Bangers.ttf")
LETTERS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.!'-"
CELL = .0125
FATTER, CHISEL, LINE = .012, .034, .05     # added to the outline, width of the chiselled edge, width of the ink line
RISE, BLOCK, SLIP = .035, .3, (.05, -.085)  # how far the face stands out, length of the block, how far its back is moved
# where paint runs down from a letter: x as a share of its width, length
RUNS = {"A": [(.12, .1)], "D": [(.3, .08)], "F": [(.2, .13)], "H": [(.8, .1)], "K": [(.2, .08)], "M": [(.88, .09)], "N": [(.14, .11)],
        "P": [(.2, .12)], "R": [(.82, .07)], "T": [(.45, .12)], "Y": [(.4, .09)], "I": [(.5, .09)], "G": [(.55, .07)], "U": [(.42, .08)]}


def outline(font, text):
    """Outline segments of a text (pairs of points) and how far it moves the pen."""
    c = bpy.data.curves.new("t", "FONT")
    c.font, c.body, c.fill_mode, c.resolution_u = font, text, "NONE", 8
    ob = link(bpy.data.objects.new("t", c))
    me = ob.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    v = np.array([p.co[:2] for p in me.vertices]).reshape(-1, 2)
    e = np.array([tuple(x.vertices) for x in me.edges]).reshape(-1, 2)
    bpy.data.objects.remove(ob)
    return v[e]


def signed_distance(segments, X, Y):
    """Distance to the outline, negative inside (by counting crossings)."""
    P = np.stack([X, Y], -1)[..., None, :]
    a, b = segments[:, 0], segments[:, 1]
    ab = b - a
    t = np.clip(((P - a) * ab).sum(-1) / ((ab ** 2).sum(-1) + 1e-12), 0, 1)
    d = np.sqrt((((a + t[..., None] * ab) - P) ** 2).sum(-1)).min(-1)
    y = Y[..., None]
    crosses = (a[:, 1] > y) != (b[:, 1] > y)
    with np.errstate(divide="ignore", invalid="ignore"):
        at = a[:, 0] + (y - a[:, 1]) * ab[:, 0] / np.where(ab[:, 1] == 0, 1e-12, ab[:, 1])
    inside = (crosses & (at > X[..., None])).sum(-1) % 2 == 1
    return np.where(inside, -d, d)


def contours(D, xs, ys, level):
    """Closed lines where D is level, by marching squares, with straight stretches thinned out."""
    F = D - level
    F = np.where(np.abs(F) < 1e-6, 1e-6, F)
    links = {}
    def cut(i, j, k, l):
        f = F[i, j] / (F[i, j] - F[k, l])
        return (xs[i] + (xs[k] - xs[i]) * f, ys[j] + (ys[l] - ys[j]) * f)
    neg = F < 0
    mixed = np.argwhere((neg[:-1, :-1] != neg[1:, :-1]) | (neg[:-1, :-1] != neg[:-1, 1:]) | (neg[1:, 1:] != neg[1:, :-1]) | (neg[1:, 1:] != neg[:-1, 1:]))
    for i, j in mixed:
        corners = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
        cuts = []
        for k in range(4):
            p, q = corners[k], corners[(k + 1) % 4]
            if neg[p] != neg[q]: cuts.append((min(p, q) + max(p, q), neg[p], cut(*min(p, q), *max(p, q))))
        # walk with the inside on the left: leave through an edge going out of it, arrive through one going in
        outs, ins = [c for c in cuts if c[1]], [c for c in cuts if not c[1]]
        if len(cuts) == 4 and neg[i, j] and D[i:i + 2, j:j + 2].mean() > level: ins = ins[::-1]
        for o, n in zip(outs, ins): links[n[0]] = (o[0], n[2])
    loops = []
    while links:
        first = key = next(iter(links))
        pts = []
        while key in links:
            key, p = links.pop(key)
            pts.append(p)
        if key == first and len(pts) > 7: loops.append(thin(np.array(pts)))
    loops = [l for l in loops if len(l) > 2 and abs(area(l)) > 6e-4]
    # the biggest line is an outer one: it runs against the clock, which puts the inside on the left of all of them
    if loops and area(max(loops, key=lambda l: abs(area(l)))) < 0: loops = [l[::-1] for l in loops]
    return loops


def area(p): return .5 * (p[:, 0] * np.roll(p[:, 1], -1) - np.roll(p[:, 0], -1) * p[:, 1]).sum()


def thin(p, off=.0028):
    """Douglas-Peucker on a closed line, cut in two at its furthest points."""
    def part(q):
        if len(q) < 3: return [q[0]]
        d = q[-1] - q[0]; n = np.hypot(*d) + 1e-12
        h = np.abs(d[0] * (q[:, 1] - q[0, 1]) - d[1] * (q[:, 0] - q[0, 0])) / n
        k = int(h.argmax())
        return [q[0]] if h[k] < off else part(q[:k + 1]) + part(q[k:])
    k = int(((p - p[0]) ** 2).sum(1).argmax())
    return np.array(part(p[:k + 1]) + part(np.vstack([p[k:], p[:1]])))


class Solid:
    def __init__(self): self.v, self.f, self.n, self.kind = [], [], [], []

    def add(self, points, faces, normals, kind):
        o = len(self.v)
        self.v += [tuple(p) for p in points]; self.n += [tuple(n) for n in normals]; self.kind += kind
        self.f += [tuple(i + o for i in f) for f in faces]


def fill(loops, inside):
    """Triangles between closed lines, kept where inside(x, y) says so."""
    pts = [Vector(p) for l in loops for p in l]
    edges, o = [], 0
    for l in loops:
        edges += [(o + i, o + (i + 1) % len(l)) for i in range(len(l))]; o += len(l)
    v, _, f, *_ = delaunay_2d_cdt(pts, edges, [], 0, 1e-6)
    v = np.array([tuple(p) for p in v])
    mid = np.array([v[list(t)].mean(0) for t in f])
    return v, [t for t, k in zip(f, inside(mid[:, 0], mid[:, 1])) if k]


def walls(solid, loop, y0, y1, slip, kind, inward):
    """A wall along a line from depth y0 to y1; every stretch has its own corners unless the line bends gently."""
    n = len(loop)
    d = np.roll(loop, -1, 0) - loop
    out = np.stack([d[:, 1], -d[:, 0]], 1) / (np.hypot(*d.T)[:, None] + 1e-12)  # inside is on the left
    back = np.array(slip)
    for i in range(n):
        j = (i + 1) % n
        m = out[i]
        na = m + out[i - 1]; nb = m + out[j]
        na = na / (np.hypot(*na) + 1e-9) if m @ out[i - 1] > .75 else m
        nb = nb / (np.hypot(*nb) + 1e-9) if m @ out[j] > .75 else m
        a, b = loop[i], loop[j]
        v = [(a[0], y0, a[1]), (b[0], y0, b[1]), (b[0] + back[0], y1, b[1] + back[1]), (a[0] + back[0], y1, a[1] + back[1])]
        s = -1 if inward else 1
        normal = [(s * q[0], 0, s * q[1]) for q in (na, nb, nb, na)]
        solid.add(v, [(3, 2, 1, 0) if inward else (0, 1, 2, 3)], normal, [(kind, 0)] * 4)


def letter(font, ch, seed):
    segments = outline(font, ch)
    advance = np.vstack(outline(font, ch + "H"))[:, 0].max() - np.vstack(outline(font, "H"))[:, 0].max()
    lo, hi = segments.reshape(-1, 2).min(0), segments.reshape(-1, 2).max(0)
    xs, ys = np.arange(lo[0] - .1, hi[0] + .1, CELL), np.arange(lo[1] - .26, hi[1] + .1, CELL)
    X, Y = np.meshgrid(xs, ys, indexing="ij")
    D = signed_distance(segments, X, Y)
    rng = np.random.default_rng(seed)
    # an uneven hand: a slow swell of the outline and a few flat dabs
    wave = sum(np.sin(X * rng.uniform(4, 13) + Y * rng.uniform(-13, 13) + rng.uniform(0, 6)) for _ in range(4)) / 4
    D = D - FATTER - .009 * wave
    for at, far in RUNS.get(ch, []):
        x = lo[0] + (hi[0] - lo[0]) * at
        # starts inside the letter, just above its lowest paint in that column
        column = ys[(D[np.abs(xs - x).argmin()] < -.01)]
        if len(column) == 0: continue
        y = column.min()
        h = np.clip((y + .03 - Y) / (far + .03), 0, 1)
        run = np.hypot(X - x, Y - (y + .03 - h * (far + .03))) - (.021 - .009 * np.sin(h * math.pi) + .006 * h)
        k = np.clip(.5 + .5 * (D - run) / .03, 0, 1)
        D = D * (1 - k) + run * k - .03 * k * (1 - k)
    gx, gy = np.gradient(D, CELL)

    def sample(F, x, y):
        fx, fy = np.clip((x - xs[0]) / CELL, 0, len(xs) - 1.001), np.clip((y - ys[0]) / CELL, 0, len(ys) - 1.001)
        i, j = fx.astype(int), fy.astype(int); u, w = fx - i, fy - j
        return F[i, j] * (1 - u) * (1 - w) + F[i + 1, j] * u * (1 - w) + F[i, j + 1] * (1 - u) * w + F[i + 1, j + 1] * u * w

    edge, inner, line = contours(D, xs, ys, 0), contours(D, xs, ys, -CHISEL), contours(D, xs, ys, LINE)
    s = Solid()
    # face and chiselled edge
    v, tris = fill(edge + inner, lambda x, y: sample(D, x, y) < 0)
    d = sample(D, v[:, 0], v[:, 1])
    up = np.clip(-d / CHISEL, 0, 1)
    top = up > .9
    g = np.stack([sample(gx, v[:, 0], v[:, 1]), sample(gy, v[:, 0], v[:, 1])], 1)
    g /= np.linalg.norm(g, axis=1)[:, None] + 1e-9
    pts = [(p[0], -RISE * u, p[1]) for p, u in zip(v, up)]
    flat = [t for t in tris if all(top[i] for i in t)]
    slope = [t for t in tris if not all(top[i] for i in t)]
    s.add(pts, flat, [(0, -1, 0)] * len(v), [(0, 1)] * len(v))
    s.add(pts, slope, [(q[0] * .8, -.6, q[1] * .8) for q in g], [(1, float(u)) for u in up])
    # the block behind it
    for l in edge: walls(s, l, 0, BLOCK, SLIP, 2, False)
    # ink: walls and back of a bigger letter, facing inwards
    for l in line: walls(s, l, -RISE * .3, BLOCK + .04, SLIP, 3, True)
    v, tris = fill(line, lambda x, y: sample(D, x, y) < LINE)
    s.add([(p[0] + SLIP[0], BLOCK + .04, p[1] + SLIP[1]) for p in v], tris, [(0, -1, 0)] * len(v), [(3, 0)] * len(v))

    name = f"G_{ord(ch)}"
    me = bpy.data.meshes.new(name)
    me.from_pydata(s.v, [], s.f)
    co = np.array(s.v); n = len(co)
    set_uv(me, "UV0", np.stack([co[:, 0], co[:, 2]], 1))
    set_uv(me, "UV1", np.tile((advance, rng.random()), (n, 1)))
    set_uv(me, "UV2", np.array(s.kind, float))
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    # the triangles of the caps must look at the camera
    want = np.array(s.n)
    bad = [p.index for p in me.polygons if Vector(want[p.vertices[0]]).dot(p.normal) < 0]
    if bad:
        bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
        bmesh.ops.reverse_faces(bm, faces=[bm.faces[i] for i in bad]); bm.to_mesh(me); bm.free()
    me.normals_split_custom_set_from_vertices([Vector(q).normalized() for q in s.n])
    me.validate()
    return link(bpy.data.objects.new(name, me))


def text_letters():
    clear()
    font = bpy.data.fonts.load(os.path.abspath(FONT))
    made = [letter(font, ch, 100 + i) for i, ch in enumerate(LETTERS)]
    tris = 0
    for ob in made:
        ob.data.calc_loop_triangles(); tris += len(ob.data.loop_triangles)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in made: ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(FBX_DIR, "VFX_TX_Letters.fbx"), use_selection=True, object_types={"MESH"},
                             mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, axis_forward="-Z", axis_up="Y", bake_space_transform=True)
    print("letters", len(made), "triangles", tris)
    sheet(made)


def sheet(made):
    """A picture of the whole alphabet, seen a little from the left."""
    x = z = 0
    for ob in made:
        w = ob.data.uv_layers["UV1"].data[0].uv[0]
        if x + w > 7: x, z = 0, z - 1.15
        ob.location = (x, 0, z); x += w + .02
        ob.data.materials.clear()
        for kind, c in enumerate(((.95, .75, .1), (1, .95, .6), (.75, .2, .05), (.03, .02, .06))):
            m = bpy.data.materials.get(f"k{kind}") or bpy.data.materials.new(f"k{kind}"); m.diffuse_color = (*c, 1); m.use_backface_culling = True
            ob.data.materials.append(m)
        k = ob.data.uv_layers["UV2"].data
        for p in ob.data.polygons: p.material_index = int(round(k[p.loop_start].uv[0]))
    scene = bpy.context.scene
    cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam")))
    cam.data.type = "ORTHO"; cam.data.ortho_scale = 7.6
    cam.location = (3.5, -10, z / 2 + .35); cam.rotation_euler = (math.pi / 2, 0, 0)
    scene.camera = cam
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light, scene.display.shading.color_type = "FLAT", "MATERIAL"
    scene.display.shading.show_backface_culling = True
    scene.render.resolution_x, scene.render.resolution_y = 1900, 1200
    scene.render.filepath = os.path.join(PREVIEW_DIR, "TX_Letters.png")
    bpy.ops.render.render(write_still=True)


def text_plates():
    """Brush marks behind a line of text, painted from left to right. The middle of the text is the origin and it is 1 high.
    Main paint is the ink of the text, the second colour looks out from under it, the accent is a thin streak."""
    clear()
    S = Strokes()
    for name, half in (("TX_PlateLong", 2.6), ("TX_PlateShort", 1.15)):
        h = half
        S.add([(-h - .3, .3, .16, .3), (-h * .8, .3, .16, .36), (0, .3, .1, .4), (h * .8, .3, .06, .36), (h + .5, .3, .14, .22)], 0, 0, .13, twist=.03, count=40)
        S.add([(-h - .12, .33, -.24, .2), (-h * .6, .33, -.28, .27), (h * .4, .33, -.27, .28), (h + .3, .33, -.32, .14)], 0, .25, .47, twist=.03, count=34)
        S.add([(-h - .5, .4, -.36, .08), (-h * .5, .4, -.46, .17), (h * .5, .4, -.42, .18), (h + .6, .4, -.3, .05)], .5, .1, .71, twist=.05, count=36)
        S.add([(-h * .5, .4, .5, .05), (0, .4, .5, .12), (h * .6, .4, .42, .16), (h + .75, .4, .44, .06)], .5, .3, .29, twist=.05, count=32)
        S.add([(-h - .2, .36, -.52, .008), (-h * .2, .36, -.6, .03), (h * .7, .36, -.56, .008)], 1, .5, .88, twist=.05, count=22)
        S.finish(name)


run(["text_letters", "text_plates"] if PARTS == ["all"] else PARTS, lambda part: globals()[part]())
