"""Raka's stealth stance and walk, hand-keyed: hips half lowered, torso forward, feet nearly on one line, weapon off the ground."""
import math
from rig import BONES, JOINTS, pose_matrices

PARENT = {name: parent for name, _, _, parent in JOINTS}
IDLE, STEP = 90, 26  # frames per loop
STANCE = .55         # share of the cycle a foot stays planted
FRONT, BACK = .46, -.44
SPEED = (FRONT - BACK) / (STANCE * STEP / 30)  # m/s at clip speed 1; "CrouchWalk" in CharacterAnim.cs


def world(pose):
    """Hip offset and armature-space rotation of every bone, as mocap.write() wants them."""
    offset, local = pose_matrices(pose)
    turned = {}
    for bone in BONES:
        parent = PARENT[bone]
        turned[bone] = turned[parent] @ local[bone] if parent else local[bone]
    return offset, turned


def ease(t):
    return t * t * (3 - 2 * t)


def foot(phase):
    """(outward, forward, up, pitch, yaw) of one foot: flat, then rolling over the toes, then a low swing."""
    if phase < STANCE:
        t = phase / STANCE
        heel = max(0, (t - .55) / .45) ** 1.5
        return -.035, FRONT + (BACK - FRONT) * t, .105 * heel, 38 * heel, 8
    t = (phase - STANCE) / (1 - STANCE)
    return -.035, BACK + (FRONT - BACK) * ease(t), .105 * (1 - t) + .10 * math.sin(math.pi * t), 38 * (1 - ease(min(1, t * 1.3))) - 8 * math.sin(math.pi * t), 8


def walk(frame):
    p = frame / STEP
    turn, bob = math.cos(2 * math.pi * p), math.cos(4 * math.pi * p)  # turn is 1 when the left foot lands
    return dict(
        move=(.012 * math.sin(2 * math.pi * p), .02, -.215 - .014 * bob), hips=(16, 0, -5 * turn), spine=(13, 0, 4 * turn), chest=(9, 0, 5 * turn), neck=(-12, 0, -2 * turn), head=(-20, 0, -2 * turn),
        upperarmL=(38 - 12 * turn, 14, 0), forearmL=(58 - 6 * turn, -12, 0), upperarmR=(18 + 8 * turn, 16, 0), forearmR=(84 + 4 * turn, -6, 0), handR=(12, 0, 0),
        legL=foot(p % 1), legR=foot((p + .5) % 1))


def idle(frame):
    breath = math.sin(2 * math.pi * frame / IDLE)
    return dict(
        move=(0, .03, -.25 + .006 * breath), hips=(15, 0, -10), spine=(13 + breath, 0, 4), chest=(9 + 1.5 * breath, 0, 6), neck=(-12, 0, 0), head=(-21 - 2 * breath, 0, 0),
        upperarmL=(34 + breath, 14, 0), forearmL=(62, -12, 0), upperarmR=(16 - breath, 16, 0), forearmR=(86, -6, 0), handR=(12, 0, 0),
        legL=(-.01, .25, 0, 0, 6), legR=(.0, -.27, .085, 32, 14))


def build():
    return dict(CrouchIdle=[world(idle(f)) for f in range(IDLE + 1)], CrouchWalk=[world(walk(f)) for f in range(STEP + 1)])
