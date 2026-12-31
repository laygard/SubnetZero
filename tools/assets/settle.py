"""Lets everything on the maps stand on what is seen below it, not above it.

Usage: python settle.py [map ...]
Things stand on the collision of the map. A crate with a sunken lid or a box of apples looks lower than that, so whatever stands
on it would float. This measures the gap between the models. Loose decoration is drawn lower by it ("sink"), for details the
position changes. What hangs on a wall or below a ceiling has a larger gap and stays. Runs after decor.py, details.py and every
new model of a map or a prop.
"""
import json
import os
import re
import sys

import numpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rounder

BASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../mods/base")
LEAST, MOST = 0.004, 0.06
# On another thing the gap grows by as much as that one was lowered, and by the ones below it.
STACKED = 0.16
# These have their own place in the air or in the ground.
KEPT = ("weed", "site_fence", "lamp", "chandelier", "coat", "painting", "clock", "garlic", "wall", "fittings", "fruit_bowls")


def turned(node):
    if "matrix" in node:
        return numpy.array(node["matrix"]).reshape(4, 4).T
    x, y, z, w = node.get("rotation", (0, 0, 0, 1))
    place = numpy.eye(4)
    place[:3, :3] = numpy.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]) * numpy.array(node.get("scale", (1, 1, 1)))
    place[:3, 3] = node.get("translation", (0, 0, 0))
    return place


def triangles(path, wanted=""):
    """All triangles of a model, or of the one part with this name."""
    scene, blob = rounder.read(path)
    found = []

    def walk(index, place):
        node = scene["nodes"][index]
        place = place @ turned(node)
        if "mesh" in node and wanted in ("", node.get("name")):
            for part in scene["meshes"][node["mesh"]]["primitives"]:
                corners = rounder.values(scene, blob, part["attributes"]["POSITION"]) @ place[:3, :3].T + place[:3, 3]
                found.append(corners[rounder.values(scene, blob, part["indices"]).reshape(-1, 3).astype(int)])
        for child in node.get("children", []):
            walk(child, place)

    for index in scene["scenes"][scene.get("scene", 0)]["nodes"]:
        walk(index, numpy.eye(4))
    return numpy.concatenate(found) if found else numpy.zeros((0, 3, 3))


