"""Step 7: UV1 for the skin texture and UV2 for body colour effects, on every mesh.

Run: run.ps1 build_uv.py -Blend out\Hair.blend <out_dir>   writes UV.blend
UV1_Skin      body cut into head, torso front/back, arms, hands, legs, feet and packed into one 0-1 square.
UV2_Gradient  no seams: V runs 0 at the soles to 1 at the top of the hair, U runs 0 at the chest to 1 at the
              furthest fingertip/toe. Sampling a ramp with V sweeps feet to head, with U it spreads from the core.
"""
import bpy, bmesh, sys, os, heapq, math
import numpy as np
from collections import Counter
from mathutils import Vector
from mathutils.kdtree import KDTree
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *

OUT = sys.argv[sys.argv.index("--") + 1:][0]
log = logger(os.path.join(OUT, "uv_log.txt"))
rig = bpy.data.objects["FighterRig"]; body = bpy.data.objects["Body"]
UV1, UV2, HEIGHT = "UV1_Skin", "UV2_Gradient", 1.82

# ================================================================ UV1: label the body faces
bm = bmesh.new(); bm.from_mesh(body.data); bm.faces.ensure_lookup_table(); bm.normal_update()
lay = bm.loops.layers.uv.active
names = [g.name for g in body.vertex_groups]; dl = bm.verts.layers.deform.active
J = {b.name: b.head_local.copy() for b in rig.data.bones}
def group(n):
    s = n[0] if n.startswith(("Left", "Right")) else ""
    m = n.replace("Left", "").replace("Right", "")
    if m in ("UpperLeg", "LowerLeg"): return s + "leg"
    if m in ("Foot", "Toes"): return s + "foot"
    if m in ("UpperArm", "LowerArm"): return s + "arm"
    if m.startswith(("Hand", "Thumb", "Index", "Middle", "Ring", "Little")): return s + "hand"
    return "torso"
lab = []
for f in bm.faces:
    if all(l[lay].uv.length_squared > 1e-9 for l in f.loops):
        lab.append("head"); continue                          # the head came with its own unwrap
    w = Counter()
    for v in f.verts:
        for k, x in v[dl].items():
            w[group(names[k])] += x
    lab.append(w.most_common(1)[0][0])
nrm = [f.normal.copy() for f in bm.faces]
nb = [[g.index for e in f.edges for g in e.link_faces if g is not f] for f in bm.faces]
for _ in range(6):                                            # smooth normals so the front/back lines run clean
    nrm = [sum((nrm[j] for j in nb[i]), nrm[i] * 1.0).normalized() for i in range(len(nrm))]
for f in bm.faces:
    i = f.index; c = f.calc_center_median(); L = lab[i]
    if L == "torso":
        lab[i] = "torsoF" if c.y < .012 else "torsoB"
    elif L.endswith("hand"):
        lab[i] += "P" if nrm[i].x * (1 if L[0] == "L" else -1) < 0 else "D"
    elif L.endswith("foot"):
        lab[i] += "S" if nrm[i].z < -.45 else "T"
def smooth_labels(rounds):
    for _ in range(rounds):
        new = list(lab)
        for i in range(len(lab)):
            if lab[i] == "head":
                continue
            c = Counter(lab[j] for j in nb[i] if lab[j] != "head"); c[lab[i]] += 1.01
            new[i] = c.most_common(1)[0][0]
        lab[:] = new
smooth_labels(8)
for _ in range(4):                                            # fold stray specks into the part around them
    seen = [False] * len(lab)
    for i in range(len(lab)):
        if seen[i] or lab[i] == "head":
            continue
        comp, st = [], [i]; seen[i] = True
        while st:
            q = st.pop(); comp.append(q)
            for j in nb[q]:
                if not seen[j] and lab[j] == lab[i]:
                    seen[j] = True; st.append(j)
        if len(comp) < 150:
            around = Counter(lab[j] for q in comp for j in nb[q] if lab[j] not in (lab[i], "head"))
            if around:
                to = around.most_common(1)[0][0]
                for q in comp:
                    lab[q] = to
