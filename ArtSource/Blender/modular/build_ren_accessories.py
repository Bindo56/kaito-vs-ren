r"""Step 17c: Ren's small pieces, each a separate mesh on the shared skeleton.

Run: run.ps1 build_ren_accessories.py -Blend out\Coat_Ren.blend <out_dir>       writes Accessories_Ren.blend and textures\T_*_Ren_*.png
Sash_Ren: wide black band pulled taut over the coat with a gold cord, a knot on the left hip and one tail on Phys_Sash1..4.
Gauntlets_Ren: fingerless black leather from mid forearm to the knuckles, red knuckle plate and palm, red bands with gold lines,
a gold flame crest on the back of the hand. Wraps_Ren: dark red cloth wound from under the trouser cuff to the ankle, two black
straps, bare feet. ArmBand_Ren: black and gold, right upper arm only. HairCord_Ren: red and gold ring round the ponytail tie
with two short cords on Phys_CordA1..4 / B1..4 under Head. Body vertex groups Under_*_Ren mark the skin each piece hides.
"""
import sys, os, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth import *
from mathutils.kdtree import KDTree

A = sys.argv[sys.argv.index("--") + 1:]; OUT = A[0]
log = logger(os.path.join(OUT, "accessories_ren_log.txt")); T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]; trousers, coat = bpy.data.objects["Trousers_Ren"], bpy.data.objects["Coat_Ren"]
for n in ("Sash_Ren", "Gauntlets_Ren", "Wraps_Ren", "ArmBand_Ren", "HairCord_Ren"):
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
blk, red, red2, gold, ember, cream = (np.array(c, np.float32) for c in ((.082, .075, .102), (.639, .125, .122), (.36, .055, .065), (.851, .631, .235), (.867, .353, .110), (.80, .76, .69)))
BK = 2048
def paint_out(o, name, col, height, on, ao, sm, base):
    mask = np.stack([np.zeros_like(sm), np.clip(ao, 0, 1), np.zeros_like(sm), np.clip(sm, .05, .55)], 2); col = col.copy(); col[~on] = base
    finish_material(o, name, col, normal_from(height, on), mask, BK, 1024); check(o, o_V[name])
def over(c_, mk, cc):
    mk = np.clip(mk, 0, 1)[..., None]; return c_ * (1 - mk) + np.asarray(cc, np.float32) * mk
def skin_weights(o, V, keep, to, m, k=8):
    W = body_weights(body, keep, to); ok = m & (W.sum(1) > .5); kt = KDTree(int(ok.sum()))
    for i in np.nonzero(ok)[0]:
        kt.insert(bco[i], int(i))
    kt.balance(); GW = np.zeros((len(V), len(keep)))
    for i, p in enumerate(V):
        near = kt.find_n(Vector(p), k); w = np.array([1 / (d + .003) for _, _, d in near]); GW[i] = (W[[n for _, n, _ in near]] * w[:, None]).sum(0) / w.sum()
    set_weights(o, GW / GW.sum(1, keepdims=True), keep, rig); uv2(o, V, ok); return ok
