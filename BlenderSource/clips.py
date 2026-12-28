"""The two poses the motion library has no clip for, keyed by hand at 30 fps: the leap of faith and the perch."""
from math import pi, sin
from rig import Clip, merge


def build_clips(arm):
    land = dict(forearmL=(14, 0, 0), forearmR=(14, 0, 0), move=(0, 0, -.42), hips=(34, 0, 0), spine=(14, 0, 0), head=(-26, 0, 0),
                 upperarmL=(20, 34, 0), upperarmR=(-24, 30, 0), legL=(.08, .14, 0, 0, 18), legR=(.10, -.16, 0, 16, 18))
    dive = dict(move=(0, 0, 0), hips=(88, 0, 0), spine=(-10, 0, 0), chest=(-10, 0, 0), head=(-30, 0, 0),
                upperarmL=(10, 94, 0), forearmL=(4, 0, 0), upperarmR=(10, 94, 0), forearmR=(4, 0, 0),
                thighL=(-4, 5, 0), shinL=4, footL=50, thighR=(-4, 5, 0), shinR=4, footR=50)
    clip = Clip(arm, "Leap")
    for frame, pose in ((0, land), (6, merge(dive, hips=(30, 0, 0))), (16, dive), (30, merge(dive, hips=(130, 0, 0))),
                        (38, merge(dive, hips=(175, 0, 0), upperarmL=(150, 20, 0), upperarmR=(150, 20, 0)))):
        clip.key(frame, pose)
    perch = dict(move=(0, -.02, -.52), hips=(30, 0, 0), spine=(10, 0, 0), chest=(4, 0, 0), head=(-26, 0, 0),
                 upperarmL=(52, 18, 0), forearmL=(12, 0, 0), upperarmR=(28, 14, 0), forearmR=(70, 0, 0),
                 legL=(.12, .16, 0, 0, 24), legR=(.10, -.10, 0, 30, 24))
    clip = Clip(arm, "Perch")
    for frame in range(0, 61, 6):
        t = 2 * pi * frame / 60
        clip.key(frame, merge(perch, move=(0, -.02, -.52 + .012 * sin(t)), chest=(4 - 1.5 * sin(t), 0, 0), head=(-26, 0, 34 * sin(t))))
