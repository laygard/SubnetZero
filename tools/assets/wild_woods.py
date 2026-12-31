"""Lays woods, hedges and single trees on the hills around a map: thousands of pictures of trees, two triangles each (FarTrees.cs).

Usage: python3 tools/assets/wild_woods.py mods/base MAP ...
It reads the ground from the finished model, so the model stays as it is. Running it again replaces its own trees and keeps all others,
it knows its own by their tints. Trees stand only where somebody on the map could see them, never on roofs, roads, water or other trees.
"""
import json
import math
import os
import re
import sys

import numpy as np

from map_finish import fractal, parcels, woods

# Only these woods have exactly these colors.
TINTS = ["#46532e", "#4f5d33", "#59673a", "#5e6640", "#687442", "#737c4d"]
NEAR = 62  # meters beyond the border, closer ones would look flat
CELL = 2.0

# share: more or less wood, needles: part of the trees that are conifers, size: height of the trees, field: width of the fields between
# the hedges, most: number of trees, seed: another number gives another landscape
MAPS = {
    "borgo": dict(share=0.0, needles=0.12, size=(6, 11), field=52, most=3200, seed=11),
    "freibad": dict(share=0.12, needles=0.3, size=(8, 14), field=60, most=3200, seed=23),
    "freight_yard": dict(share=0.05, needles=0.3, size=(8, 14), field=64, most=2800, seed=37),
    "fischerdorf": dict(share=0.0, needles=0.25, size=(5, 10), field=44, most=2600, seed=41),
    "power_plant": dict(share=0.1, needles=0.5, size=(9, 16), field=64, most=2800, seed=53),
    "arena": dict(share=0.1, needles=0.4, size=(8, 15), field=60, most=2600, seed=67),
}


def ground_of(model):
    """The land far away: corners of its triangles, their colors as on the screen, and the cells where something else stands."""
    corners, tones, taken = [], [], set()
    for material, positions, colors in read_land(model):
        if material == "far":
            corners.append(positions)
            tones.append(colors)
        else:
            outside = positions[np.abs(positions[..., [0, 2]]).max((1, 2)) > 70]
            for share in ((1, 0, 0), (0, 1, 0), (0, 0, 1), (0.34, 0.33, 0.33), (0.5, 0.5, 0), (0, 0.5, 0.5), (0.5, 0, 0.5)):
                spots = np.einsum("j,ijk->ik", share, outside)[:, [0, 2]]
                taken |= set(map(tuple, np.unique(np.floor(spots / CELL).astype(int), axis=0)))
    return np.concatenate(corners), np.concatenate(tones), taken


