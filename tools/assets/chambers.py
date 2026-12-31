"""Opens what a player looks into while reloading, directly in the finished models. Run it after weapon_split.py:
    python3 tools/assets/chambers.py

grenade_launcher: the drum gets six chambers from its rear to its front, like real launchers with a drum. The game puts the grenades in.
The nut behind its frame, whose teeth stuck out of the frame, becomes a smooth ring.
shotgun_auto: two shells lie in the open neck of the drum magazine.
shotgun_pump: the bead at the front is larger, bright and stands as high as the line of sight.
Nothing happens to a model that is already done."""
import math
import os

import numpy as np
from scipy.spatial import Delaunay, cKDTree

from weapon_split import _drop_unused, _read, _values, _write

FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "assets", "weapons")
AXIS, UP, BORE = 0.024, 0.0335, 0.0158
REAR, FRONT, EDGE = 0.041, 0.194, 0.0495
TUBE = 0.0515
RED = {"name": "shell_red", "pbrMetallicRoughness": {"baseColorFactor": [0.36, 0.012, 0.008, 1], "metallicFactor": 0, "roughnessFactor": 0.5}}
BRASS = {"name": "shell_brass", "pbrMetallicRoughness": {"baseColorFactor": [0.7, 0.35, 0.05, 1], "metallicFactor": 0.9, "roughnessFactor": 0.35}}
STEEL = {"name": "chamber_steel", "pbrMetallicRoughness": {"baseColorFactor": [0.1, 0.1, 0.105, 1], "metallicFactor": 0.8, "roughnessFactor": 0.42}}

BEAD = {"name": "bead", "pbrMetallicRoughness": {"baseColorFactor": [0.9, 0.78, 0.5, 1], "metallicFactor": 0, "roughnessFactor": 0.45}, "emissiveFactor": [0.22, 0.17, 0.08]}


def turned(outline, x, z, sides=32):
    """A round body along the barrel: (ahead, radius) from the rear to the front. Returns places in the directions of the builders, normals and triangles."""
    places, normals, triangles = [], [], []
    for (y0, r0), (y1, r1) in zip(outline, outline[1:]):
        way = np.array([y1 - y0, r0 - r1]) / math.hypot(y1 - y0, r0 - r1)
        start = len(places)
        for i in range(sides + 1):
            c, s = math.cos(i * math.tau / sides), math.sin(i * math.tau / sides)
            for y, r in ((y0, r0), (y1, r1)):
                places.append((x + c * r, y, z + s * r))
                normals.append((c * way[0], way[1], s * way[0]))
        for i in range(sides):
            a = start + 2 * i
            triangles += [(a, a + 1, a + 3), (a, a + 3, a + 2)]
    return np.array(places), np.array(normals), np.array(triangles)


def add(document, binary, mesh, material, parts, uv=None):
    """New triangles as one more piece of a mesh. Their order is turned so that they look along their normals."""
    places = np.concatenate([part[0] for part in parts])
    normals = np.concatenate([part[1] for part in parts])
    count, triangles = 0, []
    for part in parts:
        triangles.append(part[2] + count)
        count += len(part[0])
    triangles = np.concatenate(triangles)
    # From the directions of the builders to those of the file.
    places, normals = (np.stack([rows[:, 0], rows[:, 2], -rows[:, 1]], axis=1) for rows in (places, normals))
    corners = places[triangles]
    wrong = np.einsum("ij,ij->i", np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), normals[triangles].sum(1)) < 0
    triangles[wrong] = triangles[wrong][:, ::-1]
    side = np.cross(normals, np.where(np.abs(normals[:, :1]) < 0.8, [[1.0, 0, 0]], [[0, 1.0, 0]]))
    side /= np.linalg.norm(side, axis=1, keepdims=True)
    uv = np.zeros((len(places), 2)) if uv is None else uv

    def store(values, kind, target, name):
        binary.extend(b"\0" * (-len(binary) % 4))
        document["bufferViews"].append({"buffer": 0, "byteOffset": len(binary), "byteLength": values.nbytes, "target": target})
        binary.extend(values.tobytes())
        entry = {"bufferView": len(document["bufferViews"]) - 1, "componentType": kind, "count": len(values) if name != "SCALAR" else int(values.size), "type": name}
        if name == "VEC3" and values is spots:
            entry.update(min=[float(v) for v in values.min(0)], max=[float(v) for v in values.max(0)])
        document["accessors"].append(entry)
        return len(document["accessors"]) - 1

    spots = places.astype(np.float32)
    attributes = {"POSITION": store(spots, 5126, 34962, "VEC3"), "NORMAL": store(normals.astype(np.float32), 5126, 34962, "VEC3"),
                  "TEXCOORD_0": store(uv.astype(np.float32), 5126, 34962, "VEC2"), "TANGENT": store(np.c_[side, np.ones(len(side))].astype(np.float32), 5126, 34962, "VEC4")}
    mesh["primitives"].append({"attributes": attributes, "indices": store(triangles.astype(np.uint16), 5123, 34963, "SCALAR"), "material": material})


