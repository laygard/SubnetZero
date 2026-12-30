"""Finds the lamps in the model of a map and lets those under a roof shine: lamps.py mods/base map ...

Writes them into "light" of the map. Only lamps from the materials "lamp" and "glow" count, the small "led" does not.
"""
import json
import os
import re
import struct
import sys

import numpy as np

APART = 2.6  # Lamps closer than this count as one.
MOST = 60


def triangles(path, names=("lamp", "glow")):
    """Centers and areas of all triangles with these materials."""
    with open(path, "rb") as file:
        data = file.read()
    length = struct.unpack_from("<I", data, 12)[0]
    root, binary = json.loads(data[20:20 + length]), data[28 + length:]

    def read(index):
        accessor = root["accessors"][index]
        view = root["bufferViews"][accessor["bufferView"]]
        kind = {5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[accessor["componentType"]]
        width = {"SCALAR": 1, "VEC3": 3}[accessor["type"]]
        start, step = view.get("byteOffset", 0) + accessor.get("byteOffset", 0), view.get("byteStride", 0) or np.dtype(kind).itemsize * width
        return np.ndarray((accessor["count"], width), kind, binary, start, (step, np.dtype(kind).itemsize))

    found = []
    for shape in root["meshes"]:
        for part in shape["primitives"]:
            if root["materials"][part["material"]]["name"] in names:
                corners = read(part["attributes"]["POSITION"])[read(part["indices"])[:, 0]].reshape(-1, 3, 3).astype(float)
                area = np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=1) / 2
                found.append(np.column_stack((corners.mean(axis=1), area)))
    return np.concatenate(found) if found else np.zeros((0, 4))


def lamps(path, boxes):
    """Position and share of every lamp with a roof above it."""
    groups = []
    for x, y, z, area in triangles(path):
        near = next((g for g in groups if np.linalg.norm(g[0] / g[1] - (x, y, z)) < APART), None)
        if near is None:
            groups.append([np.array((x, y, z)) * area, area])
        else:
            near[0] += np.array((x, y, z)) * area
            near[1] += area
    result = []
    for total, area in groups:
        x, y, z = place = total / max(area, 1e-9)
        above = [low[1] for low, high in boxes if low[0] < x < high[0] and low[2] < z < high[2] and high[1] > y and y - 0.3 < low[1] < y + 2.5]
        # Far enough below the ceiling, or it would only light up a small spot there.
        if above:
            result.append((np.array((x, min(y, min(above)) - 0.45, z)), area))
    return result


def main():
    base = sys.argv[1]
    for name in sys.argv[2:]:
        path = os.path.join(base, "maps", f"{name}.json")
        with open(path, encoding="utf-8") as file:
            text = file.read()
        root = json.loads(text)
        boxes = [(np.array(b["center"]) - np.array(b["size"]) / 2, np.array(b["center"]) + np.array(b["size"]) / 2) for b in root["boxes"] if max(b["size"][1:2]) < 20]
        found = sorted(lamps(os.path.join(base, root["model"]), boxes), key=lambda lamp: -lamp[1])[:MOST]
        light = {key: value for key, value in root.get("light", {}).items() if key != "lamps"}
        light["lamps"] = [{"position": [round(float(v), 2) for v in place], "range": 7} for place, _ in found]
        line = f'  "light": {json.dumps(light)}'
        old = re.search(r'^  "light": \{.*?\}(?=,?$)', text, re.MULTILINE | re.DOTALL)
        text = text.replace(old.group(0), line) if old else re.sub(r'(\n  "model": "[^"]*",)', lambda match: match.group(1) + "\n" + line + ",", text, count=1)
        if json.loads(text)["light"] != light:
            raise SystemExit(f"{path}: the light could not be written")
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)
        print(name, len(found), "lamps under a roof")


if __name__ == "__main__":
    main()