log("parts", dict(Counter(lab)))

def inner_angle(c, L):
    """angle around the limb, 0 on the side that faces the body"""
    s = "Left" if L[0] == "L" else "Right"; sg = 1 if L[0] == "L" else -1
    if L.endswith("arm"):
        a, b, d = J[s + "UpperArm"], J[s + "LowerArm"], J[s + "Hand"]; inn = Vector((-sg, .25, -.25))
    else:
        a, b, d = J[s + "UpperLeg"], J[s + "LowerLeg"], J[s + "Foot"]; inn = Vector((-sg, .35, 0))
    p, q = (a, b) if (c - b).dot(d - a) < 0 else (b, d)
    ax = (q - p).normalized(); r = c - p; r -= ax * r.dot(ax)
    e1 = (inn - ax * inn.dot(ax)).normalized(); e2 = ax.cross(e1)
    return math.atan2(r.dot(e2), r.dot(e1))
ang = {f.index: inner_angle(f.calc_center_median(), lab[f.index]) for f in bm.faces if lab[f.index].endswith(("arm", "leg"))}
for e in bm.edges:
    e.seam = False
    if len(e.link_faces) == 2:
        i, j = (f.index for f in e.link_faces)
        if lab[i] != lab[j]:
            e.seam = True
        elif i in ang and (ang[i] < 0) != (ang[j] < 0) and abs(ang[i]) < 1.57:
            e.seam = True
for f in list(bm.faces) * 2:                                  # trim saw teeth: a triangle with two cut edges moves across the cut
    cut = [e for e in f.edges if e.seam]
    if len(f.edges) != 3 or len(cut) != 2 or any(len(e.link_faces) != 2 for e in f.edges):
        continue
    tip = next(v for v in cut[0].verts if v in cut[1].verts)
    if sum(e.seam for e in tip.link_edges) != 2 or "head" in (lab[g.index] for e in f.edges for g in e.link_faces):
        continue                                              # leave corners where three parts meet
    for e in f.edges:
        e.seam = not e.seam
def islands():
    isl = [-1] * len(bm.faces); n = 0
    for f in bm.faces:
        if isl[f.index] >= 0:
            continue
        st = [f]; isl[f.index] = n
        while st:
            for e in st.pop().edges:
                if not e.seam:
                    for g in e.link_faces:
                        if isl[g.index] < 0:
                            isl[g.index] = n; st.append(g)
        n += 1
    return isl, Counter(isl)
for _ in range(6):                                            # join slivers cut off by the seams to the part beside them
    isl, size = islands(); small = {k for k, c in size.items() if c < 60}
    side = {}
    for e in bm.edges:
        if e.seam and len(e.link_faces) == 2 and all(lab[f.index] != "head" for f in e.link_faces):
            a, b = (isl[f.index] for f in e.link_faces)
            for x, y in ((a, b), (b, a)):
                if x in small and x != y:
                    side.setdefault(x, {}).setdefault(y, []).append(e)
    if not side:
        break
    for x, opts in side.items():
        for e in max(opts.values(), key=len):
            e.seam = False
isl, size = islands(); log("islands", len(size), "smallest", min(size.values()))
for f in bm.faces:
    f.select_set(lab[f.index] != "head")
bm.to_mesh(body.data); bm.free()
body.data.uv_layers.active.name = UV1

# ---------------------------------------------------------------- unwrap, scale, pack
is_head = np.array([l == "head" for l in lab])
activate(body)
bpy.context.scene.tool_settings.use_uv_select_sync = True
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_mode(type='FACE')
bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=.002)
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.average_islands_scale()
bpy.ops.object.mode_set(mode='OBJECT')
ltot = np.empty(len(body.data.polygons), int); body.data.polygons.foreach_get("loop_total", ltot)
loop_head = np.repeat(is_head, ltot)
def get(o, name):
    a = np.empty(len(o.data.loops) * 2); o.data.uv_layers[name].data.foreach_get("uv", a); return a.reshape(-1, 2)
