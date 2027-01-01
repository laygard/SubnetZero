"""Looks for places in a map that no builder would make: python check_architecture.py <mods/base> <map> ...

slit:  two walls that leave a gap too narrow to walk through
end:   the bare end of a wall that shows another material than its long side
drop:  a floor or a bridge that ends above a drop of more than a meter without a railing
head:  a way with less than two meters of room above it
door:  an opening lower than 2 m or narrower than 0.8 m, or higher than 3.2 m
It only finds candidates. A cliff, a loading dock or a crawlway is meant to be like that, so look at every place before you call it a fault.
"""
import json
import math
import os
import sys
import types

import bpy  # noqa: F401  mathutils is a part of it
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from check_backs import triangles
from map_plan import Walk

WALL = 2.0
LOOSE = ("rim", "base:cover", "base:metal", "base:crate")


def groups(points, near=1.05):
    """Puts places that lie next to each other together."""
    points, left, result = np.array(points, dtype=float).reshape(-1, 3), set(range(len(points))), []
    while left:
        stack, part = [left.pop()], []
        while stack:
            i = stack.pop()
            part.append(i)
            close = [n for n in left if np.abs(points[n] - points[i]).max() <= near]
            left.difference_update(close)
            stack += close
        result.append(points[part])
    return sorted(result, key=len, reverse=True)


def show(kind, place, text):
    print(f"  {kind:5} ({', '.join(f'{v:.1f}' for v in place)})  {text}")


def slits(lows, highs, kinds, floors):
    found = []
    tall = [i for i in range(len(lows)) if highs[i][1] - lows[i][1] > WALL and kinds[i] not in LOOSE]
    for n, i in enumerate(tall):
        for j in tall[n + 1:]:
            y0, y1 = max(lows[i][1], lows[j][1]), min(highs[i][1], highs[j][1])
            if y1 - y0 < WALL:
                continue
            gap = np.maximum(lows[i], lows[j]) - np.minimum(highs[i], highs[j])
            x, z = gap[0], gap[2]
            if not (0.02 < max(x, z) < 0.8 and min(x, z) < 0.8):
                continue
            low = np.array([min(highs[i][k], highs[j][k]) if gap[k] > 0 else max(lows[i][k], lows[j][k]) for k in range(3)])
            high = np.array([max(lows[i][k], lows[j][k]) if gap[k] > 0 else min(highs[i][k], highs[j][k]) for k in range(3)])
            low[1], high[1] = y0, y1
            middle = (low + high) / 2
            near = floors[np.abs(floors[:, [0, 2]] - middle[[0, 2]]).max(1) < 1.3]
            near = near[(near[:, 1] < y1 - 1.5) & (near[:, 1] > y0 - 1)]
            if not len(near):
                continue
            eye = near[:, 1].max() + 1.3
            at = np.array((middle[0], eye, middle[2]))
            if ((lows < at + 0.005) & (highs > at - 0.005)).all(1).any():
                continue
            found.append((*middle[[0]], eye - 1.3, middle[2], max(x, z)))
    return found


def ends(lows, highs, kinds, tree, names):
    found = []
    for low, high, kind in zip(lows, highs, kinds):
        size = high - low
        across = 0 if size[0] < size[2] else 2
        along = 2 - across
        if size[1] < WALL or not 0.15 < size[across] < 0.62 or size[along] < 0.9:
            continue
        for side in (-1, 1):
            # Below a lintel it is the side of a door or a window, which has a frame.
            above = (low + high) / 2
            above[along], above[1] = (high if side > 0 else low)[along] + side * 0.2, high[1] - 0.1
            if ((lows < above) & (highs > above)).all(1).any():
                continue
            differ = []
            for share in (0.25, 0.4, 0.55, 0.7):
                start = (low + high) / 2
                start[1] = low[1] + size[1] * share
                edge = high[along] if side > 0 else low[along]
                start[along] = edge + side * 0.5
                way = np.zeros(3)
                way[along] = -side
                hit = tree.ray_cast(Vector(start), Vector(way), 0.7)
                if hit[0] is None or abs(hit[0][along] - edge) > 0.06:
                    continue
                front, sides = names[hit[2]], set()
                if front == "base:metal":
                    continue
                for turn in (-1, 1):
                    start2 = start.copy()
                    start2[along] = edge - side * 0.3
                    start2[across] = (high if turn > 0 else low)[across] + turn * 0.4
                    if ((lows < start2) & (highs > start2)).all(1).any():
                        continue
                    way2 = np.zeros(3)
                    way2[across] = -turn
                    look = tree.ray_cast(Vector(start2), Vector(way2), 0.6)
                    if look[0] is not None:
                        sides.add(names[look[2]])
                if sides - {front}:
                    differ.append((front, sorted(sides)))
            if len(differ) >= 2:
                place = (low + high) / 2
                place[along], place[1] = edge, low[1]
                found.append((place, size[across], differ[0]))
    return found


