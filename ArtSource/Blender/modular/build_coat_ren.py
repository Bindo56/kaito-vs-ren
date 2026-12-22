r"""Step 17b: Ren's sleeveless coat as a separate mesh on the shared skeleton.

Run: run.ps1 build_coat_ren.py -Blend out\Trousers_Ren.blend <out_dir> 2 [reuse]     writes Coat_Ren.blend and textures\T_Coat_Ren_*.png
Four panels (front left and right, back left and right) sewn into one quad grid from the shoulders to the knees. Above the
sash they are one closed body with armholes; below it they split at the centre front, centre back and both sides into four
tails, each on a chain of four bones under Hips (Phys_CoatFL1..4, FR, BL, BR) for spring physics in Unity. A stand collar
runs round the neck. A finer copy of the grid is draped over the body and trousers; the game mesh takes every n-th point and
the folds go into the normal map. The tails and armholes get an inside layer so they show from both sides.
Paint: crimson with black binding and gold piping, a black placket from the collar to the right side with three gold toggles,
a small flame crest on the left chest, a large flame emblem on the back, black and gold flames along the hem.
"""
import sys, os, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth import *
from mathutils.kdtree import KDTree

A = sys.argv[sys.argv.index("--") + 1:]; OUT, F = A[0], int(A[1]); REUSE = "reuse" in A
OPT = dict(x.split("=") for x in A if "=" in x)
log = logger(os.path.join(OUT, "coat_ren_log.txt")); T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]; trousers = bpy.data.objects["Trousers_Ren"]
if bpy.data.objects.get("Coat_Ren"): bpy.data.objects.remove(bpy.data.objects["Coat_Ren"])
SKIN = tree(body)
def outer(o, top):
    x = o.copy(); x.data = o.data.copy(); x.modifiers.clear(); s.collection.objects.link(x)
    bm = bmesh.new(); bm.from_mesh(x.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > top], context='FACES')
    bm.to_mesh(x.data); bm.free(); return x
shell = outer(trousers, .945); WORN = tree(body, shell)
def unit(a): return a / np.linalg.norm(a, axis=-1, keepdims=True)

# ================================================================ the cut: rows from the shoulder seam (0) past the armpit (B) to the hem (B + D)
B, D, FC, NC = 16, 36, 14, 4                                  # rows above / below the armpit, shoulder columns, neck columns
HB, T = FC + NC, B + D
ZA, HEM, SPLITZ = 1.19, .47, .90
RS = B + int(round((ZA - SPLITZ) / (ZA - HEM) * D))           # last row where the four panels are still sewn together
NECK, TIP, NAPE = np.array((.080, .036, 1.518)), np.array((.178, .036, 1.452)), np.array((0, .100, 1.500))
q = SKIN.ray_cast(Vector((0, -1, 1.455)), Vector((0, 1, 0)))[0]; FN = np.array((0, q.y - .012, 1.455))
def section(z):
    """half width, front and back depth of the coat at height z: fitted above the sash, flaring out below it over the trousers"""
    zz = [.45, .60, .70, .79, .86, .93, .965, 1.0, 1.06, 1.12, 1.19]
    return (np.interp(z, zz, [.320, .300, .280, .250, .215, .186, .178, .174, .174, .178, .184]),
            np.interp(z, zz, [-.232, -.222, -.210, -.195, -.176, -.160, -.157, -.160, -.169, -.171, -.164]),
            np.interp(z, zz, [.242, .232, .222, .207, .188, .168, .150, .138, .132, .136, .149]))
def ring(z, front):
    w, yf, yb = section(z); th = np.linspace(0, math.pi, 241); c, sn = np.cos(th), np.sin(th); y0 = .012
    return np.stack([w * np.sign(c) * np.abs(c) ** .85, y0 + (yf - y0 if front else yb - y0) * np.abs(sn) ** .85, np.full_like(th, z)], 1)
def along(line, t, stop_x):
    d = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1)))); end = np.interp(-stop_x, -line[:, 0], d)
    return np.stack([np.interp(t * end, d, line[:, k]) for k in range(3)], -1)
def armhole(j, back):
    """j = 0 at the armpit to 1 at the shoulder tip; cut a little deeper than a sleeved jacket"""
    f = math.pi * j; return np.array((.180 + (TIP[0] - .010 - .180) * j, .024 + .012 * j + (.108 if back else -.104) * math.sin(f), ZA - .012 + (TIP[2] - ZA + .012) * (1 - math.cos(f)) / 2))