def read_land(path):
    """(material, corners of every triangle, their colors 0 to 1) for each part of a model."""
    import struct
    with open(path, "rb") as file:
        data = file.read()
    size = struct.unpack("<I", data[12:16])[0]
    document, body = json.loads(data[20:20 + size]), 28 + size
    kinds = {5120: np.int8, 5121: np.uint8, 5122: np.int16, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}

    def read(number):
        entry = document["accessors"][number]
        view = document["bufferViews"][entry["bufferView"]]
        kind, wide = np.dtype(kinds[entry["componentType"]]), {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[entry["type"]]
        step = view.get("byteStride", kind.itemsize * wide)
        start = body + view.get("byteOffset", 0) + entry.get("byteOffset", 0)
        values = np.ndarray((entry["count"], wide), kind, data, start, (step, kind.itemsize)).astype(float)
        return values / np.iinfo(kind).max if entry.get("normalized") else values

    for node in document["nodes"]:
        if "mesh" not in node:
            continue
        assert not {"rotation", "matrix", "scale"} & set(node), "maps have no turned parts"
        for part in document["meshes"][node["mesh"]]["primitives"]:
            faces = read(part["indices"]).astype(int).reshape(-1, 3)
            positions = read(part["attributes"]["POSITION"]) + np.array(node.get("translation", (0, 0, 0)))
            colors = read(part["attributes"]["COLOR_0"])[:, :3] if "COLOR_0" in part["attributes"] else np.ones((len(positions), 3))
            yield document["materials"][part["material"]]["name"], positions[faces], colors[faces]


def scatter(corners, tones, rng, spacing):
    """Even random places on triangles: (place, normal, color)."""
    normal = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    area = np.linalg.norm(normal, axis=1) / 2
    count = rng.poisson(area / spacing ** 2)
    chosen = np.repeat(np.arange(len(corners)), count)
    a, b = rng.random(len(chosen)), rng.random(len(chosen))
    a, b = np.where(a + b > 1, 1 - a, a), np.where(a + b > 1, 1 - b, b)
    weights = np.stack([1 - a - b, a, b], 1)
    normal = normal / np.maximum(area[:, None] * 2, 1e-9)
    return np.einsum("ij,ijk->ik", weights, corners[chosen]), normal[chosen], np.einsum("ij,ijk->ik", weights, tones[chosen])


def grow(name, model, half, old, recipe):
    rng = np.random.default_rng(recipe["seed"])
    corners, tones, taken = ground_of(model)
    # Upright, small or dark parts are trees and houses, not land.
    up = np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0])
    size = np.linalg.norm(up, axis=1)
    up = np.where(up[:, 1:2] < 0, -up, up)
    land = (size > 4) & (up[:, 1] > 0.72 * size)
    middle = corners.mean(1)
    for place in middle[~land & (size > 0.02) & (up[:, 1] < 0.3 * size)]:
        taken.add((math.floor(place[0] / CELL), math.floor(place[2] / CELL)))
    places, normal, color = scatter(corners[land], tones[land], rng, 3.2)
    x, y, z = places.T
    beyond = np.maximum(np.abs(x) - half[0], np.abs(z) - half[1])
    keep = (beyond > NEAR) & (np.hypot(x, z) < 460) & (y > -30)
    # Nothing grows on water, grey stone or red roofs.
    red, green, blue = color.T
    keep &= (np.maximum(red, green) - blue > 0.16 * np.maximum(red, green)) & (red < green * 1.75)
    # Slopes that look away from the map would only cost.
    normal = np.where(normal[:, 1:2] < 0, -normal, normal)
    eye = np.array((0, 14, 0)) - places
    keep &= (normal * eye).sum(1) > -0.03 * np.linalg.norm(eye, axis=1)

    wood = woods(x, z, recipe["seed"], recipe["share"])
    _, edge = parcels(x + 9 * fractal(x, z, 60, recipe["seed"] + 1, 2), z, recipe["field"], recipe["seed"] + 2)
    hedge = (edge < 1.6) & (fractal(x, z, 45, recipe["seed"] + 3, 2) > -0.25)
    alone = rng.random(len(x)) < 0.006
    keep &= (wood > rng.random(len(x)) * 0.9 + 0.1) | hedge | alone
    order = rng.permutation(np.flatnonzero(keep))

    grid, trees = {}, []
    for row in old:
        grid.setdefault((int(row[0] // 8), int(row[2] // 8)), []).append((row[0], row[2], row[3] * 0.4))
    low, high = recipe["size"]
    tint = np.clip((fractal(x, z, 30, recipe["seed"] + 5, 2) * 0.5 + 0.5 + rng.normal(0, 0.2, len(x))) * len(TINTS), 0, len(TINTS) - 1).astype(int)
    needles = fractal(x, z, 70, recipe["seed"] + 6, 2) * 0.5 + 0.5 + rng.normal(0, 0.12, len(x)) < recipe["needles"]
    for i in order:
        cell = (math.floor(x[i] / CELL), math.floor(z[i] / CELL))
        if any((cell[0] + a, cell[1] + b) in taken for a in (-2, -1, 0, 1, 2) for b in (-2, -1, 0, 1, 2)):
            continue
        tall = rng.uniform(low, high) * (0.62 if hedge[i] and wood[i] < 0.2 else 1)
        # Crowns in a wood touch each other. Far away fewer and bigger trees look the same.
        away = math.hypot(x[i], z[i])
        # One that stands alone before the sky must not be a giant.
        tall *= 1 + 0.35 * max(0, min(1, (away - 180) / 200)) if wood[i] > 0.5 else 1 - 0.2 * max(0, min(1, (away - 180) / 200))
        room = tall * 0.42
        spot = (int(x[i] // 8), int(z[i] // 8))
        if any(math.hypot(x[i] - a, z[i] - b) < (room + r) * 0.8 for u in (-1, 0, 1) for v in (-1, 0, 1) for a, b, r in grid.get((spot[0] + u, spot[1] + v), ())):
            continue
        grid.setdefault(spot, []).append((x[i], z[i], room))
        kind = 2 + int(rng.integers(0, 2)) if needles[i] else int(rng.random() < 0.3)
        trees.append((away, [round(float(x[i]), 1), round(float(y[i]) - 0.2, 1), round(float(z[i]), 1), round(tall * (1.35 if needles[i] else 1), 1), kind, int(rng.integers(0, 360)), int(tint[i])]))
    print(f"   {name}: {len(trees)} places for trees")
    if len(trees) > recipe["most"]:
        # The far ones go first, but not all of them.
        weight = np.array([1 / (120 + t[0]) for t in trees])
        chosen = rng.choice(len(trees), recipe["most"], replace=False, p=weight / weight.sum())
        trees = [trees[i] for i in sorted(chosen)]
    return [row for _, row in sorted(trees, key=lambda t: t[0])]


def run(mod, name):
    path = f"{mod}/maps/{name}.json"
    with open(path, encoding="utf-8") as file:
        text = file.read()
    data = json.loads(text)
    forest = data.get("forest", {"tints": [], "trees": []})
    own = {i for i, tint in enumerate(forest["tints"]) if tint in TINTS}
    tints = [t for t in forest["tints"] if t not in TINTS]
    old = [[*row[:6], tints.index(forest["tints"][row[6]])] for row in forest["trees"] if row[6] not in own]
    half = [min(60, max(abs(box["center"][axis]) + box["size"][axis] / 2 for box in data["boxes"])) for axis in (0, 2)]
    fresh = grow(name, f"{mod}/{data['model']}", half, old, MAPS[name])
    rows = [json.dumps(row) for row in old] + [json.dumps([*row[:6], row[6] + len(tints)]) for row in fresh]
    lines = ",\n".join("    " + ", ".join(rows[i:i + 6]) for i in range(0, len(rows), 6))
    block = f'  "forest": {{"look": "base:far_trees", "tints": {json.dumps(tints + TINTS)}, "trees": [\n{lines}\n  ]}},\n'
    text = re.sub(r'^  "forest": \{.*?^  \]\},\n', "", text, flags=re.MULTILINE | re.DOTALL)
    before = '  "details": [' if '\n  "details": [' in text else '  "boxes": ['
    text = text.replace("\n" + before, "\n" + block + before, 1)
    after = json.loads(text)
    assert {k: v for k, v in after.items() if k != "forest"} == {k: v for k, v in data.items() if k != "forest"}, "only the forest may change"
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)
    print(f"{name}: {len(old)} trees kept, {len(fresh)} laid, {os.path.getsize(path) // 1024} KB")


if __name__ == "__main__":
    for each in sys.argv[2:]:
        run(sys.argv[1], each)
