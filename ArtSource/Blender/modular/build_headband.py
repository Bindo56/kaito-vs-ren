r"""Step 13: Kaito's headband (band, knot at the back, two tails) and ankle wraps, each a separate mesh on the shared skeleton.

Run: run.ps1 build_headband.py -Blend out\Gloves.blend <out_dir>      writes Headband.blend and textures\T_Headband_Kaito_*.png, T_Wraps_Kaito_*.png
Headband: a tilted band pulled taut round the skull (the hair goes under it), a small knot at the back and two tails that hang
behind the neck, each on a chain of four bones under Head (HeadbandTail_A1..4, HeadbandTail_B1..4) for spring physics in Unity.
Ankle wraps: a quad tube from under the trouser hem, round the ankle and heel, to the middle of the foot, painted as
overlapping cotton tape. Body vertex group Under_Wraps marks the skin to hide.
"""
import sys, os, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth import *
from mathutils.kdtree import KDTree

A = sys.argv[sys.argv.index("--") + 1:]; OUT = A[0]
log = logger(os.path.join(OUT, "headband_log.txt")); T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]; jacket = bpy.data.objects["Jacket_Kaito"]
for n in ("Headband_Kaito", "Wraps_Kaito"):
    if bpy.data.objects.get(n): bpy.data.objects.remove(bpy.data.objects[n])
bme = body.data; bco = coords(bme); names = [g.name for g in body.vertex_groups]
DOM = np.full(len(bco), "", object); best = np.zeros(len(bco))
for v in bme.vertices:
    for g in v.groups:
        if g.weight > best[v.index]:
            best[v.index] = g.weight; DOM[v.index] = names[g.group]
vi = np.empty(len(bme.loops), int); bme.loops.foreach_get("vertex_index", vi); b2 = np.empty(len(bme.loops) * 2); bme.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2)
BU = np.zeros(len(bco)); BU[vi] = b2.reshape(-1, 2)[:, 0]
def head(n): return np.array(rig.matrix_world @ rig.data.bones[n].head_local)
def unit(a): return a / np.linalg.norm(a, axis=-1, keepdims=True)
def part_tree(m):
    return BVHTree.FromPolygons(bco.tolist(), [p.vertices[:] for p in bme.polygons if all(m[i] for i in p.vertices)])
def flipped(p, f):
    me = bpy.data.meshes.new("t"); me.from_pydata(p.tolist(), [], f); bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    before = [x.normal.copy() for x in bm.faces]; bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.faces.ensure_lookup_table()
    n = sum(1 for x, b in zip(bm.faces, before) if x.normal.dot(b) < 0); bm.free(); bpy.data.meshes.remove(me); return n
def assemble(name, pieces, place, SQ):
    """pieces: (name, points, faces, uv in metres, attr); turns pieces outwards, packs the UVs and makes the object"""
    P_, F_, U_, A_ = [], [], [], []
    for pn, p, f, u, a in pieces:
        nf = flipped(p, f); log(name, pn, "faces", len(f), "turned the wrong way", nf)
        if nf > len(f) / 2:
            f = [x[::-1] for x in f]; u = [[(-c[0], c[1]) for c in x[::-1]] for x in u]; a = [x[::-1] for x in a]
            umin = min(c[0] for x in u for c in x); u = [[(c[0] - umin, c[1]) for c in x] for x in u]
        k = sum(len(x) for x in P_); P_.append(p); F_ += [[v + k for v in x] for x in f]; ox, oy = place[pn]
        U_ += [[(c[0] + ox, c[1] + oy) for c in x] for x in u]; A_ += a
    V = np.concatenate(P_); UV = np.array(U_) / SQ; log(name, "uv range", UV.min((0, 1)).round(3), UV.max((0, 1)).round(3)); assert UV.min() > 0 and UV.max() < 1
    me = bpy.data.meshes.new(name); me.from_pydata(V.tolist(), [], F_); me.update(); me.polygons.foreach_set("use_smooth", [True] * len(F_))
    o = bpy.data.objects.new(name, me); s.collection.objects.link(o); me.uv_layers.new(name="UV1_Skin").data.foreach_set("uv", UV.reshape(-1, 2).astype(np.float32).ravel())
    return o, V, UV, np.array(A_, np.float32)
