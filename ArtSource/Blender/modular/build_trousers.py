r"""Step 9: Kaito's trousers as a separate mesh on the shared skeleton. Step 17a: Ren's, with char=ren.

Run: run.ps1 build_trousers.py -Blend out\Skin.blend <out_dir> 2 [reuse]      writes Trousers.blend and textures\T_Trousers_*.png
The cut is a clean quad grid measured from the body. A fine copy of that grid is draped with cloth simulation, then the
game mesh takes every n-th point of it and the fine folds go into the normal map. "reuse" skips the simulation.
char=ren: black trousers gathered tight at mid-shin (his shin wraps cover the rest), a puff above the gather, flames on the left leg.
Ren's run starts from out\Headband.blend and writes Trousers_Ren.blend.
Keep the detail at 2: at 3 the same cloth settings crinkle like crepe paper.
"""
import bpy, bmesh, sys, os, math, time
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *

A = sys.argv[sys.argv.index("--") + 1:]; OUT, F = A[0], int(A[1]); REUSE = "reuse" in A
OPT = dict(x.split("=") for x in A if "=" in x); REN = OPT.get("char") == "ren"; TAG = OPT.get("tag", "_Ren" if REN else ""); WHO = "Ren" if REN else "Kaito"
log = logger(os.path.join(OUT, f"trousers{TAG}_log.txt")); T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]
def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def coords(me):
    a = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", a); return a.reshape(-1, 3)

# ================================================================ measure the lower body
co = coords(body.data)
WAIST, SPLIT, CROTCH, HEM = .975, .815, .748, (.300 if REN else .195)   # heights in metres
def profile(zs, leg):
    r = []
    for z in zs:
        p = co[np.abs(co[:, 2] - z) < .008]; p = p[(p[:, 0] > (.004 if leg else -9)) & (np.abs(p[:, 0]) < .28)]
        r.append((p[:, 0].min(), p[:, 0].max(), p[:, 1].min(), p[:, 1].max()))
    r = np.array(r)
    for _ in range(3):
        r[1:-1] = (r[:-2] + r[1:-1] * 2 + r[2:]) / 4
    return r
zl = np.linspace(HEM - .03, SPLIT, 40); LEG = profile(zl, True); zh = np.linspace(SPLIT - .02, WAIST, 14); HIP = profile(zh, False)
for z, r in list(zip(zl, LEG))[::6] + list(zip(zh, HIP))[::4]:
    log("body at", round(z, 3), r.round(3))

# ================================================================ the cut: position for (row 0-1 in hip or leg, column)
N, KO, H, L = 48, 30, 12, 42                                  # columns round a leg, of which outside the crotch seam, hip rows, leg rows
MI = N - KO
def leg_ring(z, t):
    """point on the leg tube at height z; t = 0..1 round, 0 at the front crotch seam, going over the outside"""
    r = np.stack([np.interp(z, zl, LEG[:, i]) for i in range(4)], -1)
    out = np.interp(z, [.19, .25, .37, .51, .66, .81], [.276, .280, .266, .253, .248, .222]); inn = np.interp(z, [.19, .29, .43, .56, .69, .78], [.092, .083, .060, .034, .012, .004])
    x0, x1 = np.minimum(inn, r[..., 0] - .008), np.maximum(out, r[..., 1] + .014)
    ease = np.interp(z, [.19, .35, .55, .8], [.040, .034, .030, .018])
    if REN:                                                    # gathered into a cuff round the shin
        g = ramp(z, HEM + .12, HEM + .005); x0 = x0 * (1 - g) + (r[..., 0] - .007) * g; x1 = x1 * (1 - g) + (r[..., 1] + .009) * g; ease = ease * (1 - g) + .009 * g
    y0, y1 = r[..., 2] - ease, r[..., 3] + ease
    th = -math.pi * (1 - MI / N) + t * 2 * math.pi            # inner seam zone is centred on the inside of the leg
    cx, cy, a, b = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2, (y1 - y0) / 2
    c, sn = np.cos(th), np.sin(th); q = .88                    # a little squarer than an ellipse
    return np.stack([cx + a * np.sign(c) * np.abs(c) ** q, cy + b * np.sign(sn) * np.abs(sn) ** q, z], -1)