def material(document, wanted):
    document["materials"].append(wanted)
    return len(document["materials"]) - 1


def part(document, name):
    return document["meshes"][next(node for node in document["nodes"] if node.get("name") == name)["mesh"]]


def keep(document, binary, primitive, chosen):
    values = _values(document, binary, primitive["indices"]).reshape(-1, 3)[chosen]
    binary.extend(b"\0" * (-len(binary) % 4))
    document["bufferViews"].append({"buffer": 0, "byteOffset": len(binary), "byteLength": values.nbytes, "target": 34963})
    binary.extend(values.tobytes())
    document["accessors"].append({**{k: v for k, v in document["accessors"][primitive["indices"]].items() if k not in ("min", "max", "byteOffset")}, "bufferView": len(document["bufferViews"]) - 1, "count": int(values.size)})
    primitive["indices"] = len(document["accessors"]) - 1


def launcher(document, binary):
    mesh = part(document, "cylinder")
    centers = [(UP * math.cos(a), AXIS + UP * math.sin(a)) for a in (i * math.pi / 3 + math.pi / 2 for i in range(6))]
    # The noses of the grenades that were part of the drum
    mesh["primitives"] = [one for one in mesh["primitives"] if document["materials"][one["material"]]["name"] not in ("brass", "yellow")]
    drum = mesh["primitives"][0]
    points = _values(document, binary, drum["attributes"]["POSITION"])
    places = np.stack([points[:, 0], -points[:, 2], points[:, 1]], axis=1)
    marks = _values(document, binary, drum["attributes"]["TEXCOORD_0"])
    corners = places[_values(document, binary, drum["indices"]).reshape(-1, 3).astype(int)]
    cap = np.abs(corners[:, :, 1] - REAR).max(1) < 3e-4
    # Everything in the old short holes at the front goes too, their walls and bottoms.
    hole = np.zeros(len(corners), bool)
    for x, z in centers:
        hole |= (np.hypot(corners[:, :, 0] - x, corners[:, :, 2] - z).max(1) < BORE + 3e-4) & (corners[:, :, 1].min(1) > 0.17)
    used = np.unique(_values(document, binary, drum["indices"]).reshape(-1, 3)[cap])
    fit, *_ = np.linalg.lstsq(np.c_[places[used][:, [0, 2]], np.ones(len(used))], marks[used], rcond=None)
    keep(document, binary, drum, ~(cap | hole))
    # The builder left out what the closed frame hides. A drum that swings out shows it, so these faces come from the piece beside, a sixth of a turn away.
    turn = np.array([[0.5, -math.sqrt(0.75)], [math.sqrt(0.75), 0.5]])
    left = corners[~(cap | hole)].copy()
    order = _values(document, binary, drum["indices"]).reshape(-1, 3).astype(int)
    left[:, :, [0, 2]] = (left[:, :, [0, 2]] - (0, AXIS)) @ turn.T + (0, AXIS)
    middles, known = left.mean(1), corners[~(cap | hole)].mean(1)
    angle = np.degrees(np.arctan2(middles[:, 2] - AXIS, middles[:, 0]))
    lost = (np.abs(angle - 90) < 28) & (cKDTree(known).query(middles)[0] > 1.5e-3)
    if lost.any():
        flat = left[lost].reshape(-1, 3)
        normals = _values(document, binary, drum["attributes"]["NORMAL"])[order[lost].reshape(-1)]
        normals = np.stack([normals[:, 0], -normals[:, 2], normals[:, 1]], axis=1)
        normals[:, [0, 2]] = normals[:, [0, 2]] @ turn.T
        add(document, binary, mesh, drum["material"], [(flat, normals, np.arange(len(flat)).reshape(-1, 3))], marks[order[lost].reshape(-1)])
        print("grenade_launcher:", int(lost.sum()), "faces that were missing")
    # The rear side with six holes
    ring = np.arange(96) * math.tau / 96
    outline = [np.c_[EDGE * np.cos(ring), AXIS + EDGE * np.sin(ring)]]
    wide = BORE + 0.0006
    outline += [np.c_[x + wide * np.cos(ring[::2]), z + wide * np.sin(ring[::2])] for x, z in centers]
    rings = np.concatenate(outline)
    flat = Delaunay(rings).simplices
    middle = rings[flat].mean(1)
    solid = np.all([np.hypot(middle[:, 0] - x, middle[:, 1] - z) > wide * 0.998 for x, z in centers], axis=0)
    rear = (np.c_[rings[:, 0], np.full(len(rings), REAR), rings[:, 1]], np.tile([0.0, -1.0, 0.0], (len(rings), 1)), flat[solid])
    add(document, binary, mesh, drum["material"], [rear], np.c_[rings, np.ones(len(rings))] @ fit)
    # Walls look inwards, so their outline runs from the front to the rear.
    walls = [turned([(FRONT, BORE), (REAR + 0.0008, BORE), (REAR, wide)], x, z) for x, z in centers]
    hub = turned([(REAR - 0.0012, 0.0), (REAR - 0.0012, 0.0095), (REAR, 0.0108)], 0, AXIS)
    add(document, binary, mesh, material(document, STEEL), [*walls, hub])


