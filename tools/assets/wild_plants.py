"""Puts wild plants, stones and full palm crowns on a map, see photo_plants.py.

Usage: python3 tools/assets/wild_plants.py mods/base [MAP ...]
It changes only the entries of assets/plants in the list "details", and the same map always gets the same places. The ground is read from
the finished model: a plant stands only where bare ground lies open to the sky, mostly along walls. Everything is only for the eyes and
stays below knee height, so nobody can hide in it.
"""
import json
import math
import os
import random
import re
import sys

import numpy as np

from map_finish import fractal
from wild_woods import read_land

MOST = 600
HIGHEST = 0.36
# Part: height in the model
HEIGHTS = {"tuft": (0.16, 0.18, 0.23, 0.26, 0.40), "straw": (0.18, 0.23, 0.26, 0.40), "gazania": (0.05, 0.07, 0.10, 0.13), "empodium": (0.27, 0.19, 0.18, 0.17),
           "brush": (0.40, 0.35, 0.30, 0.26), "rooibos": (0.54, 0.45, 0.42, 0.31), "iceplant": (0.08, 0.07, 0.06), "fern": (0.29, 0.43, 0.21), "stones": (0.16, 0.17, 0.12, 0.19), "fallen": (0.02, 0.02)}
SOFT = ("sand", "grass", "earth", "soil", "dirt", "mud", "ground", "gravel", "rubble")
# reach: how far from the middle, kinds: number of clumps, how much they keep to walls (0 to 1), size
MAPS = {
    "karawanserei": dict(reach=(40, 32), kinds={"straw": (120, 0.6, 1.25), "brush": (60, 0.85, 1.0), "rooibos": (46, 0.7, 0.8), "stones": (70, 0.5, 1.4), "iceplant": (12, 0.5, 1.2), "gazania": (12, 0.5, 1.5)}, palms=True),
    "wadi": dict(reach=(40, 32), kinds={"straw": (110, 0.6, 1.25), "brush": (56, 0.85, 1.0), "rooibos": (46, 0.7, 0.8), "stones": (70, 0.5, 1.4), "iceplant": (10, 0.5, 1.2), "empodium": (16, 0.7, 1.2), "tuft": (22, 0.8, 1.1)}, palms=True),
    "freibad": dict(reach=(34, 30), kinds={"tuft": (110, 0.8, 1.0), "fern": (10, 1.0, 0.8), "empodium": (22, 0.85, 1.0), "straw": (14, 0.8, 1.0)}, palms=False),
    "fischerdorf": dict(reach=(44, 40), kinds={"straw": (40, 0.8, 1.1), "tuft": (26, 0.8, 1.1), "stones": (36, 0.5, 1.2), "empodium": (14, 0.8, 1.0)}, palms=False),
}


