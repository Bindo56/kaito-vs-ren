"""Heavy landing out of a jump attack: down on one knee, a fist to the floor, then up through the front leg.

One clip runs from the last airborne frames to the stance, so nothing is blended on the frame the feet arrive:
  0 .. TOUCHDOWN        falling, the legs reach for the floor and the striking arm follows through downwards
  TOUCHDOWN             front foot down; the knee arrives one frame later and the fist two
  .. settle, hold       the hips sink past the pose, come back up a little, and the head lifts to the opponent
  .. end                the fist lets go, the front leg pushes up, the rear foot steps in under the stance
While the knee is on the floor the hips ride on the thigh (Kneel), so knee, toes, front foot and fist all stay put."""
import math
from mathutils import Euler, Vector
from pose_lib import blend, merged
from clips_basic import STANCE
from clips_moves import AIR

TOUCHDOWN = 8

# The legs stop first. Back, head and free arm come in after them: still up on HIT, thrown down past the pose on LOW, back on REST.

# rest joints of the shared rig, armature space
HIPS, HIP_R, ANKLE_R = Vector((0.0, 0.0, 0.87)), Vector((-0.09, 0.0, 0.87)), Vector((-0.172, 0.055, 0.09))
THIGH, SHIN = 0.4016, 0.3877


def _ease(t):
    return t * t * (3 - 2 * t)


def _out(t):
    return 1 - (1 - t) * (1 - t)


def _in(t):
    return t ** 1.6


def _line(t):
    return t


def _sample(keys, f):
    """keys: [(frame, pose, easing into it)]"""
    if f <= keys[0][0]:
        return keys[0][1]
    for (fa, a, _), (fb, b, ease) in zip(keys, keys[1:]):
        if f <= fb:
            return blend(a, b, ease((f - fa) / (fb - fa)))
    return keys[-1][1]


def _on_knee(pose, knee, ankle):
    """The pose with its right knee and ankle on the given spots: the hips keep their place over the floor and take the
    height the thigh leaves them."""
    knee, ankle = Vector(knee), Vector(ankle)
    ankle = knee + (ankle - knee).normalized() * SHIN
    hx, hy, _ = pose["hips"]
    turn = Euler([math.radians(a) for a in pose["hips_rot"]], 'XYZ').to_matrix()
    joint = HIPS + Vector((hx, hy, 0.0)) + turn @ (HIP_R - HIPS)
    flat = (joint - knee).xy.length
    height = knee.z + math.sqrt(max(THIGH * THIGH - flat * flat, 0.0))
    joint.z, lift = height, height - joint.z
    leg = {**pose["leg_R"], "ankle": tuple(ankle - ANKLE_R), "pole": tuple(knee - joint)}
    return {**pose, "hips": (hx, hy, lift), "leg_R": leg}


def landing(style):
    """style: poses and timing of one fighter, see KAITO and REN."""
    t = TOUCHDOWN
    down, sink, settle, hold, up, end = (t + n for n in style["beats"])
    knee, ankle = style["knee"], style["ankle"]

    def planted(pose):
        return _on_knee(pose, knee, ankle)

    hit, low, rest = planted(style["hit"]), planted(style["low"]), planted(style["rest"])
    keys = [(0, style["fall"], _line), (t - 2, style["reach"], _ease), (t, style["touch"], _line), (down, hit, _line),
            (sink, low, _out), (settle, rest, _ease), (hold, planted(style["look"]), _ease),
            (up, style["push"], _ease), (end - 5, style["step"], _line), (end, STANCE, _out)]
    out = []
    for f in range(end + 1):
        pose = _sample(keys, f)
        if down <= f <= hold:
            pose = planted(pose)
        out.append((f, {**pose, "balance": 0.0}))
    return dict(frames=end, loop=False, keys=out)


# ---------------------------------------------------------------- the shared landing; the fighters vary it below
FRONT = dict(ankle=(0.05, -0.29, 0.0), pole=(0.45, -1, 0.3), foot=(0.25, -1.0), pitch=0)   # the stance's own spot
FLOOR_FIST = dict(reach=(-0.10, -0.17, 0.115), elbow=(-0.9, 0.35, 0.1), hand=(0.0, -0.05, -1), knuckles=(1, 0, 0))
KNEE, TOES = (-0.135, 0.03, 0.040), (-0.165, 0.395, 0.203)

FALL = merged(AIR, hips=(0.0, 0.0, -0.10), hips_rot=(12, 0, 8), spine=(18, 0, 6), chest=(8, 0, 6), upperchest=(2, 0, 2),
              neck=(-14, 0, -8), head=(-14, 0, -8),
              arm_L=dict(reach=(0.36, -0.22, 1.02), elbow=(0.9, 0.5, -0.4), hand=(0.2, -0.7, 0.2), knuckles=(-0.3, 0.4, 1)),
              arm_R=dict(reach=(-0.10, -0.60, 0.74), elbow=(-0.8, 0.1, -0.5), hand=(0.0, -0.7, -0.7), knuckles=(1, 0, 0.1)),
              leg_L=dict(ankle=(0.06, -0.12, 0.26), pole=(0.3, -1, 0.1), foot=(0.25, -1.0), pitch=-25),
              leg_R=dict(ankle=(-0.07, 0.28, 0.34), pole=(-0.25, -1, 0.0), foot=(-0.1, -1.0), pitch=-35))
