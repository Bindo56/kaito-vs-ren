r"""Step 8: skin textures for the shared body on UV1.

Run: run.ps1 build_skin.py -Blend out\UV.blend <out_dir> <bake size> [reuse]     writes Skin.blend and textures\T_Skin_*.png
T_Skin_Color   skin tone, reddened joints, lips, stubble shadow, scalp shadow under the hair
T_Skin_Normal  muscle shape from BodyHigh.blend plus pores (OpenGL, the way Unity reads it)
T_Skin_Mask    R metallic (0), G ambient occlusion, B free, A smoothness: Unity's URP Lit packing
The raw passes are cached next to the .blend; "reuse" skips baking them and only redoes the colours.
"""
import bpy, sys, os, math
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *

A = sys.argv[sys.argv.index("--") + 1:]; OUT, N = A[0], int(A[1]); REUSE = "reuse" in A
log = logger(os.path.join(OUT, "skin_log.txt"))
import time; T0 = time.time()
s = bpy.context.scene; body = bpy.data.objects["Body"]; rig = bpy.data.objects["FighterRig"]
def ramp(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
co = np.empty(len(body.data.vertices) * 3); body.data.vertices.foreach_get("co", co); co = co.reshape(-1, 3)

def lip_mask(x, y, z, soft=.0012):
    ax = np.abs(x)
    top = 1.5702 + .0085 * np.clip(1 - (ax / .0262) ** 2, 0, 1) ** .8 - .0013 * np.exp(-(x / .003) ** 2)
    bot = 1.5702 - .0104 * np.clip(1 - (ax / .0245) ** 2, 0, 1) ** .7
    return ramp(top - z, -soft, soft) * ramp(z - bot, -soft, soft) * ramp(ax, .0262, .0235) * (y < -.085)

# ================================================================ bake materials
def bake_mat(build):
    m = bpy.data.materials.new("Bake"); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    n = lambda t, **k: _node(nt, t, k)
    out = n("ShaderNodeOutputMaterial"); build(nt, n, out)
    t = n("ShaderNodeTexImage"); t.name = "TARGET"; nt.nodes.active = t; return m
def _node(nt, t, k):
    x = nt.nodes.new(t)
    for a, b in k.items():
        setattr(x, a, b)
    return x
def noise(nt, n, scale, detail=3, vec=None):
    x = n("ShaderNodeTexNoise"); x.inputs["Scale"].default_value = scale; x.inputs["Detail"].default_value = detail
    nt.links.new(vec or n("ShaderNodeNewGeometry").outputs["Position"], x.inputs["Vector"]); return x.outputs["Fac"]
def voro(nt, n, scale, feature='F1', out="Distance"):
    x = n("ShaderNodeTexVoronoi", feature=feature); x.inputs["Scale"].default_value = scale
    nt.links.new(n("ShaderNodeNewGeometry").outputs["Position"], x.inputs["Vector"]); return x.outputs[out]
def emit(nt, n, out, *chan):
    c = n("ShaderNodeCombineXYZ"); e = n("ShaderNodeEmission")
    for i, x in enumerate(chan):
        nt.links.new(x, c.inputs[i])
    nt.links.new(c.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], out.inputs[0])
def m_pos(nt, n, out):
    a = n("ShaderNodeVectorMath", operation='ADD'); a.inputs[1].default_value = (1, 1, 1); e = n("ShaderNodeEmission")
    nt.links.new(n("ShaderNodeNewGeometry").outputs["Position"], a.inputs[0]); nt.links.new(a.outputs[0], e.inputs[0]); nt.links.new(e.outputs[0], out.inputs[0])
def m_noise(nt, n, out): emit(nt, n, out, noise(nt, n, 9), noise(nt, n, 45, 4), noise(nt, n, 420, 3))
def m_cells(nt, n, out): emit(nt, n, out, voro(nt, n, 850), voro(nt, n, 26), noise(nt, n, 1500, 1))
def m_ao(nt, n, out):
    ao = []
    for d in (.22, .018):
        x = n("ShaderNodeAmbientOcclusion", samples=16); x.inputs["Distance"].default_value = d; ao.append(x.outputs["AO"])
    emit(nt, n, out, *ao, n("ShaderNodeNewGeometry").outputs["Pointiness"])
