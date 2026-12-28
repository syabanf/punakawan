"""Raka in the air, hand-keyed: hovering, gliding, rushing fist first, braking, spinning out of the way, diving and fighting.

The game tips the whole body forward with speed, so the flying clips are written upright: an arm that points up here
points ahead in the air. Loops never repeat on one beat; every limb answers the trunk a little later than the one before.
"""
import math
from sneak import world

LOOP = 90  # frames


def wave(frame, turns=1, late=0.):
    return math.sin(2 * math.pi * (turns * frame / LOOP - late))


def hover(f):
    """He stands in the air like a man who owns it: chest open, one knee drawn up, arms out from the body, the stone's hand half raised."""
    a, b, c = wave(f), wave(f, 1, .12), wave(f, 1, .24)
    d = wave(f, 2, .1)
    return dict(
        move=(.03 * wave(f, 1, .3), .015 * d, .06 * a), hips=(10 + 3 * b, 4 * c, -20 + 4 * b), spine=(-7 - 2 * a, -3 * c, 9), chest=(-13 - 4 * a, -3 * b, 15 - 3 * b), neck=(5, 0, -3), head=(8 + 3 * b, 2 * c, -1),
        upperarmL=(-24 + 6 * b, 46 + 7 * a, 20), forearmL=(38 + 8 * c, 0, 0), handL=(-26 - 10 * c, 0, 8), upperarmR=(34 + 7 * c, 40 + 6 * b, 20), forearmR=(62 + 8 * a, 0, 0), handR=(-34 - 10 * b, 0, -8),
        thighL=(58 + 7 * b, 10, 12), shinL=88 + 10 * c, footL=34 + 6 * a, thighR=(-12 + 6 * c, 5, 5), shinR=26 + 9 * b, footR=56 + 5 * c)


def glide(f):
    """Easy flight: chest first, arms trailing open like a diver's, one leg bent behind the other."""
    a, b, c = wave(f, 2), wave(f, 2, .15), wave(f, 2, .3)
    return dict(
        move=(0, 0, .02 * a), hips=(4 + b, 2 * a, 5 * a), spine=(-9 - a, 0, -2 * a), chest=(-14 - b, 0, -4 * a), neck=(-18, 0, 0), head=(-24 + c, 0, 2 * a),
        upperarmL=(-24 + 4 * a, 36 + 4 * b, 18), forearmL=(18 + 4 * c, 0, 0), handL=(-14 + 6 * c, 0, 0), upperarmR=(-18 + 4 * b, 30 + 4 * c, 18), forearmR=(24 + 4 * a, 0, 0), handR=(-14 + 6 * a, 0, 0),
        thighL=(-2 + 5 * b, 3, 4), shinL=12 + 5 * c, footL=60, thighR=(20 - 5 * b, 4, 4), shinR=48 - 6 * c, footR=54)


def rush(f):
    """The way Gatotkaca is drawn: right fist ahead, left fist at the hip, the body one line behind it."""
    a, b = wave(f, 5), wave(f, 5, .2)
    s = wave(f, 1)
    return dict(
        move=(0, 0, .008 * a), hips=(0, 0, 12 + 3 * s), spine=(-6, 0, 7), chest=(-9 + .8 * a, 0, 11), neck=(-22, 0, -12), head=(-34, 0, -14 - 2 * s),
        upperarmR=(168 + 1.5 * a, 4, 0), forearmR=(6 + b, 0, 0), handR=(4, 0, 0), upperarmL=(-30 + 1.5 * b, 22, 10), forearmL=(74 + 2 * a, 0, 0), handL=(8, 0, 0),
        thighL=(-6 + 1.5 * a, 1, 2), shinL=8 + 2 * b, footL=64, thighR=(14 - 1.5 * a, 1, 2), shinR=40 + 2 * s, footR=60)


