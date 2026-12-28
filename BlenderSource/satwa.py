"""Turns downloaded game animals and fish into assets: a clean skeleton, a few named clips, and textures.

Run: blender -b --factory-startup -P satwa.py -- <library folder> <name> <render folder>
"""
import os
import sys
import bpy
import numpy as np
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import akiklib as ak
import library as lib

# source file, height or length in metres, triangle budget, and clips: name in the game -> (name in the file, first and last frame)
ANIMALS = {
    "Rusa": ("RusaD", 1.72, 6500, {
        "Diam": ("Stand_Idle_02", None), "Makan": ("Stand_Eating_01", None), "Jalan": ("Walk", None),
        "Lari": ("Sprint", None), "Mati": ("Death_Stand_R01", None)}),
    "Bagong": ("BabiA", .88, 5200, {
        "Diam": ("Idle_1", None), "Makan": ("Eat_loop_1", None), "Jalan": ("Walk_F_IP", None), "Lari": ("Run_F_IP", None),
        "Seruduk": ("Attack_F", None), "Kena": ("Hit_F", None), "Mati": ("Death_L", None)}),
    "Meri": ("MeriC", .42, 2600, {"Diam": ("CINEMA_4D_Main", (37, 128)), "Makan": ("CINEMA_4D_Main", (128, 160))}),
    "Kalong": ("Kalong", .42, 7000, {"Diam": ("Idle_Hover", None), "Terbang": ("Wing_Flap_Flight", None), "Luncur": ("Soar_Glide", None)}),
    # The tiger fights, so its clips carry the names the enemies use. The file has no idle, no hit and no death:
    # those are lists of key poses, each (frame, name in the file, frame there, degrees rolled onto the side).
    "Maung": ("MaungA", 1.12, 9000, {
        "Idle": [(0, "Howl", 0), (24, "Howl", 4), (48, "Howl", 0)],
        "Guard": [(0, "Howl", 44), (16, "Howl", 51), (32, "Howl", 44)],
        "Walk": ("Walk", None), "Run": ("Run", None),
        "EnemyAttack": [(0, "Howl", 0), (8, "Attack", 12), (14, "Attack", 18), (19, "Attack", 30), (24, "Attack", 36), (34, "Howl", 0)],
        "Thrust": [(0, "Howl", 0), (3, "Attack", 12), (6, "Attack", 0), (9, "Attack", 6), (14, "Attack", 12), (20, "Howl", 0)],
        "Block": [(0, "Howl", 0), (4, "Attack", 48), (14, "Howl", 0)],
        "Hit": [(0, "Howl", 0), (3, "Attack", 12, 12), (12, "Howl", 0)],
        "HitHead": [(0, "Howl", 0), (3, "Eat", 30, -10), (12, "Howl", 0)],
        "Knock": [(0, "Howl", 0), (5, "Attack", 6, 78), (13, "Eat", 0, 84), (21, "Attack", 12, 8), (28, "Howl", 0)],
        "Die": [(0, "Howl", 0), (6, "Attack", 12, 20), (14, "Eat", 0, 86), (40, "Eat", 0, 86)],
        "DieB": [(0, "Howl", 0), (6, "Attack", 12, -20), (14, "Eat", 0, -86), (40, "Eat", 0, -86)],
        "DieC": [(0, "Howl", 0), (9, "Eat", 40), (20, "Eat", 0, 86), (44, "Eat", 0, 86)]}),
}
LOOPS = ("Diam", "Makan", "Jalan", "Lari", "Walk", "Run")
# The standing pose that decides the size, and the turn that brings the head towards -Y, where they are not the usual ones
STANDING, TURN = {"Maung": ("Howl", 0)}, {"Maung": 90}
# source file, length in metres, triangle budget, and whether the file has the head at the far end
FISH = {"Tawes": ("Tawes", .34, 1400), "Kancra": ("LauM", .5, 1600), "Gabus": ("Gabus", .46, 1600)}