def surface(x, z, back):
    q = SKIN.ray_cast(Vector((x, 1 if back else -1, z)), Vector((0, -1 if back else 1, 0)))[0]
    return None if q is None else q.y + (.014 if back else -.014)
def half(r, c, back):
    """left half of the front or back: c = 0 at the side seam or armhole, HB at the centre"""
    t = c / HB; E = NAPE if back else FN
    if r >= B:
        return along(ring(ZA + (HEM - ZA) * (r - B) / D, not back), t, 0)
    if r == 0:
        if c <= FC:
            return TIP + (NECK - TIP) * c / FC
        u = (c - FC) / NC; return np.array((NECK[0] * math.cos(u * math.pi / 2), NECK[1] + (E[1] - NECK[1]) * math.sin(u * math.pi / 2), NECK[2] + (E[2] - NECK[2]) * u))
    j = 1 - r / B; h = armhole(j, back); cz = ZA + (E[2] - ZA) * j; x, z = h[0] * (1 - t), h[2] + (cz - h[2]) * t
    y = surface(x, z, back); yh = surface(h[0], h[2], back); y = (.06 if back else -.10) if y is None else y; yh = h[1] if yh is None else yh
    return np.array((x, y + (h[1] - yh) * (1 - t) ** 2, z))

PANELS = ((0, False, 1), (1, False, -1), (2, True, 1), (3, True, -1))   # id, back, side (+1 = the character's left, +X)
def grid(F):
    """points and quads F times finer than the game mesh; ids of every panel. Sewn: shoulders, centre seams and side seams down to RS."""
    pts, faces, info = [], [], []
    b, t, hb, fc, rs = B * F, T * F, HB * F, FC * F, RS * F
    def new(p, panel, r, c):
        pts.append(np.array(p, float)); info.append((panel, r, c)); return len(pts) - 1
    ids = {}
    for p, back, sg in PANELS:
        g = np.zeros((t + 1, hb + 1), int); m = np.array((sg, 1, 1))
        for r in range(t + 1):
            for c in range(hb + 1):
                if back and r == 0 and c <= fc:
                    g[r, c] = ids[p - 2][0, c]; continue                     # shoulder seam
                if back and c == 0 and b <= r <= rs:
                    g[r, c] = ids[p - 2][r, 0]; continue                     # side seam
                if sg < 0 and c == hb and r <= rs:
                    g[r, c] = ids[p - 1][r, hb]; continue                    # centre seam
                q = half(r / F, c / F, back) * m
                if c == hb and r <= rs: q[0] = 0
                if r > rs:                                                   # open seams: the two edges sit a little apart
                    k = ramp(r - rs, 0, 2 * F)
                    if c == hb: q[0] += sg * .004 * k
                    if c == 0: q[1] += (.004 if back else -.004) * k
                g[r, c] = new(q, p, r, c)
        ids[p] = g
    pan = []
    for p, _, _ in PANELS:
        g = ids[p]
        for r in range(g.shape[0] - 1):
            for c in range(g.shape[1] - 1):
                faces.append([int(x) for x in (g[r, c], g[r + 1, c], g[r + 1, c + 1], g[r, c + 1])]); pan.append((p, r, c))
    return ids, np.array(pts), faces, np.array(info), np.array(pan)

def orient(P, faces, pan):
    """turn every panel's faces away from the body"""
    faces = [list(f) for f in faces]; o = mesh("t", P, faces); fn = np.empty(len(faces) * 3); o.data.polygons.foreach_get("normal", fn); fn = fn.reshape(-1, 3); bpy.data.objects.remove(o)
    cen = P[np.array(faces)].mean(1); d = cen - np.array((0, .012, 0)); d[:, 2] = 0; out = np.einsum('ij,ij->i', fn, d) > 0; flip = {}
    for p, _, _ in PANELS:
        k = pan[:, 0] == p; flip[p] = out[k].mean() < .5
        for i in np.nonzero(k)[0]:
            if flip[p]: faces[i] = faces[i][::-1]
    return faces, flip

ids, P, faces, info, pan = grid(F); log("fine grid", len(P), "points,", len(faces), "quads, sewn down to row", RS, round(time.time() - T0, 1), "s")
faces, FLIP = orient(P, faces, pan); log("panels flipped", FLIP)
nb = neighbours(faces, len(P)); pid, row, colm = info[:, 0], info[:, 1] / F, info[:, 2] / F
fixed = np.zeros(len(P), bool)
for p, _, _ in PANELS:
    fixed[ids[p][0]] = True; fixed[ids[p][:B * F + 1, 0]] = True