def hip_ring(z, t):
    """left half of the seat; t = 0 at the front seam, 1 at the back seam"""
    r = np.stack([np.interp(z, zh, HIP[:, i]) for i in range(4)], -1); e = np.interp(z, [SPLIT, .93, WAIST], [.020, .012, .009])
    th = -math.pi / 2 + t * math.pi; b = (r[..., 3] - r[..., 2]) / 2 + e
    c, sn = np.cos(th), np.sin(th)
    return np.stack([(r[..., 1] + e) * np.abs(c) ** .9, (r[..., 3] + r[..., 2]) / 2 + b * np.sign(sn) * np.abs(sn) ** .9, z], -1)
def cut(row, col):
    """row in game-mesh units (0 waist, H split, H+L hem), col 0..N"""
    row, col = np.broadcast_arrays(np.asarray(row, float), np.asarray(col, float))
    out = np.empty(row.shape + (3,)); hip = row <= H
    out[hip] = hip_ring(WAIST + (SPLIT - WAIST) * row[hip] / H, np.clip(col[hip] / KO, 0, 1))
    v = np.clip((row - H) / L, 0, 1); k = np.clip((col - KO) / MI, 0, 1)
    zc = SPLIT - (SPLIT - CROTCH) * np.sin(k * math.pi) ** .7   # crotch seam dips between the legs
    z = zc + (HEM - zc) * v; ring = leg_ring(np.minimum(z, SPLIT), (col % N) / N)
    top = hip_ring(np.full_like(z, SPLIT), np.clip(col / KO, 0, 1))
    f, b = hip_ring(np.array(SPLIT), np.array(0.)), hip_ring(np.array(SPLIT), np.array(1.))
    under = b + (f - b) * k[..., None]; top = np.where((col > KO)[..., None], under, top)
    w = (1 - ramp(v, 0, .26))[..., None]; p = ring * (1 - w) + top * w; p[..., 2] = z
    out[~hip] = p[~hip]; seam = hip & (col > KO); out[seam] = p[seam]
    return out

def grid(F):
    """vertex ids [side][row, col] and quads for a grid F times finer than the game mesh"""
    R, C, n, ko = (H + L) * F, N * F, 0, KO * F; ids = []; pts = []; faces = []; rc = []
    for side in (0, 1):
        g = np.full((R + 1, C + 1), -1)
        for r in range(R + 1):
            for c in range(C):
                hiprow = r < H * F
                if hiprow and c > ko:
                    continue
                shared = side == 1 and ((r <= H * F and c in (0, ko)) or (r == H * F and c > ko))
                if shared:
                    g[r, c] = ids[0][r, c]
                else:
                    g[r, c] = n; n += 1; rc.append((side, r, c))
            if r >= H * F:
                g[r, C] = g[r, 0]
        ids.append(g)
        for r in range(R):
            for c in range(ko if r < H * F else C):
                q = [g[r, c], g[r + 1, c], g[r + 1, c + 1], g[r, c + 1]]
                faces.append([int(i) for i in (q if side == 0 else q[::-1])])
    rc = np.array(rc); p = cut(rc[:, 1] / F, rc[:, 2] / F)
    p[(rc[:, 1] <= H * F) & ((rc[:, 2] == 0) | (rc[:, 2] == ko)) | (rc[:, 1] == H * F) & (rc[:, 2] > ko), 0] = 0
    p[rc[:, 0] == 1, 0] *= -1
    return ids, p, faces, rc

