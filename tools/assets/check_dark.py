"""Finds parts of a figure whose baked shade is nearly black, because they are inside out or hidden. Usage: python check_dark.py <figure.glb ...>

The game multiplies the light of the surroundings with that shade, so such a patch or pocket is a black hole in the picture.
Previews with direct light do not show it. Parts below others, like a collar under a helmet, are dark for a good reason.
"""
import io
import json
import struct
import sys

import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

TYPES = {5126: "<f4", 5122: "<i2", 5123: "<u2", 5121: "u1", 5125: "<u4"}
COUNTS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
DARK = 60
SMALLEST = 40e-4


def check(path):
    with open(path, "rb") as file:
        data = file.read()
    length = struct.unpack("<I", data[12:16])[0]
    model, body = json.loads(data[20:20 + length]), data[28 + length:]

    def part_of(view):
        view = model["bufferViews"][view]
        return body[view.get("byteOffset", 0):view.get("byteOffset", 0) + view["byteLength"]]

    def values(number):
        entry = model["accessors"][number]
        width = COUNTS[entry["type"]]
        return np.frombuffer(part_of(entry["bufferView"]), TYPES[entry["componentType"]], entry["count"] * width, entry.get("byteOffset", 0)).reshape(-1, width)

    picture = next(image for image in model["images"] if image["name"].endswith("orm"))
    shade = np.asarray(Image.open(io.BytesIO(part_of(picture["bufferView"]))))[:, :, 0].astype(int)
    for mesh in model["meshes"]:
        for surface in mesh["primitives"]:
            points = values(surface["attributes"]["POSITION"])
            faces = values(surface["indices"]).reshape(-1, 3).astype(int)
            _, same = np.unique(points.round(5), axis=0, return_inverse=True)
            joined = same.ravel()[faces]
            count = joined.max() + 1
            edges = np.r_[joined[:, :2], joined[:, 1:]]
            _, label = connected_components(coo_matrix((np.ones(len(edges)), edges.T), (count, count)), directed=False)
            label = label[joined[:, 0]]
            corners = points[faces]
            normal = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]) / 2
            area = np.linalg.norm(normal, axis=1)
            place = (values(surface["attributes"]["TEXCOORD_0"])[faces].mean(axis=1) * shade.shape[0]).astype(int).clip(0, shade.shape[0] - 1)
            light = shade[place[:, 1], place[:, 0]]
            for number in np.unique(label):
                mine = label == number
                if area[mine].sum() > SMALLEST and np.average(light[mine], weights=area[mine] + 1e-12) < DARK:
                    print(f"  {model['materials'][surface['material']]['name']:9} {area[mine].sum() * 1e4:5.0f} cm2, light {np.average(light[mine], weights=area[mine] + 1e-12):3.0f} of 255,"
                          f" at {corners[mine].mean(axis=(0, 1)).round(2)}, faces {(normal[mine].sum(axis=0) / area[mine].sum()).round(1)}")


for figure in sys.argv[1:]:
    print(figure)
    check(figure)
