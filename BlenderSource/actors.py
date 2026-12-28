"""Moves downloaded characters onto the shared skeleton: blender -b -P actors.py -- <folder of .blend> <name>

The mesh is posed from its own rest pose into ours, then bound to the shared bones,
so every clip in clips.py plays on every character.
"""
import os
import heapq
import re
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
import akiklib as ak
import library as lib
from rig import JOINTS, HIP_H, make_armature

# Two period models dress the whole cast; dyes, hair and wraps tell the people apart.
SOURCE = dict(Raka="Prajurit", WargaA="Pangeran", WargaC="Pangeran", KiWira="Prajurit", Prabu="Prajurit", Wadya="Prajurit", WargaB="Nyai", Pitar="Tuah")
BUDGET = dict(KiWira=26000, Prabu=26000, Wadya=15000, WargaA=12000, WargaB=14000, WargaC=12000,
              Pitar=24000)
# Dye for the red skirt of the Pangeran model.
DYE = dict(WargaA="4A5A78", WargaC="8A6A3A")
SKIN = "7E5237"
# Material name fragments to repaint on the other two models; None drops the part. Grey cloth textures take the colour as a dye.
LOOKS = dict(
    KiWira={"fur2": SKIN, "skin4": "6B3A2C", "Hair": "C9C4B8", "Plum": "C9C4B8", "78mat": "E9E0CC", "63mat": "D8CDB4", "FrontColor": "E9E0CC", "Buckle": None, "Ring": None, "p2": None},
    Prabu={"fur2": SKIN, "skin4": "6B3A2C", "Hair": "17120F", "78mat": "B98A35", "63mat": "4A1C1A", "Buckle": None, "Ring": None, "p2": None},
    Wadya={"fur2": "6E4730", "skin4": "5C3226", "Hair": "17120F", "78mat": "5A2E63", "63mat": "2A2430", "FrontColor": "5A2E63", "gold": None, "65mat": None, "66mat": None, "Buckle": None, "Ring": None, "p2": None},
    WargaB={"Part_3": None, "Top": "9A5B3C", "Bottom": SKIN, "Footwear": "3A2618"},
)
# Long cloth wrapped from waist to hem: hem height as a share of hip height, colour.
WRAP = dict(KiWira=(.28, "E4D9BF"), Prabu=(.30, "7A2620"), WargaB=(.07, "5B2F28"))

# Source bone names per shared bone; anything unmatched follows its parent.
NAMES = [
    ("hips", r"Hips|CC_Base_(Hip|Pelvis)"), ("spine", r"Spine(?!\d)|CC_Base_(Waist|Spine01)"), ("chest", r"Spine[12](?!\d)|CC_Base_Spine02"),
    ("neck", r"Neck\d?(?!\w*Twist02)|CC_Base_NeckTwist"), ("head", r"Head(?!Top)|CC_Base_Head"),
]
for side, long, short in (("L", "Left", "L"), ("R", "Right", "R")):
    NAMES += [(f"chest", rf"{long}Shoulder|CC_Base_{short}_Clavicle"),
              (f"upperarm.{side}", rf"{long}Arm|CC_Base_{short}_Upperarm"), (f"forearm.{side}", rf"{long}ForeArm(?!\d)|CC_Base_{short}_Forearm"),
              (f"hand.{side}", rf"{long}Hand(?=_|$)|CC_Base_{short}_Hand"), (f"thigh.{side}", rf"{long}UpLeg|CC_Base_{short}_Thigh(?!Twist)"),
              (f"shin.{side}", rf"{long}Leg|CC_Base_{short}_Calf(?!Twist)"), (f"foot.{side}", rf"{long}Foot|CC_Base_{short}_Foot"),
              (f"toe.{side}", rf"{long}ToeBase|CC_Base_{short}_ToeBase(?!Share)")]

