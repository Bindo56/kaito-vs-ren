"""Builds the Drive Rush paint meshes. Same helpers, axes and UV sets as drive_impact.py.

    blender -b --factory-startup -P drive_rush.py -- <parts> <fbx dir> <texture dir> <preview dir>

parts: all, or a comma list of rush_strokes, rush_cloud, rush_splat (see run.ps1). Origin at the runner's feet, X towards the
opponent; the cloud and the splat have theirs at the upper back.
"""
import math, os, sys
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import drive_impact as di
from drive_impact import Strokes, clear, set_uv, capsule, field_mesh, export, join, run, PARTS


def rush_strokes():
    clear()
    S = Strokes()

    # the trail: three bands that leave the runner's low back at one place and fan out, and one behind the rear leg
    S.add([(.2, .34, 1.02, .05), (-.55, .42, 1.12, .18), (-1.6, .5, 1.08, .24), (-2.75, .55, 1.2, .12)], 0, 0, .08, twist=.3, count=44)
    S.add([(.16, .3, .92, .04), (-.7, .36, .74, .12), (-1.9, .42, .76, .13), (-2.95, .5, .7, .03)], .5, .3, .33, twist=.35, count=44)
    S.add([(.22, .36, 1.14, .02), (-.65, .48, 1.42, .07), (-1.6, .55, 1.44, .09), (-2.3, .6, 1.56, .012)], .5, .55, .57, twist=.35, count=36)
    S.add([(-.3, .2, .42, .02), (-1.0, .28, .32, .08), (-2.0, .34, .24, .08), (-2.7, .4, .32, .01)], 0, .8, .79, twist=.3, count=36)
    S.finish("DR_Trail")

    # thin strokes that really cross in front of the body, then swing round behind it
    S.add([(.52, -.3, .86, .006), (.12, -.46, .72, .03), (-.45, -.4, .78, .04), (-1.15, -.1, 1.02, .034), (-1.9, .25, 1.5, .006)], .5, 0, .19, twist=.4, count=44)
    S.add([(.45, -.32, .3, .006), (0, -.48, .16, .026), (-.65, -.38, .17, .034), (-1.35, -.05, .42, .026), (-1.9, .2, .8, .005)], 0, .35, .41, twist=.4, count=40)
    S.add([(.42, .1, 1.42, .006), (-.15, .3, 1.62, .028), (-.95, .4, 1.68, .034), (-1.7, .45, 1.5, .006)], 1, .6, .62, twist=.4, count=36)
    S.finish("DR_Wraps")

    # the kick-off: short wedges thrown back and up from the pushing foot, spread in depth
    rng = np.random.default_rng(14)
    for k, up in enumerate((.04, .16, .3, .48, .72)):
        far = (1.25, 1.05, 1.15, .8, .6)[k]; deep = (-.3, .28, -.05, .32, .12)[k]
        S.add([(-.12, deep * .2, .05, .02), (-.12 - far * .4, deep * .6, .06 + up * far * .3, .075), (-.12 - far, deep, .05 + up * far, .012)],
              (0, .5, 0, .5, 1)[k], k / 6, rng.random(), twist=.25, count=22)
    S.finish("DR_Kick")


def finish_field(fields, axes, name, target):
    """fields: (zone, field). One mesh with flat colour zones, mapped straight on from the camera."""
    obs = []
    for zone, D in fields:
        ob = field_mesh(D, np.array([a[0] for a in axes]), di.VOXEL, target, "p")
        co = np.array([v.co for v in ob.data.vertices])
        set_uv(ob.data, "UV0", np.stack([co[:, 0] / 1.8 + .6, co[:, 2] / 1.8 + .5], 1))
        set_uv(ob.data, "UV1", np.tile((0, zone), (len(co), 1)))
        set_uv(ob.data, "UV2", np.tile((1.8, .2 + zone * .5), (len(co), 1)))
        obs.append(ob)
    export(join(obs, name), name)


def rush_cloud():
    """A blot of ink pressed against the back: a lumpy middle and short brush tails that all lean backwards."""
    clear()
    di.VOXEL = .017
    rng = np.random.default_rng(23)
    axes = [np.arange(-1.15, .5, di.VOXEL), np.arange(-.2, .2, di.VOXEL), np.arange(-.75, .85, di.VOXEL)]
    D = np.full([len(a) for a in axes], di.VOXEL * 4, np.float32)
    for _ in range(22):
        x, z, r = rng.uniform(-.34, .06), rng.uniform(-.2, .3), rng.uniform(.09, .15)
        capsule(D, axes, np.array((x, 0, z)), np.array((x - .1, .02, z + .02)), r, r * .85, .09)
    for k in range(30):
        a = math.radians(50 + 255 * (k + rng.uniform(-.35, .35)) / 29)
        back = max(0, -math.cos(a))
        r1 = rng.uniform(.36, .5) + back * rng.uniform(.1, .42)
        p0 = np.array((-.14 + math.cos(a) * .18, 0, .05 + math.sin(a) * .2)); p1 = np.array((-.16 + math.cos(a) * r1 - .08, .03, .07 + math.sin(a) * r1))
        capsule(D, axes, p0, p1, rng.uniform(.06, .1), .007, .035)
    finish_field([(0, D)], axes, "DR_Cloud", 2600)


def rush_splat():
    """Paint knocked off the back by the sprint: a fat blot with fingers and loose beads, all thrown backwards."""
    clear()
    di.VOXEL = .016
    axes = [np.arange(-1.5, .3, di.VOXEL), np.arange(-.22, .22, di.VOXEL), np.arange(-.8, .85, di.VOXEL)]
    fields = []
    for zone, seed, size, lift in ((0, 5, 1.0, .08), (.5, 18, .72, -.1)):
        rng = np.random.default_rng(seed)
        D = np.full([len(a) for a in axes], di.VOXEL * 4, np.float32)
        y = -.05 if zone else .03
        for _ in range(9):
            x, z, r = rng.uniform(-.5, -.02) * size, rng.normal(lift, .11) * size, rng.uniform(.08, .15) * size
            capsule(D, axes, np.array((x, y, z)), np.array((x - .1, y, z * 1.15)), r * .8, r * .7, .06)
        for k in range(12):
            a = math.pi + np.clip(rng.normal(0, .32), -.6, .6); far = rng.uniform(.65, 1.3) * size; bend = rng.uniform(-.12, .16)
            path = [np.array((-.08 + math.cos(a) * far * f, y + .05 * f, lift * size + math.sin(a) * far * f + bend * f * f)) for f in (.15, .5, .8, 1)]
            w = rng.uniform(.03, .055) * size
            for i, (r0, r1) in enumerate(((w * 1.3, w), (w, w * .45), (w * .45, w * .95))):
                capsule(D, axes, path[i], path[i + 1], r0, r1, .045)
            if k % 3 == 0:
                bead = path[-1] + (path[-1] - path[-2]) * .55
                capsule(D, axes, bead, bead + .004, w * .8, w * .7, .01)
        fields.append((zone, D))
    finish_field(fields, axes, "DR_Splat", 2600)


run("rush_strokes,rush_cloud,rush_splat".split(",") if PARTS == ["all"] else PARTS, lambda part: globals()[part]())
