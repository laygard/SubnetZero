"""Looks for two surfaces in the same place: they flicker, or cut through each other in ragged pieces.

Usage: python check_overlaps.py <mods/base> <map> ...
Takes places on all solid surfaces and looks for another one of a different material or color within a few millimeters that faces the same way.
Only counts what somebody can see from a place to stand, and ends with an error if there is anything.
"""
import collections
import json
import os
import sys

import bpy  # noqa: F401  mathutils is a part of it
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from check_backs import eyes, triangles

STEP, CLOSE, LEAST, EVEN = 0.22, 0.014, 0.35, 0.004


def places(corners, step):
    """Evenly spread places on triangles, at least the middle of each that is not tiny: (number of the triangle, place)."""
    size = np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=1) / 2
    random = np.random.default_rng(5)
    count = np.floor(size / step ** 2 + random.random(len(size))).astype(int)
    owner = np.repeat(np.arange(len(corners)), count)
    a, b = random.random((2, len(owner)))
    flip = a + b > 1
    a[flip], b[flip] = 1 - a[flip], 1 - b[flip]
    c = corners[owner]
    return owner, c[:, 0] + (c[:, 1] - c[:, 0]) * a[:, None] + (c[:, 2] - c[:, 0]) * b[:, None]


def overlaps(folder, name):
    with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
        data = json.load(file)
    parts = [p for p in triangles(os.path.join(folder, data["model"])) if p[0] not in ("leaves", "fronds", "far", "cloth", "wire", "wear")]
    corners = np.concatenate([p[2] for p in parts])
    looks = np.concatenate([np.full(len(p[2]), i) for i, p in enumerate(parts)])
    normals = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
    tree = BVHTree.FromPolygons(corners.reshape(-1, 3).tolist(), np.arange(len(corners) * 3).reshape(-1, 3).tolist())
    stands = np.array(list(eyes(data)))
    reach = np.array([max(abs(b["center"][i]) + b["size"][i] / 2 for b in data["boxes"]) for i in (0, 1, 2)])
    owner, points = places(corners, STEP)
    inside = (np.abs(points) < reach + 0.5).all(1)
    found = collections.defaultdict(list)
    for number, place in zip(owner[inside], points[inside]):
        out = normals[number]
        start, way = Vector(place + out * CLOSE), Vector(-out)
        left = 2 * CLOSE
        for _ in range(5):
            hit, _, index, distance = tree.ray_cast(start, way, left)
            if index is None:
                break
            if index != number and parts[looks[index]][0] != parts[looks[number]][0] and normals[index] @ out > 0.995:
                pair = tuple(sorted((parts[looks[index]][0], parts[looks[number]][0])))
                found[(pair, tuple((place // 2).astype(int)))].append((place, out, (np.array(hit) - place) @ out * (1 if parts[looks[index]][0] == pair[0] else -1)))
                break
            start, left = hit + way * 1e-5, left - distance - 1e-5
    result = []
    for (pair, _), hits in found.items():
        area = len(hits) * STEP ** 2 / 2
        if area < LEAST:
            continue
        # Something that lies evenly in front, such as the picture of a window on its wall, is meant to be there.
        offsets = np.array([h[2] for h in hits])
        if np.abs(offsets).mean() > 2 * EVEN or np.abs(offsets).mean() > EVEN and max((offsets > 0).mean(), (offsets < 0).mean()) > 0.85:
            continue
        seen = 0
        for place, out, _ in hits[:12]:
            to = stands - place
            far = np.linalg.norm(to, axis=1)
            front = np.flatnonzero((to @ out > 0.1 * far) & (far < 25))
            for i in front[np.argsort(far[front])][:12]:
                if tree.ray_cast(Vector(place + out * 0.03), Vector(to[i] / far[i]), far[i] - 0.03)[2] is None:
                    seen += 1
                    break
        if seen:
            result.append((area, pair, np.mean([h[0] for h in hits], 0), hits[0][1], float(np.abs(offsets).mean())))
    return sorted(result, key=lambda r: -r[0])


def main():
    failed = False
    for name in sys.argv[2:]:
        result = overlaps(sys.argv[1], name)
        print(f"{name}: {len(result)} places where two surfaces lie in each other, {sum(r[0] for r in result):.1f} m²")
        for area, pair, place, out, offset in result[:30]:
            print(f"   {area:5.1f} m² {' / '.join(pair)} at {np.round(place, 1).tolist()}, facing {np.round(out, 1).tolist()}, {offset * 1000:.0f} mm apart")
        failed |= bool(result)
    sys.exit(failed)


if __name__ == "__main__":
    main()