# Joint landmarks for unrigged models: height, turn to face -Y, then (outward, down) in 1/500 of the height, measured on the front view.
PANGERAN = (1.7, 0, dict(neck=78, spine=205, chest=150, head=64, hips=240, shoulder=(52, 103), elbow=(74, 190), wrist=(78, 250), tip=(80, 298), thigh=(22, 240), knee=(28, 355), ankle=(30, 472)))
MARKS = dict(
    WargaA=PANGERAN, WargaC=PANGERAN,
    Pitar=(1.75, 0, dict(neck=78, spine=205, chest=150, head=64, hips=243, shoulder=(56, 107), elbow=(77, 182), wrist=(85, 251), tip=(86, 298), thigh=(25, 243), knee=(41, 360), ankle=(48, 472))),
)


def canon(name):
    base = name.split(":")[-1].replace("_scaleCompensation", "")
    for bone, pattern in NAMES:
        if re.match(pattern, base):
            return bone
    return None


def rig_parts(name, folder):
    """The separate meshes of a rigged source turned to face -Y, its joints, and which shared bone owns each source bone."""
    meshes = [o for o in lib.load(f"{folder}/{SOURCE.get(name, name)}.blend") if any(m.type == "ARMATURE" for m in o.modifiers)]
    arm = next(m.object for m in meshes[0].modifiers if m.type == "ARMATURE")
    joints, owner = {}, {}
    for b in arm.data.bones:  # parents come first
        bone = canon(b.name)
        owner[b.name] = bone or (owner[b.parent.name] if b.parent else "hips")
        if bone and bone not in joints and not (bone == "chest" and "houlder" in b.name + "Clavicle" * ("Clavicle" in b.name)):
            joints[bone] = arm.matrix_world @ b.head_local
    for b in arm.data.bones:
        for side, word in (("L", "Left"), ("R", "Right")):
            if re.search(rf"{word}HandMiddle1|{word}HandIndex1|CC_Base_{side}_Mid1", b.name) and f"tip.{side}" not in joints:
                joints[f"tip.{side}"] = arm.matrix_world @ b.head_local
    up = (joints["head"] - joints["hips"]).normalized()
    left = joints["upperarm.L"] - joints["upperarm.R"]
    left = (left - up * left.dot(up)).normalized()
    turn = Matrix((left, up.cross(left), up)).to_4x4()
    look = LOOKS.get(name, {})
    dropped = [key for key, colour in look.items() if colour is None]
    parts = [lib.bake_world(o) for o in meshes if not any(key in o.data.materials[0].name for key in dropped)]
    for o in parts:
        o.data.transform(turn)
        for key, colour in look.items():
            if key in o.data.materials[0].name:
                lib.dye(o.data.materials[0], colour)
    return parts, {k: turn @ v for k, v in joints.items()}, owner


def rigged(name, folder):
    parts, joints, owner = rig_parts(name, folder)
    lib.reduce_to(parts, BUDGET[name])
    body = lib.join(parts, name)
    return body, joints, {g.index: owner[g.name] for g in body.vertex_groups if g.name in owner}


def disarm(body):
    """Takes the modelled sword out of Pitar's right hand, so that he can hold one of ours. Measured on the front view in 1/1000 of his height."""
    co = coords(body)
    lo, hi = co.min(0), co.max(0)
    k = (hi[2] - lo[2]) / 1000
    x, y = (co[:, 0] - (lo[0] + hi[0]) / 2) / k + 500, (hi[2] - co[:, 2]) / k
    blade = (x < 385) & (y > 558 + (x - 343) * .81)
    pommel = (x > 396) & (x < 420) & (y > 494) & (y < 526)
    gone = blade | pommel
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if any(gone[v.index] for v in f.verts)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(body.data)
    bm.free()