def uv2(o, V, m):
    kt = KDTree(int(m.sum()))
    for i in np.nonzero(m)[0]:
        kt.insert(bco[i], int(i))
    kt.balance(); CU = np.array([BU[kt.find(Vector(p))[1]] for p in V]); me = o.data; lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv)
    l2 = me.uv_layers.new(name="UV2_Gradient", do_init=False); l2.data.foreach_set("uv", np.stack([np.clip(CU, 0, 1)[lv], np.clip(V[:, 2] / 1.82, 0, 1)[lv]], 1).ravel())
    me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True
def check(o, V):
    me = o.data; w = np.zeros((len(V), len(o.vertex_groups)))
    for v in me.vertices:
        for gg in v.groups:
            w[v.index, gg.group] = gg.weight
    log(o.name, "points", len(V), "quads", len(me.polygons), "triangles", 2 * len(me.polygons), "all quads", all(len(p.vertices) == 4 for p in me.polygons),
        "bones per point max", int((w > 0).sum(1).max()), "weight sums", round(w.sum(1).min(), 4), round(w.sum(1).max(), 4))
def cube_knot(centre, hs, turn, flat_axis, flat_at, n=5):
    key, KP, KF = {}, [], []
    def kv(p):
        q = p / np.linalg.norm(p); q = np.sign(q) * np.abs(q) ** .55; t = tuple(np.round(p, 5))
        if t not in key: key[t] = len(KP); KP.append(q)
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
    KP = np.array(KP) * hs; x, z = KP[:, 0] * math.cos(turn) - KP[:, 2] * math.sin(turn), KP[:, 0] * math.sin(turn) + KP[:, 2] * math.cos(turn); KP[:, 0], KP[:, 2] = x, z
    KP[:, flat_axis] = np.clip(KP[:, flat_axis], -flat_at, flat_at) if flat_at else KP[:, flat_axis]; return KP + centre, KF
def ribbon(path, w, th, sgn, kind):
    T = unit(np.gradient(path, axis=0)); n = len(path); t = np.linspace(0, 1, n)
    W0 = unit(np.cross(T, np.array((0, 1, 0)))); NF = np.cross(W0, T); turn = .35 * np.sin(math.pi * t * 1.3) * sgn
    Wd = W0 * np.cos(turn)[:, None] + NF * np.sin(turn)[:, None]; NF = np.cross(Wd, T); acr = np.array((-.5, -1 / 6, 1 / 6, .5)); P = []
    for k in range(n):
        P += [path[k] + Wd[k] * a * w[k] + NF[k] * th / 2 for a in acr] + [path[k] + Wd[k] * a * w[k] - NF[k] * th / 2 for a in acr[::-1]]
    L = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1)))); F, U, AT = [], [], []
    def vloop(k):
        a = (acr + .5) * w[k]; return np.concatenate((a, w[k] + th + (w[k] - a[::-1]), [2 * w[k] + 2 * th]))
    for k in range(n - 1):
        for j in range(8):
            F.append([k * 8 + j, (k + 1) * 8 + j, (k + 1) * 8 + (j + 1) % 8, k * 8 + (j + 1) % 8]); cs = [(k, j), (k + 1, j), (k + 1, j + 1), (k, j + 1)]
            U.append([(L[a], vloop(a)[b]) for a, b in cs]); AT.append([(kind, L[a], vloop(a)[b], L[-1] - L[a]) for a, b in cs])
    for k in (0, n - 1):
        for a in range(3):
            F.append([k * 8 + a, k * 8 + a + 1, k * 8 + 6 - a, k * 8 + 7 - a])
            U.append([(L[k], vloop(k)[a]), (L[k], vloop(k)[a + 1]), (L[k] + th, vloop(k)[a + 1]), (L[k] + th, vloop(k)[a])]); AT.append([(kind, L[k], 0, L[-1] - L[k])] * 4)
    return np.array(P), F, U, AT, L
