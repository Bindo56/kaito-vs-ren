"""Builds the Drive Impact paint meshes and masks.

    blender -b --factory-startup -P drive_impact.py -- <parts> <fbx dir> <texture dir> <preview dir>

parts: all, or a comma list of strokes, burst, splash1..splash5, blot, textures. Parts are independent, so
they can be built by several Blender processes at once (see run.ps1).

Authoring space: X towards the opponent, Y away from the camera, Z up, metres, origin at the attacker's feet
(strokes) or at the contact point (burst and splash).

Every mesh carries three UV sets, read by the VfxPaint shader:
    UV0  strokes: u along the stroke, v across the brush     splashes: distance from the hit, angle round it
    UV1  x: when the piece appears (0 first, 1 last)         y: colour zone (0 main, 0.5 second, 1 accent)
    UV2  x: length in metres                                 y: random number per piece
Flying drops use UV0 for the launch velocity across the screen and UV2.x for the velocity in depth.
"""
import bpy, bmesh, math, os, sys, traceback
import numpy as np
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:]
PARTS = ARGS[0].split(",")
FBX_DIR, TEX_DIR, PREVIEW_DIR = ARGS[1:4]


# ---------------------------------------------------------------- helpers

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def spline(points, count):
    """Catmull-Rom through rows of numbers, resampled to count rows."""
    p = np.array(points, float)
    p = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for t in np.linspace(0, len(points) - 1 - 1e-6, count):
        i = int(t); f = t - i
        a, b, c, d = p[i], p[i + 1], p[i + 2], p[i + 3]
        out.append(0.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3))
    return np.array(out)


def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def set_uv(me, name, values):
    """values: one (u, v) per vertex."""
    layer = me.uv_layers.get(name) or me.uv_layers.new(name=name)
    idx = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", idx)
    layer.data.foreach_set("uv", np.asarray(values, np.float32)[idx].ravel())


def join(objects, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if len(objects) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    ob.data.polygons.foreach_set("use_smooth", np.ones(len(ob.data.polygons), bool))
    return ob


def export(ob, name):
    me = ob.data
    me.calc_loop_triangles()
    with open(os.path.join(PREVIEW_DIR, name + ".tris"), "w") as f: f.write(str(len(me.loop_triangles)))
    preview(ob, name)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(FBX_DIR, f"VFX_{name}.fbx"), use_selection=True,
                             object_types={"MESH"}, mesh_smooth_type="FACE", add_leaf_bones=False,
                             bake_anim=False, axis_forward="-Z", axis_up="Y", bake_space_transform=True)
    bpy.data.objects.remove(ob)


def preview(ob, name):
    scene = bpy.context.scene
    lo = np.array([v.co for v in ob.data.vertices]).min(0); hi = np.array([v.co for v in ob.data.vertices]).max(0)
    mid = (lo + hi) / 2; size = max(hi[0] - lo[0], (hi[2] - lo[2]) * 1.5, 0.3)
    cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam")))
    cam.data.type = "ORTHO"; cam.data.ortho_scale = size * 1.08
    cam.location = (mid[0], -30, mid[2]); cam.rotation_euler = (math.pi / 2, 0, 0)
    scene.camera = cam
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.show_cavity = True
    scene.render.resolution_x, scene.render.resolution_y = 900, 600
    scene.render.filepath = os.path.join(PREVIEW_DIR, name + ".png")
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam)


# ---------------------------------------------------------------- brush strokes (Geometry Nodes)

def brush_profile():
    """Cross-section of a loaded brush: a cupped slab, bristle ridges on the front, rounded rims."""
    rng = np.random.default_rng(5)
    n = 17
    t = np.linspace(-1, 1, n)
    thick = 0.13 * (1 - np.abs(t) ** 3.5) + 0.008
    cup = 0.16 * t ** 2
    ridge = rng.uniform(-0.03, 0.035, n) * (1 - np.abs(t) ** 6)
    front = [(x, c - h / 2 + r) for x, c, h, r in zip(t, cup, thick, ridge)]
    back = [(x, c + h / 2) for x, c, h in list(zip(t, cup, thick))[::3]][::-1]
    pts = front + back
    v = [(p[0] + 1) / 2 for p in pts]
    return pts, v


def straighten(curves):
    """The rows are already sampled finely, so join them directly instead of smoothing (12 times the points)."""
    curves.set_types(type="POLY")


