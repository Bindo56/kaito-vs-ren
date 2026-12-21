r"""Step 10: Kaito's jacket as a separate mesh on the shared skeleton.

Run: run.ps1 build_jacket.py -Blend out\Trousers.blend <out_dir> 3 [reuse]      writes Jacket.blend and textures\T_Jacket_*.png
Panels: two fronts that wrap over each other, one back, two sleeves, sewn into one quad grid. A finer copy of the grid is
draped over the body and trousers; the game mesh takes every n-th point and the folds go into the normal map.
"""
import sys, os, math, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cloth import *

A = sys.argv[sys.argv.index("--") + 1:]; OUT, F = A[0], int(A[1]); REUSE = "reuse" in A
OPT = dict(x.split("=") for x in A if "=" in x); TAG = OPT.get("tag", "")
log = logger(os.path.join(OUT, f"jacket{TAG}_log.txt")); T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]; trousers = bpy.data.objects["Trousers_Kaito"]
SKIN = tree(body)
def outer(o):
    """copy of a garment without its lining, and top edge: a step there would print a ridge into the jacket"""
    x = o.copy(); x.data = o.data.copy(); x.modifiers.clear(); s.collection.objects.link(x)
    bm = bmesh.new(); bm.from_mesh(x.data); bm.normal_update()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().z > .945], context='FACES')
    bm.to_mesh(x.data); bm.free(); return x
shell = outer(trousers); WORN = tree(body, shell)

# ================================================================ the cut. Rows run from the shoulder seam (0) past the armpit (B) to the hem (B + D)
B, D, FC, NC, S = 16, 21, 14, 4, 10                           # rows above and below the armpit, front columns, half-neck columns, sleeve rings
HB, T = FC + NC, B + D
ZA, HEM = 1.19, .792
NECK, TIP, NAPE = np.array((.080, .036, 1.518)), np.array((.186, .036, 1.462)), np.array((0, .100, 1.500))
def edge_x(z): return np.interp(z, [.785, .87, .976, 1.05, 1.24, 1.38, 1.505], [-.074, -.100, -.134, -.098, -.018, .040, .080])
def section(z):
    zz = [.79, .86, .93, .965, 1.0, 1.06, 1.12, 1.19]
    return (np.interp(z, zz, [.214, .199, .183, .177, .178, .186, .196, .205]), np.interp(z, zz, [-.166, -.163, -.156, -.154, -.158, -.168, -.170, -.163]),
            np.interp(z, zz, [.190, .184, .164, .147, .135, .130, .134, .147]))
def ring(z, front):
    """dense line round one side of the body at height z, from the side seam to the far side"""
    w, yf, yb = section(z); th = np.linspace(0, math.pi, 241); c, sn = np.cos(th), np.sin(th); y0 = .012
    return np.stack([w * np.sign(c) * np.abs(c) ** .85, y0 + (yf - y0 if front else yb - y0) * np.abs(sn) ** .85, np.full_like(th, z)], 1)
def along(line, t, stop_x):
    d = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1)))); end = np.interp(-stop_x, -line[:, 0], d)
    return np.stack([np.interp(t * end, d, line[:, k]) for k in range(3)], -1)
def armhole(j, back):
    """j = 0 at the armpit to 1 at the shoulder tip"""
    f = math.pi * j; return np.array((.205 + (TIP[0] - .205) * j, .024 + .012 * j + (.112 if back else -.108) * math.sin(f), ZA + (TIP[2] - ZA) * (1 - math.cos(f)) / 2))
def surface(x, z, back):
    q = SKIN.ray_cast(Vector((x, 1 if back else -1, z)), Vector((0, -1 if back else 1, 0)))[0]
    return None if q is None else q.y + (.020 if back else -.020)
def front(r, c):
    t = 1 - c / FC                                            # 0 at the side, 1 at the lapel
    if r >= B:
        z = ZA + (HEM - ZA) * (r - B) / D; return along(ring(z, True), t, edge_x(z))
    j = 1 - r / B; h = armhole(j, False); ez = ZA + (NECK[2] - ZA) * j; ex = edge_x(ez)
    if r == 0:
        return TIP + (NECK - TIP) * t
    x, z = h[0] + (ex - h[0]) * t, h[2] + (ez - h[2]) * t; y = surface(x, z, False); yh = surface(h[0], h[2], False)
    y = .036 if y is None else y; yh = .036 if yh is None else yh
    return np.array((x, y + (h[1] - yh) * (1 - t) ** 2, z))
def back(r, c):
    """c = 0 at the left side to 2 HB at the right side"""
    if c > HB:
        p = back(r, 2 * HB - c); return np.array((-p[0], p[1], p[2]))
    t = c / HB
    if r >= B:
        return along(ring(ZA + (HEM - ZA) * (r - B) / D, False), t, 0)
    if r == 0:
        if c <= FC:
            return TIP + (NECK - TIP) * c / FC
        u = (c - FC) / NC; return np.array((NECK[0] * math.cos(u * math.pi / 2), NECK[1] + (NAPE[1] - NECK[1]) * math.sin(u * math.pi / 2), NECK[2] + (NAPE[2] - NECK[2]) * u))
    j = 1 - r / B; h = armhole(j, True); cz = ZA + (NAPE[2] - ZA) * j; x, z = h[0] * (1 - t), h[2] + (cz - h[2]) * t
    y = surface(x, z, True); yh = surface(h[0], h[2], True); y = .06 if y is None else y; yh = .06 if yh is None else yh
    return np.array((x, y + (h[1] - yh) * (1 - t) ** 2, z))