def add_chain(prefix, path, L, parent, start=.12):
    activate(rig); bpy.ops.object.mode_set(mode='EDIT'); eb = rig.data.edit_bones; Mi = rig.matrix_world.inverted(); par = eb[parent]; marks = start + (1 - start) * np.arange(5) / 4; out = []
    at = lambda m: Vector([float(np.interp(m * L[-1], L, path[:, c])) for c in range(3)])
    for k in range(4):
        nm_ = f"{prefix}{k + 1}"
        if nm_ in eb: eb.remove(eb[nm_])
        b = eb.new(nm_); b.head, b.tail = Mi @ at(marks[k]), Mi @ at(marks[k + 1]); b.parent = par; b.use_connect = k > 0; b.use_deform = True; par = b; out.append(nm_)
    bpy.ops.object.mode_set(mode='OBJECT'); return out
def chain_weights(L, parent_col, cols, start=.12):
    tt = np.repeat(L / L[-1], 8); sp = (tt - start) / (1 - start) * 4; W = []
    for x in sp:
        w = np.array([max(0, 1 - abs(x + .5))] + [max(0, 1 - abs(x - (c + .5))) for c in range(4)]); w = w if w.sum() > 0 else np.r_[0, 0, 0, 0, 1]; W.append(w / w.sum())
    return np.array(W)
rng = np.random.default_rng(13); raw = rng.standard_normal((3, 2048, 2048)).astype(np.float32)
thread = norm(blur(blur(raw[0], 7, 1), 2, 0)) + norm(blur(blur(raw[1], 7, 0), 2, 1)); soft = norm(blur(blur(raw[2], 80, 0), 80, 1))
def normal_from(height, on, k=1.4):
    gy, gx = np.gradient(height.astype(np.float32)); gx[~on] = gy[~on] = 0; nm = np.zeros(height.shape + (3,), np.float32); nm[..., 2] = 1
    nm[..., 0] -= gx * k; nm[..., 1] -= gy * k; return nm / np.linalg.norm(nm, axis=2, keepdims=True)
navy, sea, ivory, tape = (np.array(c, np.float32) for c in ((.122, .176, .361), (.247, .435, .682), (.885, .858, .800), (.80, .76, .69)))

# ================================================================ headband
HM = np.isin(DOM, ["Head", "Neck"]) & (bco[:, 2] > 1.55); HT = part_tree(HM); C = np.array((0, -.018)); N = 96
th = np.arange(N) / N * 2 * math.pi; dirs = np.stack([np.sin(th), -np.cos(th)], 1); BH, TH = .030, .004
zc = 1.694 + .016 * np.cos(th); rows = np.linspace(-BH / 2, BH / 2, 4); R = np.zeros(N)
for dz in rows:
    r = np.zeros(N)
    for i, d in enumerate(dirs):
        hit = HT.ray_cast(Vector((C[0] + d[0] * .4, C[1] + d[1] * .4, zc[i] + dz)), Vector((-d[0], -d[1], 0)), .5); r[i] = .4 - hit[3] if hit[0] is not None else .08
    for _ in range(40):
        r = np.maximum(r, (np.roll(r, 1) + np.roll(r, -1)) / 2)
    R = np.maximum(R, r)
R += .0025 + .0055 * (1 - np.cos(th)) / 2                       # over the hair at the sides and back
sec = [(.0008 * math.sin(math.pi * k / 3), dz) for k, dz in enumerate(rows)] + [(-TH, dz) for dz in rows[::-1]]; sec = np.array(sec); M = len(sec)
sv = np.concatenate(([0], np.cumsum(np.hypot(np.diff(np.r_[sec[:, 0], sec[0, 0]]), np.diff(np.r_[sec[:, 1], sec[0, 1]])))))
P = np.array([[(C[0] + dirs[i, 0] * (R[i] + sec[j, 0]), C[1] + dirs[i, 1] * (R[i] + sec[j, 0]), zc[i] + sec[j, 1]) for j in range(M)] for i in range(N)])
su = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(np.r_[P[:, 0], P[:1, 0]], axis=0), axis=1)))); F, U, AT = [], [], []
for i in range(N):
    for j in range(M):
        F.append([i * M + j, ((i + 1) % N) * M + j, ((i + 1) % N) * M + (j + 1) % M, i * M + (j + 1) % M]); cs = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
        U.append([(su[a], sv[b]) for a, b in cs]); AT.append([(0, su[a] - su[-1] * 0, sv[b], 0) for a, b in cs])
