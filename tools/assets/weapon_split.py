"""Separates the moving parts of finished weapon models into nodes of their own: magazine, bolt, pump, lever, barrels, cylinder, round.

Usage: python weapon_split.py <model.glb> ...
weapons.py calls it after every export. It only sorts triangles into other meshes, so textures and shapes stay as they are.
Also adds the empty object "sight" where the eye looks through while aiming. A second run changes nothing, except with --again: then
pieces that were forgotten in the first run go to their parts, for example after a box has become larger.

The parts are found by their place: a piece belongs to one if it lies completely inside of the box.
Boxes are (x0, x1, y0, y1, z0, z1) as in the builders: +Y to the muzzle, +Z up, in meters.
"""
import json
import os
import struct
import sys

import numpy as np

KNOB = 0.0065


def _knob(y, z, x, side=1, length=0.034):
    """Box around a charging_knob with the same numbers."""
    ends = sorted((side * (x - 0.0045), side * (x + length)))
    return (*ends, y - KNOB, y + KNOB, z - KNOB, z + KNOB)


def _magazine(y0, y1, low, top, below, width=0.0185):
    return {"box": (-width, width, y0, y1, low, top), "below": below}


def _slide(y0, y1, low=0.0318, axis=0.0475):
    """Everything of a pistol above the frame, except for the barrel and its chamber."""
    return {"box": (-0.0165, 0.0165, y0 - 0.004, y1 + 0.001, low, 0.08), "without": [(-0.0165, 0.0165, y1 - 0.031, 0.3, axis - 0.009, axis + 0.009), (-0.0165, 0.0165, 0.004, 0.0505, 0.0445, 0.08), (-0.03, 0.03, -0.07, -0.035, 0.02, 0.0325)]}


def _foot(drop=0.0, extra=0.0):
    return {"box": (-0.0185, 0.0185, -0.075 - extra, 0.012, -0.2, -0.0745), "below": -0.079, "without": [], "also": (-0.0115, 0.0115, -0.075, 0.0165, -0.2, 0.0195)}


