import math
"""Texture pass: UV-unwrap a built fighter, give its materials procedural detail,
bake BaseColor / Normal / AO atlases in Cycles, collapse to one material, re-export FBX.

Run:  blender -b <out>/<Name>.blend -P bake_textures.py -- <variant> <out_dir> <fbx_dir> [res]
"""
import bpy, sys, os, traceback

argv = sys.argv[sys.argv.index("--") + 1:]
VARIANT, OUT, FBX_DIR = argv[0], argv[1], argv[2]
RES = int(argv[3]) if len(argv) > 3 else 2048
NAME = VARIANT.capitalize()
TEX_DIR = os.path.join(FBX_DIR, "Textures")
os.makedirs(TEX_DIR, exist_ok=True)

def _hook(t, v, tb):
    with open(os.path.join(OUT, f"{VARIANT}_bake_error.txt"), "w") as f:
        traceback.print_exception(t, v, tb, file=f)
sys.excepthook = _hook

scene = bpy.context.scene
mesh = bpy.data.objects[f"{NAME}_Mesh"]
rig = bpy.data.objects[NAME]

# ------------------------------------------------------------ UVs
bpy.ops.object.select_all(action='DESELECT')
mesh.select_set(True)
bpy.context.view_layer.objects.active = mesh
# unwrap a smoothed copy of the shape so cloth folds don't shatter the UVs into tiny islands,
# then put the real positions back
import bmesh, array
co_saved = array.array('f', [0.0]) * (len(mesh.data.vertices) * 3)
mesh.data.vertices.foreach_get("co", co_saved)
bm = bmesh.new(); bm.from_mesh(mesh.data)
for _ in range(25):
    bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
bm.to_mesh(mesh.data); bm.free()
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.003, area_weight=0.0, scale_to_bounds=False)
bpy.ops.uv.average_islands_scale()
bpy.ops.uv.pack_islands(margin=0.003, rotate=True)
bpy.ops.object.mode_set(mode='OBJECT')
mesh.data.vertices.foreach_set("co", co_saved)
mesh.data.update()

# ------------------------------------------------------------ procedural detail per material
def kind(mat_name):
    n = mat_name.lower()
    for k in ("skin", "gi", "trim", "belt", "band", "hair", "glove", "sclera", "lip", "eye"):
        if n.endswith("_" + k):
            return k
    return "other"

# ------------------------------------------------------------ embroidered designs (original emblems)
ACCENT = {"kaito": (0.07, 0.11, 0.30, 1), "ren": (0.80, 0.58, 0.16, 1)}