uv = get(body, UV1); uv[loop_head] *= 1.75                    # the face gets more texture than the body
body.data.uv_layers[UV1].data.foreach_set("uv", uv.ravel())
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.pack_islands(margin=.004, rotate=True, shape_method='CONCAVE')
bpy.ops.uv.select_overlap()
bpy.ops.object.mode_set(mode='OBJECT')

def report(o):
    """texture stretch per triangle: 1 = no stretch; plus how much of the square is used"""
    me = o.data; me.calc_loop_triangles(); n = len(me.loop_triangles)
    lt = np.empty(n * 3, int); me.loop_triangles.foreach_get("loops", lt); lt = lt.reshape(-1, 3)
    vt = np.empty(n * 3, int); me.loop_triangles.foreach_get("vertices", vt); vt = vt.reshape(-1, 3)
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    P, Q = co[vt], get(o, UV1)[lt]
    a, b = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]
    la = np.linalg.norm(a, axis=1) + 1e-12; x = (a * b).sum(1) / la
    h = np.linalg.norm(np.cross(a, b), axis=1) / la + 1e-12
    M = np.stack([np.stack([1 / la, -x / (la * h)], 1), np.stack([0 * h, 1 / h], 1)], 1)
    T = np.stack([Q[:, 1] - Q[:, 0], Q[:, 2] - Q[:, 0]], 2) @ M
    s = np.linalg.svd(T, compute_uv=False); area = la * h / 2; ok = area > 1e-9
    r = s[ok, 0] / np.maximum(s[ok, 1], 1e-9); order = np.argsort(r); cw = np.cumsum(area[ok][order]) / area[ok].sum()
    used = np.abs(np.linalg.det(T) * area).sum()
    q = get(o, UV1)
    log(o.name, "stretch by area: median", round(r[order][np.searchsorted(cw, .5)], 2), "95%", round(r[order][np.searchsorted(cw, .95)], 2),
        "| square used", round(used, 2), "| range", q.min(0).round(3), q.max(0).round(3), "| flipped tris", int((np.linalg.det(T[ok]) < 0).sum()), "| collapsed tris", int((np.abs(np.linalg.det(T[ok])) < 1e-4).sum()))
report(body)

# exact overlap test: rasterise every triangle and count pixels claimed twice
def overlap(o, n=2048):
    me = o.data; me.calc_loop_triangles(); q = get(o, UV1) * n; hit = np.zeros((n, n), np.uint8)
    for t in me.loop_triangles:
        A, B, C = q[t.loops[0]], q[t.loops[1]], q[t.loops[2]]
        x0, y0 = np.floor(np.minimum(np.minimum(A, B), C)).astype(int); x1, y1 = np.ceil(np.maximum(np.maximum(A, B), C)).astype(int)
        d = (B[0] - A[0]) * (C[1] - A[1]) - (B[1] - A[1]) * (C[0] - A[0])
        if abs(d) < 1e-6:
            continue
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        u = ((X - A[0]) * (C[1] - A[1]) - (Y - A[1]) * (C[0] - A[0])) / d
        v = ((B[0] - A[0]) * (Y - A[1]) - (B[1] - A[1]) * (X - A[0])) / d
        m = (u > 1e-4) & (v > 1e-4) & (u + v < 1 - 1e-4)
        ys, xs = Y[m].astype(int), X[m].astype(int); ok = (xs >= 0) & (ys >= 0) & (xs < n) & (ys < n)
        hit[ys[ok], xs[ok]] += 1
    log(o.name, "pixels used", int((hit > 0).sum()), "overlapping", int((hit > 1).sum()))
    return hit
hit = overlap(body)

# ================================================================ shorts UV1: front and back
sh = bpy.data.objects["Shorts"]
activate(sh); bm = bmesh.new(); bm.from_mesh(sh.data); bm.normal_update()
if not bm.loops.layers.uv:
    bm.loops.layers.uv.new(UV1)