P = relax(P, nb, 6 * F, np.where(fixed, 0, .5)); P, n = clear(P, WORN, .010); P = relax(P, nb, 3, np.where(fixed, 0, .4)); P, n2 = clear(P, WORN, .009)
log("points moved clear of the body and trousers", n, n2)

# ================================================================ drape
cache = os.path.join(OUT, f"coat_ren_drape_{F}.npy")
if REUSE and os.path.exists(cache):
    Q = np.load(cache)
else:
    x = body.copy(); x.data = body.data.copy(); x.modifiers.clear(); s.collection.objects.link(x)
    bm = bmesh.new(); bm.from_mesh(x.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > 1.62 or v.co.z < .35 or abs(v.co.x) > .45], context='VERTS'); bm.to_mesh(x.data); bm.free()
    x.modifiers.new("D", 'DECIMATE').ratio = .45
    y = shell.copy(); y.data = shell.data.copy(); s.collection.objects.link(y)
    z = P[:, 2]; pin = ramp(z, .915, .935) * ramp(z, 1.005, .985)                     # the sash holds the waist
    for p, _, _ in PANELS:
        pin[ids[p][0]] = 1; pin[ids[p][:B * F + 1, 0]] = np.maximum(pin[ids[p][:B * F + 1, 0]], .6); pin[ids[p][1]] = np.maximum(pin[ids[p][1]], .6)
    rng = np.random.default_rng(5); ph = rng.uniform(0, 6.28, 5)
    wob = sum(np.sin(P @ np.array(v) + a) for v, a in zip(((50, 20, 60), (-40, 35, 80), (25, -60, 45), (80, 30, -35), (-65, 45, 30)), ph)) / 3
    start = P.copy(); start[:, 1] += wob * .002 * (1 - pin) * ramp(z, .95, .80); start, _ = clear(start, WORN, .007)
    Q = drape(start, P, faces, pin, [x, y], int(OPT.get("frames", 40)), log, bend=float(OPT.get("bend", 18)), t0=T0); np.save(cache, Q)
    for o in (x, y):
        bpy.data.objects.remove(o)
mv = np.linalg.norm(Q - P, axis=1); log("moved by drape: mean", mv.mean().round(4), "max", mv.max().round(4), "hem z", Q[np.isin(np.arange(len(Q)), np.concatenate([ids[p][-1] for p in range(4)])), 2].min().round(3))
high = mesh("CoatHigh", Q, faces)

# ================================================================ game mesh: every F-th point of the drape, lightly smoothed
lids, LP1, lfaces, linfo, lpan = grid(1); lfaces, _ = orient(LP1, lfaces, lpan); lnb = neighbours(lfaces, len(linfo))
edge = np.zeros(len(Q), bool)
for p, _, _ in PANELS:
    edge[ids[p][0]] = edge[ids[p][-1]] = True; edge[ids[p][:B * F + 1, 0]] = True; edge[ids[p][RS * F:, 0]] = edge[ids[p][RS * F:, -1]] = True
SM = relax(Q, nb, 2 * F, np.where(edge, 0, .5)); pick = np.empty(len(linfo), int)
for p, _, _ in PANELS:
    pick[lids[p]] = ids[p][::F, ::F]
V = SM[pick]; V, n = clear(V, WORN, .008); V, n2 = clear(V, WORN, .013, (V[:, 2] > 1.38) | ((np.abs(V[:, 0]) > .13) & (V[:, 2] > 1.12))); log("game-mesh points moved clear", n, "near the neck and armholes", n2); FIT = P[pick]; CP = relax(V, lnb, 4)
def normals(p, f):
    o = mesh("tmp", p, f); a = np.empty(len(p) * 3); o.data.vertices.foreach_get("normal", a); bpy.data.objects.remove(o); return a.reshape(-1, 3)
nr = normals(V, lfaces)

# ---------------------------------------------------------------- flat pattern per panel (metres): x from the centre seam, y up from the hem
def arc(p, ax):
    d = np.cumsum(np.linalg.norm(np.diff(p, axis=ax), axis=2), ax); return np.concatenate((np.zeros_like(d[:1] if ax == 0 else d[:, :1]), d), ax)
flat, SD, TP, AR, YH = {}, {}, {}, {}, {}
for p, _, _ in PANELS:
    g = FIT[lids[p]]; x, y = arc(g, 1), arc(g, 0); SD[p] = x; AR[p] = x[:, -1:] - x; TP[p] = y; YH[p] = y[-1:] - y
    flat[p] = np.stack([AR[p], YH[p]], 2)