# name: ({part: what}, eye point (y, z) of the sights or None)
MODELS = {
    "pistol_standard": ({"bolt": _slide(-0.058, 0.128), "magazine": _foot()}, (-0.043, 0.0676)),
    "pistol_burst": ({"bolt": _slide(-0.06, 0.112), "magazine": _foot()}, (-0.045, 0.0682)),
    "pistol_silenced": ({"bolt": _slide(-0.056, 0.112), "magazine": _foot()}, (-0.041, 0.072)),
    "pistol_auto": ({"bolt": _slide(-0.061, 0.124), "magazine": _foot()}, (-0.046, 0.0686)),
    "pistol_dual": ({"bolt": _slide(-0.05, 0.137), "magazine": _foot()}, None),
    "pistol_revolver": ({"cylinder": {"box": (-0.0225, 0.0225, -0.0255, 0.0425, 0.0195, 0.0655), "without": [(-0.004, 0.004, -0.04, 0.06, 0.038, 0.047)]}}, (-0.0215, 0.0845)),
    "shotgun_pump": ({"pump": {"box": (-0.03, 0.03, 0.1, 0.392, -0.004, 0.0405), "without": [(-0.03, 0.03, 0.1, 0.12, 0, 0.08)]}}, (0.03, 0.0725)),
    "shotgun_sawed": ({"barrels": {"box": (-0.03, 0.03, 0.0125, 0.29, 0.012, 0.075), "without": [(-0.03, 0.03, 0.0, 0.0625, 0.0, 0.0505)]}}, (-0.02, 0.0712)),
    "shotgun_semi": ({"bolt": {"box": (0.008, 0.045, 0.054, 0.07, 0.046, 0.061)}}, (0.015, 0.1033)),
    "shotgun_auto": ({"bolt": {"box": _knob(0.082, 0.0715, 0.018, -1)}, "magazine": {"box": (-0.07, 0.07, 0.074, 0.154, -0.15, 0.0085)}}, (-0.098, 0.108)),
    "smg_compact": ({"bolt": {"box": _knob(0.108, 0.0625, 0.0135, -1)}, "magazine": _magazine(0.06, 0.16, -0.22, 0.012, -0.022)}, (0.004, 0.1063)),
    "smg_cheap": ({"bolt": {"box": (-0.0095, 0.0095, 0.053, 0.0725, 0.072, 0.092)}, "magazine": {"box": (-0.0135, 0.0135, -0.06, 0.03, -0.22, 0.02), "below": -0.05, "without": [(-0.01, 0.01, -0.045, -0.031, -0.097, -0.07)]}}, (-0.1057, 0.0958)),
    "smg_fast": ({"magazine": _magazine(-0.055, 0.012, -0.23, -0.055, -0.09)}, (-0.012, 0.1103)),
    "smg_silenced": ({"bolt": {"box": _knob(0.0725, 0.0625, 0.0135, -1)}, "magazine": {"box": (-0.0138, 0.0138, -0.07, 0.03, -0.21, 0.02), "below": -0.05}}, (0.002, 0.108)),
    "smg_large": ({"bolt": {"box": _knob(0.008, 0.0605, 0.0125)}, "magazine": {"box": (-0.034, 0.034, 0.06, 0.336, -0.04, 0.0268), "without": [(-0.03, 0.03, 0.06, 0.33, 0.019, 0.03)]}}, (-0.088, 0.092)),
    "smg_piercing": ({"magazine": _magazine(0.055, 0.14, -0.22, 0.012, -0.021)}, (0.002, 0.1143)),
    "rifle_allround": ({"magazine": _magazine(0.075, 0.18, -0.2, 0.012, -0.024)}, (-0.0745, 0.122)),
    # Built by weapons_wood_rifles.py. The catch of the magazine and the trigger guard stay at the rifle.
    "rifle_heavy": ({"bolt": {"box": (0.0, 0.06, 0.09, 0.21, 0.04, 0.08)}, "magazine": {"box": (-0.02, 0.02, 0.09, 0.26, -0.17, 0.03), "below": -0.02}}, (0.194, 0.0965)),
    "rifle_heavy_scoped": ({"bolt": {"box": (0.0, 0.06, 0.09, 0.21, 0.04, 0.08)}, "magazine": {"box": (-0.02, 0.02, 0.09, 0.26, -0.17, 0.03), "below": -0.02}}, (-0.095, 0.1225)),
    "rifle_budget": ({"bolt": {"box": (0.0, 0.06, 0.09, 0.21, 0.04, 0.08)}, "magazine": {"box": (-0.0165, 0.0165, 0.082, 0.27, -0.2, 0.034), "below": -0.028, "without": [(-0.01, 0.01, 0.078, 0.095, -0.034, 0.004)]}}, (-0.0315, 0.1085)),
    "rifle_budget_b": ({"magazine": _magazine(-0.215, -0.12, -0.19, -0.015, -0.045)}, (-0.0864, 0.1445)),
    "rifle_burst": ({"magazine": _magazine(0.075, 0.16, -0.17, 0.012, -0.021)}, (0.022, 0.1173)),
    "rifle_silenced": ({"magazine": _magazine(0.075, 0.18, -0.2, 0.012, -0.024)}, (-0.0745, 0.122)),
    "rifle_scoped": ({"bolt": {"box": _knob(0.075, 0.0665, 0.0135, -1)}, "magazine": _magazine(0.075, 0.17, -0.15, 0.016, -0.001)}, (-0.115, 0.1165)),
    "sniper_light": ({"bolt": {"box": (-0.012, 0.07, -0.11, 0.002, 0.005, 0.07), "without": [(0.0, 0.03, -0.09, -0.06, 0.058, 0.07)]}, "magazine": {"box": (-0.0135, 0.0135, 0.03, 0.102, -0.035, 0.011), "below": -0.0045}}, (-0.128, 0.1055)),
    "sniper_heavy": ({"bolt": {"box": (-0.014, 0.08, -0.14, -0.004, -0.003, 0.0705), "without": [(0.015, 0.03, -0.05, -0.04, 0.03, 0.045)]}, "magazine": _magazine(0.058, 0.144, -0.11, -0.006, -0.019)}, (-0.142, 0.1225)),
    "sniper_auto": ({"bolt": {"box": _knob(0.092, 0.0685, 0.0145, -1)}, "magazine": _magazine(0.07, 0.18, -0.17, 0.008, -0.018)}, (-0.138, 0.127)),
    "sniper_auto_b": ({"bolt": {"box": _knob(0.092, 0.0685, 0.0145, -1)}, "magazine": _magazine(0.07, 0.18, -0.16, 0.008, -0.018)}, (-0.132, 0.1295)),
    "sniper_lever": ({"lever": {"box": (-0.0062, 0.0062, -0.125, 0.07, -0.09, 0.0125), "without": [(-0.005, 0.005, 0.012, 0.03, -0.02, 0.013)]}}, (-0.104, 0.1085)),
    "mg_light": ({"bolt": {"box": _knob(0.042, 0.0695, 0.0155)}, "magazine": {"box": (-0.07, 0.07, 0.076, 0.146, -0.164, 0.0145), "without": [(-0.01, 0.01, 0.07, 0.081, -0.02, 0.013)]}}, (-0.092, 0.106)),
    "mg_medium": ({"cover": {"box": (-0.0275, 0.0275, -0.0945, 0.1475, 0.0755, 0.14), "without": [(-0.03, 0.03, 0.147, 0.17, 0.07, 0.09)]}, "bolt": {"box": _knob(0.102, 0.0285, 0.0195, 1, 0.04)}, "magazine": {"box": (-0.07, 0.03, 0.024, 0.202, -0.135, 0.072), "without": [(-0.0138, 0.03, 0.02, 0.17, -0.01, 0.08), (-0.028, 0.03, 0.02, 0.17, 0.0036, 0.0535), (-0.0265, 0.0265, 0.02, 0.17, 0.0575, 0.0595)]}}, (-0.043, 0.1265)),
    "mg_heavy": ({"magazine": {"box": (-0.142, -0.022, -0.17, 0.045, -0.145, 0.043), "without": [(-0.05, -0.02, -0.12, 0.03, -0.008, 0.0125)]}, "spinning": {"box": (-0.046, 0.046, 0.0995, 0.67, -0.0115, 0.0815)}}, None),
    "crossbow": ({"round": {"box": (-0.013, 0.013, -0.02, 0.4, 0.0505, 0.075), "without": [(-0.013, 0.013, -0.025, 0.035, 0.0625, 0.076)]}}, (-0.142, 0.1155)),
    "grenade_launcher": ({"cylinder": {"box": (-0.0535, 0.0535, 0.04, 0.195, -0.03, 0.078)}}, (0.082, 0.1228)),
    "flamethrower": ({"magazine": {"box": (-0.07, 0.07, 0.07, 0.2525, -0.083, -0.0118)}}, (-0.085, 0.086)),
    "taser": ({"magazine": {"box": (-0.0205, 0.0205, 0.082, 0.127, 0.024, 0.061)}}, (-0.0315, 0.0741)),
    "confetti_cannon": ({}, (-0.02, 0.118)),
    "paint_gun": ({}, (0.0, 0.176)),
    "cable_whip": ({"loose": {"box": (-0.03, 0.03, 0.232, 0.262, -0.36, 0.02)}}, None),
    "potato_launcher": ({}, (0.02, 0.114)),
}

