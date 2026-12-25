"""Ren's own strikes: Thunder Step (236K), Blazing Heel (SA1) and Inferno Dragon (SA3, CA)."""
from clips_feel_reactions import knockdowns
from clips_getup import over_the_hand
from pose_lib import merged
from clips_basic import STANCE
from clips_air import DIP
from clips_moves import RF_DIP, RF_FALL
from clips_feel import strike, HK_CHAMBER, HK_OUT, HK_SETTLE, HK_FOLLOW, _ease, _ease_out, _swing
from clips_feel_specials import sampled, RF_TOP
from clips_feel_kaito import HR_DIG, HR_LOW, HR_MID, HR_TOP, cock

# ---------------------------------------------------------------- Thunder Step: a stamping step, then the heel whips over high
TS_LOAD = merged(HK_CHAMBER, hips=(0.02, -0.20, -0.14), hips_rot=(4, 4, 4), spine=(8, 0, 2),
                 arm_L=dict(reach=(0.30, -0.52, 1.30)), arm_R=dict(reach=(-0.40, -0.10, 1.24)),
                 leg_L=dict(ankle=(0.05, -0.50, 0.0)), leg_R=dict(ankle=(-0.22, -0.10, 0.56), pole=(-0.5, -1.0, 0.5)))
TS_HIT = merged(HK_OUT, hips=(0.03, -0.38, -0.04), hips_rot=(-4, 30, 80), spine=(-18, 0, 8), chest=(-12, 0, 8),
                leg_L=dict(ankle=(0.05, -0.48, 0.0)), leg_R=dict(ankle=(-0.03, -1.24, 1.10)))
TS_SETTLE = merged(TS_HIT, leg_R=dict(ankle=(-0.01, -1.20, 1.07)))
TS_FOLLOW = merged(HK_FOLLOW, hips=(0.02, -0.32, -0.10), leg_R=dict(ankle=(0.12, -0.70, 0.60)))

# ---------------------------------------------------------------- Blazing Heel: four kicks from one planted leg
BH_LOAD = merged(HK_CHAMBER, hips=(0.02, -0.24, -0.08), hips_rot=(0, 16, 50), spine=(-8, 0, 4),
                 leg_L=dict(ankle=(0.05, -0.46, 0.0), foot=(0.9, -0.3), pole=(0.9, -0.5, 0.0)),
                 leg_R=dict(ankle=(-0.10, -0.60, 0.84), pole=(0.6, -0.8, 0.5)))
BH_LOW = merged(TS_HIT, hips=(0.03, -0.36, -0.07), leg_R=dict(ankle=(-0.03, -1.25, 0.98)))
BH_MID = merged(TS_HIT, leg_R=dict(ankle=(-0.03, -1.25, 1.07)))
BH_HIGH = merged(TS_HIT, leg_R=dict(ankle=(-0.03, -1.23, 1.16)))


def spun(pose, turn):
    return merged(pose, turn=turn)


CLIPS = {
    **knockdowns(over_the_hand),  # quicker on his feet than Kaito, who rolls over his side
    "236LK": strike(TS_LOAD, TS_HIT, TS_SETTLE, TS_FOLLOW, 12, 3, 20, "leg_R", swing=3),
    "236MK": strike(TS_LOAD, TS_HIT, TS_SETTLE, TS_FOLLOW, 16, 3, 18, "leg_R", swing=4),
    "236HK": strike(TS_LOAD, TS_HIT, TS_SETTLE, TS_FOLLOW, 25, 3, 16, "leg_R", swing=4),
    "236KK": strike(TS_LOAD, TS_HIT, TS_SETTLE, TS_FOLLOW, 13, 3, 20, "leg_R", swing=3),
    "SA1": sampled(52, [
        (0, STANCE, _ease), (3, HK_CHAMBER, _ease_out), (6, BH_LOW, _swing), (7, BH_LOW, _ease), (8, BH_LOAD, _ease_out), (9, BH_MID, _swing),
        (10, BH_MID, _ease), (11, BH_LOAD, _ease_out), (12, BH_LOW, _swing), (13, BH_LOW, _ease), (14, BH_LOAD, _ease_out), (15, BH_HIGH, _swing),
        (19, TS_SETTLE, _ease_out), (29, HK_FOLLOW, _ease), (52, STANCE, _ease)]),
}
# Two full turns on the way up, one between the second and third blow and one before the last: every blow faces the opponent.
CLIPS["SA3"] = CLIPS["CA"] = sampled(59, [
    (0, spun(STANCE, 0.0), _ease), (3, spun(RF_DIP, 0.0), _ease_out), (6, spun(HR_DIG, 0.0), _swing), (8, spun(cock(HR_LOW), 0.0), _ease_out),
    (10, spun(HR_LOW, 0.0), _swing), (14, spun(HR_MID, 360.0), _ease), (18, spun(HR_TOP, 720.0), _ease),
    (21, spun(RF_TOP, 720.0), _ease_out), (26, spun(RF_TOP, 720.0), _ease), (34, spun(RF_FALL, 720.0), _ease), (43, spun(DIP, 720.0), _ease_out),
    (59, spun(STANCE, 720.0), _ease)])
