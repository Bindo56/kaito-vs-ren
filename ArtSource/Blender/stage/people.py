"""
The crowd, the walkers, the birds, the loose pages and the steam. What a point does is written into its colour and extra UVs:

    crowd   colour (height over the feet 0..1, phase, frame 0 calm / 1 cheering or the other step)   uv1 (cheers from, 0)
    walker  the same, uv1 (where on the way it starts in metres, speed in metres a second, minus towards the camera)
    flyer   colour (1 bird, 0.6 page, 0.2 steam; phase; frame 0 sitting / 0.5 wings up / 1 wings down)   uv1, uv2 its middle
"""

from street import *

SKIN = flat("skin", "#f3ede2")
EYE = flat("eye", "#121116")
CHEEK = flat("cheek", "#a9a59d")
for part in (EYE, CHEEK):
    part.same_as = "skin"  # drawn on the face, without an outline of its own

POSES = dict(
    stand=((0.25, 0.02, 1.13), (0.27, -0.08, 0.88)),
    walk=((0.25, 0.08, 1.13), (0.27, -0.10, 0.90)),
    cheer=((0.33, -0.05, 1.66), (0.27, -0.10, 1.95)),
    fists=((0.30, -0.12, 1.22), (0.22, -0.28, 1.50)),
    phone=((0.24, -0.12, 1.14), (0.12, -0.36, 1.42)),
    pocket=((0.29, 0.05, 1.13), (0.17, -0.08, 0.93)),
)


class Body(M2):
    """People are small in the picture: rounder parts get fewer faces."""

    def ball(s, c, r, mat, sx=1, sz=1, n=7):
        s.lathe(c, [(r * math.sin(math.pi * k / 4) + 1e-4, -r * sz * math.cos(math.pi * k / 4)) for k in range(5)], mat, 7, sx=sx)


class Look:
    """How somebody is dressed. The same look is built once for every frame, so only the pose changes."""

    def __init__(self, r):
        self.girl = r.random() < 0.45
        self.child = r.random() < 0.12
        self.size = r.uniform(0.94, 1.05) * (0.66 if self.child else 0.95 if self.girl else 1)
        self.top, self.leg = r.choice([WH, LG, GY, DK, BL, WH]), r.choice([DK, BL, GL, GY])
        self.hair, self.shoe = r.choice([BL, BL, DK, GY]), r.choice([WH, BL])
        self.skirt = self.girl and r.random() < 0.6
        self.coat = r.choice([DK, GY, LG]) if r.random() < 0.5 else None
        self.long_hair = r.choice(["down", "tail", "buns"]) if self.girl else None
        self.hat = None if self.girl else r.choice([None, None, "cap", "beanie", "headband"])
        self.bag = r.choice(["pack", "shoulder", None, None])
        self.scarf = r.random() < 0.3
        self.glasses = r.random() < 0.2
        self.bare = r.random() < 0.4
        self.side = r.choice((-1, 1))
        self.fringe = [r.uniform(-0.01, 0.01) for _ in range(6)]