CC, CU = np.array((.312, .042, 1.160)), np.array((.152, 0, .092)) / .1777
def sleeve(k, j):
    """k = 0 at the armhole to S at the cuff; j = 0 armpit, B shoulder tip, 2 B armpit again, front first"""
    a = armhole(j / B, False) if j <= B else armhole(2 - j / B, True); f = math.pi * j / B
    e = CC - CU * .090 * math.cos(f) + np.array((0, -.080 * math.sin(f), 0)); t = k / S
    return a + (e - a) * t + np.array((.012, 0, .010)) * math.sin(math.pi * t) * max(0, -math.cos(f))

def grid(F):
    """points and quads F times finer than the game mesh; ids of every panel"""
    pts, faces, info = [], [], []
    b, t, fc, hb, sl = B * F, T * F, FC * F, HB * F, S * F
    def new(p, panel, r, c):
        pts.append(p); info.append((panel, r, c)); return len(pts) - 1
    bk = np.array([[new(back(r / F, c / F), 2, r, c) for c in range(2 * hb + 1)] for r in range(t + 1)]); ids = {2: bk}
    for side in (0, 1):
        g = np.zeros((t + 1, fc + 1), int); m = np.array((1 - 2 * side, 1, 1))
        for r in range(t + 1):
            for c in range(fc + 1):
                if r == 0:
                    k = fc - c                                # column c of a front meets column fc - c of the back on the shoulder
                    g[r, c] = bk[0, k if side == 0 else 2 * hb - k]
                elif c == fc and r >= b:
                    g[r, c] = bk[r, 0 if side == 0 else 2 * hb]
                else:
                    p = front(r / F, c / F) * m
                    g[r, c] = new(p, side, r, c)
        ids[side] = g; q = np.zeros((sl + 1, 2 * b + 1), int)
        for k in range(sl + 1):
            for j in range(2 * b):
                if k == 0:
                    q[k, j] = g[b - j, fc] if j <= b else bk[j - b, 0 if side == 0 else 2 * hb]
                else:
                    q[k, j] = new(sleeve(k / F, j / F) * m, 3 + side, k, j)
            q[k, 2 * b] = q[k, 0]
        ids[3 + side] = q
    pan = []
    for p, flipit in ((0, False), (1, True), (2, False), (3, False), (4, True)):
        g = ids[p]
        for r in range(g.shape[0] - 1):
            for c in range(g.shape[1] - 1):
                q = [int(x) for x in (g[r, c], g[r + 1, c], g[r + 1, c + 1], g[r, c + 1])]; faces.append(q[::-1] if flipit else q); pan.append((p, r, c))
    return ids, np.array(pts), faces, np.array(info), np.array(pan)

ids, P, faces, info, pan = grid(F); log("fine grid", len(P), "points,", len(faces), "quads", round(time.time() - T0, 1), "s")
nb = neighbours(faces, len(P)); pid, row, colm = info[:, 0], info[:, 1] / F, info[:, 2] / F
fixed = np.zeros(len(P), bool)
for g, e in ((ids[0], ids[0][:, 0]), (ids[1], ids[1][:, 0]), (ids[2], ids[2][0]), (ids[0], ids[0][-1]), (ids[1], ids[1][-1]), (ids[2], ids[2][-1]), (ids[3], ids[3][-1]), (ids[4], ids[4][-1])):
    fixed[e] = True
P = relax(P, nb, 8 * F, np.where(fixed, 0, .5)); P, n = clear(P, WORN, .009); P = relax(P, nb, 3, np.where(fixed, 0, .5)); P = relax(P, nb, 10 * F * F, .5 * ramp(P[:, 2], .90, .94) * ramp(P[:, 2], 1.08, 1.02) * (pid < 3) * ~fixed); P, n2 = clear(P, WORN, .008)
def on_top(P, gap):
    """the left front lies on top of the right one: keep it `gap` in front wherever they overlap"""
    P = P.copy(); u = np.unique(ids[1]); ix = {int(a): i for i, a in enumerate(u)}
    under = BVHTree.FromPolygons([Vector(P[i]) for i in u], [[ix[k] for k in f] for f, q in zip(faces, pan) if q[0] == 1]); m = np.zeros(len(P)); L = np.unique(ids[0])
    for i in L:
        q = under.ray_cast(Vector((P[i, 0], -1, P[i, 2])), Vector((0, 1, 0)))[0]
        if q is not None and P[i, 1] > q.y - gap and P[i, 1] < 0:
            m[i] = q.y - gap - P[i, 1]
    for _ in range(3 * F):                                    # fade the lift out past the edge of the lower panel
        sm = relax(m[:, None], nb, 1)[:, 0]; m = np.where(m < sm, m, sm); m[pid != 0] = 0
    P[:, 1] += m; return P