pieces = [("band", P.reshape(-1, 3), F, U, AT)]; log("headband length", round(su[-1], 3), "radius", round(R.min(), 3), round(R.max(), 3))
back = np.array((C[0], C[1] + R[N // 2] + .002, zc[N // 2])); KP, KF = cube_knot(back + np.array((0, .010, 0)), np.array((.024, .012, .021)), math.radians(20), 1, .009)
pieces.append(("knot", KP, KF, [[(KP[v, 0] + .03, KP[v, 2] - back[2] + .03) for v in f] for f in KF], [[(1, KP[v, 0], KP[v, 2] - back[2], 0) for v in f] for f in KF]))
WORN = tree(body, jacket); TAIL = {}
for nm_, pts, w0, sg in (("A", [(.008, 1.686), (.06, 1.61), (.11, 1.52), (.15, 1.43)], .030, 1), ("B", [(-.004, 1.682), (.025, 1.60), (.05, 1.50), (.07, 1.40)], .028, -1)):
    q = np.array(pts); d = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1)))); t = np.linspace(0, 1, 17)
    xz = np.stack([np.interp(t * d[-1], d, q[:, k]) for k in range(2)], 1)
    for _ in range(4):
        xz[1:-1] = (xz[:-2] + 2 * xz[1:-1] + xz[2:]) / 4
    y = np.array([(WORN.ray_cast(Vector((x_, 1, z_)), Vector((0, -1, 0)))[0] or Vector((0, back[1], 0))).y for x_, z_ in xz]) + .008 + .03 * t
    y = np.maximum(y, back[1] + .004 - .02 * t); y[0] = max(y[0], back[1] + .004)
    for _ in range(6):
        y[1:-1] = np.maximum(y[1:-1], (y[:-2] + y[2:]) / 2)
    path = np.stack([xz[:, 0], y, xz[:, 1]], 1); TP, TF, TU, TA, L = ribbon(path, w0 + .006 * t, .003, sg, 2 if nm_ == "A" else 3)
    pieces.append(("tail" + nm_, TP, TF, TU, TA)); TAIL[nm_] = (path, L); log("headband tail", nm_, "length", round(L[-1], 3), "bottom z", round(path[-1, 2], 3))
o, V, UV, AT = assemble("Headband_Kaito", pieces, {"band": (.01, .01), "knot": (.01, .26), "tailA": (.01, .10), "tailB": (.01, .18)}, .64)
keep = ["Head"]; k0 = 0; Wt = []
for side in ("A", "B"):
    keep += add_chain(f"HeadbandTail_{side}", *TAIL[side], "Head")
W = np.zeros((len(V), len(keep))); W[:, 0] = 1; k0 = 0
for pn, p, f, u, a in pieces:
    if pn.startswith("tail"):
        side = pn[-1]; cw = chain_weights(TAIL[side][1], 0, None); cols = [0] + [keep.index(f"HeadbandTail_{side}{c + 1}") for c in range(4)]
        W[k0:k0 + len(p)] = 0; W[k0:k0 + len(p)][:, cols] = cw
        for i in range(len(p)):
            W[k0 + i, cols] = cw[i]
    k0 += len(p)
set_weights(o, W, keep, rig); uv2(o, V, HM | (np.isin(DOM, ["UpperChest", "Neck"])))
BK = 2048; im, on, twice = raster(UV, AT, BK); log("headband texels drawn twice", twice, "of", int(on.sum()))
PART, AL, AC, END = np.moveaxis(im, 2, 0); PART = np.round(PART).astype(int); PART[~on] = -1; band, knot, tail = PART == 0, PART == 1, PART >= 2; al, ac, end = AL * 1000, AC * 1000, END * 1000
outer = band & (ac < BH * 1000 + .4); front = su[-1] * 1000 * 0                             # u = 0 is straight at the front
du = np.minimum(al, su[-1] * 1000 - al)
line = outer * groove(ac - 15, .9) * (du > 22); tst = tail * dash(al, 6) * (groove(np.where(ac < 36, ac, ac - 37) - 3.5, .7))
CON = os.path.join(HERE, "..", "..", "Concept", "Outfits"); cr = read_image(os.path.join(CON, "Pattern_Crest_Wave.png")); ch = cr.shape[0]
sgu = np.where(al < su[-1] * 500, al, al - su[-1] * 1000); cu, cv = sgu / 34 + .5, (ac - 15) / 34 + .5; cm = outer & (cu > 0) & (cu < 1) & (cv > 0) & (cv < 1)
ca = sample(cr, cu * ch - .5, cv * ch - .5, False)[..., 3] * cm
crease = knot * groove(ac - al, 4) + tail * groove(END * 0 + al % 90 - 45, 9) * .15
height = .05 * thread - .6 * (line + tst) + .5 * ca - .7 * crease
col = navy * (1 + .05 * thread + .04 * soft)[..., None]
def shift(c_, mk, cc):
    mk = np.clip(mk, 0, 1)[..., None]; return c_ * (1 - mk) + np.array(cc, np.float32) * mk