REACH = merged(FALL, hips=(0.0, 0.03, -0.13), hips_rot=(16, 0, 10), spine=(16, 0, 6),
               arm_L=dict(reach=(0.48, -0.02, 1.02), elbow=(0.7, 0.7, 0.1), hand=(0.5, 0.2, 0.0), knuckles=(-0.2, 0.2, 1)),
               arm_R=dict(reach=(-0.16, -0.48, 0.72)),
               leg_L={**FRONT, "ankle": (0.05, -0.27, 0.02), "pitch": -12},
               leg_R=dict(ankle=(-0.03, 0.34, 0.16), pitch=-40))
TOUCH = merged(REACH, hips=(0.0, 0.08, -0.27), hips_rot=(22, 0, 14), spine=(20, 0, 6), chest=(10, 0, 6), neck=(-10, 0, -8), head=(-6, 0, -8),
               arm_L=dict(reach=(0.52, 0.10, 0.98)), arm_R=dict(reach=(-0.13, -0.34, 0.37), hand=(0.0, -0.3, -0.95), knuckles=(1, 0, 0)),
               leg_L=FRONT, leg_R=dict(ankle=(0.0, 0.345, 0.115), pole=(-0.1, -1, -0.4), foot=(0.0, -1.0), pitch=-45))
HIT = merged(TOUCH, hips=(0.0, 0.14, 0.0), hips_rot=(24, -4, 18), spine=(16, -4, 6), chest=(8, -4, 6), neck=(-14, 0, -10), head=(-10, 0, -8),
             arm_R={**FLOOR_FIST, "reach": (-0.10, -0.19, 0.20)}, arm_L=dict(reach=(0.52, 0.14, 1.08)))
LOW = merged(HIT, hips=(0.0, 0.30, 0.0), hips_rot=(36, -6, 20), spine=(31, -6, 6), chest=(18, -6, 6), neck=(4, 0, -12), head=(16, 0, -10),
             arm_R=FLOOR_FIST, arm_L=dict(reach=(0.54, 0.28, 0.78), hand=(0.6, 0.5, -0.3)))
REST = merged(LOW, hips=(0.0, 0.25, 0.0), hips_rot=(30, -6, 20), spine=(23, -6, 6), chest=(12, -6, 6), neck=(-16, 4, -14), head=(-22, 4, -14),
              arm_L=dict(reach=(0.53, 0.22, 0.95)))
LOOK = merged(REST, hips=(0.0, 0.24, 0.0), spine=(22, -6, 6), neck=(-26, 4, -14), head=(-38, 4, -14))
PUSH = merged(STANCE, hips=(0.0, 0.07, -0.28), hips_rot=(12, 0, 0), spine=(15, 0, 0), chest=(6, 0, 0), neck=(-12, 0, 0), head=(-14, 0, 0),
              arm_L=dict(reach=(0.40, -0.18, 0.92), elbow=(0.8, 0.5, -0.4), hand=(0.1, -0.7, 0.3)),
              arm_R=dict(reach=(-0.20, -0.26, 0.66), elbow=(-0.7, 0.6, -0.3), hand=(0.0, -0.7, -0.4), knuckles=(0.8, 0.2, 0.6)),
              leg_L=FRONT, leg_R=dict(ankle=(-0.03, 0.335, 0.115), pole=(-0.3, -1, -0.2), foot=(-0.3, -0.9), pitch=-35))
STEP = merged(STANCE, hips=(0.0, 0.04, -0.15), hips_rot=(2, 0, -20), spine=(9, 0, -3),
              arm_L=dict(reach=(0.20, -0.40, 1.16)), arm_R=dict(reach=(-0.14, -0.31, 1.18)),
              leg_R=dict(ankle=(-0.075, 0.275, 0.02), pitch=-8))

SHARED = dict(fall=FALL, reach=REACH, touch=TOUCH, hit=HIT, low=LOW, rest=REST, look=LOOK, push=PUSH, step=STEP, knee=KNEE, ankle=TOES)

# Water: straight down and quiet, the free arm held low and long behind him, up again without a stop.
KAITO = {**SHARED, "beats": (1, 4, 9, 14, 23, 34)}

# Fire: slams in lower and wider, the free arm thrown high, holds it a moment longer.
_LOW_R = merged(LOW, hips=(0.0, 0.32, 0.0), hips_rot=(40, -9, 24), spine=(33, -8, 8),
                arm_L=dict(reach=(0.58, 0.26, 0.94), hand=(0.6, 0.5, 0.0)))
_REST_R = merged(_LOW_R, hips=(0.0, 0.27, 0.0), hips_rot=(33, -8, 24), spine=(25, -8, 8), chest=(12, -6, 6), neck=(-16, 6, -16), head=(-20, 6, -16),
                 arm_L=dict(reach=(0.54, 0.20, 1.15)))
REN = {**SHARED, "low": _LOW_R, "rest": _REST_R, "look": merged(_REST_R, hips=(0.0, 0.26, 0.0), neck=(-26, 6, -16), head=(-38, 6, -16)),
       "touch": merged(TOUCH, arm_L=dict(reach=(0.54, 0.04, 1.20))), "hit": merged(HIT, arm_L=dict(reach=(0.54, 0.10, 1.24))),
       "beats": (1, 4, 9, 17, 26, 37)}
