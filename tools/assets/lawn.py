"""Writes where blades of grass grow on a map, how long they are and which color the ground below them has.

Usage: python lawn.py [map ...]
Reads the finished model of the map, so run it after every new build of it. Grass grows wherever a surface called base:grass lies
flat and nothing covers it. The picture has two halves: length of the blades (red) and height of the ground (green, blue) on the
left, color of the ground on the right. See MapLawn and GrassField.cs.
"""
import json
import os
import re
import struct
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

MAPS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "maps")
# How far the grass goes from the middle of the map in meters, length of mown grass and at the edges as part of the longest one
PLANS = {"freibad": (42, 0.5, 0.8)}
FLAT = ("decals", "markings", "wear", "scars", "leaves", "fronds", "weeds", "wire", "far", "cloth")
CELL = 0.2


def surfaces(path):
    """Corners with their colors of all triangles, by the name of the material."""
    with open(path, "rb") as file:
        data = file.read()
    length = struct.unpack("<I", data[12:16])[0]
    root, body = json.loads(data[20:20 + length]), 28 + length

    def read(number):
        accessor = root["accessors"][number]
        view = root["bufferViews"][accessor["bufferView"]]
        kind = {5121: "u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[accessor["componentType"]]
        wide = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[accessor["type"]]
        start, stride = body + view.get("byteOffset", 0) + accessor.get("byteOffset", 0), view.get("byteStride", 0) or wide * np.dtype(kind).itemsize
        raw = np.ndarray((accessor["count"], wide), kind, data, start, (stride, np.dtype(kind).itemsize))
        return raw / {5121: 255, 5122: 32767, 5123: 65535}[accessor["componentType"]] if accessor.get("normalized") else raw.astype(float)

    for node in root["nodes"]:
        for part in root["meshes"][node["mesh"]]["primitives"] if "mesh" in node else ():
            corners = read(part["attributes"]["POSITION"]) * node.get("scale", (1, 1, 1)) + node.get("translation", (0, 0, 0))
            colors = read(part["attributes"]["COLOR_0"])[:, :3] if "COLOR_0" in part["attributes"] else np.ones((len(corners), 3))
            order = read(part["indices"]).astype(int).reshape(-1, 3)
            yield root["materials"][part["material"]]["name"], corners[order], colors[order]


def fill(corners, colors, reach, size, use):
    """Calls use(rows, columns, height, color) with the cells below every triangle that does not stand upright."""
    a, b, c = np.moveaxis(corners, 1, 0)
    whole = (b[:, 0] - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (b[:, 2] - a[:, 2])
    low, high = corners.min(1), corners.max(1)
    for i in np.where((abs(whole) > 1e-6) & (high[:, 0] > -reach) & (low[:, 0] < reach) & (high[:, 2] > -reach) & (low[:, 2] < reach))[0]:
        x0, z0 = (max(0, int((low[i, k] + reach) / CELL - 0.5)) for k in (0, 2))
        x1, z1 = (min(size, int((high[i, k] + reach) / CELL + 1.5)) for k in (0, 2))
        z, x = np.mgrid[z0:z1, x0:x1]
        px, pz = (x + 0.5) * CELL - reach, (z + 0.5) * CELL - reach
        v = ((px - a[i, 0]) * (c[i, 2] - a[i, 2]) - (c[i, 0] - a[i, 0]) * (pz - a[i, 2])) / whole[i]
        w = ((b[i, 0] - a[i, 0]) * (pz - a[i, 2]) - (px - a[i, 0]) * (b[i, 2] - a[i, 2])) / whole[i]
        inside = (v >= -1e-6) & (w >= -1e-6) & (v + w <= 1 + 1e-6)
        if inside.any():
            v, w = v[inside], w[inside]
            use(z[inside], x[inside], a[i, 1] + v * (b[i, 1] - a[i, 1]) + w * (c[i, 1] - a[i, 1]), colors[i, 0] + v[:, None] * (colors[i, 1] - colors[i, 0]) + w[:, None] * (colors[i, 2] - colors[i, 0]))


def noise(size, cells, rng):
    return ndimage.zoom(rng.uniform(-1, 1, (cells, cells)), size / cells, order=3)[:size, :size]


def lawn(name, model):
    reach, mown, wild = PLANS[name]
    size = round(2 * reach / CELL)
    ground, color, covered = np.full((size, size), np.inf), np.zeros((size, size, 3)), np.zeros((size, size), bool)
    parts = list(surfaces(model))

    def grow(z, x, y, tint):
        # The lowest grass counts, hedges are made of the same.
        lower = y < ground[z, x]
        ground[z[lower], x[lower]], color[z[lower], x[lower]] = y[lower], tint[lower]

    def cover(z, x, y, _):
        covered[z, x] |= (y > ground[z, x] - 0.01) & (y < ground[z, x] + 0.6)

    for material, corners, colors in parts:
        if material == "base:grass":
            up = -np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])[:, 1]
            size2 = np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=1)
            level = abs(up) > 0.9 * size2
            fill(corners[level], colors[level], reach, size, grow)
    for material, corners, colors in parts:
        if material not in FLAT and material != "base:grass":
            fill(corners, colors, reach, size, cover)
    grows = np.isfinite(ground) & ~covered
    # What stands upright or is thinner than a cell stops the mower too, there the grass is long.
    posts = np.zeros((size, size), bool)
    for material, corners, _ in parts:
        if material in ("decals", "markings", "wear", "scars", "far", "leaves", "fronds", "cloth"):
            continue
        steep = np.ptp(corners[:, :, 1], axis=1) > 0.15
        for share in np.linspace(0, 1, 9):
            for first, second in ((0, 1), (1, 2), (2, 0)):
                p = corners[steep, first] * (1 - share) + corners[steep, second] * share
                z, x = ((p[:, 2] + reach) / CELL).astype(int), ((p[:, 0] + reach) / CELL).astype(int)
                there = (z >= 0) & (x >= 0) & (z < size) & (x < size)
                z, x, y = z[there], x[there], p[there, 1]
                low = y < np.where(np.isfinite(ground[z, x]), ground[z, x], 0) + 0.4
                posts[z[low], x[low]] = True
    rng = np.random.default_rng(11)
    far = ndimage.distance_transform_edt(~posts) * CELL
    edge = np.clip(1 - far / 0.45, 0, 1) ** 0.8 * np.clip(0.75 + 0.6 * noise(size, size // 6, rng), 0.2, 1)
    uneven = 1 + 0.16 * noise(size, size // 12, rng) + 0.12 * noise(size, size // 3, rng)
    long = np.maximum(mown * uneven, wild * edge)
    # Feet have worn it down in places
    bare = np.clip(1.6 * noise(size, size // 22, rng) - 0.75, 0, 1) * (edge < 0.2)
    long *= 1 - 0.5 * bare
    # Shorter along paths and stones
    long *= np.where(ndimage.distance_transform_edt(grows) < 1.5, 0.8, 1)
    long = np.clip(long, 0, 1) * grows
    level = np.clip((np.where(np.isfinite(ground), ground, 0) + 32) / 64 * 65535, 0, 65535).astype(int)
    left = np.dstack([(long * 255).round().astype(int), level >> 8, level & 255])
    # Stored as a root, the game squares it and doubles it, so 1 becomes 0.7.
    right = (np.sqrt(np.clip(color / 2, 0, 1)) * 255).round().astype(int)
    print(name, "grass on", round(grows.sum() * CELL ** 2), "m2")
    return np.hstack([left, right]).astype(np.uint8), reach


def main():
    for name in sys.argv[1:] or PLANS:
        path = os.path.join(MAPS, f"{name}.json")
        with open(path, encoding="utf-8") as file:
            text = file.read()
        picture, reach = lawn(name, os.path.join(MAPS, "..", json.loads(text)["model"]))
        Image.fromarray(picture).save(os.path.join(MAPS, "..", "assets", "maps", f"{name}_lawn.png"), optimize=True)
        text = re.sub(r'^  "lawn": .*\n', "", text, flags=re.MULTILINE)
        text = text.replace('  "looks": {', f'  "lawn": {{"picture": "assets/maps/{name}_lawn.png", "look": "base:lawn", "reach": {reach}}},\n  "looks": {{', 1)
        json.loads(text)
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)


if __name__ == "__main__":
    main()