ROWS = np.broadcast_to(np.arange(T + 1)[:, None], (T + 1, HB + 1))
def corner(p, r, c): return (*flat[p][r, c], p, AR[p][r, c], SD[p][r, c], TP[p][r, c], YH[p][r, c], r, *CP[lids[p][r, c]])
verts = V.tolist(); quads = [list(f) for f in lfaces]; src = list(range(len(V))); att = []
for f, (p, r, c) in zip(lfaces, lpan):
    q = [corner(p, r, c), corner(p, r + 1, c), corner(p, r + 1, c + 1), corner(p, r, c + 1)]
    gv = [int(lids[p][r, c]), int(lids[p][r + 1, c]), int(lids[p][r + 1, c + 1]), int(lids[p][r, c + 1])]
    att.append(q if list(f) == gv else q[::-1])
outer_n = len(quads)

# ---------------------------------------------------------------- stand collar round the neck
loop = [int(lids[0][0, c]) for c in range(HB, FC - 1, -1)] + [int(lids[2][0, c]) for c in range(FC + 1, HB + 1)] + \
       [int(lids[3][0, c]) for c in range(HB - 1, FC - 1, -1)] + [int(lids[1][0, c]) for c in range(FC + 1, HB)]
L0 = V[loop]; rad = L0 - np.array((0, .020, 0)); rad[:, 2] = 0; rad = unit(rad); up = unit(np.array((0, 0, 1)) - .20 * rad); CH = .034
CL = np.stack([L0 + rad * .001, L0 + up * CH + rad * .002, L0 + up * (CH - .002) - rad * .003, L0 - rad * .004 + up * .004], 1)
fl_, n = clear(CL.reshape(-1, 3), SKIN, .004); CL = fl_.reshape(CL.shape); log("collar points moved clear of the neck", n)
cbase = len(verts); verts += CL.reshape(-1, 3).tolist(); src += np.repeat(loop, 4).tolist(); NL = len(loop)
crun = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(np.vstack([L0, L0[:1]]), axis=0), axis=1)))); across = np.array([0, CH, CH + .005, 2 * CH])
cq0 = len(quads)
for k in range(NL):
    k2 = (k + 1) % NL
    for j in range(3):
        quads.append([cbase + k * 4 + j, cbase + k * 4 + j + 1, cbase + k2 * 4 + j + 1, cbase + k2 * 4 + j])
        att.append([(crun[a], across[b], 4, crun[a], 0, 0, across[b], -1, *CL[a % NL, b]) for a, b in ((k, j), (k, j + 1), (k + 1, j + 1), (k + 1, j))])
va = np.array(verts); f_ = np.array(quads[cq0::3]); fn = np.cross(va[f_[:, 2]] - va[f_[:, 0]], va[f_[:, 3]] - va[f_[:, 1]])
if (np.einsum('ij,ij->i', fn, rad) < 0).mean() > .5:
    for i in range(cq0, len(quads)):
        quads[i] = quads[i][::-1]; att[i] = att[i][::-1]
cq1 = len(quads)

# ---------------------------------------------------------------- inside layer for the tails and round the armholes, so they show from both sides
inner_of = {}
def inner(i):
    if i not in inner_of:
        verts.append((V[i] - nr[i] * .003).tolist()); src.append(i); inner_of[i] = len(verts) - 1
    return inner_of[i]
for f, (p, r, c), a in list(zip(lfaces, lpan, att[:outer_n])):
    if r >= RS - 2 or (r <= B and c <= 1):
        quads.append([inner(int(i)) for i in f[::-1]]); att.append(a[::-1])
log("inside faces", len(quads) - cq1)

# ---------------------------------------------------------------- pack the UVs: three panels upright side by side, the fourth lying under them with the collar
att = np.array(att, float); uvp = {}
for p in range(4):
    f = att[att[:, 0, 2] == p][..., :2]; uvp[p] = f if p < 3 else np.stack([f[..., 1], -f[..., 0]], -1)     # painting reads the attributes, so a piece may lie on its side
box = {p: (uvp[p].reshape(-1, 2).min(0), uvp[p].reshape(-1, 2).max(0)) for p in range(4)}; size = {p: b[1] - b[0] for p, b in box.items()}
gap = .014; off = {}; x = gap; h3 = max(size[p][1] for p in (1, 0, 2))
for p in (1, 0, 2):
    off[p] = np.array((x, size[3][1] + 2 * gap)) - box[p][0]; x += size[p][0] + gap