def marked(name, folder):
    height, turn, marks = MARKS[name]
    parts = [lib.bake_world(o) for o in lib.load(f"{folder}/{SOURCE.get(name, name)}.blend")]
    body = lib.join(parts, name)  # joined first: the sculpts come in chunks whose borders must weld
    if name == "Pitar":
        disarm(body)
    lib.reduce_to([body], BUDGET[name])
    body.data.transform(Matrix.Rotation(np.radians(turn), 4, "Z"))
    co = coords(body)
    lo, hi = co.min(0), co.max(0)
    mid = (lo + hi) / 2
    k = (hi[2] - lo[2]) / 500

    def depth(x, z, r=14):
        near = co[(abs(co[:, 0] - x) < r * k) & (abs(co[:, 2] - z) < r * k)]
        return float((near[:, 1].min() + near[:, 1].max()) / 2) if len(near) else float(mid[1])

    joints = {}
    for bone in ("hips", "spine", "chest", "neck", "head"):
        z = hi[2] - marks[bone] * k
        joints[bone] = Vector((mid[0], depth(mid[0], z), z))
    for side, s in (("L", 1), ("R", -1)):
        for bone, mark in (("upperarm", "shoulder"), ("forearm", "elbow"), ("hand", "wrist"), ("tip", "tip"), ("thigh", "thigh"), ("shin", "knee"), ("foot", "ankle")):
            x, z = mid[0] + s * marks[mark][0] * k, hi[2] - marks[mark][1] * k
            joints[f"{bone}.{side}"] = Vector((x, depth(x, z, 6 if bone in ("hand", "tip") and SOURCE.get(name) == "Pangeran" else 14), z))
        ankle = joints[f"foot.{side}"]
        joints[f"toe.{side}"] = ankle + Vector((0, -50 * k, -14 * k))
    return body, joints, None


def coords(o):
    co = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


def normalise(body, joints):
    """Scales so the hip joints sit at the height the leg clips expect, feet on the floor, centred."""
    floor = np.percentile(coords(body)[:, 2], .1)
    joints["hips"] = (joints["thigh.L"] + joints["thigh.R"]) / 2
    s = HIP_H / (joints["hips"].z - floor)
    m = Matrix.Scale(s, 4) @ Matrix.Translation(-Vector((joints["hips"].x, joints["hips"].y, floor)))
    body.data.transform(m)
    return {k: m @ v for k, v in joints.items()}


def fit(src):
    """Shared skeleton with this character's own torso and arm lengths. Returns joints and the pose that reaches them."""
    rest = {j[0]: (Vector(j[1]), Vector(j[2])) for j in JOINTS}
    out, move = dict(root=rest["root"]), {}

    def segment(bone, head, src_head, src_tail, length=None):
        d = (rest[bone][1] - rest[bone][0]).normalized()
        s = src_tail - src_head
        length = length or s.length
        out[bone] = (head, head + d * length)
        turn = s.normalized().rotation_difference(d).to_matrix().to_4x4()
        stretch = Matrix.Scale(length / s.length, 4, s.normalized())
        move[bone] = Matrix.Translation(head) @ turn @ stretch @ Matrix.Translation(-src_head)

    torso = ("hips", "spine", "chest", "neck", "head")
    for bone, above in zip(torso, torso[1:] + (None,)):
        head = Vector((0, 0, src[bone].z))
        top = src[above].z if above else src[bone].z + .28
        out[bone] = (head, Vector((0, 0, top)))
        move[bone] = Matrix.Translation(head - src[bone])
    for side, s in (("L", 1), ("R", -1)):
        shoulder = move["chest"] @ src[f"upperarm.{side}"]
        segment(f"upperarm.{side}", shoulder, src[f"upperarm.{side}"], src[f"forearm.{side}"])
        segment(f"forearm.{side}", out[f"upperarm.{side}"][1], src[f"forearm.{side}"], src[f"hand.{side}"])
        wrist = src[f"hand.{side}"]
        tip = src.get(f"tip.{side}", wrist + (wrist - src[f"forearm.{side}"]).normalized() * .1)
        segment(f"hand.{side}", out[f"forearm.{side}"][1], wrist, tip)
        grip = out[f"hand.{side}"][0] + Vector((0, 0, -.075))
        out[f"weapon.{side}"] = (grip, grip + Vector((0, -.2, 0)))
        hip = Vector((src[f"thigh.{side}"].x, 0, HIP_H))
        for bone, below in (("thigh", "shin"), ("shin", "foot"), ("foot", "toe")):
            full = f"{bone}.{side}"
            segment(full, hip, src[full], src[f"{below}.{side}"], None if bone == "foot" else (rest[full][1] - rest[full][0]).length)
            hip = out[full][1]
    back = Vector((0, .13, out["neck"][0].z - .04))
    for bone in ("cape1", "cape2"):
        out[bone] = (back, back + rest[bone][1] - rest[bone][0])
        back = out[bone][1]
    return [(b, *out[b], parent) for b, _, _, parent in JOINTS], move


