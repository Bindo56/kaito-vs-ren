r"""Step 12: Kaito's fingerless gloves as one separate mesh on the shared skeleton.

Run: run.ps1 build_gloves.py -Blend out\Belt.blend <out_dir>        writes Gloves.blend and textures\T_Gloves_Kaito_*.png
Each glove is a quad tube from the forearm to the knuckles, fitted by rays from the hand's centre line to the skin (the thumb
and fingers are left out of the fit, so the thumb comes out through its hole and the fingers stay bare). Outside and inside
surfaces are joined at both openings, so the cut edges have thickness. Body vertex group Under_Gloves marks the skin to hide.
"""
import sys, os, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth import *
from mathutils.kdtree import KDTree

A = sys.argv[sys.argv.index("--") + 1:]; OUT = A[0]
log = logger(os.path.join(OUT, "gloves_log.txt")); T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]
old = bpy.data.objects.get("Gloves_Kaito")
if old: bpy.data.objects.remove(old)
bme = body.data; bco = coords(bme); names = [g.name for g in body.vertex_groups]
DOM = np.full(len(bco), "", object); best = np.zeros(len(bco))
for v in bme.vertices:
    for g in v.groups:
        if g.weight > best[v.index]:
            best[v.index] = g.weight; DOM[v.index] = names[g.group]
def head(n): return np.array(rig.matrix_world @ rig.data.bones[n].head_local)
def tail(n): return np.array(rig.matrix_world @ rig.data.bones[n].tail_local)
def unit(a): return a / np.linalg.norm(a, axis=-1, keepdims=True)

