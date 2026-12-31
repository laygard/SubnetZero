"""Writes the list of large things that can be pushed over ("things") into the map files: free standing crates and parasols.

Usage: python3 things.py [map ...]      without names: all maps

Vehicles and construction fences need no entry, the game finds them on its own. The model of a map stays as it is: the game cuts
everything that lies inside of the bounds of a thing out of it when it loads the map. So a crate only counts if the model really
shows a closed box there, and nothing else in the same place. Run it again after a map was built anew.
"""
import collections
import json
import pathlib
import struct
import sys

import numpy as np

MAPS = pathlib.Path(__file__).resolve().parents[2] / "mods" / "base" / "maps"
KINDS = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}
WIDTH = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
LEAST, MOST = 0.65, 3.3
# Workbenches and the like, which have the material of a crate but are fastened furniture.
FURNITURE = {("power_plant", 1.7, 0.45, 6.95), ("wadi", 10, 0.45, -5.95)}
PARASOLS = {"freibad": (2.61, 0.36, 2.61)}


def triangles(path):
    """All triangles of a model as (material, n x 3 x 3)."""
    data = path.read_bytes()
    length = struct.unpack("<I", data[12:16])[0]
    model, binary = json.loads(data[20:20 + length]), data[28 + length:]

    def read(number):
        accessor = model["accessors"][number]
        view = model["bufferViews"][accessor["bufferView"]]
        kind, width = np.dtype(KINDS[accessor["componentType"]]), WIDTH[accessor["type"]]
        start, stride = view.get("byteOffset", 0) + accessor.get("byteOffset", 0), view.get("byteStride", 0) or kind.itemsize * width
        rows = np.arange(accessor["count"])[:, None] * stride + np.arange(kind.itemsize * width)[None] + start
        values = np.frombuffer(binary, np.uint8)[rows].copy().view(kind)
        return values / np.iinfo(kind).max if accessor.get("normalized") else values

    for mesh in model["meshes"]:
        for part in mesh["primitives"]:
            points = read(part["attributes"]["POSITION"]).astype(float)
            yield model["materials"][part["material"]]["name"].removeprefix("base:"), points[read(part["indices"]).ravel().astype(int).reshape(-1, 3)]


def crates(name, boxes, model):
    parts = [(material, points, points.min(1), points.max(1)) for material, points in model]
    for box in boxes:
        size, center = np.array(box["size"], float), np.array(box["center"], float)
        if box["material"] != "base:crate" or size.min() < LEAST or size.max() > MOST or (name, *box["center"]) in FURNITURE:
            continue

        low, high = center - size / 2 - [0.07, 0.012, 0.07], center + size / 2 + 0.07
        count, area = collections.Counter(), np.zeros(6)
        for material, points, least, most in parts:
            inside = points[(least >= low).all(1) & (most <= high).all(1) & (least < high - 0.08).all(1) & (most > low + [0.08, 0.022, 0.08]).all(1)]
            if len(inside) and material not in ("fronds", "decals", "leaves"):
                count[material] += len(inside)
                normal = np.cross(inside[:, 1] - inside[:, 0], inside[:, 2] - inside[:, 0]) / 2
                area[0::2] += np.maximum(normal, 0).sum(0)
                area[1::2] += np.maximum(-normal, 0).sum(0)
        faces = np.repeat([size[1] * size[2], size[0] * size[2], size[0] * size[1]], 2)
        cover = area / faces
        sides = cover[[0, 1, 4, 5]]
        closed = np.minimum(sides, 1).sum()
        if cover[2] < 0.25 or closed < 2 or (closed < 2.4 and count["crate"] < 150):
            continue  # a table, a market stall or something the model does not show
        metal, soft = count["metal"] > 3 * count["crate"], count["cloth"] > count["crate"]
        yield {"kind": "crate", "center": box["center"], "size": box["size"], "material": "metal" if metal else "plant" if soft else "wood"}


def parasols(name, boxes):
    for box in boxes:
        if name in PARASOLS and tuple(box["size"]) == PARASOLS[name]:
            x, y, z = box["center"]
            yield {"kind": "parasol", "center": [x, round(y - 0.87, 3), z], "size": [3, 2.8, 3], "material": "metal"}


def main():
    names = sys.argv[1:] or sorted(path.stem for path in MAPS.glob("*.json"))
    for name in names:
        path = MAPS / f"{name}.json"
        text = path.read_text()
        content = json.loads(text)
        found = list(crates(name, content["boxes"], triangles(MAPS.parent / content["model"].removeprefix("base:")))) + list(parasols(name, content["boxes"]))
        lines = text.split("\n")
        if '  "things": [' in lines:
            start = lines.index('  "things": [')
            del lines[start:lines.index("  ],", start) + 1]
        if found:
            at = lines.index('  "spawns": [')
            lines[at:at] = ['  "things": [', *(f"    {json.dumps(entry)}{',' if entry is not found[-1] else ''}" for entry in found), "  ],"]
        json.loads("\n".join(lines))
        path.write_text("\n".join(lines))
        print(f"{name}: {dict(collections.Counter((entry['kind'], entry['material']) for entry in found))}")


if __name__ == "__main__":
    main()