def highest(faces, x, z, below):
    """The highest surface at a place that is not above a height, and the number of its triangle."""
    a, b, c = faces[:, 0], faces[:, 1], faces[:, 2]
    area = (b[:, 0] - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (b[:, 2] - a[:, 2])
    with numpy.errstate(divide="ignore", invalid="ignore"):
        s = ((x - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (z - a[:, 2])) / area
        t = ((b[:, 0] - a[:, 0]) * (z - a[:, 2]) - (x - a[:, 0]) * (b[:, 2] - a[:, 2])) / area
        height = (a[:, 1] + s * (b[:, 1] - a[:, 1]) + t * (c[:, 1] - a[:, 1]))
        height[~((numpy.abs(area) > 1e-9) & (s >= 0) & (t >= 0) & (s + t <= 1) & (height < below))] = -numpy.inf
    return (height.max(), int(height.argmax())) if len(height) else (-numpy.inf, 0)


def settle(name):
    path = os.path.join(BASE, "maps", f"{name}.json")
    with open(path, encoding="utf-8") as file:
        text = file.read()
    data, models, things = json.loads(text), {}, []
    ground = triangles(os.path.join(BASE, data["model"]))
    ground = ground[numpy.abs(ground).max((1, 2)) < 120]
    for kind in ("details", "decor"):
        for number, thing in enumerate(data.get(kind, [])):
            info = thing
            if thing.get("model", "").endswith("_machines.glb"):
                continue  # parts of machines sit where they belong
            if kind == "decor":
                with open(os.path.join(BASE, "decor", thing["type"].split(":")[1] + ".json"), encoding="utf-8") as file:
                    info = json.load(file)
            key = (info.get("model", "").split(":")[-1], thing.get("part", ""))
            if not key[0] or "weed" in key[0]:
                continue
            if key not in models:
                models[key] = triangles(os.path.join(BASE, key[0]), key[1])
            angle = numpy.radians(thing.get("yaw", 0))
            sine, cosine = numpy.sin(angle), numpy.cos(angle)
            faces = models[key] * thing.get("scale", 1) @ numpy.array([[cosine, 0, sine], [0, 1, 0], [-sine, 0, cosine]]).T + thing["position"]
            if len(faces):
                things.append([kind, number, key, faces, "solids" in info or any(word in key[0] + key[1] for word in KEPT)])
    things.sort(key=lambda thing: thing[3][:, :, 1].min())
    owner = numpy.concatenate([numpy.full(len(ground), -1), *(numpy.full(len(thing[3]), index) for index, thing in enumerate(things))])
    every = numpy.concatenate([ground, *(thing[3] for thing in things)])
    low, high = every.min(1), every.max(1)
    rng, sunk, left = numpy.random.default_rng(1), {}, []
    for index, (kind, number, key, faces, kept) in enumerate(things):
        if kept:
            continue
        corners = faces.reshape(-1, 3)
        foot = corners[:, 1].min()
        points = corners[corners[:, 1] < foot + 0.012]
        if key[1] == "towel":
            # It hangs over the edge of a table and lies on it with its upper part.
            points = corners[corners[:, 1] > corners[:, 1].max() - 0.012]
            foot = points[:, 1].min()
        else:
            # Between the corners of the lower side as well
            mix = rng.dirichlet((1, 1, 1), 40)
            points = numpy.concatenate([points[rng.integers(0, len(points), 40)], (points[rng.integers(0, len(points), (40, 3))] * mix[:, :, None]).sum(1)])
        # Only what begins lower can carry it, and that has its final height by now.
        near = (owner < index) & (low[:, 1] < foot + 0.01) & (high[:, 1] > foot - 0.2) & (low[:, [0, 2]] <= points[:, [0, 2]].max(0)).all(1) & (high[:, [0, 2]] >= points[:, [0, 2]].min(0)).all(1)
        below = every[near]
        top, number_below = max((highest(below, x, z, foot + 0.01) for x, _, z in points))
        gap = foot - top
        if key[1] == "towel":
            # Its folds go up and down, the lowest one decides. A little air keeps the table from showing through.
            gap = min(y - highest(below, x, z, y + 0.01)[0] for x, y, z in points) - 0.006
        on_thing = len(below) and owner[near][number_below] >= 0
        if LEAST < gap < (STACKED if on_thing else MOST):
            gap = round(float(gap), 3)
            sunk[kind, number] = gap
            mine = owner == index
            every[mine, :, 1] -= gap
            low[mine, 1] -= gap
            high[mine, 1] -= gap
        elif LEAST < gap < 0.6:
            left.append(((*key, data[kind][number]["position"]), round(float(gap), 3)))
    for kind in ("details", "decor"):
        start = text.find(f'"{kind}": [')
        if start < 0:
            continue
        end = text.index("\n  ]", start)
        rows = iter(range(len(data[kind])))

        def change(row):
            number = next(rows)
            gap = sunk.get((kind, number), 0)
            row = re.sub(r', "sink": [\d.]+', "", row[0])
            if kind == "decor":
                return row[:-1] + (f', "sink": {gap}' if gap else "") + "}"
            x, y, z = data[kind][number]["position"]
            return row.replace(json.dumps([x, y, z]), json.dumps([x, round(y - gap, 3), z])) if gap else row

        text = text[:start] + re.sub(r"\{[^{}]*\}", change, text[start:end]) + text[end:]
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)
    for thing, gap in left:
        print("  still above what is below it:", name, *thing, gap)
    print(name, "lowered", len(sunk), "of", len(things), "most", max(sunk.values(), default=0))


if __name__ == "__main__":
    for name in sys.argv[1:] or sorted(name[:-5] for name in os.listdir(os.path.join(BASE, "maps")) if name.endswith(".json")):
        settle(name)
