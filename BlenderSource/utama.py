"""Petruk, the main character: blender -b -P utama.py -- <folder of .blend> <picture folder>

His head, chest and arms are the library sculpture in golek.py; hands, legs and cloths come from hero.py. The file is still
called Raka, the name every script and prefab knows him by. It also carries the clips that all people share.
"""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from mathutils import Matrix, Vector
import actors
import akiklib as ak
import golek
import hero
import library as lib
import mocap
from clips import build_clips
from rig import BONES

SKIN = (.72, .50, .36)
TRIANGLES = 34000
# What Wardrobe.cs can put on him.
CLOTHS = ("Paha", "Pangsi", "Samping", "Cawat", "Sabuk", "Celana", "Keris", "Kain", "Dodot", "Cinde", "Praba")
# The tail of hair, from the crown down to its tip.
TAIL = np.array(((-0.033, 0.064, 1.851), (-0.043, 0.15, 1.9), (-0.039, 0.24, 1.791), (-0.022, 0.208, 1.642), (-0.067, 0.103, 1.555), (-0.118, 0.019, 1.46)))
# Eyes: middle and half size of the opening (x, z).
EYES = (((-.041, 1.693), (.022, .008)), ((.043, 1.689), (.022, .008)))


def tail(o, w):
    """Hands the tail of hair over to its own bones; each point follows the two nearest links. Returns the points of the tail."""
    co = actors.coords(o)
    a, b = TAIL[:-1], TAIL[1:]
    along = np.clip(((co[:, None] - a) * (b - a)).sum(-1) / ((b - a) ** 2).sum(-1), 0, 1)
    away = np.linalg.norm(co[:, None] - a - along[..., None] * (b - a), axis=-1)
    link = away.argmin(1)
    dark = golek.colours(o).max(1) < .3
    hair = dark & (away.min(1) < .045) & ((co[:, 1] > .11) | (co[:, 2] > 1.875) | (link >= 3) & (co[:, 0] < -.085))
    at = link + along[np.arange(len(co)), link]
    names = [f"kuncung{i + 1}" for i in range(len(a))]
    w = np.hstack([w, np.zeros((len(co), len(names)))])
    w[hair] = 0
    low = np.clip(np.floor(at - .5), 0, len(names) - 1).astype(int)
    high = np.minimum(low + 1, len(names) - 1)
    share = np.clip(at - .5 - low, 0, 1)
    rows = np.flatnonzero(hair)
    w[rows, len(BONES) + low[rows]] += 1 - share[rows]
    w[rows, len(BONES) + high[rows]] += share[rows]
    actors.assign(o, [*BONES, *names], w)
    return hair


def add_tail(rig):
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    parent = rig.data.edit_bones["head"]
    for i, (a, b) in enumerate(zip(TAIL[:-1], TAIL[1:])):
        bone = rig.data.edit_bones.new(f"kuncung{i + 1}")
        bone.head, bone.tail, bone.parent = Vector(a), Vector(b), parent
        parent = bone
    bpy.ops.object.mode_set(mode="OBJECT")


def faces(o):
    """Kedip closes the lids, Geram draws the brows down and together."""
    co = actors.coords(o)
    front = co[:, 1] < -.02
    blink, frown = co.copy(), co.copy()
    for (x, z), (wide, tall) in EYES:
        dx, dz = (co[:, 0] - x) / wide, co[:, 2] - z
        lid = front * np.clip(1 - dx ** 2, 0, 1) * hero.smooth(-tall * .9, -tall * .2, dz) * hero.smooth(tall * 3.2, tall * 1.1, dz)
        blink[:, 2] -= lid * np.clip(dz + tall * .8, 0, tall * 1.7)
        blink[:, 1] -= lid * .002
        brow = front * np.exp(-(dx / 1.5) ** 2 - ((dz - tall * 2.6) / (tall * 1.5)) ** 2)
        frown[:, 2] -= brow * .009
        frown[:, 0] -= brow * np.sign(x) * .005
    o.shape_key_add(name="Basis")
    o.shape_key_add(name="Kedip").data.foreach_set("co", blink.ravel())
    o.shape_key_add(name="Geram").data.foreach_set("co", frown.ravel())


def mark_vest(o, w, hair):
    """White where the leather of the vest is, black elsewhere, so that the game can dye it."""
    co = actors.coords(o)
    seen = golek.colours(o)
    beads = (abs(co[:, 0]) < .115) & (co[:, 1] < 0) & (seen[:, 0] - seen[:, 2] > .04)
    vest = (seen.max(1) < .32) & (w[:, golek.of("head", "neck")].sum(1) < .3) & ~hair & ~beads
    vest = golek.spread(o, vest.astype(float), 1)
    layer = o.data.color_attributes.new("Rompi", "BYTE_COLOR", "POINT")
    layer.data.foreach_set("color", np.stack([vest] * 3 + [np.ones(len(vest))], 1).ravel())