S0, SE, M, ROWS = -.075, .091, 32, 22                         # cuff start above the wrist, end at the knuckles, points round, rows along
SS = S0 + (SE - S0) * (np.linspace(0, 1, ROWS) ** 1.0)
PIECES, COVER = [], []
for side, sg in (("Left", 1), ("Right", -1)):
    wrist, elbow = head(side + "Hand"), head(side + "LowerArm"); kn = np.mean([head(side + f + "Proximal") for f in ("Index", "Middle", "Ring", "Little")], 0)
    fa, hd = unit(wrist - elbow), unit(kn - wrist); spread = unit(head(side + "IndexProximal") - head(side + "LittleProximal"))
    def centre(x):
        d = unit(fa + (hd - fa) * float(ramp(x, -.03, .03))); return wrist + d * x
    C = np.array([centre(x) for x in SS]); TT = unit(np.gradient(C, axis=0))
    Wd = unit(spread - TT * (TT @ spread)[:, None]); Nb = np.cross(TT, Wd)
    if Nb[ROWS // 2] @ np.array((sg, 0, 0)) < 0:              # Nb must point out of the back of the hand
        Nb = -Nb
    # skin to fit to: forearm and hand only, nothing that bends with a finger or the thumb
    keepv = np.isin(DOM, [side + "Hand", side + "LowerArm"] + [side + f + "Proximal" for f in ("Index", "Middle", "Ring", "Little")]) & (np.linalg.norm(bco - wrist, axis=1) < .16)
    fv = [p.vertices[:] for p in bme.polygons if all(keepv[i] for i in p.vertices)]; bvh = BVHTree.FromPolygons(bco.tolist(), fv)
    phi = np.arange(M) / M * 2 * math.pi; R = np.full((ROWS, M), np.nan)
    for j in range(ROWS):
        for i, f in enumerate(phi):
            d = -Nb[j] * math.cos(f) + Wd[j] * math.sin(f); h = bvh.ray_cast(Vector(C[j]), Vector(d), .09)
            if h[0] is not None: R[j, i] = h[3]
        ok = ~np.isnan(R[j])
        log(side, 'row', j, round(SS[j], 3), 'hits', int(ok.sum()))
        if ok.sum() < 3:
            R[j] = R[j - 1]; continue
        R[j] = np.interp(phi, np.r_[phi[ok] - 2 * math.pi, phi[ok], phi[ok] + 2 * math.pi], np.tile(R[j, ok], 3))
        for _ in range(40):                                   # cloth bridges the dips
            R[j] = np.maximum(R[j], (np.roll(R[j], 1) + np.roll(R[j], -1)) / 2)
    for _ in range(3):
        R[1:-1] = .5 * R[1:-1] + .25 * (R[:-2] + R[2:])
    fr = phi / (2 * math.pi)                                  # 0 = palm, .5 = back of the hand
    pad = np.exp(-((fr - .5) / .13) ** 6)[None, :] * ramp(SS, .052, .062)[:, None] * ramp(SS, .093, .084)[:, None]
    ROUT = R + .0026 + .0026 * pad + .0012 * ramp(-SS, .028, .034)[:, None]; RIN = R + .0006
    P = np.zeros((M, 2 * ROWS, 3))
    for i, f in enumerate(phi):
        for j in range(ROWS):
            d = -Nb[j] * math.cos(f) + Wd[j] * math.sin(f); P[i, j] = C[j] + d * ROUT[j, i]; P[i, 2 * ROWS - 1 - j] = C[j] + d * RIN[j, i]
    K = 2 * ROWS; F, U, AT = [], [], []
    prof = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(np.r_[P.mean(0), P.mean(0)[:1]], axis=0), axis=1))))      # K + 1 along the loop
    outer_len = prof[ROWS - 1]; vv = np.where(np.arange(K + 1) <= ROWS, prof, prof[ROWS] + (prof - prof[ROWS]) * .35)      # the inside gets less room
    arc = np.zeros((K, M + 1))
    for j in range(K):
        ring = np.r_[P[:, j], P[:1, j]]; arc[j, 1:] = np.cumsum(np.linalg.norm(np.diff(ring, axis=0), axis=1))
    for i in range(M):
        for j in range(K):
            F.append([i * K + j, ((i + 1) % M) * K + j, ((i + 1) % M) * K + (j + 1) % K, i * K + (j + 1) % K])
            cs = [(i, j), (i + 1, j), (i + 1, (j + 1)), (i, (j + 1))]
            U.append([(arc[b % K, a], vv[b]) for a, b in cs])
            AT.append([(0 if (b < ROWS and j < ROWS - 1) else 1, a / M, SS[min(b, K - b - 1) if b < K else 0], 0 if side == "Left" else 1, arc[b % K, a] - arc[b % K, M // 2]) for a, b in cs])
    PIECES.append((side, P.reshape(-1, 3), F, U, AT))
    # skin under the glove, away from both openings
    rel = bco - wrist; sa = np.where(rel @ hd > 0, rel @ hd, rel @ fa)
    core = np.isin(DOM, [side + 'Hand', side + 'LowerArm']) & (np.linalg.norm(bco - head(side + 'ThumbProximal'), axis=1) > .038)      # well inside: whole faces go, so keep off the thumb and knuckles
    COVER += list(np.nonzero(core & (sa > S0 + .012) & (sa < SE - .032))[0]); log(side, "radius", round(np.nanmin(R), 3), round(np.nanmax(R), 3), "outer length", round(outer_len, 3))

def flipped(p, f):
    me = bpy.data.meshes.new("t"); me.from_pydata(p.tolist(), [], f); bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    before = [x.normal.copy() for x in bm.faces]; bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:]); bm.faces.ensure_lookup_table()
    n = sum(1 for x, b in zip(bm.faces, before) if x.normal.dot(b) < 0); bm.free(); bpy.data.meshes.remove(me); return n
ALLP, ALLF, ALLU, ALLA = [], [], [], []
place = {"Left": (.01, .01), "Right": (.31, .01)}
for name, p, f, u, a in PIECES:
    nf = flipped(p, f); log(name, "faces", len(f), "turned the wrong way", nf)
    if nf > len(f) / 2:
        f = [x[::-1] for x in f]; u = [[(-c[0], c[1]) for c in x[::-1]] for x in u]; a = [x[::-1] for x in a]
        umin = min(c[0] for x in u for c in x); u = [[(c[0] - umin, c[1]) for c in x] for x in u]
    k = sum(len(x) for x in ALLP); ALLP.append(p); ALLF += [[v + k for v in x] for x in f]; ox, oy = place[name]
    ALLU += [[(c[0] + ox, c[1] + oy) for c in x] for x in u]; ALLA += a
V = np.concatenate(ALLP); SQ = .62; UV = np.array(ALLU) / SQ; AT = np.array(ALLA, np.float32)
log("uv range", UV.min((0, 1)).round(3), UV.max((0, 1)).round(3)); assert UV.min() > 0 and UV.max() < 1
me = bpy.data.meshes.new("Gloves_Kaito"); me.from_pydata(V.tolist(), [], ALLF); me.update(); me.polygons.foreach_set("use_smooth", [True] * len(ALLF))
o = bpy.data.objects.new("Gloves_Kaito", me); s.collection.objects.link(o); me.uv_layers.new(name="UV1_Skin").data.foreach_set("uv", UV.reshape(-1, 2).astype(np.float32).ravel())

# ================================================================ weights and UV2 from the skin underneath
LR = ("Left", "Right"); keep = [a + b for a in LR for b in ("LowerArm", "Hand")]
to = {a + f + k: a + "Hand" for a in LR for f in ("Thumb", "Index", "Middle", "Ring", "Little") for k in ("Proximal", "Intermediate", "Distal")} | {a + "UpperArm": a + "LowerArm" for a in LR}
W = body_weights(body, keep, to); ok = (W.sum(1) > .5) & (np.abs(bco[:, 0]) > .25)
vi = np.empty(len(bme.loops), int); bme.loops.foreach_get("vertex_index", vi); b2 = np.empty(len(bme.loops) * 2); bme.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2); BU = np.zeros(len(bco)); BU[vi] = b2.reshape(-1, 2)[:, 0]
kt = KDTree(int(ok.sum()))
for i in np.nonzero(ok)[0]:
    kt.insert(bco[i], int(i))
kt.balance(); GW, CU = np.zeros((len(V), len(keep))), np.zeros(len(V))
for i, p in enumerate(V):
    near = kt.find_n(Vector(p), 8); w = np.array([1 / (d + .003) for _, _, d in near]); j = [n for _, n, _ in near]; GW[i] = (W[j] * w[:, None]).sum(0) / w.sum(); CU[i] = (BU[j] * w).sum() / w.sum()
set_weights(o, GW / GW.sum(1, keepdims=True), keep, rig)
lv = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", lv)
l2 = me.uv_layers.new(name="UV2_Gradient", do_init=False); l2.data.foreach_set("uv", np.stack([np.clip(CU, 0, 1)[lv], np.clip(V[:, 2] / 1.82, 0, 1)[lv]], 1).ravel())
me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True
g = body.vertex_groups.get("Under_Gloves") or body.vertex_groups.new(name="Under_Gloves"); g.remove(range(len(bco))); g.add([int(i) for i in COVER], 1, 'REPLACE'); log("body points covered", len(COVER))

# ================================================================ paint: navy, sea-blue knuckle and palm pads, wave crest on the back, ivory wrist wrap
SIZE, BK = 1024, 2048
im, on, twice = raster(UV, AT, BK); log("uv texels drawn twice", twice, "of", int(on.sum()))
INS, FR, SA, SIDE, UB = np.moveaxis(im, 2, 0); outer = on & (INS < .5); sa, ub = SA * 1000, UB * 1000
rng = np.random.default_rng(9); raw = rng.standard_normal((2, BK, BK)).astype(np.float32)
thread = norm(blur(blur(raw[0], 7, 1), 2, 0)) + norm(blur(blur(raw[1], 7, 0), 2, 1)); soft = norm(blur(blur(rng.standard_normal((BK, BK)).astype(np.float32), 80, 0), 80, 1))
def box(x, y, x0, x1, y0, y1, r):                             # soft rounded rectangle
    dx = np.maximum(np.maximum(x0 + r - x, x - x1 + r), 0); dy = np.maximum(np.maximum(y0 + r - y, y - y1 + r), 0); return ramp(r - np.hypot(dx, dy), -.6, .6)
knuck = outer * box(ub, sa, -30, 30, 55, 92, 7); palm = outer * box(np.where(FR > .5, FR - 1, FR) * 230, sa, -26, 26, 28, 84, 10)
wrap = outer * (sa < -30) * np.clip(sum(groove(sa + .16 * ub - c, 3.2) for c in (-68, -57, -46)), 0, 1)
st = outer * dash(ub, 6) * (groove(sa - (S0 * 1000 + 4), .8) + groove(sa - (SE * 1000 - 4), .8))
kedge = outer * groove(box(ub, sa, -30, 30, 55, 92, 7) - .5, .25) * 0 + outer * (knuck * (1 - knuck)) * 4
CON = os.path.join(HERE, "..", "..", "Concept", "Outfits"); cr = read_image(os.path.join(CON, "Pattern_Crest_Wave.png")); ch = cr.shape[0]
cu, cv = ub / 26 + .5, (sa - 33) / 26 + .5; cm = outer & (cu > 0) & (cu < 1) & (cv > 0) & (cv < 1); crest = sample(cr, (1 - cu if False else cu) * ch - .5, cv * ch - .5, False); ca = crest[..., 3] * cm
height = .05 * thread + .9 * blur(blur(knuck + .6 * palm, 3, 0), 3, 1) - .5 * st + .5 * wrap + .4 * ca - .6 * kedge
gy, gx = np.gradient(height.astype(np.float32)); gx[~on] = gy[~on] = 0; nm = np.zeros((BK, BK, 3), np.float32); nm[..., 2] = 1
nm[..., 0] -= gx * 1.4; nm[..., 1] -= gy * 1.4; nm /= np.linalg.norm(nm, axis=2, keepdims=True)
navy, sea, ivory, cord = (np.array(c, np.float32) for c in ((.122, .176, .361), (.247, .435, .682), (.885, .858, .800), (.50, .70, .86)))
col = navy * (1 + .05 * thread + .04 * soft)[..., None]
def shift(mk, c):
    global col
    mk = np.clip(mk, 0, 1)[..., None]; col = col * (1 - mk) + np.array(c, np.float32) * mk
shift(knuck, sea); shift(palm, sea * 1.05); shift(wrap, ivory * (1 + .02 * thread)[..., None]); shift(.8 * st, cord); col *= (1 - .3 * kedge)[..., None]
shift(ca, cord)
ao = np.where(outer, 1 - .2 * kedge, .45); sm = .2 + .02 * soft - .02 * thread + .08 * (knuck + palm)
mask = np.stack([np.zeros_like(sm), np.clip(ao, 0, 1), np.zeros_like(sm), np.clip(sm, .05, .5)], 2); col[~on] = navy
finish_material(o, "Gloves_Kaito", col, nm, mask, BK, SIZE)

w = np.zeros((len(V), len(o.vertex_groups)))
for v in me.vertices:
    for gg in v.groups:
        w[v.index, gg.group] = gg.weight
log("points", len(V), "quads", len(me.polygons), "triangles", 2 * len(me.polygons), "all quads", all(len(p.vertices) == 4 for p in me.polygons))
log("bones per point max", int((w > 0).sum(1).max()), "weight sums", round(w.sum(1).min(), 4), round(w.sum(1).max(), 4))
bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Gloves.blend")); log("DONE", round(time.time() - T0), "s")