def curves_object(name, pos, radius, normal):
    c = bpy.data.hair_curves.new(name)
    c.add_curves([len(pos)])
    c.attributes["position"].data.foreach_set("vector", np.asarray(pos, np.float32).ravel())
    (c.attributes.get("radius") or c.attributes.new("radius", "FLOAT", "POINT")).data.foreach_set("value", np.asarray(radius, np.float32))
    straighten(c)
    c.attributes.new("face", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", np.asarray(normal, np.float32).ravel())
    return link(bpy.data.objects.new(name, c))


def stroke_nodes(profile):
    """Curve -> lumpy path -> brush cross-section swept along it, scaled by the stroke's own width."""
    ng = bpy.data.node_groups.new("PaintStroke", "GeometryNodeTree")
    ng.interface.new_socket("Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    ng.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    N = ng.nodes.new; L = ng.links.new
    gin, gout = N("NodeGroupInput"), N("NodeGroupOutput")

    param = N("GeometryNodeSplineParameter")
    keep_u = N("GeometryNodeStoreNamedAttribute"); keep_u.data_type = "FLOAT"; keep_u.domain = "POINT"
    keep_u.inputs["Name"].default_value = "along"
    L(gin.outputs[0], keep_u.inputs["Geometry"]); L(param.outputs["Factor"], keep_u.inputs["Value"])

    face = N("GeometryNodeInputNamedAttribute"); face.data_type = "FLOAT_VECTOR"; face.inputs["Name"].default_value = "face"
    turn = N("GeometryNodeSetCurveNormal")
    if "Mode" in turn.inputs: turn.inputs["Mode"].default_value = "Free"
    else: turn.mode = "FREE"
    L(keep_u.outputs[0], turn.inputs["Curve"]); L(face.outputs["Attribute"], turn.inputs["Normal"])

    info = N("GeometryNodeObjectInfo"); info.inputs["Object"].default_value = profile
    sweep = N("GeometryNodeCurveToMesh"); sweep.inputs["Fill Caps"].default_value = True
    radius = N("GeometryNodeInputRadius")
    L(turn.outputs[0], sweep.inputs["Curve"]); L(info.outputs["Geometry"], sweep.inputs["Profile Curve"])
    L(radius.outputs[0], sweep.inputs["Scale"])

    # uneven paint load: push the surface about along its normal
    noise = N("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 3.2; noise.inputs["Detail"].default_value = 2
    centre = N("ShaderNodeMath"); centre.operation = "MULTIPLY_ADD"; centre.inputs[1].default_value = 0.09; centre.inputs[2].default_value = -0.045
    normal = N("GeometryNodeInputNormal")
    push = N("ShaderNodeVectorMath"); push.operation = "SCALE"
    move = N("GeometryNodeSetPosition")
    L(noise.outputs[0], centre.inputs[0]); L(normal.outputs[0], push.inputs[0]); L(centre.outputs[0], push.inputs["Scale"])
    L(sweep.outputs[0], move.inputs["Geometry"]); L(push.outputs[0], move.inputs["Offset"])
    L(move.outputs[0], gout.inputs[0])
    return ng


class Strokes:
    def __init__(self):
        pts, across = brush_profile()
        p = bpy.data.hair_curves.new("profile")
        p.add_curves([len(pts)])
        p.attributes["position"].data.foreach_set("vector", np.array([(a, b, 0) for a, b in pts], np.float32).ravel())
        straighten(p)
        p.attributes.new("cyclic", "BOOLEAN", "CURVE").data[0].value = True
        p.attributes.new("across", "FLOAT", "POINT").data.foreach_set("value", np.array(across, np.float32))
        self.profile = link(bpy.data.objects.new("profile", p))
        self.profile.hide_render = True
        self.nodes = stroke_nodes(self.profile)
        self.made = []

    def add(self, rows, zone, delay, seed, face=None, twist=0.0, count=40):
        """rows: x, depth, height, half width. face: function of the path direction, or None to face the camera."""
        s = spline(rows, count)
        pos, half = s[:, :3], np.maximum(s[:, 3], 0.004)
        tangent = np.gradient(pos, axis=0)
        tangent /= np.linalg.norm(tangent, axis=1)[:, None]
        normals = []
        for i, t in enumerate(tangent):
            n = np.array((0.0, -1.0, 0.25)) if face is None else np.array(face(pos[i]), float)
            n = n - t * n.dot(t)
            n /= np.linalg.norm(n) + 1e-9
            a = twist * math.sin(i / (count - 1) * math.pi * 1.7 + seed * 6)
            n = n * math.cos(a) + np.cross(t, n) * math.sin(a)
            normals.append(np.cross(t, n))  # Curve to Mesh lays the brush's width across the normal
        ob = curves_object("stroke", pos, half, normals)
        ob.modifiers.new("Stroke", "NODES").node_group = self.nodes
        dep = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
        swept = dep.evaluated_geometry()  # keep the set alive while its mesh is copied
        me = swept.mesh.copy()
        n = len(me.vertices)
        u = np.empty(n, np.float32); v = np.empty(n, np.float32)
        me.attributes["along"].data.foreach_get("value", u); me.attributes["across"].data.foreach_get("value", v)
        length = float(np.linalg.norm(np.diff(pos, axis=0), axis=1).sum())
        for a in list(me.attributes):
            if a.name in ("along", "across", "face", "radius"): me.attributes.remove(a)
        set_uv(me, "UV0", np.stack([u, v], 1))
        set_uv(me, "UV1", np.tile((delay, zone), (n, 1)))
        set_uv(me, "UV2", np.tile((length, seed), (n, 1)))
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        bpy.data.objects.remove(ob)
        self.made.append(link(bpy.data.objects.new("s", me)))

    def finish(self, name):
        export(join(self.made, name), name)
        self.made = []


def loop(cx, cz, r0, r1, a0, a1, d0, d1, w, n=9, squash=0.8):
    """A curl: rows for Strokes.add going round (cx, cz) from angle a0 to a1 (degrees)."""
    rows = []
    for f in np.linspace(0, 1, n):
        a = math.radians(a0 + (a1 - a0) * f); r = r0 + (r1 - r0) * f
        rows.append((cx + r * math.cos(a), d0 + (d1 - d0) * f, cz + r * squash * math.sin(a), w * (0.35 + 0.65 * math.sin(math.pi * min(1, f * 1.15 + 0.08)) ** 0.7)))
    return rows


def build_strokes():
    clear()
    S = Strokes()

    # dark wash right at the back: very wide strokes that close the gaps
    S.add([(-5.4, 2.5, 0.4, .5), (-2.8, 2.6, 1.5, 1.0), (0.4, 2.6, 2.1, 1.25), (3.4, 2.6, 2.6, 1.05), (6.0, 2.5, 3.6, .4)], 0, 0.0, .11, twist=.15)
    S.add([(-4.6, 2.7, 3.6, .3), (-2.0, 2.75, 3.3, .8), (1.0, 2.75, 3.3, .9), (4.2, 2.7, 2.9, .6), (5.8, 2.7, 2.2, .2)], 0, 0.35, .37, twist=.15)
    S.add([(-4.2, 2.2, 0.1, .25), (-1.6, 2.3, 0.35, .6), (1.8, 2.3, 0.5, .7), (5.2, 2.2, 1.3, .3)], 0, 0.6, .73, twist=.1)
    S.finish("DI_BackWash")

    # ribbons whipped out behind the attacker; every one starts at the body
    S.add([(.55, -.05, .75, .02), (.35, .3, 1.6, .07), (-.45, .6, 2.25, .13), (-1.7, .8, 2.3, .2), (-3.1, .9, 1.65, .27), (-4.9, 1.0, .55, .2)], 0, .15, .05, twist=.45, count=52)
    S.add([(.0, .25, 1.2, .05), (-1.1, .45, 1.28, .2), (-2.7, .65, 1.02, .36), (-5.1, .8, 1.2, .42)], 0, .0, .21, twist=.35)
    S.add([(-.05, .3, .95, .04), (-1.3, .5, .62, .15), (-2.9, .7, .42, .25), (-4.9, .8, .3, .25)], 0, .3, .43, twist=.4)
    S.add([(-.1, .35, 1.42, .03), (-1.4, .75, 1.62, .13), (-3.0, .9, 2.25, .22), (-4.9, 1.0, 3.3, .24)], .5, .45, .64, twist=.4)
    S.add(loop(-2.0, 1.55, 1.15, .42, 40, 385, .95, .5, .13, squash=.75), .5, .75, .82, twist=.3, count=52)
    S.finish("DI_BackRibbons")

    # the ink ribbon: one long black curl over the colours
    S.add([(-.2, .3, 1.35, .02), (-.95, .3, 2.15, .08), (-1.85, .25, 2.75, .12), (-2.55, .2, 2.35, .13), (-2.85, .25, 1.4, .11), (-3.2, .3, .7, .07), (-3.9, .35, .5, .015)], 0, 0, .93, twist=.6, count=56)
    S.add([(-.3, .28, 1.1, .01), (-1.2, .3, .95, .05), (-2.2, .3, 1.35, .06), (-3.4, .35, 1.75, .01)], 0, .4, .31, twist=.5, count=32)
    S.finish("DI_InkRibbon")

    # thin accent flicks that ride along the ribbons
    rng = np.random.default_rng(12)
    for k in range(9):
        x = -.4 - k * .42 + rng.uniform(-.15, .15); z = 1.15 + rng.uniform(-.75, .9); l = rng.uniform(.8, 1.7); up = rng.uniform(-.35, .35)
        S.add([(x, .22, z, .01), (x - l * .5, .2, z + up * .3, rng.uniform(.03, .07)), (x - l, .28, z + up, .008)], 1, k / 9, rng.random(), twist=.3, count=16)
    S.finish("DI_Accents")

    # beams: thick wedges of paint fired outwards from the contact point (1.25 m up), behind both fighters
    rng = np.random.default_rng(31)
    n = 19
    for k in range(n):
        a = math.radians(-24 + 228 * (k + rng.uniform(-.3, .3)) / (n - 1))
        far = 6.2 if k % 3 else 4.2
        fat = rng.choice([.05, .085, .125]) * rng.uniform(.85, 1.15)
        deep = rng.uniform(-.02, .3); bend = rng.uniform(-.35, .35)
        rows = []
        for f in (0, .2, .45, .72, 1):
            r = .3 + (far - .3) * f
            x = math.cos(a) * r - math.sin(a) * bend * f * f; z = 1.25 + math.sin(a) * r + math.cos(a) * bend * f * f
            rows.append((x, .55 + deep * r, max(z, .06 + .02 * k / n), .025 + fat * r))
        S.add(rows, [0, .5, 0, .5, 1][k % 5], rng.uniform(0, 1) * .8, rng.random(), twist=.22, count=26)
    S.finish("DI_Beams")

    # wide stroke that sweeps across the floor in front of both fighters
    S.add([(-2.7, -.75, .1, .02), (-1.3, -.95, .2, .17), (.5, -1.05, .27, .3), (2.2, -.85, .6, .27), (3.5, -.3, 1.35, .04)], .5, 0, .49, twist=.2, count=48)
    S.add([(-1.9, -.9, .42, .01), (-.5, -1.1, .5, .05), (1.2, -1.1, .68, .06), (2.6, -.8, 1.1, .01)], 0, .5, .88, twist=.2, count=30)
    S.finish("DI_Swoosh")

    # strokes that wrap the body, and one round the feet; they really go behind and in front of the fighter
    def out(p): return (p[0], p[1], 0.15)
    def helix(z0, z1, r, a0, a1, w, n=11):
        return [(r * math.cos(math.radians(a)) * (1 + .12 * math.sin(3 * f)), r * .8 * math.sin(math.radians(a)), z0 + (z1 - z0) * f,
                 w * math.sin(math.pi * min(1, f * .92 + .06)) ** .6) for f, a in zip(np.linspace(0, 1, n), np.linspace(a0, a1, n))]
    S.add(helix(.35, 1.25, .62, 150, 470, .1), 0, 0, .17, face=out, count=44)
    S.add(helix(.95, 1.9, .58, -20, 260, .075), .5, .3, .39, face=out, count=40)
    S.add(helix(.15, .8, .74, 30, 290, .05), 1, .5, .71, face=out, count=36)
    S.finish("DI_BodyWrap")
    S.add([(1.35 * math.cos(a), .95 * math.sin(a), .06 + .05 * math.sin(a * 2), .17 * math.sin(math.pi * f) ** .5 + .01)
           for f, a in zip(np.linspace(.02, .98, 12), np.radians(np.linspace(170, 470, 12)))], .5, 0, .27, face=lambda p: (p[0] * .5, p[1] * .5, 1), count=48)
    S.add([(1.05 * math.cos(a), .8 * math.sin(a), .05, .09 * math.sin(math.pi * f) ** .5 + .008)
           for f, a in zip(np.linspace(.02, .98, 10), np.radians(np.linspace(20, 260, 10)))], 1, .3, .58, face=lambda p: (p[0] * .4, p[1] * .4, 1), count=36)
    S.finish("DI_FootSweep")

    # accent smear that hooks over the punching fist
    S.add([(.95 + .5 * math.cos(t), -.12, 1.33 + .36 * math.sin(t), .11 * math.sin(math.pi * f) ** .7 + .008)
           for f, t in zip(np.linspace(.02, .98, 9), np.radians(np.linspace(215, 5, 9)))], 1, 0, .66, twist=.2, count=30)
    S.add([(.9 + .68 * math.cos(t), -.05, 1.3 + .5 * math.sin(t), .035 * math.sin(math.pi * f) ** .7 + .006)
           for f, t in zip(np.linspace(.02, .98, 9), np.radians(np.linspace(200, 40, 9)))], .5, .4, .14, twist=.2, count=24)
    S.finish("DI_FistSmear")


# ---------------------------------------------------------------- star, dashes and drops (instances on points)

def spike(length, width, zone, direction, seed, back=0.0):
    """One long thin wedge with a diamond section, pointing along direction from near the centre."""
    d = Vector(direction).normalized()
    side = d.cross(Vector((0, 1, 0)))
    side = side.normalized() if side.length > 1e-3 else Vector((1, 0, 0))
    deep = d.cross(side)
    base = d * .12
    v = [base + side * width, base - deep * width * .8, base - side * width, base + deep * width * .8, d * length,
         d * (length * .45) + side * width * 1.25, d * (length * .45) - deep * width, d * (length * .45) - side * width * 1.25, d * (length * .45) + deep * width]
    v = [p + Vector((0, back, 0)) for p in v]
    f = [(3, 2, 1, 0)] + [(i, (i + 1) % 4, 5 + (i + 1) % 4, 5 + i) for i in range(4)] + [(5 + i, 5 + (i + 1) % 4, 4) for i in range(4)]
    return v, f, (zone, seed, length)


def solid(parts, name):
    obs = []
    for v, f, (zone, seed, length) in parts:
        me = bpy.data.meshes.new("p"); me.from_pydata(v, [], f)
        n = len(v)
        r = np.array([p.length for p in map(Vector, v)]) / max(length, 1e-3)
        set_uv(me, "UV0", np.stack([r, np.full(n, seed)], 1)); set_uv(me, "UV1", np.tile((0, zone), (n, 1))); set_uv(me, "UV2", np.tile((length, seed), (n, 1)))
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        obs.append(link(bpy.data.objects.new("p", me)))
    ob = join(obs, name)
    ob.data.polygons.foreach_set("use_smooth", np.zeros(len(ob.data.polygons), bool))
    export(ob, name)


def drops(name, count, seed, speed, cone, lift, size, depth=.55, forward=True):
    """Teardrops sitting at the origin; the shader throws each one along the velocity kept in its UVs."""
    rng = np.random.default_rng(seed)
    obs = []
    for k in range(count):
        a = rng.normal(0, cone) if forward else rng.uniform(-math.pi, math.pi)
        s = speed * rng.uniform(.25, 1) ** 1.2
        vel = np.array([math.cos(a) * s, rng.normal(0, depth) * s * .5, math.sin(a) * s + lift])
        r = size * rng.uniform(.35, 1) ** 2
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
        q = Vector(vel).to_track_quat("Z", "Y").to_matrix()
        stretch = rng.uniform(1.1, 3.6) if r < size * .5 else rng.uniform(1, 1.7)
        for v in bm.verts:
            c = v.co.copy()
            if c.z < 0: c.x *= 1 + c.z * .75; c.y *= 1 + c.z * .75  # tail
            v.co = q @ Vector((c.x * r, c.y * r, c.z * r * stretch))
        me = bpy.data.meshes.new("d"); bm.to_mesh(me); bm.free()
        n = len(me.vertices)
        set_uv(me, "UV0", np.tile((vel[0], vel[2]), (n, 1)))
        set_uv(me, "UV1", np.tile((rng.uniform(0, 1), rng.choice([0, 0, .5, .5, 1])), (n, 1)))
        set_uv(me, "UV2", np.tile((vel[1], rng.random()), (n, 1)))
        obs.append(link(bpy.data.objects.new("d", me)))
    export(join(obs, name), name)


def build_burst():
    clear()
    rng = np.random.default_rng(21)
    star, core = [], []
    n = 26
    for k in range(n):
        a = 2 * math.pi * (k + rng.uniform(-.35, .35)) / n
        ln = rng.choice([.7, 1.0, 1.55, 1.9]) * rng.uniform(.85, 1.1) * (1.15 if math.cos(a) > 0 else .8)
        d = (math.cos(a), rng.uniform(-.1, .35), math.sin(a))
        star.append(spike(ln, rng.uniform(.05, .11), rng.choice([0, 0, .5]), d, rng.random(), .15))
        core.append(spike(ln * .72, rng.uniform(.13, .2), 0, d, rng.random(), .32))
    solid(star, "DI_Star"); solid(core, "DI_StarCore")
    drops("DI_Drops", 110, 3, 7.5, .5, .9, .062)
    drops("DI_Dashes", 70, 8, 3.4, 9, .2, .03, forward=False)


# ---------------------------------------------------------------- splashes (one volume field, five moments)

def value_noise(shape_uv, seed):
    """Smooth periodic noise over arrays (a in turns, b): values about -1..1."""
    a, b = shape_uv
    rng = np.random.default_rng(seed)
    out = np.zeros_like(a)
    for _ in range(9):
        fa, fb = rng.integers(3, 15), rng.uniform(.5, 5)
        out += np.sin(2 * math.pi * (fa * a + fb * b + rng.random())) * rng.uniform(.5, 1)
    return out / 3.2


VOXEL = .021


def field_mesh(d, origin, voxel, target, name):
    import openvdb
    grid = openvdb.FloatGrid(background=float(voxel * 4))
    grid.copyFromArray(np.clip(d, -voxel * 4, voxel * 4).astype(np.float32), tolerance=0)
    pts, tris, quads = grid.convertToPolygons(isovalue=0.0, adaptivity=0.0)
    pts = pts * voxel + origin
    me = bpy.data.meshes.new(name)
    me.from_pydata(pts.tolist(), [], tris.tolist() + quads.tolist())
    ob = link(bpy.data.objects.new(name, me))
    bpy.context.view_layer.objects.active = ob
    m = ob.modifiers.new("smooth", "SMOOTH"); m.iterations = 3; m.factor = .5
    me.calc_loop_triangles()
    m = ob.modifiers.new("dec", "DECIMATE"); m.ratio = min(1, target / max(1, len(me.loop_triangles)))
    dep = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    done = bpy.data.meshes.new_from_object(dep)
    bpy.data.objects.remove(ob)
    return link(bpy.data.objects.new(name, done))


def capsule(D, axes, a, b, ra, rb, blend):
    """Blends a tapered capsule into field D, touching only the cells near it."""
    pad = max(ra, rb) + VOXEL * 4 + blend
    sl = []
    for k in range(3):
        lo, hi = min(a[k], b[k]) - pad, max(a[k], b[k]) + pad
        i0, i1 = np.searchsorted(axes[k], (lo, hi)); sl.append(slice(i0, i1))
        if i0 == i1: return
    X, Y, Z = np.meshgrid(axes[0][sl[0]], axes[1][sl[1]], axes[2][sl[2]], indexing="ij")
    ab = b - a
    t = np.clip(((X - a[0]) * ab[0] + (Y - a[1]) * ab[1] + (Z - a[2]) * ab[2]) / (ab @ ab + 1e-9), 0, 1)
    d = np.sqrt((X - a[0] - t * ab[0]) ** 2 + (Y - a[1] - t * ab[1]) ** 2 + (Z - a[2] - t * ab[2]) ** 2) - (ra + (rb - ra) * t)
    old = D[tuple(sl)]
    h = np.clip(.5 + .5 * (old - d) / blend, 0, 1)
    D[tuple(sl)] = old * (1 - h) + d * h - blend * h * (1 - h)


def finish_field(fields, axes, name, target):
    """fields: (zone, field). One mesh with flat colour zones, mapped straight on from the camera."""
    obs = []
    for zone, D in fields:
        ob = field_mesh(D, np.array([a[0] for a in axes]), VOXEL, target, "p")
        co = np.array([v.co for v in ob.data.vertices])
        set_uv(ob.data, "UV0", np.stack([co[:, 0] / 1.8 + .6, co[:, 2] / 1.8 + .5], 1))
        set_uv(ob.data, "UV1", np.tile((0, zone), (len(co), 1)))
        set_uv(ob.data, "UV2", np.tile((1.8, .2 + zone * .5), (len(co), 1)))
        obs.append(ob)
    export(join(obs, name), name)


# moment: reach (m), how much of the sheet is left, how far the root has let go, sag (m)
MOMENTS = {1: (1.05, 1.0, 0.0, 0.0), 2: (2.1, 1.0, .0, .02), 3: (2.75, .82, .08, .08), 4: (3.05, .5, .26, .22), 5: (3.2, .12, .46, .48)}
# colour layer: zone, cone half-angle (deg), share of the reach, jets, sheet
LAYERS = [(1.0, 13, .62, 13, .8), (.5, 27, .86, 17, 1.0), (0.0, 20, 1.12, 19, 1.0)]


def build_splash(k):
    clear()
    reach, sheet, root, sag = MOMENTS[k]
    axes = [np.arange(-.35, 3.95, VOXEL), np.arange(-1.1, 1.1, VOXEL), np.arange(-2.2, 2.4, VOXEL)]
    origin = np.array([a[0] for a in axes])
    X, Y, Z = (a.astype(np.float32) for a in np.meshgrid(*axes, indexing="ij"))
    obs = []
    for layer, (zone, angle, share, jets, sheets) in enumerate(LAYERS):
        rng = np.random.default_rng(100 + layer)  # the same splash at every moment
        R = reach * share
        lift = {0: .1, 1: -.12, 2: .3}[layer]     # the layers fan apart: low, middle and high
        D = np.full(X.shape, VOXEL * 4, np.float32)

        # a ragged cone of paint, holed more and more
        zc = Z - lift * X + sag * (X / max(reach, .1)) ** 2
        yc = Y / .62
        rad = np.sqrt(yc ** 2 + zc ** 2)
        turn = np.arctan2(zc, yc) / (2 * math.pi) + .5
        along = X / R
        edge = 1 + .34 * value_noise((turn, np.zeros_like(turn)), 40 + layer) + .10 * value_noise((turn * 3 % 1, np.zeros_like(turn)), 50 + layer)
        want = np.maximum(X, 0) * math.tan(math.radians(angle)) * (1 + .22 * value_noise((turn, along * .3), 60 + layer)) + .10
        shell = np.abs(rad - want) * math.cos(math.radians(angle)) - (.026 + .022 * np.clip(1 - np.abs(edge * .86 - along) * 6, 0, 1)) * sheets
        holes = value_noise((turn, along * .55), 70 + layer) * .5 + value_noise((turn * 2 % 1, along * 1.3), 80 + layer) * .3
        keep = np.minimum(np.minimum((edge * .86 - along) * R, (along - root * .8) * R), (holes + (sheet * 1.9 - .95)) * .22)
        D = np.minimum(D, np.maximum(shell, -keep)).astype(np.float32)

        # jets: beads at the tip, necking into strands, then hooked drips
        for j in range(jets):
            around = 2 * math.pi * (j + rng.uniform(-.4, .4)) / jets
            open_ = math.radians(angle) * rng.uniform(.35, 1.35)
            length = rng.uniform(.62, 1.22); fat = rng.uniform(.6, 1.35); hook = rng.uniform(-.5, 1); bead = rng.uniform(1.1, 2.3)
            gaps = rng.uniform(.25, .95, 3)
            start = root * rng.uniform(.5, 1.25)
            path = []
            phase, waves, sway = rng.uniform(0, 6.3), rng.uniform(.7, 1.9), rng.uniform(.03, .16) * (.25 + 2.2 * root)
            for f in np.linspace(0, 1, 13):
                s = start + (length - start) * f
                x = s * R
                r = x * math.tan(open_)
                curl = hook * sag * f ** 3
                bend = sway * math.sin(phase + waves * 2 * math.pi * f) * f
                path.append(np.array((x + curl * .4 + bend * .5, math.cos(around) * r * .62, math.sin(around) * r + lift * x - sag * (x / max(reach, .1)) ** 2 * (1 + .6 * hook) + curl * .5 + bend)))
            for i in range(12):
                f0, f1 = i / 12, (i + 1) / 12
                def width(f):
                    w = (.050 * (1 - f) + .016) * fat * (1 - .45 * root)
                    neck = max((1 - abs(f - g) / .1) for g in gaps)
                    w *= 1 - max(0, neck) * min(1, root * 2.1)
                    return w + .030 * fat * bead * math.exp(-((f - .93) / .09) ** 2)
                w0, w1 = width(f0), width(f1)
                if max(w0, w1) > .009: capsule(D, axes, path[i], path[i + 1], max(w0, .004), max(w1, .004), .05)

        ob = field_mesh(D, origin, VOXEL, 4200, "splash")
        me = ob.data
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
        # planar, not polar: no seam to cross
        set_uv(me, "UV0", np.stack([co[:, 0] / 3.2, co[:, 2] / 1.6 + .5], 1))
        set_uv(me, "UV1", np.tile((0, zone), (len(co), 1)))
        set_uv(me, "UV2", np.tile((3.2, layer * .31 + .1), (len(co), 1)))
        obs.append(ob)
    export(join(obs, f"DI_Splash{k}"), f"DI_Splash{k}")


def build_blot():
    """Paint puddle on the floor: lobes, fingers and stray spots."""
    global VOXEL
    clear()
    keep, VOXEL = VOXEL, .016
    rng = np.random.default_rng(9)
    axes = [np.arange(-.9, 1.7, VOXEL), np.arange(-.8, .8, VOXEL), np.arange(-.06, .09, VOXEL)]
    obs = []
    for zone, scale, shift in ((0, 1, 0), (.5, .62, .3)):
        D = np.full([len(a) for a in axes], VOXEL * 4, np.float32)
        def blob(x, y, r): capsule(D, axes, np.array((x - r * .4, y, -r + .03 + .012 * zone)), np.array((x + r * .4, y, -r + .03 + .012 * zone)), r, r, .05)
        for _ in range(14): blob(shift + rng.normal(.2, .28) * scale, rng.normal(0, .17) * scale, rng.uniform(.1, .24) * scale)
        for _ in range(15):
            a = rng.normal(0, 1.1); r0, r1 = .3 * scale, rng.uniform(.55, 1.15) * scale
            p0 = np.array((shift + .2 + math.cos(a) * r0, math.sin(a) * r0 * .6, 0)); p1 = np.array((shift + .2 + math.cos(a) * r1, math.sin(a) * r1 * .6, 0))
            capsule(D, axes, p0, p1, .032 * scale, .012, .04); capsule(D, axes, p1, p1 + .001, .034 * scale, .034 * scale, .02)
        for _ in range(16): blob(shift + rng.normal(.35, .5), rng.normal(0, .33), rng.uniform(.03, .05))
        ob = field_mesh(D, np.array([a[0] for a in axes]), VOXEL, 1400, "blot")
        co = np.array([v.co for v in ob.data.vertices])
        set_uv(ob.data, "UV0", np.stack([co[:, 0] / 3 + .5, co[:, 1] / 1.6 + .5], 1))
        set_uv(ob.data, "UV1", np.tile((0, zone), (len(co), 1))); set_uv(ob.data, "UV2", np.tile((3, .2 + zone), (len(co), 1)))
        obs.append(ob)
    VOXEL = keep
    export(join(obs, "DI_Blot"), "DI_Blot")


# ---------------------------------------------------------------- masks

def build_textures(size=1024):
    """T_PaintMask: R brush streaks along u, G blotches, B spray dots. Tiles both ways. R and G are ranked, so a
    threshold of 0.3 always clears 30 percent of the paint."""
    rng = np.random.default_rng(77)
    fy, fx = np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size, indexing="ij")

    def shaped(power):
        spec = np.fft.fft2(rng.normal(size=(size, size))) * power
        spec[0, 0] = 0
        n = np.real(np.fft.ifft2(spec))
        return n / n.std()

    def rank(n):
        out = np.empty(size * size, np.float32)
        out[np.argsort(n, axis=None)] = np.linspace(0, 1, size * size)
        return out.reshape(size, size)

    def streaks(ax, lo, hi): return shaped(np.exp(-(fx / ax) ** 2) * np.exp(-(np.abs(fy) / hi) ** 2) * (1 - np.exp(-(fy / lo) ** 2)))
    streak = rank(streaks(2.2, 6, 26) + .75 * streaks(4, 25, 90) + .4 * streaks(9, 60, 220))
    f = np.hypot(fx, fy) + 1e-6
    blotch = rank(shaped(np.exp(-(f / 7) ** 2)) + .5 * shaped(np.exp(-(f / 20) ** 2)) + .22 * shaped(np.exp(-(f / 60) ** 2)))
    dots = np.zeros((size, size), np.float32)
    yy, xx = np.meshgrid(np.arange(size), np.arange(size), indexing="ij")
    for _ in range(900):
        cx, cy = rng.integers(0, size, 2); r = 1.6 + 9 * rng.random() ** 5
        m = int(r + 3); iy = np.arange(cy - m, cy + m + 1); ix = np.arange(cx - m, cx + m + 1)
        d = np.hypot(*np.meshgrid(iy - cy, ix - cx, indexing="ij"))
        sub = np.ix_(iy % size, ix % size)
        dots[sub] = np.maximum(dots[sub], np.clip((r - d) / 2 + .5, 0, 1))
    img = bpy.data.images.new("T_PaintMask", size, size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = "Non-Color"
    px = np.ones((size, size, 4), np.float32); px[..., 0], px[..., 1], px[..., 2] = streak, blotch, dots
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = os.path.join(TEX_DIR, "T_PaintMask.png"); img.file_format = "PNG"; img.save()


def run(names, build):
    """Builds each part and leaves a .done file per part for run.ps1."""
    for d in (FBX_DIR, TEX_DIR, PREVIEW_DIR):
        os.makedirs(d, exist_ok=True)
    for part in names:
        try:
            build(part)
            result = "built"
        except Exception:
            result = traceback.format_exc()
        open(os.path.join(PREVIEW_DIR, part + ".done"), "w").write(result)


if __name__ == "__main__":
    run("strokes,burst,splash1,splash2,splash3,splash4,splash5,blot,textures".split(",") if PARTS == ["all"] else PARTS,
        lambda part: build_splash(int(part[6:])) if part.startswith("splash") else globals()["build_" + part]())