def tube(Cc, Xo, Yo, bvh, SS, MW, lift, rin=-.0015, reach=.12, bridge=30, smooth=6, tag=0):
    """quad tube fitted round a centre line: outside rows, then inside rows back, joined at both openings; attr (inside, around 0..1, along m, tag, arc from the back)"""
    ROWS = len(SS); phi = np.arange(MW) / MW * 2 * math.pi; R = np.full((ROWS, MW), np.nan)
    for j in range(ROWS):
        for i, f in enumerate(phi):
            h = bvh.ray_cast(Vector(Cc[j]), Vector(Xo[j] * math.cos(f) + Yo[j] * math.sin(f)), reach)
            if h[0] is not None: R[j, i] = h[3]
        ok = ~np.isnan(R[j])
        if ok.sum() < 3:
            R[j] = R[j - 1] if j else np.full(MW, .04); continue
        R[j] = np.interp(phi, np.r_[phi[ok] - 2 * math.pi, phi[ok], phi[ok] + 2 * math.pi], np.tile(R[j, ok], 3))
        for _ in range(bridge):
            R[j] = np.maximum(R[j], (np.roll(R[j], 1) + np.roll(R[j], -1)) / 2)
    for _ in range(smooth):
        R[1:-1] = .5 * R[1:-1] + .25 * (R[:-2] + R[2:])
    ROUT, RIN = R + lift, R + rin; P = np.zeros((MW, 2 * ROWS, 3))
    for i, f in enumerate(phi):
        for j in range(ROWS):
            d = Xo[j] * math.cos(f) + Yo[j] * math.sin(f); P[i, j] = Cc[j] + d * ROUT[j, i]; P[i, 2 * ROWS - 1 - j] = Cc[j] + d * RIN[j, i]
    for _ in range(2):                                        # nothing may sit inside the skin: push out, then even the rings out again
        P[:, :ROWS] = clear(P[:, :ROWS].reshape(-1, 3), SKIN, lift)[0].reshape(MW, ROWS, 3); P[:, ROWS:] = clear(P[:, ROWS:].reshape(-1, 3), SKIN, rin)[0].reshape(MW, ROWS, 3)
        P = .5 * P + .25 * (np.roll(P, 1, 0) + np.roll(P, -1, 0))
    P[:, :ROWS] = clear(P[:, :ROWS].reshape(-1, 3), SKIN, lift * .8)[0].reshape(MW, ROWS, 3); P[:, ROWS:] = clear(P[:, ROWS:].reshape(-1, 3), SKIN, rin * .8)[0].reshape(MW, ROWS, 3)
    K = 2 * ROWS; F, U, AT = [], [], []
    prof = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(np.r_[P.mean(0), P.mean(0)[:1]], axis=0), axis=1)))); vv = np.where(np.arange(K + 1) <= ROWS, prof, prof[ROWS] + (prof - prof[ROWS]) * .3)
    arc = np.zeros((K, MW + 1))
    for j in range(K):
        ring = np.r_[P[:, j], P[:1, j]]; arc[j, 1:] = np.cumsum(np.linalg.norm(np.diff(ring, axis=0), axis=1))
    for i in range(MW):
        for j in range(K):
            F.append([i * K + j, ((i + 1) % MW) * K + j, ((i + 1) % MW) * K + (j + 1) % K, i * K + (j + 1) % K]); cs = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            U.append([(arc[b % K, a], vv[b]) for a, b in cs])
            AT.append([(0 if (b < ROWS and j < ROWS - 1) else 1, a / MW, SS[min(b, K - 1 - b)] if b < K else SS[0], tag, arc[b % K, a] - arc[b % K, MW // 2]) for a, b in cs])
    return P.reshape(-1, 3), F, U, AT, R
o_V = {}
SKIN = tree(body)
LR = (("Left", 1), ("Right", -1))

# ================================================================ sash: wide black band over the coat, knot on the left hip, one tail
WORN = tree(body, trousers, coat); CLOTH = tree(trousers, coat); C = np.array((0, .010))
ZS = np.linspace(.900, .990, 7); TH = .005; N = 128; th = np.arange(N) / N * 2 * math.pi; dirs = np.stack([np.sin(th), -np.cos(th)], 1); R = np.zeros(N)
for z in ZS:
    r = np.zeros(N)
    for i, d in enumerate(dirs):
        hit = CLOTH.ray_cast(Vector((C[0] + d[0] * .6, C[1] + d[1] * .6, z)), Vector((-d[0], -d[1], 0)), 1.0); r[i] = .6 - hit[3] if hit[0] is not None else .17
    for _ in range(60):
        r = np.maximum(r, (np.roll(r, 1) + np.roll(r, -1)) / 2)
    R = np.maximum(R, r)
R = relax(R[:, None], (np.r_[np.arange(N), np.arange(N)], np.r_[(np.arange(N) + 1) % N, (np.arange(N) - 1) % N], np.full(N, 2)), 4, .5)[:, 0] + .004
sec = np.array([(.0015 * math.sin(math.pi * k / (len(ZS) - 1)), z) for k, z in enumerate(ZS)] + [(-TH, z) for z in ZS[::-1]]); M = len(sec); ZH = ZS[-1] - ZS[0]
sv = np.concatenate(([0], np.cumsum(np.hypot(np.diff(np.r_[sec[:, 0], sec[0, 0]]), np.diff(np.r_[sec[:, 1], sec[0, 1]])))))
P = np.array([[(C[0] + dirs[i, 0] * (R[i] + sec[j, 0]), C[1] + dirs[i, 1] * (R[i] + sec[j, 0]), sec[j, 1]) for j in range(M)] for i in range(N)])
su = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(np.r_[P[:, 0], P[:1, 0]], axis=0), axis=1)))); half = su[N // 2]; F, U, AT = [], [], []
for i in range(N):
    h = 0 if i < N // 2 else 1
    for j in range(M):
        F.append([i * M + j, ((i + 1) % N) * M + j, ((i + 1) % N) * M + (j + 1) % M, i * M + (j + 1) % M]); cs = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
        U.append([(su[a] - h * half, sv[b] + h * .24) for a, b in cs]); AT.append([(0, su[a], sv[b], 0) for a, b in cs])
pieces = [("band", P.reshape(-1, 3), F, U, AT)]
ka = .62; kd = np.array((math.sin(ka), -math.cos(ka))); ki = int(round(ka / (2 * math.pi) * N)); kr = R[ki] + .002
KC = np.array((C[0] + kd[0] * (kr + .013), C[1] + kd[1] * (kr + .013), .948)); KP, KF = cube_knot(np.zeros(3), np.array((.038, .016, .034)), math.radians(12), 1, .0125)
rot = np.array(((math.cos(ka), -math.sin(ka), 0), (math.sin(ka), math.cos(ka), 0), (0, 0, 1))); KP = KP @ rot.T + KC
pieces.append(("knot", KP, KF, [[(float((KP[v] - KC) @ np.r_[math.cos(ka), math.sin(ka), 0]) + .05, KP[v, 2] - KC[2] + .045) for v in f] for f in KF], [[(1, float((KP[v] - KC) @ np.r_[math.cos(ka), math.sin(ka), 0]), KP[v, 2] - KC[2], 0) for v in f] for f in KF]))
t = np.linspace(0, 1, 19); pts = np.array([KC + np.array((0, 0, -.02)), KC + np.array((.012, -.004, -.12)), KC + np.array((.020, -.002, -.24)), KC + np.array((.024, .002, -.33))])
d_ = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1)))); path = np.stack([np.interp(t * d_[-1], d_, pts[:, k]) for k in range(3)], 1)
for _ in range(4):                                            # keep the tail off the coat, as a smooth line
    path[1:] = clear(path[1:], WORN, .022)[0]
    for _ in range(6):
        path[1:-1] = (path[:-2] + 2 * path[1:-1] + path[2:]) / 4
