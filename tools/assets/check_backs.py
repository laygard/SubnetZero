"""Looks for surfaces that players only see from behind. The game does not draw those, so there would be a hole.

Usage: python check_backs.py <mods/base> <map> ...
Rays go in all directions from every place where somebody can stand, also from a jump. Ends with an error if a back is seen.
"""
import collections
import json
import math
import os
import struct
import sys

import bpy  # noqa: F401  mathutils is a part of it
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

RAYS, STEP, HALF, NEAR = 260, 1.0, 0.38, 0.12


def triangles(path):
    """Corners and material of all one-sided and two-sided triangles that hide what is behind them."""
    with open(path, "rb") as file:
        data = file.read()
    length = struct.unpack("<I", data[12:16])[0]
    root, body = json.loads(data[20:20 + length]), 28 + length

    def read(number):
        accessor = root["accessors"][number]
        view = root["bufferViews"][accessor["bufferView"]]
        kind = {5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[accessor["componentType"]]
        wide = {"SCALAR": 1, "VEC3": 3}[accessor["type"]]
        start, stride = body + view.get("byteOffset", 0) + accessor.get("byteOffset", 0), view.get("byteStride", 0) or wide * np.dtype(kind).itemsize
        raw = np.ndarray((accessor["count"], wide), kind, data, start, (stride, np.dtype(kind).itemsize))
        return raw.astype(float if wide == 3 else np.int64)

    result = []
    for node in root["nodes"]:
        if "mesh" not in node:
            continue
        for part in root["meshes"][node["mesh"]]["primitives"]:
            material = root["materials"][part["material"]]
            if material.get("alphaMode", "OPAQUE") != "OPAQUE":
                continue
            corners = read(part["attributes"]["POSITION"]) * node.get("scale", (1, 1, 1)) + node.get("translation", (0, 0, 0))
            result.append((material["name"], material.get("doubleSided", False), corners[read(part["indices"]).reshape(-1, 3)]))
    return result


def eyes(data):
    boxes = [(np.array(b["center"]) - np.array(b["size"]) / 2, np.array(b["center"]) + np.array(b["size"]) / 2) for b in data["boxes"]]
    lows, highs = np.array([b[0] for b in boxes]), np.array([b[1] for b in boxes])
    spawns = np.array([s["position"] for s in data["spawns"]])
    edge = np.ceil(np.maximum(np.abs(lows).max(0), np.abs(highs).max(0)))
    free = {}
    for x in np.arange(-edge[0], edge[0], STEP / 2):
        for z in np.arange(-edge[2], edge[2], STEP / 2):
            for y in set(np.round(highs[(lows[:, 0] <= x) & (highs[:, 0] >= x) & (lows[:, 2] <= z) & (highs[:, 2] >= z), 1], 2)):
                low, high = np.array((x - HALF, y + 0.35, z - HALF)), np.array((x + HALF, y + 1.8, z + HALF))
                if not ((lows < high) & (highs > low)).all(1).any():
                    free.setdefault((round(x * 2 / STEP), round(z * 2 / STEP)), []).append(float(y))
    # Everything one gets to from the starting points by walking, jumping up to 0.95 m and falling
    open_places = [(i, k, y) for (i, k), heights in free.items() for y in heights if (np.abs(spawns - (i * STEP / 2, y, k * STEP / 2)) < (0.6, 0.3, 0.6)).all(1).any()]
    seen = set(open_places)
    while open_places:
        i, k, y = open_places.pop()
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            for other in free.get((i + a, k + b), ()):
                if other < y + 0.95 and (i + a, k + b, other) not in seen:
                    seen.add((i + a, k + b, other))
                    open_places.append((i + a, k + b, other))
    for i, k, y in sorted(seen):
        if i % 2 == 0 and k % 2 == 0:
            yield i * STEP / 2, y + 0.5, k * STEP / 2
            yield i * STEP / 2, y + 1.65, k * STEP / 2
            # From a jump, if there is no ceiling
            x, z = i * STEP / 2, k * STEP / 2
            if not ((lows < (x + 0.3, y + 2.75, z + 0.3)) & (highs > (x - 0.3, y + 1.8, z - 0.3))).all(1).any():
                yield x, y + 2.6, z


def main():
    folder, failed = sys.argv[1], False
    numbers = np.arange(RAYS) + 0.5
    up, turn = 1 - 2 * numbers / RAYS, numbers * math.pi * (3 - math.sqrt(5))
    ways = [Vector(w) for w in np.stack([np.sqrt(1 - up * up) * np.cos(turn), up, np.sqrt(1 - up * up) * np.sin(turn)], 1)]
    for name in sys.argv[2:]:
        with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
            data = json.load(file)
        parts = triangles(os.path.join(folder, data["model"]))
        # The game draws visible boxes itself, such as the floor of the arena.
        for box in data["boxes"]:
            if box.get("visible", True):
                top = np.array([(-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1)]) * np.array(box["size"]) / 2 + box["center"]
                parts.append((box["material"], True, top[[[0, 2, 1], [0, 3, 2]]]))
        corners = np.concatenate([p[2] for p in parts])
        owner = np.concatenate([np.full(len(p[2]), i) for i, p in enumerate(parts)])
        tree = BVHTree.FromPolygons(corners.reshape(-1, 3).tolist(), np.arange(len(corners) * 3).reshape(-1, 3).tolist())
        normals = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
        found, count = collections.defaultdict(list), 0
        for eye in eyes(data):
            count += 1
            for way in ways:
                start, first, travelled = Vector(eye), None, 0.0
                for _ in range(12):
                    place, _, index, distance = tree.ray_cast(start, way)
                    if index is None:
                        break
                    travelled += distance
                    if parts[owner[index]][1] or normals[index] @ np.array(way) < 0:
                        break
                    first = first or (index, travelled, tuple(round(v, 1) for v in place))
                    start, travelled = place + way * 0.001, travelled + 0.001
                # Something visible right behind it closes the hole.
                if first and first[1] < 60 and (index is None or travelled - first[1] > NEAR):
                    found[(parts[owner[first[0]]][0], tuple(int(v // 3) * 3 for v in first[2]))].append((first[2], eye))
        print(f"{name}: {count} places to look from, {sum(map(len, found.values()))} rays see a back in {len(found)} spots")
        for (material, _), hits in sorted(found.items(), key=lambda item: -len(item[1]))[:25]:
            print(f"   {len(hits):5} x {material} at {hits[0][0]}, seen from {tuple(round(float(v), 1) for v in hits[0][1])}")
        failed |= bool(found)
    sys.exit(failed)


if __name__ == "__main__":
    main()