def dive(f):
    """Head first, both fists ahead."""
    a, b = wave(f, 7), wave(f, 7, .3)
    return dict(
        move=(0, 0, .006 * a), hips=(-2, 0, 0), spine=(-4, 0, 0), chest=(-6 + a, 0, 0), neck=(-14, 0, 0), head=(-26, 0, 0),
        upperarmR=(172 + a, 6, 0), forearmR=(10, 0, 0), handR=(0, 0, 0), upperarmL=(172 + b, 6, 0), forearmL=(10, 0, 0), handL=(0, 0, 0),
        thighL=(-6 + a, 2, 2), shinL=6 + b, footL=66, thighR=(-2 - a, 2, 2), shinR=14 - b, footR=66)


def beam(f):
    """The right arm pushes the beam out and is pushed back by it; the left hand braces the wrist, legs trail wide."""
    shake = .9 * math.sin(f * 2.1) + .5 * math.sin(f * 3.3 + 1)
    a, b = wave(f), wave(f, 2, .2)
    return dict(
        move=(0, .02 * a, .02 * b), hips=(8, 0, 30 + 2 * a), spine=(4, 0, 12), chest=(4 + shake, 0, 18), neck=(0, 0, -26), head=(2, 0, -32),
        upperarmR=(90 + shake, -8, 0), forearmR=(5 + shake, 0, 0), handR=(-66, 0, 0), upperarmL=(64 + shake, -30, 0), forearmL=(66, 0, 0), handL=(-10, 0, 0),
        thighR=(36 + 3 * a, 8, 6), shinR=70 + 3 * b, footR=32, thighL=(-22 + 3 * b, 8, 6), shinL=26 + 3 * a, footL=52)


def shield(f):
    """Crossed forearms, chin down, knees up behind the light."""
    a, b = wave(f), wave(f, 6)
    return dict(
        move=(0, 0, .02 * a), hips=(16, 0, 0), spine=(13, 0, 0), chest=(12 + a, 0, 6), neck=(-4, 0, 0), head=(-10, 0, -4),
        upperarmR=(72 + b, -26, 0), forearmR=(96, 0, 0), handR=(-14, 0, 0), upperarmL=(64 + b, -26, 0), forearmL=(100, 0, 0), handL=(-14, 0, 0),
        thighR=(58, 8, 6), shinR=92, footR=26, thighL=(34 + 3 * a, 8, 6), shinL=70, footL=34)


def mix(a, b, t):
    out = {}
    for key in {**a, **b}:
        x, y = a[key], b[key]
        out[key] = tuple(p + (q - p) * t for p, q in zip(x, y)) if isinstance(x, tuple) else x + (y - x) * t
    return out


LATE = dict(move=0, hips=0, spine=.4, chest=.8, neck=1.2, head=1.4, upperarm=1.0, forearm=1.7, hand=2.4, thigh=.6, shin=1.2, foot=1.8)


def shot(length, *keys):
    """Poses at frames, joined by curves; hands and feet run late behind the hips, so nothing stops at once.

    A key may carry "snap": the way into it starts slowly and arrives at full speed, as a blow does.
    """
    def at(f):
        i = max(k for k, key in enumerate(keys) if key[0] <= max(0, f))
        if i == len(keys) - 1:
            return keys[i][1]
        (f0, a, *_), (f1, b, *how) = keys[i], keys[i + 1]
        t = max(0, f - f0) / (f1 - f0)
        return mix(a, b, t * t if "snap" in how else 1 - (1 - t) ** 3 if "settle" in how else t * t * (3 - 2 * t))

    def pose(f):
        whole = {}
        for key in keys[0][1]:
            late = 0 if f >= length else LATE[key.rstrip("LR")]
            whole[key] = at(f - late)[key]
        return whole
    return [world(pose(f)) for f in range(length + 1)]


def but(pose, **changes):
    return {**pose, **changes}


def mirrored(pose):
    """The same pose with left and right exchanged."""
    out = {}
    for key, value in pose.items():
        side = key[-1] if key[-1] in "LR" else None
        out[key[:-1] + "LR"[side == "L"] if side else key] = value if side else (-value[0], *value[1:]) if key == "move" else (value[0], -value[1], -value[2])
    return out