def gi_designs(nodes, links, V, mathn, col_out, height):
    """Chest emblem, large back emblem and a scallop-wave band at the trouser cuffs, in the accent colour.
    Object space: Z up, front = -Y, character's left = +X."""
    sep = nodes.new("ShaderNodeSeparateXYZ"); links.new(V, sep.inputs["Vector"])
    X, Y, Z = sep.outputs["X"], sep.outputs["Y"], sep.outputs["Z"]
    def band(val, lo, hi):
        return mathn('MULTIPLY', mathn('GREATER_THAN', val, lo), mathn('LESS_THAN', val, hi))
    def dist2(cx, cz):
        dx = mathn('SUBTRACT', X, cx); dz = mathn('SUBTRACT', Z, cz)
        return mathn('SQRT', mathn('ADD', mathn('MULTIPLY', dx, dx), mathn('MULTIPLY', dz, dz))), dx, dz
    def emblem(cx, cz, R, side):
        d, dx, dz = dist2(cx, cz)
        facing = mathn('LESS_THAN', Y, -0.04) if side < 0 else mathn('GREATER_THAN', Y, 0.04)
        ring = mathn('MAXIMUM', band(d, R * 0.90, R), band(d, R * 0.80, R * 0.84))
        inner = mathn('LESS_THAN', d, R * 0.74)
        if VARIANT == "ren":
            # rising-sun rays: alternating wedges around a small disc
            ang = mathn('ARCTAN2', dz, dx)
            rays = mathn('GREATER_THAN', mathn('SINE', mathn('MULTIPLY', ang, 12.0)), 0.35)
            core = mathn('LESS_THAN', d, R * 0.22)
            motif = mathn('MAXIMUM', mathn('MULTIPLY', rays, mathn('GREATER_THAN', d, R * 0.30)), core)
        else:
            # three stacked waves
            wv = mathn('SUBTRACT', dz, mathn('MULTIPLY', mathn('SINE', mathn('MULTIPLY', dx, 6.2832 / (R * 0.9))), R * 0.10))
            fr = mathn('FRACT', mathn('DIVIDE', mathn('ADD', wv, R), R * 0.42))
            motif = mathn('LESS_THAN', fr, 0.28)
        return mathn('MULTIPLY', mathn('MAXIMUM', ring, mathn('MULTIPLY', motif, inner)), facing)
    chest = emblem(0.150, 1.255, 0.048, -1)
    back = emblem(0.0, 1.24, 0.115, +1)
    # trouser cuffs: two stitched border lines with a row of scallop waves between (z 0.13-0.21)
    lines = mathn('MAXIMUM', band(Z, 0.128, 0.133), band(Z, 0.207, 0.212))
    u = mathn('ADD', X, mathn('MULTIPLY', Y, 0.8))
    fu = mathn('MULTIPLY', mathn('SUBTRACT', mathn('FRACT', mathn('DIVIDE', u, 0.034)), 0.5), 0.034)
    dzr = mathn('SUBTRACT', Z, 0.140)
    dr = mathn('SQRT', mathn('ADD', mathn('MULTIPLY', fu, fu), mathn('MULTIPLY', dzr, dzr)))
    arcs = mathn('MULTIPLY', mathn('LESS_THAN', mathn('FRACT', mathn('DIVIDE', dr, 0.0085)), 0.32),
                 mathn('MULTIPLY', mathn('LESS_THAN', dr, 0.060), band(Z, 0.140, 0.204)))
    cuff = mathn('MAXIMUM', lines, arcs)
    m = mathn('MAXIMUM', mathn('MAXIMUM', chest, back), cuff)
    mix = nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MIX'
    links.new(m, mix.inputs["Factor"]); links.new(col_out, mix.inputs["A"])
    mix.inputs["B"].default_value = ACCENT.get(VARIANT, (0.1, 0.1, 0.1, 1))
    # embroidery sits slightly raised
    return mix.outputs["Result"], mathn('ADD', height, mathn('MULTIPLY', m, 0.5))

