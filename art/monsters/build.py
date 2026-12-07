"""Build one monster model in Blender from data: art/monsters/<id>.json.

  blender -b -P art/monsters/build.py -- <id> glb          -> game/models/monsters/<id>.glb
  blender -b -P art/monsters/build.py -- <id> still [--yaw D] [--action A --frame F]
                                                            -> art/monsters/out/<id>_*.png

<id> is the Core's species name with spaces as underscores ("little dog" ->
little_dog), the name the view looks the model up by.

A body plan ("quadruped") turns the JSON's sizes into low-poly parts, each
skinned rigidly to one bone, and keys the loop animations (idle, walk). One
Blender unit is one Tile; the model stands on z 0 and faces -Y, which glTF
turns into +Z (Godot's model front).
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
argv = sys.argv[sys.argv.index("--") + 1:]
MON_ID, MODE = argv[0], argv[1]


def opt(name, default):
    return type(default)(argv[argv.index(name) + 1]) if name in argv else default


with open(os.path.join(HERE, MON_ID + ".json")) as f:
    D = json.load(f)
FPS = 30

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = FPS


# ---------- materials ----------

def material(name, rgb, rough=0.8):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (*rgb, 1)
    bsdf.inputs["Roughness"].default_value = rough
    return m


MATS = {k: material(k, v) for k, v in D["colors"].items()}
MAT_INDEX = {k: i for i, k in enumerate(MATS)}


# ---------- parts ----------

parts = []  # (object, bone name)


def box(name, bone, size, at, mat, bevel=0.25, taper=(1.0, 1.0), rot=(0, 0, 0)):
    """A bevelled box: size (x, y, z) metres centred at `at`. taper scales the
    -Y (front) end in x and z, for a snout or a muzzle."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        if v.co.y < 0:
            v.co.x *= taper[0]
            v.co.z *= taper[1]
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel * min(size) / 2,
                        segments=1, affect="EDGES")
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(at)) @ Euler(
        [math.radians(a) for a in rot]).to_matrix().to_4x4(), verts=bm.verts)
    return _obj(name, bone, bm, mat)


def cone(name, bone, r1, r2, depth, at, mat, rot=(0, 0, 0), verts=6):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=r1, radius2=r2,
                          depth=depth)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(at)) @ Euler(
        [math.radians(a) for a in rot]).to_matrix().to_4x4(), verts=bm.verts)
    return _obj(name, bone, bm, mat)


def _obj(name, bone, bm, mat):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in MATS.values():
        me.materials.append(m)
    for p in me.polygons:
        p.material_index = MAT_INDEX[mat]
        p.use_smooth = False
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.vertex_groups.new(name=bone).add(range(len(me.vertices)), 1.0, "REPLACE")
    parts.append(ob)
    return ob


# ---------- body plan: quadruped ----------

def quadruped(d):
    L, W, H = d["body"]          # body length, width, height
    leg, lw = d["leg"], d["leg_width"]
    z = leg + H / 2               # body centre height
    hs = d["head"]                # head cube size
    hy, hz = -L / 2 - hs * 0.15, z + H / 2 + hs * 0.35  # head centre
    bones = {
        # name: (head, tail, parent)
        "body": ((0, L / 2, z), (0, -L / 2, z), None),
        "head": ((0, -L / 2 + 0.02, z + H / 3), (0, hy, hz + hs / 2), "body"),
        "tail": ((0, L / 2, z + H / 3), (0, L / 2 + d["tail"], z + H / 3 + d["tail"] * 0.6), "body"),
    }
    legs = {}
    for side, sx in (("l", 1), ("r", -1)):
        for end, sy in (("f", -1), ("b", 1)):
            x, y = sx * (W / 2 - lw / 2), sy * (L / 2 - lw * 0.7)
            name = "leg_%s%s" % (end, side)
            bones[name] = ((x, y, z), (x, y, 0), "body")
            legs[name] = (x, y)

    # body: a chest block and a slimmer rear
    box("chest", "body", (W, L * 0.55, H), (0, -L * 0.2, z), "fur")
    box("rear", "body", (W * 0.9, L * 0.5, H * 0.88), (0, L * 0.25, z - H * 0.05), "fur")
    if "belly" in MATS:
        box("belly", "body", (W * 0.7, L * 0.6, H * 0.2), (0, -L * 0.1, z - H * 0.42), "belly", bevel=0.4)
    # head, muzzle, nose, eyes, ears
    box("skull", "head", (hs * 0.95, hs, hs * 0.9), (0, hy, hz), "fur")
    mz = d["muzzle"]
    box("muzzle", "head", (hs * 0.55, mz, hs * 0.45), (0, hy - hs / 2 - mz / 2 + 0.01, hz - hs * 0.2),
        "muzzle", taper=(0.75, 0.8))
    box("nose", "head", (hs * 0.22, hs * 0.12, hs * 0.16),
        (0, hy - hs / 2 - mz + 0.005, hz - hs * 0.08), "nose", bevel=0.4)
    for sx in (1, -1):
        box("eye", "head", (hs * 0.14, hs * 0.06, hs * 0.14),
            (sx * hs * 0.24, hy - hs / 2, hz + hs * 0.12), "eye", bevel=0.3)
        ex, tilt = d["ear"], d.get("ear_tilt", 15)
        cone("ear", "head", ex * 0.45, 0.0, ex, (sx * hs * 0.3, hy + hs * 0.15, hz + hs / 2 + ex / 2 - 0.01),
             "ear", rot=(-10, sx * tilt, 0), verts=4)
    # legs with paws
    for name, (x, y) in legs.items():
        box(name, name, (lw, lw, leg + 0.02), (x, y, leg / 2 + 0.01), "fur", taper=(1, 1))
        box(name + "_paw", name, (lw * 1.15, lw * 1.4, lw * 0.5), (x, y - lw * 0.2, lw * 0.25), "paw", bevel=0.4)
    # tail
    t = d["tail"]
    cone("tail", "tail", lw * 0.45, lw * 0.2, t * 1.15, (0, L / 2 + t * 0.45, z + H / 3 + t * 0.27),
         "fur", rot=(-59, 0, 0), verts=5)
    return bones