def drops(walk, reached):
    found = []
    for n in reached:
        x, y, z = walk.nodes[n]
        for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            levels = [walk.nodes[m][1] for m in walk.cells.get((round(x / 0.5) + a, round(z / 0.5) + b), ())]
            px, pz = x + a * 0.5, z + b * 0.5
            if not levels or min(abs(v - y) for v in levels) < 1.0 or not any(v < y - 1 for v in levels):
                continue
            # A railing or a wall between the two places
            between = np.array((x + a * 0.25, y + 0.5, z + b * 0.25))
            reach = np.array((abs(a) * 0.3 + 0.05, 0.3, abs(b) * 0.3 + 0.05))
            if ((walk.lows < between + reach) & (walk.highs > between - reach)).all(1).any():
                continue
            found.append((px, y, pz, y - max(v for v in levels if v < y - 1)))
    return found


def openings(lows, highs, floors):
    """Room above every place, and the width of what has a lintel."""
    low_places, doors = [], []
    for x, y, z in floors:
        over = (lows[:, 0] < x + 0.02) & (highs[:, 0] > x - 0.02) & (lows[:, 2] < z + 0.02) & (highs[:, 2] > z - 0.02) & (lows[:, 1] > y + 0.3)
        if not over.any():
            continue
        room = lows[over][:, 1].min() - y
        if room < 2.0:
            low_places.append((x, y, z, room))
        for i in np.flatnonzero(over):
            size = highs[i] - lows[i]
            across = 0 if size[0] < size[2] else 2
            if size[across] < 0.62 and size[1] > 0.3 and lows[i][1] - y < 4.5 and abs(lows[i][1] - y - room) < 0.01:
                doors.append((i, y, size[2 - across], room))
    return low_places, sorted(set((i, round(y, 1), round(w, 2), round(h, 2)) for i, y, w, h in doors))


def surfaces(path, reach=130):
    """Corners and material name of every triangle of the map itself, without the far land."""
    parts = [(name, corners[np.abs(corners).max((1, 2)) < reach]) for name, _, corners in triangles(path)]
    return np.concatenate([c for _, c in parts]), [name for name, c in parts for _ in range(len(c))]


def main():
    folder = sys.argv[1]
    for name in sys.argv[2:]:
        with open(os.path.join(folder, "maps", f"{name}.json"), encoding="utf-8") as file:
            data = json.load(file)
        lows = np.array([np.array(b["center"]) - np.array(b["size"]) / 2 for b in data["boxes"]])
        highs = np.array([np.array(b["center"]) + np.array(b["size"]) / 2 for b in data["boxes"]])
        kinds = [b["material"] for b in data["boxes"]]
        inner = [i for i in range(len(kinds)) if highs[i][1] - lows[i][1] < 17]
        half = (np.abs(lows[inner][:, 0]).max() - 1, np.abs(lows[inner][:, 2]).max() - 1)
        walk = Walk(types.SimpleNamespace(size=half, boxes=list(zip(lows, highs, kinds))))
        reached = list(walk.flood(walk.nearest(*data["spawns"][0]["position"]), True))
        floors = np.array([walk.nodes[n] for n in reached])
        print(f"{name}: {len(reached)} places")
        for x, y, z, wide in slits(lows, highs, kinds, floors):
            show("slit", (x, y, z), f"{wide * 100:.0f} cm wide")
        corners, names = surfaces(os.path.join(folder, data["model"]))
        tree = BVHTree.FromPolygons(corners.reshape(-1, 3).tolist(), np.arange(len(corners) * 3).reshape(-1, 3).tolist())
        for place, wide, (front, sides) in ends(lows, highs, kinds, tree, names):
            show("end", place, f"{wide * 100:.0f} cm of {front}, beside it {', '.join(sides)}")
        cliffs = drops(walk, reached)
        for part in groups([c[:3] for c in cliffs]):
            deep = max(c[3] for c in cliffs if (np.abs(part - c[:3]).max(1) < 0.01).any())
            show("drop", part.mean(0), f"{math.ceil(len(part) / 2)} m long, {deep:.1f} m deep")
        low_places, doors = openings(lows, highs, floors)
        for part in groups([c[:3] for c in low_places]):
            room = min(c[3] for c in low_places if (np.abs(part - c[:3]).max(1) < 0.01).any())
            show("head", part.mean(0), f"{room:.2f} m high, {len(part)} places")
        for i, y, wide, high in doors:
            if high < 2.0 or high > 3.2 or wide < 0.8:
                middle = (lows[i] + highs[i]) / 2
                show("door", (middle[0], y, middle[2]), f"{wide:.2f} x {high:.2f} m")


if __name__ == "__main__":
    main()
