r"""UV checks of the opened .blend: checker on UV1, UV1 layout, and the two UV2 sweeps at several moments.
Run: run.ps1 preview_uv.py -Blend out\UV.blend <out_dir> <map|v|u>"""
import bpy, sys, os
import numpy as np
MODE = sys.argv[sys.argv.index("--") + 2]; sys.argv = sys.argv[:sys.argv.index("--") + 2] + ["uvcheck"]
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "preview.py")).read()
exec(src[:src.index('if TAG in ("kaito"')])                   # lights, camera and the shot() helper
s.render.resolution_percentage = 65
for o in bpy.data.objects:
    if o.name.endswith("_Ren"):
        o.hide_render = True
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
def swap(build):
    for o in meshes:
        if o.name.startswith(("Hair", "Brows", "Cornea")) and build is checker:
            continue
        for i, sl in enumerate(o.material_slots):
            base = sl.material
            sl.link = 'OBJECT'; sl.material = build(o, base)
def checker(o, base):
    m = bpy.data.materials.new("chk"); m.use_nodes = True; n = m.node_tree; p = n.nodes["Principled BSDF"]
    u = n.nodes.new("ShaderNodeUVMap"); u.uv_map = "UV1_Skin"; c = n.nodes.new("ShaderNodeTexChecker")
    c.inputs["Scale"].default_value = 90; c.inputs["Color1"].default_value = (.75, .72, .68, 1); c.inputs["Color2"].default_value = (.12, .20, .32, 1)
    n.links.new(u.outputs[0], c.inputs[0]); n.links.new(c.outputs[0], p.inputs["Base Color"]); return m
orig = {o.name: [(s_.link, s_.material) for s_ in o.material_slots] for o in meshes}
def restore():
    for o in meshes:
        for s_, (l, m) in zip(o.material_slots, orig[o.name]):
            s_.link = l; s_.material = m
if MODE == "map":
    swap(checker)
    shot("front", (0, -6, .9), (0, 0, .88), 1.9); shot("back", (3, 5, 1.2), (0, 0, .88), 1.9); shot("head", (1.6, -2.5, 1.68), (0, -.02, 1.62), .4)
    restore()
def sweep(axis, at):
    def b(o, base):
        m = base.copy(); n = m.node_tree; p = n.nodes["Principled BSDF"]
        u = n.nodes.new("ShaderNodeUVMap"); u.uv_map = "UV2_Gradient"; s_ = n.nodes.new("ShaderNodeSeparateXYZ")
        r = n.nodes.new("ShaderNodeValToRGB"); e = r.color_ramp.elements
        e[0].position = max(0, at - .22); e[0].color = (0, .05, .25, 1); e[1].position = min(1, at + .012); e[1].color = (0, 0, 0, 1)
        k = e.new(max(.001, at - .01)); k.color = (.25, .9, 2.2, 1)
        n.links.new(u.outputs[0], s_.inputs[0]); n.links.new(s_.outputs[axis], r.inputs[0])
        n.links.new(r.outputs[0], p.inputs["Emission Color"]); p.inputs["Emission Strength"].default_value = 1.6
        return m
    return b
for axis, tag in ((1, "v"), (0, "u")):
    if tag != MODE:
        continue
    for i, at in enumerate((.15, .45, .72, .95) if axis else (.12, .35, .6, .85)):
        swap(sweep(axis, at)); shot(f"{tag}{i}", (2.2, -5.6, 1.1), (0, 0, .9), 1.95); restore()
