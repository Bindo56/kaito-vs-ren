"""Import an FBX/OBJ, report objects + bounds, render front/side workbench previews.
Run: blender -b --factory-startup -P inspect_model.py -- <model> <out_dir> <tag>"""
import bpy, sys, os, json
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
src, out, tag = argv[0], argv[1], argv[2]
os.makedirs(out, exist_ok=True)
import traceback
sys.excepthook = lambda t, v, tb: open(os.path.join(out, f'{tag}_error.txt'), 'w').write(''.join(traceback.format_exception(t, v, tb)))
bpy.ops.wm.read_factory_settings(use_empty=True)
if src.lower().endswith(".fbx"):
    bpy.ops.import_scene.fbx(filepath=src)
else:
    bpy.ops.wm.obj_import(filepath=src)
info = []
lo, hi = Vector((1e9,) * 3), Vector((-1e9,) * 3)
for o in bpy.data.objects:
    e = {"name": o.name, "type": o.type}
    if o.type == 'MESH':
        e.update(verts=len(o.data.vertices), faces=len(o.data.polygons),
                 mats=[m.name for m in o.data.materials if m], uv=len(o.data.uv_layers))
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    if o.type == 'ARMATURE':
        e["bones"] = len(o.data.bones)
    info.append(e)
info.append({"bounds_min": list(lo), "bounds_max": list(hi), "images": [i.name for i in bpy.data.images]})
with open(os.path.join(out, f"{tag}_info.json"), "w") as f:
    json.dump(info, f, indent=1)
s = bpy.context.scene
s.render.engine = 'BLENDER_WORKBENCH'
s.display.shading.light = 'STUDIO'; s.display.shading.show_cavity = True
s.display.shading.color_type = 'TEXTURE'
s.render.resolution_x, s.render.resolution_y = 800, 1000
c = (lo + hi) / 2; size = max(hi - lo)
cd = bpy.data.cameras.new("C"); cd.type = 'ORTHO'; cd.ortho_scale = size * 1.1
cam = bpy.data.objects.new("C", cd); s.collection.objects.link(cam); s.camera = cam
for v, d in {"front": Vector((0, -1, 0)), "side": Vector((1, 0, 0)), "top": Vector((0, 0, 1))}.items():
    cam.location = c + d * size * 3
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    s.render.filepath = os.path.join(out, f"{tag}_{v}.png")
    bpy.ops.render.render(write_still=True)