off[3] = np.array((gap, gap)) - box[3][0]; cx0 = size[3][0] + 2 * gap; CLW = crun[-1] / 2
M = max(x, size[3][1] + h3 + 3 * gap, cx0 + CLW + gap); assert 2 * (across[-1] + gap) < size[3][1] + gap
uv = np.empty(att.shape[:2] + (2,))
for p in range(4):
    m = att[:, 0, 2] == p; uv[m] = uvp[p] + off[p]
mc = att[:, 0, 2] == 4; half_ = att[:, :, 0].mean(1) > crun[-1] / 2                   # the collar in two lengths beside the lying panel
uv[mc & ~half_] = att[mc & ~half_][..., :2] + (cx0, gap); uv[mc & half_] = att[mc & half_][..., :2] + (cx0 - CLW, 2 * gap + across[-1])
for p in range(5):                                              # mirror a piece whose UVs came out wound against its faces
    m = (att[:, 0, 2] == p) & (np.arange(len(att)) < (cq1 if p == 4 else outer_n)); m = m & ((np.arange(len(att)) >= cq0) if p == 4 else True)
    a_ = np.cross(uv[m, 2] - uv[m, 0], uv[m, 3] - uv[m, 1])
    if (a_ < 0).mean() > .5:
        sel = att[:, 0, 2] == p; lo, hi = uv[sel][..., 0].min(), uv[sel][..., 0].max(); uv[sel, :, 0] = lo + hi - uv[sel, :, 0]; log("uv piece mirrored", p)
uv /= M; log("pattern square", round(M, 3), "m, uv range", uv.min().round(3), uv.max().round(3)); assert uv.min() > 0 and uv.max() < 1
low = mesh("Coat_Ren", va := np.array(verts), quads); me = low.data; src = np.array(src); me.uv_layers.new(name="UV1_Skin").data.foreach_set("uv", uv.astype(np.float32).ravel())
log("game mesh:", len(verts), "points,", len(quads), "quads =", len(quads) * 2, "triangles")

# ================================================================ physics bones for the four tails
CHAINS = {0: "Phys_CoatFL", 1: "Phys_CoatFR", 2: "Phys_CoatBL", 3: "Phys_CoatBR"}
def add_chain(prefix, path):
    activate(rig); bpy.ops.object.mode_set(mode='EDIT'); eb = rig.data.edit_bones; Mi = rig.matrix_world.inverted(); par = eb["Hips"]
    L = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1)))); at = lambda m: Vector([float(np.interp(m * L[-1], L, path[:, c])) for c in range(3)])
    for k in range(4):
        nm_ = f"{prefix}{k + 1}"
        if nm_ in eb: eb.remove(eb[nm_])
        b = eb.new(nm_); b.head, b.tail = Mi @ at(k / 4), Mi @ at((k + 1) / 4); b.parent = par; b.use_connect = k > 0; b.use_deform = True; par = b
    bpy.ops.object.mode_set(mode='OBJECT')
for p, pre in CHAINS.items():
    cols = range(HB // 4, 3 * HB // 4 + 1); path = np.array([V[lids[p][r, list(cols)]].mean(0) - nr[lids[p][r, HB // 2]] * .03 for r in range(RS, T + 1)]); add_chain(pre, path)
log("tail chains", list(CHAINS.values()))

# ================================================================ weights: body above the sash, trousers and the tail chains below it
bme = body.data; bco = coords(bme); vi = np.empty(len(bme.loops), int); bme.loops.foreach_get("vertex_index", vi)
b2 = np.empty(len(bme.loops) * 2); bme.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2); BU = np.zeros(len(bco)); BU[vi] = b2.reshape(-1, 2)[:, 0]
LR = ("Left", "Right"); keep = ["Hips", "Spine", "Chest", "UpperChest"] + [a + b for b in ("Shoulder", "UpperArm", "UpperLeg") for a in LR] + [f"{c}{k}" for c in CHAINS.values() for k in range(1, 5)]
to = {"Neck": "UpperChest", "Head": "UpperChest"} | {a + b: a + "UpperArm" for a in LR for b in ("LowerArm", "Hand")} | {a + "LowerLeg": a + "UpperLeg" for a in LR}
W = body_weights(body, keep, to); aw = W[:, [keep.index(a + "UpperArm") for a in LR]].sum(1); ok = W.sum(1) > .5
kt = KDTree(int((ok & (bco[:, 2] > .85) & (aw < .5) & (np.abs(bco[:, 0]) < .30)).sum()))
for i in np.nonzero(ok & (bco[:, 2] > .85) & (aw < .5) & (np.abs(bco[:, 0]) < .30))[0]:
    kt.insert(bco[i], int(i))