def person(look, pose, step=0.0, open_mouth=False, frame=0.0, phase=0.0):
    m = Body("person")
    m.M = Matrix.Scale(look.size, 4)
    m.move = lambda p: (min(1, max(0, p[2] / 2.0)), phase, frame)
    wide = 1.25 if look.girl else 1.45
    top, sk = look.top, SKIN
    for s, f in ((-1, step), (1, -step)):
        knee, ankle = V3((s * 0.09, f * 0.45 - 0.02, 0.47)), V3((s * 0.1, f + 0.02, 0.08))
        cloth = sk if look.skirt else look.leg
        m.tube((s * 0.085, 0, 0.9), knee, 0.088, 0.062, cloth, 6, False)
        m.ball(knee, 0.063, cloth, n=8)
        m.tube(knee, ankle, 0.06, 0.045, cloth, 6, False)
        if look.skirt:
            m.tube(knee.lerp(ankle, 0.35), ankle, 0.056, 0.047, BL, 6, False)
        m.lathe((s * 0.1, f - 0.045, 0.0), [(0.075, 0), (0.08, 0.05), (0.05, 0.1), (0.01, 0.115)], look.shoe, 7, sx=0.62)
    if look.skirt:
        m.lathe((0, 0, 0), [(0.2, 0.6), (0.115, 0.98)], look.leg, 10, sx=1.25)
    m.lathe((0, 0, 0), [(0.12, 0.84), (0.128, 0.92), (0.115, 1.05), (0.138, 1.24), (0.135, 1.36), (0.095, 1.43), (0.055, 1.47)], top, 10, sx=wide)
    if look.coat:
        m.lathe((0, 0, 0), [(0.15, 0.66), (0.142, 0.92), (0.13, 1.05), (0.15, 1.24), (0.146, 1.36), (0.105, 1.44)], look.coat, 10, sx=wide)
        m.quad((-0.055, -0.155, 0.68), (0.055, -0.155, 0.68), (0.045, -0.148, 1.38), (-0.045, -0.148, 1.38), top)
    m.tube((0, 0.0, 1.43), (0, -0.01, 1.54), 0.045, 0.045, sk, 6, False)
    if look.scarf:
        m.lathe((0, -0.005, 1.43), [(0.1, 0), (0.115, 0.04), (0.08, 0.09)], look.leg if look.leg is not top else WH, 10)
        m.quad((0.02, -0.13, 1.16), (0.1, -0.135, 1.16), (0.09, -0.11, 1.46), (0.02, -0.11, 1.46), look.leg if look.leg is not top else WH)
    sleeve = look.coat or top
    for s in (-1, 1):
        elbow, hand = POSES[pose if pose not in ("cheer", "phone") or s == look.side or (pose == "cheer" and not look.bag) else "stand"]
        shoulder = V3((s * 0.165 * wide / 1.45, 0, 1.37))
        swing = step * 0.9 * s if pose == "walk" else 0
        elbow, hand = V3((elbow[0] * s, elbow[1] + swing * 0.5, elbow[2])), V3((hand[0] * s, hand[1] + swing, hand[2]))
        m.ball(shoulder, 0.058, sleeve, n=8)
        m.tube(shoulder, elbow, 0.056, 0.046, sleeve, 6, False)
        m.ball(elbow, 0.046, sleeve, n=8)
        m.tube(elbow, hand, 0.038 if look.bare else 0.044, 0.028 if look.bare else 0.036, sk if look.bare else sleeve, 6, False)
        m.ball(hand + (hand - elbow).normalized() * 0.04, 0.036, sk, 1, 1.25, n=8)
        if pose == "phone" and s == look.side:
            m.box(s * 0.12 - 0.045, s * 0.12 + 0.045, -0.43, -0.415, 1.40, 1.57, BL)
    head(m, look, open_mouth)
    if look.bag == "pack":
        m.box(-0.14, 0.14, 0.12, 0.26, 1.0, 1.42, BL if top is not BL else GY)
        for s in (-1, 1):
            m.tube((s * 0.1, -0.14, 1.36), (s * 0.1, -0.13, 1.02), 0.013, 0.013, BL, 4)
    elif look.bag:
        m.tube((-0.14, -0.13, 1.4), (0.2, -0.11, 0.95), 0.012, 0.012, BL, 4)
        m.box(0.2, 0.32, -0.12, 0.12, 0.72, 0.95, WH if top is not WH else DK)
    return m


