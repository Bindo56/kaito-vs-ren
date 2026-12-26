"""Step 24: the few face shapes the entrances need, as shape keys on the finished body: lids that close, and a light grin.

Called by export_unity.py after proportions.reshape, because the measurements below are taken on the game's head. The face at rest
is the Basis and does not change. A lid goes round the eyeball, not straight through it, so it gets a key half way as well:
  LidsHalf, Lids   upper lids half down and closed (the lower lids stay)
  Grin             corners of the mouth up and out, more on the fighter's left
ModularOutfit.SetFace mixes them.
"""
import math
import numpy as np

# The opening of the eye in metres: distance from the middle of the face, height of the upper and of the lower rim.
RIMS = np.array([(.0205, 1.7278, 1.7275), (.0225, 1.7302, 1.7272), (.0248, 1.7322, 1.7276), (.0280, 1.7343, 1.7271), (.0320, 1.7356, 1.7263),
                 (.0355, 1.7361, 1.7259), (.0433, 1.7361, 1.7262), (.0480, 1.7348, 1.7281), (.0512, 1.7330, 1.7314), (.0530, 1.7322, 1.7320)])
CREASE, THICK = 1.7480, .0012                               # height up to which the skin over the eye goes along; thickness of a lid
CORNER, CHEEK = np.array((.0245, 1.6500)), np.array((.036, 1.674))


def smooth(t):
    t = min(max(t, 0.0), 1.0)
    return t * t * (3 - 2 * t)


def lid(p, much, eye, front):
    x, y, z = abs(p[0]), p[1], p[2]
    if x < RIMS[0, 0] or x > RIMS[-1, 0] or z > CREASE or y > -.095:
        return p
    upper, lower = np.interp(x, RIMS[:, 0], RIMS[:, 1]), np.interp(x, RIMS[:, 0], RIMS[:, 2])
    if z < upper - .0012:
        return p
    share = min(max((CREASE - z) / (CREASE - upper), 0.0), 1.0)
    share *= share * (3 - 2 * share) * .35 + .65
    z -= (upper - lower + .0002) * share * much
    wide = .0225                                            # over the round of the eye
    off = ((x - eye[0]) ** 2 + ((z - eye[1]) * .9) ** 2) / wide ** 2
    skin = front - THICK + wide * (1 - math.sqrt(max(0.0, 1 - off)))
    corner = smooth(min(x - RIMS[0, 0], RIMS[-1, 0] - x) / .007)
    return np.array((p[0], y + (min(y, skin) - y) * min(share * much * 2, share) * corner, z))


def grin(p):
    own, side = 1.0 if p[0] > 0 else .6, math.copysign(1, p[0])
    q = np.array((abs(p[0]), p[2]))
    corner = math.exp(-((q - CORNER) ** 2).sum() / (2 * .0085 ** 2)) * own
    cheek = math.exp(-((q - CHEEK) ** 2).sum() / (2 * .012 ** 2)) * own
    return p + np.array((side * .0075 * corner, .0035 * corner - .0040 * cheek, .0115 * corner + .0040 * cheek))


def points(o):
    co = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def face_shapes(objects, log=print):
    body = objects["Body"]
    ball, cornea = points(objects["Eyeballs"]), points(objects["Cornea"])
    ball, cornea = ball[ball[:, 0] > 0], cornea[cornea[:, 0] > 0]
    eye = [(ball[:, k].min() + ball[:, k].max()) / 2 for k in (0, 2)]
    front = cornea[:, 1].min()
    head = body.vertex_groups["Head"].index
    basis = np.empty(len(body.data.vertices) * 3)
    body.data.shape_keys.reference_key.data.foreach_get("co", basis)
    basis = basis.reshape(-1, 3)
    face = [v.index for v in body.data.vertices if basis[v.index][1] < -.06 and v.groups and max(v.groups, key=lambda g: g.weight).group == head]
    for name, change in (("LidsHalf", lambda p: lid(p, .5, eye, front)), ("Lids", lambda p: lid(p, 1.0, eye, front)), ("Grin", grin)):
        co = basis.copy()
        for i in face:
            moved = change(basis[i])
            if np.abs(moved - basis[i]).max() > 2e-5:
                co[i] = moved
        body.shape_key_add(name=name, from_mix=False).data.foreach_set("co", co.ravel())
        log("face shape", name, "points moved", int((np.abs(co - basis).max(1) > 0).sum()), "furthest", round(float(np.linalg.norm(co - basis, axis=1).max()), 4))