def play(arm, clip):
    action = next(a for a in bpy.data.actions if a.name.split("|")[-1] == clip or a.name.endswith("_" + clip) or a.name == clip)
    arm.animation_data_create().action = action
    arm.animation_data.action_slot = action.slots[0]
    return action


def coat():
    """Boar bristles as a procedural colour: grizzled brown, black along the spine, on the legs and round the snout."""
    m = bpy.data.materials.new("Bulu")
    m.use_nodes = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    nodes.clear()
    out, glow, place = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeEmission"), nodes.new("ShaderNodeAttribute")
    place.attribute_name = "Tegak"
    links.new(glow.outputs[0], out.inputs[0])
    stretch, noise, ramp = nodes.new("ShaderNodeMapping"), nodes.new("ShaderNodeTexNoise"), nodes.new("ShaderNodeValToRGB")
    stretch.inputs["Scale"].default_value = (90, 16, 34)
    noise.inputs["Detail"].default_value = 6
    links.new(place.outputs["Vector"], stretch.inputs[0])
    links.new(stretch.outputs[0], noise.inputs["Vector"])
    links.new(noise.outputs[0], ramp.inputs[0])
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[0].color = .34, (.012, .009, .007, 1)
    ramp.color_ramp.elements[1].position, ramp.color_ramp.elements[1].color = .72, (.17, .115, .07, 1)
    split, legs, shade = nodes.new("ShaderNodeSeparateXYZ"), nodes.new("ShaderNodeMapRange"), nodes.new("ShaderNodeMix")
    links.new(place.outputs["Vector"], split.inputs[0])
    links.new(split.outputs["Z"], legs.inputs[0])
    legs.inputs[1].default_value, legs.inputs[2].default_value = .16, .42
    shade.data_type = "RGBA"
    shade.inputs[6].default_value = (.014, .011, .009, 1)
    links.new(legs.outputs[0], shade.inputs[0])
    links.new(ramp.outputs[0], shade.inputs[7])
    links.new(shade.outputs[2], glow.inputs[0])
    return m


