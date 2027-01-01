"""Looks for holes that open as soon as an explosion throws a crate away: walls and ground that the model leaves out behind it.

Usage: python check_behind.py <mods/base> <map> ...
Ends with an error if there is one. map_finish.cull() has to know the "things" of a map, so build a map again after things.py has found others.
"""
import json
import os
import sys

import bpy  # noqa: F401  mathutils is a part of it
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from check_backs import triangles
from map_finish import bounds, owners

STEP, DEEP, LEAST = 0.08, 0.22, 0.02


def holes(folder, name):
    """(area, number of the thing, side, place in the middle) for every side with a hole."""
    with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
        data = json.load(file)
    things = data.get("things", [])
    lows, highs = bounds(things)
    left = []
    for material, double, corners in triangles(os.path.join(folder, data["model"])):
        normal = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
        normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-12)
        left.append((double, corners[owners(corners, normal, material, lows, highs) < 0]))
    for box in data["boxes"]:
        if box.get("visible", True):
            top = np.array([(-1, 1, -1), (1, 1, -1), (1, 1, 1), (-1, 1, 1)]) * np.array(box["size"]) / 2 + box["center"]
            left.append((True, top[[[0, 2, 1], [0, 3, 2]]]))
    corners, double = np.concatenate([c for _, c in left]), np.concatenate([np.full(len(c), d) for d, c in left])
    normals = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    tree = BVHTree.FromPolygons(corners.reshape(-1, 3).tolist(), np.arange(len(corners) * 3).reshape(-1, 3).tolist())
    low, high = bounds(data["boxes"])
    moves = np.zeros(len(low), dtype=bool)
    for a, b in zip(lows, highs):
        moves |= ((low >= a - 0.011) & (high <= b + 0.011)).all(1)
    unseen = np.array([box["material"] in ("base:border", "base:canopy", "base:cover", "base:wall") and not box.get("visible", True) for box in data["boxes"]])
    low, high = low[~moves & ~unseen], high[~moves & ~unseen]
    for number, (a, b) in enumerate(zip(lows, highs)):
        if things[number].get("kind") == "parasol":  # Mostly air, so nothing hides behind it
            continue
        for axis, side in ((0, -1), (0, 1), (2, -1), (2, 1), (1, -1)):
            u, v = [i for i in range(3) if i != axis]
            grid = np.stack(np.meshgrid(np.arange(a[u] + 0.05, b[u] - 0.04, STEP), np.arange(a[v] + 0.05, b[v] - 0.04, STEP), indexing="ij"), -1).reshape(-1, 2)
            points = np.empty((len(grid), 3))
            points[:, u], points[:, v], points[:, axis] = grid[:, 0], grid[:, 1], (b if side > 0 else a)[axis] - side * 0.1
            way, behind = np.zeros(3), np.array(points)
            way[axis] = side
            behind[:, axis] += side * 0.18
            # Only where something solid begins within 8 cm behind this side
            solid = ((behind[:, None] > low[None] + 0.02) & (behind[:, None] < high[None] - 0.02)).all(2).any(1)
            # A wall that reaches further into the crate is seen from in front of it.
            points[:, axis] -= side * 0.1
            bad = []
            for point in points[solid]:
                _, _, index, _ = tree.ray_cast(Vector(point), Vector(way), 0.2 + DEEP)
                if index is None or not double[index] and normals[index] @ way > 0:
                    bad.append(point)
            if len(bad) * STEP ** 2 > LEAST:
                yield len(bad) * STEP ** 2, number, ("+" if side > 0 else "-") + "xyz"[axis], np.mean(bad, 0)


def main():
    failed = False
    for name in sys.argv[2:]:
        found = sorted(holes(sys.argv[1], name), key=lambda hole: -hole[0])
        print(f"{name}: {len(found)} holes behind {len({hole[1] for hole in found})} crates, {sum(hole[0] for hole in found):.1f} m²")
        for area, number, side, place in found[:12]:
            print(f"   {area:4.2f} m² behind thing {number} on its side {side} at {np.round(place, 1).tolist()}")
        failed |= bool(found)
    sys.exit(failed)


if __name__ == "__main__":
    main()