TP, TF, TU, TA, TL = ribbon(path, .046 + .008 * t, TH, 1, 2); pieces.append(("tail", TP, TF, TU, TA))
o, V, UV, AT_ = assemble("Sash_Ren", pieces, {"band": (.01, .01), "knot": (.01, .50), "tail": (.13, .50)}, max(half + .03, .66)); o_V["Sash_Ren"] = V
keep = ["Hips"] + add_chain("Phys_Sash", path, TL, "Hips"); W = np.zeros((len(V), len(keep))); W[:, 0] = 1; k0 = 0
for pn, p, f, u, a in pieces:
    if pn == "tail":
        W[k0:k0 + len(p)] = chain_weights(TL, 0, None)
    k0 += len(p)
set_weights(o, W, keep, rig); uv2(o, V, (bco[:, 2] > .8) & (bco[:, 2] < 1.1) & (np.abs(bco[:, 0]) < .25))
im, on, twice = raster(UV, AT_, BK); log("sash texels drawn twice", twice, "of", int(on.sum()))
PART, AL, AC, END = np.moveaxis(im, 2, 0); PART = np.round(PART).astype(int); PART[~on] = -1; band, knot, tail = PART == 0, PART == 1, PART == 2; al, ac, end = AL * 1000, AC * 1000, END * 1000; ZHm = ZH * 1000
outer = band & (ac < ZHm + .5); cordb = outer * groove(ac - ZHm * .62, 1.8); fold = band * (groove(ac - ZHm * .3, 5) + groove(ac - ZHm * .8, 4)) * .5
tw_ = 46 + 8 * np.clip(al / 330, 0, 1); fp = np.where(ac < tw_ + 2.5, ac, ac - tw_ - TH * 1000); cordt = tail * groove(fp - tw_ * .5, 1.6) * (end > 20)
tip = tail * np.clip(groove(end - 16, 2.5) + groove(end - 26, 2.5), 0, 1); crease = knot * groove(ac - al * .9, 4)
height = .05 * thread + .9 * (cordb + cordt) - .7 * fold - .8 * crease + .5 * tip
col = blk * (1 + .06 * thread + .05 * soft)[..., None]; col = over(col, cordb + cordt, gold); col = over(col, tip, red); col *= (1 - .3 * np.clip(fold + crease, 0, 1))[..., None]
ao = np.ones((BK, BK), np.float32) - .45 * (band & ~outer) - .25 * crease - .2 * fold; sm = .18 + .02 * soft + .2 * (cordb + cordt)
paint_out(o, "Sash_Ren", col, height, on, ao, sm, blk)