for e in bm.edges:
    if len(e.link_faces) == 2:
        a, b = (f.calc_center_median() for f in e.link_faces)
        e.seam = (a.y < .012) != (b.y < .012) or e.calc_face_angle(0) > 1.0 or (a.x < 0) != (b.x < 0) and a.z < .80
bm.to_mesh(sh.data); bm.free(); sh.data.uv_layers.active.name = UV1
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=.004); bpy.ops.uv.average_islands_scale()
bpy.ops.uv.pack_islands(margin=.006, rotate=True)
bpy.ops.object.mode_set(mode='OBJECT'); report(sh)

# ================================================================ UV2
me = body.data; nv = len(me.vertices)
co = np.empty(nv * 3); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
ed = np.empty(len(me.edges) * 2, int); me.edges.foreach_get("vertices", ed); ed = ed.reshape(-1, 2)
ln = np.linalg.norm(co[ed[:, 0]] - co[ed[:, 1]], axis=1); adj = [[] for _ in range(nv)]
for (a, b), l in zip(ed, ln):
    adj[a].append((b, l)); adj[b].append((a, l))
core = Vector((0, 0, 1.25)); dist = np.full(nv, 1e9); heap = []
for i in np.nonzero((np.abs(co[:, 0]) < .03) & (np.abs(co[:, 2] - 1.25) < .03))[0]:       # sternum and spine
    dist[i] = 0; heap.append((0.0, int(i)))
heapq.heapify(heap)
while heap:                                                   # distance walked along the skin
    d, i = heapq.heappop(heap)
    if d > dist[i]:
        continue
    for j, l in adj[i]:
        if d + l < dist[j]:
            dist[j] = d + l; heapq.heappush(heap, (d + l, j))
a, b = np.concatenate((ed[:, 0], ed[:, 1])), np.concatenate((ed[:, 1], ed[:, 0])); deg = np.bincount(a, minlength=nv)
for _ in range(150):
    dist = .5 * dist + .5 * np.bincount(a, dist[b], nv) / deg
U = (dist - dist.min()) / (dist.max() - dist.min())
kd = KDTree(nv)
for i in range(nv):
    kd.insert(co[i], i)
kd.balance()
done = set()
for o in [o for o in bpy.data.objects if o.type == 'MESH']:
    if o.data in done:
        continue
    done.add(o.data); m = o.data
    m.uv_layers[0].name = UV1
    while len(m.uv_layers) > 1:
        m.uv_layers.remove(m.uv_layers[-1])
    l = m.uv_layers.new(name=UV2, do_init=False)
    if o is body:
        pu, z = U, co[:, 2]
    else:
        pu, z = np.empty(len(m.vertices)), np.empty(len(m.vertices))
        for v in m.vertices:
            near = kd.find_n(v.co, 4); w = [1 / (d + .002) for _, _, d in near]
            pu[v.index] = sum(U[i] * x for (_, i, _), x in zip(near, w)) / sum(w); z[v.index] = v.co.z
    vi = np.empty(len(m.loops), int); m.loops.foreach_get("vertex_index", vi)
    l.data.foreach_set("uv", np.stack([np.clip(pu, 0, 1)[vi], np.clip(z / HEIGHT, 0, 1)[vi]], 1).ravel())
    m.uv_layers.active_index = 0; m.uv_layers[0].active_render = True
    q = get(o, UV2)
    log(o.name, [x.name for x in m.uv_layers], "U", q[:, 0].min().round(2), q[:, 0].max().round(2), "V", q[:, 1].min().round(3), q[:, 1].max().round(3))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "UV.blend"))
with open(os.path.join(OUT, "uv1_layout.pgm"), "wb") as fh:    # grey = used, white = overlapping
    fh.write(b"P5 1024 1024 255\n" + (np.clip(hit[::-1][::2, ::2], 0, 2) * 110).astype(np.uint8).tobytes())
log("DONE")