BODY_PLANS = {"quadruped": quadruped}
bones = BODY_PLANS[D["plan"]](D)

# ---------- join and rig ----------

bpy.ops.object.select_all(action="DESELECT")
for ob in parts:
    ob.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
mesh = bpy.context.active_object
mesh.name = MON_ID

arm_data = bpy.data.armatures.new(MON_ID + "_rig")
rig = bpy.data.objects.new(MON_ID + "_rig", arm_data)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
eb = {}
for name, (h, t, parent) in bones.items():
    b = arm_data.edit_bones.new(name)
    b.head, b.tail = Vector(h), Vector(t)
    eb[name] = b
for name, (_, _, parent) in bones.items():
    if parent:
        eb[name].parent = eb[parent]
bpy.ops.object.mode_set(mode="OBJECT")
mesh.parent = rig
mesh.modifiers.new("rig", "ARMATURE").object = rig
# Game size: real proportions, scaled up so the model reads from the play camera.
rig.scale = (D.get("scale", 1.0),) * 3

# ---------- animations ----------
# Each entry in D["anims"]: length in frames and per-bone channels
# {"bone": [axis, amplitude_deg, phase_turns]} or "loc": [axis, metres, phase].
# Keys are sampled as sines so every loop closes exactly.

AXES = {"x": 0, "y": 1, "z": 2}
rig.animation_data_create()
for anim_name, a in D["anims"].items():
    act = bpy.data.actions.new(anim_name)
    rig.animation_data.action = act
    n = a["frames"]
    for f in range(0, n + 1, a.get("step", 2)):
        scene.frame_set(f)
        for pb in rig.pose.bones:
            pb.rotation_mode = "XYZ"
            pb.rotation_euler = (0, 0, 0)
            pb.location = (0, 0, 0)
        for ch in a["channels"]:
            pb = rig.pose.bones[ch["bone"]]
            v = math.sin(2 * math.pi * (f / n * ch.get("rate", 1) + ch.get("phase", 0)))
            if ch.get("abs"):
                v = abs(v)
            if "rot" in ch:
                ax, deg = ch["rot"]
                e = list(pb.rotation_euler)
                e[AXES[ax]] += math.radians(deg) * v
                pb.rotation_euler = e
            else:
                ax, m = ch["loc"]
                l = list(pb.location)
                l[AXES[ax]] += m * v
                pb.location = l
        for pb in rig.pose.bones:
            pb.keyframe_insert("rotation_euler", frame=f)
            pb.keyframe_insert("location", frame=f)
    track = rig.animation_data.nla_tracks.new()
    track.name = anim_name
    track.strips.new(anim_name, 0, act)
    rig.animation_data.action = None

# ---------- output ----------

if MODE == "glb":
    out = os.path.join(ROOT, "game", "models", "monsters")
    os.makedirs(out, exist_ok=True)
    path = os.path.join(out, MON_ID + ".glb")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_animation_mode="NLA_TRACKS",
                              export_apply=False, export_yup=True)
    print("wrote", path, "verts", len(mesh.data.vertices), "tris",
          sum(len(p.vertices) - 2 for p in mesh.data.polygons))
else:
    act_name = opt("--action", "")
    frame = opt("--frame", 0)
    if act_name:
        rig.animation_data.action = bpy.data.actions[act_name]
        for tr in rig.animation_data.nla_tracks:
            tr.mute = True
    scene.frame_set(frame)
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = scene.render.resolution_y = 512
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.2, 0.2, 0.22, 1)
    scene.world = world
    bpy.ops.mesh.primitive_plane_add(size=3)
    bpy.context.active_object.data.materials.append(material("ground", (0.42, 0.4, 0.37)))
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3
    sun.rotation_euler = Euler((math.radians(50), 0, math.radians(30)))
    scene.collection.objects.link(sun)
    yaw = math.radians(opt("--yaw", 35))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    target = Vector((0, 0, 0.22))
    cam.location = target + Vector((math.sin(yaw) * -1.3, -math.cos(yaw) * 1.3, 0.55))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 50
    scene.camera = cam
    os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
    suffix = "_%s%d" % (act_name, frame) if act_name else ""
    scene.render.filepath = os.path.join(HERE, "out", "%s_yaw%d%s.png" % (MON_ID, math.degrees(yaw), suffix))
    bpy.ops.render.render(write_still=True)
    print("wrote", scene.render.filepath)
