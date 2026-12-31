"""Cuts the finished model of a map into smaller parts. Nothing looks different, but the engine leaves out what is not in view.

Usage: python3 tools/assets/cells.py mods/base MAP ...
Run it after every new build of such a map. A second run changes nothing. Parts whose name ends with "_shade" never see the sun or the
moon, something else always lies between. So their shadow would only fall where there is one already, and the game leaves it out.
Parts that end with "_roof" are sheets of a roof, whose shadow the game draws from a bit higher up, see ModAssets.LiftShadow.
"""
import functools
import json
import math
import os
import struct
import sys

import numpy as np

# Size of the cells in meters: along x, along z
MAPS = {"flugzeughalle": (12.0, 11.0)}

# Sheets of this material above this height in meters are the roof.
ROOF, ROOF_HEIGHT = "base:cladding", 9.0

# The game takes these apart by itself and wants to find them in one piece.
WHOLE = {"pane", "window", "clear", "decals", "markings", "wear", "scars", "wire", "water", "far"}
# Lets light through
OPEN = WHOLE - {"far"} | {"lamp", "led", "glow", "monitor", "daylight", "leaves", "fronds", "weeds"}
# Things that sway or are smaller than this stay in one piece
SOFT, LARGE = {"cloth"}, 6.0
# Triangles with a longer edge or a larger area in meters keep their shadow in any case.
LONGEST, LARGEST, SPACING, SUN_RADIUS = 0.8, 0.06, 0.05, 0.012
MOON_HEIGHT = 48  # as in NightLight.cs
KINDS = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
POINTS = np.array([(1, 1, 1), (4, 1, 1), (1, 4, 1), (1, 1, 4), (10, 1, 1), (1, 10, 1), (1, 1, 10), (5, 5, 1), (1, 5, 5), (5, 1, 5)], float)
POINTS /= POINTS.sum(1, keepdims=True)


def accessor(document, body, number):
    entry = document["accessors"][number]
    view = document["bufferViews"][entry["bufferView"]]
    kind, wide = np.dtype(KINDS[entry["componentType"]]), WIDTHS[entry["type"]]
    start = view.get("byteOffset", 0) + entry.get("byteOffset", 0)
    return np.ndarray((entry["count"], wide), kind, body, start, (view.get("byteStride", kind.itemsize * wide), kind.itemsize)).copy()


def lights(light):
    """Directions to the sun and to the moon."""
    night = light.get("night", {})
    for height, yaw in ((light["sunHeight"], light["sunYaw"]), (night.get("moonHeight", MOON_HEIGHT), night.get("moonYaw", light["sunYaw"]))):
        height, yaw = math.radians(height), math.radians(yaw)
        yield np.array((math.cos(height) * math.sin(yaw), math.sin(height), math.cos(height) * math.cos(yaw)))