# ================================================================ gauntlets: black leather from mid forearm to the knuckles, red knuckle plate, red and black bands
S0, SE, ROWS = -.165, .091, 30; SS = np.linspace(S0, SE, ROWS); pieces, COVER = [], []
for side, sg in LR:
    wrist, elbow = head(side + "Hand"), head(side + "LowerArm"); kn = np.mean([head(side + f + "Proximal") for f in ("Index", "Middle", "Ring", "Little")], 0)
    fa, hd = unit(wrist - elbow), unit(kn - wrist); spread = unit(head(side + "IndexProximal") - head(side + "LittleProximal"))
    Cc = np.array([wrist + unit(fa + (hd - fa) * float(ramp(x, -.03, .03))) * x for x in SS]); TT = unit(np.gradient(Cc, axis=0))
    Wd = unit(spread - TT * (TT @ spread)[:, None]); Nb = np.cross(TT, Wd)
    if Nb[ROWS // 2] @ np.array((sg, 0, 0)) < 0: Nb = -Nb
    keepv = np.isin(DOM, [side + "Hand", side + "LowerArm"] + [side + f + "Proximal" for f in ("Index", "Middle", "Ring", "Little")]) & (np.linalg.norm(bco - wrist, axis=1) < .22)
    P, F, U, AT, Rr = tube(Cc, -Nb, Wd, part_tree(keepv), SS, 32, .0030, reach=.09, bridge=40, smooth=3, tag=0 if side == "Left" else 1)
    pieces.append((side, P, F, U, AT))
    rel = bco - wrist; sa = np.where(rel @ hd > 0, rel @ hd, rel @ fa)
    core = np.isin(DOM, [side + "Hand", side + "LowerArm"]) & (np.linalg.norm(bco - head(side + "ThumbProximal"), axis=1) > .038)
    COVER += list(np.nonzero(core & (sa > S0 + .015) & (sa < SE - .032))[0]); log("gauntlet", side, "radius", round(Rr.min(), 3), round(Rr.max(), 3))
o, V, UV, AT_ = assemble("Gauntlets_Ren", pieces, {"Left": (.01, .01), "Right": (.33, .01)}, .66); o_V["Gauntlets_Ren"] = V
keep = [a + b for a, _ in LR for b in ("LowerArm", "Hand")]
to = {a + f + k: a + "Hand" for a, _ in LR for f in ("Thumb", "Index", "Middle", "Ring", "Little") for k in ("Proximal", "Intermediate", "Distal")} | {a + "UpperArm": a + "LowerArm" for a, _ in LR}
skin_weights(o, V, keep, to, np.abs(bco[:, 0]) > .25)
g = body.vertex_groups.get("Under_Gauntlets_Ren") or body.vertex_groups.new(name="Under_Gauntlets_Ren"); g.remove(range(len(bco))); g.add([int(i) for i in COVER], 1, 'REPLACE'); log("body points under the gauntlets", len(COVER))
im, on, twice = raster(UV, AT_, BK); log("gauntlet texels drawn twice", twice, "of", int(on.sum()))
INS, FR, SA, SIDE, UB = np.moveaxis(im, 2, 0); outer = on & (INS < .5); sa, ub = SA * 1000, UB * 1000
def box(x, y, x0, x1, y0, y1, r):
    dx = np.maximum(np.maximum(x0 + r - x, x - x1 + r), 0); dy = np.maximum(np.maximum(y0 + r - y, y - y1 + r), 0); return ramp(r - np.hypot(dx, dy), -.6, .6)
knuck = outer * box(ub, sa, -32, 32, 62, 91, 6); palm = outer * box(np.where(FR > .5, FR - 1, FR) * 230, sa, -26, 26, 30, 84, 10)
bands = outer * (sa < -10) * np.clip(sum(ramp(np.abs(sa - c), 6.5, 5.5) for c in (-150, -118, -86, -54)), 0, 1)
glines = outer * (sa < -10) * np.clip(sum(groove(np.abs(sa - c) - 7.5, .8) for c in (-150, -118, -86, -54)), 0, 1)
st = outer * dash(ub, 6) * (groove(sa - (S0 * 1000 + 4), .8) + groove(sa - (SE * 1000 - 4), .8))
dc = np.hypot(ub, sa - 32); ring = outer * groove(dc - 10.5, 1.0); u_, v_ = ub / 6.5, -(sa - 31) / 8
fl = outer * ramp(np.abs(u_ + .18 * (v_ + .2) ** 2) - .62 * np.sqrt(np.clip((v_ + .66) * (1 - v_), 0, None)), .05, -.05) * (np.abs(v_) < 1)
kedge = outer * knuck * (1 - knuck) * 4
height = .05 * thread + .9 * blur(blur(knuck + .6 * palm, 3, 0), 3, 1) - .5 * st + .35 * bands + .6 * (ring + fl) - .6 * kedge
col = blk * (1 + .05 * thread + .05 * soft)[..., None]; col = over(col, knuck, red); col = over(col, palm, red * .9); col = over(col, bands, red2 * 1.2); col = over(col, glines + ring + fl, gold)
col = over(col, .7 * st, (.30, .28, .30)); col *= (1 - .3 * kedge)[..., None]
ao = np.where(outer, 1 - .2 * kedge, .45); sm = .30 + .03 * soft - .02 * thread + .05 * (knuck + palm) + .15 * (ring + fl + glines)
paint_out(o, "Gauntlets_Ren", col, height, on, ao, sm, blk)

# ================================================================ shin wraps: dark red cloth from under the trouser cuff to the ankle, two black straps, bare feet
S0, SE, ROWS = -.255, -.020, 26; SS = np.linspace(S0, SE, ROWS); pieces, COVER = [], []
for side, sg in LR:
    ankle, knee = head(side + "Foot"), head(side + "LowerLeg"); sh = unit(ankle - knee)
    Cc = np.array([ankle + sh * x + np.array((0, .004, 0)) for x in SS]); TT = unit(np.gradient(Cc, axis=0)); up = np.array((-sg, 0, 0)); Xo = unit(up - TT * (TT @ up)[:, None]); Yo = np.cross(TT, Xo)
    keepv = np.isin(DOM, [side + "LowerLeg"]) & (np.linalg.norm(bco - ankle, axis=1) < .32)
    P, F, U, AT, Rr = tube(Cc, Xo, Yo, part_tree(keepv), SS, 32, .0032, reach=.08, tag=0 if side == "Left" else 1); pieces.append((side, P, F, U, AT))
    rel = bco - ankle; sa = rel @ sh; core = np.isin(DOM, [side + "LowerLeg", side + "Foot"]) & (np.linalg.norm(rel, axis=1) < .32)
    COVER += list(np.nonzero(core & (sa > S0 + .02) & (sa < SE - .022))[0]); log("shin wrap", side, "radius", round(Rr.min(), 3), round(Rr.max(), 3))
o, V, UV, AT_ = assemble("Wraps_Ren", pieces, {"Left": (.01, .01), "Right": (.01, .33)}, .64); o_V["Wraps_Ren"] = V
keep = [a + b for a, _ in LR for b in ("LowerLeg", "Foot")]; to = {a + "Toes": a + "Foot" for a, _ in LR} | {a + "UpperLeg": a + "LowerLeg" for a, _ in LR}
skin_weights(o, V, keep, to, bco[:, 2] < .6)
g = body.vertex_groups.get("Under_Wraps_Ren") or body.vertex_groups.new(name="Under_Wraps_Ren"); g.remove(range(len(bco))); g.add([int(i) for i in COVER], 1, 'REPLACE'); log("body points under the shin wraps", len(COVER))
im, on, twice = raster(UV, AT_, BK); log("shin wrap texels drawn twice", twice, "of", int(on.sum()))
INS, ARC, ALONG, _, _ = np.moveaxis(im, 2, 0); outer = on & (INS < .5); s_ = -ALONG * 1000       # millimetres above the ankle
pitch = 26.0; ph = ((s_ + pitch * ARC) % pitch) / pitch; lap = ramp(ph, 0, .10) * (1 - .55 * ph); edge = groove(ph * pitch, 1.1) + groove((1 - ph) * pitch, .6)
strap = outer * np.clip(sum(ramp(np.abs(s_ - c), 9, 8) for c in (60, 205)), 0, 1); sline = outer * np.clip(sum(groove(np.abs(s_ - c) - 9.5, .8) for c in (60, 205)), 0, 1)
weave = norm(blur(blur(raw[0], 3, 1), 3, 0))
height = .03 * weave + 1.6 * lap * (1 - strap) - .5 * edge * (1 - strap) + 1.4 * strap
col = red2 * (1 + .04 * weave + .05 * soft)[..., None] * (1 - .30 * edge - .15 * (1 - lap))[..., None]; col = over(col, strap, blk * (1 + .05 * thread)[..., None]); col = over(col, .8 * sline, gold)
ao = np.where(outer, 1 - .25 * edge * (1 - strap), .45); sm = .14 + .02 * soft + .15 * strap
paint_out(o, "Wraps_Ren", col, height, on, ao, sm, red2)

# ================================================================ arm band: black and gold, right upper arm only
ua, la = head("RightUpperArm"), head("RightLowerArm"); ax = unit(la - ua); SS = np.linspace(.56, .69, 8) * np.linalg.norm(la - ua)
Cc = np.array([ua + ax * x for x in SS]); TT = np.repeat(ax[None], len(SS), 0); ref = np.array((0, 1, 0)); Xo = np.repeat(unit(ref - ax * (ax @ ref))[None], len(SS), 0); Yo = np.cross(TT, Xo)
keepv = np.isin(DOM, ["RightUpperArm"]); P, F, U, AT, Rr = tube(Cc, Xo, Yo, part_tree(keepv), SS, 40, .0034, reach=.1, smooth=2)
o, V, UV, AT_ = assemble("ArmBand_Ren", [("band", P, F, U, AT)], {"band": (.01, .01)}, .48); o_V["ArmBand_Ren"] = V; log("arm band radius", round(Rr.min(), 3), round(Rr.max(), 3))
skin_weights(o, V, ["RightUpperArm", "RightLowerArm", "RightShoulder", "UpperChest"], {}, keepv | np.isin(DOM, ["RightLowerArm", "RightShoulder"]))
rel = bco - ua; sa = rel @ ax; cov = np.nonzero(keepv & (sa > SS[0] + .018) & (sa < SS[-1] - .014) & (np.linalg.norm(rel - np.outer(sa, ax), axis=1) < Rr.min() + .02))[0]
g = body.vertex_groups.get("Under_ArmBand_Ren") or body.vertex_groups.new(name="Under_ArmBand_Ren"); g.remove(range(len(bco))); g.add([int(i) for i in cov], 1, 'REPLACE'); log("body points under the arm band", len(cov))
im, on, twice = raster(UV, AT_, BK); INS, ARC, ALONG, _, _ = np.moveaxis(im, 2, 0); outer = on & (INS < .5); s_ = (ALONG - SS[0]) * 1000; wdt = (SS[-1] - SS[0]) * 1000
gl = outer * (groove(s_ - 5, 1.1) + groove(s_ - (wdt - 5), 1.1)); st = outer * dash(ARC * 300, 5) * groove(s_ - wdt / 2, .7)
height = .05 * thread + .8 * gl + .3 * st; col = blk * (1 + .05 * thread + .05 * soft)[..., None]; col = over(col, gl, gold); col = over(col, .5 * st, (.3, .28, .3))
paint_out(o, "ArmBand_Ren", col, height, on, np.where(outer, 1, .45), .3 + .02 * soft + .2 * gl, blk)

# ================================================================ hair cord: red and gold ring round the ponytail tie, two short cords hanging from it
TIE = np.array((0, .098, 1.672)); pieces = []; NR, NM = 40, 10; RT, rt = .0178, .0050
P = np.array([[TIE + np.array((math.cos(a) * (RT + rt * math.cos(b)), .004 + rt * math.sin(b), math.sin(a) * (RT + rt * math.cos(b)))) for b in np.arange(NM) / NM * 2 * math.pi] for a in np.arange(NR) / NR * 2 * math.pi])
F, U, AT = [], [], []
for i in range(NR):
    for j in range(NM):
        F.append([i * NM + j, ((i + 1) % NR) * NM + j, ((i + 1) % NR) * NM + (j + 1) % NM, i * NM + (j + 1) % NM]); cs = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
        U.append([(a * .006, b * .003) for a, b in cs]); AT.append([(0, a / NR, b / NM, 0) for a, b in cs])
pieces.append(("ring", P.reshape(-1, 3), F, U, AT))
hair = bpy.data.objects.get("Hair_Ren"); HT = tree(*[x for x in (hair, body) if x is not None]); CORD = {}
for nm_, sgn in (("A", 1), ("B", -1)):
    pts = np.array([TIE + np.array((sgn * .008, .022, -.006)), TIE + np.array((sgn * .013, .050, -.05)), TIE + np.array((sgn * .015, .062, -.11)), TIE + np.array((sgn * .013, .058, -.17))])
    t = np.linspace(0, 1, 15); d_ = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(pts, axis=0), axis=1)))); path = np.stack([np.interp(t * d_[-1], d_, pts[:, k]) for k in range(3)], 1)
    for _ in range(3):                                        # lie on the ponytail, just outside it
        for k in range(1, len(path)):
            q, n_, _, dist = HT.find_nearest(Vector(path[k]))
            if q is not None: path[k] = np.array(q) + np.array(n_) * .0045 * (1 if (Vector(path[k]) - q).dot(n_) >= 0 or dist < .02 else 1)
        path[1:-1] = (path[:-2] + 2 * path[1:-1] + path[2:]) / 4
    T = unit(np.gradient(path, axis=0)); X0 = unit(np.cross(T, np.array((1, 0, 0)))); Y0 = np.cross(T, X0); NC = 8; CP = []
    for k in range(len(path)):
        CP += [path[k] + (X0[k] * math.cos(b) + Y0[k] * math.sin(b)) * .0028 for b in np.arange(NC) / NC * 2 * math.pi]
    L = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1)))); F, U, AT = [], [], []
    for k in range(len(path) - 1):
        for j in range(NC):
            F.append([k * NC + j, (k + 1) * NC + j, (k + 1) * NC + (j + 1) % NC, k * NC + (j + 1) % NC]); cs = [(k, j), (k + 1, j), (k + 1, j + 1), (k, j + 1)]
            U.append([(L[a], b * .0022) for a, b in cs]); AT.append([(1, L[a], b / NC, L[-1] - L[a]) for a, b in cs])
    for k in (0, len(path) - 1):                              # end caps as fans of quads round a centre point
        c0 = len(CP); CP.append(path[k])
        for j in range(0, NC, 2):
            F.append([c0, k * NC + j, k * NC + (j + 1) % NC, k * NC + (j + 2) % NC]); U.append([(L[k], 0)] * 4); AT.append([(1, L[k], 0, L[-1] - L[k])] * 4)
    pieces.append(("cord" + nm_, np.array(CP), F, U, AT)); CORD[nm_] = (path, L)