def head(m, look, open_mouth):
    """A drawn face: a smooth oval, two tall eyes, brows, a mouth, and hair in a few clear shapes."""
    m.lathe((0, -0.015, 1.64), [(0.012, -0.135), (0.05, -0.118), (0.08, -0.055), (0.09, 0.02), (0.075, 0.09), (0.01, 0.125)], SKIN, 12, sx=0.95)
    for s in (-1, 1):
        x = s * 0.036
        m.quad((x - 0.0105, -0.1055, 1.622), (x + 0.0105, -0.1055, 1.622), (x + 0.0105, -0.1065, 1.664), (x - 0.0105, -0.1065, 1.664), EYE)
        m.quad(
            (x - 0.022, -0.105, 1.682 + s * 0.002),
            (x + 0.022, -0.105, 1.682 - s * 0.002),
            (x + 0.022, -0.105, 1.690 - s * 0.002),
            (x - 0.022, -0.105, 1.690 + s * 0.002),
            EYE,
        )
        m.ball((s * 0.086, 0, 1.63), 0.018, SKIN, 0.6, 1.3, 6)
        if look.glasses:
            m.ring((x, -0.108, 1.643), (0, 1, 0), 0.028, 0.0035, EYE, 7)
    if open_mouth:
        m.quad((-0.022, -0.098, 1.562), (0.022, -0.098, 1.562), (0.028, -0.1, 1.594), (-0.028, -0.1, 1.594), EYE)
    else:
        m.quad((-0.018, -0.099, 1.574), (0.018, -0.099, 1.574), (0.018, -0.0995, 1.580), (-0.018, -0.0995, 1.580), EYE)
    hair = look.hair
    m.lathe((0, 0.012, 1.665), [(0.094, -0.05), (0.103, 0.02), (0.092, 0.08), (0.05, 0.118), (0.005, 0.13)], hair, 11, sx=0.95)
    for k, dx in enumerate(look.fringe):
        a = -0.07 + k * 0.028
        m.tri((a - 0.02, -0.094, 1.738), (a + 0.022, -0.094, 1.738), (a + dx, -0.112, 1.692), hair)
    if look.long_hair == "down":
        m.lathe((0, 0.035, 1.6), [(0.06, -0.2), (0.1, -0.1), (0.105, 0.05)], hair, 12, sx=0.95)
    elif look.long_hair == "tail":
        m.tube((0, 0.1, 1.7), (0, 0.17, 1.62), 0.03, 0.04, hair, 7)
        m.tube((0, 0.17, 1.62), (0, 0.15, 1.4), 0.04, 0.008, hair, 7)
    elif look.long_hair == "buns":
        for s in (-1, 1):
            m.ball((s * 0.075, 0.03, 1.78), 0.045, hair, n=8)
    if look.hat == "cap":
        m.lathe((0, 0.005, 1.7), [(0.108, 0), (0.1, 0.06), (0.06, 0.1), (0.005, 0.11)], look.top, 12)
        m.box(-0.075, 0.075, -0.19, -0.08, 1.7, 1.712, look.top)
    elif look.hat == "beanie":
        m.lathe((0, 0.005, 1.7), [(0.113, 0), (0.113, 0.03), (0.1, 0.08), (0.05, 0.13), (0.005, 0.14)], look.leg, 12)
    elif look.hat == "headband":
        m.lathe((0, 0.005, 1.695), [(0.107, 0), (0.107, 0.028)], WH if hair is not WH else DK, 12)


def place(m, x, y, turn, uv1, scale=1.0):
    """Stands a finished mesh somewhere and gives all of it the same extra UV."""
    up = 0.1 if abs(x) > W2 - 1.7 and y > 4.6 else 0.0
    move = Matrix.Translation((x, y, up)) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(scale, 4)
    turned = move.to_3x3()
    m.v = [move @ p for p in m.v]
    m.nr = [n if n is None else turned @ n for n in m.nr]
    m.uv1 = [uv1] * len(m.v)
    return m


def crowd():
    r = random.Random(77)
    out = CHUNKS["Crowd"]
    # two loose rows on the pavement, with gaps that show the shops, and a few on the far side of the wide street
    spots = []
    for s in (-1, 1):
        x = W2 - 0.9
        while x < 17:
            spots.append((s * x, r.uniform(4.95, 5.35), 0.0))
            if r.random() < 0.35:
                spots.append((s * (x + r.uniform(0.2, 0.4)), r.uniform(5.65, 5.95), 0.0))
            x += r.uniform(0.5, 1.15) if r.random() < 0.8 else r.uniform(1.4, 2.0)
    for i in range(9):
        spots.append((-9 + i * 2.2 + r.uniform(-0.5, 0.5), BACK_Y + r.uniform(0.6, 1.2), math.pi))
    for x, y, turn in spots:
        look, phase = Look(r), r.random()
        calm = r.choice(["stand", "phone", "phone", "pocket", "fists"])
        turn += -0.03 * x + r.uniform(-0.3, 0.3)
        excited = (r.uniform(0.15, 0.95), 0.0)
        for pose, frame in ((calm, 0.0), ("phone" if calm == "phone" and r.random() < 0.5 else "cheer", 1.0)):
            out.append(place(person(look, pose, 0.0, frame > 0, frame, phase), x, y, turn, excited))
    # passers-by up the narrow street: they come out of one end of their way and go off at the other
    for i in range(22):
        look, phase, away = Look(r), r.random(), r.random() < 0.5
        x = r.choice((-1, 1)) * (r.uniform(0.6, 2.4) if i % 3 else r.uniform(2.9, 3.9))
        way = (r.uniform(0.0, 46.0), (1 if away else -1) * r.uniform(0.9, 1.35))
        for step, frame in ((0.22, 0.0), (-0.22, 1.0)):
            m = place(person(look, "walk", step, False, frame, phase), x, 20, math.pi if away else 0.0, way)
            out.append(m)


