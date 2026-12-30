"""Puts small things for the eyes on a map: weeds where walls meet the ground, fruit on market stalls, scanned things behind the border.

Usage: python details.py [map ...], with a Python that has bpy or mathutils
Writes the list "details" of the map and nothing else. The same map always gets the same places.
Weeds stay below knee height and close to a wall, so that nobody can hide in them.
"""
import json
import math
import os
import random
import re
import sys

import numpy as np

from check_backs import triangles
from scenery import FENCE

MAPS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "mods", "base", "maps")
HIGHEST = 0.34
# Model, part, height in the model, share
WEEDS = [("weed_shrub", 1, 0.40, 3), ("weed_shrub", 2, 0.35, 3), ("weed_shrub", 3, 0.30, 3), ("weed_shrub", 4, 0.26, 3),
         ("weed_dandelion", 1, 0.10, 5), ("weed_dandelion", 2, 0.06, 4), ("weed_dandelion", 3, 0.05, 5),
         ("weed_nettle", 1, 0.13, 3), ("weed_nettle", 2, 0.10, 3), ("weed_nettle", 3, 0.22, 3), ("weed_nettle", 4, 0.19, 3)]
# Nothing grows on other grounds, and not below a roof
GROUNDS = ("asphalt", "floor", "concrete", "sand", "pale_sand", "setts", "paving", "slabs", "grass", "rock", "rubble", "brick")
ROOF = 14
# Per map: how many clusters, and things behind the border as (model, x, z, yaw)
PLANS = {
    "arena": (46, [("utility_box", -25.6, -13.0, 90), ("utility_box", 26.0, 13.4, -90),
                   *(("road_barrier", 3.0 + 1.62 * i, -27.6 + 0.05 * (i % 2), 2 * (i % 3) - 2) for i in range(4)),
                   *(("road_barrier", -26.6 + 0.04 * (i % 2), 12.0 + 1.62 * i, 90 + 3 * (i % 2)) for i in range(3)), ("covered_car", -6.2, -37.1, 91),
                   ("dumpster", 29.5, 21.5, -70), ("cement_mixer", -27.5, -17.5, 60), ("pallet_truck", 11.5, -26.5, 25)]),
    "power_plant": (80, [("covered_car", 22.7, 53.5, 2), ("covered_car", 38.4, 53.3, 178), ("dumpster", 40.5, 25.4, -86), ("cement_mixer", -13.5, 35.4, 160), ("pallet_truck", 24.5, 34.4, 200)]),
    "fischerdorf": (75, []),
    "borgo": (75, []),
    "freibad": (55, []),
    "freight_yard": (75, [("covered_car", 21.6, -47.3, 181), ("dumpster", -15.5, 35.2, 176), ("pallet_truck", -5.5, 36.2, 140)]),
}

# Tables of market stalls as (x0, z0, x1, z1, ground, fruit in turn), the same as in the script of the map
STALLS = {"borgo": [(-32.9, 10.25, -31.25, 12.4, 1.6, ("apple", "orange", "lime", "lemon")), (-32.9, 18.0, -31.25, 20.5, 0, ("pomegranate", "pear", "apple")),
                    (-27.96, 18.8, -26.05, 21.17, 0, ("orange", "lemon", "apple", "lime")), (-20.96, 5.46, -19.1, 7.54, 1.6, ("pomegranate", "pear", "apple"))]}


def bounds(box):
    return [(c - s / 2, c + s / 2) for c, s in zip(box["center"], box["size"])]


