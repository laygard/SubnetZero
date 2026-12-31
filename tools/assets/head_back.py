"""Puts the head of a finished figure back over its shoulders.

Usage: python head_back.py <figure.glb> [...]
The man that raider, raider_3, zombie and zombie_3 come from holds his head further ahead than the others, zombie_2 and zombie_4 a little,
and figure_fit.py keeps that.
Aiming bends the back forward as well, so his neck looked twice as long as it is. This runs after figure_fit.py and changes only points
and their directions, neither bones nor pictures. A head that is already in its place is left alone.
"""
import json
import struct
import sys

import numpy as np

# In meters, in the space of the file: up is +Y, the figure looks towards -Z. Where the face of the soldier and the hiker is.
FACE, CHIN, CHEST, SHOULDER = -0.165, 1.57, 1.43, (0.11, 0.18)
KINDS = {"VEC3": 3, "VEC4": 4}


def smooth(value, low, high):
    share = np.clip((value - low) / (high - low), 0, 1)
    return share * share * (3 - 2 * share)


def moved(points, way):
    """The head and everything above the chin moves as one, the neck follows, the shoulders stay."""
    aside = smooth(np.abs(points[:, 0]), *SHOULDER) * (1 - smooth(points[:, 1], 1.5, CHIN))
    result = points.copy()
    result[:, 2] += way * smooth(points[:, 1], CHEST, CHIN) * (1 - aside)
    return result


def fix(path):
    with open(path, "rb") as file:
        data = file.read()
    size = struct.unpack("<I", data[12:16])[0]
    tree, content = json.loads(data[20:20 + size]), bytearray(data[28 + size:])

    def table(index):
        entry = tree["accessors"][index]
        view = tree["bufferViews"][entry["bufferView"]]
        assert entry["componentType"] == 5126 and "byteStride" not in view
        wide = KINDS[entry["type"]]
        return np.frombuffer(content, "<f4", entry["count"] * wide, view.get("byteOffset", 0) + entry.get("byteOffset", 0)).reshape(-1, wide)

    parts = [part["attributes"] for mesh in tree["meshes"] for part in mesh["primitives"]]
    places = np.vstack([table(part["POSITION"]) for part in parts])
    face = places[(np.abs(places[:, 0]) < 0.03) & (np.abs(places[:, 1] - 1.62) < 0.012), 2].min()
    way = FACE - face
    if way < 0.01:
        print(f"{path}: in its place ({face:.3f})")
        return
    done = set()
    for part in parts:
        if part["POSITION"] in done:
            continue
        done.add(part["POSITION"])
        points = table(part["POSITION"])
        before = points.astype(float)
        after = moved(before, way)
        # How the movement stretches the space around every point
        step = 1e-4
        change = np.stack([(moved(before + np.eye(3)[i] * step, way) - after) / step for i in range(3)], axis=2)
        points[:] = after
        if "NORMAL" in part:
            normals = table(part["NORMAL"])
            turned = np.einsum("nji,nj->ni", np.linalg.inv(change), normals.astype(float))
            normals[:] = turned / np.linalg.norm(turned, axis=1, keepdims=True)
        if "TANGENT" in part:
            tangents = table(part["TANGENT"])
            turned = np.einsum("nij,nj->ni", change, tangents[:, :3].astype(float))
            tangents[:, :3] = turned / np.maximum(np.linalg.norm(turned, axis=1, keepdims=True), 1e-9)
        entry = tree["accessors"][part["POSITION"]]
        entry["min"], entry["max"] = points.min(axis=0).tolist(), points.max(axis=0).tolist()
    text = json.dumps(tree, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as file:
        file.write(struct.pack("<4sII", b"glTF", 2, 28 + len(text) + len(content)) + struct.pack("<I4s", len(text), b"JSON") + text + struct.pack("<I4s", len(content), b"BIN\0") + content)
    print(f"{path}: {way * 100:.1f} cm back")


if __name__ == "__main__":
    for name in sys.argv[1:]:
        fix(name)
