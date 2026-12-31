"""Finds bare walls for ivy: no window, door, pipe or lamp behind it, open sky above and room in front.

Usage: python3 ivy_places.py <mods/base> <map> <how many> [--write] [--away x,z,meters ...]
Prints the places, best first. With --write they replace the "climbers" of the map, and a few ferns and tufts stand at every foot.
"""
import json
import math
import os
import random
import re
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HIGHEST, LOWEST, STEP = 6.4, 2.3, 0.25
WALLS = "stucco|plaster|rubble|sandstone|brick|concrete|scars|wear|decals|leaves"  # materials that ivy holds on to
PLANTS = (("fern", "fern_clump_4", 0.7), ("tuft", "tuft_clump_1", 0.6), ("fern", "fern_2", 0.75), ("tuft", "tuft_clump_2", 0.6))


def solid(path):
    """Everything of the model, in the axes of the game."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    corners, faces, walls = [], [], []
    for thing in bpy.data.objects:
        if thing.type == "MESH":
            first = len(corners)
            corners += [Vector((p.x, p.z, -p.y)) for p in (thing.matrix_world @ vertex.co for vertex in thing.data.vertices)]
            faces += [[first + index for index in face.vertices] for face in thing.data.polygons]
            names = [slot.material.name.split(".")[0] if slot.material else "" for slot in thing.material_slots]
            walls += [bool(re.search(WALLS, names[face.material_index])) for face in thing.data.polygons]
    return BVHTree.FromPolygons(corners, faces), walls


def patch(tree, walls, foot, out, along, wide, things):
    """How high the wall is bare above this foot, and where exactly it is. None if it is not."""
    middle = front = None
    rows = int(HIGHEST / STEP)
    for row in range(rows):
        up = 0.15 + row * STEP
        for column in range(int(wide / STEP) + 2):
            aside = -wide / 2 - 0.12 + column * (wide + 0.24) / (int(wide / STEP) + 1)
            hit, normal, face, far = tree.ray_cast(foot + out * 1.0 + along * aside + Vector((0, up, 0)), -out, 1.6)
            if hit is None or not walls[face] or abs(normal.dot(out)) < 0.8 or (middle is not None and abs(far - middle) > 0.09):
                # The bend from the wall to the ground is not a hole
                if row == 0:
                    continue
                return (front, up - STEP) if middle is not None and up - STEP >= LOWEST else None
            middle = far if middle is None else middle
            front = far if front is None else min(front, far)
        if any(abs((thing - foot).dot(along)) < wide / 2 + 0.35 and abs((thing - foot).dot(out)) < 0.7 and up - 0.4 < thing.y - foot.y < up + 0.3 for thing in things):
            return (front, up - 0.6) if middle is not None and up - 0.6 >= LOWEST else None
    return front, HIGHEST


def walkable(plan, foot, out):
    """Outside the borders there is only a picture of the ground, nobody sees the walls there"""
    x, z = foot.x + out.x * 0.6, foot.z + out.z * 0.6
    return any(abs(x - box["center"][0]) <= box["size"][0] / 2 and abs(z - box["center"][2]) <= box["size"][2] / 2 and abs(box["center"][1] + box["size"][1] / 2 - foot.y) < 0.4 for box in plan["boxes"])


def places(folder, plan, wanted, away):
    tree, walls = solid(os.path.join(folder, plan["model"]))
    things = [Vector(entry["position"]) for key in ("details", "decor") for entry in plan.get(key, []) if not re.search("weed|fern|tuft|straw|stones|litter", entry.get("part", "") + entry.get("model", ""))]
    # Behind a parked car or a stack of crates nobody would see it
    for entry in plan.get("decor", []):
        with open(os.path.join(folder, "decor", entry["type"].split(":")[1] + ".json"), encoding="utf-8") as file:
            wide, _, deep = json.load(file)["size"]
        if max(wide, deep) > 1.2:
            away = [*away, (entry["position"][0], entry["position"][2], max(wide, deep) / 2 + 0.4)]
    starts = [Vector(spawn["position"]) for spawn in plan["spawns"]]
    xs, zs = [start.x for start in starts], [start.z for start in starts]
    borders = min(xs) - 6, max(xs) + 6, min(zs) - 6, max(zs) + 6
    found = []
    for box in plan["boxes"]:
        (x, y, z), (wide, high, deep) = box["center"], box["size"]
        if high < LOWEST or "yaw" in box:
            continue
        for out, along, half, length in ((Vector((1, 0, 0)), Vector((0, 0, 1)), wide / 2, deep), (Vector((-1, 0, 0)), Vector((0, 0, 1)), wide / 2, deep), (Vector((0, 0, 1)), Vector((1, 0, 0)), deep / 2, wide), (Vector((0, 0, -1)), Vector((1, 0, 0)), deep / 2, wide)):
            for number in range(int(length / 0.25)):
                spot = Vector((x, y, z)) + out * half + along * (0.25 * number + 0.125 - length / 2)
                if not (borders[0] < spot.x < borders[1] and borders[2] < spot.z < borders[3]) or any(math.hypot(spot.x - a, spot.z - b) < c for a, b, c in away):
                    continue
                ahead = Vector((spot.x, min(y + high / 2, max(start.y for start in starts) + 2.2), spot.z)) + out * 0.6
                ground = tree.ray_cast(ahead, Vector((0, -1, 0)), 30)
                if ground[0] is None or ground[1].y < 0.9:
                    continue
                foot = Vector((spot.x, ground[0].y, spot.z))
                if not walkable(plan, foot, out):
                    continue
                near = min(((start - foot).length for start in starts), default=99)
                if near > 26 or tree.ray_cast(foot + out * 0.7 + Vector((0, 1, 0)), Vector((0, 1, 0)), 40)[0] is not None:
                    continue
                view = min(tree.ray_cast(foot + out * 0.3 + Vector((0, 1.6, 0)) + along * aside, (out + along * aside).normalized(), 20)[3] or 20 for aside in (-0.6, 0, 0.6))
                if view < 2.5:
                    continue
                for size in (2.2, 1.6, 1.2, 0.9):
                    result = patch(tree, walls, foot, out, along, size, things)
                    if result:
                        exact = foot + out * (1.0 - result[0] + 0.015)
                        found.append((size * min(result[1], 5.5) * (0.6 + min(view, 12) / 20), exact, out, size, result[1]))
                        break
    found.sort(key=lambda entry: -entry[0])
    chosen = []
    for entry in found:
        if len(chosen) < wanted and all((entry[1] - other[1]).length > 7 for other in chosen):
            chosen.append(entry)
    return chosen


def main():
    arguments = sys.argv[1:]
    folder, name, wanted = arguments[0], arguments[1], int(arguments[2])
    away = [tuple(float(part) for part in text.split(",")) for text in arguments[arguments.index("--away") + 1:]] if "--away" in arguments else []
    path = os.path.join(folder, "maps", f"{name}.json")
    with open(path, encoding="utf-8") as file:
        text = file.read()
    plan = json.loads(text)
    rng = random.Random(7)
    lines, plants = [], []
    for index, (_, foot, out, wide, high) in enumerate(places(folder, plan, wanted, away)):
        high = round(high * rng.uniform(0.82, 1.0), 1)
        entry = {"position": [round(value, 3) for value in foot], "yaw": round(math.degrees(math.atan2(-out.x, -out.z))), "width": round(wide * rng.uniform(0.85, 1), 1), "height": high, "seed": 3 + index * 4}
        lines.append(json.dumps(entry))
        along = Vector((out.z, 0, out.x))
        for plant in rng.sample(PLANTS, 2):
            spot = foot + out * 0.22 + along * rng.uniform(-0.5, 0.5) * wide
            plants.append(json.dumps({"model": f"assets/plants/{plant[0]}.glb", "part": plant[1], "position": [round(value, 2) for value in spot], "yaw": rng.randrange(360), "scale": plant[2]}))
        print(lines[-1])
    if "--write" in arguments:
        if '"growth"' in text:
            raise SystemExit("this map has growth already, take it out first")
        row = ",\n    "
        text = text.replace('  "looks":', '  "growth": { "litter": 1, "climbers": [\n    ' + row.join(lines) + '\n  ] },\n  "looks":', 1)
        start = text.index('"details": [') + len('"details": [')
        if len(plan["details"]) + len(plants) <= 600:
            text = text[:start] + "\n    " + row.join(plants) + "," + text[start:]
        json.loads(text)
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)


main()