def roofs(model):
    """Asks the model whether something hangs above a place. The collision has no roof where nobody gets to it."""
    corners = np.concatenate([part for _, _, part in triangles(os.path.join(MAPS, "..", model))])
    low, high = corners.min(1), corners.max(1)

    def covered(x, y, z):
        near = corners[(low[:, 0] < x) & (high[:, 0] > x) & (low[:, 2] < z) & (high[:, 2] > z) & (high[:, 1] > y + 1) & (low[:, 1] < y + ROOF)]
        a, b, c = near[:, 0], near[:, 1], near[:, 2]
        whole = (b[:, 0] - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (b[:, 2] - a[:, 2])
        whole = np.where(abs(whole) < 1e-9, np.inf, whole)
        v = ((x - a[:, 0]) * (c[:, 2] - a[:, 2]) - (c[:, 0] - a[:, 0]) * (z - a[:, 2])) / whole
        w = ((b[:, 0] - a[:, 0]) * (z - a[:, 2]) - (x - a[:, 0]) * (b[:, 2] - a[:, 2])) / whole
        height = a[:, 1] + v * (b[:, 1] - a[:, 1]) + w * (c[:, 1] - a[:, 1])
        return bool(((v >= 0) & (w >= 0) & (v + w <= 1) & (abs(whole) < np.inf) & (height > y + 1) & (height < y + ROOF)).any())

    return covered


def places(boxes, count, rng, covered):
    """Clusters along the lower edges of everything that stands on the ground."""
    solid = [bounds(box) for box in boxes]
    grounds = [b for box, b in zip(boxes, solid) if box["material"].split(":")[1] in GROUNDS and min(b[0][1] - b[0][0], b[2][1] - b[2][0]) > 1]
    walls = [b for b in solid if b[1][1] - b[1][0] > 0.4 and max(b[0][1] - b[0][0], b[2][1] - b[2][0]) < 80]
    edges = []
    for x, _, z in walls:
        edges += [((x[0], z[0]), (x[1], z[0]), (0, -1)), ((x[0], z[1]), (x[1], z[1]), (0, 1)),
                  ((x[0], z[0]), (x[0], z[1]), (-1, 0)), ((x[1], z[0]), (x[1], z[1]), (1, 0))]
    owners = [wall for wall in walls for _ in range(4)]

    def ground(x, z, wall):
        """Height of the open ground at this place next to a wall, or None."""
        heights = [g[1][1] for g in grounds if g[0][0] + 0.05 < x < g[0][1] - 0.05 and g[2][0] + 0.05 < z < g[2][1] - 0.05 and wall[1][0] - 0.05 < g[1][1] < wall[1][1] - 0.4]
        if not heights:
            return None
        height = max(heights)
        above = any(b[0][0] - 0.02 < x < b[0][1] + 0.02 and b[2][0] - 0.02 < z < b[2][1] + 0.02 and height + 0.01 < b[1][1] and b[1][0] < height + ROOF for b in solid)
        return None if above else height

    lengths = [math.dist(a, b) for a, b, _ in edges]
    made = 0
    for _ in range(count * 40):
        if made == count:
            return
        number = rng.choices(range(len(edges)), lengths)[0]
        a, b, out = edges[number]
        middle, spread = rng.random(), rng.uniform(0.15, 0.55)
        cluster = []
        for _ in range(rng.randint(2, 5)):
            along = min(1, max(0, middle + rng.gauss(0, spread) / max(math.dist(a, b), 0.1)))
            away = 0.05 + abs(rng.gauss(0, 0.07))
            x, z = a[0] + (b[0] - a[0]) * along + out[0] * away, a[1] + (b[1] - a[1]) * along + out[1] * away
            y = ground(x, z, owners[number])
            if y is not None and not covered(x, y, z):
                cluster.append((x, y, z))
        made += bool(cluster)
        yield from cluster


def bowls(name):
    """Bowls of fruit along both long sides of every table, see photo_fruit.py. They sink a little into the folds of the cloth."""
    rng = random.Random(f"{name} fruit")
    for x0, z0, x1, z1, ground, fruit in STALLS.get(name, []):
        count = round((x1 - x0) / 0.5)
        for i in range(count):
            for back, z in enumerate((z0 + 0.3, z1 - 0.3)):
                x = x0 + (i + 0.5) * (x1 - x0) / count + rng.uniform(-0.02, 0.02)
                yield {"model": "assets/details/fruit_bowls.glb", "part": f"bowl_{fruit[(i + back) % len(fruit)]}", "position": [round(x, 2), round(ground + 0.992, 3), round(z + rng.uniform(-0.03, 0.03), 2)], "yaw": rng.randrange(360)}


def details(name, data):
    count, things = PLANS[name]
    rng = random.Random(name)
    for x, y, z in places(data["boxes"], count, rng, roofs(data["model"])):
        model, part, height, _ = rng.choices(WEEDS, [weed[3] for weed in WEEDS])[0]
        scale = min(HIGHEST / height, rng.uniform(0.8, 1.35) * (1.4 if height < 0.23 else 1))
        yield {"model": f"assets/details/{model}.glb", "part": f"{model}_{part}", "position": [round(x, 2), round(y, 2), round(z, 2)], "yaw": rng.randrange(360), "scale": round(scale, 2)}
    yield from bowls(name)
    for model, x, z, yaw in things:
        yield {"model": f"assets/details/{model}.glb", "position": [round(x, 2), 0, round(z, 2)], "yaw": yaw}


def main():
    for name in sys.argv[1:] or PLANS:
        path = os.path.join(MAPS, f"{name}.json")
        with open(path, encoding="utf-8") as file:
            old = file.read()
        data = json.loads(old)
        # What furnish.py put into the rooms and scenery.py behind the border stays.
        made = list(details(name, data)) + [thing for thing in data.get("details", []) if not thing["model"].startswith("assets/details/") or thing["model"] == FENCE]
        text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", old, flags=re.MULTILINE | re.DOTALL)
        lines = ",\n".join("    " + json.dumps(thing) for thing in made)
        text = text.replace('  "boxes": [', f'  "details": [\n{lines}\n  ],\n  "boxes": [', 1)
        json.loads(text)
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)
        print(name, len(made))


main()