P = on_top(P, .007)
log("points moved clear of the body", n, n2)
# which way the faces look: every panel must point away from the body
o = mesh("t", P, faces); fn = np.empty(len(faces) * 3); o.data.polygons.foreach_get("normal", fn); fn = fn.reshape(-1, 3); cen = P[np.array(faces)].mean(1); bpy.data.objects.remove(o)
for p in range(5):
    k = pan[:, 0] == p; ref = np.array((0, .012, 0)) if p < 3 else None
    d = cen[k] - ref if p < 3 else cen[k] - (np.array((.248 * (1 if p == 3 else -1), .035, 1.25)) + 0); d = d.copy()
    if p < 3: d[:, 2] = 0
    log("panel", p, "faces outward", round(float((np.einsum('ij,ij->i', fn[k], d) > 0).mean()), 2))

# ================================================================ drape
cache = os.path.join(OUT, f"jacket{TAG}_drape_{F}.npy")
if REUSE and os.path.exists(cache):
    Q = np.load(cache)
else:
    x = body.copy(); x.data = body.data.copy(); x.modifiers.clear(); s.collection.objects.link(x)
    bm = bmesh.new(); bm.from_mesh(x.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > 1.60 or v.co.z < .74 or abs(v.co.x) > .43], context='VERTS'); bm.to_mesh(x.data); bm.free()
    x.modifiers.new("D", 'DECIMATE').ratio = .45
    y = shell.copy(); y.data = shell.data.copy(); s.collection.objects.link(y)
    bm = bmesh.new(); bm.from_mesh(y.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < .70], context='VERTS'); bm.to_mesh(y.data); bm.free()
    ex = float(OPT.get("extra", 1)); R = P.copy(); torso = pid < 3
    zz = np.linspace(1.55, .75, 500); e = 1 + ex * (np.interp(zz, [.75, .90, .99, 1.03, 1.10, 1.20, 1.30, 1.55], [1.0, 1.02, 1.03, 1.12, 1.12, 1.07, 1.03, 1.0]) - 1)
    zn = 1.55 - np.concatenate(([0], np.cumsum((e[1:] + e[:-1]) / 2 * -np.diff(zz)))); R[torso, 2] = np.interp(P[torso, 2], zz[::-1], zn[::-1])
    sl = ~torso; sg = np.where(pid[sl] == 3, 1, -1); k = row[sl] / S; R[sl] += np.stack([sg * .13, 0 * k, -.20 + 0 * k], 1) * (float(OPT.get('sleeve', .035)) * ex * k)[:, None]
    R[sl, 2] += np.interp(ZA, zz[::-1], zn[::-1]) - ZA
    R[torso, 0] *= 1 + .05 * ex * ramp(P[torso, 2], 1.0, 1.08) * ramp(P[torso, 2], 1.25, 1.12)
    z = P[:, 2]; pin = np.where(torso, ramp(z, .925, .945) * ramp(z, 1.005, .985), 0)
    for g in (ids[0], ids[1]):
        pin[g[:, 0]] = np.maximum(pin[g[:, 0]], .5); pin[g[:, 1]] = np.maximum(pin[g[:, 1]], .3)
    pin[ids[2][0, (FC - 1) * F:(2 * HB - FC + 1) * F + 1]] = 1
    for g in (ids[3], ids[4]):
        pin[g[-1]] = 1; pin[g[-2]] = .6
    rng = np.random.default_rng(3); ph = rng.uniform(0, 6.28, 5)
    wob = sum(np.sin(P @ np.array(v) + a) for v, a in zip(((50, 20, 60), (-40, 35, 80), (25, -60, 45), (80, 30, -35), (-65, 45, 30)), ph)) / 3
    start = P.copy(); start[:, 1] += wob * .002 * (1 - pin); start, _ = clear(start, WORN, .006); start = on_top(start, .006)
    Q = drape(start, R, faces, pin, [x, y], int(OPT.get("frames", 36)), log, bend=float(OPT.get("bend", 20)), t0=T0); np.save(cache, Q)
    for q in (x, y):
        bpy.data.objects.remove(q)
mv = np.linalg.norm(Q - P, axis=1); log("moved by drape: mean", mv.mean().round(4), "max", mv.max().round(4))
high = mesh("JacketHigh", Q, faces)
if "shape" in A:
    high.data.materials.append(material("M_Cloth", (.80, .77, .70), .85)); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"JacketShape{TAG}.blend")); log("DONE"); sys.exit()

# ================================================================ game mesh: every F-th point of the drape, lightly smoothed
from mathutils.kdtree import KDTree
lids, _, lfaces, linfo, lpan = grid(1); lnb = neighbours(lfaces, len(linfo))
arm = np.isin(pid, (3, 4)); under = np.array([min(j, 2 * B * F - j) / F if a else 99 for j, a in zip(info[:, 2], arm)])
iron = np.where(arm, .55 * ramp(under, 6, 1), 0) + np.where(~arm & (row < B + 3), .5 * np.exp(-((P[:, 2] - ZA) / .03) ** 2 - ((np.abs(P[:, 0]) - .205) / .03) ** 2), 0)
edge = np.zeros(len(Q), bool)
for g in (ids[0], ids[1]):
    edge[g[:, 0]] = edge[g[-1]] = True