col = shift(col, line, sea); col = shift(col, .8 * tst, sea * .9); col = shift(col, ca, ivory); col *= (1 - .3 * np.clip(crease, 0, 1))[..., None]
ao = np.ones((BK, BK), np.float32) - .45 * (band & ~outer) - .2 * crease; sm = .18 + .02 * soft - .02 * thread
mask = np.stack([np.zeros_like(sm), np.clip(ao, 0, 1), np.zeros_like(sm), np.clip(sm, .05, .5)], 2); col[~on] = navy
finish_material(o, "Headband_Kaito", col, normal_from(height, on), mask, BK, 1024); check(o, V)

# ================================================================ ankle wraps
S0, SE, MW, ROWS = -.15, .095, 32, 24; SS = np.linspace(S0, SE, ROWS); pieces, COVER, RINGINFO = [], [], {}
for side, sg in (("Left", 1), ("Right", -1)):
    ankle, knee, ball = head(side + "Foot"), head(side + "LowerLeg"), head(side + "Toes")
    sh, ft = unit(ankle - knee), unit(ball - ankle)
    def centre(x):
        d = unit(sh + (ft - sh) * float(ramp(x, -.10, .08))); return ankle + d * x + np.array((0, .016, .012)) * float(ramp(x, -.06, .03))
    Cc = np.array([centre(x) for x in SS]); TT = unit(np.gradient(Cc, axis=0)); up = np.array((-sg, 0, 0)); Xo = unit(up - TT * (TT @ up)[:, None]); Yo = np.cross(TT, Xo)
    keepv = np.isin(DOM, [side + "LowerLeg", side + "Foot"]) & (np.linalg.norm(bco - ankle, axis=1) < .25); bvh = part_tree(keepv)
    phi = np.arange(MW) / MW * 2 * math.pi; R = np.full((ROWS, MW), np.nan)
    for j in range(ROWS):
        for i, f in enumerate(phi):
            h = bvh.ray_cast(Vector(Cc[j]), Vector(Xo[j] * math.cos(f) + Yo[j] * math.sin(f)), .12)
            if h[0] is not None: R[j, i] = h[3]
        ok = ~np.isnan(R[j])
        if ok.sum() < 3: R[j] = R[j - 1]; continue
        R[j] = np.interp(phi, np.r_[phi[ok] - 2 * math.pi, phi[ok], phi[ok] + 2 * math.pi], np.tile(R[j, ok], 3))
        for _ in range(30):
            R[j] = np.maximum(R[j], (np.roll(R[j], 1) + np.roll(R[j], -1)) / 2)
    for _ in range(6):
        R[1:-1] = .5 * R[1:-1] + .25 * (R[:-2] + R[2:])
    ROUT, RIN = R + .0028, R + .0006; P = np.zeros((MW, 2 * ROWS, 3))
    for i, f in enumerate(phi):
        for j in range(ROWS):
            d = Xo[j] * math.cos(f) + Yo[j] * math.sin(f); P[i, j] = Cc[j] + d * ROUT[j, i]; P[i, 2 * ROWS - 1 - j] = Cc[j] + d * RIN[j, i]
    K = 2 * ROWS; F, U, AT = [], [], []
    prof = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(np.r_[P.mean(0), P.mean(0)[:1]], axis=0), axis=1)))); vv = np.where(np.arange(K + 1) <= ROWS, prof, prof[ROWS] + (prof - prof[ROWS]) * .3)
    arc = np.zeros((K, MW + 1))
    for j in range(K):
        ring = np.r_[P[:, j], P[:1, j]]; arc[j, 1:] = np.cumsum(np.linalg.norm(np.diff(ring, axis=0), axis=1))
    for i in range(MW):
        for j in range(K):
            F.append([i * K + j, ((i + 1) % MW) * K + j, ((i + 1) % MW) * K + (j + 1) % K, i * K + (j + 1) % K]); cs = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            U.append([(arc[b % K, a], vv[b]) for a, b in cs]); AT.append([(0 if (b < ROWS and j < ROWS - 1) else 1, a / MW, prof[min(b, K)] if b <= ROWS else prof[ROWS], 0) for a, b in cs])
    pieces.append((side, P.reshape(-1, 3), F, U, AT))
    rel = bco - ankle; sa = np.where(rel @ ft > 0, rel @ ft, rel @ sh); core = np.isin(DOM, [side + "LowerLeg", side + "Foot"]) & (np.linalg.norm(rel, axis=1) < .25)
    COVER += list(np.nonzero(core & (sa > S0 + .03) & (sa < SE - .038))[0]); log("wrap", side, "radius", round(R.min(), 3), round(R.max(), 3), "length", round(prof[ROWS - 1], 3))