def show(sheet, made, looks):
    """Contact sheet: every look from the front, the side and the back, then the face at rest and with each expression."""
    shown = []
    for i, names in enumerate(looks):
        for j, turn in enumerate((0, 75, 180)):
            for name in ("Badan", *names):
                c = golek.part(made[name])
                c.data.transform(Matrix.Translation(((i * 3 + j) * .95, 0, 0)) @ Matrix.Rotation(np.radians(turn), 4, "Z"))
                shown.append(c)
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = o not in shown
    ak.render_sheet(f"{sheet}/utama.png", shown, (0, -1, .06), (2400, 900), .94)
    for o in shown:
        bpy.data.objects.remove(o)
    body, scene = made["Badan"], bpy.context.scene
    body.hide_render = False
    cam = scene.camera
    cam.data.type, cam.data.ortho_scale = "ORTHO", .5
    cam.location, cam.rotation_euler = (0, -3, 1.68), (np.pi / 2, 0, 0)
    scene.render.resolution_x = scene.render.resolution_y = 700
    for face in ("Basis", "Kedip", "Geram"):
        for key in body.data.shape_keys.key_blocks[1:]:
            key.value = key.name == face
        scene.render.filepath = f"{sheet}/muka{face}.png"
        bpy.ops.render.render(write_still=True)
    for key in body.data.shape_keys.key_blocks[1:]:
        key.value = 0


def build(folder):
    rig, pieces = hero.build(folder)
    rest = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in rig.data.bones}
    tone = golek.tinted(pieces, SKIN)
    body = golek.petruk(folder, rest, TRIANGLES)
    limbs, wrist = golek.of("hand", "shin", "foot"), min(rest[f"hand.{s}"][0].z for s in "LR")
    calf = rest["shin.L"][0].z - .16
    leg = lambda w: w[:, golek.of("shin")].sum(1) > .5
    skin = golek.part(pieces["Badan"], lambda w, co: (w[:, limbs].sum(1) > .5) & ~(leg(w) & (co[:, 2] > calf)) | (w[:, golek.of("forearm")].sum(1) > .5) & (co[:, 2] < wrist + .02))
    # The trousers hide the leg down to the calf, together with the thigh.
    knee = golek.part(pieces["Badan"], lambda w, co: leg(w) & (co[:, 2] > calf - .012))
    # A slimmer neck inside the carved one closes the slits left where the head was turned.
    nape = rest["head"][0].z + .07
    core = golek.part(pieces["Badan"], lambda w, co: (w[:, golek.of("neck")].sum(1) > .4) | (w[:, golek.of("head")].sum(1) > .5) & (co[:, 2] < nape))
    co = actors.coords(core)
    co[:, :2] += (co[:, :2].mean(0) - co[:, :2]) * .22
    core.data.vertices.foreach_set("co", co.ravel())
    made = {name: golek.part(pieces[name]) for name in CLOTHS}
    # Petruk always wears the trousers under the hip cloth, so they stay close to the thigh there.
    pangsi, hem = made["Pangsi"].data, rest["shin.L"][0].z + .16
    co, normal = actors.coords(made["Pangsi"]), np.empty(len(pangsi.vertices) * 3)
    pangsi.vertices.foreach_get("normal", normal)
    co -= normal.reshape(-1, 3) * .028 * hero.smooth(hem, hem + .1, co[:, 2])[:, None]
    pangsi.vertices.foreach_set("co", co.ravel())
    made["Kelat"] = golek.part(pieces["Kelat"], lambda w, co: co[:, 2] < .7)
    made["Paha"] = lib.join([made["Paha"], knee], "Paha")
    for o in (skin, core, *made.values()):
        for i, m in enumerate(o.data.materials):
            if m.name.split(".")[0] in ("Kulit", "Raka__Kulit"):
                o.data.materials[i] = tone
    w = hero.weights(body)
    mark_vest(body, w, tail(body, w))
    made["Badan"] = lib.join([body, skin, core], "Badan")
    faces(made["Badan"])
    # The enemies in golek.py wear these too, and the game takes the materials from this file.
    lent = [pieces[n] for n in ("Antakusuma", "Kelat")]
    materials = list(dict.fromkeys(m for o in (*made.values(), *lent) for m in o.data.materials))
    for o in list(bpy.data.objects):
        if o is not rig and o not in made.values():
            bpy.data.objects.remove(o)
    return rig, made, materials


if __name__ == "__main__":
    folder, sheet = sys.argv[-2:]
    rig, made, materials = build(folder)
    for name, o in made.items():
        o.name = o.data.name = name
        for p in o.data.polygons:
            p.use_smooth = True
        o.parent = rig
        lib.merge_materials(o, "Raka")
    # One triangle for each material, because merging drops the unused ones.
    every = bpy.data.objects.new("Semua", bpy.data.meshes.new("Semua"))
    every.data.from_pydata([(i, j, 0) for i in range(len(materials)) for j in range(3)], [], [(3 * i, 3 * i + 1, 3 * i + 2) for i in range(len(materials))])
    for i, m in enumerate(materials):
        every.data.materials.append(m)
        every.data.polygons[i].material_index = i
    lib.merge_materials(every, "Raka")
    lib.describe("Raka", every, 2048, True)
    bpy.data.objects.remove(every)
    print("DONE Raka", {n: lib.triangles(o) for n, o in made.items()})
    os.makedirs(sheet, exist_ok=True)
    show(sheet, made, (("Pangsi", "Samping"), ("Dodot", "Cinde", "Kelat", "Praba")))
    if os.environ.get("LOOK"):
        sys.exit()
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    bpy.context.scene.render.fps = 30
    build_clips(rig)
    mocap.build(rig)
    add_tail(rig)
    for o in made.values():
        o.hide_render = False
        o.modifiers.new("Armature", "ARMATURE").object = rig
    # The file keeps the pose it is saved in, and the game measures the sockets in the hands from it.
    rig.animation_data.action = None
    for bone in rig.pose.bones:
        bone.matrix_basis.identity()
    ak.export_fbx([rig, *made.values()], "Raka", anim=True)
    print("EXPORTED")
