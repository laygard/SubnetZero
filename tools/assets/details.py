"""Puts small things for the eyes on a map: weeds where walls meet the ground, scanned things behind the border.

Usage: python details.py [map ...]
Writes the list "details" of the map and nothing else. The same map always gets the same places.
Weeds stay below knee height and close to a wall, so that nobody can hide in them.
"""
import json
import math
import os
import random
import re
import sys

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
                   *(("road_barrier", -26.6 + 0.04 * (i % 2), 12.0 + 1.62 * i, 90 + 3 * (i % 2)) for i in range(3)), ("covered_car", -6.2, -37.1, 91)]),
    "power_plant": (80, [("covered_car", 22.7, 53.5, 2), ("covered_car", 38.4, 53.3, 178)]),
    "fischerdorf": (75, []),
    "borgo": (75, []),
    "freibad": (55, []),
    "freight_yard": (75, [("covered_car", 21.6, -47.3, 181)]),
}


def bounds(box):
    return [(c - s / 2, c + s / 2) for c, s in zip(box["center"], box["size"])]


def places(boxes, count, rng):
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
            if y is not None:
                cluster.append((x, y, z))
        made += bool(cluster)
        yield from cluster


def details(name, data):
    count, things = PLANS[name]
    rng = random.Random(name)
    for x, y, z in places(data["boxes"], count, rng):
        model, part, height, _ = rng.choices(WEEDS, [weed[3] for weed in WEEDS])[0]
        scale = min(HIGHEST / height, rng.uniform(0.8, 1.35) * (1.4 if height < 0.23 else 1))
        yield {"model": f"assets/details/{model}.glb", "part": f"{model}_{part}", "position": [round(x, 2), round(y, 2), round(z, 2)], "yaw": rng.randrange(360), "scale": round(scale, 2)}
    for model, x, z, yaw in things:
        yield {"model": f"assets/details/{model}.glb", "position": [round(x, 2), 0, round(z, 2)], "yaw": yaw}


def main():
    for name in sys.argv[1:] or PLANS:
        path = os.path.join(MAPS, f"{name}.json")
        with open(path, encoding="utf-8") as file:
            old = file.read()
        data = json.loads(old)
        # What furnish.py has put into the rooms stays
        made = list(details(name, data)) + [thing for thing in data.get("details", []) if not thing["model"].startswith("assets/details/")]
        text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", old, flags=re.MULTILINE | re.DOTALL)
        lines = ",\n".join("    " + json.dumps(thing) for thing in made)
        text = text.replace('  "boxes": [', f'  "details": [\n{lines}\n  ],\n  "boxes": [', 1)
        json.loads(text)
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)
        print(name, len(made))


main()
