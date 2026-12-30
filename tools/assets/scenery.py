"""Vehicles and fences of a building site beyond the border, where nobody gets to: the models of vehicles.py and site_fence.py, named
in the map file and not part of the map's model.

They may stand in any direction, because they have no collision. map_outskirts.placed() moves them together with everything else.
"""
import json
import math
import re

import numpy as np

THINGS = []
FENCE = "assets/details/site_fence.glb"


def add(kind, position=(0, 0, 0), front=(1, 0, 0), tint=None):
    """front is the direction in which it looks. tint: other colour of the paint, 0 to 255, or None."""
    paint = tint and "#" + "".join(f"{round(min(255, v * 0.8)):02x}" for v in tint)
    THINGS.append({"kind": kind, "position": np.array(position, float), "front": np.array(front, float), "paint": paint})


def fence(part, position=(0, 0, 0), stretch=1.0):
    """One part of site_fence.py. stretch: how much longer than 3.5 m a field is."""
    THINGS.append({"part": part, "position": np.array(position, float), "front": np.array((0.0, 0, 1)), "up": np.array((0.0, 1, 0)), "stretch": stretch})


def move(start, turn, shift):
    """Those from the given number on belong to something that is turned and moved."""
    for thing in THINGS[start:]:
        thing["position"], thing["front"] = turn @ thing["position"] + shift, turn @ thing["front"]
        if "up" in thing:
            thing["up"] = turn @ thing["up"]


def save(path):
    """Writes them into the map file, in place of the old ones."""
    with open(path, encoding="utf-8") as file:
        text = file.read()
    text = re.sub(r'^  "scenery": \[\n.*?^  \],\n', "", text, flags=re.MULTILINE | re.DOTALL)
    rows = []
    for thing in (thing for thing in THINGS if "kind" in thing):
        x, _, z = thing["front"]
        # In the game 0 looks towards -z.
        yaw = round(math.degrees(math.atan2(-x, -z)), 1)
        rows.append(f'    {{"type": "base:{thing["kind"]}", "position": {json.dumps([round(float(v), 3) for v in thing["position"]])}, "yaw": {yaw:g}' + (f', "paint": "{thing["paint"]}"' if thing["paint"] else "") + "}")
    if rows:
        text = text.replace('\n  "spawns": [', '\n  "scenery": [\n' + ",\n".join(rows) + '\n  ],\n  "spawns": [', 1)
    text = put_fences(text)
    json.loads(text)
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)
    print(len(rows), "vehicles and", len(THINGS) - len(rows), "parts of fences beyond the border")


def put_fences(text):
    """They stand in the list "details", next to the weeds of details.py."""
    old = json.loads(text).get("details", [])
    text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", text, flags=re.MULTILINE | re.DOTALL)
    rows = [thing for thing in old if thing["model"] != FENCE]
    for thing in (thing for thing in THINGS if "part" in thing):
        x, y, z = thing["front"]
        row = {"model": FENCE, "part": thing["part"], "position": [round(float(v), 3) for v in thing["position"]], "yaw": round(math.degrees(math.atan2(x, z)), 1)}
        lean = round(math.degrees(math.atan2(-y, thing["up"][1])), 1)
        if lean:
            row["lean"] = lean
        if abs(thing["stretch"] - 1) > 0.002:
            row["stretch"] = round(thing["stretch"], 3)
        rows.append(row)
    if not rows:
        return text
    return text.replace('\n  "boxes": [', '\n  "details": [\n' + ",\n".join("    " + json.dumps(row) for row in rows) + '\n  ],\n  "boxes": [', 1)