class Ground:
    """The upper side of a map: what somebody would see who looks straight down."""

    def __init__(self, model, reach):
        corners, names = [], []
        self.fronds = []
        for name, positions, _ in read_land(model):
            if name in ("leaves", "fronds", "wire", "decals", "scars", "wear"):
                continue
            near = (np.abs(positions[..., 0]).min(1) < reach[0] + 1) & (np.abs(positions[..., 2]).min(1) < reach[1] + 1)
            corners.append(positions[near])
            names += [name] * int(near.sum())
        self.corners, self.names = np.concatenate(corners), names
        low, high = self.corners.min(1), self.corners.max(1)
        self.cells = {}
        for i, (a, b) in enumerate(zip(np.floor(low[:, [0, 2]]).astype(int), np.floor(high[:, [0, 2]]).astype(int))):
            for u in range(max(a[0], -60), min(b[0], 60) + 1):
                for v in range(max(a[1], -60), min(b[1], 60) + 1):
                    self.cells.setdefault((u, v), []).append(i)
        self.cells = {key: np.array(value) for key, value in self.cells.items()}

    def top(self, x, z):
        """(height, material, how flat) of the uppermost surface."""
        near = self.cells.get((math.floor(x), math.floor(z)))
        if near is None:
            return None
        a, b, c = self.corners[near].transpose(1, 0, 2)
        whole = (b[:, 0] - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (b[:, 2] - a[:, 2])
        whole = np.where(abs(whole) < 1e-9, np.inf, whole)
        v = ((x - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (z - a[:, 2])) / whole
        w = ((b[:, 0] - a[:, 0]) * (z - a[:, 2]) - (x - a[:, 0]) * (b[:, 2] - a[:, 2])) / whole
        hit = (v >= -1e-6) & (w >= -1e-6) & (v + w <= 1 + 1e-6) & np.isfinite(whole)
        if not hit.any():
            return None
        height = np.where(hit, a[:, 1] + v * (b[:, 1] - a[:, 1]) + w * (c[:, 1] - a[:, 1]), -1e9)
        best = int(height.argmax())
        normal = np.cross(b[best] - a[best], c[best] - a[best])
        return float(height[best]), self.names[near[best]], abs(normal[1]) / max(np.linalg.norm(normal), 1e-9)


def crowns(model, reach):
    """Where the leaves of the palms of a model start: (x, y, z)."""
    import struct
    with open(model, "rb") as file:
        data = file.read()
    size = struct.unpack("<I", data[12:16])[0]
    document = json.loads(data[20:20 + size])
    names = [entry["name"] for entry in document["materials"]]
    spots = []
    bark = np.concatenate([positions.reshape(-1, 3) for name, positions, _ in read_land(model) if name == "base:bark"])
    for node in document["nodes"]:
        for part in document["meshes"][node["mesh"]]["primitives"] if "mesh" in node else ():
            if names[part["material"]] != "fronds":
                continue
            read = {}
            for key in ("POSITION", "TEXCOORD_0"):
                entry = document["accessors"][part["attributes"][key]]
                view, wide = document["bufferViews"][entry["bufferView"]], 3 if key == "POSITION" else 2
                kind = {5126: "<f4", 5123: "<u2", 5121: "u1"}[entry["componentType"]]
                step = view.get("byteStride", np.dtype(kind).itemsize * wide)
                read[key] = np.ndarray((entry["count"], wide), kind, data, 28 + size + view.get("byteOffset", 0) + entry.get("byteOffset", 0), (step, np.dtype(kind).itemsize)).astype(float)
            still = read["POSITION"][read["TEXCOORD_0"][:, 1] < 1e-4] + np.array(node.get("translation", (0, 0, 0)))
            spots += [p for p in still if p[1] > 3.5 and abs(p[0]) < reach[0] and abs(p[2]) < reach[1]]
    groups = []
    for spot in spots:
        group = next((g for g in groups if math.dist(g[0], spot) < 0.6), None)
        if group is None:
            groups.append([spot])
        else:
            group.append(spot)
    # Climbing plants on houses have such leaves too, but no trunk below them.
    middle = [np.mean(g, 0) for g in groups if len(g) >= 8]
    return [m for m in middle if ((np.hypot(bark[:, 0] - m[0], bark[:, 2] - m[2]) < 0.3) & (bark[:, 1] < m[1] - 0.2) & (bark[:, 1] > m[1] - 1.5)).any()]


def lay(name, data, model):
    recipe, rng = MAPS[name], random.Random(f"{name} plants")
    reach = recipe["reach"]
    ground = Ground(model, reach)
    busy = [(thing["position"][0], thing["position"][2], 0.45) for thing in data.get("decor", [])]
    busy += [(thing["position"][0], thing["position"][2], 0.7) for thing in data.get("details", []) if thing["position"][1] < 1 and "plants/" not in thing["model"]]
    busy += [(spawn["position"][0], spawn["position"][2], 0.5) for spawn in data["spawns"]]
    boxes = [([c - s / 2 for c, s in zip(b["center"], b["size"])], [c + s / 2 for c, s in zip(b["center"], b["size"])]) for b in data["boxes"]]

    def open_ground(x, z):
        spot = ground.top(x, z)
        if spot is None or spot[2] < 0.9 or not any(word in spot[1] for word in SOFT):
            return None
        around = [ground.top(x + a, z + b) for a, b in ((0.16, 0), (-0.16, 0), (0, 0.16), (0, -0.16))]
        if any(other is None or other[0] < spot[0] - 0.07 for other in around) or any(math.hypot(x - a, z - b) < r for a, b, r in busy):
            return None
        # Nothing on a step or a table that only has the color of the ground, and nothing under an awning without a model
        if any(low[0] < x < high[0] and low[2] < z < high[2] and high[1] > spot[0] + 0.15 for low, high in boxes):
            return None
        return spot[0]

    def by_wall(x, z, y):
        """Direction to the wall beside a place, or None."""
        ways = [t for t in np.linspace(0, 2 * math.pi, 13)[:-1] if (other := ground.top(x + math.cos(t) * 0.42, z + math.sin(t) * 0.42)) is not None and other[0] > y + 0.35]
        return math.atan2(sum(math.sin(t) for t in ways), sum(math.cos(t) for t in ways)) if ways else None

    made = []
    for kind, (groups, walls, size) in recipe["kinds"].items():
        done = 0
        for _ in range(groups * 500):
            if done == groups:
                break
            x, z = rng.uniform(-reach[0], reach[0]), rng.uniform(-reach[1], reach[1])
            y = open_ground(x, z)
            if y is None:
                continue
            wall = by_wall(x, z, y)
            if wall is None if rng.random() < walls else float(fractal(np.array([x]), np.array([z]), 14, 5, 2)[0]) < 0.1:
                continue
            # A clump is 1 m long and lies along the wall. Where there is no room for it, a single plant stands.
            along = wall + math.pi / 2 if wall is not None else rng.uniform(0, 6.28)
            ends = [open_ground(x + math.cos(along) * d, z + math.sin(along) * d) for d in (-0.45, -0.22, 0.22, 0.45)]
            part = rng.randrange(len(HEIGHTS[kind]))
            scale = min(HIGHEST / HEIGHTS[kind][part], size * rng.uniform(0.75, 1.25))
            name_of_part, yaw = f"{kind}_{part + 1}", rng.randrange(360)
            if kind not in ("stones", "rooibos") and all(end is not None and abs(end - y) < 0.05 for end in ends):
                name_of_part, yaw = f"{kind}_clump_{rng.randint(1, 4)}", round(-math.degrees(along)) % 360
                scale = min(HIGHEST / (max(HEIGHTS[kind]) * 1.05), size * rng.uniform(0.8, 1.15))
            elif kind not in ("stones", "rooibos") and rng.random() < 0.5:
                continue
            done += 1
            busy.append((x, z, 0.3))
            made.append({"model": f"assets/plants/{kind}.glb", "part": name_of_part, "position": [round(x, 2), round(y, 3), round(z, 2)], "yaw": yaw, "scale": round(scale, 2)})
    for x, y, z in crowns(model, (46, 40)) if recipe["palms"] else ():
        made.append({"model": "assets/plants/palm.glb", "part": f"palm_{rng.randint(1, 3)}", "position": [round(float(x), 2), round(float(y), 2), round(float(z), 2)], "yaw": rng.randrange(360), "scale": round(rng.uniform(0.88, 1.05), 2)})
        # Some old leaves lie below the tree.
        for _ in range(12 if rng.random() < 0.8 else 0):
            angle, away = rng.uniform(0, 6.28), rng.uniform(0.7, 2.2)
            a, b = x + math.cos(angle) * away, z + math.sin(angle) * away
            level = open_ground(a, b)
            if level is not None:
                made.append({"model": "assets/plants/palm.glb", "part": f"fallen_{rng.randint(1, 2)}", "position": [round(float(a), 2), round(level + 0.01, 3), round(float(b), 2)], "yaw": rng.randrange(360), "scale": round(rng.uniform(0.7, 1.1), 2)})
                break
    return made


def main():
    mod = sys.argv[1]
    for name in sys.argv[2:] or MAPS:
        path = os.path.join(mod, "maps", f"{name}.json")
        with open(path, encoding="utf-8") as file:
            old = file.read()
        data = json.loads(old)
        kept = [thing for thing in data.get("details", []) if not thing["model"].startswith("assets/plants/")]
        made = lay(name, data, os.path.join(mod, data["model"]))
        if len(kept) + len(made) > MOST:
            made = [thing for thing in made if "palm_" in thing["part"]] + [thing for thing in made if "palm_" not in thing["part"]]
            made = made[:MOST - len(kept)]
        text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", old, flags=re.MULTILINE | re.DOTALL)
        lines = ",\n".join("    " + json.dumps(thing) for thing in kept + made)
        text = text.replace('  "boxes": [', f'  "details": [\n{lines}\n  ],\n  "boxes": [', 1)
        after = json.loads(text)
        assert {k: v for k, v in after.items() if k != "details"} == {k: v for k, v in data.items() if k != "details"}, "only the details may change"
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)
        counts = {}
        for thing in made:
            counts[thing["part"].rsplit("_", 1)[0]] = counts.get(thing["part"].rsplit("_", 1)[0], 0) + 1
        print(name, "kept", len(kept), "laid", counts)


main()