def weights_from_source(body, owner):
    bones = [j[0] for j in JOINTS]
    w = np.zeros((len(body.data.vertices), len(bones)))
    for v in body.data.vertices:
        for g in v.groups:
            bone = owner.get(g.group, "hips").replace("toe", "foot")
            w[v.index, bones.index(bone)] += g.weight
    return bones, w


def free_hands(body, joints):
    """The sash knot is modelled onto the right wrist; cuts the faces that tie cloth and arm together."""
    co = coords(body)
    arm = np.zeros(len(co), bool)
    for s in "LR":
        for a, b in (("forearm", "hand"), ("hand", "tip")):
            p, ab = np.array(joints[f"{a}.{s}"]), np.array(joints[f"{b}.{s}"] - joints[f"{a}.{s}"])
            t = np.clip(((co - p) @ ab) / (ab @ ab), 0, 1.3 if b == "tip" else 1)
            arm |= np.linalg.norm(co - p - t[:, None] * ab, axis=1) < .056
    below = co[:, 2] < joints["forearm.R"].z - .06
    bm = bmesh.new()
    bm.from_mesh(body.data)
    ties = [f for f in bm.faces if all(below[v.index] for v in f.verts) and len({bool(arm[v.index]) for v in f.verts}) == 2]
    bmesh.ops.delete(bm, geom=ties, context="FACES")
    bm.to_mesh(body.data)
    bm.free()
    print("CUT", len(ties), "faces between hand and cloth")


def over_surface(body, co, start):
    """Distance from the vertex nearest to a point, walking along edges."""
    near = [[] for _ in co]
    for e in body.data.edges:
        a, b = e.vertices
        length = float(np.linalg.norm(co[a] - co[b]))
        near[a].append((b, length))
        near[b].append((a, length))
    _, first, weld = np.unique(np.round(co, 4), axis=0, return_index=True, return_inverse=True)
    for i, j in enumerate(first[weld.ravel()]):
        if i != j:
            near[i].append((j, 0.0))
            near[j].append((i, 0.0))
    way = np.full(len(co), np.inf)
    seed = int(np.argmin(np.linalg.norm(co - np.array(start), axis=1)))
    way[seed] = 0
    heap = [(0.0, seed)]
    while heap:
        walked, i = heapq.heappop(heap)
        if walked > way[i]:
            continue
        for j, step in near[i]:
            if walked + step < way[j]:
                way[j] = walked + step
                heapq.heappush(heap, (way[j], j))
    return way