o, V, UV, AT = assemble("Wraps_Kaito", pieces, {"Left": (.01, .01), "Right": (.01, .34)}, .66)
LR = ("Left", "Right"); keep = [a + b for a in LR for b in ("LowerLeg", "Foot")]; to = {a + "Toes": a + "Foot" for a in LR} | {a + "UpperLeg": a + "LowerLeg" for a in LR}
W = body_weights(body, keep, to); ok = (W.sum(1) > .5) & (bco[:, 2] < .6); kt = KDTree(int(ok.sum()))
for i in np.nonzero(ok)[0]:
    kt.insert(bco[i], int(i))
kt.balance(); GW = np.zeros((len(V), len(keep)))
for i, p in enumerate(V):
    near = kt.find_n(Vector(p), 8); w = np.array([1 / (d + .003) for _, _, d in near]); GW[i] = (W[[n for _, n, _ in near]] * w[:, None]).sum(0) / w.sum()
set_weights(o, GW / GW.sum(1, keepdims=True), keep, rig); uv2(o, V, ok)
g = body.vertex_groups.get("Under_Wraps") or body.vertex_groups.new(name="Under_Wraps"); g.remove(range(len(bco))); g.add([int(i) for i in COVER], 1, 'REPLACE'); log("body points under the wraps", len(COVER))
im, on, twice = raster(UV, AT, BK); log("wraps texels drawn twice", twice, "of", int(on.sum()))
INS, ARC, ALONG, _ = np.moveaxis(im, 2, 0); outer = on & (INS < .5); a_, s_ = ARC * 1000, ALONG * 1000
pitch = 24.0; ph = ((s_ + pitch * ARC) % pitch) / pitch      # one pitch per turn, so the tape meets itself at the seam                     # tape wound on a slant, each turn over the one before
lap = ramp(ph, .0, .10) * (1 - .55 * ph); edge = groove(ph * pitch, 1.1) + groove((1 - ph) * pitch, .6)
weave = norm(blur(blur(raw[0], 3, 1), 3, 0))
height = .03 * weave + 1.8 * lap - .5 * edge
col = tape * (1 + .03 * weave + .05 * soft)[..., None] * (1 - .28 * edge - .14 * (1 - lap))[..., None]
dirt = np.clip(ramp(s_, 180, 240) * .35 + .15 * soft, 0, 1); col = col * (1 - dirt[..., None]) + np.array((.55, .50, .44), np.float32) * dirt[..., None]
ao = np.where(outer, 1 - .25 * edge, .45); sm = .12 + .02 * soft; mask = np.stack([np.zeros_like(sm), np.clip(ao, 0, 1), np.zeros_like(sm), np.clip(sm, .05, .5)], 2); col[~on] = tape
finish_material(o, "Wraps_Kaito", col, normal_from(height, on), mask, BK, 1024); check(o, V)
bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Headband.blend")); log("DONE", round(time.time() - T0), "s")
