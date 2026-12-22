"""Shared cloth tools for the clothing scripts: panels, fitting over the body, draping."""
import bpy, bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from common import *

def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def coords(me):
    a = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", a); return a.reshape(-1, 3)

def tree(*objs):
    v, f = [], []
    for o in objs:
        n = len(v); v += [x.co.copy() for x in o.data.vertices]; f += [[i + n for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(v, f)

def clear(p, bvh, gap, which=None):
    """push points that sit closer than `gap` to a surface out along it"""
    p = p.copy(); n = 0
    for i in range(len(p)) if which is None else np.nonzero(which)[0]:
        q, nr, _, _ = bvh.find_nearest(Vector(p[i])); d = (Vector(p[i]) - q).dot(nr)
        if d < gap:
            p[i] += np.array(nr) * (gap - d); n += 1
    return p, n

def mesh(name, p, f):
    me = bpy.data.meshes.new(name); me.from_pydata(np.asarray(p).tolist(), [], f); me.update()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); me.polygons.foreach_set("use_smooth", [True] * len(f)); return o

def neighbours(faces, n):
    ed = np.array(sorted({(min(a, b), max(a, b)) for f in faces for a, b in zip(f, f[1:] + f[:1])}))
    ia, ib = np.concatenate((ed[:, 0], ed[:, 1])), np.concatenate((ed[:, 1], ed[:, 0]))
    return ia, ib, np.maximum(np.bincount(ia, minlength=n), 1)

def relax(a, nb, rounds, amount=.5):
    """average with the neighbours; `amount` may be one value per point"""
    ia, ib, deg = nb; w = np.broadcast_to(np.asarray(amount, float), (len(a),))[:, None]
    for _ in range(rounds):
        a = a * (1 - w) + w * np.stack([np.bincount(ia, a[ib, k], len(a)) / deg for k in range(a.shape[1])], 1)
    return a

def drape(start, rest, faces, pin, colliders, frames, log, bend=15, t0=0):
    """cloth simulation from `start`, wanting the edge lengths of `rest`; returns the settled points"""
    import time
    s = bpy.context.scene; o = mesh("Drape", start, faces)
    o.shape_key_add(name="Basis"); k = o.shape_key_add(name="Rest"); k.data.foreach_set("co", rest.ravel()); k.value = 0
    g = o.vertex_groups.new(name="Pin")
    for i in np.nonzero(pin > .01)[0]:
        g.add([int(i)], float(pin[i]), 'REPLACE')
    m = o.modifiers.new("Cloth", 'CLOTH'); c = m.settings; c.quality = 8; c.mass = .35; c.air_damping = 2
    c.tension_stiffness = c.compression_stiffness = 25; c.shear_stiffness = 12; c.bending_model = 'ANGULAR'; c.bending_stiffness = bend
    c.tension_damping = c.compression_damping = 12; c.shear_damping = 10; c.bending_damping = .8
    c.vertex_group_mass = "Pin"; c.pin_stiffness = 1.0; c.rest_shape_key = k
    cc = m.collision_settings; cc.collision_quality = 3; cc.distance_min = .003; cc.use_self_collision = True; cc.self_distance_min = .0015
    for x in colliders:
        x.modifiers.new("C", 'COLLISION'); x.collision.thickness_outer = .005; x.collision.cloth_friction = 12
    s.frame_start, s.frame_end = 1, frames; m.point_cache.frame_start, m.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        s.frame_set(f)
        if f % 10 == 0:
            log("frame", f, round(time.time() - t0, 1), "s")
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); r = coords(e.to_mesh()); e.to_mesh_clear()
    s.frame_set(1); bpy.data.objects.remove(o); return r

# ---------------------------------------------------------------- weights
def body_weights(body, keep, to):
    """body weights as an array, with every bone folded into the ones in `keep`"""
    names = [g.name for g in body.vertex_groups]; W = np.zeros((len(body.data.vertices), len(keep)))
    for v in body.data.vertices:
        for g in v.groups:
            n = to.get(names[g.group], names[g.group])
            if n in keep:
                W[v.index, keep.index(n)] += g.weight
    return W
def set_weights(o, W, keep, rig):
    W = W.copy(); W[W < .01] = 0; o4 = np.sort(W, 1)[:, -4][:, None]; W[W < o4] = 0; W /= W.sum(1, keepdims=True)
    for k, n in enumerate(keep):
        g = o.vertex_groups.new(name=n)
        for i in np.nonzero(W[:, k])[0]:
            g.add([int(i)], float(W[i, k]), 'REPLACE')
    o.parent = rig; o.modifiers.new("Armature", 'ARMATURE').object = rig

# ---------------------------------------------------------------- texture work
def blur(a, n, ax):
    for _ in range(3):
        c = np.cumsum(np.concatenate((np.take(a, range(-n, 0), ax), a), ax), ax, dtype=np.float64)
        a = (np.take(c, range(n, c.shape[ax]), ax) - np.take(c, range(0, c.shape[ax] - n), ax)) / n
    return a.astype(np.float32)
def norm(a): return (a - a.mean()) / a.std()
def groove(d, w): return np.exp(-(d / w) ** 2)
def dash(t, p): return ramp(np.abs((t / p) % 1 - .5), .36, .28)