def weights_from_distance(body, joints):
    """Heat-style weights for unrigged meshes: nearest bones win, then the result is smoothed over the surface."""
    bones = [j[0] for j in JOINTS]
    co = coords(body)
    chain = dict(hips="spine", spine="chest", chest="neck", neck="head")
    segs = {b: (joints[b], joints[t]) for b, t in chain.items()}
    segs["head"] = (joints["head"], joints["head"] + Vector((0, 0, .22)))
    for s in "LR":
        for b, t in (("upperarm", "forearm"), ("forearm", "hand"), ("hand", "tip"), ("thigh", "shin"), ("shin", "foot"), ("foot", "toe")):
            segs[f"{b}.{s}"] = (joints[f"{b}.{s}"], joints[f"{t}.{s}"])
    # Thicker body parts reach further, so torso cloth stays with the torso.
    reach = dict(hips=1.7, spine=1.9, chest=2.1, neck=1, head=1.7, thigh=1.35, shin=1.1, foot=1, upperarm=1, forearm=.95, hand=.95)
    d = np.full((len(co), len(bones)), 1e9)
    for b, (p, q) in segs.items():
        p, ab = np.array(p), np.array(q - p)
        t = np.clip(((co - p) @ ab) / (ab @ ab), 0, 1)
        d[:, bones.index(b)] = np.linalg.norm(co - p - t[:, None] * ab, axis=1) / reach[b.split(".")[0]]
    for s, sign in (("L", 1), ("R", -1)):  # limbs never pull the other side
        wrong = co[:, 0] * sign < -.01
        for b in ("upperarm", "forearm", "hand", "thigh", "shin", "foot"):
            d[wrong, bones.index(f"{b}.{s}")] = 1e9
    for s in "LR":  # cloth beside a hand belongs to the hips: count the way over the skin, not through the air
        far = over_surface(body, co, joints[f"forearm.{s}"]) > .16 + 1.35 * np.linalg.norm(co - np.array(joints[f"forearm.{s}"]), axis=1)
        for b in ("forearm", "hand"):
            d[far, bones.index(f"{b}.{s}")] = 1e9
    w = 1 / np.maximum(d, .004) ** 6
    w /= w.sum(1, keepdims=True)
    edges = np.array([e.vertices for e in body.data.edges])
    # Seams split vertices, so smooth across coincident positions too.
    _, weld = np.unique(np.round(co, 4), axis=0, return_inverse=True)
    weld = weld.ravel()
    n = weld.max() + 1
    we = np.zeros((n, len(bones)))
    np.add.at(we, weld, w)
    we /= np.bincount(weld)[:, None]
    a, b = weld[edges].T
    degree = np.bincount(np.r_[a, b], minlength=n)[:, None] + 1
    for _ in range(12):
        total = we.copy()
        np.add.at(total, a, we[b])
        np.add.at(total, b, we[a])
        we = total / degree
    return bones, we[weld]


def assign(body, bones, w):
    body.vertex_groups.clear()
    w[w < .02] = 0
    kept = np.argsort(w, 1)[:, :-4]
    np.put_along_axis(w, kept, 0, 1)
    empty = w.sum(1) == 0
    w[empty, bones.index("hips")] = 1
    w /= w.sum(1, keepdims=True)
    for i, bone in enumerate(bones):
        g = body.vertex_groups.new(name=bone)
        for v in np.nonzero(w[:, i])[0]:
            g.add([int(v)], float(w[v, i]), "REPLACE")


def conform(body, move):
    """Poses the mesh into the shared rest pose with volume-preserving skinning."""
    pose = make_armature("Pose", [(b, m.inverted() @ Vector(), m.inverted() @ Vector() + Vector((0, 0, .1)), None) for b, m in move.items()])
    for b, m in move.items():
        pose.pose.bones[b].matrix = m @ pose.data.bones[b].matrix_local
    bpy.context.view_layer.update()
    lib.modify(body, "ARMATURE", object=pose, use_deform_preserve_volume=True)
    bpy.data.objects.remove(pose)


def dye_skirt(body, colour):
    """Gives the red faces of the skirt their own dyed material."""
    material = body.data.materials[0]
    image = lib.upstream(lib.base_colour(material), "TEX_IMAGE").image
    w, h = image.size
    px = np.empty(w * h * 4, np.float32)
    image.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    cloth = material.copy()
    cloth.name = "Kain"
    body.data.materials.append(cloth)
    uv = body.data.uv_layers[0].data
    waist = coords(body)[:, 2].max() * .58
    for p in body.data.polygons:
        u, v = np.mean([uv[i].uv for i in p.loop_indices], 0) % 1
        r, g, _, _ = px[int(v * h) % h, int(u * w) % w]
        if p.center.z < waist and r > g * 1.9:
            p.material_index = len(body.data.materials) - 1
    lib.dye(cloth, colour)


