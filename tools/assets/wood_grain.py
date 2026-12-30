"""Tells the game which way the grain of a piece of wood runs. The photographed boards lie, but posts and doors stand.

Usage: python wood_grain.py <model.glb> ...
geometry.py does it for every new model. This program adds it to models that are finished, their size stays the same.
The alpha of the corners holds it, wood is never transparent: 1 as it is, 0.75 along z, 0.5 upright. See WorldSurface.cs.
"""
import json
import struct
import sys

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

WOOD = "base:crate"
UPRIGHT, ALONG_Z, PLAIN = 0.5, 0.75, 1.0
# How much longer than wide a piece has to be
LONGER = 1.25


def grain(positions, faces):
    """Alpha for every corner. Triangles that share corners belong to one piece."""
    _, same = np.unique(np.round(positions, 3), axis=0, return_inverse=True)
    same, faces = same.reshape(-1), np.asarray(faces).reshape(-1, 3)
    links = same[np.concatenate([faces[:, :2], faces[:, 1:]])]
    count = same.max() + 1
    _, piece = connected_components(coo_matrix((np.ones(len(links)), links.T), (count, count)), False)
    piece = piece[same]
    low, high = np.full((piece.max() + 1, 3), np.inf), np.full((piece.max() + 1, 3), -np.inf)
    np.minimum.at(low, piece, positions)
    np.maximum.at(high, piece, positions)
    x, y, z = (high - low).T
    way = np.where(y > LONGER * np.maximum(x, z), UPRIGHT, np.where(z > LONGER * x, ALONG_Z, PLAIN))
    return way[piece]


def update(path):
    with open(path, "rb") as file:
        data = bytearray(file.read())
    length = struct.unpack("<I", data[12:16])[0]
    root, body = json.loads(data[20:20 + length]), 28 + length

    def view(number, kind, wide):
        accessor = root["accessors"][number]
        part = root["bufferViews"][accessor["bufferView"]]
        start, stride = body + part.get("byteOffset", 0) + accessor.get("byteOffset", 0), part.get("byteStride", 0) or wide * np.dtype(kind).itemsize
        return np.ndarray((accessor["count"], wide), kind, data, start, (stride, np.dtype(kind).itemsize))

    turned = 0
    for mesh in root["meshes"]:
        for part in mesh["primitives"]:
            if root["materials"][part["material"]]["name"] != WOOD:
                continue
            colors = root["accessors"][part["attributes"]["COLOR_0"]]
            assert colors["componentType"] == 5121 and colors["type"] == "VEC4", path
            kind = {5123: "<u2", 5125: "<u4"}[root["accessors"][part["indices"]]["componentType"]]
            way = grain(np.array(view(part["attributes"]["POSITION"], "<f4", 3)), view(part["indices"], kind, 1).astype(int))
            view(part["attributes"]["COLOR_0"], "u1", 4)[:, 3] = (way * 255 + 0.5).astype(np.uint8)
            turned += (way < 1).mean() * len(way)
    with open(path, "wb") as file:
        file.write(data)
    print(path, "corners turned:", round(turned))


if __name__ == "__main__":
    for path in sys.argv[1:]:
        update(path)