def tree(*objs):
    v, f = [], []
    for o in objs:
        n = len(v); v += [x.co.copy() for x in o.data.vertices]; f += [[i + n for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(v, f)
SKIN = tree(body)                                             # the shorts are not worn under trousers
def clear(p, gap, which=None):
    """push points that sit closer than `gap` to the body out along its surface"""
    p = p.copy(); n = 0
    for i in range(len(p)) if which is None else np.nonzero(which)[0]:
        q, nr, _, _ = SKIN.find_nearest(Vector(p[i])); d = (Vector(p[i]) - q).dot(nr)
        if d < gap:
            p[i] += np.array(nr) * (gap - d); n += 1
    return p, n
ids, P, faces, rc = grid(F); P, n = clear(P, .008, rc[:, 1] < 4 * F); log("waist points moved clear of the body", n)
P[(rc[:, 2] % (KO * F) == 0) & (rc[:, 1] <= H * F), 0] = 0; P[rc[:, 1] == 0, 2] = WAIST; log("fine grid", len(P), "points,", len(faces), "quads", round(time.time() - T0, 1), "s")
def mesh(name, p, f):
    me = bpy.data.meshes.new(name); me.from_pydata(p.tolist(), [], f); me.update()
    o = bpy.data.objects.new(name, me); s.collection.objects.link(o); me.polygons.foreach_set("use_smooth", [True] * len(f)); return o

# ================================================================ drape
cache = os.path.join(OUT, f"trousers{TAG}_drape_{F}.npy")
if REUSE and os.path.exists(cache):
    D = np.load(cache)
else:
    col = body.copy(); col.data = body.data.copy(); col.modifiers.clear(); s.collection.objects.link(col); col.name = "Collider"
    bm = bmesh.new(); bm.from_mesh(col.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > 1.08 or abs(v.co.x) > .27 or v.co.z < .05], context='VERTS')
    bm.to_mesh(col.data); bm.free()
    dm = col.modifiers.new("D", 'DECIMATE'); dm.ratio = .35
    col.modifiers.new("C", 'COLLISION'); col.collision.thickness_outer = .006; col.collision.cloth_friction = 12
    o = mesh("Drape", P, faces)
    row = rc[:, 1] / F
    rng = np.random.default_rng(4); ph = rng.uniform(0, 6.28, (6, 2))
    n3 = sum(np.sin(P[:, 2] * k + P[:, 0] * k2 + P[:, 1] * k3 + a) for (k, k2, k3), (a, _) in zip(((60, 40, 30), (45, -50, 20), (90, 20, -60), (30, 25, 70), (110, -35, 45), (75, 60, -25)), ph)) / 3
    nrm = np.empty(len(P) * 3); o.data.vertices.foreach_get("normal", nrm); nrm = nrm.reshape(-1, 3)
    start = P + nrm * (n3 * .003 * ramp(row, 3, 12))[:, None]
    o.data.vertices.foreach_set("co", start.ravel())
    o.shape_key_add(name="Basis"); rest = o.shape_key_add(name="Rest")
    zz = np.linspace(WAIST, HEM, 400); extra = (np.interp(zz, [HEM, HEM + .03, HEM + .09, .50, .62, .76, .90, WAIST], [1.0, 1.30, 1.22, 1.12, 1.10, 1.08, 1.0, 1.0]) if REN else
             np.interp(zz, [HEM, .24, .32, .50, .62, .76, .90, WAIST], [1.0, 1.04, 1.11, 1.14, 1.10, 1.08, 1.0, 1.0])); extra = 1 + (extra - 1) * float(OPT.get("extra", 1.2))
    znew = WAIST - np.concatenate(([0], np.cumsum((extra[1:] + extra[:-1]) / 2 * -np.diff(zz))))
    rp = P.copy(); rp[:, 2] = np.interp(P[:, 2], zz[::-1], znew[::-1]); rest.data.foreach_set("co", rp.ravel()); rest.value = 0
    pin = o.vertex_groups.new(name="Pin")
    w = np.maximum(ramp(row, 4.5, 2.5), ramp(row, H + L - 1.2, H + L - .1))
    for i in np.nonzero(w > 0)[0]:
        pin.add([int(i)], float(w[i]), 'REPLACE')
    m = o.modifiers.new("Cloth", 'CLOTH'); c = m.settings; c.quality = 8; c.mass = .35; c.air_damping = 2
    c.tension_stiffness = c.compression_stiffness = 25; c.shear_stiffness = 12; c.bending_model = 'ANGULAR'; c.bending_stiffness = float(OPT.get("bend", 15))
    c.tension_damping = c.compression_damping = 12; c.shear_damping = 10; c.bending_damping = .8
    c.vertex_group_mass = "Pin"; c.pin_stiffness = 1.0; c.rest_shape_key = o.data.shape_keys.key_blocks["Rest"]
    cc = m.collision_settings; cc.collision_quality = 3; cc.distance_min = .003; cc.use_self_collision = True; cc.self_distance_min = .003
    END = 40; s.frame_start, s.frame_end = 1, END; m.point_cache.frame_start, m.point_cache.frame_end = 1, END
    for f in range(1, END + 1):
        s.frame_set(f)
        if f % 10 == 0:
            log("frame", f, round(time.time() - T0, 1), "s")
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); D = coords(e.to_mesh()); e.to_mesh_clear(); np.save(cache, D)
    s.frame_set(1); bpy.data.objects.remove(o); bpy.data.objects.remove(col)
