"""Plays Mesh2Motion library clips (CC0, BlenderSource/mocap/*.glb) on the shared skeleton.

Each game clip lists its source file and how source frames (24 fps) map to game frames (30 fps),
so contact lands on the frame the combat code expects.
"""
import os
import bpy
import fly
import sneak
from mathutils import Matrix, Vector
from rig import HIP_H

FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "mocap")
PAIRS = [("hips", "pelvis", "spine_01"), ("spine", "spine_02", "spine_03"), ("chest", "spine_03", "neck_01"), ("neck", "neck_01", "head"), ("head", "head", "head_leaf")]
for side in "LR":
    s = side.lower()
    PAIRS += [(f"upperarm.{side}", f"upperarm_{s}", f"lowerarm_{s}"), (f"forearm.{side}", f"lowerarm_{s}", f"hand_{s}"), (f"hand.{side}", f"hand_{s}", f"middle_01_{s}"),
              (f"thigh.{side}", f"thigh_{s}", f"calf_{s}"), (f"shin.{side}", f"calf_{s}", f"foot_{s}"), (f"foot.{side}", f"foot_{s}", f"ball_{s}")]
LOWER = {f"{bone}.{side}" for bone in ("thigh", "shin", "foot") for side in "LR"} | {"hips"}

# Loops: source and length in game frames. None keeps the natural speed.
LOOPS = dict(
    Idle=("idle-a", None), Guard=("idle-sword", None), Walk=("walk", 34), Stroll=("walk-relaxed", None), WalkF=("walk-female", None), Carry=("walk-carry", None),
    Run=("jog", 22), Sprint=("sprint", 18), Cower=("crouch-idle", None), Climb=("climb-wall", 34), Fall=("jump-air", None),
    Talk=("idle-talking", None), Listen=("idle-foldarms", None), Plant=("farm-plantseed", None), Harvest=("farm-harvest", None), Hammer=("hammering", None),
    Sit=("sit-ground-idle", None), Greet=("greeting", None), StaffGuard=("polearm-idle", None), Fists=("fighting-idle", None), Haunt=("zombie-walk", None))
# One-shots: source, then (source frame, game frame) marks.
SHOTS = dict(
    Jump=("jump-start", (8, 0), (30, 14)), Land=("jump-land", (3, 0), (26, 14)), Mantle=("climbup-1m-rm", (0, 0), (15, 20)), Vault=("jump-running", (2, 0), (22, 16)),
    Dodge=("roll", (2, 0), (34, 20)),
    Attack1=("sword-regular-a", (0, 0), (5, 6), (10, 12)), Attack2=("sword-regular-b", (0, 0), (5, 6), (13, 16)), Attack3=("sword-regular-c", (6, 0), (15, 7), (34, 22)),
    Attack4=("jump-attack", (12, 0), (26, 9), (50, 28)), Heavy=("two-handed-overhead-slam", (3, 0), (17, 13), (38, 32)),
    Staff1=("staff-combo", (6, 0), (15, 6), (24, 14)), Staff2=("staff-combo", (24, 0), (33, 6), (42, 14)), Staff3=("staff-spin", (0, 0), (9, 7), (19, 16)),
    Staff4=("two-handed-horizontal-swing", (2, 0), (12, 9), (34, 26)),
    Fist1=("punch-jab", (0, 0), (5, 6), (16, 16)), Fist2=("punch-cross", (0, 0), (6, 6), (20, 18)), Fist3=("kick-roundhouse", (4, 0), (14, 7), (28, 20)),
    Fist4=("kick-spin", (4, 0), (18, 9), (40, 28)),
    Block=("sword-block", (0, 0), (4, 3), (16, 14)), Counter=("sword-attack", (0, 0), (12, 13), (36, 32)), Assassinate=("dagger-stab", (0, 0), (10, 10), (32, 30)),
    Hit=("hit-chest", (0, 0), (9, 12)), Die=("death-b", (0, 0), (48, 44)), Cast=("spell-simple-shoot", (0, 4), (2, 12), (14, 26)),
    EnemyAttack=("one-hand-slash-combo", (0, 0), (4, 20), (9, 24), (24, 42)),
    Dash=("sword-dash-rm", (0, 0), (7, 8), (16, 18), (38, 32)), Plunge=("sword-attack-air-vertical", (12, 0), (22, 8), (28, 13)), PlungeLand=("land-three-point", (10, 0), (14, 3), (35, 22)),
    Charge=("two-handed-overhead-slam", (3, 0), (11, 11)), Release=("two-handed-overhead-slam", (11, 0), (17, 5), (38, 24)), Burst=("power-burst", (6, 0), (38, 14), (54, 26), (90, 44)),
    Kick=("kick-front", (0, 0), (9, 8), (32, 22)), Thrust=("spear-thrust", (0, 0), (9, 8), (32, 22)), Cross=("dual-wield-cross-slash", (0, 0), (12, 9), (39, 28)),
    StepBack=("dodge-back", (0, 0), (24, 16)), StepLeft=("dodge-left", (0, 0), (24, 16)), StepRight=("dodge-right", (0, 0), (24, 16)),
    Knock=("hit-knockback", (0, 0), (12, 11), (19, 18)), HitHead=("hit-head", (0, 0), (12, 14)), DieB=("death-d", (0, 0), (52, 46)), DieC=("death-c", (0, 0), (60, 48)),
    Draw=("bow-pull", (0, 0), (30, 14), (60, 40)), Loose=("bow-release", (0, 0), (24, 14)))
