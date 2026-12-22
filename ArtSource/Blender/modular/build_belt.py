r"""Step 11: Kaito's belt as a separate mesh on the shared skeleton: a band round the jacket, a knot at the front and two tails.

Run: run.ps1 build_belt.py -Blend out\KaitoHair.blend <out_dir>        writes Belt.blend and textures\T_Belt_Kaito_*.png
The band is pulled taut over the jacket (it bridges the folds), the knot sits on it at the front and the two tails hang from
the knot. Each tail gets a chain of four bones under Hips (Phys_BeltL1..4, Phys_BeltR1..4) for spring physics in Unity.
"""
import sys, os, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth import *
from mathutils.kdtree import KDTree

A = sys.argv[sys.argv.index("--") + 1:]; OUT = A[0]
log = logger(os.path.join(OUT, "belt_log.txt")); T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]
jacket, trousers = bpy.data.objects["Jacket_Kaito"], bpy.data.objects["Trousers_Kaito"]
WORN = tree(body, trousers, jacket); CLOTH = tree(trousers, jacket)      # the hands hang beside the waist, so the band only looks at the clothes
old = bpy.data.objects.get("Belt_Kaito")
if old: bpy.data.objects.remove(old)

ZS = np.array((.928, .9445, .961, .9775, .993)); TH = .005; C = np.array((0, .010))    # band rows, thickness, waist centre (x, y)
PIECES = []                                                   # (name, points, faces, uv per face corner in metres, attr per corner)

# ================================================================ band: taut over whatever is under it at each row
N = 128; th = np.arange(N) / N * 2 * math.pi; dirs = np.stack([np.sin(th), -np.cos(th)], 1)         # 0 = straight to the front, going towards +x
R = np.zeros(N)
for z in ZS:
    r = np.zeros(N)
    for i, d in enumerate(dirs):
        o = Vector((C[0] + d[0] * .6, C[1] + d[1] * .6, z)); hit = CLOTH.ray_cast(o, Vector((-d[0], -d[1], 0)), 1.0)
        r[i] = .6 - hit[3] if hit[0] is not None else .17
    for _ in range(60):                                       # a belt bridges the dips between folds
        r = np.maximum(r, (np.roll(r, 1) + np.roll(r, -1)) / 2)
    R = np.maximum(R, r)
R = relax(R[:, None], (np.r_[np.arange(N), np.arange(N)], np.r_[(np.arange(N) + 1) % N, (np.arange(N) - 1) % N], np.full(N, 2)), 4, .5)[:, 0] + .0035
log("band radius", round(R.min(), 3), round(R.max(), 3))
ZH = ZS[-1] - ZS[0]; sec = []                                 # cross-section: up the outside, over the top, down the inside, under the bottom
for k, z in enumerate(ZS):
    sec.append((.0012 * math.sin(math.pi * k / (len(ZS) - 1)), z))
for z in ZS[::-1]:
    sec.append((-TH, z))
sec = np.array(sec); M = len(sec)
sv = np.concatenate(([0], np.cumsum(np.hypot(np.diff(np.r_[sec[:, 0], sec[0, 0]]), np.diff(np.r_[sec[:, 1], sec[0, 1]])))))      # M + 1 values
P = np.zeros((N, M, 3))
for i in range(N):
    for j in range(M):
        rr = R[i] + sec[j, 0]; P[i, j] = (C[0] + dirs[i, 0] * rr, C[1] + dirs[i, 1] * rr, sec[j, 1])