log("moved by drape: mean", round(float(np.linalg.norm(D - P, axis=1).mean()), 4), "max", round(float(np.linalg.norm(D - P, axis=1).max()), 4), "hem z", D[rc[:, 1] == (H + L) * F, 2].min().round(3), D[rc[:, 1] == (H + L) * F, 2].max().round(3))
high = mesh("TrousersHigh", D, faces); bind_mat = material("M_Cloth", (.80, .77, .70), .85); high.data.materials.append(bind_mat)
if "shape" in A:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"TrousersShape{TAG}.blend")); log("DONE"); sys.exit()

# ================================================================ game mesh: every F-th point of the drape, lightly smoothed
R, C, KF, HF = (H + L) * F, N * F, KO * F, H * F
ed = np.array(sorted({(min(a, b), max(a, b)) for f in faces for a, b in zip(f, f[1:] + f[:1])}))
ia, ib = np.concatenate((ed[:, 0], ed[:, 1])), np.concatenate((ed[:, 1], ed[:, 0])); deg = np.bincount(ia, minlength=len(D))
edge = (rc[:, 1] == 0) | (rc[:, 1] == R)
pinch = np.exp(-(D[:, 0] / .045) ** 2 - (np.maximum(np.abs(P[:, 2] - .75) - .05, 0) / .04) ** 2)[:, None] * .7      # the four-way crotch seam crumples in the drape: iron it
for _ in range(14 * F):
    av = np.stack([np.bincount(ia, D[ib, k], len(D)) / deg for k in range(3)], 1); D = D * (1 - pinch) + av * pinch
high.data.vertices.foreach_set("co", D.ravel()); high.data.update(); SM = D.copy()
for _ in range(2 * F):
    av = np.stack([np.bincount(ia, SM[ib, k], len(D)) / deg for k in range(3)], 1); SM = np.where(edge[:, None], SM, SM * .5 + av * .5)
lids, _, lfaces, lrc = grid(1)
pick = np.empty(len(lrc), int)
for sd in (0, 1):
    sel = lrc[:, 0] == sd; pick[sel] = ids[sd][lrc[sel, 1] * F, lrc[sel, 2] * F]
V = SM[pick]; between = (np.abs(V[:, 0]) < .035) & (V[:, 2] > .58)                 # the thighs almost touch: pushing there would send one leg into the other
V, n = clear(V, .005, ~between); sgn = np.where(lrc[:, 0] == 0, 1, -1); leg = (lrc[:, 1] > H) & between; V[leg, 0] = sgn[leg] * np.maximum(V[leg, 0] * sgn[leg], .002)
V, n2 = clear(V, .013, lrc[:, 1] > H + L - 11); n += n2; log("game-mesh points moved clear of the body", n)
outer = len(lfaces); src = list(range(len(V))); verts = V.tolist(); quads = list(lfaces); quv = []
tmp = mesh("tmp", V, lfaces); nr = np.empty(len(V) * 3); tmp.data.vertices.foreach_get("normal", nr); nr = nr.reshape(-1, 3); bpy.data.objects.remove(tmp)
# UV1: each leg is one flat panel, opened along the inside of the leg; the seat half sits on top of it
flat = cut(*np.meshgrid(np.arange(H + L + 1), np.arange(N + 1), indexing='ij')); step = np.linalg.norm(np.diff(flat, axis=1), axis=2)
wid = np.array([step[r, :KO].mean() if r < H else step[r].mean() for r in range(H + L + 1)]) * N
hgt = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(flat[:, :KO + 1], axis=0), axis=2).mean(1)))); TOTAL = hgt[-1]
for _ in range(6):
    wid[1:-1] = (wid[:-2] + 2 * wid[1:-1] + wid[2:]) / 4
wu = wid / wid.max() * .482; cutcol = KO + MI // 2
log("cloth: leg round", wid.min().round(3), "to", wid.max().round(3), "m, length", round(TOTAL, 3), "m")
def uv1(side, r, c):
    """c runs on past the cut: 0..N counted from the inside seam"""
    x = (c / N - .5) * np.interp(r, np.arange(H + L + 1), wu); y = .988 - .976 * np.interp(r, np.arange(H + L + 1), hgt) / TOTAL
    return (.25 + x, y) if side == 0 else (.75 - x, y)
