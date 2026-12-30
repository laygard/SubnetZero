"""Looks for thin slits between two parts of a map through which the sky shines, such as below the edge of a roof.

Usage: python check_slits.py <mods/base> <map> ...
check_backs.py sends rays in all directions and nearly always misses a slit of two centimeters. Here every edge of the model gets
a fan of rays across it, from places where somebody can stand. A ray that leaves a body through its back without having
hit its front, or that falls below the ground, went through a hole. Ends with an error if there is one.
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

# Fan across an edge in meters, distance between two places along it, and how far away an edge is looked at
FAN = np.sort(np.concatenate([np.arange(-0.03, 0.0301, 0.004), (-0.1, -0.07, -0.05, 0.05, 0.07, 0.1)]))
STEP, FAR, LOOKS = 0.7, 45.0, 6


def edges(corners):
    """Places on all edges where the surface ends or bends, with the direction of the edge."""
    points, number = np.unique(np.round(corners.reshape(-1, 3) * 500).astype(np.int64), axis=0, return_inverse=True)
    number, points = number.reshape(-1, 3), points / 500
    normals = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    size = np.linalg.norm(normals, axis=1)
    normals /= np.maximum(size, 1e-12)[:, None]
    pairs = np.sort(np.concatenate([number[:, [0, 1]], number[:, [1, 2]], number[:, [2, 0]]]), 1)
    of = np.tile(normals, (3, 1))
    used = (pairs[:, 0] != pairs[:, 1]) & np.tile(size > 1e-9, 3)
    pairs, of = pairs[used], of[used]
    pairs, index, count = np.unique(pairs, axis=0, return_inverse=True, return_counts=True)
    total = np.zeros((len(pairs), 3))
    np.add.at(total, index.reshape(-1), of)
    pairs = pairs[(count == 1) | (np.linalg.norm(total, axis=1) / count < 0.985)]
    a, b = points[pairs[:, 0]], points[pairs[:, 1]]
    length = np.linalg.norm(b - a, axis=1)
    long = length > 0.12
    a, b, length = a[long], b[long], length[long]
    parts = np.maximum(1, np.round(length / STEP)).astype(int)
    row = np.repeat(np.arange(len(a)), parts)
    share = (np.arange(len(row)) - np.repeat(np.cumsum(parts) - parts, parts) + 0.43) / parts[row]
    places, along = a[row] + (b - a)[row] * share[:, None], ((b - a) / length[:, None])[row]
    # Bevels have several edges side by side, one fan covers them all.
    key = np.concatenate([np.floor(places / 0.06), np.round(np.abs(along) * 2)], 1).astype(np.int64)
    first = np.unique(key, axis=0, return_index=True)[1]
    return places[first], along[first]


def main():
    folder, failed = sys.argv[1], False
    for name in sys.argv[2:]:
        with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
            data = json.load(file)
        parts = triangles(os.path.join(folder, data["model"]))
        for box in data["boxes"]:
            if box.get("visible", True):
                low, high = np.array(box["center"]) - np.array(box["size"]) / 2, np.array(box["center"]) + np.array(box["size"]) / 2
                c = np.array([[(low, high)[i >> k & 1][k] for k in range(3)] for i in range(8)])
                parts.append((box["material"], True, c[[[0, 1, 3], [0, 3, 2], [4, 5, 7], [4, 7, 6], [0, 1, 5], [0, 5, 4], [2, 3, 7], [2, 7, 6], [0, 2, 6], [0, 6, 4], [1, 3, 7], [1, 7, 5]]]))
        corners = np.concatenate([p[2] for p in parts])
        both = np.concatenate([np.full(len(p[2]), p[1]) for p in parts])
        owner = np.concatenate([np.full(len(p[2]), i) for i, p in enumerate(parts)])
        tree = BVHTree.FromPolygons(corners.reshape(-1, 3).tolist(), np.arange(len(corners) * 3).reshape(-1, 3).tolist())
        normals = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
        solid = np.concatenate([p[2] for p in parts if not p[1] or p[0].startswith("base:")])
        viewers = np.array(list(eyes(data)))
        reach = np.abs(viewers).max(0) + (6, 12, 6)
        places, along = edges(solid)
        inside = (np.abs(places) < reach).all(1)
        places, along = places[inside], along[inside]

        def look(eye, way):
            """How far away the visible surface is, or the material through whose back a ray gets out into the sky."""
            start, first, travelled = eye, None, 0.0
            for _ in range(40):
                place, _, index, distance = tree.ray_cast(start, way)
                if index is None:
                    # Below the ground there is nothing at all.
                    return None, parts[owner[first]][0] if first is not None else "ground" if way.y < -0.02 else None
                travelled += distance + 0.001
                if both[index] or normals[index] @ np.array(way) < 0:
                    return travelled, None
                first = index if first is None else first
                start = place + way * 0.001
            return None, None

        found, rays, random = collections.defaultdict(list), 0, np.random.default_rng(1)
        for place, line in zip(places, along):
            away = np.linalg.norm(viewers - place, axis=1)
            near = np.flatnonzero((away < FAR) & (away > 0.5))
            looks = 0
            # Half of them close by, there one looks up steeply.
            nearest = near[np.argsort(away[near])[:40]]
            for k in np.stack([random.permutation(nearest)[:12], random.permutation(near)[:12]], 1).ravel() if len(near) >= 12 else near:
                eye, way = viewers[k], (place - viewers[k]) / away[k]
                across = np.cross(way, line)
                if np.linalg.norm(across) < 0.2:
                    continue
                across /= np.linalg.norm(across)
                # Can the edge be seen from there at all?
                rays += 2
                sides = [tree.ray_cast(Vector(eye), Vector(place + across * side - eye).normalized())[3] for side in (-0.05, 0.05)]
                if all(distance is not None and distance < away[k] - 0.3 for distance in sides):
                    continue
                looks += 1
                rays += len(FAN)
                seen = [look(Vector(eye), Vector(place + across * shift - eye).normalized()) for shift in FAN]
                # Only a hole between two surfaces is a slit. At the edge of a thing one simply looks past it.
                close = [i for i, (distance, _) in enumerate(seen) if distance and abs(distance - away[k]) < 0.6]
                for i, (_, behind) in enumerate(seen):
                    if behind and close and close[0] < i < close[-1]:
                        found[tuple(np.floor(place / (3, 1, 3)).astype(int))].append((place + across * FAN[i], eye, behind))
                        break
                if looks == LOOKS:
                    break
        print(f"{name}: {len(places)} places on edges, {rays} rays, {sum(map(len, found.values()))} looks through a slit in {len(found)} spots")
        for hits in sorted(found.values(), key=len, reverse=True)[:int(os.environ.get("SHOW", 40))]:
            place, eye, behind = hits[0]
            print(f"   {len(hits):4} x at {tuple(round(float(v), 2) for v in place)}, seen from {tuple(round(float(v), 1) for v in eye)}, out through the back of {behind}")
        failed |= bool(found)
    sys.exit(failed)


if __name__ == "__main__":
    main()
