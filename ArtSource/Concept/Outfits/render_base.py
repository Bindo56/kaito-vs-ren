r"""Flat-shaded front and back views of the bare body, plus its outline measurements, as the base for the 2D outfit sheets.
Run: ArtSource\Blender\modular\run.ps1 ..\..\Concept\Outfits\render_base.py -Blend out\Skin.blend <out_dir> <kaito|ren>"""
import bpy, sys, os, json
import numpy as np
from mathutils import Vector
OUT, WHO = sys.argv[sys.argv.index("--") + 1:][:2]
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]
s.render.engine = 'BLENDER_EEVEE'; s.render.film_transparent = True; s.view_settings.view_transform = 'Standard'
s.render.resolution_x, s.render.resolution_y, s.render.resolution_percentage = 1100, 1900, 100       # 1 mm per pixel
for o in bpy.data.objects:
    o.hide_render = o.name.endswith("_Ren" if WHO == "kaito" else "_Kaito") or o.name == "Cornea"
def toon(m):
    nt = m.node_tree; p = nt.nodes["Principled BSDF"]; out = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
    n = lambda t: nt.nodes.new(t); d = n("ShaderNodeBsdfDiffuse"); r = n("ShaderNodeShaderToRGB"); c = n("ShaderNodeValToRGB")
    c.color_ramp.interpolation = 'CONSTANT'; e = c.color_ramp.elements
    e[0].position = 0; e[0].color = (.42, .36, .40, 1); e[1].position = .30; e[1].color = (.74, .69, .70, 1); k = e.new(.52); k.color = (1, 1, 1, 1)
    x = n("ShaderNodeMix"); x.data_type = 'RGBA'; x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1
    b = p.inputs["Base Color"]
    if b.is_linked: nt.links.new(b.links[0].from_socket, x.inputs["A"])
    else: x.inputs["A"].default_value = b.default_value
    nt.links.new(d.outputs[0], r.inputs[0]); nt.links.new(r.outputs[0], c.inputs[0]); nt.links.new(c.outputs[0], x.inputs["B"])
    em = n("ShaderNodeEmission"); nt.links.new(x.outputs["Result"], em.inputs[0]); a = p.inputs["Alpha"]
    if a.is_linked:
        t = n("ShaderNodeBsdfTransparent"); mx = n("ShaderNodeMixShader"); nt.links.new(a.links[0].from_socket, mx.inputs[0])
        nt.links.new(t.outputs[0], mx.inputs[1]); nt.links.new(em.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs[0])
    else: nt.links.new(em.outputs[0], out.inputs[0])
done = set()
for o in bpy.data.objects:
    for sl in getattr(o, "material_slots", []):
        if sl.material and sl.material.name not in done and "Principled BSDF" in sl.material.node_tree.nodes:
            done.add(sl.material.name); toon(sl.material)
ink = bpy.data.materials.new("Ink"); ink.use_nodes = True; ink.use_backface_culling = True; nt = ink.node_tree; nt.nodes.clear()
em = nt.nodes.new("ShaderNodeEmission"); em.inputs[0].default_value = (.012, .010, .016, 1); nt.links.new(em.outputs[0], nt.nodes.new("ShaderNodeOutputMaterial").inputs[0])
for n in ("Body", "Shorts"):
    o = bpy.data.objects[n]; o.data.materials.append(ink); m = o.modifiers.new("Ink", 'SOLIDIFY')
    m.thickness = .0022; m.offset = 1; m.use_flip_normals = True; m.material_offset = 1
w = bpy.data.worlds.new("W"); s.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.16, .16, .16, 1)
sun = bpy.data.lights.new("S", 'SUN'); sun.energy = 2.6; sun.use_shadow = False; so = bpy.data.objects.new("S", sun); s.collection.objects.link(so)
cd = bpy.data.cameras.new("C"); cd.type = 'ORTHO'; cd.ortho_scale = 1.9; c = bpy.data.objects.new("C", cd); s.collection.objects.link(c); s.camera = c
for tag, y in (("front", -6), ("back", 6)):
    c.location = (0, y, .9); c.rotation_euler = (Vector((0, 0, .9)) - c.location).to_track_quat('-Z', 'Y').to_euler()
    so.rotation_euler = Vector((.45 * (1 if y < 0 else -1), -y / 6, -.75)).to_track_quat('-Z', 'Y').to_euler()
    s.render.filepath = os.path.join(OUT, f"base_{WHO}_{tag}.png"); bpy.ops.render.render(write_still=True)
if WHO == "kaito":
    names = [g.name for g in body.vertex_groups]; J = {b.name: b.head_local for b in rig.data.bones}
    dom = [names[max(v.groups, key=lambda g: g.weight).group] for v in body.data.vertices]; co = np.array([v.co[:] for v in body.data.vertices])
    arm = np.array([d.startswith("Left") and any(k in d for k in ("Arm", "Hand", "Thumb", "Index", "Middle", "Ring", "Little")) for d in dom])
    rarm = np.array([d.startswith("Right") and any(k in d for k in ("Arm", "Hand", "Thumb", "Index", "Middle", "Ring", "Little")) for d in dom])
    trunk = ~arm & ~rarm; m = {"torso": [], "leg": [], "arm": [], "joints": {k: [round(v.x, 4), round(v.y, 4), round(v.z, 4)] for k, v in J.items()}}
    for z in np.arange(.01, 1.52, .01):
        q = co[trunk & (abs(co[:, 2] - z) < .006)]
        if len(q): m["torso"].append([round(float(z), 3), round(float(q[:, 0].max()), 4)])
        if z < .84:
            q = q[q[:, 0] > 0]; m["leg"].append([round(float(z), 3), round(float(q[:, 0].min()), 4), round(float(q[:, 0].max()), 4)])
    a, b, e = (np.array((J[k].x, J[k].z)) for k in ("LeftUpperArm", "LeftHand", "LeftMiddleDistal")); q = co[arm][:, [0, 2]]
    for p0, p1, n in ((a, b, "arm"), (b, b + (e - b) * 1.25, "hand")):
        L = np.linalg.norm(p1 - p0); d = (p1 - p0) / L; nn = np.array((-d[1], d[0])); t = (q - p0) @ d; u = (q - p0) @ nn
        for k in np.arange(0, L, .01):
            r = u[abs(t - k) < .006]
            if len(r): pt = p0 + d * k; m["arm"].append([n, *(round(float(x), 4) for x in (pt[0], pt[1], nn[0], nn[1], r.min(), r.max()))])
    json.dump(m, open(os.path.join(OUT, "measure.json"), "w"))