out = P[:, 0]; su = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(np.r_[out, out[:1]], axis=0), axis=1))))                # N + 1 values
half = su[N // 2]; F, U, AT = [], [], []
for i in range(N):
    h = 0 if i < N // 2 else 1; base = 0 if h == 0 else half
    for j in range(M):
        F.append([i * M + j, ((i + 1) % N) * M + j, ((i + 1) % N) * M + (j + 1) % M, i * M + (j + 1) % M])
        cs = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
        U.append([(su[a] - base, sv[b] + h * .16) for a, b in cs]); AT.append([(0, su[a], sv[b], 0) for a, b in cs])
PIECES.append(("band", P.reshape(-1, 3), F, U, AT)); log("band length", round(su[-1], 3), "m")

# ================================================================ knot: a rounded box on the band at the front
yf = C[1] - R[0] - .0012; KC = np.array((0, yf - .012, .957)); HS = np.array((.044, .017, .037)); n = 6; key, KP, KF = {}, [], []
def kv(p):
    q = p / np.linalg.norm(p); q = np.sign(q) * np.abs(q) ** .55; t = tuple(np.round(p, 5))
    if t not in key:
        key[t] = len(KP); KP.append(q)
    return key[t]
for a in range(3):
    for sg in (1, -1):
        b, c = ((a + 1) % 3, (a + 2) % 3) if sg > 0 else ((a + 2) % 3, (a + 1) % 3)
        for i in range(n):
            for j in range(n):
                qd = []
                for di, dj in ((0, 0), (1, 0), (1, 1), (0, 1)):
                    p = np.zeros(3); p[a] = sg; p[b] = -1 + 2 * (i + di) / n; p[c] = -1 + 2 * (j + dj) / n; qd.append(kv(p))
                KF.append(qd)
KP = np.array(KP) * HS; tw = math.radians(-14)                # turned a little, with a crease across it
x, z = KP[:, 0] * math.cos(tw) - KP[:, 2] * math.sin(tw), KP[:, 0] * math.sin(tw) + KP[:, 2] * math.cos(tw); KP[:, 0], KP[:, 2] = x, z
KP[:, 1] += .0035 * np.exp(-((KP[:, 0] * .8 - KP[:, 2]) / .012) ** 2) * (KP[:, 1] < 0); KP[:, 1] = np.minimum(KP[:, 1], .0135); KP += KC
KU = [[(KP[v, 0] + .05, KP[v, 2] - KC[2] + .045) for v in f] for f in KF]; KA = [[(1, KP[v, 0] - KC[0], KP[v, 2] - KC[2], 0) for v in f] for f in KF]
PIECES.append(("knot", KP, KF, KU, KA)); log("knot points", len(KP))

# ================================================================ tails: ribbons from under the knot, from the 2D sheet (x mm from the centre, y = 1850 - height)
SHEET = {"R": [(-4, 900), (-34, 980), (-48, 1080), (-44, 1190)], "L": [(12, 900), (40, 970), (62, 1060), (76, 1150)]}
RINGS, TAILS = 18, {}
for side, pts in SHEET.items():
    q = np.array([(x / 1000, 1.85 - y / 1000) for x, y in pts]); d = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))))
    t = np.linspace(0, 1, RINGS + 1); xz = np.stack([np.interp(t * d[-1], d, q[:, k]) for k in range(2)], 1)
    for _ in range(4):
        xz[1:-1] = (xz[:-2] + 2 * xz[1:-1] + xz[2:]) / 4
    y = np.array([(WORN.ray_cast(Vector((x_, -1, z_)), Vector((0, 1, 0)))[0] or Vector((0, yf, 0))).y for x_, z_ in xz]) - .007 - .010 * t
    y = np.minimum(y, yf - .004); y[0] = y[1] = min(y[1], yf - .004)
    for _ in range(6):
        y[1:-1] = np.minimum(y[1:-1], (y[:-2] + y[2:]) / 2)
    path = np.stack([xz[:, 0], y, xz[:, 1]], 1); T = np.gradient(path, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True)
    W0 = np.cross(T, np.array((0, -1, 0))); W0 /= np.linalg.norm(W0, axis=1, keepdims=True); NF = np.cross(W0, T)
    turn = .30 * np.sin(math.pi * t * 1.2) * (1 if side == "L" else -1); Wd = W0 * np.cos(turn)[:, None] + NF * np.sin(turn)[:, None]; NF = np.cross(Wd, T)
    w = .040 + .006 * t; acr = np.array((-.5, -1 / 6, 1 / 6, .5)); TP, TA = [], []
    for k in range(RINGS + 1):
        ring = [path[k] + Wd[k] * a * w[k] + NF[k] * TH / 2 for a in acr] + [path[k] + Wd[k] * a * w[k] - NF[k] * TH / 2 for a in acr[::-1]]
        TP += ring
    L = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1)))); TF, TU, TT = [], [], []
    def vloop(k):
        a = (acr + .5) * w[k]; return np.concatenate((a, w[k] + TH + (w[k] - a[::-1]), [2 * w[k] + 2 * TH]))
    for k in range(RINGS):
        for j in range(8):
            TF.append([k * 8 + j, (k + 1) * 8 + j, (k + 1) * 8 + (j + 1) % 8, k * 8 + (j + 1) % 8])
            cs = [(k, j), (k + 1, j), (k + 1, j + 1), (k, j + 1)]
            TU.append([(L[a], vloop(a)[b]) for a, b in cs]); TT.append([(2 if side == "R" else 3, L[a], vloop(a)[b], L[-1] - L[a]) for a, b in cs])
    for k in (0, RINGS):                                      # caps
        for a in range(3):
            TF.append([k * 8 + a, k * 8 + a + 1, k * 8 + 6 - a, k * 8 + 7 - a])
            TU.append([(L[k], vloop(k)[a]), (L[k], vloop(k)[a + 1]), (L[k] + TH, vloop(k)[a + 1]), (L[k] + TH, vloop(k)[a])]); TT.append([(2 if side == "R" else 3, L[k], 0, L[-1] - L[k])] * 4)
    PIECES.append(("tail" + side, np.array(TP), TF, TU, TT)); TAILS[side] = (path, L); log("tail", side, "length", round(L[-1], 3), "m, bottom z", round(path[-1, 2], 3))

