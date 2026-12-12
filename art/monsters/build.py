"""Build one monster model in Blender from data: art/monsters/<id>.json.

  blender -b -P art/monsters/build.py -- <id> glb          -> game/models/monsters/<id>.glb
  blender -b -P art/monsters/build.py -- <id> still|sheet [--yaw D] [--pitch D] [--tag T] [--cell PX] [--action A --frame F]
                                                            -> art/monsters/out/<id>_*.png

<id> is the Core's species name with spaces as underscores ("little dog" ->
little_dog), the name the view looks the model up by.

A body plan ("quadruped") turns the JSON's sizes into low-poly parts, each
skinned rigidly to one bone, and keys the loop animations (idle, walk); the
"beast" plan instead grows one continuous skin with soft weights. One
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


# A colour is [r, g, b] or [r, g, b, roughness]; a part whose colour the JSON
# leaves out takes the first one (the body colour).
MATS = {k: material(k, v[:3], *v[3:]) for k, v in D["colors"].items()}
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
        p.material_index = MAT_INDEX.get(mat, 0)
        p.use_smooth = False
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.vertex_groups.new(name=bone).add(range(len(me.vertices)), 1.0, "REPLACE")
    parts.append(ob)
    return ob


# ---------- body plans ----------
# Each plan turns the JSON's sizes into parts and returns its bones:
# {name: (head, tail, parent)}. Body, wing and limb bones point forward (-Y) or
# down, so in the loops "loc z" is up, "rot z" turns, "rot x" swings a limb
# fore and aft, "rot y" rolls (wing flap) and "scale z" squashes.

def quadruped(d):
    L, W, H = d["body"]          # body length, width, height
    leg, lw = d["leg"], d["leg_width"]
    z = leg + H / 2               # body centre height
    hs = d["head"]                # head cube size
    sw, sl, sh = d.get("head_shape", [0.95, 1.0, 0.9])
    hy, hz = -L / 2 - hs * 0.15, z + H / 2 + hs * 0.35 + d.get("head_lift", 0)  # head centre
    t, ta = d["tail"], math.radians(d.get("tail_angle", 31))
    tail_root = (0, L / 2, z + H / 3)
    bones = {
        # name: (head, tail, parent)
        "body": ((0, L / 2, z), (0, -L / 2, z), None),
        "head": ((0, -L / 2 + 0.02, z + H / 3), (0, hy, hz + hs / 2), "body"),
        "tail": (tail_root, (0, L / 2 + t * math.cos(ta), z + H / 3 + t * math.sin(ta)), "body"),
    }
    legs = {}
    for side, sx in (("l", 1), ("r", -1)):
        for end, sy in (("f", -1), ("b", 1)):
            x, y = sx * (W / 2 - lw / 2 + d.get("leg_splay", 0)), sy * (L / 2 - lw * 0.7)
            name = "leg_%s%s" % (end, side)
            bones[name] = ((x, y, z), (x, y, 0), "body")
            legs[name] = (x, y)

    # body: a chest block and a slimmer rear
    box("chest", "body", (W, L * 0.55, H), (0, -L * 0.2, z), "fur")
    box("rear", "body", (W * 0.9, L * 0.5, H * 0.88), (0, L * 0.25, z - H * 0.05), "fur")
    if "belly" in MATS:
        box("belly", "body", (W * 0.7, L * 0.6, H * 0.2), (0, -L * 0.1, z - H * 0.42), "belly", bevel=0.4)
    for i, (x, y, r) in enumerate(d.get("spots", [])):   # markings on the back, in body fractions
        box("spot", "body", (W * r, L * r, H * 0.1), (W * x, L * y, z + H * 0.47), "spot", bevel=0.4)
    if path := d.get("shoulder_tendrils"):  # paired shoulder tentacles in torso units
        for sx in (1, -1):
            _tube("tendril", "body", [(sx * W * x, L * y, z + H * lift) for x, y, lift, _ in path],
                  [W * radius for _, _, _, radius in path], "tendril", verts=6)
    rider = d.get("rider")
    if rider:   # centaur: a human upper body where the neck would be
        n0 = len(parts)
        upper = humanoid(dict(rider, leg=0, leg_width=0, no_legs=True))
        off = Vector((0, -L / 2 + rider["torso"][1] * 0.5, z + H * 0.25))
        for ob in parts[n0:]:
            ob.data.transform(Matrix.Translation(off))
        del bones["head"]
        for name, (bh, bt, parent) in upper.items():
            if name != "body":
                bones[name] = (tuple(Vector(bh) + off), tuple(Vector(bt) + off), parent)
    else:
        neck = d.get("neck")
        if neck:   # [length, degrees above level]: horses and dragons hold the head up and out
            na = math.radians(neck[1])
            base = Vector(bones["head"][0])
            tip = base + Vector((0, -math.cos(na), math.sin(na))) * neck[0]
            hy, hz = tip.y - hs * sl * 0.3, tip.z + hs * 0.15 + d.get("head_lift", 0)
            bones["head"] = (tuple(base), (0, hy, hz + hs / 2), "body")
            nw = d.get("neck_width", W * 0.55)
            _along("neck", "head", base, tip, nw, nw * 1.15, "fur", taper=0.8)
            if d.get("mane"):
                up = Vector((0, math.sin(na), math.cos(na))) * nw * 0.55
                _along("mane", "head", base + up, tip + up + Vector((0, 0, hs * 0.3)), nw * 0.3, nw * d["mane"],
                       "mane", taper=0.9)
        _beast_head(d, hs, sw, sl, sh, hy, hz)
    for i in range(d.get("spines", 0)):   # a ridge of spikes down the back
        n = d["spines"]
        sp = H * 0.45 * (1 - 0.4 * abs(i / max(1, n - 1) - 0.4))
        cone("spine", "body", sp * 0.35, 0.0, sp, (0, -L * 0.4 + L * 0.85 * i / max(1, n - 1), z + H / 2 + sp * 0.4),
             "spine" if "spine" in MATS else "fur", rot=(-20, 0, 0), verts=4)
    if d.get("wings"):   # [span, chord, degrees raised]: dragon wings from the shoulders
        span, chord, up = d["wings"]
        # wing_fold: degrees the wing is swept back along the flank (0 spread out
        # sideways); a folded wing keeps a big dragon inside its tile
        f = math.radians(d.get("wing_fold", 0))
        outline = [(0, -chord * 0.25), (span * 0.55, -chord * 0.45), (span, -chord * 0.1),
                   (span * 0.8, chord * 0.35), (span * 0.45, chord * 0.25), (span * 0.2, chord * 0.5), (0, chord * 0.35)]
        outline = [(px * math.cos(f) - py * math.sin(f), px * math.sin(f) + py * math.cos(f)) for px, py in outline]
        for side, sx in (("l", 1), ("r", -1)):
            root = (sx * W * 0.35, -L * 0.15, z + H * 0.45)
            bones["wing_" + side] = (root, (root[0], root[1] - 0.1, root[2]), "body")
            _membrane("wing_" + side, root, sx, outline, up, "wing" if "wing" in MATS else "fur")
    # legs with paws
    for name, (x, y) in legs.items():
        box(name, name, (lw, lw, leg + 0.02), (x, y, leg / 2 + 0.01), "fur", taper=(1, 1))
        box(name + "_paw", name, (lw * 1.15, lw * 1.4, lw * 0.5), (x, y - lw * 0.2, lw * 0.25), "paw", bevel=0.4)
    # tail: a cone from the rump along the tail bone
    tl, tw = t * 1.15, lw * d.get("tail_width", 1.0)
    curl = math.radians(d.get("tail_curl", 0))
    if curl:   # degrees the tail turns along its length: it bends round the hip to lie by the flank
        n = 10
        pts, heading, p = [], 0.0, Vector(tail_root) - Vector((0, t * 0.08, 0))
        rest = tw * 0.3                       # lying on the floor
        for i in range(n + 1):
            p.z = tail_root[2] + (rest - tail_root[2]) * min(1.0, i / n * 2.5)   # drops to the floor, then lies there
            pts.append(tuple(p))
            p = p + Vector((math.sin(heading), math.cos(heading), 0)) * (tl / n)
            heading += curl / n
        _tube("tail", "tail", pts, [tw * 0.45 * (1 - 0.6 * i / n) for i in range(n + 1)],
              "tail" if "tail" in MATS else "fur", verts=5)
    else:
        mid = Vector(tail_root) + Vector((0, math.cos(ta), math.sin(ta))) * (tl / 2 - t * 0.08)
        cone("tail", "tail", tw * 0.45, tw * 0.2, tl, tuple(mid), "tail" if "tail" in MATS else "fur",
             rot=(-90 + math.degrees(ta), 0, 0), verts=5)
    return bones


def _beast_head(d, hs, sw, sl, sh, hy, hz):
    """A quadruped's head: skull, muzzle, nose, eyes, ears; `horn` a unicorn's,
    `horns` a pair swept back."""
    box("skull", "head", (hs * sw, hs * sl, hs * sh), (0, hy, hz), "fur")
    mz = d["muzzle"]
    front = hy - hs * sl / 2
    if mz:
        box("muzzle", "head", (hs * 0.55, mz, hs * 0.45), (0, front - mz / 2 + 0.01, hz - hs * 0.2),
            "muzzle", taper=tuple(d.get("muzzle_taper", [0.75, 0.8])))
    if d.get("nose", True):
        box("nose", "head", (hs * 0.22, hs * 0.12, hs * 0.16),
            (0, front - mz + 0.005, hz - hs * (0.08 if mz else 0.05)), "nose", bevel=0.4)
    if d.get("trunk"):
        t = d["trunk"]
        _tube("trunk", "head", [(0, front - y * t, hz - z * t) for y, z in
              [(-0.04, 0), (0.18, 0.18), (0.22, 0.75), (0.4, 0.88), (0.51, 0.74)]],
              [hs * f for f in (0.2, 0.18, 0.115, 0.09, 0.08)], "fur")
        for sx in (1, -1):
            _tube("tusk", "head", [(sx * hs * x, front - y * t, hz - z * hs) for x, y, z in
                  [(0.23, -0.02, 0.2), (0.3, 0.3, 0.35), (0.35, 0.63, 0.18), (0.32, 0.76, -0.15)]],
                  [hs * f for f in (0.1, 0.08, 0.055, 0.005)], "tusk")
    es = d.get("eye", 1.0)
    for sx in (1, -1):
        face_eye("head", (sx * hs * 0.24 * sw / 0.95, front, hz + hs * 0.12), hs * 0.14 * es, hs * 0.14 * es)
        if d.get("horns"):
            hl = d["horns"]
            a = math.radians(55)
            cone("horn", "head", hs * 0.12, 0.0, hl, (sx * hs * 0.28, hy + hs * sl * 0.2 + math.sin(a) * hl / 2,
                 hz + hs * sh / 2 + math.cos(a) * hl / 2 - 0.01), "horn" if "horn" in MATS else "fur",
                 rot=(-55, sx * 12, 0), verts=5)
        ex, tilt = d["ear"], d.get("ear_tilt", 15)
        if not ex:
            continue
        if d.get("ear_shape") == "round":
            cone("ear", "head", ex * 0.5, ex * 0.5, ex * 0.18, (sx * hs * 0.32, hy + hs * 0.1, hz + hs * sh / 2 + ex * 0.3),
                 "ear", rot=(80, 0, sx * tilt), verts=8)
        else:
            cone("ear", "head", ex * 0.45, 0.0, ex, (sx * hs * 0.3, hy + hs * 0.15, hz + hs * sh / 2 + ex / 2 - 0.01),
                 "ear", rot=(-10, sx * tilt, 0), verts=4)
    if d.get("horn"):
        hl, a = d["horn"], math.radians(40)
        cone("horn", "head", hs * 0.09, 0.0, hl, (0, front + hs * 0.15 - math.sin(a) * hl / 2,
             hz + hs * sh / 2 + math.cos(a) * hl / 2 - 0.01), "horn", rot=(40, 0, 0), verts=6)


def _membrane(bone, root, sx, pts, up, mat):
    """A thin wing: the outline pts ([out, back] from the root) mirrored by sx,
    tilted `up` degrees above level, extruded a little."""
    t = math.tan(math.radians(up))
    bm = bmesh.new()
    vs = [bm.verts.new((root[0] + sx * px, root[1] + py, root[2] + px * t)) for px, py in pts]
    f = bm.faces.new(vs if sx < 0 else vs[::-1])
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, vec=Vector((0, 0, -0.008)),
                        verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _obj("wing", bone, bm, mat)


def _humanoid_bones(hip, neck):
    return {
        "body": ((0, 0, hip), (0, -0.1, hip), None),
        "chest": ((0, 0, hip), (0, 0, neck), "body"),
        "head": ((0, 0, neck), (0, -0.1, neck), "chest"),
    }


def _head_units(h):
    def point(x, y, z):
        return (x * h, y * h, z * h)

    def form(name, bone, mat, rows, sides=8, trim=None):
        """Stack elliptical sections (z, x radius, y radius, x, y), bottom up.
        Trim colours the strip above a row without adding a separate shell."""
        bm = bmesh.new()
        rings = []
        for z, rx, ry, x, y in rows:
            rings.append([bm.verts.new(point(x + rx * math.sin(a), y - ry * math.cos(a), z))
                          for a in (math.tau * i / sides for i in range(sides))])
        bm.faces.new(rings[0][::-1])
        for low, high in zip(rings, rings[1:]):
            for i in range(sides):
                bm.faces.new((low[i - 1], low[i], high[i], high[i - 1]))
        bm.faces.new(rings[-1])
        ob = _obj(name, bone, bm, mat)
        for row, colour in (trim or {}).items():
            for i in range(sides):
                ob.data.polygons[1 + row * sides + i].material_index = MAT_INDEX[colour]

    return point, form


def gnome(d):
    """Stocky humanoid proportions in head units. Keep the humanoid clip pivots."""
    h = d["head"]
    hip = d["leg"] / h
    neck = hip + d["torso_height"] / h
    bones = _humanoid_bones(d["leg"], d["leg"] + d["torso_height"])
    face = neck + 0.5
    wizard = "robe" in d

    point, form = _head_units(h)
    form("coat", "chest", "shirt", [
        (hip - 0.12, 0.58, 0.44, 0, 0), (hip + 0.13, 0.55, 0.42, 0, 0),
        (hip + 0.27, 0.54, 0.41, 0, 0), (hip + 0.6, 0.61, 0.46, 0, 0),
        (neck - 0.17, 0.57, 0.36, 0, 0), (neck + 0.11, 0.33, 0.3, 0, 0)], 9 if d.get("badge") else 10, {1: "belt"})
    if wizard:
        hem = hip * (1 - d["robe"])
        form("robe", "body", "robe", [
            (hem, 0.77, 0.83, 0, 0), (hem + 0.07, 0.75, 0.8, 0, 0),
            (hip + 0.08, 0.51, 0.38, 0, 0)], 8, {0: "belt"})

    for side, s in (("l", 1), ("r", -1)):
        leg, arm = "leg_" + side, "arm_" + side
        x = s * 0.31
        bones[leg] = (point(x, 0, hip), point(x, 0, 0), "body")
        form("trousers", leg, "pants", [
            (0.32, 0.18, 0.19, x, 0), (0.72, 0.24, 0.24, x, 0), (hip + 0.09, 0.23, 0.26, x, 0)], 6)
        form("boot", leg, "boots", [
            (0, 0.23, 0.35, x, -0.12), (0.13, 0.24, 0.37, x, -0.12),
            (0.29, 0.2, 0.23, x, 0), (0.46, 0.22, 0.22, x, 0)])
        x = s * 0.63
        top = neck - 0.13
        wrist = top - d["arm"] / h * 0.8
        bones[arm] = (point(x, 0, top), point(x, 0, wrist - 0.24), "chest")
        form("sleeve", arm, "shirt", [
            (wrist, 0.19, 0.2, x * 1.14, -0.13), (wrist + 0.12, 0.19, 0.2, x * 1.14, -0.1),
            (top - 0.46, 0.17, 0.18, x * 1.1, 0.02), (top - 0.1, 0.22, 0.24, x, 0),
            (top + 0.11, 0.12, 0.14, x * 0.9, 0)], 7, {0: "belt"})
        _egg("hand", arm, point(0.16, 0.17, 0.2), point(x * 1.14, -0.17, wrist - 0.1), "skin", 6, 4)

    _egg("skull", "head", point(0.55, 0.51, 0.56), point(0, 0, face), "skin", 12, 6)
    tip = face - 0.19 - d["beard"] / h
    form("beard", "head", "beard", [
        (tip, 0.05, 0.06, 0.04, -0.61), (tip + 0.22, 0.26, 0.17, 0, -0.54),
        (face - 0.34, 0.46, 0.28, 0, -0.37), (face - 0.09, 0.5, 0.25, 0, -0.26)], 10)
    for s in (-1, 1):
        cone("ear", "head", 0.16 * h, 0.015 * h, 0.38 * h, point(s * 0.55, 0, face),
             "skin", rot=(0, s * 62, 0), verts=5)
        eye_part("head", point(0.093, 0.055, 0.1), point(s * 0.215, -0.443, face + 0.025),
                 (s * 0.36, -1, 0), 0.093 * h, rot=(0, 0, s * 21), segs=8, rings=5)
        _egg("brow", "head", point(0.16, 0.07, 0.055), point(s * 0.23, -0.432, face + 0.15),
             "beard", 5, 3, rot=(0, -s * 10, s * 24))
        _egg("moustache", "head", point(0.28, 0.13, 0.11), point(s * 0.2, -0.55, face - 0.24),
             "beard", 6, 4, rot=(0, s * 22, s * 14))
    _egg("nose", "head", point(0.17, 0.18, 0.16), point(0, -0.53, face - 0.085), "nose", 8, 5)

    # Roll the cap over the forehead and bend the crown back. The wizard
    # has a wide brim, the leader a gold band and the miner a leather one.
    base = face + (0.31 if wizard else 0.24)
    rise = d["cap_height"] / h + 0.24
    brim = 0.84 if wizard else 0.61
    form("cap", "head", "hat", [
        (base, brim, brim, 0, 0), (base + 0.085, brim + 0.015, brim + 0.015, 0, 0),
        (base + 0.13, 0.58, 0.58, 0, 0), (base + 0.24, 0.55, 0.55, 0, 0.015),
        (base + rise * 0.48, 0.4, 0.41, -0.04, 0.1), (base + rise * 0.8, 0.22, 0.23, -0.15, 0.26),
        (base + rise, 0.05, 0.05, -0.34, 0.48)], 9, {2: "belt"})
    if d.get("badge"):
        box("badge", "head", point(0.18, 0.07, 0.18), point(0, -0.56, base + 0.22),
            "belt", bevel=0, rot=(0, 45, 0))
    return bones


def _short_humanoid(d):
    """Reuse the box rig exactly. Shape the clothes and faces in head units."""
    h = d["head"]
    leg, lw = d["leg"], d["leg_width"]
    width, depth, height = d["torso"]
    aw = d["arm_width"]
    hip, neck = leg / h, (leg + height) / h
    bones = _humanoid_bones(leg, leg + height)
    point, form = _head_units(h)
    dwarf = d["style"] == "dwarf"
    kobold = d["style"] == "kobold"
    wrapped = "band" in MATS
    # Spend the original per-variant budgets on exposed faces and broad
    # cloth panels. The shambler without boots has the smallest mesh.
    bare = kobold and not wrapped and "boots" not in MATS
    helmet = "helmet" in d
    panels = 8 if bare else 10 if helmet or d["style"] == "goblin" else 12
    eyes = 8 if helmet or bare or "beard" in d else 10 if kobold else 12
    trim = "band" if wrapped else "belt" if "belt" in MATS else "pants"
    w, r = width / (2 * h), depth / (2 * h)
    lean = 0.18 if kobold else 0 if dwarf else 0.09
    rows = [(hip - 0.12, w, r * 1.14, 0, 0), (hip + 0.13, w * 0.87, r, 0, 0),
            (hip + 0.27, w * 0.86, r, 0, 0), (neck - 0.45, w, r * 1.18, 0, 0),
            (neck - 0.16, w * 1.09, r * 1.1, 0, -lean / 2), (neck + 0.17, 0.32, 0.31, 0, -lean)]
    bands = {1: trim}
    if wrapped:
        rows = [rows[0]]
        bands = {}
        for i in range(d["bands"]):
            z = hip + (i + 0.4) * height / h / d["bands"]
            radius = w * (0.9 if i < 2 else 1.04)
            bands[len(rows)] = trim
            rows.extend([(z, radius, r * 1.12, 0, 0), (z + 0.08, radius, r * 1.12, 0, 0)])
        rows.append((neck + 0.17, 0.32, 0.31, 0, -lean))
    form("tunic", "chest", "shirt", rows, panels, bands)

    for side, s in (("l", 1), ("r", -1)):
        foot, arm = "leg_" + side, "arm_" + side
        lx = s * (width / 2 - lw / 2 - 0.005)
        bones[foot] = ((lx, 0, leg), (lx, 0, 0), "body")
        x, leg_radius = lx / h, lw / (2 * h)
        form("trousers", foot, "pants", [
            (0.22, leg_radius * 0.8, leg_radius, x, 0.06), (hip * 0.62, leg_radius, leg_radius, x, -0.05),
            (hip + 0.09, leg_radius * 1.1, leg_radius * 1.22, x * 0.88, 0)], 8 if wrapped else 6)
        form("foot", foot, "boots" if "boots" in MATS else "skin", [
            (0, leg_radius * 1.2, 0.35, x, -0.13), (0.12, leg_radius * 1.22, 0.37, x, -0.13),
            (0.24, leg_radius, 0.22, x, 0.02), (0.38, leg_radius * 1.08, 0.22, x, 0.04)], 9 if wrapped and dwarf else 7,
            {2: trim} if wrapped else None)
        ax = s * (width / 2 + aw / 2 + 0.003)
        top = leg + height - aw * 0.4
        bones[arm] = ((ax, 0, top), (ax, 0, top - d["arm"]), "chest")
        x, z = ax / h, top / h
        wrist = z - d["arm"] * 0.8 / h
        a = 0.22 if dwarf else 0.17
        form("sleeve", arm, "shirt", [
            (wrist, a, a, x, -0.18), (wrist + 0.12, a, a, x, -0.14),
            (z - 0.46, a * 0.9, a, x * 1.07, 0.04), (z - 0.1, a * 1.25, a * 1.35, x, 0),
            (z + 0.12, a * 0.7, a * 0.8, x * 0.84, -lean / 2)], 9 if wrapped and dwarf else 7, {0: trim})
        _egg("hand", arm, point(a * 0.92, a, 0.2), point(x, -0.22, wrist - 0.11), "skin",
             7 if kobold and not (bare or helmet) else 6, 4)

    # Match the old crown height so automatic sizing preserves the rig scale.
    crown = neck + 1 + 0.005 / h
    face = crown - 0.55
    form("skull", "head", "skin", [
        (face - 0.5, 0.26, 0.27, 0, -lean - 0.08), (face - 0.31, 0.39, 0.43, 0, -lean - 0.06),
        (face - 0.1, 0.54, 0.5, 0, -lean), (face + 0.16, 0.55, 0.51, 0, -lean),
        (face + 0.38, 0.45, 0.43, 0, -lean + 0.04), (face + 0.55, 0.17, 0.2, 0, -lean + 0.08)],
        12, {1: trim, 3: trim} if wrapped else None)
    for s in (-1, 1):
        eye_part("head", point(0.12, 0.06, 0.096), point(s * 0.245, -lean - 0.432, face + 0.025),
                 (s * 0.45, -1, 0), 0.108 * h, rot=(0, -s * 12, s * 24), segs=eyes, rings=5)
        _egg("brow", "head", point(0.22, 0.1, 0.075), point(s * 0.25, -lean - 0.43, face + 0.15),
             "beard" if "beard" in MATS else "skin", 6, 3, rot=(0, -s * 17, s * 28))
        if "ear" in d:
            reach = d["ear"] / h
            form("ear", "head", "ear" if kobold else "skin", [
                (face - 0.17, 0.08, 0.06, s * 0.47, -lean),
                (face + 0.05, 0.21, 0.14, s * 0.55, -lean + 0.06),
                (face + 0.24, 0.16, 0.09, s * 0.71, -lean + 0.15),
                (face + (0.54 if kobold else 0.4), 0.012, 0.015, s * (0.51 + reach), 0.32)], 6 if kobold else 8)

    if kobold:
        tip = -lean - 0.5 - d["muzzle"] / h
        form("snout", "head", "skin", [
            (face - 0.41, 0.2, 0.18, 0, tip + 0.21), (face - 0.28, 0.31, 0.3, 0, tip + 0.28),
            (face - 0.24, 0.32, 0.31, 0, tip + 0.28), (face - 0.1, 0.3, 0.32, 0, tip + 0.27),
            (face + 0.04, 0.14, 0.18, 0, -lean - 0.43)], 8, {1: trim})
        if not bare:
            for s in (-1, 1):
                _egg("nostril", "head", point(0.048, 0.035, 0.038), point(s * 0.12, tip + 0.027, face - 0.1),
                     trim, 5, 3)
        t = d["tail"]
        bones["tail"] = ((0, depth / 2, leg), (0, depth / 2 + t, leg - t * 0.5), "body")
        _tube("tail", "tail", [point(x, r + y * t / h, hip - z) for x, y, z in
              [(0, -0.18, 0), (0, 0.32, 0.14), (0.08, 0.82, 0.39), (0.25, 1.25, 0.45), (0.39, 1.52, 0.36)]],
              [h * v for v in (0.2, 0.17, 0.12, 0.065, 0.012)], "skin")
    elif dwarf:
        if "beard" in d:
            tip = face - 0.19 - d["beard"] / h
            form("beard", "head", "beard", [
                (tip, 0.18, 0.1, 0, -0.65), (tip + 0.18, 0.25, 0.14, 0, -0.61),
                (tip + 0.27, 0.27, 0.16, 0, -0.6), (face - 0.42, 0.48, 0.32, 0, -0.37),
                (face - 0.09, 0.51, 0.26, 0, -0.26)], 12, {1: trim})
            for s in (-1, 1):
                _egg("moustache", "head", point(0.3, 0.14, 0.13), point(s * 0.21, -0.56, face - 0.27),
                     "beard", 8, 4, rot=(0, s * 26, s * 18))
        _egg("nose", "head", point(0.18, 0.19, 0.15), point(0, -0.54, face - 0.09), "nose", 8, 5)
    else:
        form("nose", "head", "skin", [
            (face - 0.22, 0.05, 0.07, 0, -0.81), (face - 0.12, 0.15, 0.17, 0, -0.69),
            (face + 0.03, 0.11, 0.14, 0, -0.59), (face + 0.21, 0.07, 0.08, 0, -0.54)], 9)
        form("jaw", "head", "skin", [
            (face - 0.49, 0.17, 0.12, 0, -0.42), (face - 0.31, 0.32, 0.2, 0, -0.47),
            (face - 0.27, 0.32, 0.21, 0, -0.46), (face - 0.12, 0.24, 0.13, 0, -0.48)], 8, {1: trim})

    if helmet:
        base = face + 0.24
        crown += 0.3 * d["helmet"] / h
        form("helmet", "head", "shirt" if kobold else "helmet", [
            (base, 0.61, 0.6, 0, -lean), (base + 0.1, 0.62, 0.61, 0, -lean),
            (base + 0.14, 0.56, 0.55, 0, -lean), (crown - 0.12, 0.41, 0.4, 0, -lean),
            (crown, 0.15, 0.15, 0, -lean)], 10, {0: trim})
    return bones


def humanoid(d):
    """Upright on two legs: kobolds, gnomes, goblins, hobbits, dwarves, orcs."""
    if d.get("style") == "gnome":
        return gnome(d)
    if d.get("style") in ("goblin", "kobold", "dwarf"):
        return _short_humanoid(d)
    leg, lw = d["leg"], d["leg_width"]
    W, D, H = d["torso"]
    hs, arm, aw = d["head"], d["arm"], d["arm_width"]
    hip, neck = leg, leg + H
    hz = neck + hs / 2 + 0.005
    sx_arm = W / 2 + aw / 2 + 0.003
    bones = _humanoid_bones(hip, neck)
    legs = not d.get("no_legs")   # a centaur's rider has a horse instead
    # torso, belt, pants; golems and mummies leave out belt and boots
    box("torso", "chest", (W, D, H), (0, 0, hip + H / 2), "shirt", taper=(1, 1), bevel=0.2)
    if "belt" in MATS:
        box("belt", "body", (W * 1.03, D * 1.05, H * 0.12), (0, 0, hip + H * 0.1), "belt", bevel=0.2)
    if d.get("robe"):   # fraction of the leg a skirt or robe covers, from the hip down
        rl = leg * d["robe"]
        box("robe", "body", (W * 1.05, D * 1.1, rl), (0, 0, hip - rl / 2 + 0.01), "robe", taper=(0.85, 1), bevel=0.2)
    if d.get("cloak"):  # a cape from the shoulders down the back, this far below the hip
        cl = H + d["cloak"]
        box("cloak", "chest", (W * 1.1, D * 0.25, cl), (0, D / 2 + D * 0.1, neck - cl / 2), "cloak", taper=(1, 1),
            bevel=0.2)
    if d.get("bands"):  # mummy wrappings: darker strips round the torso
        for i in range(d["bands"]):
            box("band", "chest", (W * 1.02, D * 1.04, H * 0.06),
                (0, 0, hip + H * (i + 0.5) / d["bands"]), "band", bevel=0.2, rot=(0, (i % 2 * 2 - 1) * 8, 0))
    if d.get("beard"):
        b = d["beard"]
        box("beard", "head", (hs * 0.7, hs * 0.25, b), (0, -hs / 2 - 0.005, neck + hs * 0.25 - b / 2 + hs * 0.05),
            "beard", taper=(0.7, 1))
    for side, sx in (("l", 1), ("r", -1)):
        x = sx * (W / 2 - lw / 2 - 0.005)
        if legs:
            bones["leg_" + side] = ((x, 0, hip), (x, 0, 0), "body")
            box("leg", "leg_" + side, (lw, lw, leg), (x, 0, leg / 2), "pants", bevel=0.2)
        if legs and "boots" in MATS:
            box("boot", "leg_" + side, (lw * 1.15, lw * 1.6, leg * 0.3), (x, -lw * 0.25, leg * 0.15), "boots",
                bevel=0.3)
        ax = sx * sx_arm
        top = neck - aw * 0.4
        bones["arm_" + side] = ((ax, 0, top), (ax, 0, top - arm), "chest")
        box("arm", "arm_" + side, (aw, aw, arm * 0.8), (ax, 0, top - arm * 0.4 + aw * 0.3), "shirt", bevel=0.2)
        box("hand", "arm_" + side, (aw * 0.9, aw * 0.9, arm * 0.25), (ax, 0, top - arm * 0.88), "skin", bevel=0.3)
        # eyes, ears
        face_eye("head", (sx * hs * 0.22, -hs * d.get("head_depth", 1.0) / 2, hz + hs * 0.08), hs * 0.14,
                 hs * 0.14 * d.get("eye", 1.0))
        ex = d.get("ear", 0)
        if ex:
            cone("ear", "head", hs * 0.12, 0.0, ex, (sx * (hs / 2 + ex / 2 - 0.01), 0, hz + hs * 0.1),
                 "ear" if "ear" in MATS else "skin", rot=(0, sx * (90 - d.get("ear_tilt", 20)), 0), verts=4)
    # head, nose or muzzle
    box("skull", "head", (hs, hs * d.get("head_depth", 1.0), hs), (0, 0, hz), "skin")
    mz = d.get("muzzle", 0)
    if mz:   # a "muzzle" colour makes it a beak
        box("muzzle", "head", (hs * 0.5, mz, hs * 0.4), (0, -hs / 2 - mz / 2 + 0.01, hz - hs * 0.18),
            "muzzle" if "muzzle" in MATS else "skin", taper=(0.7, 0.8) if "muzzle" not in MATS else (0.4, 0.5))
    elif d.get("nose", 0.18):
        nz = d.get("nose", 0.18)
        box("nose", "head", (hs * nz, hs * nz * 0.8, hs * nz * 1.2), (0, -hs / 2 - hs * nz * 0.3, hz - hs * 0.08),
            "nose" if "nose" in MATS else "skin", bevel=0.4)
    count = d.get("feelers", 0)  # mind flayers: a fan below the eyes
    for i in range(count):
        x = (i - (count - 1) / 2) / max(1, count - 1)
        _tube("feeler", "head", [(hs * x * spread, -hs * reach, hz - hs * drop) for spread, reach, drop in
              [(0.56, 0.45, 0.12), (0.75, 0.72, 0.28), (1, 0.8, 0.82), (1.33, 0.97, 0.72)]],
              [hs * f for f in (0.1, 0.09, 0.066, 0.01)], "feeler", verts=5)
    if d.get("hair"):
        box("hair", "head", (hs * 1.06, hs * 1.06, hs * d["hair"]), (0, hs * 0.05, hz + hs / 2 - hs * d["hair"] / 2 + 0.01),
            "hair", bevel=0.3)
    hat = d.get("hat")
    if hat:   # [radius, height]: a pointed cap
        cone("hat", "head", hat[0], 0.0, hat[1], (0, 0.01, hz + hs / 2 + hat[1] / 2 - 0.01), "hat",
             rot=(12, 0, 0), verts=6)
    helm = d.get("helmet")
    if helm:  # height of a round helmet over the top of the head
        cone("helmet", "head", hs * 0.62, hs * 0.45, helm, (0, 0, hz + hs / 2 - helm * 0.2), "helmet", verts=8)
    if d.get("tail"):
        t = d["tail"]
        bones["tail"] = ((0, D / 2, hip), (0, D / 2 + t, hip - t * 0.5), "body")
        tw = d.get("tail_width", lw)
        cone("tail", "tail", tw * 0.4, tw * 0.15, t * 1.1, (0, D / 2 + t * 0.45, hip - t * 0.22),
             "tail" if "tail" in MATS else "skin", rot=(-118, 0, 0), verts=5)
    if d.get("horns"):   # [length, degrees out from upright]: imps, devils, minotaurs
        hl, out = d["horns"]
        for sx in (1, -1):
            a = math.radians(out)
            cone("horn", "head", hs * 0.11, 0.0, hl, (sx * (hs * 0.3 + math.sin(a) * hl / 2), hs * 0.05,
                 hz + hs / 2 + math.cos(a) * hl / 2 - 0.02), "horn", rot=(-15, sx * out, 0), verts=5)
    if d.get("wings"):   # [span, chord, degrees raised]: bat wings from the upper back
        span, chord, up = d["wings"]
        for side, sx in (("l", 1), ("r", -1)):
            root = (sx * W * 0.2, D / 2 + 0.01, neck - H * 0.15)
            bones["wing_" + side] = (root, (root[0], root[1] - 0.1, root[2]), "chest")
            _membrane("wing_" + side, root, sx, [(0, -chord * 0.1), (span * 0.5, -chord * 0.2), (span, chord * 0.1),
                      (span * 0.75, chord * 0.5), (span * 0.45, chord * 0.35), (span * 0.2, chord * 0.7), (0, chord * 0.4)],
                      up, "wing" if "wing" in MATS else "skin")
    if d.get("heads") == 2:   # ettin, Demogorgon: the head built twice, side by side
        off = hs * 0.65
        for ob in list(parts):
            if ob.vertex_groups[0].name != "head":
                continue
            ob.data.transform(Matrix.Translation((-off, 0, 0)))
            me2 = ob.data.copy()
            me2.transform(Matrix.Translation((2 * off, 0, 0)))
            ob2 = bpy.data.objects.new(ob.name + "2", me2)
            scene.collection.objects.link(ob2)
            ob2.vertex_groups.new(name="head2").add(range(len(me2.vertices)), 1.0, "REPLACE")
            parts.append(ob2)
        h, t, p = bones["head"]
        bones["head"] = ((h[0] - off, h[1], h[2]), (t[0] - off, t[1], t[2]), p)
        bones["head2"] = ((h[0] + off, h[1], h[2]), (t[0] + off, t[1], t[2]), p)
    return bones


def _dome(name, bone, r, h, at, mat, sub=1, squash=1.0, base=-0.15):
    """A low-poly dome: an icosphere cut flat at `base` (in h; 0 = the equator, so
    a dome at z 0 sits on the floor instead of sinking into it)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * r, v.co.y * r * squash, max(v.co.z, base) * h))
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    return _obj(name, bone, bm, mat)