def m_bump(nt, n, out):
    """pores, fine crossing lines, a little unevenness; upright wrinkles on the lips"""
    def bump(h, dist, strength, prev=None):
        b = n("ShaderNodeBump"); b.inputs["Distance"].default_value = dist; b.inputs["Strength"].default_value = strength
        nt.links.new(h, b.inputs["Height"])
        if prev:
            nt.links.new(prev, b.inputs["Normal"])
        return b.outputs["Normal"]
    k = bump(noise(nt, n, 70, 3), .0012, .5)
    k = bump(voro(nt, n, 850, 'F1'), .00016, 1, k)
    k = bump(noise(nt, n, 520, 3), .00028, 1, k)
    sc = n("ShaderNodeVectorMath", operation='MULTIPLY'); sc.inputs[1].default_value = (900, 120, 160)
    nt.links.new(n("ShaderNodeNewGeometry").outputs["Position"], sc.inputs[0]); w = noise(nt, n, 1, 2, sc.outputs[0])
    mu = n("ShaderNodeMath", operation='MULTIPLY'); at = n("ShaderNodeAttribute", attribute_name="Lips")
    nt.links.new(w, mu.inputs[0]); nt.links.new(at.outputs["Fac"], mu.inputs[1])
    k = bump(mu.outputs[0], .0005, 1, k)
    p = n("ShaderNodeBsdfDiffuse"); nt.links.new(k, p.inputs["Normal"]); nt.links.new(p.outputs[0], out.inputs[0])