def raster(uv, attr, B, grow=16):
    """uv (quads, 4, 2) and attr (quads, 4, n) to images of size B, spread `grow` texels past the edges; also the count of texels drawn twice"""
    n = attr.shape[2]; img = np.zeros((B, B, n), np.float32); hit = np.zeros((B, B), np.uint8)
    for q in range(len(uv)):
        for t in ((0, 1, 2), (0, 2, 3)):
            p = uv[q, t] * B - .5; a = attr[q, t]; lo = np.maximum(np.floor(p.min(0)).astype(int), 0); hi = np.minimum(np.ceil(p.max(0)).astype(int) + 1, B)
            d = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (p[1, 1] - p[0, 1])
            if abs(d) < 1e-9:
                continue
            x, y = np.meshgrid(np.arange(lo[0], hi[0]) - p[0, 0], np.arange(lo[1], hi[1]) - p[0, 1])
            b = (x * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * y) / d; c = ((p[1, 0] - p[0, 0]) * y - x * (p[1, 1] - p[0, 1])) / d; m = (b >= 0) & (c >= 0) & (b + c <= 1)
            r = np.s_[lo[1]:hi[1], lo[0]:hi[0]]; hit[r] += m; v = a[0] + (a[1] - a[0]) * b[..., None] + (a[2] - a[0]) * c[..., None]; img[r][m] = v[m]
    twice = int((hit > 1).sum()); ix = np.where(hit > 0, np.arange(B * B).reshape(B, B), -1)
    for _ in range(grow):
        for ax, sh in ((0, 1), (0, -1), (1, 1), (1, -1)):
            ix = np.where(ix < 0, np.roll(ix, sh, ax), ix)
    return np.where((ix >= 0)[..., None], img.reshape(-1, n)[np.maximum(ix, 0)], 0), ix >= 0, twice

def bake_folds(low, high, B, extrude=.012, reach=.03):
    """tangent normals and occlusion of `high` on the UVs of `low`"""
    s = bpy.context.scene; s.render.engine = 'CYCLES'; s.cycles.use_denoising = False
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices(); s.cycles.device = 'GPU'
    was = {o: o.hide_render for o in bpy.data.objects if o.type == 'MESH' and o not in (low, high)}; res = []
    for o in was:
        o.hide_render = True
    for kind, samples in (('NORMAL', 4), ('EMIT', 12)):
        im = bpy.data.images.new(kind, B, B, float_buffer=True, alpha=False); im.colorspace_settings.name = 'Non-Color'
        for o in (low, high):
            m = bpy.data.materials.new("Bake"); m.use_nodes = True; nt = m.node_tree; t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; nt.nodes.active = t
            if kind == 'EMIT':
                a = nt.nodes.new("ShaderNodeAmbientOcclusion"); a.samples = 16; a.inputs["Distance"].default_value = .045; e = nt.nodes.new("ShaderNodeEmission")
                nt.links.new(a.outputs["AO"], e.inputs[0]); nt.links.new(e.outputs[0], nt.nodes["Material Output"].inputs[0])
            o.data.materials.clear(); o.data.materials.append(m)
        s.cycles.samples = samples; activate(low, high)
        kw = dict(type=kind, margin=16, margin_type='EXTEND', use_clear=True, use_selected_to_active=True, cage_extrusion=extrude, max_ray_distance=reach)
        bpy.ops.object.bake(**kw, **(dict(normal_space='TANGENT') if kind == 'NORMAL' else {}))
        a = np.empty(B * B * 4, np.float32); im.pixels.foreach_get(a); res.append(a.reshape(B, B, 4)[..., :3].copy()); bpy.data.images.remove(im)
    for o, h in was.items():
        o.hide_render = h
    s.render.engine = 'BLENDER_EEVEE'; return res[0] * 2 - 1, res[1][..., 0]

def read_image(path):
    im = bpy.data.images.load(path); w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); return a.reshape(h, w, 4)
def sample(px, u, v, wrap):
    """bilinear read at texel positions; rows are clamped, columns wrapped or clamped"""
    h, w = px.shape[:2]; v = np.clip(v, 0, h - 1.01); u = u % w if wrap else np.clip(u, 0, w - 1.01)
    i, j = np.floor(u).astype(int) % w, np.floor(v).astype(int); fu, fv = (u % 1)[..., None], (v % 1)[..., None]; i1 = (i + 1) % w
    return (px[j, i] * (1 - fu) + px[j, i1] * fu) * (1 - fv) + (px[j + 1, i] * (1 - fu) + px[j + 1, i1] * fu) * fv

def finish_material(o, name, color, nm, mask, B, SIZE):
    """scale to SIZE, save the three maps, and give `o` a material that uses them"""
    def shrink(a):
        q = B // SIZE; return a.reshape(SIZE, q, SIZE, q, -1).mean((1, 3))
    color, nm, mask = shrink(color), shrink(nm), shrink(mask); nm /= np.linalg.norm(nm, axis=2, keepdims=True); one = np.ones((SIZE, SIZE, 1), np.float32)
    tc = save_image(f"T_{name}_Color", np.concatenate((color, one), 2)); tn = save_image(f"T_{name}_Normal", np.concatenate((nm * .5 + .5, one), 2), 'Non-Color'); tm = save_image(f"T_{name}_Mask", mask, 'Non-Color')
    m = material(f"M_{name}", (.89, .86, .80), .8); o.data.materials.clear(); o.data.materials.append(m); nt = m.node_tree; p = nt.nodes["Principled BSDF"]
    def tex(im):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; u = nt.nodes.new("ShaderNodeUVMap"); u.uv_map = "UV1_Skin"; nt.links.new(u.outputs[0], t.inputs[0]); return t
    nt.links.new(tex(tc).outputs[0], p.inputs["Base Color"]); inv = nt.nodes.new("ShaderNodeMath"); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
    nt.links.new(tex(tm).outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], p.inputs["Roughness"])
    nn = nt.nodes.new("ShaderNodeNormalMap"); nn.uv_map = "UV1_Skin"; nt.links.new(tex(tn).outputs[0], nn.inputs["Color"]); nt.links.new(nn.outputs[0], p.inputs["Normal"]); p.inputs["Specular IOR Level"].default_value = .3
