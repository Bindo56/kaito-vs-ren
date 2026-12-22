"""Kaito's long hair: tall swept-up spikes as quad cards, black with a blue shade. Replaces Hair_Kaito from build_hair.py.

Run: run.ps1 build_hair_kaito.py -Blend out\Jacket.blend <out_dir>      writes KaitoHair.blend and textures\T_Hair_Kaito.png
Each big spike is two crossed cards that share one pointed clump of strands, so it keeps its thickness from every side.
"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth import *
from mathutils import noise

OUT = sys.argv[sys.argv.index("--") + 1:][0]; OPT = dict(a.split("=") for a in sys.argv if "=" in a)
log = logger(os.path.join(OUT, "hair_kaito_log.txt")); rng = np.random.default_rng(int(OPT.get("seed", 5)))
rig = bpy.data.objects["FighterRig"]; body = bpy.data.objects["Body"]; LONG = float(OPT.get("long", .62))
def r1(x, a, b): return float(ramp(x, a, b))

# ================================================================ strand texture: colour + alpha, root at the top
N, CELLS = 2048, 5                                            # painted at 2048, saved at 1024. Cells: dense, spike, thin spike, wisps, scalp
lum, sheen, alp = np.zeros((N, N), np.float32), np.zeros((N, N), np.float32), np.zeros((N, N), np.float32); cw = N // CELLS
def paint(k, n, conv, w0, start=0.0, tip=(.75, 1.0), wave=.02, bright=(.35, 1.0), edge=.05, power=1.4):
    c0, c1 = k * cw + 8, (k + 1) * cw - 8; w = c1 - c0; t = (1 - (np.arange(N, dtype=np.float32) + .5) / N)[:, None]; x = (np.arange(w, dtype=np.float32) + .5)[None]
    L_, S_, A_ = lum[:, c0:c1], sheen[:, c0:c1], alp[:, c0:c1]
    for _ in range(n):
        x0, ln, s = rng.uniform(edge, 1 - edge), rng.uniform(*tip), rng.uniform(0, start) if start else 0
        c = .5 + (x0 - .5) * (1 - conv * t ** power) + wave * np.sin(t * rng.uniform(2, 7) + rng.uniform(0, 6.28)) * t * (1 - t)
        ww = np.maximum(w0 * rng.uniform(.7, 1.3) * np.sqrt(np.clip((ln - t) / ln, 0, 1)), .01); d = np.abs(x - c * w) / ww; a = np.clip(1.4 - d, 0, 1) * (t < ln) * (t >= s)
        b = rng.uniform(*bright) * (1 - .35 * np.clip(d, 0, 1) ** 2); q = rng.uniform(.25, .75); h = b * np.exp(-((t - q) / rng.uniform(.10, .22)) ** 2)
        L_[:] = L_ * (1 - a) + b * a; S_[:] = S_ * (1 - a) + h * a; A_[:] = np.maximum(A_, a)
paint(0, 170, .15, 4.6, tip=(.80, 1.0)); paint(1, 190, .97, 5.0, tip=(.86, 1.0), wave=.03, power=1.15); paint(2, 90, .97, 4.6, tip=(.8, 1.0), wave=.05, edge=.18, power=1.0)
paint(3, 16, .45, 3.0, tip=(.6, 1.0), wave=.08); paint(4, 260, 0, 3.8, start=.45, tip=(1.0, 1.02), bright=(.2, .6), edge=0)
t = 1 - (np.arange(N) + .5) / N; alp[:, 4 * cw:] = np.maximum(alp[:, 4 * cw:], np.clip((t - .35) / .2, 0, 1)[:, None])
root = (.35 + .65 * np.clip(t / .35, 0, 1))[:, None]; lum *= root; tipb = np.clip((t - .35) / .65, 0, 1)[:, None]
tt = np.repeat(t[:, None], 1, 1)                              # 0 at the root, 1 at the tip
grad = np.stack([np.interp(tt, [0, .22, .45, .66, 1], c) for c in ((.020, .060, .200, .640, .900), (.045, .150, .400, .800, .940), (.150, .420, .780, .940, .980))], -1)      # deep blue roots to white tips
col = grad * (.62 + .38 * lum)[..., None] * root[..., None] ** .6; col += (np.array((1, 1, 1), np.float32) - col) * np.clip(sheen * .22, 0, 1)[..., None]
def half(a): return a.reshape(N // 2, 2, N // 2, 2, -1).mean((1, 3))
atlas = save_image("T_Hair_Kaito", np.concatenate((half(col), half(alp * np.clip((.985 - t) / .03, 0, 1)[:, None])), 2)); log("texture coverage", [round(float(alp[:, i * cw:(i + 1) * cw].mean()), 2) for i in range(CELLS)])
def cell(i): return (i * cw + 8) / N, ((i + 1) * cw - 8) / N, .002, .998

# ================================================================ cards
bvh = tree(body); C = Vector((0, -.015, 1.655)); VV, FF, UU, NN = [], [], [], []
def strip(pts, sides, outs, widths, uv, arch):
    """rows of three points (edge, raised middle, edge) joined by quads"""
    u0, u1, v0, v1 = uv if rng.random() < .5 else (uv[1], uv[0], uv[2], uv[3]); b = len(VV); m = len(pts) - 1
    for i, (p, s, o, w) in enumerate(zip(pts, sides, outs, widths)):
        vol = (p - C).normalized()                            # shade the hair as one volume, not as separate sheets
        for k in (-1, 0, 1):
            VV.append(p + s * w * k / 2 + o * (w * arch * (1 - abs(k)))); NN.append((o * .55 + vol * .6 + s * .5 * k).normalized()); UU.append((u0 + (u1 - u0) * (k + 1) / 2, v1 + (v0 - v1) * i / m))
    for i in range(m):
        for k in (0, 1):
            a = b + i * 3 + k; FF.append((a, a + 1, a + 4, a + 3))
HL_A, HL_E = [0, 25, 45, 58, 70, 80, 100, 115, 135, 180], [33, 34, 30, 22, 0, 6, 9, -8, -28, -40]                      # hairline: height angle against the angle from the face
def hairline(az): return float(np.interp(abs(az), HL_A, HL_E))
def scalp(az, el):
    a, e = math.radians(az), math.radians(el); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); q, n, _, _ = bvh.ray_cast(C, d); return q, (n if n.dot(d) > 0 else -n)
def roots(count):
    """evenly spread points on the haired scalp: angle, height, 0 at the hairline to 1 at the crown"""
    out, M = [], int(count / .62); turn = rng.uniform(0, 6.28)
    for i in range(M):
        az = math.degrees((i * math.pi * (3 - math.sqrt(5)) + turn + rng.normal(0, .05)) % (2 * math.pi)); az = az - 360 if az > 180 else az; el = math.degrees(math.asin(1 - 1.72 * (i + .5) / M)) + rng.normal(0, 1.5); e0 = hairline(az)
        if el >= e0: out.append((az, min(el, 89.5), (el - e0) / (90 - e0)))
    return out
def flow(p):
    """where a spike wants to point: fanning out from the skull, up on top, back behind, flat and down at the nape"""
    r = (p - C).normalized(); up = r1(p.z, 1.57, 1.71); front = r1(-p.y, -.02, .08)
    return (Vector((r.x * (1.0 - .12 * up), r.y * (.75 - .55 * front * up), r.z * .5)) + Vector((0, .30 * up + .22, 1.05 * up - .42 * (1 - up)))).normalized()
def lock(p, n, d, length, width, uv, seg, bend, arch=.22, cross=False, tip=.12, belly=.25, lift=.002):
    """one lock from p along d, curving by `bend` over its length; `cross` adds the second card at a right angle"""
    pts, ds, q = [], [], p - n * .002
    for i in range(seg + 1):
        t = i / seg; e = (d + bend * t).normalized(); near, nn, _, _ = bvh.find_nearest(q); h = (q - near).dot(nn)
        if i and h < lift + .004 * t: q = near + nn * (lift + .004 * t)
        pts.append(q.copy()); ds.append(e); q = q + e * (length / seg)
    s0 = d.cross(n); s0 = s0.normalized() if s0.length > .15 else d.cross(Vector((rng.normal(), rng.normal(), .1))).normalized(); roll = rng.uniform(-.6, .6); s0 = (s0 * math.cos(roll) + d.cross(s0) * math.sin(roll)).normalized()
    W = [width * (1 - (1 - tip) * (i / seg) ** 1.25) * (1 + belly * math.sin(math.pi * min(1, i / seg * 1.6))) for i in range(seg + 1)]
    for turn in ((0, 1) if cross else (0,)):
        sides, outs = [], []
        for e in ds:
            s = (s0 - e * s0.dot(e)).normalized(); o = s.cross(e).normalized()
            if turn: s, o = o, -s
            if o.dot(n) < 0: o = -o
            sides.append(s); outs.append(o)
        strip(pts, sides, outs, [w * (.8 if turn else 1) for w in W], uv, arch if not turn else .05)

# cap that hides the scalp and fades out at the hairline
u0, u1, v0, v1 = cell(4); CO, RI = 64, 10
for j in range(RI + 1):
    for i in range(CO + 1):
        az = -180 + 360 * i / CO; e0 = hairline(az) - 3; p, n = scalp(az, e0 + (89.9 - e0) * (j / RI) ** 1.3); VV.append(p + n * .0016); NN.append(n); UU.append((u0 + (u1 - u0) * abs(((i / 4) % 2) - 1), v1 + (v0 - v1) * min(.9, j / RI * 2.2)))
FF += [(j * (CO + 1) + i, j * (CO + 1) + i + 1, (j + 1) * (CO + 1) + i + 1, (j + 1) * (CO + 1) + i) for j in range(RI) for i in range(CO)]
def reach(p, az):                                             # spike length in metres: longest on top and at the front, shorter at the nape
    up = r1(p.z, 1.58, 1.71); return LONG * (.070 + .135 * up) * (1 - .18 * r1(abs(az), 120, 180))
TIPS = []                                                     # strands gather into big swept clumps: each clump has one tip that its locks lean towards
for az, el, s in roots(30):
    p, n = scalp(az, el); f = (flow(p) + Vector(rng.normal(0, .10, 3))).normalized(); TIPS.append((p, p + f * reach(p, az) * rng.uniform(.92, 1.22)))
def gather(p, share):
    """direction and distance towards the tip of the nearest clump"""
    q, tip = min(TIPS, key=lambda c: (c[0] - p).length); v = tip - p; return (flow(p) * (1 - share) + v.normalized() * share).normalized(), v.length
def jitter(a): return Vector(rng.normal(0, a, 3))
for az, el, s in roots(230):                                  # short dense layer that fills the gaps between the spikes
    p, n = scalp(az, el); d = (flow(p) + jitter(.10) + n * .10).normalized(); lock(p, n, d, reach(p, az) * rng.uniform(.28, .42) * (.6 + .4 * r1(s, 0, .15)), .030, cell(int(rng.choice((0, 0, 1)))), 4, Vector((0, .05, .1)), tip=.5)
for i in range(150):                                          # sides above the ears: short locks swept back and up along the head
    az = rng.choice((-1, 1)) * rng.uniform(48, 140); el = hairline(az) + rng.uniform(-1, 26); p, n = scalp(az, el); f = Vector((0, .85, .55)) + Vector((0, 0, .3)) * r1(el, 10, 30)
    d = (f - n * f.dot(n)).normalized() * .9 + n * .12; lock(p, n, d.normalized(), rng.uniform(.05, .075) * LONG, rng.uniform(.024, .032), cell(int(rng.choice((0, 0, 1)))), 4, Vector((0, .1, .25)), tip=.35, lift=.0025)
for az, el, s in roots(125):                                  # middle layer
    p, n = scalp(az, el); d, far = gather(p, .7); d = (d + jitter(.09)).normalized(); lock(p, n, d, far * rng.uniform(.55, .82), rng.uniform(.030, .040), cell(1), 5, jitter(.22) + Vector((p.x * 1.5, .06, 0)))
for az, el, s in roots(70):                                   # the big spikes
    p, n = scalp(az, el); d, far = gather(p, .88); d = (d + jitter(.05)).normalized(); up = r1(p.z, 1.60, 1.72)
    lock(p, n, d, far * rng.uniform(.80, 1.02), rng.uniform(.050, .066) * (.75 + .25 * up), cell(1), 6, jitter(.07) + Vector((p.x * 1.8, .22, .12)), cross=True, tip=.18, belly=.35)
for az, el, s in roots(20)[:0]:                               # thin strays (off: they read as needles)
    p, n = scalp(az, el); d = (flow(p) + jitter(.28)).normalized(); lock(p, n, d, reach(p, az) * rng.uniform(.7, 1.1), .013, cell(int(rng.choice((2, 3)))), 6, jitter(.4), tip=.3)
for sd, a0, ln, sw, wd in ((1, 9, .150, .26, .034), (1, 19, .125, .48, .026), (-1, 12, .142, .32, .032), (-1, 24, .115, .55, .024), (1, 2, .095, .12, .018), (-1, 33, .100, .5, .018)):      # locks that arch up and fall over the forehead
    SG = 11; p, n = scalp(sd * a0, hairline(a0) + 9); pts, ds, q = [], [], p - n * .002
    for i in range(SG + 1):
        t = i / SG; turn = .85 + 2.05 * r1(t, 0, .48); e = Vector((sd * sw * (.75 - .5 * t), -math.sin(turn + .25) * .95, math.cos(turn + .25))).normalized(); near, nn, _, _ = bvh.find_nearest(q); h = (q - near).dot(nn); g = .004 + .010 * min(1, t * 3)
        if i and h < g: q = near + nn * g
        pts.append(q.copy()); ds.append(e); q = q + e * (LONG * ln / SG)
    side = [(Vector((1, 0, 0)) - e * e.x).normalized() for e in ds]
    outs = [x.cross(e).normalized() for x, e in zip(side, ds)]; outs = [o if o.dot(Vector((0, -1, .6))) > 0 else -o for o in outs]
    strip(pts, side, outs, [wd * (1 + .25 * math.sin(math.pi * i / SG)) * (1 - .85 * (i / SG) ** 1.8) for i in range(SG + 1)], cell(0), .30)

old = bpy.data.objects.get("Hair_Kaito")
if old: bpy.data.objects.remove(old)
me = bpy.data.meshes.new("Hair_Kaito"); me.from_pydata(VV, [], FF); me.polygons.foreach_set("use_smooth", [True] * len(FF))
l = me.uv_layers.new(name="UV1_Skin"); l.data.foreach_set("uv", [c for lp in me.loops for c in UU[lp.vertex_index]]); me.normals_split_custom_set_from_vertices(NN)
# UV2 body gradient for the colour sweep: x from the nearest body point, y = height / 1.82 m (same rule as every piece)
from mathutils.kdtree import KDTree
bd = bpy.data.objects["Body"].data; bl = np.empty(len(bd.loops), int); bd.loops.foreach_get("vertex_index", bl)
b2 = np.empty(len(bd.loops) * 2); bd.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2); BX = np.zeros(len(bd.vertices)); BX[bl] = b2.reshape(-1, 2)[:, 0]
kd = KDTree(len(bd.vertices))
for v in bd.vertices: kd.insert(v.co, v.index)
kd.balance(); HV = np.array(VV, float); hx = np.array([BX[kd.find(Vector(p))[1]] for p in HV]); lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv)
me.uv_layers.new(name="UV2_Gradient", do_init=False).data.foreach_set("uv", np.stack([hx[lv], np.clip(HV[lv, 2] / 1.82, 0, 1)], 1).ravel())
me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True
m = material("Hair_Kaito_Blue", (1, 1, 1), .55, atlas, True); b = m.node_tree.nodes["Principled BSDF"]; b.inputs["IOR"].default_value = 1.12; b.inputs["Specular Tint"].default_value = (.45, .65, 1, 1); me.materials.append(m)
o = bpy.data.objects.new("Hair_Kaito", me); bpy.context.scene.collection.objects.link(o); bind(o, rig)
P = coords(me); log("quads", len(FF), "triangles", 2 * len(FF), "all quads", all(len(p.vertices) == 4 for p in me.polygons)); log("size: top z", P[:, 2].max().round(3), "width", P[:, 0].min().round(3), P[:, 0].max().round(3), "back", P[:, 1].max().round(3))
bpy.data.orphans_purge(do_recursive=True); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "KaitoHair.blend")); log("DONE")
