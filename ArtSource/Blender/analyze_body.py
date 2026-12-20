"""Slice the anatomy body horizontally and print x-clusters per height, to locate joints.
Run: blender -b --factory-startup -P analyze_body.py -- <fbx> <out_txt>"""
import bpy, sys
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=argv[0])
o = [x for x in bpy.data.objects if x.type == 'MESH'][0]
vs = [o.matrix_world @ v.co for v in o.data.vertices]
zmin = min(v.z for v in vs); zmax = max(v.z for v in vs)
S = 1.75 / (zmax - zmin)
vs = [Vector((v.x * S, v.y * S, (v.z - zmin) * S)) for v in vs]
lines = [f"scale {S:.5f} zmin {zmin:.4f}"]
step = 0.02
z = 0.0
while z < 1.76:
    sl = sorted([v for v in vs if z <= v.z < z + step], key=lambda v: v.x)
    clusters, cur = [], []
    for v in sl:
        if cur and v.x - cur[-1].x > 0.012:
            clusters.append(cur); cur = []
        cur.append(v)
    if cur: clusters.append(cur)
    desc = []
    for c in clusters:
        if len(c) < 4: continue
        xs = [v.x for v in c]; ys = [v.y for v in c]
        desc.append(f"[x {min(xs):+.3f}..{max(xs):+.3f} c{sum(xs)/len(xs):+.3f} | y {min(ys):+.3f}..{max(ys):+.3f}]")
    lines.append(f"z {z:.2f}: " + " ".join(desc))
    z += step
open(argv[1], "w").write("\n".join(lines))
