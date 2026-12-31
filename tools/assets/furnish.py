"""Furnishes the rooms that one can enter.

Usage: python furnish.py <folder mods/base> [map ...]
Comes after decor.py and details.py. Whatever those have put into a furnished room is taken out, then everything from room_furniture.py
is set up. Things that are fixed go to "details": they are only seen, what one collides with are boxes of the map. Things that a shot
breaks go to "decor". Every loose thing is checked: it has to stand on something and must not touch walls or other things.
"""
import json
import os
import re
import sys

from decor import Placer, write
from room_furniture import ROOMS

MOST_DETAILS = 600


def rows(things):
    return ",\n".join("    " + json.dumps(thing) for thing in things)


def inside(area, position):
    low, high = area
    return all(a - 0.01 <= p <= b + 0.01 for a, p, b in zip(low, position, high))


def clear_of(breach):
    """Room in front of and behind a wall that can be blown up."""
    size = breach["size"]
    thin = size.index(min(size))
    reach = [1.3 if axis == thin else 0.15 for axis in range(3)]
    return [c - s / 2 - r for c, s, r in zip(breach["center"], size, reach)], [c + s / 2 + r for c, s, r in zip(breach["center"], size, reach)]


def furnish(folder, name, kinds):
    path = os.path.join(folder, "maps", f"{name}.json")
    with open(path, encoding="utf-8") as file:
        data = json.load(file)
    areas = [room.area for room in ROOMS[name]]
    # Some things of an earlier run hang above their room, or settle.py has lowered them to just below its floor.
    ours = [(model, position) for room in ROOMS[name] for model, _, position, _, _ in room.fixed] + [(kind, position) for room in ROOMS[name] for kind, position, _ in room.loose]

    def is_ours(what, position):
        return any(inside(area, position) for area in areas) or any(what == kind and all(abs(a - b) < reach for a, b, reach in zip(position, there, (0.02, 0.15, 0.02))) for kind, there in ours)

    details = [thing for thing in data.get("details", []) if thing["model"].endswith("_machines.glb") or not is_ours(thing["model"], thing["position"])]
    old = [thing for thing in data["decor"] if not is_ours(thing["type"].removeprefix("base:"), thing["position"])]
    placer = Placer(data, kinds, name)
    placer.pieces = [(thing["type"].removeprefix("base:"), tuple(thing["position"]), thing.get("yaw", 0)) for thing in old]
    wrong = []
    free = [clear_of(breach) for breach in data.get("breaches", [])]
    lamps = [lamp for lamp in data["light"].get("lamps", []) if not any(room.lamps and inside(room.area, lamp["position"]) for room in ROOMS[name])]
    for room in ROOMS[name]:
        lamps += [{"position": [round(p, 2) for p in position], "color": color, "range": reach, "energy": energy} for position, reach, energy, color in room.lamps]
        # Loose things fall down by themselves, and carpets lie on the ground.
        for what, position in [(model, position) for model, _, position, _, _ in room.fixed]:
            if "carpet" not in what and any(inside(area, position) for area in free):
                wrong.append(f"{room.name}: {what} {position} would hang in the air after the wall has been blown up")
        for model, part, position, yaw, scale in room.fixed:
            if not os.path.exists(os.path.join(folder, model)):
                wrong.append(f"{model} is missing")
            details.append({"model": model} | ({"part": part} if part else {}) | {"position": [round(p, 3) for p in position], "yaw": round(yaw, 1), "scale": round(scale, 3)})
        for kind, position, yaw in room.loose:
            position = tuple(round(p, 3) for p in position)
            reason = placer.problem(kind, position, yaw)
            low, high = placer.bounds(kind, position, yaw)
            if reason in ("in a narrow way", "in the way of the charge"):
                reason = None if reason == "in a narrow way" else reason
            middle = any(a[0] <= position[0] <= b[0] and a[2] <= position[2] <= b[2] and abs(b[1] - position[1]) < 0.015 for a, b, _ in placer.boxes)
            below = any(abs(p[1] + kinds[f"base:{k}"]["size"][1] - position[1]) < 0.03 and placer.covers(k, p, t, position) for k, p, t in placer.pieces)
            reason = reason or ("stands on nothing" if not middle and not below else None) or ("inside of a wall" if placer.corner_in_wall(kind, position, yaw) else None)
            if reason:
                wrong.append(f"{room.name}: {kind} {position} {reason}")
            placer.pieces.append((kind, position, yaw))
    if len(details) > MOST_DETAILS:
        wrong.append(f"{len(details)} details")
    if wrong:
        raise SystemExit(f"{name}:\n  " + "\n  ".join(wrong))
    count = len(old)
    write(path, [(thing["type"].removeprefix("base:"), tuple(thing["position"]), thing.get("yaw", 0), *([thing["paint"]] if "paint" in thing else [])) for thing in old] + placer.pieces[count:])
    with open(path, encoding="utf-8") as file:
        text = file.read()
    text = re.sub(r'^  "details": \[\n.*?^  \],\n', "", text, flags=re.MULTILINE | re.DOTALL)
    text = text.replace('  "boxes": [', f'  "details": [\n{rows(details)}\n  ],\n  "boxes": [', 1)
    if any(room.lamps for room in ROOMS[name]):
        text = re.sub(r'"lamps": \[.*?\](?=\s*\})', lambda _: '"lamps": ' + json.dumps(lamps), text, count=1, flags=re.DOTALL)
    if json.loads(text)["light"].get("lamps", []) != lamps and any(room.lamps for room in ROOMS[name]):
        raise SystemExit(f"{name}: the lamps have not been written")
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        file.write(text)
    print(f"{name}: {len(details)} details, {len(placer.pieces)} loose, {len(placer.pieces) - count} of them in rooms")


def main():
    folder = sys.argv[1]
    kinds = {}
    for name in sorted(os.listdir(os.path.join(folder, "decor"))):
        with open(os.path.join(folder, "decor", name), encoding="utf-8") as file:
            kind = json.load(file)
            kinds[kind["id"]] = kind
    for name in sys.argv[2:] or ROOMS:
        furnish(folder, name, kinds)


if __name__ == "__main__":
    main()
