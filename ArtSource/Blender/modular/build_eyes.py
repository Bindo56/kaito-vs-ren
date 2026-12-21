"""Step 3: eyes. One shared eyeball and one clear cornea, plus the iris lens in blue (Kaito) and red (Ren).

Run: run.ps1 build_eyes.py -Blend out\Head.blend <out_dir>   writes Eyes.blend
"""
import bpy, bmesh, sys, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *

OUT = sys.argv[sys.argv.index("--") + 1:][0]
log = logger(os.path.join(OUT, "eyes_log.txt"))
rig = bpy.data.objects["FighterRig"]

# ---------------------------------------------------------------- iris textures
def iris(name, dark, mid, light):
    n = 512
    y, x = np.mgrid[0:n, 0:n]; x = (x + .5) / n * 2 - 1; y = (y + .5) / n * 2 - 1
    r = np.hypot(x, y); a = np.arctan2(y, x)
    rng = np.random.default_rng(3)
    fib = np.zeros_like(r)
    for k in range(60):                                       # radial fibres, slightly bent
        f = rng.integers(18, 130); ph = rng.uniform(0, 6.28)
        fib += np.sin(a * f + ph + r * rng.uniform(-3, 3)) * rng.uniform(.3, 1)
    fib = np.clip(fib / 9 + .5, 0, 1)
    collar = np.exp(-((r - .46 - .02 * np.sin(a * 23)) / .07) ** 2)
    t = np.clip(.25 + .55 * fib + .35 * collar, 0, 1)[..., None]
    dark, mid, light = map(np.array, (dark, mid, light))
    c = np.where(t < .5, dark + (mid - dark) * t * 2, mid + (light - mid) * (t - .5) * 2)
    c = c * (1 - .85 * np.clip((r - .80) / .17, 0, 1) ** 1.5)[..., None]      # dark limbal ring
    c = c * np.clip((r - .33) / .05, 0, 1)[..., None] + .004                  # pupil
    return save_image(name, np.dstack([c, np.ones((n, n))]))
IMG = {"Kaito": iris("T_Iris_Blue", (.02, .08, .24), (.06, .27, .62), (.38, .70, .92)),
       "Ren": iris("T_Iris_Red", (.16, .01, .01), (.50, .035, .03), (.86, .26, .12))}

# ---------------------------------------------------------------- split the eyeball: white part and clear cornea
sclera_mat = bpy.data.materials["Sclera"]
cornea_mat = material("Cornea", (1, 1, 1), 0.02, alpha=0.06)
cornea_mat.surface_render_method = 'BLENDED'
irises, balls, corneas = [], [], []
for s in "LR":
    ir, ball = bpy.data.objects[f"Iris.{s}"], bpy.data.objects[f"Eyeball.{s}"]
    ic = np.array([v.co for v in ir.data.vertices]); c = (ic.min(0) + ic.max(0)) / 2
    R = (ic[:, 0].max() - ic[:, 0].min()) / 2
    uv = ir.data.uv_layers.active.data
    for l in ir.data.loops:
        p = ir.data.vertices[l.vertex_index].co
        uv[l.index].uv = (.5 + (p.x - c[0]) / R * .5, .5 + (p.z - c[2]) / R * .5)
    # the lens has an open pupil: close it with a disc that samples the black centre of the texture
    rr = np.hypot(ic[:, 0] - c[0], ic[:, 2] - c[2]); inner = rr.min()
    y = ic[rr < inner * 1.4, 1].min() - .0001
    bm = bmesh.new(); bm.from_mesh(ir.data); lay = bm.loops.layers.uv.active
    ring = [bm.verts.new((c[0] + np.cos(q) * inner * 1.35, y, c[2] + np.sin(q) * inner * 1.35)) for q in np.linspace(0, 2 * np.pi, 24, endpoint=False)]
    mid = bm.verts.new((c[0], y, c[2]))
    for i in range(24):
        f = bm.faces.new((mid, ring[i], ring[(i + 1) % 24])); f.normal_update()
        if f.normal.y > 0:
            f.normal_flip()
        for lp in f.loops:
            lp[lay].uv = (.5, .5)
    bm.to_mesh(ir.data); bm.free(); log(s, "pupil radius", round(inner / R, 2))
    ymid = np.mean([v.co.y for v in ball.data.vertices])
    cor = ball.copy(); cor.data = ball.data.copy(); bpy.context.scene.collection.objects.link(cor)
    for o, keep in ((ball, False), (cor, True)):
        bm = bmesh.new(); bm.from_mesh(o.data)
        def front(f):
            q = f.calc_center_median()
            return q.y < ymid and min(np.hypot(v.co.x - c[0], v.co.z - c[2]) for v in f.verts) < R * .985
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if front(f) != keep], context='FACES')
        bm.to_mesh(o.data); bm.free()
    cor.data.materials.clear(); cor.data.materials.append(cornea_mat)
    irises.append(ir); balls.append(ball); corneas.append(cor)
    log(s, "white starts at", round(min(np.hypot(v.co.x - c[0], v.co.z - c[2]) for v in ball.data.vertices if v.co.y < ymid) / R, 3), "of the lens radius")
    log(s, "iris centre", c.round(4), "radius", round(R, 4))
def join(objs, name):
    activate(*objs); bpy.ops.object.join()
    o = bpy.context.active_object; o.name = o.data.name = name
    return o
join(balls, "Eyeballs"); join(corneas, "Cornea")
k = join(irises, "Iris_Kaito")
r = k.copy(); r.data = k.data; r.name = "Iris_Ren"; bpy.context.scene.collection.objects.link(r)   # same mesh, own material
k.data.name = "Iris"
for o, who in ((k, "Kaito"), (r, "Ren")):
    m = material(f"Iris_{who}", (1, 1, 1), 0.35, IMG[who])
    m.node_tree.nodes["Principled BSDF"].inputs["Coat Weight"].default_value = 1       # wet highlight
    m.node_tree.nodes["Principled BSDF"].inputs["Coat Roughness"].default_value = .03
    o.material_slots[0].link = 'OBJECT'; o.material_slots[0].material = m
for m in list(bpy.data.materials):
    if not m.users:
        bpy.data.materials.remove(m)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Eyes.blend"))
log("objects", [o.name for o in bpy.data.objects]); log("DONE")