def paint(o, size=1024):
    """Bakes the bristles into the layout of the mesh and wears them as an ordinary texture. They follow the standing pose."""
    image = bpy.data.images.new("Bagong", size, size)
    m = coat()
    target = m.node_tree.nodes.new("ShaderNodeTexImage")
    target.image = image
    m.node_tree.nodes.active = target
    o.data.materials.clear()
    o.data.materials.append(m)
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.context.scene.render.engine = "CYCLES"
    bpy.context.scene.cycles.samples = 4
    bpy.ops.object.bake(type="EMIT", margin=12)
    image.pack()
    worn = bpy.data.materials.new("Bulu bagong")
    worn.use_nodes = True
    skin = worn.node_tree.nodes.new("ShaderNodeTexImage")
    skin.image = image
    shader = next(n for n in worn.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Roughness"].default_value = .8
    worn.node_tree.links.new(skin.outputs[0], shader.inputs["Base Color"])
    o.data.materials[0] = worn


def animal(folder, name):
    file, height, budget, clips = ANIMALS[name]
    meshes = lib.load(f"{folder}/{file}.blend")
    scene = bpy.context.scene
    arm = next(o for o in scene.objects if o.type == "ARMATURE")
    head = next(b.name for b in arm.data.bones if "head" in b.name.lower())

    # The standing pose of the first clip decides size and place; the bind pose comes from the armature at rest.
    source, first = STANDING.get(name) or (clips["Diam"][0], clips["Diam"][1][0] if clips["Diam"][1] else 0)
    play(arm, source)
    scene.frame_set(first)
    graph = bpy.context.evaluated_depsgraph_get()
    turn = Matrix.Rotation(np.radians(TURN.get(name, 0)), 4, "Z")
    pts = np.array([(turn @ o.matrix_world @ v.co)[:] for m in meshes for o in [m.evaluated_get(graph)] for v in o.data.vertices])
    lo, hi = pts.min(0), pts.max(0)
    size = height / (hi[2] - lo[2])
    fit = Matrix.Scale(size, 4) @ Matrix.Translation(-Vector(((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]))) @ turn
    # Parts without a skin of their own, such as antlers, ride on the head.
    loose = {o.name: (arm.matrix_world @ arm.pose.bones[head].matrix).inverted() @ o.matrix_world for o in meshes if not any(m.type == "ARMATURE" for m in o.modifiers)}
    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    rest = {b.name: fit @ arm.matrix_world @ b.matrix_local for b in arm.data.bones}

    parts = []
    for o in meshes:
        copy = lib.bake_world(o)
        if o.name in loose:
            copy.data.transform(arm.matrix_world @ arm.data.bones[head].matrix_local @ loose[o.name] @ o.matrix_world.inverted())
            copy.vertex_groups.clear()
            copy.vertex_groups.new(name=head).add(range(len(copy.data.vertices)), 1, "REPLACE")
        copy.data.transform(fit)
        parts.append((copy, o.name in loose))
    arm.data.pose_position = "POSE"

    data = bpy.data.armatures.new("Rangka")
    rig = bpy.data.objects.new("Rangka", data)
    scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    order = [b.name for b in arm.data.bones]
    for n in order:
        e = data.edit_bones.new(n)
        e.tail = (0, .05, 0)
        e.matrix = rest[n].to_quaternion().to_matrix().to_4x4()
        e.translate(rest[n].translation - e.head)
        parent = arm.data.bones[n].parent
        e.parent = data.edit_bones[parent.name] if parent else None
    bpy.ops.object.mode_set(mode="OBJECT")
    still = {b.name: b.matrix_local.copy() for b in data.bones}

    def sample(frame, slide):
        """Where every bone stands at a frame of the source clip, as a move and a turn away from rest."""
        scene.frame_set(frame)
        pose = {n: slide @ fit @ arm.matrix_world @ arm.pose.bones[n].matrix @ rest[n].inverted() @ still[n] for n in order}
        out = {}
        for n in order:
            parent = data.bones[n].parent
            local = (still[parent.name].inverted() @ still[n]).inverted() @ pose[parent.name].inverted() @ pose[n] if parent else still[n].inverted() @ pose[n]
            out[n] = local.to_translation(), local.to_quaternion()
        return out

    made = []
    hip = next((n for n in order if "Pelvis" in n), order[2 if name != "Meri" else 1])
    for clip, source in clips.items():
        frames = []
        if isinstance(source, list):
            keys = []
            for at, take, frame, *roll in source:
                play(arm, take)
                angle = np.radians(roll[0]) if roll else 0
                # Rolls over the edge of the paws and comes to rest on the ribs.
                lying = Matrix.Translation((-.45 * height * np.sin(angle), 0, .2 * height * abs(np.sin(angle)))) @ Matrix.Rotation(angle, 4, "Y")
                keys.append((at, sample(frame, lying)))
            for (a, before), (b, after) in zip(keys, keys[1:]):
                for f in range(a, b):
                    t = (f - a) / (b - a)
                    t = t * t * (3 - 2 * t)
                    frames.append({n: (before[n][0].lerp(after[n][0], t), before[n][1].slerp(after[n][1], t)) for n in order})
            frames.append(keys[-1][1])
        else:
            take, span = source
            action = play(arm, take)
            first, last = span or [int(v) for v in action.frame_range]
            # Loops run on the spot: take out the steady travel of the body.
            travel = Vector()
            if clip in LOOPS:
                spots = []
                for f in (first, last):
                    scene.frame_set(f)
                    spots.append((fit @ arm.matrix_world @ arm.pose.bones[hip].matrix).translation)
                travel = spots[1] - spots[0]
                travel.z = 0
                print(f"STRIDE {name} {clip} {travel.length / max(1, last - first) * scene.render.fps:.2f} m/s over {last - first + 1} frames")
            frames = [sample(f, Matrix.Translation(-travel * (f - first) / max(1, last - first))) for f in range(first, last + 1)]
        rig.animation_data_create().action = made_action = bpy.data.actions.new(clip)
        for i, pose in enumerate(frames):
            for n in order:
                bone = rig.pose.bones[n]
                bone.rotation_mode = "QUATERNION"
                move, turned = pose[n]
                if i and turned.dot(bone.rotation_quaternion) < 0:
                    turned = -turned
                bone.location, bone.rotation_quaternion = move, turned
                bone.keyframe_insert("location", frame=i)
                bone.keyframe_insert("rotation_quaternion", frame=i)
        made.append(made_action)
    for a in list(bpy.data.actions):
        if a not in made:
            bpy.data.actions.remove(a)
    # The file may own the names of our clips, so they are given back once its actions are gone.
    for a, clip in zip(made, clips):
        a.name = clip

    skin = [o for o, extra in parts if not extra]
    extras = [o for o, extra in parts if extra]
    if name == "Bagong":
        standing = skin[0].data.attributes.new("Tegak", "FLOAT_VECTOR", "POINT")
        standing.data.foreach_set("vector", ((pts - [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]]) * size).astype(np.float32).ravel())
        paint(skin[0])
        skin[0].data.attributes.remove(skin[0].data.attributes["Tegak"])
    lib.reduce_to(skin, budget)
    whole = [lib.join(skin, name)]
    if extras:
        lib.reduce_to(extras, 1100)
        whole.append(lib.join(extras, "Tanduk"))
    for o in whole:
        o.parent = rig
        o.modifiers.clear()
        o.modifiers.new("Armature", "ARMATURE").object = rig
        lib.merge_materials(o, name)
    # One manifest covers the body and what it carries.
    both = whole[0].data.materials
    body = len(both)
    for o in whole[1:]:
        for m in o.data.materials:
            both.append(m)
    lib.describe(name, whole[0], 1024, False)
    while len(both) > body:
        both.pop()
    for o in list(bpy.data.objects):
        if o is not rig and o not in whole:
            bpy.data.objects.remove(o)
    rig.animation_data.action = made[0]
    ak.export_fbx([rig, *whole], name, anim=True)
    print("DONE", name, [lib.triangles(o) for o in whole], [a.name for a in bpy.data.actions])
    return rig, whole