def build(mat):
    k = kind(mat.name)
    nt = mat.node_tree
    nodes, links = nt.nodes, nt.links
    bsdf = nodes["Principled BSDF"]
    base = tuple(bsdf.inputs["Base Color"].default_value)
    tc = nodes.new("ShaderNodeTexCoord")
    # colour variation
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = {"skin": 18.0, "hair": 60.0, "gi": 22.0, "trim": 22.0}.get(k, 9.0)
    noise.inputs["Detail"].default_value = 6.0
    links.new(tc.outputs["Object"], noise.inputs["Vector"])
    ramp = nodes.new("ShaderNodeValToRGB")
    dark = {"skin": 0.88, "gi": 0.965, "trim": 0.92, "hair": 0.6}.get(k, 0.85)
    ramp.color_ramp.elements[0].color = (base[0] * dark, base[1] * dark * 0.97, base[2] * dark * 0.95, 1)
    ramp.color_ramp.elements[1].color = (min(1, base[0] * 1.06), min(1, base[1] * 1.04), min(1, base[2] * 1.03), 1)
    links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    col_out = ramp.outputs["Color"]
    height = None
    if k in ("gi", "trim", "belt", "band", "glove"):
        V = tc.outputs["Object"]
        def mathn(op, a_, b_=None, c_=None):
            m_ = nodes.new("ShaderNodeMath"); m_.operation = op
            for i_, x_ in enumerate((a_, b_, c_)):
                if x_ is None: continue
                if isinstance(x_, (int, float)): m_.inputs[i_].default_value = x_
                else: links.new(x_, m_.inputs[i_])
            return m_.outputs[0]
        # fine canvas weave (crossed bands)
        w1 = nodes.new("ShaderNodeTexWave"); w1.wave_type = 'BANDS'; w1.bands_direction = 'X'
        w2 = nodes.new("ShaderNodeTexWave"); w2.wave_type = 'BANDS'; w2.bands_direction = 'Z'
        for w in (w1, w2):
            w.inputs["Scale"].default_value = 300.0 if k != "belt" else 140.0
            w.inputs["Distortion"].default_value = 0.4
            links.new(V, w.inputs["Vector"])
        weave = mathn('MAXIMUM', w1.outputs["Fac"], w2.outputs["Fac"])
        height = weave
        tone = weave
        if k == "gi" and VARIANT == "ren":
            # Ren: diagonal twill weave + quilted horizontal channel stitching on the jacket,
            # vertical channels on the trousers (different read from Kaito's rice grain + diamonds)
            tw = nodes.new("ShaderNodeTexWave"); tw.wave_type = 'BANDS'; tw.bands_direction = 'DIAGONAL'
            tw.wave_profile = 'SAW'; tw.inputs["Scale"].default_value = 110.0; tw.inputs["Distortion"].default_value = 0.6
            links.new(V, tw.inputs["Vector"])
            sep = nodes.new("ShaderNodeSeparateXYZ"); links.new(V, sep.inputs["Vector"])
            def channel(coord, period):
                fr = mathn('FRACT', mathn('DIVIDE', coord, period))
                return mathn('LESS_THAN', mathn('ABSOLUTE', mathn('SUBTRACT', fr, 0.5)), 0.035)  # stitch line
            dash = nodes.new("ShaderNodeTexWave"); dash.inputs["Scale"].default_value = 120.0
            dash.bands_direction = 'X'; links.new(V, dash.inputs["Vector"])
            dashv = mathn('GREATER_THAN', dash.outputs["Fac"], 0.4)
            upper = mathn('GREATER_THAN', sep.outputs["Z"], 0.99)
            horiz = mathn('MULTIPLY', mathn('MULTIPLY', channel(sep.outputs["Z"], 0.045), upper), dashv)
            dashz = nodes.new("ShaderNodeTexWave"); dashz.inputs["Scale"].default_value = 120.0
            dashz.bands_direction = 'Z'; links.new(V, dashz.inputs["Vector"])
            lower = mathn('LESS_THAN', sep.outputs["Z"], 0.93)
            vert = mathn('MULTIPLY', mathn('MULTIPLY', channel(sep.outputs["X"], 0.05), lower),
                         mathn('GREATER_THAN', dashz.outputs["Fac"], 0.4))
            st = mathn('MAXIMUM', horiz, vert)
            # puffed channels: soft rise between stitch lines
            puffz = mathn('SINE', mathn('MULTIPLY', sep.outputs["Z"], 2 * math.pi / 0.045))
            puff = mathn('MULTIPLY', mathn('ABSOLUTE', puffz), upper)
            height = mathn('ADD', mathn('MULTIPLY', tw.outputs["Fac"], 0.5), mathn('MULTIPLY', puff, 0.6))
            height = mathn('SUBTRACT', height, mathn('MULTIPLY', st, 0.9))
            tone = mathn('MULTIPLY_ADD', tw.outputs["Fac"], 0.5, 0.5)
            mixs = nodes.new("ShaderNodeMix"); mixs.data_type = 'RGBA'; mixs.blend_type = 'MULTIPLY'
            links.new(st, mixs.inputs["Factor"]); links.new(col_out, mixs.inputs["A"])
            mixs.inputs["B"].default_value = (0.55, 0.45, 0.42, 1)
            col_out = mixs.outputs["Result"]
        elif k == "gi":
            # rice-grain (single-weave judo gi) pattern: rows of elongated raised grains
            mp = nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1.0, 1.0, 2.6)
            links.new(V, mp.inputs["Vector"])
            br = nodes.new("ShaderNodeTexBrick"); br.offset = 0.5
            br.inputs["Scale"].default_value = 38.0; br.inputs["Mortar Size"].default_value = 0.012
            br.inputs["Mortar Smooth"].default_value = 0.8; br.inputs["Brick Width"].default_value = 0.5
            br.inputs["Row Height"].default_value = 0.25
            links.new(mp.outputs["Vector"], br.inputs["Vector"])
            grain = mathn('SUBTRACT', 1.0, br.outputs["Fac"])           # 1 on grains, 0 in mortar
            height = mathn('MULTIPLY_ADD', grain, 0.8, mathn('MULTIPLY', weave, 0.12))
            # quilted diamond stitching (sashiko style) over the jacket/trousers
            d1 = nodes.new("ShaderNodeTexWave"); d2 = nodes.new("ShaderNodeTexWave")
            mp1 = nodes.new("ShaderNodeMapping"); mp1.inputs["Rotation"].default_value = (0, math.radians(45), 0)
            mp2 = nodes.new("ShaderNodeMapping"); mp2.inputs["Rotation"].default_value = (0, math.radians(-45), 0)
            for d_, m_ in ((d1, mp1), (d2, mp2)):
                d_.wave_type = 'BANDS'; d_.bands_direction = 'X'; d_.inputs["Scale"].default_value = 14.0
                d_.wave_profile = 'SAW'
                links.new(V, m_.inputs["Vector"]); links.new(m_.outputs["Vector"], d_.inputs["Vector"])
            def stitch(fac):
                line = mathn('LESS_THAN', fac, 0.07)                         # thin line
                dash = nodes.new("ShaderNodeTexWave"); dash.inputs["Scale"].default_value = 120.0
                dash.bands_direction = 'Z'; links.new(V, dash.inputs["Vector"])
                return mathn('MULTIPLY', line, mathn('GREATER_THAN', dash.outputs["Fac"], 0.45))
            st = mathn('MAXIMUM', stitch(d1.outputs["Fac"]), stitch(d2.outputs["Fac"]))
            # only on the jacket body (between belt and chest) and the trouser thighs: masked by height bands
            sep = nodes.new("ShaderNodeSeparateXYZ"); links.new(V, sep.inputs["Vector"])
            zmask = mathn('MULTIPLY', mathn('GREATER_THAN', sep.outputs["Z"], 0.99), mathn('LESS_THAN', sep.outputs["Z"], 1.30))
            st = mathn('MULTIPLY', st, zmask)
            height = mathn('SUBTRACT', height, mathn('MULTIPLY', st, 0.9))     # stitches sink in
            tone = mathn('MULTIPLY_ADD', grain, 0.6, mathn('MULTIPLY', weave, 0.4))
            mixs = nodes.new("ShaderNodeMix"); mixs.data_type = 'RGBA'; mixs.blend_type = 'MULTIPLY'
            links.new(st, mixs.inputs["Factor"]); links.new(col_out, mixs.inputs["A"])
            mixs.inputs["B"].default_value = (0.80, 0.78, 0.75, 1)
            col_out = mixs.outputs["Result"]
        elif k in ("trim", "belt"):
            # running stitch along the hems / belt
            dash = nodes.new("ShaderNodeTexWave"); dash.inputs["Scale"].default_value = 90.0
            dash.bands_direction = 'DIAGONAL'; links.new(V, dash.inputs["Vector"])
            st = mathn('GREATER_THAN', dash.outputs["Fac"], 0.8)
            height = mathn('MULTIPLY_ADD', st, 0.6, weave)
        mix = nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
        mix.inputs["Factor"].default_value = 0.14
        links.new(col_out, mix.inputs["A"]); links.new(tone, mix.inputs["B"])
        col_out = mix.outputs["Result"]
        if k == "gi":
            col_out, height = gi_designs(nodes, links, V, mathn, col_out, height)
    elif k == "skin":
        # Realistic skin, procedural (no photo used): warm marbled undertone, mottling,
        # fine grain, red capillary speckles, pores and fine crease lines in the bump.
        V = tc.outputs["Object"]
        def tnoise(scale, detail=8.0, rough=0.6, dist=0.0):
            n_ = nodes.new("ShaderNodeTexNoise")
            n_.inputs["Scale"].default_value = scale; n_.inputs["Detail"].default_value = detail
            n_.inputs["Roughness"].default_value = rough; n_.inputs["Distortion"].default_value = dist
            links.new(V, n_.inputs["Vector"]); return n_.outputs["Fac"]
        def band(fac, lo, hi):
            r_ = nodes.new("ShaderNodeMapRange")
            r_.inputs["From Min"].default_value = lo; r_.inputs["From Max"].default_value = hi
            links.new(fac, r_.inputs["Value"]); return r_.outputs["Result"]
        def mixc(a_, col, fac, blend='MIX', amount=1.0):
            m_ = nodes.new("ShaderNodeMix"); m_.data_type = 'RGBA'; m_.blend_type = blend
            if amount != 1.0:
                mul = nodes.new("ShaderNodeMath"); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = amount
                links.new(fac, mul.inputs[0]); fac = mul.outputs[0]
            links.new(fac, m_.inputs["Factor"]); links.new(a_, m_.inputs["A"])
            if isinstance(col, tuple):
                m_.inputs["B"].default_value = col
            else:
                links.new(col, m_.inputs["B"])
            return m_.outputs["Result"]
        r0, g0, b0 = base[0], base[1], base[2]
        # 1. marbled warm/pink undertone (large, swirly)
        swirl = band(tnoise(2.5, 4.0, 0.5, 1.8), 0.35, 0.7)
        col = mixc(col_out, (r0 * 1.06, g0 * 0.86, b0 * 0.84, 1), swirl, amount=0.45)
        # 2. mottling (medium blotches, slightly darker/browner)
        mott = band(tnoise(14.0, 6.0, 0.55), 0.45, 0.75)
        col = mixc(col, (r0 * 0.9, g0 * 0.8, b0 * 0.74, 1), mott, amount=0.35)
        # 3. fine grain (lighter/darker flecks)
        grain = band(tnoise(220.0, 2.0, 0.5), 0.3, 0.7)
        col = mixc(col, (r0 * 1.05, g0 * 1.0, b0 * 0.97, 1), grain, amount=0.18)
        # 4. red capillary speckles: sparse, high-frequency
        spk = band(tnoise(95.0, 3.0, 0.4, 0.6), 0.66, 0.74)
        col = mixc(col, (min(1, r0 * 1.12), g0 * 0.62, b0 * 0.58, 1), spk, amount=0.55)
        # 5. thin broken red lines (capillaries), like the reference's fine veining
        vein = nodes.new("ShaderNodeTexWave"); vein.wave_type = 'BANDS'; vein.inputs["Scale"].default_value = 40.0
        vein.inputs["Distortion"].default_value = 14.0; vein.inputs["Detail"].default_value = 6.0
        links.new(V, vein.inputs["Vector"])
        vmask = band(vein.outputs["Fac"], 0.93, 1.0)
        sparse = band(tnoise(6.0, 2.0, 0.5), 0.55, 0.7)
        vm = nodes.new("ShaderNodeMath"); vm.operation = 'MULTIPLY'
        links.new(vmask, vm.inputs[0]); links.new(sparse, vm.inputs[1])
        col = mixc(col, (min(1, r0 * 1.1), g0 * 0.66, b0 * 0.62, 1), vm.outputs[0], amount=0.4)
        col_out = col
        # bump: pores + fine grain + skin crease lines (cross-hatched micro wrinkles)
        pores = nodes.new("ShaderNodeTexVoronoi"); pores.inputs["Scale"].default_value = 700.0
        links.new(V, pores.inputs["Vector"])
        cre1 = nodes.new("ShaderNodeTexWave"); cre1.inputs["Scale"].default_value = 160.0; cre1.inputs["Distortion"].default_value = 3.0
        cre2 = nodes.new("ShaderNodeTexWave"); cre2.inputs["Scale"].default_value = 160.0; cre2.inputs["Distortion"].default_value = 3.0
        cre2.bands_direction = 'Y'
        for c_ in (cre1, cre2):
            links.new(V, c_.inputs["Vector"])
        hsum = nodes.new("ShaderNodeMath"); hsum.operation = 'ADD'
        links.new(pores.outputs["Distance"], hsum.inputs[0]); links.new(grain, hsum.inputs[1])
        hs2 = nodes.new("ShaderNodeMath"); hs2.operation = 'MULTIPLY_ADD'; hs2.inputs[1].default_value = 0.15
        mn = nodes.new("ShaderNodeMath"); mn.operation = 'MINIMUM'
        links.new(cre1.outputs["Fac"], mn.inputs[0]); links.new(cre2.outputs["Fac"], mn.inputs[1])
        links.new(mn.outputs[0], hs2.inputs[0]); links.new(hsum.outputs[0], hs2.inputs[2])
        height = hs2.outputs[0]
        bsdf.inputs["Roughness"].default_value = 0.48
    elif k == "lip":
        # fine vertical lip lines + slight colour variation
        ln = nodes.new("ShaderNodeTexWave"); ln.wave_type = 'BANDS'; ln.bands_direction = 'X'
        ln.inputs["Scale"].default_value = 900.0; ln.inputs["Distortion"].default_value = 2.0
        links.new(tc.outputs["Object"], ln.inputs["Vector"])
        height = ln.outputs["Fac"]
        nz = nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 60.0
        links.new(tc.outputs["Object"], nz.inputs["Vector"])
        mx = nodes.new("ShaderNodeMix"); mx.data_type = 'RGBA'; mx.blend_type = 'MULTIPLY'
        mx.inputs["Factor"].default_value = 0.15
        links.new(col_out, mx.inputs["A"]); links.new(nz.outputs["Fac"], mx.inputs["B"])
        col_out = mx.outputs["Result"]
        bsdf.inputs["Roughness"].default_value = 0.4
    elif k == "hair":
        strands = nodes.new("ShaderNodeTexWave"); strands.inputs["Scale"].default_value = 120.0
        strands.inputs["Distortion"].default_value = 6.0
        links.new(tc.outputs["Object"], strands.inputs["Vector"])
        height = strands.outputs["Fac"]
        mix = nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
        mix.inputs["Factor"].default_value = 0.35
        links.new(col_out, mix.inputs["A"]); links.new(strands.outputs["Fac"], mix.inputs["B"])
        col_out = mix.outputs["Result"]
    links.new(col_out, bsdf.inputs["Base Color"])
    if height is not None:
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = {"skin": 0.18, "hair": 0.4, "gi": 0.3}.get(k, 0.3)
        bump.inputs["Distance"].default_value = 0.002
        links.new(height, bump.inputs["Height"])
        links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