for g in (ids[2], ids[3], ids[4]):
    edge[g[-1]] = True
edge[ids[2][0, FC * F:(2 * HB - FC) * F + 1]] = True
Q = relax(Q, nb, 8 * F, np.where(edge, 0, iron))              # the underarm bunches up in the drape: iron it
Q = on_top(Q, .012)                                           # room for the lower lapel between the two fronts
high.data.vertices.foreach_set("co", Q.ravel()); high.data.update(); SM = relax(Q, nb, 2 * F, np.where(edge, 0, .5))
pick = np.empty(len(linfo), int)
for p in range(5):
    pick[lids[p]] = ids[p][::F, ::F]
V = SM[pick]; V, n = clear(V, WORN, .008); log("game-mesh points moved clear of the body", n); FIT = P[pick]
def normals(p, f):
    o = mesh("tmp", p, f); a = np.empty(len(p) * 3); o.data.vertices.foreach_get("normal", a); bpy.data.objects.remove(o); return a.reshape(-1, 3)
def unit(a): return a / np.linalg.norm(a, axis=-1, keepdims=True)
def soften(a, n=3):
    for _ in range(n):
        a = a.copy(); a[1:-1] = (a[:-2] + 2 * a[1:-1] + a[2:]) / 4
    return a
stop = int(np.argmin(np.abs(V[lids[0][:, 0], 2] - .945))); under_stop = int(np.argmin(np.abs(V[lids[1][:, 0], 2] - 1.20)))      # the lower lapel ends out of sight, just past the crossing
route = [int(lids[1][r, 0]) for r in range(under_stop, 0, -1)] + [int(lids[2][0, c]) for c in range(2 * HB - FC, FC - 1, -1)] + [int(lids[0][r, 0]) for r in range(1, stop + 1)]
V[route] = soften(V[route], 5); nr = normals(V, lfaces); E0 = V[route].copy()

# UV1: flat pattern pieces in metres. x runs to the right as seen from outside, y up from the hem or cuff
def arc(p, ax):
    d = np.cumsum(np.linalg.norm(np.diff(p, axis=ax), axis=2), ax); return np.concatenate((np.zeros_like(d[:1] if ax == 0 else d[:, :1]), d), ax)
flat, SIDE, TOPD, AROUND = {}, {}, {}, {}                      # per panel (rows, columns): position, distance to the side seam, to the top seam, and round the hem
for p in (2, 0, 1, 3, 4):
    g = FIT[lids[p]]; x, y = arc(g, 1), arc(g, 0); TOPD[p] = y; y = y[-1:] - y
    if p == 2:
        mid = x[:, HB:HB + 1]; x = x - mid; SIDE[p] = np.abs(mid) - np.abs(x); AROUND[p] = x; half = np.abs(mid)
    elif p < 2:
        sg = 1 if p == 0 else -1; q = g[..., 0] * sg; zero = np.array([[np.interp(0, q[r], x[r])] if q[r, 0] < 0 else [x[r, 0] - q[r, 0]] for r in range(T + 1)])
        SIDE[p] = x[:, -1:] - x; AROUND[p] = -(half + SIDE[p]) * sg; x = (x - soften(zero)) * sg
    else:
        mid = x[:, B:B + 1]; SIDE[p] = np.minimum(x, x[:, -1:] - x); AROUND[p] = 0 * x; x = (x - mid) * (1 if p == 3 else -1)
    flat[p] = np.stack([x, y], 2)

