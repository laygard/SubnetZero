"""Vehicles beyond the border, where nobody gets to: the models of vehicles.py, named in the map file and not part of the map's model.

They may stand in any direction, because they have no collision. map_outskirts.placed() moves them together with everything else.
"""
import json
import math
import re

import numpy as np

THINGS = []


def add(kind, position=(0, 0, 0), front=(1, 0, 0), tint=None):
    """front is the direction in which it looks. tint: other colour of the paint, 0 to 255, or None."""
    paint = tint and "#" + "".join(f"{round(min(255, v * 0.8)):02x}" for v in tint)
    THINGS.append({"kind": kind, "position": np.array(position, float), "front": np.array(front, float), "paint": paint})


def move(start, turn, shift):
    """Those from the given number on belong to something that is turned and moved."""
    for thing in THINGS[start:]:
        thing["position"], thing["front"] = turn @ thing["position"] + shift, turn @ thing["front"]


def save(path):
    """Writes them into the map file, in place of the old ones."""
    with open(path, encoding="utf-8") as file:
        text = file.read()
    text = re.sub(r'^  "scenery": \[\n.*?^  \],\n', "", text, flags=re.MULTILINE | re.DOTALL)
    rows = []
    for thing in THINGS:
        x, _, z = thing["front"]
        # In the game 0 looks towards -z.
        yaw = round(math.degrees(math.atan2(-x, -z)), 1)
        rows.append(f'    {{"type": "base:{thing["kind"]}", "position": {json.dumps([round(float(v), 3) for v in thing["position"]])}, "yaw": {yaw:g}' + (f', "paint": "{thing["paint"]}"' if thing["paint"] else "") + "}")
    if rows:
        text = text.replace('\n  "spawns": [', '\n  "scenery": [\n' + ",\n".join(rows) + '\n  ],\n  "spawns": [', 1)
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)
    print(len(rows), "vehicles beyond the border")