fuv = []
for side in (0, 1):                                           # same face order as grid()
    for r in range(H + L):
        for c in range(KO if r < H else N):
            k = (c - cutcol) % N; q = [uv1(side, r, k), uv1(side, r + 1, k), uv1(side, r + 1, k + 1), uv1(side, r, k + 1)]
            fuv.append(q if side == 0 else q[::-1])
def lining(rows, inset, side, flip):
    """turns the cloth edge inwards and runs it back up inside, on the same part of the texture"""
    g = lids[side]; hip = rows[0] < H; cs = range(KO + 1) if hip else range(N); prev = [g[rows[0], c] for c in cs]; pr = rows[0]
    for r, d in zip(rows[1:], inset[1:]):
        cur = []
        for c in cs:
            key = (hip, r, d, int(g[r, c]))
            if key not in made:
                i = g[r, c]; verts.append((V[i] - nr[i] * d).tolist()); src.append(int(i)); made[key] = len(verts) - 1
            cur.append(made[key])
        n = len(cs)
        for j in range(n - 1 if hip else n):
            k = (j - cutcol) % N; j2 = (j + 1) % n
            q = [prev[j], cur[j], cur[j2], prev[j2]]; t = [uv1(side, pr, k), uv1(side, r, k), uv1(side, r, k + 1), uv1(side, pr, k + 1)]
            if (side == 1):
                q, t = q[::-1], t[::-1]
            quads.append([int(x) for x in q]); fuv.append(t)
        prev, pr = cur, r
made = {}
for side in (0, 1):
    lining([H + L, H + L, H + L - 2, H + L - 5, H + L - 8], [0, .005, .006, .007, .007], side, False)
    lining([0, 0, 2], [0, .003, .004], side, False)
old = bpy.data.objects.get(f"Trousers_{WHO}")
if old:
    bpy.data.objects.remove(old)
low = mesh(f"Trousers_{WHO}", np.array(verts), quads); me = low.data; src = np.array(src)
l1 = me.uv_layers.new(name="UV1_Skin"); l1.data.foreach_set("uv", np.array(fuv, np.float32).ravel())
log("game mesh:", len(verts), "points,", len(quads), "quads =", len(quads) * 2, "triangles")

# ================================================================ UV2 and weights copied from the body
bme = body.data; bco = coords(bme); vi = np.empty(len(bme.loops), int); bme.loops.foreach_get("vertex_index", vi)
b2 = np.empty(len(bme.loops) * 2); bme.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2); BU = np.zeros(len(bco)); BU[vi] = b2.reshape(-1, 2)[:, 0]
names = [g.name for g in body.vertex_groups]; keep = ["Hips", "Spine", "LeftUpperLeg", "RightUpperLeg", "LeftLowerLeg", "RightLowerLeg"]
to = {n: n for n in keep} | {f"{a}{b}": f"{a}LowerLeg" for a in ("Left", "Right") for b in ("Foot", "Toes")}
W = np.zeros((len(bco), len(keep)))
for v in bme.vertices:
    for g in v.groups:
        n = to.get(names[g.group])
        if n:
            W[v.index, keep.index(n)] += g.weight
from mathutils.kdtree import KDTree
trees = []
for sg in (1, -1):
    k = KDTree(len(bco))
    for i in np.nonzero((bco[:, 0] * sg > -.004) & (np.abs(bco[:, 0]) < .27) & (bco[:, 2] < 1.1))[0]:
        k.insert(bco[i], int(i))
    k.balance(); trees.append(k)
CW, CU = np.zeros((len(V), len(keep))), np.zeros(len(V)); sd = np.array([0 if p[0] >= 0 else 1 for p in V])
for i in range(len(V)):
    near = trees[sd[i]].find_n(Vector(V[i]), 12); w = np.array([1 / (d + .01) for _, _, d in near]); j = [n for _, n, _ in near]
    CW[i] = (W[j] * w[:, None]).sum(0) / w.sum(); CU[i] = (BU[j] * w).sum() / w.sum()