def _ball(name, bone, r, at, mat, segs=10, rings=7):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    bmesh.ops.translate(bm, vec=Vector(at), verts=bm.verts)
    return _obj(name, bone, bm, mat)


def _rand(i):
    """Deterministic scatter in [0, 1): models rebuild identically."""
    return (math.sin(i * 12.9898 + 78.233) * 43758.5453) % 1.0


def _box_blob(r, h, chest):
    if not chest:
        box("gel", "body", (2 * r, 2 * r, h), (0, 0, h / 2), "body", bevel=0.12)
        return
    # Mimics: a gaping lid and two rows of teeth.
    box("base", "body", (2 * r, 1.45 * r, h * 0.53), (0, 0, h * 0.265), "body", bevel=0.08)
    box("mouth", "body", (1.87 * r, 1.3 * r, h * 0.36), (0, 0.06 * r, h * 0.66), "mouth", bevel=0.05)
    box("lid", "body", (2 * r, 1.5 * r, h * 0.3), (0, 0, h * 0.87), "rim", rot=(-12, 0, 0))
    for i in range(9):
        up = i % 2
        cone("fang", "body", r * 0.11, 0, h * 0.24, ((i - 4) * r * 0.2, -r * 0.68, h * (0.62 + up * 0.14)),
             "tooth", rot=(180 * up, 0, 0), verts=4)