def wrap(body, joints, hem, colour):
    """A kain wound around the hips, pleated at the front, that takes the place of whatever the model wore there."""
    co = coords(body)
    top, low = joints["spine"].z + .02, joints["thigh.L"].z * hem
    middle = joints["hips"].y
    verts, faces, uvs, around, rows = [], [], [], 64, 18
    # Cloth hangs from the widest place above it and never tucks back in under the hips.
    half, deep = .15, .12
    for i in range(rows):
        t = i / (rows - 1)
        z = top + (low - top) * t
        ring = co[(abs(co[:, 2] - z) < .05) & (abs(co[:, 0]) < .24)]
        if len(ring) and t < .45:
            half = max(half, np.percentile(abs(ring[:, 0]), 92) + .012)
            deep = max(deep, np.percentile(abs(ring[:, 1] - middle), 92) + .012)
        for k in range(around + 1):
            a = k / around * 2 * np.pi - np.pi / 2
            front = max(0, -np.sin(a)) ** 6
            fold = 1 - .10 * t + .025 * t * np.sin(a * 7 + 1) + .05 * t * front * np.cos(a * 26)
            verts.append((np.cos(a) * half * fold, middle + np.sin(a) * deep * fold, z + .05 * t * (1 - front)))
            uvs.append((k / around * 3, t * 1.6))
    for i in range(rows - 1):
        for k in range(around):
            n = i * (around + 1) + k
            faces.append((n, n + around + 1, n + around + 2, n + 1))
    mesh = bpy.data.meshes.new("Kain")
    mesh.from_pydata(verts, [], faces)
    layer = mesh.uv_layers.new(name="UVMap")
    for loop in mesh.loops:
        layer.data[loop.index].uv = uvs[loop.vertex_index]
    cloth = bpy.data.materials.new("KainPanjang")
    cloth.use_nodes = True
    lib.base_colour(cloth).default_value = (*lib.linear(colour), 1)
    mesh.materials.append(cloth)
    o = bpy.data.objects.new("Kain", mesh)
    bpy.context.scene.collection.objects.link(o)
    lib.modify(o, "SOLIDIFY", thickness=.006)
    # Trousers, belts and daggers under the cloth would poke through at every step.
    bm = bmesh.new()
    bm.from_mesh(body.data)
    inside = [f for f in bm.faces if all(
        low + .10 < v.co.z < top - .015 and (v.co.x / (half * 1.25)) ** 2 + ((v.co.y - middle) / (deep * 1.6)) ** 2 < 1 for v in f.verts)]
    bmesh.ops.delete(bm, geom=inside, context="FACES")
    bm.to_mesh(body.data)
    bm.free()
    return o


def build(folder, name):
    body, joints, owner = (marked if name in MARKS else rigged)(name, folder)
    joints = normalise(body, joints)
    if SOURCE.get(name) == "Pangeran":
        free_hands(body, joints)
    if name in DYE:
        dye_skirt(body, DYE[name])
    skeleton, move = fit(joints)
    bones, w = weights_from_source(body, owner) if owner else weights_from_distance(body, joints)
    assign(body, bones, w)
    if name in WRAP:
        cloth = wrap(body, joints, *WRAP[name])
        bones, w = weights_from_distance(cloth, joints)
        assign(cloth, bones, w)
        body = lib.join([body, cloth], name)
    conform(body, move)
    for poly in body.data.polygons:
        poly.use_smooth = True
    rig = make_armature("Rig", skeleton)
    body.parent = rig
    body.modifiers.new("Armature", "ARMATURE").object = rig
    lib.finish(body, name, 2048 if name == "Pitar" else 1024)
    return rig, body


if __name__ == "__main__":
    folder, name = sys.argv[-2:]
    rig, body = build(folder, name)
    for o in list(bpy.data.objects):
        if o not in (rig, body):
            bpy.data.objects.remove(o)
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    bpy.context.scene.render.fps = 30
    ak.export_fbx([rig, body], name)