kt.balance(); CW, CU = np.zeros((len(V), len(keep))), np.zeros(len(V))
for i in range(len(V)):
    near = kt.find_n(Vector(FIT[i]), 12); w = np.array([1 / (d + .01) for _, _, d in near]); j = [n for _, n, _ in near]; CW[i] = (W[j] * w[:, None]).sum(0) / w.sum(); CU[i] = (BU[j] * w).sum() / w.sum()
CW /= CW.sum(1, keepdims=True); CW = relax(CW, lnb, 6, .5)
for a in LR:                                                  # nothing above the sash follows a leg
    j = keep.index(a + "UpperLeg"); lost = CW[:, j] * ramp(FIT[:, 2], .86, .93); CW[:, j] -= lost; CW[:, 0] += lost
hold = (ramp(FIT[:, 2], .86, .93) * ramp(FIT[:, 2], 1.02, .98))[:, None]; hips = np.zeros((1, len(keep))); hips[0, 0] = 1; CW = CW * (1 - hold) + hips * hold
for p, pre in CHAINS.items():                                 # tails: Hips at the sash, then the chain, partly following the leg on that side
    sg = 1 if p in (0, 2) else -1; leg = keep.index(("Left" if sg > 0 else "Right") + "UpperLeg"); share = .60 if p < 2 else .35
    for r in range(T + 1):
        for c in range(HB + 1):
            i = int(lids[p][r, c]); tt = (r - RS) / (T - RS) * 4
            if tt < -1: continue
            ch = np.array([max(0, 1 - abs(tt + .5))] + [max(0, 1 - abs(tt - (k + .5))) for k in range(4)]); ch = ch if ch.sum() > 0 else np.r_[0, 0, 0, 0, 1]; ch /= ch.sum()
            w = np.zeros(len(keep)); w[0] = ch[0]
            for k in range(4):
                w[keep.index(f"{pre}{k + 1}")] = ch[k + 1] * (1 - share)
            w[leg] += (1 - ch[0]) * share; w[0] += (1 - ch[0]) * 0
            a = float(ramp(r, RS - 1, RS + 1)); CW[i] = CW[i] * (1 - a) + w / w.sum() * a
CW[CW < .01] = 0; o4 = np.sort(CW, 1)[:, -4][:, None]; CW[CW < o4] = 0; CW /= CW.sum(1, keepdims=True)
set_weights(low, CW[src], keep, rig)
vi = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", vi); zz = va[:, 2]
me.uv_layers.new(name="UV2_Gradient", do_init=False).data.foreach_set("uv", np.stack([np.clip(CU[src], 0, 1)[vi], np.clip(zz / 1.82, 0, 1)[vi]], 1).ravel()); me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True
# skin the coat covers, away from the armholes and the collar, so Unity can hide it
rim = np.concatenate([V[lids[p][:B + 1, 0]] for p in range(4)]); rt = KDTree(len(rim))
for i, p in enumerate(rim):
    rt.insert(p, i)
rt.balance(); nt_ = KDTree(NL)
for i, p in enumerate(L0):
    nt_.insert(p, i)
nt_.balance(); whole = BVHTree.FromPolygons([Vector(v) for v in va], [list(q) for q in quads[:outer_n]]); bn = np.empty(len(bco) * 3); bme.vertices.foreach_get("normal", bn); bn = bn.reshape(-1, 3); cov = []
for i in np.nonzero((bco[:, 2] > .95) & (bco[:, 2] < 1.47) & (np.abs(bco[:, 0]) < .32) & (aw < .5))[0]:
    p = Vector(bco[i])
    if rt.find(p)[2] > .045 and nt_.find(p)[2] > .03 and whole.ray_cast(p, Vector(bn[i]), .10)[0] is not None:
        cov.append(int(i))
g = body.vertex_groups.get("Under_Coat_Ren") or body.vertex_groups.new(name="Under_Coat_Ren"); g.remove(range(len(bco))); g.add(cov, 1, 'REPLACE'); log("body points covered", len(cov))

# ================================================================ bakes: every panel alone, so the tails never shade each other
SIZE, BK = 1024, 2048
def apart(name, p, f, who, uvs=None):
    n = normals(p, f); f = np.array(f); vs, fs, ns, k = [], [], [], 0
    for q in range(4):
        u, inv = np.unique(f[who == q], return_inverse=True); vs.append(p[u] + np.array((q * 2.0, 0, 0))); ns.append(n[u]); fs.append(inv.reshape(-1, 4) + k); k += len(u)
    o = mesh(name, np.concatenate(vs), np.concatenate(fs).tolist()); o.data.normals_split_custom_set_from_vertices(np.concatenate(ns).tolist())
    if uvs is not None:
        o.data.uv_layers.new(name="UV1_Skin").data.foreach_set("uv", np.concatenate([uvs[who == q] for q in range(4)]).astype(np.float32).ravel())
    return o