mats = [s.material for s in mesh.material_slots if s.material]
for m in mats:
    build(m)

# ------------------------------------------------------------ bake targets
def img(suffix, non_color=False):
    im = bpy.data.images.new(f"{NAME}_{suffix}", RES, RES, alpha=False, float_buffer=False)
    if non_color:
        im.colorspace_settings.name = 'Non-Color'
    return im

IM = {"BaseColor": img("BaseColor"), "Normal": img("Normal", True), "AO": img("AO", True)}

def set_target(im):
    for m in mats:
        nt = m.node_tree
        n = nt.nodes.get("BAKE_TARGET") or nt.nodes.new("ShaderNodeTexImage")
        n.name = "BAKE_TARGET"
        n.image = im
        nt.nodes.active = n
        n.select = True

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 16
scene.render.bake.margin = 8
scene.render.bake.use_clear = True

set_target(IM["BaseColor"])
scene.render.bake.use_pass_direct = False
scene.render.bake.use_pass_indirect = False
scene.render.bake.use_pass_color = True
bpy.ops.object.bake(type='DIFFUSE')

set_target(IM["Normal"])
scene.render.bake.normal_space = 'TANGENT'
bpy.ops.object.bake(type='NORMAL')

set_target(IM["AO"])
scene.world = scene.world or bpy.data.worlds.new("W")
scene.cycles.samples = 64
scene.world.light_settings.distance = 0.06     # local contact AO only: folds and creases, not big blotches
bpy.ops.object.bake(type='AO')