o, V, UV, AT_ = assemble("HairCord_Ren", pieces, {"ring": (.01, .01), "cordA": (.01, .06), "cordB": (.01, .10)}, .30); o_V["HairCord_Ren"] = V
keep = ["Head"]
for nm_ in ("A", "B"):
    keep += add_chain(f"Phys_Cord{nm_}", *CORD[nm_], "Head", start=.08)
W = np.zeros((len(V), len(keep))); W[:, 0] = 1; k0 = 0
for pn, p, f, u, a in pieces:
    if pn.startswith("cord"):
        nm_ = pn[-1]; path, L = CORD[nm_]; tt = np.r_[np.repeat(L / L[-1], 8), 0, 1]; sp = (tt - .08) / .92 * 4; cols = [0] + [keep.index(f"Phys_Cord{nm_}{c + 1}") for c in range(4)]
        for i, x in enumerate(sp):
            w = np.array([max(0, 1 - abs(x + .5))] + [max(0, 1 - abs(x - (c + .5))) for c in range(4)]); w = w if w.sum() > 0 else np.r_[0, 0, 0, 0, 1]; W[k0 + i] = 0; W[k0 + i, cols] = w / w.sum()
    k0 += len(p)
set_weights(o, W, keep, rig); uv2(o, V, np.isin(DOM, ["Head", "Neck"]))
im, on, twice = raster(UV, AT_, BK); PART, A1, A2, A3 = np.moveaxis(im, 2, 0); PART = np.round(PART).astype(int); PART[~on] = -1
spiral = np.where(PART == 0, ((A1 * 14 + A2) % 1), ((A1 * 1000 / 9 + A2) % 1)); gw = ramp(np.abs(spiral - .5), .18, .14) * on
height = .05 * thread + .5 * gw; col = red * (1 + .05 * thread)[..., None]; col = over(col, gw, gold); col = over(col, (PART > 0) * groove(A3 * 1000 - 6, 4), gold)
paint_out(o, "HairCord_Ren", col, height, on, np.ones((BK, BK)), .25 + .25 * gw, red)

bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Accessories_Ren.blend")); log("DONE", round(time.time() - T0), "s")