hi_, lo_ = apart("HB", Q, faces, pan[:, 0]), apart("LB", V, lfaces, lpan[:, 0], uv[:outer_n]); bpy.data.objects.remove(high); nm, ao = bake_folds(lo_, hi_, BK)
bpy.data.objects.remove(hi_); bpy.data.objects.remove(lo_); log("baked", round(time.time() - T0), "s")

# ================================================================ paint
sel = np.arange(cq1); im, on, twice = raster(uv[sel], att[sel], BK); log("uv texels drawn twice", twice, "of", int(on.sum()), "- used", round(float(on.mean()), 2))
X, Y, WHO, AR_, SD_, TP_, YH_, ROW, PX, PY, PZ = np.moveaxis(im, 2, 0); WHO = np.round(WHO).astype(int); WHO[~on] = -1; body_, col_ = (WHO >= 0) & (WHO < 4), WHO == 4
ao = np.where(col_ | ~on, np.maximum(ao, .85), ao); nm[col_ | ~on] = (0, 0, 1)
crimson, black, charcoal, gold, ember, red2 = (np.array(c, np.float32) for c in ((.639, .125, .122), (.082, .075, .102), (.149, .137, .169), (.851, .631, .235), (.867, .353, .110), (.47, .075, .085)))
rng = np.random.default_rng(17); raw = rng.standard_normal((3, BK, BK)).astype(np.float32)
thread = norm(blur(blur(raw[0], 9, 1), 2, 0)) + norm(blur(blur(raw[1], 9, 0), 2, 1)); soft = norm(blur(blur(raw[2], 90, 0), 90, 1))
x, sd, tp, yh, ar = (a * 1000 for a in (X, SD_, TP_, YH_, AR_))                      # millimetres
front_, tail = body_ & (WHO < 2), body_ & (ROW > RS)
col = np.ones((BK, BK, 3), np.float32) * crimson * (1 + .012 * thread + .02 * soft)[..., None]
def shift(m, c):
    global col
    m = np.clip(m, 0, 1)[..., None]; col = col * (1 - m) + np.array(c, np.float32) * m
shift(.55 * ramp(sd, 70, 0) * body_ * (ROW >= B - 2), red2)                         # darker side panels, as on the sheet
# black binding with a gold line: armholes, the split edges of the tails
arm_e = body_ & (ROW <= B + .5); edge_d = np.where(arm_e, sd, 1e3); edge_d = np.minimum(edge_d, np.where(tail, np.minimum(sd, ar), 1e3))
bind_ = ramp(edge_d, 11, 9.5); piping = groove(edge_d - 13.5, 1.0) * body_
# hem: black flame tongues, gold flames at the very hem
tw = 46.0; kk = np.floor((ar + 13 * (WHO % 2)) / tw); fr = (ar + 13 * (WHO % 2)) / tw - kk; hr = np.random.default_rng(23).uniform(.6, 1, 97)[kk.astype(int) % 97]
prof = np.clip(1 - np.abs(2 * ((fr + .10 * np.sin(yh / 20 + kk)) % 1) - 1), 0, 1) ** .8
blk = body_ & (yh < 42 + 58 * hr * prof); fr2 = (fr + .5) % 1; prof2 = np.clip(1 - np.abs(2 * ((fr2 + .08 * np.sin(yh / 15 + kk)) % 1) - 1), 0, 1) ** .9
gld = body_ & (yh < 14 + 34 * hr * prof2); emb = body_ & (yh < 8 + 16 * hr * prof2)
# placket: collar to the right side, then straight down to the sash
xc = np.interp(PZ, [.90, 1.29, 1.40, 1.47], [-.078, -.078, -.036, 0])
cosk = np.interp(PZ, [.90, 1.29, 1.30, 1.40, 1.47], [1, 1, .62, .62, .62]); pd = np.abs(PX - xc) * cosk * 1000; on_front = front_ & (PY < 0) & (PZ > .93) & (PZ < 1.47)
plk = on_front * ramp(pd, 10, 8.5); plp = on_front * groove(pd - 11.5, .9)
# gold toggles across the placket
tog = np.zeros((BK, BK), np.float32); knot = np.zeros((BK, BK), np.float32)
for tz in (1.355, 1.18, 1.03):
    tx = float(np.interp(tz, [.90, 1.29, 1.40, 1.47], [-.078, -.078, -.036, 0])); dx, dz = (PX - tx) * 1000, (PZ - tz) * 1000
    tog = np.maximum(tog, on_front * ramp(np.abs(dx), 27, 25) * ramp(np.abs(dz), 4.2, 3.2)); knot = np.maximum(knot, on_front * ramp(np.hypot(dx, dz), 7, 5.5))