def blob(d):
    """A heap on the floor: lichens, molds, acid blobs; with `stalk`, a mushroom."""
    r, h = d["dome"]
    bones = {"body": ((0, 0, h * 0.4), (0, -r, h * 0.4), None)}
    if d.get("box"):
        _box_blob(r, h, d.get("chest"))
        top = h
    elif d.get("spire"):   # piercers: chipped stone tapering to a point
        cone("base", "body", r, r * 0.75, h * 0.3, (0, 0, h * 0.15), "body", verts=7)
        cone("tip", "body", r * 0.78, 0, h * 0.74, (0, 0, h * 0.63), "tip", verts=7)
        top = h
    elif d.get("stalk"):
        sr, sh, cr, ch = d["stalk"]
        cone("stem", "body", sr, sr * 0.8, sh, (0, 0, sh / 2), "stem", verts=7)
        _dome("cap", "body", cr, ch, (0, 0, sh - ch * 0.1), "body")
        top = sh + ch * 0.8
    else:
        _dome("body", "body", r, h, (0, 0, 0), "body", sub=d.get("smooth", 1), base=0)
        top = h * 0.9
        for i in range(d.get("lumps", 0)):
            a = 2 * math.pi * (i / d["lumps"] + _rand(i) * 0.2)
            lr = r * (0.35 + _rand(i + 9) * 0.2)
            _dome("lump", "body", lr, h * 0.6, (math.cos(a) * r * 0.7, math.sin(a) * r * 0.7, 0), "body", base=0)
    for i in range(d.get("fronds", 0)):       # lichen: leafy lobes round the base
        a = 2 * math.pi * i / d["fronds"] + _rand(i) * 0.5
        fr = r * (0.3 + _rand(i + 3) * 0.15)
        box("frond", "body", (fr * 2, fr * 1.2, h * 0.12), (math.cos(a) * r * 0.95, math.sin(a) * r * 0.95, h * 0.06),
            "frond" if "frond" in MATS else "body", rot=(0, 0, math.degrees(a) + 90), bevel=0.4)
    for i in range(d.get("spots", 0)):        # spores or warts on top
        a, rr = 2 * math.pi * _rand(i + 20), r * 0.75 * math.sqrt(_rand(i + 40))
        zz = top * math.sqrt(max(0.0, 1 - (rr / r) ** 2)) if not d.get("stalk") else top
        cr = d["stalk"][2] if d.get("stalk") else r
        rr = rr * cr / r
        if d.get("stalk"):
            zz = d["stalk"][1] + d["stalk"][3] * 0.9 * math.sqrt(max(0.0, 1 - (rr / cr) ** 2))
        _ball("spot", "body", r * d.get("spot_size", 0.1), (math.cos(a) * rr, math.sin(a) * rr, zz), "spot",
              segs=5, rings=3)
    if d.get("eyes"):
        ez = (d["stalk"][1] if d.get("stalk") else h * 0.55)
        er = (d["stalk"][0] if d.get("stalk") else r * 0.8)
        for sx in (1, -1):
            face_eye("body", (sx * r * 0.22, -er * 0.97, ez), r * 0.14, r * 0.16)
    return bones


def eye(d):
    """A floating sphere: floating eye (with `iris`), gas spore (without)."""
    r, fz = d["radius"], d["float"]
    zc = fz + r
    bones = {"body": ((0, 0, zc), (0, -r, zc), None)}
    if d.get("whorls"):   # vortex: offset rings widen towards the top
        n = d["whorls"]
        for i in range(n):
            t = (i + 0.5) / n
            _egg("whorl", "body", (r * (0.32 + t * 0.7), r * t, r * 1.65 / n),
                 (r * 0.12 * math.cos(i * 2), r * 0.12 * math.sin(i * 2), fz + r * 2 * t),
                 "rim" if i % 2 else "body", 9, 4, rot=(0, 9, i * 55))
    else:
        _ball("ball", "body", r, (0, 0, zc), "body", segs=d.get("segs", 12), rings=d.get("rings", 8))
    if d.get("iris"):
        ir = r * d["iris"]
        cone("iris", "body", ir, ir * 0.9, r * 0.12, (0, -r * 0.94, zc), "iris", rot=(90, 0, 0), verts=12)
        cone("pupil", "body", ir * 0.45, ir * 0.4, r * 0.06, (0, -r * 1.02, zc), "pupil", rot=(90, 0, 0), verts=10)
    for i in range(d.get("nubs", 0)):          # gas spore: knobs all over
        a, b = 2 * math.pi * _rand(i), math.acos(2 * _rand(i + 50) - 1)
        p = Vector((math.sin(b) * math.cos(a), math.sin(b) * math.sin(a), math.cos(b))) * r
        _ball("nub", "body", r * 0.16, (p.x, p.y, p.z + zc), "nub" if "nub" in MATS else "body", segs=5, rings=3)
    for i in range(d.get("tendrils", 0)):     # dangling feelers under the ball
        a = 2 * math.pi * i / d["tendrils"]
        tl = fz * 0.8
        cone("tendril", "body", r * 0.06, r * 0.02, tl, (math.cos(a) * r * 0.4, math.sin(a) * r * 0.4, fz + r * 0.2 - tl / 2),
             "tendril" if "tendril" in MATS else "body", verts=4)
    return bones


def bug(d):
    """Segmented body on thin legs: grid bug, spiders, ants, bees, beetles.
    `segments` run head first: [length, width, height]. Options: `mandibles`
    (length), `stripes` (bands on the last segment), `stinger` (length), `wings`
    ([span, length], on the leg segment) and `float` (hovers, legs dangling)."""
    lh = d["leg_height"]
    fz = d.get("float", 0)
    segs, y, parts_y = d["segments"], 0.0, []
    total = sum(s[0] for s in segs)
    y = -total / 2
    zb = fz + lh + max(s[2] for s in segs) * 0.3
    bones = {"body": ((0, total / 2, zb), (0, -total / 2, zb), None)}
    for i, (sl, sw, sh) in enumerate(segs):
        cy = y + sl / 2
        box("seg", "body", (sw, sl, sh), (0, cy, zb + sh * 0.2), "head" if i == 0 and "head" in MATS else "body",
            bevel=0.45)
        parts_y.append((cy, sw, sh))
        y += sl
    ay, aw, ah = parts_y[-1]
    al = segs[-1][0]
    for k in range(d.get("stripes", 0)):
        sy = ay - al / 2 + al * (k + 0.75) / (d["stripes"] + 0.5)
        box("stripe", "body", (aw * 1.04, al * 0.14, ah * 1.04), (0, sy, zb + ah * 0.2), "stripe", bevel=0.45)
    if d.get("scorpion"):
        _tube("sting", "body", [(0, ay + al * y, zb + al * z) for y, z in
              [(0.25, 0), (0.7, 0.25), (0.88, 0.86), (0.62, 1.35), (0.1, 1.54), (-0.22, 1.21)]],
              [aw * f for f in (0.22, 0.21, 0.18, 0.15, 0.18, 0.01)], "sting")
        for sx in (1, -1):
            for finger in (0.6, 1.2):
                _tube("claw", "body", [(sx * aw * x, parts_y[0][0] - al * y, zb) for x, y in
                      [(0.2, -0.18), (0.91, 0.24), (finger, 0.61), (0.9, 0.98)]],
                      [aw * f for f in (0.12, 0.19, 0.14, 0.01)], "leg")
    if d.get("stinger"):
        s = d["stinger"]
        cone("stinger", "body", aw * 0.12, 0.0, s, (0, ay + al / 2 + s / 2 - 0.005, zb + ah * 0.1), "stripe"
             if "stripe" in MATS else "leg", rot=(-90, 0, 0), verts=4)
    hy, hw, hh = parts_y[0]
    if d.get("mandibles"):
        m = d["mandibles"]
        for sx in (1, -1):
            cone("mandible", "body", hw * 0.1, hw * 0.03, m, (sx * hw * 0.2, hy - segs[0][0] / 2 - m * 0.4, zb),
                 "leg", rot=(90, 0, sx * -25), verts=4)
    if d.get("wings"):
        span, wl = d["wings"]
        wy, ww, wh = parts_y[d.get("leg_segment", 1)]
        for side, sx in (("l", 1), ("r", -1)):
            root = (sx * ww * 0.3, wy, zb + wh * 0.65)
            bones["wing_" + side] = (root, (root[0], root[1] - 0.05, root[2]), "body")
            bm = bmesh.new()
            vs = [bm.verts.new((root[0] + sx * span * (0.5 - 0.5 * math.cos(a)), root[1] + wl * 0.5 * math.sin(a)
                                + span * 0.15 * (1 - math.cos(a)), root[2] + 0.005)) for a in
                  [2 * math.pi * i / 10 for i in range(10)]]
            f = bm.faces.new(vs if sx < 0 else vs[::-1])
            ext = bmesh.ops.extrude_face_region(bm, geom=[f])
            bmesh.ops.translate(bm, vec=Vector((0, 0, -0.004)),
                                verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            _obj("wing", "wing_" + side, bm, "wing")
    for sx in (1, -1):
        face_eye("body", (sx * hw * 0.25, hy - segs[0][0] / 2, zb + hh * 0.35), hw * 0.2, hw * 0.2)
        if d.get("antenna"):
            a = d["antenna"]
            cone("antenna", "body", hw * 0.05, hw * 0.02, a, (sx * hw * 0.2, hy - segs[0][0] / 2 - a * 0.35, zb + hh * 0.5 + a * 0.35),
                 "leg", rot=(-45, sx * 20, 0), verts=4)
    # legs: pairs spread along the segment `leg_segment`, each one bone
    ly, lw_, _ = parts_y[d.get("leg_segment", 1)]
    seg_len = segs[d.get("leg_segment", 1)][0]
    n, reach = d["legs"], d["leg_reach"]
    for k in range(n):
        y = ly - seg_len / 2 + seg_len * (k + 0.5) / n
        for side, sx in (("l", 1), ("r", -1)):
            name = "leg_%d%s" % (k, side)
            hip = (sx * lw_ * 0.4, y, zb)
            foot = (sx * (lw_ / 2 + reach * (0.5 if fz else 1)), y + (k - (n - 1) / 2) * reach * 0.4, fz)
            bones[name] = (hip, (hip[0], hip[1], foot[2]), "body")
            v = Vector(foot) - Vector(hip)
            mid = (Vector(hip) + Vector(foot)) / 2
            knee = mid + Vector((0, 0, lh * 0.45))
            for a_, b_ in ((Vector(hip), knee), (knee, Vector(foot))):
                seg = b_ - a_
                c = (a_ + b_) / 2
                rot = seg.to_track_quat("Z", "Y").to_euler()
                cone("leg", name, d["leg_width"] / 2, d["leg_width"] / 2.5, seg.length, tuple(c), "leg",
                     rot=tuple(math.degrees(e) for e in rot), verts=4)
    return bones


def flyer(d):
    """Hovering body on two flapping wings: bats."""
    L, W, H = d["body"]
    fz, span, hs = d["float"], d["span"], d["head"]
    z = fz + H / 2
    bones = {"body": ((0, L / 2, z), (0, -L / 2, z), None),
             "head": ((0, -L / 2, z), (0, -L / 2 - hs, z), "body")}
    box("body", "body", (W, L, H), (0, 0, z), "fur")
    hy = -L / 2 - hs * 0.4
    if d.get("beak"):
        cone("beak", "head", hs * 0.26, 0.005, d["beak"], (0, hy - hs * 0.48 - d["beak"] / 2, z),
             "beak", rot=(90, 0, 0))
        for i in range(d.get("comb", 0)):
            cone("comb", "head", hs * 0.19, 0, hs * 0.48, (0, hy + (i - 1) * hs * 0.29, z + hs * 0.67),
                 "comb", rot=(-18, 0, 0))
        _along("tail", "body", (0, L * 0.35, z), (0, L, z + H * 0.5), W * 0.5, H * 0.32, "wing", taper=1.5)
    box("skull", "head", (hs, hs, hs * 0.9), (0, hy, z + H * 0.15), "fur")
    for side, sx in (("l", 1), ("r", -1)):
        face_eye("head", (sx * hs * 0.24, hy - hs / 2, z + H * 0.25), hs * 0.18, hs * 0.18)
        if (ex := d["ear"]):
            cone("ear", "head", hs * 0.22, 0.0, ex, (sx * hs * 0.3, hy, z + H * 0.15 + hs * 0.45 + ex / 2 - 0.01), "ear",
                 rot=(0, sx * 15, 0), verts=4)
        # wing: a thin fan from the shoulder, its bone pointing forward so "rot y" flaps it
        root = (sx * W / 2, -L * 0.15, z + H * 0.2)
        bones["wing_" + side] = (root, (root[0], root[1] - 0.1, root[2]), "body")
        _membrane("wing_" + side, root, sx, [(0, -L * 0.25), (span * 0.55, -L * 0.45), (span, -L * 0.1),
                  (span * 0.8, L * 0.35), (span * 0.45, L * 0.25), (span * 0.2, L * 0.5), (0, L * 0.35)], 0, "wing")
    return bones


def _along(name, bone, a, b, w, h, mat, taper=1.0):
    """A bevelled box from point a to point b, w wide and h high; taper scales
    the b end."""
    a, b = Vector(a), Vector(b)
    seg = b - a
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        k = taper if v.co.y > 0 else 1.0
        v.co = Vector((v.co.x * w * k, v.co.y * seg.length * 1.12, v.co.z * h * k))
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.3 * min(w, h) / 2, segments=1, affect="EDGES")
    rot = seg.to_track_quat("Y", "Z").to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((a + b) / 2) @ rot, verts=bm.verts)
    return _obj(name, bone, bm, mat)


def _catmull(pts, t):
    """The Catmull-Rom curve through pts at parameter t (t = i is pts[i])."""
    i = min(int(t), len(pts) - 2)
    u = t - i
    p0, p1, p2, p3 = (Vector(pts[max(0, min(len(pts) - 1, k))]) for k in (i - 1, i, i + 1, i + 2))
    return tuple(0.5 * (2 * p1 + (p2 - p0) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u * u
                        + (3 * p1 - p0 - 3 * p2 + p3) * u * u * u))