def pieces_of(positions, faces):
    """Number of the connected piece for every triangle. Corners at the same place belong together."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    _, same = np.unique(np.round(positions, 4), axis=0, return_inverse=True)
    corners = same.reshape(-1)[faces]
    ends = np.concatenate([corners[:, [0, 1]], corners[:, [1, 2]]])
    count = corners.max() + 1
    return connected_components(coo_matrix((np.ones(len(ends)), (ends[:, 0], ends[:, 1])), (count, count)), False)[1][corners[:, 0]]


@functools.lru_cache(None)
def grid(steps):
    """Points all over a triangle, a bit inside of its edges."""
    a, b = np.meshgrid(np.arange(steps + 1), np.arange(steps + 1), indexing="ij")
    inside = a + b <= steps
    a, b = a[inside] / steps, b[inside] / steps
    return np.column_stack([a, b, 1 - a - b]) * 0.96 + 0.04 / 3


def reaches(tree, points, way):
    from mathutils import Vector
    ray = Vector(way)
    return any(tree.ray_cast(Vector(point), ray, 200.0)[0] is None for point in points + way * 0.03)


def lit(parts, breaches, ways):
    """For every triangle whether light of the sky could reach it."""
    import bpy  # noqa: F401  (makes mathutils available)
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree
    results = [np.zeros(len(part["faces"]), bool) for part in parts]
    for way in ways:
        blockers = []
        for part in parts:
            corners = part["attributes"]["POSITION"][part["faces"]].astype(float)
            if part["name"] in OPEN:
                continue
            # The engine draws only the front of most things, also for shadows.
            facing = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]) @ way > 0
            if part["double"]:
                facing[:] = True
            for low, high in breaches:
                facing &= ~((corners.max(1) > low - 0.3) & (corners.min(1) < high + 0.3)).all(1)
            blockers.append(corners[facing])
        blockers = np.concatenate(blockers)
        tree = BVHTree.FromPolygons(blockers.reshape(-1, 3).tolist(), np.arange(len(blockers) * 3).reshape(-1, 3).tolist())
        # The sun is a disc and not a point.
        side = np.cross(way, (0, 0, 1))
        side /= np.linalg.norm(side)
        rim = [way + (side * math.cos(turn) + np.cross(way, side) * math.sin(turn)) * SUN_RADIUS for turn in np.arange(4) * math.pi / 2]
        for part, seen in zip(parts, results):
            corners = part["attributes"]["POSITION"][part["faces"]].astype(float)
            longest = np.linalg.norm(corners - np.roll(corners, 1, 1), axis=2).max(1)
            area = np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=1) / 2
            # A spot of sun on a large surface is easily missed, and there are only few of those.
            seen |= (longest > LONGEST) | (area > LARGEST)
            for i in np.flatnonzero(~seen):
                points = grid(max(math.ceil(longest[i] / SPACING), 2)) @ corners[i]
                seen[i] = reaches(tree, points, way) or any(reaches(tree, POINTS @ corners[i], other) for other in rim)
    return results


def cut(folder, name):
    with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
        plan = json.load(file)
    path = os.path.join(folder, plan["model"])
    with open(path, "rb") as file:
        data = file.read()
    size = struct.unpack("<I", data[12:16])[0]
    document, body = json.loads(data[20:20 + size]), data[28 + size:]
    if any(node["name"].startswith("cell_") for node in document["nodes"]):
        print(name, "is cut already")
        return
    parts = []
    for node in document["nodes"]:
        assert not {"rotation", "matrix", "scale", "translation", "children"} & set(node), "maps have no turned parts"
        for part in document["meshes"][node["mesh"]]["primitives"]:
            material = document["materials"][part["material"]]
            attributes = {key: accessor(document, body, number) for key, number in part["attributes"].items()}
            parts.append({
                "node": node["name"], "material": part["material"], "name": material["name"], "double": material.get("doubleSided", False), "attributes": attributes,
                "formats": {key: {k: document["accessors"][number][k] for k in ("componentType", "type", "normalized") if k in document["accessors"][number]} for key, number in part["attributes"].items()},
                "faces": accessor(document, body, part["indices"]).astype(np.int64).reshape(-1, 3),
            })
    breaches = [(np.array(b["center"]) - np.array(b["size"]) / 2, np.array(b["center"]) + np.array(b["size"]) / 2) for b in plan.get("breaches", [])]
    seen = lit(parts, breaches, list(lights(plan["light"])))
    wide, deep = MAPS[name]
    groups = {}
    for part, bright in zip(parts, seen):
        if part["node"] == "far":
            groups[("far", part["material"])] = [(part, part["faces"])]
            continue
        corners = part["attributes"]["POSITION"][part["faces"]].astype(float)
        middle = corners.mean(1)[:, [0, 2]]
        if part["name"] in WHOLE:
            middle[:] = corners.reshape(-1, 3)[:, [0, 2]].mean(0)
            bright = np.ones(len(bright), bool)
        else:
            pieces = pieces_of(part["attributes"]["POSITION"], part["faces"])
            count = pieces.max() + 1
            low, high = np.full((count, 3), np.inf), np.full((count, 3), -np.inf)
            np.minimum.at(low, pieces, corners.min(1))
            np.maximum.at(high, pieces, corners.max(1))
            small = (np.ptp([low, high], axis=0).max(1) < LARGE) | (part["name"] in SOFT)
            middle = np.where(small[pieces][:, None], ((low + high) / 2)[:, [0, 2]][pieces], middle)
            if part["name"] in SOFT:
                bright = np.bincount(pieces, bright, count)[pieces] > 0
        up = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
        roof = bright & (part["name"] == ROOF) & (corners[:, :, 1].min(1) > ROOF_HEIGHT) & (up[:, 1] > 0.7 * np.linalg.norm(up, axis=1))
        kinds = np.where(roof, 2, bright)
        cells = np.floor(middle / (wide, deep) + 0.5).astype(int)
        for cell in np.unique(np.column_stack([cells, kinds]), axis=0):
            chosen = (np.column_stack([cells, kinds]) == cell).all(1)
            title = f"cell_{cell[0]}_{cell[1]}" + ("_shade", "", "_roof")[cell[2]]
            groups.setdefault((title, part["material"]), []).append((part, part["faces"][chosen]))
    write(path, document, body, groups)
    total = sum(len(part["faces"]) for part in parts)
    dark = sum(len(faces) for (title, _), entries in groups.items() if title.endswith("_shade") for _, faces in entries)
    print(name, len({title for title, _ in groups}), "parts,", len(groups), "surfaces,", total, "triangles,", dark, "of them without a shadow")


def write(path, document, body, groups):
    chunks, views, accessors, meshes, offset = [], [], [], {}, 0

    def store(values, form, target):
        nonlocal offset
        values = np.ascontiguousarray(values)
        stride = values.itemsize * values.shape[1]
        if stride % 4 and target == 34962:
            padded = np.zeros((len(values), (stride + 3) // 4 * 4), np.uint8)
            padded[:, :stride] = values.view(np.uint8).reshape(len(values), stride)
            raw = padded.tobytes()
        else:
            raw = values.tobytes()
        view = {"target": target, "buffer": 0, "byteOffset": offset, "byteLength": len(raw)}
        if stride % 4 and target == 34962:
            view["byteStride"] = (stride + 3) // 4 * 4
        views.append(view)
        accessors.append({**form, "count": len(values), "bufferView": len(views) - 1, "min": values.min(0).tolist(), "max": values.max(0).tolist()})
        raw += b"\0" * (-len(raw) % 4)
        chunks.append(raw)
        offset += len(raw)
        return len(accessors) - 1

    for (title, material), entries in sorted(groups.items(), key=lambda entry: entry[0]):
        # One surface for each material, however many old parts it comes from
        keys = entries[0][0]["attributes"].keys()
        assert all(part["attributes"].keys() == keys for part, _ in entries)
        columns, faces, start = {key: [] for key in keys}, [], 0
        for part, chosen in entries:
            used, numbers = np.unique(chosen, return_inverse=True)
            for key in keys:
                columns[key].append(part["attributes"][key][used])
            faces.append(numbers.reshape(-1, 3) + start)
            start += len(used)
        form = entries[0][0]["formats"]
        attributes = {key: store(np.concatenate(columns[key]), form[key], 34962) for key in keys}
        faces = np.concatenate(faces).reshape(-1, 1)
        wide = np.uint16 if start < 65536 else np.uint32
        indices = store(faces.astype(wide), {"componentType": 5123 if wide is np.uint16 else 5125, "type": "SCALAR"}, 34963)
        meshes.setdefault(title, []).append({"attributes": attributes, "material": material, "indices": indices})
    for image in document.get("images", []):
        if "bufferView" in image:
            view = document["bufferViews"][image["bufferView"]]
            raw = body[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]]
            views.append({"buffer": 0, "byteOffset": offset, "byteLength": len(raw)})
            image["bufferView"] = len(views) - 1
            raw += b"\0" * (-len(raw) % 4)
            chunks.append(raw)
            offset += len(raw)
    document["nodes"] = [{"name": title, "mesh": i} for i, title in enumerate(meshes)]
    document["scenes"] = [{**document["scenes"][0], "nodes": list(range(len(meshes)))}]
    document["meshes"] = [{"name": title, "primitives": primitives} for title, primitives in meshes.items()]
    document["accessors"], document["bufferViews"], document["buffers"] = accessors, views, [{"byteLength": offset}]
    text = json.dumps(document, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    whole = b"".join(chunks)
    with open(path, "wb") as file:
        file.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(whole)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(whole), b"BIN\0") + whole)


def main():
    for name in sys.argv[2:] or MAPS:
        cut(sys.argv[1], name)


if __name__ == "__main__":
    main()
