"""Looks for sight lines in the plan of a map: python plan_views.py <mods/base/maps/map.json>

Prints the longest line between two people who stand, whether the two starts can see each other, and the places that see most.
"""
import json
import sys

import numpy as np

EYE = 1.6


def views(root, places):
    """Matrix: who sees whom."""
    boxes = [(np.array(b["center"]) - np.array(b["size"]) / 2, np.array(b["center"]) + np.array(b["size"]) / 2) for b in root["boxes"]]
    boxes = [(low, high) for low, high in boxes if high[1] > 0.3 and high[1] - low[1] < 17]
    count = len(places)
    first, second = np.triu_indices(count, 1)
    seen = np.zeros((count, count), dtype=bool)
    starts, ends = places[first], places[second]
    way = np.where(np.abs(ends - starts) < 1e-6, 1e-6, ends - starts).astype(np.float32)
    starts = starts.astype(np.float32)
    free = np.ones(len(first), dtype=bool)
    for low, high in boxes:
        index = np.flatnonzero(free)
        a, b = (low.astype(np.float32) - starts[index]) / way[index], (high.astype(np.float32) - starts[index]) / way[index]
        enter, leave = np.minimum(a, b).max(axis=1), np.maximum(a, b).min(axis=1)
        free[index[(enter < leave) & (leave > 0) & (enter < 1)]] = False
    seen[first, second] = free
    return seen | seen.T


def main():
    import types
    from map_plan import Walk
    root = json.load(open(sys.argv[1], encoding="utf-8"))
    x = max(abs(b["center"][0]) + b["size"][0] / 2 for b in root["boxes"]) - 1
    z = max(abs(b["center"][2]) + b["size"][2] / 2 for b in root["boxes"]) - 1
    boxes = [(np.array(b["center"]) - np.array(b["size"]) / 2, np.array(b["center"]) + np.array(b["size"]) / 2, b["material"]) for b in root["boxes"]]
    walk = Walk(types.SimpleNamespace(size=(x, z), boxes=boxes))
    home = walk.nearest(*root["spawns"][0]["position"])
    nodes = [walk.nodes[n] for n in walk.flood(home) if walk.nodes[n][0] % 1.5 == 0 and walk.nodes[n][2] % 1.5 == 0]
    places = np.array(nodes) + (0, EYE, 0)
    seen = views(root, places)
    far = np.linalg.norm(places[:, None] - places[None], axis=2) * seen
    print(f"{len(places)} places")
    for i, j in zip(*np.unravel_index(np.argsort(-far, axis=None)[:40:8], far.shape)):
        print(f"  {far[i, j]:.0f} m from {np.round(places[i], 1)} to {np.round(places[j], 1)}")
    share = seen.mean(axis=1)
    for i in np.argsort(-share)[:60:12]:
        print(f"  {share[i]:.0%} of the map from {np.round(places[i], 1)}")
    print(f"  on average {share.mean():.0%}")
    groups = {g: np.array([s["position"] for s in root["spawns"] if s.get("group") == g]) + (0, EYE, 0) for g in ("attack", "defend")}
    both = np.concatenate((groups["attack"], groups["defend"]))
    cross = views(root, both)[:len(groups["attack"]), len(groups["attack"]):]
    print(f"  starts see each other: {cross.sum()} of {cross.size} pairs")


if __name__ == "__main__":
    main()