# ---------------------------------------------------------------- the lapel: a folded band along both front edges and round the neck, standing up behind it
tg = unit(np.gradient(E0, axis=0)); en = unit(soften(nr[route], 4)); en = unit(en - tg * (en * tg).sum(1, keepdims=True)); dr = np.cross(tg, en); dr *= np.sign(np.einsum('ij,ij->i', dr[:4], V[lids[1][under_stop:under_stop - 4:-1, 2]] - E0[:4]).sum())
neck = soften(ramp(E0[:, 2], 1.36, 1.50)[:, None], 4)[:, 0]; WD = .046
CLOTH = {q: BVHTree.FromPolygons([Vector(v) for v in V], [f for f, a in zip(lfaces, lpan) if a[0] in q]) for q in ((0,), (1,), (0, 1, 2))}
def lay(k, d, lift):
    """point d into the cloth from its edge (negative: past the edge, standing up round the neck), lifted off it"""
    if d >= 0:
        t = CLOTH[(0, 1, 2) if E0[k][2] > 1.34 else (1,) if k < len(route) // 2 else (0,)]; q, qn, _, _ = t.find_nearest(Vector(E0[k] + dr[k] * d)); return np.array(q) + (np.array(qn) * .4 + en[k] * .6) * lift
    up = unit(-dr[k] * (1 - .55 * neck[k]) + np.array((0, 0, .95)) * neck[k]); out = np.cross(up, tg[k]); out *= np.sign(out @ en[k]) or 1; return E0[k] - up * d + out * lift
LP = []
for k in range(len(route)):
    rise = .004 + .026 * neck[k]; low_ = WD - rise * .55; hid = ramp(E0[k][2], 1.25, 1.29) if k < len(route) // 2 else 1; tip = .2 if k in (0, len(route) - 1) else 1
    LP.append([lay(k, d, h * (tip * (.1 + .9 * hid) * (1 + 1.3 * neck[k]) if h > 0 else 1)) for d, h in ((low_, .0012), (low_ - .001, .0050), (low_ * .45, .0062), (-rise * .5, .0056), (-rise, .0040), (-rise, -.0012), (-rise * .35, -.0030), (low_ * .5, -.0042))])
LP = np.array(LP); fl, n = clear(LP.reshape(-1, 3), SKIN, .0035); LP = fl.reshape(LP.shape); K = LP.shape[1]; log("lapel points moved clear of the neck", n)
for k in range(K):
    LP[:, k] = soften(LP[:, k], 2)
et = KDTree(len(E0))
for i, p in enumerate(E0):
    et.insert(p, i)
et.balance()                                                  # tuck the cloth under the collar so it cannot show through
for i in np.unique(np.concatenate([lids[q].ravel() for q in (0, 1, 2)])):
    q, k, d = et.find(V[i]); V[i] -= nr[i] * .005 * neck[k] * float(ramp(d, .052, .034))

# ---------------------------------------------------------------- put the mesh together
verts = V.tolist(); quads = [list(f) for f in lfaces]; src = list(range(len(V))); att = []; flips = {0: False, 1: True, 2: False, 3: False, 4: True}
CP = relax(V, lnb, 4)
def corner(p, r, c): return (*flat[p][r, c], p, AROUND[p][r, c], SIDE[p][r, c], TOPD[p][r, c], *CP[lids[p][r, c]])
for p, r, c in lpan:
    q = [corner(p, r, c), corner(p, r + 1, c), corner(p, r + 1, c + 1), corner(p, r, c + 1)]; att.append(q[::-1] if flips[p] else q)
outer_n = len(lfaces)
def lining(p, rows, cols, inset, seen):
    """inside of the cloth: rows from the edge inwards, on the same texture as the outside"""
    g = lids[p]; prev = None
    for a, (r, d) in enumerate(zip(rows, inset)):
        cur = []
        for c in cols:
            i = int(g[r, c])
            if d and (i, a) not in seen:
                verts.append((V[i] - nr[i] * d).tolist()); src.append(i); seen[(i, a)] = len(verts) - 1
            cur.append(seen[(i, a)] if d else i)
        if prev is not None:
            for j in range(len(cols) - 1):
                q = [prev[j], cur[j], cur[j + 1], prev[j + 1]]; t = [corner(p, rows[a - 1], cols[j]), corner(p, r, cols[j]), corner(p, r, cols[j + 1]), corner(p, rows[a - 1], cols[j + 1])]
                quads.append(q[::-1] if flips[p] else q); att.append(t[::-1] if flips[p] else t)
        prev = cur
seen = {}
for p in (2, 0, 1):
    lining(p, [T, T, T - 1, T - 3, T - 5, T - 7, T - 9], list(range(lids[p].shape[1])), [0, .0035, .0045, .005, .005, .005, .005], seen)
for p in (3, 4):
    lining(p, [S, S, S - 1, S - 3, S - 5, S - 7], list(range(2 * B + 1)), [0, .004, .005, .005, .005, .004], {})
n0 = len(quads); base = len(verts); verts += LP.reshape(-1, 3).tolist(); src += np.repeat(route, K).tolist()
run = np.concatenate(([0], np.cumsum(np.linalg.norm(np.diff(E0, axis=0), axis=1)))); across = np.array([0, .004, .018, .036, .046, .052, .066, .096]); LEN = run[-1]
for k in range(len(route) - 1):
    for j in range(K - 1):
        quads.append([base + k * K + j, base + (k + 1) * K + j, base + (k + 1) * K + j + 1, base + k * K + j + 1])
        att.append([(run[a], across[b], 5, 0, across[b], 0, 0, 0, 0) for a, b in ((k, j), (k + 1, j), (k + 1, j + 1), (k, j + 1))])
att = np.array(att, float); lap = np.arange(len(att)) >= n0; va = np.array(verts); f_ = np.array(quads)[n0:]; fn = np.cross(va[f_[:, 2]] - va[f_[:, 0]], va[f_[:, 3]] - va[f_[:, 1]])
if (np.einsum('ij,ij->i', fn[2::K - 1], en[:-1]) < 0).mean() > .5:
    for i in range(n0, len(quads)):
        quads[i] = quads[i][::-1]; att[i] = att[i][::-1].copy()
# pack the pieces: back and fronts side by side, sleeves above, the lapel in two lengths on top
box = {p: (flat[p].reshape(-1, 2).min(0), flat[p].reshape(-1, 2).max(0)) for p in range(5)}; size = {p: b[1] - b[0] for p, b in box.items()}; gap = .012; off = {}; x = gap
for p in (1, 2, 0):
    off[p] = np.array((x, gap)) - box[p][0]; x += size[p][0] + gap
M = x; y = 2 * gap + max(size[p][1] for p in (0, 1, 2)); x = gap
for p in (4, 3):
    off[p] = np.array((x, y)) - box[p][0]; x += size[p][0] + gap
y2 = y + max(size[p][1] for p in (3, 4)) + gap; mid = len(route) // 2; M = max(M, x, y2 + 2 * across[-1] + 2 * gap, max(run[mid], LEN - run[mid]) + 2 * gap)
uv = np.empty(att.shape[:2] + (2,)); far = (np.arange(len(att)) - n0) // (K - 1) >= mid
for p in range(5):
    m = ~lap & (att[:, 0, 2] == p); uv[m] = att[m][..., :2] + off[p]
uv[lap & ~far] = att[lap & ~far][..., :2] + (gap, y2); uv[lap & far] = att[lap & far][..., :2] + (gap - run[mid], y2 + across[-1] + gap); uv /= M
log("pattern square", round(M, 3), "m, uv range", uv.min().round(3), uv.max().round(3)); ua = np.cross(uv[:outer_n, 2] - uv[:outer_n, 0], uv[:outer_n, 3] - uv[:outer_n, 1]); log("uv faces flipped", int((ua < 0).sum()), "of", outer_n)
old = bpy.data.objects.get("Jacket_Kaito")
if old:
    bpy.data.objects.remove(old)
low = mesh("Jacket_Kaito", va, quads); me = low.data; src = np.array(src); l1 = me.uv_layers.new(name="UV1_Skin"); l1.data.foreach_set("uv", uv.astype(np.float32).ravel()); log("game mesh:", len(verts), "points,", len(quads), "quads =", len(quads) * 2, "triangles")
log("lining faces facing out:", sum(Vector(nr[src[f.vertices[0]]]).dot(f.normal) > .3 for f in list(me.polygons)[outer_n:n0]), "of", n0 - outer_n)

# ================================================================ UV2 and weights copied from the body
bme = body.data; bco = coords(bme); vi = np.empty(len(bme.loops), int); bme.loops.foreach_get("vertex_index", vi)
b2 = np.empty(len(bme.loops) * 2); bme.uv_layers["UV2_Gradient"].data.foreach_get("uv", b2); BU = np.zeros(len(bco)); BU[vi] = b2.reshape(-1, 2)[:, 0]
LR = ("Left", "Right"); keep = ["Hips", "Spine", "Chest", "UpperChest"] + [a + b for b in ("Shoulder", "UpperArm", "UpperLeg") for a in LR]
to = {"Neck": "UpperChest", "Head": "UpperChest"} | {a + b: a + "UpperArm" for a in LR for b in ("LowerArm", "Hand")} | {a + "LowerLeg": a + "UpperLeg" for a in LR}
W = body_weights(body, keep, to); aw = W[:, [keep.index(a + "UpperArm") for a in LR]].sum(1); ok = W.sum(1) > .5
def kd(m):
    k = KDTree(int(m.sum()))
    for i in np.nonzero(m)[0]:
        k.insert(bco[i], int(i))
    k.balance(); return k
trees = {2: kd(ok & (bco[:, 2] > .70) & (aw < .6) & (np.abs(bco[:, 0]) < .30)), 3: kd(ok & (bco[:, 0] > .1) & (aw > .35)), 4: kd(ok & (bco[:, 0] < -.1) & (aw > .35))}
CW, CU = np.zeros((len(V), len(keep))), np.zeros(len(V))
for i in range(len(V)):
    near = trees[max(2, linfo[i, 0])].find_n(Vector(FIT[i]), 12); w = np.array([1 / (d + .01) for _, _, d in near]); j = [n for _, n, _ in near]; CW[i] = (W[j] * w[:, None]).sum(0) / w.sum(); CU[i] = (BU[j] * w).sum() / w.sum()
CW /= CW.sum(1, keepdims=True); tn = [g.name for g in trousers.vertex_groups]; tk = {**{n: n for n in keep}, "LeftLowerLeg": "LeftUpperLeg", "RightLowerLeg": "RightUpperLeg"}; TW = body_weights(trousers, keep, tk); tc_ = coords(trousers.data); tt = KDTree(len(tc_))
for i, p in enumerate(tc_):
    tt.insert(p, i)
tt.balance()
for i in np.nonzero((linfo[:, 0] < 3) & (FIT[:, 2] < .97))[0]:                # the skirt moves with the trousers under it
    near = tt.find_n(Vector(FIT[i]), 6); w = np.array([1 / (d + .004) for _, _, d in near]); a = float(ramp(FIT[i, 2], .97, .93)); CW[i] = CW[i] * (1 - a) + a * (TW[[n for _, n, _ in near]] * w[:, None]).sum(0) / w.sum()
CW = relax(CW, lnb, 10, .55 * np.where(FIT[:, 2] < .95, .5 * np.exp(-(FIT[:, 0] / .05) ** 2) + .15, 1))
for a in LR:                                                  # nothing above the belt follows a leg
    j = keep.index(a + "UpperLeg"); lost = CW[:, j] * ramp(FIT[:, 2], .84, .935); CW[:, j] -= lost; CW[:, 0] += lost
hold = (ramp(FIT[:, 2], .84, .935) * ramp(FIT[:, 2], 1.02, .98))[:, None]; hips = np.zeros((1, len(keep))); hips[0, 0] = 1; CW = CW * (1 - hold) + hips * hold      # the belt line stays on the hips, like the trousers
set_weights(low, CW[src], keep, rig)
vi = np.empty(len(me.loops), int); me.loops.foreach_get("vertex_index", vi); z = coords(me)[:, 2]
l2 = me.uv_layers.new(name="UV2_Gradient", do_init=False); l2.data.foreach_set("uv", np.stack([np.clip(CU[src], 0, 1)[vi], np.clip(z / 1.82, 0, 1)[vi]], 1).ravel()); me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True
# skin the jacket covers, away from its openings, so Unity can hide it
e1 = lids[1][:, 0]; rim = np.concatenate([V[lids[3][-1]], V[lids[4][-1]], V[lids[0][:, 0]], V[e1][V[e1][:, 2] > 1.2], V[lids[2][0, FC:2 * HB - FC + 1]]]); rt = KDTree(len(rim))
for i, p in enumerate(rim):
    rt.insert(p, i)
rt.balance(); whole = BVHTree.FromPolygons([Vector(v) for v in va], [list(q) for q in quads[:outer_n] + quads[n0:]]); bn = np.empty(len(bco) * 3); bme.vertices.foreach_get("normal", bn); bn = bn.reshape(-1, 3); cov = []
for i in np.nonzero((bco[:, 2] > .93) & (bco[:, 2] < 1.50) & (np.abs(bco[:, 0]) < .40))[0]:
    p = Vector(bco[i]); wrap = bco[i, 2] < 1.20 and bco[i, 1] < 0
    _, k, _ = et.find(p); into = float((bco[i] - E0[k]) @ dr[k]); far_in = into > .006 if neck[k] > .5 else rt.find(p)[2] > (.105 if aw[i] > .5 else .055)      # round the neck: everything on the cloth side of the edge
    if (far_in or wrap) and whole.ray_cast(p - Vector(bn[i]) * (.012 if bco[i, 2] > 1.40 else 0), Vector(bn[i]), .12)[0] is not None:
        cov.append(int(i))
g = body.vertex_groups.get("Under_Jacket") or body.vertex_groups.new(name="Under_Jacket"); g.remove(range(len(bco))); g.add(cov, 1, 'REPLACE'); log("body points covered", len(cov))

# ================================================================ bakes: every piece alone, so the two fronts never hit each other
SIZE, BK = 1024, 2048
def apart(name, p, f, who, uvs=None):
    n = normals(p, f); f = np.array(f); vs, fs, ns, k = [], [], [], 0
    for q in range(5):
        u, inv = np.unique(f[who == q], return_inverse=True); vs.append(p[u] + np.array((q * 2.0, 0, 0))); ns.append(n[u]); fs.append(inv.reshape(-1, 4) + k); k += len(u)
    o = mesh(name, np.concatenate(vs), np.concatenate(fs).tolist()); o.data.normals_split_custom_set_from_vertices(np.concatenate(ns).tolist())
    if uvs is not None:
        l = o.data.uv_layers.new(name="UV1_Skin"); l.data.foreach_set("uv", np.concatenate([uvs[who == q] for q in range(5)]).astype(np.float32).ravel())
    return o
hi_, lo_ = apart("HB", Q, faces, pan[:, 0]), apart("LB", V, lfaces, lpan[:, 0], uv[:outer_n]); bpy.data.objects.remove(high); nm, ao = bake_folds(lo_, hi_, BK)
bpy.data.objects.remove(hi_); bpy.data.objects.remove(lo_); log("baked", round(time.time() - T0), "s")

# ================================================================ paint
sel = np.concatenate((np.arange(outer_n), np.arange(n0, len(att)))); im, on, twice = raster(uv[sel], att[sel], BK); log("uv texels drawn twice", twice, "of", int(on.sum()), "- used", round(float(on.mean()), 2), round(time.time() - T0), "s")
X, Y, WHO, AR, SD, TP, PX, PY, PZ = np.moveaxis(im, 2, 0); WHO = np.round(WHO).astype(int); WHO[~on] = -1; torso, slv, lpl = (WHO >= 0) & (WHO < 3), (WHO == 3) | (WHO == 4), WHO == 5
ao = np.where(lpl | ~on, 1, ao); nm[lpl | ~on] = (0, 0, 1)
CON = os.path.join(HERE, "..", "..", "Concept", "Outfits"); wv = read_image(os.path.join(CON, "Pattern_Waves.png")); ch, cw = wv.shape[:2]; k = .56; up = Y / k + .036      # the trouser waves, a little over half size
pat = sample(wv, AR / k / .592 * cw, up / .240 * ch, True); ink = pat[..., 3] * torso * (up < .238); rgb = pat[..., :3] * ink[..., None]
navy = np.array((.122, .176, .361), np.float32); band = np.clip(slv * ramp(Y, .0365, .0355) + lpl, 0, 1); ink = np.maximum(ink, band); rgb = rgb * (1 - band[..., None]) + navy * band[..., None]
cr = read_image(os.path.join(CON, "Pattern_Crest_Wave.png")); ch = cr.shape[0]; crest = np.zeros((BK, BK), np.float32)
for p, at, r, turn in ((2, (0, 1.325), .088, math.pi), (0, (.118, 1.335), .027, .35)):
    c0 = V[lids[p]].reshape(-1, 3); c0 = c0[np.linalg.norm(c0[:, [0, 2]] - np.array(at), axis=1).argmin()]; ax = np.array((math.cos(turn), math.sin(turn)))
    u_, v_ = ((PX - at[0]) * ax[0] + (PY - c0[1]) * ax[1]) / (2 * r) + .5, (PZ - at[1]) / (2 * r) + .5; m = (WHO == p) & (u_ > 0) & (u_ < 1) & (v_ > 0) & (v_ < 1); c = sample(cr, u_ * ch - .5, v_ * ch - .5, False); a_ = c[..., 3] * m
    crest = np.maximum(crest, a_); ink = np.maximum(ink, a_); rgb = rgb * (1 - a_[..., None]) + c[..., :3] * a_[..., None]
rgb = rgb / np.maximum(ink, 1e-4)[..., None]
rng = np.random.default_rng(11); raw = rng.standard_normal((2, BK, BK)).astype(np.float32); thread = norm(blur(blur(raw[0], 10, 1), 2, 0)) + norm(blur(blur(raw[1], 10, 0), 2, 1))
soft = norm(blur(blur(rng.standard_normal((BK, BK)).astype(np.float32), 90, 0), 90, 1)); x, y, sd, tp, ar = (a * 1000 for a in (X, Y, SD, TP, AR))      # millimetres
st = dash(y, 7) * groove(sd - 5, 1.1) * (torso | slv) + dash(x, 7) * groove(tp - 5, 1.1) * (slv | (torso & (WHO != 2))) + dash(ar, 7) * groove(y - 14, 1.1) * torso
cord = dash(x, 9) * (groove(y - 18, 1.3) * slv + groove(y - 25, 1.3) * lpl); st = np.clip(st * (1 - crest), 0, 1)
seam = np.clip((groove(sd, 1.3) + groove(tp, 1.3)) * (torso | slv) + groove(y - 36, 1.4) * slv + .5 * groove(x, 1.2) * (WHO == 2) * (y > 40) * (1 - crest), 0, 1)
dent = np.clip(groove(sd - 5, 3) * (torso | slv) + groove(y - 14, 3) * torso + groove(y - 25, 3) * lpl + groove(y - 18, 3) * slv, 0, 1)
height = .045 * thread - 1.1 * seam + .55 * st + .8 * cord - .35 * dent + .9 * blur(blur(crest, 2, 0), 2, 1)
gy, gx = np.gradient(height.astype(np.float32)); gx[~on] = gy[~on] = 0; nm[..., 0] -= gx * 1.3; nm[..., 1] -= gy * 1.3; nm[..., 2] = np.clip(nm[..., 2], .2, 1); nm /= np.linalg.norm(nm, axis=2, keepdims=True)
ivory = np.array((.885, .858, .800), np.float32); col = np.ones((BK, BK, 3), np.float32) * ivory * (1 + .009 * thread + .012 * soft)[..., None]; col = col * (1 - ink[..., None]) + rgb * (1 + .045 * thread + .04 * soft)[..., None] * ink[..., None]
def shift(m, c):
    global col
    m = np.clip(m, 0, 1)[..., None]; col = col * (1 - m) + np.array(c, np.float32) * m
fold = np.clip((1 - ao) * 1.5 - .12, 0, 1); shift(.38 * fold * (1 - ink), (.60, .53, .47)); col *= (1 - .22 * fold * ink)[..., None]
shift(.45 * seam * (1 - ink), (.58, .53, .47)); col *= (1 - .35 * seam * ink)[..., None]; shift(.75 * st * (1 - ink), (.95, .93, .88)); shift(.6 * st * ink, (.50, .72, .86)); shift(.9 * cord, (.52, .74, .88))
sm = .20 + .02 * soft - .015 * thread + .05 * ink - .08 * fold; mask = np.stack([np.zeros_like(sm), ao, np.zeros_like(sm), np.clip(sm, .05, .5)], 2); col[~on] = ivory
finish_material(low, "Jacket_Kaito", col, nm, mask, BK, SIZE)
bpy.data.objects.remove(shell); s.frame_set(1); bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"Jacket{TAG}.blend")); log("DONE", round(time.time() - T0), "s")
