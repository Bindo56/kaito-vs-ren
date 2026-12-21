"""Shared helpers for the modular fighter scripts."""
import bpy, os, sys, traceback
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = os.path.join(HERE, "textures")

def logger(path):
    f = open(path, "w")
    def log(*a):
        f.write(" ".join(map(str, a)) + "\n"); f.flush()
    sys.excepthook = lambda t, v, tb: log("".join(traceback.format_exception(t, v, tb)))
    return log

def save_image(name, rgba, colorspace='sRGB'):
    """rgba: float array (rows bottom-up, cols, 4), values as displayed; returns the image loaded from disk"""
    os.makedirs(TEX, exist_ok=True)
    h, w = rgba.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.alpha_mode = 'CHANNEL_PACKED'
    im.pixels.foreach_set(np.clip(rgba, 0, 1).astype(np.float32).ravel())
    path = os.path.join(TEX, name + ".png")
    im.filepath_raw = path; im.file_format = 'PNG'; im.save()
    bpy.data.images.remove(im)
    im = bpy.data.images.load(path); im.name = name; im.alpha_mode = 'CHANNEL_PACKED'
    im.colorspace_settings.name = colorspace
    im.filepath = bpy.path.relpath(path) if bpy.data.filepath else path
    return im

def material(name, rgb=(0.8, 0.8, 0.8), rough=0.5, image=None, use_alpha=False, alpha=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = (*rgb, 1)
    nt = m.node_tree; p = nt.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = (*rgb, 1); p.inputs["Roughness"].default_value = rough
    p.inputs["Alpha"].default_value = alpha
    if image:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = image
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
        mix.inputs["Factor"].default_value = 1; mix.inputs["B"].default_value = (*rgb, 1)
        nt.links.new(t.outputs["Color"], mix.inputs["A"]); nt.links.new(mix.outputs["Result"], p.inputs["Base Color"])
        if use_alpha:
            nt.links.new(t.outputs["Alpha"], p.inputs["Alpha"])
    return m

def bind(o, rig, bone="Head"):
    """rigid skin to one bone of the shared skeleton"""
    g = o.vertex_groups.get(bone) or o.vertex_groups.new(name=bone)
    g.add(range(len(o.data.vertices)), 1.0, 'REPLACE')
    o.parent = rig
    if not any(m.type == 'ARMATURE' for m in o.modifiers):
        o.modifiers.new("Armature", 'ARMATURE').object = rig

def activate(o, *others):
    bpy.ops.object.select_all(action='DESELECT')
    for x in (o,) + others:
        x.select_set(True)
    bpy.context.view_layer.objects.active = o