def fish(folder, name):
    """Lies along Y with the mouth towards -Y, belly down, its middle at the origin."""
    file, length, budget = FISH[name]
    graph, parts = None, []
    for o in lib.load(f"{folder}/{file}.blend"):
        graph = graph or bpy.context.evaluated_depsgraph_get()
        posed = o.evaluated_get(graph)
        mesh = bpy.data.meshes.new_from_object(posed)
        mesh.transform(posed.matrix_world)
        parts.append(bpy.data.objects.new(o.name, mesh))
        bpy.context.scene.collection.objects.link(parts[-1])
    lib.reduce_to(parts, budget)
    o = lib.join(parts, name)
    pts = np.array([v.co[:] for v in o.data.vertices])
    lo, hi = pts.min(0), pts.max(0)
    size = hi - lo
    o.data.transform(Matrix.Scale(length / max(size[:2]), 4) @ Matrix.Translation(-(lo + hi) / 2))
    if size[0] > size[1]:
        o.data.transform(Matrix.Rotation(np.pi / 2, 4, "Z"))
    lib.finish(o, name, 512, False)
    ak.export_fbx([o], name)
    return o


if __name__ == "__main__":
    folder, name, sheet = sys.argv[-3:]
    if name in FISH:
        made = fish(folder, name)
        for o in list(bpy.data.objects):
            if o is not made:
                bpy.data.objects.remove(o)
        ak.render_sheet(f"{sheet}/P_{name}.png", [made], (1, -.3, .2), (420, 420))
    else:
        rig, whole = animal(folder, name)
        for clip in ANIMALS[name][3]:
            rig.animation_data.action = bpy.data.actions[clip]
            rig.animation_data.action_slot = bpy.data.actions[clip].slots[0]
            bpy.context.scene.frame_set(int(bpy.data.actions[clip].frame_range[1] * (1 if clip.startswith(("Mati", "Die")) else .4)))
            ak.render_sheet(f"{sheet}/P_{name}_{clip}.png", whole, (1, -.5, .3), (300, 300), 1.3)
