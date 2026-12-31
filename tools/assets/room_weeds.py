"""Takes the tufts of grass out of the rooms in a finished model of a map. A hole in the roof of a room is no reason for grass on its floor.

Usage: python room_weeds.py [--check] map ...
Run it after every new build of a map. Same rule as RainCover.IsRoom.
"""
import json
import math
import os
import struct
import sys

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

MAPS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "maps")
CELL = 0.2
STEP = 0.9


class Cover:
    def __init__(self, plan):
        # Not the walls around the map that nobody sees
        boxes = [box for box in plan["boxes"] if box["material"] != "base:wall"]
        self.low = np.array([[c - s / 2 for c, s in zip(box["center"], box["size"])] for box in boxes])
        self.high = np.array([[c + s / 2 for c, s in zip(box["center"], box["size"])] for box in boxes])

    def above(self, x, z):
        """The boxes that stand over a place."""
        return (self.low[:, 0] <= x) & (self.high[:, 0] >= x) & (self.low[:, 2] <= z) & (self.high[:, 2] >= z)

    def top(self, x, z):
        return self.high[self.above(x, z), 1].max(initial=-50)

    def is_open(self, x, y, z):
        return y + 0.35 > self.top(x, z)

    def beside(self, x, y, z):
        """Grass at the foot of a wall leans a bit into it: the place in front of the wall, or None deep inside of something solid."""
        for low, high in zip(self.low, self.high):
            if low[0] - 0.02 < x < high[0] + 0.02 and low[2] - 0.02 < z < high[2] + 0.02 and low[1] < y + 0.1 and high[1] > y + 0.2:
                depth, x, z = min((x - low[0], low[0] - 0.05, z), (high[0] - x, high[0] + 0.05, z), (z - low[2], x, low[2] - 0.05), (high[2] - z, x, high[2] + 0.05))
                if depth > 0.1:
                    return None
        return x, y, z

    def is_wall(self, x, y, z):
        over = self.above(x, z)
        return bool((over & (self.low[:, 1] < y + 1.3) & (self.high[:, 1] > y + 0.4)).any())

    def is_room(self, x, y, z):
        roofs = 0
        for number in range(16):
            turn = number * math.tau / 16
            away = next((away for away in np.arange(0, 7, CELL) if self.top(x + math.cos(turn) * away, z + math.sin(turn) * away) >= y + 1.5), None)
            if away is None:
                return False
            roofs += not self.is_wall(x + math.cos(turn) * away, y, z + math.sin(turn) * away)
        return roofs >= 7

    def is_outside(self, x, y, z):
        """Grass grows a step into a door too, but not through a wall."""
        if self.is_open(x, y, z):
            return not self.is_room(x, y, z)
        return any(self.is_open(x + a * STEP, y, z + b * STEP) and not self.is_room(x + a * STEP, y, z + b * STEP)
                   and not any(self.is_wall(x + a * way, y - 0.3, z + b * way) for way in np.arange(0.1, STEP, 0.1)) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)))


def clean(name, check):
    with open(os.path.join(MAPS, f"{name}.json"), encoding="utf-8") as file:
        plan = json.load(file)
    path = os.path.join(MAPS, "..", plan["model"])
    with open(path, "rb") as file:
        data = bytearray(file.read())
    length = struct.unpack("<I", data[12:16])[0]
    root, body = json.loads(data[20:20 + length]), 28 + length
    cover, gone = Cover(plan), []

    def view(number, wide):
        accessor = root["accessors"][number]
        place = root["bufferViews"][accessor["bufferView"]]
        kind = np.dtype({5123: "<u2", 5125: "<u4", 5126: "<f4"}[accessor["componentType"]])
        return np.ndarray((accessor["count"], wide), kind, data, body + place.get("byteOffset", 0) + accessor.get("byteOffset", 0), (place.get("byteStride", 0) or wide * kind.itemsize, kind.itemsize))

    for node in root["nodes"]:
        for part in root["meshes"][node["mesh"]]["primitives"] if "mesh" in node and node.get("name") != "far" else ():
            if root["materials"][part["material"]]["name"] != "fronds":
                continue
            corners = view(part["attributes"]["POSITION"], 3) + np.array(node.get("translation", (0, 0, 0)))
            order = view(part["indices"], 1).reshape(-1, 3)
            links = np.concatenate([order[:, :2], order[:, 1:]]).astype(int)
            _, group = connected_components(coo_matrix((np.ones(len(links)), links.T), (len(corners), len(corners))), False)
            of = group[order[:, 0]]
            stay = np.ones(len(order), bool)
            for blade in np.unique(of):
                points = corners[np.unique(order[of == blade])]
                x, y, z = points[:, 0].mean(), points[:, 1].min(), points[:, 2].mean()
                place = cover.beside(x, y, z)
                if np.ptp(points[:, 1]) < 0.3 and place and not cover.is_outside(*place):
                    stay[of == blade] = False
                    gone.append((round(x, 1), round(y, 1), round(z, 1)))
            if not check and not stay.all() and stay.any():
                kept = order[stay].copy()
                order[:len(kept)] = kept
                root["accessors"][part["indices"]]["count"] = kept.size
    print(name, len(gone), "blades in rooms", sorted(set((round(x), round(y), round(z)) for x, y, z in gone)))
    if not check and gone:
        text = json.dumps(root, separators=(",", ":")).encode()
        text += b" " * (-len(text) % 4)
        rest = data[20 + length:]
        with open(path, "wb") as file:
            file.write(struct.pack("<4sIIII", b"glTF", 2, 20 + len(text) + len(rest), len(text), 0x4E4F534A) + text + rest)


for name in [argument for argument in sys.argv[1:] if argument != "--check"]:
    clean(name, "--check" in sys.argv)