def drum_magazine(document, binary):
    mesh = part(document, "magazine")
    red, brass = [], []
    for z in (-0.0075, -0.0285):
        brass.append(turned([(0.0835, 0), (0.0835, 0.0106), (0.0848, 0.0106), (0.0848, 0.0099), (0.0985, 0.0099)], 0, z))
        red.append(turned([(0.0985, 0.0097), (0.1405, 0.0097), (0.1418, 0.0088), (0.1422, 0.0074), (0.1412, 0.0058), (0.1408, 0)], 0, z))
    add(document, binary, mesh, material(document, RED), red)
    add(document, binary, mesh, material(document, BRASS), brass)


def corners_of(document, binary, primitive):
    points = _values(document, binary, primitive["attributes"]["POSITION"])
    return np.stack([points[:, 0], -points[:, 2], points[:, 1]], axis=1)[_values(document, binary, primitive["indices"]).reshape(-1, 3).astype(int)]


def stock_ring(document, binary):
    mesh = part(document, "grenade_launcher")
    metal = next(one for one in mesh["primitives"] if document["materials"][one["material"]]["name"] == "metal")
    corners = corners_of(document, binary, metal)
    away = np.hypot(corners[:, :, 0], corners[:, :, 2] - TUBE)
    nut = (corners[:, :, 1].min(1) > -0.1084) & (corners[:, :, 1].max(1) < -0.1015) & (away.min(1) > 0.0131) & (away.max(1) < 0.0158)
    keep(document, binary, metal, ~nut)
    ring = turned([(-0.1125, 0.0133), (-0.1125, 0.0170), (-0.1117, 0.0180), (-0.1050, 0.0180), (-0.1042, 0.0170), (-0.1042, 0.0133)], 0, TUBE, 48)
    # One place of the picture that shows the tube, so that it has the same color.
    points = _values(document, binary, metal["attributes"]["POSITION"])
    place = _values(document, binary, metal["attributes"]["TEXCOORD_0"])[np.argmin(np.linalg.norm(points - (0, TUBE + 0.0134, 0.099), axis=1))]
    add(document, binary, mesh, material(document, {**document["materials"][metal["material"]], "name": "stock_ring"}), [ring], np.tile(place, (len(ring[0]), 1)))


def bead(document, binary):
    mesh = part(document, "shotgun_pump")
    mesh["primitives"] = [one for one in mesh["primitives"] if document["materials"][one["material"]]["name"] != "brass"]
    arc = [math.pi * i / 12 for i in range(13)]
    ball = turned([(0.5905 - 0.0031 * math.cos(a), 0.0031 * math.sin(a)) for a in arc], 0, 0.0692, 24)
    add(document, binary, mesh, material(document, BEAD), [ball])
    # A short foot stands on the ramp.
    foot = np.array([(x, y, z) for x in (-0.0012, 0.0012) for y in (0.5892, 0.5918) for z in (0.0648, 0.0675)])
    steel = next(one["material"] for one in mesh["primitives"] if document["materials"][one["material"]]["name"] == "steel")
    sides = [((0, 1, 3, 2), (-1, 0, 0)), ((4, 5, 7, 6), (1, 0, 0)), ((0, 1, 5, 4), (0, -1, 0)), ((2, 3, 7, 6), (0, 1, 0))]
    add(document, binary, mesh, steel, [(foot[list(four)], np.tile(np.array(way, float), (4, 1)), np.array([(0, 1, 2), (0, 2, 3)])) for four, way in sides])


# The material tells whether a model already has the change.
CHANGES = {"grenade_launcher": {"chamber_steel": launcher, "stock_ring": stock_ring}, "shotgun_auto": {"shell_red": drum_magazine}, "shotgun_pump": {"bead": bead}}


def main(names=tuple(CHANGES)):
    for name in names:
        path = os.path.join(FOLDER, name + ".glb")
        document, binary = _read(path)
        missing = [change for mark, change in CHANGES[name].items() if all(one["name"] != mark for one in document["materials"])]
        if not missing:
            print(name, "is already done")
            continue
        for change in missing:
            change(document, binary)
        _drop_unused(document, binary)
        document["buffers"][0]["byteLength"] = len(binary) + (-len(binary) % 4)
        _write(path, document, binary)
        print(name, "done", os.path.getsize(path))


if __name__ == "__main__":
    main()