# ================================================================ orient every piece outwards; keep the UVs turning the same way as the faces
def flipped(p, f):
    me = bpy.data.meshes.new("t"); me.from_pydata(p.tolist(), [], f); bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    before = [x.normal.copy() for x in bm.faces]; bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.faces.ensure_lookup_table()
    n = sum(1 for x, b in zip(bm.faces, before) if x.normal.dot(b) < 0); bm.free(); bpy.data.meshes.remove(me); return n
ALLP, ALLF, ALLU, ALLA, WHO = [], [], [], [], []
place = {"band": (.01, .01), "knot": (.37, .34), "tailR": (.01, .34), "tailL": (.01, .46)}
for name, p, f, u, a in PIECES:
    nf = flipped(p, f); log(name, "faces", len(f), "turned the wrong way", nf)
    if nf > len(f) / 2:
        f = [x[::-1] for x in f]; u = [[(c[0], -c[1]) for c in x[::-1]] for x in u]; a = [x[::-1] for x in a]
        vmin = min(c[1] for x in u for c in x); u = [[(c[0], c[1] - vmin) for c in x] for x in u]
    k = sum(len(x) for x in ALLP); ALLP.append(p); ALLF += [[v + k for v in x] for x in f]; ox, oy = place[name]
    ALLU += [[(c[0] + ox, c[1] + oy) for c in x] for x in u]; ALLA += a; WHO += [name] * len(f)
V = np.concatenate(ALLP); SQ = .60; UV = np.array(ALLU) / SQ; AT = np.array(ALLA, np.float32)
log("uv range", UV.min((0, 1)).round(3), UV.max((0, 1)).round(3))
assert UV.min() > 0 and UV.max() < 1

me = bpy.data.meshes.new("Belt_Kaito"); me.from_pydata(V.tolist(), [], ALLF); me.update(); me.polygons.foreach_set("use_smooth", [True] * len(ALLF))
o = bpy.data.objects.new("Belt_Kaito", me); s.collection.objects.link(o)
me.uv_layers.new(name="UV1_Skin").data.foreach_set("uv", UV.reshape(-1, 2).astype(np.float32).ravel())

# ================================================================ bones for the tails, under Hips
activate(rig); bpy.ops.object.mode_set(mode='EDIT'); eb = rig.data.edit_bones; Mi = rig.matrix_world.inverted(); T_ = .12; BONES = []
for side, (path, L) in TAILS.items():
    par = eb["Hips"]; marks = T_ + (1 - T_) * np.arange(5) / 4
    for k in range(4):
        nm_ = f"Phys_Belt{side}{k + 1}"
        if nm_ in eb: eb.remove(eb[nm_])
        b = eb.new(nm_); at = lambda m: Vector([float(np.interp(m * L[-1], L, path[:, c])) for c in range(3)])
        b.head, b.tail = Mi @ at(marks[k]), Mi @ at(marks[k + 1]); b.parent = par; b.use_connect = k > 0; b.use_deform = True; par = b; BONES.append(nm_)
bpy.ops.object.mode_set(mode='OBJECT'); log("bones added", BONES)

# ================================================================ weights: band and knot on the hips (like the jacket's belt line), tails down their chains
keep = ["Hips"] + BONES; Wt = np.zeros((len(V), len(keep))); Wt[:, 0] = 1; k0 = 0
for name, p, f, u, a in PIECES:
    if name.startswith("tail"):
        side = name[-1]; path, L = TAILS[side]; tt = np.repeat(L / L[-1], 8); sp = (tt - T_) / (1 - T_) * 4
        for i, x in enumerate(sp):
            w = np.array([max(0, 1 - abs(x + .5))] + [max(0, 1 - abs(x - (c + .5))) for c in range(4)]); w = w if w.sum() > 0 else np.r_[0, 0, 0, 0, 1]
            row = np.zeros(len(keep)); row[0] = w[0]; row[[keep.index(f"Phys_Belt{side}{c + 1}") for c in range(4)]] = w[1:]; Wt[k0 + i] = row / row.sum()
    k0 += len(p)
set_weights(o, Wt, keep, rig)

# ================================================================ UV2 from the body under it
bme = body.data; bco = coords(bme); vi = np.empty(len(bme.loops), int); bme.loops.foreach_get("vertex_index", vi)
b2 = np.empty(len(bme.loops) * 2); bme.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2); BU = np.zeros(len(bco)); BU[vi] = b2.reshape(-1, 2)[:, 0]
m = (bco[:, 2] > .80) & (bco[:, 2] < 1.1) & (np.abs(bco[:, 0]) < .25); kt = KDTree(int(m.sum()))
for i in np.nonzero(m)[0]:
    kt.insert(bco[i], int(i))