led = np.array(sorted({(min(a, b), max(a, b)) for f in lfaces for a, b in zip(f, f[1:] + f[:1])}))
ia, ib = np.concatenate((led[:, 0], led[:, 1])), np.concatenate((led[:, 1], led[:, 0])); deg = np.bincount(ia, minlength=len(V))
CW /= CW.sum(1, keepdims=True)
for _ in range(14):                                           # loose cloth bends over a longer stretch than the knee under it
    CW = CW * .4 + .6 * np.stack([np.bincount(ia, CW[ib, k], len(V)) / deg for k in range(len(keep))], 1)
top = ramp(V[:, 2], .84, .935)[:, None]; hips = np.zeros((1, len(keep))); hips[0, keep.index("Hips")] = 1
CW = CW * (1 - top) + hips * top                              # a tied waistband stays on the hips when a leg goes up
CW[CW < .01] = 0; o4 = np.sort(CW, 1)[:, -4][:, None]; CW[CW < o4] = 0; CW /= CW.sum(1, keepdims=True)
for k, n in enumerate(keep):
    g = low.vertex_groups.new(name=n)
    for i, x in enumerate(CW[src, k]):
        if x > 0:
            g.add([i], float(x), 'REPLACE')
low.parent = rig; low.modifiers.new("Armature", 'ARMATURE').object = rig
vi = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", vi); z = coords(me)[:, 2]
l2 = me.uv_layers.new(name="UV2_Gradient", do_init=False); l2.data.foreach_set("uv", np.stack([np.clip(CU[src], 0, 1)[vi], np.clip(z / 1.82, 0, 1)[vi]], 1).ravel())
me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True
# body points the trousers cover, so Unity can hide them (not needed for skinning)
UNDER = "Under_Trousers_Ren" if REN else "Under_Trousers"
g = body.vertex_groups.get(UNDER) or body.vertex_groups.new(name=UNDER); g.remove(range(len(bco)))
cov = np.nonzero((bco[:, 2] > HEM + (.05 if REN else .14)) & (bco[:, 2] < WAIST - .06 + .045 * ramp(bco[:, 1], -.07, .01)) & (np.abs(bco[:, 0]) < .27))[0]; g.add([int(i) for i in cov], 1, 'REPLACE'); log("body points covered", len(cov))

# ================================================================ bakes: folds into the normal map, shade between folds
s.render.engine = 'CYCLES'; s.cycles.use_denoising = False
pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); s.cycles.device = 'GPU'
SIZE, B = 1024, 2048
for o in bpy.data.objects:
    if o.type == 'MESH' and o not in (low, high):
        o["hid"] = o.hide_render; o.hide_render = True
def apart(p, side, row):                                      # legs spread for the bake only, so neither one shades or hits the other
    p = p.copy(); p[:, 0] += np.where(side == 0, 1, -1) * .07 * ramp(row, H, H + 5); return p
high.data.vertices.foreach_set("co", apart(D, rc[:, 0], rc[:, 1] / F).ravel()); high.data.update()
shell = mesh("Shell", apart(V, lrc[:, 0], lrc[:, 1]), lfaces); u = shell.data.uv_layers.new(name="UV1_Skin"); u.data.foreach_set("uv", np.array(fuv[:outer], np.float32).ravel()); low.hide_render = True
def bake(kind, samples):
    im = bpy.data.images.new(kind, B, B, float_buffer=True, alpha=False); im.colorspace_settings.name = 'Non-Color'
    for o in (shell, high):
        m = bpy.data.materials.new("Bake"); m.use_nodes = True; nt = m.node_tree; t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; nt.nodes.active = t
        if kind == 'EMIT':
            a = nt.nodes.new("ShaderNodeAmbientOcclusion"); a.samples = 16; a.inputs["Distance"].default_value = .045; e = nt.nodes.new("ShaderNodeEmission")
            nt.links.new(a.outputs["AO"], e.inputs[0]); nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs[0])
        o.data.materials.clear(); o.data.materials.append(m)
    s.cycles.samples = samples; activate(shell, high)
    kw = dict(type=kind, margin=16, margin_type='EXTEND', use_clear=True, use_selected_to_active=True, cage_extrusion=.012, max_ray_distance=.03)
    bpy.ops.object.bake(**kw, **(dict(normal_space='TANGENT') if kind == 'NORMAL' else {}))
    a = np.empty(B * B * 4, np.float32); im.pixels.foreach_get(a); log(kind, "baked", round(time.time() - T0), "s"); return a.reshape(B, B, 4)[..., :3].copy()