COMPONENTS = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def _read(path):
    with open(path, "rb") as file:
        data = file.read()
    size = struct.unpack("<I", data[12:16])[0]
    start = 20 + size
    return json.loads(data[20:start]), bytearray(data[start + 8:start + 8 + struct.unpack("<I", data[start:start + 4])[0]])


def _write(path, document, binary):
    text = json.dumps(document, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    binary += b"\0" * (-len(binary) % 4)
    with open(path, "wb") as file:
        file.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(binary)))
        file.write(struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(binary), b"BIN\0") + binary)


def _values(document, binary, index):
    accessor = document["accessors"][index]
    view = document["bufferViews"][accessor["bufferView"]]
    kind, width = COMPONENTS[accessor["componentType"]], WIDTH[accessor["type"]]
    start = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
    return np.frombuffer(bytes(binary[start:start + accessor["count"] * width * kind().itemsize]), kind).reshape(-1, width)


def _pieces(points, triangles):
    """Number of the connected piece of every triangle. Corners at the same place count as one."""
    _, corner = np.unique(np.round(points * 2e5).astype(np.int64), axis=0, return_inverse=True)
    corner = corner.reshape(-1)
    root = np.arange(corner.max() + 1)

    def find(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i

    for a, b, c in corner[triangles]:
        ra, rb, rc = find(a), find(b), find(c)
        root[rb] = ra
        root[find(rc)] = ra
    return np.array([find(corner[t[0]]) for t in triangles])


def _inside(low, high, box):
    return all(box[2 * i] <= low[i] and high[i] <= box[2 * i + 1] for i in range(3))


def split(path, report=print, again=False):
    name = os.path.splitext(os.path.basename(path))[0]
    if name not in MODELS:
        return
    parts, eye = MODELS[name]
    document, binary = _read(path)
    nodes = document["nodes"]
    body = next(node for node in nodes if node.get("name") == name)
    changed = _drop_leftovers(document, body)
    nodes = document["nodes"]
    known = {node.get("name") for node in nodes}
    if eye is not None and "sight" not in known:
        nodes.append({"name": "sight", "translation": [0, eye[1], -eye[0]]})
        body.setdefault("children", []).append(len(nodes) - 1)
        changed = True
    if parts and (not known & set(parts) or again):
        _split_mesh(document, binary, body, parts, name, report)
        changed = True
    if changed:
        _drop_unused(document, binary)
        document["buffers"][0]["byteLength"] = len(binary) + (-len(binary) % 4)
        _write(path, document, binary)


def _drop_leftovers(document, body):
    """Shapes that a builder made but did not use are exported next to the weapon. They would hang in the air as soon as a part moves away."""
    nodes, roots = document["nodes"], document["scenes"][0]["nodes"]
    left = [i for i in roots if "mesh" in nodes[i] and nodes[i] is not body]
    if not left:
        return False
    meshes = {nodes[i]["mesh"] for i in left}
    place = {old: new for new, old in enumerate(i for i in range(len(nodes)) if i not in left)}
    mesh = {old: new for new, old in enumerate(i for i in range(len(document["meshes"])) if i not in meshes)}
    document["scenes"][0]["nodes"] = [place[i] for i in roots if i in place]
    document["nodes"] = kept = [nodes[i] for i in place]
    document["meshes"] = [document["meshes"][i] for i in mesh]
    for node in kept:
        if "mesh" in node:
            node["mesh"] = mesh[node["mesh"]]
        if "children" in node:
            node["children"] = [place[i] for i in node["children"]]
    return True


def _split_mesh(document, binary, body, parts, name, report):
    mesh = document["meshes"][body["mesh"]]
    primitives = mesh["primitives"]
    offsets, points, triangles = [], [], []
    count = 0
    for primitive in primitives:
        corners = _values(document, binary, primitive["attributes"]["POSITION"])
        offsets.append(count)
        points.append(corners)
        triangles.append(_values(document, binary, primitive["indices"]).reshape(-1, 3).astype(np.int64) + count)
        count += len(corners)
    points = np.concatenate(points)
    # Back to the directions of the builders
    places = np.stack([points[:, 0], -points[:, 2], points[:, 1]], axis=1)
    sizes = [len(t) for t in triangles]
    triangles = np.concatenate(triangles)
    piece = _pieces(points, triangles)
    owner = np.full(len(triangles), -1)
    names = list(parts)
    for number in np.unique(piece):
        mine = piece == number
        used = places[np.unique(triangles[mine])]
        low, high = used.min(0), used.max(0)
        if name == "pistol_dual" and high[0] < -0.17:
            low, high = low + (0.34, 0, 0), high + (0.34, 0, 0)
        for index, part in enumerate(names):
            what = parts[part]
            if "also" in what and _inside(low, high, what["also"]) or _inside(low, high, what["box"]) and (low[2] + high[2]) / 2 < what.get("below", 9) and not any(_inside(low, high, box) for box in what.get("without", [])):
                owner[mine] = index
                break
    first = np.concatenate([[0], np.cumsum(sizes)])

    def indices(selected, start):
        small = selected.max() - start < 65535
        values = (selected - start).astype(np.uint16 if small else np.uint32)
        binary.extend(b"\0" * (-len(binary) % 4))
        document["bufferViews"].append({"buffer": 0, "byteOffset": len(binary), "byteLength": values.nbytes, "target": 34963})
        binary.extend(values.tobytes())
        document["accessors"].append({"bufferView": len(document["bufferViews"]) - 1, "componentType": 5123 if small else 5125, "count": int(values.size), "type": "SCALAR"})
        return len(document["accessors"]) - 1

    def corners(attributes, start, selected):
        """Own copies of only the used corners. Shared ones would make the bounding box of every part as large as the weapon."""
        used, order = np.unique(selected - start, return_inverse=True)
        result = {}
        for key, accessor in attributes.items():
            values = _values(document, binary, accessor)[used]
            binary.extend(b"\0" * (-len(binary) % 4))
            document["bufferViews"].append({"buffer": 0, "byteOffset": len(binary), "byteLength": values.nbytes, "target": 34962})
            binary.extend(values.tobytes())
            copy = {k: v for k, v in document["accessors"][accessor].items() if k not in ("bufferView", "byteOffset", "count", "min", "max")}
            copy.update(bufferView=len(document["bufferViews"]) - 1, count=len(values))
            if key == "POSITION":
                copy.update(min=[float(v) for v in values.min(0)], max=[float(v) for v in values.max(0)])
            document["accessors"].append(copy)
            result[key] = len(document["accessors"]) - 1
        return result, order.reshape(-1)

    found = []
    for index in [*range(len(names)), -1]:
        result = []
        for i, primitive in enumerate(primitives):
            selected = triangles[first[i]:first[i + 1]][owner[first[i]:first[i + 1]] == index]
            if len(selected):
                attributes, order = corners(primitive["attributes"], offsets[i], selected)
                result.append({**primitive, "attributes": attributes, "indices": indices(order, 0)})
        if index >= 0:
            node = next((node for node in document["nodes"] if node.get("name") == names[index]), None)
            if node is not None:
                document["meshes"][node["mesh"]]["primitives"].extend(result)
                found.append(f"{names[index]} {int((owner == index).sum())} more triangles")
                continue
            if not result:
                raise ValueError(f"{name}: nothing found for {names[index]}")
            document["meshes"].append({"name": f"{name}_{names[index]}", "primitives": result})
            document["nodes"].append({"name": names[index], "mesh": len(document["meshes"]) - 1})
            body.setdefault("children", []).append(len(document["nodes"]) - 1)
            inside = places[np.unique(triangles[owner == index])]
            found.append(f"{names[index]} {int((owner == index).sum())} triangles {np.round(inside.min(0), 3).tolist()} {np.round(inside.max(0), 3).tolist()}")
        else:
            mesh["primitives"] = result
    _drop_unused(document, binary)
    report(f"{name}: {'; '.join(found)}; rest {int((owner == -1).sum())}")


def _drop_unused(document, binary):
    """The old corners are not needed any more."""
    used = sorted({a for mesh in document["meshes"] for p in mesh["primitives"] for a in [p["indices"], *p["attributes"].values()]})
    accessor = {old: new for new, old in enumerate(used)}
    for mesh in document["meshes"]:
        for primitive in mesh["primitives"]:
            primitive["indices"] = accessor[primitive["indices"]]
            primitive["attributes"] = {key: accessor[value] for key, value in primitive["attributes"].items()}
    document["accessors"] = [document["accessors"][i] for i in used]
    views = sorted({a["bufferView"] for a in document["accessors"]} | {i["bufferView"] for i in document.get("images", []) if "bufferView" in i})
    place = {old: new for new, old in enumerate(views)}
    result = bytearray()
    kept = []
    for old in views:
        view = dict(document["bufferViews"][old])
        start = view.get("byteOffset", 0)
        result.extend(b"\0" * (-len(result) % 4))
        view["byteOffset"] = len(result)
        result.extend(binary[start:start + view["byteLength"]])
        kept.append(view)
    document["bufferViews"] = kept
    for item in [*document["accessors"], *document.get("images", [])]:
        if "bufferView" in item:
            item["bufferView"] = place[item["bufferView"]]
    binary[:] = result


if __name__ == "__main__":
    for file in sys.argv[1:]:
        if file != "--again":
            split(file, again="--again" in sys.argv)