def serpent(d):
    """A body of chained segments in an S on the floor, the neck raised: snakes,
    and with `face` the human-headed naga hatchlings. `length` is the body
    along its curve, `width` its thickest; `wave` the S's sideways swing; `rise`
    how high the head is held; `head` [length, width, height]; `hood` a cobra's
    hood width; `stripe` colours every other segment."""
    n, L, Wd = d.get("segments", 10), d["length"], d["width"]
    wave, rise = d.get("wave", L * 0.12), d.get("rise", Wd)
    hl, hw, hh = d["head"]
    pts = []
    coil = d.get("coil", 0)
    if coil:   # turns of a spiral on the floor, tail outside, the neck rising from the middle:
        # a long body (nagas, pythons) that stays inside its tile
        body = 0.75                                # share of the length in the coil
        R0 = L * body / (coil * 2 * math.pi * 0.72)   # outer radius; mean radius ~0.72 R0
        end = (R0 * 0.45 * math.sin(coil * 2 * math.pi), R0 * 0.45 * math.cos(coil * 2 * math.pi))
        for i in range(n + 1):
            t = i / n
            if t <= body:
                s = t / body
                a = s * coil * 2 * math.pi
                r = R0 * (1 - 0.55 * s)
                x, y = r * math.sin(a), r * math.cos(a)
                w = Wd * min(1.0, 0.3 + 1.4 * t)
                z = w * 0.42 + Wd * 0.5 * s        # on the floor, each inner turn resting on the outer one
            else:
                s = (t - body) / (1 - body)        # the neck: up from the coil, the head forward
                x, y = end[0] * (1 - s), end[1] * (1 - s) - L * 0.06 * s
                z = Wd * 0.95 + (rise + Wd * 0.45 - Wd * 0.95) * s * s * (3 - 2 * s)
            pts.append((x, y, z))
    for i in range(0 if coil else n + 1):
        t = i / n                                  # 0 tail tip, 1 neck
        y = L * 0.45 - t * L * 0.9
        x = wave * math.sin(t * math.pi * 2.2) * (0.4 + 0.6 * t) * (1 - max(0.0, t - 0.75) * 4)
        lift = max(0.0, (t - 0.72) / 0.28)
        z = Wd * 0.45 + rise * lift * lift * (3 - 2 * lift)
        pts.append((x, y, z))
    bones = {}
    for i in range(n):
        name = "seg_%d" % i
        bones[name] = (pts[i], pts[i + 1], "seg_%d" % (i - 1) if i else None)
        t0, t1 = i / n, (i + 1) / n
        w0, w1 = (Wd * min(1.0, 0.3 + 1.4 * t) * (1 - max(0.0, t - 0.85) * 1.5) for t in (t0, t1))
        mat = "stripe" if "stripe" in MATS and i % 2 else "body"
        if coil:   # a coil bends hard: boxes fan into wedges (rubble), so round tubes on a smooth curve
            sub = [_catmull(pts, i + j / 4) for j in range(5)]
            ob = _tube("seg", name, sub, [(w0 + (w1 - w0) * j / 4) * 0.5 for j in range(5)], mat, verts=10)
            for p_ in ob.data.polygons:
                p_.use_smooth = True
            continue
        _along("seg", name, pts[i], pts[i + 1], w0, w0 * 0.85, mat, taper=w1 / w0)
        if "belly" in MATS and pts[i][2] < Wd:
            _along("belly", name, (pts[i][0], pts[i][1], pts[i][2] - w0 * 0.3), (pts[i + 1][0], pts[i + 1][1],
                   pts[i + 1][2] - w1 * 0.3), w0 * 0.8, w0 * 0.3, "belly", taper=w1 / w0)
    if d.get("fins"):
        for sx in (1, -1):
            _along("fin", "seg_0", pts[0], Vector(pts[0]) + Vector((0, Wd * 0.8, sx * Wd * 0.45)),
                   Wd * 0.1, Wd * 0.36, "fin", taper=0.1)
        mid = n // 2
        cone("fin", "seg_%d" % mid, Wd * 0.44, 0, Wd, Vector(pts[mid]) + Vector((0, 0, Wd * 0.58)),
             "fin", rot=(-28, 0, 0), verts=4)
    neck = Vector(pts[-1])
    bones["head"] = (tuple(neck), tuple(neck + Vector((0, -hl, 0))), "seg_%d" % (n - 1))
    hc = neck + Vector((0, -hl * 0.45, hh * 0.15))
    if d.get("face"):    # naga hatchling: a human head on the snake's neck
        box("skull", "head", (hw, hl, hh), tuple(hc), "skin", bevel=0.3)
        if d.get("hair"):
            box("hair", "head", (hw * 1.08, hl * 1.08, hh * d["hair"]), tuple(hc + Vector((0, hl * 0.06, hh * (0.5 -
                d["hair"] / 2)))), "hair", bevel=0.3)
        box("nose", "head", (hw * 0.16, hl * 0.12, hh * 0.2), tuple(hc + Vector((0, -hl / 2 - hl * 0.04, -hh * 0.08))),
            "skin", bevel=0.4)
        ey, ez = -hl / 2, hh * 0.1
    else:
        box("skull", "head", (hw, hl, hh), tuple(hc), "head" if "head" in MATS else "body", taper=(0.7, 0.75),
            bevel=0.35)
        ey, ez = -hl * 0.2, hh * 0.3
        if d.get("tongue"):
            t = d["tongue"]
            box("tongue", "head", (hw * 0.12, t, hh * 0.06), tuple(hc + Vector((0, -hl / 2 - t / 2, -hh * 0.2))),
                "tongue", bevel=0)
    for sx in (1, -1):
        off = Vector((sx * hw * (0.25 if d.get("face") else 0.42), ey, ez))
        face_eye("head", tuple(hc + off), hw * 0.16, hh * 0.2, (0, -1, 0) if d.get("face") else (sx, -0.35, 0))
    if d.get("wings"):
        span, chord, up = d["wings"]
        for sx in (1, -1):
            _membrane("seg_%d" % (n - 2), Vector(pts[-2]), sx, [(0, 0), (span, -chord * 0.4),
                      (span * 0.75, chord), (span * 0.42, chord * 0.72), (0, chord)], up, "wing")
    if d.get("hood"):   # cobra: a flat shield round the raised neck
        hb = Vector(pts[-2])
        _along("hood", "seg_%d" % (n - 1), hb, neck, d["hood"], Wd * 0.25, "hood" if "hood" in MATS else "body",
               taper=0.8)
    return bones


def _egg(name, bone, r, at, mat, segs=10, rings=7, rot=(0, 0, 0), front=1.0):
    """A faceted ellipsoid with radii r (x, y, z); front scales the -Y half's
    width and height, for a head that narrows to the face."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    for v in bm.verts:
        k = 1.0 + (front - 1.0) * max(0.0, -v.co.y)
        v.co = Vector((v.co.x * r[0] * k, v.co.y * r[1], v.co.z * r[2] * k))
    bmesh.ops.transform(bm, matrix=Matrix.Translation(Vector(at)) @ Euler(
        [math.radians(a) for a in rot]).to_matrix().to_4x4(), verts=bm.verts)
    return _obj(name, bone, bm, mat)


def _tube(name, bone, pts, radii, mat, verts=6, closed=False):
    """A faceted tube along pts, radius radii[i] at each point, capped: tails.
    closed joins the last point back to the first: a ring, a collar."""
    bm = bmesh.new()
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        p = Vector(p)
        if closed:
            fwd = (Vector(pts[(i + 1) % n]) - Vector(pts[i - 1])).normalized()
        else:
            fwd = (Vector(pts[min(i + 1, n - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        side = fwd.cross(Vector((0, 0, 1)))
        if side.length < 1e-4:
            side = Vector((1, 0, 0))
        side.normalize()
        up = side.cross(fwd).normalized()
        rings.append([bm.verts.new(p + (side * math.cos(a) + up * math.sin(a)) * radii[i])
                      for a in (2 * math.pi * k / verts for k in range(verts))])
    for a, b in zip(rings, rings[1:] + (rings[:1] if closed else [])):
        for k in range(verts):
            bm.faces.new((a[k], a[(k + 1) % verts], b[(k + 1) % verts], b[k]))
    if not closed:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _obj(name, bone, bm, mat)


# ---------- one continuous skin ----------
# "beast" builds the body as one implicit surface (Blender metaballs): balls,
# ellipsoids and tapered chains of balls whose fields add, so the chest flows
# into the neck, the shoulder into the leg, with no seams or lumps where parts
# meet. The same field, evaluated in Python, gives each vertex its bone
# weights (a soft blend at the joints) and each face its colour.

MB_STIFF, MB_THRESH = 2.0, 0.6


def _mb_reach(spacing):
    """Visible radius / element radius for an element alone (spacing 0) or in
    a long chain of elements `spacing` element radii apart."""
    def f(rho):
        ks = range(-40, 41) if spacing else (0,)
        return sum(MB_STIFF * max(0.0, 1 - rho * rho - (k * spacing) ** 2) ** 3 for k in ks)
    lo, hi = 0.0, 1.0
    for _ in range(40):
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if f(mid) > MB_THRESH else (lo, mid)
    return lo


class Skin:
    """Elements of one implicit surface. A ball's `r` is its visible radius."""
    CHAIN_STEP = 0.45  # chain spacing, in element radii

    def __init__(self):
        self.els = []  # dict(co, R, scale, rot (Matrix 3x3), mat, bones {name: w}, neg)
        self.solo = _mb_reach(0)
        self.chain_k = _mb_reach(self.CHAIN_STEP)

    def ball(self, at, r, mat, bones, scale=(1, 1, 1), rot=(0, 0, 0), neg=False, alone=True, paint=1.0):
        """paint weighs the element's colour against its neighbours' (thin parts need more)."""
        R = r / (self.solo if alone else self.chain_k)
        self.els.append(dict(co=Vector(at), R=R, scale=Vector(scale), mat=mat, neg=neg, paint=paint,
                             rot=Euler([math.radians(a) for a in rot]).to_matrix(),
                             bones=bones if isinstance(bones, dict) else {bones: 1.0}))

    def chain(self, pts, radii, mat, bones, scale=(1, 1, 1), rot=(0, 0, 0), bones_end=None, paint=1.0,
              paint_end=None):
        """Balls along a polyline, radius tapering through `radii` (one per point).
        bones_end blends the weights from `bones` at the start to it at the end;
        paint_end likewise ramps the paint weight (a strong base bleeds onto neighbours)."""
        pts = [Vector(p) for p in pts]
        segs = list(zip(pts, pts[1:], radii, radii[1:]))
        total = sum((b - a).length for a, b, _, _ in segs)
        run = 0.0
        for i, (a, b, ra, rb) in enumerate(segs):
            seg = (b - a).length
            t = 0.0
            while t < seg or (i == len(segs) - 1 and t <= seg + 1e-9):
                f = t / seg if seg else 0.0
                r = ra + (rb - ra) * f
                w = bones
                if bones_end:
                    g = (run + t) / total if total else 0.0
                    w = {k: v * (1 - g) for k, v in _w(bones).items()}
                    for k, v in _w(bones_end).items():
                        w[k] = w.get(k, 0.0) + v * g
                pw = paint
                if paint_end is not None:
                    g = (run + t) / total if total else 0.0
                    pw = paint + (paint_end - paint) * g
                self.ball(a.lerp(b, f), r, mat, w, scale, rot, alone=False, paint=pw)
                t += max(r / self.chain_k * self.CHAIN_STEP * min(scale), 1e-4)
            run += seg

    def field(self, co):
        """Per element contribution at points co (N x 3 numpy array): E x N."""
        import numpy as np
        out = np.zeros((len(self.els), len(co)), np.float32)
        for i, e in enumerate(self.els):
            m = np.array(e["rot"].transposed(), np.float32)
            d = (co - np.array(e["co"], np.float32)) @ m.T
            d /= np.array(e["scale"], np.float32)
            q = 1 - (d * d).sum(1) / (e["R"] ** 2)
            out[i] = np.where(q > 0, MB_STIFF * q ** 3, 0.0) * (-1 if e["neg"] else 1)
        return out

    def reach(self, at, direction, far=1.0):
        """Distance from `at` along `direction` to the surface."""
        import numpy as np
        d = Vector(direction).normalized()
        ts = np.linspace(0, far, 2000, dtype=np.float32)
        pts = np.array(at, np.float32) + ts[:, None] * np.array(d, np.float32)
        inside = self.field(pts).sum(0) > MB_THRESH
        out = np.nonzero(~inside)[0]
        return float(ts[out[0]]) if len(out) else far

    def build(self, name, res, tris):
        mb = bpy.data.metaballs.new(name)
        mb.resolution = mb.render_resolution = res
        mb.threshold = MB_THRESH
        mb.update_method = "UPDATE_ALWAYS"
        for e in self.els:
            el = mb.elements.new(type="ELLIPSOID")
            el.co, el.radius, el.stiffness = e["co"], e["R"], MB_STIFF
            el.size_x, el.size_y, el.size_z = e["scale"]
            el.rotation = e["rot"].to_quaternion()
            el.use_negative = e["neg"]
        ob = bpy.data.objects.new(name, mb)
        scene.collection.objects.link(ob)
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.convert(target="MESH")
        ob = bpy.context.active_object
        n = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        if n > tris:
            m = ob.modifiers.new("dec", "DECIMATE")
            m.ratio = tris / n
            with bpy.context.temp_override(object=ob, active_object=ob):
                bpy.ops.object.modifier_apply(modifier="dec")
        self._skin(ob)
        parts.append(ob)
        return ob

    def _mat_scores(self, co):
        """Material scores at points co: (material names, M x N), each element's field times its paint."""
        import numpy as np
        fc = np.maximum(self.field(co), 0.0)
        mats = sorted({e["mat"] for e in self.els})
        M = np.zeros((len(mats), len(co)), np.float32)
        for i, e in enumerate(self.els):
            if not e["neg"]:
                M[mats.index(e["mat"])] += fc[i] * e["paint"]
        return mats, M

    def _cut_materials(self, ob):
        """Cut the faces along the material borders, so a colour edge (neckline, cuff, belt) is a
        smooth line and not the staircase of whole faces. An edge whose ends belong to different
        materials gets a vertex where their scores cross; a face with two such vertices is split
        between them."""
        import numpy as np
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bm.verts.ensure_lookup_table()
        _, M = self._mat_scores(np.array([v.co for v in bm.verts], np.float32))
        top = M.argmax(0)
        cut = {}   # face -> new verts on its edges
        for e in list(bm.edges):
            i, j = e.verts[0].index, e.verts[1].index
            a, b = top[i], top[j]
            if a == b:
                continue
            g0, g1 = M[a, i] - M[b, i], M[a, j] - M[b, j]   # g0 > 0 > g1 when both ends are sure
            if g0 - g1 < 1e-9:
                continue
            t = g0 / (g0 - g1)
            if not 0.08 < t < 0.92:   # the border is at a vertex already
                continue
            faces = list(e.link_faces)
            v0 = e.verts[0]
            _, nv = bmesh.utils.edge_split(e, v0, t)
            for f in faces:
                cut.setdefault(f, []).append(nv)
        for f, vs in cut.items():
            if len(vs) == 2 and f.is_valid:
                try:
                    bmesh.utils.face_split(f, vs[0], vs[1])
                except ValueError:
                    pass
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bm.to_mesh(ob.data)
        bm.free()

    def _skin(self, ob):
        import numpy as np
        self._cut_materials(ob)
        me = ob.data
        me.materials.clear()
        for m in MATS.values():
            me.materials.append(m)
        co = np.array([v.co for v in me.vertices], np.float32)
        f = np.maximum(self.field(co), 0.0)
        names = sorted({b for e in self.els for b in e["bones"]})
        W = np.zeros((len(names), len(co)), np.float32)
        for i, e in enumerate(self.els):
            if not e["neg"]:
                for b, w in e["bones"].items():
                    W[names.index(b)] += f[i] * w
        W /= np.maximum(W.sum(0), 1e-9)
        if len(names) > 4:   # glTF/Godot skin with 4 influences: keep the strongest, renormalise
            W[np.argsort(-W, axis=0)[4:], np.arange(W.shape[1])] = 0
            W /= np.maximum(W.sum(0), 1e-9)
        for j, b in enumerate(names):
            vg = ob.vertex_groups.new(name=b)
            for vi in np.nonzero(W[j] > 0.02)[0]:
                vg.add([int(vi)], float(W[j, vi]), "REPLACE")
        # a face takes the material its corners score highest on together: a face cut at the
        # border has two corners on the border (a tie) and the rest decide
        mats, Mv = self._mat_scores(co)
        Mv /= np.maximum(Mv.sum(0), 1e-9)
        pick = np.array([Mv[:, list(p.vertices)].sum(1).argmax() for p in me.polygons], np.int64)
        for p, k in zip(me.polygons, pick):
            p.material_index = MAT_INDEX.get(mats[k], 0)
            p.use_smooth = True


def _w(b):
    return b if isinstance(b, dict) else {b: 1.0}


def _sphere(name, bone, r, at, mat, segs=16, rings=10, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1.0)
    m = Euler([math.radians(a) for a in rot]).to_matrix()
    for v in bm.verts:
        v.co = m @ Vector((v.co.x * r[0], v.co.y * r[1], v.co.z * r[2])) + Vector(at)
    ob = _obj(name, bone, bm, mat)
    for p in ob.data.polygons:
        p.use_smooth = True
    return ob


# ---------- eyes ----------
# One eye model for every creature: a glossy lens whose iris, pupil and
# catchlight are painted into a small texture, not stuck-on polygons. The
# lens's UVs are a planar projection along the eye's look direction, centred
# where that ray meets the lens, so the pupil sits where the eye looks however
# the skin around it cuts the lens. Per creature only the lens shape and the
# JSON's "eye_style" change: {"iris": radius in eye radii (big = no white
# showing), "pupil": "slit" | "round" | "bar", "pupil_size": pupil width / iris
# radius, "white": sclera rgb}. The iris colour is colors.eye (its 4th value the
# gloss), the pupil colors.pupil. Both eyes share the texture; the catchlight is
# not mirrored, so the light comes from the same side in both.

EYE_SPAN = 1.4      # the texture's half-width, in eye radii
EYE_TEX = {}


def _eye_image():
    import numpy as np
    if "img" in EYE_TEX:
        return EYE_TEX["img"]
    st = D.get("eye_style", {})
    n = 256
    y, x = np.mgrid[0:n, 0:n]          # row 0 is the image's bottom (v = 0)
    qx = ((x + 0.5) / n * 2 - 1) * EYE_SPAN
    qy = ((y + 0.5) / n * 2 - 1) * EYE_SPAN
    r, th = np.hypot(qx, qy), np.arctan2(qy, qx)
    px = 2 * EYE_SPAN / n
    R = st.get("iris", 0.8)
    iris = np.array(D["colors"]["eye"][:3], np.float32)
    pupil = np.array(D["colors"].get("pupil", [0.01, 0.01, 0.01])[:3], np.float32)
    white = np.array(st.get("white", [0.86, 0.83, 0.76]), np.float32)

    def inside(e, scale):   # antialiased 1 inside / 0 outside of the shape e <= 1
        return np.clip((1 - e) * scale / px + 0.5, 0, 1)[..., None]

    rng = np.random.default_rng(7)
    streak = sum(a * np.sin(k * th + rng.uniform(0, math.tau)) for k, a in ((7, .025), (19, .035), (37, .03), (61, .025), (97, .02)))
    rr = r / R
    shade = (1.25 - 0.45 * rr) * (1 + streak)
    limbal = 1 - 0.55 * np.clip((rr - 0.78) / 0.22, 0, 1) ** 2
    col = iris * (shade * limbal)[..., None]
    sc = white * (1 - 0.3 * np.clip((r - R) / (EYE_SPAN - R + 1e-6), 0, 1))[..., None]
    col = sc + (col - sc) * inside(rr, R)
    w = st.get("pupil_size", 0.4)
    kind = st.get("pupil", "round")
    if kind == "slit":
        ax, ay = w * R, 0.88 * R
    elif kind == "bar":
        ax, ay = 0.8 * R, w * R
    else:
        ax = ay = w * R
    if kind == "slit":   # pointed at both ends, like a cat's
        e = np.abs(qx) / (ax * np.clip(1 - (qy / ay) ** 2, 1e-3, 1))
    else:
        e = np.sqrt((qx / ax) ** 2 + (qy / ay) ** 2)
    if kind != "none":
        col = col + (pupil - col) * inside(e, min(ax, ay))
    # one soft catchlight, upper left as the viewer sees it, the same in both eyes
    cx, cy, cr = -0.3 * min(R, 0.8), 0.28 * min(R, 0.8), 0.09 * min(R, 0.8)
    g = np.exp(-((qx - cx) ** 2 + (qy - cy) ** 2) / (2 * cr ** 2))[..., None]
    col = col + (1 - col) * g * 0.95
    rgba = np.concatenate([np.clip(col, 0, 1), np.ones((n, n, 1), np.float32)], -1)
    img = bpy.data.images.new(MON_ID + "_eye", n, n)
    img.pixels.foreach_set(rgba.astype(np.float32).ravel())
    os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
    img.filepath_raw, img.file_format = os.path.join(HERE, "out", MON_ID + "_eye.png"), "PNG"
    img.save()   # a copy to review
    img.pack()
    nt = MATS["eye"].node_tree
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.label = "eye_tex"
    tn.image, tn.extension = img, "EXTEND"
    nt.links.new(tn.outputs["Color"], nt.nodes["Principled BSDF"].inputs["Base Color"])
    EYE_TEX["img"] = img
    return img


