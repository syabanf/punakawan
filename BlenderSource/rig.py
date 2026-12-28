"""Shared humanoid skeleton and the pose/keyframe helpers used by every clip.

Poses are written in body terms so clips stay readable:
  limbs: (raise forward, raise outward, twist outward)
  torso: (lean forward, lean to the left, turn to the left)
Feet are placed with a two-bone IK solve, which keeps them planted.
"""
import math
import bpy
from mathutils import Matrix, Vector

HIP_H, THIGH, SHIN, ANKLE = .95, .45, .41, .09
HIP_X = .1

JOINTS = [  # name, head, tail, parent
    ("root", (0, 0, 0), (0, 0, .2), None),
    ("hips", (0, 0, .95), (0, 0, 1.08), "root"),
    ("spine", (0, 0, 1.08), (0, 0, 1.26), "hips"),
    ("chest", (0, 0, 1.26), (0, 0, 1.48), "spine"),
    ("neck", (0, 0, 1.48), (0, 0, 1.57), "chest"),
    ("head", (0, 0, 1.57), (0, 0, 1.85), "neck"),
    ("cape1", (0, .13, 1.44), (0, .15, 1.15), "chest"),
    ("cape2", (0, .15, 1.15), (0, .17, .85), "cape1"),
]
for side, s in (("L", 1), ("R", -1)):
    JOINTS += [
        (f"upperarm.{side}", (s * .22, 0, 1.42), (s * .235, 0, 1.15), "chest"),
        (f"forearm.{side}", (s * .235, 0, 1.15), (s * .245, 0, .89), f"upperarm.{side}"),
        (f"hand.{side}", (s * .245, 0, .89), (s * .245, 0, .79), f"forearm.{side}"),
        (f"weapon.{side}", (s * .245, 0, .83), (s * .245, -.2, .83), f"hand.{side}"),
        (f"thigh.{side}", (s * HIP_X, 0, HIP_H), (s * HIP_X, 0, .5), "hips"),
        (f"shin.{side}", (s * HIP_X, 0, .5), (s * HIP_X, 0, ANKLE), f"thigh.{side}"),
        (f"foot.{side}", (s * HIP_X, 0, ANKLE), (s * HIP_X, -.17, .03), f"shin.{side}"),
    ]
BONES = [j[0] for j in JOINTS]


def make_armature(name="Armature", joints=JOINTS):
    arm = bpy.data.objects.new(name, bpy.data.armatures.new(name))
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for bone, head, tail, parent in joints:
        b = arm.data.edit_bones.new(bone)
        b.head, b.tail = head, tail
        if parent:
            b.parent = arm.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return arm


def rot(x, y, z):
    r = math.radians
    return (Matrix.Rotation(r(z), 3, "Z") @ Matrix.Rotation(r(y), 3, "Y") @ Matrix.Rotation(r(x), 3, "X"))


def solve_leg(side, foot, hips_pos, hips_rot):
    """foot = (outward, forward, up, pitch, yaw) offset of the ankle from rest."""
    s = 1 if side == "L" else -1
    out, fwd, up, pitch, yaw = (*foot, 0, 0)[:5]
    pivot = Vector((0, 0, HIP_H))
    joint = pivot + hips_pos + hips_rot @ Vector((s * HIP_X, 0, 0))
    target = Vector((s * (HIP_X + out), -fwd, ANKLE + up))
    d = hips_rot.inverted() @ (target - joint)
    dist = min(max(d.length, .25), THIGH + SHIN - .002)
    u = d.normalized()
    f = math.asin(max(-1, min(1, -u.y)))
    side_angle = math.atan2(-u.x, -u.z)
    if u.z > 0:  # foot above the hip: solve in the forward plane instead
        f, side_angle = math.pi - f, 0
    knee = math.pi - math.acos((THIGH ** 2 + SHIN ** 2 - dist ** 2) / (2 * THIGH * SHIN))
    lift = math.acos((THIGH ** 2 + dist ** 2 - SHIN ** 2) / (2 * THIGH * dist))
    thigh = Matrix.Rotation(side_angle, 3, "Y") @ Matrix.Rotation(-(f + lift), 3, "X")
    shin = Matrix.Rotation(knee, 3, "X")
    wanted = rot(pitch, 0, s * yaw)
    return thigh, shin, (hips_rot @ thigh @ shin).inverted() @ wanted


def pose_matrices(p):
    """Turns a pose dictionary into armature-space rotation deltas per bone."""
    m = {b: Matrix.Identity(3) for b in BONES}
    dx, fwd, up = p.get("move", (0, 0, 0))
    pos = Vector((dx, -fwd, up))
    for bone in ("hips", "spine", "chest", "neck", "head", "cape1", "cape2"):
        if bone in p:
            m[bone] = rot(*p[bone])
    for side, s in (("L", 1), ("R", -1)):
        for part in ("upperarm", "forearm", "hand"):
            f, a, t = p.get(part + side, (0, 0, 0))
            m[f"{part}.{side}"] = rot(-f, -s * a, s * t)
        if "thigh" + side in p:
            f, a, t = p["thigh" + side]
            m[f"thigh.{side}"] = rot(-f, -s * a, s * t)
            m[f"shin.{side}"] = rot(p.get("shin" + side, 0), 0, 0)
            m[f"foot.{side}"] = rot(p.get("foot" + side, 0), 0, 0)
        else:
            leg = solve_leg(side, p.get("leg" + side, (0, 0, 0)), pos, m["hips"])
            m[f"thigh.{side}"], m[f"shin.{side}"], m[f"foot.{side}"] = leg
    return pos, m


class Clip:
    """One action. key(frame, pose) keys the whole skeleton."""

    def __init__(self, arm, name):
        self.arm, self.last = arm, {}
        arm.animation_data_create()
        self.action = bpy.data.actions.new(name)
        self.action.use_fake_user = True
        arm.animation_data.action = self.action

    def key(self, frame, pose):
        pos, m = pose_matrices(pose)
        for pb in self.arm.pose.bones:
            rest = pb.bone.matrix_local.to_3x3()
            q = (rest.inverted() @ m[pb.name] @ rest).to_quaternion()
            if pb.name in self.last and q.dot(self.last[pb.name]) < 0:
                q = -q
            self.last[pb.name] = q.copy()
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if pb.name == "hips":
                pb.location = rest.inverted() @ pos
                pb.keyframe_insert("location", frame=frame)
        return self


def merge(base, **changes):
    return {**base, **changes}