for k, im in IM.items():
    im.filepath_raw = os.path.join(TEX_DIR, f"{NAME}_{k}.png")
    im.file_format = 'PNG'
    im.save()

# ------------------------------------------------------------ collapse to one baked material
final = bpy.data.materials.new(f"{NAME}_Mat")
final.use_nodes = True
nt = final.node_tree
b = nt.nodes["Principled BSDF"]
b.inputs["Roughness"].default_value = 0.75
tb = nt.nodes.new("ShaderNodeTexImage"); tb.image = IM["BaseColor"]
ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = IM["AO"]
mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'; mul.inputs["Factor"].default_value = 0.7
nt.links.new(tb.outputs["Color"], mul.inputs["A"]); nt.links.new(ta.outputs["Color"], mul.inputs["B"])
nt.links.new(mul.outputs["Result"], b.inputs["Base Color"])
tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = IM["Normal"]
nm = nt.nodes.new("ShaderNodeNormalMap")
nt.links.new(tn.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
for p in mesh.data.polygons:
    p.material_index = 0
mesh.data.materials.clear()
mesh.data.materials.append(final)

# ------------------------------------------------------------ preview (EEVEE) + save + export
scene.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE'
scene.render.resolution_x, scene.render.resolution_y = 900, 1100
cam_d = bpy.data.cameras.new("Cam"); cam_d.lens = 85
cam = bpy.data.objects.new("Cam", cam_d); scene.collection.objects.link(cam); scene.camera = cam
from mathutils import Vector
cam.location = Vector((2.6, -5.2, 1.25))
cam.rotation_euler = (Vector((0, 0, 0.9)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
sun_d = bpy.data.lights.new("Key", 'SUN'); sun_d.energy = 3.5
sun = bpy.data.objects.new("Key", sun_d); scene.collection.objects.link(sun)
sun.rotation_euler = (0.9, 0.2, -0.6)
fill_d = bpy.data.lights.new("Rim", 'SUN'); fill_d.energy = 1.5
fill = bpy.data.objects.new("Rim", fill_d); scene.collection.objects.link(fill)
fill.rotation_euler = (1.2, 0, 2.6)
w = scene.world; w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.08, 0.08, 0.09, 1)
w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.8
scene.render.filepath = os.path.join(OUT, f"{VARIANT}_textured.png")
bpy.ops.render.render(write_still=True)
cam.location = Vector((0.55, -1.25, 1.52))
cam.rotation_euler = (Vector((0, 0, 1.40)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(OUT, f"{VARIANT}_textured_close.png")
bpy.ops.render.render(write_still=True)
for o in (cam, sun, fill):
    bpy.data.objects.remove(o)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"{NAME}.blend"))
bpy.ops.object.select_all(action='DESELECT')
rig.select_set(True); mesh.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=os.path.join(FBX_DIR, f"{NAME}.fbx"),
    use_selection=True, object_types={'ARMATURE', 'MESH'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    bake_space_transform=True, add_leaf_bones=False, use_armature_deform_only=True,
    mesh_smooth_type='FACE', bake_anim=False, path_mode='STRIP')
print("BAKED", NAME)