def flyer(m, middle, kind, frame, phase):
    m.c = [(kind, phase, frame)] * len(m.v)
    m.uv1, m.uv2 = [(middle[0], middle[1])] * len(m.v), [(middle[2], phase)] * len(m.v)
    CHUNKS["Flyers"].append(m)


def birds():
    r = random.Random(5)
    perches = [(V3(p) + V3((0, 0, 0.02))) for p in perch[2:-2]]
    perches += [V3((x, 5.2, z)) for x, z in ((-6.9, 7.12), (-7.8, 7.12), (6.7, 7.12), (7.1, 7.12))]  # on the lamps of the big boards
    perches += [V3((x, 6.02, 4.10)) for x in (-10.4, -9.9, 10.2, 11.0, 12.1)]
    for p in perches:
        turn, phase = Matrix.Translation(p) @ Matrix.Rotation(r.uniform(-1, 1) + r.choice((0, math.pi)), 4, "Z"), r.random()
        for frame in (0.0, 0.5, 1.0):
            m = M2("bird")
            m.M = turn @ Matrix.Scale(1.15, 4)
            if frame == 0:
                m.lathe((0, 0, 0.1), [(0.01, -0.09), (0.055, -0.05), (0.06, 0.02), (0.035, 0.09), (0.045, 0.12), (0.035, 0.17), (0.005, 0.19)], BL, 9)
                m.tri((0, -0.03, 0.25), (0, -0.12, 0.22), (0, -0.03, 0.21), BL)
                m.quad((-0.03, 0.03, 0.08), (0.03, 0.03, 0.08), (0.03, 0.13, -0.06), (-0.03, 0.13, -0.06), BL)
            else:
                lift = 0.36 if frame == 0.5 else -0.2
                m.tube((0, -0.17, 0), (0, 0.1, 0.01), 0.05, 0.035, BL, 7)
                m.tri((0, -0.17, 0.02), (0, -0.27, -0.01), (0.02, -0.17, -0.02), BL)
                m.quad((-0.05, 0.08, 0), (0.05, 0.08, 0), (0.08, 0.26, 0.02), (-0.08, 0.26, 0.02), BL)
                for s in (-1, 1):
                    a, b = 0.1 + lift * 0.6, 0.1 + lift
                    m.quad((0, -0.1, 0.02), (s * 0.26, -0.14, a), (s * 0.24, 0.06, a), (0, 0.07, 0.02), BL)
                    m.quad((s * 0.26, -0.14, a), (s * 0.58, -0.02, b), (s * 0.5, 0.1, b - 0.02), (s * 0.24, 0.06, a), BL)
            flyer(m, p, 1.0, frame, phase)


def pages():
    r = random.Random(9)
    for i in range(18):
        p = V3((r.uniform(-9, 9), r.choice((r.uniform(1.6, 3.1), r.uniform(-3.4, -2.6), r.uniform(4.5, 6))), 0.03))
        if p.y > 4 and abs(p.x) > W2 - 1.7:
            p.z = 0.13
        m = M2("page")
        m.M = Matrix.Translation(p) @ Matrix.Rotation(r.uniform(0, 6.28), 4, "Z") @ Matrix.Translation((-0.15, -0.21, 0))
        for k in range(4):
            a, b = k / 4, (k + 1) / 4
            f = lambda t: 0.012 + 0.03 * math.sin(t * 5) ** 2
            m.quad((a * 0.3, 0, f(a)), (b * 0.3, 0, f(b)), (b * 0.3, 0.42, f(b)), (a * 0.3, 0.42, f(a)), poster(i), uv=((a, 0), (b, 0), (b, 1), (a, 1)))
        flyer(m, p, 0.6, 0.0, r.random())


def steam():
    """Puffs out of the noodle shops, one after the other."""
    for x, y, z in ((-4.05, 7.9, 3.1), (-12.6, 5.9, 3.2), (12.9, 5.9, 3.2)):
        for i in range(5):
            m, p = M2("puff"), V3((x + 0.05 * i, y, z))
            m.M = Matrix.Translation(p)
            for dx, dz, q in ((0, 0, 0.15), (0.14, 0.05, 0.11), (-0.13, 0.03, 0.12), (0.03, 0.14, 0.11)):
                m.ball((dx, 0, dz), q, WH, n=9)
            flyer(m, p, 0.2, 0.0, i / 5)


crowd()
birds()
pages()
steam()