nm = bake('NORMAL', 4) * 2 - 1; ao = bake('EMIT', 12)[..., 0]
bpy.data.objects.remove(shell); bpy.data.objects.remove(high); low.hide_render = False
for o in bpy.data.objects:
    if "hid" in o:
        o.hide_render = bool(o["hid"]); del o["hid"]

# ================================================================ paint: every texel knows its row and column on the cloth
yy, xx = np.meshgrid((np.arange(B) + .5) / B, (np.arange(B) + .5) / B, indexing='ij')
down = np.clip((.988 - yy) / .976, 0, 1) * TOTAL; right = xx > .5; row = np.interp(down, hgt, np.arange(H + L + 1)); wr = np.interp(row, np.arange(H + L + 1), wu)
k = np.where(right, .75 - xx, xx - .25) / wr + .5; col = (k * N + cutcol) % N; up = TOTAL - down                # metres above the hem
im = bpy.data.images.load(os.path.join(HERE, "..", "..", "Concept", "Outfits", "Pattern_Waves.png")); pw, ph = im.size
px = np.empty(pw * ph * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(ph, pw, 4); bpy.data.images.remove(im)
pu = np.where(right, -col, col) / N % 1 * pw; pv = np.clip(up / .240 * ph, 0, ph - 1.01)
i0, j0 = np.floor(pu).astype(int) % pw, np.floor(pv).astype(int); fu, fv = (pu % 1)[..., None], (pv % 1)[..., None]; i1, j1 = (i0 + 1) % pw, np.minimum(j0 + 1, ph - 1)
pat = (px[j0, i0] * (1 - fu) + px[j0, i1] * fu) * (1 - fv) + (px[j1, i0] * (1 - fu) + px[j1, i1] * fu) * fv
ink = pat[..., 3] * (up < .238); prgb = pat[..., :3]
if REN:
    ink = ink * 0; prgb = prgb * 0
rng = np.random.default_rng(7)
def blur(a, n, ax):
    for _ in range(3):
        c = np.cumsum(np.concatenate((np.take(a, range(-n, 0), ax), a), ax), ax, dtype=np.float64); a = (np.take(c, range(n, c.shape[ax]), ax) - np.take(c, range(0, c.shape[ax] - n), ax)) / n
    return a.astype(np.float32)
def norm(a): return (a - a.mean()) / a.std()
raw = rng.standard_normal((2, B, B)).astype(np.float32); thread = norm(blur(blur(raw[0], 10, 1), 2, 0)) + norm(blur(blur(raw[1], 10, 0), 2, 1))      # crossing threads
soft = norm(blur(blur(rng.standard_normal((B, B)).astype(np.float32), 90, 0), 90, 1))
mm = wr / .482 * wid.max() * 1000                             # leg width in mm at this row
side = (col - KO / 2) / N * mm                                # mm from the side seam
def groove(d, w): return np.exp(-(d / w) ** 2)
hem, band = up * 1000 - 24, down * 1000 - 42                  # mm from the hem stitching and the waistband edge
dash = lambda t, p: ramp(np.abs((t / p) % 1 - .5), .36, .28)
arc = col / N * mm
st_h, st_h2, st_b = groove(hem, 1.1) * dash(arc, 7), groove(hem - 6, 1.1) * dash(arc, 7), groove(band - 5, 1.1) * dash(arc, 7); st_s = groove(side - 5, 1.1) * dash(up * 1000, 7)
stitch = np.clip(st_h + st_h2 + st_b + st_s, 0, 1); seam = np.clip(groove(side, 1.3) + groove(band, 1.4) + .5 * groove(hem + 1.5, 3), 0, 1)
height = .045 * thread - 1.1 * seam + .55 * stitch - .35 * np.clip(groove(hem, 3) + groove(side - 5, 3) + groove(band - 5, 3), 0, 1)      # in texels
gy, gx = np.gradient(height.astype(np.float32)); nm[..., 0] -= gx * 1.3; nm[..., 1] -= gy * 1.3; nm[..., 2] = np.clip(nm[..., 2], .2, 1); nm /= np.linalg.norm(nm, axis=2, keepdims=True)
ivory = np.array((.885, .858, .800), np.float32); col3 = np.ones((B, B, 3), np.float32) * ivory * (1 + .009 * thread + .012 * soft)[..., None]
col3 = col3 * (1 - ink[..., None]) + prgb * (1 + .045 * thread + .04 * soft)[..., None] * ink[..., None]
def shift(m, rgb):
    global col3
    m = np.clip(m, 0, 1)[..., None]; col3 = col3 * (1 - m) + np.array(rgb, np.float32) * m
if REN:
    # charcoal-black cotton; flames climb the left leg (side 0, the +X leg) from the cuff, tongues all the way round
    col3 = np.ones((B, B, 3), np.float32) * np.array((.032, .029, .036), np.float32) * (1 + .05 * thread + .06 * soft)[..., None]
    fl = np.zeros((B, B), np.float32); amm = col / N * mm; upm = up * 1000
    tongue = 52.0; k_ = np.floor(amm / tongue); fr = amm / tongue - k_
    hr = np.random.default_rng(11).uniform(.55, 1, 64)[k_.astype(int) % 64]
    sway = .16 * np.sin(upm / 38 + k_ * 1.7)                   # tongues lean and curl as they rise
    prof = np.clip(1 - np.abs(2 * ((fr + sway * upm / 260) % 1) - 1), 0, 1) ** .7
    for lvl, (hmax, rgb) in enumerate(((360, (.60, .085, .075)), (265, (.80, .25, .055)), (165, (.82, .55, .17)))):
        h = (hmax * hr * (.35 + .65 * prof)) * (1 + .08 * soft)
        m = ramp(h - upm, -3, 3) * (~right)
        shift(m, rgb); fl = np.maximum(fl, m * (lvl + 1) / 3)
    ink = fl
fold_ = np.clip((1 - ao) * 1.5 - .12, 0, 1)
if REN:
    col3 *= (1 - .45 * fold_)[..., None]
else:
    shift(.38 * fold_ * (1 - ink), (.60, .53, .47)); col3 *= (1 - .22 * fold_ * ink)[..., None]
if REN:
    shift(.5 * seam, (.012, .011, .014)); shift(.7 * stitch, (.16, .15, .17))
else:
    shift(.45 * seam * (1 - ink), (.58, .53, .47)); shift(.75 * stitch * (1 - ink), (.95, .93, .88)); shift(.8 * stitch * ink, (.50, .72, .86))
sm = .20 + .02 * soft - .03 * thread * .5 + .05 * ink - .08 * fold_
mask = np.stack([np.zeros_like(sm), ao, np.zeros_like(sm), np.clip(sm, .05, .5)], 2)
def shrink(a):
    q = B // SIZE; return a.reshape(SIZE, q, SIZE, q, -1).mean((1, 3))
col3, nm, mask = shrink(col3), shrink(nm), shrink(mask); nm /= np.linalg.norm(nm, axis=2, keepdims=True); one = np.ones((SIZE, SIZE, 1), np.float32)
tc = save_image(f"T_Trousers_{WHO}_Color", np.concatenate((col3, one), 2)); tn = save_image(f"T_Trousers_{WHO}_Normal", np.concatenate((nm * .5 + .5, one), 2), 'Non-Color'); tm = save_image(f"T_Trousers_{WHO}_Mask", mask, 'Non-Color')

m = material(f"M_Trousers_{WHO}", (.89, .86, .80), .8); me.materials.clear(); me.materials.append(m); nt = m.node_tree; p = nt.nodes["Principled BSDF"]
def tex(im):
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; u = nt.nodes.new("ShaderNodeUVMap"); u.uv_map = "UV1_Skin"; nt.links.new(u.outputs[0], t.inputs[0]); return t
nt.links.new(tex(tc).outputs[0], p.inputs["Base Color"]); t = tex(tm); inv = nt.nodes.new("ShaderNodeMath"); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
nt.links.new(t.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], p.inputs["Roughness"])
nn = nt.nodes.new("ShaderNodeNormalMap"); nn.uv_map = "UV1_Skin"; nt.links.new(tex(tn).outputs[0], nn.inputs["Color"]); nt.links.new(nn.outputs[0], p.inputs["Normal"]); p.inputs["Specular IOR Level"].default_value = .3
s.render.engine = 'BLENDER_EEVEE'; s.frame_set(1); bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"Trousers{TAG}.blend")); log("DONE", round(time.time() - T0), "s")