# Upper body of one clip over the legs of another.
MIXES = dict(CrouchDraw=("Draw", "CrouchIdle"), CrouchLoose=("Loose", "CrouchIdle"), AimWalk=("Draw", "Stroll"))
ROOT_MOTION = {"climbup-1m-rm"}
# The game moves the body in these, so the hips stay over one spot.
STILL = {"sword-dash-rm", "hit-knockback", "dodge-back", "dodge-left", "dodge-right"}


class Source:
    def __init__(self, name):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=f"{FOLDER}/{name}.glb")
        self.objects = [o for o in bpy.data.objects if o not in before]
        self.arm = next(o for o in self.objects if o.type == "ARMATURE")
        self.end = int(self.arm.animation_data.action.frame_range[1])
        self.rest = {b.name: self.arm.matrix_world @ b.matrix_local for b in self.arm.data.bones}
        self.drift = Vector()
        self.still = name in STILL
        if name in ROOT_MOTION:
            self.drift = self.at(self.end)["pelvis"].translation - self.at(0)["pelvis"].translation

    def at(self, frame):
        bpy.context.scene.frame_set(int(frame), subframe=frame % 1)
        return {pb.name: self.arm.matrix_world @ pb.matrix for pb in self.arm.pose.bones}

    def close(self):
        for o in self.objects:
            bpy.data.objects.remove(o)


def transfer(rig, source, marks):
    """Bone rotations and hip offsets per game frame, in armature space."""
    turn = {}
    for bone, src, tip in PAIRS:
        ours = rig.data.bones[bone]
        a = (ours.tail_local - ours.head_local).normalized()
        b = (source.rest[tip].translation - source.rest[src].translation).normalized()
        # Torsos and feet differ only in where the joints were placed, so they keep their rest direction.
        turn[bone] = a.rotation_difference(b).to_matrix() if "arm" in bone or "hand" in bone else Matrix.Identity(3)
    scale = HIP_H / source.rest["pelvis"].translation.z
    frames = []
    for f in range(marks[-1][1] + 1):
        (s0, g0), (s1, g1) = next((p for p in zip(marks, marks[1:]) if p[0][1] <= f <= p[1][1]), ((marks[0][0], 0), marks[0] if marks[0][1] else marks[1]))
        at = s0 + (s1 - s0) * (f - g0) / max(1, g1 - g0)
        pose = source.at(at)
        rotation = {bone: (pose[src].to_3x3().normalized() @ source.rest[src].to_3x3().normalized().inverted() @ turn[bone]) for bone, src, _ in PAIRS}
        hips = pose["pelvis"].translation - source.rest["pelvis"].translation - source.drift * at / source.end
        if source.still:
            hips.x = hips.y = 0
        frames.append((hips * scale, rotation))
    return frames


def write(rig, name, frames):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = action
    last = {}
    for f, (hips, rotation) in enumerate(frames):
        world = {}
        for bone in rig.data.bones:
            parent = world.get(bone.parent.name if bone.parent else None, Matrix.Identity(3))
            world[bone.name] = rotation.get(bone.name, parent)
            rest = bone.matrix_local.to_3x3()
            q = (rest.inverted() @ parent.inverted() @ world[bone.name] @ rest).to_quaternion()
            if bone.name in last and q.dot(last[bone.name]) < 0:
                q = -q
            last[bone.name] = q
            pose = rig.pose.bones[bone.name]
            pose.rotation_quaternion = q
            pose.keyframe_insert("rotation_quaternion", frame=f)
            if bone.name == "hips":
                pose.location = rest.inverted() @ hips
                pose.keyframe_insert("location", frame=f)


def build(rig):
    made, sources = {}, {}

    def source(name):
        if name not in sources:
            sources[name] = Source(name)
        return sources[name]

    for name, (file, length) in LOOPS.items():
        clip = source(file)
        made[name] = transfer(rig, clip, [(0, 0), (clip.end, length or round(clip.end * 30 / 24))])
    for name, (file, *marks) in SHOTS.items():
        made[name] = transfer(rig, source(file), marks)
    made.update(sneak.build())
    made.update(fly.build())
    for name, (upper, lower) in MIXES.items():
        # The bow stance turns the hips; legs below keep walking straight on.
        a, b = made[upper], made[lower]
        length = len(b) if name == "AimWalk" else len(a)
        made[name] = [(b[i % len(b)][0], {k: (b[i % len(b)][1] if k in LOWER else (a[-1] if name == "AimWalk" else a[i])[1])[k] for k in a[0][1]}) for i in range(length)]
    for clip in sources.values():
        clip.close()
    for name, frames in made.items():
        old = bpy.data.actions.get(name)
        if old:
            bpy.data.actions.remove(old)
        write(rig, name, frames)