kt.balance(); CU = np.array([BU[kt.find(Vector(p))[1]] for p in V]); lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv)
l2 = me.uv_layers.new(name="UV2_Gradient", do_init=False); l2.data.foreach_set("uv", np.stack([np.clip(CU, 0, 1)[lv], np.clip(V[:, 2] / 1.82, 0, 1)[lv]], 1).ravel())
me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True

# ================================================================ paint: navy cloth, sea-blue stitch lines on the band, ivory bars near the tail ends
SIZE, BK = 1024, 2048
im, on, twice = raster(UV, AT, BK); log("uv texels drawn twice", twice, "of", int(on.sum()))
PART, AL, AC, END = np.moveaxis(im, 2, 0); PART = np.round(PART).astype(int); PART[~on] = -1
band, knot, tail = PART == 0, PART == 1, PART >= 2; al, ac, end = AL * 1000, AC * 1000, END * 1000; ZHm = ZH * 1000
rng = np.random.default_rng(5); raw = rng.standard_normal((2, BK, BK)).astype(np.float32)
thread = norm(blur(blur(raw[0], 8, 1), 2, 0)) + norm(blur(blur(raw[1], 8, 0), 2, 1)); soft = norm(blur(blur(rng.standard_normal((BK, BK)).astype(np.float32), 80, 0), 80, 1))
outer = band & (ac < ZHm + .5)
lines = band * (groove(ac - 19, .9) + groove(ac - 46, .9)) * outer                      # two stitched lines along the band
tw_ = 40 + 6 * np.clip(al / 330, 0, 1)                     # tails: stitches 4 mm in from both edges, on both faces
facepos = np.where(ac < tw_ + 2.5, ac, ac - tw_ - TH * 1000)
tst = tail * dash(al, 6) * (groove(facepos - 4, .8) + groove(facepos - (tw_ - 4), .8))
bars = tail * np.clip(groove(end - 40, 3.5) + groove(end - 24, 3.5), 0, 1)
kline = knot * groove(ac - (-al * .55 + 4), 1.4)                                       # a sea-blue stitch across the knot
crease = knot * groove(ac - al * 1.0, 5) + band * groove(ac - ZHm * .5, 6) * .3
edge = band * (groove(ac, 2.2) + groove(ac - ZHm, 2.2)) * outer
height = .05 * thread - .6 * (lines + tst) + .4 * bars - .8 * crease + .6 * edge
gy, gx = np.gradient(height.astype(np.float32)); gx[~on] = gy[~on] = 0; nm = np.zeros((BK, BK, 3), np.float32); nm[..., 2] = 1
nm[..., 0] -= gx * 1.4; nm[..., 1] -= gy * 1.4; nm /= np.linalg.norm(nm, axis=2, keepdims=True)
navy, sea, ivory = (np.array(c, np.float32) for c in ((.122, .176, .361), (.247, .435, .682), (.885, .858, .800)))
col = navy * (1 + .05 * thread + .04 * soft)[..., None]
def shift(mk, c):
    global col
    mk = np.clip(mk, 0, 1)[..., None]; col = col * (1 - mk) + np.array(c, np.float32) * mk
shift(lines, sea); shift(kline, sea); shift(.8 * tst, sea * .9); shift(bars, ivory * (1 + .02 * thread)[..., None]); col *= (1 - .35 * np.clip(crease, 0, 1))[..., None]
ao = np.ones((BK, BK), np.float32) - .45 * (band & ~outer) - .25 * crease - .2 * knot * np.clip(-ac / 37, 0, 1)
sm = .17 + .02 * soft - .02 * thread + .06 * bars; mask = np.stack([np.zeros_like(sm), np.clip(ao, 0, 1), np.zeros_like(sm), np.clip(sm, .05, .5)], 2); col[~on] = navy
finish_material(o, "Belt_Kaito", col, nm, mask, BK, SIZE)

# ================================================================ checks
w = np.zeros((len(V), len(o.vertex_groups)))
for v in me.vertices:
    for g in v.groups:
        w[v.index, g.group] = g.weight
log("points", len(V), "quads", len(me.polygons), "triangles", 2 * len(me.polygons), "all quads", all(len(p.vertices) == 4 for p in me.polygons))
log("bones per point max", int((w > 0).sum(1).max()), "weight sums", round(w.sum(1).min(), 4), round(w.sum(1).max(), 4), "size z", round(V[:, 2].min(), 3), round(V[:, 2].max(), 3))
bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Belt.blend")); log("DONE", round(time.time() - T0), "s")
