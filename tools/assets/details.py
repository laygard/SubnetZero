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
# Per map: how many clusters, and things behind the border as (model, x, z, yaw)
PLANS = {
    "arena": (46, [("utility_box", -25.6, -13.0, 90), ("utility_box", 26.0, 13.4, -90),
                   *(("road_barrier", 3.0 + 1.62 * i, -27.6 + 0.05 * (i % 2), 2 * (i % 3) - 2) for i in range(4)),
                   *(("road_barrier", -26.6 + 0.04 * (i % 2), 12.0 + 1.62 * i, 90 + 3 * (i % 2)) for i in range(3))]),
}


def bounds(box):
    return [(c - s / 2, c + s / 2) for c, s in zip(box["center"], box["size"])]


def places(boxes, count, rng):
    """Clusters along the lower edges of everything that stands on the ground."""
    grounds = [b for b in map(bounds, boxes) if abs(b[1][1]) < 0.01]
    walls = [b for b in map(bounds, boxes) if b[1][0] < 0.01 and b[1][1] > 0.4]
    edges = []
    for x, _, z in walls:
        edges += [((x[0], z[0]), (x[1], z[0]), (0, -1)), ((x[0], z[1]), (x[1], z[1]), (0, 1)),
                  ((x[0], z[0]), (x[0], z[1]), (-1, 0)), ((x[1], z[0]), (x[1], z[1]), (1, 0))]

    def free(x, z):
        on = any(g[0][0] + 0.05 < x < g[0][1] - 0.05 and g[2][0] + 0.05 < z < g[2][1] - 0.05 for g in grounds)
        return on and not any(w[0][0] - 0.02 < x < w[0][1] + 0.02 and w[2][0] - 0.02 < z < w[2][1] + 0.02 for w in walls)

    lengths = [math.dist(a, b) for a, b, _ in edges]
    made = 0
    for _ in range(count * 40):
        if made == count:
            return
        a, b, out = rng.choices(edges, lengths)[0]
        middle, spread = rng.random(), rng.uniform(0.15, 0.55)
        cluster = []
        for _ in range(rng.randint(2, 5)):
            along = min(1, max(0, middle + rng.gauss(0, spread) / max(math.dist(a, b), 0.1)))
            away = 0.05 + abs(rng.gauss(0, 0.07))
            x, z = a[0] + (b[0] - a[0]) * along + out[0] * away, a[1] + (b[1] - a[1]) * along + out[1] * away
            if free(x, z):
                cluster.append((x, z))
        made += bool(cluster)
        yield from cluster


def details(name, data):
    count, things = PLANS[name]
    rng = random.Random(name)
    for x, z in places(data["boxes"], count, rng):
        model, part, height, _ = rng.choices(WEEDS, [weed[3] for weed in WEEDS])[0]
        scale = min(HIGHEST / height, rng.uniform(0.8, 1.35) * (1.4 if height < 0.23 else 1))
        yield {"model": f"assets/details/{model}.glb", "part": f"{model}_{part}", "position": [round(x, 2), 0, round(z, 2)], "yaw": rng.randrange(360), "scale": round(scale, 2)}
    for model, x, z, yaw in things:
        yield {"model": f"assets/details/{model}.glb", "position": [round(x, 2), 0, round(z, 2)], "yaw": yaw}


def main():
    for name in sys.argv[1:] or PLANS:
        path = os.path.join(MAPS, f"{name}.json")
        with open(path, encoding="utf-8") as file:
            old = file.read()
        made = list(details(name, json.loads(old)))
        text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", old, flags=re.MULTILINE | re.DOTALL)
        lines = ",\n".join("    " + json.dumps(thing) for thing in made)
        text = text.replace('  "boxes": [', f'  "details": [\n{lines}\n  ],\n  "boxes": [', 1)
        json.loads(text)
        with open(path, "w", encoding="utf-8", newline="\n") as file:
            file.write(text)
        print(name, len(made))


main()