def flame(u, v):
    """teardrop flame in -1..1, tip up, leaning"""
    u = u + .18 * (v + .2) ** 2 - .05; w = .62 * np.sqrt(np.clip((v + .66) * (1 - v), 0, None)) * np.clip(1 - v, 0, 1) ** .3
    return ramp(np.abs(u) - w, .03, -.03) * (v > -.7) * (v < 1)
emblem_ring = np.zeros((BK, BK), np.float32); emblem_disc = np.zeros_like(emblem_ring); fl_o = np.zeros_like(emblem_ring); fl_i = np.zeros_like(emblem_ring)
for cx_, cz_, R_, back_, ring_w in ((.112, 1.325, .024, False, .0028), (0, 1.235, .090, True, .0075)):
    sel_ = body_ & ((PY > 0) if back_ else ((PY < 0) & (WHO < 2))); d_ = np.hypot(PX - cx_, PZ - cz_)
    emblem_ring = np.maximum(emblem_ring, sel_ * ramp(np.abs(d_ - (R_ - ring_w / 2)), ring_w / 2 + .0006, ring_w / 2 - .0006))
    if back_: emblem_disc = np.maximum(emblem_disc, sel_ * ramp(d_, R_ - ring_w + .0008, R_ - ring_w - .0008))
    u_, v_ = (PX - cx_) / (R_ * .62), (PZ - cz_ + R_ * .05) / (R_ * .70); fl_o = np.maximum(fl_o, sel_ * flame(u_, v_)); fl_i = np.maximum(fl_i, sel_ * flame(u_ * 1.7, (v_ + .32) * 1.6))
shift(blk, black); shift(gld, gold); shift(emb, ember)
shift(bind_, black); shift(plk, black); shift(piping + plp, gold)
shift(emblem_disc, black); shift(emblem_ring, gold); shift(fl_o, gold); shift(fl_i, (.70, .12, .09)); shift(tog, gold); shift(knot, (.78, .56, .19))
shift(col_, black); shift(col_ * groove(Y * 1000 - 5, .9), gold); shift(col_ * groove(Y * 1000 - (2 * CH * 1000 - 5), .9), gold)
seam = np.clip(groove(sd, 1.3) * body_ * (ROW >= B) * (ROW <= RS) + groove(ar, 1.3) * body_ * (ROW <= RS) * (WHO >= 2) + groove(tp, 1.2) * body_ * (ROW < B), 0, 1)
st = dash(tp, 7) * groove(edge_d - 6, 1.0) * body_ + dash(yh, 7) * groove(sd - 5, 1.0) * body_ * (ROW >= B) * (ROW <= RS)
gold_raise = np.clip(tog + knot + emblem_ring + fl_o * .6 + piping * .5 + plp * .5, 0, 1)
height = .045 * thread - 1.1 * seam + .5 * st + 1.6 * blur(blur(gold_raise, 2, 0), 2, 1) + .5 * blur(blur(bind_ + plk, 2, 0), 2, 1)
gy, gx = np.gradient(height.astype(np.float32)); gx[~on] = gy[~on] = 0; nm[..., 0] -= gx * 1.3; nm[..., 1] -= gy * 1.3; nm[..., 2] = np.clip(nm[..., 2], .2, 1); nm /= np.linalg.norm(nm, axis=2, keepdims=True)
fold = np.clip((1 - ao) * 1.5 - .12, 0, 1); col *= (1 - .40 * fold)[..., None]; col *= (1 - .3 * seam)[..., None]; shift(.6 * st * (1 - bind_), (.40, .07, .07))
sm = .24 + .02 * soft - .015 * thread - .08 * fold + .16 * gold_raise + .05 * (bind_ + plk); mask = np.stack([np.zeros_like(sm), ao, np.zeros_like(sm), np.clip(sm, .05, .55)], 2); col[~on] = crimson
finish_material(low, "Coat_Ren", col, nm, mask, BK, SIZE)
bpy.data.objects.remove(shell); s.frame_set(1); bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Coat_Ren.blend")); log("DONE", round(time.time() - T0), "s")