def eye_part(bone, lens, at, look, er, rot=(0, 0, 0), shift=0.0, segs=16, rings=10):
    """An eye: a lens ellipsoid (radii `lens`, rotated by `rot`) at `at`, painted
    to look along `look`; er is the eye radius the texture is measured in. The
    skin may hide the lens unevenly: `shift` (eye radii, + = the viewer's right)
    moves the painted iris to the middle of what shows."""
    _eye_image()
    g = Vector(look).normalized()
    m = Euler([math.radians(a) for a in rot]).to_matrix()
    dl = m.transposed() @ g
    t = 1 / math.sqrt(sum((dl[k] / lens[k]) ** 2 for k in range(3)))
    hit = Vector(at) + g * t
    u = Vector((0, 0, 1)).cross(g).normalized()   # the viewer's right, the same for both eyes
    v = g.cross(u).normalized()
    hit += u * (shift * er)
    ob = _sphere("eye", bone, lens, at, "eye", segs=segs, rings=rings, rot=rot)
    me = ob.data
    uv = me.uv_layers.new(name="UVMap")
    span = 2 * EYE_SPAN * er
    for lp in me.loops:
        p = me.vertices[lp.vertex_index].co
        o = p - hit
        x, y = o.dot(u) / span, o.dot(v) / span
        if (p - Vector(at)).dot(g) < 0:     # the back half: out to the white rim, no seam
            k = 0.5 / max(math.hypot(x, y), 1e-6)
            x, y = x * k, y * k
        uv.data[lp.index].uv = (min(max(0.5 + x, 0), 1), min(max(0.5 + y, 0), 1))
    return ob


# The box plans (humanoid, quadruped, blob, bug, flyer, serpent) set their eyes into flat
# faces. Without an "eye_style" in the JSON a dark eye is a glossy bead (all iris) and a
# bright one a coloured eye with a pupil: a slit for dragons and snakes, none for bugs.
BOX_EYE_PUPIL = {"quadruped": "slit", "serpent": "slit", "bug": "none"}


def box_eye_style():
    if D["plan"] not in ("humanoid", "quadruped", "blob", "bug", "flyer", "serpent") or "eye" not in D["colors"]:
        return
    c = D["colors"]["eye"]
    if len(c) == 3:   # glossy unless the JSON says otherwise
        MATS["eye"].node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.2
    if "eye_style" in D:
        return
    if sum(c[:3]) / 3 < 0.1:
        D["eye_style"] = {"iris": 2.0}
    else:
        kind = BOX_EYE_PUPIL.get(D["plan"], "round")
        D["eye_style"] = {"iris": 1.0, "pupil": kind, "pupil_size": 0.3 if kind == "slit" else 0.4}


def face_eye(bone, at, w, h, look=(0, -1, 0)):
    """An eye set into a flat face where a w x h box eye used to sit: a lens sunk
    half its depth, the front cap bulging a quarter of its radius out of the face."""
    r = w * 0.6   # the cap shows 0.87 r: about the box's area
    g = Vector(look).normalized()
    yaw = math.degrees(math.atan2(g.x, -g.y))   # the lens's flat side turned to face `look`
    eye_part(bone, (r, r * 0.5, h / 2), Vector(at) - g * (r * 0.25), look, r, rot=(0, 0, yaw))


def _paw(sk, x, y, lw, bone):
    """A paw: a flattened pad with four toes fanned round its front."""
    sk.ball((x, y + lw * 0.06, lw * 0.18), 1.0, "paw", bone, scale=(lw * 0.3, lw * 0.36, lw * 0.19))
    for k, a in enumerate((-1.5, -0.5, 0.5, 1.5)):
        ang = math.radians(a * 22)
        sk.ball((x + math.sin(ang) * lw * 0.24, y - math.cos(ang) * lw * 0.26 + abs(a) * lw * 0.03, lw * 0.11),
                lw * 0.12, "paw", bone, paint=2.0)


def beast(d):
    """A lifelike four-legged animal as one continuous skin: ribcage, a tucked
    waist and croup; a neck flowing into the skull; legs with shoulder blade,
    elbow, wrist and pastern in front, thigh, stifle and hock behind; paws; a
    tapering tail. `kind` "cat" gets a round skull, a short face, slit pupils
    and upright ears; "dog" a stop and muzzle and, with ear_shape "flop",
    hanging ears. Eyes, nose and collar are separate glossy parts. Same bones
    as "quadruped", so its loops and fight clips fit."""
    L, W, H = d["body"]
    leg, lw = d["leg"], d["leg_width"]
    hs, mz = d["head"], d.get("muzzle", 0.0)
    cat = d.get("kind") == "cat"
    z = leg + H / 2
    sk = Skin()

    # torso: ribcage, withers, forechest, loin (the waist tucks up), croup.
    # A cat is slight: narrow ribs, a keel of a forechest, a slim croup.
    nw = 0.74 if cat else 1.0
    sk.ball((0, -L * 0.17, z - H * 0.04), 1.0, "fur", "body", scale=(W * 0.5 * nw, L * 0.27, H * 0.5))
    sk.ball((0, -L * 0.3, z + H * 0.2), H * 0.3, "fur", "body")
    if cat:
        sk.ball((0, -L * 0.38, z - H * 0.1), 1.0, "belly", "body", scale=(H * 0.14, H * 0.24, H * 0.28))
    else:
        sk.ball((0, -L * 0.41, z - H * 0.06), H * 0.3, "belly", "body")
    sk.ball((0, L * 0.14, z + H * 0.1), 1.0, "fur", "body", scale=(W * 0.36 * nw, L * 0.22, H * 0.34))
    sk.ball((0, L * 0.34, z + H * 0.08), 1.0, "fur", "body", scale=(W * 0.43 * nw, L * 0.18, H * 0.39))
    sk.ball((0, -L * 0.12, z - H * 0.3), 1.0, "belly", "body", scale=(W * 0.32, L * 0.2, H * 0.2))

    # neck into head
    lift = d.get("head_lift", 0.0)
    sw, sl, sh = d.get("head_shape", [1.0, 1.0, 1.0])
    sx_, sy_, sz_ = hs * 0.34 * sw, hs * 0.36 * sl, hs * 0.3 * sh
    hy, hz = -L / 2 - hs * 0.2, z + H * 0.85 + lift
    neck = [(0, -L * 0.3, z + H * 0.05), (0, -L * 0.43, z + H * 0.45), (0, hy + sy_ * 0.55, hz - sz_ * 0.25)]
    sk.chain(neck, [H * 0.34, H * 0.26, sz_ * 0.62], "fur", "body", bones_end="head")
    sk.ball((0, hy, hz), 1.0, "fur", "head", scale=(sx_, sy_, sz_))
    face = hy - sy_
    if cat:
        for s in (1, -1):
            sk.ball((s * sx_ * 0.5, hy - sy_ * 0.3, hz - sz_ * 0.45), sx_ * 0.34, "fur", "head")
            sk.ball((s * sx_ * 0.15, face + sy_ * 0.2, hz - sz_ * 0.44), sx_ * 0.17, "muzzle", "head")
        sk.ball((0, face + sy_ * 0.3, hz - sz_ * 0.66), sx_ * 0.15, "muzzle", "head")
        nose = (0, face - sy_ * 0.02, hz - sz_ * 0.18)
        nose_r = (hs * 0.045, hs * 0.03, hs * 0.03)
    else:
        top = (0, face + sy_ * 0.35, hz - sz_ * 0.1)
        tip = (0, face - mz, hz - sz_ * 0.32)
        # muzzle_taper < 1 narrows the snout towards the nose (wild canines), so a long
        # muzzle reads as a wedge instead of a sausage
        mt = d.get("muzzle_taper", 1.0)
        sk.chain([top, tip], [hs * 0.2, hs * 0.15 * mt], "muzzle", "head")
        sk.chain([(0, hy - sy_ * 0.2, hz - sz_ * 0.55), (0, face - mz * 0.8, hz - sz_ * 0.62)],
                 [hs * 0.13, hs * 0.07 * mt], "muzzle", "head")
        for s in (1, -1):
            sk.ball((s * sx_ * 0.5, hy - sy_ * 0.5, hz - sz_ * 0.3), sx_ * 0.38, "muzzle", "head")
        nose = (tip[0], tip[1] - hs * 0.07, tip[2] + hs * 0.03)
        nose_r = tuple(v * (0.5 + 0.5 * mt) for v in (hs * 0.065, hs * 0.05, hs * 0.05))
    _sphere("nose", "head", nose_r, nose, "nose")

    # eyes in sockets
    er = hs * d.get("eye", 1.0) * (0.072 if cat else 0.06)
    for s in (1, -1):
        n_ = Vector((s * 0.5, -(0.8 if cat else 0.84), 0.22 if cat else 0.2)).normalized()
        e = Vector((0, hy, hz)) + Vector((n_.x * sx_, n_.y * sy_, n_.z * sz_)) - n_ * er * (0.5 if cat else 0.35)
        if cat:
            # almond: an eyeball set behind the skin, only its front cap showing, so the lids
            # (the skin around it) cut the outline; outer corner raised, a soft brow above
            yaw = math.degrees(math.atan2(n_.x, -n_.y))
            rot = (0, -s * 12, yaw)
            f = Vector((math.sin(math.radians(yaw)), -math.cos(math.radians(yaw)), 0))
            c = Vector((0, hy, hz))
            surf = c + n_ * sk.reach(c, n_, hs)
            e = surf - f * er * 0.3  # a flat lens: only a thin cap shows
            sk.ball(surf + Vector((s * er * 0.1, er * 0.25, er * 0.85)), er * 0.45, "fur", "head")  # brow
            # the skin hides more of the lens on the outer side: the eye looks straight ahead,
            # a little inward, so the painted pupil sits in the middle of what shows
            eye_part("head", (er * 1.15, er * 0.42, er * 0.85), e, (-s * 0.12, -1, 0), er, rot=rot, shift=-s * 0.25, segs=24, rings=14)
            continue
        sk.ball(e + Vector((0, -er * 0.3, 0)), er * 1.05, "fur", "head", neg=True)
        sk.ball(e + Vector((s * er * 0.1, er * 0.5, er * 0.9)), er * 0.75, "fur", "head")  # brow
        eye_part("head", (er, er, er), e, (s * 0.12, -1, 0), er, segs=24, rings=14)

    # ears
    ex = d["ear"]
    for s in (1, -1):
        if d.get("ear_shape") == "flop":
            base = Vector((s * sx_ * 0.72, hy + sy_ * 0.2, hz + sz_ * 0.72))
            fold = base + Vector((s * ex * 0.2, -ex * 0.04, -ex * 0.08))
            tip = fold + Vector((s * ex * 0.06, -ex * 0.08, -ex * 0.7))
            sk.chain([base, fold, tip], [ex * 0.22, ex * 0.3, ex * 0.17], "ear", "head", scale=(0.2, 1, 1),
                     rot=(0, s * -12, 0), paint=6.0)
        else:
            base = Vector((s * sx_ * 0.55, hy + sy_ * 0.05, hz + sz_ * 0.6))
            tip = base + Vector((s * ex * 0.3, ex * 0.05, ex * 0.95))
            sk.chain([base, tip], [ex * 0.42, ex * 0.05], "ear_out" if "ear_out" in MATS else "ear", "head",
                     scale=(1, 0.28, 1), paint=1.0, paint_end=8.0)

    # legs
    bones = {
        "body": ((0, L / 2, z), (0, -L / 2, z), None),
        "head": ((0, -L * 0.42, z + H * 0.35), (0, hy, hz + sz_), "body"),
    }
    for s, side in ((1, "l"), (-1, "r")):
        x = s * W * (0.25 if cat else 0.32)
        n = "leg_f" + side
        sh_ = (x, -L * 0.4, z - H * 0.12)
        elbow = (x, -L * 0.3, z - H * 0.58)
        wrist = (x, -L * 0.31, lw * 0.55)
        paw = (x, -L * 0.34, lw * 0.22)
        bones[n] = (sh_, (x, -L * 0.33, 0), "body")
        sk.ball((x * 0.8, -L * 0.33, z + H * 0.08), 1.0, "fur", {"body": 0.6, n: 0.4},
                scale=(W * (0.1 if cat else 0.16), L * 0.1, H * 0.4), rot=(-25, 0, 0))
        sk.chain([sh_, elbow], [lw * 0.55, lw * 0.36], "fur", {"body": 0.3, n: 0.7}, bones_end=n)
        sk.chain([elbow, wrist, paw], [lw * 0.34, lw * 0.22, lw * 0.22], "fur", n)
        _paw(sk, x, -L * 0.35, lw, n)

        n = "leg_b" + side
        x = s * W * (0.28 if cat else 0.34)
        hip = (x, L * 0.34, z)
        stifle = (x * 1.05, L * 0.25, leg * 0.72)
        hock = (x, L * 0.45, leg * 0.3)
        paw = (x, L * 0.42, lw * 0.22)
        bones[n] = (hip, (x, L * 0.42, 0), "body")
        sk.ball((x * 0.85, L * 0.32, z - H * 0.12), 1.0, "fur", {"body": 0.4, n: 0.6},
                scale=(W * (0.14 if cat else 0.2), L * 0.14, H * 0.46), rot=(-25, 0, 0))
        sk.chain([hip, stifle], [lw * 0.6, lw * 0.42], "fur", {"body": 0.3, n: 0.7}, bones_end=n)
        sk.chain([stifle, hock, paw], [lw * 0.4, lw * 0.22, lw * 0.21], "fur", n)
        _paw(sk, x, L * 0.41, lw, n)

    # tail
    t, ta = d["tail"], math.radians(d.get("tail_angle", 40))
    curl = math.radians(d.get("tail_curl", 40))
    root = Vector((0, L * 0.46, z + H * 0.22))
    tw = lw * d.get("tail_width", 1.0)
    pts, radii = [root], []
    for i in range(1, 9):
        f = i / 8
        a = ta + curl * f * f
        pts.append(pts[-1] + Vector((0, math.cos(a), math.sin(a))) * (t / 8))
    radii = [tw * (0.32 - 0.22 * (i / 8)) for i in range(9)]
    tip_from = int(9 * (1 - d.get("tail_tip", 0))) if "tail_tip" in d else 9
    tm = "tail" if "tail" in MATS else "fur"
    sk.chain(pts[:tip_from + 1], radii[:tip_from + 1], "fur", {"body": 0.5, "tail": 0.5}, bones_end="tail")
    if tip_from < 9:
        sk.chain(pts[tip_from:], radii[tip_from:], tm, "tail")
    bones["tail"] = (tuple(root), tuple(pts[-1]), "body")

    # collar round the neck's middle
    if "collar" in d:
        a, b = Vector(neck[2]), Vector(neck[0])
        c = Vector(neck[1]).lerp(a, 0.25)
        ax_ = (a - b).normalized()
        u = Vector((1, 0, 0))
        v = ax_.cross(u).normalized()
        ring = []
        for k in range(20):
            dk = u * math.cos(k * math.tau / 20) + v * math.sin(k * math.tau / 20)
            ring.append(c + dk * (sk.reach(c, dk, H) + lw * 0.04))
        col = _tube("collar", "head", ring, [lw * 0.12] * 20, "collar", verts=8, closed=True)
        for p in col.data.polygons:
            p.use_smooth = True
        low = min(ring, key=lambda p: p.z)
        _sphere("tag", "head", (lw * 0.16, lw * 0.05, lw * 0.16), low + Vector((0, -lw * 0.08, -lw * 0.18)), "tag",
                segs=10, rings=6)

    sk.build("skin", d.get("res", 0.003), d.get("tris", 18000))
    return bones


def _outer(sk, c, direction, far):
    """Distance from c along direction to the outermost surface, marching in
    from `far` (so a start point between the legs still finds the thighs); 0 if
    the ray misses."""
    import numpy as np
    d = Vector(direction).normalized()
    ts = np.linspace(far, 0, 1200, dtype=np.float32)
    pts = np.array(c, np.float32) + ts[:, None] * np.array(d, np.float32)
    inside = sk.field(pts).sum(0) > MB_THRESH
    hit = np.nonzero(inside)[0]
    return float(ts[hit[0]]) if len(hit) else 0.0