def shots():
    rest, laid = hover(0), glide(0)
    ball = but(rest, hips=(30, 0, 0), spine=(22, 0, 0), chest=(20, 0, 0), neck=(14, 0, 0), head=(16, 0, 0), upperarmL=(50, 6, 0), upperarmR=(50, 6, 0), forearmL=(110, 0, 0), forearmR=(110, 0, 0),
               thighL=(96, 4, 4), thighR=(104, 4, 4), shinL=118, shinR=124, footL=20, footR=20)
    drawn = but(rest, hips=(-6, 0, -18), spine=(-10, 0, -8), chest=(-20, 0, -10), upperarmL=(-46, 62, 0), upperarmR=(-46, 62, 0), forearmL=(84, 0, 0), forearmR=(84, 0, 0), thighL=(10, 8, 6), thighR=(-24, 6, 4), shinR=60)
    cast = but(rest, hips=(14, 0, 6), spine=(14, 0, 4), chest=(20, 0, 4), head=(-14, 0, 0), upperarmL=(88, 24, 0), upperarmR=(88, 24, 0), forearmL=(4, 0, 0), forearmR=(4, 0, 0), handL=(-56, 0, 0), handR=(-56, 0, 0),
               thighL=(-20, 6, 4), thighR=(-8, 6, 4), shinL=30, shinR=52)
    # A blow with the fist: coiled over the right hip, then the whole body behind the arm.
    coil = but(rest, hips=(6, 0, -42), spine=(4, 0, -16), chest=(0, 0, -22), neck=(0, 0, 30), head=(0, 0, 38), upperarmR=(-52, 28, 0), forearmR=(112, 0, 0), handR=(0, 0, 0), upperarmL=(78, 6, 0), forearmL=(24, 0, 0),
               thighL=(62, 6, 6), shinL=96, thighR=(-16, 6, 4), shinR=58)
    punch = but(rest, hips=(16, 0, 38), spine=(8, 0, 16), chest=(8, 0, 24), neck=(-4, 0, -32), head=(-6, 0, -38), upperarmR=(94, -4, 0), forearmR=(0, 0, 0), handR=(0, 0, 0), upperarmL=(-40, 26, 0), forearmL=(96, 0, 0),
                thighL=(-26, 4, 4), shinL=26, footL=60, thighR=(-4, 4, 4), shinR=44, footR=58)
    # A heel swung round from the left.
    chamber = but(rest, hips=(-8, 0, 46), spine=(4, 0, 14), chest=(6, 0, 18), neck=(0, 0, -26), head=(0, 0, -34), thighR=(84, 30, 0), shinR=118, thighL=(-10, 4, 4), shinL=36, upperarmL=(40, 30, 0), forearmL=(80, 0, 0), upperarmR=(20, 40, 0), forearmR=(80, 0, 0))
    heel = but(chamber, hips=(-22, 0, -44), spine=(-6, 0, -10), chest=(-4, 0, -14), neck=(4, 0, 26), head=(6, 0, 30), thighR=(98, 22, 0), shinR=6, footR=20, upperarmR=(-44, 40, 0), upperarmL=(60, 10, 0))
    # A handful of sparks, sown like rice: wound up behind the left hip, then both arms sweep wide to the right.
    gather = but(rest, hips=(18, 0, 78), spine=(14, 0, 24), chest=(16, 0, 30), neck=(-6, 0, -44), head=(-6, 0, -50), upperarmL=(-30, 34, 0), upperarmR=(58, -44, 0), forearmL=(96, 0, 0), forearmR=(84, 0, 0),
                 thighL=(54, 8, 6), shinL=96, thighR=(26, 6, 4), shinR=88)
    sow = but(rest, hips=(-12, 0, -58), spine=(-10, 0, -20), chest=(-14, 0, -26), neck=(4, 0, 38), head=(4, 0, 46), upperarmL=(96, 30, 0), upperarmR=(70, 96, 0), forearmL=(6, 0, 0), forearmR=(4, 0, 0), handL=(-40, 0, 0), handR=(-40, 0, 0),
              thighL=(-24, 10, 6), shinL=30, thighR=(44, 16, 6), shinR=64)
    # Both fists come down like a hammer.
    raised = but(rest, hips=(-14, 0, 0), spine=(-14, 0, 0), chest=(-20, 0, 0), neck=(10, 0, 0), head=(8, 0, 0), upperarmL=(168, -6, 0), upperarmR=(168, -6, 0), forearmL=(58, 0, 0), forearmR=(58, 0, 0), thighL=(20, 6, 4), thighR=(-30, 6, 4), shinL=90, shinR=84)
    hammer = but(rest, hips=(34, 0, 0), spine=(24, 0, 0), chest=(26, 0, 0), neck=(-12, 0, 0), head=(-18, 0, 0), upperarmL=(34, -10, 0), upperarmR=(34, -10, 0), forearmL=(8, 0, 0), forearmR=(8, 0, 0), thighL=(18, 6, 4), thighR=(4, 6, 4), shinL=44, shinR=60)
    struck = but(rest, hips=(-16, 0, 18), spine=(20, 0, 10), chest=(24, 0, 14), neck=(16, 0, 0), head=(22, 0, 0), upperarmL=(56, 40, 0), upperarmR=(44, 48, 0), forearmL=(40, 0, 0), forearmR=(30, 0, 0), thighL=(64, 12, 6), thighR=(48, 12, 6), shinL=40, shinR=56)
    # Heels down against the wind, arms wide.
    brake = but(rest, hips=(-34, 0, -8), spine=(6, 0, 4), chest=(4, 0, 4), neck=(12, 0, 0), head=(16, 0, 0), upperarmL=(30, 78, 0), upperarmR=(22, 82, 0), forearmL=(34, 0, 0), forearmR=(30, 0, 0), handL=(-50, 0, 0), handR=(-50, 0, 0),
                thighL=(58, 10, 8), shinL=38, footL=-6, thighR=(40, 10, 8), shinR=58, footR=0)
    open_ = but(rest, hips=(-10, 0, 0), spine=(-14, 0, 0), chest=(-22, 0, 0), neck=(-8, 0, 0), head=(-20, 0, 0), upperarmL=(24, 84, 0), upperarmR=(24, 84, 0), forearmL=(20, 0, 0), forearmR=(20, 0, 0), handL=(-30, 0, 0), handR=(-30, 0, 0), thighL=(6, 8, 6), thighR=(-18, 6, 4), shinL=34, shinR=50)
    return dict(
        Hempas=shot(24, (0, rest), (5, drawn), (8, cast, "snap"), (13, cast), (24, rest)),
        Jotos=shot(22, (0, laid), (5, coil), (8, punch, "snap"), (12, punch), (22, rest)),
        JotosKiri=shot(22, (0, laid), (5, mirrored(coil)), (8, mirrored(punch), "snap"), (12, mirrored(punch)), (22, rest)),
        Tebar=shot(26, (0, rest), (6, gather), (11, sow, "snap"), (16, sow), (26, rest)),
        Tumit=shot(24, (0, rest), (5, chamber), (9, heel, "snap"), (12, heel), (24, rest)),
        Godam=shot(26, (0, rest), (7, raised), (11, hammer, "snap"), (16, hammer), (26, rest)),
        Kena=shot(18, (0, rest), (3, struck, "settle"), (7, struck), (18, rest)),
        Rem=shot(26, (0, laid), (6, brake, "settle"), (12, brake), (26, rest)),
        Putar=shot(18, (0, laid), (5, ball), (12, ball), (18, laid)),
        Mekar=shot(34, (0, rest), (8, ball), (13, open_, "snap"), (22, open_), (34, rest)))


def build():
    loops = dict(Layang=hover, Luncur=glide, Terbang=rush, Tukik=dive, Sinar=beam, Perisai=shield)
    made = {name: [world(pose(f)) for f in range(LOOP + 1)] for name, pose in loops.items()}
    made.update(shots())
    return made