def bake(name, build, kind, samples, high=None, N=N):
    path = os.path.join(OUT, f"skin_{name}_{N}.npy")
    if REUSE and os.path.exists(path):
        return np.load(path)
    im = bpy.data.images.new(name, N, N, float_buffer=True, alpha=False); im.colorspace_settings.name = 'Non-Color'
    m = bake_mat(build); m.node_tree.nodes["TARGET"].image = im
    body.data.materials[0] = m
    s.cycles.samples = samples
    kw = dict(type=kind, margin=16, margin_type='EXTEND', use_clear=True)
    if high:
        high.data.materials.clear(); high.data.materials.append(bake_mat(build)); high.hide_render = False
        activate(body, high); kw |= dict(use_selected_to_active=True, cage_extrusion=.006, max_ray_distance=.014)
    else:
        activate(body)
    if kind == 'NORMAL':
        kw |= dict(normal_space='TANGENT')
    bpy.ops.object.bake(**kw)
    if high:
        high.hide_render = True
    a = np.empty(N * N * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(N, N, 4)[..., :3].copy()
    bpy.data.images.remove(im); np.save(path, a); log(name, "baked", round(time.time() - T0), "s"); return a

skin = body.data.materials[0]
lips = body.data.attributes.new("Lips", 'FLOAT', 'POINT'); lips.data.foreach_set("value", lip_mask(*co.T).astype(np.float32))
hidden = {o: o.hide_render for o in bpy.data.objects}
for o in bpy.data.objects:
    o.hide_render = o.type == 'MESH' and o not in (body, bpy.data.objects["Eyeballs"])
s.render.engine = 'CYCLES'; s.cycles.use_denoising = False
pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
s.cycles.device = 'GPU'
with bpy.data.libraries.load(os.path.join(OUT, "BodyHigh.blend")) as (a, b):
    b.objects = ["Body"]
high = b.objects[0]; s.collection.objects.link(high); high.name = "High"; high.parent = None; high.modifiers.clear(); high.hide_render = True
high.data.polygons.foreach_set("use_smooth", [True] * len(high.data.polygons))
P = bake("pos", m_pos, 'EMIT', 1) - 1
NO = bake("noise", m_noise, 'EMIT', 4); CE = bake("cells", m_cells, 'EMIT', 4); AO = bake("ao", m_ao, 'EMIT', 4, N=min(N, 2048))     # soft shadows: 2K is enough
if len(AO) < N:
    AO = AO.repeat(N // len(AO), 0).repeat(N // len(AO), 1); AO = (AO + np.roll(AO, 1, 0) + np.roll(AO, 1, 1) + np.roll(AO, (1, 1), (0, 1))) / 4
NL = bake("nlow", m_bump, 'NORMAL', 4); NH = bake("nhigh", m_bump, 'NORMAL', 4, high)
bpy.data.objects.remove(high)
for o, h in hidden.items():
    o.hide_render = h
body.data.attributes.remove(body.data.attributes["Lips"])

# ================================================================ normal: dense body below the neck, own shape above it
x, y, z = P[..., 0], P[..., 1], P[..., 2]; ax = np.abs(x)
keep = 1 - np.maximum(ramp(z, 1.32, 1.36) * ramp(ax, .21, .17), ramp(z, 1.44, 1.47))
nl, nh = NL * 2 - 1, NH * 2 - 1
bad = (np.linalg.norm(nh, axis=2) < .8) | (nh[..., 2] < .25)                       # ray missed or hit a neighbour finger
log("dense-body texels rejected", round(float((bad & (keep > .5)).mean()), 4))
keep = (keep * ~bad)[..., None].astype(np.float32); nh[..., :2] *= 1.35             # a trained fighter: push the muscle lines a little
nm = nl * (1 - keep) + nh * keep; nm /= np.linalg.norm(nm, axis=2, keepdims=True) + 1e-9

# ================================================================ colour (sRGB values)
J = {b.name: np.array(b.head_local) for b in rig.data.bones}
def blob(c, r):
    c = np.asarray(c, float); r = np.asarray(r, float) * np.ones(3)
    return np.exp(-(((ax - abs(c[0])) / r[0]) ** 2 + ((y - c[1]) / r[1]) ** 2 + ((z - c[2]) / r[2]) ** 2))
n1, n2, n3 = (np.clip((NO[..., i] - .5) * 2.4, -1, 1) for i in range(3)); pore, mole, grain = CE[..., 0], CE[..., 1], CE[..., 2] - .5
point = AO[..., 2]; log('pointiness 2/50/98%', np.percentile(point[::8, ::8], (2, 50, 98)).round(3))
ao, cav = AO[..., 0], np.clip((1 - AO[..., 1]) * 1.6, 0, 1)
col = np.ones((N, N, 3), np.float32) * np.array((.795, .610, .500), np.float32)
def shift(mask, rgb):
    global col
    m = np.clip(mask, 0, 1)[..., None].astype(np.float32); col = col * (1 - m) + np.array(rgb, np.float32) * m
red = .16 * n2 + .10 * n1
red += .20 * blob((.047, -.085, 1.603), .022) + .45 * blob((0, -.140, 1.610), (.013, .02, .014)) + .30 * blob((.017, -.118, 1.604), .009)
red += .50 * ramp(ax, .072, .080) * ramp(z, 1.585, 1.60) * ramp(z, 1.66, 1.65)      # ears
red += .20 * blob((0, -.12, 1.545), .016)
E_, K_, H_ = J["LeftLowerArm"], J["LeftLowerLeg"], J["LeftHand"]
red += .40 * blob((E_[0], E_[1] + .04, E_[2]), .035) + .35 * blob((K_[0], K_[1] - .05, K_[2]), (.05, .04, .05))
red += .22 * ramp(z, H_[2] + .02, H_[2] - .06) * (ax > .36) + .30 * ramp(z, .03, .008) + .22 * blob((K_[0], -.10, .03), (.08, .06, .04))
red += .14 * ramp(z, 1.22, 1.36) * ramp(z, 1.56, 1.46)                                       # sun on the shoulders
shift(np.clip(red, 0, .8), (.770, .455, .375)); shift(np.clip(-red, 0, .3), (.810, .680, .540))
col *= (1 + .045 * n1 + .030 * n3 + .02 * grain)[..., None]
shift(.22 * blob((.031, -.10, 1.634), (.017, .03, .010)), (.56, .40, .39))          # under the eyes
shift(.55 * cav, (.52, .275, .205))
fz = ramp(z, 1.50, 1.53)
dip = np.clip((.5 - point) * 9, -1, 1) * (1 - fz)                                    # valleys between muscles warmer and darker, ridges lighter
shift(.38 * np.clip(dip, 0, 1), (.60, .37, .275)); shift(.16 * np.clip(-dip, 0, 1), (.87, .715, .60))
shift(.80 * ramp(.0125 - np.sqrt((ax - .104) ** 2 + (z - 1.277) ** 2) + .0012 * n3, -.002, .002) * (y < -.03), (.60, .385, .320))
# beard shadow: moustache, chin, jaw up to the sideburns
line = np.interp(y, [-.13, -.10, -.075, -.03, -.005], [1.590, 1.583, 1.572, 1.588, 1.610])
beard = ramp(line - z, -.004, .008) * ramp(z, 1.505, 1.530) * ramp(y, .012, -.008) * (1 - lip_mask(x, y, z, .0025))
beard *= 1 - .6 * blob((.014, -.12, 1.556), (.006, .03, .004))
speck = np.clip(1.15 - pore * 1.5, 0, 1)
shift(beard * (.13 + .22 * speck), (.40, .36, .36))
L = lip_mask(x, y, z); shift(L * (.62 + .08 * n3), (.665, .385, .345))
# scalp: dark roots under both hairstyles, following the hairline used for the cards
C = np.array((0, -.015, 1.655), np.float32)
d = P - C; az = np.degrees(np.arctan2(ax, -d[..., 1])); el = np.degrees(np.arctan2(d[..., 2], np.hypot(d[..., 0], d[..., 1])))
hl = np.interp(az, [0, 25, 45, 58, 70, 80, 100, 115, 135, 180], [33, 34, 30, 22, 0, 6, 9, -8, -28, -40])
scalp = ramp(el - hl + 1.5 * n3, -2.5, 3.5) * fz * (ax < .079)
shift(scalp * (.62 + .25 * speck), (.20, .160, .140))
spot = ramp(mole, .055, .035) * (n1 > .15) * (1 - scalp) * (1 - L); shift(.5 * spot, (.42, .26, .20))   # a few moles
col *= (1 - .10 * (1 - ao))[..., None]

# ================================================================ smoothness and occlusion
sm = .44 + .05 * n2 + .05 * n3 - .10 * np.clip(.5 - pore, 0, .5)
sm += .14 * blob((0, -.11, 1.70), (.035, .05, .025)) + .15 * blob((0, -.135, 1.62), (.012, .03, .02)) + .20 * L
sm += .06 * ramp(z, 1.05, 1.25) * ramp(z, 1.56, 1.46) - .20 * cav - .18 * scalp - .08 * beard
# the armpit is matte: with the arm up it is seen edge on, and shiny skin there mirrors the whole bright sky
A_ = J["LeftUpperArm"]; pit = np.clip(1.7 * blob((A_[0] - .005, A_[1] + .01, A_[2] - .095), (.075, .075, .085)), 0, 1)
sm *= 1 - pit
mask = np.stack([np.zeros_like(sm), ao, np.zeros_like(sm), np.clip(sm, .1 * (1 - pit), .8)], 2)
SIZE = 1024                                                 # final texture size; baked larger and averaged down so it stays clean
def shrink(a):
    k = N // SIZE; return a.reshape(SIZE, k, SIZE, k, -1).mean((1, 3)) if k > 1 else a
col, nm, mask = shrink(col), shrink(nm), shrink(mask); N = SIZE
nm /= np.linalg.norm(nm, axis=2, keepdims=True) + 1e-9
one = np.ones((N, N, 1), np.float32)
tc = save_image("T_Skin_Color", np.concatenate((col, one), 2)); tn = save_image("T_Skin_Normal", np.concatenate((nm * .5 + .5, one), 2), 'Non-Color')
tm = save_image("T_Skin_Mask", mask, 'Non-Color'); log("textures", round(time.time() - T0), "s")

# colour jump across every UV cut, in 0-255 steps
me = body.data; uv = np.empty(len(me.loops) * 2); me.uv_layers["UV1_Skin"].data.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
side = {}
for p in me.polygons:
    for a, b in zip(p.loop_indices, list(p.loop_indices[1:]) + [p.loop_indices[0]]):
        i, j = me.loops[a].vertex_index, me.loops[b].vertex_index
        side.setdefault((min(i, j), max(i, j)), []).append((uv[a] + uv[b]) / 2 if True else 0)
cut = np.array([v for v in side.values() if len(v) == 2 and np.abs(v[0] - v[1]).max() > 1e-4])
px = np.clip((cut * N).astype(int), 0, N - 1); q = col[px[..., 1], px[..., 0]] * 255; jump = np.abs(q[:, 0] - q[:, 1]).max(1)
log("seam points", len(jump), "colour jump mean", round(float(jump.mean()), 1), "95%", round(float(np.percentile(jump, 95)), 1), "max", round(float(jump.max()), 1))

# ================================================================ material
m = skin; me.materials[0] = m; nt = m.node_tree; p = nt.nodes["Principled BSDF"]
def tex(im):
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; u = nt.nodes.new("ShaderNodeUVMap"); u.uv_map = "UV1_Skin"
    nt.links.new(u.outputs[0], t.inputs[0]); return t
nt.links.new(tex(tc).outputs[0], p.inputs["Base Color"]); t = tex(tm)
inv = nt.nodes.new("ShaderNodeMath"); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
nt.links.new(t.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], p.inputs["Roughness"])
nn = nt.nodes.new("ShaderNodeNormalMap"); nn.uv_map = "UV1_Skin"; nt.links.new(tex(tn).outputs[0], nn.inputs["Color"]); nt.links.new(nn.outputs[0], p.inputs["Normal"])
p.inputs["Specular IOR Level"].default_value = .4
p.inputs["Subsurface Weight"].default_value = .12; p.inputs["Subsurface Radius"].default_value = (1, .35, .2); p.inputs["Subsurface Scale"].default_value = .006
s.render.engine = 'BLENDER_EEVEE'
bpy.data.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "Skin.blend"))
log("DONE", round(time.time() - T0), "s")