def _shell(name, rows, mat, weigh, thick, closed=False):
    """A cloth surface through rows of points (each row a list of Vectors, the
    same length), thickened to a thin slab; weigh(co) -> {bone: w} skins each
    vertex from its position (the body's bones, so it follows the skin)."""
    bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in row] for row in rows]
    n = len(rows[0])
    for a, b in zip(vs, vs[1:]):
        for k in range(n if closed else n - 1):
            k2 = (k + 1) % n
            bm.faces.new((a[k], a[k2], b[k2], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=thick)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _obj(name, "body", bm, mat)
    _weigh(ob, weigh)
    return ob


def _weigh(ob, weigh):
    """Replace a part's single rigid group with per-vertex weights."""
    me = ob.data
    ob.vertex_groups.clear()
    groups = {}
    for v in me.vertices:
        ws = {k: w for k, w in weigh(v.co).items() if w > 0.01}
        tot = sum(ws.values()) or 1.0
        for k, w in ws.items():
            if k not in groups:
                groups[k] = ob.vertex_groups.new(name=k)
            groups[k].add([v.index], w / tot, "REPLACE")
    for p in me.polygons:
        p.use_smooth = True


def _smooth01(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def human(d):
    """A lifelike human (the hero) as one continuous skin, built from Loomis's
    head-unit landmarks: `height` metres crown to heel, `heads` tall. Below the
    chin the body is the 8-head figure squeezed into heads - 1, so `b` is the
    body's unit and `h` the head's. Tight clothes (mail, trousers, boots,
    bracers) are materials of the skin; the skirt and cloak are thin shells
    skinned from the body's bones; helm, wings and braids are separate parts.
    Bones: the humanoid plan's (body, chest, head, arm_*, leg_*) so its clips
    fit, plus forearm_* and shin_* for elbows and knees."""
    H, heads = d["height"], d.get("heads", 7.5)
    h = H / heads
    b = h * (heads - 1) / 7
    hd = h * d.get("head_scale", 1.0)     # the head drawn a little big reads better from above
    sk = Skin()

    def P(x, y, z):
        return Vector((x * b, y * b, z * b))

    chin = 7 * b + (h - hd)
    # build: Loomis's female (default) or male mannikin. Male: shoulders and ribcage
    # broader, waist straighter (less taper), pelvis and hip joints narrower.
    male = d.get("build") == "male"
    shw = 1.1 if male else 1.0                   # shoulder width
    hipx = (0.38 if male else 0.42) * b          # hip joint x
    # ---- torso: ribcage, waist, pelvis; glutes, bust or pectorals, shoulder blades
    sk.ball(P(0, 0.02, 6.0), 1.0, "shirt", "chest", scale=((0.78 if male else 0.68) * b, (0.53 if male else 0.5) * b,
                                                           0.8 * b), rot=(-6, 0, 0))
    sk.ball(P(0, 0.0, 5.15), 1.0, "shirt", {"chest": 0.5, "body": 0.5},
            scale=((0.62 if male else 0.5) * b, (0.44 if male else 0.4) * b, (0.46 if male else 0.4) * b))
    sk.ball(P(0, 0.04, 4.55), 1.0, "pants", "body", scale=((0.66 if male else 0.78) * b, (0.48 if male else 0.52) * b,
                                                           0.46 * b))
    for s in (1, -1):
        sk.ball(P(s * (0.31 if male else 0.36), 0.3, 4.25), (0.31 if male else 0.36) * b, "pants", "body")
        if male and s == 1:    # pectorals as one plate across the chest: two balls read as a bust
            sk.ball(P(0, -0.26, 6.15), 1.0, "shirt", "chest", scale=(0.62 * b, 0.12 * b, 0.22 * b))
        elif not male and d.get("bust", 1.0):
            sk.ball(P(s * 0.34, -0.3, 5.92), 0.25 * b * d.get("bust", 1.0), "shirt", "chest")
        sk.ball(P(s * 0.38 * shw, 0.3, 6.25), 1.0, "shirt", "chest", scale=(0.3 * b, 0.16 * b, 0.36 * b))
    # neck into head; trapezius slopes, not a shelf
    neck_top = Vector((0, 0.06 * hd, chin + 0.22 * hd))
    sk.chain([P(0, 0.06, 6.55), neck_top], [(0.31 if male else 0.28) * b, (0.26 if male else 0.24) * b], "skin",
             "chest", bones_end="head", paint=3.0)
    for s in (1, -1):
        sk.chain([P(0, 0.14, 6.85), P(s * 0.74 * shw, 0.06, 6.6)], [0.24 * b, 0.13 * b], "shirt", "chest")
    torso_n = len(sk.els)    # the cloak and skirt drape over these elements only

    # ---- head (in head units hd from the chin)
    def Q(x, y, z):
        return Vector((x * hd, y * hd, chin + z * hd))

    sk.ball(Q(0, 0.06, 0.6), 1.0, "skin", "head", scale=(0.36 * hd, 0.44 * hd, 0.42 * hd))
    sk.ball(Q(0, -0.13, 0.32), 1.0, "skin", "head", scale=(0.27 * hd, 0.26 * hd, 0.26 * hd))   # lower face
    for s in (1, -1):
        sk.chain([Q(s * 0.25, 0.08, 0.36), Q(s * 0.1, -0.24, 0.12)], [0.09 * hd, 0.07 * hd], "skin", "head")  # jaw
        sk.ball(Q(s * 0.2, -0.27, 0.42), 0.085 * hd, "skin", "head")                                         # cheekbone
    sk.ball(Q(0, -0.29, 0.08), 0.085 * hd, "skin", "head")                                                    # chin
    sk.ball(Q(0, -0.31, 0.62), 1.0, "skin", "head", scale=(0.26 * hd, 0.07 * hd, 0.05 * hd))                 # brow
    sk.chain([Q(0, -0.35, 0.53), Q(0, -0.43, 0.34)], [0.032 * hd, 0.042 * hd], "skin", "head")               # nose
    sk.ball(Q(0, -0.415, 0.31), 0.045 * hd, "skin", "head")
    sk.ball(Q(0, -0.36, 0.2), 1.0, "lip", "head", scale=(0.09 * hd, 0.025 * hd, 0.022 * hd), paint=8.0)        # mouth, painted
    sk.ball(Q(0, 0.2, 0.5), 1.0, "hair", "head", scale=(0.4 * hd, 0.34 * hd, 0.42 * hd), paint=3.0)            # hair mass
    if "helmet" not in MATS:  # no helm to hide the crown: hair over it down to the hairline
        sk.ball(Q(0, 0.16, 0.72), 1.0, "hair", "head", scale=(0.38 * hd, 0.42 * hd, 0.32 * hd), paint=3.0)
    if d.get("hair_long"):   # loose hair down the back of the neck to this height (b units)
        sk.chain([Q(0, 0.24, 0.45), Q(0, 0.3, 0.05), P(0, 0.42, d["hair_long"])], [0.32 * hd, 0.27 * hd, 0.2 * hd],
                 "hair", "head", bones_end="chest", scale=(1, 0.55, 1), paint=3.0)
    if d.get("ears"):        # elf ears: [length in hd, degrees swept back]
        el, eb_ = d["ears"]
        for s in (1, -1):
            root = Q(s * 0.35, 0.04, 0.47)
            a = math.radians(eb_)    # swept back from straight out-and-up
            tip = root + Vector((s * 0.75, math.sin(a), 0.65)).normalized() * el * hd
            sk.chain([root, root.lerp(tip, 0.5), tip], [0.07 * hd, 0.05 * hd, 0.012 * hd], "skin", "head",
                     scale=(0.45, 1, 1))
    # eyes: the cat's method, an eyeball behind the skin so the lids cut its outline
    er = 0.052 * hd * d.get("eye", 1.0)
    c = Q(0, 0.0, 0.5)
    for s in (1, -1):
        n_ = Vector((s * 0.135, -0.36, 0.0)).normalized()
        surf = c + n_ * sk.reach(c, n_, hd)
        yaw = s * 10
        f = Vector((math.sin(math.radians(yaw)), -math.cos(math.radians(yaw)), 0))
        sk.ball(surf + Vector((0, er * 0.12, er * 0.5)), 1.0, "skin", "head",                        # upper lid
                scale=(er * 1.12, er * 0.45, er * 0.34), rot=(0, 0, yaw))
        eye_part("head", (er * 1.1, er * 0.45, er * 0.72), surf - f * er * d.get("eye_sink", 0.15), (0, -1, 0), er, rot=(0, 0, yaw),
                 shift=d.get("eye_shift", 0.0) * -s, segs=20, rings=12)
    # eyebrows and a lower lip, painted onto the skin: a flat ellipsoid half sunk at the surface
    brow_mat = "brow" if "brow" in MATS else "hair"
    cb = Q(0, 0.0, 0.565)
    for s in (1, -1):
        n_ = Vector((s * 0.15, -0.36, 0.0)).normalized()
        at = cb + n_ * (sk.reach(cb, n_, hd) - 0.006 * hd)
        sk.ball(at, 1.0, brow_mat, "head", scale=(0.085 * hd, 0.03 * hd, 0.017 * hd), rot=(0, s * -7, s * 14),
                paint=8.0)
    sk.ball(Q(0, -0.385, 0.17), 1.0, "lip", "head", scale=(0.055 * hd, 0.03 * hd, 0.018 * hd), paint=8.0)

    arms_from = len(sk.els)
    # ---- arms: deltoid, upper arm, forearm (meaty top, box wrist), mitten hand
    bones = {
        "body": ((0, 0, 4.3 * b), (0, -0.1, 4.3 * b), None),
        "chest": ((0, 0, 4.95 * b), tuple(P(0, 0, 6.7)), "body"),
        "head": (tuple(neck_top), tuple(neck_top + Vector((0, -0.1, 0))), "chest"),
    }
    al = math.radians(d.get("arm_angle", 12))
    for s, side in ((1, "l"), (-1, "r")):
        arm, fore = "arm_" + side, "forearm_" + side
        sh = P(s * 0.82 * shw, 0.02, 6.55)
        elbow = sh + Vector((s * math.sin(al), 0.02, -math.cos(al))) * 1.45 * b
        fdir = Vector((s * math.sin(al) * 0.7, -0.2, -1)).normalized()
        wrist = elbow + fdir * 1.15 * b
        bones[arm] = (tuple(sh), tuple(elbow), "chest")
        bones[fore] = (tuple(elbow), tuple(wrist), arm)
        sk.ball(P(s * 0.86 * shw, -0.02, 6.42), 1.0, "shirt", {"chest": 0.35, arm: 0.65},
                scale=(0.2 * b, 0.24 * b, 0.32 * b), rot=(0, s * -12, 0))
        sk.chain([sh, elbow], [0.22 * b, 0.16 * b], "shirt", arm)
        sk.ball(sh.lerp(elbow, 0.45) + Vector((0, -0.08 * b, 0)), 0.15 * b, "shirt", arm)            # biceps
        sk.ball(elbow + Vector((0, 0.06 * b, 0.05 * b)), 0.14 * b, "shirt", arm)                     # elbow point
        sk.chain([elbow, elbow.lerp(wrist, 0.33), wrist], [0.17 * b, 0.18 * b, 0.11 * b],
                 "shirt" if d.get("long_sleeves") else "skin", fore)
        if "bracer" in MATS:
            sk.chain([elbow.lerp(wrist, 0.55), wrist], [0.15 * b, 0.12 * b], "bracer", fore, paint=2.0)
        # hand: palm facing the thigh, fingers loosely curled, thumb forward
        hl = 0.8 * hd
        sk.ball(wrist + fdir * hl * 0.32, 1.0, "skin", fore, scale=(0.07 * hd, 0.16 * hd, 0.19 * hd), paint=2.0)
        sk.ball(wrist + fdir * hl * 0.7 + Vector((-s * 0.02 * hd, 0.02 * hd, 0)), 1.0, "skin", fore,
                scale=(0.08 * hd, 0.14 * hd, 0.15 * hd), paint=2.0)
        sk.chain([wrist + Vector((-s * 0.02 * hd, -0.12 * hd, -0.08 * hd)),
                  wrist + fdir * hl * 0.5 + Vector((-s * 0.05 * hd, -0.18 * hd, 0))],
                 [0.055 * hd, 0.045 * hd], "skin", fore, paint=2.0)

    arms_to = len(sk.els)
    # ---- legs: thigh, knee, calf (inner head low), shin into the boot, foot
    for s, side in ((1, "l"), (-1, "r")):
        leg, shin = "leg_" + side, "shin_" + side
        hip, knee, ankle = Vector((s * hipx, 0, 4.25 * b)), P(s * 0.3, -0.05, 2.1), P(s * 0.28, 0.05, 0.34)
        bones[leg] = (tuple(hip), tuple(knee), "body")
        bones[shin] = (tuple(knee), tuple(ankle), leg)
        sk.chain([hip, knee], [0.44 * b, 0.24 * b], "pants", {"body": 0.25, leg: 0.75}, bones_end=leg)
        sk.ball(P(s * (hipx / b + 0.1), 0.02, 3.9), 1.0, "pants", leg, scale=(0.3 * b, 0.36 * b, 0.5 * b))          # outer thigh
        sk.ball(knee + Vector((0, -0.04 * b, 0.02 * b)), 0.2 * b, "pants", leg)                         # kneecap
        top = P(s * 0.29, 0.0, 1.45)
        sk.chain([knee, top], [0.21 * b, 0.2 * b], "pants", shin)
        sk.ball(P(s * 0.31, 0.1, 1.62), 1.0, "boots", shin, scale=(0.24 * b, 0.27 * b, 0.42 * b))       # calf
        sk.ball(P(s * 0.24, 0.1, 1.45), 0.2 * b, "boots", shin)
        sk.ball(top, 1.0, "boots", shin, scale=(0.27 * b, 0.29 * b, 0.1 * b), paint=3.0)                 # boot cuff
        sk.chain([top, ankle], [0.22 * b, 0.14 * b], "boots", shin)
        sk.ball(P(s * 0.28, 0.14, 0.16), 0.16 * b, "boots", shin)                                          # heel
        sk.chain([P(s * 0.28, 0.0, 0.2), P(s * 0.31, -0.85, 0.1)], [0.17 * b, 0.11 * b], "boots", shin,
                 scale=(1, 1, 0.75))

    sk.build("skin", d.get("res", 0.003), d.get("tris", 18000))
    if "--bare" in argv:    # review the body and face without clothes over them
        return bones

    # ---- skirt: the mail hauberk's hem, hanging from the waist, split weights so it
    # follows the thighs in the walk without tearing
    sk_top, sk_hem = 4.85 * b, d.get("skirt", 3.2) * b
    no_arms = Skin()
    no_arms.els = sk.els[:arms_from] + sk.els[arms_to:]
    rows, prev, skirt_rs = [], None, []   # skirt_rs: (z, radii) per row, so the cloak clears it
    nrow, nang = 7, 28
    for i in range(nrow if d.get("skirt") else 0):
        z = sk_top + (sk_hem - sk_top) * i / (nrow - 1)
        cc = Vector((0, 0.04 * b, z))
        row, rs = [], []
        for k in range(nang):
            a = k / nang * math.tau
            dr = Vector((math.sin(a), -math.cos(a), 0))
            r = _outer(no_arms, cc, dr, 1.5 * b) + d.get("skirt_gap", 0.04) * b
            if prev:
                r = max(r, prev[k] + d.get("skirt_flare", 0.03) * b)
            rs.append(r)
            row.append(cc + dr * r)
        rows.append(row)
        skirt_rs.append((z, rs))
        prev = rs

    def skirt_w(co):
        t = _smooth01((sk_top - co.z) / (sk_top - sk_hem))
        side = _smooth01(0.5 + co.x / (2 * hipx))
        return {"body": 1 - 0.92 * t, "leg_l": 0.92 * t * side, "leg_r": 0.92 * t * (1 - side)}
    if rows:
        _shell("skirt", rows, "robe", skirt_w, 0.012 * b * 8, closed=True)

    # ---- belt round the waist over the hauberk
    bz = 4.85 * b
    ring = []
    for k in range(24 if "belt" in MATS else 0):
        a = k / 24 * math.tau
        dr = Vector((math.sin(a), -math.cos(a), 0))
        cc = Vector((0, 0.04 * b, bz))
        ring.append(cc + dr * (_outer(sk, cc, dr, 1.5 * b) + 0.05 * b))
    if ring:
        belt = _tube("belt", "body", ring, [0.07 * b] * 24, "belt", verts=6, closed=True)
        for p in belt.data.polygons:
            p.use_smooth = True
    if ring and "buckle" in MATS:
        _sphere("buckle", "body", (0.11 * b, 0.05 * b, 0.09 * b), ring[0] + Vector((0, -0.06 * b, 0)), "buckle",
                segs=10, rings=6)

    # ---- cloak from the shoulders, hanging behind; chest at the top fading to body
    if d.get("cloak"):
        c_top, c_hem = 6.9 * b, d["cloak"] * b
        rows, prev = [], None
        nrow, nang = 10, 15
        span = math.radians(d.get("cloak_span", 80))

        def _skirt_r(z, a):
            """The skirt's radius at height z, angle a (its own angles), 0 off the skirt; around (0, 0.04 b)."""
            if not skirt_rs or not skirt_rs[-1][0] <= z <= skirt_rs[0][0]:
                return 0.0
            n = len(skirt_rs[0][1])
            k = round((a % math.tau) / math.tau * n) % n
            for (z0, r0), (z1, r1) in zip(skirt_rs, skirt_rs[1:]):
                if z1 <= z <= z0:
                    t = (z0 - z) / max(z0 - z1, 1e-9)
                    return r0[k] + (r1[k] - r0[k]) * t + 0.04 * b * math.cos(a)   # cloak centre is 0.04 b ahead
            return 0.0
        for i in range(nrow):
            z = c_top + (c_hem - c_top) * (i / (nrow - 1)) ** 0.9
            cc = Vector((0, 0.0, z))
            row, rs = [], []
            for k in range(nang):
                a = -span + 2 * span * k / (nang - 1)
                dr = Vector((math.sin(a), math.cos(a), 0))
                r = _outer(no_arms, cc, dr, 1.5 * b) + 0.06 * b
                r = max(r, _skirt_r(z, math.pi - a) + 0.15 * b)   # over the skirt (its slab is 0.1 b)
                if prev:
                    r = max(r, prev[k] + 0.02 * b)
                rs.append(r)
                row.append(cc + dr * r)
            rows.append(row)
            prev = rs

        # a cloak bone below the shoulders swings the lower cloak back in the walk, clear of the legs
        bones["cloak"] = (tuple(P(0, 0.45, 6.4)), tuple(P(0, 0.55, c_hem / b)), "chest")

        def cloak_w(co):
            t = _smooth01((c_top - co.z) / (c_top - 5.2 * b))
            return {"chest": 1 - t, "cloak": t}
        _shell("cloak", rows, "cloak", cloak_w, 0.025 * b)

    # ---- helmet: a cap over the crown cut at the brow, a rim band, a nasal, wings
    if "helmet" not in MATS:
        return _braids(d, bones, Q, P, hd, b)
    sc = Q(0, 0.06, 0.6)
    hr = Vector((0.36 * hd, 0.44 * hd, 0.42 * hd)) * 1.12
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1.0)
    for v in bm.verts:
        lo = 0.12 + 0.12 * max(0.0, v.co.y)         # lower at the back
        v.co = Vector((v.co.x * hr.x, v.co.y * hr.y, max(v.co.z, lo) * hr.z)) + sc
    bm.verts.ensure_lookup_table()
    helm = _obj("helmet", "head", bm, "helmet")
    for p in helm.data.polygons:
        p.use_smooth = True
    rim = []
    for k in range(24):
        a = k / 24 * math.tau
        y = -math.cos(a)
        lo = 0.12 + 0.12 * max(0.0, y)
        rr = math.sqrt(max(0.0, 1 - lo * lo))
        rim.append(sc + Vector((math.sin(a) * hr.x * rr, y * hr.y * rr, lo * hr.z)))
    band = _tube("helm_rim", "head", rim, [0.03 * hd] * 24, "helmet", verts=6, closed=True)
    for p in band.data.polygons:
        p.use_smooth = True
    _sphere("nasal", "head", (0.035 * hd, 0.025 * hd, 0.12 * hd), sc + Vector((0, -hr.y * 0.97, -0.05 * hd)),
            "helmet", segs=8, rings=6)
    wing = d.get("helm_wings")
    if wing:   # [length, degrees raised]: swept-back feathered wings on the sides
        wl, up = wing
        for s in (1, -1):
            root = sc + Vector((s * hr.x * 0.92, 0.05 * hd, 0.15 * hd))
            _membrane("head", tuple(root), s, [(x * wl, y * wl) for x, y in (
                (0, -0.25), (0.3, -0.3), (0.7, -0.1), (1.0, 0.35), (0.78, 0.38), (0.62, 0.55), (0.45, 0.42),
                (0.28, 0.52), (0.12, 0.38), (0, 0.3))], up, "wing")

    return _braids(d, bones, Q, P, hd, b)


def _braids(d, bones, Q, P, hd, b):
    """Lobed tubes from behind the ears down over the chest, head -> chest."""
    br = d.get("braids")
    if br:
        for s in (1, -1):
            root = Q(s * 0.33, 0.12, 0.3)
            pts = [root, Q(s * 0.38, -0.02, 0.05), P(s * 0.5, -0.32, 6.5), P(s * 0.48, -0.5, 6.0),
                   P(s * 0.45, -0.52, br)]
            dense, radii = [], []
            for i, (p0, p1) in enumerate(zip(pts, pts[1:])):
                for j in range(4):
                    dense.append(p0.lerp(p1, j / 4))
            dense.append(pts[-1])
            for i in range(len(dense)):
                lobe = 1.0 if i % 2 else 0.72
                radii.append(0.075 * hd * lobe * (1 - 0.35 * i / len(dense)))
            radii[-1] *= 0.6
            ob = _tube("braid", "head", dense, radii, "hair", verts=6)
            z0, z1 = root.z, br * b

            def braid_w(co, z0=z0, z1=z1):
                t = _smooth01((z0 - co.z) / (z0 - z1) * 1.6)
                return {"head": 1 - t, "chest": t}
            _weigh(ob, braid_w)
    return bones


BODY_PLANS = {"beast": beast, "quadruped": quadruped, "humanoid": humanoid, "blob": blob, "eye": eye, "bug": bug, "flyer": flyer,
              "serpent": serpent, "human": human}

# Loops each plan gets unless the JSON brings its own "anims".
DEFAULT_ANIMS = {
    "quadruped": {
        "idle": {"frames": 60, "channels": [
            {"bone": "tail", "rot": ["z", 25], "rate": 2},
            {"bone": "head", "rot": ["y", 6], "phase": 0.25},
            {"bone": "body", "loc": ["z", 0.004], "rate": 2},
            {"bone": "wing_l", "rot": ["y", 6]},
            {"bone": "wing_r", "rot": ["y", 6], "phase": 0.5},
            {"bone": "arm_l", "rot": ["x", 4], "rate": 2},
            {"bone": "arm_r", "rot": ["x", 4], "rate": 2, "phase": 0.5}]},
        "walk": {"frames": 16, "channels": [
            {"bone": "leg_fl", "rot": ["x", 28]},
            {"bone": "leg_br", "rot": ["x", 28]},
            {"bone": "leg_fr", "rot": ["x", 28], "phase": 0.5},
            {"bone": "leg_bl", "rot": ["x", 28], "phase": 0.5},
            {"bone": "body", "loc": ["z", 0.012], "rate": 2, "abs": True},
            {"bone": "head", "rot": ["x", 4], "rate": 2},
            {"bone": "tail", "rot": ["z", 20], "rate": 2},
            {"bone": "wing_l", "rot": ["y", 18]},
            {"bone": "wing_r", "rot": ["y", 18], "phase": 0.5},
            {"bone": "arm_l", "rot": ["x", 20], "phase": 0.5},
            {"bone": "arm_r", "rot": ["x", 20]}]},
    },
    "humanoid": {
        "idle": {"frames": 90, "channels": [
            {"bone": "chest", "rot": ["x", 2], "rate": 2},
            {"bone": "head", "rot": ["z", 12]},
            {"bone": "arm_l", "rot": ["x", 4], "rate": 2},
            {"bone": "arm_r", "rot": ["x", 4], "rate": 2, "phase": 0.5},
            {"bone": "head2", "rot": ["z", 12], "phase": 0.4},
            {"bone": "wing_l", "rot": ["y", 8]},
            {"bone": "wing_r", "rot": ["y", 8], "phase": 0.5}]},
        "walk": {"frames": 20, "channels": [
            {"bone": "leg_l", "rot": ["x", 30]},
            {"bone": "leg_r", "rot": ["x", 30], "phase": 0.5},
            {"bone": "arm_l", "rot": ["x", 25], "phase": 0.5},
            {"bone": "arm_r", "rot": ["x", 25]},
            {"bone": "body", "loc": ["z", 0.015], "rate": 2, "abs": True},
            {"bone": "chest", "rot": ["z", 5]},
            {"bone": "wing_l", "rot": ["y", 15], "rate": 2},
            {"bone": "wing_r", "rot": ["y", 15], "rate": 2, "phase": 0.5}]},
    },
    "blob": {
        "idle": {"frames": 60, "channels": [
            {"bone": "body", "scale": ["z", 0.06]},
            {"bone": "body", "scale": ["x", 0.03], "phase": 0.5}]},
        "walk": {"frames": 20, "channels": [
            {"bone": "body", "scale": ["z", 0.15]},
            {"bone": "body", "scale": ["y", 0.12], "phase": 0.5}]},
    },
    "eye": {
        "idle": {"frames": 80, "channels": [
            {"bone": "body", "loc": ["z", 0.03]},
            {"bone": "body", "rot": ["z", 10], "phase": 0.25}]},
        "walk": {"frames": 30, "channels": [
            {"bone": "body", "loc": ["z", 0.04]},
            {"bone": "body", "rot": ["x", 8]}]},
    },
    "bug": {
        "idle": {"frames": 60, "channels": [
            {"bone": "body", "loc": ["z", 0.003], "rate": 2},
            {"bone": "body", "rot": ["z", 5]}]},
        "walk": {"frames": 12, "channels": [
            *[{"bone": "leg_%d%s" % (k, side), "rot": ["x", 25], "phase": 0.5 * ((k + (side == "r")) % 2)}
              for k in range(6) for side in "lr"],
            {"bone": "body", "loc": ["z", 0.004], "rate": 2, "abs": True},
            {"bone": "wing_l", "rot": ["y", 30], "rate": 3},
            {"bone": "wing_r", "rot": ["y", 30], "rate": 3, "phase": 0.5}]},
    },
    "serpent": {
        "idle": {"frames": 90, "channels": [
            *[{"bone": "seg_%d" % i, "rot": ["z", 2], "phase": i / 8} for i in range(14)],
            {"bone": "head", "rot": ["z", 14], "phase": 0.25},
            {"bone": "head", "rot": ["x", 5], "rate": 2}]},
        "walk": {"frames": 24, "channels": [
            *[{"bone": "seg_%d" % i, "rot": ["z", 9 if i else 5], "phase": -i / 10} for i in range(14)],
            {"bone": "head", "rot": ["z", 8], "phase": 0.25}]},
    },
    "flyer": {
        "idle": {"frames": 20, "channels": [
            {"bone": "wing_l", "rot": ["y", 40]},
            {"bone": "wing_r", "rot": ["y", 40], "phase": 0.5},
            {"bone": "body", "loc": ["z", 0.03], "phase": 0.25}]},
        "walk": {"frames": 12, "channels": [
            {"bone": "wing_l", "rot": ["y", 50]},
            {"bone": "wing_r", "rot": ["y", 50], "phase": 0.5},
            {"bone": "body", "loc": ["z", 0.03], "phase": 0.25}]},
    },
}
DEFAULT_ANIMS["beast"] = DEFAULT_ANIMS["quadruped"]
# The human's elbows and knees: forearms hang a little bent, knees bend as the leg swings through.
DEFAULT_ANIMS["human"] = {
    "idle": {"frames": 90, "channels": DEFAULT_ANIMS["humanoid"]["idle"]["channels"] + [
        {"bone": "cloak", "rot": ["x", 2], "rate": 2, "phase": 0.3},
        {"bone": "forearm_l", "rot": ["x", 3], "off": 12, "rate": 2},
        {"bone": "forearm_r", "rot": ["x", 3], "off": 12, "rate": 2, "phase": 0.5}]},
    "walk": {"frames": 20, "channels": DEFAULT_ANIMS["humanoid"]["walk"]["channels"] + [
        {"bone": "shin_l", "rot": ["x", 22], "off": 22, "phase": 0.75},
        {"bone": "shin_r", "rot": ["x", 22], "off": 22, "phase": 0.25},
        {"bone": "cloak", "rot": ["x", 8], "off": 18, "rate": 2, "phase": 0.75},   # furthest back as each leg is
        {"bone": "forearm_l", "rot": ["x", 10], "off": 18, "phase": 0.5},
        {"bone": "forearm_r", "rot": ["x", 10], "off": 18}]},
}

# One-shot clips for fights, added to every model whose JSON doesn't define them.
# "rate": 0.5 is half a sine: 0 -> peak -> 0 (attack, hurt); "rate": 0.25 is a
# quarter: 0 -> peak, held at the end (die). Body bones point forward along the
# bone's y, so "loc y" is a step forward and "rot y" a roll onto the side.
# At 30 fps, die's 12 frames last CombatFx.FALL_TIME (0.4 s): the corpse model
# takes over when the clip ends.
def _oneshots(body, head, arms=(), extra_attack=(), extra_die=()):
    return {
        "attack": {"frames": 12, "step": 1, "channels": [
            {"bone": body, "loc": ["y", 0.08], "rate": 0.5},
            {"bone": head, "rot": ["x", -15], "rate": 0.5},
            *[{"bone": a, "rot": ["x", -50], "rate": 0.5} for a in arms],   # arms and chest: -x swings forward
            *extra_attack]},
        "hurt": {"frames": 10, "step": 1, "channels": [
            {"bone": body, "loc": ["y", -0.05], "rate": 0.5},
            {"bone": head, "rot": ["x", 15], "rate": 0.5}]},
        "die": {"frames": 12, "step": 1, "channels": [
            {"bone": body, "rot": ["y", 88], "rate": 0.25},
            {"bone": body, "loc": ["z", -0.1], "rate": 0.25},
            *extra_die]},
    }


ONESHOT_ANIMS = {
    "quadruped": _oneshots("body", "head", ("arm_l", "arm_r")),
    "humanoid": _oneshots("body", "head", ("arm_l", "arm_r"), extra_attack=[
        {"bone": "chest", "rot": ["x", 10], "rate": 0.5}]),
    "blob": {
        "attack": {"frames": 12, "step": 1, "channels": [
            {"bone": "body", "scale": ["y", 0.25], "rate": 0.5},
            {"bone": "body", "loc": ["y", 0.06], "rate": 0.5}]},
        "hurt": {"frames": 10, "step": 1, "channels": [
            {"bone": "body", "scale": ["z", -0.2], "rate": 0.5}]},
        "die": {"frames": 12, "step": 1, "channels": [
            {"bone": "body", "scale": ["z", -0.75], "rate": 0.25},
            {"bone": "body", "scale": ["x", 0.3], "rate": 0.25}]},
    },
    "eye": _oneshots("body", "body"),
    "bug": _oneshots("body", "head"),
    "flyer": _oneshots("body", "head"),
    "serpent": {
        "attack": {"frames": 12, "step": 1, "channels": [
            {"bone": "head", "loc": ["y", 0.1], "rate": 0.5},
            {"bone": "head", "rot": ["x", -20], "rate": 0.5}]},
        "hurt": {"frames": 10, "step": 1, "channels": [
            {"bone": "head", "rot": ["x", 20], "rate": 0.5},
            *[{"bone": "seg_%d" % i, "rot": ["z", 6], "rate": 0.5} for i in range(14)]]},
        "die": {"frames": 12, "step": 1, "channels": [
            {"bone": "seg_0", "rot": ["y", 88], "rate": 0.25},
            {"bone": "head", "rot": ["x", 30], "rate": 0.25}]},
    },
}
ONESHOT_ANIMS["beast"] = ONESHOT_ANIMS["quadruped"]
ONESHOT_ANIMS["human"] = _oneshots("body", "head", ("arm_l", "arm_r"), extra_attack=[
    {"bone": "chest", "rot": ["x", 10], "rate": 0.5},
    {"bone": "forearm_l", "rot": ["x", -40], "rate": 0.5},
    {"bone": "forearm_r", "rot": ["x", -40], "rate": 0.5}])

# Named loops a JSON can pick with "anims": "<name>" instead of spelling them
# out. "off" holds a pose: the channel swings round it.
ANIM_PRESETS = {
    "shamble": {   # zombies and mummies: arms out in front, a stoop, a dragging gait
        # (on these rigs +x tips the chest forward and swings a hanging arm back)
        "idle": {"frames": 90, "channels": [
            {"bone": "chest", "rot": ["x", 3], "off": 14},
            {"bone": "chest", "rot": ["y", 4], "phase": 0.25},
            {"bone": "head", "rot": ["z", 10], "off": 0},
            {"bone": "head", "rot": ["y", 6], "off": 10, "phase": 0.5},
            {"bone": "arm_l", "rot": ["x", 4], "off": -75, "rate": 2},
            {"bone": "arm_r", "rot": ["x", 4], "off": -70, "rate": 2, "phase": 0.5}]},
        "walk": {"frames": 32, "channels": [
            {"bone": "leg_l", "rot": ["x", 18]},
            {"bone": "leg_r", "rot": ["x", 12], "phase": 0.5},
            {"bone": "chest", "rot": ["x", 4], "off": 16, "rate": 2},
            {"bone": "chest", "rot": ["y", 7]},
            {"bone": "head", "rot": ["y", 8], "off": 10},
            {"bone": "arm_l", "rot": ["x", 8], "off": -75, "phase": 0.5},
            {"bone": "arm_r", "rot": ["x", 8], "off": -70},
            {"bone": "body", "loc": ["z", 0.01], "rate": 2, "abs": True}]},
    },
    "stomp": {     # golems: stiff, heavy steps, little arm swing
        "idle": {"frames": 120, "channels": [
            {"bone": "head", "rot": ["z", 8]},
            {"bone": "head2", "rot": ["z", 8], "phase": 0.4},
            {"bone": "chest", "rot": ["x", 1], "rate": 2}]},
        "walk": {"frames": 28, "channels": [
            {"bone": "leg_l", "rot": ["x", 22]},
            {"bone": "leg_r", "rot": ["x", 22], "phase": 0.5},
            {"bone": "arm_l", "rot": ["x", 10], "phase": 0.5},
            {"bone": "arm_r", "rot": ["x", 10]},
            {"bone": "chest", "rot": ["y", 6]},
            {"bone": "body", "loc": ["z", 0.02], "rate": 2, "abs": True}]},
    },
    "hover": {     # bees: wings a blur, legs hanging
        "idle": {"frames": 30, "step": 1, "channels": [
            {"bone": "wing_l", "rot": ["y", 35], "rate": 5},
            {"bone": "wing_r", "rot": ["y", 35], "rate": 5, "phase": 0.5},
            {"bone": "body", "loc": ["z", 0.02]},
            {"bone": "body", "rot": ["x", 4], "phase": 0.25}]},
        "walk": {"frames": 18, "step": 1, "channels": [
            {"bone": "wing_l", "rot": ["y", 40], "rate": 3},
            {"bone": "wing_r", "rot": ["y", 40], "rate": 3, "phase": 0.5},
            {"bone": "body", "loc": ["z", 0.025]},
            {"bone": "body", "rot": ["x", 6], "off": -6}]},
    },
}
box_eye_style()
bones = BODY_PLANS[D["plan"]](D)

# ---------- join and rig ----------

bpy.ops.object.select_all(action="DESELECT")
for ob in parts:
    ob.select_set(True)
    if any(p.data.uv_layers for p in parts) and not ob.data.uv_layers:   # the join keeps only the active part's
        ob.data.uv_layers.new(name="UVMap")                              # layers: the eyes' painted UVs need one
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
mesh = bpy.context.active_object
mesh.name = MON_ID

# ---------- texture ----------
# With "texture" the flat colours are baked into one albedo image: fine fur
# grain and broad mottling on every colour, tabby `stripes` and `patches` on
# the colours they name, darkened by baked ambient occlusion. Colours in
# "keep" (glossy eyes, nose) stay plain materials.

def _sock(node, name, kind):
    return next(s for s in node.inputs if s.name == name and s.type == kind)


def _fur_nodes(mat, key, tx):
    nt = mat.node_tree
    N, Ln = nt.nodes, nt.links
    bsdf = N["Principled BSDF"]
    base = tuple(bsdf.inputs["Base Color"].default_value)
    co = N.new("ShaderNodeTexCoord").outputs["Object"]

    def noise(scale, stretch, detail=3.0):
        mp = N.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = stretch
        Ln.new(co, mp.inputs["Vector"])
        nz = N.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = scale
        nz.inputs["Detail"].default_value = detail
        Ln.new(mp.outputs["Vector"], nz.inputs["Vector"])
        return nz.outputs["Fac"]

    def ramp(fac, lo, hi, a, b):
        mr = N.new("ShaderNodeMapRange")
        mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = lo, hi
        mr.inputs["To Min"].default_value, mr.inputs["To Max"].default_value = a, b
        Ln.new(fac, mr.inputs["Value"])
        return mr.outputs["Result"]

    def mix(fac, a, b, blend="MIX"):
        m = N.new("ShaderNodeMix")
        m.data_type, m.blend_type = "RGBA", blend
        m.clamp_result = True
        for sock, v in ((_sock(m, "A", "RGBA"), a), (_sock(m, "B", "RGBA"), b)):
            if isinstance(v, tuple):
                sock.default_value = v
            else:
                Ln.new(v, sock)
        if isinstance(fac, float):
            _sock(m, "Factor", "VALUE").default_value = fac
        else:
            Ln.new(fac, _sock(m, "Factor", "VALUE"))
        return m.outputs[2]

    def gray(v):
        c = N.new("ShaderNodeCombineColor")
        for i in range(3):
            Ln.new(v, c.inputs[i])
        return c.outputs[0]

    def zmask(z0):
        sep = N.new("ShaderNodeSeparateXYZ")
        Ln.new(co, sep.inputs[0])
        return ramp(sep.outputs["Z"], z0, z0 + 0.025, 0.0, 1.0)

    col = base
    st = tx.get("stripes")
    if st and key in st.get("on", ["fur"]):
        wv = N.new("ShaderNodeTexWave")
        wv.bands_direction = "Y"
        wv.inputs["Scale"].default_value = math.tau / (20 * st["period"])
        wv.inputs["Distortion"].default_value = st.get("wobble", 5.0)
        wv.inputs["Detail"].default_value = 2.0
        Ln.new(co, wv.inputs["Vector"])
        band = ramp(wv.outputs["Fac"], 0.55, 0.72, 0.0, 1.0)
        m = N.new("ShaderNodeMath")
        m.operation = "MULTIPLY"
        Ln.new(band, m.inputs[0])
        Ln.new(zmask(st.get("z_from", -1.0)), m.inputs[1])
        col = mix(m.outputs[0], col, (*st["color"], 1))
    pt = tx.get("patches")
    if pt and key in pt.get("on", ["fur"]):
        th = pt.get("amount", 0.5)
        blot = ramp(noise(pt.get("scale", 6.0), (1, 0.7, 1), 2.0), th - 0.02, th + 0.02, 0.0, 1.0)
        m = N.new("ShaderNodeMath")
        m.operation = "MULTIPLY"
        Ln.new(blot, m.inputs[0])
        Ln.new(zmask(pt.get("z_from", -1.0)), m.inputs[1])
        col = mix(m.outputs[0], col, (*pt["color"], 1))
    g = tx.get("grain", 0.12)
    col = mix(1.0, col, gray(ramp(noise(tx.get("grain_scale", 140.0), (1, 0.22, 1)), 0.3, 0.7, 1 - g, 1.0)),
              "MULTIPLY")
    mo = tx.get("mottle", 0.07)
    col = mix(1.0, col, gray(ramp(noise(9.0, (1, 1, 1), 2.0), 0.35, 0.65, 1 - mo, 1.0)), "MULTIPLY")
    Ln.new(col, bsdf.inputs["Base Color"])


def bake_texture(ob, tx):
    size = tx.get("size", 1024)
    keep = set(tx.get("keep", ["eye", "pupil", "glint", "nose"]))
    for k, m in MATS.items():
        if k not in keep:
            _fur_nodes(m, k, tx)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    # unwrap only the faces that get baked: the eyes keep their own (painted) UVs
    names = list(MATS)
    if not ob.data.uv_layers:
        ob.data.uv_layers.new(name="UVMap")
    me = ob.data
    for v in me.vertices:
        v.select = False
    for p in me.polygons:   # kept parts are separate pieces, so selecting by vertex is exact
        p.select = not (p.material_index < len(names) and names[p.material_index] in keep)
        for vi in p.vertices:
            me.vertices[vi].select |= p.select
    for e in me.edges:
        e.select = all(me.vertices[vi].select for vi in e.vertices)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = tx.get("samples", 16)
    scene.render.bake.margin = 6

    # the kept faces' UVs overlap the atlas: they bake into a throwaway image
    spare = bpy.data.images.new("_spare", 8, 8)

    def bake(kind, **kw):
        img = bpy.data.images.new("%s_%s" % (MON_ID, kind.lower()), size, size)
        for k, m in MATS.items():
            n = m.node_tree.nodes.new("ShaderNodeTexImage")
            n.image = spare if k in keep else img
            m.node_tree.nodes.active = n
        bpy.ops.object.bake(type=kind, use_clear=True, **kw)
        return img

    import numpy as np
    alb = bake("DIFFUSE", pass_filter={"COLOR"})
    ao = bake("AO")
    px = np.empty(size * size * 4, np.float32)
    alb.pixels.foreach_get(px)
    aop = np.empty_like(px)
    ao.pixels.foreach_get(aop)
    px, aop = px.reshape(-1, 4), aop.reshape(-1, 4)
    s = tx.get("ao", 0.6)
    px[:, :3] *= (1 - s * (1 - aop[:, :1]))
    alb.pixels.foreach_set(px.ravel())
    alb.name = MON_ID + "_albedo"
    alb.file_format = "PNG"
    os.makedirs(os.path.join(HERE, "out"), exist_ok=True)
    alb.filepath_raw = os.path.join(HERE, "out", MON_ID + "_albedo.png")
    alb.save()
    alb.pack()

    skin = bpy.data.materials.new("skin")
    skin.use_nodes = True
    sb = skin.node_tree.nodes["Principled BSDF"]
    tn = skin.node_tree.nodes.new("ShaderNodeTexImage")
    tn.image = alb
    skin.node_tree.links.new(tn.outputs["Color"], sb.inputs["Base Color"])
    sb.inputs["Roughness"].default_value = tx.get("roughness", 0.85)
    ob.data.materials.append(skin)
    si = len(ob.data.materials) - 1
    for p in ob.data.polygons:
        if p.material_index < len(names) and names[p.material_index] not in keep:
            p.material_index = si
    for m in MATS.values():   # drop the bake nodes from the kept materials, not the eye texture
        for n in [n for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.label != "eye_tex"]:
            m.node_tree.nodes.remove(n)
    bpy.data.images.remove(spare)
    with bpy.context.temp_override(object=ob, active_object=ob):
        bpy.ops.object.material_slot_remove_unused()
    ob.select_set(False)


if "texture" in D:
    bake_texture(mesh, D["texture"])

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
# Game size from one rule: D["real"] is the creature's real size in metres, and its
# in-game size is HERO_H * (real / HERO_REAL) ** SIZE_EXP, so a creature twice the
# hero's height is 2 ** 0.6 = 1.5 times as tall. The exponent squeezes the range
# (newt to titan) so small things still read and giants still fit by a tile.
# "real" is measured along REAL_AXIS: height (crown, ear tip or horn to feet) for
# most plans, body length for snakes and bugs, wingspan for flyers; a JSON can
# override it with "real_axis". Without "real", D["scale"] is used as-is.
HERO_H, HERO_REAL, SIZE_EXP = 0.96, 1.75, 0.6
MIN_SIZE = 0.12   # game units: a newt still shows
REAL_AXIS = {"serpent": "length", "bug": "length", "flyer": "span"}


def model_size(axis):
    import numpy as np
    if axis == "length" and D["plan"] == "serpent":   # along the body's curve, coiled or not
        return D["length"] + D["head"][0]
    co = np.array([v.co[:] for v in mesh.data.vertices]) @ np.array(mesh.matrix_world)[:3, :3].T
    ext = co.max(0) - co.min(0)
    return {"span": ext[0], "length": ext[1], "height": ext[2]}[axis]


if "real" in D:
    axis = D.get("real_axis", REAL_AXIS.get(D["plan"], "height"))
    want = max(HERO_H * (D["real"] / HERO_REAL) ** SIZE_EXP, MIN_SIZE)
    game_scale = want / model_size(axis)
else:
    game_scale = D.get("scale", 1.0)
print("size", MON_ID, "scale %.3f" % game_scale)
rig.scale = (game_scale,) * 3

# ---------- animations ----------
# Each entry in D["anims"]: length in frames and per-bone channels
# {"bone", "rot": [axis, degrees] | "loc": [axis, metres] | "scale": [axis, factor],
#  "rate": cycles per loop, "phase": turns, "abs": bounce, "off": degrees held}.
# Without "anims" the body plan's DEFAULT_ANIMS are used; a string names one of
# ANIM_PRESETS.
# Keys are sampled as sines so every loop closes exactly.

AXES = {"x": 0, "y": 1, "z": 2}
rig.animation_data_create()
ANIMS = D.get("anims", DEFAULT_ANIMS[D["plan"]])
if isinstance(ANIMS, str):
    ANIMS = ANIM_PRESETS[ANIMS]
ANIMS = {**ONESHOT_ANIMS[D["plan"]], **ANIMS}  # the JSON's own clips win
for anim_name, a in ANIMS.items():
    act = bpy.data.actions.new(anim_name)
    rig.animation_data.action = act
    n = a["frames"]
    for f in range(0, n + 1, a.get("step", 2)):
        scene.frame_set(f)
        for pb in rig.pose.bones:
            pb.rotation_mode = "XYZ"
            pb.rotation_euler = (0, 0, 0)
            pb.location = (0, 0, 0)
            pb.scale = (1, 1, 1)
        for ch in a["channels"]:
            pb = rig.pose.bones.get(ch["bone"])
            if pb is None:  # a default loop names more legs than this body has
                continue
            v = math.sin(2 * math.pi * (f / n * ch.get("rate", 1) + ch.get("phase", 0)))
            if ch.get("abs"):
                v = abs(v)
            if "rot" in ch:
                ax, deg = ch["rot"]
                e = list(pb.rotation_euler)
                e[AXES[ax]] += math.radians(deg * v + ch.get("off", 0))
                pb.rotation_euler = e
            elif "scale" in ch:
                ax, k = ch["scale"]
                sc = list(pb.scale)
                sc[AXES[ax]] += k * v
                pb.scale = sc
            else:
                ax, m = ch["loc"]
                l = list(pb.location)
                l[AXES[ax]] += m * v
                pb.location = l
        for pb in rig.pose.bones:
            pb.keyframe_insert("rotation_euler", frame=f)
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("scale", frame=f)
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
    else:   # the rest pose, not whatever the stacked NLA tracks give at frame 0
        rig.data.pose_position = "REST"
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
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    scene.collection.objects.link(cam)
    cam.data.lens = 50
    scene.camera = cam
    bpy.context.view_layer.update()
    corners = [mesh.matrix_world @ Vector(c) for c in mesh.bound_box]
    dims = Vector([max(c[i] for c in corners) - min(c[i] for c in corners) for i in range(3)])
    target = Vector([(max(c[i] for c in corners) + min(c[i] for c in corners)) / 2 for i in range(3)])
    dist = max(max(dims) * 1.8, 0.8) / opt("--zoom", 1.0)
    if "--head" in argv and "head" in rig.pose.bones:  # close-up: aim at the middle of the head bone
        hb = rig.pose.bones["head"]
        target = rig.matrix_world @ ((hb.head + hb.tail) / 2)

    def aim(yaw_deg, pitch_deg):  # pitch 85 = from above; 0 = level
        yaw, pitch = math.radians(yaw_deg), math.radians(pitch_deg)
        flat = dist * math.cos(pitch)
        cam.location = target + Vector((math.sin(yaw) * -flat, -math.cos(yaw) * flat, dist * math.sin(pitch)))
        cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()

    out_dir = os.path.join(HERE, "out")
    os.makedirs(out_dir, exist_ok=True)
    tag = opt("--tag", "")
    suffix = ("_%s%d" % (act_name, frame) if act_name else "") + ("_" + tag if tag else "")
    if MODE == "sheet":
        import numpy
        # front, three-quarter, side, top in one 2x2 image: one cheap look per review round
        views, cell = [(0, 22.8), (35, 22.8), (90, 10), (0, 85)], opt("--cell", 256)
        scene.render.resolution_x = scene.render.resolution_y = cell
        sheet = numpy.zeros((cell * 2, cell * 2, 4), dtype=numpy.float32)
        tmp = os.path.join(out_dir, "_cell.png")
        for i, (y, p) in enumerate(views):
            aim(y, p)
            scene.render.filepath = tmp
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(tmp, check_existing=False)
            px = numpy.array(img.pixels[:], dtype=numpy.float32).reshape(cell, cell, 4)
            bpy.data.images.remove(img)
            r, c = 1 - i // 2, i % 2  # Blender pixel rows run bottom-up
            sheet[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell] = px
        os.remove(tmp)
        out = bpy.data.images.new("sheet", cell * 2, cell * 2, alpha=True)
        out.pixels[:] = sheet.ravel()
        out.filepath_raw = os.path.join(out_dir, "%s_sheet%s.png" % (MON_ID, suffix))
        out.file_format = "PNG"
        out.save()
        print("wrote", out.filepath_raw)
    elif MODE == "game":
        import numpy
        # the play camera (FollowCamera: offset (0, 13, 6), 50° vertical fov, 1600x900) at
        # native pixels: a 160px crop round the model, facing the camera, turned 45° and away,
        # each blown up 3x with nearest-neighbour so the pixels stay honest
        cam.data.sensor_fit = "VERTICAL"
        cam.data.angle = math.radians(50)
        scene.render.resolution_x, scene.render.resolution_y = 1600, 900
        scene.render.use_border = scene.render.use_crop_to_border = True
        c = 80
        scene.render.border_min_x, scene.render.border_max_x = (800 - c) / 1600, (800 + c) / 1600
        scene.render.border_min_y, scene.render.border_max_y = (450 - c) / 900, (450 + c) / 900
        dist = math.hypot(13, 6)
        target = Vector((0, 0, D.get("height", dims.z) * 0.45))
        k = 3
        sheet = numpy.zeros((2 * c * k, 2 * c * k * 3, 4), dtype=numpy.float32)
        tmp = os.path.join(out_dir, "_cell.png")
        for i, yaw in enumerate((0, 45, 180)):
            aim(yaw, math.degrees(math.atan2(13, 6)))
            scene.render.filepath = tmp
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(tmp, check_existing=False)
            w, hh = img.size
            px = numpy.array(img.pixels[:], dtype=numpy.float32).reshape(hh, w, 4)[:2 * c, :2 * c]
            bpy.data.images.remove(img)
            px = px.repeat(k, 0).repeat(k, 1)
            sheet[:px.shape[0], i * 2 * c * k:i * 2 * c * k + px.shape[1]] = px
        os.remove(tmp)
        out = bpy.data.images.new("game", sheet.shape[1], sheet.shape[0], alpha=True)
        out.pixels[:] = sheet.ravel()
        out.filepath_raw = os.path.join(out_dir, "%s_game%s.png" % (MON_ID, suffix))
        out.file_format = "PNG"
        out.save()
        print("wrote", out.filepath_raw)
    elif MODE == "ortho":
        import numpy
        # orthographic front and side against the body's landmark grid: red lines at
        # k * b (8-head landmarks: chin 7, nipples 6, navel 5, crotch 4, knee ~2.1), white at the crown
        cell = opt("--cell", 384)
        scene.render.resolution_x = scene.render.resolution_y = cell
        cam.data.type = "ORTHO"
        top = D.get("height", dims.z)
        cam.data.ortho_scale = S = top * 1.15
        cz = top / 2
        target = Vector((0, 0, cz))
        heads = D.get("heads", 8)
        h = top / heads
        b = h * (heads - 1) / 7
        lines = [(k * b, (0.9, 0.2, 0.2)) for k in range(8)] + [(top, (1, 1, 1))]
        sheet = numpy.zeros((cell, cell * 2, 4), dtype=numpy.float32)
        tmp = os.path.join(out_dir, "_cell.png")
        for i, yaw in enumerate((0, 90)):
            aim(yaw, 0)
            scene.render.filepath = tmp
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(tmp, check_existing=False)
            px = numpy.array(img.pixels[:], dtype=numpy.float32).reshape(cell, cell, 4)
            bpy.data.images.remove(img)
            for z, col in lines:
                row = int((z - (cz - S / 2)) / S * cell)
                if 0 <= row < cell:
                    px[row, :, :3] = px[row, :, :3] * 0.4 + numpy.array(col) * 0.6
            sheet[:, i * cell:(i + 1) * cell] = px
        os.remove(tmp)
        out = bpy.data.images.new("ortho", cell * 2, cell, alpha=True)
        out.pixels[:] = sheet.ravel()
        out.filepath_raw = os.path.join(out_dir, "%s_ortho%s.png" % (MON_ID, suffix))
        out.file_format = "PNG"
        out.save()
        print("wrote", out.filepath_raw)
    else:
        yaw_deg, pitch_deg = opt("--yaw", 35), opt("--pitch", 22.8)
        aim(yaw_deg, pitch_deg)
        if "--pitch" in argv:
            suffix = "_pitch%d" % pitch_deg + suffix
        scene.render.filepath = os.path.join(out_dir, "%s_yaw%d%s.png" % (MON_ID, yaw_deg, suffix))
        bpy.ops.render.render(write_still=True)
        print("wrote", scene.render.filepath)
